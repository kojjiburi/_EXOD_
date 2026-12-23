using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 시작 화면(StartScenes)을 만듭니다. UI는 실행 중에 자동으로 만들어집니다.
/// - 배경: 어두운 침실, 붉은빛이 새어 나오는 문 (Resources/EXODStage1/StartBackground.png)
/// - 고장 난 형광등처럼 깜빡이고, 가끔 문 앞에 여자친구 실루엣이 스쳐 지나갑니다.
/// - 제목이 가끔 지직거립니다. (제목은 GameTitle, 부제는 Subtitle에서 바꿉니다)
/// - 메뉴: 시작하기 / 설정(음량) / 종료
/// - 시작하기: 암전 → "철컥" → 침실 씬
/// </summary>
public sealed class StartScreen : MonoBehaviour
{
    private const string GameTitle = "Exit or Die";
    private const string Subtitle = "No Exit My Love";   // (2026-12-19) "Nemo :" 뺌
    private const string TeamName = "TEAM EXOD";
    private const string StartSceneName = "StartScenes";
    private const string FirstStageSceneName = "SampleScene";

    private static readonly Color TextColor = new Color(0.78f, 0.74f, 0.76f, 1f);
    private static readonly Color HoverColor = new Color(0.88f, 0.12f, 0.18f, 1f);
    private static readonly Color TitleColor = new Color(0.62f, 0.04f, 0.08f, 1f);

