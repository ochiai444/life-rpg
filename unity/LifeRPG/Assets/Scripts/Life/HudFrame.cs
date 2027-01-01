// HUD 칸 하나: 모서리를 깎은 (또는 옆으로 기울인) 짙은 판 + 주황 테두리. 어떤 크기로 늘려도 모서리와 테두리 굵기가 그대로다.
// 목표 그림: docs/design/concepts/02-hud.png
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class HudFrame : MaskableGraphic
{
    public static readonly Color Navy = new(0.055f, 0.065f, 0.1f, 0.94f);

    /// <summary>모서리를 깎는 길이 (왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래)</summary>
    public Vector4 cut = new(10, 24, 10, 24);
    /// <summary>오른쪽으로 기울이는 길이 (가운데 위 날짜 칸)</summary>
    public float slant;
    /// <summary>테두리 굵기. 0 이면 안쪽만</summary>
    public float line = 3.5f;
    public Color edge = Palette.Sodium;

    public static HudFrame Add(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector4 cut, float slant = 0, Color? edge = null)
    {
        var rt = UiKit.Rect(parent, name, anchor, pos, size);
        var f = rt.gameObject.AddComponent<HudFrame>();
        f.cut = cut;
        f.slant = slant;
        f.edge = edge ?? Palette.Sodium;
        f.color = Navy;
        f.raycastTarget = false;
        return f;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        var outer = Outline(r);
        if (line <= 0) { Fan(vh, outer, color); return; }
        var inner = Inset(outer, line);
        // 테두리는 띠로만 그린다: 반투명한 안쪽에 테두리 색이 비치지 않게
        int n = outer.Count, at = vh.currentVertCount;
        for (int i = 0; i < n; i++) { vh.AddVert(outer[i], edge * new Color(1, 1, 1, color.a > 0 ? 1 : 0), Vector2.zero); vh.AddVert(inner[i], edge, Vector2.zero); }
        for (int i = 0; i < n; i++)
        {
            int a = at + i * 2, b = at + (i + 1) % n * 2;
            vh.AddTriangle(a, b, a + 1);
            vh.AddTriangle(a + 1, b, b + 1);
        }
        Fan(vh, inner, color);
    }

    List<Vector2> Outline(Rect r)
    {
        var p = new List<Vector2>();
        void Corner(Vector2 c, Vector2 before, Vector2 after, float k) { if (k <= 0.01f) p.Add(c); else { p.Add(c + before * k); p.Add(c + after * k); } }
        if (slant != 0)
        {
            p.Add(new(r.xMin + slant, r.yMax)); p.Add(new(r.xMax, r.yMax)); p.Add(new(r.xMax - slant, r.yMin)); p.Add(new(r.xMin, r.yMin));
            return p;
        }
        Corner(new(r.xMin, r.yMax), Vector2.down, Vector2.right, cut.x);
        Corner(new(r.xMax, r.yMax), Vector2.left, Vector2.down, cut.y);
        Corner(new(r.xMax, r.yMin), Vector2.up, Vector2.left, cut.z);
        Corner(new(r.xMin, r.yMin), Vector2.right, Vector2.up, cut.w);
        return p;
    }

    /// <summary>볼록한 도형(시계 방향)의 변을 안쪽으로 d 만큼 민다</summary>
    static List<Vector2> Inset(List<Vector2> p, float d)
    {
        var q = new List<Vector2>();
        int n = p.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = (p[i] - p[(i + n - 1) % n]).normalized, b = (p[(i + 1) % n] - p[i]).normalized;
            Vector2 na = new(a.y, -a.x), nb = new(b.y, -b.x);
            q.Add(p[i] + (na + nb) * (d / (1 + Vector2.Dot(na, nb))));
        }
        return q;
    }

    static void Fan(VertexHelper vh, List<Vector2> p, Color c)
    {
        int at = vh.currentVertCount;
        foreach (var v in p) vh.AddVert(v, c, Vector2.zero);
        for (int i = 1; i + 1 < p.Count; i++) vh.AddTriangle(at, at + i, at + i + 1);
    }
}

/// <summary>칸으로 나뉜 능력치 막대. 마지막 칸은 조금씩 찬다</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class HudSegments : MaskableGraphic
{
    public int count = 7;
    float amount;
    public float Amount { get => amount; set { value = Mathf.Clamp01(value); if (Mathf.Abs(value - amount) < 0.0005f) return; amount = value; SetVerticesDirty(); } }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        const float gap = 2f;
        float w = (r.width - gap * (count - 1)) / count, lean = r.height * 0.2f;
        var empty = new Color(0.26f, 0.29f, 0.35f, 1);
        for (int i = 0; i < count; i++)
        {
            float x = r.xMin + i * (w + gap), k = Mathf.Clamp01(amount * count - i);
            if (k < 1) Quad(x, w, empty);
            if (k > 0) Quad(x, w * k, color);
        }
        void Quad(float x, float width, Color c)
        {
            int at = vh.currentVertCount;
            vh.AddVert(new Vector3(x, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(x + lean, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(x + lean + width, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(x + width, r.yMin), c, Vector2.zero);
            vh.AddTriangle(at, at + 1, at + 2);
            vh.AddTriangle(at, at + 2, at + 3);
        }
    }
}
