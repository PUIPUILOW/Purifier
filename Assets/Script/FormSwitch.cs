using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

// 角色外觀切換：變身前 / 變身後兩套材質。
// 給 Timeline 的 Signal 呼叫 ToTransformed()。變身後不會自動換回，要換回請呼叫 ToNormal()
public class FormSwitcher : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public Renderer renderer;
        [Tooltip("變身前的材質（每個材質槽一個）")]
        public Material[] normal;
        [Tooltip("變身後的材質。只改有變的那幾個槽，沒變的保持和「變身前」一樣")]
        public Material[] transformed;
    }

    public List<Part> parts = new List<Part>();

    [Header("自動設定（編輯器用）：元件標題列右鍵 → ★ 自動設定")]
    [Tooltip("變身後材質 / 貼圖的名稱後綴，用逗號分隔，第一個是新建材質時用的。例：Body → Body_After")]
    public string afterSuffixes = "_After,_after,_Transformed,_變身後";
    [Tooltip("找不到變身後的材質時，自動複製一份並配對貼圖")]
    public bool createMissing = true;

    public bool debugLog = true;

    public bool IsTransformed { get; private set; }

    void Awake()
    {
        Apply(false);          // 不管場景存檔時是什麼外觀，開始遊戲一定是變身前
        CheckSetup();
    }

    // ----- 給 Timeline 的 Signal Receiver 呼叫 -----
    public void ToTransformed()
    {
        Apply(true);
        if (debugLog) Debug.Log($"[Form] {name}：換成變身後的外觀", this);
    }

    public void ToNormal()
    {
        Apply(false);
        if (debugLog) Debug.Log($"[Form] {name}：換回變身前的外觀", this);
    }

    void Apply(bool transformed)
    {
        IsTransformed = transformed;
        foreach (var p in parts)
        {
            if (p == null || p.renderer == null) continue;
            var set = transformed ? p.transformed : p.normal;
            if (set == null || set.Length == 0) continue;
            p.renderer.sharedMaterials = set;
        }
    }

    static bool Same(Material[] a, Material[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    // 開始時檢查設定有沒有問題
    void CheckSetup()
    {
        if (parts.Count == 0)
        {
            Debug.LogWarning($"[Form] {name}：Parts 是空的。元件標題列右鍵 →「★ 自動設定」", this);
            return;
        }

        int changed = 0;
        foreach (var p in parts)
            if (p != null && p.renderer != null && !Same(p.normal, p.transformed)) changed++;

        if (changed == 0)
            Debug.LogWarning($"[Form] {name}：所有部位的「變身前」和「變身後」材質都一樣，變身時看不出變化。請執行「★ 自動設定」，或在 Parts 裡替換 Transformed 的材質", this);
        else if (debugLog)
            Debug.Log($"[Form] {name}：開始時是變身前的外觀（{changed} 個部位有設定變身後的材質）", this);
    }

    // ---------- 編輯器便利功能 ----------
    // 預覽：在編輯器裡直接看。看完請按「預覽：變身前」換回來
    [ContextMenu("預覽：變身後")] void PreviewTransformed() { Apply(true); Dirty(); }
    [ContextMenu("預覽：變身前")] void PreviewNormal() { Apply(false); Dirty(); }

    [ContextMenu("清空列表")]
    void ClearParts() { parts.Clear(); Dirty(); }

    void Dirty()
    {
#if UNITY_EDITOR
        if (Application.isPlaying) return;
        EditorUtility.SetDirty(this);
        foreach (var p in parts)
            if (p != null && p.renderer != null) EditorUtility.SetDirty(p.renderer);
#endif
    }

#if UNITY_EDITOR
    [ContextMenu("★ 自動設定（推薦）：自動辨識前 / 後，缺的自動複製並配對貼圖")]
    void AutoSetup()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[Form] 請先停止 Play 再執行自動設定", this);
            return;
        }

        var suffixes = Suffixes();
        if (suffixes.Length == 0)
        {
            Debug.LogWarning("[Form] After Suffixes 是空的，請填入後綴（例如 _After）", this);
            return;
        }

        var root = GetComponentInParent<FighterStats>();
        var scope = root != null ? root.transform : transform;

        parts.Clear();
        var cache = new Dictionary<Material, Material>();
        int found = 0, made = 0, texHit = 0, missing = 0, total = 0;
        var log = new System.Text.StringBuilder();

        foreach (var r in scope.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

            var cur = r.sharedMaterials;
            var normal = new Material[cur.Length];
            var after = new Material[cur.Length];

            for (int i = 0; i < cur.Length; i++)
            {
                var m = cur[i];
                if (m == null) continue;
                total++;

                string used;
                if (EndsWithSuffix(m.name, suffixes, out used))
                {
                    // 目前身上是變身後的材質：把原本的材質找出來當「變身前」
                    after[i] = m;
                    string baseName = m.name.Substring(0, m.name.Length - used.Length);
                    normal[i] = FindMaterial(baseName);
                    if (normal[i] == null)
                    {
                        normal[i] = m;
                        missing++;
                        log.AppendLine($"　找不到變身前的「{baseName}」（部位 {r.name}），這一格兩邊會一樣");
                    }
                    else found++;
                }
                else
                {
                    normal[i] = m;

                    Material a;
                    if (!cache.TryGetValue(m, out a))
                    {
                        a = FindAfterMaterial(m.name, suffixes);
                        if (a != null) found++;
                        else if (createMissing)
                        {
                            int tex;
                            a = CreateAfter(m, suffixes, out tex);
                            made++;
                            texHit += tex;
                            log.AppendLine($"　新建「{a.name}」，自動配對到 {tex} 張貼圖");
                        }
                        cache[m] = a;
                    }

                    if (a == null) { after[i] = m; missing++; }
                    else after[i] = a;
                }
            }

            parts.Add(new Part { renderer = r, normal = normal, transformed = after });
        }

        Apply(false);           // 讓編輯器裡的角色回到變身前的樣子
        Dirty();
        AssetDatabase.SaveAssets();

        string hint = (made > 0 && texHit == 0)
            ? "\n新建的材質貼圖還是原本的：到各個 Materials_After 資料夾，把新建的 _After 材質換上變身後的貼圖就好（每個材質只要換一次）。"
            : "";
        Debug.Log($"[Form] 自動設定完成：{parts.Count} 個部位、{total} 個材質槽。找到現成的 {found}、新建 {made}（貼圖自動配對 {texHit} 張）、沒配到 {missing}。\n{log}{hint}", this);
    }

    string[] Suffixes()
    {
        var list = new List<string>();
        foreach (var s in afterSuffixes.Split(','))
        {
            var t = s.Trim();
            if (t.Length > 0) list.Add(t);
        }
        return list.ToArray();
    }

    static bool EndsWithSuffix(string n, string[] suffixes, out string used)
    {
        foreach (var s in suffixes)
        {
            if (n.Length > s.Length && n.EndsWith(s)) { used = s; return true; }
        }
        used = null;
        return false;
    }

    // 依名字找材質：先找獨立的 .mat，再找藏在模型（FBX）裡的材質
    static Material FindMaterial(string name)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Material " + name))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetExtension(p).ToLower() != ".mat") continue;
            if (Path.GetFileNameWithoutExtension(p) != name) continue;
            return AssetDatabase.LoadAssetAtPath<Material>(p);
        }

        foreach (var guid in AssetDatabase.FindAssets("t:Model"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
            {
                var mat = o as Material;
                if (mat != null && mat.name == name) return mat;
            }
        }
        return null;
    }

    static Material FindAfterMaterial(string baseName, string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            var m = FindMaterial(baseName + s);
            if (m != null) return m;
        }
        return null;
    }

    static Texture FindTexture(string baseName, string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            string want = baseName + s;
            foreach (var guid in AssetDatabase.FindAssets(want + " t:Texture"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == want)
                    return AssetDatabase.LoadAssetAtPath<Texture>(p);
            }
        }
        return null;
    }

    // 複製材質存成「原名_After」，材質裡的每張貼圖，找得到「貼圖名_After」就自動換上
    static Material CreateAfter(Material src, string[] suffixes, out int texHit)
    {
        texHit = 0;

        string srcPath = AssetDatabase.GetAssetPath(src);
        string dir = "Assets";
        if (!string.IsNullOrEmpty(srcPath) && srcPath.StartsWith("Assets/"))
            dir = Path.GetDirectoryName(srcPath).Replace('\\', '/');

        string outDir = dir + "/Materials_After";
        if (!AssetDatabase.IsValidFolder(outDir)) AssetDatabase.CreateFolder(dir, "Materials_After");

        string newName = src.name + suffixes[0];
        var copy = new Material(src) { name = newName };

        foreach (var prop in copy.GetTexturePropertyNames())
        {
            var tex = copy.GetTexture(prop);
            if (tex == null) continue;
            var alt = FindTexture(tex.name, suffixes);
            if (alt != null)
            {
                copy.SetTexture(prop, alt);
                texHit++;
            }
        }

        string path = AssetDatabase.GenerateUniqueAssetPath(outDir + "/" + newName + ".mat");
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }
#endif
}