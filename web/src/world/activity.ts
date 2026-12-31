// 미니게임 무대: 행동을 "진짜로" 하는 3D 장면. 동네와 떨어진 곳(ARENA)에 무대를 세우고 주인공을 데려와
// 책을 읽고, 공을 던지고, 블록을 쌓는 모습을 가까이서 보여 준다. 규칙은 core/minigames.ts 에 있다.
import * as THREE from "three";
import type { Engine } from "./engine";
import { Person, type Pose } from "./person";
import type { StageKey } from "../core/rules";
import type { ActivityId } from "../core/activities";
import {
  AwakeGame, CollectGame, MashGame, MemoryGame, OrderGame, PowerGame, QuizGame, ReactGame, RhythmGame, StackGame,
  TalkGame, TimingGame, type Minigame,
} from "../core/minigames";

export const ARENA = new THREE.Vector3(0, 0, -420);

type V3 = [number, number, number];
interface MatOpts {
  e?: number; // emissive
  ei?: number;
  r?: number;
  op?: number;
}
const matCache = new Map<string, THREE.MeshStandardMaterial>();
function M(c: number, o: MatOpts = {}): THREE.MeshStandardMaterial {
  const key = `${c}:${o.e ?? 0}:${o.ei ?? 0}:${o.r ?? 0.7}:${o.op ?? 1}`;
  let m = matCache.get(key);
  if (!m) {
    m = new THREE.MeshStandardMaterial({ color: c, roughness: o.r ?? 0.7, emissive: o.e ?? 0, emissiveIntensity: o.e ? (o.ei ?? 1) : 0, transparent: o.op !== undefined, opacity: o.op ?? 1 });
    matCache.set(key, m);
  }
  return m;
}
const BOX = new THREE.BoxGeometry(1, 1, 1);
function bx(parent: THREE.Object3D, c: number, pos: V3, size: V3, o?: MatOpts, own = false): THREE.Mesh {
  const m = new THREE.Mesh(BOX, own ? M(c, o).clone() : M(c, o));
  m.position.set(...pos);
  m.scale.set(...size);
  m.castShadow = m.receiveShadow = true;
  parent.add(m);
  return m;
}
function cyl(parent: THREE.Object3D, c: number, r: number, h: number, pos: V3, o?: MatOpts, rb = r, seg = 18): THREE.Mesh {
  const m = new THREE.Mesh(new THREE.CylinderGeometry(r, rb, h, seg), M(c, o));
  m.position.set(...pos);
  m.castShadow = m.receiveShadow = true;
  parent.add(m);
  return m;
}
function sph(parent: THREE.Object3D, c: number, r: number, pos: V3, o?: MatOpts): THREE.Mesh {
  const m = new THREE.Mesh(new THREE.SphereGeometry(r, 18, 12), M(c, o));
  m.position.set(...pos);
  m.castShadow = true;
  parent.add(m);
  return m;
}
const emojiTex = new Map<string, THREE.Texture>();
function emoji(e: string, size = 0.4): THREE.Sprite {
  let t = emojiTex.get(e);
  if (!t) {
    const c = document.createElement("canvas");
    c.width = c.height = 96;
    const g = c.getContext("2d")!;
    g.font = "78px 'Segoe UI Emoji','Apple Color Emoji','Noto Color Emoji',sans-serif";
    g.textAlign = "center";
    g.textBaseline = "middle";
    g.fillText(e, 48, 54);
    t = new THREE.CanvasTexture(c);
    t.colorSpace = THREE.SRGBColorSpace;
    emojiTex.set(e, t);
  }
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: t, transparent: true, depthWrite: false }));
  s.scale.setScalar(size);
  return s;
}
/** 캔버스에 그린 평면 (책장·공책·카드 그림) */
function canvasPlane(w: number, h: number, px = 256, draw?: (g: CanvasRenderingContext2D, W: number, H: number) => void): { mesh: THREE.Mesh; redraw: (f: (g: CanvasRenderingContext2D, W: number, H: number) => void) => void } {
  const c = document.createElement("canvas");
  c.width = px;
  c.height = Math.round((px * h) / w);
  const g = c.getContext("2d")!;
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = 4;
  const mesh = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshStandardMaterial({ map: tex, roughness: 0.9 }));
  mesh.receiveShadow = true;
  const redraw = (f: (g: CanvasRenderingContext2D, W: number, H: number) => void) => {
    g.clearRect(0, 0, c.width, c.height);
    f(g, c.width, c.height);
    tex.needsUpdate = true;
  };
  if (draw) redraw(draw);
  return { mesh, redraw };
}
const FONT = "'Malgun Gothic','Apple SD Gothic Neo',sans-serif";

interface Ctx {
  engine: Engine;
  player: Person;
  stage: StageKey;
  friendLook: string;
  root: THREE.Group;
  night: number;
}
interface Built {
  cam: { pos: V3; look: V3 };
  /** 주인공이 걷는 중이면 { moving, running } 을 돌려준다 */
  update: (dt: number) => { moving: boolean; running?: boolean } | void;
  /** 몸 자세가 적용된 뒤: 손에 든 물건을 손 위치에 맞춘다 */
  late?: (dt: number) => void;
  pick?: (ray: THREE.Raycaster) => number | null;
}
const UP = new THREE.Vector3(0, 1, 0);
type Arms = Pick<Pose, "armL" | "armLz" | "armR" | "armRz">;

/** 무대 하나 */
export class ActivityStage {
  readonly root = new THREE.Group();
  private built: Built;
  private saved: { parent: THREE.Object3D | null; pos: THREE.Vector3; rot: number };
  private extras: THREE.Object3D[] = [];
  private light: THREE.PointLight;
  private fill: THREE.PointLight;
  private t = 0;
  fx: { obj: THREE.Object3D; vel: THREE.Vector3; life: number; spin?: number; grav?: number }[] = [];

  constructor(private engine: Engine, private player: Person, readonly id: ActivityId, readonly game: Minigame | null, stage: StageKey, friendLook: string) {
    this.root.position.copy(ARENA);
    engine.scene.add(this.root);
    this.saved = { parent: player.root.parent, pos: player.root.position.clone(), rot: player.root.rotation.y };
    this.root.add(player.root);
    player.root.position.set(0, 0, 0);
    player.root.rotation.y = 0;
    const night = engine.nightness;
    // 무대 조명: 밤에는 따뜻한 조명이 무대를 밝힌다
    this.light = new THREE.PointLight(0xffe0b8, 6 + night * 26, 14, 1.6);
    this.light.position.set(1.5, 3.2, 2.5);
    this.fill = new THREE.PointLight(0x9fb8ff, 2 + night * 8, 12, 1.8);
    this.fill.position.set(-2.5, 2.4, 1.5);
    this.root.add(this.light, this.fill);
    const ctx: Ctx = { engine, player, stage, friendLook, root: this.root, night };
    this.built = BUILD[id](ctx, game as never, this);
    const toWorld = (v: V3) => new THREE.Vector3(...v).add(ARENA);
    engine.cine = { pos: toWorld(this.built.cam.pos), look: toWorld(this.built.cam.look) };
  }

  /** 무대 안에서 카메라를 옮긴다 (달리기·줍기처럼 따라갈 때) */
  setCam(pos: V3, look: V3): void {
    this.engine.cine = { pos: new THREE.Vector3(...pos).add(ARENA), look: new THREE.Vector3(...look).add(ARENA) };
  }
  /** 주인공 몸에 붙이는 소품 (끝나면 뗀다) */
  attach(obj: THREE.Object3D, parent: THREE.Object3D = this.player.root): THREE.Object3D {
    parent.add(obj);
    this.extras.push(obj);
    return obj;
  }
  // ---------------- 손과 몸의 위치 (무대 좌표) ----------------
  private arms = new Map<Person, Partial<Arms>>();
  /** 손바닥 위치 */
  hand(side: "L" | "R", who: Person = this.player): THREE.Vector3 {
    return this.root.worldToLocal(who.handWorld(side));
  }
  /** 두 손 가운데 */
  hands(who: Person = this.player): THREE.Vector3 {
    return this.hand("L", who).add(this.hand("R", who)).multiplyScalar(0.5);
  }
  /** 보는 방향 (수평) */
  forward(who: Person = this.player): THREE.Vector3 {
    const a = who.root.rotation.y;
    return new THREE.Vector3(Math.sin(a), 0, Math.cos(a));
  }
  /** 왼손(armL) 쪽 옆 방향 */
  sideL(who: Person = this.player): THREE.Vector3 {
    const a = who.root.rotation.y;
    return new THREE.Vector3(-Math.cos(a), 0, Math.sin(a));
  }
  /** 입 위치 (얼굴 앞) */
  mouth(who: Person = this.player): THREE.Vector3 {
    const h = this.root.worldToLocal(who.headGroup.getWorldPosition(new THREE.Vector3()));
    return h.addScaledVector(UP, who.size.head * 0.3).addScaledVector(this.forward(who), who.size.head * 0.45);
  }
  /** 손 하나를 target 으로 뻗은 자세 (지난 프레임의 답에서 이어서 찾는다) */
  reach(side: "L" | "R", target: THREE.Vector3, base: Partial<Pose>, who: Person = this.player): Partial<Pose> {
    const ka = side === "L" ? "armL" : "armR";
    const kz = side === "L" ? "armLz" : "armRz";
    const mem = this.arms.get(who) ?? {};
    const start = { ...base, [ka]: mem[ka] ?? base[ka] ?? -1, [kz]: mem[kz] ?? base[kz] ?? 0 };
    const r = who.reach(side, this.root.localToWorld(target.clone()), start);
    this.arms.set(who, { ...mem, [ka]: r.arm, [kz]: r.armZ });
    return { ...base, [ka]: r.arm, [kz]: r.armZ };
  }
  /** 두 손으로 물건 양옆을 잡는 자세 (half: 가운데에서 손까지) */
  grip(center: THREE.Vector3, half: number, base: Partial<Pose>, who: Person = this.player): Partial<Pose> {
    const sl = this.sideL(who);
    const a = this.reach("L", center.clone().addScaledVector(sl, half), base, who);
    return this.reach("R", center.clone().addScaledVector(sl, -half), a, who);
  }

  /** 튀어 오르는 이모지·조각 */
  burst(e: string, at: THREE.Vector3, count = 5, size = 0.35): void {
    for (let i = 0; i < count; i++) {
      const s = emoji(e, size);
      s.position.copy(at).add(new THREE.Vector3((Math.random() - 0.5) * 0.4, Math.random() * 0.2, (Math.random() - 0.5) * 0.4));
      this.root.add(s);
      this.fx.push({ obj: s, vel: new THREE.Vector3((Math.random() - 0.5) * 1.2, 1.2 + Math.random(), (Math.random() - 0.5) * 0.8), life: 1.1, grav: 0 });
    }
  }
  /** 떨어지는 물체 (부서진 송판·떨어진 블록) */
  toss(obj: THREE.Object3D, vel: THREE.Vector3, spin = 4, life = 1.6): void {
    this.fx.push({ obj, vel, life, spin, grav: 9 });
  }

  update(dt: number): void {
    this.t += dt;
    const m = this.built.update(dt);
    this.player.update(dt, m ? m.moving : false, m ? !!m.running : false);
    this.root.updateMatrixWorld(true);
    this.built.late?.(dt);
    for (const p of this.fx) {
      p.life -= dt;
      p.vel.y -= (p.grav ?? 0) * dt;
      p.obj.position.addScaledVector(p.vel, dt);
      if (p.spin) {
        p.obj.rotation.x += p.spin * dt;
        p.obj.rotation.z += p.spin * 0.6 * dt;
      }
      if (p.obj instanceof THREE.Sprite) (p.obj.material as THREE.SpriteMaterial).opacity = Math.min(1, p.life * 2);
      if (p.life <= 0) {
        p.obj.removeFromParent();
        free(p.obj);
      }
    }
    this.fx = this.fx.filter((p) => p.life > 0);
  }

  /** 마우스로 고르기 (기억력 카드) */
  pick(ndc: THREE.Vector2): number | null {
    if (!this.built.pick) return null;
    const ray = new THREE.Raycaster();
    ray.setFromCamera(ndc, this.engine.camera);
    return this.built.pick(ray);
  }

  dispose(): void {
    const p = this.player;
    p.pose = null;
    const held = [...p.handL.children, ...p.handR.children];
    p.hold("L", null);
    p.hold("R", null);
    for (const e of this.extras) e.removeFromParent();
    this.saved.parent?.add(p.root);
    p.root.position.copy(this.saved.pos);
    p.root.rotation.y = this.saved.rot;
    this.root.removeFromParent();
    // 무대가 만든 것만 해제한다 (공용 상자·캐시된 재질·이모지 그림·사람 몸은 그대로)
    for (const o of [this.root, ...held, ...this.extras, ...this.fx.map((f) => f.obj)]) free(o);
    this.fx = [];
    this.engine.cine = null;
  }
}

