// 화면들: 타이틀 · 캐릭터 만들기 · 이야기 카드 · 친구 대화 · 상점 · 가방 · 도감 · 일기 · 도움말 · 메뉴 · 성적 관리
import type { Game } from "../game";
import * as R from "../core/rules";
import * as X from "../core/extras";
import { MAX_CREDITS, normalize, parseCredits, parseNumber, type Course } from "../core/save";
import { LOOKS } from "../world/assets";
import { audio, type Sfx } from "../audio";
import { $, coinIcon, esc, hearts, html, toast } from "./dom";

const overlay = () => document.getElementById("overlay")!;

export function closeAll(): void {
  overlay().innerHTML = "";
}

/** 키보드로 고를 수 있는 버튼 목록 ([data-nav]) */
function navKeys(root: HTMLElement, key: string, onEsc?: () => void): boolean {
  const items = [...root.querySelectorAll<HTMLButtonElement>("[data-nav]:not(:disabled)")];
  const i = items.findIndex((b) => b.classList.contains("focus"));
  if (key === "Escape" && onEsc) {
    onEsc();
    return true;
  }
  if (!items.length) return false;
  const move = (d: number) => {
    items.forEach((b) => b.classList.remove("focus"));
    const n = (i + d + items.length) % items.length;
    items[n].classList.add("focus");
    items[n].scrollIntoView({ block: "nearest" });
    audio.play("ui_move", 0.5);
  };
  if (key === "ArrowDown" || key === "ArrowRight" || key === "s" || key === "d") move(i < 0 ? 1 : 1);
  else if (key === "ArrowUp" || key === "ArrowLeft" || key === "w" || key === "a") move(i < 0 ? 0 : -1);
  else if (key === "Enter" || key === " ") {
    (i >= 0 ? items[i] : items[0]).click();
  } else if (/^[1-9]$/.test(key) && root.querySelector(`[data-num="${key}"]`)) {
    root.querySelector<HTMLButtonElement>(`[data-num="${key}"]`)!.click();
  } else return false;
  return true;
}

interface ModalOpts {
  title: string;
  tone?: "" | "pink" | "mint" | "sky";
  body: string;
  cls?: string;
  onClose?: () => void;
}
/** 게임 위에 뜨는 창. 닫으면 다시 플레이 */
function modal(game: Game, o: ModalOpts): { el: HTMLElement; body: HTMLElement; close: () => void } {
  const el = html(`<div class="dim"><div class="modal panel ${o.cls ?? ""}">
    <div class="modal-head ${o.tone ?? ""}">${o.title}<button class="x" title="닫기 (Esc)">✕</button></div>
    <div class="modal-body">${o.body}</div></div></div>`);
  const prevMode = game.mode;
  game.mode = "modal";
  const close = () => {
    el.remove();
    game.modalKey = null;
    game.mode = prevMode === "modal" ? "play" : prevMode;
    audio.play("ui_back", 0.6);
    o.onClose?.();
  };
  el.querySelector<HTMLButtonElement>(".x")!.onclick = close;
  el.addEventListener("pointerdown", (e) => {
    if (e.target === el) close();
  });
  game.modalKey = (k) => navKeys(el, k, close);
  overlay().appendChild(el);
  return { el, body: el.querySelector(".modal-body")!, close };
}

// ---------------- 타이틀 ----------------
export function titleScreen(game: Game): void {
  closeAll();
  const has = !!game.save.character;
  const c = game.save.character;
  const el = html(`<div class="screen title-screen">
    <div class="logo"><span>LIFE</span><b>RPG</b></div>
    <div class="league">NIGHT LEAGUE</div>
    <div class="subtitle">아기부터 대학생까지, 나만의 성장 이야기</div>
    <div class="title-menu">
      ${has ? `<button class="btn mint big" data-nav data-act="continue">▶ 이어하기<div style="font-size:15px">${esc(c!.name)} · ${esc(R.stageTitle(c!))} · ${R.day(c!)}일차</div></button>` : ""}
      <button class="btn ${has ? "" : "pink big"}" data-nav data-act="new">✨ 새로 시작하기</button>
      <button class="btn plain" data-nav data-act="collection">📖 엔딩·업적 도감</button>
      <button class="btn plain" data-nav data-act="help">❔ 조작법</button>
    </div>
    <div class="title-foot">마우스 클릭 · 키보드로 플레이 · 저장은 이 브라우저에 자동으로 돼요 · <a href="https://github.com/ochiai444/life-rpg" target="_blank" rel="noopener">GitHub</a></div>
  </div>`);
  overlay().appendChild(el);
  el.querySelector<HTMLElement>("[data-nav]")!.classList.add("focus");
  const act = (a: string) => {
    audio.unlock();
    audio.play("ui_ok");
    if (a === "continue") {
      game.modalKey = null;
      void game.enterPlay();
    } else if (a === "new") {
      if (has && !confirm("지금 키우던 캐릭터는 사라져요. (업적·엔딩 도감은 남아요)\n새로 시작할까요?")) return;
      game.modalKey = null;
      el.remove();
      void game.startCreate();
    } else if (a === "collection") collectionView(game, () => titleScreen(game));
    else if (a === "help") helpView(game, () => titleScreen(game));
  };
  el.querySelectorAll<HTMLButtonElement>("[data-act]").forEach((b) => (b.onclick = () => act(b.dataset.act!)));
  game.modalKey = (k) => navKeys(el, k);
}

