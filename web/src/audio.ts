// 배경음악·효과음 (Web Audio). 브라우저는 첫 클릭/키 입력 전에는 소리를 낼 수 없어서 그때 시작한다.
const BASE = import.meta.env.BASE_URL + "assets/audio/";
export const SFX = [
  "card", "choose", "computer", "exhausted", "hit", "jingle_achievement", "jingle_ending", "jingle_levelup", "jingle_night", "jingle_stage",
  "miss", "note", "result_bad", "result_good", "result_great", "result_perfect", "sleep", "step", "tap", "ui_back", "ui_move", "ui_ok", "xp",
] as const;
export type Sfx = (typeof SFX)[number];
export type Bgm = "bgm_lullaby" | "bgm_day" | "bgm_campus" | "bgm_minigame";

export class Audio {
  private ctx: AudioContext | null = null;
  private master!: GainNode;
  private musicGain!: GainNode;
  private buffers = new Map<string, Promise<AudioBuffer | null>>();
  private music: { name: Bgm; src: AudioBufferSourceNode; gain: GainNode } | null = null;
  private wanted: Bgm | null = null;
  volume = 0.7;
  muted = false;

  /** 사용자 입력 안에서 불러야 한다 */
  unlock(): void {
    if (this.ctx) {
      if (this.ctx.state === "suspended") void this.ctx.resume();
      return;
    }
    this.ctx = new AudioContext();
    this.master = this.ctx.createGain();
    this.master.connect(this.ctx.destination);
    this.musicGain = this.ctx.createGain();
    this.musicGain.gain.value = 0.45;
    this.musicGain.connect(this.master);
    this.applyVolume();
    if (this.wanted) this.playMusic(this.wanted);
  }

  private load(name: string): Promise<AudioBuffer | null> {
    let p = this.buffers.get(name);
    if (!p && this.ctx) {
      const ctx = this.ctx;
      p = fetch(BASE + name + ".mp3")
        .then((r) => r.arrayBuffer())
        .then((b) => ctx.decodeAudioData(b))
        .catch(() => null);
      this.buffers.set(name, p);
    }
    return p ?? Promise.resolve(null);
  }

  preload(): void {
    if (!this.ctx) return;
    for (const s of SFX) void this.load(s);
  }

  setVolume(v: number, muted: boolean): void {
    this.volume = v;
    this.muted = muted;
    this.applyVolume();
  }
  private applyVolume(): void {
    if (this.ctx) this.master.gain.setTargetAtTime(this.muted ? 0 : this.volume, this.ctx.currentTime, 0.05);
  }

  play(name: Sfx, volume = 1, rate = 1): void {
    if (!this.ctx || this.muted) return;
    const ctx = this.ctx;
    void this.load(name).then((buf) => {
      if (!buf) return;
      const src = ctx.createBufferSource();
      src.buffer = buf;
      src.playbackRate.value = rate;
      const g = ctx.createGain();
      g.gain.value = volume;
      src.connect(g).connect(this.master);
      src.start();
    });
  }

  playMusic(name: Bgm): void {
    this.wanted = name;
    if (!this.ctx || this.music?.name === name) return;
    const ctx = this.ctx;
    const old = this.music;
    if (old) {
      old.gain.gain.setTargetAtTime(0, ctx.currentTime, 0.4);
      old.src.stop(ctx.currentTime + 2);
    }
    this.music = null;
    void this.load(name).then((buf) => {
      if (!buf || this.wanted !== name || this.music) return;
      const src = ctx.createBufferSource();
      src.buffer = buf;
      src.loop = true;
      const g = ctx.createGain();
      g.gain.value = 0;
      g.gain.setTargetAtTime(1, ctx.currentTime, 0.6);
      src.connect(g).connect(this.musicGain);
      src.start();
      this.music = { name, src, gain: g };
    });
  }
}

export const audio = new Audio();
