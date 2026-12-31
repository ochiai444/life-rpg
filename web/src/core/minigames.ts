// 미니게임 규칙 (화면과 분리). 데스크톱판 minigames.py 와 같은 규칙.
//   game.update(dt) / game.press(key) / game.done / game.grade
// key: 'space' | 'left' | 'right' | '1' | '2' | '3'
import type { Grade, StatKey } from "./rules";

export type Rng = () => number;
export const gradeFromRatio = (r: number): Grade => (r >= 0.95 ? "PERFECT" : r >= 0.7 ? "GREAT" : r >= 0.4 ? "GOOD" : "BAD");

export abstract class Minigame {
  abstract readonly kind: "timing" | "mash" | "rhythm" | "talk" | "memory" | "order" | "power" | "stack" | "quiz" | "react" | "awake" | "collect";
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
  /** 키를 뗄 때 (힘 모으기·이동처럼 누르고 있는 게임만 쓴다) */
  release(_key: string): void {}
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
  /** tap: Space만 빠르게 연타 (우유 마시기) */
  constructor(public tap = false) {
    super();
  }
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
    if (this.tap) {
      if (!this.done && key === "space") this.count += 1;
      return;
    }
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
  /** 음표마다 줄 번호 (줄이 하나면 모두 0) */
  lanes: number[] = [];
  judged: (Judge | null)[];
  last: Judge | null = null;
  lastLane = 0;
  /** 줄마다 누르는 키 */
  static LANE_KEYS: Record<number, string[][]> = {
    1: [["space"]],
    2: [["left", "1"], ["right", "2"]],
    3: [["left", "1"], ["down", "2"], ["right", "3"]],
  };
  constructor(rng: Rng = Math.random, public laneCount = 1) {
    super();
    let t = RhythmGame.LEAD + 0.3;
    const gaps = laneCount > 1 ? [0.6, 0.6, 0.75, 0.9] : [0.45, 0.6, 0.6, 0.9];
    for (let i = 0; i < RhythmGame.NOTES; i++) {
      this.notes.push(t);
      this.lanes.push(Math.floor(rng() * laneCount));
      t += gaps[Math.floor(rng() * gaps.length)];
    }
    this.judged = this.notes.map(() => null);
  }
  laneOf(key: string): number {
    return RhythmGame.LANE_KEYS[this.laneCount].findIndex((ks) => ks.includes(key) || (this.laneCount === 1 && key === "space"));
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
    const lane = this.laneOf(key);
    if (lane < 0 || this.done) return;
    const pending = this.judged.map((j, i) => (j === null && this.lanes[i] === lane ? i : -1)).filter((i) => i >= 0);
    if (!pending.length) return;
    const i = pending.reduce((b, k) => (Math.abs(this.notes[k] - this.time) < Math.abs(this.notes[b] - this.time) ? k : b));
    const off = Math.abs(this.notes[i] - this.time);
    if (off <= RhythmGame.PERFECT) this.judged[i] = "PERFECT";
    else if (off <= RhythmGame.GOOD) this.judged[i] = "GOOD";
    else if (off <= 0.3) this.judged[i] = "MISS";
    else return;
    this.last = this.judged[i];
    this.lastLane = lane; // 판정이 난 줄만 (빈 줄을 눌러도 동작이 바뀌지 않게)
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
/** 소꿉놀이 장난감 음식 */
export const TOY_MENU = ["🍙", "🍳", "🍓", "🧃"];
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
  constructor(rng: Rng = Math.random, public menu: string[] = MENU) {
    super();
    this.orders = Array.from({ length: OrderGame.CUSTOMERS }, (_, c) => Array.from({ length: 2 + c }, () => Math.floor(rng() * menu.length)));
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
    if (this.done || this.showing > 0 || this.pause > 0 || !(item >= 0 && item < this.menu.length)) return;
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

/**
 * 힘 조절 (농구 슛 · 축구 · 태권도 격파): Space를 누르고 있으면 힘이 0→1→0 으로 오르내리고,
 * 떼는 순간의 힘이 초록 칸에 들어가면 성공. 한가운데면 PERFECT. 라운드마다 칸 위치가 바뀐다
 */
export class PowerGame extends Minigame {
  readonly kind = "power";
  readonly title = "힘 조절";
  readonly help = "Space를 꾹 눌러 힘을 모으고, 초록 칸에서 떼세요!";
  static PAUSE = 1.5; // 공이 날아가는 시간
  round = 0;
  points = 0;
  power = 0;
  dir = 1;
  holding = false;
  speed = 0.9;
  pause = 0;
  center = 0.6;
  last: Judge | null = null;
  /** 마지막 슛: 힘과 결과 (화면에서 공 궤적에 쓴다) */
  shot: { power: number; judge: Judge; short: boolean } | null = null;
  constructor(private rng: Rng = Math.random, public rounds = 3, public width = 0.18) {
    super();
    this.newZone();
  }
  private newZone() {
    this.center = 0.4 + this.rng() * 0.45;
  }
  get zone(): [number, number] {
    return [this.center - this.width / 2, this.center + this.width / 2];
  }
  get ratio() {
    return this.points / (2 * this.rounds);
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        this.shot = null;
        if (this.round >= this.rounds) this.done = true;
        else this.newZone();
      }
      return;
    }
    if (!this.holding) return;
    this.power += this.dir * this.speed * dt;
    if (this.power >= 1) [this.power, this.dir] = [1, -1];
    else if (this.power <= 0) [this.power, this.dir] = [0, 1];
  }
  press(key: string) {
    if (key !== "space" || this.done || this.pause > 0 || this.holding) return;
    this.holding = true;
    this.power = 0;
    this.dir = 1;
  }
  release(key: string) {
    if (key !== "space" || !this.holding) return;
    this.holding = false;
    const d = Math.abs(this.power - this.center);
    if (d <= this.width / 4) [this.points, this.last] = [this.points + 2, "PERFECT"];
    else if (d <= this.width / 2) [this.points, this.last] = [this.points + 1, "GOOD"];
    else this.last = "MISS";
    this.shot = { power: this.power, judge: this.last, short: this.power < this.center };
    this.round += 1;
    this.speed += 0.25;
    this.pause = PowerGame.PAUSE;
  }
}

/** 블록 쌓기: 좌우로 움직이는 블록을 Space로 떨어뜨려 탑에 맞춰 쌓는다. 어긋난 만큼 블록이 작아진다 */
export class StackGame extends Minigame {
  readonly kind = "stack";
  readonly title = "블록 쌓기";
  readonly help = "움직이는 블록이 탑 위에 딱 맞을 때 Space!";
  static DROPS = 6;
  static PAUSE = 0.55;
  /** 쌓인 블록: 가운데 x와 너비 (1이 처음 너비) */
  tower: { x: number; w: number }[] = [{ x: 0, w: 1 }];
  x = -1.2;
  dir = 1;
  speed = 1.4;
  drops = 0;
  points = 0;
  pause = 0;
  last: Judge | null = null;
  /** 마지막에 떨어진 조각 (화면에서 떨어지는 연출) */
  fell: { x: number; w: number } | null = null;
  get top() {
    return this.tower[this.tower.length - 1];
  }
  get ratio() {
    return this.points / (2 * StackGame.DROPS);
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        if (this.drops >= StackGame.DROPS) this.done = true;
        else [this.x, this.dir] = [this.drops % 2 ? 1.2 : -1.2, this.drops % 2 ? -1 : 1];
      }
      return;
    }
    this.x += this.dir * this.speed * dt;
    if (this.x > 1.2) [this.x, this.dir] = [1.2, -1];
    else if (this.x < -1.2) [this.x, this.dir] = [-1.2, 1];
  }
  press(key: string) {
    if (key !== "space" || this.done || this.pause > 0) return;
    const top = this.top;
    const dx = this.x - top.x;
    const overlap = top.w - Math.abs(dx);
    this.drops += 1;
    this.pause = StackGame.PAUSE;
    this.speed += 0.2;
    if (Math.abs(dx) <= 0.06) {
      this.tower.push({ x: top.x, w: top.w });
      [this.points, this.last] = [this.points + 2, "PERFECT"];
      this.fell = null;
    } else if (overlap > 0) {
      const cut = Math.abs(dx);
      this.tower.push({ x: top.x + dx / 2, w: overlap });
      this.fell = { x: dx > 0 ? top.x + top.w / 2 + cut / 2 : top.x - top.w / 2 - cut / 2, w: cut };
      [this.points, this.last] = [this.points + 1, "GOOD"];
    } else {
      this.fell = { x: this.x, w: top.w };
      this.last = "MISS";
    }
  }
}

