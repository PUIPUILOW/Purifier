using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;

// 終端機風格的資訊面板：像代碼一樣一個字一個字印出角色資訊（血量、白化值、建議）
// 用法：掛在面板底下的 TextMeshPro 文字物件上，把 Target 拖成要顯示的角色（有 FighterStats 的那個）
public class TerminalReadout : MonoBehaviour
{
    [Header("資料來源")]
    [Tooltip("要顯示誰的資訊（拖角色，要有 FighterStats）")]
    public FighterStats target;
    [Tooltip("面板上顯示的名字，例如 P1")]
    public string label = "P1";

    [Header("顯示")]
    [Tooltip("面板上的 TextMeshPro 文字（留空 = 用這個物件上的）")]
    public TMP_Text text;
    [Tooltip("最多同時顯示幾行，超過會把最舊的擠掉")]
    public int maxLines = 7;
    [Tooltip("每個字印出的間隔（秒），越小越快")]
    public float charInterval = 0.012f;
    public string prompt = "> ";
    public bool showCursor = true;

    [Header("更新頻率")]
    [Tooltip("每隔幾秒印一次狀態回報")]
    public float reportEvery = 4f;
    [Tooltip("閒置時隨機印出的系統訊息（營造科技感）")]
    public string[] idleLines =
    {
        "SYS: SCANNING TARGET...", "SYS: LINK STABLE", "SYS: SYNC OK",
        "SYS: PURIFIER CORE ONLINE", "SYS: DATA STREAM ACTIVE"
    };

    readonly List<string> lines = new List<string>();     // 已經印完的行
    readonly Queue<string> pending = new Queue<string>(); // 等著印的行
    string typing = "";                                   // 正在印的那一行
    bool busy;
    float lastHp = -1f, reportTimer;
    bool warnedMissing;

    // 用名字去找 FighterStats 裡的數值（欄位或屬性），找不到就回傳 false
    // 這樣即使變數名稱跟我猜的不一樣，也不會編譯錯誤
    static readonly string[] HpNames = { "currentHp", "currentHP", "hp", "HP", "Hp", "health", "currentHealth", "Health", "CurrentHp", "CurrentHealth" };
    static readonly string[] MaxHpNames = { "maxHp", "maxHP", "MaxHp", "MaxHP", "maxHealth", "MaxHealth", "startHp" };
    static readonly string[] WhitenNames = { "whiten", "currentWhiten", "Whiten", "whitenValue", "CurrentWhiten", "white" };
    static readonly string[] MaxWhitenNames = { "maxWhiten", "MaxWhiten", "whitenMax", "WhitenMax" };

    void Awake()
    {
        if (text == null) text = GetComponent<TMP_Text>();
    }

    void Start()
    {
        Enqueue("BOOT: PURIFIER TERMINAL v0.1");
        Enqueue("LINK: " + label + " ... OK");
        if (target == null) { Enqueue("ERR: NO TARGET"); return; }
        StartCoroutine(Printer());
    }

    void Update()
    {
        if (target == null) return;

        float hp, maxHp;
        if (!Read(target, HpNames, out hp))
        {
            if (!warnedMissing)
            {
                warnedMissing = true;
                Enqueue("ERR: HP NOT FOUND");
                Debug.LogWarning("[Terminal] 在 FighterStats 找不到血量變數，請把下面這串名單貼給我：\n" + ListMembers(target));
            }
            return;
        }
        if (!Read(target, MaxHpNames, out maxHp)) maxHp = Mathf.Max(hp, 100f);

        // 血量變動時立刻印一行
        if (lastHp >= 0f && !Mathf.Approximately(hp, lastHp))
        {
            float d = hp - lastHp;
            Enqueue((d < 0 ? "ALERT: DMG " : "INFO: HEAL +") + Mathf.Abs(Mathf.RoundToInt(d)) +
                    "  |  HP " + Mathf.RoundToInt(hp) + "/" + Mathf.RoundToInt(maxHp));
            if (hp <= 0f) Enqueue("FATAL: UNIT DOWN");
        }
        lastHp = hp;

        // 定期狀態回報 + 建議
        reportTimer += Time.unscaledDeltaTime;
        if (reportTimer >= reportEvery)
        {
            reportTimer = 0f;
            Report(hp, maxHp);
        }
    }

