// 소리를 코드로 합성한다 (외부 음원 없음): 효과음 + 낮게 깔리는 밤거리 비트.
using System.Collections.Generic;
using UnityEngine;
using Judge = LifeRpg.Core.Judge;

public class Sfx : MonoBehaviour
{
    public static Sfx I { get; private set; }
    [Range(0, 1)] public float sfxVolume = 0.7f;
    [Range(0, 1)] public float musicVolume = 0.32f;

    const int Rate = 44100;
    readonly Dictionary<string, AudioClip> clips = new();
    AudioSource sfx, music;

    void Awake()
    {
        I = this;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.volume = musicVolume;
        music.clip = MakeBeat();
        clips["open"] = Tone(new[] { 520f, 780f }, 0.09f, 0.35f, Wave.Square);
        clips["click"] = Tone(new[] { 900f }, 0.05f, 0.3f, Wave.Square);
        clips["perfect"] = Tone(new[] { 660f, 880f, 1320f, 1760f }, 0.07f, 0.45f, Wave.Square);
        clips["great"] = Tone(new[] { 660f, 990f, 1320f }, 0.07f, 0.4f, Wave.Square);
        clips["good"] = Tone(new[] { 520f, 660f }, 0.08f, 0.35f, Wave.Triangle);
        clips["miss"] = Tone(new[] { 220f, 160f }, 0.14f, 0.45f, Wave.Saw);
        clips["rest"] = Tone(new[] { 392f, 330f, 262f }, 0.16f, 0.3f, Wave.Triangle);
        clips["win"] = Tone(new[] { 523f, 659f, 784f, 1047f, 1319f }, 0.11f, 0.45f, Wave.Square);
        clips["lose"] = Tone(new[] { 392f, 349f, 311f, 262f }, 0.18f, 0.4f, Wave.Triangle);
        clips["swish"] = Noise(0.25f, 0.25f);
        clips["hit"] = Tone(new[] { 880f, 1320f }, 0.05f, 0.35f, Wave.Square);
        clips["bump"] = Tone(new[] { 180f }, 0.08f, 0.35f, Wave.Triangle);
        // 본편 자유투: 림(쇠 울림) · 백보드(둔탁) · 그물(쉭) · 공 튀김(퉁)
        clips["rim"] = Ring(new[] { 520f, 1180f, 1930f, 2870f }, new[] { 1f, 0.6f, 0.35f, 0.2f }, 0.7f, 5.5f, 0.5f);
        clips["board"] = Ring(new[] { 140f, 310f, 620f }, new[] { 1f, 0.5f, 0.25f }, 0.25f, 16f, 0.55f, 0.35f);
        clips["net"] = Noise(0.32f, 0.22f);
        // 줄거리: 블록 무너지는 소리(여러 번 부딪침) · 테이프 감기는 소리
        clips["crash"] = Clatter();
        clips["tape"] = Tape();
        clips["bounce"] = Ring(new[] { 95f, 190f, 410f }, new[] { 1f, 0.45f, 0.2f }, 0.22f, 20f, 0.7f, 0.25f);
    }

    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        music.Play();
        var g = GameLoop.I;
        if (g != null)
        {
            g.StateChanged += s => { if (s == RunState.Won) Play("win"); else if (s == RunState.Lost) Play("lose"); else if (s == RunState.Running) Play("click"); };
        }
        if (ActivityGame.I != null)
        {
            ActivityGame.I.Resolved += gr => Play(gr switch { SeasonGrade.Perfect => "perfect", SeasonGrade.Great => "great", SeasonGrade.Good => "good", _ => "miss" });
            ActivityGame.I.Judged += j => Play(j switch { Judge.Perfect => "hit", Judge.Good => "click", _ => "bump" });
        }
    }

    /// <summary>줄거리 소리는 처음 쓸 때 만든다</summary>
    bool Has(string name)
    {
        if (clips.ContainsKey(name)) return true;
        var c = StorySounds.Make(name);
        if (c) clips[name] = c;
        return c;
    }

    public void Play(string name)
    {
        if (Has(name) && clips.TryGetValue(name, out var c)) sfx.PlayOneShot(c, sfxVolume);
    }

    /// <summary>크기를 정해서 (0~1, 부딪친 세기 등)</summary>
    public void Play(string name, float volume)
    {
        if (Has(name) && clips.TryGetValue(name, out var c)) sfx.PlayOneShot(c, sfxVolume * Mathf.Clamp01(volume));
    }

    // 되풀이해서 트는 소리 (빗소리 · 숨소리 …): 크기를 정하면 천천히 그 크기로 간다. 0 이면 꺼진다
    readonly Dictionary<string, (AudioSource src, float goal)> loops = new();
    public void Loop(string name, float volume)
    {
        if (!loops.TryGetValue(name, out var l))
        {
            if (volume <= 0 || !Has(name)) return;
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clips[name];
            src.loop = true;
            src.volume = 0;
            src.Play();
            l = (src, 0);
        }
        loops[name] = (l.src, Mathf.Clamp01(volume) * sfxVolume);
    }

    public void StopLoops() { foreach (var k in new List<string>(loops.Keys)) Loop(k, 0); }

    void Update()
    {
        if (loops.Count == 0) return;
        string gone = null;
        foreach (var kv in loops)
        {
            kv.Value.src.volume = Mathf.MoveTowards(kv.Value.src.volume, kv.Value.goal, Time.deltaTime * 1.4f);
            if (kv.Value.goal <= 0 && kv.Value.src.volume <= 0) gone = kv.Key;
        }
        if (gone != null) { Destroy(loops[gone].src); loops.Remove(gone); }
    }

    /// <summary>배경 음악을 멈추거나 다시 튼다 (줄거리 장면)</summary>
    public void Music(bool on)
    {
        if (on) music.UnPause();
        else music.Pause();
    }

    /// <summary>나무 블록 여러 개가 와르르</summary>
    static AudioClip Clatter()
    {
        var data = new float[(int)(Rate * 1.1f)];
        var r = new System.Random(5);
        for (int k = 0; k < 16; k++)
        {
            int at = (int)(Rate * (0.02f + 0.75f * Mathf.Pow(k / 16f, 1.3f)));
            float f = 260 + (float)r.NextDouble() * 520, amp = 0.34f * (1 - k / 22f);
            for (int i = 0; i < Rate / 8 && at + i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[at + i] += (Mathf.Sin(2 * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * f * 2.7f * t) + ((float)r.NextDouble() * 2 - 1) * 0.6f * Mathf.Exp(-t * 90)) * Mathf.Exp(-t * 38) * amp;
            }
        }
        var c = AudioClip.Create("crash", data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>카세트 되감기: 점점 빨라지는 끽끽거림</summary>
    static AudioClip Tape()
    {
        var data = new float[(int)(Rate * 1.0f)];
        var r = new System.Random(9);
        float ph = 0, lp = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)data.Length;
            ph += (500 + 1500 * t + 260 * Mathf.Sin(2 * Mathf.PI * (14 + 20 * t) * t)) / Rate;
            lp += ((float)r.NextDouble() * 2 - 1 - lp) * 0.3f;
            data[i] = (Mathf.Sin(ph * 2 * Mathf.PI) * 0.10f + lp * 0.16f) * Mathf.Sin(t * Mathf.PI);
        }
        var c = AudioClip.Create("tape", data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>울리는 소리: 배음 여러 개가 decay 로 줄어든다. noise 는 처음 치는 소리의 거친 정도</summary>
    static AudioClip Ring(float[] freqs, float[] amps, float len, float decay, float vol, float noise = 0.15f)
    {
        int n = (int)(Rate * len);
        var data = new float[n];
        var r = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, v = 0;
            for (int k = 0; k < freqs.Length; k++) v += Mathf.Sin(2 * Mathf.PI * freqs[k] * t) * amps[k] * Mathf.Exp(-t * decay * (1 + k * 0.6f));
            v += ((float)r.NextDouble() * 2 - 1) * noise * Mathf.Exp(-t * 60f);
            data[i] = v * Mathf.Min(1, i / 40f) * vol;
        }
        var c = AudioClip.Create("ring", n, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    enum Wave { Square, Triangle, Saw, Sine }

    static float Osc(Wave w, float ph)
    {
        float f = ph - Mathf.Floor(ph);
        return w switch
        {
            Wave.Square => f < 0.5f ? 1 : -1,
            Wave.Triangle => 4 * Mathf.Abs(f - 0.5f) - 1,
            Wave.Saw => 2 * f - 1,
            _ => Mathf.Sin(ph * Mathf.PI * 2),
        };
    }

    static AudioClip Tone(float[] notes, float each, float vol, Wave w)
    {
        int n = (int)(Rate * each);
        var data = new float[n * notes.Length + Rate / 10];
        for (int k = 0; k < notes.Length; k++)
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1, i / 200f) * Mathf.Exp(-t * 9f);
                data[k * n + i] += Osc(w, notes[k] * t) * env * vol;
            }
        var c = AudioClip.Create("tone", data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    static AudioClip Noise(float len, float vol)
    {
        int n = (int)(Rate * len);
        var data = new float[n];
        var r = new System.Random(3);
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            lp += ((float)r.NextDouble() * 2 - 1 - lp) * Mathf.Lerp(0.05f, 0.6f, t);
            data[i] = lp * Mathf.Sin(t * Mathf.PI) * vol * 2;
        }
        var c = AudioClip.Create("noise", n, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>96 BPM, 8마디: 킥 · 하이햇 · 단조 펜타토닉 베이스 · 패드</summary>
    static AudioClip MakeBeat()
    {
        const float bpm = 96f;
        float beat = 60f / bpm;
        int bars = 8;
        int n = (int)(Rate * beat * 4 * bars);
        var d = new float[n];
        var r = new System.Random(7);
        float[] bass = { 55f, 55f, 65.41f, 73.42f, 49f, 49f, 58.27f, 65.41f }; // A1 C2 D2 G1 Bb1
        float[] pad = { 220f, 261.63f, 293.66f, 196f, 196f, 233.08f, 261.63f, 220f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            int b = (int)(t / beat);
            float tb = t - b * beat;
            int bar = b / 4 % bars;
            float s = 0;
            // 킥: 1, 3 박 + 4 박 뒤 8분
            if (b % 4 == 0 || b % 4 == 2) s += Mathf.Sin(2 * Mathf.PI * (50 + 90 * Mathf.Exp(-tb * 30)) * tb) * Mathf.Exp(-tb * 9) * 0.55f;
            float t8 = t % (beat / 2);
            // 하이햇: 8분마다
            s += ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-t8 * 60) * 0.06f;
            // 스네어 느낌: 2, 4 박
            if (b % 4 == 1 || b % 4 == 3) s += ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-tb * 18) * 0.12f;
            // 베이스: 8분 음표로 튕기기
            s += Osc(Wave.Triangle, bass[bar] * t) * Mathf.Exp(-t8 * 5) * 0.28f;
            // 패드: 느린 사인 화음
            s += (Mathf.Sin(2 * Mathf.PI * pad[bar] * t) + Mathf.Sin(2 * Mathf.PI * pad[bar] * 1.5f * t) * 0.6f) * 0.035f;
            d[i] = Mathf.Clamp(s, -1, 1) * 0.8f;
        }
        var c = AudioClip.Create("beat", n, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }
}
