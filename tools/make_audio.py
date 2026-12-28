"""LIFE RPG 배경음악·효과음 생성기 (직접 작곡, 외부 음원 없음).

    uv run python tools/make_audio.py          # assets/audio/*.wav 생성

순수 파이썬 합성: 오르골·플럭·리드·베이스·전자피아노 음색 + 킥/스네어/하이햇 + 간단한 잔향.
배경음악은 끊김 없이 반복되도록 잔향 꼬리를 곡 앞부분에 겹쳐 넣는다.
"""

from __future__ import annotations

import math
import random
import struct
import sys
import wave
from pathlib import Path

SR = 22050
OUT = Path(__file__).resolve().parents[1] / "assets" / "audio"
TAU = 2 * math.pi
NOTE_INDEX = {"C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3, "E": 4, "F": 5, "F#": 6, "Gb": 6,
              "G": 7, "G#": 8, "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11}


def freq(note: str) -> float:
    name, octave = note[:-1], int(note[-1])
    midi = 12 * (octave + 1) + NOTE_INDEX[name]
    return 440.0 * 2 ** ((midi - 69) / 12)


def octave(note: str, o: int) -> str:
    return f"{note[:-1]}{o}"


class Track:
    def __init__(self, seconds: float) -> None:
        self.buf = [0.0] * int(seconds * SR)

    def add(self, start: float, samples: list[float], vol: float = 1.0) -> None:
        i0 = int(start * SR)
        buf = self.buf
        n = min(len(samples), len(buf) - i0)
        for i in range(max(0, n)):
            buf[i0 + i] += samples[i] * vol


# ---------------- 음색 ----------------

def tone(f: float, dur: float, kind: str = "box", vol: float = 1.0) -> list[float]:
    """한 음을 합성한다. dur는 건반을 누르고 있는 시간(초)."""
    if kind == "box":       # 오르골: 맑은 사인 + 배음, 길게 사라짐
        harmonics, decay, attack, release, tail = ((1, 1.0), (2, 0.35), (3, 0.12), (4.2, 0.06)), 2.2, 0.004, 0.0, 1.2
    elif kind == "pluck":
        harmonics, decay, attack, release, tail = ((1, 1.0), (2, 0.5), (3, 0.25), (4, 0.12)), 4.5, 0.003, 0.0, 0.5
    elif kind == "epiano":
        harmonics, decay, attack, release, tail = ((1, 1.0), (2, 0.25), (3, 0.06), (7, 0.05)), 1.6, 0.006, 0.0, 1.0
    elif kind == "lead":    # 부드러운 사각파
        harmonics, decay, attack, release, tail = ((1, 1.0), (3, 0.28), (5, 0.12), (7, 0.05)), 0.0, 0.015, 0.08, 0.1
    elif kind == "bass":    # 삼각파
        harmonics, decay, attack, release, tail = ((1, 1.0), (3, -0.11), (5, 0.04)), 0.0, 0.01, 0.06, 0.08
    elif kind == "pad":
        harmonics, decay, attack, release, tail = ((1, 1.0), (2, 0.4), (3, 0.15)), 0.0, 0.25, 0.4, 0.4
    elif kind == "square":
        harmonics, decay, attack, release, tail = ((1, 1.0), (3, 0.33), (5, 0.2), (7, 0.14), (9, 0.11)), 0.0, 0.005, 0.03, 0.03
    else:
        raise ValueError(kind)
    total = dur + tail
    n = int(total * SR)
    out = [0.0] * n
    vibrato = kind == "lead"
    for i in range(n):
        t = i / SR
        if decay:
            env = math.exp(-t * decay)
            if t > dur:
                env *= max(0.0, 1 - (t - dur) / tail)
        else:
            env = 1.0 if t < dur else max(0.0, 1 - (t - dur) / release)
        if t < attack:
            env *= t / attack
        if env <= 0:
            continue
        ph = TAU * f * t
        if vibrato and t > 0.15:
            ph += 0.25 * math.sin(TAU * 5.5 * t)
        s = 0.0
        for k, a in harmonics:
            s += a * math.sin(ph * k)
        out[i] = s * env * vol
    return out


def kick(vol: float = 1.0) -> list[float]:
    n = int(0.3 * SR)
    out, ph = [0.0] * n, 0.0
    for i in range(n):
        t = i / SR
        f = 45 + 95 * math.exp(-t * 30)
        ph += TAU * f / SR
        out[i] = math.sin(ph) * math.exp(-t * 11) * vol
    return out


def noise_hit(dur: float, decay: float, vol: float, high: bool, rng: random.Random, tone_hz: float = 0) -> list[float]:
    n = int(dur * SR)
    out, prev = [0.0] * n, 0.0
    for i in range(n):
        t = i / SR
        x = rng.uniform(-1, 1)
        s = (x - prev) if high else (x + prev) * 0.5     # 고역/저역 통과 근사
        prev = x
        if tone_hz:
            s = s * 0.6 + 0.5 * math.sin(TAU * tone_hz * t) * math.exp(-t * 25)
        out[i] = s * math.exp(-t * decay) * vol
    return out


def sweep(f0: float, f1: float, dur: float, vol: float = 1.0, shape: str = "sine") -> list[float]:
    n = int(dur * SR)
    out, ph = [0.0] * n, 0.0
    for i in range(n):
        t = i / SR
        f = f0 * (f1 / f0) ** (t / dur)
        ph += TAU * f / SR
        s = math.sin(ph)
        if shape == "square":
            s = s + math.sin(3 * ph) / 3 + math.sin(5 * ph) / 5
        env = min(1.0, t / 0.005) * (1 - t / dur) ** 1.5
        out[i] = s * env * vol
    return out


# ---------------- 후처리 ----------------

def reverb(buf: list[float], mix: float = 0.22, feedback: float = 0.55) -> list[float]:
    """콤 필터 3개로 만든 가벼운 잔향."""
    out = buf[:]
    for delay_s, fb in ((0.0297, feedback), (0.0371, feedback * 0.95), (0.0411, feedback * 0.9),
                        (0.0533, feedback * 0.85)):
        d = int(delay_s * SR)
        comb = [0.0] * len(buf)
        for i in range(len(buf)):
            comb[i] = buf[i] + (comb[i - d] * fb if i >= d else 0.0)
        for i in range(len(buf)):
            out[i] += comb[i] * mix / 4
    return out


def write_wav(name: str, buf: list[float], peak: float = 0.85) -> None:
    top = max(1e-9, max(abs(x) for x in buf))
    scale = peak / top * 32767
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-32767, min(32767, x * scale)))) for x in buf))
    print(f"  {name}.wav  {len(buf) / SR:5.1f}s")


