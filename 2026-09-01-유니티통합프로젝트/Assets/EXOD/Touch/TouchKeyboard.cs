using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// [터치] 화면 가상 키보드 (터치스크린 브랜치 전용, 2026-12-23 사용자 요청)
/// 터치 모니터를 노트북 화면 공유로 쓰면 윈도우 터치 키보드가 안 떠서, 닉네임·학번이름을 화면 키보드로 입력합니다.
/// - 한글(두벌식, 글자 조합) / 영어 / 숫자, [Shift](쌍자음·대문자 한 번), [지우기], 띄어쓰기, [다음](다음 칸), [완료]
/// - 입력칸을 누르면 그 칸에 입력됨. 실제 키보드로 쳐도 같이 쓸 수 있음 (그 뒤부터 이어서 입력)
/// - 쓰는 곳: StartScreen 기록 남기기 창 (TouchKeyboard.Create)
/// </summary>
public sealed class TouchKeyboard : MonoBehaviour
{
    // ─── 한글 조합 표 (호환 자모) ───
    private const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private const string Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
    private const string Jong = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";

    private static readonly Dictionary<string, char> VowelJoin = new Dictionary<string, char>
    {
        { "ㅗㅏ", 'ㅘ' }, { "ㅗㅐ", 'ㅙ' }, { "ㅗㅣ", 'ㅚ' }, { "ㅜㅓ", 'ㅝ' }, { "ㅜㅔ", 'ㅞ' }, { "ㅜㅣ", 'ㅟ' }, { "ㅡㅣ", 'ㅢ' },
    };
    private static readonly Dictionary<string, char> JongJoin = new Dictionary<string, char>
    {
        { "ㄱㅅ", 'ㄳ' }, { "ㄴㅈ", 'ㄵ' }, { "ㄴㅎ", 'ㄶ' }, { "ㄹㄱ", 'ㄺ' }, { "ㄹㅁ", 'ㄻ' }, { "ㄹㅂ", 'ㄼ' },
        { "ㄹㅅ", 'ㄽ' }, { "ㄹㅌ", 'ㄾ' }, { "ㄹㅍ", 'ㄿ' }, { "ㄹㅎ", 'ㅀ' }, { "ㅂㅅ", 'ㅄ' },
    };
    private static readonly Dictionary<char, string> VowelSplit = Reverse(VowelJoin);
    private static readonly Dictionary<char, string> JongSplit = Reverse(JongJoin);