/** 무대가 만든 지오메트리·재질·그림을 해제한다. 사람(userData.person)과 공용 자원은 건너뛴다 */
function free(o: THREE.Object3D): void {
  if (o.userData.person) return;
  const cached = new Set<THREE.Material>(matCache.values());
  const tex = new Set<THREE.Texture>(emojiTex.values());
  const walk = (n: THREE.Object3D) => {
    if (n.userData.person) return;
    const m = n as THREE.Mesh;
    if (m.geometry && m.geometry !== BOX && !(n instanceof THREE.Sprite)) m.geometry.dispose();
    const ms = Array.isArray(m.material) ? m.material : m.material ? [m.material] : [];
    for (const mt of ms) {
      if (cached.has(mt)) continue;
      const map = (mt as THREE.MeshStandardMaterial).map;
      if (map && !tex.has(map)) map.dispose();
      mt.dispose();
    }
    for (const ch of n.children) walk(ch);
  };
  walk(o);
}

// ---------------- 공통 무대 ----------------
function room(r: THREE.Group, floor: number, wall: number, w = 9, d = 8, trim = 0xff6b1a): void {
  bx(r, floor, [0, -0.02, 0], [w, 0.04, d]);
  bx(r, wall, [0, 1.6, -d / 2], [w, 3.2, 0.12]);
  bx(r, wall, [-w / 2, 1.6, 0], [0.12, 3.2, d]);
  bx(r, trim, [0, 0.08, -d / 2 + 0.07], [w, 0.12, 0.02]);
}
function outdoor(r: THREE.Group, ground: number, size = 30): void {
  const g = new THREE.Mesh(new THREE.CircleGeometry(size, 40), M(ground, { r: 0.95 }));
  g.rotation.x = -Math.PI / 2;
  g.receiveShadow = true;
  r.add(g);
  // 둘레의 나무들 (배경)
  for (let i = 0; i < 14; i++) {
    const a = (i / 14) * Math.PI * 2;
    const x = Math.cos(a) * (9 + (i % 3)), z = Math.sin(a) * (9 + (i % 2) * 2) - 2;
    if (z > 3) continue;
    cyl(r, 0x6b4a32, 0.15, 1.4, [x, 0.7, z]);
    sph(r, [0x3f8a3a, 0x4c9a42, 0x2f7a3a][i % 3], 1.1, [x, 2.0, z]);
  }
}
/** 몸 높이: 서 있기·바닥에 앉기·의자에 앉기에 따라 가슴·머리 높이 */
function body(p: Person, posture: "stand" | "sit" | "chair" = "stand") {
  const d = p.size;
  const drop = posture === "sit" ? d.leg - d.limb * 0.55 : posture === "chair" ? d.leg * 0.42 : 0;
  const hip = d.leg - drop;
  return { hip, chest: hip + d.torso * 0.6, head: hip + d.torso + d.head * 0.62, hand: hip + d.torso - d.limb * 0.5 - d.arm, top: hip + d.torso + d.head * 1.15, d };
}
function chairAt(r: THREE.Object3D, x: number, z: number, seat: number, rotY = 0, color = 0x5a3e2b): void {
  const g = new THREE.Group();
  g.position.set(x, 0, z);
  g.rotation.y = rotY;
  bx(g, color, [0, seat - 0.03, 0], [0.42, 0.06, 0.42]);
  bx(g, color, [0, seat + 0.25, -0.19], [0.42, 0.5, 0.05]);
  for (const sx of [-0.18, 0.18]) for (const sz of [-0.18, 0.18]) bx(g, 0x2a2f37, [sx, (seat - 0.06) / 2, sz], [0.04, seat - 0.06, 0.04]);
  r.add(g);
}
function desk(r: THREE.Object3D, x: number, z: number, top: number, w = 1.1, d = 0.6, color = 0x8a6a4a): THREE.Group {
  const g = new THREE.Group();
  g.position.set(x, 0, z);
  bx(g, color, [0, top - 0.025, 0], [w, 0.05, d]);
  for (const sx of [-w / 2 + 0.05, w / 2 - 0.05]) for (const sz of [-d / 2 + 0.05, d / 2 - 0.05]) bx(g, 0x2a2f37, [sx, (top - 0.05) / 2, sz], [0.05, top - 0.05, 0.05]);
  r.add(g);
  return g;
}
function npc(c: Ctx, look: string, stage: StageKey, pos: V3, rotY: number, role: string | null = null): Person {
  const p = new Person(look, stage, "idle", role);
  p.root.userData.person = true;
  p.root.position.set(...pos);
  p.root.rotation.y = rotY;
  c.root.add(p.root);
  return p;
}

/** 음표가 판정 지점으로 날아오는 길 (리듬 게임 공통) */
function noteLanes(c: Ctx, g: RhythmGame, hits: THREE.Vector3[], dir: THREE.Vector3, icons: string[], dist = 2.2, ringColor = 0xff6b1a): (dt: number) => void {
  const notes = g.notes.map((_, i) => {
    const s = emoji(icons[g.lanes[i] % icons.length], 0.32);
    s.visible = false;
    c.root.add(s);
    return s;
  });
  const rings = hits.map((h, i) => {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(0.17, 0.025, 8, 28), M(ringColor, { e: ringColor, ei: 0.8 }).clone());
    ring.position.copy(h);
    ring.lookAt(h.clone().add(dir));
    c.root.add(ring);
    const line = new THREE.Mesh(new THREE.BoxGeometry(0.02, 0.02, dist), M(0xffffff, { op: 0.25 }));
    line.position.copy(h).addScaledVector(dir, dist / 2);
    line.lookAt(h);
    c.root.add(line);
    void i;
    return ring;
  });
  const flash = hits.map(() => 0);
  let lastJudged = 0;
  return (dt) => {
    g.notes.forEach((n, i) => {
      const s = notes[i];
      const left = n - g.time;
      const j = g.judged[i];
      s.visible = j === null && left < RhythmGame.LEAD + 0.1 && left > -0.25;
      if (s.visible) s.position.copy(hits[g.lanes[i]]).addScaledVector(dir, (left / RhythmGame.LEAD) * dist);
    });
    const judged = g.judged.filter((x) => x !== null).length;
    if (judged !== lastJudged) {
      lastJudged = judged;
      if (g.last && g.last !== "MISS") flash[g.lastLane] = 1;
    }
    rings.forEach((r, i) => {
      flash[i] = Math.max(0, flash[i] - dt * 4);
      r.scale.setScalar(1 + flash[i] * 0.6);
      (r.material as THREE.MeshStandardMaterial).emissiveIntensity = 0.6 + flash[i] * 2.5;
    });
  };
}

