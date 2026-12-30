"""record.mjs로 찍은 프레임과 소리 기록을 합쳐 mp4를 만든다.

사용: uv run --with imageio-ffmpeg --with numpy python web/tools/mix_video.py <작업 폴더> web/public/assets/audio docs/life_rpg_web_demo.mp4
"""
import json
import subprocess
import sys
import wave
from pathlib import Path

import imageio_ffmpeg
import numpy as np

WORK, AUDIO, FINAL = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
FF = imageio_ffmpeg.get_ffmpeg_exe()
log = json.loads((WORK / "audio_log.json").read_text(encoding="utf-8"))
FPS, FRAMES = log["fps"], log["frames"]
SR = 44100
N = int(FRAMES / FPS * SR)
cache: dict[str, np.ndarray] = {}


def load(name: str) -> np.ndarray:
    if name not in cache:
        raw = subprocess.run([FF, "-v", "error", "-i", str(AUDIO / f"{name}.mp3"), "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
        cache[name] = np.frombuffer(raw, dtype=np.float32)
    return cache[name]


def add(mix: np.ndarray, data: np.ndarray, start: int, gain: float) -> None:
    if start >= len(mix):
        return
    end = min(len(mix), start + len(data))
    mix[start:end] += data[: end - start] * gain


mix = np.zeros(N, dtype=np.float32)
MASTER = 0.7

# 효과음 (게임과 같은 볼륨, 재생 속도는 단순 리샘플)
for ev in log["events"]:
    if ev[0] != "sfx":
        continue
    _, f, name, vol, rate = ev
    data = load(name)
    if rate != 1:
        idx = np.arange(0, len(data) - 1, rate)
        data = np.interp(idx, np.arange(len(data)), data).astype(np.float32)
    add(mix, data, int(f / FPS * SR), vol * MASTER)

# 배경음악: 이름이 바뀔 때만 바꾸고, 0.8초 동안 겹쳐서 넘긴다
changes = []
for ev in log["events"]:
    if ev[0] == "music" and (not changes or changes[-1][1] != ev[2]):
        changes.append((int(ev[1] / FPS * SR), ev[2]))
FADE = int(0.8 * SR)
for i, (start, name) in enumerate(changes):
    end = changes[i + 1][0] + FADE if i + 1 < len(changes) else N
    end = min(end, N)
    length = end - start
    if length <= 0:
        continue
    data = load(name)
    track = np.tile(data, length // len(data) + 1)[:length].copy()
    ramp = min(FADE, length)
    track[:ramp] *= np.linspace(0, 1, ramp, dtype=np.float32)
    if i + 1 < len(changes):
        track[-ramp:] *= np.linspace(1, 0, ramp, dtype=np.float32)
    add(mix, track, start, 0.45 * MASTER)

# 끝에서 1.5초 동안 소리 줄이기
tail = int(1.5 * SR)
mix[-tail:] *= np.linspace(1, 0, tail, dtype=np.float32)
peak = float(np.abs(mix).max()) or 1
if peak > 0.95:
    mix *= 0.95 / peak
pcm = (mix * 32767).astype("<i2")
wav = WORK / "audio.wav"
with wave.open(str(wav), "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(pcm.tobytes())

FINAL.parent.mkdir(parents=True, exist_ok=True)
subprocess.run(
    [FF, "-y", "-v", "error", "-framerate", str(FPS), "-i", str(WORK / "frames" / "%05d.jpg"), "-i", str(wav),
     "-c:v", "libx264", "-preset", "slow", "-crf", "24", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
     "-vf", "scale=in_range=full:out_range=tv,format=yuv420p,fade=t=in:st=0:d=0.6,fade=t=out:st=%.2f:d=1.2" % (FRAMES / FPS - 1.2),
     "-c:a", "aac", "-b:a", "128k", "-shortest", str(FINAL)],
    check=True,
)
print(f"{FINAL} {FINAL.stat().st_size / 1e6:.1f} MB, {FRAMES / FPS:.1f}s")