    // ─── 자판 ───
    private static readonly string[] KoRows = { "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ", "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ", "ㅋㅌㅊㅍㅠㅜㅡ" };
    private static readonly string[] KoShiftRows = { "ㅃㅉㄸㄲㅆㅛㅕㅑㅒㅖ", "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ", "ㅋㅌㅊㅍㅠㅜㅡ" };
    private static readonly string[] EnRows = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };

    private const float KeyW = 128f;
    private const float KeyH = 76f;
    private const float Gap = 8f;

    private static readonly Color PanelColor = new Color(0.07f, 0.04f, 0.05f, 0.97f);
    private static readonly Color KeyColor = new Color(0.20f, 0.14f, 0.14f, 1f);
    private static readonly Color KeyHover = new Color(0.45f, 0.16f, 0.20f, 1f);
    private static readonly Color KeyPress = new Color(0.62f, 0.20f, 0.26f, 1f);
    private static readonly Color ActiveOutline = new Color(0.95f, 0.35f, 0.45f, 1f);
    private static readonly Color IdleOutline = new Color(0.45f, 0.06f, 0.1f, 1f);

    private TMP_InputField[] fields;
    private Action onDone;
    private TMP_FontAsset font;
    private int targetIndex;

    private readonly List<TextMeshProUGUI> letterLabels = new List<TextMeshProUGUI>();
    private readonly List<int> letterRow = new List<int>();
    private readonly List<int> letterCol = new List<int>();
    private TextMeshProUGUI langLabel;
    private Image shiftImage;
    private bool korean = true;
    private bool shift;

    // 조합 상태: 확정된 글자 + 조합 중인 한 글자(초성·중성·종성)
    private string committed = string.Empty;
    private char cho, jung, jong;
    private string lastText;

    /// <summary>parent 아래쪽에 키보드를 만듭니다. fields 순서대로 [다음]이 넘어가고, 마지막 칸에서 [다음]·[완료]는 onDone.</summary>
    public static TouchKeyboard Create(RectTransform parent, TMP_FontAsset font, TMP_InputField[] fields, Action onDone)
    {
        GameObject root = new GameObject("[터치] 화면 키보드", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.transform.SetParent(parent, false);
        TouchKeyboard keyboard = root.AddComponent<TouchKeyboard>();
        keyboard.font = font;
        keyboard.fields = fields;
        keyboard.onDone = onDone;
        keyboard.Build((RectTransform)root.transform);
        for (int i = 0; i < fields.Length; i++)
        {
            int index = i;
            fields[i].onSelect.AddListener(_ => keyboard.SetTarget(index));
        }
        keyboard.SetTarget(0);
        return keyboard;
    }

    private void OnEnable()
    {
        if (fields != null)
            SetTarget(0);
    }

    private TMP_InputField Target => fields != null && targetIndex < fields.Length ? fields[targetIndex] : null;

    private void SetTarget(int index)
    {
        if (fields == null || fields.Length == 0)
            return;
        if (Target != null && index != targetIndex)
            Commit();
        targetIndex = Mathf.Clamp(index, 0, fields.Length - 1);
        for (int i = 0; i < fields.Length; i++)
        {
            Outline outline = fields[i].GetComponent<Outline>();
            if (outline != null)
                outline.effectColor = i == targetIndex ? ActiveOutline : IdleOutline;
        }
        SyncFromField();
    }

    // 실제 키보드 등으로 칸 글자가 바뀌었으면 그 글자부터 이어서 입력
    private void SyncFromField()
    {
        TMP_InputField target = Target;
        if (target == null)
            return;
        if (lastText == null || target.text != lastText)
        {
            committed = target.text ?? string.Empty;
            cho = jung = jong = '\0';
            lastText = committed;
        }
    }

    // ═══════════════════════════════════════════════════
    //  키 처리
    // ═══════════════════════════════════════════════════

    private void Press(Action action)
    {
        TMP_InputField target = Target;
        if (target == null)
            return;
        SyncFromField();

        string savedCommitted = committed;
        char savedCho = cho, savedJung = jung, savedJong = jong;
        action();

        string text = committed + Composing();
        if (target.characterLimit > 0 && text.Length > target.characterLimit)
        {
            committed = savedCommitted;
            cho = savedCho; jung = savedJung; jong = savedJong;
            return;
        }
        Apply();
    }

    private void Apply()
    {
        TMP_InputField target = Target;
        if (target == null)
            return;
        string text = committed + Composing();
        lastText = text;
        target.text = text;
        target.caretPosition = text.Length;
    }

    private void OnLetter(char c)
    {
        bool wasShift = shift;
        Press(() =>
        {
            if (korean && Jung.IndexOf(c) >= 0)
                Vowel(c);
            else if (korean && Cho.IndexOf(c) >= 0)
                Consonant(c);
            else
            {
                Commit();
                committed += c;
            }
        });
        if (wasShift)
        {
            shift = false;
            RefreshLabels();
        }
    }

    private void OnBackspace()
    {
        Press(() =>
        {
            if (cho != '\0' || jung != '\0')
            {
                if (jong != '\0')
                    jong = JongSplit.TryGetValue(jong, out string j) ? j[0] : '\0';
                else if (jung != '\0')
                    jung = VowelSplit.TryGetValue(jung, out string v) ? v[0] : '\0';
                else
                    cho = '\0';
            }
            else if (committed.Length > 0)
            {
                committed = committed.Substring(0, committed.Length - 1);
            }
        });
    }

    private void OnSpace()
    {
        Press(() =>
        {
            Commit();
            committed += " ";
        });
    }

    private void OnNext()
    {
        Press(Commit);
        if (targetIndex < fields.Length - 1)
            fields[targetIndex + 1].ActivateInputField();   // onSelect → SetTarget
        else
            onDone?.Invoke();
    }

    private void OnDone()
    {
        Press(Commit);
        onDone?.Invoke();
    }

    private void OnShift()
    {
        shift = !shift;
        RefreshLabels();
    }

    private void OnLanguage()
    {
        Press(Commit);
        korean = !korean;
        shift = false;
        RefreshLabels();
    }

    // ─── 한글 조합 (두벌식) ───

    private string Composing()
    {
        if (cho == '\0' && jung == '\0')
            return string.Empty;
        if (jung == '\0')
            return cho.ToString();
        if (cho == '\0')
            return jung.ToString();
        int code = 0xAC00 + (Cho.IndexOf(cho) * 21 + Jung.IndexOf(jung)) * 28 + (jong == '\0' ? 0 : Jong.IndexOf(jong));
        return ((char)code).ToString();
    }

    private void Commit()
    {
        committed += Composing();
        cho = jung = jong = '\0';
    }

    private void Consonant(char c)
    {
        if (jung == '\0')
        {
            // 비었거나 자음만 있음 → 새 글자
            if (cho != '\0')
                Commit();
            cho = c;
            return;
        }
        if (cho == '\0')
        {
            // 모음만 있음
            Commit();
            cho = c;
            return;
        }
        if (jong == '\0')
        {
            if (Jong.IndexOf(c) > 0)
                jong = c;
            else
            {
                Commit();
                cho = c;
            }
            return;
        }
        if (JongJoin.TryGetValue(jong.ToString() + c, out char joined))
            jong = joined;
        else
        {
            Commit();
            cho = c;
        }
    }

    private void Vowel(char v)
    {
        if (jung == '\0')
        {
            // 비었으면 모음만, 자음만 있으면 받침 없는 글자
            jung = v;
            return;
        }
        if (jong == '\0')
        {
            if (VowelJoin.TryGetValue(jung.ToString() + v, out char joined))
                jung = joined;
            else
            {
                Commit();
                jung = v;
            }
            return;
        }

        // 받침이 다음 글자의 첫소리로 넘어감 (겹받침은 뒤쪽만)
        char moved;
        if (JongSplit.TryGetValue(jong, out string parts))
        {
            jong = parts[0];
            moved = parts[1];
        }
        else
        {
            moved = jong;
            jong = '\0';
        }
        Commit();
        cho = Cho.IndexOf(moved) >= 0 ? moved : '\0';
        jung = v;
    }

    // ═══════════════════════════════════════════════════
    //  화면 만들기
    // ═══════════════════════════════════════════════════

    private void Build(RectTransform root)
    {
        float width = 10 * KeyW + 9 * Gap + 40f;
        float height = 5 * KeyH + 4 * Gap + 40f;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(width, height);
        root.anchoredPosition = new Vector2(0f, 16f);
        Image panel = root.GetComponent<Image>();
        panel.color = PanelColor;
        panel.raycastTarget = true;
        Outline outline = root.gameObject.AddComponent<Outline>();
        outline.effectColor = IdleOutline;
        outline.effectDistance = new Vector2(3f, -3f);

        // 1줄: 숫자
        string digits = "1234567890";
        for (int i = 0; i < digits.Length; i++)
        {
            char c = digits[i];
            CreateKey(root, c.ToString(), RowX(10, i, 1f), RowY(0), KeyW, () => OnLetter(c));
        }

        // 2~4줄: 글자
        for (int row = 0; row < 3; row++)
        {
            int count = KoRows[row].Length;
            for (int col = 0; col < count; col++)
            {
                int r = row, k = col;
                float x = row == 2 ? RowX(9, col + 1, 1f) : RowX(count, col, 1f);
                TextMeshProUGUI label = CreateKey(root, string.Empty, x, RowY(row + 1), KeyW, () => OnLetterKey(r, k));
                letterLabels.Add(label);
                letterRow.Add(row);
                letterCol.Add(col);
            }
        }

        // 4줄 양끝: Shift / 지우기
        float wide = KeyW * 1.5f + Gap * 0.5f;
        float edge = (10 * KeyW + 9 * Gap) * 0.5f - wide * 0.5f;
        TextMeshProUGUI shiftLabel = CreateKey(root, "Shift", -edge, RowY(3), wide, OnShift);
        shiftImage = shiftLabel.transform.parent.GetComponent<Image>();
        CreateKey(root, "지우기", edge, RowY(3), wide, OnBackspace);

        // 5줄: 한/영, 띄어쓰기, 다음, 완료
        float y = RowY(4);
        float langW = KeyW * 1.5f;
        float sideW = KeyW * 1.6f;
        float spaceW = 10 * KeyW + 9 * Gap - langW - sideW * 2f - Gap * 3f;
        float left = -(10 * KeyW + 9 * Gap) * 0.5f;
        langLabel = CreateKey(root, string.Empty, left + langW * 0.5f, y, langW, OnLanguage);
        CreateKey(root, "띄어쓰기", left + langW + Gap + spaceW * 0.5f, y, spaceW, OnSpace);
        CreateKey(root, "다음", left + langW + spaceW + Gap * 2f + sideW * 0.5f, y, sideW, OnNext);
        CreateKey(root, "완료", left + langW + spaceW + sideW + Gap * 3f + sideW * 0.5f, y, sideW, OnDone);

        RefreshLabels();
    }

    private void OnLetterKey(int row, int col)
    {
        string label = CurrentRow(row);
        if (col < label.Length)
            OnLetter(label[col]);
    }

    private string CurrentRow(int row)
    {
        if (korean)
            return shift ? KoShiftRows[row] : KoRows[row];
        return shift ? EnRows[row].ToUpperInvariant() : EnRows[row];
    }

    private void RefreshLabels()
    {
        for (int i = 0; i < letterLabels.Count; i++)
        {
            string row = CurrentRow(letterRow[i]);
            letterLabels[i].text = letterCol[i] < row.Length ? row[letterCol[i]].ToString() : string.Empty;
        }
        if (langLabel != null)
            langLabel.text = korean ? "한 → 영" : "영 → 한";
        if (shiftImage != null)
            shiftImage.color = shift ? KeyPress : Color.white;
    }

    private static float RowX(int count, int index, float unit)
    {
        float rowWidth = count * KeyW + (count - 1) * Gap;
        return -rowWidth * 0.5f + KeyW * 0.5f + index * (KeyW + Gap) * unit;
    }

    private static float RowY(int row)
    {
        // 맨 위 줄이 0, 아래로 내려감 (패널 아래쪽 기준)
        return 20f + (4 - row) * (KeyH + Gap) + KeyH * 0.5f;
    }

    private TextMeshProUGUI CreateKey(RectTransform parent, string label, float x, float y, float width, Action onClick)
    {
        GameObject go = new GameObject("키 " + label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(width, KeyH);
        rect.anchoredPosition = new Vector2(x, y);

        Image image = go.GetComponent<Image>();
        image.color = Color.white;
        Button button = go.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = KeyColor;
        colors.highlightedColor = KeyHover;
        colors.pressedColor = KeyPress;
        colors.selectedColor = KeyColor;
        colors.fadeDuration = 0.05f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            onClick();
            // 버튼이 선택된 채로 남지 않게 (다음 누름도 바로 반응)
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == go)
                EventSystem.current.SetSelectedGameObject(null);
        });
        EXODSound.AttachUiSounds(go);

        GameObject textGo = new GameObject("글자", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        RectTransform textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = label;
        text.fontSize = label.Length > 2 ? 28f : 36f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static Dictionary<char, string> Reverse(Dictionary<string, char> map)
    {
        Dictionary<char, string> result = new Dictionary<char, string>();
        foreach (KeyValuePair<string, char> pair in map)
            result[pair.Value] = pair.Key;
        return result;
    }
}
