using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgMapRumorLoreTab : byte
    {
        FieldRumors = 0,
        StorySpots = 1
    }

    /// <summary>
    /// Interactive UGUI Field Rumor &amp; Environmental Lore Codex panel bound to
    /// RpgMapSceneBootstrapper. Displays all or undiscovered field NPC rumors
    /// (with one-click landmark tracking once heard) and environmental story spots on
    /// the active world-map map with LivingWorldService-backed progress summary and nearest
    /// undiscovered bearing guidance under a zero-leak IDisposable lifecycle.
    /// </summary>
    public sealed class RpgMapFieldRumorAndLoreHudPanel : IDisposable
    {
        // Authored NPC names, rumor hints, and lore descriptions are authored in Chinese,
        // while panel navigation, progress, row status/detail framing, and status messages follow the active locale.
        private const string ZhLocale = RpgUiLocalization.Chinese;
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitModalWidth = 900f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2250f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.025f;
        private const float NarrowPortraitDefaultRowsAnchorMaxY = 0.70f;
        // CanvasScaler uses 960x540 Expand (scale = 1/3 at 320px width), so 134u >= 44.67px.
        private const float NarrowPortraitMinTouchTargetHeight = 134f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 500f);
        // Portrait row columns: text, a gap, then the status button wide enough
        // for "追踪地标" on one line at 42.
        private const float PortraitRowTextRight = 0.71f;
        private const float PortraitRowButtonLeft = 0.73f;

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly Text _progressText;
        private readonly Text _statusText;
        private readonly Button _rumorsTabButton;
        private readonly Button _loreTabButton;
        private readonly struct RowBinding
        {
            public readonly bool IsLore;
            public readonly Text TitleLabel;
            public readonly Text DetailLabel;
            public readonly bool Discovered;
            public readonly string PrimaryZh;
            public readonly string PrimaryEn;
            public readonly string SecondaryZh;
            public readonly bool HasTarget;
            public readonly string TargetTitleZh;
            public readonly string TargetTitleEn;
            public readonly int TileX;
            public readonly int TileY;

            public RowBinding(
                bool isLore,
                Text titleLabel,
                Text detailLabel,
                bool discovered,
                string primaryZh,
                string primaryEn,
                string secondaryZh,
                bool hasTarget,
                string targetTitleZh,
                string targetTitleEn,
                int tileX,
                int tileY)
            {
                IsLore = isLore;
                TitleLabel = titleLabel;
                DetailLabel = detailLabel;
                Discovered = discovered;
                PrimaryZh = primaryZh;
                PrimaryEn = primaryEn;
                SecondaryZh = secondaryZh;
                HasTarget = hasTarget;
                TargetTitleZh = targetTitleZh;
                TargetTitleEn = targetTitleEn;
                TileX = tileX;
                TileY = tileY;
            }
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> _trackButtons =
            new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<Text, string> _trackCaptionKeys = new Dictionary<Text, string>();
        private readonly List<RowBinding> _rowBindings = new List<RowBinding>();
        private RpgMapRumorLoreTab _activeTab = RpgMapRumorLoreTab.FieldRumors;
        private RpgMapLivingWorldProgressSummary _lastProgressSummary;
        private RpgWorldMapId? _displayedMapId;
        private string _displayedMapNameZh = string.Empty;
        private string _displayedMapNameEn = string.Empty;
        private ulong _displayedRestoreRevision;
        private bool _undiscoveredOnly;
        private int _heardRumorCount;
        private int _totalRumorCount;
        private int _inspectedStorySpotCount;
        private int _totalStorySpotCount;
        private string _statusKey;
        private string _statusTargetZh;
        private string _statusTargetEn;
        private string _nearestUndiscoveredId = string.Empty;
        private float _nearestUndiscoveredDistanceTiles;
        private string _nearestUndiscoveredLabelZh = string.Empty;
        private bool _isNarrowPortraitLayout;
        private float _appliedNarrowPortraitModalHeight;
        private float _narrowPortraitRowsAnchorMaxY = NarrowPortraitDefaultRowsAnchorMaxY;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapRumorLoreTab ActiveTab => _activeTab;
        public RpgMapLivingWorldProgressSummary LastProgressSummary => _lastProgressSummary;
        public string ProgressSummaryText => _lastProgressSummary.SummaryZh;
        public bool UndiscoveredOnly => _undiscoveredOnly;
        public int HeardRumorCount => _heardRumorCount;
        public int TotalRumorCount => _totalRumorCount;
        public int InspectedStorySpotCount => _inspectedStorySpotCount;
        public int TotalStorySpotCount => _totalStorySpotCount;
        public string NearestUndiscoveredId => _nearestUndiscoveredId;
        public float NearestUndiscoveredDistanceTiles => _nearestUndiscoveredDistanceTiles;
        public string NearestUndiscoveredLabelZh => _nearestUndiscoveredLabelZh;
        public int DisplayedRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string ProgressText => _progressText != null ? _progressText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapFieldRumorAndLoreHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));

            _rootObject = new GameObject("MapFieldRumorAndLoreHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 68;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "RumorLoreModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.08f, 0.11f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.90f), new Vector2(0.96f, 0.97f),
                22, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.86f, 0.60f, 1f));

            _progressText = CreateText(
                modal.transform,
                "ProgressLabel",
                new Vector2(0.04f, 0.73f), new Vector2(0.96f, 0.79f),
                16, TextAnchor.MiddleLeft,
                new Color(0.76f, 0.84f, 0.90f, 1f));

            _rumorsTabButton = CreateActionButton(
                modal.transform, "Tab_FieldRumors",
                new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f),
                RpgUiLocalization.Get("map.rumor.tab.rumors"), interactable: true,
                () =>
                {
                    _activeTab = RpgMapRumorLoreTab.FieldRumors;
                    Refresh();
                }, 18);

            _loreTabButton = CreateActionButton(
                modal.transform, "Tab_StorySpots",
                new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f),
                RpgUiLocalization.Get("map.rumor.tab.lore"), interactable: true,
                () =>
                {
                    _activeTab = RpgMapRumorLoreTab.StorySpots;
                    Refresh();
                }, 18);

            _statusText = CreateText(
                modal.transform,
                "StatusLabel",
                new Vector2(0.04f, 0.67f), new Vector2(0.96f, 0.72f),
                14, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            var rowsGo = new GameObject("RumorLoreRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.05f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.65f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            RpgUiLocalization.Changed += RefreshLocalizedNavigation;
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool nextNarrow = viewportAspect <= NarrowPortraitAspectThreshold;
            float nextModalHeight = nextNarrow ? ComputeNarrowPortraitModalHeight(viewportAspect) : 0f;
            bool changed = nextNarrow != _isNarrowPortraitLayout ||
                (nextNarrow && !Mathf.Approximately(nextModalHeight, _appliedNarrowPortraitModalHeight));
            _isNarrowPortraitLayout = nextNarrow;
            _appliedNarrowPortraitModalHeight = nextModalHeight;

            if (_isNarrowPortraitLayout)
            {
                float safeModalHeight = Mathf.Max(1f, nextModalHeight);
                float tabMaxY = 0.918f;
                float tabHeight = Mathf.Max(0.070f, NarrowPortraitMinTouchTargetHeight / safeModalHeight);
                float tabMinY = tabMaxY - tabHeight;
                float progressMaxY = tabMinY - 0.008f;
                float progressMinY = progressMaxY - 0.060f;
                float statusMaxY = progressMinY - 0.008f;
                float statusMinY = statusMaxY - 0.040f;
                float rowsMaxY = statusMinY - 0.014f;
                _narrowPortraitRowsAnchorMaxY = rowsMaxY;

                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, nextModalHeight);
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.925f), new Vector2(0.96f, 0.985f));
                SetTextFontSize(_headerText, 66);

                SetAnchors(_rumorsTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, tabMinY), new Vector2(0.49f, tabMaxY));
                SetAnchors(_loreTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, tabMinY), new Vector2(0.96f, tabMaxY));
                SetButtonFontSize(_rumorsTabButton, 54);
                SetButtonFontSize(_loreTabButton, 54);

                SetAnchors(_progressText.rectTransform, new Vector2(0.04f, progressMinY), new Vector2(0.96f, progressMaxY));
                SetTextFontSize(_progressText, 48);
                SetAnchors(_statusText.rectTransform, new Vector2(0.04f, statusMinY), new Vector2(0.96f, statusMaxY));
                SetTextFontSize(_statusText, ResolveNarrowPortraitStatusFontSize());

                SetAnchors(_rowContainerRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, rowsMaxY));
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.90f), new Vector2(0.96f, 0.97f));
                SetTextFontSize(_headerText, 22);

                SetAnchors(_rumorsTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f));
                SetAnchors(_loreTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f));
                SetButtonFontSize(_rumorsTabButton, 18);
                SetButtonFontSize(_loreTabButton, 18);

                SetAnchors(_progressText.rectTransform, new Vector2(0.04f, 0.73f), new Vector2(0.96f, 0.79f));
                SetTextFontSize(_progressText, 16);
                SetAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.67f), new Vector2(0.96f, 0.72f));
                SetTextFontSize(_statusText, 14);

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.65f));
            }

            if (changed && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        public bool Show(RpgMapRumorLoreTab? tab = null)
        {
            // Reject unknown serialized tab IDs before changing visibility or selection.
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (tab.HasValue && !Enum.IsDefined(typeof(RpgMapRumorLoreTab), tab.Value)))
            {
                return false;
            }

            if (tab.HasValue)
            {
                _activeTab = tab.Value;
            }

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

        public bool TrySelectTab(RpgMapRumorLoreTab tab)
        {
            if (!Enum.IsDefined(typeof(RpgMapRumorLoreTab), tab))
            {
                return false;
            }

            Button btn = tab == RpgMapRumorLoreTab.FieldRumors ? _rumorsTabButton : _loreTabButton;
            if (!CanInvoke(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TrySetUndiscoveredOnly(bool undiscoveredOnly)
        {
            Button guardBtn = _activeTab == RpgMapRumorLoreTab.FieldRumors
                ? _rumorsTabButton
                : _loreTabButton;
            if (!CanInvoke(guardBtn))
            {
                return false;
            }

            _undiscoveredOnly = undiscoveredOnly;
            Refresh();
            return true;
        }

        public bool TryClickTrackRumorTarget(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) ||
                !_trackButtons.TryGetValue(npcId, out Button btn) ||
                !CanInvoke(btn) || !ValidateTrackingView())
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            if (_displayedMapId != mapId ||
                _displayedRestoreRevision != _bootstrapper.SaveRestoreRevision)
            {
                _statusKey = null;
                _statusTargetZh = null;
                _statusTargetEn = null;
                _statusText.text = string.Empty;
            }
            _displayedMapId = mapId;
            var displayedSpec = facade.Session.Host.Layout.Spec;
            _displayedMapNameZh = displayedSpec.DisplayNameZh;
            _displayedMapNameEn = displayedSpec.DisplayNameEn;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            Vector2 playerPos = facade.Session.Host.PlayerPosition;
            IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
            Func<string, int> read = k => (store != null && store.TryGetValue(k, out int v)) ? v : 0;
            RpgMapLivingWorldService livingWorld = facade.ActivityDirector.LivingWorld;

            IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(mapId);
            IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(mapId);

            _lastProgressSummary = livingWorld.BuildLivingWorldProgressSummary();
            _heardRumorCount = _lastProgressSummary.HeardRumorCount;
            _totalRumorCount = _lastProgressSummary.TotalRumorCount;
            _inspectedStorySpotCount = _lastProgressSummary.InspectedStorySpotCount;
            _totalStorySpotCount = _lastProgressSummary.TotalStorySpotCount;

            RefreshLocalizedNavigation();

            UpdateTabHighlight();

            if (_activeTab == RpgMapRumorLoreTab.FieldRumors)
            {
                int visibleRumorCount = 0;
                for (int i = 0; i < npcs.Count; i++)
                {
                    if (!_undiscoveredOnly || read(npcs[i].RumorMakinomKey) != 1)
                    {
                        visibleRumorCount++;
                    }
                }

                float spacing = _isNarrowPortraitLayout ? 18f : 4f;
                float rowHeight = _isNarrowPortraitLayout
                    ? ComputeNarrowPortraitRowHeight(visibleRumorCount, spacing, 180f)
                    : 46f;
                int rowIndex = 0;

                if (livingWorld.TryFindNearestUnheardRumorNpc(playerPos, out RpgFieldNpcDef nearestNpc, out float nearestDist))
                {
                    _nearestUndiscoveredId = nearestNpc.Id;
                    _nearestUndiscoveredDistanceTiles = nearestDist;
                    string nearestDir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, nearestNpc.Tile);
                    _nearestUndiscoveredLabelZh = string.Format(RpgUiLocalization.Get("map.rumor.nearest.npc", ZhLocale),
                        nearestNpc.DisplayNameZh, nearestDir, Mathf.CeilToInt(nearestDist));
                }
                else
                {
                    _nearestUndiscoveredId = string.Empty;
                    _nearestUndiscoveredDistanceTiles = 0f;
                    _nearestUndiscoveredLabelZh = RpgUiLocalization.Get("map.rumor.nearest.rumors_done", ZhLocale);
                }

                for (int i = 0; i < npcs.Count; i++)
                {
                    RpgFieldNpcDef npc = npcs[i];
                    bool heard = read(npc.RumorMakinomKey) == 1;
                    if (_undiscoveredOnly && heard)
                    {
                        continue;
                    }

                    bool hasTarget = !string.IsNullOrEmpty(npc.RumorTargetMarkerId);
                    RpgMapLandmarkMarker targetMarker = default;
                    bool foundMarker = hasTarget &&
                        RpgWorldLandmarkCatalog.TryGetMarker(mapId, npc.RumorTargetMarkerId, out targetMarker);

                    bool canTrack = heard && foundMarker;
                    string captionKey = canTrack ? "map.rumor.row.track" : "map.rumor.row.no_lead";
                    string capturedMarkerId = npc.RumorTargetMarkerId;
                    string capturedMarkerTitle = foundMarker ? targetMarker.TitleZh : string.Empty;
                    string capturedMarkerTitleEn = foundMarker ? targetMarker.TitleEn : string.Empty;
                    string title = FormatRumorRowTitle(heard, ResolveName(npc.DisplayNameZh, npc.DisplayNameEn));
                    string detail = FormatRumorRowDetail(heard, foundMarker, npc.RumorHintZh,
                        ResolveName(capturedMarkerTitle, capturedMarkerTitleEn), npc.Tile.x, npc.Tile.y);
                    Button btn = SpawnActionRow(
                        "RumorRow_" + npc.Id,
                        rowIndex++,
                        rowHeight,
                        spacing,
                        title,
                        detail,
                        heard ? new Color(0.96f, 0.86f, 0.60f, 1f) : new Color(0.82f, 0.87f, 0.92f, 1f),
                        new Color(0.86f, 0.90f, 0.94f, 1f),
                        RpgUiLocalization.Get(captionKey),
                        canTrack,
                        () => HandleTrackClicked(capturedMarkerId, capturedMarkerTitle, capturedMarkerTitleEn),
                        out Text titleText,
                        out Text detailText);

                    _trackButtons[npc.Id] = btn;
                    _trackCaptionKeys.Add(btn.GetComponentInChildren<Text>(true), captionKey);
                    _rowBindings.Add(new RowBinding(
                        isLore: false,
                        titleText,
                        detailText,
                        heard,
                        npc.DisplayNameZh,
                        npc.DisplayNameEn,
                        npc.RumorHintZh,
                        foundMarker,
                        capturedMarkerTitle,
                        capturedMarkerTitleEn,
                        npc.Tile.x,
                        npc.Tile.y));
                }
            }
            else
            {
                int visibleSpotCount = 0;
                for (int i = 0; i < spots.Count; i++)
                {
                    if (!_undiscoveredOnly || read(spots[i].MakinomKey) != 1)
                    {
                        visibleSpotCount++;
                    }
                }

                float spacing = _isNarrowPortraitLayout ? 20f : 8f;
                float rowHeight = _isNarrowPortraitLayout
                    ? ComputeNarrowPortraitRowHeight(visibleSpotCount, spacing, 256f)
                    : 58f;
                int rowIndex = 0;

                if (livingWorld.TryFindNearestUninspectedStorySpot(playerPos, out RpgStorySpotDef nearestSpot, out float nearestDist))
                {
                    _nearestUndiscoveredId = nearestSpot.Id;
                    _nearestUndiscoveredDistanceTiles = nearestDist;
                    string nearestDir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, nearestSpot.Tile);
                    _nearestUndiscoveredLabelZh = string.Format(RpgUiLocalization.Get("map.rumor.nearest.spot", ZhLocale),
                        nearestDir, Mathf.CeilToInt(nearestDist));
                }
                else
                {
                    _nearestUndiscoveredId = string.Empty;
                    _nearestUndiscoveredDistanceTiles = 0f;
                    _nearestUndiscoveredLabelZh = RpgUiLocalization.Get("map.rumor.nearest.spots_done", ZhLocale);
                }

                for (int i = 0; i < spots.Count; i++)
                {
                    RpgStorySpotDef spot = spots[i];
                    bool inspected = read(spot.MakinomKey) == 1;
                    if (_undiscoveredOnly && inspected)
                    {
                        continue;
                    }

                    string title = FormatLoreRowTitle(inspected, spot.TitleZh);
                    string detail = FormatLoreRowDetail(inspected, spot.DescriptionZh, spot.Tile.x, spot.Tile.y);

                    SpawnInfoRow(
                        "LoreRow_" + spot.Id,
                        rowIndex++,
                        rowHeight,
                        spacing,
                        title,
                        detail,
                        inspected ? new Color(0.16f, 0.22f, 0.18f, 0.90f) : new Color(0.12f, 0.13f, 0.17f, 0.86f),
                        inspected ? new Color(0.96f, 0.86f, 0.60f, 1f) : new Color(0.82f, 0.87f, 0.92f, 1f),
                        out Text titleText,
                        out Text detailText);

                    _rowBindings.Add(new RowBinding(
                        isLore: true,
                        titleText,
                        detailText,
                        inspected,
                        spot.TitleZh,
                        primaryEn: string.Empty,
                        spot.DescriptionZh,
                        hasTarget: false,
                        targetTitleZh: string.Empty,
                        targetTitleEn: string.Empty,
                        spot.Tile.x,
                        spot.Tile.y));
                }
            }
        }

        private void RefreshLocalizedNavigation()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return;

            // Keep navigation and counts scoped to the rows currently on screen.
            // A map handoff can happen before the host refreshes those rows.
            string name = RpgUiLocalization.Language == ZhLocale ? _displayedMapNameZh : _displayedMapNameEn;
            _headerText.text = string.Format(RpgUiLocalization.Get("map.rumor.header"), name);
            _progressText.text = string.Format(RpgUiLocalization.Get("map.rumor.progress"),
                _heardRumorCount, _totalRumorCount, _inspectedStorySpotCount, _totalStorySpotCount);
            _rumorsTabButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.rumor.tab.rumors");
            _loreTabButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.rumor.tab.lore");
            foreach (var caption in _trackCaptionKeys)
                if (caption.Key != null)
                    caption.Key.text = RpgUiLocalization.Get(caption.Value);
            RefreshLocalizedRows();
            RefreshStatusText();
        }

        private void RefreshLocalizedRows()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                RowBinding binding = _rowBindings[i];
                if (binding.IsLore)
                {
                    if (binding.TitleLabel != null)
                    {
                        binding.TitleLabel.text = FormatLoreRowTitle(binding.Discovered, binding.PrimaryZh);
                    }

                    if (binding.DetailLabel != null)
                    {
                        binding.DetailLabel.text = FormatLoreRowDetail(
                            binding.Discovered, binding.SecondaryZh, binding.TileX, binding.TileY);
                    }
                }
                else
                {
                    if (binding.TitleLabel != null)
                    {
                        binding.TitleLabel.text = FormatRumorRowTitle(binding.Discovered, ResolveName(binding.PrimaryZh, binding.PrimaryEn));
                    }

                    if (binding.DetailLabel != null)
                    {
                        binding.DetailLabel.text = FormatRumorRowDetail(
                            binding.Discovered,
                            binding.HasTarget,
                            binding.SecondaryZh,
                            ResolveName(binding.TargetTitleZh, binding.TargetTitleEn),
                            binding.TileX,
                            binding.TileY);
                    }
                }
            }
        }

        private static string FormatRumorRowTitle(bool heard, string npcDisplayName)
        {
            return string.Format(
                RpgUiLocalization.Get(heard ? "map.rumor.row.heard" : "map.rumor.row.unheard"),
                npcDisplayName);
        }

        private static string FormatRumorRowDetail(
            bool heard,
            bool foundMarker,
            string rumorHintZh,
            string targetMarkerTitle,
            int tileX,
            int tileY)
        {
            if (heard)
            {
                return foundMarker
                    ? string.Format(RpgUiLocalization.Get("map.rumor.row.hint_with_target"),
                        rumorHintZh, targetMarkerTitle)
                    : rumorHintZh;
            }

            return string.Format(RpgUiLocalization.Get("map.rumor.row.unheard_detail"), tileX, tileY);
        }

        private static string FormatLoreRowTitle(bool inspected, string spotTitleZh)
        {
            return inspected
                ? string.Format(RpgUiLocalization.Get("map.rumor.row.inspected"), spotTitleZh)
                : RpgUiLocalization.Get("map.rumor.row.uninspected");
        }

        private static string FormatLoreRowDetail(bool inspected, string spotDescriptionZh, int tileX, int tileY)
        {
            return inspected
                ? spotDescriptionZh
                : string.Format(RpgUiLocalization.Get("map.rumor.row.uninspected_detail"), tileX, tileY);
        }

        private static int ResolveNarrowPortraitStatusFontSize()
        {
            return RpgUiLocalization.Language == ZhLocale ? 42 : 30;
        }

        private static string ResolveName(string zh, string en) =>
            RpgUiLocalization.Language == ZhLocale || string.IsNullOrEmpty(en)
                ? zh ?? string.Empty
                : en;

        private void RefreshStatusText()
        {
            if (_statusText == null)
                return;

            if (_isNarrowPortraitLayout)
                SetTextFontSize(_statusText, ResolveNarrowPortraitStatusFontSize());

            if (string.IsNullOrEmpty(_statusKey))
            {
                _statusText.text = string.Empty;
            }
            else if (_statusKey == "map.rumor.tracked")
            {
                _statusText.text = string.Format(RpgUiLocalization.Get(_statusKey), ResolveName(_statusTargetZh, _statusTargetEn));
            }
            else
            {
                _statusText.text = RpgUiLocalization.Get(_statusKey);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshLocalizedNavigation;
            _disposed = true;
            _visible = false;
            ClearRows();
            if (_rumorsTabButton != null)
            {
                _rumorsTabButton.onClick.RemoveAllListeners();
            }

            if (_loreTabButton != null)
            {
                _loreTabButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private bool ValidateTrackingView()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return false;

            if (_displayedMapId == _bootstrapper.Driver.Facade.CurrentMapId &&
                _displayedRestoreRevision == _bootstrapper.SaveRestoreRevision)
                return true;

            // A queued click can target a row from a previous map or save.
            // Rebuild from the authoritative state and require a new click.
            Refresh();
            _statusKey = "map.rumor.stale";
            _statusTargetZh = null;
            _statusTargetEn = null;
            RefreshStatusText();
            return false;
        }

        private void HandleTrackClicked(string markerId, string markerTitleZh, string markerTitleEn)
        {
            if (string.IsNullOrEmpty(markerId) || !ValidateTrackingView())
            {
                return;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            if (facade.Session.Host.Tracker.TrySetTrackedMarker(markerId))
            {
                facade.Session.SyncHud();
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
                _statusKey = "map.rumor.tracked";
                _statusTargetZh = markerTitleZh;
                _statusTargetEn = markerTitleEn;
                RefreshStatusText();
            }
        }

        private void UpdateTabHighlight()
        {
            SetButtonColor(_rumorsTabButton, _activeTab == RpgMapRumorLoreTab.FieldRumors);
            SetButtonColor(_loreTabButton, _activeTab == RpgMapRumorLoreTab.StorySpots);
        }

        private static void SetButtonColor(Button btn, bool active)
        {
            if (btn == null)
            {
                return;
            }

            Color fill = active
                ? new Color(0.24f, 0.36f, 0.48f, 0.96f)
                : new Color(0.14f, 0.16f, 0.21f, 0.86f);
            btn.colors = RpgUiTheme.ButtonTint(fill);
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = Color.white;
                btn.targetGraphic = img;
                RpgUiTheme.ApplyButtonRestingTint(btn);
            }
        }

        private Button SpawnActionRow(
            string name,
            int index,
            float height,
            float spacing,
            string title,
            string detail,
            Color titleColor,
            Color detailColor,
            string buttonLabel,
            bool interactable,
            Action onClick,
            out Text titleText,
            out Text detailText)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            rowGo.GetComponent<Image>().color = interactable
                ? new Color(0.14f, 0.17f, 0.22f, 0.90f)
                : new Color(0.12f, 0.12f, 0.16f, 0.82f);
            rowGo.GetComponent<Image>().raycastTarget = false;

            int titleFontSize = _isNarrowPortraitLayout ? 54 : 18;
            int detailFontSize = _isNarrowPortraitLayout ? 36 : 14;
            // The text column ends before the status button starts, so the
            // button never covers the end of the name or the lead line.
            float textRight = _isNarrowPortraitLayout ? PortraitRowTextRight : 0.78f;
            titleText = CreateText(
                rowGo.transform,
                "Title",
                new Vector2(0.02f, 0.54f), new Vector2(textRight, 0.96f),
                titleFontSize, TextAnchor.MiddleLeft,
                titleColor);
            titleText.fontStyle = FontStyle.Bold;
            titleText.text = title;

            detailText = CreateText(
                rowGo.transform,
                "Detail",
                new Vector2(0.02f, 0.05f), new Vector2(textRight, 0.52f),
                detailFontSize, TextAnchor.MiddleLeft,
                detailColor);
            detailText.text = detail;

            float portraitBtnHeight = Mathf.Clamp(
                NarrowPortraitMinTouchTargetHeight / Mathf.Max(1f, height),
                0.64f,
                0.94f);
            float portraitBtnPadY = (1f - portraitBtnHeight) * 0.5f;
            Vector2 btnAnchorMin = _isNarrowPortraitLayout
                ? new Vector2(PortraitRowButtonLeft, portraitBtnPadY)
                : new Vector2(0.80f, 0.14f);
            Vector2 btnAnchorMax = _isNarrowPortraitLayout
                ? new Vector2(0.975f, 1f - portraitBtnPadY)
                : new Vector2(0.98f, 0.86f);
            int btnFontSize = _isNarrowPortraitLayout ? 42 : 16;

            Button btn = CreateActionButton(
                rowGo.transform,
                "TrackButton",
                btnAnchorMin, btnAnchorMax,
                buttonLabel,
                interactable,
                onClick,
                btnFontSize);

            _spawnedRows.Add(rowGo);
            return btn;
        }

        private void SpawnInfoRow(
            string name,
            int index,
            float height,
            float spacing,
            string title,
            string detail,
            Color background,
            Color titleColor,
            out Text titleText,
            out Text detailText)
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
            rowGo.GetComponent<Image>().raycastTarget = false;

            int titleFontSize = _isNarrowPortraitLayout ? 54 : 18;
            int detailFontSize = _isNarrowPortraitLayout ? 36 : 14;
            titleText = CreateText(
                rowGo.transform,
                "Title",
                new Vector2(0.025f, 0.54f), new Vector2(0.975f, 0.96f),
                titleFontSize, TextAnchor.MiddleLeft,
                titleColor);
            titleText.fontStyle = FontStyle.Bold;
            titleText.text = title;

            detailText = CreateText(
                rowGo.transform,
                "Detail",
                new Vector2(0.025f, 0.05f), new Vector2(0.975f, 0.52f),
                detailFontSize, TextAnchor.MiddleLeft,
                new Color(0.86f, 0.90f, 0.94f, 1f));
            detailText.text = detail;

            _spawnedRows.Add(rowGo);
        }

        private bool CanInvoke(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.gameObject.activeInHierarchy && button.IsInteractable();
        }

        private void ClearRows()
        {
            foreach (Button btn in _trackButtons.Values)
            {
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                }
            }

            _trackButtons.Clear();
            _trackCaptionKeys.Clear();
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

        private static float ComputeNarrowPortraitModalHeight(float viewportAspect)
        {
            float canvasReferenceHeight = 960f / Mathf.Max(0.25f, viewportAspect);
            return Mathf.Round(Mathf.Clamp(
                canvasReferenceHeight * NarrowPortraitModalHeightFraction,
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight));
        }

        private float ComputeNarrowPortraitRowHeight(int rowCount, float spacing, float maxRowHeight)
        {
            float rowsHeightFraction = Mathf.Max(0.1f, _narrowPortraitRowsAnchorMaxY - NarrowPortraitRowsAnchorMinY);
            float containerHeight = _appliedNarrowPortraitModalHeight > 0f
                ? _appliedNarrowPortraitModalHeight * rowsHeightFraction
                : _rowContainerRect.rect.height;
            if (rowCount <= 0 || containerHeight <= 0f)
            {
                return maxRowHeight;
            }

            float available = containerHeight - Mathf.Max(0, rowCount - 1) * spacing;
            return Mathf.Floor(Mathf.Min(maxRowHeight, available / rowCount));
        }

        private static float ResolveCurrentViewportAspect()
        {
            if (Screen.width > 0 && Screen.height > 0)
            {
                return (float)Screen.width / Screen.height;
            }

            return 16f / 9f;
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

        private static void SetTextFontSize(Text text, int fontSize)
        {
            if (text == null)
                return;
            text.fontSize = fontSize;
            text.resizeTextMaxSize = fontSize;
        }

        private static void SetButtonFontSize(Button button, int fontSize)
        {
            if (button == null)
            {
                return;
            }

            Text txt = button.GetComponentInChildren<Text>(true);
            if (txt != null)
            {
                txt.fontSize = fontSize;
                txt.resizeTextMaxSize = fontSize;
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
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Text CreateText(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            int fontSize,
            TextAnchor alignment,
            Color color)
        {
            Text text = RpgUiTheme.CreateLabel(parent, fontSize, Vector2.zero, Vector2.zero, color);
            text.gameObject.name = name;
            var rect = text.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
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
            bool interactable,
            Action onClick,
            int fontSize = 16)
        {
            Color fill = interactable
                ? new Color(0.22f, 0.30f, 0.42f, 0.95f)
                : new Color(0.16f, 0.17f, 0.20f, 0.68f);
            Color ink = interactable ? Color.white : new Color(0.55f, 0.57f, 0.62f, 1f);
            Button btn = RpgUiTheme.CreateButton(
                parent, name, Vector2.zero, Vector2.zero, fontSize,
                out Text labelText, fill, ink);
            var rect = btn.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            labelText.rectTransform.sizeDelta = Vector2.zero;
            labelText.gameObject.name = "Text";
            labelText.text = label;
            RpgCjkText.FollowTextSize(labelText);
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    // Ignore input from hidden tabs, unheard rumors and retired rows.
                    if (CanInvoke(btn))
                        onClick();
                });
            }

            return btn;
        }
    }
}
