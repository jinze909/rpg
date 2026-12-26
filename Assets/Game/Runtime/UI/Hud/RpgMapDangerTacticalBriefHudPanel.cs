using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgMapDangerBriefFilter : byte
    {
        UnclearedOnly = 0,
        AllZones = 1
    }

    /// <summary>
    /// Interactive UGUI DangerZone Tactical Briefing modal panel bound to
    /// RpgMapSceneBootstrapper and RpgMapDangerZoneTacticalBriefService.
    /// Lists uncleared or all DangerZones on the active world-map map with weather-scaled
    /// threat levels, 8-direction bearings, standard vs. Lock-Break Salt-Silver
    /// payouts, remaining payout and first-clear reputation summaries, threat/tier
    /// criteria filters, parent CanvasGroup interactability guards, and zero-leak cleanup.
    /// </summary>
    public sealed class RpgMapDangerTacticalBriefHudPanel : IDisposable
    {
        public const float NarrowPortraitAspectThreshold = 0.60f;

        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private const float NarrowPortraitHeaderAnchorMinY = 0.895f;
        private const float NarrowPortraitHeaderAnchorMaxY = 0.975f;
        private const float NarrowPortraitTabAnchorMaxY = 0.885f;
        private const float NarrowPortraitTabMinAnchorHeight = 0.050f;
        private const float NarrowPortraitRibbonAnchorHeight = 0.085f;
        private const float NarrowPortraitSectionGapAnchor = 0.010f;
        private const float NarrowPortraitFooterBottomAnchorY = 0.025f;
        private const float NarrowPortraitFooterMinAnchorHeight = 0.048f;
        private const float NarrowPortraitRowsBottomGapAnchor = 0.012f;
        private const float NarrowPortraitDefaultRowsAnchorMinY = 0.155f;
        private const float NarrowPortraitDefaultRowsAnchorMaxY = 0.730f;
        private static readonly Vector2 LegacyModalSize = new Vector2(760f, 500f);
        private static readonly string[] DirectionKeys =
        {
            "map.recon.direction.here",
            "map.recon.direction.east",
            "map.recon.direction.northeast",
            "map.recon.direction.north",
            "map.recon.direction.northwest",
            "map.recon.direction.west",
            "map.recon.direction.southwest",
            "map.recon.direction.south",
            "map.recon.direction.southeast"
        };

        private readonly struct DangerRowBinding
        {
            public readonly Text Label;
            public readonly RpgMapDangerZoneTacticalEntry Entry;

            public DangerRowBinding(Text label, RpgMapDangerZoneTacticalEntry entry)
            {
                Label = label;
                Entry = entry;
            }
        }

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly Func<string, int> _overrideGetInt;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _ribbonRect;
        private readonly RectTransform _rowsRect;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Image _summaryRibbonImage;
        private readonly Text _summaryRibbonText;
        private readonly Button _unclearedTabButton;
        private readonly Text _unclearedTabText;
        private readonly Button _allZonesTabButton;
        private readonly Text _allZonesTabText;
        private readonly Button _refreshButton;
        private readonly Text _refreshButtonText;
        private readonly Button _threatLevelButton;
        private readonly Text _threatLevelButtonText;
        private readonly Button _tierButton;
        private readonly Text _tierButtonText;
        private readonly Text _emptyText;
        private readonly Button _closeButton;
        private readonly Text _closeButtonText;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<DangerRowBinding> _rowBindings = new List<DangerRowBinding>();
        private RpgMapDangerBriefFilter _activeFilter = RpgMapDangerBriefFilter.UnclearedOnly;
        private int _minEffectiveThreatLevel = 1;
        private RpgMapThreatTier? _tierFilter;
        private RpgMapRegionThreatBrief _lastBrief;
        private bool _hasNearestVisibleUncleared;
        private RpgMapDangerZoneTacticalEntry _nearestVisibleUnclearedEntry;
        private RpgMapDangerClearancePayoutSummary _lastPayoutSummary;
        private RpgMapFirstClearSummary _lastFirstClearSummary;
        private float _lastElapsedSeconds;
        private float _narrowPortraitRowsAnchorMinY = NarrowPortraitDefaultRowsAnchorMinY;
        private float _narrowPortraitRowsAnchorMaxY = NarrowPortraitDefaultRowsAnchorMaxY;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapDangerBriefFilter ActiveFilter => _activeFilter;
        public int MinEffectiveThreatLevel => _minEffectiveThreatLevel;
        public RpgMapThreatTier? TierFilter => _tierFilter;
        public RpgMapRegionThreatBrief LastBrief => _lastBrief;
        public RpgMapDangerClearancePayoutSummary LastPayoutSummary => _lastPayoutSummary;
        public string PayoutSummaryText => _lastPayoutSummary.SummaryZh;
        public RpgMapFirstClearSummary LastFirstClearSummary => _lastFirstClearSummary;
        public string FirstClearSummaryText => _lastFirstClearSummary.SummaryZh;
        public int RemainingFirstClearStandardReputation => _lastFirstClearSummary.RemainingStandardReputation;
        public int RemainingFirstClearLockBreakReputation => _lastFirstClearSummary.RemainingLockBreakReputation;
        public int DisplayedRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string SummaryRibbonText => _summaryRibbonText != null ? _summaryRibbonText.text : string.Empty;

        public RpgMapDangerTacticalBriefHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            Func<string, int> overrideGetInt = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _overrideGetInt = overrideGetInt;
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapDangerTacticalBriefHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 74;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "DangerBriefModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 15, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.86f, 0.58f, 1f));

            _unclearedTabButton = CreateActionButton(
                modal.transform, "Tab_UnclearedOnly",
                new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f),
                RpgUiLocalization.Get("map.danger.panel.tab.uncleared"), _font,
                () =>
                {
                    if (!CanClick(_unclearedTabButton))
                    {
                        return;
                    }

                    _activeFilter = RpgMapDangerBriefFilter.UnclearedOnly;
                    Refresh(_lastElapsedSeconds);
                });
            _unclearedTabText = _unclearedTabButton.GetComponentInChildren<Text>(true);

            _allZonesTabButton = CreateActionButton(
                modal.transform, "Tab_AllZones",
                new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f),
                RpgUiLocalization.Get("map.danger.panel.tab.all"), _font,
                () =>
                {
                    if (!CanClick(_allZonesTabButton))
                    {
                        return;
                    }

                    _activeFilter = RpgMapDangerBriefFilter.AllZones;
                    Refresh(_lastElapsedSeconds);
                });
            _allZonesTabText = _allZonesTabButton.GetComponentInChildren<Text>(true);

            GameObject ribbonBox = CreateBox(
                modal.transform,
                "SummaryRibbonBox",
                new Vector2(0.04f, 0.70f), new Vector2(0.96f, 0.78f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.16f, 0.24f, 0.30f, 0.94f));
            _ribbonRect = ribbonBox.GetComponent<RectTransform>();
            _ribbonRect.offsetMin = Vector2.zero;
            _ribbonRect.offsetMax = Vector2.zero;
            _summaryRibbonImage = ribbonBox.GetComponent<Image>();

            _summaryRibbonText = CreateText(
                ribbonBox.transform,
                "SummaryRibbonLabel",
                new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f),
                _font, 12, TextAnchor.MiddleLeft,
                Color.white);

            var rowsGo = new GameObject("DangerZoneRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowsRect = rowsGo.GetComponent<RectTransform>();
            _rowsRect.anchorMin = new Vector2(0.04f, 0.16f);
            _rowsRect.anchorMax = new Vector2(0.96f, 0.68f);
            _rowsRect.offsetMin = Vector2.zero;
            _rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _emptyText = CreateText(
                modal.transform, "EmptyFilterLabel",
                new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.62f),
                _font, 14, TextAnchor.MiddleCenter, Color.white);
            _emptyText.raycastTarget = false;

            _threatLevelButton = CreateActionButton(
                modal.transform, "CycleThreatLevelButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.26f, 0.13f),
                string.Format(RpgUiLocalization.Get("map.danger.panel.min_threat"), 1), _font,
                () =>
                {
                    if (CanClick(_threatLevelButton))
                        TrySetThreatCriteria(_minEffectiveThreatLevel % 5 + 1, _tierFilter);
                });
            _threatLevelButtonText = _threatLevelButton.GetComponentInChildren<Text>(true);

            _tierButton = CreateActionButton(
                modal.transform, "CycleThreatTierButton",
                new Vector2(0.28f, 0.05f), new Vector2(0.50f, 0.13f),
                RpgUiLocalization.Get("map.danger.panel.tier.all"), _font,
                () =>
                {
                    if (CanClick(_tierButton))
                        TrySetThreatCriteria(_minEffectiveThreatLevel, NextTier(_tierFilter));
                });
            _tierButtonText = _tierButton.GetComponentInChildren<Text>(true);

            _refreshButton = CreateActionButton(
                modal.transform, "RefreshDangerBriefButton",
                new Vector2(0.52f, 0.05f), new Vector2(0.73f, 0.13f),
                RpgUiLocalization.Get("map.danger.panel.refresh"), _font,
                () =>
                {
                    if (!CanClick(_refreshButton))
                    {
                        return;
                    }

                    Refresh(_lastElapsedSeconds);
                });
            _refreshButtonText = _refreshButton.GetComponentInChildren<Text>(true);

            _closeButton = CreateActionButton(
                modal.transform, "CloseDangerBriefButton",
                new Vector2(0.75f, 0.05f), new Vector2(0.96f, 0.13f),
                RpgUiLocalization.Get("map.danger.panel.close"), _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });
            _closeButtonText = _closeButton.GetComponentInChildren<Text>(true);

            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());

            _visible = false;
            _rootObject.SetActive(false);
            Refresh(0f);
            RpgUiLocalization.Changed += RefreshLocalizedControls;
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed)
            {
                return;
            }

            bool narrow = !float.IsNaN(viewportAspect) &&
                          !float.IsInfinity(viewportAspect) &&
                          viewportAspect > 0f &&
                          viewportAspect <= NarrowPortraitAspectThreshold;
            _isNarrowPortraitLayout = narrow;

            if (narrow)
            {
                Vector2 modalSize = ResolveNarrowPortraitModalSize(viewportAspect);
                _modalRect.sizeDelta = modalSize;
                ResolveNarrowPortraitVerticalAnchors(
                    modalSize.y,
                    out float tabAnchorMinY,
                    out float ribbonAnchorMinY,
                    out float ribbonAnchorMaxY,
                    out float rowsAnchorMinY,
                    out float rowsAnchorMaxY,
                    out float filterRowAnchorMinY,
                    out float filterRowAnchorMaxY,
                    out float footerRowAnchorMinY,
                    out float footerRowAnchorMaxY);
                _narrowPortraitRowsAnchorMinY = rowsAnchorMinY;
                _narrowPortraitRowsAnchorMaxY = rowsAnchorMaxY;

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, NarrowPortraitHeaderAnchorMinY), new Vector2(0.96f, NarrowPortraitHeaderAnchorMaxY));
                UpdateHeaderFit();

                SetAnchors((RectTransform)_unclearedTabButton.transform, new Vector2(0.04f, tabAnchorMinY), new Vector2(0.49f, NarrowPortraitTabAnchorMaxY));
                SetAnchors((RectTransform)_allZonesTabButton.transform, new Vector2(0.51f, tabAnchorMinY), new Vector2(0.96f, NarrowPortraitTabAnchorMaxY));
                if (_unclearedTabText != null) _unclearedTabText.fontSize = 42;
                if (_allZonesTabText != null) _allZonesTabText.fontSize = 42;

                SetAnchors(_ribbonRect, new Vector2(0.04f, ribbonAnchorMinY), new Vector2(0.96f, ribbonAnchorMaxY));
                UpdateSummaryRibbonFit();

                SetAnchors(_rowsRect, new Vector2(0.04f, rowsAnchorMinY), new Vector2(0.96f, rowsAnchorMaxY));
                SetAnchors(_emptyText.rectTransform, new Vector2(0.04f, 0.420f), new Vector2(0.96f, 0.580f));
                _emptyText.fontSize = 40;

                SetAnchors((RectTransform)_threatLevelButton.transform, new Vector2(0.04f, filterRowAnchorMinY), new Vector2(0.49f, filterRowAnchorMaxY));
                SetAnchors((RectTransform)_tierButton.transform, new Vector2(0.51f, filterRowAnchorMinY), new Vector2(0.96f, filterRowAnchorMaxY));
                SetAnchors((RectTransform)_refreshButton.transform, new Vector2(0.04f, footerRowAnchorMinY), new Vector2(0.49f, footerRowAnchorMaxY));
                SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.51f, footerRowAnchorMinY), new Vector2(0.96f, footerRowAnchorMaxY));
                if (_threatLevelButtonText != null) _threatLevelButtonText.fontSize = 42;
                if (_tierButtonText != null) _tierButtonText.fontSize = 42;
                if (_refreshButtonText != null) _refreshButtonText.fontSize = 42;
                if (_closeButtonText != null) _closeButtonText.fontSize = 42;
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                UpdateHeaderFit();

                SetAnchors((RectTransform)_unclearedTabButton.transform, new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f));
                SetAnchors((RectTransform)_allZonesTabButton.transform, new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f));
                if (_unclearedTabText != null) _unclearedTabText.fontSize = 12;
                if (_allZonesTabText != null) _allZonesTabText.fontSize = 12;

                SetAnchors(_ribbonRect, new Vector2(0.04f, 0.70f), new Vector2(0.96f, 0.78f));
                UpdateSummaryRibbonFit();

                SetAnchors(_rowsRect, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.68f));
                SetAnchors(_emptyText.rectTransform, new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.62f));
                _emptyText.fontSize = 14;

                SetAnchors((RectTransform)_threatLevelButton.transform, new Vector2(0.04f, 0.05f), new Vector2(0.26f, 0.13f));
                SetAnchors((RectTransform)_tierButton.transform, new Vector2(0.28f, 0.05f), new Vector2(0.50f, 0.13f));
                SetAnchors((RectTransform)_refreshButton.transform, new Vector2(0.52f, 0.05f), new Vector2(0.73f, 0.13f));
                SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.75f, 0.05f), new Vector2(0.96f, 0.13f));
                if (_threatLevelButtonText != null) _threatLevelButtonText.fontSize = 12;
                if (_tierButtonText != null) _tierButtonText.fontSize = 12;
                if (_refreshButtonText != null) _refreshButtonText.fontSize = 12;
                if (_closeButtonText != null) _closeButtonText.fontSize = 12;
            }

            RelayoutSpawnedRows();
        }

        public bool Show(RpgMapDangerBriefFilter? filter = null, float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (filter.HasValue && !IsKnownFilter(filter.Value)))
            {
                return false;
            }

            if (filter.HasValue)
            {
                _activeFilter = filter.Value;
            }

            _visible = true;
            _rootObject.SetActive(true);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh(elapsedSeconds);
            return true;
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

            _visible = false;
            _rootObject.SetActive(false);
            return true;
        }

        private static bool IsKnownFilter(RpgMapDangerBriefFilter filter)
        {
            return filter == RpgMapDangerBriefFilter.UnclearedOnly ||
                filter == RpgMapDangerBriefFilter.AllZones;
        }

        public bool TrySelectFilter(RpgMapDangerBriefFilter filter)
        {
            if (!IsKnownFilter(filter))
            {
                return false;
            }

            Button btn = filter == RpgMapDangerBriefFilter.UnclearedOnly
                ? _unclearedTabButton
                : _allZonesTabButton;
            if (!CanClick(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TrySetThreatCriteria(
            int minEffectiveThreatLevel = 1,
            RpgMapThreatTier? tierFilter = null)
        {
            if (!CanClick(_refreshButton) ||
                (tierFilter.HasValue && !Enum.IsDefined(typeof(RpgMapThreatTier), tierFilter.Value)))
            {
                return false;
            }

            _minEffectiveThreatLevel = Mathf.Clamp(minEffectiveThreatLevel, 1, 5);
            _tierFilter = tierFilter;
            Refresh(_lastElapsedSeconds);
            return true;
        }

        private static RpgMapThreatTier? NextTier(RpgMapThreatTier? tier)
        {
            if (!tier.HasValue) return RpgMapThreatTier.Skirmisher;
            switch (tier.Value)
            {
                case RpgMapThreatTier.Skirmisher: return RpgMapThreatTier.ElitePatrol;
                case RpgMapThreatTier.ElitePatrol: return RpgMapThreatTier.HazardBoss;
                default: return null;
            }
        }

        private static string TierLabel(RpgMapThreatTier? tier)
        {
            switch (tier)
            {
                case RpgMapThreatTier.Skirmisher: return RpgUiLocalization.Get("map.danger.panel.tier.skirmisher");
                case RpgMapThreatTier.ElitePatrol: return RpgUiLocalization.Get("map.danger.panel.tier.elite_patrol");
                case RpgMapThreatTier.HazardBoss: return RpgUiLocalization.Get("map.danger.panel.tier.hazard_boss");
                default: return RpgUiLocalization.Get("map.danger.panel.tier.all");
            }
        }

        public bool TryClickRefresh(float elapsedSeconds = 0f)
        {
            if (!CanClick(_refreshButton))
            {
                return false;
            }

            _lastElapsedSeconds = elapsedSeconds;
            _refreshButton.onClick.Invoke();
            return true;
        }

        public bool TryClickClose()
        {
            if (!CanClick(_closeButton))
            {
                return false;
            }

            _closeButton.onClick.Invoke();
            return true;
        }

        public void Refresh(float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();
            _lastElapsedSeconds = elapsedSeconds;
            _lastBrief = RpgMapDangerZoneTacticalBriefService.BuildRegionBrief(
                _bootstrapper,
                elapsedSeconds,
                _overrideGetInt);
            _lastPayoutSummary = RpgMapDangerZoneTacticalBriefService.SummarizeRemainingPayouts(_lastBrief);

            IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
            Func<string, int> read = _overrideGetInt ??
                (k => (store != null && store.TryGetValue(k, out int v)) ? v : 0);
            _lastFirstClearSummary = RpgMapDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(
                _bootstrapper.Driver.Facade.Session.Host.Layout,
                read);

            _summaryRibbonImage.color = ResolveRiskColor(_lastBrief.TravelRiskLevel);

            UpdateTabHighlight();

            List<RpgMapDangerZoneTacticalEntry> filtered =
                RpgMapDangerZoneTacticalBriefService.FilterEntries(
                    _lastBrief,
                    unclearedOnly: _activeFilter == RpgMapDangerBriefFilter.UnclearedOnly,
                    minEffectiveThreatLevel: _minEffectiveThreatLevel,
                    tierFilter: _tierFilter);
            // The regional risk color remains regional. The target below it must be
            // one the player can actually see under the current threat filters.
            _hasNearestVisibleUncleared = false;
            _nearestVisibleUnclearedEntry = default;
            foreach (RpgMapDangerZoneTacticalEntry entry in filtered)
            {
                if (entry.IsCleared)
                    continue;
                _hasNearestVisibleUncleared = true;
                _nearestVisibleUnclearedEntry = entry;
                break;
            }

            RefreshLocalizedControls();
            _emptyText.gameObject.SetActive(filtered.Count == 0);

            float spacing = _isNarrowPortraitLayout ? 16f : 6f;
            float rowHeight = _isNarrowPortraitLayout
                ? FitPortraitRowHeight(210f, spacing, filtered.Count, _modalRect.sizeDelta.y, _narrowPortraitRowsAnchorMinY, _narrowPortraitRowsAnchorMaxY)
                : 36f;

            for (int i = 0; i < filtered.Count; i++)
            {
                RpgMapDangerZoneTacticalEntry entry = filtered[i];
                Color rowColor = entry.IsCleared
                    ? new Color(0.15f, 0.23f, 0.17f, 0.90f)
                    : (entry.EffectiveThreatLevel >= 4
                        ? new Color(0.30f, 0.14f, 0.16f, 0.92f)
                        : new Color(0.13f, 0.15f, 0.22f, 0.90f));

                SpawnInfoRow(
                    "DangerRow_" + entry.MarkerId,
                    i,
                    rowHeight,
                    spacing,
                    FormatEntrySummary(entry),
                    rowColor,
                    out Text rowLabel);
                _rowBindings.Add(new DangerRowBinding(rowLabel, entry));
            }
        }

        private void RefreshLocalizedControls()
        {
            if (IsDisposed)
            {
                return;
            }

            // Reformat header, status ribbon, and existing rows in place from the
            // displayed brief without querying live progress or rebuilding rows.
            RefreshLocalizedHeader();
            RefreshLocalizedStatus();
            RefreshLocalizedRows();
            if (_unclearedTabText != null)
            {
                _unclearedTabText.text = RpgUiLocalization.Get("map.danger.panel.tab.uncleared");
            }

            if (_allZonesTabText != null)
            {
                _allZonesTabText.text = RpgUiLocalization.Get("map.danger.panel.tab.all");
            }

            if (_threatLevelButtonText != null)
            {
                _threatLevelButtonText.text = string.Format(
                    RpgUiLocalization.Get("map.danger.panel.min_threat"),
                    _minEffectiveThreatLevel);
            }

            if (_tierButtonText != null)
            {
                _tierButtonText.text = TierLabel(_tierFilter);
            }

            if (_refreshButtonText != null)
            {
                _refreshButtonText.text = RpgUiLocalization.Get("map.danger.panel.refresh");
            }

            if (_closeButtonText != null)
            {
                _closeButtonText.text = RpgUiLocalization.Get("map.danger.panel.close");
            }
        }

        private void RefreshLocalizedHeader()
        {
            if (_headerText == null || string.IsNullOrEmpty(_lastBrief.MapDisplayNameZh))
            {
                return;
            }

            _headerText.text = string.Format(
                RpgUiLocalization.Get("map.danger.panel.header"),
                _lastBrief.MapDisplayNameZh,
                _lastBrief.ClearedDangerZones,
                _lastBrief.TotalDangerZones,
                _lastBrief.RemainingDangerZones,
                _lastPayoutSummary.RemainingStandardSilver,
                _lastPayoutSummary.RemainingLockBreakSilver,
                _lastFirstClearSummary.RemainingStandardReputation,
                _lastFirstClearSummary.RemainingLockBreakReputation);
            UpdateHeaderFit();
        }

        private void UpdateHeaderFit()
        {
            if (_headerText == null)
            {
                return;
            }

            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            _headerText.fontSize = _isNarrowPortraitLayout
                ? (isEnglish ? 30 : 42)
                : (isEnglish ? 11 : 15);
        }

        private void UpdateSummaryRibbonFit()
        {
            if (_summaryRibbonText == null)
            {
                return;
            }

            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            _summaryRibbonText.fontSize = _isNarrowPortraitLayout
                ? (isEnglish ? 32 : 38)
                : (isEnglish ? 11 : 12);
        }

        private int ResolveRowFontSize()
        {
            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            return _isNarrowPortraitLayout ? (isEnglish ? 34 : 38) : 11;
        }

        private void RefreshLocalizedStatus()
        {
            if (_hasNearestVisibleUncleared)
                _summaryRibbonText.text = string.Format(RpgUiLocalization.Get(
                    "map.danger.panel.ribbon.nearest"), FormatEntrySummary(_nearestVisibleUnclearedEntry));
            else if (_lastBrief.HasNearestUncleared)
                _summaryRibbonText.text = string.Format(RpgUiLocalization.Get(
                    "map.danger.panel.ribbon.filtered_out"), _lastBrief.RemainingDangerZones);
            else
                _summaryRibbonText.text = RpgUiLocalization.Get("map.danger.brief.all_cleared");
            UpdateSummaryRibbonFit();

            _emptyText.text = _activeFilter == RpgMapDangerBriefFilter.UnclearedOnly && _lastBrief.RemainingDangerZones == 0
                ? RpgUiLocalization.Get("map.danger.panel.empty.all_cleared")
                : RpgUiLocalization.Get("map.danger.panel.empty.filtered");
        }

        private void RefreshLocalizedRows()
        {
            int fontSize = ResolveRowFontSize();
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                DangerRowBinding binding = _rowBindings[i];
                if (binding.Label == null)
                {
                    continue;
                }

                binding.Label.text = FormatEntrySummary(binding.Entry);
                binding.Label.fontSize = fontSize;
            }
        }

        public static string FormatEntrySummary(RpgMapDangerZoneTacticalEntry entry)
        {
            if (RpgUiLocalization.Language == RpgUiLocalization.Chinese &&
                !string.IsNullOrEmpty(entry.SummaryLineZh))
            {
                return entry.SummaryLineZh;
            }

            string statusTag = RpgUiLocalization.Get(
                entry.IsCleared ? "map.danger.brief.tag.cleared" : "map.danger.brief.tag.uncleared");
            return string.Format(
                RpgUiLocalization.Get("map.danger.brief.entry"),
                statusTag,
                entry.EnemyNameZh,
                entry.EffectiveThreatLevel,
                LocalizeDirection8(entry.Direction8Zh),
                entry.DistanceTiles,
                entry.EstimatedStandardSilver,
                entry.EstimatedLockBreakSilver);
        }

        private static string LocalizeDirection8(string direction8Zh)
        {
            if (string.IsNullOrEmpty(direction8Zh) ||
                RpgUiLocalization.Language == RpgUiLocalization.Chinese)
            {
                return direction8Zh ?? string.Empty;
            }

            for (int i = 0; i < DirectionKeys.Length; i++)
            {
                string key = DirectionKeys[i];
                if (string.Equals(
                    direction8Zh,
                    RpgUiLocalization.Get(key, RpgUiLocalization.Chinese),
                    StringComparison.Ordinal))
                {
                    return RpgUiLocalization.Get(key);
                }
            }

            return direction8Zh;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshLocalizedControls;
            _disposed = true;
            _visible = false;
            ClearRows();
            if (_unclearedTabButton != null)
            {
                _unclearedTabButton.onClick.RemoveAllListeners();
            }

            if (_allZonesTabButton != null)
            {
                _allZonesTabButton.onClick.RemoveAllListeners();
            }

            if (_threatLevelButton != null)
            {
                _threatLevelButton.onClick.RemoveAllListeners();
            }

            if (_tierButton != null)
            {
                _tierButton.onClick.RemoveAllListeners();
            }

            if (_refreshButton != null)
            {
                _refreshButton.onClick.RemoveAllListeners();
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private bool CanClick(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private void UpdateTabHighlight()
        {
            SetButtonColor(_unclearedTabButton, _activeFilter == RpgMapDangerBriefFilter.UnclearedOnly);
            SetButtonColor(_allZonesTabButton, _activeFilter == RpgMapDangerBriefFilter.AllZones);
        }

        private static Color ResolveRiskColor(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return new Color(0.50f, 0.16f, 0.16f, 0.94f);
                case RpgMapTravelRiskLevel.Caution:
                    return new Color(0.46f, 0.34f, 0.14f, 0.94f);
                case RpgMapTravelRiskLevel.StealthAdvantage:
                    return new Color(0.18f, 0.30f, 0.42f, 0.94f);
                default:
                    return new Color(0.14f, 0.32f, 0.22f, 0.94f);
            }
        }

        private static void SetButtonColor(Button btn, bool active)
        {
            if (btn == null)
            {
                return;
            }

            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = active
                    ? new Color(0.24f, 0.36f, 0.48f, 0.96f)
                    : new Color(0.14f, 0.16f, 0.21f, 0.86f);
            }
        }

        private void SpawnInfoRow(
            string name,
            int index,
            float height,
            float spacing,
            string label,
            Color background,
            out Text labelText)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            rowGo.GetComponent<Image>().color = background;

            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.04f) : new Vector2(0.02f, 0.04f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.96f) : new Vector2(0.98f, 0.96f);
            int rowFontSize = ResolveRowFontSize();

            Text text = CreateText(
                rowGo.transform,
                "Label",
                labelMin, labelMax,
                _font, rowFontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;
            labelText = text;

            _spawnedRows.Add(rowGo);
        }

        private static Vector2 ResolveNarrowPortraitModalSize(float viewportAspect)
        {
            float logicalViewportHeight = NarrowPortraitReferenceWidth / viewportAspect;
            float modalHeight = Mathf.Min(
                NarrowPortraitMaxModalHeight,
                logicalViewportHeight * NarrowPortraitModalHeightFraction);
            return new Vector2(NarrowPortraitModalWidth, modalHeight);
        }

        private static void ResolveNarrowPortraitVerticalAnchors(
            float modalHeight,
            out float tabAnchorMinY,
            out float ribbonAnchorMinY,
            out float ribbonAnchorMaxY,
            out float rowsAnchorMinY,
            out float rowsAnchorMaxY,
            out float filterRowAnchorMinY,
            out float filterRowAnchorMaxY,
            out float footerRowAnchorMinY,
            out float footerRowAnchorMaxY)
        {
            float safeModalHeight = modalHeight > 1f ? modalHeight : NarrowPortraitMaxModalHeight;
            float minTouchAnchorHeight = NarrowPortraitMinTouchTargetHeight / safeModalHeight;

            float tabAnchorHeight = Mathf.Max(NarrowPortraitTabMinAnchorHeight, minTouchAnchorHeight);
            tabAnchorMinY = NarrowPortraitTabAnchorMaxY - tabAnchorHeight;

            ribbonAnchorMaxY = tabAnchorMinY - NarrowPortraitSectionGapAnchor;
            ribbonAnchorMinY = ribbonAnchorMaxY - NarrowPortraitRibbonAnchorHeight;
            rowsAnchorMaxY = ribbonAnchorMinY - NarrowPortraitSectionGapAnchor;

            float footerButtonAnchorHeight = Mathf.Max(NarrowPortraitFooterMinAnchorHeight, minTouchAnchorHeight);
            footerRowAnchorMinY = NarrowPortraitFooterBottomAnchorY;
            footerRowAnchorMaxY = footerRowAnchorMinY + footerButtonAnchorHeight;

            filterRowAnchorMinY = footerRowAnchorMaxY + NarrowPortraitSectionGapAnchor;
            filterRowAnchorMaxY = filterRowAnchorMinY + footerButtonAnchorHeight;

            rowsAnchorMinY = filterRowAnchorMaxY + NarrowPortraitRowsBottomGapAnchor;
        }

        private static float FitPortraitRowHeight(
            float preferredHeight,
            float spacing,
            int rowCount,
            float modalHeight,
            float rowsAnchorMinY,
            float rowsAnchorMaxY)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            float maxHeight = (rowsAnchorMaxY - rowsAnchorMinY) * modalHeight;
            float totalHeight = (rowCount * preferredHeight) + ((rowCount - 1) * spacing);
            if (totalHeight <= maxHeight)
            {
                return preferredHeight;
            }

            return Mathf.Floor((maxHeight - ((rowCount - 1) * spacing)) / rowCount);
        }

        private void RelayoutSpawnedRows()
        {
            float spacing = _isNarrowPortraitLayout ? 16f : 6f;
            float rowHeight = _isNarrowPortraitLayout
                ? FitPortraitRowHeight(
                    210f,
                    spacing,
                    _spawnedRows.Count,
                    _modalRect.sizeDelta.y,
                    _narrowPortraitRowsAnchorMinY,
                    _narrowPortraitRowsAnchorMaxY)
                : 36f;
            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.04f) : new Vector2(0.02f, 0.04f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.96f) : new Vector2(0.98f, 0.96f);
            int rowFontSize = ResolveRowFontSize();

            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject rowGo = _spawnedRows[i];
                if (rowGo == null)
                {
                    continue;
                }

                var rect = rowGo.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchoredPosition = new Vector2(0f, -(i * (rowHeight + spacing)));
                    rect.sizeDelta = new Vector2(0f, rowHeight);
                }

                Text text = rowGo.GetComponentInChildren<Text>(true);
                if (text != null)
                {
                    SetAnchors(text.rectTransform, labelMin, labelMax);
                    text.fontSize = rowFontSize;
                }
            }
        }

        private static float ResolveCurrentViewportAspect()
        {
            return Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        }

        private static void SetAnchors(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void ClearRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row != null)
                {
                    row.SetActive(false);
                    RpgPresentationMath.DestroySafe(row);
                }
            }

            _rowBindings.Clear();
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
            RpgCjkText.FollowTextSize(text);
            return text;
        }

        private static Button CreateActionButton(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Font font,
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0.20f, 0.28f, 0.38f, 0.95f);

            var btn = go.GetComponent<Button>();
            btn.interactable = true;
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, 12, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            return btn;
        }
    }
}
