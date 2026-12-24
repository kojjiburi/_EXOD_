using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 새 대화창 그림 (사용자 그림·참고 사진 2026-12-19)
/// - 화면 아래에 진초록 반투명 대화창 하나: 이름은 대화창 안 왼쪽, 대사는 그 오른쪽 (옛날 미연시처럼 대화창 안에서 다 해결)
/// - [다음] 버튼은 대화창 오른쪽 아래 손가락 그림 (위아래로 까딱까딱)
/// - 대화 중에는 아래 퀵슬롯을 숨김 (대화창이 그 자리를 덮으므로)
/// 그림: Assets/Resources/EXODStage1/UI/DialogueBox.png, DialogueHand.png
/// 씬 파일은 건드리지 않고 실행 중에 모양·위치만 바꿉니다. 끄려면 Enabled = false.
/// </summary>
[DefaultExecutionOrder(300)]
public sealed class DialogueSkin : MonoBehaviour
{
    public static readonly bool Enabled = true;

    private const string BoxPath = "EXODStage1/UI/DialogueBox";
    private const string HandPath = "EXODStage1/UI/DialogueHand";
    private const string QuickSlotCanvasName = "QuickSlotCanvas";

    // 대화창 크기·자리 (캔버스 단위, 1920x1080 기준)
    private const float SideMargin = 180f;          // 양옆 여백
    private const float BottomMargin = 44f;         // 2026-12-19 살짝 위로 (14 → 44)
    private const float BoxAspect = 1728f / 383f;   // 그림 비율 그대로
    // 대화창 안쪽 배치
    public const float NameLeft = 56f;
    private const float NameTop = 46f;
    private const float NameWidth = 250f;
    public const float TextLeft = 320f;            // 대사 시작 위치 (이름 칸 오른쪽)
    public const float TextRight = 120f;           // 손가락 자리만큼 비움
    public const float TextTop = 46f;
    public const float TextBottom = 40f;
    public const float FontSize = 40f;
    public static readonly Color NameColor = new Color(0.84f, 0.59f, 0.55f, 1f);   // 분홍 #D6978B
    private static readonly Color TextColor = new Color(0.93f, 0.91f, 0.92f, 1f);
    // 손가락
    private static readonly Vector2 HandSize = new Vector2(54f, 96f);
    private static readonly Vector2 HandOffset = new Vector2(-34f, 30f);   // 대화창 오른쪽 아래에서

    private static Sprite boxSprite;
    private static Sprite handSprite;

