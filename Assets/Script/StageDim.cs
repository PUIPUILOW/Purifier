using System.Collections;
using UnityEngine;

public class StageDim : MonoBehaviour
{
    [Header("對準角色（留空會自動找場上的兩個 FighterStats）")]
    public Transform fighterA;
    public Transform fighterB;

    [Header("牆與地板（每次變暗時依兩個角色的位置自動計算，不用填座標）")]
    public float backOffset = 2f;      // 後方牆離「兩個角色中間」多遠（在鏡頭看過去的後面）
    public float sideDistance = 15f;   // 左右牆離中間多遠，要在角色走得到的範圍之外
    public float size = 300f;
    public bool useSideWalls = true;
    public bool dimFloor = true;

    [Header("外觀")]
    [Range(0f, 1f)] public float dimAlpha = 0.65f;
    public Color tint = Color.black;
    public float fadeTime = 0.3f;
    public Material customMaterial;   // 留空會自動建立（Sprites/Default）

    [Header("天空")]
    public bool dimSky = true;
    [Range(0f, 1f)] public float skyBrightness = 0.35f;   // 全暗時天空剩下多亮（1 = 不變暗）

    [Header("Debug")]
    public bool debugLog = true;      // 變暗時印一行位置資訊，確定沒問題後可以關掉

    private Material mat;
    private GameObject backdrop, sideL, sideR, floor;
    private Material skyOriginal, skyInstance;
    private float skyExposure0 = 1f;
    private bool skyReady;
    private float current;
    private Coroutine co;

    void Awake()
    {
        if (customMaterial != null) mat = new Material(customMaterial);
        else
        {
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) Debug.LogWarning("[Dim] 找不到可用的 Shader，請在 Custom Material 指定一個透明的 Unlit 材質", this);
            else mat = new Material(sh);
        }

        backdrop = MakeQuad("DimBackdrop");
        sideL = MakeQuad("DimSideLeft");
        sideR = MakeQuad("DimSideRight");
        floor = MakeQuad("DimFloor");
        SetupSky();
        PlaceQuads();
        Apply(0f);
    }

    void OnDestroy()
    {
        if (skyReady) RenderSettings.skybox = skyOriginal;
        if (skyInstance) Destroy(skyInstance);
        if (backdrop) Destroy(backdrop);
        if (sideL) Destroy(sideL);
        if (sideR) Destroy(sideR);
        if (floor) Destroy(floor);
        if (mat) Destroy(mat);
    }

    // 把場景的 Skybox 換成一份複本，淡入時改複本的曝光，不會動到你的資產檔
    void SetupSky()
    {
        if (!dimSky) return;
        skyOriginal = RenderSettings.skybox;
        if (skyOriginal == null || !skyOriginal.HasProperty("_Exposure")) return;

        skyInstance = new Material(skyOriginal);
        skyExposure0 = skyOriginal.GetFloat("_Exposure");
        RenderSettings.skybox = skyInstance;
        skyReady = true;
    }

    GameObject MakeQuad(string n)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = n;
        Destroy(go.GetComponent<Collider>());
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    void ResolveFighters()
    {
        if (fighterA != null && fighterB != null) return;
        var all = FindObjectsByType<FighterStats>(FindObjectsSortMode.None);
        if (fighterA == null && all.Length > 0) fighterA = all[0].transform;
        if (fighterB == null && all.Length > 1) fighterB = all[1].transform;
    }

    static float FeetY(Transform t, float fallback)
    {
        if (t == null) return fallback;
        var c = t.GetComponent<Collider>();
        return c ? c.bounds.min.y : t.position.y;
    }

    // 依兩個角色和鏡頭，算出牆與地板的位置（遮罩永遠在「角色後面」，從鏡頭看過去的方向）
    void PlaceQuads()
    {
        ResolveFighters();

        Vector3 a = fighterA ? fighterA.position : transform.position;
        Vector3 b = fighterB ? fighterB.position : a;
        Vector3 mid = (a + b) * 0.5f;
        float floorY = Mathf.Min(FeetY(fighterA, a.y), FeetY(fighterB, b.y));

        var cam = Camera.main;
        float side = (cam != null && cam.transform.position.x < mid.x) ? -1f : 1f;   // +1：鏡頭在 +X 側
        float backX = mid.x - side * backOffset;
        float midX = backX + side * size * 0.5f;      // 側牆與地板往鏡頭那一側延伸
        float cy = floorY + size * 0.25f;

        backdrop.transform.SetPositionAndRotation(new Vector3(backX, cy, mid.z), Quaternion.Euler(0f, 90f, 0f));
        backdrop.transform.localScale = new Vector3(size, size * 0.5f, 1f);

        sideL.transform.SetPositionAndRotation(new Vector3(midX, cy, mid.z - sideDistance), Quaternion.identity);
        sideL.transform.localScale = new Vector3(size, size * 0.5f, 1f);

        sideR.transform.SetPositionAndRotation(new Vector3(midX, cy, mid.z + sideDistance), Quaternion.identity);
        sideR.transform.localScale = new Vector3(size, size * 0.5f, 1f);

        floor.transform.SetPositionAndRotation(new Vector3(midX, floorY + 0.02f, mid.z), Quaternion.Euler(90f, 0f, 0f));
        floor.transform.localScale = new Vector3(size, size, 1f);

        lastInfo = $"角色=「{(fighterA ? fighterA.name : "找不到")}」和「{(fighterB ? fighterB.name : "找不到")}」　中心=({mid.x:F1}, {mid.y:F1}, {mid.z:F1})　" +
                   $"地面 Y={floorY:F1}　後方牆 X={backX:F1}（鏡頭在 {(side > 0 ? "+X" : "-X")} 側）　" +
                   $"天空={(skyReady ? "會調暗" : "不會調暗（沒有 Skybox，或它的 Shader 沒有 _Exposure）")}";
    }

    private string lastInfo = "";

    // 0 = 不暗，1 = 全暗
    public void FadeTo(float target)
    {
        PlaceQuads();
        if (debugLog && target > 0f) Debug.Log("[Dim] 變暗：" + lastInfo, this);

        if (co != null) StopCoroutine(co);
        co = StartCoroutine(Fade(target));
    }

    IEnumerator Fade(float target)
    {
        float from = current, t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            Apply(Mathf.Lerp(from, target, Mathf.Clamp01(t / Mathf.Max(0.01f, fadeTime))));
            yield return null;
        }
        Apply(target);
    }

    void Apply(float f)
    {
        current = f;
        bool on = f > 0.001f;
        backdrop.SetActive(on);
        sideL.SetActive(on && useSideWalls);
        sideR.SetActive(on && useSideWalls);
        floor.SetActive(on && dimFloor);

        if (skyReady) skyInstance.SetFloat("_Exposure", skyExposure0 * Mathf.Lerp(1f, skyBrightness, f));

        if (mat == null) return;
        Color c = tint;
        c.a = dimAlpha * f;
        mat.color = c;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
    }

    [ContextMenu("測試：變暗")] void TestOn() => FadeTo(1f);
    [ContextMenu("測試：還原")] void TestOff() => FadeTo(0f);
}