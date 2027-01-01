// 집 안: 거실과 내 방(유치원생~고등학생), 기숙사 방(대학생). 동네와 떨어진 곳에 실행할 때 만든다.
// 벽 · 천장 · 큰 가구에는 충돌체가 있어서 몸도 카메라(AvoidObstacles)도 지나가지 못한다.
// 방향은 동네와 같다: 들어오는 문이 남쪽(-z)이라 들어오면 북쪽을 본다.
using System.Collections.Generic;
using LifeRpg.Core;
using UnityEngine;

public class LifeHouse : MonoBehaviour
{
    // 이야기 무대(x = 200 근처)와 겹치지 않게 반대쪽에 둔다
    static readonly Vector3 HomeAt = new(-300, 0, 0), DormAt = new(-300, 0, 60);
    const float Tall = 3.1f;

    /// <summary>들어와서 서는 자리, 자고 일어나는 자리</summary>
    public Vector3 Entry { get; private set; }
    public Vector3 Bedside { get; private set; }
    /// <summary>집에 있는 엄마 (기숙사에는 없다)</summary>
    public Transform Mom { get; private set; }

    readonly List<Renderer> panes = new();
    readonly List<(Light l, float power)> lamps = new();
    readonly Dictionary<(int, float), Material> mats = new();
    Transform room;
    (StageKey stage, bool line)? built;

    /// <summary>시기에 맞는 방으로 꾸민다 (이미 그 모습이면 그대로)</summary>
    public void Build(StageKey stage, string momFigure, bool heightLine)
    {
        if (built == (stage, heightLine)) return;
        built = (stage, heightLine);
        if (room) { room.gameObject.SetActive(false); Destroy(room.gameObject); }
        panes.Clear();
        lamps.Clear();
        Mom = null;
        bool dorm = stage == StageKey.University;
        room = new GameObject(dorm ? "Dorm Room" : "Home Rooms").transform;
        room.SetParent(transform, false);
        room.position = dorm ? DormAt : HomeAt;
        if (dorm) Dorm();
        else
        {
            Living(momFigure);
            if (heightLine) HeightMarks(stage);
            MyRoom(stage);
        }
    }

    public void Show(bool on)
    {
        if (room) room.gameObject.SetActive(on);
    }

    /// <summary>창밖의 빛 (0 아침 1 오후 2 저녁)</summary>
    public void SetSlot(int slot)
    {
        var m = slot switch { 0 => Glow(0x9FD4FF, 1.1f), 1 => Glow(0xFFD9A0, 1.1f), _ => Glow(0x1D2B4A, 0.6f) };
        foreach (var p in panes) if (p) p.sharedMaterial = m;
        foreach (var (l, power) in lamps) if (l) l.intensity = power * (slot == 2 ? 1.8f : 1);   // 저녁에는 창밖이 어두운 만큼 등을 더 밝게
    }

    // ---------------- 재료와 상자 ----------------
    void OnDestroy() { foreach (var m in mats.Values) Destroy(m); }

