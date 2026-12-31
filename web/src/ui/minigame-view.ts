// 미니게임 화면: 3D 무대(world/activity.ts)에서 주인공이 진짜로 행동하고, 여기서는 안내·판정·버튼만 얇게 띄운다.
// 규칙은 core/minigames.ts. 키보드와 마우스/터치 둘 다 된다.
import * as THREE from "three";
import {
  AwakeGame, CollectGame, MashGame, MemoryGame, OrderGame, PowerGame, QuizGame, ReactGame, RhythmGame, StackGame, TalkGame, TimingGame,
  type Minigame,
} from "../core/minigames";
import type { Grade } from "../core/rules";
import type { ActivityStage } from "../world/activity";
import { audio } from "../audio";
import { bar, esc, html } from "./dom";

const COUNTDOWN = 1.6;
const SLEEP_TIME = 2.6;
const KEYMAP: Record<string, string> = {
  " ": "space", Space: "space", Enter: "space",
  ArrowLeft: "left", ArrowRight: "right", ArrowUp: "up", ArrowDown: "down",
  a: "left", d: "right", w: "up", s: "down", A: "left", D: "right", W: "up", S: "down",
  "1": "1", "2": "2", "3": "3", "4": "4", "5": "5", "6": "6", "7": "7", "8": "8",
};
const ARROW: Record<string, string> = { left: "←", down: "↓", right: "→", space: "SPACE", up: "↑" };

export class MinigameView {
  el: HTMLElement;
  countdown: number;
  private judgeEl: HTMLElement;
  private widget: HTMLElement;
  private pips: HTMLElement;
  private finished = false;
  private seen = ""; // 판정이 바뀌었는지 보는 열쇠
  private t = 0;

  constructor(
    public game: Minigame | null,
    title: string,
    help: string,
    public stage: ActivityStage,
    private onDone: (grade: Grade) => void,
  ) {
    const g = game;
    this.countdown = g && !(g instanceof TalkGame) ? COUNTDOWN : 0;
    this.el = html(`<div class="act">
      <div class="act-head"><b>${esc(title)}</b><span>${esc(help)}</span></div>
      <div class="judge"></div>
      <div class="act-pips pips"></div>
      <div class="act-widget"></div>
    </div>`);
    this.judgeEl = this.el.querySelector(".judge")!;
    this.widget = this.el.querySelector(".act-widget")!;
    this.pips = this.el.querySelector(".act-pips")!;
    this.build();
    document.getElementById("overlay")!.appendChild(this.el);
    if (this.countdown > 0) this.judge("준비…", "");
  }

  /** 누르고 있는 버튼 (마우스·터치): 누르면 press, 떼면 release */
  private holdButton(label: string, key: string, cls = ""): string {
    return `<button class="tap ${cls}" data-hold="${key}">${label}</button>`;
  }

