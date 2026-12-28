"""LIFE RPG 데모 영상 녹화: 고정 30fps로 게임을 자동 플레이하며 프레임을 ffmpeg로 보내고, 소리 이벤트를 기록한다.

사용: uv run --with imageio-ffmpeg python tools/demo/record_demo.py <작업 폴더>  (게임 창이 1분 30초쯤 떴다가 닫힌다)
"""
import json
import os
import subprocess
import sys
import traceback
import shutil
import tempfile
from pathlib import Path

OUT = Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)
(OUT / "images").mkdir(exist_ok=True)
# 녹화용 저장 파일은 따로 만든 임시 폴더에 둔다 (출력 폴더의 파일은 건드리지 않는다)
TMP_DIR = Path(tempfile.mkdtemp(prefix="life_rpg_demo_"))
DB = TMP_DIR / "demo.db"
os.environ["LIFE_RPG_DB"] = str(DB)

import imageio_ffmpeg
import ursina
from panda3d.core import ClockObject, Filename
from ursina import Entity, Vec3, application, held_keys

from life_rpg.db import Database
from life_rpg.game import app as gapp
from life_rpg.game.audio import MUSIC_VOLUME, SFX_GAIN, SFX_VOLUME
from life_rpg.game.hud import clean, label, panel

FPS = 30
W, H = 1280, 720

app = ursina.Ursina(title="LIFE RPG 데모 녹화 중", size=(W, H), development_mode=False, borderless=False, vsync=False)
for _name in ("fps_counter", "exit_button", "entity_counter", "collider_counter", "cog_button"):
    _w = getattr(ursina.window, _name, None)
    if _w is not None:
        _w.enabled = False
application.asset_folder = gapp.ASSETS
Entity.default_shader = gapp.lit_with_shadows_shader
ursina.Text.default_font = "fonts/Jua-Regular.ttf"
ursina.window.color = ursina.color.rgb32(180, 210, 240)
clock = ClockObject.getGlobalClock()
clock.setMode(ClockObject.MNonRealTime)
clock.setFrameRate(FPS)

db = Database()
g = gapp.Game(db, name_asker=lambda title: "하늘", grade_launcher=lambda path: None)

# ---------------- 소리 기록 ----------------
frame = [0]
events = []          # ("sfx", frame, name, volume) / ("music", frame, name)
music_frames = []    # 프레임마다 {name: volume}
snd = g.sound
_play, _music_to = snd.play, snd.music_to


def play(name, volume=1.0):
    if not snd.muted:
        events.append(("sfx", frame[0], name, SFX_VOLUME * volume * SFX_GAIN.get(name, 1.0)))
    _play(name, volume)


def music_to(name):
    if name != snd.music_name and name is not None:
        events.append(("music", frame[0], name))
    _music_to(name)


snd.play, snd.music_to = play, music_to


def music_state():
    names = {id(s): n for n, s in snd.cache.items()}
    state = {}
    if snd.music is not None:
        state[snd.music_name] = snd.music_level * MUSIC_VOLUME
    for s, level in snd.fading:
        state[names[id(s)]] = max(0.0, level) * MUSIC_VOLUME
    return state


# ---------------- 영상 출력 ----------------
ffmpeg = None


def grab():
    global ffmpeg
    tex = application.base.win.getScreenshot()
    data = tex.getRamImageAs("RGBA")
    if ffmpeg is None:          # 실제 창 크기(DPI 배율)에 맞춘다
        w, h = tex.getXSize(), tex.getYSize()
        print("SIZE", w, h, flush=True)
        ffmpeg = subprocess.Popen(
            [imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba",
             "-s", f"{w}x{h}", "-r", str(FPS), "-i", "-", "-vf", "vflip,scale=1280:-2", "-c:v", "libx264",
             "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p", str(OUT / "video_only.mp4")],
            stdin=subprocess.PIPE)
    ffmpeg.stdin.write(bytes(data))
    music_frames.append(music_state())
    frame[0] += 1


