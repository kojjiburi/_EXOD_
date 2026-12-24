using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 탈출 엔딩 컷신 마지막 장면: 여자친구 그림 두 장을 초당 6장 속도로 계속 번갈아 보여 줍니다.
/// (애니메이션 영상의 마지막 컷과 같은 속도, 2026-12-23)
///
/// 쓰는 법
/// - UI(캔버스)에 쓸 때: Image가 붙은 오브젝트에 이 스크립트를 붙이고 frames에 그림 두 장을 넣습니다.
/// - 월드(SpriteRenderer)에 쓸 때: SpriteRenderer가 붙은 오브젝트에 붙이면 됩니다.
/// - 대사 창이 떠 있거나 게임이 멈춰도(Time.timeScale = 0) 계속 움직이게 unscaledTime을 씁니다.
/// </summary>
public sealed class EscapeEndingLoop : MonoBehaviour
{
    [Tooltip("번갈아 보여 줄 그림 (EscapeEndingLoop_Character_0, _1 또는 Full_0, _1)")]
    public Sprite[] frames = new Sprite[2];

    [Tooltip("1초에 몇 장 넘길지 (영상과 같은 값: 6)")]
    public float framesPerSecond = 6f;

    private Image image;
    private SpriteRenderer spriteRenderer;
    private float startTime;
    private int shown = -1;

    private void Awake()
    {
        image = GetComponent<Image>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        startTime = Time.unscaledTime;
        shown = -1;
        Show(0);
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0 || framesPerSecond <= 0f)
            return;

        int index = (int)((Time.unscaledTime - startTime) * framesPerSecond) % frames.Length;
        Show(index);
    }

    private void Show(int index)
    {
        if (index == shown || frames == null || index >= frames.Length || frames[index] == null)
            return;
        shown = index;

        if (image != null)
            image.sprite = frames[index];
        if (spriteRenderer != null)
            spriteRenderer.sprite = frames[index];
    }
}
