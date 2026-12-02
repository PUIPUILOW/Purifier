using UnityEngine;

public class TransformerClash3D : MonoBehaviour
{
    public Transform clashVfx;          // 碰撞點的特效（光球 / Particle），可空
    public float height = 1.3f;         // 離地高度（約胸口）
    public float gap = 0.5f;            // 兩個變身器之間各留的間隙
    public float edgeInset = 1.0f;      // 推到底時，離角色多遠停下（要 ≥ gap）
    public float follow = 20f;
    public float jitter = 0.03f;        // 對撞時的抖動幅度
    public float pulseDecay = 6f;

    [Header("螢幕舞台模式（把 3D 變身器放在 UI 長條的兩端，用專用攝影機渲染成畫面）")]
    [Tooltip("勾選：變身器和碰撞特效改放在「舞台」裡，左右推擠。取消：維持原本放在兩個角色之間的做法")]
    public bool useStage = false;
    [Tooltip("舞台中心：專用攝影機正前方的空物件。它的紅色箭頭（X 軸）就是左右方向")]
    public Transform stageRoot;
    [Tooltip("推到底時，碰撞點離中心多遠（要對上畫面中長條的寬度）")]
    public float stageHalfWidth = 4f;
    [Tooltip("兩個變身器之間各留的間隙")]
    public float stageGap = 0.6f;

    [Header("自動對齊 UI 長條（建議勾選）")]
    [Tooltip("勾選：自動讀取 AbsorbBarUI 長條的左右端與高度，變身器就會剛好沿著長條推擠")]
    public bool fitToBar = true;
    [Tooltip("不想自動找時，手動拖長條的 RectTransform（例如 AbsorbUi/Bar）")]
    public RectTransform barRect;
    [Tooltip("長條兩端各往內縮多少（舞台單位）")]
    public float barInset = 0.8f;
    [Tooltip("上下微調（舞台單位，正數往上）")]
    public float stageOffsetY = 0f;
    [Tooltip("左邊變身器額外旋轉（度）。方向不對就在這裡調，例如 Y=90 / -90 / 180")]
    public Vector3 leftRotOffset = Vector3.zero;
    [Tooltip("右邊變身器額外旋轉（度）")]
    public Vector3 rightRotOffset = Vector3.zero;

    private Transform a, d;
    private Camera stageCam;
    private UnityEngine.UI.RawImage stageView;
    private float faceSign = 1f;
    private float fitLeftX, fitRightX, fitY; private bool fitOk;
    private GameObject leftModel, rightModel;
    private float shown = 0.5f, target = 0.5f, pulse;
    private Vector3 vfxBaseScale = Vector3.one;
    private bool active;

    void Awake()
    {
        if (clashVfx) { vfxBaseScale = clashVfx.localScale; clashVfx.gameObject.SetActive(false); }
    }

    public void Show(Transform attacker, Transform defender, GameObject attackerModel, GameObject defenderModel)
    {
        a = attacker; d = defender;
        leftModel = attackerModel; rightModel = defenderModel;
        shown = target = 0.5f;
        active = true;
        if (leftModel) leftModel.SetActive(true);
        if (rightModel) rightModel.SetActive(true);
        if (clashVfx) clashVfx.gameObject.SetActive(true);
        Apply();
    }

    public void Hide()
    {
        active = false;
        if (leftModel) leftModel.SetActive(false);
        if (rightModel) rightModel.SetActive(false);
        if (clashVfx) clashVfx.gameObject.SetActive(false);
    }

    public void SetValue(float v) => target = v;   // 0~1，1 = 發動方完勝
    public void Pulse() => pulse = 1f;             // 每按一下呼叫

    void Update()
    {
        if (!active) return;
        shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
        pulse = Mathf.MoveTowards(pulse, 0f, pulseDecay * Time.unscaledDeltaTime);
        Apply();
    }

