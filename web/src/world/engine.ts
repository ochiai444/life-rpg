// 렌더러·하늘·조명·카메라·날씨·이펙트
import * as THREE from "three";
import { UnrealBloomPass } from "three/examples/jsm/postprocessing/UnrealBloomPass.js";
import type { Slot } from "../core/rules";
import type { Weather } from "../core/extras";

interface Look {
  top: number;
  bottom: number;
  sun: number;
  sunI: number;
  hemiI: number;
  ground: number;
  lamps: number;
  dir: [number, number, number];
  fog: number;
}
const SLOT_LOOK: Record<Slot, Look> = {
  // 낮은 환하게 (맑은 파란 하늘, 강한 햇빛, 가로등 꺼짐), 밤은 나이트 리그 분위기 그대로 (보랏빛 하늘 + 나트륨 가로등)
  아침: { top: 0x4f9ff5, bottom: 0xcfe6ff, sun: 0xfff3e0, sunI: 2.9, hemiI: 1.25, ground: 0x7a8a62, lamps: 0, dir: [-12, 14, 10], fog: 0xc6dcf2 },
  오후: { top: 0x3f8ae8, bottom: 0xffe6c2, sun: 0xffe7c4, sunI: 2.8, hemiI: 1.15, ground: 0x7a7458, lamps: 0.1, dir: [14, 11, 6], fog: 0xe6dcc8 },
  저녁: { top: 0x1c1640, bottom: 0xff6f3c, sun: 0xff8a50, sunI: 1.1, hemiI: 0.55, ground: 0x3d3050, lamps: 2.8, dir: [16, 6, 6], fog: 0x5a3e66 },
};

/** 밤에만 밝게 빛나는 재질 (창문·네온 띠). 낮 세기 → 밤 세기 */
export const NIGHT_GLOW: { mat: THREE.MeshStandardMaterial; day: number; night: number }[] = [];

export class Engine {
  /** 0 = 한낮, 1 = 밤 */
  nightness = 0;
  /** 미니게임 무대 카메라 (null이면 보통 따라가기 카메라) */
  cine: { pos: THREE.Vector3; look: THREE.Vector3 } | null = null;
  private cinePos = new THREE.Vector3();
  private cineLook = new THREE.Vector3();
  private cineOn = false;
  renderer: THREE.WebGLRenderer;
  scene = new THREE.Scene();
  camera = new THREE.PerspectiveCamera(42, 1, 0.1, 400);
  sun = new THREE.DirectionalLight(0xffffff, 2.5);
  hemi = new THREE.HemisphereLight(0xffffff, 0x888866, 1.2);
  private skyMat: THREE.ShaderMaterial;
  private sky!: THREE.Mesh;
  private bloom: UnrealBloomPass;
  private look: Look = SLOT_LOOK["아침"];
  private target: Look = SLOT_LOOK["아침"];
  private blend = 1;
  lamps: THREE.PointLight[] = [];
  clouds = new THREE.Group();
  fx: Effects;
  weather: WeatherFx;
  // 카메라 궤도
  yaw = 0;
  pitch = 0.78;
  distance = 15;
  focus = new THREE.Vector3();
  private shake = 0;

