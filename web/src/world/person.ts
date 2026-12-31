// 사람 캐릭터: Unity판과 같은 블록 캐릭터. 같은 주인공이 아기 → 유치원생 → 초등학생 → 중학생 → 고등학생 → 대학생으로
// 자란다 (참고 그림: 검은 뾰족 머리 + 주황 머리띠, 단계마다 옷이 바뀐다).
// 몸 비율과 키는 단계마다 다르고(미터 단위), 옷은 단계별 모양 × 모습별 색이다. 어른(동네 사람)은 역할 옷을 입는다.
// 동작은 코드로 만든다: 서기·걷기·달리기·인사, 그리고 미니게임이 정하는 자세(pose: 앉기·눕기·팔 들기…).
// 주인공(HERO_LOOK)은 그 단계의 3D 모델(world/hero.ts)이 있으면 블록 대신 그 모델을 같은 자세값으로 움직인다.
import * as THREE from "three";
import type { StageKey } from "../core/rules";
import { HERO_LOOK, HeroRig, hasHero } from "./hero";

export type HairStyle = "spiky" | "short" | "buzz" | "long" | "bob" | "bun" | "ponytail";
export interface Look {
  skin: number;
  hair: number;
  style: HairStyle;
  band: number | null; // 머리띠
  a: number; // 주 색 (재킷·저지)
  b: number; // 어두운 색 (바지·후드)
  c: number; // 밝은 색 (셔츠·크림)
  accent: number; // 포인트 (지퍼·밑창·끈)
}

const SKIN = [0xeeb48c, 0xe2a578, 0xc98a62, 0xf2c4a0, 0xa86e4a];
// 이름은 예전 저장 파일과 맞춘다. 첫 번째(male-a)가 참고 그림의 주인공
export const LOOK_TABLE: Record<string, Look> = {
  "male-a": { skin: SKIN[1], hair: 0x141416, style: "spiky", band: 0xff6b1a, a: 0x2b44d6, b: 0x1b1d24, c: 0xece6d6, accent: 0xff6b1a },
  "female-b": { skin: SKIN[0], hair: 0x2a1b14, style: "ponytail", band: 0xff6b1a, a: 0xd8342c, b: 0x22262e, c: 0xf1ece0, accent: 0xffd23f },
  "male-e": { skin: SKIN[2], hair: 0x141416, style: "short", band: null, a: 0x1fa86b, b: 0x1e232b, c: 0xece6d6, accent: 0xffd23f },
  "female-f": { skin: SKIN[3], hair: 0xc06a2a, style: "bob", band: 0x1f5eff, a: 0x8a4ad8, b: 0x262c36, c: 0xf1ece0, accent: 0x1fd18b },
  "male-f": { skin: SKIN[4], hair: 0x141416, style: "buzz", band: 0xffd23f, a: 0xff7a1a, b: 0x1b2340, c: 0xece6d6, accent: 0x2b44d6 },
  "female-c": { skin: SKIN[3], hair: 0x5a3422, style: "long", band: null, a: 0x4a7fc8, b: 0x39414d, c: 0xf1ece0, accent: 0xff6b9a },
  "male-d": { skin: SKIN[1], hair: 0x3a2418, style: "short", band: null, a: 0x39414d, b: 0x1b1d24, c: 0xece6d6, accent: 0xff6b1a },
  "female-e": { skin: SKIN[0], hair: 0x141416, style: "long", band: 0xff3b5c, a: 0xb83a6a, b: 0x1b2340, c: 0xffffff, accent: 0xff3b5c },
  "female-d": { skin: SKIN[2], hair: 0x2a1b14, style: "bun", band: null, a: 0x2a9d8f, b: 0x2a2f37, c: 0xf1ece0, accent: 0xffb703 },
  "male-c": { skin: SKIN[3], hair: 0x7a5030, style: "short", band: null, a: 0xb02a4a, b: 0x262c36, c: 0xece6d6, accent: 0xedebe4 },
  "female-a": { skin: SKIN[0], hair: 0xb8b0a8, style: "bun", band: null, a: 0xc26a8a, b: 0x39414d, c: 0xf1ece0, accent: 0xffd23f },
  "male-b": { skin: SKIN[2], hair: 0x141416, style: "buzz", band: 0x1fd18b, a: 0x147a5c, b: 0x1b2340, c: 0xece6d6, accent: 0xffffff },
};

/** 단계별 몸 치수 (미터): 머리는 크게, 자랄수록 다리가 길어진다 */
export interface Dims {
  head: number;
  torso: number;
  leg: number;
  shoulder: number;
  depth: number;
  arm: number;
  limb: number;
}
const DIMS: Record<StageKey | "adult", Dims> = {
  baby: { head: 0.34, torso: 0.22, leg: 0.18, shoulder: 0.3, depth: 0.22, arm: 0.2, limb: 0.1 },
  kinder: { head: 0.36, torso: 0.29, leg: 0.33, shoulder: 0.33, depth: 0.2, arm: 0.29, limb: 0.1 },
  elementary: { head: 0.37, torso: 0.37, leg: 0.47, shoulder: 0.37, depth: 0.21, arm: 0.37, limb: 0.11 },
  middle: { head: 0.38, torso: 0.45, leg: 0.6, shoulder: 0.43, depth: 0.23, arm: 0.47, limb: 0.12 },
  high: { head: 0.39, torso: 0.51, leg: 0.72, shoulder: 0.47, depth: 0.25, arm: 0.53, limb: 0.13 },
  university: { head: 0.4, torso: 0.55, leg: 0.8, shoulder: 0.51, depth: 0.26, arm: 0.57, limb: 0.14 },
  adult: { head: 0.39, torso: 0.56, leg: 0.78, shoulder: 0.5, depth: 0.27, arm: 0.56, limb: 0.14 },
};
const WALK_RATE: Record<StageKey, number> = { baby: 1.5, kinder: 1.35, elementary: 1.2, middle: 1.1, high: 1.05, university: 1.0 };
const ONE_SHOT_TIME: Record<string, number> = { "emote-yes": 0.9, "emote-no": 0.9, "interact-right": 0.8, "pick-up": 0.9, jump: 0.6 };

