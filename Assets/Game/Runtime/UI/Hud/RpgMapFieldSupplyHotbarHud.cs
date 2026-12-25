using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// Compact non-modal UGUI Field Supply Hotbar bound to RpgMapSceneBootstrapper
    /// and RpgMapFieldSupplyUseService. Renders all 6 camp supplies with live
    /// stock counts, one-click field consumption, active timed buff countdown strip,
    /// read-only inventory snapshot readouts, parent CanvasGroup interactability guards,
    /// and zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapFieldSupplyHotbarHud : IDisposable
    {
        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldSupplyUseService _supplyUseService;
        private readonly Func<float> _clockSecondsProvider;
        private readonly Func<bool> _canReceiveWorldInput;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _panel;
        private const float PortraitPanelHeight = 700f;
        private bool? _portraitLayout;
        private readonly Text _feedbackText;
        private readonly Text _activeBuffsText;
        private readonly Font _font;
        private readonly Dictionary<string, Button> _slotButtons =
            new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<string, Text> _slotLabels =
            new Dictionary<string, Text>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _shortNameById =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private RpgMapFieldSupplyInventorySummary _lastInventorySnapshot;
        private readonly RpgMapFieldSupplySlotReadout[] _sampledSlots;
        private readonly string[] _shownShortcuts;
        private bool _disposed;
        private string _previewItem;
        private string _hoveredPreviewItem;
        private string _focusedPreviewItem;
        private bool _preferHoverPreview;
        private RpgMapFieldSupplyUseResult? _lastUseResult;
        private bool? _displayChinese;

        public bool IsDisposed => _disposed || _rootObject == null;
        internal RectTransform PanelRect => _panel;
        public RpgMapFieldSupplyUseService SupplyUseService => _supplyUseService;
        public RpgMapFieldSupplyInventorySummary LastInventorySnapshot =>
            new RpgMapFieldSupplyInventorySummary(
                TotalOwnedSupplyCount, DistinctOwnedSupplyKinds, ActiveBuffCount,
                _lastInventorySnapshot.ActiveBuffSummaryZh,
                (RpgMapFieldSupplySlotReadout[])_sampledSlots.Clone(), InventorySummaryText);
        public int TotalOwnedSupplyCount => _lastInventorySnapshot.TotalOwnedItems;
        public int DistinctOwnedSupplyKinds => _lastInventorySnapshot.DistinctOwnedKinds;
        public int ActiveBuffCount => _lastInventorySnapshot.ActiveBuffCount;
        public string InventorySummaryText => _lastInventorySnapshot.SummaryZh;
        public int DisplayedSlotCount => _slotButtons.Count;
        public string FeedbackText => _feedbackText != null ? _feedbackText.text : string.Empty;
        public string ActiveBuffsText => _activeBuffsText != null ? _activeBuffsText.text : string.Empty;

        public RpgMapFieldSupplyHotbarHud(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapFieldSupplyUseService supplyUseService = null,
            Func<float> clockSecondsProvider = null,
            Func<bool> canReceiveWorldInput = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            // A standalone hotbar must consume from the same authoritative
            // inventory that the merchant, world HUD and saved game use.
            _supplyUseService = supplyUseService ?? _bootstrapper.CreateFieldSupplyUseService();
            _clockSecondsProvider = clockSecondsProvider ?? (() => Time.unscaledTime);
            _canReceiveWorldInput = canReceiveWorldInput ?? (() => true);
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            int supplyCount = RpgMapBountyAndSupplyCatalog.GetCampSupplies().Count;
            _sampledSlots = new RpgMapFieldSupplySlotReadout[supplyCount];
            _shownShortcuts = new string[supplyCount];

            _rootObject = new GameObject("MapFieldSupplyHotbarHud", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 59;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject bar = CreateBox(
                _rootObject.transform,
                "SupplyHotbarPanel",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(680f, 136f),
                new Color(0.07f, 0.09f, 0.13f, 0.88f));
            _panel = (RectTransform)bar.transform;

            _activeBuffsText = CreateText(
                bar.transform,
                "ActiveBuffsLabel",
                new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.98f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.88f, 0.56f, 1f));

            _feedbackText = CreateText(
                bar.transform,
                "FeedbackLabel",
                new Vector2(0.03f, 0.43f), new Vector2(0.97f, 0.70f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            BuildSupplySlots(bar.transform);
            RpgUiLocalization.Changed += RefreshLocalizedCopy;
            Refresh(0f);
        }

        private void RefreshLocalizedCopy()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            _displayChinese = chinese;

            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                if (_slotLabels.TryGetValue(item.Id, out Text lbl) && lbl != null)
                {
                    int owned = _sampledSlots[i].OwnedCount;
                    string shortcut = RpgInputAdapter.WorldSupplyKeyboardShortcutLabel(i);
                    string shortName = chinese ? _shortNameById[item.Id] : EnglishSupplyName(item.Id);
                    lbl.text = string.IsNullOrEmpty(shortcut)
                        ? shortName + "\n×" + owned
                        : shortcut + ":" + shortName + "\n×" + owned;
                    _shownShortcuts[i] = shortcut;
                }
            }

            RenderFeedback();

            if (_activeBuffsText != null && _lastInventorySnapshot.Slots != null)
            {
                _activeBuffsText.text = chinese
                    ? _lastInventorySnapshot.ActiveBuffCount > 0
                        ? string.Format(RpgUiLocalization.Get("map.field.supply.hotbar.buffs", RpgUiLocalization.Chinese),
                            _lastInventorySnapshot.ActiveBuffSummaryZh)
                        : RpgUiLocalization.Get("map.field.supply.hotbar.buffs_none", RpgUiLocalization.Chinese)
                    : EnglishBuffSummary();
            }
        }

        public bool HasUsableSupply(string itemId)
        {
            return !IsDisposed && _supplyUseService.HasUsableSupply(itemId);
        }

        public bool TryClickUseSupply(string itemId, float nowSeconds)
        {
            if (!CanReceiveInput() || string.IsNullOrEmpty(itemId) || !IsValidClock(nowSeconds))
            {
                return false;
            }

            Refresh(nowSeconds);
            return TryUseSupply(itemId, nowSeconds);
        }

        public void Refresh(float nowSeconds)
        {
            if (IsDisposed || _bootstrapper.IsDisposed || !IsValidClock(nowSeconds))
            {
                return;
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            bool languageChanged = _displayChinese != chinese;
            _displayChinese = chinese;
            bool snapshotDirty = _lastInventorySnapshot.Slots == null;

            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                int owned = _supplyUseService.GetOwnedCount(item.Id);
                bool hasStock = owned > 0;
                float seconds = _supplyUseService.GetRemainingBuffSeconds(item.Id, nowSeconds);
                var last = _sampledSlots[i];
                if (last.OwnedCount != owned || Mathf.CeilToInt(last.RemainingBuffSeconds) != Mathf.CeilToInt(seconds))
                    snapshotDirty = true;
                // Public snapshots retain full timing precision. The HUD
                // reads whole seconds, and only rebuilds its display on change.
                _sampledSlots[i] = new RpgMapFieldSupplySlotReadout(
                    item.Id, item.DisplayNameZh, owned, item.MaxStock, seconds);

                if (_slotButtons.TryGetValue(item.Id, out Button btn) && btn != null)
                {
                    btn.interactable = hasStock;
                    var img = btn.GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = hasStock
                            ? new Color(0.18f, 0.30f, 0.40f, 0.95f)
                            : new Color(0.14f, 0.15f, 0.19f, 0.70f);
                    }
                }

                if (_slotLabels.TryGetValue(item.Id, out Text lbl) && lbl != null)
                {
                    string shortcut = RpgInputAdapter.WorldSupplyKeyboardShortcutLabel(i);
                    if (languageChanged || last.ItemId == null || last.OwnedCount != owned ||
                        _shownShortcuts[i] != shortcut)
                    {
                        string shortName = chinese ? _shortNameById[item.Id] : EnglishSupplyName(item.Id);
                        lbl.text = string.IsNullOrEmpty(shortcut)
                            ? shortName + "\n×" + owned
                            : shortcut + ":" + shortName + "\n×" + owned;
                        _shownShortcuts[i] = shortcut;
                    }
                    lbl.color = hasStock ? Color.white : new Color(0.74f, 0.77f, 0.82f, 1f);
                }
            }

            if (languageChanged || _hoveredPreviewItem != null || _focusedPreviewItem != null ||
                _previewItem != null)
                RefreshPreview(languageChanged);

            if (snapshotDirty)
                _lastInventorySnapshot = _supplyUseService.BuildInventorySnapshot(nowSeconds);
            if (snapshotDirty || languageChanged)
                _activeBuffsText.text = chinese
                    ? _lastInventorySnapshot.ActiveBuffCount > 0
                        ? string.Format(RpgUiLocalization.Get("map.field.supply.hotbar.buffs", RpgUiLocalization.Chinese),
                            _lastInventorySnapshot.ActiveBuffSummaryZh)
                        : RpgUiLocalization.Get("map.field.supply.hotbar.buffs_none", RpgUiLocalization.Chinese)
                    : EnglishBuffSummary();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed || aspect <= 0f || float.IsNaN(aspect) || float.IsInfinity(aspect))
                return;
            bool portrait = aspect <= 0.60f;
            if (_portraitLayout == portrait)
                return;
            _portraitLayout = portrait;

            // Keep the live world's bottom reservation; grow upwards from it.
            // The six desktop targets at a 0.25 scale left only 4px glyphs.
            // Two lines at 11–12 output pixels need room for the font's
            // ascenders, descenders and line spacing, not just its point size.
            _panel.sizeDelta = portrait ? new Vector2(1120f, PortraitPanelHeight) : new Vector2(680f, 136f);
            ResizeLabel(_activeBuffsText, portrait, 0.85f, 0.98f, 0.70f, 0.98f, 18);
            ResizeLabel(_feedbackText, portrait, 0.62f, 0.84f, 0.43f, 0.70f, 18);

            var supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            int columns = portrait ? Mathf.Min(3, supplies.Count) : supplies.Count;
            for (int i = 0; i < supplies.Count; i++)
            {
                Button button = _slotButtons[supplies[i].Id];
                var rect = (RectTransform)button.transform;
                int column = i % columns;
                float width = 0.94f / columns;
                bool secondRow = portrait && i >= columns;
                rect.anchorMin = new Vector2(0.03f + column * width + 0.004f,
                    !portrait ? 0.04f : secondRow ? 0.055f : 0.33f);
                rect.anchorMax = new Vector2(0.03f + (column + 1) * width - 0.004f,
                    !portrait ? 0.41f : secondRow ? 0.31f : 0.60f);
                Text label = _slotLabels[supplies[i].Id];
                label.fontSize = portrait ? 48 : 16;
                label.resizeTextForBestFit = portrait;
                label.resizeTextMinSize = 44;
                label.resizeTextMaxSize = 48;
            }
        }

        private static void ResizeLabel(Text label, bool portrait, float pMin, float pMax,
            float dMin, float dMax, int desktopSize)
        {
            label.rectTransform.anchorMin = new Vector2(0.03f, portrait ? pMin : dMin);
            label.rectTransform.anchorMax = new Vector2(0.97f, portrait ? pMax : dMax);
            label.fontSize = portrait ? 40 : desktopSize;
            label.resizeTextForBestFit = portrait;
            label.resizeTextMinSize = 32;
            label.resizeTextMaxSize = 40;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RefreshLocalizedCopy;
            foreach (Button button in _slotButtons.Values)
            {
                if (button == null)
                {
                    continue;
                }

                button.onClick.RemoveAllListeners();
                var trigger = button.GetComponent<EventTrigger>();
                if (trigger != null && trigger.triggers != null)
                {
                    for (int i = 0; i < trigger.triggers.Count; i++)
                    {
                        trigger.triggers[i]?.callback?.RemoveAllListeners();
                    }

                    trigger.triggers.Clear();
                }
            }

            _slotButtons.Clear();
            _slotLabels.Clear();
            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private void BuildSupplySlots(Transform parent)
        {
            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            float slotWidth = supplies.Count > 0 ? 0.94f / supplies.Count : 0.94f;

            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                _shortNameById[item.Id] = ResolveShortNameZh(item.Id, item.DisplayNameZh);

                float xMin = 0.03f + (i * slotWidth) + 0.004f;
                float xMax = 0.03f + ((i + 1) * slotWidth) - 0.004f;

                var go = new GameObject("SupplySlot_" + item.Id, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(xMin, 0.04f);
                rect.anchorMax = new Vector2(xMax, 0.41f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var btn = go.GetComponent<Button>();
                btn.targetGraphic = go.GetComponent<Image>();
                string capturedId = item.Id;
                btn.onClick.AddListener(() => TryUseSupply(capturedId, _clockSecondsProvider()));
                var events = go.AddComponent<EventTrigger>();
                AddPreviewEvent(events, EventTriggerType.PointerEnter,
                    () => SetPreviewSource(capturedId, hover: true, entering: true));
                AddPreviewEvent(events, EventTriggerType.PointerExit,
                    () => SetPreviewSource(capturedId, hover: true, entering: false));
                AddPreviewEvent(events, EventTriggerType.Select,
                    () => SetPreviewSource(capturedId, hover: false, entering: true));
                AddPreviewEvent(events, EventTriggerType.Deselect,
                    () => SetPreviewSource(capturedId, hover: false, entering: false));

                Text lbl = CreateText(
                    go.transform,
                    "Label",
                    Vector2.zero, Vector2.one,
                    _font, 16, TextAnchor.MiddleCenter,
                    Color.white);

                _slotButtons[item.Id] = btn;
                _slotLabels[item.Id] = lbl;
            }
        }

        private static void AddPreviewEvent(EventTrigger trigger, EventTriggerType id, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = id };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void SetPreviewSource(string itemId, bool hover, bool entering)
        {
            if (IsDisposed)
                return;

            string source = hover ? _hoveredPreviewItem : _focusedPreviewItem;
            if (entering)
            {
                if (!CanReceiveInput() || !CanPreview(itemId))
                    return;
                source = itemId;
                _preferHoverPreview = hover;
            }
            else
            {
                if (!string.Equals(source, itemId, StringComparison.Ordinal))
                    return;
                source = null;
            }

            if (hover)
                _hoveredPreviewItem = source;
            else
                _focusedPreviewItem = source;

            RefreshPreview();
        }

        private bool CanPreview(string itemId) => itemId != null &&
            _slotButtons.TryGetValue(itemId, out Button button) && button != null &&
            button.IsActive() && button.IsInteractable();

        private void RefreshPreview(bool languageChanged = false)
        {
            if (!CanReceiveInput())
            {
                _hoveredPreviewItem = null;
                _focusedPreviewItem = null;
            }
            else
            {
                if (!CanPreview(_hoveredPreviewItem))
                    _hoveredPreviewItem = null;
                if (!CanPreview(_focusedPreviewItem))
                    _focusedPreviewItem = null;
            }

            string next = _preferHoverPreview ? _hoveredPreviewItem ?? _focusedPreviewItem
                : _focusedPreviewItem ?? _hoveredPreviewItem;
            if (!languageChanged && string.Equals(next, _previewItem, StringComparison.Ordinal))
                return;

            _previewItem = next;
            RenderFeedback();
        }

        private bool CanReceiveInput()
        {
            return !IsDisposed && !_bootstrapper.IsDisposed && _canvas != null &&
                _canvas.isActiveAndEnabled && _canReceiveWorldInput();
        }

        private bool TryUseSupply(string itemId, float now)
        {
            if (!CanReceiveInput() || !IsValidClock(now) ||
                !_slotButtons.TryGetValue(itemId, out Button btn) || btn == null ||
                !btn.isActiveAndEnabled || !btn.gameObject.activeInHierarchy || !btn.IsInteractable())
            {
                return false;
            }

            RpgMapFieldSupplyUseResult res = _supplyUseService.TryConsumeSupply(itemId, now);
            _hoveredPreviewItem = null;
            _focusedPreviewItem = null;
            _previewItem = null;
            _lastUseResult = res;
            RenderFeedback();
            if (res.Succeeded)
            {
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            }

            Refresh(now);
            return res.Succeeded;
        }

        // Invalid samples cannot replace a valid inventory/buff presentation.
        private static bool IsValidClock(float seconds) =>
            seconds >= 0f && !float.IsNaN(seconds) && !float.IsInfinity(seconds);

        private void RenderFeedback()
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            if (_previewItem != null)
            {
                if (chinese)
                    _feedbackText.text = _supplyUseService.PreviewEffectZh(_previewItem);
                else
                {
                    RpgMapFieldSupplyUseService.ResolveEffect(
                        _previewItem, out float duration, out int heal, out _);
                    _feedbackText.text = string.Format(RpgUiLocalization.Get("map.field.supply.preview", RpgUiLocalization.English),
                        EnglishSupplyName(_previewItem), EnglishEffect(_previewItem, duration, heal));
                }
                return;
            }

            if (_lastUseResult.HasValue)
            {
                var result = _lastUseResult.Value;
                _feedbackText.text = chinese ? result.FeedbackBannerZh : EnglishUseResult(result);
                return;
            }

            _feedbackText.text = chinese ? RpgUiLocalization.Get("map.field.supply.hotbar.prompt", RpgUiLocalization.Chinese)
                : RpgUiLocalization.Get("map.field.supply.hotbar.prompt", RpgUiLocalization.English);
        }

        private string EnglishBuffSummary()
        {
            if (_lastInventorySnapshot.ActiveBuffCount == 0)
                return RpgUiLocalization.Get("map.field.supply.hotbar.buffs_none", RpgUiLocalization.English);

            var text = new StringBuilder();
            bool first = true;
            foreach (var slot in _sampledSlots)
            {
                if (!slot.IsBuffActive)
                    continue;
                if (!first)
                    text.Append(" · ");
                text.Append(EnglishSupplyName(slot.ItemId)).Append(' ')
                    .Append(Mathf.CeilToInt(slot.RemainingBuffSeconds)).Append('s');
                first = false;
            }
            return string.Format(RpgUiLocalization.Get("map.field.supply.hotbar.buffs", RpgUiLocalization.English), text.ToString());
        }

        private static string EnglishSupplyName(string itemId) => itemId switch
        {
            "gauze" => RpgUiLocalization.Get("map.field.supply.short.gauze", RpgUiLocalization.English),
            "rations" => RpgUiLocalization.Get("map.field.supply.short.rations", RpgUiLocalization.English),
            "lamp_oil" => RpgUiLocalization.Get("map.field.supply.short.lamp_oil", RpgUiLocalization.English),
            "damp_cloth" => RpgUiLocalization.Get("map.field.supply.short.damp_cloth", RpgUiLocalization.English),
            "flare" => RpgUiLocalization.Get("map.field.supply.short.flare", RpgUiLocalization.English),
            "iron_clamps" => RpgUiLocalization.Get("map.field.supply.short.iron_clamps", RpgUiLocalization.English),
            _ => RpgUiLocalization.Get("map.field.supply.short.unknown", RpgUiLocalization.English)
        };

        private static string EnglishEffect(string itemId, float duration, int heal)
        {
            int seconds = Mathf.CeilToInt(duration);
            return itemId switch
            {
                "gauze" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.gauze", RpgUiLocalization.English), heal),
                "rations" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.rations", RpgUiLocalization.English), heal),
                "lamp_oil" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.lamp_oil", RpgUiLocalization.English), seconds),
                "damp_cloth" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.damp_cloth", RpgUiLocalization.English), seconds),
                "flare" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.flare", RpgUiLocalization.English), seconds),
                "iron_clamps" => string.Format(RpgUiLocalization.Get("map.field.supply.effect.iron_clamps", RpgUiLocalization.English), seconds),
                _ => RpgUiLocalization.Get("map.field.supply.effect.default", RpgUiLocalization.English)
            };
        }

        private static string EnglishUseResult(RpgMapFieldSupplyUseResult result) => result.Status switch
        {
            RpgFieldSupplyUseStatus.Succeeded => string.Format(RpgUiLocalization.Get("map.field.supply.use.succeeded", RpgUiLocalization.English),
                EnglishSupplyName(result.ItemId),
                EnglishEffect(result.ItemId, result.BuffDurationSeconds, result.PartyHealPercent),
                result.RemainingOwnedCount),
            RpgFieldSupplyUseStatus.UnknownItem => RpgUiLocalization.Get("map.field.supply.use.unknown_item", RpgUiLocalization.English),
            RpgFieldSupplyUseStatus.NotOwned => string.Format(RpgUiLocalization.Get("map.field.supply.use.not_owned", RpgUiLocalization.English),
                EnglishSupplyName(result.ItemId)),
            RpgFieldSupplyUseStatus.InvalidTimestamp => RpgUiLocalization.Get("map.field.supply.use.clock_unavailable", RpgUiLocalization.English),
            RpgFieldSupplyUseStatus.InventoryWriteFailed => RpgUiLocalization.Get("map.field.supply.use.restore_unconfirmed", RpgUiLocalization.English),
            RpgFieldSupplyUseStatus.ConsumptionInProgress => RpgUiLocalization.Get("map.field.supply.use.in_progress", RpgUiLocalization.English),
            RpgFieldSupplyUseStatus.TimedBuffLimitReached => RpgUiLocalization.Get("map.field.supply.use.buff_limit", RpgUiLocalization.English),
            RpgFieldSupplyUseStatus.InventoryChanged => RpgUiLocalization.Get("map.field.supply.use.inventory_changed", RpgUiLocalization.English),
            _ => RpgUiLocalization.Get("map.field.supply.use.failed", RpgUiLocalization.English)
        };

        private static string ResolveShortNameZh(string itemId, string fallback)
        {
            switch (itemId)
            {
                case "gauze": return RpgUiLocalization.Get("map.field.supply.short.gauze", RpgUiLocalization.Chinese);
                case "rations": return RpgUiLocalization.Get("map.field.supply.short.rations", RpgUiLocalization.Chinese);
                case "lamp_oil": return RpgUiLocalization.Get("map.field.supply.short.lamp_oil", RpgUiLocalization.Chinese);
                case "damp_cloth": return RpgUiLocalization.Get("map.field.supply.short.damp_cloth", RpgUiLocalization.Chinese);
                case "flare": return RpgUiLocalization.Get("map.field.supply.short.flare", RpgUiLocalization.Chinese);
                case "iron_clamps": return RpgUiLocalization.Get("map.field.supply.short.iron_clamps", RpgUiLocalization.Chinese);
                default: return fallback;
            }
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
            // Only supply slot buttons should intercept pointer input.
            background.raycastTarget = false;
            return go;
        }

        private static Text CreateText(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Font font,
            int fontSize,
            TextAnchor alignment,
            Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RpgCjkText));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var text = go.GetComponent<RpgCjkText>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            RpgCjkText.FollowTextSize(text);
            return text;
        }
    }
}
