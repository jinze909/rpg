using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    public enum RpgMapGazetteerHudTab : byte
    {
        RegionOverview = 0,
        SearchResults = 1
    }

    /// <summary>
    /// Interactive UGUI Cross-Map World Gazetteer &amp; Keyword Search Directory modal panel
    /// bound to RpgMapSceneBootstrapper and RpgMapWorldGazetteerService.
    /// Displays all 4 world-map region cards (EchoWell, RedSaltHarbor, WhitewaterCrossing,
    /// MineCamp) with faction standing, live cache/shortcut/bounty completion, live route
    /// risk &amp; camp-provisioning status (with shortest-time vs. safest-route toggle),
    /// plus cross-region or active-map keyword search with parent CanvasGroup
    /// interactability guards and zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapWorldGazetteerHudPanel : IDisposable
    {
        private readonly struct GazetteerRowBinding
        {
            public readonly Text TitleText;
            public readonly Text DetailText;
            public readonly bool Compact;
            public readonly bool IsOverviewRow;
            public readonly bool HasPrefixTag;
            public readonly string RawTitle;
            public readonly string MapNameEn;
            public readonly string BaseDetail;
            public readonly int AmbientZoneCount;
            public readonly int ConnectedRouteCount;
            public readonly int CampDiscountPercent;

            public GazetteerRowBinding(
                Text titleText,
                Text detailText,
                bool compact,
                bool isOverviewRow,
                bool hasPrefixTag,
                string rawTitle,
                string baseDetail,
                int ambientZoneCount,
                int connectedRouteCount,
                int campDiscountPercent,
                string mapNameEn = null)
            {
                TitleText = titleText;
                DetailText = detailText;
                Compact = compact;
                IsOverviewRow = isOverviewRow;
                HasPrefixTag = hasPrefixTag;
                RawTitle = rawTitle;
                MapNameEn = mapNameEn;
                BaseDetail = baseDetail;
                AmbientZoneCount = ambientZoneCount;
                ConnectedRouteCount = connectedRouteCount;
                CampDiscountPercent = campDiscountPercent;
            }
        }

        private const int DesktopSearchPageSize = 6;
        private const int PhoneSearchPageSize = 8;
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private static readonly Vector2 LegacyOverviewModalSize = new Vector2(760f, 500f);
        private static readonly Vector2 LegacySearchModalSize = new Vector2(760f, 584f);
        private static readonly Vector2 NarrowPortraitModalSize = new Vector2(1220f, 2020f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _statusText;
        private readonly Button _overviewTabButton;
        private readonly Text _overviewTabLabel;
        private readonly Button _searchTabButton;
        private readonly Text _searchTabLabel;
        private readonly Button _submitSearchButton;
        private readonly Text _submitSearchLabel;
        private readonly InputField _keywordInput;
        private readonly RectTransform _keywordInputRect;
        private readonly Text _keywordPlaceholder;
        private readonly Text _keywordValueText;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _rowsRect;
        private readonly Button _toggleScopeButton;
        private readonly Text _toggleScopeLabel;
        private readonly Button _toggleRouteButton;
        private readonly Text _toggleRouteLabel;
        private readonly Button _clearSearchButton;
        private readonly Text _clearSearchLabel;
        private readonly Button _closeButton;
        private readonly Text _closeButtonLabel;
        private readonly GameObject _searchPager;
        private readonly RectTransform _searchPagerRect;
        private readonly Button _previousPageButton;
        private readonly Text _previousPageLabel;
        private readonly Button _nextPageButton;
        private readonly Text _nextPageLabel;
        private readonly Text _pageLabel;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<GazetteerRowBinding> _rowBindings = new List<GazetteerRowBinding>();
        private List<RpgMapRegionGazetteerCard> _lastCards = new List<RpgMapRegionGazetteerCard>();
        private RpgMapGazetteerHudTab _activeTab = RpgMapGazetteerHudTab.RegionOverview;
        private string _displayedMapNameZh = string.Empty;
        private string _displayedMapNameEn = string.Empty;
        private string _searchQuery = string.Empty;
        private bool _filterActiveMapOnly;
        private bool _preferSafestRoute;
        private int _lastSearchHitCount;
        private int _searchPage;
        private int _searchAnchorIndex;
        private int _averageCompletionPercent;
        private int _displayedTotalCaches;
        private int _displayedTotalShortcuts;
        private int _displayedTotalBounties;
        private bool _hasHeaderMetrics;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;
        private EventSystem _openingEventSystem;
        private GameObject _focusBeforeOpen;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapGazetteerHudTab ActiveTab => _activeTab;
        public string SearchQuery => _searchQuery;
        public bool FilterActiveMapOnly => _filterActiveMapOnly;
        public bool PreferSafestRoute => _preferSafestRoute;
        public int DisplayedRowCount => _spawnedRows.Count;
        public int LastSearchHitCount => _lastSearchHitCount;
        private int SearchPageSize => _isNarrowPortraitLayout ? PhoneSearchPageSize : DesktopSearchPageSize;
        private int SearchPageCount => Math.Max(1, 1 + (_lastSearchHitCount - 1) / SearchPageSize);
        public int AverageCompletionPercent => _averageCompletionPercent;
        public IReadOnlyList<RpgMapRegionGazetteerCard> LastCards => _lastCards;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapWorldGazetteerHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            // A parent raycaster only sees Graphics registered to the parent Canvas.
            _rootObject = new GameObject("MapWorldGazetteerHudPanel",
                typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 75;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "GazetteerModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyOverviewModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = (RectTransform)modal.transform;

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 15, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.89f, 0.62f, 1f));

            _overviewTabButton = CreateActionButton(
                modal.transform, "Tab_RegionOverview",
                new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f),
                RpgUiLocalization.Get("map.gazetteer.overview_tab"), _font,
                () =>
                {
                    if (!CanClick(_overviewTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapGazetteerHudTab.RegionOverview;
                    Refresh();
                });
            _overviewTabLabel = _overviewTabButton.GetComponentInChildren<Text>();

            _searchTabButton = CreateActionButton(
                modal.transform, "Tab_SearchResults",
                new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f),
                RpgUiLocalization.Get("map.gazetteer.search_tab"), _font,
                () =>
                {
                    if (!CanClick(_searchTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapGazetteerHudTab.SearchResults;
                    Refresh();
                });
            _searchTabLabel = _searchTabButton.GetComponentInChildren<Text>();

            _keywordInput = CreateKeywordInput(modal.transform, _font, out _keywordPlaceholder, out _keywordValueText);
            _keywordInputRect = _keywordInput.GetComponent<RectTransform>();
            _submitSearchButton = CreateActionButton(
                modal.transform, "SubmitGazetteerSearchButton",
                new Vector2(0.77f, 0.73f), new Vector2(0.96f, 0.79f),
                RpgUiLocalization.Get("map.gazetteer.submit_button"), _font, () =>
                {
                    if (CanClick(_submitSearchButton) && _keywordInput.IsInteractable())
                        TrySearch(_keywordInput.text);
                });
            _submitSearchLabel = _submitSearchButton.GetComponentInChildren<Text>();

            _statusText = CreateText(
                modal.transform,
                "StatusLabel",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.79f),
                _font, 12, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            var rowsGo = new GameObject("GazetteerRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.anchorMin = new Vector2(0.04f, 0.16f);
            rowsRect.anchorMax = new Vector2(0.96f, 0.71f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowsRect = rowsRect;
            _rowContainer = rowsGo.transform;

            var pager = new GameObject("GazetteerSearchPager", typeof(RectTransform));
            pager.transform.SetParent(modal.transform, false);
            var pagerRect = (RectTransform)pager.transform;
            pagerRect.anchorMin = new Vector2(0.04f, 0.143f);
            pagerRect.anchorMax = new Vector2(0.96f, 0.178f);
            pagerRect.offsetMin = pagerRect.offsetMax = Vector2.zero;
            _searchPager = pager;
            _searchPagerRect = pagerRect;
            _previousPageButton = CreateActionButton(pager.transform, "PreviousSearchPage",
                new Vector2(0.16f, 0f), new Vector2(0.39f, 1f), RpgUiLocalization.Get("map.gazetteer.page_previous"), _font,
                () => TurnSearchPage(-1, _previousPageButton));
            _previousPageLabel = _previousPageButton.GetComponentInChildren<Text>();
            _nextPageButton = CreateActionButton(pager.transform, "NextSearchPage",
                new Vector2(0.61f, 0f), new Vector2(0.84f, 1f), RpgUiLocalization.Get("map.gazetteer.page_next"), _font,
                () => TurnSearchPage(1, _nextPageButton));
            _nextPageLabel = _nextPageButton.GetComponentInChildren<Text>();
            _pageLabel = CreateText(pager.transform, "SearchPageLabel",
                new Vector2(0.39f, 0f), new Vector2(0.61f, 1f), _font, 12,
                TextAnchor.MiddleCenter, Color.white);

            _toggleScopeButton = CreateActionButton(
                modal.transform, "ToggleSearchScopeButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.29f, 0.13f),
                RpgUiLocalization.Get("map.gazetteer.scope_button.all"), _font,
                () =>
                {
                    if (!CanClick(_toggleScopeButton))
                    {
                        return;
                    }

                    _filterActiveMapOnly = !_filterActiveMapOnly;
                    _searchPage = _searchAnchorIndex = 0;
                    Refresh();
                });
            _toggleScopeLabel = _toggleScopeButton.GetComponentInChildren<Text>();

            _toggleRouteButton = CreateActionButton(
                modal.transform, "ToggleRoutePreferenceButton",
                new Vector2(0.31f, 0.05f), new Vector2(0.55f, 0.13f),
                RpgUiLocalization.Get("map.gazetteer.route_button.fastest"), _font,
                () =>
                {
                    if (!CanClick(_toggleRouteButton))
                    {
                        return;
                    }

                    TryToggleSafestRoute();
                });
            _toggleRouteLabel = _toggleRouteButton.GetComponentInChildren<Text>();

            _clearSearchButton = CreateActionButton(
                modal.transform, "ClearSearchButton",
                new Vector2(0.57f, 0.05f), new Vector2(0.75f, 0.13f),
                RpgUiLocalization.Get("map.gazetteer.clear_button"), _font,
                () =>
                {
                    if (!CanClick(_clearSearchButton))
                    {
                        return;
                    }

                    _searchQuery = string.Empty;
                    _searchPage = _searchAnchorIndex = 0;
                    _keywordInput.SetTextWithoutNotify(string.Empty);
                    Refresh();
                });
            _clearSearchLabel = _clearSearchButton.GetComponentInChildren<Text>();

            _closeButton = CreateActionButton(
                modal.transform, "CloseGazetteerButton",
                new Vector2(0.77f, 0.05f), new Vector2(0.96f, 0.13f),
                RpgUiLocalization.Get("map.gazetteer.close_button"), _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });
            _closeButtonLabel = _closeButton.GetComponentInChildren<Text>();

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            RefreshNavigationCaptions();
            RpgUiLocalization.Changed += RefreshNavigationCaptions;
        }

        private void RefreshNavigationCaptions()
        {
            if (IsDisposed || _bootstrapper.IsDisposed) return;
            RefreshHeaderCaption();
            SetNavigationCaption(_overviewTabLabel, "map.gazetteer.overview_tab");
            SetNavigationCaption(_searchTabLabel, "map.gazetteer.search_tab");
            SetNavigationCaption(_submitSearchLabel, "map.gazetteer.submit_button");
            SetNavigationCaption(_keywordPlaceholder, "map.gazetteer.search_placeholder");
            SetNavigationCaption(_previousPageLabel, "map.gazetteer.page_previous");
            SetNavigationCaption(_nextPageLabel, "map.gazetteer.page_next");
            SetNavigationCaption(_clearSearchLabel, "map.gazetteer.clear_button");
            SetNavigationCaption(_closeButtonLabel, "map.gazetteer.close_button");
            RefreshScopeAndRouteCaptions();
            RefreshRowCaptions();
            if (_activeTab == RpgMapGazetteerHudTab.SearchResults)
            {
                RefreshSearchPageCaption();
                RefreshSearchStatusCaption();
            }
            else
            {
                RefreshOverviewStatusCaption();
            }
        }

        private void RefreshHeaderCaption()
        {
            if (_headerText == null || !_hasHeaderMetrics)
            {
                return;
            }

            _headerText.text = string.Format(RpgUiLocalization.Get("map.gazetteer.header"),
                _averageCompletionPercent, _displayedTotalCaches, _displayedTotalShortcuts, _displayedTotalBounties);
        }

        private void RefreshRowCaptions()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                GazetteerRowBinding binding = _rowBindings[i];
                if (binding.IsOverviewRow)
                {
                    string title = FormatOverviewRowTitle(binding.HasPrefixTag,
                        ResolveMapName(binding.RawTitle, binding.MapNameEn));
                    string detail = FormatOverviewRowDetail(
                        binding.BaseDetail,
                        binding.AmbientZoneCount,
                        binding.ConnectedRouteCount,
                        binding.CampDiscountPercent);
                    if (binding.Compact)
                    {
                        if (binding.TitleText != null)
                        {
                            binding.TitleText.text = FormatCompactRowText(title, detail);
                        }
                    }
                    else
                    {
                        if (binding.TitleText != null)
                        {
                            binding.TitleText.text = title;
                        }
                        if (binding.DetailText != null)
                        {
                            binding.DetailText.text = detail;
                        }
                    }
                }
                else
                {
                    string title = FormatSearchHitTitle(binding.HasPrefixTag, binding.RawTitle);
                    if (binding.Compact)
                    {
                        if (binding.TitleText != null)
                        {
                            binding.TitleText.text = FormatCompactRowText(title, binding.BaseDetail);
                        }
                    }
                    else if (binding.TitleText != null)
                    {
                        binding.TitleText.text = title;
                    }
                }
            }
        }

        private static string ResolveMapName(string zh, string en) =>
            RpgUiLocalization.Language == RpgUiLocalization.English && !string.IsNullOrEmpty(en) ? en : zh;

        private static string FindMapNameEn(RpgWorldMapId mapId)
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                if (spec.MapId == mapId) return spec.DisplayNameEn;
            }
            return string.Empty;
        }

        private static string FormatOverviewRowTitle(bool isCurrent, string mapDisplayName)
        {
            return (isCurrent ? RpgUiLocalization.Get("map.gazetteer.current_tag") : string.Empty) + mapDisplayName;
        }

        private static string FormatOverviewRowDetail(
            string baseDetail,
            int ambientZoneCount,
            int connectedRouteCount,
            int campDiscountPercent)
        {
            return baseDetail + string.Format(
                RpgUiLocalization.Get("map.gazetteer.card_extras"),
                ambientZoneCount,
                connectedRouteCount,
                campDiscountPercent);
        }

        private static string FormatSearchHitTitle(bool isCompleted, string title)
        {
            return (isCompleted ? RpgUiLocalization.Get("map.gazetteer.completed_tag") : string.Empty) + title;
        }

        private static string FormatCompactRowText(string title, string detail)
        {
            return "<b>" + title + "</b> · " + detail;
        }

        private void RefreshOverviewStatusCaption()
        {
            if (_statusText == null || string.IsNullOrEmpty(_displayedMapNameZh))
            {
                return;
            }

            _statusText.text = string.Format(
                    RpgUiLocalization.Get("map.gazetteer.overview_status"),
                    ResolveMapName(_displayedMapNameZh, _displayedMapNameEn)) +
                RpgUiLocalization.Get("map.gazetteer.separator") +
                RpgUiLocalization.Get(RoutePreferenceCaptionKey);
        }

        private void RefreshSearchPageCaption()
        {
            // Reuse the displayed search state. Language changes must not
            // resubmit the keyword, rebuild rows or move the current page.
            _pageLabel.text = string.Format(RpgUiLocalization.Get("map.gazetteer.page_label"),
                _searchPage + 1, SearchPageCount);
        }

        private void RefreshSearchStatusCaption()
        {
            if (string.IsNullOrWhiteSpace(_searchQuery))
            {
                string scopeKey = _filterActiveMapOnly
                    ? "map.gazetteer.scope.active" : "map.gazetteer.scope.all";
                _statusText.text = string.Format(RpgUiLocalization.Get("map.gazetteer.search_prompt"),
                    RpgUiLocalization.Get(scopeKey));
                return;
            }

            string hitsKey = _filterActiveMapOnly
                ? "map.gazetteer.search_hits.active" : "map.gazetteer.search_hits.all";
            _statusText.text = string.Format(RpgUiLocalization.Get(hitsKey),
                _searchQuery.Trim(), _lastSearchHitCount);
        }

        private void RefreshScopeAndRouteCaptions()
        {
            SetNavigationCaption(_toggleScopeLabel, _filterActiveMapOnly
                ? "map.gazetteer.scope_button.active" : "map.gazetteer.scope_button.all");
            SetNavigationCaption(_toggleRouteLabel, RoutePreferenceCaptionKey);
        }

        private string RoutePreferenceCaptionKey => _preferSafestRoute
            ? "map.gazetteer.route_button.safest" : "map.gazetteer.route_button.fastest";

        private static void SetNavigationCaption(Text label, string key)
        {
            if (label != null) label.text = RpgUiLocalization.Get(key);
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            int previousPageSize = SearchPageSize;
            _isNarrowPortraitLayout = viewportAspect <= NarrowPortraitAspectThreshold;
            if (SearchPageSize != previousPageSize)
            {
                // After a rotation, keep the old first visible hit on screen.
                _searchPage = _searchAnchorIndex / SearchPageSize;
                if (_activeTab == RpgMapGazetteerHudTab.SearchResults && IsVisible && _spawnedRows.Count > 0)
                {
                    Refresh();
                    return;
                }
            }
            ApplyCurrentLayoutGeometry();
            RelayoutSpawnedRows();
        }

        public bool Show(RpgMapGazetteerHudTab? tab = null)
        {
            if (IsDisposed || _bootstrapper.IsDisposed || (tab.HasValue && !IsKnownTab(tab.Value)))
            {
                return false;
            }

            if (tab.HasValue)
            {
                _activeTab = tab.Value;
            }

            var events = EventSystem.current;
            if (!_visible)
            {
                _openingEventSystem = events;
                GameObject selected = events != null ? events.currentSelectedGameObject : null;
                _focusBeforeOpen = IsPanelSelection(selected) ? null : selected;
            }

            _visible = true;
            _rootObject.SetActive(true);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            if (events != null && !events.alreadySelecting)
            {
                GameObject selected = events.currentSelectedGameObject;
                if (!IsPanelSelection(selected) || !IsUsableSelection(selected))
                {
                    Button tabButton = _activeTab == RpgMapGazetteerHudTab.SearchResults
                        ? _searchTabButton : _overviewTabButton;
                    if (CanClick(tabButton))
                        events.SetSelectedGameObject(tabButton.gameObject);
                }
            }
            return true;
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

            _visible = false;
            RestoreOutsideFocus();
            _rootObject.SetActive(false);
            return true;
        }

        private bool IsPanelSelection(GameObject selected) =>
            selected != null && _rootObject != null &&
            selected.transform.IsChildOf(_rootObject.transform);

        private static bool IsUsableSelection(GameObject selected)
        {
            var selectable = selected != null ? selected.GetComponent<Selectable>() : null;
            return selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable();
        }

        private void RestoreOutsideFocus()
        {
            var events = EventSystem.current;
            GameObject previous = _focusBeforeOpen;
            var openingEvents = _openingEventSystem;
            _focusBeforeOpen = null;
            _openingEventSystem = null;
            if (events == null || events.alreadySelecting || !IsPanelSelection(events.currentSelectedGameObject))
                return;

            // Never move focus into a different scene or to a now-disabled launcher.
            events.SetSelectedGameObject(events == openingEvents &&
                !IsPanelSelection(previous) && IsUsableSelection(previous) ? previous : null);
        }

        private static bool IsKnownTab(RpgMapGazetteerHudTab tab)
        {
            return tab == RpgMapGazetteerHudTab.RegionOverview ||
                tab == RpgMapGazetteerHudTab.SearchResults;
        }

        public bool TrySelectTab(RpgMapGazetteerHudTab tab)
        {
            if (!IsKnownTab(tab))
            {
                return false;
            }

            Button btn = tab == RpgMapGazetteerHudTab.RegionOverview
                ? _overviewTabButton
                : _searchTabButton;
            if (!CanClick(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TrySetPreferSafestRoute(bool preferSafestRoute)
        {
            if (!CanClick(_overviewTabButton))
            {
                return false;
            }

            _preferSafestRoute = preferSafestRoute;
            Refresh();
            return true;
        }

        public bool TryToggleSafestRoute()
        {
            return TrySetPreferSafestRoute(!_preferSafestRoute);
        }

        public bool TrySearch(string keywordZh, bool? filterActiveMapOnly = null)
        {
            if (!CanClick(_searchTabButton))
            {
                return false;
            }

            _searchQuery = keywordZh ?? string.Empty;
            _searchPage = _searchAnchorIndex = 0;
            _keywordInput.SetTextWithoutNotify(_searchQuery);
            if (filterActiveMapOnly.HasValue)
            {
                _filterActiveMapOnly = filterActiveMapOnly.Value;
            }

            _activeTab = RpgMapGazetteerHudTab.SearchResults;
            Refresh();
            return true;
        }

        public bool TryClickToggleScope()
        {
            if (!CanClick(_toggleScopeButton))
            {
                return false;
            }

            _toggleScopeButton.onClick.Invoke();
            return true;
        }

        public bool TryClickClearSearch()
        {
            if (!CanClick(_clearSearchButton))
            {
                return false;
            }

            _clearSearchButton.onClick.Invoke();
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

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();
            bool searching = _activeTab == RpgMapGazetteerHudTab.SearchResults;
            _keywordInput.gameObject.SetActive(searching);
            _submitSearchButton.gameObject.SetActive(searching);
            ApplyCurrentLayoutGeometry();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId activeMapId = facade.CurrentMapId;
            IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
            Func<string, int> read = k => (store != null && store.TryGetValue(k, out int v)) ? v : 0;

            List<RpgMapRegionGazetteerCard> cards =
                RpgMapWorldGazetteerService.BuildLiveWorldCards(
                    _bootstrapper, read, preferSafestRoute: _preferSafestRoute);
            _lastCards = cards;
            int sumPct = 0;
            int totalCaches = 0;
            int totalShortcuts = 0;
            int totalBounties = 0;

            for (int i = 0; i < cards.Count; i++)
            {
                sumPct += cards[i].CompletionPercent;
                totalCaches += cards[i].TotalCaches;
                totalShortcuts += cards[i].TotalShortcuts;
                totalBounties += cards[i].TotalBounties;
            }

            _averageCompletionPercent = cards.Count > 0 ? Mathf.RoundToInt((float)sumPct / cards.Count) : 0;
            _displayedTotalCaches = totalCaches;
            _displayedTotalShortcuts = totalShortcuts;
            _displayedTotalBounties = totalBounties;
            _hasHeaderMetrics = true;
            RefreshHeaderCaption();

            RefreshScopeAndRouteCaptions();
            UpdateTabHighlight();

            ResolveRowMetrics(out float rowHeight, out float spacing, out int rowTitleFontSize, out int rowDetailFontSize);

            if (_activeTab == RpgMapGazetteerHudTab.RegionOverview)
            {
                _searchPager.SetActive(false);
                _displayedMapNameZh = facade.Session.Host.Layout.Spec.DisplayNameZh;
                _displayedMapNameEn = facade.Session.Host.Layout.Spec.DisplayNameEn;
                RefreshOverviewStatusCaption();

                for (int i = 0; i < cards.Count; i++)
                {
                    RpgMapRegionGazetteerCard c = cards[i];
                    bool isCurrent = c.MapId == activeMapId;
                    string cardPrefix = RpgMapWorldGazetteerService.FormatCardTitleZh(c.MapDisplayNameZh);
                    string baseDetail = c.FormattedCardZh.StartsWith(cardPrefix, StringComparison.Ordinal)
                        ? c.FormattedCardZh.Substring(cardPrefix.Length).TrimStart('｜')
                        : c.FormattedCardZh;
                    string detail = FormatOverviewRowDetail(
                        baseDetail, c.AmbientZoneCount, c.ConnectedRouteCount, c.CampDiscountPercent);
                    string mapNameEn = FindMapNameEn(c.MapId);
                    string title = FormatOverviewRowTitle(isCurrent, ResolveMapName(c.MapDisplayNameZh, mapNameEn));
                    Color rowColor = isCurrent
                        ? new Color(0.16f, 0.25f, 0.34f, 0.94f)
                        : new Color(0.12f, 0.14f, 0.20f, 0.90f);

                    SpawnInfoRow("GazetteerRegion_" + c.MapId, i, rowHeight, spacing,
                        rowTitleFontSize, rowDetailFontSize, title, detail, rowColor,
                        isCurrent ? new Color(0.98f, 0.88f, 0.58f, 1f) : Color.white,
                        out Text rowTitle, out Text rowDetail);
                    _rowBindings.Add(new GazetteerRowBinding(
                        rowTitle,
                        rowDetail,
                        compact: false,
                        isOverviewRow: true,
                        hasPrefixTag: isCurrent,
                        rawTitle: c.MapDisplayNameZh,
                        baseDetail: baseDetail,
                        ambientZoneCount: c.AmbientZoneCount,
                        connectedRouteCount: c.ConnectedRouteCount,
                        campDiscountPercent: c.CampDiscountPercent,
                        mapNameEn: mapNameEn));
                }
            }
            else
            {
                RpgWorldMapId? scopeFilter = _filterActiveMapOnly ? activeMapId : (RpgWorldMapId?)null;
                List<RpgMapGazetteerSearchHit> hits =
                    RpgMapWorldGazetteerService.SearchGazetteer(_searchQuery, read, scopeFilter);
                _lastSearchHitCount = hits.Count;

                RefreshSearchStatusCaption();

                int pageSize = SearchPageSize;
                int pageCount = SearchPageCount;
                _searchAnchorIndex = Mathf.Clamp(_searchAnchorIndex, 0, Math.Max(0, hits.Count - 1));
                _searchPage = Mathf.Clamp(_searchPage, 0, pageCount - 1);
                _searchPager.SetActive(pageCount > 1);
                RefreshSearchPageCaption();
                _previousPageButton.interactable = _searchPage > 0;
                _nextPageButton.interactable = _searchPage + 1 < pageCount;
                SetButtonColor(_previousPageButton, _previousPageButton.interactable);
                SetButtonColor(_nextPageButton, _nextPageButton.interactable);
                int first = _searchPage * pageSize;
                int shown = Math.Min(hits.Count - first, pageSize);
                for (int i = 0; i < shown; i++)
                {
                    RpgMapGazetteerSearchHit h = hits[first + i];
                    string title = FormatSearchHitTitle(h.IsCompleted, h.TitleZh);
                    string detail = "[" + h.MapDisplayNameZh + "] " + h.DetailZh;
                    Color rowColor = h.IsCompleted
                        ? new Color(0.15f, 0.22f, 0.16f, 0.90f)
                        : new Color(0.12f, 0.14f, 0.19f, 0.88f);
                    bool compact = _isNarrowPortraitLayout;

                    SpawnInfoRow("GazetteerHit_" + i + "_" + h.Id, i, rowHeight, spacing,
                        rowTitleFontSize, rowDetailFontSize, title, detail, rowColor,
                        h.IsCompleted ? new Color(0.80f, 0.94f, 0.80f, 1f) : Color.white,
                        out Text rowTitle, out Text rowDetail,
                        compact: compact);
                    _rowBindings.Add(new GazetteerRowBinding(
                        rowTitle,
                        rowDetail,
                        compact: compact,
                        isOverviewRow: false,
                        hasPrefixTag: h.IsCompleted,
                        rawTitle: h.TitleZh,
                        baseDetail: detail,
                        ambientZoneCount: 0,
                        connectedRouteCount: 0,
                        campDiscountPercent: 0));
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshNavigationCaptions;
            if (IsVisible)
                Hide();
            _disposed = true;
            _visible = false;
            ClearRows();
            if (_overviewTabButton != null)
            {
                _overviewTabButton.onClick.RemoveAllListeners();
            }

            if (_searchTabButton != null)
            {
                _searchTabButton.onClick.RemoveAllListeners();
            }

            if (_submitSearchButton != null)
            {
                _submitSearchButton.onClick.RemoveAllListeners();
            }

            if (_previousPageButton != null)
            {
                _previousPageButton.onClick.RemoveAllListeners();
            }

            if (_nextPageButton != null)
            {
                _nextPageButton.onClick.RemoveAllListeners();
            }

            if (_toggleScopeButton != null)
            {
                _toggleScopeButton.onClick.RemoveAllListeners();
            }

            if (_toggleRouteButton != null)
            {
                _toggleRouteButton.onClick.RemoveAllListeners();
            }

            if (_clearSearchButton != null)
            {
                _clearSearchButton.onClick.RemoveAllListeners();
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private static float ResolveCurrentViewportAspect()
        {
            return Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        }

        private void ApplyCurrentLayoutGeometry()
        {
            bool searching = _activeTab == RpgMapGazetteerHudTab.SearchResults;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = NarrowPortraitModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.905f), new Vector2(0.96f, 0.975f));
                _headerText.fontSize = 32;

                SetAnchors(_overviewTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.845f), new Vector2(0.49f, 0.895f));
                SetAnchors(_searchTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.845f), new Vector2(0.96f, 0.895f));
                SetFontSize(_overviewTabLabel, 32);
                SetFontSize(_searchTabLabel, 32);

                SetAnchors(_keywordInputRect, new Vector2(0.04f, 0.780f), new Vector2(0.73f, 0.835f));
                SetFontSize(_keywordPlaceholder, 28);
                SetFontSize(_keywordValueText, 28);

                SetAnchors(_submitSearchButton.GetComponent<RectTransform>(), new Vector2(0.75f, 0.780f), new Vector2(0.96f, 0.835f));
                SetFontSize(_submitSearchLabel, 30);

                SetAnchors(_statusText.rectTransform,
                    new Vector2(0.04f, searching ? 0.720f : 0.775f),
                    new Vector2(0.96f, searching ? 0.772f : 0.835f));
                _statusText.fontSize = searching ? 30 : 32;

                SetAnchors(_rowsRect,
                    new Vector2(0.04f, searching ? 0.215f : 0.165f),
                    new Vector2(0.96f, searching ? 0.715f : 0.765f));

                SetAnchors(_searchPagerRect, new Vector2(0.04f, 0.160f), new Vector2(0.96f, 0.205f));
                SetFontSize(_previousPageLabel, 32);
                SetFontSize(_nextPageLabel, 32);
                SetFontSize(_pageLabel, 36);

                SetAnchors(_toggleScopeButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.088f), new Vector2(0.49f, 0.142f));
                SetAnchors(_toggleRouteButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.088f), new Vector2(0.96f, 0.142f));
                SetAnchors(_clearSearchButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.022f), new Vector2(0.49f, 0.076f));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.022f), new Vector2(0.96f, 0.076f));
                SetFontSize(_toggleScopeLabel, 28);
                SetFontSize(_toggleRouteLabel, 28);
                SetFontSize(_clearSearchLabel, 28);
                SetFontSize(_closeButtonLabel, 28);
            }
            else
            {
                _modalRect.sizeDelta = searching ? LegacySearchModalSize : LegacyOverviewModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                _headerText.fontSize = 15;

                SetAnchors(_overviewTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f));
                SetAnchors(_searchTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f));
                SetFontSize(_overviewTabLabel, 12);
                SetFontSize(_searchTabLabel, 12);

                SetAnchors(_keywordInputRect, new Vector2(0.04f, 0.73f), new Vector2(0.75f, 0.79f));
                SetFontSize(_keywordPlaceholder, 14);
                SetFontSize(_keywordValueText, 14);

                SetAnchors(_submitSearchButton.GetComponent<RectTransform>(), new Vector2(0.77f, 0.73f), new Vector2(0.96f, 0.79f));
                SetFontSize(_submitSearchLabel, 12);

                SetAnchors(_statusText.rectTransform,
                    new Vector2(0.04f, searching ? 0.67f : 0.72f),
                    new Vector2(0.96f, searching ? 0.72f : 0.79f));
                _statusText.fontSize = 12;

                SetAnchors(_rowsRect,
                    new Vector2(0.04f, searching ? 0.185f : 0.16f),
                    new Vector2(0.96f, searching ? 0.66f : 0.71f));

                SetAnchors(_searchPagerRect, new Vector2(0.04f, 0.143f), new Vector2(0.96f, 0.178f));
                SetFontSize(_previousPageLabel, 12);
                SetFontSize(_nextPageLabel, 12);
                SetFontSize(_pageLabel, 12);

                SetAnchors(_toggleScopeButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.05f), new Vector2(0.29f, 0.13f));
                SetAnchors(_toggleRouteButton.GetComponent<RectTransform>(), new Vector2(0.31f, 0.05f), new Vector2(0.55f, 0.13f));
                SetAnchors(_clearSearchButton.GetComponent<RectTransform>(), new Vector2(0.57f, 0.05f), new Vector2(0.75f, 0.13f));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.77f, 0.05f), new Vector2(0.96f, 0.13f));
                SetFontSize(_toggleScopeLabel, 12);
                SetFontSize(_toggleRouteLabel, 12);
                SetFontSize(_clearSearchLabel, 12);
                SetFontSize(_closeButtonLabel, 12);
            }
        }

        private void ResolveRowMetrics(
            out float rowHeight, out float spacing, out int titleFontSize, out int detailFontSize)
        {
            if (_activeTab == RpgMapGazetteerHudTab.RegionOverview)
            {
                if (_isNarrowPortraitLayout)
                {
                    rowHeight = 270f;
                    spacing = 24f;
                    titleFontSize = 36;
                    detailFontSize = 32;
                }
                else
                {
                    rowHeight = 64f;
                    spacing = 4f;
                    titleFontSize = 18;
                    detailFontSize = 12;
                }
            }
            else
            {
                if (_isNarrowPortraitLayout)
                {
                    // Eight rows use the same safe band, with room for a
                    // two-line result and 10px nominal type at 320px wide.
                    rowHeight = 120f;
                    spacing = 7f;
                    titleFontSize = 40;
                    detailFontSize = 40;
                }
                else
                {
                    // Six two-line cards fit inside the desktop search band.
                    rowHeight = 44f;
                    spacing = 2f;
                    titleFontSize = 14;
                    detailFontSize = 12;
                }
            }
        }

        // Overview rows are often created in desktop mode before the GameView
        // is resized; both paths must leave room for the same two text lines.
        private float OverviewDetailBottomAnchor => _isNarrowPortraitLayout ? 0.025f : 0.04f;

        private void RelayoutSpawnedRows()
        {
            if (_spawnedRows.Count == 0)
            {
                return;
            }

            ResolveRowMetrics(out float rowHeight, out float spacing, out int titleFontSize, out int detailFontSize);
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row == null)
                {
                    continue;
                }

                var rect = row.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchoredPosition = new Vector2(0f, -(i * (rowHeight + spacing)));
                    rect.sizeDelta = new Vector2(0f, rowHeight);
                }

                foreach (Text label in row.GetComponentsInChildren<Text>(true))
                {
                    bool isDetail = label.gameObject.name == "Detail";
                    label.fontSize = isDetail ? detailFontSize : titleFontSize;
                    if (isDetail)
                    {
                        var detailRect = label.rectTransform;
                        detailRect.anchorMin = new Vector2(detailRect.anchorMin.x, OverviewDetailBottomAnchor);
                    }
                }
            }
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

        private static void SetFontSize(Text label, int fontSize)
        {
            if (label != null)
            {
                label.fontSize = fontSize;
            }
        }

        private void TurnSearchPage(int delta, Button button)
        {
            if (_activeTab != RpgMapGazetteerHudTab.SearchResults || !CanClick(button))
                return;
            _searchPage += delta;
            _searchAnchorIndex = _searchPage * SearchPageSize;
            Refresh();
        }

        private bool CanClick(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private void UpdateTabHighlight()
        {
            SetButtonColor(_overviewTabButton, _activeTab == RpgMapGazetteerHudTab.RegionOverview);
            SetButtonColor(_searchTabButton, _activeTab == RpgMapGazetteerHudTab.SearchResults);
        }

        private static void UpdateButtonLabel(Button btn, string label)
        {
            if (btn == null)
            {
                return;
            }

            Text txt = btn.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.text = label;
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
            int titleFontSize,
            int detailFontSize,
            string title,
            string detail,
            Color background,
            Color titleColor,
            out Text titleTextOut,
            out Text detailTextOut,
            bool compact = false)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            var rowImage = rowGo.GetComponent<Image>();
            rowImage.color = background;
            rowImage.raycastTarget = false;

            if (compact)
            {
                Text text = CreateText(
                    rowGo.transform,
                    "Label",
                    new Vector2(0.02f, 0.04f), new Vector2(0.98f, 0.96f),
                    _font, titleFontSize, TextAnchor.MiddleLeft,
                    titleColor);
                text.supportRichText = true;
                text.text = FormatCompactRowText(title, detail);
                titleTextOut = text;
                detailTextOut = null;
            }
            else
            {
                bool isDesktopSearch = _activeTab == RpgMapGazetteerHudTab.SearchResults && !_isNarrowPortraitLayout;
                float titleBottom = isDesktopSearch ? 0.49f : 0.54f;
                float titleTop = isDesktopSearch ? 0.99f : 0.96f;
                float detailTop = isDesktopSearch ? 0.48f : 0.50f;

                Text titleText = CreateText(
                    rowGo.transform,
                    "Label",
                    new Vector2(0.02f, titleBottom), new Vector2(0.98f, titleTop),
                    _font, titleFontSize, TextAnchor.MiddleLeft,
                    titleColor);
                titleText.fontStyle = FontStyle.Bold;
                titleText.text = title;

                Text detailText = CreateText(
                    rowGo.transform,
                    "Detail",
                    new Vector2(0.02f, OverviewDetailBottomAnchor), new Vector2(0.98f, detailTop),
                    _font, detailFontSize, TextAnchor.MiddleLeft,
                    new Color(0.84f, 0.89f, 0.94f, 1f));
                detailText.text = detail;
                titleTextOut = titleText;
                detailTextOut = detailText;
            }

            _spawnedRows.Add(rowGo);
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

        private static InputField CreateKeywordInput(
            Transform parent,
            Font font,
            out Text placeholder,
            out Text value)
        {
            var box = CreateBox(parent, "GazetteerKeywordInput",
                new Vector2(0.04f, 0.73f), new Vector2(0.75f, 0.79f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.17f, 0.22f, 0.30f, 0.96f));
            var input = box.AddComponent<InputField>();
            input.targetGraphic = box.GetComponent<Image>();
            placeholder = CreateText(box.transform, "KeywordPlaceholder",
                new Vector2(0.025f, 0f), new Vector2(0.975f, 1f),
                font, 14, TextAnchor.MiddleLeft, new Color(0.72f, 0.79f, 0.86f));
            placeholder.text = RpgUiLocalization.Get("map.gazetteer.search_placeholder");
            placeholder.raycastTarget = false;
            value = CreateText(box.transform, "KeywordText",
                new Vector2(0.025f, 0f), new Vector2(0.975f, 1f),
                font, 14, TextAnchor.MiddleLeft, Color.white);
            value.raycastTarget = false;
            input.textComponent = value;
            input.placeholder = placeholder;
            input.characterLimit = 48;
            input.lineType = InputField.LineType.SingleLine;
            return input;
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
            // Keep every Gazetteer label on the same shared UGUI factory as
            // the Atlas and story panels, while preserving its fixed-size type.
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
