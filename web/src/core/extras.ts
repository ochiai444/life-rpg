// 웹판에서 늘어난 상호작용 규칙 (순수 로직): 코인·상점·일일 퀘스트·날씨·랜덤 이벤트·친구 호감도
import type { Grade, StageKey, StatKey } from "./rules";
import { hashString, seeded, shuffle, type Rng } from "./minigames";

// ---------------- 코인 ----------------
export const COIN_FOR_GRADE: Record<Grade, number> = { PERFECT: 15, GREAT: 10, GOOD: 6, BAD: 3 };
export const COIN_PICKUP = 5;
export const PICKUPS_PER_DAY = 6;
export const STAR_CHANCE = 0.25; // 그날 줍는 것 중 하나가 별일 확률 (별: 랜덤 스탯 +1)

// ---------------- 날씨 (하루마다 바뀌고, 한 스탯에 +1 보너스) ----------------
export type Weather = "sunny" | "rain" | "breeze" | "festival";
export const WEATHER: Record<Weather, { name: string; icon: string; stat: StatKey; text: string }> = {
  sunny: { name: "맑음", icon: "☀️", stat: "strength", text: "햇살 가득! 체력 행동 +1" },
  rain: { name: "비", icon: "🌧️", stat: "intel", text: "빗소리에 집중이 잘 돼요. 지능 행동 +1" },
  breeze: { name: "꽃바람", icon: "🌸", stat: "sense", text: "꽃잎이 날려요. 감성 행동 +1" },
  festival: { name: "동네 축제", icon: "🎉", stat: "social", text: "오늘은 축제! 사회성 행동 +1" },
};
const WEATHER_ORDER: Weather[] = ["sunny", "rain", "breeze", "festival"];
export function weatherFor(day: number, seed: string): Weather {
  if (day === 1) return "sunny";
  const rng = seeded(hashString(`${seed}:weather:${day}`));
  const roll = rng();
  // 맑음이 가장 흔하고 축제는 드물다
  return roll < 0.4 ? "sunny" : roll < 0.65 ? "rain" : roll < 0.88 ? "breeze" : WEATHER_ORDER[3];
}

// ---------------- 상점 ----------------
export type ItemKind = "consumable" | "wearable";
export interface ShopItem {
  key: string;
  name: string;
  icon: string;
  price: number;
  kind: ItemKind;
  text: string;
}
export const SHOP_ITEMS: ShopItem[] = [
  { key: "snack", name: "꿀떡 간식", icon: "🍡", price: 15, kind: "consumable", text: "피로 -15" },
  { key: "energy", name: "에너지 드링크", icon: "🧃", price: 35, kind: "consumable", text: "피로 -35" },
  { key: "charm", name: "행운 부적", icon: "🍀", price: 50, kind: "consumable", text: "다음 미니게임 등급 한 단계 UP" },
  { key: "gift", name: "선물 상자", icon: "🎁", price: 30, kind: "consumable", text: "친구에게 주면 하트 +3" },
  { key: "cap", name: "파란 모자", icon: "🧢", price: 80, kind: "wearable", text: "햇빛을 가려 주는 파란 야구 모자" },
  { key: "crown", name: "꼬마 왕관", icon: "👑", price: 200, kind: "wearable", text: "반짝이는 금빛 왕관" },
  { key: "bunny", name: "토끼 머리띠", icon: "🐰", price: 120, kind: "wearable", text: "깡총깡총 토끼 귀" },
];
export const ITEMS_BY_KEY: Record<string, ShopItem> = Object.fromEntries(SHOP_ITEMS.map((i) => [i.key, i]));
export const FATIGUE_RELIEF: Record<string, number> = { snack: 15, energy: 35 };

// ---------------- 일일 퀘스트 ----------------
export type QuestKind = "action" | "great" | "pickup" | "talk" | "pet" | "buy" | "rest" | "wave";
export interface Quest {
  id: string;
  kind: QuestKind;
  stat?: StatKey;
  goal: number;
  progress: number;
  reward: number;
  text: string;
}
export type QuestEvent =
  | { type: "action"; stat: StatKey | null; grade: Grade | null }
  | { type: "pickup" }
  | { type: "talk" }
  | { type: "pet" }
  | { type: "buy" }
  | { type: "wave" };

const STAT_LABEL: Record<StatKey, string> = { intel: "지능", strength: "체력", sense: "감성", social: "사회성" };
export const QUEST_REWARD = 20;
export const ALL_QUESTS_BONUS = 30;

