using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FighterHUD : MonoBehaviour
{
    public FighterStats stats;

    [Header("Bars (Image Type = Filled)")]
    public Image hpFill;
    public Image hpTrail;          // 可選：被打後慢慢追上的延遲白條
    public Image whitenFill;

    [Header("Texts (TextMeshPro，都是可選)")]
    public TMP_Text hpText;        // 例如 "850 / 1000"
    public TMP_Text whitenText;    // 例如 "300 / 999"
    public TMP_Text stateText;     // 狀態提示，吸色模式時顯示 ABSORB

    // 一個色彩格 = 一組 Image（大塊、圓圈……都可以放），全部會一起變成這一格的顏色
    [System.Serializable]
    public class SlotGroup
    {
        [Tooltip("這一格要上色的所有 Image（大塊、圓圈、邊框發光……想放幾個都可以）")]
        public Image[] images;
    }

    [Header("Color Slots（一格一組，每組可放多個 Image）")]
    public SlotGroup[] colourSlots = new SlotGroup[FighterStats.SlotCount];
    [Tooltip("沒有顏色時，每個 Image 變成這個顏色")]
    public Color emptySlotColor = new Color(1f, 1f, 1f, 0.15f);

    [Header("舊欄位（以前拖的單張 Image，可以留著，也可以清空；有放的話一樣會上色）")]
    public Image[] slotImages = new Image[FighterStats.SlotCount];

    [Header("Trail")]
    public float trailDelay = 0.4f;
    public float trailSpeed = 1.2f;

    private float hpTarget = 1f, trailValue = 1f, trailTimer;

    void OnValidate()
    {
        // 保證組數 = 格子數，不用手動調 Size
        if (colourSlots == null || colourSlots.Length != FighterStats.SlotCount)
        {
            var old = colourSlots;
            colourSlots = new SlotGroup[FighterStats.SlotCount];
            for (int i = 0; i < colourSlots.Length; i++)
                colourSlots[i] = (old != null && i < old.Length && old[i] != null) ? old[i] : new SlotGroup();
        }
    }

    void Start()
    {
        stats.OnHpChanged += HandleHp;
        stats.OnWhitenChanged += HandleWhiten;
        stats.OnSlotsChanged += RefreshSlots;
        stats.OnWhitenFull += HandleAbsorbStart;

        HandleHp(stats.CurrentHp, stats.maxHp);
        HandleWhiten(stats.Whiten, FighterStats.MaxWhiten);
        RefreshSlots();
        trailValue = hpTarget;
        if (stateText) stateText.text = "";
    }

    void OnDestroy()
    {
        if (stats == null) return;
        stats.OnHpChanged -= HandleHp;
        stats.OnWhitenChanged -= HandleWhiten;
        stats.OnSlotsChanged -= RefreshSlots;
        stats.OnWhitenFull -= HandleAbsorbStart;
    }

    void HandleHp(int cur, int max)
    {
        hpTarget = (float)cur / max;
        if (hpFill) hpFill.fillAmount = hpTarget;
        if (hpText) hpText.text = $"{cur} / {max}";
        trailTimer = trailDelay;
    }

    void HandleWhiten(int cur, int max)
    {
        if (whitenFill) whitenFill.fillAmount = (float)cur / max;
        if (whitenText) whitenText.text = $"{cur} / {max}";
    }

    void HandleAbsorbStart()
    {
        if (stateText) stateText.text = "ABSORB!";
    }

    void RefreshSlots()
    {
        for (int i = 0; i < stats.slots.Length; i++)
        {
            var c = stats.slots[i];
            Color col = c == ElementColor.None ? emptySlotColor : ToColor(c);

            // 新：這一格的整組 Image
            if (colourSlots != null && i < colourSlots.Length && colourSlots[i] != null && colourSlots[i].images != null)
                foreach (var img in colourSlots[i].images)
                    if (img != null) img.color = col;

            // 舊：單張 Image（相容舊場景）
            if (slotImages != null && i < slotImages.Length && slotImages[i] != null)
                slotImages[i].color = col;
        }
    }

    void Update()
    {
        // 吸色結束後清掉提示文字
        if (stateText && !stats.IsAbsorbing && stateText.text != "")
            stateText.text = "";

        if (hpTrail == null) return;
        if (trailValue < hpTarget) trailValue = hpTarget;
        else if (trailTimer > 0f) trailTimer -= Time.unscaledDeltaTime;
        else trailValue = Mathf.MoveTowards(trailValue, hpTarget, trailSpeed * Time.unscaledDeltaTime);
        hpTrail.fillAmount = trailValue;
    }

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