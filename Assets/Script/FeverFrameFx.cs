using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Fever 流體邊框：進入 Fever 時淡入並開始播影片遮罩，Fever 結束時淡出
// 掛在 Canvas 底下那個全螢幕的 RawImage 上
public class FeverFrameFx : MonoBehaviour
{
    [Header("元件（留空會自動找同一個物件上的）")]
    public RawImage image;
    public VideoPlayer video;

    [Header("淡入淡出（秒）")]
    public float fadeIn = 0.25f;
    public float fadeOut = 0.5f;

    [Header("顏色")]
    [Tooltip("勾選：流體顏色用進入 Fever 那個角色的主色（藍、紅……）自動配色。取消：用材質上設定的顏色")]
    public bool useOwnerColor = true;
    [Tooltip("用主色配色時，亮部偏向的色相位移（0.05 = 稍微偏向旁邊的顏色）")]
    [Range(0f, 0.3f)] public float accentHueShift = 0.08f;

    [Header("Debug")]
    [Tooltip("勾選：把檢查結果印在 Console（前綴 [FeverFrame]），問題解決後可以取消")]
    public bool debugLog = true;
    float nextStatusLog;

    [Header("測試")]
    [Tooltip("勾選：不用進 Fever，一直顯示（調顏色、調材質用）。測完記得取消")]
    public bool alwaysOn = false;

    Material mat;
    FeverController fever;
    Coroutine fading;
    float alpha;

    static readonly int ColA = Shader.PropertyToID("_ColorA");
    static readonly int ColB = Shader.PropertyToID("_ColorB");
    static readonly int ColC = Shader.PropertyToID("_ColorC");
    static readonly int Intensity = Shader.PropertyToID("_Intensity");

    void Awake()
    {
        if (image == null) image = GetComponent<RawImage>();
        if (video == null) video = GetComponent<VideoPlayer>();
        if (image != null)
        {
            mat = new Material(image.material);      // 複製一份，不會改到專案裡的材質檔
            image.material = mat;
            image.raycastTarget = false;
        }
        SetAlpha(0f);
        if (video != null)
        {
            video.playOnAwake = false;
            video.errorReceived += (v, msg) => Log("影片錯誤：" + msg, true);
            video.prepareCompleted += v => Log($"影片準備完成：{v.width}x{v.height}，{v.length:F1} 秒，{v.frameRate:F0}fps");
            video.started += v => Log("影片開始播放");
        }
        DumpSetup();
    }

    void Log(string msg, bool warn = false)
    {
        if (!debugLog) return;
        if (warn) Debug.LogWarning("[FeverFrame] " + msg, this);
        else Debug.Log("[FeverFrame] " + msg, this);
    }

    // 一開始就把所有設定印出來，哪裡沒設好會直接標出來
    void DumpSetup()
    {
        if (!debugLog) return;
        Log($"元件：RawImage={(image ? "有" : "沒有！")}，VideoPlayer={(video ? "有" : "沒有！")}", image == null || video == null);
        if (image != null)
        {
            var rt = image.rectTransform.rect;
            Log($"RawImage：大小 {rt.width:F0}x{rt.height:F0}，Texture={(image.texture ? image.texture.name : "沒有！")}，" +
                $"材質={(image.material ? image.material.name : "沒有！")}，Shader={(image.material && image.material.shader ? image.material.shader.name : "沒有！")}，" +
                $"Canvas={(image.canvas ? image.canvas.name + "（" + image.canvas.renderMode + "）" : "找不到 Canvas！")}",
                image.texture == null || rt.width < 10 || rt.height < 10);
            if (image.material != null && image.material.shader != null && image.material.shader.name != "Purifier/FeverFluidFrame")
                Log("材質的 Shader 不是 Purifier/FeverFluidFrame，請檢查 M_FeverFluid", true);
        }
        if (video != null)
        {
            Log($"VideoPlayer：Source={video.source}，Clip={(video.clip ? video.clip.name : "沒有！")}，RenderMode={video.renderMode}，" +
                $"TargetTexture={(video.targetTexture ? video.targetTexture.name : "沒有！")}，Loop={video.isLooping}",
                video.clip == null || video.renderMode != UnityEngine.Video.VideoRenderMode.RenderTexture || video.targetTexture == null);
            if (image != null && video.targetTexture != null && image.texture != video.targetTexture)
                Log("RawImage 的 Texture 跟 VideoPlayer 的 Target Texture 不是同一張，請都拖 RT_FeverFrame", true);
        }
    }

    void Update()
    {
        if (!debugLog || alpha <= 0.001f || Time.unscaledTime < nextStatusLog) return;
        nextStatusLog = Time.unscaledTime + 1f;
        Log($"狀態：alpha={alpha:F2}，影片 isPlaying={(video ? video.isPlaying.ToString() : "無")}，" +
            $"isPrepared={(video ? video.isPrepared.ToString() : "無")}，frame={(video ? video.frame.ToString() : "無")}，" +
            $"Image.enabled={(image ? image.enabled.ToString() : "無")}，物件啟用={gameObject.activeInHierarchy}");
    }

    void Start()
    {
        fever = FeverController.Instance;
        if (fever != null)
        {
            fever.OnFeverStart += HandleStart;
            fever.OnFeverEnd += HandleEnd;
            Log("已連上 FeverController，等待 Fever 開始");
        }
        else Log("找不到 FeverController（場上要有掛 Fever Controller 的物件）！只能靠 Always On 測試", true);
        if (alwaysOn) Show(null);
    }

    void OnDestroy()
    {
        if (fever != null)
        {
            fever.OnFeverStart -= HandleStart;
            fever.OnFeverEnd -= HandleEnd;
        }
        if (mat != null) Destroy(mat);
    }

    void HandleStart(FighterStats owner, FighterStats target)
    {
        Log("收到 Fever 開始，owner=" + (owner ? owner.name : "無"));
        Show(owner);
    }

    void HandleEnd(FighterStats owner, FeverController.EndReason reason, int applied)
    {
        Log("收到 Fever 結束，原因=" + reason);
        if (!alwaysOn) Hide();
    }

    public void Show(FighterStats owner)
    {
        Log("Show() 被呼叫，開始淡入並播放影片");
        if (useOwnerColor && owner != null && mat != null) ApplyColors(FighterHUD.ToColor(owner.ownColor));
        if (video != null && !video.isPlaying) video.Play();
        StartFade(1f, fadeIn);
    }

    public void Hide()
    {
        StartFade(0f, fadeOut);
    }

    void ApplyColors(Color c)
    {
        float h, s, v;
        Color.RGBToHSV(c, out h, out s, out v);
        Color dark = Color.HSVToRGB(h, Mathf.Clamp01(s), v * 0.45f);
        Color mid = c;
        Color bright = Color.HSVToRGB(Mathf.Repeat(h + accentHueShift, 1f), s * 0.35f, 1f);
        mat.SetColor(ColA, dark);
        mat.SetColor(ColB, mid);
        mat.SetColor(ColC, bright);
    }

    void StartFade(float to, float time)
    {
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(Fade(to, time));
    }

    IEnumerator Fade(float to, float time)
    {
        float from = alpha, t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, t / Mathf.Max(0.01f, time)));
            yield return null;
        }
        SetAlpha(to);
        if (to <= 0f && video != null) video.Stop();
    }

    void SetAlpha(float a)
    {
        alpha = a;
        if (mat != null) mat.SetFloat(Intensity, a);
        if (image != null) image.enabled = a > 0.001f;       // 完全透明時不繪製，省效能
    }
}