// 단계별 3D 장면: 아기방(우리 집) → 동네(유치원~고등학교) → 대학 캠퍼스.
// 좌표: 카메라는 +z 쪽에서 -z 쪽(뒤쪽 건물)을 바라본다. 모델: KayKit (CC0), Kenney (CC0)
import * as THREE from "three";
import { model } from "./assets";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";
import { Person } from "./person";
import { LOOKS } from "./assets";
import { STAGES, type ActionKey, type Character, type StageKey, stageOf } from "../core/rules";
import { FRIENDS } from "../core/extras";
import { seeded, type Rng } from "../core/minigames";
import { NIGHT_GLOW } from "./engine";

export const CITY = 4;
/** 가구 축척 (식탁 높이 0.72m) */
export const FURN = 0.72;
export const PLACES: Record<StageKey, string> = {
  baby: "우리 집",
  kinder: "햇살 유치원",
  elementary: "푸른 초등학교",
  middle: "한마음 중학교",
  high: "새벽 고등학교",
  university: "대학 캠퍼스",
};

export type StationKey = ActionKey | "grades" | "shop" | "friend" | "board";
export interface Station {
  key: StationKey;
  label: string;
  icon: string;
  pos: THREE.Vector3;
  reach: number;
  markerY: number;
  npc?: string; // friend: 동네 사람 id ("stage"면 그 단계의 친구)
  game?: "memory"; // 다른 미니게임을 쓰는 장소 (도서관)
}
export type Box = [number, number, number, number]; // x0, z0, x1, z1

export class Wanderer {
  target: THREE.Vector3;
  wait: number;
  react = 0;
  constructor(public person: Person, public area: Box, private rng: Rng) {
    this.target = person.root.position.clone();
    this.wait = rng() * 2;
  }
  update(dt: number, world: World): void {
    const p = this.person;
    if (this.react > 0 || this.wait > 0) {
      this.react = Math.max(0, this.react - dt);
      this.wait -= dt;
      p.update(dt, false);
      return;
    }
    const to = this.target.clone().sub(p.root.position).setY(0);
    if (to.length() < 0.2) {
      const [x0, z0, x1, z1] = this.area;
      this.target.set(x0 + this.rng() * (x1 - x0), 0, z0 + this.rng() * (z1 - z0));
      this.wait = 1 + this.rng() * 3;
      return;
    }
    const step = to.normalize().multiplyScalar(1.6 * dt);
    const nx = p.root.position.x + step.x;
    const nz = p.root.position.z + step.z;
    if (world.blocked(nx, nz)) {
      this.wait = 1;
      this.target.copy(p.root.position);
      return;
    }
    p.root.position.set(nx, 0, nz);
    p.face(step.x, step.z);
    p.update(dt, true);
  }
}

