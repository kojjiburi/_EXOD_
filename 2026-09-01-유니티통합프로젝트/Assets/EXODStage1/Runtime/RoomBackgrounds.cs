using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 주방·복도·거실·화장실 배경을 새 그림으로 바꿉니다. (사용자 그림 2026-12-17, 화장실 2026-12-18, 침실은 BedroomBackground)
/// 그림 파일: Assets/Resources/EXODStage1/Kitchen_Background.png, Hallway_Background.png, LivingRoom_Background.png, Bathroom_Background.png (1672x941, 예전 배경과 같은 크기)
/// 화장실 기믹 그림(수건·금고·변기 버튼)은 Bathroom_RRTowel 등 → RestroomGimmick이 BathroomSprite()로 바꿔 씀.
/// 씬(SampleScene)은 건드리지 않고, SliderManager가 방 화면("주방 배경 화면" 등)을 만든 뒤에 그림만 바꿉니다.
/// 그림 파일이 없으면 예전 배경과 예전 클릭 위치를 그대로 씁니다.
/// 기믹 물건(냉장고·메모·하트 자석·현관문)은 따로 그림을 올리지 않고 배경 그림 속 물건 위에 보이지 않는 클릭 영역을 놓습니다.
/// 좌표는 1920x1080 기준, 왼쪽 위가 (0,0)입니다. 그림을 다시 그려 위치가 바뀌면 아래 값만 고치면 됩니다.
/// </summary>
public static class RoomBackgrounds
{
    public const string Kitchen = "주방";
    public const string Hallway = "복도";
    public const string LivingRoom = "거실";
    public const string Bathroom = "화장실";

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    private static readonly Dictionary<string, string> ResourcePaths = new()
    {
        { Kitchen, "EXODStage1/Kitchen_Background" },
        { Hallway, "EXODStage1/Hallway_Background" },
        { LivingRoom, "EXODStage1/LivingRoom_Background" },
        { Bathroom, "EXODStage1/Bathroom_Background" },
    };

    // ─── 주방 (Stage1FridgeGimmick) ───
    public static readonly RectInt FridgeRect = new RectInt(95, 272, 445, 800);       // 냉장고 전체
    public static readonly RectInt FridgeHeartRect = new RectInt(248, 350, 94, 96);   // 하트 자석 (예전 키패드 자리)
    public static readonly RectInt FridgeMemoRect = new RectInt(362, 422, 132, 156);  // 냉장고 메모

    // ─── 복도 (Stage1FrontDoorGimmick) ───
    public static readonly RectInt FrontDoorRect = new RectInt(888, 396, 212, 364);   // 가운데 하트 문

    // ─── 화장실 (RestroomGimmick, Stage1MirrorBoothKey) ───
    public static readonly RectInt BathTowelRect = new RectInt(1410, 211, 240, 122);       // 오른쪽 선반 위 쌓인 수건 (예전 그림에서 분리한 수건)
    public static readonly RectInt BathFlashlightRect = new RectInt(1426, 212, 112, 48);   // 맨 위 왼쪽 수건 자리 (수건을 집으면 그 한 장만 빠지고 여기에 손전등, 2026-12-19)
    public static readonly RectInt BathSafeRect = new RectInt(1672, 680, 178, 225);        // 오른쪽 아래 다이얼 수납장 문 = 금고
    public static readonly RectInt BathRingBoxRect = new RectInt(1719, 752, 84, 63);
    public static readonly RectInt BathRingRect = new RectInt(1737, 752, 48, 48);
    public static readonly RectInt BathToiletButtonRect = new RectInt(1448, 524, 42, 26);  // 변기 물통 위 버튼
    public static readonly RectInt BathMirrorRect = new RectInt(810, 57, 327, 477);        // 가운데 벽거울 (거울 미로)

    // ─── 곰돌이 팔다리 자리 (화면 가운데 기준, 오른쪽 +x, 위쪽 +y) ───
    // 퀵슬롯(화면 아래쪽)에 가려지지 않게 화면 위쪽 1920x1080 기준 y 850보다 위에 둡니다.
    private static readonly Dictionary<string, Vector2> LimbPositions = new()
    {
        { "bear_left_arm", new Vector2(60f, -245f) },    // 거실: 소파 가운데 검은 쿠션 오른쪽 자리
        { "bear_right_arm", new Vector2(150f, -125f) },  // 주방: 전자레인지가 없어서 가스레인지 위 냄비
        { "bear_left_leg", new Vector2(600f, 20f) },     // 복도: 오른쪽 벽 빈 액자
        { "bear_right_leg", new Vector2(544f, -232f) },  // 화장실: 변기 뚜껑 위 (변기 속은 퀵슬롯에 가려져서)
    };

