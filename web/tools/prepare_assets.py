"""웹 버전 에셋 준비 (한 번 실행해서 결과를 web/public/assets에 커밋한다).

- 3D 모델: 저장소 assets/models 에서 복사 + 웹 버전에서만 쓰는 KayKit 소품을 git 이력(f10099d)에서 꺼낸다 (CC0)
- 소리: assets/audio/*.wav → mp3 (모든 브라우저에서 재생, 용량 1/6)
- 글꼴: Jua TTF → WOFF2

사용 (저장소 맨 위에서): uv run --with imageio-ffmpeg --with fonttools --with brotli python web/tools/prepare_assets.py
"""
import shutil
import subprocess
from pathlib import Path

import imageio_ffmpeg
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "assets"
OUT = ROOT / "web" / "public" / "assets"

EXTRA = {   # 웹 버전에서 상점·동네를 꾸미는 데 쓰는 소품 (1.1.0에서 데스크톱 쪽은 정리함)
    "city": ["firehydrant", "trash_A", "dumpster", "trafficlight_A", "box_A", "car_police", "car_hatchback"],
    "furniture": ["armchair", "pillow_A", "lamp_table", "cabinet_medium_decorated", "rug_rectangle_stripes_A",
                  "chair_stool", "cactus_small_A", "shelf_A_big", "table_medium_long"],
}


def copy_models():
    for kind in ("city", "furniture", "people"):
        dst = OUT / "models" / kind
        if dst.exists():
            shutil.rmtree(dst)
        shutil.copytree(SRC / "models" / kind, dst)
    for kind, names in EXTRA.items():
        for name in names:
            for ext in (".gltf", ".bin"):
                rel = f"assets/models/{kind}/{name}{ext}"
                data = subprocess.run(["git", "show", f"f10099d:{rel}"], cwd=ROOT, capture_output=True, check=True).stdout
                (OUT / "models" / kind / f"{name}{ext}").write_bytes(data)


def convert_audio():
    dst = OUT / "audio"
    dst.mkdir(parents=True, exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    for wav in sorted((SRC / "audio").glob("*.wav")):
        rate = "128k" if wav.stem.startswith("bgm") else "96k"
        subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", str(wav), "-codec:a", "libmp3lame",
                        "-b:a", rate, str(dst / f"{wav.stem}.mp3")], check=True)


def convert_font():
    dst = OUT / "fonts"
    dst.mkdir(parents=True, exist_ok=True)
    font = TTFont(SRC / "fonts" / "Jua-Regular.ttf")
    font.flavor = "woff2"
    font.save(dst / "Jua-Regular.woff2")
    shutil.copy(SRC / "fonts" / "OFL.txt", dst / "OFL.txt")


if __name__ == "__main__":
    copy_models()
    convert_audio()
    convert_font()
    total = sum(f.stat().st_size for f in OUT.rglob("*") if f.is_file())
    print(f"web assets: {total / 1e6:.1f} MB")
