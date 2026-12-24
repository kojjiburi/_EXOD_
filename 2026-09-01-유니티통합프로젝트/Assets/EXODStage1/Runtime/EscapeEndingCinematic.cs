using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 탈출 엔딩 컷신 (사용자 요청 2026-12-23)
/// 0. 검은 화면에서 영상에 없는 앞 대사 ("딩동— 초인종이 울렸다.", "…이 시간에 누구지?")
/// 1. 애니메이션 영상 재생 (영상 안에 "경찰입니다!" ~ "…자기야. 너야? 네가 부른 거야?" 대사까지 들어 있음)
/// 2. 영상은 눈을 감은 채(검은 화면) 끝남 → 눈 뜨는 연출(위아래 눈꺼풀이 열림)로 마지막 컷 반복 그림
///    (EscapeEndingLoop, 초당 6장)이 보이고, 그다음 대사부터 대화창으로 ("대답 대신 눈을 질끈 감았다." 부터)
/// 3. "…수갑을 채웠다" 대사가 뜰 때 화면을 검게 페이드아웃 (철컥 소리는 EscapeEndingSfx)
/// 4. "끌려 나가던 그녀가…" 대사 = 탈출 엔딩 컷신 1: 빛번짐 전환으로 나타남
///    그림: Resources/EXODStage1/EscapeEnding/EscapeCutscene1.png (추후 받음, 없으면 검은 화면 그대로)
/// 5. 대사가 끝나면 엔딩 화면: 그녀 "금방 돌아올게. 기다려 줘, 자기야 ♡" = 탈출 엔딩 컷신 2
///    그림: Resources/EXODStage1/EndingCutscene_Escape.png (추후 받음, PlayerFaintController가 띄움) → 경찰차 불빛
/// 파일: Assets/Resources/EXODStage1/EscapeEnding/ (EscapeEnding_Video.mp4, EscapeEndingLoop_Full_0/1.png)
/// 영상이 없으면 예전처럼 대사만 나옵니다.
/// </summary>
public sealed class EscapeEndingCinematic : MonoBehaviour
{
    private const string Folder = "EXODStage1/EscapeEnding/";
    private const string VideoPath = Folder + "EscapeEnding_Video";
    private const string LastVideoLine = "…자기야. 너야? 네가 부른 거야?";   // 영상 안에 들어 있는 마지막 대사
    private const int SortingOrder = 30500;          // 색수차(30000) 위, 기절·엔딩 화면(31000) 아래
    private const float BlackFadeSeconds = 1.2f;     // 수갑 채울 때 화면이 검어지는 시간
    private const float PrepareTimeout = 6f;
    private const string Cutscene1Name = "EscapeCutscene1";    // 탈출 엔딩 컷신 1 (추후)
    private const string Cutscene1LineKey = "끌려 나가던";

    private Image upperLid;
    private Image lowerLid;
    private Image cutscene1;
    private Image lightBleed;

    private Action onDone;
    private GameObject root;
    private GraphicRaycaster raycaster;
    private RawImage videoImage;
    private Image loopImage;
    private Image black;
    private VideoPlayer player;
    private RenderTexture renderTexture;
    private bool videoEnded;
    private bool blackStarted;
    private DialogueManager hookedDialogue;

    /// <summary>탈출 엔딩 컷신을 틀고, 대사가 다 끝나면 done을 부릅니다.</summary>
    public static void Play(Action done)
    {
        VideoClip clip = Resources.Load<VideoClip>(VideoPath);
        if (clip == null)
        {
            Debug.LogWarning("[탈출 엔딩] 영상을 찾지 못해 대사만 보여 줍니다: Resources/" + VideoPath);
            Stage1Room.PlayCutscene(Stage1Dialogues.EscapeCutscene(), done);
            return;
        }

        GameObject go = new GameObject("[탈출 엔딩] 영상 연출");
        EscapeEndingCinematic cinematic = go.AddComponent<EscapeEndingCinematic>();
        cinematic.onDone = done;
        cinematic.StartCoroutine(cinematic.Run(clip));
    }

    /// <summary>영상 앞 대사 (경찰 첫 대사 전까지, 영상에 없음)</summary>
    private static List<DialogueLine> LinesBeforeVideo()
    {
        List<DialogueLine> all = Stage1Dialogues.EscapeCutscene();
        int police = all.FindIndex(l => l != null && l.speakerName == "경찰");
        return police > 0 ? all.GetRange(0, police) : new List<DialogueLine>();
    }