def loop_track(name: str, render, loop_seconds: float, mix: float = 0.22, peak: float = 0.8) -> None:
    """곡을 loop_seconds 길이로 만들고, 넘치는 잔향 꼬리를 앞부분에 겹쳐 이음매 없이 반복되게 한다."""
    track = Track(loop_seconds + 3)
    render(track)
    wet = reverb(track.buf, mix)
    n = int(loop_seconds * SR)
    body = wet[:n]
    for i, x in enumerate(wet[n:]):
        body[i % n] += x
    write_wav(name, body, peak)


def melody(track: Track, start: float, beat: float, notes: list[tuple[str, float]], kind: str, vol: float,
           legato: float = 0.9) -> float:
    t = start
    for note, beats in notes:
        if note != "R":
            track.add(t, tone(freq(note), beats * beat * legato, kind), vol)
        t += beats * beat
    return t


CHORD_NOTES = {
    "C": ("C", "E", "G"), "G": ("G", "B", "D"), "Am": ("A", "C", "E"), "F": ("F", "A", "C"),
    "Dm": ("D", "F", "A"), "Bb": ("Bb", "D", "F"), "Em": ("E", "G", "B"), "E": ("E", "G#", "B"),
    "Am7": ("A", "C", "E", "G"), "Dm7": ("D", "F", "A", "C"), "G7": ("G", "B", "D", "F"),
    "Cmaj7": ("C", "E", "G", "B"), "Fmaj7": ("F", "A", "C", "E"), "E7": ("E", "G#", "B", "D"),
}


def chord(name: str, octave: int) -> list[str]:
    notes, out, last = CHORD_NOTES[name], [], -1
    for n in notes:
        o = octave
        idx = NOTE_INDEX[n] + 12 * o
        if idx <= last:
            o += 1
            idx += 12
        last = idx
        out.append(f"{n}{o}")
    return out


# ---------------- 배경음악 ----------------

