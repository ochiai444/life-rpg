// 나이트 리그 진행 (LifeGame 의 한 부분): 박 코치에게 말을 걸어 열고, 저녁 농구장에서 경기한 뒤 다음 날 아침이 된다.
// 규칙 · 기록은 Core 의 League.cs, 무대는 StoryStageLeague.cs, 던지는 화면은 FreeThrowView.
using System;
using System.Collections;
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    /// <summary>코치 메뉴에 나오는 줄</summary>
    void LeagueRows(string npc)
    {
        if (npc != "coach") return;
        var tone = Palette.Sodium * new Color(1, 1, 1, 0.35f);
        void Go(Action then) { afterModal = null; CloseModal(); then(); }
        if (Session.CanSleepToMeet)
            Row("🌙 내일은 체육대회! 일찍 들어가 푹 자기   (내일 아침으로 · 경험치는 그대로)", 76, tone, ("자러 가기", () => Go(() => { Session.SleepToMeet(); Persist(); State = Mode.Busy; Night(); }), true));
        if (Session.LeagueInviteOpen)
            Row("🏀 코치님이 뭔가 숨기고 있다   (이야기 · 시간이 흐르지 않아요)", 76, tone, ("물어보기", () => Go(PlayLeagueInvite), true));
        if (Session.LeagueNext is { } r)
            Row($"🏀 나이트 리그 {r.Name} · 상대 {r.Rival}   (저녁 경기 · 끝나면 내일 아침)", 76, tone, ("경기하러 가기", () => Go(PlayLeague), true));
    }

    /// <summary>이야기가 없을 때 위쪽 안내: 대회가 기다리고 있다</summary>
    string LeagueGoal() => Session.CanSleepToMeet ? "내일은 체육대회! 박 코치에게 말 걸고 푹 자기"
        : Session.LeagueInviteOpen ? "박 코치에게 말 걸어 보기"
        : Session.LeagueNext is { } r ? $"나이트 리그 {r.Name}: 박 코치에게 말 걸기" : null;

    void PlayLeagueInvite()
    {
        StartCoroutine(Run());

        IEnumerator Run()
        {
            npcFigures.TryGetValue("coach", out var who);
            OpenStoryScreen();
            StorySet.BeginScene(player, who);
            if (who) FaceFriend(who);
            yield return Story.Play(Session.Data.League.Invite.Steps[0].Beats, Session);
            bool done = !Story.Aborted;
            if (done) { Session.AcceptLeague(); Persist(); }
            CloseStoryScreen();
            RefreshHud();
            if (done) Toast("🏀", "나이트 리그", "준비되면 박 코치에게 말을 걸어요. 안 나가도 괜찮아요", "pink");
        }
    }

    /// <summary>경기 하나: 저녁으로 → 앞 장면 → 번갈아 던지기 → 결과 저장 → 뒤 장면 → 다음 날 아침</summary>
    public void PlayLeague()
    {
        var round = Session.LeagueNext;
        if (round == null || !FreeThrow) return;
        LeagueMatch match = null;
        StartCoroutine(Fade(() =>
        {
            LeaveHouse();
            SceneLight(2);
            SyncSlot(true);
            player.Teleport(StoryStage.DrillHero);
        }, $"🏀 나이트 리그 {round.Name}", () => StartCoroutine(Run())));

        IEnumerator Run()
        {
            OpenStoryScreen();
            npcFigures.TryGetValue("coach", out var coach);
            StorySet.BeginScene(player, coach);
            StorySet.SetLeague(round, Session.LeagueCheer());
            Face();
            yield return Story.Play(round.Scene.Steps[0].Beats, Session, Play);
            bool played = match != null && match.Done;
            if (played) { Story.Dark(1, 0.35f); yield return new WaitForSeconds(0.4f); }
            CloseStoryScreen();
            StorySet.ClearLeague();
            storyLight = null;
            if (!played)
            {
                // 던지기 전에 그만뒀다: 아무것도 바뀌지 않는다
                RefreshStory();
                SyncSlot(true);
                RefreshHud();
                yield break;
            }
            if (match.Won) Toast("🏀", $"나이트 리그 {round.Name} 승리!", $"{match.My} : {match.Theirs} · 🪙 +{round.Coins}", "pink");
            else Toast("🏀", $"나이트 리그 {round.Name}", $"{match.My} : {match.Theirs} · 내일 다시 할 수 있어요", "mint");
            RefreshHud();
            State = Mode.Busy;
            Night();
        }

        void Face()
        {
            StorySet.FillPower = 1.2f;
            StandAt(StoryStage.DrillHero, StoryStage.DrillHero + Vector3.right);
            StorySet.FrameLeague();
            StorySet.Fill(1);
        }

        IEnumerator Play(Action<Grade> done)
        {
            bool over = false;
            StorySet.DropCam();
            StorySet.LeaguePlay();
            match = Session.StartLeagueMatch();
            FreeThrow.Begin(match, player, match.Title, match.Help, g => { done(g); over = true; }, StorySet.LeagueRivalRig);
            FreeThrow.Landed = (rival, shot) => StorySet.LeagueReact(rival, shot.Made);
            FreeThrow.Finished = () => { Session.FinishLeagueMatch(match); Persist(); };   // 결과 글자나 마무리 장면을 보다가 꺼도 남는다
            FreeThrow.Quitted = () => { Story.Abort(); over = true; };
            while (!over) yield return null;
            Face();
        }
    }
}