/** 미니게임이 정하는 자세. 빠진 값은 0 (똑바로 서기) */
export interface Pose {
  legL: number; // 앞으로 들면 음수
  legR: number;
  armL: number; // 앞으로 들면 음수
  armR: number;
  armLz: number; // 바깥으로 벌리기 +
  armRz: number;
  headX: number; // 고개 숙이기 +
  headY: number;
  lean: number; // 상체 앞으로 숙이기 +
  twist: number; // 상체 돌리기
  bodyY: number;
  sit: number; // 0..1 바닥에 앉기 (다리를 앞으로)
  chair: number; // 0..1 의자에 앉기
  lie: number; // 0..1 등을 대고 눕기
}
const ZERO: Pose = { legL: 0, legR: 0, armL: 0, armR: 0, armLz: 0, armRz: 0, headX: 0, headY: 0, lean: 0, twist: 0, bodyY: 0, sit: 0, chair: 0, lie: 0 };

const mats = new Map<number, THREE.MeshStandardMaterial>();
function mat(c: number): THREE.MeshStandardMaterial {
  let m = mats.get(c);
  if (!m) mats.set(c, (m = new THREE.MeshStandardMaterial({ color: c, roughness: 0.72 })));
  return m;
}
const boxGeo = new THREE.BoxGeometry(1, 1, 1);
type V3 = [number, number, number];
function box(parent: THREE.Object3D, color: number, pos: V3, size: V3, rot?: V3): THREE.Mesh {
  const m = new THREE.Mesh(boxGeo, mat(color));
  m.position.set(...pos);
  m.scale.set(...size);
  if (rot) m.rotation.set(...rot);
  m.castShadow = true;
  m.receiveShadow = true;
  parent.add(m);
  return m;
}

export class Person {
  readonly root = new THREE.Group(); // 위치·방향 (rotation.y 0 = +z를 본다)
  private inner = new THREE.Group(); // 눕기 회전
  private body = new THREE.Group(); // 위아래 흔들림
  private torso = new THREE.Group(); // 엉덩이에서 숙인다
  private head = new THREE.Group();
  private legL = new THREE.Group();
  private legR = new THREE.Group();
  private armL = new THREE.Group();
  private armR = new THREE.Group();
  readonly handL = new THREE.Group();
  readonly handR = new THREE.Group();
  private hat: THREE.Object3D | null = null;
  private rig: HeroRig | null = null;
  private hatKey: string | null = null;
  private dims: Dims;
  private cur: Pose = { ...ZERO };
  private phase = 0;
  private swing = 0;
  private shot = "";
  private shotT = 0;
  private time = Math.random() * 10;
  /** 미니게임 자세 (null이면 보통 동작) */
  pose: Partial<Pose> | null = null;
  basePose = "idle";
  stage: StageKey;
  ready: Promise<void> = Promise.resolve();
  look: string;
  readonly role: string | null;

  constructor(look: string, stage: StageKey, pose = "idle", role: string | null = null) {
    this.look = look;
    this.stage = stage;
    this.basePose = pose;
    this.role = role && role in OUTFITS ? role : null;
    this.dims = DIMS[this.role ? "adult" : stage];
    this.root.add(this.inner);
    this.inner.add(this.body);
    this.build();
  }

  get height(): number {
    if (this.rig) return this.rig.height;
    const d = this.dims;
    return d.leg + d.torso + d.head + 0.06;
  }
  /** 몸 치수 (미니게임 무대가 쓴다) */
  get size(): Readonly<Dims> {
    return this.dims;
  }
  get torsoGroup(): THREE.Group {
    return this.torso;
  }
  get headGroup(): THREE.Group {
    return this.head;
  }
  legGroup(s: "L" | "R"): THREE.Group {
    return s === "L" ? this.legL : this.legR;
  }

  /** 단계가 바뀌면 몸을 새로 만든다 */
  setStage(stage: StageKey): void {
    if (stage === this.stage) return;
    this.stage = stage;
    if (this.role) return;
    this.dims = DIMS[stage];
    if (this.rig) {
      this.rig.root.removeFromParent();
      this.rig = null;
    }
    for (const g of [this.body, this.torso, this.head, this.legL, this.legR, this.armL, this.armR, this.handL, this.handR]) g.clear();
    this.build();
    if (this.hatKey) this.setHat(this.hatKey);
  }

