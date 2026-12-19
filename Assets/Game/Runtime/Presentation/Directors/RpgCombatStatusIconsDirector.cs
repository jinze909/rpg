using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum CombatStatusBadgeKind
    {
        GuardUp,
        Broken,
        Focus,
        Inspired,
        Wounded
    }

    /// <summary>
    /// Renders crisp 9x9 point-filtered pixel status-effect badges (GuardUp, Broken, Focus,
    /// Inspired, Wounded) with remaining-turn counters and last-turn expiry pulse in a compact
    /// non-blocking combat HUD strip. Respects RpgUiLocalization language and project font,
    /// clamps cleanly for 320x800 portrait screens, and hides automatically when combat ends.
    /// </summary>
    public sealed class RpgCombatStatusIconsDirector : MonoBehaviour
    {
        public const int MaxVisibleBadges = 5;
        private const int StatusSortingOrder = 160;
        private const float ContextPollInterval = 0.35f;
        private const float BadgeWidthPx = 56f;
        private const float BadgeHeightPx = 22f;
        private const float BadgeGapPx = 4f;
        private const float TopOffsetPx = 46f;

        private sealed class BadgeSlot
        {
            public GameObject Root;
            public RectTransform Rect;
            public RawImage Backdrop;
            public RawImage Icon;
            public Text Label;
        }

        private struct ActiveStatusEntry
        {
            public CombatStatusBadgeKind Kind;
            public int RemainingTurns;
        }

        private static RpgCombatStatusIconsDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _rowRect;
        private readonly List<BadgeSlot> _slots = new List<BadgeSlot>(MaxVisibleBadges);
        private readonly List<ActiveStatusEntry> _activeEntries = new List<ActiveStatusEntry>(MaxVisibleBadges);
        private readonly Dictionary<CombatStatusBadgeKind, Texture2D> _iconTextures =
            new Dictionary<CombatStatusBadgeKind, Texture2D>(MaxVisibleBadges);

        private string _appliedLanguage = string.Empty;
        private bool _localeSubscribed;
        private float _elapsed;
        private float _pollTimer;

        public static RpgCombatStatusIconsDirector Instance => _instance;
        public Canvas StatusCanvas => _canvas;
        public int ActiveBadgeCount => _activeEntries.Count;
        public bool IsStripVisible => _canvasRoot != null && _canvasRoot.activeSelf && _activeEntries.Count > 0;
        public int CachedTextureCount => _iconTextures.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCombatStatusIconsDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCombatStatusIconsDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                RpgPresentationMath.DestroySafe(gameObject);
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
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                if (_activeEntries.Count > 0 && !IsBattleActive())
                {
                    ClearStatuses();
                }
            }

            if (IsStripVisible)
            {
                StepBadges(dt);
            }
        }

        public void EnsureVisualsBuilt()
        {
            SubscribeLocalization();
            if (_canvasRoot != null)
            {
                return;
            }

            EnsureIconTexturesBuilt();

            _canvasRoot = new GameObject("CombatStatusIconsCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = StatusSortingOrder;
            _canvas.overrideSorting = true;

            var rowGo = new GameObject("CombatStatusBadgeRow", typeof(RectTransform));
            rowGo.transform.SetParent(_canvasRoot.transform, false);
            _rowRect = rowGo.GetComponent<RectTransform>();
            _rowRect.anchorMin = new Vector2(0.5f, 1f);
            _rowRect.anchorMax = new Vector2(0.5f, 1f);
            _rowRect.pivot = new Vector2(0.5f, 1f);
            _rowRect.sizeDelta = new Vector2(LayoutRowWidth(MaxVisibleBadges, Screen.width), BadgeHeightPx);
            _rowRect.anchoredPosition = new Vector2(0f, -TopOffsetPx);

            Font font = RpgUiLocalization.ResolveUiTextFont();
            _slots.Clear();
            for (int i = 0; i < MaxVisibleBadges; i++)
            {
                var slotGo = new GameObject("CombatStatusBadge_" + i, typeof(RectTransform), typeof(RawImage));
                slotGo.transform.SetParent(_rowRect, false);
                var rect = slotGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(BadgeWidthPx, BadgeHeightPx);

                var backdrop = slotGo.GetComponent<RawImage>();
                backdrop.color = new Color(0.08f, 0.07f, 0.09f, 0.84f);
                backdrop.raycastTarget = false;

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(slotGo.transform, false);
                var iconRect = iconGo.GetComponent<RectTransform>();
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(14f, 14f);
                iconRect.anchoredPosition = new Vector2(4f, 0f);

                var iconImg = iconGo.GetComponent<RawImage>();
                iconImg.raycastTarget = false;

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                labelGo.transform.SetParent(slotGo.transform, false);
                var labelRect = labelGo.GetComponent<RectTransform>();
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(20f, 1f);
                labelRect.offsetMax = new Vector2(-3f, -1f);

                var text = labelGo.GetComponent<Text>();
                text.font = font;
                text.fontSize = 11;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleLeft;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;

                slotGo.SetActive(false);
                _slots.Add(new BadgeSlot
                {
                    Root = slotGo,
                    Rect = rect,
                    Backdrop = backdrop,
                    Icon = iconImg,
                    Label = text
                });
            }

            _canvasRoot.SetActive(false);
        }

        public bool HasStatus(CombatStatusBadgeKind kind)
        {
            return GetRemainingTurns(kind) > 0;
        }

        public int GetRemainingTurns(CombatStatusBadgeKind kind)
        {
            for (int i = 0; i < _activeEntries.Count; i++)
            {
                if (_activeEntries[i].Kind == kind)
                {
                    return _activeEntries[i].RemainingTurns;
                }
            }

            return 0;
        }

        public void SetStatus(CombatStatusBadgeKind kind, int remainingTurns)
        {
            if (remainingTurns <= 0)
            {
                RemoveStatus(kind);
                return;
            }

            int clampedTurns = Mathf.Clamp(remainingTurns, 1, 99);
            for (int i = 0; i < _activeEntries.Count; i++)
            {
                if (_activeEntries[i].Kind == kind)
                {
                    _activeEntries[i] = new ActiveStatusEntry { Kind = kind, RemainingTurns = clampedTurns };
                    RefreshVisuals();
                    return;
                }
            }

            if (_activeEntries.Count < MaxVisibleBadges)
            {
                _activeEntries.Add(new ActiveStatusEntry { Kind = kind, RemainingTurns = clampedTurns });
            }
            else
            {
                _activeEntries[MaxVisibleBadges - 1] = new ActiveStatusEntry { Kind = kind, RemainingTurns = clampedTurns };
            }

            RefreshVisuals();
        }

        public void AdvanceTurn()
        {
            if (_activeEntries.Count == 0)
            {
                return;
            }

            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                int nextTurns = _activeEntries[i].RemainingTurns - 1;
                if (nextTurns <= 0)
                {
                    _activeEntries.RemoveAt(i);
                }
                else
                {
                    _activeEntries[i] = new ActiveStatusEntry
                    {
                        Kind = _activeEntries[i].Kind,
                        RemainingTurns = nextTurns
                    };
                }
            }

            RefreshVisuals();
        }

        public void RemoveStatus(CombatStatusBadgeKind kind)
        {
            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                if (_activeEntries[i].Kind == kind)
                {
                    _activeEntries.RemoveAt(i);
                }
            }

            RefreshVisuals();
        }

        public void ClearStatuses()
        {
            _activeEntries.Clear();
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepBadges(float deltaTime)
        {
            if (!IsStripVisible)
            {
                return;
            }

            if (!string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                RefreshVisuals();
            }

            float dt = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            for (int i = 0; i < _activeEntries.Count && i < _slots.Count; i++)
            {
                ActiveStatusEntry entry = _activeEntries[i];
                ResolveStatusStyle(entry.Kind, out _, out Color accent);
                bool expiring = entry.RemainingTurns == 1;
                float speed = expiring ? 9.0f : 4.5f;
                float amp = expiring ? 0.28f : 0.15f;
                float pulse = (1f - amp) + amp * Mathf.Sin(_elapsed * speed + i * 0.9f);

                _slots[i].Icon.color = new Color(
                    Mathf.Clamp01(accent.r * pulse + 0.12f),
                    Mathf.Clamp01(accent.g * pulse + 0.12f),
                    Mathf.Clamp01(accent.b * pulse + 0.12f),
                    1f);

                _slots[i].Backdrop.color = expiring
                    ? new Color(0.18f, 0.12f, 0.08f, 0.88f)
                    : new Color(0.08f, 0.07f, 0.09f, 0.84f);
            }
        }

        public Texture2D GetIconTexture(CombatStatusBadgeKind kind)
        {
            EnsureIconTexturesBuilt();
            return _iconTextures.TryGetValue(kind, out Texture2D tex) ? tex : null;
        }

        public static void ResolveStatusStyle(CombatStatusBadgeKind kind, out string shortLabel, out Color accentColor)
        {
            switch (kind)
            {
                case CombatStatusBadgeKind.Broken:
                    shortLabel = RpgUiLocalization.Get("fx.combat_status.broken");
                    accentColor = new Color(1.00f, 0.78f, 0.30f, 1f);
                    break;

                case CombatStatusBadgeKind.Focus:
                    shortLabel = RpgUiLocalization.Get("fx.combat_status.focus");
                    accentColor = new Color(0.56f, 0.88f, 0.98f, 1f);
                    break;

                case CombatStatusBadgeKind.Inspired:
                    shortLabel = RpgUiLocalization.Get("fx.combat_status.inspired");
                    accentColor = new Color(0.52f, 0.92f, 0.64f, 1f);
                    break;

                case CombatStatusBadgeKind.Wounded:
                    shortLabel = RpgUiLocalization.Get("fx.combat_status.wounded");
                    accentColor = new Color(0.96f, 0.40f, 0.36f, 1f);
                    break;

                default:
                    shortLabel = RpgUiLocalization.Get("fx.combat_status.guard");
                    accentColor = new Color(0.76f, 0.86f, 0.96f, 1f);
                    break;
            }
        }

        public static float LayoutRowWidth(int activeCount, float screenWidth)
        {
            int count = Mathf.Clamp(activeCount, 0, MaxVisibleBadges);
            if (count == 0)
            {
                return 0f;
            }

            float ideal = count * BadgeWidthPx + (count - 1) * BadgeGapPx;
            float safeScreen = Mathf.Max(0f, RpgPresentationMath.SanitizeFinite(screenWidth, 320f));
            if (safeScreen <= 0f)
            {
                return ideal;
            }

            float maxAllowed = Mathf.Max(BadgeWidthPx, safeScreen - 24f);
            return Mathf.Min(ideal, maxAllowed);
        }

        public void CleanupVisuals()
        {
            UnsubscribeLocalization();
            _activeEntries.Clear();
            _slots.Clear();
            _appliedLanguage = string.Empty;

            if (_canvasRoot != null)
            {
                RpgPresentationMath.DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _rowRect = null;
            }

            foreach (var kvp in _iconTextures)
            {
                if (kvp.Value != null)
                {
                    RpgPresentationMath.DestroySafe(kvp.Value);
                }
            }

            _iconTextures.Clear();
        }

        private void SubscribeLocalization()
        {
            if (_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _localeSubscribed = true;
        }

        private void UnsubscribeLocalization()
        {
            if (!_localeSubscribed)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _localeSubscribed = false;
        }

        private void HandleLocaleChanged()
        {
            if (_canvasRoot == null)
            {
                return;
            }

            if (_activeEntries.Count == 0)
            {
                _appliedLanguage = RpgUiLocalization.Language;
                Font font = RpgUiLocalization.ResolveUiTextFont();
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i]?.Label != null)
                    {
                        _slots[i].Label.font = font;
                    }
                }

                return;
            }

            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            if (_activeEntries.Count == 0)
            {
                if (_canvasRoot != null && _canvasRoot.activeSelf)
                {
                    _canvasRoot.SetActive(false);
                }

                return;
            }

            EnsureVisualsBuilt();
            _appliedLanguage = RpgUiLocalization.Language;
            Font font = RpgUiLocalization.ResolveUiTextFont();

            int count = Mathf.Min(_activeEntries.Count, _slots.Count);
            float rowWidth = LayoutRowWidth(count, Screen.width);
            _rowRect.sizeDelta = new Vector2(rowWidth, BadgeHeightPx);

            float slotW = count > 0
                ? Mathf.Floor((rowWidth - (count - 1) * BadgeGapPx) / count)
                : BadgeWidthPx;

            for (int i = 0; i < _slots.Count; i++)
            {
                BadgeSlot slot = _slots[i];
                if (i >= count)
                {
                    slot.Root.SetActive(false);
                    continue;
                }

                ActiveStatusEntry entry = _activeEntries[i];
                ResolveStatusStyle(entry.Kind, out string shortLabel, out Color accent);

                slot.Rect.sizeDelta = new Vector2(slotW, BadgeHeightPx);
                slot.Rect.anchoredPosition = new Vector2(i * (slotW + BadgeGapPx), 0f);
                slot.Backdrop.color = entry.RemainingTurns == 1
                    ? new Color(0.18f, 0.12f, 0.08f, 0.88f)
                    : new Color(0.08f, 0.07f, 0.09f, 0.84f);
                slot.Icon.texture = GetIconTexture(entry.Kind);
                slot.Icon.color = accent;
                slot.Label.font = font;
                slot.Label.text = shortLabel + " " + entry.RemainingTurns;
                slot.Label.color = Color.Lerp(Color.white, accent, 0.30f);
                slot.Root.SetActive(true);
            }

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }
        }

        private void EnsureIconTexturesBuilt()
        {
            if (_iconTextures.Count == MaxVisibleBadges)
            {
                return;
            }

            RegisterIcon(CombatStatusBadgeKind.GuardUp, new[]
            {
                "..#####..",
                ".#ooooo#.",
                ".#oOOOo#.",
                ".#oOOOo#.",
                ".#oOOOo#.",
                "..#oOo#..",
                "..#oOo#..",
                "...#o#...",
                "....#...."
            });

            RegisterIcon(CombatStatusBadgeKind.Broken, new[]
            {
                "....#....",
                "...#o#...",
                "..#oOo#..",
                ".#oO#Oo#.",
                "#oO...Oo#",
                ".#oO#Oo#.",
                "..#oOo#..",
                "...#o#...",
                "....#...."
            });

            RegisterIcon(CombatStatusBadgeKind.Focus, new[]
            {
                "...###...",
                ".##ooo##.",
                ".#o...o#.",
                "#o..O..o#",
                "#o.OOO.o#",
                "#o..O..o#",
                ".#o...o#.",
                ".##ooo##.",
                "...###..."
            });

            RegisterIcon(CombatStatusBadgeKind.Inspired, new[]
            {
                "....#....",
                "...#o#...",
                "..#oOo#..",
                ".#oOOOo#.",
                "...#o#...",
                "...#o#...",
                "..#oOo#..",
                "..#ooo#..",
                "..#####.."
            });

            RegisterIcon(CombatStatusBadgeKind.Wounded, new[]
            {
                "....#....",
                "...#o#...",
                "...#o#...",
                "..#oOo#..",
                ".#oOOOo#.",
                ".#oOOOo#.",
                ".#oOOOo#.",
                "..#ooo#..",
                "...###..."
            });
        }

        private void RegisterIcon(CombatStatusBadgeKind kind, string[] rows)
        {
            if (_iconTextures.ContainsKey(kind))
            {
                return;
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCombatStatus_" + kind
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.14f, 0.10f, 0.08f, 0.96f);
            Color fill = new Color(0.92f, 0.90f, 0.86f, 1f);
            Color core = new Color(1f, 1f, 1f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[y * size + x] = c == 'O' ? core : (c == 'o' ? fill : (c == '#' ? outline : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _iconTextures[kind] = tex;
        }

        private static bool IsBattleActive()
        {
            return RpgBattleActivity.AnyBattleInProgress();
        }
    }
}
