"""성적 관리 창(Tkinter) 회귀 테스트. 화면에 띄우지 않고 위젯을 직접 조작한다."""
import sys
import tkinter as tk
from pathlib import Path
from types import SimpleNamespace

import pytest

from life_rpg import grade_view
from life_rpg.db import Database
from life_rpg.theme import set_entry


def _tcl_paths(monkeypatch):
    """같은 프로세스에서 3D 테스트(Panda3D)가 먼저 돌면 Tcl이 가끔 자기 라이브러리를 못 찾는다
    ("Can't find a usable init.tcl"). 실제 성적 창은 따로 뜬 프로세스라 해당 없음. 위치를 직접 알려 준다."""
    base = Path(sys.base_prefix) / "tcl"
    for var, pattern in (("TCL_LIBRARY", "tcl8*/init.tcl"), ("TK_LIBRARY", "tk8*/tk.tcl")):
        found = sorted(base.glob(pattern))
        if found:
            monkeypatch.setenv(var, str(found[0].parent))


@pytest.fixture
def view(tmp_path, monkeypatch):
    _tcl_paths(monkeypatch)
    root = tk.Tk()
    root.withdraw()
    db = Database(tmp_path / "grades.db")
    db.new_game("성적")
    messages = []
    for kind in ("showinfo", "showwarning"):
        monkeypatch.setattr(grade_view.messagebox, kind, lambda title, text, k=kind: messages.append((k, text)))
    monkeypatch.setattr(grade_view.messagebox, "askyesno", lambda *a: True)
    app = SimpleNamespace(db=db, status=tk.StringVar(root), on_progress=lambda level: None)
    v = grade_view.GradeView(root, app)
    v.messages = messages
    yield v
    root.destroy()
    db.close()


def add_course(v, name):
    set_entry(v.course_name, name)
    set_entry(v.course_semester, "1-1")
    set_entry(v.course_credits, "3")
    v._add_course()
    return v.selected_course_id


def select_course(v, course_id):
    v.course_tree.selection_set(str(course_id))
    v._on_course_select()


def add_assessment(v, name, score):
    set_entry(v.a_name, name)
    set_entry(v.a_weight, "30")
    set_entry(v.a_max, "100")
    set_entry(v.a_score, score)
    v._add_assessment()
    return v.selected_assessment_id


def test_new_course_drops_previous_assessment_selection(view):
    v = view
    a = add_course(v, "자료구조")
    item = add_assessment(v, "중간", "90.124")
    v.assessment_tree.selection_set(str(item))
    v._on_assessment_select()
    b = add_course(v, "알고리즘")            # 다른 과목을 새로 등록
    assert v.selected_course_id == b and v.selected_assessment_id is None
    set_entry(v.a_score, "10")
    v._update_assessment()                  # 예전 과목의 항목을 고치면 안 된다
    assert v.db.get_assessment(item).score == pytest.approx(90.124)
    assert v.db.list_assessments(b) == [] and v.db.list_assessments(a)[0].course_id == a


def test_editing_name_keeps_exact_numbers(view):
    v = view
    course = add_course(v, "통계")
    item = add_assessment(v, "퀴즈", "90.124")
    v.assessment_tree.selection_set(str(item))
    v._on_assessment_select()
    assert v.a_score.get() == "90.124"
    set_entry(v.a_name, "퀴즈 1")
    v._update_assessment()
    saved = v.db.get_assessment(item)
    assert saved.name == "퀴즈 1" and saved.score == pytest.approx(90.124)
    assert grade_view._fmt(0.004) == "0.004" and grade_view._fmt(90.124) == "90.12"
    assert course


def test_course_deleted_elsewhere_does_not_crash(view):
    v = view
    course = add_course(v, "운영체제")
    item = add_assessment(v, "과제", "")
    v.db.delete_course(course)               # 다른 창에서 지웠다
    v.refresh_assessments()
    assert v.selected_course_id is None and v.selected_assessment_id is None
    v.selected_course_id, v.selected_assessment_id = course, item
    v._delete_assessment()                   # 이미 없는 항목: 안내만
    assert v.messages and v.messages[-1][0] == "showinfo"


def test_huge_credit_value_is_rejected(view):
    v = view
    set_entry(v.course_name, "큰 학점")
    set_entry(v.course_credits, "9223372036854775808")
    v._add_course()
    assert v.messages[-1][0] == "showwarning" and v.db.list_courses() == []
    with pytest.raises(ValueError):
        v.db.add_course("x", "1-1", 31)
