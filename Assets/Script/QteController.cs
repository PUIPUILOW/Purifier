using System;
using UnityEngine;

public class QteController : MonoBehaviour
{
    [Header("Tuning")]
    public float startValue = 0.5f;        // 0 = 被吸方完勝，1 = 發動方完勝
    public float pushPerPress = 0.04f;
    public float autoMashPerSecond = 6f;   // 測試用自動狂按的速度
    public float timeLimit = 8f;           // 保底：超時由領先方獲勝（平手算發動方）
    public int resolveHitStopFrames = 8;   // 勝負成立時的頓幀

    public bool Active { get; private set; }
    public float Value { get; private set; }
    public bool AttackerWon { get; private set; }
    public string EndReason { get; private set; }

    public event Action<float> OnValueChanged;
    public event Action<int> OnPress;                 // 0 = 發動方，1 = 被吸方
    public event Action<bool, string> OnResolved;

    private FighterInput atkIn, defIn;
    private bool atkAuto, defAuto;
    private float elapsed;

    public void Begin(FighterInput attacker, bool attackerAuto, FighterInput defender, bool defenderAuto)
    {
        atkIn = attacker; atkAuto = attackerAuto;
        defIn = defender; defAuto = defenderAuto;
        Value = startValue;
        elapsed = 0f;
        Active = true;
        OnValueChanged?.Invoke(Value);
    }

    public void Cancel() => Active = false;

    void Update()
    {
        if (!Active) return;
        elapsed += Time.unscaledDeltaTime;

        int pa = Pressed(atkIn, atkAuto);
        int pd = Pressed(defIn, defAuto);
        if (pa > 0) OnPress?.Invoke(0);
        if (pd > 0) OnPress?.Invoke(1);

        if (pa != pd)
        {
            Value = Mathf.Clamp01(Value + (pa - pd) * pushPerPress);
            OnValueChanged?.Invoke(Value);
        }

        // 勝負成立的當幀就結束，不等時間
        if (Value >= 1f) Resolve(true, "推到底");
        else if (Value <= 0f) Resolve(false, "推到底");
        else if (elapsed >= timeLimit) Resolve(Value >= 0.5f, "超時");
    }

    void Resolve(bool attackerWon, string reason)
    {
        Active = false;
        AttackerWon = attackerWon;
        EndReason = reason;
        if (resolveHitStopFrames > 0) HitStop.Do(resolveHitStopFrames);
        OnResolved?.Invoke(attackerWon, reason);
    }

    int Pressed(FighterInput input, bool auto)
    {
        int n = (input != null && input.MashPressed) ? 1 : 0;
        if (auto && UnityEngine.Random.value < autoMashPerSecond * Time.unscaledDeltaTime) n++;
        return n;
    }
}