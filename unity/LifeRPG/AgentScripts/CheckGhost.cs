// 가려진 주인공의 실루엣 검사 (Play 모드의 Life 씬): HeroGhost.cs
//   CheckGhost.Shots [폴더, 시간대(0 낮 2 저녁), 화질(0 1 2), 자리 이름들("" 전부)]  같은 자리를 끈 것 · 켠 것으로 찍고 가려진 비율을 적는다
//   CheckGhost.Rules [폴더]   켜지는 때와 꺼지는 때, 부드럽게 바뀌는지, 제 몸에는 안 생기는지
//   CheckGhost.Fps [화질]     같은 자리에서 끔/켬을 번갈아 재기
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Threading.Tasks;
using LifeRpg.Core; using UnityEditor; using UnityEngine;

public static class CheckGhost
{
    static LifeGame G => LifeGame.I;
    // 이름, 시기, 집 안인지, 선 자리 x z, 카메라가 보는 방향, 위아래 각
    static readonly (string name, string stage, bool home, float x, float z, float yaw, float pitch)[] Spots =
    {
        ("bench", "kinder", false, -3.9f, -18.6f, 0, 12), ("bench-high", "high", false, -3.9f, -18.6f, 0, 12),
        ("wall", "kinder", false, -46.85f, -30.65f, 0, 12), ("wall-high", "high", false, -46.85f, -30.65f, 0, 12),
        ("flower", "kinder", false, -40f, -29.65f, 0, 12), ("flower-high", "high", false, -40f, -29.65f, 0, 12),
        ("kiosk-high", "high", false, 19f, 18.7f, 0, 12),
        ("home-door", "kinder", true, 5.15f, 1.15f, 60, 12), ("home-door-high", "high", true, 5.15f, 1.15f, 60, 12),
        ("tree", "high", false, -40.3f, -25.8f, 0, 12), ("fence", "high", false, -42f, 16.4f, 0, 15), ("fence-bench", "kinder", false, -30.5f, 15.7f, 0, 12), ("open", "high", false, 0, -14, 0, 14),
    };

    static void Size(int w, int h)
    {
        const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var A = typeof(Editor).Assembly; var T = A.GetType("UnityEditor.GameView"); var gv = EditorWindow.GetWindow(T, false, null, false);
        var sizesT = A.GetType("UnityEditor.GameViewSizes"); var inst = typeof(ScriptableSingleton<>).MakeGenericType(sizesT).GetProperty("instance").GetValue(null);
        var grp = sizesT.GetProperty("currentGroup").GetValue(inst); var gT = grp.GetType(); var sT = A.GetType("UnityEditor.GameViewSize");
        int n = (int)gT.GetMethod("GetTotalCount").Invoke(grp, null);
        for (int i = 0; i < n; i++) { var g = gT.GetMethod("GetGameViewSize").Invoke(grp, new object[] { i }); if ((int)sT.GetProperty("width").GetValue(g) == w && (int)sT.GetProperty("height").GetValue(g) == h) { T.GetProperty("selectedSizeIndex", BF).SetValue(gv, i); break; } }
        gv.Repaint();
    }
    static async Task Frames(int n) { int to = Time.frameCount + n; while (Time.frameCount < to) await Task.Yield(); }
    static async Task Begin(string stage, int slot)
    {
        string tmp = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/CheckGhost")); Directory.CreateDirectory(tmp); G.UseStore(new SaveStore(tmp));
        var s = SaveData.FreshRun("하늘", "male-a", null, new System.Random(5)); var k = LifeRpg.Core.Rules.ParseStage(stage);
        s.Character.Xp = (LifeRpg.Core.Rules.StageOf(k).MinLevel - 1) * 100 + 30; s.Character.Turn = slot; s.EventDay = 99; s.StorySets.Add("height-line"); s.Camera.View = CameraView.Near;
        G.Begin(s);
        for (int i = 0; i < 400 && (G.State != LifeGame.Mode.Play || G.CardsOpen || i < 30); i++) { if (G.CardsOpen) G.NextCard(); await Frames(1); }
        if (slot == 2) await Task.Delay(1200);   // 하늘이 저녁으로 바뀌는 시간
    }
    static async Task Put(float x, float z, float yaw, float pitch, bool home)
    {
        if (home != G.Inside) { if (home) G.EnterHouse(); else G.LeaveHouse(); await Task.Delay(300); }
        var at = new Vector3(x, 0.06f, z); if (home) at += new Vector3(-300, 0, 0);
        G.player.Teleport(at); G.player.transform.rotation = Quaternion.Euler(0, yaw, 0);
        G.lifeCam.Snap(G.player.transform.localScale.x, yaw);
        typeof(LifeCamera).GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(G.lifeCam, pitch);
        await Frames(12);
    }

