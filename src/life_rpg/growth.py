"""성장 시뮬레이션 규칙 (UI·DB에 의존하지 않는 순수 로직).

아기 → 유치원생 → 초등학생 → 중학생 → 고등학생은 '행동'을 골라 키우고,
레벨이 일정 값에 도달하면 다음 단계로 성장한다.
하루는 아침·오후·저녁 3칸이고, 행동 1번이 1칸(=1턴)을 쓴다. 저녁이 지나면 밤잠으로 피로가 회복된다.
미니게임 성적(PERFECT ~ BAD)에 따라 주 스탯 상승량이 달라진다.
고등학생을 마치면(대학 레벨 도달) 그때까지의 스탯으로 진학 결과가 정해지고,
대학생 단계부터는 실제 성적 입력으로 XP를 얻는다.
"""

from __future__ import annotations

from dataclasses import dataclass, field, replace

from .logic import XP_PER_LEVEL, level_for_xp

STAT_KEYS = ("intel", "strength", "sense", "social")
STAT_NAMES = {"intel": "지능", "strength": "체력", "sense": "감성", "social": "사회성"}

XP_PER_ACTION = 20          # 행동 1번 = 1턴 = 20 XP (휴식 포함)
FATIGUE_MAX = 100
TIRED_FATIGUE = 70          # 이 이상이면 스탯 상승량 절반
REST_RECOVERY = 40
SLEEP_RECOVERY = 25         # 저녁 행동 뒤 밤잠으로 회복되는 피로
BASE_MAIN_GAIN = 3

SLOTS = ("아침", "오후", "저녁")

# 미니게임 등급 → 주 스탯 배율
PERFORMANCE = {"PERFECT": 2.0, "GREAT": 1.5, "GOOD": 1.0, "BAD": 0.5}

# 단계별 나이 범위 (만 나이 표시용)
STAGE_AGES = {"baby": (0, 3), "kinder": (4, 6), "elementary": (7, 12), "middle": (13, 15),
              "high": (16, 18)}


@dataclass(frozen=True)
class Action:
    key: str
    name: str
    stat: str | None        # 주로 오르는 스탯. None이면 휴식
    fatigue: int            # 피로 변화량 (휴식은 음수)


@dataclass(frozen=True)
class Stage:
    key: str
    name: str
    icon: str
    min_level: int
    actions: tuple[Action, ...] = ()


def _actions(intel: str, strength: str, sense: str, social: str, rest: str) -> tuple[Action, ...]:
    return (
        Action("intel", intel, "intel", 20),
        Action("strength", strength, "strength", 15),
        Action("sense", sense, "sense", 15),
        Action("social", social, "social", 10),
        Action("rest", rest, None, -REST_RECOVERY),
    )


STAGES: tuple[Stage, ...] = (
    Stage("baby", "아기", "👶", 1,
          _actions("그림책 보기", "우유 먹고 쑥쑥", "옹알이 노래", "까꿍 놀이", "낮잠 자기")),
    Stage("kinder", "유치원생", "🧒", 3,
          _actions("블록 쌓기", "놀이터 뛰어놀기", "크레파스 그림", "소꿉놀이", "낮잠 자기")),
    Stage("elementary", "초등학생", "🎒", 5,
          _actions("받아쓰기 공부", "태권도 학원", "피아노 학원", "친구 생일파티", "푹 쉬기")),
    Stage("middle", "중학생", "📘", 8,
          _actions("시험 공부", "축구 하기", "밴드 동아리", "학생회 활동", "푹 쉬기")),
    Stage("high", "고등학생", "📝", 11,
          _actions("야간 자율학습", "체육대회 연습", "예체능 실기", "봉사활동", "푹 쉬기")),
    Stage("university", "대학생", "🎓", 14),
)
UNIVERSITY_LEVEL = STAGES[-1].min_level

# 대학 학년: 대학생이 된 뒤 레벨로 정한다. (학년, 필요 레벨)
UNIVERSITY_YEARS = ((1, 14), (2, 18), (3, 22), (4, 26))

