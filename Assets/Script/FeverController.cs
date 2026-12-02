using System;
using UnityEngine;

public class FeverController : MonoBehaviour
{
    public enum EndReason { TimeUp, TargetDown, Cancelled }

    public static FeverController Instance { get; private set; }

    [Header("時間（秒）")]
    public float feverDuration = 8f;
    public float maxDuration = 12f;            // Extend 延長的上限（之後 3v3 換人、命中延長用）

    [Header("灰血")]
    [Tooltip("勾選：時間到結算時灰血可以把人打死。取消：最少留 1 滴血")]
    public bool grayCanKill = false;
    [Range(0f, 1f)] public float settleRatio = 1f;     // 時間到時，灰血有幾成變成真傷害

    [Header("Fever 結束後吸收顏色")]
    [Tooltip("Fever 結束時保底得到幾個顏色")]
    public int baseColors = 1;
    [Tooltip("Fever 中每放幾次色彩技，就多得到 1 個顏色（最多補滿色盤）")]
    public int skillsPerBonusColor = 2;
    [Tooltip("時間到結束時，得到顏色")]
    public bool absorbOnTimeUp = true;
    [Tooltip("把對手打倒結束時，得到顏色")]
    public bool absorbOnTargetDown = true;
    [Tooltip("被中斷（V 鍵測試、演出切斷）時，也得到顏色")]
    public bool absorbOnCancel = true;

    [Header("Debug")]
    public bool debugLog = true;
    public KeyCode debugStartKey = KeyCode.F;          // 測試：強制開始 Fever
    public KeyCode debugCancelKey = KeyCode.V;         // 測試：中斷 Fever

    public bool IsActive { get; private set; }
    public FighterStats Owner { get; private set; }    // 進入 Fever 的人（吸色贏的那方）
    public FighterStats Target { get; private set; }   // 對手
    public float TimeLeft { get; private set; }
    public float Duration { get; private set; }        // 這次 Fever 目前的總長（延長後會變大），UI 用來算比例
    public int GrayHp { get; private set; }
    public int SkillsCast { get; private set; }        // 這次 Fever 放了幾次色彩技

    // 預計結束時會得到幾個顏色（UI 想顯示可以用）
    public int ColorsToGain => Mathf.Max(0, baseColors) + (skillsPerBonusColor > 0 ? SkillsCast / skillsPerBonusColor : 0);