    public static async Task<string> Shots(string folder, int slot, int tier, string only)
    {
        Directory.CreateDirectory(folder); Size(1280, 720); LifeQuality.Set(tier); var sb = new StringBuilder(); string now = "";
        foreach (var q in Spots)
        {
            if (only != "" && !only.Split(' ').Contains(q.name)) continue;
            if (now != q.stage) { now = q.stage; await Begin(q.stage, slot); }
            await Put(q.x, q.z, q.yaw, q.pitch, q.home);
            foreach (bool on in new[] { false, true })
            {
                G.Ghost.On = on; await Task.Delay(on ? 900 : 120);
                ScreenCapture.CaptureScreenshot($"{folder}/{q.name}-{slot}-q{tier}-{(on ? "after" : "before")}.png"); await Frames(3);
            }
            sb.Append($"{q.name} 가림 {G.Ghost.Hidden:P0} 진하기 {G.Ghost.Shown:0.00} 자리 {G.player.transform.position - (q.home ? new Vector3(-300, 0, 0) : default):F1} | ");
        }
        return sb.ToString();
    }

    public static async Task<string> Rules(string folder)
    {
        Size(1280, 720); LifeQuality.Set(2); var sb = new StringBuilder(); int bad = 0;
        void Ok(bool ok, string s) { if (!ok) bad++; sb.AppendLine((ok ? "ok   " : "FAIL ") + s); }
        await Begin("high", 0); var g = G.Ghost; g.On = true;
        var k = Spots.First(s => s.name == "kiosk-high");
        // 탁 트인 곳: 걷고 돌고 손을 흔들어도 제 몸에는 안 생긴다
        float most = 0, hid = 0; await Put(0, -14, 0, 14, false);
        for (int yaw = 0; yaw < 360; yaw += 30) { G.lifeCam.Snap(1, yaw); G.player.AutoMove = Vector2.up; for (int i = 0; i < 12; i++) { await Frames(1); hid = Mathf.Max(hid, g.Hidden); most = Mathf.Max(most, g.Shown); } G.player.AutoMove = null; G.player.Teleport(new Vector3(0, 0.06f, -14)); G.player.Wave(); await Frames(20); hid = Mathf.Max(hid, g.Hidden); most = Mathf.Max(most, g.Shown); }
        Ok(most < 0.01f, $"탁 트인 곳에서 열두 방향으로 걷기 · 손 흔들기: 가림 최대 {hid:P1}, 진하기 최대 {most:0.000}");
        // 나타남 · 사라짐: 프레임마다 바뀌는 양
        async Task<(float jump, float time, float end)> Follow(Func<bool> done) { float last = g.Shown, jump = 0, t0 = Time.realtimeSinceStartup; while (!done() && Time.realtimeSinceStartup - t0 < 3) { await Frames(1); float d = Mathf.Abs(g.Shown - last) / Mathf.Max(Time.deltaTime, 0.004f); jump = Mathf.Max(jump, d); last = g.Shown; } return (jump, Time.realtimeSinceStartup - t0, g.Shown); }
        var at = new Vector3(k.x, 0.06f, k.z); G.player.Teleport(at); G.lifeCam.Snap(1, 0);
        var up = await Follow(() => g.Shown > 0.9f); Ok(up.end > 0.9f && up.jump < 12, $"매점 뒤로: {up.time:0.00}초에 {up.end:0.00}, 가장 빠를 때 초당 {up.jump:0.0}");
        float lo = 1, hi = 0; for (int i = 0; i < 120; i++) { await Frames(1); lo = Mathf.Min(lo, g.Shown); hi = Mathf.Max(hi, g.Shown); } Ok(hi - lo < 0.12f, $"가만히 서 있을 때 흔들림 {hi - lo:0.000}");
        G.player.Teleport(new Vector3(0, 0.06f, -14)); G.lifeCam.Snap(1, 0);
        var down = await Follow(() => g.Shown <= 0); Ok(down.end <= 0 && down.jump < 12, $"트인 곳으로: {down.time:0.00}초에 {down.end:0.00}");
        // 꺼져야 할 때
        async Task Off(string what, Func<Task> go, Func<Task> back)
        {
            G.player.Teleport(at); G.lifeCam.Snap(1, 0); await Task.Delay(700); float was = g.Shown;
            await go(); await Frames(4); bool off = !g.Walking; float s = g.Shown, worst = s; for (int i = 0; i < 30; i++) { await Frames(1); worst = Mathf.Max(worst, g.Shown); }
            Ok(was > 0.5f && off && worst == 0, $"{what}: {was:0.00} → {worst:0.00}"); await back(); await Task.Delay(300);
            for (int i = 0; i < 300 && G.State != LifeGame.Mode.Play; i++) { while (G.CardsOpen) { G.NextCard(); await Frames(2); } await Frames(2); }
        }
        await Off("1인칭", async () => { G.lifeCam.SetView(CameraView.First); await Frames(2); }, async () => { G.lifeCam.SetView(CameraView.Near); await Frames(2); });
        var mg = Activities.GameFor("basketball", JsRandom.FromString("g"), G.Session.Data);
        await Off("자유투", async () => { G.FreeThrow.Begin((FreeThrowGame)mg, G.player, "자유투", "", _ => { }); await Frames(2); }, async () => { Shut(G.FreeThrow); await Frames(3); });
        await Off("대화", async () => { G.StartTalk("baker"); await Frames(2); }, async () => { Shut(G.Talk); G.CloseModal(); await Frames(3); });
        await Off("메뉴", async () => { typeof(LifeGame).GetMethod("ShowMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(G, null); await Frames(2); }, async () => { G.CloseModal(); await Frames(2); });
        sb.Insert(0, $"실패 {bad}\n"); return sb.ToString();
    }
    static void Shut(object v) => v.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null).Invoke(v, null);

    /// <summary>가려진 자리(실루엣을 그리는 때)와 트인 자리에서 끔 · 켬을 번갈아 재서 시간을 견준다 (1920x1080, 저녁)</summary>
    public static async Task<string> Fps(int tier)
    {
        Size(1920, 1080); LifeQuality.Set(tier); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; await Begin("high", 2); await Task.Delay(800);
        var sb = new StringBuilder($"화질 {tier}: ");
        foreach (var name in new[] { "open", "wall-high", "kiosk-high", "fence" })
        {
            var q = Spots.First(s => s.name == name); await Put(q.x, q.z, q.yaw, q.pitch, q.home);
            float drawn = 0; var ms = new[] { new List<float>(), new List<float>() };
            for (int r = 0; r < 8; r++) for (int o = 0; o < 2; o++) { int on = (r + o) % 2; G.Ghost.On = on == 1; await Task.Delay(on == 1 ? 350 : 60); await Frames(8); for (int i = 0; i < 70; i++) { await Frames(1); ms[on].Add(Time.unscaledDeltaTime * 1000); } if (on == 1) drawn = G.Ghost.Shown; }
            string S(List<float> l) { l.Sort(); return $"{1000 / l.Average():0} fps (느린 5% {1000 / l[(int)(l.Count * 0.95f)]:0}, 가운데 {l[l.Count / 2]:0.00} ms)"; }
            sb.Append($"\n  {name} 끔 {S(ms[0])} · 켬 {S(ms[1])} 진하기 {drawn:0.00}");
        }
        return sb.ToString();
    }
}