/** 고양이: 기본 도형으로 만든 동네 고양이. 쓰다듬으면 하트를 띄운다 */
export class Cat {
  root = new THREE.Group();
  private tail: THREE.Object3D;
  private body: THREE.Object3D;
  target: THREE.Vector3;
  wait = 2;
  purr = 0;
  private t = 0;
  constructor(x: number, z: number, public area: Box, private rng: Rng, fur = 0xf2a65a) {
    const mat = (c: number) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.8 });
    const furM = mat(fur);
    const body = new THREE.Mesh(new THREE.CapsuleGeometry(0.22, 0.4, 6, 12), furM);
    body.rotation.x = Math.PI / 2;
    body.position.y = 0.32;
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.22, 16, 12), furM);
    head.position.set(0, 0.55, 0.36);
    for (const s of [-1, 1]) {
      const ear = new THREE.Mesh(new THREE.ConeGeometry(0.08, 0.15, 4), furM);
      ear.position.set(s * 0.12, 0.77, 0.36);
      ear.rotation.z = -s * 0.25;
      const eye = new THREE.Mesh(new THREE.SphereGeometry(0.03, 8, 6), mat(0x222222));
      eye.position.set(s * 0.08, 0.58, 0.56);
      const leg = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 0.22, 8), furM);
      leg.position.set(s * 0.12, 0.11, 0.18);
      const leg2 = leg.clone();
      leg2.position.z = -0.2;
      this.root.add(ear, eye, leg, leg2);
    }
    const nose = new THREE.Mesh(new THREE.SphereGeometry(0.025, 8, 6), mat(0xff8fa3));
    nose.position.set(0, 0.53, 0.58);
    this.tail = new THREE.Group();
    const tailMesh = new THREE.Mesh(new THREE.CapsuleGeometry(0.04, 0.38, 4, 8), furM);
    tailMesh.position.y = 0.2;
    this.tail.add(tailMesh);
    this.tail.position.set(0, 0.36, -0.42);
    this.tail.rotation.x = -0.5;
    this.body = body;
    this.root.add(body, head, nose, this.tail);
    this.root.traverse((o) => ((o as THREE.Mesh).castShadow = true));
    this.root.position.set(x, 0, z);
    this.target = this.root.position.clone();
  }
  update(dt: number, world: World): void {
    this.t += dt;
    this.tail.rotation.z = Math.sin(this.t * (this.purr > 0 ? 9 : 3)) * 0.5;
    this.body.scale.y = 1 + Math.sin(this.t * 2) * 0.03;
    if (this.purr > 0) {
      this.purr -= dt;
      this.root.position.y = Math.abs(Math.sin(this.t * 10)) * 0.06;
      return;
    }
    this.root.position.y = 0;
    if (this.wait > 0) {
      this.wait -= dt;
      return;
    }
    const to = this.target.clone().sub(this.root.position).setY(0);
    if (to.length() < 0.15) {
      const [x0, z0, x1, z1] = this.area;
      this.target.set(x0 + this.rng() * (x1 - x0), 0, z0 + this.rng() * (z1 - z0));
      this.wait = 2 + this.rng() * 4;
      return;
    }
    const step = to.normalize().multiplyScalar(1.1 * dt);
    if (world.blocked(this.root.position.x + step.x, this.root.position.z + step.z, 0.3)) {
      this.wait = 1;
      this.target.copy(this.root.position);
      return;
    }
    this.root.position.add(step);
    this.root.rotation.y = Math.atan2(step.x, step.z);
  }
}

export interface World {
  stage: StageKey;
  place: string;
  root: THREE.Group;
  stations: Station[];
  boxes: Box[];
  bounds: Box;
  spawn: THREE.Vector3;
  camOffset: THREE.Vector3;
  friend: Person;
  friendPos: THREE.Vector3;
  npcs: Record<string, Person>;
  pickupCount: number;
  wanderers: Wanderer[];
  cats: Cat[];
  lamps: THREE.PointLight[];
  pickupArea: Box;
  outdoor: boolean;
  blocked(x: number, z: number, radius?: number): boolean;
}

export class Builder {
  root = new THREE.Group();
  boxes: Box[] = [];
  stations: Station[] = [];
  lamps: THREE.PointLight[] = [];
  private pending: Promise<unknown>[] = [];
  constructor(public stage: StageKey) {}

