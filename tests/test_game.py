"""3D 게임 스모크 테스트: 화면 없이(offscreen) 실제 프레임을 돌려 본다."""

import random

import pytest

ursina = pytest.importorskip("ursina")

from life_rpg.db import Database  # noqa: E402
from life_rpg.growth import CharacterState  # noqa: E402


@pytest.fixture(scope="module")
def engine():
    from life_rpg.game import app as gapp
    app = ursina.Ursina(window_type="offscreen", development_mode=False, size=(640, 360))
    ursina.application.asset_folder = gapp.ASSETS
    ursina.Entity.default_shader = gapp.lit_with_shadows_shader
    ursina.Text.default_font = "fonts/Jua-Regular.ttf"
    return app


def frames(n=3):
    for _ in range(n):
        ursina.application.base.taskMgr.step()


def wait_for(condition, seconds=5.0):
    import time as clock
    end = clock.monotonic() + seconds
    while not condition():
        assert clock.monotonic() < end, "timeout"
        frames(1)


@pytest.fixture
def game(engine, tmp_path):
    from life_rpg.game.app import Game
    db = Database(tmp_path / "game.db")
    launched = []
    g = Game(db, name_asker=lambda title: "하늘", grade_launcher=lambda path: launched.append(path))
    g.launched = launched
    frames()
    yield g
    g._clear_world()
    for e in (g.hud, g.marker, g.sun, g.ambient, g.sky, g.fader, g.fade_text):
        ursina.destroy(e)
    ursina.destroy(g)
    frames()
    db.close()


def stand_at(g, key):
    st = next(s for s in g.world.stations if s.key == key)
    for dx, dz in ((0, -1.2), (1.2, 0), (-1.2, 0), (0, 1.2), (0, -2), (2, 0)):
        if not g.world.blocked(st.pos.x + dx, st.pos.z + dz):
            break
    g.player.position = ursina.Vec3(st.pos.x + dx, 0, st.pos.z + dz)
    g._update_station()
    assert g.near is st


@pytest.mark.parametrize("xp, stage", [(0, "baby"), (200, "kinder"), (400, "elementary"), (700, "middle"),
                                       (1000, "high")])
def test_every_scene_builds_with_reachable_stations(engine, xp, stage):
    from life_rpg.game.scenes import build_scene
    state = CharacterState(xp=xp)
    assert state.stage.key == stage
    sc = build_scene(state)
    try:
        keys = {s.key for s in sc.stations}
        assert keys == {a.key for a in state.stage.actions}
        assert not sc.blocked(sc.spawn.x, sc.spawn.z)
        for st in sc.stations:      # 장소마다 다가갈 수 있는 빈 자리가 있다
            free = [(dx, dz) for dx in (-1.5, -1, 0, 1, 1.5) for dz in (-1.5, -1, 0, 1, 1.5)
                    if (dx * dx + dz * dz) ** 0.5 <= st.reach and not sc.blocked(st.pos.x + dx, st.pos.z + dz)]
            assert free, st.key
    finally:
        sc.destroy()


def test_campus_has_grade_computer(engine):
    from life_rpg.game.scenes import build_scene
    sc = build_scene(CharacterState(xp=1300, university="[S] 한빛대학교", major="컴퓨터공학과"))
    try:
        assert [s.key for s in sc.stations] == ["grades"]
        assert sc.wanderers
        for w in sc.wanderers:
            w.update(0.5)
    finally:
        sc.destroy()


def test_wanderer_turns_back_at_walls(engine):
    from life_rpg.game.scenes import Wanderer, build_scene
    sc = build_scene(CharacterState(xp=400))
    try:
        w = sc.wanderers[0]
        w.wait = 0
        w.target = ursina.Vec3(100, 0, 100)          # 걸을 수 없는 곳
        for _ in range(200):
            w.update(0.1)
        assert not sc.blocked(w.chibi.x, w.chibi.z, 0.3)
        assert isinstance(w, Wanderer)
    finally:
        sc.destroy()


def test_title_new_game_and_minigame_action(game):
    g = game
    assert g.mode == "title"
    g.input("space")                     # 새 게임 (첫 항목) → 이름 → 모습 고르기
    assert g.mode == "select"
    g.input("right arrow")
    g.input("right arrow")
    g.input("left arrow")
    from life_rpg.game.character import LOOKS
    assert g.select_people[0].look == LOOKS[1] and g.select_people[1].stage_key == "university"
    frames(3)
    g.input("space")
    wait_for(lambda: g.mode == "card")   # 탄생 안내 카드
    assert g.db.get_look() == LOOKS[1] and g.player.look == LOOKS[1]
    g.input("space")
    assert g.mode == "play"
    assert g.state.name == "하늘"

    stand_at(g, "intel")
    g.input("space")
    assert g.mode == "minigame"
    mg = g.minigame
    mg.game.rng = random.Random(0)
    while not mg.finished:               # 바늘이 가운데 올 때 누른다
        game_ = mg.game
        if game_.pause <= 0 and abs(game_.needle - game_.target) < 0.02:
            mg.press("space")
        mg.update_game(1 / 120)
    assert mg.game.grade == "PERFECT"
    wait_for(lambda: g.mode == "play")
    mg._close("PERFECT")                 # 두 번 닫아도 한 번만 처리된다
    assert g.state.turn == 1 and g.state.stats["intel"] == 6 and g.state.xp == 20
    assert "perfect" in g.db.unlocked_achievements()


