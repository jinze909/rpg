using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum BattleContextMode
    {
        WhitewaterSolo,
        WhitewaterBridgehead,
        EchoWellParty,
        // Neutral mode for every ORK battle that did not explicitly opt in to
        // Echo Well presentation (EchoWellBattlePresentationScope): no
        // lock-break HUD, no Echo Well subtitle. Appended to keep the
        // existing numeric values stable.
        Generic
    }

    public enum RecommendedCommand
    {
        None,
        Attack,
        Guard
    }

    /// <summary>
    /// Live runtime combat clash VFX director strictly subordinate to ORK 3.
    /// Watches the authoritative HP/guard transitions of the OrkPartyBridge the
    /// Echo Well trial explicitly registered in EchoWellBattlePresentationScope
    /// (no other ORK battle is observed) and renders
    /// layered pixel-art crescent slash arcs, white-hot impact cores, shockwave
    /// rings, directional pixel sparks, bevelled shield ward pulses, drift-free
    /// squash-and-stretch status-card recoil with white hit-flash, and solo-vs-party
    /// S00 story framing without intercepting input, altering ORK combat math, or
    /// fabricating enemy intents. Command button pulsing is strictly gated on an
    /// explicit ORK-verified intent (null by default -> no guessed recommendation pulse).
    /// The host exists only after the trial calls <see cref="EnsureInstance"/>.
    /// </summary>
    public sealed class BattleClashVfxDirector : MonoBehaviour
    {
        private sealed class ClashEffect
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Image;
            public Image CoreImage;
            public RectTransform RingRect;
            public Image RingImage;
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

        private sealed class CardRecoil
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 RestPosition;
            public Vector3 RestScale;
            public Color RestColor;
            public Vector2 Impulse;
            public Color FlashColor;
            public float Elapsed;
            public float Duration;
        }

        private static BattleClashVfxDirector instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        private GameObject canvasObject;
        private RectTransform fxRoot;
        private readonly List<ClashEffect> effects = new List<ClashEffect>();
        private readonly Dictionary<RectTransform, CardRecoil> recoils =
            new Dictionary<RectTransform, CardRecoil>();

        private OrkPartyBridge.BattleUnitSnapshot[] prevSnapshots;
        private bool wasBattleActive;
        private EnemyIntentKind? verifiedOrkIntent;
        private Transform pulsedButton;
        private Vector3 pulsedButtonOriginalScale;

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector2 value) =>
            IsFinite(value.x) && IsFinite(value.y);

        /// <summary>
        /// Creates the director host on demand. Only the Echo Well trial calls
        /// this, when it registers its own ORK encounter in
        /// <see cref="EchoWellBattlePresentationScope"/>; a session that never
        /// starts that encounter (including the mainline Title and S00 flow)
        /// never creates the host or runs its per-frame update.
        /// </summary>
        internal static void EnsureInstance()
        {
            if (instance != null || !RpgLazyEffectHost.CanCreate)
                return;
            var go = new GameObject("BattleClashVfxDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BattleClashVfxDirector>();
        }

        /// <summary>
        /// Sets or clears an ORK-verified enemy intent from an authoritative
        /// combat bridge. Passing null disables command button pulsing so the
        /// director never misleads players with guessed move recommendations.
        /// </summary>
        public void SetVerifiedOrkIntent(EnemyIntentKind? intent)
        {
            verifiedOrkIntent = intent;
            if (!intent.HasValue)
                RestorePulsedButton();
        }

        /// <summary>
        /// Echo Well presentation is explicit opt-in: a non-Whitewater battle
        /// is <see cref="BattleContextMode.EchoWellParty"/> only when
        /// <paramref name="echoWellTrialRegistered"/> is true (see
        /// <see cref="EchoWellBattlePresentationScope"/>). Ally count alone
        /// never implies Echo Well; the fallback is <see cref="BattleContextMode.Generic"/>.
        /// </summary>
        public static BattleContextMode DetectContext(bool whitewaterActive, int allyCount,
            bool echoWellTrialRegistered = false)
        {
            if (whitewaterActive)
                return allyCount <= 1
                    ? BattleContextMode.WhitewaterSolo
                    : BattleContextMode.WhitewaterBridgehead;
            return echoWellTrialRegistered
                ? BattleContextMode.EchoWellParty
                : BattleContextMode.Generic;
        }

        /// <summary>
        /// <see cref="DetectContext"/> for <paramref name="party"/>'s battle,
        /// reading the explicit Echo Well registration for that exact party.
        /// </summary>
        public static BattleContextMode DetectContextFor(OrkPartyBridge party,
            bool whitewaterActive, int allyCount) =>
            DetectContext(whitewaterActive, allyCount,
                EchoWellBattlePresentationScope.IsRegisteredFor(party));

        public static string FormatContextSubtitle(BattleContextMode mode, bool zh)
        {
            switch (mode)
            {
                case BattleContextMode.EchoWellParty:
                    return zh
                        ? "钟岭声井 · 声学协同救援"
                        : "ECHO WELL · ACOUSTIC RESCUE FORMATION";
                case BattleContextMode.WhitewaterSolo:
                case BattleContextMode.WhitewaterBridgehead:
                case BattleContextMode.Generic:
                    // Neutral: retired Whitewater framing and unregistered battles claim no subtitle.
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        public static RecommendedCommand ComputeRecommendedCommand(EnemyIntentKind? verifiedIntent)
        {
            if (!verifiedIntent.HasValue)
                return RecommendedCommand.None;

            switch (verifiedIntent.Value)
            {
                case EnemyIntentKind.ChargedLunge:
                    return RecommendedCommand.Guard;
                case EnemyIntentKind.Recovering:
                    return RecommendedCommand.Attack;
                default:
                    return RecommendedCommand.None;
            }
        }

        public static (Vector2 offset, float flash) EvaluateCardRecoil(
            float normalizedTime, Vector2 impulse)
        {
            if (!IsFinite(normalizedTime) || !IsFinite(impulse))
                return (Vector2.zero, 0f);

            float t = Mathf.Clamp01(normalizedTime);
            if (t >= 1f || impulse.sqrMagnitude < 0.0001f)
                return (Vector2.zero, 0f);

            float decay = (1f - t) * (1f - t);
            float osc = Mathf.Cos(t * Mathf.PI * 3f);
            Vector2 offset = impulse * (decay * osc);
            float flash = t < 0.4f ? 1f - (t / 0.4f) : 0f;
            return (offset, Mathf.Clamp01(flash));
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }
            instance = this;
            BuildOverlay();
        }

        private void BuildOverlay()
        {
            // Pure visual VFX layer: no GraphicRaycaster, zero input blocking.
            canvasObject = new GameObject("Battle clash VFX canvas",
                typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 127;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
            RpgUiTheme.FitReferenceArea(scaler);

            var rootObj = new GameObject("Battle clash VFX root", typeof(RectTransform));
            rootObj.transform.SetParent(canvasObject.transform, false);
            fxRoot = (RectTransform)rootObj.transform;
            fxRoot.anchorMin = Vector2.zero;
            fxRoot.anchorMax = Vector2.one;
            fxRoot.offsetMin = Vector2.zero;
            fxRoot.offsetMax = Vector2.zero;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateEffects(dt);
            UpdateRecoils(dt);

            // The fixed slash/recoil layout belongs to the Echo Well trial HUD.
            // Observe only the explicitly registered trial party: no per-frame
            // scene-wide scan, and no Echo Well VFX on any other ORK battle.
            OrkPartyBridge party = EchoWellBattlePresentationScope.Owner;
            bool active = party != null && party.BattleInProgress && !EchoWellOrkParty.HasRoleEncounter(party) &&
                !WhitewaterDefenseEncounter.OwnsBattlePresentation(party);
            if (!active)
            {
                if (wasBattleActive)
                {
                    wasBattleActive = false;
                    prevSnapshots = null;
                    verifiedOrkIntent = null;
                    RestorePulsedButton();
                    RestoreAllRecoils();
                }
                return;
            }

            if (!wasBattleActive)
            {
                wasBattleActive = true;
                verifiedOrkIntent = null;
                prevSnapshots = null;
            }

            OrkPartyBridge.BattleUnitSnapshot[] current = party.CaptureBattleSnapshots();
            if (prevSnapshots != null && current != null)
                ObserveOrkExchange(prevSnapshots, current);
            prevSnapshots = current;

            UpdateRecommendedButtonPulse();
        }

        private void ObserveOrkExchange(
            OrkPartyBridge.BattleUnitSnapshot[] previous,
            OrkPartyBridge.BattleUnitSnapshot[] current)
        {
            int count = Mathf.Min(previous.Length, current.Length);
            int allyIdx = 0;
            for (int i = 0; i < count; i++)
            {
                var prev = previous[i];
                var cur = current[i];
                int loss = Mathf.Max(0, prev.Hp - cur.Hp);
                if (cur.IsEnemy)
                {
                    if (loss > 0)
                    {
                        SpawnSlashArc(new Vector2(322f, 144f), -32f,
                            new Color(1f, 0.88f, 0.48f, 0.95f));
                        TriggerNamedCardRecoil("S00 enemy card",
                            new Vector2(18f, 0f), new Color(1f, 0.92f, 0.72f, 1f));
                    }
                }
                else
                {
                    if (loss > 0)
                    {
                        float y = 144f - Mathf.Clamp(allyIdx, 0, 2) * 50f;
                        SpawnSlashArc(new Vector2(-322f, y), 28f,
                            new Color(0.96f, 0.28f, 0.24f, 0.95f));
                        TriggerNamedCardRecoil("S00 ally card " + allyIdx,
                            new Vector2(-18f, 0f), new Color(0.95f, 0.30f, 0.28f, 1f));
                    }
                    else if (!prev.Defending && cur.Defending)
                    {
                        float y = 144f - Mathf.Clamp(allyIdx, 0, 2) * 50f;
                        SpawnGuardPulse(new Vector2(-322f, y));
                    }
                    allyIdx++;
                }
            }
        }

        private void SpawnSlashArc(Vector2 anchoredPos, float angleDeg, Color color)
        {
            if (fxRoot == null || !IsFinite(anchoredPos) || !IsFinite(angleDeg)) return;
            var obj = new GameObject("Battle slash VFX",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(fxRoot, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var img = obj.GetComponent<Image>();
            img.sprite = CombatImpactVfxKit.SlashArcSprite();
            img.color = color;
            img.raycastTarget = false;

            // White-hot inner blade gleam.
            Image core = CreateChildSprite(rect, "Battle slash core",
                CombatImpactVfxKit.SlashArcSprite(),
                new Vector2(36f, 12f), new Color(1f, 0.98f, 0.92f, 0.95f));

            // Expanding pixel shockwave ring at the strike point.
            Image ring = CreateChildSprite(rect, "Battle slash ring",
                CombatImpactVfxKit.ImpactRingSprite(),
                new Vector2(20f, 20f), new Color(1f, 0.95f, 0.82f, 0.82f));

            // 8 directional pixel sparks spraying out from impact.
            const int sparkCount = 8;
            var sparkRects = new RectTransform[sparkCount];
            var sparkImages = new Image[sparkCount];
            Color sparkTint = Color.Lerp(color, Color.white, 0.45f);
            for (int i = 0; i < sparkCount; i++)
            {
                float sz = i % 3 == 0 ? 10f : 7f;
                Image spark = CreateChildSprite(rect, "Battle slash spark " + i,
                    CombatImpactVfxKit.SparkSprite(),
                    new Vector2(sz, sz), sparkTint);
                sparkRects[i] = spark.rectTransform;
                sparkImages[i] = spark;
            }

            effects.Add(new ClashEffect
            {
                Root = obj,
                Rect = rect,
                Image = img,
                CoreImage = core,
                RingRect = ring.rectTransform,
                RingImage = ring,
                SparkRects = sparkRects,
                SparkImages = sparkImages,
                BaseColor = color,
                StartSize = new Vector2(54f, 26f),
                EndSize = new Vector2(228f, 36f),
                BaseAngleDeg = angleDeg,
                SparkRadius = 74f,
                Elapsed = 0f,
                Duration = 0.26f
            });
        }

        private void SpawnGuardPulse(Vector2 anchoredPos)
        {
            if (fxRoot == null || !IsFinite(anchoredPos)) return;
            var obj = new GameObject("Battle guard pulse VFX",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(fxRoot, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            var img = obj.GetComponent<Image>();
            Color color = new Color(0.56f, 0.84f, 1f, 0.88f);
            img.sprite = CombatImpactVfxKit.GuardWardSprite();
            img.color = color;
            img.raycastTarget = false;

            Image core = CreateChildSprite(rect, "Battle guard core",
                CombatImpactVfxKit.GuardWardSprite(),
                new Vector2(224f, 38f), new Color(0.86f, 0.96f, 1f, 0.65f));

            const int sparkCount = 6;
            var sparkRects = new RectTransform[sparkCount];
            var sparkImages = new Image[sparkCount];
            Color sparkTint = new Color(0.76f, 0.94f, 1f, 0.92f);
            for (int i = 0; i < sparkCount; i++)
            {
                Image spark = CreateChildSprite(rect, "Battle guard spark " + i,
                    CombatImpactVfxKit.SparkSprite(),
                    new Vector2(8f, 8f), sparkTint);
                sparkRects[i] = spark.rectTransform;
                sparkImages[i] = spark;
            }

            effects.Add(new ClashEffect
            {
                Root = obj,
                Rect = rect,
                Image = img,
                CoreImage = core,
                SparkRects = sparkRects,
                SparkImages = sparkImages,
                BaseColor = color,
                StartSize = new Vector2(236f, 44f),
                EndSize = new Vector2(276f, 64f),
                BaseAngleDeg = 90f,
                SparkRadius = 64f,
                Elapsed = 0f,
                Duration = 0.30f
            });
        }

        private static Image CreateChildSprite(
            RectTransform parent, string name, Sprite sprite, Vector2 size, Color color)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void TriggerNamedCardRecoil(string cardName, Vector2 impulse, Color flashColor)
        {
            if (!IsFinite(impulse)) return;
            GameObject cardObj = GameObject.Find(cardName);
            if (cardObj == null) return;
            var rect = cardObj.GetComponent<RectTransform>();
            var img = cardObj.GetComponent<Image>();
            if (rect == null || img == null) return;

            if (recoils.TryGetValue(rect, out CardRecoil existing))
            {
                rect.anchoredPosition = existing.RestPosition;
                rect.localScale = existing.RestScale;
                img.color = existing.RestColor;
            }

            recoils[rect] = new CardRecoil
            {
                Rect = rect,
                Image = img,
                RestPosition = rect.anchoredPosition,
                RestScale = rect.localScale,
                RestColor = img.color,
                Impulse = impulse,
                FlashColor = flashColor,
                Elapsed = 0f,
                Duration = 0.26f
            };
        }

        private void UpdateEffects(float dt)
        {
            if (!IsFinite(dt) || dt <= 0f || effects.Count == 0) return;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                ClashEffect fx = effects[i];
                if (fx.Root == null)
                {
                    effects.RemoveAt(i);
                    continue;
                }
                fx.Elapsed += dt;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                fx.Rect.sizeDelta = Vector2.Lerp(fx.StartSize, fx.EndSize, easeOut);
                Color c = fx.BaseColor;
                c.a = fx.BaseColor.a * (1f - t * t);
                fx.Image.color = c;

                if (fx.CoreImage != null)
                {
                    fx.CoreImage.rectTransform.sizeDelta = fx.Rect.sizeDelta * new Vector2(0.76f, 0.45f);
                    Color coreColor = fx.CoreImage.color;
                    coreColor.a = Mathf.Clamp01(1f - t * 2.2f);
                    fx.CoreImage.color = coreColor;
                }

                if (fx.RingRect != null && fx.RingImage != null)
                {
                    float ringSize = Mathf.Lerp(24f, 116f, easeOut);
                    fx.RingRect.sizeDelta = new Vector2(ringSize, ringSize);
                    Color ringColor = fx.RingImage.color;
                    ringColor.a = 0.82f * (1f - t) * (1f - t);
                    fx.RingImage.color = ringColor;
                }

                if (fx.SparkRects != null && fx.SparkImages != null)
                {
                    int count = fx.SparkRects.Length;
                    for (int s = 0; s < count; s++)
                    {
                        if (fx.SparkRects[s] == null || fx.SparkImages[s] == null)
                            continue;
                        fx.SparkRects[s].anchoredPosition = CombatImpactVfxKit.EvaluateSparkOffset(
                            s, count, fx.BaseAngleDeg, t, fx.SparkRadius);
                        Color sc = fx.SparkImages[s].color;
                        sc.a = Mathf.Clamp01((1f - t) * 1.15f);
                        fx.SparkImages[s].color = sc;
                    }
                }

                if (fx.Elapsed >= fx.Duration)
                {
                    RpgPresentationMath.DestroySafe(fx.Root);
                    effects.RemoveAt(i);
                }
            }
        }

        private void UpdateRecoils(float dt)
        {
            if (!IsFinite(dt) || dt <= 0f || recoils.Count == 0) return;
            var finished = new List<RectTransform>();
            foreach (var pair in recoils)
            {
                CardRecoil r = pair.Value;
                if (r.Rect == null || r.Image == null)
                {
                    finished.Add(pair.Key);
                    continue;
                }
                r.Elapsed += dt;
                float t = Mathf.Clamp01(r.Elapsed / r.Duration);
                var (offset, flash) = EvaluateCardRecoil(t, r.Impulse);
                Vector2 squash = CombatImpactVfxKit.EvaluateSquashStretch(t, r.Impulse);
                float whiteFlash = CombatImpactVfxKit.EvaluateHitFlashWeight(t);

                r.Rect.anchoredPosition = r.RestPosition + offset;
                r.Rect.localScale = new Vector3(
                    r.RestScale.x * squash.x,
                    r.RestScale.y * squash.y,
                    r.RestScale.z);

                Color tinted = Color.Lerp(r.RestColor, r.FlashColor, flash * 0.72f);
                r.Image.color = Color.Lerp(tinted, Color.white, whiteFlash * 0.65f);

                if (r.Elapsed >= r.Duration)
                {
                    r.Rect.anchoredPosition = r.RestPosition;
                    r.Rect.localScale = r.RestScale;
                    r.Image.color = r.RestColor;
                    finished.Add(pair.Key);
                }
            }
            for (int i = 0; i < finished.Count; i++)
                recoils.Remove(finished[i]);
        }

        private void UpdateRecommendedButtonPulse()
        {
            RecommendedCommand rec = ComputeRecommendedCommand(verifiedOrkIntent);
            string targetName = rec == RecommendedCommand.Guard ? "S00 ORK guard"
                : rec == RecommendedCommand.Attack ? "S00 ORK attack"
                : null;

            GameObject targetObj = targetName != null ? GameObject.Find(targetName) : null;
            Button btn = targetObj != null ? targetObj.GetComponent<Button>() : null;
            Transform nextTarget = (btn != null && btn.interactable && targetObj.activeInHierarchy)
                ? targetObj.transform
                : null;

            if (pulsedButton != nextTarget)
            {
                RestorePulsedButton();
                pulsedButton = nextTarget;
                if (pulsedButton != null)
                    pulsedButtonOriginalScale = pulsedButton.localScale;
            }

            if (pulsedButton != null)
            {
                float s = 1f + 0.045f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f));
                // Pulse relative to the actual authored responsive UI scale.
                // Never replace a layout's non-unit dimensions with (1,1,1).
                pulsedButton.localScale = new Vector3(
                    pulsedButtonOriginalScale.x * s,
                    pulsedButtonOriginalScale.y * s,
                    pulsedButtonOriginalScale.z);
            }
        }

        private void RestorePulsedButton()
        {
            if (pulsedButton != null)
                pulsedButton.localScale = pulsedButtonOriginalScale;
            pulsedButton = null;
            pulsedButtonOriginalScale = Vector3.one;
        }

        private void RestoreAllRecoils()
        {
            foreach (var pair in recoils)
            {
                CardRecoil r = pair.Value;
                if (r.Rect != null)
                {
                    r.Rect.anchoredPosition = r.RestPosition;
                    r.Rect.localScale = r.RestScale;
                }
                if (r.Image != null) r.Image.color = r.RestColor;
            }
            recoils.Clear();
        }

        private void OnDestroy()
        {
            RestorePulsedButton();
            RestoreAllRecoils();
            for (int i = 0; i < effects.Count; i++)
                RpgPresentationMath.DestroySafe(effects[i]?.Root);
            effects.Clear();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
            if (instance == this)
                instance = null;
        }
    }
}
