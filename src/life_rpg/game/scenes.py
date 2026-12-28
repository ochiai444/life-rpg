"""단계별 3D 장면: 아기방(집) → 동네(유치원~고등학교) → 대학 캠퍼스.

모델: KayKit Furniture Bits, City Builder Bits (CC0, assets/models).
장소(Station)에 가까이 가서 Space를 누르면 그 장소의 행동을 한다.
"""

from __future__ import annotations

import math
import random
from dataclasses import dataclass, field

from ursina import Cylinder, Entity, Mesh, Text, Vec3, color, scene

from ..growth import STAGES, CharacterState
from .character import LOOKS, Person
from .util import purge

CITY = 4.0       # City Builder Bits는 미니어처 크기라 키운다

PLACES = {
    "baby": "우리 집",
    "kinder": "햇살 유치원",
    "elementary": "푸른 초등학교",
    "middle": "한마음 중학교",
    "high": "새벽 고등학교",
    "university": "대학 캠퍼스",
}

GROUND = {
    "baby": color.rgb32(236, 214, 190),
    "town": color.rgb32(200, 240, 160),
    "campus": color.rgb32(120, 186, 104),
}


@dataclass
class Station:
    key: str            # growth 행동 키 또는 'grades'
    label: str
    pos: Vec3
    reach: float


@dataclass
class Scene:
    stage_key: str
    root: Entity
    stations: list[Station]
    boxes: list[tuple[float, float, float, float]]     # 지나갈 수 없는 영역 (x0, z0, x1, z1)
    bounds: tuple[float, float, float, float]          # 걸을 수 있는 범위
    spawn: Vec3
    cam_offset: Vec3
    place: str
    wanderers: list["Wanderer"] = field(default_factory=list)
    idlers: list[Person] = field(default_factory=list)

    def destroy(self) -> None:
        purge(self.root)             # 자식(소품·주민) 모두. 주민은 on_destroy에서 Actor 정리

    def blocked(self, x: float, z: float, radius: float = 0.35) -> bool:
        x0, z0, x1, z1 = self.bounds
        if not (x0 + radius <= x <= x1 - radius and z0 + radius <= z <= z1 - radius):
            return True
        return any(bx0 - radius < x < bx1 + radius and bz0 - radius < z < bz1 + radius
                   for bx0, bz0, bx1, bz1 in self.boxes)


class Wanderer:
    """주변을 어슬렁거리는 NPC."""

    def __init__(self, chibi: Person, area: tuple[float, float, float, float], scene_ref: Scene,
                 rng: random.Random) -> None:
        self.chibi, self.area, self.scene, self.rng = chibi, area, scene_ref, rng
        self.target = Vec3(chibi.position)
        self.wait = rng.uniform(0, 2)

    def update(self, dt: float) -> None:
        if self.wait > 0:
            self.wait -= dt
            self.chibi.animate_walk(dt, False)
            return
        to = self.target - self.chibi.position
        to.y = 0
        if to.length() < 0.2:
            x0, z0, x1, z1 = self.area
            self.target = Vec3(self.rng.uniform(x0, x1), 0, self.rng.uniform(z0, z1))
            self.wait = self.rng.uniform(1, 4)
            return
        step = to.normalized() * 1.6 * dt
        nxt = self.chibi.position + step
        if self.scene.blocked(nxt.x, nxt.z):
            self.wait, self.target = 1.0, Vec3(self.chibi.position)
            return
        self.chibi.position = nxt
        self.chibi.face(to)
        self.chibi.animate_walk(dt, True)


class Builder:
    def __init__(self, stage_key: str) -> None:
        self.root = Entity(parent=scene)
        self.boxes: list[tuple[float, float, float, float]] = []
        self.stations: list[Station] = []
        self.stage_key = stage_key

    def prop(self, model: str, x: float, z: float, rot: float = 0, scale: float = 1, y: float = 0,
             solid: bool = True, pad: float = 0.0, **kwargs) -> Entity:
        e = Entity(parent=self.root, model=model, position=(x, y, z), rotation_y=rot, scale=scale, **kwargs)
        if solid:
            self.solid(e, pad)
        return e

    def solid(self, e: Entity, pad: float = 0.0) -> None:
        bounds = e.getTightBounds(scene)
        if bounds:
            lo, hi = bounds
            self.boxes.append((lo.x - pad, lo.z - pad, hi.x + pad, hi.z + pad))

    def box(self, x: float, z: float, w: float, d: float) -> None:
        self.boxes.append((x - w / 2, z - d / 2, x + w / 2, z + d / 2))

    def shape(self, model: str, col, pos, scale, solid=False, **kwargs) -> Entity:
        if model == "cylinder":         # 바닥(y=0)에서 위로 1만큼 서는 원기둥
            model = cylinder_mesh()
        e = Entity(parent=self.root, model=model, color=col, position=pos, scale=scale, **kwargs)
        if solid:
            self.solid(e)
        return e

    def station(self, key: str, label: str, x: float, z: float, reach: float) -> None:
        self.stations.append(Station(key, label, Vec3(x, 0, z), reach))

    def sign(self, text: str, pos, width: float, height: float = 1.2, board=color.rgb32(60, 44, 36),
             text_color=color.rgb32(255, 236, 180), text_scale: float = 18) -> None:
        board_e = Entity(parent=self.root, model="cube", color=board, position=pos, scale=(width, height, 0.15))
        Text(parent=board_e, text=text, position=(0, 0, -0.6), origin=(0, 0), color=text_color, use_tags=False,
             scale=(text_scale / width, text_scale / height))

    def ground(self, col, size_x: float, size_z: float, texture: str = "white_cube", tile: float = 2) -> None:
        Entity(parent=self.root, model="plane", color=col, scale=(size_x, 1, size_z), texture=texture,
               texture_scale=(size_x / tile, size_z / tile))