// ---------------- 무대별 ----------------
type Builder<G> = (c: Ctx, g: G, s: ActivityStage) => Built;
const BUILD: Record<ActivityId, Builder<never>> = {
  // 아기: 그림책 읽기. 등 뒤에서 책장을 보여 준다. 반짝이는 손가락(줄)이 초록 단어에 오면 Space → 책장 넘기기
  read: ((c: Ctx, g: TimingGame, s: ActivityStage) => {
    room(c.root, 0x8a6a8a, 0x5a6a9a);
    rug(c.root);
    const p = c.player;
    p.root.rotation.y = Math.PI; // 벽 쪽(책)을 본다
    const b = body(p, "sit");
    // 책은 두 손에 들려 있다: 손이 책 양옆을 잡고, 책은 손 사이에서 얼굴을 향한다
    const book = new THREE.Group();
    c.root.add(book);
    const W = 0.24, H = 0.2;
    bx(book, 0xd8342c, [0, 0, -0.008], [W * 2 + 0.03, H + 0.03, 0.012]);
    const pics = ["🐻", "🐰", "🌈", "🚗", "🐳", "🌻"];
    const pageL = canvasPlane(W, H, 200);
    const pageR = canvasPlane(W, H, 200);
    pageL.mesh.position.set(-W / 2, 0, 0.002);
    pageR.mesh.position.set(W / 2, 0, 0.002);
    book.add(pageL.mesh, pageR.mesh);
    const drawPages = (k: number) => {
      pageL.redraw((x, Wd, Hd) => {
        x.fillStyle = "#fffaf0";
        x.fillRect(0, 0, Wd, Hd);
        x.font = `${Hd * 0.62}px 'Segoe UI Emoji',sans-serif`;
        x.textAlign = "center";
        x.textBaseline = "middle";
        x.fillText(pics[k % pics.length], Wd / 2, Hd / 2 + 6);
      });
      pageR.redraw((x, Wd, Hd) => {
        x.fillStyle = "#fffaf0";
        x.fillRect(0, 0, Wd, Hd);
        x.fillStyle = "#c9c1b0";
        for (let i = 0; i < 3; i++) for (let w = 0; w < 5; w++) x.fillRect(14 + w * 36, Hd * (0.25 + i * 0.25) - 5, 28, 10);
      });
    };
    drawPages(0);
    // 읽는 손가락(빛) + 초록 단어
    const zone = bx(pageR.mesh, 0x2fd18b, [0, 0, 0.003], [1, 0.035, 0.002], { e: 0x1fd18b, ei: 0.8 }, true);
    const finger = sph(pageR.mesh, 0xffd23f, 0.012, [0, 0, 0.01], { e: 0xffb703, ei: 3 });
    const flip = canvasPlane(W, H, 64, (x, Wd, Hd) => {
      x.fillStyle = "#fffaf0";
      x.fillRect(0, 0, Wd, Hd);
    });
    const hinge = new THREE.Group();
    hinge.add(flip.mesh);
    flip.mesh.position.x = W / 2;
    flip.mesh.position.z = 0.004;
    (flip.mesh.material as THREE.MeshStandardMaterial).side = THREE.DoubleSide;
    hinge.visible = false;
    book.add(hinge);
    let round = 0;
    let flipT = 1;
    const rowY = (r: number) => H / 2 - H * (0.25 + (r % 3) * 0.25);
    const spot = new THREE.Vector3(0, b.hand + 0.14, 0).addScaledVector(s.forward(), 0.24);
    return {
      // 옆에서 책과 얼굴을 함께 본다
      cam: {
        pos: spot.clone().addScaledVector(s.forward(), -0.05).addScaledVector(s.sideL(), -0.85).setY(b.head + 0.5).toArray() as [number, number, number],
        look: spot.toArray() as [number, number, number],
      },
      update(dt: number) {
        zone.scale.x = TimingGame.ZONE * W;
        zone.position.set((g.target - 0.5) * W, rowY(g.round), 0.003);
        finger.position.set((g.needle - 0.5) * W, rowY(g.round) + 0.004, 0.01);
        finger.visible = g.pause <= 0;
        // 책장을 넘길 때 오른손이 살짝 들린다
        const lift = flipT < 1 ? Math.sin(flipT * Math.PI) * 0.05 : 0;
        p.pose = s.grip(spot.clone().add(new THREE.Vector3(0, lift, 0)), W + 0.01, { sit: 1, headX: 0.45, headY: (g.needle - 0.5) * 0.25 });
        if (g.round !== round) {
          round = g.round;
          flipT = 0;
          hinge.visible = true;
          if (g.last === "PERFECT") s.burst("⭐", new THREE.Vector3(0, b.head + 0.3, 0.2), 4, 0.18);
          if (g.last !== "MISS") s.burst("🎵", new THREE.Vector3(0, b.head + 0.3, 0.2), 2, 0.16);
        }
        if (flipT < 1) {
          flipT = Math.min(1, flipT + dt * 2.4);
          hinge.rotation.y = -flipT * Math.PI;
          if (flipT >= 1) {
            hinge.visible = false;
            drawPages(round);
          }
        }
      },
      late() {
        book.position.copy(s.hands());
        book.lookAt(c.root.localToWorld(s.mouth().add(new THREE.Vector3(0, 0.06, 0))));
      },
    };
  }) as Builder<never>,

  // 아기: 우유 마시기. Space 연타 → 젖병이 기울고 우유가 줄어든다
  drink: ((c: Ctx, g: MashGame, s: ActivityStage) => {
    room(c.root, 0x8a6a8a, 0x5a6a9a);
    rug(c.root);
    const p = c.player;
    p.root.rotation.y = -0.5;
    // 두 손으로 젖병을 잡고 입에 문다
    const bottle = new THREE.Group();
    cyl(bottle, 0xffffff, 0.045, 0.16, [0, 0, 0], { op: 0.55, r: 0.1 });
    const milk = cyl(bottle, 0xfffbf0, 0.04, 0.15, [0, 0, 0], { r: 0.4 });
    cyl(bottle, 0x7fc8ff, 0.048, 0.03, [0, 0.085, 0]);
    cyl(bottle, 0xffc2a8, 0.018, 0.05, [0, 0.12, 0], undefined, 0.03);
    c.root.add(bottle);
    const b = body(p, "sit");
    let last = 0;
    let gulp = 0;
    let ratio = 0;
    return {
      cam: { pos: [0.9, b.head + 0.25, 1.05], look: [0, b.head - 0.08, 0] },
      update(dt: number) {
        ratio = g.ratio;
        if (g.count !== last) {
          last = g.count;
          gulp = 1;
          if (g.count % 6 === 0) s.burst("💧", s.mouth().add(new THREE.Vector3(0, 0.12, 0)), 2, 0.14);
        }
        gulp = Math.max(0, gulp - dt * 6);
        milk.scale.y = Math.max(0.05, 1 - ratio);
        milk.position.y = -0.075 * ratio;
        if (g.done && ratio >= 1) {
          p.pose = { sit: 1, armL: -2.6, armR: -2.6, armLz: 0.3, armRz: 0.3 };
          return;
        }
        // 다 마셔 갈수록 고개를 젖히고 젖병을 높이 든다
        const head = -0.15 - ratio * 0.3 - gulp * 0.05;
        const m = s.mouth();
        const spot = m.addScaledVector(s.forward(), 0.12).add(new THREE.Vector3(0, 0.02 + ratio * 0.05, 0));
        p.pose = s.grip(spot, 0.05, { sit: 1, headX: head });
      },
      late() {
        if (g.done && ratio >= 1) {
          bottle.position.copy(new THREE.Vector3(0.2, 0.05, 0.2));
          bottle.rotation.set(0, 0, Math.PI / 2);
          return;
        }
        bottle.position.copy(s.hands());
        const dir = s.mouth().sub(bottle.position).normalize();
        bottle.quaternion.setFromUnitVectors(UP, dir);
      },
    };
  }) as Builder<never>,

  // 아기: 옹알이 노래. 음표가 입 앞 원에 닿을 때 Space
  sing: ((c: Ctx, g: RhythmGame, s: ActivityStage) => {
    room(c.root, 0x8a6a8a, 0x5a6a9a);
    rug(c.root);
    const p = c.player;
    const b = body(p, "sit");
    p.root.rotation.y = 0.5;
    // 장난감 실로폰
    [0xff5a5a, 0xffa23a, 0xffe14d, 0x7ddc4c, 0x4cb4ff, 0xa86cff].forEach((col, i) => bx(c.root, col, [-0.35 + i * 0.07, 0.03, 0.35], [0.055, 0.03, 0.2 - i * 0.02]));
    const hit = new THREE.Vector3(0.32, b.head + 0.05, 0.25);
    const lanes = noteLanes(c, g, [hit], new THREE.Vector3(1, 0.15, 0).normalize(), ["🎵", "🎶"], 1.6);
    let bounce = 0;
    let judged = 0;
    return {
      cam: { pos: [1.0, b.head + 0.35, 1.5], look: [0.55, b.head - 0.05, 0.1] },
      update(dt: number) {
        lanes(dt);
        const n = g.judged.filter((x) => x !== null).length;
        if (n !== judged) {
          judged = n;
          if (g.last && g.last !== "MISS") {
            bounce = 1;
            s.burst(g.last === "PERFECT" ? "💖" : "🎵", hit.clone(), 2, 0.16);
          }
        }
        bounce = Math.max(0, bounce - dt * 3);
        p.pose = { sit: 1, armL: -0.6 - bounce * 1.6, armR: -0.6 - bounce * 1.6, armLz: 0.4 + bounce * 0.4, armRz: 0.4 + bounce * 0.4, headX: -0.15 - bounce * 0.2, headY: Math.sin(g.time * 4) * 0.12, bodyY: bounce * 0.04 };
      },
    };
  }) as Builder<never>,

  // 아기: 까꿍 놀이. 엄마가 얼굴을 가렸다가 ‘까꿍!’ 하는 순간 Space → 까르르
  peekaboo: ((c: Ctx, g: ReactGame, s: ActivityStage) => {
    room(c.root, 0x8a6a8a, 0x5a6a9a);
    rug(c.root);
    const p = c.player;
    const b = body(p, "sit");
    p.root.rotation.y = Math.PI / 2;
    const mom = npc(c, c.friendLook, "university", [0.85, 0, 0], -Math.PI / 2, "mom");
    let round = 0;
    let laugh = 0;
    return {
      cam: { pos: [0.4, 1.1, 1.9], look: [0.4, 0.55, 0] },
      update(dt: number) {
        mom.update(dt, false);
        const kneel = { lean: 0.35, bodyY: -0.45, headX: 0.15 };
        // 가릴 때는 엄마 두 손이 진짜로 얼굴을 덮는다
        mom.pose = g.visible
          ? { ...kneel, armL: -1.2, armR: -1.2, armLz: 1.1, armRz: 1.1, headX: 0.1 }
          : s.grip(s.mouth(mom).addScaledVector(s.forward(mom), 0.03).add(new THREE.Vector3(0, 0.05, 0)), 0.05, kneel, mom);
        if (g.round !== round) {
          round = g.round;
          if (g.last !== "MISS") {
            laugh = 1;
            s.burst(g.last === "PERFECT" ? "😆" : "😊", new THREE.Vector3(0, b.top + 0.1, 0), 3, 0.2);
          } else s.burst("❓", new THREE.Vector3(0, b.top + 0.1, 0), 1, 0.2);
        }
        laugh = Math.max(0, laugh - dt * 1.5);
        p.pose = { sit: 1, armL: -0.6 - laugh * 1.8, armR: -0.6 - laugh * 1.8, armLz: 0.3 + laugh * 0.5, armRz: 0.3 + laugh * 0.5, bodyY: Math.abs(Math.sin(laugh * 12)) * 0.05 * laugh, headX: -0.1 - laugh * 0.2 };
      },
    };
  }) as Builder<never>,

  // 유치원: 블록 쌓기
  stack: ((c: Ctx, g: StackGame, s: ActivityStage) => {
    room(c.root, 0x6a8ab0, 0xe8c46a, 9, 8, 0x1f5eff);
    rug(c.root);
    const p = c.player;
    const b = body(p, "stand");
    p.root.rotation.y = 0;
    const UNIT = 0.34;
    const H = 0.1;
    const base = new THREE.Vector3(0, 0, 0.35);
    p.root.position.set(0, 0, base.z - 0.3);
    const colors = [0xff5d5d, 0xffd23f, 0x4dabf7, 0x69db7c, 0xb197fc, 0xff922b, 0x1fd18b];
    // 장난감 바구니 (다음 블록을 꺼내는 곳)
    const basket = new THREE.Vector3(-0.32, 0, base.z - 0.45);
    cyl(c.root, 0xff9ec4, 0.16, 0.14, [basket.x, 0.07, basket.z], undefined, 0.13);
    for (let i = 0; i < 3; i++) bx(c.root, colors[(i + 3) % colors.length], [basket.x - 0.05 + i * 0.05, 0.13, basket.z], [0.09, 0.06, 0.09]);
    bx(c.root, colors[0], [base.x, H / 2, base.z], [UNIT, H, UNIT * 0.9]);
    const moving = bx(c.root, colors[1], [0, 0, base.z], [UNIT, H, UNIT * 0.9], undefined, true);
    const falling: { m: THREE.Mesh; y: number }[] = [];
    let drops = 0;
    let dropY = 0;
    return {
      cam: { pos: [0.75, Math.max(1.1, b.head + 0.45), 1.9], look: [0, 0.45, 0.2] },
      update(dt: number) {
        const top = g.top;
        const y = H * g.tower.length + H / 2;
        if (g.drops !== drops) {
          drops = g.drops;
          const tb = g.tower[g.tower.length - 1];
          if (g.last !== "MISS") {
            // 손에서 놓은 블록이 제자리로 툭 떨어진다
            const m = bx(c.root, colors[drops % colors.length], [base.x + tb.x * UNIT, dropY, base.z], [tb.w * UNIT, H, UNIT * 0.9]);
            falling.push({ m, y: H * (g.tower.length - 1) + H / 2 });
            if (g.last === "PERFECT") s.burst("✨", new THREE.Vector3(base.x + tb.x * UNIT, y + 0.1, base.z), 3, 0.15);
          }
          if (g.fell) {
            const piece = bx(c.root, colors[drops % colors.length], [base.x + g.fell.x * UNIT, dropY, base.z], [g.fell.w * UNIT, H, UNIT * 0.9]);
            s.toss(piece, new THREE.Vector3(Math.sign(g.fell.x - top.x || 1) * 0.8, 0.5, 0.4), 5, 1.2);
          }
        }
        for (const f of falling) f.m.position.y = Math.max(f.y, f.m.position.y - dt * 3);
        // 블록을 들 자리: 탑 위. 놓은 뒤에는 바구니에서 새 블록을 꺼내 온다
        const hold = new THREE.Vector3(base.x + g.x * UNIT, y + 0.14 + Math.sin(g.time * 6) * 0.01, base.z);
        const k = g.pause > 0 ? 1 - g.pause / StackGame.PAUSE : 1;
        const pick = basket.clone().add(new THREE.Vector3(0, 0.16, 0));
        let target: THREE.Vector3;
        if (k < 0.45) target = pick.clone().lerp(hold, 0.4 * (1 - k / 0.45));
        else target = pick.clone().lerp(hold, (k - 0.45) / 0.55);
        moving.visible = !g.done && k >= 0.45;
        moving.material = M(colors[(drops + 1) % colors.length]);
        moving.scale.x = top.w * UNIT;
        // 블록을 따라 옆으로 걸음을 옮긴다
        const wantX = Math.max(-0.5, Math.min(0.5, target.x * 0.7));
        p.root.position.x += (wantX - p.root.position.x) * Math.min(1, dt * 8);
        const reachDown = Math.max(0, b.hand + 0.1 - target.y);
        p.pose = s.grip(target, (top.w * UNIT) / 2 + 0.015, { lean: Math.min(0.6, reachDown * 1.4), bodyY: -Math.min(0.12, reachDown * 0.3), headX: 0.25 });
        if (!g.done) dropY = target.y;
      },
      late() {
        if (moving.visible) moving.position.copy(s.hands());
      },
    };
  }) as Builder<never>,

  // 유치원: 놀이터 달리기. ←→ 연타만큼 깃발 쪽으로 달려간다
  run: ((c: Ctx, g: MashGame, s: ActivityStage) => {
    outdoor(c.root, 0x5aa845);
    // 흙 트랙 + 깃발 + 놀이터
    bx(c.root, 0xc49a6c, [0, 0.01, 0], [9, 0.02, 1.4]);
    for (let x = -4; x <= 4; x += 1) bx(c.root, 0xffffff, [x, 0.025, 0.7], [0.5, 0.01, 0.05]);
    cyl(c.root, 0xdddddd, 0.03, 1.3, [3.6, 0.65, 0]);
    const flag = bx(c.root, 0xff3b3b, [3.82, 1.15, 0], [0.42, 0.28, 0.02]);
    bx(c.root, 0xff6b6b, [-2, 0.6, -3], [1.0, 1.2, 1.0]);
    const slide = bx(c.root, 0xffd43b, [-2, 0.55, -1.9], [0.7, 0.08, 1.8]);
    slide.rotation.x = -0.55;
    const p = c.player;
    p.root.rotation.y = Math.PI / 2;
    p.root.position.x = -3.6;
    let last = 0;
    let speed = 0;
    let ended = false;
    return {
      cam: { pos: [-3.6, 1.6, 3.6], look: [-3.6, 0.5, 0] },
      update(dt: number) {
        if (g.count !== last) {
          speed = Math.min(1, speed + 0.4);
          last = g.count;
        }
        speed = Math.max(0, speed - dt * 1.6);
        const x = -3.6 + Math.min(1, g.ratio) * 7.0;
        p.root.position.x += (x - p.root.position.x) * Math.min(1, dt * 8);
        p.pose = null;
        flag.rotation.y = Math.sin(g.time * 6) * 0.3;
        if (g.done && !ended) {
          ended = true;
          if (g.ratio >= 0.7) s.burst("🏁", new THREE.Vector3(3.6, 1.5, 0), 3, 0.3);
        }
        s.setCam([p.root.position.x + 0.6, 1.6, 3.4], [p.root.position.x + 0.8, 0.5, 0]);
        return { moving: speed > 0.05, running: speed > 0.5 };
      },
    };
  }) as Builder<never>,

  // 유치원: 크레파스 그림. 크레파스가 동그라미 위에 올 때 Space로 색칠
  draw: ((c: Ctx, g: TimingGame, s: ActivityStage) => {
    room(c.root, 0x6a8ab0, 0xe8c46a, 9, 8, 0x1f5eff);
    const p = c.player;
    const b = body(p, "stand");
    p.root.rotation.y = Math.PI;
    p.root.position.z = -0.08;
    // 이젤 + 도화지
    const easel = new THREE.Group();
    easel.position.set(0, 0, -0.45);
    c.root.add(easel);
    for (const x of [-0.35, 0.35]) bx(easel, 0x8b5e3c, [x, 0.55, 0], [0.04, 1.1, 0.04]);
    bx(easel, 0x8b5e3c, [0, 0.42, 0.02], [0.8, 0.04, 0.06]);
    const paper = canvasPlane(0.7, 0.5, 320, (x, W, H) => {
      x.fillStyle = "#fffdf6";
      x.fillRect(0, 0, W, H);
      x.strokeStyle = "#ffb703";
      x.lineWidth = 6;
      x.beginPath();
      x.arc(W * 0.82, H * 0.2, 26, 0, Math.PI * 2);
      x.stroke();
      x.fillStyle = "#7ddc4c";
      x.fillRect(0, H * 0.82, W, H * 0.18);
    });
    paper.mesh.position.set(0, 0.75, 0.035);
    easel.add(paper.mesh);
    const PW = 0.6;
    const rowY = (r: number) => 0.85 - (r % 3) * 0.1;
    const target = new THREE.Mesh(new THREE.RingGeometry(0.03, 0.04, 24), M(0x1f5eff, { e: 0x1f5eff, ei: 0.6 }));
    easel.add(target);
    // 크레파스는 오른손에 쥐고, 끝이 도화지에 닿는다
    const crayon = new THREE.Group();
    bx(crayon, 0xff3b3b, [0, -0.05, 0], [0.025, 0.11, 0.025]);
    bx(crayon, 0xffffff, [0, -0.03, 0], [0.027, 0.04, 0.027]);
    p.hold("R", crayon);
    let round = 0;
    const dots = [0xff3b3b, 0x4dabf7, 0xb45cff];
    return {
      cam: { pos: [1.05, b.head + 0.25, 0.25], look: [0, 0.72, -0.4] },
      update() {
        const tx = (g.target - 0.5) * PW;
        target.position.set(tx, rowY(g.round), 0.04);
        target.scale.setScalar(1 + TimingGame.ZONE * 3);
        const cx = (g.needle - 0.5) * PW;
        // 손은 크레파스 길이만큼 도화지 앞에
        const tip = new THREE.Vector3(cx, rowY(g.round), 0.04).add(easel.position);
        p.pose = s.reach("R", tip.clone().add(new THREE.Vector3(0, 0.02, 0.09)), { armL: -0.2, headX: 0.1, headY: (0.5 - g.needle) * 0.3 });
        if (g.round !== round) {
          round = g.round;
          if (g.last !== "MISS") {
            const blob = new THREE.Mesh(new THREE.CircleGeometry(g.last === "PERFECT" ? 0.05 : 0.04, 20), M(dots[(round - 1) % 3]));
            blob.position.set(cx, rowY(round - 1), 0.04);
            easel.add(blob);
            s.burst(g.last === "PERFECT" ? "🌟" : "🖍️", easel.position.clone().add(new THREE.Vector3(cx, 1.0, 0.1)), 2, 0.15);
          }
        }
      },
      late() {
        // 크레파스가 도화지 쪽을 가리키게
        const h = s.hand("R");
        const tip = new THREE.Vector3((g.needle - 0.5) * PW, rowY(g.round), 0.04).add(easel.position);
        const dir = tip.sub(h).normalize();
        const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, -1, 0), dir);
        const parentQ = p.handR.getWorldQuaternion(new THREE.Quaternion()).invert();
        crayon.quaternion.copy(parentQ.multiply(q));
      },
    };
  }) as Builder<never>,

  // 유치원: 소꿉놀이. 친구가 말한 음식을 접시에 차려 준다
  house: ((c: Ctx, g: OrderGame, s: ActivityStage) => {
    room(c.root, 0x6a8ab0, 0xe8c46a, 9, 8, 0x1f5eff);
    rug(c.root);
    const p = c.player;
    p.root.position.set(-0.32, 0, 0);
    p.root.rotation.y = Math.PI / 2;
    const friend = npc(c, c.friendLook, c.stage, [0.5, 0, 0], -Math.PI / 2);
    // 장난감 상 + 접시
    bx(c.root, 0xff9ec4, [0.05, 0.12, 0], [0.5, 0.04, 0.45]);
    for (const x of [-0.17, 0.27]) for (const z of [-0.18, 0.18]) bx(c.root, 0xffffff, [x, 0.05, z], [0.04, 0.1, 0.04]);
    cyl(c.root, 0xffffff, 0.15, 0.015, [0.05, 0.15, 0]);
    const items: THREE.Sprite[] = [];
    let key = "";
    let serve = 0;
    let serveAt = new THREE.Vector3(0.05, 0.2, 0);
    return {
      cam: { pos: [0.05, 1.15, 1.6], look: [0.05, 0.3, 0] },
      update(dt: number) {
        friend.update(dt, false);
        friend.pose = { sit: 1, armL: -0.4, armR: -0.4, armLz: 0.2, armRz: 0.2, headX: 0.15 };
        const k = `${g.customer}:${g.input.length}:${g.pause > 0}`;
        if (k !== key) {
          const added = g.input.length > items.length && g.pause <= 0;
          key = k;
          for (const it of items) it.removeFromParent();
          items.length = 0;
          g.input.forEach((x, i) => {
            const sp = emoji(g.menu[x], 0.13);
            sp.position.set(0.05 + (i - (g.input.length - 1) / 2) * 0.09, 0.22, 0);
            c.root.add(sp);
            items.push(sp);
          });
          // 방금 올린 음식은 손에서 접시로 내려놓는다
          if (added && items.length) {
            serve = 1;
            serveAt = items[items.length - 1].position.clone();
          }
          if (g.pause > 0) {
            const ok = g.results[g.results.length - 1];
            friend.emote(ok ? "emote-yes" : "emote-no");
            s.burst(ok ? "😋" : "😅", new THREE.Vector3(0.55, 1.0, 0), 2, 0.2);
          }
        }
        serve = Math.max(0, serve - dt * 2.2);
        const base: Partial<Pose> = { sit: 1, armL: -0.9, armR: -0.9, armLz: -0.1, armRz: -0.1, headX: 0.25, lean: 0.15 * serve };
        p.pose = serve > 0 ? s.reach("R", serveAt.clone().add(new THREE.Vector3(0, 0.03 + (1 - serve) * 0.1, 0)), base) : base;
        // 손에 들린 음식은 손을 따라간다
        if (serve > 0.45 && items.length) items[items.length - 1].visible = false;
        else for (const it of items) it.visible = true;
      },
      late() {
        if (serve > 0.45 && items.length) {
          const it = items[items.length - 1];
          it.visible = true;
          it.position.copy(s.hand("R")).add(new THREE.Vector3(0, 0.05, 0));
        } else if (items.length) items[items.length - 1].position.copy(serveAt);
      },
    };
  }) as Builder<never>,

  // 초등학생: 받아쓰기. 책상에 앉아 공책에 적는다
  dictation: ((c: Ctx, g: QuizGame, s: ActivityStage) => quizDesk(c, g, s, "받아쓰기", 0x8ab07a)) as Builder<never>,
  // 중학생: 시험 공부
  study: ((c: Ctx, g: QuizGame, s: ActivityStage) => quizDesk(c, g, s, "수학 문제집", 0x7a8ab0)) as Builder<never>,

  // 초등학생: 태권도 송판 격파
  taekwondo: ((c: Ctx, g: PowerGame, s: ActivityStage) => {
    room(c.root, 0x3a5ac8, 0xf1ece0, 10, 9, 0xff3b3b);
    for (let i = -2; i <= 2; i++) bx(c.root, i % 2 ? 0x2b44d6 : 0xd8342c, [i * 1.0, 0.005, 0], [0.98, 0.02, 3]);
    const p = c.player;
    const b = body(p, "stand");
    p.root.rotation.y = Math.PI / 2;
    const START = -0.55;
    p.root.position.x = START;
    const coach = npc(c, "male-b", "university", [0.75, 0, 0], -Math.PI / 2, "coach");
    const board = new THREE.Group();
    const boardY = b.hip + p.size.leg * 0.35;
    board.position.set(0.32, boardY, 0);
    c.root.add(board);
    let halves: THREE.Mesh[] = [];
    const makeBoard = () => {
      for (const h of halves) h.removeFromParent();
      halves = [bx(board, 0xe8c79a, [0, 0.08, 0], [0.03, 0.16, 0.32]), bx(board, 0xe8c79a, [0, -0.08, 0], [0.03, 0.16, 0.32])];
    };
    makeBoard();
    // 발이 송판에 닿는 자리까지 한 걸음 들어가 앞차기
    const leg = p.size.leg;
    const KICK = Math.asin(Math.min(1, Math.max(-1, (boardY - b.hip) / leg))) + Math.PI / 2; // 다리를 드는 각도
    const contactX = 0.32 - 0.03 - leg * Math.sin(KICK);
    let round = 0;
    let kickT = -1;
    let judge: string | null = null;
    return {
      cam: { pos: [0.1, 1.35, 2.5], look: [0.1, 0.75, 0] },
      update(dt: number) {
        coach.update(dt, false);
        // 코치는 송판을 두 손으로 잡고 있다
        coach.pose = s.grip(board.position.clone().add(new THREE.Vector3(0.05, 0, 0)), 0.17, { lean: 0.1 }, coach);
        if (g.round !== round) {
          round = g.round;
          kickT = 0;
          judge = g.last;
        }
        let k = 0;
        if (kickT >= 0) {
          kickT += dt;
          k = kickT < 0.2 ? kickT / 0.2 : Math.max(0, 1 - (kickT - 0.28) / 0.4);
          // 발이 닿는 순간 송판이 깨진다
          if (kickT >= 0.2 && judge) {
            if (judge !== "MISS") {
              halves.forEach((h, i) => {
                h.removeFromParent();
                h.position.add(board.position);
                c.root.add(h);
                s.toss(h, new THREE.Vector3(1.2, i ? -0.2 : 1.4, i ? 0.6 : -0.6), 8, 1.3);
              });
              halves = [];
              s.burst(judge === "PERFECT" ? "💥" : "✨", board.position.clone().add(new THREE.Vector3(0, 0.2, 0)), 3, 0.25);
            } else s.burst("😣", new THREE.Vector3(p.root.position.x, b.top + 0.2, 0), 1, 0.22);
            judge = null;
          }
          if (kickT > 0.8) kickT = -1;
        }
        if (g.pause > 0 && g.pause < 0.35 && halves.length === 0) makeBoard();
        const charge = g.holding ? g.power : 0;
        const e = k * k * (3 - 2 * k);
        p.root.position.x = START + (contactX - START) * e;
        // 힘을 모을수록 몸을 웅크리고, 떼면 앞차기 (MISS 면 덜 뻗는다)
        const reach = g.last === "MISS" && kickT >= 0 ? 0.75 : 1;
        p.pose = {
          legR: -0.25 * charge - KICK * reach * e,
          legL: 0.15 * charge,
          lean: -0.3 * e + 0.15 * charge,
          armL: -1.2 + 0.3 * e,
          armR: -0.9 - 0.4 * charge,
          armLz: 0.2,
          armRz: 0.4,
          bodyY: -0.06 * charge,
        };
      },
    };
  }) as Builder<never>,

  // 초등학생: 피아노. 음표가 건반 세 곳으로 내려온다
  piano: ((c: Ctx, g: RhythmGame, s: ActivityStage) => {
    room(c.root, 0x6a5a4a, 0xd9cfc0, 9, 8, 0x1f5eff);
    const p = c.player;
    const b = body(p, "chair");
    p.root.rotation.y = Math.PI;
    chairAt(c.root, 0, 0.05, p.size.leg * 0.6);
    const pz = -0.42 + 0.08;
    const top = b.hand + 0.12;
    bx(c.root, 0x1b1d24, [0, top + 0.35, pz - 0.18], [1.3, 0.9, 0.3]);
    bx(c.root, 0x1b1d24, [0, (top - 0.04) / 2, pz - 0.18], [1.3, top - 0.04, 0.3]);
    bx(c.root, 0xf4f2ec, [0, top, pz], [1.2, 0.04, 0.18]);
    for (let i = 0; i < 16; i++) bx(c.root, 0x22252c, [-0.56 + i * 0.075, top + 0.02, pz - 0.04], [0.025, 0.025, 0.1]);
    const KX = [-0.22, 0, 0.22];
    const keys = KX.map((x, i) => bx(c.root, [0xff6b6b, 0xffd23f, 0x4dabf7][i], [x, top + 0.022, pz + 0.02], [0.16, 0.012, 0.14], { e: [0xff6b6b, 0xffd23f, 0x4dabf7][i], ei: 0.2 }, true));
    const hits = keys.map((k) => k.position.clone().add(new THREE.Vector3(0, 0.03, 0)));
    const lanes = noteLanes(c, g, hits, new THREE.Vector3(0, 1, -0.15).normalize(), ["🎵", "🎶", "🎼"], 0.9, 0xffd23f);
    const glow = [0, 0, 0];
    let judged = 0;
    // 주인공이 -z 를 보므로 armL(몸 -x)은 화면 +x 쪽 건반(2번)을 맡는다. 가운데는 번갈아
    let midHand: "L" | "R" = "R";
    let lastHand: "L" | "R" = "R";
    return {
      cam: { pos: [1.15, b.head + 0.4, 0.35], look: [-0.05, top + 0.2, pz] },
      update(dt: number) {
        lanes(dt);
        const n = g.judged.filter((x) => x !== null).length;
        if (n !== judged) {
          judged = n;
          glow[g.lastLane] = 1;
          if (g.lastLane === 1) {
            midHand = lastHand === "L" ? "R" : "L";
          }
          lastHand = g.lastLane === 0 ? "R" : g.lastLane === 2 ? "L" : midHand;
          if (g.last === "PERFECT") s.burst("🎵", hits[g.lastLane].clone().add(new THREE.Vector3(0, 0.2, 0)), 1, 0.14);
        }
        keys.forEach((k, i) => {
          glow[i] = Math.max(0, glow[i] - dt * 5);
          (k.material as THREE.MeshStandardMaterial).emissiveIntensity = 0.2 + glow[i] * 2.5;
          k.position.y = top + 0.022 - glow[i] * 0.008;
        });
        // 손가락이 건반을 누른다: 누를 때는 건반 바로 위, 쉴 때는 조금 떠 있다
        const over = (lane: number, press: number) => new THREE.Vector3(KX[lane], top + 0.05 - press * 0.03, pz + 0.06);
        const laneL = glow[1] > 0.05 && midHand === "L" ? 1 : 2;
        const laneR = glow[1] > 0.05 && midHand === "R" ? 1 : 0;
        const base = { chair: 1, headX: 0.2, lean: 0.1 };
        const a = s.reach("L", over(laneL, glow[laneL]), base);
        p.pose = s.reach("R", over(laneR, glow[laneR]), a);
      },
    };
  }) as Builder<never>,

  party: ((c: Ctx, g: TalkGame, s: ActivityStage) => talkScene(c, g, s, "party")) as Builder<never>,
  council: ((c: Ctx, g: TalkGame, s: ActivityStage) => talkScene(c, g, s, "council")) as Builder<never>,

  // 중학생: 축구 페널티킥
  soccer: ((c: Ctx, g: PowerGame, s: ActivityStage) => {
    outdoor(c.root, 0x4c9a3a);
    for (let i = -6; i <= 6; i++) bx(c.root, i % 2 ? 0x55a843 : 0x4c9a3a, [0, 0.003, i * 0.9 - 2], [12, 0.004, 0.9]);
    bx(c.root, 0xffffff, [0, 0.01, -5.2], [6, 0.01, 0.06]);
    // 골대
    const goalZ = -5.2;
    for (const x of [-1.6, 1.6]) bx(c.root, 0xffffff, [x, 0.7, goalZ], [0.08, 1.4, 0.08]);
    bx(c.root, 0xffffff, [0, 1.4, goalZ], [3.28, 0.08, 0.08]);
    bx(c.root, 0xdddddd, [0, 0.7, goalZ - 0.5], [3.2, 1.4, 0.02], { op: 0.35 });
    const keeper = npc(c, "male-d", c.stage, [0, 0, goalZ + 0.25], 0);
    const p = c.player;
    p.root.rotation.y = Math.PI;
    const ball = new THREE.Group();
    const ballMesh = sph(ball, 0xffffff, 0.11, [0, 0, 0]);
    for (let i = 0; i < 5; i++) sph(ballMesh, 0x1b1d24, 0.04, [Math.cos(i * 1.26) * 0.09, Math.sin(i * 1.26) * 0.09 * 0.6, Math.sin(i * 0.8) * 0.05]);
    ball.position.set(0, 0.11, 0);
    c.root.add(ball);
    // 오른발(armR 쪽 다리, 화면 -x)이 공에 닿는 자리: 공 바로 뒤
    const leg = p.size.leg;
    const CONTACT = -0.5; // 공을 찰 때 다리 각도
    const hipX = p.size.shoulder / 4.2;
    const kickPos = new THREE.Vector3(hipX, 0, leg * Math.sin(-CONTACT) + 0.1);
    const runPos = new THREE.Vector3(hipX + 0.35, 0, kickPos.z + 0.8);
    p.root.position.copy(runPos);
    let round = 0;
    let kickT = -1;
    let fly = -1;
    let from = new THREE.Vector3(), to = new THREE.Vector3(), peak = 0;
    let dive = 0;
    let side = 1;
    let launched = false;
    return {
      cam: { pos: [1.3, 1.7, 2.8], look: [0, 0.6, -2.3] },
      update(dt: number) {
        keeper.update(dt, false);
        if (g.round !== round) {
          round = g.round;
          kickT = 0; // 도움닫기 → 발이 닿으면 공이 날아간다
          launched = false;
        }
        let legR = 0;
        let run = 0;
        if (kickT >= 0) {
          kickT += dt;
          const RUN = 0.3;
          if (kickT < RUN) {
            const e = kickT / RUN;
            p.root.position.lerpVectors(runPos, kickPos, e);
            run = Math.sin(e * Math.PI * 3);
            legR = 0.7 * e; // 뒤로 크게 젖힌다
          } else {
            const t = kickT - RUN;
            p.root.position.copy(kickPos);
            legR = t < 0.08 ? 0.7 + (CONTACT - 0.7) * (t / 0.08) : Math.max(-1.4, CONTACT - (t - 0.08) * 9);
            if (!launched && t >= 0.08) {
              // 발이 공에 닿았다
              launched = true;
              fly = 0;
              side = Math.random() < 0.5 ? -1 : 1;
              from = ball.position.clone();
              if (g.last !== "MISS") {
                to = new THREE.Vector3(side * 1.15, g.last === "PERFECT" ? 1.1 : 0.5, goalZ - 0.3);
                peak = 0.6;
                dive = -side;
              } else if (g.shot?.short) {
                to = new THREE.Vector3(0, 0.11, goalZ + 0.4);
                peak = 0.1;
                dive = 0;
              } else {
                to = new THREE.Vector3(side * 0.5, 2.6, goalZ - 1.5);
                peak = 1.2;
                dive = side * 0.5;
              }
            }
            if (t > 0.6) kickT = -1;
          }
        } else if (g.pause <= 0) {
          // 다음 공: 뒤로 물러나 도움닫기 자리로
          p.root.position.lerp(runPos, Math.min(1, dt * 4));
        }
        if (fly >= 0) {
          fly = Math.min(1, fly + dt * 1.6);
          ball.position.lerpVectors(from, to, fly);
          ball.position.y += Math.sin(fly * Math.PI) * peak;
          ballMesh.rotation.x -= dt * 18;
          if (fly >= 1) {
            if (g.last !== "MISS") s.burst(g.last === "PERFECT" ? "⚽" : "🎉", to.clone().add(new THREE.Vector3(0, 0.3, 0.3)), 4, 0.25);
            fly = -1;
          }
        }
        if (g.pause > 0 && g.pause < 0.2 && fly < 0) {
          ball.position.set(0, 0.11, 0);
          dive = 0;
        }
        keeper.root.position.x += (dive * 1.0 - keeper.root.position.x) * Math.min(1, dt * 6);
        keeper.pose = { armL: -2.2, armR: -2.2, armLz: 0.6 + Math.abs(dive) * 0.4, armRz: 0.6 + Math.abs(dive) * 0.4, bodyY: -0.05 + Math.abs(dive) * 0.1, lean: 0.15 };
        const charge = g.holding ? g.power : 0;
        p.pose = {
          legR: kickT >= 0 ? legR : 0.5 * charge,
          legL: run * 0.5,
          armL: -0.5 - Math.abs(legR) * 0.4,
          armLz: 0.6,
          armR: 0.3 + run * 0.3,
          armRz: 0.4,
          lean: 0.15 + 0.1 * charge - 0.15 * Math.max(0, -legR),
        };
      },
    };
  }) as Builder<never>,

  // 중학생: 밴드 드럼. ← 는 스네어, → 는 심벌
  drums: ((c: Ctx, g: RhythmGame, s: ActivityStage) => {
    room(c.root, 0x2a2f37, 0x39414d, 10, 8, 0xb45cff);
    const p = c.player;
    const b = body(p, "chair");
    p.root.rotation.y = 0;
    p.root.position.z = -0.45;
    cyl(c.root, 0x1b1d24, 0.16, p.size.leg * 0.6, [0, p.size.leg * 0.3, -0.5]);
    const snare = new THREE.Group();
    snare.position.set(-0.3, b.hand + 0.02, -0.05);
    cyl(snare, 0xd8342c, 0.18, 0.14, [0, 0, 0]);
    cyl(snare, 0xf4f2ec, 0.175, 0.01, [0, 0.075, 0]);
    c.root.add(snare);
    const cymbal = new THREE.Group();
    cymbal.position.set(0.36, b.hand + 0.3, -0.05);
    cyl(cymbal, 0xffc531, 0.22, 0.015, [0, 0, 0], { r: 0.3, e: 0x8a6a00, ei: 0.3 }, 0.22, 24);
    cyl(c.root, 0x8a909c, 0.015, b.hand + 0.3, [0.36, (b.hand + 0.3) / 2, -0.05]);
    c.root.add(cymbal);
    const bass = cyl(c.root, 0x2b44d6, 0.32, 0.3, [0, 0.32, 0.35], undefined, 0.32, 24);
    bass.rotation.x = Math.PI / 2;
    // 스틱은 손에 쥐고, 끝이 북면에 닿도록 손을 내리친다
    const STICK = 0.3;
    const stick = () => {
      const g2 = new THREE.Group();
      bx(g2, 0xe8c79a, [0, -STICK / 2, 0], [0.02, STICK, 0.02]);
      return g2;
    };
    const sL = stick();
    const sR = stick();
    p.hold("L", sL);
    p.hold("R", sR);
    const hits = [snare.position.clone().add(new THREE.Vector3(0, 0.09, 0)), cymbal.position.clone().add(new THREE.Vector3(0, 0.03, 0))];
    const lanes = noteLanes(c, g, hits, new THREE.Vector3(0, 1, 0.25).normalize(), ["🥁", "🔔"], 1.1, 0xb45cff);
    const hit = [0, 0];
    let judged = 0;
    // armL(몸 -x)이 스네어(-x), armR 이 심벌(+x)
    const grip = (i: number, h: number) => hits[i].clone().add(new THREE.Vector3(0, 0.05 + (1 - h) * 0.22, 0.16 + STICK * 0.45));
    return {
      cam: { pos: [0.3, b.head + 0.6, 2.0], look: [0, b.hand + 0.2, 0] },
      update(dt: number) {
        lanes(dt);
        const n = g.judged.filter((x) => x !== null).length;
        if (n !== judged) {
          judged = n;
          hit[g.lastLane] = 1;
          if (g.last !== "MISS") s.burst(g.last === "PERFECT" ? "⚡" : "🎵", hits[g.lastLane].clone().add(new THREE.Vector3(0, 0.25, 0)), 1, 0.18);
        }
        hit[0] = Math.max(0, hit[0] - dt * 6);
        hit[1] = Math.max(0, hit[1] - dt * 6);
        snare.scale.y = 1 - hit[0] * 0.15;
        cymbal.rotation.z = Math.sin(g.time * 30) * 0.15 * hit[1];
        // 박자에 맞춰 스틱을 살짝 까딱인다
        const tap = Math.max(0, Math.sin(g.time * 8)) * 0.25;
        const base = { chair: 1, headX: 0.1 + Math.sin(g.time * 8) * 0.08 };
        const a = s.reach("L", grip(0, Math.max(hit[0], tap)), base);
        p.pose = s.reach("R", grip(1, Math.max(hit[1], tap * 0.5)), a);
      },
      late() {
        // 스틱 끝이 북(심벌)을 향한다
        for (const [st, side, i] of [[sL, "L", 0], [sR, "R", 1]] as const) {
          const h = s.hand(side);
          const dir = hits[i].clone().sub(h).normalize();
          const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, -1, 0), dir);
          const inv = (side === "L" ? p.handL : p.handR).getWorldQuaternion(new THREE.Quaternion()).invert();
          st.quaternion.copy(inv.multiply(q));
        }
      },
    };
  }) as Builder<never>,

  // 고등학생: 야간 자율학습. 졸음이 차오르면 고개가 떨어지고, Space로 볼을 치며 깨어난다
  night_study: ((c: Ctx, g: AwakeGame, s: ActivityStage) => {
    room(c.root, 0x4a4f5c, 0x2a3048, 10, 8, 0x1f5eff);
    bx(c.root, 0x1e3a2a, [0, 1.6, -3.9], [3.2, 1.3, 0.04]); // 칠판
    const p = c.player;
    const b = body(p, "chair");
    p.root.rotation.y = Math.PI / 2;
    chairAt(c.root, -0.05, 0, p.size.leg * 0.58, Math.PI / 2);
    const top = b.hand + 0.06;
    desk(c.root, 0.42, 0, top, 0.6, 0.9);
    // 스탠드 + 책
    cyl(c.root, 0x22252c, 0.06, 0.02, [0.6, top + 0.01, -0.3]);
    cyl(c.root, 0x22252c, 0.012, 0.35, [0.6, top + 0.18, -0.3]);
    cyl(c.root, 0xffd23f, 0.03, 0.09, [0.55, top + 0.36, -0.22], { e: 0xffc46a, ei: 0.7 }, 0.08);
    const lamp = new THREE.PointLight(0xffd8a0, 0.25, 1.6, 2);
    lamp.position.set(0.45, top + 0.3, -0.1);
    c.root.add(lamp);
    const book = new THREE.Group();
    book.position.set(0.36, top + 0.01, 0);
    c.root.add(book);
    bx(book, 0x2b44d6, [0, 0, 0], [0.34, 0.02, 0.48]);
    const pageMat = M(0xfffaf0);
    for (const z of [-0.11, 0.11]) bx(book, 0xfffaf0, [0, 0.012, z], [0.3, 0.01, 0.21]).material = pageMat;
    // 넘어가는 책장 (오른손이 집어 넘긴다)
    const hinge = new THREE.Group();
    hinge.position.set(0, 0.02, 0);
    book.add(hinge);
    const leaf = bx(hinge, 0xfffaf0, [0, 0, -0.105], [0.3, 0.004, 0.21]);
    void leaf;
    hinge.visible = false;
    const zz = emoji("💤", 0.25);
    zz.visible = false;
    c.root.add(zz);
    let lastPages = 0;
    let slap = 0;
    let turn = 1;
    let wakes = 0;
    return {
      cam: { pos: [1.2, b.head + 0.6, 1.9], look: [0.25, b.head - 0.3, 0] },
      update(dt: number) {
        if (g.wakes !== wakes) {
          wakes = g.wakes;
          slap = 1;
          s.burst("💡", new THREE.Vector3(0, b.top + 0.15, 0), 1, 0.2);
        }
        slap = Math.max(0, slap - dt * 2.5);
        const sleepy = g.doze > 0 ? 1 : g.sleepy;
        if (Math.floor(g.pages * 5) !== lastPages && g.doze <= 0) {
          lastPages = Math.floor(g.pages * 5);
          turn = 0;
          hinge.visible = true;
        }
        if (turn < 1) {
          turn = Math.min(1, turn + dt * 2.5);
          hinge.rotation.x = -turn * Math.PI;
          if (turn >= 1) hinge.visible = false;
        }
        zz.visible = g.doze > 0;
        zz.position.set(0.1, b.top + 0.1 + Math.sin(g.time * 3) * 0.05, 0);
        const base: Partial<Pose> = { chair: 1, headX: 0.25 + sleepy * 0.75, lean: 0.1 + sleepy * 0.35 };
        // 왼손은 책을 누르고, 오른손은 책장을 넘기거나 졸음을 쫓으려 볼을 친다
        const left = book.position.clone().add(new THREE.Vector3(-0.08, 0.03, 0.17));
        let right = book.position.clone().add(new THREE.Vector3(-0.06, 0.03 + Math.sin(turn * Math.PI) * 0.12, -0.15 + turn * 0.2));
        if (slap > 0) {
          const cheek = s.mouth().addScaledVector(s.sideL(), -p.size.head * 0.55).add(new THREE.Vector3(0, 0.03, 0));
          right = right.lerp(cheek, Math.min(1, Math.sin(slap * Math.PI) * 1.6));
        }
        const a = s.reach("L", left, base);
        p.pose = s.reach("R", right, a);
      },
    };
  }) as Builder<never>,

  // 고등학생: 농구 슛. Space를 꾹 눌러 힘을 모으고 떼면 슛 → 골대에 들어가면 성공
  basketball: ((c: Ctx, g: PowerGame, s: ActivityStage) => {
    bx(c.root, 0x24459a, [0, 0.005, -1], [9, 0.02, 8]);
    for (const [x, z, w, d] of [[0, 3, 9, 0.06], [0, -5, 9, 0.06], [-4.5, -1, 0.06, 8], [4.5, -1, 0.06, 8]] as const) bx(c.root, 0xf1efe8, [x, 0.02, z], [w, 0.01, d]);
    bx(c.root, 0xe8662a, [0, 0.012, -3.6], [1.8, 0.01, 2.8]);
    outdoorBack(c.root);
    const hoopZ = -4.4;
    const rimY = 3.05;
    cyl(c.root, 0x2a2f37, 0.08, rimY + 0.5, [0, (rimY + 0.5) / 2, hoopZ - 0.8]);
    bx(c.root, 0x2a2f37, [0, rimY + 0.4, hoopZ - 0.55], [0.12, 0.12, 0.6]);
    bx(c.root, 0xf1efe8, [0, rimY + 0.45, hoopZ - 0.3], [1.8, 1.05, 0.05], { op: 0.85 });
    bx(c.root, 0xe8662a, [0, rimY + 0.3, hoopZ - 0.27], [0.6, 0.45, 0.01]);
    const rim = new THREE.Mesh(new THREE.TorusGeometry(0.23, 0.02, 8, 28), M(0xff6b1a, { e: 0xff5a10, ei: 0.8 }));
    rim.rotation.x = Math.PI / 2;
    rim.position.set(0, rimY, hoopZ);
    c.root.add(rim);
    const netM = new THREE.Mesh(new THREE.CylinderGeometry(0.23, 0.15, 0.4, 12, 1, true), new THREE.MeshStandardMaterial({ color: 0xffffff, wireframe: true }));
    netM.position.set(0, rimY - 0.2, hoopZ);
    c.root.add(netM);
    const p = c.player;
    const b = body(p, "stand");
    p.root.rotation.y = Math.PI;
    p.root.position.set(0, 0, 0.2);
    const R = 0.12;
    const ball = new THREE.Group();
    const bm = sph(ball, 0xe8662a, R, [0, 0, 0], { r: 0.6 });
    bm.add(new THREE.Mesh(new THREE.TorusGeometry(R + 0.001, 0.006, 6, 24), M(0x1b1d24)));
    c.root.add(ball);
    const fwd = s.forward();
    const at = (y: number, ahead: number, side = 0) => p.root.position.clone().addScaledVector(fwd, ahead).addScaledVector(s.sideL(), side).setY(y);
    // 슛 순서 (놓은 뒤 시간 ts): 손이 위로 뻗으며 공을 밀어 올림 → 날아감 → 림 → 바닥 → 다시 손으로 패스
    const PUSH = 0.15, FLY = 0.7, AFTER = 0.35;
    let round = 0;
    let ts = -1;
    let holdT = 0;
    let inHands = true;
    let from = new THREE.Vector3(), to = new THREE.Vector3(), bounce = new THREE.Vector3(), floor = new THREE.Vector3();
    let judge: "PERFECT" | "GOOD" | "MISS" | null = null;
    let short = false;
    let swish = 0;
    let landed = false;
    let dribble = 0;
    return {
      cam: { pos: [2.2, 1.9, 2.6], look: [-0.2, 1.6, -1.6] },
      update(dt: number) {
        if (g.round !== round) {
          round = g.round;
          ts = 0;
          landed = false;
          judge = g.shot?.judge ?? "MISS";
          short = !!g.shot?.short;
          to = judge !== "MISS" ? new THREE.Vector3(0, rimY + 0.05, hoopZ) : short ? new THREE.Vector3(0, rimY, hoopZ + 0.25) : new THREE.Vector3(0.1, rimY + 0.5, hoopZ - 0.28);
          bounce = judge !== "MISS" ? new THREE.Vector3(0, -0.6, 0.5) : short ? new THREE.Vector3(0.4, -0.2, 1.6) : new THREE.Vector3(-0.6, -0.4, 1.4);
        }
        const charge = g.holding ? g.power : 0;
        holdT = g.holding ? holdT + dt : 0;
        const chest = at(b.chest + 0.02, 0.3);
        const setPoint = at(b.top + 0.12, 0.16);
        let pose: Partial<Pose>;
        inHands = false;
        if (ts >= 0) {
          ts += dt;
          if (ts < PUSH) {
            // 무릎을 펴며 두 손으로 공을 머리 위로 밀어 올린다
            const e = ts / PUSH;
            inHands = true;
            pose = s.grip(setPoint.clone().add(new THREE.Vector3(0, e * 0.3, 0)).addScaledVector(fwd, e * 0.15), R + 0.01, { bodyY: 0.05 * e, headX: -0.35 });
          } else if (ts < PUSH + FLY) {
            const f = (ts - PUSH) / FLY;
            ball.position.lerpVectors(from, to, f);
            ball.position.y += Math.sin(f * Math.PI) * 1.1;
            bm.rotation.x -= dt * 12;
            pose = { armL: -2.8, armR: -2.8, armLz: -0.15, armRz: -0.15, headX: -0.4 };
          } else if (ts < PUSH + FLY + AFTER) {
            const t = ts - PUSH - FLY;
            if (!landed) {
              landed = true;
              if (judge !== "MISS") {
                swish = 1;
                s.burst(judge === "PERFECT" ? "🔥" : "🏀", to.clone().add(new THREE.Vector3(0, 0.4, 0.3)), 4, 0.3);
              }
            }
            ball.position.copy(to).addScaledVector(bounce, t).add(new THREE.Vector3(0, -4.9 * t * t, 0));
            if (ball.position.y < R) ball.position.y = R;
            floor.copy(ball.position);
            bm.rotation.x -= dt * 8;
            pose = { armL: judge === "MISS" ? -0.3 : -2.9, armR: -0.3, armLz: 0.2, armRz: 0.3, headX: -0.2 };
          } else {
            // 굴러온 공을 두 손으로 받는다
            const u = Math.min(1, (ts - PUSH - FLY - AFTER) / 0.3);
            ball.position.lerpVectors(floor, chest, u);
            ball.position.y += Math.sin(u * Math.PI) * 0.5;
            bm.rotation.x -= dt * 10;
            pose = s.grip(chest.clone().lerp(ball.position, 1 - u), R + 0.03, { lean: 0.1, headX: 0.1 });
            if (u >= 1) inHands = true;
          }
          if (g.pause <= 0 && ts > PUSH) ts = -1;
        } else if (g.holding) {
          // Space 를 누르는 동안: 공을 가슴에서 이마 위로 올리고 무릎을 굽힌다
          const e = Math.min(1, holdT / 0.3);
          inHands = true;
          pose = s.grip(chest.clone().lerp(setPoint, e * e * (3 - 2 * e)), R + 0.01, { bodyY: -0.1 * charge, headX: -0.3, lean: 0.05 });
        } else {
          // 기다리는 동안 오른손으로 드리블
          dribble += dt * 6.5;
          const u = Math.abs(Math.cos(dribble));
          const spot = at(0, 0.32, -0.16);
          const handY = b.hand + 0.12;
          ball.position.set(spot.x, R + (handY - R * 2) * u, spot.z);
          bm.rotation.x += dt * 4;
          const palm = ball.position.clone().add(new THREE.Vector3(0, R + 0.01, 0));
          palm.y = Math.max(palm.y, handY - 0.08);
          pose = s.reach("R", palm, { armL: -0.35, armLz: 0.15, bodyY: -0.04, headX: 0.15, lean: 0.08 });
        }
        swish = Math.max(0, swish - dt * 2);
        netM.scale.y = 1 + swish * 0.3;
        p.pose = pose;
      },
      late() {
        if (inHands) {
          ball.position.copy(s.hands()).addScaledVector(fwd, 0.02);
          from.copy(ball.position); // 손을 떠나는 자리
        }
      },
    };
  }) as Builder<never>,

  // 고등학생: 댄스 실기. 화살표 세 줄, 맞추면 그 방향 춤 동작
  dance: ((c: Ctx, g: RhythmGame, s: ActivityStage) => {
    room(c.root, 0x1b1d24, 0x2a2f37, 10, 9, 0xb45cff);
    const floor = new THREE.Mesh(new THREE.CircleGeometry(1.6, 40), M(0x39414d, { e: 0xb45cff, ei: 0.15 }).clone());
    floor.rotation.x = -Math.PI / 2;
    floor.position.y = 0.01;
    c.root.add(floor);
    for (const x of [-2.2, 2.2]) {
      bx(c.root, 0x1b1d24, [x, 0.6, -1.5], [0.6, 1.2, 0.5]);
      cyl(c.root, 0x39414d, 0.18, 0.04, [x, 0.75, -1.24]).rotation.x = Math.PI / 2;
    }
    const p = c.player;
    const b = body(p, "stand");
    // 판정선은 머리 바로 위, 음표는 1.1 위에서 내려온다 (위쪽 안내창에 가리지 않게)
    const hits = [-0.6, 0, 0.6].map((x) => new THREE.Vector3(x, b.top + 0.25, 0.2));
    const lanes = noteLanes(c, g, hits, new THREE.Vector3(0, 1, 0), ["⬅️", "⬇️", "➡️"], 1.1, 0xb45cff);
    const move = [0, 0, 0];
    let judged = 0;
    return {
      cam: { pos: [0, b.top + 0.35, 4.6], look: [0, b.top * 0.62 + 0.25, 0] },
      update(dt: number) {
        lanes(dt);
        const n = g.judged.filter((x) => x !== null).length;
        if (n !== judged) {
          judged = n;
          if (g.last !== "MISS") {
            move[g.lastLane] = 1;
            if (g.last === "PERFECT") s.burst("✨", hits[g.lastLane].clone(), 2, 0.2);
          }
        }
        for (let i = 0; i < 3; i++) move[i] = Math.max(0, move[i] - dt * 2.5);
        (floor.material as THREE.MeshStandardMaterial).emissiveIntensity = 0.15 + Math.max(...move) * 0.8;
        const beat = Math.sin(g.time * 7) * 0.5 + 0.5;
        p.pose = {
          armL: -0.4 - move[0] * 2.0 - move[1] * 0.6,
          armR: -0.4 - move[2] * 2.0 - move[1] * 0.6,
          armLz: 0.2 + move[0] * 1.3,
          armRz: 0.2 + move[2] * 1.3,
          twist: (move[0] - move[2]) * 0.6,
          bodyY: -move[1] * 0.18 + beat * 0.02,
          legL: -move[1] * 0.3 + move[0] * -0.4,
          legR: move[1] * 0.3 + move[2] * -0.4,
          headY: (move[0] - move[2]) * 0.4,
        };
      },
    };
  }) as Builder<never>,

  // 고등학생: 봉사활동. 공원을 돌아다니며 쓰레기 줍기
  volunteer: ((c: Ctx, g: CollectGame, s: ActivityStage) => {
    outdoor(c.root, 0x4f9a42);
    const p = c.player;
    const trash = g.items.map((it, i) => {
      const t = new THREE.Group();
      if (i % 3 === 0) cyl(t, 0xd8342c, 0.04, 0.12, [0, 0.06, 0]).rotation.z = Math.PI / 2;
      else if (i % 3 === 1) bx(t, 0xf1ece0, [0, 0.04, 0], [0.14, 0.08, 0.1]);
      else sph(t, 0x8a93a0, 0.07, [0, 0.06, 0]);
      const ring = new THREE.Mesh(new THREE.RingGeometry(0.16, 0.2, 20), M(0xffd23f, { e: 0xffd23f, ei: 1.2 }));
      ring.rotation.x = -Math.PI / 2;
      ring.position.y = 0.02;
      t.add(ring);
      t.position.set(it.x, 0, it.z);
      c.root.add(t);
      return t;
    });
    // 왼손에 봉투, 오른손에 집게: 집게 끝으로 쓰레기를 집어 봉투에 넣는다
    const bag = new THREE.Group();
    bx(bag, 0x1fa86b, [0, -0.12, 0], [0.18, 0.22, 0.12]);
    p.hold("L", bag);
    const TONG = 0.45;
    const tongs = new THREE.Group();
    bx(tongs, 0x8a909c, [0, -TONG / 2, 0], [0.02, TONG, 0.02]);
    p.hold("R", tongs);
    const got = g.items.map(() => false);
    let px = 0, pz = 0;
    let pick = -1; // 집는 중인 쓰레기
    let pickT = 0;
    return {
      cam: { pos: [0, 7.4, 7.0], look: [0, 0, 0.4] },
      update(dt: number) {
        const moving = Math.hypot(g.x - px, g.z - pz) > 1e-4;
        if (moving) p.face(g.x - px, g.z - pz, 0.3);
        px = g.x;
        pz = g.z;
        p.root.position.set(g.x, 0, g.z);
        g.items.forEach((it, i) => {
          if (it.got && !got[i]) {
            got[i] = true;
            pick = i;
            pickT = 0;
            s.burst("♻️", trash[i].position.clone().add(new THREE.Vector3(0, 0.4, 0)), 2, 0.22);
          }
          if (!it.got) trash[i].rotation.y += dt;
        });
        s.setCam([g.x * 0.35, 7.4, g.z * 0.35 + 7.0], [g.x * 0.4, 0, g.z * 0.4 + 0.4]);
        if (pick >= 0) {
          pickT += dt / 0.55;
          const t = trash[pick];
          const ring = t.children[t.children.length - 1];
          ring.visible = false;
          // 허리를 숙여 집게 끝을 쓰레기에 대고 → 들어 올려 → 봉투에 넣는다
          const down = Math.sin(Math.min(1, pickT) * Math.PI);
          const target = pickT < 0.5 ? t.position.clone().add(new THREE.Vector3(0, TONG * 0.8, 0)) : s.hand("L").add(new THREE.Vector3(0, TONG * 0.9, 0));
          p.pose = s.reach("R", target, { lean: 0.5 * down, bodyY: -0.08 * down, armL: -0.3, armLz: 0.2, headX: 0.3 * down });
          if (pickT >= 1) {
            t.visible = false;
            pick = -1;
          }
          return { moving: false };
        }
        p.pose = null;
        return { moving };
      },
      late() {
        if (pick < 0) return;
        const t = trash[pick];
        // 집게 끝: 손에서 아래로 집게 길이만큼
        const tip = new THREE.Vector3(0, -TONG, 0).applyQuaternion(p.handR.getWorldQuaternion(new THREE.Quaternion()));
        const end = s.hand("R").add(tip);
        if (pickT >= 0.45) t.position.copy(end).add(new THREE.Vector3(0, -0.06, 0));
      },
    };
  }) as Builder<never>,

  // 도서관: 책상 위 기억력 카드 8장
  memory: ((c: Ctx, g: MemoryGame, s: ActivityStage) => {
    room(c.root, 0x4b4560, 0x6a5a8a, 10, 8, 0xb197fc);
    for (const x of [-3, -1.5, 1.5, 3]) {
      bx(c.root, 0x5a3e2b, [x, 1.0, -3.7], [1.3, 2.0, 0.4]);
      for (let k = 0; k < 4; k++) for (let i = 0; i < 6; i++) bx(c.root, [0xd8342c, 0x2b44d6, 0x1fa86b, 0xffd23f][(i + k) % 4], [x - 0.5 + i * 0.2, 0.3 + k * 0.45, -3.5], [0.12, 0.3, 0.2]);
    }
    const p = c.player;
    const b = body(p, "stand");
    p.root.rotation.y = Math.PI;
    p.root.position.z = 0.4;
    const top = b.hand + 0.15;
    desk(c.root, 0, -0.2, top, 1.5, 0.8);
    const cards = g.cards.map((face, i) => {
      const card = new THREE.Group();
      card.position.set(-0.51 + (i % 4) * 0.34, top + 0.01, -0.38 + Math.floor(i / 4) * 0.34);
      const back = canvasPlane(0.26, 0.26, 128, (x, W, H) => {
        x.fillStyle = "#2b44d6";
        x.fillRect(0, 0, W, H);
        x.strokeStyle = "#ff6b1a";
        x.lineWidth = 8;
        x.strokeRect(6, 6, W - 12, H - 12);
        x.fillStyle = "#fff";
        x.font = `bold 64px ${FONT}`;
        x.textAlign = "center";
        x.textBaseline = "middle";
        x.fillText(String(i + 1), W / 2, H / 2 + 4);
      });
      back.mesh.rotation.x = -Math.PI / 2;
      back.mesh.position.y = 0.006;
      const front = canvasPlane(0.26, 0.26, 128, (x, W, H) => {
        x.fillStyle = "#fffaf0";
        x.fillRect(0, 0, W, H);
        x.font = "84px 'Segoe UI Emoji',sans-serif";
        x.textAlign = "center";
        x.textBaseline = "middle";
        x.fillText(face, W / 2, H / 2 + 6);
      });
      front.mesh.rotation.x = Math.PI / 2;
      front.mesh.position.y = -0.006;
      const flip = new THREE.Group();
      flip.add(back.mesh, front.mesh);
      bx(flip, 0xffffff, [0, 0, 0], [0.26, 0.01, 0.26]);
      card.add(flip);
      card.userData.i = i;
      flip.userData.i = i;
      c.root.add(card);
      return { card, flip, rot: 0 };
    });
    const matched = g.matched.map(() => false);
    let touch = 0;
    let lastOpen = -1;
    return {
      cam: { pos: [1.15, b.head + 0.75, 0.25], look: [0, top, -0.25] },
      update(dt: number) {
        cards.forEach((cd, i) => {
          const up = g.isFaceUp(i);
          const target = up ? Math.PI : 0;
          cd.rot += (target - cd.rot) * Math.min(1, dt * 12);
          cd.flip.rotation.z = cd.rot;
          cd.flip.position.y = Math.sin(cd.rot) * 0.08;
          if (g.matched[i] && !matched[i]) {
            matched[i] = true;
            s.burst("✨", cd.card.position.clone().add(new THREE.Vector3(0, 0.15, 0)), 2, 0.14);
          }
        });
        // 고른 카드 모서리를 손끝으로 집어 뒤집는다
        const open = g.open[g.open.length - 1];
        if (open !== undefined && open !== lastOpen) touch = 1;
        lastOpen = open ?? -1;
        touch = Math.max(0, touch - dt * 2);
        const base = { armL: -0.3, headX: 0.45, lean: 0.15 };
        if (open !== undefined && touch > 0) {
          const cp = cards[open].card.position;
          const hx = cp.x;
          p.pose = s.reach("R", cp.clone().add(new THREE.Vector3(0, 0.03 + Math.sin(touch * Math.PI) * 0.08, 0.1)), { ...base, headY: -hx * 0.4 });
        } else p.pose = s.reach("R", new THREE.Vector3(p.root.position.x - 0.15, top + 0.04, -0.02), base);
      },
      pick(ray: THREE.Raycaster) {
        const hit = ray.intersectObjects(cards.map((cd) => cd.card), true)[0];
        let o: THREE.Object3D | null = hit?.object ?? null;
        while (o && o.userData.i === undefined) o = o.parent;
        return o ? (o.userData.i as number) : null;
      },
    };
  }) as Builder<never>,

  // 카페 알바: 카운터 뒤에서 주문을 받아 쟁반에 담는다
  cafe: ((c: Ctx, g: OrderGame, s: ActivityStage) => {
    room(c.root, 0x6a4a3a, 0x2f6a5a, 10, 8, 0xff6b1a);
    bx(c.root, 0x3a2a20, [0, 1.2, -3.8], [3, 0.7, 0.2]);
    const menu = canvasPlane(2.6, 0.55, 512, (x, W, H) => {
      x.fillStyle = "#1b1d24";
      x.fillRect(0, 0, W, H);
      x.fillStyle = "#ffd23f";
      x.font = `bold ${H * 0.5}px ${FONT}`;
      x.textAlign = "center";
      x.textBaseline = "middle";
      x.fillText("MINA CAFE  ☕ 🧋 🍰 🥐", W / 2, H / 2 + 4);
    });
    menu.mesh.position.set(0, 1.2, -3.69);
    c.root.add(menu.mesh);
    const p = c.player;
    const b = body(p, "stand");
    p.root.position.z = -0.45;
    const top = b.hand + 0.2;
    bx(c.root, 0x8b5e3c, [0, top / 2, 0], [2.2, top, 0.6]);
    bx(c.root, 0x5a3e2b, [0, top + 0.02, 0], [2.3, 0.04, 0.68]);
    const machine = new THREE.Vector3(-0.55, top + 0.2, -0.05);
    bx(c.root, 0x2a2f37, [machine.x, machine.y, machine.z], [0.35, 0.36, 0.35]); // 커피 머신
    bx(c.root, 0x2a2f37, [0.1, top + 0.05, 0.05], [0.55, 0.02, 0.32]); // 쟁반
    const looks = ["female-c", "male-e", "female-d"];
    let who: Person | null = null;
    let customer = -1;
    const items: THREE.Sprite[] = [];
    let key = "";
    let serve = 0;
    let carry: THREE.Sprite | null = null;
    let slot = new THREE.Vector3();
    return {
      cam: { pos: [2.1, b.head + 0.45, 0.25], look: [0, top + 0.05, 0.05] },
      update(dt: number) {
        if (g.customer !== customer && g.customer < g.orders.length) {
          customer = g.customer;
          if (who) {
            who.root.removeFromParent();
            free(who.root);
          }
          who = npc(c, looks[customer % 3], customer === 2 ? "university" : "high", [0.1, 0, 0.75], Math.PI);
          who.emote("emote-yes");
        }
        who?.update(dt, false);
        const k = `${g.customer}:${g.input.length}:${g.pause > 0}`;
        if (k !== key) {
          const added = g.input.length > items.length && g.pause <= 0;
          key = k;
          for (const it of items) it.removeFromParent();
          items.length = 0;
          g.input.forEach((x, i) => {
            const sp = emoji(g.menu[x], 0.16);
            sp.position.set(0.1 + (i - (g.input.length - 1) / 2) * 0.13, top + 0.15, 0.05);
            c.root.add(sp);
            items.push(sp);
          });
          // 새로 고른 메뉴는 머신 쪽에서 집어 쟁반에 올린다
          if (added && items.length) {
            serve = 1;
            carry = items[items.length - 1];
            slot = carry.position.clone();
          }
          if (g.pause > 0 && who) {
            const ok = g.results[g.results.length - 1];
            who.emote(ok ? "emote-yes" : "emote-no");
            s.burst(ok ? "😊" : "😅", new THREE.Vector3(0.1, who.height + 0.3, 0.75), 2, 0.22);
          }
        }
        serve = Math.max(0, serve - dt * 2);
        const base = { armL: -0.35, armLz: 0.1, headX: 0.2 };
        if (serve > 0) {
          const u = 1 - serve; // 0 머신 → 1 쟁반
          const target = machine.clone().add(new THREE.Vector3(0.12, -0.05, 0.2)).lerp(slot.clone().add(new THREE.Vector3(0, -0.02, 0)), Math.min(1, u * 1.6));
          target.y += Math.sin(Math.min(1, u * 1.6) * Math.PI) * 0.12;
          p.pose = s.reach("R", target, base);
        } else p.pose = s.reach("R", new THREE.Vector3(0.25, top + 0.06, -0.1), base);
      },
      late() {
        if (carry && serve > 0.35) carry.position.copy(s.hand("R")).add(new THREE.Vector3(0, 0.08, 0));
        else if (carry) {
          carry.position.copy(slot);
          carry = null;
        }
      },
    };
  }) as Builder<never>,

  // 휴식: 침대에 누워 푹 잔다
  sleep: ((c: Ctx, _g: null, s: ActivityStage) => {
    room(c.root, 0x4a4f5c, 0x3a4060, 9, 8, 0xffd23f);
    const p = c.player;
    const len = p.height + 0.3;
    bx(c.root, 0x8b5e3c, [0, 0.18, -len / 2 + 0.2], [0.9, 0.36, len + 0.2]);
    bx(c.root, 0xf4f2ec, [0, 0.39, -len / 2 + 0.2], [0.82, 0.08, len + 0.1]);
    bx(c.root, 0xffffff, [0, 0.47, 0.1], [0.5, 0.1, 0.3]);
    const blanket = bx(c.root, 0x2b44d6, [0, 0.47, -len / 2 + 0.05], [0.86, 0.1, len * 0.7]);
    p.root.position.set(0, 0.43, 0.05);
    p.root.rotation.y = Math.PI;
    p.pose = { lie: 1, armL: -0.2, armR: -0.2 };
    let t = 0;
    return {
      cam: { pos: [1.6, 1.8, 0.8], look: [0, 0.4, -len / 2 + 0.2] },
      update(dt: number) {
        t += dt;
        blanket.scale.y = 0.1 * (1 + Math.sin(t * 2) * 0.15);
        if (Math.floor(t / 0.7) !== Math.floor((t - dt) / 0.7)) s.burst("💤", new THREE.Vector3(0.1, 0.9, 0.1), 1, 0.22);
      },
    };
  }) as Builder<never>,
};

