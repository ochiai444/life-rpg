// 미니게임 화면 (규칙은 core/minigames.ts). 키보드와 마우스/터치 둘 다 된다.
import { MashGame, MemoryGame, MENU, OrderGame, RhythmGame, TimingGame, TalkGame, type Minigame } from "../core/minigames";
import type { Grade } from "../core/rules";
import { audio } from "../audio";
import { bar, esc, html } from "./dom";

const COUNTDOWN = 1.6;

export class MinigameView {
  el: HTMLElement;
  private body: HTMLElement;
  private countdown = COUNTDOWN;
  private lastCount = 0;
  private lastOrder = "";
  private finished = false;

  constructor(private game: Minigame, title: string, private onDone: (grade: Grade) => void) {
    this.el = html(`<div class="dim"><div class="modal panel mg">
      <div class="modal-head pink">🎮 ${esc(title)} <span style="font-size:18px;margin-left:auto">${esc(game.title)}</span></div>
      <div class="modal-body"></div></div></div>`);
    this.body = this.el.querySelector(".modal-body")!;
    this.build();
    document.getElementById("overlay")!.appendChild(this.el);
  }

  private build(): void {
    const g = this.game;
    let inner = "";
    if (g instanceof TimingGame) {
      inner = `<div class="gauge" data-tap><div class="zone"><i></i></div><div class="needle"></div></div><div class="pips">${Array.from({ length: TimingGame.ROUNDS }, () => `<div class="pip"></div>`).join("")}</div>`;
    } else if (g instanceof MashGame) {
      inner = `<div class="track"><div class="line"></div><div class="runner">🏃</div><div class="flag">🏁</div></div>
        <div class="timer">${bar(1)}</div><div class="mash-keys"><span class="key" data-key="left">◀</span><span class="key" data-key="right">▶</span></div>`;
    } else if (g instanceof RhythmGame) {
      inner = `<div class="lane" data-tap><div class="hit"></div>${g.notes.map((_, i) => `<div class="note" data-i="${i}" style="display:none">♪</div>`).join("")}</div>
        <div class="pips">${g.notes.map(() => `<div class="pip" style="width:28px;height:28px"></div>`).join("")}</div>`;
    } else if (g instanceof MemoryGame) {
      inner = `<div class="timer">${bar(1)}</div><div class="memory">${g.cards.map((_, i) => `<button class="mcard" data-choice="${i + 1}"><span class="num">${i + 1}</span><span class="face"></span></button>`).join("")}</div>`;
    } else if (g instanceof OrderGame) {
      inner = `<div class="customer"><span class="who">🙋</span><div class="ticket"></div></div><div class="tray"></div>
        <div class="choices menu">${MENU.map((m, i) => `<button class="choice" data-choice="${i + 1}"><span class="key">${i + 1}</span><span style="font-size:30px">${m}</span></button>`).join("")}</div>
        <div class="pips">${g.orders.map(() => `<div class="pip"></div>`).join("")}</div>`;
    } else if (g instanceof TalkGame) {
      inner = `<div class="talk-q">💬 ${esc(g.question)}</div><div class="choices" style="width:100%">${g.answers
        .map(([a], i) => `<button class="choice" data-choice="${i + 1}"><span class="key">${i + 1}</span>${esc(a)}</button>`)
        .join("")}</div>`;
    }
    this.body.innerHTML = `<div class="mg-help">${esc(g.help)}</div><div class="judge"></div>${inner}`;
    this.body.querySelectorAll<HTMLElement>("[data-tap]").forEach((e) => (e.onpointerdown = () => this.press("space")));
    this.body.querySelectorAll<HTMLElement>("[data-key]").forEach((e) => (e.onpointerdown = () => this.press(e.dataset.key!)));
    this.body.querySelectorAll<HTMLElement>("[data-choice]").forEach((e) => (e.onclick = () => this.press(e.dataset.choice!)));
    if (!(g instanceof TalkGame)) this.judge("준비…", "");
  }

  private judge(text: string, cls: string): void {
    const j = this.body.querySelector(".judge")!;
    j.className = `judge ${cls}`;
    j.textContent = text;
    void (j as HTMLElement).offsetWidth;
  }

  key(k: string): boolean {
    const map: Record<string, string> = { " ": "space", Space: "space", ArrowLeft: "left", ArrowRight: "right", a: "left", d: "right", A: "left", D: "right", "1": "1", "2": "2", "3": "3", "4": "4", "5": "5", "6": "6", "7": "7", "8": "8", Enter: "space" };
    const key = map[k];
    if (!key) return false;
    this.press(key);
    return true;
  }

  press(key: string): void {
    const g = this.game;
    if (this.countdown > 0 && !(g instanceof TalkGame)) return;
    if (g instanceof MashGame) {
      const before = g.count;
      g.press(key);
      if (g.count > before) audio.play("step", 0.6, 0.9 + Math.random() * 0.3);
      const k = this.body.querySelector(`[data-key="${key}"]`);
      k?.classList.add("pressed");
      setTimeout(() => k?.classList.remove("pressed"), 80);
      return;
    }
    if (g instanceof TalkGame || g instanceof OrderGame) audio.play("choose");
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
    g.press(key);
  }

