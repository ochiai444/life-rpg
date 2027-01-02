// 동네 지도 그림: 장면의 길 · 건물 · 연못 · 농구장을 위에서 본 모양대로 칠한다 (실행할 때 한 번). 동네가 바뀌면 지도도 따라 바뀐다.
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;

public static class TownMap
{
    public const int PerMeter = 8;
    public static readonly Rect World = Rect.MinMaxRect((float)Extras.WorldBounds[0], (float)Extras.WorldBounds[1], (float)Extras.WorldBounds[2], (float)Extras.WorldBounds[3]);

    static readonly Color32 Ground = Hex(0x171E2E), Yard = Hex(0x2B3549), Road = Hex(0x59677F), Mark = Hex(0x8793A8), Wall = Hex(0x425B86), Roof = Hex(0x5878AC),
        Water = Hex(0x2D6C9E), Walk = Hex(0x333F55), Trail = Hex(0x4A5468), Green = Hex(0x1B2B33), Court = Hex(0x2A4FA8), Chalk = Hex(0xC9D3E6), Tree = Hex(0x25503C), Lawn = Hex(0x2C5A48), Clay = Hex(0xA85F3C);
    static Color32 Hex(int rgb) => Palette.Hex(rgb);

    // 바닥 재료 → 지도 색 (BuildLife 의 재료 이름)
    static readonly Dictionary<string, (int order, Color32 color)> Floors = new()
    {
        ["C5D636E"] = (0, Yard), ["C474A52"] = (0, Yard), ["C4B4560"] = (0, Yard), ["AsphaltCourtApron"] = (0, Yard), ["PaverWalk"] = (1, Yard),
        ["AsphaltStreet"] = (2, Road), ["AsphaltAlley"] = (2, Road), ["C30353D"] = (3, Road), ["CourtFloor"] = (4, Court), ["TennisApron"] = (3, Lawn), ["TennisClay"] = (4, Clay),
    };

    /// <summary>월드 자리(x, z) → 지도 안의 비율 (0~1)</summary>
    public static Vector2 At(Vector3 p) => new((p.x - World.xMin) / World.width, (p.z - World.yMin) / World.height);

    public static Texture2D Draw(Transform town)
    {
        int w = Mathf.RoundToInt(World.width * PerMeter), h = Mathf.RoundToInt(World.height * PerMeter);
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = Ground;

        // 길 · 보도 · 풀밭은 평면도에서 (적은 차례대로 겹친다)
        var plan = town.GetComponent<TownPlan>();
        var shapes = plan ? plan.shapes : new List<TownPlan.Shape>();
        foreach (var s in shapes) if (s.kind < TownPlan.Kind.House) Fill(s.points, s.kind switch { TownPlan.Kind.Road => Road, TownPlan.Kind.Walk => Walk, TownPlan.Kind.Path => Trail, TownPlan.Kind.Mark => Mark, TownPlan.Kind.Water => Water, _ => Green });

        var all = town.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterial).ToList();
        foreach (var (r, f) in all.Where(r => r.bounds.size.y < 0.15f && Floors.ContainsKey(r.sharedMaterial.name)).Select(r => (r, Floors[r.sharedMaterial.name])).OrderBy(x => x.Item2.order))
        {
            Quad(r.transform, f.color);
            if (r.sharedMaterial.name == "CourtFloor") CourtLines(r.bounds);
            if (r.sharedMaterial.name == "TennisClay") CourtLines(r.bounds, false);
        }
        foreach (var r in all)
        {
            var b = r.bounds;
            bool round = r.GetComponent<MeshFilter>() is { } mf && mf.sharedMesh && mf.sharedMesh.name is "Sphere" or "Cylinder";
            if (r.sharedMaterial.name == "C4FB3F0E3" && b.size.x > 5) Oval(b.center, b.extents.x, b.extents.z, Water);
            else if (r.sharedMaterial.name == "C3F8A3C" && round && b.size.x > 1.5f) Oval(b.center, b.extents.x * 0.8f, b.extents.z * 0.8f, Tree);
            else if (r.sharedMaterial.name == "C6B7280" && round) { Oval(b.center, b.extents.x, b.extents.z, Mark); Oval(b.center, b.extents.x - 0.6f, b.extents.z - 0.6f, Water); }   // 분수
        }
        foreach (var s in shapes) if (s.kind == TownPlan.Kind.Tree) Oval(new Vector3(s.points[0].x, 0, s.points[0].y), s.radius, s.radius, Tree);
        foreach (var s in shapes)
        {
            if (s.kind != TownPlan.Kind.House) continue;
            Fill(s.points, Wall);
            var mid = Vector2.zero; foreach (var p in s.points) mid += p / s.points.Length;
            Fill(s.points.Select(p => p - new Vector2(Mathf.Sign(p.x - mid.x), Mathf.Sign(p.y - mid.y)) * 0.35f).ToArray(), Roof);
        }
        foreach (var r in all.Where(r => r.bounds.max.y >= 1.9f && r.bounds.size.x * r.bounds.size.z >= 7 && r.GetComponent<MeshFilter>().sharedMesh.name == "Cube").OrderBy(r => r.bounds.max.y))
        {
            Quad(r.transform, Wall);
            Quad(r.transform, Roof, 0.35f);
        }

        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Town Map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;