// ---------------- 캐릭터 만들기 ----------------
export function createScreen(game: Game): void {
  closeAll();
  let idx = Math.max(0, LOOKS.indexOf(game.save.look));
  const el = html(`<div class="screen create">
    <div class="panel">
      <h2>👶 새 친구의 이름과 모습을 정해 주세요</h2>
      <div class="look-row"><button class="btn small" data-d="-1">◀</button><span id="look-name">모습 1 / ${LOOKS.length}</span><button class="btn small" data-d="1">▶</button></div>
      <input class="name-input" maxlength="12" placeholder="이름 (최대 12자)" value="" />
      <div style="display:flex;gap:10px"><button class="btn plain" data-back>← 뒤로</button><button class="btn pink big" data-go>태어나기! ✨</button></div>
      <div style="font-size:14px;color:var(--ink-soft)">◀ ▶ 또는 ←→ 키로 모습을 고르고 Enter로 시작</div>
    </div></div>`);
  overlay().appendChild(el);
  const input = el.querySelector<HTMLInputElement>("input")!;
  const label = $("#look-name", el);
  const change = (d: number) => {
    idx = (idx + d + LOOKS.length) % LOOKS.length;
    label.textContent = `모습 ${idx + 1} / ${LOOKS.length}`;
    audio.play("ui_move");
    void game.setLook(LOOKS[idx]);
  };
  void game.setLook(LOOKS[idx]);
  el.querySelectorAll<HTMLButtonElement>("[data-d]").forEach((b) => (b.onclick = () => change(Number(b.dataset.d))));
  const go = () => {
    const name = input.value.trim() || "모험가";
    audio.play("jingle_stage");
    game.modalKey = null;
    el.remove();
    void game.beginNewGame(name.slice(0, 12), LOOKS[idx]);
  };
  el.querySelector<HTMLButtonElement>("[data-go]")!.onclick = go;
  el.querySelector<HTMLButtonElement>("[data-back]")!.onclick = () => {
    game.modalKey = null;
    void game.showTitle();
  };
  game.modalKey = (k) => {
    if (document.activeElement === input && k !== "Enter") return false;
    if (k === "ArrowLeft") change(-1);
    else if (k === "ArrowRight") change(1);
    else if (k === "Enter") go();
    else return false;
    return true;
  };
  setTimeout(() => input.focus(), 300);
}

// ---------------- 이야기 카드 ----------------
export interface Story {
  emblem: string;
  title: string;
  text: string;
  tone?: "" | "pink" | "mint" | "sky";
  jingle?: Sfx;
  confetti?: boolean;
  big?: boolean;
}
export function storyCard(game: Game, s: Story, then?: () => void): void {
  const prev = game.mode;
  game.mode = "modal";
  const el = html(`<div class="dim"><div class="modal panel story" style="overflow:hidden">
    ${s.big || s.confetti ? `<div class="rays"></div>` : ""}
    <div class="modal-head ${s.tone ?? ""}" style="justify-content:center">${s.big ? "✨ 엔딩 ✨" : "📣 소식"}</div>
    <div class="modal-body"><div class="emblem">${s.emblem}</div><h2>${esc(s.title)}</h2><p>${esc(s.text)}</p>
    <button class="btn pink" data-nav>계속하기 ▶</button></div></div></div>`);
  overlay().appendChild(el);
  if (s.jingle) audio.play(s.jingle);
  if (s.confetti && game.player) game.engine.fx.confetti(game.player.root.position.clone().setY(2.5), 80);
  const btn = el.querySelector<HTMLButtonElement>("button")!;
  btn.classList.add("focus");
  const opened = performance.now();
  btn.onclick = () => {
    if (performance.now() - opened < 350) return; // 연타로 넘어가지 않게
    el.remove();
    game.modalKey = null;
    audio.play("ui_ok", 0.6);
    game.mode = prev === "modal" || prev === "busy" ? "play" : prev;
    then?.();
  };
  game.modalKey = (k) => navKeys(el, k);
}
export function storyQueue(game: Game, cards: Story[], then: () => void): void {
  const [first, ...rest] = cards;
  if (!first) return then();
  storyCard(game, first, () => storyQueue(game, rest, then));
}

