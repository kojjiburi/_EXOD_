using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 위쪽 상태 UI(DAY·하트·위험도 눈) 새 모양 (사용자 그림 2026-12-19)
/// - 회색 큰 틀은 안 보이게, 왼쪽 위에 DAY 글씨 → 그 아래 분홍 동전 하트 5개 → 오른쪽에 위험도 눈
/// - 남은 하트는 하트 동전, 잃은 하트는 해골 동전
/// 팀 HUD(HeartManager·Yan)는 SpriteRenderer 그림을 SpriteRendererUiMirror가 UI(…_UI)로 복사해서 보여 줌.
/// 그 복사(LateUpdate, 순서 0)보다 먼저 하트 그림을 바꾸고, 위치·크기만 실행 중에 옮깁니다. (씬·팀원 파일은 안 건드림)
/// 그림: Assets/Resources/EXODStage1/UI/HeartCoin_Full.png, HeartCoin_Empty.png
/// </summary>
[DefaultExecutionOrder(-40)]
public sealed class HudSkin : MonoBehaviour
{
    public static readonly bool Enabled = true;

    private const string FullPath = "EXODStage1/UI/HeartCoin_Full";
    private const string EmptyPath = "EXODStage1/UI/HeartCoin_Empty";
    private const string FrameName = "QuickSlot_0_UI";   // 위쪽 회색 틀 (이름은 퀵슬롯이지만 상단 틀 그림)

    // 배치 (캔버스 1920x1080, 왼쪽 아래 기준)
    private const float Left = 40f;
    private const float CoinSize = 76f;
    private const float CoinGap = 10f;
    private const float CoinCenterY = 1080f - 160f;
    private const float EyeSize = 104f;
    private static readonly Vector2 DayCenter = new Vector2(Left + 90f, 1080f - 55f);

