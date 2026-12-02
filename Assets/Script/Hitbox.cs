using System.Collections.Generic;
using UnityEngine;

public class Hitbox : MonoBehaviour
{
    [Header("Attack Data（出招時會被招式表覆蓋）")]
    public int damage = 50;
    public int whitenGain = 80;
    public int hitStopFrames = 6;

    [Header("被打的反應（出招時會被招式表覆蓋）")]
    public PlayerCombat.HitReaction reaction = PlayerCombat.HitReaction.Normal;
    public Vector2 launchVelocity = new Vector2(5f, 9f);

    [Header("打擊特效（圖片放在 Assets/Resources/FX/ ，自動讀取，不用拖）")]
    [Tooltip("出招時會被招式表覆蓋。None = 沒有特效")]
    public PlayerCombat.HitFxStyle fxStyle = PlayerCombat.HitFxStyle.Medium;
    [Tooltip("出招時會被招式表覆蓋。特效大小倍率")]
    public float fxScaleMul = 1f;
    [Tooltip("圖片本身已經有顏色，保持白色 = 顯示原本的顏色。想換色再改這裡（會跟原圖相乘）")]
    public Color fxSpikeColor = Color.white;                         // 大塊尖刺
    public Color fxLineColor = Color.white;                          // 放射線
    public Color fxStarColor = Color.white;                          // 四角星
    public float fxScale = 2f;                                       // 特效大小（世界單位）
    public int fxFps = 12;                                           // 幀率，越低越有「幀數少」的感覺
    public float fxLifetime = 0.25f;                                 // 持續秒數（0.25 秒 × 12fps = 3 格）
    public int fxStarCount = 3;
    public float fxTowardCamera = 0.5f;                              // 往鏡頭方向挪多少，避免被角色擋住
    public int fxSortingOrder = 100;

    [Header("大衝擊特效 Impact（Hit Fx 選 Impact 才會用到）")]
    public Color fxSwirlColor = Color.white;                        // 漩渦環
    public Color fxBoltColor = Color.white;                         // 閃電撕裂
    public Color fxDarkColor = new Color(0.04f, 0.04f, 0.07f, 1f);  // 閃電後面的黑色雙影
    public Color fxSparkColor = Color.white;                        // 火花
    public float fxImpactScale = 3f;                                // 漩渦環大小（世界單位）
    public float fxBoltLength = 9f;                                 // 閃電長度（世界單位），越大越滿版
    public int fxBoltCount = 6;
    public int fxSparkCount = 16;
    public float fxImpactToward = 1.5f;                             // 往鏡頭挪多少，避免被場景擋住
    public float fxImpactShake = 0.3f;                              // 鏡頭震動強度，0 = 不震

    [Header("特效 Prefab（用 Particle System 做的特效，出招時會被招式表覆蓋）")]
    public GameObject fxPrefab;
    public float fxPrefabLife = 2f;

    [Header("進階特效（出招時會被招式表覆蓋，疊在普通特效上面）")]
    public PlayerCombat.SpecialFx specialFx = PlayerCombat.SpecialFx.None;
    public float specialScale = 1f;
    public Color specialColor = Color.white;

    private FighterStats ownerStats;
    private ComboTracker ownerCombo;
    private readonly HashSet<FighterStats> alreadyHit = new HashSet<FighterStats>();

    void Awake()
    {
        ownerStats = GetComponentInParent<FighterStats>();
        if (ownerStats == null)
            Debug.LogError($"{name}：找不到 FighterStats，Hitbox 必須放在角色底下！", this);
        else
            ownerCombo = ownerStats.GetComponent<ComboTracker>();
    }

    void OnEnable() => alreadyHit.Clear();

