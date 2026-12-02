using Unity.Cinemachine;
using UnityEngine;

// 對外介面維持不變，內部改由 Cinemachine 驅動。
// 這個腳本不再自己移動鏡頭，鏡頭由 Cinemachine Brain 控制。
public class FightCamera : MonoBehaviour
{
    public static FightCamera Instance;

    [Header("References")]
    public CinemachineCamera gameplayCam;       // 戰鬥鏡頭（Target Group + Group Framing）
    public CinemachineBrain brain;              // Main Camera 上的 Brain，留空會自動抓
    public CinemachineImpulseSource impulse;    // 震動來源，留空會自動抓

    [Header("Priority")]
    public int gameplayPriority = 10;
    public int shotPriority = 30;

    [Header("Blend")]
    public CinemachineBlendDefinition.Styles blendStyle = CinemachineBlendDefinition.Styles.EaseInOut;
    public bool ignoreTimeScale = true;         // hit-stop 凍結遊戲時，鏡頭仍能運作

    [Header("Shake")]
    public Vector3 shakeDirection = new Vector3(1f, 0f, 0f);   // 晃動方向；如果不是左右，改成 (0,0,1) 試試
    public float shakeScale = 5f;

    [Header("Lens")]
    public bool overrideClipPlanes = true;      // 勾起來：所有鏡頭統一用下面的 Near / Far
    public float nearClip = 0.1f;
    public float farClip = 3000f;               // 遠景建築要看得到，至少要比城市範圍大

    [Header("Debug")]
    public bool debugLog = true;

    private CinemachineCamera currentShot;

    void Awake()
    {
        Instance = this;
        if (brain == null) brain = GetComponent<CinemachineBrain>();
        if (impulse == null) impulse = GetComponent<CinemachineImpulseSource>();

        if (brain == null) Debug.LogWarning("[Cam] 找不到 CinemachineBrain！請在 Main Camera 上加 Cinemachine Brain", this);
        else brain.IgnoreTimeScale = ignoreTimeScale;

        if (gameplayCam == null) Debug.LogWarning("[Cam] Gameplay Cam 欄位沒拖", this);
        else
        {
            gameplayCam.Priority = gameplayPriority;
            ApplyClip(gameplayCam);
        }

        // 主相機本身也一起設定（沒有虛擬相機接手時用這組）
        var mainCam = GetComponent<Camera>();
        if (mainCam != null && overrideClipPlanes)
        {
            mainCam.nearClipPlane = nearClip;
            mainCam.farClipPlane = farClip;
        }

        if (impulse == null) Debug.LogWarning("[Cam] 找不到 CinemachineImpulseSource，Shake 不會有效果", this);
    }

    // ===== 對外介面 =====

    // 平滑切到一個機位（機位物件上要有 CinemachineCamera 元件）。blendTime = 0 就是硬切

    // 目前是否正停在某個機位（演出中）
    public static bool IsShotActive => Instance != null && Instance.currentShot != null;

    // 目前的機位是不是這個物件
    public static bool IsCurrent(Transform anchor) =>
        Instance != null && Instance.currentShot != null && Instance.currentShot.transform == anchor;

    public static void ShotTo(Transform anchorTf, float blendTime = 0.5f)
    {
        if (Instance == null) { Debug.LogWarning("[Cam] ShotTo 失敗：場景裡沒有 FightCamera"); return; }
        if (anchorTf == null) { Debug.LogWarning("[Cam] ShotTo 失敗：機位是空的", Instance); return; }

        var cam = anchorTf.GetComponent<CinemachineCamera>();
        if (cam == null)
        {
            Debug.LogWarning($"[Cam] 「{anchorTf.name}」上沒有 Cinemachine Camera 元件（舊的 Camera 元件請移除，改加 Cinemachine Camera）", anchorTf);
            return;
        }
        Instance.Go(cam, blendTime);
    }

    // 放開機位，平滑回到戰鬥鏡頭
    public static void Release(float blendTime = 0.4f)
    {
        if (Instance == null || Instance.currentShot == null) return;
        Instance.SetBlend(blendTime);
        Instance.currentShot.Priority = 0;
        Instance.currentShot = null;
        if (Instance.debugLog) Debug.Log($"[Cam] Release → 回到戰鬥鏡頭 blend={blendTime}", Instance);
    }

    // 命中、出招的瞬間震動。duration 由 Impulse Source 的 Impulse Shape 秒數決定，這個參數只是為了相容舊呼叫
    public static void Shake(float amplitude, float duration)
    {
        if (Instance == null || Instance.impulse == null) return;
        Vector3 dir = Instance.shakeDirection.sqrMagnitude > 0f ? Instance.shakeDirection.normalized : Vector3.right;
        Instance.impulse.GenerateImpulseWithVelocity(dir * amplitude * Instance.shakeScale);
    }

    [System.Obsolete("Cinemachine 版本不再用數字算鏡頭，請改用 ShotTo(機位)")]
    public static void Focus(Transform a, Transform b = null, float distance = 6f, float fov = 30f,
                             float yaw = 0f, float pitch = 0f, float height = 1.3f, float blendTime = 0.4f)
    {
        Debug.LogWarning("[Cam] Focus 已停用，請改用 ShotTo(機位)");
    }

    // ===== 內部 =====

    void Go(CinemachineCamera cam, float blendTime)
    {
        SetBlend(blendTime);
        if (currentShot != null && currentShot != cam) currentShot.Priority = 0;   // 上一個機位退下
        currentShot = cam;
        ApplyClip(cam);                                                            // 機位也用同一組 Near / Far
        cam.Priority = shotPriority;                                               // 優先順序高於戰鬥鏡頭，Brain 就會切過去

        if (debugLog)
            Debug.Log($"[Cam] ShotTo → 「{cam.name}」（屬於 {cam.transform.root.name}） blend={blendTime} 啟用中={cam.isActiveAndEnabled}", cam);
        if (!cam.isActiveAndEnabled)
            Debug.LogWarning($"[Cam] 「{cam.name}」目前是停用的，Brain 不會選它", cam);
    }

    void SetBlend(float blendTime)
    {
        if (brain == null) return;
        brain.DefaultBlend = blendTime <= 0f
            ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
            : new CinemachineBlendDefinition(blendStyle, blendTime);
    }

    // 把虛擬相機的 Near / Far 改成統一的數值（Cinemachine 會用虛擬相機的 Lens 覆蓋 Main Camera）
    void ApplyClip(CinemachineCamera cam)
    {
        if (cam == null || !overrideClipPlanes) return;
        var lens = cam.Lens;
        lens.NearClipPlane = nearClip;
        lens.FarClipPlane = farClip;
        cam.Lens = lens;
        if (debugLog)
            Debug.Log($"[Cam] 「{cam.name}」Clip 設為 Near={nearClip} Far={farClip}", cam);
    }
}