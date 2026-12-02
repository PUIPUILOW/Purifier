using UnityEngine;

// 控制「運鏡動畫」：出場前歸回第 0 幀，鏡頭切過去之後才開始播
public class ShotPlayer : MonoBehaviour
{
    [Tooltip("負責運鏡的舊版 Animation 元件。可以在機位自己身上，也可以在它的父物件（例如擺臂 Pivot）。留空會往上找")]
    public Animation anim;
    [Tooltip("要播的 clip。留空 = 使用 Animation 元件的預設 clip")]
    public AnimationClip clip;
    public float speed = 1f;
    public bool debugLog = true;

    private string clipName;
    private bool ready;

    public float Length => clip != null ? clip.length : 0f;

    void Awake()
    {
        if (anim == null) anim = GetComponentInParent<Animation>();
        if (anim == null)
        {
            Debug.LogWarning($"[Shot] 「{name}」找不到 Animation 元件（要用舊版的 Animation，不是 Animator）", this);
            return;
        }

        if (clip == null) clip = anim.clip;
        if (clip == null)
            foreach (AnimationState s in anim) { clip = s.clip; break; }
        if (clip == null)
        {
            Debug.LogWarning($"[Shot] 「{name}」的 Animation 元件裡沒有任何 clip，請先用 Animation 視窗建立運鏡動畫", this);
            return;
        }
        if (!clip.legacy)
        {
            Debug.LogWarning($"[Shot] clip「{clip.name}」沒有標記 Legacy，舊版 Animation 元件不能播。" +
                             "修法：Project 選中這個 clip → Inspector 右上角 ⋮ → Debug → 勾選 Legacy", this);
            return;
        }

        clipName = clip.name;
        if (anim[clipName] == null) anim.AddClip(clip, clipName);
        anim[clipName].wrapMode = WrapMode.ClampForever;      // 播完停在最後一格
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        ready = true;

        if (debugLog) Debug.Log($"[Shot] 「{name}」運鏡 clip「{clipName}」長度={clip.length:F2}s", this);
        Prepare();                                            // 一開始就待在第 0 幀的姿勢
    }

    // 歸回第 0 幀的姿勢並停住（交接前呼叫，Pose 鏡頭飛過去的目標就是這個姿勢）
    public void Prepare()
    {
        if (!ready) return;
        anim.Stop();
        var st = anim[clipName];
        st.time = 0f;
        st.weight = 1f;
        st.enabled = true;
        anim.Sample();
        st.enabled = false;
    }

    // 開始播放
    public void Play()
    {
        if (!ready) return;
        var st = anim[clipName];
        st.time = 0f;
        st.speed = speed;
        st.weight = 1f;
        anim.Play(clipName);
        if (debugLog) Debug.Log($"[Shot] 「{name}」開始播放運鏡", this);
    }
}