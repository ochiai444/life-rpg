using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>일상 대사 (daily_talk.json): 데이터 합치기 · 조건 · 방금 한 말 안 되풀이</summary>
    public class DailyTalkTests
    {
        GameData data;
        static readonly string[] Weathers = { "sunny", "rain", "breeze", "festival" }, Slots = { "아침", "오후", "저녁" },
            Stages = { "baby", "kinder", "elementary", "middle", "high", "university" };

        [SetUp] public void SetUp() => data = TestData.Load();

        IEnumerable<(string name, string[][] lines, TalkLine[][] cond)> All() =>
            data.Friends.Values.Select(f => (f.Name, f.Lines, f.Conditional)).Concat(data.Residents.Select(r => (r.Name, r.Lines, r.Conditional)));

        [Test] public void 친구_6과_주민_5에게_일상_대사가_합쳐진다()
        {
            Assert.AreEqual(6, data.Friends.Count);
            Assert.AreEqual(5, data.Residents.Count);
            int total = 0;
            foreach (var (name, lines, cond) in All())
            {
                Assert.AreEqual(4, lines.Length, name);
                Assert.IsTrue(lines.All(t => t.Length >= 5), $"{name}: 원래 대사 + 일상 대사 3마디");
                Assert.AreEqual(4, cond.Length, name);
                foreach (var l in cond.SelectMany(t => t))
                {
                    Assert.IsNotEmpty(l.Text, name);
                    Assert.IsNotEmpty(l.When, name);
                    foreach (var kv in l.When)
                    {
                        var allowed = kv.Key switch { "weather" => Weathers, "slot" => Slots, "stage" => Stages, _ => null };
                        Assert.IsNotNull(allowed, $"{name}: 모르는 조건 {kv.Key}");
                        foreach (var v in kv.Value) CollectionAssert.Contains(allowed, v, $"{name}: {kv.Key}={v}");
                    }
                }
                total += cond.Sum(t => t.Length) + 3 * 4;
            }
            Assert.AreEqual(264, total, "일상 대사 264마디 (11명 x 4단계 x 6)");
        }

        [Test] public void 조건이_맞는_대사만_후보가_된다()
        {
            var baker = data.Residents.First(r => r.Id == "baker");
            var rain = baker.Conditional[1].First(l => l.When.ContainsKey("weather") && l.When["weather"].Contains("rain"));
            var rng = JsRandom.Seeded(5);
            var sunny = Enumerable.Range(0, 400).Select(_ => Extras.DailyLine(baker.Lines, baker.Conditional, 5, "sunny", "아침", "high", null, rng)).ToHashSet();
            var rainy = Enumerable.Range(0, 400).Select(_ => Extras.DailyLine(baker.Lines, baker.Conditional, 5, "rain", "아침", "high", null, rng)).ToHashSet();
            CollectionAssert.DoesNotContain(sunny, rain.Text);
            CollectionAssert.Contains(rainy, rain.Text);
            // 주민도 앞의 두 마디만이 아니라 그 단계 대사를 모두 고른다
            foreach (var l in baker.Lines[1]) CollectionAssert.Contains(rainy, l);
            // 시기 조건: 고등학생 대사는 아기 때 안 나온다
            var high = baker.Conditional[2].First(l => l.When.ContainsKey("stage"));
            var baby = Enumerable.Range(0, 400).Select(_ => Extras.DailyLine(baker.Lines, baker.Conditional, 8, "breeze", "저녁", "baby", null, rng)).ToHashSet();
            CollectionAssert.DoesNotContain(baby, high.Text);
            Assert.IsTrue(new TalkLine { When = { ["slot"] = new[] { "아침" }, ["weather"] = new[] { "rain" } } }.Matches("rain", "아침", "baby"));
            Assert.IsFalse(new TalkLine { When = { ["slot"] = new[] { "아침" }, ["weather"] = new[] { "rain" } } }.Matches("sunny", "아침", "baby"));
        }

        [Test] public void 방금_한_말은_바로_다시_안_나온다()
        {
            var s = LifeSession.NewGame("하늘", "male-a", null, null, new Random(11));
            s.NewDaySetup(false);
            foreach (var id in new[] { "stage", "baker" })
            {
                string prev = null;
                var seen = new HashSet<string>();
                for (int i = 0; i < 60; i++)
                {
                    var line = s.Talk(id).Line;
                    Assert.IsNotEmpty(line);
                    Assert.AreNotEqual(prev, line, $"{id} {i}번째");
                    prev = line;
                    seen.Add(line);
                }
                Assert.Greater(seen.Count, 2, id);
            }
            // 후보가 한 마디뿐이면 그 말을 한다
            Assert.AreEqual("a", Extras.DailyLine(new[] { new[] { "a" } }, null, 0, "sunny", "아침", "baby", "a", JsRandom.Seeded(1)));
        }

        [Test] public void 대사가_바뀌어도_하트와_보상은_그대로()
        {
            var s = LifeSession.NewGame("하늘", "male-a", null, null, new Random(3));
            s.NewDaySetup(false);
            var t = s.Talk("baker");
            Assert.AreEqual(1, t.Gained);
            Assert.AreEqual(0, s.Talk("baker").Gained);
            Assert.AreEqual(1, s.Hearts("baker"));
        }
    }
}
