import { chromium } from "playwright-core";
const [url, out] = process.argv.slice(2);
const b = await chromium.launch({ channel: "msedge", args: ["--use-angle=swiftshader", "--enable-unsafe-swiftshader"] });
const p = await b.newPage({ viewport: { width: 1200, height: 600 } });
await p.goto(url); await p.waitForFunction(() => window.done, null, { timeout: 60000 });
console.log(JSON.stringify(await p.evaluate(() => window.info)));
await p.screenshot({ path: out }); await b.close();
