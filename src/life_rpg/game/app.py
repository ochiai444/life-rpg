"""LIFE RPG 3D: 게임 진행 전체 (타이틀 → 육성 → 진학·엔딩 → 대학 생활).

화면 상태(mode):
    title       타이틀 화면 (뒤로 동네가 천천히 돈다)
    play        돌아다니며 장소에서 행동
    minigame    미니게임 중
    card        카드 팝업 (성장, 합격, 엔딩, 일기 등) - Space로 닫는다
    menu        일시정지 메뉴
    collection  엔딩·업적 도감
    busy        화면 전환 중 (입력 무시)
"""

from __future__ import annotations

import math
import os
import subprocess
import time as clock
from collections import deque
from typing import Callable

from panda3d.core import Filename
from ursina import (
    AmbientLight, DirectionalLight, Entity, Sky, Text, Ursina, Vec2, Vec3, application, camera,
    color, curve, held_keys, invoke, lerp, time, window,
)
from ursina.shaders import lit_with_shadows_shader

from ..db import Database, PlayOutcome
from ..endings import ACHIEVEMENTS, ENDINGS
from ..growth import STAT_NAMES, CharacterState
from ..minigames import make_minigame
from .audio import Sound
from ..paths import ASSETS as ASSETS_DIR, self_command
from .util import purge
from .character import LOOKS, Person
from .hud import GOLD, HUD, INK, STAT_COLORS, Card, Toasts, clean, float_text, label, panel
from .minigame_ui import MinigameView
from .scenes import Scene, build_scene, build_town, distance_xz

ASSETS = ASSETS_DIR
PLAYER_SPEED = 5.0
RUN_MULTIPLIER = 1.6
STEP_INTERVAL = 0.32        # 발소리 간격 (걷기)
STAGE_MUSIC = {"baby": "bgm_lullaby", "university": "bgm_campus"}     # 그 외 단계는 bgm_day

# 시간대별 조명: (해 방향, 햇빛 색, 주변광 색, 하늘 색)
LIGHTING = {
    "아침": (Vec3(0.7, -0.6, 0.7), color.rgb32(255, 236, 214), color.rgb32(150, 146, 160), color.rgb32(255, 226, 210)),
    "오후": (Vec3(0.3, -1.0, 0.5), color.rgb32(255, 255, 248), color.rgb32(160, 160, 170), color.rgb32(255, 255, 255)),
    "저녁": (Vec3(-0.8, -0.5, 0.5), color.rgb32(255, 186, 140), color.rgb32(170, 140, 170), color.rgb32(255, 170, 160)),
}


def aim_camera(target: Vec3) -> None:
    """카메라가 target을 보게 한다. 좌우(yaw)와 위아래(pitch)만 돌려 화면이 기울거나 뒤집히지 않는다.
    (Ursina의 look_at은 최단 회전이라 뒤쪽을 볼 때 화면이 180도 뒤집힐 수 있다)"""
    d = target - camera.world_position
    camera.rotation = Vec3(math.degrees(math.atan2(-d.y, math.hypot(d.x, d.z))),
                           math.degrees(math.atan2(d.x, d.z)), 0)


def point_sun(sun, direction: Vec3) -> None:
    """해(방향광)가 direction 쪽을 비추게 돌린다. 그림자 범위는 따로 맞춘다 (update_bounds)."""
    d = direction.normalized()
    sun.rotation = Vec3(math.degrees(math.atan2(-d.y, math.hypot(d.x, d.z))), math.degrees(math.atan2(d.x, d.z)), 0)


def ask_name(title: str) -> str | None:
    """한글 입력이 잘 되는 Tk 대화상자로 이름을 받는다."""
    import tkinter as tk
    from tkinter import simpledialog
    root = tk.Tk()
    root.withdraw()
    root.attributes("-topmost", True)
    name = simpledialog.askstring(title, "아기의 이름을 지어 주세요:", parent=root)
    root.destroy()
    if name is None:
        return None
    return name.strip()[:10] or "모험가"


def launch_grade_window(db_path: str) -> subprocess.Popen:
    env = dict(os.environ, LIFE_RPG_DB=db_path)
    return subprocess.Popen(self_command("--grades"), env=env)


