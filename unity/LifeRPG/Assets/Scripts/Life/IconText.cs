// 한글 글꼴(맑은 고딕·검은고딕)은 이모지를 그리지 못한다 → 이모지 자리를 비워 두고 그 위에 아이콘 그림을 얹는다.
// 그림: Resources/Emoji/<코드포인트>.png (Noto Emoji, Apache 2.0 — Tools/emoji 참고). 그림이 없는 이모지는 지운다.
// 쓰는 법: IconText.Set(text, "🎓 대학 합격!")
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class IconText : MonoBehaviour
{
    const char Slot = '\u3000'; // 전각 공백 = 글자 하나 너비
    static readonly Regex Emoji = new(@"(?:[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2600-\u27BF\u2B00-\u2BFF\u2300-\u23FF\u2190-\u21FF])\uFE0F?(?:\u200D(?:[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2600-\u27BF])\uFE0F?)*");
    static readonly HashSet<string> FontDrawn = new() { "←", "→", "↓", "↑", "★", "☆", "♪", "♥", "♡", "☰" };
    static readonly Dictionary<string, Texture2D> cache = new();

    Text text;
    readonly List<(int raw, int visible, Texture2D tex)> icons = new();
    readonly List<RawImage> pool = new();

    public static Texture2D Icon(string emoji)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < emoji.Length; i++)
        {
            int cp = char.ConvertToUtf32(emoji, i);
            if (char.IsHighSurrogate(emoji[i])) i++;
            if (cp == 0xFE0F) continue;
            if (sb.Length > 0) sb.Append('_');
            sb.Append(cp.ToString("x"));
        }
        string code = sb.ToString();
        if (cache.TryGetValue(code, out var t)) return t;
        t = Resources.Load<Texture2D>("Emoji/" + code);
        cache[code] = t;
        return t;
    }

    /// <summary>글자에 이모지가 섞여 있으면 아이콘으로 바꿔 보여 준다</summary>
    public static void Set(Text t, string s)
    {
        if (t == null) return;
        var it = t.GetComponent<IconText>();
        if (it == null)
        {
            if (string.IsNullOrEmpty(s) || !Emoji.IsMatch(s)) { t.text = s ?? ""; return; }
            it = t.gameObject.AddComponent<IconText>();
        }
        it.SetText(s);
    }

    public void SetText(string s)
    {
        text ??= GetComponent<Text>();
        icons.Clear();
        s ??= "";
        var sb = new StringBuilder();
        int last = 0;
        foreach (Match m in Emoji.Matches(s))
        {
            sb.Append(s, last, m.Index - last);
            last = m.Index + m.Length;
            if (FontDrawn.Contains(m.Value)) { sb.Append(m.Value); continue; }
            var tex = Icon(m.Value);
            if (tex == null) continue; // 그림이 없으면 지운다 (네모 글자 대신)
            icons.Add((sb.Length, VisibleIndex(sb), tex));
            sb.Append(Slot);
        }
        sb.Append(s, last, s.Length - last);
        text.text = sb.ToString();
        for (int i = icons.Count; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
    }

    /// <summary>리치 텍스트 태그를 뺀 글자 위치</summary>
    int VisibleIndex(StringBuilder sb)
    {
        int n = 0;
        bool tag = false;
        for (int i = 0; i < sb.Length; i++)
        {
            char c = sb[i];
            if (text.supportRichText && c == '<') tag = true;
            if (!tag) n++;
            if (tag && c == '>') tag = false;
        }
        return n;
    }

    void LateUpdate()
    {
        if (text == null || icons.Count == 0) return;
        var gen = text.cachedTextGenerator;
        var chars = gen.characters;
        if (chars.Count == 0) return;
        bool rawIndexing = chars.Count >= text.text.Length; // 버전에 따라 태그가 글자 수에 들어간다
        float ppu = text.pixelsPerUnit;
        float size = text.fontSize * 1.08f;
        for (int i = 0; i < icons.Count; i++)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                go.GetComponent<RawImage>().raycastTarget = false;
                pool.Add(go.GetComponent<RawImage>());
            }
            var (raw, visible, tex) = icons[i];
            int idx = rawIndexing ? raw : visible;
            var img = pool[i];
            if (idx >= chars.Count) { img.gameObject.SetActive(false); continue; }
            var ch = chars[idx];
            // 같은 줄의 높이 (UILineInfo) 로 세로 가운데
            float lineTop = 0, lineH = text.fontSize;
            foreach (var line in gen.lines)
                if (line.startCharIdx <= idx) { lineTop = line.topY; lineH = line.height; }
            img.texture = tex;
            img.color = new Color(1, 1, 1, text.color.a);
            var r = img.rectTransform;
            r.sizeDelta = new Vector2(size, size);
            var center = new Vector2(ch.cursorPos.x + ch.charWidth / 2, lineTop - lineH / 2) / ppu;
            // 생성기 좌표는 Text 의 피벗 기준
            r.anchoredPosition = center + (new Vector2(0.5f, 0.5f) - text.rectTransform.pivot) * 0f;
            r.anchorMin = r.anchorMax = text.rectTransform.pivot;
            img.gameObject.SetActive(text.enabled && text.gameObject.activeInHierarchy);
        }
    }
}
