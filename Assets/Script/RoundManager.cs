using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 回合流程：每個角色有 maxLives 次機會（FighterStats），被 KO 就扣一次。
//   還有機會 → 下一回合：雙方回到起點、血量與顏色重置、ROUND N → FIGHT!
//   機會用完 → 比賽結束，顯示勝利者
// 場上放一個，掛在一個空物件上
public class RoundManager : MonoBehaviour
{
    [Serializable]
    public class Side
    {
        public FighterStats stats;
        [Tooltip("機會圖示，由左到右。剩 N 次，前 N 個亮起，其餘變暗")]
        public Image[] lifeIcons;
        [Tooltip("被 KO 時播的 Animator Trigger 名稱（例如 KO），留空或 Animator 沒有就不播")]
        public string koTrigger = "";
        [Tooltip("回合轉換時要暫時關掉的元件（例如 PlayerMovement、FighterAi），避免倒地時還能動。可留空")]
        public MonoBehaviour[] disableWhileLocked;

        [NonSerialized] public PlayerCombat combat;
        [NonSerialized] public Animator anim;
        [NonSerialized] public CharacterController cc;
        [NonSerialized] public Rigidbody rb;
        [NonSerialized] public Vector3 startPos;
        [NonSerialized] public Quaternion startRot;
        [NonSerialized] public bool origUseInput;
        [NonSerialized] public bool[] origEnabled;
    }

    public Side p1, p2;

    [Header("機會圖示外觀")]
    public Sprite lifeOnSprite;        // 留空 = 只用顏色區分
    public Sprite lifeOffSprite;
    public Color lifeOnColor = Color.white;
    public Color lifeOffColor = new Color(1f, 1f, 1f, 0.2f);

    [Header("畫面文字")]
    [Tooltip("畫面中央的大字（ROUND 1 / FIGHT! / KO!），可留空")]
    public TMP_Text centerText;
    [Tooltip("轉場黑幕（全螢幕黑色 Image 加 CanvasGroup），可留空")]
    public CanvasGroup fade;

    [Header("時間（秒，都用不受慢動作影響的時間）")]
    public float roundTextTime = 1.0f;
    public float fightTextTime = 0.7f;
    public float koTextTime = 1.3f;
    public float betweenRoundsTime = 0.8f;
    public float fadeTime = 0.3f;

    [Header("KO 慢動作")]
    [Range(0.05f, 1f)] public float koSlowMo = 0.25f;     // 1 = 不慢動作
    public float koSlowTime = 1.0f;

    [Header("比賽結束")]
    public float matchEndHold = 3f;
    [Tooltip("勾選：比賽結束後自動重新載入目前場景（展場循環用）。取消：停在結果畫面，等你接結算畫面")]
    public bool restartSceneOnMatchEnd = false;

    public int Round { get; private set; }
    public bool Fighting { get; private set; }

    public static event Action<int> OnRoundStart;                 // (第幾回合)
    public static event Action<FighterStats> OnMatchEnd;          // (勝利者，平手 = null)

    bool ending;

    void Start()
    {
        if (p1.stats == null || p2.stats == null)
        {
            Debug.LogError("[Round] P1 或 P2 的 Stats 沒拖，回合系統不會啟動", this);
            return;
        }

        Init(p1);
        Init(p2);

        p1.stats.OnDeath += HandleDeath;
        p2.stats.OnDeath += HandleDeath;
        p1.stats.OnLivesChanged += HandleLives;
        p2.stats.OnLivesChanged += HandleLives;

        RefreshIcons(p1);
        RefreshIcons(p2);
        if (centerText) centerText.gameObject.SetActive(false);
        if (fade) fade.alpha = 0f;

        StartCoroutine(BeginRound());
    }

    void OnDestroy()
    {
        if (p1.stats) { p1.stats.OnDeath -= HandleDeath; p1.stats.OnLivesChanged -= HandleLives; }
        if (p2.stats) { p2.stats.OnDeath -= HandleDeath; p2.stats.OnLivesChanged -= HandleLives; }
        if (Time.timeScale != 1f) Time.timeScale = 1f;
    }

    void Init(Side s)
    {
        var t = s.stats.transform;
        s.combat = s.stats.GetComponent<PlayerCombat>();
        s.anim = s.stats.GetComponentInChildren<Animator>();
        s.cc = s.stats.GetComponent<CharacterController>();
        s.rb = s.stats.GetComponent<Rigidbody>();
        s.startPos = t.position;
        s.startRot = t.rotation;
        s.origUseInput = s.combat != null && s.combat.useInput;
    }

    // ---------- 事件 ----------
    void HandleLives(int cur, int max)
    {
        RefreshIcons(p1);
        RefreshIcons(p2);
    }

    void HandleDeath()
    {
        if (ending || !Fighting) return;
        ending = true;
        StartCoroutine(EndRound());
    }

    void RefreshIcons(Side s)
    {
        if (s.lifeIcons == null || s.stats == null) return;
        for (int i = 0; i < s.lifeIcons.Length; i++)
        {
            var img = s.lifeIcons[i];
            if (img == null) continue;
            bool on = i < s.stats.Lives;
            img.color = on ? lifeOnColor : lifeOffColor;
            if (on && lifeOnSprite) img.sprite = lifeOnSprite;
            if (!on && lifeOffSprite) img.sprite = lifeOffSprite;
        }
    }