    private Sprite full;
    private Sprite empty;
    private HeartManager hearts;
    private readonly Image[] heartImages = new Image[5];
    private Image frame;
    private Image eye;
    private TMP_Text day;
    private bool dayStyled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled)
            return;
        GameObject go = new GameObject("상단 UI 그림 (HudSkin)");
        DontDestroyOnLoad(go);
        go.AddComponent<HudSkin>();
    }

    private void Awake()
    {
        full = Resources.Load<Sprite>(FullPath);
        empty = Resources.Load<Sprite>(EmptyPath);
    }

    // UI 숨김(Tab) 때 오른쪽 위 장소 이름 + 그 아래 일차 남은 시간·산책 남은 시간도 같이 숨김 (사용자 요청 2026-12-19)
    private CanvasGroup roomGroup;

    private void HideRoomLabelWithHud()
    {
        if (roomGroup == null)
        {
            TextMeshProUGUI room = SliderManager.Instance != null ? SliderManager.Instance.roomNameText : null;
            if (room == null)
                return;
            roomGroup = room.GetComponent<CanvasGroup>();
            if (roomGroup == null)
                roomGroup = room.gameObject.AddComponent<CanvasGroup>();
        }
        float alpha = HudToggle.IsStatusHidden ? 0f : 1f;
        if (roomGroup.alpha != alpha)
            roomGroup.alpha = alpha;
    }

    // 전화 부스 안에서는 [대화 기록]·[종료] 버튼 숨김 (부스 간판과 겹침, 사용자 요청 2026-12-23)
    private CanvasGroup logButtonGroup;
    private CanvasGroup quitButtonGroup;
    private EXOD.Walk.PhoneBoothInterior booth;
    private float nextBoothSearch;

    private void HideMenuButtonsInBooth()
    {
        if (booth == null && Stage2HouseLink.IsInStage2 && Time.unscaledTime >= nextBoothSearch)
        {
            nextBoothSearch = Time.unscaledTime + 1f;
            booth = FindFirstObjectByType<EXOD.Walk.PhoneBoothInterior>();
        }
        bool hide = booth != null && booth.IsOpen;
        SetRootCanvasVisible(ref logButtonGroup, "대화 기록", !hide);
        SetRootCanvasVisible(ref quitButtonGroup, "종료 메뉴", !hide);
    }

    private static void SetRootCanvasVisible(ref CanvasGroup group, string canvasName, bool visible)
    {
        if (group == null)
        {
            if (visible)
                return;   // 보이는 게 기본이라 숨길 일이 생길 때만 찾음
            GameObject go = GameObject.Find(canvasName);
            if (go == null)
                return;
            group = go.GetComponent<CanvasGroup>();
            if (group == null)
                group = go.AddComponent<CanvasGroup>();
        }
        float alpha = visible ? 1f : 0f;
        if (group.alpha != alpha)
        {
            group.alpha = alpha;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }

    private void LateUpdate()
    {
        HideRoomLabelWithHud();
        HideMenuButtonsInBooth();
        if (hearts == null)
        {
            hearts = FindFirstObjectByType<HeartManager>(FindObjectsInactive.Include);
            if (hearts == null)
                return;
            for (int i = 0; i < heartImages.Length; i++)
                heartImages[i] = FindImage("Heart" + (i + 1) + "_UI");
            frame = FindImage(FrameName);
            eye = FindImage("Yan_UI");
            GameObject dayGo = GameObject.Find("DAY");
            day = dayGo != null ? dayGo.GetComponent<TMP_Text>() : null;
            dayHint = null;
            dayStyled = false;
        }

        // 하트 그림: 남은 만큼 하트, 나머지는 해골 (복사보다 먼저 원본 그림을 바꿈)
        if (hearts.hearts != null && full != null && empty != null)
        {
            for (int i = 0; i < hearts.hearts.Length; i++)
            {
                SpriteRenderer r = hearts.hearts[i];
                if (r == null)
                    continue;
                Sprite want = i < hearts.HP ? full : empty;
                if (r.sprite != want)
                    r.sprite = want;
            }
        }

        // 회색 틀은 투명하게 (복사가 색·켜짐을 덮어쓰므로 CanvasRenderer 알파로 숨김)
        if (frame != null)
            frame.canvasRenderer.SetAlpha(0f);

        for (int i = 0; i < heartImages.Length; i++)
        {
            Image img = heartImages[i];
            if (img == null)
                continue;
            img.preserveAspect = true;
            Place(img.rectTransform, new Vector2(Left + CoinSize * 0.5f + i * (CoinSize + CoinGap), CoinCenterY), new Vector2(CoinSize, CoinSize));
        }

        if (eye != null)
        {
            eye.preserveAspect = true;
            float x = Left + heartImages.Length * (CoinSize + CoinGap) + 10f + EyeSize * 0.5f;
            Place(eye.rectTransform, new Vector2(x, CoinCenterY), new Vector2(EyeSize, EyeSize));
        }

        if (day != null)
        {
            RectTransform r = day.rectTransform;
            RectTransform parent = r.parent as RectTransform;
            if (parent != null)
            {
                // DAY는 캔버스 가운데 기준이라 왼쪽 아래 기준 좌표를 바꿔서 넣음
                r.anchoredPosition = DayCenter - new Vector2(parent.rect.width * 0.5f, parent.rect.height * 0.5f);
            }
            if (!dayStyled)
            {
                dayStyled = true;
                day.outlineWidth = 0.2f;              // 틀이 없어져서 배경 위에서도 보이게 검은 테두리
                day.outlineColor = new Color32(20, 16, 18, 255);
            }
            // DAY 아래 "UI숨김버튼-Tab" 안내(HudToggle)가 DAY 손글씨 글꼴을 따라가 한글이 깨짐 → 한글 글꼴로 (2026-12-19)
            if (dayHint == null)
            {
                Transform t = day.transform.Find("UI숨김 안내");
                dayHint = t != null ? t.GetComponent<TMP_Text>() : null;
            }
            // 글꼴만 바뀌고 재질(글자 그림)이 DAY 글꼴 것으로 남으면 글자가 안 보여서 재질 그림까지 확인
            if (dayHint != null && GameFont.Korean != null
                && (dayHint.font != GameFont.Korean || dayHint.fontSharedMaterial == null
                    || dayHint.fontSharedMaterial.mainTexture != GameFont.Korean.atlasTexture))
            {
                dayHint.font = GameFont.Korean;
                dayHint.fontSharedMaterial = GameFont.Korean.material;   // DAY 글꼴 재질이 남아 있으면 글자가 안 그려짐
                dayHint.outlineWidth = 0.2f;
                dayHint.outlineColor = new Color32(20, 16, 18, 255);
                dayHint.enabled = false;   // 글꼴을 바꾼 뒤 껐다 켜야 다시 그려져 글자가 보임
                dayHint.enabled = true;
            }
        }
    }

    private TMP_Text dayHint;

    private static Image FindImage(string name)
    {
        GameObject go = GameObject.Find(name);
        return go != null ? go.GetComponent<Image>() : null;
    }

    // 왼쪽 아래(0,0) 앵커 기준으로 가운데 자리·크기 지정
    private static void Place(RectTransform r, Vector2 center, Vector2 size)
    {
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = center;
    }
}
