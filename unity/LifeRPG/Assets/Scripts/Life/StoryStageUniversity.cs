// 대학 메인 「벤치에서 묻다」의 무대: 분수 앞의 도윤, 할머니 옆 벤치, 병원 복도(아기 방 자리에 흰 벽 · 긴 벤치 · 접수창구 · 병실 문).
// 복도의 되감기만 흑백이 아니다. 조작 없이 처음부터 끝까지 한 번에 흐른다. 아기는 수건에 싸여 얼굴이 보이지 않는다.
// 복도 · 앉기 · 싸인 아기는 에필로그도 같이 쓴다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxUniversity = new()
    {
        ["도윤이 분수 물에 얼굴을"] = "hair",
        ["주인공의 손이 왼쪽 소매로"] = "sleeve",
        ["도윤이 머리를 다 고치고"] = "splash",
        ["조명이 저녁으로 바뀐다. 할머니"] = "tok-loop|할머니 무릎에 실뭉치가 있다",
        ["톡, 톡. 뜨개바늘 부딪히는"] = "tok",
        ["주인공이 걸음을 멈춘다. 밴드가"] = "band-warm",
        ["옆에 앉는다. 아무 말도"] = "sit-down",
        ["봉지에서 마지막 단팥빵을"] = "card:bread",
        ["할머니가 주머니에서 사탕을"] = "card:candy",
        ["주인공이 왼쪽 소매를 걷는다"] = "card:band+show-band",
        ["톡. 바늘이 멈춘다"] = "tok-stop",
        ["할머니가 실뭉치를 챙겨"] = "get-up",
        ["병원 복도. 흰 조명 아래"] = "pair",
        ["할머니가 뜨개바늘을 밴드에"] = "needle-touch",
        ["이번에는 흑백이 아니다"] = "then",
        ["조작 없음. 처음부터"] = "!",
        ["젖은 발자국이 복도를"] = "mom-in",
        ["아기는 빵집 수건에"] = "towel",
        ["엄마가 고개도 못 들고"] = "to-lap",
        ["그 밤의 할머니다"] = "grandma-then",
        ["아기가 운다. 할머니가"] = "lullaby",
        ["반쯤 열린 병실 문"] = "ward",
        ["할머니가 작은 밴드를 든다"] = "last-stitch",
        ["남색 밴드가 아기의 왼쪽"] = "fasten-then",
        ["아기가 할머니의 손가락"] = "grip",
        ["엄마가 돌아와 아기를"] = "mom-back",
        ["할머니가 병실로 들어간다"] = "ward-in",
        ["톡. 지금의 벤치"] = "now",
        ["할머니가 밴드 밑으로"] = "finger",
        ["저녁 벤치. 할머니가 마지막"] = "unpick",
        ["안쪽에서 주황 글자가"] = "card:letter",
        ["주인공이 글자를 엄지로"] = "card:letter+rub",
        ["바스락. 벤치 뒤에 도윤이"] = "rustle",
        ["주인공이 일어나 자리를"] = "swap",
        ["할머니가 도윤의 얼굴을"] = "nose",
        ["귤이 봉지에서 굴러떨어진다"] = "tangerines",
        ["일기장. 어제 칸이 처음으로"] = "card:diary",
        ["벤치에서 일어난다. 세 사람이"] = "part",
        ["도윤이 귤을 까먹고"] = "peel",
    };

    /// <summary>공원 할머니 옆 벤치 (앞은 -z)</summary>
    public static readonly Vector3 Bench = new(-30f, 0, -7.6f);
    static readonly Vector3 BenchLeft = Bench + new Vector3(-0.55f, 0.1f, -0.2f), BenchRight = Bench + new Vector3(0.55f, 0, -0.2f);
    /// <summary>복도 안의 자리 (Home 기준. 뒷벽이 +z)</summary>
    static readonly Vector3 HallHero = new(0.0f, 0.1f, 4.6f), HallGrandma = new(1.1f, 0, 4.6f), HallDoor = new(3.6f, 0, 5.3f), HallCounter = new(-4.1f, 0, 4.3f);

    Transform corridor, wardLeaf, bundle, bag, knit;
    readonly List<Transform> wet = new();
    float tokEvery, tokNext, rock;
    public bool InCorridor => corridor;

    // ---------------- 꾸밈 ----------------
    static void BuildBench(Transform p, Vector3 at, float width)
    {
        foreach (float z in new[] { -0.36f, -0.12f }) Box(p, at + new Vector3(0, 0.255f, z), new Vector3(width, 0.06f, 0.2f), 0x8A5A3B);
        Box(p, at + new Vector3(0, 0.62f, 0.08f), new Vector3(width, 0.2f, 0.05f), 0x8A5A3B);
        Box(p, at + new Vector3(0, 0.88f, 0.1f), new Vector3(width, 0.16f, 0.05f), 0x8A5A3B);
        foreach (int s in new[] { -1, 1 })
        {
            Box(p, at + new Vector3(s * (width / 2 - 0.12f), 0.12f, -0.24f), new Vector3(0.07f, 0.24f, 0.42f), 0x2A2F37);
            Box(p, at + new Vector3(s * (width / 2 - 0.12f), 0.5f, 0.11f), new Vector3(0.07f, 1.0f, 0.05f), 0x2A2F37);
        }
    }

    public void DressBench() => Dress("bench", p =>
    {
        BuildBench(p, Bench, 2.5f);
        var c = p.gameObject.AddComponent<BoxCollider>();
        c.center = Bench + new Vector3(0, 0.45f, -0.08f);
        c.size = new Vector3(2.5f, 0.9f, 0.5f);
    });

    public void FrameBench() => Frame(Bench + new Vector3(0.1f, 1.45f, -5.6f), Bench + new Vector3(0.1f, 0.35f, 0), 36);
    void FrameHall() => Frame(Home + new Vector3(0.55f, 1.45f, -0.9f), Home + new Vector3(0.55f, 0.38f, 4.6f), 36);

    /// <summary>할머니를 벤치에 앉힌다 (뜨개질거리는 무릎 위에)</summary>
    public Transform BenchGrandma(bool knitting = true)
    {
        var g = Borrow("grandma");
        Put(g, BenchRight, BenchRight + Vector3.back);
        Sit(g, true);
        if (knitting) Knit(g);
        return g;
    }

    void Knit(Transform who)
    {
        if (knit) Destroy(knit.gameObject);
        if (!who) return;
        knit = Group(who, "Knitting", new Vector3(0, 0.44f, 0.38f));
        Round(PrimitiveType.Sphere, knit, new Vector3(0.16f, 0.02f, 0), Vector3.one * 0.19f, 0xFF6B1A);
        Box(knit, new Vector3(-0.07f, 0.02f, 0.02f), new Vector3(0.2f, 0.03f, 0.1f), 0x1B2A5A);
        foreach (int s in new[] { -1, 1 }) Round(PrimitiveType.Cylinder, knit, new Vector3(-0.07f, 0.08f, 0.02f), new Vector3(0.018f, 0.15f, 0.018f), 0xE0B87A).localRotation = Quaternion.Euler(0, 0, s * 42);
    }

    /// <summary>복도에서 돌아온 저녁의 벤치</summary>
    public void BenchEvening(PlayerController player, bool three)
    {
        BenchGrandma(false);
        player.transform.rotation = Quaternion.LookRotation(Vector3.back);
        if (three && minjun)
        {
            // 도윤이 앉고 주인공은 그 옆에 서 있다
            player.Teleport(BenchLeft + new Vector3(-1.15f, 0, -0.35f));
            Turn(player.transform, BenchLeft + new Vector3(1, 0, -2.2f));
            Put(minjun, BenchLeft + Vector3.down * 0.1f, BenchLeft + Vector3.back);
            Sit(minjun, true);
            return;
        }
        player.Teleport(BenchLeft);
        Sit(player.hero ? player.hero.transform : null, true);
        if (minjun) minjun.gameObject.SetActive(false);
    }

    // ---------------- 병원 복도 ----------------
    /// <summary>아기 방 자리에 흰 벽과 바닥, 긴 벤치, 접수창구, 병실 문을 세운다</summary>
    public void EnterCorridor()
    {
        if (corridor) return;
        corridor = Group(transform, "Corridor", Home);
        var c = corridor;
        const int wall = 0xDCE5E8, trim = 0x8FBFB4, floor = 0xB9C6CB;
        Box(c, new Vector3(0, -0.05f, 1), new Vector3(18, 0.1f, 12), floor).gameObject.AddComponent<BoxCollider>();
        for (int i = 0; i < 9; i++) Box(c, new Vector3(-8 + i * 2, 0.003f, 1), new Vector3(0.03f, 0.004f, 12), 0x9FAEB4);
        Box(c, new Vector3(0, 0.012f, 3.1f), new Vector3(18, 0.006f, 0.12f), trim);
        Box(c, new Vector3(0, 2.4f, 5.6f), new Vector3(18, 4.8f, 0.2f), wall);
        Box(c, new Vector3(0, 0.55f, 5.48f), new Vector3(18, 0.9f, 0.04f), 0xC6D6D6);
        Box(c, new Vector3(0, 1.02f, 5.46f), new Vector3(18, 0.07f, 0.07f), trim);
        Box(c, new Vector3(0, 0.06f, 5.46f), new Vector3(18, 0.12f, 0.06f), 0x6E7C82);
        foreach (int s in new[] { -1, 1 }) Box(c, new Vector3(s * 9, 2.4f, 1), new Vector3(0.2f, 4.8f, 12), wall);
        for (int i = -1; i <= 1; i++) Lit(Box(c, new Vector3(i * 4.4f, 2.75f, 5.4f), new Vector3(2.0f, 0.1f, 0.16f), 0xF4FAFF), 0xF4FAFF, 2.2f);
        BuildBench(c, new Vector3(0.55f, 0, 4.8f), 3.2f);
        // 접수창구
        Box(c, HallCounter + new Vector3(0, 0.5f, 0.5f), new Vector3(2.2f, 1.0f, 0.7f), 0xEEF2F2);
        Box(c, HallCounter + new Vector3(0, 1.03f, 0.45f), new Vector3(2.4f, 0.07f, 0.9f), trim);
        Box(c, HallCounter + new Vector3(0.6f, 1.12f, 0.4f), new Vector3(0.34f, 0.03f, 0.26f), 0xFFFFFF);
        Box(c, HallCounter + new Vector3(-0.5f, 1.25f, 0.5f), new Vector3(0.5f, 0.34f, 0.05f), 0x2A2F37);
        Lit(Box(c, HallCounter + new Vector3(0, 2.2f, 1.1f), new Vector3(1.5f, 0.4f, 0.05f), 0x2F9E8A), 0x2F9E8A, 0.9f);
        foreach (float x in new[] { -0.4f, 0f, 0.4f }) Box(c, HallCounter + new Vector3(x, 2.2f, 1.06f), new Vector3(0.24f, 0.05f, 0.02f), 0xFFFFFF);
        // 반쯤 열린 병실 문: 안쪽은 노란 등 하나
        Box(c, HallDoor + new Vector3(0, 1.1f, 0.2f), new Vector3(1.4f, 2.2f, 0.06f), 0x7C5A34);
        Lit(Box(c, HallDoor + new Vector3(0, 1.1f, 0.16f), new Vector3(1.2f, 2.1f, 0.04f), 0xFFC98A), 0xFFC98A, 0.7f);
        foreach (int s in new[] { -1, 1 }) Box(c, HallDoor + new Vector3(s * 0.68f, 1.12f, 0.1f), new Vector3(0.12f, 2.3f, 0.16f), 0x6E7C82);
        Box(c, HallDoor + new Vector3(0, 2.28f, 0.1f), new Vector3(1.48f, 0.12f, 0.16f), 0x6E7C82);
        wardLeaf = Group(c, "Ward Door", HallDoor + new Vector3(0.62f, 0, 0.06f), 55);
        Box(wardLeaf, new Vector3(-0.6f, 1.1f, 0), new Vector3(1.2f, 2.15f, 0.07f), 0xA8C4C0);
        Box(wardLeaf, new Vector3(-0.6f, 1.6f, -0.04f), new Vector3(0.4f, 0.6f, 0.02f), 0xE8F4F4);
        Box(wardLeaf, new Vector3(-1.06f, 1.0f, -0.07f), new Vector3(0.06f, 0.22f, 0.06f), 0x6E7C82);
        foreach (float x in new[] { -4.2f, 0.4f, 4.4f })
        {
            var l = Group(c, "Lamp", new Vector3(x, 3.0f, 2.2f)).gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.range = 9; l.intensity = 9; l.color = Palette.Hex(0xEAF4FF);
        }
        Sfx.I?.Music(false);
    }

    public void LeaveCorridor()
    {
        if (corridor) Destroy(corridor.gameObject);
        corridor = wardLeaf = null;
        foreach (var f in wet) if (f) Destroy(f.gameObject);
        wet.Clear();
        Dismiss("mom_then");
        Dismiss("grandma_then");
        if (bundle) Destroy(bundle.gameObject);
        bundle = null;
        tokEvery = 0;
    }

    /// <summary>복도 벤치에 지금의 할머니와 나란히 앉는다</summary>
    public void SeatPair(PlayerController player)
    {
        var g = Borrow("grandma");
        Put(g, Home + HallGrandma, Home + HallGrandma + Vector3.back);
        Sit(g, true);
        player.Teleport(Home + HallHero);
        player.transform.rotation = Quaternion.LookRotation(Vector3.back);
        Sit(player.hero ? player.hero.transform : null, true);
        FrameHall();
    }

    /// <summary>빵집 수건(또는 담요)에 싸인 아기. 얼굴은 보이지 않는다</summary>
    Transform Swaddle(Transform parent, Vector3 pos, int cloth = 0xF4F1E8, int stripe = 0xFF8A3A)
    {
        var b = Group(parent, "Swaddled Baby", pos);
        Box(b, Vector3.zero, new Vector3(0.46f, 0.22f, 0.24f), cloth);
        Box(b, new Vector3(-0.22f, 0.05f, 0), new Vector3(0.2f, 0.24f, 0.26f), cloth);   // 머리까지 덮은 수건
        for (int i = 0; i < 3; i++) Box(b, new Vector3(-0.02f + i * 0.1f, 0, 0), new Vector3(0.03f, 0.226f, 0.246f), stripe);
        return b;
    }

    Transform Hero => pc.hero ? pc.hero.transform : null;

    /// <summary>나란히 앉은 지금의 두 사람을 잠깐 가린다 (그 밤의 복도)</summary>
    void HidePair(bool on)
    {
        Hide(pc.transform, on);
        if (on && Who("grandma") is { } g) Hide(g, true);
    }

    IEnumerator Leaf(float yaw, float seconds)
    {
        if (!wardLeaf) yield break;
        var from = wardLeaf.localRotation; var to = Quaternion.Euler(0, yaw, 0);
        for (float k = 0; k < 1 && wardLeaf; k += Time.deltaTime / seconds) { wardLeaf.localRotation = Quaternion.Slerp(from, to, k); yield return null; }
        if (wardLeaf) wardLeaf.localRotation = to;
    }

    // ---------------- 연출 ----------------
    IEnumerator PlayUniversity(string fx)
    {
        var grandma = Who("grandma");
        var mom = Who("mom_then");
        var then = Who("grandma_then");
        switch (fx)
        {
            // ---- 분수 앞 ----
            case "hair":
            {
                if (!minjun) break;
                Turn(minjun, minjun.position + new Vector3(-3, 0, 4));   // 분수 쪽
                for (int i = 0; i < 3; i++) { Bow(minjun, 26); yield return new WaitForSeconds(0.45f); Bow(minjun, 8); yield return new WaitForSeconds(0.3f); }
                Bow(minjun, 0);
                Turn(minjun, pc.transform.position);
                break;
            }
            case "sleeve":
                Bow(Hero, 24);
                View.LightAt("band", pc.transform.position + Vector3.up * 0.55f, 200, Orange, 0.6f);
                yield return new WaitForSeconds(1.1f);
                View.LightOff("band");
                Bow(Hero, 0);
                break;
            case "splash":
                if (!minjun) break;
                Sfx.I?.Play("pang", 0.6f);
                for (int i = 0; i < 22; i++)
                {
                    var d = Lit(Box(Temp, minjun.position + new Vector3(-1.4f, 0.9f, 1.2f), Vector3.one * (0.06f + i % 3 * 0.02f), 0x9FD4FF), 0x9FD4FF, 0.5f);
                    var to = minjun.position + new Vector3(Mathf.Sin(i * 2.4f) * 0.5f, 0.05f, Mathf.Cos(i * 2.4f) * 0.5f);
                    StartCoroutine(Drop(d, to, 0.45f + i * 0.02f));
                }
                yield return new WaitForSeconds(0.6f);
                Bow(minjun, 24);
                yield return new WaitForSeconds(0.7f);
                break;

            // ---- 벤치 ----
            case "tok-loop": Sfx.I?.Music(false); tokEvery = 1.7f; tokNext = Time.time + 0.6f; break;
            case "tok": Sfx.I?.Play("tok"); yield return new WaitForSeconds(0.6f); break;
            case "band-warm":
                View.LightAt("band", pc.transform.position + new Vector3(0.1f, 0.5f, -0.2f), 220, Orange, 0.8f);
                for (int i = 0; i < 2; i++) { View.Pulse("band"); yield return new WaitForSeconds(0.7f); }
                View.LightOff("band");
                break;
            case "sit-down":
                pc.Teleport(BenchLeft + new Vector3(0, 0, -0.75f));
                pc.transform.rotation = Quaternion.LookRotation(Vector3.back);
                yield return new WaitForSeconds(0.35f);
                pc.Teleport(BenchLeft);
                Sit(Hero, true);
                yield return new WaitForSeconds(1.2f);
                break;
            case "show-band":
                Bow(Hero, 20); Bow(grandma, 14);
                yield return new WaitForSeconds(0.5f);
                break;
            case "tok-stop":
                Sfx.I?.Play("stick");
                tokEvery = 0;
                yield return new WaitForSeconds(1.0f);
                Bow(Hero, 0); Bow(grandma, 0);
                break;
            case "get-up":
                if (knit) Destroy(knit.gameObject);
                Sit(grandma, false); Sit(Hero, false);
                Put(grandma, BenchRight + new Vector3(0, 0, -0.6f), BenchRight + new Vector3(-2, 0, -1.2f));
                pc.Teleport(BenchLeft + new Vector3(0, 0, -0.6f));
                Turn(pc.transform, grandma ? grandma.position : Bench);
                yield return new WaitForSeconds(0.9f);
                break;

            // ---- 복도: 그 밤 ----
            case "pair": Knit(null); break;
            case "needle-touch":
                View.LightAt("band", Home + HallHero + new Vector3(0.45f, 0.5f, -0.3f), 260, Orange, 0.85f);
                Bow(grandma, 18); Bow(Hero, 18);
                Sfx.I?.Play("tok");
                View.Pulse("band");
                yield return new WaitForSeconds(1.4f);
                Bow(grandma, 0); Bow(Hero, 0);
                break;
            case "then":
            {
                View.Dark(1, 0.7f, new Color(1f, 0.97f, 0.9f));
                yield return new WaitForSeconds(0.8f);
                View.LightOff("band");
                HidePair(true);
                then = Bring("grandma_then", "grandma", Home + HallGrandma, Home + HallGrandma + Vector3.back);
                Sit(then, true);
                Knit(then);
                Frame(Home + new Vector3(-1.9f, 1.6f, -1.6f), Home + new Vector3(-1.9f, 0.5f, 4.6f), 38);
                Rain(0.35f, false);
                View.Dark(0, 1.1f);
                yield return new WaitForSeconds(1.1f);
                break;
            }
            case "mom-in":
            {
                mom = Bring("mom_then", "mom", Home + new Vector3(-7.6f, 0, 2.9f), Home + new Vector3(0, 0, 2.9f));
                if (!mom) break;
                bundle = Swaddle(mom, new Vector3(0, 0.72f, 0.36f));
                Bow(mom, 26);
                StartCoroutine(Footprints(mom));
                yield return Go(mom, Home + new Vector3(-1.2f, 0, 3.3f), 4.6f);
                break;
            }
            case "towel":
                dolly = StartCoroutine(Dolly(Home + new Vector3(-0.7f, 1.35f, -0.4f), Home + new Vector3(-1.1f, 0.55f, 3.3f), 1.4f));
                Turn(mom, Home + new Vector3(-0.9f, 0, -2));
                yield return new WaitForSeconds(1.4f);
                break;
            case "to-lap":
                Frame(Home + new Vector3(-1.9f, 1.6f, -1.6f), Home + new Vector3(-1.9f, 0.5f, 4.6f), 38);
                yield return Go(mom, Home + HallGrandma + new Vector3(-0.5f, 0, -0.85f), 2.8f);
                Turn(mom, Home + HallGrandma);
                Bow(mom, 40);
                yield return new WaitForSeconds(0.5f);
                Lap(then);
                yield return new WaitForSeconds(0.4f);
                yield return Go(mom, Home + HallCounter + new Vector3(0.1f, 0, -0.55f), 4.6f);
                Turn(mom, Home + HallCounter + new Vector3(0.1f, 0, 1));
                Bow(mom, 20);
                break;
            case "grandma-then":
                Frame(Home + new Vector3(1.0f, 1.35f, 0.9f), Home + new Vector3(1.1f, 0.42f, 4.6f), 36);
                Bow(then, 22);
                break;
            case "lullaby":
                Sfx.I?.Play("hum-low", 0.8f);
                rock = 1;
                yield return new WaitForSeconds(2.2f);
                break;
            case "ward":
                rock = 0.4f;
                Bow(then, 0);
                Frame(Home + new Vector3(2.9f, 1.5f, -0.2f), Home + new Vector3(2.9f, 0.7f, 5.2f), 36);
                Sfx.I?.Play("cough", 0.9f);
                yield return new WaitForSeconds(1.4f);
                break;
            case "last-stitch":
                Frame(Home + new Vector3(0.95f, 1.25f, 1.9f), Home + new Vector3(1.1f, 0.48f, 4.6f), 34);
                Bow(then, 24);
                SmallBand(then, new Vector3(-0.05f, 0.72f, 0.42f));
                Sfx.I?.Play("tok");
                yield return new WaitForSeconds(1.2f);
                break;
            case "fasten-then":
                rock = 0;
                if (knit) yield return SlideLocal(knit, new Vector3(0.12f, 0.53f, 0.5f), 1.1f);
                Sfx.I?.Play("stick");
                View.LightAt("band", then ? then.TransformPoint(0.1f, 0.55f, 0.5f) : Home, 170, Orange, 0.5f);
                yield return new WaitForSeconds(1.0f);
                break;
            case "grip":
                dolly = StartCoroutine(Dolly(Home + new Vector3(1.0f, 1.15f, 2.4f), Home + new Vector3(1.15f, 0.5f, 4.6f), 2.6f));
                View.LightOff("band");
                yield return new WaitForSeconds(3.0f);
                break;
            case "mom-back":
                Frame(Home + new Vector3(0.2f, 1.6f, -1.2f), Home + new Vector3(0.2f, 0.5f, 4.6f), 38);
                Bow(mom, 30);
                yield return Go(mom, Home + HallGrandma + new Vector3(-0.5f, 0, -0.85f), 2.6f);
                Turn(mom, Home + HallGrandma);
                yield return new WaitForSeconds(0.4f);
                if (bundle && mom) { bundle.SetParent(mom, false); bundle.localPosition = new Vector3(0, 0.72f, 0.36f); bundle.localRotation = Quaternion.identity; }
                if (knit) { knit.SetParent(bundle, true); knit.localPosition = new Vector3(0.12f, 0.02f, 0.12f); }
                yield return Go(mom, Home + HallGrandma + new Vector3(-1.5f, 0, -1.3f), 1.4f);
                Turn(mom, Home + new Vector3(-0.4f, 0, -4));
                Bow(mom, 34);
                break;
            case "ward-in":
                Frame(Home + new Vector3(1.6f, 1.6f, -1.6f), Home + new Vector3(1.6f, 0.55f, 4.6f), 38);
                Sit(then, false);
                Bow(then, 0);
                if (then) then.position = Home + HallGrandma + new Vector3(0, 0, -0.55f);
                StartCoroutine(Leaf(80, 0.8f));
                yield return Go(then, Home + HallDoor + new Vector3(-0.15f, 0, -0.9f), 1.5f);
                yield return Go(then, Home + HallDoor + new Vector3(-0.1f, 0, 0.0f), 1.3f);
                Dismiss("grandma_then");
                yield return Leaf(0, 0.8f);
                Sfx.I?.Play("tok", 0.4f);
                yield return new WaitForSeconds(0.5f);
                Bow(mom, 0);
                Turn(mom, Home + HallDoor);
                yield return new WaitForSeconds(0.7f);
                Turn(mom, Home + new Vector3(-6, 0, 3));
                yield return new WaitForSeconds(0.9f);
                break;
            case "now":
                View.Dark(1, 0.6f, new Color(1f, 0.97f, 0.9f));
                yield return new WaitForSeconds(0.7f);
                Sfx.I?.Play("tok");
                Dismiss("mom_then"); Dismiss("grandma_then");
                bundle = null;
                foreach (var f in wet) if (f) Destroy(f.gameObject);
                wet.Clear();
                Rain(0);
                HidePair(false);
                if (wardLeaf) wardLeaf.localRotation = Quaternion.identity;
                FrameHall();
                Bow(grandma, 18);
                View.Dark(0, 1.1f);
                yield return new WaitForSeconds(1.2f);
                Bow(grandma, 0);
                break;
            case "finger":
                Bow(grandma, 24); Bow(Hero, 18);
                yield return new WaitForSeconds(1.3f);
                Bow(grandma, 0); Bow(Hero, 0);
                break;

            // ---- 다시 벤치 ----
            case "unpick":
                Bow(grandma, 24); Bow(Hero, 16);
                for (int i = 0; i < 3; i++) { Sfx.I?.Play("stick", 0.6f); yield return new WaitForSeconds(0.5f); }
                break;
            case "rub":
                View.LightAt("band", pc.transform.position + new Vector3(0.2f, 0.5f, -0.3f), 260, Orange, 0.6f);
                View.Pulse("band");
                yield return new WaitForSeconds(0.9f);
                View.Pulse("band");
                break;
            case "rustle":
                View.LightOff("band");
                Bow(grandma, 0); Bow(Hero, 0);
                if (!minjun) break;
                minjun.gameObject.SetActive(true);
                Put(minjun, Bench + new Vector3(-0.1f, 0, 1.9f), Bench);
                Bag(minjun);
                Sfx.I?.Play("blow", 0.35f);
                yield return Go(minjun, Bench + new Vector3(-0.1f, 0, 1.05f), 1.4f);
                Turn(minjun, Bench);
                yield return new WaitForSeconds(0.4f);
                break;
            case "swap":
                Sit(Hero, false);
                pc.Teleport(BenchLeft + new Vector3(-1.15f, 0, -0.35f));
                Turn(pc.transform, BenchLeft + new Vector3(1, 0, -2.2f));
                yield return Go(minjun, Bench + new Vector3(-1.75f, 0, 0.9f), 2.0f);
                yield return Go(minjun, Bench + new Vector3(-1.45f, 0, -0.95f), 2.0f);
                yield return Go(minjun, BenchLeft + new Vector3(0, -0.1f, -0.75f), 2.0f);
                Put(minjun, BenchLeft + Vector3.down * 0.1f, BenchLeft + Vector3.back);
                Sit(minjun, true);
                break;
            case "nose":
                if (grandma) grandma.rotation = Quaternion.LookRotation(new Vector3(-0.8f, 0, -1));
                if (minjun) minjun.rotation = Quaternion.LookRotation(new Vector3(0.8f, 0, -1));
                Bow(minjun, 14);
                yield return new WaitForSeconds(1.2f);
                Bow(minjun, 0);
                break;
            case "tangerines":
            {
                if (!minjun) break;
                for (int i = 0; i < 6; i++)
                {
                    var o = Round(PrimitiveType.Sphere, Temp, minjun.position + new Vector3(0, 0.5f, -0.45f), Vector3.one * 0.13f, 0xFF9A2E);
                    StartCoroutine(Tumble(o, Bench + new Vector3(-1.2f + i * 0.45f, 0.065f, -1.15f - i % 3 * 0.3f), 0.7f + i * 0.1f));
                }
                yield return new WaitForSeconds(1.1f);
                foreach (var who in new[] { grandma, minjun, Hero }) Bow(who, 38);
                yield return new WaitForSeconds(0.5f);
                Sfx.I?.Play("tok", 0.8f);
                shake = 0.25f;
                foreach (var who in new[] { grandma, minjun, Hero }) Bow(who, -12);
                yield return new WaitForSeconds(0.7f);
                foreach (var who in new[] { grandma, minjun, Hero }) Bow(who, 0);
                break;
            }
            case "part":
                Sit(grandma, false); Sit(minjun, false); Sit(Hero, false);
                Put(grandma, BenchRight + new Vector3(0.1f, 0, -0.75f), Bench + new Vector3(-0.6f, 0, -3));
                Put(minjun, BenchLeft + new Vector3(0, -0.1f, -0.75f), Bench + new Vector3(0.6f, 0, -3));
                WaveBy(grandma); WaveBy(minjun); pc.Wave();
                yield return new WaitForSeconds(1.4f);
                break;
            case "peel":
                if (!minjun) break;
                Round(PrimitiveType.Sphere, Temp, minjun.TransformPoint(-0.33f, 0.44f, 0.14f), Vector3.one * 0.14f, 0xFF9A2E);
                for (int i = 0; i < 2; i++) { Bow(minjun, 20); yield return new WaitForSeconds(0.4f); Bow(minjun, 0); yield return new WaitForSeconds(0.3f); }
                break;
            default: yield return PlayEpilogue(fx); break;
        }
    }

    /// <summary>싸인 아기를 할머니 무릎 위로</summary>
    void Lap(Transform who)
    {
        if (!bundle || !who) return;
        bundle.SetParent(who, false);
        bundle.localPosition = new Vector3(0, 0.55f, 0.36f);
        bundle.localRotation = Quaternion.identity;
        if (knit) { Destroy(knit.gameObject); knit = null; }
    }

    /// <summary>작은 남색 밴드 (주황 « 하나, 직접 뜬 것은 »)</summary>
    void SmallBand(Transform parent, Vector3 pos, bool forward = false)
    {
        if (knit) Destroy(knit.gameObject);
        if (!parent) return;
        knit = Group(parent, "Small Band", pos);
        Box(knit, Vector3.zero, new Vector3(0.13f, 0.07f, 0.07f), 0x1B2A5A);
        foreach (int s in new[] { -1, 1 }) foreach (float x in new[] { -0.025f, 0.02f })
            Lit(Box(knit, new Vector3(x, s * 0.012f, 0.037f), new Vector3(0.032f, 0.01f, 0.006f), 0xFF6B1A), 0xFF6B1A, 1.2f).localRotation = Quaternion.Euler(0, 0, (forward ? s : -s) * 42);
    }

    void Bag(Transform who)
    {
        if (bag) Destroy(bag.gameObject);
        bag = Group(who, "Tangerine Bag", new Vector3(0, 0.68f, 0.36f));
        Box(bag, Vector3.zero, new Vector3(0.34f, 0.3f, 0.22f), 0xD9B98A);
        for (int i = 0; i < 3; i++) Round(PrimitiveType.Sphere, bag, new Vector3(-0.09f + i * 0.09f, 0.16f, 0), Vector3.one * 0.13f, 0xFF9A2E);
    }

    IEnumerator Footprints(Transform who)
    {
        for (int i = 0; i < 14 && who && corridor; i++)
        {
            var f = Round(PrimitiveType.Cylinder, corridor, corridor.InverseTransformPoint(who.position) + new Vector3(0, 0.012f, i % 2 * 0.24f - 0.12f), new Vector3(0.26f, 0.002f, 0.13f), 0x7F98A4);
            f.GetComponent<Renderer>().sharedMaterial = Wet;
            wet.Add(f);
            Sfx.I?.Play("stick", 0.12f);
            yield return new WaitForSeconds(0.12f);
        }
    }

    IEnumerator Drop(Transform t, Vector3 to, float seconds)
    {
        var from = t.position;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds) { t.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.1f; yield return null; }
        if (t) Destroy(t.gameObject);
    }

    IEnumerator SlideLocal(Transform t, Vector3 to, float seconds)
    {
        var from = t.localPosition;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds) { t.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k)); yield return null; }
        if (t) t.localPosition = to;
    }

    void LateUniversity()
    {
        if (tokEvery > 0 && Time.time >= tokNext) { Sfx.I?.Play("tok", 0.55f); tokNext = Time.time + tokEvery; if (View) View.Pulse("band", 0.6f); }
        if (rock > 0 && bundle) bundle.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.9f) * 5 * rock);
    }

    void EndUniversity()
    {
        if (hidden.Count > 0) Hide(null, false);
        rock = 0;
        LeaveCorridor();
        EndEpilogue();
        if (knit) Destroy(knit.gameObject);
        if (bag) Destroy(bag.gameObject);
        knit = bag = null;
        if (minjun) minjun.gameObject.SetActive(true);
    }
}