def test_rest_night_and_stage_change(game):
    g = game
    g.db.new_game("바다")
    g._start_play(intro=False)
    for _ in range(9):
        g.db.perform_action("social", "GOOD")
    g.state = g.db.get_character()
    stand_at(g, "rest")
    g.input("space")                     # 휴식은 미니게임 없이 바로
    assert g.state.stage.key == "kinder"
    assert g.mode == "card"
    g.input("space")                     # 카드를 닫으면 동네로 바뀐다
    wait_for(lambda: g.mode == "play" and g.world.stage_key == "kinder")
    assert g.world.stage_key == "kinder"
    assert g.player.stage_key == "kinder"


def test_admission_ending_and_grade_window(game):
    g = game
    g.db.new_game("별")
    while g.db.get_character().xp < 1280:
        s = g.db.get_character()
        g.db.perform_action("rest" if s.fatigue >= 55 else ("intel", "strength", "sense", "social")[s.turn % 4],
                            "GREAT")
    g._start_play(intro=False)
    stand_at(g, "rest")
    g.input("space")
    assert g.state.university and g.state.ending
    assert g.mode == "card"
    g.input("space")                     # 합격 카드
    g.input("space")                     # 엔딩 카드 → 캠퍼스
    wait_for(lambda: g.mode == "play" and g.world.stage_key == "university")
    assert g.db.unlocked_endings()
    stand_at(g, "grades")
    g.input("space")
    assert g.launched == [g.db.path]


def test_menus_collection_and_diary(game):
    g = game
    g.input("down arrow")                # 타이틀: 도감
    g.input("space")
    assert g.mode == "collection"
    g.input("escape")
    assert g.mode == "title"
    g.input("up arrow")                  # 커서는 도감에 남아 있다 → 새 게임으로
    g.input("space")
    g.input("escape")                    # 모습 고르기에서 돌아가기
    assert g.mode == "title" and not g.select_people
    g.input("space")
    g.input("enter")
    wait_for(lambda: g.mode == "card")
    g.input("space")
    wait_for(lambda: g.mode == "play")
    g.input("escape")
    assert g.mode == "menu"
    g.input("down arrow")
    g.input("space")                     # 성장 일기
    assert g.mode == "card"
    g.input("space")
    assert g.mode == "play"
    g.input("tab")
    assert g.mode == "card"
    g.input("escape")
    g.input("escape")
    g.input("up arrow")                  # 맨 아래 '타이틀로'
    g.input("space")
    wait_for(lambda: g.mode == "title" and g.title_root is not None)


def test_clean_removes_missing_glyphs():
    from life_rpg.game.hud import clean
    assert clean("🌙 1일차 · 지능↑…") == "1일차 | 지능+..."


@pytest.mark.parametrize("key", ["strength", "sense", "social"])
def test_minigame_views_play_to_the_end(engine, key):
    from life_rpg.game.minigame_ui import MinigameView
    from life_rpg.minigames import make_minigame
    results = []
    view = MinigameView(make_minigame(key, random.Random(3)), "테스트", results.append)
    t = 0.0
    while not view.finished and t < 15:
        g = view.game
        if key == "strength":
            view.press("left" if g.count % 2 == 0 else "right")
        elif key == "sense":
            if any(j is None and abs(n - g.time) < 0.01 for n, j in zip(g.notes, g.judged)):
                view.press("space")
        else:
            best = max(range(3), key=lambda i: g.answers[i][1])
            view.press(str(2 if best == 0 else 1))      # 일부러 최선이 아닌 답
        view.update_game(1 / 120)
        t += 1 / 120
    assert view.finished
    view.update_game(0.1)               # 끝난 뒤에는 무시
    view.press("space")
    view._close(view.game.grade)
    assert results == [view.game.grade]


