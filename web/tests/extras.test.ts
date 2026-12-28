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

import * as R from "../src/core/rules";
import { MemoryGame, OrderGame } from "../src/core/minigames";

describe("열린 동네 콘텐츠", () => {
  it("구역 찾기: 광장은 가운데, 나머지는 각자의 사각형", () => {
    expect(X.districtAt(0, 0)!.key).toBe("plaza");
    expect(X.districtAt(-36, -8)!.key).toBe("park");
    expect(X.districtAt(45, -18)!.key).toBe("shops");
    expect(X.districtAt(40, 20)!.key).toBe("culture");
    expect(X.districtAt(-34, 30)!.key).toBe("home");
    expect(X.districtAt(0, -20)!.key).toBe("school");
  });
  it("동네 사람들은 자기 구역 안에 산다", () => {
    for (const r of X.RESIDENTS) expect(X.districtAt(...r.pos)!.key).toBe(r.district);
  });
  it("이야기는 하트 5·10개를 넘을 때 한 번씩 열린다", () => {
    const r = X.RESIDENTS[0];
    expect(X.storiesUnlocked(r, 4, 5)).toHaveLength(1);
    expect(X.storiesUnlocked(r, 5, 6)).toHaveLength(0);
    expect(X.storiesUnlocked(r, 3, 10)).toHaveLength(2);
  });
  it("방문 퀘스트는 그 구역에서만 진행된다", () => {
    const q: X.Quest = { id: "1", kind: "visit", district: "park", goal: 1, progress: 0, reward: 20, text: "" };
    expect(X.questMatches(q, { type: "visit", district: "shops" })).toBe(false);
    expect(X.questMatches(q, { type: "visit", district: "park" })).toBe(true);
  });
  it("퀘스트는 같은 종류가 겹치지 않고, 알바 퀘스트는 중·고등학생만", () => {
    for (let d = 1; d < 60; d++) {
      const qs = X.questsForDay(d, "elementary", "z");
      expect(new Set(qs.map((q) => q.kind)).size).toBe(qs.length);
      expect(qs.some((q) => q.kind === "job")).toBe(false);
    }
    expect(Array.from({ length: 60 }, (_, d) => X.questsForDay(d + 1, "high", "z")).some((qs) => qs.some((q) => q.kind === "job"))).toBe(true);
  });
});

describe("카페 알바", () => {
  const middle = (): R.Character => ({ ...R.newCharacter(), xp: 750 });
  it("중학생부터, 대학생 전까지", () => {
    expect(R.canWork({ ...R.newCharacter(), xp: 500 })).toBe(false);
    expect(R.canWork(middle())).toBe(true);
    expect(() => R.applyAction({ ...R.newCharacter(), xp: 500 }, "job")).toThrow();
  });
  it("사회성 +1, 20 XP, 피로 +15", () => {
    const r = R.applyAction(middle(), "job", "PERFECT");
    expect(r.gains.social).toBe(1);
    expect(r.state.xp).toBe(770);
    expect(r.state.fatigue).toBe(15);
    expect(X.JOB_PAY.PERFECT).toBeGreaterThan(X.JOB_PAY.BAD);
  });
});

describe("새 엔딩", () => {
  const stats = { intel: 40, strength: 40, sense: 40, social: 40 };
  it("동네 사람들과 하트를 많이 쌓으면 동네 인기스타", () => {
    expect(R.endingFor(stats, { hearts: 25, jobs: 0 }).key).toBe("town_star");
  });
  it("알바를 많이 하면 카페 사장님의 꿈", () => {
    expect(R.endingFor(stats, { hearts: 0, jobs: 10 }).key).toBe("ceo");
  });
  it("전교 1등은 그래도 우선", () => {
    expect(R.endingFor({ intel: 100, strength: 90, sense: 80, social: 80 }, { hearts: 50, jobs: 50 }).key).toBe("top_student");
  });
});

describe("새 미니게임", () => {
  it("기억력 카드: 실수 없이 다 맞히면 PERFECT", () => {
    const g = new MemoryGame(seeded(5));
    for (let i = 0; i < 8; i++) {
      if (g.matched[i]) continue;
      const j = g.cards.findIndex((c, k) => k !== i && c === g.cards[i]);
      g.press(String(i + 1));
      g.press(String(j + 1));
    }
    expect(g.done).toBe(true);
    expect(g.grade).toBe("PERFECT");
  });
  it("기억력 카드: 틀리면 잠깐 보여 주고 다시 덮는다", () => {
    const g = new MemoryGame(seeded(6));
    const j = g.cards.findIndex((c) => c !== g.cards[0]);
    g.press("1");
    g.press(String(j + 1));
    expect(g.mistakes).toBe(1);
    g.press("3"); // 보여 주는 동안은 무시
    expect(g.open).toHaveLength(2);
    g.update(1);
    expect(g.open).toHaveLength(0);
  });
  it("주문 받기: 주문을 다 맞히면 PERFECT, 보여 주는 동안 입력은 무시", () => {
    const g = new OrderGame(seeded(7));
    g.press("1");
    expect(g.input).toHaveLength(0);
    for (let c = 0; c < OrderGame.CUSTOMERS; c++) {
      g.update(OrderGame.SHOW + 0.01);
      for (const item of g.order) g.press(String(item + 1));
      g.update(1);
    }
    expect(g.done).toBe(true);
    expect(g.grade).toBe("PERFECT");
  });
});
