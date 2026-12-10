using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgLiveCombatNumberKind
    {
        Damage = 0,
        CriticalDamage = 1,
        Heal = 2,
    }

    /// <summary>
    /// Live UGUI combat floating damage, critical-hit, and heal pop-up numbers with crisp dark outline,
    /// elastic rise arc, and automatic pool reuse. Zero IMGUI, zero raycast interception, and automatically
    /// cleared on scene transitions so Title/Entry smoke frames remain untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatFloatingDamageNumbersOverhaul : MonoBehaviour
    {
        public const int MaxPooledNumbers = 16;
        public const float DefaultLifetimeSeconds = 0.85f;
        private const float FadeStartNormalized = 0.65f;

        private static readonly Color DamageColor = new Color(0.99f, 0.94f, 0.78f, 1f);
        private static readonly Color CriticalColor = new Color(1.00f, 0.48f, 0.24f, 1f);
        private static readonly Color HealColor = new Color(0.45f, 0.96f, 0.68f, 1f);
        private static readonly Color OutlineInk = new Color(0.06f, 0.05f, 0.08f, 0.96f);

        private static RpgLiveCombatFloatingDamageNumbersOverhaul activeInstance;

        private sealed class FloatingEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text Label;
            public bool Active;
            public Vector3 WorldOrigin;
            public RpgLiveCombatNumberKind Kind;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public float HorizontalDrift;
        }

        private readonly List<FloatingEntry> pool = new List<FloatingEntry>(MaxPooledNumbers);
        private Canvas overlayCanvas;
        private RectTransform canvasRect;
        private bool visualsInitialized;
        private Font fallbackFont;
        private int driftParity;

        public int ActivePopupCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].Active)
                        count++;
                }

                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
        }

        public static RpgLiveCombatFloatingDamageNumbersOverhaul Instance
        {
            get
            {
                if (activeInstance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return activeInstance;
            }
        }

        private static void EnsureRuntimeInstance()
        {
            if (activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCombatFloatingDamageNumbersOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();
        }

        public static bool EmitDamage(Vector3 worldPosition, int amount, bool isCritical = false)
        {
            var instance = Instance;
            if (instance == null)
                return false;

            return instance.SpawnNumber(
                worldPosition,
                amount,
                isCritical ? RpgLiveCombatNumberKind.CriticalDamage : RpgLiveCombatNumberKind.Damage);
        }

        public static bool EmitHeal(Vector3 worldPosition, int amount)
        {
            var instance = Instance;
            if (instance == null)
                return false;

            return instance.SpawnNumber(worldPosition, amount, RpgLiveCombatNumberKind.Heal);
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            activeInstance = this;
            EnsureVisualHierarchy();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void Update()
        {
            if (ActivePopupCount == 0)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepPopups(dt, Camera.main);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearAllPopups();
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;

            var canvasGo = new GameObject(
                "LiveCombatFloatingNumbersCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            overlayCanvas = canvasGo.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 185;
            canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font popupFont = RpgUiLocalization.PresentationFont(fallbackFont);

            for (int i = 0; i < MaxPooledNumbers; i++)
            {
                var entryGo = new GameObject(
                    "CombatNumber_" + i,
                    typeof(RectTransform),
                    typeof(Text),
                    typeof(Outline),
                    typeof(Shadow));
                entryGo.transform.SetParent(canvasGo.transform, false);

                var rect = entryGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(160f, 44f);

                var label = entryGo.GetComponent<Text>();
                label.alignment = TextAnchor.MiddleCenter;
                label.fontStyle = FontStyle.Bold;
                label.fontSize = 24;
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                if (popupFont != null)
                    label.font = popupFont;

                var outline = entryGo.GetComponent<Outline>();
                outline.effectColor = OutlineInk;
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                var shadow = entryGo.GetComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.02f, 0.04f, 0.85f);
                shadow.effectDistance = new Vector2(2f, -2.5f);

                entryGo.SetActive(false);

                pool.Add(new FloatingEntry
                {
                    Root = entryGo,
                    Rect = rect,
                    Label = label,
                    Active = false,
                    Duration = DefaultLifetimeSeconds,
                });
            }
        }

        public bool SpawnNumber(Vector3 worldPosition, int amount, RpgLiveCombatNumberKind kind)
        {
            if (amount <= 0)
                return false;

            EnsureVisualHierarchy();

            FloatingEntry slot = AcquireSlot();
            if (slot == null)
                return false;

            slot.Active = true;
            slot.WorldOrigin = worldPosition;
            slot.Kind = kind;
            slot.BaseColor = GetKindColor(kind);
            slot.Elapsed = 0f;
            slot.Duration = kind == RpgLiveCombatNumberKind.CriticalDamage
                ? DefaultLifetimeSeconds + 0.15f
                : DefaultLifetimeSeconds;

            driftParity = (driftParity + 1) % 3;
            slot.HorizontalDrift = (driftParity - 1) * 18f;

            Font popupFont = RpgUiLocalization.PresentationFont(fallbackFont);
            if (popupFont != null)
                slot.Label.font = popupFont;

            slot.Label.text = FormatPopupText(amount, kind);
            slot.Label.fontSize = kind == RpgLiveCombatNumberKind.CriticalDamage ? 30 : 24;
            slot.Label.color = slot.BaseColor;
            slot.Rect.localScale = Vector3.one * EvaluatePopScale(0f, kind);
            slot.Root.SetActive(true);
            PositionEntry(slot, 0f, Camera.main);
            return true;
        }

        public void StepPopups(float deltaTime, Camera worldCamera = null)
        {
            if (deltaTime <= 0f)
                return;

            EnsureVisualHierarchy();

            for (int i = 0; i < pool.Count; i++)
            {
                FloatingEntry entry = pool[i];
                if (!entry.Active)
                    continue;

                entry.Elapsed += deltaTime;
                float normalized = Mathf.Clamp01(entry.Elapsed / Mathf.Max(0.05f, entry.Duration));
                if (normalized >= 1f)
                {
                    entry.Active = false;
                    entry.Root.SetActive(false);
                    continue;
                }

                float alpha = EvaluatePopupAlpha(normalized);
                Color c = entry.BaseColor;
                c.a = alpha;
                entry.Label.color = c;
                entry.Rect.localScale = Vector3.one * EvaluatePopScale(normalized, entry.Kind);
                PositionEntry(entry, normalized, worldCamera);
            }
        }

        public void ClearAllPopups()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Root != null)
                    pool[i].Root.SetActive(false);
            }
        }

        public string GetActivePopupTextAt(int activeIndex)
        {
            int seen = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    continue;

                if (seen == activeIndex)
                    return pool[i].Label != null ? pool[i].Label.text : string.Empty;
                seen++;
            }

            return string.Empty;
        }

        public static string FormatPopupText(int amount, RpgLiveCombatNumberKind kind)
        {
            int clamped = Mathf.Max(0, amount);
            switch (kind)
            {
                case RpgLiveCombatNumberKind.CriticalDamage:
                    return clamped + "!";
                case RpgLiveCombatNumberKind.Heal:
                    return "+" + clamped;
                default:
                    return clamped.ToString();
            }
        }

        public static float EvaluatePopOffsetY(float normalizedProgress)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            // Fast upward burst followed by gentle float.
            float easeOut = 1f - (1f - t) * (1f - t);
            return easeOut * 52f;
        }

        public static float EvaluatePopScale(float normalizedProgress, RpgLiveCombatNumberKind kind)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            float peak = kind == RpgLiveCombatNumberKind.CriticalDamage ? 1.36f : 1.14f;
            if (t < 0.18f)
                return Mathf.Lerp(0.75f, peak, t / 0.18f);
            if (t < 0.36f)
                return Mathf.Lerp(peak, 1.0f, (t - 0.18f) / 0.18f);
            return 1.0f;
        }

        public static float EvaluatePopupAlpha(float normalizedProgress)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            if (t <= FadeStartNormalized)
                return 1f;

            float fadeT = (t - FadeStartNormalized) / (1f - FadeStartNormalized);
            return Mathf.Clamp01(1f - fadeT);
        }

        private static Color GetKindColor(RpgLiveCombatNumberKind kind)
        {
            switch (kind)
            {
                case RpgLiveCombatNumberKind.CriticalDamage:
                    return CriticalColor;
                case RpgLiveCombatNumberKind.Heal:
                    return HealColor;
                default:
                    return DamageColor;
            }
        }

        private FloatingEntry AcquireSlot()
        {
            FloatingEntry oldest = null;
            float oldestElapsed = -1f;

            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active)
                    return pool[i];

                if (pool[i].Elapsed > oldestElapsed)
                {
                    oldestElapsed = pool[i].Elapsed;
                    oldest = pool[i];
                }
            }

            return oldest;
        }

        private void PositionEntry(FloatingEntry entry, float normalizedProgress, Camera worldCamera)
        {
            if (entry.Rect == null)
                return;

            Vector2 baseAnchored = Vector2.zero;
            if (worldCamera != null && canvasRect != null)
            {
                Vector3 screenPos = worldCamera.WorldToScreenPoint(entry.WorldOrigin + Vector3.up * 0.85f);
                if (screenPos.z >= 0f)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRect,
                        new Vector2(screenPos.x, screenPos.y),
                        null,
                        out baseAnchored);
                }
            }

            float offsetY = EvaluatePopOffsetY(normalizedProgress);
            float offsetX = entry.HorizontalDrift * normalizedProgress;
            entry.Rect.anchoredPosition = new Vector2(baseAnchored.x + offsetX, baseAnchored.y + offsetY);
        }
    }
}
