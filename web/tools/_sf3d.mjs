// Stable Fast 3D 웹 화면을 브라우저로 조작해 이미지 → GLB (임시 도구)
import { chromium } from "playwright-core";
import fs from "node:fs";
const [img, out] = process.argv.slice(2);
const b = await chromium.launch({ channel: "msedge", headless: true });
const p = await b.newPage({ viewport: { width: 1400, height: 1000 }, acceptDownloads: true });
await p.goto("https://stabilityai-stable-fast-3d.hf.space/", { waitUntil: "domcontentloaded", timeout: 120000 });
await p.waitForSelector("input[type=file]", { state: "attached", timeout: 120000 });
await p.locator("input[type=file]").first().setInputFiles(img);
await p.waitForTimeout(4000);
const run = p.getByRole("button", { name: /run/i }).first();
await run.waitFor({ timeout: 60000 });
await p.waitForTimeout(1500);
await run.click();
const t = Date.now();
let url = null;
while (Date.now() - t < 240000) {
  url = await p.evaluate(() => {
    const a = [...document.querySelectorAll("a[href]")].map((x) => x.href).find((h) => /\.glb/i.test(h));
    return a ?? null;
  });
  if (url) break;
  const err = await p.evaluate(() => [...document.querySelectorAll(".toast-body, .error")].map((e) => e.textContent).join(" | "));
  if (err) { console.log("ERR", err.slice(0, 300)); break; }
  await p.waitForTimeout(2000);
}
if (url) {
  const res = await p.request.get(url);
  fs.writeFileSync(out, await res.body());
  console.log("ok", Math.round((Date.now() - t) / 1000), "s", url);
} else {
  await p.screenshot({ path: out.replace(/\.glb$/, "_fail.png") });
  console.log("no model");
}
await b.close();
