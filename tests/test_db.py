import pytest

from life_rpg.db import Database
from life_rpg.logic import level_for_xp


@pytest.fixture
def db_path(tmp_path):
    return tmp_path / "test.db"


@pytest.fixture
def db(db_path):
    database = Database(db_path)
    yield database
    database.close()


def test_course_crud(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    assert [c.name for c in db.list_courses()] == ["자료구조"]

    db.update_course(cid, "알고리즘", "2026-2", 2)
    course = db.get_course(cid)
    assert (course.name, course.semester, course.credits) == ("알고리즘", "2026-2", 2)

    db.delete_course(cid)
    assert db.list_courses() == []


def test_course_validation(db):
    with pytest.raises(ValueError):
        db.add_course("   ", "2026-1", 3)
    with pytest.raises(ValueError):
        db.add_course("자료구조", "2026-1", 0)


def test_first_score_gives_20_xp_once(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    aid, gained = db.add_assessment(cid, "중간고사", 30, 50, 45)
    assert gained == 20
    assert db.get_xp() == 20

    # 같은 성적으로 다시 저장해도, 다른 점수로 고쳐도 추가 XP 없음
    assert db.update_assessment(aid, "중간고사", 30, 50, 45) == 0
    assert db.update_assessment(aid, "중간고사", 30, 50, 48) == 0
    # 점수를 지웠다가 다시 넣어도 추가 XP 없음
    assert db.update_assessment(aid, "중간고사", 30, 50, None) == 0
    assert db.update_assessment(aid, "중간고사", 30, 50, 40) == 0
    assert db.get_xp() == 20


def test_score_entered_later_gives_xp(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    aid, gained = db.add_assessment(cid, "기말고사", 40, 100, None)
    assert gained == 0
    assert db.get_xp() == 0

    assert db.update_assessment(aid, "기말고사", 40, 100, 80) == 20
    assert db.update_assessment(aid, "기말고사", 40, 100, 90) == 0
    assert db.get_xp() == 20


def test_level_up_every_100_xp(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    for i in range(5):
        db.add_assessment(cid, f"퀴즈{i}", 10, 10, 10)
    assert db.get_xp() == 100
    assert level_for_xp(db.get_xp()) == 2


def test_invalid_score_rejected_without_xp(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    with pytest.raises(ValueError):
        db.add_assessment(cid, "중간고사", 30, 50, 60)
    assert db.list_assessments(cid) == []
    assert db.get_xp() == 0


def test_recreated_assessment_counts_as_new_and_gives_xp_again(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    aid, gained = db.add_assessment(cid, "중간고사", 30, 50, 45)
    assert gained == 20

    # 삭제해도 이미 얻은 XP는 유지
    db.delete_assessment(aid)
    assert db.get_xp() == 20

    # 같은 이름으로 다시 만들어도 새 항목이므로 다시 20 XP
    new_id, gained = db.add_assessment(cid, "중간고사", 30, 50, 45)
    assert new_id != aid
    assert gained == 20
    assert db.get_xp() == 40

    # 새 항목도 수정으로는 추가 XP 없음
    assert db.update_assessment(new_id, "중간고사", 30, 50, 47) == 0
    assert db.get_xp() == 40


def test_delete_course_removes_assessments_but_keeps_xp(db):
    cid = db.add_course("자료구조", "2026-1", 3)
    db.add_assessment(cid, "중간고사", 30, 50, 45)
    db.delete_course(cid)
    assert db.list_assessments(cid) == []
    assert db.get_xp() == 20


def test_data_persists_after_reopen(db_path):
    first = Database(db_path)
    cid = first.add_course("자료구조", "2026-1", 3)
    aid, _ = first.add_assessment(cid, "중간고사", 30, 50, 45)
    first.close()

    # 앱을 다시 실행한 상황
    second = Database(db_path)
    assert [c.name for c in second.list_courses()] == ["자료구조"]
    item = second.get_assessment(aid)
    assert (item.score, item.max_score, item.weight, item.xp_awarded) == (45, 50, 30, True)
    assert second.get_xp() == 20

    # 재실행 후 같은 항목을 수정해도 XP가 다시 지급되지 않음
    assert second.update_assessment(aid, "중간고사", 30, 50, 47) == 0
    assert second.get_xp() == 20
    second.close()


def test_db_path_from_env_var(tmp_path, monkeypatch):
    path = tmp_path / "env.db"
    monkeypatch.setenv("LIFE_RPG_DB", str(path))
    database = Database()
    database.close()
    assert path.exists()


def test_db_default_path_without_env_var(tmp_path, monkeypatch):
    # 실제 data/life_rpg.db를 건드리지 않도록 기본 경로를 임시 폴더로 바꾼다
    import life_rpg.db as db_module
    path = tmp_path / "nested" / "default.db"
    monkeypatch.delenv("LIFE_RPG_DB", raising=False)
    monkeypatch.setattr(db_module, "DEFAULT_DB_PATH", path)
    database = Database()
    database.close()
    assert path.exists()   # 없는 폴더도 만들어진다


def test_rename_character(db):
    assert db.get_character_name() == "모험가"
    db.rename_character("  하늘  ")
    assert db.get_character_name() == "하늘"
    with pytest.raises(ValueError):
        db.rename_character("   ")
    assert db.get_character_name() == "하늘"



# ---------------- Codex 검수 회귀 테스트 ----------------

def test_stale_connection_cannot_write_after_new_game(db_path):
    import sqlite3
    from life_rpg.db import StaleDataError
    game_db = Database(db_path)
    window = Database(db_path)              # 예전 캐릭터 때 열어 둔 성적 창
    course = window.add_course("자료구조", "1-1", 3)
    game_db.new_game("아기")                  # 게임에서 새로 시작
    for action in (lambda: window.add_course("알고리즘", "1-1", 3),
                   lambda: window.add_assessment(course, "중간", 30, 100, 90),
                   lambda: window.update_course(course, "x", "1-1", 3)):
        with pytest.raises(StaleDataError):
            action()
    assert game_db.get_xp() == 0 and game_db.list_courses() == []
    game_db.add_course("새 과목", "1-1", 3)    # 새 게임을 연 쪽은 계속 쓸 수 있다
    window.close()
    game_db.close()
    assert sqlite3


def test_missing_rows_raise_value_error(db):
    cid = db.add_course("자료구조", "1-1", 3)
    aid, _ = db.add_assessment(cid, "중간", 30, 100, None)
    db.delete_course(cid)
    with pytest.raises(ValueError, match="과목을 찾을 수 없어요"):
        db.add_assessment(cid, "기말", 30, 100, 80)
    with pytest.raises(ValueError, match="과목을 찾을 수 없어요"):
        db.update_course(cid, "x", "1-1", 3)
    with pytest.raises(ValueError, match="평가 항목을 찾을 수 없어요"):
        db.update_assessment(aid, "중간", 30, 100, 90)
    assert db.get_xp() == 0


def test_perform_action_locks_database_while_reading(db_path, monkeypatch):
    import sqlite3
    import life_rpg.db as dbmod
    game_db = Database(db_path)
    other = sqlite3.connect(str(db_path), timeout=0.05)
    real = dbmod.apply_action
    blocked = []

    def apply_and_try_other_write(state, key, grade):
        try:                                # 그사이 다른 창이 XP를 쓰려고 하면 기다려야 한다
            other.execute("UPDATE character SET xp = xp + 20 WHERE id = 1")
        except sqlite3.OperationalError as e:
            blocked.append(str(e))
        return real(state, key, grade)

    monkeypatch.setattr(dbmod, "apply_action", apply_and_try_other_write)
    game_db.perform_action("intel", "GOOD")
    assert blocked and "locked" in blocked[0]
    assert game_db.get_xp() == 20
    other.close()
    game_db.close()


def test_old_database_gets_new_columns(tmp_path):
    import sqlite3
    path = tmp_path / "old.db"
    conn = sqlite3.connect(str(path))       # look·generation 열이 없던 예전 DB
    conn.executescript(
        "CREATE TABLE character (id INTEGER PRIMARY KEY CHECK (id = 1), name TEXT NOT NULL DEFAULT '모험가', "
        "xp INTEGER NOT NULL DEFAULT 0);"
        "INSERT INTO character (id, name, xp) VALUES (1, '옛날', 40);")
    conn.commit()
    conn.close()
    db = Database(path)
    assert db.get_look() == "female-b" and db.generation == 0 and db.get_xp() == 40
    db._add_column("look", "TEXT")          # 다른 프로세스가 먼저 더한 열이어도 오류 없음
    db.close()



def test_old_university_save_gets_admission(tmp_path):
    import sqlite3
    path = tmp_path / "old_uni.db"
    conn = sqlite3.connect(str(path))       # 진학 정보가 없던 예전 저장 (XP 1300 = Lv.14)
    conn.executescript(
        "CREATE TABLE character (id INTEGER PRIMARY KEY CHECK (id = 1), name TEXT NOT NULL DEFAULT '모험가', "
        "xp INTEGER NOT NULL DEFAULT 0);"
        "INSERT INTO character (id, name, xp) VALUES (1, '옛날', 1300);")
    conn.commit()
    conn.close()
    db = Database(path)
    s = db.get_character()
    assert s.stage.key == "university" and s.university and s.major and s.ending
    assert any("예전 저장" in text for _, text in db.list_diary(5))
    db.close()
    again = Database(path)                  # 두 번째 열 때는 그대로
    assert again.get_character().university == s.university
    again.close()


def test_rename_respects_new_game_guard(db_path):
    from life_rpg.db import StaleDataError
    a = Database(db_path)
    b = Database(db_path)
    a.new_game("새 캐릭터")
    with pytest.raises(StaleDataError):
        b.rename_character("옛 창")
    a.rename_character("바뀐 이름")
    assert a.get_character_name() == "바뀐 이름"
    a.close()
    b.close()


def test_failed_commit_does_not_leave_transaction_open(db):
    db.conn.execute("CREATE TABLE parent (id INTEGER PRIMARY KEY)")
    db.conn.execute("CREATE TABLE child (pid INTEGER REFERENCES parent(id) DEFERRABLE INITIALLY DEFERRED)")
    db.conn.commit()
    import sqlite3
    with pytest.raises(sqlite3.IntegrityError):
        with db._write(check=False):         # 지연 외래 키 위반 → commit 때 실패
            db.conn.execute("INSERT INTO child (pid) VALUES (999)")
    assert not db.conn.in_transaction
    db.add_course("다음 쓰기", "1-1", 3)     # 이어서 쓰기가 된다
