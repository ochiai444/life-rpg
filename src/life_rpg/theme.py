"""공용 색상, 글꼴, 위젯 헬퍼 (게임 상태창 느낌의 다크 테마)."""

from __future__ import annotations

import tkinter as tk
from tkinter import ttk

BG = "#1b1d2b"
PANEL = "#262a3d"
FG = "#e8e6f0"
MUTED = "#9a98b0"
GOLD = "#f2c14e"
XP_GREEN = "#5ad17a"
FATIGUE_RED = "#e07a5f"
ACCENT = "#7b6cf6"
DANGER = "#c0504d"
NEUTRAL = "#4a4e69"
FONT = ("맑은 고딕", 10)
FONT_BOLD = ("맑은 고딕", 10, "bold")
FONT_BIG = ("맑은 고딕", 12, "bold")
FONT_TITLE = ("맑은 고딕", 16, "bold")


def setup_style(root: tk.Misc) -> None:
    style = ttk.Style(root)
    style.theme_use("clam")
    style.configure("Treeview", background=PANEL, fieldbackground=PANEL, foreground=FG,
                    font=FONT, rowheight=26, borderwidth=0)
    style.configure("Treeview.Heading", background=BG, foreground=GOLD, font=FONT_BOLD,
                    relief="flat")
    style.map("Treeview", background=[("selected", ACCENT)], foreground=[("selected", "white")])
    for name, color in (("XP", XP_GREEN), ("Fatigue", FATIGUE_RED)):
        style.configure(f"{name}.Horizontal.TProgressbar", troughcolor=BG, background=color,
                        bordercolor=GOLD, lightcolor=color, darkcolor=color, thickness=18)


def panel(parent: tk.Misc, title: str) -> tk.Frame:
    frame = tk.Frame(parent, bg=PANEL, highlightbackground=GOLD, highlightthickness=1)
    tk.Label(frame, text=title, bg=PANEL, fg=GOLD, font=FONT_BOLD, anchor="w").pack(
        fill="x", padx=10, pady=(8, 4))
    return frame


def entry(parent: tk.Misc, label: str, row: int, col: int, width: int) -> tk.Entry:
    tk.Label(parent, text=label, bg=PANEL, fg=MUTED, font=FONT).grid(
        row=row, column=col, sticky="w", padx=(0, 4), pady=2)
    widget = tk.Entry(parent, width=width, bg=BG, fg=FG, insertbackground=FG, font=FONT,
                      relief="flat", highlightthickness=1, highlightbackground=MUTED,
                      highlightcolor=GOLD)
    widget.grid(row=row, column=col + 1, sticky="we", padx=(0, 10), pady=2)
    return widget


def button(parent: tk.Misc, text: str, command, color: str = ACCENT, **kwargs) -> tk.Button:
    return tk.Button(parent, text=text, command=command, bg=color, fg="white", font=FONT_BOLD,
                     relief="flat", activebackground=GOLD, activeforeground=BG, padx=10,
                     cursor="hand2", **kwargs)


def set_entry(widget: tk.Entry, text: str) -> None:
    widget.delete(0, "end")
    widget.insert(0, text)
