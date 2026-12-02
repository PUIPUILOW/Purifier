using UnityEngine;
using UnityEditor;

[ExecuteInEditMode]
public class AnimationPreviewer : MonoBehaviour
{
    [Header("動畫設定")]
    public AnimationClip targetClip;

    [Header("預覽控制 (以格數 Frame 計算)")]
    [Tooltip("目前的影格")]
    public int currentFrame = 0;

    [Tooltip("動畫總格數（預設 60fps）")]
    public float frameRate = 60f;

    [Range(0f, 1f)]
    [HideInInspector]
    public float previewNormalizedTime = 0f;

    void Update()
    {
        if (!Application.isPlaying && targetClip != null)
        {
            // 根據總格數計算當前秒數
            float totalFrames = targetClip.length * frameRate;
            if (totalFrames > 0)
            {
                previewNormalizedTime = Mathf.Clamp01((float)currentFrame / totalFrames);
                float currentTime = previewNormalizedTime * targetClip.length;
                targetClip.SampleAnimation(gameObject, currentTime);
            }
        }
    }
}

// ==========================================
// 自定義 Inspector 介面（在這裡加上加減按鈕）
// ==========================================
[CustomEditor(typeof(AnimationPreviewer))]
public class AnimationPreviewerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        // 繪製原本的變數欄位
        DrawDefaultInspector();

        AnimationPreviewer previewer = (AnimationPreviewer)target;

        if (previewer.targetClip != null)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("快速格數調整工具", EditorStyles.boldLabel);

            // 建立橫向按鈕排版
            EditorGUILayout.BeginHorizontal();

            // 減 5 格
            if (GUILayout.Button("- 5 格"))
            {
                previewer.currentFrame = Mathf.Max(0, previewer.currentFrame - 5);
            }
            // 減 1 格
            if (GUILayout.Button("- 1 格"))
            {
                previewer.currentFrame = Mathf.Max(0, previewer.currentFrame - 1);
            }
            // 加 1 格
            if (GUILayout.Button("+ 1 格"))
            {
                previewer.currentFrame++;
            }
            // 加 5 格
            if (GUILayout.Button("+ 5 格"))
            {
                previewer.currentFrame += 5;
            }

            EditorGUILayout.EndHorizontal();

            // 顯示當前總格數提示
            float maxFrames = previewer.targetClip.length * previewer.frameRate;
            EditorGUILayout.HelpBox($"當前影格: {previewer.currentFrame} / 總大約格數: {Mathf.Round(maxFrames)}", MessageType.Info);
        }
    }
}