def _stage_actions(stage_key: str) -> dict:
    stage = next(s for s in STAGES if s.key == stage_key)
    return {a.key: a.name for a in stage.actions}


# ---------------- 아기: 우리 집 ----------------

def build_home(state: CharacterState) -> Scene:
    b = Builder("baby")
    names = _stage_actions("baby")
    b.ground(GROUND["baby"], 14, 12)
    wall = color.rgb32(250, 236, 220)
    trim = color.rgb32(200, 160, 130)
    b.shape("cube", wall, (0, 1.4, 6.1), (14.4, 2.8, 0.25), solid=True)
    b.shape("cube", wall, (-7.1, 0.6, 0), (0.25, 1.2, 12.4), solid=True)     # 옆벽은 낮게 (잘 보이도록)
    b.shape("cube", wall, (7.1, 0.6, 0), (0.25, 1.2, 12.4), solid=True)
    b.shape("cube", trim, (0, 0.12, 5.95), (14, 0.25, 0.1))
    for x in (-3.5, 3.5):      # 창문
        b.shape("cube", color.rgb32(170, 214, 245), (x, 1.7, 5.98), (2.0, 1.2, 0.05))
        b.shape("cube", color.white, (x, 1.7, 5.97), (0.08, 1.2, 0.04))

    b.prop("rug_oval_A", 0, 0.5, scale=1.6, solid=False)
    # 지능: 책장 + 그림책
    b.prop("shelf_B_large_decorated", -4.6, 6.0, scale=1.3)
    b.prop("book_set", -4.6, 4.6, y=0.25, solid=False)
    b.station("intel", names["intel"], -4.6, 4.4, 2.0)
    # 체력: 낮은 상과 우유병
    b.prop("table_low", -4.8, -2.4, scale=0.9)
    b.shape("cylinder", color.white, (-4.8, 0.45, -2.4), (0.32, 0.6, 0.32))
    b.shape("sphere", color.rgb32(255, 180, 190), (-4.8, 1.08, -2.4), (0.2, 0.16, 0.2))
    b.station("strength", names["strength"], -4.8, -2.4, 2.2)
    # 감성: 장난감 실로폰 + 그림 액자
    for i, c in enumerate((color.red, color.orange, color.yellow, color.lime, color.azure, color.violet)):
        b.shape("cube", c, (-0.75 + i * 0.3, 0.12, 4.1), (0.24, 0.12, 0.7 - i * 0.07))
    b.box(0, 4.1, 2.0, 0.9)
    b.prop("pictureframe_standing_A", 1.4, 4.6, scale=1.4, solid=False)
    b.prop("pictureframe_large_A", 0, 6.0, y=1.8, scale=1.3, solid=False)
    b.station("sense", names["sense"], 0, 4.0, 2.0)
    # 휴식: 아기 침대
    b.prop("bed_single_A", 5.0, 3.9, scale=0.9)
    b.station("rest", names["rest"], 5.0, 2.4, 2.0)
    # 사회성: 엄마
    mom = Person("university", look="female-c", parent=b.root, position=(3.2, 0, -2.0))
    mom.rotation_y = -120
    b.box(3.2, -2.0, 0.8, 0.8)
    b.station("social", names["social"], 3.2, -2.0, 1.9)
    # 장식
    b.prop("couch", 4.8, -4.6, rot=180, scale=0.9)
    b.prop("lamp_standing", -6.3, -5.0)
    b.prop("cactus_medium_A", 6.4, 5.4)
    b.prop("cabinet_small_decorated", 2.6, 5.7)
    b.prop("pictureframe_large_B", -2.4, 6.0, y=1.8, scale=1.0, solid=False)
    return Scene("baby", b.root, b.stations, b.boxes, (-7, -6, 7, 6), Vec3(0, 0, -1),
                 Vec3(0, 10.5, -10.5), PLACES["baby"], idlers=[mom])