    void Apply()
    {
        if (useStage && stageRoot != null) { ApplyStage(); return; }
        if (a == null || d == null) return;

        float dir = Mathf.Sign(d.position.z - a.position.z);          // 發動方 → 被吸方的方向
        float startZ = a.position.z + dir * edgeInset;                // 發動方這邊的終點
        float endZ = d.position.z - dir * edgeInset;                // 被吸方這邊的終點
        float z = Mathf.Lerp(startZ, endZ, shown);

        // 抖動：平時很小，按下時變大
        Vector3 shake = new Vector3(0f, Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * jitter * (0.3f + pulse);

        float x = a.position.x;
        float y = a.position.y + height;

        if (leftModel)
        {
            leftModel.transform.position = new Vector3(x, y, z - dir * gap) + shake;
            leftModel.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, dir));
        }
        if (rightModel)
        {
            rightModel.transform.position = new Vector3(x, y, z + dir * gap) + shake;
            rightModel.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, -dir));
        }
        if (clashVfx)
        {
            clashVfx.position = new Vector3(x, y, z);
            clashVfx.localScale = vfxBaseScale * (1f + pulse * 0.6f);
        }
    }

    // 螢幕舞台：發動方在左、被吸方在右，進度越高，碰撞點越往右推
    void FitBar()
    {
        fitOk = false;
        if (!fitToBar) return;
        if (stageCam == null) stageCam = stageRoot.GetComponentInChildren<Camera>(true);
        if (stageCam == null) { foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.targetTexture != null && (c.cullingMask & (1 << stageRoot.gameObject.layer)) != 0) { stageCam = c; break; } }
        RectTransform r = barRect;
        if (r == null)
        {
            var ui = FindFirstObjectByType<AbsorbBarUI>(FindObjectsInactive.Include);
            if (ui != null)
            {
                var f = typeof(AbsorbBarUI).GetField("leftFill");
                var img = f != null ? f.GetValue(ui) as UnityEngine.UI.Graphic : null;
                if (img != null) r = img.rectTransform;
            }
        }
        if (r == null || stageCam == null) return;
        var cv = r.GetComponentInParent<Canvas>();
        Camera uiCam = (cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay) ? cv.worldCamera : null;
        var cn = new Vector3[4]; r.GetWorldCorners(cn);
        Vector2 sl = RectTransformUtility.WorldToScreenPoint(uiCam, (cn[0] + cn[1]) * 0.5f);
        Vector2 sr = RectTransformUtility.WorldToScreenPoint(uiCam, (cn[2] + cn[3]) * 0.5f);
        float depth = Mathf.Abs(stageCam.transform.InverseTransformPoint(stageRoot.position).z);
        // 專用攝影機的畫面是顯示在某張 RawImage 裡，所以要換算成「RawImage 範圍內」的位置，不是整個螢幕
        if (stageView == null && stageCam.targetTexture != null)
            foreach (var ri in FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ri.texture == stageCam.targetTexture) { stageView = ri; break; }
        Vector2 vmin = Vector2.zero, vsize = new Vector2(Screen.width, Screen.height);
        if (stageView != null)
        {
            var cv2 = stageView.canvas;
            Camera c2 = (cv2 != null && cv2.renderMode != RenderMode.ScreenSpaceOverlay) ? cv2.worldCamera : null;
            var vc = new Vector3[4]; stageView.rectTransform.GetWorldCorners(vc);
            Vector2 a0 = RectTransformUtility.WorldToScreenPoint(c2, vc[0]);
            Vector2 a2 = RectTransformUtility.WorldToScreenPoint(c2, vc[2]);
            vmin = a0; vsize = a2 - a0;
            if (Mathf.Abs(vsize.x) < 1f || Mathf.Abs(vsize.y) < 1f) { vmin = Vector2.zero; vsize = new Vector2(Screen.width, Screen.height); }
        }
        Vector3 wl = stageCam.ViewportToWorldPoint(new Vector3((sl.x - vmin.x) / vsize.x, (sl.y - vmin.y) / vsize.y, depth));
        Vector3 wr = stageCam.ViewportToWorldPoint(new Vector3((sr.x - vmin.x) / vsize.x, (sr.y - vmin.y) / vsize.y, depth));
        Vector3 ll = stageRoot.InverseTransformPoint(wl), lr = stageRoot.InverseTransformPoint(wr);
        fitLeftX = ll.x; fitRightX = lr.x; fitY = (ll.y + lr.y) * 0.5f;
        faceSign = fitRightX >= fitLeftX ? 1f : -1f;   // 攝影機若是反向看，自動翻轉
        fitOk = true;
    }

    void ApplyStage()
    {
        FitBar();
        float lx = fitOk ? fitLeftX + barInset * faceSign : -stageHalfWidth;
        float rx = fitOk ? fitRightX - barInset * faceSign : stageHalfWidth;
        float fs = fitOk ? faceSign : 1f;
        float py = (fitOk ? fitY : 0f) + stageOffsetY;
        float px = Mathf.Lerp(lx, rx, shown);
        Vector3 shake = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * jitter * (0.3f + pulse);

        if (leftModel)
        {
            leftModel.transform.position = stageRoot.TransformPoint(new Vector3(px - stageGap * fs, py, 0f) + shake);
            leftModel.transform.rotation = stageRoot.rotation * Quaternion.LookRotation(Vector3.right * fs) * Quaternion.Euler(leftRotOffset);
        }
        if (rightModel)
        {
            rightModel.transform.position = stageRoot.TransformPoint(new Vector3(px + stageGap * fs, py, 0f) + shake);
            rightModel.transform.rotation = stageRoot.rotation * Quaternion.LookRotation(Vector3.left * fs) * Quaternion.Euler(rightRotOffset);
        }
        if (clashVfx)
        {
            clashVfx.position = stageRoot.TransformPoint(new Vector3(px, py, 0f));
            clashVfx.localScale = vfxBaseScale * (1f + pulse * 0.6f);
        }
    }
}