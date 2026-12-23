using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 플레이어 기절과 게임 오버를 맡습니다.
/// - Faint(): 화면 암전 → "플레이어가 기절했다." → 하트 1개 감소 → 다시 밝아짐
/// - 하트(HP)가 0이 되면 이유와 상관없이 게임 오버 창을 띄웁니다.
/// - 게임 오버: 암전 → 여자친구 "우리는 평생 함께야... ♡" → GAME OVER 창
/// - 게임 오버·엔딩 창: [다시 시작] 지금 씬을 처음부터, [로비로] 시작 화면으로, [게임 종료]
/// UI는 실행 중에 자동으로 만들어집니다.
/// </summary>
[DefaultExecutionOrder(230)]
public sealed class PlayerFaintController : MonoBehaviour
{
    public static PlayerFaintController Instance { get; private set; }

    private const string LobbySceneName = "StartScenes";

    [Header("=== 기절 연출 ===")]
    [SerializeField] private float fadeDuration = 0.8f;   // 암전·밝아짐에 걸리는 시간
    [SerializeField] private float holdDuration = 1.6f;   // 암전 상태로 문구를 보여주는 시간

    [Header("=== 게임 오버 연출 ===")]
    [SerializeField] private float gameOverTypingSpeed = 0.12f; // 여자친구 대사 타이핑 속도 (초/글자)
    [SerializeField] private float gameOverLineHold = 1.8f;     // 대사를 다 보여준 뒤 기다리는 시간

    private HeartManager hearts;
    private GameObject overlayRoot;
    private Image blackout;
    private TextMeshProUGUI faintText;
    private EndingScreen endingScreen;
    private GameObject gameOverLineRoot;
    private CanvasGroup gameOverLineGroup;
    private Image gameOverPortrait;
    private TextMeshProUGUI gameOverLineText;
    private TextMeshProUGUI gameOverNameText;
    private Image gameOverLineBox;
    private Image gameOverNameBox;
    private string pendingTitle;
    private string pendingSubtitle;
    private EndingStyle pendingStyle;
    private bool isFainting;
    private bool isGameOver;

    /// <summary>기절 연출 중이거나 게임 오버 상태인지 여부</summary>
    public bool IsBusy => isFainting || isGameOver;

    /// <summary>엔딩·간호 엔딩·운명의 갈림길·시간 초과 화면이 떠 있음 (기절은 제외) — EndingState</summary>
    public bool IsEndingShown => isGameOver;

    /// <summary>기절 연출 중 (현관 도어락·보안 질문 실패)</summary>
    public bool IsFainting => isFainting;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        hearts = FindFirstObjectByType<HeartManager>(FindObjectsInactive.Include);
        if (hearts == null)
            Debug.LogWarning("[PlayerFaint] HeartManager를 찾을 수 없어 HP가 줄지 않습니다.", this);

