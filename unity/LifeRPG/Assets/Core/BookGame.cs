// 도서관 책 읽기 (Unity 본편): 책을 한 장씩 넘겨 읽고, 다 읽으면 질문 2개. 앞 장으로 돌아가 찾아봐도 되고 시간 제한은 없다.
// 2개 다 맞히면 PERFECT, 1개 GOOD, 0개 BAD. (책 넘기는 모양 · 소리는 화면 BookView 가 맡는다)
// 펼친 면(spread) 하나에 두 쪽: [표지(제목 · 한 줄 소개), 1쪽, 2쪽, …, (쪽 수를 맞추는 빈 쪽), 질문 1, 질문 2]
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed class BookGame : Minigame
    {
        public override string Kind => "book";
        public override string Title => "책 읽기";
        public override string Help => "→ 로 책장을 넘기고 ← 로 앞 장에 돌아가요. 다 읽으면 질문 2개!";

        public readonly Book Book;
        /// <summary>지금 펼친 면 (0 = 표지와 1쪽)</summary>
        public int Spread { get; private set; }
        public int SpreadCount { get; }
        /// <summary>마지막 면: 질문 둘</summary>
        public int QuestionSpread => SpreadCount - 1;
        /// <summary>끝까지 읽어서 질문이 나왔는지 (그 뒤로는 앞 장에 갔다 와도 질문이 남아 있다)</summary>
        public bool ReachedEnd { get; private set; }
        /// <summary>질문마다 고른 답 (아직 안 골랐으면 null)</summary>
        public readonly int?[] Answers;
        public int Correct => Answers.Where((a, i) => a == Book.Questions[i].Answer).Count();

        public BookGame(Book book)
        {
            Book = book ?? throw new ArgumentNullException(nameof(book));
            int leaves = 1 + book.Pages.Length;
            if (leaves % 2 == 1) leaves++;
            SpreadCount = leaves / 2 + 1;
            Answers = new int?[book.Questions.Count];
        }

        public enum PageKind { Cover, Text, Blank, Question }

        /// <summary>면 s 의 왼쪽(0) · 오른쪽(1) 쪽이 무엇인지와, 본문 쪽 번호 / 질문 번호</summary>
        public (PageKind kind, int index) PageAt(int spread, int side)
        {
            if (spread >= QuestionSpread) return (PageKind.Question, side);
            int leaf = spread * 2 + side;
            if (leaf == 0) return (PageKind.Cover, 0);
            return leaf - 1 < Book.Pages.Length ? (PageKind.Text, leaf - 1) : (PageKind.Blank, 0);
        }

        public bool CanNext => Spread < SpreadCount - 1 && !Done;
        public bool CanBack => Spread > 0 && !Done;

        /// <summary>다음 면으로 (넘기기가 끝난 순간 부른다)</summary>
        public bool Next()
        {
            if (!CanNext) return false;
            Spread++;
            if (Spread == QuestionSpread) ReachedEnd = true;
            return true;
        }

        public bool Back()
        {
            if (!CanBack) return false;
            Spread--;
            return true;
        }

        /// <summary>지금 답할 질문 (안 고른 것 중 첫째, 없으면 -1)</summary>
        public int ActiveQuestion => Array.FindIndex(Answers, a => a == null);

        /// <summary>질문 q 에 답 고르기. 질문 면에서만, 한 번만. 모두 고르면 끝</summary>
        public bool Answer(int q, int choice)
        {
            if (Done || Spread != QuestionSpread || q < 0 || q >= Answers.Length || Answers[q] != null) return false;
            if (choice < 0 || choice >= Book.Questions[q].Choices.Length) return false;
            Answers[q] = choice;
            if (Answers.All(a => a != null)) Done = true;
            return true;
        }

        public override double Ratio => Answers.Length == 0 ? 1 : (double)Correct / Answers.Length;
        public override Grade Grade => Correct >= 2 ? Grade.Perfect : Correct == 1 ? Grade.Good : Grade.Bad;

        public override void Press(string key)
        {
            switch (key)
            {
                case "right": Next(); break;
                case "left": Back(); break;
                case "1": case "2": case "3": Answer(ActiveQuestion, key[0] - '1'); break;
            }
        }

        /// <summary>
        /// 시기에 맞는 책 고르기: 지금 시기 책 중 방금 읽은 책(last)이 아닌 것. 없으면 한 시기씩 아래로 내려가며 찾고,
        /// 그래도 없으면 방금 읽은 책이라도. 대학생은 university 책.
        /// </summary>
        public static Book Pick(IList<Book> books, StageKey stage, string last, Rng rng)
        {
            if (books == null || books.Count == 0) return null;
            for (int s = (int)stage; s >= 0; s--)
            {
                var pool = books.Where(b => (int)b.Stage == s && b.Id != last).ToList();
                if (pool.Count > 0) return pool[(int)Math.Floor(rng() * pool.Count)];
            }
            return books.FirstOrDefault(b => b.Id == last) ?? books[0];
        }
    }
}
