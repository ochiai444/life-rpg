"""배경음악과 효과음 재생.

소리 파일은 tools/make_audio.py 로 직접 만든 assets/audio/*.wav 이다.
스피커가 없으면 Panda3D가 소리 없는 장치(NullAudioManager)로 바뀌므로, 소리만 안 나고 게임은 그대로 돈다.
"""

from __future__ import annotations


from panda3d.core import AudioSound, Filename

from ..paths import ASSETS

AUDIO_DIR = ASSETS / "audio"
MUSIC_VOLUME = 0.45
SFX_VOLUME = 0.8
FADE_SPEED = 1.5            # 초당 볼륨 변화
# 효과음마다 크기 맞추기 (사각파 소리는 크게 들려서 줄인다)
SFX_GAIN = {"miss": 0.45, "xp": 0.45, "computer": 0.4, "result_bad": 0.45, "exhausted": 0.45, "step": 0.35,
            "tap": 0.7, "ui_move": 0.6, "sleep": 0.7}
JINGLE_DUCK = 0.25          # 징글이 나오는 동안 배경음악 크기


class Sound:
    def __init__(self, loader=None) -> None:
        if loader is None:
            from ursina import application
            loader = application.base.loader
        self.loader = loader
        self.cache: dict[str, AudioSound] = {}
        self.muted = False
        self.music_name: str | None = None
        self.music: AudioSound | None = None
        self.music_level = 0.0              # 0~1, 서서히 바뀐다
        self.fading: list[tuple[AudioSound, float]] = []
        self.duck_time = 0.0

    def _load(self, name: str) -> AudioSound:
        if name not in self.cache:
            path = AUDIO_DIR / f"{name}.wav"
            self.cache[name] = self.loader.loadSfx(Filename.fromOsSpecific(str(path)))
        return self.cache[name]

    # ---------------- 효과음 ----------------
    def play(self, name: str, volume: float = 1.0) -> None:
        if self.muted:
            return
        sound = self._load(name)
        sound.setVolume(SFX_VOLUME * volume * SFX_GAIN.get(name, 1.0))
        sound.play()

    def jingle(self, name: str) -> None:
        """짧은 음악. 그동안 배경음악을 줄인다. 음소거 중이면 건너뛴다."""
        if self.muted:
            return
        self.play(name, 0.9)
        self.duck_time = max(self.duck_time, self._load(name).length())

    # ---------------- 배경음악 ----------------
    def music_to(self, name: str | None) -> None:
        if name == self.music_name:
            return
        if self.music is not None:
            self.fading.append((self.music, self.music_level))
        self.music_name = name
        self.music = None
        self.music_level = 0.0
        if name is not None:
            self.music = self._load(name)
            self.fading = [(s, lv) for s, lv in self.fading if s is not self.music]
            self.music.setLoop(True)
            self.music.setVolume(0)
            self.music.play()

    def update(self, dt: float) -> None:
        if self.duck_time > 0:
            self.duck_time -= dt
        target = 0.0 if self.muted else (JINGLE_DUCK if self.duck_time > 0 else 1.0)
        step = FADE_SPEED * dt
        if self.music is not None:
            if self.music_level < target:
                self.music_level = min(target, self.music_level + step)
            else:
                self.music_level = max(target, self.music_level - step * 2)
            self.music.setVolume(self.music_level * MUSIC_VOLUME)
        still = []
        for sound, level in self.fading:
            level -= step
            if level <= 0:
                sound.stop()
            else:
                sound.setVolume(level * MUSIC_VOLUME)
                still.append((sound, level))
        self.fading = still

    def toggle_mute(self) -> bool:
        self.muted = not self.muted
        if self.muted:          # 지금 나고 있는 효과음·징글도 멈춘다
            for name, sound in self.cache.items():
                if sound is not self.music:
                    sound.stop()
            self.duck_time = 0.0
            self.fading = []
            self.music_level = 0.0          # 배경음악도 바로 조용히 (다시 켜면 서서히 커진다)
            if self.music is not None:
                self.music.setVolume(0)
        return self.muted
