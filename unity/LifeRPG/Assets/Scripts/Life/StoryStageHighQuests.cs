// 고등 의뢰 「쉬어 가는 벤치」 · 「후보 선수 한 명」의 무대: 농구장 옆 벤치, 집 앞의 낮잠, 놀이터 그네, 연습하는 코트.
// 이 두 의뢰에는 되감기가 없다. 후배는 고등학생 주인공 몸에 색만 바꾼다.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxHighQuests = new()
    {
        ["유나의 계획표가 새까맣다"] = "card:plan",
        ["알람이 세 번 울리고"] = "alarm",
        ["눈을 뜬다. 볼에 이불"] = "wake",
        ["휴대폰에 유나의 쪽지"] = "card:memo",
        ["유나가 벤치를 반만 닦고"] = "wipe-bench",
        ["유나가 운동화 끈을 푼다"] = "untie",
        ["유나가 빈자리에 물통을"] = "bottle-down",
        ["멀리서 박 코치의 고함이"] = "far-shout",
        ["둘이 동시에 물통을"] = "spit",
        ["유나가 계획표를 북 찢어"] = "tear+card:plan-half",
        ["유나가 끈을 다시 묶는다"] = "tie-once",

        ["코치가 손가락으로 아이들을"] = "count-kids",
        ["책상 밑에 운동화 한"] = "look-under+card:shoes",
        ["김 사장님이 공원 놀이터"] = "point-park",
        ["후배가 그네에 앉아"] = "dig",
        ["후배의 운동화 끝이"] = "shoe-near",
        ["주인공이 손목을 뒤로"] = "pull-back+card:shoes",
        ["후배가 빵 봉지에서"] = "card:half-bread",
        ["네 시. 후배가 온다"] = "junior-comes",
        ["코치가 쪼그려 앉아"] = "bite-knot",
        ["낡은 호루라기가 손에"] = "card:whistle",
    };

    /// <summary>농구장 동쪽 벤치 · 그네 · 집 앞 쉬는 자리</summary>
    public static readonly Vector3 CourtBench = new(-30.5f, 0, 14.2f), SwingSeat = new(-28.5f, 0, 22), HomeFront = new(-34, 0, -29.6f);
    const float SeatUp = 0.235f, SwingUp = 0.45f;   // 앉은 몸이 앉는 판에 맞게 올라가는 높이

    Transform junior;
    readonly List<Collider> benchOff = new();

    void EndHighQuests()
    {
        junior = null;
        if (benchOff.Count == 0) return;
        foreach (var c in benchOff) if (c) c.enabled = true;
        benchOff.Clear();
        if (pc && Flat(pc.transform.position - CourtBench).sqrMagnitude < 2) pc.Teleport(CourtBench + new Vector3(-0.6f, 0.1f, -1.3f));   // 벤치에서 일어나 앞에 선다
    }

    /// <summary>후배: 고등학생 몸에 머리와 옷 색만 다르게</summary>
    Transform Junior(Vector3 pos, Vector3 look)
    {
        if (!extras.TryGetValue("junior", out var t) || !t)
        {
            var body = pc.heroes?.FirstOrDefault(h => h && h.name == "hero-high-boy");
            if (!body) return Bring("junior", "minjun", pos, look);
            t = Instantiate(body.gameObject, transform).transform;
            t.name = "Story junior";
            t.localScale = Vector3.one * 1.0f;
            Repaint(t, ("Hero_Hair", 0x9A6A42), ("Hero_Navy", 0x2F7A5A), ("Hero_Orange", 0xF4F1E8), ("Hero_White", 0xFFD98A));
            extras["junior"] = t;
        }
        t.gameObject.SetActive(true);
        Put(t, pos, look);
        return t;
    }

    void SitOnBench(PlayerController player, bool both)
    {
        Vector3 me = CourtBench + new Vector3(-0.55f, SeatUp, -0.05f), her = CourtBench + new Vector3(0.6f, SeatUp, -0.05f);
        Put(minjun, her, her + Vector3.back);
        Sit(minjun, true);
        if (!both) return;
        // 벤치 판의 충돌체가 앉은 주인공을 밀어 올린다: 장면 동안 끄고, 대신 앉는 높이에 보이지 않는 받침을 둔다
        foreach (var c in Physics.OverlapBox(CourtBench + Vector3.up * 0.5f, new Vector3(1.1f, 0.2f, 0.2f))) if (c is BoxCollider && c.GetComponentInParent<PlayerController>() == null) { c.enabled = false; benchOff.Add(c); }
        var rest = Group(Temp, "Seat", CourtBench + new Vector3(-0.55f, SeatUp - 0.13f, -0.05f)).gameObject.AddComponent<BoxCollider>();
        rest.size = new Vector3(1.0f, 0.1f, 1.0f);
        Physics.SyncTransforms();
        player.Teleport(me);
        player.transform.rotation = Quaternion.LookRotation(Vector3.back);
        Sit(Hero, true);
    }

    public bool StandHighQuest(string story, string step, PlayerController player)
    {
        if (story == "high-q1")
        {
            switch (step)
            {
                case "nap":
                    player.Teleport(HomeFront + Vector3.up * 0.1f);
                    player.transform.rotation = Quaternion.LookRotation(Vector3.back);
                    View.Dark(1, 0);
                    Frame(HomeFront + new Vector3(0.5f, 1.4f, -3.9f), HomeFront + new Vector3(0, 0.55f, 0), 44);
                    return true;
                case "bench": case "half":
                    SitOnBench(player, true);
                    Frame(CourtBench + new Vector3(0, 1.4f, -4.7f), CourtBench + new Vector3(0, 0.42f, 0), 34);
                    return true;
                case "sweep":
                    player.Teleport(CourtBench + new Vector3(-0.85f, 0.1f, -1.1f));
                    Put(minjun, CourtBench + new Vector3(0.85f, 0, -1.1f), CourtBench + new Vector3(-0.85f, 0, -1.1f));
                    Turn(player.transform, CourtBench + new Vector3(0.85f, 0, -1.1f));
                    Frame(CourtBench + new Vector3(0, 1.5f, -5.8f), CourtBench + new Vector3(0, 0.4f, -1), 34);
                    return true;
            }
            return false;
        }
        if (story != "high-q2") return false;
        switch (step)
        {
            case "drill":
                player.Teleport(DrillHero);
                DrillCoachAt(DrillCoach, DrillHero);
                Turn(player.transform, DrillCoach);
                FrameDrill();
                return true;
            case "shoes":
                player.Teleport(new Vector3(-1.5f, 0.1f, 17.9f));
                Turn(player.transform, new Vector3(0, 0, 18.7f));
                for (int i = 0; i < 2; i++) Shoe(Temp, new Vector3(-0.28f + i * 0.2f, 0, 18.45f), 172 + i * 14);
                Frame(new Vector3(-0.7f, 1.35f, 13.6f), new Vector3(-0.7f, 0.4f, 18.2f), 34);
                return true;
            case "swing":
                junior = Junior(SwingSeat + new Vector3(0, SwingUp, 0), SwingSeat + Vector3.back);
                Sit(junior, true);
                player.Teleport(SwingSeat + new Vector3(2.05f, 0.1f, -0.75f));
                Turn(player.transform, SwingSeat);
                Round(PrimitiveType.Cylinder, Temp, SwingSeat + new Vector3(0, 0.012f, -0.62f), new Vector3(0.62f, 0.012f, 0.42f), 0x5A4028);
                Round(PrimitiveType.Sphere, Temp, SwingSeat + new Vector3(-0.42f, 0.02f, -0.75f), new Vector3(0.34f, 0.16f, 0.26f), 0x7A5A3A);
                Frame(SwingSeat + new Vector3(0.85f, 1.45f, -5.4f), SwingSeat + new Vector3(0.85f, 0.5f, 0), 34);
                return true;
            case "back":
                player.Teleport(DrillHero);
                DrillCoachAt(DrillCoach, DrillHero);
                Turn(player.transform, DrillCoach);
                junior = Junior(DrillCoach + new Vector3(5.2f, 0, -0.5f), DrillCoach);
                Frame(new Vector3(-32.6f, 1.75f, 2.2f), new Vector3(-32.6f, 0.5f, 8.6f), 38);
                return true;
        }
        return false;
    }

    /// <summary>끈이 꽁꽁 묶인 운동화 한 짝</summary>
    static Transform Shoe(Transform parent, Vector3 pos, float yaw)
    {
        var s = Group(parent, "Shoe", pos, yaw);
        Box(s, new Vector3(0, 0.03f, 0), new Vector3(0.14f, 0.05f, 0.32f), 0xF4F1E8);
        Box(s, new Vector3(0, 0.095f, -0.03f), new Vector3(0.13f, 0.09f, 0.24f), 0xE8506A);
        for (int i = 0; i < 5; i++) Round(PrimitiveType.Sphere, s, new Vector3(i % 2 * 0.03f - 0.015f, 0.15f + i * 0.018f, 0.05f), Vector3.one * 0.045f, 0xFFFFFF);
        return s;
    }

    IEnumerator PlayHighQuests(string fx)
    {
        var coach = Who("coach"); var baker = Who("baker");
        switch (fx)
        {
            case "alarm":
                Sfx.I?.Music(false);
                for (int i = 0; i < 3; i++) { Sfx.I?.Play("ting", 0.6f); View.Light("alarm", 260, 40, 200, new Color(1f, 0.55f, 0.2f), 0.5f); yield return new WaitForSeconds(0.45f); View.LightOff("alarm"); Sfx.I?.Play("stick", 0.5f); yield return new WaitForSeconds(0.4f); }
                break;
            case "wake":
                View.LightsOff();
                View.Dark(0, 1.4f);
                Sfx.I?.Music(true);
                Bow(Hero, 20);
                yield return new WaitForSeconds(1.2f);
                Bow(Hero, 0);
                break;
            case "wipe-bench": Bow(minjun, 24); yield return new WaitForSeconds(0.9f); Bow(minjun, 0); Turn(minjun, pc.transform.position + Vector3.back * 1.5f); break;
            case "untie":
                Bow(minjun, 34);
                yield return new WaitForSeconds(0.7f);
                if (minjun) trays.Add(Box(minjun, new Vector3(0.1f, 0.2f, 0.36f), new Vector3(0.15f, 0.05f, 0.16f), 0xFFFFFF));   // 발목에 남은 테이프 자국
                yield return new WaitForSeconds(0.5f);
                Bow(minjun, 0);
                break;
            case "bottle-down": Bottle(Temp, CourtBench + new Vector3(0.04f, 0.52f, -0.08f)); Sfx.I?.Play("stick", 0.7f); yield return new WaitForSeconds(0.7f); break;
            case "far-shout": Sfx.I?.Play("whistle", 0.25f); Turn(minjun, minjun.position + new Vector3(-0.8f, 0, -1)); Turn(pc.transform, pc.transform.position + new Vector3(-0.8f, 0, -1)); yield return new WaitForSeconds(0.8f); break;
            case "spit":
                Turn(minjun, minjun.position + new Vector3(-0.8f, 0, -1));
                Turn(pc.transform, pc.transform.position + new Vector3(0.8f, 0, -1));
                yield return new WaitForSeconds(0.4f);
                Sfx.I?.Play("blow", 0.6f);
                StartCoroutine(Puff(pc.transform.position + new Vector3(0.15f, 0.85f, -0.4f), CourtBench + new Vector3(-0.2f, 0.2f, -1.4f), 0xBFE4FF, 16));
                yield return Puff(minjun.position + new Vector3(-0.15f, 0.85f, -0.4f), CourtBench + new Vector3(0.2f, 0.2f, -1.4f), 0xBFE4FF, 16);
                break;
            case "tear": Sfx.I?.Play("snap", 0.5f); yield return new WaitForSeconds(0.3f); break;
            case "tie-once": Bow(minjun, 34); yield return new WaitForSeconds(1.0f); Bow(minjun, 0); break;

            case "count-kids":
                if (!coach) break;
                for (int i = 0; i < 4; i++) { coach.rotation *= Quaternion.Euler(0, i % 2 == 0 ? 16 : -16, 0); Bow(coach, i % 2 * 8); yield return new WaitForSeconds(0.28f); }
                Bow(coach, 0);
                Turn(coach, pc.transform.position);
                break;
            case "look-under": Bow(Hero, 26); yield return new WaitForSeconds(0.7f); Bow(Hero, 0); break;
            case "point-park":
                if (!baker) break;
                Turn(baker, new Vector3(-28, 0, 20));
                WaveBy(baker);
                yield return new WaitForSeconds(1.0f);
                Turn(baker, pc.transform.position);
                break;
            case "dig": Bow(junior, 24); yield return Puff(SwingSeat + new Vector3(0, 0.05f, -0.6f), SwingSeat + new Vector3(-0.4f, 0.1f, -0.8f), 0x7A5A3A, 10); break;
            case "shoe-near":
                pc.Teleport(SwingSeat + new Vector3(1.0f, 0.1f, -0.85f));
                Turn(pc.transform, SwingSeat);
                yield return new WaitForSeconds(0.8f);
                break;
            case "pull-back": yield return Back(pc.transform, SwingSeat + new Vector3(1.45f, 0.1f, -0.85f), 1.0f); Bow(junior, 0); break;
            case "junior-comes":
            {
                if (!junior) break;
                var one = Shoe(junior, new Vector3(0.3f, 0.55f, 0.25f), 0);   // 끈을 못 푼 한 짝
                trays.Add(one);
                yield return Go(junior, DrillCoach + new Vector3(1.7f, 0, -0.3f), 2.4f);
                Turn(junior, DrillCoach);
                Turn(coach, junior.position);
                break;
            }
            case "bite-knot":
                Bow(coach, 44);
                yield return new WaitForSeconds(1.1f);
                Sfx.I?.Play("snap", 0.4f);
                Bow(coach, 0);
                yield return new WaitForSeconds(0.5f);
                Turn(coach, pc.transform.position);
                break;
            default: yield return PlayUniversityQuests(fx); break;
        }
    }

    /// <summary>다음 시기의 의뢰 (아직 없다)</summary>
    IEnumerator PlayUniversityQuests(string fx) { yield break; }
}
