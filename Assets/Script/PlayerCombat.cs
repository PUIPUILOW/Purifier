using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerMovement))]
public class PlayerCombat : MonoBehaviour
{
    public enum AttackButton { Punch, Kick, Color1, Color2, Color3 }
    public enum AttackDir { Neutral, Down, Back }
    public enum HitReaction { Normal, Launch }       // Hitbox 會用到
    public enum HitFxStyle { None, Light, Medium, Heavy, Impact }   // 打擊特效種類（Hitbox 會用到）
    public enum SpecialFx { None, Shockwave, SparkBurst, StarShower, Slash, CrossFlash, SpeedLines }   // 進階特效（每招不同）
    enum RelDir { None, Forward, Down, Back }

    [System.Serializable]
    public class MuzzlePoint
    {
        [Tooltip("槍口位置：在槍上建一個空物件放在槍口，藍色箭頭（Z 軸）要指向子彈射出去的方向")]
        public Transform point;
        [Tooltip("這個槍口的 Particle System（火花、火光），開槍時會一起播。可以放 0~多個")]
        public ParticleSystem[] particles;
    }

    [System.Serializable]
    public class AttackMove
    {
        public string name = "新招式";
        public AttackButton button = AttackButton.Punch;
        public AttackDir direction = AttackDir.Neutral;

        [Header("動畫")]
        [Tooltip("Animator 的 Trigger 參數名稱。留空 = 使用 AttackTrigger")]
        public string animTrigger = "";
        [Tooltip("連放時輪流使用的其他動畫（Trigger 名稱）。1 色技：每次點按播不同的短動畫")]
        public string[] extraTriggers;

        [Header("判定：這一招要啟用哪些 Hitbox（把場景裡的 Hitbox 物件拖進來）")]
        public GameObject[] hitboxes;

        [Header("數值（會寫進上面的 Hitbox）")]
        public int damage = 50;
        public int whitenGain = 80;
        public int hitStopFrames = 6;
        [Tooltip("勾選 = 動畫事件可以多次重新開啟判定（多段攻擊）。預設只開一次")]
        public bool multiHit = false;

        [Header("打到對手時的反應（會寫進上面的 Hitbox）")]
        [Tooltip("Normal = 一般受擊（硬直）。Launch = 把對手擊飛")]
        public HitReaction reaction = HitReaction.Normal;
        [Tooltip("擊飛速度：X = 往後推的速度，Y = 往上飛的速度（Launch Up）。只有 Reaction 是 Launch 時才有作用")]
        public Vector2 launchVelocity = new Vector2(5f, 9f);

        [Header("打擊特效（會寫進上面的 Hitbox）")]
        [Tooltip("None = 這招沒有特效。Light = 小火花（輕拳）。Medium = 尖刺+放射線+星星。Heavy = 更大更多星星（重擊、終結技）。Impact = 滿版漩渦環＋閃電撕裂＋火花（最誇張）")]
        public HitFxStyle hitFx = HitFxStyle.Medium;
        [Tooltip("特效大小倍率，1 = 預設。想讓這招特效更大就調高")]
        public float hitFxScale = 1f;
        [Tooltip("疊在普通特效上面的進階特效，每一招可以選不同的。None = 不加")]
        public SpecialFx specialFx = SpecialFx.None;
        public float specialFxScale = 1f;
        [Tooltip("用 Particle System 做好的特效 Prefab（拖 Project 裡的 Prefab 進來）。打到對手時會在打擊點生成，留空 = 不用")]
        public GameObject hitFxPrefab;
        [Tooltip("Prefab 生成後幾秒自動刪除，要比特效本身長")]
        public float hitFxPrefabLife = 2f;

