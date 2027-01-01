// 동네의 낮과 저녁: DayCycle 이 바꾸는 시간에 맞춰 하늘, 창문 · 등의 밝기, 바닥에 비친 불빛을 함께 바꾼다.
// 낮에는 창문이 그냥 유리로 보이고, 저녁에는 안쪽 불이 켜진다.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(20)]
public class TownMood : MonoBehaviour
{
    public DayCycle day;
    [Tooltip("저녁에 켜지는 재료")] public List<Material> lit = new();
    [Tooltip("같은 차례: 낮에 남는 밝기 비율")] public List<float> keep = new();

    [Tooltip("낮에는 마르고 저녁에는 젖어 보이는 바닥 재료")] public List<Material> wet = new();

    readonly List<(Material m, float smooth)> floors = new();
    readonly List<(Material m, Color glow, float keep)> live = new();
    float shown = -1;
    static readonly int Night = Shader.PropertyToID("_TownNight"), Fog = Shader.PropertyToID("_TownFog"), Glow = Shader.PropertyToID("_EmissionColor"), Smooth = Shader.PropertyToID("_Smoothness");

    void Start()
    {
        // 재료 파일은 건드리지 않게 실행 중에 쓸 복사본으로 바꿔 끼운다
        var copy = new Dictionary<Material, Material>();
        for (int i = 0; i < lit.Count; i++)
        {
            if (!lit[i] || copy.ContainsKey(lit[i])) continue;
            var m = new Material(lit[i]) { name = lit[i].name };   // 이름은 지도(TownMap)가 본다
            copy[lit[i]] = m;
            live.Add((m, lit[i].GetColor(Glow), keep[i]));
        }
        foreach (var w in wet)
        {
            if (!w || copy.ContainsKey(w)) continue;
            var m = new Material(w) { name = w.name };
            copy[w] = m;
            floors.Add((m, w.GetFloat(Smooth)));
        }
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            if (r.sharedMaterial && copy.TryGetValue(r.sharedMaterial, out var m)) r.sharedMaterial = m;
        LateUpdate();
    }

    void OnDestroy() { foreach (var l in live) Destroy(l.m); foreach (var f in floors) Destroy(f.m); }

    void LateUpdate()
    {
        float n = day ? day.Night : 0;
        Shader.SetGlobalColor(Fog, RenderSettings.fogColor.linear);
        if (Mathf.Abs(n - shown) < 0.002f) return;
        shown = n;
        Shader.SetGlobalFloat(Night, n);
        foreach (var (m, s) in floors) m.SetFloat(Smooth, s * Mathf.Lerp(0.6f, 1, n));
        foreach (var (m, glow, k) in live) m.SetColor(Glow, glow * Mathf.Lerp(k, 1, n));
    }
}