function rug(r: THREE.Group): void {
  const m = new THREE.Mesh(new THREE.CircleGeometry(1.4, 32), M(0xffb4c8, { r: 1 }));
  m.rotation.x = -Math.PI / 2;
  m.position.y = 0.01;
  m.receiveShadow = true;
  r.add(m);
}
function outdoorBack(r: THREE.Group): void {
  bx(r, 0x2f3540, [0, 0, -1], [30, 0.01, 30]);
  for (let x = -4.5; x <= 4.5; x += 1.5) bx(r, 0x2a2f37, [x, 1.4, -5.6], [0.08, 2.8, 0.08]);
  bx(r, 0x8a93a0, [0, 1.4, -5.6], [9, 2.7, 0.02], { op: 0.3 });
  for (const x of [-6, 6]) {
    cyl(r, 0x2a2f37, 0.07, 4, [x, 2, -4]);
    const bulb = bx(r, 0xffb066, [x * 0.92, 4, -4], [0.5, 0.12, 0.3], { e: 0xff8a2a, ei: 4 });
    void bulb;
  }
}

/** 책상에 앉아 문제 풀기: 공책에 고른 답이 적힌다 */
function quizDesk(c: Ctx, g: QuizGame, s: ActivityStage, title: string, wall: number): Built {
  room(c.root, 0x6a5a4a, wall, 10, 8, 0x1f5eff);
  bx(c.root, 0x1e3a2a, [0, 1.6, -3.9], [3.2, 1.3, 0.04]);
  const p = c.player;
  const b = body(p, "chair");
  p.root.rotation.y = Math.PI / 2;
  chairAt(c.root, -0.05, 0, p.size.leg * 0.58, Math.PI / 2);
  const top = b.hand + 0.06;
  desk(c.root, 0.42, 0, top, 0.6, 0.9);
  const note = canvasPlane(0.36, 0.46, 300);
  note.mesh.rotation.x = -Math.PI / 2;
  note.mesh.rotation.z = Math.PI / 2;
  note.mesh.position.set(0.38, top + 0.006, 0);
  c.root.add(note.mesh);
  const pencil = new THREE.Group();
  bx(pencil, 0xffd23f, [0, -0.07, 0], [0.015, 0.14, 0.015]);
  bx(pencil, 0x1b1d24, [0, -0.145, 0], [0.008, 0.012, 0.008]);
  p.hold("R", pencil);
  /** 공책 위 한 점 (캔버스 px 좌표 → 무대 좌표) */
  const onNote = (px: number, py: number) => {
    const w = 0.36, h = 0.46;
    const wp = note.mesh.localToWorld(new THREE.Vector3(-w / 2 + (px / 300) * w, h / 2 - (py / 383) * h, 0));
    return c.root.worldToLocal(wp);
  };
  let key = "";
  const draw = () =>
    note.redraw((x, W, H) => {
      x.fillStyle = "#fffdf4";
      x.fillRect(0, 0, W, H);
      x.strokeStyle = "#b8d0ff";
      x.lineWidth = 2;
      for (let y = 60; y < H; y += 44) {
        x.beginPath();
        x.moveTo(10, y);
        x.lineTo(W - 10, y);
        x.stroke();
      }
      x.fillStyle = "#2b44d6";
      x.font = `bold 26px ${FONT}`;
      x.fillText(title, 14, 40);
      x.font = `28px ${FONT}`;
      g.results.forEach((r, i) => {
        if (r === null) return;
        const q = g.questions[i];
        x.fillStyle = "#1b1d24";
        const ans = i === g.idx && g.picked !== null ? g.picked : r ? q.answer : -1;
        x.fillText(`${i + 1}. ${ans >= 0 ? q.choices[ans] : "…"}`, 18, 96 + i * 44);
        x.fillStyle = r ? "#e03131" : "#868e96";
        x.font = `bold 34px ${FONT}`;
        x.fillText(r ? "○" : "✕", W - 52, 98 + i * 44);
        x.font = `28px ${FONT}`;
      });
    });
  draw();
  let writing = 0;
  return {
    cam: { pos: [1.0, b.head + 0.75, 1.75], look: [0.25, top + 0.05, 0] },
    update(dt: number) {
      const k = `${g.idx}:${g.picked}`;
      if (k !== key) {
        key = k;
        draw();
        if (g.picked !== null) {
          writing = 1;
          s.burst(g.last === "MISS" ? "💦" : g.last === "PERFECT" ? "💯" : "✏️", new THREE.Vector3(0.35, top + 0.3, 0), 1, 0.2);
        }
      }
      writing = Math.max(0, writing - dt * 1.5);
      const think = g.pause > 0 ? 0 : 1;
      // 연필 끝이 지금 문제 줄에 닿는다. 답을 쓸 때는 줄을 따라 사각사각 움직인다
      const line = Math.min(g.idx, g.questions.length - 1);
      const px = 40 + (1 - writing) * 150 + Math.sin(g.time * 20) * 6 * writing;
      const tip = onNote(px, 88 + line * 44 + Math.sin(g.time * 26) * 4 * writing);
      const base: Partial<Pose> = { chair: 1, headX: 0.45, lean: 0.2, headY: think ? Math.sin(g.time * 1.5) * 0.12 : 0 };
      // 왼손은 생각할 때 턱을 괴고, 아니면 공책을 누른다
      const left = think ? s.mouth().addScaledVector(s.sideL(), p.size.head * 0.25).add(new THREE.Vector3(0, -p.size.head * 0.25, 0)) : onNote(250, 300);
      const a = s.reach("L", left, base);
      p.pose = s.reach("R", tip.add(new THREE.Vector3(0, 0.13 - writing * 0.02 * (think ? 1 : 0), -0.02)), a);
    },
    late() {
      // 연필이 공책을 향해 비스듬히
      const h = s.hand("R");
      const dir = note.mesh.getWorldPosition(new THREE.Vector3());
      c.root.worldToLocal(dir);
      dir.sub(h).setY(-0.6).normalize();
      const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, -1, 0), dir);
      pencil.quaternion.copy(p.handR.getWorldQuaternion(new THREE.Quaternion()).invert().multiply(q));
    },
  };
}

