// 본편 화질: 낮음 · 중간 · 높음. 프로젝트 품질 단계 "Life Low/Mid/High"(각자 URP 에셋: 렌더 배율 · 그림자 · 실시간 반사)를 쓰고,
// 단계에 맞지 않는 조명 · 반사 프로브(LifeTierObject)는 끈다. 고른 값은 PlayerPrefs 에 저장. 씬을 떠나면 원래 품질 단계로 돌려서 시즌 모드는 그대로.
using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-100)]
public class LifeQuality : MonoBehaviour
{
    public static readonly string[] Names = { "낮음", "중간", "높음" };
    public static readonly string[] Levels = { "Life Low", "Life Mid", "Life High" };
    const string Key = "life_gfx_tier";

    public Camera cam;
    public UnityEngine.Rendering.Volume volume;
    public static int Tier { get; private set; } = -1;
    public static event Action<int> Changed;
    static LifeQuality I;
    int original = -1;

    void Awake()
    {
        I = this;
        original = QualitySettings.GetQualityLevel();
        Apply(PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetInt(Key) : DefaultTier());
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        if (original >= 0 && original < QualitySettings.names.Length) QualitySettings.SetQualityLevel(original, true);
    }

    /// <summary>처음 실행: 내장 GPU 는 낮음, 그 밖에는 메모리에 따라 중간 · 높음</summary>
    public static int DefaultTier()
    {
        string n = SystemInfo.graphicsDeviceName.ToLowerInvariant();
        bool integrated = SystemInfo.graphicsDeviceVendorID == 0x8086 || n.Contains("intel") || n.Contains("uhd") || n.Contains("iris")
            || (n.Contains("radeon") && n.Contains("graphics") && !n.Contains("rx"));
        if (integrated) return 0;
        return SystemInfo.graphicsMemorySize >= 6000 ? 2 : 1;
    }

    /// <summary>메뉴에서 고른 화질을 저장하고 바로 적용</summary>
    public static void Set(int tier)
    {
        PlayerPrefs.SetInt(Key, Mathf.Clamp(tier, 0, 2));
        PlayerPrefs.Save();
        if (I) I.Apply(tier);
    }

    void Apply(int t)
    {
        t = Mathf.Clamp(t, 0, 2);
        Tier = t;
        int lv = Array.IndexOf(QualitySettings.names, Levels[t]);
        if (lv >= 0) QualitySettings.SetQualityLevel(lv, true);
        foreach (var o in FindObjectsByType<LifeTierObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool on = t >= o.minTier;
            foreach (var l in o.GetComponents<Light>())
            {
                l.enabled = on;
                if (o.shadowsOnHigh) l.shadows = t == 2 ? LightShadows.Soft : LightShadows.None;
            }
            foreach (var p in o.GetComponents<ReflectionProbe>()) p.enabled = on;
            foreach (var r in o.GetComponents<Renderer>()) r.enabled = on;
        }
        if (cam && cam.TryGetComponent<UniversalAdditionalCameraData>(out var cd))
        {
            cd.antialiasing = t == 0 ? AntialiasingMode.None : t == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cd.antialiasingQuality = AntialiasingQuality.High;
        }
        // 블룸: 낮음은 1/4 해상도 · 4번 흐림, 중간은 1/2 · 5번, 높음은 1/2 · 6번 + 부드러운 확대
        if (volume && volume.profile.TryGet<Bloom>(out var bloom))
        {
            bloom.downscale.Override(t == 0 ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
            bloom.maxIterations.Override(4 + t);
            bloom.highQualityFiltering.Override(t == 2);
        }
        Changed?.Invoke(t);
    }
}