// ---------------- 친구 · 동네 사람과 대화 ----------------
export function friendDialog(game: Game, npcId: string): void {
  const stage = game.world!.stage;
  const info = game.npcInfo(npcId);
  // 단계 친구에게서만 사회성 행동(미니게임)을 할 수 있다
  const action = npcId === "stage" ? R.STAGES.find((s) => s.key === stage)!.actions.find((a) => a.key === "social") : undefined;
  const prev = game.mode;
  game.mode = "modal";
  const el = html(`<div class="dialog-wrap"><div class="dialog panel"><div class="who">${esc(info.name)}</div>
    <div class="face">${info.face}</div><div><div class="line"></div><div class="hb"></div><div class="choices"></div></div></div></div>`);
  overlay().appendChild(el);
  const line = $(".line", el);
  let pending: X.ResidentStory[] = [];
  const close = () => {
    el.remove();
    game.modalKey = null;
    game.mode = prev === "modal" ? "play" : "play";
    // 하트로 열린 이야기는 대화를 마친 뒤 카드로 보여 준다
    if (pending.length) {
      const cards = pending.map((st) => ({ emblem: info.face, title: `${info.name}: ${st.title}`, text: `${st.text}\n\n🪙 +${st.coins} 코인 · 📖 이야기 수집`, tone: "mint" as const, jingle: "jingle_achievement" as Sfx, confetti: true }));
      pending = [];
      storyQueue(game, cards, () => game.refresh());
    }
  };
  const render = (text: string) => {
    const h = game.save.hearts[info.key] ?? 0;
    typeLine(line, text);
    $(".hb", el).innerHTML = hearts(h);
    const talked = game.save.talkedDay[info.key] === R.day(game.c);
    const gifts = game.save.inventory.gift ?? 0;
    const next = info.resident ? X.STORY_HEARTS.find((x) => x > h) : undefined;
    const choices: [string, string, string, boolean][] = [
      ["talk", "💬 이야기하기", talked ? "오늘은 이미 하트를 받았어요" : `하트 +1${next ? ` · ${next}개면 숨은 이야기` : ""}`, true],
      ["gift", "🎁 선물 주기", `가진 선물 ${gifts}개 · 하트 +${X.GIFT_HEARTS}`, gifts > 0],
    ];
    if (action) choices.push(["play", `🎮 ${action.name}`, `사회성 행동 · ${R.slot(game.c)} 1턴`, true]);
    choices.push(["bye", "👋 다음에 봐요!", "", true]);
    $(".choices", el).innerHTML = choices
      .map(([k, label, sub, ok], i) => `<button class="choice" data-nav data-num="${i + 1}" data-k="${k}" ${ok ? "" : "disabled"}><span class="key">${i + 1}</span>${label}<span class="sub">${esc(sub)}</span></button>`)
      .join("");
    el.querySelectorAll<HTMLButtonElement>("[data-k]").forEach((b) => (b.onclick = () => pick(b.dataset.k!)));
  };
  const pick = (k: string) => {
    audio.play("choose");
    if (k === "talk") {
      const r = game.friendTalk(npcId);
      let text = r.line;
      if (r.gained) text += `  (❤ +${r.gained})`;
      if (r.reward) {
        text += `\n고마워! 이거 받아! 🪙 +${r.reward}`;
        audio.play("jingle_achievement");
      }
      if (r.stories.length) text += `\n…있잖아, 너한테만 해 줄 이야기가 있어. 📖`;
      pending.push(...r.stories);
      render(text);
    } else if (k === "gift") {
      const r = game.giveGift(npcId);
      pending.push(...r.stories);
      render(`와, 나한테 주는 거야? 정말 고마워! 💝${r.reward ? `\n보답으로 이거 받아! 🪙 +${r.reward}` : ""}${r.stories.length ? "\n…너한테만 해 줄 이야기가 있어. 📖" : ""}`);
    } else if (k === "play") {
      el.remove();
      game.modalKey = null;
      game.mode = "play";
      game.doAction("social");
    } else close();
  };
  render(info.line(game.save.hearts[info.key] ?? 0));
  game.modalKey = (key) => navKeys(el, key, close);
}

