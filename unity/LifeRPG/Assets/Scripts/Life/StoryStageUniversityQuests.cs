// 대학 의뢰 「열지 못한 상자」 · 「단팥빵 열두 개」의 무대: 골목 셔터와 가게 안, 저녁 빵집 앞에 모인 네 사람.
// 가게 안은 동네에서 먼 곳에 따로 세웠다가 장면이 끝나면 치운다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxUniversityQuests = new()
    {
        ["도윤이 끈으로 세 번"] = "hold-chest+card:chest",
        ["주인공이 소매를 걷는다. 뚜껑의"] = "sleeve-up+card:band",
        ["녹슨 셔터 앞. 끈이"] = "untie-chest",
        ["상자 안. 열쇠 하나"] = "open-chest+card:chest-in",
        ["도윤이 열쇠를 셔터에"] = "key-stuck+card:key",
        ["끼이익. 셔터가 반만"] = "shutter-half",
        ["어둑한 가게. 먼지"] = "shop-dust",
        ["재생기 하나에만 천이"] = "cloth-off",
        ["딸깍. 화면이 어두워지고 자막과"] = "shop-dark",
        ["도윤이 제 코를 만진다"] = "own-nose",
        ["멀리서 아기 울음소리"] = "baby-cry",
        ["문 여닫는 소리. 콧노래가"] = "door-hum",
        ["둘 다 말이 없다. 도윤이"] = "yarn-roll+card:yarn-ball",
        ["도윤이 주황 실을 한"] = "wrap-yarn",
        ["도윤이 처음으로 « 단추를"] = "press-rewind",

        ["주인공이 접고 또 접은"] = "card:recipe",
        ["반죽 열두 개. 열한"] = "card:dough",
        ["은지가 책을 덮고 빵"] = "lib-hanky",
        ["은지가 빵을 한 입"] = "lib-bite",
        ["미나가 모자 빵을 노란"] = "hat-bread",
        ["코치가 세 개째를 물고"] = "coach-three",
        ["조명이 저녁으로 바뀐다. 네"] = "gather",
        ["땡. 네 사람이 동시에"] = "ting-all",
        ["아무도 더 말하지 않는다"] = "all-look",
        ["미나가 단골 노트를"] = "card:regulars",
        ["접시에 빵이 하나"] = "reach+card:last-bread",
        ["네 사람이 서로를 본다"] = "shake-heads",
        ["코치가 물고 있던 빵을"] = "drop-catch",
        ["은지가 공원 쪽을 본다"] = "pack-bread+card:bag",
    };

    /// <summary>가게 안 (동네 밖)</summary>
    Vector3 ShopIn => Home + new Vector3(0, 0, 60);
    const float ShutterUp = 1.12f;

    Transform shutterDoor, shopRoom, shopCloth, chest, chestLid, yarnBall;
    Light shopLamp;

    /// <summary>셔터를 up 만큼 말아 올린다 (위 틀을 넘은 칸은 숨긴다)</summary>
    void RollShutter(float up)
    {
        if (!shutterDoor) return;
        shutterDoor.localPosition = Vector3.up * up;
        foreach (Transform t in shutterDoor) t.gameObject.SetActive(t.localPosition.y + up < 2.3f);
    }

    static Transform Chest(Transform parent, Vector3 pos, out Transform lid, bool tied)
    {
        var c = Group(parent, "Chest", pos);
        Box(c, new Vector3(0, 0.15f, 0), new Vector3(0.52f, 0.3f, 0.36f), 0x8A5A3B);
        Box(c, new Vector3(0, 0.302f, 0), new Vector3(0.46f, 0.01f, 0.3f), 0x2B1C12);
        lid = Group(c, "Lid", new Vector3(0, 0.31f, 0.18f));
        Box(lid, new Vector3(0, 0.03f, -0.18f), new Vector3(0.55f, 0.06f, 0.39f), 0x9C6A42);
        for (int n = 0; n < 2; n++) foreach (int k in new[] { -1, 1 })
            Lit(Box(lid, new Vector3(-0.07f + n * 0.12f, 0.066f, -0.18f + k * 0.04f), new Vector3(0.13f, 0.012f, 0.035f), 0xFF6B1A), 0xFF6B1A, 0.5f).localRotation = Quaternion.Euler(0, -k * 42, 0);
        if (tied) foreach (float x in new[] { -0.17f, 0f, 0.17f }) Box(c, new Vector3(x, 0.185f, 0), new Vector3(0.03f, 0.385f, 0.41f), 0xE8DCC0).name = "Cord";
        return c;
    }

    void BuildShop()
    {
        if (shopRoom) return;
        shopRoom = Group(Temp, "Shop", ShopIn);
        var c = shopRoom;
        Box(c, new Vector3(0, -0.05f, 0), new Vector3(9, 0.1f, 9), 0x6B5138).gameObject.AddComponent<BoxCollider>();
        for (int i = 0; i < 9; i++) Box(c, new Vector3(-4 + i, 0.003f, 0), new Vector3(0.03f, 0.004f, 9), 0x4E3A28);
        Box(c, new Vector3(0, 1.7f, 2.4f), new Vector3(9, 3.4f, 0.2f), 0x5C4A3E);
        foreach (int s in new[] { -1, 1 }) Box(c, new Vector3(s * 4.4f, 1.7f, 0), new Vector3(0.2f, 3.4f, 9), 0x54433A);
        Box(c, new Vector3(0, 3.45f, 0), new Vector3(9, 0.1f, 9), 0x3E322B);
        Box(c, new Vector3(0, 1.7f, -4.6f), new Vector3(9, 3.4f, 0.2f), 0x54433A);
        // 벽을 채운 라디오
        int[] body = { 0x8A5A3B, 0x4B4E5E, 0xA8443A, 0x3F6E66, 0xC79A5A, 0x31343F };
        for (int row = 0; row < 4; row++)
        {
            float y = 0.55f + row * 0.68f;
            Box(c, new Vector3(0, y - 0.03f, 2.08f), new Vector3(8.4f, 0.06f, 0.5f), 0x7A5234);
            for (int i = 0; i < 9; i++)
            {
                if (row < 2 && i is 4) continue;   // 재생기 자리
                float x = -3.8f + i * 0.95f, w = 0.55f + (i * 7 + row * 3) % 4 * 0.07f, h = 0.32f + (i + row * 2) % 3 * 0.06f;
                Box(c, new Vector3(x, y + h / 2, 2.05f), new Vector3(w, h, 0.28f), body[(i + row * 2) % 6]);
                Round(PrimitiveType.Cylinder, c, new Vector3(x - w * 0.22f, y + h / 2, 1.9f), new Vector3(h * 0.6f, 0.01f, h * 0.6f), 0x1C1F26).localRotation = Quaternion.Euler(90, 0, 0);
                Box(c, new Vector3(x + w * 0.24f, y + h * 0.65f, 1.9f), new Vector3(w * 0.3f, h * 0.18f, 0.02f), 0xE8DCC0);
            }
        }
        // 가운데 작업대와 재생기 하나
        Box(c, new Vector3(0, 0.4f, 1.35f), new Vector3(1.5f, 0.8f, 0.7f), 0x7A5234);
        Box(c, new Vector3(0, 0.83f, 1.35f), new Vector3(1.6f, 0.06f, 0.8f), 0x9C6A42);
        var deck = Group(c, "Player", new Vector3(0, 0.86f, 1.3f));
        Box(deck, new Vector3(0, 0.18f, 0), new Vector3(0.82f, 0.36f, 0.3f), 0xD9DDE4);
        foreach (int s in new[] { -1, 1 }) Round(PrimitiveType.Cylinder, deck, new Vector3(s * 0.25f, 0.19f, -0.16f), new Vector3(0.24f, 0.012f, 0.24f), 0x1C1F26).localRotation = Quaternion.Euler(90, 0, 0);
        Lit(Box(deck, new Vector3(0, 0.08f, -0.16f), new Vector3(0.12f, 0.06f, 0.03f), 0xFF6B1A), 0xFF6B1A, 1.4f);
        shopCloth = Group(c, "Cloth", new Vector3(0, 0.86f, 1.3f));
        Box(shopCloth, new Vector3(0, 0.2f, 0), new Vector3(0.94f, 0.42f, 0.42f), 0xC9C0AE);
        shopLamp = Group(c, "Lamp", new Vector3(0, 2.7f, -0.6f)).gameObject.AddComponent<Light>();
        shopLamp.type = LightType.Point; shopLamp.range = 9; shopLamp.intensity = 7; shopLamp.color = Palette.Hex(0xFFD9A0);
        // 반쯤 열린 셔터 쪽에서 드는 빛
        var day = Group(c, "Day", new Vector3(-2.4f, 0.8f, -3.4f)).gameObject.AddComponent<Light>();
        day.type = LightType.Point; day.range = 7; day.intensity = 6; day.color = Palette.Hex(0xDDEBFF);
        Physics.SyncTransforms();
    }

    void FrameShop() => Frame(ShopIn + new Vector3(0, 1.5f, -4.3f), ShopIn + new Vector3(0, 0.5f, 0.6f), 38);

    public bool StandUniversityQuest(string story, string step, PlayerController player)
    {
        if (story == "university-q1")
        {
            if (step == "key")
            {
                QuestSet("alley");
                RollShutter(0);
                player.Teleport(Shutter + new Vector3(-0.85f, 0.1f, -2.2f));
                Put(minjun, Shutter + new Vector3(0.7f, 0, -2.2f), Shutter + new Vector3(-0.85f, 0, -2.2f));
                Turn(player.transform, Shutter + new Vector3(0.7f, 0, -2.2f));
                chest = Chest(Temp, Shutter + new Vector3(-0.08f, 0, -2.45f), out chestLid, true);
                Frame(Shutter + new Vector3(0.1f, 1.7f, -7.0f), Shutter + new Vector3(0.1f, 0.3f, 0), 38);
                return true;
            }
            if (step is not ("button" or "tape" or "hands")) return false;
            BuildShop();
            if (step != "button" && shopCloth) shopCloth.gameObject.SetActive(false);
            Vector3 a = ShopIn + new Vector3(-0.95f, 0, 0.1f), b = ShopIn + new Vector3(0.95f, 0, 0.1f);
            if (step == "hands")
            {
                a = ShopIn + new Vector3(-0.55f, 0, 0.35f); b = ShopIn + new Vector3(0.6f, 0, 0.35f);
                foreach (var at in new[] { a, b }) Box(Temp, at + new Vector3(0, 0.14f, 0.05f), new Vector3(0.75f, 0.28f, 0.42f), 0x8B6A44);
                player.Teleport(a + Vector3.up * 0.1f);
                player.transform.rotation = Quaternion.LookRotation(new Vector3(0.25f, 0, -1));
                Put(minjun, b, b + new Vector3(-0.25f, 0, -1));
                Sit(Hero, true);
                Sit(minjun, true);
                View.LightsOff();
                View.Dark(0, 1.2f);
            }
            else
            {
                player.Teleport(a + Vector3.up * 0.1f);
                Turn(player.transform, ShopIn + new Vector3(0, 0, 1.3f));
                Put(minjun, b, ShopIn + new Vector3(0, 0, 1.3f));
            }
            FrameShop();
            return true;
        }
        if (story != "university-q2" || step is not ("table" or "last")) return false;
        GlassDoor();
        Rain(0);
        player.Teleport(BakeDoor + new Vector3(-1.5f, 0.1f, -1.7f));
        Turn(player.transform, BakeDoor + new Vector3(1.6f, 0, -1.4f));
        for (int i = 0; i < Four.Length; i++) { var t = Borrow(Four[i]); if (t) t.gameObject.SetActive(true); Put(t, FourAt(i), step == "last" ? FourAt(i) + new Vector3(-1, 0, -1.4f) : player.transform.position + Vector3.back * 1.2f); }
        Frame(BakeDoor + new Vector3(1.15f, 1.6f, -7.9f), BakeDoor + new Vector3(1.15f, 0.7f, 0), 38);
        return true;
    }

    static readonly string[] Four = { "baker", "cafe", "librarian", "coach" };
    static Vector3 FourAt(int i) => BakeDoor + new Vector3(-0.1f + i * 1.22f, 0, i is 0 or 3 ? -1.25f : -0.95f);

    void EndUniversityQuests()
    {
        // 가게 안에서 끝났으면 골목으로 나와 선다
        if (shopRoom && pc) { pc.Teleport(Shutter + new Vector3(-0.3f, 0.1f, -2.6f)); pc.transform.rotation = Quaternion.LookRotation(Vector3.back); }
        shopRoom = shopCloth = chest = chestLid = yarnBall = null;
        shopLamp = null;
    }

    IEnumerator PlayUniversityQuests(string fx)
    {
        var lib = Who("librarian"); var cafe = Who("cafe"); var coach = Who("coach"); var baker = Who("baker");
        switch (fx)
        {
            case "hold-chest": if (minjun) { var c = Chest(minjun, new Vector3(0, 0.52f, 0.42f), out _, true); trays.Add(c); } yield return new WaitForSeconds(0.5f); break;
            case "untie-chest":
                Bow(Hero, 26); Bow(minjun, 26);
                if (chest) foreach (Transform t in chest) if (t.name == "Cord") { yield return new WaitForSeconds(0.55f); Sfx.I?.Play("tape", 0.35f); t.gameObject.SetActive(false); }
                yield return new WaitForSeconds(0.4f);
                break;
            case "open-chest":
                Sfx.I?.Play("step", 0.4f);
                for (float k = 0; k < 1 && chestLid; k += Time.deltaTime / 0.6f) { chestLid.localRotation = Quaternion.Euler(110 * Mathf.SmoothStep(0, 1, k), 0, 0); yield return null; }
                if (chest) { Round(PrimitiveType.Sphere, chest, new Vector3(0.13f, 0.34f, 0), Vector3.one * 0.17f, 0xFF6B1A); Box(chest, new Vector3(-0.08f, 0.32f, 0.02f), new Vector3(0.18f, 0.03f, 0.12f), 0x2A2F37); }
                Bow(Hero, 0); Bow(minjun, 0);
                break;
            case "key-stuck":
                yield return Go(minjun, Shutter + new Vector3(0.7f, 0, -0.75f), 1.8f);
                Turn(minjun, Shutter + new Vector3(0.7f, 0, 1));
                Turn(pc.transform, Shutter + new Vector3(0.7f, 0, -0.75f));
                for (int i = 0; i < 3; i++) { Bow(minjun, 12); Sfx.I?.Play("stick", 0.5f); yield return new WaitForSeconds(0.22f); Bow(minjun, 4); yield return new WaitForSeconds(0.18f); }
                Bow(minjun, 0);
                Turn(minjun, pc.transform.position);
                break;
            case "shutter-half":
                Turn(minjun, Shutter + new Vector3(0.7f, 0, 1));
                yield return Go(minjun, Shutter + new Vector3(1.5f, 0, -1.3f), 1.8f);
                Turn(minjun, Shutter);
                Sfx.I?.Play("chair", 0.5f);
                for (float k = 0; k < 1; k += Time.deltaTime / 1.6f) { RollShutter(ShutterUp * Mathf.SmoothStep(0, 1, k)); yield return null; }
                RollShutter(ShutterUp);
                yield return Puff(Shutter + new Vector3(0, 1.1f, -0.2f), Shutter + new Vector3(0, 0.1f, -0.7f), 0x9A5530, 16);
                Bow(Hero, 34); Bow(minjun, 34);
                yield return new WaitForSeconds(0.6f);
                break;
            case "shop-dust":
                Sfx.I?.Music(false);
                Bow(Hero, 0); Bow(minjun, 0);
                yield return Puff(ShopIn + new Vector3(0, 2.4f, 0.8f), ShopIn + new Vector3(0, 0.9f, 0.4f), 0xE8DCC0, 20);
                break;
            case "cloth-off":
                if (shopCloth)
                {
                    Vector3 p0 = shopCloth.position, p1 = p0 + new Vector3(1.05f, -0.8f, -0.2f);
                    for (float k = 0; k < 1 && shopCloth; k += Time.deltaTime / 0.8f) { shopCloth.position = Vector3.Lerp(p0, p1, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.5f); shopCloth.localScale = new Vector3(1, Mathf.Lerp(1, 0.25f, k), 1); yield return null; }
                    Sfx.I?.Play("ting", 0.2f);
                }
                break;
            case "shop-dark":
                Sfx.I?.Music(false);
                Sfx.I?.Play("stick", 0.8f);
                View.Dark(1, 1.2f);
                yield return new WaitForSeconds(1.2f);
                Sfx.I?.Play("hiss", 0.4f);
                View.Light("tape", 0, 90, 300, TapeGlow, 0.35f);
                break;
            case "own-nose": View.Pulse("tape", 0.5f); yield return new WaitForSeconds(0.8f); break;
            case "baby-cry": Sfx.I?.Play("cry", 0.5f); View.Pulse("tape"); yield return new WaitForSeconds(1.6f); Sfx.I?.Play("chair", 0.4f); break;
            case "door-hum": Sfx.I?.Play("snap", 0.4f); yield return new WaitForSeconds(0.6f); Sfx.I?.Play("hum-low", 0.45f); yield return new WaitForSeconds(2.6f); View.LightOff("tape"); break;
            case "yarn-roll":
                if (!minjun) break;
                yarnBall = Round(PrimitiveType.Sphere, minjun, new Vector3(0, 0.5f, 0.42f), Vector3.one * 0.2f, 0xFF6B1A);
                trays.Add(yarnBall);
                Bow(minjun, 16);
                for (float k = 0; k < 1 && yarnBall; k += Time.deltaTime / 1.4f) { yarnBall.localPosition = new Vector3(Mathf.Sin(k * 12) * 0.08f, 0.5f, 0.42f); yield return null; }
                Bow(minjun, 0);
                break;
            case "wrap-yarn":
                if (minjun && Rig(minjun) is { } r && r.handL) { for (int i = 0; i < 2; i++) { var b = Box(minjun, Vector3.zero, new Vector3(0.17f, 0.03f, 0.17f), 0xFF6B1A); b.position = Vector3.Lerp(r.handL.position, minjun.position + Vector3.up * 1f, 0.12f + i * 0.09f); b.rotation = r.handL.rotation; trays.Add(b); } }
                Sfx.I?.Play("tape", 0.25f);
                yield return new WaitForSeconds(1.0f);
                break;
            case "press-rewind": Turn(minjun, ShopIn + new Vector3(0, 0, -3)); Sfx.I?.Play("stick", 0.7f); yield return new WaitForSeconds(0.3f); Sfx.I?.Play("tape"); yield return new WaitForSeconds(1.4f); Sfx.I?.Music(true); break;

            case "lib-hanky": Bow(lib, 16); yield return new WaitForSeconds(0.7f); Bow(lib, 0); break;
            case "lib-bite": Bow(lib, 10); Sfx.I?.Play("step", 0.3f); yield return new WaitForSeconds(0.5f); Bow(lib, 20); yield return new WaitForSeconds(1.0f); Bow(lib, 0); break;
            case "hat-bread":
                if (cafe) { var h = Group(cafe, "Hat Bread", new Vector3(0, 0.86f, 0.42f)); Round(PrimitiveType.Cylinder, h, Vector3.zero, new Vector3(0.36f, 0.025f, 0.36f), 0xD9954E); Round(PrimitiveType.Sphere, h, new Vector3(0, 0.06f, 0), new Vector3(0.22f, 0.2f, 0.22f), 0xC07A3A); trays.Add(h); }
                yield return new WaitForSeconds(0.7f);
                break;
            case "coach-three": WaveBy(coach); for (int i = 0; i < 3; i++) { Bow(coach, 12); yield return new WaitForSeconds(0.2f); Bow(coach, 0); yield return new WaitForSeconds(0.18f); } break;

            case "gather": Sfx.I?.Music(false); yield return new WaitForSeconds(0.9f); break;
            case "ting-all":
                Sfx.I?.Play("ting");
                if (doorGlow) doorGlow.intensity = 6;
                foreach (var id in Four) Turn(Who(id), BakeDoor + new Vector3(0, 0, 0.3f));
                yield return new WaitForSeconds(1.3f);
                if (doorGlow) doorGlow.intensity = 2.5f;
                Turn(baker, FourAt(1) + Vector3.back); Turn(cafe, FourAt(0) + Vector3.back); Turn(lib, FourAt(3) + Vector3.back); Turn(coach, FourAt(2) + Vector3.back);
                yield return new WaitForSeconds(0.9f);
                break;
            case "all-look": foreach (var id in Four) Turn(Who(id), pc.transform.position + Vector3.back * 1.2f); yield return new WaitForSeconds(1.0f); break;
            case "reach":
                foreach (var id in Four) Bow(Who(id), 14);
                Bow(Hero, 14);
                yield return new WaitForSeconds(0.8f);
                foreach (var id in Four) Bow(Who(id), 0);
                Bow(Hero, 0);
                break;
            case "shake-heads":
                for (int i = 0; i < Four.Length; i++)
                {
                    var t = Who(Four[i]);
                    if (!t) continue;
                    var q = t.rotation;
                    for (float k = 0; k < 1; k += Time.deltaTime / 0.55f) { t.rotation = q * Quaternion.Euler(0, Mathf.Sin(k * Mathf.PI * 4) * 14, 0); yield return null; }
                    t.rotation = q;
                }
                break;
            case "drop-catch":
            {
                if (!coach) break;
                var b = Round(PrimitiveType.Sphere, Temp, coach.position + coach.forward * 0.5f + Vector3.up * 1.0f, new Vector3(0.2f, 0.13f, 0.2f), 0xC07A3A);
                Vector3 top = b.position;
                for (int n = 0; n < 2; n++)
                {
                    float low = n == 0 ? 0.55f : 0.93f;
                    for (float k = 0; k < 1; k += Time.deltaTime / 0.55f) { b.position = top + Vector3.down * (low * (n == 0 ? Mathf.Sin(k * Mathf.PI) : k * k)); Bow(coach, 26 * Mathf.Sin(k * Mathf.PI)); yield return null; }
                    Bow(coach, 0);
                }
                Sfx.I?.Play("step", 0.4f);
                break;
            }
            case "pack-bread": Turn(lib, new Vector3(-30, 0, -8)); yield return new WaitForSeconds(1.0f); Turn(lib, pc.transform.position + Vector3.back); Bow(lib, 14); yield return new WaitForSeconds(0.5f); Bow(lib, 0); break;
        }
    }
}
