using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Compact non-modal UGUI Quick-Launch Menu Dock &amp; Hotkey Strip bound directly
    /// to RpgMapMenuRouter. Exposes all 16 world-map world modals with their
    /// corresponding hardware hotkey hints (J/M/B/K/T/N/O/L/U/C/H/V/P/X/G/Y),
    /// active-modal highlight syncing, parent CanvasGroup interactability guards,
    /// and zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapQuickMenuDockHud : IDisposable
    {
        private readonly struct DockEntry
        {
            public readonly RpgMapModalKind Kind;
            public readonly string ShortLabelZh;
            public readonly string ShortLabelEn;

            public DockEntry(RpgMapModalKind kind, string shortLabelZh, string shortLabelEn)
            {
                Kind = kind;
                ShortLabelZh = shortLabelZh;
                ShortLabelEn = shortLabelEn;
            }
        }

        private static readonly DockEntry[] Entries =
        {
            new DockEntry(RpgMapModalKind.QuestJournal, "日志", "Log"),
            new DockEntry(RpgMapModalKind.WorldAtlas, "图志", "Atlas"),
            new DockEntry(RpgMapModalKind.CampMerchant, "营商", "Trade"),
            new DockEntry(RpgMapModalKind.Bestiary, "图鉴", "Beasts"),
            new DockEntry(RpgMapModalKind.FastTravelBeacons, "信标", "Warp"),
            new DockEntry(RpgMapModalKind.CartographyReputation, "堪舆", "Renown"),
            new DockEntry(RpgMapModalKind.SaveSlots, "存档", "Saves"),
            new DockEntry(RpgMapModalKind.FieldRumorAndLore, "传闻", "Rumor"),
            new DockEntry(RpgMapModalKind.ExpeditionMilestones, "远征", "Exped"),
            new DockEntry(RpgMapModalKind.CacheAndShortcut, "秘藏", "Cache"),
            new DockEntry(RpgMapModalKind.ExpeditionDigest, "手记", "Notes"),
            new DockEntry(RpgMapModalKind.BountyBoard, "悬赏", "Bounty"),
            new DockEntry(RpgMapModalKind.ExpeditionReadiness, "整备", "Gear"),
            new DockEntry(RpgMapModalKind.DangerTacticalBrief, "战备", "Brief"),
            new DockEntry(RpgMapModalKind.WorldGazetteer, "总录", "Places"),
            new DockEntry(RpgMapModalKind.TravelItinerary, "行程", "Route")
        };

        public const int PortraitLabelSize = 46;
        public const int PortraitLabelMinimum = 40;

        private readonly RpgMapMenuRouter _menuRouter;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _panel;
        private float _lastAspect = -1f;
        private bool _portraitLayout;
        private readonly Dictionary<RpgMapModalKind, Button> _buttons =
            new Dictionary<RpgMapModalKind, Button>();
        private readonly Font _font;
        private static readonly Color InactiveButtonColor = new Color(0.14f, 0.17f, 0.23f, 0.88f);
        private static readonly Color ActiveButtonColor = new Color(0.28f, 0.44f, 0.58f, 0.96f);
        private RpgMapModalKind _activeHighlightedModal = RpgMapModalKind.None;
        private bool _disposed;

        public bool IsDisposed => _disposed || _rootObject == null;
        public int DisplayedButtonCount => _buttons.Count;
        public RpgMapModalKind ActiveHighlightedModal => _activeHighlightedModal;

        public RpgMapQuickMenuDockHud(
            Transform parent,
            RpgMapMenuRouter menuRouter)
        {
            _menuRouter = menuRouter ?? throw new ArgumentNullException(nameof(menuRouter));
            _font = ResolveUiFont();

            _rootObject = new GameObject("MapQuickMenuDockHud", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 58;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject dock = CreateBox(
                _rootObject.transform,
                "QuickMenuDockPanel",
                // Reserve the top status strip and the upper-right minimap.
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -84f), new Vector2(760f, 68f),
                new Color(0.07f, 0.09f, 0.13f, 0.88f));

            _panel = (RectTransform)dock.transform;
            foreach (DockEntry entry in Entries)
            {
                RpgMapModalKind captured = entry.Kind;
                Button button = CreateActionButton(dock.transform, "DockBtn_" + entry.Kind,
                    _font, () => HandleDockButtonClicked(captured));
                _buttons.Add(entry.Kind, button);
            }

            LayoutDockButtons(false);
            RefreshActiveHighlight();
            RpgUiLocalization.Changed += RefreshCaptions;
            RpgInputAdapter.BindingOverridesChanged += RefreshCaptions;
        }

        private static string Caption(DockEntry entry, bool portrait)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            string name = chinese ? entry.ShortLabelZh : entry.ShortLabelEn;
            string shortcut = RpgInputAdapter.WorldModalKeyboardShortcutLabel(entry.Kind);
            return string.IsNullOrEmpty(shortcut) ? name : name + (portrait ? "\n[" : "[") + shortcut + "]";
        }

        private void RefreshCaptions()
        {
            if (IsDisposed) return;
            foreach (DockEntry entry in Entries)
            {
                if (_buttons.TryGetValue(entry.Kind, out var button) && button != null)
                    button.GetComponentInChildren<Text>().text = Caption(entry, _portraitLayout);
            }
        }

        public bool TryClickModalButton(RpgMapModalKind kind)
        {
            if (!_buttons.TryGetValue(kind, out Button btn) || !CanClick(btn))
            {
                return false;
            }

            RpgMapModalKind expected = _menuRouter.ActiveModal == kind
                ? RpgMapModalKind.None
                : kind;
            btn.onClick.Invoke();
            return !_menuRouter.IsDisposed && _menuRouter.ActiveModal == expected;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed || aspect <= 0f || float.IsNaN(aspect) || float.IsInfinity(aspect) ||
                Mathf.Abs(aspect - _lastAspect) < 0.001f)
                return;
            _lastAspect = aspect;
            bool portrait = aspect <= 0.75f;
            if (_portraitLayout != portrait)
            {
                _portraitLayout = portrait;
                LayoutDockButtons(portrait);
            }
            // At 320x800, four 0.204-height rows in the former 680-unit
            // panel produced only 34.68 physical pixels per touch target.
            // Spend additional vertical space only on very tall viewports;
            // the shorter portrait and landscape layouts keep their geometry.
            _panel.sizeDelta = new Vector2(760f, portrait ? (aspect <= 0.42f ? 880f : 680f) : 68f);
            // The dock, the map and the status rows share the 1280x720 Expand
            // fit, so the status rows' lower edge is already in dock units.
            // Keep the horizontal clearance from the expanded map unchanged.
            float statusBottom = RpgMapStatusOverlayHud.StatusRowsBottom(aspect);
            _panel.anchoredPosition = new Vector2(16f, -Mathf.Max(84f, Mathf.Ceil(statusBottom + 12f)));
        }

        private void LayoutDockButtons(bool portrait)
        {
            // Keep the exact desktop x extent so an expanded right-hand map
            // still fits. Portrait spends vertical space on larger controls.
            _panel.sizeDelta = new Vector2(760f, portrait ? 680f : 68f);
            int cols = portrait ? 4 : 8;
            int rows = portrait ? 4 : 2;
            float cellW = 0.98f / cols;
            float cellH = 0.88f / rows;
            float yGap = portrait ? 0.008f : 0.02f;
            for (int i = 0; i < Entries.Length; i++)
            {
                DockEntry entry = Entries[i];
                var button = _buttons[entry.Kind];
                var rect = (RectTransform)button.transform;
                int row = i / cols;
                int col = i % cols;
                rect.anchorMin = new Vector2(0.01f + col * cellW + 0.003f,
                    0.94f - (row + 1) * cellH + yGap);
                rect.anchorMax = new Vector2(0.01f + (col + 1) * cellW - 0.003f,
                    0.94f - row * cellH - yGap);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = button.GetComponentInChildren<Text>();
                // The HUD uses a shared 1280-wide reference: at 320 pixels this
                // keeps letters above the old 7–8.5 px even when labels best-fit.
                label.fontSize = portrait ? PortraitLabelSize : 16;
                label.resizeTextMinSize = PortraitLabelMinimum;
                label.resizeTextMaxSize = PortraitLabelSize;
                label.resizeTextForBestFit = portrait;
                label.text = Caption(entry, portrait);
            }
        }

        public void RefreshActiveHighlight()
        {
            if (IsDisposed || _menuRouter.IsDisposed)
            {
                return;
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            RpgMapModalKind next = _menuRouter.ActiveModal;
            if (next == _activeHighlightedModal)
                return;

            // Refresh is called on every exploration tick. Only the old and
            // new choices can need a different tint after a modal transition.
            SetHighlight(_activeHighlightedModal, InactiveButtonColor);
            SetHighlight(next, ActiveButtonColor);
            _activeHighlightedModal = next;
        }

        private void SetHighlight(RpgMapModalKind kind, Color color)
        {
            if (_buttons.TryGetValue(kind, out var button) && button != null &&
                button.targetGraphic is Image image)
                image.color = color;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RefreshCaptions;
            RpgInputAdapter.BindingOverridesChanged -= RefreshCaptions;
            _buttons.Clear();
            DestroySafe(_rootObject);
        }

        private bool CanClick(Button button)
        {
            return !IsDisposed && !_menuRouter.IsDisposed &&
                _canvas != null && _canvas.isActiveAndEnabled && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private void HandleDockButtonClicked(RpgMapModalKind kind)
        {
            if (!_buttons.TryGetValue(kind, out Button btn) || !CanClick(btn))
            {
                return;
            }

            _menuRouter.ToggleModal(kind);
            RefreshActiveHighlight();
        }

        private static GameObject CreateBox(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var background = go.GetComponent<Image>();
            background.color = color;
            // Leave the gaps between action buttons transparent to pointer input.
            background.raycastTarget = false;
            return go;
        }

        private static Button CreateActionButton(
            Transform parent,
            string name,
            Font font,
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = InactiveButtonColor;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = image;
            btn.interactable = true;
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var txt = textGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 16;
            txt.raycastTarget = false;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            return btn;
        }

        private static Font ResolveUiFont()
        {
            // Match the existing Chinese story/field HUD font instead of relying
            // on platform-specific fallback glyphs in the Latin runtime font.
            Font font = Resources.Load<Font>("Fonts/RpgCjk");
            if (font != null)
            {
                return font;
            }

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return font;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}