        BuildUi();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        // 얀 등장처럼 다른 이유로 HP가 0이 되어도 게임 오버를 띄웁니다.
        // 들킨 대사 도중(여자친구 등장 중)이나 산책 중에 하트가 0이 되면, 끝나고 집에 돌아온 뒤에 띄움 (2026-11-04)
        if (!isGameOver && !isFainting && hearts != null && hearts.HP <= 0
            && !DangerLevel.IsAppearing && !Stage2HouseLink.IsInStage2 && !Stage2HouseLink.IsTransitioning)
            ShowGameOver();
    }

    // ═══════════════════════════════════════════════════
    //  기절
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// 기절 연출을 재생합니다. 깨어난 뒤(HP가 남아 있을 때) onWokeUp을 호출합니다.
    /// </summary>
    public void Faint(Action onWokeUp = null)
    {
        if (IsBusy)
            return;

        StartCoroutine(FaintRoutine(onWokeUp));
    }

    private IEnumerator FaintRoutine(Action onWokeUp)
    {
        isFainting = true;
        CloseOtherUi();

        overlayRoot.SetActive(true);
        endingScreen.Hide();
        faintText.gameObject.SetActive(true);
        faintText.text = Stage1Dialogues.FaintText;
        SetAlpha(faintText, 0f);

        EXODSound.Play("faint");
        yield return Fade(blackout, 0f, 1f, fadeDuration);
        yield return Fade(faintText, 0f, 1f, fadeDuration * 0.5f);
        yield return new WaitForSecondsRealtime(holdDuration);

        if (hearts != null)
            hearts.HPM();

        if (hearts != null && hearts.HP <= 0)
        {
            isFainting = false;
            ShowGameOver();
            yield break;
        }

        yield return Fade(faintText, 1f, 0f, fadeDuration * 0.5f);
        yield return Fade(blackout, 1f, 0f, fadeDuration);

        faintText.gameObject.SetActive(false);
        overlayRoot.SetActive(false);
        isFainting = false;

        onWokeUp?.Invoke();
    }

    // ═══════════════════════════════════════════════════
    //  게임 오버
    // ═══════════════════════════════════════════════════

    // 하트 0 → GAME OVER 대신 간호 엔딩 (사용자 결정 2026-11-04 'A안')
    //  암전 → 검은 화면 위에 간호 대사(볼 빨간 여자친구 그림) → 마지막 한마디 → 엔딩 화면 "간호 엔딩 : 아프지 마, 자기야"
    private const int NursingDialogueOrder = 1001;   // 기절 암전(1000) 위에 대화창

    /// <summary>[이지] "여기까지 하시겠습니까?" [예] → 하트가 남아 있어도 간호 엔딩 (EasyGiveUpPrompt)</summary>
    public void ShowNursingEnding()
    {
        ShowGameOver();
    }

    private void ShowGameOver()
    {
        if (isGameOver)
            return;

        isFainting = false;
        isGameOver = true;
        StopAllCoroutines();
        CloseOtherUi();

        overlayRoot.SetActive(true);
        faintText.gameObject.SetActive(false);
        endingScreen.Hide();
        StartCoroutine(NursingRoutine());
    }

    private IEnumerator NursingRoutine()
    {
        if (blackout.color.a < 0.99f)
            yield return Fade(blackout, blackout.color.a, 1f, 0.8f);
        EXODSound.StopAmbience(1.5f);
        EXODSound.PlayHeartbeat(0.5f, 0.6f, 1.5f);   // 느린 심장 소리 (앓는 중)
        yield return new WaitForSecondsRealtime(1.5f);

        DialogueManager dm = DialogueManager.Instance;
        if (dm != null)
        {
            DialogueOnTop.Raise(NursingDialogueOrder);
            DialoguePortrait.UseSweetForNextDialogue(false);
            DialoguePortrait.CrossfadeSwaps = true;   // 검은 그림으로 바뀔 때 빠르게 겹쳐 바뀜 (사용자 요청 2026-11-05)
            dm.StartDialogue(Stage1Dialogues.NursingCutscene());
            yield return null;
            while (dm.IsDialogueOpen)
                yield return null;
            DialoguePortrait.CrossfadeSwaps = false;
            DialogueOnTop.Lower(NursingDialogueOrder);
            yield return new WaitForSecondsRealtime(0.4f);
        }

        EXODSound.StopHeartbeat(0.5f);
        ShowEndScreen(Stage1Dialogues.NursingEndingLine, Stage1Dialogues.NursingEndingTitle,
            Stage1Dialogues.NursingEndingSubtitle, EndingStyle.GameOver);
    }

    /// <summary>
    /// 엔딩 화면을 띄웁니다. (게임 오버와 같은 연출: 암전 → 여자친구 마지막 대사 → 제목·설명 + [다시 시작]/[로비로]/[게임 종료])
    /// 예: 거실 물약 기믹 실패 → 순응 엔딩
    /// </summary>
    /// girlfriendLine이 비어 있으면 대사 없이 바로 엔딩 화면이 나옵니다. (전화 부스 탈출 엔딩)
    public void ShowEnding(string girlfriendLine, string title, string subtitle, EndingStyle style = EndingStyle.Submission)
    {
        if (isGameOver)
            return;

        ShowEndScreen(girlfriendLine, title, subtitle, style);
    }

    /// <summary>일차 넘김 검은 화면(32000)보다 위에 엔딩 화면 (침대 연속 잠 → 순응 엔딩, BedSleepStreak)</summary>
    public void ShowEndingAboveAll(string girlfriendLine, string title, string subtitle, EndingStyle style)
    {
        if (isGameOver)
            return;
        overlayRoot.GetComponent<Canvas>().sortingOrder = 32100;   // DifficultyPicker(32500)보다는 아래
        ShowEndScreen(girlfriendLine, title, subtitle, style);
    }

    private RawImage endingCutscene;

    private void ShowEndScreen(string line, string title, string subtitle, EndingStyle style)
    {
        isFainting = false;
        pendingTitle = title;
        pendingSubtitle = subtitle;
        pendingStyle = style;

        // 시작 화면 [엔딩 목록]에 본 엔딩으로 기록
        EndingCollection.MarkSeen(style);
        // 구글 시트에 이번 판 기록 (닉네임·학번이름·걸린 시간·난이도·엔딩, GameRecord)
        GameRecord.Submit(style);

        isGameOver = true;
        StopAllCoroutines();
        CloseOtherUi();

        overlayRoot.SetActive(true);
        faintText.gameObject.SetActive(false);
        SetAlpha(blackout, 1f);
        endingScreen.Hide();
        endingCutscene.gameObject.SetActive(false);
        if (weddingRoot != null)
            weddingRoot.SetActive(false);
        StartCoroutine(GameOverRoutine(line));
    }

    // 여자친구의 마지막 대사를 보여준 뒤 GAME OVER 창을 띄웁니다. (도중에 넘길 수 없음)
    private IEnumerator GameOverRoutine(string line)
    {
        EXODSound.StopAmbience(1f);
        if (string.IsNullOrEmpty(line))
        {
            endingScreen.Show(pendingTitle, pendingSubtitle, pendingStyle);
            yield break;
        }

        // 엔딩 컷신 그림 (사용자 그림 2026-12-18): 검은 화면에서 천천히 나타난 뒤 그 위에 마지막 대사
        Texture2D cutscene = LoadEndingCutscene(pendingStyle);
        // 청혼 엔딩: 색 있는 그림으로 먼저 나타난 뒤 천천히 색 빠진 그림으로 (사용자 그림 2026-12-19)
        Texture2D colorFirst = pendingStyle == EndingStyle.Proposal ? Resources.Load<Texture2D>(ProposalColorPath) : null;
        endingCutsceneNext.gameObject.SetActive(false);
        if (cutscene != null)
        {
            endingCutscene.texture = colorFirst != null ? colorFirst : cutscene;
            endingCutscene.color = new Color(1f, 1f, 1f, 0f);
            endingCutscene.gameObject.SetActive(true);
            // 청혼 엔딩: 검은 화면으로 뚝 끊지 않고, 게임 화면(화장실) 위로 그림이 천천히 페이드 (사용자 요청 2026-12-19)
            bool overGame = colorFirst != null;
            if (overGame)
                SetAlpha(blackout, 0f);
            else
                yield return new WaitForSecondsRealtime(0.4f);
            float fade = overGame ? ProposalFadeIn : EndingCutsceneFade;
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
            {
                endingCutscene.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / fade));
                yield return null;
            }
            endingCutscene.color = Color.white;
            if (overGame)
                SetAlpha(blackout, 1f);   // 뒤는 다시 검게 (다음 그림들이 페이드될 때 게임 화면이 비치지 않게)
            if (colorFirst != null)
                StartCoroutine(CrossfadeEndingCutscene(cutscene, ProposalColorFade));
            yield return new WaitForSecondsRealtime(EndingCutsceneHold);
        }

        gameOverLineRoot.SetActive(true);
        MatchTeamDialogueBox();
        ShowTalkPortrait(false);   // 대사용 왼쪽 그림은 끄고 가운데 큰 그림만
        if (gameOverPortrait != null)
            gameOverPortrait.gameObject.SetActive(cutscene == null);   // 컷신 그림이 있으면 가운데 큰 그림은 안 띄움
        if (gameOverPortrait != null && cutscene == null)
        {
            gameOverPortrait.gameObject.SetActive(true);
            Sprite face = pendingStyle == EndingStyle.Proposal ? DialoguePortrait.LoadSweetPortrait() : null;
            gameOverPortrait.sprite = face != null ? face : DialoguePortrait.LoadPortrait();
            float h = gameOverPortrait.rectTransform.sizeDelta.y;
            gameOverPortrait.rectTransform.sizeDelta = new Vector2(h * gameOverPortrait.sprite.rect.width / gameOverPortrait.sprite.rect.height, h);
        }
        gameOverLineText.text = line;
        gameOverLineText.maxVisibleCharacters = 0;

        EXODSound.StopAmbience(1f);
        EXODSound.PlayHeartbeat(0.9f, 0.8f, 0.5f);

        RectTransform portraitRect = gameOverPortrait != null ? gameOverPortrait.rectTransform : null;
        Vector2 portraitEnd = portraitRect != null ? portraitRect.anchoredPosition : Vector2.zero;

        yield return new WaitForSecondsRealtime(0.6f);

        // 초상화가 아래에서 천천히 다가오며 나타납니다.
        float elapsed = 0f;
        const float appearDuration = 1.2f;
        while (elapsed < appearDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / appearDuration));
            gameOverLineGroup.alpha = t;
            if (portraitRect != null)
                portraitRect.anchoredPosition = portraitEnd + new Vector2(0f, -60f * (1f - t));
            yield return null;
        }

        gameOverLineText.ForceMeshUpdate();
        int length = gameOverLineText.textInfo.characterCount;
        for (int i = 1; i <= length; i++)
        {
            gameOverLineText.maxVisibleCharacters = i;
            if (!char.IsWhiteSpace(gameOverLineText.textInfo.characterInfo[i - 1].character))
                EXODSound.Play("type_tick_low", 0.5f);
            yield return new WaitForSecondsRealtime(gameOverTypingSpeed);
        }

        yield return new WaitForSecondsRealtime(gameOverLineHold);

        // 청혼 엔딩: 컷신 그림을 끄지 않고 그 위로 결혼식 그림이 페이드
        bool wedding = pendingStyle == EndingStyle.Proposal && LoadWeddingImages();
        if (cutscene != null && !wedding)
            StartCoroutine(FadeOutEndingCutscene(0.8f));
        yield return FadeGroup(gameOverLineGroup, 1f, 0f, 0.8f);
        gameOverLineRoot.SetActive(false);
        if (portraitRect != null)
            portraitRect.anchoredPosition = portraitEnd;

        EXODSound.StopHeartbeat(0.3f);
        if (wedding)
            yield return ProposalWeddingRoutine();
        endingScreen.Show(pendingTitle, pendingSubtitle, pendingStyle);
    }

    // ─── 엔딩 컷신 그림 (사용자 그림 2026-12-18) ───
    // 간호 엔딩(GameOver) = EndingCutscene_Nursing, 순응 엔딩(Submission) = EndingCutscene_Submission (Resources/EXODStage1, 1920x1080)
    // 다른 엔딩도 그림을 넣으려면 아래 switch에 한 줄 추가하면 됩니다. 그림 파일이 없으면 예전처럼 가운데 여자친구 그림.
    private const float EndingCutsceneFade = 1.6f;
    private const float EndingCutsceneHold = 1.2f;

    private static Texture2D LoadEndingCutscene(EndingStyle style)
    {
        string name;
        switch (style)
        {
            case EndingStyle.GameOver: name = "EndingCutscene_Nursing"; break;
            case EndingStyle.Submission: name = "EndingCutscene_Submission"; break;
            case EndingStyle.Proposal: name = "EndingCutscene_Proposal"; break;   // 화장실에서 반지 끼워 주는 그림 (사용자 그림 2026-12-19)
            case EndingStyle.Escape: name = "EndingCutscene_Escape"; break;       // 탈출 엔딩 컷신 2 ("금방 돌아올게…") — 그림은 추후 (2026-12-23)
            default: return null;
        }
        return Resources.Load<Texture2D>("EXODStage1/" + name);
    }

    // ─── 청혼 엔딩 결혼식 연출 (사용자 그림·설명 2026-12-19) ───
    // 반지 컷신(EndingCutscene_Proposal) + 마지막 대사 → ① 결혼식 그림(Proposal_Wedding)이 천천히 페이드로 나타남
    // → ② 성당 배경(Proposal_ChurchBg)이 페이드로 나타남 → ③ 신부 그림(Proposal_Bride)이 페이드로 나타남
    // → 신부가 들고 있는 베일(천)에 이번 판 점수 → 클릭(또는 몇 초 뒤) → 엔딩 화면
    private const string WeddingPath = "EXODStage1/Proposal_Wedding";
    private const string ChurchPath = "EXODStage1/Proposal_ChurchBg";
    private const string BridePath = "EXODStage1/Proposal_Bride";
    private const float WeddingFade = 1.2f;
    private const float BrideFade = 1.4f;
    private const float WeddingHold = 1.8f;
    private const float ChurchFade = 1.2f;
    private const float ScoreMinShow = 1.5f;
    private const float ScoreMaxShow = 8f;
    // 베일 위 점수 자리 (1920x1080 그림 기준, 왼쪽 아래 원점) · 베일 결을 따라 살짝 기울임
    private static readonly Vector2 ScoreCenter = new Vector2(520f, 590f);
    private const float ScoreTilt = -14f;
    private static readonly Color ScoreColor = new Color(0.45f, 0.13f, 0.27f, 1f);

    private GameObject weddingRoot;
    private CanvasGroup weddingGroup;
    private RawImage weddingImage;
    private RawImage churchImage;
    private RawImage brideImage;
    private TextMeshProUGUI scoreLabel;
    private TextMeshProUGUI scoreValue;

    private void BuildProposalWedding()
    {
        weddingRoot = new GameObject("청혼 결혼식", typeof(RectTransform), typeof(CanvasGroup));
        weddingRoot.transform.SetParent(overlayRoot.transform, false);
        Stretch(weddingRoot.GetComponent<RectTransform>());
        weddingGroup = weddingRoot.GetComponent<CanvasGroup>();
        weddingGroup.blocksRaycasts = false;

        churchImage = CreateRaw("성당 배경", weddingRoot.transform);
        weddingImage = CreateRaw("결혼식 그림", weddingRoot.transform);
        brideImage = CreateRaw("신부", weddingRoot.transform);

        // 베일 위 점수 (신부 그림과 같이 움직이도록 자식으로)
        GameObject score = new GameObject("베일 점수", typeof(RectTransform));
        score.transform.SetParent(brideImage.transform, false);
        RectTransform sr = score.GetComponent<RectTransform>();
        sr.anchorMin = sr.anchorMax = Vector2.zero;
        sr.pivot = new Vector2(0.5f, 0.5f);
        sr.sizeDelta = new Vector2(720f, 260f);
        sr.anchoredPosition = ScoreCenter;
        sr.localRotation = Quaternion.Euler(0f, 0f, ScoreTilt);

        scoreLabel = CreateText("점수 제목", score.transform, "SCORE", 46f, ScoreColor);
        RectTransform lr = scoreLabel.rectTransform;
        lr.anchorMin = new Vector2(0f, 0.62f);
        lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        scoreValue = CreateText("점수", score.transform, "0", 110f, ScoreColor);
        RectTransform vr = scoreValue.rectTransform;
        vr.anchorMin = Vector2.zero;
        vr.anchorMax = new Vector2(1f, 0.66f);
        vr.offsetMin = vr.offsetMax = Vector2.zero;
        foreach (TextMeshProUGUI t in new[] { scoreLabel, scoreValue })
        {
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        weddingRoot.SetActive(false);
    }

    private static RawImage CreateRaw(string name, Transform parent)
    {
        RawImage raw = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        raw.transform.SetParent(parent, false);
        Stretch(raw.rectTransform);
        raw.raycastTarget = false;
        return raw;
    }

    private bool LoadWeddingImages()
    {
        if (weddingRoot == null)
            return false;
        Texture2D w = Resources.Load<Texture2D>(WeddingPath);
        Texture2D c = Resources.Load<Texture2D>(ChurchPath);
        Texture2D b = Resources.Load<Texture2D>(BridePath);
        if (w == null || c == null || b == null)
            return false;
        weddingImage.texture = w;
        churchImage.texture = c;
        brideImage.texture = b;
        return true;
    }

    private IEnumerator ProposalWeddingRoutine()
    {
        weddingRoot.SetActive(true);
        weddingGroup.alpha = 1f;

        churchImage.color = new Color(1f, 1f, 1f, 0f);
        brideImage.gameObject.SetActive(false);
        weddingImage.gameObject.SetActive(true);
        weddingImage.rectTransform.anchoredPosition = Vector2.zero;

        // ① 결혼식 그림(주인공 있는 그림): 반지 컷신 위로 천천히 페이드 (사용자 요청 2026-12-19: 날아오기 → 페이드)
        for (float t = 0f; t < WeddingFade; t += Time.unscaledDeltaTime)
        {
            weddingImage.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / WeddingFade));
            yield return null;
        }
        weddingImage.color = Color.white;
        endingCutscene.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(WeddingHold);

        // ② 성당 배경 페이드
        for (float t = 0f; t < ChurchFade; t += Time.unscaledDeltaTime)
        {
            churchImage.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / ChurchFade));
            yield return null;
        }
        churchImage.color = Color.white;
        weddingImage.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.3f);

        // ③ 신부 + 베일 점수: 성당 배경 위로 페이드 (사용자 요청 2026-12-19: 날아오기 → 페이드)
        scoreValue.text = GameRecord.LastScore.ToString("N0");
        CanvasGroup bride = brideImage.GetComponent<CanvasGroup>();
        if (bride == null)
            bride = brideImage.gameObject.AddComponent<CanvasGroup>();   // 베일 점수 글자까지 같이 페이드
        brideImage.rectTransform.anchoredPosition = Vector2.zero;
        bride.alpha = 0f;
        brideImage.gameObject.SetActive(true);
        for (float t = 0f; t < BrideFade; t += Time.unscaledDeltaTime)
        {
            bride.alpha = Mathf.SmoothStep(0f, 1f, t / BrideFade);
            yield return null;
        }
        bride.alpha = 1f;

        // 점수 보여 주기: 조금 기다린 뒤 클릭·키를 누르면(또는 시간이 지나면) 엔딩 화면
        float shown = 0f;
        while (shown < ScoreMaxShow)
        {
            shown += Time.unscaledDeltaTime;
            if (shown >= ScoreMinShow && (Input.GetMouseButtonDown(0) || Input.anyKeyDown))
                break;
            yield return null;
        }

        for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
        {
            weddingGroup.alpha = 1f - t / 0.8f;
            yield return null;
        }
        weddingRoot.SetActive(false);
    }

    private const string ProposalColorPath = "EXODStage1/EndingCutscene_Proposal_Color";
    private const float ProposalColorFade = 3.5f;   // 색 있는 그림 → 색 빠진 그림 (천천히)
    private const float ProposalFadeIn = 2.2f;     // 게임 화면 → 반지 그림
    private RawImage endingCutsceneNext;

    private IEnumerator CrossfadeEndingCutscene(Texture2D next, float duration)
    {
        endingCutsceneNext.texture = next;
        endingCutsceneNext.color = new Color(1f, 1f, 1f, 0f);
        endingCutsceneNext.gameObject.SetActive(true);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            endingCutsceneNext.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        endingCutsceneNext.color = Color.white;
    }

    private IEnumerator FadeOutEndingCutscene(float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            endingCutscene.color = new Color(1f, 1f, 1f, 1f - t / duration);
            yield return null;
        }
        endingCutscene.gameObject.SetActive(false);
    }

    // ═══════════════════════════════════════════════════
    //  부스 운영 모드: 제한시간 초과 (사용자 요청 2026-11-03)
    //  암전 + 트럼펫 → 대화창에 두 줄 → "Game Over" 뒤에 1초마다 점 하나씩(5초) → 대화창 위 [타이틀 화면으로 가기]
    // ═══════════════════════════════════════════════════

    private const string TimeUpLine = "당신은 탈출하지도, 다른 결말을 찾지도 못했습니다.";

    public void ShowBoothTimeUp()
    {
        if (isGameOver)
            return;

        isFainting = false;
        isGameOver = true;
        StopAllCoroutines();
        CloseOtherUi();

        overlayRoot.SetActive(true);
        overlayRoot.GetComponent<Canvas>().sortingOrder = 31000;   // 산책 화면·들킴 연출보다도 위
        faintText.gameObject.SetActive(false);
        endingScreen.Hide();
        StartCoroutine(BoothTimeUpRoutine());
    }

    /// <summary>
    /// 게임 중 [게임 종료]를 골랐을 때: 이미 볼 수 있는 엔딩이 있으면 종료 대신 '운명의 갈림길'로 (부스·일반 모드 모두, 사용자 요청 2026-11-04).
    /// 볼 수 있는 엔딩이 없으면 false (그냥 종료하면 됨)
    /// </summary>
    public bool TryShowFateOnQuit()
    {
        if (isGameOver || BoothMode.ForcingEnding)
            return false;
        List<BoothMode.FateEnding> fates = BoothMode.AvailableEndings();
        if (fates.Count == 0)
            return false;

        isFainting = false;
        isGameOver = true;
        StopAllCoroutines();
        CloseOtherUi();
        overlayRoot.SetActive(true);
        overlayRoot.GetComponent<Canvas>().sortingOrder = 31000;
        faintText.gameObject.SetActive(false);
        endingScreen.Hide();
        StartCoroutine(FateOnQuitRoutine(fates));
        return true;
    }

    private IEnumerator FateOnQuitRoutine(List<BoothMode.FateEnding> fates)
    {
        EXODSound.StopAmbience(0.5f);
        EXODSound.StopHeartbeat(0.3f);
        EXODSound.Play("heaven_choir");
        yield return Fade(blackout, 0f, 1f, 0.8f);
        yield return FateRoutine(fates);
    }

    private IEnumerator BoothTimeUpRoutine()
    {
        EXODSound.StopAmbience(0.5f);
        EXODSound.StopHeartbeat(0.3f);
        EXODSound.Play("keypad_error");   // 제한시간 초과 삑삑 (사용자 요청 2026-11-03)

        // 이미 볼 수 있는 엔딩이 있으면 게임 오버 대신 '운명의 갈림길' (사용자 요청 2026-11-03)
        List<BoothMode.FateEnding> fates = BoothMode.AvailableEndings();
        if (fates.Count > 0)
        {
            EXODSound.Play("heaven_choir");
            yield return Fade(blackout, 0f, 1f, 0.8f);
            yield return FateRoutine(fates);
            yield break;
        }

        EXODSound.Play("proposal_trumpet");
        yield return Fade(blackout, 0f, 1f, 0.8f);

        ShowLineBox(null);
        yield return FadeGroup(gameOverLineGroup, 0f, 1f, 0.5f);
        yield return TypeLine(TimeUpLine);
        yield return new WaitForSecondsRealtime(1.6f);

        // Game Over + 1초마다 점 하나 (5초)
        gameOverLineText.maxVisibleCharacters = 99999;
        gameOverLineText.text = "<b>Game Over</b>";
        for (int dots = 1; dots <= 5; dots++)
        {
            yield return new WaitForSecondsRealtime(1f);
            gameOverLineText.text = "<b>Game Over</b>" + new string('.', dots);
        }

        yield return WaitChoice(new[] { "타이틀 화면으로 가기" });
        BackToLobby();
    }

    // ─── 대화창(게임 오버용 복제) 도우미 ───────────────────────────────

    // speaker가 비어 있으면 이름표 없음. 초상화는 항상 숨김
    private void ShowLineBox(string speaker)
    {
        gameOverLineRoot.SetActive(true);
        // 전에 띄운 글자(예: 엔딩 마지막 대사 '우린 이제 평생 함께야 ♡')가 대사창이 나타나는 동안 잠깐 보이지 않게 비움 (사용자 제보 2026-11-05)
        gameOverLineText.text = string.Empty;
        gameOverLineText.maxVisibleCharacters = 0;
        MatchTeamDialogueBox();
        if (gameOverPortrait != null)
            gameOverPortrait.gameObject.SetActive(false);   // 가운데 큰 그림은 엔딩 마지막 한 줄 전용
        // 여자친구 대사면 평소 대화처럼 대화창 왼쪽 위에 여자친구 그림 (운명의 갈림길 순응 엔딩 등, 사용자 요청 2026-11-05)
        ShowTalkPortrait(speaker == Stage1Dialogues.Girlfriend);
        bool named = !string.IsNullOrEmpty(speaker);
        gameOverNameBox.gameObject.SetActive(named);
        if (named)
            gameOverNameText.text = speaker;
        // 화자 이름이 없는 줄(혼잣말·서술)은 평소 대화처럼 이름 자리(맨 앞)부터 (사용자 제보 2026-12-24)
        if (DialogueSkin.Enabled)
        {
            Vector4 m = gameOverLineText.margin;
            m.x = named ? DialogueSkin.LeftAfterName(gameOverNameText, speaker) : DialogueSkin.NameLeft;
            gameOverNameText.textWrappingMode = TextWrappingModes.NoWrap;   // 긴 닉네임 한 줄로
            gameOverLineText.margin = m;
        }
    }

    /// <summary>엔딩·갈림길 전용 대화창이 화면에 보이는 중 (DialogueSkin이 아이템창을 숨기는 데 씀)</summary>
    public bool LineBoxShowing => gameOverLineRoot != null && gameOverLineRoot.activeInHierarchy
        && gameOverLineGroup != null && gameOverLineGroup.alpha > 0.01f;

    // 다른 엔딩 연출에 넘기기 전 원래 모양으로
    private void RestoreLineBox()
    {
        ShowTalkPortrait(false);
        if (gameOverPortrait != null)
            gameOverPortrait.gameObject.SetActive(true);
        gameOverNameBox.gameObject.SetActive(true);
        gameOverNameText.text = Stage1Dialogues.Girlfriend;
        gameOverLineRoot.SetActive(false);
        gameOverLineGroup.alpha = 0f;
    }

    // 전용 대사창에서 여자친구가 말할 때: 평소 대화(DialoguePortrait)와 같은 크기·자리 (대화창 왼쪽 위, 아랫부분은 대화창 뒤로)
    private Image talkPortrait;
    private const float TalkPortraitHeight = 780f;
    private const float TalkPortraitHiddenBelow = 375f;   // 평소 대화(DialoguePortrait.girlfriendHiddenBelow)와 같게 (2026-12-24)
    private const float TalkPortraitLeftInset = 40f;

    private void ShowTalkPortrait(bool show)
    {
        if (!show)
        {
            if (talkPortrait != null)
                talkPortrait.gameObject.SetActive(false);
            return;
        }
        if (gameOverLineBox == null)
            return;
        Sprite face = DialoguePortrait.LoadPortrait();
        if (face == null)
            return;

        if (talkPortrait == null)
        {
            talkPortrait = CreateImage("여자친구 (대사)", gameOverLineRoot.transform, Color.white);
            talkPortrait.preserveAspect = true;
            talkPortrait.raycastTarget = false;
            RectTransform r = talkPortrait.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = Vector2.zero;
        }
        // 글자 배경 위, 대화창·이름표 뒤. 이미 대화창보다 앞 순서면 그대로 둠
        // (두 번째 대사부터 다시 옮기면 대화창 뒤로 밀려 그림이 대화창 위로 튀어나오던 문제, 사용자 제보 2026-11-05)
        int boxIndex = gameOverLineBox.transform.GetSiblingIndex();
        if (talkPortrait.transform.GetSiblingIndex() > boxIndex)
            talkPortrait.transform.SetSiblingIndex(boxIndex);
        talkPortrait.sprite = face;
        RectTransform rect = talkPortrait.rectTransform;
        // 팀 대화창 캔버스와 이 캔버스의 크기 단위가 달라서, 같은 화면 크기가 되도록 대화창 높이 비율로 맞춤
        float unit = 1f;
        RectTransform teamPanel = DialogueManager.Instance != null ? DialogueManager.Instance.DialoguePanelRect : null;
        if (teamPanel != null && teamPanel.rect.height > 1f)
            unit = gameOverLineBox.rectTransform.rect.height / teamPanel.rect.height;
        float height = TalkPortraitHeight * unit;
        rect.sizeDelta = new Vector2(height * face.rect.width / face.rect.height, height);

        RectTransform parent = rect.parent as RectTransform;
        Vector3[] corners = new Vector3[4];
        gameOverLineBox.rectTransform.GetWorldCorners(corners);
        Vector2 topLeft = parent.InverseTransformPoint(corners[1]);
        Vector2 parentPivotOffset = new Vector2((0.5f - parent.pivot.x) * parent.rect.width, (0.5f - parent.pivot.y) * parent.rect.height);
        rect.anchoredPosition = topLeft - parentPivotOffset + new Vector2(TalkPortraitLeftInset, -TalkPortraitHiddenBelow) * unit;
        DialoguePortrait.ApplyTopFill(talkPortrait, 1f - TalkPortraitHiddenBelow / TalkPortraitHeight);   // 대화창 뒤 부분은 안 그림 (비침 방지)
        talkPortrait.gameObject.SetActive(true);
    }

    private IEnumerator TypeLine(string text, float charDelay = 0.05f)
    {
        gameOverLineText.text = text;
        gameOverLineText.maxVisibleCharacters = 0;
        gameOverLineText.ForceMeshUpdate();
        int length = gameOverLineText.textInfo.characterCount;
        for (int i = 1; i <= length; i++)
        {
            gameOverLineText.maxVisibleCharacters = i;
            if (!char.IsWhiteSpace(gameOverLineText.textInfo.characterInfo[i - 1].character))
                EXODSound.Play("type_tick", 0.5f);
            yield return new WaitForSecondsRealtime(charDelay);
        }
        gameOverLineText.maxVisibleCharacters = 99999;
    }

    private IEnumerator Say(string speaker, string text, float hold = 1.4f)
    {
        ShowLineBox(speaker);
        gameOverLineGroup.alpha = 1f;
        yield return TypeLine(text);
        yield return new WaitForSecondsRealtime(hold);
    }

    // 대화창 바로 위 선택지 (위에서부터). autoPick >= 0이면 잠시 뒤 저절로 눌림
    private readonly List<GameObject> choiceButtons = new List<GameObject>();
    private int pickedChoice = -1;

    private IEnumerator WaitChoice(string[] labels, int autoPick = -1, float autoDelay = 1.1f)
    {
        ClearChoices();
        pickedChoice = -1;
        List<Image> images = new List<Image>();
        for (int i = 0; i < labels.Length; i++)
            images.Add(BuildChoice(labels[i], i, labels.Length, autoPick < 0));

        if (autoPick >= 0)
        {
            yield return new WaitForSecondsRealtime(autoDelay);
            images[autoPick].color = new Color(0.45f, 0.16f, 0.20f, 0.95f);   // 눌리는 것처럼
            EXODSound.Play("ui_click");
            yield return new WaitForSecondsRealtime(0.35f);
            pickedChoice = autoPick;
        }

        while (pickedChoice < 0)
            yield return null;
        ClearChoices();
    }

    private void ClearChoices()
    {
        foreach (GameObject go in choiceButtons)
            if (go != null)
                Destroy(go);
        choiceButtons.Clear();
    }

    // clickable=false: 눌리지도, 마우스에 반응하지도 않음 (저절로 눌리는 선택지)
    private Image BuildChoice(string text, int index, int count, bool clickable = true)
    {
        GameObject go = new GameObject("선택지 " + text, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(gameOverLineRoot.transform, false);
        choiceButtons.Add(go);
        RectTransform box = gameOverLineBox.rectTransform;
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = box.anchorMin;
        rect.anchorMax = box.anchorMax;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(560f, 76f);
        float top = box.anchoredPosition.y + box.sizeDelta.y * (1f - box.pivot.y) + 26f;
        rect.anchoredPosition = new Vector2(box.anchoredPosition.x, top + (count - 1 - index) * 90f);

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.12f, 0.08f, 0.09f, 0.95f);
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.62f, 0.04f, 0.08f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        Button button = go.GetComponent<Button>();
        if (clickable)
        {
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.75f, 0.8f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            int captured = index;
            button.onClick.AddListener(() => pickedChoice = captured);
            EXODSound.AttachUiSounds(go);
        }
        else
        {
            button.transition = Selectable.Transition.None;
            button.interactable = false;
            image.raycastTarget = false;
        }

        TextMeshProUGUI label = CreateText("글자", go.transform, text, 34f, Color.white);
        Stretch(label.rectTransform);
        return image;
    }

    // ═══════════════════════════════════════════════════
    //  운명의 갈림길: 이미 볼 수 있는 엔딩 고르기 (부스 운영 모드 제한시간 초과)
    // ═══════════════════════════════════════════════════

    private const string FateLine = "운명의 갈림길에 섰다 어떤 길을 고를까?\n"
        + "<size=72%><color=#3C3C3C>볼 수 있는 엔딩이 뜹니다. 게임 오버가 아니라서 부스 체험 보상을 받을 수 있어요</color></size>";

    private IEnumerator FateRoutine(List<BoothMode.FateEnding> fates)
    {
        GameRecord.OnFateSeen();   // 기록 점수 (갈림길을 보면 탈출·청혼 +10000 없음)
        ShowLineBox(null);
        yield return FadeGroup(gameOverLineGroup, 0f, 1f, 0.5f);

        while (true)
        {
            yield return TypeLine(FateLine, 0.04f);
            string[] labels = new string[fates.Count];
            for (int i = 0; i < fates.Count; i++)
                labels[i] = FateLabel(fates[i]);
            yield return WaitChoice(labels);
            BoothMode.FateEnding fate = fates[pickedChoice];

            foreach (string line in FateIntro(fate))
                yield return Say(null, line);
            yield return TypeLine(FateQuestion(fate));
            yield return WaitChoice(new[] { FateLabel(fate), "다시 생각해본다" });
            if (pickedChoice != 0)
                continue;   // 다시 생각해본다 → 갈림길로

            BoothMode.ForcingEnding = true;
            if (fate == BoothMode.FateEnding.Submission)
                yield return BedEndingRoutine();
            else if (fate == BoothMode.FateEnding.Proposal)
                yield return RingEndingRoutine();
            else if (fate == BoothMode.FateEnding.Nursing)
                yield return NursingFateRoutine();
            else
                yield return AddressEndingRoutine();
            yield break;
        }
    }

    private static string FateLabel(BoothMode.FateEnding fate) =>
        fate == BoothMode.FateEnding.Submission ? "침대를 고른다"
        : fate == BoothMode.FateEnding.Proposal ? "반지를 고른다"
        : fate == BoothMode.FateEnding.Nursing ? "젖은 수건을 고른다" : "주소지를 고른다";

    // 고르기 전 마지막 줄 (이 줄과 함께 [고른다]/[다시 생각해본다])
    private static string FateQuestion(BoothMode.FateEnding fate) =>
        fate == BoothMode.FateEnding.Submission ? "침대를 고를까?"
        : fate == BoothMode.FateEnding.Proposal ? "반지를 고를까?"
        : fate == BoothMode.FateEnding.Nursing ? "이상하네.. 분명 화장실에서 본 수건은 모두 말라있었는데?" : "주소지를 고를까?";

    private static string[] FateIntro(BoothMode.FateEnding fate) =>
        fate == BoothMode.FateEnding.Submission ? new[] { "침대다. 포근하고 안락하다. 평생 여기에 있고싶어진다." }
        : fate == BoothMode.FateEnding.Proposal ? new[] { "반지다. 어딘가 꺼림칙한 기분이 든다." }
        : fate == BoothMode.FateEnding.Nursing ? new[] { "젖은 수건이다." }
        : new[] { "주소지다. 내가 가지고있던 것이다.", "이거 얻으려고 고생했는데.." };

    // 산책 중이었으면 집으로 (연출 없이)
    private IEnumerator LeaveWalk()
    {
        bool done = false;
        Stage2HouseLink.ForceLeaveWalk(() => done = true);
        while (!done)
            yield return null;
    }

    // 다른 엔딩 연출에 넘기기 (검은 막·대화창 치우고 게임 오버 상태 풀기)
    private void HandOff()
    {
        ClearChoices();
        RestoreLineBox();
        faintText.gameObject.SetActive(false);
        SetAlpha(blackout, 0f);
        overlayRoot.GetComponent<Canvas>().sortingOrder = 1000;
        overlayRoot.SetActive(false);
        isGameOver = false;
    }

    // ─── 1. 침대 → 순응 엔딩: 침실로 끌려가 5번 연속으로 잠 ───────────────
    // (2026-12-18) 5번 자는 연출·혼잣말을 되살림. 다만 저절로 넘어가지 않고 직접 눌러서 진행:
    //   [넘어간다] → 다음 잠 / [넘어가지 않는다] → 작은 글씨로 "나에겐 선택권이 없다" 뒤 [넘어간다]와 똑같이 진행

    private static readonly string[] SleepLines =
    {
        null, null,
        "자고 바로 또 자서 그런가? 몸이 약간 찌뿌둥하다.",
        "하암… 다시 누울까? 포근하네…",
        "…여기서 계속 사는 것도 좋을지도?",
        "여기서 살자.",
    };

    private const string NoChoiceLine = "<size=70%><color=#8A8A8A>…나에겐 선택권이 없다.</color></size>";

    private IEnumerator BedEndingRoutine()
    {
        gameOverLineGroup.alpha = 0f;
        yield return LeaveWalk();

        ItemPositionManager items = ItemPositionManager.GetOrCreate();
        if (items != null)
            items.ResetItemsForNewDay();   // 아이템은 혹시 모르니 초기화
        if (SliderManager.Instance != null)
            SliderManager.Instance.GoToRoom("침실");

        int day = GManager.Instance != null ? GManager.Instance.Day : 1;
        for (int slept = 0; ; slept++)
        {
            faintText.gameObject.SetActive(false);
            yield return Fade(blackout, 1f, 0f, 0.7f);

            if (slept >= 2)
                yield return Say(null, SleepLines[slept], 1.6f);
            if (slept >= 5)
                break;

            // 침대를 누른 것처럼 [넘어간다] / [넘어가지 않는다] — 무엇을 눌러도 넘어감
            ShowLineBox(null);
            gameOverLineGroup.alpha = 1f;
            yield return TypeLine("다음 일차로 넘어갈까?", 0.03f);
            yield return WaitChoice(new[] { "넘어간다", "넘어가지 않는다" });
            if (pickedChoice == 1)
            {
                yield return TypeLine(NoChoiceLine, 0.04f);
                yield return new WaitForSecondsRealtime(1.0f);
            }
            gameOverLineGroup.alpha = 0f;

            yield return Fade(blackout, 0f, 1f, 0.6f);
            day++;
            faintText.text = "<size=273%>DAY-" + day + "</size>";   // 평소 일차 넘김(DayController "DAY-{0}", 120)과 같은 모양·크기 (2026-12-24)
            SetHudDay(day);   // 화면 위쪽 DAY 표시도 같이 (실제 일차 값은 그대로)
            TMP_FontAsset dayFont = HudDayFont();
            if (dayFont != null && faintText.font != dayFont)
                faintText.font = dayFont;   // 처음 한 프레임 다른 글꼴로 보이던 것 막음 (2026-12-24)
            faintText.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(1.1f);
        }

        // "여기서 살자." 뒤 순응 대사 (일반 게임의 침대 연속 잠과 같은 대사, 저절로 넘어감)
        foreach (DialogueLine line in Stage1Dialogues.BedSubmission())
        {
            if (line.text != null && line.text.Contains("철컥"))
                EXODSound.Play("door_lock");
            yield return Say(line.speakerName, line.text, 1.4f);
        }
        gameOverLineGroup.alpha = 0f;

        HandOff();
        ShowEnding(Stage1Dialogues.PotionEndingLine, Stage1Dialogues.PotionEndingTitle,
            Stage1Dialogues.PotionEndingSubtitle, EndingStyle.Submission);
    }

    private static TMP_FontAsset HudDayFont()
    {
        foreach (DayText hud in FindObjectsByType<DayText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hud != null && hud.DAY != null && hud.DAY.font != null)
                return hud.DAY.font;
        return null;
    }

    private static void SetHudDay(int day)
    {
        foreach (DayText hud in FindObjectsByType<DayText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hud != null && hud.DAY != null)
                hud.DAY.text = "DAY " + day;
    }

    // ─── 2. 반지 → 청혼 엔딩: 화장실, 금고 열린 채로 반지 (집지 않는다 없음) ───────────────

    private IEnumerator RingEndingRoutine()
    {
        gameOverLineGroup.alpha = 0f;
        yield return LeaveWalk();
        if (SliderManager.Instance != null)
            SliderManager.Instance.GoToRoom("화장실");
        yield return new WaitForSecondsRealtime(0.3f);

        RestroomGimmick restroom = FindFirstObjectByType<RestroomGimmick>(FindObjectsInactive.Include);
        HandOff();
        if (restroom != null)
            restroom.ForceRingForEnding();
        else
            ProposalEnding.Trigger();
    }

    // ─── 4. 젖은 수건 → 간호 엔딩 (조건: [이지] '여기까지 하시겠습니까?'에서 [아니요], 사용자 요청 2026-11-05) ───────────────

    private IEnumerator NursingFateRoutine()
    {
        gameOverLineGroup.alpha = 0f;
        yield return LeaveWalk();
        ClearChoices();
        RestoreLineBox();
        // 검은 화면은 그대로 두고, 간호 대사가 검은 화면 위에 보이도록 원래 층으로 (갈림길은 31000)
        overlayRoot.GetComponent<Canvas>().sortingOrder = 1000;
        isGameOver = false;
        ShowGameOver();   // 하트 0 / [예]와 같은 간호 엔딩 연출 (NursingRoutine)
    }

    // ─── 3. 주소지 → 탈출 엔딩: 실제 산책 → 부스가 화면 가운데에 오면 부스 창 → 1·1·9 자동 → 119 통화 → 탈출 엔딩 ───────────────

    private IEnumerator AddressEndingRoutine()
    {
        gameOverLineGroup.alpha = 0f;
        HandOff();   // 산책이 돌아가도록 게임 오버 상태를 풂 (하루 시간·위험도는 BoothMode.ForcingEnding으로 멈춤)
        BoothEscapeDriver.Run();
        yield break;
    }

    // [다시 시작]: 이지/하드를 다시 고른 뒤 처음부터 (사용자 요청 2026-11-03)
    public void Restart()
    {
        DifficultyPicker.Show(easy =>
        {
            GameDifficulty.IsEasy = easy;
            GameRecord.StartRun();   // 같은 닉네임으로 새 판 기록
            ResetRunState();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        });
    }

    public void BackToLobby()
    {
        ResetRunState();
        SceneManager.LoadScene(LobbySceneName);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 씬을 다시 불러와도 남아 있는 진행 상황을 지웁니다.
    private static void ResetRunState()
    {
        // 엔딩 수집 기록만 남기고 이번 판 진행을 모두 지움 (RunReset, 2026-11-03)
        RunReset.ResetAll();
    }

    private static void CloseOtherUi()
    {
        if (InspectionManager.Instance != null && InspectionManager.Instance.IsOpen)
            InspectionManager.Instance.Close();

        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen)
            DialogueManager.Instance.ForceCloseDialogue();
    }

    // ═══════════════════════════════════════════════════
    //  UI 만들기
    // ═══════════════════════════════════════════════════

    private void BuildUi()
    {
        overlayRoot = new GameObject(
            "기절·게임오버 화면",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        // 하트 HUD, 퀵슬롯, 대화창보다 위에 그립니다.
        Canvas canvas = overlayRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        CanvasScaler scaler = overlayRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 전체 화면 검은 막 (뒤쪽 클릭도 막습니다)
        blackout = CreateImage("암전", overlayRoot.transform, Color.black);
        Stretch(blackout.rectTransform);
        SetAlpha(blackout, 0f);

        // 엔딩 컷신 그림 (암전 위, 마지막 대사 아래)
        endingCutscene = new GameObject("엔딩 컷신", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        endingCutscene.transform.SetParent(overlayRoot.transform, false);
        Stretch(endingCutscene.rectTransform);
        endingCutscene.raycastTarget = false;
        endingCutscene.gameObject.SetActive(false);
        // 컷신 그림이 다른 그림으로 천천히 바뀔 때 위에 겹치는 그림 (청혼 엔딩 색 → 무채색)
        endingCutsceneNext = new GameObject("엔딩 컷신 (바뀌는 그림)", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        endingCutsceneNext.transform.SetParent(endingCutscene.transform, false);
        Stretch(endingCutsceneNext.rectTransform);
        endingCutsceneNext.raycastTarget = false;
        endingCutsceneNext.gameObject.SetActive(false);

        BuildProposalWedding();

        faintText = CreateText("기절 문구", overlayRoot.transform, Stage1Dialogues.FaintText, 44f,
            new Color(0.85f, 0.85f, 0.85f, 1f));
        Stretch(faintText.rectTransform);

        BuildGameOverLine();
        BuildGameOverPanel();

        faintText.gameObject.SetActive(false);
        overlayRoot.SetActive(false);
    }

    private void BuildGameOverLine()
    {
        gameOverLineRoot = new GameObject("게임 오버 대사", typeof(RectTransform), typeof(CanvasGroup));
        gameOverLineRoot.transform.SetParent(overlayRoot.transform, false);
        Stretch(gameOverLineRoot.GetComponent<RectTransform>());
        gameOverLineGroup = gameOverLineRoot.GetComponent<CanvasGroup>();
        gameOverLineGroup.alpha = 0f;

        Sprite sprite = DialoguePortrait.LoadPortrait();
        if (sprite != null)
        {
            gameOverPortrait = CreateImage("여자친구", gameOverLineRoot.transform, Color.white);
            gameOverPortrait.sprite = sprite;
            gameOverPortrait.preserveAspect = true;
            gameOverPortrait.raycastTarget = false;

            RectTransform rect = gameOverPortrait.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            float height = 820f;
            rect.sizeDelta = new Vector2(height * sprite.rect.width / sprite.rect.height, height);
            rect.anchoredPosition = new Vector2(0f, 120f);
        }

        // 초상화 아래쪽을 아래로 갈수록 어둡게 덮어 글자가 잘 보이게 합니다.
        Image shade = CreateImage("글자 배경", gameOverLineRoot.transform, new Color(0f, 0f, 0f, 0.92f));
        shade.sprite = CreateFadeUpSprite();
        shade.raycastTarget = false;
        RectTransform shadeRect = shade.rectTransform;
        shadeRect.anchorMin = new Vector2(0f, 0f);
        shadeRect.anchorMax = new Vector2(1f, 0f);
        shadeRect.pivot = new Vector2(0.5f, 0f);
        shadeRect.sizeDelta = new Vector2(0f, 420f);
        shadeRect.anchoredPosition = Vector2.zero;

        // 게임 대화창과 같은 상자 (그림·위치는 띄울 때 MatchTeamDialogueBox가 실제 대화창에 맞춤)
        gameOverLineBox = CreateImage("대화창", gameOverLineRoot.transform, new Color(0.95f, 0.93f, 0.92f, 1f));
        gameOverLineBox.raycastTarget = false;
        RectTransform boxRect = gameOverLineBox.rectTransform;
        boxRect.anchorMin = boxRect.anchorMax = new Vector2(0.5f, 0f);
        boxRect.sizeDelta = new Vector2(1500f, 240f);
        boxRect.anchoredPosition = new Vector2(0f, 150f);

        gameOverNameBox = CreateImage("이름표", gameOverLineRoot.transform, new Color(0.95f, 0.93f, 0.92f, 1f));
        gameOverNameBox.raycastTarget = false;
        RectTransform nameBoxRect = gameOverNameBox.rectTransform;
        nameBoxRect.anchorMin = nameBoxRect.anchorMax = new Vector2(0.5f, 0f);
        nameBoxRect.sizeDelta = new Vector2(260f, 72f);
        nameBoxRect.anchoredPosition = new Vector2(-600f, 290f);

        gameOverNameText = CreateText("이름", gameOverNameBox.transform, Stage1Dialogues.Girlfriend, 38f,
            new Color(1f, 0f, 0f, 1f));
        Stretch(gameOverNameText.rectTransform);

        gameOverLineText = CreateText("대사", gameOverLineBox.transform, Stage1Dialogues.GameOverLine, 52f,
            new Color(0.47f, 0.18f, 0.18f, 1f));
        Stretch(gameOverLineText.rectTransform);
        gameOverLineText.margin = new Vector4(70f, 30f, 70f, 30f);

        gameOverLineRoot.SetActive(false);
    }

    private void BuildGameOverPanel()
    {
        // 화려한 엔딩 화면 (EndingScreen.cs): 제목·설명·[다시 시작]/[로비로]/[게임 종료]
        endingScreen = EndingScreen.Create(overlayRoot.transform, Restart, BackToLobby, QuitGame);
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    // 실제 게임 대화창(DialogueManager)의 그림·위치·글자색을 그대로 가져옵니다. 없으면 기본 모양을 씁니다.
    private void MatchTeamDialogueBox()
    {
        DialogueManager dialogue = DialogueManager.Instance;
        if (dialogue == null)
            return;

        CopyBox(dialogue.DialoguePanelRect, gameOverLineBox);
        CopyBox(dialogue.NamePanelRect, gameOverNameBox);

        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        TextMeshProUGUI teamLine = typeof(DialogueManager).GetField("dialogueText", flags)?.GetValue(dialogue) as TextMeshProUGUI;
        TextMeshProUGUI teamName = typeof(DialogueManager).GetField("nameText", flags)?.GetValue(dialogue) as TextMeshProUGUI;
        if (teamLine != null)
        {
            gameOverLineText.color = teamLine.color;
            gameOverLineText.font = teamLine.font;
        }
        if (teamName != null)
        {
            gameOverNameText.color = teamName.color;
            gameOverNameText.font = teamName.font;
        }

        // 새 대화창(DialogueSkin): 이름표 바탕 없이 이름은 대화창 안 왼쪽 분홍 글씨, 대사는 그 오른쪽 위부터
        if (DialogueSkin.Enabled)
        {
            gameOverNameBox.color = new Color(0f, 0f, 0f, 0f);
            gameOverNameText.color = DialogueSkin.NameColor;
            gameOverNameText.alignment = TextAlignmentOptions.TopLeft;
            gameOverNameText.fontSize = DialogueSkin.FontSize;
            gameOverLineText.alignment = TextAlignmentOptions.TopLeft;
            gameOverLineText.fontSize = DialogueSkin.FontSize;
            gameOverLineText.margin = new Vector4(DialogueSkin.TextLeft, DialogueSkin.TextTop, DialogueSkin.TextRight, DialogueSkin.TextBottom);
        }
    }

    private static void CopyBox(RectTransform source, Image target)
    {
        if (source == null || target == null)
            return;

        Image sourceImage = source.GetComponent<Image>();
        if (sourceImage != null && sourceImage.sprite != null)
        {
            target.sprite = sourceImage.sprite;
            target.type = sourceImage.type;
            target.color = new Color(sourceImage.color.r, sourceImage.color.g, sourceImage.color.b, 1f);
            target.preserveAspect = sourceImage.preserveAspect;
        }

        // 같은 화면 자리에 놓기 (두 캔버스 모두 화면 덮개 방식)
        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners);
        RectTransform parent = (RectTransform)target.rectTransform.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, corners[0], null, out Vector2 min);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, corners[2], null, out Vector2 max);
        if ((max - min).sqrMagnitude < 1f)
            return;

        RectTransform rect = target.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = (min + max) * 0.5f - parent.rect.center;
        rect.sizeDelta = max - min;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string value, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyles.Normal;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;

        // 방 이름 글자와 같은 폰트(Galmuri9)를 사용합니다.
        TextMeshProUGUI roomText = SliderManager.Instance != null ? SliderManager.Instance.roomNameText : null;
        if (roomText != null && roomText.font != null)
            text.font = roomText.font;

        return text;
    }

    // 아래는 불투명하고 위로 갈수록 투명해지는 세로 그라데이션
    private static Sprite CreateFadeUpSprite()
    {
        const int height = 64;
        Texture2D texture = new Texture2D(1, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < height; y++)
        {
            float alpha = Mathf.SmoothStep(1f, 0f, y / (height - 1f));
            texture.SetPixel(0, y, new Color(1f, 1f, 1f, alpha));
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private static IEnumerator Fade(Graphic graphic, float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(graphic, Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        SetAlpha(graphic, to);
    }

    private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        group.alpha = to;
    }

    // Play 중 Inspector의 ⋮ 메뉴에서 실행해 기절 연출을 확인합니다.
    [ContextMenu("기절 테스트")]
    private void TestFaint()
    {
        Faint();
    }

    [ContextMenu("게임 오버 테스트")]
    private void TestGameOver()
    {
        ShowGameOver();
    }
}
