using System;
using System.Collections.Generic;
using UnityEngine;

// 新的顏色一定要加在最後面，前面的順序不能改（Unity 用數字存，插在中間會讓已經設好的顏色跑掉）
public enum ElementColor { None, Blue, Red, Green, Yellow, Purple, Orange, Pink }

public class FighterStats : MonoBehaviour
{
    public const int SlotCount = 6;
    public const int MaxWhiten = 999;

    [Header("Health")]
    public int maxHp = 1000;

    [Header("Lives（回合數，每次被 KO 扣一次）")]
    [Tooltip("每個角色有幾次機會，經典格鬥遊戲通常是 2")]
    public int maxLives = 2;

    [Header("Color")]
    public ElementColor ownColor = ElementColor.Blue;   // 角色自己的顏色（主色），固定在第 1 格，不會被消耗
    public ElementColor[] slots = new ElementColor[SlotCount];
    [Tooltip("原色吸原色時（例如藍吸紅），直接拿走對方原色的機率；其他時候得到混色（紫）")]
    [Range(0f, 1f)] public float directAbsorbChance = 0.3f;

    [Header("Debug")]
    public bool debugKeys = false;
    public bool debugLog = true;
    public FighterStats opponent;   // 測試吸色用
                                    // Fever 用：傷害攔截（回傳 true = 這筆傷害已被處理，不扣真血）、白化值鎖定
    public Func<int, bool> DamageInterceptor;
    public bool WhitenLocked;

    public int CurrentHp { get; private set; }
    public int Lives { get; private set; }
    public int Whiten { get; private set; }
    public bool IsAbsorbing { get; private set; }
    public bool IsDead => CurrentHp <= 0;

    // 上一次色彩技消耗的顏色與組合（之後特效、招式變化可以用）
    public ElementColor[] LastConsumed { get; private set; } = new ElementColor[0];
    public string LastCombo { get; private set; } = "";

    public event Action<int, int> OnHpChanged;       // (目前, 最大)
    public event Action<int, int> OnWhitenChanged;   // (目前, 最大)
    public event Action OnSlotsChanged;
    public event Action OnWhitenFull;                // 進入吸色模式
    public event Action OnDeath;
    public event Action<int, int> OnLivesChanged;    // (剩餘, 最大)
    public event Action<ElementColor, string> OnColorGained;        // (得到的顏色, 套用的規則)
    public event Action<ElementColor[], string> OnColorsConsumed;   // (消耗的顏色, 組合名稱)

    void Awake()
    {
        CurrentHp = maxHp;
        Lives = maxLives;
        slots = new ElementColor[SlotCount];   // 全部 None
        slots[0] = ownColor;                   // 第 1 格是自己的顏色
    }

    // ---------- 回合 ----------
    // 被 KO 時由 RoundManager 呼叫，扣一次機會
    public void LoseLife()
    {
        Lives = Mathf.Max(0, Lives - 1);
        OnLivesChanged?.Invoke(Lives, maxLives);
    }

    // 下一回合開始前：血量、白化值、顏色格子全部回到初始狀態（機會不動）
    public void ResetForRound()
    {
        CurrentHp = maxHp;
        Whiten = 0;
        IsAbsorbing = false;
        WhitenLocked = false;
        DamageInterceptor = null;
        LastConsumed = new ElementColor[0];
        LastCombo = "";
        slots = new ElementColor[SlotCount];
        slots[0] = ownColor;

        OnHpChanged?.Invoke(CurrentHp, maxHp);
        OnWhitenChanged?.Invoke(Whiten, MaxWhiten);
        OnSlotsChanged?.Invoke();
    }

    // 整場重來：機會也補滿
    public void ResetMatch()
    {
        Lives = maxLives;
        OnLivesChanged?.Invoke(Lives, maxLives);
        ResetForRound();
    }

    // ---------- 血量 ----------
    public void TakeDamage(int damage)
    {
        if (IsDead || damage <= 0) return;
        if (DamageInterceptor != null && DamageInterceptor(damage)) return;   // Fever：傷害先記成灰血
        CurrentHp = Mathf.Max(0, CurrentHp - damage);
        OnHpChanged?.Invoke(CurrentHp, maxHp);
        if (IsDead) OnDeath?.Invoke();
    }

    // ---------- 白化值 ----------
    public void AddWhiten(int amount)
    {
        if (WhitenLocked) return;                                             // Fever：白化值凍結
        if (IsDead || IsAbsorbing || amount <= 0) return;   // 吸色中不再累積

        Whiten = Mathf.Min(MaxWhiten, Whiten + amount);

        if (Whiten >= MaxWhiten)
        {
            Whiten = 0;            // 消耗所有白化值
            IsAbsorbing = true;    // 開啟吸色模式
            OnWhitenChanged?.Invoke(Whiten, MaxWhiten);
            OnWhitenFull?.Invoke();
        }
        else
        {
            OnWhitenChanged?.Invoke(Whiten, MaxWhiten);
        }
    }

    // ---------- 吸色 ----------
    // QTE 結束時呼叫：success 是 QTE 成不成功，color 是對方的顏色
    public bool FinishAbsorb(bool success, ElementColor color)
    {
        IsAbsorbing = false;
        if (!success) return false;
        return AddColor(color);
    }