  prop(kind: "city" | "furniture", name: string, x: number, z: number, opts: { rot?: number; scale?: number; y?: number; solid?: boolean; pad?: number } = {}): void {
    const { rot = 0, scale = 1, y = 0, solid = true, pad = 0 } = opts;
    this.pending.push(
      model(kind, name).then((m) => {
        // 가구는 사람 키(대학생 1.8m)에 맞게 줄인다 (원본 모델이 1.4배쯤 크다)
        const k = kind === "furniture" ? FURN : 1;
        m.position.set(x, y * k, z);
        m.rotation.y = THREE.MathUtils.degToRad(rot);
        m.scale.setScalar(scale * k);
        this.root.add(m);
        if (solid) this.solid(m, pad);
      }),
    );
  }
  solid(o: THREE.Object3D, pad = 0): void {
    o.updateWorldMatrix(true, true);
    const b = new THREE.Box3().setFromObject(o);
    if (!b.isEmpty()) this.boxes.push([b.min.x - pad, b.min.z - pad, b.max.x + pad, b.max.z + pad]);
  }
  box(x: number, z: number, w: number, d: number): void {
    this.boxes.push([x - w / 2, z - d / 2, x + w / 2, z + d / 2]);
  }
  shape(geo: THREE.BufferGeometry, color: number, pos: [number, number, number], solid = false, opts: { emissive?: number; rough?: number; emissiveIntensity?: number } = {}): THREE.Mesh {
    const mat = new THREE.MeshStandardMaterial({ color, roughness: opts.rough ?? 0.85, emissive: opts.emissive ?? 0, emissiveIntensity: opts.emissive ? (opts.emissiveIntensity ?? 0.6) : 0 });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.position.set(...pos);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    this.root.add(mesh);
    if (solid) this.solid(mesh);
    return mesh;
  }
  /** 밤에만 환하게 빛나게 (낮에는 day 세기) */
  glow(mesh: THREE.Mesh, day = 0.15): THREE.Mesh {
    const m = mesh.material as THREE.MeshStandardMaterial;
    NIGHT_GLOW.push({ mat: m, day: m.emissiveIntensity * day, night: m.emissiveIntensity });
    return mesh;
  }
  cube(color: number, pos: [number, number, number], size: [number, number, number], solid = false, opts = {}): THREE.Mesh {
    return this.shape(new THREE.BoxGeometry(...size), color, pos, solid, opts);
  }
  station(key: StationKey, label: string, icon: string, x: number, z: number, reach: number, markerY = 2.4, extra: Partial<Station> = {}): Station {
    const s: Station = { key, label, icon, pos: new THREE.Vector3(x, 0, z), reach, markerY, ...extra };
    this.stations.push(s);
    if (!extra.npc) this.pad(x, z, PAD_COLOR[key] ?? 0xff6b1a);
    return s;
  }
  /** Unity판과 같은 스팟 표시: 스탯 색으로 빛나는 링 + 어두운 안쪽 원 */
  pad(x: number, z: number, color: number): void {
    const ring = new THREE.Mesh(new THREE.RingGeometry(0.95, 1.2, 40), new THREE.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: 1.6, roughness: 0.4 }));
    ring.rotation.x = -Math.PI / 2;
    ring.position.set(x, 0.035, z);
    const inner = new THREE.Mesh(new THREE.CircleGeometry(0.95, 40), new THREE.MeshStandardMaterial({ color: 0x14171d, roughness: 0.5, transparent: true, opacity: 0.75 }));
    inner.rotation.x = -Math.PI / 2;
    inner.position.set(x, 0.03, z);
    ring.receiveShadow = inner.receiveShadow = true;
    this.root.add(ring, inner);
  }
  sign(text: string, pos: [number, number, number], width: number, height = 1.2, rotY = 0): void {
    const board = this.cube(0x22262e, pos, [width, height, 0.18]);
    board.rotation.y = rotY;
    const canvas = document.createElement("canvas");
    const ratio = width / height;
    canvas.height = 128;
    canvas.width = Math.round(128 * ratio);
    const ctx = canvas.getContext("2d")!;
    // 네온 간판: 어두운 판에 주황 테두리, 밝은 글자 (블룸이 살짝 번진다)
    ctx.fillStyle = "#171b22";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.strokeStyle = "#ff6b1a";
    ctx.lineWidth = 7;
    ctx.strokeRect(8, 8, canvas.width - 16, canvas.height - 16);
    ctx.fillStyle = "#fff1dc";
    ctx.shadowColor = "#ff8a3d";
    ctx.shadowBlur = 8;
    ctx.font = `74px BHS, sans-serif`;
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";
    ctx.fillText(text, canvas.width / 2, canvas.height / 2 + 4, canvas.width - 30);
    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.anisotropy = 4;
    const face = new THREE.Mesh(new THREE.PlaneGeometry(width * 0.96, height * 0.9), new THREE.MeshBasicMaterial({ map: tex, color: new THREE.Color(1.12, 1.12, 1.12) }));
    face.position.z = 0.1;
    board.add(face);
  }
  ground(color: number, w: number, d: number, checker = false): void {
    let mat: THREE.Material;
    if (checker) {
      const c = document.createElement("canvas");
      c.width = c.height = 64;
      const g = c.getContext("2d")!;
      const base = new THREE.Color(color);
      g.fillStyle = `#${base.getHexString()}`;
      g.fillRect(0, 0, 64, 64);
      g.fillStyle = `#${base.clone().multiplyScalar(0.93).getHexString()}`;
      g.fillRect(0, 0, 32, 32);
      g.fillRect(32, 32, 32, 32);
      const tex = new THREE.CanvasTexture(c);
      tex.colorSpace = THREE.SRGBColorSpace;
      tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
      tex.repeat.set(w / 4, d / 4);
      tex.magFilter = THREE.NearestFilter;
      mat = new THREE.MeshStandardMaterial({ map: tex, roughness: 0.95 });
    } else {
      mat = new THREE.MeshStandardMaterial({ color, roughness: 0.95 });
    }
    const plane = new THREE.Mesh(new THREE.PlaneGeometry(w, d), mat);
    plane.rotation.x = -Math.PI / 2;
    plane.receiveShadow = true;
    plane.name = "ground";
    this.root.add(plane);
  }
  /** 무늬 있는 바닥 (paving: 보도블록, brick: 벽돌) */
  tile(color: number, x: number, z: number, w: number, d: number, pattern: "paving" | "brick" = "paving", y = 0.015): THREE.Mesh {
    const c = document.createElement("canvas");
    c.width = c.height = 64;
    const g = c.getContext("2d")!;
    const base = new THREE.Color(color);
    g.fillStyle = `#${base.getHexString()}`;
    g.fillRect(0, 0, 64, 64);
    g.strokeStyle = `#${base.clone().multiplyScalar(0.82).getHexString()}`;
    g.lineWidth = 3;
    if (pattern === "paving") {
      g.strokeRect(1.5, 1.5, 61, 61);
      g.fillStyle = `#${base.clone().multiplyScalar(0.95).getHexString()}`;
      g.fillRect(4, 4, 26, 26);
      g.fillRect(34, 34, 26, 26);
    } else {
      for (const yy of [0, 32]) {
        g.strokeRect(0, yy + 1.5, 64, 30);
        const off = yy ? 16 : 48;
        g.beginPath();
        g.moveTo(off, yy);
        g.lineTo(off, yy + 32);
        g.stroke();
      }
    }
    const tex = new THREE.CanvasTexture(c);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(w / 2, d / 2);
    tex.anisotropy = 4;
    const mesh = new THREE.Mesh(new THREE.PlaneGeometry(w, d), new THREE.MeshStandardMaterial({ map: tex, roughness: 0.95 }));
    mesh.rotation.x = -Math.PI / 2;
    mesh.position.set(x, y, z);
    mesh.receiveShadow = true;
    this.root.add(mesh);
    return mesh;
  }
  /** 풀잎·꽃·돌을 잔뜩 흩뿌린다 (InstancedMesh라 가볍다). skip: 깔지 않을 곳 */
  scatter(area: Box, count: number, rng: Rng, skip: (x: number, z: number) => boolean): void {
    // 풀 한 포기 = 가는 잎 3장
    const blades = [-0.08, 0, 0.08].map((dx, i) => {
      const g = new THREE.ConeGeometry(0.035, 0.28 + i * 0.05, 3);
      g.translate(dx, 0.14, (i - 1) * 0.04);
      g.rotateZ(dx * 2);
      return g;
    });
    const tuft = mergeGeometries(blades)!;
    const grass = new THREE.InstancedMesh(tuft, new THREE.MeshStandardMaterial({ roughness: 1 }), count);
    const greens = [0x5aa845, 0x6dbb4f, 0x4c9a3a].map((c) => new THREE.Color(c));
    const flower = new THREE.InstancedMesh(new THREE.IcosahedronGeometry(0.11, 0), new THREE.MeshStandardMaterial({ roughness: 0.8 }), Math.floor(count / 3));
    const rock = new THREE.InstancedMesh(new THREE.DodecahedronGeometry(0.3, 0), new THREE.MeshStandardMaterial({ color: 0x9a9184, roughness: 1, flatShading: true }), Math.floor(count / 20));
    const m = new THREE.Matrix4();
    const q = new THREE.Quaternion();
    const colors = [0xff6b8b, 0xffd23f, 0xffffff, 0xb980ff, 0xff9f43].map((c) => new THREE.Color(c));
    const place = (mesh: THREE.InstancedMesh, y: number, scale: () => number, onPlace?: (i: number) => void) => {
      let i = 0;
      for (let t = 0; t < mesh.count * 6 && i < mesh.count; t++) {
        const x = area[0] + rng() * (area[2] - area[0]);
        const z = area[1] + rng() * (area[3] - area[1]);
        if (skip(x, z) || this.boxes.some(([a, b, c, d]) => x > a - 0.3 && x < c + 0.3 && z > b - 0.3 && z < d + 0.3)) continue;
        const s = scale();
        q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), rng() * Math.PI * 2);
        m.compose(new THREE.Vector3(x, y, z), q, new THREE.Vector3(s, s * (0.7 + rng() * 0.6), s));
        mesh.setMatrixAt(i, m);
        onPlace?.(i);
        i++;
      }
      mesh.count = i;
      mesh.instanceMatrix.needsUpdate = true;
      mesh.receiveShadow = true;
      this.root.add(mesh);
    };
    place(grass, 0, () => 0.8 + rng() * 0.7, (i) => grass.setColorAt(i, greens[Math.floor(rng() * greens.length)]));
    place(flower, 0.12, () => 0.8 + rng() * 0.6, (i) => flower.setColorAt(i, colors[Math.floor(rng() * colors.length)]));
    place(rock, 0.05, () => 0.5 + rng());
    rock.castShadow = true;
  }
  lamp(x: number, y: number, z: number, color = 0xffc46b, distance = 9): void {
    const l = new THREE.PointLight(color, 0, distance, 1.6);
    l.position.set(x, y, z);
    this.root.add(l);
    this.lamps.push(l);
  }
  flowers(x: number, z: number, w: number, d: number, rng: Rng): void {
    this.cube(0x7a5236, [x, 0.12, z], [w, 0.24, d], true);
    this.cube(0x5c3d28, [x, 0.25, z], [w - 0.2, 0.04, d - 0.2]);
    const colors = [0xff6b8b, 0xffd23f, 0xffffff, 0xb980ff, 0xff9f43];
    const n = Math.round(w * d * 3);
    for (let i = 0; i < n; i++) {
      const px = x - w / 2 + 0.25 + rng() * (w - 0.5);
      const pz = z - d / 2 + 0.25 + rng() * (d - 0.5);
      this.shape(new THREE.CylinderGeometry(0.02, 0.02, 0.3, 4), 0x3f9b3f, [px, 0.4, pz]);
      this.shape(new THREE.IcosahedronGeometry(0.1, 0), colors[Math.floor(rng() * colors.length)], [px, 0.58, pz]);
    }
  }
  tree(x: number, z: number, s = 1): void {
    this.shape(new THREE.CylinderGeometry(0.22 * s, 0.3 * s, 1.6 * s, 8), 0x8a5a3b, [x, 0.8 * s, z], true);
    this.shape(new THREE.IcosahedronGeometry(1.2 * s, 1), 0x3f8a3c, [x, 2.2 * s, z]);
    this.shape(new THREE.IcosahedronGeometry(0.85 * s, 1), 0x52a046, [x + 0.5 * s, 2.9 * s, z + 0.2 * s]);
  }
  async done(): Promise<void> {
    await Promise.all(this.pending);
  }
}