export interface Question {
  q: string;
  choices: string[];
  answer: number;
}
/** 받아쓰기: 뜻을 보고 바르게 쓴 말을 고른다 */
export const SPELLING: Question[] = [
  { q: "‘아무 문제 없다’는 말", choices: ["괜찮아", "괜찬아", "괞찮아"], answer: 0 },
  { q: "‘그릇을 씻는 일’", choices: ["설겆이", "설거지", "설걷이"], answer: 1 },
  { q: "‘걱정될 때 하는 말’", choices: ["어떻해", "어떠캐", "어떡해"], answer: 2 },
  { q: "‘날짜가 얼마인지’", choices: ["며칠", "몇일", "몇칠"], answer: 0 },
  { q: "‘말끔하게’", choices: ["깨끗히", "깨끗이", "깨끝이"], answer: 1 },
  { q: "‘곧바로, 금방’", choices: ["금새", "끔세", "금세"], answer: 2 },
  { q: "‘아주 오래간만에’", choices: ["오랜만에", "오랫만에", "오랜마네"], answer: 0 },
];
/** 시험 공부: 방정식·계산 문제 */
export function mathQuestion(rng: Rng): Question {
  const kind = Math.floor(rng() * 3);
  let q: string;
  let a: number;
  if (kind === 0) {
    const x = 2 + Math.floor(rng() * 8);
    const m = 2 + Math.floor(rng() * 4);
    const b = 1 + Math.floor(rng() * 9);
    q = `${m}x + ${b} = ${m * x + b} 일 때 x는?`;
    a = x;
  } else if (kind === 1) {
    const m = 3 + Math.floor(rng() * 7);
    const n = 4 + Math.floor(rng() * 6);
    q = `${m} × ${n} = ?`;
    a = m * n;
  } else {
    const m = 2 + Math.floor(rng() * 6);
    const n = 2 + Math.floor(rng() * 6);
    q = `(−${m}) × ${n} = ?`;
    a = -m * n;
  }
  const wrong = shuffle([a + 1, a - 1, a + 2, a - 2, a + 10], rng).slice(0, 2);
  const choices = shuffle([a, ...wrong], rng);
  const fmt = (v: number) => (v < 0 ? `−${-v}` : String(v));
  return { q, choices: choices.map(fmt), answer: choices.indexOf(a) };
}

