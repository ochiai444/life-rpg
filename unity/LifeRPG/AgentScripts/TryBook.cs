// 본편 도서관 책 읽기를 바로 해 보기 (에디터 Play 모드에서만):
//   unity command editor.playmode start
//   unity command script run --file AgentScripts/TryBook.cs --entry TryBook.Go
// 초등학생(Lv 6) 새 판을 시작해 도서관 자리로 옮기고 책 읽기를 연다. Game 창을 한 번 누르고 → 로 넘긴다.
// stage 로 다른 시기: baby kinder elementary middle high (대학생은 도서관 자리가 없다)
// 주의: 새 판이라 에디터의 본편 저장(save.json)을 덮어쓴다.
using System.Linq;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class TryBook
{
    public static async Task<string> Go(string stage = "elementary", string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        var save = SaveData.FreshRun("책 읽기 체험", look, null, new System.Random());
        int lv = Rules.StageOf(Rules.ParseStage(stage)).MinLevel;
        save.Character.Xp = (lv - 1) * Rules.XpPerLevel;
        save.Character.Turn = 0;
        g.Begin(save);
        await Task.Delay(1200);
        var spot = Object.FindObjectsByType<LifeSpot>(FindObjectsSortMode.None).First(s => s.variant == "memory");
        g.player.Teleport(spot.transform.position + Vector3.up * 0.1f);
        await Task.Delay(200);
        g.DoAction(ActionKey.Intel, "book");
        return g.BookRead.Open ? $"책 읽기 시작: {g.Session.Stage.Name}, 「{g.BookRead.Game.Book.Title}」" : "시작하지 못했어요 (피로 · 시간 확인)";
    }
}
