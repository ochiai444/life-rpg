// HUD (프로필·스탯·시계·코인·퀘스트)와 월드 라벨(장소 표시·말풍선·떠오르는 숫자)
import * as THREE from "three";
import type { Engine } from "../world/engine";
import type { Station } from "../world/scenes";
import type { SaveData } from "../core/save";
import * as R from "../core/rules";
import { DISTRICTS, WEATHER, WORLD_BOUNDS, districtAt, type Weather } from "../core/extras";
import { $, bar, coinIcon, esc } from "./dom";

const DIAL: Record<R.Slot, number> = { 아침: 200, 오후: 320, 저녁: 80 };

export class Hud {
  root = document.getElementById("hud")!;
  minimap = false;
  private drawn = false;
  constructor(private actions: { open: (what: string) => void; goTo: (x: number, z: number) => void }) {}

  show(on: boolean): void {
    this.root.hidden = !on;
  }

  render(save: SaveData, weather: Weather, place: string): void {
    const c = save.character!;
    const stage = R.stageOf(c);
    const [xpIn, xpMax] = R.xpProgress(c.xp);
    const quests = save.quests.list;
    const doneCount = quests.filter((q) => q.progress >= q.goal).length;
    const w = WEATHER[weather];
    const maxStat = Math.max(100, ...R.STAT_KEYS.map((k) => c.stats[k]));
    const fatigueWarn = c.fatigue >= R.TIRED_FATIGUE;
    const isUni = stage.key === "university";
    // 들어오는 애니메이션은 처음 한 번만 (다시 그릴 때마다 패널이 튀어나오지 않게)
    this.root.classList.toggle("hud-static", this.drawn);
    this.drawn = true;
    this.root.innerHTML = `
      <div class="leftcol">
      <div class="pcard panel">
        <div class="pcard-top">
          <div class="ovr"><b>${R.overall(c)}</b><small>OVR</small></div>
          <div class="pinfo">
            <div class="pname">${esc(c.name)}</div>
            <div class="ptitle">${stage.icon} ${esc(R.stageTitle(c))}, ${R.age(c)}살</div>
            <div class="xpbar"><span class="lv">Lv.${R.level(c)}</span>${bar(xpIn / xpMax)}<span>${xpIn}/${xpMax}</span></div>
          </div>
        </div>
        <div class="stats">
          ${R.STAT_KEYS.map((k) => `<div class="stat ${k}" data-stat="${k}"><span class="sn">${R.STAT_NAMES[k]}</span>${bar(c.stats[k] / maxStat)}<span class="num">${c.stats[k]}</span></div>`).join("")}
          <div class="stat fatigue ${fatigueWarn ? "warn" : ""}" data-stat="fatigue"><span class="sn">피로</span>${bar(c.fatigue / R.FATIGUE_MAX)}<span class="num">${c.fatigue}</span></div>
        </div>
      </div>
      <div class="goal">🎯 <b>${esc(R.goalText(c))}</b></div>
      </div>
      <div class="rightcol">
      <div class="clock panel">
        <div class="dial"><i style="transform:rotate(${DIAL[R.slot(c)]}deg)"></i></div>
        <div><div class="day">DAY ${String(R.day(c)).padStart(2, "0")}</div><div class="slot">${isUni ? "대학 생활" : R.slot(c)} · ${esc(place)}</div></div>
        <div class="weather" title="${esc(w.name)}: ${esc(w.text)}">${w.icon}</div>
      </div>
      <div class="topright">
        <div class="coins panel">${coinIcon}<span id="coin-num">${save.coins}</span></div>
        <div class="icon-btns">
          <button class="icon-btn" data-open="bag" title="가방 (B)">🎒<small>B</small></button>
          <button class="icon-btn" data-open="collection" title="도감 (C)">📖<small>C</small></button>
          <button class="icon-btn" data-open="diary" title="일기 (L)">📔<small>L</small></button>
          <button class="icon-btn" data-open="help" title="조작법 (H)">❔<small>H</small></button>
          <button class="icon-btn" data-open="mute" title="소리 (M)">${save.settings.muted ? "🔇" : "🔊"}<small>M</small></button>
          <button class="icon-btn" data-open="menu" title="메뉴 (Esc)">⚙️<small>Esc</small></button>
        </div>
      </div>
      <div class="quests panel">
        <h3>📜 오늘의 퀘스트 <small>${doneCount}/${quests.length}</small></h3>
        ${quests.map((q) => `<div class="quest ${q.progress >= q.goal ? "done" : ""}"><div class="chk">${q.progress >= q.goal ? "✔" : ""}</div><span>${esc(q.text)}</span><span class="prog">${Math.min(q.progress, q.goal)}/${q.goal}</span></div>`).join("")}
        ${save.luck ? `<div class="quest"><div class="chk">🍀</div><span>행운 부적 발동 대기 중</span><span></span></div>` : ""}
      </div>
      </div>
      ${this.minimap ? `<div class="minimap panel"><canvas width="420" height="344"></canvas><div class="mm-title"></div></div>` : ""}
      <div class="controls">
        <span><span class="key">WASD</span> 이동</span><span><span class="key">Shift</span> 달리기</span>
        <span><span class="key">Space</span> 상호작용·점프</span><span><span class="key">Q</span> 인사</span><span><span class="key">드래그</span> 카메라</span>
      </div>`;
    this.root.querySelectorAll<HTMLButtonElement>("[data-open]").forEach((b) => (b.onclick = () => this.actions.open(b.dataset.open!)));
    const mm = this.root.querySelector<HTMLCanvasElement>(".minimap canvas");
    if (mm)
      mm.onclick = (e) => {
        const r = mm.getBoundingClientRect();
        const [x0, z0, x1, z1] = WORLD_BOUNDS;
        this.actions.goTo(x0 + ((e.clientX - r.left) / r.width) * (x1 - x0), z0 + ((e.clientY - r.top) / r.height) * (z1 - z0));
      };
    if (mm && this.lastMap) this.drawMinimap(...this.lastMap);
  }