  private build(): void {
    const g = this.game;
    let w = "";
    let pips = 0;
    if (g instanceof PowerGame) {
      w = `<div class="power"><div class="meter"><div class="zone"></div><div class="fill"></div></div></div>${this.holdButton("SPACE 꾹 → 떼기", "space", "wide")}`;
      pips = g.rounds;
    } else if (g instanceof MashGame) {
      w = `<div class="timer">${bar(1)}</div><div class="row">${g.tap ? this.holdButton("SPACE 연타!", "space", "wide") : this.holdButton("◀", "left") + this.holdButton("▶", "right")}</div>`;
    } else if (g instanceof RhythmGame) {
      const keys = RhythmGame.LANE_KEYS[g.laneCount].map((k) => k[0]);
      w = `<div class="row">${keys.map((k) => this.holdButton(ARROW[k], k)).join("")}</div>`;
      pips = g.notes.length;
    } else if (g instanceof TimingGame || g instanceof StackGame || g instanceof ReactGame) {
      w = this.holdButton("SPACE", "space", "wide");
      pips = g instanceof TimingGame ? TimingGame.ROUNDS : g instanceof StackGame ? StackGame.DROPS : ReactGame.ROUNDS;
    } else if (g instanceof QuizGame) {
      w = `<div class="act-card"><div class="timer">${bar(1)}</div><div class="talk-q"></div><div class="choices"></div></div>`;
      pips = g.questions.length;
    } else if (g instanceof TalkGame) {
      w = `<div class="act-card"><div class="talk-q">💬 ${esc(g.question)}</div><div class="choices">${g.answers
        .map(([a], i) => `<button class="choice" data-choice="${i + 1}"><span class="key">${i + 1}</span>${esc(a)}</button>`)
        .join("")}</div></div>`;
    } else if (g instanceof OrderGame) {
      w = `<div class="act-card"><div class="ticket"></div><div class="choices menu">${g.menu
        .map((m, i) => `<button class="choice" data-choice="${i + 1}"><span class="key">${i + 1}</span><span style="font-size:30px">${m}</span></button>`)
        .join("")}</div></div>`;
      pips = g.orders.length;
    } else if (g instanceof MemoryGame) {
      w = `<div class="timer">${bar(1)}</div><div class="hint">카드를 클릭하거나 1~8</div>`;
    } else if (g instanceof AwakeGame) {
      w = `<div class="sleepy"><span>😪 졸음</span><div class="meter h"><div class="zone"></div><div class="fill"></div></div></div>
        <div class="sleepy"><span>📖 공부</span>${bar(0)}</div>${this.holdButton("SPACE 정신 차리기", "space", "wide")}`;
    } else if (g instanceof CollectGame) {
      w = `<div class="timer">${bar(1)}</div><div class="count"></div>
        <div class="pad">${this.holdButton("↑", "up", "up")}${this.holdButton("←", "left", "left")}${this.holdButton("↓", "down", "down")}${this.holdButton("→", "right", "right")}</div>`;
    }
    this.widget.innerHTML = w;
    this.pips.innerHTML = Array.from({ length: pips }, () => `<div class="pip"></div>`).join("");
    this.widget.querySelectorAll<HTMLElement>("[data-hold]").forEach((b) => {
      b.onpointerdown = (e) => {
        e.preventDefault();
        this.press(b.dataset.hold!);
      };
      b.onpointerup = b.onpointerleave = () => this.release(b.dataset.hold!);
      b.onpointercancel = () => this.cancelInput();
    });
    this.widget.querySelectorAll<HTMLElement>("[data-choice]").forEach((e) => (e.onclick = () => this.press(e.dataset.choice!)));
  }

  private judge(text: string, cls: string): void {
    const j = this.judgeEl;
    j.className = `judge ${cls}`;
    j.textContent = text;
    void j.offsetWidth;
  }

  key(k: string): boolean {
    const key = KEYMAP[k];
    if (!key) return false;
    this.press(key);
    return true;
  }
  keyUp(k: string): void {
    const key = KEYMAP[k];
    if (key) this.release(key);
  }
  /** 화면 클릭 (기억력 카드) */
  click(ndc: THREE.Vector2): void {
    const i = this.stage.pick(ndc);
    if (i !== null) this.press(String(i + 1));
  }

  press(key: string): void {
    const g = this.game;
    if (!g || g.done) return;
    if (this.countdown > 0 && !(g instanceof TalkGame)) {
      if (g instanceof CollectGame) g.press(key); // 방향키는 미리 눌러 둘 수 있다
      return;
    }
    if (g instanceof MashGame) {
      const before = g.count;
      g.press(key);
      if (g.count > before) audio.play(g.tap ? "tap" : "step", 0.6, 0.9 + Math.random() * 0.3);
      return;
    }
    if (g instanceof TalkGame || g instanceof OrderGame || g instanceof QuizGame) audio.play("choose");
    if (g instanceof MemoryGame) {
      const before = g.pairs;
      const mistakes = g.mistakes;
      g.press(key);
      if (g.pairs > before) {
        audio.play("hit", 1, 1.2);
        this.judge("짝!", "PERFECT");
      } else if (g.mistakes > mistakes) {
        audio.play("miss", 0.7);
        this.judge("땡!", "MISS");
      } else audio.play("card", 0.5);
      return;
    }
    if (g instanceof PowerGame && key === "space" && !g.holding && g.pause <= 0) audio.play("tap", 0.5, 0.8);
    g.press(key);
  }
  release(key: string): void {
    const g = this.game;
    if (!g || g.done) return;
    g.release(key);
  }
  /** 창이 포커스를 잃었거나 터치가 취소됨: 눌린 입력을 모두 푼다 (모으던 힘은 쏘지 않고 버린다) */
  cancelInput(): void {
    const g = this.game;
    if (!g) return;
    if (g instanceof PowerGame) {
      g.holding = false;
      g.power = 0;
    }
    if (g instanceof CollectGame) for (const k of ["up", "down", "left", "right"]) g.release(k);
  }