class Game(Entity):
    def __init__(self, db: Database, name_asker: Callable[[str], str | None] = ask_name,
                 grade_launcher: Callable[[str], object] = launch_grade_window) -> None:
        super().__init__()
        self.db = db
        self.ask_name = name_asker
        self.launch_grades = grade_launcher
        self.mode = "busy"
        self.world: Scene | None = None
        self.player: Person | None = None
        self.state: CharacterState = db.get_character()
        self.cards: deque[tuple] = deque()
        self.card: Card | None = None
        self.minigame: MinigameView | None = None
        self.menu_root: Entity | None = None
        self.menu_items: list[tuple[str, Callable]] = []
        self.menu_index = 0
        self.grade_proc = None
        self.grade_next_poll = 0.0
        self.grade_level = 0
        self.grade_achievements: set[str] = set()
        self.near = None
        self.title_angle = 0.0
        self.marker_t = 0.0
        self.step_timer = 0.0
        self.select_root: Entity | None = None
        self.select_people: list[Person] = []
        self.select_index = 0
        self.pending_name = ""
        self.sound = Sound()

        self.sun = DirectionalLight(shadow_map_resolution=Vec2(2048, 2048))
        self.ambient = AmbientLight(color=color.rgb32(160, 160, 170))
        self.sky = Sky()
        self.light_target = LIGHTING["오후"]
        self.marker = Entity(model="circle", rotation_x=90, color=color.rgba32(255, 210, 90, 110), y=0.03,
                             scale=2, enabled=False, unlit=True)
        self.hud = HUD()
        self.hud.enabled = False
        self.toasts = Toasts()
        self.fader = Entity(parent=camera.ui, model="quad", color=color.rgba32(12, 10, 24, 0), scale=(4, 2), z=-30)
        self.fade_text = Text("", parent=camera.ui, origin=(0, 0), scale=3, color=color.white, z=-31, use_tags=False)
        self.sun_dir = Vec3(LIGHTING["오후"][0])
        self.sun_moving = False
        self.title_root: Entity | None = None
        self.show_title()

    # =============== 타이틀 ===============
    def show_title(self) -> None:
        self._clear_world()
        self.hud.enabled = False
        self.world = build_town(CharacterState(xp=400))
        self._apply_lighting("오후", instant=True)
        root = Entity(parent=camera.ui)
        self.title_root = root
        panel(root, scale=(0.78, 0.6), position=(0, 0.02), color=color.rgba32(255, 252, 246, 230))
        label("LIFE RPG", root, position=(0, 0.21), origin=(0, 0), scale=5, color=GOLD)
        label("아기부터 대학생까지, 나만의 인생 키우기", root, position=(0, 0.12), origin=(0, 0), scale=1.25)
        has_save = not self.db.is_fresh()
        items = []
        if has_save:
            s = self.db.get_character()
            items.append((f"이어하기  ·  {s.name} Lv.{s.level}", self.continue_game))
        items += [("새 게임", self.new_game), ("엔딩 · 업적 도감", self.show_collection), ("종료", application.quit)]
        endings = len(self.db.unlocked_endings())
        achievements = len(self.db.unlocked_achievements())
        label(f"엔딩 {endings}/{len(ENDINGS)}   ·   업적 {achievements}/{len(ACHIEVEMENTS)}", root,
              position=(0, -0.24), origin=(0, 0), scale=0.95, color=color.rgb32(140, 134, 160))
        self._open_menu(root, items, top=0.04)
        self.mode = "title"
        self.sound.music_to("bgm_lullaby")

    def continue_game(self) -> None:
        self._close_menu()
        self._fade(lambda: self._start_play(intro=False))

    def new_game(self) -> None:
        if not self.db.is_fresh():
            from tkinter import messagebox
            import tkinter as tk
            root = tk.Tk()
            root.withdraw()
            ok = messagebox.askyesno("새 게임", "지금 캐릭터와 성적 기록이 지워집니다.\n(엔딩·업적 도감은 남아요)\n새로 시작할까요?",
                                     parent=root)
            root.destroy()
            if not ok:
                return
        name = self.ask_name("새로운 탄생")
        if name is None:
            return
        self.sound.play("ui_ok")
        self._open_select(name)

    def _close_grade_window(self) -> None:
        """열려 있는 성적 관리 창을 닫는다 (새 게임·타이틀로 갈 때 이전 캐릭터의 창이 남지 않게)."""
        proc = self.grade_proc
        self.grade_proc = None
        if proc is not None and proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=3)
            except Exception:       # 끝나지 않으면 강제로
                proc.kill()

    # =============== 모습 고르기 ===============
    SELECT_SPOT = Vec3(0, 0, -6)

    def _open_select(self, name: str) -> None:
        self.pending_name = name
        self.select_index = 0
        root = Entity(parent=camera.ui)
        self.select_root = root
        panel(root, scale=(0.9, 0.09), position=(0, 0.42), color=color.rgba32(36, 32, 52, 220))
        label(f"{name}의 모습을 골라 주세요", root, position=(0, 0.42), origin=(0, 0), scale=1.8, color=GOLD)
        for x, text in ((-0.27, "아기 때"), (0.27, "대학생 때")):
            panel(root, scale=(0.2, 0.05), position=(x, -0.27), color=color.rgba32(36, 32, 52, 200))
            label(text, root, position=(x, -0.27), origin=(0, 0), scale=1.1, color=color.white)
        panel(root, scale=(0.9, 0.11), position=(0, -0.4), color=color.rgba32(36, 32, 52, 220))
        self.select_info = label("", root, position=(0, -0.38), origin=(0, 0), scale=1.4, color=color.white)
        label("< > 모습 바꾸기   |   Space 결정   |   Esc 돌아가기", root, position=(0, -0.425), origin=(0, 0),
              scale=0.9, color=color.rgb32(220, 216, 235))
        self.mode = "select"
        self._show_look()
        self.title_root.enabled = False      # 화면을 다 만든 뒤에 타이틀을 숨긴다

    def _show_look(self) -> None:
        for p in self.select_people:
            purge(p)
        look = LOOKS[self.select_index]
        spot = self.SELECT_SPOT
        baby = Person("baby", look=look, position=spot + Vec3(-1.15, 0, 0), rotation_y=180)
        adult = Person("university", look=look, position=spot + Vec3(1.15, 0, 0), rotation_y=180)
        adult.cheer()
        self.select_people = [baby, adult]
        self.select_info.text = f"{self.select_index + 1} / {len(LOOKS)}"

    def _close_select(self) -> None:
        for p in self.select_people:
            purge(p)
        self.select_people = []
        purge(self.select_root)
        self.select_root = None

    def _select_input(self, key: str) -> None:
        if key in ("left arrow", "a", "right arrow", "d"):
            step = -1 if key in ("left arrow", "a") else 1
            self.select_index = (self.select_index + step) % len(LOOKS)
            self.sound.play("ui_move")
            self._show_look()
        elif key in ("space", "enter"):
            self.sound.play("ui_ok")
            self._close_grade_window()
            self.db.new_game(self.pending_name, LOOKS[self.select_index])
            self._close_select()
            self._close_menu()
            self._fade(lambda: self._start_play(intro=True))
        elif key == "escape":
            self.sound.play("ui_back")
            self._close_select()
            self.title_root.enabled = True
            self.mode = "title"

    # =============== 플레이 시작 / 장면 ===============
    def _clear_world(self) -> None:
        if self.world:
            self.world.destroy()
            self.world = None
        purge(self.player)
        self.player = None
        purge(self.title_root)
        self.title_root = None
        self.marker.enabled = False
        self.near = None                    # 이전 장면의 장소가 남지 않게
        self.hud.set_prompt(None)

    def _start_play(self, intro: bool) -> None:
        self._clear_world()
        self.state = self.db.get_character()
        self._build_world()
        self.hud.enabled = True
        self.mode = "play"
        if intro:
            s = self.state
            self.queue_card(f"{s.name}이(가) 태어났어요!", [
                "WASD / 방향키로 움직이고, 빛나는 곳에서 Space!",
                "하루는 아침 · 오후 · 저녁 세 번 행동할 수 있어요.",
                "미니게임을 잘할수록 스탯이 더 많이 올라요.",
                "지치면 쉬어야 해요. 고등학교를 마치면 대학이 정해져요!",
            ])
        else:
            self.hud.say(f"{self.state.name}, 다시 만나서 반가워요!")

    def _build_world(self) -> None:
        s = self.state
        self.world = build_scene(s)
        self.player = Person(s.stage.key, look=self.db.get_look(), position=self.world.spawn)
        self.sound.music_to(STAGE_MUSIC.get(s.stage.key, "bgm_day"))
        self.player.rotation_y = 180
        light = "오후" if s.university else s.slot
        self._apply_lighting(light, instant=True)
        camera.position = self.player.position + self.world.cam_offset
        aim_camera(self.player.position + Vec3(0, 1, 0))
        self.hud.refresh(s, self.world.place)

    def _apply_lighting(self, slot: str, instant: bool = False) -> None:
        """시간대 조명: 해 방향, 햇빛·주변광·하늘 색. instant가 아니면 update에서 서서히 바뀐다."""
        self.light_target = LIGHTING[slot]
        if instant:
            sun_dir, sun_c, amb_c, sky_c = self.light_target
            self.sun.color, self.ambient.color, self.sky.color = sun_c, amb_c, sky_c
            self.sun_dir = Vec3(sun_dir)
            self._settle_sun()
        else:
            self.sun_moving = True

    def _settle_sun(self) -> None:
        point_sun(self.sun, self.sun_dir)
        if self.world:
            self.sun.update_bounds(self.world.root)     # 그림자 범위를 새 방향에 맞춘다
        self.sun_moving = False

    # =============== 매 프레임 ===============
    def update(self) -> None:
        real_dt = min(time.dt, 0.25)        # 미니게임·소리: 실제 시간 (멈춤 직후 큰 값만 자른다)
        dt = min(time.dt, 0.05)             # 이동·카메라: 프레임이 느려도 벽을 뚫지 않게
        self.sound.update(real_dt)
        sun_dir, sun_c, amb_c, sky_c = self.light_target
        k = min(1, real_dt * 2)
        self.sun.color = lerp(self.sun.color, sun_c, k)
        self.ambient.color = lerp(self.ambient.color, amb_c, k)
        self.sky.color = lerp(self.sky.color, sky_c, k)
        if self.sun_moving:
            self.sun_dir = lerp(self.sun_dir, Vec3(sun_dir), k)
            if (self.sun_dir - Vec3(sun_dir)).length() < 0.01:
                self.sun_dir = Vec3(sun_dir)
                self._settle_sun()
            else:
                point_sun(self.sun, self.sun_dir)

        if self.world:
            for w in self.world.wanderers:
                w.update(dt)
            for idler in self.world.idlers:
                idler.animate_walk(dt, False)

        if self.mode == "title":
            self.title_angle += dt * 6
            a = math.radians(self.title_angle)
            camera.position = Vec3(math.sin(a) * 24, 16, -math.cos(a) * 24 - 4)
            aim_camera(Vec3(0, 0, -4))
        elif self.mode == "select":
            camera.position = self.SELECT_SPOT + Vec3(0, 1.9, -6.5)
            aim_camera(self.SELECT_SPOT + Vec3(0, 0.75, 0))
            for p in self.select_people:
                p.animate_walk(dt, False)
        elif self.mode == "minigame" and self.minigame:
            self.minigame.update_game(real_dt)
        elif self.mode == "play":
            self._move(dt)
            self._update_station()

        if self.player and self.world:
            target = self.player.position + self.world.cam_offset
            camera.position = lerp(camera.position, target, min(1, dt * 5))
            aim_camera(camera.position - self.world.cam_offset + Vec3(0, 1, 0))
        self._poll_grades()

    def _move(self, dt: float) -> None:
        d = Vec3(
            (held_keys["d"] or held_keys["right arrow"]) - (held_keys["a"] or held_keys["left arrow"]), 0,
            (held_keys["w"] or held_keys["up arrow"]) - (held_keys["s"] or held_keys["down arrow"]),
        )
        moving = d.length() > 0
        running = moving and bool(held_keys["shift"])
        if moving:
            d = d.normalized()
            speed = PLAYER_SPEED * (0.75 if self.state.stage.key == "baby" else 1.0)
            step = d * speed * dt * (RUN_MULTIPLIER if running else 1.0)
            self.step_timer -= dt * (RUN_MULTIPLIER if running else 1.0)
            if self.step_timer <= 0:
                self.step_timer = STEP_INTERVAL
                self.sound.play("step")
            p = self.player.position
            if not self.world.blocked(p.x + step.x, p.z):
                p.x += step.x
            if not self.world.blocked(p.x, p.z + step.z):
                p.z += step.z
            self.player.position = p
            self.player.face(d)
        self.player.animate_walk(dt, moving, running)

    def _update_station(self) -> None:
        near = None
        best = 1e9
        for st in self.world.stations:
            dist = distance_xz(self.player.position, st.pos)
            if dist <= st.reach and dist < best:
                near, best = st, dist
        self.near = near
        if near is None:
            self.hud.set_prompt(None)
            self.marker.enabled = False
            return
        self.marker.enabled = True
        self.marker.position = Vec3(near.pos.x, 0.03, near.pos.z)
        self.marker_t += time.dt
        self.marker.scale = near.reach * 1.1 * (1 + math.sin(self.marker_t * 5) * 0.06)
        if near.key == "grades":
            self.hud.set_prompt("[Space] 성적 관리 창 열기")
            return
        action = self._action(near.key)
        if action is None:
            self.near = None
            self.hud.set_prompt(None)
            self.marker.enabled = False
            return
        effect = "피로 회복" if action.stat is None else f"{STAT_NAMES[action.stat]}↑ 피로+{action.fatigue}"
        self.hud.set_prompt(f"[Space] {action.name}  ·  {effect}")

    # =============== 입력 ===============
    def input(self, key: str) -> None:
        if key == "m":
            muted = self.sound.toggle_mute()
            self.toasts.show("소리 끔" if muted else "소리 켬", "M 키로 다시 바꿀 수 있어요", color.rgb32(150, 190, 250), 1.4)
            return
        if self.mode in ("title", "menu"):
            self._menu_input(key)
        elif self.mode == "select":
            self._select_input(key)
        elif self.mode == "play":
            if key in ("space", "enter"):
                self.interact()
            elif key == "escape":
                self.open_pause_menu()
            elif key == "tab":
                self.show_diary()
        elif self.mode == "minigame" and self.minigame:
            mapping = {"space": "space", "enter": "space", "left arrow": "left", "a": "left",
                       "right arrow": "right", "d": "right", "1": "1", "2": "2", "3": "3"}
            if key in mapping:
                self.minigame.press(mapping[key])
        elif self.mode == "card" and key in ("space", "enter", "escape"):
            self._close_card()
        elif self.mode == "collection" and key in ("space", "enter", "escape"):
            self._close_collection()

    # =============== 행동 ===============
    def _action(self, key: str):
        return next((a for a in self.state.stage.actions if a.key == key), None)

    def interact(self) -> None:
        st = self.near
        if st is not None and (self.world is None or st not in self.world.stations):
            st = self.near = None           # 이전 장면의 장소
        if st is None:
            self.hud.say("빛나는 장소 가까이 가서 Space를 눌러 보세요.")
            return
        if st.key == "grades":
            self._open_grades()
            return
        action = self._action(st.key)
        if action is None:                  # 지금 단계에 없는 행동
            self.near = None
            return
        game = make_minigame(st.key)
        self.player.act()
        if game is None:        # 휴식은 바로
            self.sound.play("sleep")
            self._perform(st.key, "GOOD")
            return
        self.mode = "minigame"
        self.hud.set_prompt(None)
        self.sound.play("ui_ok")
        self.sound.music_to("bgm_minigame")
        self.minigame = MinigameView(game, f"{action.name} · {self.state.slot}",
                                     lambda grade, key=st.key: self._after_minigame(key, grade), self.sound.play)

    def _after_minigame(self, key: str, grade: str) -> None:
        self.minigame = None
        self.mode = "play"
        self.sound.music_to(STAGE_MUSIC.get(self.state.stage.key, "bgm_day"))
        self._perform(key, grade)

    def _perform(self, key: str, grade: str) -> None:
        level_before = self.state.level
        slot_before = self.state.slot
        outcome: PlayOutcome = self.db.perform_action(key, grade)
        r = outcome.result
        self.state = r.state
        self.hud.refresh(self.state, self.world.place)
        self.hud.say(r.message)

        head = self.player.position + Vec3(0, self.player.height + 0.4, 0)
        for i, (stat, value) in enumerate((k, v) for k, v in r.gains.items() if k != "fatigue" and v):
            float_text(f"{STAT_NAMES[stat]} +{value}", head + Vec3(0, i * 0.45, 0), STAT_COLORS[stat], 1.1)
        fatigue = r.gains.get("fatigue", 0)
        if fatigue:
            float_text(f"피로 {fatigue:+d}", head + Vec3(1.2, 0, 0), color.rgb32(236, 112, 96), 0.9)
        float_text(f"+{r.xp_gained} XP", head + Vec3(-1.2, 0, 0), GOLD, 0.9)
        self.sound.play("xp")
        if r.grade in ("PERFECT", "GREAT"):
            self.player.cheer()
        if r.exhausted:
            self.sound.play("exhausted")
            self.toasts.show("너무 지쳤어요!", "집이나 침대에서 쉬어야 성장할 수 있어요", color.rgb32(236, 112, 96))

        for a in outcome.achievements:
            self.toasts.show(f"업적 달성!  {a.title}", a.description)
        if outcome.achievements:
            self.sound.jingle("jingle_achievement")
        if self.state.level > level_before and not r.stage_changed:
            self.sound.jingle("jingle_levelup")
            self.toasts.show(f"LEVEL UP!  Lv.{self.state.level}", f"{self.state.age}살이 되었어요", XP_COLOR)

        if r.admitted:
            self.sound.jingle("jingle_ending")
            s = self.state
            self.queue_card("합격 통지서", [f"축하합니다, {s.name}!", f"{s.university} {s.major}",
                                        "에 합격했습니다!"], big=True)
            e = outcome.ending
            count = len(self.db.unlocked_endings())
            self.queue_card(f"ENDING · {e.title}", [e.description, "",
                                                     ("새로운 엔딩 발견!  " if outcome.new_ending else "") +
                                                     f"엔딩 도감 {count}/{len(ENDINGS)}",
                                                     "이제 캠퍼스 컴퓨터에서 실제 성적을 입력하며 성장해요."],
                            accent=color.rgb32(200, 110, 230), big=True, on_close=self._rebuild_world)
        elif r.stage_changed:
            self.sound.jingle("jingle_stage")
            st = r.stage_changed
            names = " · ".join(a.name for a in st.actions if a.stat)
            on_close = self._rebuild_world
            if r.new_day:       # 저녁 행동으로 성장했으면, 카드를 닫은 뒤 밤을 보내고 다음 날 아침에 새 장소
                on_close = self._night_then_rebuild
            self.queue_card(f"{st.name}이(가) 되었어요!", [
                f"{self.state.name}, {self.state.age}살",
                f"새로운 하루: {names}",
            ], big=True, on_close=on_close)
        elif r.new_day:
            self._night(slot_before)
        else:
            self._apply_lighting(self.state.slot)

    def _night(self, _slot_before: str) -> None:
        self.mode = "busy"
        self.sound.jingle("jingle_night")
        self.fade_text.text = f"{self.state.day}일차 아침"
        self._fade(lambda: self._apply_lighting("아침", instant=True), hold=0.9)

    def _rebuild_world(self) -> None:
        def swap():
            self._clear_world()
            self._build_world()
        self._fade(swap)

    def _night_then_rebuild(self) -> None:
        self.sound.jingle("jingle_night")
        self.fade_text.text = f"{self.state.day}일차 아침"

        def swap():
            self._clear_world()
            self._build_world()         # 새 장면은 현재 시간대(아침) 조명으로 만들어진다
        self._fade(swap, hold=0.9)

    # =============== 카드 / 일기 / 메뉴 ===============
    def queue_card(self, title, lines, accent=GOLD, big=False, on_close=None) -> None:
        self.cards.append((title, lines, accent, big, on_close))
        if self.card is None:
            self._next_card()

    def _next_card(self) -> None:
        if not self.cards:
            self.card = None
            if self.mode == "card":
                self.mode = "play"
            return
        title, lines, accent, big, on_close = self.cards.popleft()
        self.card = Card(title, [clean(l) for l in lines], accent=accent, big=big)
        self.card.on_close = on_close
        self.sound.play("card")
        self.mode = "card"
        self.hud.set_prompt(None)

    def _close_card(self) -> None:
        card = self.card
        on_close = getattr(card, "on_close", None)
        purge(card)
        self.card = None
        if on_close:
            self.mode = "play"
            on_close()
            if self.cards:
                invoke(self._next_card, delay=0.8)
            return
        self._next_card()

    def show_diary(self) -> None:
        lines = [f"[{t}턴] {clean(x)}" for t, x in self.db.list_diary(11)]
        self.queue_card("성장 일기", lines or ["아직 기록이 없어요."])

    def open_pause_menu(self) -> None:
        root = Entity(parent=camera.ui, z=-12)
        Entity(parent=root, model="quad", color=color.rgba32(10, 8, 20, 150), scale=(4, 2))
        panel(root, scale=(0.5, 0.48), color=color.rgba32(255, 252, 246, 245), z=-0.01)
        label("메뉴", root, position=(0, 0.18), origin=(0, 0), scale=2, color=GOLD, z=-0.02)
        self._open_menu(root, [("계속하기", self._close_menu), ("성장 일기", self._menu_diary),
                               ("엔딩 · 업적 도감", self.show_collection), ("타이틀로", self._to_title)], top=0.08)
        self.mode = "menu"

    def _menu_diary(self) -> None:
        self._close_menu()
        self.show_diary()

    def _to_title(self) -> None:
        self._close_menu()
        self._close_grade_window()
        self._fade(self.show_title)

    def _open_menu(self, root: Entity, items, top: float) -> None:
        self.menu_root = root
        self.menu_items = []
        self.menu_index = 0
        for i, (text, action) in enumerate(items):
            y = top - i * 0.075
            bg = panel(root, scale=(0.42, 0.062), position=(0, y), color=color.rgb32(238, 234, 246), z=-0.02)
            t = label(text, root, position=(0, y), origin=(0, 0), scale=1.3, z=-0.03)
            self.menu_items.append((bg, t, action))
        self._highlight_menu()

    def _highlight_menu(self) -> None:
        for i, (bg, t, _) in enumerate(self.menu_items):
            on = i == self.menu_index
            bg.color = GOLD if on else color.rgb32(238, 234, 246)
            t.color = color.white if on else INK

    def _menu_input(self, key: str) -> None:
        if not self.menu_items:
            return
        if key in ("up arrow", "w"):
            self.menu_index = (self.menu_index - 1) % len(self.menu_items)
            self.sound.play("ui_move")
            self._highlight_menu()
        elif key in ("down arrow", "s"):
            self.menu_index = (self.menu_index + 1) % len(self.menu_items)
            self.sound.play("ui_move")
            self._highlight_menu()
        elif key in ("space", "enter"):
            self.sound.play("ui_ok")
            self.menu_items[self.menu_index][2]()
        elif key == "escape" and self.mode == "menu":
            self.sound.play("ui_back")
            self._close_menu()

    def _close_menu(self) -> None:
        if self.mode == "menu" and self.menu_root:
            purge(self.menu_root)
        self.menu_root = None
        self.menu_items = []
        if self.mode == "menu":
            self.mode = "play"

    # =============== 도감 ===============
    def show_collection(self) -> None:
        if self.mode == "menu":
            self._close_menu()
        if self.title_root:
            self.title_root.enabled = False
        root = Entity(parent=camera.ui, z=-14)
        self.collection_root = root
        Entity(parent=root, model="quad", color=color.rgba32(10, 8, 20, 170), scale=(4, 2))
        panel(root, scale=(1.5, 0.86), color=color.rgba32(255, 252, 246, 250), z=-0.01)
        endings = self.db.unlocked_endings()
        label(f"엔딩 도감  {len(endings)}/{len(ENDINGS)}", root, position=(-0.7, 0.38), scale=1.6, color=GOLD,
              z=-0.02)
        for i, e in enumerate(ENDINGS):
            x = -0.53 + (i % 4) * 0.355
            y = 0.24 - (i // 4) * 0.17
            got = endings.get(e.key)
            panel(root, scale=(0.33, 0.15), position=(x, y),
                  color=color.rgb32(255, 236, 190) if got else color.rgb32(228, 224, 234), z=-0.02)
            label(e.title if got else "???", root, position=(x, y + 0.035), origin=(0, 0), scale=1.15, z=-0.03,
                  color=INK if got else color.rgb32(150, 144, 170))
            sub = f"{got['name']} · {clean(got['university'])}" if got else "아직 보지 못한 엔딩"
            label(sub, root, position=(x, y - 0.025), origin=(0, 0), scale=0.8, z=-0.03,
                  color=color.rgb32(120, 114, 140))
        unlocked = self.db.unlocked_achievements()
        label(f"업적  {len(unlocked)}/{len(ACHIEVEMENTS)}", root, position=(-0.7, -0.03), scale=1.6, color=GOLD,
              z=-0.02)
        for i, a in enumerate(ACHIEVEMENTS):
            x = -0.68 + (i % 3) * 0.48
            y = -0.12 - (i // 3) * 0.065
            got = a.key in unlocked
            Entity(parent=root, model="circle", scale=0.025, position=(x, y, -0.03),
                   color=GOLD if got else color.rgb32(210, 206, 220))
            label(f"{a.title}  -  {a.description}" if got else f"???  -  {a.description}", root,
                  position=(x + 0.025, y + 0.012), scale=0.9, z=-0.03,
                  color=INK if got else color.rgb32(160, 154, 180))
        label("Space / Esc 닫기", root, position=(0, -0.4), origin=(0, 0), scale=0.9,
              color=color.rgb32(140, 134, 160), z=-0.02)
        self.mode = "collection"

    def _close_collection(self) -> None:
        purge(self.collection_root)
        self.collection_root = None
        if self.title_root:
            self.title_root.enabled = True
            self.mode = "title"
        else:
            self.mode = "play"

    # =============== 성적 관리 창 ===============
    def _open_grades(self) -> None:
        if self.grade_proc is not None and self.grade_proc.poll() is None:
            self.hud.say("성적 관리 창이 이미 열려 있어요.")
            return
        self.grade_level = self.state.level
        self.grade_achievements = set(self.db.unlocked_achievements())
        self.grade_next_poll = clock.monotonic() + 1.0
        self.grade_proc = self.launch_grades(self.db.path)
        self.sound.play("computer")
        self.hud.say("성적 관리 창을 열었어요. 성적을 처음 입력할 때마다 +20 XP!")

    def _poll_grades(self, now: float | None = None) -> None:
        """성적 창이 열려 있으면 1초마다(실제 시간) DB를 다시 읽어 XP·레벨·업적을 반영한다."""
        if self.grade_proc is None:
            return
        now = clock.monotonic() if now is None else now
        closed = self.grade_proc.poll() is not None
        if not closed and now < self.grade_next_poll:
            return
        self.grade_next_poll = now + 1.0
        self.state = self.db.get_character()
        if self.world:
            self.hud.refresh(self.state, self.world.place)
        self.db.sync_achievements()
        # 성적 창이 먼저 업적을 저장했을 수 있으므로, 열기 전과 비교해서 새 업적을 알린다
        unlocked = set(self.db.unlocked_achievements())
        new = [a for a in ACHIEVEMENTS if a.key in unlocked - self.grade_achievements]
        self.grade_achievements = unlocked
        for a in new:
            self.toasts.show(f"업적 달성!  {a.title}", a.description)
        if new:
            self.sound.jingle("jingle_achievement")
        if self.state.level > self.grade_level:
            self.sound.jingle("jingle_levelup")
            self.toasts.show(f"LEVEL UP!  Lv.{self.state.level}", clean(self.hud.stage.text), XP_COLOR)
            self.grade_level = self.state.level
        if closed:
            self.grade_proc = None
            self.hud.say("성적 관리 창을 닫았어요.")

    # =============== 화면 전환 ===============
    def _fade(self, at_dark: Callable[[], None], hold: float = 0.15) -> None:
        self.mode = "busy"
        self.fader.animate_color(color.rgba32(12, 10, 24, 255), duration=0.35, curve=curve.linear)
        self.fade_text.color = color.rgba32(255, 255, 255, 0)
        if self.fade_text.text:
            self.fade_text.animate_color(color.white, duration=0.35, delay=0.2)

        def dark():
            at_dark()

            def back():
                self.fader.animate_color(color.rgba32(12, 10, 24, 0), duration=0.45, curve=curve.linear)
                self.fade_text.animate_color(color.rgba32(255, 255, 255, 0), duration=0.3)
                invoke(done, delay=0.45)

            invoke(back, delay=hold)

        def done():
            self.fade_text.text = ""
            if self.mode == "busy":
                self.mode = "card" if self.card else "title" if self.title_root else "play"
                if self.mode == "play" and self.world and self.player:
                    self._update_station()

        invoke(dark, delay=0.38)


XP_COLOR = color.rgb32(88, 196, 112)


def setup_app() -> Ursina:
    app = Ursina(title="LIFE RPG", size=(1280, 720), development_mode=False, borderless=False, vsync=True)
    application.asset_folder = ASSETS
    Entity.default_shader = lit_with_shadows_shader
    Text.default_font = "fonts/Jua-Regular.ttf"
    window.color = color.rgb32(180, 210, 240)
    window.icon = Filename.fromOsSpecific(str(ASSETS / "icon.ico")).getFullpath()   # 창·작업 표시줄 아이콘
    for name in ("fps_counter", "exit_button", "entity_counter", "collider_counter", "cog_button"):
        widget = getattr(window, name, None)
        if widget is not None:
            widget.enabled = False
    return app


def run(db: Database) -> None:
    app = setup_app()
    game = Game(db)
    smoke = os.environ.get("LIFE_RPG_SMOKE_SHOT")
    if smoke:       # 설치본 자동 점검: 잠시 뒤 화면을 저장하고 끝낸다
        def shoot():
            application.base.win.saveScreenshot(Filename.fromOsSpecific(smoke))
            game.db.close()
            os._exit(0)
        invoke(shoot, delay=float(os.environ.get("LIFE_RPG_SMOKE_DELAY", "4")))
    app.run()
