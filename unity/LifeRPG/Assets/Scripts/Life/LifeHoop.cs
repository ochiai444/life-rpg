// 본편 농구장 골대의 림과 그물 (기둥 · 백보드는 BuildLife 가 만든 상자). 실행할 때 림 고리와 그물 메시를 만들고,
// 자유투(FreeThrowView)가 알려 주는 공 위치 · 림에 맞음 · 그물 통과에 맞춰 그물을 흔들고 림을 떨게 한다.
// 이 오브젝트의 자리 = 림 가운데, +Z(앞) = 백보드에서 코트 쪽.
using UnityEngine;

public class LifeHoop : MonoBehaviour
{
    public Material rimMat, netMat;
    public float rimRadius = 0.2286f, rimTube = 0.01f, netLength = 0.42f;

    const int Around = 16, Rows = 6;
    Transform rim;
    Mesh net;
    Vector3[] nodes, verts;
    float swingT = 99, swingAmp, stretchT = 99, stretchAmp, rimT = 99, rimAmp;
    Vector3 swingDir = Vector3.forward;
    Vector3? ball;
    float ballR = 0.12f;

    void Awake()
    {
        rim = new GameObject("Rim Ring").transform;
        rim.SetParent(transform, false);
        rim.gameObject.AddComponent<MeshFilter>().sharedMesh = Torus(rimRadius + rimTube, rimTube * 1.6f);
        rim.gameObject.AddComponent<MeshRenderer>().sharedMaterial = rimMat;
        var ng = new GameObject("Net");
        ng.transform.SetParent(transform, false);
        net = new Mesh { name = "Net" };
        net.MarkDynamic();
        nodes = new Vector3[Around * (Rows + 1)];
        verts = new Vector3[Around * Rows * 2 * 4 + Around * 4];
        var tris = new int[verts.Length / 4 * 6];
        for (int q = 0; q < verts.Length / 4; q++)
        {
            tris[q * 6] = q * 4; tris[q * 6 + 1] = q * 4 + 1; tris[q * 6 + 2] = q * 4 + 2;
            tris[q * 6 + 3] = q * 4 + 2; tris[q * 6 + 4] = q * 4 + 1; tris[q * 6 + 5] = q * 4 + 3;
        }
        Shape(0);
        net.vertices = verts;
        net.triangles = tris;
        net.RecalculateNormals();
        net.bounds = new Bounds(Vector3.down * netLength * 0.5f, Vector3.one * 1.2f);
        ng.AddComponent<MeshFilter>().sharedMesh = net;
        var mr = ng.AddComponent<MeshRenderer>();
        mr.sharedMaterial = netMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnDestroy() { if (net) Destroy(net); }

    /// <summary>공 자리 (월드). 그물 안을 지나면 그물이 공 둘레로 부푼다. null 이면 없음</summary>
    public void SetBall(Vector3? world, float radius) { ball = world; ballR = radius; }

    /// <summary>공이 그물을 지났다: 아래로 늘어나고 shotDir(월드) 쪽으로 흔들린다</summary>
    public void Swish(Vector3 shotDir, float strength)
    {
        swingDir = transform.InverseTransformDirection(shotDir); swingDir.y = 0; swingDir.Normalize();
        swingT = 0; swingAmp = 0.07f * strength;
        stretchT = 0; stretchAmp = 0.09f * strength;
    }

    /// <summary>공이 림에 맞았다: 림이 떨리고 그물이 조금 흔들린다</summary>
    public void RimHit(Vector3 shotDir, float strength)
    {
        rimT = 0; rimAmp = Mathf.Clamp01(strength) * 2.5f;
        if (swingT > 0.3f || swingAmp < 0.03f)
        {
            swingDir = transform.InverseTransformDirection(shotDir); swingDir.y = 0; swingDir.Normalize();
            swingT = 0; swingAmp = 0.03f * Mathf.Clamp01(strength);
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        swingT += dt; stretchT += dt; rimT += dt;
        rim.localRotation = rimT < 1.5f ? Quaternion.Euler(rimAmp * Mathf.Exp(-rimT * 4) * Mathf.Sin(rimT * 55), 0, 0) : Quaternion.identity;
        Shape(Time.time);
        net.vertices = verts;
        net.RecalculateNormals();
    }

    void Shape(float time)
    {
        float swing = swingT < 4 ? swingAmp * Mathf.Exp(-swingT * 1.6f) * Mathf.Sin(swingT * 9f) : 0;
        float stretch = stretchT < 3 ? stretchAmp * Mathf.Exp(-stretchT * 3f) * (1 - Mathf.Exp(-stretchT * 25f)) : 0;
        Vector3? b = ball.HasValue ? transform.InverseTransformPoint(ball.Value) : null;
        for (int k = 0; k <= Rows; k++)
        {
            float f = k / (float)Rows;
            float r = Mathf.Lerp(rimRadius, rimRadius * 0.58f, f);
            float y = -netLength * f - stretch * f;
            // 바람에 아주 조금 흔들림
            float idle = 0.004f * f * Mathf.Sin(time * 1.3f + k);
            for (int i = 0; i < Around; i++)
            {
                float a = (i + (k % 2) * 0.5f) / Around * Mathf.PI * 2;
                float rr = r;
                if (b is Vector3 bp)
                {
                    float d = y - bp.y;
                    float flat = new Vector2(bp.x, bp.z).magnitude;
                    // 공이 그물 안(림 둘레 안쪽)에 있을 때만, 공 둘레로 부푼다
                    if (flat < rimRadius)
                    {
                        float push = Mathf.Clamp(ballR + 0.015f + flat - rr, 0, 0.12f) * Mathf.Exp(-d * d / (ballR * ballR * 1.6f));
                        rr += push;
                    }
                }
                var p = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                p += swingDir * (swing * Mathf.Pow(f, 1.3f)) + Vector3.right * idle;
                nodes[k * Around + i] = p;
            }
        }
        int v = 0;
        const float w = 0.0065f;
        for (int k = 0; k < Rows; k++)
            for (int i = 0; i < Around; i++)
            {
                // 마름모 그물: 위 매듭 하나에서 아래 두 매듭으로
                var top = nodes[k * Around + i];
                int j0 = k % 2 == 0 ? (i - 1 + Around) % Around : i, j1 = k % 2 == 0 ? i : (i + 1) % Around;
                Strand(ref v, top, nodes[(k + 1) * Around + j0], w);
                Strand(ref v, top, nodes[(k + 1) * Around + j1], w);
            }
        for (int i = 0; i < Around; i++) Strand(ref v, nodes[i], nodes[(i + 1) % Around], w * 1.2f); // 림에 묶인 윗줄
    }

    void Strand(ref int v, Vector3 a, Vector3 b, float w)
    {
        var mid = (a + b) * 0.5f;
        var outDir = new Vector3(mid.x, 0, mid.z).normalized;
        var side = Vector3.Cross(b - a, outDir).normalized * w;
        verts[v++] = a - side; verts[v++] = a + side; verts[v++] = b - side; verts[v++] = b + side;
    }

    static Mesh Torus(float R, float r, int seg = 40, int sides = 8)
    {
        var m = new Mesh { name = "Rim" };
        var vs = new Vector3[(seg + 1) * (sides + 1)];
        var ns = new Vector3[vs.Length];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2;
            var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            for (int j = 0; j <= sides; j++)
            {
                float b = j / (float)sides * Mathf.PI * 2;
                var n = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                vs[i * (sides + 1) + j] = c * R + n * r;
                ns[i * (sides + 1) + j] = n;
            }
        }
        var ts = new int[seg * sides * 6];
        int t = 0;
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a0 = i * (sides + 1) + j, a1 = a0 + sides + 1;
                ts[t++] = a0; ts[t++] = a0 + 1; ts[t++] = a1;
                ts[t++] = a1; ts[t++] = a0 + 1; ts[t++] = a1 + 1;
            }
        m.vertices = vs; m.normals = ns; m.triangles = ts;
        return m;
    }
}