// ---------------- 퀘스트 게시판 ----------------
export function questBoard(game: Game): void {
  const s = game.save;
  const quests = s.quests.list;
  const residents = X.RESIDENTS.map((r) => {
    const h = s.hearts[r.id] ?? 0;
    return `<div class="card"><div class="big">${r.face}</div><div class="nm">${esc(r.name)}</div>${hearts(h)}<div class="ds">${X.DISTRICTS.find((d) => d.key === r.district)!.icon} ${esc(X.DISTRICTS.find((d) => d.key === r.district)!.name)}</div></div>`;
  }).join("");
  modal(game, {
    title: "📜 동네 게시판",
    tone: "mint",
    body: `<h3 style="margin-bottom:8px">오늘의 퀘스트 (${R.day(game.c)}일차)</h3>
      ${quests.map((q) => `<div class="quest ${q.progress >= q.goal ? "done" : ""}" style="font-size:18px"><div class="chk">${q.progress >= q.goal ? "✔" : ""}</div><span>${esc(q.text)}</span><span class="prog">${Math.min(q.progress, q.goal)}/${q.goal} · 🪙${q.reward}</span></div>`).join("")}
      <p style="color:var(--ink-soft);margin:6px 0 14px">셋 다 깨면 보너스 🪙${X.ALL_QUESTS_BONUS}!</p>
      <h3 style="margin-bottom:8px">🗺️ 동네 구역 <small style="color:var(--ink-soft)">${s.visited.length}/${X.DISTRICTS.length} 방문</small></h3>
      <div class="grid" style="grid-template-columns:repeat(auto-fill,minmax(130px,1fr));margin-bottom:14px">${X.DISTRICTS.map((d) => `<div class="card ${s.visited.includes(d.key) ? "" : "locked"}"><div class="big">${d.icon}</div><div class="nm">${esc(d.name)}</div></div>`).join("")}</div>
      <h3 style="margin-bottom:8px">🏘️ 동네 사람들 <small style="color:var(--ink-soft)">하트 5·10개에 숨은 이야기</small></h3>
      <div class="grid">${residents}</div>`,
  });
}

function typeLine(el: HTMLElement, text: string): void {
  el.textContent = "";
  let i = 0;
  const id = window.setInterval(() => {
    el.textContent = text.slice(0, ++i);
    if (i % 3 === 0) audio.play("tap", 0.15, 1.6);
    if (i >= text.length) window.clearInterval(id);
  }, 22);
  el.style.whiteSpace = "pre-line";
}

// ---------------- 상점 ----------------
export function shopPanel(game: Game): void {
  const m = modal(game, { title: `🛒 ${esc(game.world!.stations.find((s) => s.key === "shop")?.label ?? "상점")}`, tone: "pink", body: "" });
  const render = () => {
    m.body.innerHTML = `<div style="display:flex;justify-content:space-between;margin-bottom:12px;font-size:19px"><span>어서 오세요! 무엇을 드릴까요?</span><span class="coins" style="display:flex;gap:6px;align-items:center">${coinIcon}${game.save.coins}</span></div>
      <div class="grid">${X.SHOP_ITEMS.map((it) => {
        const owned = it.kind === "wearable" && game.save.owned.includes(it.key);
        const count = game.save.inventory[it.key] ?? 0;
        return `<div class="card">${count ? `<span class="count">×${count}</span>` : ""}<div class="big">${it.icon}</div><div class="nm">${esc(it.name)}</div><div class="ds">${esc(it.text)}</div>
          <div class="price">${coinIcon}${it.price}</div>
          <button class="btn small ${owned ? "plain" : "mint"}" data-nav data-buy="${it.key}" ${owned || game.save.coins < it.price ? "disabled" : ""}>${owned ? "보유 중" : "사기"}</button></div>`;
      }).join("")}</div><div class="err" style="margin-top:8px"></div>`;
    m.body.querySelectorAll<HTMLButtonElement>("[data-buy]").forEach(
      (b) =>
        (b.onclick = () => {
          const err = game.buy(b.dataset.buy!);
          render();
          const item = X.ITEMS_BY_KEY[b.dataset.buy!];
          if (err) $(".err", m.body).textContent = err;
          else toast(item.icon, "구매 완료!", `${item.name}${item.kind === "wearable" ? " — 가방(B)에서 착용하세요" : ""}`, "pink");
        }),
    );
  };
  render();
}

