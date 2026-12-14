using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgLiveSlashStyle
    {
        HeroSteelCrescent = 0,
        HeavyGuardBreak = 1,
        BeastClawRend = 2,
    }

    /// <summary>
    /// Live runtime 2D pixel-art combat blade-slash, steel spark burst, and
    /// target hit-flash enhancer. Monitors active ORK battles and automatically
    /// renders crisp world-space crescent slashes and impact flashes on screen
    /// without altering ORK combat authority, HP math, or win/loss rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatBladeSlashAndHitFlashOverhaul : MonoBehaviour
    {
        public const int DefaultSlashSortingOrder = 52;
        public const int SparkCount = 4;
        public const float DefaultSlashDuration = 0.26f;

        private static RpgLiveCombatBladeSlashAndHitFlashOverhaul instance;
        private static Texture2D crescentTexture;
        private static Texture2D clawTexture;
        private static Texture2D sparkTexture;
        private static Sprite crescentSprite;
        private static Sprite clawSprite;
        private static Sprite sparkSprite;

        private string lastObservedExchange;
        private float lastTriggerTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            crescentSprite = null;
            clawSprite = null;
            sparkSprite = null;
            crescentTexture = null;
            clawTexture = null;
            sparkTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveCombatBladeSlashAndHitFlashOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveCombatBladeSlashAndHitFlashOverhaul>();
        }

        /// <summary>
        /// Picks a scene world <see cref="OrkPartyBridge"/> while skipping
        /// panel-only <see cref="RpgStoryBattleBridge"/> instances spawned for
        /// story skirmishes.
        /// </summary>
        public static OrkPartyBridge SelectWorldBattleBridge(OrkPartyBridge[] candidates)
        {
            if (candidates == null)
                return null;
            for (int i = 0; i < candidates.Length; i++)
            {
                OrkPartyBridge candidate = candidates[i];
                if (candidate != null && !(candidate is RpgStoryBattleBridge))
                    return candidate;
            }
            return null;
        }

        public static OrkPartyBridge FindWorldBattleBridge()
        {
            return SelectWorldBattleBridge(
                FindObjectsByType<OrkPartyBridge>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        }

        private void Update()
        {
            OrkPartyBridge bridge = FindWorldBattleBridge();
            // Role encounters produce effects from resolved actions, not localized HUD text.
            if (bridge == null || !bridge.BattleInProgress || RpgBattleActivity.HasResolvedActionPresenter)
            {
                lastObservedExchange = null;
                return;
            }

            // Detect live battle exchange updates from the active combat HUD without
            // interfering with ORK turn order or combat calculations.
            string exchange = FindActiveBattleExchangeText();
            if (string.IsNullOrEmpty(exchange))
                return;

            // Record the initial opening banner without firing a slash on frame 1.
            if (lastObservedExchange == null)
            {
                lastObservedExchange = exchange;
                return;
            }

            if (exchange == lastObservedExchange)
                return;

            lastObservedExchange = exchange;
            if (Time.unscaledTime - lastTriggerTime < 0.14f)
                return;
            lastTriggerTime = Time.unscaledTime;

            bool enemyStrike = ContainsAny(exchange, "beast", "claw", "bite", "lunge", "野兽", "扑击", "爪", "撕咬");
            bool heavyBreak = ContainsAny(exchange, "break", "guard", "heavy", "破防", "重击", "破势", "暴击");

            RpgLiveSlashStyle style = enemyStrike
                ? RpgLiveSlashStyle.BeastClawRend
                : (heavyBreak ? RpgLiveSlashStyle.HeavyGuardBreak : RpgLiveSlashStyle.HeroSteelCrescent);

            SpriteRenderer struck = FindLikelyStruckCombatant(enemyStrike);
            Vector3 worldPos = struck != null
                ? struck.bounds.center
                : (Camera.main != null
                    ? new Vector3(Camera.main.transform.position.x + (enemyStrike ? -1.2f : 1.2f), Camera.main.transform.position.y, 0f)
                    : Vector3.zero);

            TriggerBladeSlash(worldPos, style, struck);
        }

        /// <summary>
        /// Spawns a crisp 2D pixel-art blade slash arc + 4 flying sparks at the
        /// target world position, and optionally triggers a brief hit-flash tint
        /// on the struck combatant SpriteRenderer.
        /// </summary>
        public static RpgLiveBladeSlashFx TriggerBladeSlash(
            Vector3 worldPosition,
            RpgLiveSlashStyle style,
            SpriteRenderer struckTarget = null)
        {
            EnsureSprites();

            var fxGo = new GameObject("RpgLiveBladeSlashFx");
            fxGo.transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);

            int sortLayer = struckTarget != null ? struckTarget.sortingLayerID : 0;
            int sortOrder = struckTarget != null
                ? Mathf.Max(DefaultSlashSortingOrder, struckTarget.sortingOrder + 4)
                : DefaultSlashSortingOrder;

            var fx = fxGo.AddComponent<RpgLiveBladeSlashFx>();
            Sprite arcSprite = style == RpgLiveSlashStyle.BeastClawRend ? clawSprite : crescentSprite;
            fx.Initialize(arcSprite, sparkSprite, style, sortLayer, sortOrder);

            if (struckTarget != null)
            {
                var flash = struckTarget.GetComponent<RpgLiveHitFlashFeedback>();
                if (flash == null)
                    flash = struckTarget.gameObject.AddComponent<RpgLiveHitFlashFeedback>();
                flash.TriggerFlash(struckTarget, style == RpgLiveSlashStyle.HeavyGuardBreak ? 0.15f : 0.11f);
            }

            return fx;
        }

        public static bool TryResolveRoleImpactStyle(bool utility, bool interrupted,
            RpgEnemyImpact? enemyThreat, bool exposedStrike, out RpgLiveSlashStyle style)
        {
            style = RpgLiveSlashStyle.HeroSteelCrescent;
            if (utility || interrupted ||
                (enemyThreat.HasValue && enemyThreat.Value != RpgEnemyImpact.Claw))
                return false;

            style = enemyThreat.HasValue ? RpgLiveSlashStyle.BeastClawRend :
                exposedStrike ? RpgLiveSlashStyle.HeavyGuardBreak : RpgLiveSlashStyle.HeroSteelCrescent;
            return true;
        }

        private static string FindActiveBattleExchangeText()
        {
            Text[] labels = FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < labels.Length; i++)
            {
                Text label = labels[i];
                if (label == null || string.IsNullOrEmpty(label.text))
                    continue;
                string n = label.gameObject.name;
                if (n.IndexOf("exchange", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("combat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("battle", StringComparison.OrdinalIgnoreCase) >= 0)
                    return label.text;
            }

            return null;
        }

        private static SpriteRenderer FindLikelyStruckCombatant(bool enemyStrike)
        {
            if (enemyStrike)
            {
                PartyMovement2D hero = FindFirstObjectByType<PartyMovement2D>();
                if (hero != null)
                    return hero.GetComponentInChildren<SpriteRenderer>(false);
            }
            else
            {
                BeastPatrolAndChase beast = FindFirstObjectByType<BeastPatrolAndChase>();
                if (beast != null)
                    return beast.GetComponentInChildren<SpriteRenderer>(false);
            }

            return null;
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static void EnsureSprites()
        {
            if (crescentSprite != null && clawSprite != null && sparkSprite != null)
                return;

            crescentTexture = CreateCrescentArcTexture();
            clawTexture = CreateClawRendTexture();
            sparkTexture = CreateSteelSparkTexture();

            crescentSprite = Sprite.Create(crescentTexture, new Rect(0, 0, 24, 24),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
            clawSprite = Sprite.Create(clawTexture, new Rect(0, 0, 24, 24),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
            sparkSprite = Sprite.Create(sparkTexture, new Rect(0, 0, 5, 5),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
        }

        private static Texture2D CreateCrescentArcTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveBladeCrescentTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1f);
            Color trail = new Color(1f, 1f, 1f, 0.62f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Sweeping diagonal crescent blade arc centered near bottom-left
                    float dx = x - 6f;
                    float dy = y - 6f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

                    if (angle >= 5f && angle <= 85f)
                    {
                        float thickness = Mathf.Sin(((angle - 5f) / 80f) * Mathf.PI);
                        float outerR = 15.2f;
                        float innerR = outerR - (1.4f + 3.4f * thickness);
                        if (r <= outerR && r >= innerR)
                        {
                            bool isBrightCore = r >= outerR - (1.2f + 1.2f * thickness);
                            tex.SetPixel(x, y, isBrightCore ? core : trail);
                            continue;
                        }
                    }

                    tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateClawRendTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveBeastClawRendTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1f);
            Color rim = new Color(1f, 1f, 1f, 0.58f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int diag = x + y;
                    bool band0 = Mathf.Abs(diag - 17) <= 1 && x >= 3 && x <= 16;
                    bool band1 = Mathf.Abs(diag - 23) <= 1 && x >= 4 && x <= 19;
                    bool band2 = Mathf.Abs(diag - 29) <= 1 && x >= 7 && x <= 20;

                    if (band0 || band1 || band2)
                    {
                        bool center = diag == 17 || diag == 23 || diag == 29;
                        tex.SetPixel(x, y, center ? core : rim);
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D CreateSteelSparkTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSteelSparkTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1f);
            Color arm = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x == 2 && y == 2)
                        tex.SetPixel(x, y, core);
                    else if ((x == 2 && (y == 1 || y == 3)) || (y == 2 && (x == 1 || x == 3)))
                        tex.SetPixel(x, y, arm);
                    else
                        tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply(false, false);
            return tex;
        }
    }

    /// <summary>
    /// Self-cleaning world-space pixel-art blade slash arc + 4 steel sparks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveBladeSlashFx : MonoBehaviour
    {
        private SpriteRenderer arcRenderer;
        private SpriteRenderer[] sparkRenderers;
        private Vector2[] sparkDirs;
        private Color arcColor;
        private Color sparkColor;
        private float startAngle;
        private float endAngle;
        private float baseScale;
        private float elapsed;
        private float duration = RpgLiveCombatBladeSlashAndHitFlashOverhaul.DefaultSlashDuration;
        private bool finished;

        public bool IsFinished => finished;

        internal void Initialize(Sprite arcSprite, Sprite sparkSprite, RpgLiveSlashStyle style, int sortingLayerId, int sortingOrder)
        {
            GetStyleColors(style, out arcColor, out sparkColor, out startAngle, out endAngle, out baseScale);

            var arcGo = new GameObject("BladeSlashArc", typeof(SpriteRenderer));
            arcGo.transform.SetParent(transform, false);
            arcRenderer = arcGo.GetComponent<SpriteRenderer>();
            arcRenderer.sprite = arcSprite;
            arcRenderer.sortingLayerID = sortingLayerId;
            arcRenderer.sortingOrder = sortingOrder;
            arcRenderer.color = arcColor;

            sparkRenderers = new SpriteRenderer[RpgLiveCombatBladeSlashAndHitFlashOverhaul.SparkCount];
            sparkDirs = new[]
            {
                new Vector2(0.86f, 0.50f),
                new Vector2(-0.78f, 0.62f),
                new Vector2(0.70f, -0.71f),
                new Vector2(-0.82f, -0.57f),
            };

            for (int i = 0; i < sparkRenderers.Length; i++)
            {
                var spGo = new GameObject($"BladeSpark_{i}", typeof(SpriteRenderer));
                spGo.transform.SetParent(transform, false);
                var sp = spGo.GetComponent<SpriteRenderer>();
                sp.sprite = sparkSprite;
                sp.sortingLayerID = sortingLayerId;
                sp.sortingOrder = sortingOrder + 1;
                sp.color = sparkColor;
                sparkRenderers[i] = sp;
            }

            StepEffect(0f);
        }

        public void StepEffect(float deltaTime)
        {
            if (finished)
                return;

            if (deltaTime > 0f)
                elapsed += deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            if (arcRenderer != null)
            {
                float angle = Mathf.Lerp(startAngle, endAngle, 1f - Mathf.Pow(1f - t, 2f));
                float scale = baseScale * Mathf.Lerp(0.75f, 1.30f, t);
                arcRenderer.transform.localEulerAngles = new Vector3(0f, 0f, angle);
                arcRenderer.transform.localScale = new Vector3(scale, scale, 1f);

                Color c = arcColor;
                c.a = Mathf.Clamp01(arcColor.a * (1f - t * t));
                arcRenderer.color = c;
            }

            if (sparkRenderers != null)
            {
                float dist = Mathf.Lerp(0.10f, 0.95f * baseScale, 1f - Mathf.Pow(1f - t, 2f));
                for (int i = 0; i < sparkRenderers.Length; i++)
                {
                    if (sparkRenderers[i] == null)
                        continue;
                    sparkRenderers[i].transform.localPosition = new Vector3(sparkDirs[i].x * dist, sparkDirs[i].y * dist, 0f);
                    Color sc = sparkColor;
                    sc.a = Mathf.Clamp01(sparkColor.a * (1f - t));
                    sparkRenderers[i].color = sc;
                }
            }

            if (elapsed >= duration)
            {
                finished = true;
                if (Application.isPlaying)
                    Destroy(gameObject);
            }
        }

        private void Update()
        {
            StepEffect(Mathf.Min(Time.unscaledDeltaTime, 0.15f));
        }

        private static void GetStyleColors(
            RpgLiveSlashStyle style,
            out Color arc,
            out Color spark,
            out float angleFrom,
            out float angleTo,
            out float scale)
        {
            switch (style)
            {
                case RpgLiveSlashStyle.HeavyGuardBreak:
                    arc = new Color(1.00f, 0.84f, 0.34f, 0.98f);
                    spark = new Color(1.00f, 0.96f, 0.72f, 1.00f);
                    angleFrom = 38f;
                    angleTo = -42f;
                    scale = 1.45f;
                    break;
                case RpgLiveSlashStyle.BeastClawRend:
                    arc = new Color(1.00f, 0.34f, 0.32f, 0.96f);
                    spark = new Color(1.00f, 0.74f, 0.44f, 0.96f);
                    angleFrom = -12f;
                    angleTo = 16f;
                    scale = 1.25f;
                    break;
                default:
                    arc = new Color(0.86f, 0.95f, 1.00f, 0.96f);
                    spark = new Color(1.00f, 0.92f, 0.62f, 0.98f);
                    angleFrom = 28f;
                    angleTo = -36f;
                    scale = 1.20f;
                    break;
            }
        }
    }

    /// <summary>
    /// Brief white-gold hit-flash tint on a struck SpriteRenderer that always
    /// restores the exact original color on finish or destroy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHitFlashFeedback : MonoBehaviour
    {
        private SpriteRenderer target;
        private Color originalColor = Color.white;
        private Color appliedColor;
        private bool hasOriginal;
        private float remaining;

        public bool IsFlashing => remaining > 0f;

        public void TriggerFlash(SpriteRenderer renderer, float durationSeconds)
        {
            if (renderer == null)
                return;

            if (target != renderer)
                Restore();
            if (!hasOriginal || renderer.color != appliedColor)
                originalColor = renderer.color;

            target = renderer;
            hasOriginal = true;
            remaining = Mathf.Clamp(durationSeconds, 0.04f, 0.30f);
            appliedColor = new Color(1f, 0.96f, 0.84f, originalColor.a);
            target.color = appliedColor;
        }

        public void StepFlash(float deltaTime)
        {
            if (remaining <= 0f)
                return;
            if (target == null)
            {
                Restore();
                return;
            }

            remaining -= Mathf.Max(0f, deltaTime);
            if (remaining <= 0f)
                Restore();
        }

        private void Update()
        {
            StepFlash(Time.unscaledDeltaTime);
        }

        private void OnDisable() => Restore();

        private void OnDestroy() => Restore();

        private void Restore()
        {
            // Another presentation system may already have changed the tint.
            // Only restore a color this flash still owns.
            if (hasOriginal && target != null && target.color == appliedColor)
                target.color = originalColor;

            hasOriginal = false;
            remaining = 0f;
            target = null;
        }
    }
}