  // ---------------- 만들기 ----------------
  private build(): void {
    if (!this.role && this.look === HERO_LOOK && hasHero(this.stage)) {
      // 참고 그림으로 만든 3D 주인공: 손·머리 자리만 body 에 두고 뼈를 따라가게 한다
      const base = DIMS[this.stage];
      this.rig = new HeroRig(this.stage, base.leg + base.torso + base.head + 0.06);
      this.dims = this.rig.dims(base);
      this.body.add(this.rig.root, this.handL, this.handR, this.head);
      return;
    }
    const l = LOOK_TABLE[this.look] ?? LOOK_TABLE["male-a"];
    const d = this.dims;
    const w = d.shoulder;
    // 뼈대: 다리는 엉덩이에서, 상체는 엉덩이 위에서, 팔은 어깨에서, 머리는 목에서 돈다
    for (const [leg, s] of [[this.legL, -1], [this.legR, 1]] as const) {
      leg.position.set((s * w) / 4.2, d.leg, 0);
      this.body.add(leg);
    }
    this.torso.position.y = d.leg;
    this.body.add(this.torso);
    for (const [arm, s] of [[this.armL, -1], [this.armR, 1]] as const) {
      arm.position.set(s * (w / 2 + d.limb / 2), d.torso - d.limb * 0.5, 0);
      this.torso.add(arm);
    }
    this.handL.position.y = this.handR.position.y = -d.arm;
    this.armL.add(this.handL);
    this.armR.add(this.handR);
    this.head.position.y = d.torso;
    this.torso.add(this.head);
    OUTFITS[(this.role ?? this.stage) as keyof typeof OUTFITS](this, l, d);
    this.buildHead(l, d);
  }

  /** 다리 한쪽: 허벅지(+정강이) 색과 신발 */
  legPart(leg: "L" | "R", thigh: number, shin: number | null, shoe: number, sole: number, opts: { width?: number; sock?: number; stripe?: number; shoeAccent?: number; cuff?: number } = {}): void {
    const d = this.dims;
    const g = this.legGroup(leg);
    const lw = (opts.width ?? 1) * d.limb * 1.15;
    const shoeH = Math.max(0.05, d.leg * 0.12);
    const upper = shin === null ? d.leg - shoeH : (d.leg - shoeH) * 0.5;
    box(g, thigh, [0, -upper / 2, 0], [lw, upper, lw * 1.05]);
    if (shin !== null) {
      const lower = d.leg - shoeH - upper;
      box(g, shin, [0, -upper - lower / 2, 0], [lw * 0.86, lower, lw * 0.9]);
      if (opts.sock !== undefined) {
        const sh = lower * 0.55;
        box(g, opts.sock, [0, -d.leg + shoeH + sh / 2, 0], [lw * 0.9, sh, lw * 0.94]);
        if (opts.stripe !== undefined) for (const k of [0.62, 0.8]) box(g, opts.stripe, [0, -d.leg + shoeH + sh * k, 0], [lw * 0.92, sh * 0.1, lw * 0.96]);
      }
    }
    if (opts.cuff !== undefined) box(g, opts.cuff, [0, -d.leg + shoeH + 0.03, 0], [lw * 1.02, 0.06, lw * 1.07]);
    // 하이탑 운동화: 굵은 밑창 + 발등 + 포인트 색
    const len = lw * 1.75;
    box(g, sole, [0, -d.leg + shoeH * 0.18, lw * 0.28], [lw * 1.16, shoeH * 0.36, len]);
    box(g, shoe, [0, -d.leg + shoeH * 0.62, lw * 0.22], [lw * 1.1, shoeH * 0.6, len * 0.92]);
    if (opts.shoeAccent !== undefined) box(g, opts.shoeAccent, [0, -d.leg + shoeH * 0.62, lw * 0.22], [lw * 1.13, shoeH * 0.3, len * 0.45]);
  }

  /** 팔 한쪽: 소매(+아래팔)와 손 */
  armPart(arm: "L" | "R", sleeve: number, forearm: number | null, skin: number, opts: { cuff?: number; stripe?: number; puffy?: number } = {}): void {
    const d = this.dims;
    const g = arm === "L" ? this.armL : this.armR;
    const aw = d.limb * (opts.puffy ?? 1.05);
    const hand = d.limb * 0.9;
    const reach = d.arm - hand * 0.6;
    const upper = forearm === null ? reach : reach * 0.5;
    box(g, sleeve, [0, -upper / 2 + d.limb * 0.25, 0], [aw, upper + d.limb * 0.5, aw * 1.05]);
    if (forearm !== null) box(g, forearm, [0, -upper - (reach - upper) / 2, 0], [aw * 0.85, reach - upper, aw * 0.88]);
    if (opts.cuff !== undefined) box(g, opts.cuff, [0, -reach + 0.025, 0], [aw * 1.04, 0.05, aw * 1.08]);
    if (opts.stripe !== undefined) for (const k of [0.1, 0.16]) box(g, opts.stripe, [0, -reach + k, 0], [aw * 1.05, 0.02, aw * 1.09]);
    box(g, skin, [0, -d.arm + hand / 2, 0], [hand, hand, hand]);
  }

  /** 몸통 상자 (높이 비율 from..to, 0 = 엉덩이, 1 = 어깨) */
  torsoBox(color: number, from: number, to: number, opts: { w?: number; d?: number; z?: number; x?: number } = {}): THREE.Mesh {
    const t = this.dims;
    const h = (to - from) * t.torso;
    return box(this.torso, color, [opts.x ?? 0, from * t.torso + h / 2, opts.z ?? 0], [(opts.w ?? 1) * t.shoulder, h, (opts.d ?? 1) * t.depth]);
  }
  /** 몸통 앞면(back이면 뒷면)에 붙이는 납작한 조각. 위치·크기는 어깨너비·몸통 높이 비율 */
  front(color: number, x: number, y: number, w: number, h: number, rotZ = 0, out = 1.0): THREE.Mesh {
    const t = this.dims;
    return box(this.torso, color, [x * t.shoulder, y * t.torso, (t.depth * out) / 2 + 0.006], [w * t.shoulder, h * t.torso, 0.012], [0, 0, rotZ]);
  }
  /** 몸통에 붙는 아무 상자 (미터) */
  part(color: number, pos: V3, size: V3, parent: THREE.Object3D = this.torso): THREE.Mesh {
    return box(parent, color, pos, size);
  }

