// 저장 데이터 (브라우저 localStorage). 업적·엔딩 도감은 새 게임을 해도 남는다.
import { newCharacter, type Character, STAT_KEYS } from "./rules";
import type { Quest } from "./extras";

export interface Assessment {
  id: number;
  name: string;
  score: number | null;
  maxScore: number;
  weight: number;
  xpGiven: boolean; // 처음 점수를 입력해서 XP를 받았는지
}
export interface Course {
  id: number;
  name: string;
  credits: number;
  assessments: Assessment[];
}
export interface DiaryEntry {
  day: number;
  slot: string;
  text: string;
}

export interface SaveData {
  version: 1;
  seed: string; // 날씨·퀘스트를 정하는 판마다의 시드
  character: Character | null;
  look: string;
  coins: number;
  inventory: Record<string, number>;
  owned: string[];
  equipped: string | null;
  luck: boolean;
  hearts: Record<string, number>;
  talkedDay: Record<string, number>;
  pets: number;
  petDay: { day: number; count: number };
  quests: { day: number; stage?: string; list: Quest[]; bonusClaimed: boolean };
  questsDone: number;
  purchases: number;
  jobs: number;
  visited: string[];
  stories: string[]; // 들은 동네 사람 이야기 ("baker:5")
  picked: { day: number; ids: string[] };
  eventDay: number; // 아침 이벤트를 이미 본 날
  courses: Course[];
  nextId: number;
  diary: DiaryEntry[];
  achievements: Record<string, string>; // 키 → 달성한 날짜 (새 게임에도 남음)
  endings: Record<string, string>;
  settings: { volume: number; muted: boolean };
}

export const SAVE_KEY = "life-rpg-save-v1";
export const MAX_CREDITS = 30;

export function freshRun(name = "모험가", look = "female-b", keep?: SaveData): SaveData {
  return {
    version: 1,
    seed: Math.random().toString(36).slice(2, 10),
    character: newCharacter(name),
    look,
    coins: 0,
    inventory: {},
    owned: [],
    equipped: null,
    luck: false,
    hearts: {},
    talkedDay: {},
    pets: keep?.pets ?? 0,
    petDay: { day: 0, count: 0 },
    quests: { day: 0, list: [], bonusClaimed: false },
    questsDone: keep?.questsDone ?? 0,
    purchases: keep?.purchases ?? 0,
    jobs: 0,
    visited: [],
    stories: keep?.stories ?? [],
    picked: { day: 0, ids: [] },
    eventDay: 1,
    courses: [],
    nextId: 1,
    diary: [],
    achievements: keep?.achievements ?? {},
    endings: keep?.endings ?? {},
    settings: keep?.settings ?? { volume: 0.7, muted: false },
  };
}

export function emptySave(): SaveData {
  return { ...freshRun(), character: null };
}

/** 저장 파일이 오래됐거나 일부가 빠져 있어도 읽을 수 있게 기본값을 채운다. 이상한 값은 버린다 */
export function normalize(raw: unknown): SaveData {
  const base = emptySave();
  if (!raw || typeof raw !== "object") return base;
  const r = raw as Partial<SaveData>;
  const data: SaveData = { ...base, ...r, version: 1, settings: { ...base.settings, ...(r.settings ?? {}) } };
  const c = r.character;
  if (c && typeof c === "object" && typeof c.xp === "number") {
    const fresh = newCharacter(String(c.name ?? "모험가"));
    const stats = { ...fresh.stats };
    for (const k of STAT_KEYS) stats[k] = Number.isFinite(c.stats?.[k]) ? Math.max(0, Math.floor(c.stats[k])) : 0;
    data.character = {
      ...fresh,
      ...c,
      xp: Math.max(0, Math.floor(c.xp)),
      turn: Math.max(0, Math.floor(Number(c.turn) || 0)),
      fatigue: Math.min(100, Math.max(0, Number(c.fatigue) || 0)),
      stats,
    };
  } else {
    data.character = null;
  }
  if (!Array.isArray(data.courses)) data.courses = [];
  if (!Array.isArray(data.diary)) data.diary = [];
  if (!Array.isArray(data.owned)) data.owned = [];
  if (!Array.isArray(data.visited)) data.visited = [];
  if (!Array.isArray(data.stories)) data.stories = [];
  if (typeof data.jobs !== "number") data.jobs = 0;
  if (typeof data.coins !== "number" || !Number.isFinite(data.coins)) data.coins = 0;
  return data;
}

export interface Storage {
  getItem(k: string): string | null;
  setItem(k: string, v: string): void;
}

export function load(storage: Storage): SaveData {
  try {
    const text = storage.getItem(SAVE_KEY);
    return text ? normalize(JSON.parse(text)) : emptySave();
  } catch {
    return emptySave();
  }
}
export function store(storage: Storage, data: SaveData): void {
  try {
    storage.setItem(SAVE_KEY, JSON.stringify(data));
  } catch {
    /* 저장 공간이 꽉 찼거나 막혀 있어도 게임은 계속한다 */
  }
}

// ---------------- 성적 관리 (대학생) ----------------
export function parseCredits(text: string): number {
  const t = text.trim();
  if (!/^\d{1,3}$/.test(t) || Number(t) < 1 || Number(t) > MAX_CREDITS) throw new Error(`학점은 1~${MAX_CREDITS} 사이의 정수로 입력하세요.`);
  return Number(t);
}
export function parseNumber(text: string, label: string, allowEmpty = false): number | null {
  const t = text.trim();
  if (t === "") {
    if (allowEmpty) return null;
    throw new Error(`${label}을(를) 입력하세요.`);
  }
  const v = Number(t);
  if (!Number.isFinite(v)) throw new Error(`${label}은(는) 숫자로 입력하세요.`);
  return v;
}
