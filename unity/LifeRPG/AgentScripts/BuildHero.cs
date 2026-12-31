// 본편 고등학생 주인공 피규어를 만든다 (유료 생성 서비스 없이, 모두 이 스크립트에서).
//   unity command script run --file AgentScripts/BuildHero.cs --entry BuildHero.All --project-path .
// 결과: Assets/Art/Hero/ (메시 · 재질 6개 · 애니메이션 4개 · 컨트롤러 · 마스크), Assets/Prefabs/Life/HeroHigh.prefab
// - 모든 조각은 베벨(둥근 모서리) 상자. 옷 줄 · 소매 · 밑단 · 밴드도 두께 있는 상자다.
// - 조각은 뼈 하나에 단단히 붙고(가중치 1), 같은 재질끼리 한 서브메시로 합쳐 SkinnedMeshRenderer 하나 = 드로우콜 6개.
// - 치수는 전체 키 1.7 m 기준. 골반 0.57, 목 0.98, 머리 0.66 x 0.51 x 0.54, 몸통 0.52 x 0.38 x 0.31, 신발 0.31 x 0.20 x 0.44, 주먹 0.16.
// BuildHero.Check: 모든 동작을 샘플링해 팔다리가 몸 · 머리를 뚫는지 검사한다.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BuildHero
{
    const string Dir = "Assets/Art/Hero";
    const string PrefabPath = "Assets/Prefabs/Life/HeroHigh.prefab";

    // ── 재질 ─────────────────────────────────────────
    enum Mat { Skin, Hair, Navy, Orange, White, Eye }
    static readonly (Mat m, int hex)[] Colors =
    {
        (Mat.Skin, 0xF0BE94), (Mat.Hair, 0x2A211D), (Mat.Navy, 0x232B58),
        (Mat.Orange, 0xF2661C), (Mat.White, 0xF1EFEA), (Mat.Eye, 0x17120F),
    };

    // ── 뼈 ───────────────────────────────────────────
    // 이름, 부모, 부모 기준 위치. 쉬는 자세의 회전은 애니메이션이 준다 (바인드 포즈는 모두 회전 없음)
    static readonly (string name, string parent, Vector3 pos)[] Bones =
    {
        ("Hips", null, new Vector3(0, 0.57f, 0)),
        ("Spine", "Hips", new Vector3(0, 0.03f, 0)),
        ("Neck", "Spine", new Vector3(0, 0.38f, 0)),
        ("Head", "Neck", new Vector3(0, 0.05f, 0)),
        ("UpperArm.L", "Spine", new Vector3(-0.29f, 0.32f, 0)),
        ("Forearm.L", "UpperArm.L", new Vector3(0, -0.18f, 0)),
        ("Hand.L", "Forearm.L", new Vector3(0, -0.15f, 0)),
        ("UpperArm.R", "Spine", new Vector3(0.29f, 0.32f, 0)),
        ("Forearm.R", "UpperArm.R", new Vector3(0, -0.18f, 0)),
        ("Hand.R", "Forearm.R", new Vector3(0, -0.15f, 0)),
        ("Thigh.L", "Hips", new Vector3(-0.12f, 0, 0)),
        ("Shin.L", "Thigh.L", new Vector3(0, -0.19f, 0)),
        ("Foot.L", "Shin.L", new Vector3(0, -0.26f, 0)),
        ("Thigh.R", "Hips", new Vector3(0.12f, 0, 0)),
        ("Shin.R", "Thigh.R", new Vector3(0, -0.19f, 0)),
        ("Foot.R", "Shin.R", new Vector3(0, -0.26f, 0)),
    };
    static int BoneIndex(string n) => System.Array.FindIndex(Bones, b => b.name == n);
    static string PathOf(string n)
    {
        var b = Bones[BoneIndex(n)];
        return b.parent == null ? n : PathOf(b.parent) + "/" + n;
    }

    // ── 조각 정의 ────────────────────────────────────
    class Part
    {
        public string name, bone; public Mat mat;
        public Vector3 center, size, euler;
        public float radius = -1;
        public Vector2 taperTop = Vector2.one, taperBot = Vector2.one;   // (x, z) 배율: 위끝 · 아래끝
        public bool proxy;  // 뚫림 검사에 쓰는 몸 조각
    }

    static List<Part> parts;
    static Part P(string name, string bone, Mat m, Vector3 c, Vector3 s, Vector3 e = default, float r = -1)
    {
        var p = new Part { name = name, bone = bone, mat = m, center = c, size = s, euler = e, radius = r };
        parts.Add(p);
        return p;
    }
    /// <summary>머리카락 덩어리: base 에서 아래(-Y)로 len 만큼 뻗고 끝이 뾰족하다. euler 로 방향을 돌린다</summary>
    static Part Chunk(string name, Vector3 basePos, Vector3 euler, float w, float d, float len, float tip = 0.14f)
    {
        var rot = Quaternion.Euler(euler);
        var p = P(name, "Head", Mat.Hair, basePos + rot * new Vector3(0, -len / 2, 0), new Vector3(w, len, d), euler, Mathf.Min(w, d) * 0.22f);
        p.taperBot = new Vector2(tip, Mathf.Min(1f, tip * 2.2f));
        return p;
    }

    static void Define()
    {
        parts = new List<Part>();
        var V = new System.Func<float, float, float, Vector3>((x, y, z) => new Vector3(x, y, z));

        // 골반 · 반바지 몸통 (Hips = 0.57)
        P("Pelvis", "Hips", Mat.Navy, V(0, 0.05f, 0), V(0.50f, 0.17f, 0.30f), r: 0.045f).proxy = true;

        // 몸통: 남색 민소매 농구복, 위로 갈수록 좁다 (Spine = 0.60, 높이 0.38)
        var torso = P("Torso", "Spine", Mat.Navy, V(0, 0.19f, 0), V(0.52f, 0.38f, 0.31f), r: 0.05f);
        torso.taperTop = new Vector2(0.84f, 0.9f); torso.proxy = true;
        P("Hem", "Spine", Mat.Orange, V(0, 0.022f, 0), V(0.545f, 0.044f, 0.335f), r: 0.016f);
        foreach (int s in new[] { -1, 1 })
        {
            // 옆선 주황 줄 (몸통 기울기를 따라)
            P("SideStripe", "Spine", Mat.Orange, V(s * 0.244f, 0.20f, 0), V(0.03f, 0.31f, 0.11f), V(0, 0, s * 6.3f), 0.01f);
            // 진동 둘레(팔 구멍) 주황 테두리: 앞 · 뒤 · 어깨 위
            foreach (int f in new[] { -1, 1 })
                P("Armhole", "Spine", Mat.Orange, V(s * 0.207f, 0.30f, f * 0.146f), V(0.045f, 0.19f, 0.03f), V(0, 0, s * 16f), 0.01f);
            P("Strap", "Spine", Mat.Orange, V(s * 0.172f, 0.383f, 0), V(0.085f, 0.03f, 0.29f), r: 0.012f);
            // V 넥 주황 테두리
            P("VNeck", "Spine", Mat.Orange, V(s * 0.052f, 0.325f, 0.147f), V(0.042f, 0.16f, 0.03f), V(0, 0, -s * 45f), 0.01f);
        }
        // V 안쪽 흰 반팔 (아래로 뾰족한 쐐기) · 목둘레
        var tee = P("TeeV", "Spine", Mat.White, V(0, 0.335f, 0.128f), V(0.2f, 0.11f, 0.04f), r: 0.01f);
        tee.taperBot = new Vector2(0.08f, 1f);
        P("TeeCollar", "Spine", Mat.White, V(0, 0.384f, 0.01f), V(0.2f, 0.028f, 0.2f), r: 0.01f);
        P("Neck", "Neck", Mat.Skin, V(0, 0.03f, 0), V(0.17f, 0.1f, 0.16f), r: 0.03f);

        // 머리 (Head = 1.03, 0.66 x 0.51 x 0.54)
        P("Head", "Head", Mat.Skin, V(0, 0.255f, 0), V(0.66f, 0.51f, 0.54f), r: 0.075f).proxy = true;
        // 눈: 작은 네모 두 개뿐
        P("Eye L", "Head", Mat.Eye, V(-0.125f, 0.225f, 0.268f), V(0.066f, 0.092f, 0.03f), r: 0.008f);
        P("Eye R", "Head", Mat.Eye, V(0.125f, 0.225f, 0.268f), V(0.066f, 0.092f, 0.03f), r: 0.008f);

        // 머리카락: 바탕 덩어리 4개 + 각진 가닥 27개 (앞 6 · 옆 8 · 뒤 6 · 정수리 4 · 뻗친 끝 3).
        // 가닥은 두께가 있는 쐐기라 끝만 뾰족하고, 바탕과 서로 겹쳐 한 덩어리로 보인다
        P("HairCap", "Head", Mat.Hair, V(0, 0.552f, -0.015f), V(0.76f, 0.15f, 0.64f), V(-3, 0, 0), 0.05f).proxy = true;
        P("HairBack", "Head", Mat.Hair, V(0, 0.32f, -0.27f), V(0.74f, 0.52f, 0.12f), r: 0.04f);
        P("HairSideL", "Head", Mat.Hair, V(-0.355f, 0.42f, -0.06f), V(0.09f, 0.3f, 0.48f), r: 0.03f);
        P("HairSideR", "Head", Mat.Hair, V(0.355f, 0.42f, -0.06f), V(0.09f, 0.3f, 0.48f), r: 0.03f);
        P("FringeBase", "Head", Mat.Hair, V(0, 0.5f, 0.255f), V(0.72f, 0.11f, 0.11f), r: 0.03f);
        // 앞머리: 이마 위쪽을 덮고 끝은 주인공 오른쪽(+x)으로 쓸린다. 눈썹 자리(눈 위)에서 멈춘다
        (float x, float len, float w, float rz)[] fr = { (-0.27f, 0.2f, 0.18f, 20), (-0.15f, 0.26f, 0.19f, 14), (-0.02f, 0.24f, 0.18f, 22), (0.11f, 0.27f, 0.18f, 12), (0.23f, 0.22f, 0.16f, 8), (0.32f, 0.17f, 0.13f, 2) };
        for (int i = 0; i < fr.Length; i++)
            Chunk("Fringe" + (i + 1), V(fr[i].x, 0.57f, 0.272f), V(-7 - i % 2 * 3, 0, fr[i].rz), fr[i].w, 0.11f, fr[i].len, 0.3f);
        // 앞쪽 정수리 볼륨 3: 이마 위에서 앞으로 둥글게 덮어 앞머리를 두툼하게
        Chunk("Front1", V(-0.18f, 0.63f, 0.12f), V(-62, 0, 10), 0.24f, 0.13f, 0.2f, 0.45f);
        Chunk("Front2", V(0.04f, 0.64f, 0.13f), V(-58, 0, 16), 0.26f, 0.13f, 0.21f, 0.45f);
        Chunk("Front3", V(0.24f, 0.62f, 0.11f), V(-64, 0, 6), 0.22f, 0.12f, 0.19f, 0.45f);
        // 옆머리 3 + 3 (좌우가 조금씩 다르다): 넓은 쐐기가 겹치며 뒤로 쓸리고, 끝이 관자놀이(눈 높이 위)에서 멈춘다
        (float z, float len, float rx, float rz)[] sl = { (0.13f, 0.25f, -6, -9), (-0.02f, 0.28f, 12, -11), (-0.17f, 0.27f, 18, -8) };
        (float z, float len, float rx, float rz)[] sr = { (0.13f, 0.23f, -4, 8), (-0.02f, 0.27f, 10, 12), (-0.17f, 0.28f, 20, 7) };
        for (int i = 0; i < 3; i++)
        {
            Chunk("SideL" + (i + 1), V(-0.37f, 0.58f, sl[i].z), V(sl[i].rx, 0, sl[i].rz), 0.12f, 0.2f, sl[i].len, 0.32f);
            Chunk("SideR" + (i + 1), V(0.37f, 0.58f, sr[i].z), V(sr[i].rx, 0, sr[i].rz), 0.12f, 0.2f, sr[i].len, 0.32f);
        }
        // 뒷머리 두 겹: 위 5 (짧게 뒤로 뻗친다) · 아래 4 (목덜미에서 뾰족)
        float[] bz = { -9, 4, -3, 6, 10 };
        for (int i = 0; i < 5; i++)
            Chunk("BackUp" + (i + 1), V(-0.28f + i * 0.14f, 0.64f, -0.3f), V(24 + i % 2 * 6, 0, bz[i]), 0.2f, 0.12f, 0.29f + i % 2 * 0.04f, 0.3f);
        for (int i = 0; i < 4; i++)
            Chunk("BackLow" + (i + 1), V(-0.21f + i * 0.14f, 0.42f, -0.315f), V(9 + i % 2 * 5, 0, -bz[i] * 0.8f), 0.2f, 0.11f, 0.32f - i % 2 * 0.03f, 0.3f);
        // 정수리 5: 머리 위로 몇 센티 솟는다 (전체 키 약 1.7 m)
        (float x, float z, float rx, float rz, float len)[] cr = { (-0.18f, 0.05f, 165, 25, 0.12f), (0.0f, 0.08f, 170, -10, 0.11f), (0.17f, 0.0f, 160, -28, 0.12f), (-0.05f, -0.14f, 140, 8, 0.13f), (0.12f, -0.22f, 125, -15, 0.12f) };
        for (int i = 0; i < cr.Length; i++)
            Chunk("Crown" + (i + 1), V(cr[i].x, 0.56f, cr[i].z), V(cr[i].rx, 0, cr[i].rz), 0.2f, 0.17f, cr[i].len + 0.03f, 0.35f);
        // 옆으로 뻗친 끝 3 (주인공 오른쪽이 더 크게)
        Chunk("FlareR1", V(0.34f, 0.6f, 0.08f), V(0, 0, 115), 0.14f, 0.17f, 0.16f, 0.3f);
        Chunk("FlareR2", V(0.36f, 0.5f, -0.1f), V(0, 0, 100), 0.12f, 0.16f, 0.13f, 0.3f);
        Chunk("FlareL", V(-0.34f, 0.6f, -0.04f), V(0, 0, -112), 0.13f, 0.17f, 0.14f, 0.3f);

        foreach (int s in new[] { -1, 1 })
        {
            string side = s < 0 ? "L" : "R";
            // 팔: 흰 반팔 소매(두꺼운 밑단) · 피부 · 남색 손목 밴드 · 주먹
            P("Sleeve", "UpperArm." + side, Mat.White, V(0, -0.045f, 0), V(0.165f, 0.13f, 0.165f), r: 0.04f).proxy = true;
            P("SleeveCuff", "UpperArm." + side, Mat.White, V(0, -0.108f, 0), V(0.178f, 0.032f, 0.178f), r: 0.012f);
            P("UpperArm", "UpperArm." + side, Mat.Skin, V(0, -0.14f, 0), V(0.115f, 0.1f, 0.115f), r: 0.03f);
            P("Forearm", "Forearm." + side, Mat.Skin, V(0, -0.06f, 0), V(0.11f, 0.13f, 0.11f), r: 0.03f).proxy = true;
            P("Wristband", "Forearm." + side, Mat.Navy, V(0, -0.122f, 0), V(0.138f, 0.068f, 0.138f), r: 0.02f).proxy = true;
            P("Fist", "Hand." + side, Mat.Skin, V(0, -0.075f, 0.005f), V(0.16f, 0.16f, 0.16f), r: 0.045f).proxy = true;

            // 다리: 반바지 통(주황 밑단 · 옆줄) · 정강이 · 흰 양말(남색 줄 2) · 흰 · 주황 농구화
            P("ShortsLeg", "Thigh." + side, Mat.Navy, V(0, -0.09f, 0), V(0.235f, 0.22f, 0.27f), r: 0.035f).proxy = true;
            P("ShortsHem", "Thigh." + side, Mat.Orange, V(0, -0.195f, 0), V(0.25f, 0.04f, 0.285f), r: 0.013f);
            P("ShortsStripe", "Thigh." + side, Mat.Orange, V(s * 0.12f, -0.085f, 0), V(0.024f, 0.19f, 0.065f), r: 0.008f);
            P("Shin", "Shin." + side, Mat.Skin, V(0, -0.04f, 0), V(0.13f, 0.1f, 0.13f), r: 0.03f);
            P("Sock", "Shin." + side, Mat.White, V(0, -0.15f, 0), V(0.145f, 0.17f, 0.145f), r: 0.03f);
            P("SockStripe1", "Shin." + side, Mat.Navy, V(0, -0.085f, 0), V(0.156f, 0.022f, 0.156f), r: 0.007f);
            P("SockStripe2", "Shin." + side, Mat.Navy, V(0, -0.12f, 0), V(0.156f, 0.022f, 0.156f), r: 0.007f);
            // 농구화: 발목 쪽은 높고 앞코는 낮다
            P("ShoeUpper", "Foot." + side, Mat.White, V(0, 0.004f, -0.035f), V(0.3f, 0.16f, 0.25f), r: 0.06f).proxy = true;
            P("ToeBox", "Foot." + side, Mat.White, V(0, -0.028f, 0.145f), V(0.29f, 0.104f, 0.27f), r: 0.05f).proxy = true;
            P("Sole", "Foot." + side, Mat.White, V(0, -0.093f, 0.06f), V(0.31f, 0.054f, 0.44f), r: 0.018f);
            P("SoleLine", "Foot." + side, Mat.Orange, V(0, -0.104f, 0.06f), V(0.314f, 0.012f, 0.444f), r: 0.004f);
            P("ShoeSwoosh", "Foot." + side, Mat.Orange, V(s * 0.151f, -0.025f, 0.04f), V(0.02f, 0.045f, 0.26f), V(-12, 0, 0), 0.008f);
            P("ShoeSwooshIn", "Foot." + side, Mat.Orange, V(-s * 0.151f, -0.025f, 0.04f), V(0.02f, 0.045f, 0.26f), V(-12, 0, 0), 0.008f);
            P("Tongue", "Foot." + side, Mat.Orange, V(0, 0.055f, 0.085f), V(0.13f, 0.03f, 0.12f), V(28, 0, 0), 0.01f);
            P("ToeCap", "Foot." + side, Mat.Orange, V(0, -0.05f, 0.272f), V(0.2f, 0.035f, 0.03f), r: 0.01f);
            P("HeelTab", "Foot." + side, Mat.Orange, V(0, 0.035f, -0.142f), V(0.12f, 0.085f, 0.03f), r: 0.01f);
            P("Collar", "Foot." + side, Mat.White, V(0, 0.072f, -0.035f), V(0.19f, 0.04f, 0.2f), r: 0.016f);
        }
        // 왼쪽 손목 밴드 바깥(-x)에만 주황 « 표시: 앞(+z)을 가리키는 꺾쇠 두 개
        foreach (float zt in new[] { 0.034f, -0.004f })
            foreach (int u in new[] { -1, 1 })
                P("Chevron", "Forearm.L", Mat.Orange, V(-0.072f, -0.122f + u * 0.011f, zt - 0.012f), V(0.012f, 0.032f, 0.008f), V(u * 55f, 0, 0), 0.003f);
    }

    // ── 베벨 상자 메시 ────────────────────────────────
    // 베벨 띠의 나눔: 큰 모서리는 90도를 6칸, 중간은 4칸, 아주 가는 줄은 2칸
    static readonly float[] BandBig = { 1f, Mathf.Tan(30 * Mathf.Deg2Rad), Mathf.Tan(15 * Mathf.Deg2Rad), 0f };
    static readonly float[] BandMid = { 1f, Mathf.Tan(22.5f * Mathf.Deg2Rad), 0f };
    static readonly float[] BandSmall = { 1f, 0f };

    static void AddBox(Part p, Matrix4x4 toMesh, List<Vector3> V, List<Vector3> N, List<int> T)
    {
        Vector3 h = p.size / 2;
        float r = p.radius > 0 ? p.radius : Mathf.Min(0.03f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.5f);
        r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
        Vector3 inner = h - Vector3.one * r;
        var BandTan = r >= 0.035f ? BandBig : r >= 0.012f ? BandMid : BandSmall;
        float[] Coords(float hh, float ii)
        {
            var c = new List<float>();
            foreach (var t in BandTan) c.Add(-ii - r * t);
            for (int i = BandTan.Length - 1; i >= 0; i--) c.Add(ii + r * BandTan[i]);
            return c.ToArray();
        }
        var cx = Coords(h.x, inner.x); var cy = Coords(h.y, inner.y); var cz = Coords(h.z, inner.z);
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
                        // 위아래로 좁아지기 (x · z 배율을 y 에 따라)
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
                        var avg = N[a] + N[a1] + N[a2];
                        if (Vector3.Dot(cr, avg) >= 0) T.AddRange(new[] { a, a1, a2, a, a2, a3 });
                        else T.AddRange(new[] { a, a2, a1, a, a3, a2 });
                    }
            }
    }

    // ── 뼈 만들기 ─────────────────────────────────────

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

    static Transform[] MakeBones(Transform root)
    {
        var t = new Transform[Bones.Length];
        for (int i = 0; i < Bones.Length; i++)
        {
            t[i] = new GameObject(Bones[i].name).transform;
            t[i].SetParent(Bones[i].parent == null ? root : t[BoneIndex(Bones[i].parent)], false);
            t[i].localPosition = Bones[i].pos;
        }
        return t;
    }

    static T SaveAsset<T>(T obj, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old) { EditorUtility.CopySerialized(obj, old); EditorUtility.SetDirty(old); return old; }
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    static void Folder(string path)
    {
        var parts2 = path.Split('/');
        string cur = parts2[0];
        for (int i = 1; i < parts2.Length; i++)
        {
            if (!AssetDatabase.IsValidFolder(cur + "/" + parts2[i])) AssetDatabase.CreateFolder(cur, parts2[i]);
            cur += "/" + parts2[i];
        }
    }

    public static string All()
    {
        Folder(Dir + "/Anim"); Folder("Assets/Prefabs/Life");
        Define();

        // 재질 (무광)
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mats = new Material[Colors.Length];
        foreach (var (m, hex) in Colors)
        {
            var mat = new Material(shader) { name = "Hero_" + m };
            mat.SetColor("_BaseColor", Palette.Hex(hex));
            mat.SetFloat("_Smoothness", m == Mat.Eye ? 0.35f : 0.12f);
            mat.SetFloat("_Metallic", 0);
            mat.enableInstancing = true;
            mats[(int)m] = SaveAsset(mat, $"{Dir}/Hero_{m}.mat");
        }

        // 메시: 재질별 서브메시, 조각마다 뼈 하나 (가중치 1)
        var root = new GameObject("HeroHigh");
        var bones = MakeBones(root.transform);
        var V = new List<Vector3>(); var N = new List<Vector3>(); var W = new List<int>();
        var subs = new List<int>[Colors.Length];
        for (int i = 0; i < subs.Length; i++) subs[i] = new List<int>();
        foreach (var p in parts)
        {
            int bi = BoneIndex(p.bone);
            int before = V.Count;
            AddBox(p, root.transform.worldToLocalMatrix * bones[bi].localToWorldMatrix, V, N, subs[(int)p.mat]);
            for (int k = before; k < V.Count; k++) W.Add(bi);
        }
        // 기존 메시 에셋은 지우고 다시 채운다 (CopySerialized 는 메시 버퍼를 다 옮기지 않는다)
        string meshPath = $"{Dir}/HeroHigh_Mesh.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        bool fresh = !mesh;
        if (fresh) mesh = new Mesh { name = "HeroHigh" }; else mesh.Clear();
        WriteMesh(mesh, V, N, W, subs);
        mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
        mesh.RecalculateBounds();
        // 접선은 쓰지 않는다 (노멀 맵 없는 무광 재질)
        if (fresh) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);

        var skin = new GameObject("Figure").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root.transform, false);
        skin.sharedMesh = mesh;
        skin.sharedMaterials = mats;
        skin.bones = bones;
        skin.rootBone = bones[0];
        skin.localBounds = new Bounds(new Vector3(0, 0.32f, 0.04f), new Vector3(1.5f, 1.95f, 1.2f));
        skin.updateWhenOffscreen = false;

        // 애니메이션 · 컨트롤러
        var ctrl = BuildAnimator();
        var anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var rig = root.AddComponent<HeroRig>();
        rig.animator = anim;
        Transform B(string n) => bones[BoneIndex(n)];
        rig.hips = B("Hips"); rig.spine = B("Spine"); rig.neck = B("Neck"); rig.head = B("Head");
        rig.handL = B("Hand.L"); rig.handR = B("Hand.R");
        rig.hip = 0.57f; rig.neckHeight = 0.98f; rig.armLength = 0.405f;
        rig.mouth = new Vector3(0, 0.12f, 0.28f);
        // 쉬는 자세로 맞춰 두고 저장 (에디터에서 열어도 팔다리가 제자리에)
        ApplyPose(bones, Idle(0));
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        int tris = subs.Sum(s => s.Count) / 3;
        return $"parts {parts.Count} (hair {parts.Count(p => p.mat == Mat.Hair)}), verts {V.Count}, tris {tris}, submeshes {subs.Length}";
    }

    // ── 동작 ─────────────────────────────────────────
    class Pose
    {
        public Vector3 hips = Bones[0].pos;
        public readonly Dictionary<string, Vector3> e = new();
        public Vector3 this[string b] { get => e.TryGetValue(b, out var r) ? r : Vector3.zero; set => e[b] = value; }
    }

    static void Rest(Pose p, float armOut = 12f, float legOut = 7f)
    {
        p["UpperArm.L"] = new Vector3(0, 0, -armOut); p["UpperArm.R"] = new Vector3(0, 0, armOut);
        p["Forearm.L"] = new Vector3(-8, 0, 0); p["Forearm.R"] = new Vector3(-8, 0, 0);
        p["Thigh.L"] = new Vector3(0, 0, -legOut); p["Thigh.R"] = new Vector3(0, 0, legOut);
        p["Foot.L"] = new Vector3(0, 0, legOut); p["Foot.R"] = new Vector3(0, 0, -legOut);
        foreach (var b in Bones) if (!p.e.ContainsKey(b.name)) p[b.name] = Vector3.zero;
    }

    const float IdleT = 2.6f, WalkT = 0.56f, RunT = 0.42f, WaveT = 1.7f;

    static Pose Idle(float t)
    {
        var p = new Pose(); Rest(p);
        float f = 2 * Mathf.PI * t / IdleT, s = Mathf.Sin(f);
        p.hips = Bones[0].pos + Vector3.up * (-0.004f * (1 - Mathf.Cos(f)));
        p["Spine"] = new Vector3(1.5f + 1.2f * s, 0, 0);
        p["Neck"] = new Vector3(-0.8f * s, 0, 0);
        p["Head"] = new Vector3(-1.2f * Mathf.Sin(f + 0.6f), 2.5f * s, 0.8f * Mathf.Cos(f));
        p["UpperArm.L"] = new Vector3(1.5f * s, 0, -12 - 1.5f * s); p["UpperArm.R"] = new Vector3(-1.5f * s, 0, 12 + 1.5f * s);
        p["Forearm.L"] = new Vector3(-9 - 2 * s, 0, 0); p["Forearm.R"] = new Vector3(-9 - 2 * s, 0, 0);
        // 무릎이 아주 살짝 굽었다 펴진다 (엉덩이 높이 변화에 맞춰)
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
        float up = 0.5f + 0.5f * Mathf.Cos(2 * f);   // 다리가 엇갈려 지나갈 때 가장 높다
        p.hips = Bones[0].pos + Vector3.up * (g.bob * up - g.crouch);
        p["Hips"] = new Vector3(0, 0.6f * g.twist * s, g.roll * s);
        p["Spine"] = new Vector3(g.lean + 1.5f * up, -g.twist * s * 1.6f, -g.roll * 0.7f * s);
        p["Neck"] = new Vector3(-g.lean * 0.4f, 0.3f * g.twist * s, 0);
        p["Head"] = new Vector3(-g.lean * 0.35f - g.nod * (up - 0.5f), 0.4f * g.twist * s, -g.roll * 0.4f * s);
        // 다리: X 가 음수면 앞으로. 앞으로 휘두르는 동안 무릎을 굽힌다
        float thL = -g.thigh * s, thR = g.thigh * s;
        float kL = g.kneeBase + g.knee * Mathf.Pow(Mathf.Max(0, c), 1.3f);
        float kR = g.kneeBase + g.knee * Mathf.Pow(Mathf.Max(0, -c), 1.3f);
        p["Thigh.L"] = new Vector3(thL - g.kneeBase * 0.4f, 0, -5); p["Thigh.R"] = new Vector3(thR - g.kneeBase * 0.4f, 0, 5);
        p["Shin.L"] = new Vector3(kL, 0, 0); p["Shin.R"] = new Vector3(kR, 0, 0);
        p["Foot.L"] = new Vector3(-(thL + kL) * 0.6f, 0, 5); p["Foot.R"] = new Vector3(-(thR + kR) * 0.6f, 0, -5);
        // 팔: 반대쪽 다리와 함께. 앞으로 올 때 팔꿈치를 더 굽힌다
        p["UpperArm.L"] = new Vector3(g.arm * s, 0, -g.armOut); p["UpperArm.R"] = new Vector3(-g.arm * s, 0, g.armOut);
        p["Forearm.L"] = new Vector3(-(g.elbowBase + g.elbow * Mathf.Max(0, -s)), 0, 0);
        p["Forearm.R"] = new Vector3(-(g.elbowBase + g.elbow * Mathf.Max(0, s)), 0, 0);
        return p;
    }

    static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

    /// <summary>오른손 인사: 팔을 바깥 · 앞으로 들어 올리고 팔뚝을 세워 세 번 흔든다 (머리 바깥쪽으로만)</summary>
    static Pose Wave(float t)
    {
        var p = Idle(0);
        float e = Smooth(0, 0.28f, t) * (1 - Smooth(WaveT - 0.35f, WaveT, t));
        float osc = Mathf.Sin(2 * Mathf.PI * 3 * Mathf.Clamp01((t - 0.25f) / (WaveT - 0.6f)));
        p["UpperArm.R"] = new Vector3(0, -24 * e, Mathf.Lerp(12, 100, e));
        p["Forearm.R"] = new Vector3(-8 * (1 - e), 0, e * (58 + 17 * osc));
        p["Hand.R"] = new Vector3(0, 0, e * 8 * osc);
        return p;
    }

    static void ApplyPose(Transform[] bones, Pose p)
    {
        for (int i = 0; i < Bones.Length; i++)
            bones[i].localRotation = Quaternion.Euler(p[Bones[i].name]);
        bones[0].localPosition = p.hips;
    }

    static AnimationClip Clip(string name, float length, bool loop, System.Func<float, Pose> f, string[] only = null)
    {
        var clip = new AnimationClip { name = name, frameRate = 30 };
        int frames = Mathf.Max(2, Mathf.RoundToInt(length * 30));
        var names = only ?? Bones.Select(b => b.name).ToArray();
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
            var px = new AnimationCurve(); var py = new AnimationCurve(); var pz = new AnimationCurve();
            for (int k = 0; k <= frames; k++)
            {
                float t = length * k / frames;
                var h = f(loop && k == frames ? 0 : t).hips;
                px.AddKey(t, h.x); py.AddKey(t, h.y); pz.AddKey(t, h.z);
            }
            clip.SetCurve("Hips", typeof(Transform), "localPosition.x", px);
            clip.SetCurve("Hips", typeof(Transform), "localPosition.y", py);
            clip.SetCurve("Hips", typeof(Transform), "localPosition.z", pz);
        }
        clip.EnsureQuaternionContinuity();
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        return SaveAsset(clip, $"{Dir}/Anim/{name}.anim");
    }

    static AnimatorController BuildAnimator()
    {
        var idle = Clip("Idle", IdleT, true, Idle);
        var walk = Clip("Walk", WalkT, true, t => Gaited(WalkG, t));
        var run = Clip("Run", RunT, true, t => Gaited(RunG, t));
        string[] arm = { "UpperArm.R", "Forearm.R", "Hand.R" };
        var wave = Clip("Wave", WaveT, false, Wave, arm);

        // 오른팔만 덮는 마스크 (Generic: 경로로 고른다)
        var mask = new AvatarMask { name = "RightArm" };
        mask.transformCount = Bones.Length + 1;
        mask.SetTransformPath(0, ""); mask.SetTransformActive(0, false);
        for (int i = 0; i < Bones.Length; i++)
        {
            mask.SetTransformPath(i + 1, PathOf(Bones[i].name));
            mask.SetTransformActive(i + 1, arm.Contains(Bones[i].name));
        }
        mask = SaveAsset(mask, $"{Dir}/Anim/RightArm.mask");

        string path = $"{Dir}/Anim/HeroHigh.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
        // 바닥 층: 속도(m/s)로 서 있기 · 걷기(5.5) · 달리기(9)
        var sm = ctrl.layers[0].stateMachine;
        var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 5.5f);
        tree.AddChild(run, 9f);
        var loco = sm.AddState("Locomotion");
        loco.motion = tree;
        sm.defaultState = loco;
        // 인사 층: 오른팔만 덮어쓴다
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
    /// <summary>모든 동작을 1/60 초마다 샘플링해, 팔 · 다리 조각의 점(모서리 · 모서리 중점 · 면 중심)이 몸 · 머리 · 다른 다리 상자 안에 들어가는지 센다</summary>
    public static string Check()
    {
        Define();
        var root = new GameObject("HeroCheck");
        var bones = MakeBones(root.transform);
        Transform B(string n) => bones[BoneIndex(n)];
        var proxies = parts.Where(p => p.proxy).ToList();
        // 머리 + 머리카락 전체를 감싸는 상자 (옆으로 뻗친 끝 포함)
        var headEnv = new Part { name = "HeadEnvelope", bone = "Head", center = new Vector3(0, 0.33f, -0.01f), size = new Vector3(0.74f, 0.66f, 0.6f) };
        var targetsBody = new[] { "Torso", "Pelvis" };
        var report = new System.Text.StringBuilder();
        var tests = new (string clip, float len, System.Func<float, Pose> f)[]
        { ("Idle", IdleT, Idle), ("Walk", WalkT, t => Gaited(WalkG, t)), ("Run", RunT, t => Gaited(RunG, t)), ("Wave", WaveT, Wave) };
        int total = 0;
        foreach (var (clip, len, f) in tests)
        {
            int hits = 0; string first = null; float worst = 0;
            for (float t = 0; t <= len; t += 1f / 60)
            {
                ApplyPose(bones, f(t));
                foreach (var a in proxies)
                {
                    bool arm = a.bone.StartsWith("UpperArm") || a.bone.StartsWith("Forearm") || a.bone.StartsWith("Hand");
                    bool leg = a.bone.StartsWith("Thigh") || a.bone.StartsWith("Shin") || a.bone.StartsWith("Foot");
                    if (!arm && !leg) continue;
                    var targets = new List<Part>();
                    if (arm) { targets.AddRange(proxies.Where(p => targetsBody.Contains(p.name))); targets.Add(headEnv); targets.AddRange(proxies.Where(p => p.bone.StartsWith("Thigh"))); }
                    if (leg) targets.AddRange(proxies.Where(p => (p.bone.StartsWith("Thigh") || p.bone.StartsWith("Foot")) && p.bone[^1] != a.bone[^1]));
                    foreach (var b in targets)
                    {
                        float d = Penetration(a, B(a.bone), b, B(b.bone));
                        if (d > 0.004f) { hits++; if (d > worst) { worst = d; first = $"{a.name}.{a.bone[^1]}→{b.name} t={t:F2} {d * 100:F1}cm"; } }
                    }
                }
            }
            total += hits;
            report.Append($"{clip}: {hits}{(first != null ? " (가장 깊음 " + first + ")" : "")}\n");
        }
        Object.DestroyImmediate(root);
        return $"뚫림 {total}\n" + report;
    }

    /// <summary>a 상자의 샘플 점이 b 상자 안으로 들어간 가장 깊은 거리 (m, 0 이면 안 들어감). 베벨만큼 b 를 줄여서 본다</summary>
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
            // 베벨 때문에 모서리는 조금 안쪽
            var q = new Vector3(i * ha.x, j * ha.y, k * ha.z) * ((i != 0 ? 1 : 0) + (j != 0 ? 1 : 0) + (k != 0 ? 1 : 0) > 1 ? 0.9f : 1f);
            var pb = toB.MultiplyPoint3x4(q);
            // b 가 위로 좁아지면 그 높이의 폭으로
            float tt = Mathf.Clamp01((pb.y + hb.y) / (2 * hb.y));
            float bx = hb.x * Mathf.Lerp(b.taperBot.x, b.taperTop.x, tt), bz = hb.z * Mathf.Lerp(b.taperBot.y, b.taperTop.y, tt);
            float dx = bx - Mathf.Abs(pb.x), dy = hb.y - Mathf.Abs(pb.y), dz = bz - Mathf.Abs(pb.z);
            if (dx > 0 && dy > 0 && dz > 0) worst = Mathf.Max(worst, Mathf.Min(dx, Mathf.Min(dy, dz)) - rad * 0.3f);
        }
        return worst;
    }
}
