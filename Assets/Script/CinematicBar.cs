using System.Collections;
using UnityEngine;

public class CinematicBars : MonoBehaviour
{
    public RectTransform top;      // 頂端橫向拉滿，Pivot Y = 1
    public RectTransform bottom;   // 底端橫向拉滿，Pivot Y = 0
    [Range(0.05f, 0.25f)] public float heightRatio = 0.128f;   // 0.128 ≈ 2.39:1 的寬銀幕
    public float duration = 0.4f;
    public bool debugLog = true;

    private float amount;
    private Coroutine co;

    void Awake()
    {
        if (top == null || bottom == null)
        {
            Debug.LogWarning("[Bars] Top 或 Bottom 欄位沒拖，黑邊不會出現", this);
            return;
        }
        HideImmediate();
    }

    public void Show() => Go(1f);
    public void Hide() => Go(0f);

    // 立刻收起，沒有動畫
    public void HideImmediate()
    {
        if (top == null || bottom == null) return;
        if (co != null) { StopCoroutine(co); co = null; }
        amount = 0f;
        Apply(0f);
    }

    void Go(float to)
    {
        if (top == null || bottom == null) return;
        if (debugLog)
            Debug.Log($"[Bars] {(to > 0f ? "Show" : "Hide")}：畫面高度={((RectTransform)transform).rect.height:F0}px", this);
        if (co != null) StopCoroutine(co);
        co = StartCoroutine(Anim(to));
    }

    IEnumerator Anim(float to)
    {
        float from = amount, t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            amount = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
            Apply(amount);
            yield return null;
        }
        amount = to;
        Apply(amount);
    }

    void Apply(float v)
    {
        bool on = v > 0.001f;
        if (top.gameObject.activeSelf != on) top.gameObject.SetActive(on);
        if (bottom.gameObject.activeSelf != on) bottom.gameObject.SetActive(on);
        if (!on) return;

        float h = ((RectTransform)transform).rect.height * heightRatio * v;
        top.sizeDelta = new Vector2(0f, h);
        bottom.sizeDelta = new Vector2(0f, h);
    }
}