  constructor(canvas: HTMLCanvasElement) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: "high-performance", preserveDrawingBuffer: true, outputBufferType: THREE.HalfFloatType });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.05;
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;

    this.skyMat = new THREE.ShaderMaterial({
      side: THREE.BackSide,
      depthWrite: false,
      uniforms: { top: { value: new THREE.Color() }, bottom: { value: new THREE.Color() } },
      vertexShader: "varying vec3 vPos; void main(){ vPos = normalize(position); gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }",
      fragmentShader:
        "uniform vec3 top; uniform vec3 bottom; varying vec3 vPos; void main(){ float h = clamp(vPos.y * 1.6 + 0.25, 0.0, 1.0); gl_FragColor = vec4(mix(bottom, top, pow(h, 0.8)), 1.0); }",
    });
    const sky = new THREE.Mesh(new THREE.SphereGeometry(300, 24, 16), this.skyMat);
    sky.renderOrder = -1;
    this.scene.add(sky);
    this.sky = sky;
    this.scene.fog = new THREE.Fog(0xdfeaf2, 45, 120);

    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(2048, 2048);
    const sc = this.sun.shadow.camera;
    sc.left = -34;
    sc.right = 34;
    sc.top = 30;
    sc.bottom = -30;
    sc.near = 1;
    sc.far = 90;
    this.sun.shadow.bias = -0.0006;
    this.sun.shadow.normalBias = 0.03;
    this.scene.add(this.sun, this.sun.target, this.hemi);
    this.makeClouds();
    this.scene.add(this.clouds);
    this.fx = new Effects(this.scene);
    this.weather = new WeatherFx(this.scene);
    // 가로등·네온만 은은하게 번지게 (밝은 곳만)
    this.bloom = new UnrealBloomPass(new THREE.Vector2(window.innerWidth, window.innerHeight), 0.55, 0.45, 0.92);
    this.renderer.setEffects([this.bloom]);
    this.applyLook(this.look);
    this.resize();
    window.addEventListener("resize", () => this.resize());
  }

  resize(): void {
    const w = window.innerWidth;
    const h = window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    // 세로로 긴 화면에서는 더 멀리서 본다
    this.camera.fov = w / h < 1 ? 58 : 42;
    this.camera.updateProjectionMatrix();
  }

  private makeClouds(): void {
    const mat = this.cloudMat;
    for (let i = 0; i < 9; i++) {
      const c = new THREE.Group();
      for (let j = 0; j < 4; j++) {
        const s = new THREE.Mesh(new THREE.IcosahedronGeometry(2 + Math.random() * 1.6, 1), mat);
        s.position.set(j * 2.4 - 3.6, Math.random() * 1.2, Math.random() * 1.5);
        c.add(s);
      }
      c.position.set(-80 + i * 20 + Math.random() * 8, 26 + Math.random() * 10, -50 - Math.random() * 30);
      this.clouds.add(c);
    }
  }

  setSlot(slot: Slot, instant = false): void {
    this.target = SLOT_LOOK[slot];
    this.blend = instant ? 1 : 0;
    if (instant) this.applyLook(this.target);
  }

  private applyLook(l: Look): void {
    // 밤 정도 (가로등 밝기로 판단: 낮 0 → 밤 1)
    const night = Math.min(1, l.lamps / 2.8);
    this.nightness = night;
    const dark = (day: number, nightHex: number) => new THREE.Color(day).lerp(new THREE.Color(nightHex), night).getHex();
    // 실내: 낮에는 밝은 벽 톤, 밤에는 어두운 아스팔트 톤
    (this.skyMat.uniforms.top.value as THREE.Color).setHex(this.indoor ? dark(0xdfe6ee, 0x14171d) : l.top);
    (this.skyMat.uniforms.bottom.value as THREE.Color).setHex(this.indoor ? dark(0xf3ead8, 0x262c36) : l.bottom);
    this.cloudMat.color.setHex(dark(0xffffff, 0xb8a8c8));
    this.cloudMat.emissiveIntensity = 0.05 + night * 0.25;
    for (const m of NIGHT_GLOW) m.mat.emissiveIntensity = m.day + (m.night - m.day) * night;
    this.sun.color.setHex(l.sun);
    this.sun.intensity = l.sunI;
    this.hemi.intensity = l.hemiI;
    this.hemi.color.setHex(l.top).lerp(new THREE.Color(0xffffff), 0.6);
    this.hemi.groundColor.setHex(l.ground);
    (this.scene.fog as THREE.Fog).color.setHex(this.indoor ? dark(0xe8e2d6, 0x1e232b) : l.fog);
    this.renderer.toneMappingExposure = 1.0 + (1 - night) * 0.12;
    for (const lamp of this.lamps) lamp.intensity = l.lamps * 12;
    this.look = l;
    this.dir.set(...l.dir).normalize();
  }
  private dir = new THREE.Vector3(1, 2, 1).normalize();
  /** 구름: 낮에는 흰 구름, 밤에는 보랏빛 */
  private cloudMat = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 1, emissive: 0x6a4a70, emissiveIntensity: 0.3, flatShading: true });

  private lerpLook(a: Look, b: Look, t: number): Look {
    const c = (x: number, y: number) => new THREE.Color(x).lerp(new THREE.Color(y), t).getHex();
    const n = (x: number, y: number) => x + (y - x) * t;
    return {
      top: c(a.top, b.top), bottom: c(a.bottom, b.bottom), sun: c(a.sun, b.sun), sunI: n(a.sunI, b.sunI), hemiI: n(a.hemiI, b.hemiI),
      ground: c(a.ground, b.ground), lamps: n(a.lamps, b.lamps), fog: c(a.fog, b.fog),
      dir: [n(a.dir[0], b.dir[0]), n(a.dir[1], b.dir[1]), n(a.dir[2], b.dir[2])],
    };
  }

  private indoor = false;
  setIndoor(indoor: boolean): void {
    this.indoor = indoor;
    this.applyLook(this.look);
    this.clouds.visible = !indoor;
    (this.scene.fog as THREE.Fog).near = indoor ? 60 : 45;
  }

  /** 카메라 흔들기 */
  kick(amount = 0.3): void {
    this.shake = Math.max(this.shake, amount);
  }

  update(dt: number, follow: THREE.Vector3): void {
    if (this.blend < 1) {
      const from = this.look;
      this.blend = Math.min(1, this.blend + dt * 0.8);
      this.applyLook(this.lerpLook(from, this.target, this.blend < 1 ? dt * 2.5 : 1));
    }
    if (this.cine) {
      // 미니게임 무대: 정해 둔 자리에서 행동을 가까이 보여 준다
      if (!this.cineOn) {
        this.cinePos.copy(this.cine.pos);
        this.cineLook.copy(this.cine.look);
        this.cineOn = true;
      }
      const k = Math.min(1, dt * 4);
      this.cinePos.lerp(this.cine.pos, k);
      this.cineLook.lerp(this.cine.look, k);
      this.focus.copy(this.cineLook);
      this.camera.position.copy(this.cinePos);
    } else {
      if (this.cineOn) {
        this.cineOn = false;
        this.focus.copy(follow);
      }
      this.focus.lerp(follow, Math.min(1, dt * 6));
      const off = new THREE.Vector3(Math.sin(this.yaw) * Math.cos(this.pitch), Math.sin(this.pitch), Math.cos(this.yaw) * Math.cos(this.pitch)).multiplyScalar(this.distance);
      this.camera.position.copy(this.focus).add(off);
    }
    if (this.shake > 0) {
      this.shake = Math.max(0, this.shake - dt * 1.5);
      this.camera.position.x += (Math.random() - 0.5) * this.shake;
      this.camera.position.y += (Math.random() - 0.5) * this.shake;
    }
    if (this.cine) this.camera.lookAt(this.cineLook);
    else this.camera.lookAt(this.focus.x, this.focus.y + 1, this.focus.z);
    this.sun.position.copy(this.focus).addScaledVector(this.dir, 40);
    this.sun.target.position.copy(this.focus);
    this.sky.position.copy(this.camera.position); // 하늘은 카메라를 따라온다 (멀리 있는 미니게임 무대에서도)
    for (const c of this.clouds.children) {
      c.position.x += dt * 0.8;
      if (c.position.x > 100) c.position.x = -100;
    }
    this.fx.update(dt);
    this.weather.update(dt, this.focus);
    this.renderer.render(this.scene, this.camera);
  }

  /** 3D 위치 → 화면 좌표 (px). 화면 뒤쪽이면 null */
  toScreen(p: THREE.Vector3): { x: number; y: number } | null {
    const v = p.clone().project(this.camera);
    if (v.z > 1) return null;
    return { x: ((v.x + 1) / 2) * window.innerWidth, y: ((1 - v.y) / 2) * window.innerHeight };
  }
}

