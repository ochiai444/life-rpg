import pytest

from life_rpg.db import Database
from life_rpg.growth import (
    STAGES, UNIVERSITY_LEVEL, XP_PER_ACTION, CharacterState, admission, apply_action, next_stage,
    stage_for_level, stage_title, university_year,
)


def play_until_university(state, policy):
    while state.university is None:
        state = apply_action(state, policy(state)).state
    return state


@pytest.mark.parametrize("level,stage", [
    (1, "baby"), (2, "baby"), (3, "kinder"), (5, "elementary"), (8, "middle"),
    (11, "high"), (13, "high"), (14, "university"), (30, "university"),
])
def test_stage_for_level(level, stage):
    assert stage_for_level(level).key == stage


def test_action_gives_xp_stats_and_fatigue():
    result = apply_action(CharacterState(), "intel")
    s = result.state
    assert s.xp == XP_PER_ACTION
    assert s.turn == 1
    assert s.stats["intel"] == 3 and s.stats["sense"] == 1
    assert s.fatigue == 20


def test_action_does_not_mutate_original():
    original = CharacterState()
    apply_action(original, "intel")
    assert original.xp == 0 and original.stats["intel"] == 0


def test_fatigue_reduces_gains_and_rest_recovers():
    tired = apply_action(CharacterState(fatigue=70), "intel").state
    assert tired.stats["intel"] == 1
    exhausted = apply_action(CharacterState(fatigue=100), "intel").state
    assert exhausted.stats["intel"] == 0
    rested = apply_action(CharacterState(fatigue=100), "rest").state
    assert rested.fatigue == 60
    assert rested.xp == XP_PER_ACTION   # 쉬어도 시간(턴)은 흐른다


def test_stage_changes_on_level_up():
    # 아기 → 유치원생은 Lv.3 (= 200 XP = 10턴)
    state = CharacterState(xp=180)
    result = apply_action(state, "rest")
    assert result.stage_changed is not None and result.stage_changed.key == "kinder"
    assert apply_action(CharacterState(xp=100), "rest").stage_changed is None


def test_admission_tier_and_major():
    assert admission({"intel": 130, "strength": 50, "sense": 50, "social": 50}) == ("[S] 한빛대학교", "컴퓨터공학과")
    assert admission({"intel": 40, "strength": 40, "sense": 30, "social": 100}) == ("[A] 푸른숲대학교", "경영학과")
    assert admission({"intel": 20, "strength": 60, "sense": 30, "social": 30}) == ("[B] 새싹대학교", "체육교육과")
    assert admission({"intel": 0, "strength": 0, "sense": 0, "social": 0}) == ("[C] 들꽃대학교", "컴퓨터공학과")


def test_reaching_university_level_decides_admission_once():
    state = play_until_university(CharacterState(), lambda s: "rest" if s.fatigue >= 50 else "social")
    assert state.level == UNIVERSITY_LEVEL
    assert state.turn == (UNIVERSITY_LEVEL - 1) * 100 // XP_PER_ACTION
    assert state.major == "경영학과"
    assert state.university.startswith("[")
    with pytest.raises(ValueError):
        apply_action(state, "intel")   # 대학생은 성적으로 성장


def test_good_management_beats_never_resting():
    careful = play_until_university(
        CharacterState(), lambda s: "rest" if s.fatigue >= 55 else ("intel", "strength", "sense", "social")[s.turn % 4])
    reckless = play_until_university(CharacterState(), lambda s: "intel")
    assert careful.university.startswith("[A]")     # 미니게임 GOOD 기준
    assert reckless.university.startswith("[C]")


def test_minigame_skill_reaches_s_rank():
    policy = lambda s: "rest" if s.fatigue >= 55 else ("intel", "strength", "sense", "social")[s.turn % 4]
    state = CharacterState()
    while state.university is None:
        state = apply_action(state, policy(state), "GREAT").state
    assert state.university.startswith("[S]")


def test_grade_multiplies_main_gain():
    gains = {g: apply_action(CharacterState(), "intel", g).state.stats["intel"]
             for g in ("PERFECT", "GREAT", "GOOD", "BAD")}
    assert gains == {"PERFECT": 6, "GREAT": 4, "GOOD": 3, "BAD": 2}
    with pytest.raises(ValueError):
        apply_action(CharacterState(), "intel", "AMAZING")


def test_grade_does_not_help_when_tired():
    assert apply_action(CharacterState(fatigue=70), "intel", "PERFECT").state.stats["intel"] == 1
    assert apply_action(CharacterState(fatigue=100), "intel", "PERFECT").state.stats["intel"] == 0


def test_day_and_slots_with_night_sleep():
    state = CharacterState()
    assert (state.day, state.slot) == (1, "아침")
    r1 = apply_action(state, "intel")              # 아침: 피로 +20
    r2 = apply_action(r1.state, "intel")           # 오후: 피로 +20 → 40
    assert (r2.state.day, r2.state.slot) == (1, "저녁") and not r2.new_day
    r3 = apply_action(r2.state, "intel")           # 저녁: +20 → 60, 밤잠 -25 → 35
    assert r3.new_day and (r3.state.day, r3.state.slot) == (2, "아침")
    assert r3.state.fatigue == 35
    assert r3.gains["fatigue"] == -5