// ---------------- 가방 ----------------
export function bagPanel(game: Game): void {
  const m = modal(game, { title: "🎒 가방", tone: "mint", body: "" });
  const render = (msg = "") => {
    const consumables = X.SHOP_ITEMS.filter((i) => i.kind === "consumable");
    const wearables = X.SHOP_ITEMS.filter((i) => i.kind === "wearable" && game.save.owned.includes(i.key));
    m.body.innerHTML = `<h3 style="margin-bottom:8px">🧺 소지품</h3><div class="grid">${consumables
      .map((it) => {
        const n = game.save.inventory[it.key] ?? 0;
        return `<div class="card ${n ? "" : "locked"}"><span class="count">×${n}</span><div class="big">${it.icon}</div><div class="nm">${esc(it.name)}</div><div class="ds">${esc(it.text)}</div>
          ${it.key === "gift" ? `<button class="btn small plain" disabled>친구에게 주기</button>` : `<button class="btn small mint" data-nav data-use="${it.key}" ${n ? "" : "disabled"}>사용</button>`}</div>`;
      })
      .join("")}</div>
      <h3 style="margin:16px 0 8px">👒 꾸미기</h3>${
        wearables.length
          ? `<div class="grid">${wearables
              .map((it) => {
                const on = game.save.equipped === it.key;
                return `<div class="card ${on ? "equipped" : ""}"><div class="big">${it.icon}</div><div class="nm">${esc(it.name)}</div><button class="btn small ${on ? "plain" : "pink"}" data-nav data-equip="${on ? "" : it.key}">${on ? "벗기" : "쓰기"}</button></div>`;
              })
              .join("")}</div>`
          : `<p style="color:var(--ink-soft)">아직 꾸밀 아이템이 없어요. 상점에서 모자를 사 보세요!</p>`
      }
      <div class="err" style="margin-top:10px;color:var(--mint)">${esc(msg)}</div>`;
    m.body.querySelectorAll<HTMLButtonElement>("[data-use]").forEach((b) => (b.onclick = () => render(game.useItem(b.dataset.use!))));
    m.body.querySelectorAll<HTMLButtonElement>("[data-equip]").forEach(
      (b) =>
        (b.onclick = () => {
          game.equip(b.dataset.equip || null);
          render();
        }),
    );
  };
  render();
}

// ---------------- 도감 ----------------
function collectionBody(game: Game, tab: "endings" | "achievements"): string {
  const s = game.save;
  const tabs = `<div class="tabs"><button class="tab ${tab === "endings" ? "on" : ""}" data-tab="endings">🎬 엔딩 ${Object.keys(s.endings).length}/${R.ENDINGS.length}</button><button class="tab ${tab === "achievements" ? "on" : ""}" data-tab="achievements">🏅 업적 ${Object.keys(s.achievements).length}/${R.ACHIEVEMENTS.length}</button></div>`;
  if (tab === "endings") {
    return `${tabs}<div class="grid">${R.ENDINGS.map((e) => {
      const got = s.endings[e.key];
      return `<div class="card ${got ? "" : "locked"}"><div class="big">${got ? e.icon : "❓"}</div><div class="nm">${got ? esc(e.title) : "???"}</div><div class="ds">${got ? esc(e.description) : "아직 보지 못한 엔딩"}</div></div>`;
    }).join("")}</div>`;
  }
  return `${tabs}<div class="grid">${R.ACHIEVEMENTS.map((a) => {
    const got = s.achievements[a.key];
    return `<div class="card ${got ? "" : "locked"}"><div class="big">${got ? "🏅" : "🔒"}</div><div class="nm">${esc(a.title)}</div><div class="ds">${esc(a.description)}${got ? `<br>📅 ${esc(got)}` : ""}</div></div>`;
  }).join("")}</div>`;
}
export function collectionPanel(game: Game): void {
  const m = modal(game, { title: "📖 도감", tone: "sky", body: "" });
  const render = (tab: "endings" | "achievements") => {
    m.body.innerHTML = collectionBody(game, tab);
    m.body.querySelectorAll<HTMLButtonElement>("[data-tab]").forEach((b) => (b.onclick = () => render(b.dataset.tab as "endings")));
  };
  render("endings");
}
function collectionView(game: Game, back: () => void): void {
  closeAll();
  const el = html(`<div class="dim"><div class="modal panel"><div class="modal-head sky">📖 도감<button class="x">✕</button></div><div class="modal-body"></div></div></div>`);
  overlay().appendChild(el);
  const body = $(".modal-body", el);
  const render = (tab: "endings" | "achievements") => {
    body.innerHTML = collectionBody(game, tab);
    body.querySelectorAll<HTMLButtonElement>("[data-tab]").forEach((b) => (b.onclick = () => render(b.dataset.tab as "endings")));
  };
  render("endings");
  const close = () => {
    el.remove();
    back();
  };
  $(".x", el).onclick = close;
  game.modalKey = (k) => (k === "Escape" ? (close(), true) : false);
}

