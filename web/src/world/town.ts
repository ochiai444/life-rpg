// 열린 동네 (유치원생~대학생): 광장을 가운데 두고 학교 앞 · 햇살 공원 · 상점가 · 문화 거리 · 우리 동네가 이어진다.
// 좌표는 core/extras.ts 의 DISTRICTS 와 같다 (미니맵도 그걸 쓴다). 카메라는 +z 쪽에서 -z 쪽을 본다.
// 시야를 가리지 않게 높은 건물은 각 구역의 북쪽(-z)에만 두고, 남쪽에는 낮은 소품만 둔다.
import * as THREE from "three";
import { Builder, Cat, CITY, ICON, PLACES, addWanderers, finish, stageNames, type World } from "./scenes";
import { Person } from "./person";
import { type Character, type StageKey, canWork, stageOf } from "../core/rules";
import { FRIENDS, RESIDENTS, WORLD_BOUNDS } from "../core/extras";
import { hashString, seeded, type Rng } from "../core/minigames";

function kiosk(b: Builder, x: number, z: number, name: string, colors = [0xff5d5d, 0xffffff]): void {
  b.cube(0xfff4e0, [x, 1.0, z], [4.4, 2.0, 2.4], true);
  b.cube(0x8b5e3c, [x, 1.05, z + 1.25], [4.2, 0.12, 0.5]);
  for (let i = 0; i < 7; i++) {
    const awning = b.cube(colors[i % 2], [x - 2.1 + i * 0.7 + 0.35, 2.45, z + 1.05], [0.7, 0.12, 1.4]);
    awning.rotation.x = 0.35;
  }
  b.cube(colors[0], [x, 2.9, z], [4.6, 0.5, 2.5]);
  for (let i = 0; i < 5; i++) b.cube([0xffd43b, 0x69db7c, 0x74c0fc, 0xff8787, 0xb197fc][i], [x - 1.6 + i * 0.8, 1.32, z + 1.2], [0.4, 0.4, 0.3]);
  b.sign(name, [x, 3.55, z + 0.2], 3.4, 0.8);
  b.lamp(x, 2.3, z + 1.8, 0xffe0a0, 7);
}

/** 깔아 둔 길 (풀을 흩뿌릴 때 피한다) */
const PATHS: [number, number, number, number, number][] = [];
function onPath(x: number, z: number): boolean {
  return PATHS.some(([x0, z0, x1, z1, w]) => {
    const dx = x1 - x0, dz = z1 - z0;
    const t = Math.max(0, Math.min(1, ((x - x0) * dx + (z - z0) * dz) / (dx * dx + dz * dz)));
    return Math.hypot(x - x0 - t * dx, z - z0 - t * dz) < w / 2 + 0.6;
  });
}
function path(b: Builder, x0: number, z0: number, x1: number, z1: number, w = 3.2): void {
  PATHS.push([x0, z0, x1, z1, w]);
  const len = Math.hypot(x1 - x0, z1 - z0);
  // 아스팔트 길 + 노란 가운데 점선 + 양 끝 횡단보도
  const rot = Math.atan2(x1 - x0, z1 - z0);
  const m = b.cube(0x30353d, [(x0 + x1) / 2, 0.02, (z0 + z1) / 2], [w, 0.04, len]);
  m.rotation.y = rot;
  m.castShadow = false;
  const ux = (x1 - x0) / len, uz = (z1 - z0) / len;
  for (let t = 3; t < len - 3; t += 2.4) {
    const d = b.cube(0xffc23a, [x0 + ux * t, 0.045, z0 + uz * t], [0.12, 0.01, 1.1]);
    d.rotation.y = rot;
    d.castShadow = false;
  }
  for (let k = -2; k <= 2; k++) {
    const t = 1.2;
    const off = (k * w) / 5.5;
    const st = b.cube(0xf1efe8, [x0 + ux * t + uz * off, 0.046, z0 + uz * t - ux * off], [0.32, 0.01, 1.4]);
    st.rotation.y = rot;
    st.castShadow = false;
  }
}

