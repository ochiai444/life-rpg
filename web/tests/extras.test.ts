import { describe, expect, it } from "vitest";
import * as X from "../src/core/extras";
import { MashGame, RhythmGame, TalkGame, TimingGame, gradeFromRatio, seeded } from "../src/core/minigames";
import { freshRun, load, normalize, parseCredits, store, SAVE_KEY } from "../src/core/save";

describe("퀘스트", () => {
  it("같은 날·같은 시드면 같은 퀘스트, 아기에게는 상점 퀘스트가 없다", () => {
    expect(X.questsForDay(3, "kinder", "a")).toEqual(X.questsForDay(3, "kinder", "a"));
    for (let d = 1; d < 40; d++) expect(X.questsForDay(d, "baby", "s").some((q) => q.kind === "buy")).toBe(false);
  });
  it("대학생에게는 행동 퀘스트가 없다", () => {
    for (let d = 1; d < 40; d++) expect(X.questsForDay(d, "university", "s").some((q) => q.kind === "action" || q.kind === "great")).toBe(false);
  });
  it("이벤트로 진행되고, 끝난 퀘스트는 한 번만 완료된다", () => {
    const qs: X.Quest[] = [{ id: "1", kind: "pickup", goal: 2, progress: 0, reward: 20, text: "" }];
    let r = X.progressQuests(qs, { type: "pickup" });
    expect(r.completed).toHaveLength(0);
    r = X.progressQuests(r.quests, { type: "pickup" });
    expect(r.completed).toHaveLength(1);
    r = X.progressQuests(r.quests, { type: "pickup" });
    expect(r.completed).toHaveLength(0);
    expect(X.allDone(r.quests)).toBe(true);
  });
  it("GREAT 퀘스트는 PERFECT도 인정한다", () => {
    const q: X.Quest = { id: "1", kind: "great", goal: 1, progress: 0, reward: 20, text: "" };
    expect(X.questMatches(q, { type: "action", stat: "intel", grade: "PERFECT" })).toBe(true);
    expect(X.questMatches(q, { type: "action", stat: "intel", grade: "GOOD" })).toBe(false);
  });
});

describe("친구 하트", () => {
  it("보상 하트에 처음 닿을 때만 코인을 준다", () => {
    expect(X.addHearts(2, 1)).toEqual({ hearts: 3, reward: 20 });
    expect(X.addHearts(3, 1)).toEqual({ hearts: 4, reward: 0 });
    expect(X.addHearts(5, 3)).toEqual({ hearts: 8, reward: 40 });
    expect(X.addHearts(9, 3)).toEqual({ hearts: 10, reward: 80 });
  });
});

describe("날씨·이벤트", () => {
  it("첫날은 맑음이고, 날마다 정해진다", () => {
    expect(X.weatherFor(1, "x")).toBe("sunny");
    expect(X.weatherFor(5, "x")).toBe(X.weatherFor(5, "x"));
    expect(X.dayEventFor(1, "x")).toBeNull();
  });
});

describe("미니게임", () => {
  it("등급 경계", () => {
    expect(gradeFromRatio(0.95)).toBe("PERFECT");
    expect(gradeFromRatio(0.7)).toBe("GREAT");
    expect(gradeFromRatio(0.4)).toBe("GOOD");
    expect(gradeFromRatio(0.39)).toBe("BAD");
  });
  it("집중력 게이지: 정확히 멈추면 PERFECT", () => {
    const g = new TimingGame(seeded(1));
    for (let r = 0; r < 3; r++) {
      g.needle = g.target;
      g.press("space");
      for (let i = 0; i < 20; i++) g.update(0.05);
    }
    expect(g.done).toBe(true);
    expect(g.grade).toBe("PERFECT");
  });
  it("달리기 연타: 같은 키 연타는 세지 않는다", () => {
    const g = new MashGame();
    g.press("left");
    g.press("left");
    g.press("right");
    expect(g.count).toBe(2);
    g.update(5);
    expect(g.done).toBe(true);
  });
  it("리듬: 지나간 음표는 MISS", () => {
    const g = new RhythmGame(seeded(2));
    g.time = g.notes[0];
    g.press("space");
    expect(g.judged[0]).toBe("PERFECT");
    g.update(10);
    expect(g.done).toBe(true);
    expect(g.judged.slice(1).every((j) => j === "MISS")).toBe(true);
  });
  it("대화: 가장 좋은 대답은 PERFECT", () => {
    const g = new TalkGame(seeded(3));
    const best = g.answers.findIndex(([, s]) => s === 2);
    g.press(String(best + 1));
    expect(g.grade).toBe("PERFECT");
  });
});

describe("저장", () => {
  const mem = () => {
    const m = new Map<string, string>();
    return { getItem: (k: string) => m.get(k) ?? null, setItem: (k: string, v: string) => void m.set(k, v), m };
  };
  it("저장하고 다시 읽는다", () => {
    const s = mem();
    const data = freshRun("하늘", "male-a");
    data.coins = 42;
    store(s, data);
    expect(load(s).coins).toBe(42);
    expect(load(s).character!.name).toBe("하늘");
  });
  it("깨진 저장 파일은 빈 저장으로", () => {
    const s = mem();
    s.setItem(SAVE_KEY, "{oops");
    expect(load(s).character).toBeNull();
  });
  it("이상한 값은 고쳐서 읽는다", () => {
    const d = normalize({ character: { name: "a", xp: 10.7, stats: { intel: -5, strength: "x" }, fatigue: 500 }, coins: "many" });
    expect(d.character!.xp).toBe(10);
    expect(d.character!.stats.intel).toBe(0);
    expect(d.character!.stats.strength).toBe(0);
    expect(d.character!.fatigue).toBe(100);
    expect(d.coins).toBe(0);
  });
  it("새 게임을 해도 업적·엔딩은 남는다", () => {
    const old = freshRun();
    old.achievements.first_step = "2026-01-01";
    old.endings.ordinary = "2026-01-01";
    old.coins = 99;
    const run = freshRun("새", "female-b", old);
    expect(run.achievements.first_step).toBeTruthy();
    expect(run.endings.ordinary).toBeTruthy();
    expect(run.coins).toBe(0);
  });
  it("학점은 1~30 정수", () => {
    expect(parseCredits("3")).toBe(3);
    for (const bad of ["0", "31", "2.5", "abc", "99999999999999999999"]) expect(() => parseCredits(bad)).toThrow();
  });
});
