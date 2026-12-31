// 게임 진행: 월드·플레이어·입력·상호작용·하루 흐름
import * as THREE from "three";
import { Engine } from "./world/engine";
import { buildWorld, type Station, type World, Cat } from "./world/scenes";
import { Person } from "./world/person";
import { LOOKS, preload } from "./world/assets";
import { audio, type Bgm } from "./audio";
import * as R from "./core/rules";
import * as X from "./core/extras";
import { freshRun, load, store, type SaveData } from "./core/save";
import { hashString, seeded } from "./core/minigames";
import { makeActivity } from "./core/activities";
import { ActivityStage } from "./world/activity";
import { preloadHeroes } from "./world/hero";
import { Hud, Labels } from "./ui/hud";
import { MinigameView, resultBanner } from "./ui/minigame-view";
import * as P from "./ui/panels";
import { toast } from "./ui/dom";

type Mode = "loading" | "title" | "create" | "play" | "modal" | "minigame" | "busy";
interface Pickup {
  id: string;
  mesh: THREE.Object3D;
  star: boolean;
}
type Target = { type: "station"; station: Station } | { type: "cat"; cat: Cat };

const RUN = 1.7;
const GRAVITY = 26;

export class Game {
  engine: Engine;
  save: SaveData;
  world: World | null = null;
  player: Person | null = null;
  mode: Mode = "loading";
  hud: Hud;
  labels: Labels;
  private keys = new Set<string>();
  private jumpV = 0;
  private walkTarget: THREE.Vector3 | null = null;
  private walkInteract: Station | null = null;
  private pickups: Pickup[] = [];
  private near: Target | null = null;
  private minigame: MinigameView | null = null;
  modalKey: ((key: string) => boolean) | null = null;
  private stepTime = 0;
  private titleSpin = 0;
  private storage = window.localStorage;
  weather: X.Weather = "sunny";
  private district: X.DistrictKey | null = null;
  private mapTimer = 0;

  constructor(canvas: HTMLCanvasElement) {
    this.engine = new Engine(canvas);
    this.save = load(this.storage);
    audio.setVolume(this.save.settings.volume, this.save.settings.muted);
    this.hud = new Hud({ open: (w) => this.open(w), goTo: (x, z) => this.goTo(x, z) });
    this.labels = new Labels(this.engine, (s) => this.walkTo(s));
    this.bindInput(canvas);
  }

  // ---------------- 저장 ----------------
  get c(): R.Character {
    return this.save.character!;
  }
  persist(): void {
    store(this.storage, this.save);
  }
  refresh(): void {
    if (this.save.character && this.world) this.hud.render(this.save, this.weather, this.world.place);
    this.labels.refreshExtra((s) => this.markerExtra(s));
  }

  // ---------------- 화면 흐름 ----------------
  async boot(onProgress: (r: number) => void): Promise<void> {
    const list: [string, string][] = [
      ...["road_straight", "streetlight", "bush", "building_A", "building_B", "building_C", "building_D", "building_F", "building_H", "bench"].map((n) => ["city", n] as [string, string]),
    ];
    await Promise.all([preload(list, (d, t) => onProgress(d / t)), preloadHeroes()]);
    await this.showTitle();
  }

  async showTitle(): Promise<void> {
    this.mode = "busy";
    this.hud.show(false);
    this.labels.clear();
    const demo = this.save.character ?? { ...R.newCharacter(), xp: 600 };
    await this.loadWorld(demo, false);
    this.player!.root.visible = !!this.save.character;
    this.engine.distance = 30;
    this.engine.pitch = 0.5;
    this.mode = "title";
    audio.playMusic("bgm_day");
    P.titleScreen(this);
  }

  async startCreate(): Promise<void> {
    this.mode = "busy";
    await this.loadWorld({ ...R.newCharacter(), xp: 0 }, false);
    this.mode = "create";
    this.engine.yaw = 0;
    this.engine.pitch = 0.3;
    this.engine.distance = 4.4;
    this.player!.root.position.set(0, 0, 1);
    this.player!.root.rotation.y = 0;
    P.createScreen(this);
  }

  async setLook(look: string): Promise<void> {
    if (!this.world || !this.player) return;
    const pos = this.player.root.position.clone();
    this.player.root.removeFromParent();
    this.player = new Person(look, R.stageOf(this.save.character ?? R.newCharacter()).key);
    this.player.root.position.copy(pos);
    this.world.root.add(this.player.root);
    await this.player.ready;
    this.player.emote("emote-yes");
  }

  async beginNewGame(name: string, look: string): Promise<void> {
    this.save = freshRun(name, look, this.save);
    this.persist();
    await this.enterPlay(true);
  }

  async enterPlay(intro = false): Promise<void> {
    this.mode = "busy";
    P.closeAll();
    this.minigame = null;
    this.modalKey = null;
    this.labels.hideAll(false);
    await this.fade(async () => {
      await this.loadWorld(this.c, true);
      this.newDaySetup(false);
    });
    this.engine.distance = this.world!.outdoor ? 19 : 15;
    this.engine.pitch = 0.82;
    this.engine.yaw = 0;
    this.hud.show(true);
    this.mode = "play";
    this.refresh();
    if (intro) {
      P.storyCard(this, {
        emblem: "👶",
        title: `${this.c.name}, 태어나다!`,
        text: "작은 손, 작은 발. 이제부터 하루하루 쑥쑥 자랄 거예요.\n장소에 다가가 Space를 눌러 행동하고, 미니게임으로 스탯을 키워 보세요!",
        tone: "pink",
        jingle: "jingle_stage",
      });
    } else {
      this.maybeMorningEvent();
    }
  }