    /// <summary>영상 뒤에 이어지는 대사 (영상 안 마지막 대사 다음부터)</summary>
    private static List<DialogueLine> LinesAfterVideo()
    {
        List<DialogueLine> all = Stage1Dialogues.EscapeCutscene();
        int last = all.FindIndex(l => l != null && l.text == LastVideoLine);
        return last >= 0 ? all.GetRange(last + 1, all.Count - last - 1) : all;
    }

    private IEnumerator Run(VideoClip clip)
    {
        Build();

        bool hideGirlfriendBefore = DialoguePortrait.HideGirlfriend;
        DialoguePortrait.HideGirlfriend = true;   // 그녀는 영상·그림으로 화면 가득 보이므로 초상화는 안 띄움
        DialogueOnTop.Raise(SortingOrder + 1);

        // 영상은 앞 대사가 나오는 동안 미리 준비
        player.clip = clip;
        player.Prepare();

        // 0. 검은 화면에서 영상에 없는 앞 대사 (딩동 소리는 Stage1SoundEffects가 냄)
        List<DialogueLine> before = LinesBeforeVideo();
        if (before.Count > 0)
        {
            bool beforeDone = false;
            Stage1Room.PlayCutscene(before, () => beforeDone = true);
            while (!beforeDone)
                yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
        }

        // 1. 영상
        float wait = 0f;
        while (!player.isPrepared && wait < PrepareTimeout)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (player.isPrepared)
        {
            player.Play();
            // 첫 장면이 그려지기 전엔 검은 화면 (빈 화면이 번쩍이지 않게)
            float shown = 0f;
            while (player.frame < 1 && shown < 2f)
            {
                shown += Time.unscaledDeltaTime;
                yield return null;
            }
            videoImage.color = Color.white;

            float limit = (float)clip.length + 3f;
            float t = 0f;
            while (!videoEnded && t < limit)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }
        else
        {
            Debug.LogWarning("[탈출 엔딩] 영상을 준비하지 못해 건너뜁니다.");
        }

        // 2. 마지막 컷 반복 그림 + 다음 대사
        loopImage.gameObject.SetActive(true);
        videoImage.gameObject.SetActive(false);
        player.Stop();
        // 눈 뜨는 연출 (영상은 눈 감은 상태로 끝남)
        yield return OpenEyes();
        raycaster.enabled = false;

        hookedDialogue = DialogueManager.Instance;
        if (hookedDialogue != null)
            hookedDialogue.LineShown += OnLineShown;

        bool finished = false;
        Stage1Room.PlayCutscene(LinesAfterVideo(), () => finished = true);
        while (!finished)
            yield return null;

        if (hookedDialogue != null)
            hookedDialogue.LineShown -= OnLineShown;
        hookedDialogue = null;

        // 수갑 대사를 못 지나쳤어도 엔딩 화면 전엔 검게
        if (!blackStarted)
            yield return FadeBlack(0.6f);

        // 컷신 1이 떠 있으면 검게 사라진 뒤 엔딩 화면(컷신 2가 검은 화면에서 나타남)으로
        if (cutscene1 != null && cutscene1.gameObject.activeSelf)
        {
            float f = 0f;
            const float fade = 0.8f;
            while (f < fade)
            {
                f += Time.unscaledDeltaTime;
                cutscene1.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, f / fade));
                yield return null;
            }
            cutscene1.gameObject.SetActive(false);
        }

        DialogueOnTop.Lower(SortingOrder + 1);
        DialoguePortrait.HideGirlfriend = hideGirlfriendBefore;

        // 3. 엔딩 화면 (검은 화면에서 시작하므로, 엔딩 화면이 뜬 뒤에 이 화면을 치움)
        Action done = onDone;
        onDone = null;
        done?.Invoke();
        float after = 0f;
        while (after < 3f && (PlayerFaintController.Instance == null || !PlayerFaintController.Instance.IsEndingShown))
        {
            after += Time.unscaledDeltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnLineShown(DialogueLine line)
    {
        if (line == null || line.text == null)
            return;
        if (!blackStarted && line.text.Contains("수갑"))
            StartCoroutine(FadeBlack(BlackFadeSeconds));
        else if (line.text.Contains(Cutscene1LineKey) && cutscene1 != null && cutscene1.sprite != null)
            StartCoroutine(ShowCutscene1());
    }

    // 위아래 눈꺼풀이 열림: 살짝 떴다가 → 다시 감길 듯 → 활짝
    private IEnumerator OpenEyes()
    {
        upperLid.gameObject.SetActive(true);
        lowerLid.gameObject.SetActive(true);
        yield return MoveLids(0f, 0f, 0.35f);
        yield return MoveLids(0f, 0.32f, 0.5f);
        yield return MoveLids(0.32f, 0.32f, 0.2f);
        yield return MoveLids(0.32f, 0.08f, 0.18f);
        yield return MoveLids(0.08f, 1f, 0.8f);
        upperLid.gameObject.SetActive(false);
        lowerLid.gameObject.SetActive(false);
    }

    private IEnumerator MoveLids(float from, float to, float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            SetLids(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        SetLids(to);
    }

    // open: 0 = 감음, 1 = 활짝 (눈꺼풀이 화면 밖으로 조금 더 나가게 1.1배)
    private void SetLids(float open)
    {
        float half = 0.5f * open * 1.1f;
        RectTransform up = upperLid.rectTransform;
        up.anchorMin = new Vector2(0f, 0.5f + half);
        up.anchorMax = new Vector2(1f, 1.6f);
        RectTransform down = lowerLid.rectTransform;
        down.anchorMin = new Vector2(0f, -0.6f);
        down.anchorMax = new Vector2(1f, 0.5f - half);
    }

    // 탈출 엔딩 컷신 1: 검은 화면 → 하얗게 번쩍 번졌다가 → 그림이 드러남
    private IEnumerator ShowCutscene1()
    {
        lightBleed.gameObject.SetActive(true);
        float t = 0f;
        const float rise = 0.45f, fall = 1.1f;
        while (t < rise)
        {
            t += Time.unscaledDeltaTime;
            lightBleed.color = new Color(1f, 0.97f, 0.92f, Mathf.SmoothStep(0f, 1f, t / rise));
            yield return null;
        }
        cutscene1.gameObject.SetActive(true);
        t = 0f;
        while (t < fall)
        {
            t += Time.unscaledDeltaTime;
            lightBleed.color = new Color(1f, 0.97f, 0.92f, 1f - Mathf.SmoothStep(0f, 1f, t / fall));
            yield return null;
        }
        lightBleed.gameObject.SetActive(false);
    }

    private IEnumerator FadeBlack(float seconds)
    {
        blackStarted = true;
        black.gameObject.SetActive(true);
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        black.color = Color.black;
    }

    private void Build()
    {
        root = new GameObject("화면", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        raycaster = root.GetComponent<GraphicRaycaster>();   // 영상 도중 뒤의 방 클릭 막기

        Image backdrop = CreateImage("검은 바탕", Color.black);
        backdrop.raycastTarget = true;

        GameObject videoGo = new GameObject("영상", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        videoGo.transform.SetParent(root.transform, false);
        Stretch(videoGo.GetComponent<RectTransform>());
        videoImage = videoGo.GetComponent<RawImage>();
        videoImage.raycastTarget = false;
        videoImage.color = new Color(1f, 1f, 1f, 0f);
        renderTexture = new RenderTexture(1920, 1080, 0);
        videoImage.texture = renderTexture;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = renderTexture;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.loopPointReached += _ => videoEnded = true;

        loopImage = CreateImage("마지막 컷 반복", Color.white);
        loopImage.gameObject.SetActive(false);
        EscapeEndingLoop loop = loopImage.gameObject.AddComponent<EscapeEndingLoop>();
        loop.frames = new[] { LoadSprite("EscapeEndingLoop_Full_0"), LoadSprite("EscapeEndingLoop_Full_1") };
        loop.framesPerSecond = 6f;
        if (loop.frames[0] != null)
            loopImage.sprite = loop.frames[0];

        upperLid = CreateImage("눈꺼풀 위", Color.black);
        lowerLid = CreateImage("눈꺼풀 아래", Color.black);
        upperLid.gameObject.SetActive(false);
        lowerLid.gameObject.SetActive(false);

        black = CreateImage("수갑 암전", new Color(0f, 0f, 0f, 0f));
        black.gameObject.SetActive(false);

        cutscene1 = CreateImage("탈출 엔딩 컷신 1", Color.white);
        cutscene1.sprite = LoadSprite(Cutscene1Name, false);
        cutscene1.preserveAspect = true;
        cutscene1.gameObject.SetActive(false);

        lightBleed = CreateImage("빛번짐", new Color(1f, 0.97f, 0.92f, 0f));
        lightBleed.gameObject.SetActive(false);
    }

    private Image CreateImage(string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(root.transform, false);
        Stretch(go.GetComponent<RectTransform>());
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite LoadSprite(string name, bool warn = true)
    {
        Texture2D texture = Resources.Load<Texture2D>(Folder + name);
        if (texture == null)
        {
            if (warn)
                Debug.LogWarning("[탈출 엔딩] 반복 그림이 없습니다: Resources/" + Folder + name);
            return null;
        }
        return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }

    private void OnDestroy()
    {
        if (hookedDialogue != null)
            hookedDialogue.LineShown -= OnLineShown;
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