    void OnTriggerEnter(Collider other)
    {
        var targetStats = other.GetComponentInParent<FighterStats>();
        if (targetStats == null) return;
        if (targetStats == ownerStats) return;          // 不打到自己
        if (targetStats.IsDead) return;

        // 倒地 / 起身中無敵：不扣血、不算連擊、不停頓
        var targetKnock = targetStats.GetComponent<Knockdown>();
        if (targetKnock != null && targetKnock.Invincible) return;

        if (!alreadyHit.Add(targetStats)) return;       // 同一次開啟只打中一次

        // 連擊：每次有效命中 +1，白化值依連擊數放大
        float mult = ownerCombo != null ? ownerCombo.RegisterHit(targetStats) : 1f;

        targetStats.TakeDamage(damage);
        if (ownerStats != null) ownerStats.AddWhiten(Mathf.CeilToInt(whitenGain * mult));

        // 被打的人連擊中斷
        var targetCombo = targetStats.GetComponent<ComboTracker>();
        if (targetCombo != null) targetCombo.NotifyGotHit();

        var targetCombat = targetStats.GetComponent<PlayerCombat>();
        if (targetCombat != null) targetCombat.TakeHit(reaction, launchVelocity);

        // 打擊特效
        if (fxStyle != PlayerCombat.HitFxStyle.None)
        {
            Vector3 hitPoint = other.bounds.ClosestPoint(transform.position);
            float dirSign = 1f;
            if (ownerStats != null)
                dirSign = targetStats.transform.position.x >= ownerStats.transform.position.x ? 1f : -1f;
            SpawnHitFx(hitPoint, dirSign);
        }
        if (fxPrefab != null)
        {
            Vector3 pp = other.bounds.ClosestPoint(transform.position);
            float pd = 1f;
            if (ownerStats != null)
                pd = targetStats.transform.position.x >= ownerStats.transform.position.x ? 1f : -1f;
            SpawnFxPrefab(pp, pd);
        }
        if (specialFx != PlayerCombat.SpecialFx.None)
        {
            Vector3 sp = other.bounds.ClosestPoint(transform.position);
            float sd = 1f;
            if (ownerStats != null)
                sd = targetStats.transform.position.x >= ownerStats.transform.position.x ? 1f : -1f;
            SpawnSpecialFx(sp, sd);
        }

        HitStop.Do(hitStopFrames);
    }

    // ================= 特效圖片載入（打擊與槍口共用）=================
    // 圖片放在 Assets/Resources/FX/ 底下：
    //   FX_Spike_A/B/C、FX_Lines_A/B/C、FX_Star4
    //   FX_Muzzle_A/B/C、FX_Ring、FX_Spark（槍口特效用）
    static bool fxLoaded;
    public static Sprite[] SpikeSprites = new Sprite[0];
    public static Sprite[] LineSprites = new Sprite[0];
    public static Sprite[] MuzzleSprites = new Sprite[0];
    public static Sprite[] SwirlSprites = new Sprite[0];
    public static Sprite[] SplatSprites = new Sprite[0];
    public static Sprite[] BoltSprites = new Sprite[0];
    public static Sprite StarSprite, RingSprite, SparkSprite, SlashSprite, StreakSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { fxLoaded = false; }

    public static Sprite ToSprite(Texture2D t) { return ToSprite(t, new Vector2(0.5f, 0.5f)); }