  private buildHead(l: Look, d: Dims): void {
    const h = this.head;
    const s = d.head;
    const W = s * 1.08;
    const D = s * 0.98;
    const fz = D / 2 + 0.004; // 얼굴 앞면
    box(h, l.skin, [0, s * 0.06, 0], [d.limb * 0.9, s * 0.16, d.limb * 0.9]); // 목
    box(h, l.skin, [0, s * 0.62, 0], [W, s, D]);
    for (const k of [-1, 1]) box(h, l.skin, [k * (W / 2 + 0.01), s * 0.58, 0], [0.03, s * 0.2, s * 0.14]); // 귀
    const brow = l.hair === 0xb8b0a8 ? 0x8a847c : 0x141416;
    // 눈: 갈색 눈동자 + 하이라이트, 굵은 눈썹, 씩 웃는 입
    for (const k of [-1, 1]) {
      box(h, 0x2a1a12, [k * s * 0.2, s * 0.56, fz], [s * 0.13, s * 0.17, 0.01]);
      box(h, 0x6b3a1e, [k * s * 0.2, s * 0.52, fz + 0.002], [s * 0.1, s * 0.07, 0.008]);
      box(h, 0xffffff, [k * s * 0.2 - s * 0.03, s * 0.61, fz + 0.004], [s * 0.04, s * 0.045, 0.006]);
      box(h, brow, [k * s * 0.21, s * 0.73, fz + 0.002], [s * 0.2, s * 0.05, 0.012], [0, 0, k * 0.18]);
      box(h, 0xf09a8a, [k * s * 0.33, s * 0.43, fz], [s * 0.11, s * 0.05, 0.006]); // 볼
    }
    box(h, l.skin === SKIN[4] ? 0x8a5236 : 0xd08a64, [0, s * 0.46, fz + 0.004], [s * 0.07, s * 0.06, 0.02]); // 코
    box(h, 0x7a2e24, [s * 0.03, s * 0.34, fz], [s * 0.2, s * 0.035, 0.01], [0, 0, -0.12]);
    if (this.role === "librarian" || this.role === "grandma") {
      // 안경
      for (const k of [-1, 1]) {
        box(h, 0x2a2f37, [k * s * 0.2, s * 0.56, fz + 0.012], [s * 0.24, s * 0.03, 0.01]);
        box(h, 0x2a2f37, [k * s * 0.2, s * 0.44, fz + 0.012], [s * 0.24, s * 0.03, 0.01]);
      }
    }
    this.buildHair(l, s, W, D);
  }

  private buildHair(l: Look, s: number, W: number, D: number): void {
    const h = this.head;
    const c = l.hair;
    const top = s * 1.12;
    box(h, c, [0, top - s * 0.02, -s * 0.02], [W * 1.04, s * 0.14, D * 1.04]); // 정수리
    const back = (len: number) => box(h, c, [0, top - len / 2 - s * 0.05, -D / 2 - 0.012], [W * 1.04, len, s * 0.1]);
    const sides = (len: number) => {
      for (const k of [-1, 1]) box(h, c, [k * (W / 2 + 0.012), top - len / 2 - s * 0.05, -s * 0.06], [s * 0.07, len, D * 0.86]);
    };
    const bangs = (hgt: number) => box(h, c, [0, top - hgt / 2 - s * 0.03, D / 2 + 0.01], [W * 1.02, hgt, s * 0.1]);
    switch (l.style) {
      case "spiky": {
        // 참고 그림의 삐죽삐죽 머리: 위로 솟은 덩어리 + 이마로 내려온 굵은 가닥 + 옆머리
        back(s * 0.62);
        sides(s * 0.36);
        const spikes: [number, number, number, number, number][] = [
          [-0.34, 0.1, 0.12, -0.5, 0.3], [-0.12, 0.16, 0.18, -0.2, 0.1], [0.12, 0.18, 0.06, 0.25, 0.0], [0.34, 0.12, 0.16, 0.55, 0.2],
          [-0.22, 0.14, -0.22, -0.3, -0.4], [0.18, 0.2, -0.26, 0.3, -0.4], [0.0, 0.28, -0.08, 0.05, -0.1],
        ];
        for (const [x, y, z, rz, rx] of spikes) box(h, c, [x * s, top + y * s * 0.9, z * s], [s * 0.3, s * 0.3, s * 0.3], [rx, 0.3 * x, rz]);
        for (const [x, rz, len] of [[-0.32, 0.35, 0.3], [-0.1, -0.15, 0.36], [0.16, 0.25, 0.28], [0.36, -0.4, 0.22]] as const)
          box(h, c, [x * s, top - len * s * 0.45, D / 2 + 0.01], [s * 0.2, len * s, s * 0.1], [0, 0, rz]);
        break;
      }
      case "short":
        back(s * 0.5);
        sides(s * 0.28);
        bangs(s * 0.16);
        break;
      case "buzz":
        back(s * 0.4);
        sides(s * 0.2);
        break;
      case "long":
        back(s * 1.0);
        sides(s * 0.85);
        bangs(s * 0.2);
        break;
      case "bob":
        back(s * 0.72);
        sides(s * 0.62);
        bangs(s * 0.2);
        break;
      case "bun":
        back(s * 0.55);
        sides(s * 0.4);
        box(h, c, [0, top + s * 0.16, -s * 0.22], [s * 0.36, s * 0.3, s * 0.32]);
        bangs(s * 0.14);
        break;
      case "ponytail":
        back(s * 0.62);
        sides(s * 0.42);
        box(h, c, [0, top - s * 0.35, -D / 2 - s * 0.16], [s * 0.2, s * 0.6, s * 0.2], [-0.25, 0, 0]);
        bangs(s * 0.18);
        break;
    }
    if (l.band !== null) {
      // 머리띠 + 앞쪽의 흰 ‹‹ 무늬
      const y = top - s * 0.3;
      box(h, l.band, [0, y, 0], [W * 1.1, s * 0.15, D * 1.1]);
      for (const k of [-0.07, 0.07])
        for (const sgn of [-1, 1]) box(h, 0xffffff, [k * s - s * 0.01, y + sgn * s * 0.025, D * 0.55 + 0.006], [s * 0.08, s * 0.025, 0.008], [0, 0, sgn * 0.7]);
    }
    if (this.role === "baker") {
      // 요리사 모자
      box(h, 0xffffff, [0, top + s * 0.1, 0], [W * 1.02, s * 0.22, D * 1.02]);
      box(h, 0xffffff, [0, top + s * 0.36, 0], [W * 1.18, s * 0.34, D * 1.14]);
    } else if (this.role === "coach") {
      box(h, l.a, [0, top + s * 0.03, 0], [W * 1.08, s * 0.16, D * 1.06]);
      box(h, l.a, [0, top - s * 0.04, D * 0.62], [W * 1.0, s * 0.04, s * 0.32]);
    }
  }