/** 문제 풀기: 1·2·3으로 답을 고른다. 빨리 맞힐수록 높은 점수. 한 문제 제한 시간이 있다 */
export class QuizGame extends Minigame {
  readonly kind = "quiz";
  readonly title = "문제 풀기";
  readonly help = "1 · 2 · 3 으로 정답을 고르세요!";
  static LIMIT = 8;
  static FAST = 4;
  static PAUSE = 1.0;
  idx = 0;
  started = 0; // 지금 문제를 낸 시각
  results: (boolean | null)[];
  picked: number | null = null;
  pause = 0;
  score = 0;
  last: Judge | null = null;
  constructor(public questions: Question[]) {
    super();
    this.results = questions.map(() => null);
  }
  get question() {
    return this.questions[Math.min(this.idx, this.questions.length - 1)];
  }
  get remaining() {
    return Math.max(0, QuizGame.LIMIT - (this.time - this.started));
  }
  get ratio() {
    return this.score / this.questions.length;
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        this.idx += 1;
        this.picked = null;
        this.started = this.time;
        if (this.idx >= this.questions.length) this.done = true;
      }
      return;
    }
    if (this.remaining <= 0) this.answer(-1);
  }
  private answer(i: number) {
    const ok = i === this.question.answer;
    const fast = this.time - this.started <= QuizGame.FAST;
    this.picked = i;
    this.results[this.idx] = ok;
    this.score += ok ? (fast ? 1 : 0.75) : 0;
    this.last = ok ? (fast ? "PERFECT" : "GOOD") : "MISS";
    this.pause = QuizGame.PAUSE;
  }
  press(key: string) {
    const i = Number(key) - 1;
    if (this.done || this.pause > 0 || !(i >= 0 && i < this.question.choices.length)) return;
    this.answer(i);
  }
}

/** 반응 속도 (까꿍 놀이): 숨어 있다가 얼굴이 나타나는 순간 Space. 너무 일찍 누르면 실패 */
export class ReactGame extends Minigame {
  readonly kind = "react";
  readonly title = "까꿍!";
  readonly help = "얼굴이 ‘까꿍!’ 나타나면 바로 Space!";
  static ROUNDS = 4;
  static WINDOW = 0.75;
  static PAUSE = 1.0;
  round = 0;
  points = 0;
  wait = 0; // 나타나기까지 남은 시간
  shown = 0; // 나타난 뒤 지난 시간 (나타나지 않았으면 -1)
  pause = 0;
  last: Judge | null = null;
  constructor(private rng: Rng = Math.random) {
    super();
    this.next();
  }
  private next() {
    this.wait = 0.9 + this.rng() * 1.6;
    this.shown = -1;
  }
  get ratio() {
    return this.points / (2 * ReactGame.ROUNDS);
  }
  get visible() {
    return this.shown >= 0 || this.pause > 0;
  }
  private finish(j: Judge) {
    this.last = j;
    this.points += j === "PERFECT" ? 2 : j === "GOOD" ? 1 : 0;
    this.round += 1;
    this.pause = ReactGame.PAUSE;
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.pause > 0) {
      this.pause -= dt;
      if (this.pause <= 0) {
        if (this.round >= ReactGame.ROUNDS) this.done = true;
        else this.next();
      }
      return;
    }
    if (this.shown < 0) {
      this.wait -= dt;
      if (this.wait <= 0) this.shown = 0;
    } else {
      this.shown += dt;
      if (this.shown > ReactGame.WINDOW) this.finish("MISS");
    }
  }
  press(key: string) {
    if (key !== "space" || this.done || this.pause > 0) return;
    if (this.shown < 0) this.finish("MISS");
    else this.finish(this.shown <= 0.35 ? "PERFECT" : "GOOD");
  }
}