    public static Sprite ToSprite(Texture2D t, Vector2 pivot)
    {
        if (t == null) return null;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot,
                             t.width, 0, SpriteMeshType.FullRect);      // 1 張圖寬 = 世界裡 1 單位
    }

    static Sprite[] LoadSet(string prefix, Vector2 pivot)
    {
        var list = new List<Sprite>();
        foreach (var suffix in new[] { "A", "B", "C" })
        {
            var s = ToSprite(Resources.Load<Texture2D>(prefix + suffix), pivot);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    public static void LoadFx()
    {
        if (fxLoaded) return;
        fxLoaded = true;
        var center = new Vector2(0.5f, 0.5f);
        SpikeSprites = LoadSet("FX/FX_Spike_", center);
        LineSprites = LoadSet("FX/FX_Lines_", center);
        MuzzleSprites = LoadSet("FX/FX_Muzzle_", new Vector2(0.06f, 0.5f));   // 槍口在圖的左邊
        SwirlSprites = LoadSet("FX/FX_Swirl_", center);
        SplatSprites = LoadSet("FX/FX_Splat_", center);
        BoltSprites = LoadSet("FX/FX_Bolt_", new Vector2(0f, 0.5f));          // 閃電從圖的左端射出
        StarSprite = ToSprite(Resources.Load<Texture2D>("FX/FX_Star4"));
        RingSprite = ToSprite(Resources.Load<Texture2D>("FX/FX_Ring"));
        SparkSprite = ToSprite(Resources.Load<Texture2D>("FX/FX_Spark"));
        SlashSprite = ToSprite(Resources.Load<Texture2D>("FX/FX_Slash"));
        StreakSprite = ToSprite(Resources.Load<Texture2D>("FX/FX_Streak"));
        if (SpikeSprites.Length == 0 && LineSprites.Length == 0 && StarSprite == null && MuzzleSprites.Length == 0)
            Debug.LogWarning("[HitFx] 找不到特效圖片。請把 FX_ 開頭的圖片放進 Assets/Resources/FX/ 資料夾");
    }

    void SpawnHitFx(Vector3 hitPoint, float dirSign)
    {
        LoadFx();
        if (fxStyle == PlayerCombat.HitFxStyle.Impact)
        {
            if (SwirlSprites.Length > 0 && BoltSprites.Length > 0) { SpawnImpactFx(hitPoint, dirSign); return; }
            Debug.LogWarning("[HitFx] Impact 需要 FX_Swirl_A/B/C 和 FX_Bolt_A/B/C，請放進 Assets/Resources/FX/");
        }
        if (SpikeSprites.Length == 0 && LineSprites.Length == 0 && StarSprite == null) return;

        var cam = Camera.main;
        Vector3 p = hitPoint;
        Quaternion face = Quaternion.identity;
        if (cam != null)
        {
            p += (cam.transform.position - p).normalized * fxTowardCamera;
            face = cam.transform.rotation;
        }

        // 招式越重，特效越大；擊飛再放大一點
        float power = Mathf.Clamp01(damage / 120f);
        float size = fxScale * fxScaleMul * Mathf.Lerp(0.7f, 1.4f, power);
        if (reaction == PlayerCombat.HitReaction.Launch) size *= 1.3f;

        // 依特效種類決定要放哪些零件
        bool useSpike = true, useLines = true;
        int stars = fxStarCount;
        switch (fxStyle)
        {
            case PlayerCombat.HitFxStyle.Light: size *= 0.6f; useLines = false; stars = 1; break;
            case PlayerCombat.HitFxStyle.Medium: break;
            case PlayerCombat.HitFxStyle.Heavy: size *= 1.3f; stars = fxStarCount + 3; break;
        }

        var go = new GameObject("HitFx");
        go.transform.position = p;
        var fx = go.AddComponent<HitFxPlayer>();
        fx.Setup(fxFps, fxLifetime, face);

        if (useSpike && SpikeSprites.Length > 0)
            fx.AddPiece(HitFxPlayer.Kind.Spike, SpikeSprites, fxSpikeColor, size,
                        Random.Range(0f, 360f), Vector2.zero, 0f, fxSortingOrder);

        if (useLines && LineSprites.Length > 0)
            fx.AddPiece(HitFxPlayer.Kind.Lines, LineSprites, fxLineColor, size * 1.6f,
                        Random.Range(0f, 360f), Vector2.zero, 0f, fxSortingOrder + 1);

        if (StarSprite != null)
        {
            var one = new[] { StarSprite };
            for (int i = 0; i < stars; i++)
            {
                float ang = Random.Range(-65f, 65f) + (dirSign > 0 ? 0f : 180f);
                Vector2 vel = Quaternion.Euler(0f, 0f, ang) * Vector2.right * Random.Range(2.5f, 5f);
                fx.AddPiece(HitFxPlayer.Kind.Star, one, fxStarColor, fxScale * 0.22f * Random.Range(0.7f, 1.3f),
                            Random.Range(0f, 45f), vel, Random.Range(-120f, 120f), fxSortingOrder + 2);
            }
        }
    }

    // ================= 特效 Prefab：在打擊點生成，面向鏡頭 =================
    void SpawnFxPrefab(Vector3 hitPoint, float dirSign)
    {
        var cam = Camera.main;
        Vector3 p = hitPoint;
        Quaternion rot = Quaternion.identity;
        if (cam != null)
        {
            p += (cam.transform.position - p).normalized * fxTowardCamera;
            rot = cam.transform.rotation * Quaternion.Euler(0f, 0f, dirSign > 0 ? 0f : 180f);   // 打向左邊時整個轉 180 度
        }
        var inst = Instantiate(fxPrefab, p, rot);
        Destroy(inst, fxPrefabLife);
    }

    // ================= 大衝擊特效：漩渦環 + 滿版閃電撕裂 + 火花 =================
    void SpawnImpactFx(Vector3 hitPoint, float dirSign)
    {
        var cam = Camera.main;
        Vector3 p = hitPoint;
        Quaternion face = Quaternion.identity;
        if (cam != null)
        {
            p += (cam.transform.position - p).normalized * fxImpactToward;
            face = cam.transform.rotation;
        }

        float k = fxScaleMul;                       // 招式表的大小倍率
        int order = fxSortingOrder;

        var go = new GameObject("ImpactFx");
        go.transform.position = p;
        var fx = go.AddComponent<HitFxPlayer>();
        fx.Setup(15, 0.4f, face);                   // 15fps × 0.4 秒 = 6 格，一格一格跳

        // 1. 閃光：第一格整片亮一下
        if (SpikeSprites.Length > 0)
            fx.AddPiece(HitFxPlayer.Kind.Flash, SpikeSprites, Color.white, fxImpactScale * 2.4f * k,
                        Random.Range(0f, 360f), Vector2.zero, 0f, order + 8);

        // 2. 閃電撕裂：黑色雙影在後，彩色本體在前
        int n = Mathf.Max(0, fxBoltCount);
        float startAng = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float a = startAng + i * 360f / n + Random.Range(-18f, 18f);
            float len = fxBoltLength * k * Random.Range(0.55f, 1.1f);
            fx.AddPiece(HitFxPlayer.Kind.Bolt, BoltSprites, fxDarkColor, len * 1.06f, a + 3f,
                        Vector2.zero, 0f, order + 1, i);
            fx.AddPiece(HitFxPlayer.Kind.Bolt, BoltSprites, fxBoltColor, len, a,
                        Vector2.zero, 0f, order + 2, i + 1);
        }

        // 3. 漩渦環：外環 + 反方向轉的小環，每格換一張圖，有手繪的抖動感
        float sw = fxImpactScale * k;
        float spin = dirSign > 0 ? -260f : 260f;
        fx.AddPiece(HitFxPlayer.Kind.Swirl, SwirlSprites, fxDarkColor, sw * 1.12f, Random.Range(0f, 360f),
                    Vector2.zero, spin, order + 3);
        fx.AddPiece(HitFxPlayer.Kind.Swirl, SwirlSprites, fxSwirlColor, sw, Random.Range(0f, 360f),
                    Vector2.zero, spin, order + 4);
        fx.AddPiece(HitFxPlayer.Kind.Swirl, SwirlSprites, fxSwirlColor, sw * 0.55f, Random.Range(0f, 360f),
                    Vector2.zero, -spin * 1.3f, order + 5, 1);

        // 4. 中心尖刺
        if (SpikeSprites.Length > 0)
            fx.AddPiece(HitFxPlayer.Kind.Spike, SpikeSprites, fxSwirlColor, sw * 0.7f, Random.Range(0f, 360f),
                        Vector2.zero, 0f, order + 6);

        // 5. 火花：往四面八方高速射出
        if (SparkSprite != null)
        {
            var one = new[] { SparkSprite };
            for (int i = 0; i < fxSparkCount; i++)
            {
                float a = Random.Range(0f, 360f);
                Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(9f, 22f);
                fx.AddPiece(HitFxPlayer.Kind.Spark, one, fxSparkColor, 0.9f * k * Random.Range(0.7f, 1.4f),
                            a, v, 0f, order + 7);
            }
        }

        if (fxImpactShake > 0f) FightCamera.Shake(fxImpactShake, 0.12f);
    }

    // ================= 進階特效（每一招可以不同，疊在普通特效上）=================
    void SpawnSpecialFx(Vector3 hitPoint, float dirSign)
    {
        LoadFx();
        var cam = Camera.main;
        Vector3 p = hitPoint;
        Quaternion face = Quaternion.identity;
        if (cam != null)
        {
            p += (cam.transform.position - p).normalized * (fxTowardCamera + 0.2f);
            face = cam.transform.rotation;
        }

        float sc = fxScale * specialScale;
        float baseAng = dirSign > 0 ? 0f : 180f;          // 往打出去的方向
        int order = fxSortingOrder + 10;

        var go = new GameObject("SpecialFx");
        go.transform.position = p;
        var fx = go.AddComponent<HitFxPlayer>();
        fx.Setup(fxFps, 0.33f, face);

        switch (specialFx)
        {
            case PlayerCombat.SpecialFx.Shockwave:         // 兩圈衝擊環
                if (RingSprite != null)
                {
                    var r = new[] { RingSprite };
                    fx.AddPiece(HitFxPlayer.Kind.Ring, r, specialColor, sc * 1.6f, 0f, Vector2.zero, 0f, order);
                    fx.AddPiece(HitFxPlayer.Kind.Ring, r, specialColor, sc * 2.6f, 0f, Vector2.zero, 0f, order - 1);
                }
                break;

            case PlayerCombat.SpecialFx.SparkBurst:        // 碎片往四面八方炸開
                if (SparkSprite != null)
                {
                    var s = new[] { SparkSprite };
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 36f + Random.Range(-10f, 10f);
                        Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(6f, 11f);
                        fx.AddPiece(HitFxPlayer.Kind.Spark, s, specialColor, sc * 0.5f * Random.Range(0.8f, 1.3f), a, v, 0f, order);
                    }
                }
                break;

            case PlayerCombat.SpecialFx.StarShower:        // 星星往上方噴
                if (StarSprite != null)
                {
                    var s = new[] { StarSprite };
                    for (int i = 0; i < 8; i++)
                    {
                        float a = 90f + Random.Range(-55f, 55f);
                        Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(3f, 7f);
                        fx.AddPiece(HitFxPlayer.Kind.Star, s, specialColor, sc * 0.3f * Random.Range(0.7f, 1.3f),
                                    Random.Range(0f, 45f), v, Random.Range(-200f, 200f), order);
                    }
                }
                break;

            case PlayerCombat.SpecialFx.Slash:             // 一道月牙斬擊
                if (SlashSprite != null)
                {
                    float ang = baseAng + Random.Range(-35f, 35f);
                    fx.AddPiece(HitFxPlayer.Kind.Slash, new[] { SlashSprite }, specialColor, sc * 2.4f, ang, Vector2.zero, 0f, order);
                }
                break;

            case PlayerCombat.SpecialFx.CrossFlash:        // 十字閃光
                if (StarSprite != null)
                {
                    var s = new[] { StarSprite };
                    fx.AddPiece(HitFxPlayer.Kind.Spike, s, specialColor, sc * 3.2f, 0f, Vector2.zero, 0f, order);
                    fx.AddPiece(HitFxPlayer.Kind.Spike, s, specialColor, sc * 2.2f, 45f, Vector2.zero, 0f, order + 1);
                }
                break;

            case PlayerCombat.SpecialFx.SpeedLines:        // 往打出去的方向拉出速度線
                if (StreakSprite != null)
                {
                    var s = new[] { StreakSprite };
                    for (int i = 0; i < 4; i++)
                    {
                        float a = baseAng + Random.Range(-14f, 14f);
                        Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(7f, 12f);
                        fx.AddPiece(HitFxPlayer.Kind.Streak, s, specialColor, sc * Random.Range(1.4f, 2.4f), a, v, 0f, order);
                    }
                }
                break;
        }
    }
}

