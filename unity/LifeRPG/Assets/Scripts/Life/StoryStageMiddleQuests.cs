// 중학 의뢰 「«가 찍힌 편지」 · 「창고의 카세트」의 무대: 도서관 열람 책상과 옛 전화기, 창고 상자, 골목 끝 녹슨 셔터, 음악 자리.
// 이 시기의 되감기는 눈앞이 캄캄하고 소리만 남는다. 전화한 목소리가 누구인지 되감기 안에서는 말하지 않는다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxMiddleQuests = new()
    {
        ["은지가 사다리에서 수첩을"] = "note-drop+card:note",
        ["은지가 말을 꺼내려다 바닥에"] = "cards-spill",
        ["은지가 공원 쪽을 잠깐"] = "look-park",
        ["줄이 배배 꼬인 전화기"] = "phone-near",
        ["수화기를 들다가 소매 속"] = "phone-dark",
        ["캄캄하다. 수화기 안쪽에서만"] = "phone-rain",
        ["드르륵. 번호판이 세 번"] = "dial",
        ["말이 끊긴다. 전화선을"] = "cord-twist",
        ["떨리는 목소리가 길 이름을"] = "hang-up",
        ["불이 켜진다. 수화기에서는"] = "phone-light",
        ["은지가 꼬인 전화선을"] = "cord-fix",
        ["은지가 수첩의 « 옆에"] = "write-date+card:note",
        ["은지가 옛 전화기의 꼬인"] = "card:phone",

        ["지호가 테이프 구멍에"] = "wind-tape+card:tape",
        ["뚝. 연필심이 부러져"] = "pencil-snap",
        ["상자를 연다. 찢어진"] = "open-box",
        ["맨 밑에서 낡은 카세트가"] = "card:cassette",
        ["단추를 누른다. 딸깍"] = "click",
        ["뒷면 스티커. '고장 나면"] = "card:cassette-back",
        ["빵집과 카페 사이 막다른"] = "see-shutter",
        ["간판이 있던 자리만 하얗다"] = "see-sign",
        ["김 사장님이 밀가루 자루를"] = "flour",
        ["지호가 테이프를 기기에"] = "tape-in",
        ["지직. 피아노도 기타도"] = "tape-hum",
        ["엄마가 늘 끊던 곳. 노래는"] = "to-last-note",
        ["어디서 들어 본 멜로디다"] = "to-last-note",
        ["웃음 섞인 할아버지"] = "drop-driver",
        ["딸깍. 테이프가 끝난다"] = "tape-end",
        ["딸깍. 되감기는 소리"] = "tape-again",
    };

    /// <summary>열람 책상 앞 · 창고 상자 앞 · 골목 끝 셔터 앞 · 피아노 앞</summary>
    public static readonly Vector3 LibraryDesk = new(40, 0, -18.9f), Storage = new(9.5f, 0, 17.6f), Shutter = new(37.8f, 0, 31.72f), MusicFront = new(22, 0, -20.1f);

    Transform questSet, deskPhone, boxLid, tapeDeck;
    string questSetId = "";
    GameObject alleySteam;

    /// <summary>의뢰 동안 동네에 서 있는 것 (장면 밖에서 걸어 다닐 때도 보인다). "" 이면 치운다</summary>
    public void QuestSet(string id)
    {
        if (questSetId == id) return;
        if (questSet) Destroy(questSet.gameObject);
        questSet = boxLid = null;
        questSetId = id;
        // 하수구 김이 셔터와 사람을 가려서, 골목에서 이야기하는 동안은 잠깐 끈다
        if (!alleySteam) alleySteam = GameObject.Find("Alley Steam");
        if (alleySteam) alleySteam.SetActive(id != "alley");
        if (id == "") return;
        questSet = Group(transform, "Quest " + id, Vector3.zero);
        if (id == "storage") BuildStorage(questSet);
        if (id is "alley" or "alley-open") BuildShutter(questSet);
        if (id == "alley-open") RollShutter(ShutterUp);   // 「열지 못한 상자」를 끝낸 뒤
    }

    void BuildStorage(Transform p)
    {
        var at = Storage + new Vector3(0, 0, 1.1f);
        foreach (var (x, y, z, w, h, c) in new[] { (-1.1f, 0.3f, 0.3f, 0.85f, 0.6f, 0xB08050), (-1.05f, 0.82f, 0.32f, 0.65f, 0.42f, 0xC79A5A), (1.15f, 0.36f, 0.35f, 0.8f, 0.72f, 0xA87848), (1.0f, 0.16f, -0.45f, 0.5f, 0.32f, 0xC79A5A) })
        {
            var b = Box(p, at + new Vector3(x, y, z), new Vector3(w, h, 0.62f), c);
            Box(p, at + new Vector3(x, y, z - 0.315f), new Vector3(0.09f, h, 0.01f), 0xE3C48C);
            if (y < 0.5f) b.gameObject.AddComponent<BoxCollider>();
        }
        // 가운데 상자: 뚜껑이 열린다
        Box(p, at + new Vector3(0, 0.22f, 0), new Vector3(0.95f, 0.44f, 0.65f), 0xB88A55).gameObject.AddComponent<BoxCollider>();
        Box(p, at + new Vector3(0, 0.445f, 0), new Vector3(0.84f, 0.012f, 0.54f), 0x3A2A1C);
        boxLid = Group(p, "Lid", at + new Vector3(0, 0.46f, 0.33f));
        Box(boxLid, new Vector3(0, 0.02f, -0.33f), new Vector3(1.0f, 0.05f, 0.7f), 0xD0A468);
    }

    /// <summary>내려진 셔터. 간판이 있던 자리만 « 모양으로 하얗다</summary>
    void BuildShutter(Transform p)
    {
        var s = Group(p, "Shutter", Shutter);
        Box(s, new Vector3(0, 1.15f, 0.1f), new Vector3(2.5f, 2.3f, 0.02f), 0x120D0A).gameObject.AddComponent<BoxCollider>();   // 어두운 가게 안
        Lit(Box(s, new Vector3(0.3f, 0.45f, 0.085f), new Vector3(0.5f, 0.4f, 0.01f), 0xFFC98A), 0xFFC98A, 0.35f);
        shutterDoor = Group(s, "Door", Vector3.zero);
        for (int i = 0; i < 12; i++) { Box(shutterDoor, new Vector3(0, 0.1f + i * 0.19f, 0.05f), new Vector3(2.5f, 0.2f, 0.05f), 0x6E7178); Box(shutterDoor, new Vector3(0, 0.1f + i * 0.19f, 0), new Vector3(2.4f, 0.13f, 0.05f), i % 2 == 0 ? 0x8A8D94 : 0x80838B); }
        foreach (int k in new[] { -1, 1 }) Box(s, new Vector3(k * 1.27f, 1.15f, 0), new Vector3(0.12f, 2.35f, 0.14f), 0x4B4E5E);
        Box(s, new Vector3(0, 2.36f, 0), new Vector3(2.66f, 0.16f, 0.2f), 0x4B4E5E);
        foreach (var (x, y, w, h) in new[] { (-0.9f, 0.3f, 0.5f, 0.22f), (0.75f, 0.24f, 0.7f, 0.16f), (0.95f, 1.5f, 0.28f, 0.4f), (-1.0f, 1.25f, 0.24f, 0.55f), (0.1f, 0.1f, 0.4f, 0.1f) })
            Box(shutterDoor, new Vector3(x, y, -0.03f), new Vector3(w, h, 0.012f), 0x9A5530);
        for (int n = 0; n < 2; n++) foreach (int k in new[] { -1, 1 })
            Lit(Box(shutterDoor, new Vector3(-0.2f + n * 0.36f, 1.95f + k * 0.13f, -0.04f), new Vector3(0.4f, 0.1f, 0.012f), 0xF4F1E8), 0xF4F1E8, 0.35f).localRotation = Quaternion.Euler(0, 0, k * 42);
    }

    static Transform OldPhone(Transform parent, Vector3 pos)
    {
        var p = Group(parent, "Old Phone", pos);
        Box(p, new Vector3(0, 0.06f, 0), new Vector3(0.34f, 0.12f, 0.28f), 0x2F5D50);
        Box(p, new Vector3(0, 0.145f, 0.03f), new Vector3(0.24f, 0.07f, 0.18f), 0x2F5D50);
        Round(PrimitiveType.Cylinder, p, new Vector3(0, 0.12f, -0.1f), new Vector3(0.17f, 0.012f, 0.17f), 0xF4F1E8).localRotation = Quaternion.Euler(28, 0, 0);
        var h = Group(p, "Handset", new Vector3(0, 0.22f, 0.03f));
        Box(h, Vector3.zero, new Vector3(0.36f, 0.05f, 0.07f), 0x4F8F7C);
        foreach (int s in new[] { -1, 1 }) Box(h, new Vector3(s * 0.17f, -0.03f, 0), new Vector3(0.09f, 0.07f, 0.1f), 0x4F8F7C);
        for (int i = 0; i < 8; i++) Round(PrimitiveType.Sphere, p, new Vector3(-0.22f - i * 0.045f, 0.03f + i % 2 * 0.03f, -0.04f + i % 3 * 0.02f), Vector3.one * 0.05f, 0x24463D);
        return p;
    }

    public bool StandMiddleQuest(string story, string step, PlayerController player)
    {
        if (story == "middle-q1")
        {
            if (step == "note") return false;
            var lib = Borrow("librarian");
            player.Teleport(LibraryDesk + new Vector3(-0.85f, 0.1f, 0));
            Put(lib, LibraryDesk + new Vector3(1.0f, 0, 0), LibraryDesk + new Vector3(-0.85f, 0, 0));
            Turn(player.transform, LibraryDesk + new Vector3(1.0f, 0, 0));
            if (step == "voice") { Sfx.I?.Music(false); View.Dark(1, 0); }   // 소리만 남는다 (그만뒀다 다시 들어와도)
            if (step == "cards")
                for (int i = 0; i < 10; i++) Box(Temp, LibraryDesk + new Vector3(-0.5f + i * 0.13f, 0.012f + i * 0.001f, -0.75f + i % 3 * 0.22f), new Vector3(0.16f, 0.01f, 0.22f), new[] { 0xFF8FB0, 0x4DABF7, 0xFFD23F, 0xF4F1E8 }[i % 4]).localRotation = Quaternion.Euler(0, i * 47, 0);
            else
            {
                deskPhone = OldPhone(Temp, new Vector3(40, 0.74f, -18.0f + 0.12f));
                if (step == "phone") Turn(player.transform, deskPhone.position);
            }
            Frame(LibraryDesk + new Vector3(0, 1.5f, -4.9f), LibraryDesk + new Vector3(0, 0.45f, 0), 36);
            return true;
        }
        if (story != "middle-q2") return false;
        switch (step)
        {
            case "storage":
                QuestSet("storage");
                if (boxLid) boxLid.localRotation = Quaternion.identity;
                player.Teleport(Storage + new Vector3(-0.8f, 0.1f, 0));
                Put(minjun, Storage + new Vector3(0.8f, 0, 0), Storage + new Vector3(0, 0, 1));
                Turn(player.transform, Storage + new Vector3(0, 0, 1));
                Frame(Storage + new Vector3(0, 1.75f, -4.5f), Storage + new Vector3(0, 0.4f, 0.3f), 36);
                return true;
            case "alley":
                QuestSet("alley");
                player.Teleport(Shutter + new Vector3(-0.85f, 0.1f, -2.2f));
                Put(minjun, Shutter + new Vector3(0.35f, 0, -2.1f), Shutter + new Vector3(0.2f, 0, 0));
                Turn(player.transform, Shutter + new Vector3(-0.3f, 0, 0));
                Frame(Shutter + new Vector3(0.1f, 1.85f, -6.9f), Shutter + new Vector3(0.1f, 0.75f, 0), 38);
                return true;
            case "tape":
                player.Teleport(MusicFront + new Vector3(-0.8f, 0.1f, 0));
                Put(minjun, MusicFront + new Vector3(0.8f, 0, 0), MusicFront + new Vector3(-0.8f, 0, 0));
                Turn(player.transform, MusicFront + new Vector3(0.8f, 0, 0));
                tapeDeck = Group(Temp, "Tape Deck", new Vector3(22, 1.24f, -18.5f));
                Box(tapeDeck, new Vector3(0, 0.14f, 0), new Vector3(0.62f, 0.28f, 0.2f), 0x4B4E5E);
                foreach (int s in new[] { -1, 1 }) Round(PrimitiveType.Cylinder, tapeDeck, new Vector3(s * 0.2f, 0.13f, -0.105f), new Vector3(0.16f, 0.012f, 0.16f), 0x1C1F26).localRotation = Quaternion.Euler(90, 0, 0);
                Lit(Box(tapeDeck, new Vector3(0, 0.23f, -0.105f), new Vector3(0.12f, 0.03f, 0.02f), 0xFF6B1A), 0xFF6B1A, 1.2f);
                Frame(MusicFront + new Vector3(0, 1.5f, -4.7f), MusicFront + new Vector3(0, 0.45f, 0), 36);
                return true;
        }
        return false;
    }

    static readonly Color TapeGlow = new(1f, 0.55f, 0.2f);

    IEnumerator PlayMiddleQuests(string fx)
    {
        var lib = Who("librarian"); var baker = Who("baker");
        switch (fx)
        {
            case "note-drop":
            {
                if (!lib) break;
                var n = Group(Temp, "Notebook", lib.position + lib.forward * 0.7f + Vector3.up * 1.6f);
                Box(n, Vector3.zero, new Vector3(0.36f, 0.03f, 0.26f), 0x8A5A3B);
                Box(n, new Vector3(0, 0.02f, 0), new Vector3(0.33f, 0.02f, 0.23f), 0xF8F0E3);
                Vector3 a = n.position, b = lib.position + lib.forward * 0.7f + Vector3.up * 0.03f;
                for (float k = 0; k < 1; k += Time.deltaTime / 0.45f) { n.position = Vector3.Lerp(a, b, k * k); n.rotation = Quaternion.Euler(0, k * 200, (1 - k) * 60); yield return null; }
                n.SetPositionAndRotation(b, Quaternion.Euler(0, 200, 0));
                Sfx.I?.Play("step", 0.5f);
                yield return new WaitForSeconds(0.3f);
                break;
            }
            case "cards-spill":
                if (lib) for (int i = 0; i < 8; i++) Box(Temp, lib.position + lib.forward * (0.5f + i % 3 * 0.2f) + lib.right * (i * 0.16f - 0.6f) + Vector3.up * 0.014f, new Vector3(0.15f, 0.01f, 0.21f), new[] { 0xFF8FB0, 0x4DABF7, 0xFFD23F, 0xF4F1E8 }[i % 4]).localRotation = Quaternion.Euler(0, i * 50, 0);
                Bow(lib, 22); yield return new WaitForSeconds(0.9f); Bow(lib, 0);
                break;
            case "look-park":
                Turn(lib, lib.position + Vector3.left * 5 + Vector3.back * 2);
                yield return new WaitForSeconds(1.1f);
                Turn(lib, new Vector3(40, 0, -17.5f));
                Bow(lib, 18);
                yield return new WaitForSeconds(0.9f);
                Bow(lib, 0);
                Turn(lib, pc.transform.position);
                break;
            case "phone-near": dolly = StartCoroutine(Dolly(LibraryDesk + new Vector3(0, 1.45f, -3.6f), LibraryDesk + new Vector3(0, 0.6f, 0.4f), 1.4f)); yield return new WaitForSeconds(1.0f); break;
            case "phone-dark":
                Sfx.I?.Play("tape");
                Sfx.I?.Music(false);
                foreach (float d in new[] { 0.35f, 0.65f, 1f }) { View.Dark(d, 0.3f); Sfx.I?.Play("stick", 0.4f); yield return new WaitForSeconds(0.55f); }
                break;
            case "phone-rain": Rain(0.6f); View.Light("phone", 0, 90, 260, TapeGlow, 0.35f); yield return new WaitForSeconds(1.2f); break;
            case "dial":
                for (int i = 0; i < 3; i++) { Sfx.I?.Play("dial"); View.Pulse("phone"); yield return new WaitForSeconds(0.75f); }
                Sfx.I?.Play("stick", 0.6f);
                break;
            case "cord-twist": Sfx.I?.Play("breath", 0.7f); View.Pulse("phone", 0.5f); yield return new WaitForSeconds(1.0f); break;
            case "hang-up":
                Sfx.I?.Play("voice", 0.5f);
                View.Pulse("phone");
                yield return new WaitForSeconds(1.3f);
                Sfx.I?.Play("snap", 0.4f);
                View.LightOff("phone");
                break;
            case "phone-light": Rain(0); View.LightsOff(); View.Dark(0, 1.2f); yield return new WaitForSeconds(1.1f); Sfx.I?.Music(true); break;
            case "cord-fix": Turn(lib, new Vector3(40, 0, -17.5f)); Bow(lib, 18); yield return new WaitForSeconds(1.0f); Bow(lib, 0); Turn(lib, pc.transform.position); break;
            case "write-date": Bow(lib, 16); yield return new WaitForSeconds(0.8f); Bow(lib, 0); break;

            case "wind-tape": Bow(minjun, 14); Sfx.I?.Play("tape", 0.4f); yield return new WaitForSeconds(0.6f); break;
            case "pencil-snap": Sfx.I?.Play("snap", 0.5f); Bow(minjun, -14); yield return new WaitForSeconds(0.35f); Bow(minjun, 0); break;
            case "open-box":
                Bow(Hero, 18);
                Sfx.I?.Play("step", 0.4f);
                for (float k = 0; k < 1 && boxLid; k += Time.deltaTime / 0.7f) { boxLid.localRotation = Quaternion.Euler(105 * Mathf.SmoothStep(0, 1, k), 0, 0); yield return null; }
                if (boxLid)
                {
                    var at = Storage + new Vector3(0, 0.5f, 1.05f);
                    Round(PrimitiveType.Cylinder, Temp, at + new Vector3(-0.22f, 0.03f, 0), new Vector3(0.32f, 0.03f, 0.32f), 0xE8506A);   // 탬버린
                    Box(Temp, at + new Vector3(0.12f, 0.03f, -0.08f), new Vector3(0.34f, 0.025f, 0.025f), 0xE0B87A).localRotation = Quaternion.Euler(0, 30, 0);
                    var spider = Group(Temp, "Bass", at + new Vector3(0.32f, 0.05f, -0.1f));
                    Round(PrimitiveType.Sphere, spider, Vector3.zero, Vector3.one * 0.08f, 0x1A1414);
                    for (int i = 0; i < 6; i++) Box(spider, Quaternion.Euler(0, i * 60, 0) * new Vector3(0.06f, 0, 0), new Vector3(0.09f, 0.012f, 0.012f), 0x1A1414).localRotation = Quaternion.Euler(0, i * 60, 0);
                    Turn(minjun, spider.position);
                }
                Bow(Hero, 0);
                yield return new WaitForSeconds(0.4f);
                break;
            case "click": Sfx.I?.Play("stick", 0.7f); yield return new WaitForSeconds(1.0f); break;
            case "see-shutter": yield return new WaitForSeconds(0.8f); break;
            case "see-sign": dolly = StartCoroutine(Dolly(Shutter + new Vector3(0.05f, 1.9f, -5.7f), Shutter + new Vector3(0.05f, 1.0f, 0), 1.6f)); yield return new WaitForSeconds(1.4f); break;
            case "flour":
                baker = Borrow("baker");
                if (!baker) break;
                Frame(Shutter + new Vector3(0.1f, 1.75f, -7.3f), Shutter + new Vector3(0.1f, 0.7f, 0), 40);
                Put(baker, Shutter + new Vector3(1.2f, 0, -5.6f), Shutter);
                {
                    var sack = Group(baker, "Flour", new Vector3(0.34f, 1.0f, -0.1f));
                    Box(sack, Vector3.zero, new Vector3(0.42f, 0.62f, 0.34f), 0xF0E6D2);
                    Box(sack, new Vector3(0, 0, -0.175f), new Vector3(0.24f, 0.24f, 0.01f), 0xD9954E);
                    trays.Add(sack);
                }
                yield return Go(baker, Shutter + new Vector3(1.4f, 0, -2.4f), 1.9f);
                Turn(baker, pc.transform.position);
                Turn(pc.transform, baker.position);
                Turn(minjun, baker.position);
                yield return Puff(baker.position + new Vector3(0, 1.2f, 0), baker.position + new Vector3(-0.3f, 0.5f, -0.2f), 0xFFFFFF, 10);
                break;
            case "tape-in":
                Sfx.I?.Play("stick", 0.6f);
                Sfx.I?.Music(false);
                View.Dark(1, 1.2f);
                yield return new WaitForSeconds(1.2f);
                View.Light("tape", 0, 90, 300, TapeGlow, 0.35f);
                break;
            case "tape-hum": Sfx.I?.Play("hiss", 0.6f); yield return new WaitForSeconds(0.8f); Sfx.I?.Play("hum-low", 0.8f); View.Pulse("tape"); yield return new WaitForSeconds(2.2f); break;
            case "to-last-note": View.Pulse("tape"); yield return new WaitForSeconds(2.6f); break;
            case "drop-driver": Sfx.I?.Play("ting", 0.25f); Sfx.I?.Play("stick", 0.6f); View.Pulse("tape"); yield return new WaitForSeconds(0.8f); break;
            case "tape-end":
                Sfx.I?.Play("stick", 0.8f);
                View.LightsOff();
                View.Dark(0, 1.4f);
                Turn(pc.transform, new Vector3(22, 0, -18.5f));
                Turn(minjun, new Vector3(22, 0, -18.5f));
                yield return new WaitForSeconds(1.6f);
                break;
            case "tape-again": Sfx.I?.Play("tape"); yield return new WaitForSeconds(0.9f); Sfx.I?.Play("hum-low", 0.7f); yield return new WaitForSeconds(2.2f); break;
            default: yield return PlayHighQuests(fx); break;
        }
    }
}
