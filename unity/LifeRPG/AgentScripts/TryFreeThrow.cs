// 본편 농구(자유투)를 바로 해 보기 (에디터 Play 모드에서만):
//   unity command editor.playmode start
//   unity command script run --file AgentScripts/TryFreeThrow.cs --entry TryFreeThrow.Go
// 고등학생(Lv 12) 새 판을 시작해 농구장으로 옮기고 농구 슛 연습을 연다. Game 창을 한 번 누르고 Space 로 던진다.
// 주의: 새 판이라 에디터의 본편 저장(save.json)을 덮어쓴다. look 은 male-a/female-b 처럼 처음 고르는 모습.
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class TryFreeThrow
{
    public static async Task<string> Go(string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        var save = SaveData.FreshRun("농구 체험", look, null, new System.Random());
        save.Character.Xp = 11 * Rules.XpPerLevel;   // Lv 12 고등학생
        save.Character.Turn = 0;
        g.Begin(save);
        await Task.Delay(1200);
        g.player.Teleport(new Vector3(-36, 0.1f, 8));   // 농구장 가운데 (운동 자리)
        await Task.Delay(200);
        g.DoAction(ActionKey.Strength);
        return g.FreeThrow.Open ? $"농구 시작: {g.Session.Stage.Name}, 거리 {string.Join(" · ", g.FreeThrow.Game.Distances)} m" : "시작하지 못했어요 (피로 · 시간 확인)";
    }
}
