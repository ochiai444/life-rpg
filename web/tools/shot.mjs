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
console.log("errors:", errors.length ? errors.join("\n") : "none");
await browser.close();
