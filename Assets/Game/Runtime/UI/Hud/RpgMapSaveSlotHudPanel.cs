using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Multi-Slot Save/Load panel bound to RpgMapSceneBootstrapper
    /// and RpgMapSaveSlotManager. Displays AutoSave + 3 manual expedition slots
    /// with region, clock, Salt-Silver, timestamp, corruption badges, and guarded
    /// Save / Load / Delete actions under a zero-leak IDisposable lifecycle.
    /// </summary>
    public sealed class RpgMapSaveSlotHudPanel : IDisposable
    {
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitModalWidth = 916f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2240f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.015f;
        private const float NarrowPortraitDefaultRowsAnchorMaxY = 0.772f;
        // CanvasScaler uses 960x540 Expand (scale = 1/3 at 320px width), so 134u >= 44.67px.
        private const float NarrowPortraitMinTouchTargetHeight = 134f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 510f);
        // Authored map names and custom notes stay in their saved text; the heading, status banners, slot summaries, and action controls follow the active UI language.

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapSaveSlotManager _slotManager;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _rowsRect;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _statusText;
        private readonly Button _confirmDeleteButton;
        private readonly Button _cancelDeleteButton;
        private readonly Button _confirmOverwriteButton;
        private readonly Button _cancelOverwriteButton;
        private RpgMapSaveSlotId? _pendingOverwriteSlot;
        private string _pendingOverwriteRevision;
        private RpgMapSaveSlotId? _pendingDeleteSlot;
        private string _pendingDeleteRevision;
        private string _statusKey;
        private RpgMapSaveSlotId? _statusSlotId;
        private string _statusDetail;
        private int _statusSaltSilver;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<RpgMapSaveSlotId, Button> _saveButtons =
            new Dictionary<RpgMapSaveSlotId, Button>();
        private readonly Dictionary<RpgMapSaveSlotId, Button> _loadButtons =
            new Dictionary<RpgMapSaveSlotId, Button>();
        private readonly Dictionary<RpgMapSaveSlotId, Button> _deleteButtons =
            new Dictionary<RpgMapSaveSlotId, Button>();
        private readonly Dictionary<RpgMapSaveSlotId, string> _slotRevisions =
            new Dictionary<RpgMapSaveSlotId, string>();
        private readonly List<SlotRowBinding> _rowBindings = new List<SlotRowBinding>();

        private readonly struct SlotRowBinding
        {
            public readonly Text Label;
            public readonly RpgMapSaveSlotSummary Summary;
            public readonly bool Readable;

            public SlotRowBinding(Text label, RpgMapSaveSlotSummary summary, bool readable)
            {
                Label = label;
                Summary = summary;
                Readable = readable;
            }
        }
        private EventSystem _eventSystemBeforeOpen;
        private GameObject _focusBeforeOpen;
        private int _displayedValidSlotCount;
        private int _displayedTotalSlotCount;
        private bool _visible;
        private bool _disposed;
        private bool _isNarrowPortraitLayout;
        private float _appliedNarrowPortraitModalHeight;
        private float _narrowPortraitRowsAnchorMaxY = NarrowPortraitDefaultRowsAnchorMaxY;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public bool IsDisposed => _disposed || _rootObject == null;
        public int DisplayedSlotRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapSaveSlotHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapSaveSlotManager slotManager = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _slotManager = slotManager ?? new RpgMapSaveSlotManager();
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapSaveSlotHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 67;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "SaveSlotModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.96f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.88f, 0.62f, 1f));

            _statusText = CreateText(
                modal.transform,
                "StatusLabel",
                new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.87f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            _confirmDeleteButton = CreateActionButton(modal.transform, "ConfirmDeleteButton",
                new Vector2(0.74f, 0.77f), new Vector2(0.85f, 0.85f),
                RpgUiLocalization.Get("map.save_slot.button.confirm_delete"), _font, true, ConfirmDelete);
            _cancelDeleteButton = CreateActionButton(modal.transform, "CancelDeleteButton",
                new Vector2(0.86f, 0.77f), new Vector2(0.96f, 0.85f),
                RpgUiLocalization.Get("map.save_slot.button.cancel"), _font, true, CancelFromButton);
            _confirmDeleteButton.gameObject.SetActive(false);
            _cancelDeleteButton.gameObject.SetActive(false);
            _confirmOverwriteButton = CreateActionButton(modal.transform, "ConfirmOverwriteButton",
                new Vector2(0.74f, 0.77f), new Vector2(0.85f, 0.85f),
                RpgUiLocalization.Get("map.save_slot.button.confirm_overwrite"), _font, true, () => TryClickConfirmOverwrite());
            _cancelOverwriteButton = CreateActionButton(modal.transform, "CancelOverwriteButton",
                new Vector2(0.86f, 0.77f), new Vector2(0.96f, 0.85f),
                RpgUiLocalization.Get("map.save_slot.button.cancel"), _font, true, CancelFromButton);
            _confirmOverwriteButton.gameObject.SetActive(false);
            _cancelOverwriteButton.gameObject.SetActive(false);
            LinkConfirmationButtons(_confirmDeleteButton, _cancelDeleteButton);
            LinkConfirmationButtons(_confirmOverwriteButton, _cancelOverwriteButton);

            var rowsGo = new GameObject("SaveSlotRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.anchorMin = new Vector2(0.04f, 0.06f);
            rowsRect.anchorMax = new Vector2(0.96f, 0.74f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowsRect = rowsRect;
            _rowContainer = rowsGo.transform;

            RpgUiLocalization.Changed += RefreshLocalizedCopy;
            ApplyLayoutForViewportAspect(ResolveLiveViewportAspect(), refreshRows: false);
            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
        }

        private void RefreshHeadingCopy()
        {
            if (_headerText != null && _displayedTotalSlotCount > 0)
            {
                _headerText.text = string.Format(
                    RpgUiLocalization.Get("map.save_slot.header"),
                    _displayedValidSlotCount,
                    _displayedTotalSlotCount);
            }
        }

        private void RefreshLocalizedCopy()
        {
            if (IsDisposed)
                return;

            RefreshHeadingCopy();
            SetActionButtonCopy(_saveButtons, "map.save_slot.button.save");
            SetActionButtonCopy(_loadButtons, "map.save_slot.button.load");
            SetActionButtonCopy(_deleteButtons, "map.save_slot.button.delete");
            SetButtonCopy(_confirmDeleteButton, RpgUiLocalization.Get("map.save_slot.button.confirm_delete"));
            SetButtonCopy(_confirmOverwriteButton, RpgUiLocalization.Get("map.save_slot.button.confirm_overwrite"));
            string cancel = RpgUiLocalization.Get("map.save_slot.button.cancel");
            SetButtonCopy(_cancelDeleteButton, cancel);
            SetButtonCopy(_cancelOverwriteButton, cancel);
            if (_pendingDeleteSlot.HasValue || _pendingOverwriteSlot.HasValue)
                RefreshPendingConfirmationCopy();
            else
                RefreshStatusCopy();
            RefreshRowCopy();
        }

        private void RefreshRowCopy()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                SlotRowBinding binding = _rowBindings[i];
                if (binding.Label != null)
                    binding.Label.text = FormatRowSummary(binding.Summary, binding.Readable);
            }
        }

        private static string FormatRowSummary(RpgMapSaveSlotSummary s, bool readable)
        {
            string slotName = RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(s.SlotId);
            if (!readable)
                return string.Format(RpgUiLocalization.Get("map.save_slot.row.unreadable"), slotName);
            if (!s.IsOccupied)
                return string.Format(RpgUiLocalization.Get("map.save_slot.row.empty"), slotName);
            if (s.IsCorrupted)
            {
                // Keep the localized quarantine badge. Parser diagnostics belong
                // to the save summary, not to the player's save-slot row.
                return string.Format(RpgUiLocalization.Get("map.save_slot.row.corrupted"),
                    slotName, string.Empty).TrimEnd();
            }

            string custom = FormatCustomLabelForDisplay(s.CustomLabelZh);
            return string.Format(RpgUiLocalization.Get("map.save_slot.row.valid"), slotName, s.MapDisplayNameZh,
                       s.DayCount, s.FormattedClock, s.SaltSilverBalance) +
                   "\n" + string.Format(RpgUiLocalization.Get("map.save_slot.row.saved_at"),
                       RpgMapSaveSlotManager.FormatSavedAtUtcForDisplay(s.SavedAtUtcIso), s.WorldFlagCount) +
                   (string.IsNullOrEmpty(custom) ? string.Empty
                       : "\n" + string.Format(RpgUiLocalization.Get("map.save_slot.row.note"), custom));
        }

        private static void SetButtonCopy(Button button, string copy)
        {
            if (button != null && button.GetComponentInChildren<Text>(true) is Text label)
                label.text = copy;
        }

        private void ClearStatusState()
        {
            _statusKey = null;
            _statusSlotId = null;
            _statusDetail = null;
            _statusSaltSilver = 0;
        }

        private void SetLocalizedStatus(
            string key,
            RpgMapSaveSlotId? slotId = null,
            string detail = null,
            int saltSilver = 0)
        {
            _statusKey = key;
            _statusSlotId = slotId;
            _statusDetail = detail;
            _statusSaltSilver = saltSilver;
            RefreshStatusCopy();
        }

        private void RefreshStatusCopy()
        {
            if (_statusText == null || string.IsNullOrEmpty(_statusKey))
                return;

            string template = RpgUiLocalization.Get(_statusKey);
            if (_statusSlotId.HasValue)
            {
                string slotName = RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(_statusSlotId.Value);
                _statusText.text = _statusDetail != null
                    ? string.Format(template, slotName, _statusDetail, _statusSaltSilver)
                    : string.Format(template, slotName);
            }
            else if (_statusDetail != null)
            {
                _statusText.text = string.Format(template, _statusDetail);
            }
            else
            {
                _statusText.text = template;
            }
        }

        private void RefreshPendingConfirmationCopy()
        {
            RpgMapSaveSlotId? slot = _pendingDeleteSlot ?? _pendingOverwriteSlot;
            if (!slot.HasValue)
                return;

            string key = _pendingDeleteSlot.HasValue
                ? "map.save_slot.status.confirm_delete" : "map.save_slot.status.confirm_overwrite";
            _statusText.text = string.Format(RpgUiLocalization.Get(key),
                RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(slot.Value));
        }

        private static void SetActionButtonCopy(Dictionary<RpgMapSaveSlotId, Button> buttons, string key)
        {
            string copy = RpgUiLocalization.Get(key);
            foreach (Button btn in buttons.Values)
            {
                if (btn == null)
                    continue;
                var label = btn.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = copy;
            }
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            if (!_visible)
            {
                _eventSystemBeforeOpen = EventSystem.current;
                _focusBeforeOpen = _eventSystemBeforeOpen != null && !OwnsSelection(_eventSystemBeforeOpen)
                    ? _eventSystemBeforeOpen.currentSelectedGameObject
                    : null;
            }
            _visible = true;
            _rootObject.SetActive(true);
            ApplyLayoutForViewportAspect(ResolveLiveViewportAspect(), refreshRows: false);
            Refresh();
            if (!OwnsSelection(EventSystem.current))
                SelectFirstSlotAction();
            return true;
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

            CancelPendingAction();
            _visible = false;
            _rootObject.SetActive(false);
            RestoreOutsideFocus();
            return true;
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            ApplyLayoutForViewportAspect(viewportAspect, refreshRows: true);
        }

        private void ApplyLayoutForViewportAspect(float viewportAspect, bool refreshRows)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool narrowPortrait = viewportAspect <= NarrowPortraitAspectThreshold;
            float nextModalHeight = narrowPortrait ? ComputeNarrowPortraitModalHeight(viewportAspect) : 0f;
            bool changed = narrowPortrait != _isNarrowPortraitLayout ||
                (narrowPortrait && !Mathf.Approximately(nextModalHeight, _appliedNarrowPortraitModalHeight));
            _isNarrowPortraitLayout = narrowPortrait;
            _appliedNarrowPortraitModalHeight = nextModalHeight;

            if (narrowPortrait)
            {
                float safeModalHeight = Mathf.Max(1f, nextModalHeight);
                float confirmMaxY = 0.850f;
                float confirmHeight = Mathf.Max(0.056f, NarrowPortraitMinTouchTargetHeight / safeModalHeight);
                float confirmMinY = confirmMaxY - confirmHeight;
                float rowsMaxY = confirmMinY - 0.008f;
                _narrowPortraitRowsAnchorMaxY = rowsMaxY;

                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, nextModalHeight);
                SetRectAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.932f), new Vector2(0.96f, 0.985f));
                _headerText.fontSize = 34;

                SetRectAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.858f), new Vector2(0.96f, 0.928f));
                _statusText.fontSize = 28;

                SetButtonLayout(_confirmDeleteButton, new Vector2(0.04f, confirmMinY), new Vector2(0.48f, confirmMaxY), 30);
                SetButtonLayout(_cancelDeleteButton, new Vector2(0.52f, confirmMinY), new Vector2(0.96f, confirmMaxY), 30);
                SetButtonLayout(_confirmOverwriteButton, new Vector2(0.04f, confirmMinY), new Vector2(0.48f, confirmMaxY), 30);
                SetButtonLayout(_cancelOverwriteButton, new Vector2(0.52f, confirmMinY), new Vector2(0.96f, confirmMaxY), 30);

                SetRectAnchors(_rowsRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, rowsMaxY));
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetRectAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.96f));
                _headerText.fontSize = 18;

                SetRectAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.87f));
                _statusText.fontSize = 16;

                SetButtonLayout(_confirmDeleteButton, new Vector2(0.74f, 0.77f), new Vector2(0.85f, 0.85f), 16);
                SetButtonLayout(_cancelDeleteButton, new Vector2(0.86f, 0.77f), new Vector2(0.96f, 0.85f), 16);
                SetButtonLayout(_confirmOverwriteButton, new Vector2(0.74f, 0.77f), new Vector2(0.85f, 0.85f), 16);
                SetButtonLayout(_cancelOverwriteButton, new Vector2(0.86f, 0.77f), new Vector2(0.96f, 0.85f), 16);

                SetRectAnchors(_rowsRect, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.74f));
            }

            UpdateStatusTextAnchorMax();

            if (refreshRows && changed && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        private void UpdateStatusTextAnchorMax()
        {
            bool hasPending = _pendingDeleteSlot.HasValue || _pendingOverwriteSlot.HasValue;
            float maxX = (!_isNarrowPortraitLayout && hasPending) ? 0.72f : 0.96f;
            float maxY = _isNarrowPortraitLayout ? 0.928f : 0.87f;
            _statusText.rectTransform.anchorMax = new Vector2(maxX, maxY);
        }

        private static float ComputeNarrowPortraitModalHeight(float viewportAspect)
        {
            float canvasHeight = 960f / Mathf.Max(0.25f, viewportAspect);
            return Mathf.Round(Mathf.Clamp(
                canvasHeight * NarrowPortraitModalHeightFraction,
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight));
        }

        private float ComputeNarrowPortraitRowHeight(int rowCount, float spacing, float maxRowHeight)
        {
            float rowsHeightFraction = Mathf.Max(0.1f, _narrowPortraitRowsAnchorMaxY - NarrowPortraitRowsAnchorMinY);
            float containerHeight = _appliedNarrowPortraitModalHeight > 0f
                ? _appliedNarrowPortraitModalHeight * rowsHeightFraction
                : _rowsRect.rect.height;
            if (rowCount <= 0 || containerHeight <= 0f)
            {
                return maxRowHeight;
            }

            float available = containerHeight - Mathf.Max(0, rowCount - 1) * spacing;
            return Mathf.Floor(Mathf.Min(maxRowHeight, available / rowCount));
        }

        private static float ResolveLiveViewportAspect()
        {
            if (Screen.width > 0 && Screen.height > 0)
            {
                return (float)Screen.width / Screen.height;
            }

            return 16f / 9f;
        }

        private static void SetRectAnchors(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetButtonLayout(Button button, Vector2 anchorMin, Vector2 anchorMax, int fontSize)
        {
            if (button == null)
            {
                return;
            }

            SetRectAnchors(button.GetComponent<RectTransform>(), anchorMin, anchorMax);
            Transform textChild = button.transform.Find("Text");
            if (textChild != null)
            {
                Text text = textChild.GetComponent<Text>();
                if (text != null)
                {
                    text.fontSize = fontSize;
                }
            }
        }

        public bool TryClickSave(RpgMapSaveSlotId slotId)
        {
            return TryInvokeButton(_saveButtons, slotId);
        }

        public bool TryClickLoad(RpgMapSaveSlotId slotId)
        {
            return TryInvokeButton(_loadButtons, slotId);
        }

        public bool TryClickDelete(RpgMapSaveSlotId slotId)
        {
            return TryInvokeButton(_deleteButtons, slotId);
        }

        public bool TryClickConfirmDelete()
        {
            if (!CanInvoke(_confirmDeleteButton) || !_pendingDeleteSlot.HasValue)
                return false;

            return ConfirmPendingDeletion();
        }

        public bool TryClickConfirmOverwrite()
        {
            if (!CanInvoke(_confirmOverwriteButton) || !_pendingOverwriteSlot.HasValue)
                return false;

            var slotId = _pendingOverwriteSlot.Value;
            string revision = _pendingOverwriteRevision;
            CancelPendingAction();
            return ValidateSlotRevision(slotId, revision) && HandleSaveClicked(slotId);
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            bool restoreFocus = OwnsSelection(EventSystem.current);
            if (restoreFocus)
                ClearOwnedSelection();
            CancelPendingAction();
            ClearRows();

            var slots = new List<RpgMapSaveSlotSummary>();
            int validCount = 0;
            foreach (var slotId in RpgMapSaveSlotManager.AllSlots)
            {
                var summary = _slotManager.InspectSlotWithRevision(slotId, out string revision, out bool readable);
                slots.Add(summary);
                if (readable)
                    _slotRevisions[slotId] = revision;
                if (readable && summary.IsOccupied && !summary.IsCorrupted)
                    validCount++;
            }

            _displayedValidSlotCount = validCount;
            _displayedTotalSlotCount = slots.Count;
            RefreshHeadingCopy();

            float spacing = _isNarrowPortraitLayout ? 12f : 8f;
            float rowHeight = _isNarrowPortraitLayout
                ? ComputeNarrowPortraitRowHeight(slots.Count, spacing, 380f)
                : 80f;

            for (int i = 0; i < slots.Count; i++)
            {
                RpgMapSaveSlotSummary s = slots[i];
                bool readable = _slotRevisions.ContainsKey(s.SlotId);
                string line = FormatRowSummary(s, readable);

                RpgMapSaveSlotId capturedId = s.SlotId;
                Text labelText = SpawnSlotRow(
                    "SaveSlotRow_" + s.SlotId,
                    i,
                    rowHeight,
                    spacing,
                    line,
                    canSave: readable,
                    canLoad: readable && s.IsOccupied && !s.IsCorrupted,
                    canDelete: readable && s.IsOccupied,
                    isCorrupted: s.IsCorrupted,
                    capturedId);
                _rowBindings.Add(new SlotRowBinding(labelText, s, readable));
            }

            if (restoreFocus)
                SelectFirstSlotAction();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RefreshLocalizedCopy;
            _visible = false;
            RestoreOutsideFocus();
            ClearRows();
            if (_confirmDeleteButton != null)
            {
                _confirmDeleteButton.onClick.RemoveAllListeners();
            }

            if (_cancelDeleteButton != null)
            {
                _cancelDeleteButton.onClick.RemoveAllListeners();
            }

            if (_confirmOverwriteButton != null)
            {
                _confirmOverwriteButton.onClick.RemoveAllListeners();
            }

            if (_cancelOverwriteButton != null)
            {
                _cancelOverwriteButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private bool HandleSaveClicked(RpgMapSaveSlotId slotId)
        {
            CancelPendingAction();
            bool written = _slotManager.TrySaveSlot(_bootstrapper, slotId, out RpgMapSaveSlotSummary saved, out string err);
            if (written)
            {
                SetLocalizedStatus("map.save_slot.status.saved", slotId,
                    saved.MapDisplayNameZh ?? string.Empty, saved.SaltSilverBalance);
                RpgLiveSaveSealAndJournalToastOverhaul.ShowSaveSealToast(
                    RpgUiLocalization.Get("map.save_slot.toast.sealed"));
            }
            else
            {
                SetLocalizedStatus("map.save_slot.status.save_failed", detail: err ?? string.Empty);
            }

            Refresh();
            return written;
        }

        private void HandleLoadClicked(RpgMapSaveSlotId slotId)
        {
            CancelPendingAction();
            if (_slotManager.TryLoadSlot(_bootstrapper, slotId, out RpgMapSaveSlotSummary loaded, out string err))
            {
                SetLocalizedStatus("map.save_slot.status.loaded", slotId,
                    loaded.MapDisplayNameZh ?? string.Empty, loaded.SaltSilverBalance);
            }
            else
            {
                SetLocalizedStatus("map.save_slot.status.load_failed", detail: err ?? string.Empty);
            }

            Refresh();
        }

        private void RequestOverwrite(RpgMapSaveSlotId slotId, string revision)
        {
            CancelPendingAction();
            ClearStatusState();
            _pendingOverwriteSlot = slotId;
            _pendingOverwriteRevision = revision;
            UpdateStatusTextAnchorMax();
            RefreshPendingConfirmationCopy();
            _confirmOverwriteButton.gameObject.SetActive(true);
            _cancelOverwriteButton.gameObject.SetActive(true);
            SelectButton(_cancelOverwriteButton);
        }

        private void RequestDelete(RpgMapSaveSlotId slotId, string revision)
        {
            CancelPendingAction();
            ClearStatusState();
            _pendingDeleteSlot = slotId;
            _pendingDeleteRevision = revision;
            UpdateStatusTextAnchorMax();
            RefreshPendingConfirmationCopy();
            _confirmDeleteButton.gameObject.SetActive(true);
            _cancelDeleteButton.gameObject.SetActive(true);
            SelectButton(_cancelDeleteButton);
        }

        private void ConfirmDelete()
        {
            TryClickConfirmDelete();
        }

        private bool ConfirmPendingDeletion()
        {
            var slotId = _pendingDeleteSlot.Value;
            string revision = _pendingDeleteRevision;
            CancelPendingAction();
            if (!ValidateSlotRevision(slotId, revision))
                return false;

            bool deleted = _slotManager.DeleteSlot(slotId);
            SetLocalizedStatus(deleted ? "map.save_slot.status.deleted" : "map.save_slot.status.delete_unconfirmed", slotId);
            Refresh();
            return deleted;
        }

        private void CancelFromButton()
        {
            var id = _pendingOverwriteSlot ?? _pendingDeleteSlot;
            var actions = _pendingOverwriteSlot.HasValue ? _saveButtons : _deleteButtons;
            CancelPendingAction();
            if (id.HasValue && actions.TryGetValue(id.Value, out Button original) && CanInvoke(original))
                SelectButton(original);
            else
                SelectFirstSlotAction();
        }

        private bool OwnsSelection(EventSystem events)
        {
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null && _rootObject != null && selected.transform.IsChildOf(_rootObject.transform);
        }

        private void RestoreOutsideFocus()
        {
            var system = EventSystem.current;
            GameObject previous = _focusBeforeOpen;
            bool sameSystem = system != null && system == _eventSystemBeforeOpen;
            _focusBeforeOpen = null;
            _eventSystemBeforeOpen = null;
            if (system == null || system.alreadySelecting)
                return;

            // Never override focus already moved by opening a different panel.
            if (OwnsSelection(system))
                system.SetSelectedGameObject(null);
            else if (system.currentSelectedGameObject != null)
                return;

            if (!sameSystem || previous == null || !previous.activeInHierarchy)
                return;
            var selectable = previous.GetComponent<Selectable>();
            if (selectable == null || (selectable.IsActive() && selectable.IsInteractable()))
                system.SetSelectedGameObject(previous);
        }

        private void ClearOwnedSelection()
        {
            var events = EventSystem.current;
            if (OwnsSelection(events))
                events.SetSelectedGameObject(null);
        }

        private void SelectFirstSlotAction()
        {
            foreach (RpgMapSaveSlotId id in RpgMapSaveSlotManager.AllSlots)
            {
                if (_loadButtons.TryGetValue(id, out Button load) && CanInvoke(load))
                {
                    SelectButton(load);
                    return;
                }
            }
            foreach (RpgMapSaveSlotId id in RpgMapSaveSlotManager.AllSlots)
            {
                if (_saveButtons.TryGetValue(id, out Button save) && CanInvoke(save))
                {
                    SelectButton(save);
                    return;
                }
            }
        }

        private void SelectButton(Button target)
        {
            var events = EventSystem.current;
            if (events != null && CanInvoke(target))
                events.SetSelectedGameObject(target.gameObject);
        }

        private static void LinkConfirmationButtons(Button confirm, Button cancel)
        {
            var confirmNav = confirm.navigation;
            confirmNav.mode = Navigation.Mode.Explicit;
            confirmNav.selectOnRight = cancel;
            confirm.navigation = confirmNav;
            var cancelNav = cancel.navigation;
            cancelNav.mode = Navigation.Mode.Explicit;
            cancelNav.selectOnLeft = confirm;
            cancel.navigation = cancelNav;
        }

        private void CancelPendingAction()
        {
            if (!_pendingDeleteSlot.HasValue && !_pendingOverwriteSlot.HasValue)
                return;

            _pendingOverwriteSlot = null;
            _pendingOverwriteRevision = null;
            _confirmOverwriteButton.gameObject.SetActive(false);
            _cancelOverwriteButton.gameObject.SetActive(false);
            _pendingDeleteSlot = null;
            _pendingDeleteRevision = null;
            UpdateStatusTextAnchorMax();
            ClearStatusState();
            _statusText.text = string.Empty;
            _confirmDeleteButton.gameObject.SetActive(false);
            _cancelDeleteButton.gameObject.SetActive(false);
        }

        private Text SpawnSlotRow(
            string name,
            int index,
            float height,
            float spacing,
            string label,
            bool canSave,
            bool canLoad,
            bool canDelete,
            bool isCorrupted,
            RpgMapSaveSlotId slotId)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            rowGo.GetComponent<Image>().color = isCorrupted
                ? new Color(0.26f, 0.12f, 0.13f, 0.90f)
                : new Color(0.13f, 0.15f, 0.20f, 0.90f);

            float rowBtnMinY = 0.025f;
            float rowBtnHeight = Mathf.Max(0.23f, NarrowPortraitMinTouchTargetHeight / Mathf.Max(1f, height));
            float rowBtnMaxY = rowBtnMinY + rowBtnHeight;
            float rowLabelMinY = rowBtnMaxY + 0.020f;

            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.03f, rowLabelMinY) : new Vector2(0.02f, 0.06f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.97f, 0.980f) : new Vector2(0.65f, 0.94f);
            int rowFontSize = _isNarrowPortraitLayout ? 28 : 16;

            Text text = CreateText(
                rowGo.transform,
                "Label",
                labelMin, labelMax,
                _font, rowFontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            Vector2 saveMin = _isNarrowPortraitLayout ? new Vector2(0.03f, rowBtnMinY) : new Vector2(0.67f, 0.16f);
            Vector2 saveMax = _isNarrowPortraitLayout ? new Vector2(0.33f, rowBtnMaxY) : new Vector2(0.77f, 0.84f);
            Vector2 loadMin = _isNarrowPortraitLayout ? new Vector2(0.35f, rowBtnMinY) : new Vector2(0.78f, 0.16f);
            Vector2 loadMax = _isNarrowPortraitLayout ? new Vector2(0.65f, rowBtnMaxY) : new Vector2(0.88f, 0.84f);
            Vector2 deleteMin = _isNarrowPortraitLayout ? new Vector2(0.67f, rowBtnMinY) : new Vector2(0.89f, 0.16f);
            Vector2 deleteMax = _isNarrowPortraitLayout ? new Vector2(0.97f, rowBtnMaxY) : new Vector2(0.98f, 0.84f);

            _slotRevisions.TryGetValue(slotId, out string revision);
            _saveButtons[slotId] = CreateActionButton(
                rowGo.transform, "SaveButton",
                saveMin, saveMax,
                RpgUiLocalization.Get("map.save_slot.button.save"), _font, canSave, () =>
                {
                    if (!ValidateSlotRevision(slotId, revision))
                        return;
                    // Deletion and overwrite target the same occupied slots, including corrupt entries.
                    if (canDelete)
                        RequestOverwrite(slotId, revision);
                    else
                        HandleSaveClicked(slotId);
                }, rowFontSize);

            _loadButtons[slotId] = CreateActionButton(
                rowGo.transform, "LoadButton",
                loadMin, loadMax,
                RpgUiLocalization.Get("map.save_slot.button.load"), _font, canLoad, () =>
                {
                    if (ValidateSlotRevision(slotId, revision))
                        HandleLoadClicked(slotId);
                }, rowFontSize);

            _deleteButtons[slotId] = CreateActionButton(
                rowGo.transform, "DeleteButton",
                deleteMin, deleteMax,
                RpgUiLocalization.Get("map.save_slot.button.delete"), _font, canDelete, () =>
                {
                    if (ValidateSlotRevision(slotId, revision))
                        RequestDelete(slotId, revision);
                }, rowFontSize);

            _spawnedRows.Add(rowGo);
            return text;
        }

        private bool TryInvokeButton(Dictionary<RpgMapSaveSlotId, Button> map, RpgMapSaveSlotId slotId)
        {
            if (!map.TryGetValue(slotId, out Button btn) || !CanInvoke(btn))
            {
                return false;
            }

            if (!_slotRevisions.TryGetValue(slotId, out string revision) ||
                !ValidateSlotRevision(slotId, revision))
                return false;

            btn.onClick.Invoke();
            return true;
        }

        private bool ValidateSlotRevision(RpgMapSaveSlotId slotId, string expected)
        {
            bool readable = _slotManager.TryReadSlotRevision(slotId, out string current);
            if (readable && expected != null && string.Equals(expected, current, StringComparison.Ordinal))
                return true;

            CancelPendingAction();
            SetLocalizedStatus(readable ? "map.save_slot.status.slot_changed" : "map.save_slot.status.slot_unreadable");
            Refresh();
            return false;
        }

        private bool CanInvoke(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                   !_bootstrapper.IsDisposed && button != null &&
                   button.isActiveAndEnabled && button.IsInteractable();
        }

        private static void ClearButtonListeners(Dictionary<RpgMapSaveSlotId, Button> buttons)
        {
            foreach (Button btn in buttons.Values)
            {
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                }
            }

            buttons.Clear();
        }

        private void ClearRows()
        {
            ClearButtonListeners(_saveButtons);
            ClearButtonListeners(_loadButtons);
            ClearButtonListeners(_deleteButtons);
            _slotRevisions.Clear();
            _rowBindings.Clear();
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row != null)
                {
                    row.SetActive(false);
                    RpgPresentationMath.DestroySafe(row);
                }
            }

            _spawnedRows.Clear();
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
            go.GetComponent<Image>().color = color;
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
            text.supportRichText = false;
            text.raycastTarget = false;
            RpgCjkText.FollowTextSize(text);
            return text;
        }

        private Button CreateActionButton(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Font font,
            bool interactable,
            Action onClick,
            int fontSize = 16)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = Color.white;
            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            btn.targetGraphic = image;
            ColorBlock tint = RpgUiTheme.ButtonTint(new Color(0.22f, 0.30f, 0.40f, 0.95f));
            tint.disabledColor = new Color(0.16f, 0.17f, 0.20f, 0.68f);
            // Modal focus must be visible immediately, even on the first
            // frame that Cancel becomes the safe default.
            tint.fadeDuration = 0f;
            btn.colors = tint;
            image.canvasRenderer.SetColor(interactable ? tint.normalColor : tint.disabledColor);
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    // A queued click from a retired row must never overwrite,
                    // restore or delete a different revision of a save slot.
                    if (CanInvoke(btn))
                        onClick();
                });
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, fontSize, TextAnchor.MiddleCenter,
                interactable ? new Color(0.94f, 0.96f, 0.98f, 1f) : new Color(0.54f, 0.56f, 0.60f, 1f));
            txt.text = label;
            return btn;
        }

        private static string FormatCustomLabelForDisplay(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return string.Empty;

            // Keep the mandatory checkpoint metadata visible. Limit only the
            // display copy, preserving the original label in the slot envelope.
            const int maxElements = 18;
            var elements = StringInfo.GetTextElementEnumerator(label);
            var display = new StringBuilder();
            int count = 0;
            while (elements.MoveNext())
            {
                if (count++ == maxElements)
                {
                    display.Append('…');
                    break;
                }
                string element = elements.GetTextElement();
                foreach (char c in element)
                    display.Append(char.IsControl(c) || char.IsWhiteSpace(c) ? ' ' : c);
            }
            return display.ToString();
        }
    }
}