    // 放進第一個空槽位，滿了回傳 false
    public bool AddColor(ElementColor color)
    {
        if (color == ElementColor.None) return false;
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == ElementColor.None)
            {
                slots[i] = color;
                OnSlotsChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

    public int EmptySlots
    {
        get { int n = 0; foreach (var c in slots) if (c == ElementColor.None) n++; return n; }
    }

    // Fever 結束後呼叫：用「自己的主色」吸收「對手的主色」count 次，每次依 ColorTable 擲一個顏色，放進空格
    // 一定拿得到：色表沒結果（例如同色）時，保底拿對手的主色；對手沒有主色就隨機一個原色
    // 色盤滿了就停。回傳實際拿到幾個
    public int AbsorbColorsFrom(ElementColor targetColor, int count)
    {
        var got = new List<string>();
        for (int i = 0; i < count; i++)
        {
            if (EmptySlots == 0)
            {
                if (debugLog) Debug.Log($"[Color] {name}：色盤已滿，剩下 {count - i} 色沒拿", this);
                break;
            }

            var c = ColorTable.Roll(ownColor, targetColor, directAbsorbChance);
            string note = "";
            if (c == ElementColor.None)
            {
                c = targetColor != ElementColor.None ? targetColor : RandomPrimary();
                note = "（保底）";
            }

            AddColor(c);
            got.Add(ColorAbsorption.ToChinese(c) + note);
            OnColorGained?.Invoke(c, note);
        }

        if (debugLog)
            Debug.Log($"[Color] {name}：{ColorAbsorption.ToChinese(ownColor)} 吸收 {ColorAbsorption.ToChinese(targetColor)}，" +
                      $"預計 {count} 色，得到 {got.Count} 色：{(got.Count > 0 ? string.Join("、", got) : "無")}", this);
        return got.Count;
    }

    public bool AbsorbColorFrom(ElementColor targetColor) => AbsorbColorsFrom(targetColor, 1) > 0;

    static ElementColor RandomPrimary()
    {
        var pool = new[] { ElementColor.Red, ElementColor.Yellow, ElementColor.Blue };
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    // ---------- 消耗顏色（Fever 外施放色彩技用） ----------
    // 可以消耗的顏色 = 第 2 格之後、獲得的顏色（主色不會被消耗），依取得順序
    public List<ElementColor> GainedColors()
    {
        var list = new List<ElementColor>();
        for (int i = 1; i < SlotCount; i++)
            if (slots[i] != ElementColor.None) list.Add(slots[i]);
        return list;
    }

    public int GainedCount => GainedColors().Count;
    public bool CanConsume(int count) => count <= 0 || GainedCount >= count;

    // 消耗 count 個獲得的顏色。有組合（互補、三原色、三間色）優先消耗組合，沒有就從最早的開始
    public bool TryConsumeColors(int count)
    {
        if (count <= 0) return true;
        var gained = GainedColors();
        var pick = ColorAbsorption.PickToConsume(gained, count, out string combo);
        if (pick == null) return false;

        var used = new ElementColor[pick.Length];
        var remove = new HashSet<int>(pick);
        for (int i = 0; i < pick.Length; i++) used[i] = gained[pick[i]];

        // 重新排列：主色 + 剩下的顏色（保持取得順序往前補齊）+ 空格
        int w = 1;
        for (int i = 0; i < gained.Count; i++)
            if (!remove.Contains(i)) slots[w++] = gained[i];
        for (; w < SlotCount; w++) slots[w] = ElementColor.None;

        LastConsumed = used;
        LastCombo = combo;
        OnSlotsChanged?.Invoke();
        OnColorsConsumed?.Invoke(used, combo);

        if (debugLog)
        {
            var names = new string[used.Length];
            for (int i = 0; i < used.Length; i++) names[i] = ColorAbsorption.ToChinese(used[i]);
            Debug.Log($"[Color] {name} 消耗 {string.Join("、", names)}（{combo}），剩 {GainedCount} 色", this);
        }
        return true;
    }

    // ---------- 測試用快捷鍵 ----------
    void Update()
    {
        if (!debugKeys) return;
        if (Input.GetKeyDown(KeyCode.H)) TakeDamage(100);          // H：自己扣 100 血
        if (Input.GetKeyDown(KeyCode.G)) AddWhiten(300);           // G：加白化值
        if (Input.GetKeyDown(KeyCode.O) && IsAbsorbing && opponent != null)
            FinishAbsorb(true, opponent.ownColor);                 // O：模擬吸色成功
        if (Input.GetKeyDown(KeyCode.C))                           // C：隨機加一個顏色（測試 Fever 外的色彩技）
        {
            var pool = new[] { ElementColor.Red, ElementColor.Yellow, ElementColor.Blue,
                               ElementColor.Orange, ElementColor.Green, ElementColor.Purple };
            var c = pool[UnityEngine.Random.Range(0, pool.Length)];
            if (AddColor(c) && debugLog) Debug.Log($"[Color] {name} 測試：加入 {ColorAbsorption.ToChinese(c)}", this);
        }
        if (Input.GetKeyDown(KeyCode.X) && opponent != null)       // X：模擬 Fever 結束吸收
            AbsorbColorFrom(opponent.ownColor);
    }
}