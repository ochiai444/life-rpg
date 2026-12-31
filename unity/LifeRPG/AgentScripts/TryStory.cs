// 본편 줄거리를 바로 해 보기 (에디터 Play 모드에서만):
//   unity command editor.playmode start
//   unity command script run --file AgentScripts/TryStory.cs --entry TryStory.Go
// 유치원 Lv 4 새 판을 시작해 민준 앞으로 옮긴다. Game 창을 한 번 누르고 E → 「무너진 블록 성」 시작하기.
// step 을 주면 그 단계부터: call build flag fall touch rewind1 rewind2 rewind3 dolls tomorrow, next(다음 날 아침)
//   --args '["fall"]'
// 주의: 새 판이라 에디터의 본편 저장(save.json)을 덮어쓴다.
using System.Linq;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class TryStory
{
    const string Id = "kinder-main";

    public static async Task<string> Go(string step = "", string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        var save = SaveData.FreshRun("이야기 체험", look, null, new System.Random());
        save.Character.Xp = 3 * Rules.XpPerLevel;   // Lv 4 유치원생
        save.Character.Turn = 0;
        var e = GameData.Current.StoryEvents.First(x => x.Id == Id);
        if (step == "next")
        {
            save.Character.Turn = 3;
            save.StorySeen[Id] = 1;
            save.TalkMemory[e.TomorrowMemory] = "ask";
        }
        else if (step != "")
        {
            int i = e.StepIndex(step);
            if (i < 0) return "없는 단계: " + step + " (" + string.Join(" ", e.Steps.Select(s => s.Id)) + ")";
            save.StoryActive = Id;
            save.StoryStep = i;
        }
        g.Begin(save);
        await Task.Delay(1200);
        while (g.CardsOpen) { g.NextCard(); await Task.Delay(100); }
        if (step == "")
        {
            var spot = Object.FindObjectsByType<LifeSpot>(FindObjectsSortMode.None).First(s => s.key == "friend" && s.npc == "stage");
            g.player.Teleport(spot.transform.position + Vector3.back * 1.6f + Vector3.up * 0.1f);
        }
        else g.player.Teleport(new Vector3(1f, 0.1f, 10f));
        return $"준비됨: {g.Session.Stage.Name}, {(step == "" ? "민준에게 E 로 말 걸기" : e.Title + " / " + step)}";
    }
}
