// 나이트 리그를 게임 화면 그대로 끝까지 해 보는 검사 (재생 중에):
//   코치 메뉴 → 초대 → 예선 지기 · 이기기 → 준결승 이기기 → 결승 지기 → 결승 이기기. 경험치 · 스탯이 그대로인지, 날이 하루씩 가는지, 사람과 소품이 치워지는지 본다.
//   unity script run --file AgentScripts/CheckLeague.cs --entry CheckLeague.Run --args '["build/league","male-a",true,6]'  → build/league/log.txt 에 DONE 이 적히면 끝
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public static class CheckLeague
{
    static LifeGame G => LifeGame.I;
    static string dir, tag;
    static bool snap;
    static float fast;
    static void Log(string s) => File.AppendAllText(dir + "/log-" + tag + ".txt", s + "\n");

    public static string Run(string folder, string look, bool shots, float speed, string plan = "LWWLW")
    {
        dir = folder; tag = look; snap = shots; fast = speed;
        Directory.CreateDirectory(dir);
        File.WriteAllText(dir + "/log-" + tag + ".txt", "");
        _ = Go(look, plan);
        return "started";
    }

    static async Task Go(string look, string plan)
    {
        int errors = 0;
        void OnLog(string m, string st, LogType t) { if (t is LogType.Error or LogType.Exception) { errors++; Log("  !! " + m + " " + st.Split('\n').FirstOrDefault()); } }
        Application.logMessageReceived += OnLog;
        try
        {
            G.UseStore(new SaveStore(dir + "/save"));
            var save = SaveData.FreshRun("리그", look, null, new System.Random(7));
            save.Character.Xp = 1280; save.Character.Turn = 4;
            foreach (var k in Rules.StatKeys) save.Character[k] = 45;
            save.StorySeen["high-main"] = 1; save.StoryDone.Add("high-main/next");
            foreach (var id in new[] { "yuna", "jiho", "seoyeon", "baker", "cafe", "librarian", "grandma" }) save.Hearts[id] = 5;
            G.Begin(save);
            await Task.Delay(1000);
            await Cards();
            int xp = G.Session.C.Xp; string stats = string.Join(",", G.Session.C.Stats);
            Time.timeScale = snap ? 1 : fast;
            await Menu("물어보기");
            await Scene("invite");
            Log((G.Session.League.Invited ? "ok  " : "FAIL") + " 초대");
            int n = 0;
            foreach (char c in plan)
            {
                n++;
                stats = string.Join(",", G.Session.C.Stats); int had = G.Session.C.Stats.Sum(), day = G.Session.Day, won = G.Session.League.Won, lines = G.Session.Save.Diary.Count;
                string name = G.Session.LeagueNext?.Name ?? "없음";
                G.FreeThrow.Auto = true;
                G.FreeThrow.AutoError = c == 'W' ? 0.006f : -0.3f;
                await Menu("경기하러 가기");
                float began = Time.realtimeSinceStartup;
                await Scene(n + "-" + (c == 'W' ? "win" : "lose"));
                while (G.State != LifeGame.Mode.Play && Time.realtimeSinceStartup - began < 150) { await Cards(); await Task.Yield(); }
                await Task.Delay(300); await Cards();
                var s = G.Session;
                var back = new LifeSession(SaveData.FromJson(s.Save.ToJson()));
                int left = UnityEngine.Object.FindObjectsByType<HeroRig>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(h => h.name.StartsWith("Story "));
                bool ok = s.Day == day + 1 && s.Slot == "아침" && s.League.Won == won + (c == 'W' ? 1 : 0) && s.C.Xp == xp && s.C.Stats.Sum() - had is 0 or 1   /* 아침 이벤트는 스탯을 1 줄 때가 있다 */ && back.League.Won == s.League.Won && left == 0
                    && s.Save.Diary.Count > lines;
                Log($"{(ok ? "ok  " : "FAIL")} {name} {c}: {day}일 → {s.Day}일 {s.Slot}, 이긴 수 {s.League.Won}, xp {s.C.Xp}, 스탯 {stats}→{string.Join(",", s.C.Stats)}, 남은 사람 {left}, {Time.realtimeSinceStartup - began:0}초 | {s.Save.Diary.Last(d => d.Text.Contains("나이트 리그")).Text}");
            }
            Log($"{(G.Session.League.Champion && G.Session.LeagueNext == null && G.Session.Save.Achievements.ContainsKey("league_champion") ? "ok  " : "FAIL")} 우승 · 업적 · 메뉴 닫힘");
        }
        catch (Exception e) { Log("FAIL 예외 " + e); }
        finally { Time.timeScale = 1; G.FreeThrow.Auto = false; Application.logMessageReceived -= OnLog; }
        Log($"{(errors == 0 ? "ok  " : "FAIL")} 콘솔 오류 {errors}");
        Log("DONE");
    }

    static async Task Cards() { while (G.CardsOpen) { G.NextCard(); await Task.Delay(120); } }

    /// <summary>코치 앞으로 가서 E → 메뉴의 단추</summary>
    static async Task Menu(string button)
    {
        var spot = LifeSpot.All.First(x => x.key == "friend" && x.npc == "coach");
        G.player.Teleport(spot.transform.position + new Vector3(0, 0.1f, -1.4f));
        await Task.Delay(300);
        G.player.Use();
        await Task.Delay(300);
        if (snap && button == "경기하러 가기") await Shot("menu");
        var b = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(x => x.GetComponentsInChildren<Text>().Any(t => t.text.Contains(button)));
        if (!b) throw new Exception("메뉴에 없음: " + button);
        b.onClick.Invoke();
        for (int i = 0; i < 400 && !G.StoryOpen; i++) await Task.Delay(10);
        if (!G.StoryOpen) throw new Exception("장면이 안 열림: " + button);
    }

    static async Task Shot(string name) { ScreenCapture.CaptureScreenshot($"{dir}/{tag}-{name}.png"); await Task.Yield(); await Task.Yield(); }

    static async Task Scene(string name)
    {
        float began = Time.realtimeSinceStartup, acted = 0, shotAt = 0;
        int i = 0, m = 0; string last = "";
        while (G.StoryOpen && Time.realtimeSinceStartup - began < 150)
        {
            await Task.Yield();
            float now = Time.realtimeSinceStartup;
            var s = G.Story;
            if (G.FreeThrow.Open)
            {
                Time.timeScale = fast;
                if (snap && now - shotAt > 1.3f) { shotAt = now; await Shot($"{name}-m{m++:00}"); }
                continue;
            }
            if (snap) Time.timeScale = 1;
            if (s.Waiting == "") continue;
            string key = s.Waiting + s.GetComponentsInChildren<Text>().Length + i;
            if (snap && key != last) { await Task.Delay(330); await Shot($"{name}-{i:00}"); last = key; i++; }
            if (Time.realtimeSinceStartup - acted < 0.1f) continue;
            acted = Time.realtimeSinceStartup;
            last = "";
            if (s.Waiting == "choose") s.Pick(i % 3); else s.Advance();
        }
    }
}
