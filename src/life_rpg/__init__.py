"""LIFE RPG · 3D 성장 시뮬레이션 & 성적 관리."""

import sys


def main() -> None:
    """기본: 3D 게임 (Ursina).
    --grades: 성적 관리 창 (Tkinter). 게임 안 캠퍼스 컴퓨터가 이 창을 연다.
    """
    from .db import Database

    db = Database()
    try:
        if "--grades" in sys.argv[1:] or "--classic" in sys.argv[1:]:
            from .gui import App
            App(db).mainloop()
        else:
            from .game.app import run
            run(db)
    finally:
        db.close()
