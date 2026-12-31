// 실행 중에 만드는 블록 사람 · 고양이 (캐릭터 모델 작업은 보류 중이라 시즌 모드와 같은 블록 스타일).
using UnityEngine;

public static class Figure
{
    /// <summary>단계별 키 배율 (고등학생 1.68 m 기준)</summary>
    public static float Scale(LifeRpg.Core.StageKey s) => s switch
    {
        LifeRpg.Core.StageKey.Baby => 0.48f,
        LifeRpg.Core.StageKey.Kinder => 0.62f,
        LifeRpg.Core.StageKey.Elementary => 0.76f,
        LifeRpg.Core.StageKey.Middle => 0.9f,
        LifeRpg.Core.StageKey.High => 1.0f,
        _ => 1.06f,
    };

    static Shader shader;
    static Material Mat(Color c)
    {
        shader ??= Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.25f);
        return m;
    }

    static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>모습 id(male-a … female-f)마다 다른 옷·머리 색</summary>
    public static Transform Person(string look, Transform parent, Vector3 pos, float yaw, float scale = 1.0f)
    {
        int h = Mathf.Abs((look ?? "x").GetHashCode());
        Color[] shirts = { Palette.Court, Palette.Social, Palette.Sense, Palette.Hazard, Palette.Strength, Palette.Hex(0x3DC7E0), Palette.Chalk, Palette.Hex(0xFF8FB0) };
        Color[] hairs = { Palette.Hex(0x1A1414), Palette.Hex(0x4A2E1E), Palette.Hex(0x8A5A2B), Palette.Hex(0xC9C2B8), Palette.Hex(0x2B1F3A) };
        bool female = look != null && look.StartsWith("female");
        var root = new GameObject("Person " + look).transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0, yaw, 0);
        root.localScale = Vector3.one * scale;
        var shirt = Mat(shirts[h % shirts.Length]);
        var pants = Mat(Palette.Hex(0x2A3142));
        var skin = Mat(Palette.Hex(0xE0A27A));
        var hair = Mat(hairs[(h / 7) % hairs.Length]);
        Box(root, new Vector3(-0.11f, 0.36f, 0), new Vector3(0.18f, 0.72f, 0.22f), pants);
        Box(root, new Vector3(0.11f, 0.36f, 0), new Vector3(0.18f, 0.72f, 0.22f), pants);
        Box(root, new Vector3(0, 0.975f, 0), new Vector3(0.47f, 0.51f, 0.25f), shirt);
        Box(root, new Vector3(-0.3f, 0.96f, 0), new Vector3(0.13f, 0.53f, 0.14f), skin);
        Box(root, new Vector3(0.3f, 0.96f, 0), new Vector3(0.13f, 0.53f, 0.14f), skin);
        Box(root, new Vector3(0, 1.43f, 0), new Vector3(0.42f, 0.4f, 0.4f), skin);
        Box(root, new Vector3(0, 1.64f, -0.03f), new Vector3(0.46f, 0.12f, 0.44f), hair);
        if (female) Box(root, new Vector3(0, 1.38f, -0.2f), new Vector3(0.46f, 0.5f, 0.08f), hair);
        var eye = Mat(Palette.Hex(0x1A1414));
        Box(root, new Vector3(-0.09f, 1.43f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), eye);
        Box(root, new Vector3(0.09f, 1.43f, 0.201f), new Vector3(0.06f, 0.08f, 0.01f), eye);
        return root;
    }

    public static Transform Cat(Transform parent, Vector3 pos, Color fur)
    {
        var root = new GameObject("Cat").transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        var m = Mat(fur);
        Box(root, new Vector3(0, 0.3f, 0), new Vector3(0.36f, 0.3f, 0.7f), m);
        Box(root, new Vector3(0, 0.55f, 0.38f), new Vector3(0.34f, 0.3f, 0.3f), m);
        Box(root, new Vector3(-0.1f, 0.74f, 0.38f), new Vector3(0.08f, 0.12f, 0.06f), m);
        Box(root, new Vector3(0.1f, 0.74f, 0.38f), new Vector3(0.08f, 0.12f, 0.06f), m);
        foreach (var (x, z) in new[] { (-0.12f, 0.25f), (0.12f, 0.25f), (-0.12f, -0.25f), (0.12f, -0.25f) })
            Box(root, new Vector3(x, 0.08f, z), new Vector3(0.08f, 0.16f, 0.08f), m);
        var tail = Box(root, new Vector3(0, 0.5f, -0.42f), new Vector3(0.06f, 0.4f, 0.06f), m);
        tail.transform.localRotation = Quaternion.Euler(-30, 0, 0);
        var eye = Mat(Palette.Hex(0x222222));
        Box(root, new Vector3(-0.08f, 0.6f, 0.535f), new Vector3(0.05f, 0.05f, 0.01f), eye);
        Box(root, new Vector3(0.08f, 0.6f, 0.535f), new Vector3(0.05f, 0.05f, 0.01f), eye);
        return root;
    }

    /// <summary>줍기 아이템: 코인(노랑 원반) 또는 별(빛나는 큐브)</summary>
    public static Transform Pickup(Transform parent, Vector3 pos, bool star)
    {
        var go = GameObject.CreatePrimitive(star ? PrimitiveType.Cube : PrimitiveType.Cylinder);
        Object.Destroy(go.GetComponent<Collider>());
        go.name = star ? "Star" : "Coin";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos + Vector3.up * 0.5f;
        go.transform.localScale = star ? Vector3.one * 0.34f : new Vector3(0.42f, 0.04f, 0.42f);
        var m = Mat(star ? Palette.Hazard : Palette.Hex(0xFFC23A));
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", (star ? Palette.Hazard : Palette.Hex(0xFF9A20)) * (star ? 3f : 1.2f));
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!star) go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        return go.transform;
    }
}