// 特效播放器：用 SpriteRenderer 一格一格播，不受 HitStop 的 timeScale 影響
// （放在同一個檔案裡，程式會自己建立，不用手動加到任何物件上）
public class HitFxPlayer : MonoBehaviour
{
    public enum Kind { Spike, Lines, Star, Muzzle, Ring, Spark, Slash, Streak, Swirl, Bolt, Flash, Splash }

    class Piece
    {
        public Kind kind;
        public SpriteRenderer sr;
        public Sprite[] frames;
        public Color color;
        public float size;
        public float baseAngle;
        public Vector2 velocity;     // 鏡頭平面上的速度（世界單位 / 秒）
        public float spin;           // 度 / 秒
        public int frameOffset;      // 讓同種零件不要同一格出同一張圖
    }

    readonly List<Piece> pieces = new List<Piece>();
    float step, elapsed;
    int totalSteps;
    Quaternion face;
    Vector3 origin;

    // ================= 槍口特效 =================
    // 開槍的瞬間呼叫一次：HitFxPlayer.PlayMuzzle(槍口位置, 射擊方向);
    public static HitFxPlayer PlayMuzzle(Vector3 pos, Vector3 dir)
    {
        return PlayMuzzle(pos, dir, 1f, Color.white, Color.white, 0.25f);
    }

