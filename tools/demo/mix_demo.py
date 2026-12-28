"""녹화 중 기록한 소리 이벤트로 배경음악·효과음 트랙을 만들고 영상과 합친다.

사용: uv run --with imageio-ffmpeg --with numpy python tools/demo/mix_demo.py <작업 폴더> assets/audio docs/demo/life_rpg_demo.mp4
"""
import json
import subprocess
import sys
import wave
from pathlib import Path

import imageio_ffmpeg
import numpy as np

OUT, AUDIO, FINAL = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
log = json.loads((OUT / "audio_log.json").read_text())
FPS, FRAMES = log["fps"], log["frames"]
SR = 22050
N = int(FRAMES / FPS * SR) + SR
SPF = SR / FPS
cache = {}


def load(name):
    if name not in cache:
        with wave.open(str(AUDIO / f"{name}.wav")) as w:
            assert w.getframerate() == SR and w.getsampwidth() == 2
            data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768
            if w.getnchannels() == 2:
                data = data.reshape(-1, 2).mean(axis=1)
        cache[name] = data
    return cache[name]


mix = np.zeros(N, dtype=np.float32)

# ---- 효과음: 같은 소리를 다시 틀면 앞의 것은 끊긴다 (Panda3D AudioSound 동작과 같게)
sfx = [e for e in log["events"] if e[0] == "sfx"]
for i, (_, f, name, vol) in enumerate(sfx):
    start = int(f * SPF)
    data = load(name)
    nxt = next((e[1] for e in sfx[i + 1:] if e[2] == name), None)
    end = min(start + len(data), N, int(nxt * SPF) if nxt is not None else N)
    if end > start:
        seg = data[: end - start].copy()
        fade = min(200, len(seg))
        seg[-fade:] *= np.linspace(1, 0, fade)          # 끊길 때 딸깍 소리 방지
        mix[start:end] += seg * vol

# ---- 배경음악: 시작 프레임부터 반복 재생, 볼륨은 프레임별 기록을 따라 부드럽게
music_events = [e for e in log["events"] if e[0] == "music"]
frame_t = np.arange(FRAMES) * SPF
sample_t = np.arange(N)
for i, (_, f, name) in enumerate(music_events):
    start = int(f * SPF)
    nxt = next((e[1] for e in music_events[i + 1:] if e[2] == name), None)
    stop = int(nxt * SPF) if nxt is not None else N
    vols = np.array([fr.get(name, 0.0) if f <= k < (nxt if nxt is not None else FRAMES) else 0.0
                     for k, fr in enumerate(log["music"])], dtype=np.float32)
    env = np.interp(sample_t, frame_t, vols, right=0.0)
    data = load(name)
    length = stop - start
    if length <= 0:
        continue
    reps = int(np.ceil(length / len(data)))
    track = np.tile(data, reps)[:length]
    mix[start:stop] += track * env[start:stop]

peak = float(np.abs(mix).max())
print("peak", round(peak, 3))
# 겹친 징글 순간만 부드럽게 눌러 준다 (0.6 아래는 그대로)
over = np.abs(mix) > 0.6
mix[over] = np.sign(mix[over]) * (0.6 + 0.35 * np.tanh((np.abs(mix[over]) - 0.6) / 0.35))
pcm = (mix * 32767).astype(np.int16)
wav = OUT / "soundtrack.wav"
with wave.open(str(wav), "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(pcm.tobytes())

subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error", "-i", str(OUT / "video_only.mp4"),
                "-i", str(wav), "-c:v", "copy", "-c:a", "aac", "-b:a", "160k", "-ar", "44100", "-shortest",
                "-movflags", "+faststart", str(FINAL)], check=True)
print("wrote", FINAL)