    void Report(float hp, float maxHp)
    {
        float ratio = maxHp > 0f ? hp / maxHp : 0f;
        Enqueue("STATUS: HP " + Mathf.RoundToInt(hp) + "/" + Mathf.RoundToInt(maxHp) + "  " + Bar(ratio, 12));

        float w, maxW;
        if (Read(target, WhitenNames, out w) && Read(target, MaxWhitenNames, out maxW) && maxW > 0f)
        {
            float wr = w / maxW;
            Enqueue("WHITEN: " + Mathf.RoundToInt(wr * 100f) + "%  " + Bar(wr, 12));
            if (wr >= 0.99f) Enqueue("SUGGEST: FEVER READY - ACTIVATE");
        }

        if (ratio <= 0.25f) Enqueue("SUGGEST: DEFENSIVE POSTURE / AVOID TRADES");
        else if (ratio <= 0.5f) Enqueue("SUGGEST: PLAY SAFE / CONFIRM HITS");
        else Enqueue("SUGGEST: MAINTAIN PRESSURE");

        if (idleLines != null && idleLines.Length > 0 && UnityEngine.Random.value < 0.5f)
            Enqueue(idleLines[UnityEngine.Random.Range(0, idleLines.Length)]);
    }

    static string Bar(float ratio, int n)
    {
        int f = Mathf.Clamp(Mathf.RoundToInt(ratio * n), 0, n);
        return "[" + new string('#', f) + new string('-', n - f) + "]";
    }

    // ---------- 打字機 ----------
    public void Enqueue(string line)
    {
        pending.Enqueue(line);
        if (!busy && isActiveAndEnabled && target != null) StartCoroutine(Printer());
    }

    IEnumerator Printer()
    {
        if (busy) yield break;
        busy = true;
        float cursorTimer = 0f;
        while (true)
        {
            if (pending.Count == 0)
            {
                // 沒東西要印時，游標閃爍
                cursorTimer += Time.unscaledDeltaTime;
                Refresh((int)(cursorTimer * 2f) % 2 == 0);
                yield return null;
                continue;
            }

            string line = prompt + pending.Dequeue();
            var sb = new StringBuilder();
            float acc = 0f;
            for (int i = 0; i < line.Length; i++)
            {
                sb.Append(line[i]);
                typing = sb.ToString();
                Refresh(true);
                acc += charInterval;
                if (acc >= Time.unscaledDeltaTime)       // 一幀可以印多個字，才不會被幀率卡住
                {
                    yield return null;
                    acc = 0f;
                }
            }
            lines.Add(line);
            typing = "";
            while (lines.Count > maxLines) lines.RemoveAt(0);
            Refresh(true);
        }
    }

    void Refresh(bool cursorOn)
    {
        if (text == null) return;
        var sb = new StringBuilder();
        foreach (var l in lines) sb.Append(l).Append('\n');
        sb.Append(typing);
        if (showCursor && cursorOn) sb.Append('_');
        text.text = sb.ToString();
    }

    // ---------- 用名字讀 FighterStats 的數值 ----------
    static bool Read(object o, string[] names, out float value)
    {
        value = 0f;
        var t = o.GetType();
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var n in names)
        {
            var f = t.GetField(n, F);
            if (f != null && IsNum(f.FieldType)) { value = Convert.ToSingle(f.GetValue(o)); return true; }
            var p = t.GetProperty(n, F);
            if (p != null && p.CanRead && p.GetIndexParameters().Length == 0 && IsNum(p.PropertyType))
            { value = Convert.ToSingle(p.GetValue(o)); return true; }
        }
        return false;
    }

    static bool IsNum(Type t) { return t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(long); }

    static string ListMembers(object o)
    {
        var sb = new StringBuilder();
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var f in o.GetType().GetFields(F)) sb.Append(f.FieldType.Name).Append(' ').Append(f.Name).Append('\n');
        foreach (var p in o.GetType().GetProperties(F)) sb.Append(p.PropertyType.Name).Append(' ').Append(p.Name).Append(" (property)\n");
        return sb.ToString();
    }
}