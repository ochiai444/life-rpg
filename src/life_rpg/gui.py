"""성적 관리 창 (Tkinter). 3D 게임의 캠퍼스 컴퓨터에서 별도 프로세스로 열린다.

    uv run life-rpg --grades
"""

from __future__ import annotations

import tkinter as tk
from tkinter import messagebox, ttk

from . import theme as t
from .db import Database
from .grade_view import GradeView
from .growth import STAT_KEYS, STAT_NAMES, stage_title
from .logic import xp_progress


class App(tk.Tk):
    def __init__(self, db: Database) -> None:
        super().__init__()
        self.db = db
        self.title("LIFE RPG · 성적 관리")
        self.geometry("1180x700")
        self.minsize(1000, 620)
        self.configure(bg=t.BG)
        t.setup_style(self)

        self.status = tk.StringVar(value="과목을 등록하고 평가 항목에 성적을 입력해 경험치를 얻으세요!")
        tk.Label(self, textvariable=self.status, bg=t.PANEL, fg=t.MUTED, font=t.FONT, anchor="w",
                 padx=10, pady=4).pack(fill="x", side="bottom")
        self._build_character_panel()
        body = tk.Frame(self, bg=t.BG)
        body.pack(fill="both", expand=True, padx=12, pady=(0, 8))

        self.refresh_character()
        if self.db.get_character().university is None:
            tk.Label(body, text="아직 대학생이 아니에요.\n게임에서 고등학교를 마치고 대학에 합격하면 성적을 관리할 수 있어요.",
                     bg=t.BG, fg=t.FG, font=t.FONT_BIG).pack(expand=True)
            return
        GradeView(body, self).pack(fill="both", expand=True)

    def _build_character_panel(self) -> None:
        frame = tk.Frame(self, bg=t.PANEL, highlightbackground=t.GOLD, highlightthickness=2)
        frame.pack(fill="x", padx=12, pady=12)
        left = tk.Frame(frame, bg=t.PANEL)
        left.pack(side="left", padx=14, pady=8)
        self.level_label = tk.Label(left, bg=t.PANEL, fg=t.GOLD, font=t.FONT_TITLE, anchor="w")
        self.level_label.pack(fill="x")
        self.stage_label = tk.Label(left, bg=t.PANEL, fg=t.FG, font=t.FONT_BIG, anchor="w")
        self.stage_label.pack(fill="x")

        right = tk.Frame(frame, bg=t.PANEL)
        right.pack(side="left", fill="x", expand=True, padx=(10, 14))
        self.xp_bar = ttk.Progressbar(right, style="XP.Horizontal.TProgressbar", maximum=100)
        self.xp_bar.pack(fill="x", pady=(10, 2))
        self.xp_label = tk.Label(right, bg=t.PANEL, fg=t.FG, font=t.FONT, anchor="w")
        self.xp_label.pack(fill="x")
        self.stats_label = tk.Label(right, bg=t.PANEL, fg=t.GOLD, font=t.FONT_BOLD, anchor="w")
        self.stats_label.pack(fill="x", pady=(2, 6))

    def refresh_character(self) -> None:
        state = self.db.get_character()
        current, needed = xp_progress(state.xp)
        self.level_label.config(text=f"Lv. {state.level}  {state.name}")
        self.stage_label.config(text=stage_title(state))
        self.xp_bar.config(maximum=needed, value=current)
        self.xp_label.config(
            text=f"EXP {current} / {needed}   (누적 {state.xp} XP · 성적을 처음 입력할 때마다 +20 XP)")
        stats = "   ".join(f"{STAT_NAMES[k]} {state.stats[k]}" for k in STAT_KEYS)
        self.stats_label.config(text=stats)

    def on_progress(self, level_before: int) -> None:
        """성적 입력으로 XP가 바뀐 뒤 호출된다."""
        state = self.db.get_character()
        self.db.sync_achievements()
        if state.level > level_before:
            messagebox.showinfo("LEVEL UP!", f"레벨이 올랐습니다!\nLv. {level_before} → Lv. {state.level}"
                                f"\n{stage_title(state)}")
        self.refresh_character()