        [Header("槍口特效（動畫事件 OnFire 觸發，雙槍可以輪流開火）")]
        [Tooltip("槍口清單。雙槍就放 2 個，開槍時會輪流用")]
        public MuzzlePoint[] muzzles;
        [Tooltip("勾選 = 左右槍輪流開火。不勾 = 每次所有槍口同時開火")]
        public bool alternateMuzzles = true;
        [Tooltip("勾選 = 開火時產生彩色潑濺 + 黑色閃電（Fever 色彩技用）")]
        public bool colorSplash = false;
        public Color splashColor = Color.white;
        public float splashScale = 1f;
        [Tooltip("每次開火的鏡頭震動，連射時建議小一點，0 = 不震")]
        public float splashShake = 0.08f;

        [Header("條件")]
        public bool requireGrounded = true;

        [Header("連放")]
        [Tooltip("大於 0：出手這麼久之後，就可以直接接下一次同一招。而且按住按鍵不放時，會自動連發")]
        public float chainAfter = 0f;

        [Header("色彩技（Fever 專用）")]
        [Tooltip("施放時扣掉的 Fever 時間（秒）")]
        public float feverCost = 0f;
        [Tooltip("施放時切過去的機位（要有 Cinemachine Camera 元件），留空 = 不動鏡頭")]
        public Transform cameraShot;
        public float cameraShotTime = 1f;
        public float cameraBlendIn = 0.15f;
        public float cameraBlendOut = 0.3f;

        [System.NonSerialized] public int variantIndex;
    }

    [Header("Input（按鍵與手柄設定在 FighterInput）")]
    public bool useInput = true;           // 對手取消勾選
    public KeyCode testHitKey = KeyCode.T; // 測試用：模擬被打

    [Header("出招輸入（拳 / 踢 / 色彩共用）")]
    [Tooltip("按鍵在這段時間內按過，之後才給方向（或招式還沒收完就先按）也算數（秒）")]
    public float inputBuffer = 0.2f;
    [Tooltip("測試用：不在 Fever、也沒有顏色，一樣可以放色彩技（不扣時間也不扣顏色）。平常取消勾選：Fever 外有足夠顏色就能放，放出時消耗顏色")]
    public bool allowOutsideFever = false;
    public bool logSkills = true;          // 色彩技每次施放、放不出來都印一行，確認沒問題後可以關掉

    [Header("招式表（元件標題列右鍵可以一次建立預設招式）")]
    public List<AttackMove> moves = new List<AttackMove>();

    [Header("舊版 Hitbox（招式沒指定 Hitbox 時才會用它）")]
    public GameObject attackHitbox;

    [Header("Effects (optional)")]
    public ParticleSystem muzzleFlash;

    [Header("Safety")]
    public float failSafeTime = 2f;        // 萬一 Event 沒觸發，這麼久後強制解鎖

    // 1 = 面向右, -1 = 面向左，由 FaceTarget 設定
    [HideInInspector] public int Facing = 1;

    [Header("Camera Shake")]
    public float attackShakeAmp = 0.06f;
    public float attackShakeTime = 0.12f;
    public float hitShakeAmp = 0.15f;
    public float hitShakeTime = 0.2f;

    private Animator animator;
    private PlayerMovement movement;
    private FighterInput inp;
    private FighterStats stats;
    private Knockdown knock;
    private int muzzleCursor;               // 雙槍輪流開火用
    private bool isAttacking, isHitStun, inCutscene, hitboxUsed;
    private bool newIntent;                // 這一幀有新操作（剛按下色彩鍵，或方向剛換了），診斷訊息用
    private float failSafeAt, moveStartTime;
    private AttackMove currentMove;

    private readonly HashSet<GameObject> allHitboxes = new HashSet<GameObject>();
    private readonly HashSet<string> triggerNames = new HashSet<string>();
    private readonly HashSet<string> animParams = new HashSet<string>();
    private readonly HashSet<string> warned = new HashSet<string>();

    public bool CanAct => !isAttacking && !isHitStun && !inCutscene;
    public bool IsKnockedDown => knock != null && knock.Busy;      // FighterAi 會用：擊飛 / 倒地 / 起身中
    public AttackMove CurrentMove => currentMove;

