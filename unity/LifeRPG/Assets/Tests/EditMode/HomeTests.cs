// 집 드나들기: 집 안에서 저장한 것이 그대로 돌아오는지, 예전 저장도 읽히는지, 집에서 나누는 엄마와의 대화
using System;
using System.IO;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace LifeRpg.Tests
{
    public class HomeTests
    {
        static readonly StageKey[] Grown = { StageKey.Kinder, StageKey.Elementary, StageKey.Middle, StageKey.High };
        GameData data;

        [SetUp] public void Load() => data = GameData.Current = GameData.FromFolder(Path.Combine(Application.dataPath, "Resources", "Data"));

        LifeSession At(StageKey stage)
        {
            var save = SaveData.FreshRun("하늘", "male-a", null, new Random(3));
            while (Rules.StageForLevel(save.Character.Xp / Rules.XpPerLevel + 1).Key < stage) save.Character.Xp += 10;
            var s = new LifeSession(save, null, new Random(3));
            s.NewDaySetup(false);
            return s;
        }

        [Test] public void 집_안에서_저장하면_집_안으로_돌아온다()
        {
            var save = At(StageKey.Middle).Save;
            save.Place = "home";
            var back = SaveData.FromJson(save.ToJson());
            Assert.AreEqual("home", back.Place);
            Assert.AreEqual(save.Character.Xp, back.Character.Xp);
        }

        [Test] public void 예전_저장과_이상한_자리는_동네로_읽는다()
        {
            string json = At(StageKey.High).Save.ToJson();
            StringAssert.Contains("\"place\":\"\"", json.Replace(" ", ""));
            Assert.AreEqual("", SaveData.FromJson(json.Replace("\"place\"", "\"unknown\"")).Place);
            Assert.AreEqual("", SaveData.FromJson(json.Replace("\"place\"", "\"old\"").Insert(1, "\"place\":\"moon\",")).Place);
        }

        [Test] public void 엄마_대화는_시기마다_셋이고_두_줄을_넘지_않는다()
        {
            Assert.AreEqual(Grown, data.HomeTalks.Keys.OrderBy(k => k).ToArray());
            foreach (var c in data.HomeTalks.Values.SelectMany(v => v).SelectMany(c => c.Next == null ? new[] { c.First } : new[] { c.First, c.Next }))
            {
                Assert.That(c.Choices.Count, Is.InRange(2, 3), c.Npc);
                foreach (var line in c.Choices.Select(x => x.Reply).Append(c.Npc)) Assert.LessOrEqual(line.Split('\n').Length, 2, line);
            }
            foreach (var v in data.HomeTalks.Values) Assert.AreEqual(3, v.Length);
            var ids = data.HomeTalks.Values.SelectMany(v => v).Select(c => c.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }

        [Test] public void 집에서는_그_시기의_엄마_대화가_나오고_하트는_하루_한_번()
        {
            foreach (var stage in Grown)
            {
                var s = At(stage);
                var ids = data.HomeTalks[stage].Select(c => c.First.Npc).ToList();
                double before = s.Hearts("mom"), xp = s.C.Xp;
                string last = null;
                for (int i = 0; i < 6; i++)
                {
                    var run = s.BeginTalk("mom");
                    CollectionAssert.Contains(ids, run.Outcome.Line, stage.ToString());
                    Assert.AreNotEqual(last, run.Outcome.Line);
                    last = run.Outcome.Line;
                }
                Assert.AreEqual(before + 1, s.Hearts("mom"));
                Assert.AreEqual(xp, s.C.Xp);
            }
        }

        /// <summary>고등 의뢰의 "집에서 한 번 쉬기" 단계를 하는 중</summary>
        LifeSession Napping(int turn)
        {
            var save = SaveData.FreshRun("하늘", "male-a", null, new Random(3));
            save.Character.Xp = 1230;
            save.Character.Turn = turn;
            save.StoryActive = "high-q1";
            save.StoryStep = data.StoryEvents.First(e => e.Id == "high-q1").StepIndex("nap");
            return new LifeSession(save, null, new Random(3));
        }

        [Test] public void 쉬어야_하는_의뢰에서_쉰_것은_다시_켜도_남고_새_판에는_없다()
        {
            var s = Napping(0);
            Assert.IsFalse(s.StoryActed(s.ActiveStep));
            s.FinishAction(ActionKey.Strength, Grade.Good);
            Assert.IsFalse(s.StoryActed(s.ActiveStep), "다른 행동은 쉰 것이 아니다");
            s.FinishAction(ActionKey.Rest, Grade.Good, null, false);
            Assert.IsTrue(s.StoryActed(s.ActiveStep));
            var again = new LifeSession(SaveData.FromJson(s.Save.ToJson()), null, new Random(3));
            Assert.AreEqual("nap", again.ActiveStep.Id);
            Assert.IsTrue(again.StoryActed(again.ActiveStep));
            again.AdvanceStory();
            Assert.AreEqual("bench", again.ActiveStep.Id);
            Assert.IsFalse(again.StoryActed(again.ActiveStep));
            var other = Napping(0);
            Assert.IsFalse(other.StoryActed(other.ActiveStep));
        }

        [Test] public void 저녁에_쉬어_다음_날_장면이_먼저_나와도_쉰_것이_남는다()
        {
            var s = Napping(2);
            s.Save.StorySeen["high-main"] = s.Day;
            s.FinishAction(ActionKey.Rest, Grade.Good, null, false);
            Assert.AreEqual("high-main", s.StoryNextDay()?.Id);
            s.FinishNextDay(s.StoryNextDay());
            Assert.AreEqual("nap", s.ActiveStep.Id);
            Assert.IsTrue(s.StoryActed(s.ActiveStep));
        }

        [Test] public void 문서와_게임의_집_대화_파일이_같다() =>
            Assert.AreEqual(File.ReadAllText(Path.Combine(Application.dataPath, "../../../docs/content/home_talk.json")).Replace("\r", ""), File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/home_talk.json")).Replace("\r", ""));
    }
}
