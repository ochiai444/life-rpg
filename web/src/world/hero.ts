// 주인공 3D 모델 (참고 그림을 3D 로 만든 GLB + tools/rig_hero.py 로 넣은 뼈대).
// 블록 캐릭터와 같은 Pose 값(팔·다리·고개 각도)으로 뼈를 돌린다. 모델이 없는 단계는 블록 캐릭터를 쓴다.
import * as THREE from "three";
import { GLTFLoader, type GLTF } from "three/examples/jsm/loaders/GLTFLoader.js";
import * as SkeletonUtils from "three/examples/jsm/utils/SkeletonUtils.js";
import type { StageKey } from "../core/rules";

/** 키 1 기준 관절 비율 (public/assets/models/hero/joints.json) */
export interface HeroJoints {
  hip: number;
  knee: number;
  ankle: number;
  shoulderY: number;
  shoulderX: number;
  elbow: [number, number];
  wrist: [number, number];
  hand: number;
  neck: number;
  headTop: number;
  sit?: boolean;
}
const BASE = import.meta.env.BASE_URL + "assets/models/hero/";
const loaded = new Map<StageKey, { gltf: GLTF; joints: HeroJoints }>();
/** 주인공 모델을 쓰는 외형 (캐릭터 만들기의 첫 번째) */
export const HERO_LOOK = "male-a";

/** 있는 단계의 주인공 모델을 모두 읽어 둔다 (없으면 조용히 넘어간다) */
export async function preloadHeroes(): Promise<void> {
  let table: Record<string, HeroJoints>;
  try {
    const res = await fetch(BASE + "joints.json");
    if (!res.ok) return;
    table = await res.json();
  } catch {
    return;
  }
  const loader = new GLTFLoader();
  await Promise.all(
    Object.entries(table).map(async ([stage, joints]) => {
      try {
        const gltf = await loader.loadAsync(`${BASE}${stage}.glb`);
        gltf.scene.traverse((o) => {
          const m = o as THREE.SkinnedMesh;
          if (m.isMesh) {
            m.castShadow = true;
            m.receiveShadow = true;
            m.frustumCulled = false;
            const mat = m.material as THREE.MeshStandardMaterial;
            if (mat && "roughness" in mat) {
              mat.roughness = Math.max(mat.roughness, 0.8);
              mat.metalness = 0;
            }
          }
        });
        loaded.set(stage as StageKey, { gltf, joints });
      } catch {
        /* 그 단계는 블록 캐릭터 */
      }
    }),
  );
}
export function hasHero(stage: StageKey): boolean {
  return loaded.has(stage);
}

/** Person 의 Pose 에서 쓰는 값 */
export interface RigPose {
  legL: number;
  legR: number;
  armL: number;
  armR: number;
  armLz: number;
  armRz: number;
  headX: number;
  headY: number;
  lean: number;
  twist: number;
  sit: number;
  chair: number;
}

interface BoneInfo {
  bone: THREE.Bone;
  parent: BoneInfo | null;
  restModel: THREE.Quaternion; // 모델 공간에서 쉬는 자세 방향
  parentRestModel: THREE.Quaternion; // 부모(뼈가 아닌 노드일 때) 방향
  delta: THREE.Euler;
  acc: THREE.Quaternion; // 이번 프레임까지 쌓인 회전 (모델 공간)
  model: THREE.Quaternion;
}

const _q = new THREE.Quaternion();
const _q2 = new THREE.Quaternion();
const _v = new THREE.Vector3();
const _m = new THREE.Matrix4();

export class HeroRig {
  readonly root: THREE.Object3D;
  readonly joints: HeroJoints;
  readonly height: number;
  private bones = new Map<string, BoneInfo>();
  private order: BoneInfo[] = [];
  /** 블록 캐릭터의 팔 기본 벌림(0.06)과 모델의 A 자세 차이 */
  private restSpread: number;

  constructor(stage: StageKey, height: number) {
    const src = loaded.get(stage)!;
    this.joints = src.joints;
    this.height = height;
    this.root = SkeletonUtils.clone(src.gltf.scene);
    this.root.scale.setScalar(height);
    // 모델 공간(크기 1, 원점) 기준 쉬는 자세 방향을 잰다
    const holder = new THREE.Group();
    holder.add(this.root);
    this.root.scale.setScalar(1);
    holder.updateMatrixWorld(true);
    this.root.traverse((o) => {
      if (!(o as THREE.Bone).isBone) return;
      const bone = o as THREE.Bone;
      const parentBone = (bone.parent as THREE.Bone)?.isBone ? (bone.parent as THREE.Bone) : null;
      const info: BoneInfo = {
        bone,
        parent: parentBone ? this.bones.get(parentBone.name)! : null,
        restModel: bone.getWorldQuaternion(new THREE.Quaternion()),
        parentRestModel: bone.parent!.getWorldQuaternion(new THREE.Quaternion()),
        delta: new THREE.Euler(),
        acc: new THREE.Quaternion(),
        model: new THREE.Quaternion(),
      };
      this.bones.set(bone.name, info);
      this.order.push(info); // traverse 는 부모를 먼저 지난다
    });
    holder.remove(this.root);
    this.root.scale.setScalar(height);
    const j = this.joints;
    this.restSpread = Math.atan2(j.wrist[0] - j.shoulderX, j.shoulderY - j.wrist[1]);
  }