  private async loadWorld(c: R.Character, withPlayer: boolean): Promise<void> {
    if (this.world) {
      this.world.root.removeFromParent();
      disposeTree(this.world.root);
    }
    this.pickups = [];
    this.walkTarget = null;
    const world = await buildWorld(c, this.save.character ? this.save.look : LOOKS[0]);
    this.world = world;
    this.engine.scene.add(world.root);
    this.engine.lamps = world.lamps;
    this.engine.setIndoor(!world.outdoor);
    this.hud.minimap = world.outdoor;
    this.district = null;
    const stage = R.stageOf(c).key;
    const look = this.save.character ? this.save.look : LOOKS[0];
    this.player = new Person(look, stage);
    this.player.root.position.copy(world.spawn);
    this.player.root.rotation.y = 0;
    world.root.add(this.player.root);
    await Promise.all([this.player.ready, world.friend.ready, ...world.wanderers.map((w) => w.person.ready)]);
    this.player.setHat(this.save.equipped);
    this.engine.focus.copy(world.spawn);
    this.weather = this.save.character ? X.weatherFor(R.day(this.c), this.save.seed) : "sunny";
    this.engine.weather.set(this.weather, world.outdoor, world.root);
    this.engine.setSlot(this.save.character ? R.slot(this.c) : "오후", true);
    if (withPlayer) {
      this.labels.setStations(world.stations, (s) => this.markerExtra(s));
      this.spawnPickups();
    } else {
      this.labels.clear();
    }
    const music: Bgm = stage === "baby" ? "bgm_lullaby" : stage === "university" ? "bgm_campus" : "bgm_day";
    audio.playMusic(music);
  }

  private markerExtra(s: Station): string {
    if (s.key !== "friend" || !this.world || !this.save.character) return "";
    const info = this.npcInfo(s.npc ?? "stage");
    return `<span class="heart">❤${this.save.hearts[info.key] ?? 0}</span>`;
  }

  fade(during: () => Promise<void> | void, text = ""): Promise<void> {
    const el = document.getElementById("fade")!;
    el.innerHTML = text;
    el.classList.add("on");
    return new Promise((resolve) => {
      setTimeout(async () => {
        await during();
        setTimeout(() => {
          el.classList.remove("on");
          resolve();
        }, text ? 1100 : 200);
      }, 470);
    });
  }

  // ---------------- 하루 ----------------
  /** 날씨·퀘스트·줍기 아이템을 그날에 맞춘다 */
  private newDaySetup(announce: boolean): void {
    const day = R.day(this.c);
    const stage = R.stageOf(this.c).key;
    if (this.save.quests.day !== day || this.save.quests.stage !== stage) {
      // 단계가 바뀌면(예: 대학 입학) 그 단계에서 할 수 있는 퀘스트로 다시 뽑는다
      this.save.quests = { day, stage, list: X.questsForDay(day, stage, this.save.seed), bonusClaimed: false };
    }
    if (this.save.picked.day !== day) this.save.picked = { day, ids: [] };
    this.weather = X.weatherFor(day, this.save.seed);
    if (this.world) {
      this.engine.weather.set(this.weather, this.world.outdoor, this.world.root);
      this.spawnPickups();
    }
    this.persist();
    if (announce) {
      const w = X.WEATHER[this.weather];
      toast(w.icon, `${day}일차 날씨: ${w.name}`, w.text, "mint");
    }
  }

  private maybeMorningEvent(): void {
    const day = R.day(this.c);
    if (this.save.eventDay >= day || R.slot(this.c) !== "아침") return;
    this.save.eventDay = day;
    const ev = X.dayEventFor(day, this.save.seed);
    this.persist();
    if (!ev) return;
    const c = { ...this.c, stats: { ...this.c.stats } };
    const parts: string[] = [];
    if (ev.coins) {
      this.save.coins += ev.coins;
      parts.push(`코인 +${ev.coins}`);
    }
    if (ev.fatigue) {
      c.fatigue = Math.min(R.FATIGUE_MAX, Math.max(0, c.fatigue + ev.fatigue));
      parts.push(`피로 ${ev.fatigue > 0 ? "+" : ""}${ev.fatigue}`);
    }
    if (ev.stat) {
      c.stats[ev.stat] += 1;
      parts.push(`${R.STAT_NAMES[ev.stat]} +1`);
    }
    this.save.character = c;
    this.diary(`${ev.icon} ${ev.title} — ${parts.join(", ")}`);
    this.persist();
    P.storyCard(this, { emblem: ev.icon, title: ev.title, text: `${ev.text}\n\n${parts.join(" · ")}`, tone: "mint", jingle: "card" });
  }

  diary(text: string): void {
    this.save.diary.push({ day: R.day(this.c), slot: R.slot(this.c), text });
    if (this.save.diary.length > 400) this.save.diary.splice(0, this.save.diary.length - 400);
  }

  // ---------------- 줍기 아이템 ----------------
  private spawnPickups(): void {
    if (!this.world) return;
    for (const p of this.pickups) p.mesh.removeFromParent();
    this.pickups = [];
    const day = R.day(this.c);
    const rng = seeded(hashString(`${this.save.seed}:pick:${day}:${this.world.stage}`));
    const [x0, z0, x1, z1] = this.world.pickupArea;
    const count = this.world.pickupCount;
    const starIndex = rng() < X.STAR_CHANCE ? Math.floor(rng() * count) : -1;
    for (let i = 0; i < count; i++) {
      let x = 0;
      let z = 0;
      for (let t = 0; t < 60; t++) {
        x = x0 + rng() * (x1 - x0);
        z = z0 + rng() * (z1 - z0);
        if (!this.world.blocked(x, z, 0.7)) break;
      }
      const id = `${this.world.stage}-${i}`;
      if (this.save.picked.ids.includes(id)) continue;
      const star = i === starIndex;
      const mesh = star ? makeStar() : makeCoin();
      mesh.position.set(x, 0.8, z);
      this.world.root.add(mesh);
      this.pickups.push({ id, mesh, star });
    }
  }

  private collect(p: Pickup): void {
    p.mesh.removeFromParent();
    this.pickups = this.pickups.filter((x) => x !== p);
    this.save.picked.ids.push(p.id);
    const at = p.mesh.position.clone();
    if (p.star) {
      const stat = R.STAT_KEYS[Math.floor(Math.random() * 4)];
      this.save.character = { ...this.c, stats: { ...this.c.stats, [stat]: this.c.stats[stat] + 1 } };
      this.engine.fx.sparkle(at, 0xfff176, 30);
      this.labels.float(`⭐ ${R.STAT_NAMES[stat]} +1`, at, "gold big");
      audio.play("jingle_levelup", 0.6);
      this.hud.bump(stat);
      this.diary(`⭐ 반짝이는 별을 주웠다! ${R.STAT_NAMES[stat]} +1`);
    } else {
      this.save.coins += X.COIN_PICKUP;
      this.engine.fx.sparkle(at);
      this.labels.float(`+${X.COIN_PICKUP} 코인`, at, "gold");
      audio.play("xp", 0.7, 1.3);
    }
    this.questEvent({ type: "pickup" });
    this.afterChange();
  }