# 진학 결과: 스탯 총합 기준 (가상의 대학)
UNIVERSITY_TIERS = (
    (280, "S", "한빛대학교"),
    (210, "A", "푸른숲대학교"),
    (140, "B", "새싹대학교"),
    (0, "C", "들꽃대학교"),
)
# 가장 높은 스탯으로 학과 결정 (동점이면 STAT_KEYS 순서)
MAJORS = {
    "intel": "컴퓨터공학과",
    "strength": "체육교육과",
    "sense": "시각디자인과",
    "social": "경영학과",
}


@dataclass
class CharacterState:
    name: str = "모험가"
    xp: int = 0
    stats: dict[str, int] = field(default_factory=lambda: {k: 0 for k in STAT_KEYS})
    fatigue: int = 0
    turn: int = 0
    university: str | None = None   # 예: "[S] 한빛대학교"
    major: str | None = None
    ending: str | None = None       # 진학할 때 정해진 엔딩 키 (endings.py)

    @property
    def level(self) -> int:
        return level_for_xp(self.xp)

    @property
    def stage(self) -> Stage:
        return stage_for_level(self.level)

    @property
    def day(self) -> int:
        return self.turn // len(SLOTS) + 1

    @property
    def slot(self) -> str:
        """지금 행동할 시간대."""
        return SLOTS[self.turn % len(SLOTS)]

    @property
    def age(self) -> int:
        stage = self.stage
        if stage.key == "university":
            return 18 + university_year(self.level)
        low, high = STAGE_AGES[stage.key]
        nxt = next_stage(stage)
        start = (stage.min_level - 1) * XP_PER_LEVEL
        end = (nxt.min_level - 1) * XP_PER_LEVEL
        fraction = (self.xp - start) / (end - start)
        return min(high, low + int(fraction * (high - low + 1)))


@dataclass(frozen=True)
class ActionResult:
    state: CharacterState
    message: str
    xp_gained: int
    stage_changed: Stage | None     # 새로 들어간 단계 (변화 없으면 None)
    admitted: bool                  # 이번 행동으로 대학 진학이 결정되었는지
    gains: dict[str, int] = field(default_factory=dict)   # 스탯별 상승량 (피로는 'fatigue')
    new_day: bool = False           # 저녁 행동이 끝나 밤이 지나갔는지
    grade: str | None = None        # 미니게임 등급
    exhausted: bool = False         # 탈진 상태에서 행동했는지


def stage_for_level(level: int) -> Stage:
    current = STAGES[0]
    for stage in STAGES:
        if level >= stage.min_level:
            current = stage
    return current


def next_stage(stage: Stage) -> Stage | None:
    index = STAGES.index(stage)
    return STAGES[index + 1] if index + 1 < len(STAGES) else None


def university_year(level: int) -> int:
    year = 1
    for y, min_level in UNIVERSITY_YEARS:
        if level >= min_level:
            year = y
    return year


def stage_title(state: CharacterState) -> str:
    stage = state.stage
    if stage.key == "university" and state.university:
        return f"{stage.icon} {state.university} {state.major} {university_year(state.level)}학년"
    return f"{stage.icon} {stage.name}"


