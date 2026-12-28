// 미니게임 규칙 (화면과 분리). 데스크톱판 minigames.py 와 같은 규칙.
//   game.update(dt) / game.press(key) / game.done / game.grade
// key: 'space' | 'left' | 'right' | '1' | '2' | '3'
import type { Grade, StatKey } from "./rules";

export type Rng = () => number;
export const gradeFromRatio = (r: number): Grade => (r >= 0.95 ? "PERFECT" : r >= 0.7 ? "GREAT" : r >= 0.4 ? "GOOD" : "BAD");

export abstract class Minigame {
  abstract readonly kind: "timing" | "mash" | "rhythm" | "talk" | "memory" | "order";
  abstract readonly title: string;
  abstract readonly help: string;
  done = false;
  time = 0;
  abstract get ratio(): number;
  get grade(): Grade {
    return gradeFromRatio(this.ratio);
  }
  update(dt: number): void {
    this.time += dt;
  }
  abstract press(key: string): void;
}

export type Judge = "PERFECT" | "GOOD" | "MISS";

/** 집중력 게이지 (지능): 왕복하는 바늘을 초록 구간에서 멈춘다. 3번 */
export class TimingGame extends Minigame {
  readonly kind = "timing";
  readonly title = "집중력 게이지";
  readonly help = "바늘이 초록 칸 한가운데 올 때 Space!";
  static ROUNDS = 3;
  static ZONE = 0.18;
  static PAUSE = 0.6;
  round = 0;
  points = 0;
  needle = 0;
  direction = 1;
  speed = 0.9;
  pause = 0;
  target = 0.5;
  last: Judge | null = null;
  constructor(private rng: Rng = Math.random) {
    super();
    this.newTarget();
  }
  private newTarget() {
    this.target = 0.2 + this.rng() * 0.6;
  }
  get ratio() {
    return this.points / (2 * TimingGame.ROUNDS);
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        if (this.round >= TimingGame.ROUNDS) this.done = true;
        else this.newTarget();
      }
      return;
    }
    this.needle += this.direction * this.speed * dt;
    if (this.needle >= 1) [this.needle, this.direction] = [1, -1];
    else if (this.needle <= 0) [this.needle, this.direction] = [0, 1];
  }
  press(key: string) {
    if (key !== "space" || this.done || this.pause > 0) return;
    const d = Math.abs(this.needle - this.target);
    if (d <= TimingGame.ZONE / 4) [this.points, this.last] = [this.points + 2, "PERFECT"];
    else if (d <= TimingGame.ZONE / 2) [this.points, this.last] = [this.points + 1, "GOOD"];
    else this.last = "MISS";
    this.round += 1;
    this.speed += 0.35;
    this.pause = TimingGame.PAUSE;
  }
}

/** 달리기 연타 (체력): 제한 시간 동안 ←→를 번갈아 누른다 */
export class MashGame extends Minigame {
  readonly kind = "mash";
  readonly title = "달리기 연타";
  readonly help = "← → 를 번갈아 빠르게!";
  static DURATION = 4;
  static TARGET = 26;
  count = 0;
  expect: "left" | "right" | null = null;
  get remaining() {
    return Math.max(0, MashGame.DURATION - this.time);
  }
  get ratio() {
    return Math.min(1, this.count / MashGame.TARGET);
  }
  update(dt: number) {
    super.update(dt);
    if (this.time >= MashGame.DURATION) this.done = true;
  }
  press(key: string) {
    if (this.done || (key !== "left" && key !== "right")) return;
    if (this.expect === null || key === this.expect) {
      this.count += 1;
      this.expect = key === "left" ? "right" : "left";
    }
  }
}

