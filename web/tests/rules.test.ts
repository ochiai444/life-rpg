import { describe, expect, it } from "vitest";
import * as R from "../src/core/rules";

const withXp = (xp: number, stats: Partial<R.Stats> = {}): R.Character => ({ ...R.newCharacter(), xp, stats: { ...R.newCharacter().stats, ...stats } });

describe("성장 규칙 (데스크톱판 growth.py와 같은 결과)", () => {
  it("레벨과 단계", () => {
    expect(R.levelForXp(0)).toBe(1);
    expect(R.levelForXp(199)).toBe(2);
    expect(R.stageForLevel(1).key).toBe("baby");
    expect(R.stageForLevel(5).key).toBe("elementary");
    expect(R.stageForLevel(14).key).toBe("university");
  });

  it("행동은 20 XP와 한 칸의 시간을 쓰고 원래 상태는 그대로 둔다", () => {
    const c = R.newCharacter();
    const r = R.applyAction(c, "intel", "GOOD");
    expect(r.state.xp).toBe(20);
    expect(r.state.turn).toBe(1);
    expect(r.state.stats.intel).toBe(3);
    expect(r.state.stats.sense).toBe(1);
    expect(c.xp).toBe(0);
  });

  it("미니게임 등급이 주 스탯 상승량을 바꾼다", () => {
    expect(R.statGain(0, "PERFECT")).toEqual([6, 1]);
    expect(R.statGain(0, "GREAT")).toEqual([5, 1]);
    expect(R.statGain(0, "BAD")).toEqual([2, 1]);
    expect(R.statGain(70, "PERFECT")).toEqual([1, 0]);
    expect(R.statGain(100, "PERFECT")).toEqual([0, 0]);
  });

  it("날씨 보너스는 탈진했을 때는 붙지 않는다", () => {
    expect(R.applyAction(R.newCharacter(), "strength", "GOOD", 1).gains.strength).toBe(4);
    const tired = { ...R.newCharacter(), fatigue: 100 };
    const r = R.applyAction(tired, "strength", "GOOD", 1);
    expect(r.gains.strength).toBe(0);
    expect(r.exhausted).toBe(true);
  });

  it("휴식 메시지는 실제로 회복한 양을 적는다", () => {
    expect(R.applyAction({ ...R.newCharacter(), fatigue: 25 }, "rest").message).toContain("피로 -25");
    expect(R.applyAction(R.newCharacter(), "rest").message).toContain("이미 기운이 넘쳐요");
  });

  it("저녁 행동 뒤에는 밤잠으로 피로가 줄고 날이 바뀐다", () => {
    const c = { ...R.newCharacter(), turn: 2, fatigue: 50 };
    const r = R.applyAction(c, "intel");
    expect(r.newDay).toBe(true);
    expect(R.day(r.state)).toBe(2);
    expect(r.state.fatigue).toBe(50 + 20 - R.SLEEP_RECOVERY);
    expect(r.gains.fatigue).toBe(r.state.fatigue - 50);
  });

  it("대학 레벨에 닿으면 스탯으로 대학·학과·엔딩이 정해진다", () => {
    const c = withXp(1290, { intel: 100, strength: 60, sense: 60, social: 70 });
    const r = R.applyAction({ ...c, fatigue: 50 }, "rest");
    expect(r.admitted).toBe(true);
    expect(r.state.university).toBe("[S] 한빛대학교");
    expect(r.state.major).toBe("컴퓨터공학과");
    expect(r.state.ending).toBe("allrounder");
    expect(r.state.fatigue).toBe(0);
    expect(r.gains.fatigue).toBe(-50);
    expect(() => R.applyAction(r.state, "intel")).toThrow();
  });

  it("엔딩 규칙", () => {
    expect(R.endingFor({ intel: 100, strength: 90, sense: 80, social: 80 }).key).toBe("top_student");
    expect(R.endingFor({ intel: 95, strength: 10, sense: 10, social: 10 }).key).toBe("genius_dev");
    expect(R.endingFor({ intel: 10, strength: 10, sense: 10, social: 10 }).key).toBe("slow_life");
    expect(R.endingFor({ intel: 50, strength: 40, sense: 40, social: 40 }).key).toBe("ordinary");
  });

  it("나이와 대학 학년", () => {
    expect(R.age(R.newCharacter())).toBe(0);
    expect(R.age(withXp(1300))).toBe(19);
    expect(R.universityYear(26)).toBe(4);
  });

  it("업적", () => {
    const c = { ...withXp(400), turn: 21, stats: { intel: 80, strength: 40, sense: 40, social: 40 } };
    const keys = R.achievementsFor(c, null, true);
    for (const k of ["first_step", "week", "school_kid", "specialist", "balanced", "first_grade"]) expect(keys.has(k)).toBe(true);
    expect(keys.has("teenager")).toBe(false);
  });

  it("행운 부적은 등급을 한 단계 올린다", () => {
    expect(R.upgradeGrade("BAD")).toBe("GOOD");
    expect(R.upgradeGrade("PERFECT")).toBe("PERFECT");
  });
});

describe("성적 계산", () => {
  it("반영 비율 합이 100이 아니면 입력된 항목 기준으로 정규화한다", () => {
    expect(R.courseTotal([{ score: 45, maxScore: 50, weight: 30 }, { score: null, maxScore: 100, weight: 70 }])).toBeCloseTo(90);
    expect(R.courseTotal([])).toBeNull();
  });
  it("잘못된 값은 거부한다", () => {
    expect(() => R.validateAssessment(60, 50, 10)).toThrow();
    expect(() => R.validateAssessment(1, 0, 10)).toThrow();
    expect(() => R.validateAssessment(1, 10, 120)).toThrow();
    expect(() => R.validateAssessment(Number.NaN, 10, 10)).toThrow();
  });
});

describe("선수 카드 OVR", () => {
  it("스탯 0이면 40, 평균 100이면 99, 그 사이는 커진다", () => {
    const c = R.newCharacter("하늘");
    expect(R.overall(c)).toBe(40);
    expect(R.overall({ ...c, stats: { intel: 100, strength: 100, sense: 100, social: 100 } })).toBe(99);
    expect(R.overall({ ...c, stats: { intel: 300, strength: 0, sense: 0, social: 0 } })).toBe(84);
    expect(R.overall({ ...c, stats: { intel: 40, strength: 40, sense: 40, social: 40 } })).toBeGreaterThan(R.overall(c));
  });
});
