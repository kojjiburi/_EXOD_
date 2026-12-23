using UnityEngine;

/// <summary>
/// 화면을 그리는 카메라가 하나도 없는 순간(집 카메라가 꺼지고 산책 카메라가 켜지기 전 등)에
/// 에디터에 "Display 1 No cameras rendering" 글자가 뜨는 것을 막습니다. (사용자 제보 2026-12-19)
/// 다른 카메라가 하나도 없을 때만 켜져서 화면을 검게 지웁니다.
/// (2026-12-20) 늘 켜 두면 산책 중에 대화창 등 화면 UI가 통째로 안 보이는 문제가 있어서,
///              다른 카메라가 있으면 꺼 둠.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class NoCameraFallback : MonoBehaviour
{
    private Camera cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("빈 화면 방지 카메라 (NoCameraFallback)");
        DontDestroyOnLoad(go);
        Camera camera = go.AddComponent<Camera>();
        camera.depth = -100f;
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.useOcclusionCulling = false;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.enabled = false;
        go.AddComponent<NoCameraFallback>().cam = camera;
    }

    // 모든 스크립트가 카메라를 켜고 끈 뒤(맨 마지막)에 확인
    private void LateUpdate()
    {
        if (cam == null)
            return;
        int others = Camera.allCamerasCount - (cam.enabled ? 1 : 0);
        bool need = others <= 0;
        if (cam.enabled != need)
            cam.enabled = need;
    }
}