def lullaby(track: Track) -> None:
    """오르골 자장가 (F장조 3/4, 96bpm) - 타이틀, 아기 방."""
    beat = 60 / 96
    chords = ["F", "C", "Dm", "Bb", "F", "C", "Bb", "F", "Dm", "Bb", "F", "C", "Dm", "Bb", "C", "F"]
    mel = [
        [("A4", 2), ("C5", 1)], [("G4", 2), ("E4", 1)], [("F4", 1), ("A4", 1), ("D5", 1)], [("C5", 2), ("Bb4", 1)],
        [("A4", 1), ("C5", 1), ("F5", 1)], [("E5", 2), ("D5", 1)], [("D5", 1.5), ("C5", 0.5), ("Bb4", 1)], [("A4", 3)],
        [("D5", 1), ("C5", 1), ("A4", 1)], [("Bb4", 2), ("D5", 1)], [("C5", 1), ("A4", 1), ("F4", 1)], [("G4", 2), ("C5", 1)],
        [("F5", 1), ("E5", 1), ("D5", 1)], [("D5", 1), ("C5", 1), ("Bb4", 1)], [("A4", 1), ("G4", 1), ("E4", 1)], [("F4", 3)],
    ]
    for bar, (name, notes) in enumerate(zip(chords, mel)):
        t0 = bar * 3 * beat
        root, *upper = chord(name, 3)
        track.add(t0, tone(freq(root), beat * 2.5, "pad"), 0.16)
        for k, n in enumerate([root] + upper[:2]):
            track.add(t0 + k * beat, tone(freq(octave(n, 4)), beat * 0.9, "box"), 0.22)
        melody(track, t0, beat, notes, "box", 0.5)


def day(track: Track) -> None:
    """밝은 동네 낮 (C장조 4/4, 116bpm)."""
    beat = 60 / 116
    rng = random.Random(1)
    chords = ["C", "G", "Am", "F", "C", "G", "F", "G", "Am", "F", "C", "G", "F", "G", "C", "C"]
    mel = [
        [("E5", 1), ("G5", 1), ("E5", .5), ("D5", .5), ("C5", 1)], [("D5", 1.5), ("B4", .5), ("G4", 2)],
        [("A4", .5), ("C5", .5), ("E5", 1), ("D5", .5), ("C5", .5), ("E5", 1)], [("F5", 1.5), ("E5", .5), ("C5", 2)],
        [("E5", .5), ("E5", .5), ("G5", 1), ("A5", 1), ("G5", 1)], [("F5", .5), ("E5", .5), ("D5", 1), ("B4", 2)],
        [("C5", 1), ("D5", 1), ("F5", 1), ("A5", 1)], [("G5", 3), ("R", 1)],
        [("A5", 1), ("G5", .5), ("E5", .5), ("C5", 2)], [("F5", 1), ("E5", .5), ("D5", .5), ("C5", 2)],
        [("E5", .5), ("G5", .5), ("C6", 1), ("B5", .5), ("A5", .5), ("G5", 1)], [("D5", 1), ("G5", 1), ("F5", 2)],
        [("A5", 1), ("G5", .5), ("F5", .5), ("E5", 1), ("F5", 1)], [("G5", 1.5), ("F5", .5), ("D5", 2)],
        [("E5", 1), ("D5", .5), ("E5", .5), ("G5", 1), ("E5", 1)], [("C5", 3), ("R", 1)],
    ]
    k, s, hats = kick(0.9), noise_hit(0.2, 18, 0.5, False, rng, 190), [noise_hit(0.06, 70, 0.25, True, rng) for _ in range(4)]
    for bar, (name, notes) in enumerate(zip(chords, mel)):
        t0 = bar * 4 * beat
        notes3 = chord(name, 3)
        root = notes3[0]
        for i, b in enumerate((0, 1.5, 2, 3.5)):                         # 베이스
            n = octave(root, 2) if i != 1 else octave(notes3[2], 2)
            track.add(t0 + b * beat, tone(freq(n), beat * 0.45, "bass"), 0.5)
        for b in (0.5, 1.5, 2.5, 3.5):                                     # 엇박 코드
            for n in chord(name, 4):
                track.add(t0 + b * beat, tone(freq(n), beat * 0.3, "pluck"), 0.1)
        for b in (0, 2):
            track.add(t0 + b * beat, k, 0.55)
        for b in (1, 3):
            track.add(t0 + b * beat, s, 0.35)
        for e in range(8):
            track.add(t0 + e * 0.5 * beat, hats[e % 4], 0.3 if e % 2 else 0.18)
        melody(track, t0, beat, notes, "lead", 0.26, 0.85)
        if bar >= 8:                                                       # 후반부 오르골 화음
            first, d = notes[0]
            if first != "R":
                track.add(t0, tone(freq(octave(first, int(first[-1]) + 1)), beat * d, "box"), 0.1)