export function stageNames(stage: StageKey): Record<string, string> {
  const s = STAGES.find((x) => x.key === stage)!;
  return Object.fromEntries(s.actions.map((a) => [a.key, a.name]));
}

/** 스팟 패드 색: 지능 파랑 · 체력 빨강 · 감성 보라 · 사회성 초록 · 휴식 노랑 (나머지는 주황) */
const PAD_COLOR: Record<string, number> = { intel: 0x3d7bff, strength: 0xff3b3b, sense: 0xb45cff, social: 0x1fd18b, friend: 0x1fd18b, rest: 0xffd23f };
export const ICON: Record<string, string> = { intel: "📘", strength: "💪", sense: "🎨", social: "💬", rest: "😴", grades: "💻", shop: "🛒", job: "☕", board: "📜", library: "📚" };

export function finish(b: Builder, extra: Omit<World, "root" | "stations" | "boxes" | "lamps" | "blocked">): World {
  const world: World = {
    ...extra,
    root: b.root,
    stations: b.stations,
    boxes: b.boxes,
    lamps: b.lamps,
    blocked(x, z, radius = 0.35) {
      const [x0, z0, x1, z1] = this.bounds;
      if (!(x0 + radius <= x && x <= x1 - radius && z0 + radius <= z && z <= z1 - radius)) return true;
      return this.boxes.some(([bx0, bz0, bx1, bz1]) => bx0 - radius < x && x < bx1 + radius && bz0 - radius < z && z < bz1 + radius);
    },
  };
  return world;
}

