using System;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>도서관 책 읽기 (books.json + books_more.json · BookGame)</summary>
    public class BookGameTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        [Test] public void 책_25권을_읽는다()
        {
            Assert.AreEqual(25, data.Books.Count, "books.json 10권 + books_more.json 15권");
            Assert.AreEqual(25, data.Books.Select(b => b.Id).Distinct().Count());
            foreach (var b in data.Books)
            {
                Assert.IsNotEmpty(b.Title, b.Id);
                Assert.GreaterOrEqual(b.Pages.Length, 4, b.Id);
                Assert.AreEqual(2, b.Questions.Count, b.Id);
                foreach (var q in b.Questions)
                {
                    Assert.AreEqual(3, q.Choices.Length, b.Id);
                    Assert.That(q.Answer, Is.InRange(0, 2), b.Id);
                    Assert.IsNotEmpty(q.Why, b.Id);
                }
            }
            foreach (StageKey s in Enum.GetValues(typeof(StageKey))) Assert.IsTrue(data.Books.Any(b => b.Stage == s), s.ToString());
        }

        [Test] public void 시기에_맞는_책이_나오고_같은_책이_연달아_안_나온다()
        {
            var rng = JsRandom.Seeded(4);
            foreach (StageKey s in Enum.GetValues(typeof(StageKey)))
            {
                string last = null;
                for (int i = 0; i < 40; i++)
                {
                    var b = BookGame.Pick(data.Books, s, last, rng);
                    Assert.AreNotEqual(last, b.Id, $"{s} {i}");
                    Assert.LessOrEqual((int)b.Stage, (int)s, "더 높은 시기 책은 안 나온다");
                    if (data.Books.Count(x => x.Stage == s) >= 2) Assert.AreEqual(s, b.Stage, "그 시기 책이 둘 이상이면 그 시기 책만");
                    last = b.Id;
                }
            }
            // 그 시기 책이 한 권뿐이면 번갈아 아래 시기 책 (책이 늘어 지금은 그런 시기가 없어, 작은 목록으로 규칙만 확인)
            var few = new[]
            {
                new Book { Id = "m1", Stage = StageKey.Middle }, new Book { Id = "h1", Stage = StageKey.High },
            };
            Assert.AreEqual("h1", BookGame.Pick(few, StageKey.High, null, rng).Id);
            Assert.AreEqual("m1", BookGame.Pick(few, StageKey.High, "h1", rng).Id);
        }

        [Test] public void 새_책_15권도_자기_시기에만_나온다()
        {
            var expected = new System.Collections.Generic.Dictionary<StageKey, int>
            {
                [StageKey.Baby] = 2, [StageKey.Kinder] = 4, [StageKey.Elementary] = 5,
                [StageKey.Middle] = 5, [StageKey.High] = 5, [StageKey.University] = 4,
            };
            var more = new[] { "sock-to-moon", "carrot-detective", "ice-guard", "letter-to-robot", "attic-voyage", "clock-at-315", "postcards-from-deep", "chatty-vending", "last-boat", "third-footprint", "mold-summer", "reply-unsent", "age-of-starlight", "missing-slide", "unmapped-stop" };
            foreach (var id in more) Assert.IsTrue(data.Books.Any(b => b.Id == id), id);
            var rng = JsRandom.Seeded(12);
            foreach (var kv in expected)
            {
                Assert.AreEqual(kv.Value, data.Books.Count(b => b.Stage == kv.Key), kv.Key.ToString());
                var seen = new System.Collections.Generic.HashSet<string>();
                string last = null;
                for (int i = 0; i < 300; i++)
                {
                    var b = BookGame.Pick(data.Books, kv.Key, last, rng);
                    Assert.AreEqual(kv.Key, b.Stage, $"{kv.Key}: 「{b.Title}」");
                    Assert.AreNotEqual(last, b.Id);
                    seen.Add(b.Id);
                    last = b.Id;
                }
                Assert.AreEqual(kv.Value, seen.Count, $"{kv.Key}: 그 시기 책이 모두 나온다");
            }
        }

        [Test] public void 세션에서_책_읽기를_고르면_같은_책이_연달아_안_나온다()
        {
            var s = LifeSession.NewGame("하늘", "male-a", null, null, new Random(5));
            s.NewDaySetup(false);
            string prev = null;
            for (int i = 0; i < 12; i++)
            {
                var act = s.StartAction(ActionKey.Intel, "book");
                Assert.AreEqual("book", act.Id);
                var g = (BookGame)act.Game;
                Assert.AreNotEqual(prev, g.Book.Id);
                prev = g.Book.Id;
            }
            Assert.AreEqual("도서관 책 읽기", s.ActionTitle(ActionKey.Intel, "book"));
            Assert.AreEqual("memory", s.StartAction(ActionKey.Intel, "memory").Id, "기억력 카드도 그대로");
        }

        static BookGame ReadToEnd(Book b)
        {
            var g = new BookGame(b);
            while (g.CanNext) g.Press("right");
            return g;
        }

        [Test] public void 끝까지_넘겨야_질문이_나오고_앞_장에_갔다_와도_된다()
        {
            var b = data.Books.First(x => x.Pages.Length == 6);
            var g = new BookGame(b);
            Assert.AreEqual((BookGame.PageKind.Cover, 0), g.PageAt(0, 0));
            Assert.AreEqual((BookGame.PageKind.Text, 0), g.PageAt(0, 1));
            Assert.AreEqual((BookGame.PageKind.Text, 5), g.PageAt(3, 0));
            Assert.AreEqual(BookGame.PageKind.Blank, g.PageAt(3, 1).kind);
            Assert.AreEqual(5, g.SpreadCount);
            Assert.IsFalse(g.Answer(0, b.Questions[0].Answer), "읽기 전엔 답할 수 없다");
            Assert.IsFalse(g.CanBack);
            g.Press("right"); g.Press("right"); g.Press("left");
            Assert.AreEqual(1, g.Spread);
            while (g.CanNext) g.Press("right");
            Assert.IsTrue(g.ReachedEnd);
            Assert.IsTrue(g.Answer(0, b.Questions[0].Answer));
            Assert.IsFalse(g.Answer(0, 0), "한 번만");
            g.Press("left"); g.Press("left");                      // 앞 장에서 찾아보기
            Assert.IsFalse(g.Answer(1, 0), "질문 면에서만 답한다");
            Assert.IsTrue(g.ReachedEnd);
            while (g.CanNext) g.Press("right");
            Assert.IsFalse(g.Done);
            g.Press((b.Questions[1].Answer + 1).ToString());       // 키 1~3: 지금 질문
            Assert.IsTrue(g.Done);
            Assert.IsFalse(g.CanBack, "다 답하면 끝");
            var b5 = data.Books.First(x => x.Pages.Length == 5);
            var g5 = new BookGame(b5);
            Assert.AreEqual(4, g5.SpreadCount, "표지 + 5쪽 = 6쪽 = 3면, 질문 1면");
        }

        [Test] public void 둘_다_맞히면_PERFECT_하나면_GOOD_없으면_BAD()
        {
            var b = data.Books[0];
            Grade Play(bool first, bool second)
            {
                var g = ReadToEnd(b);
                g.Answer(0, first ? b.Questions[0].Answer : (b.Questions[0].Answer + 1) % 3);
                g.Answer(1, second ? b.Questions[1].Answer : (b.Questions[1].Answer + 1) % 3);
                Assert.IsTrue(g.Done);
                return g.Grade;
            }
            Assert.AreEqual(Grade.Perfect, Play(true, true));
            Assert.AreEqual(Grade.Good, Play(true, false));
            Assert.AreEqual(Grade.Good, Play(false, true));
            Assert.AreEqual(Grade.Bad, Play(false, false));
        }

        [Test] public void 책_읽기도_지능_행동_보상은_그대로()
        {
            LifeSession Fresh() { var s = LifeSession.NewGame("하늘", "male-a", null, null, new Random(9)); s.NewDaySetup(false); return s; }
            var a = Fresh(); var b = Fresh();
            var oa = a.FinishAction(ActionKey.Intel, Grade.Perfect, "book");
            var ob = b.FinishAction(ActionKey.Intel, Grade.Perfect, "memory");
            Assert.AreEqual(b.C.Stats, a.C.Stats);
            Assert.AreEqual(b.C.Xp, a.C.Xp);
            Assert.AreEqual(b.C.Fatigue, a.C.Fatigue);
            Assert.AreEqual(ob.Coins, oa.Coins);
        }
    }
}
