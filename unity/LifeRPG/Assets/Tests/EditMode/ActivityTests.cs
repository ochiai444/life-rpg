using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>행동마다 맞는 장면이 나오는지: 장면은 게임 모양이 아니라 행동 종류(Id)로 정한다</summary>
    public class ActivityTests
    {
        [SetUp] public void SetUp() => TestData.Load();

        static readonly Dictionary<(StageKey, ActionKey, string), (string id, ActScene scene, Type game)> Want = new()
        {
            [(StageKey.Baby, ActionKey.Intel, null)] = ("read", ActScene.Board, typeof(TimingGame)),
            [(StageKey.Baby, ActionKey.Strength, null)] = ("drink", ActScene.Board, typeof(MashGame)),
            [(StageKey.Baby, ActionKey.Sense, null)] = ("sing", ActScene.Board, typeof(RhythmGame)),
            [(StageKey.Baby, ActionKey.Social, null)] = ("peekaboo", ActScene.Board, typeof(ReactGame)),
            [(StageKey.Kinder, ActionKey.Intel, null)] = ("stack", ActScene.Board, typeof(StackGame)),
            [(StageKey.Kinder, ActionKey.Strength, null)] = ("run", ActScene.Board, typeof(MashGame)),
            [(StageKey.Kinder, ActionKey.Sense, null)] = ("draw", ActScene.Board, typeof(TimingGame)),
            [(StageKey.Kinder, ActionKey.Social, null)] = ("house", ActScene.Board, typeof(OrderGame)),
            [(StageKey.Elementary, ActionKey.Intel, null)] = ("dictation", ActScene.Board, typeof(QuizGame)),
            [(StageKey.Elementary, ActionKey.Strength, null)] = ("taekwondo", ActScene.Board, typeof(PowerGame)),
            [(StageKey.Elementary, ActionKey.Sense, null)] = ("piano", ActScene.Piano, typeof(RhythmGame)),
            [(StageKey.Elementary, ActionKey.Social, null)] = ("party", ActScene.Board, typeof(TalkGame)),
            [(StageKey.Middle, ActionKey.Intel, null)] = ("study", ActScene.Board, typeof(QuizGame)),
            [(StageKey.Middle, ActionKey.Strength, null)] = ("soccer", ActScene.FreeKick, typeof(FreeKickGame)),
            [(StageKey.Middle, ActionKey.Sense, null)] = ("drums", ActScene.Board, typeof(RhythmGame)),
            [(StageKey.Middle, ActionKey.Social, null)] = ("council", ActScene.Board, typeof(TalkGame)),
            [(StageKey.Middle, ActionKey.Strength, "soccer")] = ("soccer", ActScene.FreeKick, typeof(FreeKickGame)),
            [(StageKey.Middle, ActionKey.Strength, "baseball")] = ("baseball", ActScene.Batting, typeof(BattingGame)),
            [(StageKey.Middle, ActionKey.Strength, "tennis")] = ("tennis", ActScene.Rally, typeof(RallyGame)),
            [(StageKey.High, ActionKey.Strength, "tennis")] = ("tennis", ActScene.Rally, typeof(RallyGame)),
            [(StageKey.High, ActionKey.Strength, "basketball")] = ("basketball", ActScene.FreeThrow, typeof(FreeThrowGame)),
            [(StageKey.High, ActionKey.Strength, "baseball")] = ("baseball", ActScene.Batting, typeof(BattingGame)),
            // 그 시기에 없는 운동 · 다른 행동에 붙은 운동 이름은 원래 행동으로
            [(StageKey.Kinder, ActionKey.Strength, "baseball")] = ("run", ActScene.Board, typeof(MashGame)),
            [(StageKey.Elementary, ActionKey.Strength, "soccer")] = ("taekwondo", ActScene.Board, typeof(PowerGame)),
            [(StageKey.High, ActionKey.Strength, "soccer")] = ("basketball", ActScene.FreeThrow, typeof(FreeThrowGame)),
            [(StageKey.Middle, ActionKey.Sense, "baseball")] = ("drums", ActScene.Board, typeof(RhythmGame)),
            [(StageKey.High, ActionKey.Intel, null)] = ("night_study", ActScene.Study, typeof(AwakeGame)),
            [(StageKey.High, ActionKey.Strength, null)] = ("basketball", ActScene.FreeThrow, typeof(FreeThrowGame)),
            [(StageKey.High, ActionKey.Sense, null)] = ("dance", ActScene.Dance, typeof(RhythmGame)),
            [(StageKey.High, ActionKey.Social, null)] = ("volunteer", ActScene.Clean, typeof(CollectGame)),
        };

        static void Same((string id, ActScene scene, Type game) want, Activity act, string where)
        {
            Assert.AreEqual(want.id, act.Id, where);
            Assert.AreEqual(want.scene, Activities.SceneOf(act.Id), where);
            Assert.IsInstanceOf(want.game, act.Game, where);
            Assert.IsNotEmpty(act.Help, where);
        }

        [Test] public void 시기마다_행동마다_정해진_장면이_나온다()
        {
            foreach (var kv in Want)
            {
                var (stage, key, variant) = kv.Key;
                Same(kv.Value, Activities.Make(stage, key, variant, JsRandom.Seeded(5), TestData.Load()), $"{stage} {key} {variant}");
            }
            foreach (var stage in new[] { StageKey.Baby, StageKey.Kinder, StageKey.Elementary, StageKey.Middle, StageKey.High })
                foreach (var key in new[] { ActionKey.Intel, ActionKey.Strength, ActionKey.Sense, ActionKey.Social })
                    Assert.IsTrue(Want.ContainsKey((stage, key, null)), $"표에 없는 행동 {stage} {key}");
            // 어느 시기든 같은 것: 알바 · 도서관
            foreach (var stage in new[] { StageKey.Kinder, StageKey.Elementary, StageKey.Middle, StageKey.High })
            {
                Same(("memory", ActScene.Board, typeof(MemoryGame)), Activities.Make(stage, ActionKey.Intel, "memory", JsRandom.Seeded(5), TestData.Load()), stage + " memory");
                Same(("book", ActScene.Book, typeof(BookGame)), Activities.Make(stage, ActionKey.Intel, "book", JsRandom.Seeded(5), TestData.Load()), stage + " book");
            }
            Same(("cafe", ActScene.Board, typeof(OrderGame)), Activities.Make(StageKey.High, ActionKey.Job, null, JsRandom.Seeded(5), TestData.Load()), "cafe");
            Assert.AreEqual(ActScene.None, Activities.SceneOf(Activities.ActivityId(StageKey.High, ActionKey.Rest)));
        }

        [Test] public void 어느_운동을_골라도_오르는_양과_피로는_같고_이름만_다르다()
        {
            foreach (var stage in new[] { StageKey.Middle, StageKey.High })
                foreach (Grade grade in Enum.GetValues(typeof(Grade)))
                {
                    (string msg, string stats, double fatigue, int xp, double coins, string diary) Do(string sport)
                    {
                        var save = SaveData.FreshRun("시험", "male-a", null, new Random(3));
                        save.Character.Xp = (Rules.Stages.First(x => x.Key == stage).MinLevel - 1) * Rules.XpPerLevel;
                        var s = new LifeSession(save, TestData.Load());
                        Assert.IsNotNull(s.StartAction(ActionKey.Strength, sport));
                        var o = s.FinishAction(ActionKey.Strength, grade, sport);
                        return (o.Result.Message, string.Join(",", s.C.Stats), s.C.Fatigue, s.C.Xp, s.Save.Coins, s.ActionTitle(ActionKey.Strength, sport));
                    }
                    var plain = Do(null);
                    Assert.AreEqual(plain, Do(Activities.SportsFor(stage)[0]));
                    foreach (var sport in Activities.SportsFor(stage).Skip(1))
                    {
                        var r = Do(sport);
                        Assert.AreEqual((plain.stats, plain.fatigue, plain.xp, plain.coins), (r.stats, r.fatigue, r.xp, r.coins), $"{stage} {sport} {grade}");
                        StringAssert.StartsWith(Activities.SportName(sport), r.msg);
                        Assert.AreEqual(Activities.SportName(sport), r.diary);
                    }
                }
        }

        [Test] public void 피아노와_댄스는_규칙이_같아도_장면이_다르다()
        {
            var piano = (RhythmGame)Activities.GameFor("piano", JsRandom.Seeded(1));
            var dance = (RhythmGame)Activities.GameFor("dance", JsRandom.Seeded(1));
            Assert.AreEqual(piano.LaneCount, dance.LaneCount);
            Assert.AreEqual(ActScene.Piano, Activities.SceneOf("piano"));
            Assert.AreEqual(ActScene.Dance, Activities.SceneOf("dance"));
        }

        [Test] public void 모든_행동_종류에_장면과_설명이_있고_모르는_이름은_알려_준다()
        {
            foreach (var id in Activities.HelpText.Keys) Assert.DoesNotThrow(() => Activities.SceneOf(id), id);
            Assert.Throws<ArgumentException>(() => Activities.SceneOf("piano2"));
        }

        [Test] public void 이야기와_의뢰_속_미니게임도_장면이_있다()
        {
            var used = TestData.Load().StoryEvents.SelectMany(e => e.Steps).Where(s => s.Do == "minigame").Select(s => s.Activity).ToList();
            Assert.Greater(used.Count, 5);
            foreach (var id in used)
            {
                Assert.DoesNotThrow(() => Activities.SceneOf(id), id);
                if (id != "book") Assert.IsNotNull(Activities.GameFor(id, JsRandom.Seeded(2), TestData.Load()), id);
            }
        }
    }
}
