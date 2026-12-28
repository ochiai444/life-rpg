"""미니게임 규칙 (화면과 분리된 순수 로직).

모든 미니게임은 같은 모양으로 쓴다:
    game.update(dt)      # 매 프레임
    game.press(key)      # 'space', 'left', 'right', '1', '2', '3'
    game.done            # 끝났는지
    game.grade           # 'PERFECT' | 'GREAT' | 'GOOD' | 'BAD'
"""

from __future__ import annotations

import random
from dataclasses import dataclass


def grade_from_ratio(ratio: float) -> str:
    if ratio >= 0.95:
        return "PERFECT"
    if ratio >= 0.7:
        return "GREAT"
    if ratio >= 0.4:
        return "GOOD"
    return "BAD"


class Minigame:
    title = ""
    help = ""

    def __init__(self) -> None:
        self.done = False
        self.time = 0.0

    @property
    def ratio(self) -> float:          # 0~1 점수
        raise NotImplementedError

    @property
    def grade(self) -> str:
        return grade_from_ratio(self.ratio)

    def update(self, dt: float) -> None:
        self.time += dt

    def press(self, key: str) -> None:
        pass


class TimingGame(Minigame):
    """집중력 게이지 (지능): 왕복하는 바늘을 초록 구간에서 멈춘다. 3번."""

    title = "집중력 게이지"
    help = "바늘이 초록 칸 한가운데 올 때 Space!"
    ROUNDS = 3
    ZONE = 0.18                 # 초록 구간 너비
    PAUSE = 0.6                 # 판정 후 다음 라운드까지

    def __init__(self, rng: random.Random | None = None) -> None:
        super().__init__()
        self.rng = rng or random.Random()
        self.round = 0
        self.points = 0
        self.needle = 0.0
        self.direction = 1
        self.speed = 0.9
        self.pause = 0.0
        self.last: str | None = None        # 'PERFECT' | 'GOOD' | 'MISS'
        self._new_target()

    def _new_target(self) -> None:
        self.target = self.rng.uniform(0.2, 0.8)

    @property
    def ratio(self) -> float:
        return self.points / (2 * self.ROUNDS)

    def update(self, dt: float) -> None:
        super().update(dt)
        if self.done:
            return
        if self.pause > 0:
            self.pause -= dt
            if self.pause <= 0:
                if self.round >= self.ROUNDS:
                    self.done = True
                else:
                    self._new_target()
            return
        self.needle += self.direction * self.speed * dt
        if self.needle >= 1:
            self.needle, self.direction = 1.0, -1
        elif self.needle <= 0:
            self.needle, self.direction = 0.0, 1

    def press(self, key: str) -> None:
        if key != "space" or self.done or self.pause > 0:
            return
        distance = abs(self.needle - self.target)
        if distance <= self.ZONE / 4:
            self.points += 2
            self.last = "PERFECT"
        elif distance <= self.ZONE / 2:
            self.points += 1
            self.last = "GOOD"
        else:
            self.last = "MISS"
        self.round += 1
        self.speed += 0.35          # 라운드마다 빨라진다
        self.pause = self.PAUSE


class MashGame(Minigame):
    """달리기 연타 (체력): 제한 시간 동안 ←→를 번갈아 누른다."""

    title = "달리기 연타"
    help = "← → 를 번갈아 빠르게!"
    DURATION = 4.0
    TARGET = 26

    def __init__(self) -> None:
        super().__init__()
        self.count = 0
        self.expect: str | None = None

    @property
    def remaining(self) -> float:
        return max(0.0, self.DURATION - self.time)

    @property
    def ratio(self) -> float:
        return min(1.0, self.count / self.TARGET)

    def update(self, dt: float) -> None:
        super().update(dt)
        if self.time >= self.DURATION:
            self.done = True

    def press(self, key: str) -> None:
        if self.done or key not in ("left", "right"):
            return
        if self.expect is None or key == self.expect:
            self.count += 1
            self.expect = "right" if key == "left" else "left"


