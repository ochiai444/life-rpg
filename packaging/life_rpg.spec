# PyInstaller 설정: Python + Ursina/Panda3D + Tkinter + 에셋을 한 폴더(dist/LIFE RPG)로 묶는다.
# 빌드: powershell -ExecutionPolicy Bypass -File packaging\build.ps1  (설치 파일까지 만든다)
from pathlib import Path

from PyInstaller.utils.hooks import collect_all

ROOT = Path(SPECPATH).parent

datas = [(str(ROOT / "assets"), "assets")]
binaries = []
hiddenimports = ["life_rpg", "life_rpg.gui", "life_rpg.game.app"]
for package in ("ursina", "panda3d", "direct", "gltf", "simplepbr", "screeninfo"):
    d, b, h = collect_all(package)
    datas += d
    binaries += b
    hiddenimports += h

a = Analysis(
    [str(ROOT / "packaging" / "launch.py")],
    pathex=[str(ROOT / "src")],
    binaries=binaries,
    datas=datas,
    hiddenimports=hiddenimports,
    excludes=["pytest", "coverage", "_pytest", "IPython", "matplotlib", "numpy"],
    noarchive=False,
)
pyz = PYZ(a.pure)
exe = EXE(
    pyz,
    a.scripts,
    [],
    exclude_binaries=True,
    name="LIFE RPG",
    icon=str(ROOT / "packaging" / "life_rpg.ico"),
    console=False,          # 검은 콘솔 창 없이 게임 창만
    upx=False,
)
coll = COLLECT(exe, a.binaries, a.datas, strip=False, upx=False, name="LIFE RPG")