// ---------------- 파티클 이펙트 ----------------
interface Particle {
  mesh: THREE.Object3D;
  vel: THREE.Vector3;
  life: number;
  max: number;
  spin: number;
  gravity: number;
  grow: boolean;
}
function emojiTexture(emoji: string): THREE.Texture {
  const c = document.createElement("canvas");
  c.width = c.height = 64;
  const g = c.getContext("2d")!;
  g.font = "52px 'Segoe UI Emoji','Apple Color Emoji','Noto Color Emoji',sans-serif";
  g.textAlign = "center";
  g.textBaseline = "middle";
  g.fillText(emoji, 32, 36);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export class Effects {
  private parts: Particle[] = [];
  private textures = new Map<string, THREE.Texture>();
  constructor(private scene: THREE.Scene) {}

  private tex(emoji: string): THREE.Texture {
    let t = this.textures.get(emoji);
    if (!t) this.textures.set(emoji, (t = emojiTexture(emoji)));
    return t;
  }

  /** 이모지 스프라이트가 위로 둥실 (하트·음표·별) */
  emoji(emoji: string, at: THREE.Vector3, count = 5, spread = 0.6): void {
    for (let i = 0; i < count; i++) {
      const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.tex(emoji), transparent: true, depthWrite: false }));
      s.position.copy(at).add(new THREE.Vector3((Math.random() - 0.5) * spread, Math.random() * 0.3, (Math.random() - 0.5) * spread));
      s.scale.setScalar(0.5);
      this.scene.add(s);
      this.parts.push({ mesh: s, vel: new THREE.Vector3((Math.random() - 0.5) * 0.6, 1.4 + Math.random(), (Math.random() - 0.5) * 0.6), life: 0, max: 1.2 + Math.random() * 0.5, spin: 0, gravity: 0, grow: true });
    }
  }

  /** 색종이 폭죽 */
  confetti(at: THREE.Vector3, count = 60): void {
    const colors = [0xff5d8f, 0xffd43b, 0x4dabf7, 0x69db7c, 0xb197fc, 0xff922b];
    for (let i = 0; i < count; i++) {
      const m = new THREE.Mesh(new THREE.PlaneGeometry(0.16, 0.24), new THREE.MeshBasicMaterial({ color: colors[i % colors.length], side: THREE.DoubleSide, transparent: true }));
      m.position.copy(at);
      const a = Math.random() * Math.PI * 2;
      const sp = 2 + Math.random() * 4;
      this.scene.add(m);
      this.parts.push({ mesh: m, vel: new THREE.Vector3(Math.cos(a) * sp, 5 + Math.random() * 5, Math.sin(a) * sp), life: 0, max: 2.2, spin: 8, gravity: 9, grow: false });
    }
  }

  /** 반짝이 (작은 빛 알갱이) */
  sparkle(at: THREE.Vector3, color = 0xffe066, count = 16): void {
    for (let i = 0; i < count; i++) {
      const m = new THREE.Mesh(new THREE.OctahedronGeometry(0.07), new THREE.MeshBasicMaterial({ color, transparent: true }));
      m.position.copy(at);
      const a = Math.random() * Math.PI * 2;
      this.scene.add(m);
      this.parts.push({ mesh: m, vel: new THREE.Vector3(Math.cos(a) * 2, 1 + Math.random() * 3, Math.sin(a) * 2), life: 0, max: 0.8, spin: 6, gravity: 5, grow: false });
    }
  }

  /** 발밑 먼지 */
  dust(at: THREE.Vector3): void {
    const m = new THREE.Mesh(new THREE.SphereGeometry(0.12, 6, 4), new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.6 }));
    m.position.copy(at).add(new THREE.Vector3((Math.random() - 0.5) * 0.3, 0.1, (Math.random() - 0.5) * 0.3));
    this.scene.add(m);
    this.parts.push({ mesh: m, vel: new THREE.Vector3(0, 0.5, 0), life: 0, max: 0.5, spin: 0, gravity: 0, grow: true });
  }

  update(dt: number): void {
    this.parts = this.parts.filter((p) => {
      p.life += dt;
      if (p.life >= p.max) {
        p.mesh.removeFromParent();
        const m = p.mesh as THREE.Mesh;
        m.geometry?.dispose();
        (m.material as THREE.Material)?.dispose();
        return false;
      }
      p.vel.y -= p.gravity * dt;
      if (p.gravity) p.vel.multiplyScalar(1 - dt * 1.2);
      p.mesh.position.addScaledVector(p.vel, dt);
      p.mesh.rotation.x += p.spin * dt;
      p.mesh.rotation.z += p.spin * 0.7 * dt;
      const k = p.life / p.max;
      const mat = (p.mesh as THREE.Mesh).material as THREE.Material & { opacity: number };
      mat.opacity = k > 0.6 ? 1 - (k - 0.6) / 0.4 : 1;
      if (p.grow) p.mesh.scale.setScalar((p.mesh instanceof THREE.Sprite ? 0.5 : 1) * (1 + k * 0.8));
      return true;
    });
  }
}

