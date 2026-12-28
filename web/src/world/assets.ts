// GLTF 모델 불러오기 (한 번 읽은 모델은 캐시해서 복제해 쓴다)
import * as THREE from "three";
import { GLTFLoader, type GLTF } from "three/examples/jsm/loaders/GLTFLoader.js";
import { clone as cloneSkinned } from "three/examples/jsm/utils/SkeletonUtils.js";

const BASE = import.meta.env.BASE_URL + "assets/";
const loader = new GLTFLoader();
const cache = new Map<string, Promise<GLTF>>();

export const LOOKS = ["female-b", "male-a", "female-c", "male-e", "female-f", "male-f", "female-e", "male-d", "female-d", "male-c", "female-a", "male-b"];

function path(kind: string, name: string): string {
  if (kind === "people") return `${BASE}models/people/character-${name}.glb`;
  return `${BASE}models/${kind}/${name}.gltf`;
}

export function loadGltf(kind: string, name: string): Promise<GLTF> {
  const url = path(kind, name);
  let p = cache.get(url);
  if (!p) {
    p = loader.loadAsync(url).then((g) => {
      g.scene.traverse((o) => {
        const mesh = o as THREE.Mesh;
        if (mesh.isMesh) {
          mesh.castShadow = true;
          mesh.receiveShadow = true;
          const mat = mesh.material as THREE.MeshStandardMaterial;
          if (mat && "roughness" in mat) {
            mat.roughness = Math.max(mat.roughness, 0.75);
            mat.metalness = 0;
          }
        }
      });
      return g;
    });
    cache.set(url, p);
  }
  return p;
}

/** 소품 복제본 (뼈대 없음) */
export async function model(kind: "city" | "furniture", name: string): Promise<THREE.Object3D> {
  const g = await loadGltf(kind, name);
  return g.scene.clone(true);
}

/** 사람 모델 복제본과 애니메이션 */
export async function person(look: string): Promise<{ scene: THREE.Object3D; clips: THREE.AnimationClip[] }> {
  const g = await loadGltf("people", LOOKS.includes(look) ? look : LOOKS[0]);
  return { scene: cloneSkinned(g.scene), clips: g.animations };
}

/** 미리 읽어 두기 (로딩 화면 진행률) */
export async function preload(list: [string, string][], onProgress: (done: number, total: number) => void): Promise<void> {
  let done = 0;
  await Promise.all(
    list.map(([k, n]) =>
      loadGltf(k, n)
        .catch(() => null)
        .then(() => onProgress(++done, list.length)),
    ),
  );
}
