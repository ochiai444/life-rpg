"""초등·중등·고등 단계 스크린샷과 비교 이미지 만들기.

사용: uv run --with pillow python tools/demo/stage_shots.py docs/stages
(화면 밖에서 그리므로 창은 뜨지 않는다. 각 단계 직전까지 XP를 채운 뒤 실제로 행동해서 성장시킨다.)
"""
import os
import sys
import traceback
from pathlib import Path

OUT = Path(sys.argv[1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
DB = OUT / "_stage_shots.db"
for suffix in ("", "-wal", "-shm", "-journal"):
    Path(str(DB) + suffix).unlink(missing_ok=True)
os.environ["LIFE_RPG_DB"] = str(DB)

import ursina
from panda3d.core import ClockObject, Filename
from ursina import Entity, Vec3, application, held_keys

from life_rpg.db import Database
from life_rpg.game import app as gapp
from life_rpg.growth import STAGES, XP_PER_LEVEL, apply_action

FPS = 30
# 화면 밖(offscreen)에 그린다: 창이 가려지거나 화면이 꺼져도 검게 나오지 않는다
app = ursina.Ursina(window_type="offscreen", size=(1280, 720), development_mode=False)
# Ursina 8.3 offscreen 모드는 UI 렌즈 크기를 (1, 1)로 두어 UI가 거대하게 그려지므로 창 모드와 같게 맞춘다
ursina.camera.ui_lens.setFilmSize(20 * ursina.window.aspect_ratio, 20)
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
BY_KEY = {s.key: s for s in STAGES}
# 단계마다 보여 줄 미니게임 (행동 키)
PLAN = [("elementary", "social"), ("middle", "sense"), ("high", "intel")]


def shot(name):
    """화면 버퍼를 읽어 저장한다. 혹시 검은 화면이면 다음 프레임에 다시 찍는다 (최대 2초)."""
    for _ in range(60):
        tex = application.base.win.getScreenshot()
        data = bytes(tex.getRamImageAs("RGB"))
        sample = data[::4999]
        if sum(sample) / max(1, len(sample)) > 12:          # 거의 검은 화면이 아니면 저장
            from PIL import Image
            img = Image.frombytes("RGB", (tex.getXSize(), tex.getYSize()), data).transpose(Image.FLIP_TOP_BOTTOM)
            img.save(OUT / f"{name}.png", optimize=True)
            return
        yield
    raise RuntimeError(f"{name}: 화면이 계속 검게 나옵니다 ")


def wait(n):
    for _ in range(n):
        yield


def until(cond, limit=900):
    for _ in range(limit):
        if cond():
            return
        yield


def release():
    for k in ("w", "a", "s", "d", "shift"):
        held_keys[k] = 0


def walk_to(key, limit=240):
    st = next(s for s in g.world.stations if s.key == key)
    for _ in range(limit):
        if g.near is st:
            break
        p = g.player.position
        dx, dz = st.pos.x - p.x, st.pos.z - p.z
        held_keys["d"], held_keys["a"] = int(dx > 0.4), int(dx < -0.4)
        held_keys["w"], held_keys["s"] = int(dz > 0.4), int(dz < -0.4)
        held_keys["shift"] = int(dx * dx + dz * dz > 16)
        yield
    release()
    if g.near is not st:
        for off in (Vec3(0, 0, -1.2), Vec3(1.2, 0, 0), Vec3(-1.2, 0, 0), Vec3(0, 0, 1.2)):
            if not g.world.blocked(st.pos.x + off.x, st.pos.z + off.z):
                g.player.position = st.pos + off
                break
        g._update_station()
    yield from wait(15)


def close_cards():
    while g.mode in ("card", "busy"):
        if g.mode == "card":
            yield from wait(20)
            g.input("space")
        yield
    yield from until(lambda: g.mode == "play")


def grind_below(stage_key):
    """다음 행동 하나로 성장할 만큼(xp_target 바로 아래)까지 DB에서 행동을 반복한다.
    순수 함수 apply_action으로 미리 계산해서, 성장이 일어날 행동은 하지 않는다."""
    while True:
        s = db.get_character()
        key = "rest" if s.fatigue >= 40 else ("intel", "strength", "sense", "social")[s.turn % 4]
        def grows(k, grade):
            changed = apply_action(s, k, grade).stage_changed
            return changed is not None and changed.key == stage_key
        if grows(key, "GREAT"):
            if key != "rest" and not grows("rest", "GOOD"):
                db.perform_action("rest")       # 피로를 풀어 두고 다시 확인
                continue
            return
        db.perform_action(key, "GREAT")


def solve(limit=900):
    mv = g.minigame
    game = mv.game
    name = type(game).__name__
    for i in range(limit):
        if g.minigame is not mv or mv.finished:
            return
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
        elif name == "TalkGame" and i == 20:
            g.input(str(max(range(len(game.answers)), key=lambda k: game.answers[k][1]) + 1))
        yield


def script():
    yield from wait(20)
    g.input("space")                    # 새 게임 → 모습 고르기 → 결정
    yield from wait(20)
    g.input("space")
    yield from until(lambda: g.mode == "card")
    yield from close_cards()
    for n, (stage_key, show_key) in enumerate(PLAN, start=1):
        grind_below(stage_key)
        g.state = db.get_character()
        g._rebuild_world()              # 이전 단계 장면에서 시작
        yield from until(lambda: g.mode == "play")
        yield from wait(20)
        # 실제 행동으로 성장시키기
        for _ in range(6):
            if g.state.stage.key == stage_key:
                break
            yield from walk_to("rest")
            g.input("space")
            yield from until(lambda: g.mode in ("card", "play"), 200)
            if g.mode == "card" and g.state.stage.key == stage_key:
                while g.card is not None and not any("되었어요" in getattr(c, "text", "") for c in g.card.children):
                    yield from wait(10)
                    g.input("space")
                    yield from until(lambda: g.mode in ("card", "play"), 200)
                yield from wait(45)
                yield from shot(f"{n}_{stage_key}_1_stage_up")
            yield from close_cards()
            yield from wait(10)
        yield from close_cards()
        yield from wait(50)
        yield from shot(f"{n}_{stage_key}_2_world")
        yield from walk_to(show_key)
        yield from wait(25)
        yield from shot(f"{n}_{stage_key}_3_prompt")
        g.input("space")
        yield from wait(45)
        yield from shot(f"{n}_{stage_key}_4_minigame")
        yield from solve()
        yield from close_cards()
        yield from wait(10)


steps = script()


class Driver(Entity):
    def update(self):
        try:
            next(steps)
        except StopIteration:
            finish()
        except Exception:
            traceback.print_exc()
            finish(1)


def finish(code=0):
    db.close()
    for suffix in ("", "-wal", "-shm", "-journal"):
        Path(str(DB) + suffix).unlink(missing_ok=True)
    if code == 0:
        make_overview()
    os._exit(code)


def make_overview():
    """단계별 성장 카드 · 장면 · 미니게임을 한 장으로 모은다."""
    from PIL import Image, ImageDraw, ImageFont
    font_path = str(gapp.ASSETS / "fonts" / "Jua-Regular.ttf")
    title_font = ImageFont.truetype(font_path, 46)
    head_font = ImageFont.truetype(font_path, 34)
    col_font = ImageFont.truetype(font_path, 26)
    tw, th, gap, left, top = 560, 315, 18, 170, 150
    cols = [("1_stage_up", "성장 카드 | 새로운 하루"), ("3_prompt", "동네에서 하는 행동"), ("4_minigame", "미니게임")]
    W = left + len(cols) * (tw + gap) + gap
    H = top + len(PLAN) * (th + gap) + gap
    sheet = Image.new("RGB", (W, H), (250, 246, 236))
    d = ImageDraw.Draw(sheet)
    d.text((W // 2, 50), "LIFE RPG  |  초등학생  >  중학생  >  고등학생", font=title_font, fill=(40, 34, 60), anchor="mm")
    for c, (_, label) in enumerate(cols):
        d.text((left + c * (tw + gap) + tw // 2, top - 30), label, font=col_font, fill=(110, 100, 130), anchor="mm")
    colors = [(255, 170, 60), (90, 150, 240), (200, 100, 210)]
    for r, (stage_key, _) in enumerate(PLAN):
        y = top + r * (th + gap)
        st = BY_KEY[stage_key]
        d.rounded_rectangle((gap, y, left - gap, y + th), 18, fill=colors[r])
        d.text(((gap + left - gap) // 2, y + th // 2 - 22), st.name, font=head_font, fill="white", anchor="mm")
        d.text(((gap + left - gap) // 2, y + th // 2 + 22), f"Lv.{st.min_level}~", font=col_font, fill="white",
               anchor="mm")
        for c, (suffix, _) in enumerate(cols):
            img = Image.open(OUT / f"{r + 1}_{stage_key}_{suffix}.png").convert("RGB").resize((tw, th), Image.LANCZOS)
            sheet.paste(img, (left + c * (tw + gap), y))
    sheet.save(OUT / "stages_overview.png", optimize=True)
    print("overview", W, H, flush=True)


Driver()
app.run()
