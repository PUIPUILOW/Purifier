using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class FeverHud : MonoBehaviour
{
    public enum RingSource { ExistingMesh, WorldPanel, ScreenPanel }
    public enum RingFollow { Pan, Full, None }

    public FeverController fever;                 // 留空會自動找

    [Header("灰血")]
    public Color grayColor = new Color(0.6f, 0.6f, 0.65f, 1f);

    // ============ 環形影幕：來源 ============
    [Header("環形影幕：來源")]
    public bool showRing = true;
    [Tooltip("把 FeverRing.shader 拖進來。編輯器裡留空也能跑（用名稱找），但打包出去的遊戲一定要拖")]
    public Shader ringShader;
    [Tooltip("Existing Mesh = 用你自己做的環（推薦）。World Panel = 程式生成的帶子。Screen Panel = 程式生成的帶子，貼在畫面上")]
    public RingSource source = RingSource.ExistingMesh;
    [Tooltip("環怎麼跟著鏡頭。Pan = 跟著鏡頭的左右、上下移動（平移），深度固定在角色後面（推薦）。Full = 像貼在鏡頭上，連鏡頭前後、旋轉都跟著。None = 固定在世界裡不動。（Screen Panel 一律貼在鏡頭上）")]
    public RingFollow follow = RingFollow.Pan;

    [Header("來源 = Existing Mesh：用你自己做的環")]
    [Tooltip("把你的環（MeshRenderer）拖進來。開始遊戲時程式會自動隱藏它，Fever 才長出來。位置、旋轉（傾斜）、大小都照你在場景裡擺的")]
    public MeshRenderer existingRing;
    [Tooltip("勾選：Fever 開始時，把環移到兩個角色中間（只移動水平位置）。只在 Follow = Pan 或 None 時有效")]
    public bool alignToFighters = false;
    [Tooltip("字是直的、或貼圖轉了 90 度時勾選")]
    public bool uvSwap = false;
    [Tooltip("字是鏡像時勾選")]
    public bool uvFlipU = false;
    [Tooltip("字是倒的、或召喚方向從上往下時勾選")]
    public bool uvFlipV = false;
    [Tooltip("字帶在環上的位置（環高度的 0 ~ 1，X = 下緣，Y = 上緣）。預設放在中段")]
    public Vector2 textBandV = new Vector2(0.4f, 0.6f);
    [Tooltip("字繞環一圈重複幾次。0 = 自動（依環的大小算，字不會被拉歪）。字太擠就調小，太鬆就調大")]
    public int textRepeat = 0;
    [Tooltip("色彩沿著環變化的次數")]
    public float meshHueRepeat = 2f;
    [Tooltip("上下兩條亮邊的粗細（環高度的比例）")]
    public float lineWidth = 0.012f;

    // ============ 來源 = World Panel / Screen Panel ============
    [Header("來源 = World / Screen Panel：程式生成的傾斜帶子")]
    [Tooltip("World Panel：面板是畫面寬的幾倍。鏡頭移動時，這個值夠大才不會露出面板的邊")]
    public float worldWidthScale = 4f;
    public float worldHeightScale = 2.5f;
    [Tooltip("World Panel：Fever 開始後等幾秒才放置帶子（等大招結束後鏡頭回到戰鬥位置）")]
    public float anchorDelay = 0.3f;
    [Tooltip("傾斜角度（度）：正 = 右邊高，負 = 左邊高")]
    public float tilt = -10f;
    public float bend = 0.25f;
    [Tooltip("帶子中心相對面板中心的位置，單位是『畫面高度』")]
    public Vector2 center = new Vector2(0f, 0.2f);
    [Tooltip("兩端的粗細，單位是畫面高度")]
    public float bandThickness = 0.36f;
    [Range(0.1f, 1f)] public float waistRatio = 0.55f;
    [Range(0.5f, 4f)] public float waistSharpness = 1.6f;
    public float waistSpan = 0.9f;
    [Range(0.2f, 1f)] public float textFill = 0.62f;
    [Tooltip("帶子畫在兩個角色後方多遠（世界單位）。要大於 Combo Popup 的 Behind Distance（預設 1），小於 Stage Dim 的 Back Offset（預設 2）")]
    public float behindDistance = 1.5f;

    // ============ 共用外觀 ============
    [Header("召喚與外觀（三種來源共用）")]
    public float summonTime = 0.7f;
    public float dismissTime = 0.5f;
    [Range(0f, 1f)] public float wallAlpha = 0.28f;      // 環本體的透明度
    [Range(0f, 1f)] public float textAlpha = 0.85f;
    [Range(0f, 4f)] public float glow = 1.5f;            // 大於 1 才會被 Bloom 打亮
    [Range(0f, 1f)] public float pastel = 0.38f;         // 色彩飽和度，越小越淡
    public float hueScale = 0.6f;                        // 面板模式：一個畫面高度內色相變化的幅度
    public float hueSpeed = 0.08f;                       // 色彩流動速度
    [Range(0f, 1f)] public float ownColorTint = 0.2f;    // 混入持有者主色的程度
    [Tooltip("FEVER 字帶貼圖（透明底、白字、左右能接起來，Wrap Mode 設 Repeat）。留空 = 程式生成像素風的 FEVER")]
    public Texture2D textStrip;
    [Tooltip("字流動的速度（每秒移動幾個字帶的寬度），負數 = 反方向")]
    public float scrollSpeed = 0.12f;
    public float warnBelow = 3f;                         // 剩幾秒開始轉紅閃爍

    [Header("舊的暫時計時條（環的亮邊已經取代它，預設關閉）")]
    public bool showTimer = false;
    public Vector2 timerSize = new Vector2(640f, 16f);
    public float timerTop = 70f;
    public Color timerColor = new Color(1f, 0.8f, 0.2f);
    public Color timerWarnColor = new Color(1f, 0.25f, 0.2f);

    class Entry { public FighterHUD hud; public Image gray; }
    private readonly List<Entry> entries = new List<Entry>();
    private GUIStyle style;

    // 環
    private Camera mainCam;
    private GameObject ringGo;
    private bool ownsRingGo;
    private Mesh ringMesh;
    private Material ringMat;
    private Material[] origMats;
    private Texture2D generatedStrip;
    private FighterStats ringOwner, ringTarget;
    private RingSource mode;
    private Bounds cachedBounds;
    private Vector3 cachedPos;
    private Quaternion cachedRot = Quaternion.identity;
    private int autoRepeat = 8;
    private float stripAspect = 4.5f;
    private Vector2 sizeUnits = new Vector2(1.8f, 1f);     // 面板大小，單位 = 一個畫面高度
    private float reveal, lastFill = 1f, startTime;
    private bool ringBuilt, needAnchor;

    // 跟著鏡頭
    private Vector3 baseCamPos;                            // 遊戲開始時的鏡頭（你擺環的時候對應的鏡頭）
    private Quaternion baseCamRot = Quaternion.identity;
    private bool baselineReady;
    private Vector3 followCamPos;                          // 這次環實際使用的鏡頭基準
    private Quaternion followCamRot = Quaternion.identity;
    private Vector3 followBasePos;
    private Quaternion followBaseRot = Quaternion.identity;
    private Vector3 followLocalPos;
    private Quaternion followLocalRot = Quaternion.identity;
    private bool followActive;

    void OnEnable()
    {
        // 在主鏡頭「渲染之前」才把環放到鏡頭的最新位置，這樣鏡頭快速移動時環不會慢一幀
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
    }

    void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam == mainCam) ApplyFollow();
    }

    void Start()
    {
        mainCam = Camera.main;

        if (fever == null) fever = FeverController.Instance;
        if (fever == null) fever = FindFirstObjectByType<FeverController>();
        if (fever != null) fever.OnFeverStart += HandleFeverStart;

        foreach (var hud in FindObjectsByType<FighterHUD>(FindObjectsSortMode.None))
        {
            if (hud.hpFill == null || hud.stats == null) continue;

            // 複製血條當灰血段，放在紅色血量的正下面：紅色縮短之後，露出來的那一段就是灰血
            var clone = Instantiate(hud.hpFill.gameObject, hud.hpFill.transform.parent);
            clone.name = "HpGray";
            var img = clone.GetComponent<Image>();
            img.color = grayColor;
            img.fillAmount = 0f;
            clone.transform.SetSiblingIndex(hud.hpFill.transform.GetSiblingIndex());

            entries.Add(new Entry { hud = hud, gray = img });
        }

        // 你自己做的環：先記下它的位置、旋轉與大小，再藏起來，Fever 開始時才召喚
        if (source == RingSource.ExistingMesh && existingRing != null)
        {
            cachedBounds = existingRing.bounds;
            cachedPos = existingRing.transform.position;
            cachedRot = existingRing.transform.rotation;
            existingRing.gameObject.SetActive(false);
        }

        StartCoroutine(CaptureBaselineLater());
    }

    // 等鏡頭就位（Cinemachine 接手之後）再記下「遊戲開始時的鏡頭」，環就是相對它擺的
    IEnumerator CaptureBaselineLater()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        CaptureCamBaseline();
    }

    void CaptureCamBaseline()
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;
        baseCamPos = mainCam.transform.position;
        baseCamRot = mainCam.transform.rotation;
        baselineReady = true;
    }

    void OnDestroy()
    {
        if (fever != null) fever.OnFeverStart -= HandleFeverStart;
        RestoreRingMaterials();
        if (ringMat) Destroy(ringMat);
        if (ringMesh) Destroy(ringMesh);
        if (generatedStrip) Destroy(generatedStrip);
        if (ringGo && ownsRingGo) Destroy(ringGo);
    }

    // 在 FighterHUD 更新之後才套用，所以不會被它蓋掉
    void LateUpdate()
    {
        foreach (var e in entries)
        {
            var s = e.hud.stats;
            if (s == null) continue;

            int gray = (fever != null && fever.IsActive && s == fever.Owner) ? fever.GrayHp : 0;
            float max = Mathf.Max(1, s.maxHp);
            e.hud.hpFill.fillAmount = Mathf.Max(0, s.CurrentHp - gray) / max;   // 紅色：扣掉灰血之後的真正安全血量
            e.gray.fillAmount = gray > 0 ? s.CurrentHp / max : 0f;              // 灰色：到目前血量為止
        }

        UpdateRing();
    }

    // ===================== 跟著鏡頭 =====================

    // 鏡頭相對基準的「平移量」：只留左右、上下，去掉前後（所以環的深度不變，永遠在角色後面）
    Vector3 PanDelta()
    {
        if (mainCam == null) return Vector3.zero;
        Vector3 d = mainCam.transform.position - followCamPos;
        Vector3 f = followCamRot * Vector3.forward;
        return d - Vector3.Dot(d, f) * f;
    }

    void SetupFollowLocal()
    {
        Quaternion inv = Quaternion.Inverse(followCamRot);
        followLocalPos = inv * (followBasePos - followCamPos);
        followLocalRot = inv * followBaseRot;
    }

    void ApplyFollow()
    {
        if (!followActive || ringGo == null || !ringGo.activeSelf) return;
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        var t = ringGo.transform;
        switch (follow)
        {
            case RingFollow.Pan:
                t.SetPositionAndRotation(followBasePos + PanDelta(), followBaseRot);
                break;
            case RingFollow.Full:
                var ct = mainCam.transform;
                t.SetPositionAndRotation(ct.position + ct.rotation * followLocalPos, ct.rotation * followLocalRot);
                break;
            default:
                t.SetPositionAndRotation(followBasePos, followBaseRot);
                break;
        }
    }

    // ===================== 環形影幕 =====================

    void HandleFeverStart(FighterStats owner, FighterStats target)
    {
        if (!showRing || owner == null) return;

        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null)
        {
            Debug.LogWarning("[FeverHud] 找不到主鏡頭（Tag 要是 MainCamera），環不會顯示", this);
            return;
        }

        mode = source;
        if (mode == RingSource.ExistingMesh && existingRing == null)
        {
            Debug.LogWarning("[FeverHud] Source 是 Existing Mesh，但 Existing Ring 欄位是空的，這次改用程式生成的帶子（World Panel）", this);
            mode = RingSource.WorldPanel;
        }

        if (ringMat == null)
        {
            var sh = ringShader != null ? ringShader : Shader.Find("Fever/RingScreen");
            if (sh == null)
            {
                Debug.LogWarning("[FeverHud] 找不到 Fever/RingScreen shader：請確認 FeverRing.shader 已放進專案、沒有編譯錯誤，並拖到 Fever Hud 的 Ring Shader 欄位", this);
                return;
            }
            ringMat = new Material(sh) { name = "FeverRing(runtime)" };
            ringMat.renderQueue = 3000;      // 一般透明：和連擊字、暗化的牆依距離排序（越遠越先畫）
        }

        ringOwner = owner;
        ringTarget = target;
        startTime = Time.unscaledTime;
        followActive = false;

        // 字帶：自己指定的貼圖，或程式生成的 FEVER
        Texture2D strip = textStrip;
        if (strip == null)
        {
            if (generatedStrip == null) generatedStrip = BuildStrip();
            strip = generatedStrip;
        }
        stripAspect = strip.width / (float)strip.height;
        ringMat.SetTexture("_TextTex", strip);
        ringMat.SetFloat("_TextAspect", stripAspect);
        ringMat.SetColor("_Tint", ElementColorUtil.ToColor(owner.ownColor));

        if (mode == RingSource.ExistingMesh)
        {
            if (cachedBounds.size.sqrMagnitude < 1e-6f)
                Debug.LogWarning("[FeverHud] 讀不到環的大小：請讓環物件在遊戲開始時保持啟用（程式會自動把它隱藏）", this);

            ringGo = existingRing.gameObject;
            ownsRingGo = false;

            // 暫時換上 Fever 的材質，結束時還原
            if (origMats == null) origMats = existingRing.sharedMaterials;
            var arr = new Material[Mathf.Max(1, origMats.Length)];
            for (int i = 0; i < arr.Length; i++) arr[i] = ringMat;
            existingRing.sharedMaterials = arr;

            // 跟隨的基準：環「本來」擺的位置，對應「遊戲開始時」的鏡頭。
            // 之後鏡頭平移了多少，環就跟著平移多少，所以 Fever 開始時環就已經在正確的位置
            if (!baselineReady) CaptureCamBaseline();
            followCamPos = baseCamPos;
            followCamRot = baseCamRot;

            Vector3 basePos = cachedPos;
            if (alignToFighters)
            {
                Vector3 a = owner.transform.position;
                Vector3 b = target != null ? target.transform.position : a;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 now = cachedBounds.center + (follow == RingFollow.Pan ? PanDelta() : Vector3.zero);
                basePos += new Vector3(mid.x - now.x, 0f, mid.z - now.z);
            }
            followBasePos = basePos;
            followBaseRot = cachedRot;
            SetupFollowLocal();
            followActive = true;

            // 自動算字要重複幾次：環的長度 ÷ (字帶高度 × 字帶寬高比)
            float L = Mathf.Max(cachedBounds.size.x, cachedBounds.size.z);
            float s = Mathf.Min(cachedBounds.size.x, cachedBounds.size.z);
            float arcLen = Mathf.Sqrt(L * L + 5.333f * s * s);
            float bandH = Mathf.Max(0.05f, (textBandV.y - textBandV.x) * Mathf.Max(0.1f, cachedBounds.size.y));
            autoRepeat = Mathf.Max(1, Mathf.RoundToInt(arcLen / (bandH * stripAspect)));

            reveal = 0f;
            needAnchor = false;
            ringGo.SetActive(true);
            ApplyFollow();
        }
        else
        {
            if (ringGo == null || !ownsRingGo)
            {
                ringGo = new GameObject("FeverBand");
                ownsRingGo = true;
                var mf = ringGo.AddComponent<MeshFilter>();
                ringMesh = BuildQuadMesh();
                mf.sharedMesh = ringMesh;
                var mr = ringGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterial = ringMat;
            }

            if (mode == RingSource.ScreenPanel)
            {
                ringGo.transform.SetParent(mainCam.transform, false);     // 貼在鏡頭前，永遠固定在畫面上
                if (!ringGo.activeSelf) reveal = 0f;
                ringGo.SetActive(true);
                needAnchor = false;
            }
            else
            {
                ringGo.transform.SetParent(null);
                ringGo.SetActive(false);                                  // 等鏡頭穩定後，才放置
                reveal = 0f;
                needAnchor = true;
            }
        }
        ringBuilt = true;
    }

    void UpdateRing()
    {
        if (!ringBuilt || ringMat == null || ringGo == null) return;

        bool active = fever != null && fever.IsActive;

        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        // World Panel：Fever 開始後，等大招結束、鏡頭回到戰鬥位置，才把面板放到角色後面
        if (mode == RingSource.WorldPanel && needAnchor)
        {
            if (!active) { needAnchor = false; return; }              // 還沒等到就結束了
            if (Time.unscaledTime - startTime < anchorDelay) return;
            PlaceWorldPanel();
            needAnchor = false;
            ringGo.SetActive(true);
            reveal = 0f;
        }

        if (!ringGo.activeSelf) return;

        float goal = active ? 1f : 0f;
        float speed = 1f / Mathf.Max(0.01f, active ? summonTime : dismissTime);
        reveal = Mathf.MoveTowards(reveal, goal, speed * Time.unscaledDeltaTime);

        if (!active && reveal <= 0.001f)
        {
            HideRing();
            return;
        }

        if (mode == RingSource.ScreenPanel) PlaceScreenPanel();
        else ApplyFollow();

        if (active) lastFill = Mathf.Clamp01(fever.TimeLeft / Mathf.Max(0.01f, fever.Duration));
        float warn = (active && fever.TimeLeft <= warnBelow) ? 1f : 0f;
        float eased = 1f - Mathf.Pow(1f - reveal, 3f);

        // 共用：每一幀都套用，在 Inspector 調整馬上看得到
        ringMat.SetFloat("_Reveal", eased);
        ringMat.SetFloat("_Fill", lastFill);
        ringMat.SetFloat("_Warn", warn);
        ringMat.SetFloat("_Scroll", scrollSpeed);
        ringMat.SetFloat("_Alpha", wallAlpha);
        ringMat.SetFloat("_TextAlpha", textAlpha);
        ringMat.SetFloat("_Glow", glow);
        ringMat.SetFloat("_Sat", pastel);
        ringMat.SetFloat("_HueSpeed", hueSpeed);
        ringMat.SetFloat("_TintAmount", ownColorTint);

        if (mode == RingSource.ExistingMesh)
        {
            ringMat.SetFloat("_MeshMode", 1f);
            ringMat.SetFloat("_UVSwap", uvSwap ? 1f : 0f);
            ringMat.SetFloat("_FlipU", uvFlipU ? 1f : 0f);
            ringMat.SetFloat("_FlipV", uvFlipV ? 1f : 0f);
            ringMat.SetFloat("_TextRepeat", textRepeat > 0 ? textRepeat : autoRepeat);
            ringMat.SetFloat("_BandBottom", textBandV.x);
            ringMat.SetFloat("_BandTop", textBandV.y);
            ringMat.SetFloat("_LineWidth", lineWidth);
            ringMat.SetFloat("_HueScale", meshHueRepeat);
        }
        else
        {
            ringMat.SetFloat("_MeshMode", 0f);
            ringMat.SetFloat("_Aspect", mainCam.aspect);
            ringMat.SetVector("_Size", new Vector4(sizeUnits.x, sizeUnits.y, 0f, 0f));
            ringMat.SetFloat("_Tilt", tilt);
            ringMat.SetFloat("_Bend", bend);
            ringMat.SetFloat("_CenterX", center.x);
            ringMat.SetFloat("_CenterY", center.y);
            ringMat.SetFloat("_BandHalf", bandThickness * 0.5f);
            ringMat.SetFloat("_Waist", waistRatio);
            ringMat.SetFloat("_WaistPow", waistSharpness);
            ringMat.SetFloat("_WaistSpan", waistSpan);
            ringMat.SetFloat("_TextFill", textFill);
            ringMat.SetFloat("_HueScale", hueScale);
        }
    }

    void HideRing()
    {
        followActive = false;
        if (ringGo != null) ringGo.SetActive(false);
        RestoreRingMaterials();
    }

    void RestoreRingMaterials()
    {
        if (existingRing != null && origMats != null)
        {
            existingRing.sharedMaterials = origMats;
            origMats = null;
        }
    }

    // Screen Panel：每一幀貼在鏡頭前，剛好填滿畫面
    void PlaceScreenPanel()
    {
        float depth = 0f;
        if (ringOwner != null) depth = Mathf.Max(depth, mainCam.WorldToViewportPoint(ringOwner.transform.position).z);
        if (ringTarget != null) depth = Mathf.Max(depth, mainCam.WorldToViewportPoint(ringTarget.transform.position).z);
        float dist = Mathf.Max(mainCam.nearClipPlane + 0.1f, depth + behindDistance);
        float h = 2f * dist * Mathf.Tan(mainCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;

        var t = ringGo.transform;
        t.localPosition = new Vector3(0f, 0f, dist);
        t.localRotation = Quaternion.identity;
        t.localScale = new Vector3(h * mainCam.aspect, h, 1f);
        sizeUnits = new Vector2(mainCam.aspect * 1.02f, 1.02f);
    }

    // World Panel：在兩個角色後方放一塊面板，之後依 Follow 的設定跟著鏡頭
    void PlaceWorldPanel()
    {
        Vector3 a = ringOwner != null ? ringOwner.transform.position : Vector3.zero;
        Vector3 b = ringTarget != null ? ringTarget.transform.position : a;
        Vector3 mid = (a + b) * 0.5f;

        Vector3 camFwd = mainCam.transform.forward;
        camFwd.y = 0f;
        if (camFwd.sqrMagnitude < 1e-4f) camFwd = Vector3.forward;
        camFwd.Normalize();

        // 面板的朝向：垂直於「兩個角色的連線」（也就是場地的橫向軸）
        Vector3 line = b - a;
        line.y = 0f;
        Vector3 fwd = camFwd;
        if (line.sqrMagnitude > 0.01f)
        {
            fwd = Vector3.Cross(Vector3.up, line.normalized);
            if (Vector3.Dot(fwd, camFwd) < 0f) fwd = -fwd;           // 朝著鏡頭看的方向
        }

        float y = BodyCenterY(ringOwner);
        if (ringTarget != null) y = (y + BodyCenterY(ringTarget)) * 0.5f;
        Vector3 centerPos = new Vector3(mid.x, y, mid.z) + fwd * behindDistance;

        // 「一個畫面高度」換算成世界單位（用目前鏡頭到面板的距離）
        float dist = Mathf.Max(mainCam.nearClipPlane + 0.1f, Vector3.Dot(centerPos - mainCam.transform.position, mainCam.transform.forward));
        float unit = 2f * dist * Mathf.Tan(mainCam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        var t = ringGo.transform;
        t.SetParent(null);
        t.position = centerPos;
        t.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        t.localScale = new Vector3(unit * mainCam.aspect * worldWidthScale, unit * worldHeightScale, 1f);
        sizeUnits = new Vector2(mainCam.aspect * worldWidthScale, worldHeightScale);

        // 跟隨的基準：就是現在這一刻的鏡頭與面板
        followCamPos = mainCam.transform.position;
        followCamRot = mainCam.transform.rotation;
        followBasePos = t.position;
        followBaseRot = t.rotation;
        SetupFollowLocal();
        followActive = true;
    }

    static float BodyCenterY(FighterStats s)
    {
        if (s == null) return 1f;
        var c = s.GetComponent<Collider>();
        return c != null ? c.bounds.center.y : s.transform.position.y + 1f;
    }

    static Mesh BuildQuadMesh()
    {
        var m = new Mesh { name = "FeverBand(runtime)" };
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
        };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));
        return m;
    }

    // 程式生成的字帶：「FEVER ✚」的像素風圓角方塊字，左右可以無縫接起來
    static Texture2D BuildStrip()
    {
        string[] glyph =
        {
            "11111,10000,10000,11110,10000,10000,10000",   // F
            "11111,10000,10000,11110,10000,10000,11111",   // E
            "10001,10001,10001,10001,10001,01010,00100",   // V
            "11110,10001,10001,11110,10100,10010,10001",   // R
        };
        int[] word = { 0, 1, 2, 1, 3 };

        const int cols = 36, rows = 7, cell = 20, pad = 10;
        bool[,] on = new bool[cols, rows];                 // [x, y]，y = 0 在最下面
        for (int li = 0; li < word.Length; li++)
        {
            var lines = glyph[word[li]].Split(',');
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < 5; col++)
                    if (lines[row][col] == '1') on[li * 6 + col, rows - 1 - row] = true;
        }
        on[32, 3] = on[31, 3] = on[33, 3] = on[32, 2] = on[32, 4] = true;   // 字與字之間的十字

        int w = cols * cell, h = rows * cell + pad * 2;
        var px = new Color32[w * h];
        const float half = 0.40f, rad = 0.18f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int yy = y - pad;
                byte a = 0;
                if (yy >= 0 && yy < rows * cell)
                {
                    int cx = x / cell, cy = yy / cell;
                    if (on[cx, cy])
                    {
                        float lx = (x % cell + 0.5f) / cell - 0.5f;
                        float ly = (yy % cell + 0.5f) / cell - 0.5f;
                        float qx = Mathf.Abs(lx) - (half - rad);
                        float qy = Mathf.Abs(ly) - (half - rad);
                        float dist = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude - rad + Mathf.Min(Mathf.Max(qx, qy), 0f);
                        a = (byte)(Mathf.Clamp01(0.5f - dist * cell) * 255f);
                    }
                }
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
        }

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "FeverStrip(runtime)", filterMode = FilterMode.Bilinear };
        tex.wrapModeU = TextureWrapMode.Repeat;
        tex.wrapModeV = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);
        return tex;
    }

    // ===================== 舊的暫時計時條 =====================

    void OnGUI()
    {
        if (!showTimer || fever == null || !fever.IsActive) return;

        if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.RoundToInt(Screen.height / 36f);
        style.normal.textColor = Color.white;

        float w = timerSize.x, h = timerSize.y;
        float x = (Screen.width - w) * 0.5f;
        float tt = Mathf.Clamp01(fever.TimeLeft / Mathf.Max(0.01f, fever.Duration));

        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 3f, timerTop - 3f, w + 6f, h + 6f), Texture2D.whiteTexture);
        GUI.color = fever.TimeLeft <= warnBelow ? timerWarnColor : timerColor;
        GUI.DrawTexture(new Rect(x, timerTop, w * tt, h), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, timerTop - 40f, w, 36f), $"FEVER  {fever.TimeLeft:F1}s　灰血 {fever.GrayHp}", style);
        GUI.color = old;
    }
}