  // ---------------- 입력 ----------------
  private bindInput(canvas: HTMLCanvasElement): void {
    window.addEventListener("keydown", (e) => {
      audio.unlock();
      if ((e.target as HTMLElement)?.tagName === "INPUT") {
        if (e.key === "Escape") (e.target as HTMLElement).blur();
        if (e.key !== "Enter" && e.key !== "Escape") return;
      }
      if (this.mode === "minigame" && this.minigame) {
        if (!e.repeat && this.minigame.key(e.key)) e.preventDefault();
        else if (e.repeat && e.key.length === 1) e.preventDefault();
        return;
      }
      if (this.modalKey) {
        if (this.modalKey(e.key)) e.preventDefault();
        return;
      }
      if (this.mode !== "play") return;
      const k = e.key.toLowerCase();
      this.keys.add(k);
      if (e.repeat) return;
      if (k === " " || k === "e" || k === "enter") {
        e.preventDefault();
        if (this.near) this.interact(this.near);
        else this.jump();
      } else if (k === "q") this.wave();
      else if (k === "b") this.open("bag");
      else if (k === "c") this.open("collection");
      else if (k === "l") this.open("diary");
      else if (k === "h") this.open("help");
      else if (k === "m") this.open("mute");
      else if (k === "escape") this.open("menu");
      else if (k === "tab") {
        e.preventDefault();
        this.hud.root.classList.toggle("hud-collapsed");
      }
      if (["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright"].includes(k)) this.walkTarget = null;
    });
    window.addEventListener("keyup", (e) => {
      this.keys.delete(e.key.toLowerCase());
      if (this.mode === "minigame" && this.minigame) this.minigame.keyUp(e.key);
    });
    window.addEventListener("blur", () => {
      this.keys.clear();
      this.minigame?.cancelInput();
    });

    // 마우스: 드래그 = 카메라 회전, 클릭 = 그곳으로 걸어가기, 휠 = 확대/축소
    let down: { x: number; y: number; yaw: number; pitch: number } | null = null;
    let dragged = false;
    canvas.addEventListener("pointerdown", (e) => {
      audio.unlock();
      down = { x: e.clientX, y: e.clientY, yaw: this.engine.yaw, pitch: this.engine.pitch };
      dragged = false;
      canvas.setPointerCapture(e.pointerId);
    });
    canvas.addEventListener("pointermove", (e) => {
      if (!down) return;
      const dx = e.clientX - down.x;
      const dy = e.clientY - down.y;
      if (!dragged && Math.hypot(dx, dy) > 6) {
        dragged = true;
        canvas.classList.add("dragging");
      }
      if (dragged && (this.mode === "play" || this.mode === "create")) {
        this.engine.yaw = down.yaw - dx * 0.006;
        this.engine.pitch = THREE.MathUtils.clamp(down.pitch + dy * 0.004, 0.12, 1.35);
      }
    });
    canvas.addEventListener("pointerup", (e) => {
      canvas.classList.remove("dragging");
      if (down && !dragged && this.mode === "play") this.clickWorld(e.clientX, e.clientY);
      if (down && !dragged && this.mode === "minigame" && this.minigame)
        this.minigame.click(new THREE.Vector2((e.clientX / window.innerWidth) * 2 - 1, -(e.clientY / window.innerHeight) * 2 + 1));
      down = null;
    });
    canvas.addEventListener(
      "wheel",
      (e) => {
        if (this.mode !== "play") return;
        this.engine.distance = THREE.MathUtils.clamp(this.engine.distance + e.deltaY * 0.01, 6, 28);
      },
      { passive: true },
    );
  }