// ---------------- 일기 ----------------
export function diaryPanel(game: Game): void {
  const entries = [...game.save.diary].reverse();
  modal(game, {
    title: "📔 성장 일기",
    body: entries.length
      ? `<div class="diary-list">${entries
          .slice(0, 150)
          .map((d) => `<div class="entry"><small>${d.day}일차 ${esc(d.slot)}</small>${esc(d.text)}</div>`)
          .join("")}</div>`
      : `<p>아직 쓴 일기가 없어요.</p>`,
  });
}

// ---------------- 도움말 ----------------
const HELP = `<div class="help-list">
  <span class="key">W A S D</span><span>걷기 (방향키도 돼요) · <span class="key">Shift</span> 누르고 있으면 달리기</span>
  <span class="key">마우스 클릭</span><span>누른 곳으로 걸어가기 · 장소 표시(📘💪🎨)를 누르면 그곳에서 바로 행동</span>
  <span class="key">드래그 / 휠</span><span>카메라 돌리기 / 확대·축소</span>
  <span class="key">Space</span><span>가까운 장소에서 행동 · 아무것도 없으면 점프!</span>
  <span class="key">Q</span><span>손 흔들어 인사 (근처 사람들이 대답해요)</span>
  <span class="key">B · C · L</span><span>가방 · 도감 · 일기</span>
  <span class="key">Tab</span><span>스탯·퀘스트 창 접기</span>
  <span class="key">M · Esc</span><span>소리 끄기 · 메뉴</span>
</div>
<h3 style="margin:16px 0 6px">🌱 이렇게 키워요</h3>
<p style="line-height:1.6;color:var(--ink-soft)">하루는 아침·오후·저녁 3칸. 행동 하나가 한 칸을 써요. 미니게임 성적(PERFECT~BAD)이 좋을수록 스탯이 많이 올라요.<br>
피로가 70을 넘으면 효율이 떨어지고, 100이면 아무것도 얻지 못해요. 쉬거나 고양이를 쓰다듬고, 간식을 먹어요.<br>
코인 줍기·퀘스트·미니게임으로 코인을 모아 상점에서 아이템과 모자를 사요. 친구와 매일 이야기하면 하트가 쌓여요.<br>
유치원생부터는 넓은 동네를 돌아다녀요: ⛲광장 · 🏫학교 앞 · 🌳공원 · 🛍️상점가 · 🎭문화 거리 · 🏡우리 동네. 오른쪽 아래 미니맵을 누르면 그곳으로 걸어가요.<br>
빵집 사장님, 도서관 사서, 공원 할머니, 축구 코치, 카페 사장님과 친해지면 하트 5·10개에 숨은 이야기를 들려줘요. 중학생부터는 카페 알바로 코인을 벌 수 있어요.<br>
고등학생을 마치면 스탯으로 대학과 엔딩이 정해지고, 대학에서는 컴퓨터로 실제 성적을 입력하며 학년이 올라가요.</p>`;
export function helpPanel(game: Game): void {
  modal(game, { title: "❔ 조작법", body: HELP });
}
function helpView(game: Game, back: () => void): void {
  closeAll();
  const el = html(`<div class="dim"><div class="modal panel"><div class="modal-head">❔ 조작법<button class="x">✕</button></div><div class="modal-body">${HELP}</div></div></div>`);
  overlay().appendChild(el);
  const close = () => {
    el.remove();
    back();
  };
  $(".x", el).onclick = close;
  game.modalKey = (k) => (k === "Escape" ? (close(), true) : false);
}

