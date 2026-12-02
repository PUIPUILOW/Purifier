using UnityEngine;

[RequireComponent(typeof(CapsuleCollider))]
public class PlayerMovement : MonoBehaviour
{
    public float walkSpeed = 4f;
    public float runSpeed = 8f;
    [Tooltip("玩家操作要勾。AI 控制的對手不用勾（有 FighterAI 就會自動能動）")]
    public bool useInput = true;

    [Header("Direction")]
    public int inputToWorld = 1;      // 按「右」往世界 +Z 走就是 1；反了就填 -1

    [Header("Jump")]
    public float jumpSpeed = 14f;
    public float gravityScale = 4f;

    [Header("Ground Check")]
    public LayerMask groundLayer;
    public float groundCheckMargin = 0.1f;

    [Header("Double Tap Run")]
    public float doubleTapThreshold = 0.3f;

    [Header("Recoil")]
    public float recoilDecay = 30f;   // 後座力每秒衰減多少速度

    private Animator animator;
    private Rigidbody rb;
    private CapsuleCollider col;
    private PlayerCombat combat;
    private FighterInput inp;

    private bool isGrounded;
    private bool isRunning;
    private float lastTapTime = -10f;
    private int lastTapDir;

    private float moveInput;
    private float targetSpeed;
    private float recoilZ;

    public bool IsGrounded => isGrounded;

    void Start()
    {
        combat = GetComponent<PlayerCombat>();
        animator = GetComponentInChildren<Animator>();
        col = GetComponent<CapsuleCollider>();
        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

        inp = GetComponent<FighterInput>();
        if (inp == null) inp = gameObject.AddComponent<FighterInput>();

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX;
    }

    // 直接設定（不是累加），連射不會越疊越快
    public void AddRecoil(float speedZ) { recoilZ = speedZ; }

    void OnDisable()
    {
        // 被擊飛時 Knockdown 會關掉這個元件：清掉殘留的移動，恢復時不會突然衝出去
        moveInput = 0f;
        recoilZ = 0f;
        isRunning = false;
    }

    void Update()
    {
        // 落地偵測
        float dist = col.bounds.extents.y + groundCheckMargin;
        bool hitGround = Physics.Raycast(col.bounds.center, Vector3.down, dist, groundLayer);
        isGrounded = hitGround && rb.linearVelocity.y <= 0.1f;
        animator.SetBool("IsGrounded", isGrounded);

        bool driven = useInput || (inp != null && inp.aiControlled);   // 玩家操作，或 AI 操作
        bool canAct = (combat == null || combat.CanAct) && driven;
        float move = canAct ? inp.Horizontal : 0f;
        int facing = combat != null ? combat.Facing : 1;

        // 雙擊奔跑：只有往面向的方向連按兩下才會奔跑
        int tapDir = 0;
        if (canAct)
        {
            if (inp.RightTapped) tapDir = 1;
            if (inp.LeftTapped) tapDir = -1;
        }

        if (tapDir != 0)
        {
            bool isForward = (tapDir * inputToWorld) == facing;
            if (isForward && tapDir == lastTapDir && Time.time - lastTapTime < doubleTapThreshold)
                isRunning = true;
            lastTapDir = tapDir;
            lastTapTime = Time.time;
        }

        // 放開、按反方向、或不是往前走，就取消奔跑
        bool movingForward = move != 0 && ((int)Mathf.Sign(move) * inputToWorld) == facing;
        if (move == 0 || (isRunning && ((int)Mathf.Sign(move) != lastTapDir || !movingForward)))
            isRunning = false;

        // 這裡只記錄數值，真正的位移在 FixedUpdate
        moveInput = move * inputToWorld;
        targetSpeed = isRunning ? runSpeed : walkSpeed;

        // 往面向方向走為正，後退為負，Blend Tree 才能分前進 / 後退
        animator.SetFloat("Speed", move * inputToWorld * facing);
        animator.SetBool("IsRunning", isRunning);

        // 跳躍：只有在地面上才能跳
        if (inp.JumpPressed && isGrounded && canAct)
        {
            animator.SetTrigger("JumpTrigger");
            rb.linearVelocity = new Vector3(0f, jumpSpeed, rb.linearVelocity.z);
        }
    }

    void FixedUpdate()
    {
        Vector3 v = rb.linearVelocity;
        v.x = 0f;
        v.z = moveInput * targetSpeed + recoilZ;
        rb.linearVelocity = v;

        recoilZ = Mathf.MoveTowards(recoilZ, 0f, recoilDecay * Time.fixedDeltaTime);

        rb.AddForce(Physics.gravity * (gravityScale - 1f), ForceMode.Acceleration);
    }
}