/** 그날의 퀘스트 3개. 아기는 상점이 없어서 'buy'를 빼고, 고양이가 없는 대학에서는 'pet'을 뺀다 */
export function questsForDay(day: number, stage: StageKey, seed: string): Quest[] {
  const rng = seeded(hashString(`${seed}:quest:${day}`));
  const stat = (["intel", "strength", "sense", "social"] as StatKey[])[Math.floor(rng() * 4)];
  const pool: Omit<Quest, "id" | "progress" | "reward">[] = [
    { kind: "action", stat, goal: 1, text: `${STAT_LABEL[stat]} 행동 하기` },
    { kind: "great", goal: 1, text: "미니게임에서 GREAT 이상 받기" },
    { kind: "pickup", goal: 3, text: "반짝이는 코인 3개 줍기" },
    { kind: "talk", goal: 1, text: "친구와 이야기하기" },
    { kind: "pet", goal: 2, text: "고양이 2번 쓰다듬기" },
    { kind: "buy", goal: 1, text: "상점에서 물건 사기" },
    { kind: "wave", goal: 2, text: "Q로 손 흔들어 인사하기 2번" },
  ];
  const allowed = pool.filter((q) => !(q.kind === "buy" && stage === "baby") && !(q.kind === "pet" && stage === "university")
    && !(stage === "university" && (q.kind === "action" || q.kind === "great")));
  return shuffle(allowed, rng).slice(0, 3).map((q, i) => ({ ...q, id: `${day}-${i}`, progress: 0, reward: QUEST_REWARD }));
}

export function questMatches(q: Quest, e: QuestEvent): boolean {
  switch (e.type) {
    case "action":
      if (q.kind === "action") return e.stat === q.stat;
      if (q.kind === "great") return e.grade === "GREAT" || e.grade === "PERFECT";
      if (q.kind === "rest") return e.stat === null;
      return false;
    case "pickup":
      return q.kind === "pickup";
    case "talk":
      return q.kind === "talk";
    case "pet":
      return q.kind === "pet";
    case "buy":
      return q.kind === "buy";
    case "wave":
      return q.kind === "wave";
  }
}

/** 이벤트로 퀘스트를 진행시킨다. 방금 완료된 퀘스트들을 함께 돌려준다 */
export function progressQuests(quests: Quest[], e: QuestEvent): { quests: Quest[]; completed: Quest[] } {
  const completed: Quest[] = [];
  const next = quests.map((q) => {
    if (q.progress >= q.goal || !questMatches(q, e)) return q;
    const updated = { ...q, progress: q.progress + 1 };
    if (updated.progress >= updated.goal) completed.push(updated);
    return updated;
  });
  return { quests: next, completed };
}
export const allDone = (quests: Quest[]) => quests.length > 0 && quests.every((q) => q.progress >= q.goal);

// ---------------- 아침 랜덤 이벤트 ----------------
export interface DayEvent {
  key: string;
  icon: string;
  title: string;
  text: string;
  coins?: number;
  fatigue?: number;
  stat?: StatKey;
}
export const DAY_EVENTS: DayEvent[] = [
  { key: "allowance", icon: "💰", title: "용돈 받은 날", text: "할머니가 용돈을 주셨어요!", coins: 30 },
  { key: "found", icon: "🪙", title: "길에서 주운 동전", text: "주인을 못 찾아서 저금통에 넣었어요.", coins: 10 },
  { key: "goodsleep", icon: "🛌", title: "꿀잠", text: "푹 자고 일어났어요. 몸이 가벼워요!", fatigue: -20 },
  { key: "cold", icon: "🤧", title: "감기 기운", text: "콜록콜록… 오늘은 조금 무리하면 안 되겠어요.", fatigue: 15 },
  { key: "book", icon: "📚", title: "재미있는 책 발견", text: "밤새 읽은 책이 머리에 쏙쏙!", stat: "intel" },
  { key: "rainbow", icon: "🌈", title: "무지개", text: "창밖에 뜬 무지개를 오래 바라봤어요.", stat: "sense" },
  { key: "letter", icon: "💌", title: "친구의 편지", text: "친구가 쪽지를 몰래 넣어 두었어요.", stat: "social" },
  { key: "stretch", icon: "🤸", title: "아침 체조", text: "일어나자마자 쭉쭉 스트레칭!", stat: "strength" },
];
export const DAY_EVENT_CHANCE = 0.45;
export function dayEventFor(day: number, seed: string): DayEvent | null {
  if (day <= 1) return null;
  const rng = seeded(hashString(`${seed}:event:${day}`));
  if (rng() >= DAY_EVENT_CHANCE) return null;
  return DAY_EVENTS[Math.floor(rng() * DAY_EVENTS.length)];
}

