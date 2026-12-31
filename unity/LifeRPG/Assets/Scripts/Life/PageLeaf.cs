// 넘어가는 책장 한 장 (UI): 책등(x = 0)을 축으로 오른쪽(각도 0)에서 왼쪽(각도 π)으로 돈다.
// 끝 쪽이 먼저 앞서 가며 종이가 휘고(bend), 들린 만큼 위아래로 조금 커 보이게(가까워 보이게) 그린다.
// 들린 쪽 바닥에는 옅은 그림자를 같이 그린다. 글자는 BookView 가 이 장 위에 따로 얹는다.
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class PageLeaf : MaskableGraphic
{
    /// <summary>책장 너비 · 높이 (책등에서 끝까지)</summary>
    public float pageWidth = 790, pageHeight = 880;
    /// <summary>책등 쪽 각도 (0 = 오른쪽에 펴짐, π = 왼쪽에 펴짐)</summary>
    public float angle;
    /// <summary>끝 쪽이 책등보다 얼마나 앞서는지 (라디안, + 는 왼쪽으로 넘길 때)</summary>
    public float bend;
    public Color paper = new(0.97f, 0.945f, 0.89f), back = new(0.93f, 0.9f, 0.84f);

    const int Columns = 28;

    public void Set(float a, float b)
    {
        angle = a; bend = b;
        SetVerticesDirty();
    }

    /// <summary>열 u (0 = 책등, 1 = 끝) 의 각도</summary>
    public float AngleAt(float u) => Mathf.Clamp(angle + bend * u, 0, Mathf.PI);

    /// <summary>끝 쪽의 화면 x (책등 = 0)</summary>
    public float EdgeX()
    {
        float x = 0, du = 1f / Columns;
        for (int i = 0; i < Columns; i++) x += Mathf.Cos(AngleAt((i + 0.5f) * du)) * du * pageWidth;
        return x;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float du = 1f / Columns;
        float x = 0, z = 0;
        var xs = new float[Columns + 1];
        var zs = new float[Columns + 1];
        var th = new float[Columns + 1];
        th[0] = AngleAt(0);
        for (int i = 0; i < Columns; i++)
        {
            float a = AngleAt((i + 0.5f) * du);
            x += Mathf.Cos(a) * du * pageWidth;
            z += Mathf.Sin(a) * du * pageWidth;
            xs[i + 1] = x; zs[i + 1] = z; th[i + 1] = AngleAt((i + 1) * du);
        }

        // 들린 쪽 아래 그림자: 끝에서 바깥으로 옅어진다
        float lift = Mathf.Sin(Mathf.Clamp(angle + bend * 0.5f, 0, Mathf.PI));
        if (lift > 0.01f)
        {
            float ex = xs[Columns], dir = ex >= 0 ? 1 : -1;
            float w = 90 * lift;
            var c0 = new Color(0, 0, 0, 0.22f * lift * color.a);
            var c1 = new Color(0, 0, 0, 0);
            int b = vh.currentVertCount;
            float h = pageHeight * 0.5f;
            vh.AddVert(new Vector3(ex, -h), c0, Vector2.zero);
            vh.AddVert(new Vector3(ex, h), c0, Vector2.zero);
            vh.AddVert(new Vector3(Mathf.Clamp(ex + dir * w, -pageWidth, pageWidth), h), c1, Vector2.zero);
            vh.AddVert(new Vector3(Mathf.Clamp(ex + dir * w, -pageWidth, pageWidth), -h), c1, Vector2.zero);
            vh.AddTriangle(b, b + 1, b + 2);
            vh.AddTriangle(b, b + 2, b + 3);
        }

        // 종이: 열마다 위아래 두 점. 들릴수록(z) 조금 커지고, 비스듬할수록 어두워진다
        int start = vh.currentVertCount;
        for (int i = 0; i <= Columns; i++)
        {
            float f = 1 + zs[i] / pageWidth * 0.09f;
            float h = pageHeight * 0.5f * f;
            bool front = th[i] < Mathf.PI * 0.5f;
            float shade = 0.74f + 0.26f * Mathf.Abs(Mathf.Cos(th[i]));
            var baseC = front ? paper : back;
            var c = new Color(baseC.r * shade, baseC.g * shade, baseC.b * shade, color.a);
            vh.AddVert(new Vector3(xs[i], -h), c, new Vector2(i * du, 0));
            vh.AddVert(new Vector3(xs[i], h), c, new Vector2(i * du, 1));
        }
        for (int i = 0; i < Columns; i++)
        {
            int a = start + i * 2;
            vh.AddTriangle(a, a + 1, a + 3);
            vh.AddTriangle(a, a + 3, a + 2);
            // 뒤집혀 보이는 면도 그린다 (UI 는 한쪽 면만 그리므로 반대 순서로 한 번 더)
            vh.AddTriangle(a, a + 3, a + 1);
            vh.AddTriangle(a, a + 2, a + 3);
        }
    }
}