  private clickWorld(x: number, y: number): void {
    if (!this.world) return;
    const ray = new THREE.Raycaster();
    ray.setFromCamera(new THREE.Vector2((x / window.innerWidth) * 2 - 1, -(y / window.innerHeight) * 2 + 1), this.engine.camera);
    // 고양이를 눌렀으면 쓰다듬으러 간다
    for (const cat of this.world.cats) {
      if (ray.intersectObject(cat.root, true).length) {
        this.walkTarget = cat.root.position.clone();
        this.walkInteract = null;
        return;
      }
    }
    const hit = new THREE.Vector3();
    if (ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 1, 0), 0), hit)) {
      // 장소 근처를 누르면 그 장소로
      const st = this.world.stations.find((s) => Math.hypot(s.pos.x - hit.x, s.pos.z - hit.z) < 1.4);
      if (st) return this.walkTo(st);
      this.walkTarget = hit;
      this.walkInteract = null;
      this.engine.fx.dust(hit);
    }
  }

  /** 미니맵을 눌렀을 때: 그곳으로 걸어간다 */
  goTo(x: number, z: number): void {
    if (this.mode !== "play" || !this.world) return;
    this.walkTarget = new THREE.Vector3(x, 0, z);
    this.walkInteract = null;
    audio.play("ui_move", 0.5);
  }

  walkTo(s: Station): void {
    if (this.mode !== "play" || !this.player) return;
    const p = this.player.root.position;
    if (Math.hypot(p.x - s.pos.x, p.z - s.pos.z) <= s.reach) return this.interact({ type: "station", station: s });
    this.walkTarget = s.pos.clone();
    this.walkInteract = s;
  }

  private jump(): void {
    if (!this.player || this.player.root.position.y > 0.01) return;
    this.jumpV = 7.5;
    this.player.emote("jump");
    audio.play("tap", 0.5, 1.4);
  }

  private wave(): void {
    if (!this.player || !this.world) return;
    this.player.emote("emote-yes");
    audio.play("choose", 0.6);
    const me = this.player.root.position;
    this.labels.say(["안녕!", "반가워!", "하이~", "좋은 하루!"][Math.floor(Math.random() * 4)], () => me.clone().setY(this.player!.height + 0.8), 1.6);
    let answered = 0;
    for (const w of this.world.wanderers) {
      const p = w.person.root.position;
      if (p.distanceTo(me) < 6) {
        w.react = 2.2;
        w.person.lookAt(me.x, me.z);
        w.person.emote("emote-yes");
        const pos = p;
        setTimeout(() => this.labels.say(["안녕~", "오, 안녕!", "반가워요!", "👋"][Math.floor(Math.random() * 4)], () => pos.clone().setY(w.person.height + 0.8), 1.8), 350);
        answered++;
      }
    }
    for (const [id, f] of Object.entries(this.world.npcs)) {
      if (f.root.position.distanceTo(me) >= 6) continue;
      f.emote("emote-yes");
      f.lookAt(me.x, me.z);
      const hi = id === "grandma" ? "아이고, 그래 안녕~" : id === "coach" ? "좋아, 힘차게!" : id === "baker" ? "어서 와라!" : "👋 안녕!";
      setTimeout(() => this.labels.say(hi, () => f.root.position.clone().setY(f.height + 0.8), 1.6), 300);
      answered++;
    }
    if (answered) {
      this.engine.fx.emoji("💛", me.clone().setY(this.player.height + 0.3), 3);
      this.questEvent({ type: "wave" });
      this.afterChange();
    }
  }

  // ---------------- 매 프레임 ----------------
  tick(dt: number): void {
    const w = this.world;
    if (w) {
      for (const wd of w.wanderers) wd.update(dt, w);
      for (const cat of w.cats) cat.update(dt, w);
      w.friend.update(dt, false);
      const t = performance.now() / 1000;
      for (const p of this.pickups) {
        p.mesh.rotation.y += dt * 2.5;
        p.mesh.position.y = 0.8 + Math.sin(t * 3 + p.mesh.position.x) * 0.15;
      }
    }
    if (this.player) {
      if (this.mode === "play") this.movePlayer(dt);
      else if (this.mode !== "minigame") this.player.update(dt, false); // 미니게임 중에는 무대가 움직인다
    }
    if (this.mode === "minigame") this.minigame?.update(dt);
    if (this.mode === "title") {
      this.titleSpin += dt * 0.05;
      this.engine.yaw = this.titleSpin;
    }
    const focus = this.player && this.mode !== "title" ? this.player.root.position.clone().setY(this.mode === "create" ? -0.55 : 0) : new THREE.Vector3(0, 0, 6);
    this.engine.update(dt, focus);
    const nearStation = this.near?.type === "station" ? this.near.station : null;
    this.labels.update(this.mode === "play" && this.player ? this.player.root.position : null, nearStation);
    if (this.mode === "play" && this.near && this.player) {
      const at = this.near.type === "station" ? this.near.station.pos.clone().setY(0.2) : this.near.cat.root.position.clone().setY(1.2);
      this.labels.setPrompt(this.promptText(this.near), at);
    } else {
      this.labels.setPrompt(null);
    }
  }

  private promptText(t: Target): string {
    if (t.type === "cat") return "고양이 쓰다듬기";
    const s = t.station;
    if (s.key === "friend") return `${s.label}에게 말 걸기`;
    if (s.key === "board") return "퀘스트 게시판 보기";
    if (s.key === "job") return `카페 알바 (${R.slot(this.c)})`;
    if (s.key === "shop") return `${s.label} 구경하기`;
    if (s.key === "grades") return "성적 관리";
    if (s.key === "rest" && R.stageOf(this.c).key === "university") return "기숙사에서 하루 마무리";
    return `${s.label} (${R.slot(this.c)})`;
  }

  private movePlayer(dt: number): void {
    const p = this.player!;
    const w = this.world!;
    const pos = p.root.position;
    let ix = 0;
    let iz = 0;
    const k = this.keys;
    if (k.has("w") || k.has("arrowup")) iz -= 1;
    if (k.has("s") || k.has("arrowdown")) iz += 1;
    if (k.has("a") || k.has("arrowleft")) ix -= 1;
    if (k.has("d") || k.has("arrowright")) ix += 1;
    let dx = 0;
    let dz = 0;
    const running = k.has("shift");
    if (ix || iz) {
      const yaw = this.engine.yaw;
      // 카메라가 바라보는 방향 기준
      const fx = -Math.sin(yaw);
      const fz = -Math.cos(yaw);
      const rx = Math.cos(yaw);
      const rz = -Math.sin(yaw);
      dx = fx * -iz + rx * ix;
      dz = fz * -iz + rz * ix;
    } else if (this.walkTarget) {
      dx = this.walkTarget.x - pos.x;
      dz = this.walkTarget.z - pos.z;
      const dist = Math.hypot(dx, dz);
      const reach = this.walkInteract ? this.walkInteract.reach * 0.8 : 0.25;
      if (dist < reach) {
        const s = this.walkInteract;
        this.walkTarget = null;
        this.walkInteract = null;
        dx = dz = 0;
        if (s) this.interact({ type: "station", station: s });
      }
    }
    const len = Math.hypot(dx, dz);
    const moving = len > 0.001;
    if (moving) {
      const speed = (3.2 + R.STAGES.findIndex((s) => s.key === p.stage) * 0.35) * (running ? RUN : 1);
      const sx = (dx / len) * speed * dt;
      const sz = (dz / len) * speed * dt;
      let movedAny = false;
      if (!w.blocked(pos.x + sx, pos.z)) {
        pos.x += sx;
        movedAny = true;
      }
      if (!w.blocked(pos.x, pos.z + sz)) {
        pos.z += sz;
        movedAny = true;
      }
      if (!movedAny && this.walkTarget) {
        this.walkTarget = null;
        this.walkInteract = null;
      }
      p.face(dx, dz, 0.3);
      this.stepTime -= dt;
      if (this.stepTime <= 0 && pos.y <= 0.01) {
        this.stepTime = running ? 0.24 : 0.36;
        audio.play("step", 0.25, 0.9 + Math.random() * 0.2);
        if (running) this.engine.fx.dust(pos.clone());
      }
    }
    // 점프
    if (this.jumpV !== 0 || pos.y > 0) {
      pos.y += this.jumpV * dt;
      this.jumpV -= GRAVITY * dt;
      if (pos.y <= 0) {
        pos.y = 0;
        this.jumpV = 0;
        this.engine.fx.dust(pos.clone());
      }
    }
    p.update(dt, moving && pos.y <= 0.01, running);

    // 줍기
    for (const pk of [...this.pickups]) {
      if (Math.hypot(pk.mesh.position.x - pos.x, pk.mesh.position.z - pos.z) < 0.9) this.collect(pk);
    }
    // 가장 가까운 상호작용 대상
    let best: Target | null = null;
    let bestD = Infinity;
    for (const s of w.stations) {
      const d = Math.hypot(pos.x - s.pos.x, pos.z - s.pos.z);
      if (d <= s.reach && d < bestD) [best, bestD] = [{ type: "station", station: s }, d];
    }
    for (const cat of w.cats) {
      const d = Math.hypot(pos.x - cat.root.position.x, pos.z - cat.root.position.z);
      if (d <= 1.6 && d < bestD) [best, bestD] = [{ type: "cat", cat }, d];
    }
    this.near = best;

    // 구역에 들어서면 이름 띄우기 · 방문 기록
    if (w.outdoor) {
      const d = X.districtAt(pos.x, pos.z);
      if (d && d.key !== this.district) {
        this.district = d.key;
        const first = !this.save.visited.includes(d.key);
        if (first) this.save.visited.push(d.key);
        areaBanner(d.icon, d.name, first ? "처음 와 봤어요!" : PLACE_HINT[d.key]);
        if (first) audio.play("card", 0.6);
        this.questEvent({ type: "visit", district: d.key });
        this.afterChange();
      }
      this.mapTimer -= dt;
      if (this.mapTimer <= 0) {
        this.mapTimer = 0.12;
        const icons = w.stations.map((s) => ({ x: s.pos.x, z: s.pos.z, icon: s.icon }));
        const dots = w.wanderers.map((x) => ({ x: x.person.root.position.x, z: x.person.root.position.z }));
        this.hud.drawMinimap({ x: pos.x, z: pos.z, rot: p.root.rotation.y }, icons, dots);
      }
    }
  }

  // ---------------- 상호작용 ----------------
  interact(t: Target): void {
    if (this.mode !== "play" || !this.player) return;
    this.keys.clear();
    if (t.type === "cat") return this.petCat(t.cat);
    const s = t.station;
    this.player.lookAt(s.pos.x, s.pos.z);
    audio.play("ui_ok", 0.7);
    switch (s.key) {
      case "friend":
        return P.friendDialog(this, s.npc ?? "stage");
      case "board":
        return P.questBoard(this);
      case "job":
        return this.doAction("job");
      case "shop":
        return P.shopPanel(this);
      case "grades":
        audio.play("computer");
        return P.gradesPanel(this);
      case "rest":
        if (R.stageOf(this.c).key === "university") return this.dormSleep();
        return this.doAction("rest");
      default:
        return this.doAction(s.key, s.game);
    }
  }

  private petCat(cat: Cat): void {
    const day = R.day(this.c);
    if (this.save.petDay.day !== day) this.save.petDay = { day, count: 0 };
    cat.purr = 1.6;
    cat.root.rotation.y = Math.atan2(this.player!.root.position.x - cat.root.position.x, this.player!.root.position.z - cat.root.position.z);
    this.player!.emote("pick-up");
    this.player!.lookAt(cat.root.position.x, cat.root.position.z);
    this.engine.fx.emoji("💗", cat.root.position.clone().setY(0.9), 4);
    audio.play("note", 0.6, 1.5);
    this.save.pets += 1;
    const pos = cat.root.position;
    this.labels.say(["야옹~", "골골골…", "냐아❤", "미야옹!"][Math.floor(Math.random() * 4)], () => pos.clone().setY(1.3), 1.6);
    if (this.save.petDay.count < X.PET_DAILY_LIMIT) {
      this.save.petDay.count++;
      const before = this.c.fatigue;
      this.save.character = { ...this.c, fatigue: Math.max(0, before - X.PET_RELIEF) };
      if (before > 0) this.labels.float(`피로 -${before - this.c.fatigue}`, this.player!.root.position.clone().setY(this.player!.height + 0.5), "blue");
    }
    this.questEvent({ type: "pet" });
    this.afterChange();
  }

  /** 행동하기: 3D 무대로 옮겨 가서 진짜로 그 행동을 하는 미니게임 (휴식은 잠깐 자는 모습) */
  doAction(key: R.ActionKey, variant?: "memory"): void {
    const stage = R.stageOf(this.c);
    const action = key === "job" ? (R.canWork(this.c) ? R.JOB_ACTION : undefined) : stage.actions.find((a) => a.key === key);
    if (!action || !this.player || this.mode === "minigame") return;
    const act = makeActivity(stage.key, key, variant);
    const title = variant === "memory" ? "도서관 공부" : action.name;
    this.mode = "minigame";
    this.keys.clear();
    this.labels.hideAll(true);
    this.hud.show(false);
    if (act.game) audio.playMusic("bgm_minigame");
    else audio.play("sleep");
    const friendLook = this.world?.friend.look ?? LOOKS[1];
    const scene = new ActivityStage(this.engine, this.player, act.id, act.game, stage.key, friendLook);
    this.minigame = new MinigameView(act.game, title, act.help, scene, (grade) => {
      this.minigame = null;
      scene.dispose();
      this.hud.show(true);
      this.labels.hideAll(false);
      if (!act.game) {
        this.mode = "play";
        this.perform(key, "GOOD");
        return;
      }
      let g = grade;
      let lucky = "";
      if (this.save.luck && g !== "PERFECT") {
        g = R.upgradeGrade(g);
        lucky = `🍀 행운! ${grade} → ${g}`;
      }
      if (this.save.luck) this.save.luck = false;
      resultBanner(g, lucky);
      this.mode = "busy";
      setTimeout(() => {
        audio.playMusic(stage.key === "baby" ? "bgm_lullaby" : "bgm_day");
        this.perform(key, g, variant);
      }, 900);
    });
  }

  /** 동네 사람들과 쌓은 하트 합, 알바 횟수 (엔딩에 쓰인다) */
  lifeContext(): R.LifeContext {
    const hearts = X.RESIDENTS.reduce((t, r) => t + (this.save.hearts[r.id] ?? 0), 0);
    return { hearts, jobs: this.save.jobs };
  }

  private perform(key: R.ActionKey, grade: R.Grade, variant?: "memory"): void {
    const before = this.c;
    const stat = key === "job" ? null : (R.stageOf(before).actions.find((a) => a.key === key)?.stat ?? null);
    const bonus = stat && X.WEATHER[this.weather].stat === stat ? 1 : 0;
    if (key === "job") this.save.jobs += 1;
    const result = R.applyAction(before, key, grade, bonus, this.lifeContext());
    this.save.character = result.state;
    const p = this.player!;
    const head = () => p.root.position.clone().setY(p.height + 0.6);
    // 떠오르는 숫자
    let delay = 0;
    for (const [k, v] of Object.entries(result.gains)) {
      if (!v) continue;
      if (k === "fatigue") this.labels.float(`🔋 피로 ${v > 0 ? "+" : ""}${v}`, head(), v > 0 ? "pink" : "blue", delay);
      else {
        this.labels.float(`${R.STAT_ICONS[k as R.StatKey]} ${R.STAT_NAMES[k as R.StatKey]} +${v}`, head(), "", delay);
        this.hud.bump(k);
      }
      delay += 260;
    }
    this.labels.float(`+${result.xpGained} XP`, head(), "blue", delay);
    if (bonus) toast(X.WEATHER[this.weather].icon, "날씨 보너스", `${R.STAT_NAMES[stat!]} +1`, "mint");
    if (stat && result.grade) {
      const coins = X.COIN_FOR_GRADE[result.grade];
      this.save.coins += coins;
      this.labels.float(`+${coins} 코인`, head(), "gold", delay + 260);
      this.hud.bump("coins");
      if (result.grade === "PERFECT" || result.grade === "GREAT") {
        p.emote("emote-yes");
        this.engine.fx.emoji(result.grade === "PERFECT" ? "🌟" : "✨", head(), 6);
      } else if (result.grade === "BAD") p.emote("emote-no");
    }
    if (result.exhausted) {
      audio.play("exhausted");
      this.engine.kick(0.4);
    }
    audio.play("xp", 0.8);
    this.diary(result.message);
    if (R.level(result.state) > R.level(before)) {
      audio.play("jingle_levelup");
      this.engine.fx.sparkle(head(), 0x74c0fc, 30);
      toast("⬆️", "레벨 업!", `Lv.${R.level(result.state)} 달성`, "mint");
    }
    if (key === "job" && result.grade) {
      const pay = X.JOB_PAY[result.grade];
      this.save.coins += pay;
      this.labels.float(`☕ 알바비 +${pay} 코인`, head(), "gold big", delay + 260);
      this.hud.bump("coins");
      this.questEvent({ type: "job" });
    }
    if (variant === "memory") this.questEvent({ type: "memory" });
    this.questEvent({ type: "action", stat, grade: result.grade });
    this.checkAchievements(result);
    this.afterChange();

    const cards: P.Story[] = [];
    if (result.stageChanged) {
      const s = result.stageChanged;
      this.diary(`${s.icon} ${s.name}이(가) 되었다!`);
      if (s.key !== "university") {
        cards.push({ emblem: s.icon, title: `${s.name}이 되었어요!`, text: stageText(s.key), tone: "pink", jingle: "jingle_stage", confetti: true });
      }
    }
    if (result.admitted) {
      const c = this.c;
      const ending = R.ENDINGS_BY_KEY[c.ending!];
      const isNew = !this.save.endings[ending.key];
      this.save.endings[ending.key] ??= new Date().toISOString().slice(0, 10);
      this.diary(`🏫 ${c.university} ${c.major}에 입학했다!`);
      this.diary(`${ending.icon} 엔딩: ${ending.title}`);
      cards.push({ emblem: "🎓", title: "대학 합격!", text: `${c.university}\n${c.major}에 합격했어요!\n\n스탯 총합 ${R.STAT_KEYS.reduce((t, k) => t + c.stats[k], 0)}`, tone: "sky", jingle: "jingle_stage", confetti: true });
      cards.push({ emblem: ending.icon, title: ending.title, text: `${ending.description}${isNew ? "\n\n📖 새 엔딩을 도감에 기록했어요!" : ""}\n\n이제 캠퍼스에서 성적을 입력하며 대학 생활을 이어 가요.`, tone: "pink", jingle: "jingle_ending", confetti: true, big: true });
      this.persist();
    }
    const after = async () => {
      if (result.stageChanged) {
        await this.rebuildForNewStage(result.newDay);
      } else if (result.newDay) {
        await this.nightTransition();
      } else {
        this.engine.setSlot(R.slot(this.c));
        this.mode = "play";
      }
    };
    if (cards.length) P.storyQueue(this, cards, after);
    else void after();
  }

  private async nightTransition(): Promise<void> {
    this.mode = "busy";
    audio.play("jingle_night");
    await this.fade(() => {
      this.engine.setSlot("아침", true);
      if (this.player && this.world) this.player.root.position.copy(this.world.spawn);
      this.newDaySetup(false);
      this.refresh();
    }, `<div><span class="moon">🌙</span>${R.day(this.c)}일차 아침</div>`);
    this.mode = "play";
    const w = X.WEATHER[this.weather];
    toast(w.icon, `오늘의 날씨: ${w.name}`, w.text, "mint");
    this.maybeMorningEvent();
  }

  private async rebuildForNewStage(newDay: boolean): Promise<void> {
    this.mode = "busy";
    await this.fade(async () => {
      await this.loadWorld(this.c, true);
      this.newDaySetup(false);
      this.refresh();
    }, newDay ? `<div><span class="moon">🌙</span>${R.day(this.c)}일차 아침</div>` : "");
    this.mode = "play";
    if (newDay) this.maybeMorningEvent();
  }

  private dormSleep(): void {
    const turn = this.c.turn + (R.SLOTS.length - (this.c.turn % R.SLOTS.length));
    this.save.character = { ...this.c, turn, fatigue: 0 };
    this.diary("🛏️ 기숙사에서 푹 잤다.");
    this.checkAchievements(null);
    this.persist();
    void this.nightTransition();
  }

  // ---------------- 퀘스트 / 업적 ----------------
  questEvent(e: X.QuestEvent): void {
    const { quests, completed } = X.progressQuests(this.save.quests.list, e);
    this.save.quests.list = quests;
    for (const q of completed) {
      this.save.coins += q.reward;
      this.save.questsDone += 1;
      toast("📜", "퀘스트 완료!", `${q.text} (+${q.reward} 코인)`, "mint");
      audio.play("jingle_achievement", 0.7);
    }
    if (!this.save.quests.bonusClaimed && X.allDone(quests)) {
      this.save.quests.bonusClaimed = true;
      this.save.coins += X.ALL_QUESTS_BONUS;
      setTimeout(() => toast("🏆", "오늘의 퀘스트 올클리어!", `보너스 +${X.ALL_QUESTS_BONUS} 코인`, "pink"), 600);
      if (this.player) this.engine.fx.confetti(this.player.root.position.clone().setY(2), 40);
    }
    if (completed.length) this.hud.bump("coins");
  }

  checkAchievements(result: R.ActionResult | null): void {
    const keys = R.achievementsFor(this.c, result, this.save.courses.some((c) => c.assessments.some((a) => a.score !== null)));
    if (this.save.coins >= 200) keys.add("rich");
    if (Object.values(this.save.hearts).some((h) => h >= X.HEART_MAX)) keys.add("best_friend");
    if (this.save.pets >= 10) keys.add("pet_lover");
    if (this.save.questsDone >= 10) keys.add("quest_master");
    if (this.save.purchases >= 5) keys.add("shopper");
    if (this.save.jobs >= 5) keys.add("part_timer");
    if (X.DISTRICTS.every((d) => this.save.visited.includes(d.key))) keys.add("explorer");
    if (X.RESIDENTS.filter((r) => (this.save.hearts[r.id] ?? 0) >= 5).length >= 3) keys.add("popular");
    if (this.save.stories.length >= 3) keys.add("story");
    let delay = 0;
    for (const k of keys) {
      if (this.save.achievements[k]) continue;
      this.save.achievements[k] = new Date().toISOString().slice(0, 10);
      const a = R.ACHIEVEMENTS_BY_KEY[k];
      setTimeout(() => {
        toast("🏅", "업적 달성!", a.title, "");
        audio.play("jingle_achievement");
      }, delay);
      delay += 900;
    }
  }

  /** 저장하고 HUD를 다시 그린다 */
  afterChange(): void {
    if (this.save.character) this.checkAchievements(null);
    this.persist();
    this.refresh();
  }

  // ---------------- 친구 ----------------
  /** 말 거는 상대: 그 단계의 친구("stage") 또는 동네 사람 */
  npcInfo(id: string): { key: string; name: string; face: string; person: Person; line: (h: number) => string; resident?: X.Resident } {
    const w = this.world!;
    if (id === "stage" || !X.RESIDENTS_BY_ID[id]) {
      const f = X.FRIENDS[w.stage];
      const face: Record<string, string> = { mom: "👩", minjun: "👦", seoyeon: "👧", jiho: "🧑", yuna: "👩‍🎓", doyun: "🧑‍🎓" };
      return { key: f.id, name: f.name, face: face[f.id] ?? "🙂", person: w.npcs.stage ?? w.friend, line: (h) => X.friendLine(f, h) };
    }
    const r = X.RESIDENTS_BY_ID[id];
    return { key: r.id, name: r.name, face: r.face, person: w.npcs[id], resident: r, line: (h) => r.lines[X.heartTier(h)][Math.floor(Math.random() * 2)] };
  }

  private addNpcHearts(id: string, amount: number): { gained: number; reward: number; stories: X.ResidentStory[] } {
    const info = this.npcInfo(id);
    const before = this.save.hearts[info.key] ?? 0;
    const r = X.addHearts(before, amount);
    this.save.hearts[info.key] = r.hearts;
    this.save.coins += r.reward;
    const stories = info.resident ? X.storiesUnlocked(info.resident, before, r.hearts) : [];
    for (const st of stories) {
      this.save.coins += st.coins;
      this.save.stories.push(`${info.key}:${st.title}`);
      this.diary(`📖 ${info.name}의 이야기: ${st.title}`);
    }
    return { gained: r.hearts - before, reward: r.reward, stories };
  }

  friendTalk(id: string): { line: string; gained: number; reward: number; stories: X.ResidentStory[] } {
    const info = this.npcInfo(id);
    const day = R.day(this.c);
    let res = { gained: 0, reward: 0, stories: [] as X.ResidentStory[] };
    if (this.save.talkedDay[info.key] !== day) {
      this.save.talkedDay[info.key] = day;
      res = this.addNpcHearts(id, 1);
    }
    this.questEvent({ type: "talk" });
    info.person.emote("emote-yes");
    info.person.lookAt(this.player!.root.position.x, this.player!.root.position.z);
    if (res.gained) this.engine.fx.emoji("❤️", info.person.root.position.clone().setY(info.person.height + 0.4), 3);
    this.afterChange();
    return { line: info.line(this.save.hearts[info.key] ?? 0), ...res };
  }

  giveGift(id: string): { reward: number; stories: X.ResidentStory[] } {
    const info = this.npcInfo(id);
    this.save.inventory.gift = (this.save.inventory.gift ?? 0) - 1;
    const res = this.addNpcHearts(id, X.GIFT_HEARTS);
    this.diary(`🎁 ${info.name}에게 선물을 줬다. 하트 ${this.save.hearts[info.key]}개!`);
    info.person.emote("emote-yes");
    this.engine.fx.emoji("💝", info.person.root.position.clone().setY(info.person.height + 0.4), 8);
    audio.play("jingle_achievement", 0.7);
    this.afterChange();
    return { reward: res.reward, stories: res.stories };
  }

  // ---------------- 상점 / 가방 ----------------
  buy(key: string): string | null {
    const item = X.ITEMS_BY_KEY[key];
    if (this.save.coins < item.price) return "코인이 부족해요!";
    if (item.kind === "wearable" && this.save.owned.includes(key)) return "이미 가지고 있어요.";
    this.save.coins -= item.price;
    this.save.purchases += 1;
    if (item.kind === "wearable") this.save.owned.push(key);
    else this.save.inventory[key] = (this.save.inventory[key] ?? 0) + 1;
    this.diary(`${item.icon} ${item.name}을(를) 샀다.`);
    audio.play("xp", 0.9, 0.8);
    this.questEvent({ type: "buy" });
    this.afterChange();
    return null;
  }

  useItem(key: string): string {
    const item = X.ITEMS_BY_KEY[key];
    if ((this.save.inventory[key] ?? 0) <= 0) return "가지고 있지 않아요.";
    let msg = "";
    if (key in X.FATIGUE_RELIEF) {
      const before = this.c.fatigue;
      this.save.character = { ...this.c, fatigue: Math.max(0, before - X.FATIGUE_RELIEF[key]) };
      msg = `${item.name}! 피로 -${before - this.c.fatigue}`;
      this.engine.fx.sparkle(this.player!.root.position.clone().setY(1.2), 0x8ce99a);
    } else if (key === "charm") {
      if (this.save.luck) return "이미 행운 부적이 발동 중이에요.";
      this.save.luck = true;
      msg = "행운 부적 발동! 다음 미니게임 등급이 한 단계 올라가요.";
      this.engine.fx.emoji("🍀", this.player!.root.position.clone().setY(1.5), 5);
    } else {
      return "친구에게 말을 걸어서 줄 수 있어요.";
    }
    this.save.inventory[key] -= 1;
    audio.play("ui_ok");
    this.afterChange();
    return msg;
  }

  equip(key: string | null): void {
    this.save.equipped = key;
    this.player?.setHat(key);
    this.player?.emote("emote-yes");
    audio.play("choose");
    this.afterChange();
  }

  // ---------------- 성적 (대학) ----------------
  gradeXp(amount: number): void {
    const before = this.c;
    this.save.character = { ...before, xp: before.xp + amount };
    const after = this.c;
    if (this.player) this.labels.float(`+${amount} XP`, this.player.root.position.clone().setY(this.player.height + 0.6), "blue");
    audio.play("xp");
    if (R.universityYear(R.level(after)) > R.universityYear(R.level(before))) {
      setTimeout(() => {
        toast("🎓", "진급!", `${R.universityYear(R.level(after))}학년이 되었어요`, "pink");
        audio.play("jingle_levelup");
      }, 300);
      this.diary(`🎓 ${R.universityYear(R.level(after))}학년으로 진급했다!`);
    }
    this.checkAchievements(null);
  }

  // ---------------- 메뉴 ----------------
  open(what: string): void {
    if (this.mode !== "play") return;
    audio.play("ui_move");
    if (what === "bag") P.bagPanel(this);
    else if (what === "collection") P.collectionPanel(this);
    else if (what === "diary") P.diaryPanel(this);
    else if (what === "help") P.helpPanel(this);
    else if (what === "menu") P.menuPanel(this);
    else if (what === "mute") {
      this.save.settings.muted = !this.save.settings.muted;
      audio.setVolume(this.save.settings.volume, this.save.settings.muted);
      this.persist();
      this.refresh();
    }
  }
}

