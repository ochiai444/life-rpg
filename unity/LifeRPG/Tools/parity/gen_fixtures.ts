// 웹판 코어(web/src/core)를 실제로 돌려서 "같은 시드·같은 행동 → 결과"를 기록한다.
// Unity EditMode 테스트(ParityTests)가 이 파일을 읽어 C# Core 와 하나하나 비교한다. 웹판 파일은 읽기만 한다.
// 실행: cd unity/LifeRPG/Tools/parity && node run.mjs gen_fixtures.ts
import { writeFileSync, mkdirSync } from "node:fs";
import * as R from "../../../../web/src/core/rules";
import * as X from "../../../../web/src/core/extras";
import { hashString, seeded, mathQuestion, type Minigame, type Rng } from "../../../../web/src/core/minigames";
import { makeActivity, type ActivityId } from "../../../../web/src/core/activities";
import { normalize } from "../../../../web/src/core/save";

const out: Record<string, unknown> = { _comment: "Tools/parity/gen_fixtures.ts 가 웹판 코어로 만든 기준값. 직접 고치지 마세요." };

// ---------------- 난수 ----------------
const seedStrings = ["", "a", "abc123", "x:quest:3", "하늘:weather:12", "k3j9f0aa:event:7"];
out.hash = seedStrings.map((s) => ({ s, h: hashString(s), values: take(seeded(hashString(s)), 6) }));
out.seeded = [0, 1, 42, 123456789, 4294967295].map((n) => ({ n, values: take(seeded(n), 6) }));
function take(rng: Rng, n: number) {
  return Array.from({ length: n }, () => rng());
}

// ---------------- 반올림 · 상승량 ----------------
out.statGain = [0, 30, 69, 70, 99, 100].flatMap((f) => R.GRADES.map((g) => ({ fatigue: f, grade: g, gain: R.statGain(f, g) })));

// ---------------- 성장 전체: 아기 → 대학 합격 ----------------
const charJson = (c: R.Character) => ({ ...c, stats: { ...c.stats } });
out.lives = [1, 2, 3, 4, 5, 6].map((seed) => {
  const rng = seeded(1000 + seed);
  let state = R.newCharacter(`테스트${seed}`);
  const steps: unknown[] = [];
  while (R.stageOf(state).key !== "university" && steps.length < 500) {
    const roll = rng();
    let key: R.ActionKey;
    if (roll < 0.1 + seed * 0.01) key = "rest";
    else if (R.canWork(state) && roll < 0.25) key = "job";
    else key = R.STAT_KEYS[Math.floor(rng() * 4)];
    const grade = R.GRADES[Math.floor(rng() * 4)];
    const bonus = rng() < 0.3 ? 1 : 0;
    const ctx = { hearts: Math.floor(rng() * 40), jobs: Math.floor(rng() * 15) };
    const res = R.applyAction(state, key, grade, bonus, ctx);
    steps.push({
      key, grade, bonus, ctx,
      message: res.message,
      xpGained: res.xpGained,
      stageChanged: res.stageChanged?.key ?? null,
      admitted: res.admitted,
      gains: Object.entries(res.gains),
      newDay: res.newDay,
      usedGrade: res.grade,
      exhausted: res.exhausted,
      state: charJson(res.state),
      overall: R.overall(res.state),
      level: R.level(res.state),
      day: R.day(res.state),
      slot: R.slot(res.state),
      age: R.age(res.state),
      goal: R.goalText(res.state),
      title: R.stageTitle(res.state),
      canWork: R.canWork(res.state),
      achievements: [...R.achievementsFor(res.state, res, steps.length % 7 === 0)],
    });
    state = res.state;
  }
  return { seed, name: `테스트${seed}`, steps };
});

// ---------------- 엔딩 · 입시 ----------------
{
  const rng = seeded(77);
  out.endings = Array.from({ length: 300 }, () => {
    const big = rng() < 0.5;
    const stats = Object.fromEntries(R.STAT_KEYS.map((k) => [k, Math.floor(rng() * (big ? 120 : 70))])) as R.Stats;
    const ctx = rng() < 0.3 ? undefined : { hearts: Math.floor(rng() * 40), jobs: Math.floor(rng() * 15) };
    return { stats, ctx: ctx ?? null, ending: R.endingFor(stats, ctx).key, admission: R.admission(stats), top: R.topStat(stats) };
  });
}

// ---------------- 날씨 · 이벤트 · 퀘스트 ----------------
const seeds = ["a", "s", "z", "k3j9f0aa", "하늘"];
out.weather = seeds.map((s) => ({ seed: s, days: Array.from({ length: 40 }, (_, d) => X.weatherFor(d + 1, s)) }));
out.events = seeds.map((s) => ({ seed: s, days: Array.from({ length: 40 }, (_, d) => X.dayEventFor(d + 1, s)?.key ?? null) }));
const stages: R.StageKey[] = ["baby", "kinder", "elementary", "middle", "high", "university"];
out.quests = seeds.flatMap((s) => stages.map((stage) => ({ seed: s, stage, days: Array.from({ length: 12 }, (_, d) => X.questsForDay(d + 1, stage, s)) })));

