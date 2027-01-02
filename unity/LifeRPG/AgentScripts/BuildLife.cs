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
        plan = town.gameObject.AddComponent<TownPlan>();
        mood = town.gameObject.AddComponent<TownMood>();
        litKeep.Clear();
        foreach (var m in rocks.Values) if (m && !AssetDatabase.Contains(m)) Object.DestroyImmediate(m);
        rocks.Clear();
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
        dc.fogStart = 42; dc.fogEnd = 150; dc.nightFill = 1.5f; dc.duskTown = true;
        mood.wet.Add(Tile);
        foreach (var n in new[] { "TownAsphalt", "AsphaltCourtApron", "AsphaltAlley" }) { mood.wet.Add(mats[n]); mood.road.Add(mats[n]); }
        mood.day = dc;
        foreach (var (name, keep) in litKeep) { mood.lit.Add(mats[name]); mood.keep.Add(keep); }
        var g = go.AddComponent<LifeGame>();
        g.player = player;
        g.lifeCam = cam.GetComponent<LifeCamera>();
        g.dayCycle = dc;
        g.homeRoot = home;
        g.townRoot = town;
        g.placeSign = placeSign;
        g.homeOrigin = HomeOrigin;

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Life.unity");
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Life.unity", true),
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

    /// <summary>나무 · 가는 기둥: 카메라와 주인공 사이에 들면 비쳐 보이는 재료 (Shaders/TownFade)</summary>
    static Material Fade(int rgb, float smooth = 0.25f, float emission = 0)
    {
        var m = M("F" + rgb.ToString("X6"), Palette.Hex(rgb), smooth, emission);
        ToFade(m);
        return m;
    }
    static void ToFade(Material m)
    {
        var s = Shader.Find("Life/TownFade");
        if (m.shader == s) return;
        int queue = m.renderQueue;
        m.shader = s;
        m.renderQueue = queue;   // 철망은 오려 낸 것들 차례에 그린다
    }
    /// <summary>카메라만 지나가는 충돌체 (걷는 몸은 막는다). LifeCamera.Solid 가 이 레이어를 뺀다</summary>
    static GameObject Thin(GameObject go) { go.layer = 2; return go; }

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
        if (h > 1.2f && r < 0.3f) { go.GetComponent<Renderer>().sharedMaterial = emission > 0 ? Hex(color, 0.3f, emission) : Fade(color, 0.3f); if (solid) Thin(go); }   // 나무줄기 · 전봇대 · 등 기둥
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

    /// <summary>멀리 보이는 높은 건물: 낮에는 하늘빛 유리, 저녁에는 드문드문 켜진 창</summary>
    static void Tower(float x, float z, float w, float h, float d, int wall, int seed)
    {
        Cube(wall, x, h / 2, z, w, h, d, true); Cube(0x2A2F37, x, h + 0.15f, z, w + 0.3f, 0.3f, d + 0.3f); Cube(Darker(wall), x + w * 0.2f, h + 0.9f, z, w * 0.3f, 1.3f, d * 0.4f);
        int k = seed * 37;
        for (float y = 1.9f; y < h - 0.9f; y += 2.2f)
        {
            Cube(Darker(wall), x, y - 1.05f, z + d / 2 + 0.02f, w, 0.14f, 0.08f);
            for (float wx = x - w / 2 + 1.1f; wx <= x + w / 2 - 0.9f; wx += 1.56f) { float q = Hash(k++, seed, 71); CubeM(q < 0.42f ? Pane(k % 3) : Dark, wx, y, z + d / 2 + 0.03f, 0.95f, 1.15f, 0.05f); }
        }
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
        Lamp(x, 2.3f, z + 2.1f, 0xFFC880, 7, 4);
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
        TownTextures();
        Sky();
        winR = new System.Random(11);
        double[] wb = Extras.WorldBounds; // 웹 좌표 [x0, z0, x1, z1]
        float wx0 = (float)wb[0], wz0 = (float)wb[1], wx1 = (float)wb[2], wz1 = (float)wb[3];
        // 바닥 · 포장 · 길
        var land = Cube(0x3F7A36, 0, -0.5f - GroundDrop - 0.005f, 0, wx1 - wx0 + 30, 1, wz1 - wz0 + 30, true);
        land.GetComponent<BoxCollider>().center = new Vector3(0, GroundDrop + 0.005f, 0);   // 걷는 높이는 그대로 0
        Area("Roads", Roads);
        // 북쪽 배경 건물 (웹 -z = Unity 화면 위쪽)
        Area("Skyline", () =>
        {
            for (int i = 0; i < 10; i++)
            {
                float x = -54 + i * 12;
                if (Mathf.Abs(x) < 10) continue;
                Tower(x, -60, 10, 10 + (float)r.NextDouble() * 10, 8, new[] { 0x4A5568, 0x5C6472, 0x6A5F6E }[i % 3], i);
            }
        });
        // 학교 앞: 학교 건물 · 문 · 울타리 · 책상(지능) / 대학: 컴퓨터(성적)
        Area("School", SchoolArea);
        var placeSign = Sign("햇살 유치원", 0, 3.7f, -25, 8.4f, 1.1f);
        Cube(0x8B5E3C, 0, 0.72f, -19, 1.8f, 0.08f, 1.0f, true);
        Cube(0x8B5E3C, 0, 0.36f, -19, 1.6f, 0.72f, 0.1f);
        Cube(0x28282E, 0, 1.15f, -19.3f, 1.0f, 0.65f, 0.06f);
        Cube(0x5AAAFF, 0, 1.17f, -19.25f, 0.85f, 0.5f, 0.02f, false, 1.5f);
        Spot("intel", "공부", 0, -17.4f, 2.6f, "notUni");
        Spot("grades", "컴퓨터 (성적 관리)", 0, -16.4f, 2.6f, "uni");

        // 중앙 광장: 분수 · 게시판 · 단계 친구
        Area("Plaza", PlazaArea);
        Cube(0x8B5E3C, -7, 1.2f, -6, 0.25f, 2.4f, 0.25f, true);
        Cube(0x8B5E3C, -4.4f, 1.2f, -6, 0.25f, 2.4f, 0.25f, true);
        Cube(0xA47148, -5.7f, 1.8f, -6, 3.2f, 1.6f, 0.2f);
        Cube(0xFFF3C4, -6.3f, 1.85f, -5.88f, 0.9f, 1.1f, 0.04f);
        Cube(0xC5F6FA, -5.1f, 1.75f, -5.88f, 0.9f, 0.9f, 0.04f);
        Spot("board", "퀘스트 게시판", -5.7f, -4.6f, 2.2f);
        Block(7.6f, 10.4f, 0.8f, 0.8f);
        Spot("friend", "친구", 7.6f, 10.4f, 2.6f, "all", "stage");

        // 햇살 공원 (서쪽): 농구 코트(체력) · 놀이터 · 연못
        Court(-36, -8);   // 바닥 · 철망 · 벤치 · 조명탑 · 전봇대 · 골대 둘 (림 · 그물은 LifeHoop)
        Ball(0xE8662A, -37.5f, 0.32f, -7, 0.32f);
        Spot("strength", "운동", -36, -8, 5, "notUni");
        Spot("strength", "작은 운동장", 13.6f, -25.9f, 2.4f, "teen", null, "field");   // 축구 · 야구 (중 · 고등학생)
        Area("Park", ParkArea);
        TennisCourt(-42, -34.5f);
        Spot("strength", "테니스장", -27.6f, -33.2f, 2.4f, "teen", null, "tennis");   // 중 · 고등학생
        Block(-44, 14, 13, 9);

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

        // 문화 거리 (남동쪽): 예술 코너(감성) · 열린 도서관(기억력)
        Area("Culture", CultureArea);
        Spot("sense", "예술", 22, 17, 3.2f, "notUni");
        Spot("intel", "도서관 공부", 40, 20.6f, 2.6f, "notUni", null, "memory");

        // 우리 동네 (남서쪽): 집 · 기숙사(휴식)
        Area("Home", HomeArea);
        Sign("우리 집", -34, 3.9f, 27.75f, 3.2f, 0.9f);
        Spot("door", "우리 집", -34, 28.4f, 1.8f);   // 안은 LifeHouse 가 실행할 때 만든다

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
        Area("Edge", () =>
        {
            int k = 0;
            for (float z = wz0 + 3; z <= wz1; z += 2.6f) foreach (float x in new[] { wx0 - 0.4f, wx1 + 0.4f }) if (!(z is > 32 and < 43) && !(x > 0 && z is > -14 and < 0)) Bush(x, z, 1.15f, k++, k % 6 == 0 ? 0xE88FB0 : 0);
        });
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
        tpf.AvoidObstacles.CollisionFilter = LifeCamera.Solid;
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

    /// <summary>본편 화질 낮음 · 중간 · 높음: PC_RPAsset 을 복사한 URP 에셋과 품질 단계 "Life Low/Mid/High". 기본 PC 단계는 건드리지 않는다</summary>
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

    /// <summary>본편 후처리.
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
            float puddle = SS(0.50f, 0.74f, Fbm(u, v, 3, 11));
            float g = 0.085f + grain - puddle * 0.018f;
            float smooth = Mathf.Lerp(0.50f + grain, 0.88f, puddle);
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
            var chain = TexMat($"ChainLink_{Mathf.RoundToInt(len * 2)}", texChain, null, new Vector2(len / 0.5f, 3.2f / 0.5f), 0.5f, true);
            ToFade(chain);
            mesh.GetComponent<Renderer>().sharedMaterial = chain;
            var col = Thin(new GameObject("Fence Block"));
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
        CubeM(Lit("ShopGlass", 0xC9A070, 0xFFBE6A, 1.9f, 0.3f), x - 0.6f, 1.55f, front + 0.12f, shopW - 2.2f, 1.7f, 0.03f);  // 불 켜진 진열창
        TierLight("Shop Window Glow", LightType.Spot, x - 0.6f, 2.3f, front + 0.4f, 0xFFB46A, 7, 5f, 1, Quaternion.Euler(55, 180, 0), 120, 70);
        for (float mx = x - 0.6f - (shopW - 2.2f) / 2 + 1.4f; mx < x - 0.6f + (shopW - 2.2f) / 2 - 0.3f; mx += 1.4f) Cube(0x1C1F26, mx, 1.55f, front + 0.14f, 0.07f, 1.7f, 0.03f);
        Cube(0x2B2F38, x + shopW / 2 - 0.65f, 1.15f, front + 0.12f, 1.0f, 2.2f, 0.04f);          // 문
        CubeM(Pane(2), x + shopW / 2 - 0.65f, 1.45f, front + 0.15f, 0.6f, 1.2f, 0.02f);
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
                CubeM(lit ? Pane(winR.Next(3)) : Dark, wx, y, front + 0.1f, 1.1f, 1.2f, 0.03f);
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
                    CubeM(lit ? Pane(winR.Next(3)) : Dark, sx + sideWindows * 0.04f, y, wz, 0.03f, 1.1f, 0.9f);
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
        // 차도는 Roads() 가 깐다. 여기는 가운데 노란 점선 + 횡단보도
        for (float x = 20; x < 56; x += 3f) if (Mathf.Abs(x - 41) > 2) Cube(0xF2B132, x, 0.03f - GroundDrop, -7.1f, 1.5f, 0.01f, 0.14f);
        for (float z = -11.2f; z < -3f; z += 0.9f) { var b = Box2(14.5f, z - 0.25f, 17.1f, z + 0.25f); Ground(Hex(0xE8E6E0, 0.45f), b, 0.032f, 1); Mark(TownPlan.Kind.Mark, b); }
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

    // ================= 동네 꾸미기 =================
    // 좌표는 웹 좌표 (x, z: 남쪽이 +). 구역 하나를 Area(...) 로 묶어 만들고, 재료별로 합친 메시를 Assets/Art/Town/<구역>.asset 에 담는다.
    // 충돌체는 따로 남긴다. 지도에 나올 것은 plan 에 적는다 (TownPlan → TownMap).
    static TownPlan plan;
    static TownMood mood;
    static readonly Dictionary<string, float> litKeep = new();   // 저녁에 켜지는 재료 이름 → 낮에 남는 밝기

    static Vector2 V(float x, float z) => new(x, -z);

    static void Area(string name, System.Action build)
    {
        var old = root;
        var g = new GameObject(name).transform;
        g.SetParent(old, false);
        root = g;
        glow.Clear();
        build();
        GlowMesh();
        Bake(g, name);
        root = old;
    }

    /// <summary>자리와 방향을 정하고 그 안에서는 (0, 0) 을 기준으로 만든다. rot 0 = 앞이 남쪽(웹 +z), 90 = 앞이 동쪽</summary>
    static void At(float x, float z, float rot, System.Action build)
    {
        var old = root;
        var g = new GameObject("Part").transform;
        g.SetParent(old, false);
        g.localPosition = P(x, z);
        g.localRotation = Quaternion.Euler(0, -rot, 0);
        root = g;
        build();
        root = old;
    }

    static void Mark(TownPlan.Kind kind, params Vector2[] pts) => plan.shapes.Add(new TownPlan.Shape { kind = kind, points = pts });
    static void MarkBox(TownPlan.Kind kind, float x, float z, float w, float d)
    {
        Vector2 C(float a, float b) { var p = root.TransformPoint(P(x + a * w / 2, z + b * d / 2)); return new Vector2(p.x, p.z); }
        Mark(kind, C(-1, -1), C(1, -1), C(1, 1), C(-1, 1));
    }

    // ---------- 메시 ----------
    static GameObject Put(Mesh mesh, Material mat, bool shadow = true, string name = "Mesh")
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    /// <summary>꼭짓점을 둥글린 여러모꼴. 값은 웹 (x, z), 돌려주는 점은 월드 (x, z)</summary>
    static Vector2[] Rounded(float r, params float[] xz)
    {
        int n = xz.Length / 2;
        var o = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            Vector2 G(int k) { k = (k + n) % n; return V(xz[k * 2], xz[k * 2 + 1]); }
            var b = G(i); var u = (G(i - 1) - b); var v = (G(i + 1) - b);
            float cut = Mathf.Min(r, u.magnitude * 0.45f, v.magnitude * 0.45f);
            if (cut < 0.05f) { o.Add(b); continue; }
            var p = b + u.normalized * cut; var q = b + v.normalized * cut;
            int steps = Mathf.Max(3, Mathf.RoundToInt(cut * 2.5f));
            for (int k = 0; k <= steps; k++) { float t = k / (float)steps; o.Add(Vector2.Lerp(Vector2.Lerp(p, b, t), Vector2.Lerp(b, q, t), t)); }
        }
        return o.ToArray();
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    static float Turn(Vector2[] p) { float s = 0; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) s += Cross(p[j], p[i]); return s; }

    /// <summary>평평한 여러모꼴 바닥 (귀 자르기로 삼각형을 만든다). 텍스처는 월드 자리 / uv 로 이어진다</summary>
    static Mesh Flat(Vector2[] pts, float y, float uv)
    {
        if (Turn(pts) < 0) pts = pts.Reverse().ToArray();
        var idx = Enumerable.Range(0, pts.Length).ToList();
        var tri = new List<int>();
        int guard = 9999;
        while (idx.Count > 2 && guard-- > 0)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                Vector2 a = pts[ia], b = pts[ib], c = pts[ic];
                float area = Cross(b - a, c - b);
                if (area < -1e-6f) continue;
                if (area > 1e-6f)
                {
                    bool inside = false;
                    foreach (int k in idx)
                    {
                        if (k == ia || k == ib || k == ic) continue;
                        var p = pts[k];
                        if (Cross(b - a, p - a) > 1e-6f && Cross(c - b, p - b) > 1e-6f && Cross(a - c, p - c) > 1e-6f) { inside = true; break; }
                    }
                    if (inside) continue;
                    tri.Add(ia); tri.Add(ic); tri.Add(ib);   // 위에서 볼 때 시계 방향 = 위를 본다
                }
                idx.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) break;
        }
        var m = new Mesh();
        m.SetVertices(pts.Select(p => new Vector3(p.x, y, p.y)).ToList());
        m.SetNormals(pts.Select(_ => Vector3.up).ToList());
        m.SetTangents(pts.Select(_ => new Vector4(1, 0, 0, 1)).ToList());
        m.SetUVs(0, pts.Select(p => p / uv).ToList());
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }

    /// <summary>바닥 한 판. kind 가 있으면 지도에도 그린다</summary>
    /// <summary>바닥 그림(길 · 보도 · 표시)을 이만큼 낮춰 보도 윗면을 걷는 높이 0 에 맞춘다. 이야기에서 바닥에 놓는 카드나 물그림자가 묻히지 않게</summary>
    const float GroundDrop = 0.036f;
    static void Ground(Material mat, Vector2[] pts, float y, float uv, TownPlan.Kind? kind = null)
    {
        if (y < 0.075f) y -= GroundDrop;
        Put(Flat(pts, y, uv), mat, false, "Ground");
        if (kind.HasValue) Mark(kind.Value, pts);
    }

    static Vector2[] Box2(float x0, float z0, float x1, float z1) => new[] { V(x0, z0), V(x1, z0), V(x1, z1), V(x0, z1) };

    /// <summary>둘레를 따라 낮은 턱 (연석 · 화단 테두리). 안쪽으로 w 만큼</summary>
    static void Rim(Material mat, Vector2[] pts, float w, float h, float y0 = 0, bool closed = true)
    {
        if (h < 0.075f) h -= GroundDrop;
        if (y0 < 0.075f) y0 -= GroundDrop;
        if (closed && Turn(pts) < 0) pts = pts.Reverse().ToArray();
        int n = pts.Length;
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var ts = new List<int>();
        Vector2 Nor(int i)
        {
            var a = closed ? pts[(i + n - 1) % n] : pts[Mathf.Max(0, i - 1)]; var b = pts[i]; var c = closed ? pts[(i + 1) % n] : pts[Mathf.Min(n - 1, i + 1)];
            var u = (b - a).sqrMagnitude > 1e-8f ? (b - a).normalized : (c - b).normalized; var v = (c - b).sqrMagnitude > 1e-8f ? (c - b).normalized : u;
            var q = new Vector2(-(u + v).y, (u + v).x).normalized;
            return q / Mathf.Max(0.5f, Vector2.Dot(q, new Vector2(-u.y, u.x)));
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int k = vs.Count; var nn = Vector3.Cross(b - a, d - a).normalized;
            vs.AddRange(new[] { a, b, c, d }); for (int i = 0; i < 4; i++) ns.Add(nn);
            ts.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            if ((pts[j] - pts[i]).sqrMagnitude < 1e-6f) continue;
            Vector2 oi = pts[i], oj = pts[j], ii = oi + Nor(i) * w, ij = oj + Nor(j) * w;
            Vector3 U(Vector2 p, float y) => new(p.x, y, p.y);
            Quad(U(oi, y0), U(oi, h), U(oj, h), U(oj, y0));
            Quad(U(oi, h), U(ii, h), U(ij, h), U(oj, h));
            Quad(U(ij, y0), U(ij, h), U(ii, h), U(ii, y0));
        }
        var m = new Mesh { indexFormat = IndexFormat.UInt32 };
        m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(ts, 0); m.RecalculateBounds();
        // 바깥 면이 뒤집혔으면(열린 선) 양쪽을 다 만들 필요는 없다: 안쪽 면이 대신 보인다
        Put(m, mat, false, "Rim");
    }

    /// <summary>길 모양 띠 (꺾이는 선을 따라)</summary>
    static Vector2[] Ribbon(float w, params float[] xz)
    {
        var line = Curve(xz);
        var l = new List<Vector2>(); var r = new List<Vector2>();
        for (int i = 0; i < line.Count; i++)
        {
            var d = (line[Mathf.Min(line.Count - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;
            var n = new Vector2(-d.y, d.x) * w / 2;
            l.Add(line[i] + n); r.Add(line[i] - n);
        }
        r.Reverse(); l.AddRange(r);
        return l.ToArray();
    }

    static List<Vector2> Curve(float[] xz)
    {
        int n = xz.Length / 2;
        Vector2 G(int k) { k = Mathf.Clamp(k, 0, n - 1); return V(xz[k * 2], xz[k * 2 + 1]); }
        var o = new List<Vector2>();
        for (int i = 0; i < n - 1; i++)
            for (int k = 0; k < 6; k++)
            {
                float t = k / 6f; Vector2 a = G(i - 1), b = G(i), c = G(i + 1), d = G(i + 2);
                o.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t));
            }
        o.Add(G(n - 1));
        return o;
    }

    /// <summary>모난 공 (나뭇잎 · 돌 · 덤불). 면마다 법선이 따로라 종이접기처럼 보인다</summary>
    static readonly Dictionary<int, Mesh> rocks = new();
    static Mesh Rock(int seed, float rough)
    {
        int key = seed * 100 + Mathf.RoundToInt(rough * 50);
        if (rocks.TryGetValue(key, out var m) && m) return m;
        float t = (1 + Mathf.Sqrt(5)) / 2;
        var p = new List<Vector3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
        for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
        int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        var mid = new Dictionary<(int, int), int>(); var g = new List<int>();
        int M(int a, int b) { var k = a < b ? (a, b) : (b, a); if (mid.TryGetValue(k, out int v)) return v; p.Add(((p[a] + p[b]) / 2).normalized); return mid[k] = p.Count - 1; }
        for (int i = 0; i < f.Length; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = M(a, b), bc = M(b, c), ca = M(c, a); g.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
        var q = p.Select((v, i) => v * (1 + (Hash(i, seed, 77) - 0.5f) * 2 * rough)).ToArray();
        var vs = new List<Vector3>(); var ns = new List<Vector3>();
        for (int i = 0; i < g.Count; i += 3) { Vector3 a = q[g[i]], b = q[g[i + 1]], c = q[g[i + 2]]; var n = Vector3.Cross(b - a, c - a).normalized; vs.AddRange(new[] { a, b, c }); ns.AddRange(new[] { n, n, n }); }
        m = new Mesh(); m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(Enumerable.Range(0, vs.Count).ToArray(), 0); m.RecalculateBounds();
        return rocks[key] = m;
    }

    static GameObject Blob(Material mat, float x, float y, float z, float sx, float sy, float sz, int seed, float rough = 0.13f)
    {
        var go = Put(Rock(seed % 7, rough), mat, true, "Blob");
        go.transform.localPosition = P(x, z, y);
        go.transform.localScale = new Vector3(sx, sy, sz);
        go.transform.localRotation = Quaternion.Euler(0, seed * 47 % 360, 0);
        return go;
    }

    /// <summary>세모 지붕 (마루가 x 방향)</summary>
    static GameObject Gable(Material mat, float x, float y, float z, float w, float h, float d)
    {
        Vector3 a = new(-w / 2, 0, -d / 2), b = new(w / 2, 0, -d / 2), c = new(w / 2, 0, d / 2), e = new(-w / 2, 0, d / 2), r0 = new(-w / 2, h, 0), r1 = new(w / 2, h, 0);
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var ts = new List<int>();
        void F(params Vector3[] q) { int k = vs.Count; var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized; foreach (var v in q) { vs.Add(v); ns.Add(n); } for (int i = 2; i < q.Length; i++) ts.AddRange(new[] { k, k + i - 1, k + i }); }
        F(a, r0, r1, b); F(c, r1, r0, e); F(e, r0, a); F(b, r1, c); F(a, b, c, e);
        var m = new Mesh(); m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(ts, 0); m.RecalculateBounds();
        var go = Put(m, mat, true, "Roof");
        go.transform.localPosition = P(x, z, y);
        return go;
    }

    // ---------- 바닥에 비친 불빛 ----------
    static readonly List<(Vector3 at, Color c, float rx, float rz, float height, bool streak)> glow = new();
    /// <summary>바닥에 번진 빛. 크기는 반지름 (m)</summary>
    static void Pool(float x, float z, int color, float power, float rx, float rz = 0)
    {
        var p = root.TransformPoint(P(x, z));
        bool side = Mathf.Abs(Mathf.Sin(root.eulerAngles.y * Mathf.Deg2Rad)) > 0.7f;
        if (rz <= 0) rz = rx;
        glow.Add((p, (Color)Palette.Hex(color).linear * power * 1.9f, side ? rz : rx, side ? rx : rz, 0, false));
    }
    /// <summary>젖은 바닥에 길게 비친 등</summary>
    static void Streak(float x, float z, int color, float power, float height) => glow.Add((root.TransformPoint(P(x, z)), (Color)Palette.Hex(color).linear * power * 1.25f, 0, 0, height, true));

    static void GlowMesh()
    {
        if (glow.Count == 0) return;
        var vs = new List<Vector3>(); var cs = new List<Color>(); var uv = new List<Vector2>(); var lamp = new List<Vector4>(); var ts = new List<int>();
        foreach (var (at, c, rx, rz, height, streak) in glow)
        {
            int k = vs.Count;
            foreach (var (u, v) in new[] { (-1f, 0f), (1f, 0f), (1f, 1f), (-1f, 1f) })
            {
                vs.Add(streak ? new Vector3(at.x, 0.062f - GroundDrop, at.z) : new Vector3(at.x + u * rx, 0.058f - GroundDrop, at.z + (v * 2 - 1) * rz));
                uv.Add(streak ? new Vector2(u, v) : new Vector2(u, v * 2 - 1));
                cs.Add(c);
                lamp.Add(new Vector4(at.x, at.z, height, streak ? 1 : 0));
            }
            ts.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        var m = new Mesh { name = "Glow" };
        m.SetVertices(vs); m.SetColors(cs); m.SetUVs(0, uv); m.SetUVs(1, lamp); m.SetTriangles(ts, 0);
        m.RecalculateBounds();
        var b = m.bounds; b.Expand(new Vector3(40, 1, 40)); m.bounds = b;   // 줄기 빛은 꼭짓점이 옮겨 간다
        const string path = MatDir + "/TownGlow.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Life/TownGlow")), path);
        var go = Put(m, mat, false, "Ground Glow");
        go.GetComponent<MeshRenderer>().receiveShadows = false;
    }

    // ---------- 합치기 ----------
    /// <summary>구역 안의 꾸밈을 재료와 30 m 칸마다 한 메시로 합친다. 충돌체 · 자리 · 조명 · 글자는 남긴다</summary>
    static void Bake(Transform g, string name)
    {
        const string dir = "Assets/Art/Town";
        if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Art", "Town");
        string path = $"{dir}/{name}.asset";
        var file = AssetDatabase.LoadAssetAtPath<TownMeshes>(path);
        if (!file) { file = ScriptableObject.CreateInstance<TownMeshes>(); AssetDatabase.CreateAsset(file, path); }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh) Object.DestroyImmediate(o, true);

        var groups = new Dictionary<(Material, ShadowCastingMode, int, int), List<MeshFilter>>();
        foreach (var f in g.GetComponentsInChildren<MeshFilter>())
        {
            var r = f.GetComponent<MeshRenderer>();
            if (!r || !f.sharedMesh || r.GetComponentInParent<LifeSpot>() || r.GetComponent<LifeTierObject>() || r.GetComponentInParent<LifeHoop>() || r.GetComponentInParent<LifeProp>()) continue;
            var c = r.bounds.center;
            bool wide = r.bounds.size.x > 30 || r.bounds.size.z > 30;
            var key = (r.sharedMaterial, r.shadowCastingMode, wide ? 99 : Mathf.FloorToInt((c.x + 60) / 30), wide ? 99 : Mathf.FloorToInt((c.z + 60) / 30));
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = new();
            l.Add(f);
        }
        var made = groups.Values.SelectMany(l => l).Select(f => f.sharedMesh).Distinct().Where(m => !AssetDatabase.Contains(m) && !EditorUtility.IsPersistent(m) && !rocks.ContainsValue(m)).ToList();
        int n = 0;
        foreach (var ((mat, shadow, cx, cz), list) in groups.Select(k => (k.Key, k.Value)))
        {
            var sum = new Mesh { indexFormat = IndexFormat.UInt32 };
            sum.CombineMeshes(list.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray(), true, true);
            // 필요한 것만 새 메시에 옮긴다: 무늬 없는 재료는 자리와 법선만
            bool isGlow = mat.shader.name.Contains("TownGlow");
            var mesh = new Mesh { name = $"{name} {mat.name} {n++}", indexFormat = sum.vertexCount < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            mesh.SetVertices(sum.vertices);
            if (isGlow) { var lamp = new List<Vector4>(); sum.GetUVs(1, lamp); mesh.SetColors(sum.colors); mesh.SetUVs(0, sum.uv); mesh.SetUVs(1, lamp); }
            else
            {
                mesh.SetNormals(sum.normals);
                if (mat.GetTexture("_BaseMap")) { mesh.SetUVs(0, sum.uv); mesh.SetTangents(sum.tangents); }
            }
            mesh.SetTriangles(sum.triangles, 0);
            mesh.RecalculateBounds();
            if (isGlow) { var b = mesh.bounds; b.Expand(new Vector3(40, 1, 40)); mesh.bounds = b; }
            Object.DestroyImmediate(sum);
            AssetDatabase.AddObjectToAsset(mesh, file);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(g, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadow;
            foreach (var f in list) { var h = f.gameObject; Object.DestroyImmediate(h.GetComponent<MeshRenderer>()); Object.DestroyImmediate(f); }
        }
        foreach (var m in made) Object.DestroyImmediate(m);   // 합치고 남은 임시 메시
        // 빈 껍데기 치우기
        foreach (var t in g.GetComponentsInChildren<Transform>().Reverse().ToList())
            if (t && t != g && t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
        EditorUtility.SetDirty(file);
    }

    // ---------- 바닥 재료 ----------
    static Texture2D texTile, texTileN, texGrass, texStone, texBrick, texBrickN;
    static void TownTextures()
    {
        // 큰 사각 보도블록 (한 장 = 4 m, 블록 1 m): 따뜻한 회색, 블록마다 조금씩 다르고 줄눈은 가늘다
        const int N = 512, cell = N / 4;
        float J(int x, int y) { int lx = x % cell, ly = y % cell; return Mathf.Clamp01(Mathf.Min(Mathf.Min(lx, cell - 1 - lx), Mathf.Min(ly, cell - 1 - ly)) / 3f); }
        texTile = SaveTex("tiles_warm", N, N, (x, y) =>
        {
            float u = x / (float)N, v = y / (float)N, tv = Hash(x / cell, y / cell, 5) * 0.07f - 0.035f, n = Fbm(u, v, 12, 17, 3) * 0.05f;
            var c = Color.Lerp(new Color(0.27f, 0.24f, 0.25f), new Color(0.56f + tv + n, 0.49f + tv + n, 0.46f + tv + n), J(x, y));
            float wet = SS(0.60f, 0.70f, Fbm(u, v, 2, 23));
            c *= 1 - wet * 0.06f;
            c.a = Mathf.Lerp(0.56f + n, 0.67f, wet);
            return c;
        });
        texTileN = NormalFrom("tiles_warm_n", N, (x, y) => J(x, y) + Hash(x, y, 6) * 0.05f, 1.6f);
        // 풀밭 (한 장 = 8 m)
        texGrass = SaveTex("grass_soft", N, N, (x, y) =>
        {
            float u = x / (float)N, v = y / (float)N, a = Fbm(u, v, 4, 31, 3), b = Fbm(u, v, 40, 37, 2), blade = Hash(x, y / 3, 12) * 0.05f;
            var c = Color.Lerp(new Color(0.15f, 0.31f, 0.12f), new Color(0.27f, 0.46f, 0.17f), Mathf.Clamp01(a * 0.8f + b * 0.35f - 0.1f));
            c += new Color(blade, blade * 1.2f, blade * 0.5f);
            c.a = 0.12f;
            return c;
        });
        // 공원 돌길 (한 장 = 4 m): 제각각인 납작돌. 가장 가까운 점과 둘째로 가까운 점의 차이가 틈
        const int K = 7;
        texStone = SaveTex("stone_path", N, N, (x, y) =>
        {
            float u = x / (float)N * K, v = y / (float)N * K, d1 = 9, d2 = 9; int id = 0;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
            {
                int cx = Mathf.FloorToInt(u) + i, cy = Mathf.FloorToInt(v) + j, wx = (cx + K) % K, wy = (cy + K) % K;
                float dx = cx + 0.15f + 0.7f * Hash(wx, wy, 51) - u, dy = cy + 0.15f + 0.7f * Hash(wx, wy, 52) - v, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < d1) { d2 = d1; d1 = d; id = wx * 31 + wy; } else if (d < d2) d2 = d;
            }
            float t = Hash(id, 3, 53) * 0.12f, k = SS(0.05f, 0.13f, d2 - d1), n = Fbm(x / (float)N, y / (float)N, 24, 55, 2) * 0.06f;
            var c = Color.Lerp(new Color(0.20f, 0.24f, 0.15f), new Color(0.50f + t + n, 0.47f + t + n, 0.42f + t + n), k);
            c.a = Mathf.Lerp(0.15f, 0.45f, k);
            return c;
        });
        // 벽돌 (한 장 = 1.6 m x 1.6 m, 여덟 줄)
        const int R = 256;
        float Bj(int x, int y) { int h = R / 8, w = R / 4, row = y / h, xx = (x + row % 2 * w / 2) % R, lx = xx % w, ly = y % h; return Mathf.Clamp01(Mathf.Min(Mathf.Min(lx, w - 1 - lx), Mathf.Min(ly, h - 1 - ly)) / 2f); }
        texBrick = SaveTex("brick_warm", R, R, (x, y) =>
        {
            int h = R / 8, w = R / 4, row = y / h, xx = (x + row % 2 * w / 2) % R;
            float t = Hash(xx / w, row, 61) * 0.14f, n = Hash(x, y, 62) * 0.04f;
            var c = Color.Lerp(new Color(0.42f, 0.36f, 0.33f), new Color(0.50f + t + n, 0.25f + t * 0.6f + n, 0.19f + t * 0.5f + n), Bj(x, y));
            c.a = 0.2f;
            return c;
        });
        texBrickN = NormalFrom("brick_warm_n", R, Bj, 1.4f);
    }
    static Material Tile => TexMat("TownTile", texTile, texTileN, Vector2.one);
    static Material Asphalt => TexMat("TownAsphalt", texAsphalt, texAsphaltN, Vector2.one);
    static Material Grass => TexMat("TownGrass", texGrass, null, Vector2.one);
    static Material Stone => TexMat("TownStone", texStone, null, Vector2.one);
    static Material Brick => TexMat("TownBrick", texBrick, texBrickN, Vector2.one);
    const int CurbColor = 0xB3A9A2;

    // ---------- 저녁에 켜지는 재료 ----------
    static Material Lit(string name, int baseColor, int glowColor, float power, float keep, float smooth = 0.6f)
    {
        var m = M(name, Palette.Hex(baseColor), smooth, 1);
        m.SetColor("_EmissionColor", (Color)Palette.Hex(glowColor).linear * power);
        litKeep[name] = keep;
        return m;
    }
    /// <summary>창문 유리: 낮에는 푸른 유리, 저녁에는 주황 불빛 (밝기 세 가지)</summary>
    static Material Pane(int i) => Lit("WindowLit" + i, 0x6F8FA8, i == 1 ? 0xFFBE62 : i == 2 ? 0xFFD28A : 0xFFAE50, i == 2 ? 2.2f : 1.7f, 0.02f, 0.8f);
    static Material Dark => M("WindowDark", Palette.Hex(0x3C4C62), 0.85f);
    static Material LampGlass => Lit("LampGlass", 0xFFE2B0, 0xFFB45A, 5.5f, 0.06f);

    static GameObject CubeM(Material m, float x, float y, float z, float w, float h, float d, bool solid = false, float rotY = 0)
    {
        var go = Cube(0xFFFFFF, x, y, z, w, h, d, solid, 0, null, rotY);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>벽돌 상자: 무늬가 늘어나지 않게 면마다 크기에 맞춘 메시</summary>
    static void BrickBox(Material mat, float x, float y, float z, float w, float h, float d, bool solid = true, float unit = 1.6f)
    {
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var tg = new List<Vector4>(); var ts = new List<int>();
        void F(Vector3 n, Vector3 r, Vector3 u, float rw, float uh, float dd)
        {
            int k = vs.Count;
            foreach (var (a, b) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) }) { vs.Add(n * dd / 2 + r * a * rw / 2 + u * b * uh / 2); ns.Add(n); tg.Add(new Vector4(r.x, r.y, r.z, -1)); us.Add(new Vector2((a + 1) * rw / 2, (b + 1) * uh / 2) / unit); }
            ts.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        F(Vector3.back, Vector3.right, Vector3.up, w, h, d); F(Vector3.forward, Vector3.left, Vector3.up, w, h, d);
        F(Vector3.right, Vector3.forward, Vector3.up, d, h, w); F(Vector3.left, Vector3.back, Vector3.up, d, h, w); F(Vector3.up, Vector3.right, Vector3.forward, w, d, h);
        var m = new Mesh(); m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); m.SetTangents(tg); m.SetTriangles(ts, 0); m.RecalculateBounds();
        var go = Put(m, mat, true, "Brick");
        go.transform.localPosition = P(x, z, y);
        if (solid) go.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
    }

    // ---------- 소품 ----------
    static readonly int[] Leaves = { 0x2F6B34, 0x3B7D3A, 0x4B9140 };
    /// <summary>모난 잎 뭉치를 쌓은 나무. style 0 둥근 나무, 1 키 큰 나무, 2 꽃나무</summary>
    static void Tree2(float x, float z, float s = 1, int seed = 0, int style = 0)
    {
        Cyl(style == 2 ? 0x6B4A3E : 0x7A4E33, x, 0.95f * s, z, 0.2f * s, 1.9f * s);
        foreach (float a in new[] { -1f, 1f }) { var b = Cube(0x7A4E33, x + a * 0.35f * s, 1.75f * s, z, 0.14f * s, 0.95f * s, 0.14f * s); b.transform.localRotation = Quaternion.Euler(0, seed * 40, -a * 42); b.GetComponent<Renderer>().sharedMaterial = Fade(0x7A4E33); }
        var hit = Thin(new GameObject("Trunk")); hit.transform.SetParent(root, false); hit.transform.localPosition = P(x, z, 1);
        var cap = hit.AddComponent<CapsuleCollider>(); cap.radius = 0.26f * s; cap.height = 2;
        int C(int i) => style == 2 ? new[] { 0xE88FB0, 0xF2A9C4, 0xD9789C }[i % 3] : Leaves[(i + seed) % 3];
        float top = style == 1 ? 1.35f : 1, wide = style == 1 ? 0.82f : 1;
        var blobs = new[] { (0f, 2.55f, 0f, 1.25f), (-0.85f, 2.25f, 0.15f, 0.85f), (0.85f, 2.35f, -0.1f, 0.9f), (0.1f, 2.3f, 0.8f, 0.82f), (-0.1f, 2.4f, -0.8f, 0.82f), (0.15f, 3.35f, 0.05f, 0.9f) };
        for (int i = 0; i < blobs.Length; i++)
        {
            var (bx, by, bz, r) = blobs[i];
            float j = (Hash(seed, i, 71) - 0.5f) * 0.3f;
            Blob(Fade(C(i), 0.08f), x + (bx + j) * s * wide, by * top * s, z + (bz - j) * s * wide, r * s * wide, r * 0.88f * s * top, r * s * wide, seed + i);
        }
        plan.shapes.Add(new TownPlan.Shape { kind = TownPlan.Kind.Tree, points = new[] { new Vector2(root.TransformPoint(P(x, z)).x, root.TransformPoint(P(x, z)).z) }, radius = 1.3f * s * wide });
    }

    static void Bush(float x, float z, float s = 1, int seed = 0, int color = 0)
    {
        for (int i = 0; i < 3; i++) Blob(Hex(Leaves[(i + seed) % 3], 0.08f), x + (i - 1) * 0.38f * s, 0.34f * s, z + (Hash(seed, i, 72) - 0.5f) * 0.3f * s, 0.5f * s, 0.46f * s, 0.48f * s, seed + i);
        if (color != 0) for (int i = 0; i < 14; i++)
        {
            float a = i * 2.4f + seed, u = 0.25f + 0.7f * Hash(seed, i, 74), q = Mathf.Sqrt(1 - u * u);
            Cube(i % 4 == 0 ? 0xFFF3E6 : color, x + Mathf.Cos(a) * q * 0.8f * s, 0.34f * s + u * 0.45f * s, z + Mathf.Sin(a) * q * 0.52f * s, 0.15f * s, 0.15f * s, 0.15f * s, false, 0, null, i * 40);
        }
    }

    /// <summary>네모나게 다듬은 울타리 나무</summary>
    static void Hedge(float x0, float z0, float x1, float z1, float h = 0.8f)
    {
        float len = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0)); bool ew = Mathf.Abs(x1 - x0) > Mathf.Abs(z1 - z0);
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.2f));
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n, k = Hash(i, (int)(x0 + z0), 73) * 0.1f;
            Cube(Leaves[i % 2], Mathf.Lerp(x0, x1, t), (h + k) / 2, Mathf.Lerp(z0, z1, t), ew ? len / n + 0.02f : 0.62f + k, h + k, ew ? 0.62f + k : len / n + 0.02f);
        }
        Block((x0 + x1) / 2, (z0 + z1) / 2, ew ? len : 0.6f, ew ? 0.6f : len, 1);
    }

    /// <summary>꽃 화단: 나무 상자에 잎과 튤립</summary>
    static void Planter(float x, float z, float w, float d, int seed, bool solid = true)
    {
        Cube(0x6E4630, x, 0.2f, z, w, 0.4f, d, solid);
        Cube(0x875A3E, x, 0.4f, z, w + 0.08f, 0.07f, d + 0.08f);
        Cube(0x3A2A20, x, 0.42f, z, w - 0.16f, 0.06f, d - 0.16f);
        int[] cols = { 0xF06A93, 0xFFC93C, 0xFFF3E6, 0xFF8FB4, 0xE8503A };
        int nx = Mathf.Max(1, Mathf.RoundToInt(w / 0.3f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.34f));
        for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++)
        {
            float px = x - w / 2 + (i + 0.5f) * w / nx + (Hash(i, k, seed) - 0.5f) * 0.1f, pz = z - d / 2 + (k + 0.5f) * d / nz + (Hash(k, i, seed + 1) - 0.5f) * 0.1f, h = 0.58f + Hash(i, k, seed + 2) * 0.16f;
            if ((i + k) % 2 == 0) Cube(Leaves[(i + k) / 2 % 3], px, 0.52f, pz, 0.2f, 0.2f, 0.06f, false, 0, null, Hash(i, k, seed + 3) * 180);
            Cube(0x3B7D3A, px, h / 2 + 0.2f, pz, 0.03f, h - 0.3f, 0.03f);
            Cube(cols[(int)(Hash(i, k, seed + 4) * 4.99f)], px, h + 0.05f, pz, 0.13f, 0.15f, 0.13f, false, 0, null, Hash(i, k, seed + 5) * 90);
        }
    }

    static void Bench2(float x, float z, float rot, bool back = true)
    {
        At(x, z, rot, () =>
        {
            foreach (float o in new[] { -0.17f, 0.02f, 0.21f }) Cube(0xA9663A, 0, 0.47f, o, 2.0f, 0.06f, 0.16f);
            if (back) foreach (float y in new[] { 0.72f, 0.92f }) Cube(0xA9663A, 0, y, -0.29f, 2.0f, 0.15f, 0.05f);
            foreach (float o in new[] { -0.8f, 0.8f }) { Cube(0x23262E, o, 0.22f, 0.02f, 0.09f, 0.44f, 0.46f); if (back) Cube(0x23262E, o, 0.7f, -0.33f, 0.07f, 0.6f, 0.05f); }
            var hit = new GameObject("Bench Block"); hit.transform.SetParent(root, false); hit.transform.localPosition = new Vector3(0, 0.25f, 0); hit.AddComponent<BoxCollider>().size = new Vector3(2, 0.5f, 0.55f);
        });
    }

    /// <summary>광장 · 공원 · 집 앞의 등불: 까만 기둥 위 네모난 등. banner 면 주황 깃발</summary>
    static void Lantern(float x, float z, float h = 3.2f, bool banner = false, int tier = 0, float power = 7)
    {
        int iron = 0x1E2128;
        Cube(iron, x, 0.12f, z, 0.42f, 0.24f, 0.42f);
        Cyl(iron, x, h / 2, z, 0.07f, h, true);
        Cube(iron, x, h + 0.02f, z, 0.34f, 0.06f, 0.34f);
        CubeM(LampGlass, x, h + 0.27f, z, 0.3f, 0.44f, 0.3f);
        foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Cube(iron, x + a * 0.16f, h + 0.27f, z + b * 0.16f, 0.04f, 0.46f, 0.04f);
        Cube(iron, x, h + 0.53f, z, 0.46f, 0.07f, 0.46f);
        Cube(iron, x, h + 0.62f, z, 0.2f, 0.12f, 0.2f);
        if (banner)
        {
            Cube(iron, x + 0.38f, h - 0.35f, z, 0.7f, 0.04f, 0.04f);
            Cube(0x2A2F55, x + 0.42f, h - 1.0f, z, 0.52f, 1.25f, 0.03f);
            var s = Cube(0xFF7A26, x + 0.42f, h - 1.0f, z, 0.17f, 1.0f, 0.036f); s.transform.localRotation = Quaternion.Euler(0, 0, -24);
        }
        TierLight("Lantern Light", LightType.Point, x, h + 0.1f, z, 0xFF9A48, 11, power, tier);
        Pool(x, z, 0xFF8A3A, 0.34f, 3.4f);
        Streak(x, z, 0xFF9440, 0.9f, h + 0.25f);
    }

    /// <summary>찻길 가로등: 길 쪽으로 팔을 뻗는다. rot 0 = 남쪽으로</summary>
    static void StreetLamp(float x, float z, float rot, int tier = 0)
    {
        At(x, z, rot, () =>
        {
            Cube(0x262A33, 0, 0.15f, 0, 0.34f, 0.3f, 0.34f);
            Cyl(0x262A33, 0, 2.5f, 0, 0.08f, 5f, true);
            Cube(0x262A33, 0, 4.95f, 0.6f, 0.1f, 0.1f, 1.3f);
            Cube(0x262A33, 0, 4.95f, 1.3f, 0.42f, 0.14f, 0.7f);
            CubeM(LampGlass, 0, 4.86f, 1.3f, 0.34f, 0.06f, 0.6f);
            TierLight("Street Lamp", LightType.Spot, 0, 4.8f, 1.3f, 0xFF9038, 14, 26, tier, Quaternion.Euler(90, 0, 0), 125, 50);
            Pool(0, 1.3f, 0xFF8430, 0.42f, 4.2f);
            Streak(0, 1.3f, 0xFF8C38, 1.25f, 4.8f);
        });
    }

    static void Window2(float x, float y, float z, float w, float h, int seed, float litRate = 0.72f, int frame = 0x23262F)
    {
        Cube(frame, x, y, z + 0.03f, w + 0.18f, h + 0.18f, 0.08f);
        bool lit = Hash(seed, 1, 81) < litRate;
        CubeM(lit ? Pane(seed % 3) : Dark, x, y, z + 0.075f, w, h, 0.03f);
        Cube(frame, x, y, z + 0.1f, 0.06f, h, 0.03f);
        Cube(frame, x, y + h * 0.12f, z + 0.1f, w, 0.05f, 0.03f);
        Cube(0xA59C98, x, y - h / 2 - 0.12f, z + 0.1f, w + 0.3f, 0.08f, 0.22f);
    }

    /// <summary>이웃집. (x, z) 가운데, rot 0 = 현관이 남쪽. roof 0 평지붕, 1 세모 지붕</summary>
    static void House2(float x, float z, float w, float d, int floors, int wall, int seed, float rot = 0, int roof = 0, bool door = true, bool brick = false, bool solid = true)
    {
        At(x, z, rot, () =>
        {
            float H = floors * 2.7f + 0.3f, f = d / 2;
            if (brick) BrickBox(Brick, 0, H / 2, 0, w, H, d, solid); else Cube(wall, 0, H / 2, 0, w, H, d, solid);
            Cube(0x4A4648, 0, 0.2f, 0, w + 0.12f, 0.4f, d + 0.12f);
            MarkBox(TownPlan.Kind.House, 0, 0, w, d);
            int trim = Darker(wall);
            for (int k = 1; k < floors; k++) Cube(trim, 0, k * 2.7f + 0.15f, 0, w + 0.1f, 0.14f, d + 0.1f);
            if (roof == 1)
            {
                Gable(Hex(seed % 2 == 0 ? 0x8A4A38 : 0x3F4A66, 0.2f), 0, H, 0, w + 0.9f, 1.9f, d + 0.9f);
                Cube(0x6B4A40, w * 0.25f, H + 1.5f, -d * 0.15f, 0.6f, 1.6f, 0.6f);
            }
            else
            {
                foreach (float s in new[] { -1f, 1f }) { Cube(trim, s * w / 2, H + 0.25f, 0, 0.25f, 0.5f, d + 0.25f); Cube(trim, 0, H + 0.25f, s * d / 2, w + 0.25f, 0.5f, 0.25f); }
                Cube(0x2B303C, 0, H + 0.03f, 0, w - 0.2f, 0.06f, d - 0.2f);
                Cube(0xB9BDC4, w * 0.22f, H + 0.42f, 0.2f, 1.1f, 0.7f, 0.8f); Cube(0x5A606B, w * 0.22f, H + 0.44f, 0.61f, 0.8f, 0.5f, 0.02f);
                if (seed % 3 == 0) { Cyl(0xD19A32, -w * 0.25f, H + 1.15f, -d * 0.15f, 0.65f, 1.2f); Cyl(0xA87622, -w * 0.25f, H + 1.8f, -d * 0.15f, 0.7f, 0.1f); Cube(0x3A3F48, -w * 0.25f, H + 0.3f, -d * 0.15f, 1f, 0.5f, 1f); }
                else if (seed % 3 == 1) Cube(wall, -w * 0.22f, H + 1.0f, -d * 0.12f, 2.0f, 2.0f, 2.0f);
            }
            float dx = seed % 2 == 0 ? -w * 0.26f : w * 0.26f;
            for (int k = 0; k < floors; k++)
            {
                float y = k * 2.7f + 1.65f;
                int n = Mathf.Max(2, Mathf.RoundToInt(w / 2.6f));
                for (int i = 0; i < n; i++)
                {
                    float wx = -w / 2 + (i + 0.5f) * w / n;
                    if (k == 0 && door && Mathf.Abs(wx - dx) < 1.25f) continue;
                    Window2(wx, y, f, 1.25f, 1.15f, seed * 7 + k * 13 + i);
                    if (k == 0 && Hash(seed * 7 + i, 1, 81) < 0.72f) Pool(wx, f + 1.1f, 0xFF9440, 0.22f, 1.3f, 1.5f);
                    if (k > 0 && i == n - 1 && seed % 2 == 0) { Cube(0x2A2E38, wx, y - 0.45f, f + 0.55f, 1.9f, 0.06f, 0.05f); Cube(0x2A2E38, wx, y - 0.95f, f + 0.3f, 1.9f, 0.1f, 0.6f); for (float q = -0.9f; q <= 0.91f; q += 0.3f) Cube(0x2A2E38, wx + q, y - 0.7f, f + 0.55f, 0.04f, 0.5f, 0.04f); }
                }
                foreach (float s in new[] { -1f, 1f }) At(s * w / 2, -d * 0.12f, s * 90, () => Window2(0, y, 0, 1.1f, 1.05f, seed * 11 + k * 5 + (int)s + 1));
            }
            if (door)
            {
                Cube(0x23262F, dx, 1.2f, f + 0.04f, 1.25f, 2.3f, 0.1f); Cube(new[] { 0x8A4B2E, 0x3E5A74, 0x5C6B45 }[seed % 3], dx, 1.15f, f + 0.09f, 1.0f, 2.1f, 0.06f);
                CubeM(Pane(1), dx, 1.75f, f + 0.13f, 0.5f, 0.45f, 0.02f);
                Cube(trim, dx, 2.55f, f + 0.45f, 1.7f, 0.12f, 0.95f);
                CubeM(LampGlass, dx + 0.85f, 2.05f, f + 0.12f, 0.14f, 0.24f, 0.14f);
                Cube(0x8E8782, dx, 0.07f, f + 0.55f, 1.6f, 0.14f, 1.0f);
                Pool(dx, f + 1.1f, 0xFF9440, 0.3f, 1.5f, 1.6f);
            }
        });
    }

    /// <summary>담장: 벽돌 + 돌 기둥. rail 이면 위에 쇠창살</summary>
    static void GardenWall(float x0, float z0, float x1, float z1, float h = 0.9f, bool rail = false, float step = 3.2f)
    {
        bool ew = Mathf.Abs(x1 - x0) > Mathf.Abs(z1 - z0); float len = ew ? Mathf.Abs(x1 - x0) : Mathf.Abs(z1 - z0), cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
        float tall = rail ? h + 0.85f : h;
        BrickBox(Brick, cx, h / 2, cz, ew ? len : 0.28f, h, ew ? 0.28f : len, false);
        Cube(0xC9BDB2, cx, h + 0.05f, cz, ew ? len : 0.4f, 0.1f, ew ? 0.4f : len);
        int n = Mathf.Max(1, Mathf.RoundToInt(len / step));
        for (int i = 0; i <= n; i++)
        {
            float px = Mathf.Lerp(x0, x1, i / (float)n), pz = Mathf.Lerp(z0, z1, i / (float)n);
            Cube(0xB7ABA2, px, (tall + 0.15f) / 2, pz, 0.5f, tall + 0.15f, 0.5f);
            Cube(0xD6CBBF, px, tall + 0.2f, pz, 0.62f, 0.14f, 0.62f);
        }
        if (rail)
        {
            foreach (float y in new[] { h + 0.22f, h + 0.72f }) Cube(0x1E2128, cx, y, cz, ew ? len : 0.05f, 0.05f, ew ? 0.05f : len);
            int b = Mathf.RoundToInt(len / 0.28f);
            for (int i = 1; i < b; i++) Cube(0x1E2128, Mathf.Lerp(x0, x1, i / (float)b), h + 0.48f, Mathf.Lerp(z0, z1, i / (float)b), 0.035f, 0.75f, 0.035f);
        }
        Block(cx, cz, ew ? len : 0.4f, ew ? 0.4f : len, Mathf.Max(1.2f, tall));
    }

    // ---------- 길 ----------
    static void Crosswalk(float x, float z, float span, float width, bool walkNS)
    {
        int n = Mathf.RoundToInt(span / 0.95f);
        for (int i = 0; i < n; i++)
        {
            float t = -span / 2 + (i + 0.5f) * span / n;
            var b = walkNS ? Box2(x - width / 2, z + t - 0.25f, x + width / 2, z + t + 0.25f) : Box2(x + t - 0.25f, z - width / 2, x + t + 0.25f, z + width / 2);
            Ground(Hex(0xE8E6E0, 0.45f), b, 0.03f, 1);
        }
        var all = walkNS ? Box2(x - width / 2, z - span / 2, x + width / 2, z + span / 2) : Box2(x - span / 2, z - width / 2, x + span / 2, z + width / 2);
        for (int i = 0; i < 4; i++)
        {
            float a = -span / 2 + (i + 0.25f) * span / 4, b = a + span / 8;
            Mark(TownPlan.Kind.Mark, walkNS ? Box2(x - width / 2, z + a, x + width / 2, z + b) : Box2(x + a, z - width / 2, x + b, z + width / 2));
        }
        // 건너기 앞 노란 점자 블록
        foreach (float s in new[] { -1f, 1f })
        {
            float o = s * (span / 2 + 0.75f);
            Ground(Hex(0xD99A2B, 0.3f), walkNS ? Box2(x - width / 2, z + o - 0.3f, x + width / 2, z + o + 0.3f) : Box2(x + o - 0.3f, z - width / 2, x + o + 0.3f, z + width / 2), 0.046f, 1);
        }
    }

    static void Dashes(float x0, float z0, float x1, float z1)
    {
        float len = Mathf.Abs(x1 - x0) + Mathf.Abs(z1 - z0); bool ew = Mathf.Abs(x1 - x0) > 0.1f;
        for (float t = 0.5f; t + 1.5f < len; t += 3f)
        {
            float a = t / len, b = (t + 1.5f) / len;
            Ground(Hex(0xF2A93A, 0.4f), ew ? Box2(Mathf.Lerp(x0, x1, a), z0 - 0.07f, Mathf.Lerp(x0, x1, b), z0 + 0.07f) : Box2(x0 - 0.07f, Mathf.Lerp(z0, z1, a), x0 + 0.07f, Mathf.Lerp(z0, z1, b)), 0.03f, 1);
        }
    }

    static void Walk(Vector2[] pts) { Ground(Tile, pts, 0.035f, 4, TownPlan.Kind.Walk); }
    static void Island(Vector2[] pts) { Walk(pts); Rim(Hex(CurbColor, 0.35f), pts, 0.26f, 0.1f); }

    static readonly float[] PlazaEdge = { -13.7f, -7.1f, 9.8f, -7.1f, 13.4f, -2.1f, 18.3f, -2.1f, 18.3f, 1.8f, 13.5f, 10.4f, 13.5f, 23.2f, -13.7f, 23.2f };

    /// <summary>광장을 둘러싼 찻길, 남쪽 길(우리 동네 ↔ 문화 거리), 북쪽 길, 그리고 둘레의 보도와 횡단보도</summary>
    static void Roads()
    {
        void Road(float x0, float z0, float x1, float z1) => Ground(Asphalt, Box2(x0, z0, x1, z1), 0.012f, 4, TownPlan.Kind.Road);
        Road(-19.3f, -56, -13.7f, 40.4f);       // 서쪽: 학교 옆 ~ 우리 동네
        Road(-13.7f, -12.1f, 72, -2.1f);        // 북쪽 ~ 상점가
        Road(-13.7f, 23.2f, 24, 28.2f);         // 남쪽
        Road(13, -2.1f, 24, 40.4f);             // 동쪽
        Road(-72, 35.4f, 72, 40.4f);            // 우리 동네 ~ 문화 거리
        Road(-72, -56, 72, -48.5f);             // 학교 뒤
        Ground(Grass, Box2(-13.7f, -48.5f, 72, -12.1f), 0.016f, 8);   // 길 위를 덮지 않게 구역마다 풀밭
        Ground(Grass, Box2(-72, -48.5f, -19.3f, 35.4f), 0.006f, 8);
        Ground(Grass, Box2(-72, 40.4f, 72, 62), 0.016f, 8);

        // 둥근 길모퉁이 밑에도 아스팔트
        Ground(Asphalt, Box2(-13.7f, -2.1f, 13, 23.2f), 0.012f, 4); Ground(Asphalt, Box2(-13.7f, 28.2f, 13, 35.4f), 0.012f, 4);
        foreach (var (x, z) in new[] { (-13.7f, -14.1f), (10.1f, -14.1f), (-21.3f, 33.4f) }) Ground(Asphalt, Box2(x, z, x + 2, z + 2), 0.019f, 4);

        Island(Rounded(2.6f, PlazaEdge));
        Island(Rounded(2.2f, -13.7f, 28.2f, 13.5f, 28.2f, 13.5f, 35.4f, -13.7f, 35.4f));
        // 학교 앞마당과 길가 보도
        Island(Rounded(2.0f, -13.7f, -48.5f, -11.9f, -48.5f, -11.9f, -25, 12, -25, 12, -12.1f, -13.7f, -12.1f));
        // 공원 · 우리 동네 쪽 보도 (기역 자)
        Island(Rounded(1.8f, -21.6f, -48.5f, -19.3f, -48.5f, -19.3f, 35.4f, -72, 35.4f, -72, 33.7f, -21.6f, 33.7f));
        // 문화 거리 쪽: 상점가 건너편 · 동쪽 길가 · 남쪽 길가
        Ground(Grass, Rounded(1.5f, 23.6f, -2.1f, 72, -2.1f, 72, 35.4f, 19, 35.4f, 19, 11.6f, 23.6f, 3.2f), 0.022f, 8);
        Island(Rounded(1.5f, 23.6f, -2.1f, 72, -2.1f, 72, 0.3f, 26, 0.3f, 26, 4.2f, 21.2f, 12.6f, 21.2f, 33.4f, 72, 33.4f, 72, 35.4f, 19, 35.4f, 19, 11.6f, 23.6f, 3.2f));
        Mark(TownPlan.Kind.Road, Box2(-72, 35.4f, 72, 40.4f));
        Island(Rounded(0.5f, -72, 40.4f, 72, 40.4f, 72, 42, -72, 42));

        Crosswalk(0, -9.6f, 5, 3.4f, true);        // 학교 ↔ 광장
        Crosswalk(-16.5f, 2, 5.6f, 3.2f, false);   // 공원 ↔ 광장
        Crosswalk(0, 25.7f, 5, 3.4f, true);        // 광장 ↔ 남쪽
        Crosswalk(16.25f, 16.8f, 5.5f, 3.2f, false); // 문화 거리 ↔ 광장
        Crosswalk(-16.5f, -15.2f, 5.6f, 2.8f, false); // 놀이터 ↔ 학교
        Crosswalk(-16.5f, 31.4f, 5.6f, 3, false);  // 우리 동네 ↔ 가운데
        Crosswalk(16.25f, 31.4f, 5.5f, 3, false);  // 문화 거리 ↔ 가운데
        Crosswalk(0, 37.9f, 5, 3, true);
        Crosswalk(41, -7.1f, 10, 3, true);         // 상점가 한가운데
        // 상점가 서쪽 횡단보도는 이야기 자리라 그대로 (아래 ShopStreet)

        Dashes(-12, -9.6f, -3, -9.6f); Dashes(3, -9.6f, 12, -9.6f);
        Dashes(-12, 25.7f, -3, 25.7f); Dashes(3, 25.7f, 12, 25.7f);
        Dashes(-16.5f, -46, -16.5f, -18); Dashes(-16.5f, -6, -16.5f, 0); Dashes(-16.5f, 4.5f, -16.5f, 22); Dashes(16.25f, 19, 16.25f, 23);
        Dashes(-70, 37.9f, -20, 37.9f); Dashes(-12, 37.9f, -2.5f, 37.9f); Dashes(2.5f, 37.9f, 12, 37.9f); Dashes(20, 37.9f, 70, 37.9f);
        // 맨홀 두 개
        foreach (var (x, z) in new[] { (7.5f, 26.6f), (-17.8f, 12f) }) { Cyl(0x3A3E47, x, 0.022f - GroundDrop, z, 0.55f, 0.02f); Cyl(0x4B505B, x, 0.03f - GroundDrop, z, 0.42f, 0.02f); }

        // 길이 동네 밖으로 이어지는 곳: 낮은 공사 막대로 막아 둔다
        foreach (var (x, z, rot) in new[] { (-56f, 37.9f, 90f), (56f, 37.9f, 90f), (-16.5f, -46f, 0f), (56f, -7.1f, 90f) })
            At(x, z, rot, () =>
            {
                float half = z == -7.1f ? 4.4f : 2.1f;
                for (float o = -half; o <= half; o += 2.1f)
                {
                    foreach (float s in new[] { -0.7f, 0.7f }) { Cube(0x2A2F37, o + s, 0.5f, 0, 0.08f, 1.0f, 0.08f); Cube(0x2A2F37, o + s, 0.04f, 0, 0.1f, 0.08f, 0.6f); }
                    for (int i = 0; i < 6; i++) Cube(i % 2 == 0 ? 0xFF7A26 : 0xF4F1E8, o - 0.75f + i * 0.3f, 0.82f, 0, 0.3f, 0.26f, 0.06f);
                    CubeM(LampGlass, o + 0.7f, 1.06f, 0, 0.12f, 0.14f, 0.12f);
                }
            });

        // 찻길 가로등
        foreach (var (x, z, rot, tier) in new[] { (-12.6f, -13.1f, 0f, 0), (11f, -13.1f, 0f, 0), (-20.4f, -24f, 90f, 1), (-20.4f, -6f, 90f, 0), (-20.4f, 11f, 90f, 0), (-20.4f, 27f, 90f, 0), (-6f, 29.3f, 180f, 1), (8f, 29.3f, 180f, 0), (20.2f, 20.5f, -90f, 0), (20.2f, 31f, -90f, 1), (-44f, 34.5f, 0f, 0), (-58f, 34.5f, 0f, 1), (-29f, 34.5f, 0f, 1), (34f, 34.3f, 0f, 0), (48f, 34.3f, 0f, 1), (0f - 7f, 41.2f, 180f, 1), (30f, -1f, 180f, 0), (46f, -1f, 180f, 1) })
            StreetLamp(x, z, rot, tier);
    }

    // ---------- 중앙 광장 ----------
    static void PlazaArea()
    {
        // 바닥: 분수를 둘러싼 두 겹의 둥근 무늬와 가장자리 띠
        Vector2[] Circle(float r) => Enumerable.Range(0, 48).Select(i => V(Mathf.Cos(i / 48f * 2 * Mathf.PI) * r, 4 + Mathf.Sin(i / 48f * 2 * Mathf.PI) * r)).ToArray();
        void Ring(float r, float w, Material m) => Rim(m, Circle(r), w, 0.042f, 0.03f);
        Ring(7.2f, 0.45f, Hex(0x8A6A62, 0.5f)); Ring(5.6f, 0.9f, Hex(0x9C7C70, 0.5f)); Ring(4.3f, 0.3f, Hex(0x8A6A62, 0.5f));
        foreach (float a in new[] { 45f, 135f, 225f, 315f })
        {
            float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad);
            Ground(Hex(0x9C7C70, 0.5f), Ribbon(0.6f, c * 7.2f, 4 + s * 7.2f, c * 9, 4 + s * 9, c * 10.6f, 4 + s * 10.6f), 0.043f, 1);
        }

        // 분수: 돌 물그릇 · 빛나는 물 · 돌기둥 위의 둥근 등
        Rim(Hex(0xB9B2B4, 0.35f), Circle(3.5f), 0.55f, 0.72f);
        Rim(Hex(0xD3CCCB, 0.4f), Circle(3.62f), 0.78f, 0.84f, 0.7f);
        var hit = Cyl(0, 0, 0.35f, 4, 3.5f, 0.7f, true); Object.DestroyImmediate(hit.GetComponent<MeshRenderer>()); Object.DestroyImmediate(hit.GetComponent<MeshFilter>());
        var water = Lit("FountainWater", 0x1F7FC8, 0x1A86FF, 0.55f, 0.12f, 0.95f);
        Ground(water, Circle(3.0f), 0.6f, 1, null);
        foreach (float q in new[] { 1.2f, 2.0f }) Rim(Lit("FountainRipple", 0x9AD8F5, 0x66C8FF, 1.0f, 0.2f), Circle(q), 0.07f, 0.615f, 0.6f);
        Mark(TownPlan.Kind.Mark, Circle(3.6f)); Mark(TownPlan.Kind.Water, Circle(2.9f));
        Cyl(0xC9C3C4, 0, 0.7f, 4, 0.75f, 0.5f); Cyl(0xB9B2B4, 0, 1.3f, 4, 0.48f, 1.1f); Cyl(0xD3CCCB, 0, 1.88f, 4, 0.66f, 0.14f);
        var orb = Ball(0xFFFFFF, 0, 2.6f, 4, 0.72f); orb.GetComponent<Renderer>().sharedMaterial = Lit("FountainOrb", 0xA9DDF2, 0x49B4FF, 1.5f, 0.12f);
        TierLight("Fountain Light", LightType.Point, 0, 2.6f, 4, 0x4FA8FF, 11, 4.5f, 0);
        Pool(0, 4, 0x2F8CFF, 0.35f, 6.2f); Streak(0, 4, 0x49A8FF, 1.1f, 2.6f);

        // 등불 · 깃발 (네 모퉁이), 벤치, 꽃밭, 나무
        foreach (var (x, z, flag, tier) in new[] { (-11.6f, -5.1f, true, 0), (9.2f, -5.5f, true, 0), (-11.6f, 21, true, 0), (11.4f, 21, true, 0), (-11.6f, 4, false, 0), (11.2f, 4, false, 0), (-11.6f, 12.6f, false, 1) }) Lantern(x, z, 3.3f, flag, tier);
        Bench2(-9, 10, 90); Bench2(9, 10, -90, false); Bench2(-3.9f, 19.6f, 180); Bench2(3.9f, 19.6f, 180); Bench2(-10.6f, 0.6f, 90); Bench2(10.4f, 0.6f, -90, false);
        Planter(-8, -2, 3, 1.4f, 3); Planter(8, -2, 3, 1.4f, 5); Planter(-6, 16, 3, 1.4f, 7); Planter(6, 16, 3, 1.4f, 9);
        foreach (var (x, z, s, st) in new[] { (-11.4f, 16.8f, 0.95f, 0), (11.3f, 17.2f, 0.95f, 0), (-11.5f, 8.2f, 0.85f, 2), (11.3f, 7.8f, 0.85f, 2) })
        {
            Rim(Hex(0x8E7F7A, 0.3f), Box2(x - 0.9f, z - 0.9f, x + 0.9f, z + 0.9f), 0.16f, 0.22f);
            Ground(Hex(0x3A2A20, 0.1f), Box2(x - 0.8f, z - 0.8f, x + 0.8f, z + 0.8f), 0.12f, 1);
            Tree2(x, z, s, (int)(x + z + 40), st);
        }
        // 차도 쪽 낮은 기둥
        foreach (float z in new[] { -4f, 6.5f, 10.5f, 15f, 19.5f }) PostLight(-13.1f, z);
        foreach (float z in new[] { 12.4f, 20.2f }) PostLight(12.9f, z);
        foreach (float x in new[] { -8.5f, -4.2f, 4.2f }) PostLight(x, -6.5f);
        foreach (float x in new[] { -9f, -4.6f, 4.6f, 9f }) PostLight(x, 22.6f);
        // 물 빠지는 쇠뚜껑 · 안내판 · 휴지통
        foreach (float x in new[] { -6f, 6f }) { Ground(Hex(0x3A3D46, 0.5f), Box2(x - 0.6f, 21.9f, x + 0.6f, 22.3f), 0.045f, 1); }
        Cube(0x2A3A4A, 12.3f, 0.5f, 15.0f, 0.5f, 1.0f, 0.5f, true); Cube(0x3E5468, 12.3f, 1.03f, 15.0f, 0.58f, 0.08f, 0.58f);
        // 가운데 아래 동네 화단 (광장 남쪽 건너편): 나무와 산울타리, 버스 정류장
        foreach (float s in new[] { -1f, 1f })
        {
            Ground(Grass, Rounded(1, s * 3.2f, 30, s * 11.6f, 30, s * 11.6f, 34.2f, s * 3.2f, 34.2f), 0.045f, 8, TownPlan.Kind.Grass);
            Rim(Hex(0x8E7F7A, 0.3f), Rounded(1, s * 3.2f, 30, s * 11.6f, 30, s * 11.6f, 34.2f, s * 3.2f, 34.2f), 0.18f, 0.16f);
            Tree2(s * 5, 32.4f, 1.0f, 3 + (int)s, 0); Tree2(s * 9.8f, 32.2f, 1.1f, 6 + (int)s, 0);
            Hedge(s * 3.9f, 33.7f, s * 11, 33.7f, 0.7f); Bush(s * 7.4f, 31.2f, 1, 4, 0xE88FB0);
        }
        Lantern(-2.4f, 32.4f, 3.2f, false, 1); Lantern(2.4f, 32.4f, 3.2f, false, 1);
    }

    static void PostLight(float x, float z)
    {
        Cyl(0x23262E, x, 0.42f, z, 0.13f, 0.84f, true);
        var g = Cyl(0xFFFFFF, x, 0.78f, z, 0.137f, 0.1f); g.GetComponent<Renderer>().sharedMaterial = LampGlass;
        Cyl(0x23262E, x, 0.88f, z, 0.15f, 0.06f);
        Pool(x, z, 0xFF8A3A, 0.22f, 0.9f);
    }

    // ---------- 학교 앞 ----------
    static void SchoolArea()
    {
        // 학교 건물: 벽돌 3층 양 날개 + 시계탑 현관. 자리와 크기(20 x 10)는 예전과 같다
        BrickBox(Brick, 0, 4.5f, -38, 20, 9, 10); MarkBox(TownPlan.Kind.House, 0, -38, 20, 10);
        Cube(0xC9BDB2, 0, 0.35f, -38, 20.3f, 0.7f, 10.3f);
        foreach (float y in new[] { 3.25f, 6.15f, 9.05f }) Cube(0xD6CBBF, 0, y, -38, 20.25f, 0.26f, 10.25f);
        Cube(0x2B303C, 0, 9.3f, -38, 20.2f, 0.3f, 10.2f);
        foreach (float s in new[] { -1f, 1f }) { Cube(0xB7ABA2, s * 10, 9.6f, -38, 0.3f, 0.5f, 10.4f); Cube(0xB7ABA2, 0, 9.6f, -38 + s * 5, 20.3f, 0.5f, 0.3f); }
        Cube(0xC4B4A8, 0, 6.1f, -33.3f, 5.6f, 12.2f, 1.6f, true); Cube(0xD6CBBF, 0, 12.35f, -33.3f, 6.1f, 0.35f, 2.1f); Cube(0x2B303C, 0, 12.6f, -33.3f, 5.4f, 0.2f, 1.5f);
        // 시계
        var face = Cyl(0xF7F1E4, 0, 10.5f, -32.46f, 1.05f, 0.1f); face.transform.localRotation = Quaternion.Euler(90, 0, 0); face.GetComponent<Renderer>().sharedMaterial = Lit("ClockFace", 0xF7F1E4, 0xFFDDA0, 0.9f, 0.05f);
        var ringM = Cyl(0x3A3038, 0, 10.5f, -32.5f, 1.2f, 0.1f); ringM.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Cube(0x23262F, 0, 10.8f, -32.38f, 0.09f, 0.68f, 0.03f); Cube(0x23262F, 0.24f, 10.42f, -32.38f, 0.5f, 0.09f, 0.03f);
        for (int i = 0; i < 12; i++) { float a = i * 30 * Mathf.Deg2Rad; Cube(0x3A3038, Mathf.Sin(a) * 0.88f, 10.5f + Mathf.Cos(a) * 0.88f, -32.39f, 0.07f, 0.07f, 0.03f); }
        // 창문: 층마다 한 줄. 시계탑 양옆
        for (int f = 0; f < 3; f++)
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -1f, 1f }) Window2(s * (3.85f + i * 1.72f), 1.95f + f * 2.9f, -33, 1.25f, 1.5f, f * 17 + i * 5 + (s > 0 ? 3 : 0), 0.8f, 0x3A3038);
        Window2(0, 5.2f, -32.5f, 3.0f, 1.6f, 1, 1, 0x3A3038); Window2(0, 7.9f, -32.5f, 3.0f, 1.4f, 4, 1, 0x3A3038);
        for (int f = 0; f < 3; f++) for (int i = 0; i < 3; i++) foreach (float s in new[] { -1f, 1f }) At(s * 10, -35 - i * 3, s * 90, () => Window2(0, 1.95f + f * 2.9f, 0, 1.3f, 1.5f, f * 7 + i * 3 + (int)s + 2, 0.7f, 0x3A3038));
        // 현관: 차양 · 유리문 · 계단
        Cube(0xD6CBBF, 0, 3.4f, -31.5f, 5.8f, 0.3f, 2.6f); foreach (float s in new[] { -1f, 1f }) Cube(0xC9BDB2, s * 2.5f, 1.65f, -30.5f, 0.4f, 3.3f, 0.4f, true);
        CubeM(Pane(1), 0, 1.5f, -32.45f, 3.4f, 2.5f, 0.06f); foreach (float o in new[] { -1.7f, -0.85f, 0, 0.85f, 1.7f }) Cube(0x3A3038, o, 1.5f, -32.4f, 0.08f, 2.6f, 0.05f);
        for (int i = 0; i < 3; i++) Cube(0xB7ABA2, 0, 0.06f + i * 0.1f, -31.0f - i * 0.45f, 4.6f, 0.12f + i * 0.02f, 1.0f);
        TierLight("School Door Light", LightType.Point, 0, 2.9f, -30.6f, 0xFFB060, 9, 6, 0); Pool(0, -28.9f, 0xFF9C48, 0.5f, 3.2f, 2.6f);

        // 교문 안: 가운데 길 · 잔디 · 꽃밭 · 국기봉
        Ground(Tile, Box2(-3.2f, -30.8f, 3.2f, -24.9f), 0.036f, 4, TownPlan.Kind.Walk);
        foreach (float s in new[] { -1f, 1f })
        {
            Ground(Tile, Box2(s < 0 ? -10.2f : 3, -32.9f, s < 0 ? -3 : 10.2f, -31.2f), 0.034f, 4, TownPlan.Kind.Walk);
            Hedge(s * 3.7f, -30.6f, s * 3.7f, -26, 0.6f);
            Planter(s * 7, -30.4f, 4.4f, 0.9f, 20 + (int)s);
            Tree2(s * 10.7f, -28, 1.15f, 11 + (int)s, 0);
            Tree2(s * 6.4f, -27.6f, 0.9f, 14 + (int)s, 2);
        }
        Tree2(-10.6f, -46.2f, 1.1f, 9, 0);
        Cyl(0xC9CCD2, -4.8f, 4, -29, 0.06f, 8, true); Cube(0xF4F1E8, -4.15f, 7.4f, -29, 1.25f, 0.8f, 0.03f); Cube(0xFF7A26, -4.15f, 7.4f, -29, 0.5f, 0.3f, 0.04f);

        // 교문 기둥과 쇠문 (간판 자리는 그대로)
        foreach (float s in new[] { -1f, 1f })
        {
            Cube(0xC9BDB2, s * 4.4f, 1.55f, -25, 0.95f, 3.1f, 0.95f, true); Cube(0xDDD2C6, s * 4.4f, 3.15f, -25, 1.15f, 0.2f, 1.15f); Cube(0xA3978E, s * 4.4f, 0.25f, -25, 1.1f, 0.5f, 1.1f);
            Cube(0x1E2128, s * 4.4f, 3.75f, -25.1f, 0.14f, 1.1f, 0.14f);
            // 열린 쇠문
            for (int i = 0; i < 7; i++) Cube(0x1E2128, s * 3.85f, 1.15f, -25.5f - i * 0.28f, 0.05f, 2.0f, 0.05f);
            foreach (float y in new[] { 0.3f, 1.2f, 2.0f }) Cube(0x1E2128, s * 3.85f, y, -26.35f, 0.06f, 0.07f, 1.9f);
            CubeM(LampGlass, s * 4.4f, 2.5f, -24.47f, 0.24f, 0.36f, 0.12f);
            TierLight("Gate Light", LightType.Point, s * 4.4f, 2.6f, -23.4f, 0xFFA050, 7, 2.2f, 0); Pool(s * 4.4f, -23.6f, 0xFF8C3C, 0.36f, 2.4f);
        }
        GardenWall(-11.9f, -25, -5, -25, 0.95f, true); GardenWall(5, -25, 24.4f, -25, 0.95f, true);
        GardenWall(-11.9f, -47.6f, -11.9f, -25, 0.95f, true, 3.8f);
        // 담장 앞 꽃밭과 산울타리
        Planter(-8.4f, -23.9f, 4.6f, 0.9f, 31); Planter(14.6f, -24.2f, 3.4f, 0.7f, 33);
        foreach (float x in new[] { -10.9f, 11.2f }) Bush(x, -23.8f, 1, (int)x + 30, 0xE88FB0);

        // 앞마당: 등불 · 벤치 · 자전거 · 길가 나무
        Lantern(-7.5f, -14f, 3.3f, true, 0); Lantern(-10.6f, -21.5f, 3.3f, false, 1); Lantern(11.1f, -21.6f, 3.3f, false, 1);
        Bench2(-8.6f, -20.8f, 90); Bench2(-10.9f, -16.8f, 90);
        foreach (float z in new[] { -19.4f }) { Rim(Hex(0x8E7F7A, 0.3f), Box2(-12.9f, z - 0.8f, -11.3f, z + 0.8f), 0.16f, 0.2f); Ground(Hex(0x3A2A20, 0.1f), Box2(-12.8f, z - 0.7f, -11.4f, z + 0.7f), 0.12f, 1); Tree2(-12.1f, z, 0.85f, (int)-z, 0); }
        for (int i = 0; i < 4; i++) Bike(-5.6f + i * 0.62f, -23.4f, new[] { 0xE8503A, 0x3E7CB8, 0xF2B132, 0x4B9140 }[i]);

        // 작은 운동장 (학교 동쪽): 트랙과 잔디 축구장
        var track = Rounded(4.5f, 12.4f, -46.6f, 24.2f, -46.6f, 24.2f, -26, 12.4f, -26);
        Ground(Hex(0x9C4A38, 0.2f), track, 0.03f, 1, TownPlan.Kind.Path);
        foreach (float q in new[] { 0.7f, 1.4f }) Rim(Hex(0xE8DCD0, 0.2f), Rounded(4.5f - q * 0.6f, 12.4f + q, -46.6f + q, 24.2f - q, -46.6f + q, 24.2f - q, -26 - q, 12.4f + q, -26 - q), 0.06f, 0.036f, 0.03f);
        var pitch = Rounded(2.8f, 14.5f, -44.5f, 22.1f, -44.5f, 22.1f, -28.1f, 14.5f, -28.1f);
        Ground(Hex(0x2F7A3E, 0.1f), pitch, 0.042f, 1, TownPlan.Kind.Grass);
        for (int i = 0; i < 4; i++) Ground(Hex(0x398A48, 0.1f), Box2(14.9f, -43.2f + i * 3.9f, 21.7f, -41.3f + i * 3.9f), 0.045f, 1);
        Rim(Hex(0xE8F0E6, 0.2f), Box2(15, -43.6f, 21.6f, -29), 0.08f, 0.05f, 0.03f); Ground(Hex(0xE8F0E6, 0.2f), Box2(15, -36.34f, 21.6f, -36.26f), 0.05f, 1);
        SchoolGoal("goal-north", 18.3f, -43.5f, 0); SchoolGoal("goal-south", 18.3f, -29.1f, 180);
        ChainRun(12.6f, -46.95f, 24.1f, -46.95f, 1.6f);   // 공막이 철망 (북쪽 골대 뒤)
        // 운동장 조명탑
        At(24.6f, -40, -90, () => { Cyl(0x2A2F37, 0, 3.6f, 0, 0.12f, 7.2f, true); Cube(0x2A2F37, 0, 7.3f, 0.1f, 1.7f, 0.9f, 0.2f); for (int i = 0; i < 6; i++) CubeM(Lit("FloodGlass", 0xFFF1D6, 0xFFE2B0, 4, 0.05f), -0.52f + i % 3 * 0.52f, 7.1f + i / 3 * 0.42f, 0.22f, 0.42f, 0.32f, 0.05f); });
        TierLight("Field Light", LightType.Spot, 24.2f, 7.1f, -40, 0xFFE8C8, 22, 55, 1, Quaternion.LookRotation(P(18, -36, 0) - P(24.2f, -40, 7.1f)), 95, 50);
    }

    /// <summary>골대 (4.6 x 2.1 m, 그물 깊이 1 m). 축구 · 야구 미니게임이 감출 수 있게 합치지 않는다. rot 0 = 그물이 북쪽</summary>
    static void SchoolGoal(string id, float x, float z, float rot)
    {
        var old = root;
        var g = new GameObject(id).transform;
        g.SetParent(old, false); g.localPosition = P(x, z); g.localRotation = Quaternion.Euler(0, rot, 0);
        g.gameObject.AddComponent<LifeProp>().id = id;
        root = g;
        const float W = 4.6f, H = 2.1f, D = 1.0f;
        foreach (float s in new[] { -1f, 1f })
        {
            Cyl(0xF4F1E8, s * (W / 2 + 0.06f), H / 2, 0, 0.06f, H, true);
            Cyl(0xC9CDD2, s * (W / 2 + 0.03f), H * 0.45f, -D, 0.03f, H * 0.9f);
            Cube(0xC9CDD2, s * (W / 2 + 0.03f), H * 0.95f, -D / 2, 0.05f, 0.05f, D); Cube(0xC9CDD2, s * (W / 2 + 0.03f), 0.04f, -D / 2, 0.05f, 0.05f, D);
        }
        Cube(0xF4F1E8, 0, H + 0.06f, 0, W + 0.24f, 0.12f, 0.12f); Cube(0xC9CDD2, 0, H * 0.9f, -D, W, 0.05f, 0.05f);
        Material Net(string n, float w, float h) { var m = TexMat("GoalNet_" + n, texChain, null, new Vector2(w / 0.5f, h / 0.5f), 0.5f, true); m.SetColor("_BaseColor", new Color(1.9f, 1.9f, 1.9f)); return m; }
        void Panel(Material m, Vector3 at, Vector3 size, float rx) { var c = Cube(0xFFFFFF, at.x, at.y, at.z, size.x, size.y, size.z); c.transform.localRotation = Quaternion.Euler(rx, 0, 0); var r = c.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; }
        Panel(Net("Back", W, H * 0.9f), new Vector3(0, H * 0.45f, -D), new Vector3(W, H * 0.9f, 0.015f), 0);
        Panel(Net("Top", W, D), new Vector3(0, H * 0.96f, -D / 2), new Vector3(W, D * 1.02f, 0.015f), 101);
        foreach (float s in new[] { -1f, 1f }) Panel(Net("Side", D, H * 0.95f), new Vector3(s * W / 2, H * 0.47f, -D / 2), new Vector3(0.015f, H * 0.95f, D), 0);
        Block(0, -D, W, 0.1f, H); Block(-W / 2, -D / 2, 0.1f, D, H); Block(W / 2, -D / 2, 0.1f, D, H);
        foreach (var b in g.GetComponentsInChildren<BoxCollider>()) if (b.name == "Block") Thin(b.gameObject);
        root = old;
    }

    /// <summary>철망 울타리 한 줄 (가로 · 세로로만). 카메라는 지나가고, 주인공을 가리면 비쳐 보인다</summary>
    static void ChainRun(float ax, float az, float bx, float bz, float h)
    {
        bool alongX = Mathf.Abs(bx - ax) > Mathf.Abs(bz - az);
        float len = alongX ? Mathf.Abs(bx - ax) : Mathf.Abs(bz - az), cx = (ax + bx) / 2, cz = (az + bz) / 2, rot = alongX ? 0 : 90;
        var mesh = Cube(0xFFFFFF, cx, h / 2, cz, len, h, 0.02f, false, 0, null, rot);
        var chain = TexMat($"ChainLow_{Mathf.RoundToInt(len * 2)}_{Mathf.RoundToInt(h * 10)}", texChain, null, new Vector2(len / 0.5f, h / 0.5f), 0.5f, true);
        ToFade(chain);
        mesh.GetComponent<Renderer>().sharedMaterial = chain;
        Cube(0x3A3F48, cx, h, cz, len, 0.05f, 0.05f, false, 0, null, rot);
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
        for (int i = 0; i <= n; i++) Cyl(0x3A3F48, Mathf.Lerp(ax, bx, i / (float)n), h / 2, Mathf.Lerp(az, bz, i / (float)n), 0.04f, h + 0.05f);
        Block(cx, cz, alongX ? len : 0.12f, alongX ? 0.12f : len, h);
        Thin(root.GetChild(root.childCount - 1).gameObject);
    }

    static void Bike(float x, float z, int color)
    {
        foreach (float o in new[] { -0.45f, 0.45f }) { var w = Cyl(0x23262E, x, 0.32f, z + o, 0.32f, 0.05f); w.transform.localRotation = Quaternion.Euler(0, 0, 90); var h = Cyl(0xB9BDC4, x, 0.32f, z + o, 0.24f, 0.056f); h.transform.localRotation = Quaternion.Euler(0, 0, 90); }
        Cube(color, x, 0.58f, z, 0.05f, 0.06f, 0.75f); Cube(color, x, 0.45f, z - 0.2f, 0.05f, 0.4f, 0.05f); Cube(0x23262E, x, 0.76f, z - 0.25f, 0.13f, 0.06f, 0.26f); Cube(0x23262E, x, 0.86f, z + 0.36f, 0.5f, 0.05f, 0.05f); Cube(color, x, 0.68f, z + 0.38f, 0.05f, 0.4f, 0.05f);
    }

    // ---------- 테니스장 (햇살 공원 북쪽) ----------
    /// <summary>작은 흙 코트 (17 x 7.6 m, 동서로 길다). 동쪽이 들어오는 곳이고 내 자리. 크기는 Core 의 RallyConfig 와 같다</summary>
    static void TennisCourt(float cx, float cz)
    {
        const float HL = 8.5f, HW = 3.8f;
        Slab(M("TennisApron", Palette.Hex(0x3A5F4A), 0.08f), cx, cz, 23, 11.4f, 0.025f);
        Slab(M("TennisClay", Palette.Hex(0x96573F), 0.06f), cx, cz, HL * 2 + 0.3f, HW * 2 + 0.3f, 0.04f);
        void Line(float x, float z, float w, float d) { var l = Cube(0xF1EFE6, cx + x, 0.056f, cz + z, w, 0.01f, d); l.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; }
        foreach (float s in new[] { -1f, 1f }) { Line(0, s * HW, HL * 2 + 0.07f, 0.07f); Line(s * HL, 0, 0.07f, HW * 2 + 0.07f); Line(s * 4.4f, 0, 0.06f, HW * 2); Line(s * HL - s * 0.15f, 0, 0.3f, 0.06f); }
        Line(0, 0, 8.8f, 0.06f);
        // 네트
        foreach (float s in new[] { -1f, 1f }) Cyl(0x2A2F37, cx, 0.5f, cz + s * 4.25f, 0.05f, 1.0f, true);
        var net = Cube(0xFFFFFF, cx, 0.46f, cz, 8.5f, 0.84f, 0.015f, false, 0, null, 90);
        var nm = TexMat("TennisNet", texChain, null, new Vector2(8.5f / 0.3f, 0.84f / 0.3f), 0.5f, true); nm.SetColor("_BaseColor", new Color(1.5f, 1.5f, 1.5f)); net.GetComponent<Renderer>().sharedMaterial = nm;
        Cube(0xF4F1E8, cx, 0.9f, cz, 0.05f, 0.08f, 8.5f); Cube(0xF4F1E8, cx, 0.47f, cz, 0.03f, 0.86f, 0.05f);
        Block(cx, cz, 0.12f, 8.5f, 0.95f); Thin(root.GetChild(root.childCount - 1).gameObject);
        // 낮은 철망 (동쪽은 열려 있다) · 벤치 · 조명
        ChainRun(cx - 11.5f, cz - 5.7f, cx + 8.5f, cz - 5.7f, 1.5f); ChainRun(cx - 11.5f, cz + 5.7f, cx + 8.5f, cz + 5.7f, 1.5f); ChainRun(cx - 11.5f, cz - 5.7f, cx - 11.5f, cz + 5.7f, 1.5f);
        Bench2(cx - 2.2f, cz - 5.0f, 0); Bench2(cx + 2.2f, cz - 5.0f, 0);
        foreach (float s in new[] { -1f, 1f })
        {
            Cyl(0x2A2F37, cx + s * 5.2f, 2.9f, cz - 6.1f, 0.08f, 5.8f, true); Cube(0x2A2F37, cx + s * 5.2f, 5.85f, cz - 5.85f, 1.1f, 0.5f, 0.16f);
            for (int i = 0; i < 2; i++) CubeM(Lit("FloodGlass", 0xFFF1D6, 0xFFE2B0, 4, 0.05f), cx + s * 5.2f - 0.26f + i * 0.52f, 5.85f, cz - 5.75f, 0.42f, 0.34f, 0.05f);
        }
        TierLight("Tennis Light", LightType.Spot, cx, 6.4f, cz - 6.2f, 0xFFE8C8, 20, 34, 0, Quaternion.LookRotation(P(cx, cz + 1, 0) - P(cx, cz - 6.2f, 6.4f)), 125, 70);
        MarkBox(TownPlan.Kind.Path, cx, cz, 23, 11.4f);
    }

    // ---------- 햇살 공원 ----------
    static void ParkArea()
    {
        // 돌길: 길가 → 농구장 남문 → 연못 둘레 → 우리 동네, 길가 → 놀이터
        void Trail(float w, params float[] q) { var r = Ribbon(w, q); Ground(Stone, r, 0.03f, 4, TownPlan.Kind.Path); }
        Trail(2.6f, -21.4f, 2, -25.5f, 2.2f, -30, 3.6f, -36, 2.2f, -36, -0.6f);
        Trail(2.2f, -30, 3.6f, -31.6f, 7, -34.2f, 10.5f, -35.2f, 15.5f, -34.5f, 20, -34, 24);
        Trail(2.0f, -34.6f, 9.6f, -38, 6.9f, -43, 6.6f, -48.5f, 6.9f, -52.6f, 10.5f, -52.8f, 16, -50.2f, 20.3f);
        Trail(2.2f, -21.4f, -15.2f, -24, -16.2f, -26.2f, -18.2f);
        Trail(2.2f, -21.4f, -31.4f, -25, -32.3f, -30.6f, -34.2f);   // 테니스장
        // 놀이터: 고운 모래빛 바닥 · 미끄럼틀 · 그네 · 시소 · 스프링 말
        var sand = Rounded(2.4f, -32, -25, -22.8f, -25, -22.8f, -17.6f, -32, -17.6f);
        Ground(Hex(0xC9955F, 0.1f), sand, 0.026f, 1, TownPlan.Kind.Path); Rim(Hex(0xE8A13C, 0.3f), sand, 0.22f, 0.14f);
        Cube(0xFF6B5B, -24, 0.95f, -22, 1.6f, 1.9f, 1.6f, true); Cube(0xF4F1E8, -24, 1.93f, -22, 1.7f, 0.08f, 1.7f);
        foreach (var (a, b) in new[] { (-0.75f, -0.75f), (0.75f, -0.75f), (-0.75f, 0.75f), (0.75f, 0.75f) }) Cube(0x3E7CB8, -24 + a, 2.7f, -22 + b, 0.12f, 1.6f, 0.12f);
        Gable(Hex(0xFFC93C, 0.3f), -24, 3.45f, -22, 2.2f, 0.8f, 2.2f);
        var slide = Cube(0xFFC93C, -24, 0.95f, -19.6f, 1.1f, 0.1f, 3.5f); slide.transform.localRotation = Quaternion.Euler(-31, 0, 0);
        foreach (float s in new[] { -1f, 1f }) { var e = Cube(0xF2A01E, -24 + s * 0.57f, 1.08f, -19.6f, 0.08f, 0.3f, 3.5f); e.transform.localRotation = Quaternion.Euler(-31, 0, 0); }
        for (int i = 0; i < 5; i++) Cube(0xF4F1E8, -24.95f, 0.3f + i * 0.36f, -22, 0.25f, 0.07f, 0.7f);
        foreach (float x in new[] { -30f, -27f }) { Cube(0x3E8FD8, x, 1.4f, -22, 0.15f, 2.8f, 0.15f, true); var l = Cube(0x3E8FD8, x, 1.35f, -22.45f, 0.11f, 2.9f, 0.11f); l.transform.localRotation = Quaternion.Euler(-17, 0, 0); }
        Cube(0x3E8FD8, -28.5f, 2.8f, -22, 3.4f, 0.15f, 0.15f);
        Cube(0x8B5E3C, -28.5f, 0.7f, -22, 0.9f, 0.08f, 0.5f); foreach (float o in new[] { -0.4f, 0.4f }) Cube(0xB9BDC4, -28.5f + o, 1.75f, -22, 0.03f, 2.1f, 0.03f);
        At(-28.6f, -24.2f, 4, () => { Cube(0x3E8FD8, 0, 0.3f, 0, 0.3f, 0.6f, 0.3f); var b = Cube(0xE8503A, 0, 0.62f, 0, 2.6f, 0.09f, 0.32f); b.transform.localRotation = Quaternion.Euler(0, 0, 11); });
        Lantern(-31.4f, -16.6f, 3.2f, false, 0); Lantern(-23.6f, -13.2f, 3.2f, false, 1);

        // 연못: 구불구불한 물가, 둘레 돌, 연잎, 갈대
        var shore = Enumerable.Range(0, 40).Select(i => { float a = i / 40f * 2 * Mathf.PI, k = 1 + 0.07f * Mathf.Sin(a * 3 + 1) + 0.04f * Mathf.Sin(a * 5); return V(-44 + Mathf.Cos(a) * 7.1f * k, 14 + Mathf.Sin(a) * 4.9f * k); }).ToArray();
        Ground(Hex(0x6B5A44, 0.3f), shore.Select(p => new Vector2(-44, -14) + (p - new Vector2(-44, -14)) * 1.07f).ToArray(), 0.02f, 1);
        Ground(Lit("PondWater", 0x1F5F86, 0x0E3F78, 0.5f, 0.1f, 0.96f), shore, 0.04f, 1, TownPlan.Kind.Water);
        for (int i = 0; i < 40; i++)
        {
            var p = shore[i]; float x = p.x, z = -p.y;
            if (x > -46.4f && x < -40 && z < 12) { if (i % 2 == 0) Blob(Hex(0x8C8A88, 0.2f), x, 0.06f, z - 0.15f, 0.3f, 0.16f, 0.26f, i, 0.2f); continue; }   // 이야기에서 물가에 서는 자리
            if (x > -39.5f && z is > 12.2f and < 16.2f) continue;   // 전망 마루
            float s = 0.35f + Hash(i, 2, 91) * 0.45f; Blob(Hex(i % 3 == 0 ? 0x7C7A7C : 0x95928E, 0.2f), x, s * 0.35f, z, s, s * 0.7f, s * 0.9f, i, 0.2f);
        }
        foreach (var (x, z, s) in new[] { (-46.5f, 12.6f, 0.55f), (-43.6f, 13.4f, 0.45f), (-41.2f, 12.4f, 0.5f), (-47.2f, 15.6f, 0.5f), (-40.6f, 15.8f, 0.6f) }) { Cyl(0x4F9A4B, x, 0.02f, z, s, 0.03f); Cyl(0x63AE58, x + 0.55f, 0.02f, z + 0.3f, s * 0.6f, 0.03f); if (s > 0.5f) { Blob(Hex(0xF2A9C4, 0.2f), x, 0.125f, z, 0.16f, 0.13f, 0.16f, 3); } }
        for (int i = 0; i < 26; i++) { float a = 0.25f + i / 26f * 2.6f, r = 1.04f + Hash(i, 1, 92) * 0.08f, x = -44 + Mathf.Cos(a) * 7.3f * r, z = 14 + Mathf.Sin(a) * 5.1f * r, h = 0.9f + Hash(i, 3, 92) * 0.7f; if (x > -39.5f && z < 16.2f) continue; var b = Cube(0x5C8A3A, x, h / 2, z, 0.05f, h, 0.05f); b.transform.localRotation = Quaternion.Euler(Hash(i, 4, 92) * 16 - 8, 0, Hash(i, 5, 92) * 16 - 8); if (i % 3 == 0) Cyl(0x6E4630, x, h + 0.08f, z, 0.05f, 0.26f); }
        // 나무 전망 마루 (연못 동쪽): 물 위로 조금 나온다
        for (int i = 0; i < 9; i++) Cube(i % 2 == 0 ? 0x9A6240 : 0x8A5638, -37.4f + i * 0.26f, 0.13f, 14.2f, 0.24f, 0.12f, 2.6f);
        foreach (float z in new[] { 12.9f, 15.5f }) { foreach (float x in new[] { -37.4f, -36.4f, -35.4f }) Cube(0x6E4630, x, 0.5f, z, 0.1f, 1.0f, 0.1f); Cube(0x8A5638, -36.4f, 0.95f, z, 2.2f, 0.08f, 0.12f); }
        foreach (float z in new[] { 12.9f, 14.2f, 15.5f }) Cube(0x6E4630, -37.4f, 0.5f, z, 0.1f, 1.0f, 0.1f); Cube(0x8A5638, -37.4f, 0.95f, 14.2f, 0.12f, 0.08f, 2.7f); Cube(0x8A5638, -37.4f, 0.55f, 14.2f, 0.06f, 0.06f, 2.7f);

        // 정자 (연못 북서쪽)
        At(-52.2f, 3.2f, 0, () =>
        {
            Ground2(0xA9A29C, 4.6f, 4.6f, 0.14f);
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Cyl(0x8A5638, a * 1.8f, 1.35f, b * 1.8f, 0.11f, 2.6f, true);
            foreach (float s in new[] { -1f, 1f }) { Cube(0x6E4630, 0, 2.6f, s * 1.8f, 3.9f, 0.18f, 0.18f); Cube(0x6E4630, s * 1.8f, 2.6f, 0, 0.18f, 0.18f, 3.9f); }
            for (int i = 0; i < 5; i++) Cube(i % 2 == 0 ? 0x4A4652 : 0x56525F, 0, 2.78f + i * 0.24f, 0, 5.0f - i * 0.95f, 0.26f, 5.0f - i * 0.95f);
            Cube(0xA9663A, 0, 0.5f, -1.45f, 3.2f, 0.08f, 0.5f, true); Cube(0xA9663A, -1.45f, 0.5f, 0, 0.5f, 0.08f, 2.4f, true); Cube(0x7A4E33, 0, 0.27f, -1.45f, 2.8f, 0.4f, 0.1f); Cube(0x7A4E33, -1.45f, 0.27f, 0, 0.1f, 0.4f, 2.0f);
            CubeM(LampGlass, 0, 2.25f, 0, 0.3f, 0.34f, 0.3f); Cube(0x1E2128, 0, 2.46f, 0, 0.36f, 0.06f, 0.36f);
            TierLight("Pavilion Light", LightType.Point, 0, 2.0f, 0, 0xFFA050, 8, 6, 0); Pool(0, 0, 0xFF9440, 0.3f, 3.4f);
            MarkBox(TownPlan.Kind.House, 0, 0, 4.6f, 4.6f);
        });

        // 나무: 가장자리는 빽빽하게, 안쪽은 듬성듬성 (길 · 벤치 · 연못 앞 이야기 자리는 비운다)
        int n = 0;
        foreach (var (x, z, s, st) in new[] {
            (-54f, -27f, 1.3f, 0), (-50f, -24.5f, 1.15f, 0), (-45.5f, -26.4f, 1.15f, 0), (-41f, -24.8f, 1.1f, 2), (-36.6f, -26.3f, 1.15f, 0), (-32.6f, -27.2f, 0.95f, 0), (-54.2f, -20.5f, 1.2f, 0), (-50.5f, -18f, 1.0f, 2), (-54f, -13.5f, 1.25f, 0), (-50.4f, -9f, 1.1f, 0), (-54.2f, -5f, 1.2f, 0),
            (-54.3f, 8.6f, 1.1f, 0), (-54.6f, 14f, 1.2f, 0), (-54.4f, 19.5f, 1.15f, 0), (-46f, 3f, 1.05f, 0), (-41.6f, 3.2f, 1.1f, 2), (-25.4f, 6.6f, 1.15f, 0), (-23.6f, 12.5f, 1.1f, 2), (-26.6f, 17f, 1.2f, 0), (-40.8f, 19.6f, 0.9f, 0), (-25f, -28.5f, 1.2f, 0), (-29.5f, -28f, 1.1f, 2), (-23f, -9.5f, 1.0f, 0), (-23.2f, -36f, 1.2f, 0), (-28.5f, -39f, 1.3f, 0), (-35.2f, -43.4f, 1.3f, 0), (-43.4f, -43.6f, 1.25f, 0), (-51.4f, -43.2f, 1.3f, 0), (-47.4f, -43.9f, 1.1f, 2), (-39.2f, -44.2f, 1.1f, 2), (-55.6f, -33f, 1.3f, 0) })
            Tree2(x, z, s, n++, st);
        foreach (var (x, z, c) in new[] { (-23.4f, 4.6f, 0xE88FB0), (-28f, 0.4f, 0), (-33.4f, 5.9f, 0), (-38.4f, 9.2f, 0xF2C14E), (-33f, 17.6f, 0xE88FB0), (-49.6f, 9.4f, 0), (-47.8f, 0.2f, 0), (-26.8f, -13.6f, 0xF2C14E), (-33.4f, -18.6f, 0), (-23.4f, 19.2f, 0) }) Bush(x, z, 1.05f, n++, c);
        foreach (var (x, z) in new[] { (-28.2f, 10.8f), (-24.8f, 0.2f), (-39.6f, -19.8f), (-48.8f, -3.2f) }) for (int i = 0; i < 5; i++) { float a = i * 1.3f + x; Cube(new[] { 0xFFC93C, 0xF06A93, 0xFFF3E6 }[i % 3], x + Mathf.Cos(a) * 0.5f, 0.28f, z + Mathf.Sin(a) * 0.4f, 0.14f, 0.14f, 0.14f, false, 0, null, i * 30); Cube(0x3B7D3A, x + Mathf.Cos(a) * 0.5f, 0.12f, z + Mathf.Sin(a) * 0.4f, 0.04f, 0.24f, 0.04f); }
        foreach (var (x, z, t) in new[] { (-23.6f, -0.2f, 0), (-28.6f, 1.6f, 1), (-37.8f, 4.2f, 0), (-33.2f, 12.6f, 0), (-36.4f, 18.4f, 1), (-48.6f, 5.2f, 1), (-51.2f, 12.6f, 0) }) Lantern(x, z, 2.7f, false, t, 6);
        Bench2(-26.4f, 4.9f, 180); Bench2(-33.4f, 16.0f, -90); Bench2(-39.4f, 5.0f, 0);
        // 길가 산울타리 (드나드는 곳은 비운다)
        foreach (var (a, b) in new[] { (-29.5f, -19f), (-13f, -6.6f), (4f, 12f), (14f, 19.5f) }) Hedge(-22.3f, a, -22.3f, b, 0.75f);
    }

    static void Ground2(int color, float w, float d, float h) { Cube(color, 0, h / 2, 0, w, h, d); }

    // ---------- 우리 동네 ----------
    static void HomeArea()
    {
        // 집 앞 골목: 보도블록 마당길과 집집마다 낮은 담장
        Ground(Tile, Rounded(0.6f, -36, 27, -32, 27, -32, 33.8f, -36, 33.8f), 0.032f, 4, TownPlan.Kind.Walk);
        Ground(Tile, Box2(-54, 31.4f, -21.5f, 33.8f), 0.030f, 4, TownPlan.Kind.Walk);
        Cube(0xB47850, -34, 0.018f, 28.2f, 2.4f, 0.044f, 1.2f);
        // 우리 집: 크기와 문 자리는 예전과 같다 (문은 실행할 때 LifeHouse 가 단다)
        At(-34, 24, 0, () =>
        {
            Cube(0xB9866A, 0, 3.5f, 0, 7, 7, 6, true); MarkBox(TownPlan.Kind.House, 0, 0, 7, 6);
            Cube(0x5A4A4A, 0, 0.2f, 0, 7.14f, 0.4f, 6.14f); Cube(0xE8D8C4, 0, 3.05f, 0, 7.12f, 0.16f, 6.12f);
            Gable(Hex(0x9C4632, 0.25f), 0, 7, 0, 8.1f, 2.1f, 7.1f); Cube(0x7A4A3E, 2.1f, 8.4f, -1.2f, 0.7f, 1.9f, 0.7f); Cube(0x5A3A34, 2.1f, 9.4f, -1.2f, 0.85f, 0.14f, 0.85f);
            foreach (float x in new[] { -2.35f, 2.35f }) { Window2(x, 1.7f, 3, 1.3f, 1.25f, x < 0 ? 4 : 7, 1); Pool(x, 4.2f, 0xFF9440, 0.3f, 1.5f, 1.6f); Cube(0x6E4630, x, 0.86f, 3.24f, 1.5f, 0.24f, 0.3f); for (int i = 0; i < 5; i++) Cube(new[] { 0xF06A93, 0xFFC93C, 0xFFF3E6 }[i % 3], x - 0.6f + i * 0.3f, 1.06f, 3.24f, 0.14f, 0.16f, 0.14f); }
            foreach (float x in new[] { -2.1f, 2.1f }) Window2(x, 5.4f, 3, 1.5f, 1.2f, x < 0 ? 1 : 5, 1);
            foreach (float s in new[] { -1f, 1f }) foreach (float y in new[] { 1.7f, 5.3f }) At(s * 3.5f, 0, s * 90, () => Window2(0, y, 0, 1.3f, 1.15f, (int)(y * 3 + s)));
            foreach (float s in new[] { -1f, 1f }) CubeM(LampGlass, s * 1.0f, 2.35f, 3.12f, 0.16f, 0.26f, 0.16f);
            TierLight("Home Door Light", LightType.Point, 0, 2.6f, 4.2f, 0xFFA456, 8, 6, 0); Pool(0, 4.6f, 0xFF9440, 0.42f, 2.4f, 2.0f);
        });
        House2(-46.6f, 24, 7, 6, 2, 0x7C8C98, 4, 0, 0); House2(-25.2f, 24, 6, 6, 2, 0x8C6A5A, 5, 0, 0, true, true); House2(-54.6f, 25, 5.2f, 6, 3, 0xA08A70, 3, 0, 0);
        // 담장: 우리 집 앞은 대문 자리를 넓게 비운다
        void Yard(float x0, float x1, float gate) { GardenWall(x0, 31.2f, gate - 1.1f, 31.2f, 0.85f); GardenWall(gate + 1.1f, 31.2f, x1, 31.2f, 0.85f); }
        Yard(-50.6f, -42.4f, -48.4f); Yard(-29.2f, -22.2f, -23.7f);
        GardenWall(-41.6f, 32.2f, -37.4f, 32.2f, 0.7f); GardenWall(-30.6f, 32.2f, -29.4f, 32.2f, 0.7f);
        foreach (var (x, z0, z1) in new[] { (-42f, 24f, 31.2f), (-29.3f, 27.2f, 31.2f) }) Hedge(x, z0, x, z1, 0.9f);
        Planter(-40, 30.6f, 3, 1.1f, 41); Planter(-28 + 0.9f, 29.9f, 2.6f, 1.0f, 43); Planter(-45, 29.6f, 2.6f, 0.9f, 45);
        // 마당 나무 · 우편함 · 화분 · 장독
        Tree2(-40.3f, 27.4f, 0.95f, 21, 2); Tree2(-51.2f, 29.4f, 0.9f, 23, 0);
        Cube(0xD8452E, -37.0f, 1.05f, 31.6f, 0.36f, 0.42f, 0.3f); Cube(0x4A3A34, -37.0f, 0.45f, 31.6f, 0.08f, 0.9f, 0.08f);
        foreach (var (x, z, s) in new[] { (-37.4f, 28.1f, 0.34f), (-30.5f, 28.0f, 0.3f), (-22.6f, 28.2f, 0.34f), (-47f, 28.0f, 0.3f) }) { Cyl(0xB4603C, x, s * 0.7f, z, s * 0.75f, s * 1.4f); Blob(Hex(Leaves[1], 0.08f), x, s * 2.1f, z, s * 1.2f, s * 1.1f, s * 1.2f, 3); }
        for (int i = 0; i < 4; i++) { float s = 0.26f + i % 2 * 0.1f; Blob(Hex(0x5A3628, 0.55f), -23.2f + i * 0.62f, s * 1.1f, 20.2f - 0.1f, s, s * 1.2f, s, 1, 0.02f); Cyl(0x4A2C20, -23.2f + i * 0.62f, s * 2.2f, 20.1f, s * 0.7f, 0.08f); }
        Lantern(-37.2f, 32.9f, 3.1f, false, 0); Lantern(-27.0f, 32.7f, 3.1f, false, 0); Lantern(-52, 32.8f, 3.1f, false, 1);
        foreach (float x in new[] { -50f, -38.5f, -24f }) UtilityPole(x, 33.9f);

        // 길 건너 남쪽 이웃집 (동네 끝 담 너머까지): 등을 맞댄 골목처럼 두 줄
        int k = 0; int[] walls = { 0x8A93A0, 0xA8836A, 0x6E7686, 0xB49A7C, 0x7A6A72, 0x8C7A68 };
        foreach (float x in new[] { -51f, -42f, -33.5f, -24.5f, -14.5f, -5f, 5f, 14f, 23.5f, 33f, 42.5f, 51.5f }) { House2(x, 49.2f, 6.6f + k % 3 * 0.7f, 6.5f, 2 + k % 2, walls[k % 6], 50 + k, 180, k % 4 == 1 ? 1 : 0, true, k % 5 == 2, false); k++; }
        for (float x = -46; x <= 48; x += 9.3f) Tree2(x + 0.4f, 44.2f, 0.95f, k++, k % 4 == 0 ? 2 : 0);
        for (float x = -54; x < 54; x += 6.2f) Bush(x, 45.4f, 1.1f, k++, k % 3 == 0 ? 0xE88FB0 : 0);
        // 서쪽 끝 집들
        foreach (var (z, f) in new[] { (-38f, 3), (-28f, 2), (-18f, 3), (-8f, 2), (2f, 2), (12f, 3), (22f, 2) }) House2(-62.5f, z, 7.4f, 7, f, walls[k % 6], 80 + k++, 90, k % 3 == 0 ? 1 : 0, false, k % 4 == 0, false);
    }

    // ---------- 문화 거리 ----------
    static void CultureArea()
    {
        // 바닥: 길가에서 도서관까지 이어지는 문화 광장
        var court = Rounded(1.6f, 21.0f, 12.2f, 54.5f, 12.2f, 54.5f, 24.6f, 34.6f, 24.6f, 34.6f, 31.2f, 21.0f, 31.2f);
        Ground(Tile, court, 0.034f, 4, TownPlan.Kind.Walk);
        Ground(Hex(0x9C7C70, 0.5f), Ribbon(0.7f, 21.4f, 23.6f, 28, 23.6f, 34, 23.6f, 54, 23.6f), 0.042f, 1);
        // 예술 마당: 이젤 둘 · 피아노 · 물감 자국 (자리는 그대로)
        Ground(Hex(0x8A5638, 0.3f), Rounded(0.5f, 19.7f, 14.3f, 24.8f, 14.3f, 24.8f, 19.4f, 19.7f, 19.4f), 0.045f, 1); for (float x = 20.2f; x < 24.7f; x += 0.5f) Ground(Hex(0x6E4630, 0.3f), Box2(x, 14.4f, x + 0.04f, 19.3f), 0.05f, 1);
        Cube(0x8B5E3C, 22, 0.6f, 16, 1.4f, 0.08f, 1.0f, true); foreach (float s in new[] { -0.55f, 0.55f }) Cube(0x6E4630, 22 + s, 0.29f, 16, 0.08f, 0.56f, 0.8f); foreach (var (o, c) in new[] { (-0.4f, 0xE8503A), (-0.1f, 0xFFC93C), (0.2f, 0x3E8FD8), (0.45f, 0x4B9140) }) Cyl(c, 22 + o, 0.71f, 16.1f, 0.08f, 0.14f);
        foreach (var (x, c, c2) in new[] { (20.4f, 0xFF8FB0, 0xFFC93C), (23.6f, 0x74C0FC, 0xFF7A26) })
        {
            Cube(0xF8F0E3, x, 1.1f, 15.2f, 1.4f, 1.6f, 0.08f); Cube(c, x, 1.15f, 15.25f, 1.15f, 1.3f, 0.02f); Cube(c2, x - 0.2f, 1.35f, 15.265f, 0.45f, 0.45f, 0.02f, false, 0, null, 0); Cube(0xF4F1E8, x + 0.2f, 0.85f, 15.265f, 0.6f, 0.2f, 0.02f);
            foreach (float s in new[] { -0.5f, 0.5f }) { var l = Cube(0x8A5638, x + s, 0.95f, 15.12f, 0.07f, 2.0f, 0.07f); l.transform.localRotation = Quaternion.Euler(0, 0, s * 12); }
        }
        // 업라이트 피아노 (남쪽을 본다). 건반 윗면 0.69 m: 아이가 앉아서 친다 (ActionView.PianoKeys 와 같은 자리)
        Block(22, 18.6f, 2.6f, 1.0f, 1.3f);
        Cube(0x28242C, 22, 0.62f, 18.45f, 2.3f, 1.24f, 0.56f); Cube(0x3A343E, 22, 1.27f, 18.45f, 2.42f, 0.07f, 0.66f); Cube(0x3A343E, 22, 0.94f, 18.75f, 2.1f, 0.42f, 0.05f); Cube(0xC9A24A, 22, 1.18f, 18.78f, 0.5f, 0.05f, 0.01f);
        Cube(0x28242C, 22, 0.61f, 18.98f, 2.3f, 0.12f, 0.46f); foreach (float s in new[] { -1f, 1f }) { Cube(0x3A343E, 22 + s * 1.1f, 0.7f, 18.96f, 0.1f, 0.14f, 0.46f); Cube(0x28242C, 22 + s * 1.08f, 0.3f, 19.12f, 0.1f, 0.6f, 0.1f); }
        for (int i = 0; i < 21; i++) Cube(0xFFFFFF, 21.0f + i * 0.1f, 0.675f, 18.98f, 0.092f, 0.03f, 0.34f); for (int i = 0; i < 20; i++) if (i % 7 != 2 && i % 7 != 6) Cube(0x17151B, 21.05f + i * 0.1f, 0.7f, 18.9f, 0.05f, 0.03f, 0.18f);
        for (int i = 0; i < 2; i++) Cube(0xC9A24A, 21.9f + i * 0.2f, 0.06f, 18.78f, 0.08f, 0.03f, 0.16f);

        // 도서관: 기둥과 세모 지붕. 책상 · 책장 · 공부 자리는 예전 그대로, 앞(남쪽)은 트여 있다
        Ground(Tile, Box2(32.6f, 11.6f, 47.4f, 22.8f), 0.040f, 4); Rim(Hex(0xD6CBBF, 0.3f), Box2(32.6f, 11.6f, 47.4f, 22.8f), 0.4f, 0.07f, 0.02f);
        MarkBox(TownPlan.Kind.House, 40, 17, 13.4f, 9.4f);
        foreach (float z in new[] { 13f, 21f }) foreach (float x in new[] { 34f, 37.1f, 42.9f, 46f })
        {
            bool old = x is 34f or 46f; if (!old && z == 13f) continue;
            Cyl(0xE6DCD0, x, 1.9f, z, 0.3f, 3.6f, old); Cube(0xD6CBBF, x, 0.16f, z, 0.8f, 0.3f, 0.8f); Cube(0xD6CBBF, x, 3.6f, z, 0.8f, 0.24f, 0.8f);
            if (!old) Block(x, z, 0.5f, 0.5f, 3);
        }
        Cube(0xD6CBBF, 40, 3.95f, 17, 13.6f, 0.5f, 9.6f); Cube(0xC4B4A8, 40, 4.3f, 17, 14.0f, 0.22f, 10.0f); Cube(0xF1DFC4, 40, 3.68f, 17, 12.6f, 0.05f, 8.6f);
        At(40, 17, 90, () => Gable(Hex(0x46506B, 0.25f), 0, 4.4f, 0, 10.4f, 2.5f, 14.4f));
        // 박공의 펼친 책
        foreach (float s in new[] { -1f, 1f }) { var b = CubeM(Lit("BookSign", 0xFFE2B0, 0xFFA63C, 2.6f, 0.15f), 40 + s * 0.52f, 5.35f, 22.26f, 0.95f, 0.72f, 0.06f); b.transform.localRotation = Quaternion.Euler(0, 0, s * 9); }
        Cube(0x46506B, 40, 5.3f, 22.3f, 0.06f, 0.75f, 0.06f);
        Sign("동네 도서관", 40, 3.95f, 22.1f, 4.6f, 0.62f);
        // 뒷벽: 책장 사이로 불 켜진 창
        BrickBox(Brick, 35.0f, 1.85f, 12.7f, 1.6f, 3.7f, 0.3f); BrickBox(Brick, 45.0f, 1.85f, 12.7f, 1.6f, 3.7f, 0.3f); CubeM(Pane(2), 40, 1.9f, 12.7f, 3.2f, 3.2f, 0.12f); foreach (float o in new[] { -1.6f, -0.8f, 0, 0.8f, 1.6f }) Cube(0x5A4038, 40 + o, 1.9f, 12.78f, 0.1f, 3.3f, 0.1f); Cube(0x5A4038, 40, 2.3f, 12.78f, 3.3f, 0.08f, 0.1f); Block(40, 12.7f, 3.4f, 0.3f, 3);
        foreach (float x in new[] { 37f, 43f })
        {
            Cube(0x6B4A32, x, 1.35f, 13.4f, 2.6f, 2.7f, 0.6f, true); for (int s = 0; s < 4; s++) { Cube(0x3E2A1E, x, 0.42f + s * 0.62f, 13.72f, 2.4f, 0.5f, 0.02f); for (int b = 0; b < 11; b++) { float h = 0.32f + Hash(b, s + (int)x, 95) * 0.14f; Cube(new[] { 0xE8503A, 0x3E8FD8, 0xFFC93C, 0x4B9140, 0xB197FC, 0xF4F1E8 }[(b * 5 + s * 3 + (int)x) % 6], x - 1.08f + b * 0.215f, 0.18f + s * 0.62f + h / 2, 13.78f, 0.15f, h, 0.14f); } }
        }
        Cube(0x8B5E3C, 40, 0.7f, 17.5f, 3.4f, 0.08f, 1.2f, true); foreach (float s in new[] { -1.5f, 1.5f }) Cube(0x6E4630, 40 + s, 0.33f, 17.5f, 0.1f, 0.66f, 1.0f);
        foreach (float x in new[] { 36.6f, 43.4f }) { Cube(0x1E2128, x, 3.45f, 17, 0.04f, 0.5f, 0.04f); CubeM(LampGlass, x, 3.1f, 17, 0.5f, 0.22f, 0.5f); }
        TierLight("Library Light", LightType.Point, 40, 3.0f, 17.4f, 0xFFC27A, 12, 9, 0); Pool(40, 22.4f, 0xFF9C48, 0.42f, 6.4f, 2.6f); Streak(37, 21.4f, 0xFF9C48, 0.6f, 2.6f); Streak(43, 21.4f, 0xFF9C48, 0.6f, 2.6f);
        foreach (float s in new[] { -1f, 1f }) { Planter(40 + s * 9.0f, 21.8f, 2.6f, 1.0f, 60 + (int)s); Hedge(40 + s * 7.4f, 12.4f, 40 + s * 7.4f, 20.2f, 0.9f); }

        // 작은 가게와 화실 (상점가와 도서관 사이): 앞은 남쪽 문화 광장
        Atelier(30.2f, 6.0f, 7.0f, 6.4f, 0x7C6A84, 0xB45CFF, 0, "작은 화실");
        Atelier(50.6f, 6.0f, 7.0f, 6.0f, 0x6A7F86, 0x29E3FF, 1, "소리 공방");
        foreach (var (x, z, s, st) in new[] { (36.2f, 6.8f, 1.1f, 0), (40.4f, 4.6f, 1.0f, 2), (44.8f, 7.0f, 1.15f, 0), (25.4f, 9.4f, 0.9f, 2), (55f, 9.6f, 0.9f, 0) }) Tree2(x, z, s, (int)x, st);
        Hedge(35, 1.3f, 46, 1.3f, 0.7f); Bush(38.3f, 8.6f, 1, 5, 0xE88FB0); Bush(42.6f, 9.0f, 1, 6, 0xF2C14E); Bench2(40.5f, 9.6f, 0);

        // 거리 꾸밈: 등불 · 포스터 기둥 · 조각 · 벤치 · 꽃밭 · 꼬마전구
        foreach (var (x, z, flag, t) in new[] { (26.2f, 13.2f, true, 0), (31.6f, 24.0f, true, 0), (48.6f, 24.0f, true, 0), (24.8f, 27.8f, false, 0), (54, 17, false, 1), (35.8f, 31.6f, false, 1) }) Lantern(x, z, 3.3f, flag, t);
        Cyl(0x3A3F58, 29.2f, 1.1f, 13.6f, 0.45f, 2.2f, true); Cyl(0x2A2F45, 29.2f, 2.28f, 13.6f, 0.58f, 0.16f); foreach (var (a, c) in new[] { (0f, 0xFF7A26), (90f, 0xF4F1E8), (180f, 0x74C0FC), (270f, 0xFFC93C) }) At(29.2f, 13.6f, a, () => { Cube(c, 0, 1.2f, 0.45f, 0.52f, 0.8f, 0.03f); Cube(0x23262F, 0, 1.35f, 0.47f, 0.34f, 0.2f, 0.01f); });
        At(50.8f, 19, 0, () => { Cube(0xB7ABA2, 0, 0.3f, 0, 1.5f, 0.6f, 1.5f, true); int i = 0; foreach (var c in new[] { 0xFF7A26, 0xFFC93C, 0x3E8FD8, 0xF06A93 }) { var b = Cube(c, (i % 2 - 0.5f) * 0.3f, 0.95f + i * 0.62f, 0, 0.72f, 0.66f, 0.72f); b.transform.localRotation = Quaternion.Euler(0, i * 24, i * 5 - 6); i++; } });
        Bench2(36.6f, 26.2f, 0); Bench2(51.8f, 22.4f, -90);
        Planter(24.4f, 30.4f, 3.4f, 1.1f, 65); Planter(48, 30, 4, 1.4f, 67); Planter(32.6f, 30.6f, 2.8f, 1.1f, 69);
        Strings(26.2f, 13.2f, 31.6f, 24.0f, 3.4f); Strings(31.6f, 24.0f, 48.6f, 24.0f, 3.5f);
        // 남쪽 잔디와 나무 (무대 뒤쪽)
        foreach (var (x, z, s, st) in new[] { (44.6f, 30.4f, 1.15f, 2), (53.6f, 28, 1.2f, 0), (52.8f, 32, 1.0f, 0), (22.6f, 32.2f, 0.9f, 0) }) Tree2(x, z, s, (int)(x * 2), st);
        Hedge(37, 32.6f, 46, 32.6f, 0.75f); Bush(46.4f, 27, 1.1f, 7, 0xE88FB0); Bush(41, 27.2f, 1, 8, 0);
        // 동쪽 끝 집들
        int k = 0; int[] walls = { 0xA8836A, 0x7C8C98, 0x6E7686, 0xB49A7C };
        foreach (var (z, f) in new[] { (4.5f, 2), (14f, 3), (23.5f, 2), (31.5f, 2) }) House2(62.5f, z, 7.2f, 7, f, walls[k % 4], 120 + k++, -90, k == 2 ? 1 : 0, false, k == 3, false);
    }

    /// <summary>문화 거리의 작은 가게: 큰 진열창 · 줄무늬 차양 · 네온 테두리</summary>
    static void Atelier(float x, float z, float w, float d, int wall, int neon, int seed, string name)
    {
        At(x, z, 0, () =>
        {
            float H = 5.4f, f = d / 2;
            Cube(wall, 0, H / 2, 0, w, H, d, true); MarkBox(TownPlan.Kind.House, 0, 0, w, d); Cube(Darker(wall), 0, H + 0.2f, 0, w + 0.25f, 0.5f, d + 0.25f); Cube(0x2B303C, 0, H + 0.46f, 0, w - 0.3f, 0.04f, d - 0.3f); Cube(0x4A4648, 0, 0.2f, 0, w + 0.1f, 0.4f, d + 0.1f);
            Cube(0x1C1F26, -0.7f, 1.55f, f + 0.04f, w - 2.6f, 2.3f, 0.1f); CubeM(Pane(1), -0.7f, 1.55f, f + 0.1f, w - 2.9f, 2.0f, 0.03f); for (float o = -1.5f; o <= 1.5f; o += 1.5f) Cube(0x1C1F26, -0.7f + o, 1.55f, f + 0.12f, 0.07f, 2.0f, 0.03f);
            for (int i = 0; i < 4; i++) Cube(new[] { 0xE8503A, 0x3E8FD8, 0xFFC93C, 0x4B9140 }[(i + seed) % 4], -2.2f + i * 0.95f, 0.85f, f + 0.13f, 0.4f, 0.5f, 0.02f);
            Cube(0x23262F, w / 2 - 1.0f, 1.2f, f + 0.05f, 1.2f, 2.3f, 0.1f); CubeM(Pane(2), w / 2 - 1.0f, 1.35f, f + 0.11f, 0.8f, 1.7f, 0.03f);
            int n = 10; for (int i = 0; i < n; i++) { var s = Cube(i % 2 == 0 ? (seed == 0 ? 0x8A5CC0 : 0x2F8FA8) : 0xF8F0E3, -w / 2 + 0.35f + (i + 0.5f) * (w - 0.7f) / n, 2.95f, f + 0.6f, (w - 0.7f) / n, 0.06f, 1.3f); s.transform.localRotation = Quaternion.Euler(-20, 0, 0); }
            Neon(neon, 0, 4.72f, f + 0.06f, w - 1.6f, 0.06f, 0.06f, 3.2f); Neon(neon, 0, 3.72f, f + 0.06f, w - 1.6f, 0.06f, 0.06f, 3.2f);
            Sign(name, 0, 4.2f, f + 0.12f, 3.6f, 0.72f);
            foreach (float o in new[] { -2f, 2f }) At(0, -d / 2, 180, () => Window2(o, 3.9f, 0, 1.3f, 1.1f, seed * 3 + (int)o + 4, 1)); foreach (float s in new[] { -1f, 1f }) At(s * w / 2, 0, s * 90, () => Window2(0, 2.0f, 0, 1.6f, 1.3f, seed * 5 + (int)s + 2, 1));
            TierLight("Atelier Light", LightType.Spot, -0.7f, 2.6f, f + 0.5f, 0xFFB060, 8, 9, 0, Quaternion.Euler(60, 180, 0), 125, 60);
            Pool(-0.7f, f + 1.8f, 0xFF9C48, 0.5f, 3.0f, 1.9f); Streak(-0.7f, f + 0.3f, 0xFF9C48, 0.5f, 1.6f);
            foreach (float s in new[] { -3.0f, 1.4f }) { Cyl(0xB4603C, s, 0.28f, f + 0.6f, 0.28f, 0.56f, true); Blob(Hex(Leaves[1], 0.08f), s, 0.85f, f + 0.6f, 0.42f, 0.48f, 0.42f, 4); }
        });
    }

    /// <summary>두 등불 사이의 꼬마전구 줄</summary>
    static void Strings(float x0, float z0, float x1, float z1, float h)
    {
        Vector3 a = new(x0, h, z0), b = new(x1, h, z1); int n = Mathf.RoundToInt(Vector3.Distance(a, b) / 1.3f); Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.7f);
        for (int i = 0; i < n; i++) { Wire(At(i / (float)n), At((i + 1f) / n)); if (i == 0) continue; var p = At(i / (float)n); var o = Ball(0xFFFFFF, p.x, p.y - 0.12f, p.z, 0.08f); o.GetComponent<Renderer>().sharedMaterial = LampGlass; }
    }

    // ---------- 하늘 ----------
    static void Sky()
    {
        const string path = MatDir + "/TownSky.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Life/TownSky")), path);
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Sky";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(root, false);
        go.transform.localScale = Vector3.one * 300;   // 어디서 봐도 화면 밖으로 치지 않게 크게. 그리는 자리는 셰이더가 카메라에 맞춘다
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }
}
