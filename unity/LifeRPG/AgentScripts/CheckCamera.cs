// 본편 카메라 자동 검사 (에디터 Play 모드, Life 씬). 가상 키보드 · 마우스 · 게임패드로 실제 입력처럼 움직여 본다:
//   unity command script run --file AgentScripts/CheckCamera.cs --entry CheckCamera.Controls --timeout 120 --project-path .
//   … CheckCamera.Walls (--args '["baby"]') : 벽 가까이 여러 자리 · 방향에서 카메라가 벽 속이거나 벽 너머인지
//   … CheckCamera.Turn (--args '["baby"]') : 벽 앞에서 천천히 한 바퀴 돌 때 몸이 사라지는 프레임과 어깨가 바뀌는 횟수 (예전 방식과 비교)
//   … CheckCamera.Scenes : 1인칭으로 말 걸기 · 줍기 · 게시판 · 전용 카메라(대화 · 책 · 자유투 · 이야기) 뒤에 돌아오는지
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

    static SkinnedMeshRenderer[] Skins => G.player.hero.GetComponentsInChildren<SkinnedMeshRenderer>();
    static bool HeadHidden => Skins.Any(r => r.name.Contains("no head")) && Skins.Any(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
    static bool Normal => Skins.Length == 1 && Skins[0].shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On;

    public static Task<string> Controls() => Run(async () =>
    {
        await Start("high", CameraView.Near);
        var names = new List<CameraView>();
        for (int i = 0; i < 4; i++) { await Key(UnityEngine.InputSystem.Key.V); names.Add(L.View); }
        Ok(names.SequenceEqual(new[] { CameraView.Far, CameraView.First, CameraView.Second, CameraView.Near }), "V 순서: " + string.Join(" → ", names));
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
        L.Prefs.InvertY = false; L.Prefs.Sensitivity = 1; y = L.Yaw;
        await Move(new Vector2(100, 0), 0, UnityEngine.InputSystem.Key.LeftAlt);
        Ok(Mathf.Abs(Mathf.DeltaAngle(y, L.Yaw)) < 0.01f && Cursor.visible && Cursor.lockState == CursorLockMode.None, "Alt: 커서가 나오고 시점은 멈춤");
        await Key();
        if (Application.isFocused) Ok(Cursor.lockState == CursorLockMode.Locked, "Alt 를 떼면 커서 잠김");
        else log.Add("  --  에디터가 앞에 없어 커서 잠금은 건너뜀");
        await Key(UnityEngine.InputSystem.Key.B); y = L.Yaw;
        bool open = G.ModalOpen, cur = Cursor.visible;
        await Move(new Vector2(100, 0));
        Ok(open && cur && Mathf.Abs(Mathf.DeltaAngle(y, L.Yaw)) < 0.01f, "가방: 커서가 나오고 시점은 멈춤");
        await Key(UnityEngine.InputSystem.Key.Escape);
        await Key(UnityEngine.InputSystem.Key.Escape);
        Ok(G.ModalOpen, "Esc 메뉴 열림"); await Key(UnityEngine.InputSystem.Key.Escape);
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
                    bool ok = k == UnityEngine.InputSystem.Key.D ? r > 0.95f : v == CameraView.Second ? f < -0.95f : f > 0.95f;
                    float face = Vector3.Dot(G.player.transform.forward, -Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized);
                    if (v == CameraView.Second) ok &= face > 0.4f;
                    Ok(ok, $"{v} {yaw}° {label}: 화면 안쪽 {f:F2}, 오른쪽 {r:F2}" + (v == CameraView.Second ? $", 얼굴이 카메라를 봄 {face:F2}" : ""));
                }
    });

    /// <summary>머리와 가슴이 화면 안에 있고 벽에 가리지 않는다</summary>
    static bool Seen(Camera cam, float s)
    {
        foreach (var t in new[] { G.player.hero.head.TransformPoint(0, 0.28f, 0), G.player.transform.position + Vector3.up * 0.8f * s })
        {
            var v = cam.WorldToViewportPoint(t); var c = cam.transform.position;
            if (v.z < cam.nearClipPlane || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) return false;
            if (Physics.RaycastAll(c, t - c, (t - c).magnitude, ~0, QueryTriggerInteraction.Ignore).Any(x => !(x.collider is CharacterController))) return false;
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
        await Start(stage, CameraView.Near);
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
                        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(step / L.settings.lookDegPerPixel, 0) });
                        await Frames(1);
                        n++;
                        if ((cam.position - G.player.hero.head.TransformPoint(0, 0.28f, 0)).magnitude < 0.62f * s) { hidden++; unseen++; } else if (!Seen(Camera.main, s)) unseen++;
                        float d = L.Side - last; last = L.Side;
                        int now = Mathf.Abs(d) < 0.002f ? dir : d > 0 ? 1 : -1;
                        if (now != dir) { flips++; dir = now; }
                        jump = Mathf.Max(jump, (cam.position - was).magnitude / s); was = cam.position;
                    }
                    InputSystem.QueueStateEvent(mouse, new MouseState()); await Frames(2);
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
            int side = 0, back = 0, unseen = 0; float most = 0;   // 2인칭이 정면에서 얼마나 돌았는지
            foreach (var (p, wall) in at)
                foreach (float a in new[] { 0f, 60f, 120f, 180f, 240f, 300f })
                {
                    player.Teleport(p); L.Snap(s, wall + a);
                    await Frames(v == CameraView.Second ? 14 : 2);
                    n++;
                    var c = cam.transform.position; var from = player.transform.position + Vector3.up * cc.height * s * 0.6f;
                    // 가까운 자르기 면의 네 모서리까지 벽에 닿지 않아야 벽 속이 안 보인다
                    float nz = cam.nearClipPlane, hh = nz * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2), corner = Mathf.Sqrt(nz * nz + hh * hh * (1 + cam.aspect * cam.aspect));
                    if (Physics.OverlapSphere(c, corner, ~0, QueryTriggerInteraction.Ignore).Any(x => !(x is CharacterController))) { inside++; if (ex == "") ex = $" 예: {p} yaw {wall + a:F0} cam {c}"; }
                    // 주인공 → 어깨 → 카메라 길 가운데 벽이 있으면 카메라가 벽 너머에 있는 것 (모퉁이를 돌아 보는 것은 괜찮다)
                    L.body.GetRigPositions(out var root, out _, out var hand);
                    bool Wall(Vector3 u, Vector3 w) => (w - u).sqrMagnitude > 1e-6f && Physics.RaycastAll(u, w - u, (w - u).magnitude, ~0, QueryTriggerInteraction.Ignore).Any(x => !(x.collider is CharacterController));
                    if (Wall(root, hand) || Wall(hand, c)) { behind++; if (ex == "") ex = $" 예: {p} yaw {wall + a:F0}"; }
                    float dd = (c - G.player.hero.head.TransformPoint(0, 0.28f, 0)).magnitude / s;
                    if (dd < 0.62f) { tight++; if (tight <= 3) ex += $" 좁음: ({p.x:F1}, {p.z:F1}) 벽 {wall:F0} yaw+{a:F0}"; }
                    near = Mathf.Min(near, dd);
                    if (v != CameraView.First && (dd < 0.62f || !Seen(cam, s))) unseen++;
                    float turn = Mathf.Abs(Mathf.DeltaAngle(cam.transform.eulerAngles.y, wall + a + 180));
                    if (turn > 60) side++; if (turn > 105) back++; most = Mathf.Max(most, turn);
                }
            Ok(inside == 0 && behind == 0, $"{stage} {v}: {n}번 중 벽에 닿음 {inside}, 벽 너머 {behind}, 너무 가까워 몸을 숨김 {tight}, 머리까지 {near:F2} m, 머리나 몸이 안 보임 {unseen}" + (v == CameraView.Second ? $", 정면에서 60° 넘게 돎 {side}, 105° 넘게(등 뒤) {back}, 최대 {most:F0}°" : "") + ex);
        }
        L.settings.shoulderSwap = keep;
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
        var t = view.GetType(); const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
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
        await Goto(Spot(s => s.key == "strength"), 1.2f); await Key(UnityEngine.InputSystem.Key.E); await Frames(8);
        Ok(G.FreeThrow.Open && L.Dedicated && Normal, "자유투(E): 전용 카메라"); if (G.FreeThrow.Open) EndGame(G.FreeThrow); await Back("자유투");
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