# ---------------- 유치원~고등학교: 동네 ----------------

FRIEND_LOOK = {"kinder": "male-a", "elementary": "female-f", "middle": "male-e", "high": "female-e"}


def _town_base(b: Builder, rng: random.Random, buildings=("building_B", "building_D", "building_F", "building_H")) -> None:
    b.ground(GROUND["town"], 48, 40, texture="grass", tile=6)
    # 도로 (뒤쪽, 가로 방향)
    for x in range(-24, 25, 8):
        b.prop("road_straight", x, 8, rot=90, scale=CITY, solid=False)
    b.box(0, 8, 60, 8)         # 도로는 건너지 않는다
    for x in (-18, -6, 6, 18):
        b.prop("streetlight", x, 3.6, rot=180, scale=CITY, pad=0.1)
    for i, (x, model) in enumerate(((-14, "car_sedan"), (10, "car_taxi"))):
        b.prop(model, x, 6.5 + i * 3, rot=90, scale=CITY, solid=False)
    # 뒤쪽 건물 줄
    for x, model in zip((-18, -10, 10, 18), buildings):
        b.prop(model, x, 16, rot=180, scale=CITY)
    # 가장자리 나무(덤불)
    for x in range(-22, 23, 4):
        b.prop("bush", x + rng.uniform(-0.6, 0.6), -17, scale=CITY * 2.2, solid=False)
    for z in range(-15, 4, 4):
        for x in (-23, 23):
            b.prop("bush", x, z + rng.uniform(-0.6, 0.6), scale=CITY * 2.2, solid=False)


def build_town(state: CharacterState) -> Scene:
    stage_key = state.stage.key
    b = Builder(stage_key)
    names = _stage_actions(stage_key)
    rng = random.Random(stage_key)
    _town_base(b, rng)

    # 지능: 학교 + 공부 책상
    b.prop("building_C", 0, 16, rot=180, scale=CITY * 1.3)
    gate = color.rgb32(120, 90, 70)
    for gx in (-3.4, 3.4):      # 학교 정문
        b.shape("cube", gate, (gx, 1.7, 2.6), (0.35, 3.4, 0.35), solid=True)
    b.sign(PLACES[stage_key], (0, 3.5, 2.6), 7.2, 1.1)
    b.prop("table_medium", 0, 0.5, scale=1.0)
    b.prop("chair_A", 0, -1.2, rot=0)
    b.prop("book_set", 0, 0.5, y=1.25, solid=False)
    b.station("intel", names["intel"], 0, 0.0, 2.6)

    # 체력: 운동장
    field_c = color.rgb32(96, 170, 90)
    b.shape("cube", field_c, (-13, 0.02, -7), (10, 0.04, 7))
    for x, z, sx, sz in ((-13, -3.5, 10, 0.12), (-13, -10.5, 10, 0.12), (-18, -7, 0.12, 7), (-8, -7, 0.12, 7),
                         (-13, -7, 0.12, 7)):
        b.shape("cube", color.white, (x, 0.05, z), (sx, 0.02, sz))
    for gx in (-17.6, -8.4):
        for gz in (-8.2, -5.8):
            b.shape("cylinder", color.white, (gx, 0, gz), (0.12, 1.4, 0.12), solid=True)
        b.shape("cube", color.white, (gx, 1.4, -7), (0.12, 0.12, 2.5))
    b.shape("sphere", color.white, (-13, 0.3, -7), 0.6)
    b.station("strength", names["strength"], -13, -7, 4.2)

    # 감성: 예술 코너
    b.prop("table_small", 12, -7, scale=1.2)
    b.prop("pictureframe_standing_A", 10.4, -6.2, scale=2.4)
    b.prop("pictureframe_standing_B", 13.6, -6.2, scale=2.4)
    piano = color.rgb32(40, 36, 44)
    b.shape("cube", piano, (12, 0.7, -9.6), (2.6, 1.0, 1.0), solid=True)
    for i in range(10):
        b.shape("cube", color.white, (10.95 + i * 0.235, 1.21, -9.95), (0.2, 0.04, 0.3))
    b.station("sense", names["sense"], 12, -8, 3.0)

    # 사회성: 벤치의 친구
    b.prop("bench", -6, -12.5, rot=180, scale=CITY)
    friend = Person(stage_key, look=FRIEND_LOOK[stage_key], parent=b.root, position=(-4.6, 0, -12.2))
    friend.rotation_y = 180
    b.box(-4.6, -12.2, 0.8, 0.8)
    b.station("social", names["social"], -5.5, -12.4, 2.6)

    # 휴식: 우리 집
    b.prop("building_A", 15.5, -1.0, rot=180, scale=CITY * 0.9)
    b.shape("cube", color.rgb32(180, 120, 80), (15.5, 0.02, -5.2), (2.4, 0.04, 1.2))     # 현관 매트
    b.sign("우리 집", (15.5, 3.9, -4.75), 3.2, 0.9)
    b.station("rest", names["rest"], 15.5, -5.6, 2.4)

    for x, z in ((-6, -2), (6, -3), (-2, -9), (5, -13)):
        b.prop("bush", x, z, scale=CITY * 1.4)

    sc = Scene(stage_key, b.root, b.stations, b.boxes, (-24, -18, 24, 3.4), Vec3(0, 0, -5),
               Vec3(0, 10, -11.5), PLACES[stage_key], idlers=[friend])
    _add_wanderers(sc, b, stage_key, rng, 2)
    return sc


