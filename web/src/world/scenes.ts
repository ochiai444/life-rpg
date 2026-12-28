// 단계별 3D 장면: 아기방(우리 집) → 동네(유치원~고등학교) → 대학 캠퍼스.
// 좌표: 카메라는 +z 쪽에서 -z 쪽(뒤쪽 건물)을 바라본다. 모델: KayKit (CC0), Kenney (CC0)
import * as THREE from "three";
import { model } from "./assets";
import { Person } from "./person";
import { LOOKS } from "./assets";
import { STAGES, type ActionKey, type Character, type StageKey, stageOf } from "../core/rules";
import { FRIENDS } from "../core/extras";
import { hashString, seeded, type Rng } from "../core/minigames";

const CITY = 4;
export const PLACES: Record<StageKey, string> = {
  baby: "우리 집",
  kinder: "햇살 유치원",
  elementary: "푸른 초등학교",
  middle: "한마음 중학교",
  high: "새벽 고등학교",
  university: "대학 캠퍼스",
};

export type StationKey = ActionKey | "grades" | "shop" | "friend";
export interface Station {
  key: StationKey;
  label: string;
  icon: string;
  pos: THREE.Vector3;
  reach: number;
  markerY: number;
}
type Box = [number, number, number, number]; // x0, z0, x1, z1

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
  wanderers: Wanderer[];
  cats: Cat[];
  lamps: THREE.PointLight[];
  pickupArea: Box;
  outdoor: boolean;
  blocked(x: number, z: number, radius?: number): boolean;
}

class Builder {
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
        m.position.set(x, y, z);
        m.rotation.y = THREE.MathUtils.degToRad(rot);
        m.scale.setScalar(scale);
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
  shape(geo: THREE.BufferGeometry, color: number, pos: [number, number, number], solid = false, opts: { emissive?: number; rough?: number } = {}): THREE.Mesh {
    const mat = new THREE.MeshStandardMaterial({ color, roughness: opts.rough ?? 0.85, emissive: opts.emissive ?? 0, emissiveIntensity: opts.emissive ? 0.6 : 0 });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.position.set(...pos);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    this.root.add(mesh);
    if (solid) this.solid(mesh);
    return mesh;
  }
  cube(color: number, pos: [number, number, number], size: [number, number, number], solid = false, opts = {}): THREE.Mesh {
    return this.shape(new THREE.BoxGeometry(...size), color, pos, solid, opts);
  }
  station(key: StationKey, label: string, icon: string, x: number, z: number, reach: number, markerY = 2.4): void {
    this.stations.push({ key, label, icon, pos: new THREE.Vector3(x, 0, z), reach, markerY });
  }
  sign(text: string, pos: [number, number, number], width: number, height = 1.2, rotY = 0): void {
    const board = this.cube(0x5b3a29, pos, [width, height, 0.18]);
    board.rotation.y = rotY;
    const canvas = document.createElement("canvas");
    const ratio = width / height;
    canvas.height = 128;
    canvas.width = Math.round(128 * ratio);
    const ctx = canvas.getContext("2d")!;
    ctx.fillStyle = "#6b4430";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.strokeStyle = "#f6c453";
    ctx.lineWidth = 8;
    ctx.strokeRect(6, 6, canvas.width - 12, canvas.height - 12);
    ctx.fillStyle = "#ffe9b0";
    ctx.font = `76px Jua, sans-serif`;
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";
    ctx.fillText(text, canvas.width / 2, canvas.height / 2 + 4, canvas.width - 30);
    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.anisotropy = 4;
    const face = new THREE.Mesh(new THREE.PlaneGeometry(width * 0.96, height * 0.9), new THREE.MeshBasicMaterial({ map: tex }));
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
    const leaf = 0x5fbf4f;
    this.shape(new THREE.IcosahedronGeometry(1.2 * s, 1), leaf, [x, 2.2 * s, z]);
    this.shape(new THREE.IcosahedronGeometry(0.85 * s, 1), 0x72d15f, [x + 0.5 * s, 2.9 * s, z + 0.2 * s]);
  }
  async done(): Promise<void> {
    await Promise.all(this.pending);
  }
}

