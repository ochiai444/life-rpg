// 본편 카메라 자동 검사 (에디터 Play 모드, Life 씬). 가상 키보드 · 마우스 · 게임패드로 실제 입력처럼 움직여 본다:
//   unity command script run --file AgentScripts/CheckCamera.cs --entry CheckCamera.Controls --timeout 120 --project-path .
//   … CheckCamera.Walls (--args '["baby"]') : 벽 가까이 여러 자리 · 방향에서 카메라가 벽 속이거나 벽 너머인지
//   … CheckCamera.Turn (--args '["baby"]') : 벽 앞에서 천천히 한 바퀴 돌 때 몸이 사라지는 프레임과 어깨가 바뀌는 횟수 (예전 방식과 비교)
//   … CheckCamera.Scenes : 1인칭으로 말 걸기 · 줍기 · 게시판 · 전용 카메라(대화 · 책 · 자유투 · 이야기) 뒤에 돌아오는지
//   … CheckCamera.Pointer : Alt · 클릭 · 창 전환 · 메뉴 뒤에 커서가 풀리고 잠기는 규칙. 커서가 풀려 있으면 마우스로 시점이 안 도는지
// Controls · Pointer 의 마우스는 커서가 잠겨야 먹으므로 에디터 창이 앞에 있어야 한다 (아니면 FAIL 로 알린다).
// 원래 저장은 건드리지 않는다 (TryCamera 처럼 Temp 폴더에 저장).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class CheckCamera
{
    static LifeGame G => LifeGame.I;
    static LifeCamera L => G.lifeCam;
    static Keyboard kb; static Mouse mouse; static Gamepad pad;
    static readonly List<string> log = new();
    static int fails;
    static void Ok(bool ok, string what) { if (!ok) fails++; log.Add((ok ? "  ok  " : "FAIL  ") + what); }

    static async Task Frames(int n) { int to = Time.frameCount + n; while (Time.frameCount < to) await Task.Yield(); }
    static async Task Key(params Key[] keys) { InputSystem.QueueStateEvent(kb, new KeyboardState(keys)); await Frames(2); InputSystem.QueueStateEvent(kb, new KeyboardState()); await Frames(3); }
    static async Task Move(Vector2 delta, float scroll = 0, params Key[] held)
    {
        InputSystem.QueueStateEvent(kb, new KeyboardState(held)); await Frames(3);
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = delta, scroll = new Vector2(0, scroll) }); await Frames(2);
        InputSystem.QueueStateEvent(mouse, new MouseState()); await Frames(2);
    }

    static async Task<string> Run(Func<Task> body)
    {
        if (!Application.isPlaying || !G) return "Play 모드의 Life 씬에서 실행하세요";
        log.Clear(); fails = 0;
        var s = InputSystem.settings;
        var bg = s.backgroundBehavior; var ed = s.editorInputBehaviorInPlayMode;
        var off = InputSystem.devices.Where(d => d.enabled && (d is Mouse || d is Keyboard || d is Gamepad)).ToList();
        try
        {
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            foreach (var d in off) InputSystem.DisableDevice(d);
            kb = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>(); pad = InputSystem.AddDevice<Gamepad>();
            kb.MakeCurrent(); mouse.MakeCurrent();
            await body();
        }
        catch (Exception e) { fails++; log.Add("FAIL  예외 " + e); }
        finally
        {
            foreach (InputDevice d in new InputDevice[] { kb, mouse, pad }) if (d != null) InputSystem.RemoveDevice(d);
            foreach (var d in off) InputSystem.EnableDevice(d);
            foreach (var d in off) d.MakeCurrent();
            s.backgroundBehavior = bg; s.editorInputBehaviorInPlayMode = ed;
            G.player.AutoMove = null;
        }
        return $"실패 {fails}\n" + string.Join("\n", log);
    }

    static async Task Start(string stage, CameraView v)
    {
        typeof(LifeGame).GetProperty(nameof(LifeGame.Store)).SetValue(G, new SaveStore(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "life-camera-save"))));
        var save = SaveData.FreshRun("검사", "male-a", null, new System.Random(7));
        while (Rules.Id(Rules.StageOf(save.Character).Key) != stage) save.Character.Xp += Rules.XpPerLevel;
        if (stage == "kinder") save.Character.Xp = 3 * Rules.XpPerLevel;   // 이야기는 Lv 4 부터
        save.Camera.View = v;
        G.Begin(save);
        await Frames(5);
        while (G.CardsOpen) { G.NextCard(); await Frames(2); }
        await Frames(10);
    }

    static Vector2 Middle => new(Camera.main.pixelWidth * 0.5f, Camera.main.pixelHeight * 0.5f);
    static bool Locked => Cursor.lockState == CursorLockMode.Locked && !Cursor.visible;
    static async Task Click(Vector2 at, Vector2 jump = default)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = at }); await Frames(2);
        InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = jump }.WithButton(MouseButton.Left)); await Frames(2);
        InputSystem.QueueStateEvent(mouse, new MouseState { position = at }); await Frames(3);
    }
    /// <summary>빈 곳을 클릭해 커서를 잠그고, 마우스가 시점에 먹을 때까지 기다린다</summary>
    static async Task Grab()
    {
        if (!Locked) await Click(Middle);
        for (int i = 0; i < 60 && !L.MouseLook; i++) await Frames(1);
        if (!L.MouseLook) throw new Exception("커서가 잠기지 않음 (에디터 창을 앞에 두세요. 앞에 있음: " + Application.isFocused + ")");
    }

    public static Task<string> Pointer() => Run(async () =>
    {
        await Start("high", CameraView.Near); await Grab();
        Ok(Locked, "빈 곳을 클릭하면 잠긴다");
        async Task<bool> Still(string why)
        {
            float y = L.Yaw, p = L.Pitch; double z = L.Prefs.ZoomNear;
            await Move(new Vector2(300, 120), 1); await Move(new Vector2(-90, 50));
            bool ok = L.Yaw == y && L.Pitch == p && L.Prefs.ZoomNear == z && !Locked;
            Ok(ok, why); return ok;
        }
        await Key(UnityEngine.InputSystem.Key.LeftAlt); await Frames(20);
        await Still("Alt 를 눌렀다 떼도 커서가 나온 채, 마우스와 휠이 시점을 안 움직인다");
        InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = new Vector2(1, 0) }); float yaw = L.Yaw; await Frames(12);
        InputSystem.QueueStateEvent(pad, new GamepadState()); await Frames(3);
        Ok(Mathf.DeltaAngle(yaw, L.Yaw) > 0.5f, "커서가 나와 있어도 게임패드 스틱은 돈다");
        await Click(new Vector2(Middle.x, Camera.main.pixelHeight + 15)); await Still("제목 줄(화면 위쪽 밖)을 클릭해도 안 잠긴다");
        await Click(new Vector2(-5, Middle.y)); await Still("창 테두리(화면 왼쪽 밖)를 클릭해도 안 잠긴다");
        var bag = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).First(b => b.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text.Contains("가방")));
        var c = new Vector3[4]; ((RectTransform)bag.transform).GetWorldCorners(c);
        await Click((c[0] + c[2]) / 2); Ok(G.ModalOpen && !Locked, "가방 버튼은 눌리고 안 잠긴다");
        await Key(UnityEngine.InputSystem.Key.Escape); await Frames(5);
        Ok(G.State == LifeGame.Mode.Play && !Locked, "Alt 로 꺼낸 뒤 메뉴를 닫으면 커서가 그대로 나와 있다");
        float y0 = L.Yaw, p0 = L.Pitch; var at = G.player.transform.position;
        await Click(Middle, new Vector2(600, -400)); await Frames(3);
        Ok(Locked && L.Yaw == y0 && L.Pitch == p0, "빈 곳을 클릭하면 다시 잠기고, 그때의 큰 이동량에 시점이 안 튄다");
        Ok(G.State == LifeGame.Mode.Play && !G.ModalOpen && (G.player.transform.position - at).magnitude < 0.05f, "그 클릭으로 게임 행동은 없다");
        await Grab(); y0 = L.Yaw; await Move(new Vector2(100, 0)); Ok(Mathf.Abs(Mathf.DeltaAngle(y0, L.Yaw) - 9) < 0.1f, "잠긴 뒤에는 마우스가 다시 먹는다");
        await Key(UnityEngine.InputSystem.Key.B); bool open = G.ModalOpen && !Locked; await Key(UnityEngine.InputSystem.Key.LeftAlt);
        await Key(UnityEngine.InputSystem.Key.Escape); await Frames(3);
        Ok(open && Locked, "잠긴 채 연 메뉴는 닫으면 스스로 잠긴다 (메뉴 안에서 누른 Alt 는 치지 않는다)");
        typeof(LifeCamera).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(L, new object[] { false }); await Frames(20);
        await Still("다른 창에 갔다 오면 안 잠긴 채로 있다 (창 전환 신호를 흉내 냄)");
        await Click(new Vector2(Middle.x, Camera.main.pixelHeight + 15)); await Still("돌아와 제목 줄을 눌러도 안 잠긴다");
        await Click(Middle); Ok(Locked, "돌아와 게임 화면을 누르면 잠긴다");
        foreach (bool freed in new[] { false, true })
        {
            await Grab(); if (freed) await Key(UnityEngine.InputSystem.Key.LeftAlt);
            typeof(LifeGame).GetMethod("StartTalk", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(G, new object[] { "stage", new List<ResidentStory>() });
            await Frames(8); bool talk = G.Talk.Open && !Locked;
            await Click(Middle); await Key(UnityEngine.InputSystem.Key.Escape);
            for (int i = 0; i < 400 && G.State != LifeGame.Mode.Play; i++) { while (G.CardsOpen) { G.NextCard(); await Frames(2); } await Frames(2); }
            await Frames(4); Ok(talk && Locked == !freed, freed ? "Alt 로 꺼낸 뒤의 대화가 끝나면 그대로 나와 있다" : "대화가 끝나면 스스로 잠긴다");
        }
    });

    static SkinnedMeshRenderer[] Skins => G.player.hero.GetComponentsInChildren<SkinnedMeshRenderer>();
    static bool HeadHidden => Skins.Any(r => r.name.Contains("no head")) && Skins.Any(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
    static bool Normal => Skins.Length == 1 && Skins[0].shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On;

    public static Task<string> Controls() => Run(async () =>
    {
        await Start("high", CameraView.Near); await Grab();
        var names = new List<CameraView>();
        for (int i = 0; i < 3; i++) { await Key(UnityEngine.InputSystem.Key.V); names.Add(L.View); }
        Ok(names.SequenceEqual(new[] { CameraView.Far, CameraView.First, CameraView.Near }), "V 순서: " + string.Join(" → ", names));
        InputSystem.QueueStateEvent(pad, new GamepadState(GamepadButton.Select)); await Frames(3);
        InputSystem.QueueStateEvent(pad, new GamepadState()); await Frames(3);
        Ok(L.View == CameraView.Far, "게임패드 Select → " + L.View);
        Ok(G.Store.Load().Data.Camera.View == CameraView.Far, "고른 시점이 파일에 저장됨");
        InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = new Vector2(1, 0) }); float y0 = L.Yaw; await Frames(12);
        InputSystem.QueueStateEvent(pad, new GamepadState()); await Frames(3);
        Ok(Mathf.DeltaAngle(y0, L.Yaw) > 0.5f, $"오른쪽 스틱 회전 {Mathf.DeltaAngle(y0, L.Yaw):F1}°");

        L.SetView(CameraView.Near); await Frames(3);
        float y = L.Yaw, p = L.Pitch;
        await Move(new Vector2(100, 40));
        Ok(Mathf.Abs(Mathf.DeltaAngle(y, L.Yaw) - 9) < 0.1f && p - L.Pitch > 3, $"버튼 없이 마우스: 옆 {Mathf.DeltaAngle(y, L.Yaw):F1}°, 위 {p - L.Pitch:F1}°");
        L.Prefs.InvertY = true; L.Prefs.Sensitivity = 2; y = L.Yaw; p = L.Pitch;
        await Move(new Vector2(100, 40));
        Ok(Mathf.Abs(Mathf.DeltaAngle(y, L.Yaw) - 18) < 0.1f && L.Pitch > p, $"감도 2 · 반전: 옆 {Mathf.DeltaAngle(y, L.Yaw):F1}°, 위 {p - L.Pitch:F1}°");
        L.Prefs.InvertY = false; L.Prefs.Sensitivity = 1;
        await Key(UnityEngine.InputSystem.Key.B); y = L.Yaw;
        bool open = G.ModalOpen, cur = Cursor.visible;
        await Move(new Vector2(100, 0));
        Ok(open && cur && Mathf.Abs(Mathf.DeltaAngle(y, L.Yaw)) < 0.01f, "가방: 커서가 나오고 시점은 멈춤");
        await Key(UnityEngine.InputSystem.Key.Escape);
        await Key(UnityEngine.InputSystem.Key.Escape);
        Ok(G.ModalOpen, "Esc 메뉴 열림"); await Key(UnityEngine.InputSystem.Key.Escape); await Grab();
        double z = L.Prefs.ZoomNear; await Move(Vector2.zero, 1); await Move(Vector2.zero, 1);
        Ok(L.Prefs.ZoomNear < z, $"휠 위 = 가까이 {z:F2} → {L.Prefs.ZoomNear:F2}");
        for (int i = 0; i < 12; i++) await Move(Vector2.zero, -3);
        Ok(Math.Abs(L.Prefs.ZoomNear - 1.6) < 0.01, $"휠 끝 {L.Prefs.ZoomNear:F2}");
        L.Prefs.ZoomNear = 1; await Task.Delay(1000);

        // W · D 가 화면에서 어느 쪽인지
        var cam = Camera.main.transform;
        foreach (CameraView v in Enum.GetValues(typeof(CameraView)))
            foreach (float yaw in new[] { 0f, 130f })
                foreach (var (k, label) in new[] { (UnityEngine.InputSystem.Key.W, "W"), (UnityEngine.InputSystem.Key.D, "D") })
                {
                    G.player.Teleport(new Vector3(0, 0.1f, -14)); L.SetView(v); L.Snap(1, yaw); await Frames(4);
                    var a = G.player.transform.position; var right = cam.right; var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                    InputSystem.QueueStateEvent(kb, new KeyboardState(k)); await Task.Delay(260);
                    var d = G.player.transform.position - a; d.y = 0; d.Normalize();
                    InputSystem.QueueStateEvent(kb, new KeyboardState()); await Frames(3);
                    float f = Vector3.Dot(d, fwd), r = Vector3.Dot(d, right);
                    bool ok = k == UnityEngine.InputSystem.Key.D ? r > 0.95f : f > 0.95f;
                    Ok(ok, $"{v} {yaw}° {label}: 화면 안쪽 {f:F2}, 오른쪽 {r:F2}");
                }
    });

    /// <summary>머리와 가슴이 화면 안에 있고 벽에 가리지 않는다</summary>
    static bool Seen(Camera cam, float s)
    {
        foreach (var t in new[] { G.player.hero.head.TransformPoint(0, 0.28f, 0), G.player.transform.position + Vector3.up * 0.8f * s })
        {
            var v = cam.WorldToViewportPoint(t); var c = cam.transform.position;
            if (v.z < cam.nearClipPlane || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) return false;
            if (Physics.RaycastAll(c, t - c, (t - c).magnitude, LifeCamera.Solid, QueryTriggerInteraction.Ignore).Any(x => !(x.collider is CharacterController))) return false;
        }
        return true;
    }

    static List<(Vector3 p, float yaw)> WallSpots()
    {
        var player = G.player; var cc = player.GetComponent<CharacterController>();
        float s = player.transform.localScale.x, r = cc.radius * s;
        var center = G.InHome ? G.homeOrigin : Vector3.zero;
        float half = G.InHome ? 7 : 50;
        // 벽에 바짝 붙은 자리: 아무 데서나 옆으로 쏘아 맞은 벽 앞
        var rnd = new System.Random(3); var at = new List<(Vector3 p, float yaw)>();
        for (int i = 0; i < 4000 && at.Count < 20; i++)
        {
            var o = center + new Vector3((float)(rnd.NextDouble() * 2 - 1) * half, 0.7f, (float)(rnd.NextDouble() * 2 - 1) * half);
            var dir = Quaternion.Euler(0, rnd.Next(360), 0) * Vector3.forward;
            if (!Physics.Raycast(o, dir, out var h, 12, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.1f || h.collider is CharacterController) continue;
            var p = h.point + h.normal * (r + 0.04f); p.y = 0.05f;
            if (Physics.CheckCapsule(p + Vector3.up * (r + 0.05f), p + Vector3.up * (cc.height * s - r), r * 0.98f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 1)) continue;
            at.Add((p, Quaternion.LookRotation(-h.normal).eulerAngles.y));
        }
        return at;
    }

    public static Task<string> Turn(string stage = "high") => Run(async () =>
    {
        await Start(stage, CameraView.Near);   // 마우스 대신 축을 바로 돌린다: 창이 뒤에 있어도 잴 수 있다
        var axis = typeof(LifeCamera).GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic);
        float s = G.player.transform.localScale.x, keep = L.settings.shoulderSwap;
        var at = WallSpots().Where((_, i) => i % 3 == 0).ToList();
        var cam = Camera.main.transform;
        try
        {
            foreach (float swap in new[] { 0f, keep })
            {
                L.settings.shoulderSwap = swap;
                int n = 0, hidden = 0, unseen = 0, flips = 0; float jump = 0;
                foreach (var (p, wall) in at)
                {
                    G.player.Teleport(p); L.Snap(s, wall); await Frames(3);
                    float t = 0, last = L.Side; int dir = 0; var was = cam.position;
                    while (t < 360)
                    {
                        float step = Mathf.Min(Time.deltaTime, 0.05f) * 150; t += step;   // 초당 150°
                        axis.SetValue(L, Mathf.Repeat(L.Yaw + step, 360));
                        await Frames(1);
                        n++;
                        if ((cam.position - G.player.hero.head.TransformPoint(0, 0.28f, 0)).magnitude < 0.62f * s) { hidden++; unseen++; } else if (!Seen(Camera.main, s)) unseen++;
                        float d = L.Side - last; last = L.Side;
                        int now = Mathf.Abs(d) < 0.002f ? dir : d > 0 ? 1 : -1;
                        if (now != dir) { flips++; dir = now; }
                        jump = Mathf.Max(jump, (cam.position - was).magnitude / s); was = cam.position;
                    }
                }
                log.Add($"  --  {stage} {(swap == 0 ? "예전" : "지금")}: {at.Count}바퀴 {n}프레임 중 몸을 숨김 {hidden} ({100f * hidden / n:F1}%), 머리나 몸이 안 보임 {100f * unseen / n:F1}%, 어깨 바뀜 {flips}, 한 프레임 최대 이동 {jump:F2} m");
            }
        }
        finally { L.settings.shoulderSwap = keep; }
    });

    public static Task<string> Walls(string stage = "high", float swap = -1) => Run(async () =>
    {
        await Start(stage, CameraView.Near);
        float keep = L.settings.shoulderSwap; if (swap >= 0) L.settings.shoulderSwap = swap;   // 0: 어깨를 바꾸지 않던 예전 방식과 비교
        var player = G.player; var cc = player.GetComponent<CharacterController>();
        float s = player.transform.localScale.x;
        var at = WallSpots();
        var cam = Camera.main;
        foreach (CameraView v in Enum.GetValues(typeof(CameraView)))
        {
            L.SetView(v);
            int n = 0, inside = 0, behind = 0, tight = 0; float near = 99; string ex = "";
            int unseen = 0;
            foreach (var (p, wall) in at)
                foreach (float a in new[] { 0f, 60f, 120f, 180f, 240f, 300f })
                {
                    player.Teleport(p); L.Snap(s, wall + a);
                    await Frames(2);
                    n++;
                    var c = cam.transform.position; var from = player.transform.position + Vector3.up * cc.height * s * 0.6f;
                    // 가까운 자르기 면의 네 모서리까지 벽에 닿지 않아야 벽 속이 안 보인다
                    float nz = cam.nearClipPlane, hh = nz * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2), corner = Mathf.Sqrt(nz * nz + hh * hh * (1 + cam.aspect * cam.aspect));
                    if (Physics.OverlapSphere(c, corner, LifeCamera.Solid, QueryTriggerInteraction.Ignore).Any(x => !(x is CharacterController))) { inside++; if (ex == "") ex = $" 예: {p} yaw {wall + a:F0} cam {c}"; }
                    // 주인공 → 어깨 → 카메라 길 가운데 벽이 있으면 카메라가 벽 너머에 있는 것 (모퉁이를 돌아 보는 것은 괜찮다)
                    L.body.GetRigPositions(out var root, out _, out var hand);
                    bool Wall(Vector3 u, Vector3 w) => (w - u).sqrMagnitude > 1e-6f && Physics.RaycastAll(u, w - u, (w - u).magnitude, LifeCamera.Solid, QueryTriggerInteraction.Ignore).Any(x => !(x.collider is CharacterController));
                    if (Wall(root, hand) || Wall(hand, c)) { behind++; if (ex == "") ex = $" 예: {p} yaw {wall + a:F0}"; }
                    float dd = (c - G.player.hero.head.TransformPoint(0, 0.28f, 0)).magnitude / s;
                    if (dd < 0.62f) { tight++; if (tight <= 3) ex += $" 좁음: ({p.x:F1}, {p.z:F1}) 벽 {wall:F0} yaw+{a:F0}"; }
                    near = Mathf.Min(near, dd);
                    if (v != CameraView.First && (dd < 0.62f || !Seen(cam, s))) unseen++;
                }
            Ok(inside == 0 && behind == 0, $"{stage} {v}: {n}번 중 벽에 닿음 {inside}, 벽 너머 {behind}, 너무 가까워 몸을 숨김 {tight}, 머리까지 {near:F2} m, 머리나 몸이 안 보임 {unseen}" + ex);
        }
        L.settings.shoulderSwap = keep;
    });

    /// <summary>동네를 고르게 나눈 자리마다 여덟 방향: 머리가 화면을 얼마나 덮는지, 카메라와 머리 사이를 무엇이 가리는지 (잎처럼 충돌체가 없는 것도).
    /// 덮음 = 머리가 화면 넓이의 5% 를 넘는 때 (평소 거리에서는 1% 안팎, 키 큰 벽을 등지면 30% 를 넘기도 했다)</summary>
    public static Task<string> Cover(string stage = "high", string view = "Near", float grid = 4.5f) => Run(async () =>
    {
        await Start(stage, (CameraView)Enum.Parse(typeof(CameraView), view));
        var player = G.player; var cc = player.GetComponent<CharacterController>(); var cam = Camera.main;
        float s = player.transform.localScale.x, r = cc.radius * s;
        int n = 0, cover = 0, hidden = 0, off = 0, spots = 0; var worst = new List<(float k, string at)>(); var dist = new List<float>(); var sight = new List<(Vector3 c, Vector3 h, string at)>();
        for (float x = -52; x <= 54; x += grid) for (float z = -43; z <= 42; z += grid)
        {
            var p = new Vector3(x, 0.05f, z);
            if (Physics.CheckCapsule(p + Vector3.up * (r + 0.05f), p + Vector3.up * (cc.height * s - r), r, ~0, QueryTriggerInteraction.Ignore) || !Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 1)) continue;
            if (Physics.Raycast(p + Vector3.up * 30, Vector3.down, out _, 28, ~0, QueryTriggerInteraction.Ignore)) continue;   // 건물 속
            spots++;
            for (int a = 0; a < 360; a += 45)
            {
                player.Teleport(p); L.Snap(s, a); await Frames(1);
                n++;
                var head = player.hero.head.TransformPoint(0, 0.28f, 0); var c = cam.transform.position;
                dist.Add((c - head).magnitude / s);
                int on = 0; const int W = 32, H = 18; float rad = 0.36f * s;
                for (int i = 0; i < W; i++) for (int j = 0; j < H; j++)
                {
                    var d = cam.ViewportPointToRay(new Vector3((i + 0.5f) / W, (j + 0.5f) / H)).direction; var m = head - c; float t = Mathf.Max(0, Vector3.Dot(m, d));
                    if ((m - d * t).sqrMagnitude < rad * rad) on++;
                }
                float k = on / (float)(W * H); string at = $"({x:0.0}, {z:0.0}) {a}°";
                bool gone = Skins.All(q => q.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
                var v = cam.WorldToViewportPoint(head);
                if (gone) hidden++;
                else if (k > 0.05f) { cover++; worst.Add((k, $"{at} {k:P0}")); }
                else if (v.z < 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) off++;
                else sight.Add((c, head, at));
            }
        }
        // 보이는 물체를 모두 충돌체로 만들어 시선이 막히는지 본다
        var tmp = new List<GameObject>();
        foreach (var q in G.townRoot.GetComponentsInChildren<MeshRenderer>())
        {
            var f = q.GetComponent<MeshFilter>(); if (!q.enabled || !f || !f.sharedMesh || !q.sharedMaterial || q.sharedMaterial.shader.name.Contains("Glow")) continue;
            var g = new GameObject((q.sharedMaterial.shader.name == "Life/TownFade" ? "@" : "") + q.sharedMaterial.name) { layer = 31 }; g.transform.SetPositionAndRotation(q.transform.position, q.transform.rotation); g.transform.localScale = q.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; tmp.Add(g);
        }
        Physics.SyncTransforms();
        int leaf = 0, blind = 0; var by = new Dictionary<string, int>();
        foreach (var (c, h, at) in sight)
        {
            var hits = Physics.RaycastAll(c, h - c, (h - c).magnitude - 0.3f * s, 1 << 31);
            if (hits.Length == 0) continue;
            var real = hits.FirstOrDefault(q => q.collider.name[0] != '@');
            if (!real.collider) { leaf++; continue; }
            blind++; by[real.collider.name] = by.GetValueOrDefault(real.collider.name) + 1;
        }
        foreach (var g in tmp) UnityEngine.Object.Destroy(g);
        dist.Sort();
        log.Add($"  --  {stage} {view}: 자리 {spots}, {n}번 중 머리가 화면을 덮음 {cover} ({100f * cover / n:0.0}%), 몸을 숨김 {hidden} ({100f * hidden / n:0.0}%), 머리가 화면 밖 {off} ({100f * off / n:0.0}%), 물체에 가림 {blind} ({100f * blind / n:0.0}%), 비쳐 보이게 된 나무 · 기둥 {leaf}, 거리 하위 5% {dist[dist.Count / 20]:0.00} m, 10% {dist[dist.Count / 10]:0.00} m, 가운데 {dist[dist.Count / 2]:0.00} m");
        log.Add("      가린 것: " + string.Join(", ", by.OrderByDescending(q => q.Value).Take(14).Select(q => q.Key + " " + q.Value)));
        log.Add("      많이 덮은 곳: " + string.Join(" · ", worst.OrderByDescending(q => q.k).Take(8).Select(q => q.at)));
    });

    static LifeSpot Spot(Func<LifeSpot, bool> f) => LifeSpot.All.FirstOrDefault(f);
    static async Task Goto(LifeSpot s, float back = 1.3f) { G.player.Teleport(s.transform.position + Vector3.back * back + Vector3.up * 0.1f); L.Snap(G.player.transform.localScale.x, 0); await Frames(6); }
    static async Task Back(string what)
    {
        for (int i = 0; i < 400 && G.State != LifeGame.Mode.Play; i++) { while (G.CardsOpen) { G.NextCard(); await Frames(2); } await Frames(2); }
        await Frames(4);
        var eye = G.player.hero.head.position;
        Ok(G.State == LifeGame.Mode.Play && !L.Dedicated && L.View == CameraView.First && HeadHidden && (Camera.main.transform.position - eye).magnitude < 0.6f, $"{what} 뒤 1인칭으로 돌아옴 ({G.State}, 눈에서 {(Camera.main.transform.position - eye).magnitude:F2} m)");
    }
    static void EndGame(object view)
    {
        var t = view is SportView ? typeof(SportView) : view.GetType(); const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        var done = (Action<Grade>)t.GetFields(F).First(f => f.FieldType == typeof(Action<Grade>)).GetValue(view);
        t.GetMethod("Close", F, null, Type.EmptyTypes, null).Invoke(view, null);
        done(Grade.Good);
    }

    public static Task<string> Scenes() => Run(async () =>
    {
        await Start("high", CameraView.First);
        Ok(HeadHidden, "1인칭: 머리만 숨기고 그림자는 원본 몸이 만든다");
        L.SetView(CameraView.Near); await Frames(3); Ok(Normal, "3인칭: 몸이 그대로 보인다");
        L.SetView(CameraView.First); await Frames(3);
        // 줍기
        var t = GameObject.Find("Dynamic").GetComponentsInChildren<Transform>().First(x => x.name == "Coin" || x.name == "Star");
        int left = GameObject.Find("Dynamic").GetComponentsInChildren<Transform>().Count(x => x.name == "Coin" || x.name == "Star");
        G.player.Teleport(new Vector3(t.position.x, 0.1f, t.position.z - 1.6f)); L.Snap(1, 0); await Frames(3);
        InputSystem.QueueStateEvent(kb, new KeyboardState(UnityEngine.InputSystem.Key.W)); await Task.Delay(500); InputSystem.QueueStateEvent(kb, new KeyboardState()); await Frames(4);
        Ok(GameObject.Find("Dynamic").GetComponentsInChildren<Transform>().Count(x => x.name == "Coin" || x.name == "Star") < left, "1인칭으로 걸어가 줍기");
        // 말 걸기 → 대화
        await Goto(Spot(s => s.key == "friend" && s.npc == "stage")); await Key(UnityEngine.InputSystem.Key.E);
        Ok(G.ModalOpen && Cursor.visible, "E 로 친구에게 말 걸기, 커서 나옴");
        G.CloseModal(); await Frames(2);
        typeof(LifeGame).GetMethod("StartTalk", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(G, new object[] { "stage", new List<ResidentStory>() });
        await Frames(8);
        Ok(G.Talk.Open && L.Dedicated && Normal && Cursor.visible, "대화: 전용 카메라, 내 머리가 다시 보임, 커서 나옴");
        await Key(UnityEngine.InputSystem.Key.V); Ok(L.View == CameraView.First, "대화 중 V 는 무시");
        await Key(UnityEngine.InputSystem.Key.Escape); await Back("대화");
        // 장소: 게시판 · 매점 · 도서관
        foreach (var key in new[] { "board", "shop" })
        {
            await Goto(Spot(s => s.key == key), 1.6f); await Key(UnityEngine.InputSystem.Key.E);
            Ok(G.ModalOpen, $"E 로 {key} 들어가기"); if (G.ModalOpen) G.CloseModal(); await Frames(3);
        }
        await Goto(Spot(s => s.variant == "memory"), 1.4f); await Key(UnityEngine.InputSystem.Key.E); Ok(G.ModalOpen, "E 로 도서관 들어가기");
        if (G.ModalOpen) G.CloseModal();
        await Frames(2); G.DoAction(ActionKey.Intel, "book"); await Frames(8);
        Ok(G.BookRead.Open && L.Dedicated && Normal, "책 읽기: 전용 카메라"); EndGame(G.BookRead); await Back("책 읽기");
        await Goto(Spot(s => s.key == "strength" && !s.IsSport), 1.2f); await Key(UnityEngine.InputSystem.Key.E); await Frames(8);
        Ok(G.ModalOpen, "농구장 E: 운동 고르기"); if (G.ModalOpen) G.CloseModal(); await Frames(2); G.DoAction(ActionKey.Strength, "basketball"); await Frames(8);
        Ok(G.FreeThrow.Open && L.Dedicated && Normal, "자유투(E): 전용 카메라"); if (G.FreeThrow.Open) EndGame(G.FreeThrow); await Back("자유투");
        foreach (var (spot, view, name) in new (string, SportView, string)[] { ("field", G.Batting, "야구"), ("tennis", G.Tennis, "테니스") })
        {
            await Goto(Spot(s => s.variant == spot), 1.2f); await Key(UnityEngine.InputSystem.Key.E); await Frames(8);
            Ok(view.Open && L.Dedicated && Normal, $"{name}(E): 전용 카메라"); if (view.Open) EndGame(view); await Back(name);
        }
        // 이야기 (유치원)
        await Start("kinder", CameraView.First);
        var st = G.Session.StoryToStart(null);
        if (st == null) { Ok(false, "시작할 이야기가 없음"); return; }
        await Goto(Spot(s => s.key == "friend" && s.npc == "stage"));
        G.StartStory(st); await Frames(12);
        Ok(G.StoryOpen && L.Dedicated && Normal, "이야기: 전용 카메라, 주인공이 다 보임");
        await Key(UnityEngine.InputSystem.Key.Escape); await Frames(10); await Back("이야기");
    });
}
