// 게임 상태의 단 하나의 주인. HUD·사운드·조명은 이벤트만 구독한다.
// 루프: 동네를 돌며 훈련 스팟에서 타이밍 미니게임 → 스탯·OVR 상승.
// 목표: 7일 안에 OVR 72 (리그 스카우트 = 승리). 7일째 밤이 지나도 못 넘으면 패배(동네 에이스 엔딩).
using System;
using UnityEngine;

public enum SeasonStat { Intel, Strength, Sense, Social, Rest }
public enum RunState { Ready, Running, Won, Lost }
public enum SeasonGrade { Miss, Good, Great, Perfect }

public class GameLoop : MonoBehaviour
{
    public static GameLoop I { get; private set; }

    [Header("목표와 압박 (eval 로 조정 가능)")]
    public int targetOvr = 72;
    public int maxDays = 7;
    public int slotsPerDay = 3;

    public RunState State { get; private set; } = RunState.Ready;
    public int Day { get; private set; } = 1;
    public int Slot { get; private set; } // 0 아침, 1 오후, 2 저녁
    public int Fatigue { get; private set; }
    public readonly int[] Stats = new int[4];
    public int Best { get; private set; }

    public static readonly string[] SlotNames = { "아침", "오후", "저녁" };
    public static readonly string[] StatNames = { "지능", "체력", "감성", "사회성" };

    public event Action<RunState> StateChanged;
    public event Action Changed;
    /// <summary>훈련 결과: 스탯, 등급, 오른 양</summary>
    public event Action<SeasonStat, SeasonGrade, int> Trained;
    public event Action<int> SlotAdvanced;

    void Awake()
    {
        I = this;
        Best = PlayerPrefs.GetInt("best_ovr", 0);
        ResetRun();
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    public int Overall()
    {
        float avg = 0;
        for (int i = 0; i < 4; i++) avg += Stats[i];
        avg /= 4f;
        return Mathf.Min(99, Mathf.RoundToInt(40 + Mathf.Min(avg, 100) * 0.59f));
    }

    public int ActionsLeft => (maxDays - Day) * slotsPerDay + (slotsPerDay - Slot);

    void ResetRun()
    {
        Day = 1;
        Slot = 0;
        Fatigue = 0;
        for (int i = 0; i < 4; i++) Stats[i] = 10;
    }

    public void StartRun()
    {
        ResetRun();
        Set(RunState.Running);
        SlotAdvanced?.Invoke(Slot);
        Changed?.Invoke();
    }

    public void Win() { if (State == RunState.Running) Set(RunState.Won); }
    public void Lose() { if (State == RunState.Running) Set(RunState.Lost); }

    void Set(RunState s)
    {
        State = s;
        if (s == RunState.Won || s == RunState.Lost)
        {
            Best = Mathf.Max(Best, Overall());
            PlayerPrefs.SetInt("best_ovr", Best);
            PlayerPrefs.Save();
        }
        StateChanged?.Invoke(s);
    }

    /// <summary>등급에 따른 상승량. 피로가 70 이상이면 절반.</summary>
    public int GainFor(SeasonGrade g)
    {
        int gain = g switch { SeasonGrade.Perfect => 15, SeasonGrade.Great => 10, SeasonGrade.Good => 6, _ => 2 };
        if (Fatigue >= 70) gain = Mathf.Max(1, gain / 2);
        return gain;
    }

    /// <summary>훈련 한 번: 스탯이 오르고 피로가 쌓이고 시간이 흐른다.</summary>
    public void Train(SeasonStat stat, SeasonGrade grade)
    {
        if (State != RunState.Running || stat == SeasonStat.Rest) return;
        int gain = GainFor(grade);
        Stats[(int)stat] = Mathf.Min(100, Stats[(int)stat] + gain);
        Fatigue = Mathf.Min(100, Fatigue + 15);
        Trained?.Invoke(stat, grade, gain);
        Changed?.Invoke();
        if (Overall() >= targetOvr) { Win(); return; }
        Advance(1);
    }

    /// <summary>집에서 쉬기: 피로를 풀고 다음 날 아침으로.</summary>
    public void Rest()
    {
        if (State != RunState.Running) return;
        Fatigue = Mathf.Max(0, Fatigue - 70);
        Changed?.Invoke();
        Advance(slotsPerDay - Slot);
    }

    void Advance(int slots)
    {
        Slot += slots;
        while (Slot >= slotsPerDay)
        {
            Slot -= slotsPerDay;
            Day++;
            Fatigue = Mathf.Max(0, Fatigue - 20); // 밤잠으로 조금 회복
        }
        if (Day > maxDays)
        {
            Day = maxDays;
            Slot = slotsPerDay - 1;
            Changed?.Invoke();
            Lose();
            return;
        }
        SlotAdvanced?.Invoke(Slot);
        Changed?.Invoke();
    }

    public string EndingTitle()
    {
        int o = Overall();
        if (State == RunState.Won) return "리그 스카우트 합격";
        if (o >= 66) return "동네 에이스";
        if (o >= 58) return "주말 리그 레귤러";
        return "벤치의 전설";
    }
}
