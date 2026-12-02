using System.Collections.Generic;
using UnityEngine;

// 擊飛 / 倒地 / 起身。掛在角色根物件（跟 PlayerMovement、PlayerCombat、Rigidbody 同一個物件）。
// 流程：Launch() 被打飛 → 空中（自訂重力）→ 落地倒地 → 躺 downTime 秒 → 起身 getUpTime 秒 → 恢復操作
// 擊飛期間會暫停 PlayerMovement，避免它每一幀改掉速度。
[RequireComponent(typeof(Rigidbody))]
public class Knockdown : MonoBehaviour
{
    public enum State { None, Air, Down, GettingUp }

    [Header("空中")]
    [Tooltip("擊飛時的重力（比 Unity 預設的 9.8 大，飛起來比較有格鬥遊戲的「重量感」）")]
    public float gravity = 28f;
    [Tooltip("水平速度每秒衰減多少（越大越快停下來）")]
    public float airDrag = 2f;
    [Tooltip("剛飛起來這段時間內不判定落地，避免一出手就判定著地")]
    public float minAirTime = 0.15f;
    [Tooltip("保險：在空中超過這麼久，就強制落地（避免卡在空中）")]
    public float maxAirTime = 1.2f;

    [Header("空中追打")]
    [Tooltip("在空中被一般攻擊打到時，往後 / 往上彈的速度")]
    public Vector2 airHitVelocity = new Vector2(2f, 5f);
    [Tooltip("在空中再被擊飛技打到時，往上速度的倍率（越來越難一直浮空）")]
    public float juggleScale = 0.7f;

    [Header("倒地")]
    [Tooltip("躺在地上的秒數")]
    public float downTime = 0.6f;
    [Tooltip("起身動畫的長度（秒），跟 GetUp clip 一樣長")]
    public float getUpTime = 0.6f;
    [Tooltip("躺著和起身時不會被打")]
    public bool invincibleWhileDown = true;

    [Header("Animator 參數名稱")]
    public string launchTrigger = "LaunchTrigger";
    public string airborneBool = "Airborne";
    public string landTrigger = "LandTrigger";
    public string getUpTrigger = "GetUpTrigger";

    [Header("Debug")]
    public bool debugLog = true;

    public State Current { get; private set; }
    public bool Busy => Current != State.None;
    public bool Invincible => invincibleWhileDown && (Current == State.Down || Current == State.GettingUp);

    private Rigidbody rb;
    private Animator anim;
    private PlayerMovement movement;
    private PlayerCombat combat;
    private readonly HashSet<string> animParams = new HashSet<string>();

    private float groundY, stateTime;
    private Vector3 vel;
    private bool savedUseGravity;
    private int juggleCount;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        anim = GetComponentInChildren<Animator>();
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (var p in anim.parameters) animParams.Add(p.name);
    }

    // ===== 對外 =====

    // velocity.x = 往後飛的速度，velocity.y = 往上飛的速度；dirZ = 往世界 Z 的哪一邊飛（+1 / -1）
    public void Launch(Vector2 velocity, float dirZ)
    {
        if (Current == State.None)
        {
            groundY = transform.position.y;          // 舞台是平的：記下起飛時的高度當地面
            savedUseGravity = rb.useGravity;
            juggleCount = 0;
        }
        else if (Current == State.Air)
        {
            juggleCount++;
            velocity.y *= Mathf.Pow(juggleScale, juggleCount);
        }
        else return;                                  // 倒地 / 起身中不處理

        if (movement != null) movement.enabled = false;
        rb.useGravity = false;

        vel = new Vector3(0f, velocity.y, velocity.x * Mathf.Sign(dirZ));
        Current = State.Air;
        stateTime = 0f;

        SetBool(airborneBool, true);
        SetTrigger(launchTrigger);
        if (debugLog) Debug.Log($"[Knock] {name} 擊飛 vel={vel}（第 {juggleCount + 1} 次浮空）", this);
    }

    // 空中被一般攻擊打到
    public void AirHit(float dirZ) => Launch(airHitVelocity, dirZ);

    // 演出開始時強制恢復（例如進入吸收演出）
    public void ForceRecover()
    {
        if (Current == State.None) return;
        if (Current == State.Air) SnapToGround();
        Recover();
    }

    // ===== 內部 =====

    void FixedUpdate()
    {
        if (Current != State.Air) return;

        float dt = Time.fixedDeltaTime;
        stateTime += dt;
        vel.y -= gravity * dt;
        vel.z = Mathf.MoveTowards(vel.z, 0f, airDrag * dt);
        SetVelocity(vel);

        if (stateTime > minAirTime && vel.y <= 0f && rb.position.y <= groundY)
            Land();
        else if (stateTime >= maxAirTime)
        {
            if (debugLog) Debug.LogWarning($"[Knock] {name} 在空中超過 {maxAirTime}s，強制落地（高度 {rb.position.y - groundY:F2}m）", this);
            Land();
        }
    }

    void Update()
    {
        if (Current == State.Down)
        {
            stateTime += Time.deltaTime;
            if (stateTime >= downTime)
            {
                Current = State.GettingUp;
                stateTime = 0f;
                SetTrigger(getUpTrigger);
            }
        }
        else if (Current == State.GettingUp)
        {
            stateTime += Time.deltaTime;
            if (stateTime >= getUpTime) Recover();
        }
    }

    void Land()
    {
        float airTime = stateTime;
        SnapToGround();
        Current = State.Down;
        stateTime = 0f;
        SetBool(airborneBool, false);
        SetTrigger(landTrigger);
        if (debugLog) Debug.Log($"[Knock] {name} 落地倒地（空中 {airTime:F2}s）", this);
    }

    void SnapToGround()
    {
        var p = rb.position; p.y = groundY; rb.position = p;
        vel = Vector3.zero;
        SetVelocity(Vector3.zero);
    }

    void Recover()
    {
        Current = State.None;
        rb.useGravity = savedUseGravity;
        SetBool(airborneBool, false);
        if (movement != null) movement.enabled = true;
        if (combat != null) combat.OnHitEnd();        // 解除硬直，可以再行動
        if (debugLog) Debug.Log($"[Knock] {name} 起身完成", this);
    }

    void SetVelocity(Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    void SetTrigger(string p) { if (anim != null && animParams.Contains(p)) anim.SetTrigger(p); }
    void SetBool(string p, bool v) { if (anim != null && animParams.Contains(p)) anim.SetBool(p, v); }
}