  // ---------------- 움직이기 ----------------
  /** 예전 애니메이션 이름 호환: idle · walk · sprint · 한 번 동작 */
  play(name: string): void {
    if (name in ONE_SHOT_TIME) {
      this.shot = name;
      this.shotT = 0;
    }
  }

  update(dt: number, moving: boolean, running = false): void {
    this.time += dt;
    const d = this.dims;
    if (moving && this.shot) this.shot = "";
    this.swing += ((moving ? 1 : 0) - this.swing) * Math.min(1, dt * 10);
    const speed = (running ? 15 : 9.5) * WALK_RATE[this.stage] * (this.role === "grandma" ? 0.7 : 1);
    this.phase += dt * speed * Math.max(0.15, this.swing);
    const s = Math.sin(this.phase);
    const amp = (running ? 0.95 : 0.6) * this.swing;
    const t: Pose = { ...ZERO };
    t.legL = s * amp;
    t.legR = -s * amp;
    t.armL = -s * amp * 0.9;
    t.armR = s * amp * 0.9;
    t.armLz = t.armRz = 0.06;
    t.bodyY = Math.abs(Math.cos(this.phase)) * 0.04 * this.swing * (d.leg / 0.6) + Math.sin(this.time * 2.2) * 0.004 * (1 - this.swing);
    t.lean = running ? 0.14 * this.swing : 0;
    if (this.role === "grandma") t.lean += 0.18;
    // 아기는 가만히 있을 때 바닥에 앉아 있다 (참고 그림처럼)
    if (this.stage === "baby" && !this.role && this.swing < 0.3 && !this.shot) {
      t.sit = 1;
      t.armL = t.armR = -0.5;
      t.armLz = t.armRz = 0.25;
      t.headY = Math.sin(this.time * 0.9) * 0.15;
    }
    if (this.shot) {
      this.shotT += dt;
      const k = this.shotT / ONE_SHOT_TIME[this.shot];
      const env = Math.sin(Math.min(1, k) * Math.PI);
      if (this.shot === "emote-yes") {
        t.headX = Math.sin(this.shotT * 18) * 0.2 * env;
        t.armR = -2.7 * env;
        t.armRz = -0.2 + Math.sin(this.shotT * 16) * 0.35 * env;
      } else if (this.shot === "emote-no") {
        t.headY = Math.sin(this.shotT * 20) * 0.4 * env;
        t.headX = 0.2 * env;
      } else if (this.shot === "interact-right") {
        t.armR = -1.4 * env;
        t.lean = 0.12 * env;
      } else if (this.shot === "pick-up") {
        t.bodyY -= 0.12 * env * (d.leg / 0.6);
        t.lean = 0.55 * env;
        t.armL = t.armR = -1.1 * env;
      } else if (this.shot === "jump") {
        t.bodyY += Math.sin(Math.min(1, k) * Math.PI) * 0.25;
        t.armL = t.armR = -2.5 * env;
        t.armLz = t.armRz = 0.3 * env;
        t.legL = t.legR = -0.3 * env;
      }
      if (k >= 1) this.shot = "";
    }
    if (this.pose) Object.assign(t, { ...ZERO, armLz: 0.06, armRz: 0.06 }, this.pose);
    // 부드럽게 따라간다
    const f = Math.min(1, dt * 18);
    for (const k of Object.keys(t) as (keyof Pose)[]) this.cur[k] += (t[k] - this.cur[k]) * f;
    this.applyPose(this.cur);
  }

  /** 자세를 바로 적용한다 (sync: 손 위치까지 바로 계산) */
  private applyPose(c: Pose, sync = false): void {
    const d = this.dims;
    // 바닥에 앉기: 다리를 앞으로 뻗고 엉덩이를 내린다. 의자: 엉덩이를 무릎 높이로
    const sitDrop = c.sit * (d.leg - d.limb * 0.55) + c.chair * d.leg * 0.42;
    if (this.rig) {
      this.rig.apply(c);
      this.body.position.y = c.bodyY - (this.rig.joints.sit ? 0 : sitDrop);
      this.inner.rotation.x = (-c.lie * Math.PI) / 2;
      this.inner.position.y = c.lie * d.depth * 0.6;
      if (sync) this.root.updateMatrixWorld(true);
      this.rig.place(this.handL, "handL");
      this.rig.place(this.handR, "handR");
      this.rig.place(this.head, "head");
      if (sync) this.root.updateMatrixWorld(true);
      return;
    }
    this.legL.rotation.x = c.legL - c.sit * 1.5 - c.chair * 1.45;
    this.legR.rotation.x = c.legR - c.sit * 1.5 - c.chair * 1.45;
    this.armL.rotation.set(c.armL, 0, -c.armLz);
    this.armR.rotation.set(c.armR, 0, c.armRz);
    this.head.rotation.set(c.headX, c.headY, 0);
    this.torso.rotation.set(c.lean, c.twist, 0);
    this.body.position.y = c.bodyY - sitDrop;
    // 눕기: 몸 전체를 뒤로 눕히고 몸 두께만큼 띄운다
    this.inner.rotation.x = (-c.lie * Math.PI) / 2;
    this.inner.position.y = c.lie * d.depth * 0.6;
    if (sync) this.root.updateMatrixWorld(true);
  }

