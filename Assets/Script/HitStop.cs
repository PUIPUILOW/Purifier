using System.Collections;
using UnityEngine;

public class HitStop : MonoBehaviour
{
    private static HitStop instance;
    private float endTime;            // 凍結到這個時間點為止（真實時間）
    private Coroutine running;

    // frames 以 60fps 計算。已經在凍結中時，只會「延長」，不會被較短的凍結縮短
    public static void Do(int frames, float fps = 60f)
    {
        if (frames <= 0) return;
        if (instance == null)
            instance = new GameObject("HitStop").AddComponent<HitStop>();
        instance.Begin(frames / fps);
    }

    void Begin(float duration)
    {
        float newEnd = Time.unscaledTime + duration;
        if (running != null && newEnd <= endTime) return;   // 已經有更長的凍結，不要縮短它
        endTime = newEnd;
        if (running == null) running = StartCoroutine(Routine());
    }

    IEnumerator Routine()
    {
        Time.timeScale = 0f;
        while (Time.unscaledTime < endTime) yield return null;
        Time.timeScale = 1f;
        running = null;
    }

    void OnDisable() { Time.timeScale = 1f; }
}