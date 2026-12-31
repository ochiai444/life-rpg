// 고등 메인 「결승 전날」의 무대: 비 그친 농구장, 비 오는 밤의 횡단보도와 골목(되감기 · 얼굴까지 보이고 나란히 달린다), 신호등 앞의 유나, 빵집 처마, 체육대회 날.
// 미끄러지는 모습은 보여 주지 않는다 (소리만). 구급차도 화면 밖의 빨간 불빛과 소리로만 나온다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxHigh = new()
    {
        ["비가 막 그친 코트"] = "bottles",
        ["전부 떨어진다"] = "bottles-fall",
        ["물통 하나가 굴러간다"] = "bottle-roll",
        ["타닥, 탁. 코치가 무릎을"] = "knee",
        ["주머니에 넣어 둔 낡은"] = "card:whistle",
        ["코치가 일어난 자리에"] = "coach-off+card:whistle",
        ["멀리 코치가 보인다"] = "detour",
        ["조명이 밤으로 바뀐다. 호루라기"] = "card:whistle+rain-night|호루라기를 밴드에 댄다. 빗소리",
        ["까맣던 그림자에 얼굴이"] = "coach-face",
        ["코치가 달린다. 주인공이"] = "run-start+hold:run:5.5+run-stop",
        ["삑! 호루라기 소리"] = "siren",
        ["골목 끝, 기울어진"] = "mom-then",
        ["엄마 품의 아기"] = "baby-close",
        ["빨간 불빛이 떠난다"] = "siren-off",
        ["코치가 돌아서서 걷는다"] = "coach-back",
        ["타닥, 탁. 화면이 까매진다"] = "slip",
        ["신호등이 초록, 빨강"] = "signals",
        ["주인공의 신발 둘레에"] = "puddle",
        ["고른 발소리 하나가"] = "yuna-comes",
        ["유나가 봉지를 연다"] = "card:rice",
        ["둘이 말없이 떡을"] = "eat",
        ["유나가 우산을 주인공"] = "umbrella-give",
        ["코치가 무릎에 얼음주머니"] = "ice+card:whistle",
        ["코치가 호루라기를 오래"] = "coach-looks",
        ["코치가 얼음주머니를"] = "ice-down",
        ["코치가 남은 물통을"] = "drink",
        ["일기장. 어제 칸은 빗물"] = "card:diary",
        ["체육대회. 만국기가"] = "flags",
        ["코치가 무늬 없는 밴드를"] = "card:plain",
        ["출발 총소리"] = "gun",
        ["코치가 뛰어오다 박자가"] = "coach-limp",
    };

    public static readonly Vector3 DrillHero = new(-34.4f, 0.1f, 8.6f), DrillCoach = new(-32.8f, 0, 8.6f);
    /// <summary>서쪽 횡단보도의 가게 쪽 끝, 달리기가 끝나는 곳, 골목 끝, 빵집 처마 밑</summary>
    public static readonly Vector3 Crossing = new(15.8f, 0.1f, 11.6f), RunFrom = new(17.4f, 0.1f, 9.3f), RunEnd = new(35.6f, 0.1f, 9.3f), AlleyEnd = new(37.8f, 0, 27.8f), Eaves = new(29.4f, 0.1f, 21.4f);

    readonly List<Transform> bottles = new();
    Transform shade, double_, ice, umbrella, lampGreen, lampRed, me;
    float siren;
    bool green;

    public void FrameDrill() => Frame(new Vector3(-33.0f, 1.75f, 2.7f), new Vector3(-33.0f, 0.5f, 8.6f), 38);
    public void FrameRun() => Frame(RunFrom + new Vector3(0.6f, 1.6f, -5.4f), RunFrom + new Vector3(0.6f, 0.45f, 0.4f), 36);
    public void FrameCrossing() => Frame(Crossing + new Vector3(3.9f, 1.55f, -4.4f), Crossing + new Vector3(0.45f, 0.72f, 0), 42);
    public void FrameEaves() => Frame(Eaves + new Vector3(0.7f, 1.5f, -5.4f), Eaves + new Vector3(0.7f, 0.42f, 0), 34);

    /// <summary>연습 장면의 코치 (주민을 잠깐 빌려 온다)</summary>
    public Transform DrillCoachAt(Vector3 pos, Vector3 look) { var c = Borrow("coach"); Put(c, pos, look); return c; }

    /// <summary>처마 밑 장면 동안 빵집 사장님은 가게 안에 있다</summary>
    public void ClearEaves() => Put(Borrow("baker"), new Vector3(30, 0, 27), new Vector3(30, 0, 20));

    static Transform Bottle(Transform parent, Vector3 pos)
    {
        var b = Group(parent, "Bottle", pos);
        Round(PrimitiveType.Cylinder, b, Vector3.zero, new Vector3(0.12f, 0.13f, 0.12f), 0x74C0FC);
        Round(PrimitiveType.Cylinder, b, new Vector3(0, 0.15f, 0), new Vector3(0.07f, 0.03f, 0.07f), 0xF4F1E8);
        return b;
    }

    static Transform Umbrella(Transform parent, Vector3 pos, float tilt, int color)
    {
        var u = Group(parent, "Umbrella", pos);
        u.localRotation = Quaternion.Euler(0, 0, tilt);
        Round(PrimitiveType.Cylinder, u, new Vector3(0, 0.55f, 0), new Vector3(0.03f, 0.55f, 0.03f), 0x2A2F37);
        for (int i = 0; i < 4; i++) Round(PrimitiveType.Cylinder, u, new Vector3(0, 1.0f + i * 0.055f, 0), new Vector3(1.4f - i * 0.36f, 0.03f, 1.4f - i * 0.36f), color);
        return u;
    }

    /// <summary>주인공의 분신. 나란히 달리는 동안 몸을 자리에 딱 맞춰 움직인다</summary>
    void StartDouble()
    {
        if (!pc.hero) return;
        double_ = Ghost(pc.hero.transform, RunFrom + Vector3.down * 0.1f, Quaternion.LookRotation(Vector3.right), null);
        Hide(pc.transform, true);
    }

    void HeldHigh(string name, float p, bool on)
    {
        if (name != "run") { HeldEpilogue(name, p, on); return; }
        var x = Vector3.Lerp(RunFrom, RunEnd, p);
        x.y = 0;
        var coach = Who("coach_then");
        if (coach) { coach.position = x + new Vector3(0.75f + 0.25f * Mathf.Sin(Time.time * 2), 0, 1.0f); coach.rotation = Quaternion.LookRotation(Vector3.right); Pace(coach, on ? 5.5f : 0); }
        if (double_) { double_.position = x; Pace(double_, on ? 5.5f : 0); }
        else { pc.Teleport(x + Vector3.up * 0.1f); pc.transform.rotation = Quaternion.LookRotation(Vector3.right); }
    }

    IEnumerator PlayHigh(string fx)
    {
        var coach = Who("coach");
        switch (fx)
        {
            // ---------------- 연습 ----------------
            case "bottles":
                if (!coach) break;
                ClearBottles();
                Put(coach, DrillCoach + new Vector3(3.6f, 0, 0), DrillCoach);
                for (int i = 0; i < 6; i++) bottles.Add(Bottle(coach, new Vector3(-0.2f + i % 3 * 0.2f, 0.62f + i / 3 * 0.3f, 0.36f)));
                yield return Go(coach, DrillCoach, 2.2f);
                Turn(coach, pc.transform.position);
                break;
            case "bottles-fall":
                for (int i = 0; i < bottles.Count; i++)
                {
                    bottles[i].SetParent(Temp, true);
                    float a = i * 60 + 20;
                    StartCoroutine(Tumble(bottles[i], DrillCoach + Quaternion.Euler(0, a, 0) * Vector3.forward * (0.75f + i % 2 * 0.3f) + Vector3.up * 0.1f, 0.6f + i * 0.09f));
                }
                yield return new WaitForSeconds(1.3f);
                Bow(coach, 25);
                yield return new WaitForSeconds(0.4f);
                Bow(coach, 0);
                break;
            case "bottle-roll":
                if (bottles.Count == 0) for (int i = 0; i < 6; i++) bottles.Add(Bottle(Temp, DrillCoach + new Vector3(0.6f, 0.1f, -0.4f)));
                StartCoroutine(Tumble(bottles[0], DrillCoach + new Vector3(3.3f, 0.1f, -0.6f), 1.5f));
                yield return new WaitForSeconds(0.4f);
                yield return Go(coach, DrillCoach + new Vector3(1.6f, 0, -0.3f), 4.2f);
                break;
            case "knee":
                Sfx.I?.Music(false);
                Sfx.I?.Play("step");
                yield return Go(coach, coach.position + new Vector3(0.45f, 0, 0), 1.2f);
                Bow(coach, 42);
                View.LightAt("band", pc.transform.position + new Vector3(0.1f, 0.5f, -0.2f), 230, Orange, 0.8f);
                View.Pulse("band");
                yield return new WaitForSeconds(1.2f);
                break;
            case "coach-off":
                Bow(coach, 0);
                View.LightOff("band");
                yield return Go(coach, coach.position + new Vector3(3.4f, 0, -2.4f), 2.4f);
                break;
            case "detour":
                View.LightOff("band");
                Bow(coach, 0);
                Put(coach, new Vector3(12.8f, 0, -0.4f), Crossing);
                Frame(new Vector3(11.0f, 2.0f, -6.8f), new Vector3(15.6f, 0.4f, 1.2f), 38);
                yield return Go(coach, new Vector3(15.6f, 0, 1.6f), 1.9f);
                yield return new WaitForSeconds(0.8f);
                yield return Go(coach, new Vector3(18.6f, 0, 0.2f), 1.5f);
                break;

            // ---------------- 되감기: 비 오는 밤 ----------------
            case "rain-night":
            {
                Sfx.I?.Music(false);
                Sfx.I?.Play("tape");
                grayGoal = 1;
                Rain(1);
                var young = Bring("coach_then", "coach", RunFrom + new Vector3(1.3f, -0.1f, 0.9f), RunFrom + new Vector3(1.3f, 0, -6));
                if (!young) break;
                shade = Ghost(young, young.position, young.rotation);
                young.gameObject.SetActive(false);
                yield return new WaitForSeconds(0.8f);
                break;
            }
            case "coach-face":
            {
                dolly = StartCoroutine(Dolly(RunFrom + new Vector3(1.0f, 1.35f, -3.1f), RunFrom + new Vector3(0.9f, 0.62f, 0.6f), 1.6f));
                yield return new WaitForSeconds(0.9f);
                if (shade) Destroy(shade.gameObject);
                var young = Who("coach_then");
                if (young) young.gameObject.SetActive(true);
                Sfx.I?.Play("ting", 0.3f);
                yield return new WaitForSeconds(0.8f);
                break;
            }
            case "run-start":
                Frame(RunFrom + new Vector3(0.6f, 1.5f, -5.2f), RunFrom + new Vector3(0.6f, 0.5f, 0.4f), 38);
                StartDouble();
                Track(double_ ? double_ : pc.transform);
                Sfx.I?.Loop("pant", 0.5f);
                break;
            case "run-stop":
            {
                Track(null);
                Sfx.I?.Loop("pant", 0);
                StopDouble(RunEnd);
                var young = Who("coach_then");
                Pace(young, 0);
                Turn(young, young.position + new Vector3(-3, 0, -1.2f));   // 뒤따라오는 차를 돌아본다
                WaveBy(young);
                break;
            }
            case "siren":
                Sfx.I?.Play("whistle");
                yield return new WaitForSeconds(0.5f);
                Sfx.I?.Loop("siren", 0.5f);
                siren = 1;
                WaveBy(Who("coach_then"));
                yield return new WaitForSeconds(1f);
                break;
            case "mom-then":
            {
                var mom = Bring("mom_then", "mom", AlleyEnd, AlleyEnd + Vector3.back);
                if (mom && !mom.Find("Umbrella"))
                {
                    Umbrella(mom, new Vector3(0.42f, 0.8f, 0.1f), 16, 0x4A64A8);
                    var baby = Group(mom, "Baby", new Vector3(-0.03f, 0.62f, 0.3f));
                    Box(baby, Vector3.zero, new Vector3(0.44f, 0.24f, 0.24f), 0xF4F1E8);
                    Box(baby, new Vector3(-0.23f, 0.09f, 0.02f), new Vector3(0.22f, 0.2f, 0.2f), 0xE0A27A);
                    Box(baby, new Vector3(-0.23f, 0.2f, 0), new Vector3(0.2f, 0.04f, 0.18f), 0x2B211C);
                    foreach (float x in new[] { -0.27f, -0.19f }) Box(baby, new Vector3(x, 0.09f, 0.125f), new Vector3(0.025f, 0.035f, 0.01f), 0x1A1414);
                    baby.localScale = Vector3.one * 0.82f;
                    Box(baby, new Vector3(0.05f, 0.03f, 0.122f), new Vector3(0.3f, 0.02f, 0.01f), 0x9AA0AA);   // 담요 주름
                    var arm = Group(baby, "Arm", new Vector3(0.02f, 0.05f, 0.15f));   // 아무것도 차지 않은 손목
                    Box(arm, new Vector3(0, 0, 0), new Vector3(0.07f, 0.07f, 0.12f), 0xE0A27A);
                    Box(arm, new Vector3(0, 0.0f, 0.08f), new Vector3(0.085f, 0.08f, 0.07f), 0xEDB48E);
                }
                pc.Teleport(AlleyEnd + new Vector3(-1.5f, 0.1f, -2.2f));
                Turn(pc.transform, AlleyEnd);
                Put(Who("coach_then"), AlleyEnd + new Vector3(1.55f, 0, -2.6f), AlleyEnd);
                Frame(AlleyEnd + new Vector3(0, 1.8f, -5.4f), AlleyEnd + new Vector3(0, 0.75f, 0), 44);
                Fill(0.8f);
                yield return new WaitForSeconds(0.8f);
                break;
            }
            case "baby-close":
                dolly = StartCoroutine(Dolly(AlleyEnd + new Vector3(0.1f, 1.5f, -2.9f), AlleyEnd + new Vector3(0.05f, 0.82f, 0), 2.2f));
                yield return new WaitForSeconds(2.2f);
                Fill(0.4f);
                break;
            case "siren-off":
            {
                siren = 0;
                View.LightOff("siren");
                Sfx.I?.Loop("siren", 0);
                Dismiss("mom_then");
                pc.Teleport(RunEnd + new Vector3(-1.6f, 0, -0.4f));
                var young = Who("coach_then");
                Put(young, RunEnd + Vector3.down * 0.1f, RunEnd + new Vector3(-1, 0, -2.2f));
                Turn(pc.transform, young.position);
                Frame(RunEnd + new Vector3(-0.8f, 1.5f, -4.9f), RunEnd + new Vector3(-0.8f, 0.5f, 0), 34);
                Fill(1);
                Bow(young, 40);
                yield return new WaitForSeconds(1.3f);
                Bow(young, 0);
                yield return new WaitForSeconds(0.7f);
                break;
            }
            case "coach-back":
            {
                var young = Who("coach_then");
                Track(young);
                yield return Go(young, RunEnd + new Vector3(-3.6f, 0, 0.6f), 1.7f);
                yield return Go(young, RunEnd + new Vector3(-10f, 0, 1.2f), 4.6f);
                Track(null);
                // 횡단보도. 저쪽에서 뛰어온다
                pc.Teleport(Crossing + new Vector3(0.4f, 0, -2.2f));
                Turn(pc.transform, pc.transform.position + Vector3.right);
                Put(young, Crossing + new Vector3(8.5f, -0.1f, -2.2f), Crossing + new Vector3(0, 0, -2.2f));
                Frame(Crossing + new Vector3(-3.0f, 1.6f, -5.4f), Crossing + new Vector3(2.2f, 0.45f, -2.0f), 40);
                Fill(1);
                Pace(young, 5.5f);
                me = young;
                break;
            }
            case "slip":
            {
                var young = me ? me : Who("coach_then");
                me = null;
                yield return Go(young, pc.transform.position + Vector3.left * 0.5f, 6.5f);
                View.Dark(1, 0.12f);
                Sfx.I?.Play("step");
                yield return new WaitForSeconds(1.4f);
                Dismiss("coach_then");
                grayGoal = 0;
                break;
            }

            // ---------------- 신호등 앞 ----------------
            case "signals":
                View.Dark(0.5f, 0.2f);
                for (int i = 0; i < 3; i++)
                {
                    Signal(i % 2 == 0);
                    Sfx.I?.Play("step", 0.35f);
                    yield return new WaitForSeconds(1.25f);
                }
                View.Dark(0, 1.2f);
                break;
            case "puddle":
                dolly = StartCoroutine(Dolly(Crossing + new Vector3(1.9f, 0.95f, -2.7f), Crossing + new Vector3(0.1f, 0.3f, 0), 1.6f));
                Bow(pc.hero ? pc.hero.transform : null, 24);
                yield return new WaitForSeconds(1.6f);
                break;
            case "yuna-comes":
                FrameCrossing();
                minjun.gameObject.SetActive(true);
                Put(minjun, Crossing + new Vector3(5.2f, -0.1f, 1.0f), Crossing);
                umbrella = Umbrella(minjun, new Vector3(0.12f, 0.95f, 0.36f), 0, 0xFFC83D);
                yield return Go(minjun, Crossing + new Vector3(0.95f, -0.1f, 0.05f), 1.9f);
                Turn(minjun, pc.transform.position);
                Turn(pc.transform, minjun.position);
                Bow(pc.hero ? pc.hero.transform : null, 0);
                break;

            // ---------------- 처마 밑 ----------------
            case "eat":
                Rain(0.18f);
                for (int i = 0; i < 3; i++)
                {
                    Bow(minjun, 20); Bow(pc.hero ? pc.hero.transform : null, i == 0 ? 0 : 20);
                    yield return new WaitForSeconds(0.45f);
                    Bow(minjun, 0); Bow(pc.hero ? pc.hero.transform : null, 20);
                    yield return new WaitForSeconds(0.45f);
                }
                Bow(pc.hero ? pc.hero.transform : null, 0);
                break;
            case "umbrella-give":
                if (umbrella) Destroy(umbrella.gameObject);
                umbrella = Folded(pc.transform, new Vector3(0.24f, 0.42f, 0.2f));
                Turn(minjun, minjun.position + new Vector3(-3, 0, -2));
                yield return new WaitForSeconds(0.5f);
                break;

            // ---------------- 공원 ----------------
            case "ice":
                if (!coach) break;
                ice = Group(Temp, "Ice", coach.position + coach.forward * 0.24f + coach.right * 0.12f + Vector3.up * 0.33f);
                Round(PrimitiveType.Sphere, ice, Vector3.zero, new Vector3(0.22f, 0.17f, 0.18f), 0xBFE6FF);
                Round(PrimitiveType.Cylinder, ice, new Vector3(0, 0.09f, 0), new Vector3(0.08f, 0.03f, 0.08f), 0x3D7BFF);
                Bow(coach, 22);
                break;
            case "coach-looks": Bow(coach, 30); Sfx.I?.Play("tok", 0.3f); yield return new WaitForSeconds(1.2f); break;
            case "ice-down":
                if (ice) yield return Slide(ice, new Vector3(ice.position.x, 0.1f, ice.position.z) + coach.right * 0.3f, 0.6f);
                Bow(coach, 0);
                break;
            case "drink":
                if (!coach) break;
                foreach (var who in new[] { coach, pc.transform }) bottles.Add(Bottle(who, new Vector3(0.16f, 0.72f, 0.34f)));
                for (int i = 0; i < 2; i++)
                {
                    Bow(coach, -16); Bow(pc.hero ? pc.hero.transform : null, -16);
                    yield return new WaitForSeconds(0.55f);
                    Bow(coach, 0); Bow(pc.hero ? pc.hero.transform : null, 0);
                    yield return new WaitForSeconds(0.4f);
                }
                break;
            case "flags":
            {
                if (!coach || !cam) break;
                // 두 사람 뒤로 축 늘어진 만국기 두 줄
                var mid = (coach.position + pc.transform.position) / 2; mid.y = 0;
                var into = Flat(mid - camPos).normalized; var side = new Vector3(into.z, 0, -into.x);
                for (int row = 0; row < 2; row++)
                {
                    var a = mid + into * (2.0f + row) - side * 4 + Vector3.up * (2.35f + row * 0.3f); var b = a + side * 8;
                    for (int i = 0; i < 17; i++)
                    {
                        float t = i / 16f;
                        var f = Box(Temp, Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.55f), new Vector3(0.3f, 0.34f, 0.012f), Colors[(i * 5 + row) % 6]);
                        f.rotation = Quaternion.LookRotation(into) * Quaternion.Euler(0, (i * 37 % 5 - 2) * 12, 0);
                        Box(Temp, Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.55f - 0.18f), new Vector3(0.5f, 0.012f, 0.012f), 0xF4F1E8).rotation = Quaternion.LookRotation(into);
                    }
                }
                break;
            }
            case "gun":
                Sfx.I?.Play("gun");
                if (coach) for (float t = 0; t < 0.5f; t += Time.deltaTime) { var p = coach.position; p.y = Mathf.Sin(t / 0.5f * Mathf.PI) * 0.3f; coach.position = p; yield return null; }
                if (coach) { var p = coach.position; p.y = 0; coach.position = p; Bow(coach, 14); WaveBy(coach); }
                Sfx.I?.Play("applause", 0.4f);
                break;
            case "coach-limp":
            {
                if (!coach) break;
                Borrow("coach");
                var home = coach.position; var look = coach.rotation;
                coach.position = home + Quaternion.Euler(0, 90, 0) * coach.forward * 3.2f;
                yield return Go(coach, Vector3.Lerp(coach.position, home, 0.6f), 4.4f);
                Sfx.I?.Play("step");
                yield return Go(coach, home, 1.3f);
                coach.rotation = look;
                break;
            }
            default: yield return PlayUniversity(fx); break;
        }
    }

    void StopDouble(Vector3 at)
    {
        if (double_) Destroy(double_.gameObject);
        double_ = null;
        Hide(pc.transform, false);
        pc.Teleport(at);
        pc.transform.rotation = Quaternion.LookRotation(Vector3.right);
    }

    static Transform Folded(Transform parent, Vector3 pos)
    {
        var u = Group(parent, "Folded Umbrella", pos);
        Round(PrimitiveType.Cylinder, u, new Vector3(0, 0, 0), new Vector3(0.09f, 0.26f, 0.09f), 0xFFC83D);
        Round(PrimitiveType.Cylinder, u, new Vector3(0, 0.32f, 0), new Vector3(0.03f, 0.08f, 0.03f), 0x2A2F37);
        return u;
    }

    /// <summary>유나가 처마 밑에서 접어 든 우산</summary>
    public void FoldUmbrella() { if (umbrella) Destroy(umbrella.gameObject); umbrella = Folded(minjun, new Vector3(0.24f, 0.42f, 0.2f)); }

    /// <summary>횡단보도의 신호등과 발밑의 물</summary>
    public void DressCrossing()
    {
        var s = Group(Temp, "Signal", Crossing + new Vector3(-1.35f, -0.1f, 0.35f), 150);
        Round(PrimitiveType.Cylinder, s, new Vector3(0, 1.1f, 0), new Vector3(0.09f, 1.1f, 0.09f), 0x2A2F37);
        Box(s, new Vector3(0, 2.2f, 0), new Vector3(0.36f, 0.72f, 0.22f), 0x1A1D24);
        lampRed = Box(s, new Vector3(0, 2.37f, 0.115f), new Vector3(0.24f, 0.24f, 0.02f), 0x3A1414);
        lampGreen = Box(s, new Vector3(0, 2.05f, 0.115f), new Vector3(0.24f, 0.24f, 0.02f), 0x14321E);
        var wet = Round(PrimitiveType.Cylinder, Temp, Crossing + new Vector3(0, -0.055f, 0), new Vector3(1.25f, 0.004f, 1.0f), 0x31445E);
        wet.GetComponent<Renderer>().sharedMaterial = Wet;
        Signal(true);
    }

    static Material wetMat;
    static Material Wet
    {
        get
        {
            if (wetMat) return wetMat;
            wetMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            wetMat.SetColor("_BaseColor", Palette.Hex(0x1C2A3E));
            wetMat.SetFloat("_Smoothness", 0.96f);
            return wetMat;
        }
    }

    void Signal(bool go)
    {
        if (!lampGreen) return;
        lampGreen.GetComponent<Renderer>().sharedMaterial = go ? Glow(0x2BE07A, 3) : Mat(0x14321E);
        lampRed.GetComponent<Renderer>().sharedMaterial = go ? Mat(0x3A1414) : Glow(0xFF3B3B, 3);
        green = go;
    }

    IEnumerator Tumble(Transform t, Vector3 to, float seconds)
    {
        var from = t.position;
        var r0 = t.rotation;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds)
        {
            var p = Vector3.Lerp(from, to, k);
            p.y = Mathf.Max(to.y, Mathf.Lerp(from.y, to.y, k * k * 2.4f)) + Mathf.Abs(Mathf.Sin(k * 9)) * 0.08f * (1 - k);
            t.SetPositionAndRotation(p, Quaternion.Slerp(r0, Quaternion.Euler(0, to.x * 90, 90), k * 2) * Quaternion.Euler(0, k * 500, 0));
            yield return null;
        }
        if (t) t.position = to;
        Sfx.I?.Play("tok", 0.4f);
    }

    void ClearBottles() { foreach (var b in bottles) if (b) Destroy(b.gameObject); bottles.Clear(); }

    void LateHigh()
    {
        if (lampGreen && cam) View.LightAt("signal", (green ? lampGreen : lampRed).position, 250, green ? new Color(0.2f, 0.9f, 0.5f) : new Color(1f, 0.25f, 0.2f), 0.35f);
        // 화면 밖 구급차의 빨간 불빛
        if (siren > 0 && View) View.Light("siren", -980, 60, 1500, new Color(1f, 0.12f, 0.1f), 0.2f + 0.16f * Mathf.Sin(Time.time * 7));
    }

    void EndHigh()
    {
        siren = 0;
        me = null;
        ClearBottles();
        if (shade) Destroy(shade.gameObject);
        if (double_) Destroy(double_.gameObject);
        if (umbrella) Destroy(umbrella.gameObject);
        shade = double_ = umbrella = ice = lampGreen = lampRed = null;
        Dismiss("coach_then");
        Dismiss("mom_then");
    }
}