def still(name):
    application.base.win.saveScreenshot(Filename.fromOsSpecific(str(OUT / "images" / f"{name}.png")))


# ---------------- 자막 ----------------
cap_root = Entity(parent=ursina.camera.ui, z=-40, enabled=False)
cap_bg = panel(cap_root, scale=(0.9, 0.062), position=(0, -0.262), color=ursina.color.rgba32(25, 22, 40, 215))
cap_text = label("", parent=cap_root, origin=(0, 0), position=(0, -0.262, -0.01), scale=1.25, color=ursina.color.white)


def caption(text):
    cap_root.enabled = bool(text)
    cap_text.text = clean(text)


# ---------------- 자동 플레이 ----------------
def wait(n):
    for _ in range(n):
        yield


def until(cond, limit=600):
    for _ in range(limit):
        if cond():
            return
        yield


def release():
    for k in ("w", "a", "s", "d", "shift"):
        held_keys[k] = 0


def walk_to(key, run=False, limit=240):
    st = next(s for s in g.world.stations if s.key == key)
    for _ in range(limit):
        if g.near is st:
            break
        p = g.player.position
        dx, dz = st.pos.x - p.x, st.pos.z - p.z
        held_keys["d"], held_keys["a"] = int(dx > 0.4), int(dx < -0.4)
        held_keys["w"], held_keys["s"] = int(dz > 0.4), int(dz < -0.4)
        held_keys["shift"] = int(run and (dx * dx + dz * dz) > 16)
        yield
    release()
    if g.near is not st:            # 막혔으면 옆으로 옮긴다
        for off in (Vec3(0, 0, -1.2), Vec3(1.2, 0, 0), Vec3(-1.2, 0, 0), Vec3(0, 0, 1.2)):
            if not g.world.blocked(st.pos.x + off.x, st.pos.z + off.z):
                g.player.position = st.pos + off
                break
        g._update_station()
    yield from wait(12)


def stroll(dirs, frames_each=24, run=False):
    for keys in dirs:
        for k in keys:
            held_keys[k] = 1
        held_keys["shift"] = int(run)
        yield from wait(frames_each)
        release()