function stageText(key: R.StageKey): string {
  return {
    baby: "",
    kinder: "말도 잘하고 뛰어다닐 수도 있어요.\n이제 동네 유치원에 다녀요!",
    elementary: "책가방을 메고 학교에 가요.\n친구도 공부도 새로운 것투성이!",
    middle: "조금은 어른이 된 기분.\n동아리와 시험, 사춘기가 기다려요.",
    high: "꿈을 향한 마지막 3년!\n지금의 스탯이 진학할 대학을 정해요.",
    university: "",
  }[key];
}

function makeCoin(): THREE.Object3D {
  const g = new THREE.Group();
  const mat = new THREE.MeshStandardMaterial({ color: 0xffc531, emissive: 0xffa000, emissiveIntensity: 0.35, roughness: 0.3, metalness: 0.4 });
  const coin = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.32, 0.08, 24), mat);
  coin.rotation.x = Math.PI / 2;
  const rim = new THREE.Mesh(new THREE.TorusGeometry(0.32, 0.035, 8, 24), new THREE.MeshStandardMaterial({ color: 0xd99a00, roughness: 0.4 }));
  g.add(coin, rim);
  g.traverse((o) => ((o as THREE.Mesh).castShadow = true));
  return g;
}
function makeStar(): THREE.Object3D {
  const shape = new THREE.Shape();
  for (let i = 0; i < 10; i++) {
    const r = i % 2 ? 0.2 : 0.46;
    const a = (i / 10) * Math.PI * 2 + Math.PI / 2;
    if (i === 0) shape.moveTo(Math.cos(a) * r, Math.sin(a) * r);
    else shape.lineTo(Math.cos(a) * r, Math.sin(a) * r);
  }
  const geo = new THREE.ExtrudeGeometry(shape, { depth: 0.12, bevelEnabled: true, bevelSize: 0.04, bevelThickness: 0.04, bevelSegments: 2 });
  geo.center();
  const m = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ color: 0xfff176, emissive: 0xffd600, emissiveIntensity: 0.6, roughness: 0.3 }));
  m.castShadow = true;
  const g = new THREE.Group();
  g.add(m);
  return g;
}

function disposeTree(root: THREE.Object3D): void {
  root.traverse((o) => {
    const m = o as THREE.Mesh;
    if (m.isMesh && !(m as THREE.SkinnedMesh).isSkinnedMesh) {
      // 캐시된 GLTF와 공유하는 지오메트리는 지우지 않는다 (직접 만든 도형만)
      if (!m.geometry.userData.shared && m.geometry.type !== "BufferGeometry") m.geometry.dispose();
    }
  });
}

const PLACE_HINT: Record<X.DistrictKey, string> = {
  plaza: "게시판에서 오늘의 퀘스트를 확인해요",
  school: "공부하러 왔어요",
  park: "운동장 · 놀이터 · 연못",
  shops: "매점 · 빵집 · 카페",
  culture: "도서관 · 예술 코너",
  home: "우리 집이 있는 동네",
};

function areaBanner(icon: string, name: string, sub: string): void {
  document.querySelector(".area-banner")?.remove();
  const el = document.createElement("div");
  el.className = "area-banner";
  el.innerHTML = `<b>${icon} ${name}</b><span>${sub}</span>`;
  document.body.appendChild(el);
  setTimeout(() => el.remove(), 2700);
}
