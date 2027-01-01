// 지도 위의 나: 보는 쪽을 가리키는 주황 화살표와, 보이는 쪽을 비추는 옅은 부채꼴.
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class MapArrow : MaskableGraphic
{
    /// <summary>부채꼴의 길이 (0 이면 그리지 않는다)</summary>
    public float beam = 70;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float s = rectTransform.rect.height;
        if (beam > 0)
        {
            const int n = 8;
            vh.AddVert(Vector3.zero, new Color(1, 0.85f, 0.6f, 0.42f), Vector2.zero);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(-32, 32, i / (float)n) * Mathf.Deg2Rad;
                vh.AddVert(new Vector3(Mathf.Sin(a), Mathf.Cos(a)) * beam, new Color(1, 0.85f, 0.6f, 0), Vector2.zero);
            }
            for (int i = 0; i < n; i++) vh.AddTriangle(0, i + 1, i + 2);
        }
        Head(s * 1.32f, new Color(0.05f, 0.06f, 0.1f, 1));
        Head(s, color);

        void Head(float k, Color c)
        {
            int at = vh.currentVertCount;
            vh.AddVert(new Vector3(0, 0.56f) * k, c, Vector2.zero);
            vh.AddVert(new Vector3(0.42f, -0.44f) * k, c, Vector2.zero);
            vh.AddVert(new Vector3(0, -0.22f) * k, c, Vector2.zero);
            vh.AddVert(new Vector3(-0.42f, -0.44f) * k, c, Vector2.zero);
            vh.AddTriangle(at, at + 1, at + 2);
            vh.AddTriangle(at, at + 2, at + 3);
        }
    }
}
