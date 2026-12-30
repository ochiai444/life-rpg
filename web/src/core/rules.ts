// 성장 시뮬레이션 규칙 (화면·저장과 분리된 순수 로직). 데스크톱판 growth.py · endings.py · logic.py 와 같은 규칙.
//
// 아기 → 유치원생 → 초등학생 → 중학생 → 고등학생은 '행동'을 골라 키우고, 레벨이 오르면 다음 단계로 성장한다.
// 하루는 아침·오후·저녁 3칸이고 행동 1번이 1칸(=1턴). 저녁이 지나면 밤잠으로 피로가 회복된다.
// 고등학생을 마치면 스탯으로 진학 대학·학과·엔딩이 정해지고, 대학생부터는 실제 성적 입력으로 XP를 얻는다.

export const STAT_KEYS = ["intel", "strength", "sense", "social"] as const;
export type StatKey = (typeof STAT_KEYS)[number];
export type Stats = Record<StatKey, number>;
export const STAT_NAMES: Record<StatKey, string> = { intel: "지능", strength: "체력", sense: "감성", social: "사회성" };
export const STAT_ICONS: Record<StatKey, string> = { intel: "📘", strength: "💪", sense: "🎨", social: "💬" };

export const XP_PER_LEVEL = 100;
export const XP_PER_ACTION = 20;
export const XP_PER_FIRST_SCORE = 20;
export const FATIGUE_MAX = 100;
export const TIRED_FATIGUE = 70;
export const REST_RECOVERY = 40;
export const SLEEP_RECOVERY = 25;
const BASE_MAIN_GAIN = 3;

export const SLOTS = ["아침", "오후", "저녁"] as const;
export type Slot = (typeof SLOTS)[number];

export const GRADES = ["PERFECT", "GREAT", "GOOD", "BAD"] as const;
export type Grade = (typeof GRADES)[number];
export const PERFORMANCE: Record<Grade, number> = { PERFECT: 2.0, GREAT: 1.5, GOOD: 1.0, BAD: 0.5 };

export type ActionKey = StatKey | "rest" | "job";
export interface Action {
  key: ActionKey;
  name: string;
  stat: StatKey | null;
  fatigue: number;
}
export type StageKey = "baby" | "kinder" | "elementary" | "middle" | "high" | "university";
export interface Stage {
  key: StageKey;
  name: string;
  icon: string;
  minLevel: number;
  actions: Action[];
}

function actions(intel: string, strength: string, sense: string, social: string, rest: string): Action[] {
  return [
    { key: "intel", name: intel, stat: "intel", fatigue: 20 },
    { key: "strength", name: strength, stat: "strength", fatigue: 15 },
    { key: "sense", name: sense, stat: "sense", fatigue: 15 },
    { key: "social", name: social, stat: "social", fatigue: 10 },
    { key: "rest", name: rest, stat: null, fatigue: -REST_RECOVERY },
  ];
}

export const STAGES: Stage[] = [
  { key: "baby", name: "아기", icon: "👶", minLevel: 1, actions: actions("그림책 보기", "우유 먹고 쑥쑥", "옹알이 노래", "까꿍 놀이", "낮잠 자기") },
  { key: "kinder", name: "유치원생", icon: "🧒", minLevel: 3, actions: actions("블록 쌓기", "놀이터 뛰어놀기", "크레파스 그림", "소꿉놀이", "낮잠 자기") },
  { key: "elementary", name: "초등학생", icon: "🎒", minLevel: 5, actions: actions("받아쓰기 공부", "태권도 학원", "피아노 학원", "친구 생일파티", "푹 쉬기") },
  { key: "middle", name: "중학생", icon: "📘", minLevel: 8, actions: actions("시험 공부", "축구 하기", "밴드 동아리", "학생회 활동", "푹 쉬기") },
  { key: "high", name: "고등학생", icon: "📝", minLevel: 11, actions: actions("야간 자율학습", "체육대회 연습", "예체능 실기", "봉사활동", "푹 쉬기") },
  { key: "university", name: "대학생", icon: "🎓", minLevel: 14, actions: [] },
];
export const UNIVERSITY_LEVEL = 14;
const UNIVERSITY_YEARS: [number, number][] = [[1, 14], [2, 18], [3, 22], [4, 26]];
const STAGE_AGES: Record<string, [number, number]> = { baby: [0, 3], kinder: [4, 6], elementary: [7, 12], middle: [13, 15], high: [16, 18] };
const UNIVERSITY_TIERS: [number, string, string][] = [[280, "S", "한빛대학교"], [210, "A", "푸른숲대학교"], [140, "B", "새싹대학교"], [0, "C", "들꽃대학교"]];
export const MAJORS: Record<StatKey, string> = { intel: "컴퓨터공학과", strength: "체육교육과", sense: "시각디자인과", social: "경영학과" };
const SIDE_STAT: Record<StatKey, StatKey> = { intel: "sense", strength: "social", sense: "intel", social: "strength" };

