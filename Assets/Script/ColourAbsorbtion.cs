using System.Collections.Generic;
using UnityEngine;

// 顏色規則（純邏輯，任何腳本都可以直接呼叫）
//  1) Fever 結束後的「吸收表」：自己的主色 吸收 對手的主色 → 得到哪個顏色
//  2) 色彩技消耗顏色時，找「組合」（互補、三原色、三間色）
//
// 色彩模型：繪畫的 RYB。紅黃藍 = 原色，橙綠紫 = 二次色（橙 = 紅 + 黃、綠 = 黃 + 藍、紫 = 紅 + 藍）
// 粉紅等 = 特殊色
//
// 吸收表：
//   互補（紅↔綠、黃↔紫、藍↔橙）   → 直接得到對手的顏色
//   原色 吸 原色                     → 兩者混出的二次色      （紅 + 藍 = 紫）
//   二次色 吸 二次色                 → 兩者共同的原色        （橙 + 綠 = 黃）
//   二次色 吸 原色                   → 那個原色              （紫 吸 紅 = 紅）
//   原色 吸 含有自己的二次色         → 剩下的那個原色        （紅 吸 橙 = 黃）
//   特殊色                           → 跟互補一樣，直接得到對手的顏色
//   同色                             → 得到同一個顏色
public static class ColorAbsorption
{
    // 用 3 個位元表示含有哪些原色：紅 = 1、黃 = 2、藍 = 4
    static int Mask(ElementColor c)
    {
        switch (c)
        {
            case ElementColor.Red: return 1;
            case ElementColor.Yellow: return 2;
            case ElementColor.Blue: return 4;
            case ElementColor.Orange: return 1 | 2;
            case ElementColor.Green: return 2 | 4;
            case ElementColor.Purple: return 1 | 4;
            default: return 0;
        }
    }

    static ElementColor FromMask(int m)
    {
        switch (m)
        {
            case 1: return ElementColor.Red;
            case 2: return ElementColor.Yellow;
            case 4: return ElementColor.Blue;
            case 3: return ElementColor.Orange;
            case 6: return ElementColor.Green;
            case 5: return ElementColor.Purple;
            default: return ElementColor.None;
        }
    }

    public static bool IsPrimary(ElementColor c) { int m = Mask(c); return m == 1 || m == 2 || m == 4; }
    public static bool IsSecondary(ElementColor c) { int m = Mask(c); return m == 3 || m == 5 || m == 6; }
    public static bool IsSpecial(ElementColor c) => c != ElementColor.None && Mask(c) == 0;

    public static bool AreComplementary(ElementColor a, ElementColor b)
    {
        int ma = Mask(a), mb = Mask(b);
        return ma != 0 && mb != 0 && (ma & mb) == 0 && (ma | mb) == 7;
    }

    // 三色組合：三原色（紅黃藍）或 三間色（橙綠紫）
    public static bool IsTriad(ElementColor a, ElementColor b, ElementColor c)
    {
        if (a == b || b == c || a == c) return false;
        return (IsPrimary(a) && IsPrimary(b) && IsPrimary(c)) ||
               (IsSecondary(a) && IsSecondary(b) && IsSecondary(c));
    }

    // ---------- 吸收表 ----------
    // self 吸收 target，回傳得到的顏色；rule 是套用了哪一條規則（Debug / UI 用）
    public static ElementColor Absorb(ElementColor self, ElementColor target, out string rule)
    {
        if (target == ElementColor.None) { rule = "對手沒有顏色"; return ElementColor.None; }
        if (self == ElementColor.None) { rule = "自己沒有主色 → 直接拿對手的"; return target; }
        if (IsSpecial(self) || IsSpecial(target)) { rule = "特殊色 → 直接拿對手的"; return target; }
        if (self == target) { rule = "同色"; return target; }
        if (AreComplementary(self, target)) { rule = "互補 → 直接拿對手的"; return target; }

        int ms = Mask(self), mt = Mask(target);
        if (IsPrimary(self) && IsPrimary(target)) { rule = "原色 + 原色 → 混色"; return FromMask(ms | mt); }
        if (IsSecondary(self) && IsSecondary(target)) { rule = "二次色 + 二次色 → 共同原色"; return FromMask(ms & mt); }
        if (IsSecondary(self) && IsPrimary(target)) { rule = "二次色吸原色 → 那個原色"; return target; }

        // 剩下：原色吸「含有自己」的二次色（不含自己的已經在互補那條處理掉了）
        rule = "原色吸含有自己的二次色 → 剩下的原色";
        return FromMask(mt & ~ms);
    }

