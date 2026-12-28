// 미니게임 규칙 (화면과 분리). 데스크톱판 minigames.py 와 같은 규칙.
//   game.update(dt) / game.press(key) / game.done / game.grade
// key: 'space' | 'left' | 'right' | '1' | '2' | '3'
import type { Grade, StatKey } from "./rules";

export type Rng = () => number;
export const gradeFromRatio = (r: number): Grade => (r >= 0.95 ? "PERFECT" : r >= 0.7 ? "GREAT" : r >= 0.4 ? "GOOD" : "BAD");

export abstract class Minigame {
  abstract readonly kind: "timing" | "mash" | "rhythm" | "talk";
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