    // 連放：這一招還沒收完，但已經過了「可以接下一次」的時間
    bool CanChain => isAttacking && !isHitStun && !inCutscene && currentMove != null
                     && currentMove.chainAfter > 0f && Time.time - moveStartTime >= currentMove.chainAfter;

    // ---------- 演出鎖定 ----------
    public void EnterCutscene()
    {
        if (knock == null) knock = GetComponent<Knockdown>();
        if (knock != null) knock.ForceRecover();      // 演出開始時，擊飛 / 倒地中的角色強制站好

        inCutscene = true;
        isAttacking = false;
        isHitStun = false;
        currentMove = null;
        if (inp != null) inp.ClearBuffers();          // 演出前先按的鍵不要在演出結束後突然出招
        ResetAllTriggers();
        OffAll();
    }

    public void ExitCutscene() => inCutscene = false;

    void Start()
    {
        animator = GetComponentInChildren<Animator>();
        movement = GetComponent<PlayerMovement>();
        stats = GetComponent<FighterStats>();
        knock = GetComponent<Knockdown>();
        inp = GetComponent<FighterInput>();
        if (inp == null) inp = gameObject.AddComponent<FighterInput>();

        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (var p in animator.parameters) animParams.Add(p.name);

        foreach (var m in moves)
        {
            triggerNames.Add(TriggerOf(m));
            if (m.extraTriggers != null)
                foreach (var t in m.extraTriggers) if (!string.IsNullOrEmpty(t)) triggerNames.Add(t);
            if (m.hitboxes != null)
                foreach (var go in m.hitboxes) if (go) allHitboxes.Add(go);
        }
        if (attackHitbox) allHitboxes.Add(attackHitbox);

        foreach (var m in moves)
        {
            foreach (var t in AllTriggers(m))
                if (!animParams.Contains(t))
                    Debug.LogWarning($"[Combat] {name} 的招式「{m.name}」的 Trigger「{t}」在 Animator 裡不存在，這個動畫不會播", this);
            if ((m.hitboxes == null || m.hitboxes.Length == 0) && attackHitbox == null)
                Debug.LogWarning($"[Combat] {name} 的招式「{m.name}」沒有指定 Hitbox", this);
        }
        OffAll();
    }

    static string TriggerOf(AttackMove m) => string.IsNullOrEmpty(m.animTrigger) ? "AttackTrigger" : m.animTrigger;

    static IEnumerable<string> AllTriggers(AttackMove m)
    {
        yield return TriggerOf(m);
        if (m.extraTriggers != null)
            foreach (var t in m.extraTriggers) if (!string.IsNullOrEmpty(t)) yield return t;
    }

    // 連放時依序輪流使用不同的動畫
    string NextTrigger(AttackMove m)
    {
        string first = TriggerOf(m);
        if (m.extraTriggers == null || m.extraTriggers.Length == 0) return first;

        int total = 1 + m.extraTriggers.Length;
        int i = m.variantIndex % total;
        m.variantIndex++;
        string t = i == 0 ? first : m.extraTriggers[i - 1];
        return string.IsNullOrEmpty(t) ? first : t;
    }

    // 參數不存在就略過，不會一直報錯
    void SafeSet(string param)
    {
        if (animator == null) return;
        if (animParams.Contains(param)) { animator.SetTrigger(param); return; }
        if (warned.Add(param)) Debug.LogWarning($"[Combat] {name} 的 Animator 沒有參數「{param}」", this);
    }

    void SafeReset(string param)
    {
        if (animator != null && animParams.Contains(param)) animator.ResetTrigger(param);
    }

    void ResetAllTriggers()
    {
        SafeReset("AttackTrigger");
        SafeReset("HitTrigger");
        foreach (var t in triggerNames) SafeReset(t);
    }