def test_player_moves_and_stops_at_walls(game):
    g = game
    g.db.new_game("구름")
    g._start_play(intro=False)
    start = g.player.x
    ursina.held_keys["d"] = 1
    try:
        g._move(0.1)
        assert g.player.x > start
        for _ in range(200):            # 오른쪽 벽까지 계속 걷는다
            g._move(0.1)
        assert not g.world.blocked(g.player.x, g.player.z, 0.3)
        assert g.player.x < g.world.bounds[2]
    finally:
        ursina.held_keys["d"] = 0
    g.input("space")                    # 아무 장소도 아닌 곳에서 Space
    frames(2)


def test_grade_window_close_refreshes_level(game):
    g = game
    g.db.new_game("새벽")
    while g.db.get_character().xp < 1280:
        s = g.db.get_character()
        g.db.perform_action("rest" if s.fatigue >= 55 else ("intel", "strength", "sense", "social")[s.turn % 4],
                            "GREAT")
    g.db.perform_action("rest")
    g._start_play(intro=False)

    class FakeProc:
        code = None

        def poll(self):
            return self.code

    proc = FakeProc()
    g.launch_grades = lambda path: proc
    stand_at(g, "grades")
    g.input("space")
    g.input("space")                    # 이미 열려 있으면 다시 열지 않는다
    assert g.grade_proc is proc
    shown = []
    g.toasts.show = lambda title, body="", *a, **k: shown.append(title)
    other = Database(g.db.path)                     # 성적 창 = 같은 DB 파일을 연 다른 연결
    course = other.add_course("자료구조", "1-1", 3)
    for i in range(5):
        other.add_assessment(course, f"과제{i}", 20, 20, 18)
    other.sync_achievements()                       # 성적 창이 업적을 먼저 저장한다
    other.close()
    g._poll_grades(now=g.grade_next_poll - 0.5)     # 아직 1초가 안 지났으면 그대로
    assert g.state.level == 14
    g._poll_grades(now=g.grade_next_poll + 0.01)    # 창이 열려 있어도 1초마다 반영
    assert g.state.level == 15 and g.grade_proc is proc
    assert any("첫 성적" in t or "업적" in t for t in shown)      # 창이 먼저 저장한 업적도 알린다
    assert any("LEVEL UP" in t for t in shown)
    proc.code = 0
    g._poll_grades()
    assert g.grade_proc is None
    assert "first_grade" in g.db.unlocked_achievements()


@pytest.mark.parametrize("angle", [0, 45, 90, 135, 180, 225, 270, 315])
def test_title_camera_never_flips(engine, angle):
    import math
    from life_rpg.game.app import aim_camera
    cam = ursina.camera
    a = math.radians(angle)
    cam.position = ursina.Vec3(math.sin(a) * 24, 16, -math.cos(a) * 24 - 4)
    aim_camera(ursina.Vec3(0, 0, -4))
    assert cam.up.y > 0.5                          # 위쪽이 항상 위
    assert abs(cam.right.y) < 1e-6                 # 기울지 않음
    to_target = (ursina.Vec3(0, 0, -4) - cam.world_position).normalized()
    assert (cam.forward - to_target).length() < 1e-4


def test_sound_toggle_and_music_follow_stage(game):
    g = game
    assert g.sound.music_name == "bgm_lullaby"           # 타이틀
    g.input("m")
    assert g.sound.muted
    g.sound.update(0.5)
    assert g.sound.music_level == 0
    g.input("m")
    assert not g.sound.muted
    g.db.new_game("소리", "male-a")
    for _ in range(10):
        g.db.perform_action("social", "GOOD")
    g._start_play(intro=False)
    assert g.sound.music_name == "bgm_day"               # 유치원 동네
    g.sound.jingle("jingle_levelup")
    g.sound.update(0.1)
    g.sound.music_to("bgm_minigame")
    g.sound.music_to("bgm_day")                          # 다시 돌아와도 끊기지 않는다
    for _ in range(30):
        g.sound.update(0.1)
    assert g.sound.music_name == "bgm_day" and not g.sound.fading


def test_running_moves_faster(game):
    g = game
    g.db.new_game("달리기", "male-b")
    g._start_play(intro=False)
    g.player.position = ursina.Vec3(0, 0, -2)
    ursina.held_keys["a"] = 1
    try:
        g._move(0.1)
        walk = -g.player.x
        g.player.position = ursina.Vec3(0, 0, -2)
        ursina.held_keys["shift"] = 1
        g._move(0.1)
        assert -g.player.x > walk * 1.5
        assert g.player.anim == "sprint"
    finally:
        ursina.held_keys["a"] = 0
        ursina.held_keys["shift"] = 0



# ---------------- Codex 검수 회귀 테스트 ----------------

def entity_count():
    frames(2)                       # 지우기는 다음 프레임에 처리된다
    return len(ursina.scene.entities)