// ---------------- 날씨 ----------------
const particleTextures: Record<string, THREE.Texture> = {};
/** 둥근 꽃잎·색종이, 또는 길쭉한 빗방울 */
function particleTexture(streak: boolean): THREE.Texture {
  const key = streak ? "rain" : "dot";
  if (particleTextures[key]) return particleTextures[key];
  const c = document.createElement("canvas");
  c.width = c.height = 32;
  const g = c.getContext("2d")!;
  g.fillStyle = "#fff";
  g.beginPath();
  if (streak) g.ellipse(16, 16, 2.2, 14, 0, 0, Math.PI * 2);
  else g.ellipse(16, 16, 13, 9, 0.6, 0, Math.PI * 2);
  g.fill();
  const t = new THREE.CanvasTexture(c);
  particleTextures[key] = t;
  return t;
}
export class WeatherFx {
  private points: THREE.Points | null = null;
  private kind: Weather = "sunny";
  private vel: Float32Array = new Float32Array();
  private bunting: THREE.Group | null = null;
  constructor(private scene: THREE.Scene) {}

  set(kind: Weather, outdoor: boolean, root: THREE.Object3D | null): void {
    this.kind = kind;
    this.points?.removeFromParent();
    this.points = null;
    this.bunting?.removeFromParent();
    this.bunting = null;
    if (!outdoor || kind === "sunny") return;
    const count = kind === "rain" ? 1400 : kind === "breeze" ? 260 : 220;
    const pos = new Float32Array(count * 3);
    this.vel = new Float32Array(count);
    for (let i = 0; i < count; i++) {
      pos[i * 3] = (Math.random() - 0.5) * 60;
      pos[i * 3 + 1] = Math.random() * 22;
      pos[i * 3 + 2] = (Math.random() - 0.5) * 50;
      this.vel[i] = 0.6 + Math.random() * 0.8;
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.BufferAttribute(pos, 3));
    const color = kind === "rain" ? 0xa8d8ff : kind === "breeze" ? 0xffb7d0 : 0xffffff;
    const size = kind === "rain" ? 0.09 : kind === "breeze" ? 0.28 : 0.22;
    const mat = new THREE.PointsMaterial({ color, size: size * 2.2, map: particleTexture(kind === "rain"), alphaTest: 0.05, transparent: true, opacity: kind === "rain" ? 0.75 : 0.95, depthWrite: false, vertexColors: kind === "festival" });
    if (kind === "festival") {
      const cols = new Float32Array(count * 3);
      const palette = [0xff5d8f, 0xffd43b, 0x4dabf7, 0x69db7c, 0xb197fc].map((c) => new THREE.Color(c));
      for (let i = 0; i < count; i++) palette[i % palette.length].toArray(cols, i * 3);
      geo.setAttribute("color", new THREE.BufferAttribute(cols, 3));
    }
    this.points = new THREE.Points(geo, mat);
    this.points.frustumCulled = false;
    this.scene.add(this.points);
    if (kind === "festival" && root) {
      // 축제 깃발 줄 (뒤쪽 길을 따라, 가로등 사이)
      this.bunting = new THREE.Group();
      const colors = [0xff5d5d, 0xffd43b, 0x4dabf7, 0x69db7c, 0xb197fc];
      const tri = new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(-0.28, 0, 0), new THREE.Vector3(0.28, 0, 0), new THREE.Vector3(0, -0.55, 0)]);
      tri.computeVertexNormals();
      for (let seg = 0; seg < 3; seg++) {
        const x0 = -18 + seg * 12;
        const sag = (t: number) => 4.6 - Math.sin(t * Math.PI) * 0.8;
        const pts = Array.from({ length: 13 }, (_, i) => new THREE.Vector3(x0 + i, sag(i / 12), -3.4));
        this.bunting.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts), new THREE.LineBasicMaterial({ color: 0x3b2618 })));
        for (let i = 1; i < 12; i++) {
          const flag = new THREE.Mesh(tri, new THREE.MeshStandardMaterial({ color: colors[(i + seg) % 5], side: THREE.DoubleSide }));
          flag.position.set(x0 + i, sag(i / 12), -3.4);
          this.bunting.add(flag);
        }
      }
      root.add(this.bunting);
    }
  }

  update(dt: number, focus: THREE.Vector3): void {
    if (!this.points) return;
    const pos = this.points.geometry.getAttribute("position") as THREE.BufferAttribute;
    const arr = pos.array as Float32Array;
    const t = performance.now() / 1000;
    for (let i = 0; i < this.vel.length; i++) {
      const v = this.vel[i];
      if (this.kind === "rain") arr[i * 3 + 1] -= 26 * v * dt;
      else if (this.kind === "breeze") {
        arr[i * 3 + 1] -= 1.2 * v * dt;
        arr[i * 3] += (1.5 + Math.sin(t + i) * 1.2) * dt;
      } else {
        arr[i * 3 + 1] -= 1.6 * v * dt;
        arr[i * 3] += Math.sin(t * 2 + i) * dt;
      }
      if (arr[i * 3 + 1] < 0) {
        arr[i * 3] = focus.x + (Math.random() - 0.5) * 60;
        arr[i * 3 + 1] = 20 + Math.random() * 4;
        arr[i * 3 + 2] = focus.z + (Math.random() - 0.5) * 50;
      }
    }
    pos.needsUpdate = true;
  }
}