function stageNames(stage: StageKey): Record<string, string> {
  const s = STAGES.find((x) => x.key === stage)!;
  return Object.fromEntries(s.actions.map((a) => [a.key, a.name]));
}

const ICON: Record<string, string> = { intel: "📘", strength: "💪", sense: "🎨", social: "💬", rest: "😴", grades: "💻", shop: "🛒" };

function finish(b: Builder, extra: Omit<World, "root" | "stations" | "boxes" | "lamps" | "blocked">): World {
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
  b.ground(0xecd6be, 14, 12, true);
  const wall = 0xfaece0;
  const trim = 0xc8a082;
  b.cube(wall, [0, 1.4, -6.1], [14.4, 2.8, 0.25], true);
  b.cube(wall, [-7.1, 0.6, 0], [0.25, 1.2, 12.4], true);
  b.cube(wall, [7.1, 0.6, 0], [0.25, 1.2, 12.4], true);
  b.cube(trim, [0, 0.12, -5.95], [14, 0.25, 0.1]);
  b.cube(0xf7c9d4, [0, 2.65, -5.96], [14, 0.3, 0.05]); // 벽지 띠
  for (const x of [-3.5, 3.5]) {
    b.cube(0xaad6f5, [x, 1.7, -5.97], [2.0, 1.2, 0.05], false, { emissive: 0x88c8ff });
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
  b.shape(new THREE.CylinderGeometry(0.16, 0.16, 0.5, 16), 0xffffff, [-4.8, 0.7, 2.4]);
  b.shape(new THREE.SphereGeometry(0.11, 12, 8), 0xffb4be, [-4.8, 1.0, 2.4]);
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
  const mom = new Person(friend.look, "university");
  mom.root.position.set(3.2, 0, 2.0);
  mom.root.rotation.y = -0.7;
  b.root.add(mom.root);
  b.box(3.2, 2.0, 0.8, 0.8);
  b.station("friend", friend.name, ICON.social, 3.2, 2.0, 1.9, 2.4);
  await b.done();
  const world = finish(b, {
    stage: "baby", place: PLACES.baby, bounds: [-7, -6, 7, 6], spawn: new THREE.Vector3(0, 0, 1),
    camOffset: new THREE.Vector3(0, 10, 10.5), friend: mom, friendPos: new THREE.Vector3(3.2, 0, 2.0),
    wanderers: [], cats: [], pickupArea: [-6, -3, 6, 5.5], outdoor: false,
  });
  const cat = new Cat(-2, 4, [-6, 0, 6, 5.5], rng, 0x9a9a9a);
  b.root.add(cat.root);
  world.cats.push(cat);
  return world;
}

// ---------------- 유치원~고등학교: 동네 / 대학 캠퍼스 ----------------
function townBase(b: Builder, rng: Rng, buildings: string[], campus: boolean): void {
  b.ground(campus ? 0x7bbf68 : 0xa8e07e, 60, 50, true);
  // 길: 플레이어 영역 가운데 십자 산책로
  const path = campus ? 0xd9cdb5 : 0xe9dcbf;
  b.cube(path, [0, 0.015, 6], [44, 0.03, 2.2]);
  b.cube(path, [0, 0.015, 2], [2.6, 0.03, 9]);
  // 도로 (뒤쪽, 가로 방향)
  for (let x = -28; x <= 28; x += 8) b.prop("city", "road_straight", x, -8, { rot: 90, scale: CITY, solid: false });
  b.box(0, -8, 70, 8);
  for (const x of [-18, -6, 6, 18]) {
    b.prop("city", "streetlight", x, -3.6, { rot: 0, scale: CITY, pad: 0.1 });
    b.lamp(x - 0.7, 3.6, -3.4, 0xffc46b, 11);
  }
  b.prop("city", "car_sedan", -14, -6.5, { rot: 90, scale: CITY, solid: false });
  b.prop("city", "car_taxi", 10, -9.5, { rot: -90, scale: CITY, solid: false });
  b.prop("city", campus ? "car_hatchback" : "car_police", 24, -6.5, { rot: 90, scale: CITY, solid: false });
  buildings.forEach((m, i) => b.prop("city", m, [-18, -10, 10, 18][i], -16, { scale: CITY }));
  b.prop("city", "building_D", -26, -16, { scale: CITY });
  b.prop("city", "building_F", 26, -16, { scale: CITY });
  // 가장자리 울타리 나무
  for (let x = -22; x <= 22; x += 4) b.prop("city", "bush", x + (rng() - 0.5) * 1.2, 17.5, { scale: CITY * 2.2, solid: false });
  for (let z = -2; z <= 16; z += 4) for (const x of [-23.5, 23.5]) b.prop("city", "bush", x, z + (rng() - 0.5), { scale: CITY * 2.2, solid: false });
  b.tree(-21, 14, 1.1);
  b.tree(21, 14.5, 1.2);
  b.tree(-21, 1, 0.9);
  b.tree(21.5, 9, 1.0);
  b.prop("city", "firehydrant", -8, -2.6, { scale: CITY });
  b.prop("city", "trash_A", 8.4, -2.6, { scale: CITY });
  b.prop("city", "trafficlight_A", -1, -4.2, { scale: CITY * 0.9, rot: 0 });
}

function kiosk(b: Builder, x: number, z: number, name: string): void {
  // 매점: 지붕 줄무늬 차양 + 진열대
  b.cube(0xfff4e0, [x, 1.0, z], [4.4, 2.0, 2.4], true);
  b.cube(0x8b5e3c, [x, 1.05, z + 1.25], [4.2, 0.12, 0.5]);
  for (let i = 0; i < 7; i++) {
    const awning = b.cube(i % 2 ? 0xffffff : 0xff5d5d, [x - 2.1 + i * 0.7 + 0.35, 2.45, z + 1.05], [0.7, 0.12, 1.4]);
    awning.rotation.x = 0.35;
  }
  b.cube(0xff5d5d, [x, 2.9, z], [4.6, 0.5, 2.5]);
  for (let i = 0; i < 5; i++) b.cube([0xffd43b, 0x69db7c, 0x74c0fc, 0xff8787, 0xb197fc][i], [x - 1.6 + i * 0.8, 1.32, z + 1.2], [0.4, 0.4, 0.3]);
  b.sign(name, [x, 3.55, z + 0.2], 3.2, 0.8);
  b.lamp(x, 2.3, z + 1.8, 0xffe0a0, 7);
  b.station("shop", name, ICON.shop, x, z + 2.3, 2.4, 3.9);
}

async function buildTown(stage: StageKey): Promise<World> {
  const b = new Builder(stage);
  const n = stageNames(stage);
  const rng = seeded(hashString(stage));
  townBase(b, rng, ["building_B", "building_D", "building_F", "building_H"], false);

  // 지능: 학교 + 공부 책상
  b.prop("city", "building_C", 0, -16, { scale: CITY * 1.3 });
  for (const gx of [-3.4, 3.4]) b.cube(0x785a46, [gx, 1.7, -2.6], [0.35, 3.4, 0.35], true);
  b.sign(PLACES[stage], [0, 3.5, -2.6], 7.2, 1.1);
  b.prop("furniture", "table_medium", 0, -0.5, { scale: 1.0 });
  b.prop("furniture", "chair_A", 0, 1.2, { rot: 180 });
  b.prop("furniture", "book_set", 0, -0.5, { y: 1.0, solid: false });
  b.station("intel", n.intel, ICON.intel, 0, 0.6, 2.6);

  // 체력: 운동장
  b.cube(0x5faa5a, [-13, 0.02, 7], [10, 0.04, 7]);
  for (const [x, z, sx, sz] of [[-13, 3.5, 10, 0.12], [-13, 10.5, 10, 0.12], [-18, 7, 0.12, 7], [-8, 7, 0.12, 7], [-13, 7, 0.12, 7]]) b.cube(0xffffff, [x, 0.05, z], [sx, 0.02, sz]);
  for (const gx of [-17.6, -8.4]) {
    for (const gz of [5.8, 8.2]) b.shape(new THREE.CylinderGeometry(0.07, 0.07, 1.4, 8), 0xffffff, [gx, 0.7, gz], true);
    b.cube(0xffffff, [gx, 1.4, 7], [0.12, 0.12, 2.5]);
  }
  b.shape(new THREE.SphereGeometry(0.3, 16, 12), 0xffffff, [-13, 0.3, 7]);
  b.station("strength", n.strength, ICON.strength, -13, 7, 4.2);

  // 감성: 예술 코너
  b.prop("furniture", "table_small", 12, 7, { scale: 1.2 });
  b.prop("furniture", "pictureframe_standing_A", 10.4, 6.2, { scale: 2.4, rot: 180 });
  b.prop("furniture", "pictureframe_standing_B", 13.6, 6.2, { scale: 2.4, rot: 180 });
  b.cube(0x28242c, [12, 0.7, 9.6], [2.6, 1.0, 1.0], true);
  for (let i = 0; i < 10; i++) b.cube(0xffffff, [10.95 + i * 0.235, 1.21, 9.95], [0.2, 0.04, 0.3]);
  b.station("sense", n.sense, ICON.sense, 12, 8, 3.0);

  // 휴식: 우리 집
  b.prop("city", "building_A", 15.5, 1.0, { scale: CITY * 0.9 });
  b.cube(0xb47850, [15.5, 0.02, 5.2], [2.4, 0.04, 1.2]);
  b.sign("우리 집", [15.5, 3.9, 4.75], 3.2, 0.9);
  b.station("rest", n.rest, ICON.rest, 15.5, 5.6, 2.4);

  // 상점
  kiosk(b, -13, -0.8, "햇님 매점");
  b.flowers(-6, 2, 2.4, 1.2, rng);
  b.flowers(6, 2.5, 2.4, 1.2, rng);
  b.prop("city", "bush", -2, 9, { scale: CITY * 1.4 });
  b.prop("city", "bush", 5, 13, { scale: CITY * 1.4 });

  // 사회성: 벤치의 친구
  b.prop("city", "bench", -6, 12.5, { scale: CITY });
  const f = FRIENDS[stage];
  const friend = new Person(f.look, stage, "idle");
  friend.root.position.set(-3.8, 0, 12.2);
  friend.root.rotation.y = 0.5;
  b.root.add(friend.root);
  b.box(-3.8, 12.2, 0.8, 0.8);
  b.station("friend", f.name, ICON.social, -3.8, 12.2, 2.6, friend.height + 0.9);

  await b.done();
  const world = finish(b, {
    stage, place: PLACES[stage], bounds: [-24, -3.4, 24, 18], spawn: new THREE.Vector3(0, 0, 5),
    camOffset: new THREE.Vector3(0, 10, 11.5), friend, friendPos: friend.root.position.clone(),
    wanderers: [], cats: [], pickupArea: [-20, -2, 20, 16], outdoor: true,
  });
  addWanderers(world, b, stage, rng, 3);
  const cat = new Cat(8, 12, [2, 10, 20, 16], rng);
  b.root.add(cat.root);
  world.cats.push(cat);
  return world;
}

async function buildCampus(c: Character): Promise<World> {
  const b = new Builder("university");
  const rng = seeded(hashString("campus"));
  townBase(b, rng, ["building_G", "building_E", "building_G", "building_E"], true);
  const name = (c.university ?? "대학교").split("] ").pop()!;
  b.prop("city", "building_G", 0, -16, { scale: CITY * 1.5 });
  b.sign(name, [0, 8.0, -11.8], 7.5);
  b.prop("city", "watertower", -21, -12, { scale: CITY * 1.6 });
  // 성적 관리 컴퓨터
  b.prop("furniture", "table_medium", 0, 1, { scale: 1.0 });
  b.prop("furniture", "chair_A", 0, 2.6, { rot: 180 });
  b.cube(0x28282e, [0, 1.55, 0.6], [1.3, 0.85, 0.08]);
  b.cube(0x5aaaff, [0, 1.57, 0.65], [1.15, 0.7, 0.02], false, { emissive: 0x5aaaff });
  b.cube(0x3c3c42, [0, 1.05, 1.3], [0.9, 0.05, 0.35]);
  b.sign("성적 관리", [0, 2.6, 0.5], 2.2, 0.6);
  b.station("grades", "컴퓨터 (성적 관리)", ICON.grades, 0, 1.6, 2.6, 3.2);
  kiosk(b, -13, -0.8, "학생 식당");
  // 기숙사: 하루를 마치는 곳
  b.prop("city", "building_A", 15.5, 1.0, { scale: CITY * 0.9 });
  b.cube(0xb47850, [15.5, 0.02, 5.2], [2.4, 0.04, 1.2]);
  b.sign("기숙사", [15.5, 3.9, 4.75], 3.2, 0.9);
  b.station("rest", "기숙사", ICON.rest, 15.5, 5.6, 2.4);
  for (const [x, z] of [[-10, 6], [6, 9], [-14, 12], [14, 12]]) b.prop("city", "bench", x, z, { scale: CITY });
  b.flowers(-6, 2.5, 2.4, 1.2, rng);
  b.flowers(6, 2.5, 2.4, 1.2, rng);
  b.tree(-8, 13, 1.1);
  b.tree(8, 14, 1.0);
  const f = FRIENDS.university;
  const friend = new Person(f.look, "university");
  friend.root.position.set(12.4, 0, 6.3);
  friend.root.rotation.y = -0.4;
  b.root.add(friend.root);
  b.box(12.4, 6.3, 0.8, 0.8);
  await b.done();
  const world = finish(b, {
    stage: "university", place: PLACES.university, bounds: [-24, -3.4, 24, 18], spawn: new THREE.Vector3(0, 0, 5),
    camOffset: new THREE.Vector3(0, 10, 11.5), friend, friendPos: friend.root.position.clone(),
    wanderers: [], cats: [], pickupArea: [-20, -2, 20, 16], outdoor: true,
  });
  world.stations.push({ key: "friend", label: f.name, icon: ICON.social, pos: friend.root.position.clone(), reach: 2.6, markerY: friend.height + 0.9 });
  addWanderers(world, b, "university", rng, 5);
  const cat = new Cat(-6, 14, [-20, 10, 20, 16], rng, 0x333333);
  b.root.add(cat.root);
  world.cats.push(cat);
  return world;
}

function addWanderers(world: World, b: Builder, stage: StageKey, rng: Rng, count: number): void {
  const looks = LOOKS.filter((l) => l !== FRIENDS[stage].look);
  for (let i = 0; i < count; i++) {
    let x = 0;
    let z = 0;
    for (let t = 0; t < 50; t++) {
      x = -18 + rng() * 36;
      z = -1 + rng() * 16;
      if (!world.blocked(x, z, 0.6)) break;
    }
    const p = new Person(looks[Math.floor(rng() * looks.length)], stage);
    p.root.position.set(x, 0, z);
    b.root.add(p.root);
    world.wanderers.push(new Wanderer(p, [-18, -1, 18, 15], rng));
  }
}

export async function buildWorld(c: Character): Promise<World> {
  const key = stageOf(c).key;
  if (key === "baby") return buildHome();
  if (key === "university") return buildCampus(c);
  return buildTown(key);
}
