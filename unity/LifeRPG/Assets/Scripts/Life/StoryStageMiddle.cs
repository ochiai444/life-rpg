// 중학 메인 「멈춘 노래」의 무대: 예술 자리 옆 빈터에 세운 축제 무대. 낮에는 의자가 거꾸로 쌓인 빈 무대, 저녁에는 불 켜진 객석.
// 이 시기의 되감기는 눈앞이 캄캄하고 소리만 남는다 (StorySense 의 소리 줄이기). 누가 박수를 쳤는지는 보여 주지 않는다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxMiddle = new()
    {
        ["지호가 콧노래를 하다가"] = "hum-stop",
        ["지호가 축제 신청서를"] = "card:form",
        ["빈 무대. 의자들이"] = "mic-hand+card:mic",
        ["마이크를 소매 속 밴드에"] = "black",
        ["자막이 소리 나는 자리에"] = "sounds|스피커 잡음. 의자. 기침. 숨소리",
        ["스피커 잡음을 줄인다"] = "mute:hiss,chair",
        ["객석 어딘가에서 웃음이"] = "laugh",
        ["다른 소리를 모두"] = "mute:cough,breath+silence",
        ["짝. …짝짝. 아주"] = "clap",
        ["빛이 돌아온다. 지호는"] = "light-back",
        ["지호가 마이크를 도로"] = "mic-back",
        ["지호가 손가락으로 마이크를"] = "mic-tap",
        ["지호가 신청서를 편다"] = "card:form2",
        ["조명이 저녁으로 바뀐다. 축제"] = "festival|축제 날 저녁. 맨 앞줄에 엄마가 와 있다",
        ["지호의 첫 소절 차례"] = "freeze",
        ["주인공이 드럼 스틱을"] = "sticks+beat:stick:4:0.6",
        ["지호가 눈을 감고"] = "sing",
        ["객석의 엄마가 손으로"] = "mom-still",
        ["노래가 마지막 음까지"] = "applause",
        ["엄마가 플래카드를 거꾸로"] = "mom-comes",
        ["엄마가 끊기던 곳부터"] = "mom-hums",
        ["일기장. 어제 칸에 마이크"] = "card:diary",
        ["지호가 콧노래를 한다. 이번에는"] = "hum-on",
    };

    /// <summary>축제 무대의 가운데. 객석은 +z 쪽, 뒤는 화단</summary>
    public static readonly Vector3 FestCenter = new(28.6f, 0, -26.2f);
    const float FestTop = 0.3f;
    public static readonly Vector3 FestSinger = FestCenter + new Vector3(-0.75f, FestTop, 0.75f), FestDrummer = FestCenter + new Vector3(1.05f, FestTop + 0.03f, -0.45f);
    public static readonly Vector3 FestHero = FestCenter + new Vector3(0.75f, FestTop + 0.03f, 0.75f), FestMom = FestCenter + new Vector3(-2.3f, 0, 3.3f);
    /// <summary>무대 옆 (끝나고 이야기하는 자리)</summary>
    public static readonly Vector3 FestSide = FestCenter + new Vector3(-4.7f, 0, 0.9f);

    Transform placard, micStand;
    readonly List<Transform> crowd = new();
    float cheer;

    /// <summary>축제 무대를 세운다. open 이면 저녁 축제 (의자를 펴고 사람이 앉는다), 아니면 의자를 쌓아 둔 빈 무대</summary>
    public void DressFest(bool open)
    {
        Dress(open ? "fest" : "fest-empty", root =>
        {
            crowd.Clear();
            var t = Group(root, "Festival Stage", FestCenter);
            Box(t, new Vector3(0, FestTop / 2, 0), new Vector3(5.4f, FestTop, 2.9f), 0x7A5234);
            for (int i = 0; i < 9; i++) Box(t, new Vector3(-2.4f + i * 0.6f, FestTop + 0.004f, 0), new Vector3(0.57f, 0.012f, 2.86f), i % 2 == 0 ? 0xA9754A : 0x9C6A42);
            t.gameObject.AddComponent<BoxCollider>().center = new Vector3(0, FestTop / 2, 0);
            t.GetComponent<BoxCollider>().size = new Vector3(5.4f, FestTop, 2.9f);
            Box(t, new Vector3(0, 0.15f, 1.75f), new Vector3(1.4f, 0.15f, 0.6f), 0x6B4A32).gameObject.AddComponent<BoxCollider>();   // 앞 계단
            // 뒷막과 기둥
            Box(t, new Vector3(0, 1.45f, -1.4f), new Vector3(5.2f, 2.3f, 0.06f), 0x31285C).gameObject.AddComponent<BoxCollider>();   // 걷는 카메라가 막 뒤로 가지 않게
            for (int i = 0; i < 9; i++) Box(t, new Vector3(-2.4f + i * 0.6f, 1.45f, -1.35f), new Vector3(0.16f, 2.3f, 0.06f), 0x3D3372);
            foreach (float x in new[] { -2.65f, 2.65f }) Box(t, new Vector3(x, 1.45f, -1.36f), new Vector3(0.12f, 2.6f, 0.12f), 0x2A2F37);
            Box(t, new Vector3(0, 2.72f, -1.36f), new Vector3(5.42f, 0.12f, 0.12f), 0x2A2F37);
            for (int i = 0; i < 13; i++)
            {
                var bulb = Round(PrimitiveType.Sphere, t, new Vector3(-2.4f + i * 0.4f, 2.6f - Mathf.Sin(i % 4 / 3f * Mathf.PI) * 0.12f, -1.28f), Vector3.one * 0.1f, 0xF4F1E8);
                if (open) Lit(bulb, new[] { 0xFFD23F, 0xFF8FB0, 0x74C0FC }[i % 3], 2.6f);
            }
            // 스피커 두 대
            foreach (float x in new[] { -2.25f, 2.25f })
            {
                Box(t, new Vector3(x, FestTop + 0.45f, 0.95f), new Vector3(0.5f, 0.9f, 0.42f), 0x1A1D24);
                foreach (float y in new[] { 0.28f, 0.64f }) Round(PrimitiveType.Sphere, t, new Vector3(x, FestTop + y, 1.17f), new Vector3(0.3f, 0.3f, 0.05f), 0x3A3F4A);
            }
            // 마이크
            micStand = Group(t, "Mic", new Vector3(-0.75f, FestTop, 1.12f));
            Round(PrimitiveType.Cylinder, micStand, new Vector3(0, 0.02f, 0), new Vector3(0.24f, 0.02f, 0.24f), 0x2A2F37);
            Round(PrimitiveType.Cylinder, micStand, new Vector3(0, 0.33f, 0), new Vector3(0.025f, 0.33f, 0.025f), 0x8A909C);
            Round(PrimitiveType.Sphere, micStand, new Vector3(0, 0.68f, -0.02f), new Vector3(0.09f, 0.1f, 0.09f), 0x4A505C);
            // 드럼
            var drums = Group(t, "Drums", new Vector3(1.05f, FestTop, 0.12f));
            var bass = Round(PrimitiveType.Cylinder, drums, new Vector3(0, 0.26f, 0), new Vector3(0.5f, 0.14f, 0.5f), 0xE8343A); bass.localRotation = Quaternion.Euler(90, 0, 0);
            var skin = Round(PrimitiveType.Cylinder, drums, new Vector3(0, 0.26f, 0.145f), new Vector3(0.44f, 0.005f, 0.44f), 0xF4F1E8); skin.localRotation = Quaternion.Euler(90, 0, 0);
            foreach (float x in new[] { -0.42f, 0.42f })
            {
                Round(PrimitiveType.Cylinder, drums, new Vector3(x, 0.38f, -0.1f), new Vector3(0.34f, 0.08f, 0.34f), 0xE8343A);
                Round(PrimitiveType.Cylinder, drums, new Vector3(x, 0.465f, -0.1f), new Vector3(0.33f, 0.006f, 0.33f), 0xF4F1E8);
                Round(PrimitiveType.Cylinder, drums, new Vector3(x, 0.16f, -0.1f), new Vector3(0.03f, 0.16f, 0.03f), 0x8A909C);
                Round(PrimitiveType.Cylinder, drums, new Vector3(x * 1.75f, 0.4f, 0), new Vector3(0.02f, 0.4f, 0.02f), 0x8A909C);
                Round(PrimitiveType.Cylinder, drums, new Vector3(x * 1.75f, 0.8f, 0), new Vector3(0.36f, 0.006f, 0.36f), 0xFFC83D);
            }
            if (!open)
            {
                // 거꾸로 쌓은 의자 두 더미 (무대 옆)
                foreach (float x in new[] { -3.5f, 3.5f })
                    for (int i = 0; i < 4; i++) Chair(t, new Vector3(x + i % 2 * 0.05f, 0.44f + i * 0.2f, 1.1f), i * 9 - 12, true);
                return;
            }
            var lamp = Group(t, "Stage Light", new Vector3(0, 3.1f, 2.0f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 7; lamp.intensity = 8; lamp.color = Palette.Hex(0xFFE2B8);
            // 객석: 가운데 앞자리는 엄마
            int n = 0;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 6; i++)
                {
                    var at = new Vector3(-2.6f + i * 1.04f + row * 0.2f, 0, 3.55f + row * 1.15f);
                    if (i == 2) continue;   // 가운데 길. 무대를 볼 때 앞을 가리지 않는다
                    if (row == 0 && i < 2) { Chair(t, at + new Vector3(0.3f, 0, 0.35f), 0, false); continue; }   // 엄마와 그 옆자리
                    Chair(t, at, 0, false);
                    Sitter(t, at, n++);
                }
        });
    }

    static void Chair(Transform parent, Vector3 pos, float yaw, bool upside)
    {
        var c = Group(parent, "Chair", pos, yaw);
        if (upside) c.localRotation = Quaternion.Euler(180, yaw, 0);
        Box(c, new Vector3(0, 0.3f, 0), new Vector3(0.42f, 0.04f, 0.4f), 0x3D7BFF);
        Box(c, new Vector3(0, 0.52f, 0.19f), new Vector3(0.42f, 0.26f, 0.03f), 0x3D7BFF);
        foreach (float x in new[] { -0.18f, 0.18f }) foreach (float z in new[] { -0.17f, 0.17f }) Box(c, new Vector3(x, 0.14f, z), new Vector3(0.03f, 0.28f, 0.03f), 0x8A909C);
    }

    /// <summary>앉아서 무대(-z)를 보는 관객. 누구인지 알 수 없게 단순한 모양</summary>
    void Sitter(Transform parent, Vector3 pos, int n)
    {
        int shirt = new[] { 0x4F8A5B, 0xB4553D, 0x4A64A8, 0xC79A3A, 0x7A4F8F }[n % 5], hair = new[] { 0x1A1414, 0x4A2E1E, 0x2B211C }[n % 3], skin = n % 2 == 0 ? 0xE0A27A : 0xF0BE98;
        var p = Group(parent, "Sitter", pos, (n * 37 % 5 - 2) * 4);
        Box(p, new Vector3(0, 0.52f, 0.02f), new Vector3(0.32f, 0.36f, 0.22f), shirt);
        Box(p, new Vector3(0, 0.36f, -0.16f), new Vector3(0.3f, 0.12f, 0.34f), 0x2B3550);
        Box(p, new Vector3(0, 0.15f, -0.3f), new Vector3(0.28f, 0.3f, 0.12f), 0x2B3550);
        Box(p, new Vector3(0, 0.88f, 0), new Vector3(0.38f, 0.34f, 0.34f), skin);
        Box(p, new Vector3(0, 0.98f, 0.05f), new Vector3(0.42f, 0.24f, 0.36f), hair);
        foreach (float x in new[] { -0.085f, 0.085f }) Box(p, new Vector3(x, 0.87f, -0.172f), new Vector3(0.045f, 0.07f, 0.01f), 0x1A1414);
        crowd.Add(p);
    }

    public void FrameFest() => Frame(FestCenter + new Vector3(-0.1f, 2.0f, 7.0f), FestCenter + new Vector3(0.05f, 0.52f, 0), 36);
    /// <summary>객석의 엄마를 무대 쪽에서</summary>
    public void FrameSeats() => Frame(FestMom + new Vector3(0.75f, 1.6f, -3.3f), FestMom + new Vector3(0.6f, 0.62f, 0), 46);

    public void FrameFestSide() => Frame(FestSide + new Vector3(-0.6f, 1.7f, 5.4f), FestSide + new Vector3(-0.6f, 0.45f, 0), 38);

    /// <summary>엄마를 객석 맨 앞줄에 데려온다</summary>
    public Transform SeatMom(bool banner)
    {
        var mom = Bring("mom", "mom", FestMom, FestMom + Vector3.back);
        if (banner && mom) HoldPlacard(mom, false);
        return mom;
    }

    void HoldPlacard(Transform who, bool upside)
    {
        if (placard) Destroy(placard.gameObject);
        placard = Group(who, "Placard", new Vector3(0, 0.52f, 0.3f));
        if (upside) placard.localRotation = Quaternion.Euler(0, 0, 180);
        Box(placard, Vector3.zero, new Vector3(1.05f, 0.4f, 0.025f), 0xFFF6E0);
        foreach (int s in new[] { -1, 1 })
        {
            Box(placard, new Vector3(0, s * 0.185f, 0.014f), new Vector3(1.05f, 0.03f, 0.01f), 0xFF6B1A);
            // 이름은 손 글씨처럼 뭉뚱그린 획으로
            for (int i = 0; i < 3; i++)
            {
                float x = -0.28f + i * 0.28f;
                Box(placard, new Vector3(x, 0.06f, s * 0.018f), new Vector3(0.16f, 0.03f, 0.008f), 0x3D7BFF);
                Box(placard, new Vector3(x + 0.05f, 0.01f, s * 0.018f), new Vector3(0.03f, 0.15f, 0.008f), 0x3D7BFF);
                Box(placard, new Vector3(x, -0.09f, s * 0.018f), new Vector3(0.12f, 0.03f, 0.008f), 0xE8343A);
            }
        }
    }

    IEnumerator PlayMiddle(string fx)
    {
        switch (fx)
        {
            case "hum-stop":
                Sfx.I?.Music(false);
                Turn(minjun, minjun.position + minjun.right);
                Sfx.I?.Play("hum-cut", 0.8f);
                yield return new WaitForSeconds(2.0f);
                Turn(minjun, pc.transform.position);
                yield return new WaitForSeconds(0.3f);
                Sfx.I?.Music(true);
                break;
            case "mic-hand": if (micStand) micStand.gameObject.SetActive(false); break;
            case "black":
                Sfx.I?.Music(false);
                Sfx.I?.Play("tape");
                View.Dark(1, 1.2f);
                yield return new WaitForSeconds(1.2f);
                break;
            case "sounds":
                View.Sounds(("hiss", "스피커 잡음", -560, 230), ("chair", "의자 끄는 소리", 520, 60), ("cough", "기침", -340, -70), ("breath", "숨소리", 60, 250));
                break;
            // 어느 쪽에서 났는지는 바로 뒤에 묻는다. 그래서 화면에는 자리를 보여 주지 않는다
            case "laugh": Sfx.I?.Play("laugh", 0.7f); yield return new WaitForSeconds(2.6f); break;
            case "silence": yield return new WaitForSeconds(1.6f); break;
            case "clap":
                View.Sounds();
                Sfx.I?.Play("clap", 0.6f);
                // 맨 뒤 어딘가의 작은 빛. 얼굴은 없다
                View.Light("clap", 330, 130, 150, new Color(1f, 0.8f, 0.5f), 0.4f);
            {
                float from = Time.time;
                foreach (float at in StorySounds.ClapBeat) { while (Time.time - from < at) yield return null; View.Pulse("clap"); }
                yield return new WaitForSeconds(0.6f);
                break;
            }
            case "light-back":
                View.Sounds();
                View.LightsOff();
                Bow(minjun, 32);
                View.Dark(0, 1.4f);
                yield return new WaitForSeconds(1.2f);
                Sfx.I?.Music(true);
                break;
            case "mic-back":
                // 스탠드에 꽂지 않고 손에 들고 귀에 대 본다
                GrabMic();
                yield return PoseMic(1, 1, 14, 0.5f);
                yield return new WaitForSeconds(1.3f);
                yield return PoseMic(1, 0, 14, 0.5f);
                break;
            case "mic-tap":
            {
                // 회상에서 들은 박수와 같은 박자. 두드릴 때마다 지호의 고개가 살짝 내려간다
                GrabMic();
                yield return PoseMic(1, 0, 14, 0.35f);
                // 마이크와 두드리는 손이 보이게 객석 쪽으로 반쯤 돌아선다
                var facing = minjun.rotation;
                var open = facing * Quaternion.Euler(0, -48, 0);
                for (float t = 0; t < 1; t += Time.deltaTime / 0.45f) { float k = Mathf.SmoothStep(0, 1, t); tapArm = k; minjun.rotation = Quaternion.Slerp(facing, open, k); yield return null; }
                tapArm = 1;
                minjun.rotation = open;
                Sfx.I?.Play("mic-tap", 0.8f);
                float from = Time.time;
                for (float t = 0; t < 1.9f; t = Time.time - from)
                {
                    float lift = 1, nod = 0;
                    foreach (float at in StorySounds.ClapBeat)
                    {
                        float d = t - at;
                        lift = Mathf.Min(lift, d < 0 ? -d / 0.12f : (d - 0.03f) / 0.16f);   // 소리가 나는 순간에 손끝이 닿는다
                        if (d > -0.08f && d < 0.24f) nod = Mathf.Max(nod, Mathf.Sin((d + 0.08f) / 0.32f * Mathf.PI));
                    }
                    tapLift = Mathf.SmoothStep(0, 1, lift);
                    Bow(minjun, 14 + 6 * nod);
                    yield return null;
                }
                // 지호가 다시 돌아보면 주인공이 고개를 끄덕인다
                for (float t = 0; t < 1; t += Time.deltaTime / 0.45f) { float k = Mathf.SmoothStep(0, 1, t); tapArm = 1 - k; minjun.rotation = Quaternion.Slerp(open, facing, k); yield return null; }
                tapArm = 0;
                minjun.rotation = facing;
                for (float t = 0; t < 1; t += Time.deltaTime / 0.7f) { Bow(Hero, 20 * Mathf.Sin(t * Mathf.PI)); yield return null; }
                Bow(Hero, 0);
                break;
            }
            case "festival": Sfx.I?.Play("applause", 0.25f); cheer = 1.2f; break;
            case "freeze":
                Sfx.I?.Music(false);
                Bow(minjun, 24);
                dolly = StartCoroutine(Dolly(FestCenter + new Vector3(-0.2f, 1.45f, 4.3f), FestCenter + new Vector3(0.1f, 0.55f, 0), 2.2f));
                yield return new WaitForSeconds(2.0f);
                break;
            case "sticks": break;
            case "sing":
                Turn(minjun, minjun.position + Vector3.forward);
                Bow(minjun, -8);
                Sfx.I?.Play("hum", 0.9f);
                Swing(1);
                yield return new WaitForSeconds(2.5f);
                break;
            case "mom-still":
            {
                FrameSeats();
                yield return new WaitForSeconds(0.8f);
                var mom = Who("mom");
                Bow(mom, 10);
                if (placard)
                {
                    placard.SetParent(Temp, true);
                    var to = FestMom + new Vector3(0.05f, 0.03f, -0.62f);
                    var r0 = placard.rotation;
                    var r1 = Quaternion.Euler(84, 186, 0);
                    var p0 = placard.position;
                    for (float t = 0; t < 1 && placard; t += Time.deltaTime / 1.1f) { placard.SetPositionAndRotation(Vector3.Lerp(p0, to, t * t), Quaternion.Slerp(r0, r1, t * t)); yield return null; }
                }
                yield return new WaitForSeconds(0.6f);
                break;
            }
            case "applause":
                FrameFest();
                Swing(0);
                Bow(minjun, 0);
                Sfx.I?.Play("applause");
                cheer = 4;
                yield return new WaitForSeconds(1.4f);
                WaveBy(minjun);
                break;
            case "mom-comes":
            {
                var mom = Bring("mom", "mom", FestSide + new Vector3(-4.6f, 0, 0.4f), FestSide);
                HoldPlacard(mom, true);
                yield return Go(mom, FestSide + new Vector3(-2.1f, 0, 0.1f), 2.2f);
                Turn(pc.transform, mom.position);
                Turn(minjun, mom.position);
                break;
            }
            case "mom-hums": Sfx.I?.Music(false); Sfx.I?.Play("hum", 0.6f); yield return new WaitForSeconds(3f); break;
            case "hum-on": Sfx.I?.Music(false); Sfx.I?.Play("hum", 0.8f); Swing(1); yield return new WaitForSeconds(2f); break;
            default: yield return PlayHigh(fx); break;
        }
    }

    static void Turn(Transform t, Vector3 look)
    {
        if (!t) return;
        var d = Flat(look - t.position);
        if (d.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(d);
    }

    float swing;
    /// <summary>노래에 맞춰 고개를 살짝 흔든다</summary>
    void Swing(float k) => swing = k;

    // ---- 손에 든 마이크: 왼손으로 들고 (귀에 대거나 가슴 앞), 오른손으로 두드린다. 피규어에 이런 동작이 없어서 팔뼈를 직접 돌린다 ----
    Transform handMic, upL, foL, upR, foR;
    float micHold, micEar, tapArm, tapLift = 1, micBow;

    void GrabMic()
    {
        if (handMic || !minjunRig || !minjunRig.handL) return;
        if (micStand) micStand.gameObject.SetActive(false);
        upL = Deep(minjun, "UpperArm.L"); foL = Deep(minjun, "Forearm.L"); upR = Deep(minjun, "UpperArm.R"); foR = Deep(minjun, "Forearm.R");
        handMic = Group(minjunRig.handL, "Mic In Hand", new Vector3(0, -0.075f, 0));
        Round(PrimitiveType.Cylinder, handMic, new Vector3(0, 0, 0.06f), new Vector3(0.05f, 0.11f, 0.05f), 0x2A2F37).localRotation = Quaternion.Euler(90, 0, 0);
        Round(PrimitiveType.Sphere, handMic, new Vector3(0, 0, 0.2f), new Vector3(0.12f, 0.12f, 0.13f), 0x6A7180);
        micHold = micEar = tapArm = 0;
        tapLift = 1;
        micBow = 0;
    }

    /// <summary>마이크를 드는 팔과 고개를 seconds 동안 부드럽게 옮긴다. ear 1 은 귀, 0 은 가슴 앞</summary>
    IEnumerator PoseMic(float hold, float ear, float bow, float seconds)
    {
        float h0 = micHold, e0 = micEar, b0 = micBow;
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            micHold = Mathf.Lerp(h0, hold, k); micEar = Mathf.Lerp(e0, ear, k); micBow = Mathf.Lerp(b0, bow, k);
            Bow(minjun, micBow);
            yield return null;
        }
        micHold = hold; micEar = ear; micBow = bow;
        Bow(minjun, bow);
    }

    void LateMic()
    {
        if (!handMic || !upL || !foL || !upR || !foR) return;
        var up = Quaternion.Slerp(Quaternion.Euler(-32, 30, 0), Quaternion.Euler(-20, 0, -142), micEar);
        var fo = Quaternion.Slerp(Quaternion.Euler(-50, 0, 0), Quaternion.Euler(-30, 0, 30), micEar);
        upL.localRotation = Quaternion.Slerp(upL.localRotation, up, micHold);
        foL.localRotation = Quaternion.Slerp(foL.localRotation, fo, micHold);
        upR.localRotation = Quaternion.Slerp(upR.localRotation, Quaternion.Euler(-62, -51 + 38 * tapLift, 0), tapArm);
        foR.localRotation = Quaternion.Slerp(foR.localRotation, Quaternion.Euler(-48, 0, 0), tapArm);
    }

    void LateMiddle()
    {
        LateMic();
        if (swing > 0 && minjunRig && minjunRig.head) minjunRig.head.localRotation *= Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3.7f) * 7 * swing);
        cheer = Mathf.Max(0, cheer - Time.deltaTime);
        for (int i = 0; i < crowd.Count; i++)
            if (crowd[i]) { var p = crowd[i].localPosition; p.y = cheer > 0 ? Mathf.Abs(Mathf.Sin(Time.time * 8 + i)) * 0.07f * Mathf.Min(1, cheer) : 0; crowd[i].localPosition = p; }
    }

    void EndMiddle()
    {
        swing = 0;
        cheer = 0;
        if (handMic) Destroy(handMic.gameObject);
        handMic = null;
        if (micStand) micStand.gameObject.SetActive(true);
        if (placard) Destroy(placard.gameObject);
        placard = null;
    }
}
