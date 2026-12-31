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
            beats.SelectMany(b => b.ByGrade != null ? b.ByGrade.SelectMany(g => Flat(g.beats)) : b.IfKind != null ? Flat(b.Then).Concat(Flat(b.Else)) : new[] { b });

        /// <summary>그 이벤트가 열리는 레벨 · 시간의 새 판</summary>
        LifeSession Opened(string id)
        {
            var e = data.StoryEvents.Single(x => x.Id == id);
            if (e.Routes.Count == 0)
            {
                var open = At(e.MinLevel, Array.IndexOf(Rules.Slots, e.Slots[0]));
                if (e.HeartNpc != null) open.Save.Hearts[e.HeartNpc] = e.HeartMin;
                return open;
            }
            // 에필로그: 성적의 길 (앞 이야기를 보고 정해진 밤이 지난 아침)
            var save = SaveData.FreshRun("하늘", "male-a", null, new Random(3));
            foreach (var before in e.After) { save.StorySeen[before] = 1; save.StoryDone.Add(before + "/next"); save.StoryDone.Add(before + "/later"); }
            return At(e.Routes[0].MinLevel, (1 + e.NightsAfter) * 3 - 3, save);
        }

        [Test] public void 대본_19개를_읽고_열리는_이벤트는_빠진_기능이_없다()
        {
            Assert.AreEqual(19, data.StoryEvents.Count);
            Assert.AreEqual(109, data.StoryEvents.Sum(e => e.Steps.Count));
            foreach (var id in StoryEvent.Ready)
            {
                var e = data.StoryEvents.Single(x => x.Id == id);
                Assert.IsEmpty(e.Missing, id);
                foreach (var b in Flat(e.Steps.SelectMany(s => s.Beats).Concat(e.NextDay?.Beats ?? new()).Concat(e.EndBeats ?? new()).Concat(e.CatchBeats ?? new())))
                {
                    if (b.Talk != null) Assert.That(b.Talk.First.Choices.Count, Is.InRange(2, 3), b.Talk.Id);
                    if (b.Line != null) Assert.IsNotEmpty(b.Who, b.Line);
                }
            }
            foreach (var e in data.StoryEvents) Assert.IsEmpty(e.Missing, e.Id);
        }

        [Test] public void 레벨_4_아침이나_오후에_민준에게만_열린다()
        {
            Assert.IsNull(At(3).StoryToStart(), "유치원 레벨 3");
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

        [Test] public void 열리는_이야기마다_끝까지_가고_보상과_다음_날_일기가_남는다()
        {
            foreach (var id in StoryEvent.Ready)
            {
                var s = Opened(id);
                var e = s.StoryById(id);
                if (e.StartRest) Assert.AreEqual(e, s.StoryAtRest(), id);
                else CollectionAssert.Contains(s.StoriesToStart(e.StartNpc), e, id);
                double coins = s.Save.Coins, fatigue = s.C.Fatigue;
                var before = (s.C.Xp, Turn: s.C.Turn);
                s.StartStory(e);
                int hearts = e.HeartsNpc == null ? 0 : s.Hearts(e.HeartsNpc);
                foreach (var step in e.Steps)
                {
                    if (step.Waits)
                    {
                        // 때가 될 때까지 미뤄 두고, 때가 되면 저절로 이어진다
                        Assert.IsNull(s.ActiveStory, id);
                        Assert.IsFalse(s.ResumeStory(), id);
                        if (step.WaitSeen != null) { s.Save.StorySeen[step.WaitSeen] = s.Day; s.Save.StoryDone.Add(step.WaitSeen + "/next"); Assert.IsFalse(s.ResumeStory(), id); }
                        s = At(e.MinLevel, s.C.Turn + 3, SaveData.FromJson(s.Save.ToJson()));
                        e = s.StoryById(id);
                        before = (s.C.Xp, s.C.Turn);
                        coins = s.Save.Coins; fatigue = s.C.Fatigue;
                        Assert.IsTrue(s.ResumeStory(), id);
                    }
                    Assert.AreEqual(step.Id, s.ActiveStep.Id);
                    foreach (var b in step.Beats.Where(b => b.ByEnding != null)) Assert.AreEqual(Rules.Endings.Count(), b.ByEnding.Count, "엔딩마다 한 줄");
                    foreach (var talk in Flat(step.Beats).Where(b => b.Talk != null))
                        for (var run = s.StoryTalk(talk); !run.Done;) Assert.IsNotEmpty(run.Choose(0).Reply, talk.Talk.Id);
                    s.AdvanceStory();
                }
                Assert.IsNull(s.ActiveStory, id);
                if (e.HeartsNpc != null) coins += Extras.AddHearts(hearts, e.HeartsAdd).reward + s.StoryHeartStories.Sum(st => st.Coins);   // 하트가 차면서 받는 것
                Assert.AreEqual(coins + e.Coins, s.Save.Coins, id);
                // 하룻밤이 지나는 이야기(대학 메인 · 에필로그)만 다음 날 아침이 된다
                if (e.Overnight) before.Turn = (before.Turn / 3 + 1) * 3;
                Assert.AreEqual((before, fatigue), ((s.C.Xp, s.C.Turn), s.C.Fatigue), id);
                CollectionAssert.IsSubsetOf(e.Sets, s.Save.StorySets, id);
                if (e.HeartsNpc != null) Assert.AreEqual(hearts + e.HeartsAdd, s.Hearts(e.HeartsNpc), id);
                if (e.Quest) Assert.AreEqual(40, e.Coins, id);
                if (e.NextDay == null) continue;
                var next = At(e.MinLevel, e.Overnight ? s.C.Turn : (s.C.Turn / 3 + 1) * 3, SaveData.FromJson(s.Save.ToJson()));
                Assert.AreEqual(e, next.StoryNextDay(), id);
                int lines = next.Save.Diary.Count;
                next.FinishNextDay(e);
                Assert.AreEqual(lines + 1, next.Save.Diary.Count, id + " 다음 날 일기");
            }
        }

        [Test] public void 아기는_저녁에_엄마에게_열리고_기억은_끊기지_않고_이어진다()
        {
            Assert.IsTrue(At(2, 0).StoriesToStart("mom").All(e => e.Quest), "아침에는 의뢰만");
            Assert.AreEqual("baby-main", At(2, 2).StoryToStart("mom").Id);
            var steps = data.StoryEvents.Single(e => e.Id == "baby-main").Steps;
            for (int i = 1; i < steps.Count; i++) Assert.IsTrue(steps[i].ChainsAfter(steps[i - 1]), steps[i].Id);
        }

        [Test] public void 의뢰를_하는_중에도_메인이_열리고_끝나면_하던_의뢰를_이어서_한다()
        {
            var s = At(2, 0);
            CollectionAssert.AreEqual(new[] { "baby-q1", "baby-q2" }, s.StoriesToStart("mom").Select(e => e.Id));
            s.StartStory(s.StoryById("baby-q1"));
            s.AdvanceStory();
            s = At(2, 2, SaveData.FromJson(s.Save.ToJson()));   // 저녁
            Assert.AreEqual("baby-main", s.StoryToStart().Id, "메인이 먼저");
            s.StartStory(s.StoryToStart());
            Assert.IsEmpty(s.StoriesToStart("mom"), "메인을 하는 중에는 의뢰가 안 열린다");
            s = new LifeSession(SaveData.FromJson(s.Save.ToJson()));
            Assert.IsFalse(s.ResumeStory());
            while (s.ActiveStory.Id == "baby-main") s.AdvanceStory();
            Assert.IsTrue(s.StorySeen("baby-main"));
            Assert.AreEqual(("baby-q1", 1), (s.ActiveStory.Id, s.Save.StoryStep), "그만둔 단계부터");
            // 의뢰끼리도 바꿔 가며 한다
            s = At(2, 3, s.Save);
            Assert.AreEqual("baby-main", s.StoryNextDay().Id, "의뢰를 하는 중에도 다음 날 장면이 나온다");
            s.StartStory(s.StoryById("baby-q2"));
            Assert.AreEqual(1, s.Save.StoryParked["baby-q1"]);
            while (s.ActiveStory?.Id == "baby-q2") s.AdvanceStory();
            Assert.AreEqual("baby-q1", s.ActiveStory.Id);
            Assert.AreEqual(2, s.Hearts("mom"));
            // 시기가 끝나면 하던 의뢰도 놓친 것이 된다
            s = At(3, 9, s.Save);
            s.SettleStories();
            Assert.IsNull(s.ActiveStory);
            Assert.IsTrue(s.StoryDone("baby-q1", "missed"));
            Assert.IsFalse(s.StoryDone("baby-q2", "missed"));
        }

        [Test] public void 소리_빈칸은_아기_이야기부터_생기고_찾은_것만_채워진다()
        {
            var s = Opened("baby-main");
            Assert.IsNull(s.SoundSlots());
            s.StartStory(s.StoryToStart("mom"));
            while (s.ActiveStory != null) s.AdvanceStory();
            Assert.AreEqual(5, s.SoundSlots().Length);
            Assert.IsFalse(s.SoundSlots().Any(x => x.Found));
            s.Save.StorySets.Add("sound-step");
            Assert.AreEqual("타닥, 탁", s.SoundSlots().Single(x => x.Found).Text);
            // 못 보고 유치원에 가도 빈칸은 생긴다
            var kinder = At(4);
            kinder.SettleStories();
            Assert.AreEqual(5, kinder.SoundSlots().Length);
            Assert.IsTrue(kinder.Save.Diary.Any(d => d.Text.Contains("빈칸을 다섯 개")));
        }

        [Test] public void 장면_안의_조건은_끝낸_이야기와_들은_숨은_이야기를_본다()
        {
            var s = At(4);
            var seen = new StoryBeat { IfKind = "seen", IfValue = "kinder-main" };
            var told = new StoryBeat { IfKind = "story", IfValue = "coach:주장 완장" };
            Assert.IsFalse(s.StoryIf(seen) || s.StoryIf(told));
            s.Save.StorySeen["kinder-main"] = 1;
            s.Save.Stories.Add("coach:주장 완장");
            Assert.IsTrue(s.StoryIf(seen) && s.StoryIf(told));
        }

        [Test] public void 대학_메인은_첫_밤을_보낸_뒤에_열리고_이틀_뒤_일기가_남는다()
        {
            var s = At(13, 5);
            s.Save.Character.Xp = 13 * Rules.XpPerLevel - 20;
            s.FinishAction(ActionKey.Intel, Grade.Good);
            Assert.IsTrue(s.InUniversity);
            Assert.AreEqual(s.Day, s.Save.UniversityDay);
            Assert.AreEqual("university-q1", s.StoryToStart("doyun").Id, "들어온 날에는 의뢰만 열리고 메인은 아직");
            s.DormSleep();
            s = new LifeSession(SaveData.FromJson(s.Save.ToJson()));
            var e = s.StoryToStart("doyun");
            Assert.AreEqual("university-main", e.Id);
            int day = s.Day;
            s.StartStory(e);
            while (s.ActiveStory != null) s.AdvanceStory();
            Assert.AreEqual((day + 1, "아침"), (s.Day, s.Slot), "긴 저녁이 끝나면 다음 날 아침");
            s.NewDaySetup(true);
            bool Later() => s.Save.Diary.Any(d => d.Text.Contains("첫 줄은 삐뚤빼뚤하다"));
            Assert.IsFalse(Later(), "하룻밤 뒤에는 아직");
            for (int i = 0; i < 3; i++) { s.DormSleep(); s.NewDaySetup(true); Assert.IsTrue(Later()); }
            Assert.AreEqual(1, s.Save.Diary.Count(d => d.Text.Contains("첫 줄은 삐뚤빼뚤하다")), "한 번만");
        }

        [Test] public void 무늬_없는_밴드는_고등_메인을_끝낸_다음_날부터_찬다()
        {
            var s = At(11, 1);
            Assert.IsFalse(s.HasPlainBand, "이야기 전");
            s.Save.StorySeen["high-main"] = s.Day;
            Assert.IsFalse(s.HasPlainBand, "그날은 아직");
            s.C.Turn += 3;
            Assert.IsTrue(s.HasPlainBand, "다음 날");
        }

        [Test] public void 에필로그는_메인_뒤_세_밤과_두_길_중_하나로_쉴_때_열린다()
        {
            LifeSession With(int level, int day, Action<SaveData> set = null)
            {
                var save = SaveData.FreshRun("하늘", "male-a", null, new Random(3));
                save.StorySeen["university-main"] = 2;
                save.StoryDone.Add("university-main/next");
                set?.Invoke(save);
                return At(level, (day - 1) * 3, save);
            }
            Assert.IsNull(With(26, 4).StoryAtRest(), "두 밤");
            Assert.IsNull(With(25, 9).StoryAtRest(), "3학년이고 이웃 이야기도 다 못 들었다");
            Assert.IsNull(With(26, 5, s => s.StorySeen.Clear()).StoryAtRest(), "대학 메인을 안 봤다");
            var grades = With(26, 5);
            Assert.AreEqual("epilogue", grades.StoryAtRest().Id);
            Assert.AreNotEqual("epilogue", grades.StoryToStart("doyun")?.Id, "말을 걸어서는 안 열린다");
            StoryBeat First(LifeSession s) => s.StoryById("epilogue").Steps[0].Beats.Single(b => b.IfKind == "route");
            grades.StartStory(grades.StoryAtRest());
            Assert.IsTrue(grades.StoryIf(First(grades)));

            void Neighbors(SaveData s)
            {
                foreach (var r in data.Residents) foreach (var t in r.Stories) s.Stories.Add($"{r.Id}:{t.Value.Title}");
                s.StorySeen["university-q1"] = s.StorySeen["university-q2"] = 2;
            }
            var near = With(14, 5, Neighbors);
            Assert.AreEqual(10, near.Save.Stories.Count);
            near.StartStory(near.StoryAtRest());
            near = new LifeSession(SaveData.FromJson(near.Save.ToJson()));
            Assert.IsFalse(near.StoryIf(First(near)));
            while (near.ActiveStory != null) near.AdvanceStory();
            Assert.IsNull(near.StoryAtRest(), "한 번만");
            bool Later(LifeSession s) => s.Save.Diary.Any(d => d.Text.Contains("그 비 오던 봄밤이"));
            near.NewDaySetup(true);
            Assert.IsFalse(Later(near));
            near.GradeXp(12 * Rules.XpPerLevel);
            Assert.IsTrue(Later(near), "이웃의 길로 먼저 봤으면 4학년이 되는 날");
            while (grades.ActiveStory != null) grades.AdvanceStory();
            grades.NewDaySetup(true);
            Assert.IsFalse(Later(grades), "성적의 길로 봤으면 남지 않는다");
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
