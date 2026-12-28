"""미니게임 화면. 규칙은 minigames.py, 여기서는 그리기와 결과 연출만 한다."""

from __future__ import annotations

from typing import Callable

from ursina import Entity, Quad, Vec3, camera, color, curve, destroy, invoke

from ..minigames import MashGame, Minigame, RhythmGame, TalkGame, TimingGame
from .hud import GOLD, INK, label, panel
from .util import purge

GRADE_COLORS = {"PERFECT": GOLD, "GREAT": color.rgb32(80, 190, 110), "GOOD": color.rgb32(90, 150, 240),
                "BAD": color.rgb32(150, 144, 170)}
GRADE_TEXT = {"PERFECT": "PERFECT!", "GREAT": "GREAT!", "GOOD": "GOOD", "BAD": "BAD..."}
JUDGE_COLORS = {"PERFECT": GOLD, "GOOD": color.rgb32(90, 150, 240), "MISS": color.rgb32(220, 90, 90)}


class MinigameView(Entity):
    def __init__(self, game: Minigame, action_name: str, on_finish: Callable[[str], None],
                 sound: Callable[[str], None] = lambda name: None) -> None:
        super().__init__(parent=camera.ui, z=-8)
        self.game = game
        self.on_finish = on_finish
        self.sound = sound
        self.judged = 0             # 지금까지 판정한 횟수 (효과음용)
        self.finished = False
        Entity(parent=self, model="quad", color=color.rgba32(10, 8, 20, 150), scale=(4, 2))
        panel(self, scale=(1.0, 0.6), color=color.rgba32(255, 252, 246, 250), z=-0.01)
        label(action_name, self, position=(0, 0.25), origin=(0, 0), scale=1.0, color=color.rgb32(140, 134, 160),
              z=-0.02)
        label(game.title, self, position=(0, 0.2), origin=(0, 0), scale=2.0, color=INK, z=-0.02)
        label(game.help, self, position=(0, -0.24), origin=(0, 0), scale=1.0, color=color.rgb32(110, 104, 130),
              z=-0.02)
        self.judge = label("", self, position=(0, 0.12), origin=(0, 0), scale=1.4, z=-0.03)
        self.result = label("", self, position=(0, 0), origin=(0, 0), scale=4.0, z=-0.05)
        self.result.enabled = False
        builder = {TimingGame: self._build_timing, MashGame: self._build_mash, RhythmGame: self._build_rhythm,
                   TalkGame: self._build_talk}[type(game)]
        builder()

    # ---------------- 구성 ----------------
    def _bar_x(self, ratio: float, width: float) -> float:
        return -width / 2 + ratio * width

    def _build_timing(self) -> None:
        self.width = 0.7
        Entity(parent=self, model=Quad(radius=0.3, aspect=self.width / 0.06), color=color.rgb32(230, 226, 236),
               scale=(self.width, 0.06), z=-0.02, y=-0.02)
        self.zone = Entity(parent=self, model="quad", color=color.rgb32(140, 220, 150), z=-0.03, y=-0.02,
                           scale=(TimingGame.ZONE * self.width, 0.06))
        self.core = Entity(parent=self, model="quad", color=color.rgb32(70, 180, 100), z=-0.035, y=-0.02,
                           scale=(TimingGame.ZONE / 2 * self.width, 0.06))
        self.needle = Entity(parent=self, model="quad", color=INK, scale=(0.008, 0.1), z=-0.04, y=-0.02)
        self.rounds = label("", self, position=(0, -0.1), origin=(0, 0), scale=1.0, z=-0.02)

    def _build_mash(self) -> None:
        self.track = Entity(parent=self, model=Quad(radius=0.5, aspect=0.7 / 0.04), color=color.rgb32(230, 226, 236),
                            scale=(0.7, 0.04), y=-0.03, z=-0.02)
        self.runner = Entity(parent=self, model="circle", color=color.rgb32(250, 120, 90), scale=0.06,
                             y=-0.03, z=-0.03)
        Entity(parent=self, model="quad", color=GOLD, scale=(0.008, 0.08), x=0.35, y=-0.03, z=-0.03)
        self.arrows = {k: label(t, self, position=(x, 0.07), origin=(0, 0), scale=2.4, z=-0.02)
                       for k, t, x in (("left", "<  LEFT", -0.13), ("right", "RIGHT  >", 0.13))}
        self.timer = label("", self, position=(0, -0.12), origin=(0, 0), scale=1.1, z=-0.02)

    def _build_rhythm(self) -> None:
        self.hit_x, self.span = -0.3, 0.7
        Entity(parent=self, model=Quad(radius=0.5, aspect=0.84 / 0.08), color=color.rgb32(230, 226, 236), scale=(0.84, 0.08),
               y=-0.03, z=-0.02, x=0.05)
        Entity(parent=self, model="circle", color=color.rgb32(200, 110, 230), scale=0.09, x=self.hit_x,
               y=-0.03, z=-0.03)
        Entity(parent=self, model="circle", color=color.rgb32(255, 252, 246), scale=0.065, x=self.hit_x,
               y=-0.03, z=-0.035)
        self.note_dots = [Entity(parent=self, model="circle", color=color.rgb32(200, 110, 230), scale=0.05,
                                 y=-0.03, z=-0.04) for _ in self.game.notes]

    def _build_talk(self) -> None:
        g: TalkGame = self.game
        self.judge.text = ""
        label(g.question, self, position=(0, 0.1), origin=(0, 0), scale=1.25, z=-0.02)
        self.options = []
        for i, (text, _) in enumerate(g.answers):
            y = 0.01 - i * 0.075
            bg = panel(self, scale=(0.82, 0.06), position=(0, y), color=color.rgb32(238, 234, 246), z=-0.02)
            label(f"{i + 1}.  {text}", self, position=(-0.38, y), origin=(-0.5, 0), scale=1.1, z=-0.03)
            self.options.append(bg)

    # ---------------- 갱신 ----------------
    def update_game(self, dt: float) -> None:
        if self.finished:
            return
        g = self.game
        g.update(dt)
        if isinstance(g, TimingGame):
            self.zone.x = self.core.x = self._bar_x(g.target, self.width)
            self.needle.x = self._bar_x(g.needle, self.width)
            self.rounds.text = f"{min(g.round + 1, g.ROUNDS)} / {g.ROUNDS} 회"
            self._show_judge(g.last, g.round, "hit")
        elif isinstance(g, MashGame):
            self.runner.x = -0.35 + 0.7 * g.ratio
            for key, arrow in self.arrows.items():
                arrow.color = GOLD if (g.expect in (None, key)) else color.rgb32(200, 196, 210)
            self.timer.text = f"남은 시간 {g.remaining:.1f}초   |   {g.count}회"
        elif isinstance(g, RhythmGame):
            for dot, note, judged in zip(self.note_dots, g.notes, g.judged):
                x = self.hit_x + (note - g.time) / g.LEAD * self.span
                dot.visible = judged is None and x <= self.hit_x + self.span + 0.02
                dot.x = x
            self._show_judge(g.last, sum(j is not None for j in g.judged), "note")
        elif isinstance(g, TalkGame) and g.chosen is not None:
            best = max(range(3), key=lambda i: g.answers[i][1])
            self.options[best].color = color.rgb32(170, 230, 180)
            if g.chosen != best:
                self.options[g.chosen].color = color.rgb32(250, 190, 190)
        if g.done:
            self._finish()

    def _show_judge(self, judge: str | None, count: int, hit_sound: str) -> None:
        if judge and count > self.judged:
            self.judged = count
            self.sound("miss" if judge == "MISS" else hit_sound)
            self.judge.text = judge
            self.judge.color = JUDGE_COLORS[judge]
            self.judge.scale = 1.8
            self.judge.animate_scale(1.4, duration=0.15)

    def press(self, key: str) -> None:
        if self.finished:
            return
        g = self.game
        before = (getattr(g, "count", None), getattr(g, "chosen", None))
        g.press(key)
        if isinstance(g, MashGame) and g.count != before[0]:
            self.sound("tap")
        elif isinstance(g, TalkGame) and g.chosen is not None and before[1] is None:
            self.sound("choose")

    def _finish(self) -> None:
        self.finished = True
        grade = self.game.grade
        self.sound(f"result_{grade.lower()}")
        self.result.text = GRADE_TEXT[grade]
        self.result.color = GRADE_COLORS[grade]
        self.result.enabled = True
        self.result.scale = 6
        self.result.animate_scale(4.0, duration=0.3, curve=curve.out_back)
        delay = 1.6 if isinstance(self.game, TalkGame) else 1.1
        invoke(self._close, grade, delay=delay)

    def _close(self, grade: str) -> None:
        if self.on_finish is None:      # 이미 닫힘
            return
        callback, self.on_finish = self.on_finish, None
        purge(self)
        callback(grade)