    public event Action<FighterStats, FighterStats> OnFeverStart;      // (持有者, 對手)
    public event Action<FighterStats, EndReason, int> OnFeverEnd;      // (持有者, 原因, 實際結算的傷害)
    public event Action<int> OnGrayChanged;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsActive) Restore();
    }

    // 給其他腳本問：這個角色現在是不是霸體
    public bool IsArmored(FighterStats s) => IsActive && s != null && s == Owner;
    public static bool Armored(FighterStats s) => Instance != null && Instance.IsArmored(s);

    // ---------- 開始 ----------
    public bool Begin(FighterStats owner, FighterStats target)
    {
        if (IsActive || owner == null) return false;

        Owner = owner;
        Target = target;
        Duration = feverDuration;
        TimeLeft = feverDuration;
        GrayHp = 0;
        SkillsCast = 0;
        IsActive = true;

        owner.DamageInterceptor = Intercept;           // 傷害改記成灰血
        owner.WhitenLocked = true;                     // 雙方白化值凍結，避免 Fever 裡又觸發吸色
        if (target != null)
        {
            target.WhitenLocked = true;
            target.OnDeath += HandleTargetDeath;
        }

        OnFeverStart?.Invoke(owner, target);
        OnGrayChanged?.Invoke(0);
        if (debugLog) Debug.Log($"[Fever] 開始：持有者「{owner.name}」對手「{(target ? target.name : "無")}」時間 {feverDuration}s", this);
        return true;
    }

    // ---------- 進行中 ----------
    void Update()
    {
        HandleDebugKeys();
        if (!IsActive) return;

        if (Owner == null) { End(EndReason.Cancelled); return; }

        TimeLeft -= Time.deltaTime;                    // 用遊戲時間：頓幀時倒數也會暫停
        if (TimeLeft <= 0f) End(EndReason.TimeUp);
    }

    // 傷害攔截：持有者吃到的傷害先記成灰血，不扣真血
    bool Intercept(int dmg)
    {
        if (!IsActive || Owner == null) return false;

        int cap = grayCanKill ? Owner.CurrentHp : Owner.CurrentHp - 1;
        int next = Mathf.Min(GrayHp + dmg, Mathf.Max(0, cap));
        if (next != GrayHp)
        {
            GrayHp = next;
            OnGrayChanged?.Invoke(GrayHp);
        }
        return true;                                   // 這筆傷害已被處理
    }

    // 延長（之後 3v3 換人、命中延長用），有上限
    public void Extend(float seconds)
    {
        if (!IsActive) return;
        TimeLeft = Mathf.Min(maxDuration, TimeLeft + seconds);
        Duration = Mathf.Max(Duration, TimeLeft);
    }

    // 扣時間（之後色技每放一次呼叫）
    public void SpendTime(float seconds)
    {
        if (!IsActive) return;
        TimeLeft -= seconds;
        if (TimeLeft <= 0f) End(EndReason.TimeUp);
    }

    // 色技施放：剩餘時間必須大於花費才能放（不然放到一半 Fever 就結束了），不夠就回傳 false
    public bool TrySpendTime(float seconds)
    {
        if (!IsActive) return false;
        if (TimeLeft <= seconds) return false;
        TimeLeft -= seconds;
        return true;
    }
    // 色彩技在 Fever 中放出時呼叫（PlayerCombat 會自動呼叫）
    public void RegisterSkill()
    {
        if (!IsActive) return;
        SkillsCast++;
        if (debugLog) Debug.Log($"[Fever] 色彩技 第 {SkillsCast} 次 → 結束時可得 {ColorsToGain} 色", this);
    }

    void HandleTargetDeath() => End(EndReason.TargetDown);

    public void Cancel() => End(EndReason.Cancelled);

    // ---------- 結束與結算 ----------
    void Restore()
    {
        if (Owner != null)
        {
            Owner.DamageInterceptor = null;
            Owner.WhitenLocked = false;
        }
        if (Target != null)
        {
            Target.WhitenLocked = false;
            Target.OnDeath -= HandleTargetDeath;
        }
    }

    public void End(EndReason reason)
    {
        if (!IsActive) return;
        IsActive = false;

        var owner = Owner;
        var target = Target;
        Restore();                                     // 先還原攔截，後面的真傷害才會真的扣血

        int applied = 0;
        int gray = GrayHp;
        if (reason == EndReason.TimeUp && owner != null && !owner.IsDead && gray > 0)
        {
            int real = Mathf.RoundToInt(gray * settleRatio);
            if (!grayCanKill) real = Mathf.Min(real, owner.CurrentHp - 1);
            applied = Mathf.Max(0, real);
            if (applied > 0) owner.TakeDamage(applied);
        }
        // 對手倒下（成功）或中斷：灰血清零，不扣血

        GrayHp = 0;
        OnGrayChanged?.Invoke(0);

        // 吸收顏色：自己的主色 吸 對手的主色 → 依吸收表得到顏色，放進下一個空格
        bool absorb = reason == EndReason.TimeUp ? absorbOnTimeUp
                    : reason == EndReason.TargetDown ? absorbOnTargetDown
                    : absorbOnCancel;
        if (absorb && owner != null && !owner.IsDead)
            owner.AbsorbColorsFrom(target != null ? target.ownColor : ElementColor.None, ColorsToGain);

        OnFeverEnd?.Invoke(owner, reason, applied);

        if (debugLog)
        {
            string r = reason == EndReason.TimeUp ? "時間到" : reason == EndReason.TargetDown ? "對手倒下" : "中斷";
            Debug.Log($"[Fever] 結束（{r}）：灰血 {gray} → {(reason == EndReason.TimeUp ? $"結算成真傷害 {applied}" : "清零，不扣血")}", this);
        }

        Owner = null;
        Target = null;
    }

    // ---------- 測試鍵 ----------
    void HandleDebugKeys()
    {
        if (Input.GetKeyDown(debugCancelKey)) Cancel();

        if (Input.GetKeyDown(debugStartKey) && !IsActive)
        {
            var combats = FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None);
            FighterStats owner = null, target = null;
            foreach (var c in combats)
            {
                var s = c.GetComponent<FighterStats>();
                if (s == null) continue;
                if (owner == null && c.useInput) owner = s;     // 有輸入的是玩家
                else if (target == null) target = s;
            }
            if (owner == null || owner == target)
            {
                Debug.LogWarning("[Fever] 測試鍵：找不到角色。請確認場上有兩個角色，而且玩家的 Player Combat → Use Input 有勾", this);
                return;
            }
            Begin(owner, target);
        }
    }
}