/** 친구와 이야기 (생일파티·학생회): 고른 말에 친구가 반응한다 */
function talkScene(c: Ctx, g: TalkGame, s: ActivityStage, kind: "party" | "council"): Built {
  room(c.root, kind === "party" ? 0x8a6a5a : 0x5a5f6a, kind === "party" ? 0xff9ec4 : 0x39414d, 10, 8, kind === "party" ? 0xffd23f : 0x1f5eff);
  const p = c.player;
  const b = body(p, "stand");
  p.root.position.x = -0.55;
  p.root.rotation.y = Math.PI / 2 - 0.3;
  const friend = npc(c, c.friendLook, c.stage, [0.55, 0, 0], -Math.PI / 2 + 0.3);
  const others: Person[] = [];
  if (kind === "party") {
    desk(c.root, 0, -0.9, b.hand + 0.1, 1.2, 0.6, 0xffffff);
    const cake = new THREE.Group();
    cake.position.set(0, b.hand + 0.1, -0.9);
    cyl(cake, 0xfff0f4, 0.18, 0.14, [0, 0.07, 0]);
    cyl(cake, 0xff6b9a, 0.19, 0.03, [0, 0.13, 0]);
    for (let i = 0; i < 5; i++) {
      const a = (i / 5) * Math.PI * 2;
      cyl(cake, [0x4dabf7, 0xffd23f, 0x69db7c][i % 3], 0.008, 0.08, [Math.cos(a) * 0.1, 0.19, Math.sin(a) * 0.1]);
      sph(cake, 0xffb703, 0.012, [Math.cos(a) * 0.1, 0.24, Math.sin(a) * 0.1], { e: 0xff8a2a, ei: 3 });
    }
    c.root.add(cake);
    for (let i = 0; i < 6; i++) {
      const bal = sph(c.root, [0xff6b6b, 0x4dabf7, 0xffd23f][i % 3], 0.16, [-2 + i * 0.8, 2.3 + (i % 2) * 0.2, -3.7]);
      void bal;
    }
  } else {
    desk(c.root, 0, -1.0, b.hand + 0.1, 2.0, 0.7, 0x5a3e2b);
    for (const [x, look] of [[-0.6, "female-d"], [0.6, "male-e"]] as const) {
      const o = npc(c, look, c.stage, [x, 0, -1.6], 0);
      o.pose = { armL: -0.9, armR: -0.9, armLz: -0.3, armRz: -0.3 };
      others.push(o);
    }
  }
  let done = false;
  return {
    cam: { pos: [0, b.head + 0.45, 2.3], look: [0, b.head - 0.2, 0] },
    update(dt: number) {
      friend.update(dt, false);
      for (const o of others) o.update(dt, false);
      p.pose = { armR: -0.5 + Math.sin(g.time * 5) * 0.15, armRz: 0.2, headX: 0.05 };
      if (g.done && !done) {
        done = true;
        const score = g.chosen === null ? 0 : g.answers[g.chosen][1];
        friend.emote(score === 2 ? "emote-yes" : score === 1 ? "interact-right" : "emote-no");
        s.burst(score === 2 ? (kind === "party" ? "🎉" : "👏") : score === 1 ? "🙂" : "😕", new THREE.Vector3(0.55, friend.height + 0.3, 0), score === 2 ? 5 : 2, 0.24);
        for (const o of others) if (score === 2) o.emote("emote-yes");
      }
    },
  };
}