/** 리듬 연주 (감성): 다가오는 음표가 판정선에 닿을 때 Space */
export class RhythmGame extends Minigame {
  readonly kind = "rhythm";
  readonly title = "리듬 연주";
  readonly help = "음표가 가운데 원에 닿을 때 Space!";
  static NOTES = 8;
  static LEAD = 1.2;
  static PERFECT = 0.09;
  static GOOD = 0.18;
  notes: number[] = [];
  judged: (Judge | null)[];
  last: Judge | null = null;
  constructor(rng: Rng = Math.random) {
    super();
    let t = RhythmGame.LEAD + 0.3;
    const gaps = [0.45, 0.6, 0.6, 0.9];
    for (let i = 0; i < RhythmGame.NOTES; i++) {
      this.notes.push(t);
      t += gaps[Math.floor(rng() * gaps.length)];
    }
    this.judged = this.notes.map(() => null);
  }
  get points() {
    return this.judged.reduce((s, j) => s + (j === "PERFECT" ? 2 : j === "GOOD" ? 1 : 0), 0);
  }
  get ratio() {
    return this.points / (2 * RhythmGame.NOTES);
  }
  update(dt: number) {
    super.update(dt);
    this.notes.forEach((n, i) => {
      if (this.judged[i] === null && this.time - n > RhythmGame.GOOD) {
        this.judged[i] = "MISS";
        this.last = "MISS";
      }
    });
    if (this.time > this.notes[this.notes.length - 1] + 0.5) this.done = true;
  }
  press(key: string) {
    if (key !== "space" || this.done) return;
    const pending = this.judged.map((j, i) => (j === null ? i : -1)).filter((i) => i >= 0);
    if (!pending.length) return;
    const i = pending.reduce((b, k) => (Math.abs(this.notes[k] - this.time) < Math.abs(this.notes[b] - this.time) ? k : b));
    const off = Math.abs(this.notes[i] - this.time);
    if (off <= RhythmGame.PERFECT) this.judged[i] = "PERFECT";
    else if (off <= RhythmGame.GOOD) this.judged[i] = "GOOD";
    else if (off <= 0.3) this.judged[i] = "MISS";
    else return;
    this.last = this.judged[i];
  }
}

export interface Talk {
  question: string;
  answers: [string, number][];
}
export const TALKS: Talk[] = [
  { question: "친구가 시험을 망쳐서 시무룩해. 뭐라고 할까?", answers: [["다음엔 같이 공부하자! 내가 도와줄게", 2], ["괜찮아, 다들 그래", 1], ["그러게 공부 좀 하지", 0]] },
  { question: "새로 전학 온 친구가 혼자 앉아 있어.", answers: [["같이 놀자고 먼저 말을 건다", 2], ["눈이 마주치면 웃어 준다", 1], ["그냥 지나간다", 0]] },
  { question: "친구가 내 장난감을 망가뜨렸어. 친구가 미안해해.", answers: [["괜찮아! 같이 고쳐 보자", 2], ["다음엔 조심해 줘", 1], ["물어내!", 0]] },
  { question: "모둠 활동에서 의견이 갈렸어.", answers: [["다 같이 장단점을 적어 보자고 한다", 2], ["다수결로 정하자고 한다", 1], ["내 의견대로 밀어붙인다", 0]] },
  { question: "친구 생일인데 깜빡했어!", answers: [["솔직히 사과하고 손편지를 써 준다", 2], ["늦게라도 축하한다고 말한다", 1], ["모른 척한다", 0]] },
  { question: "친구가 고민이 있다며 이야기를 꺼냈어.", answers: [["끝까지 들어 주고 마음을 물어본다", 2], ["해결 방법부터 알려 준다", 1], ["내 얘기로 화제를 돌린다", 0]] },
  { question: "단체 사진을 찍는데 친구가 눈을 감았어.", answers: [["한 장 더 찍자고 한다", 2], ["웃기다며 같이 웃는다", 1], ["그냥 그대로 올린다", 0]] },
  { question: "친구가 새 머리 모양을 보여 줬어.", answers: [["잘 어울린다고 진심으로 칭찬한다", 2], ["오, 바꿨네?", 1], ["전이 더 나았는데", 0]] },
];

export function shuffle<T>(items: T[], rng: Rng): T[] {
  const a = [...items];
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [a[i], a[j]] = [a[j], a[i]];
  }
  return a;
}

/** 대화 (사회성): 1·2·3으로 대답을 고른다 */
export class TalkGame extends Minigame {
  readonly kind = "talk";
  readonly title = "친구와 대화";
  readonly help = "1 · 2 · 3 으로 대답을 고르세요";
  question: string;
  answers: [string, number][];
  chosen: number | null = null;
  constructor(rng: Rng = Math.random) {
    super();
    const talk = TALKS[Math.floor(rng() * TALKS.length)];
    this.question = talk.question;
    this.answers = shuffle(talk.answers, rng);
  }
  get ratio() {
    return this.chosen === null ? 0 : this.answers[this.chosen][1] / 2;
  }
  press(key: string) {
    if (this.done || !["1", "2", "3"].includes(key)) return;
    this.chosen = Number(key) - 1;
    this.done = true;
  }
}