def campus(track: Track) -> None:
    """여유로운 캠퍼스 (로파이, 84bpm)."""
    beat = 60 / 84
    rng = random.Random(2)
    chords = ["Am7", "Dm7", "G7", "Cmaj7", "Fmaj7", "Dm7", "E7", "Am7"]
    mel = [[("E5", 1.5), ("C5", .5), ("D5", 2)], [("F5", 1), ("E5", 1), ("C5", 2)], [("D5", 1.5), ("B4", .5), ("G4", 2)],
           [("E5", 1), ("G5", 1), ("B4", 2)], [("A4", .5), ("C5", .5), ("E5", 1), ("G5", 2)], [("F5", 1.5), ("E5", .5), ("D5", 2)],
           [("B4", 1), ("D5", 1), ("G#4", 2)], [("A4", 4)]]
    k, s = kick(0.8), noise_hit(0.25, 14, 0.4, False, rng, 160)
    for bar, (name, notes) in enumerate(zip(chords, mel)):
        t0 = bar * 4 * beat
        for b, d in ((0, 1.4), (1.5, 0.4), (2.5, 1.4)):
            for n in chord(name, 3):
                track.add(t0 + b * beat, tone(freq(n), beat * d, "epiano"), 0.12)
        root = chord(name, 2)[0]
        for b, d in ((0, 1.4), (2.5, 1.2)):
            track.add(t0 + b * beat, tone(freq(root), beat * d, "bass"), 0.45)
        for b in (0, 1.75, 2.5):
            track.add(t0 + b * beat, k, 0.4)
        for b in (1, 3):
            track.add(t0 + b * beat, s, 0.25)
        for e in range(8):
            swing = 0.08 if e % 2 else 0
            track.add(t0 + (e * 0.5 + swing) * beat, noise_hit(0.05, 80, 0.2, True, rng), 0.25)
        melody(track, t0, beat, notes, "box", 0.22)


def minigame(track: Track) -> None:
    """두근두근 미니게임 (A단조, 140bpm)."""
    beat = 60 / 140
    rng = random.Random(3)
    chords = ["Am", "F", "C", "G", "Am", "F", "G", "E"]
    k, s, h = kick(1.0), noise_hit(0.18, 20, 0.5, False, rng, 200), noise_hit(0.05, 80, 0.25, True, rng)
    for bar, name in enumerate(chords):
        t0 = bar * 4 * beat
        notes = chord(name, 4)
        arp = notes + [notes[1], octave(notes[0], 5)] + notes[::-1]
        for i in range(16):
            n = arp[i % len(arp)]
            track.add(t0 + i * 0.25 * beat, tone(freq(n), beat * 0.2, "pluck"), 0.18)
        root = chord(name, 2)[0]
        for i in range(8):
            track.add(t0 + i * 0.5 * beat, tone(freq(root if i % 2 == 0 else octave(root, 3)), beat * 0.4, "bass"), 0.42)
        for b in range(4):
            track.add(t0 + b * beat, k, 0.6)
        for b in (1, 3):
            track.add(t0 + b * beat, s, 0.35)
        for e in range(8):
            track.add(t0 + (e * 0.5 + 0.25) * beat, h, 0.3)


# ---------------- 짧은 음악(징글) / 효과음 ----------------

def jingle(name: str, notes: list[tuple[str, float, float]], kind: str = "box", chord_end: list[str] | None = None,
           end_at: float = 0.0, end_len: float = 1.2, drums: bool = False, mix: float = 0.25) -> None:
    length = max(t + d for _, t, d in notes) + end_len + 1.5
    track = Track(length)
    for n, t, d in notes:
        track.add(t, tone(freq(n), d, kind), 0.5)
        if kind == "lead":
            track.add(t, tone(freq(n), d, "box"), 0.2)
    if chord_end:
        for n in chord_end:
            track.add(end_at, tone(freq(n), end_len, "pad"), 0.18)
            track.add(end_at, tone(freq(n), end_len, "box"), 0.2)
    if drums:
        rng = random.Random(4)
        track.add(end_at, kick(1), 0.6)
        track.add(end_at, noise_hit(1.2, 3.5, 0.35, True, rng), 0.6)       # 심벌
    buf = reverb(track.buf, mix)
    while len(buf) > SR and abs(buf[-1]) < 1e-4 and max(abs(x) for x in buf[-2000:]) < 1e-4:
        buf = buf[:-2000]
    write_wav(name, buf, 0.75)


def sfx(name: str, buf: list[float], verb: float = 0.12) -> None:
    buf = buf + [0.0] * int(0.25 * SR)
    write_wav(name, reverb(buf, verb), 0.7)


def concat(*parts: tuple[float, list[float]]) -> list[float]:
    length = max(int(t * SR) + len(p) for t, p in parts)
    out = [0.0] * length
    for t, p in parts:
        i0 = int(t * SR)
        for i, x in enumerate(p):
            out[i0 + i] += x
    return out


