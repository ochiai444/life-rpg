// 웹판 TypeScript 를 묶어서 실행한다: node run.mjs <파일.ts>
import { execSync } from "node:child_process";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
const src = process.argv[2];
const out = join(tmpdir(), `lrpg-${Date.now()}.mjs`);
const bin = resolve("../../../../web/node_modules/.bin/rolldown" + (process.platform === "win32" ? ".cmd" : ""));
execSync(`"${bin}" "${src}" --file "${out}" --platform node`, { stdio: "ignore" });
await import(pathToFileURL(out).href);
