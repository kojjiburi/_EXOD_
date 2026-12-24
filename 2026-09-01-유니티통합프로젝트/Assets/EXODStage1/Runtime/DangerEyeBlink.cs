using UnityEngine;

/// <summary>
/// 위험도 아이콘을 새 눈 그림으로 바꾸고 깜빡이게 합니다 (사용자 그림·요청 2026-12-19)
/// - 초록: 천천히 깜빡깜빡 / 노랑: 조금 빠르게 / 빨강: 초조한 듯 빠르고 불규칙하게 (빨강 뜬 눈은 지지직 그림)
/// - 여자친구 등장(검은 눈·글리치)은 원래대로 DangerLevel이 그립니다.
/// - 산책 중에도 같은 눈 그림 (2026-12-19): 앞을 봄 초록 / 뒤돌기 직전 말풍선 노랑 / 뒤돌아봄 빨강 / 들킴은 DangerLevel 그대로
/// DangerLevel(팀원 파일)은 건드리지 않고, 매 프레임 그 뒤(LateUpdate)에 그림만 덮어씁니다.
/// 그림: Assets/Resources/EXODStage1/UI/Eye_{Green,Yellow,Red}_{Open,Closed}.png
/// </summary>
// 화면 아이콘(Yan_UI)은 SpriteRendererUiMirror가 LateUpdate(순서 0)에서 복사하므로 그보다 먼저 바꿈
[DefaultExecutionOrder(-50)]
public sealed class DangerEyeBlink : MonoBehaviour
{
    public static readonly bool Enabled = true;
    private const string Folder = "EXODStage1/UI/Eye_";

    // 색별 깜빡임: 뜬 눈 유지 시간(최소~최대), 감은 눈 시간
    private static readonly Vector2 GreenOpen = new Vector2(2.4f, 3.2f);
    private const float GreenClosed = 0.35f;
    private static readonly Vector2 YellowOpen = new Vector2(0.9f, 1.3f);
    private const float YellowClosed = 0.2f;
    private static readonly Vector2 RedOpen = new Vector2(0.18f, 0.55f);
    private const float RedClosed = 0.09f;

    private readonly Sprite[] open = new Sprite[3];
    private readonly Sprite[] closed = new Sprite[3];
    private Yan yan;
    private EXOD.Walk.WalkYandere walkYandere;
    private int lastColor = -1;
    private bool isClosed;
    private float switchAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled)
            return;
        GameObject go = new GameObject("위험도 눈 깜빡임 (DangerEyeBlink)");
        DontDestroyOnLoad(go);
        go.AddComponent<DangerEyeBlink>();
    }

    private void Awake()
    {
        string[] names = { "Green", "Yellow", "Red" };
        for (int i = 0; i < 3; i++)
        {
            open[i] = Resources.Load<Sprite>(Folder + names[i] + "_Open");
            closed[i] = Resources.Load<Sprite>(Folder + names[i] + "_Closed");
        }
    }

    private void LateUpdate()
    {
        if (DangerLevel.Instance == null)
            return;
        if (yan == null)
        {
            yan = FindFirstObjectByType<Yan>(FindObjectsInactive.Include);
            if (yan == null)
                return;
        }
        if (yan.StateRenderer == null)
            return;

        int color;
        if (Stage2HouseLink.IsInStage2)
        {
            color = WalkColor();
            if (color < 0)
            {
                lastColor = -1;
                return;   // 들킴: DangerLevel의 검은 눈 그대로
            }
        }
        else switch (DangerLevel.IconColor)
        {
            case DangerLevel.DangerColor.Green: color = 0; break;
            case DangerLevel.DangerColor.Yellow: color = 1; break;
            case DangerLevel.DangerColor.Red: color = 2; break;
            default: lastColor = -1; return;   // 등장: DangerLevel의 검은 눈·글리치 그대로
        }

        float now = Time.unscaledTime;
        if (color != lastColor)
        {
            // 색이 바뀌면 눈을 번쩍 뜨고 새 박자로
            lastColor = color;
            isClosed = false;
            switchAt = now + OpenTime(color);
        }
        else if (now >= switchAt)
        {
            isClosed = !isClosed;
            switchAt = now + (isClosed ? ClosedTime(color) : OpenTime(color));
        }

        Sprite sprite = isClosed ? closed[color] : open[color];
        if (sprite != null && yan.StateRenderer.sprite != sprite)
            yan.StateRenderer.sprite = sprite;
    }

    // 산책 중 그녀 상태 → 0 초록 / 1 노랑 / 2 빨강 / -1 들킴
    private int WalkColor()
    {
        if (walkYandere == null)
            walkYandere = FindFirstObjectByType<EXOD.Walk.WalkYandere>();
        if (walkYandere == null)
            return 0;
        if (walkYandere.State == EXOD.Walk.YandereState.Caught)
            return -1;
        if (walkYandere.State == EXOD.Walk.YandereState.Watching)
            return 2;
        return walkYandere.IsTurnWarningShown ? 1 : 0;
    }

    private static float OpenTime(int color)
    {
        Vector2 range = color == 0 ? GreenOpen : color == 1 ? YellowOpen : RedOpen;
        // 빨강은 가끔 두 번 연달아 깜빡임 (초조함)
        if (color == 2 && Random.value < 0.3f)
            return 0.08f;
        return Random.Range(range.x, range.y);
    }

    private static float ClosedTime(int color)
    {
        return color == 0 ? GreenClosed : color == 1 ? YellowClosed : RedClosed;
    }
}
