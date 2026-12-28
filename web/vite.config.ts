import { defineConfig } from "vite";

// base './' : GitHub Pages(/life-rpg/)와 로컬 어디서 열어도 에셋 경로가 맞도록 상대 경로로 만든다
export default defineConfig({
  base: "./",
  build: { target: "es2022", chunkSizeWarningLimit: 1200 },
  test: { environment: "node" },
});