    // ---------- 輸入 ----------
    void Update()
    {
        newIntent = useInput && inp != null && (inp.ColorPressed || inp.DirectionChanged);

        if (useInput && (CanAct || CanChain)) TryStartAttack();

        if (useInput && Input.GetKeyDown(testHitKey)) TakeHit();

        // 保險：Event 漏掉時不會永遠卡死（演出中、擊飛 / 倒地中不處理，那些由各自的計時器負責）
        bool knockBusy = knock != null && knock.Busy;
        if (!inCutscene && !knockBusy && !CanAct && Time.time > failSafeAt)
        {
            if (isAttacking)
                Debug.LogWarning($"[Combat] {name} 保險解鎖：招式「{(currentMove != null ? currentMove.name : "?")}」超過 {failSafeTime} 秒沒收到 OnAttackEnd（動畫沒播出，或 clip 上沒有 OnAttackEnd 事件）", this);
            isAttacking = false;
            isHitStun = false;
            currentMove = null;
            OffAll();
        }
    }

    void TryStartAttack()
    {
        bool chaining = !CanAct;

        // 同一幀按了多個鍵：色彩 → 拳 → 踢，前面的優先
        if (TryButton(FighterInput.Btn.Color, chaining)) return;
        if (TryButton(FighterInput.Btn.Punch, chaining)) return;
        TryButton(FighterInput.Btn.Kick, chaining);
    }

    // 所有按鍵共用的出招規則：
    //   1) 按鍵最近 inputBuffer 秒內按過 → 用「現在」的方向出招（先後順序不限）
    //   2) 按鍵正被按住，而且方向剛換了，換出來的方向剛好是這個鍵的特定招式 → 出招
    //   3) 這一招標了「可連放」（chainAfter > 0），按鍵一直按住 → 收完自動接下一次
    bool TryButton(FighterInput.Btn b, bool chaining)
    {
        bool buffered = inp.Buffered(b, inputBuffer);
        bool held = inp.Held(b);
        if (!buffered && !held) return false;

        bool isColor = b == FighterInput.Btn.Color;
        var rel = ReadRelDir();

        AttackMove move;
        bool specific;                     // 這個方向對這個鍵有專屬招式（不是退回站立招式）
        if (isColor) { move = ColorMoveFor(rel); specific = move != null; }
        else move = PhysicalMoveFor(b, rel, out specific);
        if (move == null) return false;

        bool byBuffer = buffered;
        bool byHold = held && ((inp.DirectionChanged && specific) || move.chainAfter > 0f);
        if (!byBuffer && !byHold) return false;

        if (chaining && move != currentMove) return false;        // 連放時只接受同一招，其他的留在緩衝裡等
        if (move.requireGrounded && !movement.IsGrounded)
        {
            if (isColor) Why("這一招要在地面上才能放");
            return false;
        }

        // 色彩技：
        //   Fever 中 → 付 Fever 時間（不消耗顏色）
        //   Fever 外 → 要有足夠的「獲得的顏色」，放出時消耗（前 = 1 色，下 = 2 色，后 = 3 色；主色不會被消耗）
        bool inFever = FeverController.Armored(stats);
        int colorNeed = 0;
        bool consumeColors = false;
        if (isColor)
        {
            colorNeed = move.button == AttackButton.Color1 ? 1
                      : move.button == AttackButton.Color2 ? 2
                      : move.button == AttackButton.Color3 ? 3 : 0;

            if (inFever)
            {
                if (move.feverCost > 0f)
                {
                    var fc = FeverController.Instance;
                    if (fc == null || !fc.TrySpendTime(move.feverCost))
                    {
                        Why($"Fever 剩餘時間不夠（這一招要 {move.feverCost}s）");
                        return false;
                    }
                }
            }
            else if (!allowOutsideFever)
            {
                if (stats == null || !stats.CanConsume(colorNeed))
                {
                    Why($"不在 Fever，而且顏色不夠（這一招要 {colorNeed} 個獲得的顏色，現在有 {(stats != null ? stats.GainedCount : 0)} 個）");
                    return false;
                }
                consumeColors = true;
            }
        }

        if (consumeColors && !stats.TryConsumeColors(colorNeed))
        {
            Why("消耗顏色失敗");
            return false;
        }

        inp.Consume(b);                                           // 這次按鍵用掉了，不會重複觸發
        StartMove(move);

        // Fever 中每放一次色彩技，就記一次（Fever 結束時依次數給顏色）
        if (isColor && inFever && FeverController.Instance != null)
            FeverController.Instance.RegisterSkill();

        if (isColor && logSkills)
            Debug.Log($"[Skill] {name} 施放「{move.name}」" + (inFever && FeverController.Instance != null
                ? $"　扣 {move.feverCost}s，Fever 剩 {FeverController.Instance.TimeLeft:F1}s"
                : consumeColors ? $"　消耗 {colorNeed} 個顏色（{stats.LastCombo}），剩 {stats.GainedCount} 個"
                : "　（Fever 外測試，不扣時間也不扣顏色）"), this);
        return true;
    }