  update(dt: number): void {
    const g = this.game;
    if (this.countdown > 0 && !(g instanceof TalkGame)) {
      const before = Math.ceil(this.countdown / (COUNTDOWN / 3));
      this.countdown -= dt;
      const after = Math.ceil(this.countdown / (COUNTDOWN / 3));
      if (this.countdown <= 0) {
        this.judge("시작!", "GOOD");
        audio.play("ui_ok");
      } else if (after !== before || this.body.querySelector(".judge")!.textContent === "준비…") {
        this.judge(String(after), "");
        audio.play("tap", 0.6);
      }
      return;
    }
    g.update(dt);
    if (g instanceof TimingGame) {
      const zone = this.body.querySelector<HTMLElement>(".zone")!;
      zone.style.left = `${(g.target - TimingGame.ZONE / 2) * 100}%`;
      zone.style.width = `${TimingGame.ZONE * 100}%`;
      this.body.querySelector<HTMLElement>(".needle")!.style.left = `${g.needle * 100}%`;
      if (g.round !== this.lastCount) {
        this.lastCount = g.round;
        const pip = this.body.querySelectorAll(".pip")[g.round - 1];
        pip.className = `pip ${g.last}`;
        pip.textContent = g.last === "PERFECT" ? "★" : g.last === "GOOD" ? "○" : "✕";
        this.judge(g.last!, g.last!);
        audio.play(g.last === "MISS" ? "miss" : "hit", 1, g.last === "PERFECT" ? 1.2 : 1);
      }
    } else if (g instanceof MashGame) {
      this.body.querySelector<HTMLElement>(".runner")!.style.left = `${4 + g.ratio * 76}%`;
      this.body.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / MashGame.DURATION) * 100}%`;
      const keys = this.body.querySelectorAll<HTMLElement>("[data-key]");
      keys.forEach((k) => k.classList.toggle("hot", g.expect === null || g.expect === k.dataset.key));
      if (g.count !== this.lastCount && g.count % 5 === 0) this.judge(`${g.count}걸음!`, "GOOD");
      this.lastCount = g.count;
    } else if (g instanceof RhythmGame) {
      const lane = this.body.querySelector<HTMLElement>(".lane")!;
      const w = lane.clientWidth;
      const pips = this.body.querySelectorAll(".pip");
      this.body.querySelectorAll<HTMLElement>(".note").forEach((n) => {
        const i = Number(n.dataset.i);
        const t = g.notes[i] - g.time; // 판정까지 남은 시간
        n.style.left = `${70 + (t / RhythmGame.LEAD) * (w - 100)}px`;
        n.style.display = t > RhythmGame.LEAD + 0.1 ? "none" : "";
        const j = g.judged[i];
        n.classList.toggle("done", j !== null);
        if (j && !pips[i].className.includes(j)) pips[i].className = `pip ${j}`;
      });
      const judged = g.judged.filter((j) => j !== null).length;
      if (judged !== this.lastCount) {
        this.lastCount = judged;
        if (g.last) {
          this.judge(g.last, g.last);
          audio.play(g.last === "MISS" ? "miss" : "note", 1, g.last === "PERFECT" ? 1.25 : 1);
        }
      }
    } else if (g instanceof MemoryGame) {
      this.body.querySelector<HTMLElement>(".timer .bar > i")!.style.width = `${(g.remaining / MemoryGame.TIME) * 100}%`;
      this.body.querySelectorAll<HTMLElement>(".mcard").forEach((c, i) => {
        const up = g.isFaceUp(i);
        c.classList.toggle("up", up);
        c.classList.toggle("ok", g.matched[i]);
        c.querySelector(".face")!.textContent = up ? g.cards[i] : "";
      });
    } else if (g instanceof OrderGame) {
      const ticket = this.body.querySelector<HTMLElement>(".ticket")!;
      const tray = this.body.querySelector<HTMLElement>(".tray")!;
      const key = `${g.customer}:${g.showing > 0}:${g.input.length}:${g.pause > 0}`;
      if (key !== this.lastOrder) {
        this.lastOrder = key;
        const who = ["🙋", "🙋‍♂️", "🧑‍💼"][Math.min(g.customer, 2)];
        this.body.querySelector(".who")!.textContent = who;
        ticket.textContent = g.showing > 0 ? `"${g.order.map((x) => MENU[x]).join(" ")} 주세요!"` : g.pause > 0 ? (g.results[g.results.length - 1] ? "완벽해요! 😊" : "어… 이거 아닌데 😅") : "주문을 기억해서 담아 주세요…";
        tray.innerHTML = g.input.map((x, i) => `<span class="${g.pause > 0 ? (g.order[i] === x ? "good" : "bad") : ""}">${MENU[x]}</span>`).join("") + (g.pause > 0 || g.showing > 0 ? "" : `<span class="slot">${"＿ ".repeat(Math.max(0, g.order.length - g.input.length))}</span>`);
        this.body.querySelectorAll(".pip").forEach((p, i) => {
          if (i < g.results.length) p.className = `pip ${g.results[i] ? "PERFECT" : "MISS"}`;
        });
        if (g.pause > 0) {
          const ok = g.results[g.results.length - 1];
          this.judge(ok ? "PERFECT" : "MISS", ok ? "PERFECT" : "MISS");
          audio.play(ok ? "hit" : "miss");
        }
      }
    }
    if (g.done && !this.finished) {
      this.finished = true;
      if (g instanceof TalkGame && g.chosen !== null) {
        const score = g.answers[g.chosen][1];
        this.body.querySelectorAll<HTMLButtonElement>(".choice").forEach((b, i) => {
          b.disabled = true;
          if (i === g.chosen) b.style.background = score === 2 ? "#b2f2bb" : score === 1 ? "#fff3bf" : "#ffc9c9";
        });
      }
      setTimeout(() => {
        this.el.remove();
        this.onDone(g.grade);
      }, g instanceof TalkGame ? 700 : 450);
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
