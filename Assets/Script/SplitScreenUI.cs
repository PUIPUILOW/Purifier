using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class SplitScreenUI : MonoBehaviour
{
    [Header("UI 引用")]
    public CanvasGroup root;
    public RectTransform leftPanel;    // Image + Mask
    public RectTransform rightPanel;   // Image + Mask
    public RawImage leftView;          // LeftPanel 的子物件
    public RawImage rightView;         // RightPanel 的子物件
    public RectTransform slash;        // 斜杠

    [Header("外觀")]
    [Range(0f, 30f)] public float angle = 12f;        // 斜線傾斜角度，方向反了就改負值
    public float gap = 6f;                            // 中間縫隙的一半（像素）
    [Range(1f, 1.5f)] public float overscan = 1.1f;   // 畫面略放大，避免旋轉後露邊
    public float renderScale = 1f;                    // 解析度倍率，卡的話降到 0.5
    public float slideTime = 0.35f;
    public float slideDistance = 2400f;
    public float shakePixels = 14f;

    [Header("推開（Resolve）")]
    public float pushTime = 0.6f;
    public AnimationCurve pushCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public float pushMargin = 40f;
    public float fitTime = 0.25f;

    public bool debugLog = true;

    private RenderTexture leftRT, rightRT;
    private Camera leftCam, rightCam;
    private float pulse;
    private bool pushing;

    void Awake() => root.alpha = 0f;
    void OnDestroy() => Cleanup();

    // ---------- 排版 ----------
    void Layout()
    {
        Vector2 screen = ((RectTransform)transform).rect.size;
        if (debugLog && (screen.x < 300f || screen.y < 300f))
            Debug.LogWarning($"[Split] SplitScreen 的大小只有 {screen}：Rect Transform 沒有拉滿整個畫面（Left/Right/Top/Bottom 要都是 0）", this);

        float big = Mathf.Max(screen.x, screen.y) * 3f;

        SetupPanel(leftPanel, leftView.rectTransform, new Vector2(1f, 0.5f), screen, big);
        SetupPanel(rightPanel, rightView.rectTransform, new Vector2(0f, 0.5f), screen, big);

        slash.anchorMin = slash.anchorMax = new Vector2(0.5f, 0.5f);
        slash.pivot = new Vector2(0.5f, 0.5f);
        slash.anchoredPosition = Vector2.zero;
        slash.sizeDelta = new Vector2(slash.sizeDelta.x > 0f ? slash.sizeDelta.x : 12f, big);
        slash.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }

    void SetupPanel(RectTransform panel, RectTransform view, Vector2 pivot, Vector2 screen, float big)
    {
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = pivot;                                   // 左面板右緣、右面板左緣 = 斜線
        panel.sizeDelta = new Vector2(big, big);
        panel.localRotation = Quaternion.Euler(0f, 0f, -angle);

        view.anchorMin = view.anchorMax = pivot;
        view.pivot = new Vector2(0.5f, 0.5f);
        view.anchoredPosition = Vector2.zero;
        view.sizeDelta = screen * overscan;
        view.localRotation = Quaternion.Euler(0f, 0f, angle);  // 轉回正
    }

    // ---------- 顯示 / 隱藏 ----------
    // left = 發動方的 Pose 鏡頭，right = 被吸方的 Pose 鏡頭
    public void Show(Camera left, Camera right)
    {
        if (left == null || right == null)
        {
            Debug.LogWarning("[Split] Show 失敗：左或右的 Camera 是空的", this);
            return;
        }
        if (leftPanel.GetComponent<Mask>() == null || rightPanel.GetComponent<Mask>() == null)
            Debug.LogWarning("[Split] LeftPanel / RightPanel 沒有 Mask 元件：不會有斜切效果", this);

        Cleanup();
        pushing = false;
        pulse = 0f;
        Layout();

        leftCam = left; rightCam = right;
        leftRT = MakeRT(); rightRT = MakeRT();

        left.targetTexture = leftRT;
        right.targetTexture = rightRT;
        left.enabled = true;
        right.enabled = true;

        leftView.texture = leftRT;
        rightView.texture = rightRT;

        root.alpha = 1f;
        StopAllCoroutines();
        StartCoroutine(Intro());

        if (debugLog)
            Debug.Log($"[Split] 左={left.name}（所屬 {left.transform.root.name}） 右={right.name}（所屬 {right.transform.root.name}） RT={leftRT.width}x{leftRT.height}", this);
    }

    public void Hide()
    {
        root.alpha = 0f;
        StopAllCoroutines();
        pushing = false;
        Cleanup();
    }

    public void Pulse() { if (!pushing) pulse = 1f; }   // 每按一下呼叫，兩邊畫面反向抖一下

    RenderTexture MakeRT()
    {
        float s = renderScale * Mathf.Min(1f, 1080f / Screen.height);   // 4K 螢幕最多渲染到 1080p
        int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * s));
        int h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * s));
        var rt = new RenderTexture(w, h, 24);
        rt.Create();
        return rt;
    }

    void Cleanup()
    {
        if (leftCam) { leftCam.targetTexture = null; leftCam.enabled = false; }
        if (rightCam) { rightCam.targetTexture = null; rightCam.enabled = false; }
        leftCam = rightCam = null;
        if (leftRT) { leftRT.Release(); Destroy(leftRT); leftRT = null; }
        if (rightRT) { rightRT.Release(); Destroy(rightRT); rightRT = null; }
    }

    // ---------- 動畫 ----------
    IEnumerator Intro()
    {
        slash.localScale = new Vector3(1f, 0f, 1f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, slideTime);
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            float off = Mathf.Lerp(slideDistance, 0f, e);
            leftPanel.anchoredPosition = new Vector2(-gap - off, 0f);    // 左面板從左外側滑進來
            rightPanel.anchoredPosition = new Vector2(gap + off, 0f);    // 右面板從右外側滑進來
            slash.localScale = new Vector3(1f, e, 1f);                   // 斜杠劈出來
            yield return null;
        }
        leftPanel.anchoredPosition = new Vector2(-gap, 0f);
        rightPanel.anchoredPosition = new Vector2(gap, 0f);
        slash.localScale = Vector3.one;
    }

    // 勝方畫面推開敗方，直到勝方鋪滿螢幕。用法：yield return split.Push(發動方是否獲勝);
    // 發動方永遠在左邊，所以 leftWins = 發動方獲勝
    // 勝方畫面推開敗方，直到勝方鋪滿螢幕，最後微調成與真實鏡頭畫面 1:1
    // 用法：yield return split.Push(發動方是否獲勝);   發動方永遠在左邊
    public IEnumerator Push(bool leftWins)
    {
        pushing = true;
        pulse = 0f;

        Vector2 screen = ((RectTransform)transform).rect.size;
        float rad = angle * Mathf.Deg2Rad;
        float full = screen.x * 0.5f + screen.y * 0.5f * Mathf.Tan(rad) + gap + pushMargin;
        float dir = leftWins ? 1f : -1f;

        if (debugLog) Debug.Log($"[Split] 推開：{(leftWins ? "左" : "右")}方獲勝，位移={full:F0}px 時間={pushTime}s", this);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, pushTime);
            ApplyPush(dir * full * pushCurve.Evaluate(Mathf.Clamp01(t)), leftWins, rad);
            yield return null;
        }
        ApplyPush(dir * full, leftWins, rad);

        yield return Fit(leftWins, dir * full, rad);
    }

    // 勝方畫面縮回 1 倍並對齊螢幕中心，讓它和主鏡頭看到的畫面完全一樣
    IEnumerator Fit(bool leftWins, float dx, float rad)
    {
        RectTransform v = (leftWins ? leftView : rightView).rectTransform;
        Vector2 screen = ((RectTransform)transform).rect.size;
        float gapSigned = leftWins ? gap : -gap;   // 勝方畫面原本偏離中心 gap，要補回 0

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, fitTime);
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            float x = -dx + s * gapSigned;
            v.anchoredPosition = new Vector2(x * Mathf.Cos(rad), x * Mathf.Sin(rad));
            v.sizeDelta = Vector2.Lerp(screen * overscan, screen, s);
            yield return null;
        }
        if (debugLog) Debug.Log("[Split] 勝方畫面已鋪滿並與鏡頭畫面 1:1 對齊", this);
    }

    void ApplyPush(float dx, bool leftWins, float rad)
    {
        // 兩個面板一起平移，斜線（遮罩邊界）就跟著移動
        leftPanel.anchoredPosition = new Vector2(-gap + dx, 0f);
        rightPanel.anchoredPosition = new Vector2(gap + dx, 0f);
        slash.anchoredPosition = new Vector2(dx, 0f);

        // 勝方：畫面不動，只是遮罩範圍變大（用反向位移抵消面板平移）
        // 面板有旋轉，所以要把螢幕上的 (-dx, 0) 換算成面板的區域座標
        Vector2 comp = new Vector2(-dx * Mathf.Cos(rad), -dx * Mathf.Sin(rad));
        (leftWins ? leftView : rightView).rectTransform.anchoredPosition = comp;
        // 敗方：畫面跟著面板被推出去
        (leftWins ? rightView : leftView).rectTransform.anchoredPosition = Vector2.zero;
    }

    void Update()
    {
        if (pushing || pulse <= 0f) return;
        pulse = Mathf.MoveTowards(pulse, 0f, 6f * Time.unscaledDeltaTime);
        Vector2 j = Random.insideUnitCircle * shakePixels * pulse;
        leftView.rectTransform.anchoredPosition = j;
        rightView.rectTransform.anchoredPosition = -j;
    }
}