    Material Mat(int hex) => Glow(hex, 0);
    Material Glow(int hex, float power)
    {
        if (mats.TryGetValue((hex, power), out var m)) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Palette.Hex(hex));
        m.SetFloat("_Smoothness", 0.25f);
        if (power > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", (Color)Palette.Hex(hex) * power);
        }
        return mats[(hex, power)] = m;
    }

    Transform Make(PrimitiveType type, int color, Vector3 pos, Vector3 size, bool solid, float glow)
    {
        var go = GameObject.CreatePrimitive(type);
        var c = go.GetComponent<Collider>();
        if (!solid) { c.enabled = false; Destroy(c); }
        go.transform.SetParent(room, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Glow(color, glow);
        return go.transform;
    }
    Transform Box(int color, float x, float y, float z, float w, float h, float d, bool solid = false, float glow = 0) => Make(PrimitiveType.Cube, color, new Vector3(x, y, z), new Vector3(w, h, d), solid, glow);
    Transform Ball(int color, float x, float y, float z, float s, float glow = 0) => Make(PrimitiveType.Sphere, color, new Vector3(x, y, z), Vector3.one * s, false, glow);
    Transform Cyl(int color, float x, float y, float z, float s, float h, float glow = 0) => Make(PrimitiveType.Cylinder, color, new Vector3(x, y, z), new Vector3(s, h / 2, s), false, glow);

    void Lamp(float x, float y, float z, int color, float range, float power)
    {
        var l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(room, false);
        l.transform.localPosition = new Vector3(x, y, z);
        l.type = LightType.Point;
        l.range = range;
        l.intensity = power;
        l.color = Palette.Hex(color);
        lamps.Add((l, power));
    }
    /// <summary>천장 등: 갓과 빛</summary>
    void Ceiling(float x, float z, float range, float power)
    {
        Cyl(0xFFE8C8, x, Tall - 0.06f, z, 0.8f, 0.12f, 1.4f);
        Lamp(x, Tall - 0.95f, z, 0xFFE2B8, range, power);
    }

    /// <summary>방바닥과 천장 (x0~x1, z0~z1 은 벽 안쪽)</summary>
    void Floor(float x0, float x1, float z0, float z1, int a, int b)
    {
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0;
        Box(a, cx, -0.25f, cz, w + 0.4f, 0.5f, d + 0.4f, true);
        for (float z = z0 + 0.4f; z < z1; z += 0.8f) Box(b, cx, 0.004f, z, w, 0.008f, 0.03f);   // 마루 줄
        Box(0x8F8A96, cx, Tall + 0.15f, cz, w + 0.4f, 0.3f, d + 0.4f, true);
    }

    /// <summary>벽 한 장 (충돌체). 두께 0.2, 걸레받이는 안쪽 면에 따로</summary>
    void Wall(int color, float x0, float x1, float z0, float z1, float y0 = 0, float y1 = Tall) =>
        Box(color, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, true);

    /// <summary>창문: 벽 안쪽 면에 붙인다. side 면 동서쪽 벽. inward 는 방 안쪽 방향(+1, -1)</summary>
    void Window(float x, float y, float z, float w, float h, bool side, int inward)
    {
        void B(int c, float u, float v, float off, float bw, float bh, float bd)
        {
            var t = side ? Box(c, x + inward * off, y + v, z + u, bd, bh, bw) : Box(c, x + u, y + v, z + inward * off, bw, bh, bd);
            if (c == 0x1D2B4A) panes.Add(t.GetComponent<Renderer>());
        }
        B(0x1D2B4A, 0, 0, 0.02f, w, h, 0.04f);
        foreach (float u in new[] { -w / 2, 0, w / 2 }) B(0xE6E0D0, u, 0, 0.05f, 0.07f, h + 0.07f, 0.06f);
        foreach (float v in new[] { -h / 2, h / 2 }) B(0xE6E0D0, 0, v, 0.05f, w + 0.07f, 0.07f, 0.06f);
    }

    /// <summary>바깥으로 나가는 문 (남쪽 벽 z 안쪽 면)</summary>
    void ExitDoor(float x, float z)
    {
        Box(0xE6E0D0, x, 1.1f, z + 0.03f, 1.3f, 2.24f, 0.06f);
        Box(0x9A5B34, x, 1.06f, z + 0.06f, 1.08f, 2.1f, 0.06f);
        Box(0x7F4828, x, 1.5f, z + 0.095f, 0.76f, 0.75f, 0.02f);
        Box(0x7F4828, x, 0.6f, z + 0.095f, 0.76f, 0.65f, 0.02f);
        Ball(0xFFD23F, x + 0.42f, 1.02f, z + 0.14f, 0.09f);
        Box(0xB47850, x, 0.012f, z + 0.75f, 1.5f, 0.024f, 0.8f);
        for (int i = 0; i < 2; i++) Box(0xF2F2EA, x + 1.0f + i * 0.17f, 0.05f, z + 0.3f, 0.12f, 0.1f, 0.3f);   // 신발
    }

    void Books(float x, float y, float z, int n, int seed, bool side = false)
    {
        int[] cs = { 0xFF6B6B, 0x4DABF7, 0xFFD43B, 0x1FD18B, 0xB197FC };
        for (int i = 0; i < n; i++)
        {
            float h = 0.24f + (i * 7 + seed) % 3 * 0.04f, at = i * 0.085f;
            if (side) Box(cs[(i + seed) % 5], x, y + h / 2, z + at, 0.2f, h, 0.075f);
            else Box(cs[(i + seed) % 5], x + at, y + h / 2, z, 0.075f, h, 0.2f);
        }
    }

    void Spot(string key, string label, string icon, float x, float z, float reach, float labelY, string npc = null)
    {
        var go = new GameObject("Spot " + key);
        go.SetActive(false);   // 값을 다 넣은 뒤에, 켜는 것은 LifeGame 이
        go.transform.SetParent(room, false);
        go.transform.localPosition = new Vector3(x, 0, z);
        var s = go.AddComponent<LifeSpot>();
        (s.key, s.label, s.icon, s.npc, s.reach, s.labelY, s.world) = (key, label, icon, npc, reach, labelY, "house");
    }

    // ---------------- 거실 (9 x 8) ----------------
    void Living(string momFigure)
    {
        const int wall = 0x8C7F86;
        Floor(-4.5f, 4.5f, -4, 4, 0x8A5F42, 0x6F4A32);
        Wall(wall, -4.7f, 4.7f, 4, 4.2f);
        Wall(wall, -4.7f, 4.7f, -4.2f, -4);
        Wall(wall, -4.7f, -4.5f, -4.2f, 4.2f);
        // 내 방과 붙은 벽: 문이 있는 가운데만 뚫려 있다
        Wall(wall, 4.5f, 4.7f, -4.2f, -0.7f);
        Wall(wall, 4.5f, 4.7f, 0.7f, 4.2f);
        Wall(wall, 4.5f, 4.7f, -0.7f, 0.7f, 2.25f);
        foreach (float z in new[] { -0.73f, 0.73f }) Box(0xE6E0D0, 4.6f, 1.12f, z, 0.3f, 2.25f, 0.07f);
        Box(0xE6E0D0, 4.6f, 2.24f, 0, 0.3f, 0.07f, 1.53f);
        foreach (float z in new[] { -3.97f, 3.97f }) Box(0x4A3A34, 0, 0.07f, z, 9, 0.14f, 0.05f);
        Box(0x4A3A34, -4.47f, 0.07f, 0, 0.05f, 0.14f, 8);

        ExitDoor(0, -4);
        Spot("exit", "나가는 문", "", 0, -3.3f, 1.3f, 2.35f);
        Entry = room.position + new Vector3(0, 0.1f, -1.3f);

        // 부엌: 북쪽 벽
        Box(0x5C6B80, -2.9f, 0.45f, 3.65f, 3.0f, 0.9f, 0.7f, true);
        Box(0xE8E6E0, -2.9f, 0.93f, 3.63f, 3.1f, 0.06f, 0.78f);
        for (int i = 0; i < 3; i++) Box(0x6D7E96, -3.9f + i, 0.45f, 3.29f, 0.86f, 0.72f, 0.03f);
        Cyl(0xB0413E, -3.7f, 1.06f, 3.6f, 0.36f, 0.2f);   // 냄비
        Cyl(0x2A2F37, -3.7f, 1.18f, 3.6f, 0.1f, 0.05f);
        Box(0xB8BCC4, -2.3f, 0.97f, 3.6f, 0.7f, 0.03f, 0.42f);
        Window(-2.9f, 1.85f, 4, 1.8f, 1.1f, false, -1);
        Box(0xDDE3EA, -0.75f, 1.0f, 3.6f, 0.9f, 2.0f, 0.75f, true);   // 냉장고
        Box(0x9AA4B2, -0.75f, 1.3f, 3.21f, 0.86f, 0.02f, 0.02f);
        foreach (var (c, x, y) in new[] { (0xFF6B9A, -1.0f, 1.65f), (0xFFD23F, -0.6f, 1.55f), (0x1FD18B, -0.8f, 1.05f) }) Box(c, x, y, 3.215f, 0.13f, 0.13f, 0.02f);

        // 식탁
        Box(0xA87446, -3.0f, 0.72f, 1.3f, 1.5f, 0.08f, 1.0f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Box(0x7A5236, -3.0f + sx * 0.65f, 0.34f, 1.3f + sz * 0.4f, 0.08f, 0.68f, 0.08f);
        foreach (int s in new[] { -1, 1 })
        {
            Box(0x7A5236, -3.0f, 0.42f, 1.3f + s * 0.85f, 0.5f, 0.07f, 0.46f);
            Box(0x7A5236, -3.0f, 0.2f, 1.3f + s * 0.85f, 0.4f, 0.4f, 0.36f);
            Box(0x7A5236, -3.0f, 0.75f, 1.3f + s * 1.06f, 0.5f, 0.6f, 0.06f);
        }
        Cyl(0xF2F2EA, -3.0f, 0.8f, 1.3f, 0.5f, 0.08f);
        foreach (var (x, z) in new[] { (-3.1f, 1.25f), (-2.9f, 1.27f), (-3.0f, 1.42f) }) Ball(0xFF8A30, x, 0.88f, z, 0.16f);   // 귤

        // 소파 · 깔개 · 텔레비전
        Box(0x3E6B78, -3.95f, 0.28f, -1.9f, 1.0f, 0.42f, 2.4f, true);
        Box(0x35596B, -4.3f, 0.7f, -1.9f, 0.3f, 0.65f, 2.4f, true);
        foreach (int s in new[] { -1, 1 }) Box(0x35596B, -3.95f, 0.5f, -1.9f + s * 1.25f, 1.0f, 0.4f, 0.24f);
        Box(0xFFB347, -4.0f, 0.68f, -2.6f, 0.2f, 0.42f, 0.42f).localRotation = Quaternion.Euler(0, 0, 18);
        Window(-4.5f, 1.85f, -1.9f, 1.7f, 1.0f, true, 1);
        Cyl(0xC96F4A, -1.6f, 0.01f, -1.9f, 2.6f, 0.02f);
        Cyl(0xE39A6A, -1.6f, 0.016f, -1.9f, 1.9f, 0.02f);
        Box(0x6B4A32, 4.2f, 0.25f, -2.6f, 0.5f, 0.5f, 1.9f, true);
        Box(0x15161A, 4.25f, 0.95f, -2.6f, 0.08f, 0.8f, 1.4f);
        Box(0x24344F, 4.2f, 0.95f, -2.6f, 0.02f, 0.7f, 1.3f, false, 0.5f);

        // 액자 · 시계 · 화분
        foreach (var (x, y, c) in new[] { (1.0f, 1.85f, 0xFFCF8A), (1.75f, 1.7f, 0x9EC2FF), (2.45f, 1.9f, 0xFFB4BE) })
        {
            Box(0x6B4A32, x, y, 3.97f, 0.56f, 0.44f, 0.05f);
            Box(c, x, y, 3.94f, 0.46f, 0.34f, 0.02f);
        }
        Cyl(0xF2F2EA, 0.25f, 2.4f, 3.96f, 0.42f, 0.05f).localRotation = Quaternion.Euler(90, 0, 0);
        Box(0x1E222A, 0.25f, 2.45f, 3.92f, 0.03f, 0.13f, 0.02f);
        Box(0x1E222A, 0.3f, 2.4f, 3.92f, 0.11f, 0.03f, 0.02f);
        Box(0x6B4A32, 2.0f, 0.4f, 3.7f, 1.9f, 0.8f, 0.5f, true);
        Cyl(0xFFF1DC, 2.6f, 0.9f, 3.7f, 0.2f, 0.2f);
        Ball(0x3F8A3C, 2.6f, 1.12f, 3.7f, 0.36f);
        Books(1.25f, 0.8f, 3.7f, 6, 2);
        Cyl(0xB4603C, 4.05f, 0.2f, 3.55f, 0.42f, 0.4f);
        foreach (var (x, y, z) in new[] { (4.05f, 0.75f, 3.55f), (3.9f, 1.05f, 3.45f), (4.12f, 1.25f, 3.6f) }) Ball(0x2F7A42, x, y, z, 0.55f);

        Ceiling(0, 0, 10, 9);
        Lamp(-2.9f, 2.3f, 2.6f, 0xFFD9A8, 5, 3);

        // 엄마: 방 한가운데쯤 (대화 카메라가 물러설 자리가 있게)
        var at = new Vector3(1.2f, 0, 1.9f);   // 문 앞을 비켜서: 카메라가 내 방으로 넘어가지 않는다
        Spot("friend", "엄마", "💬", at.x, at.z, 1.9f, 2.3f, "mom");
        var prefab = Resources.Load<GameObject>("Life/Figures/npc-" + momFigure);
        if (prefab)
        {
            Mom = Instantiate(prefab, room).transform;
            Mom.localScale = Vector3.one * 1.06f;
            Mom.SetLocalPositionAndRotation(at, Quaternion.Euler(0, 180, 0));
        }
        var block = new GameObject("Mom Block").AddComponent<CapsuleCollider>();
        block.transform.SetParent(room, false);
        block.transform.localPosition = at + Vector3.up * 0.85f;
        (block.radius, block.height) = (0.35f, 1.7f);
    }

    /// <summary>벽의 키 재기 줄: 아기 때 그은 줄 위로 시기마다 하나씩 (의뢰에서 줄을 그었을 때만)</summary>
    void HeightMarks(StageKey now)
    {
        Box(0xF4F1E8, 4.49f, 1.0f, 1.5f, 0.02f, 1.9f, 0.5f);
        for (var s = StageKey.Baby; s <= now; s++)
        {
            float y = Figure.Scale(s) * 1.7f;
            bool last = s == now;
            Box(last ? 0xFF6B1A : 0x5A6478, 4.475f, y, 1.5f, 0.02f, last ? 0.035f : 0.022f, last ? 0.44f : 0.34f);
            Ball(last ? 0xFF6B1A : 0x5A6478, 4.475f, y + 0.07f, 1.33f, 0.05f);
        }
    }

    // ---------------- 내 방 (6 x 6, 거실 동쪽) ----------------
    void MyRoom(StageKey stage)
    {
        var (wall, floorA, floorB, blanket, rug) = stage switch
        {
            StageKey.Kinder => (0xE0B66A, 0xA9774E, 0x8A5F3E, 0xFFD23F, 0x6CC4A1),
            StageKey.Elementary => (0x7FA8C9, 0x9A6B48, 0x7C5438, 0x1FB58A, 0xE8A04C),
            StageKey.Middle => (0x6B6A94, 0x7A5640, 0x5F4130, 0x7B4FD0, 0x3A3F63),
            _ => (0x556072, 0x6F5040, 0x553C30, 0xD8662A, 0x2C3A55),
        };
        Floor(4.7f, 10.7f, -2, 4, floorA, floorB);
        Wall(wall, 4.7f, 10.9f, 4, 4.2f);
        Wall(wall, 4.7f, 10.9f, -2.2f, -2);
        Wall(wall, 10.7f, 10.9f, -2.2f, 4.2f);
        // 거실과 나눠 쓰는 벽의 이쪽 면
        Box(wall, 4.71f, Tall / 2, 2.38f, 0.02f, Tall, 3.24f);
        Box(wall, 4.71f, Tall / 2, -1.38f, 0.02f, Tall, 1.24f);
        Box(wall, 4.71f, 2.69f, 0, 0.02f, 0.82f, 1.54f);
        foreach (float z in new[] { -1.97f, 3.97f }) Box(0x4A3A34, 7.7f, 0.07f, z, 6, 0.14f, 0.05f);

        // 침대 (북동쪽 구석)
        Box(0x8A5A3B, 9.45f, 0.22f, 3.2f, 2.4f, 0.44f, 1.4f, true);
        Box(0x6F452B, 10.62f, 0.55f, 3.2f, 0.12f, 1.1f, 1.45f);
        Box(0xF2F2EA, 9.45f, 0.48f, 3.2f, 2.3f, 0.14f, 1.3f);
        Box(blanket, 9.05f, 0.54f, 3.18f, 1.5f, 0.14f, 1.36f);
        Box(0xF8F4EC, 10.2f, 0.61f, 3.2f, 0.45f, 0.16f, 0.85f);
        Spot("rest", "쉬기", "😴", 8.9f, 2.0f, 1.5f, 1.6f);
        Bedside = room.position + new Vector3(8.4f, 0.1f, 1.6f);

        // 책상 (동쪽 창 아래) · 의자
        Window(10.7f, 1.8f, 0.1f, 1.7f, 1.1f, true, -1);
        bool tiny = stage == StageKey.Kinder;
        float top = tiny ? 0.48f : 0.72f;
        Box(0xA87446, 10.3f, top, 0.1f, 0.75f, 0.07f, 1.7f, true);
        foreach (int s in new[] { -1, 1 }) Box(0x7A5236, 10.3f, top / 2, 0.1f + s * 0.78f, 0.65f, top, 0.07f);
        Box(0x7A5236, 9.55f, top * 0.58f, 0.1f, 0.42f, 0.06f, 0.42f);
        Box(0x7A5236, 9.55f, top * 0.29f, 0.1f, 0.32f, top * 0.58f, 0.32f);
        Box(0x7A5236, 9.36f, top * 0.9f, 0.1f, 0.05f, 0.45f, 0.42f);

        // 책장 (남쪽 벽) · 깔개
        Box(0x6B4A32, 9.0f, 0.85f, -1.75f, 1.5f, 1.7f, 0.45f, true);
        for (int i = 0; i < 3; i++) Box(0x3E2C20, 9.0f, 0.38f + i * 0.52f, -1.51f, 1.36f, 0.42f, 0.02f);
        Cyl(rug, 7.5f, 0.01f, 1.0f, 2.8f, 0.02f);
        Ceiling(7.7f, 1, 8, 7);

        switch (stage)
        {
            case StageKey.Kinder: KinderThings(top); break;
            case StageKey.Elementary: ElementaryThings(top); break;
            case StageKey.Middle: MiddleThings(top); break;
            default: HighThings(top); break;
        }
    }

    /// <summary>북쪽 벽의 종이 (그림 · 포스터 · 달력)</summary>
    void Paper(float x, float y, float w, float h, int paper) => Box(paper, x, y, 3.98f, w, h, 0.03f);

    void KinderThings(float top)
    {
        // 블록 탑 · 공룡 · 크레용 그림 · 별 모양 등
        int[] cs = { 0xFF6B6B, 0x4DABF7, 0xFFD43B, 0x1FD18B };
        for (int i = 0; i < 7; i++) Box(cs[i % 4], 6.0f + (i < 4 ? i * 0.3f : i - 4 < 2 ? 0.15f + (i - 4) * 0.3f : 0.3f), 0.14f + (i < 4 ? 0 : i < 6 ? 0.28f : 0.56f), 3.4f, 0.28f, 0.28f, 0.28f);
        Box(0x3FAE6A, 7.5f, 0.3f, 1.1f, 0.5f, 0.3f, 0.3f);
        Box(0x3FAE6A, 7.25f, 0.55f, 1.1f, 0.2f, 0.4f, 0.22f);
        Box(0x3FAE6A, 7.14f, 0.74f, 1.1f, 0.34f, 0.18f, 0.24f);
        Box(0x2F8A50, 7.85f, 0.26f, 1.1f, 0.3f, 0.14f, 0.14f);
        foreach (int s in new[] { -1, 1 }) Box(0x2F8A50, 7.5f, 0.08f, 1.1f + s * 0.1f, 0.3f, 0.16f, 0.1f);
        foreach (var (x, y, sun, hill) in new[] { (5.5f, 1.6f, 0xFF8A3A, 0x6CC46C), (6.4f, 1.75f, 0xFF6B9A, 0x4DABF7), (7.3f, 1.58f, 0xFFD43B, 0xB197FC) })
        {
            Paper(x, y, 0.66f, 0.5f, 0xFFF8EC);
            Box(sun, x + 0.15f, y + 0.1f, 3.955f, 0.15f, 0.15f, 0.02f);
            Box(hill, x, y - 0.14f, 3.955f, 0.5f, 0.12f, 0.02f);
        }
        Ball(0xFFE37A, 10.45f, 1.35f, 2.2f, 0.26f, 1.6f);
        Box(0xFFF8EC, 10.25f, top + 0.05f, 0.1f, 0.35f, 0.02f, 0.5f);
        for (int i = 0; i < 3; i++) Box(cs[i], 10.15f, top + 0.06f, 0.55f + i * 0.07f, 0.2f, 0.03f, 0.03f);
        for (int i = 0; i < 3; i++) Ball(cs[i], 8.6f + i * 0.4f, 0.36f + i % 2 * 0.52f, -1.5f, 0.28f);
        Books(8.5f, 1.25f, -1.55f, 5, 1);
    }

    void ElementaryThings(float top)
    {
        // 책가방 · 지구본 · 태권도 띠 · 줄넘기 · 시간표
        Box(0xE8503A, 9.2f, 0.26f, 1.25f, 0.4f, 0.5f, 0.3f);
        Box(0xB83A2A, 9.2f, 0.2f, 1.08f, 0.32f, 0.24f, 0.08f);
        Cyl(0x6B4A32, 10.4f, top + 0.08f, 0.7f, 0.18f, 0.08f);
        Ball(0x4DABF7, 10.4f, top + 0.28f, 0.7f, 0.32f);
        Box(0x6CC46C, 10.28f, top + 0.3f, 0.7f, 0.1f, 0.12f, 0.16f);
        Box(0xF8F4EC, 10.2f, top + 0.05f, 0.0f, 0.32f, 0.02f, 0.45f);
        Box(0xFFD43B, 10.15f, top + 0.07f, -0.4f, 0.2f, 0.03f, 0.03f);
        Box(0x2A2F37, 6.0f, 1.75f, 3.97f, 1.1f, 0.06f, 0.05f);
        foreach (var (x, h) in new[] { (5.75f, 0.55f), (6.15f, 0.7f) }) Box(0xFFD23F, x, 1.75f - h / 2, 3.94f, 0.09f, h, 0.04f);
        Box(0xFFD23F, 5.95f, 1.74f, 3.93f, 0.5f, 0.1f, 0.05f);
        Paper(7.2f, 1.7f, 0.8f, 0.62f, 0xFFF8EC);
        int[] cs = { 0xFF8787, 0x74C0FC, 0xFFD43B, 0x8CE99A };
        for (int i = 0; i < 15; i++) Box(cs[(i * 3 + i / 5) % 4], 6.94f + i % 5 * 0.13f, 1.87f - i / 5 * 0.16f, 3.955f, 0.1f, 0.12f, 0.02f);
        for (int i = 0; i < 3; i++) Books(8.45f, 0.19f + i * 0.52f, -1.55f, 9 + i * 2, i);
        Ball(0xFF8A3A, 6.1f, 0.17f, 2.9f, 0.34f);
    }

    void MiddleThings(float top)
    {
        // 헤드폰 · 음악 포스터 · 축구공 · 스피커 · 문 옆 쪽지
        Paper(6.0f, 1.7f, 0.8f, 1.1f, 0x1B1F33);
        Cyl(0xFF4FA3, 6.0f, 1.8f, 3.95f, 0.5f, 0.03f).localRotation = Quaternion.Euler(90, 0, 0);
        Cyl(0x1B1F33, 6.0f, 1.8f, 3.93f, 0.14f, 0.03f).localRotation = Quaternion.Euler(90, 0, 0);
        Box(0xFFD23F, 6.0f, 1.32f, 3.95f, 0.55f, 0.08f, 0.02f);
        Paper(7.15f, 1.75f, 0.7f, 0.9f, 0x29E3FF);
        for (int i = 0; i < 4; i++) Box(0x1B1F33, 6.94f + i * 0.14f, 1.55f + (i % 2 == 0 ? 0.1f : 0.18f), 3.95f, 0.07f, 0.25f + i % 2 * 0.2f, 0.02f);
        Ball(0xF2F2EA, 6.1f, 0.19f, 3.2f, 0.38f);
        foreach (var (x, y, z) in new[] { (6.1f, 0.24f, 3.04f), (5.97f, 0.14f, 3.07f), (6.24f, 0.13f, 3.08f) }) Ball(0x1E222A, x, y, z, 0.1f);
        foreach (int s in new[] { -1, 1 }) { Box(0x1E222A, 10.4f, top + 0.24f, 0.1f + s * 0.68f, 0.26f, 0.42f, 0.24f); Cyl(0x8A93A6, 10.26f, top + 0.26f, 0.1f + s * 0.68f, 0.16f, 0.02f).localRotation = Quaternion.Euler(0, 0, 90); }
        Box(0xFF4FA3, 10.2f, top + 0.06f, 0.0f, 0.1f, 0.06f, 0.1f);
        Box(0xFF4FA3, 10.2f, top + 0.06f, 0.24f, 0.1f, 0.06f, 0.1f);
        Box(0x2A2F37, 10.12f, top + 0.06f, 0.12f, 0.04f, 0.04f, 0.3f);
        Box(0xFFF3A0, 4.73f, 1.45f, 1.1f, 0.02f, 0.24f, 0.3f);
        for (int i = 0; i < 3; i++) Books(8.45f, 0.19f + i * 0.52f, -1.55f, 11 - i * 3, i + 1);
        Lamp(10.2f, 1.5f, 0.1f, 0xC79BFF, 3, 1.5f);
    }

    void HighThings(float top)
    {
        // 농구공 · 유니폼 · 문제집 탑 · 달력 · 스탠드
        Ball(0xE8702A, 6.0f, 0.2f, 3.3f, 0.4f);
        Box(0xFF6B1A, 6.0f, 1.75f, 3.96f, 0.7f, 0.8f, 0.04f);
        foreach (int s in new[] { -1, 1 }) Box(0xFF6B1A, 6.0f + s * 0.38f, 2.02f, 3.96f, 0.2f, 0.26f, 0.04f);
        Box(0xFFFFFF, 5.9f, 1.75f, 3.93f, 0.07f, 0.34f, 0.02f);
        Box(0xFFFFFF, 6.1f, 1.75f, 3.93f, 0.07f, 0.34f, 0.02f);
        Paper(7.3f, 1.75f, 0.76f, 0.7f, 0xF8F4EC);
        Box(0xD0453A, 7.3f, 2.03f, 3.955f, 0.76f, 0.14f, 0.02f);
        for (int i = 0; i < 21; i++) Box(i < 13 ? 0xD0453A : 0xB8BCC4, 7.03f + i % 7 * 0.09f, 1.86f - i / 7 * 0.13f, 3.955f, 0.05f, 0.05f, 0.02f);
        int[] cs = { 0x4DABF7, 0xF2F2EA, 0xFF8787, 0x8CE99A, 0xFFD43B };
        for (int i = 0; i < 6; i++) Box(cs[i % 5], 10.4f, top + 0.07f + i * 0.07f, 0.72f, 0.34f, 0.065f, 0.26f).localRotation = Quaternion.Euler(0, i * 9 % 20 - 8, 0);
        Box(0xF8F4EC, 10.2f, top + 0.05f, 0.05f, 0.34f, 0.03f, 0.5f);
        Cyl(0x2A2F37, 10.45f, top + 0.22f, -0.5f, 0.05f, 0.4f);
        Ball(0xFFE2B0, 10.38f, top + 0.45f, -0.5f, 0.2f, 2f);
        Lamp(10.1f, 1.4f, -0.4f, 0xFFE2B0, 3, 1.5f);
        for (int i = 0; i < 3; i++) Books(8.45f, 0.19f + i * 0.52f, -1.55f, 13, i);
        Box(0x24324F, 9.2f, 0.26f, 1.25f, 0.42f, 0.52f, 0.3f);   // 가방
    }

    // ---------------- 기숙사 (8 x 6.4): 에필로그의 방과 같은 색 · 같은 가구 ----------------
    void Dorm()
    {
        const int wall = 0x4A5670;
        Floor(-4, 4, -3.2f, 3.2f, 0x6A4A34, 0x553A28);
        Wall(wall, -4.2f, 4.2f, 3.2f, 3.4f);
        Wall(wall, -4.2f, 4.2f, -3.4f, -3.2f);
        Wall(0x434E66, -4.2f, -4, -3.4f, 3.4f);
        Wall(0x434E66, 4, 4.2f, -3.4f, 3.4f);
        foreach (float z in new[] { -3.17f, 3.17f }) Box(0x2A2F37, 0, 0.08f, z, 8, 0.16f, 0.05f);
        ExitDoor(0, -3.2f);
        Spot("exit", "나가는 문", "", 0, -2.5f, 1.3f, 2.35f);
        Entry = room.position + new Vector3(0, 0.1f, -0.7f);

        Window(0.3f, 1.65f, 3.2f, 1.9f, 1.2f, false, -1);
        // 침대
        Box(0x8A5A3B, 2.7f, 0.25f, 2.35f, 2.4f, 0.5f, 1.5f, true);
        Box(0x3D5BD0, 2.7f, 0.56f, 2.35f, 2.3f, 0.16f, 1.4f);
        Box(0xF4F1E8, 3.5f, 0.7f, 2.35f, 0.6f, 0.16f, 1.0f);
        Spot("rest", "침대", "😴", 2.2f, 1.1f, 1.5f, 1.6f);
        Bedside = room.position + new Vector3(1.6f, 0.1f, 0.7f);
        // 책상
        Box(0x8A5A3B, -2.6f, 0.72f, 2.7f, 1.8f, 0.08f, 0.85f, true);
        foreach (int s in new[] { -1, 1 }) Box(0x6A4430, -2.6f + s * 0.82f, 0.35f, 2.7f, 0.08f, 0.7f, 0.75f);
        Box(0x6A4430, -2.6f, 0.42f, 1.9f, 0.45f, 0.06f, 0.45f);
        Box(0x6A4430, -2.6f, 0.2f, 1.9f, 0.34f, 0.4f, 0.34f);
        Box(0x6A4430, -2.6f, 0.68f, 1.69f, 0.45f, 0.5f, 0.05f);
        Box(0xB8BCC4, -2.6f, 0.78f, 2.55f, 0.5f, 0.03f, 0.34f);
        Box(0x29E3FF, -2.6f, 0.96f, 2.74f, 0.48f, 0.32f, 0.03f, false, 0.7f);
        for (int i = 0; i < 4; i++) Box(new[] { 0xFF6B6B, 0xFFD43B, 0x4DABF7, 0xF2F2EA }[i], -3.25f, 0.8f + i * 0.07f, 2.75f, 0.4f, 0.065f, 0.3f);
        Ball(0xFFD9A8, -1.95f, 1.1f, 2.85f, 0.26f, 2f);
        Cyl(0x2A2F37, -1.95f, 0.87f, 2.85f, 0.05f, 0.24f);
        // 책장 · 옷걸이 · 농구공 · 가족 사진
        Box(0x6B4A32, -3.72f, 0.95f, 0.1f, 0.5f, 1.9f, 1.5f, true);
        for (int i = 0; i < 3; i++) { Box(0x3E2C20, -3.46f, 0.42f + i * 0.58f, 0.1f, 0.02f, 0.46f, 1.36f); Books(-3.5f, 0.2f + i * 0.58f, -0.48f, 12 - i * 2, i, true); }
        Ball(0xE8702A, 3.6f, 0.2f, -2.7f, 0.4f);
        Cyl(0x2A2F37, -3.6f, 0.9f, -2.7f, 0.06f, 1.8f);
        Box(0xD8662A, -3.6f, 1.25f, -2.62f, 0.5f, 0.8f, 0.16f);
        Box(0x6B4A32, 2.7f, 1.75f, 3.17f, 0.56f, 0.44f, 0.05f);
        Box(0xFFCF8A, 2.7f, 1.75f, 3.14f, 0.46f, 0.34f, 0.02f);
        Box(0x8A5A3B, 3.65f, 0.55f, -0.6f, 0.6f, 1.1f, 1.2f, true);   // 서랍장
        foreach (float y in new[] { 0.3f, 0.65f }) Box(0xFFD23F, 3.33f, y, -0.6f, 0.03f, 0.04f, 0.3f);
        Cyl(0x8C3F38, 0, 0.01f, 0.5f, 2.4f, 0.02f);
        Ceiling(0, 0.2f, 9, 8);
    }

    // ---------------- 동네의 집 앞 ----------------
    /// <summary>"우리 집" 건물 앞면에 문을 단다 (front: 벽 바깥 면의 바닥 가운데, 바깥은 -z)</summary>
    public void FrontDoor(Transform town, Vector3 front)
    {
        room = new GameObject("Home Front Door").transform;
        room.SetParent(town, false);
        room.position = front;
        Box(0xE6E0D0, 0, 1.15f, -0.04f, 1.5f, 2.34f, 0.08f);
        Box(0x9A5B34, 0, 1.1f, -0.1f, 1.2f, 2.16f, 0.08f);
        Box(0x7F4828, 0, 0.6f, -0.15f, 0.84f, 0.7f, 0.02f);
        Box(0xFFD9A0, 0, 1.6f, -0.15f, 0.6f, 0.6f, 0.02f, false, 1.2f);
        Box(0x7F4828, 0, 1.6f, -0.17f, 0.05f, 0.6f, 0.02f);
        Ball(0xFFD23F, 0.46f, 1.05f, -0.2f, 0.11f);
        room = null;
    }
}