def make_all() -> None:
    rng = random.Random(7)
    print("배경음악")
    loop_track("bgm_lullaby", lullaby, 16 * 3 * 60 / 96, 0.3)
    loop_track("bgm_day", day, 16 * 4 * 60 / 116, 0.18)
    loop_track("bgm_campus", campus, 8 * 4 * 60 / 84, 0.25)
    loop_track("bgm_minigame", minigame, 8 * 4 * 60 / 140, 0.15)

    print("징글")
    jingle("jingle_levelup", [("C5", 0, .1), ("E5", .08, .1), ("G5", .16, .1), ("C6", .24, .5)],
           chord_end=["C5", "E5", "G5"], end_at=0.24, end_len=0.6)
    jingle("jingle_stage", [("G4", 0, .12), ("C5", .13, .12), ("E5", .26, .12), ("G5", .39, .35), ("E5", .8, .12),
                            ("G5", .93, .12), ("C6", 1.06, .9)], kind="lead",
           chord_end=["C4", "G4", "C5", "E5"], end_at=1.06, end_len=1.4, drums=True)
    jingle("jingle_ending", [("C5", 0, .3), ("E5", .32, .3), ("G5", .64, .3), ("A5", 1.0, .45), ("F5", 1.5, .3),
                             ("G5", 1.85, .3), ("B5", 2.2, .3), ("C6", 2.6, 1.6)], kind="lead",
           chord_end=["C4", "G4", "E5", "G5"], end_at=2.6, end_len=2.0, drums=True)
    jingle("jingle_night", [("G5", 0, .5), ("E5", .45, .5), ("C5", .9, .5), ("G4", 1.35, 1.2)],
           chord_end=["C4", "G4", "E5"], end_at=1.35, end_len=1.4, mix=0.4)
    jingle("jingle_achievement", [("E6", 0, .12), ("B6", .1, .5)], end_len=0.3)

    print("효과음")
    sfx("ui_move", tone(880, 0.04, "pluck", 1))
    sfx("ui_ok", concat((0, tone(660, 0.05, "pluck")), (0.07, tone(990, 0.1, "pluck"))))
    sfx("ui_back", concat((0, tone(660, 0.05, "pluck")), (0.07, tone(440, 0.1, "pluck"))))
    sfx("card", concat((0, noise_hit(0.35, 7, 0.4, True, rng)), (0.05, tone(freq("G5"), 0.2, "box")),
                       (0.12, tone(freq("D6"), 0.3, "box"))), 0.25)
    sfx("step", noise_hit(0.07, 45, 0.6, False, rng), 0.0)
    sfx("hit", tone(freq("A5"), 0.08, "box"))
    sfx("miss", tone(110, 0.14, "square", 0.6))
    sfx("tap", sweep(420, 160, 0.07, 0.9))
    sfx("note", concat((0, tone(freq("E6"), 0.1, "box")), (0, tone(freq("B5"), 0.1, "box", 0.4))))
    sfx("choose", concat((0, tone(700, 0.05, "pluck")), (0.06, tone(1050, 0.08, "pluck"))))
    sfx("result_perfect", concat(*[(i * 0.07, tone(freq(n), 0.12, "box")) for i, n in enumerate(("C6", "E6", "G6", "C7"))],
                                 (0.28, tone(freq("G6"), 0.5, "box", 0.5))), 0.3)
    sfx("result_great", concat(*[(i * 0.08, tone(freq(n), 0.14, "box")) for i, n in enumerate(("C6", "E6", "G6"))]), 0.25)
    sfx("result_good", concat((0, tone(freq("E5"), 0.12, "box")), (0.1, tone(freq("G5"), 0.25, "box"))), 0.2)
    sfx("result_bad", concat((0, tone(freq("G4"), 0.15, "square", 0.5)), (0.16, tone(freq("E4"), 0.15, "square", 0.5)),
                             (0.32, tone(freq("C4"), 0.35, "square", 0.5))))
    sfx("xp", concat((0, tone(freq("B5"), 0.06, "square", 0.4)), (0.07, tone(freq("E6"), 0.2, "square", 0.4))))
    sfx("sleep", concat(*[(i * 0.25, tone(freq(n), 0.4, "pad", 0.8)) for i, n in enumerate(("E5", "C5", "A4", "F4"))]), 0.4)
    sfx("exhausted", sweep(220, 90, 0.6, 0.8, "square"))
    sfx("computer", concat((0, tone(1200, 0.08, "square", 0.3)), (0.12, tone(1600, 0.12, "square", 0.3))))


if __name__ == "__main__":
    if len(sys.argv) > 1:
        OUT = Path(sys.argv[1])
    make_all()
