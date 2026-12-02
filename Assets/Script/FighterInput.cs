using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 每個角色一個：統一讀取「鍵盤 + 手柄」。其他腳本只問這個，不直接讀 Input
// AI 控制時（aiControlled 打勾），改讀 FighterAI 送進來的虛擬按鍵，鍵盤和手柄都不會影響這個角色
[DefaultExecutionOrder(-100)]
public class FighterInput : MonoBehaviour
{
    public enum PadButton { None, South, West, North, East, LeftShoulder, RightShoulder, LeftTrigger, RightTrigger }

    // 有「按住」與「緩衝」判斷的攻擊按鍵。之後新增按鍵：加在這裡，再到 Update 補上讀取
    public enum Btn { Punch, Kick, Color }
    const int BtnCount = 3;

    [Header("AI")]
    [Tooltip("打勾：這個角色由 FighterAI 控制，不讀鍵盤和手柄")]
    public bool aiControlled = false;

    [Header("手柄")]
    [Tooltip("這個角色用第幾支手柄：1 = 第一支，2 = 第二支，0 = 不使用手柄")]
    [Range(0, 2)] public int gamepadNumber = 1;
    [Range(0.1f, 0.9f)] public float stickDeadzone = 0.4f;   // 搖桿太敏感（亂跳、亂蹲）就調大
    public bool stickUpJumps = true;                         // 搖桿 / 十字鍵往上 = 跳
    public PadButton padPunch = PadButton.West;              // Xbox X / PS □
    public PadButton padKick = PadButton.South;              // Xbox A / PS ✕
    public PadButton padColor = PadButton.East;              // Xbox B / PS ○（色彩攻擊）
    public PadButton padMash = PadButton.South;              // 吸色 QTE 狂按
    public PadButton padJump = PadButton.None;               // 想用按鈕跳就選一個

    [Header("鍵盤")]
    public bool useKeyboard = true;
    public KeyCode leftKey = KeyCode.A;
    public KeyCode leftKeyAlt = KeyCode.LeftArrow;
    public KeyCode rightKey = KeyCode.D;
    public KeyCode rightKeyAlt = KeyCode.RightArrow;
    public KeyCode downKey = KeyCode.S;
    public KeyCode downKeyAlt = KeyCode.DownArrow;
    public KeyCode jumpKey = KeyCode.Space;
    public KeyCode punchKey = KeyCode.J;
    public KeyCode kickKey = KeyCode.K;
    public KeyCode colorKey = KeyCode.U;
    public KeyCode mashKey = KeyCode.Space;                  // P2 想用別的鍵（例如 Return）在這裡改

    [Header("Debug")]
    public bool debugLog = true;

