import "./style.css";
import { Game } from "./game";
import { audio } from "./audio";

// 글꼴: 배포 위치(GitHub Pages 하위 경로)에 맞게 불러온다
const font = new FontFace("BHS", `url(${import.meta.env.BASE_URL}assets/fonts/BlackHanSans-Regular.woff2)`);
document.fonts.add(font);

async function start(): Promise<void> {
  const bar = document.getElementById("load-bar")!;
  const text = document.getElementById("load-text")!;
  await font.load().catch(() => null);
  const canvas = document.getElementById("scene") as HTMLCanvasElement;
  let game: Game;
  try {
    game = new Game(canvas);
  } catch (e) {
    text.textContent = "이 브라우저에서는 3D(WebGL)를 쓸 수 없어요. 최신 Chrome·Edge·Safari·Firefox로 열어 주세요.";
    throw e;
  }
  Object.assign(window, { game, audio }); // 개발·테스트·데모 녹화용
  let last = performance.now();
  const loop = (now: number) => {
    const dt = Math.min(0.05, (now - last) / 1000);
    last = now;
    game.tick(dt);
    requestAnimationFrame(loop);
  };
  requestAnimationFrame(loop);
  await game.boot((r) => {
    bar.style.width = `${Math.round(r * 100)}%`;
    text.textContent = `세상을 만드는 중… ${Math.round(r * 100)}%`;
  });
  document.getElementById("loading")!.classList.add("done");
}

void start();
