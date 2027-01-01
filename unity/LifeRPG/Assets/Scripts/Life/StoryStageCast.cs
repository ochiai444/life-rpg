// 줄거리 무대의 공통 도구: 인물 찾기 · 잠깐 데려오기 · 걷기 · 고개 숙이기, 오래 두는 꾸밈(Dress)과 장면 동안만 쓰는 소품(Temp), 비, 빛나는 재질.
// 이야기마다 다른 것은 StoryStageBaby.cs 처럼 이벤트 이름이 붙은 파일에 있다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    /// <summary>화면 쪽 (어둠 · 불빛 · 소리 줄이기). StoryView 가 채운다</summary>
    public StoryView View;
    /// <summary>주민 · 친구 id 로 지금 서 있는 몸 찾기. LifeGame 이 채운다</summary>
    public Func<string, Transform> Find;
    /// <summary>장면 안에서 시간대 빛 바꾸기 (0 아침 1 오후 2 저녁). LifeGame 이 채운다</summary>
    public Action<int> TimeOfDay;
    /// <summary>아기 방의 원점</summary>
    public Vector3 Home = new(200, 0, 0);

    /// <summary>연출 표 전부. 앞부분이 같은 글이 두 표에 있으면 앞의 표가 이긴다</summary>
    public static Dictionary<string, string>[] AllFx => allFx ??= new[] { Fx, FxBaby, FxElementary, FxMiddle, FxHigh, FxUniversity, FxEpilogue, FxBabyQuests, FxKinderQuests, FxElementaryQuests, FxMiddleQuests, FxHighQuests, FxUniversityQuests, FxLeague };
    static Dictionary<string, string>[] allFx;   // 파일이 여럿이라 만들어지는 차례를 믿지 않고 처음 쓸 때 모은다

    IEnumerator PlayMore(string fx)
    {
        if (fx.StartsWith("card:")) { Sfx.I?.Play("open", 0.5f); yield break; }
        if (fx.StartsWith("league-")) { yield return PlayLeague(fx); yield break; }
        yield return PlayBaby(fx);
    }

    /// <summary>beat: 소리가 한 번 울렸다 / 눌렀다 (onTime 이면 박자에 맞게)</summary>
    public void Rang(string sound) => BabyBeat(sound, 0.45f);
    public void Pressed(string sound, int hit, bool onTime) => BabyBeat(sound, onTime ? 1f : 0.7f, true);
    /// <summary>hold: 누르고 있는 동안 매 프레임. p 는 0~1</summary>
    public void Held(string name, float p, bool on)
    {
        if (name == "thread") threadGrow = Mathf.Max(0.001f, p);
        else HeldHigh(name, p, on);
    }

    // ---------------- 인물 ----------------
    readonly Dictionary<string, Transform> extras = new();
    readonly Dictionary<HeroRig, float> bows = new();
    readonly List<(Transform t, Vector3 pos, Quaternion rot)> borrowed = new();

    /// <summary>그 사람의 몸. 지금 장면에 없으면 null</summary>
    public Transform Who(string id) => extras.TryGetValue(id, out var x) && x ? x : Find?.Invoke(id);

    /// <summary>지금 이 자리에 없는 사람을 데려온다 (key 로 다시 찾는다. 이미 있으면 자리만 옮긴다)</summary>
    public Transform Bring(string key, string figure, Vector3 pos, Vector3 look, float scale = 1.06f)
    {
        if (!extras.TryGetValue(key, out var t) || !t)
        {
            var prefab = Resources.Load<GameObject>("Life/Figures/npc-" + figure);
            if (!prefab) return null;
            t = Instantiate(prefab, transform).transform;
            t.name = "Story " + key;
            t.localScale = Vector3.one * scale;
            extras[key] = t;
        }
        t.gameObject.SetActive(true);
        Put(t, pos, look);
        return t;
    }

    public void Dismiss(string key)
    {
        if (extras.TryGetValue(key, out var t) && t) Destroy(t.gameObject);
        extras.Remove(key);
    }

    public void DismissAll() { foreach (var k in new List<string>(extras.Keys)) Dismiss(k); }

    /// <summary>주민을 장면 동안만 옮긴다. 장면이 끝나면 있던 자리로 돌아간다</summary>
    Transform Borrow(string id)
    {
        var t = Who(id);
        if (t && !borrowed.Exists(b => b.t == t)) borrowed.Add((t, t.position, t.rotation));
        return t;
    }

    /// <summary>자리에 세우고 look 쪽을 보게</summary>
    public void Put(Transform t, Vector3 pos, Vector3 look)
    {
        if (!t) return;
        t.position = pos;
        var d = Flat(look - pos);
        if (d.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(d);
        if (t == minjun) minjunBase = pos;
    }

    static HeroRig Rig(Transform t) => t ? t.GetComponent<HeroRig>() : null;
    static void Pace(Transform t, float speed) { var r = Rig(t); if (r && r.animator) r.animator.SetFloat(HeroRig.Speed, speed); }
    static void WaveBy(Transform t) { var r = Rig(t); if (r && r.animator) r.animator.SetTrigger(HeroRig.WaveId); }

    /// <summary>고개 숙이기 (0 이면 다시 든다)</summary>
    void Bow(Transform t, float deg)
    {
        var r = Rig(t);
        if (!r) return;
        if (deg == 0) bows.Remove(r); else bows[r] = deg;
    }

    // ---- 앉기 (피규어에 앉은 동작이 없어서 다리 뼈를 직접 접는다. BookView 와 같은 방식) ----
    sealed class Seat { public Transform thighL, thighR, shinL, shinR, footL, footR; public Vector3 hips; }
    readonly Dictionary<HeroRig, Seat> seats = new();
    /// <summary>앉은 사람의 엉덩이 밑 높이 (키 1 배율일 때)</summary>
    const float SeatTop = 0.27f;

    static Transform Deep(Transform t, string name)
    {
        foreach (var x in t.GetComponentsInChildren<Transform>(true)) if (x.name == name) return x;
        return null;
    }

    void Sit(Transform t, bool on)
    {
        var r = Rig(t);
        if (!r || on == seats.ContainsKey(r)) return;
        if (!on) { r.hips.localPosition = seats[r].hips; seats.Remove(r); return; }
        Transform F(string n) => Deep(r.transform, n);
        var s = new Seat { thighL = F("Thigh.L"), thighR = F("Thigh.R"), shinL = F("Shin.L"), shinR = F("Shin.R"), footL = F("Foot.L"), footR = F("Foot.R"), hips = r.hips.localPosition };
        if (s.thighL && s.thighR && s.shinL && s.shinR) seats[r] = s;
    }

    void LateSeats()
    {
        foreach (var (r, s) in seats)
        {
            if (!r) continue;
            void Leg(Transform thigh, Transform shin, Transform foot, float outZ)
            {
                thigh.localRotation = Quaternion.Euler(-86, 0, outZ);
                shin.localRotation = Quaternion.Euler(86, 0, 0);
                if (foot) foot.localRotation = Quaternion.Euler(0, 0, -outZ);
            }
            Leg(s.thighL, s.shinL, s.footL, -5);
            Leg(s.thighR, s.shinR, s.footR, 5);
            float drop = (s.shinL.position - s.thighL.position).magnitude * 0.93f, scale = r.hips.parent ? r.hips.parent.lossyScale.y : 1;
            r.hips.localPosition = s.hips + Vector3.down * (drop / scale);
        }
    }

    void EndSeats() { foreach (var (r, s) in seats) if (r) r.hips.localPosition = s.hips; seats.Clear(); }

    /// <summary>to 까지 걷거나 뛴다</summary>
    IEnumerator Go(Transform t, Vector3 to, float speed)
    {
        if (!t) yield break;
        for (float time = 0; t && time < 8; time += Time.deltaTime)
        {
            var d = Flat(to - t.position);
            if (d.magnitude < 0.08f) break;
            Pace(t, speed);
            var p = Vector3.MoveTowards(t.position, new Vector3(to.x, t.position.y, to.z), speed * Time.deltaTime);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-12 * Time.deltaTime));
            t.position = p;
            if (t == minjun) minjunBase = p;
            yield return null;
        }
        Pace(t, 0);
    }

    // ---------------- 꾸밈 · 소품 ----------------
    Transform dress, temp;
    string dressed = "";

    /// <summary>오래 두는 꾸밈 (생일상, 무대 …). 같은 이름이면 그대로 둔다. "" 이면 치운다</summary>
    public void Dress(string name, Action<Transform> build = null)
    {
        if (dressed == name && (name == "" || dress)) return;
        if (dress) Destroy(dress.gameObject);
        dress = null;
        dressed = name;
        if (name == "" || build == null) return;
        dress = new GameObject("Dress " + name).transform;
        dress.SetParent(transform, false);
        build(dress);
    }

    /// <summary>장면이 끝나면 사라지는 소품의 부모</summary>
    Transform Temp
    {
        get
        {
            if (!temp) { temp = new GameObject("Scene Props").transform; temp.SetParent(transform, false); }
            return temp;
        }
    }

    static readonly Dictionary<int, Material> glows = new();
    static Material Glow(int hex, float power)
    {
        int key = hex * 31 + (int)(power * 10);
        if (glows.TryGetValue(key, out var m) && m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Palette.Hex(hex));
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Palette.Hex(hex) * power);
        return glows[key] = m;
    }

    static Transform Lit(Transform t, int hex, float power) { t.GetComponent<Renderer>().sharedMaterial = Glow(hex, power); return t; }

    static Transform Round(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, int color)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(color);
        return go.transform;
    }

    static Transform Group(Transform parent, string name, Vector3 pos, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        return t;
    }

    Light fill;
    /// <summary>이 장면의 등 세기 (다른 조명이 있으면 줄인다). 장면을 새로 잡을 때마다 1 로 돌아온다</summary>
    public float FillPower = 1;
    /// <summary>저녁 장면에서 얼굴이 보이게 카메라 옆에서 비추는 따뜻한 등. 0 이면 끈다</summary>
    public void Fill(float k)
    {
        if (k <= 0) { if (fill) Destroy(fill.gameObject); fill = null; return; }
        if (!cam) return;
        if (!fill)
        {
            fill = new GameObject("Fill Light").AddComponent<Light>();
            fill.transform.SetParent(Temp, false);
            fill.type = LightType.Point;
            fill.range = 9;
            fill.color = Palette.Hex(0xFFDDB4);
        }
        fill.intensity = 7 * k * FillPower;
        fill.transform.position = camPos + cam.transform.forward * 1.6f + cam.transform.right * 0.9f + Vector3.up * 0.9f;
    }

    readonly List<Renderer> hidden = new();
    void Hide(Transform t, bool on)
    {
        if (!on) { foreach (var r in hidden) if (r) r.enabled = true; hidden.Clear(); return; }
        foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
    }

    // ---------------- 비 ----------------
    readonly List<Transform> drops = new();
    /// <summary>카메라 둘레에 내리는 비 (가는 막대). 소리도 같이. 0 이면 그친다</summary>
    public void Rain(float amount, bool visible = true)
    {
        Sfx.I?.Loop("rain", amount);
        int n = visible ? Mathf.RoundToInt(150 * amount) : 0;
        while (drops.Count > n) { if (drops[^1]) Destroy(drops[^1].gameObject); drops.RemoveAt(drops.Count - 1); }
        while (drops.Count < n)
        {
            var d = Lit(Box(transform, Vector3.zero, new Vector3(0.012f, 0.42f, 0.012f), 0x9FC4FF), 0x9FC4FF, 0.5f);
            d.position = RainPoint(UnityEngine.Random.value * 6);
            drops.Add(d);
        }
    }

    Vector3 RainPoint(float y)
    {
        var c = cam ? camPos + cam.transform.forward * 6 : pc ? pc.transform.position : Vector3.zero;
        return new Vector3(c.x + UnityEngine.Random.Range(-6f, 6f), y, c.z + UnityEngine.Random.Range(-6f, 6f));
    }

    Transform track; float trackK; Vector3 trackLast;
    /// <summary>장면 카메라가 이 사람의 움직임을 k 만큼 따라간다 (뛰는 장면). null 이면 멈춘다</summary>
    void Track(Transform t, float k = 1) { track = t; trackK = k; if (t) trackLast = t.position; }

    // ---------------- 매 프레임 · 끝 ----------------
    void LateCast()
    {
        LateSeats();
        foreach (var kv in bows) if (kv.Key && kv.Key.head) kv.Key.head.localRotation *= Quaternion.Euler(kv.Value, 0, 0);
        if (track && cam)
        {
            camPos += Flat(track.position - trackLast) * trackK;
            trackLast = track.position;
            if (fill) fill.transform.position = camPos + cam.transform.forward * 1.6f + cam.transform.right * 0.9f + Vector3.up * 0.9f;
        }
        LateElementary();
        LateMiddle();
        LateHigh();
        LateUniversity();
        LateQuests();
        LateLeague();
        foreach (var d in drops)
        {
            if (!d) continue;
            d.position += Vector3.down * 11 * Time.deltaTime;
            if (d.position.y < 0) d.position = RainPoint(6 + UnityEngine.Random.value);
        }
    }

    void EndCast()
    {
        bows.Clear();
        Track(null);
        EndElementary();
        EndMiddle();
        EndHigh();
        EndSeats();
        EndUniversity();
        EndQuests();
        EndLeague();
        foreach (var (t, pos, rot) in borrowed) if (t) { Pace(t, 0); t.SetPositionAndRotation(pos, rot); }
        borrowed.Clear();
        if (temp) Destroy(temp.gameObject);
        temp = null;
        Rain(0);
        Sfx.I?.StopLoops();
    }

    /// <summary>미니게임이 자기 카메라를 쓰는 동안 장면 카메라를 치운다</summary>
    public void DropCam() { if (cam) Destroy(cam.gameObject); cam = null; }

    /// <summary>정해진 자리의 장면 카메라 (사람이 화면 가운데보다 위에 오게 look 을 조금 낮게 준다)</summary>
    void Frame(Vector3 pos, Vector3 look, float fov = 34) => Cam(pos, look, fov);
}
