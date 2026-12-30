// 데모 영상 녹화: 브라우저 시계를 멈춰 두고 1/30초씩 넘기며 한 장씩 찍는다 (느린 PC에서도 끊김 없는 영상).
// 미니게임은 자동으로 플레이하고, 소리는 audio_log.json에 기록해 tools/mix_video.py가 영상에 합친다.
// 사용: node tools/record.mjs <url> <작업 폴더>
import { chromium } from "playwright-core";
import fs from "node:fs";

const [url = "http://localhost:5199/", out = "video"] = process.argv.slice(2);
const FPS = 30;
fs.rmSync(`${out}/frames`, { recursive: true, force: true });
fs.mkdirSync(`${out}/frames`, { recursive: true });

const browser = await chromium.launch({ channel: process.env.BROWSER ?? "msedge", headless: true, args: ["--enable-unsafe-swiftshader", "--use-angle=swiftshader", "--autoplay-policy=no-user-gesture-required"] });
const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
const errors = [];
page.on("pageerror", (e) => errors.push(String(e)));
await page.clock.install();
await page.addInitScript(() => localStorage.clear());
// 매번 같은 영상이 나오게 난수를 고정 (랜덤 이벤트·날씨가 시나리오를 바꾸지 않게)
await page.addInitScript(() => {
  let t = 20261230;
  Math.random = () => {
    t = (t + 0x6d2b79f5) | 0;
    let r = Math.imul(t ^ (t >>> 15), 1 | t);
    r = (r + Math.imul(r ^ (r >>> 7), 61 | r)) ^ r;
    return ((r ^ (r >>> 14)) >>> 0) / 4294967296;
  };
});
await page.goto(url);
for (let i = 0; i < 600 && !(await page.$("#loading.done")); i++) {
  await page.clock.runFor(100);
  await page.waitForTimeout(50);
}
await page.clock.pauseAt(Date.now() + 3_600_000);

// 소리 기록 + CSS 애니메이션도 영상 시간에 맞춰 넘기기
await page.evaluate(() => {
  const w = window;
  w.__frame = 0;
  w.__log = [];
  const a = w.audio;
  const play = a.play.bind(a);
  const music = a.playMusic.bind(a);
  a.play = (n, v = 1, r = 1) => (w.__log.push(["sfx", w.__frame, n, v, r]), play(n, v, r));
  a.playMusic = (n) => (w.__log.push(["music", w.__frame, n]), music(n));
  a.unlock();
  w.__anim = () => {
    for (const an of document.getAnimations()) {
      if (!an.__t) {
        an.__t = true;
        an.pause();
        an.currentTime = 0;
      } else an.currentTime = (an.currentTime ?? 0) + 1000 / 30;
    }
  };
});

let frame = 0;
const step = async (seconds = 1 / FPS) => {
  const n = Math.max(1, Math.round(seconds * FPS));
  for (let i = 0; i < n; i++) {
    await page.clock.runFor(1000 / FPS);
    await page.evaluate((f) => {
      window.__frame = f;
      window.__anim();
      window.__auto?.();
    }, frame);
    await page.screenshot({ path: `${out}/frames/${String(frame).padStart(5, "0")}.jpg`, type: "jpeg", quality: 88 });
    frame++;
    if (frame % 150 === 0) console.log(`frame ${frame} (${(frame / FPS).toFixed(0)}s)`);
  }
};
const g = (fn, arg) => page.evaluate(fn, arg);
const mode = () => g(() => window.game.mode);
/** 조건이 맞을 때까지 영상 시간을 흘린다 */
const until = async (fn, max = 20, arg) => {
  for (let t = 0; t < max * FPS; t++) {
    if (await g(fn, arg)) return true;
    await step();
  }
  return false;
};

// 미니게임 자동 플레이 (사람처럼 약간 늦게 누른다)
await g(() => {
  const mem = {};
  let next = 0;
  window.__auto = () => {
    const v = window.game.minigame;
    if (!v || window.game.mode !== "minigame") return;
    const m = v.game;
    if (window.__game !== m) {
      window.__game = m;
      next = 0;
      for (const k of Object.keys(mem)) delete mem[k];
    }
    if (m.done || (v.countdown > 0 && m.kind !== "talk")) return;
    const t = m.time;
    if (t < next) return;
    const key = (k, wait = 0) => {
      v.key(k);
      next = t + wait;
    };
    switch (m.kind) {
      case "timing":
        if (m.pause <= 0 && Math.abs(m.needle - m.target) < 0.025) key(" ", 0.2);
        break;
      case "mash":
        key(m.count % 2 ? "ArrowRight" : "ArrowLeft", 0.1);
        break;
      case "rhythm":
        if (m.notes.some((n, i) => m.judged[i] === null && Math.abs(n - t) < 0.03)) key(" ", 0.1);
        break;
      case "talk":
        if (t > 1.6 || v.countdown < 1.2) key(String(m.answers.findIndex((a) => a[1] === 2) + 1), 9);
        break;
      case "memory": {
        if (m.hide > 0) return;
        m.cards.forEach((c, i) => m.isFaceUp(i) && (mem[i] = c));
        const open = m.open[0];
        let pick;
        if (open !== undefined) pick = Object.keys(mem).map(Number).find((i) => i !== open && mem[i] === m.cards[open] && !m.matched[i]);
        if (pick === undefined && open === undefined)
          for (const i of Object.keys(mem).map(Number))
            if (!m.matched[i]) {
              const j = Object.keys(mem).map(Number).find((k) => k !== i && mem[k] === mem[i] && !m.matched[k]);
              if (j !== undefined) pick = i;
            }
        if (pick === undefined) pick = m.cards.findIndex((_, i) => !m.isFaceUp(i) && mem[i] === undefined);
        if (pick === undefined || pick < 0) pick = m.cards.findIndex((_, i) => !m.isFaceUp(i));
        key(String(pick + 1), 0.45);
        break;
      }
      case "order":
        if (m.showing <= 0 && m.pause <= 0) key(String(m.order[m.input.length] + 1), 0.32);
        break;
    }
  };
});

