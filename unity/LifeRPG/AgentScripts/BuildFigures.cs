// 본편 피규어(주인공 여섯 시기 x 남/여, 단계 친구 · 주민)를 모두 만든다. 유료 생성 서비스 없이 이 스크립트 하나로.
//   unity command script run --file AgentScripts/BuildFigures.cs --entry BuildFigures.All --timeout 900 --project-path .
//   unity command script run --file AgentScripts/BuildFigures.cs --entry BuildFigures.Check --project-path .   (뚫림 검사)
// 결과
//   Assets/Resources/Life/Figures/{id}.prefab : hero-{baby|kinder|elementary|middle|high|university}-{boy|girl}, npc-{친구 · 주민 id}
//   Assets/Art/Figures/Mesh/{id}.asset, Mat/Fig_{색}.mat (무광, 색이 같으면 모든 피규어가 같이 씀), Anim/ (모든 몸이 같이 쓰는 동작 4개 · 컨트롤러 · 오른팔 마스크)
// 규칙
//   - 모든 조각은 베벨(둥근 모서리) 상자. 옷 줄 · 소매 · 밑단 · 밴드도 두께 있는 상자다. 얼굴은 작은 네모 눈 두 개뿐.
//   - 조각은 뼈 하나에 단단히 붙고(가중치 1), 같은 재질끼리 한 서브메시로 합친다 (피규어 하나 = SkinnedMeshRenderer 1개).
//   - 모든 몸은 키 1.7 단위로 만들고 시기별 비율(머리 크기 · 다리 길이 · 굵기)만 다르다. 실제 키는 게임이 Figure.Scale 로 줄인다.
//   - 동작은 뼈 회전과 "Body" 뼈의 위아래 흔들림만 담아서, 뼈 길이가 달라도 모든 몸이 같은 동작 파일을 쓴다.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BuildFigures
{
    const string Art = "Assets/Art/Figures";
    const string PrefabDir = "Assets/Resources/Life/Figures";

    // ── 색 ───────────────────────────────────────────
    const int SKIN = 0xF0BE94, SKIN2 = 0xE2A57C, SKIN3 = 0xC98B62, EYE = 0x17120F;
    const int HAIR = 0x2A211D, BROWN = 0x5A3A24, AUBURN = 0x7A3E22, GREY = 0xB9B4AE, BABYHAIR = 0x6B4A32;
    const int NAVY = 0x232B58, ORANGE = 0xF2661C, WHITE = 0xF1EFEA, CREAM = 0xEFE3CC, BLACK = 0x26252B;
    const int YELLOW = 0xF6C431, SKY = 0x6EB6E8, MINT = 0x7FD3B6, CORAL = 0xF28A7A, PINK = 0xF4A3BD, RED = 0xD9443A;
    const int GREYCLOTH = 0x8D909A, DENIM = 0x3E5F94, LIGHTDENIM = 0x6A88B8, KHAKI = 0xB8A276, GREEN = 0x3F7F5A, PURPLE = 0x7D5BA6;
    const int GOLD = 0xD9A933, BROWNSHOE = 0x6A4430, LAVENDER = 0xB6A2DC, TEAL = 0x2F8C8C;

    // ── 뼈 (이름 · 부모만 고정, 위치는 몸마다 Dims 가 정한다) ──
    static readonly (string name, string parent)[] BoneTree =
    {
        ("Body", null), ("Hips", "Body"), ("Spine", "Hips"), ("Neck", "Spine"), ("Head", "Neck"),
        ("UpperArm.L", "Spine"), ("Forearm.L", "UpperArm.L"), ("Hand.L", "Forearm.L"),
        ("UpperArm.R", "Spine"), ("Forearm.R", "UpperArm.R"), ("Hand.R", "Forearm.R"),
        ("Thigh.L", "Hips"), ("Shin.L", "Thigh.L"), ("Foot.L", "Shin.L"),
        ("Thigh.R", "Hips"), ("Shin.R", "Thigh.R"), ("Foot.R", "Shin.R"),
    };
    static int BoneIndex(string n) => System.Array.FindIndex(BoneTree, b => b.name == n);
    static string PathOf(string n)
    {
        var b = BoneTree[BoneIndex(n)];
        return b.parent == null ? n : PathOf(b.parent) + "/" + n;
    }

    // ── 몸 치수 ──────────────────────────────────────
    class Dims
    {
        public float H, k, g, chin, hip, torsoH, torsoW, torsoD, shoulderX, shoulderY, armW, upper, fore, fist, hipX, thigh, shin, ls, ts, asc;
        public bool female;
        public Vector3 BonePos(string n) => n switch
        {
            "Body" => Vector3.zero,
            "Hips" => new Vector3(0, hip, 0),
            "Spine" => new Vector3(0, 0.03f, 0),
            "Neck" => new Vector3(0, torsoH, 0),
            "Head" => new Vector3(0, 0.05f, 0),
            "UpperArm.L" => new Vector3(-shoulderX, shoulderY, 0),
            "UpperArm.R" => new Vector3(shoulderX, shoulderY, 0),
            "Forearm.L" or "Forearm.R" => new Vector3(0, -upper, 0),
            "Hand.L" or "Hand.R" => new Vector3(0, -fore, 0),
            "Thigh.L" => new Vector3(-hipX, 0, 0),
            "Thigh.R" => new Vector3(hipX, 0, 0),
            "Shin.L" or "Shin.R" => new Vector3(0, -thigh, 0),
            "Foot.L" or "Foot.R" => new Vector3(0, -shin, 0),
            _ => Vector3.zero,
        };
    }

    /// <summary>키 H(단위), 머리 배율 k(고등학생 1), 다리 비율 legFrac(턱 높이 대비 골반 높이), 굵기 g</summary>
    static Dims MakeDims(float H, float k, float legFrac, float g, bool female)
    {
        female &= k < 1.2f;   // 아기는 남녀 몸 차이 없이 (옷 · 머리만 다르다)
        var d = new Dims { H = H, k = k, g = g, female = female };
        d.chin = H - 0.67f * k;
        d.hip = d.chin * legFrac;
        d.torsoH = d.chin - 0.05f - (d.hip + 0.03f);
        d.ts = d.torsoH / 0.38f;
        float gs = g * (female ? 0.96f : 1f);
        d.torsoW = 0.52f * gs * Mathf.Pow(d.ts, 0.3f);
        d.torsoD = 0.31f * g * Mathf.Pow(d.ts, 0.3f);
        d.armW = 0.115f * g * (female ? 0.93f : 1f);
        d.fist = 0.16f * g * (female ? 0.94f : 1f);
        d.asc = d.ts;
        d.upper = 0.18f * d.asc; d.fore = 0.15f * d.asc;
        d.shoulderY = d.torsoH - 0.06f * d.asc;
        d.shoulderX = d.torsoW * 0.42f + 0.0716f * g;
        d.ls = d.hip / 0.57f;
        d.thigh = 0.19f * d.ls; d.shin = 0.26f * d.ls;
        d.hipX = 0.12f * g;
        return d;
    }

    // ── 조각 ─────────────────────────────────────────
    class Part
    {
        public string name, bone; public int color;
        public Vector3 center, size, euler;
        public float radius = -1;
        public Vector2 taperTop = Vector2.one, taperBot = Vector2.one;
        public bool proxy;
    }
    static List<Part> parts;
    static Dims D;
    static bool lowDetail;

    static Part P(string name, string bone, int c, Vector3 center, Vector3 size, Vector3 e = default, float r = -1)
    {
        var p = new Part { name = name, bone = bone, color = c, center = center, size = size, euler = e, radius = r };
        parts.Add(p);
        return p;
    }
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    // 부위별 좌표 바꾸기: 고등학생 몸(기준)에서 쓴 숫자를 이 몸의 치수로
    static Vector3 T(float x, float y, float z) => new(x * D.torsoW / 0.52f, y * D.ts, z * D.torsoD / 0.31f);       // 몸통 (Spine 기준)
    static Vector3 TS(float x, float y, float z) => new(x * D.torsoW / 0.52f, y * D.ts, z * D.torsoD / 0.31f);
    static Vector3 A(float x, float y, float z) => new(x * D.g, y * D.asc, z * D.g);                                   // 팔
    static Vector3 L(float x, float y, float z) => new(x * D.g, y * D.ls, z * D.g);                                    // 다리 · 신발
    static Vector3 Hd(float x, float y, float z) => new Vector3(x, y, z) * D.k;                                       // 머리 (균일 배율)

    // ── 머리 · 얼굴 ──────────────────────────────────
    static void HeadAndFace(int skin, float eyeY = 0.225f, float eyeX = 0.125f, float eyeScale = 1f)
    {
        P("Neck", "Neck", skin, V(0, 0.03f, 0), V(0.17f * D.g, 0.1f, 0.16f * D.g), r: 0.03f);
        P("Head", "Head", skin, Hd(0, 0.255f, 0), Hd(0.66f, 0.51f, 0.54f), r: 0.075f * D.k).proxy = true;
        foreach (int s in new[] { -1, 1 })
            P(s < 0 ? "Eye L" : "Eye R", "Head", EYE, Hd(s * eyeX, eyeY, 0.268f), Hd(0.066f * eyeScale, 0.092f * eyeScale, 0.03f), r: 0.008f * D.k);
    }

    static Part HP(string name, int c, Vector3 center, Vector3 size, Vector3 e = default, float r = -1)
        => P(name, "Head", c, center * D.k, size * D.k, e, r > 0 ? r * D.k : -1);
    /// <summary>머리카락 덩어리: base 에서 아래(-Y)로 len 만큼 뻗고 끝이 뾰족한 두꺼운 쐐기 (머리 기준 좌표)</summary>
    static Part Chunk(int c, string name, Vector3 basePos, Vector3 euler, float w, float d, float len, float tip = 0.3f)
    {
        var rot = Quaternion.Euler(euler);
        var p = HP(name, c, basePos + rot * new Vector3(0, -len / 2, 0), new Vector3(w, len, d), euler, Mathf.Min(w, d) * 0.22f);
        p.taperBot = new Vector2(tip, Mathf.Min(1f, tip * 2.2f));
        return p;
    }

    static void CapBase(int c, float top = 0.552f, float depthBack = -0.015f)
    {
        HP("HairCap", c, V(0, top, depthBack), V(0.76f, 0.15f, 0.64f), V(-3, 0, 0), 0.05f).proxy = true;
    }

    // 고등학생 남자 주인공: 뾰족한 덩어리 머리 (앞 6 · 앞볼륨 3 · 옆 6 · 뒤 9 · 정수리 5 · 뻗침 3)
    static void HairSpiky(int c, float lenScale = 1f)
    {
        CapBase(c);
        HP("HairBack", c, V(0, 0.32f, -0.27f), V(0.74f, 0.52f, 0.12f), r: 0.04f);
        HP("HairSideL", c, V(-0.355f, 0.42f, -0.06f), V(0.09f, 0.3f, 0.48f), r: 0.03f);
        HP("HairSideR", c, V(0.355f, 0.42f, -0.06f), V(0.09f, 0.3f, 0.48f), r: 0.03f);
        HP("FringeBase", c, V(0, 0.5f, 0.255f), V(0.72f, 0.11f, 0.11f), r: 0.03f);
        (float x, float len, float w, float rz)[] fr = { (-0.27f, 0.2f, 0.18f, 20), (-0.15f, 0.26f, 0.19f, 14), (-0.02f, 0.24f, 0.18f, 22), (0.11f, 0.27f, 0.18f, 12), (0.23f, 0.22f, 0.16f, 8), (0.32f, 0.17f, 0.13f, 2) };
        for (int i = 0; i < fr.Length; i++)
            Chunk(c, "Fringe" + (i + 1), V(fr[i].x, 0.57f, 0.272f), V(-7 - i % 2 * 3, 0, fr[i].rz), fr[i].w, 0.11f, fr[i].len * lenScale, 0.3f);
        Chunk(c, "Front1", V(-0.18f, 0.63f, 0.12f), V(-62, 0, 10), 0.24f, 0.13f, 0.2f, 0.45f);
        Chunk(c, "Front2", V(0.04f, 0.64f, 0.13f), V(-58, 0, 16), 0.26f, 0.13f, 0.21f, 0.45f);
        Chunk(c, "Front3", V(0.24f, 0.62f, 0.11f), V(-64, 0, 6), 0.22f, 0.12f, 0.19f, 0.45f);
        (float z, float len, float rx, float rz)[] sl = { (0.13f, 0.25f, -6, -9), (-0.02f, 0.28f, 12, -11), (-0.17f, 0.27f, 18, -8) };
        (float z, float len, float rx, float rz)[] sr = { (0.13f, 0.23f, -4, 8), (-0.02f, 0.27f, 10, 12), (-0.17f, 0.28f, 20, 7) };
        for (int i = 0; i < 3; i++)
        {
            Chunk(c, "SideL" + (i + 1), V(-0.37f, 0.58f, sl[i].z), V(sl[i].rx, 0, sl[i].rz), 0.12f, 0.2f, sl[i].len * lenScale, 0.32f);
            Chunk(c, "SideR" + (i + 1), V(0.37f, 0.58f, sr[i].z), V(sr[i].rx, 0, sr[i].rz), 0.12f, 0.2f, sr[i].len * lenScale, 0.32f);
        }
        float[] bz = { -9, 4, -3, 6, 10 };
        for (int i = 0; i < 5; i++)
            Chunk(c, "BackUp" + (i + 1), V(-0.28f + i * 0.14f, 0.64f, -0.3f), V(24 + i % 2 * 6, 0, bz[i]), 0.2f, 0.12f, 0.29f + i % 2 * 0.04f, 0.3f);
        for (int i = 0; i < 4; i++)
            Chunk(c, "BackLow" + (i + 1), V(-0.21f + i * 0.14f, 0.42f, -0.315f), V(9 + i % 2 * 5, 0, -bz[i] * 0.8f), 0.2f, 0.11f, 0.32f - i % 2 * 0.03f, 0.3f);
        (float x, float z, float rx, float rz, float len)[] cr = { (-0.18f, 0.05f, 165, 25, 0.12f), (0.0f, 0.08f, 170, -10, 0.11f), (0.17f, 0.0f, 160, -28, 0.12f), (-0.05f, -0.14f, 140, 8, 0.13f), (0.12f, -0.22f, 125, -15, 0.12f) };
        for (int i = 0; i < cr.Length; i++)
            Chunk(c, "Crown" + (i + 1), V(cr[i].x, 0.56f, cr[i].z), V(cr[i].rx, 0, cr[i].rz), 0.2f, 0.17f, cr[i].len + 0.03f, 0.35f);
        Chunk(c, "FlareR1", V(0.34f, 0.6f, 0.08f), V(0, 0, 115), 0.14f, 0.17f, 0.16f, 0.3f);
        Chunk(c, "FlareR2", V(0.36f, 0.5f, -0.1f), V(0, 0, 100), 0.12f, 0.16f, 0.13f, 0.3f);
        Chunk(c, "FlareL", V(-0.34f, 0.6f, -0.04f), V(0, 0, -112), 0.13f, 0.17f, 0.14f, 0.3f);
    }

    // 단정한 짧은 머리: 옆으로 넘긴 앞머리, 짧은 옆 · 뒤
    static void HairNeat(int c, float sweep = 28f, bool volume = false)
    {
        CapBase(c, volume ? 0.565f : 0.548f);
        HP("HairBack", c, V(0, 0.36f, -0.265f), V(0.73f, 0.42f, 0.11f), r: 0.04f);
        HP("HairSideL", c, V(-0.35f, 0.44f, -0.06f), V(0.08f, 0.24f, 0.46f), r: 0.03f);
        HP("HairSideR", c, V(0.35f, 0.44f, -0.06f), V(0.08f, 0.24f, 0.46f), r: 0.03f);
        HP("FringeBase", c, V(0, 0.51f, 0.255f), V(0.72f, 0.1f, 0.11f), r: 0.03f);
        for (int i = 0; i < 5; i++)
            Chunk(c, "Fringe" + (i + 1), V(-0.28f + i * 0.14f, 0.58f, 0.27f), V(-8, 0, sweep - i * 2), 0.19f, 0.1f, 0.16f + (i % 2) * 0.03f, 0.35f);
        Chunk(c, "Front1", V(-0.12f, 0.64f, 0.12f), V(-60, 0, sweep * 0.6f), 0.3f, 0.13f, 0.2f, 0.5f);
        Chunk(c, "Front2", V(0.15f, 0.63f, 0.12f), V(-62, 0, sweep * 0.5f), 0.28f, 0.12f, 0.19f, 0.5f);
        foreach (int s in new[] { -1, 1 })
            for (int i = 0; i < 2; i++)
                Chunk(c, "Side" + s + i, V(s * 0.365f, 0.57f, 0.08f - i * 0.2f), V(8 + i * 8, 0, s * 8), 0.11f, 0.2f, 0.2f, 0.35f);
        for (int i = 0; i < 4; i++)
            Chunk(c, "Back" + (i + 1), V(-0.22f + i * 0.147f, 0.6f, -0.3f), V(12 + i % 2 * 5, 0, (i - 1.5f) * 4), 0.2f, 0.11f, 0.4f, 0.35f);
        if (volume)
            for (int i = 0; i < 3; i++)
                Chunk(c, "Crown" + i, V(-0.15f + i * 0.15f, 0.58f, -0.05f - i * 0.05f), V(150 - i * 10, 0, 15 - i * 15), 0.2f, 0.17f, 0.12f, 0.4f);
    }

    // 모자 밑 짧은 머리: 옆 · 뒤 · 구레나룻만 (윗머리는 모자가 덮는다)
    static void HairUnderCap(int c)
    {
        HP("HairCap", c, V(0, 0.515f, -0.03f), V(0.7f, 0.07f, 0.58f), r: 0.03f).proxy = true;
        HP("HairBack", c, V(0, 0.4f, -0.265f), V(0.72f, 0.3f, 0.1f), r: 0.035f);
        foreach (int s in new[] { -1, 1 })
        {
            HP("HairSide" + s, c, V(s * 0.348f, 0.43f, -0.07f), V(0.06f, 0.18f, 0.42f), r: 0.02f);
            Chunk(c, "Burn" + s, V(s * 0.345f, 0.45f, 0.14f), V(0, 0, s * 3), 0.06f, 0.1f, 0.13f, 0.6f);
        }
        for (int i = 0; i < 4; i++)
            Chunk(c, "Nape" + i, V(-0.22f + i * 0.147f, 0.3f, -0.29f), V(8, 0, (i - 1.5f) * 4), 0.17f, 0.08f, 0.12f, 0.5f);
    }

    // 바가지 머리 (유치원 친구): 둥근 덩어리, 일자 앞머리
    static void HairBowl(int c)
    {
        HP("HairCap", c, V(0, 0.56f, -0.02f), V(0.78f, 0.17f, 0.66f), r: 0.07f).proxy = true;
        HP("HairBack", c, V(0, 0.33f, -0.275f), V(0.76f, 0.48f, 0.12f), r: 0.05f);
        HP("HairSideL", c, V(-0.365f, 0.38f, -0.05f), V(0.09f, 0.36f, 0.5f), r: 0.04f);
        HP("HairSideR", c, V(0.365f, 0.38f, -0.05f), V(0.09f, 0.36f, 0.5f), r: 0.04f);
        HP("FringeBase", c, V(0, 0.49f, 0.26f), V(0.74f, 0.12f, 0.11f), r: 0.035f);
        for (int i = 0; i < 6; i++)
            Chunk(c, "Fringe" + (i + 1), V(-0.3f + i * 0.12f, 0.56f, 0.275f), V(-6, 0, (i - 2.5f) * 2), 0.15f, 0.1f, 0.2f, 0.6f);
    }

    // 아기 머리: 정수리 몇 가닥. 여자 아기는 위에 작은 묶음과 리본
    static void HairBaby(int c, bool girl)
    {
        HP("HairCap", c, V(0, 0.508f, -0.03f), V(0.5f, 0.03f, 0.42f), r: 0.012f);
        HP("HairFront", c, V(0, 0.49f, 0.2f), V(0.42f, 0.05f, 0.1f), V(-25, 0, 0), 0.015f);
        Chunk(c, "Tuft1", V(0.02f, 0.52f, 0.1f), V(165, 0, -25), 0.11f, 0.09f, 0.11f, 0.3f);
        Chunk(c, "Tuft2", V(-0.09f, 0.52f, 0.02f), V(160, 0, 30), 0.1f, 0.08f, 0.09f, 0.3f);
        Chunk(c, "Tuft3", V(0.1f, 0.52f, -0.06f), V(150, 0, -15), 0.1f, 0.08f, 0.08f, 0.3f);
        Chunk(c, "Tuft4", V(-0.03f, 0.52f, -0.12f), V(140, 0, 10), 0.09f, 0.08f, 0.07f, 0.3f);
        if (girl)
        {
            HP("TopBand", PINK, V(0, 0.6f, -0.02f), V(0.1f, 0.06f, 0.1f), r: 0.02f);
            HP("BowL", PINK, V(-0.08f, 0.62f, -0.02f), V(0.1f, 0.07f, 0.04f), V(0, 0, 15), 0.015f);
            HP("BowR", PINK, V(0.08f, 0.62f, -0.02f), V(0.1f, 0.07f, 0.04f), V(0, 0, -15), 0.015f);
        }
    }

    // 긴 머리: 옆으로 넘긴 앞머리 · 턱까지 오는 옆머리 · 등에 닿는 뒷머리. tail 이면 뒤로 묶는다
    static void HairLong(int c, bool tail, int band = 0, float backLen = 0.76f)
    {
        CapBase(c, 0.552f);
        HP("FringeBase", c, V(0, 0.5f, 0.255f), V(0.72f, 0.1f, 0.11f), r: 0.03f);
        for (int i = 0; i < 5; i++)
            Chunk(c, "Fringe" + (i + 1), V(-0.27f + i * 0.13f, 0.58f, 0.272f), V(-8, 0, 26 - i * 3), 0.18f, 0.1f, 0.2f + (i % 2) * 0.05f, 0.3f);
        Chunk(c, "Front1", V(-0.1f, 0.64f, 0.12f), V(-60, 0, 18), 0.32f, 0.13f, 0.2f, 0.5f);
        Chunk(c, "Front2", V(0.16f, 0.63f, 0.12f), V(-62, 0, 12), 0.28f, 0.12f, 0.19f, 0.5f);
        if (!tail)
        {
            foreach (int s in new[] { -1, 1 })
            {
                HP("SidePanel" + s, c, V(s * 0.362f, 0.27f, -0.02f), V(0.09f, 0.56f, 0.44f), r: 0.035f);
                for (int i = 0; i < 3; i++)
                    Chunk(c, "SideTip" + s + i, V(s * 0.365f, 0.04f, 0.12f - i * 0.14f), V(4 * i, 0, s * 5), 0.1f, 0.15f, 0.12f, 0.35f);
            }
            float y0 = 0.56f - backLen / 2;
            HP("HairBack", c, V(0, y0, -0.285f), V(0.74f, backLen, 0.11f), r: 0.04f);
            for (int i = 0; i < 5; i++)
                Chunk(c, "BackTip" + i, V(-0.28f + i * 0.14f, 0.56f - backLen + 0.04f, -0.29f), V(6, 0, (i - 2) * 5), 0.17f, 0.1f, 0.14f, 0.35f);
        }
        else
        {
            foreach (int s in new[] { -1, 1 })
            {
                HP("SidePanel" + s, c, V(s * 0.358f, 0.4f, -0.04f), V(0.08f, 0.32f, 0.46f), r: 0.03f);
                Chunk(c, "SideLock" + s, V(s * 0.36f, 0.45f, 0.17f), V(-4, 0, s * 4), 0.08f, 0.1f, 0.3f, 0.4f);
            }
            HP("HairBack", c, V(0, 0.34f, -0.275f), V(0.74f, 0.46f, 0.11f), r: 0.04f);
            HP("TailBand", band == 0 ? c : band, V(0, 0.42f, -0.34f), V(0.12f, 0.08f, 0.07f), r: 0.02f);
            Chunk(c, "Tail1", V(0, 0.42f, -0.36f), V(18, 0, 0), 0.17f, 0.15f, 0.42f, 0.35f);
            Chunk(c, "Tail2", V(-0.04f, 0.4f, -0.35f), V(12, 0, 10), 0.12f, 0.11f, 0.36f, 0.3f);
            Chunk(c, "Tail3", V(0.05f, 0.4f, -0.35f), V(14, 0, -9), 0.12f, 0.11f, 0.34f, 0.3f);
        }
    }

    // 단발: 일자 앞머리, 턱 선에서 끝나는 옆 · 뒤
    static void HairBob(int c)
    {
        CapBase(c, 0.55f);
        HP("FringeBase", c, V(0, 0.5f, 0.255f), V(0.72f, 0.1f, 0.11f), r: 0.03f);
        for (int i = 0; i < 5; i++)
            Chunk(c, "Fringe" + (i + 1), V(-0.27f + i * 0.135f, 0.57f, 0.272f), V(-6, 0, (i - 2) * 3), 0.17f, 0.1f, 0.19f, 0.55f);
        foreach (int s in new[] { -1, 1 })
            HP("SidePanel" + s, c, V(s * 0.368f, 0.31f, -0.02f), V(0.1f, 0.48f, 0.46f), V(0, 0, s * -4), 0.04f);
        HP("HairBack", c, V(0, 0.31f, -0.285f), V(0.78f, 0.48f, 0.12f), r: 0.045f);
        HP("BobRim", c, V(0, 0.1f, -0.2f), V(0.8f, 0.07f, 0.26f), r: 0.03f);
        for (int i = 0; i < 5; i++)
            Chunk(c, "BackChunk" + i, V(-0.28f + i * 0.14f, 0.58f, -0.31f), V(10 + i % 2 * 6, 0, (i - 2) * 4), 0.19f, 0.1f, 0.36f + (i % 2) * 0.05f, 0.45f);
        foreach (int s in new[] { -1, 1 })
            Chunk(c, "SideChunk" + s, V(s * 0.385f, 0.56f, 0.12f), V(-4, 0, s * 6), 0.09f, 0.18f, 0.34f, 0.45f);
    }

    // 양갈래 (초등학생 친구)
    static void HairPigtails(int c, int band)
    {
        CapBase(c, 0.55f);
        HP("HairBack", c, V(0, 0.34f, -0.275f), V(0.74f, 0.46f, 0.11f), r: 0.04f);
        HP("FringeBase", c, V(0, 0.5f, 0.255f), V(0.72f, 0.1f, 0.11f), r: 0.03f);
        for (int i = 0; i < 5; i++)
            Chunk(c, "Fringe" + (i + 1), V(-0.27f + i * 0.135f, 0.57f, 0.272f), V(-7, 0, (i - 2) * 4), 0.17f, 0.1f, 0.2f, 0.4f);
        foreach (int s in new[] { -1, 1 })
        {
            HP("SidePanel" + s, c, V(s * 0.358f, 0.42f, -0.04f), V(0.08f, 0.28f, 0.46f), r: 0.03f);
            HP("Band" + s, band, V(s * 0.4f, 0.44f, -0.1f), V(0.07f, 0.1f, 0.1f), r: 0.02f);
            Chunk(c, "Tail" + s, V(s * 0.43f, 0.44f, -0.1f), V(0, 0, s * -22), 0.15f, 0.14f, 0.34f, 0.35f);
        }
    }

    // 쪽 찐 머리 (할머니)
    static void HairBun(int c)
    {
        HP("HairCap", c, V(0, 0.545f, -0.02f), V(0.72f, 0.12f, 0.6f), r: 0.05f).proxy = true;
        HP("FrontBand", c, V(0, 0.525f, 0.24f), V(0.7f, 0.09f, 0.13f), V(-18, 0, 0), 0.04f);
        HP("HairBack", c, V(0, 0.38f, -0.27f), V(0.72f, 0.36f, 0.1f), r: 0.04f);
        foreach (int s in new[] { -1, 1 })
            HP("Side" + s, c, V(s * 0.345f, 0.44f, -0.06f), V(0.05f, 0.18f, 0.42f), r: 0.02f);
        HP("Bun", c, V(0, 0.58f, -0.31f), V(0.27f, 0.23f, 0.22f), r: 0.08f);
        HP("Pin", GOLD, V(0.06f, 0.63f, -0.3f), V(0.22f, 0.02f, 0.02f), V(0, 0, -20), 0.006f);
    }

    // ── 모자 · 소품 (머리) ────────────────────────────
    static void KinderHat(int c)
    {
        var crown = HP("HatCrown", c, V(0, 0.615f, -0.01f), V(0.8f, 0.2f, 0.7f), r: 0.09f);
        crown.taperTop = new Vector2(0.86f, 0.86f);
        HP("HatBrim", c, V(0, 0.53f, 0.02f), V(0.88f, 0.035f, 0.78f), V(-6, 0, 0), 0.016f);
        HP("HatBand", NAVY, V(0, 0.565f, -0.01f), V(0.81f, 0.04f, 0.71f), r: 0.018f);
    }
    static void BallCap(int c, int brim)
    {
        HP("CapCrown", c, V(0, 0.6f, -0.02f), V(0.74f, 0.18f, 0.64f), r: 0.07f);
        HP("CapBrim", brim, V(0, 0.54f, 0.38f), V(0.52f, 0.03f, 0.24f), V(-8, 0, 0), 0.012f);
        HP("CapButton", brim, V(0, 0.695f, -0.02f), V(0.06f, 0.03f, 0.06f), r: 0.01f);
    }
    static void ChefHat()
    {
        HP("HatBand", WHITE, V(0, 0.57f, -0.01f), V(0.72f, 0.12f, 0.62f), r: 0.035f);
        HP("HatPuff", WHITE, V(0, 0.76f, -0.01f), V(0.7f, 0.28f, 0.6f), r: 0.12f);
        HP("PuffL", WHITE, V(-0.18f, 0.9f, 0f), V(0.3f, 0.12f, 0.4f), r: 0.05f);
        HP("PuffR", WHITE, V(0.18f, 0.9f, -0.02f), V(0.3f, 0.12f, 0.4f), r: 0.05f);
    }
    static void Glasses(int c)
    {
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * 0.125f;
            HP("RimTop" + s, c, V(x, 0.29f, 0.292f), V(0.15f, 0.018f, 0.02f), r: 0.005f);
            HP("RimBot" + s, c, V(x, 0.16f, 0.292f), V(0.15f, 0.018f, 0.02f), r: 0.005f);
            HP("RimIn" + s, c, V(x - s * 0.068f, 0.225f, 0.292f), V(0.018f, 0.13f, 0.02f), r: 0.005f);
            HP("RimOut" + s, c, V(x + s * 0.068f, 0.225f, 0.292f), V(0.018f, 0.13f, 0.02f), r: 0.005f);
        }
        HP("Bridge", c, V(0, 0.27f, 0.292f), V(0.09f, 0.016f, 0.02f), r: 0.005f);
    }

    // ── 윗옷 ─────────────────────────────────────────
    static Part TorsoBase(int c, float extendBelow = 0, float flare = 1f)
    {
        float h = 0.38f + extendBelow;
        var p = P("Torso", "Spine", c, T(0, 0.19f - extendBelow / 2, 0), new Vector3(0.52f, h, 0.31f).Scaled(D.torsoW / 0.52f, D.ts, D.torsoD / 0.31f), r: 0.05f * D.g);
        p.taperTop = new Vector2(0.84f, 0.9f);
        if (flare > 1) p.taperBot = new Vector2(flare, Mathf.Lerp(1, flare, 0.6f));
        p.proxy = true;
        return p;
    }
    static void Hem(int c, float extendBelow = 0, float flare = 1f)
        => P("Hem", "Spine", c, T(0, 0.022f - extendBelow, 0), TS(0.545f * flare, 0.044f, 0.335f * Mathf.Lerp(1, flare, 0.6f)), r: 0.016f);
    static void RoundCollar(int c) => P("Collar", "Spine", c, T(0, 0.384f, 0.005f), TS(0.25f, 0.035f, 0.22f), r: 0.012f);

    enum Sleeve { None, Short, Long }
    /// <summary>팔: 소매 길이 · 색, 맨살, 주먹</summary>
    static void Arms(Sleeve sl, int c, int skin, int cuff = -1)
    {
        if (cuff < 0) cuff = c;
        foreach (int s in new[] { -1, 1 })
        {
            string side = s < 0 ? "L" : "R";
            string up = "UpperArm." + side, fo = "Forearm." + side, ha = "Hand." + side;
            if (sl == Sleeve.Short)
            {
                P("Sleeve", up, c, A(0, -0.045f, 0), A(0.165f, 0.13f, 0.165f), r: 0.04f).proxy = true;
                P("SleeveCuff", up, cuff, A(0, -0.108f, 0), A(0.178f, 0.032f, 0.178f), r: 0.012f);
                P("UpperArm", up, skin, A(0, -0.14f, 0), A(0.115f, 0.1f, 0.115f), r: 0.03f);
                P("Forearm", fo, skin, A(0, -0.065f, 0), A(0.11f, 0.15f, 0.11f), r: 0.03f).proxy = true;
            }
            else if (sl == Sleeve.Long)
            {
                P("Sleeve", up, c, A(0, -0.085f, 0), A(0.155f, 0.21f, 0.155f), r: 0.04f).proxy = true;
                P("SleeveLow", fo, c, A(0, -0.06f, 0), A(0.142f, 0.15f, 0.142f), r: 0.035f).proxy = true;
                P("SleeveCuff", fo, cuff, A(0, -0.13f, 0), A(0.152f, 0.035f, 0.152f), r: 0.012f);
            }
            else
            {
                P("UpperArm", up, skin, A(0, -0.09f, 0), A(0.12f, 0.2f, 0.12f), r: 0.035f).proxy = true;
                P("Forearm", fo, skin, A(0, -0.065f, 0), A(0.11f, 0.15f, 0.11f), r: 0.03f).proxy = true;
            }
            P("Fist", ha, skin, A(0, -0.075f, 0.005f), Vector3.one * D.fist, r: 0.045f * D.g).proxy = true;
        }
    }

    static void Jersey()
    {
        TorsoBase(NAVY);
        Hem(ORANGE);
        foreach (int s in new[] { -1, 1 })
        {
            P("SideStripe", "Spine", ORANGE, T(s * 0.244f, 0.20f, 0), TS(0.03f, 0.31f, 0.11f), V(0, 0, s * 6.3f), 0.01f);
            foreach (int f in new[] { -1, 1 })
                P("Armhole", "Spine", ORANGE, T(s * 0.207f, 0.30f, f * 0.146f), TS(0.045f, 0.19f, 0.03f), V(0, 0, s * 16f), 0.01f);
            P("Strap", "Spine", ORANGE, T(s * 0.172f, 0.383f, 0), TS(0.085f, 0.03f, 0.29f), r: 0.012f);
            P("VNeck", "Spine", ORANGE, T(s * 0.052f, 0.325f, 0.147f), TS(0.042f, 0.16f, 0.03f), V(0, 0, -s * 45f), 0.01f);
        }
        var tee = P("TeeV", "Spine", WHITE, T(0, 0.335f, 0.128f), TS(0.2f, 0.11f, 0.04f), r: 0.01f);
        tee.taperBot = new Vector2(0.08f, 1f);
        P("TeeCollar", "Spine", WHITE, T(0, 0.384f, 0.01f), TS(0.2f, 0.028f, 0.2f), r: 0.01f);
    }
    static void Wristbands(int c, bool chevron)
    {
        foreach (string side in new[] { "L", "R" })
            P("Wristband", "Forearm." + side, c, A(0, -0.122f, 0), A(0.138f, 0.068f, 0.138f), r: 0.02f).proxy = true;
        if (!chevron) return;
        foreach (float zt in new[] { 0.034f, -0.004f })
            foreach (int u in new[] { -1, 1 })
                P("Chevron", "Forearm.L", ORANGE, A(-0.072f, -0.122f + u * 0.011f, zt - 0.012f), A(0.012f, 0.032f, 0.008f), V(u * 55f, 0, 0), 0.003f);
    }
    static void Tee(int c, int trim, bool chestStripe = false, bool longSleeve = false, int skin = SKIN)
    {
        TorsoBase(c);
        Hem(c);
        RoundCollar(trim);
        if (chestStripe)
            P("ChestStripe", "Spine", trim, T(0, 0.25f, 0), TS(0.505f, 0.05f, 0.312f), r: 0.012f).taperTop = new Vector2(0.97f, 0.98f);
        Arms(longSleeve ? Sleeve.Long : Sleeve.Short, c, skin, trim);
    }
    static void Blazer(int c, int shirt, int tie, bool ribbon, int skin)
    {
        TorsoBase(c, 0.07f);
        Hem(c, 0.07f);
        var v = P("ShirtV", "Spine", shirt, T(0, 0.31f, 0.13f), TS(0.24f, 0.16f, 0.045f), r: 0.01f);
        v.taperBot = new Vector2(0.1f, 1f);
        P("ShirtCollar", "Spine", shirt, T(0, 0.385f, 0.01f), TS(0.26f, 0.04f, 0.22f), r: 0.012f);
        foreach (int s in new[] { -1, 1 })
            P("Lapel", "Spine", Shade(c, 0.8f), T(s * 0.075f, 0.3f, 0.15f), TS(0.06f, 0.2f, 0.03f), V(0, 0, -s * 22f), 0.01f);
        if (ribbon)
        {
            foreach (int s in new[] { -1, 1 })
                P("Ribbon", "Spine", tie, T(s * 0.04f, 0.355f, 0.165f), TS(0.07f, 0.05f, 0.025f), V(0, 0, s * 15), 0.01f);
            P("RibbonKnot", "Spine", tie, T(0, 0.355f, 0.172f), TS(0.03f, 0.035f, 0.025f), r: 0.008f);
        }
        else
        {
            P("TieKnot", "Spine", tie, T(0, 0.36f, 0.16f), TS(0.045f, 0.04f, 0.025f), r: 0.008f);
            var t = P("Tie", "Spine", tie, T(0, 0.28f, 0.158f), TS(0.06f, 0.13f, 0.02f), r: 0.006f);
            t.taperTop = new Vector2(0.6f, 1f);
            P("TieStripe", "Spine", Shade(tie, 1.35f), T(0, 0.3f, 0.17f), TS(0.055f, 0.015f, 0.012f), V(0, 0, 30), 0.003f);
        }
        P("Button1", "Spine", GOLD, T(0, 0.15f, 0.158f), TS(0.025f, 0.025f, 0.015f), r: 0.006f);
        P("Button2", "Spine", GOLD, T(0, 0.07f, 0.16f), TS(0.025f, 0.025f, 0.015f), r: 0.006f);
        P("Pocket", "Spine", Shade(c, 0.8f), T(-0.13f, 0.27f, 0.145f), TS(0.09f, 0.015f, 0.02f), r: 0.004f);
        Arms(Sleeve.Long, c, skin, shirt);
    }
    static void Vest(int vest, int shirt, int ribbon, int skin)
    {
        TorsoBase(shirt);
        var front = P("VestFront", "Spine", vest, T(0, 0.16f, 0.004f), TS(0.535f, 0.33f, 0.325f), r: 0.03f);
        front.taperTop = new Vector2(0.86f, 0.92f);
        var v = P("VestV", "Spine", shirt, T(0, 0.3f, 0.15f), TS(0.2f, 0.16f, 0.03f), r: 0.008f);
        v.taperBot = new Vector2(0.1f, 1f);
        P("Collar", "Spine", shirt, T(0, 0.385f, 0.01f), TS(0.26f, 0.04f, 0.22f), r: 0.012f);
        foreach (int s in new[] { -1, 1 })
            P("Ribbon", "Spine", ribbon, T(s * 0.04f, 0.36f, 0.16f), TS(0.07f, 0.05f, 0.025f), V(0, 0, s * 15), 0.01f);
        P("RibbonKnot", "Spine", ribbon, T(0, 0.36f, 0.168f), TS(0.03f, 0.035f, 0.025f), r: 0.008f);
        Arms(Sleeve.Short, shirt, skin);
    }
    static void Hoodie(int c, int trim, int skin)
    {
        TorsoBase(c, 0.04f);
        Hem(Shade(c, 0.85f), 0.04f);
        P("Pocket", "Spine", Shade(c, 0.9f), T(0, 0.08f, 0.155f), TS(0.3f, 0.12f, 0.03f), r: 0.015f);
        P("Hood", "Spine", c, T(0, 0.37f, -0.13f), TS(0.42f, 0.14f, 0.12f), V(-15, 0, 0), 0.04f);
        P("HoodRim", "Spine", Shade(c, 0.85f), T(0, 0.38f, 0.0f), TS(0.36f, 0.05f, 0.25f), r: 0.02f);
        foreach (int s in new[] { -1, 1 })
            P("String", "Spine", trim, T(s * 0.05f, 0.31f, 0.162f), TS(0.015f, 0.1f, 0.015f), r: 0.004f);
        Arms(Sleeve.Long, c, skin, Shade(c, 0.85f));
    }
    static void Cardigan(int c, int inner, int skin, bool buttons = true)
    {
        TorsoBase(c, 0.03f);
        Hem(c, 0.03f);
        var v = P("InnerV", "Spine", inner, T(0, 0.29f, 0.135f), TS(0.2f, 0.2f, 0.04f), r: 0.008f);
        v.taperBot = new Vector2(0.15f, 1f);
        P("Placket", "Spine", Shade(c, 0.85f), T(0, 0.1f, 0.157f), TS(0.03f, 0.2f, 0.015f), r: 0.005f);
        if (buttons)
            for (int i = 0; i < 3; i++)
                P("Button" + i, "Spine", CREAM, T(0.02f, 0.04f + i * 0.07f, 0.165f), TS(0.025f, 0.025f, 0.015f), r: 0.006f);
        Arms(Sleeve.Long, c, skin, Shade(c, 0.85f));
    }
    static void ChefCoat(int skin)
    {
        TorsoBase(WHITE, 0.08f);
        Hem(WHITE, 0.08f);
        P("MandarinCollar", "Spine", WHITE, T(0, 0.39f, 0.005f), TS(0.26f, 0.05f, 0.23f), r: 0.012f);
        for (int i = 0; i < 3; i++)
            foreach (int s in new[] { -1, 1 })
                P("Button", "Spine", BLACK, T(s * 0.07f, 0.12f + i * 0.08f, 0.16f), TS(0.025f, 0.025f, 0.015f), r: 0.006f);
        Arms(Sleeve.Long, WHITE, skin, WHITE);
    }
    static void Track(int c, int stripe, int skin)
    {
        TorsoBase(c, 0.03f);
        Hem(Shade(c, 0.85f), 0.03f);
        P("Zip", "Spine", stripe, T(0, 0.19f, 0.158f), TS(0.02f, 0.36f, 0.012f), r: 0.004f);
        P("StandCollar", "Spine", c, T(0, 0.395f, 0.005f), TS(0.27f, 0.06f, 0.24f), r: 0.015f);
        Arms(Sleeve.Long, c, skin, Shade(c, 0.85f));
        foreach (string side in new[] { "L", "R" })
        {
            float sx = side == "L" ? -1 : 1;
            P("ArmStripe", "UpperArm." + side, stripe, A(sx * 0.079f, -0.09f, 0), A(0.012f, 0.2f, 0.03f), r: 0.004f);
            P("ArmStripe2", "Forearm." + side, stripe, A(sx * 0.072f, -0.06f, 0), A(0.012f, 0.15f, 0.03f), r: 0.004f);
        }
    }
    static void DenimJacket(int c, int inner, int skin)
    {
        TorsoBase(inner);
        foreach (int s in new[] { -1, 1 })
        {
            var panel = P("Panel", "Spine", c, T(s * 0.15f, 0.19f, 0.004f), TS(0.245f, 0.39f, 0.322f), r: 0.03f);
            panel.taperTop = new Vector2(0.84f, 0.92f);
            P("ChestPocket", "Spine", Shade(c, 0.85f), T(s * 0.14f, 0.27f, 0.16f), TS(0.09f, 0.07f, 0.015f), r: 0.006f);
            P("CollarFlap", "Spine", c, T(s * 0.1f, 0.37f, 0.12f), TS(0.12f, 0.06f, 0.05f), V(0, 0, s * -25), 0.01f);
        }
        P("JacketHem", "Spine", Shade(c, 0.85f), T(0, 0.022f, 0), TS(0.55f, 0.044f, 0.34f), r: 0.016f);
        Arms(Sleeve.Long, c, skin, Shade(c, 0.85f));
    }
    static void Onesie(int c, int trim, int skin)
    {
        TorsoBase(c);
        RoundCollar(trim);
        for (int i = 0; i < 3; i++)
            P("Snap" + i, "Spine", trim, T(0, 0.08f + i * 0.09f, 0.158f), TS(0.03f, 0.03f, 0.015f), r: 0.007f);
        Arms(Sleeve.Short, c, skin, trim);
    }
    static void Smock(int c, int collar, int skin)
    {
        TorsoBase(c, 0.1f, 1.07f);
        Hem(collar, 0.1f, 1.07f);
        foreach (int s in new[] { -1, 1 })
            P("CollarFlap", "Spine", collar, T(s * 0.07f, 0.36f, 0.14f), TS(0.13f, 0.05f, 0.04f), V(0, 0, s * -12), 0.015f);
        P("Pocket", "Spine", collar, T(0.1f, 0.06f, 0.165f), TS(0.1f, 0.09f, 0.02f), r: 0.012f);
        P("NameTag", "Spine", WHITE, T(-0.12f, 0.25f, 0.155f), TS(0.1f, 0.06f, 0.015f), r: 0.008f);
        Arms(Sleeve.Short, c, skin, collar);
    }
    static void Apron(int c, bool tall)
    {
        var bib = P("ApronBib", "Spine", c, T(0, tall ? 0.2f : 0.06f, 0.17f), TS(0.36f, tall ? 0.36f : 0.12f, 0.025f), r: 0.008f);
        bib.taperTop = new Vector2(0.85f, 1f);
        P("ApronSkirt", "Hips", c, L(0, -0.05f, 0.175f), new Vector3(0.48f * D.g, 0.32f * D.ls, 0.025f), r: 0.008f);
        P("ApronTie", "Spine", c, T(0, 0.05f, 0), TS(0.54f, 0.03f, 0.335f), r: 0.008f);
        if (tall) P("ApronStrap", "Spine", c, T(0, 0.385f, 0), TS(0.3f, 0.02f, 0.25f), r: 0.006f);
        P("ApronPocket", "Hips", Shade(c, 0.85f), L(0.08f, -0.08f, 0.19f), new Vector3(0.14f * D.g, 0.08f * D.ls, 0.015f), r: 0.006f);
    }
    static void Backpack(int c, int trim)
    {
        P("Pack", "Spine", c, T(0, 0.2f, -0.24f), TS(0.4f, 0.34f, 0.17f), r: 0.04f);
        P("PackFlap", "Spine", trim, T(0, 0.3f, -0.33f), TS(0.36f, 0.14f, 0.03f), r: 0.015f);
        foreach (int s in new[] { -1, 1 })
            P("Strap", "Spine", trim, T(s * 0.13f, 0.25f, 0.158f), TS(0.05f, 0.26f, 0.015f), r: 0.006f);
    }
    static void Whistle()
    {
        P("Cord", "Spine", RED, T(0, 0.3f, 0.157f), TS(0.015f, 0.14f, 0.012f), r: 0.004f);
        P("Whistle", "Spine", GREY, T(0, 0.22f, 0.168f), TS(0.05f, 0.03f, 0.035f), r: 0.008f);
    }

    // ── 아래옷 · 다리 ─────────────────────────────────
    enum Lower { Shorts, Pants, Skirt, Onesie }
    static void Legs(Lower lo, int c, int trim, int skin, float skirtLen = 0.26f)
    {
        var pel = P("Pelvis", "Hips", c, L(0, 0.05f, 0), new Vector3(0.5f * D.g * (D.female ? 0.95f : 1f), 0.17f * D.ls, 0.3f * D.g), r: 0.045f * D.g);
        pel.proxy = true;
        if (lo == Lower.Skirt)
        {
            var sk = P("Skirt", "Hips", c, L(0, 0.06f - skirtLen / 2, 0), new Vector3(0.52f * D.g, skirtLen * D.ls + 0.12f * D.ls, 0.33f * D.g), r: 0.03f);
            sk.taperBot = new Vector2(1.22f, 1.18f);
            if (trim != c) { var b = P("SkirtHem", "Hips", trim, L(0, 0.06f - skirtLen - 0.04f, 0), new Vector3(0.52f * D.g * 1.23f, 0.03f * D.ls, 0.33f * D.g * 1.19f), r: 0.01f); }
        }
        foreach (int s in new[] { -1, 1 })
        {
            string side = s < 0 ? "L" : "R";
            string th = "Thigh." + side, sh = "Shin." + side;
            switch (lo)
            {
                case Lower.Shorts:
                    P("ShortsLeg", th, c, L(0, -0.09f, 0), L(0.235f, 0.22f, 0.27f), r: 0.035f).proxy = true;
                    P("ShortsHem", th, trim, L(0, -0.195f, 0), L(0.25f, 0.04f, 0.285f), r: 0.013f);
                    if (trim != c) P("ShortsStripe", th, trim, L(s * 0.12f, -0.085f, 0), L(0.024f, 0.19f, 0.065f), r: 0.008f);
                    break;
                case Lower.Skirt:
                    P("Thigh", th, skin, L(0, -0.1f, 0), L(0.14f, 0.2f, 0.15f), r: 0.035f).proxy = true;
                    break;
                default: // Pants · Onesie: 발목까지
                    P("PantsLeg", th, c, L(0, -0.095f, 0), L(0.2f, 0.23f, 0.23f), r: 0.035f).proxy = true;
                    P("PantsShin", sh, c, L(0, -0.12f, 0), L(0.17f, 0.25f, 0.18f), r: 0.035f);
                    P("PantsCuff", sh, lo == Lower.Onesie ? trim : Shade(c, 0.85f), L(0, -0.225f, 0), L(0.18f, 0.04f, 0.19f), r: 0.012f);
                    break;
            }
        }
    }
    enum SockH { None, Ankle, Crew, Knee }
    static void Socks(SockH h, int c, int stripe, int skin)
    {
        float top = h switch { SockH.Knee => -0.01f, SockH.Crew => -0.065f, SockH.Ankle => -0.19f, _ => -0.2f };
        foreach (string side in new[] { "L", "R" })
        {
            string sh = "Shin." + side;
            if (top < -0.02f) P("Shin", sh, skin, L(0, top / 2 + 0.005f, 0), L(0.13f, -top + 0.03f, 0.13f), r: 0.03f);
            if (h == SockH.None) continue;
            float bot = -0.235f;
            P("Sock", sh, c, L(0, (top + bot) / 2, 0), L(0.145f, top - bot, 0.145f), r: 0.03f);
            if (stripe >= 0)
            {
                P("SockStripe1", sh, stripe, L(0, top - 0.02f, 0), L(0.156f, 0.022f, 0.156f), r: 0.007f);
                P("SockStripe2", sh, stripe, L(0, top - 0.055f, 0), L(0.156f, 0.022f, 0.156f), r: 0.007f);
            }
        }
    }
    enum Shoe { Sneaker, Loafer, Bootie, Flat }
    static void Shoes(Shoe type, int main, int accent, int sole = -1)
    {
        if (sole < 0) sole = WHITE;
        foreach (int s in new[] { -1, 1 })
        {
            string f = "Foot." + (s < 0 ? "L" : "R");
            switch (type)
            {
                case Shoe.Sneaker:
                    P("ShoeUpper", f, main, L(0, 0.004f, -0.035f), L(0.3f, 0.16f, 0.25f), r: 0.06f * D.g).proxy = true;
                    P("ToeBox", f, main, L(0, -0.028f, 0.145f), L(0.29f, 0.104f, 0.27f), r: 0.05f * D.g).proxy = true;
                    P("Sole", f, sole, L(0, -0.093f, 0.06f), L(0.31f, 0.054f, 0.44f), r: 0.018f);
                    P("SoleLine", f, accent, L(0, -0.104f, 0.06f), L(0.314f, 0.012f, 0.444f), r: 0.004f);
                    P("ShoeSwoosh", f, accent, L(s * 0.151f, -0.025f, 0.04f), L(0.02f, 0.045f, 0.26f), V(-12, 0, 0), 0.008f);
                    P("ShoeSwooshIn", f, accent, L(-s * 0.151f, -0.025f, 0.04f), L(0.02f, 0.045f, 0.26f), V(-12, 0, 0), 0.008f);
                    P("Tongue", f, accent, L(0, 0.055f, 0.085f), L(0.13f, 0.03f, 0.12f), V(28, 0, 0), 0.01f);
                    P("ToeCap", f, accent, L(0, -0.05f, 0.272f), L(0.2f, 0.035f, 0.03f), r: 0.01f);
                    P("HeelTab", f, accent, L(0, 0.035f, -0.142f), L(0.12f, 0.085f, 0.03f), r: 0.01f);
                    P("Collar", f, main, L(0, 0.072f, -0.035f), L(0.19f, 0.04f, 0.2f), r: 0.016f);
                    break;
                case Shoe.Loafer:
                case Shoe.Flat:
                    bool loafer = type == Shoe.Loafer;
                    P("ShoeUpper", f, main, L(0, -0.03f, 0.05f), L(0.28f, loafer ? 0.12f : 0.09f, 0.42f), r: 0.045f * D.g).proxy = true;
                    P("Sole", f, sole, L(0, -0.1f, 0.05f), L(0.29f, 0.04f, 0.43f), r: 0.014f);
                    P("Strap", f, accent, L(0, loafer ? 0.03f : 0.0f, 0.12f), L(0.285f, 0.03f, 0.06f), r: 0.01f);
                    break;
                case Shoe.Bootie:
                    P("Bootie", f, main, L(0, -0.02f, 0.05f), L(0.235f, 0.18f, 0.38f), r: 0.08f * D.g).proxy = true;
                    P("BootieCuff", f, accent, L(0, 0.07f, -0.02f), L(0.2f, 0.05f, 0.22f), r: 0.02f);
                    P("Sole", f, accent, L(0, -0.105f, 0.05f), L(0.225f, 0.025f, 0.37f), r: 0.01f);
                    break;
            }
        }
    }
    static void Cane()
    {
        // 왼손에 쥔 지팡이 (오른손은 인사): 손에서 땅까지
        float len = D.hip + 0.03f + D.shoulderY - D.upper - D.fore - 0.04f;
        P("Cane", "Hand.L", BROWNSHOE, A(0, -0.075f, 0.06f) - new Vector3(0, len / 2 - 0.05f, 0), new Vector3(0.035f, len, 0.035f), r: 0.012f);
        P("CaneTop", "Hand.L", BROWNSHOE, A(0, -0.02f, 0.06f), new Vector3(0.05f, 0.05f, 0.12f), r: 0.015f);
    }
    static void Book(int c)
    {
        P("Book", "Hand.L", c, A(0.02f, -0.13f, 0.02f), A(0.05f, 0.2f, 0.15f), r: 0.008f);
        P("Pages", "Hand.L", CREAM, A(0.02f, -0.13f, 0.02f), A(0.035f, 0.185f, 0.155f), r: 0.004f);
    }

    static int Shade(int hex, float m)
    {
        int r = Mathf.Clamp((int)(((hex >> 16) & 255) * m), 0, 255), g = Mathf.Clamp((int)(((hex >> 8) & 255) * m), 0, 255), b = Mathf.Clamp((int)((hex & 255) * m), 0, 255);
        return (r << 16) | (g << 8) | b;
    }

    // ── 피규어 목록 ──────────────────────────────────
    class Spec
    {
        public string id; public bool hero;
        public float H = 1.7f, k = 1, leg = 0.553f, g = 1; public bool female;
        public System.Action build;
    }
    // 시기별 몸: 머리 배율 · 다리 비율 · 굵기
    static Spec S(string id, bool hero, StageBody b, bool female, System.Action build)
        => new Spec { id = id, hero = hero, k = b.k, leg = b.leg, g = b.g, H = b.H, female = female, build = build };
    struct StageBody { public float k, leg, g, H; public StageBody(float k, float leg, float g, float H = 1.7f) { this.k = k; this.leg = leg; this.g = g; this.H = H; } }
    static readonly StageBody BABY = new(1.27f, 0.43f, 1.14f), KINDER = new(1.17f, 0.47f, 1.04f), ELEM = new(1.09f, 0.51f, 0.98f),
        MIDDLE = new(1.04f, 0.54f, 0.97f), HIGH = new(1f, 0.553f, 1f), UNI = new(0.94f, 0.56f, 1f), ADULT = new(0.89f, 0.57f, 1.02f),
        STOCKY = new(0.9f, 0.56f, 1.12f), ELDER = new(0.92f, 0.54f, 1f, 1.58f);

    static List<Spec> Specs() => new()
    {
        // 주인공: 아기 · 유치원 · 초등 · 중학 · 고등 · 대학, 남/여
        S("hero-baby-boy", true, BABY, false, () => { HeadAndFace(SKIN, 0.2f, 0.135f); HairBaby(BABYHAIR, false); Onesie(MINT, WHITE, SKIN); Legs(Lower.Onesie, MINT, WHITE, SKIN); Shoes(Shoe.Bootie, WHITE, MINT); }),
        S("hero-baby-girl", true, BABY, true, () => { HeadAndFace(SKIN, 0.2f, 0.135f); HairBaby(BABYHAIR, true); Onesie(PINK, WHITE, SKIN); Legs(Lower.Onesie, PINK, WHITE, SKIN); Shoes(Shoe.Bootie, WHITE, PINK); }),
        S("hero-kinder-boy", true, KINDER, false, () => { HeadAndFace(SKIN, 0.21f, 0.13f); HairNeat(HAIR, 18); KinderHat(YELLOW); Smock(SKY, YELLOW, SKIN); Legs(Lower.Shorts, NAVY, NAVY, SKIN); Socks(SockH.Crew, WHITE, -1, SKIN); Shoes(Shoe.Sneaker, WHITE, YELLOW); }),
        S("hero-kinder-girl", true, KINDER, true, () => { HeadAndFace(SKIN, 0.21f, 0.13f); HairBob(BROWN); KinderHat(YELLOW); Smock(SKY, YELLOW, SKIN); Legs(Lower.Skirt, NAVY, NAVY, SKIN, 0.2f); Socks(SockH.Crew, WHITE, -1, SKIN); Shoes(Shoe.Sneaker, WHITE, PINK); }),
        S("hero-elementary-boy", true, ELEM, false, () => { HeadAndFace(SKIN, 0.215f); HairSpiky(HAIR, 0.85f); Tee(RED, WHITE, true); Legs(Lower.Shorts, NAVY, NAVY, SKIN); Socks(SockH.Crew, WHITE, RED, SKIN); Shoes(Shoe.Sneaker, WHITE, RED); Backpack(NAVY, YELLOW); }),
        S("hero-elementary-girl", true, ELEM, true, () => { HeadAndFace(SKIN, 0.215f); HairLong(BROWN, true, YELLOW); Tee(MINT, WHITE, true); Legs(Lower.Skirt, DENIM, DENIM, SKIN, 0.22f); Socks(SockH.Crew, WHITE, MINT, SKIN); Shoes(Shoe.Sneaker, WHITE, MINT); Backpack(CORAL, YELLOW); }),
        S("hero-middle-boy", true, MIDDLE, false, () => { HeadAndFace(SKIN); HairNeat(HAIR); Blazer(NAVY, WHITE, RED, false, SKIN); Legs(Lower.Pants, GREYCLOTH, GREYCLOTH, SKIN); Shoes(Shoe.Loafer, BLACK, BLACK, BLACK); }),
        S("hero-middle-girl", true, MIDDLE, true, () => { HeadAndFace(SKIN); HairLong(HAIR, false, 0, 0.7f); Blazer(NAVY, WHITE, RED, true, SKIN); Legs(Lower.Skirt, GREYCLOTH, NAVY, SKIN, 0.27f); Socks(SockH.Knee, NAVY, -1, SKIN); Shoes(Shoe.Loafer, BLACK, BLACK, BLACK); }),
        // 고등학생 남자는 BuildHero 의 HeroHigh 프리팹 (승인된 첫 피규어) 을 그대로 쓴다
        S("hero-high-girl", true, HIGH, true, () => { HeadAndFace(SKIN); HairLong(HAIR, true, ORANGE); Jersey(); Arms(Sleeve.Short, WHITE, SKIN); Wristbands(NAVY, true); Legs(Lower.Shorts, NAVY, ORANGE, SKIN); Socks(SockH.Crew, WHITE, NAVY, SKIN); Shoes(Shoe.Sneaker, WHITE, ORANGE); }),
        S("hero-university-boy", true, UNI, false, () => { HeadAndFace(SKIN); HairNeat(HAIR, 20, true); Hoodie(GREYCLOTH, WHITE, SKIN); Legs(Lower.Pants, DENIM, DENIM, SKIN); Shoes(Shoe.Sneaker, WHITE, ORANGE); }),
        S("hero-university-girl", true, UNI, true, () => { HeadAndFace(SKIN); HairLong(BROWN, false, 0, 0.82f); Cardigan(CREAM, NAVY, SKIN); Legs(Lower.Pants, LIGHTDENIM, LIGHTDENIM, SKIN); Shoes(Shoe.Sneaker, WHITE, CORAL); }),
        // 단계 친구 (dialogue.json friends)
        S("npc-mom", false, ADULT, true, () => { HeadAndFace(SKIN); HairLong(AUBURN, true, CORAL); Cardigan(CORAL, WHITE, SKIN, false); Legs(Lower.Pants, DENIM, DENIM, SKIN); Shoes(Shoe.Flat, CREAM, CORAL, BROWNSHOE); }),
        S("npc-minjun", false, KINDER, false, () => { HeadAndFace(SKIN2, 0.21f, 0.13f); HairBowl(BROWN); KinderHat(YELLOW); Tee(ORANGE, NAVY, true); Legs(Lower.Shorts, KHAKI, KHAKI, SKIN2); Socks(SockH.Crew, WHITE, -1, SKIN2); Shoes(Shoe.Sneaker, NAVY, YELLOW); }),
        S("npc-seoyeon", false, ELEM, true, () => { HeadAndFace(SKIN, 0.215f); HairPigtails(HAIR, PINK); Tee(LAVENDER, WHITE, true); Legs(Lower.Skirt, PINK, WHITE, SKIN, 0.22f); Socks(SockH.Crew, WHITE, PINK, SKIN); Shoes(Shoe.Sneaker, PINK, WHITE); Backpack(PINK, WHITE); }),
        S("npc-jiho", false, MIDDLE, false, () => { HeadAndFace(SKIN2); HairNeat(BROWN, -24); Glasses(BLACK); Blazer(NAVY, WHITE, RED, false, SKIN2); Legs(Lower.Pants, GREYCLOTH, GREYCLOTH, SKIN2); Shoes(Shoe.Loafer, BLACK, BLACK, BLACK); }),
        S("npc-yuna", false, HIGH, true, () => { HeadAndFace(SKIN); HairLong(HAIR, false, 0, 0.8f); Vest(NAVY, WHITE, RED, SKIN); Legs(Lower.Skirt, GREYCLOTH, NAVY, SKIN, 0.26f); Socks(SockH.Knee, NAVY, -1, SKIN); Shoes(Shoe.Loafer, BLACK, BLACK, BLACK); }),
        S("npc-doyun", false, UNI, false, () => { HeadAndFace(SKIN3); HairNeat(HAIR, 15, true); Glasses(BROWNSHOE); DenimJacket(DENIM, WHITE, SKIN3); Legs(Lower.Pants, KHAKI, KHAKI, SKIN3); Shoes(Shoe.Sneaker, WHITE, GREEN); }),
        // 주민 (residents.json)
        S("npc-baker", false, STOCKY, false, () => { HeadAndFace(SKIN2); HairUnderCap(BROWN); ChefHat(); ChefCoat(SKIN2); Apron(BROWNSHOE, false); Legs(Lower.Pants, BLACK, BLACK, SKIN2); Shoes(Shoe.Loafer, BLACK, BLACK, BLACK); }),
        S("npc-librarian", false, ADULT, true, () => { HeadAndFace(SKIN); HairBob(BROWN); Glasses(BLACK); Cardigan(GREEN, CREAM, SKIN); Legs(Lower.Skirt, KHAKI, KHAKI, SKIN, 0.36f); Socks(SockH.None, WHITE, -1, SKIN); Shoes(Shoe.Flat, BROWNSHOE, BROWNSHOE, BLACK); Book(RED); }),
        S("npc-grandma", false, ELDER, true, () => { HeadAndFace(SKIN2, 0.215f, 0.125f, 0.85f); HairBun(GREY); Cardigan(PURPLE, CREAM, SKIN2); Legs(Lower.Skirt, NAVY, NAVY, SKIN2, 0.36f); Socks(SockH.None, WHITE, -1, SKIN2); Shoes(Shoe.Flat, BLACK, BLACK, BLACK); Cane(); }),
        S("npc-coach", false, STOCKY, false, () => { HeadAndFace(SKIN3); HairUnderCap(HAIR); BallCap(NAVY, ORANGE); Track(NAVY, WHITE, SKIN3); Whistle(); Legs(Lower.Pants, NAVY, NAVY, SKIN3); Shoes(Shoe.Sneaker, WHITE, NAVY); }),
        S("npc-cafe", false, ADULT, true, () => { HeadAndFace(SKIN); HairLong(BROWN, true, BLACK); Tee(WHITE, BLACK, true, true); Apron(BLACK, true); Legs(Lower.Pants, BLACK, BLACK, SKIN); Shoes(Shoe.Sneaker, BLACK, WHITE); }),
    };

    // ── 메시 ─────────────────────────────────────────
    static readonly float[] BandBig = { 1f, Mathf.Tan(30 * Mathf.Deg2Rad), Mathf.Tan(15 * Mathf.Deg2Rad), 0f };
    static readonly float[] BandMid = { 1f, Mathf.Tan(22.5f * Mathf.Deg2Rad), 0f };
    static readonly float[] BandSmall = { 1f, 0f };

    static void AddBox(Part p, Matrix4x4 toMesh, List<Vector3> V, List<Vector3> N, List<int> T)
    {
        Vector3 h = p.size / 2;
        float mn = Mathf.Min(h.x, Mathf.Min(h.y, h.z));
        float r = p.radius > 0 ? p.radius : Mathf.Min(0.03f, mn * 0.5f);
        r = Mathf.Min(r, mn * 0.95f);
        Vector3 inner = h - Vector3.one * r;
        // 친구 · 주민(lowDetail)은 화면에서 작게 보여서 둥근 모서리 띠를 한 단계씩 줄인다: 큰 것 2칸, 작은 줄 · 단추는 1칸
        var band = lowDetail ? (r >= 0.03f ? BandMid : BandSmall) : r >= 0.035f ? BandBig : r >= 0.012f ? BandMid : BandSmall;
        float[] Coords(float ii)
        {
            var c = new List<float>();
            foreach (var t in band) c.Add(-ii - r * t);
            for (int i = band.Length - 1; i >= 0; i--) c.Add(ii + r * band[i]);
            return c.ToArray();
        }
        var cx = Coords(inner.x); var cy = Coords(inner.y); var cz = Coords(inner.z);
        var rot = Quaternion.Euler(p.euler);
        for (int axis = 0; axis < 3; axis++)
            for (int sg = -1; sg <= 1; sg += 2)
            {
                int b = (axis + 1) % 3, c = (axis + 2) % 3;
                float[] ub = b == 0 ? cx : b == 1 ? cy : cz, uc = c == 0 ? cx : c == 1 ? cy : cz;
                int start = V.Count, n = ub.Length;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        var q = Vector3.zero;
                        q[axis] = sg * h[axis]; q[b] = ub[i]; q[c] = uc[j];
                        var cl = new Vector3(Mathf.Clamp(q.x, -inner.x, inner.x), Mathf.Clamp(q.y, -inner.y, inner.y), Mathf.Clamp(q.z, -inner.z, inner.z));
                        var dir = (q - cl).normalized;
                        var pos = cl + dir * r;
                        float t = (pos.y + h.y) / (2 * h.y);
                        float sx = Mathf.Lerp(p.taperBot.x, p.taperTop.x, t), sz = Mathf.Lerp(p.taperBot.y, p.taperTop.y, t);
                        float dsx = (p.taperTop.x - p.taperBot.x) / (2 * h.y), dsz = (p.taperTop.y - p.taperBot.y) / (2 * h.y);
                        var J = Matrix4x4.identity;
                        J.m00 = sx; J.m01 = pos.x * dsx; J.m22 = sz; J.m21 = pos.z * dsz;
                        var nrm = J.inverse.transpose.MultiplyVector(dir).normalized;
                        pos = new Vector3(pos.x * sx, pos.y, pos.z * sz);
                        V.Add(toMesh.MultiplyPoint3x4(p.center + rot * pos));
                        N.Add(toMesh.MultiplyVector(rot * nrm).normalized);
                    }
                for (int i = 0; i < n - 1; i++)
                    for (int j = 0; j < n - 1; j++)
                    {
                        int a = start + i * n + j, a1 = a + n, a2 = a + n + 1, a3 = a + 1;
                        var cr = Vector3.Cross(V[a1] - V[a], V[a2] - V[a]);
                        if (Vector3.Dot(cr, N[a] + N[a1] + N[a2]) >= 0) T.AddRange(new[] { a, a1, a2, a, a2, a3 });
                        else T.AddRange(new[] { a, a2, a1, a, a3, a2 });
                    }
            }
    }


    // 메시 쓰기: 같은 자리 · 같은 법선 · 같은 뼈의 정점을 합치고(둥근 모서리 띠의 경계가 면마다 겹친다),
    // 정점마다 뼈 하나만 담는다(BoneWeight 4개 대신 BoneWeight1 1개). 모양은 그대로, 파일만 작아진다
    static int WriteMesh(Mesh mesh, List<Vector3> V, List<Vector3> N, List<int> B, IList<List<int>> subs)
    {
        var map = new Dictionary<(long, long, long, int, int, int, int), int>();
        var remap = new int[V.Count];
        var v2 = new List<Vector3>(); var n2 = new List<Vector3>(); var b2 = new List<int>();
        for (int i = 0; i < V.Count; i++)
        {
            var key = ((long)Mathf.Round(V[i].x * 1e5f), (long)Mathf.Round(V[i].y * 1e5f), (long)Mathf.Round(V[i].z * 1e5f),
                Mathf.RoundToInt(N[i].x * 1000), Mathf.RoundToInt(N[i].y * 1000), Mathf.RoundToInt(N[i].z * 1000), B[i]);
            if (!map.TryGetValue(key, out int j)) { j = v2.Count; map[key] = j; v2.Add(V[i]); n2.Add(N[i]); b2.Add(B[i]); }
            remap[i] = j;
        }
        mesh.indexFormat = v2.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(v2); mesh.SetNormals(n2);
        mesh.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++)
        {
            var t = new List<int>(subs[s].Count);
            for (int k = 0; k < subs[s].Count; k += 3)
            {
                int a = remap[subs[s][k]], b = remap[subs[s][k + 1]], c = remap[subs[s][k + 2]];
                if (a != b && b != c && a != c) { t.Add(a); t.Add(b); t.Add(c); }
            }
            mesh.SetTriangles(t, s);
        }
        var bpv = new Unity.Collections.NativeArray<byte>(v2.Count, Unity.Collections.Allocator.Temp);
        var w = new Unity.Collections.NativeArray<BoneWeight1>(v2.Count, Unity.Collections.Allocator.Temp);
        for (int i = 0; i < v2.Count; i++) { bpv[i] = 1; w[i] = new BoneWeight1 { boneIndex = b2[i], weight = 1 }; }
        mesh.SetBoneWeights(bpv, w);
        bpv.Dispose(); w.Dispose();
        // 저장할 때 위치 · 법선을 양자화해 줄인다 (Low: 가장 약한 단계, 불러올 때 풀린다). 프로젝트가 텍스트 저장(Force Text)이라 바이너리로는 못 둔다
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
        return v2.Count;
    }

    static Transform[] MakeBones(Transform root, Dims d)
    {
        var t = new Transform[BoneTree.Length];
        for (int i = 0; i < BoneTree.Length; i++)
        {
            t[i] = new GameObject(BoneTree[i].name).transform;
            t[i].SetParent(BoneTree[i].parent == null ? root : t[BoneIndex(BoneTree[i].parent)], false);
            t[i].localPosition = d.BonePos(BoneTree[i].name);
        }
        return t;
    }

    static void Folder(string path)
    {
        var ps = path.Split('/');
        string cur = ps[0];
        for (int i = 1; i < ps.Length; i++)
        {
            if (!AssetDatabase.IsValidFolder(cur + "/" + ps[i])) AssetDatabase.CreateFolder(cur, ps[i]);
            cur += "/" + ps[i];
        }
    }

    static readonly Dictionary<int, Material> matCache = new();
    static Material MatFor(int hex)
    {
        if (matCache.TryGetValue(hex, out var m) && m) return m;
        string path = $"{Art}/Mat/Fig_{hex:X6}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = $"Fig_{hex:X6}" };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", Palette.Hex(hex));
        m.SetFloat("_Smoothness", hex == EYE ? 0.35f : 0.12f);
        m.SetFloat("_Metallic", 0);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return matCache[hex] = m;
    }

    static void Define(Spec s)
    {
        parts = new List<Part>();
        D = MakeDims(s.H, s.k, s.leg, s.g, s.female);
        lowDetail = !s.hero;
        s.build();
    }

    public static string All()
    {
        Folder(Art + "/Mat"); Folder(Art + "/Mesh"); Folder(Art + "/Anim"); Folder(PrefabDir);
        matCache.Clear();
        var ctrl = BuildAnimator();
        var log = new System.Text.StringBuilder();
        foreach (var s in Specs())
        {
            Define(s);
            var root = new GameObject(s.id);
            var bones = MakeBones(root.transform, D);
            var colors = parts.Select(p => p.color).Distinct().ToList();
            var V = new List<Vector3>(); var N = new List<Vector3>(); var W = new List<int>();
            var subs = colors.Select(_ => new List<int>()).ToArray();
            foreach (var p in parts)
            {
                int bi = BoneIndex(p.bone), before = V.Count;
                AddBox(p, root.transform.worldToLocalMatrix * bones[bi].localToWorldMatrix, V, N, subs[colors.IndexOf(p.color)]);
                for (int k = before; k < V.Count; k++) W.Add(bi);
            }
            string meshPath = $"{Art}/Mesh/{s.id}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh(); else mesh.Clear();
            mesh.name = s.id;
            int welded = WriteMesh(mesh, V, N, W, subs);
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);

            var skin = new GameObject("Figure").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform, false);
            skin.sharedMesh = mesh;
            skin.sharedMaterials = colors.Select(MatFor).ToArray();
            skin.bones = bones;
            skin.rootBone = bones[BoneIndex("Hips")];
            skin.localBounds = new Bounds(new Vector3(0, s.H / 2 - D.hip + 0.05f, 0.04f), new Vector3(1.6f, s.H + 0.35f, 1.3f));
            var anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = s.hero ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.CullCompletely;
            var rig = root.AddComponent<HeroRig>();
            rig.animator = anim;
            Transform B(string n) => bones[BoneIndex(n)];
            rig.hips = B("Hips"); rig.spine = B("Spine"); rig.neck = B("Neck"); rig.head = B("Head");
            rig.handL = B("Hand.L"); rig.handR = B("Hand.R");
            rig.hip = D.hip; rig.neckHeight = D.hip + 0.03f + D.torsoH; rig.armLength = D.upper + D.fore + 0.075f * D.asc;
            rig.mouth = new Vector3(0, 0.12f, 0.28f) * D.k;
            rig.handOffset = new Vector3(0, -0.075f * D.asc, 0);
            rig.headTop = parts.Where(p => p.bone == "Head").Max(p =>
            {
                var q = Quaternion.Euler(p.euler);   // 기울어진 상자의 위쪽 끝
                return p.center.y + Mathf.Abs((q * Vector3.right).y) * p.size.x / 2 + Mathf.Abs((q * Vector3.up).y) * p.size.y / 2 + Mathf.Abs((q * Vector3.forward).y) * p.size.z / 2;
            });
            rig.ccHeight = s.H;
            rig.ccRadius = Mathf.Clamp(0.32f * D.k, 0.3f, 0.42f);
            ApplyPose(bones, Idle(0));
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{s.id}.prefab");
            Object.DestroyImmediate(root);
            log.Append($"{s.id}: {parts.Count} 조각, 정점 {welded} (합치기 전 {V.Count}), 재질 {colors.Count}\n");
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // ── 동작 (모든 몸이 같이 쓴다) ─────────────────────
    class Pose
    {
        public Vector3 bob;
        public readonly Dictionary<string, Vector3> e = new();
        public Vector3 this[string b] { get => e.TryGetValue(b, out var r) ? r : Vector3.zero; set => e[b] = value; }
    }
    static void Rest(Pose p, float armOut = 12f, float legOut = 7f)
    {
        p["UpperArm.L"] = new Vector3(0, 0, -armOut); p["UpperArm.R"] = new Vector3(0, 0, armOut);
        p["Forearm.L"] = new Vector3(-8, 0, 0); p["Forearm.R"] = new Vector3(-8, 0, 0);
        p["Thigh.L"] = new Vector3(0, 0, -legOut); p["Thigh.R"] = new Vector3(0, 0, legOut);
        p["Foot.L"] = new Vector3(0, 0, legOut); p["Foot.R"] = new Vector3(0, 0, -legOut);
        foreach (var b in BoneTree) if (!p.e.ContainsKey(b.name)) p[b.name] = Vector3.zero;
    }
    const float IdleT = 2.6f, WalkT = 0.56f, RunT = 0.42f, WaveT = 1.7f;
    static Pose Idle(float t)
    {
        var p = new Pose(); Rest(p);
        float f = 2 * Mathf.PI * t / IdleT, s = Mathf.Sin(f);
        p.bob = Vector3.up * (-0.004f * (1 - Mathf.Cos(f)));
        p["Spine"] = new Vector3(1.5f + 1.2f * s, 0, 0);
        p["Neck"] = new Vector3(-0.8f * s, 0, 0);
        p["Head"] = new Vector3(-1.2f * Mathf.Sin(f + 0.6f), 2.5f * s, 0.8f * Mathf.Cos(f));
        p["UpperArm.L"] = new Vector3(1.5f * s, 0, -12 - 1.5f * s); p["UpperArm.R"] = new Vector3(-1.5f * s, 0, 12 + 1.5f * s);
        p["Forearm.L"] = new Vector3(-9 - 2 * s, 0, 0); p["Forearm.R"] = new Vector3(-9 - 2 * s, 0, 0);
        float k = 2f * (1 - Mathf.Cos(f)) / 2;
        p["Thigh.L"] = new Vector3(-k, 0, -7); p["Thigh.R"] = new Vector3(-k, 0, 7);
        p["Shin.L"] = new Vector3(2 * k, 0, 0); p["Shin.R"] = new Vector3(2 * k, 0, 0);
        p["Foot.L"] = new Vector3(-k, 0, 7); p["Foot.R"] = new Vector3(-k, 0, -7);
        return p;
    }
    struct Gait { public float T, thigh, kneeBase, knee, arm, armOut, elbowBase, elbow, lean, twist, bob, roll, nod, crouch; }
    static readonly Gait WalkG = new() { T = WalkT, thigh = 32, kneeBase = 5, knee = 42, arm = 30, armOut = 13, elbowBase = 22, elbow = 16, lean = 4, twist = 7, bob = 0.028f, roll = 3, nod = 2.5f, crouch = 0.004f };
    static readonly Gait RunG = new() { T = RunT, thigh = 50, kneeBase = 18, knee = 78, arm = 46, armOut = 16, elbowBase = 72, elbow = 14, lean = 12, twist = 10, bob = 0.05f, roll = 4, nod = 4, crouch = 0.02f };
    static Pose Gaited(Gait g, float t)
    {
        var p = new Pose(); Rest(p);
        float f = 2 * Mathf.PI * t / g.T, s = Mathf.Sin(f), c = Mathf.Cos(f);
        float up = 0.5f + 0.5f * Mathf.Cos(2 * f);
        p.bob = Vector3.up * (g.bob * up - g.crouch);
        p["Hips"] = new Vector3(0, 0.6f * g.twist * s, g.roll * s);
        p["Spine"] = new Vector3(g.lean + 1.5f * up, -g.twist * s * 1.6f, -g.roll * 0.7f * s);
        p["Neck"] = new Vector3(-g.lean * 0.4f, 0.3f * g.twist * s, 0);
        p["Head"] = new Vector3(-g.lean * 0.35f - g.nod * (up - 0.5f), 0.4f * g.twist * s, -g.roll * 0.4f * s);
        float thL = -g.thigh * s, thR = g.thigh * s;
        float kL = g.kneeBase + g.knee * Mathf.Pow(Mathf.Max(0, c), 1.3f);
        float kR = g.kneeBase + g.knee * Mathf.Pow(Mathf.Max(0, -c), 1.3f);
        p["Thigh.L"] = new Vector3(thL - g.kneeBase * 0.4f, 0, -5); p["Thigh.R"] = new Vector3(thR - g.kneeBase * 0.4f, 0, 5);
        p["Shin.L"] = new Vector3(kL, 0, 0); p["Shin.R"] = new Vector3(kR, 0, 0);
        p["Foot.L"] = new Vector3(-(thL + kL) * 0.6f, 0, 5); p["Foot.R"] = new Vector3(-(thR + kR) * 0.6f, 0, -5);
        p["UpperArm.L"] = new Vector3(g.arm * s, 0, -g.armOut); p["UpperArm.R"] = new Vector3(-g.arm * s, 0, g.armOut);
        p["Forearm.L"] = new Vector3(-(g.elbowBase + g.elbow * Mathf.Max(0, -s)), 0, 0);
        p["Forearm.R"] = new Vector3(-(g.elbowBase + g.elbow * Mathf.Max(0, s)), 0, 0);
        return p;
    }
    static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    static float WaveY = -10, WaveZ = 95, WaveBend = 45, WaveOsc = 15;   // WaveSearch 로 고른 값: 모든 몸에서 뚫림 0
    public static string WaveSearch()
    {
        var sb = new System.Text.StringBuilder();
        foreach (float z in new[] { 85f, 95f, 105f })
            foreach (float y in new[] { -10f, -30f, -45f })
                foreach (float bend in new[] { 45f, 65f, 80f })
                {
                    WaveZ = z; WaveY = y; WaveBend = bend; WaveOsc = 15;
                    var r = CheckClips(true);
                    sb.Append($"z{z} y{y} b{bend}: {r.Split('\n')[0]}\n");
                }
        return sb.ToString();
    }
    static Pose Wave(float t)
    {
        var p = Idle(0);
        float e = Smooth(0, 0.28f, t) * (1 - Smooth(WaveT - 0.35f, WaveT, t));
        float osc = Mathf.Sin(2 * Mathf.PI * 3 * Mathf.Clamp01((t - 0.25f) / (WaveT - 0.6f)));
        // 머리가 큰 몸이 많아서 고등학생보다 팔을 더 옆으로 벌리고 팔꿈치는 덜 접는다 (주먹이 머리 옆을 지나가게)
        p["UpperArm.R"] = new Vector3(0, WaveY * e, Mathf.Lerp(12, WaveZ, e));
        p["Forearm.R"] = new Vector3(-8 * (1 - e), 0, e * (WaveBend + WaveOsc * osc));
        p["Hand.R"] = new Vector3(0, 0, e * 8 * osc);
        return p;
    }
    static void ApplyPose(Transform[] bones, Pose p)
    {
        for (int i = 0; i < BoneTree.Length; i++)
            bones[i].localRotation = Quaternion.Euler(p[BoneTree[i].name]);
        bones[0].localPosition = p.bob;
    }

    static T SaveAsset<T>(T obj, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old) { EditorUtility.CopySerialized(obj, old); EditorUtility.SetDirty(old); return old; }
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    static AnimationClip Clip(string name, float length, bool loop, System.Func<float, Pose> f, string[] only = null)
    {
        var clip = new AnimationClip { name = name, frameRate = 30 };
        int frames = Mathf.Max(2, Mathf.RoundToInt(length * (length > 2 ? 15 : 30)));
        var names = only ?? BoneTree.Select(b => b.name).Where(n => n != "Body").ToArray();
        foreach (var bn in names)
        {
            var cx = new AnimationCurve(); var cy = new AnimationCurve(); var cz = new AnimationCurve(); var cw = new AnimationCurve();
            for (int k = 0; k <= frames; k++)
            {
                float t = length * k / frames;
                var q = Quaternion.Euler(f(loop && k == frames ? 0 : t)[bn]);
                cx.AddKey(t, q.x); cy.AddKey(t, q.y); cz.AddKey(t, q.z); cw.AddKey(t, q.w);
            }
            string path = PathOf(bn);
            clip.SetCurve(path, typeof(Transform), "localRotation.x", cx);
            clip.SetCurve(path, typeof(Transform), "localRotation.y", cy);
            clip.SetCurve(path, typeof(Transform), "localRotation.z", cz);
            clip.SetCurve(path, typeof(Transform), "localRotation.w", cw);
        }
        if (only == null)
        {
            var py = new AnimationCurve();
            for (int k = 0; k <= frames; k++)
            {
                float t = length * k / frames;
                py.AddKey(t, f(loop && k == frames ? 0 : t).bob.y);
            }
            clip.SetCurve("Body", typeof(Transform), "localPosition.y", py);
            clip.SetCurve("Body", typeof(Transform), "localPosition.x", AnimationCurve.Constant(0, length, 0));
            clip.SetCurve("Body", typeof(Transform), "localPosition.z", AnimationCurve.Constant(0, length, 0));
        }
        clip.EnsureQuaternionContinuity();
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        return SaveAsset(clip, $"{Art}/Anim/{name}.anim");
    }

    static AnimatorController BuildAnimator()
    {
        var idle = Clip("Idle", IdleT, true, Idle);
        var walk = Clip("Walk", WalkT, true, t => Gaited(WalkG, t));
        var run = Clip("Run", RunT, true, t => Gaited(RunG, t));
        string[] arm = { "UpperArm.R", "Forearm.R", "Hand.R" };
        var wave = Clip("Wave", WaveT, false, Wave, arm);
        var mask = new AvatarMask { name = "RightArm" };
        mask.transformCount = BoneTree.Length + 1;
        mask.SetTransformPath(0, ""); mask.SetTransformActive(0, false);
        for (int i = 0; i < BoneTree.Length; i++)
        {
            mask.SetTransformPath(i + 1, PathOf(BoneTree[i].name));
            mask.SetTransformActive(i + 1, arm.Contains(BoneTree[i].name));
        }
        mask = SaveAsset(mask, $"{Art}/Anim/RightArm.mask");
        string path = $"{Art}/Anim/Figure.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        tree.AddChild(idle, 0f); tree.AddChild(walk, 5.5f); tree.AddChild(run, 9f);
        var loco = sm.AddState("Locomotion");
        loco.motion = tree;
        sm.defaultState = loco;
        var layer = new AnimatorControllerLayer
        {
            name = "Wave", defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override, avatarMask = mask,
            stateMachine = new AnimatorStateMachine { name = "Wave", hideFlags = HideFlags.HideInHierarchy },
        };
        AssetDatabase.AddObjectToAsset(layer.stateMachine, ctrl);
        ctrl.AddLayer(layer);
        var wsm = ctrl.layers[1].stateMachine;
        var empty = wsm.AddState("Empty");
        var ws = wsm.AddState("Wave");
        ws.motion = wave;
        wsm.defaultState = empty;
        var go = empty.AddTransition(ws);
        go.hasExitTime = false; go.duration = 0.12f; go.AddCondition(AnimatorConditionMode.If, 0, "Wave");
        var back = ws.AddTransition(empty);
        back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.1f;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    // ── 뚫림 검사 ─────────────────────────────────────
    /// <summary>
    /// 모든 피규어 x 모든 동작(주민은 서 있기 · 인사만)을 1/60 초마다 샘플링해, 팔 · 다리 조각의 점이
    /// 몸통 · 골반 · 머리(머리카락 포함) · 반대 다리 상자 안에 들어가는지 센다.
    /// </summary>
    public static string Check() => CheckClips(false);
    static string CheckClips(bool waveOnly)
    {
        var report = new System.Text.StringBuilder();
        int total = 0;
        foreach (var s in Specs())
        {
            Define(s);
            var root = new GameObject("FigureCheck");
            var bones = MakeBones(root.transform, D);
            Transform B(string n) => bones[BoneIndex(n)];
            var proxies = parts.Where(p => p.proxy).ToList();
            var headEnv = new Part { name = "HeadEnvelope", bone = "Head", center = new Vector3(0, 0.33f, -0.01f) * D.k, size = new Vector3(0.74f, 0.66f, 0.6f) * D.k };
            var body = new[] { "Torso", "Pelvis" };
            var tests = new List<(string clip, float len, System.Func<float, Pose> f)> { ("Idle", IdleT, Idle), ("Wave", WaveT, Wave) };
            if (waveOnly) tests.RemoveAt(0);
            else if (s.hero) { tests.Add(("Walk", WalkT, t => Gaited(WalkG, t))); tests.Add(("Run", RunT, t => Gaited(RunG, t))); }
            int hits = 0; string worstMsg = null; float worst = 0; var perClip = new Dictionary<string, int>(); var pairs = new Dictionary<string, int>();
            foreach (var (clip, len, f) in tests)
                for (float t = 0; t <= len; t += 1f / 60)
                {
                    ApplyPose(bones, f(t));
                    foreach (var a in proxies)
                    {
                        bool arm = a.bone.StartsWith("UpperArm") || a.bone.StartsWith("Forearm") || a.bone.StartsWith("Hand");
                        bool leg = a.bone.StartsWith("Thigh") || a.bone.StartsWith("Shin") || a.bone.StartsWith("Foot");
                        if (!arm && !leg) continue;
                        // 어깨에 붙은 소매 윗부분은 몸통과 맞닿는 게 정상이라 뺀다
                        if (a.name == "Sleeve" && a.bone.StartsWith("UpperArm") && clip == "Idle") continue;
                        var targets = new List<Part>();
                        if (arm) { targets.AddRange(proxies.Where(p => body.Contains(p.name))); targets.Add(headEnv); targets.AddRange(proxies.Where(p => p.bone.StartsWith("Thigh"))); }
                        if (leg) targets.AddRange(proxies.Where(p => (p.bone.StartsWith("Thigh") || p.bone.StartsWith("Foot")) && p.bone[^1] != a.bone[^1]));
                        foreach (var b in targets)
                        {
                            float d = Penetration(a, B(a.bone), b, B(b.bone));
                            if (d > 0.004f) { hits++; perClip[clip] = perClip.GetValueOrDefault(clip) + 1; string pk = $"{clip}:{a.name}.{a.bone[^1]}>{b.name}"; pairs[pk] = pairs.GetValueOrDefault(pk) + 1; if (d > worst) { worst = d; worstMsg = $"{clip} {a.name}.{a.bone[^1]}→{b.name} t={t:F2} {d * 100:F1}cm"; } }
                        }
                    }
                }
            Object.DestroyImmediate(root);
            total += hits;
            if (hits > 0) report.Append($"{s.id}: {hits} [{string.Join(" ", perClip.Select(kv => kv.Key + " " + kv.Value))}] (가장 깊음 {worstMsg}) {string.Join(", ", pairs.OrderByDescending(kv => kv.Value).Take(4).Select(kv => kv.Key + "=" + kv.Value))}\n");
        }
        return $"뚫림 {total}\n" + report;
    }

    static float Penetration(Part a, Transform ta, Part b, Transform tb)
    {
        var ra = Matrix4x4.TRS(a.center, Quaternion.Euler(a.euler), Vector3.one);
        var rb = Matrix4x4.TRS(b.center, Quaternion.Euler(b.euler), Vector3.one);
        var toB = (tb.localToWorldMatrix * rb).inverse * (ta.localToWorldMatrix * ra);
        Vector3 ha = a.size / 2, hb = b.size / 2;
        float rad = b.radius > 0 ? b.radius : 0.02f;
        float worst = 0;
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
        {
            if (i == 0 && j == 0 && k == 0) continue;
            var q = new Vector3(i * ha.x, j * ha.y, k * ha.z) * ((i != 0 ? 1 : 0) + (j != 0 ? 1 : 0) + (k != 0 ? 1 : 0) > 1 ? 0.9f : 1f);
            var pb = toB.MultiplyPoint3x4(q);
            float tt = Mathf.Clamp01((pb.y + hb.y) / (2 * hb.y));
            float bx = hb.x * Mathf.Lerp(b.taperBot.x, b.taperTop.x, tt), bz = hb.z * Mathf.Lerp(b.taperBot.y, b.taperTop.y, tt);
            float dx = bx - Mathf.Abs(pb.x), dy = hb.y - Mathf.Abs(pb.y), dz = bz - Mathf.Abs(pb.z);
            if (dx > 0 && dy > 0 && dz > 0) worst = Mathf.Max(worst, Mathf.Min(dx, Mathf.Min(dy, dz)) - rad * 0.3f);
        }
        return worst;
    }
}

static class FigureVecExt
{
    public static Vector3 Scaled(this Vector3 v, float x, float y, float z) => new(v.x * x, v.y * y, v.z * z);
}
