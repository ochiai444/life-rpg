import pytest

from life_rpg.db import Database
from life_rpg.endings import ACHIEVEMENTS, ENDINGS, achievements_for, ending_for
from life_rpg.growth import CharacterState, apply_action


def stats(i, st, se, so):
    return {"intel": i, "strength": st, "sense": se, "social": so}


@pytest.mark.parametrize("values,key", [
    (stats(120, 90, 80, 60), "top_student"),
    (stats(60, 55, 50, 70), "allrounder"),
    (stats(100, 20, 30, 10), "genius_dev"),
    (stats(10, 95, 30, 20), "athlete"),
    (stats(10, 30, 92, 20), "artist"),
    (stats(10, 30, 20, 99), "leader"),
    (stats(30, 30, 30, 20), "slow_life"),
    (stats(60, 40, 45, 30), "ordinary"),
])
def test_ending_for(values, key):
    assert ending_for(values).key == key


def test_endings_and_achievements_have_unique_keys():
    assert len({e.key for e in ENDINGS}) == len(ENDINGS) == 8
    assert len({a.key for a in ACHIEVEMENTS}) == len(ACHIEVEMENTS)


def test_achievements_for_state():
    assert achievements_for(CharacterState()) == set()
    result = apply_action(CharacterState(), "intel", "PERFECT")
    assert achievements_for(result.state, result) == {"first_step", "perfect"}
    tired = apply_action(CharacterState(fatigue=100), "intel")
    assert "exhausted" in achievements_for(tired.state, tired)
    late = CharacterState(turn=21, xp=1000, stats=stats(80, 40, 40, 40))
    assert {"week", "school_kid", "teenager", "specialist", "balanced"} <= achievements_for(late)
    uni = CharacterState(xp=1300, university="[S] 한빛대학교", major="경영학과")
    assert {"freshman", "s_rank"} <= achievements_for(uni)
    assert "first_grade" in achievements_for(uni, has_grades=True)


# ---------- DB ----------

@pytest.fixture
def db(tmp_path):
    database = Database(tmp_path / "e.db")
    database.new_game("하늘")
    yield database
    database.close()


def test_perform_action_unlocks_achievements_once(db):
    outcome = db.perform_action("intel", "PERFECT")
    assert [a.key for a in outcome.achievements] == ["first_step", "perfect"]
    assert db.perform_action("intel", "PERFECT").achievements == []
    assert db.unlocked_achievements() == {"first_step", "perfect"}
    diary = [text for _, text in db.list_diary()]
    assert diary[0].startswith("[PERFECT] 그림책 보기!")


def test_night_is_written_to_diary(db):
    for _ in range(3):
        db.perform_action("social")
    assert any("1일차가 저물었다" in text for _, text in db.list_diary())


def play_to_university(db, grade="GOOD"):
    outcome = None
    while db.get_character().university is None:
        state = db.get_character()
        key = "rest" if state.fatigue >= 55 else ("intel", "strength", "sense", "social")[state.turn % 4]
        outcome = db.perform_action(key, grade)
    return outcome


def test_admission_decides_and_records_ending(db):
    outcome = play_to_university(db, "GREAT")
    assert outcome.result.admitted and outcome.ending is not None and outcome.new_ending
    state = db.get_character()
    assert state.ending == outcome.ending.key
    record = db.unlocked_endings()[state.ending]
    assert (record["name"], record["university"]) == ("하늘", state.university)
    assert "freshman" in db.unlocked_achievements()


def test_collection_survives_new_game(db):
    first = play_to_university(db, "GREAT")
    db.new_game("바다")
    assert db.get_character().ending is None
    assert first.ending.key in db.unlocked_endings()
    assert "freshman" in db.unlocked_achievements()
    second = play_to_university(db, "GREAT")
    assert second.ending.key == first.ending.key and not second.new_ending
    assert db.unlocked_endings()[first.ending.key]["name"] == "하늘"   # 처음 본 캐릭터 기록 유지


def test_sync_achievements_after_grades(db):
    play_to_university(db)
    assert db.sync_achievements() == []
    cid = db.add_course("자료구조", "2026-1", 3)
    db.add_assessment(cid, "중간고사", 30, 50, 45)
    assert [a.key for a in db.sync_achievements()] == ["first_grade"]


def test_new_game_stores_look(db):
    assert db.get_look() == "female-b"            # 기본 모습
    db.new_game("바다", "male-c")
    assert db.get_look() == "male-c"
    with pytest.raises(ValueError):
        db.new_game("바다", "  ")
