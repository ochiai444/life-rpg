// 타이밍 미니게임: 바늘이 오가는 게이지에서 초록 구간에 멈추면 성공, 가운데 노란 칸이면 PERFECT.
// 날이 갈수록 바늘이 빨라지고 구간이 좁아진다 (압박).
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class TimingGame : MonoBehaviour
{
    public static TimingGame I { get; private set; }

    public bool Open { get; private set; }
    public Station Current { get; private set; }
    public float Needle { get; private set; }      // 0..1
    public float ZoneCenter { get; private set; }  // 0..1
    public float ZoneWidth { get; private set; }
    public float PerfectWidth => ZoneWidth * 0.3f;
    public float Speed { get; private set; }
    public Grade? Result { get; private set; }

    public event Action Opened;
    public event Action<Grade> Resolved;
    public event Action Closed;

    InputAction hitA, hitB, hitC;
    float dir = 1f, resultTimer, delay;

    void Awake() => I = this;
    void OnDestroy() { if (I == this) I = null; }

    void OnEnable()
    {
        hitA = InputSystem.actions.FindAction("Player/Jump");
        hitB = InputSystem.actions.FindAction("Player/Attack");
        hitC = InputSystem.actions.FindAction("Player/Interact");
        hitA.started += OnHit;
        hitB.started += OnHit;
        hitC.started += OnHit;
    }

    void OnDisable()
    {
        if (hitA != null) hitA.started -= OnHit;
        if (hitB != null) hitB.started -= OnHit;
        if (hitC != null) hitC.started -= OnHit;
    }

    void OnHit(InputAction.CallbackContext _) => Hit();

    public void Begin(Station s)
    {
        if (Open) return;
        var g = GameLoop.I;
        Current = s;
        Open = true;
        Result = null;
        Needle = 0;
        dir = 1;
        delay = 0.35f; // 여는 키가 곧바로 판정되지 않게
        float t = (g.Day - 1) / (float)Mathf.Max(1, g.maxDays - 1);
        Speed = Mathf.Lerp(0.9f, 1.6f, t);
        ZoneWidth = Mathf.Lerp(0.24f, 0.15f, t);
        ZoneCenter = UnityEngine.Random.Range(0.3f, 0.8f);
        Sfx.I?.Play("open");
        Opened?.Invoke();
    }

    /// <summary>바늘 멈추기 (Space · E · 클릭, 또는 스크립트)</summary>
    public void Hit()
    {
        if (!Open || Result != null || delay > 0) return;
        float off = Mathf.Abs(Needle - ZoneCenter);
        Grade g = off <= PerfectWidth / 2 ? Grade.Perfect
            : off <= ZoneWidth / 2 ? Grade.Great
            : off <= ZoneWidth ? Grade.Good
            : Grade.Miss;
        Result = g;
        resultTimer = 1.1f;
        Resolved?.Invoke(g);
    }

    void Update()
    {
        if (!Open) return;
        if (delay > 0) delay -= Time.deltaTime;
        if (Result == null)
        {
            Needle += dir * Speed * Time.deltaTime;
            if (Needle > 1) { Needle = 1; dir = -1; }
            if (Needle < 0) { Needle = 0; dir = 1; }
            return;
        }
        resultTimer -= Time.deltaTime;
        if (resultTimer <= 0)
        {
            Open = false;
            var stat = Current.stat;
            var grade = Result.Value;
            Closed?.Invoke();
            GameLoop.I.Train(stat, grade);
        }
    }
}
