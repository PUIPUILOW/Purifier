using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ComboPopup : MonoBehaviour
{
    public enum Align { Left, Center, Right }

    public ComboTracker tracker;            // 留空會抓同一個物件上的

    [Header("文字")]
    public string labelText = "Combo";
    public TMP_FontAsset font;              // 留空 = 預設字型
    public int minShowCount = 1;            // 連擊數達到幾下才顯示

    [Header("大小（以 1920×1080 的畫面為準，單位像素）")]
    public float numberSize = 380f;         // 數字的字級
    public float labelSize = 140f;          // 「Combo」字的字級
    public float lineGap = -60f;            // 數字和 Combo 字之間的空隙（負值 = 靠更近）
    public float labelIndent = 20f;         // Combo 字相對數字的水平縮排
    public Align align = Align.Left;

    [Header("樣式")]
    public Color fillColor = new Color(0.93f, 0.93f, 0.93f);
    public Color outlineColor = Color.black;
    [Range(0f, 1f)] public float outlineWidth = 0.35f;
    public bool useHeatColor = false;       // 勾選：數字隨連擊數從 fillColor 漸變成 heatColor
    public Color heatColor = new Color(1f, 0.55f, 0.2f);
    public int heatMaxCombo = 12;

    [Header("位置：固定在畫面上（不追蹤角色）")]
    [Tooltip("相對畫面正中央的偏移（像素，以 1920×1080 為準；+x = 右，+y = 上）")]
    public Vector2 screenPosition = new Vector2(0f, 180f);
    [Tooltip("勾選：文字畫在被打角色的『後面』（角色會擋住文字）。取消：永遠畫在最前面")]
    public bool drawBehindFighter = true;
    [Tooltip("畫在角色後方多遠（世界單位）。要小於 Stage Dim 的 Back Offset，不然會被暗化的牆擋住")]
    public float behindDistance = 1f;
    [Tooltip("不畫在角色後面時，文字離鏡頭的距離")]
    public float frontDistance = 1f;

    [Header("動畫")]
    public float numberPunch = 0.4f;        // 每次命中時數字放大多少再縮回
    public float labelPunch = 0.15f;
    public float punchDecay = 7f;
    public float tiltDegrees = 3f;          // 每次命中隨機歪斜的角度
    public float lingerTime = 0.8f;         // 連擊結束後文字停留多久
    public float fadeTime = 0.25f;

    [Header("跟著戰鬥 HUD 一起淡出淡入")]
    [Tooltip("留空 = 自動使用場上 AbsorbSequence 的 Battle Hud。QTE、大招隱藏 HUD 時，連擊字一起隱藏；Timeline 的 ShowHud / HideHud 也會一起影響")]
    public CanvasGroup followHud;

    private Canvas canvas;
    private RectTransform canvasRect, root;
    private CanvasGroup group;
    private TextMeshProUGUI numTmp, lblTmp;
    private Camera mainCam;
    private Transform victim;
    private float punch, tilt, lingerUntil;
    private bool visible, ending;

    float PivotX => align == Align.Left ? 0f : align == Align.Right ? 1f : 0.5f;

    void Awake()
    {
        if (tracker == null) tracker = GetComponent<ComboTracker>();
        mainCam = Camera.main;

        // 畫面用的 Canvas：Screen Space - Camera，吃主鏡頭
        var go = new GameObject("ComboCanvas_" + name);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = mainCam;
        canvas.planeDistance = 10f;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)go.transform;

        var rootGo = new GameObject("Root", typeof(RectTransform), typeof(CanvasGroup));
        root = (RectTransform)rootGo.transform;
        root.SetParent(canvasRect, false);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);           // 以中心為基準，固定在畫面中間
        root.sizeDelta = Vector2.zero;
        group = rootGo.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        numTmp = MakeText("Number", numberSize);
        lblTmp = MakeText("Label", labelSize);

        if (followHud == null)
        {
            var seq = FindFirstObjectByType<AbsorbSequence>();
            if (seq != null) followHud = seq.battleHud;
        }

        go.SetActive(false);
    }

    TextMeshProUGUI MakeText(string n, float size)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(root, false);

        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold | FontStyles.Italic;
        t.alignment = align == Align.Left ? TextAlignmentOptions.MidlineLeft
                    : align == Align.Right ? TextAlignmentOptions.MidlineRight
                    : TextAlignmentOptions.Midline;
        t.color = fillColor;
        t.outlineColor = outlineColor;
        t.outlineWidth = outlineWidth;
        t.raycastTarget = false;

        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(PivotX, 0.5f);
        rt.sizeDelta = new Vector2(1400f, size * 1.4f);     // 很寬，確保不會自動換行
        return t;
    }

    void OnEnable()
    {
        if (tracker == null) return;
        tracker.OnComboHit += HandleHit;
        tracker.OnComboEnd += HandleEnd;
    }

    void OnDisable()
    {
        if (tracker == null) return;
        tracker.OnComboHit -= HandleHit;
        tracker.OnComboEnd -= HandleEnd;
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void HandleHit(int count, float mult, FighterStats v)
    {
        if (count < minShowCount) return;

        victim = v != null ? v.transform : victim;
        canvas.gameObject.SetActive(true);

        numTmp.text = count.ToString();
        lblTmp.text = labelText;
        numTmp.color = useHeatColor
            ? Color.Lerp(fillColor, heatColor, Mathf.Clamp01((count - 1f) / Mathf.Max(1, heatMaxCombo - 1)))
            : fillColor;

        punch = 1f;
        tilt = Random.Range(-tiltDegrees, tiltDegrees);
        group.alpha = 1f;
        visible = true;
        ending = false;
    }

    void HandleEnd(int finalCount)
    {
        if (!visible) return;
        ending = true;
        lingerUntil = Time.unscaledTime + lingerTime;
    }

    void LateUpdate()
    {
        if (!visible) return;
        if (mainCam == null)
        {
            mainCam = Camera.main;
            if (mainCam == null) return;
        }
        canvas.worldCamera = mainCam;

        // 位置：固定在畫面中央 + 偏移
        root.anchoredPosition = screenPosition;

        // 深度：只用來決定「角色擋不擋得到文字」，位置不跟角色動
        if (drawBehindFighter && victim != null)
        {
            float depth = mainCam.WorldToViewportPoint(victim.position).z;
            canvas.planeDistance = Mathf.Max(mainCam.nearClipPlane + 0.1f, depth + behindDistance);
        }
        else
        {
            canvas.planeDistance = Mathf.Max(mainCam.nearClipPlane + 0.05f, frontDistance);
        }

        // 彈出動畫（用 unscaled 時間，頓幀時動畫不會被凍住）
        punch = Mathf.MoveTowards(punch, 0f, punchDecay * Time.unscaledDeltaTime);
        numTmp.rectTransform.localScale = Vector3.one * (1f + numberPunch * punch);
        lblTmp.rectTransform.localScale = Vector3.one * (1f + labelPunch * punch);
        root.localRotation = Quaternion.Euler(0f, 0f, tilt);

        // 排版：數字在上，Combo 字在下，以 root 為垂直中心
        float sx = align == Align.Left ? labelIndent : align == Align.Right ? -labelIndent : 0f;
        numTmp.rectTransform.anchoredPosition = new Vector2(0f, (labelSize + lineGap) * 0.5f);
        lblTmp.rectTransform.anchoredPosition = new Vector2(sx, -(numberSize + lineGap) * 0.5f);

        // 淡出（再乘上戰鬥 HUD 的透明度：HUD 被隱藏時，連擊字也跟著隱藏）
        float alpha = followHud != null ? followHud.alpha : 1f;
        if (ending && Time.unscaledTime > lingerUntil)
        {
            float t = (Time.unscaledTime - lingerUntil) / Mathf.Max(0.01f, fadeTime);
            alpha *= 1f - Mathf.Clamp01(t);
            if (t >= 1f)
            {
                visible = false;
                canvas.gameObject.SetActive(false);
                return;
            }
        }
        group.alpha = alpha;
    }
}