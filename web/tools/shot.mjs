// 브라우저(Edge/Chrome)로 게임을 열어 화면을 찍는다. 사용: node tools/shot.mjs <url> <out-dir> [scenario]
import { chromium } from "playwright-core";
import fs from "node:fs";

const [url = "http://localhost:5199/", out = "shots", scenario = "tour"] = process.argv.slice(2);
fs.mkdirSync(out, { recursive: true });
const browser = await chromium.launch({ channel: process.env.BROWSER ?? "msedge", headless: true, args: ["--enable-unsafe-swiftshader", "--use-angle=swiftshader"] });
const page = await browser.newPage({ viewport: { width: 1600, height: 900 } });
const errors = [];
page.on("pageerror", (e) => errors.push(String(e)));
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));
const wait = (ms) => page.waitForTimeout(ms);
const shot = async (name) => {
  await page.screenshot({ path: `${out}/${name}.png` });
  console.log("shot", name);
};
await page.goto(url);
await page.waitForSelector("#loading.done", { timeout: 90000 });
await wait(1500);
const g = (fn, arg) => page.evaluate(fn, arg);

if (scenario === "tour") {
  await shot("01-title");
  await page.click("[data-act=new]");
  await wait(2500);
  await shot("02-create");
  await page.fill(".name-input", "하늘");
  await page.click("[data-go]");
  await wait(3500);
  await shot("03-intro");
  await page.click(".story button");
  await wait(800);
  await shot("04-home");
  // 장소로 걸어가서 미니게임
  await g(() => window.game.walkTo(window.game.world.stations.find((s) => s.key === "intel")));
  await wait(4000);
  await shot("05-minigame-timing");
  for (let i = 0; i < 3; i++) {
    await page.keyboard.press("Space");
    await wait(900);
  }
  await wait(1500);
  await shot("06-after-action");
  // 상태를 바꿔서 단계별 장면 보기
  for (const [xp, name] of [[500, "elementary"], [1000, "middle"], [1300, "university"]]) {
    await g(([xp]) => {
      const s = window.game.save;
      s.character = { ...s.character, xp, stats: { intel: 70, strength: 50, sense: 40, social: 60 }, university: xp >= 1300 ? "[A] 푸른숲대학교" : null, major: xp >= 1300 ? "컴퓨터공학과" : null, ending: xp >= 1300 ? "ordinary" : null };
      s.coins = 240;
      window.game.persist();
    }, [xp]);
    await g(() => window.game.enterPlay());
    await wait(4500);
    await shot(`07-${name}`);
  }
  await g(() => window.game.interact({ type: "station", station: window.game.world.stations.find((s) => s.key === "shop") }));
  await wait(800);
  await shot("08-shop");
  await page.keyboard.press("Escape");
  await g(() => window.game.interact({ type: "station", station: window.game.world.stations.find((s) => s.key === "friend") }));
  await wait(1500);
  await shot("09-friend");
  await page.keyboard.press("Escape");
  await g(() => window.game.interact({ type: "station", station: window.game.world.stations.find((s) => s.key === "grades") }));
  await wait(800);
  await shot("10-grades");
}
if (scenario === "play") {
  await g(() => {
    const s = window.game.save;
    s.character = { name: "하늘", xp: 690, stats: { intel: 30, strength: 25, sense: 20, social: 28 }, fatigue: 40, turn: 20, university: null, major: null, ending: null };
    s.look = "male-a"; s.seed = "demo"; s.coins = 320; s.owned = ["crown", "cap"]; s.equipped = "crown"; s.inventory = { snack: 2, gift: 1, charm: 1 };
    window.game.persist();
  });
  await g(() => window.game.enterPlay());
  await wait(4500);
  await g(() => { const gm = window.game; gm.weather = "festival"; gm.engine.weather.set("festival", true, gm.world.root); gm.refresh(); });
  await wait(1500);
  await shot("11-evening-festival");
  await page.keyboard.press("q");
  await wait(700);
  await shot("12-wave");
  await page.keyboard.press("b");
  await wait(700);
  await shot("13-bag");
  await page.keyboard.press("Escape");
  await g(() => window.game.doAction("sense"));
  await wait(3500);
  await shot("14-rhythm");
  await g(() => { document.querySelector("#overlay").innerHTML = ""; window.game.mode = "play"; window.game.labels.hideAll(false); });
  await g(() => window.game.doAction("strength"));
  await wait(3000);
  for (let i = 0; i < 12; i++) { await page.keyboard.press(i % 2 ? "ArrowRight" : "ArrowLeft"); }
  await wait(300);
  await shot("15-mash");
  await g(() => { document.querySelector("#overlay").innerHTML = ""; window.game.mode = "play"; window.game.labels.hideAll(false); });
  await g(() => window.game.doAction("social"));
  await wait(1200);
  await shot("16-talk");
  await page.keyboard.press("1");
  await wait(4000);
  await shot("17-stage-card");
  await page.click(".story button");
  await wait(2500);
  await shot("18-after-stage");
}
if (scenario === "rain") {
  await g(() => {
    const s = window.game.save;
    s.character = { name: "비", xp: 120, stats: { intel: 3, strength: 2, sense: 4, social: 1 }, fatigue: 10, turn: 4, university: null, major: null, ending: null };
    s.seed = "r"; window.game.persist();
  });
  await g(() => window.game.enterPlay());
  await wait(4500);
  await g(() => { const gm = window.game; gm.weather = "rain"; gm.engine.weather.set("rain", true, gm.world.root); gm.refresh(); });
  await wait(1500);
  await shot("19-rain-afternoon");
  await g(() => { const gm = window.game; gm.weather = "breeze"; gm.engine.weather.set("breeze", true, gm.world.root); gm.engine.setSlot("아침", true); });
  await wait(1500);
  await shot("20-breeze-morning");
}
if (scenario === "world") {
  await g(() => {
    const s = window.game.save;
    s.character = { name: "하늘", xp: 760, stats: { intel: 30, strength: 25, sense: 20, social: 28 }, fatigue: 20, turn: 22, university: null, major: null, ending: null };
    s.look = "female-b"; s.seed = "w"; s.coins = 150; s.inventory = { gift: 2 }; s.hearts = { baker: 4 };
    window.game.persist();
  });
  await g(() => window.game.enterPlay());
  await wait(6000);
  await shot("21-plaza");
  const tp = (x, z) => g(([x, z]) => { const gm = window.game; gm.player.root.position.set(x, 0, z); gm.engine.focus.set(x, 0, z); }, [x, z]);
  for (const [name, x, z] of [["school", 0, -14], ["park", -34, -1], ["shops", 36, -10], ["culture", 36, 24], ["home", -34, 33]]) {
    await tp(x, z);
    await wait(2200);
    await shot(`22-${name}`);
  }
  await tp(30, -18);
  await wait(800);
  await g(() => window.game.interact({ type: "station", station: window.game.world.stations.find((s) => s.npc === "baker") }));
  await wait(1200);
  await page.keyboard.press("1");
  await wait(1500);
  await shot("23-baker-talk");
  await page.keyboard.press("Escape");
  await wait(600);
  await shot("24-baker-story");
  await page.click(".story button").catch(() => {});
  await wait(500);
  await g(() => window.game.interact({ type: "station", station: window.game.world.stations.find((s) => s.key === "board") }));
  await wait(700);
  await shot("25-board");
  await page.keyboard.press("Escape");
  await g(() => window.game.doAction("intel", "memory"));
  await wait(3000);
  await page.keyboard.press("1"); await page.keyboard.press("2");
  await wait(200);
  await shot("26-memory");
  await g(() => { document.querySelector("#overlay").innerHTML = ""; window.game.mode = "play"; window.game.labels.hideAll(false); });
  await g(() => window.game.doAction("job"));
  await wait(2600);
  await shot("27-order");
}
if (scenario === "acts") {
  // 미니게임 무대를 하나씩 열어서 찍는다 (환경 변수 ONLY=read,soccer 로 골라 찍기)
  const only = process.env.ONLY ? process.env.ONLY.split(",") : null;
  await page.click("[data-act=new]");
  await wait(2000);
  await page.fill(".name-input", "하늘");
  await page.click("[data-go]");
  await wait(3000);
  await page.click(".story button").catch(() => {});
  const list = [
    [0, "intel", null, "read"], [0, "strength", null, "drink"], [0, "sense", null, "sing"], [0, "social", null, "peekaboo"], [0, "rest", null, "sleep"],
    [200, "intel", null, "stack"], [200, "strength", null, "run"], [200, "sense", null, "draw"], [200, "social", null, "house"],
    [400, "intel", null, "dictation"], [400, "strength", null, "taekwondo"], [400, "sense", null, "piano"], [400, "social", null, "party"], [400, "intel", "memory", "memory"],
    [700, "intel", null, "study"], [700, "strength", null, "soccer"], [700, "sense", null, "drums"], [700, "social", null, "council"], [700, "job", null, "cafe"],
    [1000, "intel", null, "night_study"], [1000, "strength", null, "basketball"], [1000, "sense", null, "dance"], [1000, "social", null, "volunteer"],
  ];
  let lastXp = -1;
  for (const [xp, key, variant, name] of list) {
    if (only && !only.includes(name)) continue;
    if (xp !== lastXp) {
      lastXp = xp;
      await g(([xp]) => {
        const s = window.game.save;
        s.character = { ...s.character, xp, fatigue: 0 };
        window.game.persist();
      }, [xp]);
      await g(() => window.game.enterPlay());
      await wait(4000);
      await g(() => document.querySelectorAll(".story button").forEach((b) => b.click()));
      await wait(600);
    }
    await g(([key, variant]) => window.game.doAction(key, variant ?? undefined), [key, variant]);
    // 헤드리스는 느려서 벽시계 대신 게임 시간으로 기다린다
    const gameWait = async (sec) => {
      const t0 = await g(() => window.game.minigame?.t ?? 0);
      await page.waitForFunction((t) => !window.game.minigame || window.game.minigame.t >= t, t0 + sec, { timeout: 60000 }).catch(() => {});
    };
    await page.waitForFunction(() => !window.game.minigame || window.game.minigame.countdown <= 0, null, { timeout: 60000 }).catch(() => {});
    await gameWait(0.6);
    if (name === "basketball") await shot("act-basketball-0"); // 드리블
    // 조금 해 보기: 힘 모으기는 누른 채로, 나머지는 몇 번 누르기
    if (["basketball", "soccer", "taekwondo"].includes(name)) await page.keyboard.down("Space");
    else if (name === "run") for (let i = 0; i < 10; i++) await page.keyboard.press(i % 2 ? "ArrowRight" : "ArrowLeft");
    else if (name === "drink") for (let i = 0; i < 10; i++) await page.keyboard.press("Space");
    else if (name === "volunteer") await page.keyboard.down("ArrowRight");
    else if (name === "stack") {
      await page.keyboard.press("Space");
      await gameWait(0.9);
      await page.keyboard.press("Space");
    } else if (name === "memory") {
      await page.keyboard.press("1");
      await page.keyboard.press("2");
    }
    await gameWait(0.7);
    await shot(`act-${name}`);
    if (["basketball", "soccer", "taekwondo"].includes(name)) {
      // 놓은 직후 (공을 던지는/차는 순간)
      await page.keyboard.up("Space");
      await gameWait(name === "soccer" ? 0.42 : name === "basketball" ? 0.45 : 0.2);
      await shot(`act-${name}-2`);
    }
    if (process.env.HOLD) await wait(+process.env.HOLD);
    await page.keyboard.up("Space");
    await page.keyboard.up("ArrowRight");
    await g(() => {
      const v = window.game.minigame;
      if (v) {
        v.stage.dispose();
        v.el.remove();
      }
      window.game.minigame = null;
      window.game.mode = "play";
      window.game.hud.show(true);
      window.game.labels.hideAll(false);
    });
    await wait(300);
  }
  await g(() => window.game.enterPlay());
  await wait(3500);
  await shot("act-town-day");
  await g(() => (window.game.engine.distance = 6));
  await page.keyboard.down("w");
  await wait(700);
  await shot("act-town-walk");
  await page.keyboard.up("w");
}
console.log("errors:", errors.length ? errors.join("\n") : "none");
await browser.close();
