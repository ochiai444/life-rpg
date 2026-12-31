// 초등 의뢰 「이름 없는 우산」 · 「짝짝이 팔찌」의 무대: 카페 앞 우산꽂이, 비둘기 양산, 노란 우산만 색이 있는 되감기, 실 세 가지.
// 이 시기의 되감기는 회색 밤 속에서 노란 우산 하나만 색이 있다. 든 사람이 누구인지는 말하지 않는다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxElementaryQuests = new()
    {
        ["우산꽂이에 우산이 셋"] = "three-umbrellas",
        ["은지가 오리 손잡이를"] = "hide-face",
        ["은지가 우산을 책장 뒤에"] = "hide-duck",
        ["할머니가 햇볕 아래에서"] = "pigeon-shade",
        ["미나가 말없이 빵집 처마"] = "under-eaves",
        ["팡. 우산 펴지는 소리와"] = "yellow-night",
        ["색이 있는 것은 하나뿐"] = "only-yellow",
        ["노란 우산이 작은 뭉치"] = "umbrella-leans",
        ["우산을 든 사람의 반대쪽"] = "shoulder-wet",
        ["우산 든 사람의 입이"] = "same-word",
        ["색이 돌아온다. 손에는"] = "yellow-back",
        ["미나가 마른 어깨를"] = "rub-shoulder",
        ["미나가 우산을 접다"] = "tilt-to-me",
        ["카페 창가. 살이 휜"] = "old-pang+card:old",

        ["서연이 무언가 그린"] = "sit-on-paper",
        ["매점 앞. 고양이가"] = "cat-yarn",
        ["운동회 때 쓴 하얀"] = "white-cord",
        ["풀고 보니 끈 끝에"] = "card:tag",
        ["할머니 주머니에서 주황"] = "card:yarn",
        ["할머니가 실을 제 손가락에"] = "snip",
        ["서연이 실 세 가닥을"] = "card:threads",
        ["서연이 분홍 포장지를"] = "pink-pack",
        ["파랑, 하양, 주황 팔찌"] = "card:bracelet",
        ["가방 안쪽에 « 와"] = "card:pair-bands",
    };

    /// <summary>카페 앞 (파라솔 사이) · 매점 앞 · 학교 울타리 앞</summary>
    public static readonly Vector3 CafeFront = new(45.2f, 0, 18.4f), KioskFront = new(17.0f, 0, 13.2f), FenceSpot = new(-2.6f, 0, 16.4f);

    const int Duck = 0xFFD23F, OldYellow = 0xF2C230;
    Transform oldUmbrella, holder, bundled, yellowAt, windowUmbrella, heldThing;

    /// <summary>접은 우산. 오리 손잡이(0) · 물방울무늬(1) · 살이 휜 노란 우산(2)</summary>
    static Transform Closed(Transform parent, Vector3 pos, int kind)
    {
        var u = Group(parent, "Closed Umbrella", pos);
        int c = kind == 0 ? 0x4DABF7 : kind == 1 ? 0xE8506A : OldYellow;
        Round(PrimitiveType.Cylinder, u, new Vector3(0, 0.3f, 0), new Vector3(0.12f, 0.26f, 0.12f), c);
        Round(PrimitiveType.Cylinder, u, new Vector3(0, 0.64f, 0), new Vector3(0.035f, 0.1f, 0.035f), 0x2A2F37);
        if (kind == 0)
        {
            Round(PrimitiveType.Sphere, u, new Vector3(0, 0.79f, 0), Vector3.one * 0.17f, Duck);
            Box(u, new Vector3(0, 0.78f, -0.11f), new Vector3(0.09f, 0.04f, 0.09f), 0xFF8A3A);
            foreach (int s in new[] { -1, 1 }) Box(u, new Vector3(s * 0.045f, 0.83f, -0.075f), Vector3.one * 0.022f, 0x1A1414);
        }
        if (kind == 1) for (int i = 0; i < 9; i++) Round(PrimitiveType.Sphere, u, Quaternion.Euler(0, i * 80, 0) * new Vector3(0, 0.12f + i * 0.045f, 0.055f), Vector3.one * 0.05f, 0xFFFFFF);
        if (kind == 2) Box(u, new Vector3(0.08f, 0.16f, 0), new Vector3(0.02f, 0.3f, 0.02f), 0x8D909A).localRotation = Quaternion.Euler(0, 0, -24);
        return u;
    }

    static Transform Pigeon(Transform parent, Vector3 pos, float yaw)
    {
        var p = Group(parent, "Pigeon", pos, yaw);
        Box(p, new Vector3(0, 0.07f, 0), new Vector3(0.13f, 0.12f, 0.22f), 0x9AA0AC);
        Box(p, new Vector3(0, 0.09f, -0.14f), new Vector3(0.09f, 0.04f, 0.12f), 0x7A808C);
        Box(p, new Vector3(0, 0.15f, 0.09f), new Vector3(0.08f, 0.08f, 0.08f), 0x5D7A78);
        Box(p, new Vector3(0, 0.145f, 0.145f), new Vector3(0.025f, 0.02f, 0.04f), 0xE8A33A);
        return p;
    }

    /// <summary>「이름 없는 우산」을 끝낸 뒤 카페 창가에 놓인 노란 우산</summary>
    public void WindowUmbrella(bool on)
    {
        if (on == windowUmbrella) return;
        if (!on) { Destroy(windowUmbrella.gameObject); windowUmbrella = null; return; }
        windowUmbrella = Umbrella(transform, new Vector3(42.2f, 0.42f, 22.6f), 0, OldYellow);
        windowUmbrella.rotation = Quaternion.Euler(-62, 18, 0);
    }

    public bool StandElementaryQuest(string story, string step, PlayerController player)
    {
        if (story == "elementary-q1")
        {
            if (step is "duck" or "dots") return false;
            var cafe = Borrow("cafe");
            if (step == "find")
            {
                player.Teleport(CafeFront + new Vector3(-1.0f, 0.1f, 0));
                Put(cafe, CafeFront + new Vector3(0.9f, 0, 0), CafeFront + new Vector3(-1, 0, -0.4f));
                Turn(player.transform, CafeFront + new Vector3(0.9f, 0, 0));
                var stand = Group(Temp, "Umbrella Stand", CafeFront + new Vector3(-0.05f, 0, 0.25f));
                Round(PrimitiveType.Cylinder, stand, new Vector3(0, 0.2f, 0), new Vector3(0.56f, 0.2f, 0.4f), 0x4B4E5E);
                for (int i = 0; i < 3; i++) Closed(stand, new Vector3(-0.18f + i * 0.18f, 0.16f, 0), i).localRotation = Quaternion.Euler(0, 0, 10 - i * 10);
                Frame(CafeFront + new Vector3(0, 1.45f, -5.0f), CafeFront + new Vector3(0, 0.4f, 0), 34);
                return true;
            }
            GlassDoor();
            player.Teleport(BakeDoor + new Vector3(0.1f, 0.1f, -1.0f));
            Put(cafe, BakeDoor + new Vector3(1.8f, 0, -1.0f), player.transform.position);
            Turn(player.transform, BakeDoor + new Vector3(1.8f, 0, -1.0f));
            if (cafe) { cafe.gameObject.SetActive(true); heldThing = Closed(cafe, new Vector3(0.28f, 0.2f, 0.26f), 2); trays.Add(heldThing); }
            FrameDoor();
            return true;
        }
        if (story != "elementary-q2") return false;
        if (step == "cat")
        {
            player.Teleport(KioskFront + new Vector3(-0.95f, 0.1f, 0));
            Turn(player.transform, KioskFront);
            CatOnYarn(KioskFront + new Vector3(0.45f, 0, 0));
            Frame(KioskFront + new Vector3(-0.1f, 1.3f, -4.2f), KioskFront + new Vector3(-0.1f, 0.3f, 0), 34);
            return true;
        }
        if (step == "fence")
        {
            player.Teleport(FenceSpot + new Vector3(-0.75f, 0.1f, -0.75f));
            Turn(player.transform, FenceSpot + new Vector3(0.3f, 0, 0));
            var f = Group(Temp, "School Fence", FenceSpot);
            for (int i = 0; i < 7; i++) Box(f, new Vector3(-1.5f + i * 0.5f, 0.45f, 0), new Vector3(0.12f, 0.9f, 0.06f), 0xF4F1E8);
            foreach (float y in new[] { 0.3f, 0.68f }) Box(f, new Vector3(0, y, 0.05f), new Vector3(3.3f, 0.08f, 0.04f), 0xE6E0D0);
            Box(f, new Vector3(0.5f, 0.68f, -0.07f), new Vector3(0.15f, 0.15f, 0.09f), 0xFFFFFF);
            heldThing = Box(f, new Vector3(0.66f, 0.47f, -0.08f), new Vector3(0.045f, 0.42f, 0.03f), 0xFFFFFF);
            Box(f, new Vector3(0.7f, 0.24f, -0.08f), new Vector3(0.2f, 0.13f, 0.02f), 0xFFD23F);
            Frame(FenceSpot + new Vector3(0.05f, 1.35f, -4.6f), FenceSpot + new Vector3(0.05f, 0.35f, 0), 34);
            return true;
        }
        return false;
    }

    void CatOnYarn(Vector3 at)
    {
        Round(PrimitiveType.Sphere, Temp, at + new Vector3(-0.33f, 0.13f, -0.05f), Vector3.one * 0.27f, 0x3D7BFF);
        Box(Temp, at + new Vector3(-0.6f, 0.012f, -0.25f), new Vector3(0.5f, 0.02f, 0.025f), 0x3D7BFF).localRotation = Quaternion.Euler(0, 24, 0);
        var c = Group(Temp, "Sleeping Cat", at);
        Round(PrimitiveType.Sphere, c, new Vector3(0.12f, 0.15f, 0), new Vector3(0.72f, 0.32f, 0.42f), 0xF2A65A);
        var head = Group(c, "Head", new Vector3(-0.28f, 0.27f, -0.03f));
        Box(head, Vector3.zero, new Vector3(0.28f, 0.23f, 0.25f), 0xF2A65A);
        foreach (int s in new[] { -1, 1 })
        {
            Box(head, new Vector3(s * 0.09f, 0.15f, 0), new Vector3(0.07f, 0.09f, 0.05f), 0xF2A65A);
            Box(head, new Vector3(s * 0.06f, 0.0f, -0.128f), new Vector3(0.06f, 0.012f, 0.01f), 0x1A1414);   // 감은 눈
        }
        Box(c, new Vector3(0.42f, 0.09f, -0.16f), new Vector3(0.4f, 0.07f, 0.07f), 0xE08F42).localRotation = Quaternion.Euler(0, 28, 0);
        for (int i = 0; i < 3; i++) Box(c, new Vector3(0.02f + i * 0.13f, 0.305f, 0), new Vector3(0.05f, 0.02f, 0.26f), 0xE08F42);
    }

    IEnumerator PlayElementaryQuests(string fx)
    {
        var cafe = Who("cafe"); var grandma = Who("grandma"); var lib = Who("librarian");
        switch (fx)
        {
            case "three-umbrellas": WaveBy(cafe); yield return new WaitForSeconds(0.6f); break;
            case "hide-face":
                if (!lib) break;
                heldThing = Closed(lib, new Vector3(0.36f, 0.2f, 0.2f), 0); trays.Add(heldThing);
                book = Box(lib, new Vector3(0, 1.32f, 0.42f), new Vector3(0.44f, 0.34f, 0.07f), 0x3D5BD0); trays.Add(book);
                yield return new WaitForSeconds(0.8f);
                break;
            case "hide-duck":
                if (book) Destroy(book.gameObject);
                if (heldThing) heldThing.localPosition = new Vector3(0.3f, 0.12f, -0.3f);
                Bow(lib, 14); yield return new WaitForSeconds(0.8f); Bow(lib, 0);
                break;
            case "pigeon-shade":
                if (!grandma) break;
                for (int i = 0; i < 4; i++) Pigeon(Temp, grandma.position + grandma.forward * (0.55f + i % 2 * 0.28f) + grandma.right * (i * 0.24f - 0.36f), i * 70);
                Bow(grandma, 16);
                yield return new WaitForSeconds(0.7f);
                break;
            case "under-eaves": Turn(cafe, BakeDoor + new Vector3(1.8f, 0, -6)); yield return new WaitForSeconds(0.8f); Turn(cafe, pc.transform.position); break;

            case "yellow-night":
                Sfx.I?.Play("tape");
                yield return new WaitForSeconds(0.3f);
                Sfx.I?.Play("pang");
                Sfx.I?.Music(false);
                grayGoal = 1;
                TimeOfDay?.Invoke(2);
                Fill(0);
                Rain(0.8f);
                if (cafe) cafe.gameObject.SetActive(false);
                if (Who("baker")) Who("baker").gameObject.SetActive(false);   // 그날 밤에 없던 사람
                pc.Teleport(BakeDoor + new Vector3(2.6f, 0.1f, -1.3f));
                Turn(pc.transform, BakeDoor);
                Frame(BakeDoor + new Vector3(0.75f, 1.35f, -7.2f), BakeDoor + new Vector3(0.7f, 0.95f, 0), 36);
                if (doorGlow) doorGlow.intensity = 0.8f;
                bundled = Silhouette("mom", BakeDoor + new Vector3(-0.45f, 0, -0.95f), BakeDoor + new Vector3(3, 0, -1.0f), 1.06f);
                if (bundled) Swaddle(bundled, new Vector3(0, 0.72f, 0.36f), 0x2A2A2E, 0x2A2A2E);
                holder = Silhouette("cafe", BakeDoor + new Vector3(0.95f, 0, -0.95f), BakeDoor + new Vector3(-1, 0, -0.95f), 1.06f);
                if (holder)
                {
                    Box(holder, new Vector3(-0.42f, 0.42f, 0), new Vector3(0.14f, 0.34f, 0.42f), 0x0A0A0C);   // 회사 가방
                    oldUmbrella = Umbrella(holder, new Vector3(0.05f, 0.95f, 0.3f), 0, OldYellow);
                    foreach (var r in oldUmbrella.GetComponentsInChildren<Renderer>()) if (r.transform.localScale.x > 0.2f) r.sharedMaterial = Glow(OldYellow, 0.7f);
                }
                yield return new WaitForSeconds(0.8f);
                break;
            case "only-yellow": yellowAt = oldUmbrella; Sfx.I?.Play("ting", 0.3f); yield return new WaitForSeconds(0.7f); break;
            case "umbrella-leans":
                for (int n = 0; n < 2; n++)
                    for (float k = 0; k < 1 && oldUmbrella; k += Time.deltaTime / 0.9f) { oldUmbrella.localRotation = Quaternion.Euler(Mathf.Lerp(n * 11, n * 11 + 14, k), 0, 0); yield return null; }
                break;
            case "shoulder-wet":
                if (holder) for (int i = 0; i < 12; i++) { var d = Lit(Box(holder, new Vector3(-0.2f + i % 4 * 0.13f, 1.02f - i / 4 * 0.14f, -0.24f), new Vector3(0.025f, 0.07f, 0.02f), 0xDDEEFF), 0xDDEEFF, 0.8f); d.localRotation = Quaternion.identity; }
                yield return new WaitForSeconds(0.7f);
                break;
            case "same-word":
                for (int i = 0; i < 3; i++) { Bow(holder, 12); yield return new WaitForSeconds(0.28f); Bow(holder, 0); yield return new WaitForSeconds(0.24f); }
                break;
            case "yellow-back":
                yellowAt = null;
                foreach (var id in new[] { "yellow", "yellow-l", "yellow-r" }) View.LightOff(id);
                if (Who("baker")) Who("baker").gameObject.SetActive(true);
                if (holder) Destroy(holder.gameObject);
                if (bundled) Destroy(bundled.gameObject);
                Rain(0);
                grayGoal = 0;
                TimeOfDay?.Invoke(0);
                if (cafe) cafe.gameObject.SetActive(true);
                if (doorGlow) doorGlow.intensity = 2.5f;
                if (heldThing) heldThing.gameObject.SetActive(false);
                pc.Teleport(BakeDoor + new Vector3(0.1f, 0.1f, -1.0f));
                Turn(pc.transform, cafe ? cafe.position : BakeDoor);
                if (Hero) trays.Add(Closed(Hero, new Vector3(0.3f, 0.1f, 0.2f), 2));
                FrameDoor();
                yield return new WaitForSeconds(0.9f);
                break;
            case "rub-shoulder": Bow(cafe, 14); yield return new WaitForSeconds(1.0f); Bow(cafe, 0); break;
            case "tilt-to-me":
                if (!cafe) break;
                if (heldThing) heldThing.gameObject.SetActive(false);
                oldUmbrella = Umbrella(cafe, new Vector3(0.05f, 0.95f, 0.3f), 0, OldYellow);
                trays.Add(oldUmbrella);
                Sfx.I?.Play("pang", 0.6f);
                Frame(BakeDoor + new Vector3(0.95f, 1.35f, -7.0f), BakeDoor + new Vector3(0.95f, 0.9f, 0), 36);
                for (float k = 0; k < 1 && oldUmbrella; k += Time.deltaTime / 1.1f) { oldUmbrella.localRotation = Quaternion.Euler(20 * k, 0, 0); yield return null; }
                break;
            case "old-pang": Sfx.I?.Play("pang"); break;

            case "sit-on-paper":
                Box(Temp, minjun.position + minjun.forward * 0.12f + Vector3.up * 0.012f, new Vector3(0.5f, 0.012f, 0.42f), 0xFF8FB0).rotation = minjun.rotation;
                Sit(minjun, true);
                Sfx.I?.Play("step", 0.5f);
                yield return new WaitForSeconds(0.6f);
                break;
            case "cat-yarn": Bow(Hero, 16); yield return new WaitForSeconds(0.5f); break;
            case "white-cord":
                for (float k = 0; k < 1; k += Time.deltaTime / 1.6f) { if (heldThing) heldThing.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * 14) * 14); yield return null; }
                break;
            case "snip": Sfx.I?.Play("snap", 0.4f); Bow(grandma, 14); yield return new WaitForSeconds(0.7f); Bow(grandma, 0); break;
            case "pink-pack":
                heldThing = Group(minjun, "Pink Pack", new Vector3(0, 0.66f, 0.38f));
                Box(heldThing, Vector3.zero, new Vector3(0.32f, 0.13f, 0.24f), 0xFF6FA8);
                Box(heldThing, Vector3.zero, new Vector3(0.05f, 0.14f, 0.25f), 0xFFE3EF);
                trays.Add(heldThing);
                yield return new WaitForSeconds(0.5f);
                break;
            default: yield return PlayMiddleQuests(fx); break;
        }
    }

    void LateQuests()
    {
        if (!yellowAt) return;
        // 화면이 흑백이라 우산의 색은 빛으로 얹는다. 우산 폭만큼 세 개
        var top = yellowAt.position + yellowAt.up * 1.08f;
        var c = new Color(1f, 0.78f, 0.12f);
        View.LightAt("yellow", top, 300, c, 0.8f);
        View.LightAt("yellow-l", top - yellowAt.forward * 0.42f, 230, c, 0.7f);
        View.LightAt("yellow-r", top + yellowAt.forward * 0.42f, 230, c, 0.7f);
    }

    void EndQuests()
    {
        yellowAt = holder = bundled = oldUmbrella = heldThing = null;
        foreach (var id in new[] { "baker", "cafe" }) { var t = Who(id); if (t) t.gameObject.SetActive(true); }   // 되감기 동안 숨긴 주민
    }

    /// <summary>다음 시기의 의뢰 (아직 없다)</summary>
    IEnumerator PlayMiddleQuests(string fx) { yield break; }
}
