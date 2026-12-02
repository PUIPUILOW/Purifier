using UnityEngine;

public static class ElementColorUtil
{
    public static Color ToColor(ElementColor c)
    {
        switch (c)
        {
            case ElementColor.Blue: return new Color(0.25f, 0.55f, 1f);
            case ElementColor.Red: return new Color(1f, 0.3f, 0.3f);
            case ElementColor.Green: return new Color(0.3f, 0.9f, 0.4f);
            case ElementColor.Yellow: return new Color(1f, 0.9f, 0.3f);
            case ElementColor.Purple: return new Color(0.7f, 0.4f, 1f);
            default: return Color.white;
        }
    }
}