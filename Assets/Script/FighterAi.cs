using UnityEngine;

// ????? AI???????????????????????????? FighterInput?
// ????????????????????????????
// ????? FighterInput ???????????????????
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(FighterInput))]
public class FighterAI : MonoBehaviour
{
    [Header("??")]
    public bool aiEnabled = true;
    [Tooltip("?????? AI ? / ???? = ???????????")]
    public KeyCode toggleKey = KeyCode.F1;

    [Header("????? = ???????????")]
    public Transform target;

    [Header("??????????? Z ??")]
    [Tooltip("??????????")]
    public float attackRange = 1.8f;
    [Tooltip("?????????")]
    public float tooClose = 0.7f;

    [Header("????????????")]
    public float thinkMin = 0.15f;
    public float thinkMax = 0.40f;

    [Header("???0 ~ 1?")]
    [Tooltip("?????????????")]
    [Range(0, 1)] public float aggression = 0.6f;
    [Tooltip("???????? + ?????")]
    [Range(0, 1)] public float lowAttackChance = 0.3f;
    [Tooltip("???????? + ?????")]
    [Range(0, 1)] public float backAttackChance = 0.15f;
    [Tooltip("????????Fever ???????????????????")]
    [Range(0, 1)] public float colorSkillChance = 0.3f;
    [Tooltip("????????????")]
    [Range(0, 1)] public float retreatAfterAttack = 0.3f;
    [Tooltip("??????????")]
    [Range(0, 1)] public float jumpInChance = 0.05f;

    [Header("Debug")]
    public bool debugLog = false;

    private FighterInput inp;
    private PlayerCombat combat, targetCombat;
    private PlayerMovement movement;
    private FighterStats stats;

    private float nextThink, holdUntil;
    private float curH; private bool curDown;
    private bool retreatPending;

    void Awake()
    {
        inp = GetComponent<FighterInput>();
        combat = GetComponent<PlayerCombat>();
        movement = GetComponent<PlayerMovement>();
        stats = GetComponent<FighterStats>();
        inp.aiControlled = true;                       // AI ??????????? / ????????
    }

    void Start()
    {
        if (target == null)
        {
            foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None))
                if (c != combat) { target = c.transform; break; }
        }
        if (target != null) targetCombat = target.GetComponent<PlayerCombat>();
        else Debug.LogWarning($"[AI] {name}????????????? Target", this);
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            aiEnabled = !aiEnabled;
            Debug.Log($"[AI] {name}?AI {(aiEnabled ? "??" : "????????")}", this);
        }

        if (!aiEnabled || target == null || stats == null || stats.IsDead)
        {
            Neutral();
            inp.AiSetDirection(0f, false);
            return;
        }

        // ???????????????
        if (Time.time >= holdUntil) { curH = 0f; curDown = false; }
        inp.AiSetDirection(curH, curDown);

        if (Time.time < nextThink) return;
        nextThink = Time.time + Random.Range(thinkMin, thinkMax);
        Think();
    }

    // ===== ?? =====
    void Think()
    {
        float dz = target.position.z - transform.position.z;
        float dist = Mathf.Abs(dz);
        float fwd = Mathf.Sign(dz) * movement.inputToWorld;     // ?????????????????

        // ????????? / ??? / ??????????
        if (combat != null && !combat.CanAct) { Neutral(); return; }

        // ???????
        if (retreatPending)
        {
            retreatPending = false;
            Hold(-fwd, false, Random.Range(0.2f, 0.4f));
            Log("??");
            return;
        }

        // ???????????????????????
        if (targetCombat != null && targetCombat.IsKnockedDown)
        {
            if (dist > attackRange) Hold(fwd, false, 0.2f); else Neutral();
            return;
        }

        if (dist > attackRange)
        {
            if (Random.value < jumpInChance) { Hold(fwd, false, 0.4f); inp.AiJump(); Log("???"); }
            else Hold(fwd, false, Random.Range(0.2f, 0.5f));
            return;
        }

        if (dist < tooClose && Random.value < 0.35f)
        {
            Hold(-fwd, false, Random.Range(0.15f, 0.3f));
            Log("?????");
            return;
        }

        if (Random.value < aggression) Attack(fwd);
        else if (Random.value < 0.5f) Hold(-fwd, false, Random.Range(0.1f, 0.3f));   // ??????
        else Neutral();
    }

    void Attack(float fwd)
    {
        // ????Fever ?????Fever ??????????????
        bool inFever = FeverController.Armored(stats);
        int gained = stats != null ? stats.GainedCount : 0;
        if ((inFever || gained > 0) && Random.value < colorSkillChance)
        {
            int maxColors = inFever ? 3 : Mathf.Min(3, gained);
            int n = Random.Range(1, maxColors + 1);
            // ? = 1 ??? = 2 ??? = 3 ?
            if (n == 1) PressWithDir(FighterInput.Btn.Color, fwd, false);
            else if (n == 2) PressWithDir(FighterInput.Btn.Color, 0f, true);
            else PressWithDir(FighterInput.Btn.Color, -fwd, false);
            Log($"??? {n} ?");
            AfterAttack();
            return;
        }

        var btn = Random.value < 0.5f ? FighterInput.Btn.Punch : FighterInput.Btn.Kick;
        float r = Random.value;
        if (r < lowAttackChance) { PressWithDir(btn, 0f, true); Log($"? + {btn}"); }
        else if (r < lowAttackChance + backAttackChance) { PressWithDir(btn, -fwd, false); Log($"? + {btn}"); }
        else { PressWithDir(btn, 0f, false); Log($"?? {btn}"); }
        AfterAttack();
    }

    void AfterAttack()
    {
        if (Random.value < retreatAfterAttack) retreatPending = true;
    }

    // ?????????????????????????????
    void PressWithDir(FighterInput.Btn b, float h, bool down)
    {
        Hold(h, down, 0.12f);
        inp.AiSetDirection(h, down);
        inp.AiPress(b);
    }

    void Hold(float h, bool down, float seconds)
    {
        curH = h; curDown = down;
        holdUntil = Time.time + seconds;
        inp.AiSetDirection(h, down);
    }

    void Neutral()
    {
        curH = 0f; curDown = false; holdUntil = 0f;
    }

    void Log(string s) { if (debugLog) Debug.Log($"[AI] {name}?{s}", this); }

    // ===== ????????????????=====
    [ContextMenu("?????")]
    void PresetEasy() { thinkMin = 0.4f; thinkMax = 0.8f; aggression = 0.35f; colorSkillChance = 0.15f; retreatAfterAttack = 0.4f; }

    [ContextMenu("?????")]
    void PresetNormal() { thinkMin = 0.15f; thinkMax = 0.4f; aggression = 0.6f; colorSkillChance = 0.3f; retreatAfterAttack = 0.3f; }

    [ContextMenu("?????")]
    void PresetHard() { thinkMin = 0.06f; thinkMax = 0.18f; aggression = 0.85f; colorSkillChance = 0.45f; retreatAfterAttack = 0.2f; }
}