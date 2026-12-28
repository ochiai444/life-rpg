"""화면 UI: 상태창, 스탯 바, 안내 문구, 알림(토스트), 카드 팝업, 떠오르는 글자."""

from __future__ import annotations

import re

from ursina import Entity, Quad, Text, Vec3, camera, color, curve, destroy, invoke, scene

from ..growth import FATIGUE_MAX, STAT_KEYS, STAT_NAMES, TIRED_FATIGUE, CharacterState, goal_text, stage_title
from ..logic import xp_progress
from .util import purge

INK = color.rgb32(36, 32, 52)
PANEL = color.rgba32(255, 252, 246, 235)
GOLD = color.rgb32(242, 176, 52)
XP_GREEN = color.rgb32(88, 196, 112)
FATIGUE_RED = color.rgb32(236, 112, 96)
STAT_COLORS = {"intel": color.rgb32(96, 150, 250), "strength": color.rgb32(250, 120, 90),
               "sense": color.rgb32(200, 110, 230), "social": color.rgb32(250, 190, 60)}
SLOT_COLORS = {"아침": color.rgb32(255, 196, 120), "오후": color.rgb32(120, 190, 255),
               "저녁": color.rgb32(250, 120, 110)}

_EMOJI = re.compile("[\u2600-\u2604\u2607-\u27bf\ufe0f\u200d\U0001F000-\U0001FAFF]")
# Jua 글꼴에 없는 기호를 비슷한 글자로 바꾼다
_GLYPHS = str.maketrans({"·": "|", "↑": "+", "↓": "-", "←": "<", "→": ">", "…": "...", "‘": "'", "’": "'",
                         "•": "-", "♪": "~"})


def clean(text: str) -> str:
    """글꼴에 없는 이모지·기호를 정리한다 (연속 공백은 그대로 둔다)."""
    return _EMOJI.sub("", text).translate(_GLYPHS).strip()


def panel(parent=camera.ui, **kwargs) -> Entity:
    scale = kwargs.pop("scale")
    return Entity(parent=parent, model=Quad(radius=0.02, aspect=scale[0] / scale[1]), color=kwargs.pop("color", PANEL),
                  scale=scale, **kwargs)


def label(text: str, parent=camera.ui, **kwargs) -> Text:
    """글자 라벨. 사용자 이름 같은 문자열의 '<...>'를 Ursina 태그로 해석하지 않는다."""
    kwargs.setdefault("color", INK)
    kwargs.setdefault("use_tags", False)
    return Text(clean(text), parent=parent, **kwargs)


class Bar(Entity):
    def __init__(self, width: float, height: float, fill_color, **kwargs) -> None:
        super().__init__(parent=kwargs.pop("parent", camera.ui), **kwargs)
        self.width = width
        Entity(parent=self, model=Quad(radius=0.5, aspect=width / height), color=color.rgba32(0, 0, 0, 40),
               scale=(width, height), origin=(-0.5, 0))
        self.fill = Entity(parent=self, model=Quad(radius=0.5, aspect=width / height), color=fill_color,
                           scale=(width, height), origin=(-0.5, 0), z=-0.01)
        self.value = 0.0

    def set(self, value: float, maximum: float) -> None:
        ratio = 0 if maximum <= 0 else max(0.0, min(1.0, value / maximum))
        self.value = ratio
        self.fill.scale_x = max(0.0001, self.width * ratio)
        self.fill.visible = ratio > 0