    // scale：大小倍率；flash：槍口火光色；accent：衝擊環和火花的顏色；shake：鏡頭震動強度（0 = 不震）
    public static HitFxPlayer PlayMuzzle(Vector3 pos, Vector3 dir, float scale, Color flash, Color accent, float shake)
    {
        Hitbox.LoadFx();
        var cam = Camera.main;
        Quaternion face = Quaternion.identity;
        if (cam != null)
        {
            pos += (cam.transform.position - pos).normalized * 0.3f;
            face = cam.transform.rotation;
        }
        Vector3 local = Quaternion.Inverse(face) * dir;
        float ang = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;      // 射擊方向在畫面上的角度

        var go = new GameObject("MuzzleFx");
        go.transform.position = pos;
        var fx = go.AddComponent<HitFxPlayer>();
        fx.Setup(20, 0.15f, face);                                      // 20fps × 0.15 秒 = 3 格

        const int order = 120;
        if (Hitbox.RingSprite != null)
            fx.AddPiece(Kind.Ring, new[] { Hitbox.RingSprite }, accent, 1.3f * scale, 0f, Vector2.zero, 0f, order);
        if (Hitbox.LineSprites.Length > 0)
            fx.AddPiece(Kind.Lines, Hitbox.LineSprites, Color.white, 1.8f * scale, Random.Range(0f, 360f), Vector2.zero, 0f, order + 1);
        if (Hitbox.MuzzleSprites.Length > 0)
            fx.AddPiece(Kind.Muzzle, Hitbox.MuzzleSprites, flash, 2.2f * scale, ang, Vector2.zero, 0f, order + 2);
        if (Hitbox.SparkSprite != null)
        {
            var one = new[] { Hitbox.SparkSprite };
            for (int i = 0; i < 5; i++)
            {
                float a = ang + Random.Range(-32f, 32f);
                Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(8f, 14f);
                fx.AddPiece(Kind.Spark, one, i % 2 == 0 ? Color.white : accent,
                            0.6f * scale * Random.Range(0.7f, 1.2f), a, v, 0f, order + 3);
            }
        }

        if (shake > 0f) FightCamera.Shake(shake, 0.08f);
        return fx;
    }


