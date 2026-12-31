// 본편 NPC 와 고르는 대화 한 번 (LifeSession.BeginTalk 가 만든다).
// 흐름: NPC 말(NpcLine) → 대답 2~3개(Choices) 중 하나 → 주인공 말 · NPC 반응 → (Next 가 있으면) 이어지는 NPC 말 → 대답 → 반응 → 끝.
// 하트 · 보상은 대화를 시작할 때 예전과 똑같이 하루 한 번 +1 만 준다. 무엇을 고르든 하트는 그대로다 (tone 은 성격 차이일 뿐).
// 고른 대답(TalkAnswers)과 기억해 둔 값(TalkMemory)은 저장에 남고, 기억한 값은 더 친해졌을 때 첫마디(recall)로 다시 나온다.
// 시간 제한은 없고, 화면 쪽에서 언제든 그만둘 수 있다 (그만둬도 이미 고른 것만 남는다).
using System;
using System.Collections.Generic;

namespace LifeRpg.Core
{
    /// <summary>고르고 난 뒤 화면에 띄울 것: 주인공 말, NPC 반응, (이어지면) NPC 의 다음 말</summary>
    public sealed class TalkTurn
    {
        public string Hero, Reply, Tone;
        /// <summary>이어지는 NPC 말 (없으면 null, 대화 끝)</summary>
        public string Next;
    }

    public sealed class TalkRun
    {
        public const string Daily = "daily";

        public readonly string NpcKey, NpcName, Face, Stage;
        /// <summary>고르는 대화 id, 일상 대사 + 짧은 대답이면 "daily"</summary>
        public readonly string ConvId;
        /// <summary>대화를 시작하며 받은 하트 · 보상 (예전 이야기하기와 같은 규칙)</summary>
        public readonly TalkOutcome Outcome;
        public string NpcLine { get; private set; }
        public IReadOnlyList<ConvChoice> Choices => choices;
        public bool Done { get; private set; }
        /// <summary>0: 첫 질문, 1: 이어지는 질문</summary>
        public int Step { get; private set; }

        readonly SaveData save;
        readonly Conversation conv;
        List<ConvChoice> choices;

        internal TalkRun(SaveData save, LifeSession.NpcInfo info, string stage, TalkOutcome outcome, Conversation conv, string npcLine, List<ConvChoice> choices)
        {
            this.save = save;
            NpcKey = info.Key; NpcName = info.Name; Face = info.Face; Stage = stage;
            Outcome = outcome;
            this.conv = conv;
            ConvId = conv?.Id ?? Daily;
            NpcLine = npcLine;
            this.choices = choices ?? new List<ConvChoice>();
            Done = this.choices.Count == 0;
        }

        /// <summary>지금 시기에 맞춘 대답 글</summary>
        public string ChoiceText(int i) => choices[i].TextFor(Stage);

        public TalkTurn Choose(int i)
        {
            if (Done) throw new InvalidOperationException("대화가 이미 끝났어요.");
            if (i < 0 || i >= choices.Count) throw new ArgumentOutOfRangeException(nameof(i));
            var c = choices[i];
            if (conv != null) save.TalkAnswers[Step == 0 ? conv.Id : conv.Id + "/next"] = i;
            if (!string.IsNullOrEmpty(c.RememberMemory) && c.RememberValue != null) save.TalkMemory[c.RememberMemory] = c.RememberValue;
            var turn = new TalkTurn { Hero = c.TextFor(Stage), Reply = c.Reply, Tone = c.Tone };
            if (Step == 0 && conv?.Next != null && conv.Next.Choices.Count > 0)
            {
                Step = 1;
                NpcLine = conv.Next.Npc;
                choices = conv.Next.Choices;
                turn.Next = NpcLine;
            }
            else
            {
                Done = true;
                choices = new List<ConvChoice>();
            }
            return turn;
        }

        /// <summary>대답의 말투로 NPC 가 어떻게 반응할지: 웃음 · 끄덕임 · 손짓</summary>
        public static string Reaction(string tone) => tone switch
        {
            "장난스럽게" or "씩씩하게" or "웃기" or "손뼉 치기" => "laugh",
            "궁금하게" or "손 뻗기" or "옹알이" => "gesture",
            _ => "nod",
        };

        /// <summary>대화 고르기: 지금 하트 단계의 대화 + (짧은 대답이 있으면) 일상 대사 중에서, 방금 한 대화는 빼고</summary>
        internal static string PickId(IList<Conversation> tier, bool hasDaily, string last, Rng rng)
        {
            var ids = new List<string>();
            foreach (var c in tier) ids.Add(c.Id);
            if (hasDaily || ids.Count == 0) ids.Add(Daily);
            var pool = ids.FindAll(x => x != last);
            if (pool.Count == 0) pool = ids;
            return pool[Math.Min(pool.Count - 1, (int)(rng() * pool.Count))];
        }

        /// <summary>짧은 대답 중 최대 3개 (말투가 겹치지 않게 먼저 고른다)</summary>
        internal static List<ConvChoice> PickQuick(IList<ConvChoice> quick, Rng rng, int count = 3)
        {
            var bag = new List<ConvChoice>(quick);
            for (int i = bag.Count - 1; i > 0; i--) { int j = (int)(rng() * (i + 1)); (bag[i], bag[j]) = (bag[j], bag[i]); }
            var r = new List<ConvChoice>();
            foreach (var c in bag) if (r.Count < count && !r.Exists(x => x.Tone == c.Tone)) r.Add(c);
            foreach (var c in bag) if (r.Count < count && !r.Contains(c)) r.Add(c);
            return r;
        }
    }
}