    private static readonly Dictionary<string, Sprite> sprites = new();

    /// <summary>그 방이 새 배경을 쓰는 중인지 (그림 파일이 있으면 true)</summary>
    public static bool IsActive(string roomName) => LoadSprite(roomName) != null;

    /// <summary>새 배경이면 newArea(1920x1080 픽셀, 왼쪽 위 기준), 아니면 oldArea(비율, 왼쪽 아래 기준)</summary>
    public static Rect Pick(string roomName, RectInt newArea, Rect oldArea)
    {
        return IsActive(roomName) ? ToRatio(newArea) : oldArea;
    }

    /// <summary>곰돌이 팔다리 위치. 그 방이 새 배경이 아니거나 정해진 자리가 없으면 원래 위치.</summary>
    public static Vector2 LimbPosition(string roomName, string limbId, Vector2 original)
    {
        return IsActive(roomName) && LimbPositions.TryGetValue(limbId, out Vector2 position) ? position : original;
    }

    /// <summary>새 화장실 배경이면 newRect, 아니면 oldRect (둘 다 1920x1080 픽셀, 왼쪽 위 기준)</summary>
    public static RectInt PickBathroom(RectInt newRect, RectInt oldRect) => IsActive(Bathroom) ? newRect : oldRect;

    /// <summary>새 화장실 배경일 때 쓸 화장실 기믹 그림 (Resources/EXODStage1/Bathroom_이름). 없으면 null → 예전 그림.</summary>
    public static Sprite BathroomSprite(string name)
    {
        if (!IsActive(Bathroom))
            return null;
        string key = "화장실/" + name;
        if (sprites.TryGetValue(key, out Sprite cached) && cached != null)
            return cached;
        Texture2D texture = Resources.Load<Texture2D>("EXODStage1/Bathroom_" + name);
        if (texture == null)
            return null;
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = texture.name;
        sprites[key] = sprite;
        return sprite;
    }

    /// <summary>1920x1080 픽셀(왼쪽 위 기준) → 비율(왼쪽 아래 기준)</summary>
    public static Rect ToRatio(RectInt area)
    {
        return Rect.MinMaxRect(
            area.xMin / ReferenceWidth, 1f - area.yMax / ReferenceHeight,
            area.xMax / ReferenceWidth, 1f - area.yMin / ReferenceHeight);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHandler()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        GameObject runner = new GameObject("[방 배경 교체]");
        runner.AddComponent<Applier>();
    }

    private static Sprite LoadSprite(string roomName)
    {
        if (sprites.TryGetValue(roomName, out Sprite cached) && cached != null)
            return cached;
        if (!ResourcePaths.TryGetValue(roomName, out string path))
            return null;

        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
            return null;

        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = texture.name;
        sprites[roomName] = sprite;
        return sprite;
    }

    /// <summary>SliderManager가 방 화면을 만들 때까지 기다렸다가 그림을 바꾸고 사라집니다.</summary>
    private sealed class Applier : MonoBehaviour
    {
        private const float GiveUpSeconds = 5f;
        private readonly HashSet<string> done = new();
        private float elapsed;

        private void Update()
        {
            foreach (string roomName in ResourcePaths.Keys)
            {
                if (done.Contains(roomName))
                    continue;

                Sprite sprite = LoadSprite(roomName);
                if (sprite == null)
                {
                    done.Add(roomName);
                    continue;
                }

                RectTransform view = Stage1Room.FindRoomView(roomName);
                if (view == null)
                    continue;

                Image image = view.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = sprite;
                    image.color = Color.white;
                    image.preserveAspect = false;
                }
                done.Add(roomName);
            }

            elapsed += Time.unscaledDeltaTime;
            if (done.Count >= ResourcePaths.Count || elapsed > GiveUpSeconds)
                Destroy(gameObject);
        }
    }
}