    public static ElementColor Absorb(ElementColor self, ElementColor target) => Absorb(self, target, out _);

    // ---------- 色彩技要消耗哪幾格 ----------
    // colors：可以消耗的顏色（依取得順序，最早的在前面）
    // 回傳要消耗的索引（指 colors 裡的位置）；數量不夠回傳 null
    //   1 色：最早取得的那個
    //   2 色：有互補組合就用互補，沒有就用最早的兩個
    //   3 色：有三原色 / 三間色就用；沒有就用「互補一組 + 最早的一個」；都沒有就用最早的三個
    public static int[] PickToConsume(IList<ElementColor> colors, int count, out string combo)
    {
        combo = "";
        int n = colors.Count;
        if (count <= 0 || n < count) return null;

        if (count == 1) { combo = "單色"; return new[] { 0 }; }

        if (count == 2)
        {
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    if (AreComplementary(colors[i], colors[j])) { combo = "互補"; return new[] { i, j }; }
            combo = "雙色";
            return new[] { 0, 1 };
        }

        if (count == 3)
        {
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    for (int k = j + 1; k < n; k++)
                        if (IsTriad(colors[i], colors[j], colors[k]))
                        {
                            combo = IsPrimary(colors[i]) ? "三原色" : "三間色";
                            return new[] { i, j, k };
                        }

            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    if (AreComplementary(colors[i], colors[j]))
                    {
                        for (int k = 0; k < n; k++)
                            if (k != i && k != j) { combo = "互補 + 單色"; return Sorted(i, j, k); }
                    }
            combo = "三色";
            return new[] { 0, 1, 2 };
        }

        // 超過 3 色：從最早的開始拿
        var idx = new int[count];
        for (int i = 0; i < count; i++) idx[i] = i;
        combo = $"{count} 色";
        return idx;
    }

    static int[] Sorted(int a, int b, int c)
    {
        var r = new[] { a, b, c };
        System.Array.Sort(r);
        return r;
    }

    // ---------- 顯示用 ----------
    public static Color ToColor(ElementColor c)
    {
        switch (c)
        {
            case ElementColor.Red: return new Color(0.90f, 0.20f, 0.20f);
            case ElementColor.Yellow: return new Color(0.98f, 0.85f, 0.20f);
            case ElementColor.Blue: return new Color(0.20f, 0.45f, 0.95f);
            case ElementColor.Orange: return new Color(0.98f, 0.55f, 0.15f);
            case ElementColor.Green: return new Color(0.25f, 0.75f, 0.35f);
            case ElementColor.Purple: return new Color(0.60f, 0.30f, 0.85f);
            case ElementColor.Pink: return new Color(0.98f, 0.55f, 0.75f);
            default: return new Color(0.2f, 0.2f, 0.2f, 0.5f);
        }
    }

    public static string ToChinese(ElementColor c)
    {
        switch (c)
        {
            case ElementColor.Red: return "紅";
            case ElementColor.Yellow: return "黃";
            case ElementColor.Blue: return "藍";
            case ElementColor.Orange: return "橙";
            case ElementColor.Green: return "綠";
            case ElementColor.Purple: return "紫";
            case ElementColor.Pink: return "粉紅";
            default: return "空";
        }
    }
}