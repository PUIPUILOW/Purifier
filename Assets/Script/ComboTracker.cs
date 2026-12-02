using System;
using System.Collections;
using System.Text;
using UnityEngine;

public class ComboTracker : MonoBehaviour
{
    [Header("連擊規則")]
    [Tooltip("最後一次命中之後，多久內再命中才算連擊")]
    public float comboWindow = 1.2f;
    [Tooltip("自己被打中就斷連")]
    public bool resetWhenHit = true;

    [Header("白化值倍率（讓 N 次有效攻擊剛好填滿白化值）")]
    public int hitsToFill = 6;
    [Tooltip("拿來計算倍率的「標準每次白化值」，填你最常用招式的 Whiten Gain")]
    public float referenceGain = 80f;
    public bool autoGrowth = true;
    [Tooltip("Auto Growth 關閉時手動指定：第 n 次的倍率 = 1 + (n-1) × Growth")]
    public float growth = 0.43f;
    [Tooltip("倍率上限。設太低會讓 N 次填不滿")]
    public float maxMultiplier = 10f;

    [Header("每 N 連擊的鏡頭演出")]
    public int milestoneEvery = 5;
    [Tooltip("建在角色底下的 Cinemachine Camera 機位，依序輪流使用；留空 = 沒有鏡頭演出")]
    public Transform[] milestoneShots;
    public float shotBlendIn = 0.15f;
    public float shotHold = 1f;
    public float shotBlendOut = 0.3f;
    [Tooltip("鏡頭演出期間凍結整個遊戲：鏡頭偏移和回來都在暫停中完成，解凍時鏡頭已經回到原位")]
    public bool freezeDuringShot = true;

    [Header("Debug")]
    public bool debugLog = true;

    public int Count { get; private set; }
    public FighterStats LastVictim { get; private set; }
    public float CurrentMultiplier => Count > 0 ? MultiplierFor(Count) : 1f;

    public event Action<int, float, FighterStats> OnComboHit;   // (連擊數, 這一下的倍率, 被打的人)
    public event Action<int> OnComboEnd;                        // (最終連擊數)
    public event Action<int> OnMilestone;                       // (連擊數)

    private FighterStats stats;
    private float lastHitTime;
    private int shotIndex;

    void Start()
    {
        stats = GetComponent<FighterStats>();
        if (stats != null) stats.OnWhitenFull += EndCombo;   // 白化值滿、進入吸色時結束連擊
    }

    void OnDestroy()
    {
        if (stats != null) stats.OnWhitenFull -= EndCombo;
    }

    void Update()
    {
        if (Count > 0 && Time.time - lastHitTime > comboWindow) EndCombo();
    }

    // 由 Hitbox 在「有效命中」時呼叫，回傳這一下的白化值倍率
    public float RegisterHit(FighterStats victim)
    {
        if (Count > 0 && (victim != LastVictim || Time.time - lastHitTime > comboWindow))
            EndCombo();

        Count++;
        LastVictim = victim;
        lastHitTime = Time.time;
        float mult = MultiplierFor(Count);

        if (debugLog)
            Debug.Log($"[Combo] {name} 第 {Count} 連擊　白化值倍率 ×{mult:F2}　打中「{(victim ? victim.name : "?")}」", this);

        OnComboHit?.Invoke(Count, mult, victim);

        if (milestoneEvery > 0 && Count % milestoneEvery == 0)
        {
            OnMilestone?.Invoke(Count);
            PlayMilestoneShot();
        }
        return mult;
    }

    // 自己被打中時由 Hitbox 呼叫
    public void NotifyGotHit()
    {
        if (resetWhenHit) EndCombo();
    }

    public void EndCombo()
    {
        if (Count == 0) return;
        int final = Count;
        Count = 0;
        LastVictim = null;
        if (debugLog) Debug.Log($"[Combo] {name} 連擊結束，最終 {final} 連擊", this);
        OnComboEnd?.Invoke(final);
    }

    // ---------- 倍率 ----------
    public float MultiplierFor(int n)
    {
        n = Mathf.Max(1, n);
        float g = autoGrowth ? AutoGrowth() : growth;
        return Mathf.Min(maxMultiplier, 1f + (n - 1) * g);
    }

    // 解 referenceGain × Σ(1 + (i-1)g) = 白化值上限，i = 1..N
    float AutoGrowth()
    {
        float n = hitsToFill;
        if (n < 2f || referenceGain <= 0f) return 0f;
        return Mathf.Max(0f, (FighterStats.MaxWhiten / referenceGain - n) / (n * (n - 1f) * 0.5f));
    }

    [ContextMenu("印出倍率表")]
    void PrintTable()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[Combo] 倍率表（標準白化值={referenceGain}，{hitsToFill} 次填滿 {FighterStats.MaxWhiten}，成長值={(autoGrowth ? AutoGrowth() : growth):F4}）");
        int cum = 0;
        for (int i = 1; i <= hitsToFill + 2; i++)
        {
            float m = MultiplierFor(i);
            int gain = Mathf.CeilToInt(referenceGain * m);
            cum += gain;
            sb.AppendLine($"  第 {i} 下：×{m:F2}　白化值 {gain}　累計 {cum}{(cum >= FighterStats.MaxWhiten ? "　← 已滿" : "")}");
        }
        Debug.Log(sb.ToString(), this);
    }

    // ---------- 每 N 連擊的鏡頭演出 ----------
    void PlayMilestoneShot()
    {
        if (milestoneShots == null || milestoneShots.Length == 0) return;
        if (FightCamera.Instance == null) return;
        if (FightCamera.IsShotActive)
        {
            if (debugLog) Debug.Log("[Combo] 略過鏡頭演出：目前已經有別的鏡頭演出（例如吸色）", this);
            return;
        }

        var anchor = milestoneShots[shotIndex++ % milestoneShots.Length];
        if (anchor != null) StartCoroutine(CameraAccent(anchor));
    }

    IEnumerator CameraAccent(Transform anchor)
    {
        float total = shotBlendIn + shotHold + shotBlendOut;
        if (freezeDuringShot) HitStop.Do(Mathf.CeilToInt((total + 0.05f) * 60f));   // 凍結比鏡頭演出多一點點，確保解凍時鏡頭已回位

        FightCamera.ShotTo(anchor, shotBlendIn);
        yield return new WaitForSecondsRealtime(shotBlendIn + shotHold);

        if (FightCamera.IsCurrent(anchor)) FightCamera.Release(shotBlendOut);
    }
}