/**
 * 졸음 참기 (야간 자율학습): 졸음 게이지가 차오른다. 빨간 칸(0.6 이상)에서 Space로 정신을 차리면 OK,
 * 너무 일찍 누르면 딴짓, 게이지가 꽉 차면 꾸벅 존다. 깨어 있는 동안 책장이 넘어간다
 */
export class AwakeGame extends Minigame {
  readonly kind = "awake";
  readonly title = "졸음 참기";
  readonly help = "졸음 게이지가 빨간 칸에 오면 Space로 정신 차리기!";
  static DURATION = 10;
  static RED = 0.6;
  static GOAL = 1.0;
  sleepy = 0;
  rate = 0.3;
  pages = 0;
  dozes = 0;
  fidgets = 0;
  wakes = 0; // 제때 정신 차린 횟수
  doze = 0; // 조는 중 남은 시간
  last: Judge | null = null;
  constructor(private rng: Rng = Math.random) {
    super();
  }
  get remaining() {
    return Math.max(0, AwakeGame.DURATION - this.time);
  }
  get ratio() {
    return Math.max(0, Math.min(1, this.pages / AwakeGame.GOAL - this.fidgets * 0.06 - this.dozes * 0.15));
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    if (this.time >= AwakeGame.DURATION) {
      this.done = true;
      return;
    }
    if (this.doze > 0) {
      this.doze -= dt;
      if (this.doze <= 0) this.sleepy = 0.2;
      return;
    }
    this.pages += dt * 0.11;
    this.sleepy += this.rate * dt;
    if (this.sleepy >= 1) {
      this.dozes += 1;
      this.doze = 1.2;
      this.last = "MISS";
    }
  }
  press(key: string) {
    if (key !== "space" || this.done || this.doze > 0) return;
    if (this.sleepy >= AwakeGame.RED) {
      this.last = this.sleepy >= 0.85 ? "GOOD" : "PERFECT";
      this.sleepy = 0;
      this.wakes += 1;
      this.rate = 0.28 + this.rng() * 0.22;
    } else {
      this.fidgets += 1;
      this.last = "MISS";
    }
  }
}

/** 줍기 (봉사활동): 제한 시간 안에 방향키로 움직여 쓰레기를 모두 줍는다 */
export class CollectGame extends Minigame {
  readonly kind = "collect";
  readonly title = "쓰레기 줍기";
  readonly help = "방향키(WASD)로 움직여 쓰레기를 모두 주우세요!";
  static TIME = 14;
  static COUNT = 8;
  static AREA = 4.2;
  static SPEED = 3.4;
  x = 0;
  z = 0;
  items: { x: number; z: number; got: boolean }[] = [];
  held = new Set<string>();
  constructor(rng: Rng = Math.random) {
    super();
    for (let i = 0; i < CollectGame.COUNT; i++) {
      const a = (i / CollectGame.COUNT) * Math.PI * 2 + rng() * 0.5;
      const r = 1.6 + rng() * (CollectGame.AREA - 1.8);
      this.items.push({ x: Math.cos(a) * r, z: Math.sin(a) * r, got: false });
    }
  }
  get count() {
    return this.items.filter((i) => i.got).length;
  }
  get remaining() {
    return Math.max(0, CollectGame.TIME - this.time);
  }
  get ratio() {
    return this.count / CollectGame.COUNT;
  }
  update(dt: number) {
    super.update(dt);
    if (this.done) return;
    const dx = (this.held.has("right") ? 1 : 0) - (this.held.has("left") ? 1 : 0);
    const dz = (this.held.has("down") ? 1 : 0) - (this.held.has("up") ? 1 : 0);
    const len = Math.hypot(dx, dz);
    if (len) {
      const lim = CollectGame.AREA + 0.4;
      this.x = Math.max(-lim, Math.min(lim, this.x + (dx / len) * CollectGame.SPEED * dt));
      this.z = Math.max(-lim, Math.min(lim, this.z + (dz / len) * CollectGame.SPEED * dt));
    }
    for (const it of this.items) if (!it.got && Math.hypot(it.x - this.x, it.z - this.z) < 0.65) it.got = true;
    if (this.count === CollectGame.COUNT || this.time >= CollectGame.TIME) this.done = true;
  }
  press(key: string) {
    if (["left", "right", "up", "down"].includes(key)) this.held.add(key);
  }
  release(key: string) {
    this.held.delete(key);
  }
}
