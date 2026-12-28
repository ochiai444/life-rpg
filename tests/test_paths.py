import sys
from pathlib import Path

from life_rpg import paths


def test_dev_paths_point_into_repo():
    root = Path(__file__).resolve().parents[1]
    assert paths.ASSETS == root / "assets"
    assert paths.default_db_path() == root / "data" / "life_rpg.db"
    assert paths.self_command("--grades") == [sys.executable, "-m", "life_rpg", "--grades"]


def test_installed_app_saves_to_user_folder(monkeypatch, tmp_path):
    monkeypatch.setattr(paths, "FROZEN", True)
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    assert paths.default_db_path() == tmp_path / "LIFE RPG" / "life_rpg.db"
    assert paths.self_command("--grades") == [sys.executable, "--grades"]   # exe를 그대로 다시 실행