    // ---------- 回合開始 ----------
    IEnumerator BeginRound()
    {
        Round++;
        Fighting = false;
        Lock(true);
        OnRoundStart?.Invoke(Round);

        yield return Say("ROUND " + Round, roundTextTime);
        yield return Say("FIGHT!", fightTextTime);

        Lock(false);
        Fighting = true;
        ending = false;
    }

    // ---------- 回合結束 ----------
    IEnumerator EndRound()
    {
        yield return null;                                   // 等一幀，同一幀雙方都倒下才能判定平手（Double KO）

        bool d1 = p1.stats.IsDead, d2 = p2.stats.IsDead;
        if (!d1 && !d2) { ending = false; yield break; }

        Fighting = false;
        Lock(true);
        if (d1) PlayKo(p1);
        if (d2) PlayKo(p2);

        // 慢動作 + KO 字
        if (koSlowMo < 1f) Time.timeScale = koSlowMo;
        yield return Say(d1 && d2 ? "DOUBLE KO" : "KO!", koTextTime * koSlowMo < 0.4f ? koTextTime * 0.6f : koTextTime);
        Time.timeScale = 1f;

        if (d1) p1.stats.LoseLife();
        if (d2) p2.stats.LoseLife();

        bool over1 = p1.stats.Lives <= 0, over2 = p2.stats.Lives <= 0;
        if (over1 || over2)
        {
            FighterStats winner = (over1 && over2) ? null : (over1 ? p2.stats : p1.stats);
            yield return Say(winner == null ? "DRAW" : winner.name + " WINS", matchEndHold);
            OnMatchEnd?.Invoke(winner);
            if (restartSceneOnMatchEnd) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield break;                                      // 停在這裡，等你接結算畫面
        }

        // 下一回合：黑幕 → 重置 → 黑幕淡出 → ROUND N
        yield return new WaitForSecondsRealtime(betweenRoundsTime);
        yield return FadeTo(1f);
        ResetRound();
        yield return FadeTo(0f);
        StartCoroutine(BeginRound());
    }

    void PlayKo(Side s)
    {
        if (s.anim == null || string.IsNullOrEmpty(s.koTrigger)) return;
        foreach (var p in s.anim.parameters)
            if (p.name == s.koTrigger && p.type == AnimatorControllerParameterType.Trigger)
            {
                s.anim.SetTrigger(s.koTrigger);
                return;
            }
        Debug.LogWarning($"[Round] 「{s.stats.name}」的 Animator 沒有 Trigger「{s.koTrigger}」", this);
    }

    // 兩邊都回到初始狀態
    void ResetRound()
    {
        var fever = FeverController.Instance;
        if (fever != null && fever.IsActive) fever.Cancel();      // 還在 Fever 的話先結束

        foreach (var s in new[] { p1, p2 })
        {
            s.stats.ResetForRound();

            var t = s.stats.transform;
            if (s.cc) s.cc.enabled = false;
            if (s.rb) { s.rb.linearVelocity = Vector3.zero; s.rb.angularVelocity = Vector3.zero; }
            t.SetPositionAndRotation(s.startPos, s.startRot);
            if (s.cc) s.cc.enabled = true;

            if (s.anim != null)
            {
                s.anim.Rebind();                                  // 動畫回到預設狀態（站姿）
                s.anim.Update(0f);
            }
            if (s.combat != null)
            {
                s.combat.EnterCutscene();                         // 清掉招式、硬直、倒地、判定
                s.combat.ExitCutscene();
            }
        }
        Physics.SyncTransforms();
    }

    // 鎖住 / 解鎖雙方的操作
    void Lock(bool locked)
    {
        foreach (var s in new[] { p1, p2 })
        {
            if (s.combat != null) s.combat.useInput = locked ? false : s.origUseInput;

            if (s.disableWhileLocked == null) continue;
            if (locked)
            {
                s.origEnabled = new bool[s.disableWhileLocked.Length];
                for (int i = 0; i < s.disableWhileLocked.Length; i++)
                {
                    var c = s.disableWhileLocked[i];
                    if (c == null) continue;
                    s.origEnabled[i] = c.enabled;
                    c.enabled = false;
                }
            }
            else if (s.origEnabled != null)
            {
                for (int i = 0; i < s.disableWhileLocked.Length; i++)
                    if (s.disableWhileLocked[i] != null) s.disableWhileLocked[i].enabled = s.origEnabled[i];
            }
        }
    }

    // ---------- 畫面 ----------
    IEnumerator Say(string msg, float hold)
    {
        if (centerText == null) { yield return new WaitForSecondsRealtime(hold); yield break; }

        centerText.gameObject.SetActive(true);
        centerText.text = msg;
        var tr = centerText.rectTransform;

        float t = 0f;
        while (t < 0.15f)                                         // 彈出：從大縮回正常
        {
            t += Time.unscaledDeltaTime;
            tr.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(t / 0.15f));
            yield return null;
        }
        tr.localScale = Vector3.one;

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, hold - 0.15f));
        centerText.gameObject.SetActive(false);
    }

    IEnumerator FadeTo(float to)
    {
        if (fade == null) yield break;
        float from = fade.alpha, t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            fade.alpha = Mathf.Lerp(from, to, t / Mathf.Max(0.01f, fadeTime));
            yield return null;
        }
        fade.alpha = to;
    }
}