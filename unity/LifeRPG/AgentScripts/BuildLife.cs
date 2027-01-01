// 본편 Life 씬을 만든다: unity command script run --file AgentScripts/BuildLife.cs --entry BuildLife.All
// 웹판 scenes.ts(아기 방) · town.ts(동네)의 배치를 그대로 옮기되, 웹은 -z 가 앞이라 z 를 뒤집는다 (P(x, z) = (x, 0, -z)).
// 사람 · 고양이 · 줍기 아이템은 단계마다 바뀌어서 실행 중에 LifeGame 이 놓는다. 이 스크립트는 정적인 장소와 자리(LifeSpot)만 만든다.
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    /// <summary>바닥 텍스처 없이 (2단계 배치만 비교할 때)</summary>
    public static string Layout() { floorTex = false; try { return All(); } finally { floorTex = true; } }
    static bool floorTex = true;

    public static string All()
    {
        mats.Clear();
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Life");
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/BlackHanSans.ttf");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var town = new GameObject("Town").transform;
        root = town;
        GfxLevels();
        var placeSign = Town();
        var home = new GameObject("Home").transform;
        home.position = HomeOrigin;
        root = home;
        Home();

        var player = Player(new Vector3(0, 0.1f, -10));
        var cam = Camera(player);
        var sun = Sun();
        var vols = Volume();
        var go = new GameObject("Life");
        go.AddComponent<Sfx>();
        var dc = go.AddComponent<DayCycle>();
        var lq = go.AddComponent<LifeQuality>();
        lq.cam = cam;
        lq.volume = vols.main;
        dc.nightGrade = vols.night;
        go.AddComponent<LifeReflections>().probes = probes.ToArray();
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

    static readonly Dictionary<string, int> PadColor = new() { ["intel"] = 0x3D7BFF, ["strength"] = 0xFF3B3B, ["sense"] = 0xB45CFF, ["social"] = 0x1FD18B, ["friend"] = 0x1FD18B, ["rest"] = 0xFFD23F, ["door"] = 0xFFD23F };
    static readonly Dictionary<string, string> Icon = new() { ["intel"] = "📘", ["strength"] = "💪", ["sense"] = "🎨", ["social"] = "💬", ["friend"] = "💬", ["rest"] = "😴", ["door"] = "🏠", ["grades"] = "💻", ["shop"] = "🛍️", ["job"] = "☕", ["board"] = "📜", ["library"] = "📚" };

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

    static void LampPost(float x, float z, bool light = true, bool sodium = false)
    {
        Cyl(0x2A2F37, x, 1.9f, z, 0.09f, 3.8f, true);
        Cube(0x2A2F37, x - 0.35f, 3.8f, z, 0.8f, 0.08f, 0.08f);
        Cube(sodium ? 0xFF8A30 : 0xFFB066, x - 0.62f, 3.74f, z, 0.5f, 0.12f, 0.3f, false, sodium ? 6f : 4f);   // 나트륨: 주황이 하얗게 날아가지 않게
        if (light && sodium) TierLight("Sodium Lamp", LightType.Spot, x - 0.62f, 3.6f, z, 0xFF8C3A, 16, 20f, 0, Quaternion.Euler(90, 0, 0), 128, 40);
        else if (light) Lamp(x - 0.7f, 3.6f, z + 0.2f, 0xFF9A45, 14);
    }

    /// <summary>화질 단계가 붙은 조명 (minTier 0 = 낮음부터 켜짐). DayCycle 이 낮에는 끈다</summary>
    static Light TierLight(string name, LightType type, float x, float y, float z, int color, float range, float intensity, int minTier,
        Quaternion? rot = null, float outer = 0, float inner = 0, bool shadowsOnHigh = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, y);
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = Palette.Hex(color);
        l.intensity = intensity;
        l.range = range;
        if (type == LightType.Spot) { l.spotAngle = outer; l.innerSpotAngle = inner; }
        l.shadows = LightShadows.None;
        var t = go.AddComponent<LifeTierObject>();
        t.minTier = minTier;
        t.shadowsOnHigh = shadowsOnHigh;
        return l;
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
        poleTops.Clear();
        probes.Clear();
        MakeTextures();
        winR = new System.Random(11);
        double[] wb = Extras.WorldBounds; // 웹 좌표 [x0, z0, x1, z1]
        float wx0 = (float)wb[0], wz0 = (float)wb[1], wx1 = (float)wb[2], wz1 = (float)wb[3];
        // 바닥 · 포장 · 길
        Cube(0x3F7A36, 0, -0.5f, 0, wx1 - wx0 + 30, 1, wz1 - wz0 + 30, true);
        Cube(0x5D636E, 0, 0.015f, 5.5f, 26, 0.03f, 33);
        Cube(0x4B4560, 40, 0.013f, 17, 16, 0.026f, 12);
        Cube(0x474A52, 0, 0.012f, -20, 44, 0.024f, 14);
        foreach (float x in new[] { -12.4f, 12.4f }) for (float z = -9; z <= 20; z += 4.5f) Bollard(x, z);
        Path(0, -11, 0, -24, 4);
        Path(-13, 2, -30, 2);
        Path(-30, 2, -36, -3);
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
        Court(-36, -8);   // 바닥 · 철망 · 벤치 · 조명탑 · 전봇대 · 골대 둘 (림 · 그물은 LifeHoop)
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
        ShopStreet();     // 보도 · 차도 · 골목 · 전봇대
        Shop(30, -27, 9, 8, 7, 0x8A5A44, 0xFF5D5D, 0xFFF1DC, r, true, 0xFF4FA3, 1);
        Sign("김 사장님 빵집", 30, 3.4f, -22.6f, 4.6f, 0.9f);
        Shop(45, -27, 8, 9, 7, 0x3A6A5A, 0x1FD18B, 0xF2F2EA, r, false, 0x29E3FF, -1);
        Sign("미나 카페", 45, 3.4f, -22.6f, 4.0f, 0.9f);
        Shop(54, -27, 7, 11, 7, 0x4B4E5E, 0x3D7BFF, 0xE8E6E0, r, true, 0xB45CFF);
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
        LampPost(38, -12.6f, true, true);
        LampPost(24, -12.6f, true, true);
        LampPost(52, -12.6f, true, true);
        WetProbe("Wet Street Reflections", 34.5f, -13f, 47, 23);
        WetProbe("Wet Court Reflections", -36, -8, 22, 18);
        RainAfter("Alley Steam", 37.7f, 0.05f, -29.5f, 1, true);
        Wires();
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
        Spot("door", "우리 집", -34, 28.4f, 1.8f);   // 안은 LifeHouse 가 실행할 때 만든다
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
        // 피규어 몸: 고등학생 남자는 BuildHero 의 HeroHigh, 나머지 시기 · 여자는 BuildFigures 의 hero-* 프리팹.
        // 모두 꺼 둔 채 넣고, 켜고 끄는 건 LifeGame 이 시기와 처음 고른 모습(Look)에 맞춰 한다
        var heroes = new List<HeroRig>();
        void AddHero(string path, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) { Debug.LogWarning(path + " 이 없다: 먼저 BuildHero.All · BuildFigures.All 을 실행"); return; }
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rootGo.transform);
            hero.name = name;
            hero.SetActive(false);
            heroes.Add(hero.GetComponent<HeroRig>());
        }
        AddHero("Assets/Prefabs/Life/HeroHigh.prefab", "hero-high-boy");
        foreach (var st in new[] { "baby", "kinder", "elementary", "middle", "high", "university" })
            foreach (var g in new[] { "boy", "girl" })
                if (!(st == "high" && g == "boy")) AddHero($"Assets/Resources/Life/Figures/hero-{st}-{g}.prefab", $"hero-{st}-{g}");
        pc.heroes = heroes.ToArray();
        pc.hero = heroes.FirstOrDefault();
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
        lc.settings = CameraSettingsAsset();
        go.transform.position = player.transform.position + new Vector3(0, 2.2f, -4.2f);
        go.transform.LookAt(player.transform.position + Vector3.up * 1.5f);
        return cam;
    }

    /// <summary>카메라 조절값 파일: 없을 때만 만든다 (사람이 고친 값을 덮어쓰지 않게)</summary>
    static LifeCameraSettings CameraSettingsAsset()
    {
        const string path = "Assets/Resources/Life/CameraSettings.asset";
        var a = AssetDatabase.LoadAssetAtPath<LifeCameraSettings>(path);
        if (a) return a;
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Life")) AssetDatabase.CreateFolder("Assets/Resources", "Life");
        a = ScriptableObject.CreateInstance<LifeCameraSettings>();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    /// <summary>본편 화질 낮음 · 중간 · 높음: PC_RPAsset 을 복사한 URP 에셋과 품질 단계 "Life Low/Mid/High". 시즌 모드가 쓰는 PC 단계는 건드리지 않는다</summary>
    static void GfxLevels()
    {
        const string dir = "Assets/Settings/Life";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Settings", "Life");
        // 렌더 배율, 업스케일, 그림자 거리, 단계 수, 해상도, 부드러운 그림자 품질(0 끔), 보조 조명 그림자, 실시간 반사
        var tiers = new[]
        {
            ("Low",  0.67f, UpscalingFilterSelection.FSR, 22f, 1, 1024, 0, false, false),
            ("Mid",  0.85f, UpscalingFilterSelection.FSR, 40f, 2, 2048, 1, false, true),
            ("High", 1.00f, UpscalingFilterSelection.Auto, 60f, 4, 4096, 3, true, true),
        };
        var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
        var so = new SerializedObject(qs);
        var levels = so.FindProperty("m_QualitySettings");
        foreach (var (name, scale, filter, dist, cascades, res, soft, addShadows, probes) in tiers)
        {
            string path = $"{dir}/LifeGfx_{name}.asset";
            if (!File.Exists(path)) AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", path);
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            a.renderScale = scale;
            a.upscalingFilter = filter;
            a.shadowDistance = dist;
            a.shadowCascadeCount = cascades;
            a.msaaSampleCount = 1;
            a.supportsHDR = true;
            var ao = new SerializedObject(a);
            ao.FindProperty("m_MainLightShadowmapResolution").intValue = res;
            ao.FindProperty("m_SoftShadowsSupported").boolValue = soft > 0;
            ao.FindProperty("m_SoftShadowQuality").intValue = Mathf.Max(1, soft);
            ao.FindProperty("m_AdditionalLightShadowsSupported").boolValue = addShadows;
            ao.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = addShadows ? 2048 : 512;
            ao.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
            // 품질 단계: 없으면 PC 단계를 복사해 끝에 붙인다 (기존 단계 번호는 그대로)
            string level = "Life " + name;
            SerializedProperty el = null;
            for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == level) el = levels.GetArrayElementAtIndex(i);
            if (el == null)
            {
                int pc = 0;
                for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "PC") pc = i;
                levels.InsertArrayElementAtIndex(pc);   // PC 복사본이 바로 뒤에 생긴다
                levels.MoveArrayElement(pc + 1, levels.arraySize - 1);
                el = levels.GetArrayElementAtIndex(levels.arraySize - 1);
                el.FindPropertyRelative("name").stringValue = level;
            }
            el.FindPropertyRelative("customRenderPipeline").objectReferenceValue = a;
            el.FindPropertyRelative("realtimeReflectionProbes").boolValue = probes;
            el.FindPropertyRelative("vSyncCount").intValue = 0;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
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

    /// <summary>본편 전용 후처리 (시즌 모드가 쓰는 NightLeagueVolume.asset 은 그대로).
    /// 바탕: ACES · 블룸 · 비네트 · 색 조정. 밤 보정(화이트 밸런스 · 스플릿 토닝 · 대비)은 따로 두고 DayCycle 이 저녁에만 켠다</summary>
    static (Volume main, Volume night) Volume()
    {
        const string dir = "Assets/Settings/Life";
        VolumeProfile Profile(string name)
        {
            string path = $"{dir}/{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p) { foreach (var c in p.components.ToArray()) { p.components.Remove(c); Object.DestroyImmediate(c, true); } }
            else { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            return p;
        }
        T Add<T>(VolumeProfile p) where T : VolumeComponent { var c = p.Add<T>(false); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }

        var main = Profile("LifeVolume");
        var tm = Add<Tonemapping>(main); tm.mode.Override(TonemappingMode.ACES);
        var bl = Add<Bloom>(main);
        bl.threshold.Override(1.0f); bl.intensity.Override(1.0f); bl.scatter.Override(0.7f);
        bl.highQualityFiltering.Override(true); bl.maxIterations.Override(6);   // 화질에 따라 LifeQuality 가 낮춘다
        var vg = Add<Vignette>(main); vg.intensity.Override(0.28f); vg.smoothness.Override(0.35f);
        var ca = Add<ColorAdjustments>(main); ca.postExposure.Override(0.25f); ca.contrast.Override(12f); ca.saturation.Override(10f);
        EditorUtility.SetDirty(main);

        var night = Profile("LifeNightGrade");
        var wb = Add<WhiteBalance>(night); wb.temperature.Override(14f); wb.tint.Override(3f);                         // 나트륨 쪽으로 살짝 따뜻하게
        var st = Add<SplitToning>(night);
        st.shadows.Override(Palette.Hex(0x5C6488)); st.highlights.Override(Palette.Hex(0xFFAE5C)); st.balance.Override(30f);   // 그늘은 남보라, 불빛은 주황
        var na = Add<ColorAdjustments>(night); na.postExposure.Override(0.4f); na.contrast.Override(16f); na.saturation.Override(12f);
        var nv = Add<Vignette>(night); nv.intensity.Override(0.32f); nv.smoothness.Override(0.4f); nv.color.Override(Palette.Hex(0x0A0614));
        EditorUtility.SetDirty(night);
        AssetDatabase.SaveAssets();

        var go = new GameObject("Global Volume");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = main;
        var ngo = new GameObject("Night Grade Volume");
        var nvol = ngo.AddComponent<Volume>();
        nvol.isGlobal = true;
        nvol.priority = 1;
        nvol.weight = 1;
        nvol.sharedProfile = night;
        return (v, nvol);
    }

    // ================= 농구장 · 상점가 · 골목 (그래픽 1차 구역) =================
    // 좌표는 이 파일의 다른 곳처럼 웹 좌표 (x, z). 자리(LifeSpot) · 주민 · 막는 벽(Block) 은 그대로 두고 꾸밈만 더한다.
    const string TexDir = "Assets/Textures/Life";

    /// <summary>셰이더의 smoothstep (Mathf.SmoothStep 은 뜻이 달라서 따로 둔다)</summary>
    static float SS(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
    static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; } }
    static float Noise(float x, float y, int s)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(ix, iy, s), b = Hash(ix + 1, iy, s), c = Hash(ix, iy + 1, s), d = Hash(ix + 1, iy + 1, s);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    /// <summary>타일되는 fbm (period 칸마다 반복)</summary>
    static float Fbm(float u, float v, int period, int s, int oct = 4)
    {
        float sum = 0, amp = 0.5f, f = 1;
        for (int o = 0; o < oct; o++)
        {
            int p = period * (int)f;
            float x = u * p, y = v * p;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float H(int a, int b) => Hash(((a % p) + p) % p, ((b % p) + p) % p, s + o);
            sum += amp * Mathf.Lerp(Mathf.Lerp(H(ix, iy), H(ix + 1, iy), fx), Mathf.Lerp(H(ix, iy + 1), H(ix + 1, iy + 1), fx), fy);
            amp *= 0.5f; f *= 2;
        }
        return sum / 0.9375f;
    }

    /// <summary>PNG 로 저장하고 가져오기 설정. normal 이면 노멀맵으로</summary>
    static Texture2D SaveTex(string name, int w, int h, System.Func<int, int, Color> px, bool normal = false, bool clamp = false, bool cutout = false)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder(TexDir)) AssetDatabase.CreateFolder("Assets/Textures", "Life");
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, normal);
        var cols = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) cols[y * w + x] = px(x, y);
        t.SetPixels(cols);
        string path = $"{TexDir}/{name}.png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 4;
        imp.alphaIsTransparency = false;
        imp.sRGBTexture = !normal;
        if (cutout) { imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.5f; }   // 멀리서 철망이 사라지지 않게
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>높이 함수에서 노멀맵 (타일된다)</summary>
    static Texture2D NormalFrom(string name, int n, System.Func<int, int, float> height, float strength)
    {
        var hs = new float[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) hs[y * n + x] = height(x, y);
        float H(int x, int y) => hs[((y % n + n) % n) * n + ((x % n + n) % n)];
        return SaveTex(name, n, n, (x, y) =>
        {
            float dx = (H(x + 1, y) - H(x - 1, y)) * strength, dy = (H(x, y + 1) - H(x, y - 1)) * strength;
            var v = new Vector3(-dx, -dy, 1).normalized;
            return new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1);
        }, true);
    }

    static Texture2D texAsphalt, texAsphaltN, texPaver, texPaverN, texCourt, texChain;

    static void MakeTextures()
    {
        // 젖은 아스팔트: 어두운 회색 알갱이 + 웅덩이(매끈하고 조금 더 어둡다). 알파 = 매끈함
        const int A = 512;
        texAsphalt = SaveTex("asphalt_wet", A, A, (x, y) =>
        {
            float u = x / (float)A, v = y / (float)A;
            float grain = Hash(x, y, 3) * 0.025f + Fbm(u, v, 32, 5, 2) * 0.04f;
            float puddle = SS(0.56f, 0.63f, Fbm(u, v, 3, 11));
            float g = 0.085f + grain - puddle * 0.03f;
            float smooth = Mathf.Lerp(0.42f + grain, 0.94f, puddle);
            return new Color(g * 0.95f, g * 0.96f, g * 1.06f, smooth);
        });
        texAsphaltN = NormalFrom("asphalt_wet_n", A, (x, y) => Hash(x, y, 3) * 0.6f * (1 - SS(0.56f, 0.63f, Fbm(x / (float)A, y / (float)A, 3, 11))), 1.6f);

        // 보도블록: 반 장씩 엇갈린 사각 블록 (텍스처 한 장 = 2 m × 2 m, 블록 0.5 m × 0.5 m), 줄눈은 젖어서 매끈
        const int B = 512, cell = B / 4;
        float Joint(int x, int y)
        {
            int row = y / cell; int xx = (x + (row % 2) * cell / 2) % B;
            int lx = xx % cell, ly = y % cell;
            int d = Mathf.Min(Mathf.Min(lx, cell - 1 - lx), Mathf.Min(ly, cell - 1 - ly));
            return Mathf.Clamp01(d / 5f);   // 0 = 줄눈, 1 = 블록 안쪽
        }
        int TileId(int x, int y) { int row = y / cell; int xx = (x + (row % 2) * cell / 2) % B; return row * 7 + xx / cell; }
        texPaver = SaveTex("pavers_wet", B, B, (x, y) =>
        {
            float j = Joint(x, y);
            float tv = Hash(TileId(x, y), 1, 9) * 0.08f - 0.04f;
            float n = Fbm(x / (float)B, y / (float)B, 16, 13, 3) * 0.06f;
            var tile = new Color(0.50f + tv + n, 0.41f + tv + n, 0.36f + tv + n);
            var grout = new Color(0.16f, 0.15f, 0.16f);
            var c = Color.Lerp(grout, tile, j);
            float puddle = SS(0.66f, 0.72f, Fbm(x / (float)B, y / (float)B, 2, 21));
            c = Color.Lerp(c, c * 0.75f, puddle);
            c.a = Mathf.Lerp(Mathf.Lerp(0.75f, 0.45f + n, j), 0.84f, puddle);
            return c;
        });
        texPaverN = NormalFrom("pavers_wet_n", B, (x, y) => Joint(x, y) + Hash(x, y, 4) * 0.08f, 2.5f);

        // 농구 코트 바닥 (15 m × 10.5 m 한 장): 파란 면 + 주황 제한 구역 + 흰 선
        const int CW = 1024, CH = 717;
        const float L = 15f, W = 10.5f, ppm = CW / L;
        texCourt = SaveTex("court_floor", CW, CH, (x, y) =>
        {
            float mx = (x + 0.5f) / ppm - L / 2, mz = (y + 0.5f) / ppm - W / 2;   // 가운데가 0
            float ax = Mathf.Abs(mx), az = Mathf.Abs(mz);
            var c = new Color(0.12f, 0.24f, 0.58f);
            if (ax > L / 2 - 3.9f && az < 1.8f) c = new Color(0.88f, 0.36f, 0.12f);   // 제한 구역
            float hoop = L / 2 - 0.85f;
            float line = 0.07f;
            bool white = false;
            if (Mathf.Abs(ax - (L / 2 - 0.25f)) < line && az < W / 2 - 0.25f + line) white = true;     // 끝선
            if (Mathf.Abs(az - (W / 2 - 0.25f)) < line && ax < L / 2 - 0.25f + line) white = true;     // 옆선
            if (Mathf.Abs(mx) < line) white = true;                                                     // 가운데 선
            if (Mathf.Abs(Mathf.Sqrt(mx * mx + mz * mz) - 1.5f) < line) white = true;                  // 가운데 원
            if (Mathf.Abs(ax - (L / 2 - 3.9f)) < line && az < 1.8f + line) white = true;               // 자유투 선
            if (Mathf.Abs(az - 1.8f) < line && ax > L / 2 - 3.9f) white = true;
            float fx = ax - (L / 2 - 3.9f);
            if (Mathf.Abs(Mathf.Sqrt(fx * fx + mz * mz) - 1.6f) < line && ax < L / 2 - 3.9f) white = true; // 자유투 원
            float r3 = Mathf.Sqrt((ax - hoop) * (ax - hoop) + mz * mz);
            if (Mathf.Abs(r3 - 4.6f) < line && ax < hoop && az < W / 2 - 0.25f) white = true;          // 3점 선
            if (Mathf.Abs(az - 4.6f) < line && ax >= hoop && ax < L / 2 - 0.25f) white = true;
            if (white) c = new Color(0.93f, 0.92f, 0.88f);
            float wear = Fbm(x / (float)CW, y / (float)CH, 8, 31, 3);
            c *= 0.92f + wear * 0.12f;
            float puddle = SS(0.68f, 0.74f, Fbm(x / (float)CW, y / (float)CH, 3, 41));
            c = Color.Lerp(c, c * 0.8f, puddle);
            c.a = Mathf.Lerp(0.5f + wear * 0.1f, 0.82f, puddle);
            return c;
        }, false, true);

        // 철망 (한 장 = 0.5 m): 마름모 철사만 불투명
        const int F = 128;
        texChain = SaveTex("chainlink", F, F, (x, y) =>
        {
            float u = x / (float)F * 4, v = y / (float)F * 4;
            float a = Mathf.Abs(Mathf.Repeat(u + v, 1f) - 0.5f), b = Mathf.Abs(Mathf.Repeat(u - v, 1f) - 0.5f);
            float wire = Mathf.Max(SS(0.11f, 0.0f, 0.5f - a), SS(0.11f, 0.0f, 0.5f - b));
            return new Color(0.5f, 0.52f, 0.56f, wire > 0.5f ? 1 : 0);
        }, false, false, true);
    }

    /// <summary>텍스처 재료. tiling 은 바닥 크기(m) / 텍스처 한 장 크기(m)</summary>
    static Material TexMat(string name, Texture2D tex, Texture2D nrm, Vector2 tiling, float smoothScale = 1f, bool cutout = false, float bump = 1f)
    {
        if (!floorTex && !cutout)   // 2단계 비교용: 예전처럼 단색
            return name.StartsWith("Court") ? Hex(0x24459A) : name.StartsWith("Paver") ? Hex(0x7A4A44) : Hex(0x30353D);
        var m = M(name, Color.white, smoothScale);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        m.mainTextureScale = tiling;
        if (nrm)
        {
            m.SetTexture("_BumpMap", nrm);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        if (!cutout)
        {
            m.SetFloat("_SmoothnessTextureChannel", 1);   // 알파 = 매끈함
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", smoothScale);
        }
        else
        {
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Smoothness", 0.5f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>얇은 바닥판 (충돌 없음, 그림자 안 냄)</summary>
    static GameObject Slab(Material m, float x, float z, float w, float d, float y = 0.03f, float rotY = 0)
    {
        var go = Cube(0xFFFFFF, x, y, z, w, 0.02f, d, false, 0, null, rotY);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        go.name = "Floor " + m.name;
        return go;
    }

    static GameObject Neon(int color, float x, float y, float z, float w, float h, float d, float glow = 5f)
    {
        var go = Cube(color, x, y, z, w, h, d, false, 0);
        go.GetComponent<Renderer>().sharedMaterial = M("Neon" + color.ToString("X6"), Palette.Hex(color), 0.6f, glow);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        go.name = "Neon";
        return go;
    }

    // ---------- 농구장 ----------
    static void Court(float cx, float cz)
    {
        const float L = 15f, W = 10.5f;
        Slab(TexMat("AsphaltCourtApron", texAsphalt, texAsphaltN, new Vector2(20 / 4f, 16 / 4f)), cx, cz + 0.5f, 20, 16, 0.025f);
        Slab(TexMat("CourtFloor", texCourt, null, Vector2.one, 1f), cx, cz, L, W, 0.04f);
        // 철망 울타리: 북 · 서 전부, 남(광장 쪽) 가운데 5 m 와 동쪽 3 m 는 드나드는 문
        float x0 = cx - 9, x1 = cx + 9, z0 = cz - 7, z1 = cz + 7;
        void FenceRun(float ax, float az, float bx, float bz)
        {
            float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            if (len < 0.2f) return;
            float th = Mathf.Atan2(bz - az, bx - ax) * Mathf.Rad2Deg, rot = -th;   // Cube 는 -rotY 로 돌린다
            var mesh = Cube(0xFFFFFF, (ax + bx) / 2, 1.6f, (az + bz) / 2, len, 3.2f, 0.02f, false, 0, null, rot);
            mesh.GetComponent<Renderer>().sharedMaterial = TexMat($"ChainLink_{Mathf.RoundToInt(len * 2)}", texChain, null, new Vector2(len / 0.5f, 3.2f / 0.5f), 0.5f, true);
            var col = new GameObject("Fence Block");
            col.transform.SetParent(root, false);
            col.transform.localPosition = P((ax + bx) / 2, (az + bz) / 2, 1.6f);
            col.transform.localRotation = Quaternion.Euler(0, th, 0);
            col.AddComponent<BoxCollider>().size = new Vector3(len, 3.2f, 0.15f);
            Cube(0x3A3F48, (ax + bx) / 2, 3.22f, (az + bz) / 2, len, 0.06f, 0.06f, false, 0, null, rot);
            for (float t = 0; t <= len + 0.01f; t += 3f)
            {
                float k = len < 0.01f ? 0 : Mathf.Min(t, len) / len;
                Cyl(0x3A3F48, ax + (bx - ax) * k, 1.65f, az + (bz - az) * k, 0.05f, 3.3f);
            }
            Cyl(0x3A3F48, bx, 1.65f, bz, 0.05f, 3.3f);
        }
        FenceRun(x0, z0, x1, z0);
        FenceRun(x0, z0, x0, z1);
        FenceRun(x1, z0, x1, cz - 1.5f);
        FenceRun(x1, cz + 1.5f, x1, z1);
        FenceRun(x0, z1, cx - 2.5f, z1);
        FenceRun(cx + 2.5f, z1, x1, z1);
        // 벤치 (북쪽 울타리 안)
        foreach (float bx in new[] { cx - 5.5f, cx + 5.5f })
        {
            Cube(0x8A5A3B, bx, 0.48f, z0 + 0.8f, 2.4f, 0.08f, 0.5f, true);
            Cube(0x8A5A3B, bx, 0.8f, z0 + 0.55f, 2.4f, 0.4f, 0.06f);
            foreach (float lx in new[] { -1f, 1f }) Cube(0x2A2F37, bx + lx, 0.24f, z0 + 0.8f, 0.08f, 0.48f, 0.45f);
        }
        // 조명탑 두 개 (북쪽 모서리)
        foreach (float px in new[] { x0 - 0.6f, x1 + 0.6f })
        {
            Cyl(0x2A2F37, px, 3.4f, z0 - 0.6f, 0.12f, 6.8f, true);
            Cube(0x2A2F37, px, 6.9f, z0 - 0.3f, 1.4f, 0.5f, 0.3f);
            Cube(0xFFF1D6, px, 6.85f, z0 - 0.12f, 1.2f, 0.36f, 0.05f, false, 6f);
            var from = P(px, z0 - 0.12f, 6.7f); var to = P(cx, cz + 1, 0);
            TierLight("Court Floodlight", LightType.Spot, px, 6.7f, z0 - 0.12f, 0xEEF2FF, 30, 90f, px < cx ? 0 : 1, Quaternion.LookRotation(to - from), 80, 45, true);
        }
        // 전봇대 두 개 (코트 동쪽 길가)
        UtilityPole(x1 + 1.6f, z0 - 1f);
        UtilityPole(x1 + 1.6f, z1 + 2f);
        // 코트 옆 낙서 벽 (울타리 밖 서쪽): 형광 줄무늬
        Cube(0x3B3550, x0 - 1.6f, 1.3f, cz - 2, 0.3f, 2.6f, 7, true);
        Neon(0xFF4FA3, x0 - 1.42f, 1.8f, cz - 3.5f, 0.04f, 0.12f, 2.6f, 2.5f);
        Neon(0x29E3FF, x0 - 1.42f, 1.2f, cz - 1.0f, 0.04f, 0.12f, 3.2f, 2.5f);
        TierLight("Graffiti Neon Glow", LightType.Point, x0 - 0.8f, 1.6f, cz - 2, 0xB45CFF, 5, 1.6f, 1);
        Hoop(cx, cz, 1, L);
        Hoop(cx, cz, -1, L);
    }

    /// <summary>
    /// 골대 (코트 양 끝): 기둥 · 팔 · 백보드는 상자, 림 고리와 그물은 실행할 때 LifeHoop 이 만든다 (그물이 흔들려야 해서).
    /// 치수는 자유투 설정(Resources/Data/freethrow.json)과 같게: 림 3.05 m, 림 가운데 → 백보드 앞면 0.38 m.
    /// </summary>
    static void Hoop(float cx, float cz, int sx, float L)
    {
        var cfg = LifeRpg.Core.FreeThrowConfig.FromJson(System.IO.File.ReadAllText("Assets/Resources/Data/freethrow.json"));
        float rimH = (float)cfg.RimHeight, off = (float)cfg.BoardOffset;
        float hx = cx + sx * (L / 2 - 0.85f);                 // 바닥 무늬의 림 자리와 같다
        float bx = hx + sx * (off + 0.025f);                   // 백보드 가운데 (두께 0.05)
        float bh = (float)(cfg.BoardTop - cfg.BoardBottom), by = (float)(cfg.BoardTop + cfg.BoardBottom) / 2, bw = (float)cfg.BoardWidth;
        float px = cx + sx * (L / 2 + 0.55f);                  // 끝선 밖 기둥
        Cyl(0x2A2F37, px, 1.9f, cz, 0.09f, 3.8f, true);
        Cube(0x1F5EFF, px, 0.9f, cz, 0.36f, 1.8f, 0.36f, true);   // 기둥 보호대
        Cube(0x2A2F37, (px + bx) / 2, by + 0.1f, cz, Mathf.Abs(px - bx), 0.09f, 0.09f);
        Cube(0x2A2F37, (px + bx) / 2, by - 0.35f, cz, Mathf.Abs(px - bx), 0.07f, 0.07f);
        Cube(0xE8EEF5, bx, by, cz, 0.05f, bh, bw);
        float fx = hx + sx * (off - 0.004f);                    // 백보드 앞면 위 줄
        Cube(0x14171C, fx, (float)cfg.BoardTop - 0.02f, cz, 0.012f, 0.05f, bw);
        Cube(0x14171C, fx, (float)cfg.BoardBottom + 0.02f, cz, 0.012f, 0.05f, bw);
        foreach (float z in new[] { -1f, 1f }) Cube(0x14171C, fx, by, cz + z * (bw / 2 - 0.02f), 0.012f, bh, 0.05f);
        // 림 위 네모 (0.59 x 0.45)
        float sq = rimH + 0.15f + 0.225f;
        Cube(0xFF3B3B, fx, sq + 0.225f, cz, 0.012f, 0.05f, 0.59f);
        Cube(0xFF3B3B, fx, sq - 0.225f, cz, 0.012f, 0.05f, 0.59f);
        foreach (float z in new[] { -1f, 1f }) Cube(0xFF3B3B, fx, sq, cz + z * 0.27f, 0.012f, 0.45f, 0.05f);
        Cube(0xFF6B1A, hx + sx * (off - 0.08f), rimH - 0.03f, cz, 0.16f, 0.05f, 0.12f);   // 림 받침
        var go = new GameObject(sx > 0 ? "Hoop East" : "Hoop West");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(hx, cz, rimH);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(-sx, 0, 0));   // +Z = 코트 쪽
        var h = go.AddComponent<LifeHoop>();
        h.rimMat = Hex(0xFF6B1A, 0.55f, 0.6f);
        var net = M("HoopNet", new Color(0.93f, 0.94f, 0.96f), 0.1f);
        net.SetFloat("_Cull", 0);   // 그물 띠는 양면
        EditorUtility.SetDirty(net);
        h.netMat = net;
        h.rimRadius = (float)cfg.RimRadius;
        h.rimTube = (float)cfg.RimTube;
        h.netLength = (float)cfg.NetLength;
    }

    // ---------- 전봇대 · 전선 ----------
    static readonly List<Vector3> poleTops = new();
    static void UtilityPole(float x, float z)
    {
        Cyl(0x5A4636, x, 3.8f, z, 0.14f, 7.6f, true);
        Cube(0x4A3A2E, x, 7.0f, z, 0.12f, 0.12f, 1.8f);
        Cube(0x4A3A2E, x, 6.4f, z, 0.1f, 0.1f, 1.2f);
        Cyl(0x6B7078, x + 0.28f, 5.9f, z + 0.3f, 0.22f, 0.7f);
        foreach (float o in new[] { -0.8f, 0f, 0.8f }) Cyl(0xD8D2C4, x, 7.12f, z + o, 0.04f, 0.12f);
        poleTops.Add(new Vector3(x, 7.1f, z));
    }
    static void Wires()
    {
        for (int i = 0; i + 1 < poleTops.Count; i++)
        {
            var a = poleTops[i]; var b = poleTops[i + 1];
            if (Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) > 22) continue;
            foreach (float o in new[] { -0.8f, 0f, 0.8f })
            {
                var pa = a + new Vector3(0, 0, o); var pb = b + new Vector3(0, 0, o);
                var mid = (pa + pb) / 2 + Vector3.down * 0.7f;    // 처짐: 두 토막
                Wire(pa, mid); Wire(mid, pb);
            }
        }
    }
    static void Wire(Vector3 a, Vector3 b)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Wire";
        go.transform.SetParent(root, false);
        Vector3 ua = P(a.x, a.z, a.y), ub = P(b.x, b.z, b.y);
        go.transform.localPosition = (ua + ub) / 2;
        go.transform.localRotation = Quaternion.LookRotation(ub - ua);
        go.transform.localScale = new Vector3(0.03f, 0.03f, Vector3.Distance(ua, ub));
        go.GetComponent<Renderer>().sharedMaterial = Hex(0x15161A, 0.2f);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------- 가게 건물 ----------
    /// <summary>앞면(웹 +z 쪽)이 거리를 보는 가게: 몸통 · 1층 진열창 · 문 · 차양 · 창틀 · 실외기 · 옥상 물탱크</summary>
    static void Shop(float x, float z, float w, float h, float d, int wall, int awningA, int awningB, System.Random r, bool tank, int neon, int sideWindows = 0)
    {
        Cube(wall, x, h / 2, z, w, h, d, true);
        float front = z + d / 2;
        // 옥상 난간 · 처마
        Cube(0x2A2F37, x, h + 0.15f, z, w + 0.3f, 0.3f, d + 0.3f);
        Cube(Darker(wall), x, h + 0.55f, front - 0.1f, w + 0.3f, 0.5f, 0.2f);
        // 1층 진열창 + 문 + 아래 벽
        float shopW = w - 1.6f;
        Cube(0x1C1F26, x, 1.45f, front + 0.06f, shopW + 0.3f, 2.4f, 0.1f);                       // 창틀
        Cube(0xFFC27A, x - 0.6f, 1.55f, front + 0.12f, shopW - 2.2f, 1.7f, 0.03f, false, 1.6f);  // 불 켜진 진열창
        TierLight("Shop Window Glow", LightType.Spot, x - 0.6f, 2.3f, front + 0.4f, 0xFFB46A, 7, 5f, 1, Quaternion.Euler(55, 180, 0), 120, 70);
        for (float mx = x - 0.6f - (shopW - 2.2f) / 2 + 1.4f; mx < x - 0.6f + (shopW - 2.2f) / 2 - 0.3f; mx += 1.4f) Cube(0x1C1F26, mx, 1.55f, front + 0.14f, 0.07f, 1.7f, 0.03f);
        Cube(0x2B2F38, x + shopW / 2 - 0.65f, 1.15f, front + 0.12f, 1.0f, 2.2f, 0.04f);          // 문
        Cube(0xFFE2B0, x + shopW / 2 - 0.65f, 1.45f, front + 0.15f, 0.6f, 1.2f, 0.02f, false, 1.2f);
        Cube(Darker(wall), x, 0.18f, front + 0.08f, w, 0.36f, 0.16f);                              // 아래 벽
        // 차양: 두 색 줄무늬, 거리 쪽으로 기울어짐
        int stripes = Mathf.Max(4, Mathf.RoundToInt(shopW / 0.6f));
        float sw = (shopW + 0.4f) / stripes;
        for (int i = 0; i < stripes; i++)
        {
            var s = Cube(i % 2 == 0 ? awningA : awningB, x - (shopW + 0.4f) / 2 + sw * (i + 0.5f), 2.75f, front + 0.7f, sw, 0.06f, 1.5f);
            s.transform.localRotation = Quaternion.Euler(-20, 0, 0);
        }
        Cube(awningA, x, 2.42f, front + 1.42f, shopW + 0.4f, 0.22f, 0.04f);
        RainAfter("Awning Drips", x, 2.3f, front + 1.46f, shopW, false);
        // 위층 창문: 창틀 · 창턱 · 유리 (일부는 꺼짐)
        for (float y = 4.6f; y < h - 0.9f; y += 2.3f)
            for (float wx = x - w / 2 + 1.3f; wx <= x + w / 2 - 1.1f; wx += 2.0f)
            {
                Cube(0x1C1F26, wx, y, front + 0.05f, 1.3f, 1.4f, 0.08f);
                bool lit = r.NextDouble() < 0.7;
                Cube(lit ? (r.NextDouble() < 0.7 ? 0xFFCF8A : 0xA8C8FF) : 0x2A3140, wx, y, front + 0.1f, 1.1f, 1.2f, 0.03f, false, lit ? WinGlow[winR.Next(3)] : 0);
                Cube(0x1C1F26, wx, y, front + 0.12f, 0.05f, 1.2f, 0.02f);
                Cube(Darker(wall), wx, y - 0.78f, front + 0.12f, 1.45f, 0.1f, 0.22f);
                if (r.NextDouble() < 0.25) { Cube(0xC9CCD2, wx + 0.35f, y - 1.08f, front + 0.32f, 0.8f, 0.5f, 0.45f); Cube(0x6B7078, wx + 0.35f, y - 1.08f, front + 0.56f, 0.5f, 0.38f, 0.02f); }
            }
        if (sideWindows != 0)
            for (float y = 4.6f; y < h - 0.9f; y += 2.3f)
                for (float wz = z - d / 2 + 1.5f; wz <= z + d / 2 - 1.2f; wz += 2.2f)
                {
                    bool lit = r.NextDouble() < 0.6;
                    float sx = x + sideWindows * (w / 2 + 0.04f);
                    Cube(0x1C1F26, sx, y, wz, 0.08f, 1.3f, 1.1f);
                    Cube(lit ? 0xFFCF8A : 0x2A3140, sx + sideWindows * 0.04f, y, wz, 0.03f, 1.1f, 0.9f, false, lit ? 1.6f : 0);
                }
        // 옥상: 물탱크 · 실외기 · 안테나
        if (tank)
        {
            float tx = x - w / 4, tz = z - d / 5;
            foreach (var (lx, lz) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (-0.5f, 0.5f), (0.5f, 0.5f) }) Cube(0x3A3F48, tx + lx, h + 0.6f, tz + lz, 0.1f, 1.2f, 0.1f);
            Cyl(0xC9952F, tx, h + 1.9f, tz, 0.85f, 1.5f);
            Cyl(0x9C7224, tx, h + 2.7f, tz, 0.9f, 0.12f);
        }
        Cube(0xB8BCC4, x + w / 4, h + 0.55f, z, 1.4f, 0.8f, 1.0f);
        Cube(0x6B7078, x + w / 4, h + 0.56f, z + 0.51f, 1.0f, 0.6f, 0.02f);
        Cyl(0x2A2F37, x + w / 3, h + 1.5f, z - d / 4, 0.03f, 2.4f);
        // 세로 네온 간판 (앞 모서리)
        if (neon != 0)
        {
            float nx = x + w / 2 - 0.25f;
            Cube(0x14171D, nx, 5.0f, front + 0.5f, 0.18f, 2.8f, 0.7f);
            Neon(neon, nx + 0.1f, 5.0f, front + 0.5f, 0.03f, 2.5f, 0.08f);
            Neon(neon, nx - 0.1f, 5.0f, front + 0.5f, 0.03f, 2.5f, 0.08f);
            Neon(neon, nx, 6.35f, front + 0.5f, 0.24f, 0.06f, 0.6f);
            Neon(neon, nx, 3.65f, front + 0.5f, 0.24f, 0.06f, 0.6f);
            TierLight("Neon Sign Glow", LightType.Point, nx, 4.2f, front + 1.1f, neon, 6, 2.2f, 1);
        }
    }
    static readonly List<ReflectionProbe> probes = new();

    /// <summary>젖은 바닥용 상자 투영 실시간 반사 프로브 (중간부터 켜짐, 갱신은 LifeReflections)</summary>
    static void WetProbe(string name, float x, float z, float w, float d)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, 1.6f);
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Realtime;
        p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        p.resolution = 64;
        p.boxProjection = true;
        p.size = new Vector3(w, 9, d);
        p.center = new Vector3(0, 2.9f, 0);
        p.nearClipPlane = 0.3f;
        p.farClipPlane = 60;
        p.hdr = true;
        p.shadowDistance = 0;
        p.clearFlags = ReflectionProbeClearFlags.SolidColor;
        p.backgroundColor = Palette.Hex(0x2C2552);
        p.intensity = 1.6f;   // 젖은 바닥에서 간판 · 가로등이 또렷하게
        p.enabled = true;
        go.AddComponent<LifeTierObject>().minTier = 1;
        probes.Add(p);
    }

    /// <summary>비 온 뒤: 차양 끝에서 떨어지는 물방울, 골목 하수구 김 (중간부터)</summary>
    static void RainAfter(string name, float x, float y, float z, float w, bool steam)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(x, z, y);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = true; m.playOnAwake = true;
        m.maxParticles = steam ? 40 : 30;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
        var em = ps.emission;
        if (steam)
        {
            m.startLifetime = 4f; m.startSpeed = 0.35f; m.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            m.startColor = new Color(0.8f, 0.8f, 0.9f, 0.045f); m.gravityModifier = -0.02f;
            sh.scale = new Vector3(0.8f, 0.1f, 0.8f); sh.rotation = new Vector3(-90, 0, 0);
            em.rateOverTime = 6;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(0, 1) });
            col.color = gr;
        }
        else
        {
            m.startLifetime = 0.9f; m.startSpeed = 0f; m.startSize = 0.035f;
            m.startColor = new Color(0.8f, 0.85f, 1f, 0.55f); m.gravityModifier = 1f;
            sh.scale = new Vector3(w, 0.02f, 0.05f);
            em.rateOverTime = w * 1.5f;
            var r2 = ps.GetComponent<ParticleSystemRenderer>(); r2.renderMode = ParticleSystemRenderMode.Stretch; r2.lengthScale = 6f;
        }
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        mat.SetColor("_BaseColor", Color.white);
        string mp = $"Assets/Materials/Life/Particle{(steam ? "Steam" : "Drip")}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (existing) { existing.CopyPropertiesFromMaterial(mat); existing.shader = mat.shader; mat = existing; } else AssetDatabase.CreateAsset(mat, mp);
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        go.AddComponent<LifeTierObject>().minTier = 1;
    }

    static readonly float[] WinGlow = { 1.2f, 1.7f, 2.4f };
    static System.Random winR = new(11);
    static int Darker(int rgb) { int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255; return ((r * 7 / 10) << 16) | ((g * 7 / 10) << 8) | (b * 7 / 10); }

    // ---------- 상점가 바닥 · 거리 · 골목 ----------
    static void ShopStreet()
    {
        // 보도: 가게 앞 (매점 · 카페 탁자 · 알바 자리 · 주민이 서는 곳 모두 여기)
        Slab(TexMat("PaverWalk", texPaver, texPaverN, new Vector2(45 / 2f, 11.3f / 2f)), 34.5f, -17.85f, 45, 11.3f, 0.03f);
        // 연석
        Cube(0x8E8A86, 34.5f, 0.06f, -12.1f, 45, 0.12f, 0.25f);
        // 차도: 젖은 아스팔트 + 가운데 노란 점선 + 횡단보도
        Slab(TexMat("AsphaltStreet", texAsphalt, texAsphaltN, new Vector2(46 / 4f, 10 / 4f)), 34.5f, -7.1f, 46, 10f, 0.025f);
        for (float x = 20; x < 56; x += 3f) Cube(0xF2B132, x, 0.045f, -7.1f, 1.5f, 0.01f, 0.14f);
        for (float z = -11.2f; z < -3f; z += 0.9f) Cube(0xE8E6E0, 15.8f, 0.045f, z, 2.6f, 0.01f, 0.5f);
        // 골목: 빵집과 카페 사이, 막다른 뒷골목
        Slab(TexMat("AsphaltAlley", texAsphalt, texAsphaltN, new Vector2(6.5f / 4f, 8.5f / 4f)), 37.75f, -27.6f, 6.5f, 8.5f, 0.035f);
        Cube(0x2E2B36, 37.75f, 4f, -32.5f, 6.6f, 8f, 1.2f, true);             // 막힌 뒷벽
        Cube(0x2F6B4A, 36.2f, 0.65f, -30.6f, 2.2f, 1.3f, 1.2f, true);          // 쓰레기통
        Cube(0x24553A, 36.2f, 1.34f, -30.6f, 2.3f, 0.08f, 1.3f);
        foreach (var (bx, bz, s) in new[] { (38.6f, -31f, 0.45f), (39.4f, -30.6f, 0.38f), (37.9f, -30.2f, 0.32f) }) Ball(0x1E2026, bx, s, bz, s);
        Cube(0x8B6A44, 39.8f, 0.4f, -28.6f, 0.9f, 0.8f, 0.9f, true);            // 나무 상자
        Cube(0x7A5C3A, 39.85f, 1.1f, -28.7f, 0.7f, 0.6f, 0.7f);
        Cyl(0x6B7078, 34.65f, 4f, -26f, 0.08f, 8f);                              // 벽 배관
        Cyl(0x6B7078, 40.85f, 3.5f, -29f, 0.08f, 7f);
        Neon(0x29E3FF, 40.86f, 3.0f, -25.4f, 0.04f, 1.6f, 0.08f, 4f);            // 골목 안 네온 화살표
        Neon(0x29E3FF, 40.86f, 3.0f, -25.4f, 0.04f, 0.08f, 1.0f, 4f);
        TierLight("Alley Neon Glow", LightType.Point, 40.2f, 2.8f, -25.4f, 0x29E3FF, 4.5f, 2f, 1);
        TierLight("Alley String Lights", LightType.Point, 37.7f, 3.9f, -27.5f, 0xFFC880, 7, 1.8f, 2);
        // 골목 위 줄전구 (지그재그)
        for (int i = 0; i < 4; i++)
        {
            float zz = -24.5f - i * 2f;
            Vector3 a = new(34.6f, 4.6f, zz), b = new(40.9f, 4.6f, zz - 1f), m = (a + b) / 2 + Vector3.down * 0.4f;
            Wire(a, m); Wire(m, b);
            for (int k = 1; k < 6; k++)
            {
                float t = k / 6f; var p = t < 0.5f ? Vector3.Lerp(a, m, t * 2) : Vector3.Lerp(m, b, t * 2 - 1);
                Ball(0xFFD08A, p.x, p.y - 0.08f, p.z, 0.07f, 4f);
            }
        }
        // 보도 화분
        foreach (float px in new[] { 15.5f, 37.6f, 52.6f })
        {
            Cube(0x5C4330, px, 0.35f, -22.8f, 0.9f, 0.7f, 0.6f, true);
            Ball(0x3F8A3C, px, 0.95f, -22.8f, 0.45f);
        }
        // 전봇대: 연석을 따라
        foreach (float px in new[] { 14.2f, 30.5f, 47f }) UtilityPole(px, -12.7f);
    }
}
