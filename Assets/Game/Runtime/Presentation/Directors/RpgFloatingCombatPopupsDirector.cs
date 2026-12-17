using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum CombatPopupKind
    {
        Damage,
        CriticalDamage,
        Heal,
        Guard,
        Expose
    }

    /// <summary>
    /// Renders crisp, non-blocking floating combat numbers and status callouts (damage, crit, heal,
    /// guard, expose) with elastic pop-in scale, parabolic upward arc, dark ink outline, and clean
    /// lifecycle pooling.
    /// </summary>
    public sealed class RpgFloatingCombatPopupsDirector : MonoBehaviour
    {
        private const int PopupSortingOrder = 72;
        private const int MaxActivePopups = 24;
        private const float DefaultLifetime = 0.88f;

        private sealed class ActivePopup
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text Label;
            public CanvasGroup Group;
            public Vector2 OriginAnchor;
            public float HorizontalDriftPx;
            public float PeakHeightPx;
            public float Elapsed;
            public float Lifetime;
            public bool IsCritical;
            public CombatPopupKind Kind;
            public bool UseLocalizedStatusLabel;
        }

        private static RpgFloatingCombatPopupsDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private readonly List<ActivePopup> _activePopups = new List<ActivePopup>(MaxActivePopups);
        private int _spawnCounter;
        private bool _isSubscribedToLocaleChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static RpgFloatingCombatPopupsDirector Instance
        {
            get
            {
                if (_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return _instance;
            }
        }
        public Canvas PopupCanvas => _canvas;
        public int ActivePopupCount => _activePopups.Count;

        public string GetActivePopupText(int index)
        {
            if (index < 0 || index >= _activePopups.Count || _activePopups[index].Label == null)
            {
                return string.Empty;
            }

            return _activePopups[index].Label.text;
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgFloatingCombatPopupsDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgFloatingCombatPopupsDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _activePopups.Count == 0)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            StepPopups(dt);
        }

        public void EnsureCanvasBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _canvasRoot = new GameObject("FloatingCombatPopupsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = PopupSortingOrder;
            _canvas.overrideSorting = true;

            var scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            SubscribeLocaleChanged();
        }

        public bool TrySpawnHealthDelta(int before, int after, Camera view, Vector3 worldPosition)
        {
            if (before == after || view == null)
                return false;

            Vector3 point = view.WorldToViewportPoint(worldPosition);
            if (!(point.z > 0f && point.x >= 0f && point.x <= 1f &&
                point.y >= 0f && point.y <= 1f))
                return false;

            Rect viewport = view.rect;
            Vector2 anchor = new Vector2(viewport.x + point.x * viewport.width,
                viewport.y + point.y * viewport.height);
            if (after < before)
                SpawnDamage(before - after, anchor);
            else
                SpawnHeal(after - before, anchor);
            return true;
        }

        public void SpawnDamage(int amount, Vector2 normalizedViewportPos, bool isCritical = false)
        {
            int clamped = Mathf.Max(0, amount);
            string label = isCritical ? "-" + clamped + "!" : "-" + clamped;
            SpawnPopup(isCritical ? CombatPopupKind.CriticalDamage : CombatPopupKind.Damage, label, normalizedViewportPos);
        }

        public void SpawnHeal(int amount, Vector2 normalizedViewportPos)
        {
            int clamped = Mathf.Max(0, amount);
            SpawnPopup(CombatPopupKind.Heal, "+" + clamped, normalizedViewportPos);
        }

        public void SpawnStatus(CombatPopupKind kind, Vector2 normalizedViewportPos)
        {
            SpawnPopupInternal(kind, ResolveStatusLabel(kind), normalizedViewportPos, useLocalizedStatusLabel: true);
        }

        public void SpawnStatus(CombatPopupKind kind, string label, Vector2 normalizedViewportPos)
        {
            SpawnPopup(kind, label, normalizedViewportPos);
        }

        public void SpawnPopup(CombatPopupKind kind, string label, Vector2 normalizedViewportPos)
        {
            SpawnPopupInternal(kind, label, normalizedViewportPos, useLocalizedStatusLabel: false);
        }

        private void SpawnPopupInternal(CombatPopupKind kind, string label, Vector2 normalizedViewportPos, bool useLocalizedStatusLabel)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return;
            }

            EnsureCanvasBuilt();
            Font font = RpgUiLocalization.ResolveUiTextFont();

            if (_activePopups.Count >= MaxActivePopups)
            {
                RemovePopupAt(0);
            }

            float x = RpgPresentationMath.SanitizeFinite(normalizedViewportPos.x, 0.5f);
            float y = RpgPresentationMath.SanitizeFinite(normalizedViewportPos.y, 0.5f);
            Vector2 anchor = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));

            bool isCritical = kind == CombatPopupKind.CriticalDamage || kind == CombatPopupKind.Expose;
            int idx = _spawnCounter++;
            float driftDir = (idx % 2 == 0) ? 1f : -1f;
            float driftPx = driftDir * (14f + (idx % 3) * 7f);
            float peakHeightPx = isCritical ? 64f : 48f;

            var go = new GameObject("CombatPopup_" + idx, typeof(RectTransform), typeof(CanvasGroup), typeof(Text));
            go.transform.SetParent(_canvasRoot.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240f, 52f);
            rect.anchoredPosition = Vector2.zero;

            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var text = go.GetComponent<Text>();
            if (font != null)
            {
                text.font = font;
            }

            text.text = label.Trim();
            text.fontSize = isCritical ? 34 : 28;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = ResolvePopupColor(kind);
            text.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.06f, 0.10f, 0.96f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -3f);

            var entry = new ActivePopup
            {
                Root = go,
                Rect = rect,
                Label = text,
                Group = group,
                OriginAnchor = anchor,
                HorizontalDriftPx = driftPx,
                PeakHeightPx = peakHeightPx,
                Elapsed = 0f,
                Lifetime = isCritical ? DefaultLifetime + 0.14f : DefaultLifetime,
                IsCritical = isCritical,
                Kind = kind,
                UseLocalizedStatusLabel = useLocalizedStatusLabel
            };

            _activePopups.Add(entry);
            ApplyPopupPose(entry, 0f);
        }

        public void StepPopups(float deltaTime)
        {
            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                ActivePopup popup = _activePopups[i];
                if (popup.Root == null)
                {
                    _activePopups.RemoveAt(i);
                    continue;
                }

                popup.Elapsed += dt;
                float normalized = popup.Lifetime > 0.0001f ? popup.Elapsed / popup.Lifetime : 1f;
                if (normalized >= 1f)
                {
                    RemovePopupAt(i);
                    continue;
                }

                ApplyPopupPose(popup, normalized);
            }
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocaleChanged();
            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                if (_activePopups[i].Root != null)
                {
                    RpgPresentationMath.DestroySafe(_activePopups[i].Root);
                }
            }

            _activePopups.Clear();

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
            }
        }

        public static string ResolveStatusLabel(CombatPopupKind kind)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (kind)
            {
                case CombatPopupKind.Guard:
                    return chinese ? "格挡" : "GUARD";
                case CombatPopupKind.Expose:
                    return chinese ? "破防" : "EXPOSE";
                case CombatPopupKind.CriticalDamage:
                    return chinese ? "暴击" : "CRIT";
                case CombatPopupKind.Heal:
                    return chinese ? "回复" : "HEAL";
                default:
                    return chinese ? "命中" : "HIT";
            }
        }

        private void SubscribeLocaleChanged()
        {
            if (_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _isSubscribedToLocaleChanged = true;
        }

        private void UnsubscribeLocaleChanged()
        {
            if (!_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _isSubscribedToLocaleChanged = false;
        }

        private void HandleLocaleChanged()
        {
            if (_canvasRoot == null || _activePopups.Count == 0)
            {
                return;
            }

            Font font = RpgUiLocalization.ResolveUiTextFont();
            for (int i = 0; i < _activePopups.Count; i++)
            {
                ActivePopup popup = _activePopups[i];
                if (popup.Label == null)
                {
                    continue;
                }

                if (font != null)
                {
                    popup.Label.font = font;
                }

                if (popup.UseLocalizedStatusLabel)
                {
                    popup.Label.text = ResolveStatusLabel(popup.Kind);
                }
            }
        }

        public static Color ResolvePopupColor(CombatPopupKind kind)
        {
            switch (kind)
            {
                case CombatPopupKind.CriticalDamage:
                    return new Color(1.00f, 0.88f, 0.42f, 1f);
                case CombatPopupKind.Heal:
                    return new Color(0.45f, 0.94f, 0.66f, 1f);
                case CombatPopupKind.Guard:
                    return new Color(0.60f, 0.85f, 1.00f, 1f);
                case CombatPopupKind.Expose:
                    return new Color(1.00f, 0.72f, 0.30f, 1f);
                default:
                    return new Color(1.00f, 0.49f, 0.43f, 1f);
            }
        }

        public static float EvaluatePopScale(float normalizedTime, bool isCritical)
        {
            float t = Mathf.Clamp01(RpgPresentationMath.SanitizeFinite(normalizedTime, 0f));
            float peak = isCritical ? 1.48f : 1.32f;

            if (t < 0.14f)
            {
                float u = t / 0.14f;
                return Mathf.Lerp(0.62f, peak, 1f - Mathf.Pow(1f - u, 3f));
            }

            if (t < 0.34f)
            {
                float u = (t - 0.14f) / 0.20f;
                return Mathf.Lerp(peak, 1.0f, u * u);
            }

            return 1.0f;
        }

        public static Vector2 EvaluateArcOffset(float normalizedTime, float horizontalDriftPx, float peakHeightPx)
        {
            float t = Mathf.Clamp01(RpgPresentationMath.SanitizeFinite(normalizedTime, 0f));
            float drift = RpgPresentationMath.SanitizeFinite(horizontalDriftPx, 0f);
            float peak = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(peakHeightPx, 0f));

            float x = drift * (1f - Mathf.Pow(1f - t, 2f));
            // Smooth rising arc that lifts quickly and settles gently near the top
            float rise = Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI * 0.5f);
            float settle = t > 0.65f ? ((t - 0.65f) / 0.35f) * 8f : 0f;
            float y = peak * rise + settle;
            return new Vector2(Mathf.Round(x), Mathf.Round(y));
        }

        public static float EvaluateAlpha(float normalizedTime)
        {
            float t = Mathf.Clamp01(RpgPresentationMath.SanitizeFinite(normalizedTime, 0f));
            if (t <= 0.62f)
            {
                return 1f;
            }

            float u = (t - 0.62f) / 0.38f;
            return Mathf.Clamp01(1f - u * u);
        }

        private void ApplyPopupPose(ActivePopup popup, float normalizedTime)
        {
            Vector2 offset = EvaluateArcOffset(normalizedTime, popup.HorizontalDriftPx, popup.PeakHeightPx);
            float scale = EvaluatePopScale(normalizedTime, popup.IsCritical);
            float alpha = EvaluateAlpha(normalizedTime);

            popup.Rect.anchoredPosition = offset;
            popup.Rect.localScale = new Vector3(scale, scale, 1f);
            popup.Group.alpha = alpha;
        }

        private void RemovePopupAt(int index)
        {
            if (index < 0 || index >= _activePopups.Count)
            {
                return;
            }

            if (_activePopups[index].Root != null)
            {
                RpgPresentationMath.DestroySafe(_activePopups[index].Root);
            }

            _activePopups.RemoveAt(index);
        }
    }
}