function fence(b: Builder, x0: number, z: number, x1: number): void {
  for (let x = x0; x <= x1; x += 1.2) b.cube(0xf8f0e3, [x, 0.45, z], [0.14, 0.9, 0.14]);
  b.cube(0xf8f0e3, [(x0 + x1) / 2, 0.7, z], [x1 - x0, 0.1, 0.08]);
  b.cube(0xf8f0e3, [(x0 + x1) / 2, 0.35, z], [x1 - x0, 0.1, 0.08]);
}

function lampPost(b: Builder, x: number, z: number, light = true): void {
  b.prop("city", "streetlight", x, z, { scale: CITY, pad: 0.1 });
  // 나트륨 등: 빛나는 전구 (블룸) + 실제 조명
  b.glow(b.shape(new THREE.BoxGeometry(0.5, 0.12, 0.3), 0xffb066, [x - 0.62, 3.78, z], false, { emissive: 0xff8a2a, emissiveIntensity: 4 }), 0.05);
  if (light) b.lamp(x - 0.7, 3.6, z + 0.2, 0xff9a45, 14);
}

/** 볼라드: 광장 가장자리의 주황 불빛 기둥 */
function bollard(b: Builder, x: number, z: number): void {
  b.shape(new THREE.CylinderGeometry(0.16, 0.18, 0.9, 10), 0x2a2f37, [x, 0.45, z], true);
  b.glow(b.shape(new THREE.CylinderGeometry(0.165, 0.165, 0.12, 10), 0xff8a2a, [x, 0.78, z], false, { emissive: 0xff7a1a, emissiveIntensity: 3 }), 0.1);
}

function npc(b: Builder, look: string, stage: StageKey, x: number, z: number, rotY: number, role: string | null = null): Person {
  const p = new Person(look, stage, "idle", role);
  p.root.position.set(x, 0, z);
  p.root.rotation.y = rotY;
  b.root.add(p.root);
  b.box(x, z, 0.8, 0.8);
  return p;
}

