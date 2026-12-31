// 본편 화면을 코드로 만드는 도구 (나이트 리그 디자인: 셰브런 컷 패널, 나트륨 주황 테두리).
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class UiKit
{
    public static Font Display, Body;
    public static Sprite Cut, CutLine, Solid;
    public static readonly Color Ink = new(0.94f, 0.95f, 0.97f);
    public static readonly Color Soft = new(0.62f, 0.66f, 0.74f);
    public static readonly Color Fill = new(0.118f, 0.137f, 0.169f, 0.97f);
    public static readonly Color Fill2 = new(0.17f, 0.19f, 0.23f, 1f);

    public static void Init()
    {
        if (Display != null) return;
        Display = Resources.Load<Font>("Fonts/BlackHanSans");
        Body = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
        Cut = MakeCut(false);
        CutLine = MakeCut(true);
        Solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
    }

    public static Canvas Canvas(string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }
        return c;
    }

    /// <summary>부모 안에 자리 잡은 빈 RectTransform. anchor 와 pivot 은 같은 점, pos 는 그 점에서의 거리</summary>
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(Transform parent, string name, float inset = 0)
    {
        var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static Image Img(Transform parent, string name, Color c, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite = null)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite ?? Solid;
        img.type = sprite == Cut || sprite == CutLine ? Image.Type.Sliced : Image.Type.Simple;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>주황 테두리 + 아스팔트 안쪽의 셰브런 패널</summary>
    public static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? edge = null)
    {
        var o = Img(parent, name, edge ?? Palette.Sodium, anchor, pos, size, CutLine);
        var inner = Img(o.transform, "fill", Fill, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Cut);
        inner.rectTransform.anchorMin = Vector2.zero;
        inner.rectTransform.anchorMax = Vector2.one;
        inner.rectTransform.offsetMin = new Vector2(3, 3);
        inner.rectTransform.offsetMax = new Vector2(-3, -3);
        o.raycastTarget = true; // 패널 뒤로 클릭이 새지 않게
        return o.rectTransform;
    }

    public static Text Label(Transform parent, string name, string s, int size, Color c, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, bool display = false, bool wrap = false)
    {
        var rt = Rect(parent, name, anchor, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = display ? Display : Body;
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.lineSpacing = 1.1f;
        IconText.Set(t, s);
        return t;
    }

    public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, Color? color = null, int fontSize = 30)
    {
        var bg = Color.white;
        var img = Img(parent, name, color ?? Palette.Sodium, anchor, pos, size, Cut);
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>();
        var cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.8f);
        b.colors = cb;
        if (onClick != null) b.onClick.AddListener(() => onClick());
        bool dark = (color ?? Palette.Sodium).grayscale > 0.45f;
        var t = Label(img.transform, "t", label, fontSize, dark ? Palette.Asphalt : Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, true);
        return b;
    }

    public static InputField Input(Transform parent, string name, string placeholder, Vector2 anchor, Vector2 pos, Vector2 size, string value = "")
    {
        var img = Img(parent, name, Fill2, anchor, pos, size, Cut);
        img.raycastTarget = true;
        var text = Label(img.transform, "Text", "", 28, Ink, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(28, 8));
        text.supportRichText = false;
        var ph = Label(img.transform, "Placeholder", placeholder, 26, Soft, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(28, 8));
        ph.fontStyle = FontStyle.Italic;
        var f = img.gameObject.AddComponent<InputField>();
        f.textComponent = text;
        f.placeholder = ph;
        f.text = value;
        f.caretColor = Palette.Sodium;
        f.selectionColor = new Color(1, 0.5f, 0.1f, 0.35f);
        return f;
    }

    public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fill, out Image track)
    {
        track = Img(parent, name, new Color(0, 0, 0, 0.45f), anchor, pos, size);
        var f = Img(track.transform, "fill", fill, new Vector2(0, 0.5f), Vector2.zero, size);
        f.type = Image.Type.Filled;
        f.fillMethod = Image.FillMethod.Horizontal;
        f.fillAmount = 0;
        return f;
    }

    public static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
    }

    public static Color ToneColor(string tone) => tone switch
    {
        "mint" => Palette.Social,
        "pink" => Palette.Sense,
        "sky" => Palette.Court,
        "gold" => Palette.Hazard,
        _ => Palette.Sodium,
    };

    /// <summary>오른쪽 위·왼쪽 아래 모서리를 깎은 9-slice 스프라이트</summary>
    static Sprite MakeCut(bool line)
    {
        const int n = 64, c = 18;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool tr = x + y > 2 * n - 2 - c;
                bool bl = x + y < c;
                float edge = Mathf.Min(Mathf.Abs(x + y - (2 * n - 2 - c)), Mathf.Abs(x + y - c)) / 1.41f;
                byte a = (byte)(tr || bl ? 0 : 255);
                if (!(tr || bl) && edge < 1f) a = (byte)(255 * edge);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(c + 2, c + 2, c + 2, c + 2));
    }
}