// ---------------- 메뉴 ----------------
export function menuPanel(game: Game): void {
  const s = game.save.settings;
  const m = modal(game, {
    title: "⚙️ 메뉴",
    body: `<div class="menu-list">
      <div class="setting-row">🔊 소리 크기 <input type="range" min="0" max="1" step="0.05" value="${s.volume}" /><label><input type="checkbox" ${s.muted ? "checked" : ""} /> 끄기</label></div>
      <button class="btn mint" data-nav data-a="resume">▶ 계속하기</button>
      <button class="btn plain" data-nav data-a="export">💾 저장 파일 내려받기</button>
      <button class="btn plain" data-nav data-a="import">📂 저장 파일 불러오기</button>
      <button class="btn plain" data-nav data-a="title">🏠 타이틀로</button>
      <p style="font-size:14px;color:var(--ink-soft);text-align:center">진행 상황은 이 브라우저에 자동 저장돼요. 다른 기기로 옮길 때는 저장 파일을 내려받으세요.</p>
    </div>`,
  });
  const range = m.body.querySelector<HTMLInputElement>("input[type=range]")!;
  const mute = m.body.querySelector<HTMLInputElement>("input[type=checkbox]")!;
  const apply = () => {
    s.volume = Number(range.value);
    s.muted = mute.checked;
    audio.setVolume(s.volume, s.muted);
    game.persist();
    game.refresh();
  };
  range.oninput = apply;
  mute.onchange = apply;
  m.body.querySelectorAll<HTMLButtonElement>("[data-a]").forEach(
    (b) =>
      (b.onclick = () => {
        const a = b.dataset.a;
        if (a === "resume") m.close();
        else if (a === "title") {
          m.close();
          game.hud.show(false);
          void game.showTitle();
        } else if (a === "export") {
          const blob = new Blob([JSON.stringify(game.save, null, 1)], { type: "application/json" });
          const link = document.createElement("a");
          link.href = URL.createObjectURL(blob);
          link.download = `life-rpg-${game.c.name}-${R.day(game.c)}일차.json`;
          link.click();
          URL.revokeObjectURL(link.href);
        } else if (a === "import") {
          const input = document.createElement("input");
          input.type = "file";
          input.accept = ".json,application/json";
          input.onchange = async () => {
            const file = input.files?.[0];
            if (!file) return;
            try {
              const data = normalize(JSON.parse(await file.text()));
              if (!data.character) throw new Error("캐릭터가 없는 저장 파일이에요.");
              game.save = data;
              game.persist();
              m.close();
              await game.enterPlay();
              toast("📂", "불러오기 완료", `${data.character.name}의 이야기를 이어서 해요`, "mint");
            } catch (e) {
              alert(`불러오지 못했어요: ${(e as Error).message}`);
            }
          };
          input.click();
        }
      }),
  );
}