export interface Character {
  name: string;
  xp: number;
  stats: Stats;
  fatigue: number;
  turn: number;
  university: string | null;
  major: string | null;
  ending: string | null;
}

export function newCharacter(name = "모험가"): Character {
  return { name, xp: 0, stats: { intel: 0, strength: 0, sense: 0, social: 0 }, fatigue: 0, turn: 0, university: null, major: null, ending: null };
}

export const levelForXp = (xp: number) => Math.floor(xp / XP_PER_LEVEL) + 1;
export const xpProgress = (xp: number): [number, number] => [xp % XP_PER_LEVEL, XP_PER_LEVEL];
export const level = (c: Character) => levelForXp(c.xp);
/** 선수 카드의 종합 능력치(OVR): 스탯 평균 0 → 40, 100 → 99 */
export const overall = (c: Character): number => {
  const avg = STAT_KEYS.reduce((t, k) => t + c.stats[k], 0) / STAT_KEYS.length;
  return Math.min(99, Math.round(40 + Math.min(avg, 100) * 0.59));
};
export const day = (c: Character) => Math.floor(c.turn / SLOTS.length) + 1;
export const slot = (c: Character): Slot => SLOTS[c.turn % SLOTS.length];

export function stageForLevel(lv: number): Stage {
  let current = STAGES[0];
  for (const s of STAGES) if (lv >= s.minLevel) current = s;
  return current;
}
export const stageOf = (c: Character) => stageForLevel(level(c));
export function nextStage(s: Stage): Stage | null {
  const i = STAGES.indexOf(s);
  return i + 1 < STAGES.length ? STAGES[i + 1] : null;
}
export function universityYear(lv: number): number {
  let year = 1;
  for (const [y, min] of UNIVERSITY_YEARS) if (lv >= min) year = y;
  return year;
}
export function age(c: Character): number {
  const s = stageOf(c);
  if (s.key === "university") return 18 + universityYear(level(c));
  const [low, high] = STAGE_AGES[s.key];
  const nxt = nextStage(s)!;
  const start = (s.minLevel - 1) * XP_PER_LEVEL;
  const end = (nxt.minLevel - 1) * XP_PER_LEVEL;
  const fraction = (c.xp - start) / (end - start);
  return Math.min(high, low + Math.floor(fraction * (high - low + 1)));
}

const statTotal = (s: Stats) => STAT_KEYS.reduce((t, k) => t + s[k], 0);
/** 가장 높은 스탯 (동점이면 STAT_KEYS 순서) */
export function topStat(s: Stats): StatKey {
  return STAT_KEYS.reduce((best, k) => (s[k] > s[best] ? k : best), STAT_KEYS[0]);
}

export function admission(stats: Stats): [string, string] {
  const total = statTotal(stats);
  const [, rank, name] = UNIVERSITY_TIERS.find(([threshold]) => total >= threshold)!;
  return [`[${rank}] ${name}`, MAJORS[topStat(stats)]];
}

export function stageTitle(c: Character): string {
  const s = stageOf(c);
  if (s.key === "university" && c.university) return `${c.university} ${c.major} ${universityYear(level(c))}학년`;
  return s.name;
}

export function goalText(c: Character): string {
  const nxt = nextStage(stageOf(c));
  if (!nxt) return "컴퓨터에서 성적을 입력하면 처음 입력할 때마다 +20 XP";
  const xpLeft = (nxt.minLevel - 1) * XP_PER_LEVEL - c.xp;
  const turnsLeft = Math.ceil(xpLeft / XP_PER_ACTION);
  if (nxt.key === "university") {
    const [u, m] = admission(c.stats);
    return `대학 입시까지 ${turnsLeft}턴 · 예상 진학: ${u} ${m}`;
  }
  return `다음 성장: ${nxt.name} (Lv.${nxt.minLevel})까지 ${turnsLeft}턴`;
}

