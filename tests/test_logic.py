import pytest

from life_rpg.logic import course_total, item_converted, level_for_xp, xp_progress


def test_item_converted():
    assert item_converted(45, 50, 30) == pytest.approx(27.0)
    assert item_converted(100, 100, 40) == pytest.approx(40.0)


@pytest.mark.parametrize("score,max_score,weight", [
    (60, 50, 30),   # 만점 초과
    (-1, 50, 30),   # 음수 점수
    (10, 0, 30),    # 만점 0
    (10, 50, 101),  # 반영 비율 초과
])
def test_item_converted_rejects_invalid(score, max_score, weight):
    with pytest.raises(ValueError):
        item_converted(score, max_score, weight)


def test_course_total_full_weights():
    # 중간 45/50×30=27, 기말 80/100×40=32, 과제 18/20×30=27 → 86
    items = [(45, 50, 30), (80, 100, 40), (18, 20, 30)]
    assert course_total(items) == pytest.approx(86.0)


def test_course_total_ignores_ungraded_and_normalizes():
    # 중간만 입력됨: 27 / 30 × 100 = 90
    items = [(45, 50, 30), (None, 100, 70)]
    assert course_total(items) == pytest.approx(90.0)


def test_course_total_none_when_nothing_graded():
    assert course_total([]) is None
    assert course_total([(None, 100, 50)]) is None


@pytest.mark.parametrize("xp,level", [(0, 1), (99, 1), (100, 2), (199, 2), (200, 3)])
def test_level_for_xp(xp, level):
    assert level_for_xp(xp) == level


def test_xp_progress():
    assert xp_progress(140) == (40, 100)



@pytest.mark.parametrize("score,max_score,weight", [
    (float("nan"), 100, 30), (50, float("inf"), 30), (50, 100, float("nan")), (float("inf"), 100, 30)])
def test_validate_rejects_nan_and_inf(score, max_score, weight):
    from life_rpg.logic import validate_assessment
    with pytest.raises(ValueError, match="올바른 숫자"):
        validate_assessment(score, max_score, weight)