class HUD(Entity):
    def __init__(self) -> None:
        super().__init__(parent=camera.ui)
        left, top = -0.86, 0.48
        # 왼쪽 위: 캐릭터
        panel(self, scale=(0.62, 0.215), position=(left + 0.31, top - 0.1075))
        self.name_text = label("", self, position=(left + 0.025, top - 0.022), scale=1.55, color=INK)
        self.level_badge = label("", self, position=(left + 0.58, top - 0.026), origin=(0.5, 0.5), scale=1.25,
                                 color=GOLD)
        self.stage = label("", self, position=(left + 0.025, top - 0.075), scale=1.0, color=INK)
        self.slot_dot = Entity(parent=self, model="circle", scale=0.026, position=(left + 0.04, top - 0.128))
        self.day = label("", self, position=(left + 0.06, top - 0.116), scale=1.0)
        self.xp = Bar(0.57, 0.022, XP_GREEN, parent=self, position=(left + 0.025, top - 0.17))
        self.xp_text = label("", self, position=(left + 0.025, top - 0.185), scale=0.8,
                             color=color.rgb32(110, 104, 130))

        # 오른쪽 위: 스탯
        right = 0.86
        panel(self, scale=(0.42, 0.265), position=(right - 0.21, top - 0.1325))
        self.stat_bars: dict[str, tuple[Bar, Text]] = {}
        for i, key in enumerate(STAT_KEYS):
            y = top - 0.032 - i * 0.043
            label(STAT_NAMES[key], self, position=(right - 0.4, y + 0.012), scale=0.95)
            bar = Bar(0.22, 0.018, STAT_COLORS[key], parent=self, position=(right - 0.3, y))
            value = label("0", self, position=(right - 0.02, y + 0.012), origin=(0.5, 0), scale=0.95)
            self.stat_bars[key] = (bar, value)
        y = top - 0.032 - 4 * 0.043
        label("피로", self, position=(right - 0.4, y + 0.012), scale=0.95, color=FATIGUE_RED)
        self.fatigue = Bar(0.22, 0.018, FATIGUE_RED, parent=self, position=(right - 0.3, y))
        self.fatigue_value = label("0", self, position=(right - 0.02, y + 0.012), origin=(0.5, 0), scale=0.95)
        self.mood = label("", self, position=(right - 0.4, y - 0.026), scale=0.8, color=color.rgb32(110, 104, 130))

        # 위 가운데: 목표
        # 왼쪽 상태창 아래: 목표
        self.goal_bg = panel(self, scale=(0.5, 0.045), position=(left + 0.25, top - 0.245),
                             color=color.rgba32(36, 32, 52, 200))
        self.goal = label("", self, position=(left + 0.012, top - 0.245), origin=(-0.5, 0), scale=0.9,
                          color=color.rgb32(255, 236, 180))

        # 아래: 안내 문구와 메시지
        self.prompt_bg = panel(self, scale=(0.7, 0.07), position=(0, -0.33), color=color.rgba32(36, 32, 52, 225))
        self.prompt = label("", self, position=(0, -0.33), origin=(0, 0), scale=1.25, color=color.white)
        self.message_bg = panel(self, scale=(0.6, 0.05), position=(-0.56, -0.44), color=color.rgba32(36, 32, 52, 200))
        self.message = label("", self, position=(-0.845, -0.44), origin=(-0.5, 0), scale=1.0, color=color.white)
        self.message_bg.visible = False         # 첫 메시지 전에는 빈 막대를 보이지 않는다
        self.keys = label("이동 WASD/방향키   달리기 Shift   행동 Space   일기 Tab   메뉴 Esc   소리 M", self, position=(0.86, -0.465),
                          origin=(0.5, 0), scale=0.8, color=color.rgba32(255, 255, 255, 200))
        self.set_prompt(None)

    def refresh(self, s: CharacterState, place: str) -> None:
        self.name_text.text = s.name
        self.level_badge.text = f"Lv.{s.level}"
        where = "" if s.university else f" · {place}"
        self.stage.text = clean(stage_title(s) + where + f" · {s.age}살")
        if s.university:
            self.day.text = "캠퍼스 생활 중"
            self.slot_dot.color = SLOT_COLORS["오후"]
        else:
            self.day.text = f"{s.day}일차 {s.slot}"
            self.slot_dot.color = SLOT_COLORS[s.slot]
        current, needed = xp_progress(s.xp)
        self.xp.set(current, needed)
        self.xp_text.text = f"EXP {current}/{needed}  (누적 {s.xp})"
        top = max(120, max(s.stats.values()) + 20)
        for key, (bar, value) in self.stat_bars.items():
            bar.set(s.stats[key], top)
            value.text = str(s.stats[key])
        self.fatigue.set(s.fatigue, FATIGUE_MAX)
        self.fatigue_value.text = str(s.fatigue)
        self.mood.text = ("탈진! 쉬어야 해요" if s.fatigue >= FATIGUE_MAX
                          else "지쳤어요 · 효율 감소" if s.fatigue >= TIRED_FATIGUE else "컨디션 좋음")
        self.goal.text = clean(goal_text(s))
        width = len(self.goal.text) * 0.0165 + 0.03
        self.goal_bg.scale_x = width
        self.goal_bg.x = -0.86 + width / 2

    def set_prompt(self, text: str | None) -> None:
        self.prompt.text = clean(text or "")
        self.prompt_bg.visible = bool(text)
        if text:
            self.prompt_bg.scale_x = max(0.4, len(self.prompt.text) * 0.0215 + 0.08)

    def say(self, text: str) -> None:
        self.message.text = clean(text)
        width = len(self.message.text) * 0.0185 + 0.05
        self.message_bg.scale_x = width
        self.message_bg.x = -0.86 + width / 2
        self.message_bg.visible = bool(self.message.text)


