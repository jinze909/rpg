using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live runtime pixel-art combat VFX and game-feel director for the
    /// Whitewater Bridgehead prologue duel (WhitewaterDefenseEncounter).
    /// Pure presentation — observes authoritative ORK HP & Defending transitions
    /// without intercepting input, altering ORK combat math, or modifying the
    /// bridge stage/HUD canvas hierarchy.
    ///
    /// Adds:
    /// - Point-filtered pixel crescent slash / spear thrust arcs, shockwave
    ///   rings, and 8 directional sparks on real HP drops
    /// - Bevelled pixel shield ward frame + 6 deflect sparks on Guard activation
    /// - Volume-conserving squash-and-stretch + 3-frame white flash on the hit
    ///   bridge figure, restoring exact non-unit rest scale & color on settle
    /// - Drifting night-wind bridge embers across the overlay during the duel.
    /// </summary>
    public enum S00OverheadIntentVisualKind
    {
        None = 0,
        Advance = 1,
        Thrust = 2,
        Brace = 3,
        Heavy = 4,
        Sway = 5,
        OffBalance = 6,
    }

    public sealed class WhitewaterBridgeDefenseJuiceDirector : MonoBehaviour
    {
        private const int StrikeSparkCount = 8;
        private const int GuardSparkCount = 6;
        private const int BridgeEmberCount = 8;
        private const int NewCommandBadgeSlotCount = 2;
        private const int OverheadIntentSlotCount = 3;
        private const float OverheadIntentClearanceWorld = 0.35f;
        private const float OverheadIntentPixelsPerUnit = 24f;
        private const float OverheadIntentBobAmplitudeWorld = 0.04f;
        private const float OverheadIntentBobHz = 2.2f;
        private const int OverheadIntentSortingOffset = 3;
        private const int NewBadgeFontSize = 12;
        private const float NewBadgePopSeconds = 0.35f;
        private const float NewBadgePulseHz = 2.4f;
        private const string ShieldButtonObjectName = "S00 ORK shield";
        private const string SteadyButtonObjectName = "S00 ORK steady";
        private static readonly Color NewBadgeBackgroundLow = new Color(0.84f, 0.64f, 0.22f, 0.96f);
        private static readonly Color NewBadgeBackgroundHigh = new Color(0.98f, 0.84f, 0.38f, 1f);
        private static readonly Color NewBadgeBorderColor = new Color(1f, 0.92f, 0.56f, 0.95f);
        private static readonly Color NewBadgeTextColor = new Color(0.08f, 0.06f, 0.03f, 1f);

        private sealed class BurstFx
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Primary;
            public RectTransform RingRect;
            public Image Ring;
            public RectTransform[] SparkRects;
            public Image[] SparkImages;
            public Color BaseColor;
            public Vector2 StartSize;
            public Vector2 EndSize;
            public float BaseAngleDeg;
            public float SparkRadius;
            public float Elapsed;
            public float Duration;
        }

        private sealed class FigureJuice
        {
            public Image Target;
            public Vector3 RestScale;
            public Color RestColor;
            public float Elapsed;
            public float Duration;
        }

        private sealed class NewCommandBadgeFx
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Background;
            public Text Label;
            public float ShownAt = float.NegativeInfinity;
            public string AppliedLanguage;
        }

        private static WhitewaterBridgeDefenseJuiceDirector instance;
        private static Sprite slashSprite;
        private static Sprite ringSprite;
        private static Sprite wardSprite;
        private static Sprite sparkSprite;
        private static readonly Sprite[] overheadIntentSprites = new Sprite[7];

        private GameObject overlayCanvasObj;
        private RectTransform fxRoot;
        private Image[] embers;
        private Vector2[] emberAnchors;
        private readonly List<BurstFx> bursts = new List<BurstFx>();
        private readonly Dictionary<Image, FigureJuice> figureJuices = new Dictionary<Image, FigureJuice>();
        private readonly NewCommandBadgeFx[] newCommandBadges = new NewCommandBadgeFx[NewCommandBadgeSlotCount];
        private readonly SpriteRenderer[] overheadIntentMarkers = new SpriteRenderer[OverheadIntentSlotCount];
        private readonly S00TutorialFigureAnchor?[] overheadAnchorBuf = new S00TutorialFigureAnchor?[OverheadIntentSlotCount];
        private readonly S00TutorialIntent[] overheadIntentBuf = new S00TutorialIntent[OverheadIntentSlotCount];
        private readonly bool[] overheadAliveBuf = new bool[OverheadIntentSlotCount];
        private readonly bool[] overheadOffBalanceBuf = new bool[OverheadIntentSlotCount];

        private bool wasActive;
        private int prevHeroHp = -1;
        // One entry per ORK enemy, in roster order; -1 means not yet read.
        private readonly int[] prevEnemyHp = { -1, -1, -1 };
        private bool prevHeroDefending;

        public int ActiveBurstCount => bursts.Count;
        public int ActiveFigureJuiceCount => figureJuices.Count;
        public int ActiveNewCommandBadgeCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < newCommandBadges.Length; i++)
                    if (newCommandBadges[i]?.Root != null && newCommandBadges[i].Root.activeSelf)
                        count++;
                return count;
            }
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
            slashSprite = null;
            ringSprite = null;
            wardSprite = null;
            sparkSprite = null;
            System.Array.Clear(overheadIntentSprites, 0, overheadIntentSprites.Length);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureDirector()
        {
            if (!Application.isPlaying || instance != null)
                return;
            var go = new GameObject("WhitewaterBridgeDefenseJuiceDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();
        }

        public static Vector2 EvaluateSquashStretch(float normalizedTime, float intensity = 0.16f)
        {
            if (!IsFinite(normalizedTime) || !IsFinite(intensity))
                return Vector2.one;
            float t = Mathf.Clamp01(normalizedTime);
            float strength = Mathf.Clamp(intensity, 0f, 0.35f);
            if (t >= 1f || strength < 0.0001f)
                return Vector2.one;

            float squash = t < 0.22f
                ? -strength * Mathf.Sin((t / 0.22f) * Mathf.PI * 0.5f)
                : -strength * (1f - (t - 0.22f) / 0.78f) * (1f - (t - 0.22f) / 0.78f) *
                  Mathf.Cos(((t - 0.22f) / 0.78f) * Mathf.PI * 2.5f);

            float sx = Mathf.Clamp(1f + squash, 0.68f, 1.42f);
            return new Vector2(sx, 1f / sx);
        }

        public static float EvaluateWhiteFlash(float normalizedTime)
        {
            if (!IsFinite(normalizedTime))
                return 0f;
            float t = Mathf.Clamp01(normalizedTime);
            if (t <= 0.20f) return 1f;
            if (t >= 0.55f) return 0f;
            float u = (t - 0.20f) / 0.35f;
            return (1f - u) * (1f - u);
        }

        public static bool ShouldShowNewCommandBadge(int currentTurn, int unlockTurn) =>
            unlockTurn > 0 && currentTurn == unlockTurn;

        public static float EvaluateNewBadgeScale(float elapsed)
        {
            if (!IsFinite(elapsed) || elapsed < 0f || elapsed >= NewBadgePopSeconds)
                return 1f;
            float t = elapsed / NewBadgePopSeconds;
            return 1f + 0.18f * Mathf.Sin(t * Mathf.PI);
        }

        public static float EvaluateNewBadgePulse(float elapsed)
        {
            if (!IsFinite(elapsed) || elapsed < 0f)
                return 0f;
            return 0.5f + 0.5f * Mathf.Sin(elapsed * NewBadgePulseHz * Mathf.PI * 2f);
        }

        public int ActiveOverheadIntentMarkerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < overheadIntentMarkers.Length; i++)
                {
                    if (overheadIntentMarkers[i] != null && overheadIntentMarkers[i].gameObject.activeSelf &&
                        overheadIntentMarkers[i].enabled)
                        count++;
                }
                return count;
            }
        }

        public SpriteRenderer GetOverheadIntentMarkerForTest(int enemyIndex) =>
            enemyIndex >= 0 && enemyIndex < overheadIntentMarkers.Length
                ? overheadIntentMarkers[enemyIndex]
                : null;

        public static S00OverheadIntentVisualKind ResolveOverheadIntentKind(
            S00TutorialIntent intent, bool isAlive, bool isOffBalance)
        {
            if (!isAlive)
                return S00OverheadIntentVisualKind.None;
            if (isOffBalance)
                return S00OverheadIntentVisualKind.OffBalance;
            switch (intent)
            {
                case S00TutorialIntent.Advance: return S00OverheadIntentVisualKind.Advance;
                case S00TutorialIntent.Thrust: return S00OverheadIntentVisualKind.Thrust;
                case S00TutorialIntent.Brace: return S00OverheadIntentVisualKind.Brace;
                case S00TutorialIntent.Heavy: return S00OverheadIntentVisualKind.Heavy;
                case S00TutorialIntent.Sway: return S00OverheadIntentVisualKind.Sway;
                default: return S00OverheadIntentVisualKind.None;
            }
        }

        public static Color ResolveOverheadIntentColor(S00OverheadIntentVisualKind kind)
        {
            switch (kind)
            {
                case S00OverheadIntentVisualKind.Thrust:
                    return new Color(0.98f, 0.36f, 0.28f, 0.98f);
                case S00OverheadIntentVisualKind.Heavy:
                    return new Color(1.00f, 0.68f, 0.16f, 0.98f);
                case S00OverheadIntentVisualKind.Brace:
                    return new Color(0.48f, 0.78f, 1.00f, 0.96f);
                case S00OverheadIntentVisualKind.Sway:
                    return new Color(0.34f, 0.92f, 0.88f, 0.98f);
                case S00OverheadIntentVisualKind.Advance:
                    return new Color(0.80f, 0.84f, 0.88f, 0.90f);
                case S00OverheadIntentVisualKind.OffBalance:
                    return new Color(1.00f, 0.88f, 0.32f, 0.98f);
                default:
                    return Color.clear;
            }
        }

        public static Vector3 EvaluateOverheadIntentWorldPosition(
            in S00TutorialFigureAnchor anchor, float elapsed)
        {
            float bob = IsFinite(elapsed)
                ? Mathf.Sin(elapsed * OverheadIntentBobHz * Mathf.PI * 2f) * OverheadIntentBobAmplitudeWorld
                : 0f;
            return new Vector3(
                anchor.Top.x,
                anchor.Top.y + OverheadIntentClearanceWorld + bob,
                anchor.Top.z);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        public void EnsureOverlayForTest()
        {
            EnsureOverlay();
        }

        private void EnsureOverlay()
        {
            if (overlayCanvasObj != null && fxRoot != null)
                return;

            overlayCanvasObj = new GameObject("Whitewater bridge juice canvas",
                typeof(RectTransform), typeof(Canvas));
            overlayCanvasObj.transform.SetParent(transform, false);
            var canvas = overlayCanvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 128;
            var scaler = overlayCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
            RpgUiTheme.FitReferenceArea(scaler);

            var rootObj = new GameObject("Whitewater bridge juice root", typeof(RectTransform));
            rootObj.transform.SetParent(overlayCanvasObj.transform, false);
            fxRoot = (RectTransform)rootObj.transform;
            fxRoot.anchorMin = Vector2.zero;
            fxRoot.anchorMax = Vector2.one;
            fxRoot.offsetMin = Vector2.zero;
            fxRoot.offsetMax = Vector2.zero;

            embers = new Image[BridgeEmberCount];
            emberAnchors = new Vector2[BridgeEmberCount];
            for (int i = 0; i < BridgeEmberCount; i++)
            {
                float x = Mathf.Lerp(0.12f, 0.88f, Hash(i * 19 + 5));
                float y = Mathf.Lerp(0.24f, 0.66f, Hash(i * 23 + 11));
                emberAnchors[i] = new Vector2(x, y);
                var go = new GameObject("Bridge night ember " + i,
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(fxRoot, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = emberAnchors[i];
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(4f, 4f);
                var img = go.GetComponent<Image>();
                img.sprite = SparkSprite();
                img.raycastTarget = false;
                img.color = new Color(1f, 0.72f, 0.34f, 0.48f);
                embers[i] = img;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (!IsFinite(dt) || dt < 0f)
                dt = 0f;

            var encounter = FindFirstObjectByType<WhitewaterDefenseEncounter>();
            var party = encounter != null ? encounter.GetComponent<OrkPartyBridge>() : null;
            bool active = encounter != null && encounter.IsActive &&
                          party != null && party.BattleInProgress &&
                          party.Members != null && party.Members.Count > 0 && party.Beast != null;

            if (!active)
            {
                if (wasActive || overlayCanvasObj != null || bursts.Count > 0 || figureJuices.Count > 0 || ActiveOverheadIntentMarkerCount > 0)
                    CleanupVisuals();
                return;
            }

            if (!wasActive)
            {
                wasActive = true;
                EnsureOverlay();
                prevHeroHp = party.Members[0].Status[OrkPartyBridge.HealthStatusIndex].GetValue();
                for (int i = 0; i < prevEnemyHp.Length; i++)
                    prevEnemyHp[i] = EnemyHp(party, i);
                prevHeroDefending = party.Members[0].Battle.Defending;
            }

            int heroHp = party.Members[0].Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            bool heroDefending = party.Members[0].Battle.Defending;

            // Each spearman flashes on its own figure when its own ORK HP drops.
            for (int i = 0; i < prevEnemyHp.Length; i++)
            {
                int enemyHp = EnemyHp(party, i);
                if (prevEnemyHp[i] >= 0 && enemyHp >= 0 && enemyHp < prevEnemyHp[i])
                {
                    Image enemyFigure = FindFigureImage(WhitewaterPrelude.DefenseFigureName(i));
                    Vector2 pos = ResolveOverlayPosition(enemyFigure, new Vector2(-140f, 12f));
                    TriggerStrikeBurst(pos, -26f, new Color(1f, 0.88f, 0.46f, 0.96f), enemyFigure);
                }
                prevEnemyHp[i] = enemyHp;
            }
            if (prevHeroHp >= 0 && heroHp < prevHeroHp)
            {
                Image heroFigure = FindFigureImage("S00 player");
                Vector2 pos = ResolveOverlayPosition(heroFigure, new Vector2(140f, 12f));
                TriggerStrikeBurst(pos, 154f, new Color(0.98f, 0.34f, 0.28f, 0.96f), heroFigure);
            }
            else if (!prevHeroDefending && heroDefending)
            {
                Image heroFigure = FindFigureImage("S00 player");
                Vector2 pos = ResolveOverlayPosition(heroFigure, new Vector2(140f, 12f));
                TriggerGuardWard(pos);
            }

            prevHeroHp = heroHp;
            prevHeroDefending = heroDefending;

            float now = Time.unscaledTime;
            SyncNewCommandBadges(encounter, now);
            SyncOverheadIntentMarkers(encounter, now);
            StepEffects(dt, now);
        }

        // HP of ORK enemy <paramref name="index"/>, or -1 when the roster has no such enemy.
        private static int EnemyHp(OrkPartyBridge party, int index) =>
            party.Enemies != null && index < party.Enemies.Count && party.Enemies[index] != null
                ? party.Enemies[index].Status[OrkPartyBridge.HealthStatusIndex].GetValue()
                : -1;

        public void TriggerStrikeBurst(Vector2 anchoredPos, float angleDeg, Color color, Image hitFigure)
        {
            if (!IsFinite(anchoredPos.x) || !IsFinite(anchoredPos.y) || !IsFinite(angleDeg))
                return;
            EnsureOverlay();

            var rootObj = new GameObject("Bridge strike VFX",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rootObj.transform.SetParent(fxRoot, false);
            var rect = (RectTransform)rootObj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var slashImg = rootObj.GetComponent<Image>();
            slashImg.sprite = SlashSprite();
            slashImg.color = color;
            slashImg.raycastTarget = false;

            Image ringImg = CreateChild(rect, "Bridge impact ring", RingSprite(),
                new Vector2(22f, 22f), Color.Lerp(color, Color.white, 0.45f));

            var sparkRects = new RectTransform[StrikeSparkCount];
            var sparkImages = new Image[StrikeSparkCount];
            Color sparkTint = Color.Lerp(color, Color.white, 0.55f);
            for (int i = 0; i < StrikeSparkCount; i++)
            {
                float sz = i % 3 == 0 ? 9f : 6f;
                Image sp = CreateChild(rect, "Bridge strike spark " + i, SparkSprite(),
                    new Vector2(sz, sz), sparkTint);
                sparkRects[i] = sp.rectTransform;
                sparkImages[i] = sp;
            }

            bursts.Add(new BurstFx
            {
                Root = rootObj,
                Rect = rect,
                Primary = slashImg,
                RingRect = ringImg.rectTransform,
                Ring = ringImg,
                SparkRects = sparkRects,
                SparkImages = sparkImages,
                BaseColor = color,
                StartSize = new Vector2(44f, 22f),
                EndSize = new Vector2(168f, 30f),
                BaseAngleDeg = angleDeg,
                SparkRadius = 64f,
                Elapsed = 0f,
                Duration = 0.25f
            });

            if (hitFigure != null)
            {
                if (figureJuices.TryGetValue(hitFigure, out FigureJuice existing))
                {
                    hitFigure.rectTransform.localScale = existing.RestScale;
                    hitFigure.color = existing.RestColor;
                }
                figureJuices[hitFigure] = new FigureJuice
                {
                    Target = hitFigure,
                    RestScale = hitFigure.rectTransform.localScale,
                    RestColor = hitFigure.color,
                    Elapsed = 0f,
                    Duration = 0.24f
                };
            }
        }

        public void TriggerGuardWard(Vector2 anchoredPos)
        {
            if (!IsFinite(anchoredPos.x) || !IsFinite(anchoredPos.y))
                return;
            EnsureOverlay();

            var rootObj = new GameObject("Bridge guard ward VFX",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rootObj.transform.SetParent(fxRoot, false);
            var rect = (RectTransform)rootObj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            var wardImg = rootObj.GetComponent<Image>();
            Color color = new Color(0.58f, 0.86f, 1f, 0.90f);
            wardImg.sprite = WardSprite();
            wardImg.color = color;
            wardImg.raycastTarget = false;

            var sparkRects = new RectTransform[GuardSparkCount];
            var sparkImages = new Image[GuardSparkCount];
            Color sparkTint = new Color(0.80f, 0.96f, 1f, 0.92f);
            for (int i = 0; i < GuardSparkCount; i++)
            {
                Image sp = CreateChild(rect, "Bridge guard spark " + i, SparkSprite(),
                    new Vector2(7f, 7f), sparkTint);
                sparkRects[i] = sp.rectTransform;
                sparkImages[i] = sp;
            }

            bursts.Add(new BurstFx
            {
                Root = rootObj,
                Rect = rect,
                Primary = wardImg,
                SparkRects = sparkRects,
                SparkImages = sparkImages,
                BaseColor = color,
                StartSize = new Vector2(56f, 68f),
                EndSize = new Vector2(88f, 96f),
                BaseAngleDeg = 90f,
                SparkRadius = 48f,
                Elapsed = 0f,
                Duration = 0.28f
            });
        }

        public void StepEffects(float dt, float unscaledTime)
        {
            if (!IsFinite(dt) || dt < 0f)
                return;

            if (embers != null && emberAnchors != null)
            {
                for (int i = 0; i < embers.Length; i++)
                {
                    if (embers[i] == null) continue;
                    float speed = 0.055f + 0.02f * (i % 3);
                    float cycle = Mathf.Repeat(Hash(i * 31 + 3) + unscaledTime * speed, 1f);
                    float x = emberAnchors[i].x - cycle * 0.08f + 0.015f * Mathf.Sin(unscaledTime * 1.4f + i);
                    float y = emberAnchors[i].y + cycle * 0.16f;
                    embers[i].rectTransform.anchorMin = embers[i].rectTransform.anchorMax = new Vector2(x, y);
                    Color ec = embers[i].color;
                    ec.a = 0.48f * Mathf.Sin(cycle * Mathf.PI);
                    embers[i].color = ec;
                }
            }

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                BurstFx fx = bursts[i];
                if (fx.Root == null)
                {
                    bursts.RemoveAt(i);
                    continue;
                }
                fx.Elapsed += dt;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                fx.Rect.sizeDelta = Vector2.Lerp(fx.StartSize, fx.EndSize, easeOut);
                Color c = fx.BaseColor;
                c.a = fx.BaseColor.a * (1f - t * t);
                fx.Primary.color = c;

                if (fx.RingRect != null && fx.Ring != null)
                {
                    float r = Mathf.Lerp(22f, 92f, easeOut);
                    fx.RingRect.sizeDelta = new Vector2(r, r);
                    Color rc = fx.Ring.color;
                    rc.a = 0.82f * (1f - t) * (1f - t);
                    fx.Ring.color = rc;
                }

                if (fx.SparkRects != null && fx.SparkImages != null)
                {
                    int n = fx.SparkRects.Length;
                    for (int s = 0; s < n; s++)
                    {
                        if (fx.SparkRects[s] == null || fx.SparkImages[s] == null) continue;
                        float spread = n > 1 ? ((s / (float)(n - 1)) - 0.5f) * 145f : 0f;
                        float rad = (fx.BaseAngleDeg + spread) * Mathf.Deg2Rad;
                        float dist = fx.SparkRadius * (0.7f + 0.4f * Hash(s * 17 + 7)) * easeOut;
                        fx.SparkRects[s].anchoredPosition = new Vector2(
                            Mathf.Round(Mathf.Cos(rad) * dist),
                            Mathf.Round(Mathf.Sin(rad) * dist - 12f * t * t));
                        Color sc = fx.SparkImages[s].color;
                        sc.a = Mathf.Clamp01((1f - t) * 1.15f);
                        fx.SparkImages[s].color = sc;
                    }
                }

                if (fx.Elapsed >= fx.Duration)
                {
                    RpgPresentationMath.DestroySafe(fx.Root);
                    bursts.RemoveAt(i);
                }
            }

            if (figureJuices.Count > 0)
            {
                var finished = new List<Image>();
                foreach (var pair in figureJuices)
                {
                    FigureJuice fj = pair.Value;
                    if (fj.Target == null)
                    {
                        finished.Add(pair.Key);
                        continue;
                    }
                    fj.Elapsed += dt;
                    float t = Mathf.Clamp01(fj.Elapsed / fj.Duration);
                    Vector2 sq = EvaluateSquashStretch(t);
                    float white = EvaluateWhiteFlash(t);
                    fj.Target.rectTransform.localScale = new Vector3(
                        fj.RestScale.x * sq.x,
                        fj.RestScale.y * sq.y,
                        fj.RestScale.z);
                    fj.Target.color = Color.Lerp(fj.RestColor, Color.white, white);
                    if (fj.Elapsed >= fj.Duration)
                    {
                        fj.Target.rectTransform.localScale = fj.RestScale;
                        fj.Target.color = fj.RestColor;
                        finished.Add(pair.Key);
                    }
                }
                for (int i = 0; i < finished.Count; i++)
                    figureJuices.Remove(finished[i]);
            }
        }

        public void SyncNewCommandBadgeForTest(int slot, RectTransform targetButton, bool visible, float now)
        {
            if (slot < 0 || slot >= newCommandBadges.Length)
                return;
            EnsureOverlay();
            SyncNewCommandBadgeSlot(slot, targetButton, visible, now);
        }

        private void SyncNewCommandBadges(WhitewaterDefenseEncounter encounter, float now)
        {
            S00BridgeheadTutorial tutorial = encounter != null ? encounter.Tutorial : null;
            bool prepared = tutorial != null && tutorial.IsPrepared;
            bool showShield = prepared && ShouldShowNewCommandBadge(
                tutorial.State.Turn, tutorial.Rules.UnlockTurn(S00TutorialActionKind.Shield));
            bool showSteady = prepared && ShouldShowNewCommandBadge(
                tutorial.State.Turn, tutorial.Rules.UnlockTurn(S00TutorialActionKind.Steady));

            Button shieldButton = showShield ? FindCommandButton(encounter, ShieldButtonObjectName) : null;
            Button steadyButton = showSteady ? FindCommandButton(encounter, SteadyButtonObjectName) : null;

            SyncNewCommandBadgeSlot(0, shieldButton != null ? (RectTransform)shieldButton.transform : null,
                showShield && shieldButton != null, now);
            SyncNewCommandBadgeSlot(1, steadyButton != null ? (RectTransform)steadyButton.transform : null,
                showSteady && steadyButton != null, now);
        }

        private void SyncNewCommandBadgeSlot(int slot, RectTransform targetButton, bool visible, float now)
        {
            NewCommandBadgeFx badge = newCommandBadges[slot];
            if (!visible || targetButton == null || fxRoot == null)
            {
                if (badge?.Root != null && badge.Root.activeSelf)
                    badge.Root.SetActive(false);
                if (badge != null)
                {
                    badge.ShownAt = float.NegativeInfinity;
                    if (badge.Rect != null)
                        badge.Rect.localScale = Vector3.one;
                }
                return;
            }

            if (badge == null || badge.Root == null)
            {
                badge = CreateNewCommandBadge(slot == 0 ? "S00 shield new badge" : "S00 steady new badge");
                newCommandBadges[slot] = badge;
            }

            if (!badge.Root.activeSelf)
            {
                badge.Root.SetActive(true);
                badge.ShownAt = IsFinite(now) ? now : 0f;
            }

            string language = RpgUiLocalization.Language;
            if (!string.Equals(badge.AppliedLanguage, language, System.StringComparison.Ordinal))
            {
                badge.AppliedLanguage = language;
                badge.Label.text = language == RpgUiLocalization.Chinese ? "新" : "NEW";
                badge.Label.font = RpgUiLocalization.PresentationFont(badge.Label.font);
            }

            Vector3 anchorWorld = targetButton.TransformPoint(new Vector3(targetButton.rect.xMax - 6f, 0f, 0f));
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, anchorWorld);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fxRoot, screenPos, null, out Vector2 local))
                badge.Rect.anchoredPosition = local;

            float elapsed = Mathf.Max(0f, (IsFinite(now) ? now : 0f) - badge.ShownAt);
            float scale = EvaluateNewBadgeScale(elapsed);
            badge.Rect.localScale = new Vector3(scale, scale, 1f);
            float pulse = EvaluateNewBadgePulse(elapsed);
            badge.Background.color = Color.Lerp(NewBadgeBackgroundLow, NewBadgeBackgroundHigh, pulse);
        }

        private NewCommandBadgeFx CreateNewCommandBadge(string objectName)
        {
            var root = new GameObject(objectName,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            root.transform.SetParent(fxRoot, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(38f, 18f);

            var background = root.GetComponent<Image>();
            background.color = NewBadgeBackgroundLow;
            background.raycastTarget = false;

            var outline = root.GetComponent<Outline>();
            outline.effectColor = NewBadgeBorderColor;
            outline.effectDistance = new Vector2(1f, -1f);

            string language = RpgUiLocalization.Language;
            Text label = RpgUiLabels.AddLabel(rect, language == RpgUiLocalization.Chinese ? "新" : "NEW",
                NewBadgeFontSize, NewBadgeTextColor, Vector2.zero, new Vector2(36f, 18f));
            label.gameObject.name = objectName + " label";
            label.alignment = TextAnchor.MiddleCenter;
            label.fontStyle = FontStyle.Bold;
            label.font = RpgUiLocalization.PresentationFont(label.font);
            label.raycastTarget = false;

            root.SetActive(false);
            return new NewCommandBadgeFx
            {
                Root = root,
                Rect = rect,
                Background = background,
                Label = label,
                AppliedLanguage = language,
            };
        }

        private void SyncOverheadIntentMarkers(WhitewaterDefenseEncounter encounter, float now)
        {
            S00BridgeheadTutorial tutorial = encounter != null ? encounter.Tutorial : null;
            WhitewaterPrelude stage = FindFirstObjectByType<WhitewaterPrelude>();
            RpgStageWorld world = stage != null ? stage.CrossingWorld : null;
            if (tutorial == null || !tutorial.IsPrepared || world == null || world.IsDisposed)
            {
                HideAllOverheadIntentMarkers();
                return;
            }

            S00TutorialState state = tutorial.State;
            for (int i = 0; i < OverheadIntentSlotCount; i++)
            {
                overheadAnchorBuf[i] = S00TutorialBattleEffects.TryGetFigureAnchor(world, i, out S00TutorialFigureAnchor anchor)
                    ? anchor
                    : (S00TutorialFigureAnchor?)null;
                overheadIntentBuf[i] = tutorial.Intents[i];
                overheadAliveBuf[i] = state.IsEnemyAlive(i);
                overheadOffBalanceBuf[i] = state.IsOffBalance(i);
            }

            SyncOverheadIntentMarkersForTest(overheadAnchorBuf, overheadIntentBuf, overheadAliveBuf, overheadOffBalanceBuf, now);
        }

        public void SyncOverheadIntentMarkersForTest(
            S00TutorialFigureAnchor?[] anchors,
            S00TutorialIntent[] intents,
            bool[] alive,
            bool[] offBalance,
            float now)
        {
            for (int i = 0; i < OverheadIntentSlotCount; i++)
            {
                bool hasAnchor = anchors != null && i < anchors.Length && anchors[i].HasValue;
                S00TutorialIntent intent = intents != null && i < intents.Length
                    ? intents[i] : S00TutorialIntent.None;
                bool isAlive = alive != null && i < alive.Length && alive[i];
                bool isOffBalance = offBalance != null && i < offBalance.Length && offBalance[i];
                S00OverheadIntentVisualKind kind = hasAnchor
                    ? ResolveOverheadIntentKind(intent, isAlive, isOffBalance)
                    : S00OverheadIntentVisualKind.None;

                if (kind == S00OverheadIntentVisualKind.None)
                {
                    if (overheadIntentMarkers[i] != null)
                        overheadIntentMarkers[i].gameObject.SetActive(false);
                    continue;
                }

                SpriteRenderer marker = EnsureOverheadIntentMarker(i);
                S00TutorialFigureAnchor anchor = anchors[i].Value;
                marker.transform.position = EvaluateOverheadIntentWorldPosition(anchor, now + i * 0.17f);
                marker.sortingLayerID = anchor.SortingLayerId;
                marker.sortingOrder = anchor.SortingOrder + OverheadIntentSortingOffset;
                marker.sprite = OverheadIntentSprite(kind);
                marker.color = ResolveOverheadIntentColor(kind);
                marker.enabled = true;
                if (!marker.gameObject.activeSelf)
                    marker.gameObject.SetActive(true);
            }
        }

        private void HideAllOverheadIntentMarkers()
        {
            for (int i = 0; i < overheadIntentMarkers.Length; i++)
            {
                if (overheadIntentMarkers[i] != null)
                    overheadIntentMarkers[i].gameObject.SetActive(false);
            }
        }

        private SpriteRenderer EnsureOverheadIntentMarker(int enemyIndex)
        {
            if (overheadIntentMarkers[enemyIndex] != null)
                return overheadIntentMarkers[enemyIndex];

            var go = new GameObject("S00 overhead intent marker " + enemyIndex, typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.enabled = false;
            go.SetActive(false);
            overheadIntentMarkers[enemyIndex] = sr;
            return sr;
        }

        private static Sprite OverheadIntentSprite(S00OverheadIntentVisualKind kind)
        {
            int idx = (int)kind;
            if (idx <= 0 || idx >= overheadIntentSprites.Length)
                return null;
            if (overheadIntentSprites[idx] != null && overheadIntentSprites[idx].texture != null)
                return overheadIntentSprites[idx];

            const int size = 12;
            string[] pattern;
            switch (kind)
            {
                case S00OverheadIntentVisualKind.Thrust:
                    pattern = new[]
                    {
                        "....OOOO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OOOO....",
                        "....OOOO....",
                        "....OXXO....",
                        "....OXXO....",
                        "....OOOO....",
                    };
                    break;
                case S00OverheadIntentVisualKind.Heavy:
                    pattern = new[]
                    {
                        ".OOOO..OOOO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OOOO..OOOO.",
                        ".OOOO..OOOO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OOOO..OOOO.",
                    };
                    break;
                case S00OverheadIntentVisualKind.Brace:
                    pattern = new[]
                    {
                        "....OOOO....",
                        "...OOXXOO...",
                        "..OOXXXXOO..",
                        ".OOXXOOXXOO.",
                        ".OXXO..OXXO.",
                        ".OXXO..OXXO.",
                        ".OOOO..OOOO.",
                        "............",
                        "..OOOOOOOO..",
                        "..OXXXXXXO..",
                        "..OOOOOOOO..",
                        "............",
                    };
                    break;
                case S00OverheadIntentVisualKind.Sway:
                    pattern = new[]
                    {
                        "............",
                        "..OOOO......",
                        ".OOXXOO...O.",
                        ".OXXOOXO.OO.",
                        ".OO..OXXOO..",
                        "......OOOO..",
                        "..OOOO......",
                        ".OOXXOO...O.",
                        ".OXXOOXO.OO.",
                        ".OO..OXXOO..",
                        "......OOOO..",
                        "............",
                    };
                    break;
                case S00OverheadIntentVisualKind.OffBalance:
                    pattern = new[]
                    {
                        "....OOOO....",
                        ".OO.OXXO.OO.",
                        ".OXOOXXOOXO.",
                        "..OXXXXXXO..",
                        "OOOXXXXXXOOO",
                        "OXXXXXXXXXXO",
                        "OXXXXXXXXXXO",
                        "OOOXXXXXXOOO",
                        "..OXXXXXXO..",
                        ".OXOOXXOOXO.",
                        ".OO.OXXO.OO.",
                        "....OOOO....",
                    };
                    break;
                default: // Advance
                    pattern = new[]
                    {
                        "............",
                        "...OOOO.....",
                        "...OXXOO....",
                        "....OXXOO...",
                        ".....OXXOO..",
                        "......OXXO..",
                        "......OXXO..",
                        ".....OXXOO..",
                        "....OXXOO...",
                        "...OXXOO....",
                        "...OOOO.....",
                        "............",
                    };
                    break;
            }

            var tex = NewPointTexture("S00OverheadIntent_" + kind, size, size);
            var outline = new Color(0.06f, 0.08f, 0.10f, 0.95f);
            for (int y = 0; y < size; y++)
            {
                string row = pattern[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    Color col = c == 'X' ? Color.white : c == 'O' ? outline : Color.clear;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply(false, false);
            overheadIntentSprites[idx] = ToSprite(tex, "S00OverheadIntent_" + kind, OverheadIntentPixelsPerUnit);
            return overheadIntentSprites[idx];
        }

        private static Button FindCommandButton(WhitewaterDefenseEncounter encounter, string buttonName)
        {
            if (encounter == null)
                return null;
            foreach (Button button in encounter.GetComponentsInChildren<Button>(false))
            {
                if (button != null && button.gameObject.activeInHierarchy &&
                    string.Equals(button.gameObject.name, buttonName, System.StringComparison.Ordinal))
                    return button;
            }
            return null;
        }

        public void CleanupVisuals()
        {
            foreach (var pair in figureJuices)
            {
                FigureJuice fj = pair.Value;
                if (fj.Target != null)
                {
                    fj.Target.rectTransform.localScale = fj.RestScale;
                    fj.Target.color = fj.RestColor;
                }
            }
            figureJuices.Clear();

            for (int i = 0; i < bursts.Count; i++)
                RpgPresentationMath.DestroySafe(bursts[i]?.Root);
            bursts.Clear();

            for (int i = 0; i < newCommandBadges.Length; i++)
            {
                RpgPresentationMath.DestroySafe(newCommandBadges[i]?.Root);
                newCommandBadges[i] = null;
            }

            for (int i = 0; i < overheadIntentMarkers.Length; i++)
            {
                if (overheadIntentMarkers[i] != null)
                    RpgPresentationMath.DestroySafe(overheadIntentMarkers[i].gameObject);
                overheadIntentMarkers[i] = null;
            }

            embers = null;
            emberAnchors = null;
            RpgUiTheme.SafeDestroyCanvas(overlayCanvasObj);
            overlayCanvasObj = null;
            fxRoot = null;
            wasActive = false;
            prevHeroHp = -1;
            for (int i = 0; i < prevEnemyHp.Length; i++)
                prevEnemyHp[i] = -1;
            prevHeroDefending = false;
        }

        private static Image FindFigureImage(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.GetComponent<Image>() : null;
        }

        private Vector2 ResolveOverlayPosition(Image figure, Vector2 fallback)
        {
            if (figure == null || fxRoot == null)
                return fallback;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, figure.rectTransform.position);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fxRoot, screenPos, null, out Vector2 local))
                return local;
            return fallback;
        }

        private static Image CreateChild(
            RectTransform parent, string name, Sprite sprite, Vector2 size, Color color)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static float Hash(int i)
        {
            uint x = (uint)(i * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        // -------------------------------------------------- pixel art sprites

        public static Sprite SlashSprite()
        {
            if (slashSprite != null && slashSprite.texture != null)
                return slashSprite;
            const int w = 40, h = 20;
            var tex = NewPointTexture("BridgeVfx_Slash", w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float ny = (y / (float)(h - 1)) * 2f - 1f;
                    float arc = 0.42f * (1f - nx * nx) - 0.14f;
                    float half = 0.34f * Mathf.Pow(Mathf.Clamp01(1f - nx * nx), 0.65f);
                    float dist = Mathf.Abs(ny - arc);
                    tex.SetPixel(x, y, half > 0.02f && dist <= half
                        ? new Color(1f, 1f, 1f, dist < half * 0.5f ? 1f : 0.65f)
                        : Color.clear);
                }
            tex.Apply(false, false);
            slashSprite = ToSprite(tex, "BridgeVfx_Slash");
            return slashSprite;
        }

        public static Sprite RingSprite()
        {
            if (ringSprite != null && ringSprite.texture != null)
                return ringSprite;
            const int n = 28;
            var tex = NewPointTexture("BridgeVfx_Ring", n, n);
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    tex.SetPixel(x, y, r >= 9.6f && r <= 12.6f
                        ? new Color(1f, 1f, 1f, 0.94f)
                        : Color.clear);
                }
            tex.Apply(false, false);
            ringSprite = ToSprite(tex, "BridgeVfx_Ring");
            return ringSprite;
        }

        public static Sprite WardSprite()
        {
            if (wardSprite != null && wardSprite.texture != null)
                return wardSprite;
            const int w = 28, h = 32;
            var tex = NewPointTexture("BridgeVfx_Ward", w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < 3)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    bool border = dx == 0 || dy == 0 || dx + dy == 3;
                    tex.SetPixel(x, y, border
                        ? new Color(1f, 1f, 1f, 0.95f)
                        : new Color(0.74f, 0.92f, 1f, 0.16f));
                }
            tex.Apply(false, false);
            wardSprite = ToSprite(tex, "BridgeVfx_Ward");
            return wardSprite;
        }

        public static Sprite SparkSprite()
        {
            if (sparkSprite != null && sparkSprite.texture != null)
                return sparkSprite;
            const int n = 5;
            var tex = NewPointTexture("BridgeVfx_Spark", n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int m = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    tex.SetPixel(x, y, m == 0 ? Color.white
                        : m == 1 ? new Color(1f, 1f, 1f, 0.84f)
                        : Color.clear);
                }
            tex.Apply(false, false);
            sparkSprite = ToSprite(tex, "BridgeVfx_Spark");
            return sparkSprite;
        }

        private static Texture2D NewPointTexture(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
        }

        private static Sprite ToSprite(Texture2D tex, string name, float pixelsPerUnit = 16f)
        {
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private void OnDestroy()
        {
            CleanupVisuals();
            if (instance == this)
                instance = null;
        }
    }
}
