// 본편 NPC 와 고르는 대화를 바로 해 보기 (에디터 Play 모드에서만):
//   unity command editor.playmode start
//   unity command script run --file AgentScripts/TryTalk.cs --entry TryTalk.Go
// 새 판을 시작해 NPC 앞으로 옮기고 대화를 연다. Game 창을 한 번 누르고 1 · 2 · 3, ↑↓ 와 Space, 마우스로 고른다. Esc 로 끝낸다.
// npc: stage(그 시기 친구) baker librarian grandma coach cafe (주민은 유치원생부터 동네에 있다)
// stage: baby kinder elementary middle high university, hearts: 0~10 (하트 단계마다 다른 대화)
// 주의: 새 판이라 에디터의 본편 저장(save.json)을 덮어쓴다.
using System.Linq;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class TryTalk
{
    public static async Task<string> Go(string npc = "baker", string stage = "elementary", int hearts = 0, string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        var save = SaveData.FreshRun("대화 체험", look, null, new System.Random());
        int lv = Rules.StageOf(Rules.ParseStage(stage)).MinLevel;
        save.Character.Xp = (lv - 1) * Rules.XpPerLevel;
        save.Character.Turn = 0;
        g.Begin(save);
        await Task.Delay(1200);
        var key = npc == "stage" ? g.Session.Data.Friends[g.Session.Stage.Key].Id : npc;
        if (hearts > 0) g.Session.Save.Hearts[key] = hearts;
        var spot = Object.FindObjectsByType<LifeSpot>(FindObjectsSortMode.None).FirstOrDefault(s => s.key == "friend" && s.npc == npc);
        if (!spot) return $"{npc} 자리가 이 시기에 없어요";
        g.player.Teleport(spot.transform.position + Vector3.back * 1.6f + Vector3.up * 0.1f);
        await Task.Delay(200);
        g.StartTalk(npc);
        var r = g.Talk.Run;
        return g.Talk.Open ? $"대화 시작: {r.NpcName} ({g.Session.Stage.Name}, 하트 {g.Session.Hearts(key)}) {r.ConvId}: {r.NpcLine.Replace("\n", " ")}" : "시작하지 못했어요";
    }
}