  /** 미니맵: 구역 색, 장소 아이콘, 사람 점, 내 위치 화살표 */
  private lastMap: Parameters<Hud["drawMinimap"]> | null = null;
  drawMinimap(player: { x: number; z: number; rot: number }, icons: { x: number; z: number; icon: string }[], dots: { x: number; z: number }[]): void {
    this.lastMap = [player, icons, dots];
    const canvas = this.root.querySelector<HTMLCanvasElement>(".minimap canvas");
    if (!canvas) return;
    const g = canvas.getContext("2d")!;
    const [x0, z0, x1, z1] = WORLD_BOUNDS;
    const sx = canvas.width / (x1 - x0);
    const sz = canvas.height / (z1 - z0);
    const px = (x: number) => (x - x0) * sx;
    const pz = (z: number) => (z - z0) * sz;
    // 어두운 지도: 구역은 살짝 색만, 테두리는 얇은 선
    g.fillStyle = "#171b22";
    g.fillRect(0, 0, canvas.width, canvas.height);
    for (const d of DISTRICTS) {
      const [a, b, c, e] = d.rect;
      g.fillStyle = d.color;
      g.globalAlpha = 0.16;
      g.fillRect(px(a) + 3, pz(b) + 3, (c - a) * sx - 6, (e - b) * sz - 6);
      g.globalAlpha = 0.5;
      g.strokeStyle = d.color;
      g.lineWidth = 2;
      g.strokeRect(px(a) + 3, pz(b) + 3, (c - a) * sx - 6, (e - b) * sz - 6);
      g.globalAlpha = 1;
    }
    g.fillStyle = "#2f74ff";
    g.beginPath();
    g.ellipse(px(-44), pz(14), 7 * sx, 5 * sz, 0, 0, Math.PI * 2);
    g.arc(px(0), pz(4), 3 * sx, 0, Math.PI * 2);
    g.fill();
    g.font = "22px 'Segoe UI Emoji','Apple Color Emoji',sans-serif";
    g.textAlign = "center";
    g.textBaseline = "middle";
    for (const i of icons) g.fillText(i.icon, px(i.x), pz(i.z));
    g.fillStyle = "#a9adb4";
    for (const d of dots) {
      g.beginPath();
      g.arc(px(d.x), pz(d.z), 4, 0, Math.PI * 2);
      g.fill();
    }
    // 내 위치
    g.save();
    g.translate(px(player.x), pz(player.z));
    g.rotate(-player.rot + Math.PI);
    g.fillStyle = "#ff6b1a";
    g.strokeStyle = "#0b0d11";
    g.lineWidth = 3;
    g.beginPath();
    g.moveTo(0, -14);
    g.lineTo(10, 10);
    g.lineTo(0, 5);
    g.lineTo(-10, 10);
    g.closePath();
    g.fill();
    g.stroke();
    g.restore();
    const here = districtAt(player.x, player.z);
    const title = this.root.querySelector(".minimap .mm-title");
    if (title) title.textContent = here ? `${here.icon} ${here.name}` : "🗺️ 동네";
  }

