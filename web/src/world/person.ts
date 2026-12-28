// 사람 캐릭터: Kenney Mini Characters (CC0) + 뼈대 애니메이션. 성장 단계에 따라 키가 자란다.
import * as THREE from "three";
import { person } from "./assets";
import type { StageKey } from "../core/rules";

export const MODEL_HEIGHT = 0.78;
export const STAGE_SCALE: Record<StageKey, number> = { baby: 1.25, kinder: 1.5, elementary: 1.75, middle: 2.0, high: 2.15, university: 2.25 };
const WALK_RATE: Record<StageKey, number> = { baby: 1.5, kinder: 1.35, elementary: 1.2, middle: 1.1, high: 1.05, university: 1.0 };
const ONE_SHOT = new Set(["emote-yes", "emote-no", "interact-right", "pick-up", "jump"]);

export class Person {
  readonly root = new THREE.Group(); // 위치·방향 (rotation.y 0 = +z를 본다)
  private inner = new THREE.Group();
  private mixer: THREE.AnimationMixer | null = null;
  private actions = new Map<string, THREE.AnimationAction>();
  private current: THREE.AnimationAction | null = null;
  private currentName = "";
  private oneShot = 0;
  private head: THREE.Object3D | null = null;
  private hat: THREE.Object3D | null = null;
  basePose = "idle";
  stage: StageKey;
  ready: Promise<void>;
  look: string;

  constructor(look: string, stage: StageKey, pose = "idle") {
    this.look = look;
    this.stage = stage;
    this.basePose = pose;
    this.root.add(this.inner);
    this.setStage(stage);
    this.ready = person(look).then(({ scene, clips }) => {
      this.inner.add(scene);
      this.head = scene.getObjectByName("head") ?? null;
      this.mixer = new THREE.AnimationMixer(scene);
      for (const clip of clips) this.actions.set(clip.name, this.mixer.clipAction(clip));
      this.mixer.addEventListener("finished", () => {
        this.oneShot = 0;
        this.play(this.basePose);
      });
      this.play(pose);
      if (this.pendingHat !== undefined) this.setHat(this.pendingHat);
    });
  }

  get height(): number {
    return MODEL_HEIGHT * STAGE_SCALE[this.stage];
  }

  setStage(stage: StageKey): void {
    this.stage = stage;
    this.inner.scale.setScalar(STAGE_SCALE[stage]);
  }

  play(name: string, rate = 1, fade = 0.18): void {
    if (name === this.currentName && !ONE_SHOT.has(name)) return;
    const action = this.actions.get(name);
    if (!action) return;
    action.reset();
    action.setEffectiveTimeScale(rate);
    if (ONE_SHOT.has(name)) {
      action.setLoop(THREE.LoopOnce, 1);
      action.clampWhenFinished = true;
      this.oneShot = 1;
    } else {
      action.setLoop(THREE.LoopRepeat, Infinity);
    }
    action.play();
    if (this.current && this.current !== action) this.current.crossFadeTo(action, fade, false);
    this.current = action;
    this.currentName = name;
  }

  update(dt: number, moving: boolean, running = false): void {
    this.mixer?.update(dt);
    if (this.oneShot > 0) {
      if (!moving) return;
      this.oneShot = 0; // 움직이면 동작을 끊고 걷는다
    }
    if (moving) {
      const name = running ? "sprint" : "walk";
      if (this.currentName !== name) this.play(name, WALK_RATE[this.stage]);
    } else if (this.currentName !== this.basePose) {
      this.play(this.basePose);
    }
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
    this.currentName = "";
    this.play(name, name === "jump" ? 1.3 : 1.1, 0.1);
  }

  // ---------------- 모자 (상점 아이템) ----------------
  private pendingHat?: string | null;
  setHat(key: string | null): void {
    this.pendingHat = key;
    if (!this.head) return;
    if (this.hat) this.hat.removeFromParent();
    this.hat = key ? makeHat(key) : null;
    if (this.hat) this.head.add(this.hat);
  }
}

function makeHat(key: string): THREE.Object3D {
  const g = new THREE.Group();
  const mat = (c: number, emissive = 0) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.5, emissive, emissiveIntensity: emissive ? 0.25 : 0 });
  if (key === "cap") {
    const dome = new THREE.Mesh(new THREE.SphereGeometry(0.2, 16, 10, 0, Math.PI * 2, 0, Math.PI / 2), mat(0x3b82f6));
    const brim = new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.02, 16, 1, false, -Math.PI / 2, Math.PI), mat(0x2563eb));
    brim.position.set(0, 0, 0.17);
    brim.scale.set(1, 1, 0.9);
    g.add(dome, brim);
    g.position.y = 0.3;
  } else if (key === "crown") {
    const band = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.15, 0.09, 20, 1, true), mat(0xffc531, 0xffb300));
    (band.material as THREE.MeshStandardMaterial).side = THREE.DoubleSide;
    g.add(band);
    for (let i = 0; i < 6; i++) {
      const spike = new THREE.Mesh(new THREE.ConeGeometry(0.035, 0.1, 6), mat(0xffc531, 0xffb300));
      const a = (i / 6) * Math.PI * 2;
      spike.position.set(Math.sin(a) * 0.14, 0.09, Math.cos(a) * 0.14);
      const gem = new THREE.Mesh(new THREE.SphereGeometry(0.02, 8, 6), mat(i % 2 ? 0x46b4ff : 0xff4d88, 0xff4d88));
      gem.position.set(Math.sin(a) * 0.152, 0.0, Math.cos(a) * 0.152);
      g.add(spike, gem);
    }
    g.position.y = 0.4;
  } else if (key === "bunny") {
    const band = new THREE.Mesh(new THREE.TorusGeometry(0.2, 0.015, 6, 24, Math.PI), mat(0xffffff));
    band.rotation.y = Math.PI / 2;
    g.add(band);
    for (const s of [-1, 1]) {
      const ear = new THREE.Mesh(new THREE.CapsuleGeometry(0.045, 0.18, 4, 8), mat(0xffffff));
      ear.position.set(s * 0.08, 0.3, 0);
      ear.rotation.z = -s * 0.2;
      const inside = new THREE.Mesh(new THREE.CapsuleGeometry(0.022, 0.13, 4, 8), mat(0xffb3c7));
      inside.position.set(0, 0, 0.03);
      ear.add(inside);
      g.add(ear);
    }
    g.position.y = 0.2;
  }
  g.traverse((o) => ((o as THREE.Mesh).castShadow = true));
  return g;
}
