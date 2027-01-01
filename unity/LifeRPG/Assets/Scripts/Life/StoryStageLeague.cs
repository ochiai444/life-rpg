// 나이트 리그의 무대 (저녁 농구장): 상대 선수 · 응원석 · 현수막과 꼬마전구 · 우승컵과 물통 · 손뼉과 만세.
// 진행은 LifeGameLeague.cs, 대본과 숫자는 Resources/Data/league.json, 던지는 화면은 FreeThrowView.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxLeague = new()
    {
        ["두 팔을 번쩍 든다. 종이가"] = "league-up+card:league",
        ["종이 뒷면에 작은 글씨"] = "card:league-back",
        ["저녁 농구장. 조명이 하나씩"] = "league-wide",
        ["상대가 공에 대고 꾸벅"] = "league-bow",
        ["코치가 대진표에 동그라미"] = "card:bracket",
        ["준결승 저녁. 어디선가 휘파람"] = "league-wide",
        ["상대가 공을 손끝에"] = "league-tune",
        ["상대가 공을 안고 한 걸음"] = "league-face",
        ["서연이 제자리에서 폴짝폴짝"] = "league-hop",
        ["코치가 말을 멈추고 코트를"] = "league-gaze",
        ["결승 저녁. 꼬마전구가"] = "league-wide",
        ["코치가 줄 바깥에 서 있다"] = "league-coach",
        ["마지막 공이 떨어지고, 한 박자"] = "league-cheer",
        ["코치가 우승컵을 들고 온다"] = "league-cup",
        ["컵을 둘이 든다"] = "league-both",
        ["컵이 한 바퀴 돌아온다"] = "league-round",
        ["조명이 꺼진 뒤에도"] = "league-wide+league-dim",
        ["마지막 공이 림을 한 바퀴"] = "league-hush",
        ["코치가 혼자 박수를 친다"] = "league-clap",
        ["코치가 물통에 테이프를"] = "card:league-bottle",
        ["셋이 물통 하나를 돌려"] = "league-share",
    };

    static readonly Vector3 LeagueHero = new(-34.4f, 0.1f, 8.6f), LeagueRivalAt = new(-32.6f, 0, 8.6f), LeagueCoach = new(-33.5f, 0, 10.2f);
    const float FanRow = 12.4f;

    enum Arms { None, Up, Clap, Hold }
    sealed class Fan { public Transform t, upL, upR, foL, foR; public float y, jump, phase; public Arms arms; public float until; }
    readonly Dictionary<Transform, Fan> fans = new();
    readonly List<Transform> leagueCrowd = new();
    readonly List<GameObject> noMarks = new();
    Transform leagueRival, cup, cupBy;
    Light[] dimmed;
    float[] dimmedTo;

    /// <summary>상대 선수의 몸 (주인공 몸에 머리와 옷 색만 다르게)</summary>
    public HeroRig LeagueRivalRig => Rig(leagueRival);

    Transform MakeRival(string look)
    {
        string body = look switch { "prelim" => "hero-middle-boy", "semi" => "hero-high-girl", _ => "hero-university-boy" };
        var src = pc.heroes?.FirstOrDefault(h => h && h.name == body);
        if (!src) return Bring("league-rival", "minjun", LeagueRivalAt, LeagueHero);
        var t = Instantiate(src.gameObject, transform).transform;
        t.name = "Story league-rival";
        t.localScale = Vector3.one * (look == "prelim" ? 0.96f : look == "semi" ? 1f : 1.07f);
        switch (look)
        {
            case "prelim": Repaint(t, ("2A211D", 0x4A2E1E), ("232B58", 0x6A4FB0), ("1C2246", 0x563F96), ("D9443A", 0xFFD23F), ("FF5B4E", 0xFFD23F), ("8D909A", 0x3A3550), ("777A82", 0x302C44)); break;
            case "semi": Repaint(t, ("2A211D", 0xB5562E), ("232B58", 0x1F8A7D), ("F2661C", 0xF4F1E8), ("F1EFEA", 0xBFF0E4)); break;
            default: Repaint(t, ("2A211D", 0xD9D4C8), ("8D909A", 0x8E2330), ("777A82", 0x76192A), ("7E818A", 0x9A2C3C), ("3E5F94", 0x1E2026), ("34507D", 0x16181D), ("F2661C", 0xF1EFEA)); break;
        }
        t.gameObject.SetActive(true);
        extras["league-rival"] = t;
        return t;
    }

    /// <summary>저녁 농구장에 상대 · 코치 · 응원하러 온 사람을 세운다. cheer 는 LifeSession.LeagueCheer()</summary>
    public void SetLeague(LeagueRound round, List<string> cheer)
    {
        Dress("league-" + round.Id, t => LeagueDress(t, round));
        leagueRival = extras.TryGetValue("league-rival", out var r) && r ? r : MakeRival(round.RivalLook);
        leagueCrowd.Clear();
        float x = LeagueCoach.x - (cheer.Count - 1) * 0.52f - (cheer.Count > 2 ? 0.45f : 0);
        foreach (var id in cheer)
        {
            // 동네에 서 있는 주민과 친구는 그 몸을 빌리고, 집이나 다른 학교에 있는 사람은 데려온다
            var at = new Vector3(x, 0, FanRow + (leagueCrowd.Count % 2 == 0 ? 0 : 0.35f));
            var t = Borrow(id);
            if (!t || !t.gameObject.activeInHierarchy) t = Bring(id, id, at, LeagueHero, 1.02f);
            if (!t) continue;
            Put(t, at, new Vector3(Mathf.Lerp(x, LeagueCoach.x, 0.4f), 0, 4));
            leagueCrowd.Add(t);
            FanOf(t);
            x += 1.04f;
            if (leagueCrowd.Count == cheer.Count / 2 && cheer.Count > 2) x += 0.9f;   // 가운데는 코치 자리
        }
        FanOf(Borrow("coach"));
        foreach (var s in LifeSpot.All) if (s && s.marker && s.marker.gameObject.activeSelf) { s.marker.gameObject.SetActive(false); noMarks.Add(s.marker.gameObject); }   // 행동 표시가 장면을 가리지 않게
        LeagueTalkPlaces(false);
    }

    void LeagueTalkPlaces(bool after)
    {
        Put(leagueRival, LeagueRivalAt, LeagueHero);
        Put(Borrow("coach"), LeagueCoach, after ? LeagueHero : new Vector3(-33.5f, 0, 4));
    }

    /// <summary>마주 서서 이야기하는 화면</summary>
    public void FrameLeague()
    {
        LeagueTalkPlaces(true);
        Frame(new Vector3(-33.5f, 1.7f, 3.0f), new Vector3(-33.5f, 0.72f, 9.6f), 36);
    }

    void FrameLeagueWide() => Frame(new Vector3(-37.6f, 3.2f, 1.7f), new Vector3(-33.4f, 0.8f, 10f), 48);

    /// <summary>경기하는 동안: 코치는 응원석 앞으로 비켜선다</summary>
    public void LeaguePlay() => Put(Borrow("coach"), new Vector3(-37.4f, 0, 11.1f), new Vector3(-32, 0, 8));

    /// <summary>공이 떨어질 때마다 응원석이 반응한다. 상대가 넣어도 손뼉은 친다</summary>
    public void LeagueReact(bool rival, bool made)
    {
        if (made && !rival) { CrowdArms(Arms.Up, 1.5f, true); Sfx.I?.Play("applause", 0.35f); }
        else if (made) CrowdArms(Arms.Clap, 1.1f, false);
        else if (!rival) CrowdArms(Arms.Clap, 0.9f, false);   // 괜찮아, 괜찮아
    }

    Fan FanOf(Transform t)
    {
        if (!t) return null;
        if (fans.TryGetValue(t, out var f)) return f;
        f = new Fan { t = t, upL = Deep(t, "UpperArm.L"), upR = Deep(t, "UpperArm.R"), foL = Deep(t, "Forearm.L"), foR = Deep(t, "Forearm.R"), y = t.position.y, phase = fans.Count * 1.7f };
        return fans[t] = f;
    }

    void ArmsOf(Transform t, Arms arms, float seconds, bool jump = false)
    {
        var f = FanOf(t);
        if (f == null) return;
        f.arms = arms;
        f.until = Time.time + seconds;
        f.jump = jump ? seconds : 0;
    }

    void CrowdArms(Arms arms, float seconds, bool jump)
    {
        foreach (var t in leagueCrowd) ArmsOf(t, arms, seconds, jump);
        ArmsOf(Borrow("coach"), arms, seconds, jump);
    }

    static void Aim(Transform bone, Transform tip, Vector3 dir) { if (bone && tip) bone.rotation = Quaternion.FromToRotation(tip.position - bone.position, dir) * bone.rotation; }

    void LateLeague()
    {
        foreach (var f in fans.Values)
        {
            if (!f.t) continue;
            bool on = f.arms != Arms.None && Time.time < f.until;
            if (f.jump > 0)
            {
                f.jump -= Time.deltaTime;
                var p = f.t.position;
                p.y = f.y + (f.jump > 0 ? Mathf.Abs(Mathf.Sin(Time.time * 8.5f + f.phase)) * 0.13f : 0);
                f.t.position = p;
            }
            if (!on) continue;
            Vector3 fw = f.t.forward, rt = f.t.right;
            float beat = Mathf.Sin(Time.time * 15 + f.phase);
            void Arm(Transform up, Transform fo, float s)
            {
                if (!up || !fo) return;
                var hand = fo.childCount > 0 ? fo.GetChild(0) : null;
                switch (f.arms)
                {
                    case Arms.Up: Aim(up, fo, Vector3.up + rt * s * (0.45f + 0.12f * beat) + fw * 0.15f); if (hand) Aim(fo, hand, Vector3.up + rt * s * 0.1f); break;
                    case Arms.Clap: Aim(up, fo, fw * 0.75f + Vector3.down * 0.55f + rt * s * 0.2f); if (hand) Aim(fo, hand, fw * 0.7f + Vector3.up * 0.55f - rt * s * (0.42f + 0.28f * beat)); break;
                    default: Aim(up, fo, fw * 0.6f + Vector3.down * 0.7f); if (hand) Aim(fo, hand, fw + Vector3.up * 0.2f - rt * s * 0.25f); break;
                }
            }
            Arm(f.upL, f.foL, -Side(f.t, f.upL)); Arm(f.upR, f.foR, -Side(f.t, f.upR));
        }
        if (cup && cupBy) cup.SetPositionAndRotation(cupBy.position + cupBy.forward * 0.42f + Vector3.up * 0.86f * cupBy.localScale.y, cupBy.rotation);
        static float Side(Transform t, Transform arm) => arm ? -Mathf.Sign(Vector3.Dot(arm.position - t.position, t.right)) : 1;
    }

    void EndLeague()
    {
        foreach (var f in fans.Values) if (f.t) { var p = f.t.position; p.y = f.y; f.t.position = p; }
        fans.Clear();
        leagueCrowd.Clear();
        cup = cupBy = null;
        foreach (var m in noMarks) if (m) m.SetActive(true);
        noMarks.Clear();
        UnDim();
    }

    /// <summary>대회가 끝났다: 데려온 사람과 꾸밈을 치운다</summary>
    public void ClearLeague()
    {
        leagueRival = null;
        DismissAll();
        Dress("");
    }

    void UnDim()
    {
        if (dimmed == null) return;
        for (int i = 0; i < dimmed.Length; i++) if (dimmed[i]) dimmed[i].intensity = dimmedTo[i];
        dimmed = null;
    }

    Transform MakeCup(bool bottle)
    {
        if (cup) Destroy(cup.gameObject);
        cup = Group(Temp, bottle ? "Bottle" : "Cup", Vector3.zero);
        if (bottle)
        {
            Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.1f, 0), new Vector3(0.12f, 0.12f, 0.12f), 0x3D9BD6);
            Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.24f, 0), new Vector3(0.06f, 0.03f, 0.06f), 0xF4F1E8);
            Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.1f, 0), new Vector3(0.125f, 0.035f, 0.125f), 0xF4F1E8);
            return cup;
        }
        Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.03f, 0), new Vector3(0.2f, 0.03f, 0.2f), 0x3A2A20);
        Lit(Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.11f, 0), new Vector3(0.05f, 0.06f, 0.05f), 0xFFC83A), 0xFFC83A, 0.25f);
        Lit(Round(PrimitiveType.Sphere, cup, new Vector3(0, 0.24f, 0), new Vector3(0.24f, 0.2f, 0.24f), 0xFFC83A), 0xFFC83A, 0.25f);
        Lit(Round(PrimitiveType.Cylinder, cup, new Vector3(0, 0.3f, 0), new Vector3(0.27f, 0.05f, 0.27f), 0xFFC83A), 0xFFC83A, 0.25f);
        foreach (float s in new[] { -1f, 1f }) Lit(Box(cup, new Vector3(0.17f * s, 0.27f, 0), new Vector3(0.03f, 0.12f, 0.03f), 0xFFC83A), 0xFFC83A, 0.25f);
        return cup;
    }

    IEnumerator PlayLeague(string fx)
    {
        var coach = Borrow("coach");
        switch (fx)
        {
            case "league-up": ArmsOf(coach, Arms.Up, 2.2f); break;
            case "league-wide": FrameLeagueWide(); Sfx.I?.Play("ting", 0.5f); yield return new WaitForSeconds(0.5f); break;
            case "league-bow": FrameLeague(); Bow(leagueRival, 35); yield return new WaitForSeconds(0.9f); Bow(leagueRival, 0); break;
            case "league-face": FrameLeague(); if (cup) cupBy = coach; break;
            case "league-tune": FrameLeague(); Sfx.I?.Play("whistle", 0.35f); yield return new WaitForSeconds(0.5f); break;
            case "league-hop": ArmsOf(Who("seoyeon"), Arms.Up, 2.5f, true); break;
            case "league-gaze": Put(coach, LeagueCoach, new Vector3(-29, 0, 9)); break;
            case "league-coach":
                Put(coach, new Vector3(-33.5f, 0, 11.3f), new Vector3(-33.5f, 0, 4));
                MakeCup(true); cupBy = coach; ArmsOf(coach, Arms.Hold, 60);
                Frame(new Vector3(-33.1f, 1.45f, 8.9f), new Vector3(-33.5f, 0.86f, 11.3f), 44);
                break;
            case "league-cheer": CrowdArms(Arms.Up, 3.2f, true); ArmsOf(Hero, Arms.Up, 2.6f); Sfx.I?.Play("applause", 0.9f); yield return new WaitForSeconds(0.8f); break;
            case "league-cup":
                MakeCup(false); cupBy = coach; ArmsOf(coach, Arms.Hold, 30);
                Put(coach, new Vector3(-33.5f, 0, 11.4f), LeagueHero);
                yield return Go(coach, new Vector3(-33.55f, 0, 9.35f), 0.75f);
                Turn(pc.transform, coach.position);
                Turn(coach, pc.transform.position);
                break;
            case "league-both": ArmsOf(coach, Arms.Hold, 40); ArmsOf(Hero, Arms.Hold, 40); CupBetween(Hero, coach); CrowdArms2(Arms.Clap, 2.5f); Sfx.I?.Play("applause", 0.5f); break;
            case "league-round": CupBetween(Hero, leagueRival); ArmsOf(leagueRival, Arms.Hold, 20); ArmsOf(Hero, Arms.Hold, 20); break;
            case "league-dim": Dim(); yield return new WaitForSeconds(0.8f); break;
            case "league-hush": CrowdArms(Arms.None, 0, false); Bow(Hero, 24); Sfx.I?.Music(false); break;
            case "league-clap":
                ArmsOf(coach, Arms.Clap, 6); Sfx.I?.Play("hit", 0.35f);
                yield return new WaitForSeconds(0.9f);
                foreach (var t in leagueCrowd) { ArmsOf(t, Arms.Clap, 4.5f); yield return new WaitForSeconds(0.16f); }
                ArmsOf(leagueRival, Arms.Clap, 4); Bow(Hero, 0);
                Sfx.I?.Play("applause", 0.8f); Sfx.I?.Music(true);
                break;
            case "league-share":
                Put(coach, new Vector3(-33.5f, 0, 9.5f), new Vector3(-33.5f, 0, 4));
                MakeCup(true); CupBetween(Hero, leagueRival);
                ArmsOf(Hero, Arms.Hold, 20); ArmsOf(leagueRival, Arms.Hold, 20);
                break;
        }
    }

    void CrowdArms2(Arms a, float s) { foreach (var t in leagueCrowd) ArmsOf(t, a, s); }

    void CupBetween(Transform a, Transform b)
    {
        if (!cup || !a || !b) return;
        cupBy = null;
        cup.SetPositionAndRotation((a.position + b.position) * 0.5f + Vector3.up * 0.9f, Quaternion.LookRotation(Vector3.back));
    }

    /// <summary>농구장 큰 조명만 줄인다 (꼬마전구는 그대로)</summary>
    void Dim()
    {
        UnDim();
        dimmed = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.name.StartsWith("Court Floodlight")).ToArray();
        dimmedTo = dimmed.Select(l => l.intensity).ToArray();
        foreach (var l in dimmed) l.intensity *= 0.18f;
    }

    // ---------------- 꾸밈 ----------------
    static void LeagueDress(Transform root, LeagueRound round)
    {
        // 북쪽 울타리의 현수막
        Box(root, new Vector3(-36, 2.55f, 14.86f), new Vector3(6.4f, 0.95f, 0.04f), 0x1B2350);
        foreach (float y in new[] { 2.1f, 3.0f }) Lit(Box(root, new Vector3(-36, y, 14.83f), new Vector3(6.4f, 0.05f, 0.03f), 0xFF8A3A), 0xFF8A3A, 1.2f);
        var cv = new GameObject("Banner", typeof(Canvas)).GetComponent<Canvas>();
        cv.renderMode = RenderMode.WorldSpace;
        cv.transform.SetParent(root, false);
        cv.transform.localPosition = new Vector3(-36, 2.55f, 14.81f);
        cv.transform.localScale = Vector3.one * 0.01f;
        ((RectTransform)cv.transform).sizeDelta = new Vector2(620, 90);
        UiKit.Label(cv.transform, "T", $"나이트 리그  {round.Name}", 58, new Color(1f, 0.93f, 0.8f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 90), true);
        // 꼬마전구: 라운드가 올라갈수록 길어진다 (결승은 한 바퀴)
        var ring = new List<(Vector3 a, Vector3 b)> { (new(-44.9f, 3.3f, 14.8f), new(-27.1f, 3.3f, 14.8f)) };
        if (round.RivalLook != "prelim") ring.Add((new(-27.1f, 3.3f, 14.8f), new(-27.1f, 3.3f, 1.2f)));
        if (round.RivalLook == "final") { ring.Add((new(-27.1f, 3.3f, 1.2f), new(-44.9f, 3.3f, 1.2f))); ring.Add((new(-44.9f, 3.3f, 1.2f), new(-44.9f, 3.3f, 14.8f))); }
        int n = 0;
        var tones = new[] { 0xFFC46B, 0xFF9A5A, 0xFFE3A8, 0xFF7FA8 };
        foreach (var (a, b) in ring)
        {
            int k = Mathf.RoundToInt((b - a).magnitude / 0.6f);
            for (int i = 0; i < k; i++)
            {
                float u = (float)i / k, sag = 0.28f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * k * 0.6f / 3f));
                var bulb = Lit(Round(PrimitiveType.Sphere, root, Vector3.Lerp(a, b, u) + Vector3.down * sag, Vector3.one * 0.09f, 0xFFFFFF), tones[n % tones.Length], 3.2f);
                bulb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                n++;
            }
        }
        // 응원석을 비추는 따뜻한 등 하나
        var l = new GameObject("League Warm").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.localPosition = new Vector3(-33.5f, 3.4f, 9.4f);
        l.type = LightType.Point; l.range = 8; l.color = Palette.Hex(0xFFD2A0); l.intensity = 9;
    }
}
