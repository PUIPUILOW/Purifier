using UnityEngine;

public class PerfOverlay : MonoBehaviour
{
    public KeyCode toggleKey = KeyCode.F3;

    private bool show = true;
    private float acc, worst, timer;
    private int frames;
    private float fps, avgMs, worstMs;
    private GUIStyle style;

    void Update()
    {
        if (Input.GetKeyDown(toggleKey)) show = !show;

        float dt = Time.unscaledDeltaTime;
        acc += dt; frames++; timer += dt;
        if (dt > worst) worst = dt;

        if (timer >= 0.5f)
        {
            fps = frames / acc;
            avgMs = acc / frames * 1000f;
            worstMs = worst * 1000f;
            acc = 0f; frames = 0; worst = 0f; timer = 0f;
        }
    }

    void OnGUI()
    {
        if (!show) return;
        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.RoundToInt(Screen.height / 45f);
        style.normal.textColor = Color.yellow;

        GUI.Label(new Rect(10f, 10f, Screen.width, Screen.height / 15f),
            $"FPS {fps:F0}　平均 {avgMs:F1}ms　最慢一幀 {worstMs:F0}ms　解析度 {Screen.width}x{Screen.height}　timeScale {Time.timeScale:F2}", style);
    }
}