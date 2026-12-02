using System.Collections.Generic;
using UnityEngine;

// 吸色色表：誰吸誰會得到什麼。內部用「原色成分」判斷（紅 / 黃 / 藍），不是螢幕 RGB 混色
public static class ColorTable
{
    const int R = 1, Y = 2, B = 4, ALL = 7;

    static bool TryBits(ElementColor c, out int bits)
    {
        switch (c)
        {
            case ElementColor.Red: bits = R; return true;
            case ElementColor.Yellow: bits = Y; return true;
            case ElementColor.Blue: bits = B; return true;
            case ElementColor.Green: bits = Y | B; return true;
            case ElementColor.Purple: bits = R | B; return true;
        }
        if (c.ToString() == "Orange") { bits = R | Y; return true; }   // 之後在 ElementColor 加了 Orange 就會自動生效
        bits = 0;
        return false;                                                  // 無色、特殊色（例如粉紅）：不能拆成原色
    }

    static ElementColor FromBits(int bits)
    {
        switch (bits)
        {
            case R: return ElementColor.Red;
            case Y: return ElementColor.Yellow;
            case B: return ElementColor.Blue;
            case Y | B: return ElementColor.Green;
            case R | B: return ElementColor.Purple;
            case R | Y:
                ElementColor o;
                return System.Enum.TryParse("Orange", out o) ? o : ElementColor.None;
        }
        return ElementColor.None;
    }

    static int Count(int bits)
    {
        int n = 0;
        for (; bits != 0; bits >>= 1) n += bits & 1;
        return n;
    }

    // 可能得到的顏色。第一個是色表的主結果；兩原色互吸時，第二個是「直接吸走」對方的顏色
    public static List<ElementColor> Possible(ElementColor self, ElementColor other)
    {
        var res = new List<ElementColor>();
        if (other == ElementColor.None || self == other) return res;     // 同色：沒有收穫

        int a, b;
        bool sa = TryBits(self, out a);
        bool sb = TryBits(other, out b);

        if (!sa || !sb) { res.Add(other); return res; }                  // 特殊色：直接吸
        if ((a | b) == ALL && (a & b) == 0) { res.Add(other); return res; }   // 補色：直接吸

        int na = Count(a), nb = Count(b);

        if (na == 1 && nb == 1)                  // 原色吸原色：混出間色（也可能直接吸走對方的原色）
        {
            var mix = FromBits(a | b);
            if (mix != ElementColor.None) res.Add(mix);
            res.Add(other);
        }
        else if (na == 2 && nb == 2)             // 間色吸間色：共同的原色
        {
            var common = FromBits(a & b);
            if (common != ElementColor.None) res.Add(common);
        }
        else if (na == 2 && nb == 1)             // 間色吸原色：被稀釋，只得原色
        {
            res.Add(other);
        }
        else if (na == 1 && nb == 2)             // 原色吸間色：把自己那份吸走，剩下另一個原色
        {
            var rest = FromBits(b & ~a);
            if (rest != ElementColor.None) res.Add(rest);
        }
        return res;
    }

    // 擲一次：有兩種可能時，directChance 的機率拿「直接吸走的那個」，否則拿混色
    public static ElementColor Roll(ElementColor self, ElementColor other, float directChance)
    {
        var pool = Possible(self, other);
        if (pool.Count == 0) return ElementColor.None;
        if (pool.Count == 1) return pool[0];
        return Random.value < directChance ? pool[1] : pool[0];
    }
}