    // 色彩技：往前 = 1 色，往下 = 2 色，往后 = 3 色；沒有方向 = 之後留給色相權限
    AttackMove ColorMoveFor(RelDir rel)
    {
        if (rel == RelDir.None) return null;

        var btn = rel == RelDir.Forward ? AttackButton.Color1
                : rel == RelDir.Down ? AttackButton.Color2
                : AttackButton.Color3;

        var m = FindMove(btn, AttackDir.Neutral);
        if (m == null && warned.Add("nomove" + btn))
            Debug.LogWarning($"[Combat] {name} 的招式表沒有「{btn}」這一招（元件標題列右鍵 →「建立色彩技」）", this);
        return m;
    }

    // 拳 / 踢：下 = 下 + 鍵，后 = 后 + 鍵，其他 = 站立招式
    AttackMove PhysicalMoveFor(FighterInput.Btn b, RelDir rel, out bool specific)
    {
        var btn = b == FighterInput.Btn.Punch ? AttackButton.Punch : AttackButton.Kick;
        var d = rel == RelDir.Down ? AttackDir.Down : rel == RelDir.Back ? AttackDir.Back : AttackDir.Neutral;

        var m = FindMove(btn, d);
        specific = m != null && d != AttackDir.Neutral && m.direction == d;
        return m;
    }

    // 只在「有新操作」那一幀印原因，按住不放時不會洗版
    void Why(string reason)
    {
        if (!logSkills || !newIntent) return;
        Debug.Log($"[Skill] {name} 色彩鍵有按到，但沒放出來：{reason}", this);
    }

    // 相對方向：往面向的方向 = 前，反方向 = 后（左右兩個角色都適用）
    RelDir ReadRelDir()
    {
        if (inp.DownHeld) return RelDir.Down;

        float h = inp.Horizontal;
        if (h == 0f) return RelDir.None;

        int rel = (int)Mathf.Sign(h) * movement.inputToWorld;     // 按的方向換算成世界方向
        return rel == Facing ? RelDir.Forward : RelDir.Back;
    }

    // 找完全符合的；沒有就退回同按鍵的站立招式
    AttackMove FindMove(AttackButton b, AttackDir d)
    {
        AttackMove neutral = null;
        foreach (var m in moves)
        {
            if (m.button != b) continue;
            if (m.direction == d) return m;
            if (m.direction == AttackDir.Neutral) neutral = m;
        }
        return neutral;
    }

