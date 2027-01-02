// 줄거리에 쓰는 소리를 코드로 합성한다 (외부 음원 없음). 처음 틀 때 하나씩 만든다.
//   다섯 소리: ting(땡) voice(떨리는 목소리) pang(우산 펴는 소리) step(타닥, 탁) tok(톡, 톡)
//   멜로디(hum)는 이 게임을 위해 새로 지은 짧은 자장가다.
using System;
using UnityEngine;

public static class StorySounds
{
    const int Rate = 44100;
    /// <summary>작년 무대의 박수: 짝. …짝짝. (초) 지호가 마이크를 두드리는 박자와 화면의 빛 · 손도 이것을 쓴다</summary>
    public static readonly float[] ClapBeat = { 0.05f, 1.1f, 1.42f };

    /// <summary>이름에 맞는 소리 (모르는 이름이면 null)</summary>
    public static AudioClip Make(string name)
    {
        var r = new System.Random(name.Length * 31 + name[0]);
        float Rnd() => (float)r.NextDouble() * 2 - 1;
        // 피아노 한 음: piano-60 (미디 번호)
        if (name.StartsWith("piano-") && int.TryParse(name.Substring(6), out int midi))
        {
            float hz = 440 * Mathf.Pow(2, (midi - 69) / 12f);
            return Clip(name, 1.4f, (d, i, t) => (Sin(hz, t) + 0.5f * Sin(hz * 2.001f, t) * Mathf.Exp(-t * 2) + 0.25f * Sin(hz * 3.003f, t) * Mathf.Exp(-t * 4) + 0.12f * Sin(hz * 4.01f, t) * Mathf.Exp(-t * 7)) * Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t * 300) * 0.34f);
        }
        switch (name)
        {
            case "ting": return Clip(name, 1.6f, (d, i, t) => (Sin(1568, t) + 0.6f * Sin(3140, t) * Mathf.Exp(-t * 3) + 0.3f * Sin(5270, t) * Mathf.Exp(-t * 7)) * Mathf.Exp(-t * 2.6f) * 0.3f);
            case "tok": return Hits(name, 0.8f, new[] { 0.02f, 0.36f }, new[] { 1f, 0.85f }, t => (Sin(1250, t) + 0.5f * Sin(2100, t)) * Mathf.Exp(-t * 75) * 0.4f);
            case "stick": return Hits(name, 0.2f, new[] { 0f }, new[] { 1f }, t => (Sin(1900, t) + 0.6f * Sin(3300, t)) * Mathf.Exp(-t * 60) * 0.45f);
            // 타닥, 탁: 두 번은 빠르게, 한 번은 늦게 (박자가 어긋난 발소리)
            case "step": return Hits(name, 1.2f, new[] { 0.02f, 0.17f, 0.72f }, new[] { 0.8f, 0.65f, 1f }, t => (Sin(120, t) + 0.5f * Sin(260, t) + 0.8f * Rnd() * Mathf.Exp(-t * 40)) * Mathf.Exp(-t * 26) * 0.5f);
            case "clap": return Hits(name, 2.4f, ClapBeat, new[] { 0.7f, 0.8f, 1f }, t => Rnd() * Mathf.Exp(-t * 55) * 0.5f);
            case "mic-tap": return Hits(name, 1.9f, ClapBeat, new[] { 0.7f, 0.8f, 1f }, t => (Sin(165 - 120 * t, t) + 0.4f * Sin(330, t) + 0.5f * Rnd() * Mathf.Exp(-t * 90)) * Mathf.Exp(-t * 32) * 0.55f);   // 손가락으로 마이크 두드리기
            case "laugh":   // 한 명이 터뜨리고, 옆에서 한 명이 더 웃는다. 그러다 뚝 끊긴다
            {
                float lp = 0;
                float Ha(float t, float at, int n, float hz)
                {
                    float sum = 0;
                    for (int k = 0; k < n; k++)
                    {
                        float env = Env(t, at + k * 0.19f, 0.15f), f = hz * (1 - 0.045f * k);
                        if (env > 0) sum += env * (1 - 0.1f * k) * (Sin(f, t) + 0.6f * Sin(f * 2, t) + 0.45f * Sin(f * 3, t) + 0.2f * Sin(f * 4, t) + lp * 0.9f);
                    }
                    return sum;
                }
                return Clip(name, 2.4f, (d, i, t) => { lp += (Rnd() - lp) * 0.4f; return (Ha(t, 0.05f, 6, 270) + 0.85f * Ha(t, 1.0f, 6, 350)) * 0.16f; });
            }
            case "cry":    // 멀리서 들리는 아기 울음 두 번
                return Clip(name, 1.8f, (d, i, t) => (Sin(430 + 60 * Mathf.Sin(t * 5), t) + 0.4f * Sin(860, t)) * (Env(t, 0.05f, 0.7f) + Env(t, 0.95f, 0.75f)) * 0.16f);
            case "dial": return Clip(name, 0.6f, (d, i, t) => (Rnd() * 0.5f + Sin(820, t) * 0.4f) * (Mathf.Repeat(t * 22, 1) < 0.25f ? 1 : 0.05f) * Env(t, 0, 0.55f) * 0.35f);   // 번호판이 돌아가는 소리
            case "gun": return Clip(name, 0.7f, (d, i, t) => Rnd() * Mathf.Exp(-t * 14) * 0.6f);
            case "snap": return Clip(name, 0.35f, (d, i, t) => (Rnd() * Mathf.Exp(-t * 120) + Sin(700 - 900 * t, t) * Mathf.Exp(-t * 22) * 0.5f) * 0.6f);
            case "pang":
            {
                float lp = 0;
                return Clip(name, 0.6f, (d, i, t) => { lp += (Rnd() - lp) * 0.25f; return (lp * 2.2f * Mathf.Exp(-t * 13) + Sin(150 - 120 * t, t) * Mathf.Exp(-t * 18)) * 0.6f; });
            }
            case "voice":   // 떨리는 두 마디. 말은 자막이 한다
                return Clip(name, 1.1f, (d, i, t) => (Sin(310, t + 0.004f * Mathf.Sin(t * 42)) + 0.4f * Sin(620, t)) * (Env(t, 0, 0.18f) + Env(t, 0.32f, 0.2f) + Env(t, 0.52f, 0.5f)) * 0.22f);
            case "whistle": return Clip(name, 0.7f, (d, i, t) => (Sin(2650, t) + 0.5f * Sin(2790, t)) * (0.7f + 0.3f * Mathf.Sin(t * 180)) * Env(t, 0, 0.62f) * 0.2f);
            case "blow":
            {
                float lp = 0;
                return Clip(name, 0.6f, (d, i, t) => { lp += (Rnd() - lp) * 0.4f; return lp * Env(t, 0, 0.5f) * 0.6f; });
            }
            case "applause":
            {
                var data = new float[(int)(Rate * 4f)];
                for (int k = 0; k < 420; k++)
                {
                    float at = (float)r.NextDouble() * 3.7f, amp = 0.16f * Mathf.Clamp01(at * 3) * Mathf.Clamp01((3.9f - at) * 0.8f);
                    int o = (int)(at * Rate);
                    for (int i = 0; i < Rate / 25 && o + i < data.Length; i++) data[o + i] += Rnd() * Mathf.Exp(-i / (float)Rate * 80) * amp;
                }
                return Done(name, data);
            }
            // ---- 되풀이해서 트는 소리 (앞뒤가 이어지게 끝을 겹친다) ----
            case "rain":
            {
                float lp = 0, lp2 = 0;
                return Loop(name, 3f, t => { float n = Rnd(); lp += (n - lp) * 0.35f; lp2 += (n - lp2) * 0.04f; return (lp - lp2) * 0.34f + (r.NextDouble() < 0.0009 ? 0.3f : 0); });
            }
            case "hiss": { float lp = 0; return Loop(name, 2f, t => { lp += (Rnd() - lp) * 0.7f; return lp * 0.14f + Sin(120, t) * 0.03f; }); }
            case "chair": return Hits(name, 2.4f, new[] { 0.2f, 0.9f, 1.7f }, new[] { 1f, 0.6f, 0.8f }, t => Mathf.Sign(Sin(170 + 90 * t, t)) * Env(t, 0, 0.28f) * 0.12f + Rnd() * Env(t, 0, 0.25f) * 0.05f);
            case "cough": return Hits(name, 3f, new[] { 0.5f, 0.85f }, new[] { 1f, 0.7f }, t => (Rnd() * 0.6f + Sin(190 - 200 * t, t)) * Mathf.Exp(-t * 17) * 0.3f);
            case "breath": { float lp = 0; return Loop(name, 3f, t => { lp += (Rnd() - lp) * 0.22f; float p = t % 1.5f; return lp * (Env(p, 0, 0.55f) + 0.7f * Env(p, 0.75f, 0.6f)) * 0.5f; }); }
            case "pant": { float lp = 0; return Loop(name, 1.2f, t => { lp += (Rnd() - lp) * 0.3f; float p = t % 0.6f; return lp * (Env(p, 0, 0.24f) + 0.7f * Env(p, 0.3f, 0.26f)) * 0.55f; }); }
            case "siren": return Loop(name, 2f, t => Osc2(t) * 0.07f);
            case "hum": return Hum(name, 1f, 99);
            case "hum-low": return Hum(name, 0.5f, 99);
            case "hum-cut": return Hum(name, 0.5f, 4);
        }
        return null;
    }

    // 자장가 한 도막 (높이 Hz, 길이 박). 테이프, 지호의 노래, 복도의 콧노래가 모두 이것이다
    static readonly (float hz, float beats)[] Melody =
    {
        (392.0f, 1), (493.9f, 1), (440.0f, 1), (392.0f, 2), (329.6f, 1), (392.0f, 1), (440.0f, 1), (587.3f, 1), (493.9f, 3),
        (587.3f, 1), (659.3f, 1), (587.3f, 1), (493.9f, 2), (440.0f, 1), (392.0f, 1), (329.6f, 1), (440.0f, 1), (392.0f, 3),
    };

    static AudioClip Hum(string name, float pitch, int notes)
    {
        const float beat = 0.42f;
        float len = 0.3f;
        for (int k = 0; k < Melody.Length && k < notes; k++) len += Melody[k].beats * beat;
        var data = new float[(int)(Rate * len)];
        float at = 0;
        for (int k = 0; k < Melody.Length && k < notes; k++)
        {
            float dur = Melody[k].beats * beat, ph = 0;
            int o = (int)(at * Rate), n = (int)((dur + 0.12f) * Rate);
            for (int i = 0; i < n && o + i < data.Length; i++)
            {
                float t = i / (float)Rate;
                ph += Melody[k].hz * pitch * (1 + 0.006f * Mathf.Sin(t * 33) * Mathf.Clamp01(t * 3)) / Rate;
                float env = Mathf.Clamp01(t / 0.07f) * Mathf.Clamp01((dur + 0.1f - t) / 0.16f);
                data[o + i] += (Mathf.Sin(ph * 2 * Mathf.PI) + 0.35f * Mathf.Sin(ph * 4 * Mathf.PI) + 0.12f * Mathf.Sin(ph * 6 * Mathf.PI)) * env * 0.2f;
            }
            at += dur;
        }
        return Done(name, data);
    }

    static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
    static float Osc2(float t) { float hz = (t % 2f) < 1f ? 720 : 560; return Sin(hz, t) + 0.3f * Sin(hz * 2, t); }
    /// <summary>at 에서 시작해 len 동안 부풀었다 꺼지는 크기</summary>
    static float Env(float t, float at, float len) { float k = (t - at) / len; return k <= 0 || k >= 1 ? 0 : Mathf.Sin(k * Mathf.PI); }

    static AudioClip Clip(string name, float len, Func<float[], int, float, float> f)
    {
        var data = new float[(int)(Rate * len)];
        for (int i = 0; i < data.Length; i++) data[i] = f(data, i, i / (float)Rate) * Mathf.Min(1, i / 30f);
        return Done(name, data);
    }

    static AudioClip Hits(string name, float len, float[] at, float[] amp, Func<float, float> f)
    {
        var data = new float[(int)(Rate * len)];
        for (int k = 0; k < at.Length; k++)
            for (int i = 0, o = (int)(at[k] * Rate); i < Rate * 0.45f && o + i < data.Length; i++) data[o + i] += f(i / (float)Rate) * amp[k] * Mathf.Min(1, i / 30f);
        return Done(name, data);
    }

    static AudioClip Loop(string name, float len, Func<float, float> f)
    {
        int n = (int)(Rate * len), x = Rate / 10;
        var raw = new float[n + x];
        for (int i = 0; i < raw.Length; i++) raw[i] = f(i / (float)Rate);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = i < x ? Mathf.Lerp(raw[n + i], raw[i], i / (float)x) : raw[i];
        return Done(name, data);
    }

    static AudioClip Done(string name, float[] data)
    {
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
        var c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }
}
