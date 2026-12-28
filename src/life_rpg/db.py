"""SQLite 저장 계층. 과목, 평가 항목, 캐릭터(XP)를 관리한다."""

from __future__ import annotations

import os
import sqlite3
from contextlib import contextmanager
from dataclasses import dataclass
from pathlib import Path

from .paths import default_db_path
from .endings import ACHIEVEMENTS_BY_KEY, Achievement, Ending, achievements_for, ending_for
from .growth import STAT_KEYS, ActionResult, CharacterState, admission, apply_action
from .logic import XP_PER_FIRST_SCORE, validate_assessment

# 프로젝트 루트의 data/life_rpg.db. 환경변수 LIFE_RPG_DB로 바꿀 수 있다.
DEFAULT_DB_PATH = default_db_path()

SCHEMA = """
CREATE TABLE IF NOT EXISTS courses (
    id        INTEGER PRIMARY KEY AUTOINCREMENT,
    name      TEXT    NOT NULL,
    semester  TEXT    NOT NULL DEFAULT '',
    credits   INTEGER NOT NULL DEFAULT 3 CHECK (credits > 0)
);

CREATE TABLE IF NOT EXISTS assessments (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    course_id   INTEGER NOT NULL REFERENCES courses(id) ON DELETE CASCADE,
    name        TEXT    NOT NULL,
    weight      REAL    NOT NULL CHECK (weight BETWEEN 0 AND 100),
    max_score   REAL    NOT NULL CHECK (max_score > 0),
    score       REAL,
    -- 이 항목에 대해 '첫 성적 입력' XP를 이미 지급했는지. 한 번 1이 되면 다시 0이 되지 않는다.
    xp_awarded  INTEGER NOT NULL DEFAULT 0 CHECK (xp_awarded IN (0, 1))
);

CREATE TABLE IF NOT EXISTS character (
    id    INTEGER PRIMARY KEY CHECK (id = 1),
    name  TEXT    NOT NULL DEFAULT '모험가',
    xp    INTEGER NOT NULL DEFAULT 0 CHECK (xp >= 0)
);

-- 성장 일기: 육성 단계에서 한 행동과 성장 이벤트 기록
CREATE TABLE IF NOT EXISTS diary (
    id    INTEGER PRIMARY KEY AUTOINCREMENT,
    turn  INTEGER NOT NULL,
    text  TEXT    NOT NULL
);

-- 업적과 엔딩 도감: 새 게임을 해도 지우지 않는다
CREATE TABLE IF NOT EXISTS achievements (
    key          TEXT PRIMARY KEY,
    unlocked_at  TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

CREATE TABLE IF NOT EXISTS endings (
    key          TEXT PRIMARY KEY,
    name         TEXT NOT NULL,      -- 처음 이 엔딩을 본 캐릭터
    university   TEXT NOT NULL,
    major        TEXT NOT NULL,
    unlocked_at  TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

INSERT OR IGNORE INTO character (id) VALUES (1);
"""

# 첫 버전 이후 character 테이블에 추가된 열. 예전 DB 파일도 열 수 있도록 없으면 추가한다.
CHARACTER_EXTRA_COLUMNS = {
    "intel": "INTEGER NOT NULL DEFAULT 0",
    "strength": "INTEGER NOT NULL DEFAULT 0",
    "sense": "INTEGER NOT NULL DEFAULT 0",
    "social": "INTEGER NOT NULL DEFAULT 0",
    "fatigue": "INTEGER NOT NULL DEFAULT 0",
    "turn": "INTEGER NOT NULL DEFAULT 0",
    "university": "TEXT",
    "major": "TEXT",
    "ending": "TEXT",
    "look": "TEXT NOT NULL DEFAULT 'female-b'",     # 3D 캐릭터 모습 (assets/models/people)
    "generation": "INTEGER NOT NULL DEFAULT 0",      # 새 게임마다 +1 (오래된 성적 창의 쓰기를 막는다)
}