    public float Horizontal { get; private set; }            // -1 / 0 / 1，手感跟 GetAxisRaw 一樣
    public bool DownHeld { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool PunchPressed { get; private set; }
    public bool KickPressed { get; private set; }
    public bool ColorPressed { get; private set; }
    public bool MashPressed { get; private set; }
    public bool LeftTapped { get; private set; }             // 剛按下「往左」的那一幀（雙擊奔跑用）
    public bool RightTapped { get; private set; }

    // 方向「剛換了」：剛按下往下，或水平方向剛換成另一個方向（放開回到中立不算）
    public bool DirectionChanged { get; private set; }

    private bool prevLeft, prevRight, prevUp, prevDown;
    private float prevHorizontal;
    private readonly bool[] held = new bool[BtnCount];
    private readonly float[] lastPress = { -999f, -999f, -999f };

    // ---- AI 虛擬按鍵（FighterAI 每幀填，這裡讀完就清掉「按下」）----
    private float aiH;
    private bool aiDown, aiJump, aiMash;
    private readonly bool[] aiPress = new bool[BtnCount];
    private readonly bool[] aiHeld = new bool[BtnCount];

    public void AiSetDirection(float h, bool down) { aiH = h; aiDown = down; }
    public void AiPress(Btn b) => aiPress[(int)b] = true;
    public void AiHold(Btn b, bool isHeld) => aiHeld[(int)b] = isHeld;
    public void AiJump() => aiJump = true;
    public void AiMash() => aiMash = true;

    // 這個按鍵現在是不是被按住
    public bool Held(Btn b) => held[(int)b];

    // 這個按鍵在最近 window 秒內有沒有被按下過（還沒被用掉）。包含這一幀剛按下的
    public bool Buffered(Btn b, float window) => Time.time - lastPress[(int)b] <= window;

    // 招式已經用掉這次按鍵，不要重複觸發
    public void Consume(Btn b) => lastPress[(int)b] = -999f;

    public void ClearBuffers()
    {
        for (int i = 0; i < BtnCount; i++) lastPress[i] = -999f;
    }

    void Start()
    {
        if (aiControlled)
        {
            if (debugLog) Debug.Log($"[Input] {name}：由 AI 控制", this);
            return;
        }
#if ENABLE_INPUT_SYSTEM
        if (!debugLog) return;
        var p = GetPad();
        Debug.Log($"[Input] {name}：偵測到 {Gamepad.all.Count} 支手柄；這個角色用第 {gamepadNumber} 支" +
                  (p != null ? $"（已連線：{p.displayName}）" : "（未連線）"), this);
#else
        Debug.LogWarning("[Input] Input System 沒有啟用，手柄不能用。請到 Project Settings → Player → Active Input Handling 選 Both", this);
#endif
    }

    void Update()
    {
        bool left = false, right = false, down = false;
        bool jump = false, punch = false, kick = false, color = false, mash = false;
        bool punchHeld = false, kickHeld = false, colorHeld = false;

        if (aiControlled)
        {
            left = aiH < -0.5f;
            right = aiH > 0.5f;
            down = aiDown;
            jump = aiJump;
            mash = aiMash;
            punch = aiPress[(int)Btn.Punch];
            kick = aiPress[(int)Btn.Kick];
            color = aiPress[(int)Btn.Color];
            punchHeld = punch || aiHeld[(int)Btn.Punch];
            kickHeld = kick || aiHeld[(int)Btn.Kick];
            colorHeld = color || aiHeld[(int)Btn.Color];

            aiJump = aiMash = false;                         // 「按下」只算一幀
            for (int i = 0; i < BtnCount; i++) aiPress[i] = false;
        }
        else
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (useKeyboard)
            {
                left = Input.GetKey(leftKey) || Input.GetKey(leftKeyAlt);
                right = Input.GetKey(rightKey) || Input.GetKey(rightKeyAlt);
                down = Input.GetKey(downKey) || Input.GetKey(downKeyAlt);
                jump = Input.GetKeyDown(jumpKey);
                punch = Input.GetKeyDown(punchKey);
                kick = Input.GetKeyDown(kickKey);
                color = Input.GetKeyDown(colorKey);
                mash = Input.GetKeyDown(mashKey);
                punchHeld = Input.GetKey(punchKey);
                kickHeld = Input.GetKey(kickKey);
                colorHeld = Input.GetKey(colorKey);
            }
#endif

#if ENABLE_INPUT_SYSTEM
            bool upNow = false;
            var pad = GetPad();
            if (pad != null)
            {
                Vector2 s = pad.leftStick.ReadValue();
                Vector2 d = pad.dpad.ReadValue();
                float x = Mathf.Abs(d.x) > 0.5f ? d.x : s.x;     // 十字鍵優先，沒按十字鍵就用搖桿
                float y = Mathf.Abs(d.y) > 0.5f ? d.y : s.y;

                if (x < -stickDeadzone) left = true;
                if (x > stickDeadzone) right = true;
                if (y < -stickDeadzone) down = true;
                upNow = y > stickDeadzone;
                if (stickUpJumps && upNow && !prevUp) jump = true;

                jump |= Pressed(pad, padJump);
                punch |= Pressed(pad, padPunch);
                kick |= Pressed(pad, padKick);
                color |= Pressed(pad, padColor);
                mash |= Pressed(pad, padMash);

                punchHeld |= HeldDown(pad, padPunch);
                kickHeld |= HeldDown(pad, padKick);
                colorHeld |= HeldDown(pad, padColor);
            }
            prevUp = upNow;
#endif
        }

        float h = (right && !left) ? 1f : (left && !right) ? -1f : 0f;
        DirectionChanged = (down && !prevDown) || (h != 0f && h != prevHorizontal);
        prevDown = down;
        prevHorizontal = h;

        Horizontal = h;
        LeftTapped = left && !prevLeft;
        RightTapped = right && !prevRight;
        prevLeft = left;
        prevRight = right;

        DownHeld = down;
        JumpPressed = jump;
        PunchPressed = punch;
        KickPressed = kick;
        ColorPressed = color;
        MashPressed = mash;

        // 緩衝與按住
        float now = Time.time;
        if (punch) lastPress[(int)Btn.Punch] = now;
        if (kick) lastPress[(int)Btn.Kick] = now;
        if (color) lastPress[(int)Btn.Color] = now;
        held[(int)Btn.Punch] = punchHeld;
        held[(int)Btn.Kick] = kickHeld;
        held[(int)Btn.Color] = colorHeld;
    }

#if ENABLE_INPUT_SYSTEM
    Gamepad GetPad()
    {
        if (gamepadNumber <= 0) return null;
        var all = Gamepad.all;
        int i = gamepadNumber - 1;
        return i < all.Count ? all[i] : null;
    }

    static bool Pressed(Gamepad g, PadButton b)
    {
        switch (b)
        {
            case PadButton.South: return g.buttonSouth.wasPressedThisFrame;
            case PadButton.West: return g.buttonWest.wasPressedThisFrame;
            case PadButton.North: return g.buttonNorth.wasPressedThisFrame;
            case PadButton.East: return g.buttonEast.wasPressedThisFrame;
            case PadButton.LeftShoulder: return g.leftShoulder.wasPressedThisFrame;
            case PadButton.RightShoulder: return g.rightShoulder.wasPressedThisFrame;
            case PadButton.LeftTrigger: return g.leftTrigger.wasPressedThisFrame;
            case PadButton.RightTrigger: return g.rightTrigger.wasPressedThisFrame;
            default: return false;
        }
    }

    static bool HeldDown(Gamepad g, PadButton b)
    {
        switch (b)
        {
            case PadButton.South: return g.buttonSouth.isPressed;
            case PadButton.West: return g.buttonWest.isPressed;
            case PadButton.North: return g.buttonNorth.isPressed;
            case PadButton.East: return g.buttonEast.isPressed;
            case PadButton.LeftShoulder: return g.leftShoulder.isPressed;
            case PadButton.RightShoulder: return g.rightShoulder.isPressed;
            case PadButton.LeftTrigger: return g.leftTrigger.isPressed;
            case PadButton.RightTrigger: return g.rightTrigger.isPressed;
            default: return false;
        }
    }
#endif
}