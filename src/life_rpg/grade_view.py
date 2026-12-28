"""대학생 단계 화면: 수강 과목과 평가 항목(성적) 관리."""

from __future__ import annotations

import tkinter as tk
from tkinter import messagebox, ttk
from typing import TYPE_CHECKING

from . import theme as t
from .logic import course_total, item_converted, level_for_xp

if TYPE_CHECKING:
    from .gui import App


def _fmt(value: float | None) -> str:
    """목록에 보여 줄 숫자 (소수 둘째 자리까지, 0.004처럼 작은 값은 유효숫자 2자리)."""
    if value is None:
        return "-"
    if value and abs(value) < 0.005:
        return f"{value:.2g}"
    return f"{value:.2f}".rstrip("0").rstrip(".")


def _edit(value: float) -> str:
    """입력 칸에 넣을 숫자. 반올림하지 않아서, 이름만 고쳐 저장해도 값이 바뀌지 않는다."""
    return f"{value:.15g}"


def _parse_float(text: str, label: str, *, optional: bool = False) -> float | None:
    text = text.strip()
    if not text:
        if optional:
            return None
        raise ValueError(f"{label}을(를) 입력하세요.")
    try:
        return float(text)
    except ValueError:
        raise ValueError(f"{label}은(는) 숫자로 입력하세요.") from None