  /**
   * 손이 target(월드 좌표)에 닿도록 팔 각도를 찾는다 (물건 잡기·건반 누르기).
   * base 는 나머지 자세. 매 프레임 지난 답을 base 에 넣어 부르면 조금씩 따라간다.
   */
  reach(side: "L" | "R", target: THREE.Vector3, base: Partial<Pose>): { arm: number; armZ: number } {
    const full: Pose = { ...ZERO, armLz: 0.06, armRz: 0.06, ...base };
    const ka = side === "L" ? "armL" : "armR";
    const kz = side === "L" ? "armLz" : "armRz";
    const hand = side === "L" ? this.handL : this.handR;
    const v = new THREE.Vector3();
    const err = () => {
      this.applyPose(full, true);
      hand.getWorldPosition(v);
      return v.distanceToSquared(target);
    };
    let best = err();
    let step = 0.35;
    for (let it = 0; it < 7; it++) {
      for (const k of [ka, kz] as const) {
        for (const sgn of [1, -1]) {
          const old = full[k];
          full[k] = Math.max(-3.2, Math.min(1.6, old + sgn * step));
          const e = err();
          if (e < best) best = e;
          else full[k] = old;
        }
      }
      step *= 0.5;
    }
    this.applyPose(this.cur, true);
    return { arm: full[ka], armZ: full[kz] };
  }

  /** 손 위치 (월드) */
  handWorld(side: "L" | "R", out = new THREE.Vector3()): THREE.Vector3 {
    return (side === "L" ? this.handL : this.handR).getWorldPosition(out);
  }

  /** 손에 물건 들기 (null이면 내려놓기). 물건 원점이 손 위치 */
  hold(hand: "L" | "R", obj: THREE.Object3D | null): void {
    const g = hand === "L" ? this.handL : this.handR;
    for (const ch of [...g.children]) g.remove(ch);
    if (obj) g.add(obj);
  }

  /** 이동 방향을 향해 부드럽게 돈다 */
  face(dx: number, dz: number, amount = 0.25): void {
    if (Math.hypot(dx, dz) < 1e-4) return;
    const target = Math.atan2(dx, dz);
    let diff = target - this.root.rotation.y;
    diff = ((diff + Math.PI) % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2) - Math.PI;
    this.root.rotation.y += diff * amount;
  }
  lookAt(x: number, z: number): void {
    this.root.rotation.y = Math.atan2(x - this.root.position.x, z - this.root.position.z);
  }

  emote(name: "emote-yes" | "emote-no" | "interact-right" | "pick-up" | "jump"): void {
    this.play(name);
  }

  // ---------------- 모자 (상점 아이템) ----------------
  setHat(key: string | null): void {
    this.hatKey = key;
    if (this.hat) this.hat.removeFromParent();
    this.hat = key ? makeHat(key) : null;
    if (this.hat) {
      const s = this.dims.head;
      this.hat.scale.setScalar(s / 0.4);
      this.hat.position.y = this.rig ? s * 0.78 : s * 1.22;
      this.head.add(this.hat);
    }
  }
}