def _add_wanderers(sc: Scene, b: Builder, stage_key: str, rng: random.Random, count: int) -> None:
    looks = rng.sample(LOOKS, count)
    for i in range(count):
        for _ in range(50):
            x, z = rng.uniform(-18, 18), rng.uniform(-15, 1)
            if not sc.blocked(x, z, 0.6):
                break
        npc = Person(stage_key, look=looks[i], parent=b.root, position=(x, 0, z))
        sc.wanderers.append(Wanderer(npc, (-18, -15, 18, 1), sc, rng))


# ---------------- 대학 캠퍼스 ----------------

def build_campus(state: CharacterState) -> Scene:
    b = Builder("university")
    rng = random.Random("campus")
    _town_base(b, rng, buildings=("building_G", "building_E", "building_G", "building_E"))
    name = (state.university or "대학교").split("] ")[-1]
    b.prop("building_G", 0, 16, rot=180, scale=CITY * 1.5)
    b.sign(name, (0, 8.0, 11.8), 7.5)
    b.prop("watertower", -21, 12, scale=CITY * 1.6)
    # 성적 관리 컴퓨터
    b.prop("table_medium", 0, -1, scale=1.0)
    b.prop("chair_A", 0, -2.6)
    b.shape("cube", color.rgb32(40, 40, 46), (0, 1.55, -0.6), (1.3, 0.85, 0.08))
    screen = b.shape("cube", color.rgb32(90, 170, 250), (0, 1.57, -0.65), (1.15, 0.7, 0.02))
    screen.unlit = True
    b.shape("cube", color.rgb32(60, 60, 66), (0, 1.05, -1.3), (0.9, 0.05, 0.35))
    b.sign("성적 관리", (0, 2.6, -0.5), 2.2, 0.6)
    b.station("grades", "컴퓨터 (성적 관리)", 0, -1.4, 2.6)
    for x, z in ((-10, -6), (10, -6), (-14, -12), (14, -12)):
        b.prop("bench", x, z, rot=180, scale=CITY)
    for x, z in ((-6, -2), (6, -3), (-2, -9), (5, -13)):
        b.prop("bush", x, z, scale=CITY * 1.4)
    sc = Scene("university", b.root, b.stations, b.boxes, (-24, -18, 24, 3.4), Vec3(0, 0, -5),
               Vec3(0, 10, -11.5), PLACES["university"])
    _add_wanderers(sc, b, "university", rng, 4)
    return sc


_CYLINDER_DATA: dict[int, tuple[list, list]] = {}


def cylinder_mesh(resolution: int = 16) -> Mesh:
    """원기둥 메시. Ursina의 Cylinder(Pipe·Circle)는 꼭짓점을 계산하며 만든 보조 Entity를 지우지 않아
    만들 때마다 scene.entities에 쌓인다. 처음 한 번만 계산하고, 이후에는 꼭짓점을 복사해 새 Mesh를 만든다."""
    if resolution not in _CYLINDER_DATA:
        source = Cylinder(resolution=resolution)
        for helper in (source.prev, source.curr):
            purge(helper)
        _CYLINDER_DATA[resolution] = (list(source.vertices), list(source.uvs))
    vertices, uvs = _CYLINDER_DATA[resolution]
    return Mesh(vertices=list(vertices), uvs=list(uvs), mode="triangle")


def build_scene(state: CharacterState) -> Scene:
    key = state.stage.key
    if key == "baby":
        return build_home(state)
    if key == "university":
        return build_campus(state)
    return build_town(state)


def distance_xz(a: Vec3, b: Vec3) -> float:
    return math.hypot(a.x - b.x, a.z - b.z)