export async function buildTown(c: Character, playerLook = ""): Promise<World> {
  PATHS.length = 0;
  const stage = stageOf(c).key;
  const uni = stage === "university";
  const b = new Builder(stage);
  const n = uni ? {} : stageNames(stage);
  const rng: Rng = seeded(hashString(`town:${stage}`));
  const [wx0, wz0, wx1, wz1] = WORLD_BOUNDS;

  // ---------------- 바닥 ----------------
  b.ground(0x3f7a36, wx1 - wx0 + 30, wz1 - wz0 + 30, true);
  b.tile(0x5d636e, 0, 5.5, 26, 33, "paving"); // 광장 포장
  b.tile(0x7a4a44, 34.5, -16, 43, 22, "brick", 0.012); // 상점가 보도
  b.tile(0x4b4560, 40, 17, 16, 12, "paving", 0.013); // 도서관 바닥
  b.tile(0x474a52, 0, -20, 44, 14, "paving", 0.012); // 학교 앞마당
  for (const x of [-12.4, 12.4]) for (let z = -9; z <= 20; z += 4.5) bollard(b, x, z);
  path(b, 0, -11, 0, -24, 4);
  path(b, -13, 2, -30, 2);
  path(b, -30, 2, -36, -3);
  path(b, 13, -4, 50, -4);
  path(b, 8, 18, 30, 20);
  path(b, -8, 18, -34, 30);

  // ---------------- 북쪽 큰길과 건물 (배경) ----------------
  for (let x = -64; x <= 64; x += 8) b.prop("city", "road_straight", x, -52, { rot: 90, scale: CITY, solid: false });
  b.prop("city", "car_sedan", -20, -50.5, { rot: 90, scale: CITY, solid: false });
  b.prop("city", "car_taxi", 26, -53.5, { rot: -90, scale: CITY, solid: false });
  b.prop("city", "car_police", 46, -50.5, { rot: 90, scale: CITY, solid: false });
  const back = ["building_B", "building_D", "building_F", "building_H", "building_E"];
  for (let i = 0; i < 10; i++) {
    const x = -54 + i * 12;
    if (Math.abs(x) < 10) continue;
    b.prop("city", back[i % back.length], x, -60, { scale: CITY });
  }

  // ---------------- 학교 앞 (북쪽 가운데) ----------------
  if (uni) {
    const name = (c.university ?? "대학교").split("] ").pop()!;
    b.prop("city", "building_G", 0, -38, { scale: CITY * 1.5 });
    b.sign(name, [0, 8.0, -33.8], 8);
    b.prop("city", "watertower", -18, -40, { scale: CITY * 1.4 });
    b.prop("furniture", "table_medium", 0, -19, { scale: 1.0 });
    b.prop("furniture", "chair_A", 0, -17.4, { rot: 180 });
    b.cube(0x28282e, [0, 1.55, -19.4], [1.3, 0.85, 0.08]);
    b.cube(0x5aaaff, [0, 1.57, -19.35], [1.15, 0.7, 0.02], false, { emissive: 0x5aaaff });
    b.sign("성적 관리", [0, 2.6, -19.5], 2.2, 0.6);
    b.station("grades", "컴퓨터 (성적 관리)", ICON.grades, 0, -16.4, 2.6, 3.2);
  } else {
    b.prop("city", "building_C", 0, -38, { scale: CITY * 1.4 });
    b.prop("furniture", "table_medium", 0, -19, { scale: 1.0 });
    b.prop("furniture", "chair_A", 0, -17.3, { rot: 180 });
    b.prop("furniture", "book_set", 0, -19, { y: 1.0, solid: false });
    b.station("intel", n.intel, ICON.intel, 0, -17.4, 2.6);
  }
  for (const gx of [-4.4, 4.4]) b.cube(0x785a46, [gx, 1.8, -25], [0.4, 3.6, 0.4], true);
  b.sign(PLACES[stage], [0, 3.7, -25], 8.4, 1.1);
  fence(b, -22, -25, -5.2);
  fence(b, 5.2, -25, 22);
  for (const x of [-16, 16]) b.tree(x, -30, 1.1);
  lampPost(b, -6, -12);
  lampPost(b, 6, -12);

  // ---------------- 중앙 광장: 분수 · 게시판 · 단계 친구 ----------------
  b.shape(new THREE.CylinderGeometry(3.4, 3.6, 0.7, 32), 0x6b7280, [0, 0.35, 4], true);
  const water = b.shape(new THREE.CylinderGeometry(3.0, 3.0, 0.1, 32), 0x5fc3ff, [0, 0.68, 4], false, { emissive: 0x2a8fe0, rough: 0.2 });
  water.material = new THREE.MeshStandardMaterial({ color: 0x1f5eff, emissive: 0x2f7bff, emissiveIntensity: 1.1, roughness: 0.1, transparent: true, opacity: 0.9 });
  b.shape(new THREE.CylinderGeometry(0.5, 0.7, 1.8, 16), 0x8a909c, [0, 1.2, 4]);
  b.shape(new THREE.SphereGeometry(0.7, 16, 10), 0x8fb4ff, [0, 2.4, 4], false, { emissive: 0x3d7bff, emissiveIntensity: 2.5 });
  b.cube(0x8b5e3c, [-7, 1.2, -6], [0.25, 2.4, 0.25], true);
  b.cube(0x8b5e3c, [-4.4, 1.2, -6], [0.25, 2.4, 0.25], true);
  b.cube(0xa47148, [-5.7, 1.8, -6], [3.2, 1.6, 0.2]);
  b.cube(0xfff3c4, [-6.3, 1.85, -5.88], [0.9, 1.1, 0.04]);
  b.cube(0xc5f6fa, [-5.1, 1.75, -5.88], [0.9, 0.9, 0.04]);
  b.station("board", "퀘스트 게시판", ICON.board, -5.7, -4.6, 2.2, 3.2);
  for (const [x, z] of [[-9, 10], [9, 10]] as const) b.prop("city", "bench", x, z, { scale: CITY });
  b.flowers(-8, -2, 3, 1.4, rng);
  b.flowers(8, -2, 3, 1.4, rng);
  b.flowers(-6, 16, 3, 1.4, rng);
  b.flowers(6, 16, 3, 1.4, rng);
  lampPost(b, -11, 4);
  lampPost(b, 11, 4, false);
  const f = FRIENDS[stage];
  const friend = npc(b, f.look, stage, 7.6, 10.4, -0.5);
  b.station("friend", f.name, ICON.social, 7.6, 10.4, 2.6, friend.height + 0.9, { npc: "stage" });

  // ---------------- 햇살 공원 (서쪽): 길거리 농구 코트 ----------------
  b.cube(0x24459a, [-36, 0.03, -8], [15, 0.04, 10.5]);
  for (const sx of [-1, 1]) b.cube(0xe8662a, [-36 + sx * 5.2, 0.045, -8], [3.4, 0.02, 3.6]);
  for (const [x, z, w, d] of [[-36, -13.1, 15, 0.12], [-36, -2.9, 15, 0.12], [-43.4, -8, 0.12, 10.3], [-28.6, -8, 0.12, 10.3], [-36, -8, 0.12, 10.3]] as const) b.cube(0xf1efe8, [x, 0.06, z], [w, 0.02, d]);
  const ring = b.shape(new THREE.TorusGeometry(1.6, 0.06, 6, 40), 0xf1efe8, [-36, 0.06, -8]);
  ring.rotation.x = Math.PI / 2;
  for (const sx of [-1, 1]) {
    const hx = -36 + sx * 7.1;
    b.shape(new THREE.CylinderGeometry(0.12, 0.14, 3.2, 10), 0x2a2f37, [hx + sx * 0.5, 1.6, -8], true);
    b.cube(0xf1efe8, [hx, 3.1, -8], [0.1, 1.1, 1.8]);
    b.cube(0xe8662a, [hx - sx * 0.02, 3.0, -8], [0.12, 0.5, 0.7]);
    const rim = b.shape(new THREE.TorusGeometry(0.28, 0.04, 6, 20), 0xff6b1a, [hx - sx * 0.35, 2.75, -8], false, { emissive: 0xff5a10, emissiveIntensity: 0.8 });
    rim.rotation.x = Math.PI / 2;
  }
  // 철망 펜스 기둥
  for (const z of [-13.8, -2.2]) for (let x = -43.5; x <= -28.5; x += 3) b.cube(0x2a2f37, [x, 1.2, z], [0.12, 2.4, 0.12]);
  for (const z of [-13.8]) {
    const net = b.cube(0x8a93a0, [-36, 1.2, z], [15, 2.3, 0.03]);
    (net.material as THREE.MeshStandardMaterial).transparent = true;
    (net.material as THREE.MeshStandardMaterial).opacity = 0.35;
  }
  b.shape(new THREE.SphereGeometry(0.32, 16, 12), 0xe8662a, [-37.5, 0.32, -7]);
  if (!uni) b.station("strength", n.strength, ICON.strength, -36, -8, 5);
  // 놀이터: 미끄럼틀 · 그네
  b.cube(0xff6b6b, [-24, 1.0, -22], [1.6, 2.0, 1.6], true);
  const slide = b.cube(0xffd43b, [-24, 0.95, -19.6], [1.2, 0.12, 3.4]);
  slide.rotation.x = -0.55;
  for (const x of [-30, -27]) b.cube(0x4dabf7, [x, 1.4, -22], [0.15, 2.8, 0.15], true);
  b.cube(0x4dabf7, [-28.5, 2.8, -22], [3.4, 0.15, 0.15]);
  b.cube(0x8b5e3c, [-28.5, 0.7, -22], [0.9, 0.08, 0.5]);
  // 연못
  const pond = b.shape(new THREE.CylinderGeometry(5, 5, 0.06, 40), 0x5fc3ff, [-44, 0.04, 14]);
  pond.material = new THREE.MeshStandardMaterial({ color: 0x4fb3f0, roughness: 0.1, emissive: 0x1d6fb8, emissiveIntensity: 0.2 });
  pond.scale.set(1.4, 1, 1);
  b.box(-44, 14, 13, 9);
  for (let i = 0; i < 3; i++) b.shape(new THREE.CylinderGeometry(0.5, 0.5, 0.05, 12), 0x69db7c, [-46 + i * 2.5, 0.09, 12 + (i % 2)]);
  b.prop("city", "bench", -31, 12.5, { scale: CITY });
  for (const [x, z, s] of [[-50, -26, 1.2], [-20, -28, 1.0], [-52, 0, 1.1], [-22, 8, 0.9], [-50, 26, 1], [-16, -10, 0.8], [-48, -14, 1.0]] as const) b.tree(x, z, s);
  lampPost(b, -24, -2);

  // ---------------- 상점가 (동쪽) ----------------
  b.prop("city", "building_B", 30, -27, { scale: CITY });
  b.sign("김 사장님 빵집", [30, 3.4, -22.6], 4.6, 0.9);
  b.prop("city", "building_H", 45, -27, { scale: CITY });
  b.sign("미나 카페", [45, 3.4, -22.6], 4.0, 0.9);
  b.prop("city", "building_D", 54, -27, { scale: CITY });
  kiosk(b, 19, -17, uni ? "학생 매점" : "햇님 매점");
  b.station("shop", uni ? "학생 매점" : "햇님 매점", ICON.shop, 19, -14.4, 2.4, 3.9);
  // 카페 테라스 (알바)
  for (const [x, z] of [[41, -16], [49, -16]] as const) {
    b.prop("furniture", "table_small", x, z, { scale: 1.0 });
    b.shape(new THREE.ConeGeometry(1.5, 0.8, 8), [0x2fc79a, 0xff6b9a][x > 45 ? 1 : 0], [x, 2.6, z]);
    b.shape(new THREE.CylinderGeometry(0.05, 0.05, 2.4, 6), 0xffffff, [x, 1.2, z]);
  }
  b.cube(0x8b5e3c, [45, 0.55, -20.8], [5, 1.1, 1.0], true); // 카운터
  b.shape(new THREE.CylinderGeometry(0.16, 0.12, 0.3, 12), 0xffffff, [44, 1.25, -20.8]);
  if (canWork(c)) b.station("job", "카페 알바", ICON.job, 45, -18.6, 2.4, 3.0);
  b.prop("city", "trash_A", 25, -20, { scale: CITY });
  b.prop("city", "firehydrant", 36, -20, { scale: CITY });
  b.prop("city", "trafficlight_A", 14, -8, { scale: CITY * 0.9 });
  lampPost(b, 38, -8);
  lampPost(b, 24, -8, false);
  for (const [x, z] of [[52, 4], [22, 6], [36, 6]] as const) b.tree(x, z, 1);

  // ---------------- 문화 거리 (남동쪽): 예술 코너 · 열린 도서관 ----------------
  if (!uni) {
    b.prop("furniture", "table_small", 22, 16, { scale: 1.2 });
    b.prop("furniture", "pictureframe_standing_A", 20.4, 15.2, { scale: 2.4, rot: 180 });
    b.prop("furniture", "pictureframe_standing_B", 23.6, 15.2, { scale: 2.4, rot: 180 });
    b.cube(0x28242c, [22, 0.7, 18.6], [2.6, 1.0, 1.0], true);
    for (let i = 0; i < 10; i++) b.cube(0xffffff, [20.95 + i * 0.235, 1.21, 18.95], [0.2, 0.04, 0.3]);
    b.station("sense", n.sense, ICON.sense, 22, 17, 3.2);
  }
  // 도서관: 기둥과 지붕만 있는 정자라 카메라를 가리지 않는다
  for (const [x, z] of [[34, 13], [46, 13], [34, 21], [46, 21]] as const) b.shape(new THREE.CylinderGeometry(0.3, 0.3, 3.6, 12), 0xf8f0e3, [x, 1.8, z], true);
  b.cube(0x8f5aa8, [40, 3.75, 17], [13.4, 0.4, 9.4]);
  const roof = b.shape(new THREE.ConeGeometry(9.2, 3.2, 4), 0xb197fc, [40, 5.5, 17]);
  roof.rotation.y = Math.PI / 4;
  roof.scale.set(1.05, 1, 0.75);
  b.prop("furniture", "shelf_A_big", 37, 13.4, { scale: 1.3 });
  b.prop("furniture", "shelf_A_big", 43, 13.4, { scale: 1.3 });
  b.prop("furniture", "table_medium_long", 40, 17.5, { scale: 0.9 });
  b.prop("furniture", "book_set", 40, 17.5, { y: 0.9, solid: false });
  b.sign("동네 도서관", [40, 4.9, 12.2], 4.6, 0.8);
  if (!uni) b.station("intel", "도서관 공부", ICON.library, 40, 20.6, 2.6, 3.2, { game: "memory" });
  b.lamp(40, 3, 17, 0xfff0c0, 10);
  b.flowers(28, 30, 4, 1.6, rng);
  b.flowers(48, 30, 4, 1.6, rng);
  for (const [x, z] of [[24, 40], [52, 40], [36, 42]] as const) b.tree(x, z, 0.9);
  b.prop("city", "bench", 34, 34, { scale: CITY });

  // ---------------- 우리 동네 (남서쪽): 집(기숙사) ----------------
  b.prop("city", "building_A", -34, 24, { scale: CITY * 0.9 });
  b.cube(0xb47850, [-34, 0.03, 28.2], [2.4, 0.04, 1.2]);
  b.sign(uni ? "기숙사" : "우리 집", [-34, 3.9, 27.75], 3.2, 0.9);
  b.station("rest", uni ? "기숙사" : n.rest, ICON.rest, -34, 29.8, 2.6);
  fence(b, -46, 34, -24);
  b.flowers(-40, 31, 3, 1.2, rng);
  b.flowers(-28, 31, 3, 1.2, rng);
  b.prop("city", "building_F", -48, 24, { scale: CITY * 0.8 });
  b.prop("city", "building_D", -20, 24, { scale: CITY * 0.8 });
  b.prop("city", "box_A", -26, 29, { scale: CITY });
  for (const [x, z] of [[-52, 40], [-18, 40], [-36, 42]] as const) b.tree(x, z, 1);
  lampPost(b, -26, 30.5);

  // ---------------- 가장자리 ----------------
  for (let x = wx0 + 2; x <= wx1 - 2; x += 5) b.prop("city", "bush", x + (rng() - 0.5), wz1 + 0.5, { scale: CITY * 2.2, solid: false });
  for (let z = wz0 + 8; z <= wz1; z += 5) for (const x of [wx0 - 0.5, wx1 + 0.5]) b.prop("city", "bush", x, z + (rng() - 0.5), { scale: CITY * 2.2, solid: false });

  // ---------------- 풀·꽃·돌 흩뿌리기 (포장된 곳과 길은 빼고) ----------------
  const paved: [number, number, number, number][] = [[-13, -11, 13, 22], [13, -27, 56, -5], [32, 11, 48, 23], [-22, -27, 22, -13], [-43, -13, -29, -3]];
  b.scatter([wx0, -30, wx1, wz1], 2600, rng, (x, z) => paved.some(([a, c, d, e]) => x > a && x < d && z > c && z < e) || onPath(x, z) || Math.hypot(x + 44, (z - 14) * 1.4) < 7.5);

  // ---------------- 동네 사람들 ----------------
  const npcs: Record<string, Person> = { stage: friend };
  for (const r of RESIDENTS) {
    const [x, z] = r.id === "cafe" ? [48.5, -19] : r.id === "baker" ? [30, -20.5] : r.pos;
    const p = npc(b, r.look, "university", x, z, r.id === "grandma" ? 0.6 : 0.2, r.id);
    npcs[r.id] = p;
    b.station("friend", r.name, r.face, x, z, 2.4, p.height + 0.9, { npc: r.id });
  }

  await b.done();
  const world = finish(b, {
    stage,
    place: PLACES[stage],
    bounds: [wx0, wz0, wx1, wz1],
    spawn: new THREE.Vector3(0, 0, 10),
    camOffset: new THREE.Vector3(0, 10, 11.5),
    friend,
    friendPos: friend.root.position.clone(),
    npcs,
    pickupCount: 14,
    wanderers: [],
    cats: [],
    pickupArea: [wx0 + 4, wz0 + 18, wx1 - 4, wz1 - 4],
    outdoor: true,
  });
  addWanderers(world, b, stage, rng, 9, [wx0 + 6, -10, wx1 - 6, 40], [playerLook, ...RESIDENTS.map((r) => r.look)]);
  for (const [x, z, area, fur] of [
    [-26, 4, [-50, -20, -16, 18], 0xf2a65a],
    [-30, 38, [-52, 32, -16, 44], 0x333333],
    [26, 26, [18, 22, 54, 44], 0xffffff],
  ] as const) {
    const cat = new Cat(x, z, [...area], rng, fur);
    b.root.add(cat.root);
    world.cats.push(cat);
  }
  return world;
}
