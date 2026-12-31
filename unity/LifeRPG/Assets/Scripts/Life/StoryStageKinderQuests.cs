// 유치원 의뢰 「새벽 네 시의 냄새」 · 「공룡 스티커 수색대」의 무대: 빵집 유리문과 두 그림자, 놀이터 · 연못 · 할머니 앞.
// 이 시기의 되감기는 까만 그림자만 보인다. 누구인지는 말하지 않는다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxKinderQuests = new()
    {
        ["김 사장님이 크게 하품하다가"] = "yawn",
        ["진열창 불빛. 주인공이"] = "nose-glass",
        ["콧김이 닿은 자리에"] = "fog",
        ["김 사장님이 볼을 빵빵하게"] = "puff-cheeks",
        ["땡. 오븐 종소리"] = "oven-ting",
        ["주인공이 유리문에서 떨어져"] = "clutch",
        ["김 사장님이 오븐에서 낡은"] = "card:bell",
        ["종이 소매 속 밴드에"] = "band-blink+card:band",
        ["거리가 캄캄해지고 유리문만"] = "only-glass",
        ["유리문 안쪽에 커다란"] = "big-shadow",
        ["유리문 바깥에도 그림자가"] = "small-shadow",
        ["땡. 큰 그림자가 문을"] = "shadow-opens",
        ["큰 그림자가 수건을"] = "shadow-towel",
        ["빗소리가 멀어지고 색이"] = "glass-back",
        ["종을 닦던 손이 멈춘다"] = "hand-still",
        ["빵 봉지가 따뜻하다"] = "card:bag",
        ["땡. 김 사장님이 종을 행주로"] = "bell-again+card:bell",
        ["민준이 주머니를 뒤집는다"] = "pockets",
        ["미끄럼틀 밑에 초록 꼬리가"] = "card:sticker-green",
        ["민준이 스티커의 모래를"] = "sand-blow",
        ["연못가 돌에 파란 공룡이"] = "card:sticker-blue",
        ["할머니 손등에 뿔 세 개짜리"] = "card:sticker-horn",
        ["내민 손의 소매가 올라가"] = "sleeve-up+card:band",
        ["할머니가 밴드의 접힌"] = "thumb",
        ["민준이 스티커 세 장을"] = "card:stickers",
        ["작은 상자 뚜껑에 스티커를"] = "press-lid+card:dino-box",
    };

    /// <summary>미끄럼틀과 그네 사이 앞 · 연못 북쪽 가장자리</summary>
    public static readonly Vector3 Playground = new(-26.2f, 0, 20.5f), Pond = new(-43.0f, 0, -8.6f);

    Transform fogSpot, shadowBig, shadowSmall;

    /// <summary>빵집 유리문 하나만 (가게 안은 짓지 않는다)</summary>
    void GlassDoor()
    {
        if (doorLeaf) return;
        Lit(Box(Temp, BakeDoor + new Vector3(0, 1.05f, 0.1f), new Vector3(1.1f, 2.05f, 0.04f), 0xFFD9A0), 0xFFD9A0, 1.3f);
        foreach (int s in new[] { -1, 1 }) Box(Temp, BakeDoor + new Vector3(s * 0.6f, 1.08f, 0.06f), new Vector3(0.1f, 2.16f, 0.16f), 0x5A3928);
        Box(Temp, BakeDoor + new Vector3(0, 2.18f, 0.06f), new Vector3(1.3f, 0.1f, 0.16f), 0x5A3928);
        doorLeaf = Group(Temp, "Bakery Door", BakeDoor + new Vector3(-0.54f, 0, 0));
        foreach (float x in new[] { 0.05f, 1.03f }) Box(doorLeaf, new Vector3(x, 1.05f, 0), new Vector3(0.09f, 2.05f, 0.06f), 0x8A4A30);
        foreach (float y in new[] { 0.09f, 2.03f }) Box(doorLeaf, new Vector3(0.54f, y, 0), new Vector3(1.06f, 0.12f, 0.06f), 0x8A4A30);
        Lit(Box(doorLeaf, new Vector3(0.54f, 1.05f, 0.01f), new Vector3(0.94f, 1.86f, 0.02f), 0xFFC98A), 0xFFC98A, 0.75f);
        Round(PrimitiveType.Sphere, doorLeaf, new Vector3(0.94f, 0.95f, -0.06f), Vector3.one * 0.08f, 0xFFD23F);
        doorGlow = Group(Temp, "Door Glow", BakeDoor + new Vector3(0, 1.5f, -1.3f)).gameObject.AddComponent<Light>();
        doorGlow.type = LightType.Point; doorGlow.range = 6; doorGlow.intensity = 2.5f; doorGlow.color = Palette.Hex(0xFFC98A);
    }

    void FrameDoor() => Frame(BakeDoor + new Vector3(0.75f, 1.35f, -5.2f), BakeDoor + new Vector3(0.55f, 0.35f, 0), 34);

    public bool StandKinderQuest(string story, string step, PlayerController player)
    {
        if (story == "kinder-q1")
        {
            if (step == "ask") return false;   // 빵집 앞에서 마주 서기
            GlassDoor();
            var baker = Borrow("baker");
            Put(baker, BakeDoor + new Vector3(1.75f, 0, -0.85f), BakeDoor + new Vector3(0, 0, -1.2f));
            player.Teleport(BakeDoor + new Vector3(-0.15f, 0.1f, -0.85f));
            player.transform.rotation = Quaternion.LookRotation(step == "wait" ? Vector3.forward : Vector3.right);
            if (step == "glass")
            {
                if (baker) baker.gameObject.SetActive(false);
                player.Teleport(BakeDoor + new Vector3(1.75f, 0.1f, -1.3f));
                Turn(player.transform, BakeDoor);
                if (minjun) Rewind(true);
                if (ghostMinjun) { Destroy(ghostMinjun.gameObject); ghostMinjun = null; }
            }
            else if (baker) baker.gameObject.SetActive(true);
            FrameDoor();
            return true;
        }
        if (story != "kinder-q2" || step == "lost") return false;
        if (step == "bench")
        {
            var g = Borrow("grandma");
            if (!g) return false;
            var at = g.position;
            player.Teleport(at + new Vector3(-1.45f, 0.1f, -0.25f));
            Turn(player.transform, at);
            Put(g, at, at + new Vector3(-1.45f, 0, -0.5f));
            Put(minjun, at + new Vector3(-2.45f, 0, -0.1f), at);
            Frame(at + new Vector3(-1.1f, 1.45f, -5.0f), at + new Vector3(-1.1f, 0.4f, 0), 34);
            return true;
        }
        var spot = step == "pond" ? Pond : Playground;
        player.Teleport(spot + new Vector3(-0.7f, 0.1f, 0));
        Put(minjun, spot + new Vector3(0.7f, 0, 0), spot + new Vector3(-0.7f, 0, 0));
        Turn(player.transform, spot + new Vector3(0.7f, 0, 0));
        if (step == "share")
        {
            Round(PrimitiveType.Sphere, Temp, spot + new Vector3(0, 0.1f, -0.1f), new Vector3(0.75f, 0.42f, 0.6f), 0x8D909A);
            for (int i = 0; i < 3; i++) Sticker3(spot + new Vector3(-0.17f + i * 0.17f, 0.315f, -0.14f), new[] { 0x4FBF6A, 0x4DABF7, 0xFF8A3A }[i]);
        }
        Frame(spot + new Vector3(0, step == "pond" ? 1.7f : 1.4f, step == "pond" ? -5.2f : -4.3f), spot + new Vector3(0, 0.35f, 0), step == "pond" ? 34 : 40);
        return true;
    }

    void Sticker3(Vector3 at, int color)
    {
        Box(Temp, at, new Vector3(0.13f, 0.015f, 0.1f), color);
        Box(Temp, at + new Vector3(0.05f, 0.002f, 0.05f), new Vector3(0.05f, 0.015f, 0.07f), color);
    }

    /// <summary>작은 알갱이가 from 에서 to 로 날아간다 (모래 · 밀가루 · 녹가루)</summary>
    IEnumerator Puff(Vector3 from, Vector3 to, int color, int n = 14)
    {
        var bits = new List<(Transform t, Vector3 to)>();
        for (int i = 0; i < n; i++) bits.Add((Box(Temp, from, Vector3.one * Random.Range(0.02f, 0.05f), color), to + Random.insideUnitSphere * 0.3f));
        for (float k = 0; k < 1; k += Time.deltaTime / 0.6f)
        {
            foreach (var (t, end) in bits) if (t) t.position = Vector3.Lerp(from, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
            yield return null;
        }
        foreach (var (t, _) in bits) if (t) Destroy(t.gameObject);
    }

    /// <summary>까만 그림자 사람 (장면이 끝나면 사라진다)</summary>
    Transform Silhouette(string figure, Vector3 pos, Vector3 look, float scale)
    {
        var prefab = Resources.Load<GameObject>("Life/Figures/npc-" + figure);
        if (!prefab) return null;
        var g = Instantiate(prefab, Temp).transform;
        g.localScale = Vector3.one * scale;
        Put(g, pos, look);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            var ms = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = Mat(0x050507);
            r.sharedMaterials = ms;
        }
        return g;
    }

    IEnumerator PlayQuests(string fx)
    {
        var baker = Who("baker");
        switch (fx)
        {
            case "yawn": Bow(baker, -16); yield return new WaitForSeconds(0.9f); Bow(baker, 14); yield return new WaitForSeconds(0.4f); Bow(baker, 0); break;
            case "nose-glass": Bow(Hero, 8); yield return new WaitForSeconds(0.5f); break;
            case "fog":
                Bow(Hero, 0);
                fogSpot = Lit(Round(PrimitiveType.Cylinder, doorLeaf, new Vector3(0.62f, 0.82f, -0.02f), new Vector3(0.02f, 0.006f, 0.02f), 0xFFFFFF), 0xFFFFFF, 0.9f);
                fogSpot.localRotation = Quaternion.Euler(90, 0, 0);
                for (float k = 0; k < 1; k += Time.deltaTime / 0.8f) { fogSpot.localScale = new Vector3(0.36f * k, 0.006f, 0.3f * k); yield return null; }
                break;
            case "puff-cheeks":
                Turn(pc.transform, baker ? baker.position : BakeDoor);
                for (float k = 0; k < 1; k += Time.deltaTime / 1.4f)
                {
                    float s = 1 + Mathf.Sin(k * Mathf.PI) * 0.16f;
                    foreach (var t in new[] { baker, Hero }) if (Rig(t)) Rig(t).head.localScale = new Vector3(s, 1, s);
                    yield return null;
                }
                foreach (var t in new[] { baker, Hero }) if (Rig(t)) Rig(t).head.localScale = Vector3.one;
                break;
            case "oven-ting":
                Sfx.I?.Play("ting");
                Sfx.I?.Music(false);
                if (doorGlow) for (float k = 0; k < 1; k += Time.deltaTime / 0.6f) { doorGlow.intensity = 2.5f + Mathf.Sin(k * Mathf.PI) * 5; yield return null; }
                break;
            case "clutch":
                pc.Teleport(BakeDoor + new Vector3(-0.15f, 0.1f, -1.35f));
                Turn(pc.transform, BakeDoor + new Vector3(0.3f, 0, 0));
                Bow(Hero, 22);
                yield return new WaitForSeconds(0.6f);
                Bow(Hero, 0);
                break;
            case "band-blink": Sfx.I?.Play("tape"); Sfx.I?.Music(false); View.Dark(0.55f, 0.6f); yield return new WaitForSeconds(0.6f); View.Dark(0, 0.6f); break;
            case "only-glass":
                Rain(0.8f);
                Fill(0);
                if (doorGlow) doorGlow.intensity = 0.8f;   // 유리문 자체가 밝다. 사람은 까맣게
                Frame(BakeDoor + new Vector3(0.1f, 1.35f, -5.8f), BakeDoor + new Vector3(0.0f, 0.4f, 0), 34);
                yield return new WaitForSeconds(0.9f);
                break;
            case "big-shadow":
                shadowBig = Silhouette("baker", BakeDoor + new Vector3(0.05f, 0, -0.12f), BakeDoor + new Vector3(0, 0, -3), 1.12f);
                yield return new WaitForSeconds(0.6f);
                break;
            case "small-shadow":
                shadowSmall = Silhouette("mom", BakeDoor + new Vector3(-3.4f, 0, -1.4f), BakeDoor, 1.06f);
                if (shadowSmall) Swaddle(shadowSmall, new Vector3(0, 0.72f, 0.36f), 0x050507, 0x050507);
                yield return Go(shadowSmall, BakeDoor + new Vector3(-1.05f, 0, -1.25f), 1.9f);
                Turn(shadowSmall, BakeDoor);
                break;
            case "shadow-opens":
                Sfx.I?.Play("ting");
                Turn(shadowBig, shadowSmall ? shadowSmall.position : BakeDoor);
                for (float k = 0; k < 1; k += Time.deltaTime / 0.9f) { if (doorLeaf) doorLeaf.localRotation = Quaternion.Euler(0, 100 * Mathf.SmoothStep(0, 1, k), 0); yield return null; }
                yield return Go(shadowBig, BakeDoor + new Vector3(-0.2f, 0, -0.85f), 1.2f);
                Turn(shadowBig, shadowSmall ? shadowSmall.position : BakeDoor);
                break;
            case "shadow-towel":
                if (shadowBig) { var cloth = Lit(Box(shadowBig, new Vector3(0, 0.78f, 0.42f), new Vector3(0.42f, 0.3f, 0.05f), 0xF4F1E8), 0xF4F1E8, 0.4f); cloth.localRotation = Quaternion.Euler(25, 0, 0); }
                Bow(shadowBig, 24);
                yield return new WaitForSeconds(0.9f);
                break;
            case "glass-back":
                if (shadowBig) Destroy(shadowBig.gameObject);
                if (shadowSmall) Destroy(shadowSmall.gameObject);
                Rain(0);
                Rewind(false);
                TimeOfDay?.Invoke(0);
                if (doorLeaf) doorLeaf.localRotation = Quaternion.identity;
                if (doorGlow) doorGlow.intensity = 2.5f;
                if (baker) baker.gameObject.SetActive(true);
                pc.Teleport(BakeDoor + new Vector3(-0.15f, 0.1f, -0.85f));
                Turn(pc.transform, BakeDoor);
                FrameDoor();
                fogSpot = Lit(Round(PrimitiveType.Cylinder, doorLeaf, new Vector3(0.74f, 1.1f, -0.02f), new Vector3(0.34f, 0.006f, 0.28f), 0xFFFFFF), 0xFFFFFF, 0.9f);
                fogSpot.localRotation = Quaternion.Euler(90, 0, 0);
                yield return new WaitForSeconds(0.9f);
                break;
            case "hand-still": Bow(baker, 20); yield return new WaitForSeconds(1.2f); Bow(baker, 0); break;
            case "bell-again": Sfx.I?.Play("ting"); break;

            case "pockets":
                Bow(minjun, 26);
                Round(PrimitiveType.Sphere, Temp, minjun.position + minjun.forward * 0.45f + Vector3.up * 0.05f, new Vector3(0.13f, 0.09f, 0.12f), 0x8D909A);
                yield return Puff(minjun.position + Vector3.up * 0.5f, minjun.position + minjun.forward * 0.4f + Vector3.up * 0.1f, 0xD8D4C8, 10);
                Bow(minjun, 0);
                break;
            case "sand-blow":
                Bow(minjun, 12);
                Sfx.I?.Play("blow", 0.5f);
                yield return Puff(minjun.position + new Vector3(-0.35f, 0.95f, 0), pc.transform.position + Vector3.up * 0.75f, 0xE0C084, 22);
                Bow(minjun, 0);
                Bow(Hero, -14);
                yield return new WaitForSeconds(0.3f);
                Bow(Hero, 0);
                break;
            case "sleeve-up": pc.Wave(); yield return new WaitForSeconds(0.7f); break;
            case "thumb": Bow(Who("grandma"), 20); yield return new WaitForSeconds(1.3f); Bow(Who("grandma"), 0); break;
            case "press-lid": Bow(minjun, 20); Bow(Hero, 20); Sfx.I?.Play("stick", 0.5f); yield return new WaitForSeconds(0.6f); Bow(minjun, 0); Bow(Hero, 0); break;
            default: yield return PlayElementaryQuests(fx); break;
        }
    }

    /// <summary>다음 시기의 의뢰 (아직 없다)</summary>
    IEnumerator PlayElementaryQuests(string fx) { yield break; }
}
