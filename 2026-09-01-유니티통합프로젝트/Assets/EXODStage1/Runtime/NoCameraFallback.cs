using UnityEngine;

/// <summary>
/// 화면을 그리는 카메라가 하나도 없는 순간(집 카메라가 꺼지고 산책 카메라가 켜지기 전 등)에
/// 에디터에 "Display 1 No cameras rendering" 글자가 뜨는 것을 막습니다. (사용자 제보 2026-12-19)
/// 맨 뒤(depth -100)에서 아무것도 안 찍고 검게만 지우는 카메라를 하나 계속 켜 둡니다.
/// 다른 카메라가 있으면 그 카메라들이 위에 그려서 화면에는 영향이 없습니다.
/// </summary>
public sealed class NoCameraFallback : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("빈 화면 방지 카메라 (NoCameraFallback)");
        DontDestroyOnLoad(go);
        Camera cam = go.AddComponent<Camera>();
        cam.depth = -100f;
        cam.cullingMask = 0;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.orthographic = true;
        cam.useOcclusionCulling = false;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        go.AddComponent<NoCameraFallback>();
    }
}