// ---------------- 성적 관리 (대학생) ----------------
export function gradesPanel(game: Game): void {
  let courseId: number | null = game.save.courses[0]?.id ?? null;
  let itemId: number | null = null;
  const m = modal(game, { title: "💻 성적 관리", tone: "sky", cls: "grades", body: "" });
  const courses = () => game.save.courses;
  const current = (): Course | undefined => courses().find((c) => c.id === courseId);
  const fmt = (v: number | null) => (v === null ? "-" : Number.isInteger(v) ? String(v) : Math.abs(v) < 0.01 ? v.toPrecision(2) : v.toFixed(2));
  const edit = (v: number | null) => (v === null ? "" : String(Number(v.toPrecision(15))));

  const render = (err = "") => {
    const c = current();
    if (!c) itemId = null;
    const totals = courses().map((co) => R.courseTotal(co.assessments));
    const credits = courses().reduce((t, co, i) => t + (totals[i] !== null ? co.credits : 0), 0);
    const avg = credits ? courses().reduce((t, co, i) => t + (totals[i] ?? 0) * (totals[i] !== null ? co.credits : 0), 0) / credits : null;
    const item = c?.assessments.find((a) => a.id === itemId);
    m.body.innerHTML = `
      <div>
        <h3 style="margin-bottom:8px">📚 과목 <small style="color:var(--ink-soft)">학점 가중 평균 ${avg === null ? "-" : avg.toFixed(2)}</small></h3>
        <div class="courses">${courses()
          .map((co, i) => `<div class="course ${co.id === courseId ? "on" : ""}" data-course="${co.id}"><span>${esc(co.name)} <small>${co.credits}학점</small></span><span class="score-pill">${totals[i] === null ? "-" : totals[i]!.toFixed(1)}</span></div>`)
          .join("") || `<p style="color:var(--ink-soft)">과목을 추가해 보세요.</p>`}</div>
        <div class="form" style="margin-top:12px">
          <label>과목 이름<input class="wide" id="c-name" maxlength="30" /></label>
          <label>학점 (1~${MAX_CREDITS})<input id="c-credits" value="3" /></label>
          <button class="btn small mint" data-act="add-course">추가</button>
          ${c ? `<button class="btn small plain" data-act="del-course">선택 과목 삭제</button>` : ""}
        </div>
      </div>
      <div>
        ${
          c
            ? `<h3>📝 ${esc(c.name)} 평가 항목</h3>
          <div class="total">환산 점수: <b>${fmt(R.courseTotal(c.assessments))}</b> / 100 <small style="color:var(--ink-soft);font-size:14px">반영 비율 합 ${fmt(c.assessments.reduce((t, a) => t + a.weight, 0))}%</small></div>
          <table class="items"><tr><th>항목</th><th>점수</th><th>만점</th><th>비율(%)</th><th>환산</th></tr>
          ${c.assessments
            .map((a) => `<tr class="${a.id === itemId ? "on" : ""}" data-item="${a.id}"><td>${esc(a.name)}</td><td>${fmt(a.score)}</td><td>${fmt(a.maxScore)}</td><td>${fmt(a.weight)}</td><td>${a.score === null ? "-" : fmt(R.itemConverted(a.score, a.maxScore, a.weight))}</td></tr>`)
            .join("")}</table>
          <div class="form">
            <label>항목 이름<input class="wide" id="a-name" maxlength="30" value="${esc(item?.name ?? "")}" /></label>
            <label>취득 점수<input id="a-score" value="${edit(item?.score ?? null)}" placeholder="비워도 돼요" /></label>
            <label>만점<input id="a-max" value="${item ? edit(item.maxScore) : "100"}" /></label>
            <label>반영 비율<input id="a-weight" value="${item ? edit(item.weight) : ""}" /></label>
          </div>
          <div class="form" style="margin-top:8px">
            <button class="btn small mint" data-act="add-item">새 항목 추가</button>
            ${item ? `<button class="btn small sky" data-act="update-item">선택 항목 수정</button><button class="btn small plain" data-act="del-item">삭제</button><button class="btn small plain" data-act="deselect">선택 해제</button>` : ""}
          </div>
          <p style="font-size:14px;color:var(--ink-soft);margin-top:8px">💡 점수를 처음 입력한 항목마다 +${R.XP_PER_FIRST_SCORE} XP! 레벨이 오르면 학년이 올라가요.</p>`
            : `<p style="color:var(--ink-soft);font-size:18px">← 왼쪽에서 과목을 추가하거나 골라 주세요.</p>`
        }
        <div class="err">${esc(err)}</div>
      </div>`;
    m.body.querySelectorAll<HTMLElement>("[data-course]").forEach(
      (e) =>
        (e.onclick = () => {
          courseId = Number(e.dataset.course);
          itemId = null;
          audio.play("ui_move");
          render();
        }),
    );
    m.body.querySelectorAll<HTMLElement>("[data-item]").forEach(
      (e) =>
        (e.onclick = () => {
          itemId = Number(e.dataset.item);
          audio.play("ui_move");
          render();
        }),
    );
    m.body.querySelectorAll<HTMLButtonElement>("[data-act]").forEach((b) => (b.onclick = () => act(b.dataset.act!)));
  };
  const val = (id: string) => m.body.querySelector<HTMLInputElement>(`#${id}`)!.value;
  const act = (a: string) => {
    try {
      const c = current();
      if (a === "add-course") {
        const name = val("c-name").trim();
        if (!name) throw new Error("과목 이름을 입력하세요.");
        const credits = parseCredits(val("c-credits"));
        const course: Course = { id: game.save.nextId++, name, credits, assessments: [] };
        game.save.courses.push(course);
        courseId = course.id;
        itemId = null; // 새 과목에는 이전 과목의 항목 선택이 남지 않는다
      } else if (a === "del-course" && c) {
        if (!confirm(`'${c.name}' 과목과 평가 항목을 모두 지울까요?`)) return;
        game.save.courses = courses().filter((x) => x.id !== c.id);
        courseId = game.save.courses[0]?.id ?? null;
        itemId = null;
      } else if (c && (a === "add-item" || a === "update-item")) {
        const name = val("a-name").trim();
        if (!name) throw new Error("항목 이름을 입력하세요.");
        const score = parseNumber(val("a-score"), "취득 점수", true);
        const maxScore = parseNumber(val("a-max"), "만점")!;
        const weight = parseNumber(val("a-weight"), "반영 비율")!;
        R.validateAssessment(score, maxScore, weight);
        let target = a === "update-item" ? c.assessments.find((x) => x.id === itemId) : undefined;
        if (a === "update-item" && !target) throw new Error("수정할 항목을 골라 주세요.");
        if (!target) {
          target = { id: game.save.nextId++, name, score, maxScore, weight, xpGiven: false };
          c.assessments.push(target);
        } else Object.assign(target, { name, score, maxScore, weight });
        itemId = target.id;
        if (score !== null && !target.xpGiven) {
          target.xpGiven = true;
          game.gradeXp(R.XP_PER_FIRST_SCORE);
          game.diary(`📝 ${c.name} ${name} 성적 입력 (+${R.XP_PER_FIRST_SCORE} XP)`);
        }
      } else if (a === "del-item" && c) {
        c.assessments = c.assessments.filter((x) => x.id !== itemId);
        itemId = null;
      } else if (a === "deselect") itemId = null;
      audio.play("ui_ok", 0.7);
      game.afterChange();
      render();
    } catch (e) {
      audio.play("miss", 0.6);
      const inputs = [...m.body.querySelectorAll<HTMLInputElement>("input[id]")].map((i) => [i.id, i.value] as const);
      render((e as Error).message);
      for (const [id, v] of inputs) {
        const input = m.body.querySelector<HTMLInputElement>(`#${id}`);
        if (input) input.value = v;
      }
    }
  };
  render();
}
