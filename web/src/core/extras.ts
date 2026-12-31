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
export type QuestKind = "action" | "great" | "pickup" | "talk" | "pet" | "buy" | "rest" | "wave" | "job" | "visit" | "memory";
export interface Quest {
  id: string;
  kind: QuestKind;
  stat?: StatKey;
  district?: DistrictKey;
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
  | { type: "wave" }
  | { type: "job" }
  | { type: "memory" }
  | { type: "visit"; district: DistrictKey };

const STAT_LABEL: Record<StatKey, string> = { intel: "지능", strength: "체력", sense: "감성", social: "사회성" };
export const QUEST_REWARD = 20;
export const ALL_QUESTS_BONUS = 30;

/** 그날의 퀘스트 3개. 아기는 상점이 없어서 'buy'를 빼고, 고양이가 없는 대학에서는 'pet'을 뺀다 */
export function questsForDay(day: number, stage: StageKey, seed: string): Quest[] {
  const rng = seeded(hashString(`${seed}:quest:${day}`));
  const stat = (["intel", "strength", "sense", "social"] as StatKey[])[Math.floor(rng() * 4)];
  const visitable = DISTRICTS.filter((d) => d.key !== "plaza");
  const district = visitable[Math.floor(rng() * visitable.length)];
  const working = stage === "middle" || stage === "high";
  const pool: Omit<Quest, "id" | "progress" | "reward">[] = [
    { kind: "action", stat, goal: 1, text: `${STAT_LABEL[stat]} 행동 하기` },
    { kind: "great", goal: 1, text: "미니게임에서 GREAT 이상 받기" },
    { kind: "pickup", goal: 3, text: "반짝이는 코인 3개 줍기" },
    { kind: "talk", goal: 1, text: "친구와 이야기하기" },
    { kind: "pet", goal: 2, text: "고양이 2번 쓰다듬기" },
    { kind: "buy", goal: 1, text: "상점에서 물건 사기" },
    { kind: "wave", goal: 2, text: "Q로 손 흔들어 인사하기 2번" },
    { kind: "visit", district: district.key, goal: 1, text: `${district.icon} ${district.name}에 가 보기` },
    { kind: "talk", goal: 2, text: "동네 사람 2명과 이야기하기" },
    { kind: "memory", goal: 1, text: "도서관에서 기억력 게임 하기" },
    { kind: "job", goal: 1, text: "카페에서 알바하기" },
  ];
  const town = stage !== "baby";
  const allowed = pool.filter(
    (q) =>
      !(q.kind === "buy" && !town) &&
      !(q.kind === "visit" && !town) &&
      !(q.kind === "talk" && q.goal > 1 && !town) &&
      !(q.kind === "memory" && (!town || stage === "university")) &&
      !(q.kind === "job" && !working) &&
      !(stage === "university" && (q.kind === "action" || q.kind === "great")),
  );
  return shuffle(allowed, rng).filter((q, i, list) => list.findIndex((x) => x.kind === q.kind) === i).slice(0, 3).map((q, i) => ({ ...q, id: `${day}-${i}`, progress: 0, reward: QUEST_REWARD }));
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
    case "job":
      return q.kind === "job";
    case "memory":
      return q.kind === "memory";
    case "visit":
      return q.kind === "visit" && q.district === e.district;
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
  kinder: { id: "minjun", name: "민준", look: "male-f", lines: [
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

// ---------------- 열린 동네: 구역 ----------------
export type DistrictKey = "plaza" | "school" | "park" | "shops" | "culture" | "home";
export interface District {
  key: DistrictKey;
  name: string;
  icon: string;
  rect: [number, number, number, number]; // x0, z0, x1, z1 (카메라는 +z 쪽에서 -z 쪽을 본다)
  color: string; // 미니맵 색
}
export const WORLD_BOUNDS: [number, number, number, number] = [-56, -46, 56, 46];
export const DISTRICTS: District[] = [
  { key: "plaza", name: "중앙 광장", icon: "⛲", rect: [-13, -11, 13, 22], color: "#e9dcbf" },
  { key: "school", name: "학교 앞", icon: "🏫", rect: [-24, -46, 24, -11], color: "#ffd8a8" },
  { key: "park", name: "햇살 공원", icon: "🌳", rect: [-56, -30, -13, 20], color: "#8fd18b" },
  { key: "shops", name: "상점가", icon: "🛍️", rect: [13, -30, 56, 10], color: "#ffc9de" },
  { key: "culture", name: "문화 거리", icon: "🎭", rect: [13, 10, 56, 46], color: "#d0bfff" },
  { key: "home", name: "우리 동네", icon: "🏡", rect: [-56, 20, -13, 46], color: "#b2e0f7" },
];
export function districtAt(x: number, z: number): District | null {
  // 광장은 가운데라 다른 구역보다 나중에 본다
  const order = [...DISTRICTS.filter((d) => d.key !== "plaza"), DISTRICTS[0]];
  return order.find(({ rect: [x0, z0, x1, z1] }) => x >= x0 && x <= x1 && z >= z0 && z <= z1) ?? null;
}

// ---------------- 카페 알바 ----------------
export const JOB_PAY: Record<Grade, number> = { PERFECT: 60, GREAT: 45, GOOD: 30, BAD: 15 };

// ---------------- 동네 사람들 (유치원생부터 동네에 산다) ----------------
export interface ResidentStory {
  title: string;
  text: string;
  coins: number;
}
export interface Resident {
  id: string;
  name: string;
  look: string;
  face: string;
  district: DistrictKey;
  pos: [number, number];
  lines: string[][];
  stories: Record<number, ResidentStory>; // 이 하트에 처음 닿으면 들려주는 이야기
}
export const STORY_HEARTS = [5, 10];
export const RESIDENTS: Resident[] = [
  {
    id: "baker", name: "빵집 김 사장님", look: "male-c", face: "👨‍🍳", district: "shops", pos: [30, -6],
    lines: [
      ["어서 와라! 갓 구운 소보로 냄새 좋지?", "빵은 기다림의 음식이란다."],
      ["오늘도 왔구나. 크루아상 하나 맛볼래?", "새벽 네 시에 반죽을 시작하지."],
      ["네가 오면 가게가 환해지는구나.", "요즘 새 메뉴를 고민 중인데, 같이 생각해 줄래?"],
      ["우리 단골 중의 단골! 평생 할인이다, 하하!", "네 이름을 붙인 빵을 만들어 볼까?"],
    ],
    stories: {
      5: { title: "사장님의 어린 시절", text: "사실 나는 어릴 때 빵을 싫어했단다.\n그런데 할머니가 구워 주신 단팥빵 하나가 모든 걸 바꿨지.\n누군가에게 그런 빵을 만들어 주고 싶어서 빵집을 열었어.", coins: 40 },
      10: { title: "비밀 레시피", text: "이건 아무한테도 안 알려 준 할머니의 단팥빵 레시피야.\n네가 언젠가 소중한 사람에게 구워 주렴.", coins: 100 },
    },
  },
  {
    id: "librarian", name: "도서관 사서 은지 씨", look: "female-d", face: "👩‍🏫", district: "culture", pos: [38, 30],
    lines: [
      ["쉿, 도서관에서는 조용히~ 반가워요.", "찾는 책이 있으면 말해 줘요."],
      ["이번 주 추천 도서는 모험 소설이에요.", "책갈피 하나 줄까요?"],
      ["당신이 빌려 간 책, 다들 따라 읽더라고요.", "글 쓰는 것도 좋아해요?"],
      ["우리 도서관 명예 회원으로 임명합니다!", "언젠가 당신이 쓴 책이 이 서가에 꽂히길."],
    ],
    stories: {
      5: { title: "서가 뒤의 편지", text: "오래된 책 사이에서 50년 전 편지를 발견한 적이 있어요.\n주인을 찾아 돌려줬더니 할머니가 우셨죠.\n책은 시간을 건너는 배 같아요.", coins: 40 },
      10: { title: "사서의 꿈", text: "어릴 때 저는 말을 더듬어서 친구가 없었어요.\n그때 도서관이 제 유일한 친구였죠.\n이제는 제가 누군가의 도서관이 되고 싶어요.", coins: 100 },
    },
  },
  {
    id: "grandma", name: "공원 할머니", look: "female-a", face: "👵", district: "park", pos: [-30, 10],
    lines: [
      ["아이고, 예쁜 것. 비둘기 밥 줄래?", "오늘 날씨가 참 좋구나."],
      ["너 볼 때마다 손주 생각이 나는구나.", "사탕 하나 먹으렴."],
      ["할미가 옛날이야기 해 줄까?", "꾸준한 게 제일이란다."],
      ["너는 이 할미의 보물이야.", "늘 건강하고 행복하거라."],
    ],
    stories: {
      5: { title: "공원 벤치의 약속", text: "이 벤치는 할아버지랑 처음 만난 곳이란다.\n매일 여기서 기다리면 꼭 오셨지.\n이제는 내가 너를 기다리게 됐구나.", coins: 40 },
      10: { title: "할머니의 손뜨개", text: "겨울이 오기 전에 떴단다. 목도리야.\n추운 날엔 할미 생각하면서 두르렴.", coins: 100 },
    },
  },
  {
    id: "coach", name: "축구부 박 코치", look: "male-b", face: "🧔", district: "park", pos: [-42, -18],
    lines: [
      ["어이! 몸 좀 풀었나?", "운동은 거짓말을 안 한다!"],
      ["자세가 많이 좋아졌어!", "물 자주 마셔라!"],
      ["너라면 주장도 할 수 있겠는데?", "포기하지 않는 게 진짜 실력이야."],
      ["내가 가르친 선수 중 최고다!", "언제든 운동장으로 와라!"],
    ],
    stories: {
      5: { title: "코치의 부상", text: "나도 국가대표가 꿈이었지.\n결승 전날 무릎을 다쳐서 그만뒀어.\n그래서 이제는 꿈꾸는 아이들 옆을 지키고 싶다.", coins: 40 },
      10: { title: "주장 완장", text: "이건 내가 선수 시절 차던 주장 완장이다.\n너한테 주고 싶다. 앞장서는 사람이 되어라.", coins: 100 },
    },
  },
  {
    id: "cafe", name: "카페 사장님 미나", look: "female-e", face: "👩‍🍳", district: "shops", pos: [44, -14],
    lines: [
      ["어서 오세요~ 오늘은 뭐 마실래요?", "라테 아트 보여 줄까요?"],
      ["손님 이름 기억하는 게 제 특기예요!", "주문 받는 거 생각보다 재밌어요."],
      ["알바생들이 다 당신 같으면 좋겠어요.", "새 원두가 들어왔어요, 맛볼래요?"],
      ["우리 카페의 얼굴이에요!", "언젠가 2호점을 맡길지도?"],
    ],
    stories: {
      5: { title: "작은 카페의 시작", text: "회사를 그만두고 이 카페를 열 때 다들 말렸어요.\n첫 달엔 손님이 하루 세 명이었죠.\n그래도 매일 문을 열었더니 지금이 됐어요.", coins: 40 },
      10: { title: "단골 노트", text: "이건 3년 동안 쓴 단골 손님 노트예요.\n좋아하는 메뉴, 생일, 고민까지.\n장사는 사람을 기억하는 일이더라고요.", coins: 100 },
    },
  },
];
export const RESIDENTS_BY_ID: Record<string, Resident> = Object.fromEntries(RESIDENTS.map((r) => [r.id, r]));
/** 하트가 before → after로 오를 때 새로 열린 이야기들 */
export function storiesUnlocked(r: Resident, before: number, after: number): ResidentStory[] {
  return STORY_HEARTS.filter((h) => before < h && after >= h).map((h) => r.stories[h]);
}
