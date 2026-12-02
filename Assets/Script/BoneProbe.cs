using System.Collections.Generic;
using UnityEngine;

// 診斷用：掛在「出問題的那個角色」上（被吸方就掛被吸方）
public class BoneProbe : MonoBehaviour
{
    public string nameContains = "jaw";
    public float angleThreshold = 3f;       // 旋轉偏離預設，和上次印出的差距超過這個角度才印
    public float positionThreshold = 0.002f;
    public float scaleThreshold = 0.02f;
    public int maxLinesPerClip = 80;

    class Entry
    {
        public Transform t;
        public Vector3 restPos, restScale;
        public Quaternion restRot;
        public float lastAngle, lastDPos, lastDScale;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private Animator anim;
    private string lastClip = "";
    private int lines;
    private int lastFrame = -1;

    void Start()
    {
        anim = GetComponentInChildren<Animator>();
        var desc = new List<string>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.ToLower().Contains(nameContains.ToLower())) continue;
            entries.Add(new Entry
            {
                t = t,
                restPos = t.localPosition,
                restRot = t.localRotation,
                restScale = t.localScale
            });
            desc.Add($"{t.name}（預設 旋轉={t.localEulerAngles} 位置={t.localPosition} 縮放={t.localScale}）");
        }
        Debug.Log($"[Probe] 找到 {entries.Count} 根名稱含「{nameContains}」的骨頭：{string.Join("、", desc)}", this);
    }

    // LateUpdate：讀的是 Animator 這一幀已經算完的結果
    void LateUpdate()
    {
        if (anim == null || entries.Count == 0) return;
        var infos = anim.GetCurrentAnimatorClipInfo(0);
        if (infos.Length == 0) return;

        var clip = infos[0].clip;
        if (clip.name != lastClip)
        {
            lastClip = clip.name;
            lines = 0;
            lastFrame = -1;
            foreach (var e in entries) { e.lastAngle = 0f; e.lastDPos = 0f; e.lastDScale = 0f; }
            Debug.Log($"[Probe] ===== 切換到 clip「{clip.name}」長度={clip.length:F2}s 幀率={clip.frameRate} =====", this);
        }

        float normalized = anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
        float timeInClip = (normalized - Mathf.Floor(normalized)) * clip.length;
        int frame = Mathf.FloorToInt(timeInClip * clip.frameRate);
        if (frame == lastFrame) return;
        lastFrame = frame;

        foreach (var e in entries)
        {
            float angle = Quaternion.Angle(e.restRot, e.t.localRotation);
            float dPos = Vector3.Distance(e.restPos, e.t.localPosition);
            float dScale = (e.t.localScale - e.restScale).magnitude;

            bool changed = Mathf.Abs(angle - e.lastAngle) >= angleThreshold
                        || Mathf.Abs(dPos - e.lastDPos) >= positionThreshold
                        || Mathf.Abs(dScale - e.lastDScale) >= scaleThreshold;
            if (!changed && frame != 0) continue;
            if (lines++ >= maxLinesPerClip) return;

            e.lastAngle = angle; e.lastDPos = dPos; e.lastDScale = dScale;
            Debug.Log($"[Probe] 「{clip.name}」第 {frame} 幀（{timeInClip:F2}s）{e.t.name}：" +
                      $"旋轉偏離預設={angle:F1}°　位置偏離={dPos:F4}　縮放差={dScale:F3}　" +
                      $"(旋轉={e.t.localEulerAngles}　縮放={e.t.localScale})", e.t);
        }
    }
}