  update(dt: number): void {
    const g = this.game;
    this.t += dt;
    this.stage.update(dt);
    if (!g) {
      // 휴식: 잠깐 자는 모습을 보여 주고 끝
      if (this.t >= SLEEP_TIME && !this.finished) {
        this.finished = true;
        this.el.remove();
        this.onDone("GOOD");
      }
      return;
    }
    if (this.countdown > 0) {
      const before = Math.ceil(this.countdown / (COUNTDOWN / 3));
      this.countdown -= dt;
      const after = Math.ceil(this.countdown / (COUNTDOWN / 3));
      if (this.countdown <= 0) {
        this.judge("시작!", "GOOD");
        audio.play("ui_ok");
      } else if (after !== before || this.judgeEl.textContent === "준비…") {
        this.judge(String(after), "");
        audio.play("tap", 0.6);
      }
      return;
    }
    g.update(dt);
    this.refresh(g);
    if (g.done && !this.finished) {
      this.finished = true;
      if (g instanceof TalkGame && g.chosen !== null) {
        const score = g.answers[g.chosen][1];
        this.widget.querySelectorAll<HTMLButtonElement>(".choice").forEach((b, i) => {
          b.disabled = true;
          if (i === g.chosen) b.classList.add(score === 2 ? "best" : score === 1 ? "ok" : "bad");
        });
      }
      setTimeout(() => {
        this.el.remove();
        this.onDone(g.grade);
      }, g instanceof TalkGame ? 1300 : 700);
    }
  }