    private DialogueManager styled;
    private RectTransform panel;
    private RectTransform namePanel;
    private TextMeshProUGUI nameText;
    // 원래 이름표는 반투명 대화창보다 먼저(뒤에) 그려져 흐려지므로, 대화창 안에 이름 글자를 따로 그림
    private TextMeshProUGUI innerName;
    private TextMeshProUGUI lineText;
    private RectTransform next;
    private Canvas quickSlotCanvas;
    private bool quickSlotHiddenByMe;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled)
            return;
        GameObject go = new GameObject("대화창 그림 (DialogueSkin)");
        DontDestroyOnLoad(go);
        go.AddComponent<DialogueSkin>();
    }

    private void LateUpdate()
    {
        DialogueManager dm = DialogueManager.Instance;
        if (dm == null || dm.DialoguePanelRect == null)
        {
            ShowQuickSlot(true);
            return;
        }

        if (styled != dm)
            Setup(dm);

        Layout();
        // 엔딩·갈림길 전용 대화창이 떠 있을 때도 아이템창 숨김 (사용자 제보 2026-12-24)
        bool endingBox = (PlayerFaintController.Instance != null && PlayerFaintController.Instance.LineBoxShowing)
            || EndingState.IsEnding;   // 엔딩 컷신(청혼 반지 낀 손 등) 위에 아이템창이 보이던 문제 (2026-12-24)
        ShowQuickSlot(!dm.IsDialogueOpen && !endingBox);
    }

    private void Setup(DialogueManager dm)
    {
        styled = dm;
        panel = dm.DialoguePanelRect;
        namePanel = dm.NamePanelRect;
        if (boxSprite == null)
            boxSprite = Resources.Load<Sprite>(BoxPath);
        if (handSprite == null)
            handSprite = Resources.Load<Sprite>(HandPath);

        // 대화창 바탕 그림
        Image box = panel.GetComponent<Image>();
        if (box != null && boxSprite != null)
        {
            box.sprite = boxSprite;
            box.type = Image.Type.Simple;
            box.preserveAspect = false;
            box.color = Color.white;
        }
        // 바탕 그림에 테두리가 있으므로 옛 테두리(Outline 등)는 끔
        foreach (Shadow s in panel.GetComponents<Shadow>())
            s.enabled = false;

        next = panel.Find("Dialogue Next Button") as RectTransform;
        if (next != null)
        {
            Image hand = next.GetComponent<Image>();
            if (hand != null && handSprite != null)
            {
                hand.sprite = handSprite;
                hand.type = Image.Type.Simple;
                hand.preserveAspect = true;
                hand.color = Color.white;
            }
            Button button = next.GetComponent<Button>();
            if (button != null)
                button.transition = Selectable.Transition.None;
            foreach (Shadow s in next.GetComponents<Shadow>())
                s.enabled = false;
            foreach (TextMeshProUGUI label in next.GetComponentsInChildren<TextMeshProUGUI>(true))
                label.gameObject.SetActive(false);   // "다음" 글자 대신 손가락
            next.anchorMin = next.anchorMax = new Vector2(1f, 0f);
            next.pivot = new Vector2(1f, 0f);
            next.sizeDelta = HandSize;
        }

        // 대사 글자: 다음 버튼 안 글자가 아닌 대화창 안 글자
        lineText = null;
        foreach (TextMeshProUGUI t in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (next != null && t.transform.IsChildOf(next))
                continue;
            lineText = t;
            break;
        }
        if (lineText != null)
        {
            RectTransform r = lineText.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(TextLeft, TextBottom);
            r.offsetMax = new Vector2(-TextRight, -TextTop);
            lineText.alignment = TextAlignmentOptions.TopLeft;
            lineText.fontSize = FontSize;
            lineText.color = TextColor;
            lineText.lineSpacing = 12f;
        }

        // 이름표: 바탕은 투명하게, 글자만 대화창 안 왼쪽에
        if (namePanel != null)
        {
            foreach (Image img in namePanel.GetComponents<Image>())
                img.color = new Color(0f, 0f, 0f, 0f);
            foreach (Shadow s in namePanel.GetComponents<Shadow>())
                s.enabled = false;
            namePanel.anchorMin = namePanel.anchorMax = Vector2.zero;
            namePanel.pivot = new Vector2(0f, 1f);
            namePanel.sizeDelta = new Vector2(NameWidth, 60f);
            nameText = namePanel.GetComponentInChildren<TextMeshProUGUI>(true);
            if (nameText != null)
            {
                nameText.color = new Color(0f, 0f, 0f, 0f);   // 원래 글자는 숨기고 아래 innerName이 대신 보여 줌

                GameObject go = new GameObject("이름 (대화창 안)", typeof(RectTransform));
                go.transform.SetParent(panel, false);
                innerName = go.AddComponent<TextMeshProUGUI>();
                innerName.font = nameText.font;
                innerName.raycastTarget = false;
                innerName.alignment = TextAlignmentOptions.TopLeft;
                innerName.color = NameColor;
                // 대사와 같은 크기. 긴 닉네임은 두 줄로 (자동 크기는 새 글꼴로 바뀔 때 최대 72로 풀려서 안 씀)
                innerName.enableAutoSizing = false;
                innerName.fontSize = FontSize;
                innerName.textWrappingMode = TextWrappingModes.NoWrap;   // 긴 닉네임도 한 줄로, 대사가 그만큼 오른쪽에서 시작 (2026-12-24)
                RectTransform r = innerName.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(NameLeft, -NameTop);
                r.sizeDelta = new Vector2(NameWidth, 60f);
            }
        }
    }

    private void Layout()
    {
        RectTransform parent = panel.parent as RectTransform;
        if (parent == null)
            return;

        float width = Mathf.Max(400f, parent.rect.width - SideMargin * 2f);
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(1f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.sizeDelta = new Vector2(-SideMargin * 2f, width / BoxAspect);
        panel.anchoredPosition = new Vector2(0f, BottomMargin);

        // 이름은 대화창 왼쪽 위 안쪽 (이름표가 다른 캔버스로 옮겨져도 맞도록 화면 좌표로 따라감)
        if (namePanel != null)
        {
            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            namePanel.position = corners[1] + panel.TransformVector(new Vector3(NameLeft, -NameTop, 0f));
        }

        // 화자 이름이 없는 줄(효과음·서술)은 이름 자리부터 시작 (사용자 요청 2026-12-19)
        bool named = namePanel != null && namePanel.gameObject.activeInHierarchy;
        if (lineText != null)
        {
            float left = named ? LeftAfterName(innerName != null ? innerName : nameText, nameText != null ? nameText.text : null) : NameLeft;
            if (!Mathf.Approximately(lineText.rectTransform.offsetMin.x, left))
                lineText.rectTransform.offsetMin = new Vector2(left, TextBottom);
        }

        if (innerName != null && nameText != null)
        {
            bool show = named;
            if (innerName.gameObject.activeSelf != show)
                innerName.gameObject.SetActive(show);
            if (show && innerName.text != nameText.text)
                innerName.text = nameText.text;
        }

        // 손가락 까딱까딱
        if (next != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 8f;
            next.anchoredPosition = HandOffset + new Vector2(0f, bob);
        }
    }

    // 대화 중에는 퀵슬롯을 숨김 (Tab 숨기기[HudToggle]는 CanvasGroup을 쓰므로 여기서는 Canvas를 껐다 켬)
    /// <summary>이름 글자 폭이 이름 칸보다 길면 대사 시작 위치를 그만큼 오른쪽으로 (긴 닉네임이 두 줄로 꺾여 대사에 붙던 문제)</summary>
    public static float LeftAfterName(TMP_Text name, string text)
    {
        if (name == null || string.IsNullOrEmpty(text))
            return TextLeft;
        float width = name.GetPreferredValues(text, 9999f, 9999f).x;
        return Mathf.Max(TextLeft, NameLeft + width + 34f);
    }

    private void ShowQuickSlot(bool show)
    {
        if (show && !quickSlotHiddenByMe)
            return;
        if (quickSlotCanvas == null)
        {
            if (show)
            {
                quickSlotHiddenByMe = false;
                return;
            }
            GameObject go = GameObject.Find(QuickSlotCanvasName);
            quickSlotCanvas = go != null ? go.GetComponent<Canvas>() : null;
            if (quickSlotCanvas == null)
                return;
        }

        if (quickSlotCanvas.enabled != show)
            quickSlotCanvas.enabled = show;
        quickSlotHiddenByMe = !show;
    }
}
