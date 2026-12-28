"""파일 위치.

- 개발 중 (uv run): 에셋은 저장소의 assets/, 저장 파일은 data/life_rpg.db
- 설치한 앱 (PyInstaller로 묶은 exe): 에셋은 exe와 함께 묶인 폴더,
  저장 파일은 사용자 폴더 %LOCALAPPDATA%\\LIFE RPG\\life_rpg.db (설치 폴더는 쓰기 못 할 수 있다)
"""

from __future__ import annotations

import os
import sys
from pathlib import Path

APP_NAME = "LIFE RPG"
FROZEN = bool(getattr(sys, "frozen", False))

if FROZEN:
    ROOT = Path(getattr(sys, "_MEIPASS", Path(sys.executable).parent))
else:
    ROOT = Path(__file__).resolve().parents[2]      # 저장소 맨 위

ASSETS = ROOT / "assets"


def data_dir() -> Path:
    if not FROZEN:
        return ROOT / "data"
    base = os.environ.get("LOCALAPPDATA") or os.environ.get("XDG_DATA_HOME") or str(Path.home())
    return Path(base) / APP_NAME


def default_db_path() -> Path:
    return data_dir() / "life_rpg.db"


def self_command(*args: str) -> list[str]:
    """이 프로그램을 다시 실행하는 명령 (성적 관리 창을 따로 띄울 때)."""
    if FROZEN:
        return [sys.executable, *args]
    return [sys.executable, "-m", "life_rpg", *args]