    private TMP_FontAsset font;
    private RectTransform canvasRoot;
    private CanvasGroup menuGroup;
    private Image blackout;
    private Image flicker;
    private Image silhouette;
    private TextMeshProUGUI title;
    private TextMeshProUGUI titleGhostRed;
    private TextMeshProUGUI titleGhostCyan;
    private GameObject settingsPanel;
    private GameObject endingsPanel;
    private RectTransform endingsWindow;
    private bool isStarting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHandler()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == StartSceneName && FindFirstObjectByType<StartScreen>() == null)
            new GameObject("시작 화면").AddComponent<StartScreen>();
    }

    private void Start()
    {
        // 예전 시작 버튼(스프라이트)은 숨기고 새 메뉴를 씁니다.
        GameObject oldButton = GameObject.Find("StartButton");
        if (oldButton != null)
            oldButton.SetActive(false);

        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        font = EXODUiAssets.Font;
        BuildUi();

        EXODSound.PlayAmbience("ambience_drone", 0.5f, 2f);
        EXODSound.PlayHeartbeat(0.6f, 0.85f, 2f);

        StartCoroutine(FadeImage(blackout, 1f, 0f, 1.5f));
        StartCoroutine(FlickerLoop());
        StartCoroutine(TitleGlitchLoop());
    }

    private void Update()
    {
        if (IsBoothPinOpen)
        {
            UpdateBoothPinKeys();
            return;
        }
        if (settingsPanel != null && settingsPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            CloseSettings();
        if (endingsPanel != null && endingsPanel.activeSelf && !endingsAutoStart && Input.GetKeyDown(KeyCode.Escape))
            CloseEndings();
        if (difficultyPanel != null && difficultyPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            CloseDifficulty();
        if (recordPanel != null && recordPanel.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                CloseRecordInput();
            else if (Input.GetKeyDown(KeyCode.Tab))
                (nicknameInput.isFocused ? studentIdInput : nicknameInput).ActivateInputField();
        }
    }

    // ═══════════════════════════════════════════════════
    //  메뉴 동작
    // ═══════════════════════════════════════════════════

    private void OnStartClicked()
    {
        if (isStarting)
            return;

        // 난이도(이지 / 하드) → 기록용 닉네임·학번이름 → 시작 (팀원 점수 공식 그림 순서)
        difficultyPanel.SetActive(true);
        menuGroup.interactable = false;
    }

    private void StartWithDifficulty(bool easy)
    {
        if (isStarting)
            return;

        GameDifficulty.IsEasy = easy;
        difficultyPanel.SetActive(false);
        // 닉네임·학번이름 기록은 부스 운영 모드에서만 받음 (사용자 요청 2026-12-19)
        if (BoothMode.IsOn)
            OpenRecordInput();
        else
            StartCoroutine(EndingsThenStart());
    }

    // 닉네임·학번이름까지 적으면 진짜 시작 (보이지 않는 기록 타이머도 여기서 시작)
    private void BeginGame()
    {
        if (isStarting)
            return;
        GameRecord.StartRun();
        BoothMode.StartTimer(GameDifficulty.IsEasy);   // 부스 운영 모드면 제한시간 시작
        isStarting = true;
        StartCoroutine(StartGameRoutine());
    }

    private void CloseDifficulty()
    {
        difficultyPanel.SetActive(false);
        menuGroup.interactable = true;
    }

    // ─── 기록 입력 창 (닉네임 + 학번이름, GameRecord, 사용자 요청 2026-12-18) ───

    private GameObject recordPanel;
    private TMP_InputField nicknameInput;
    private TMP_InputField studentIdInput;
    private TextMeshProUGUI recordHint;

    private void OpenRecordInput()
    {
        nicknameInput.text = GameRecord.Nickname;
        studentIdInput.text = GameRecord.StudentId;
        recordHint.text = "순위표에는 닉네임만 나와요.";
        recordHint.color = TextColor;
        recordPanel.SetActive(true);
        nicknameInput.ActivateInputField();
    }

    // [뒤로]: 난이도 고르기로 돌아감
    private void CloseRecordInput()
    {
        recordPanel.SetActive(false);
        difficultyPanel.SetActive(true);
    }

    private void ConfirmRecordInput()
    {
        string nickname = GameRecord.Clean(nicknameInput.text);
        string studentId = GameRecord.Clean(studentIdInput.text, GameRecord.StudentIdMaxLength);
        if (string.IsNullOrEmpty(nickname) || string.IsNullOrEmpty(studentId))
        {
            recordHint.text = string.IsNullOrEmpty(nickname) ? "닉네임을 입력해 주세요." : "학번이름을 입력해 주세요. (예: 10716홍길동)";
            recordHint.color = new Color(0.95f, 0.35f, 0.45f, 1f);
            (string.IsNullOrEmpty(nickname) ? nicknameInput : studentIdInput).ActivateInputField();
            return;
        }

        // 중복 닉네임 금지: 시트에 같은 닉네임이 있으면 다시 입력 (확인 못 하면 그냥 진행)
        if (checkingNickname)
            return;
        checkingNickname = true;
        recordHint.text = "닉네임 확인 중…";
        recordHint.color = TextColor;
        StartCoroutine(GameRecord.CheckNicknameTaken(nickname, taken =>
        {
            checkingNickname = false;
            if (recordPanel == null || !recordPanel.activeInHierarchy)
                return;
            if (taken == true)
            {
                recordHint.text = "이미 있는 닉네임이에요. 다른 닉네임을 입력해 주세요.";
                recordHint.color = new Color(0.95f, 0.35f, 0.45f, 1f);
                nicknameInput.ActivateInputField();
                return;
            }

            GameRecord.Nickname = nickname;
            GameRecord.StudentId = studentId;
            recordPanel.SetActive(false);
            // (2026-12-19 사용자 요청) 시작하기 전에 엔딩 목록을 잠깐 보여 주고, 지지직 사라지면서 바로 시작
            StartCoroutine(EndingsThenStart());
        }));
    }

    private bool checkingNickname;

    private void BuildRecordPanel()
    {
        Image dim = CreateImage("기록 입력", canvasRoot, new Color(0f, 0f, 0f, 0.8f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        recordPanel = dim.gameObject;

        Image window = CreateImage("기록 입력 창", dim.rectTransform, new Color(0.07f, 0.04f, 0.05f, 1f));
        Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(900f, 600f), new Vector2(0f, 230f));   // [터치] 아래 화면 키보드 자리만큼 위로
        Outline outline = window.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.06f, 0.1f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI heading = CreateText("제목", window.rectTransform, "기록 남기기", 52f, TitleColor);
        Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(800f, 90f), new Vector2(0f, -70f));

        nicknameInput = CreateRecordField(window.rectTransform, "닉네임", "순위표에 나올 이름", GameRecord.NicknameMaxLength, 95f);
        studentIdInput = CreateRecordField(window.rectTransform, "학번이름", "예: 10716홍길동", GameRecord.StudentIdMaxLength, -35f);
        nicknameInput.onSubmit.AddListener(_ => studentIdInput.ActivateInputField());
        studentIdInput.onSubmit.AddListener(_ => ConfirmRecordInput());
        // [터치] 노트북 화면 공유 터치 모니터에선 윈도우 키보드가 안 떠서 화면 키보드를 붙임 (2026-12-23)
        TouchKeyboard.Create(dim.rectTransform, font, new[] { nicknameInput, studentIdInput }, ConfirmRecordInput);

        recordHint = CreateText("안내", window.rectTransform, string.Empty, 24f, TextColor);
        Place(recordHint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(800f, 40f), new Vector2(0f, -125f));

        CreateRecordButton(window.rectTransform, "시작", new Vector2(-120f, 60f), ConfirmRecordInput);
        CreateRecordButton(window.rectTransform, "뒤로", new Vector2(120f, 60f), CloseRecordInput);

        recordPanel.SetActive(false);
    }

    private TMP_InputField CreateRecordField(RectTransform parent, string label, string placeholderText, int limit, float y)
    {
        TextMeshProUGUI title = CreateText(label + " 글자", parent, label, 30f, TextColor);
        title.alignment = TextAlignmentOptions.Right;
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(180f, 80f), new Vector2(-280f, y));

        Image box = CreateImage(label + " 입력칸", parent, new Color(0.16f, 0.10f, 0.12f, 1f));
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(440f, 80f), new Vector2(60f, y));
        Outline boxOutline = box.gameObject.AddComponent<Outline>();
        boxOutline.effectColor = new Color(0.45f, 0.06f, 0.1f, 1f);
        boxOutline.effectDistance = new Vector2(2f, -2f);

        RectTransform area = new GameObject("글자 영역", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        area.SetParent(box.rectTransform, false);
        Stretch(area);
        area.offsetMin = new Vector2(18f, 6f);
        area.offsetMax = new Vector2(-18f, -6f);

        TextMeshProUGUI placeholder = CreateText("자리 표시", area, placeholderText, 30f, new Color(0.55f, 0.5f, 0.52f, 0.6f));
        Stretch(placeholder.rectTransform);
        placeholder.alignment = TextAlignmentOptions.Left;
        TextMeshProUGUI text = CreateText("입력 글자", area, string.Empty, 34f, Color.white);
        Stretch(text.rectTransform);
        text.alignment = TextAlignmentOptions.Left;
        text.raycastTarget = false;

        TMP_InputField input = box.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.characterLimit = limit;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = Color.white;
        input.customCaretColor = true;
        input.selectionColor = new Color(0.62f, 0.2f, 0.26f, 0.5f);
        if (font != null)
            input.fontAsset = font;
        return input;
    }

    private void CreateRecordButton(RectTransform parent, string label, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        Image image = CreateImage(label, parent, Color.white);
        Place(image.rectTransform, new Vector2(0.5f, 0f), new Vector2(200f, 64f), position);
        Button button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.20f, 0.14f, 0.14f, 1f);
        colors.highlightedColor = new Color(0.45f, 0.16f, 0.20f, 1f);
        colors.pressedColor = new Color(0.62f, 0.20f, 0.26f, 1f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        EXODSound.AttachUiSounds(image.gameObject);
        TextMeshProUGUI text = CreateText("글자", image.rectTransform, label, 30f, Color.white);
        Stretch(text.rectTransform);
    }

    // ─── 난이도 고르기 창 ───────────────────────────────

    private GameObject difficultyPanel;

    private void BuildDifficultyPanel()
    {
        bool booth = BoothMode.IsOn;
        Image dim = CreateImage("난이도", canvasRoot, new Color(0f, 0f, 0f, 0.8f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        difficultyPanel = dim.gameObject;

        Image window = CreateImage("난이도 창", dim.rectTransform, new Color(0.07f, 0.04f, 0.05f, 1f));
        Place(window.rectTransform, new Vector2(0.5f, 0.5f), booth ? BoothMode.BoothWindowSize : new Vector2(1200f, 600f), Vector2.zero);
        Outline outline = window.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.06f, 0.1f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI heading = CreateText("제목", window.rectTransform, "난이도 선택", 52f, TitleColor);
        Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(800f, 90f), new Vector2(0f, -70f));

        if (booth)
        {
            // 부스 운영 모드: 제한시간·주의 문구가 들어간 큰 카드 (사용자 요청 2026-11-03)
            CreateDifficultyCard(window.rectTransform, new Vector2(-290f, 5f), "이지", null,
                new Color(0.55f, 0.85f, 0.65f, 1f), () => StartWithDifficulty(true), true);
            CreateDifficultyCard(window.rectTransform, new Vector2(290f, 5f), "하드", null,
                new Color(0.88f, 0.12f, 0.18f, 1f), () => StartWithDifficulty(false), false);
            BoothMode.AddStaffNote(window.rectTransform, font);
        }
        else
        {
            CreateDifficultyCard(window.rectTransform, new Vector2(-270f, -10f), "이지",
                "처음 하는 사람용\n짧게 끝낼 수 있어요", new Color(0.55f, 0.85f, 0.65f, 1f), () => StartWithDifficulty(true));
            CreateDifficultyCard(window.rectTransform, new Vector2(270f, -10f), "하드",
                "원래 난이도\n모든 단서를 직접 찾아야 해요", new Color(0.88f, 0.12f, 0.18f, 1f), () => StartWithDifficulty(false));
        }

        Image close = CreateImage("닫기", window.rectTransform, Color.white);
        Place(close.rectTransform, new Vector2(0.5f, 0f), new Vector2(200f, 64f), new Vector2(0f, 60f));
        Button closeButton = close.gameObject.AddComponent<Button>();
        ColorBlock colors = closeButton.colors;
        colors.normalColor = new Color(0.20f, 0.14f, 0.14f, 1f);
        colors.highlightedColor = new Color(0.45f, 0.16f, 0.20f, 1f);
        colors.pressedColor = new Color(0.62f, 0.20f, 0.26f, 1f);
        colors.selectedColor = colors.normalColor;
        closeButton.colors = colors;
        closeButton.onClick.AddListener(CloseDifficulty);
        EXODSound.AttachUiSounds(close.gameObject);
        TextMeshProUGUI closeText = CreateText("글자", close.rectTransform, "뒤로", 30f, Color.white);
        Stretch(closeText.rectTransform);

        difficultyPanel.SetActive(false);
    }

    private void CreateDifficultyCard(RectTransform parent, Vector2 position, string name, string desc, Color accent,
        UnityEngine.Events.UnityAction onClick, bool? boothEasy = null)
    {
        Image card = CreateImage(name, parent, new Color(0.13f, 0.08f, 0.10f, 1f));
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), boothEasy.HasValue ? BoothMode.BoothCardSize : new Vector2(460f, 260f), position);
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = accent;
        outline.effectDistance = new Vector2(3f, -3f);

        Button button = card.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.6f, 1.3f, 1.4f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.colorMultiplier = 2f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        EXODSound.AttachUiSounds(card.gameObject);

        if (boothEasy.HasValue)
        {
            BoothMode.FillDifficultyCard(card.rectTransform, boothEasy.Value, accent, font);
            return;
        }

        TextMeshProUGUI title = CreateText("이름", card.rectTransform, name, 64f, accent);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(420f, 100f), new Vector2(0f, -70f));
        TextMeshProUGUI description = CreateText("설명", card.rectTransform, desc, 28f, TextColor);
        Place(description.rectTransform, new Vector2(0.5f, 0f), new Vector2(420f, 110f), new Vector2(0f, 75f));
    }

    private IEnumerator StartGameRoutine()
    {
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        EXODSound.StopHeartbeat(0.8f);

        yield return FadeImage(blackout, 0f, 1f, 1f);

        EXODSound.Play("door_lock");
        yield return new WaitForSecondsRealtime(1.5f);

        SceneManager.LoadScene(FirstStageSceneName);
    }

    private void OpenSettings()
    {
        settingsPanel.SetActive(true);
        menuGroup.interactable = false;
    }

    private void CloseSettings()
    {
        settingsPanel.SetActive(false);
        menuGroup.interactable = true;
    }

    private void OpenEndings()
    {
        BuildEndingCards();
        endingsPanel.SetActive(true);
        menuGroup.interactable = false;
    }

    private void CloseEndings()
    {
        endingsPanel.SetActive(false);
        menuGroup.interactable = true;
    }

    private const float EndingsPreviewSeconds = 3f;    // 시작 전 엔딩 목록을 보여 주는 시간 (0.6초 뒤부터 클릭·키로 넘김)
    private const float EndingsGlitchSeconds = 0.9f;   // 마지막 큰 지지직 (사라짐)
    private bool endingsAutoStart;
    private const string StartEndingsPreviewPath = "EXODStage1/StartEndingsPreview";   // 시작할 때 잠깐 보이는 엔딩 카드 콜라주 (사용자 그림 2026-12-23)
    private TextMeshProUGUI endingsCloseText;

    // 난이도·닉네임을 고른 뒤: 엔딩 목록이 지지직지지직 보이다가 → 마지막에 크게 지지직하며 사라짐 → 게임 시작
    private IEnumerator EndingsThenStart()
    {
        endingsAutoStart = true;
        // (2026-12-23 사용자 그림) 엔딩 목록 대신 지지직거리는 엔딩 카드 콜라주 그림을 보여 줌. 그림이 없으면 예전처럼 엔딩 목록
        Texture2D previewTexture = Resources.Load<Texture2D>(StartEndingsPreviewPath);
        GameObject panelObj;
        RectTransform win;
        GameObject closeButton = null;
        if (previewTexture != null)
        {
            Image dim = CreateImage("시작 엔딩 미리보기", canvasRoot, new Color(0f, 0f, 0f, 0.88f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            panelObj = dim.gameObject;
            GameObject pic = new GameObject("그림", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            pic.transform.SetParent(panelObj.transform, false);
            win = pic.GetComponent<RectTransform>();
            win.anchorMin = Vector2.zero;
            win.anchorMax = Vector2.one;
            win.offsetMin = win.offsetMax = Vector2.zero;
            RawImage raw = pic.GetComponent<RawImage>();
            raw.texture = previewTexture;
            raw.raycastTarget = false;
            panelObj.transform.SetAsLastSibling();
        }
        else
        {
            OpenEndings();
            closeButton = endingsCloseText.transform.parent.gameObject;
            closeButton.SetActive(false);
            panelObj = endingsPanel;
            win = endingsWindow;
        }

        CanvasGroup fade = panelObj.GetComponent<CanvasGroup>();
        if (fade == null)
            fade = panelObj.AddComponent<CanvasGroup>();
        Vector2 home = win.anchoredPosition;

        // 보이는 동안: 작은 지지직이 가끔
        float nextSmall = Random.Range(0.25f, 0.5f);
        float smallUntil = -1f;
        float nextJump = 0f;
        for (float t = 0f; t < EndingsPreviewSeconds; t += Time.unscaledDeltaTime)
        {
            if (t > 0.6f && (Input.anyKeyDown || Input.GetMouseButtonDown(0)))
                break;
            if (t >= nextSmall)
            {
                EXODSound.Play("glitch", 0.35f);
                smallUntil = t + Random.Range(0.12f, 0.22f);
                nextSmall = t + Random.Range(0.5f, 0.9f);
            }
            if (t < smallUntil)
            {
                if (t >= nextJump)
                {
                    win.anchoredPosition = home + new Vector2(Random.Range(-14f, 14f), Random.Range(-4f, 4f));
                    win.localScale = new Vector3(Random.Range(1f, 1.03f), Random.Range(0.97f, 1.01f), 1f);
                    fade.alpha = Random.value < 0.3f ? 0.55f : Random.Range(0.8f, 1f);
                    nextJump = t + Random.Range(0.025f, 0.05f);
                }
            }
            else
            {
                win.anchoredPosition = home;
                win.localScale = Vector3.one;
                fade.alpha = 1f;
            }
            yield return null;
        }

        // 마지막: 크게 지지직 → 가로 한 줄로 찌그러지며 꺼짐 (옛날 TV 꺼지듯)
        EXODSound.Play("glitch");
        EXODSound.Play("tv_noise", 0.6f);
        nextJump = 0f;
        for (float t = 0f; t < EndingsGlitchSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / EndingsGlitchSeconds;
            if (k < 0.75f)
            {
                if (t >= nextJump)
                {
                    win.anchoredPosition = home + new Vector2(Random.Range(-90f, 90f), Random.Range(-24f, 24f));
                    win.localScale = new Vector3(Random.Range(0.95f, 1.25f), Random.Range(0.7f, 1.1f), 1f);
                    fade.alpha = Random.value < 0.35f ? 0.05f : Random.Range(0.5f, 1f);
                    nextJump = t + Random.Range(0.02f, 0.045f);
                }
            }
            else
            {
                float q = (k - 0.75f) / 0.25f;
                win.anchoredPosition = home;
                win.localScale = new Vector3(Mathf.Lerp(1.2f, 0f, q * q), Mathf.Lerp(0.02f, 0.005f, q), 1f);
                fade.alpha = 1f - q * 0.3f;
            }
            yield return null;
        }

        if (previewTexture != null)
        {
            Destroy(panelObj);
        }
        else
        {
            endingsPanel.SetActive(false);
            endingsWindow.anchoredPosition = home;
            endingsWindow.localScale = Vector3.one;
            fade.alpha = 1f;
            closeButton.SetActive(true);
        }
        endingsAutoStart = false;
        BeginGame();
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ═══════════════════════════════════════════════════
    //  연출
    // ═══════════════════════════════════════════════════

    // 고장 난 형광등처럼 불규칙하게 깜빡입니다. 세 번에 한 번은 문 앞에 실루엣이 비칩니다.
    private IEnumerator FlickerLoop()
    {
        yield return new WaitForSecondsRealtime(4f);

        int count = 0;
        while (!isStarting)
        {
            bool withSilhouette = ++count % 3 == 0;
            float[] pattern = { 0.55f, 0.1f, 0.75f, 0f };
            for (int i = 0; i < pattern.Length; i++)
            {
                SetAlpha(flicker, pattern[i]);
                if (withSilhouette && i == 1)
                    ShowSilhouette(true);
                yield return new WaitForSecondsRealtime(Random.Range(0.04f, 0.11f));
            }

            if (withSilhouette)
            {
                EXODSound.Play("glitch", 0.5f);
                yield return new WaitForSecondsRealtime(0.35f);
                SetAlpha(flicker, 0.8f);
                ShowSilhouette(false);
                yield return new WaitForSecondsRealtime(0.08f);
                SetAlpha(flicker, 0f);
            }

            yield return new WaitForSecondsRealtime(Random.Range(3f, 7f));
        }
    }

    private void ShowSilhouette(bool visible)
    {
        if (silhouette != null)
            silhouette.gameObject.SetActive(visible);
    }

    // 제목은 늘 붉은색·푸른색 잔상으로 살짝 갈라진 채 떨리고, 가끔 크게 지직거립니다.
    private IEnumerator TitleGlitchLoop()
    {
        Vector2 home = title.rectTransform.anchoredPosition;

        while (true)
        {
            // 평소: 약한 글리치를 계속 (가끔 한 번씩 툭 튀기)
            float calmEnd = Time.unscaledTime + Random.Range(1.5f, 4f);
            while (Time.unscaledTime < calmEnd)
            {
                bool jump = Random.value < 0.08f;
                float shake = jump ? 6f : 1.5f;
                title.rectTransform.anchoredPosition = home + new Vector2(Random.Range(-shake, shake), 0f);
                titleGhostRed.rectTransform.anchoredPosition = home + new Vector2(Random.Range(-7f, -3f), Random.Range(-1.5f, 1.5f));
                titleGhostCyan.rectTransform.anchoredPosition = home + new Vector2(Random.Range(3f, 7f), Random.Range(-1.5f, 1.5f));
                SetAlpha(titleGhostRed, Random.Range(0.3f, 0.45f));
                SetAlpha(titleGhostCyan, Random.Range(0.2f, 0.35f));
                title.enabled = true;
                yield return new WaitForSecondsRealtime(Random.Range(0.05f, 0.09f));
            }

            if (Random.value < 0.5f)
                EXODSound.Play("glitch", 0.35f);

            float end = Time.unscaledTime + Random.Range(0.12f, 0.25f);
            while (Time.unscaledTime < end)
            {
                title.rectTransform.anchoredPosition = home + new Vector2(Random.Range(-10f, 10f), 0f);
                titleGhostRed.rectTransform.anchoredPosition = home + new Vector2(Random.Range(-18f, -6f), Random.Range(-3f, 3f));
                titleGhostCyan.rectTransform.anchoredPosition = home + new Vector2(Random.Range(6f, 18f), Random.Range(-3f, 3f));
                SetAlpha(titleGhostRed, 0.7f);
                SetAlpha(titleGhostCyan, 0.5f);
                title.enabled = Random.value > 0.15f;
                yield return new WaitForSecondsRealtime(0.03f);
            }

            title.enabled = true;
            title.rectTransform.anchoredPosition = home;
        }
    }

    // ═══════════════════════════════════════════════════
    //  UI 만들기
    // ═══════════════════════════════════════════════════

    private void BuildUi()
    {
        GameObject root = new GameObject(
            "시작 화면 UI",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRoot = root.GetComponent<RectTransform>();

        Image background = CreateImage("배경", canvasRoot, Color.black);
        Stretch(background.rectTransform);

        RectTransform room = BuildRoomBackground();
        BuildSilhouette(room);

        flicker = CreateImage("깜빡임", canvasRoot, Color.black);
        Stretch(flicker.rectTransform);
        SetAlpha(flicker, 0f);

        BuildTitle();
        BuildMenu();

        TextMeshProUGUI team = CreateText("팀 이름", canvasRoot, TeamName, 24f, new Color(0.35f, 0.33f, 0.34f, 1f));
        Place(team.rectTransform, new Vector2(1f, 0f), new Vector2(400f, 50f), new Vector2(-230f, 50f));
        team.alignment = TextAlignmentOptions.Right;

        BuildBoothSwitch();
        BuildSettingsPanel();
        BuildEndingsPanel();
        BuildDifficultyPanel();
        BuildRecordPanel();

        blackout = CreateImage("암전", canvasRoot, Color.black);
        Stretch(blackout.rectTransform);
        blackout.raycastTarget = false;
    }

    // ─── 부스 운영 스위치 (왼쪽 아래, 사용자 요청 2026-11-03) ───────────────

    private Image boothTrack;
    private RectTransform boothKnob;
    private TextMeshProUGUI boothState;
    private bool boothSwitching;

    private void BuildBoothSwitch()
    {
        Image hit = CreateImage("부스 운영 스위치", canvasRoot, new Color(0f, 0f, 0f, 0.35f));
        Place(hit.rectTransform, new Vector2(0f, 0f), new Vector2(330f, 74f), new Vector2(200f, 60f));
        Button button = hit.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(OnBoothSwitchClicked);   // 비밀번호 5231을 맞혀야 바뀜
        EXODSound.AttachUiSounds(hit.gameObject);

        TextMeshProUGUI label = CreateText("글자", hit.rectTransform, "부스 운영", 30f, TextColor);
        Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f, 60f), new Vector2(92f, 0f));

        boothTrack = CreateImage("스위치 바탕", hit.rectTransform, Color.white);
        Place(boothTrack.rectTransform, new Vector2(0f, 0.5f), new Vector2(84f, 40f), new Vector2(222f, 0f));
        boothTrack.raycastTarget = false;
        Image knob = CreateImage("스위치 손잡이", boothTrack.rectTransform, Color.white);
        boothKnob = knob.rectTransform;
        boothKnob.anchorMin = boothKnob.anchorMax = new Vector2(0.5f, 0.5f);
        boothKnob.sizeDelta = new Vector2(32f, 32f);
        knob.raycastTarget = false;

        boothState = CreateText("상태", hit.rectTransform, "", 24f, TextColor);
        Place(boothState.rectTransform, new Vector2(0f, 0.5f), new Vector2(60f, 40f), new Vector2(295f, 0f));
        RefreshBoothSwitch();
    }

    private void RefreshBoothSwitch()
    {
        bool on = BoothMode.IsOn;
        boothTrack.color = on ? new Color(0.62f, 0.04f, 0.08f, 1f) : new Color(0.25f, 0.22f, 0.23f, 1f);
        boothKnob.anchoredPosition = new Vector2(on ? 22f : -22f, 0f);
        boothState.text = on ? "ON" : "OFF";
        boothState.color = on ? HoverColor : new Color(0.5f, 0.47f, 0.48f, 1f);
    }

    // ─── 부스 운영 스위치 비밀번호 (관람객이 못 바꾸게, 사용자 요청 2026-11-04) ───
    private const string BoothPassword = "5231";
    private GameObject boothPinPanel;
    private TextMeshProUGUI boothPinDisplay;
    private TextMeshProUGUI boothPinMessage;
    private string boothPinInput = "";

    private bool IsBoothPinOpen => boothPinPanel != null && boothPinPanel.activeSelf;

    // 스위치를 누르면 먼저 비밀번호 창
    private void OnBoothSwitchClicked()
    {
        if (boothSwitching || isStarting || !menuGroup.interactable || IsBoothPinOpen)
            return;
        if (boothPinPanel == null)
            BuildBoothPinPanel();
        boothPinInput = "";
        boothPinMessage.text = "비밀번호를 입력하세요";
        boothPinMessage.color = TextColor;
        RefreshBoothPin();
        boothPinPanel.transform.SetAsLastSibling();
        if (blackout != null)
            blackout.transform.SetAsLastSibling();   // 암전은 늘 맨 위
        boothPinPanel.SetActive(true);
    }

    private void BuildBoothPinPanel()
    {
        Image dim = CreateImage("부스 운영 비밀번호", canvasRoot, new Color(0f, 0f, 0f, 0.75f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        boothPinPanel = dim.gameObject;

        Image window = CreateImage("창", dim.rectTransform, new Color(0.07f, 0.04f, 0.05f, 1f));
        Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(520f, 720f), Vector2.zero);
        Outline outline = window.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.06f, 0.1f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI heading = CreateText("제목", window.rectTransform, "부스 운영 모드", 44f, TitleColor);
        Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(480f, 64f), new Vector2(0f, 300f));

        boothPinMessage = CreateText("안내", window.rectTransform, "", 26f, TextColor);
        Place(boothPinMessage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(480f, 40f), new Vector2(0f, 245f));

        Image box = CreateImage("입력칸", window.rectTransform, new Color(0.13f, 0.08f, 0.10f, 1f));
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(360f, 80f), new Vector2(0f, 170f));
        boothPinDisplay = CreateText("숫자", box.rectTransform, "", 48f, Color.white);
        Stretch(boothPinDisplay.rectTransform);

        // 1~9, 지우기, 0, 확인
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "지우기", "0", "확인" };
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            Vector2 pos = new Vector2(-120f + (i % 3) * 120f, 75f - (i / 3) * 95f);
            CreatePinButton(window.rectTransform, key, new Vector2(108f, 84f), pos, key.Length == 1 ? 40f : 26f,
                () => OnBoothPinKey(key));
        }

        CreatePinButton(window.rectTransform, "취소", new Vector2(200f, 60f), new Vector2(0f, -310f), 28f, CloseBoothPin);
        boothPinPanel.SetActive(false);
    }

    private void CreatePinButton(RectTransform parent, string label, Vector2 size, Vector2 pos, float fontSize, UnityEngine.Events.UnityAction onClick)
    {
        Image img = CreateImage(label, parent, Color.white);
        Place(img.rectTransform, new Vector2(0.5f, 0.5f), size, pos);
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock c = b.colors;
        c.normalColor = new Color(0.20f, 0.14f, 0.14f, 1f);
        c.highlightedColor = new Color(0.45f, 0.16f, 0.20f, 1f);
        c.pressedColor = new Color(0.62f, 0.20f, 0.26f, 1f);
        c.selectedColor = c.normalColor;
        b.colors = c;
        b.onClick.AddListener(onClick);
        EXODSound.AttachUiSounds(img.gameObject);
        TextMeshProUGUI t = CreateText("글자", img.rectTransform, label, fontSize, Color.white);
        Stretch(t.rectTransform);
    }

    private void OnBoothPinKey(string key)
    {
        if (key == "지우기")
        {
            if (boothPinInput.Length > 0)
                boothPinInput = boothPinInput.Substring(0, boothPinInput.Length - 1);
        }
        else if (key == "확인")
        {
            SubmitBoothPin();
            return;
        }
        else if (boothPinInput.Length < BoothPassword.Length)
        {
            boothPinInput += key;
        }
        RefreshBoothPin();
        if (boothPinInput.Length == BoothPassword.Length)
            SubmitBoothPin();   // 4자리를 다 누르면 바로 확인
    }

    private void SubmitBoothPin()
    {
        if (boothPinInput == BoothPassword)
        {
            CloseBoothPin();
            ToggleBoothMode();
            return;
        }
        boothPinInput = "";
        boothPinMessage.text = "비밀번호가 틀렸습니다";
        boothPinMessage.color = HoverColor;
        RefreshBoothPin();
    }

    private void RefreshBoothPin()
    {
        string shown = "";
        for (int i = 0; i < BoothPassword.Length; i++)
            shown += (i < boothPinInput.Length ? "●" : "○") + (i < BoothPassword.Length - 1 ? " " : "");
        boothPinDisplay.text = shown;
    }

    private void CloseBoothPin()
    {
        if (boothPinPanel != null)
            boothPinPanel.SetActive(false);
        boothPinInput = "";
    }

    // 키보드 숫자·백스페이스·엔터·Esc로도 입력
    private void UpdateBoothPinKeys()
    {
        if (!IsBoothPinOpen)
            return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseBoothPin();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Backspace))
            OnBoothPinKey("지우기");
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            OnBoothPinKey("확인");
        foreach (char ch in Input.inputString)
            if (ch >= '0' && ch <= '9')
                OnBoothPinKey(ch.ToString());
    }

    private void ToggleBoothMode()
    {
        if (boothSwitching || isStarting || !menuGroup.interactable)
            return;
        boothSwitching = true;

        // 화면 전체 노이즈가 꼈다 사라지는 사이에 모드 전환
        BoothMode.PlayNoise(this, () =>
        {
            BoothMode.IsOn = !BoothMode.IsOn;
            RefreshBoothSwitch();

            // 난이도 창을 새 모드 설명으로 다시 만듦 (암전보다 아래 순서 유지)
            int index = difficultyPanel.transform.GetSiblingIndex();
            Destroy(difficultyPanel);
            BuildDifficultyPanel();
            difficultyPanel.transform.SetSiblingIndex(index);
            boothSwitching = false;
        });
    }

    // 화면 비율이 달라도 꽉 차도록(넘치는 부분은 잘림) 배경을 놓습니다.
    private RectTransform BuildRoomBackground()
    {
        Image room = CreateImage("침실", canvasRoot, Color.white);
        Texture2D texture = Resources.Load<Texture2D>("EXODStage1/StartBackground");
        if (texture != null)
        {
            room.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }
        else
        {
            room.color = new Color(0.05f, 0.04f, 0.05f, 1f);
            Debug.LogWarning("[StartScreen] 배경 그림이 없습니다: Resources/EXODStage1/StartBackground.png");
        }

        RectTransform rect = room.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        AspectRatioFitter fitter = room.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 16f / 9f;
        return rect;
    }

    // 문틈(배경 그림 가로 49%, 아래에서 26% 지점) 앞에 서 있는 검은 실루엣
    private void BuildSilhouette(RectTransform room)
    {
        Sprite sprite = DialoguePortrait.LoadPortrait();
        if (sprite == null)
            return;

        silhouette = CreateImage("실루엣", room, new Color(0.02f, 0f, 0.01f, 0.92f));
        silhouette.sprite = sprite;
        silhouette.preserveAspect = true;

        RectTransform rect = silhouette.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.49f, 0.26f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(600f * sprite.rect.width / sprite.rect.height, 600f);
        rect.anchoredPosition = Vector2.zero;
        silhouette.gameObject.SetActive(false);
    }

    private void BuildTitle()
    {
        Vector2 anchor = new Vector2(0.79f, 0.68f);
        Vector2 size = new Vector2(1000f, 240f);
        const float titleSize = 150f;   // (2026-12-19 사용자 요청) 110 → 150

        titleGhostCyan = CreateText("제목 잔상(푸른)", canvasRoot, GameTitle, titleSize, new Color(0.2f, 0.7f, 0.75f, 0f));
        Place(titleGhostCyan.rectTransform, anchor, size, Vector2.zero);
        titleGhostRed = CreateText("제목 잔상(붉은)", canvasRoot, GameTitle, titleSize, new Color(1f, 0.1f, 0.15f, 0f));
        Place(titleGhostRed.rectTransform, anchor, size, Vector2.zero);
        title = CreateText("제목", canvasRoot, GameTitle, titleSize, TitleColor);
        Place(title.rectTransform, anchor, size, Vector2.zero);

        TextMeshProUGUI subtitle = CreateText("부제", canvasRoot, Subtitle, 34f, new Color(0.62f, 0.58f, 0.60f, 1f));
        Place(subtitle.rectTransform, new Vector2(0.79f, 0.555f), new Vector2(760f, 50f), Vector2.zero);
        subtitle.characterSpacing = 4f;
    }

    private void BuildMenu()
    {
        GameObject menu = new GameObject("메뉴", typeof(RectTransform), typeof(CanvasGroup));
        menu.transform.SetParent(canvasRoot, false);
        RectTransform rect = menu.GetComponent<RectTransform>();
        Stretch(rect);
        menuGroup = menu.GetComponent<CanvasGroup>();

        CreateMenuButton(rect, "시작하기", new Vector2(0.79f, 0.44f), OnStartClicked);
        CreateMenuButton(rect, "엔딩 목록", new Vector2(0.79f, 0.365f), OpenEndings);
        CreateMenuButton(rect, "설정", new Vector2(0.79f, 0.29f), OpenSettings);
        CreateMenuButton(rect, "종료", new Vector2(0.79f, 0.215f), QuitGame);
    }

    // 글자만 보이는 메뉴 버튼. 마우스를 올리면 붉어지고 떨립니다.
    private void CreateMenuButton(RectTransform parent, string label, Vector2 anchor, UnityEngine.Events.UnityAction onClick)
    {
        Image hitArea = CreateImage(label, parent, new Color(0f, 0f, 0f, 0f));
        Place(hitArea.rectTransform, anchor, new Vector2(360f, 70f), Vector2.zero);

        Button button = hitArea.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI text = CreateText("글자", hitArea.rectTransform, label, 44f, TextColor);
        Stretch(text.rectTransform);

        Coroutine shake = null;
        EventTrigger trigger = EXODSound.AttachUiSounds(hitArea.gameObject);
        EXODSound.AddTrigger(trigger, EventTriggerType.PointerEnter, () =>
        {
            if (!menuGroup.interactable)
                return;
            text.color = HoverColor;
            text.text = "- " + label + " -";
            shake = StartCoroutine(Shake(text.rectTransform));
        });
        EXODSound.AddTrigger(trigger, EventTriggerType.PointerExit, () =>
        {
            text.color = TextColor;
            text.text = label;
            if (shake != null)
                StopCoroutine(shake);
            text.rectTransform.anchoredPosition = Vector2.zero;
        });
    }

    private static IEnumerator Shake(RectTransform rect)
    {
        while (true)
        {
            rect.anchoredPosition = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(-1.5f, 1.5f));
            yield return new WaitForSecondsRealtime(0.05f);
        }
    }

    private void BuildSettingsPanel()
    {
        Image dim = CreateImage("설정", canvasRoot, new Color(0f, 0f, 0f, 0.7f));
        Stretch(dim.rectTransform);
        settingsPanel = dim.gameObject;

        Image panel = CreateImage("설정 창", dim.rectTransform, new Color(0.08f, 0.05f, 0.06f, 0.96f));
        Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(760f, 400f), Vector2.zero);
        Outline outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.06f, 0.1f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI heading = CreateText("제목", panel.rectTransform, "설정", 48f, TitleColor);
        Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(600f, 80f), new Vector2(0f, -70f));

        TextMeshProUGUI label = CreateText("음량 글자", panel.rectTransform, "음량", 34f, TextColor);
        Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(140f, 60f), new Vector2(-270f, 10f));

        TextMeshProUGUI value = CreateText("음량 값", panel.rectTransform, "", 30f, TextColor);
        Place(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(120f, 60f), new Vector2(280f, 10f));

        Slider slider = CreateSlider(panel.rectTransform, new Vector2(0f, 10f));
        slider.value = EXODSound.MasterVolume;
        value.text = Mathf.RoundToInt(slider.value * 100f) + "%";
        slider.onValueChanged.AddListener(v =>
        {
            EXODSound.MasterVolume = v;
            value.text = Mathf.RoundToInt(v * 100f) + "%";
        });

        Image close = CreateImage("닫기", panel.rectTransform, Color.white);
        Place(close.rectTransform, new Vector2(0.5f, 0f), new Vector2(220f, 70f), new Vector2(0f, 70f));
        Button closeButton = close.gameObject.AddComponent<Button>();
        ColorBlock colors = closeButton.colors;
        colors.normalColor = new Color(0.20f, 0.14f, 0.14f, 1f);
        colors.highlightedColor = new Color(0.45f, 0.16f, 0.20f, 1f);
        colors.pressedColor = new Color(0.62f, 0.20f, 0.26f, 1f);
        colors.selectedColor = colors.normalColor;
        closeButton.colors = colors;
        closeButton.onClick.AddListener(CloseSettings);
        EXODSound.AttachUiSounds(close.gameObject);

        TextMeshProUGUI closeText = CreateText("글자", close.rectTransform, "닫기", 32f, Color.white);
        Stretch(closeText.rectTransform);

        settingsPanel.SetActive(false);
    }

    // ─── 엔딩 목록 창 (EndingCollection) ─────────────────

    // 사용자 스케치(2026-12-18): 검은 틀 안에 세로 칸 4개, 칸 아래쪽에 가로 회색 띠(제목), 맨 아래 검은 띠(닫기)
    // 좌표는 1920x1080 화면 기준 스케치 값: 창 (113,104)~(1797,928), 칸 위 41 / 칸 높이 622, 회색 띠는 칸 위에서 433~547
    private const float EndingsWindowWidth = 1684f;
    private const float EndingsWindowHeight = 824f;
    private const float EndingsBorder = 32f;      // 창 왼쪽·오른쪽 틀 두께
    private const float EndingsGap = 36f;         // 칸 사이 기둥 두께
    private const float EndingsPanelTop = 41f;    // 창 위쪽 틀 두께
    private const float EndingsPanelHeight = 622f;
    private const float EndingsBandTop = 433f;    // 칸 위에서 회색 띠까지
    private const float EndingsBandHeight = 114f;

    private void BuildEndingsPanel()
    {
        Image dim = CreateImage("엔딩 목록", canvasRoot, new Color(0f, 0f, 0f, 0.82f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        endingsPanel = dim.gameObject;

        Image window = CreateImage("엔딩 목록 창", dim.rectTransform, Color.black);
        Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(EndingsWindowWidth, EndingsWindowHeight), new Vector2(-5f, 24f));
        endingsWindow = window.rectTransform;

        // 맨 아래 검은 띠 가운데 [닫기]
        float bottomBar = EndingsWindowHeight - EndingsPanelTop - EndingsPanelHeight;
        Image close = CreateImage("닫기", window.rectTransform, Color.white);
        Place(close.rectTransform, new Vector2(0.5f, 0f), new Vector2(220f, 70f), new Vector2(0f, bottomBar * 0.5f));
        Button closeButton = close.gameObject.AddComponent<Button>();
        ColorBlock colors = closeButton.colors;
        colors.normalColor = new Color(0.20f, 0.14f, 0.14f, 1f);
        colors.highlightedColor = new Color(0.45f, 0.16f, 0.20f, 1f);
        colors.pressedColor = new Color(0.62f, 0.20f, 0.26f, 1f);
        colors.selectedColor = colors.normalColor;
        closeButton.colors = colors;
        closeButton.onClick.AddListener(CloseEndings);
        EXODSound.AttachUiSounds(close.gameObject);

        TextMeshProUGUI closeText = CreateText("글자", close.rectTransform, "닫기", 32f, Color.white);
        Stretch(closeText.rectTransform);
        endingsCloseText = closeText;

        endingsPanel.SetActive(false);
    }

    // 열 때마다 칸을 새로 만듭니다. (기록이 바뀌었을 수 있으므로)
    private void BuildEndingCards()
    {
        Transform old = endingsWindow.Find("내용");
        if (old != null)
            Destroy(old.gameObject);

        RectTransform content = new GameObject("내용", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(endingsWindow, false);
        Stretch(content);
        content.SetAsFirstSibling();   // [닫기]가 위에 오게

        EndingCollection.Entry[] entries = EndingCollection.Entries;
        int count = entries.Length;
        float panelWidth = (EndingsWindowWidth - EndingsBorder * 2f - EndingsGap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            float left = EndingsBorder + i * (panelWidth + EndingsGap);
            BuildEndingCard(content, entries[i], left, panelWidth);
        }

        // 맨 아래 검은 띠 왼쪽: 본 엔딩 수
        float bottomBar = EndingsWindowHeight - EndingsPanelTop - EndingsPanelHeight;
        TextMeshProUGUI heading = CreateText("제목", content,
            "엔딩 목록  <size=70%><color=#9A8F93>" + EndingCollection.SeenCount + " / " + count + "</color></size>",
            40f, TitleColor);
        heading.alignment = TextAlignmentOptions.Left;
        heading.rectTransform.anchorMin = heading.rectTransform.anchorMax = new Vector2(0f, 0f);
        heading.rectTransform.pivot = new Vector2(0f, 0.5f);
        heading.rectTransform.sizeDelta = new Vector2(600f, 70f);
        heading.rectTransform.anchoredPosition = new Vector2(EndingsBorder + 10f, bottomBar * 0.5f);
    }

    private void BuildEndingCard(RectTransform parent, EndingCollection.Entry entry, float left, float width)
    {
        bool seen = EndingCollection.IsSeen(entry.Style);
        Color accent = entry.Accent;

        // 칸 (창 왼쪽 위 기준)
        Image panel = CreateImage(seen ? entry.Title : "???", parent, new Color(0.06f, 0.05f, 0.055f, 1f));
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, EndingsPanelHeight);
        rect.anchoredPosition = new Vector2(left, -EndingsPanelTop);

        // 칸 그림: 칸 높이에 맞추고 남는 양옆만 잘라 냄 (맨 위 초록 선 4px도 틀 밖으로)
        Texture2D art = EndingCollection.LoadCardTexture(entry, seen);
        if (art != null)
        {
            RawImage picture = new GameObject("엔딩 그림", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(rect, false);
            picture.texture = art;
            picture.raycastTarget = false;
            Stretch(picture.rectTransform);
            const float hiddenTop = 4f;
            float visibleHeight = (art.height - hiddenTop) / art.height;
            float visibleWidth = Mathf.Min(1f, (width / EndingsPanelHeight) / (art.width / (art.height - hiddenTop)));
            picture.uvRect = new Rect((1f - visibleWidth) * 0.5f, 0f, visibleWidth, visibleHeight);
        }

        // 회색 띠: 제목
        Image band = CreateImage("제목 띠", rect, new Color(0.18f, 0.17f, 0.18f, art != null ? 0.82f : 1f));
        band.raycastTarget = false;
        band.rectTransform.anchorMin = new Vector2(0f, 1f);
        band.rectTransform.anchorMax = new Vector2(1f, 1f);
        band.rectTransform.pivot = new Vector2(0.5f, 1f);
        band.rectTransform.sizeDelta = new Vector2(0f, EndingsBandHeight);
        band.rectTransform.anchoredPosition = new Vector2(0f, -EndingsBandTop);

        if (!seen)
        {
            TextMeshProUGUI unknown = CreateText("???", band.rectTransform, "???", 48f, new Color(0.55f, 0.5f, 0.52f, 1f));
            Place(unknown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(width, 56f), new Vector2(0f, 14f));
            TextMeshProUGUI locked = CreateText("아직", band.rectTransform, "아직 보지 못한 엔딩", 22f, new Color(0.5f, 0.46f, 0.48f, 1f));
            Place(locked.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(width, 30f), new Vector2(0f, -30f));
            return;
        }

        // 제목: "순응 엔딩 : 따뜻한 감옥" → 두 줄 (큰 글씨 / 부제)
        string main = entry.Title;
        string sub = string.Empty;
        int split = main.IndexOf(" : ");
        if (split >= 0)
        {
            sub = main.Substring(split + 3);
            main = main.Substring(0, split);
        }

        TextMeshProUGUI titleText = CreateText("제목", band.rectTransform, main, 38f, accent);
        Place(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(width - 20f, 50f), new Vector2(0f, 22f));
        if (!string.IsNullOrEmpty(sub))
        {
            TextMeshProUGUI subText = CreateText("부제", band.rectTransform, sub, 26f, Color.white);
            subText.enableWordWrapping = false;
            subText.enableAutoSizing = true;
            subText.fontSizeMin = 16f;
            subText.fontSizeMax = 26f;
            Place(subText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(width - 24f, 40f), new Vector2(0f, -26f));
        }

        // 띠 아래 칸 남은 자리: 마지막 대사
        if (!string.IsNullOrEmpty(entry.LastLine))
        {
            TextMeshProUGUI quote = CreateText("마지막 대사", rect, "“" + entry.LastLine + "”", 20f, new Color(0.95f, 0.35f, 0.45f, 1f));
            quote.enableWordWrapping = true;
            quote.enableAutoSizing = true;
            quote.fontSizeMin = 14f;
            quote.fontSizeMax = 20f;
            float below = EndingsPanelHeight - EndingsBandTop - EndingsBandHeight;
            Place(quote.rectTransform, new Vector2(0.5f, 0f), new Vector2(width - 24f, below - 8f), new Vector2(0f, below * 0.5f));
        }

        // 그림이 없는 엔딩은 띠 위 빈 자리에 설명
        if (art == null && !string.IsNullOrEmpty(entry.Subtitle))
        {
            TextMeshProUGUI desc = CreateText("설명", rect, entry.Subtitle, 25f, TextColor);
            desc.enableWordWrapping = true;
            Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(width - 50f, 200f), new Vector2(0f, -EndingsBandTop * 0.5f));
        }
    }

    private Slider CreateSlider(RectTransform parent, Vector2 position)
    {
        GameObject go = new GameObject("음량 막대", typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(parent, false);
        Place(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(380f, 24f), position);

        Image track = CreateImage("바탕", go.transform, new Color(0.18f, 0.13f, 0.14f, 1f));
        Stretch(track.rectTransform);

        RectTransform fillArea = new GameObject("채움 영역", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(go.transform, false);
        Stretch(fillArea);
        Image fill = CreateImage("채움", fillArea, new Color(0.62f, 0.06f, 0.1f, 1f));
        Stretch(fill.rectTransform);

        RectTransform handleArea = new GameObject("손잡이 영역", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(go.transform, false);
        Stretch(handleArea);
        Image handle = CreateImage("손잡이", handleArea, TextColor);
        handle.rectTransform.sizeDelta = new Vector2(18f, 44f);

        Slider slider = go.GetComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        return slider;
    }

    // ═══════════════════════════════════════════════════
    //  도우미
    // ═══════════════════════════════════════════════════

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string value, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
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

    private static IEnumerator FadeImage(Graphic graphic, float from, float to, float duration)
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
}
