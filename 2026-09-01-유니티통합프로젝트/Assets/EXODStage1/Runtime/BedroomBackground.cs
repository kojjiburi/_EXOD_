using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 침실 배경을 새 그림으로 바꾸고, 조사 영역(달력·베개 사진·메모·서랍장)과 침대 클릭 영역을 새 그림에 맞춥니다. (사용자 그림 최종본 2026-11-13)
/// 그림 파일: Assets/Resources/EXODStage1/Bedroom_Background.png (1672x941, 16:9)
/// 씬(SampleScene)은 건드리지 않고 실행할 때 바꿉니다. 그림 파일이 없으면 예전 배경 그대로 둡니다.
/// 좌표는 1920x1080 기준, 왼쪽 위가 (0,0)입니다. 그림을 다시 그려 위치가 바뀌면 아래 값만 고치면 됩니다.
/// </summary>
public static class BedroomBackground
{
    private const string ResourcePath = "EXODStage1/Bedroom_Background";
    private const string BedroomViewName = "침실 기믹 화면";
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    public static readonly RectInt CalendarRect = new RectInt(1403, 220, 199, 241);
    public static readonly RectInt PillowPhotoRect = new RectInt(855, 513, 147, 145);   // 새 곰(오른쪽 끝 852)과 겹치지 않게 855부터
    public static readonly RectInt MemoRect = new RectInt(454, 379, 126, 163);      // 화병 + 옆 쪽지
    public static readonly RectInt DrawerRect = new RectInt(402, 542, 241, 221);
    public static readonly RectInt BedRect = new RectInt(626, 396, 746, 557);        // DayCycleController 침대 버튼

    // 곰돌이 팔다리 기믹의 곰 그림(1920x1080 통짜 그림)을 새 배경의 안대 곰 자리로 옮기는 양 (오른쪽 +, 아래 +)
    public static readonly Vector2Int BearOffset = new Vector2Int(-190, 95);
    // 곰 클릭 영역 (베개 사진 조사 영역과 겹치지 않게)
    public static readonly RectInt BearHitRect = new RectInt(680, 455, 132, 210);

    // 침대 위 안대 곰을 그대로 쓰는 곰돌이 그림 (2026-12-18). 배경과 같은 1672x941 통짜 그림이라 배경처럼 화면에 늘려 붙이면 자리가 맞음.
    // 팔다리 그림은 예전 팔다리 모양을 새 곰 색으로 칠한 것. 파일이 없으면 예전 곰돌이 그림을 씀.
    private const string NewBearFolder = "EXODStage1/BedroomBear_";
    private static readonly RectInt NewBearHitRect = new RectInt(688, 458, 164, 200);   // 새 안대 곰 (사용자 그림 2026-12-18, 베개 사진 영역 855부터는 피함)
    private static readonly System.Collections.Generic.Dictionary<string, string> NewBearImages = new()
    {
        { "EXODBearGimmick/2026-09-13-Bear-Incomplete", "Incomplete" },
        { "EXODBearGimmick/2026-09-13-Bear-Complete", "Complete" },
        { "EXODBearGimmick/2026-09-13-Bear-Giving", "Giving" },
        { "EXODBearGimmick/2026-11-01-Bear-LeftArm", "LeftArm" },
        { "EXODBearGimmick/2026-11-01-Bear-RightArm", "RightArm" },
        { "EXODBearGimmick/2026-11-01-Bear-LeftLeg", "LeftLeg" },
        { "EXODBearGimmick/2026-11-01-Bear-RightLeg", "RightLeg" },
    };

    /// <summary>새 곰돌이 그림을 쓰는 중인지 (새 침실 배경 + 새 곰 그림 파일이 있으면 true)</summary>
    public static bool HasNewBear => IsActive && Resources.Load<Texture2D>(NewBearFolder + "Incomplete") != null;

    /// <summary>곰돌이 기믹 그림 경로를 새 곰 그림 경로로 바꿈 (새 곰을 안 쓰거나 해당 그림이 없으면 그대로)</summary>
    public static string BearImagePath(string oldPath)
    {
        if (!NewBearImages.TryGetValue(oldPath, out string suffix) || !HasNewBear)
            return oldPath;
        string newPath = NewBearFolder + suffix;
        return Resources.Load<Texture2D>(newPath) != null ? newPath : oldPath;
    }

