using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>줄거리 이벤트: 대본 읽기 · 열리는 조건 · 단계 진행과 저장 · 보상 · 다음 날 · 놓쳤을 때 · 시기 끝</summary>
    public class StoryTests
    {
        const string Id = "kinder-main";
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static LifeSession At(int level, int turn = 0, SaveData from = null)
        {
            var save = from ?? SaveData.FreshRun("하늘", "male-a", null, new Random(3));
            save.Character.Xp = (level - 1) * Rules.XpPerLevel;
            save.Character.Turn = turn;
            var s = new LifeSession(save, null, new Random(3));
            s.NewDaySetup(false);
            return s;
        }

        static LifeSession Finished(int turn = 0)
        {
            var s = At(4, turn);
            s.StartStory(s.StoryToStart("minjun"));
            while (s.ActiveStory != null) s.AdvanceStory();
            return s;
        }

        static IEnumerable<StoryBeat> Flat(IEnumerable<StoryBeat> beats) =>
            beats.SelectMany(b => b.ByGrade == null ? new[] { b } : b.ByGrade.SelectMany(g => Flat(g.beats)));

        [Test] public void 대본_19개를_읽고_열리는_이벤트는_빠진_기능이_없다()
        {
            Assert.AreEqual(19, data.StoryEvents.Count);
            Assert.AreEqual(109, data.StoryEvents.Sum(e => e.Steps.Count));
            foreach (var id in StoryEvent.Ready)
            {
                var e = data.StoryEvents.Single(x => x.Id == id);
                Assert.IsEmpty(e.Missing, id);
                foreach (var b in Flat(e.Steps.SelectMany(s => s.Beats).Concat(e.NextDay?.Beats ?? new()).Concat(e.EndBeats ?? new())))
                {
                    if (b.Talk != null) Assert.That(b.Talk.First.Choices.Count, Is.InRange(2, 3), b.Talk.Id);
                    if (b.Line != null) Assert.IsNotEmpty(b.Who, b.Line);
                }
            }
            Assert.IsNotEmpty(data.StoryEvents.Single(e => e.Id == "epilogue").Missing, "아직 안 만든 기능은 표시가 남는다");
        }

        [Test] public void 레벨_4_아침이나_오후에_민준에게만_열린다()
        {
            Assert.IsNull(At(3).StoryToStart());
            Assert.AreEqual(Id, At(4).StoryToStart("minjun").Id);
            Assert.AreEqual(Id, At(4, 1).StoryToStart().Id);
            Assert.IsNull(At(4, 2).StoryToStart(), "저녁에는 안 열린다");
            Assert.IsNull(At(4).StoryToStart("baker"));
            Assert.IsNull(At(5).StoryToStart(), "초등학생이면 안 열린다");
        }

        [Test] public void 단계마다_저장되고_다시_읽으면_그_단계부터()
        {
            var s = At(4);
            s.StartStory(s.StoryToStart("minjun"));
            Assert.AreEqual("call", s.ActiveStep.Id);
            Assert.IsNull(s.StoryToStart(), "진행 중에는 새로 안 열린다");
            Assert.IsNull(s.AdvanceStory());
            s.AdvanceStory();
            var again = new LifeSession(SaveData.FromJson(s.Save.ToJson()));
            Assert.AreEqual(Id, again.ActiveStory.Id);
            Assert.AreEqual("flag", again.ActiveStep.Id);
        }

        [Test] public void 끝내면_80코인과_일기_경험치와_시간은_그대로()
        {
            var s = At(4);
            int xp = s.C.Xp, turn = s.C.Turn;
            double coins = s.Save.Coins, fatigue = s.C.Fatigue;
            s.StartStory(s.StoryToStart("minjun"));
            StoryEvent done = null;
            for (int i = 0; i < 10; i++) { Assert.IsNull(done); done = s.AdvanceStory(); }
            Assert.AreEqual(Id, done.Id);
            Assert.AreEqual(coins + 80, s.Save.Coins);
            Assert.AreEqual((xp, turn, fatigue), (s.C.Xp, s.C.Turn, s.C.Fatigue));
            CollectionAssert.Contains(s.Save.StorySets, "rewind-learned");
            StringAssert.Contains("세 번 다 무너졌다", s.Save.Diary.Last().Text);
            Assert.IsNull(s.StoryToStart(), "한 번만");
        }

        [Test] public void 내일_칸을_기억했다가_다음_날_첫마디와_일기가_바뀐다()
        {
            var s = Finished();
            var pick = s.StoryById(Id).Steps.Last().Beats.Single(b => b.Talk != null);
            s.StoryTalk(pick).Choose(1);
            Assert.AreEqual("sort", s.Save.TalkMemory[s.StoryById(Id).TomorrowMemory]);
            Assert.IsNull(s.StoryNextDay(), "그날은 아직");
            var next = At(4, 3, SaveData.FromJson(s.Save.ToJson()));
            var e = next.StoryNextDay();
            Assert.AreEqual(Id, e.Id);
            StringAssert.StartsWith("색깔 다 골라 놨네!", next.StoryTalk(e.NextDay.Beats.Single(b => b.Talk != null)).NpcLine);
            next.FinishNextDay(e);
            StringAssert.Contains("빨간 블록은 빨간 데", next.Save.Diary.Last().Text);
            Assert.IsNull(next.StoryNextDay());
            Assert.IsNull(At(4, 5, Finished().Save).StoryNextDay(), "저녁에는 안 나온다");
        }

        [Test] public void 못_보고_초등학생이_되면_일기만_남고_이사_장면은_나온다()
        {
            var s = At(4);
            s.StartStory(s.StoryToStart("minjun"));   // 하다가 만 것도 놓친 것
            s.Save.Character.Xp = 4 * Rules.XpPerLevel - 20;
            var o = s.FinishAction(ActionKey.Intel, Grade.Good);
            Assert.AreEqual(StageKey.Elementary, s.Stage.Key);
            Assert.AreEqual(Id, o.StageEnd.Id);
            Assert.IsNotEmpty(o.StageEnd.EndBeats);
            Assert.IsNull(s.ActiveStory);
            CollectionAssert.Contains(s.Save.StorySets, "rewind-learned");
            Assert.AreEqual(1, s.Save.Diary.Count(d => d.Text.Contains("무너진 적이 있다")));
            Assert.AreEqual(1, s.Save.Diary.Count(d => d.Text.Contains("이사를 갔다")));
            s.SettleStories();
            Assert.AreEqual(1, s.Save.Diary.Count(d => d.Text.Contains("무너진 적이 있다")), "두 번 쓰지 않는다");
        }

        [Test] public void 봤으면_놓친_일기는_없고_다음_날_장면은_일기로_남는다()
        {
            var s = Finished();
            s.Save.TalkMemory[Id + "-tomorrow"] = "stay";
            s.Save.Character.Xp = 4 * Rules.XpPerLevel - 20;
            Assert.IsNotNull(s.FinishAction(ActionKey.Intel, Grade.Good).StageEnd);
            Assert.IsFalse(s.Save.Diary.Any(d => d.Text.Contains("무너진 적이 있다")));
            Assert.AreEqual(1, s.Save.Diary.Count(d => d.Text.Contains("민준이 옆에 앉아 있었다")));
        }

        [Test] public void 예전_저장에는_줄거리_칸이_없어도_열린다()
        {
            var o = (Dictionary<string, object>)MiniJson.Parse(At(4).Save.ToJson());
            foreach (var k in o.Keys.Where(k => k.StartsWith("story") && k != "stories").ToList()) o.Remove(k);
            var s = SaveData.FromObject(o);
            Assert.IsNull(s.StoryActive);
            Assert.AreEqual(Id, new LifeSession(s).StoryToStart("minjun").Id);
        }
    }
}
