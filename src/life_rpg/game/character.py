"""사람 캐릭터: Kenney Mini Characters (CC0) 3D 모델 + 뼈대 애니메이션.

모델은 assets/models/people/character-<look>.glb 이고, 성장 단계에 따라 키가 자란다.
애니메이션: idle(서 있기), walk(걷기), sprint(달리기), emote-yes(기뻐하기), interact-right(행동), sit(앉기).
"""

from __future__ import annotations

import math
from pathlib import Path

from direct.actor.Actor import Actor
from panda3d.core import Filename
from ursina import Entity, Vec3

PEOPLE_DIR = Path(__file__).resolve().parents[3] / "assets" / "models" / "people"
# 고르기 화면 순서 (평범한 옷차림부터)
LOOKS = ["female-b", "male-a", "female-c", "male-e", "female-f", "male-f",
         "female-e", "male-d", "female-d", "male-c", "female-a", "male-b"]
MODEL_HEIGHT = 0.78          # 모델 원래 키 (scale 1)

# 단계별 크기: 아기는 작고, 어른은 크다
STAGE_SCALE = {"baby": 1.25, "kinder": 1.5, "elementary": 1.75, "middle": 2.0, "high": 2.15, "university": 2.25}
# 걷는 속도에 맞춘 애니메이션 재생 속도
WALK_RATE = {"baby": 1.5, "kinder": 1.35, "elementary": 1.2, "middle": 1.1, "high": 1.05, "university": 1.0}
ONE_SHOT = {"emote-yes": 1.1, "interact-right": 0.9, "pick-up": 1.0, "emote-no": 1.1}


def load_actor(look: str) -> Actor:
    path = PEOPLE_DIR / f"character-{look}.glb"
    return Actor(Filename.fromOsSpecific(str(path)))


class Person(Entity):
    """루트 Entity의 위치·회전이 곧 캐릭터의 위치·방향이다 (rotation_y 0 = +z 방향을 본다)."""

    def __init__(self, stage_key: str = "baby", look: str = "female-b", pose: str = "idle", **kwargs):
        super().__init__(**kwargs)
        if look not in LOOKS:
            look = LOOKS[0]
        self.look = look
        self.inner = Entity(parent=self, rotation_y=180)     # 모델은 기본으로 -z를 본다
        self.actor = load_actor(look)
        self.actor.reparentTo(self.inner)
        self.base_pose = pose            # 가만히 있을 때 자세 (idle / sit)
        self.anim: str | None = None
        self.one_shot = 0.0
        self.moving = False
        self.set_stage(stage_key)
        self.play(pose)

    # ---------------- 모습 ----------------
    def set_stage(self, stage_key: str) -> None:
        self.stage_key = stage_key
        scale = STAGE_SCALE[stage_key]
        self.inner.scale = scale
        self.height = MODEL_HEIGHT * scale

    def play(self, name: str, rate: float = 1.0) -> None:
        if name == self.anim:
            return
        self.anim = name
        if name in ONE_SHOT:
            self.actor.play(name)
            self.one_shot = ONE_SHOT[name]
        else:
            self.actor.loop(name)
        self.actor.setPlayRate(rate, name)

    # ---------------- 매 프레임 ----------------
    def animate_walk(self, dt: float, moving: bool, running: bool = False) -> None:
        self.moving = moving
        if self.one_shot > 0:
            self.one_shot -= dt
            if not moving:
                return
            self.one_shot = 0               # 움직이면 동작을 끊고 걷는다
        if moving:
            self.play("sprint" if running else "walk", WALK_RATE[self.stage_key])
        else:
            self.play(self.base_pose)

    def face(self, direction: Vec3) -> None:
        if direction.length() > 0.001:
            target = math.degrees(math.atan2(direction.x, direction.z))
            diff = (target - self.rotation_y + 180) % 360 - 180
            self.rotation_y += diff * 0.25

    def cheer(self) -> None:
        """기뻐하기 (미니게임 성공)."""
        self.anim = None
        self.play("emote-yes")

    def act(self) -> None:
        """장소에서 행동하는 몸짓."""
        self.anim = None
        self.play("interact-right")

    def on_destroy(self) -> None:
        self.actor.cleanup()


# 예전 이름 호환
Chibi = Person
