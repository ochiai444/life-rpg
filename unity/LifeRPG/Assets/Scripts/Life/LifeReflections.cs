// 젖은 바닥이 간판 · 가로등을 비추게 하는 실시간 반사 프로브 갱신.
// 높음: 0.3초마다 시간 분할로 다시 찍음(면 하나씩 여러 프레임에 나눔) · 중간: 시간대(빛)가 바뀔 때만 · 낮음: 프로브 꺼짐(LifeTierObject).
using UnityEngine;
using UnityEngine.Rendering;

public class LifeReflections : MonoBehaviour
{
    public ReflectionProbe[] probes;
    float next;
    Color lastSky = new(-1, 0, 0);
    int lastTier = -1;

    void Update()
    {
        int t = LifeQuality.Tier;
        if (t <= 0 || probes == null) { lastTier = t; return; }
        if (t != lastTier)
        {
            foreach (var p in probes)
            {
                if (!p) continue;
                p.resolution = t == 2 ? 128 : 64;
                p.timeSlicingMode = t == 2 ? ReflectionProbeTimeSlicingMode.IndividualFaces : ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            }
            lastTier = t;
            lastSky = new Color(-1, 0, 0);
        }
        var sky = RenderSettings.ambientSkyColor;
        bool lightChanged = Mathf.Abs(sky.r - lastSky.r) + Mathf.Abs(sky.g - lastSky.g) + Mathf.Abs(sky.b - lastSky.b) > 0.03f;
        if (Time.unscaledTime < next) return;
        if (t == 2 || lightChanged)
        {
            foreach (var p in probes) if (p && p.enabled) p.RenderProbe();
            lastSky = sky;
            next = Time.unscaledTime + (t == 2 ? 0.3f : 0.5f);
        }
    }
}