STALE_MESSAGE = "새 게임이 시작되어 이 창의 정보가 오래되었어요. 창을 닫고 다시 열어 주세요."


class StaleDataError(ValueError):
    """이 연결을 연 뒤에 새 게임이 시작되었다."""


@dataclass
class PlayOutcome:
    """행동 한 번의 결과 + 이번에 새로 해금된 업적·엔딩."""
    result: ActionResult
    achievements: list[Achievement]
    ending: Ending | None           # 이번 행동으로 진학하며 정해진 엔딩
    new_ending: bool = False        # 엔딩 도감에 처음 등록되었는지


@dataclass
class Course:
    id: int
    name: str
    semester: str
    credits: int


@dataclass
class Assessment:
    id: int
    course_id: int
    name: str
    weight: float
    max_score: float
    score: float | None
    xp_awarded: bool


class Database:
    def __init__(self, path: str | Path | None = None) -> None:
        if path is None:
            path = os.environ.get("LIFE_RPG_DB") or DEFAULT_DB_PATH
        self.path = str(path)   # 성적 관리 창(별도 프로세스)이 같은 파일을 열 때 사용
        if str(path) != ":memory:":
            Path(path).parent.mkdir(parents=True, exist_ok=True)
        self.conn = sqlite3.connect(str(path))
        self.conn.row_factory = sqlite3.Row
        self.conn.execute("PRAGMA foreign_keys = ON")
        with self.conn:
            self.conn.executescript(SCHEMA)
        self._migrate()
        self._repair_admission()
        self.generation = self._current_generation()

    def _migrate(self) -> None:
        """예전 DB에 없는 열을 더한다. 두 프로세스가 동시에 열어도 안전하게 (잠근 뒤 다시 확인)."""
        with self._write(check=False):
            existing = {r["name"] for r in self.conn.execute("PRAGMA table_info(character)")}
            for column, definition in CHARACTER_EXTRA_COLUMNS.items():
                if column not in existing:
                    self._add_column(column, definition)

    def _repair_admission(self) -> None:
        """진학 기능이 생기기 전 저장 파일은 대학생 레벨(XP 1300 이상)인데 대학·학과가 비어 있어
        아무 행동도 못 하고 성적 창도 열리지 않는다. 지금 스탯으로 진학과 엔딩을 정해 이어서 할 수 있게 한다."""
        with self._write(check=False):
            state = self.get_character()
            if state.stage.key != "university" or state.university:
                return
            university, major = admission(state.stats)
            ending = ending_for(state.stats)
            self.conn.execute("UPDATE character SET university = ?, major = ?, ending = ? WHERE id = 1",
                              (university, major, ending.key))
            self.conn.execute("INSERT OR IGNORE INTO endings (key, name, university, major) VALUES (?, ?, ?, ?)",
                              (ending.key, state.name, university, major))
            self._write_diary(state.turn, f"🏫 {university} {major}에 입학했다! (예전 저장 파일을 이어서 시작)")

    def _add_column(self, column: str, definition: str) -> None:
        try:
            self.conn.execute(f"ALTER TABLE character ADD COLUMN {column} {definition}")
        except sqlite3.OperationalError as e:
            if "duplicate column" not in str(e):
                raise

    def _current_generation(self) -> int:
        row = self.conn.execute("SELECT generation FROM character WHERE id = 1").fetchone()
        return row["generation"] if row else 0

    @contextmanager
    def _write(self, check: bool = True):
        """쓰기 트랜잭션. 시작할 때 DB를 잠가(BEGIN IMMEDIATE) 읽고 쓰는 사이에 다른 프로세스가 끼지 못한다.

        check: 이 연결을 연 뒤 새 게임이 시작되었으면 StaleDataError (오래된 성적 창 보호).
        """
        self.conn.execute("BEGIN IMMEDIATE")
        try:
            if check and self._current_generation() != self.generation:
                raise StaleDataError(STALE_MESSAGE)
            yield
            self.conn.commit()      # commit이 실패해도 아래에서 되돌려, 트랜잭션이 열린 채 남지 않게
        except BaseException:
            if self.conn.in_transaction:
                self.conn.rollback()
            raise

    def close(self) -> None:
        self.conn.close()

    # ---------- 과목 ----------
    def list_courses(self) -> list[Course]:
        rows = self.conn.execute(
            "SELECT id, name, semester, credits FROM courses ORDER BY semester, name, id"
        )
        return [Course(**dict(r)) for r in rows]

    def get_course(self, course_id: int) -> Course | None:
        row = self.conn.execute(
            "SELECT id, name, semester, credits FROM courses WHERE id = ?", (course_id,)
        ).fetchone()
        return Course(**dict(row)) if row else None

    def add_course(self, name: str, semester: str, credits: int) -> int:
        name = _require_text(name, "과목명")
        with self._write():
            cur = self.conn.execute(
                "INSERT INTO courses (name, semester, credits) VALUES (?, ?, ?)",
                (name, semester.strip(), _positive_int(credits)),
            )
        return cur.lastrowid

    def update_course(self, course_id: int, name: str, semester: str, credits: int) -> None:
        name = _require_text(name, "과목명")
        with self._write():
            cur = self.conn.execute(
                "UPDATE courses SET name = ?, semester = ?, credits = ? WHERE id = ?",
                (name, semester.strip(), _positive_int(credits), course_id),
            )
            if cur.rowcount != 1:
                raise ValueError(MISSING_COURSE)

    def delete_course(self, course_id: int) -> None:
        """과목과 그 평가 항목을 삭제한다. 이미 받은 XP는 회수하지 않는다."""
        with self._write():
            self.conn.execute("DELETE FROM courses WHERE id = ?", (course_id,))

    # ---------- 평가 항목 ----------
    def list_assessments(self, course_id: int) -> list[Assessment]:
        rows = self.conn.execute(
            "SELECT id, course_id, name, weight, max_score, score, xp_awarded "
            "FROM assessments WHERE course_id = ? ORDER BY id",
            (course_id,),
        )
        return [_to_assessment(r) for r in rows]

    def get_assessment(self, assessment_id: int) -> Assessment | None:
        row = self.conn.execute(
            "SELECT id, course_id, name, weight, max_score, score, xp_awarded "
            "FROM assessments WHERE id = ?",
            (assessment_id,),
        ).fetchone()
        return _to_assessment(row) if row else None

    def add_assessment(
        self, course_id: int, name: str, weight: float, max_score: float, score: float | None
    ) -> tuple[int, int]:
        """평가 항목을 추가한다. 반환: (새 항목 id, 이번에 얻은 XP)."""
        name = _require_text(name, "평가 항목명")
        validate_assessment(score, max_score, weight)
        with self._write():
            try:
                cur = self.conn.execute(
                    "INSERT INTO assessments (course_id, name, weight, max_score, score) "
                    "VALUES (?, ?, ?, ?, ?)",
                    (course_id, name, weight, max_score, score),
                )
            except sqlite3.IntegrityError:          # 과목이 이미 지워졌다
                raise ValueError(MISSING_COURSE) from None
            gained = self._award_first_score_xp(cur.lastrowid)
        return cur.lastrowid, gained

    def update_assessment(
        self, assessment_id: int, name: str, weight: float, max_score: float, score: float | None
    ) -> int:
        """평가 항목을 수정한다. 반환: 이번에 얻은 XP (처음 성적을 넣은 경우에만 20)."""
        name = _require_text(name, "평가 항목명")
        validate_assessment(score, max_score, weight)
        with self._write():
            cur = self.conn.execute(
                "UPDATE assessments SET name = ?, weight = ?, max_score = ?, score = ? "
                "WHERE id = ?",
                (name, weight, max_score, score, assessment_id),
            )
            if cur.rowcount != 1:
                raise ValueError(MISSING_ASSESSMENT)
            return self._award_first_score_xp(assessment_id)

    def delete_assessment(self, assessment_id: int) -> None:
        """평가 항목을 삭제한다. 이미 받은 XP는 회수하지 않는다."""
        with self._write():
            self.conn.execute("DELETE FROM assessments WHERE id = ?", (assessment_id,))

    def _award_first_score_xp(self, assessment_id: int) -> int:
        """성적이 있고 아직 XP를 받지 않은 항목이면 XP를 지급한다.

        플래그를 0→1로 바꾸는 UPDATE가 성공한 경우에만 XP를 더하므로,
        같은 항목을 몇 번 수정해도 XP는 한 번만 지급된다.
        호출하는 쪽의 트랜잭션 안에서 실행된다.
        """
        cur = self.conn.execute(
            "UPDATE assessments SET xp_awarded = 1 "
            "WHERE id = ? AND xp_awarded = 0 AND score IS NOT NULL",
            (assessment_id,),
        )
        if cur.rowcount != 1:
            return 0
        self.conn.execute(
            "UPDATE character SET xp = xp + ? WHERE id = 1", (XP_PER_FIRST_SCORE,)
        )
        return XP_PER_FIRST_SCORE

    # ---------- 캐릭터 ----------
    def get_xp(self) -> int:
        return self.conn.execute("SELECT xp FROM character WHERE id = 1").fetchone()["xp"]

    def get_character_name(self) -> str:
        return self.conn.execute("SELECT name FROM character WHERE id = 1").fetchone()["name"]

    def get_character(self) -> CharacterState:
        row = self.conn.execute("SELECT * FROM character WHERE id = 1").fetchone()
        return CharacterState(
            name=row["name"], xp=row["xp"], stats={k: row[k] for k in STAT_KEYS},
            fatigue=row["fatigue"], turn=row["turn"],
            university=row["university"], major=row["major"], ending=row["ending"],
        )

    def get_look(self) -> str:
        return self.conn.execute("SELECT look FROM character WHERE id = 1").fetchone()["look"]

    def rename_character(self, name: str) -> None:
        name = _require_text(name, "이름")
        with self._write():
            self.conn.execute("UPDATE character SET name = ? WHERE id = 1", (name,))

    def perform_action(self, action_key: str, grade: str = "GOOD") -> PlayOutcome:
        """육성 행동을 수행하고 결과(스탯, XP, 단계, 진학, 엔딩, 업적)를 저장한다.

        grade: 미니게임 등급 (PERFECT/GREAT/GOOD/BAD).
        """
        with self._write():
            # 읽기도 잠근 트랜잭션 안에서: 성적 창이 그사이 XP를 더해도 덮어쓰지 않는다
            result = apply_action(self.get_character(), action_key, grade)
            s = result.state
            ending = None
            new_ending = False
            if result.admitted:
                ending = ending_for(s.stats)
                s.ending = ending.key
            self.conn.execute(
                "UPDATE character SET xp = ?, intel = ?, strength = ?, sense = ?, social = ?, "
                "fatigue = ?, turn = ?, university = ?, major = ?, ending = ? WHERE id = 1",
                (s.xp, *(s.stats[k] for k in STAT_KEYS), s.fatigue, s.turn, s.university,
                 s.major, s.ending),
            )
            text = result.message if not result.grade else f"[{result.grade}] {result.message}"
            self._write_diary(s.turn, text)
            if result.new_day:
                self._write_diary(s.turn, f"🌙 {s.day - 1}일차가 저물었다. 푹 자고 일어나자.")
            if result.stage_changed:
                self._write_diary(s.turn, f"🎉 {result.stage_changed.name}(으)로 성장했다!")
            if result.admitted:
                self._write_diary(s.turn, f"🏫 {s.university} {s.major}에 입학했다!")
                self._write_diary(s.turn, f"🏆 엔딩: {ending.title}")
                cur = self.conn.execute(
                    "INSERT OR IGNORE INTO endings (key, name, university, major) VALUES (?, ?, ?, ?)",
                    (ending.key, s.name, s.university, s.major))
                new_ending = cur.rowcount == 1
            unlocked = self._unlock(achievements_for(s, result))
        return PlayOutcome(result, unlocked, ending, new_ending)

    def sync_achievements(self) -> list[Achievement]:
        """행동 밖에서 생긴 업적(예: 성적 첫 입력)을 확인해 해금한다."""
        with self._write(check=False):
            has_grades = self.conn.execute(
                "SELECT 1 FROM assessments WHERE xp_awarded = 1 LIMIT 1").fetchone() is not None
            return self._unlock(achievements_for(self.get_character(), has_grades=has_grades))

    def _unlock(self, keys: set[str]) -> list[Achievement]:
        unlocked = []
        for key in sorted(keys):
            cur = self.conn.execute("INSERT OR IGNORE INTO achievements (key) VALUES (?)", (key,))
            if cur.rowcount == 1:
                unlocked.append(ACHIEVEMENTS_BY_KEY[key])
        return unlocked

    def unlocked_achievements(self) -> set[str]:
        return {r["key"] for r in self.conn.execute("SELECT key FROM achievements")}

    def unlocked_endings(self) -> dict[str, dict]:
        rows = self.conn.execute("SELECT key, name, university, major, unlocked_at FROM endings")
        return {r["key"]: dict(r) for r in rows}

    def list_diary(self, limit: int = 200) -> list[tuple[int, str]]:
        """최근 기록부터 (턴, 내용)."""
        rows = self.conn.execute(
            "SELECT turn, text FROM diary ORDER BY id DESC LIMIT ?", (limit,))
        return [(r["turn"], r["text"]) for r in rows]

    def _write_diary(self, turn: int, text: str) -> None:
        self.conn.execute("INSERT INTO diary (turn, text) VALUES (?, ?)", (turn, text))

    def is_fresh(self) -> bool:
        """아직 이름도 짓지 않은 처음 상태인지. (new_game을 하면 탄생 일기가 남는다)"""
        state = self.get_character()
        return (state.turn == 0 and state.xp == 0 and not self.list_diary(1)
                and not self.list_courses())

    def new_game(self, name: str, look: str = "female-b") -> None:
        """캐릭터, 성장 일기, 과목, 성적을 지우고 새로 시작한다. 업적과 엔딩 도감은 남는다."""
        name = _require_text(name, "이름")
        look = _require_text(look, "모습")
        with self._write(check=False):
            generation = self._current_generation() + 1
            self.conn.execute("DELETE FROM courses")      # 평가 항목은 CASCADE로 함께 삭제
            self.conn.execute("DELETE FROM diary")
            self.conn.execute("DELETE FROM character")
            self.conn.execute("INSERT INTO character (id, name, look, generation) VALUES (1, ?, ?, ?)",
                              (name, look, generation))
            self._write_diary(0, f"👶 {name}이(가) 태어났다!")
        self.generation = generation


MISSING_COURSE = "과목을 찾을 수 없어요. 이미 삭제되었을 수 있어요."
MISSING_ASSESSMENT = "평가 항목을 찾을 수 없어요. 이미 삭제되었을 수 있어요."


def _to_assessment(row: sqlite3.Row) -> Assessment:
    data = dict(row)
    data["xp_awarded"] = bool(data["xp_awarded"])
    return Assessment(**data)


def _require_text(value: str, label: str) -> str:
    value = value.strip()
    if not value:
        raise ValueError(f"{label}을(를) 입력하세요.")
    return value


MAX_CREDITS = 30


def _positive_int(value: int) -> int:
    value = int(value)
    if not 1 <= value <= MAX_CREDITS:
        raise ValueError(f"학점은 1~{MAX_CREDITS} 사이의 정수여야 합니다.")
    return value
