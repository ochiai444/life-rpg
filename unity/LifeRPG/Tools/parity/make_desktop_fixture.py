"""데스크톱판 DB 가져오기 테스트용 견본 DB 를 만든다 (Python 내장 sqlite3).
- 옛 스키마로 캐릭터를 넣은 뒤 ALTER TABLE 로 열을 붙인다 (옛 행은 짧은 레코드 → DEFAULT 값을 읽어야 한다)
- 긴 일기(overflow 페이지)와 많은 행(interior 페이지)을 넣는다
- 기대값은 desktop_expected.json 에 sqlite3 가 읽은 값 그대로 적는다
실행: python make_desktop_fixture.py
"""
import json, os, sqlite3

OUT = os.path.join("..", "..", "Assets", "Tests", "EditMode", "Fixtures")
db_path = os.path.join(OUT, "desktop_sample.db")
if os.path.exists(db_path):
    os.remove(db_path)
c = sqlite3.connect(db_path)
c.execute("PRAGMA journal_mode=delete")
c.executescript("""
CREATE TABLE courses (
    id        INTEGER PRIMARY KEY AUTOINCREMENT,
    name      TEXT    NOT NULL,
    semester  TEXT    NOT NULL DEFAULT '',
    credits   INTEGER NOT NULL DEFAULT 3 CHECK (credits > 0)
);
CREATE TABLE assessments (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    course_id   INTEGER NOT NULL REFERENCES courses(id) ON DELETE CASCADE,
    name        TEXT    NOT NULL,
    weight      REAL    NOT NULL CHECK (weight BETWEEN 0 AND 100),
    max_score   REAL    NOT NULL CHECK (max_score > 0),
    score       REAL,
    -- 첫 성적 XP 를 줬는지, 쉼표, (괄호) 도 들어간 주석
    xp_awarded  INTEGER NOT NULL DEFAULT 0 CHECK (xp_awarded IN (0, 1))
);
CREATE TABLE character (
    id    INTEGER PRIMARY KEY CHECK (id = 1),
    name  TEXT    NOT NULL DEFAULT '모험가',
    xp    INTEGER NOT NULL DEFAULT 0 CHECK (xp >= 0)
);
CREATE TABLE diary (
    id    INTEGER PRIMARY KEY AUTOINCREMENT,
    turn  INTEGER NOT NULL,
    text  TEXT    NOT NULL
);
CREATE TABLE achievements (key TEXT PRIMARY KEY, unlocked_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime')));
CREATE TABLE endings (key TEXT PRIMARY KEY, name TEXT NOT NULL, university TEXT NOT NULL, major TEXT NOT NULL, unlocked_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime')));
""")
c.execute("INSERT INTO character (id, name, xp) VALUES (1, '잼 \"별\" ''빛''', 1460)")
for col, d in [("intel", "INTEGER NOT NULL DEFAULT 0"), ("strength", "INTEGER NOT NULL DEFAULT 0"), ("sense", "INTEGER NOT NULL DEFAULT 7"),
               ("social", "INTEGER NOT NULL DEFAULT 0"), ("fatigue", "INTEGER NOT NULL DEFAULT 0"), ("turn", "INTEGER NOT NULL DEFAULT 0"),
               ("university", "TEXT"), ("major", "TEXT"), ("ending", "TEXT"), ("look", "TEXT NOT NULL DEFAULT 'female-b'"), ("generation", "INTEGER NOT NULL DEFAULT 0")]:
    c.execute(f"ALTER TABLE character ADD COLUMN {col} {d}")
# intel/strength/social 만 고쳐 쓴다 (sense 는 옛 행이라 DEFAULT 7 이 나와야 한다 → 실제 sqlite 도 7)
c.execute("UPDATE character SET intel=95, strength=60, social=70, fatigue=35, turn=73, university='[S] 한빛대학교', major='컴퓨터공학과', ending='allrounder', look='male-c' WHERE id=1")
courses = [("미적분학", "2026-1", 3), ("자료구조", "", 3), ("교양 글쓰기", "2026-1", 2)]
for n, s, cr in courses:
    c.execute("INSERT INTO courses (name, semester, credits) VALUES (?, ?, ?)", (n, s, cr))
items = [(1, "중간고사", 30, 50, 45.5, 1), (1, "기말고사", 40, 100, None, 0), (1, "과제", 30, 20, 20, 1),
         (2, "퀴즈 1", 10, 10, 7, 1), (2, "프로젝트", 90, 100, 88.25, 1), (3, "에세이", 100, 100, None, 0)]
for cid, n, w, m, s, x in items:
    c.execute("INSERT INTO assessments (course_id, name, weight, max_score, score, xp_awarded) VALUES (?, ?, ?, ?, ?, ?)", (cid, n, w, m, s, x))
for t in range(400):
    c.execute("INSERT INTO diary (turn, text) VALUES (?, ?)", (t, f"{t}번째 날의 일기 ✏️ " + ("가나다라" * (t % 5))))
c.execute("INSERT INTO diary (turn, text) VALUES (?, ?)", (401, "아주 긴 일기 " + "넘침" * 6000))
c.execute("INSERT INTO achievements (key, unlocked_at) VALUES ('first_step', '2026-12-01 10:00:00'), ('freshman', '2026-12-20 09:30:00'), ('unknown_key', '2026-12-20 09:30:00')")
c.execute("INSERT INTO endings (key, name, university, major, unlocked_at) VALUES ('allrounder', '잼', '[S] 한빛대학교', '컴퓨터공학과', '2026-12-20 09:31:00')")
# 옛 행을 한 번도 고쳐 쓰지 않은 표: 짧은 레코드에서 DEFAULT 를 읽는지
c.execute("CREATE TABLE legacy (id INTEGER PRIMARY KEY, a TEXT)")
c.execute("INSERT INTO legacy (a) VALUES ('옛 행')")
c.execute("ALTER TABLE legacy ADD COLUMN b INTEGER NOT NULL DEFAULT 7")
c.execute("ALTER TABLE legacy ADD COLUMN c TEXT DEFAULT 'x''y'")
c.execute("ALTER TABLE legacy ADD COLUMN d REAL DEFAULT -1.5")
c.execute("INSERT INTO legacy (a, b, c, d) VALUES ('새 행', 3, NULL, 2.25)")
c.commit()

def rows(q):
    cur = c.execute(q)
    names = [d[0] for d in cur.description]
    return [dict(zip(names, r)) for r in cur.fetchall()]

expected = {
    "character": rows("SELECT * FROM character")[0],
    "courses": rows("SELECT * FROM courses ORDER BY id"),
    "assessments": rows("SELECT * FROM assessments ORDER BY id"),
    "diaryCount": c.execute("SELECT count(*) FROM diary").fetchone()[0],
    "diaryLast": rows("SELECT * FROM diary ORDER BY id DESC LIMIT 1")[0],
    "diary7": rows("SELECT * FROM diary WHERE id = 7")[0],
    "legacy": rows("SELECT * FROM legacy ORDER BY id"),
    "pageCount": c.execute("PRAGMA page_count").fetchone()[0],
}
c.close()
with open(os.path.join(OUT, "desktop_expected.json"), "w", encoding="utf-8") as f:
    json.dump(expected, f, ensure_ascii=False)
print("ok", expected["character"], expected["pageCount"], "pages")
