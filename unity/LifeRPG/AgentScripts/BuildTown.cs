// 에디터에서 한 번 돌려 Town 씬을 만든다: unity command script run --file AgentScripts/BuildTown.cs --entry BuildTown.All
// 나이트 리그 동네: 아스팔트 도로 · 농구 코트(체력) · 도서관(지능) · 그래피티 벽(감성) · 버스킹 무대(사회성) · 집(휴식)
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public static class BuildTown
{
    const string MatDir = "Assets/Materials";
    static readonly Dictionary<string, Material> mats = new();
    static Transform world;
    static Font font;

    public static string All()
    {
        mats.Clear();
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets", "Materials");
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/BlackHanSans.ttf");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        world = new GameObject("World").transform;

        Ground();
        Roads();
        Plaza();
        Court(new Vector3(-16, 0, 11));
        Library(new Vector3(16, 0, 13));
        Graffiti(new Vector3(-16, 0, -9));
        Stage(new Vector3(16, 0, -9));
        Home(new Vector3(0, 0, -20));
        Skyline();
        Lamps();
        Bounds();
        // 높은 건물(집 지붕·벽 등)은 카메라를 가리면 잠깐 감춘다
        foreach (var r in world.GetComponentsInChildren<MeshRenderer>())
            if (r.bounds.size.y >= 2.5f || r.bounds.min.y >= 2.5f && r.bounds.size.x * r.bounds.size.z > 4f) r.gameObject.AddComponent<CamFade>();

        var player = Player(new Vector3(0, 0.1f, -4));
        var cam = Camera(player);
        var sun = Sun();
        Volume();
        Game(player, cam, sun);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Town.unity");
        // 본편(Life)이 첫 씬, 시즌 모드(Town)는 메뉴에서
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Life.unity", true), new EditorBuildSettingsScene("Assets/Scenes/Town.unity", true) };
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        AssetDatabase.SaveAssets();
        return $"ok: {world.childCount} world objects, {mats.Count} materials";
    }

    // ---------------- 재료 ----------------
    static Material M(string name, Color c, float smooth = 0.25f, float emission = 0f, Color? emit = null)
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
            m.SetColor("_EmissionColor", (emit ?? c) * emission);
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

    static GameObject Box(string name, Vector3 pos, Vector3 size, Material m, bool collide = true, Transform parent = null, float rotY = 0)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent ? parent : world, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collide) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cyl(string name, Vector3 pos, Vector3 size, Material m, bool collide = true, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent ? parent : world, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (collide)
        {
            var c = go.AddComponent<CapsuleCollider>();
            c.height = 2;
        }
        return go;
    }

    static Transform Group(string name, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(world, false);
        t.localPosition = pos;
        return t;
    }

    // ---------------- 바닥과 길 ----------------
    static void Ground()
    {
        Box("Ground", new Vector3(0, -0.5f, 0), new Vector3(110, 1, 90), M("Asphalt", Palette.Hex(0x30353F), 0.35f));
        var grass = M("Grass", Palette.Hex(0x2F5A2E), 0.05f);
        foreach (var (p, s) in new[] { (new Vector3(-34, 0.01f, 0), new Vector3(16, 0.02f, 60)), (new Vector3(34, 0.01f, 0), new Vector3(16, 0.02f, 60)), (new Vector3(0, 0.01f, -32), new Vector3(52, 0.02f, 10)) })
            Box("Grass", p, s, grass, false);
    }

    static void Roads()
    {
        var road = M("Road", Palette.Hex(0x1E222A), 0.55f);
        var yellow = M("LaneYellow", Palette.Hex(0xFFC23A), 0.3f, 0.4f);
        var white = M("Chalk", Palette.Chalk, 0.2f);
        var side = M("Sidewalk", Palette.Hex(0x39414D), 0.2f);
        // 동서 큰길 (z = 0) 과 남북 길 (x = 0, 남쪽)
        Box("Road EW", new Vector3(0, 0.02f, 0), new Vector3(100, 0.04f, 6), road, false);
        Box("Road NS", new Vector3(0, 0.02f, -14), new Vector3(6, 0.04f, 22), road, false);
        for (float x = -48; x <= 48; x += 4) if (Mathf.Abs(x) > 5) Box("Dash", new Vector3(x, 0.05f, 0), new Vector3(2, 0.01f, 0.18f), yellow, false);
        for (float z = -24; z <= -6; z += 4) Box("Dash", new Vector3(0, 0.05f, z), new Vector3(0.18f, 0.01f, 2), yellow, false);
        // 횡단보도
        for (int i = -2; i <= 2; i++)
        {
            Box("Zebra", new Vector3(i * 1.1f, 0.05f, 4.4f - 0.0f), new Vector3(0.6f, 0.01f, 2.2f), white, false);
            Box("Zebra", new Vector3(-6.2f, 0.05f, i * 1.1f), new Vector3(2.2f, 0.01f, 0.6f), white, false);
            Box("Zebra", new Vector3(6.2f, 0.05f, i * 1.1f), new Vector3(2.2f, 0.01f, 0.6f), white, false);
        }
        // 보도 턱
        Box("Curb N", new Vector3(0, 0.08f, 3.2f), new Vector3(100, 0.16f, 0.4f), side, false);
        Box("Curb S", new Vector3(-27.5f, 0.08f, -3.2f), new Vector3(45, 0.16f, 0.4f), side, false);
        Box("Curb S", new Vector3(27.5f, 0.08f, -3.2f), new Vector3(45, 0.16f, 0.4f), side, false);
    }

    static void Plaza()
    {
        var t = Group("Plaza", new Vector3(0, 0, 13));
        Box("Paving", new Vector3(0, 0.03f, 0), new Vector3(14, 0.06f, 14), M("Concrete", Palette.Hex(0x4A505B), 0.2f), false, t);
        Cyl("Fountain Rim", new Vector3(0, 0.35f, 0), new Vector3(6, 0.35f, 6), M("ConcreteLight", Palette.Hex(0x6B7280), 0.2f), true, t);
        Cyl("Water", new Vector3(0, 0.62f, 0), new Vector3(5.2f, 0.05f, 5.2f), M("WaterGlow", Palette.Hex(0x1F5EFF), 0.9f, 2.2f, Palette.Hex(0x2F7BFF)), false, t);
        Cyl("Pillar", new Vector3(0, 1.3f, 0), new Vector3(0.7f, 1.2f, 0.7f), M("ConcreteLight", Color.white), false, t);
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "Orb";
        orb.transform.SetParent(t, false);
        orb.transform.localPosition = new Vector3(0, 2.8f, 0);
        orb.transform.localScale = Vector3.one * 1.1f;
        orb.GetComponent<Renderer>().sharedMaterial = M("OrbGlow", Palette.Hex(0x8FB4FF), 0.9f, 3.5f, Palette.Hex(0x3D7BFF));
        Object.DestroyImmediate(orb.GetComponent<Collider>());
        PointLight(t, new Vector3(0, 2, 0), Palette.Hex(0x3D7BFF), 10, 9);
        // 볼라드
        var dark = M("Metal", Palette.Hex(0x2A2F37), 0.5f);
        var glow = M("SodiumGlow", Palette.Sodium, 0.5f, 6f);
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * Mathf.PI * 2;
            var p = new Vector3(Mathf.Cos(a) * 6.6f, 0, Mathf.Sin(a) * 6.6f);
            if (Mathf.Abs(p.x) < 2 && p.z < 0) continue; // 남쪽 입구
            Cyl("Bollard", p + new Vector3(0, 0.45f, 0), new Vector3(0.32f, 0.45f, 0.32f), dark, true, t);
            Cyl("BollardLight", p + new Vector3(0, 0.86f, 0), new Vector3(0.34f, 0.06f, 0.34f), glow, false, t);
        }
    }

    static void Court(Vector3 at)
    {
        var t = Group("Court (체력)", at);
        Box("Court", new Vector3(0, 0.03f, 0), new Vector3(16, 0.06f, 11), M("CourtBlue", Palette.Hex(0x1C3F9C), 0.35f), false, t);
        var key = M("CourtOrange", Palette.Hex(0xE8662A), 0.3f);
        var white = M("Chalk", Palette.Chalk);
        Box("Key L", new Vector3(-5.6f, 0.07f, 0), new Vector3(3.6f, 0.01f, 3.8f), key, false, t);
        Box("Key R", new Vector3(5.6f, 0.07f, 0), new Vector3(3.6f, 0.01f, 3.8f), key, false, t);
        foreach (var (p, s) in new[] { (new Vector3(0, 0.08f, 5.4f), new Vector3(16, 0.01f, 0.14f)), (new Vector3(0, 0.08f, -5.4f), new Vector3(16, 0.01f, 0.14f)), (new Vector3(-7.9f, 0.08f, 0), new Vector3(0.14f, 0.01f, 11)), (new Vector3(7.9f, 0.08f, 0), new Vector3(0.14f, 0.01f, 11)), (new Vector3(0, 0.08f, 0), new Vector3(0.14f, 0.01f, 11)) })
            Box("Line", p, s, white, false, t);
        var dark = M("Metal", Palette.Hex(0x2A2F37));
        var rim = M("RimGlow", Palette.Sodium, 0.5f, 4f);
        foreach (int sx in new[] { -1, 1 })
        {
            float x = sx * 7.6f;
            // 정식 규격: 림 높이 3.05 m, 백보드 1.8 × 1.05 m (아래 끝 2.9 m)
            Cyl("Hoop Pole", new Vector3(x + sx * 0.5f, 1.95f, 0), new Vector3(0.22f, 1.95f, 0.22f), dark, true, t);
            Box("Hoop Arm", new Vector3(x + sx * 0.25f, 3.7f, 0), new Vector3(0.5f, 0.12f, 0.12f), dark, false, t);
            Box("Board", new Vector3(x, 3.425f, 0), new Vector3(0.08f, 1.05f, 1.8f), white, false, t);
            Box("Board Box", new Vector3(x - sx * 0.05f, 3.25f, 0), new Vector3(0.03f, 0.45f, 0.59f), key, false, t);
            Cyl("Rim", new Vector3(x - sx * 0.38f, 3.05f, 0), new Vector3(0.46f, 0.02f, 0.46f), rim, false, t);
        }
        // 철망 기둥 (북쪽만, 시야를 가리지 않게)
        for (float x = -8; x <= 8; x += 2.7f) Box("Fence Post", new Vector3(x, 1.4f, 5.9f), new Vector3(0.12f, 2.8f, 0.12f), dark, true, t);
        Box("Fence Net", new Vector3(0, 1.4f, 5.9f), new Vector3(16, 2.6f, 0.04f), M("Net", new Color(0.55f, 0.6f, 0.68f, 1), 0.6f), true, t);
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(t, false);
        ball.transform.localPosition = new Vector3(-1.5f, 0.12f, 1.2f);
        ball.transform.localScale = Vector3.one * 0.24f;
        ball.GetComponent<Renderer>().sharedMaterial = key;
        Station(t, Vector3.zero, SeasonStat.Strength, "농구 코트", "슛 연습");
        Sign(t, "BALL PARK", new Vector3(0, 4.6f, 6.1f), 6f, Palette.Sodium);
    }

    static void Library(Vector3 at)
    {
        var t = Group("Library (지능)", at);
        Box("Building", new Vector3(0, 3.5f, 3), new Vector3(13, 7, 7), M("Brick", Palette.Hex(0x5A3A3A), 0.15f), true, t);
        Box("Roof", new Vector3(0, 7.15f, 3), new Vector3(13.4f, 0.3f, 7.4f), M("Metal", Color.white), false, t);
        var win = M("WindowWarm", Palette.Hex(0xFFD7A0), 0.8f, 2.2f);
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < 5; c++)
                Box("Window", new Vector3(-5 + c * 2.5f, 2.2f + r * 2.6f, -0.52f), new Vector3(1.5f, 1.6f, 0.05f), win, false, t);
        Box("Door", new Vector3(0, 1.1f, -0.52f), new Vector3(1.8f, 2.2f, 0.06f), M("DoorDark", Palette.Hex(0x12161C)), false, t);
        Sign(t, "도서관", new Vector3(0, 6.3f, -0.6f), 5f, Palette.Intel);
        Station(t, new Vector3(0, 0, -4.5f), SeasonStat.Intel, "동네 도서관", "야간 자율학습");
        PointLight(t, new Vector3(0, 2.5f, -2.5f), Palette.Hex(0xFFD7A0), 6, 8);
    }

    static void Graffiti(Vector3 at)
    {
        var t = Group("Graffiti Wall (감성)", at);
        Box("Wall", new Vector3(0, 1.6f, 2), new Vector3(12, 3.2f, 0.5f), M("ConcreteWall", Palette.Hex(0x3A3F48), 0.1f), true, t);
        var cols = new[] { ("NeonPurple", Palette.Sense), ("NeonBlue", Palette.Court), ("NeonOrange", Palette.Sodium), ("NeonGreen", Palette.Social), ("NeonYellow", Palette.Hazard) };
        var r = new System.Random(5);
        for (int i = 0; i < 16; i++)
        {
            var (n, c) = cols[i % cols.Length];
            var g = Box("Paint", new Vector3(-5.5f + (float)r.NextDouble() * 11, 0.6f + (float)r.NextDouble() * 2.2f, 1.72f), new Vector3(0.6f + (float)r.NextDouble() * 2.4f, 0.18f + (float)r.NextDouble() * 0.4f, 0.04f), M(n, c, 0.4f, 1.6f), false, t);
            g.transform.localRotation = Quaternion.Euler(0, 0, (float)(r.NextDouble() * 70 - 35));
        }
        Sign(t, "ART ALLEY", new Vector3(0, 3.9f, 1.7f), 5f, Palette.Sense);
        Station(t, new Vector3(0, 0, -1.5f), SeasonStat.Sense, "그래피티 벽", "스트리트 댄스");
    }

    static void Stage(Vector3 at)
    {
        var t = Group("Busking Stage (사회성)", at);
        Box("Stage", new Vector3(0, 0.3f, 2), new Vector3(8, 0.6f, 4), M("StageWood", Palette.Hex(0x3A2A22), 0.3f), true, t);
        var dark = M("Metal", Palette.Hex(0x2A2F37));
        foreach (int sx in new[] { -1, 1 })
        {
            Box("Speaker", new Vector3(sx * 3.4f, 1.4f, 2.8f), new Vector3(1, 1.6f, 0.9f), dark, true, t);
            Cyl("Cone", new Vector3(sx * 3.4f, 1.5f, 2.33f), new Vector3(0.6f, 0.02f, 0.6f), M("NeonGreen", Palette.Social, 0.4f, 1.6f), false, t).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Box("Truss", new Vector3(sx * 4, 2.5f, 3.8f), new Vector3(0.2f, 5, 0.2f), dark, true, t);
        }
        Box("Truss Top", new Vector3(0, 5, 3.8f), new Vector3(8.2f, 0.2f, 0.2f), dark, false, t);
        Box("Mic", new Vector3(0, 1.2f, 1.2f), new Vector3(0.06f, 1.2f, 0.06f), dark, false, t);
        Sign(t, "STREET STAGE", new Vector3(0, 4.3f, 3.6f), 6f, Palette.Social);
        PointLight(t, new Vector3(0, 4.5f, 1), Palette.Social, 8, 9);
        Station(t, new Vector3(0, 0, -1.5f), SeasonStat.Social, "버스킹 광장", "봉사활동");
    }

    static void Home(Vector3 at)
    {
        var t = Group("Home (휴식)", at);
        // 2층 집: 층높이 3 m, 문 2.1 m (키 1.68 m 주인공 기준)
        Box("House", new Vector3(-6, 3f, -1), new Vector3(7, 6, 5), M("HouseWall", Palette.Hex(0x4B4E5E), 0.1f), true, t);
        Box("Floor Line", new Vector3(-6, 3f, 1.53f), new Vector3(7.02f, 0.12f, 0.05f), M("Rail", Color.white), false, t);
        var roof = Box("Roof", new Vector3(-6, 6.3f, -1), new Vector3(7.4f, 0.6f, 5.4f), M("RoofOrange", Palette.Hex(0x9A3F1A), 0.2f), false, t);
        Box("Window", new Vector3(-7.5f, 1.5f, 1.52f), new Vector3(1.4f, 1.2f, 0.05f), M("WindowWarm", Color.white), false, t);
        Box("Window", new Vector3(-7.5f, 4.5f, 1.52f), new Vector3(1.4f, 1.2f, 0.05f), M("WindowWarm", Color.white), false, t);
        Box("Window", new Vector3(-4.5f, 4.5f, 1.52f), new Vector3(1.4f, 1.2f, 0.05f), M("WindowWarm", Color.white), false, t);
        Box("Door", new Vector3(-4.5f, 1.05f, 1.52f), new Vector3(1.0f, 2.1f, 0.05f), M("DoorDark", Color.white), false, t);
        Box("Step", new Vector3(-4.5f, 0.08f, 1.9f), new Vector3(1.6f, 0.16f, 0.7f), M("Sidewalk", Color.white), false, t);
        Sign(t, "HOME", new Vector3(-6, 2.75f, 1.6f), 2.6f, Palette.Hazard);
        Station(t, new Vector3(-4.5f, 0, 3.2f), SeasonStat.Rest, "우리 집", "휴식");
        PointLight(t, new Vector3(-4.5f, 2.6f, 2.4f), Palette.Hex(0xFFC27A), 5, 6);
    }

    static void Skyline()
    {
        var r = new System.Random(11);
        var wall = M("Tower", Palette.Hex(0x2B303A), 0.2f);
        var winA = M("WindowWarm", Color.white);
        var winB = M("WindowCool", Palette.Hex(0x9EC2FF), 0.8f, 1.8f);
        for (float x = -48; x <= 48; x += 8)
        {
            float h = 8 + (float)r.NextDouble() * 12;
            var b = Box("Tower", new Vector3(x, h / 2, 30 + (float)r.NextDouble() * 4), new Vector3(7, h, 6), wall);
            for (float y = 2; y < h - 1; y += 2.2f)
                for (int c = -1; c <= 1; c++)
                    if (r.NextDouble() < 0.45)
                        Box("Lit", new Vector3(x + c * 2f, y, b.transform.localPosition.z - 3.02f), new Vector3(1.1f, 1.1f, 0.05f), r.NextDouble() < 0.6 ? winA : winB, false);
        }
        Sign(world, "LIFE RPG", new Vector3(-24, 14, 26.8f), 9f, Palette.Sodium);
        Sign(world, "NIGHT LEAGUE", new Vector3(24, 12, 26.8f), 10f, Palette.Court);
    }

    static void Lamps()
    {
        var dark = M("Metal", Palette.Hex(0x2A2F37));
        var head = M("SodiumGlow", Palette.Sodium);
        foreach (float z in new[] { 4.2f, -4.2f })
            for (float x = -40; x <= 40; x += 13.3f)
            {
                if (Mathf.Abs(x) < 3) continue;
                var t = Group("Streetlight", new Vector3(x, 0, z));
                Cyl("Pole", new Vector3(0, 2.8f, 0), new Vector3(0.16f, 2.8f, 0.16f), dark, true, t);
                Box("Arm", new Vector3(0, 5.55f, -Mathf.Sign(z) * 0.6f), new Vector3(0.1f, 0.1f, 1.3f), dark, false, t);
                Box("Head", new Vector3(0, 5.45f, -Mathf.Sign(z) * 1.1f), new Vector3(0.45f, 0.14f, 0.7f), head, false, t);
                PointLight(t, new Vector3(0, 5.1f, -Mathf.Sign(z) * 1.1f), Palette.Hex(0xFF9A45), 18, 15);
            }
    }

    static void Bounds()
    {
        var t = Group("Bounds", Vector3.zero);
        foreach (var (p, s) in new[] { (new Vector3(0, 2, 27), new Vector3(100, 4, 1)), (new Vector3(0, 2, -27), new Vector3(100, 4, 1)), (new Vector3(-27, 2, 0), new Vector3(1, 4, 60)), (new Vector3(27, 2, 0), new Vector3(1, 4, 60)) })
        {
            var g = Box("Wall", p, s, M("Metal", Color.white), true, t);
            Object.DestroyImmediate(g.GetComponent<Renderer>());
        }
        // 가장자리 낮은 펜스 (보이는 경계)
        var rail = M("Rail", Palette.Hex(0x4B5563), 0.3f);
        Box("Rail S", new Vector3(0, 0.5f, -26.5f), new Vector3(54, 0.1f, 0.1f), rail, false, t);
        Box("Rail W", new Vector3(-26.5f, 0.5f, 0), new Vector3(0.1f, 0.1f, 53), rail, false, t);
        Box("Rail E", new Vector3(26.5f, 0.5f, 0), new Vector3(0.1f, 0.1f, 53), rail, false, t);
    }

    static void PointLight(Transform parent, Vector3 pos, Color c, float intensity, float range)
    {
        var go = new GameObject("Lamp Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    /// <summary>네온 간판: 어두운 판 + 빛나는 테두리(블룸) + 글자</summary>
    static void Sign(Transform parent, string text, Vector3 pos, float width, Color c)
    {
        var t = new GameObject("Sign " + text).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        float h = 1.1f;
        Box("Board", Vector3.zero, new Vector3(width, h, 0.12f), M("SignBoard", Palette.Hex(0x14171D), 0.4f), false, t);
        string glowName = "Glow" + ColorUtility.ToHtmlStringRGB(c);
        var glow = M(glowName, c, 0.5f, 5f);
        Box("Top", new Vector3(0, h / 2, -0.07f), new Vector3(width, 0.07f, 0.04f), glow, false, t);
        Box("Bottom", new Vector3(0, -h / 2, -0.07f), new Vector3(width, 0.07f, 0.04f), glow, false, t);
        Box("Left", new Vector3(-width / 2, 0, -0.07f), new Vector3(0.07f, h, 0.04f), glow, false, t);
        Box("Right", new Vector3(width / 2, 0, -0.07f), new Vector3(0.07f, h, 0.04f), glow, false, t);
        var cv = new GameObject("Text", typeof(RectTransform), typeof(Canvas));
        cv.transform.SetParent(t, false);
        cv.transform.localPosition = new Vector3(0, 0, -0.08f);
        cv.transform.localScale = Vector3.one * 0.01f;
        cv.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)cv.transform;
        rt.sizeDelta = new Vector2(width * 100, h * 100);
        var tx = new GameObject("Label", typeof(RectTransform), typeof(Text));
        tx.transform.SetParent(cv.transform, false);
        var trt = (RectTransform)tx.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var label = tx.GetComponent<Text>();
        label.font = font;
        label.fontSize = 72;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.color = Color.Lerp(c, Color.white, 0.55f);
    }

    static void Station(Transform parent, Vector3 pos, SeasonStat stat, string title, string game)
    {
        var t = new GameObject("Station " + title).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        var col = stat == SeasonStat.Rest ? Palette.Hazard : Palette.Of(stat);
        string n = "Station" + stat;
        Cyl("Pad", new Vector3(0, 0.07f, 0), new Vector3(2.6f, 0.02f, 2.6f), M(n + "Pad", col, 0.6f, 1.4f), false, t);
        Cyl("PadInner", new Vector3(0, 0.08f, 0), new Vector3(2.2f, 0.02f, 2.2f), M("PadInner", Palette.Hex(0x14171D), 0.5f), false, t);
        var gem = Box("Marker", new Vector3(0, 2.3f, 0), new Vector3(0.5f, 0.5f, 0.5f), M(n + "Gem", col, 0.7f, 3f), false, t);
        gem.transform.localRotation = Quaternion.Euler(45, 0, 45);
        var pivot = new GameObject("MarkerPivot").transform;
        pivot.SetParent(t, false);
        pivot.localPosition = new Vector3(0, 2.3f, 0);
        gem.transform.SetParent(pivot, true);
        var s = t.gameObject.AddComponent<Station>();
        s.stat = stat;
        s.title = title;
        s.game = game;
        s.ring = pivot;
    }

    // ---------------- 플레이어 ----------------
    static PlayerController Player(Vector3 at)
    {
        var root = new GameObject("Player");
        root.transform.position = at;
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.6f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.8f, 0);
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        var jersey = M("Jersey", Palette.Sodium, 0.3f);
        var navy = M("Navy", Palette.Hex(0x1B2340), 0.3f);
        var skin = M("Skin", Palette.Hex(0xE0A27A), 0.2f);
        var hair = M("Hair", Palette.Hex(0x1A1414), 0.2f);
        var shoe = M("Shoe", Palette.Chalk, 0.4f);
        // 키 1.68 m: 다리 0.72 · 몸통 0.51 · 머리 0.4 (웹판 고등학생과 같은 비율)
        const float Hip = 0.72f, Torso = 0.51f, Neck = Hip + Torso, ArmLen = 0.53f;
        Box("Torso", new Vector3(0, Hip + Torso / 2, 0), new Vector3(0.47f, Torso, 0.25f), jersey, false, body);
        Box("Stripe", new Vector3(0, Hip + Torso / 2, 0.126f), new Vector3(0.12f, Torso, 0.02f), navy, false, body);
        Box("Number", new Vector3(0, Hip + Torso * 0.55f, -0.126f), new Vector3(0.2f, 0.2f, 0.02f), navy, false, body);
        Box("Head", new Vector3(0, Neck + 0.2f, 0), new Vector3(0.42f, 0.4f, 0.4f), skin, false, body);
        Box("Hair", new Vector3(0, Neck + 0.41f, -0.03f), new Vector3(0.46f, 0.12f, 0.44f), hair, false, body);
        Box("Headband", new Vector3(0, Neck + 0.33f, 0), new Vector3(0.44f, 0.06f, 0.42f), M("Headband", Palette.Court, 0.3f), false, body);
        Box("Eye L", new Vector3(-0.09f, Neck + 0.2f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), hair, false, body);
        Box("Eye R", new Vector3(0.09f, Neck + 0.2f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), hair, false, body);
        Transform Limb(string name, Vector3 pivot, Vector3 size, Material m, Material end)
        {
            var p = new GameObject(name).transform;
            p.SetParent(body, false);
            p.localPosition = pivot;
            Box(name + " Mesh", new Vector3(0, -size.y / 2, 0), size, m, false, p);
            if (end) Box(name + " End", new Vector3(0, -size.y + 0.05f, 0.03f), new Vector3(size.x + 0.03f, 0.1f, size.z + 0.08f), end, false, p);
            return p;
        }
        var pc = root.AddComponent<PlayerController>();
        pc.body = body;
        pc.hip = Hip;
        pc.neck = Neck;
        pc.armLength = ArmLen;
        pc.legL = Limb("Leg L", new Vector3(-0.11f, Hip, 0), new Vector3(0.18f, Hip, 0.22f), navy, shoe);
        pc.legR = Limb("Leg R", new Vector3(0.11f, Hip, 0), new Vector3(0.18f, Hip, 0.22f), navy, shoe);
        pc.armL = Limb("Arm L", new Vector3(-0.3f, Neck - 0.065f, 0), new Vector3(0.13f, ArmLen, 0.14f), skin, null);
        pc.armR = Limb("Arm R", new Vector3(0.3f, Neck - 0.065f, 0), new Vector3(0.13f, ArmLen, 0.14f), skin, null);
        // 발밑 그림자 원 (어두운 곳에서도 위치가 보이게)
        var shadow = Cyl("Ground Ring", new Vector3(0, 0.03f, 0), new Vector3(0.85f, 0.005f, 0.85f), M("PlayerRing", Palette.Sodium, 0.5f, 1.2f), false, root.transform);
        shadow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return pc;
    }

    static Camera Camera(PlayerController player)
    {
        var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        go.tag = "MainCamera";
        var cam = go.GetComponent<Camera>();
        cam.fieldOfView = 45;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 140;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Palette.Hex(0x221A3A);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var rig = go.AddComponent<CameraRig>();
        rig.target = player.transform;
        rig.offset = new Vector3(0, 9f, -7.6f);
        go.transform.position = player.transform.position + rig.offset;
        go.transform.LookAt(player.transform.position + Vector3.up * 1.0f);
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
        const string path = "Assets/Settings/NightLeagueVolume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bloom = Add<Bloom>();
        bloom.intensity.Override(0.9f);
        bloom.threshold.Override(1.05f);
        bloom.scatter.Override(0.65f);
        Add<Vignette>().intensity.Override(0.28f);
        var ca = Add<ColorAdjustments>();
        ca.saturation.Override(10);
        ca.contrast.Override(12);
        ca.postExposure.Override(0.25f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        var go = new GameObject("Global Volume");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
    }

    static void Game(PlayerController player, Camera cam, Light sun)
    {
        var go = new GameObject("Game");
        go.AddComponent<GameLoop>();
        go.AddComponent<ActivityGame>();
        go.AddComponent<Sfx>();
        var hud = go.AddComponent<Hud>();
        hud.player = player;
        var dc = go.AddComponent<DayCycle>();
        dc.sun = sun;
        dc.cam = cam;
    }
}
