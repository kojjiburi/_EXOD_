using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 아래 퀵슬롯(아이템창)을 새 대화창과 같은 모양으로 바꿉니다. (사용자 요청 2026-12-19)
/// - 바깥 틀: 대화창 그림(EXODStage1/UI/DialogueBox)을 9칸 나누기(Sliced)로 늘려 씀 → 진초록 반투명 + 흐린 흰 테두리
/// - 칸 10개: 같은 그림을 작게, 테두리 얇게
/// 씬 파일·팀원 퀵슬롯 코드(QuickSlotController, QuickSlotSlotView)는 건드리지 않고 실행 중에 그림만 바꿉니다.
/// </summary>
[DefaultExecutionOrder(300)]
public class QuickSlotSkin : MonoBehaviour
{
    public static readonly bool Enabled = true;

    private const string BoxPath = "EXODStage1/UI/DialogueBox";
    private const string BarName = "QuickSlot_1";
    private const float SliceBorder = 44f;          // 그림 가장자리에서 테두리+둥근 모서리까지 (px)
    private const float BarBorderScale = 1.5f;      // 클수록 테두리가 얇아짐
    private const float SlotBorderScale = 2.6f;
    private static readonly Color SlotColor = new Color(1f, 1f, 1f, 0.85f);

    private static QuickSlotSkin instance;
    private Sprite slicedBox;
    private Image skinnedBar;
    private float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled || instance != null)
            return;
        GameObject go = new GameObject("퀵슬롯 모양 (대화창과 같게)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<QuickSlotSkin>();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextCheck)
            return;
        nextCheck = Time.unscaledTime + 0.5f;
        if (skinnedBar != null)
            return;

        if (slicedBox == null)
        {
            Sprite box = Resources.Load<Sprite>(BoxPath);
            if (box == null)
                return;
            Rect r = box.rect;
            slicedBox = Sprite.Create(box.texture, r, new Vector2(0.5f, 0.5f), box.pixelsPerUnit, 0,
                SpriteMeshType.FullRect, new Vector4(SliceBorder, SliceBorder, SliceBorder, SliceBorder));
            slicedBox.name = "DialogueBox (Sliced)";
        }

        Image bar = FindBar();
        if (bar == null)
            return;

        Apply(bar, slicedBox, BarBorderScale, Color.white);
        foreach (QuickSlotSlotView slot in bar.GetComponentsInChildren<QuickSlotSlotView>(true))
        {
            Image cell = slot.GetComponent<Image>();
            if (cell != null && cell != slot.IconImage)
                Apply(cell, slicedBox, SlotBorderScale, SlotColor);
        }
        skinnedBar = bar;
    }

    private static void Apply(Image image, Sprite sprite, float borderScale, Color color)
    {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.pixelsPerUnitMultiplier = borderScale;
        image.preserveAspect = false;
        image.color = color;
    }

    private static Image FindBar()
    {
        foreach (QuickSlotController controller in FindObjectsByType<QuickSlotController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (controller.name == BarName)
                return controller.GetComponent<Image>();
        }
        return null;
    }
}
