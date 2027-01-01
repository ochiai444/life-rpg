// 아침(밝은 낮) → 오후(따뜻한 낮) → 저녁(보랏빛 밤 + 나트륨 가로등). 슬롯이 바뀌면 천천히 섞는다.
using System.Collections.Generic;
using UnityEngine;

public class DayCycle : MonoBehaviour
{
    public Light sun;
    public Camera cam;
    [Tooltip("있으면 저녁에만 켜지는 밤 색 보정 볼륨 (본편만, 시즌 모드는 비워 둔다)")] public UnityEngine.Rendering.Volume nightGrade;
    [Tooltip("안개가 시작하고 끝나는 거리")] public float fogStart = 28, fogEnd = 75;
    [Tooltip("저녁의 은은한 빛을 이만큼 곱한다 (1 = 그대로)")] public float nightFill = 1;
    [Tooltip("켜면 저녁을 노을 진 동네 빛으로 (본편). 끄면 시즌 모드의 보랏빛 밤")] public bool duskTown;
    /// <summary>지금 얼마나 저녁인지 (0 낮 ~ 1 저녁)</summary>
    public float Night => cur.lamps;

    struct Look
    {
        public Color sun, sky, equator, ground, fog;
        public float sunI, lamps, pitch, yaw;
    }

    // 아침·오후는 밝은 낮(파란 하늘, 강한 해, 가로등 꺼짐), 저녁은 나이트 리그의 보랏빛 밤 그대로
    static readonly Look[] Looks =
    {
        new Look { sun = Palette.Hex(0xFFF4E0), sunI = 2.0f, sky = Palette.Hex(0xA8CCF5), equator = Palette.Hex(0xC4CCD4), ground = Palette.Hex(0x6E6A60), fog = Palette.Hex(0xA9D2F5), lamps = 0f, pitch = 40, yaw = -40 },
        new Look { sun = Palette.Hex(0xFFE9C8), sunI = 2.1f, sky = Palette.Hex(0x98C2F0), equator = Palette.Hex(0xD0C6B4), ground = Palette.Hex(0x6E645A), fog = Palette.Hex(0xB2D4F0), lamps = 0f, pitch = 48, yaw = 60 },
        new Look { sun = Palette.Hex(0x9C8CFF), sunI = 0.6f, sky = Palette.Hex(0x4A42A0), equator = Palette.Hex(0x5A4A80), ground = Palette.Hex(0x221C2C), fog = Palette.Hex(0x2A2048), lamps = 1f, pitch = 50, yaw = 30 },
    };

    static readonly Look Dusk = new() { sun = Palette.Hex(0xD2AAC6), sunI = 0.55f, sky = Palette.Hex(0x44568F), equator = Palette.Hex(0x6A5A7C), ground = Palette.Hex(0x2E2630), fog = Palette.Hex(0x2C2448), lamps = 1f, pitch = 50, yaw = 30 };
    Look At(int slot) => slot >= 2 && duskTown ? Dusk : Looks[Mathf.Clamp(slot, 0, 2)];

    readonly List<Light> lamps = new();
    readonly List<float> lampBase = new();
    Look from, to;
    float t = 1;

    void Start()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional) continue;   // 가로등 · 간판 · 창문 불빛 (점 · 스폿)
            lamps.Add(l);
            lampBase.Add(l.intensity);
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;
        from = to = At(2);
        Apply(to);
        if (GameLoop.I != null) GameLoop.I.SlotAdvanced += s => Go(s);
    }

    /// <summary>슬롯(0 아침, 1 오후, 2 저녁)으로 바꾼다</summary>
    public void Go(int slot)
    {
        from = Current();
        to = At(slot);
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
        float fill = Mathf.Lerp(1, nightFill, l.lamps);
        RenderSettings.ambientSkyColor = l.sky * fill;
        RenderSettings.ambientEquatorColor = l.equator * fill;
        RenderSettings.ambientGroundColor = l.ground * fill;
        RenderSettings.fogColor = l.fog;
        if (cam) cam.backgroundColor = l.fog;
        for (int i = 0; i < lamps.Count; i++) lamps[i].intensity = lampBase[i] * l.lamps;
        if (nightGrade) nightGrade.weight = l.lamps;
    }
}
