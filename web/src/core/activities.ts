// 행동마다 "진짜 그 행동"을 하는 미니게임: 책을 읽고, 공을 던지고, 블록을 쌓는다.
// 규칙은 core/minigames.ts, 3D 장면은 world/activity.ts, 화면 안내는 ui/minigame-view.ts.
import type { ActionKey, StageKey } from "./rules";
import {
  AwakeGame, CollectGame, MashGame, MemoryGame, OrderGame, PowerGame, QuizGame, ReactGame, RhythmGame, SPELLING,
  StackGame, TalkGame, TimingGame, TOY_MENU, mathQuestion, shuffle, type Minigame, type Rng,
} from "./minigames";

/** 3D 장면 종류 (world/activity.ts 가 이 이름으로 무대를 꾸민다) */
export type ActivityId =
  | "read" | "drink" | "sing" | "peekaboo"
  | "stack" | "run" | "draw" | "house"
  | "dictation" | "taekwondo" | "piano" | "party"
  | "study" | "soccer" | "drums" | "council"
  | "night_study" | "basketball" | "dance" | "volunteer"
  | "memory" | "cafe" | "sleep";

export interface Activity {
  id: ActivityId;
  game: Minigame | null; // 휴식은 게임이 없다
  help: string;
}

const TABLE: Record<Exclude<StageKey, "university">, Record<"intel" | "strength" | "sense" | "social", ActivityId>> = {
  baby: { intel: "read", strength: "drink", sense: "sing", social: "peekaboo" },
  kinder: { intel: "stack", strength: "run", sense: "draw", social: "house" },
  elementary: { intel: "dictation", strength: "taekwondo", sense: "piano", social: "party" },
  middle: { intel: "study", strength: "soccer", sense: "drums", social: "council" },
  high: { intel: "night_study", strength: "basketball", sense: "dance", social: "volunteer" },
};

const HELP: Record<ActivityId, string> = {
  read: "줄을 따라 읽다가 한 줄이 끝나는 초록 칸에서 Space로 책장을 넘겨요",
  drink: "Space를 빠르게 연타해서 우유를 꿀꺽꿀꺽!",
  sing: "음표가 가운데 원에 닿을 때 Space로 옹알옹알 노래해요",
  peekaboo: "엄마가 손을 내리고 ‘까꿍!’ 하는 순간 Space로 까르르 웃어요",
  stack: "움직이는 블록이 탑 위에 딱 맞을 때 Space로 내려놓아요",
  run: "← → 를 번갈아 빠르게 눌러 깃발까지 달려요",
  draw: "크레파스가 동그라미 위에 올 때 Space로 색칠해요",
  house: "친구가 먹고 싶은 걸 기억했다가 1~4로 같은 순서대로 차려 줘요",
  dictation: "뜻을 보고 바르게 쓴 말을 1 · 2 · 3 으로 골라 공책에 적어요",
  taekwondo: "Space를 꾹 눌러 힘을 모으고 초록 칸에서 떼면 발차기로 송판 격파!",
  piano: "음표가 건반에 닿을 때 ← ↓ → (1 2 3)로 건반을 눌러요",
  party: "1 · 2 · 3 으로 친구에게 할 말을 골라요",
  study: "문제를 보고 1 · 2 · 3 으로 정답을 골라 풀어요. 빨리 풀면 PERFECT",
  soccer: "Space를 꾹 눌러 힘을 모으고 초록 칸에서 떼면 슛!",
  drums: "음표가 북에 닿을 때 ← → (1 2)로 드럼을 쳐요",
  council: "1 · 2 · 3 으로 회의에서 할 말을 골라요",
  night_study: "졸음 게이지가 빨간 칸에 오면 Space로 정신 차리고 계속 공부해요",
  basketball: "Space를 꾹 눌러 힘을 모으고 초록 칸에서 떼면 슛! 골대에 넣어요",
  dance: "화살표가 판정선에 닿을 때 ← ↓ → 로 춤 동작을 맞춰요",
  volunteer: "방향키(WASD)로 공원을 돌아다니며 쓰레기를 모두 주워요",
  memory: "1~8 (또는 클릭)으로 카드를 뒤집어 같은 그림 짝을 찾아요",
  cafe: "손님 주문을 기억했다가 1~4로 같은 순서대로 쟁반에 담아요",
  sleep: "푹 자는 중… 피로가 풀려요",
};

function game(id: ActivityId, rng: Rng): Minigame | null {
  switch (id) {
    case "read":
    case "draw":
      return new TimingGame(rng);
    case "drink":
      return new MashGame(true);
    case "run":
      return new MashGame();
    case "sing":
      return new RhythmGame(rng, 1);
    case "drums":
      return new RhythmGame(rng, 2);
    case "piano":
    case "dance":
      return new RhythmGame(rng, 3);
    case "peekaboo":
      return new ReactGame(rng);
    case "stack":
      return new StackGame();
    case "house":
      return new OrderGame(rng, TOY_MENU);
    case "cafe":
      return new OrderGame(rng);
    case "dictation":
      return new QuizGame(shuffle(SPELLING, rng).slice(0, 3));
    case "study":
      return new QuizGame([0, 1, 2].map(() => mathQuestion(rng)));
    case "taekwondo":
      return new PowerGame(rng, 3, 0.2);
    case "soccer":
      return new PowerGame(rng, 3, 0.18);
    case "basketball":
      return new PowerGame(rng, 4, 0.16);
    case "party":
    case "council":
      return new TalkGame(rng);
    case "night_study":
      return new AwakeGame(rng);
    case "volunteer":
      return new CollectGame(rng);
    case "memory":
      return new MemoryGame(rng);
    case "sleep":
      return null;
  }
}

export function activityId(stage: StageKey, key: ActionKey, variant?: "memory"): ActivityId {
  if (key === "job") return "cafe";
  if (key === "rest") return "sleep";
  if (variant === "memory") return "memory";
  const row = TABLE[stage === "university" ? "high" : stage];
  return row[key];
}

export function makeActivity(stage: StageKey, key: ActionKey, variant?: "memory", rng: Rng = Math.random): Activity {
  const id = activityId(stage, key, variant);
  return { id, game: game(id, rng), help: HELP[id] };
}