  /** 블록 캐릭터와 같은 치수 (미니게임 무대가 손·의자 높이를 맞출 때 쓴다) */
  dims(base: { shoulder: number; depth: number; limb: number }): { head: number; torso: number; leg: number; shoulder: number; depth: number; arm: number; limb: number } {
    const j = this.joints;
    const H = this.height;
    const leg = j.hip * H;
    const torso = (j.shoulderY + 0.03 - j.hip) * H;
    return {
      leg,
      torso,
      head: H - leg - torso - 0.06,
      shoulder: Math.max(base.shoulder, j.shoulderX * 2 * H),
      depth: base.depth,
      arm: Math.hypot(j.wrist[0] - j.shoulderX, j.shoulderY - j.wrist[1]) * H + (j.wrist[1] - j.hand) * H * 0.6,
      limb: base.limb,
    };
  }

  private set(name: string, x: number, y = 0, z = 0): void {
    const b = this.bones.get(name);
    if (b) b.delta.set(x, y, z);
  }

  /** 자세를 뼈 회전으로. 블록 캐릭터의 L 은 -x 쪽이라 모델의 _R 뼈다 */
  apply(c: RigPose): void {
    for (const b of this.order) b.delta.set(0, 0, 0);
    if (this.joints.sit) {
      // 앉아 있는 아기 모델: 다리는 그대로 두고 윗몸·팔·고개만 움직인다
      c = { ...c, legL: 0, legR: 0, sit: 0, chair: 0 };
    }
    const knee = (leg: number) => Math.max(0, leg) * 0.9 + Math.max(0, -leg) * 0.25;
    this.set("upperLeg_R", c.legL - c.sit * 1.5 - c.chair * 1.45);
    this.set("upperLeg_L", c.legR - c.sit * 1.5 - c.chair * 1.45);
    this.set("lowerLeg_R", knee(c.legL) + c.chair * 1.45 + c.sit * 0.05);
    this.set("lowerLeg_L", knee(c.legR) + c.chair * 1.45 + c.sit * 0.05);
    this.set("foot_R", -c.chair * 0.1);
    this.set("foot_L", -c.chair * 0.1);
    this.set("upperArm_R", c.armL, 0, -(c.armLz - this.restSpread));
    this.set("upperArm_L", c.armR, 0, c.armRz - this.restSpread);
    const elbow = (arm: number) => -(0.12 + Math.max(0, -arm) * 0.12);
    this.set("lowerArm_R", elbow(c.armL));
    this.set("lowerArm_L", elbow(c.armR));
    this.set("spine", c.lean * 0.5, c.twist * 0.5);
    this.set("chest", c.lean * 0.5, c.twist * 0.5);
    this.set("neck", c.headX * 0.35, c.headY * 0.35);
    this.set("head", c.headX * 0.65, c.headY * 0.65);
    for (const b of this.order) {
      const parentAcc = b.parent ? b.parent.acc : _q.identity();
      b.acc.copy(parentAcc).multiply(_q2.setFromEuler(b.delta));
      b.model.copy(b.acc).multiply(b.restModel);
      const parentModel = b.parent ? b.parent.model : b.parentRestModel;
      b.bone.quaternion.copy(parentModel).invert().multiply(b.model);
    }
  }

  /** 손·머리 붙이는 자리를 뼈에 맞춘다 (body 그룹 기준) */
  place(group: THREE.Object3D, which: "handL" | "handR" | "head"): void {
    const name = which === "handL" ? "hand_R" : which === "handR" ? "hand_L" : "head";
    const b = this.bones.get(name);
    if (!b) return;
    const parent = group.parent!;
    b.bone.updateWorldMatrix(true, false);
    _m.copy(parent.matrixWorld).invert().multiply(b.bone.matrixWorld);
    _v.setFromMatrixPosition(_m);
    group.quaternion.copy(b.acc);
    if (which !== "head") {
      // 손바닥 가운데쯤
      const len = (this.joints.wrist[1] - this.joints.hand) * this.height * 0.55;
      _v.add(new THREE.Vector3(0, -len, 0).applyQuaternion(b.acc));
    }
    group.position.copy(_v);
  }
}