// 퀘스트 진행: 무작위 이벤트 열
{
  const rng = seeded(99);
  const evTypes = ["action", "pickup", "talk", "pet", "buy", "wave", "job", "memory", "visit"] as const;
  const districts: X.DistrictKey[] = ["plaza", "school", "park", "shops", "culture", "home"];
  const runs = [];
  for (let run = 0; run < 6; run++) {
    let quests = X.questsForDay(run + 2, stages[run], "p");
    const log = [];
    for (let i = 0; i < 40; i++) {
      const t = evTypes[Math.floor(rng() * evTypes.length)];
      let e: X.QuestEvent;
      if (t === "action") {
        const st = rng() < 0.2 ? null : R.STAT_KEYS[Math.floor(rng() * 4)];
        e = { type: "action", stat: st, grade: st ? R.GRADES[Math.floor(rng() * 4)] : null };
      } else if (t === "visit") e = { type: "visit", district: districts[Math.floor(rng() * districts.length)] };
      else e = { type: t };
      const r = X.progressQuests(quests, e);
      quests = r.quests;
      log.push({ event: e, completed: r.completed.map((q) => q.id), progress: quests.map((q) => q.progress), allDone: X.allDone(quests) });
    }
    runs.push({ day: run + 2, stage: stages[run], seed: "p", log });
  }
  out.questRuns = runs;
}

out.hearts = Array.from({ length: 11 }, (_, b) => [1, 2, 3, 5].map((a) => ({ before: b, amount: a, ...X.addHearts(b, a) }))).flat();

// 구역: 웹 좌표 (x, z) → Unity 는 (x, -z) 로 물어야 같은 답
{
  const grid = [];
  for (let x = -60; x <= 60; x += 2.5) for (let z = -50; z <= 50; z += 2.5) grid.push([x, z, X.districtAt(x, z)?.key ?? null]);
  out.districts = grid;
}

// ---------------- 미니게임: 같은 시드 + 같은 입력 기록 → 같은 결과 ----------------
// 프레임마다: 기록된 입력을 순서대로 넣고 → update(1/60). C# 도 똑같이 재생한다.
const ACTIVITIES: [R.StageKey, R.ActionKey, "memory" | undefined][] = [];
for (const st of ["baby", "kinder", "elementary", "middle", "high"] as R.StageKey[]) for (const k of R.STAT_KEYS) ACTIVITIES.push([st, k, undefined]);
ACTIVITIES.push(["middle", "job", undefined], ["kinder", "intel", "memory"]);
const DT = 1 / 60;
const KEYS = ["space", "left", "right", "up", "down", "1", "2", "3", "4", "5", "6", "7", "8"];

function smartKeys(g: Minigame, frame: number, rng: Rng): [string, string][] {
  // 사람처럼 "잘" 하려는 입력 + 가끔 실수
  const ev: [string, string][] = [];
  const anyG = g as any;
  switch (g.kind) {
    case "timing":
      if (Math.abs(anyG.needle - anyG.target) < 0.012 + rng() * 0.05) ev.push(["press", "space"]);
      break;
    case "mash":
      if (frame % 4 === 0) ev.push(["press", anyG.tap ? "space" : frame % 8 === 0 ? "left" : "right"]);
      break;
    case "rhythm":
      anyG.notes.forEach((n: number, i: number) => {
        if (anyG.judged[i] === null && Math.abs(n - g.time) < 0.02 + rng() * 0.06) {
          const keys = [["space"], ["left", "right"], ["left", "down", "right"]][anyG.laneCount - 1];
          ev.push(["press", keys[anyG.lanes[i]]]);
        }
      });
      break;
    case "power":
      if (!anyG.holding && anyG.pause <= 0 && rng() < 0.2) ev.push(["press", "space"]);
      else if (anyG.holding && Math.abs(anyG.power - anyG.center) < 0.01 + rng() * 0.08) ev.push(["release", "space"]);
      break;
    case "stack":
      if (anyG.pause <= 0 && Math.abs(anyG.x - anyG.top.x) < 0.02 + rng() * 0.3) ev.push(["press", "space"]);
      break;
    case "react":
      if (anyG.shown >= 0.1 + rng() * 0.5 || rng() < 0.003) ev.push(["press", "space"]);
      break;
    case "awake":
      if (anyG.sleepy >= 0.55 + rng() * 0.4) ev.push(["press", "space"]);
      break;
    case "collect": {
      if (frame % 10 !== 0) break;
      let best = -1, bd = 1e9;
      anyG.items.forEach((it: any, i: number) => {
        const d = Math.abs(it.x - anyG.x) + Math.abs(it.z - anyG.z);
        if (!it.got && d < bd) [bd, best] = [d, i];
      });
      for (const k of ["left", "right", "up", "down"]) ev.push(["release", k]);
      if (best >= 0) {
        const dx = anyG.items[best].x - anyG.x, dz = anyG.items[best].z - anyG.z;
        if (Math.abs(dx) > 0.2) ev.push(["press", dx > 0 ? "right" : "left"]);
        if (Math.abs(dz) > 0.2) ev.push(["press", dz > 0 ? "down" : "up"]);
      }
      break;
    }
    case "talk":
    case "quiz":
      if (frame % 40 === 20) ev.push(["press", String(1 + Math.floor(rng() * 3))]);
      break;
    case "memory":
      if (frame % 15 === 0) ev.push(["press", String(1 + Math.floor(rng() * 8))]);
      break;
    case "order":
      if (frame % 12 === 0) {
        const want = anyG.order[anyG.input.length];
        ev.push(["press", String(1 + (rng() < 0.8 && want !== undefined ? want : Math.floor(rng() * 4)))]);
      }
      break;
  }
  return ev;
}

