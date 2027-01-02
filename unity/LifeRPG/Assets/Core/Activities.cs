// 행동마다 "진짜 그 행동"을 하는 미니게임 표: 단계 × 행동 → 장면 이름과 미니게임. 웹판 activities.ts 와 같다.
// 다른 점: 농구(basketball)는 Unity 본편에서 자유투(FreeThrowGame, Core/FreeThrow.cs), 축구(soccer)는 프리킥(FreeKickGame, Core/FreeKick.cs)으로 바꿨고,
// 도서관에서 기억력 카드(memory) 대신 고를 수 있는 책 읽기(book, Core/BookGame.cs)를 더했다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed class Activity
    {
        /// <summary>장면 이름 (read, drink, …, cafe, sleep)</summary>
        public string Id;
        /// <summary>휴식은 게임이 없다 (null)</summary>
        public Minigame Game;
        public string Help;
    }

    /// <summary>행동이 펼쳐지는 장면. 게임의 모양(줄 수 등)이 아니라 행동 종류(Id)로 정한다: 피아노와 댄스는 둘 다 3줄 리듬이다</summary>
    public enum ActScene
    {
        /// <summary>휴식: 게임이 없다</summary>
        None,
        /// <summary>2D 판 (MinigameView)</summary>
        Board,
        Book, FreeThrow, FreeKick, Batting, Rally, Study, Dance, Piano, Clean,
    }

    public static class Activities
    {
        public static ActScene SceneOf(string id) => id switch
        {
            "sleep" => ActScene.None,
            "book" => ActScene.Book,
            "basketball" => ActScene.FreeThrow,
            "soccer" => ActScene.FreeKick,
            "baseball" => ActScene.Batting,
            "tennis" => ActScene.Rally,
            "night_study" => ActScene.Study,
            "dance" => ActScene.Dance,
            "piano" => ActScene.Piano,
            "volunteer" => ActScene.Clean,
            "read" or "drink" or "sing" or "peekaboo" or "stack" or "run" or "draw" or "house" or "dictation" or "taekwondo" or "party"
                or "study" or "drums" or "council" or "memory" or "cafe" => ActScene.Board,
            _ => throw new ArgumentException($"알 수 없는 장면입니다: {id}"),
        };

        static readonly Dictionary<StageKey, string[]> Table = new()
        {
            // 지능, 체력, 감성, 사회성
            { StageKey.Baby, new[] { "read", "drink", "sing", "peekaboo" } },
            { StageKey.Kinder, new[] { "stack", "run", "draw", "house" } },
            { StageKey.Elementary, new[] { "dictation", "taekwondo", "piano", "party" } },
            { StageKey.Middle, new[] { "study", "soccer", "drums", "council" } },
            { StageKey.High, new[] { "night_study", "basketball", "dance", "volunteer" } },
        };

        public static readonly Dictionary<string, string> HelpText = new()
        {
            { "read", "줄을 따라 읽다가 한 줄이 끝나는 초록 칸에서 Space로 책장을 넘겨요" },
            { "drink", "Space를 빠르게 연타해서 우유를 꿀꺽꿀꺽!" },
            { "sing", "음표가 가운데 원에 닿을 때 Space로 옹알옹알 노래해요" },
            { "peekaboo", "엄마가 손을 내리고 ‘까꿍!’ 하는 순간 Space로 까르르 웃어요" },
            { "stack", "움직이는 블록이 탑 위에 딱 맞을 때 Space로 내려놓아요" },
            { "run", "← → 를 번갈아 빠르게 눌러 깃발까지 달려요" },
            { "draw", "크레파스가 동그라미 위에 올 때 Space로 색칠해요" },
            { "house", "친구가 먹고 싶은 걸 기억했다가 1~4로 같은 순서대로 차려 줘요" },
            { "dictation", "뜻을 보고 바르게 쓴 말을 1 · 2 · 3 으로 골라 공책에 적어요" },
            { "taekwondo", "Space를 꾹 눌러 힘을 모으고 초록 칸에서 떼면 발차기로 송판 격파!" },
            { "piano", "음표가 건반에 닿을 때 ← ↓ → (1 2 3)로 건반을 눌러요" },
            { "party", "1 · 2 · 3 으로 친구에게 할 말을 골라요" },
            { "study", "문제를 보고 1 · 2 · 3 으로 정답을 골라 풀어요. 빨리 풀면 PERFECT" },
            { "soccer", "← → 로 방향, Space를 꾹 눌렀다 떼면 슛! 힘을 모으며 ← → 를 누르면 공이 휘어요" },
            { "baseball", "공이 몸 앞에 올 때 Space로 휘둘러요. 공의 빠르기가 조금씩 달라요!" },
            { "tennis", "← → 로 공을 따라가 동그라미에서 Space로 받아쳐요. 이어질수록 점수가 커져요!" },
            { "drums", "음표가 북에 닿을 때 ← → (1 2)로 드럼을 쳐요" },
            { "council", "1 · 2 · 3 으로 회의에서 할 말을 골라요" },
            { "night_study", "졸음 게이지가 빨간 칸에 오면 Space로 정신 차리고 계속 공부해요" },
            { "basketball", "Space를 누르면 무릎을 굽히며 힘을 모으고, 떼면 던져요. 연습 공 1개 뒤에 5개!" },
            { "dance", "화살표가 판정선에 닿을 때 ← ↓ → 로 춤 동작을 맞춰요" },
            { "volunteer", "방향키(WASD)로 공원을 돌아다니며 쓰레기를 모두 주워요" },
            { "memory", "1~8 (또는 클릭)으로 카드를 뒤집어 같은 그림 짝을 찾아요" },
            { "book", "→ 를 누르는 만큼 책장이 넘어가고 ← 로 앞 장에 돌아가요. 마우스로 책장을 끌어도 돼요. 다 읽으면 질문 2개!" },
            { "cafe", "손님 주문을 기억했다가 1~4로 같은 순서대로 쟁반에 담아요" },
            { "sleep", "푹 자는 중… 피로가 풀려요" },
        };

        public static Minigame GameFor(string id, Rng rng, GameData data = null)
        {
            switch (id)
            {
                case "read":
                case "draw": return new TimingGame(rng);
                case "drink": return new MashGame(true);
                case "run": return new MashGame();
                case "sing": return new RhythmGame(rng, 1);
                case "drums": return new RhythmGame(rng, 2);
                case "piano":
                case "dance": return new RhythmGame(rng, 3);
                case "peekaboo": return new ReactGame(rng);
                case "stack": return new StackGame();
                case "house": return new OrderGame(rng, Minigames.ToyMenu);
                case "cafe": return new OrderGame(rng);
                case "dictation": return new QuizGame(Minigames.Shuffle((data ?? GameData.Require()).Spelling, rng).Take(3));
                case "study": return new QuizGame(new[] { 0, 1, 2 }.Select(_ => Minigames.MathQuestion(rng)).ToList());
                case "taekwondo": return new PowerGame(rng, 3, 0.2);
                case "soccer": return new FreeKickGame(rng); // Unity 본편: 프리킥 (웹판은 PowerGame)
                case "baseball": return new BattingGame(rng);
                case "tennis": return new RallyGame(rng);
                case "basketball": return new FreeThrowGame(rng); // Unity 본편: 자유투 (웹판은 PowerGame)
                case "party":
                case "council": return new TalkGame(rng, data);
                case "night_study": return new AwakeGame(rng);
                case "volunteer": return new CollectGame(rng);
                case "memory": return new MemoryGame(rng);
                case "sleep": return null;
                default: throw new ArgumentException($"알 수 없는 장면입니다: {id}");
            }
        }

        /// <summary>체력 행동에서 고를 수 있는 운동 (첫 번째가 그 시기의 원래 행동). 고르지 않는 시기는 비어 있다</summary>
        public static IReadOnlyList<string> SportsFor(StageKey stage) => stage switch
        {
            StageKey.Middle => MiddleSports,
            StageKey.High => HighSports,
            _ => Array.Empty<string>(),
        };
        static readonly string[] MiddleSports = { "soccer", "baseball", "tennis" }, HighSports = { "basketball", "baseball", "tennis" };

        /// <summary>운동 이름 (제목 · 알림 · 일기에 쓴다)</summary>
        public static string SportName(string id) => id switch { "soccer" => "축구 하기", "basketball" => "농구 하기", "baseball" => "야구 하기", "tennis" => "테니스 치기", _ => null };

        /// <summary>이 시기에 고른 운동이면 그 이름, 아니면 null (원래 행동으로 한다)</summary>
        public static string ChosenSport(StageKey stage, ActionKey key, string variant) =>
            key == ActionKey.Strength && variant != null && SportsFor(stage).Contains(variant) ? variant : null;

        /// <summary>variant "memory": 도서관 기억력 카드, "book": 도서관 책 읽기, 운동 이름: 체력 행동에서 고른 운동</summary>
        public static string ActivityId(StageKey stage, ActionKey key, string variant = null)
        {
            if (key == ActionKey.Job) return "cafe";
            if (key == ActionKey.Rest) return "sleep";
            if (variant == "memory") return "memory";
            if (variant == "book") return "book";
            if (ChosenSport(stage, key, variant) is { } sport) return sport;
            var row = Table[stage == StageKey.University ? StageKey.High : stage];
            return row[(int)key];
        }

        /// <summary>lastBook: 책 읽기에서 방금 읽은 책 (같은 책이 연달아 나오지 않게)</summary>
        public static Activity Make(StageKey stage, ActionKey key, string variant = null, Rng rng = null, GameData data = null, string lastBook = null)
        {
            rng ??= JsRandom.FromSystem();
            string id = ActivityId(stage, key, variant);
            var game = id == "book" ? new BookGame(BookGame.Pick((data ?? GameData.Require()).Books, stage, lastBook, rng)) : GameFor(id, rng, data);
            return new Activity { Id = id, Game = game, Help = HelpText[id] };
        }
    }
}
