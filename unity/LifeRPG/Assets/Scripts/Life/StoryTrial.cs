// 본편 줄거리를 골라서 바로 보기. 그 시기의 새 판을 시작해 말을 걸 사람 앞으로 옮긴다.
//   실행 파일: LifeRPG.exe -story kinder-main   (빌드 폴더의 "이야기 바로 보기" 안에 하나씩 들어 있다)
//   에디터:    AgentScripts/TryStory.cs
// 본편 저장(save.json)은 건드리지 않는다: 이 판은 따로 둔 폴더에만 저장한다.
using System;
using System.Linq;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class StoryTrial
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static async void Boot()
    {
        if (Application.isEditor) return;
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-story");
        if (at < 0 || at + 1 >= args.Length) return;
        await Task.Delay(300);
        Debug.Log(await Go(args[at + 1], "", at + 2 < args.Length && args[at + 2].Contains("male-") ? args[at + 2] : "male-a", Application.persistentDataPath + "/story-trial"));
    }

    /// <param name="step">그 단계부터. next 는 다음 날, end 는 시기 끝 바로 앞</param>
    public static async Task<string> Go(string id, string step, string look, string folder)
    {
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        var e = GameData.Current.StoryEvents.FirstOrDefault(x => x.Id == id);
        if (e == null || System.Array.IndexOf(StoryEvent.Ready, id) < 0) return "없거나 아직 안 열린 이야기: " + id + " (" + string.Join(" ", StoryEvent.Ready) + ")";
        System.IO.Directory.CreateDirectory(folder);
        g.UseStore(new SaveStore(folder));

        var save = SaveData.FreshRun("이야기 체험", look, null, new System.Random());
        save.Character.Xp = (e.MinLevel - 1) * Rules.XpPerLevel;
        save.Character.Turn = System.Array.IndexOf(Rules.Slots, e.Slots[0]);
        int i = step == "" ? -1 : e.StepIndex(step);
        if (e.Routes.Count > 0)
        {
            // 에필로그: 성적의 길로, 앞 이야기를 보고 사흘 밤이 지난 아침
            save.Character.Xp = (e.Routes[0].MinLevel - 1) * Rules.XpPerLevel;
            save.Character.Turn = (1 + e.NightsAfter) * Rules.Slots.Length;
            foreach (var before in e.After) { save.StorySeen[before] = 1; save.StoryDone.Add(before + "/next"); save.StoryDone.Add(before + "/later"); }
            if (i >= 0) save.StoryDone.Add(id + "/route-" + e.Routes[0].Route);
        }
        if (e.HeartNpc != null) save.Hearts[e.HeartNpc] = e.HeartMin;
        // 의뢰를 처음부터 볼 때는 같은 시기의 다른 이야기가 먼저 열리지 않게 한다
        if (e.Quest) foreach (var o in GameData.Current.StoryEvents.Where(o => o.Stage == e.Stage && o != e && o.Steps.All(s => s.WaitSeen == null) && e.Steps.All(s => s.WaitSeen != o.Id))) save.StoryDone.Add(o.Id + "/missed");
        if (step == "next" || step == "end")
        {
            save.StorySeen[id] = 1;
            if (e.NextDiary.Count > 0 && !e.NextDiary.ContainsKey("all")) save.TalkMemory[e.TomorrowMemory] = e.NextDiary.Keys.First();
            save.Character.Turn = 3;
            if (step == "end") { save.StoryDone.Add(id + "/next"); save.Character.Xp = LastXp(e.Stage); }
        }
        else if (step != "")
        {
            if (i < 0) return "없는 단계: " + step + " (" + string.Join(" ", e.Steps.Select(s => s.Id)) + ")";
            save.StoryActive = id;
            save.StoryStep = i;
        }
        g.Begin(save);
        await Task.Delay(1200);
        while (g.CardsOpen) { g.NextCard(); await Task.Delay(100); }
        if (e.StartRest)
        {
            if (step == "") g.player.Teleport(LifeSpot.All.First(s => s.key == "rest").transform.position + new Vector3(1.2f, 0.1f, -1.2f));
            return $"준비됨: {e.Title} {(step == "" ? "기숙사에서 E 로 쉬기" : "/ " + step)}";
        }
        string npc = g.Session.Data.Friends[e.Stage].Id == e.StartNpc ? "stage" : e.StartNpc;
        var spot = LifeSpot.All.FirstOrDefault(s => s.key == "friend" && s.npc == npc);
        if (step == "" && spot)
        {
            var p = spot.transform.position;
            g.player.Teleport(p + Vector3.back * 1.6f + Vector3.up * 0.1f);
            g.player.transform.rotation = Quaternion.identity;
        }
        return $"준비됨: {g.Session.Stage.Name} Lv.{Rules.Level(g.Session.C)} {g.Session.Slot}, {(step == "" ? g.Session.StoryName(e.StartNpc) + "에게 E 로 말 걸기" : e.Title + " / " + step)}";
    }

    /// <summary>그 시기의 마지막 경험치 (행동 한 번이면 다음 시기)</summary>
    static int LastXp(StageKey stage)
    {
        int xp = 0;
        while (Rules.StageForLevel((xp + 10) / Rules.XpPerLevel + 1).Key <= stage) xp += 10;
        return xp;
    }
}
