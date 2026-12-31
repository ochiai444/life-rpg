// 초등 메인 「끊어진 밴드」의 무대: 광장의 생일상(상자를 쌓은 상 · 기운 케이크), 색이 하나씩 켜지는 되감기, 공원 할머니, 학교 앞, 졸업식 저녁.
// 이 시기의 되감기는 회색 사람들 속에서 주황 실과 분홍 포장지만 색이 있다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxElementary = new()
    {
        ["후! 촛불이 꺼지고"] = "blow",
        ["서연의 눈이 주인공 가방에"] = "card:band",
        ["주인공이 밴드를 건넨다"] = "hand-over",
        ["뚝. 주황 실이 끊어진다"] = "snap+card:snap",
        ["서연이 물러서며 분홍"] = "step-back",
        ["모두 돌아간 광장. 저녁"] = "!|모두 돌아간 저녁 광장. 누운 케이크만 남아 있다",
        ["끊어진 « 를 쥔다"] = "card:snap+gray",
        ["누운 케이크가 일어선다"] = "cake-up",
        ["끊어진 실이 이어진다"] = "thread",
        ["주황색을 따라간다"] = "hold:thread:3.4",
        ["건네기 전의 나. 해진"] = "fray+card:fray",
        ["색이 하나 더 켜진다"] = "pink",
        ["색이 모두 돌아온다"] = "color-back",
        ["할머니 신발 위에 비둘기"] = "pigeon",
        ["주머니에서 주황 실이"] = "card:yarn",
        ["접힌 곳이 한 번 펴진다"] = "card:unfold",
        ["비둘기가 깨어 발에서"] = "pigeon-go",
        ["일기장. 어제 칸에는 '망쳤어'"] = "card:diary",
        ["길어진 밴드를 가방"] = "card:long",
        ["학교 앞. 서연이 신발 끈을"] = "tie",
        ["둘이 끈 풀린 신발로"] = "run-both",
        ["졸업식 저녁. 서연이"] = "bouquet",
        ["서연이 카드를 내민다"] = "card:forward",
        ["서연이 뛰어가다 돌아서서"] = "run-off",
    };

    /// <summary>생일상 앞: 주인공(왼쪽) · 상 · 서연(오른쪽, 늘 서 있는 친구 자리)</summary>
    public static readonly Vector3 PartyHero = new(5.2f, 0.1f, -10.4f), PartyFriend = new(7.6f, 0, -10.4f), PartyTable = new(6.4f, 0.03f, -9.6f);
    /// <summary>다음 날 학교 앞에서 서연이 신발 끈을 묶는 자리</summary>
    public static readonly Vector3 SchoolFriend = new(3.6f, 0, 15.2f);

    Transform cake, flame, wrap;
    readonly List<Transform> past = new();
    Transform pigeon;
    HeroRig threadA, threadB;   // 실이 이어진 두 손 (서연 → 나)
    float threadGrow;

    /// <summary>생일상을 차린다. lying 이면 케이크가 누워 있다</summary>
    public void DressParty(bool lying)
    {
        Dress("party", root =>
        {
            var t = Group(root, "Birthday Table", PartyTable, 4);
            void Crate(float x, float y, float z, float w, int c) { Box(t, new Vector3(x, y, z), new Vector3(w, 0.32f, 0.62f), c); Box(t, new Vector3(x, y, z - 0.315f), new Vector3(w * 0.9f, 0.05f, 0.012f), 0x6B4A32); }
            Crate(-0.34f, 0.16f, 0, 0.64f, 0xB98A58); Crate(0.34f, 0.16f, 0.02f, 0.64f, 0xA47148);
            Crate(-0.32f, 0.48f, 0.02f, 0.62f, 0xA47148); Crate(0.33f, 0.48f, 0, 0.64f, 0xB98A58);
            Box(t, new Vector3(0, 0.655f, 0), new Vector3(1.46f, 0.03f, 0.78f), 0xFFF1DC);
            Box(t, new Vector3(0, 0.6f, -0.39f), new Vector3(1.46f, 0.12f, 0.012f), 0xFF8FB0);
            foreach (var (x, c) in new[] { (-0.52f, 0x3D7BFF), (0.55f, 0xFFD23F) }) Round(PrimitiveType.Cylinder, t, new Vector3(x, 0.74f, -0.1f), new Vector3(0.12f, 0.07f, 0.12f), c);
            cake = Group(t, "Cake", new Vector3(0, 0.67f, 0));
            Round(PrimitiveType.Cylinder, cake, new Vector3(0, 0.11f, 0), new Vector3(0.46f, 0.11f, 0.46f), 0xFFF6EC);
            Round(PrimitiveType.Cylinder, cake, new Vector3(0, 0.225f, 0), new Vector3(0.47f, 0.02f, 0.47f), 0xFF8FB0);
            for (int i = 0; i < 6; i++) Round(PrimitiveType.Sphere, cake, Quaternion.Euler(0, i * 60, 0) * new Vector3(0, 0.27f, 0.17f), Vector3.one * 0.075f, 0xE8343A);
            Round(PrimitiveType.Cylinder, cake, new Vector3(0, 0.33f, 0), new Vector3(0.03f, 0.09f, 0.03f), 0x74C0FC);
            flame = Lit(Round(PrimitiveType.Sphere, cake, new Vector3(0, 0.46f, 0), new Vector3(0.045f, 0.08f, 0.045f), 0xFFB02E), 0xFFB02E, 4);
            wrap = Group(root, "Pink Wrap", PartyTable + new Vector3(0.95f, 0, -0.25f), 20);
            Box(wrap, new Vector3(0, 0.07f, 0), new Vector3(0.3f, 0.14f, 0.22f), 0xFF6FA8);
            Box(wrap, new Vector3(0, 0.075f, 0), new Vector3(0.05f, 0.15f, 0.23f), 0xFFE3EF);
            // 줄에 단 삼각 깃발 대신 작은 네모 장식
            for (int i = 0; i < 9; i++) Box(t, new Vector3(-0.72f + i * 0.18f, 0.55f - Mathf.Abs(i - 4) * -0.008f, -0.4f), new Vector3(0.08f, 0.08f, 0.01f), Colors[i % 5]);
        });
        SetCake(lying ? 1 : 0);
    }

    /// <summary>0 기울어 선 케이크, 1 옆으로 누운 케이크</summary>
    void SetCake(float k)
    {
        if (!cake) return;
        cake.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-9, -88, k * k));
        cake.localPosition = new Vector3(Mathf.Lerp(0, 0.06f, k), 0.67f + Mathf.Lerp(0.03f, 0.23f, k), 0);
        flame.gameObject.SetActive(k <= 0);
    }

    IEnumerator Cake(float from, float to, float seconds)
    {
        for (float t = 0; t < 1; t += Time.deltaTime / seconds) { SetCake(Mathf.Lerp(from, to, t)); if (to > from) flame.gameObject.SetActive(false); yield return null; }
        SetCake(to);
    }

    public void FrameParty() => Frame(new Vector3(6.4f, 1.75f, -15.7f), new Vector3(6.4f, 0.32f, -10.2f), 34);

    /// <summary>과거의 사람: 회색 (color) 이거나 진짜 색 그대로 (null)</summary>
    Transform Past(Transform of, Vector3 pos, Vector3 look, int? color = 0x9A9AA2)
    {
        if (!of) return null;
        var g = Ghost(of, pos, Quaternion.LookRotation(Flat(look - pos)), color);
        past.Add(g);
        return g;
    }

    void ClearPast()
    {
        foreach (var g in past) if (g) Destroy(g.gameObject);
        past.Clear();
        threadA = threadB = null;
        if (View) View.Thread(null);
    }

    static Vector3 HandOf(HeroRig r) => r.handR.TransformPoint(r.handOffset);

    /// <summary>실은 두 손 사이에 조금 처져 있다. 서연의 손에서 시작해 내 손에서 끝난다</summary>
    void DrawThread()
    {
        if (!threadA || !threadB) return;
        Vector3 a = HandOf(threadA), b = HandOf(threadB);
        var pts = new Vector3[13];
        for (int i = 0; i < pts.Length; i++) { float t = i / 12f; pts[i] = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.12f; }
        View.Thread(pts, threadGrow);
    }

    IEnumerator PlayElementary(string fx)
    {
        switch (fx)
        {
            case "blow": Sfx.I?.Play("blow"); if (cake) yield return Cake(0, 1, 1.1f); break;
            case "hand-over": yield return Go(minjun, PartyHero + new Vector3(1.15f, 0, -0.1f), 2.2f); break;
            case "snap":
                Sfx.I?.Play("snap");
                Sfx.I?.Music(false);
                shake = 0.25f;
                yield return new WaitForSeconds(0.5f);
                break;
            case "step-back":
                if (wrap) StartCoroutine(Slide(wrap, PartyTable + new Vector3(0.62f, 0, 0.05f), 0.9f));
                yield return Back(minjun, PartyFriend + new Vector3(0.15f, 0, 0), 0.9f);
                Bow(minjun, 20);
                break;
            case "gray": Sfx.I?.Play("tape"); grayGoal = 1; TimeOfDay?.Invoke(0); Fill(0); yield return new WaitForSeconds(0.8f); break;
            case "cake-up":
            {
                Sfx.I?.Play("tape", 0.6f);
                // 지금의 나는 앞쪽에서 바라보고, 그날의 두 사람이 상 앞에 다시 선다
                var me = Past(pc.hero ? pc.hero.transform : null, PartyHero, PartyFriend);
                var her = Past(minjun, PartyHero + new Vector3(1.35f, 0, 0), PartyHero);
                if (cake) yield return Cake(1, 0, 1.2f);
                threadA = Rig(her); threadB = Rig(me);
                break;
            }
            case "thread": threadGrow = 0.001f; threadShown = true; yield return new WaitForSeconds(0.5f); break;
            case "fray":
                threadGrow = 1;
                if (pc) Hide(pc.transform, true);   // 가까이 볼 때 지금의 내가 앞을 가리지 않게
                if (threadB) { Bow(threadB.transform, 30); dolly = StartCoroutine(Dolly(PartyHero + new Vector3(0.9f, 1.15f, -3.0f), PartyHero + new Vector3(0.3f, 0.5f, 0), 1.6f)); }
                yield return new WaitForSeconds(1.7f);
                break;
            case "pink":
                Hide(pc.transform, false);
                FrameParty();
                if (threadB) Bow(threadB.transform, 0);
                if (threadA) { var h = threadA.transform; yield return Back(h, PartyFriend, 0.8f); pinkAt = h; }
                Sfx.I?.Play("ting", 0.35f);
                yield return new WaitForSeconds(0.6f);
                break;
            case "color-back":
                threadShown = false; pinkAt = null;
                if (View) View.LightOff("pink");
                ClearPast();
                grayGoal = 0;
                TimeOfDay?.Invoke(2);
                Fill(1);
                SetCake(1);
                yield return new WaitForSeconds(0.9f);
                break;
            case "pigeon":
            {
                var g = Who("grandma");
                if (!g) break;
                pigeon = Group(Temp, "Pigeon", g.position + g.forward * 0.2f + g.right * 0.12f + Vector3.up * 0.13f);
                pigeon.rotation = Quaternion.LookRotation(g.forward + g.right * 0.8f);
                Box(pigeon, new Vector3(0, 0.07f, 0), new Vector3(0.13f, 0.12f, 0.22f), 0x9AA0AC);
                Box(pigeon, new Vector3(0, 0.09f, -0.14f), new Vector3(0.09f, 0.04f, 0.12f), 0x7A808C);
                Box(pigeon, new Vector3(0, 0.15f, 0.09f), new Vector3(0.08f, 0.08f, 0.08f), 0x5D7A78);
                Box(pigeon, new Vector3(0, 0.145f, 0.145f), new Vector3(0.025f, 0.02f, 0.04f), 0xE8A33A);
                break;
            }
            case "pigeon-go": if (pigeon) yield return Slide(pigeon, pigeon.position + pigeon.forward * 0.8f + Vector3.down * 0.12f, 1.1f, 0.06f); break;
            case "tie": Bow(minjun, 38); StartCoroutine(LookUp(minjun, 2.4f)); break;
            case "run-both":
                Track(pc.transform);
                StartCoroutine(Go(minjun, SchoolFriend + new Vector3(-9, 0, -1.2f), 5.2f));
                yield return RunTo(SchoolFriend + new Vector3(-9.5f, 0, -0.1f), 1.5f);
                break;
            case "bouquet":
            {
                var r = Rig(minjun);
                if (!r || !r.head) break;
                var b = Group(r.head, "Bouquet", new Vector3(0, r.headTop, 0));
                attached.Add(b);
                Round(PrimitiveType.Cylinder, b, new Vector3(0, 0.02f, 0), new Vector3(0.36f, 0.05f, 0.36f), 0x4F9A4A);
                for (int i = 0; i < 7; i++) Round(PrimitiveType.Sphere, b, i == 6 ? new Vector3(0, 0.13f, 0) : Quaternion.Euler(0, i * 60, 0) * new Vector3(0, 0.08f, 0.13f), Vector3.one * 0.14f, new[] { 0xFF8FB0, 0xFFD23F, 0xF4F1E8, 0xB45CFF }[i % 4]);
                break;
            }
            case "run-off":
            {
                if (!minjun) break;
                var away = Flat(minjun.position - pc.transform.position).normalized;
                Track(minjun, 0.55f);
                yield return Go(minjun, minjun.position + away * 2.2f, 4.5f);
                Track(null);
                minjun.rotation = Quaternion.LookRotation(-away);
                WaveBy(minjun);
                break;
            }
            default: yield return PlayMiddle(fx); break;
        }
    }

    bool threadShown;
    Transform pinkAt;
    readonly List<Transform> attached = new();

    void LateElementary()
    {
        if (threadShown) DrawThread();
        if (pinkAt) View.LightAt("pink", pinkAt.position + Vector3.up * 0.55f - pinkAt.forward * 0.25f, 210, new Color(1f, 0.38f, 0.66f), 0.95f);
    }

    void EndElementary()
    {
        threadShown = false; pinkAt = null;
        if (pc) Hide(pc.transform, false);
        ClearPast();
        foreach (var a in attached) if (a) Destroy(a.gameObject);
        attached.Clear();
    }

    IEnumerator LookUp(Transform who, float after) { yield return new WaitForSeconds(after); Bow(who, 0); }

    /// <summary>보던 쪽을 그대로 보면서 물러선다</summary>
    IEnumerator Back(Transform t, Vector3 to, float seconds)
    {
        if (!t) yield break;
        var from = t.position;
        Pace(t, 1.5f);
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds) { var p = Vector3.Lerp(from, to, k); p.y = from.y; t.position = p; if (t == minjun) minjunBase = p; yield return null; }
        Pace(t, 0);
    }

    static IEnumerator Slide(Transform t, Vector3 to, float seconds, float hopHeight = 0)
    {
        var from = t.position;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds) { t.position = Vector3.Lerp(from, to, k * (2 - k)) + Vector3.up * Mathf.Abs(Mathf.Sin(k * 12)) * hopHeight; yield return null; }
        if (t) t.position = to;
    }
}