/** 장소로 뛰어가서 말 걸기 (막히면 가까이 옮겨 준다) */
const goTo = async (pred, arg) => {
  await page.keyboard.down("Shift");
  await g(([p, a]) => {
    const test = new Function("s", "a", `return ${p}`);
    const s = window.game.world.stations.find((x) => test(x, a));
    window.__target = s;
    window.game.walkTo(s);
  }, [pred, arg]);
  const ok = await until(() => window.game.mode !== "play", 9);
  await page.keyboard.up("Shift");
  if (!ok) {
    await g(() => {
      const s = window.__target;
      window.game.player.root.position.set(s.pos.x, 0, s.pos.z + 1.5);
      window.game.interact({ type: "station", station: s });
    });
  }
};
const setState = (fn, arg) => g(fn, arg);
const clickWhenReady = async (sel, wait = 2.5) => {
  await until((s) => !!document.querySelector(s), 10, sel);
  await step(wait);
  await page.click(sel, { noWaitAfter: true, force: true }).catch(() => {});
  await step(0.2);
};

// ================= 장면 =================
await step(2.8); // 타이틀
await page.click("[data-act=new]");
await step(1.2);
await page.fill(".name-input", "하늘");
await step(1.8);
await page.click("[data-go]");
await clickWhenReady(".story button", 2.6); // 태어났어요
await step(1.2);

// 아기: 그림책 보기 (집중력 게이지)
await goTo(`s.key === "intel"`);
await until(() => window.game.mode === "play", 20);
await step(1);

// 유치원으로: 한 번 더 하면 성장
await setState(() => {
  window.game.save.character.xp = 190;
  window.game.persist();
});
await goTo(`s.key === "strength"`);
await clickWhenReady(".story button", 2.6); // 유치원생이 됐어요
await until(() => window.game.mode === "play" && !document.querySelector("#fade.on"), 15);
await step(1.5);

// 넓은 동네 뛰어다니기: 광장 → 공원
await page.keyboard.down("Shift");
await g(() => window.game.goTo(-24, 2));
await step(4.2);
await page.keyboard.up("Shift");
await step(1);

// 중학생으로 건너뛰기
await setState(() => {
  const s = window.game.save;
  s.character = { ...s.character, xp: 760, stats: { intel: 30, strength: 28, sense: 22, social: 30 }, turn: 22, fatigue: 10 };
  s.coins = 180;
  s.inventory = { gift: 1 };
  s.hearts = { ...s.hearts, baker: 4 };
  window.game.persist();
});
await g(() => { void window.game.enterPlay(); });
await until(() => window.game.mode === "play" && !document.querySelector("#fade.on"), 15);
await step(1.5);
// 아침 랜덤 이벤트 카드가 떠 있으면 닫는다
if (await g(() => !!document.querySelector(".story button"))) await clickWhenReady(".story button", 1.5);
// 게시판
await goTo(`s.key === "board"`);
await step(3.2);
await page.keyboard.press("Escape");
await step(0.6);
// 빵집 사장님과 이야기 → 하트 5개 → 숨은 이야기
await goTo(`s.npc === "baker"`);
await step(1.6);
await page.keyboard.press("1");
await step(2.6);
await page.keyboard.press("Escape");
await clickWhenReady(".story button", 3.2);
await step(0.6);
// 카페 알바
await goTo(`s.key === "job"`);
await until(() => window.game.mode === "play", 30);
await step(1.2);
// 도서관 기억력 카드
await goTo(`s.game === "memory"`);
await until(() => window.game.mode === "play", 30);
await step(1.5);

// 저녁 동네 축제, 고등학생 마지막 날 → 대학 합격과 엔딩
await setState(() => {
  const s = window.game.save;
  s.character = { ...s.character, xp: 1290, stats: { intel: 62, strength: 48, sense: 45, social: 70 }, turn: 38, fatigue: 20 };
  for (const id of ["baker", "librarian", "grandma", "coach", "cafe"]) s.hearts[id] = Math.max(s.hearts[id] ?? 0, 6);
  window.game.persist();
});
await g(() => { void window.game.enterPlay(); });
await until(() => window.game.mode === "play" && !document.querySelector("#fade.on"), 15);
await step(1.2);
if (await g(() => !!document.querySelector(".story button"))) await clickWhenReady(".story button", 1.5);
await goTo(`s.key === "friend" && s.npc === "stage"`);
await until(() => !!document.querySelector(".dialog"), 15);
await step(1.4);
await page.keyboard.press("3"); // 사회성 행동 (대화 미니게임)
await until(() => !!document.querySelector(".story button"), 30);
await clickWhenReady(".story button", 3.2); // 합격
await clickWhenReady(".story button", 3.6); // 엔딩
await until(() => (window.game.mode === "play" || !!document.querySelector(".story button")) && !document.querySelector("#fade.on"), 20);
// 대학 첫날 아침 랜덤 이벤트 카드가 뜨면 닫는다
if (await g(() => !!document.querySelector(".story button"))) await clickWhenReady(".story button", 1.5);
await step(3);

const log = await g(() => window.__log);
fs.writeFileSync(`${out}/audio_log.json`, JSON.stringify({ fps: FPS, frames: frame, events: log }));
console.log("frames", frame, "seconds", (frame / FPS).toFixed(1), "errors:", errors.length ? errors : "none");
await browser.close();
