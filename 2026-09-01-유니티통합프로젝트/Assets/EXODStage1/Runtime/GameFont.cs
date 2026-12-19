using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 게임 글꼴 바꾸기 (사용자 제공 폰트 2026-12-19)
/// - 한글 글자 전부: DOS명조 (DOSMyungjo, MIT 라이선스 — Fonts/DOSMyungjo_LICENSE.txt)
/// - 영어 제목 글자("DAY 1", "DAY-2", "Exit or Die", 청혼 엔딩 베일 점수): Vamsteino
/// - DOS명조에 없는 글자(♡ … ★ 「」 등)는 원래 글꼴(Galmuri9)로 대신 그림 (fallback)
/// 씬·프리팹의 글꼴 설정은 그대로 두고, 실행 중에 Galmuri9로 된 글자를 찾아 새 글꼴로 바꿉니다.
/// 코드로 만드는 UI는 EXODUiAssets.Font가 새 글꼴을 돌려줘서 처음부터 새 글꼴.
/// 끄려면 Enabled = false. 글꼴 파일: Assets/Resources/EXODStage1/Fonts/
/// </summary>
[DefaultExecutionOrder(-60)]
public sealed class GameFont : MonoBehaviour
{
    public static readonly bool Enabled = true;

    private const string KoreanPath = "EXODStage1/Fonts/DOSMyungjo";
    private const string LatinPath = "EXODStage1/Fonts/Vamsteino";
    private const float ScanInterval = 0.25f;

    // 영어 제목으로 볼 글자 (태그를 뺀 뒤 전체가 이 모양일 때만)
    private static readonly Regex LatinTitle = new Regex(@"^\s*(DAY\s*-?\s*\d+|Exit or Die|EXOD)\s*$", RegexOptions.IgnoreCase);
    private static readonly Regex Tags = new Regex("<[^>]*>");

    private static TMP_FontAsset korean;
    private static TMP_FontAsset latin;
    private static bool loadTried;
    private static readonly HashSet<TMP_FontAsset> fallbacksAdded = new HashSet<TMP_FontAsset>();

    private float nextScan;

    /// <summary>한글 글꼴 (DOS명조). 못 불러오면 null</summary>
    public static TMP_FontAsset Korean
    {
        get
        {
            Load();
            return korean;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Enabled)
            return;
        GameObject go = new GameObject("게임 글꼴 (GameFont)");
        DontDestroyOnLoad(go);
        go.AddComponent<GameFont>();
        SceneManager.sceneLoaded += (s, m) => SwapAll();
    }

    private static void Load()
    {
        if (loadTried || !Enabled)
            return;
        loadTried = true;

        Font k = Resources.Load<Font>(KoreanPath);
        if (k != null)
        {
            korean = TMP_FontAsset.CreateFontAsset(k, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (korean != null)
                korean.name = "DOSMyungjo (실행 중)";
        }
        else
            Debug.LogWarning("[GameFont] DOS명조 글꼴을 찾지 못했습니다: " + KoreanPath);

        Font l = Resources.Load<Font>(LatinPath);
        if (l != null)
        {
            latin = TMP_FontAsset.CreateFontAsset(l, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (latin != null)
            {
                latin.name = "Vamsteino (실행 중)";
                if (korean != null)
                    latin.fallbackFontAssetTable = new List<TMP_FontAsset> { korean };
            }
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan)
            return;
        nextScan = Time.unscaledTime + ScanInterval;
        SwapAll();
    }

    private static void SwapAll()
    {
        Load();
        if (korean == null)
            return;

        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Swap(t);
    }

    private static void Swap(TMP_Text t)
    {
        if (t == null || t.font == null)
            return;

        TMP_FontAsset current = t.font;
        bool isOld = current.name.StartsWith("Galmuri", System.StringComparison.OrdinalIgnoreCase)
                     || current.name.StartsWith("LiberationSans", System.StringComparison.OrdinalIgnoreCase);
        bool isOurs = current == korean || current == latin;
        if (!isOld && !isOurs)
            return;   // 팀원이 일부러 다른 글꼴을 쓴 곳은 그대로

        // 원래 글꼴은 없는 글자(♡ … 등) 대신 그리기용으로 뒤에 붙임
        if (isOld && fallbacksAdded.Add(current))
        {
            if (korean.fallbackFontAssetTable == null)
                korean.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!korean.fallbackFontAssetTable.Contains(current))
                korean.fallbackFontAssetTable.Add(current);
        }

        bool latinText = t.name == "점수" || t.name == "점수 제목"   // 청혼 엔딩 베일 점수 (PlayerFaintController)
                         || LatinTitle.IsMatch(Tags.Replace(t.text ?? string.Empty, string.Empty));
        TMP_FontAsset want = latin != null && latinText ? latin : korean;
        if (current == want)
            return;

        // 글꼴을 바꾸면 재질이 새로 잡혀 테두리가 사라지므로 다시 넣어 줌
        float outline = t.outlineWidth;
        Color32 outlineColor = t.outlineColor;
        t.font = want;
        if (outline > 0f)
        {
            t.outlineWidth = outline;
            t.outlineColor = outlineColor;
        }
    }
}