// ---------------- 친구 호감도 ----------------
export const HEART_MAX = 10;
export const GIFT_HEARTS = 3;
/** 이 하트에 처음 닿으면 친구가 보답한다 */
export const HEART_REWARDS: Record<number, number> = { 3: 20, 6: 40, 10: 80 };

export interface Friend {
  id: string;
  name: string;
  look: string;
  lines: string[][]; // 하트 단계(0~3, 4~6, 7~9, 10)별 대사
}
export const FRIENDS: Record<StageKey, Friend> = {
  baby: { id: "mom", name: "엄마", look: "female-c", lines: [
    ["우리 아기, 잘 잤어?", "까꿍! 엄마 여기 있지~"],
    ["오늘은 뭐 하고 놀까?", "우리 아기 웃는 거 보면 엄마도 행복해."],
    ["벌써 이렇게 컸네!", "엄마는 항상 네 편이야."],
    ["세상에서 제일 소중한 우리 아기 ❤", "사랑해, 아주 많이."],
  ] },
  kinder: { id: "minjun", name: "민준", look: "male-a", lines: [
    ["안녕! 너도 미끄럼틀 좋아해?", "나 오늘 공룡 스티커 받았다!"],
    ["우리 내일도 같이 놀자!", "블록으로 성 만들자!"],
    ["넌 내 제일 친한 친구야!", "선생님한테 칭찬받았어, 헤헤."],
    ["우리 어른 돼도 친구 하자! 약속!", "새끼손가락 걸고 도장 꾹!"],
  ] },
  elementary: { id: "seoyeon", name: "서연", look: "female-f", lines: [
    ["어? 안녕! 몇 반이야?", "숙제 다 했어?"],
    ["오늘 급식 맛있더라!", "쉬는 시간에 공기놀이 할래?"],
    ["너랑 짝꿍 돼서 좋아.", "우리 같은 중학교 가면 좋겠다."],
    ["너는 내 베프야! 진짜로!", "우정 팔찌 만들어 왔어 💖"],
  ] },
  middle: { id: "jiho", name: "지호", look: "male-e", lines: [
    ["…어, 안녕.", "이번 시험 범위 알아?"],
    ["밴드 공연 보러 올래?", "PC방… 아니 도서관 갈래?"],
    ["너한테만 말하는 건데, 나 고민 있어.", "역시 너밖에 없다."],
    ["고등학교 가도 연락하자, 꼭.", "너 같은 친구 있어서 다행이야."],
  ] },
  high: { id: "yuna", name: "유나", look: "female-e", lines: [
    ["야자 끝나고 떡볶이?", "수행평가 너무 많아…"],
    ["우리 같이 스터디 할래?", "힘들 땐 쉬어 가도 돼."],
    ["수능 끝나면 여행 가자!", "넌 분명 잘될 거야."],
    ["어느 대학 가든 우린 평생 친구!", "고마워, 늘 옆에 있어 줘서."],
  ] },
  university: { id: "doyun", name: "도윤", look: "male-d", lines: [
    ["안녕! 같은 과 동기지?", "과제 마감 언제였지…?"],
    ["학식 같이 먹을래?", "이번 학기 시간표 어때?"],
    ["시험 기간에 같이 밤샘하자!", "네 덕분에 학점 살았다."],
    ["졸업해도 계속 보자, 동기!", "너랑 대학 생활해서 좋았어."],
  ] },
};
export function heartTier(hearts: number): number {
  return hearts >= HEART_MAX ? 3 : hearts >= 7 ? 2 : hearts >= 4 ? 1 : 0;
}
export function friendLine(friend: Friend, hearts: number, rng: Rng = Math.random): string {
  const lines = friend.lines[heartTier(hearts)];
  return lines[Math.floor(rng() * lines.length)];
}
/** 하트를 더한 결과와, 새로 닿은 보상 하트들의 코인 합 */
export function addHearts(before: number, amount: number): { hearts: number; reward: number } {
  const hearts = Math.min(HEART_MAX, before + amount);
  let reward = 0;
  for (const [h, coins] of Object.entries(HEART_REWARDS)) if (before < Number(h) && hearts >= Number(h)) reward += coins;
  return { hearts, reward };
}

export const PET_RELIEF = 5; // 고양이를 쓰다듬으면 피로 -5 (하루 3번까지)
export const PET_DAILY_LIMIT = 3;