class Toasts:
    """위에서 내려오는 알림 (업적, 레벨업 등)."""

    def __init__(self) -> None:
        self.active: list[Entity] = []

    def show(self, title: str, body: str = "", accent=GOLD, duration: float = 2.8) -> None:
        y = 0.18 - len(self.active) * 0.095
        root = Entity(parent=camera.ui, position=(1.2, y), z=-5)
        panel(root, scale=(0.62, 0.085), color=color.rgba32(36, 32, 52, 235))
        Entity(parent=root, model=Quad(radius=0.5), color=accent, scale=(0.012, 0.06), x=-0.29, z=-0.01)
        label(title, root, position=(-0.265, 0.02), scale=1.15, color=accent)
        label(body, root, position=(-0.265, -0.014), scale=0.9, color=color.white)
        root.animate_x(0.55, duration=0.35, curve=curve.out_back)
        self.active.append(root)

        def leave():
            root.animate_x(1.3, duration=0.3, curve=curve.in_quad)
            invoke(self._remove, root, delay=0.35)
        invoke(leave, delay=duration)

    def _remove(self, root: Entity) -> None:
        if root in self.active:
            self.active.remove(root)
        purge(root)


class Card(Entity):
    """화면 가운데 큰 카드. Space로 닫는다."""

    def __init__(self, title: str, lines: list[str], hint: str = "Space 계속", accent=GOLD, big: bool = False) -> None:
        super().__init__(parent=camera.ui, z=-10)
        self.veil = Entity(parent=self, model="quad", color=color.rgba32(10, 8, 20, 160), scale=(4, 2))
        height = 0.24 + 0.05 * len(lines) + (0.08 if big else 0)
        body = panel(self, scale=(0.95, height), color=color.rgba32(255, 252, 246, 250), z=-0.01)
        Entity(parent=self, model=Quad(radius=0.02, aspect=0.95 / 0.02), color=accent,
               scale=(0.95, 0.02), y=height / 2 - 0.01, z=-0.02)
        top = height / 2 - 0.07
        label(title, self, position=(0, top), origin=(0, 0), scale=2.6 if big else 2.0, color=accent, z=-0.02)
        for i, line in enumerate(lines):
            label(line, self, position=(0, top - 0.09 - (0.04 if big else 0) - i * 0.05), origin=(0, 0),
                  scale=1.15, z=-0.02)
        label(hint, self, position=(0, -height / 2 + 0.04), origin=(0, 0), scale=0.9,
              color=color.rgb32(140, 134, 160), z=-0.02)
        body.scale *= 0.85
        body.animate_scale(Vec3(0.95, height, 1), duration=0.25, curve=curve.out_back)


def float_text(text: str, position: Vec3, col=color.white, size: float = 1.0, rise: float = 1.6,
               duration: float = 1.4) -> Text:
    """월드 공간에서 위로 떠오르며 사라지는 글자."""
    t = Text(clean(text), parent=scene, position=position, origin=(0, 0), billboard=True, color=col,
             scale=10 * size, use_tags=False)
    t.background = False
    t.animate_y(position.y + rise, duration=duration, curve=curve.out_quad)
    t.fade_out(duration=duration * 0.5, delay=duration * 0.5)
    purge(t, delay=duration + 0.05)
    return t