// ---------------- 아기: 우리 집 ----------------
async function buildHome(): Promise<World> {
  const b = new Builder("baby");
  const n = stageNames("baby");
  const rng = seeded(1);
  b.ground(0x3a3642, 14, 12, true);
  const wall = 0x4b4e5e;
  const trim = 0x2a2f37;
  b.cube(wall, [0, 1.4, -6.1], [14.4, 2.8, 0.25], true);
  b.cube(wall, [-7.1, 0.6, 0], [0.25, 1.2, 12.4], true);
  b.cube(wall, [7.1, 0.6, 0], [0.25, 1.2, 12.4], true);
  b.cube(trim, [0, 0.12, -5.95], [14, 0.25, 0.1]);
  b.glow(b.cube(0xff6b1a, [0, 2.65, -5.96], [14, 0.08, 0.05], false, { emissive: 0xff6b1a, emissiveIntensity: 2 }), 0.3); // 주황 네온 띠
  for (const x of [-3.5, 3.5]) {
    // 창문: 낮에는 밝은 하늘색, 밤에는 어두운 남색
    const win = b.cube(0x9fd4ff, [x, 1.7, -5.97], [2.0, 1.2, 0.05], false, { emissive: 0x9fd4ff, emissiveIntensity: 0.9 });
    NIGHT_GLOW.push({ mat: win.material as THREE.MeshStandardMaterial, day: 0.9, night: 0.05 });
    b.cube(0xffffff, [x, 1.7, -5.94], [0.08, 1.2, 0.04]);
    b.cube(0xffffff, [x, 1.7, -5.94], [2.0, 0.08, 0.04]);
  }
  b.prop("furniture", "rug_oval_A", 0, -0.5, { scale: 1.6, solid: false });
  // 지능: 책장 + 그림책
  b.prop("furniture", "shelf_B_large_decorated", -4.6, -6.0, { scale: 1.3 });
  b.prop("furniture", "book_set", -4.6, -4.6, { y: 0.02, solid: false });
  b.station("intel", n.intel, ICON.intel, -4.6, -4.4, 2.0);
  // 체력: 낮은 상과 우유병
  b.prop("furniture", "table_low", -4.8, 2.4, { scale: 0.9 });
  b.shape(new THREE.CylinderGeometry(0.12, 0.12, 0.36, 16), 0xffffff, [-4.8, 0.5, 2.4]);
  b.shape(new THREE.SphereGeometry(0.08, 12, 8), 0xffb4be, [-4.8, 0.72, 2.4]);
  b.station("strength", n.strength, ICON.strength, -4.8, 2.4, 2.2);
  // 감성: 장난감 실로폰 + 액자
  const bars = [0xff5a5a, 0xffa23a, 0xffe14d, 0x7ddc4c, 0x4cb4ff, 0xa86cff];
  bars.forEach((c, i) => b.cube(c, [-0.75 + i * 0.3, 0.12, -4.1], [0.24, 0.12, 0.7 - i * 0.07]));
  b.box(0, -4.1, 2.0, 0.9);
  b.prop("furniture", "pictureframe_standing_A", 1.4, -4.6, { scale: 1.4, solid: false });
  b.prop("furniture", "pictureframe_large_A", 0, -6.0, { y: 1.8, scale: 1.3, solid: false });
  b.station("sense", n.sense, ICON.sense, 0, -3.8, 2.0);
  // 휴식: 아기 침대
  b.prop("furniture", "bed_single_A", 5.0, -3.9, { scale: 0.9 });
  b.station("rest", n.rest, ICON.rest, 5.0, -2.2, 2.0);
  // 장식
  b.prop("furniture", "couch", 4.8, 4.6, { rot: 180, scale: 0.9 });
  b.prop("furniture", "lamp_standing", -6.3, 5.0);
  b.prop("furniture", "cactus_medium_A", 6.4, -5.4);
  b.prop("furniture", "cabinet_small_decorated", 2.6, -5.7);
  b.prop("furniture", "pictureframe_large_B", -2.4, -6.0, { y: 1.8, scale: 1.0, solid: false });
  b.prop("furniture", "pillow_A", -1.5, 1.2, { solid: false });
  b.prop("furniture", "armchair", -5.8, -1.0, { rot: 90 });
  // 장난감 공·블록
  for (let i = 0; i < 6; i++) b.cube([0xff6b6b, 0x4dabf7, 0xffd43b][i % 3], [1.6 + (i % 3) * 0.32, 0.15 + Math.floor(i / 3) * 0.3, 2.6], [0.3, 0.3, 0.3]);
  b.shape(new THREE.SphereGeometry(0.3, 16, 12), 0xff8787, [-2.2, 0.3, 3.2]);
  b.lamp(-6.3, 2.2, 5.0, 0xffd08a, 10);
  b.lamp(0, 2.6, 0, 0xffe2b0, 14);
  // 사회성: 엄마
  const friend = FRIENDS.baby;
  const mom = new Person(friend.look, "university", "idle", "mom");
  mom.root.position.set(3.2, 0, 2.0);
  mom.root.rotation.y = -0.7;
  b.root.add(mom.root);
  b.box(3.2, 2.0, 0.8, 0.8);
  b.station("friend", friend.name, ICON.social, 3.2, 2.0, 1.9, 2.4);
  b.stations[b.stations.length - 1].npc = "stage";
  await b.done();
  const world = finish(b, {
    stage: "baby", place: PLACES.baby, bounds: [-7, -6, 7, 6], spawn: new THREE.Vector3(0, 0, 1),
    camOffset: new THREE.Vector3(0, 10, 10.5), friend: mom, friendPos: new THREE.Vector3(3.2, 0, 2.0),
    npcs: { stage: mom }, pickupCount: 6,
    wanderers: [], cats: [], pickupArea: [-6, -3, 6, 5.5], outdoor: false,
  });
  const cat = new Cat(-2, 4, [-6, 0, 6, 5.5], rng, 0x9a9a9a);
  b.root.add(cat.root);
  world.cats.push(cat);
  return world;
}

export function addWanderers(world: World, b: Builder, stage: StageKey, rng: Rng, count: number, area: Box = [-18, -1, 18, 15], exclude: string[] = []): void {
  const looks = LOOKS.filter((l) => l !== FRIENDS[stage].look && l !== LOOKS[0] && !exclude.includes(l)); // 주인공 모습은 빼고
  for (let i = 0; i < count; i++) {
    let x = 0;
    let z = 0;
    for (let t = 0; t < 50; t++) {
      x = area[0] + rng() * (area[2] - area[0]);
      z = area[1] + rng() * (area[3] - area[1]);
      if (!world.blocked(x, z, 0.6)) break;
    }
    const p = new Person(looks[Math.floor(rng() * looks.length)], stage);
    p.root.position.set(x, 0, z);
    b.root.add(p.root);
    world.wanderers.push(new Wanderer(p, area, rng));
  }
}

export async function buildWorld(c: Character, playerLook = ""): Promise<World> {
  const key = stageOf(c).key;
  NIGHT_GLOW.length = 0;
  if (key === "baby") return buildHome();
  const { buildTown } = await import("./town");
  return buildTown(c, playerLook);
}
