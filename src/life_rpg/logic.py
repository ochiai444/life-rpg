"""UI와 DB에 의존하지 않는 순수 계산 로직."""

from __future__ import annotations

import math
from collections.abc import Iterable

XP_PER_FIRST_SCORE = 20
XP_PER_LEVEL = 100


def item_converted(score: float, max_score: float, weight: float) -> float:
    """평가 항목 하나의 환산 점수 (100점 기준에 기여하는 점수).

    예: 중간고사 45/50점, 반영 비율 30% → 45/50 × 30 = 27.0
    """
    validate_assessment(score, max_score, weight)
    return score / max_score * weight


def validate_assessment(score: float | None, max_score: float, weight: float) -> None:
    """입력값이 잘못되면 ValueError. 점수는 아직 없을 수 있다(None)."""
    for value, label in ((max_score, "만점"), (weight, "반영 비율"), (score, "취득 점수")):
        if value is not None and not math.isfinite(value):      # nan, inf 거부
            raise ValueError(f"{label}은(는) 올바른 숫자로 입력하세요.")
    if max_score <= 0:
        raise ValueError("만점은 0보다 커야 합니다.")
    if weight < 0 or weight > 100:
        raise ValueError("반영 비율은 0~100 사이여야 합니다.")
    if score is not None and (score < 0 or score > max_score):
        raise ValueError("취득 점수는 0 이상, 만점 이하여야 합니다.")


def course_total(items: Iterable[tuple[float | None, float | None, float]]) -> float | None:
    """과목의 100점 기준 환산 점수.

    items: (취득 점수, 만점, 반영 비율) 목록. 점수가 아직 없는 항목은 제외한다.
    반영 비율 합이 100이면 각 항목 환산 점수의 합과 같고, 100이 아니면
    입력된 항목의 반영 비율 합을 기준으로 100점 만점에 맞게 정규화한다.
    입력된 성적이 하나도 없으면 None.
    """
    earned = 0.0
    weight_sum = 0.0
    for score, max_score, weight in items:
        if score is None or max_score is None:
            continue
        earned += item_converted(score, max_score, weight)
        weight_sum += weight
    if weight_sum == 0:
        return None
    return earned / weight_sum * 100


def level_for_xp(xp: int) -> int:
    """누적 100 XP마다 레벨 1 상승. 0 XP는 레벨 1."""
    return xp // XP_PER_LEVEL + 1


def xp_progress(xp: int) -> tuple[int, int]:
    """(현재 레벨에서 쌓인 XP, 레벨업까지 필요한 XP 총량)."""
    return xp % XP_PER_LEVEL, XP_PER_LEVEL