    void StartMove(AttackMove m)
    {
        string trig = NextTrigger(m);
        if (animParams.Count > 0 && !animParams.Contains(trig))
        {
            if (warned.Add(trig)) Debug.LogWarning($"[Combat] 招式「{m.name}」的 Trigger「{trig}」在 Animator 裡不存在，已略過", this);
            return;
        }

        if (isAttacking) OffAll();                    // 連放：先關掉上一下的判定

        currentMove = m;
        hitboxUsed = false;
        isAttacking = true;
        moveStartTime = Time.time;
        failSafeAt = Time.time + failSafeTime;
        animator.SetTrigger(trig);

        if (m.cameraShot != null) StartCoroutine(CameraAccent(m));
    }

    // 鏡頭偏移：切到指定機位，停留一下，再平滑回來
    IEnumerator CameraAccent(AttackMove m)
    {
        if (FightCamera.IsShotActive) yield break;    // 已經有別的鏡頭演出（吸色、連擊）就不動
        FightCamera.ShotTo(m.cameraShot, m.cameraBlendIn);
        yield return new WaitForSecondsRealtime(m.cameraBlendIn + m.cameraShotTime);
        if (FightCamera.IsCurrent(m.cameraShot)) FightCamera.Release(m.cameraBlendOut);
    }

    // ---------- 被打 ----------
    // 被攻擊時由 Hitbox 呼叫（傷害由 Hitbox 另外處理，這裡只管動作與擊飛）
    public void TakeHit(HitReaction reaction = HitReaction.Normal, Vector2 launchVelocity = default)
    {
        if (inCutscene) return;
        if (FeverController.Armored(stats)) return;               // Fever 霸體：不硬直、不被打斷、不被擊飛
        if (knock != null && knock.Invincible) return;            // 倒地 / 起身中無敵

        float dirZ = -Facing;                                     // 往後飛 = 面向的反方向

        if (knock != null && knock.Current == Knockdown.State.Air)
        {
            // 空中被打：擊飛招再擊飛（有次數上限，由 Knockdown 計算），一般攻擊只小幅彈起
            if (reaction == HitReaction.Launch) knock.Launch(launchVelocity, dirZ);
            else knock.AirHit(dirZ);
            return;
        }
        if (knock != null && knock.Busy) return;                  // 倒地 / 起身中

        if (reaction == HitReaction.Launch && knock != null)
        {
            Interrupt();
            knock.Launch(launchVelocity, dirZ);
            return;
        }

        // 普通受擊
        Interrupt();
        SafeSet("HitTrigger");
    }

    // 打斷目前的動作，進入硬直
    void Interrupt()
    {
        isAttacking = false;
        currentMove = null;
        isHitStun = true;
        failSafeAt = Time.time + failSafeTime;
        ResetAllTriggers();                     // 避免硬直結束後突然補一發
        OffAll();                               // 被打斷時關掉自己所有判定
    }

    // ===== 以下由 Animation Event 透過 Relay 呼叫 =====
    public void OnFire()
    {
        if (muzzleFlash) muzzleFlash.Play();

        var m = currentMove;
        if (m == null || m.muzzles == null || m.muzzles.Length == 0) return;

        if (m.alternateMuzzles)
        {
            muzzleCursor = (muzzleCursor + 1) % m.muzzles.Length;
            FireMuzzle(m, m.muzzles[muzzleCursor]);
        }
        else
        {
            foreach (var mp in m.muzzles) FireMuzzle(m, mp);
        }
    }

    void FireMuzzle(AttackMove m, MuzzlePoint mp)
    {
        if (mp == null || mp.point == null) return;

        if (mp.particles != null)
            foreach (var ps in mp.particles)
                if (ps != null) ps.Play(true);

        if (m.colorSplash)
            HitFxPlayer.PlayColorSplash(mp.point.position, mp.point.forward, m.splashColor, m.splashScale, m.splashShake);
    }