  /** 판정 글자·칸·게이지를 지금 상태로 */
  private refresh(g: Minigame): void {
    const pip = (i: number, j: string | null) => {
      const p = this.pips.children[i] as HTMLElement | undefined;
      if (!p || !j) return;
      p.className = `pip ${j}`;
      p.textContent = j === "PERFECT" ? "★" : j === "GOOD" ? "○" : "✕";
    };
    const sound = (j: string) => audio.play(j === "MISS" ? "miss" : "hit", 1, j === "PERFECT" ? 1.2 : 1);
    if (g instanceof PowerGame) {
      const [lo, hi] = g.zone;
      const zone = this.widget.querySelector<HTMLElement>(".zone")!;
      zone.style.bottom = `${lo * 100}%`;
      zone.style.height = `${(hi - lo) * 100}%`;
      this.widget.querySelector<HTMLElement>(".fill")!.style.height = `${(g.holding ? g.power : g.shot ? g.shot.power : 0) * 100}%`;
      const key = `${g.round}`;
      if (key !== this.seen) {
        this.seen = key;
        if (g.round > 0) {
          pip(g.round - 1, g.last);
          this.judge(g.last === "MISS" ? (g.shot?.short ? "약해요!" : "너무 세요!") : g.last!, g.last!);
          sound(g.last!);
        }
      }
    } else if (g instanceof MashGame) {
      this.widget.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / MashGame.DURATION) * 100}%`;
      if (!g.tap) this.widget.querySelectorAll<HTMLElement>("[data-hold]").forEach((k) => k.classList.toggle("hot", g.expect === null || g.expect === k.dataset.hold));
      const key = String(Math.floor(g.count / 5));
      if (key !== this.seen && g.count > 0) {
        this.seen = key;
        this.judge(g.tap ? `꿀꺽 ${g.count}!` : `${g.count}걸음!`, "GOOD");
      }
    } else if (g instanceof RhythmGame) {
      g.judged.forEach((j, i) => pip(i, j));
      const key = String(g.judged.filter((x) => x !== null).length);
      if (key !== this.seen) {
        this.seen = key;
        if (g.last) {
          this.judge(g.last, g.last);
          audio.play(g.last === "MISS" ? "miss" : "note", 1, g.last === "PERFECT" ? 1.25 : 1);
        }
      }
    } else if (g instanceof TimingGame || g instanceof ReactGame) {
      const key = String(g.round);
      if (key !== this.seen) {
        this.seen = key;
        if (g.round > 0) {
          pip(g.round - 1, g.last);
          this.judge(g instanceof ReactGame && g.last === "MISS" ? "앗!" : g.last!, g.last!);
          sound(g.last!);
        }
      }
      if (g instanceof ReactGame && g.shown >= 0 && g.pause <= 0 && this.judgeEl.textContent !== "까꿍!") this.judge("까꿍!", "GOOD");
    } else if (g instanceof StackGame) {
      const key = String(g.drops);
      if (key !== this.seen) {
        this.seen = key;
        if (g.drops > 0) {
          pip(g.drops - 1, g.last);
          this.judge(g.last!, g.last!);
          audio.play(g.last === "MISS" ? "miss" : "hit", 1, g.last === "PERFECT" ? 1.2 : 0.9 + g.drops * 0.05);
        }
      }
    } else if (g instanceof QuizGame) {
      this.widget.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / QuizGame.LIMIT) * 100}%`;
      const key = `${g.idx}:${g.picked}`;
      if (key !== this.seen && !g.done) {
        this.seen = key;
        const q = g.question;
        this.widget.querySelector(".talk-q")!.textContent = `${Math.min(g.idx + 1, g.questions.length)}. ${q.q}`;
        this.widget.querySelector(".choices")!.innerHTML = q.choices
          .map((c, i) => {
            const cls = g.picked === null ? "" : i === q.answer ? "best" : i === g.picked ? "bad" : "";
            return `<button class="choice ${cls}" data-choice="${i + 1}" ${g.picked !== null ? "disabled" : ""}><span class="key">${i + 1}</span>${esc(c)}</button>`;
          })
          .join("");
        this.widget.querySelectorAll<HTMLElement>("[data-choice]").forEach((e) => (e.onclick = () => this.press(e.dataset.choice!)));
        g.results.forEach((r, i) => pip(i, r === null ? null : r ? "PERFECT" : "MISS"));
        if (g.picked !== null) {
          this.judge(g.last === "MISS" ? "땡!" : "정답!", g.last!);
          sound(g.last!);
        }
      }
    } else if (g instanceof OrderGame) {
      const ticket = this.widget.querySelector<HTMLElement>(".ticket")!;
      const key = `${g.customer}:${g.showing > 0}:${g.input.length}:${g.pause > 0}`;
      if (key !== this.seen && !g.done) {
        this.seen = key;
        ticket.textContent =
          g.showing > 0
            ? `"${g.order.map((x) => g.menu[x]).join(" ")} 주세요!"`
            : g.pause > 0
              ? g.results[g.results.length - 1]
                ? "완벽해요! 😊"
                : "어… 이거 아닌데 😅"
              : `기억해서 담아요… ${g.input.map((x) => g.menu[x]).join(" ")} ${"＿ ".repeat(Math.max(0, g.order.length - g.input.length))}`;
        g.results.forEach((r, i) => pip(i, r ? "PERFECT" : "MISS"));
        if (g.pause > 0) {
          const ok = g.results[g.results.length - 1];
          this.judge(ok ? "PERFECT" : "MISS", ok ? "PERFECT" : "MISS");
          audio.play(ok ? "hit" : "miss");
        }
      }
    } else if (g instanceof MemoryGame) {
      this.widget.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / MemoryGame.TIME) * 100}%`;
    } else if (g instanceof AwakeGame) {
      const meters = this.widget.querySelectorAll<HTMLElement>(".sleepy");
      meters[0].querySelector<HTMLElement>(".fill")!.style.width = `${(g.doze > 0 ? 1 : g.sleepy) * 100}%`;
      meters[0].querySelector<HTMLElement>(".zone")!.style.left = `${AwakeGame.RED * 100}%`;
      meters[1].querySelector<HTMLElement>(".bar > i")!.style.width = `${Math.min(1, g.pages / AwakeGame.GOAL) * 100}%`;
      const key = `${g.dozes}:${g.fidgets}:${g.wakes}`;
      if (key !== this.seen) {
        const first = this.seen === "";
        this.seen = key;
        if (!first) {
          if (g.doze > 0) this.judge("꾸벅…", "MISS");
          else if (g.last === "MISS") this.judge("딴짓!", "MISS");
          else this.judge("정신 차렷!", g.last ?? "GOOD");
          sound(g.doze > 0 || g.last === "MISS" ? "MISS" : (g.last ?? "GOOD"));
        }
      }
    } else if (g instanceof CollectGame) {
      this.widget.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / CollectGame.TIME) * 100}%`;
      const c = this.widget.querySelector<HTMLElement>(".count")!;
      const key = String(g.count);
      if (key !== this.seen) {
        this.seen = key;
        c.textContent = `♻️ ${g.count} / ${CollectGame.COUNT}`;
        if (g.count > 0) {
          this.judge(g.count === CollectGame.COUNT ? "깨끗!" : "줍줍!", "GOOD");
          audio.play("hit", 0.8, 1 + g.count * 0.05);
        }
      }
    }
  }
}

/** 화면 가운데 크게 뜨는 PERFECT / GREAT / GOOD / BAD */
export function resultBanner(grade: Grade, extra = ""): void {
  const el = html(`<div class="result-banner"><div class="${grade}">${grade}${extra ? `<div style="font-size:30px;-webkit-text-stroke:6px #3b2618;text-align:center">${esc(extra)}</div>` : ""}</div></div>`);
  document.body.appendChild(el);
  audio.play(`result_${grade.toLowerCase()}` as "result_good");
  setTimeout(() => el.remove(), 1400);
}
