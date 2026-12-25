using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgMapCacheShortcutTab : byte
    {
        HiddenCaches = 0,
        Shortcuts = 1
    }

    /// <summary>
    /// Interactive UGUI Hidden Caches &amp; Unlockable Shortcuts tracker panel bound to
    /// RpgMapSceneBootstrapper. Lists all or remaining incomplete hidden supply
    /// caches and unlockable shortcuts on the active world-map map with looted/unlocked state,
    /// controller-backed progress summary, remaining Salt-Silver value, nearest incomplete
    /// target guidance, and live 8-direction Chinese compass bearing and distance from the player.
    /// </summary>
    public sealed class RpgMapCacheAndShortcutHudPanel : IDisposable
    {
        // Authored cache/shortcut titles and the Chinese nearest-incomplete tracking model stay Chinese. Heading, status bar, navigation controls, and row framing use the current locale.
        private const string ZhLocale = RpgUiLocalization.Chinese;
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        // A stacked caption loses its rendered line box at the shorter end of portrait.
        private const float MinStackedTabModalHeight = 2400f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.025f;
        private const float NarrowPortraitTabAnchorMaxY = 0.900f;
        private const float NarrowPortraitDefaultButtonHeightFraction = 0.055f;
        private const float NarrowPortraitSummaryHeightFraction = 0.063f;
        private const float NarrowPortraitSectionGapFraction = 0.008f;
        // 180 logical units at 1280x720 Expand = 45.0 px on 320x568 / 320x800 (>= 44 px touch target).
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private static readonly Vector2 LegacyModalSize = new Vector2(740f, 490f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly Text _summaryText;
        private readonly Text _emptyStateText;
        private readonly Button _cachesTabButton;
        private readonly Text _cachesTabText;
        private readonly Button _shortcutsTabButton;
        private readonly Text _shortcutsTabText;
        private readonly Text _cachesTabCount;
        private readonly Text _shortcutsTabCount;
        private readonly Button _incompleteFilterButton;
        private readonly Text _incompleteFilterText;
        private readonly Font _font;
        private readonly struct RowBinding
        {
            public readonly Text Label;
            public readonly bool IsCache;
            public readonly bool Completed;
            public readonly string TitleZh;
            public readonly int SaltSilverReward;
            public readonly string DirectionZh;
            public readonly int DistanceTiles;
            public readonly int TileX;
            public readonly int TileY;
            public readonly string UnlockedToastZh;

            public RowBinding(
                Text label,
                bool isCache,
                bool completed,
                string titleZh,
                int saltSilverReward,
                string directionZh,
                int distanceTiles,
                int tileX,
                int tileY,
                string unlockedToastZh)
            {
                Label = label;
                IsCache = isCache;
                Completed = completed;
                TitleZh = titleZh;
                SaltSilverReward = saltSilverReward;
                DirectionZh = directionZh;
                DistanceTiles = distanceTiles;
                TileX = tileX;
                TileY = tileY;
                UnlockedToastZh = unlockedToastZh;
            }
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<RowBinding> _rowBindings = new List<RowBinding>();
        private RpgMapCacheShortcutTab _activeTab = RpgMapCacheShortcutTab.HiddenCaches;
        private RpgMapCacheShortcutProgressSummary _lastProgressSummary;
        private bool _incompleteOnly;
        private int _lootedCacheCount;
        private int _unlockedShortcutCount;
        private int _remainingCacheSaltSilver;
        private string _nearestIncompleteId = string.Empty;
        private float _nearestIncompleteDistanceTiles;
        private string _nearestIncompleteLabelZh = string.Empty;
        private string _displayedMapNameZh = string.Empty;
        private int _displayedTotalCacheCount;
        private int _displayedTotalShortcutCount;
        private int _displayedPlayerTileX;
        private int _displayedPlayerTileY;
        private int _displayedClampsOwned;
        private bool _hasDisplayedStatus;
        private string _fullHeaderText = string.Empty;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapCacheShortcutTab ActiveTab => _activeTab;
        public RpgMapCacheShortcutProgressSummary LastProgressSummary => _lastProgressSummary;
        public string ProgressSummaryText => _lastProgressSummary.SummaryZh;
        public bool IncompleteOnly => _incompleteOnly;
        public int DisplayedRowCount => _spawnedRows.Count;
        public int LootedCacheCount => _lootedCacheCount;
        public int UnlockedShortcutCount => _unlockedShortcutCount;
        public int RemainingCacheSaltSilver => _remainingCacheSaltSilver;
        public string NearestIncompleteId => _nearestIncompleteId;
        public float NearestIncompleteDistanceTiles => _nearestIncompleteDistanceTiles;
        public string NearestIncompleteLabelZh => _nearestIncompleteLabelZh;
        public string HeaderText => _fullHeaderText;
        public string SummaryText => _summaryText != null ? _summaryText.text : string.Empty;

        public RpgMapCacheAndShortcutHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapCacheAndShortcutHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 70;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "CacheShortcutModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 15, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.88f, 0.60f, 1f));

            _cachesTabButton = CreateActionButton(
                modal.transform, "Tab_HiddenCaches",
                new Vector2(0.04f, 0.80f), new Vector2(0.34f, 0.88f),
                RpgUiLocalization.Get("map.cache.tab.caches"), _font,
                () =>
                {
                    if (!CanClick(_cachesTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapCacheShortcutTab.HiddenCaches;
                    Refresh();
                });
            _cachesTabText = _cachesTabButton.GetComponentInChildren<Text>();

            _shortcutsTabButton = CreateActionButton(
                modal.transform, "Tab_Shortcuts",
                new Vector2(0.35f, 0.80f), new Vector2(0.65f, 0.88f),
                RpgUiLocalization.Get("map.cache.tab.shortcuts"), _font,
                () =>
                {
                    if (!CanClick(_shortcutsTabButton))
                    {
                        return;
                    }

                    _activeTab = RpgMapCacheShortcutTab.Shortcuts;
                    Refresh();
                });
            _shortcutsTabText = _shortcutsTabButton.GetComponentInChildren<Text>();
            _cachesTabCount = CreateTabCount(_cachesTabButton.transform, _font);
            _shortcutsTabCount = CreateTabCount(_shortcutsTabButton.transform, _font);

            _incompleteFilterButton = CreateActionButton(
                modal.transform, "IncompleteFilter",
                new Vector2(0.66f, 0.80f), new Vector2(0.96f, 0.88f),
                RpgUiLocalization.Get("map.cache.filter.incomplete"), _font,
                () =>
                {
                    if (CanClick(_incompleteFilterButton))
                        TrySetIncompleteOnly(!_incompleteOnly);
                });
            _incompleteFilterText = _incompleteFilterButton.GetComponentInChildren<Text>();
            _incompleteFilterText.raycastTarget = false;

            _summaryText = CreateText(
                modal.transform,
                "SummaryLabel",
                new Vector2(0.04f, 0.71f), new Vector2(0.96f, 0.79f),
                _font, 12, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            var rowsGo = new GameObject("CacheShortcutRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.04f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.69f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _emptyStateText = CreateText(
                modal.transform, "EmptyStateLabel",
                new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.66f),
                _font, 16, TextAnchor.MiddleCenter,
                new Color(0.84f, 0.92f, 0.96f, 1f));
            _emptyStateText.raycastTarget = false;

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
            bool changed = nextNarrow != _isNarrowPortraitLayout;
            Vector2 previousModalSize = _modalRect.sizeDelta;
            _isNarrowPortraitLayout = nextNarrow;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = ResolveNarrowPortraitModalSize(viewportAspect);
                ResolveNarrowPortraitVerticalAnchors(
                    _modalRect.sizeDelta.y,
                    out float tabMinY,
                    out float filterMinY,
                    out float filterMaxY,
                    out float summaryMinY,
                    out float summaryMaxY,
                    out float rowsMaxY);

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.905f), new Vector2(0.96f, 0.975f));
                _headerText.fontSize = 44;

                SetAnchors(_cachesTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, tabMinY), new Vector2(0.49f, NarrowPortraitTabAnchorMaxY));
                SetAnchors(_shortcutsTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, tabMinY), new Vector2(0.96f, NarrowPortraitTabAnchorMaxY));
                SetAnchors(_incompleteFilterButton.GetComponent<RectTransform>(), new Vector2(0.04f, filterMinY), new Vector2(0.96f, filterMaxY));
                bool inlineTabCounts = _modalRect.sizeDelta.y < MinStackedTabModalHeight;
                ApplyTabCaptionLayout(_cachesTabText, _cachesTabCount, true, inlineTabCounts);
                ApplyTabCaptionLayout(_shortcutsTabText, _shortcutsTabCount, true, inlineTabCounts);
                if (_incompleteFilterText != null)
                {
                    _incompleteFilterText.fontSize = 40;
                }

                SetAnchors(_summaryText.rectTransform, new Vector2(0.04f, summaryMinY), new Vector2(0.96f, summaryMaxY));
                _summaryText.fontSize = 38;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, rowsMaxY));

                SetAnchors(_emptyStateText.rectTransform, new Vector2(0.06f, 0.30f), new Vector2(0.94f, 0.46f));
                _emptyStateText.fontSize = 40;
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                _headerText.fontSize = 15;

                SetAnchors(_cachesTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.80f), new Vector2(0.34f, 0.88f));
                SetAnchors(_shortcutsTabButton.GetComponent<RectTransform>(), new Vector2(0.35f, 0.80f), new Vector2(0.65f, 0.88f));
                SetAnchors(_incompleteFilterButton.GetComponent<RectTransform>(), new Vector2(0.66f, 0.80f), new Vector2(0.96f, 0.88f));
                ApplyTabCaptionLayout(_cachesTabText, _cachesTabCount, false);
                ApplyTabCaptionLayout(_shortcutsTabText, _shortcutsTabCount, false);
                if (_incompleteFilterText != null)
                {
                    _incompleteFilterText.fontSize = 16;
                }

                SetAnchors(_summaryText.rectTransform, new Vector2(0.04f, 0.71f), new Vector2(0.96f, 0.79f));
                _summaryText.fontSize = 12;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.69f));

                SetAnchors(_emptyStateText.rectTransform, new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.66f));
                _emptyStateText.fontSize = 16;
            }

            bool modalSizeChanged = _modalRect.sizeDelta != previousModalSize;
            if ((changed || modalSizeChanged) && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        public bool Show(RpgMapCacheShortcutTab? tab = null)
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

        private static bool IsKnownTab(RpgMapCacheShortcutTab tab)
        {
            return tab == RpgMapCacheShortcutTab.HiddenCaches ||
                tab == RpgMapCacheShortcutTab.Shortcuts;
        }

        public bool TrySelectTab(RpgMapCacheShortcutTab tab)
        {
            if (!IsKnownTab(tab))
            {
                return false;
            }

            Button btn = tab == RpgMapCacheShortcutTab.HiddenCaches
                ? _cachesTabButton
                : _shortcutsTabButton;
            if (!CanClick(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TrySetIncompleteOnly(bool incompleteOnly)
        {
            if (!CanClick(_incompleteFilterButton))
            {
                return false;
            }

            _incompleteOnly = incompleteOnly;
            Refresh();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();
            _emptyStateText.gameObject.SetActive(false);

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            string mapNameZh = facade.Session.Host.Layout.Spec.DisplayNameZh;
            Vector2 playerPos = facade.Session.Host.PlayerPosition;
            RpgMapCachesAndShortcutsController cacheCtrl = facade.ActivityDirector.CachesAndShortcuts;

            IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
            IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);

            _lastProgressSummary = cacheCtrl.BuildProgressSummary();
            _lootedCacheCount = _lastProgressSummary.LootedCacheCount;
            _unlockedShortcutCount = _lastProgressSummary.UnlockedShortcutCount;
            _remainingCacheSaltSilver = _lastProgressSummary.RemainingCacheSaltSilver;

            _displayedMapNameZh = mapNameZh;
            _displayedTotalCacheCount = caches.Count;
            _displayedTotalShortcutCount = shortcuts.Count;
            RefreshHeadingCopy();
            _cachesTabCount.text = FormattableString.Invariant($"{_lootedCacheCount}/{caches.Count}");
            _shortcutsTabCount.text = FormattableString.Invariant($"{_unlockedShortcutCount}/{shortcuts.Count}");

            _displayedPlayerTileX = Mathf.FloorToInt(playerPos.x);
            _displayedPlayerTileY = Mathf.FloorToInt(playerPos.y);
            _displayedClampsOwned = facade.BountyAndSupply.GetOwnedSupplyCount("iron_clamps");
            _hasDisplayedStatus = true;
            RefreshSummaryCopy();

            UpdateTabHighlight();

            if (_activeTab == RpgMapCacheShortcutTab.HiddenCaches)
            {
                int visibleCount = 0;
                for (int i = 0; i < caches.Count; i++)
                {
                    if (!_incompleteOnly || !cacheCtrl.IsCacheLooted(caches[i].Id))
                    {
                        visibleCount++;
                    }
                }

                float spacing = _isNarrowPortraitLayout ? 8f : 3f;
                float rowHeight = _isNarrowPortraitLayout
                    ? FitPortraitRowHeight(148f, spacing, visibleCount, _modalRect.sizeDelta.y)
                    : 24f;
                int rowFontSize = _isNarrowPortraitLayout ? (rowHeight >= 115f ? 36 : 32) : 11;
                int rowIndex = 0;

                if (cacheCtrl.TryFindNearestUnlootedCache(playerPos, out RpgSupplyCacheDef nearestCache, out float nearestDist))
                {
                    _nearestIncompleteId = nearestCache.Id;
                    _nearestIncompleteDistanceTiles = nearestDist;
                    string nearestDir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, nearestCache.Tile);
                    _nearestIncompleteLabelZh = string.Format(RpgUiLocalization.Get("map.cache.nearest.cache", ZhLocale),
                        nearestCache.TitleZh, nearestDir, Mathf.CeilToInt(nearestDist), nearestCache.SaltSilverReward);
                }
                else
                {
                    _nearestIncompleteId = string.Empty;
                    _nearestIncompleteDistanceTiles = 0f;
                    _nearestIncompleteLabelZh = RpgUiLocalization.Get("map.cache.nearest.caches_done", ZhLocale);
                }

                for (int i = 0; i < caches.Count; i++)
                {
                    RpgSupplyCacheDef c = caches[i];
                    bool looted = cacheCtrl.IsCacheLooted(c.Id);
                    if (_incompleteOnly && looted)
                    {
                        continue;
                    }

                    string dir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, c.Tile);
                    int dist = Mathf.CeilToInt(Vector2.Distance(playerPos, new Vector2(c.Tile.x + 0.5f, c.Tile.y + 0.5f)));
                    var binding = new RowBinding(
                        null,
                        true,
                        looted,
                        c.TitleZh,
                        c.SaltSilverReward,
                        dir,
                        dist,
                        c.Tile.x,
                        c.Tile.y,
                        string.Empty);
                    string line = FormatRowText(binding);

                    Text label = SpawnInfoRow(
                        "CacheRow_" + c.Id,
                        rowIndex++,
                        rowHeight,
                        spacing,
                        line,
                        looted ? new Color(0.15f, 0.21f, 0.16f, 0.88f) : new Color(0.12f, 0.14f, 0.19f, 0.88f),
                        rowFontSize);
                    _rowBindings.Add(new RowBinding(
                        label,
                        binding.IsCache,
                        binding.Completed,
                        binding.TitleZh,
                        binding.SaltSilverReward,
                        binding.DirectionZh,
                        binding.DistanceTiles,
                        binding.TileX,
                        binding.TileY,
                        binding.UnlockedToastZh));
                }
            }
            else
            {
                int visibleCount = 0;
                for (int i = 0; i < shortcuts.Count; i++)
                {
                    if (!_incompleteOnly || !cacheCtrl.IsShortcutUnlocked(shortcuts[i].Id))
                    {
                        visibleCount++;
                    }
                }

                float spacing = _isNarrowPortraitLayout ? 24f : 8f;
                float rowHeight = _isNarrowPortraitLayout
                    ? FitPortraitRowHeight(320f, spacing, visibleCount, _modalRect.sizeDelta.y)
                    : 52f;
                int rowFontSize = _isNarrowPortraitLayout ? 40 : 11;
                int rowIndex = 0;

                if (cacheCtrl.TryFindNearestLockedShortcut(playerPos, out RpgWorldShortcutDef nearestSc, out float nearestDist))
                {
                    _nearestIncompleteId = nearestSc.Id;
                    _nearestIncompleteDistanceTiles = nearestDist;
                    string nearestDir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, nearestSc.TriggerTile);
                    _nearestIncompleteLabelZh = string.Format(RpgUiLocalization.Get("map.cache.nearest.shortcut", ZhLocale),
                        nearestSc.TitleZh, nearestDir, Mathf.CeilToInt(nearestDist));
                }
                else
                {
                    _nearestIncompleteId = string.Empty;
                    _nearestIncompleteDistanceTiles = 0f;
                    _nearestIncompleteLabelZh = RpgUiLocalization.Get("map.cache.nearest.shortcuts_done", ZhLocale);
                }

                for (int i = 0; i < shortcuts.Count; i++)
                {
                    RpgWorldShortcutDef sc = shortcuts[i];
                    bool unlocked = cacheCtrl.IsShortcutUnlocked(sc.Id);
                    if (_incompleteOnly && unlocked)
                    {
                        continue;
                    }

                    string dir = RpgMapFieldReconScannerService.ResolveDirection8Zh(playerPos, sc.TriggerTile);
                    int dist = Mathf.CeilToInt(Vector2.Distance(playerPos, new Vector2(sc.TriggerTile.x + 0.5f, sc.TriggerTile.y + 0.5f)));
                    var binding = new RowBinding(
                        null,
                        false,
                        unlocked,
                        sc.TitleZh,
                        0,
                        dir,
                        dist,
                        sc.TriggerTile.x,
                        sc.TriggerTile.y,
                        sc.UnlockedToastZh);
                    string line = FormatRowText(binding);

                    Text label = SpawnInfoRow(
                        "ShortcutRow_" + sc.Id,
                        rowIndex++,
                        rowHeight,
                        spacing,
                        line,
                        unlocked ? new Color(0.16f, 0.24f, 0.18f, 0.90f) : new Color(0.13f, 0.15f, 0.21f, 0.88f),
                        rowFontSize);
                    _rowBindings.Add(new RowBinding(
                        label,
                        binding.IsCache,
                        binding.Completed,
                        binding.TitleZh,
                        binding.SaltSilverReward,
                        binding.DirectionZh,
                        binding.DistanceTiles,
                        binding.TileX,
                        binding.TileY,
                        binding.UnlockedToastZh));
                }
            }

            if (_incompleteOnly && _spawnedRows.Count == 0)
            {
                RefreshLocalizedEmptyState();
                _emptyStateText.gameObject.SetActive(true);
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
            if (_cachesTabButton != null)
            {
                _cachesTabButton.onClick.RemoveAllListeners();
            }

            if (_shortcutsTabButton != null)
            {
                _shortcutsTabButton.onClick.RemoveAllListeners();
            }

            if (_incompleteFilterButton != null)
            {
                _incompleteFilterButton.onClick.RemoveAllListeners();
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
            SetButtonColor(_cachesTabButton, _activeTab == RpgMapCacheShortcutTab.HiddenCaches);
            SetButtonColor(_shortcutsTabButton, _activeTab == RpgMapCacheShortcutTab.Shortcuts);
            SetButtonColor(_incompleteFilterButton, _incompleteOnly);
            RefreshLocalizedNavigation();
        }

        private void RefreshHeadingCopy()
        {
            if (string.IsNullOrEmpty(_displayedMapNameZh))
                return;

            _fullHeaderText = string.Format(RpgUiLocalization.Get("map.cache.header"),
                _displayedMapNameZh, _lootedCacheCount, _displayedTotalCacheCount,
                _unlockedShortcutCount, _displayedTotalShortcutCount);
            // On a phone, put each progress count on the tab it describes. This
            // avoids an orphan ratio after the already long localized heading.
            if (_headerText != null)
                _headerText.text = _isNarrowPortraitLayout ? _displayedMapNameZh : _fullHeaderText;
        }

        private void RefreshSummaryCopy()
        {
            if (_summaryText == null || !_hasDisplayedStatus)
                return;

            _summaryText.text = string.Format(
                RpgUiLocalization.Get("map.cache.status"),
                _displayedPlayerTileX,
                _displayedPlayerTileY,
                _displayedClampsOwned,
                _remainingCacheSaltSilver);
        }

        private void RefreshLocalizedNavigation()
        {
            if (IsDisposed || _bootstrapper.IsDisposed) return;

            RefreshHeadingCopy();
            RefreshSummaryCopy();
            RefreshRowCopy();
            _cachesTabText.text = RpgUiLocalization.Get("map.cache.tab.caches");
            _shortcutsTabText.text = RpgUiLocalization.Get("map.cache.tab.shortcuts");
            _incompleteFilterText.text = RpgUiLocalization.Get(
                _incompleteOnly ? "map.cache.filter.all" : "map.cache.filter.incomplete");
            if (_emptyStateText.gameObject.activeSelf)
                RefreshLocalizedEmptyState();
        }

        private void RefreshRowCopy()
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

        private static string FormatRowText(in RowBinding binding)
        {
            if (binding.IsCache)
            {
                string tag = RpgUiLocalization.Get(binding.Completed ? "map.cache.tag.looted" : "map.cache.tag.unlooted");
                return string.Format(
                    RpgUiLocalization.Get("map.cache.row.cache"),
                    tag,
                    binding.TitleZh,
                    binding.SaltSilverReward,
                    binding.DirectionZh,
                    binding.DistanceTiles,
                    binding.TileX,
                    binding.TileY);
            }

            string shortcutTag = RpgUiLocalization.Get(binding.Completed ? "map.cache.tag.unlocked" : "map.cache.tag.locked");
            return string.Format(
                       RpgUiLocalization.Get("map.cache.row.shortcut"),
                       shortcutTag,
                       binding.TitleZh,
                       binding.DirectionZh,
                       binding.DistanceTiles,
                       binding.TileX,
                       binding.TileY) + "\n" +
                   (binding.Completed ? binding.UnlockedToastZh : RpgUiLocalization.Get("map.cache.row.shortcut_hint"));
        }

        private void RefreshLocalizedEmptyState()
        {
            // The filtered list is empty only when all entries on this tab are complete.
            // Keep the Chinese tracking model intact; localize only the displayed label.
            _emptyStateText.text = RpgUiLocalization.Get(
                _activeTab == RpgMapCacheShortcutTab.HiddenCaches
                    ? "map.cache.nearest.caches_done"
                    : "map.cache.nearest.shortcuts_done");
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

        private Text SpawnInfoRow(
            string name,
            int index,
            float height,
            float spacing,
            string label,
            Color background,
            int fontSize)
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
                _font, fontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            _spawnedRows.Add(rowGo);
            return text;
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

            _spawnedRows.Clear();
            _rowBindings.Clear();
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
            out float tabMinY,
            out float filterMinY,
            out float filterMaxY,
            out float summaryMinY,
            out float summaryMaxY,
            out float rowsMaxY)
        {
            float buttonFraction = modalHeight > 0f
                ? Mathf.Max(NarrowPortraitDefaultButtonHeightFraction, NarrowPortraitMinTouchTargetHeight / modalHeight)
                : NarrowPortraitDefaultButtonHeightFraction;
            tabMinY = NarrowPortraitTabAnchorMaxY - buttonFraction;
            filterMaxY = tabMinY - NarrowPortraitSectionGapFraction;
            filterMinY = filterMaxY - buttonFraction;
            summaryMaxY = filterMinY - NarrowPortraitSectionGapFraction;
            summaryMinY = summaryMaxY - NarrowPortraitSummaryHeightFraction;
            rowsMaxY = summaryMinY - NarrowPortraitSectionGapFraction;
        }

        private static float FitPortraitRowHeight(
            float preferredHeight, float spacing, int rowCount, float modalHeight)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            ResolveNarrowPortraitVerticalAnchors(
                modalHeight, out _, out _, out _, out _, out _, out float rowsMaxY);
            float maxHeight = (rowsMaxY - NarrowPortraitRowsAnchorMinY) * modalHeight;
            float totalHeight = (rowCount * preferredHeight) + ((rowCount - 1) * spacing);
            if (totalHeight <= maxHeight)
            {
                return preferredHeight;
            }

            return Mathf.Floor((maxHeight - ((rowCount - 1) * spacing)) / rowCount);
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

        private static Text CreateTabCount(Transform tab, Font font)
        {
            Text count = CreateText(tab, "CountLabel",
                new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.46f),
                font, 34, TextAnchor.MiddleCenter, new Color(0.96f, 0.88f, 0.60f, 1f));
            count.raycastTarget = false;
            count.horizontalOverflow = HorizontalWrapMode.Overflow;
            count.gameObject.SetActive(false);
            return count;
        }

        private static void ApplyTabCaptionLayout(Text caption, Text count, bool portrait, bool inline = false)
        {
            if (caption != null)
            {
                caption.fontSize = portrait ? 42 : 16;
                SetAnchors(caption.rectTransform,
                    !portrait ? Vector2.zero : inline ? new Vector2(0.03f, 0.05f) : new Vector2(0.03f, 0.48f),
                    !portrait ? Vector2.one : inline ? new Vector2(0.70f, 0.95f) : new Vector2(0.97f, 0.97f));
            }
            SetAnchors(count.rectTransform,
                inline ? new Vector2(0.73f, 0.05f) : new Vector2(0.03f, 0.04f),
                inline ? new Vector2(0.97f, 0.95f) : new Vector2(0.97f, 0.46f));
            count.gameObject.SetActive(portrait);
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
                font, 16, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            txt.raycastTarget = false;
            return btn;
        }
    }
}