    // 啟用「目前這一招」指定的 Hitbox，並把這一招的數值寫進去
    public void OnHitboxOn()
    {
        if (hitboxUsed && currentMove != null && !currentMove.multiHit) return;   // 同一招只開一次
        hitboxUsed = true;
        OffAll();

        bool any = false;
        if (currentMove != null && currentMove.hitboxes != null)
        {
            foreach (var go in currentMove.hitboxes)
            {
                if (go == null) continue;
                var hb = go.GetComponent<Hitbox>();
                if (hb != null)
                {
                    hb.damage = currentMove.damage;
                    hb.whitenGain = currentMove.whitenGain;
                    hb.hitStopFrames = currentMove.hitStopFrames;
                    hb.reaction = currentMove.reaction;
                    hb.launchVelocity = currentMove.launchVelocity;
                    hb.fxStyle = currentMove.hitFx;
                    hb.fxScaleMul = currentMove.hitFxScale;
                    hb.specialFx = currentMove.specialFx;
                    hb.specialScale = currentMove.specialFxScale;
                    hb.fxPrefab = currentMove.hitFxPrefab;
                    hb.fxPrefabLife = currentMove.hitFxPrefabLife;
                }
                go.SetActive(true);
                any = true;
            }
        }

        if (!any && attackHitbox != null)       // 舊版後備
            attackHitbox.SetActive(true);

        FightCamera.Shake(attackShakeAmp, attackShakeTime);
    }

    public void OnHitboxOff() => OffAll();

    public void OnAttackEnd()
    {
        isAttacking = false;
        currentMove = null;
        OffAll();                               // 保險：收招時一定關掉
    }

    public void OnHitEnd()
    {
        // 擊飛 / 倒地中，不被受擊動畫的事件解鎖（Knockdown 起身完成後會自己呼叫這裡）
        if (knock != null && knock.Busy) return;
        isHitStun = false;
    }

    void OffAll()
    {
        foreach (var go in allHitboxes) if (go) go.SetActive(false);
    }

    // ---------- 編輯器便利功能 ----------
    [ContextMenu("建立預設招式（拳 / 踢 × 站立 / 下 / 后）")]
    void CreateDefaultMoves()
    {
        moves.RemoveAll(m => m.button == AttackButton.Punch || m.button == AttackButton.Kick);
        moves.InsertRange(0, new[]
        {
            new AttackMove { name = "站立拳", button = AttackButton.Punch, direction = AttackDir.Neutral },
            new AttackMove { name = "下 + 拳", button = AttackButton.Punch, direction = AttackDir.Down },
            new AttackMove { name = "后 + 拳", button = AttackButton.Punch, direction = AttackDir.Back },
            new AttackMove { name = "站立踢", button = AttackButton.Kick, direction = AttackDir.Neutral },
            new AttackMove { name = "下 + 踢", button = AttackButton.Kick, direction = AttackDir.Down,
                             reaction = HitReaction.Launch, launchVelocity = new Vector2(3f, 9f) },
            new AttackMove { name = "后 + 踢", button = AttackButton.Kick, direction = AttackDir.Back },
        });
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("建立色彩技（1 / 2 / 3 色）")]
    void CreateColorMoves()
    {
        moves.RemoveAll(m => m.button == AttackButton.Color1 || m.button == AttackButton.Color2 || m.button == AttackButton.Color3);
        moves.Add(new AttackMove
        {
            name = "1 色（前 + 色彩）",
            button = AttackButton.Color1,
            damage = 40,
            whitenGain = 0,
            hitStopFrames = 3,
            feverCost = 0.5f,
            chainAfter = 0.12f
        });
        moves.Add(new AttackMove
        {
            name = "2 色（下 + 色彩）",
            button = AttackButton.Color2,
            damage = 120,
            whitenGain = 0,
            hitStopFrames = 8,
            feverCost = 1f
        });
        moves.Add(new AttackMove
        {
            name = "3 色（后 + 色彩）",
            button = AttackButton.Color3,
            damage = 200,
            whitenGain = 0,
            hitStopFrames = 12,
            feverCost = 1.5f,
            cameraShotTime = 1.2f,
            reaction = HitReaction.Launch,
            launchVelocity = new Vector2(4f, 10f)
        });
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}