export function makeMinigame(stat: StatKey, rng: Rng = Math.random): Minigame {
  switch (stat) {
    case "intel":
      return new TimingGame(rng);
    case "strength":
      return new MashGame();
    case "sense":
      return new RhythmGame(rng);
    case "social":
      return new TalkGame(rng);
  }
}

/** 시드가 같으면 같은 수열 (mulberry32) */
export function seeded(seed: number): Rng {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
export function hashString(s: string): number {
  let h = 2166136261;
  for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619);
  return h >>> 0;
}

/** 기억력 카드 (도서관, 지능): 8장 중 같은 그림 두 장을 찾는다. 틀릴수록, 시간이 다 되면 점수가 깎인다 */
export class MemoryGame extends Minigame {
  readonly kind = "memory";
  readonly title = "기억력 카드";
  readonly help = "1~8 (또는 클릭)으로 카드를 뒤집어 같은 그림 짝을 찾으세요!";
  static TIME = 25;
  static PEEK = 0.7;
  cards: string[];
  matched: boolean[];
  open: number[] = [];
  mistakes = 0;
  hide = 0; // 틀린 두 장을 보여 주는 남은 시간
  constructor(rng: Rng = Math.random) {
    super();
    const faces = shuffle(["📕", "🔭", "🧪", "🌍", "🎻", "🦉"], rng).slice(0, 4);
    this.cards = shuffle([...faces, ...faces], rng);
    this.matched = this.cards.map(() => false);
  }
  get pairs() {
    return this.matched.filter(Boolean).length / 2;
  }
  get remaining() {
    return Math.max(0, MemoryGame.TIME - this.time);
  }
  get ratio() {
    if (this.pairs < 4) return (this.pairs / 4) * 0.6;
    return Math.max(0.4, 1 - this.mistakes * 0.1);
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.hide > 0) {
      this.hide -= dt;
      if (this.hide <= 0) this.open = [];
    }
    if (this.time >= MemoryGame.TIME) this.done = true;
  }
  isFaceUp(i: number) {
    return this.matched[i] || this.open.includes(i);
  }
  press(key: string) {
    const i = Number(key) - 1;
    if (this.done || !(i >= 0 && i < this.cards.length) || this.hide > 0 || this.isFaceUp(i)) return;
    this.open.push(i);
    if (this.open.length < 2) return;
    const [a, b] = this.open;
    if (this.cards[a] === this.cards[b]) {
      this.matched[a] = this.matched[b] = true;
      this.open = [];
      if (this.pairs === 4) this.done = true;
    } else {
      this.mistakes += 1;
      this.hide = MemoryGame.PEEK;
    }
  }
}

/** 카페 주문 받기 (알바): 손님 주문을 잠깐 보고 기억해서 1~4로 같은 순서대로 담는다. 손님 3명 */
export const MENU = ["☕", "🧋", "🍰", "🥐"];
export class OrderGame extends Minigame {
  readonly kind = "order";
  readonly title = "주문 받기";
  readonly help = "주문을 기억했다가 1~4로 같은 순서대로 담으세요!";
  static CUSTOMERS = 3;
  static SHOW = 2.2;
  orders: number[][];
  customer = 0;
  showing = OrderGame.SHOW;
  input: number[] = [];
  correct = 0;
  results: boolean[] = [];
  pause = 0;
  constructor(rng: Rng = Math.random) {
    super();
    this.orders = Array.from({ length: OrderGame.CUSTOMERS }, (_, c) => Array.from({ length: 2 + c }, () => Math.floor(rng() * MENU.length)));
  }
  get total() {
    return this.orders.reduce((t, o) => t + o.length, 0);
  }
  get ratio() {
    return this.correct / this.total;
  }
  get order() {
    return this.orders[Math.min(this.customer, this.orders.length - 1)];
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        this.customer += 1;
        this.input = [];
        if (this.customer >= this.orders.length) this.done = true;
        else this.showing = OrderGame.SHOW;
      }
      return;
    }
    if (this.showing > 0) this.showing -= dt;
  }
  press(key: string) {
    const item = Number(key) - 1;
    if (this.done || this.showing > 0 || this.pause > 0 || !(item >= 0 && item < MENU.length)) return;
    this.input.push(item);
    const order = this.order;
    if (this.input.length === order.length) {
      const hits = order.filter((x, i) => this.input[i] === x).length;
      this.correct += hits;
      this.results.push(hits === order.length);
      this.pause = 0.9;
    }
  }
}