export function statGain(fatigue: number, grade: Grade = "GOOD"): [number, number] {
  if (fatigue >= FATIGUE_MAX) return [0, 0];
  if (fatigue >= TIRED_FATIGUE) return [1, 0];
  return [Math.max(1, Math.round(BASE_MAIN_GAIN * PERFORMANCE[grade])), 1];
}

export interface ActionResult {
  state: Character;
  message: string;
  xpGained: number;
  stageChanged: Stage | null;
  admitted: boolean;
  gains: Partial<Record<StatKey | "fatigue", number>>;
  newDay: boolean;
  grade: Grade | null;
  exhausted: boolean;
}

/** 카페 알바: 중학생부터. 스탯 대신 코인을 벌고(코인은 extras.jobPay) 사회성이 조금 오른다 */
export const JOB_ACTION: Action = { key: "job", name: "카페 알바", stat: "social", fatigue: 15 };
export const JOB_MIN_STAGE: StageKey = "middle";
export function canWork(c: Character): boolean {
  const order: StageKey[] = ["baby", "kinder", "elementary", "middle", "high", "university"];
  const i = order.indexOf(stageOf(c).key);
  return i >= order.indexOf(JOB_MIN_STAGE) && i < order.indexOf("university");
}

/** 엔딩을 정할 때 스탯 말고도 보는 것: 동네 사람들과 쌓은 하트 합, 알바 횟수 */
export interface LifeContext {
  hearts: number;
  jobs: number;
}

/** 행동 하나를 수행한 새 상태. 원래 상태는 바꾸지 않는다. bonus: 날씨 등으로 주 스탯에 더해지는 값 */
export function applyAction(state: Character, key: ActionKey, grade: Grade = "GOOD", bonus = 0, ctx?: LifeContext): ActionResult {
  if (!(grade in PERFORMANCE)) throw new Error(`알 수 없는 등급입니다: ${grade}`);
  const stage = stageOf(state);
  if (stage.key === "university") throw new Error("대학생은 성적 입력으로 성장합니다.");
  if (key === "job" && !canWork(state)) throw new Error("알바는 중학생부터 할 수 있어요.");
  const action = key === "job" ? JOB_ACTION : stage.actions.find((a) => a.key === key);
  if (!action) throw new Error(`알 수 없는 행동입니다: ${key}`);

  const stats: Stats = { ...state.stats };
  const gains: ActionResult["gains"] = {};
  const exhausted = state.fatigue >= FATIGUE_MAX && action.stat !== null;
  let message = "";
  let usedGrade: Grade | null = grade;
  if (action.stat === null) {
    usedGrade = null;
  } else {
    let [main, side] = statGain(state.fatigue, grade);
    if (key === "job") [main, side] = [main > 0 ? 1 : 0, 0]; // 알바는 사회성 +1 고정
    else if (main > 0) main += bonus;
    stats[action.stat] += main;
    stats[SIDE_STAT[action.stat]] += side;
    gains[action.stat] = main;
    if (side) gains[SIDE_STAT[action.stat]] = side;
    const parts = Object.entries(gains).map(([k, v]) => `${STAT_NAMES[k as StatKey]} +${v}`);
    message = parts.length ? `${action.name}! ${parts.join(", ")}` : `${action.name}!`;
    if (main === 0) message += " (탈진해서 아무것도 얻지 못했어요… 쉬어야 해요)";
    else if (state.fatigue >= TIRED_FATIGUE) message += " (지쳐서 효율이 떨어졌어요)";
  }
  let fatigue = Math.min(FATIGUE_MAX, Math.max(0, state.fatigue + action.fatigue));
  if (action.stat === null) {
    const recovered = state.fatigue - fatigue;
    message = recovered ? `${action.name} 😴 피로 -${recovered}` : `${action.name} 😴 (이미 기운이 넘쳐요)`;
  }
  const turn = state.turn + 1;
  const newDay = turn % SLOTS.length === 0;
  if (newDay) fatigue = Math.max(0, fatigue - SLEEP_RECOVERY);
  let next: Character = { ...state, xp: state.xp + XP_PER_ACTION, stats, fatigue, turn };
  const newStage = stageOf(next);
  const stageChanged = newStage.key !== stage.key ? newStage : null;
  let admitted = false;
  if (newStage.key === "university" && next.university === null) {
    const [university, major] = admission(next.stats);
    next = { ...next, university, major, fatigue: 0, ending: endingFor(next.stats, ctx).key };
    admitted = true;
  }
  gains.fatigue = next.fatigue - state.fatigue;
  return { state: next, message, xpGained: XP_PER_ACTION, stageChanged, admitted, gains, newDay, grade: usedGrade, exhausted };
}

