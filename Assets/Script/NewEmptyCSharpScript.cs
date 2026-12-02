#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// 診斷用：檢查每個 clip 的曲線路徑，在這個角色身上找不找得到對應的骨頭
public class ClipPathCheck : MonoBehaviour
{
    public string keywords = "jaw,brow,chin,spine.006,head";   // 這些關鍵字的曲線會優先列出
    public int maxMissingToList = 30;
    public string onlyClipContains = "";                      // 只檢查名稱含這個字的 clip，空白 = 全部

    [ContextMenu("檢查 clip 路徑")]
    void Check()
    {
        var anim = GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null)
        {
            Debug.LogWarning("[PathCheck] 找不到 Animator 或 Animator Controller", this);
            return;
        }

        Transform root = anim.transform;
        var byName = new Dictionary<string, List<Transform>>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!byName.TryGetValue(t.name, out var list)) byName[t.name] = list = new List<Transform>();
            list.Add(t);
        }
        var keys = keywords.ToLower().Split(',');

        foreach (var clip in anim.runtimeAnimatorController.animationClips)
        {
            if (onlyClipContains.Length > 0 && !clip.name.Contains(onlyClipContains)) continue;

            var paths = new HashSet<string>();
            foreach (var b in AnimationUtility.GetCurveBindings(clip)) paths.Add(b.path);

            var missing = new List<string>();
            var keyHits = new List<string>();
            foreach (var p in paths)
            {
                bool found = p == "" || root.Find(p) != null;
                string leaf = p.Substring(p.LastIndexOf('/') + 1);
                bool isKey = false;
                foreach (var k in keys) if (k.Trim().Length > 0 && leaf.ToLower().Contains(k.Trim())) isKey = true;

                if (!found) missing.Add(p);
                if (isKey) keyHits.Add($"  {(found ? "✔ 找得到" : "✘ 找不到")}  {p}");
            }

            var sb = new StringBuilder();
            sb.AppendLine($"[PathCheck] clip「{clip.name}」：曲線路徑共 {paths.Count} 條，找不到對應骨頭的有 {missing.Count} 條");

            if (keyHits.Count > 0)
            {
                sb.AppendLine("— 頭/臉部相關的曲線 —");
                foreach (var h in keyHits) sb.AppendLine(h);
            }

            if (missing.Count > 0)
            {
                sb.AppendLine("— 找不到的路徑（以及角色身上同名骨頭實際在哪）—");
                missing.Sort();
                for (int i = 0; i < Mathf.Min(maxMissingToList, missing.Count); i++)
                {
                    string leaf = missing[i].Substring(missing[i].LastIndexOf('/') + 1);
                    string actual = "角色身上沒有同名骨頭";
                    if (byName.TryGetValue(leaf, out var found))
                        actual = "角色上的實際路徑：" + string.Join(" 或 ", found.ConvertAll(t => PathOf(t, root)));
                    sb.AppendLine($"  ✘ {missing[i]}\n      → {actual}");
                }
            }
            Debug.Log(sb.ToString(), this);
        }
    }

    static string PathOf(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (var c = t; c != null && c != root; c = c.parent) parts.Insert(0, c.name);
        return string.Join("/", parts);
    }
}
#endif