// ---------------- 단계별 옷 (참고 그림) ----------------
type Outfit = (p: Person, l: Look, d: Dims) => void;
const both = (f: (s: "L" | "R") => void) => {
  f("L");
  f("R");
};
const WHITE = 0xf4f2ec;
const OUTFITS: Record<StageKey | "mom" | "baker" | "librarian" | "grandma" | "coach" | "cafe", Outfit> = {
  // 아기: 흰 셔츠 + 파란 멜빵 바지, 파란 신발
  baby(p, l) {
    p.torsoBox(l.c, 0.35, 1);
    p.torsoBox(l.a, 0, 0.42, { w: 1.04, d: 1.04 });
    p.front(l.a, 0, 0.55, 0.6, 0.3, 0, 1.04); // 가슴받이
    for (const k of [-0.3, 0.3]) p.front(l.a, k, 0.82, 0.12, 0.36, 0, 1.04);
    for (const k of [-0.2, 0.2]) p.front(0xffffff, k, 0.66, 0.07, 0.07, 0, 1.08);
    both((s) => p.armPart(s, l.c, null, l.skin, { puffy: 1.2 }));
    both((s) => p.legPart(s, l.a, null, l.a, 0xffffff, { width: 1.15 }));
  },
  // 유치원생: 파란 지퍼 점퍼(높은 깃) + 검정 반바지 + 줄무늬 양말 + 크로스백
  kinder(p, l, d) {
    p.torsoBox(l.a, 0.05, 1, { w: 1.06, d: 1.08 });
    p.torsoBox(l.a, 0.95, 1.14, { w: 0.62, d: 0.9 }); // 높은 깃
    p.front(l.accent, 0, 0.55, 0.05, 1.05, 0, 1.08); // 주황 지퍼
    p.torsoBox(l.c, 0.0, 0.08, { w: 1.08, d: 1.1 }); // 밑단
    both((s) => p.armPart(s, l.a, null, l.skin, { cuff: l.c, puffy: 1.25 }));
    both((s) => p.legPart(s, l.b, l.skin, WHITE, l.accent, { width: 1.1, sock: WHITE, stripe: l.a, shoeAccent: l.a }));
    p.front(l.c, 0, 0.6, 0.08, 1.3, 0.75, 1.12); // 크로스백 끈
    p.part(l.c, [d.shoulder * 0.52, d.torso * 0.12, d.depth * 0.42], [d.shoulder * 0.42, d.torso * 0.38, d.depth * 0.35]);
    p.part(l.accent, [d.shoulder * 0.52, d.torso * 0.18, d.depth * 0.6 + 0.004], [d.shoulder * 0.12, d.torso * 0.08, 0.01]);
  },
  // 초등학생: 흰 티 + 파란 V넥 농구 저지 + 검정 반바지(흰 줄) + 긴 양말 + 책가방
  elementary(p, l, d) {
    p.torsoBox(l.c, 0.0, 1);
    p.torsoBox(l.a, 0.0, 0.92, { w: 1.04, d: 1.04 });
    p.front(l.c, -0.08, 0.86, 0.06, 0.24, -0.6, 1.04); // V넥
    p.front(l.c, 0.08, 0.86, 0.06, 0.24, 0.6, 1.04);
    p.front(l.accent, 0.28, 0.18, 0.14, 0.07, 0, 1.04); // 작은 로고
    both((s) => p.armPart(s, l.c, l.skin, l.skin));
    both((s) => p.legPart(s, l.b, l.skin, WHITE, l.a, { width: 1.12, sock: WHITE, stripe: l.a, shoeAccent: l.a }));
    for (const s of ["L", "R"] as const) p.part(WHITE, [(s === "L" ? -1 : 1) * d.limb * 0.66, -d.leg * 0.22, 0], [0.012, d.leg * 0.4, d.limb * 0.5], p.legGroup(s));
    // 책가방 (등) + 어깨끈
    p.torsoBox(l.b, 0.15, 0.9, { w: 0.82, d: 0.55, z: -d.depth * 0.75 });
    p.torsoBox(l.accent, 0.4, 0.48, { w: 0.5, d: 0.1, z: -d.depth * 1.04 });
    for (const k of [-0.3, 0.3]) p.front(0x22252c, k, 0.72, 0.09, 0.56, 0, 1.06);
  },
  // 중학생: 검정 후드(파란 소매, 주황 끈) + 크림 조거 바지
  middle(p, l) {
    p.torsoBox(l.b, 0.0, 1, { w: 1.06, d: 1.08 });
    p.front(0x2a2e36, 0, 0.28, 0.7, 0.3, 0, 1.08); // 캥거루 주머니
    p.front(l.accent, -0.1, 0.8, 0.035, 0.22, 0, 1.1);
    p.front(l.accent, 0.1, 0.8, 0.035, 0.22, 0, 1.1);
    p.torsoBox(l.b, 0.78, 1.08, { w: 0.9, d: 0.5, z: -0.07 }); // 후드
    both((s) => p.armPart(s, l.a, null, l.skin, { cuff: l.b, puffy: 1.2 }));
    both((s) => p.legPart(s, l.c, null, WHITE, l.a, { width: 1.3, cuff: l.c, shoeAccent: l.accent }));
  },
  // 고등학생: 검정 교복 재킷(파란 테두리) + 흰 셔츠 + 넥타이 + 검정 바지
  high(p, l) {
    const tie = l.a;
    p.torsoBox(l.b, 0.0, 1, { w: 1.06, d: 1.06 });
    p.front(WHITE, 0, 0.74, 0.36, 0.52, 0, 1.06); // 셔츠
    p.front(tie, 0, 0.64, 0.1, 0.52, 0, 1.08); // 넥타이
    p.front(0x2b44d6, -0.2, 0.62, 0.03, 0.75, 0.18, 1.08); // 파란 테두리
    p.front(0x2b44d6, 0.2, 0.62, 0.03, 0.75, -0.18, 1.08);
    for (const y of [0.4, 0.22]) p.front(0xd9d4c8, -0.14, y, 0.06, 0.05, 0, 1.08);
    p.front(0xc8ccd6, 0.3, 0.72, 0.12, 0.1, 0, 1.08); // 학교 배지
    both((s) => p.armPart(s, l.b, null, l.skin, { cuff: WHITE }));
    both((s) => p.legPart(s, l.b, null, WHITE, l.accent, { width: 1.1, shoeAccent: l.accent }));
  },
  // 대학생: 파란 바시티 재킷(크림 소매, 줄무늬) + 흰 티 + 검정 카고 바지 + 크로스백
  university(p, l, d) {
    p.torsoBox(l.a, 0.0, 1, { w: 1.08, d: 1.08 });
    p.front(WHITE, 0, 0.62, 0.3, 0.75, 0, 1.08); // 흰 티
    p.torsoBox(l.c, 0.0, 0.07, { w: 1.1, d: 1.1 }); // 밑단 시보리
    p.torsoBox(l.c, 0.93, 1.03, { w: 0.62, d: 0.98 });
    for (const y of [0.5, 0.3]) p.front(l.c, -0.2, y, 0.05, 0.05, 0, 1.1);
    both((s) => p.armPart(s, l.c, null, l.skin, { cuff: l.a, stripe: l.a, puffy: 1.25 }));
    both((s) => p.legPart(s, l.b, null, WHITE, l.accent, { width: 1.35, shoeAccent: l.accent }));
    for (const s of ["L", "R"] as const) p.part(l.b === 0x1b1d24 ? 0x2a2d36 : l.b, [(s === "L" ? -1 : 1) * d.limb * 0.8, -d.leg * 0.45, 0], [d.limb * 0.3, d.leg * 0.2, d.limb * 0.8], p.legGroup(s)); // 카고 주머니
    p.front(0x1b1d24, 0, 0.55, 0.08, 1.25, -0.8, 1.14); // 크로스백 끈
    p.part(0x1b1d24, [-d.shoulder * 0.28, d.torso * 0.46, d.depth * 0.68], [d.shoulder * 0.42, d.torso * 0.28, d.depth * 0.42]);
    p.part(l.accent, [-d.shoulder * 0.28, d.torso * 0.46, d.depth * 0.9 + 0.004], [d.shoulder * 0.18, d.torso * 0.08, 0.01]);
  },
  // ----- 어른 (동네 사람) -----
  mom(p, l) {
    p.torsoBox(l.c, 0, 1);
    p.torsoBox(l.a, 0, 1, { w: 1.06, d: 1.06 });
    p.front(l.c, 0, 0.6, 0.3, 0.8, 0, 1.06);
    both((s) => p.armPart(s, l.a, null, l.skin));
    both((s) => p.legPart(s, l.b, null, WHITE, 0x8a8f99));
  },
  baker(p, l) {
    p.torsoBox(WHITE, 0, 1, { w: 1.1, d: 1.1 });
    for (const y of [0.75, 0.55]) for (const x of [-0.12, 0.12]) p.front(0x8a8f99, x, y, 0.05, 0.04, 0, 1.1);
    p.torsoBox(0x8b5e3c, -0.02, 0.45, { w: 1.12, d: 1.12 }); // 앞치마
    both((s) => p.armPart(s, WHITE, null, l.skin, { puffy: 1.15 }));
    both((s) => p.legPart(s, 0x39414d, null, 0x22252c, 0x111111));
  },
  librarian(p, l) {
    p.torsoBox(l.c, 0, 1);
    p.torsoBox(l.a, 0, 1, { w: 1.06, d: 1.06 });
    p.front(l.c, 0, 0.62, 0.28, 0.7, 0, 1.06);
    both((s) => p.armPart(s, l.a, null, l.skin));
    both((s) => p.legPart(s, 0x39414d, null, 0x4a3a30, 0x2a201a));
  },
  grandma(p, l, d) {
    p.torsoBox(l.c, 0, 1);
    p.torsoBox(l.a, 0, 1, { w: 1.08, d: 1.08 });
    for (const y of [0.7, 0.5, 0.3]) p.front(0xffffff, 0, y, 0.05, 0.05, 0, 1.08);
    p.torsoBox(0x6a5a7a, -(d.leg * 0.72) / d.torso, 0.02, { w: 1.1, d: 1.12 }); // 긴 치마
    both((s) => p.armPart(s, l.a, null, l.skin));
    both((s) => p.legPart(s, l.skin, null, 0x5a4a3e, 0x2a201a));
  },
  coach(p, l) {
    p.torsoBox(l.a, 0, 1, { w: 1.08, d: 1.08 });
    p.front(WHITE, 0, 0.55, 0.04, 1.0, 0, 1.08);
    p.front(0xc8ccd6, 0.05, 0.7, 0.06, 0.06, 0, 1.12); // 호루라기
    both((s) => p.armPart(s, l.a, null, l.skin, { stripe: WHITE }));
    both((s) => p.legPart(s, l.a, null, WHITE, 0x22252c, { shoeAccent: l.accent }));
  },
  cafe(p, l) {
    p.torsoBox(WHITE, 0, 1);
    p.torsoBox(0x2a2f37, -0.05, 0.75, { w: 1.08, d: 1.08 }); // 검정 앞치마
    p.front(0xff6b1a, 0, 0.55, 0.22, 0.08, 0, 1.08);
    both((s) => p.armPart(s, WHITE, l.skin, l.skin));
    both((s) => p.legPart(s, 0x1b2340, null, WHITE, 0x22252c));
  },
};

