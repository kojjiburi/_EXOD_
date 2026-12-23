using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방 이동 화살표(SliderManager의 LeftButton/RightButton) 배경을 바꿉니다. (사용자 요청 2026-12-19)
/// - 예전 배경 그림에 박혀 있던 검은 '>' 모양을 없애고, 깨끗한 반원만 그림
/// - 반원은 침실 벽지보다 조금 어두운 진초록 (처음엔 분홍 반투명이었음). 흰 '<' '>' 글자(Navigation Arrow)는 그대로
/// 씬 파일·SliderManager는 건드리지 않고 실행 중에 그림만 바꿉니다.
/// </summary>
public class SliderArrowSkin : MonoBehaviour
{
    public static readonly bool Enabled = true;

    private static readonly Color HalfCircleColor = new Color(0.05f, 0.11f, 0.08f, 0.85f);   // 침실 진초록 벽지보다 조금 어둡게 (2026-12-19)

    private static SliderArrowSkin instance;
    private Sprite leftHalf;
    private Sprite rightHalf;
    private Button skinnedLeft;
    private Button skinnedRight;
    private float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled || instance != null)
            return;
        GameObject go = new GameObject("방 이동 화살표 모양");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SliderArrowSkin>();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextCheck)
            return;
        nextCheck = Time.unscaledTime + 0.5f;

        SliderManager slider = SliderManager.Instance;
        if (slider == null)
            return;
        if (leftHalf == null)
        {
            leftHalf = MakeHalfCircle(true);
            rightHalf = MakeHalfCircle(false);
        }

        if (slider.leftButton != null && slider.leftButton != skinnedLeft)
        {
            Apply(slider.leftButton, leftHalf);
            skinnedLeft = slider.leftButton;
        }
        if (slider.rightButton != null && slider.rightButton != skinnedRight)
        {
            Apply(slider.rightButton, rightHalf);
            skinnedRight = slider.rightButton;
        }
    }

    private static void Apply(Button button, Sprite sprite)
    {
        Image image = button.GetComponent<Image>();
        if (image == null)
            return;
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = HalfCircleColor;
    }

    // 화면 가장자리에 붙는 반원. roundOnRight=true면 왼쪽 버튼용(평평한 쪽이 왼쪽 화면 끝)
    private static Sprite MakeHalfCircle(bool roundOnRight)
    {
        const int w = 128, h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[w * h];
        float cx = roundOnRight ? 0f : w;
        float cy = h * 0.5f;
        float radius = h * 0.5f - 2f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - dist + 0.5f);   // 가장자리 부드럽게
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = roundOnRight ? "반원 (왼쪽)" : "반원 (오른쪽)";
        return sprite;
    }
}
