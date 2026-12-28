"""엔딩(진로)과 업적 규칙. 순수 로직.

- 엔딩: 대학 레벨에 도달해 진학할 때 스탯으로 한 번 정해진다. 여러 번 플레이해 모으는 '엔딩 도감'.
- 업적: 플레이 중 특정 조건을 처음 달성하면 해금된다. 새 게임을 해도 지워지지 않는다.
"""

from __future__ import annotations

from dataclasses import dataclass

from .growth import STAT_KEYS, ActionResult, CharacterState


@dataclass(frozen=True)
class Ending:
    key: str
    title: str
    description: str


ENDINGS: tuple[Ending, ...] = (
    Ending("top_student", "전교 1등, 수석 입학",
           "모든 걸 해낸 노력의 아이콘. 입학식 대표 연설은 당연히 내 차지!"),
    Ending("allrounder", "만능 엔터테이너",
           "공부도 운동도 예술도 친구도 고루고루. 어디서든 환영받는 사람으로 자랐다."),
    Ending("genius_dev", "천재 개발자의 꿈",
           "밤새 문제를 풀던 아이는 세상을 바꿀 코드를 꿈꾸게 되었다."),
    Ending("athlete", "국가대표 유망주",
           "운동장에서 흘린 땀은 거짓말하지 않는다. 다음 목표는 국가대표!"),
    Ending("artist", "떠오르는 아티스트",
           "그림과 음악으로 마음을 표현하는 법을 배웠다. 첫 전시회가 기다려진다."),
    Ending("leader", "모두의 리더",
           "어디서든 친구들이 먼저 찾는 사람. 사람을 모으는 힘이 생겼다."),
    Ending("slow_life", "느긋한 행복러",
           "조금 지치고, 조금 쉬어 가며 자랐다. 그래도 하루하루가 즐거웠다."),
    Ending("ordinary", "평범해서 더 특별한",
           "특별한 한 방은 없었지만, 차곡차곡 쌓은 하루들이 나를 만들었다."),
)
ENDINGS_BY_KEY = {e.key: e for e in ENDINGS}
_SPECIALIST = {"intel": "genius_dev", "strength": "athlete", "sense": "artist", "social": "leader"}


def ending_for(stats: dict[str, int]) -> Ending:
    total = sum(stats.values())
    top = max(STAT_KEYS, key=lambda k: (stats[k], -STAT_KEYS.index(k)))
    if total >= 340:
        key = "top_student"
    elif min(stats.values()) >= 50:
        key = "allrounder"
    elif stats[top] >= 90:
        key = _SPECIALIST[top]
    elif total < 140:
        key = "slow_life"
    else:
        key = "ordinary"
    return ENDINGS_BY_KEY[key]


@dataclass(frozen=True)
class Achievement:
    key: str
    title: str
    description: str


ACHIEVEMENTS: tuple[Achievement, ...] = (
    Achievement("first_step", "첫 걸음", "처음으로 행동하기"),
    Achievement("perfect", "완벽주의자", "미니게임에서 PERFECT 받기"),
    Achievement("exhausted", "번아웃 주의", "탈진 상태에서 무리하기"),
    Achievement("week", "일주일 생존", "8일차 맞이하기"),
    Achievement("school_kid", "책가방 메고", "초등학생 되기"),
    Achievement("teenager", "사춘기", "중학생 되기"),
    Achievement("specialist", "한 우물 파기", "스탯 하나를 80 이상으로"),
    Achievement("balanced", "골고루 성장", "모든 스탯 40 이상"),
    Achievement("freshman", "새내기", "대학생 되기"),
    Achievement("s_rank", "S랭크 합격", "S랭크 대학에 합격하기"),
    Achievement("first_grade", "첫 성적표", "대학에서 성적을 처음 입력하기"),
)
ACHIEVEMENTS_BY_KEY = {a.key: a for a in ACHIEVEMENTS}


def achievements_for(state: CharacterState, result: ActionResult | None = None,
                     has_grades: bool = False) -> set[str]:
    """지금 상태(와 방금 한 행동)로 달성한 업적 키들. 이미 해금된 것도 포함될 수 있다."""
    keys: set[str] = set()
    stats = state.stats
    stage_order = ("baby", "kinder", "elementary", "middle", "high", "university")
    stage_index = stage_order.index(state.stage.key)
    if state.turn >= 1:
        keys.add("first_step")
    if state.day >= 8:
        keys.add("week")
    if stage_index >= 2:
        keys.add("school_kid")
    if stage_index >= 3:
        keys.add("teenager")
    if max(stats.values()) >= 80:
        keys.add("specialist")
    if min(stats.values()) >= 40:
        keys.add("balanced")
    if state.university:
        keys.add("freshman")
        if state.university.startswith("[S]"):
            keys.add("s_rank")
    if has_grades:
        keys.add("first_grade")
    if result is not None:
        if result.grade == "PERFECT":
            keys.add("perfect")
        if result.exhausted:
            keys.add("exhausted")
    return keys