function makeHat(key: string): THREE.Object3D {
  const g = new THREE.Group();
  const m = (c: number, emissive = 0) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.5, emissive, emissiveIntensity: emissive ? 0.25 : 0 });
  if (key === "cap") {
    const crown = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.12, 0.43), m(0x1f5eff));
    const brim = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.03, 0.16), m(0x1a4bd0));
    brim.position.set(0, -0.045, 0.28);
    g.add(crown, brim);
  } else if (key === "crown") {
    g.add(new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.08, 0.4), m(0xffc531, 0xffb300)));
    for (let i = 0; i < 3; i++)
      for (const z of [-0.18, 0.18]) {
        const spike = new THREE.Mesh(new THREE.BoxGeometry(0.07, 0.1, 0.04), m(0xffc531, 0xffb300));
        spike.position.set(-0.14 + i * 0.14, 0.09, z);
        g.add(spike);
      }
    const gem = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.06, 0.02), m(0xff4d88, 0xff4d88));
    gem.position.set(0, 0, 0.21);
    g.add(gem);
  } else if (key === "bunny") {
    g.add(new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.035, 0.06), m(0xffffff)));
    for (const s of [-1, 1]) {
      const ear = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.28, 0.045), m(0xffffff));
      ear.position.set(s * 0.1, 0.15, 0);
      ear.rotation.z = -s * 0.15;
      const inside = new THREE.Mesh(new THREE.BoxGeometry(0.04, 0.2, 0.01), m(0xffb3c7));
      inside.position.set(0, 0, 0.025);
      ear.add(inside);
      g.add(ear);
    }
  }
  g.traverse((o) => ((o as THREE.Mesh).castShadow = true));
  return g;
}