def solve_minigame():
    mv = g.minigame
    game = mv.game
    name = type(game).__name__
    i = 0
    while g.minigame is mv and not mv.finished:
        i += 1
        if name == "TimingGame":
            if not game.done and game.pause <= 0 and abs(game.needle - game.target) < 0.035:
                g.input("space")
        elif name == "RhythmGame":
            for n, j in zip(game.notes, game.judged):
                if j is None and abs(n - game.time) < 0.03:
                    g.input("space")
                    break
        elif name == "MashGame":
            if i % 3 == 0:
                g.input("left arrow" if (i // 3) % 2 == 0 else "right arrow")
        elif name == "TalkGame":
            if i == 40:
                best = max(range(len(game.answers)), key=lambda k: game.answers[k][1])
                g.input(str(best + 1))
        yield


def do_action(key, shot=None, run=False):
    yield from walk_to(key, run=run)
    yield from wait(15)
    g.input("space")
    if g.mode == "minigame":
        yield from wait(10)
        if shot:
            yield from wait(20)
            still(shot)
        yield from solve_minigame()
        yield from wait(40)
    yield from until(lambda: g.mode in ("play", "card"))
    yield from wait(30)


def grind(xp):
    while db.get_character().xp < xp:
        s = db.get_character()
        db.perform_action("rest" if s.fatigue >= 55 else ("intel", "strength", "sense", "social")[s.turn % 4],
                          "GREAT")
    g.state = db.get_character()
    g.hud.refresh(g.state, g.world.place)


def close_cards(pause=70):
    while g.mode in ("card", "busy"):
        if g.mode == "card":
            yield from wait(pause)
            g.input("space")
        yield
    yield from until(lambda: g.mode == "play")


def script():
    caption("")
    yield from wait(100)
    still("01_title")
    g.input("space")                                    # 새 게임 → 이름 → 모습 고르기
    yield from wait(30)
    caption("모습 고르기 · 12명 중 선택")
    for _ in range(3):
        yield from wait(22)
        g.input("right arrow")
    yield from wait(30)
    still("02_select")
    yield from wait(20)
    g.input("space")
    caption("")
    yield from until(lambda: g.mode == "card")
    yield from wait(60)
    still("03_intro")
    yield from close_cards(0)

    caption("아기 · 우리 집 - 방향키로 걸어가 Space")
    yield from wait(30)
    yield from walk_to("intel")
    yield from wait(25)
    still("04_baby_prompt")
    caption("미니게임: 타이밍 맞추기")
    g.input("space")
    yield from wait(30)
    still("05_timing")
    yield from solve_minigame()
    yield from wait(25)
    still("06_result")
    yield from wait(30)
    yield from until(lambda: g.mode == "play")
    yield from wait(40)
    caption("미니게임: 연타")
    yield from do_action("strength", shot="07_mash")
    caption("미니게임: 리듬")
    yield from do_action("sense", shot="08_rhythm")
    caption("하루가 끝나면 밤 → 다음 날 아침")
    yield from until(lambda: g.mode == "play", 400)
    yield from wait(40)

    caption("성장! 아기 → 유치원생")
    grind(180)
    yield from do_action("rest")
    yield from wait(20)
    still("09_stage_up")
    yield from close_cards(60)
    caption("유치원생 · 동네 - 주민들이 돌아다녀요")
    yield from wait(30)
    still("10_town")
    yield from stroll([("w",), ("w", "d"), ("d",)], 22, run=True)
    caption("미니게임: 대화 고르기")
    yield from do_action("social", shot="11_talk", run=True)
    yield from close_cards(50)

    caption("고등학생 · 수능을 향해")
    grind(1000)
    g._rebuild_world()
    yield from until(lambda: g.mode == "play")
    yield from wait(30)
    still("12_high")
    yield from stroll([("a",), ("a", "s")], 22, run=True)
    caption("진학 · 스탯에 따라 대학과 엔딩이 달라져요")
    grind(1280)
    yield from do_action("rest", run=True)
    yield from wait(30)
    still("13_admission")
    yield from close_cards(80)

    caption("대학 캠퍼스 · 컴퓨터에서 실제 성적 관리 → XP")
    yield from wait(30)
    yield from walk_to("grades", run=True)
    yield from wait(40)
    still("14_campus")
    yield from wait(20)
    caption("메뉴 · 도감 · 성장 일기")
    g.input("escape")
    yield from wait(45)
    g.input("down arrow")
    yield from wait(10)
    g.input("down arrow")
    yield from wait(10)
    g.input("space")
    yield from wait(50)
    still("15_collection")
    yield from wait(20)
    g.input("escape")
    yield from wait(15)
    g.input("tab")
    yield from wait(50)
    still("16_diary")
    yield from wait(20)
    g.input("space")
    caption("")
    yield from wait(45)


steps = script()


class Driver(Entity):
    def update(self):
        try:
            if g.mode == "minigame":        # 미니게임 안내 글자를 가리지 않게 자막을 숨긴다
                cap_root.enabled = False
            grab()
            next(steps)
        except StopIteration:
            finish()
        except Exception:
            traceback.print_exc()
            finish(1)


def finish(code=0):
    ffmpeg.stdin.close()
    ffmpeg.wait()
    (OUT / "audio_log.json").write_text(json.dumps({"fps": FPS, "frames": frame[0], "events": events,
                                                    "music": music_frames}))
    print("FRAMES", frame[0], "EVENTS", len(events), flush=True)
    db.close()
    shutil.rmtree(TMP_DIR, ignore_errors=True)
    os._exit(code)


Driver()
app.run()