// ---------------- 엔딩 ----------------
export interface Ending {
  key: string;
  title: string;
  description: string;
  icon: string;
}
export const ENDINGS: Ending[] = [
  { key: "top_student", icon: "🏆", title: "전교 1등, 수석 입학", description: "모든 걸 해낸 노력의 아이콘. 입학식 대표 연설은 당연히 내 차지!" },
  { key: "allrounder", icon: "🌈", title: "만능 엔터테이너", description: "공부도 운동도 예술도 친구도 고루고루. 어디서든 환영받는 사람으로 자랐다." },
  { key: "genius_dev", icon: "💻", title: "천재 개발자의 꿈", description: "밤새 문제를 풀던 아이는 세상을 바꿀 코드를 꿈꾸게 되었다." },
  { key: "athlete", icon: "🏅", title: "국가대표 유망주", description: "운동장에서 흘린 땀은 거짓말하지 않는다. 다음 목표는 국가대표!" },
  { key: "artist", icon: "🎨", title: "떠오르는 아티스트", description: "그림과 음악으로 마음을 표현하는 법을 배웠다. 첫 전시회가 기다려진다." },
  { key: "leader", icon: "👑", title: "모두의 리더", description: "어디서든 친구들이 먼저 찾는 사람. 사람을 모으는 힘이 생겼다." },
  { key: "town_star", icon: "🌟", title: "동네 인기스타", description: "빵집 아저씨도, 도서관 사서도, 공원 할머니도 모두 내 이름을 안다. 어딜 가도 인사가 쏟아진다." },
  { key: "ceo", icon: "☕", title: "카페 사장님의 꿈", description: "알바하며 배운 커피 향과 손님들의 미소. 언젠가 나만의 카페를 열 거야." },
  { key: "slow_life", icon: "🛋️", title: "느긋한 행복러", description: "조금 지치고, 조금 쉬어 가며 자랐다. 그래도 하루하루가 즐거웠다." },
  { key: "ordinary", icon: "🌱", title: "평범해서 더 특별한", description: "특별한 한 방은 없었지만, 차곡차곡 쌓은 하루들이 나를 만들었다." },
];
export const ENDINGS_BY_KEY = Object.fromEntries(ENDINGS.map((e) => [e.key, e]));
const SPECIALIST: Record<StatKey, string> = { intel: "genius_dev", strength: "athlete", sense: "artist", social: "leader" };

export const TOWN_STAR_HEARTS = 25;
export const CEO_JOBS = 10;
export function endingFor(stats: Stats, ctx?: LifeContext): Ending {
  const total = statTotal(stats);
  const top = topStat(stats);
  let key = "ordinary";
  if (total >= 340) key = "top_student";
  else if (Math.min(...STAT_KEYS.map((k) => stats[k])) >= 50) key = "allrounder";
  else if (ctx && ctx.hearts >= TOWN_STAR_HEARTS) key = "town_star";
  else if (ctx && ctx.jobs >= CEO_JOBS) key = "ceo";
  else if (stats[top] >= 90) key = SPECIALIST[top];
  else if (total < 140) key = "slow_life";
  return ENDINGS_BY_KEY[key];
}