out.minigames = ACTIVITIES.flatMap(([stage, key, variant]) =>
  [11, 22, 33].map((gameSeed, run) => {
    const act = makeActivity(stage, key, variant, seeded(gameSeed));
    const g = act.game!;
    const policy = seeded(500 + gameSeed + run);
    const smart = run !== 2; // 셋째 판은 마구 누르기
    const events: [number, string, string][] = [];
    const trace: number[] = [];
    let frame = 0;
    const setup = describe(g);
    while (!g.done && frame < 60 * 70) {
      const ev = smart ? smartKeys(g, frame, policy) : policy() < 0.08 ? [[policy() < 0.85 ? "press" : "release", KEYS[Math.floor(policy() * KEYS.length)]] as [string, string]] : [];
      for (const [type, k] of ev) {
        events.push([frame, type, k]);
        if (type === "press") g.press(k);
        else g.release(k);
      }
      g.update(DT);
      if (frame % 30 === 0) trace.push(g.ratio);
      frame++;
    }
    return { stage, key, variant: variant ?? null, id: act.id, help: act.help, seed: gameSeed, kind: g.kind, setup, events, frames: frame, trace, ratio: g.ratio, grade: g.grade, done: g.done, time: g.time };
  }),
);

/** 시작할 때 정해지는 것들 (난수로 만든 문제·카드·음표) */
function describe(g: Minigame) {
  const a = g as any;
  switch (g.kind) {
    case "timing": return { target: a.target };
    case "rhythm": return { notes: a.notes, lanes: a.lanes };
    case "talk": return { question: a.question, answers: a.answers };
    case "memory": return { cards: a.cards };
    case "order": return { orders: a.orders, menu: a.menu };
    case "power": return { center: a.center, rounds: a.rounds, width: a.width };
    case "quiz": return { questions: a.questions };
    case "react": return { wait: a.wait };
    case "collect": return { items: a.items.map((i: any) => [i.x, i.z]) };
    default: return {};
  }
}

{
  const rng = seeded(4242);
  out.math = Array.from({ length: 30 }, () => mathQuestion(rng));
}

// ---------------- 저장 정리(normalize) ----------------
const raws: unknown[] = [
  { character: { name: "a", xp: 10.7, stats: { intel: -5, strength: "x" }, fatigue: 500 }, coins: "many" },
  { character: { name: 7, xp: 250, turn: "12", stats: { intel: 3.9, strength: 12, sense: 1e3, social: null }, fatigue: "33" }, coins: 12.5, jobs: "3" },
  { character: { xp: "100" } },
  { seed: "abc", look: "female-b", hearts: { mom: 4 }, visited: "nope", courses: [{ id: 3, name: "미적분", credits: 3, assessments: [{ id: 4, name: "중간", score: 45, maxScore: 50, weight: 30, xpGiven: true }] }], nextId: 5 },
  null,
  [],
];
out.normalize = raws.map((raw) => {
  const d = normalize(raw);
  return { raw, character: d.character ? charJson(d.character) : null, coins: d.coins, jobs: d.jobs, seed: d.seed, look: d.look, courses: d.courses.length, visited: d.visited };
});

mkdirSync("../../Assets/Tests/EditMode/Fixtures", { recursive: true });
writeFileSync("../../Assets/Tests/EditMode/Fixtures/parity.json", JSON.stringify(out));
console.log("parity fixtures written:", Object.keys(out).join(", "));
