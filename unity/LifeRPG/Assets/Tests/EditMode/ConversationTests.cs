using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>고르는 대화 (conversations.json): 데이터 · 흐름 · 하트 그대로 · 연달아 안 나옴 · 저장</summary>
    public class ConversationTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static LifeSession Fresh(int seed = 7)
        {
            var s = LifeSession.NewGame("하늘", "male-a", null, null, new Random(seed));
            s.NewDaySetup(false);
            return s;
        }

        IEnumerable<(string name, Conversation[][] convs, List<ConvChoice> quick)> All() =>
            data.Friends.Values.Select(f => (f.Name, f.Conversations, f.QuickReplies)).Concat(data.Residents.Select(r => (r.Name, r.Conversations, r.QuickReplies)));

        [Test] public void 친구_6과_주민_5_모두_하트_단계마다_대화_3개()
        {
            int total = 0;
            foreach (var (name, convs, quick) in All())
            {
                Assert.AreEqual(4, convs.Length, name);
                Assert.IsTrue(convs.All(t => t.Length == 3), name);
                Assert.IsNotEmpty(quick, name);
                foreach (var c in convs.SelectMany(t => t))
                {
                    Assert.IsNotEmpty(c.First.Npc, c.Id);
                    Assert.That(c.First.Choices.Count, Is.InRange(2, 3), c.Id);
                    Assert.IsTrue(c.First.Choices.All(ch => ch.Text != "" && ch.Reply != ""), c.Id);
                    if (c.Next != null) Assert.That(c.Next.Choices.Count, Is.InRange(2, 3), c.Id);
                    total++;
                }
            }
            Assert.AreEqual(132, total, "11명 x 4단계 x 3개");
        }

        [Test] public void 대답을_고르면_주인공_말_반응_이어지는_말_순서로_간다()
        {
            var s = Fresh();
            var run = s.BeginTalk("baker", JsRandom.Seeded(1));
            Assert.IsFalse(run.Done);
            Assert.IsNotEmpty(run.NpcLine);
            Assert.That(run.Choices.Count, Is.InRange(2, 3));
            int steps = 0;
            while (!run.Done)
            {
                var turn = run.Choose(run.Choices.Count - 1);
                Assert.IsNotEmpty(turn.Hero);
                Assert.IsNotEmpty(turn.Reply);
                if (turn.Next != null) Assert.AreEqual(turn.Next, run.NpcLine);
                steps++;
            }
            Assert.That(steps, Is.InRange(1, 2));
            Assert.Throws<InvalidOperationException>(() => run.Choose(0));
            // 이어지는 대화(next)가 있는 것은 두 번 고른다
            var withNext = data.ResidentById("baker").Conversations.SelectMany(t => t).First(c => c.Next != null);
            s.Save.Hearts["baker"] = Array.FindIndex(data.ResidentById("baker").Conversations, t => t.Contains(withNext)) switch { 0 => 0, 1 => 4, 2 => 7, _ => 10 };
            for (int i = 0; i < 40; i++)
            {
                var r = s.BeginTalk("baker", JsRandom.Seeded((uint)i + 2));
                if (r.ConvId != withNext.Id) continue;
                Assert.IsNotNull(r.Choose(0).Next);
                Assert.AreEqual(1, r.Step);
                Assert.IsNull(r.Choose(0).Next);
                Assert.IsTrue(r.Done);
                Assert.AreEqual(0, s.Save.TalkAnswers[withNext.Id]);
                Assert.AreEqual(0, s.Save.TalkAnswers[withNext.Id + "/next"]);
                return;
            }
            Assert.Fail("이어지는 대화가 나오지 않음");
        }

        [Test] public void 하트는_하루_한_번_1개_대답과_상관없이_깎이지_않는다()
        {
            foreach (int pick in new[] { 0, 1, 2 })
            {
                var s = Fresh(20 + pick);
                var r1 = s.BeginTalk("stage", JsRandom.Seeded(3));
                double coins = s.Save.Coins;   // 시작할 때 받는 것(하트 · 퀘스트)은 예전 이야기하기와 같다. 고르는 동안은 바뀌지 않는다
                Assert.AreEqual(1, r1.Outcome.Gained);
                while (!r1.Done) r1.Choose(Math.Min(pick, r1.Choices.Count - 1));
                Assert.AreEqual(1, s.Hearts(r1.NpcKey));
                Assert.AreEqual(coins, s.Save.Coins);
                var r2 = s.BeginTalk("stage", JsRandom.Seeded(4));
                coins = s.Save.Coins;
                Assert.AreEqual(0, r2.Outcome.Gained, "같은 날 두 번째는 하트 없음 (예전과 같음)");
                while (!r2.Done) r2.Choose(Math.Min(pick, r2.Choices.Count - 1));
                Assert.AreEqual(1, s.Hearts(r2.NpcKey));
                Assert.AreEqual(coins, s.Save.Coins);
            }
            // 예전 이야기하기(Talk)와 하트 · 보상이 같다: 9개에서 10개가 되면 보상
            var a = Fresh(5); var b = Fresh(5);
            a.Save.Hearts["baker"] = 9; b.Save.Hearts["baker"] = 9;
            var oa = a.Talk("baker"); var ob = b.BeginTalk("baker").Outcome;
            Assert.AreEqual(oa.Gained, ob.Gained);
            Assert.AreEqual(oa.Reward, ob.Reward);
            Assert.AreEqual(a.Save.Coins, b.Save.Coins);
            Assert.AreEqual(a.Hearts("baker"), b.Hearts("baker"));
        }

        [Test] public void 같은_대화가_연달아_나오지_않는다_다시_켜도()
        {
            var s = Fresh(9);
            foreach (var id in new[] { "stage", "baker", "coach" })
            {
                string prev = null;
                var seen = new HashSet<string>();
                for (int i = 0; i < 50; i++)
                {
                    var r = s.BeginTalk(id, JsRandom.Seeded((uint)(i * 31 + id.Length)));
                    Assert.AreNotEqual(prev, r.ConvId, $"{id} {i}번째");
                    if (r.ConvId == TalkRun.Daily) Assert.That(r.Choices.Count, Is.InRange(2, 3));
                    prev = r.ConvId;
                    seen.Add(r.ConvId);
                }
                Assert.GreaterOrEqual(seen.Count, 3, id);
            }
            // 저장했다 다시 열어도 방금 한 대화를 기억한다
            var last = s.Save.LastTalk["baker"];
            var again = new LifeSession(SaveData.FromJson(s.Save.ToJson()), data, new Random(1));
            for (uint i = 0; i < 20; i++)
            {
                var copy = new LifeSession(SaveData.FromJson(s.Save.ToJson()), data, new Random(1));
                Assert.AreNotEqual(last, copy.BeginTalk("baker", JsRandom.Seeded(i)).ConvId);
            }
            Assert.AreEqual(last, again.Save.LastTalk["baker"]);
        }

        [Test] public void 고른_대답을_기억했다가_더_친해지면_첫마디가_바뀐다()
        {
            var mem = data.Residents.First(r => r.Id == "baker").Conversations.SelectMany(t => t).First(c => c.First.Choices.Any(ch => ch.RememberMemory != null));
            var recall = data.Residents.First(r => r.Id == "baker").Conversations.SelectMany(t => t).First(c => c.RecallMemory == mem.First.Choices[1].RememberMemory);
            var s = Fresh(2);
            s.Save.Hearts["baker"] = 0;
            TalkRun run = null;
            for (uint i = 0; run == null || run.ConvId != mem.Id; i++) run = s.BeginTalk("baker", JsRandom.Seeded(i));
            run.Choose(1);
            var value = mem.First.Choices[1].RememberValue;
            Assert.AreEqual(value, s.Save.TalkMemory[mem.First.Choices[1].RememberMemory]);
            // 저장을 거쳐도 남는다
            var s2 = new LifeSession(SaveData.FromJson(s.Save.ToJson()), data, new Random(3));
            s2.Save.Hearts["baker"] = Array.FindIndex(data.ResidentById("baker").Conversations, t => t.Contains(recall)) switch { 0 => 0, 1 => 4, 2 => 7, _ => 10 };
            for (uint i = 0; i < 60; i++)
            {
                var r = s2.BeginTalk("baker", JsRandom.Seeded(i));
                if (r.ConvId != recall.Id) continue;
                Assert.AreEqual(recall.RecallLines[value], r.NpcLine);
                return;
            }
            Assert.Fail("기억을 꺼내는 대화가 나오지 않음");
        }

        [Test] public void 시기에_맞는_대답_글을_쓴다()
        {
            var c = data.ResidentById("baker").Conversations[0][0].First.Choices[0];
            Assert.AreEqual(c.TextByStage["kinder"], c.TextFor("kinder"));
            Assert.AreEqual(c.Text, c.TextFor("high"));
        }

        [Test] public void 대화_책_기록이_저장되고_예전_저장도_열린다()
        {
            var s = Fresh(4);
            var run = s.BeginTalk("baker", JsRandom.Seeded(8));
            while (!run.Done) run.Choose(0);
            s.Save.LastBook = "umbrella-shelf";
            s.Talk("stage");
            var back = SaveData.FromJson(s.Save.ToJson());
            CollectionAssert.AreEquivalent(s.Save.TalkAnswers, back.TalkAnswers);
            CollectionAssert.AreEquivalent(s.Save.TalkMemory, back.TalkMemory);
            CollectionAssert.AreEquivalent(s.Save.LastTalk, back.LastTalk);
            CollectionAssert.AreEquivalent(s.Save.LastLine, back.LastLine);
            Assert.AreEqual("umbrella-shelf", back.LastBook);
            Assert.AreEqual(SaveData.CurrentVersion, back.Version);

            // 예전(v2, 새 칸 없음) 저장과 웹판(v1) 저장도 그대로 열린다
            var old = MiniJson.Parse(s.Save.ToJson()) as Dictionary<string, object>;
            foreach (var k in new[] { "talkAnswers", "talkMemory", "lastTalk", "lastLine", "lastBook" }) old.Remove(k);
            var o = SaveData.FromJson(MiniJson.Serialize(old));
            Assert.AreEqual(s.Save.Coins, o.Coins);
            Assert.AreEqual(s.Hearts("baker"), o.Hearts["baker"]);
            Assert.IsEmpty(o.TalkMemory);
            Assert.IsNull(o.LastBook);
            var web = SaveData.FromJson("{\"character\":{\"name\":\"하늘\",\"xp\":30,\"stats\":{\"intel\":3}},\"coins\":12,\"hearts\":{\"baker\":2}}");
            Assert.AreEqual(12, web.Coins);
            Assert.IsEmpty(web.LastTalk);
            var ws = new LifeSession(web, data, new Random(1));
            ws.NewDaySetup(false);
            Assert.IsNotEmpty(ws.BeginTalk("baker").NpcLine);
        }

        [Test] public void 방금_읽은_책은_다시_켜도_연달아_안_나온다()
        {
            var s = Fresh(6);
            var book = BookGame.Pick(data.Books, StageKey.Elementary, null, JsRandom.Seeded(1));
            s.Save.LastBook = book.Id;
            var re = new LifeSession(SaveData.FromJson(s.Save.ToJson()), data, new Random(2));
            Assert.AreEqual(book.Id, re.LastBook);
            for (uint i = 0; i < 20; i++) Assert.AreNotEqual(book.Id, BookGame.Pick(data.Books, StageKey.Elementary, re.LastBook, JsRandom.Seeded(i)).Id);
        }

        [Test] public void 말투로_반응이_정해진다()
        {
            Assert.AreEqual("laugh", TalkRun.Reaction("장난스럽게"));
            Assert.AreEqual("gesture", TalkRun.Reaction("궁금하게"));
            Assert.AreEqual("nod", TalkRun.Reaction("다정하게"));
        }
    }
}