    // 예전 배경(08_침실_기믹적용_640x360)일 때 값
    private static readonly RectInt OldBedRect = new RectInt(560, 545, 800, 400);
    private static readonly RectInt OldPillowPhotoRect = new RectInt(740, 335, 440, 215);

    private static Sprite sprite;

    /// <summary>새 배경을 쓰는 중인지 (그림 파일이 있으면 true)</summary>
    public static bool IsActive => LoadSprite() != null;

    public static RectInt CurrentBedRect => IsActive ? BedRect : OldBedRect;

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

        Transform bedroom = FindBedroomView();
        if (bedroom == null)
            return;

        if (LoadSprite() == null)
        {
            // 새 그림이 없으면 예전처럼 베개 사진 영역만 줄임 (침대 클릭과 겹치지 않게)
            ApplyItemRect(bedroom, "bedroom_photo", OldPillowPhotoRect);
            return;
        }

        Image image = bedroom.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = sprite;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        ApplyItemRect(bedroom, "bedroom_calendar", CalendarRect);
        ApplyItemRect(bedroom, "bedroom_photo", PillowPhotoRect);
        ApplyItemRect(bedroom, "bedroom_memo", MemoRect);
        ApplyItemRect(bedroom, "bedroom_drawer", DrawerRect);
    }

    /// <summary>
    /// 곰돌이 팔다리 기믹(BearLimbGimmickManager)의 곰 그림·클릭 영역을 새 배경의 곰 자리로 옮깁니다. 새 배경이 없으면 그대로 둡니다.
    /// 두 RectTransform 모두 부모가 화면 전체를 덮는다고 봅니다.
    /// </summary>
    public static void PlaceBear(RectTransform visual, RectTransform hitbox)
    {
        if (!IsActive)
            return;

        if (HasNewBear)
        {
            // 새 곰 그림은 배경과 같은 통짜 그림 → 배경처럼 화면 전체에 늘림
            if (visual != null)
            {
                visual.anchorMin = Vector2.zero;
                visual.anchorMax = Vector2.one;
                visual.offsetMin = Vector2.zero;
                visual.offsetMax = Vector2.zero;
                Image newImage = visual.GetComponent<Image>();
                if (newImage != null)
                    newImage.preserveAspect = false;
            }
            if (hitbox != null)
                SetAnchors(hitbox, NewBearHitRect);
            return;
        }

        if (visual != null)
        {
            float dx = BearOffset.x / ReferenceWidth;
            float dy = BearOffset.y / ReferenceHeight;
            visual.anchorMin = new Vector2(dx, -dy);
            visual.anchorMax = new Vector2(1f + dx, 1f - dy);
            visual.offsetMin = Vector2.zero;
            visual.offsetMax = Vector2.zero;
            Image image = visual.GetComponent<Image>();
            if (image != null)
                image.preserveAspect = false;   // 배경처럼 화면 비율대로 늘려야 곰 자리와 맞음
        }

        if (hitbox != null)
            SetAnchors(hitbox, BearHitRect);
    }

    /// <summary>top-left 기준 1920x1080 사각형을 부모를 꽉 채우는 앵커로 바꿔 넣습니다.</summary>
    public static void SetAnchors(RectTransform rect, RectInt area)
    {
        rect.anchorMin = new Vector2(area.xMin / ReferenceWidth, 1f - area.yMax / ReferenceHeight);
        rect.anchorMax = new Vector2(area.xMax / ReferenceWidth, 1f - area.yMin / ReferenceHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void ApplyItemRect(Transform bedroom, string itemId, RectInt area)
    {
        foreach (InspectableItem item in bedroom.GetComponentsInChildren<InspectableItem>(true))
        {
            if (item.ItemId == itemId)
                SetAnchors((RectTransform)item.transform, area);
        }
    }

    private static Sprite LoadSprite()
    {
        if (sprite != null)
            return sprite;

        Texture2D texture = Resources.Load<Texture2D>(ResourcePath);
        if (texture == null)
            return null;

        sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "Bedroom_Background";
        return sprite;
    }

    private static Transform FindBedroomView()
    {
        foreach (RectTransform rect in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rect.name == BedroomViewName && rect.gameObject.scene.IsValid())
                return rect;
        }
        return null;
    }
}