def test_result_reports_gains_and_exhaustion():
    r = apply_action(CharacterState(), "strength", "PERFECT")
    assert r.gains["strength"] == 6 and r.gains["social"] == 1 and r.grade == "PERFECT"
    assert apply_action(CharacterState(fatigue=100), "intel").exhausted
    assert apply_action(CharacterState(), "rest").grade is None


@pytest.mark.parametrize("xp,age", [(0, 0), (150, 3), (200, 4), (400, 7), (690, 12), (700, 13), (1000, 16),
                                    (1290, 18), (1300, 19), (1700, 20)])
def test_age(xp, age):
    state = CharacterState(xp=xp, university="[A] 푸른숲대학교" if xp >= 1300 else None)
    assert state.age == age


def test_university_year_and_title():
    assert [university_year(lv) for lv in (14, 17, 18, 22, 26, 40)] == [1, 1, 2, 3, 4, 4]
    state = CharacterState(xp=(18 - 1) * 100, university="[A] 푸른숲대학교", major="경영학과")
    assert stage_title(state) == "🎓 [A] 푸른숲대학교 경영학과 2학년"


def test_every_growth_stage_has_five_actions():
    for stage in STAGES[:-1]:
        assert [a.key for a in stage.actions] == ["intel", "strength", "sense", "social", "rest"]


# ---------- DB 연동 ----------

def test_perform_action_persists(tmp_path):
    path = tmp_path / "g.db"
    db = Database(path)
    db.new_game("하늘")
    db.perform_action("intel")
    db.perform_action("rest")
    db.close()

    db = Database(path)
    state = db.get_character()
    assert (state.name, state.turn, state.xp, state.stats["intel"], state.fatigue) == ("하늘", 2, 40, 3, 0)
    diary = [text for _, text in db.list_diary()]
    assert diary[-1] == "👶 하늘이(가) 태어났다!"
    assert len(diary) == 3
    db.close()


def test_admission_saved_and_grades_continue(tmp_path):
    db = Database(tmp_path / "g.db")
    db.new_game("하늘")
    while db.get_character().university is None:
        state = db.get_character()
        db.perform_action("rest" if state.fatigue >= 50 else "intel")
    state = db.get_character()
    assert state.major == "컴퓨터공학과"
    assert any("입학했다" in text for _, text in db.list_diary())

    # 대학생이 되면 성적 입력으로 XP가 이어서 쌓인다
    xp_before = state.xp
    cid = db.add_course("자료구조", "2026-1", 3)
    db.add_assessment(cid, "중간고사", 30, 50, 45)
    assert db.get_xp() == xp_before + 20
    with pytest.raises(ValueError):
        db.perform_action("intel")
    db.close()


def test_new_game_resets_everything(tmp_path):
    db = Database(tmp_path / "g.db")
    db.perform_action("intel")
    cid = db.add_course("자료구조", "2026-1", 3)
    db.add_assessment(cid, "중간고사", 30, 50, 45)
    db.new_game("바다")
    state = db.get_character()
    assert (state.name, state.xp, state.turn, sum(state.stats.values())) == ("바다", 0, 0, 0)
    assert db.list_courses() == []
    assert len(db.list_diary()) == 1
    db.close()


def test_old_database_is_migrated(tmp_path):
    """첫 버전(성장 기능 없음)으로 만든 DB 파일도 열린다."""
    import sqlite3
    path = tmp_path / "old.db"
    conn = sqlite3.connect(path)
    conn.executescript("""
        CREATE TABLE character (id INTEGER PRIMARY KEY CHECK (id = 1),
                                name TEXT NOT NULL DEFAULT '모험가',
                                xp INTEGER NOT NULL DEFAULT 0);
        INSERT INTO character (id, xp) VALUES (1, 40);
    """)
    conn.commit()
    conn.close()

    db = Database(path)
    state = db.get_character()
    assert state.xp == 40 and state.fatigue == 0 and state.university is None
    db.close()


def test_next_stage():
    assert next_stage(STAGES[0]).key == "kinder"
    assert next_stage(STAGES[-2]).key == "university"
    assert next_stage(STAGES[-1]) is None   # 대학생 다음 단계는 없다


def test_stage_title_before_university():
    assert stage_title(CharacterState()) == "👶 아기"
    assert stage_title(CharacterState(xp=(11 - 1) * 100)) == "📝 고등학생"


def test_unknown_action_rejected():
    with pytest.raises(ValueError):
        apply_action(CharacterState(), "dance")



def test_rest_message_shows_real_recovery():
    from life_rpg.growth import CharacterState, apply_action
    fresh = CharacterState(xp=0, fatigue=0)
    r = apply_action(fresh, "rest")
    assert "피로 -" not in r.message and r.gains["fatigue"] == 0
    tired = CharacterState(xp=0, fatigue=30)
    r = apply_action(tired, "rest")
    assert "피로 -30" in r.message and r.gains["fatigue"] == -30


def test_admission_fatigue_gain_matches_reset():
    from life_rpg.growth import CharacterState, apply_action
    s = CharacterState(xp=1280, fatigue=30, turn=64)
    r = apply_action(s, "social", "GOOD")
    assert r.admitted and r.state.fatigue == 0 and r.gains["fatigue"] == -30
