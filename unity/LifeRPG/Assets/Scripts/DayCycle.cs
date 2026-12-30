// 아침(차가운 새벽) → 오후(노을빛) → 저녁(보랏빛 밤 + 나트륨 가로등). 슬롯이 바뀌면 천천히 섞는다.
using System.Collections.Generic;
using UnityEngine;

public class DayCycle : MonoBehaviour
{
    public Light sun;
    public Camera cam;

    struct Look
    {
        public Color sun, sky, equator, ground, fog;
        public float sunI, lamps, pitch, yaw;
    }

    static readonly Look[] Looks =
    {
        new Look { sun = Palette.Hex(0xFFD2A8), sunI = 1.6f, sky = Palette.Hex(0x7F90D0), equator = Palette.Hex(0x9A8C9C), ground = Palette.Hex(0x4A4048), fog = Palette.Hex(0x6A6F96), lamps = 0.35f, pitch = 32, yaw = -40 },
        new Look { sun = Palette.Hex(0xFFC488), sunI = 1.7f, sky = Palette.Hex(0x6A78C8), equator = Palette.Hex(0xB08880), ground = Palette.Hex(0x4A3A3C), fog = Palette.Hex(0x9A7088), lamps = 0.6f, pitch = 28, yaw = 60 },
        new Look { sun = Palette.Hex(0x9C8CFF), sunI = 0.6f, sky = Palette.Hex(0x4A42A0), equator = Palette.Hex(0x5A4A80), ground = Palette.Hex(0x221C2C), fog = Palette.Hex(0x2A2048), lamps = 1f, pitch = 50, yaw = 30 },
    };

    readonly List<Light> lamps = new();
    readonly List<float> lampBase = new();
    Look from, to;
    float t = 1;

    void Start()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Point) continue;
            lamps.Add(l);
            lampBase.Add(l.intensity);
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 28;
        RenderSettings.fogEndDistance = 75;
        from = to = Looks[2];
        Apply(to);
        if (GameLoop.I != null) GameLoop.I.SlotAdvanced += s => Go(s);
    }

    /// <summary>슬롯(0 아침, 1 오후, 2 저녁)으로 바꾼다</summary>
    public void Go(int slot)
    {
        from = Current();
        to = Looks[Mathf.Clamp(slot, 0, 2)];
        t = 0;
    }

    Look cur;
    Look Current() => cur;

    void Update()
    {
        if (t >= 1) return;
        t = Mathf.Min(1, t + Time.deltaTime * 0.6f);
        float e = t * t * (3 - 2 * t);
        Apply(new Look
        {
            sun = Color.Lerp(from.sun, to.sun, e), sunI = Mathf.Lerp(from.sunI, to.sunI, e),
            sky = Color.Lerp(from.sky, to.sky, e), equator = Color.Lerp(from.equator, to.equator, e),
            ground = Color.Lerp(from.ground, to.ground, e), fog = Color.Lerp(from.fog, to.fog, e),
            lamps = Mathf.Lerp(from.lamps, to.lamps, e), pitch = Mathf.Lerp(from.pitch, to.pitch, e), yaw = Mathf.LerpAngle(from.yaw, to.yaw, e),
        });
    }

    void Apply(Look l)
    {
        cur = l;
        if (sun)
        {
            sun.color = l.sun;
            sun.intensity = l.sunI;
            sun.transform.rotation = Quaternion.Euler(l.pitch + 15, l.yaw, 0);
        }
        RenderSettings.ambientSkyColor = l.sky;
        RenderSettings.ambientEquatorColor = l.equator;
        RenderSettings.ambientGroundColor = l.ground;
        RenderSettings.fogColor = l.fog;
        if (cam) cam.backgroundColor = l.fog;
        for (int i = 0; i < lamps.Count; i++) lamps[i].intensity = lampBase[i] * l.lamps;
    }
}
