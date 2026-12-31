// 본편 Life 씬을 만든다: unity command script run --file AgentScripts/BuildLife.cs --entry BuildLife.All
// 웹판 scenes.ts(아기 방) · town.ts(동네)의 배치를 그대로 옮기되, 웹은 -z 가 앞이라 z 를 뒤집는다 (P(x, z) = (x, 0, -z)).
// 사람 · 고양이 · 줍기 아이템은 단계마다 바뀌어서 실행 중에 LifeGame 이 놓는다. 이 스크립트는 정적인 장소와 자리(LifeSpot)만 만든다.
using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using LifeRpg.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public static class BuildLife
{
    const string MatDir = "Assets/Materials/Life";
    static readonly Dictionary<string, Material> mats = new();
    static Transform root;
    static Font font;
    static readonly Vector3 HomeOrigin = new(200, 0, 0);

    /// <summary>웹 좌표 → Unity 좌표 (z 뒤집기)</summary>
    static Vector3 P(float x, float z, float y = 0) => new(x, y, -z);

    public static string All()
    {
        mats.Clear();
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Life");
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/BlackHanSans.ttf");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var town = new GameObject("Town").transform;
        root = town;
        var placeSign = Town();
        var home = new GameObject("Home").transform;
        home.position = HomeOrigin;
        root = home;
        Home();

        var player = Player(new Vector3(0, 0.1f, -10));
        var cam = Camera(player);
        var sun = Sun();
        Volume();
        var go = new GameObject("Life");
        go.AddComponent<Sfx>();
        var dc = go.AddComponent<DayCycle>();
        dc.sun = sun;
        dc.cam = cam;
        var g = go.AddComponent<LifeGame>();
        g.player = player;
        g.lifeCam = cam.GetComponent<LifeCamera>();
        g.dayCycle = dc;
        g.homeRoot = home;
        g.townRoot = town;
        g.placeSign = placeSign;
        g.homeOrigin = HomeOrigin;

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Life.unity");
        // 본편이 첫 씬, 시즌 모드(Town)는 메뉴에서
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Life.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Town.unity", true),
        };
        AssetDatabase.SaveAssets();
        return $"ok: town {town.childCount} · home {home.childCount} objects, {Object.FindObjectsByType<LifeSpot>(FindObjectsSortMode.None).Length} spots, {mats.Count} materials";
    }

    // ---------------- 재료 · 도형 ----------------
    static Material M(string name, Color c, float smooth = 0.25f, float emission = 0f)
    {
        if (mats.TryGetValue(name, out var m)) return m;
        string path = $"{MatDir}/{name}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
            // URP 는 재질을 다시 검사할 때(빌드 · 가져오기) GI 플래그에 Realtime/Baked 가 없으면 _EMISSION 을 끈다 (BaseShaderGUI.SetMaterialKeywords)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    static Material Hex(int rgb, float smooth = 0.25f, float emission = 0) => M("C" + rgb.ToString("X6") + (emission > 0 ? "E" + (int)(emission * 10) : ""), Palette.Hex(rgb), smooth, emission);

    /// <summary>상자: 웹과 같은 (x, y, z) 중심 · (w, h, d) 크기. 웹 좌표로 받는다</summary>
    static GameObject Cube(int color, float x, float y, float z, float w, float h, float d, bool solid = false, float emission = 0, Transform parent = null, float rotY = 0)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent ? parent : root, false);
        go.transform.localPosition = P(x, z, y);
        go.transform.localScale = new Vector3(w, h, d);
        go.transform.localRotation = Quaternion.Euler(0, -rotY, 0);
        go.GetComponent<Renderer>().sharedMaterial = Hex(color, 0.25f, emission);
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cyl(int color, float x, float y, float z, float r, float h, bool solid = false, float emission = 0)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, y);
        go.transform.localScale = new Vector3(r * 2, h / 2, r * 2);
        go.GetComponent<Renderer>().sharedMaterial = Hex(color, 0.3f, emission);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (solid) go.AddComponent<CapsuleCollider>().height = 2;
        return go;
    }

    static GameObject Ball(int color, float x, float y, float z, float r, float emission = 0)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, y);
        go.transform.localScale = Vector3.one * r * 2;
        go.GetComponent<Renderer>().sharedMaterial = Hex(color, 0.3f, emission);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>보이지 않는 벽 (웹의 b.box)</summary>
    static void Block(float x, float z, float w, float d, float h = 2)
    {
        var go = new GameObject("Block");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, h / 2);
        go.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
    }

    static void Lamp(float x, float y, float z, int color, float range, float intensity = 6)
    {
        var go = new GameObject("Lamp Light");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, y);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = Palette.Hex(color);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static Text Sign(string text, float x, float y, float z, float width, float height = 1.1f)
    {
        var t = new GameObject("Sign " + text).transform;
        t.SetParent(root, false);
        t.localPosition = P(x, z, y);
        Cube(0x14171D, 0, 0, 0, width, height, 0.14f, false, 0, t);
        var glow = Hex(0xFF6B1A, 0.5f, 4f);
        foreach (var (px, py, sx, sy) in new[] { (0f, height / 2, width, 0.07f), (0f, -height / 2, width, 0.07f), (-width / 2, 0f, 0.07f, height), (width / 2, 0f, 0.07f, height) })
        {
            var e = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(e.GetComponent<Collider>());
            e.transform.SetParent(t, false);
            e.transform.localPosition = new Vector3(px, py, -0.08f);
            e.transform.localScale = new Vector3(sx, sy, 0.04f);
            e.GetComponent<Renderer>().sharedMaterial = glow;
        }
        // 카메라(-z 쪽)를 보도록 글자를 앞면(-z)에 둔다
        var cv = new GameObject("Text", typeof(RectTransform), typeof(Canvas));
        cv.transform.SetParent(t, false);
        cv.transform.localPosition = new Vector3(0, 0, -0.09f);
        cv.transform.localScale = Vector3.one * 0.01f;
        cv.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)cv.transform).sizeDelta = new Vector2(width * 100, height * 100);
        var tx = new GameObject("Label", typeof(RectTransform), typeof(Text));
        tx.transform.SetParent(cv.transform, false);
        var trt = (RectTransform)tx.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var label = tx.GetComponent<Text>();
        label.font = font;
        label.fontSize = (int)Mathf.Min(72, height * 62);
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.color = Palette.Hex(0xFFF1DC);
        label.text = text;
        return label;
    }

    static readonly Dictionary<string, int> PadColor = new() { ["intel"] = 0x3D7BFF, ["strength"] = 0xFF3B3B, ["sense"] = 0xB45CFF, ["social"] = 0x1FD18B, ["friend"] = 0x1FD18B, ["rest"] = 0xFFD23F };
    static readonly Dictionary<string, string> Icon = new() { ["intel"] = "📘", ["strength"] = "💪", ["sense"] = "🎨", ["social"] = "💬", ["friend"] = "💬", ["rest"] = "😴", ["grades"] = "💻", ["shop"] = "🛍️", ["job"] = "☕", ["board"] = "📜", ["library"] = "📚" };

    /// <summary>자리: 빛나는 링 패드 + 돌아가는 보석 (사람 자리는 패드 없이)</summary>
    static LifeSpot Spot(string key, string label, float x, float z, float reach, string show = "all", string npc = null, string variant = null, string icon = null, string world = "town")
    {
        var t = new GameObject($"Spot {key} {label}").transform;
        t.SetParent(root, false);
        t.localPosition = P(x, z);
        var s = t.gameObject.AddComponent<LifeSpot>();
        s.key = key;
        s.label = label;
        s.icon = icon ?? (variant == "memory" ? Icon["library"] : Icon.TryGetValue(key, out var i) ? i : "⭐");
        s.npc = npc;
        s.variant = variant;
        s.reach = reach;
        s.show = show;
        s.world = world;
        if (npc != null) return s;
        int col = PadColor.TryGetValue(key, out var c) ? c : 0xFF6B1A;
        var pad = Cyl(col, 0, 0.035f, 0, 1.2f, 0.02f, false, 1.6f);
        pad.transform.SetParent(t, false);
        pad.transform.localPosition = new Vector3(0, 0.035f, 0);
        var inner = Cyl(0x14171D, 0, 0.04f, 0, 0.95f, 0.02f);
        inner.transform.SetParent(t, false);
        inner.transform.localPosition = new Vector3(0, 0.045f, 0);
        var pivot = new GameObject("Marker").transform;
        pivot.SetParent(t, false);
        pivot.localPosition = new Vector3(0, 2.3f, 0);
        var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(gem.GetComponent<Collider>());
        gem.transform.SetParent(pivot, false);
        gem.transform.localScale = Vector3.one * 0.42f;
        gem.transform.localRotation = Quaternion.Euler(45, 0, 45);
        gem.GetComponent<Renderer>().sharedMaterial = Hex(col, 0.7f, 3f);
        s.marker = pivot;
        return s;
    }

    static void Tree(float x, float z, float s = 1)
    {
        Cyl(0x8A5A3B, x, 0.8f * s, z, 0.26f * s, 1.6f * s, true);
        Ball(0x3F8A3C, x, 2.2f * s, z, 1.2f * s);
        Ball(0x52A046, x + 0.5f * s, 2.9f * s, z + 0.2f * s, 0.85f * s);
    }

    static void LampPost(float x, float z, bool light = true)
    {
        Cyl(0x2A2F37, x, 1.9f, z, 0.09f, 3.8f, true);
        Cube(0x2A2F37, x - 0.35f, 3.8f, z, 0.8f, 0.08f, 0.08f);
        Cube(0xFFB066, x - 0.62f, 3.74f, z, 0.5f, 0.12f, 0.3f, false, 4f);
        if (light) Lamp(x - 0.7f, 3.6f, z + 0.2f, 0xFF9A45, 14);
    }

    static void Bollard(float x, float z)
    {
        Cyl(0x2A2F37, x, 0.45f, z, 0.17f, 0.9f, true);
        Cyl(0xFF8A2A, x, 0.82f, z, 0.175f, 0.12f, false, 3f);
    }

    static void Fence(float x0, float z, float x1)
    {
        for (float x = x0; x <= x1; x += 1.2f) Cube(0xF8F0E3, x, 0.45f, z, 0.14f, 0.9f, 0.14f);
        Cube(0xF8F0E3, (x0 + x1) / 2, 0.7f, z, x1 - x0, 0.1f, 0.08f, true);
        Cube(0xF8F0E3, (x0 + x1) / 2, 0.35f, z, x1 - x0, 0.1f, 0.08f);
    }

    static void Flowers(float x, float z, float w, float d, System.Random r)
    {
        Cube(0x7A5236, x, 0.12f, z, w, 0.24f, d, true);
        Cube(0x5C3D28, x, 0.25f, z, w - 0.2f, 0.04f, d - 0.2f);
        int[] cols = { 0xFF6B8B, 0xFFD23F, 0xFFFFFF, 0xB980FF, 0xFF9F43 };
        int n = Mathf.RoundToInt(w * d * 2);
        for (int i = 0; i < n; i++)
            Cube(cols[r.Next(cols.Length)], x - w / 2 + 0.25f + (float)r.NextDouble() * (w - 0.5f), 0.42f, z - d / 2 + 0.25f + (float)r.NextDouble() * (d - 0.5f), 0.16f, 0.16f, 0.16f);
    }

    /// <summary>건물: 몸통 + 불 켜진 창문 (웹의 KayKit 건물 대신 블록)</summary>
    static void Building(float x, float z, float w, float h, float d, int wall, System.Random r)
    {
        Cube(wall, x, h / 2, z, w, h, d, true);
        Cube(0x2A2F37, x, h + 0.15f, z, w + 0.3f, 0.3f, d + 0.3f);
        for (float y = 1.6f; y < h - 0.8f; y += 2.2f)
            for (float wx = x - w / 2 + 1.2f; wx <= x + w / 2 - 1.0f; wx += 1.8f)
                if (r.NextDouble() < 0.6) Cube(r.NextDouble() < 0.6 ? 0xFFD7A0 : 0x9EC2FF, wx, y, z + d / 2 + 0.03f, 1.0f, 1.1f, 0.05f, false, 1.8f);
    }

    static void Kiosk(float x, float z, string name)
    {
        Cube(0xFFF4E0, x, 1.0f, z, 4.4f, 2.0f, 2.4f, true);
        Cube(0x8B5E3C, x, 1.05f, z + 1.25f, 4.2f, 0.12f, 0.5f);
        for (int i = 0; i < 7; i++) Cube(i % 2 == 0 ? 0xFF5D5D : 0xFFFFFF, x - 2.1f + i * 0.7f + 0.35f, 2.45f, z + 1.05f, 0.7f, 0.12f, 1.4f);
        Cube(0xFF5D5D, x, 2.9f, z, 4.6f, 0.5f, 2.5f);
        int[] c = { 0xFFD43B, 0x69DB7C, 0x74C0FC, 0xFF8787, 0xB197FC };
        for (int i = 0; i < 5; i++) Cube(c[i], x - 1.6f + i * 0.8f, 1.32f, z + 1.2f, 0.4f, 0.4f, 0.3f);
        Sign(name, x, 3.55f, z + 0.2f, 3.4f, 0.8f);
        Lamp(x, 2.3f, z + 1.8f, 0xFFE0A0, 7);
    }

    static void Path(float x0, float z0, float x1, float z1, float w = 3.2f)
    {
        float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
        float rot = Mathf.Atan2(x1 - x0, z1 - z0) * Mathf.Rad2Deg;
        var m = Cube(0x30353D, (x0 + x1) / 2, 0.02f, (z0 + z1) / 2, w, 0.04f, len);
        m.transform.localRotation = Quaternion.Euler(0, -rot, 0);
        float ux = (x1 - x0) / len, uz = (z1 - z0) / len;
        for (float t = 3; t < len - 3; t += 2.4f)
        {
            var d = Cube(0xFFC23A, x0 + ux * t, 0.045f, z0 + uz * t, 0.12f, 0.01f, 1.1f);
            d.transform.localRotation = Quaternion.Euler(0, -rot, 0);
        }
    }

    // ---------------- 동네 (유치원생 ~ 대학생) ----------------
    static Text Town()
    {
        var r = new System.Random(7);
        double[] wb = Extras.WorldBounds; // 웹 좌표 [x0, z0, x1, z1]
        float wx0 = (float)wb[0], wz0 = (float)wb[1], wx1 = (float)wb[2], wz1 = (float)wb[3];
        // 바닥 · 포장 · 길
        Cube(0x3F7A36, 0, -0.5f, 0, wx1 - wx0 + 30, 1, wz1 - wz0 + 30, true);
        Cube(0x5D636E, 0, 0.015f, 5.5f, 26, 0.03f, 33);
        Cube(0x7A4A44, 34.5f, 0.012f, -16, 43, 0.024f, 22);
        Cube(0x4B4560, 40, 0.013f, 17, 16, 0.026f, 12);
        Cube(0x474A52, 0, 0.012f, -20, 44, 0.024f, 14);
        foreach (float x in new[] { -12.4f, 12.4f }) for (float z = -9; z <= 20; z += 4.5f) Bollard(x, z);
        Path(0, -11, 0, -24, 4);
        Path(-13, 2, -30, 2);
        Path(-30, 2, -36, -3);
        Path(13, -4, 50, -4);
        Path(8, 18, 30, 20);
        Path(-8, 18, -34, 30);
        // 북쪽 배경 건물 (웹 -z = Unity 화면 위쪽)
        Cube(0x1E222A, 0, 0.02f, -52, 130, 0.04f, 7);
        for (int i = 0; i < 10; i++)
        {
            float x = -54 + i * 12;
            if (Mathf.Abs(x) < 10) continue;
            Building(x, -60, 10, 10 + (float)r.NextDouble() * 10, 8, new[] { 0x2B303A, 0x39414D, 0x4B4E5E }[i % 3], r);
        }
        // 학교 앞: 학교 건물 · 문 · 울타리 · 책상(지능) / 대학: 컴퓨터(성적)
        Building(0, -38, 20, 12, 10, 0x5A3A3A, r);
        var placeSign = Sign("햇살 유치원", 0, 3.7f, -25, 8.4f, 1.1f);
        foreach (float gx in new[] { -4.4f, 4.4f }) Cube(0x785A46, gx, 1.8f, -25, 0.4f, 3.6f, 0.4f, true);
        Fence(-22, -25, -5.2f);
        Fence(5.2f, -25, 22);
        foreach (float x in new[] { -16f, 16f }) Tree(x, -30, 1.1f);
        Cube(0x8B5E3C, 0, 0.72f, -19, 1.8f, 0.08f, 1.0f, true);
        Cube(0x8B5E3C, 0, 0.36f, -19, 1.6f, 0.72f, 0.1f);
        Cube(0x28282E, 0, 1.15f, -19.3f, 1.0f, 0.65f, 0.06f);
        Cube(0x5AAAFF, 0, 1.17f, -19.25f, 0.85f, 0.5f, 0.02f, false, 1.5f);
        Spot("intel", "공부", 0, -17.4f, 2.6f, "notUni");
        Spot("grades", "컴퓨터 (성적 관리)", 0, -16.4f, 2.6f, "uni");
        LampPost(-6, -12);
        LampPost(6, -12);

        // 중앙 광장: 분수 · 게시판 · 단계 친구
        Cyl(0x6B7280, 0, 0.35f, 4, 3.5f, 0.7f, true);
        Cyl(0x1F5EFF, 0, 0.68f, 4, 3.0f, 0.1f, false, 1.2f);
        Cyl(0x8A909C, 0, 1.2f, 4, 0.6f, 1.8f);
        Ball(0x8FB4FF, 0, 2.4f, 4, 0.7f, 2.5f);
        Lamp(0, 2.2f, 4, 0x3D7BFF, 9, 8);
        Cube(0x8B5E3C, -7, 1.2f, -6, 0.25f, 2.4f, 0.25f, true);
        Cube(0x8B5E3C, -4.4f, 1.2f, -6, 0.25f, 2.4f, 0.25f, true);
        Cube(0xA47148, -5.7f, 1.8f, -6, 3.2f, 1.6f, 0.2f);
        Cube(0xFFF3C4, -6.3f, 1.85f, -5.88f, 0.9f, 1.1f, 0.04f);
        Cube(0xC5F6FA, -5.1f, 1.75f, -5.88f, 0.9f, 0.9f, 0.04f);
        Spot("board", "퀘스트 게시판", -5.7f, -4.6f, 2.2f);
        foreach (var (x, z) in new[] { (-9f, 10f), (9f, 10f) }) { Cube(0x8B5E3C, x, 0.45f, z, 1.8f, 0.1f, 0.6f, true); Cube(0x2A2F37, x, 0.22f, z, 1.6f, 0.44f, 0.1f); }
        Flowers(-8, -2, 3, 1.4f, r);
        Flowers(8, -2, 3, 1.4f, r);
        Flowers(-6, 16, 3, 1.4f, r);
        Flowers(6, 16, 3, 1.4f, r);
        LampPost(-11, 4);
        LampPost(11, 4, false);
        Block(7.6f, 10.4f, 0.8f, 0.8f);
        Spot("friend", "친구", 7.6f, 10.4f, 2.6f, "all", "stage");

        // 햇살 공원 (서쪽): 농구 코트(체력) · 놀이터 · 연못
        Cube(0x24459A, -36, 0.03f, -8, 15, 0.04f, 10.5f);
        foreach (int sx in new[] { -1, 1 }) Cube(0xE8662A, -36 + sx * 5.2f, 0.045f, -8, 3.4f, 0.02f, 3.6f);
        foreach (var (x, z, w, d) in new[] { (-36f, -13.1f, 15f, 0.12f), (-36f, -2.9f, 15f, 0.12f), (-43.4f, -8f, 0.12f, 10.3f), (-28.6f, -8f, 0.12f, 10.3f), (-36f, -8f, 0.12f, 10.3f) })
            Cube(0xF1EFE8, x, 0.06f, z, w, 0.02f, d);
        foreach (int sx in new[] { -1, 1 })
        {
            float hx = -36 + sx * 7.1f;
            Cyl(0x2A2F37, hx + sx * 0.5f, 1.6f, -8, 0.13f, 3.2f, true);
            Cube(0xF1EFE8, hx, 3.1f, -8, 0.1f, 1.1f, 1.8f);
            Cube(0xE8662A, hx - sx * 0.02f, 3.0f, -8, 0.12f, 0.5f, 0.7f);
            Cyl(0xFF6B1A, hx - sx * 0.35f, 2.75f, -8, 0.28f, 0.04f, false, 1.5f);
        }
        for (float x = -43.5f; x <= -28.5f; x += 3) Cube(0x2A2F37, x, 1.2f, -13.8f, 0.12f, 2.4f, 0.12f);
        Cube(0x8A93A0, -36, 1.2f, -13.8f, 15, 2.3f, 0.03f);
        Ball(0xE8662A, -37.5f, 0.32f, -7, 0.32f);
        Spot("strength", "운동", -36, -8, 5, "notUni");
        Cube(0xFF6B6B, -24, 1.0f, -22, 1.6f, 2.0f, 1.6f, true);
        Cube(0xFFD43B, -24, 0.95f, -19.6f, 1.2f, 0.12f, 3.4f).transform.localRotation = Quaternion.Euler(-30, 0, 0);
        foreach (float x in new[] { -30f, -27f }) Cube(0x4DABF7, x, 1.4f, -22, 0.15f, 2.8f, 0.15f, true);
        Cube(0x4DABF7, -28.5f, 2.8f, -22, 3.4f, 0.15f, 0.15f);
        Cube(0x8B5E3C, -28.5f, 0.7f, -22, 0.9f, 0.08f, 0.5f);
        var pond = Cyl(0x4FB3F0, -44, 0.04f, 14, 5, 0.06f, false, 0.3f);
        pond.transform.localScale = new Vector3(14, 0.03f, 10);
        Block(-44, 14, 13, 9);
        for (int i = 0; i < 3; i++) Cyl(0x69DB7C, -46 + i * 2.5f, 0.09f, 12 + (i % 2), 0.5f, 0.05f);
        foreach (var (x, z, s) in new[] { (-50f, -26f, 1.2f), (-20f, -28f, 1.0f), (-52f, 0f, 1.1f), (-22f, 8f, 0.9f), (-50f, 26f, 1f), (-16f, -10f, 0.8f), (-48f, -14f, 1.0f) }) Tree(x, z, s);
        LampPost(-24, -2);

        // 상점가 (동쪽): 빵집 · 카페 · 매점 · 알바
        Building(30, -27, 9, 8, 7, 0x8A5A44, r);
        Sign("김 사장님 빵집", 30, 3.4f, -22.6f, 4.6f, 0.9f);
        Building(45, -27, 8, 9, 7, 0x3A6A5A, r);
        Sign("미나 카페", 45, 3.4f, -22.6f, 4.0f, 0.9f);
        Building(54, -27, 7, 11, 7, 0x4B4E5E, r);
        Kiosk(19, -17, "햇님 매점");
        Spot("shop", "매점", 19, -14.4f, 2.4f);
        foreach (var (x, col) in new[] { (41f, 0x2FC79A), (49f, 0xFF6B9A) })
        {
            Cyl(0xFFFFFF, x, 0.37f, -16, 0.5f, 0.06f, true);
            Cyl(0xFFFFFF, x, 1.2f, -16, 0.05f, 2.4f);
            Cyl(col, x, 2.5f, -16, 1.4f, 0.3f);
        }
        Cube(0x8B5E3C, 45, 0.55f, -20.8f, 5, 1.1f, 1.0f, true);
        Cyl(0xFFFFFF, 44, 1.25f, -20.8f, 0.14f, 0.3f);
        Spot("job", "카페 알바", 45, -18.6f, 2.4f, "work");
        LampPost(38, -8);
        LampPost(24, -8, false);
        foreach (var (x, z) in new[] { (52f, 4f), (22f, 6f), (36f, 6f) }) Tree(x, z);

        // 문화 거리 (남동쪽): 예술 코너(감성) · 열린 도서관(기억력)
        Cube(0x8B5E3C, 22, 0.6f, 16, 1.4f, 0.08f, 1.0f, true);
        Cube(0xF8F0E3, 20.4f, 1.0f, 15.2f, 1.4f, 1.8f, 0.08f);
        Cube(0xFF8FB0, 20.4f, 1.1f, 15.25f, 1.1f, 1.3f, 0.02f);
        Cube(0xF8F0E3, 23.6f, 1.0f, 15.2f, 1.4f, 1.8f, 0.08f);
        Cube(0x74C0FC, 23.6f, 1.1f, 15.25f, 1.1f, 1.3f, 0.02f);
        Cube(0x28242C, 22, 0.7f, 18.6f, 2.6f, 1.0f, 1.0f, true);
        for (int i = 0; i < 10; i++) Cube(0xFFFFFF, 20.95f + i * 0.235f, 1.21f, 18.95f, 0.2f, 0.04f, 0.3f);
        Spot("sense", "예술", 22, 17, 3.2f, "notUni");
        foreach (var (x, z) in new[] { (34f, 13f), (46f, 13f), (34f, 21f), (46f, 21f) }) Cyl(0xF8F0E3, x, 1.8f, z, 0.3f, 3.6f, true);
        Cube(0x8F5AA8, 40, 3.75f, 17, 13.4f, 0.4f, 9.4f);
        Cube(0xB197FC, 40, 4.6f, 17, 9f, 1.4f, 6f);
        foreach (float x in new[] { 37f, 43f }) { Cube(0x6B4A32, x, 1.1f, 13.4f, 2.4f, 2.2f, 0.6f, true); for (int k = 0; k < 3; k++) Cube(new[] { 0xFF6B6B, 0x4DABF7, 0xFFD43B }[k], x, 0.5f + k * 0.7f, 13.05f, 2.1f, 0.45f, 0.1f); }
        Cube(0x8B5E3C, 40, 0.7f, 17.5f, 3.4f, 0.08f, 1.2f, true);
        Sign("동네 도서관", 40, 4.9f, 12.2f, 4.6f, 0.8f);
        Spot("intel", "도서관 공부", 40, 20.6f, 2.6f, "notUni", null, "memory");
        Lamp(40, 3, 17, 0xFFF0C0, 10);
        Flowers(28, 30, 4, 1.6f, r);
        Flowers(48, 30, 4, 1.6f, r);
        foreach (var (x, z) in new[] { (24f, 40f), (52f, 40f), (36f, 42f) }) Tree(x, z, 0.9f);

        // 우리 동네 (남서쪽): 집 · 기숙사(휴식)
        Building(-34, 24, 7, 7, 6, 0x4B4E5E, r);
        Cube(0xB47850, -34, 0.03f, 28.2f, 2.4f, 0.04f, 1.2f);
        Sign("우리 집", -34, 3.9f, 27.75f, 3.2f, 0.9f);
        Spot("rest", "휴식", -34, 29.8f, 2.6f);
        Fence(-46, 34, -24);
        Flowers(-40, 31, 3, 1.2f, r);
        Flowers(-28, 31, 3, 1.2f, r);
        Building(-48, 24, 7, 6, 6, 0x5A4A6A, r);
        Building(-20, 24, 7, 6, 6, 0x6A5A4A, r);
        foreach (var (x, z) in new[] { (-52f, 40f), (-18f, 40f), (-36f, 42f) }) Tree(x, z);
        LampPost(-26, 30.5f);

        // 동네 사람들 (residents.json 의 자리 — 이미 Unity 좌표)
        var data = GameData.FromFolder(System.IO.Path.Combine(Application.dataPath, "Resources", "Data"));
        foreach (var res in data.Residents)
        {
            float x = (float)res.X, uz = (float)res.Z;
            if (res.Id == "cafe") (x, uz) = (48.5f, 19f);
            if (res.Id == "baker") (x, uz) = (30f, 20.5f);
            Block(x, -uz, 0.8f, 0.8f);
            Spot("friend", res.Name, x, -uz, 2.4f, "all", res.Id, null, res.Face);
        }

        // 가장자리 (보이지 않는 벽 + 덤불)
        foreach (var (x, z, w, d) in new[] { (0f, wz0 - 0.5f, wx1 - wx0 + 2, 1f), (0f, wz1 + 0.5f, wx1 - wx0 + 2, 1f), (wx0 - 0.5f, 0f, 1f, wz1 - wz0 + 2), (wx1 + 0.5f, 0f, 1f, wz1 - wz0 + 2) })
            Block(x, z, w, d, 4);
        for (float x = wx0 + 2; x <= wx1 - 2; x += 5) Ball(0x2F6A2A, x, 0.7f, wz1 + 0.5f, 1.2f);
        for (float z = wz0 + 8; z <= wz1; z += 5) foreach (float x in new[] { wx0 - 0.5f, wx1 + 0.5f }) Ball(0x2F6A2A, x, 0.7f, z, 1.2f);
        return placeSign;
    }

    // ---------------- 아기: 우리 집 (방) ----------------
    static void Home()
    {
        var r = new System.Random(1);
        Cube(0x3A3642, 0, -0.5f, 0, 14, 1, 12, true);
        for (int i = 0; i < 7; i++) for (int k = 0; k < 6; k++) if ((i + k) % 2 == 0) Cube(0x34303C, -6 + i * 2, 0.005f, -5 + k * 2, 2, 0.01f, 2);
        int wall = 0x4B4E5E;
        Cube(wall, 0, 1.4f, -6.1f, 14.4f, 2.8f, 0.25f, true);
        Cube(wall, -7.1f, 0.6f, 0, 0.25f, 1.2f, 12.4f, true);
        Cube(wall, 7.1f, 0.6f, 0, 0.25f, 1.2f, 12.4f, true);
        Block(0, 6.2f, 14.4f, 0.3f, 2); // 앞쪽(카메라 쪽)은 보이지 않는 벽
        Cube(0x2A2F37, 0, 0.12f, -5.95f, 14, 0.25f, 0.1f);
        Cube(0xFF6B1A, 0, 2.65f, -5.96f, 14, 0.08f, 0.05f, false, 2f);
        foreach (float x in new[] { -3.5f, 3.5f })
        {
            Cube(0x9FD4FF, x, 1.7f, -5.97f, 2.0f, 1.2f, 0.05f, false, 0.9f);
            Cube(0xFFFFFF, x, 1.7f, -5.94f, 0.08f, 1.2f, 0.04f);
            Cube(0xFFFFFF, x, 1.7f, -5.94f, 2.0f, 0.08f, 0.04f);
        }
        var rug = Cyl(0xD98C6A, 0, 0.01f, -0.5f, 2.6f, 0.02f);
        rug.transform.localScale = new Vector3(6.4f, 0.01f, 4.6f);
        // 지능: 책장 + 그림책
        Cube(0x6B4A32, -4.6f, 1.0f, -5.6f, 2.4f, 2.0f, 0.6f, true);
        for (int k = 0; k < 3; k++) Cube(new[] { 0xFF6B6B, 0x4DABF7, 0xFFD43B }[k], -4.6f, 0.45f + k * 0.62f, -5.28f, 2.1f, 0.42f, 0.06f);
        Cube(0x4DABF7, -4.6f, 0.06f, -4.6f, 0.6f, 0.1f, 0.45f);
        Spot("intel", "그림책", -4.6f, -4.4f, 2.0f, "all", null, null, null, "home");
        // 체력: 낮은 상과 우유병
        Cube(0x8B5E3C, -4.8f, 0.3f, 2.4f, 1.4f, 0.08f, 0.9f, true);
        Cube(0x8B5E3C, -4.8f, 0.14f, 2.4f, 1.2f, 0.28f, 0.7f);
        Cyl(0xFFFFFF, -4.8f, 0.5f, 2.4f, 0.12f, 0.36f);
        Ball(0xFFB4BE, -4.8f, 0.72f, 2.4f, 0.08f);
        Spot("strength", "우유", -4.8f, 2.4f, 2.2f, "all", null, null, null, "home");
        // 감성: 장난감 실로폰 + 액자
        int[] bars = { 0xFF5A5A, 0xFFA23A, 0xFFE14D, 0x7DDC4C, 0x4CB4FF, 0xA86CFF };
        for (int i = 0; i < bars.Length; i++) Cube(bars[i], -0.75f + i * 0.3f, 0.12f, -4.1f, 0.24f, 0.12f, 0.7f - i * 0.07f);
        Block(0, -4.1f, 2.0f, 0.9f, 0.4f);
        Cube(0xF8F0E3, 0, 1.8f, -5.95f, 1.6f, 1.1f, 0.06f);
        Cube(0xB980FF, 0, 1.8f, -5.9f, 1.3f, 0.8f, 0.02f);
        Spot("sense", "실로폰", 0, -3.8f, 2.0f, "all", null, null, null, "home");
        // 휴식: 아기 침대
        Cube(0xF8F0E3, 5.0f, 0.45f, -3.9f, 1.4f, 0.5f, 2.2f, true);
        Cube(0x9FD4FF, 5.0f, 0.75f, -3.9f, 1.2f, 0.12f, 2.0f);
        for (float x = 4.4f; x <= 5.6f; x += 0.3f) Cube(0xF8F0E3, x, 0.95f, -2.85f, 0.06f, 0.5f, 0.06f);
        Spot("rest", "낮잠", 5.0f, -2.2f, 2.0f, "all", null, null, null, "home");
        // 장식
        Cube(0x7A5C9A, 4.8f, 0.45f, 4.6f, 2.6f, 0.9f, 1.0f, true);
        Cyl(0x2A2F37, -6.3f, 0.9f, 5.0f, 0.06f, 1.8f, true);
        Ball(0xFFD08A, -6.3f, 1.9f, 5.0f, 0.3f, 2.5f);
        Cube(0x6B4A32, 2.6f, 0.4f, -5.6f, 1.2f, 0.8f, 0.6f, true);
        Cube(0x8B5E3C, -5.8f, 0.4f, -1.0f, 0.9f, 0.8f, 0.9f, true);
        for (int i = 0; i < 6; i++) Cube(new[] { 0xFF6B6B, 0x4DABF7, 0xFFD43B }[i % 3], 1.6f + (i % 3) * 0.32f, 0.15f + (i / 3) * 0.3f, 2.6f, 0.3f, 0.3f, 0.3f);
        Ball(0xFF8787, -2.2f, 0.3f, 3.2f, 0.3f);
        Lamp(-6.3f, 2.2f, 5.0f, 0xFFD08A, 10, 4);
        Lamp(0, 2.6f, 0, 0xFFE2B0, 14, 5);
        // 사회성: 엄마
        Block(3.2f, 2.0f, 0.8f, 0.8f);
        Spot("friend", "엄마", 3.2f, 2.0f, 1.9f, "all", "stage", null, null, "home");
    }

    // ---------------- 플레이어 · 카메라 · 빛 ----------------
    static PlayerController Player(Vector3 at)
    {
        var rootGo = new GameObject("Player");
        rootGo.tag = "Player";   // 카메라 충돌 검사에서 주인공은 뺀다
        rootGo.transform.position = at;
        var cc = rootGo.AddComponent<CharacterController>();
        cc.height = 1.6f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.8f, 0);
        var body = new GameObject("Body").transform;
        body.SetParent(rootGo.transform, false);
        var jersey = M("Jersey", Palette.Sodium, 0.3f);
        var navy = M("Navy", Palette.Hex(0x1B2340), 0.3f);
        var skin = M("Skin", Palette.Hex(0xE0A27A), 0.2f);
        var hair = M("Hair", Palette.Hex(0x1A1414), 0.2f);
        var shoe = M("Shoe", Palette.Chalk, 0.4f);
        const float Hip = 0.72f, Torso = 0.51f, Neck = Hip + Torso, ArmLen = 0.53f;
        GameObject B(string name, Vector3 p, Vector3 s, Material m, Transform parent)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p;
            g.transform.localScale = s;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }
        B("Torso", new Vector3(0, Hip + Torso / 2, 0), new Vector3(0.47f, Torso, 0.25f), jersey, body);
        B("Head", new Vector3(0, Neck + 0.2f, 0), new Vector3(0.42f, 0.4f, 0.4f), skin, body);
        B("Hair", new Vector3(0, Neck + 0.41f, -0.03f), new Vector3(0.46f, 0.12f, 0.44f), hair, body);
        B("Eye L", new Vector3(-0.09f, Neck + 0.2f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), hair, body);
        B("Eye R", new Vector3(0.09f, Neck + 0.2f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), hair, body);
        Transform Limb(string name, Vector3 pivot, Vector3 size, Material m, Material end)
        {
            var p = new GameObject(name).transform;
            p.SetParent(body, false);
            p.localPosition = pivot;
            B(name + " Mesh", new Vector3(0, -size.y / 2, 0), size, m, p);
            if (end) B(name + " End", new Vector3(0, -size.y + 0.05f, 0.03f), new Vector3(size.x + 0.03f, 0.1f, size.z + 0.08f), end, p);
            return p;
        }
        var pc = rootGo.AddComponent<PlayerController>();
        pc.body = body;
        pc.hip = Hip;
        pc.neck = Neck;
        pc.armLength = ArmLen;
        pc.legL = Limb("Leg L", new Vector3(-0.11f, Hip, 0), new Vector3(0.18f, Hip, 0.22f), navy, shoe);
        pc.legR = Limb("Leg R", new Vector3(0.11f, Hip, 0), new Vector3(0.18f, Hip, 0.22f), navy, shoe);
        pc.armL = Limb("Arm L", new Vector3(-0.3f, Neck - 0.065f, 0), new Vector3(0.13f, ArmLen, 0.14f), skin, null);
        pc.armR = Limb("Arm R", new Vector3(0.3f, Neck - 0.065f, 0), new Vector3(0.13f, ArmLen, 0.14f), skin, null);
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.SetParent(rootGo.transform, false);
        ring.transform.localPosition = new Vector3(0, 0.03f, 0);
        ring.transform.localScale = new Vector3(0.85f, 0.005f, 0.85f);
        ring.GetComponent<Renderer>().sharedMaterial = M("PlayerRing", Palette.Sodium, 0.5f, 1.2f);
        ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return pc;
    }

    static Camera Camera(PlayerController player)
    {
        var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        go.tag = "MainCamera";
        var cam = go.GetComponent<Camera>();
        cam.fieldOfView = 45;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 160;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Palette.Hex(0x221A3A);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        // 어깨 뒤 3인칭: Brain 이 Cinemachine 카메라를 따라간다. 축(Pivot)은 LifeCamera 가 실행 중에 만든다
        var brain = go.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0);
        var vgo = new GameObject("Shoulder Camera (Cinemachine)");
        var cm = vgo.AddComponent<CinemachineCamera>();
        var lens = LensSettings.Default; lens.FieldOfView = 52; lens.NearClipPlane = 0.15f; lens.FarClipPlane = 160; cm.Lens = lens;
        var tpf = vgo.AddComponent<CinemachineThirdPersonFollow>();
        tpf.Damping = new Vector3(0.1f, 0.25f, 0.3f);
        tpf.CameraSide = 1f;
        tpf.AvoidObstacles.Enabled = true;
        tpf.AvoidObstacles.CollisionFilter = ~0;
        tpf.AvoidObstacles.IgnoreTag = "Player";
        tpf.AvoidObstacles.CameraRadius = 0.25f;
        tpf.AvoidObstacles.DampingIntoCollision = 0.05f;
        tpf.AvoidObstacles.DampingFromCollision = 0.6f;
        var lc = go.AddComponent<LifeCamera>();
        lc.player = player.transform;
        lc.cm = cm;
        lc.body = tpf;
        go.transform.position = player.transform.position + new Vector3(0, 2.2f, -4.2f);
        go.transform.LookAt(player.transform.position + Vector3.up * 1.5f);
        return cam;
    }

    static Light Sun()
    {
        var go = new GameObject("Sun (Key Light)");
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.shadows = LightShadows.Soft;
        l.color = Palette.Hex(0xFFF2DC);
        l.intensity = 1.2f;
        go.transform.rotation = Quaternion.Euler(45, 30, 0);
        RenderSettings.sun = l;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        return l;
    }

    static void Volume()
    {
        // 시즌 모드와 같은 나이트 리그 후처리 (BuildTown 이 만든 프로필을 같이 쓴다)
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/NightLeagueVolume.asset");
        var go = new GameObject("Global Volume");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
    }
}