def settle(seconds=3.2):
    """앞 테스트가 예약해 둔 지연 삭제(떠오르는 글자 1.4초, 알림 2.8초)가 모두 끝날 때까지 기다린다.
    그래야 세는 도중에 다른 것이 사라져 수가 흔들리지 않는다."""
    import time as clock
    end = clock.monotonic() + seconds
    while clock.monotonic() < end:
        frames(1)


def test_ui_and_scenes_do_not_leak_entities(game):
    g = game
    g.db.new_game("누수", "male-a")
    g._start_play(intro=False)
    settle()
    base = entity_count()
    for _ in range(3):              # 일기 카드 열고 닫기
        g.input("tab")
        g.input("space")
    assert entity_count() == base
    for _ in range(2):              # 장면 다시 만들기
        g._clear_world()
        g._build_world()
    assert entity_count() == base
    g.input("escape")               # 메뉴 열고 닫기, 도감 열고 닫기
    g.input("escape")
    g.input("escape")
    g.input("down arrow")
    g.input("down arrow")
    g.input("space")
    g.input("escape")
    assert entity_count() == base


def test_title_round_trip_does_not_leak(game):
    g = game
    settle()
    first = entity_count()
    for _ in range(2):
        g._clear_world()
        g.show_title()
    assert entity_count() == first


def test_name_with_tag_like_text(game):
    g = game
    g.ask_name = lambda title: "<scale:x>"
    g.input("space")                # 새 게임
    assert g.mode == "select"
    assert not g.title_root.enabled
    assert any("<scale:x>" in getattr(e, "text", "") for e in g.select_root.children)
    g.input("space")
    wait_for(lambda: g.mode == "card")
    g.input("space")
    assert g.hud.name_text.text == "<scale:x>"


def test_mash_label_keeps_angle_brackets(engine):
    from life_rpg.game.hud import label
    t = label("<  LEFT")
    assert t.text == "<  LEFT"
    ursina.destroy(t)


def test_stale_station_is_cleared_on_scene_change(game):
    from life_rpg.game.scenes import Station
    g = game
    g.db.new_game("장소", "female-c")
    g._start_play(intro=False)
    stand_at(g, "intel")
    assert g.near is not None
    g._clear_world()
    assert g.near is None
    g._build_world()
    # 장면이 바뀐 직후, 지금 단계에 없는 장소(대학 성적 컴퓨터)가 남아 있어도 멈추지 않는다
    g.near = Station("grades", "성적 관리", ursina.Vec3(99, 0, 99), 1.0)
    g.input("space")
    assert g.mode == "play" and g.minigame is None and g.near is None
    g.near = Station("lecture", "강의", g.player.position, 5.0)
    g.world.stations.append(g.near)
    g._update_station()                     # 아기 단계에 없는 행동: StopIteration 없이 무시
    assert g.near is None


def test_grade_window_closed_on_new_game_and_title(game):
    g = game

    class FakeProc:
        def __init__(self):
            self.code = None
            self.terminated = False

        def poll(self):
            return self.code

        def terminate(self):
            self.terminated = True
            self.code = 1

        def wait(self, timeout=None):
            return self.code

    proc = FakeProc()
    g.grade_proc = proc
    g._to_title()
    assert proc.terminated and g.grade_proc is None

    proc2 = FakeProc()
    g.grade_proc = proc2
    wait_for(lambda: g.mode == "title")
    g.input("space")                # 새 게임 → 모습 고르기 → 결정
    g.input("space")
    assert proc2.terminated and g.grade_proc is None
    wait_for(lambda: g.mode == "card")


def test_lighting_moves_sun_for_each_time_slot(game):
    from life_rpg.game.app import LIGHTING
    g = game
    g.db.new_game("해", "male-e")
    g._start_play(intro=False)
    directions = {}
    for slot in ("아침", "오후", "저녁"):
        g._apply_lighting(slot)
        wait_for(lambda: not g.sun_moving)
        directions[slot] = ursina.Vec3(g.sun.forward)
        target = LIGHTING[slot][0].normalized()
        assert (directions[slot] - target).length() < 0.05
    assert (directions["아침"] - directions["저녁"]).length() > 0.5


def test_night_then_rebuild(game):
    g = game
    g.db.new_game("밤", "female-f")
    for _ in range(10):
        g.db.perform_action("social", "GOOD")
    g.state = g.db.get_character()
    g._start_play(intro=False)
    g._night_then_rebuild()
    assert g.fade_text.text.endswith("일차 아침")
    wait_for(lambda: g.mode == "play")
    assert g.world.stage_key == "kinder"


def test_mute_stops_jingle_ducking(game):
    g = game
    g.sound.duck_time = 2.0
    g.input("m")
    assert g.sound.muted and g.sound.duck_time == 0
    g.sound.jingle("jingle_levelup")        # 음소거 중에는 건너뛴다
    assert g.sound.duck_time == 0
    g.input("m")
