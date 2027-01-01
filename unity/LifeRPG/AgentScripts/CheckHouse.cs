// 본편 집 드나들기 자동 검사 (에디터 Play 모드, Life 씬). 본편 저장은 건드리지 않는다 (Temp 폴더에 저장).
//   unity command script run --file AgentScripts/CheckHouse.cs --entry CheckHouse.Flow --args '["middle"]' --timeout 110 --project-path .
//     Flow   문에서 E → 안 · 저장하고 이어 하기 · 엄마와 대화 · 내 방까지 걷기 · 침대에서 쉬기 · 자고 일어나기 · 문으로 나오기
//     Walls  세 시점으로 방 안 여러 자리와 방향을 돌며 카메라가 벽 속이나 벽 너머로 가는지, 몸이 벽을 지나가는지
//     Stories 아기 때를 뺀 모든 이야기와 의뢰를 처음부터 끝까지 (--args '["high-q1 epilogue"]' 처럼 골라도 된다). 결과는 Temp/CheckHouse.txt
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class CheckHouse
{
    const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static LifeGame G => LifeGame.I;
    static readonly List<string> log = new();
    static void Ok(bool ok, string what) => log.Add((ok ? "  ok  " : "FAIL  ") + what);
    static string Result() => $"실패 {log.Count(l => l.StartsWith("FAIL"))}\n" + string.Join("\n", log);
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "CheckHouse"));
    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return (a - b).magnitude; }
    static LifeSpot Spot(string key) => LifeSpot.All.FirstOrDefault(s => s.key == key);

    static async Task<bool> Until(Func<bool> ok, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!ok() && Time.realtimeSinceStartup < end) { if (G.CardsOpen) G.NextCard(); await Task.Yield(); }
        return ok();
    }
    static Task<bool> Play(float seconds = 8) => Until(() => G.State == LifeGame.Mode.Play && !G.CardsOpen, seconds);

    static async Task Start(string stage, int turn = 0)
    {
        Directory.CreateDirectory(Folder);
        G.UseStore(new SaveStore(Folder));
        var save = SaveData.FreshRun("검사", "male-a", null, new System.Random(7));
        while (Rules.Id(Rules.StageOf(save.Character).Key) != stage) save.Character.Xp += Rules.XpPerLevel;
        save.Character.Turn = turn;
        save.EventDay = 99;
        save.StorySets.Add("height-line");
        G.Begin(save);
        await Play();
    }

    static async Task Use(string key)
    {
        var s = Spot(key);
        G.player.Teleport(s.transform.position + new Vector3(0, 0.1f, key == "door" ? -1.2f : key == "exit" ? 0.9f : -0.6f));
        await Task.Delay(120);
        Ok(G.Target().spot == s, $"{key} 앞에서 E 가 {key} 를 가리킨다 ({(G.Target().spot ? G.Target().spot.key : "-")})");
        G.player.Use();
        await Task.Delay(100);
    }

    /// <summary>자리까지 실제로 걸어간다</summary>
    static async Task<bool> Walk(Vector3 to, float seconds = 5)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Flat(G.player.transform.position, to) > 0.35f && Time.realtimeSinceStartup < end)
        {
            var d = to - G.player.transform.position; d.y = 0;
            d = Quaternion.Euler(0, -G.lifeCam.Yaw, 0) * d.normalized;
            G.player.AutoMove = new Vector2(d.x, d.z);
            await Task.Yield();
        }
        G.player.AutoMove = null;
        return Flat(G.player.transform.position, to) < 0.6f;
    }

    public static async Task<string> Flow(string stage)
    {
        log.Clear();
        try
        {
            bool uni = stage == "university";
            await Start(stage);
            Ok(!G.Inside && Spot("rest") == null, "동네에서 시작하고, 동네에는 쉬는 자리가 없다");
            await Use("door");
            Ok(await Until(() => G.Inside, 3) && await Play(), "문에서 E → 집 안");
            Ok(Spot("rest") && Spot("exit") && (uni ? !LifeSpot.All.Any(s => s.npc == "mom") : LifeSpot.All.Any(s => s.npc == "mom")), uni ? "기숙사: 침대 · 문" : "집: 침대 · 문 · 엄마");

            // 저장하고 이어 하기
            G.Persist();
            var loaded = new SaveStore(Folder).Load();
            Ok(loaded.Data != null && loaded.Data.Place == "home", "저장에 집 안이라고 남는다");
            double xp = G.Session.C.Xp, coins = G.Session.Save.Coins; int turn = G.Session.C.Turn;
            G.Begin(loaded.Data);
            await Play();
            Ok(G.Inside && Spot("exit") && G.player.transform.position.x < -290, "이어 하면 집 안");
            Ok(G.Session.C.Xp == xp && G.Session.Save.Coins >= coins && G.Session.C.Turn == turn, "경험치 · 코인 · 시간이 그대로");

            if (!uni)
            {
                var mom = LifeSpot.All.First(s => s.npc == "mom");
                G.player.Teleport(mom.transform.position + new Vector3(0, 0.1f, -1.4f));
                await Task.Delay(120);
                Ok(G.Target().spot == mom, "엄마 앞에서 E 가 엄마를 가리킨다");
                int before = G.Session.Hearts("mom");
                G.player.Use();
                await Task.Delay(200);
                Ok(G.ModalOpen, "엄마와의 창이 열린다");
                G.CloseModal();
                await Play();
                G.StartTalk("mom");
                await Task.Delay(1200);
                var c = Camera.main.transform.position;
                Ok(InRooms(c, 0.02f) && !Blocked(c, mom.transform.position + Vector3.up * 1.4f), "대화 카메라가 방 안에서 엄마를 본다 " + Rel(c));
                G.Talk.Close();
                Ok(await Play() && G.Session.Hearts("mom") == before + 1, "대화가 끝나고 하트 +1");
            }

            // 걸어서 침대까지
            G.player.Teleport(Origin + new Vector3(0, 0.1f, -1.3f));
            await Task.Delay(100);
            bool walked = uni || (await Walk(Origin + new Vector3(3.6f, 0, 0)) && await Walk(Origin + new Vector3(6, 0, 0)));
            walked &= await Walk(Spot("rest").transform.position + new Vector3(-0.3f, 0, -0.5f));
            Ok(walked, "문 앞에서 침대까지 걸어갈 수 있다 " + Rel(G.player.transform.position));
            G.Session.Save.Character.Fatigue = 60;
            int day = G.Session.Day; turn = G.Session.C.Turn;
            G.player.Use();
            await Task.Delay(200);
            Ok(await Play() && G.Session.C.Fatigue < 60 && G.Session.C.Turn > turn, $"침대에서 쉬기: 피로 60 → {G.Session.C.Fatigue}, 시간이 간다");
            Ok(G.Inside, "쉬고 나도 집 안");
            for (int i = 0; i < 4 && G.Session.Day == day; i++) { await Use("rest"); await Play(); }
            await Play();
            Ok(G.Session.Day == day + 1 && G.Inside && Flat(G.player.transform.position, Spot("rest").transform.position) < 2, "다음 날 아침 침대 옆에서 일어난다");

            await Use("exit");
            Ok(await Until(() => !G.Inside, 3) && await Play(), "안쪽 문에서 E → 밖");
            Ok(Flat(G.player.transform.position, new Vector3(-34, 0, -30.9f)) < 0.5f, "집 앞에 선다 " + G.player.transform.position);
            Ok(new SaveStore(Folder).Load().Data.Place == "" && Spot("rest") == null, "저장에 동네라고 남는다");
        }
        catch (Exception e) { log.Add("FAIL  예외 " + e); }
        return stage + " " + Result();
    }

    // ---------------- 벽 ----------------
    static Vector3 Origin => G.Session.InUniversity ? new Vector3(-300, 0, 60) : new Vector3(-300, 0, 0);
    static string Rel(Vector3 p) => (p - Origin).ToString("0.00");
    /// <summary>벽 안쪽에 있는지 (거실 · 문틀 · 내 방, 또는 기숙사)</summary>
    static bool InRooms(Vector3 p, float gap)
    {
        p -= Origin;
        bool In(float x0, float x1, float z0, float z1, float top) => p.x > x0 + gap && p.x < x1 - gap && p.z > z0 + gap && p.z < z1 - gap && p.y > gap && p.y < top - gap;
        if (G.Session.InUniversity) return In(-4, 4, -3.2f, 3.2f, 3.1f);
        return In(-4.5f, 4.5f, -4, 4, 3.1f) || In(4.7f, 10.7f, -2, 4, 3.1f) || In(4.4f, 4.8f, -0.7f, 0.7f, 2.25f);
    }
    static bool Blocked(Vector3 a, Vector3 b) => Physics.Linecast(a, b, out var h, ~0, QueryTriggerInteraction.Ignore) && !h.collider.CompareTag("Player") && h.collider.name != "Mom Block";

    public static async Task<string> Walls(string stage)
    {
        log.Clear();
        try
        {
            await Start(stage);
            G.EnterHouse();
            var L = G.lifeCam;
            var pitch = typeof(LifeCamera).GetField("pitch", BF);
            float scale = Figure.Scale(G.Session.Stage.Key);
            var spots = G.Session.InUniversity
                ? new[] { new Vector2(0, -2.6f), new(-3.3f, -1.5f), new(3.4f, -1.9f), new(0.2f, 2.6f), new(0, 0), new(2, 1) }
                : new[] { new Vector2(0, -3.4f), new(-2.9f, -3.5f), new(3.9f, -3.9f), new(4.0f, 2.6f), new(0, 0), new(4.6f, 0), new(5.2f, -1.5f), new(5.2f, 3.5f), new(7.5f, 1), new(7.7f, 3.5f), new(9.9f, -0.95f) };
            foreach (var v in new[] { CameraView.Near, CameraView.Far, CameraView.First })
            {
                L.SetView(v);
                int n = 0, outside = 0, hidden = 0; string worst = "";
                foreach (var s in spots)
                    for (int yaw = 0; yaw < 360; yaw += 45)
                    {
                        G.player.Teleport(Origin + new Vector3(s.x, 0.05f, s.y));
                        L.Snap(scale, yaw);
                        pitch.SetValue(L, (yaw / 45 % 3) switch { 0 => 5f, 1 => 25f, _ => 45f });
                        for (int f = 0; f < 4; f++) await Task.Yield();
                        var c = Camera.main.transform.position;
                        n++;
                        // 벽 그림이 잘려 보이지 않게, 가까운 면(near clip)만큼은 벽에서 떨어져 있어야 한다
                        if (!InRooms(c, 0.01f)) { outside++; worst = $"{s} {yaw}° → {Rel(c)}"; }
                        else if (Blocked(G.player.transform.position + Vector3.up * 0.8f * scale, c)) { hidden++; worst = $"가림 {s} {yaw}° → {Rel(c)}"; }
                    }
                Ok(outside == 0, $"{v}: {n}번 중 벽 밖 {outside}, 몸이 모서리에 가림 {hidden} {worst}");
            }
            // 몸: 사방 벽으로 달려 본다
            L.SetView(CameraView.Near);
            int escaped = 0;
            foreach (var s in spots.Take(6))
                for (int a = 0; a < 360; a += 90)
                {
                    G.player.Teleport(Origin + new Vector3(s.x, 0.05f, s.y));
                    L.Snap(scale, a);
                    G.player.AutoMove = new Vector2(0.15f, 1);
                    G.player.AutoSprint = true;
                    await Task.Delay(600);
                    G.player.AutoMove = null;
                    if (!InRooms(G.player.transform.position + Vector3.up * 0.3f, 0.05f)) { escaped++; log.Add("   " + s + " " + a + " " + Rel(G.player.transform.position)); }
                }
            Ok(escaped == 0, "달려도 몸이 벽을 지나가지 않는다");
        }
        catch (Exception e) { log.Add("FAIL  예외 " + e); }
        finally { G.player.AutoMove = null; G.player.AutoSprint = false; }
        return stage + " " + Result();
    }

    // ---------------- 이야기와 의뢰 ----------------
    public static string Stories(string ids, float speed)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + ".txt", "");
        _ = RunStories(ids.Split(' ', StringSplitOptions.RemoveEmptyEntries), speed);
        return "started";
    }

    static async Task RunStories(string[] ids, float speed)
    {
        void Log(string s) => File.AppendAllText(Folder + ".txt", s + "\n");
        void OnLog(string m, string st, LogType t) { if (t is LogType.Error or LogType.Exception) Log("  !! " + m + " " + st.Split('\n').FirstOrDefault()); }
        Application.logMessageReceived += OnLog;
        if (ids.Length == 0) ids = GameData.Current.StoryEvents.Where(e => e.Stage != StageKey.Baby).Select(e => e.Id).ToArray();
        try
        {
            Time.timeScale = speed;
            foreach (var id in ids)
                try { Log(await Run(id)); }
                catch (Exception x) { Log("FAIL " + id + " 예외 " + x); }
        }
        catch (Exception e) { Log("FAIL 예외 " + e); }
        finally { Time.timeScale = 1; Application.logMessageReceived -= OnLog; }
        Log("DONE");
    }

    static async Task<string> Run(string id)
    {
        var e = GameData.Current.StoryEvents.First(x => x.Id == id);
        await StoryTrial.Go(id, "", "male-a", Folder);
        var marks = typeof(LifeGame).GetField("marks", BF);
        var mute = typeof(StoryView).GetMethod("MuteSound", BF);
        G.Story.AutoHold = true;
        G.Minigame.Auto = true;
        G.Acting.Auto = true;
        G.FreeThrow.Auto = true;
        double xp = G.Session.C.Xp;
        float began = Time.realtimeSinceStartup, acted = 0;
        bool opened = e.StartRest;
        string last = "", trail = "";
        int house = 0; bool was = G.Inside, next = false;
        while (Time.realtimeSinceStartup - began < 100)
        {
            await Task.Yield();
            float now = Time.realtimeSinceStartup;
            string step = G.Session.ActiveStep?.Id ?? "-";
            if (step != last) { trail += " " + step; last = step; }
            if (G.Inside != was) { was = G.Inside; house++; }
            if (G.CardsOpen) { if (now - acted > 0.25f) { G.NextCard(); acted = now; } continue; }
            if (G.StoryOpen)
            {
                if (now - acted < 0.12f) continue;
                acted = now;
                var s = G.Story;
                if (s.Waiting == "choose") s.Pick(0);
                else if (s.Waiting == "mute") for (int i = 0; i < 4; i++) mute.Invoke(s, new object[] { i });
                else if (s.Waiting != "") s.Advance();
                continue;
            }
            if (G.State != LifeGame.Mode.Play || now - acted < 0.5f) continue;
            acted = now;
            if (G.Session.ActiveStory == null && G.Session.StorySeen(id))
            {
                if (e.NextDay == null || next && G.Session.StoryNextDay() == null) break;
                if (!next) { G.Session.Save.Character.Turn += 4 - G.Session.Save.Character.Turn % 4; next = true; continue; }
            }
            if (G.Session.ActiveStory == null && !next)
            {
                // 때를 기다리는 의뢰: 기다리는 메인을 본 것으로 하고 다음 날로
                if (G.Session.Save.StoryParked.TryGetValue(id, out int at))
                {
                    if (e.Steps[at].WaitSeen is { } main) G.Session.Save.StorySeen[main] = G.Session.Day;
                    G.Session.Save.Character.Turn += 3;
                    trail += " (기다림)";
                    continue;
                }
                if (e.StartRest) { G.player.Use(); continue; }
                G.StartStory(e);
                opened = true;
                continue;
            }
            // 안내가 가리키는 곳으로 가서 E (문을 가리키면 문을 지나게 된다)
            var on = ((List<Transform>)marks.GetValue(G)).Where(m => m).ToList();
            if (on.Count == 0) continue;
            G.player.Teleport(on[0].position + new Vector3(0, 0.1f, G.Inside && G.Target().spot?.key == "exit" ? 0.8f : -0.8f));
            await Task.Delay(120);
            if (!G.StoryOpen && G.State == LifeGame.Mode.Play) G.player.Use();
        }
        bool done = opened && G.Session.ActiveStory == null && G.Session.StorySeen(id) && (e.NextDay == null || G.Session.StoryNextDay() == null);
        return $"{(done ? "ok  " : "FAIL")} {id}:{trail} {(next ? "→ 다음 날" : "")} (집 드나듦 {house}, {Time.realtimeSinceStartup - began:0}초, 상태 {G.State}, 기다림 \"{G.Story.Waiting}\", 안 {G.Inside})";
    }
}