def goal_text(state: CharacterState) -> str:
    """다음 목표 안내. 고등학생이면 예상 진학 결과도 함께."""
    nxt = next_stage(state.stage)
    if nxt is None:
        return "컴퓨터에서 성적을 입력하면 처음 입력할 때마다 +20 XP"
    xp_left = (nxt.min_level - 1) * XP_PER_LEVEL - state.xp
    turns_left = -(-xp_left // XP_PER_ACTION)
    if nxt.key == "university":
        university, major = admission(state.stats)
        return (f"대학 입시까지 {turns_left}턴 · 현재 예상 진학: {university} {major} "
                f"(스탯 총합 {sum(state.stats.values())})")
    return f"다음 성장: {nxt.name} (Lv.{nxt.min_level})까지 {turns_left}턴"


def stat_gain(fatigue: int, grade: str = "GOOD") -> tuple[int, int]:
    """(주 스탯 상승, 관련 스탯 상승). 지치면 줄고, 미니게임 등급만큼 곱해진다."""
    if fatigue >= FATIGUE_MAX:
        return 0, 0
    if fatigue >= TIRED_FATIGUE:
        return 1, 0
    return max(1, round(BASE_MAIN_GAIN * PERFORMANCE[grade])), 1


# 주 스탯이 오를 때 같이 조금 오르는 스탯
_SIDE_STAT = {"intel": "sense", "strength": "social", "sense": "intel", "social": "strength"}


def admission(stats: dict[str, int]) -> tuple[str, str]:
    """스탯으로 (대학 표기, 학과)를 정한다."""
    total = sum(stats.values())
    for threshold, rank, name in UNIVERSITY_TIERS:
        if total >= threshold:
            university = f"[{rank}] {name}"
            break
    best = max(STAT_KEYS, key=lambda k: (stats[k], -STAT_KEYS.index(k)))
    return university, MAJORS[best]


def apply_action(state: CharacterState, action_key: str, grade: str = "GOOD") -> ActionResult:
    """행동 하나를 수행한 새 상태를 돌려준다. 원래 state는 바꾸지 않는다.

    grade: 미니게임 등급 (PERFECT/GREAT/GOOD/BAD). 휴식에는 영향이 없다.
    """
    if grade not in PERFORMANCE:
        raise ValueError(f"알 수 없는 등급입니다: {grade}")
    stage = state.stage
    if stage.key == "university":
        raise ValueError("대학생은 성적 입력으로 성장합니다.")
    action = next((a for a in stage.actions if a.key == action_key), None)
    if action is None:
        raise ValueError(f"알 수 없는 행동입니다: {action_key}")

    stats = dict(state.stats)
    gains: dict[str, int] = {}
    exhausted = state.fatigue >= FATIGUE_MAX and action.stat is not None
    if action.stat is None:
        message = ""            # 실제로 회복한 양을 아래에서 계산해 적는다
        grade = None
    else:
        main, side = stat_gain(state.fatigue, grade)
        stats[action.stat] += main
        stats[_SIDE_STAT[action.stat]] += side
        gains[action.stat] = main
        if side:
            gains[_SIDE_STAT[action.stat]] = side
        parts = [f"{STAT_NAMES[k]} +{v}" for k, v in gains.items()]
        message = f"{action.name}! " + ", ".join(parts) if parts else f"{action.name}!"
        if main == 0:
            message += " (탈진해서 아무것도 얻지 못했어요… 쉬어야 해요)"
        elif state.fatigue >= TIRED_FATIGUE:
            message += " (지쳐서 효율이 떨어졌어요)"

    fatigue = min(FATIGUE_MAX, max(0, state.fatigue + action.fatigue))
    if action.stat is None:
        recovered = state.fatigue - fatigue
        message = f"{action.name} 😴 피로 -{recovered}" if recovered else f"{action.name} 😴 (이미 기운이 넘쳐요)"
    turn = state.turn + 1
    new_day = turn % len(SLOTS) == 0
    if new_day:     # 저녁 행동을 마치면 밤잠
        fatigue = max(0, fatigue - SLEEP_RECOVERY)
    new_state = replace(state, xp=state.xp + XP_PER_ACTION, stats=stats, fatigue=fatigue, turn=turn)

    new_stage = new_state.stage
    stage_changed = new_stage if new_stage != stage else None
    admitted = False
    if new_stage.key == "university" and new_state.university is None:
        university, major = admission(new_state.stats)
        new_state = replace(new_state, university=university, major=major, fatigue=0)
        admitted = True
    gains["fatigue"] = new_state.fatigue - state.fatigue     # 밤잠·입학 초기화까지 반영한 실제 변화

    return ActionResult(new_state, message, XP_PER_ACTION, stage_changed, admitted,
                        gains=gains, new_day=new_day, grade=grade, exhausted=exhausted)
