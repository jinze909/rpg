using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgMapGazetteerHudTab : byte
    {
        RegionOverview = 0,
        SearchResults = 1
    }

    /// <summary>
    /// Interactive UGUI Cross-Map World Gazetteer &amp; Keyword Search Directory modal panel
    /// bound to RpgMapSceneBootstrapper and RpgMapWorldGazetteerService.
    /// Displays all 4 world-map region cards (Soundwell, RedSaltHarbor, WhitewaterCrossing,
    /// MineCamp) with faction standing, live cache/shortcut/bounty completion, live route
    /// risk &amp; camp-provisioning status (with shortest-time vs. safest-route toggle),
    /// plus cross-region or active-map keyword search with parent CanvasGroup
    /// interactability guards and zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapWorldGazetteerHudPanel : IDisposable
    {
        private const int MaxDisplayedSearchRows = 12;

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _statusText;
        private readonly Button _overviewTabButton;
        private readonly Button _searchTabButton;
        private readonly Button _submitSearchButton;
        private readonly InputField _keywordInput;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _rowsRect;
        private readonly Button _toggleScopeButton;
        private readonly Button _toggleRouteButton;
        private readonly Button _clearSearchButton;
        private readonly Button _closeButton;
        private readonly GameObject _searchPager;
        private readonly Button _previousPageButton;
        private readonly Button _nextPageButton;
        private readonly Text _pageLabel;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private List<RpgMapRegionGazetteerCard> _lastCards = new List<RpgMapRegionGazetteerCard>();
        private RpgMapGazetteerHudTab _activeTab = RpgMapGazetteerHudTab.RegionOverview;
        private string _searchQuery = string.Empty;
        private bool _filterActiveMapOnly;
        private bool _preferSafestRoute;
        private int _lastSearchHitCount;
        private int _searchPage;
        private int _averageCompletionPercent;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public RpgMapGazetteerHudTab ActiveTab => _activeTab;
        public string SearchQuery => _searchQuery;
        public bool FilterActiveMapOnly => _filterActiveMapOnly;
        public bool PreferSafestRoute => _preferSafestRoute;
        public int DisplayedRowCount => _spawnedRows.Count;
        public int LastSearchHitCount => _lastSearchHitCount;
        public int AverageCompletionPercent => _averageCompletionPercent;
        public IReadOnlyList<RpgMapRegionGazetteerCard> LastCards => _lastCards;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapWorldGazetteerHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = ResolveUiFont();

            _rootObject = new GameObject("MapWorldGazetteerHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 75;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            SoundwellUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "GazetteerModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(760f, 500f),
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
                "四境总览（4）", _font,
                () =>
                {
                    if (!CanClick(_overviewTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapGazetteerHudTab.RegionOverview;
                    Refresh();
                });

            _searchTabButton = CreateActionButton(
                modal.transform, "Tab_SearchResults",
                new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f),
                "风物关键词检索", _font,
                () =>
                {
                    if (!CanClick(_searchTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapGazetteerHudTab.SearchResults;
                    Refresh();
                });

            _keywordInput = CreateKeywordInput(modal.transform, _font);
            _submitSearchButton = CreateActionButton(
                modal.transform, "SubmitGazetteerSearchButton",
                new Vector2(0.77f, 0.73f), new Vector2(0.96f, 0.79f),
                "检索", _font, () =>
                {
                    if (CanClick(_submitSearchButton) && _keywordInput.IsInteractable())
                        TrySearch(_keywordInput.text);
                });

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
            _previousPageButton = CreateActionButton(pager.transform, "PreviousSearchPage",
                new Vector2(0.16f, 0f), new Vector2(0.39f, 1f), "上一页", _font,
                () => TurnSearchPage(-1, _previousPageButton));
            _nextPageButton = CreateActionButton(pager.transform, "NextSearchPage",
                new Vector2(0.61f, 0f), new Vector2(0.84f, 1f), "下一页", _font,
                () => TurnSearchPage(1, _nextPageButton));
            _pageLabel = CreateText(pager.transform, "SearchPageLabel",
                new Vector2(0.39f, 0f), new Vector2(0.61f, 1f), _font, 12,
                TextAnchor.MiddleCenter, Color.white);

            _toggleScopeButton = CreateActionButton(
                modal.transform, "ToggleSearchScopeButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.29f, 0.13f),
                "检索范围：四境全图", _font,
                () =>
                {
                    if (!CanClick(_toggleScopeButton))
                    {
                        return;
                    }

                    _filterActiveMapOnly = !_filterActiveMapOnly;
                    _searchPage = 0;
                    Refresh();
                });

            _toggleRouteButton = CreateActionButton(
                modal.transform, "ToggleRoutePreferenceButton",
                new Vector2(0.31f, 0.05f), new Vector2(0.55f, 0.13f),
                "路径：最短耗时", _font,
                () =>
                {
                    if (!CanClick(_toggleRouteButton))
                    {
                        return;
                    }

                    TryToggleSafestRoute();
                });

            _clearSearchButton = CreateActionButton(
                modal.transform, "ClearSearchButton",
                new Vector2(0.57f, 0.05f), new Vector2(0.75f, 0.13f),
                "清空关键词", _font,
                () =>
                {
                    if (!CanClick(_clearSearchButton))
                    {
                        return;
                    }

                    _searchQuery = string.Empty;
                    _searchPage = 0;
                    _keywordInput.SetTextWithoutNotify(string.Empty);
                    Refresh();
                });

            _closeButton = CreateActionButton(
                modal.transform, "CloseGazetteerButton",
                new Vector2(0.77f, 0.05f), new Vector2(0.96f, 0.13f),
                "关闭总录", _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });

            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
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
            _searchPage = 0;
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
            _modalRect.sizeDelta = new Vector2(760f, searching ? 552f : 500f);
            RectTransform status = _statusText.rectTransform;
            status.anchorMin = new Vector2(0.04f, searching ? 0.67f : 0.72f);
            status.anchorMax = new Vector2(0.96f, searching ? 0.72f : 0.79f);
            _rowsRect.anchorMax = new Vector2(0.96f, searching ? 0.66f : 0.71f);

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
            _headerText.text = "【四境风物总录】四境均完成度 " + _averageCompletionPercent +
                               "%｜补给箱 " + totalCaches + " · 捷径 " + totalShortcuts + " · 悬赏 " + totalBounties;

            UpdateButtonLabel(_toggleScopeButton, _filterActiveMapOnly ? "检索范围：仅本境" : "检索范围：四境全图");
            UpdateButtonLabel(_toggleRouteButton, _preferSafestRoute ? "路径：避险优先" : "路径：最短耗时");
            UpdateTabHighlight();

            if (_activeTab == RpgMapGazetteerHudTab.RegionOverview)
            {
                _searchPager.SetActive(false);
                _statusText.text = "当前所在：" + facade.Session.Host.Layout.Spec.DisplayNameZh +
                                   "｜共收录 4 处 world-map 巨幅区域" +
                                   (_preferSafestRoute ? "｜路径：避险优先" : "｜路径：最短耗时");
                const float rowHeight = 56f;
                const float spacing = 8f;

                for (int i = 0; i < cards.Count; i++)
                {
                    RpgMapRegionGazetteerCard c = cards[i];
                    bool isCurrent = c.MapId == activeMapId;
                    string prefix = isCurrent ? "[当前] " : string.Empty;
                    string line = prefix + c.FormattedCardZh +
                                  "\n环境微事件 " + c.AmbientZoneCount + " 处｜连通区域 " + c.ConnectedRouteCount +
                                  " 处｜营地折扣 -" + c.CampDiscountPercent + "%";
                    Color rowColor = isCurrent
                        ? new Color(0.16f, 0.25f, 0.34f, 0.94f)
                        : new Color(0.12f, 0.14f, 0.20f, 0.90f);

                    SpawnInfoRow("GazetteerRegion_" + c.MapId, i, rowHeight, spacing, line, rowColor);
                }
            }
            else
            {
                RpgWorldMapId? scopeFilter = _filterActiveMapOnly ? activeMapId : (RpgWorldMapId?)null;
                List<RpgMapGazetteerSearchHit> hits =
                    RpgMapWorldGazetteerService.SearchGazetteer(_searchQuery, read, scopeFilter);
                _lastSearchHitCount = hits.Count;

                if (string.IsNullOrWhiteSpace(_searchQuery))
                {
                    _statusText.text = "输入关键词（如补给箱、捷径、悬赏名）即可在" +
                                       (_filterActiveMapOnly ? "本境" : "四境全图") + "内检索。";
                }
                else
                {
                    _statusText.text = "关键词「" + _searchQuery.Trim() + "」命中 " + hits.Count + " 项" +
                                       (_filterActiveMapOnly ? "（仅本境）" : "（四境全图）");
                }

                const float rowHeight = 20f;
                const float spacing = 2f;
                int pageCount = Math.Max(1, 1 + (hits.Count - 1) / MaxDisplayedSearchRows);
                _searchPage = Mathf.Clamp(_searchPage, 0, pageCount - 1);
                _searchPager.SetActive(pageCount > 1);
                _pageLabel.text = "第 " + (_searchPage + 1) + " / " + pageCount + " 页";
                _previousPageButton.interactable = _searchPage > 0;
                _nextPageButton.interactable = _searchPage + 1 < pageCount;
                SetButtonColor(_previousPageButton, _previousPageButton.interactable);
                SetButtonColor(_nextPageButton, _nextPageButton.interactable);
                int first = _searchPage * MaxDisplayedSearchRows;
                int shown = Math.Min(hits.Count - first, MaxDisplayedSearchRows);
                for (int i = 0; i < shown; i++)
                {
                    RpgMapGazetteerSearchHit h = hits[first + i];
                    string state = h.IsCompleted ? "[已完成] " : string.Empty;
                    string line = state + "[" + h.MapDisplayNameZh + "] " + h.TitleZh + "｜" + h.DetailZh;
                    Color rowColor = h.IsCompleted
                        ? new Color(0.15f, 0.22f, 0.16f, 0.90f)
                        : new Color(0.12f, 0.14f, 0.19f, 0.88f);

                    SpawnInfoRow("GazetteerHit_" + i + "_" + h.Id, i, rowHeight, spacing, line, rowColor);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _visible = false;
            ClearRows();
            DestroySafe(_rootObject);
        }

        private void TurnSearchPage(int delta, Button button)
        {
            if (_activeTab != RpgMapGazetteerHudTab.SearchResults || !CanClick(button))
                return;
            _searchPage += delta;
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
                new Vector2(0.02f, 0.04f), new Vector2(0.98f, 0.96f),
                _font, 11, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            _spawnedRows.Add(rowGo);
        }

        private void ClearRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row != null)
                {
                    row.SetActive(false);
                    DestroySafe(row);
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

        private static InputField CreateKeywordInput(Transform parent, Font font)
        {
            var box = CreateBox(parent, "GazetteerKeywordInput",
                new Vector2(0.04f, 0.73f), new Vector2(0.75f, 0.79f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.17f, 0.22f, 0.30f, 0.96f));
            var input = box.AddComponent<InputField>();
            input.targetGraphic = box.GetComponent<Image>();
            Text placeholder = CreateText(box.transform, "KeywordPlaceholder",
                new Vector2(0.025f, 0f), new Vector2(0.975f, 1f),
                font, 14, TextAnchor.MiddleLeft, new Color(0.72f, 0.79f, 0.86f));
            placeholder.text = "输入关键词，如补给箱或地名";
            placeholder.raycastTarget = false;
            Text value = CreateText(box.transform, "KeywordText",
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
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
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

        private static Font ResolveUiFont()
        {
            Font font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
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
