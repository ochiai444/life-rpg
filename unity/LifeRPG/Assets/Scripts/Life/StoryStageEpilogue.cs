// 에필로그 「이번에는 내가 불을 켠다」의 무대: 기숙사 방, 비 오는 밤의 빵집 앞, 횡단보도에서 만나는 민준, 새벽의 병원 복도, 아침의 빵집 앞.
// 되감기는 없다. 보호자가 고개를 끄덕이는 장면은 여기에만 있고, 첫 밤과 견주는 말은 붙이지 않는다 (STORY.md 9장).
// 가게 안은 짓지 않는다: 모두 차양 밑, 문 앞에서 한다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxEpilogue = new()
    {
        ["스위치에 손을 올린다"] = "switch",
        ["일기장의 내일 칸. '내일은"] = "card:diary",
        ["불을 끄지 않고 우산을"] = "take-umbrella",
        ["비 오는 밤. 거리에서"] = "only-light",
        ["상자를 연다. 케이크가"] = "card:cake",
        ["쟁반이 전부 떨어진다"] = "trays",
        ["주인공의 주머니에서 뜬"] = "card:forward-band",
        ["땡. 종소리 뒤로"] = "bell",
        ["처음 보는 사람이 아기를"] = "stranger",
        ["주인공의 손이 왼쪽 손목으로"] = "to-handle+hold:door:1.4",
        ["문이 열린다. 비가"] = "door-open",
        ["은지의 손가락에 앞치마"] = "phone",
        ["팡. 미나의 우산이"] = "mina-umbrella",
        ["유나와 지호가 달려간다"] = "two-run",
        ["빨간 불빛이 골목으로"] = "ambulance",
        ["빗속. 맞은편에서 가방을"] = "minjun-runs",
        ["주인공 가방에 작은 상자가"] = "card:dino-box",
        ["민준이 새끼손가락을 내민다"] = "three-run",
        ["새벽. 빗소리가 멎었다"] = "elders-in",
        ["민준은 벽에 기대 자고"] = "cake-bite",
        ["아기를 안는다. 생각보다"] = "take-baby",
        ["주머니에서 작은 밴드를"] = "card:forward-band",
        ["채우기 전에 고개를 든다"] = "look-up",
        ["밴드를 들어 보인다"] = "hold-up",
        ["보호자가 잠깐 바라보다가"] = "nod",
        ["아기의 왼쪽 손목에 밴드를"] = "hold:fasten:1.6+fastened",
        ["보호자가 다시 서류로"] = "papers",
        ["보호자가 뛰어와 아기를"] = "give-back",
        ["고맙다고 말하려고"] = "nobody",
        ["아침. 젖은 거리에"] = "sunrise",
        ["가게 앞. 다들 밀가루"] = "breads",
        ["일기장. 어제 칸이 차 있다. 한 장"] = "card:new-day",
    };

    /// <summary>빵집 문 앞 가운데 (차양 밑)</summary>
    public static readonly Vector3 Bakery = new(29.4f, 0, 20.9f);
    static readonly Vector3 BakeDoor = Bakery + new Vector3(-3.0f, 0, 0.75f);

    Transform dorm, doorLeaf, phone, mina;
    Light doorGlow;
    readonly List<Transform> trays = new();

    // ---------------- 자리 ----------------
    /// <summary>기숙사 방 한쪽: 창문, 침대, 책상, 스위치</summary>
    public void EnterDorm(PlayerController player)
    {
        if (!dorm)
        {
            dorm = Group(transform, "Dorm", Home + new Vector3(0, 0, 40));
            var d = dorm;
            Box(d, new Vector3(0, -0.05f, 0), new Vector3(12, 0.1f, 8), 0x6A4A34).gameObject.AddComponent<BoxCollider>();
            Box(d, new Vector3(0, 2, 2.6f), new Vector3(12, 4, 0.2f), 0x4A5670);
            Box(d, new Vector3(0, 0.08f, 2.46f), new Vector3(12, 0.16f, 0.06f), 0x2A2F37);
            foreach (int s in new[] { -1, 1 }) Box(d, new Vector3(s * 6, 2, 0), new Vector3(0.2f, 4, 8), 0x434E66);
            // 창문과 빗방울
            Lit(Box(d, new Vector3(0.9f, 1.55f, 2.47f), new Vector3(1.9f, 1.2f, 0.04f), 0x1D2B4A), 0x1D2B4A, 0.5f);
            foreach (float x in new[] { -0.05f, 0.9f, 1.85f }) Box(d, new Vector3(x, 1.55f, 2.43f), new Vector3(0.07f, 1.3f, 0.06f), 0xE6E0D0);
            foreach (float y in new[] { 0.92f, 2.18f }) Box(d, new Vector3(0.9f, y, 2.43f), new Vector3(1.97f, 0.07f, 0.06f), 0xE6E0D0);
            var r = new System.Random(8);
            for (int i = 0; i < 30; i++) Lit(Box(d, new Vector3(0.05f + (float)r.NextDouble() * 1.7f, 1.0f + (float)r.NextDouble() * 1.1f, 2.44f), new Vector3(0.025f, 0.05f + (float)r.NextDouble() * 0.1f, 0.01f), 0xBFD8FF), 0xBFD8FF, 0.7f);
            // 침대와 책상
            Box(d, new Vector3(3.2f, 0.25f, 1.4f), new Vector3(2.4f, 0.5f, 1.5f), 0x8A5A3B);
            Box(d, new Vector3(3.2f, 0.56f, 1.4f), new Vector3(2.3f, 0.16f, 1.4f), 0x3D5BD0);
            Box(d, new Vector3(4.0f, 0.7f, 1.4f), new Vector3(0.6f, 0.16f, 1.0f), 0xF4F1E8);
            Box(d, new Vector3(-2.6f, 0.62f, 1.9f), new Vector3(1.6f, 0.08f, 0.8f), 0x8A5A3B);
            foreach (int s in new[] { -1, 1 }) Box(d, new Vector3(-2.6f + s * 0.72f, 0.3f, 1.9f), new Vector3(0.08f, 0.6f, 0.7f), 0x6A4430);
            for (int i = 0; i < 3; i++) Box(d, new Vector3(-3.1f, 0.7f + i * 0.08f, 1.95f), new Vector3(0.4f, 0.07f, 0.3f), Colors[i * 2]);
            Lit(Round(PrimitiveType.Sphere, d, new Vector3(-2.2f, 1.0f, 2.0f), Vector3.one * 0.26f, 0xFFD9A8), 0xFFD9A8, 2f);
            Round(PrimitiveType.Cylinder, d, new Vector3(-2.2f, 0.77f, 2.0f), new Vector3(0.05f, 0.12f, 0.05f), 0x2A2F37);
            Box(d, new Vector3(-0.75f, 1.05f, 2.47f), new Vector3(0.16f, 0.22f, 0.04f), 0xF4F1E8);   // 스위치
            Box(d, new Vector3(-0.75f, 1.08f, 2.44f), new Vector3(0.06f, 0.09f, 0.04f), 0xFF8A3A);
            var l = Group(d, "Lamp", new Vector3(-0.8f, 2.7f, -0.2f)).gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.range = 9; l.intensity = 9; l.color = Palette.Hex(0xFFDFB0);
        }
        var at = dorm.position;
        player.Teleport(at + new Vector3(-0.75f, 0.1f, 1.75f));
        player.transform.rotation = Quaternion.LookRotation(new Vector3(0.35f, 0, 1));
        Frame(at + new Vector3(1.9f, 1.55f, -3.4f), at + new Vector3(0.1f, 0.55f, 2.0f), 36);
        FillPower = 0.4f;
        Rain(0.35f, false);
    }

    /// <summary>주민은 장면 동안만 빌려 오고, 이사 갔거나 자란 친구는 데려온다</summary>
    Transform Guest(string id, Vector3 pos, Vector3 look)
    {
        var t = id is "baker" or "cafe" or "librarian" or "coach" or "grandma" ? Borrow(id) : id == "doyun" ? minjun : Grown(id, pos, look);
        if (!t) return null;
        t.gameObject.SetActive(true);
        Put(t, pos, look);
        return t;
    }

    /// <summary>대학생 나이가 된 친구: 대학생 몸에 색만 바꾼다 (예전에 입던 색을 남긴다)</summary>
    Transform Grown(string id, Vector3 pos, Vector3 look)
    {
        if (Who(id) is { } here && extras.ContainsKey(id)) return here;
        bool girl = id is "seoyeon" or "yuna";
        var prefab = Resources.Load<GameObject>("Life/Figures/hero-university-" + (girl ? "girl" : "boy"));
        if (!prefab) return Bring(id, id, pos, look);
        var t = Instantiate(prefab, transform).transform;
        t.name = "Story " + id;
        t.localScale = Vector3.one * 1.06f;
        extras[id] = t;
        switch (id)
        {
            case "minjun": Repaint(t, ("F0BE94", 0xE2A57C), ("2A211D", 0x5A3A24), ("8D909A", 0xF6C431), ("777A82", 0xD9A92A), ("7E818A", 0xE0B030), ("3E5F94", 0x232B58), ("34507D", 0x1D244A)); break;
            case "jiho": Repaint(t, ("F0BE94", 0xE2A57C), ("2A211D", 0x6A4430), ("8D909A", 0x232B58), ("777A82", 0x1C2246), ("7E818A", 0x2A3468), ("3E5F94", 0x777A82), ("34507D", 0x6A6D75), ("F2661C", 0xD9443A)); break;
            case "seoyeon": Repaint(t, ("5A3A24", 0x2A211D), ("EFE3CC", 0xF4A3BD), ("CBC0AD", 0xE08BA8), ("232B58", 0xF1EFEA), ("6A88B8", 0xB6A2DC), ("5A739C", 0x9A86C4)); break;
            case "yuna": Repaint(t, ("5A3A24", 0x1C1717), ("EFE3CC", 0xD9443A), ("CBC0AD", 0xB8352E), ("232B58", 0xF1EFEA), ("6A88B8", 0x232B58), ("5A739C", 0x1D244A)); break;
        }
        return t;
    }

    static readonly string[] Bakers = { "yuna", "jiho", "seoyeon", "baker", "cafe", "librarian", "coach" };

    void BakeProps()
    {
        ClearTrays();
        var p = Group(Temp, "Bake Table", Bakery + new Vector3(0.5f, 0, -1.15f));
        Box(p, new Vector3(0, 0.42f, 0), new Vector3(3.6f, 0.07f, 0.8f), 0x8A5A3B);
        foreach (float x in new[] { -1.65f, 1.65f }) Box(p, new Vector3(x, 0.2f, 0), new Vector3(0.09f, 0.4f, 0.7f), 0x6A4430);
        for (int i = 0; i < 4; i++)
        {
            var tray = Group(p, "Tray", new Vector3(-1.25f + i * 0.84f, 0.48f, 0));
            Box(tray, Vector3.zero, new Vector3(0.74f, 0.03f, 0.56f), 0x9AA0AA);
            for (int k = 0; k < 6; k++) Round(PrimitiveType.Sphere, tray, new Vector3(-0.22f + k % 3 * 0.22f, 0.06f, -0.12f + k / 3 * 0.24f), new Vector3(0.2f, 0.13f, 0.19f), 0xD9954E);
            trays.Add(tray);
        }
        // 가게 문: 안쪽은 노란 불빛
        Lit(Box(Temp, BakeDoor + new Vector3(0, 1.05f, 0.1f), new Vector3(1.1f, 2.05f, 0.04f), 0xFFD9A0), 0xFFD9A0, 1.4f);
        foreach (int s in new[] { -1, 1 }) Box(Temp, BakeDoor + new Vector3(s * 0.6f, 1.08f, 0.06f), new Vector3(0.1f, 2.16f, 0.16f), 0x5A3928);
        Box(Temp, BakeDoor + new Vector3(0, 2.18f, 0.06f), new Vector3(1.3f, 0.1f, 0.16f), 0x5A3928);
        doorLeaf = Group(Temp, "Bakery Door", BakeDoor + new Vector3(-0.54f, 0, 0));
        Box(doorLeaf, new Vector3(0.54f, 1.05f, 0), new Vector3(1.06f, 2.05f, 0.06f), 0x8A4A30);
        Lit(Box(doorLeaf, new Vector3(0.54f, 1.35f, 0), new Vector3(0.7f, 0.9f, 0.07f), 0xFFC98A), 0xFFC98A, 0.8f);
        Round(PrimitiveType.Sphere, doorLeaf, new Vector3(0.96f, 0.95f, -0.06f), Vector3.one * 0.09f, 0xFFD23F);
        doorGlow = Group(Temp, "Window Glow", Bakery + new Vector3(0, 1.9f, -1.6f)).gameObject.AddComponent<Light>();
        doorGlow.type = LightType.Point; doorGlow.range = 9; doorGlow.intensity = 6; doorGlow.color = Palette.Hex(0xFFC98A);
    }

    void FrameBake() => Frame(Bakery + new Vector3(-0.1f, 1.9f, -8.0f), Bakery + new Vector3(-0.1f, 0.35f, 0), 34);

    /// <summary>개업 전날 밤, 차양 밑에 모여 굽는 사람들</summary>
    public void BakeNight(PlayerController player, bool door)
    {
        BakeProps();
        if (door) ClearTrays();   // 앞 장면에서 전부 떨어졌다
        for (int i = 0; i < Bakers.Length; i++) Guest(Bakers[i], Bakery + new Vector3(-1.75f + i * 0.92f, 0, 0.1f - i % 2 * 0.12f), Bakery + new Vector3(-0.4f + i * 0.1f, 0, -5));
        player.Teleport(door ? BakeDoor + new Vector3(0.95f, 0.1f, -0.95f) : Bakery + new Vector3(-2.35f, 0.1f, -1.55f));
        player.transform.rotation = Quaternion.LookRotation(door ? new Vector3(-1, 0, 0.35f) : new Vector3(1, 0, 0.35f));
        FillPower = 0.9f;
        FrameBake();
    }

    public void RainyCrossing(PlayerController player)
    {
        Guest("baker", Crossing + new Vector3(-1.3f, -0.1f, 0.5f), Crossing);
        Guest("seoyeon", Crossing + new Vector3(1.05f, -0.1f, 0.25f), Crossing);
        player.Teleport(Crossing);
        Turn(player.transform, Crossing + new Vector3(-1.3f, 0, -0.4f));
        FillPower = 1.2f;
        Frame(Crossing + new Vector3(1.0f, 1.55f, -5.4f), Crossing + new Vector3(1.0f, 0.4f, 0), 40);
    }

    Transform Guardian(Vector3 pos, Vector3 look)
    {
        bool fresh = !Who("guardian");
        var g = Bring("guardian", "mom", pos, look);
        // 엄마와 헷갈리지 않게 머리 · 웃옷 · 바지 색을 모두 바꾼다
        if (fresh && g) Repaint(g, ("7A3E22", 0x1C1A1E), ("F28A7A", 0x3F8F8A), ("CD7567", 0x35807A), ("3E5F94", 0x55555E), ("34507D", 0x4A4A52), ("6A4430", 0x2A2F37));
        return g;
    }

    static void Repaint(Transform t, params (string from, int to)[] map)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) foreach (var (from, to) in map) if (ms[i] && ms[i].name.Contains(from)) { ms[i] = Mat(to); break; }
            r.sharedMaterials = ms;
        }
    }

    Transform Blanket(Transform parent, Vector3 pos) => Swaddle(parent, pos, 0xBFD8F0, 0xFFFFFF);

    /// <summary>새벽의 복도. band 면 보호자는 접수창구에 있고 아기는 주인공의 무릎에</summary>
    public void DawnCorridor(PlayerController player, bool band)
    {
        foreach (var id in new[] { "minjun", "seoyeon" }) Dismiss(id);   // 빗속을 뛰던 걸음을 멈춘다
        player.Teleport(Home + HallHero);
        player.transform.rotation = Quaternion.LookRotation(Vector3.back);
        Sit(Hero, true);
        var sleepy = Guest("minjun", Home + new Vector3(-2.35f, 0, 5.05f), Home + new Vector3(-2.2f, 0, 0));
        Bow(sleepy, 34);
        Guest("seoyeon", Home + new Vector3(-1.55f, 0, 4.5f), Home + new Vector3(-1.0f, 0, 0));
        FillPower = 0.5f;
        FrameHall();
        if (!band)
        {
            if (minjun) minjun.gameObject.SetActive(false);
            Put(Borrow("grandma"), Home + new Vector3(8, 0, 3), Home);
            Guardian(Home + new Vector3(-0.75f, 0, 3.35f), Home + HallHero);
            if (!bundle) bundle = Blanket(Who("guardian"), new Vector3(0, 0.72f, 0.36f));
            return;
        }
        SeatElders();
        Guardian(Home + HallCounter + new Vector3(0.1f, 0, -0.55f), Home + HallCounter + new Vector3(0.1f, 0, 1));
        if (!bundle && Hero) bundle = Blanket(Hero, new Vector3(0, 0.55f, 0.36f));
    }

    void SeatElders()
    {
        var g = Guest("grandma", Home + HallGrandma, Home + HallGrandma + Vector3.back);
        Sit(g, true);
        Guest("doyun", Home + new Vector3(2.45f, 0, 4.5f), Home + new Vector3(1.6f, 0, 0));
    }

    /// <summary>아침, 다시 빵집 앞</summary>
    public void BakeMorning(PlayerController player)
    {
        Hide(null, false);
        Sit(Hero, false); Sit(Who("grandma"), false);
        foreach (var id in new[] { "minjun", "seoyeon" }) Dismiss(id);
        Dismiss("guardian");
        BakeProps();
        doorLeaf.localRotation = Quaternion.Euler(0, 100, 0);
        for (int i = 0; i < Bakers.Length; i++) Guest(Bakers[i], Bakery + new Vector3(-1.75f + i * 0.92f, 0, 0.1f - i % 2 * 0.12f), Bakery + new Vector3(-0.4f + i * 0.1f, 0, -5));
        Guest("minjun", Bakery + new Vector3(-2.9f, 0, -0.9f), Bakery + new Vector3(0, 0, -3));
        Guest("doyun", Bakery + new Vector3(3.45f, 0, -1.25f), Bakery + new Vector3(0, 0, -2.6f));
        Guest("grandma", Bakery + new Vector3(2.75f, 0, -1.75f), Bakery + new Vector3(-1.8f, 0, -2.4f));
        player.Teleport(Bakery + new Vector3(-1.9f, 0.1f, -1.8f));
        Turn(player.transform, Bakery + new Vector3(2.75f, 0, -1.9f));
        FillPower = 0.8f;
        Frame(Bakery + new Vector3(0.25f, 1.9f, -8.4f), Bakery + new Vector3(0.25f, 0.35f, 0), 36);
        Sfx.I?.Music(true);
    }

    // ---------------- 연출 ----------------
    IEnumerator PlayEpilogue(string fx)
    {
        var guardian = Who("guardian");
        switch (fx)
        {
            case "switch":
                pc.Wave();
                yield return new WaitForSeconds(0.6f);
                Turn(pc.transform, pc.transform.position + new Vector3(1.6f, 0, 0.7f));   // 창문 쪽
                yield return new WaitForSeconds(0.7f);
                break;
            case "take-umbrella":
                if (umbrella) Destroy(umbrella.gameObject);
                umbrella = Folded(pc.transform, new Vector3(0.3f, 0.42f, 0.2f));
                Turn(pc.transform, pc.transform.position + new Vector3(-0.6f, 0, -1));
                Sfx.I?.Play("click", 0.6f);
                yield return new WaitForSeconds(0.6f);
                break;

            // ---- 빵집 ----
            case "only-light":
                Frame(Bakery + new Vector3(-3.2f, 2.6f, -13f), Bakery + new Vector3(-0.2f, 1.0f, 0), 34);
                dolly = StartCoroutine(Dolly(Bakery + new Vector3(-0.1f, 1.9f, -8.0f), Bakery + new Vector3(-0.1f, 0.35f, 0), 3.2f));
                yield return new WaitForSeconds(3.2f);
                break;
            case "trays":
                WaveBy(Who("coach"));
                yield return new WaitForSeconds(0.25f);
                for (int i = 0; i < trays.Count; i++) if (trays[i]) { trays[i].SetParent(Temp, true); StartCoroutine(TrayFall(trays[i], Bakery + new Vector3(-1.0f + i * 0.95f, 0.04f, -2.15f - i % 2 * 0.3f), 0.45f + i * 0.1f, i)); }
                Sfx.I?.Play("crash");
                shake = 0.3f;
                yield return new WaitForSeconds(1.0f);
                break;
            case "bell":
                Sfx.I?.Play("ting");
                Sfx.I?.Music(false);
                yield return new WaitForSeconds(0.6f);
                Sfx.I?.Play("step", 0.5f);
                foreach (var b in Bakers) Turn(Who(b), Bakery + new Vector3(-9, 0, -4));
                Turn(pc.transform, Bakery + new Vector3(-9, 0, -3));
                yield return new WaitForSeconds(0.8f);
                break;
            case "stranger":
                Frame(Bakery + new Vector3(-4.9f, 1.7f, -8.0f), Bakery + new Vector3(-4.7f, 0.4f, 0), 38);
                guardian = Guardian(Bakery + new Vector3(-12, 0, -2.3f), Bakery);
                if (bundle) Destroy(bundle.gameObject);
                bundle = Blanket(guardian, new Vector3(0, 0.72f, 0.36f));
                Bow(guardian, 18);
                Sfx.I?.Loop("pant", 0.35f);
                yield return Go(guardian, BakeDoor + new Vector3(-2.3f, 0, -1.6f), 4.8f);
                Sfx.I?.Loop("pant", 0);
                Turn(guardian, BakeDoor);
                break;
            case "to-handle":
                View.LightAt("band", pc.transform.position + new Vector3(-0.2f, 0.5f, -0.2f), 200, Orange, 0.7f);
                View.Pulse("band");
                Bow(Hero, 20);
                yield return new WaitForSeconds(1.0f);
                View.LightOff("band");
                Bow(Hero, 0);
                Turn(pc.transform, BakeDoor + new Vector3(0.2f, 0, 0.1f));
                break;
            case "door-open":
                Sfx.I?.Play("ting", 0.7f);
                Rain(0.9f);
                if (doorGlow) { doorGlow.transform.position = BakeDoor + new Vector3(0, 1.6f, -1.3f); doorGlow.intensity = 4.5f; }
                Turn(pc.transform, guardian ? guardian.position : Bakery);
                yield return Go(guardian, BakeDoor + new Vector3(-0.75f, 0, -1.25f), 2.4f);
                Turn(guardian, pc.transform.position);
                break;
            case "phone":
            {
                var lib = Who("librarian");
                if (!lib) break;
                Put(lib, BakeDoor + new Vector3(1.55f, 0, -2.5f), BakeDoor + new Vector3(0.7f, 0, -7));
                phone = Group(lib, "Phone", new Vector3(0.36f, 1.18f, 0.1f));
                Box(phone, Vector3.zero, new Vector3(0.07f, 0.26f, 0.09f), 0x2A2F37);
                Frame(BakeDoor + new Vector3(1.0f, 1.5f, -7.0f), BakeDoor + new Vector3(1.2f, 0.45f, -2.5f), 38);
                yield return new WaitForSeconds(0.6f);
                break;
            }
            case "mina-umbrella":
                Frame(Bakery + new Vector3(-3.9f, 1.7f, -7.4f), Bakery + new Vector3(-3.4f, 0.45f, 0), 36);
                mina = Who("cafe");
                if (!mina) break;
                Put(mina, BakeDoor + new Vector3(-1.75f, 0, -1.35f), guardian ? guardian.position : BakeDoor);
                if (umbrella) Destroy(umbrella.gameObject);
                umbrella = Umbrella(mina, new Vector3(0.1f, 0.95f, 0.34f), 0, 0x1FA889);
                umbrella.localRotation = Quaternion.Euler(16, 0, 0);   // 아기 쪽으로 기운다
                Sfx.I?.Play("pang");
                yield return new WaitForSeconds(0.9f);
                break;
            case "two-run":
            {
                var a = Who("yuna"); var b = Who("jiho");
                Put(a, Crossing + new Vector3(8.0f, -0.1f, -1.2f), Crossing);
                Put(b, Crossing + new Vector3(9.0f, -0.1f, -2.2f), Crossing);
                Frame(Crossing + new Vector3(0.6f, 1.6f, -7.2f), Crossing + new Vector3(0.6f, 0.35f, -1.4f), 42);
                Fill(1);
                Coroutine other = StartCoroutine(Go(b, Crossing + new Vector3(2.7f, 0, -2.2f), 5.2f));
                yield return Go(a, Crossing + new Vector3(1.7f, 0, -1.2f), 5.2f);
                yield return other;
                StartCoroutine(Go(b, Crossing + new Vector3(-0.6f, 0, -2.2f), 1.5f));
                yield return Go(a, Crossing + new Vector3(-1.4f, 0, -1.2f), 1.5f);
                break;
            }
            case "ambulance":
                Frame(Bakery + new Vector3(-3.9f, 1.7f, -7.4f), Bakery + new Vector3(-3.4f, 0.45f, 0), 36);
                Fill(1);
                siren = 1;
                Sfx.I?.Loop("siren", 0.4f);
                Turn(guardian, Bakery + new Vector3(-12, 0, -3));
                yield return new WaitForSeconds(1.2f);
                StartCoroutine(Go(mina, Bakery + new Vector3(-7.4f, 0, -3.1f), 2.6f));
                yield return Go(guardian, Bakery + new Vector3(-11, 0, -2.4f), 2.6f);
                Dismiss("guardian");
                bundle = null;
                Sfx.I?.Loop("siren", 0);
                siren = 0;
                View.LightOff("siren");
                yield return new WaitForSeconds(0.6f);
                break;

            // ---- 횡단보도 ----
            case "minjun-runs":
            {
                Dismiss("minjun");
                var baker = Who("baker");
                if (baker) Put(baker, Crossing + new Vector3(-1.3f, -0.1f, 0.5f), Crossing + new Vector3(6, 0, 0));
                Turn(pc.transform, Crossing + new Vector3(6, 0, -0.6f)); Turn(Who("seoyeon"), Crossing + new Vector3(6, 0, -0.6f));
                var m = Guest("minjun", Crossing + new Vector3(8.5f, -0.1f, -1.1f), Crossing);
                if (!m) break;
                Box(m, new Vector3(0, 0.72f, -0.32f), new Vector3(0.46f, 0.5f, 0.24f), 0x3F7F5A);   // 가방
                Box(m, new Vector3(0, 0.62f, -0.46f), new Vector3(0.32f, 0.2f, 0.06f), 0x356B4C);
                yield return Go(m, Crossing + new Vector3(2.5f, 0, -0.75f), 5.0f);
                Turn(m, pc.transform.position);
                break;
            }
            case "three-run":
            {
                var m = Who("minjun");
                WaveBy(m); pc.Wave();
                yield return new WaitForSeconds(1.2f);
                StartCoroutine(Go(m, Crossing + new Vector3(-8, 0, -1.5f), 4.6f));
                StartCoroutine(Go(Who("seoyeon"), Crossing + new Vector3(-8, 0, 0.1f), 4.6f));
                yield return RunTo(Crossing + new Vector3(-8, 0, -0.9f), 2.0f);
                break;
            }

            // ---- 새벽 복도 ----
            case "elders-in":
                if (minjun) minjun.gameObject.SetActive(true);
                Put(minjun, Home + new Vector3(6.6f, 0, 3.0f), Home);
                Put(Borrow("grandma"), Home + new Vector3(5.7f, 0, 3.3f), Home);
                StartCoroutine(Go(minjun, Home + new Vector3(2.45f, 0, 3.4f), 1.7f));
                yield return Go(Who("grandma"), Home + HallGrandma + new Vector3(0.1f, 0, -0.75f), 1.7f);
                SeatElders();
                break;
            case "cake-bite":
            {
                var s = Who("seoyeon"); var m = Who("minjun");
                Turn(s, m ? m.position : Home);
                if (s) { var piece = Box(s, new Vector3(0.08f, 0.82f, 0.44f), new Vector3(0.17f, 0.12f, 0.17f), 0xFFF6E6); Box(piece, new Vector3(0, 0.6f, 0), new Vector3(1.02f, 0.3f, 1.02f), 0xFF8FB0); }
                yield return new WaitForSeconds(0.7f);
                Bow(m, 22); yield return new WaitForSeconds(0.3f); Bow(m, 34);
                break;
            }
            case "take-baby":
                yield return Go(guardian, Home + HallHero + new Vector3(-0.2f, 0, -0.85f), 1.5f);
                Turn(guardian, Home + HallHero);
                Bow(guardian, 28);
                yield return new WaitForSeconds(0.5f);
                if (bundle && Hero) { bundle.SetParent(Hero, false); bundle.localPosition = new Vector3(0, 0.55f, 0.36f); bundle.localRotation = Quaternion.identity; }
                Bow(guardian, 0);
                Bow(Hero, 24);
                yield return new WaitForSeconds(0.7f);
                yield return Go(guardian, Home + HallCounter + new Vector3(0.1f, 0, -0.55f), 2.2f);
                Turn(guardian, Home + HallCounter + new Vector3(0.1f, 0, 1));
                break;
            case "look-up":
                Bow(Hero, 0);
                Turn(pc.transform, Home + HallCounter + new Vector3(0.6f, 0, -2.6f));
                Turn(guardian, Home + HallHero);
                Hide(Who("seoyeon"), true); Hide(Who("minjun"), true);   // 두 사람 사이를 가리지 않게
                Frame(Home + new Vector3(2.1f, 1.45f, 0.9f), Home + new Vector3(-2.4f, 0.45f, 4.3f), 38);
                yield return new WaitForSeconds(0.9f);
                break;
            case "hold-up":
                SmallBand(Hero, new Vector3(0.24f, 1.12f, 0.52f), true);
                if (knit) knit.localScale = Vector3.one * 1.5f;
                yield return new WaitForSeconds(0.9f);
                break;
            case "nod":
                Frame(Home + new Vector3(-2.1f, 1.45f, 0.4f), Home + HallCounter + new Vector3(0.3f, 0.6f, -0.5f), 32);
                yield return new WaitForSeconds(1.5f);
                for (float k = 0; k < 1; k += Time.deltaTime / 1.6f) { Bow(guardian, 0.01f + 26 * Mathf.Sin(k * Mathf.PI)); yield return null; }
                Bow(guardian, 0);
                yield return new WaitForSeconds(0.4f);
                break;
            case "fastened":
                Sfx.I?.Play("stick");
                if (knit && bundle) knit.SetParent(bundle, true);
                yield return new WaitForSeconds(0.8f);
                break;
            case "papers":
                Frame(Home + new Vector3(2.1f, 1.45f, 0.9f), Home + new Vector3(-2.4f, 0.45f, 4.3f), 38);
                Turn(guardian, Home + HallCounter + new Vector3(0.1f, 0, 1));
                Bow(guardian, 16);
                yield return new WaitForSeconds(0.9f);
                FrameLap();
                break;
            case "give-back":
                Bow(guardian, 0); Bow(Hero, 0);
                FrameHall();
                Hide(null, false);
                pc.transform.rotation = Quaternion.LookRotation(Vector3.back);
                yield return Go(guardian, Home + HallHero + new Vector3(-0.2f, 0, -0.85f), 4.4f);
                Turn(guardian, Home + HallHero);
                yield return new WaitForSeconds(0.3f);
                if (bundle && guardian) { bundle.SetParent(guardian, false); bundle.localPosition = new Vector3(0, 0.72f, 0.36f); bundle.localRotation = Quaternion.identity; }
                yield return Go(guardian, Home + new Vector3(-0.6f, 0, 2.9f), 1.4f);
                Turn(guardian, Home + new Vector3(-0.4f, 0, -4));
                Bow(guardian, 34);
                break;
            case "nobody":
                View.Dark(1, 0.35f);
                yield return new WaitForSeconds(0.4f);
                foreach (var id in new[] { "seoyeon", "minjun" }) Dismiss(id);
                if (minjun) minjun.gameObject.SetActive(false);
                Put(Who("grandma"), Home + new Vector3(8, 0, -8), Home);
                HidePair(true);
                Frame(Home + new Vector3(0.2f, 1.7f, -2.2f), Home + new Vector3(0.2f, 0.5f, 4.6f), 38);
                View.Dark(0, 0.5f);
                yield return new WaitForSeconds(0.6f);
                Bow(guardian, 0);
                yield return new WaitForSeconds(0.5f);
                Turn(guardian, Home + new Vector3(5, 0, 4));
                yield return new WaitForSeconds(0.8f);
                Turn(guardian, Home + new Vector3(-6, 0, 4));
                yield return new WaitForSeconds(0.8f);
                break;

            // ---- 아침 ----
            case "sunrise": yield return new WaitForSeconds(0.8f); break;
            case "breads":
                foreach (var id in new List<string>(Bakers) { "minjun", "doyun", "grandma" }) Loaf(Who(id));
                Loaf(pc.transform);
                foreach (var id in new[] { "seoyeon", "cafe", "minjun" }) WaveBy(Who(id));
                yield return new WaitForSeconds(0.8f);
                break;
            default: yield return PlayBabyQuests(fx); break;
        }
    }

    void FrameLap() => Frame(Home + new Vector3(-0.35f, 1.35f, 1.6f), Home + HallHero + new Vector3(0.1f, 0.45f, 0), 34);

    void Loaf(Transform who)
    {
        if (!who) return;
        var b = Group(who, "Loaf", new Vector3(0, 0.66f, 0.36f));
        Round(PrimitiveType.Sphere, b, Vector3.zero, new Vector3(0.27f, 0.17f, 0.2f), 0xD9954E);
        trays.Add(b);
    }

    void HeldEpilogue(string name, float p, bool on)
    {
        if (name == "door" && doorLeaf) doorLeaf.localRotation = Quaternion.Euler(0, 100 * Mathf.SmoothStep(0, 1, p), 0);
        if (name != "fasten") return;
        if (p <= 0.05f) FrameLap();
        if (Hero) { pc.transform.rotation = Quaternion.LookRotation(Vector3.back); Bow(Hero, 22); }
        if (knit) knit.localScale = Vector3.one * Mathf.Lerp(1.5f, 1, p);
        if (knit) knit.localPosition = Vector3.Lerp(new Vector3(0.24f, 1.12f, 0.52f), new Vector3(0.13f, 0.55f, 0.51f), Mathf.SmoothStep(0, 1, p));
    }

    /// <summary>쟁반은 납작하게 떨어지고 빵은 앞으로 구른다</summary>
    IEnumerator TrayFall(Transform tray, Vector3 to, float seconds, int k)
    {
        var from = tray.position;
        for (int i = tray.childCount - 1; i >= 1; i--)
        {
            var b = tray.GetChild(i);
            b.SetParent(Temp, true);
            StartCoroutine(Tumble(b, to + new Vector3((i * 37 % 7 - 3) * 0.13f, 0.03f, -0.25f - (i + k) % 3 * 0.2f), seconds + 0.1f + i * 0.05f));
        }
        for (float t = 0; t < 1 && tray; t += Time.deltaTime / seconds)
        {
            tray.SetPositionAndRotation(Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.15f), Quaternion.Euler(t * 360, k * 25 * t, 0));
            yield return null;
        }
        if (tray) tray.SetPositionAndRotation(to, Quaternion.Euler(0, k * 25, 0));
    }

    void ClearTrays() { foreach (var t in trays) if (t) Destroy(t.gameObject); trays.Clear(); }

    void EndEpilogue()
    {
        ClearTrays();
        if (dorm) Destroy(dorm.gameObject);
        if (phone) Destroy(phone.gameObject);
        dorm = phone = mina = doorLeaf = null;
        doorGlow = null;
        foreach (var id in new[] { "minjun", "seoyeon", "jiho", "yuna", "guardian" }) Dismiss(id);
    }
}
