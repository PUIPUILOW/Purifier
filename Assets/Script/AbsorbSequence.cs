using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public class AbsorbSequence : MonoBehaviour
{
    [System.Serializable]
    public class Side
    {
        public FighterStats stats;
        public bool autoMash;                     // 測試用：讓這一方自己狂按（按鍵設定在 Fighter Input）
        public GameObject transformerModel;       // 3D 變身器（可留空）

        [Header("機位（建在這個角色底下）")]
        public Transform introAnchor;             // Cinemachine Camera
        public Transform poseAnchor;              // 一般 Camera（分鏡用，Camera 元件保持停用）；底下要有 Cam_Pose_V（Cinemachine Camera）
        public Transform closeUpAnchor;           // 沒有 Timeline 時才用
        public PlayableDirector closeUpDirector;  // 大招運鏡的 Timeline，第一格要放 Cam_Pose_V

        [HideInInspector] public PlayerCombat combat;
        [HideInInspector] public Animator anim;
        [HideInInspector] public Camera poseCam;
        [HideInInspector] public CinemachineCamera poseVirtualCam;
        [HideInInspector] public Vector3 poseLocalPos;
        [HideInInspector] public Quaternion poseLocalRot;
        [HideInInspector] public float poseFov;
        [HideInInspector] public bool poseSaved;

        // 隱藏角色時用：記住每個 Renderer 原本是不是開著
        [HideInInspector] public Renderer[] hiddenRenderers;
        [HideInInspector] public bool[] hiddenPrev;
        [HideInInspector] public bool hidden;
    }

    public Side p1, p2;

    [Header("UI / Effects")]
    public QteController qte;
    public AbsorbBarUI ui;
    public CanvasGroup battleHud;                 // 一般戰鬥 UI，吸色時隱藏
    public CinematicBars bars;
    public SplitScreenUI split;
    public StageDim dim;                          // 只讓背景變暗
    public TransformerClash3D clash;              // 可留空

    [Header("大招")]
    public bool hideLoserDuringUltimate = true;   // 開大時隱藏輸的那一方（想讓他中途現身，用 Timeline 的 Signal 叫 CutsceneShowLoser）
    public int ultimateDamage = 300;
    public int ultimateHitStopFrames = 6;
    [Tooltip("CutsceneDamage 打中時，輸的一方播的受傷動畫（Animator 的 Trigger 名稱）。留空 = 不播")]
    public string ultimateHurtTrigger = "HitTrigger";
    public FeverController fever;                 // 大招結束後進入 Fever
    [Tooltip("勾選：吸色 QTE 結束後直接複製對手的顏色（舊做法，等同模擬 Fever）。取消：顏色改在 Fever 結束後才給")]
    public bool grantColorOnAbsorb = false;

    [Header("Timing (秒)")]
    public float introTime = 2f;
    public float poseTime = 1f;
    public float poseFlyTime = 0.7f;              // 兩台 Pose 鏡頭從「主鏡頭此刻的畫面」飛到各自機位的時間，要小於 Pose Time
    public float resultHold = 0.25f;              // 勝負成立後的停頓（含 hit-stop）
    public float transformTime = 2f;              // 大招最短時間（有 Timeline 時，取它和 Timeline 長度中較長的）
    public float handoffTimeout = 1f;             // 等主鏡頭對上 Pose 畫面的最長時間

    private bool running;
    private bool splitActive;
    private bool hudRestored;
    private bool handoffMatched;
    private Coroutine hudFade;
    private Side winnerSide, loserSide;
    private Camera mainCam;
    private CinemachineBrain mainBrain;

    void Start()
    {
        if (p1.stats == null || p2.stats == null)
        {
            Debug.LogError("[Absorb] P1 或 P2 的 Stats 沒拖，吸色流程不會啟動", this);
            return;
        }
        if (qte == null) qte = GetComponent<QteController>();
        if (qte == null)
        {
            Debug.LogError("[Absorb] 找不到 QteController，請在這個物件上加 Qte Controller 元件", this);
            return;
        }

        mainCam = Camera.main;      // 此時兩台 Pose 鏡頭的 Camera 還是停用的，不會被抓錯
        mainBrain = mainCam ? mainCam.GetComponent<CinemachineBrain>() : null;

        Init(p1);
        Init(p2);
        p1.stats.OnWhitenFull += HandleP1Full;
        p2.stats.OnWhitenFull += HandleP2Full;
        qte.OnValueChanged += HandleQteValue;
        qte.OnPress += HandleQtePress;
    }

    void OnDestroy()
    {
        if (p1.stats) p1.stats.OnWhitenFull -= HandleP1Full;
        if (p2.stats) p2.stats.OnWhitenFull -= HandleP2Full;
        if (qte) { qte.OnValueChanged -= HandleQteValue; qte.OnPress -= HandleQtePress; }
    }

    void Init(Side s)
    {
        s.combat = s.stats.GetComponent<PlayerCombat>();
        s.anim = s.stats.GetComponentInChildren<Animator>();
        s.poseCam = s.poseAnchor ? s.poseAnchor.GetComponent<Camera>() : null;
        s.poseVirtualCam = s.poseAnchor ? s.poseAnchor.GetComponentInChildren<CinemachineCamera>(true) : null;

        // 之前曾要求在 Pose 鏡頭上加 Cinemachine Brain，這個做法已經不用了，留著會搶鏡頭，所以強制關掉（建議直接刪除）
        var leftover = s.poseCam ? s.poseCam.GetComponent<CinemachineBrain>() : null;
        if (leftover != null) leftover.enabled = false;

        if (s.transformerModel) s.transformerModel.SetActive(false);
    }

    // ---------- 事件 ----------
    void HandleP1Full() => Begin(p1, p2);
    void HandleP2Full() => Begin(p2, p1);

    void Begin(Side attacker, Side defender)
    {
        if (running)
        {
            attacker.stats.FinishAbsorb(false, ElementColor.None);
            return;
        }
        StartCoroutine(Run(attacker, defender));
    }

    void HandleQteValue(float v)
    {
        if (ui) ui.SetValue(v);
        if (clash) clash.SetValue(v);
    }

    void HandleQtePress(int side)
    {
        if (clash) clash.Pulse();
        if (split != null && splitActive) split.Pulse();
        else FightCamera.Shake(0.03f, 0.08f);
    }

    // ---------- 給 Timeline 的 Signal 呼叫 ----------
    // 在這一幀把戰鬥 HUD 淡入回來
    public void CutsceneShowHud()
    {
        hudRestored = true;
        FadeHud(1f, 0.3f);
    }

    // 在這一幀把戰鬥 HUD 淡出隱藏（例如 HUD 已經喚回，後面又要演出，就再隱藏一次）
    public void CutsceneHideHud()
    {
        hudRestored = false;      // 這樣大招結束時，收尾會再把 HUD 喚回來
        FadeHud(0f, 0.2f);
    }

    // 在這一幀對輸的那一方造成傷害，並播受傷動畫（Timeline 放多個標記，就是多段傷害）
    public void CutsceneDamage()
    {
        if (loserSide == null || loserSide.stats == null) return;
        loserSide.stats.TakeDamage(ultimateDamage);
        PlayLoserAnim(ultimateHurtTrigger);
        HitStop.Do(ultimateHitStopFrames);
        FightCamera.Shake(0.15f, 0.2f);
    }

    // 只播受傷動畫、不扣血（想讓動作和傷害分開時用）
    public void CutsceneLoserHurt() => PlayLoserAnim(ultimateHurtTrigger);

    // 讓輸的一方播任意動畫：Signal Receiver 裡可以直接填 Trigger 名稱（例如 LaunchTrigger、GetUpTrigger）
    public void CutsceneLoserAnim(string trigger) => PlayLoserAnim(trigger);

    void PlayLoserAnim(string trigger)
    {
        if (loserSide == null || loserSide.anim == null || string.IsNullOrEmpty(trigger)) return;
        foreach (var p in loserSide.anim.parameters)
        {
            if (p.name == trigger && p.type == AnimatorControllerParameterType.Trigger)
            {
                loserSide.anim.SetTrigger(trigger);
                return;
            }
        }
        Debug.LogWarning($"[Absorb] 輸的一方的 Animator 沒有 Trigger「{trigger}」", this);
    }

    // 讓輸的那一方現身 / 消失
    public void CutsceneShowLoser() => SetVisible(loserSide, true);
    public void CutsceneHideLoser() => SetVisible(loserSide, false);

    // ---------- 小工具 ----------
    static void SetBool(Animator a, string param, bool value) { if (a) a.SetBool(param, value); }

    void Shot(Transform anchor, float blend)
    {
        if (anchor) FightCamera.ShotTo(anchor, blend);
    }

    // HUD 的淡入淡出只允許同時有一個，連續呼叫時後面的會取代前面的
    void FadeHud(float to, float time)
    {
        if (hudFade != null) StopCoroutine(hudFade);
        hudFade = StartCoroutine(Fade(battleHud, to, time));
    }

    // 只關閉畫面（Renderer），不停用物件，所以 Animator 和碰撞體都不受影響
    void SetVisible(Side s, bool visible)
    {
        if (s == null || s.stats == null) return;

        if (!visible)
        {
            if (s.hidden) return;
            s.hiddenRenderers = s.stats.GetComponentsInChildren<Renderer>(true);
            s.hiddenPrev = new bool[s.hiddenRenderers.Length];
            for (int i = 0; i < s.hiddenRenderers.Length; i++)
            {
                s.hiddenPrev[i] = s.hiddenRenderers[i].enabled;
                s.hiddenRenderers[i].enabled = false;
            }
            s.hidden = true;
        }
        else
        {
            if (!s.hidden) return;
            for (int i = 0; i < s.hiddenRenderers.Length; i++)
                if (s.hiddenRenderers[i]) s.hiddenRenderers[i].enabled = s.hiddenPrev[i];
            s.hidden = false;
        }
    }

    void SavePose(Side s)
    {
        if (s.poseCam == null) return;
        s.poseLocalPos = s.poseCam.transform.localPosition;
        s.poseLocalRot = s.poseCam.transform.localRotation;
        s.poseFov = s.poseCam.fieldOfView;
        s.poseSaved = true;
    }

    void RestorePose(Side s)
    {
        if (!s.poseSaved || s.poseCam == null) return;
        s.poseCam.transform.localPosition = s.poseLocalPos;
        s.poseCam.transform.localRotation = s.poseLocalRot;
        s.poseCam.fieldOfView = s.poseFov;
        s.poseSaved = false;
    }

    // ---------- Intro → 分鏡的平滑過渡 ----------
    struct CamPose
    {
        public Vector3 pos;
        public Quaternion rot;
        public float fov;
    }

    static CamPose CapturePose(Camera c) =>
        new CamPose { pos = c.transform.position, rot = c.transform.rotation, fov = c.fieldOfView };

    static void ApplyPose(Camera c, CamPose p)
    {
        c.transform.SetPositionAndRotation(p.pos, p.rot);
        c.fieldOfView = p.fov;
    }

    static void BlendPose(Camera c, CamPose from, CamPose to, float t)
    {
        c.transform.SetPositionAndRotation(Vector3.Lerp(from.pos, to.pos, t), Quaternion.Slerp(from.rot, to.rot, t));
        c.fieldOfView = Mathf.Lerp(from.fov, to.fov, t);
    }

    // 擺姿勢段：有分鏡就用兩邊的 Pose 鏡頭；沒有就退回單一機位
    // 兩台 Pose 鏡頭先站到「主鏡頭此刻的畫面」，分鏡一出現畫面和劈開前一模一樣，再各自飛向自己的機位
    void ShowPoseView(Side a, Side d)
    {
        if (split != null && a.poseCam != null && d.poseCam != null)
        {
            SavePose(a);
            SavePose(d);

            bool fly = mainCam != null && poseFlyTime > 0f;
            CamPose start = default, targetA = default, targetD = default;
            if (fly)
            {
                targetA = CapturePose(a.poseCam);       // 終點：各自原本的機位
                targetD = CapturePose(d.poseCam);
                start = CapturePose(mainCam);           // 起點：主鏡頭此刻的畫面
                ApplyPose(a.poseCam, start);
                ApplyPose(d.poseCam, start);
            }

            split.Show(a.poseCam, d.poseCam);
            splitActive = true;

            if (fly) StartCoroutine(FlyPoseCamsIn(a.poseCam, d.poseCam, start, targetA, targetD, poseFlyTime));
            return;
        }
        splitActive = false;
        Shot(a.poseAnchor, 0.4f);
    }

    IEnumerator FlyPoseCamsIn(Camera ca, Camera cd, CamPose start, CamPose ta, CamPose td, float time)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, time);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            BlendPose(ca, start, ta, e);
            BlendPose(cd, start, td, e);
            yield return null;
        }
        BlendPose(ca, start, ta, 1f);
        BlendPose(cd, start, td, 1f);
    }

    // ---------- Timeline 相關 ----------
    // 找出 Timeline 裡「最早開始的鏡頭 clip」用的是哪一台鏡頭
    static CinemachineVirtualCameraBase FirstShotCamera(PlayableDirector dir)
    {
        var tl = dir ? dir.playableAsset as TimelineAsset : null;
        if (tl == null) return null;

        CinemachineVirtualCameraBase best = null;
        double bestStart = double.MaxValue;
        foreach (var track in tl.GetOutputTracks())
        {
            if (!(track is CinemachineTrack)) continue;
            foreach (var clip in track.GetClips())
            {
                var shot = clip.asset as CinemachineShot;
                if (shot == null) continue;
                var cam = shot.VirtualCamera.Resolve(dir);
                if (cam != null && clip.start < bestStart)
                {
                    best = cam;
                    bestStart = clip.start;
                }
            }
        }
        return best;
    }

    // 確保 Timeline 的鏡頭軌道綁在主鏡頭的 Brain 上（不管編輯器裡有沒有綁對）
    static void BindTimelineTo(PlayableDirector dir, CinemachineBrain brain)
    {
        var tl = dir ? dir.playableAsset as TimelineAsset : null;
        if (tl == null || brain == null) return;
        foreach (var track in tl.GetOutputTracks())
            if (track is CinemachineTrack) dir.SetGenericBinding(track, brain);
    }

    // 等主鏡頭真的對上目標畫面（位置、角度、FOV）才繼續，最多等 timeout 秒
    IEnumerator WaitMainCamAt(Transform target, float fov, float timeout)
    {
        handoffMatched = false;
        if (mainCam == null || target == null) yield break;

        float t = 0f;
        float dist = 0f, ang = 0f;
        while (t < timeout)
        {
            dist = Vector3.Distance(mainCam.transform.position, target.position);
            ang = Quaternion.Angle(mainCam.transform.rotation, target.rotation);
            bool fovOk = Mathf.Abs(mainCam.fieldOfView - fov) < 0.3f;
            if (dist < 0.03f && ang < 0.5f && fovOk)
            {
                handoffMatched = true;
                yield break;
            }
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        Debug.LogWarning($"[Absorb] 主鏡頭在 {timeout} 秒內沒有對上 Pose 鏡頭的畫面（距離 {dist:F2}、角度差 {ang:F1}°）。" +
                         "請檢查：Timeline 的第一個 clip 是不是 Cam_Pose_V、它是否從 0 秒開始、Ease In 是否為 0", this);
    }

    IEnumerator Fade(CanvasGroup g, float to, float time)
    {
        if (g == null) yield break;
        float from = g.alpha, t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            g.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        g.alpha = to;
    }

    // ---------- 主流程 ----------
    IEnumerator Run(Side a, Side d)
    {
        running = true;
        splitActive = false;
        hudRestored = false;
        winnerSide = null;
        loserSide = null;
        a.combat.EnterCutscene();
        d.combat.EnterCutscene();
        if (bars) bars.HideImmediate();           // QTE 期間沒有黑邊，黑邊只在大招出現

        try
        {
            // ① 演出：隱藏一般 UI、背景變暗、鏡頭切到 Intro 機位
            FadeHud(0f, 0.25f);
            if (dim) dim.FadeTo(1f);
            Shot(a.introAnchor, 0.5f);
            FightCamera.Shake(0.2f, 0.4f);
            // TODO：演出特效、白閃、音效
            yield return new WaitForSecondsRealtime(introTime);

            // ② 擺姿勢 + 左右分鏡 + 吸色條
            SetBool(a.anim, "AbsorbPose", true);
            SetBool(d.anim, "AbsorbWeak", true);
            ShowPoseView(a, d);
            if (ui) ui.Show(ElementColorUtil.ToColor(a.stats.ownColor), ElementColorUtil.ToColor(d.stats.ownColor));
            if (clash) clash.Show(a.stats.transform, d.stats.transform, a.transformerModel, d.transformerModel);
            yield return new WaitForSecondsRealtime(poseTime);

            // ③ QTE：勝負成立的當幀就結束
            qte.Begin(a.stats.GetComponent<FighterInput>(), a.autoMash, d.stats.GetComponent<FighterInput>(), d.autoMash);
            while (qte.Active) yield return null;

            bool attackerWon = qte.AttackerWon;
            Side winner = attackerWon ? a : d;
            winnerSide = winner;
            loserSide = attackerWon ? d : a;
            yield return new WaitForSecondsRealtime(resultHold);

            // ④ 勝方拿到敗方的主顏色；勝方畫面推開敗方，直到鋪滿螢幕
            if (grantColorOnAbsorb)
            {
                a.stats.FinishAbsorb(attackerWon, d.stats.ownColor);
                if (!attackerWon) d.stats.AddColor(a.stats.ownColor);
            }
            else a.stats.FinishAbsorb(false, ElementColor.None);   // 只結束吸色狀態，不給顏色

            if (split != null && splitActive) yield return split.Push(attackerWon);
            else yield return new WaitForSecondsRealtime(0.4f);

            // ⑤ 大招：隱藏敵人，黑邊滑入
            if (hideLoserDuringUltimate) SetVisible(loserSide, false);
            if (ui) ui.Hide();
            if (clash) clash.Hide();
            if (bars) bars.Show();
            SetBool(a.anim, "AbsorbPose", false);
            SetBool(d.anim, "AbsorbWeak", false);

            var dir = winner.closeUpDirector;
            if (dir != null)
            {
                // Timeline 的第一格是 Pose 鏡頭的分身（Cam_Pose_V），位置、角度跟 Pose 鏡頭一樣，FOV 這裡同步
                var poseV = winner.poseVirtualCam;
                if (poseV != null && winner.poseCam != null)
                {
                    var lens = poseV.Lens;
                    lens.FieldOfView = winner.poseCam.fieldOfView;
                    poseV.Lens = lens;
                }

                var first = FirstShotCamera(dir);
                if (poseV == null)
                    Debug.LogWarning("[Absorb] 贏家的 Cam_Pose 底下找不到 Cinemachine Camera（Cam_Pose_V）。請在 Cam_Pose 底下建一個子物件、加上 Cinemachine Camera，並放到 Timeline 的第一格", this);
                else if (first != poseV)
                    Debug.LogWarning($"[Absorb] Timeline 的第一個 clip 是「{(first ? first.name : "沒有")}」，應該是「{poseV.name}」。分鏡會接不上", this);
                else
                    Debug.Log($"[Absorb] 大招：Timeline 第一格是「{poseV.name}」（正確），直接從 Pose 畫面接下去", this);

                // 啟動 Timeline：第一格（Pose 分身）一接手，主鏡頭的畫面就和 Pose 鏡頭一模一樣
                BindTimelineTo(dir, mainBrain);
                dir.Stop();
                dir.extrapolationMode = DirectorWrapMode.Hold;    // 播完停在最後一個鏡頭
                dir.time = 0;
                dir.Play();
                yield return null;
                yield return null;

                // 等主鏡頭確實對上 Pose 畫面，才撤掉分鏡（這時畫面完全一樣，看不出來）
                if (splitActive && winner.poseCam != null)
                    yield return WaitMainCamAt(winner.poseCam.transform, winner.poseCam.fieldOfView, handoffTimeout);

                // Timeline 控制鏡頭時 Brain 的優先順序不算數，這時放掉機位，Timeline 結束後才會平滑回到戰鬥鏡頭
                FightCamera.Release(0.5f);
                if (split != null) split.Hide();
                splitActive = false;
                // 有 Timeline 時，變身動畫由 Timeline 的 Animation Track 控制，避免兩邊打架
                // TODO：換模型 / 特效 / 變身後的狀態

                float wait = Mathf.Max(transformTime, (float)dir.duration);
                yield return new WaitForSecondsRealtime(wait);

                FightCamera.Release(0.5f);
                dir.Stop();
            }
            else
            {
                // 沒有 Timeline：主鏡頭切到特寫機位，撤掉分鏡，播變身動畫
                Shot(winner.closeUpAnchor, 0f);
                yield return null;
                yield return null;
                if (split != null) split.Hide();
                splitActive = false;
                if (winner.anim) winner.anim.SetTrigger("Transform");
                yield return new WaitForSecondsRealtime(transformTime);
                FightCamera.Release(0.5f);
            }

            // ⑥ 收尾：敵人回來、黑邊收起、背景還原、UI 回來

            SetVisible(loserSide, true);
            if (bars) bars.Hide();
            if (dim) dim.FadeTo(0f);
            if (!hudRestored)                                     // Timeline 已經用 Signal 喚回 HUD 就不用再做
            {
                if (hudFade != null) StopCoroutine(hudFade);
                yield return Fade(battleHud, 1f, 0.3f);
            }
            if (fever != null) fever.Begin(winner.stats, loserSide.stats);
        }
        finally
        {
            // 不管中途有沒有出錯，最後一定解鎖，不會卡死
            if (hudFade != null) StopCoroutine(hudFade);
            if (qte && qte.Active) qte.Cancel();
            if (a.stats.IsAbsorbing) a.stats.FinishAbsorb(false, ElementColor.None);
            SetVisible(a, true);                                  // 不管怎樣，角色一定要顯示回來
            SetVisible(d, true);
            FightCamera.Release(0.3f);
            if (a.closeUpDirector) a.closeUpDirector.Stop();
            if (d.closeUpDirector) d.closeUpDirector.Stop();
            if (bars) bars.Hide();
            if (split) split.Hide();
            RestorePose(a);
            RestorePose(d);
            if (ui) ui.Hide();
            if (clash) clash.Hide();
            if (dim) dim.FadeTo(0f);
            if (battleHud) battleHud.alpha = 1f;
            a.combat.ExitCutscene();
            d.combat.ExitCutscene();
            running = false;
            splitActive = false;
        }
    }
}