        void Put(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
        int X(float x) => Mathf.RoundToInt((x - World.xMin) * PerMeter);
        int Y(float z) => Mathf.RoundToInt((z - World.yMin) * PerMeter);
        // 돌려 놓은 상자도 그대로: 픽셀마다 상자 안인지 본다
        void Quad(Transform q, Color32 c, float inset = 0)
        {
            var s = q.lossyScale;
            float hx = s.x / 2 - inset, hz = s.z / 2 - inset, far = Mathf.Sqrt(hx * hx + hz * hz);
            float a = q.eulerAngles.y * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            var o = q.position;
            for (int y = Mathf.Max(0, Y(o.z - far)); y <= Mathf.Min(h - 1, Y(o.z + far)); y++)
                for (int x = Mathf.Max(0, X(o.x - far)); x <= Mathf.Min(w - 1, X(o.x + far)); x++)
                {
                    float dx = World.xMin + (x + 0.5f) / PerMeter - o.x, dz = World.yMin + (y + 0.5f) / PerMeter - o.z;
                    if (Mathf.Abs(dx * cos - dz * sin) <= hx && Mathf.Abs(dx * sin + dz * cos) <= hz) px[y * w + x] = c;
                }
        }
        // 여러모꼴: 픽셀 가운데가 안에 있는지 (가로줄마다 만나는 곳의 짝)
        void Fill(Vector2[] v, Color32 c)
        {
            var cross = new List<float>();
            for (int y = Mathf.Max(0, Y(v.Min(q => q.y))); y <= Mathf.Min(h - 1, Y(v.Max(q => q.y))); y++)
            {
                float at = World.yMin + (y + 0.5f) / PerMeter;
                cross.Clear();
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                    if (v[i].y > at != v[j].y > at) cross.Add(v[j].x + (at - v[j].y) / (v[i].y - v[j].y) * (v[i].x - v[j].x));
                cross.Sort();
                for (int k = 0; k + 1 < cross.Count; k += 2)
                    for (int x = Mathf.Max(0, X(cross[k])); x < Mathf.Min(w, X(cross[k + 1])); x++) px[y * w + x] = c;
            }
        }
        void Oval(Vector3 o, float rx, float rz, Color32 c)
        {
            for (int y = Y(o.z - rz); y <= Y(o.z + rz); y++)
                for (int x = X(o.x - rx); x <= X(o.x + rx); x++)
                {
                    float dx = (World.xMin + (x + 0.5f) / PerMeter - o.x) / rx, dz = (World.yMin + (y + 0.5f) / PerMeter - o.z) / rz;
                    if (dx * dx + dz * dz <= 1) Put(x, y, c);
                }
        }
        void CourtLines(Bounds b, bool circle = true)
        {
            int x0 = X(b.min.x + 0.4f), x1 = X(b.max.x - 0.4f), y0 = Y(b.min.z + 0.4f), y1 = Y(b.max.z - 0.4f), mx = X(b.center.x), my = Y(b.center.z);
            for (int k = 0; k < 2; k++)
            {
                for (int x = x0; x <= x1; x++) { Put(x, y0 + k, Chalk); Put(x, y1 - k, Chalk); }
                for (int y = y0; y <= y1; y++) { Put(x0 + k, y, Chalk); Put(x1 - k, y, Chalk); Put(mx + k, y, Chalk); }
            }
            for (int d = 0; circle && d < 360; d += 2)
                for (int k = 0; k < 2; k++) Put(mx + Mathf.RoundToInt(Mathf.Cos(d * Mathf.Deg2Rad) * (12 + k)), my + Mathf.RoundToInt(Mathf.Sin(d * Mathf.Deg2Rad) * (12 + k)), Chalk);
        }
    }
}