    // ================= 色彩技槍口綻放（Fever 連射用）=================
    // pos：槍口位置；dir：子彈方向；color：這一招的顏色；scale：大小倍率；shake：鏡頭震動（0 = 不震）
    public static HitFxPlayer PlayColorSplash(Vector3 pos, Vector3 dir, Color color, float scale, float shake)
    {
        Hitbox.LoadFx();
        if (Hitbox.SplatSprites.Length == 0) return null;

        var cam = Camera.main;
        Quaternion face = Quaternion.identity;
        if (cam != null)
        {
            pos += (cam.transform.position - pos).normalized * 0.5f;
            face = cam.transform.rotation;
        }
        Vector3 local = Quaternion.Inverse(face) * dir;
        float ang = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;

        var go = new GameObject("ColorSplashFx");
        go.transform.position = pos;
        var fx = go.AddComponent<HitFxPlayer>();
        fx.Setup(20, 0.25f, face);                          // 20fps × 0.25 秒 = 5 格，連射時不會堆太久

        const int order = 130;
        Color dark = new Color(0.04f, 0.04f, 0.07f, 1f);

        // 1. 黑色閃電：往前方扇形射出，底下黑、上面彩色（更奔放：長度和角度都隨機）
        if (Hitbox.BoltSprites.Length > 0)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = ang + Random.Range(-42f, 42f);
                float len = Random.Range(4f, 9f) * scale;
                fx.AddPiece(Kind.Bolt, Hitbox.BoltSprites, dark, len * 1.06f, a + 2f, Vector2.zero, 0f, order, i);
                if (i % 2 == 0)
                    fx.AddPiece(Kind.Bolt, Hitbox.BoltSprites, color, len * 0.9f, a, Vector2.zero, 0f, order + 1, i + 1);
            }
        }

        // 2. 色彩綻放：彩色的潑濺在底，白色的小一號在上面（外圈有顏色、中心白熱）
        float sp = 2.8f * scale;
        float rot = ang + Random.Range(-10f, 10f);
        fx.AddPiece(Kind.Splash, Hitbox.SplatSprites, dark, sp * 1.12f, rot, Vector2.zero, 0f, order + 2);
        fx.AddPiece(Kind.Splash, Hitbox.SplatSprites, color, sp, rot, Vector2.zero, 0f, order + 3);
        fx.AddPiece(Kind.Splash, Hitbox.SplatSprites, Color.white, sp * 0.5f, rot, Vector2.zero, 0f, order + 4, 1);

        // 3. 槍口火光 + 衝擊環
        if (Hitbox.MuzzleSprites.Length > 0)
            fx.AddPiece(Kind.Muzzle, Hitbox.MuzzleSprites, Color.white, 2.0f * scale, ang, Vector2.zero, 0f, order + 5);
        if (Hitbox.RingSprite != null)
            fx.AddPiece(Kind.Ring, new[] { Hitbox.RingSprite }, color, 1.2f * scale, 0f, Vector2.zero, 0f, order - 1);

        // 4. 火花
        if (Hitbox.SparkSprite != null)
        {
            var one = new[] { Hitbox.SparkSprite };
            for (int i = 0; i < 8; i++)
            {
                float a = ang + Random.Range(-35f, 35f);
                Vector2 v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(10f, 20f);
                fx.AddPiece(Kind.Spark, one, i % 2 == 0 ? Color.white : color, 0.7f * scale * Random.Range(0.7f, 1.3f),
                            a, v, 0f, order + 6);
            }
        }

        if (shake > 0f) FightCamera.Shake(shake, 0.06f);
        return fx;
    }

    public void Setup(int fps, float lifetime, Quaternion faceCamera)
    {
        step = 1f / Mathf.Max(1, fps);
        totalSteps = Mathf.Max(2, Mathf.RoundToInt(lifetime / step));
        face = faceCamera;
        origin = transform.position;
    }

    public void AddPiece(Kind kind, Sprite[] frames, Color color, float size,
                         float angle, Vector2 velocity, float spin, int sortingOrder, int frameOffset = 0)
    {
        var go = new GameObject(kind.ToString());
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        go.transform.localScale = Vector3.zero;     // 第一次 Update 之前先不顯示

        pieces.Add(new Piece
        {
            kind = kind,
            sr = sr,
            frames = frames,
            color = color,
            size = size,
            baseAngle = angle,
            velocity = velocity,
            spin = spin,
            frameOffset = frameOffset
        });
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        int stepIdx = Mathf.FloorToInt(elapsed / step);
        if (stepIdx >= totalSteps) { Destroy(gameObject); return; }

        float u = stepIdx / (float)(totalSteps - 1);    // 0 → 1
        float t = stepIdx * step;                        // 量化後的時間，動作會一格一格跳

        foreach (var p in pieces)
        {
            p.sr.sprite = p.frames[(stepIdx + p.frameOffset) % p.frames.Length];   // 每一格換一張不同的圖

            float s = p.size;
            float a = 1f;
            float jitter = 0f;
            switch (p.kind)
            {
                case Kind.Spike:    // 先猛然撐開，再縮回
                case Kind.Muzzle:
                    s *= u < 0.5f ? Mathf.Lerp(0.6f, 1.15f, u / 0.5f)
                                   : Mathf.Lerp(1.15f, 0.7f, (u - 0.5f) / 0.5f);
                    break;
                case Kind.Lines:    // 放射線一路向外擴散、變淡
                    s *= Mathf.Lerp(0.8f, 1.5f, u);
                    a = 1f - 0.6f * u;
                    break;
                case Kind.Ring:     // 衝擊環：快速擴大、變淡
                    s *= Mathf.Lerp(0.4f, 1.5f, u);
                    a = 1f - 0.7f * u;
                    break;
                case Kind.Star:     // 星星飛出去並縮小
                    s *= Mathf.Lerp(1f, 0.3f, u);
                    break;
                case Kind.Spark:    // 火花高速飛出並縮小
                    s *= Mathf.Lerp(1f, 0.4f, u);
                    break;
                case Kind.Splash:   // 色彩綻放：猛然炸開，之後慢慢縮小
                    s *= u < 0.3f ? Mathf.Lerp(0.45f, 1.2f, u / 0.3f) : Mathf.Lerp(1.2f, 0.85f, (u - 0.3f) / 0.7f);
                    a = u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f;
                    break;
                case Kind.Swirl:    // 漩渦環：猛然撐開、慢下來，後段淡出
                    s *= Mathf.Lerp(0.5f, 1.25f, 1f - (1f - u) * (1f - u));
                    a = u < 0.55f ? 1f : 1f - (u - 0.55f) / 0.45f;
                    break;
                case Kind.Bolt:     // 閃電：一格就射出去，每格抖一下
                    s *= u < 0.25f ? Mathf.Lerp(0.35f, 1f, u / 0.25f) : Mathf.Lerp(1f, 1.1f, (u - 0.25f) / 0.75f);
                    a = u < 0.6f ? 1f : 1f - (u - 0.6f) / 0.4f;
                    jitter = Mathf.Sin(stepIdx * 12.9898f + p.size * 3.1f) * 4f;
                    break;
                case Kind.Flash:    // 閃光：只亮 1~2 格
                    a = u < 0.01f ? 1f : (u < 0.25f ? 0.5f : 0f);
                    break;
                case Kind.Slash:    // 斬擊：猛然劃出，後半淡出
                    s *= Mathf.Lerp(0.6f, 1.2f, Mathf.Min(1f, u * 2.5f));
                    a = u < 0.5f ? 1f : 1f - (u - 0.5f) * 2f;
                    break;
                case Kind.Streak:   // 速度線：飛出去並變細變淡
                    s *= Mathf.Lerp(1f, 0.6f, u);
                    a = 1f - u;
                    break;
            }

            var tr = p.sr.transform;
            Vector3 offset = face * new Vector3(p.velocity.x * t, p.velocity.y * t, 0f);
            tr.position = origin + offset;
            tr.rotation = face * Quaternion.Euler(0f, 0f, p.baseAngle + p.spin * t + jitter);
            tr.localScale = Vector3.one * s;

            var c = p.color;
            c.a *= a;
            p.sr.color = c;
        }
    }
}