class GradeView(tk.Frame):
    def __init__(self, parent: tk.Misc, app: App) -> None:
        super().__init__(parent, bg=t.BG)
        self.app = app
        self.db = app.db
        self.selected_course_id: int | None = None
        self.selected_assessment_id: int | None = None

        self.columnconfigure(0, weight=2, uniform="col")
        self.columnconfigure(1, weight=3, uniform="col")
        self.rowconfigure(0, weight=1)
        self._build_course_panel()
        self._build_assessment_panel()
        self.refresh_courses()

    # ---------------- 과목 ----------------
    def _build_course_panel(self) -> None:
        panel = t.panel(self, "📜 수강 과목")
        panel.grid(row=0, column=0, sticky="nsew", padx=(0, 6))

        cols = ("semester", "name", "credits", "total")
        self.course_tree = ttk.Treeview(panel, columns=cols, show="headings", selectmode="browse")
        for col, text, width, anchor in (
            ("semester", "학기", 80, "center"), ("name", "과목명", 170, "w"),
            ("credits", "학점", 50, "center"), ("total", "환산 점수", 80, "center"),
        ):
            self.course_tree.heading(col, text=text)
            self.course_tree.column(col, width=width, anchor=anchor)
        self.course_tree.pack(fill="both", expand=True, padx=10)
        self.course_tree.bind("<<TreeviewSelect>>", self._on_course_select)

        form = tk.Frame(panel, bg=t.PANEL)
        form.pack(fill="x", padx=10, pady=8)
        form.columnconfigure(1, weight=1)
        self.course_name = t.entry(form, "과목명", 0, 0, 20)
        self.course_semester = t.entry(form, "학기", 1, 0, 20)
        self.course_credits = t.entry(form, "학점", 2, 0, 20)
        self._clear_course_form()

        buttons = tk.Frame(panel, bg=t.PANEL)
        buttons.pack(fill="x", padx=10, pady=(0, 10))
        t.button(buttons, "등록", self._add_course).pack(side="left", padx=(0, 4))
        t.button(buttons, "수정", self._update_course).pack(side="left", padx=4)
        t.button(buttons, "삭제", self._delete_course, t.DANGER).pack(side="left", padx=4)
        t.button(buttons, "새로 입력", self._deselect_course, t.NEUTRAL).pack(side="right")

    def refresh_courses(self) -> None:
        self.course_tree.delete(*self.course_tree.get_children())
        for course in self.db.list_courses():
            total = course_total(
                (a.score, a.max_score, a.weight) for a in self.db.list_assessments(course.id))
            self.course_tree.insert("", "end", iid=str(course.id), values=(
                course.semester or "-", course.name, course.credits, _fmt(total)))
        if self.selected_course_id is not None and self.course_tree.exists(str(self.selected_course_id)):
            self.course_tree.selection_set(str(self.selected_course_id))
        else:
            self.selected_course_id = None
            self.refresh_assessments()

    def _on_course_select(self, _event=None) -> None:
        sel = self.course_tree.selection()
        if not sel:
            return
        course_id = int(sel[0])
        changed = course_id != self.selected_course_id
        self.selected_course_id = course_id
        course = self.db.get_course(course_id)
        if course and changed:
            t.set_entry(self.course_name, course.name)
            t.set_entry(self.course_semester, course.semester)
            t.set_entry(self.course_credits, str(course.credits))
            self.selected_assessment_id = None
            self._clear_assessment_form()
        self.refresh_assessments()

    def _course_form_values(self) -> tuple[str, str, int]:
        credits_text = self.course_credits.get().strip()
        if not credits_text.isdigit() or len(credits_text) > 3:
            raise ValueError("학점은 1~30 사이의 정수로 입력하세요.")
        return self.course_name.get(), self.course_semester.get(), int(credits_text)

    def _add_course(self) -> None:
        try:
            course_id = self.db.add_course(*self._course_form_values())
        except ValueError as e:
            messagebox.showwarning("입력 확인", str(e))
            return
        self.selected_course_id = course_id
        self.selected_assessment_id = None      # 이전 과목에서 고른 평가 항목이 남지 않게
        self._clear_assessment_form()
        self.refresh_courses()
        self.refresh_assessments()
        self.app.status.set("과목을 등록했습니다. 오른쪽에서 평가 항목을 추가하세요.")

    def _update_course(self) -> None:
        if self.selected_course_id is None:
            messagebox.showinfo("안내", "수정할 과목을 목록에서 선택하세요.")
            return
        try:
            self.db.update_course(self.selected_course_id, *self._course_form_values())
        except ValueError as e:
            messagebox.showwarning("입력 확인", str(e))
            return
        self.refresh_courses()
        self.app.status.set("과목 정보를 수정했습니다.")

    def _delete_course(self) -> None:
        if self.selected_course_id is None:
            messagebox.showinfo("안내", "삭제할 과목을 목록에서 선택하세요.")
            return
        course = self.db.get_course(self.selected_course_id)
        if course is None:              # 다른 창에서 이미 지웠다
            self._deselect_course()
            return
        if not messagebox.askyesno(
                "과목 삭제", f"'{course.name}' 과목과 평가 항목을 모두 삭제할까요?\n(이미 얻은 XP는 유지됩니다)"):
            return
        try:
            self.db.delete_course(self.selected_course_id)
        except ValueError as e:         # 새 게임이 시작된 뒤의 오래된 창
            messagebox.showwarning("입력 확인", str(e))
            return
        self._deselect_course()
        self.app.status.set("과목을 삭제했습니다.")

    def _deselect_course(self) -> None:
        self.selected_course_id = None
        self.selected_assessment_id = None
        self.course_tree.selection_remove(*self.course_tree.selection())
        self._clear_course_form()
        self._clear_assessment_form()
        self.refresh_courses()

    def _clear_course_form(self) -> None:
        t.set_entry(self.course_name, "")
        t.set_entry(self.course_semester, "")
        t.set_entry(self.course_credits, "3")

    # ---------------- 평가 항목 ----------------
    def _build_assessment_panel(self) -> None:
        panel = t.panel(self, "⚔️ 평가 항목 (퀘스트)")
        panel.grid(row=0, column=1, sticky="nsew", padx=(6, 0))
        self.assessment_title = tk.Label(panel, bg=t.PANEL, fg=t.FG, font=t.FONT_BOLD, anchor="w")
        self.assessment_title.pack(fill="x", padx=10)

        cols = ("name", "score", "max", "weight", "converted", "xp")
        self.assessment_tree = ttk.Treeview(panel, columns=cols, show="headings", selectmode="browse")
        for col, text, width, anchor in (
            ("name", "항목", 130, "w"), ("score", "취득 점수", 80, "center"),
            ("max", "만점", 70, "center"), ("weight", "반영 비율(%)", 90, "center"),
            ("converted", "환산 점수", 80, "center"), ("xp", "XP", 60, "center"),
        ):
            self.assessment_tree.heading(col, text=text)
            self.assessment_tree.column(col, width=width, anchor=anchor)
        self.assessment_tree.pack(fill="both", expand=True, padx=10, pady=(4, 0))
        self.assessment_tree.bind("<<TreeviewSelect>>", self._on_assessment_select)

        self.total_label = tk.Label(panel, bg=t.PANEL, fg=t.GOLD, font=t.FONT_BOLD, anchor="w")
        self.total_label.pack(fill="x", padx=10, pady=(6, 0))

        form = tk.Frame(panel, bg=t.PANEL)
        form.pack(fill="x", padx=10, pady=8)
        form.columnconfigure(1, weight=1)
        form.columnconfigure(3, weight=1)
        self.a_name = t.entry(form, "항목명", 0, 0, 14)
        self.a_weight = t.entry(form, "반영 비율(%)", 0, 2, 8)
        self.a_score = t.entry(form, "취득 점수", 1, 0, 14)
        self.a_max = t.entry(form, "만점", 1, 2, 8)
        tk.Label(form, text="※ 취득 점수는 비워 두었다가 나중에 입력해도 됩니다.", bg=t.PANEL, fg=t.MUTED,
                 font=t.FONT).grid(row=2, column=0, columnspan=4, sticky="w")
        self._clear_assessment_form()

        buttons = tk.Frame(panel, bg=t.PANEL)
        buttons.pack(fill="x", padx=10, pady=(0, 10))
        t.button(buttons, "추가", self._add_assessment).pack(side="left", padx=(0, 4))
        t.button(buttons, "수정", self._update_assessment).pack(side="left", padx=4)
        t.button(buttons, "삭제", self._delete_assessment, t.DANGER).pack(side="left", padx=4)
        t.button(buttons, "새로 입력", self._deselect_assessment, t.NEUTRAL).pack(side="right")

    def refresh_assessments(self) -> None:
        self.assessment_tree.delete(*self.assessment_tree.get_children())
        if self.selected_course_id is None:
            self.assessment_title.config(text="← 왼쪽에서 과목을 선택하세요.")
            self.total_label.config(text="")
            return
        course = self.db.get_course(self.selected_course_id)
        if course is None:              # 다른 창에서 지웠다
            self.selected_course_id = None
            self.selected_assessment_id = None
            self._clear_assessment_form()
            self.assessment_title.config(text="선택한 과목이 삭제되었어요. 다른 과목을 선택하세요.")
            self.total_label.config(text="")
            return
        self.assessment_title.config(
            text=f"{course.name} ({course.semester or '학기 미정'}, {course.credits}학점)")
        items = self.db.list_assessments(course.id)
        for a in items:
            converted = None if a.score is None else item_converted(a.score, a.max_score, a.weight)
            self.assessment_tree.insert("", "end", iid=str(a.id), values=(
                a.name, _fmt(a.score), _fmt(a.max_score), _fmt(a.weight), _fmt(converted),
                "✔ +20" if a.xp_awarded else "-"))
        if self.selected_assessment_id is not None:
            if self.assessment_tree.exists(str(self.selected_assessment_id)):
                self.assessment_tree.selection_set(str(self.selected_assessment_id))
            else:                       # 이 과목의 항목이 아니거나 지워졌다
                self.selected_assessment_id = None
                self._clear_assessment_form()

        total = course_total((a.score, a.max_score, a.weight) for a in items)
        weight_sum = sum(a.weight for a in items)
        text = f"과목 환산 점수 (100점 기준): {_fmt(total)}점    |    반영 비율 합계: {_fmt(weight_sum)}%"
        if items and abs(weight_sum - 100) > 1e-9:
            text += "  ⚠ 합계가 100%가 아닙니다"
        self.total_label.config(text=text)

    def _on_assessment_select(self, _event=None) -> None:
        sel = self.assessment_tree.selection()
        if not sel:
            return
        self.selected_assessment_id = int(sel[0])
        a = self.db.get_assessment(self.selected_assessment_id)
        if a:
            t.set_entry(self.a_name, a.name)
            t.set_entry(self.a_weight, _edit(a.weight))
            t.set_entry(self.a_score, "" if a.score is None else _edit(a.score))
            t.set_entry(self.a_max, _edit(a.max_score))

    def _selected_assessment(self):
        """지금 과목에 속한, 선택된 평가 항목. 없거나 다른 과목 것이면 선택을 풀고 None."""
        if self.selected_assessment_id is None:
            return None
        a = self.db.get_assessment(self.selected_assessment_id)
        if a is None or a.course_id != self.selected_course_id:
            self._deselect_assessment()
            return None
        return a

    def _assessment_form_values(self) -> tuple[str, float, float, float | None]:
        weight = _parse_float(self.a_weight.get(), "반영 비율")
        max_score = _parse_float(self.a_max.get(), "만점")
        score = _parse_float(self.a_score.get(), "취득 점수", optional=True)
        return self.a_name.get(), weight, max_score, score

    def _add_assessment(self) -> None:
        if self.selected_course_id is None:
            messagebox.showinfo("안내", "먼저 왼쪽에서 과목을 선택하세요.")
            return
        level_before = level_for_xp(self.db.get_xp())
        try:
            new_id, gained = self.db.add_assessment(
                self.selected_course_id, *self._assessment_form_values())
        except ValueError as e:
            messagebox.showwarning("입력 확인", str(e))
            return
        self.selected_assessment_id = new_id
        self.app.status.set("평가 항목을 추가했습니다.")
        self._after_assessment_change(gained, level_before)

    def _update_assessment(self) -> None:
        if self._selected_assessment() is None:
            messagebox.showinfo("안내", "수정할 평가 항목을 목록에서 선택하세요.")
            return
        level_before = level_for_xp(self.db.get_xp())
        try:
            gained = self.db.update_assessment(
                self.selected_assessment_id, *self._assessment_form_values())
        except ValueError as e:
            messagebox.showwarning("입력 확인", str(e))
            return
        message = "평가 항목을 수정했습니다."
        current = self.db.get_assessment(self.selected_assessment_id)
        if not gained and current is not None and current.xp_awarded:
            message += " (이미 XP를 받은 항목이라 추가 XP는 없습니다)"
        self.app.status.set(message)
        self._after_assessment_change(gained, level_before)

    def _delete_assessment(self) -> None:
        if self._selected_assessment() is None:
            messagebox.showinfo("안내", "삭제할 평가 항목을 목록에서 선택하세요.")
            return
        if not messagebox.askyesno("평가 항목 삭제", "선택한 평가 항목을 삭제할까요?\n(이미 얻은 XP는 유지됩니다)"):
            return
        try:
            self.db.delete_assessment(self.selected_assessment_id)
        except ValueError as e:         # 새 게임이 시작된 뒤의 오래된 창
            messagebox.showwarning("입력 확인", str(e))
            return
        self.app.status.set("평가 항목을 삭제했습니다.")
        self._deselect_assessment()

    def _after_assessment_change(self, gained: int, level_before: int) -> None:
        self.refresh_courses()
        self.refresh_assessments()
        if gained:
            self.app.status.set(f"✨ 첫 성적 입력! +{gained} XP 획득")
        self.app.on_progress(level_before)

    def _deselect_assessment(self) -> None:
        self.selected_assessment_id = None
        self.assessment_tree.selection_remove(*self.assessment_tree.selection())
        self._clear_assessment_form()
        self.refresh_courses()
        self.refresh_assessments()

    def _clear_assessment_form(self) -> None:
        for widget in (self.a_name, self.a_score, self.a_weight):
            t.set_entry(widget, "")
        t.set_entry(self.a_max, "100")
