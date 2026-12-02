using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class AbsorbBarUI : MonoBehaviour
{
    public CanvasGroup root;
    public Image leftFill;        // Filled / Horizontal / Origin = Left
    public Image rightFill;       // Filled / Horizontal / Origin = Right
    public RectTransform slash;   // 斜杠
    public float follow = 20f;

    [Tooltip("兩邊顏色相同（例如藍吸藍）時，右邊自動變暗一點，才分得出兩邊")]
    public bool tintIfSame = true;
    public bool debugLog = true;

    private float shown = 0.5f, target = 0.5f;

    void Awake() => root.alpha = 0f;

    public void Show(Color leftColor, Color rightColor)
    {
        if (tintIfSame && Approx(leftColor, rightColor))
            rightColor = Color.Lerp(rightColor, Color.black, 0.35f);

        leftFill.color = leftColor;
        rightFill.color = rightColor;
        shown = target = 0.5f;
        Apply();
        root.alpha = 1f;
        StopAllCoroutines();
        StartCoroutine(SlashIn());

        if (debugLog) Report();
    }

    public void Hide() => root.alpha = 0f;
    public void SetValue(float v) => target = v;

    void Update()
    {
        shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
        Apply();
    }

    void Apply()
    {
        leftFill.fillAmount = shown;
        rightFill.fillAmount = 1f - shown;
    }

    IEnumerator SlashIn()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.2f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            slash.localScale = new Vector3(1f, e, 1f);
            yield return null;
        }
    }

    static bool Approx(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.05f;

    // ---------- 診斷 ----------
    void Report()
    {
        Debug.Log($"[Bar] root.alpha={root.alpha} 含父層的有效透明度={EffectiveAlpha():F2}（要是 1）  物件啟用={gameObject.activeInHierarchy}", this);
        if (EffectiveAlpha() < 0.05f)
            Debug.LogWarning("[Bar] 有效透明度接近 0：這個長條被放在透明度為 0 的 CanvasGroup 底下（例如 Battle_HUD）", this);

        ReportFill("左", leftFill);
        ReportFill("右", rightFill);
    }

    void ReportFill(string label, Image img)
    {
        if (img == null) { Debug.LogWarning($"[Bar] {label} Fill 欄位沒拖", this); return; }

        Rect r = img.rectTransform.rect;
        string sprite = img.sprite != null ? img.sprite.name : "無";
        var order = new System.Text.StringBuilder();
        foreach (Transform c in img.transform.parent) order.Append(c.name).Append(" → ");

        Debug.Log($"[Bar] {label}：type={img.type} method={img.fillMethod} origin={img.fillOrigin} fill={img.fillAmount:F2} " +
                  $"sprite={sprite} 大小={r.width:F0}x{r.height:F0} 顏色={img.color} 啟用={img.enabled}\n" +
                  $"      同層排列（越後面越在上層）：{order}", img);

        if (img.sprite == null)
            Debug.LogWarning($"[Bar] {label} Fill 沒有 Source Image：沒有 Sprite 的 Image 不會吃 fillAmount，會變成滿格矩形", img);
        if (img.type != Image.Type.Filled)
            Debug.LogWarning($"[Bar] {label} Fill 的 Image Type 不是 Filled（目前是 {img.type}）", img);
        if (r.width < 1f || r.height < 1f)
            Debug.LogWarning($"[Bar] {label} Fill 的大小是 0，Rect Transform 沒拉滿", img);
        if (img.color.a < 0.05f)
            Debug.LogWarning($"[Bar] {label} Fill 顏色的 Alpha 是 0", img);
    }

    float EffectiveAlpha()
    {
        float a = 1f;
        foreach (var g in GetComponentsInParent<CanvasGroup>())
        {
            a *= g.alpha;
            if (g.ignoreParentGroups) break;
        }
        return a;
    }
}