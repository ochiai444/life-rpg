import random

import pytest

from life_rpg.minigames import (
    MashGame, RhythmGame, TalkGame, TimingGame, grade_from_ratio, make_minigame,
)


def run(game, seconds, dt=1 / 60):
    for _ in range(int(seconds / dt)):
        game.update(dt)


@pytest.mark.parametrize("ratio,grade", [(1.0, "PERFECT"), (0.95, "PERFECT"), (0.8, "GREAT"),
                                         (0.5, "GOOD"), (0.39, "BAD"), (0, "BAD")])
def test_grade_from_ratio(ratio, grade):
    assert grade_from_ratio(ratio) == grade


def test_make_minigame():
    assert isinstance(make_minigame("intel"), TimingGame)
    assert isinstance(make_minigame("strength"), MashGame)
    assert isinstance(make_minigame("sense"), RhythmGame)
    assert isinstance(make_minigame("social"), TalkGame)
    assert make_minigame("rest") is None


# ---------- 집중력 게이지 ----------

def press_when_needle_at(game, target):
    """바늘이 target에 가장 가까워질 때 Space."""
    for _ in range(2000):
        if abs(game.needle - target) < 0.02:
            game.press("space")
            return
        game.update(1 / 240)
    raise AssertionError("바늘이 목표에 오지 않음")


def finish_round(game):
    run(game, TimingGame.PAUSE + 0.05)


def test_timing_perfect_run():
    game = TimingGame(random.Random(1))
    for _ in range(TimingGame.ROUNDS):
        press_when_needle_at(game, game.target)
        assert game.last == "PERFECT"
        finish_round(game)
    assert game.done and game.grade == "PERFECT"


def test_timing_misses():
    game = TimingGame(random.Random(2))
    for _ in range(TimingGame.ROUNDS):
        far = 0.0 if game.target > 0.5 else 1.0
        press_when_needle_at(game, abs(far - 0.01))
        assert game.last == "MISS"
        finish_round(game)
    assert game.done and game.grade == "BAD"


def test_timing_ignores_presses_during_pause_and_speeds_up():
    game = TimingGame(random.Random(3))
    speed = game.speed
    game.press("space")
    game.press("space")             # 판정 직후 연타는 무시
    assert game.round == 1 and game.speed > speed


# ---------- 달리기 연타 ----------

def test_mash_counts_only_alternating():
    game = MashGame()
    for key in ("left", "left", "right", "right", "left"):
        game.press(key)
    assert game.count == 3
    game.press("space")
    assert game.count == 3


def test_mash_grade_and_timeout():
    game = MashGame()
    for i in range(MashGame.TARGET):
        game.press("left" if i % 2 == 0 else "right")
    assert game.grade == "PERFECT" and not game.done
    run(game, MashGame.DURATION + 0.1)
    assert game.done and game.remaining == 0
    game.press("left")
    assert game.count == MashGame.TARGET        # 끝난 뒤 입력은 무시


def test_mash_slow_player_gets_bad():
    game = MashGame()
    for i in range(5):
        game.press("left" if i % 2 == 0 else "right")
    run(game, MashGame.DURATION + 0.1)
    assert game.grade == "BAD"


# ---------- 리듬 ----------

def test_rhythm_perfect_hits():
    game = RhythmGame(random.Random(4))
    for note in game.notes:
        run(game, note - game.time)
        game.press("space")
    run(game, 1)
    assert game.done and game.judged == ["PERFECT"] * RhythmGame.NOTES
    assert game.grade == "PERFECT"


def test_rhythm_no_input_all_miss():
    game = RhythmGame(random.Random(5))
    run(game, game.notes[-1] + 1)
    assert game.done and set(game.judged) == {"MISS"} and game.grade == "BAD"


def test_rhythm_good_and_early_press():
    game = RhythmGame(random.Random(6))
    run(game, game.notes[0] - 0.14)
    game.press("space")                         # 0.14초 일찍 → GOOD
    assert game.judged[0] == "GOOD"
    run(game, game.notes[1] - game.time - 0.25)
    game.press("space")                         # 0.25초 일찍 → MISS
    assert game.judged[1] == "MISS"


def test_rhythm_far_press_ignored():
    game = RhythmGame(random.Random(7))
    game.press("space")                         # 첫 음표가 아직 멀다
    assert game.judged[0] is None


# ---------- 대화 ----------

@pytest.mark.parametrize("score,grade", [(2, "PERFECT"), (1, "GOOD"), (0, "BAD")])
def test_talk_choice_grades(score, grade):
    game = TalkGame(random.Random(8))
    index = next(i for i, (_, s) in enumerate(game.answers) if s == score)
    game.press("space")                         # 숫자가 아니면 무시
    assert not game.done
    game.press(str(index + 1))
    assert game.done and game.grade == grade
    game.press("1")                             # 고른 뒤에는 바뀌지 않음
    assert game.grade == grade


def test_talk_has_three_answers_with_one_best():
    for seed in range(20):
        game = TalkGame(random.Random(seed))
        assert sorted(s for _, s in game.answers) == [0, 1, 2]


def test_base_minigame_contract():
    from life_rpg.minigames import Minigame
    game = Minigame()
    game.update(0.5)
    game.press("space")                         # 기본은 아무 일도 하지 않는다
    assert game.time == 0.5 and not game.done
    with pytest.raises(NotImplementedError):
        game.ratio


def test_timing_good_zone():
    game = TimingGame(random.Random(8))
    press_when_needle_at(game, game.target + TimingGame.ZONE * 0.375)   # 초록 칸 가장자리
    assert game.last == "GOOD" and game.points == 1


def test_rhythm_ignores_other_keys_and_presses_after_all_judged():
    game = RhythmGame(random.Random(9))
    game.press("left")
    assert game.judged[0] is None
    run(game, game.notes[-1] + 0.4)             # 모두 MISS로 판정된 뒤
    game.press("space")
    assert set(game.judged) == {"MISS"}
    run(game, 0.2)
    assert game.done
    game.press("space")


def test_talk_ratio_before_choice():
    assert TalkGame(random.Random(1)).ratio == 0.0
