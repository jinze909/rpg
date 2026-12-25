using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Cartography &amp; Regional Reputation panel bound to
    /// RpgMapSceneBootstrapper. Lets players switch across all 4 world-map
    /// regions to inspect faction reputation ranks, 4-region reputation overview,
    /// camp supply discounts, Sworn honor titles, 15-district coverage, and
    /// 25%/50%/100% cartography milestones.
    /// </summary>
    public sealed class RpgMapCartographyReputationHudPanel : IDisposable
    {
        // Authored district and milestone titles retain their saved copy.
        // The heading current-region badge, standing banner, summary banner, region selector, and district/milestone rows follow the active UI language.

        private const float NarrowPortraitAspect = 0.60f;
        private const float NarrowPortraitReferenceWidth = 960f;
        private const float NarrowPortraitModalWidth = 920f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2240f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.014f;
        private const float NarrowPortraitDefaultRowsAnchorMaxY = 0.489f;
        // At 320px wide, the 960x540 Expand canvas scales by 1/3. With two tab rows
        // each taking 0.47 of RegionTabs height, 290 units gives ~136 units (~45px >= 44px) per tab.
        private const float NarrowPortraitMinTabsHeight = 290f;
        private const float ShortPortraitHeightThreshold = 1850f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 510f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _tabsRect;
        private readonly RectTransform _rowsRect;
        private readonly Transform _tabContainer;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _reputationText;
        private readonly Text _summaryText;
        private readonly Font _font;
        private readonly Dictionary<RpgWorldMapId, Button> _regionTabButtons =
            new Dictionary<RpgWorldMapId, Button>();
        private Button _highestStandingButton;
        private readonly List<RectTransform> _tabRects = new List<RectTransform>();
        private readonly List<Text> _tabLabels = new List<Text>();
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<RowBinding> _rowBindings = new List<RowBinding>();

        private readonly struct RowBinding
        {
            public readonly Text Label;
            public readonly bool IsDistrict;
            public readonly bool Flag;
            public readonly string TitleZh;
            public readonly int ValueA;
            public readonly int ValueB;
            public readonly int CoveragePercent;

            public static RowBinding ForDistrict(Text label, bool isHere, string displayNameZh, int width, int height, int coveragePercent)
                => new RowBinding(label, true, isHere, displayNameZh, width, height, coveragePercent);

            public static RowBinding ForMilestone(Text label, bool claimed, string titleZh, int saltSilverReward)
                => new RowBinding(label, false, claimed, titleZh, saltSilverReward, 0, -1);

            private RowBinding(Text label, bool isDistrict, bool flag, string titleZh, int valueA, int valueB, int coveragePercent)
            {
                Label = label;
                IsDistrict = isDistrict;
                Flag = flag;
                TitleZh = titleZh;
                ValueA = valueA;
                ValueB = valueB;
                CoveragePercent = coveragePercent;
            }
        }
        private RpgWorldMapId _selectedMapId;
        private string _displayedMapNameZh = string.Empty;
        private bool _displayedIsCurrentMap;
        private bool _hasDisplayedReputation;
        private RpgRegionalReputationSnapshot _displayedReputation;
        private RpgMapCompletionSummary _displayedCompletion;
        private bool _hasDisplayedSummary;
        private RpgMapWorldReputationOverview _lastWorldReputationOverview;
        private bool _hasCurrentMapCartographyPreview;
        private RpgMapCartographyProgressPreview _lastCartographyPreview;
        private float _activeDistrictCoverageRatio;
        private int _claimedMilestoneCount;
        private int _totalMilestoneCount;
        private int _remainingMilestoneSaltSilver;
        private bool _portraitLayout;
        private float _lastModalHeight = LegacyModalSize.y;
        private float _portraitRowsAnchorMaxY = NarrowPortraitDefaultRowsAnchorMaxY;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public RpgWorldMapId SelectedMapId => _selectedMapId;
        public RpgMapWorldReputationOverview LastWorldReputationOverview => _lastWorldReputationOverview;
        public string WorldReputationSummaryZh => _lastWorldReputationOverview.SummaryLineZh;
        public bool HasCurrentMapCartographyPreview => _hasCurrentMapCartographyPreview;
        public RpgMapCartographyProgressPreview LastCartographyPreview => _lastCartographyPreview;
        public string CartographyPreviewSummaryZh => _hasCurrentMapCartographyPreview ? _lastCartographyPreview.SummaryZh : string.Empty;
        public float ActiveDistrictCoverageRatio => _activeDistrictCoverageRatio;
        public int ClaimedMilestoneCount => _claimedMilestoneCount;
        public int TotalMilestoneCount => _totalMilestoneCount;
        public int RemainingMilestoneSaltSilver => _remainingMilestoneSaltSilver;
        public int DisplayedRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string ReputationText => _reputationText != null ? _reputationText.text : string.Empty;
        public string SummaryText => _summaryText != null ? _summaryText.text : string.Empty;

        public RpgMapCartographyReputationHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            _selectedMapId = _bootstrapper.IsDisposed
                ? RpgWorldMapId.EchoWell
                : _bootstrapper.Driver.Facade.CurrentMapId;

            _rootObject = new GameObject("MapCartographyReputationHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 65;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "CartographyReputationModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 510f),
                new Color(0.07f, 0.09f, 0.12f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.925f), new Vector2(0.96f, 0.985f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.86f, 0.58f, 1f));

            _reputationText = CreateText(
                modal.transform,
                "ReputationLabel",
                new Vector2(0.04f, 0.865f), new Vector2(0.96f, 0.920f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            var tabsGo = new GameObject("RegionTabs", typeof(RectTransform));
            tabsGo.transform.SetParent(modal.transform, false);
            _tabsRect = tabsGo.GetComponent<RectTransform>();
            _tabsRect.anchorMin = new Vector2(0.04f, 0.795f);
            _tabsRect.anchorMax = new Vector2(0.96f, 0.860f);
            _tabsRect.offsetMin = Vector2.zero;
            _tabsRect.offsetMax = Vector2.zero;
            _tabContainer = tabsGo.transform;

            BuildRegionTabs();

            _summaryText = CreateText(
                modal.transform,
                "SummaryLabel",
                new Vector2(0.04f, 0.445f), new Vector2(0.96f, 0.790f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            var rowsGo = new GameObject("DistrictAndMilestoneRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowsRect = rowsGo.GetComponent<RectTransform>();
            _rowsRect.anchorMin = new Vector2(0.04f, 0.010f);
            _rowsRect.anchorMax = new Vector2(0.96f, 0.440f);
            _rowsRect.offsetMin = Vector2.zero;
            _rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            float initialAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            ApplyLayout(initialAspect <= NarrowPortraitAspect, initialAspect, refreshRows: false);
            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
            RefreshLocalizedRegionTabs();
            RpgUiLocalization.Changed += RefreshLocalizedRegionTabs;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed || _modalRect == null)
            {
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
            {
                return;
            }

            ApplyLayout(aspect <= NarrowPortraitAspect, aspect, refreshRows: true);
        }

        private static float ResolveNarrowPortraitModalHeight(float aspect)
        {
            float clampedAspect = Mathf.Max(0.25f, aspect);
            float canvasHeight = NarrowPortraitReferenceWidth / clampedAspect;
            return Mathf.Clamp(
                Mathf.Round(canvasHeight * NarrowPortraitModalHeightFraction),
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight);
        }

        private void ApplyLayout(bool portrait, float aspect, bool refreshRows)
        {
            float nextModalHeight = portrait
                ? ResolveNarrowPortraitModalHeight(aspect)
                : LegacyModalSize.y;
            if (portrait == _portraitLayout && Mathf.Approximately(nextModalHeight, _lastModalHeight))
            {
                return;
            }
            _portraitLayout = portrait;
            _lastModalHeight = nextModalHeight;

            if (portrait)
            {
                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, nextModalHeight);
                float tabsHeightFrac = Mathf.Max(0.136f, NarrowPortraitMinTabsHeight / nextModalHeight);
                const float tabsMaxY = 0.886f;
                float tabsMinY = tabsMaxY - tabsHeightFrac;
                float summaryMaxY = tabsMinY - 0.006f;
                float summaryMinY = Mathf.Min(0.495f, summaryMaxY - 0.220f);
                _portraitRowsAnchorMaxY = summaryMinY - 0.006f;

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.952f), new Vector2(0.96f, 0.990f));
                _headerText.fontSize = 36;

                SetAnchors(_reputationText.rectTransform, new Vector2(0.04f, 0.892f), new Vector2(0.96f, 0.948f));
                _reputationText.fontSize = 30;

                SetAnchors(_tabsRect, new Vector2(0.04f, tabsMinY), new Vector2(0.96f, tabsMaxY));
                LayoutTabButtons(true);

                SetAnchors(_summaryText.rectTransform, new Vector2(0.04f, summaryMinY), new Vector2(0.96f, summaryMaxY));
                _summaryText.fontSize = 30;

                SetAnchors(_rowsRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, _portraitRowsAnchorMaxY));
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.925f), new Vector2(0.96f, 0.985f));
                _headerText.fontSize = 18;

                SetAnchors(_reputationText.rectTransform, new Vector2(0.04f, 0.865f), new Vector2(0.96f, 0.920f));
                _reputationText.fontSize = 16;

                SetAnchors(_tabsRect, new Vector2(0.04f, 0.795f), new Vector2(0.96f, 0.860f));
                LayoutTabButtons(false);

                SetAnchors(_summaryText.rectTransform, new Vector2(0.04f, 0.445f), new Vector2(0.96f, 0.790f));
                _summaryText.fontSize = 16;

                SetAnchors(_rowsRect, new Vector2(0.04f, 0.010f), new Vector2(0.96f, 0.440f));
            }

            if (refreshRows && !IsDisposed && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        private void LayoutTabButtons(bool portrait)
        {
            int total = _tabRects.Count;
            if (total == 0)
            {
                return;
            }

            if (!portrait)
            {
                float width = 1f / total;
                for (int i = 0; i < total; i++)
                {
                    float xMin = i * width + 0.006f;
                    float xMax = (i == total - 1 ? 1f : (i + 1) * width) - 0.006f;
                    SetAnchors(_tabRects[i], new Vector2(xMin, 0.05f), new Vector2(xMax, 0.95f));
                    _tabLabels[i].fontSize = 16;
                }
                return;
            }

            int topCount = (total + 1) / 2;
            int bottomCount = Mathf.Max(1, total - topCount);
            for (int i = 0; i < total; i++)
            {
                if (i < topCount)
                {
                    float w = 1f / topCount;
                    SetAnchors(_tabRects[i],
                        new Vector2(i * w + 0.006f, 0.525f),
                        new Vector2((i + 1) * w - 0.006f, 0.995f));
                }
                else
                {
                    int col = i - topCount;
                    float w = 1f / bottomCount;
                    SetAnchors(_tabRects[i],
                        new Vector2(col * w + 0.006f, 0.005f),
                        new Vector2((col + 1) * w - 0.006f, 0.475f));
                }
                _tabLabels[i].fontSize = 30;
            }
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            _selectedMapId = _bootstrapper.Driver.Facade.CurrentMapId;

            _visible = true;
            _rootObject.SetActive(true);
            Refresh();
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

        public bool TrySelectRegion(RpgWorldMapId mapId)
        {
            if (!_regionTabButtons.TryGetValue(mapId, out Button btn) || !CanSelectRegion(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TrySelectHighestStandingRegion()
        {
            if (!IsVisible || _canvas == null || !_canvas.isActiveAndEnabled || _bootstrapper.IsDisposed)
            {
                return false;
            }

            // Read authoritative standing at the time of selection. The displayed
            // overview may predate a reputation grant while the panel is open.
            IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
            var reputation = new RpgMapRegionalReputationService(
                k => store != null && store.TryGetValue(k, out int v) ? v : 0);
            return TrySelectRegion(reputation.BuildWorldOverview().HighestStandingMapId);
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();

            IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
            Func<string, int> read = k => (store != null && store.TryGetValue(k, out int v)) ? v : 0;
            var repService = new RpgMapRegionalReputationService(read);
            _lastWorldReputationOverview = repService.BuildWorldOverview();
            RpgRegionalReputationSnapshot rep = repService.GetSnapshot(_selectedMapId);

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            bool isCurrentMap = facade.CurrentMapId == _selectedMapId;
            _displayedIsCurrentMap = isCurrentMap;
            _displayedMapNameZh = ResolveMapDisplayNameZh(_selectedMapId);
            _displayedReputation = rep;
            _hasDisplayedReputation = true;

            RefreshHeadingCaption();
            RefreshReputationCaption();

            UpdateTabHighlight();

            RpgMapCartographyMilestone[] milestones = RpgMapDistrictCatalog.GetMilestones(_selectedMapId);
            _claimedMilestoneCount = 0;
            _totalMilestoneCount = milestones.Length;
            _remainingMilestoneSaltSilver = 0;
            for (int i = 0; i < milestones.Length; i++)
            {
                if (read(milestones[i].MakinomKey) == 1)
                {
                    _claimedMilestoneCount++;
                }
                else
                {
                    _remainingMilestoneSaltSilver += Math.Max(0, milestones[i].SaltSilverReward);
                }
            }

            if (isCurrentMap)
            {
                RpgMapCompletionSummary comp = facade.GetCompletionSummary();
                _displayedCompletion = comp;
                _lastCartographyPreview = facade.DistrictTracker.BuildCartographyPreview(comp.OverallCompletionPercent);
                _hasCurrentMapCartographyPreview = true;
                _activeDistrictCoverageRatio = facade.DistrictTracker.ComputeDistrictChunkCoverageRatio(facade.DistrictTracker.CurrentDistrictId);
            }
            else
            {
                _displayedCompletion = default;
                _hasCurrentMapCartographyPreview = false;
                _lastCartographyPreview = default;
                _activeDistrictCoverageRatio = 0f;
            }

            _hasDisplayedSummary = true;
            RefreshSummaryCaption();

            IReadOnlyList<RpgMapDistrictDef> districts = RpgMapDistrictCatalog.GetDistricts(_selectedMapId);
            string activeDistrictId = isCurrentMap ? facade.DistrictTracker.CurrentDistrictId : string.Empty;

            int totalRows = Math.Max(1, districts.Count + milestones.Length);
            float spacing = _portraitLayout ? (_lastModalHeight < ShortPortraitHeightThreshold ? 6f : 8f) : 1.5f;
            float rowHeight = _portraitLayout
                ? Mathf.Floor((_lastModalHeight * (_portraitRowsAnchorMaxY - NarrowPortraitRowsAnchorMinY) - spacing * (totalRows - 1)) / totalRows)
                : 29.5f;
            int rowFontSize = _portraitLayout ? 30 : 16;
            int rowIndex = 0;

            for (int i = 0; i < districts.Count; i++)
            {
                RpgMapDistrictDef d = districts[i];
                bool isHere = isCurrentMap && string.Equals(d.Id, activeDistrictId, StringComparison.Ordinal);
                int coveragePercent = isCurrentMap
                    ? Mathf.RoundToInt(facade.DistrictTracker.ComputeDistrictChunkCoverageRatio(d.Id) * 100f)
                    : -1;
                string line = FormatRowText(RowBinding.ForDistrict(
                    null, isHere, d.DisplayNameZh, d.BoundsTiles.width, d.BoundsTiles.height, coveragePercent));
                Text labelText = SpawnInfoRow(
                    "DistrictRow_" + d.Id,
                    rowIndex++,
                    rowHeight,
                    spacing,
                    rowFontSize,
                    line,
                    isHere ? new Color(0.18f, 0.28f, 0.22f, 0.92f) : new Color(0.12f, 0.14f, 0.19f, 0.88f));
                _rowBindings.Add(RowBinding.ForDistrict(
                    labelText, isHere, d.DisplayNameZh, d.BoundsTiles.width, d.BoundsTiles.height, coveragePercent));
            }

            for (int i = 0; i < milestones.Length; i++)
            {
                RpgMapCartographyMilestone m = milestones[i];
                bool claimed = read(m.MakinomKey) == 1;
                string line = FormatRowText(RowBinding.ForMilestone(
                    null, claimed, m.TitleZh, m.SaltSilverReward));
                Text labelText = SpawnInfoRow(
                    "MilestoneRow_" + m.ThresholdPercent,
                    rowIndex++,
                    rowHeight,
                    spacing,
                    rowFontSize,
                    line,
                    claimed ? new Color(0.18f, 0.22f, 0.16f, 0.90f) : new Color(0.14f, 0.13f, 0.18f, 0.86f));
                _rowBindings.Add(RowBinding.ForMilestone(labelText, claimed, m.TitleZh, m.SaltSilverReward));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshLocalizedRegionTabs;
            _disposed = true;
            _visible = false;
            ClearRows();
            foreach (KeyValuePair<RpgWorldMapId, Button> kv in _regionTabButtons)
            {
                if (kv.Value != null)
                {
                    kv.Value.onClick.RemoveAllListeners();
                }
            }

            if (_highestStandingButton != null)
            {
                _highestStandingButton.onClick.RemoveAllListeners();
                _highestStandingButton = null;
            }

            _regionTabButtons.Clear();
            _tabRects.Clear();
            _tabLabels.Clear();
            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private bool CanSelectRegion(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.gameObject.activeInHierarchy && button.IsInteractable();
        }

        private void BuildRegionTabs()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            float width = 1f / (specs.Count + 1);
            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                RpgWorldMapId capturedId = spec.MapId;
                float xMin = i * width;
                float xMax = (i + 1) * width;

                var go = new GameObject("Tab_" + spec.MapId, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(_tabContainer, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(xMin + 0.006f, 0.05f);
                rect.anchorMax = new Vector2(xMax - 0.006f, 0.95f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var btn = go.GetComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    if (!CanSelectRegion(btn))
                        return;

                    _selectedMapId = capturedId;
                    Refresh();
                });

                Text txt = CreateText(
                    go.transform,
                    "Label",
                    Vector2.zero, Vector2.one,
                    _font, 16, TextAnchor.MiddleCenter,
                    Color.white);
                txt.text = spec.DisplayNameZh;

                _regionTabButtons[spec.MapId] = btn;
                _tabRects.Add(rect);
                _tabLabels.Add(txt);
            }

            var highestGo = new GameObject("HighestStandingButton", typeof(RectTransform), typeof(Image), typeof(Button));
            highestGo.transform.SetParent(_tabContainer, false);
            var highestRect = highestGo.GetComponent<RectTransform>();
            highestRect.anchorMin = new Vector2(specs.Count * width + 0.006f, 0.05f);
            highestRect.anchorMax = new Vector2(0.994f, 0.95f);
            highestRect.offsetMin = Vector2.zero;
            highestRect.offsetMax = Vector2.zero;
            highestGo.GetComponent<Image>().color = new Color(0.26f, 0.23f, 0.14f, 0.96f);
            var highestButton = highestGo.GetComponent<Button>();
            _highestStandingButton = highestButton;
            highestButton.onClick.AddListener(() =>
            {
                if (CanSelectRegion(highestButton))
                    TrySelectHighestStandingRegion();
            });
            Text highestLabel = CreateText(highestGo.transform, "Label",
                Vector2.zero, Vector2.one, _font, 16, TextAnchor.MiddleCenter, Color.white);
            highestLabel.text = RpgUiLocalization.Get("map.reputation.panel.highest_tab");
            highestLabel.raycastTarget = false;
            _tabRects.Add(highestRect);
            _tabLabels.Add(highestLabel);
        }

        private void RefreshLocalizedRegionTabs()
        {
            if (IsDisposed || _bootstrapper.IsDisposed) return;
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                _tabLabels[i].text = chinese ? spec.DisplayNameZh : CompactEnglishRegionTab(spec);
            }
            _tabLabels[specs.Count].text = RpgUiLocalization.Get("map.reputation.panel.highest_tab");
            RefreshHeadingCaption();
            RefreshReputationCaption();
            RefreshSummaryCaption();
            RefreshRowCaptions();
        }

        private void RefreshRowCaptions()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                RowBinding binding = _rowBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = FormatRowText(binding);
                }
            }
        }

        private static string FormatRowText(RowBinding binding)
        {
            if (binding.IsDistrict)
            {
                string tag = RpgUiLocalization.Get(binding.Flag
                    ? "map.reputation.panel.district_here"
                    : "map.reputation.panel.district");
                string coverageSegment = binding.CoveragePercent >= 0
                    ? string.Format(RpgUiLocalization.Get("map.reputation.panel.district_coverage"), binding.CoveragePercent)
                    : string.Empty;
                return tag + string.Format(RpgUiLocalization.Get("map.reputation.panel.district_row"),
                    binding.TitleZh, binding.ValueA, binding.ValueB) + coverageSegment;
            }

            return string.Format(
                RpgUiLocalization.Get(binding.Flag
                    ? "map.reputation.panel.milestone_row_claimed"
                    : "map.reputation.panel.milestone_row_open"),
                binding.TitleZh, binding.ValueA);
        }

        private void RefreshHeadingCaption()
        {
            if (_headerText == null || string.IsNullOrEmpty(_displayedMapNameZh))
            {
                return;
            }

            _headerText.text = _displayedMapNameZh +
                (_displayedIsCurrentMap ? RpgUiLocalization.Get("map.reputation.panel.current_suffix") : string.Empty);
        }

        private void RefreshReputationCaption()
        {
            if (_reputationText == null || !_hasDisplayedReputation)
            {
                return;
            }

            string honorSegment = string.IsNullOrEmpty(_displayedReputation.HonorTitleZh)
                ? string.Empty
                : string.Format(
                    RpgUiLocalization.Get("map.reputation.panel.honor_segment"),
                    _displayedReputation.HonorTitleZh);

            _reputationText.text = string.Format(
                    RpgUiLocalization.Get("map.reputation.panel.standing"),
                    _displayedReputation.FactionNameZh,
                    _displayedReputation.RankNameZh,
                    _displayedReputation.Points,
                    _displayedReputation.CampSupplyDiscountPercent) +
                honorSegment;
        }

        private void RefreshSummaryCaption()
        {
            if (_summaryText == null || !_hasDisplayedSummary)
            {
                return;
            }

            string nextRankText = _displayedReputation.PointsToNextRank > 0
                ? string.Format(RpgUiLocalization.Get("map.reputation.panel.next_rank"), _displayedReputation.PointsToNextRank)
                : RpgUiLocalization.Get("map.reputation.panel.top_rank");

            if (_displayedIsCurrentMap)
            {
                _summaryText.text = string.Format(RpgUiLocalization.Get("map.reputation.panel.cartography"),
                                        _displayedCompletion.OverallCompletionPercent,
                                        _displayedCompletion.VisitedChunks, _displayedCompletion.TotalChunks,
                                        _displayedCompletion.DiscoveredMarkers, _displayedCompletion.TotalMarkers,
                                        _displayedCompletion.LootedCaches, _displayedCompletion.TotalCaches,
                                        _displayedCompletion.UnlockedShortcuts, _displayedCompletion.TotalShortcuts,
                                        _displayedCompletion.InspectedStorySpots, _displayedCompletion.TotalStorySpots) + "\n" +
                                    string.Format(RpgUiLocalization.Get("map.reputation.panel.milestones"),
                                        _claimedMilestoneCount, _totalMilestoneCount, _remainingMilestoneSaltSilver,
                                        nextRankText) + "\n" +
                                    _lastCartographyPreview.SummaryZh + "\n" +
                                    _lastWorldReputationOverview.SummaryLineZh;
            }
            else
            {
                _summaryText.text = RpgUiLocalization.Get("map.reputation.panel.remote_region") + "\n" +
                                    string.Format(RpgUiLocalization.Get("map.reputation.panel.milestones_claimed"),
                                        _claimedMilestoneCount, _totalMilestoneCount, _remainingMilestoneSaltSilver,
                                        nextRankText) + "\n" +
                                    _lastWorldReputationOverview.SummaryLineZh;
            }
        }

        // Use recognizable region names, not the long atlas descriptions that wrap
        // when the selector is divided into five compact buttons.
        private static string CompactEnglishRegionTab(RpgExpandedMapSpec spec)
        {
            switch (spec.MapId)
            {
                case RpgWorldMapId.EchoWell: return "Echo Well";
                case RpgWorldMapId.RedSaltHarbor: return "Red Salt Harbor";
                case RpgWorldMapId.WhitewaterCrossing: return "Whitewater";
                case RpgWorldMapId.MineCamp: return "Mine Camp";
                default: return spec.DisplayNameEn;
            }
        }

        private void UpdateTabHighlight()
        {
            foreach (KeyValuePair<RpgWorldMapId, Button> kv in _regionTabButtons)
            {
                if (kv.Value == null)
                {
                    continue;
                }

                var img = kv.Value.GetComponent<Image>();
                if (img != null)
                {
                    img.color = kv.Key == _selectedMapId
                        ? new Color(0.24f, 0.36f, 0.48f, 0.96f)
                        : new Color(0.14f, 0.16f, 0.21f, 0.86f);
                }
            }
        }

        private Text SpawnInfoRow(
            string name,
            int index,
            float height,
            float spacing,
            int fontSize,
            string label,
            Color background)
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

            Text text = CreateText(
                rowGo.transform,
                "Label",
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.98f),
                _font, fontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            _spawnedRows.Add(rowGo);
            return text;
        }

        private void ClearRows()
        {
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

        private static string ResolveMapDisplayNameZh(RpgWorldMapId mapId)
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                if (spec.MapId == mapId)
                {
                    return spec.DisplayNameZh;
                }
            }

            return mapId.ToString();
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
            Text text = RpgUiTheme.CreateLabel(parent, fontSize, Vector2.zero, Vector2.zero, color);
            text.gameObject.name = name;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.resizeTextForBestFit = false;
            text.resizeTextMinSize = fontSize;
            text.resizeTextMaxSize = fontSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            RpgCjkText.FollowTextSize(text);
            return text;
        }
    }
}