  bump(what: string): void {
    const el = what === "coins" ? $(".coins", this.root) : $(`[data-stat="${what}"]`, this.root);
    if (!el) return;
    el.classList.remove("bump");
    void el.offsetWidth;
    el.classList.add("bump");
  }
}

interface Marker {
  station: Station;
  el: HTMLElement;
}

export class Labels {
  root = document.getElementById("labels")!;
  private markers: Marker[] = [];
  private prompt: HTMLElement | null = null;
  private floats: { el: HTMLElement; pos: THREE.Vector3; born: number }[] = [];
  private says: { el: HTMLElement; target: () => THREE.Vector3; until: number }[] = [];

  constructor(private engine: Engine, private onClick: (s: Station) => void) {}

  setStations(stations: Station[], extra: (s: Station) => string = () => ""): void {
    this.clear();
    for (const s of stations) {
      const el = document.createElement("div");
      el.className = "marker far";
      el.innerHTML = `<div class="bubble">${s.icon} ${esc(s.label)} ${extra(s)}</div><div class="pin">${s.icon}</div>`;
      el.style.pointerEvents = "auto";
      el.style.cursor = "pointer";
      el.onclick = (e) => {
        e.stopPropagation();
        this.onClick(s);
      };
      this.root.appendChild(el);
      this.markers.push({ station: s, el });
    }
  }
  refreshExtra(extra: (s: Station) => string): void {
    for (const m of this.markers) {
      const b = m.el.querySelector(".bubble");
      if (b) b.innerHTML = `${m.station.icon} ${esc(m.station.label)} ${extra(m.station)}`;
    }
  }
  clear(): void {
    this.markers.forEach((m) => m.el.remove());
    this.markers = [];
    this.setPrompt(null);
    this.says.forEach((s) => s.el.remove());
    this.says = [];
  }
  hideAll(hidden: boolean): void {
    this.root.style.visibility = hidden ? "hidden" : "visible";
  }

  setPrompt(text: string | null, at?: THREE.Vector3): void {
    if (!text) {
      this.prompt?.remove();
      this.prompt = null;
      return;
    }
    if (!this.prompt) {
      this.prompt = document.createElement("div");
      this.prompt.className = "prompt";
      this.root.appendChild(this.prompt);
    }
    if (this.prompt.dataset.text !== text) {
      this.prompt.dataset.text = text;
      this.prompt.innerHTML = `<span class="key">Space</span>${esc(text)}`;
    }
    if (at) this.place(this.prompt, at);
  }

  float(text: string, pos: THREE.Vector3, tone = "", delay = 0): void {
    setTimeout(() => {
      const el = document.createElement("div");
      el.className = `float ${tone}`;
      el.textContent = text;
      this.root.appendChild(el);
      const f = { el, pos: pos.clone(), born: performance.now() };
      this.floats.push(f);
      this.place(el, f.pos);
      setTimeout(() => {
        el.remove();
        this.floats = this.floats.filter((x) => x !== f);
      }, 1500);
    }, delay);
  }

  say(text: string, target: () => THREE.Vector3, seconds = 2.4): void {
    const el = document.createElement("div");
    el.className = "say";
    el.textContent = text;
    this.root.appendChild(el);
    this.says.push({ el, target, until: performance.now() + seconds * 1000 });
    this.place(el, target());
  }

  private place(el: HTMLElement, p: THREE.Vector3): boolean {
    const s = this.engine.toScreen(p);
    if (!s) {
      el.style.display = "none";
      return false;
    }
    el.style.display = "";
    el.style.left = `${s.x}px`;
    el.style.top = `${s.y}px`;
    return true;
  }

  update(player: THREE.Vector3 | null, nearKey: Station | null): void {
    for (const m of this.markers) {
      const p = m.station.pos.clone();
      p.y = m.station.markerY;
      this.place(m.el, p);
      const d = player ? Math.hypot(player.x - m.station.pos.x, player.z - m.station.pos.z) : 99;
      m.el.classList.toggle("far", d > 9 && nearKey !== m.station);
      m.el.classList.toggle("near", nearKey === m.station);
    }
    for (const f of this.floats) this.place(f.el, f.pos);
    const now = performance.now();
    this.says = this.says.filter((s) => {
      if (now > s.until) {
        s.el.remove();
        return false;
      }
      this.place(s.el, s.target());
      return true;
    });
  }
}