class RhythmGame(Minigame):
    """리듬 연주 (감성): 다가오는 음표가 판정선에 닿을 때 Space."""

    title = "리듬 연주"
    help = "음표가 가운데 원에 닿을 때 Space!"
    NOTES = 8
    LEAD = 1.2                  # 음표가 나타나서 판정선까지 걸리는 시간
    PERFECT = 0.09
    GOOD = 0.18

    def __init__(self, rng: random.Random | None = None) -> None:
        super().__init__()
        rng = rng or random.Random()
        t = self.LEAD + 0.3
        self.notes: list[float] = []
        for _ in range(self.NOTES):
            self.notes.append(t)
            t += rng.choice((0.45, 0.6, 0.6, 0.9))
        self.judged: list[str | None] = [None] * self.NOTES
        self.last: str | None = None

    @property
    def points(self) -> int:
        return sum(2 if j == "PERFECT" else 1 if j == "GOOD" else 0 for j in self.judged)

    @property
    def ratio(self) -> float:
        return self.points / (2 * self.NOTES)

    def update(self, dt: float) -> None:
        super().update(dt)
        for i, note in enumerate(self.notes):        # 지나간 음표는 MISS
            if self.judged[i] is None and self.time - note > self.GOOD:
                self.judged[i] = "MISS"
                self.last = "MISS"
        if self.time > self.notes[-1] + 0.5:
            self.done = True

    def press(self, key: str) -> None:
        if key != "space" or self.done:
            return
        pending = [i for i, j in enumerate(self.judged) if j is None]
        if not pending:
            return
        i = min(pending, key=lambda k: abs(self.notes[k] - self.time))
        offset = abs(self.notes[i] - self.time)
        if offset <= self.PERFECT:
            self.judged[i] = "PERFECT"
        elif offset <= self.GOOD:
            self.judged[i] = "GOOD"
        elif offset <= 0.3:
            self.judged[i] = "MISS"     # 너무 일찍 누름
        else:
            return                      # 음표가 멀면 무시
        self.last = self.judged[i]


@dataclass(frozen=True)
class Talk:
    question: str
    answers: tuple[tuple[str, int], ...]        # (대답, 점수 0~2)


TALKS = (
    Talk("친구가 시험을 망쳐서 시무룩해. 뭐라고 할까?",
         (("다음엔 같이 공부하자! 내가 도와줄게", 2), ("괜찮아, 다들 그래", 1), ("그러게 공부 좀 하지", 0))),
    Talk("새로 전학 온 친구가 혼자 앉아 있어.",
         (("같이 놀자고 먼저 말을 건다", 2), ("눈이 마주치면 웃어 준다", 1), ("그냥 지나간다", 0))),
    Talk("친구가 내 장난감을 망가뜨렸어. 친구가 미안해해.",
         (("괜찮아! 같이 고쳐 보자", 2), ("다음엔 조심해 줘", 1), ("물어내!", 0))),
    Talk("모둠 활동에서 의견이 갈렸어.",
         (("다 같이 장단점을 적어 보자고 한다", 2), ("다수결로 정하자고 한다", 1), ("내 의견대로 밀어붙인다", 0))),
    Talk("친구 생일인데 깜빡했어!",
         (("솔직히 사과하고 손편지를 써 준다", 2), ("늦게라도 축하한다고 말한다", 1), ("모른 척한다", 0))),
    Talk("친구가 고민이 있다며 이야기를 꺼냈어.",
         (("끝까지 들어 주고 마음을 물어본다", 2), ("해결 방법부터 알려 준다", 1), ("내 얘기로 화제를 돌린다", 0))),
    Talk("단체 사진을 찍는데 친구가 눈을 감았어.",
         (("한 장 더 찍자고 한다", 2), ("웃기다며 같이 웃는다", 1), ("그냥 그대로 올린다", 0))),
    Talk("친구가 새 머리 모양을 보여 줬어.",
         (("잘 어울린다고 진심으로 칭찬한다", 2), ("오, 바꿨네?", 1), ("전이 더 나았는데", 0))),
)


class TalkGame(Minigame):
    """대화 (사회성): 친구에게 어떤 말을 할지 1·2·3으로 고른다."""

    title = "친구와 대화"
    help = "1 · 2 · 3 으로 대답을 고르세요"

    def __init__(self, rng: random.Random | None = None) -> None:
        super().__init__()
        rng = rng or random.Random()
        talk = rng.choice(TALKS)
        answers = list(talk.answers)
        rng.shuffle(answers)
        self.question = talk.question
        self.answers = answers
        self.chosen: int | None = None

    @property
    def ratio(self) -> float:
        if self.chosen is None:
            return 0.0
        return self.answers[self.chosen][1] / 2

    def press(self, key: str) -> None:
        if self.done or key not in ("1", "2", "3"):
            return
        self.chosen = int(key) - 1
        self.done = True


GAMES = {"intel": TimingGame, "strength": MashGame, "sense": RhythmGame, "social": TalkGame}


def make_minigame(action_key: str, rng: random.Random | None = None) -> Minigame | None:
    """행동에 맞는 미니게임. 휴식은 미니게임이 없다(None)."""
    cls = GAMES.get(action_key)
    if cls is None:
        return None
    return cls() if cls is MashGame else cls(rng)