// ---------------- 업적 ----------------
export interface Achievement {
  key: string;
  title: string;
  description: string;
}
export const ACHIEVEMENTS: Achievement[] = [
  { key: "first_step", title: "첫 걸음", description: "처음으로 행동하기" },
  { key: "perfect", title: "완벽주의자", description: "미니게임에서 PERFECT 받기" },
  { key: "exhausted", title: "번아웃 주의", description: "탈진 상태에서 무리하기" },
  { key: "week", title: "일주일 생존", description: "8일차 맞이하기" },
  { key: "school_kid", title: "책가방 메고", description: "초등학생 되기" },
  { key: "teenager", title: "사춘기", description: "중학생 되기" },
  { key: "specialist", title: "한 우물 파기", description: "스탯 하나를 80 이상으로" },
  { key: "balanced", title: "골고루 성장", description: "모든 스탯 40 이상" },
  { key: "freshman", title: "새내기", description: "대학생 되기" },
  { key: "s_rank", title: "S랭크 합격", description: "S랭크 대학에 합격하기" },
  { key: "first_grade", title: "첫 성적표", description: "대학에서 성적을 처음 입력하기" },
  // 웹판에서 늘어난 상호작용 업적
  { key: "rich", title: "용돈 부자", description: "코인 200개 모으기" },
  { key: "best_friend", title: "단짝 친구", description: "친구 한 명과 하트 10개" },
  { key: "pet_lover", title: "동물 친구", description: "고양이를 10번 쓰다듬기" },
  { key: "quest_master", title: "퀘스트 마스터", description: "일일 퀘스트 10개 완료" },
  { key: "shopper", title: "단골 손님", description: "상점에서 물건 5번 사기" },
  { key: "part_timer", title: "알바 신입", description: "카페 알바 5번 하기" },
  { key: "explorer", title: "동네 탐험가", description: "동네의 모든 구역 가 보기" },
  { key: "popular", title: "인싸", description: "동네 사람 3명과 하트 5개 이상" },
  { key: "story", title: "이야기 수집가", description: "동네 사람의 숨은 이야기 3개 듣기" },
];
export const ACHIEVEMENTS_BY_KEY = Object.fromEntries(ACHIEVEMENTS.map((a) => [a.key, a]));

const STAGE_ORDER: StageKey[] = ["baby", "kinder", "elementary", "middle", "high", "university"];
export function achievementsFor(c: Character, result?: ActionResult | null, hasGrades = false): Set<string> {
  const keys = new Set<string>();
  const idx = STAGE_ORDER.indexOf(stageOf(c).key);
  const values = STAT_KEYS.map((k) => c.stats[k]);
  if (c.turn >= 1) keys.add("first_step");
  if (day(c) >= 8) keys.add("week");
  if (idx >= 2) keys.add("school_kid");
  if (idx >= 3) keys.add("teenager");
  if (Math.max(...values) >= 80) keys.add("specialist");
  if (Math.min(...values) >= 40) keys.add("balanced");
  if (c.university) {
    keys.add("freshman");
    if (c.university.startsWith("[S]")) keys.add("s_rank");
  }
  if (hasGrades) keys.add("first_grade");
  if (result) {
    if (result.grade === "PERFECT") keys.add("perfect");
    if (result.exhausted) keys.add("exhausted");
  }
  return keys;
}

// ---------------- 성적 계산 ----------------
export function validateAssessment(score: number | null, maxScore: number, weight: number): void {
  const checks: [number | null, string][] = [[maxScore, "만점"], [weight, "반영 비율"], [score, "취득 점수"]];
  for (const [v, label] of checks) if (v !== null && !Number.isFinite(v)) throw new Error(`${label}은(는) 올바른 숫자로 입력하세요.`);
  if (maxScore <= 0) throw new Error("만점은 0보다 커야 합니다.");
  if (weight < 0 || weight > 100) throw new Error("반영 비율은 0~100 사이여야 합니다.");
  if (score !== null && (score < 0 || score > maxScore)) throw new Error("취득 점수는 0 이상, 만점 이하여야 합니다.");
}
export function itemConverted(score: number, maxScore: number, weight: number): number {
  validateAssessment(score, maxScore, weight);
  return (score / maxScore) * weight;
}
export function courseTotal(items: { score: number | null; maxScore: number; weight: number }[]): number | null {
  let earned = 0;
  let weightSum = 0;
  for (const it of items) {
    if (it.score === null) continue;
    earned += itemConverted(it.score, it.maxScore, it.weight);
    weightSum += it.weight;
  }
  return weightSum === 0 ? null : (earned / weightSum) * 100;
}

/** 등급을 한 단계 올린다 (행운 부적) */
export function upgradeGrade(g: Grade): Grade {
  const i = GRADES.indexOf(g);
  return GRADES[Math.max(0, i - 1)];
}
