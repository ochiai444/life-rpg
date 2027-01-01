// HUD 왼쪽 위 얼굴: 지금 시기의 주인공 피규어를 멀리 떨어진 곳에 잠깐 세워 한 장 찍는다.
// 찍는 동안만 낮의 빛으로 바꾸므로 밤에 시작해도 얼굴이 어둡지 않다.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HudPortrait
{
    static readonly Vector3 Booth = new(0, -400, 0);

    public static RenderTexture Take(HeroRig hero, Light sun, RenderTexture into)
    {
        if (!into) into = new RenderTexture(256, 288, 24, RenderTextureFormat.ARGB32) { name = "Hero Portrait", antiAliasing = 4 };
        var body = Object.Instantiate(hero.gameObject);
        body.name = "Portrait";
        body.transform.SetParent(null);
        body.transform.SetPositionAndRotation(Booth, Quaternion.Euler(0, 180 - 14, 0));
        body.transform.localScale = Vector3.one;
        body.SetActive(true);
        foreach (var r in body.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        var rig = body.GetComponent<HeroRig>();
        float face = rig.head ? rig.head.position.y + rig.headTop * 0.36f : Booth.y + 1.35f;

        var go = new GameObject("Portrait Camera");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = 24;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 10;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Palette.Hex(0x1B2233);
        cam.targetTexture = into;
        go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
        go.transform.position = new Vector3(Booth.x, face + 0.16f, Booth.z - 3.05f);
        go.transform.LookAt(new Vector3(Booth.x, face + 0.03f, Booth.z));

        // 빛을 잠깐 바꿨다가 그대로 돌려놓는다
        Color sky = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
        bool fog = RenderSettings.fog;
        var rot = sun ? sun.transform.rotation : Quaternion.identity;
        Color sc = sun ? sun.color : Color.white;
        float si = sun ? sun.intensity : 0;
        var sh = sun ? sun.shadows : LightShadows.None;
        RenderSettings.ambientSkyColor = Palette.Hex(0xB8C4DC);
        RenderSettings.ambientEquatorColor = Palette.Hex(0x9AA0B0);
        RenderSettings.ambientGroundColor = Palette.Hex(0x6E6A68);
        RenderSettings.fog = false;
        if (sun) { sun.transform.rotation = Quaternion.Euler(32, 28, 0); sun.color = Palette.Hex(0xFFF0DC); sun.intensity = 1.5f; sun.shadows = LightShadows.None; }
        try { cam.Render(); }
        finally
        {
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = gr;
            RenderSettings.fog = fog;
            if (sun) { sun.transform.rotation = rot; sun.color = sc; sun.intensity = si; sun.shadows = sh; }
            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(body);
        }
        return into;
    }
}
