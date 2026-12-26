using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Intra-Map Fast-Travel Beacon Warp panel bound to
    /// RpgMapSceneBootstrapper. Lists all fast-travel beacons on the active
    /// world-map map with discovery status, beacon network coverage summary, nearest
    /// discovered/undiscovered beacon readouts, direct-walk route &amp; DangerZone
    /// estimates via RpgMapFastTravelRoutePlanner, and one-click beacon warp.
    /// </summary>
    public sealed class RpgMapFastTravelBeaconHudPanel : IDisposable
    {
        public const float NarrowPortraitAspectThreshold = 0.60f;

        // Authored beacon names follow the active language.
        // Heading, status banners, row labels/details and action labels use the current UI locale without rebuilding the rows.
        private const string EncounterBlockedStatusKey = "map.fast_travel.panel.encounter_blocked";
        private static readonly Vector2 LegacyModalSize = new Vector2(940f, 560f);
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.115f;
        private const float NarrowPortraitRowsAnchorMaxY = 0.820f;
        private const float NarrowPortraitDefaultCloseAnchorMinY = 0.030f;
        private const float NarrowPortraitDefaultCloseAnchorMaxY = 0.100f;
        private const float NarrowPortraitShortCloseAnchorMinY = 0.022f;
        private const float NarrowPortraitRowsBottomGap = 0.012f;
        // 180 logical units at 1280x720 Expand = 45.0 px on 320x568 / 320x800 (>= 44 px touch target).
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private const float NarrowPortraitPreferredRowHeight = 290f;
        private const float NarrowPortraitRowSpacing = 22f;

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _rowsRect;
        private readonly Button _closeButton;
        private readonly Text _closeButtonText;
        private GameObject _focusBeforeOpen;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _statusText;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> _warpButtons =
            new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<Text, string> _actionCaptionKeys = new Dictionary<Text, string>();
        private readonly List<BeaconRowBinding> _rowBindings = new List<BeaconRowBinding>();

        private readonly struct BeaconRowBinding
        {
            public readonly Text Label;
            public readonly Text Details;
            public readonly LocalizedName Title;
            public readonly bool Unlocked;
            public readonly Vector2Int Tile;
            public readonly int DistanceTiles;
            public readonly bool CrossesDangerZone;

            public BeaconRowBinding(
                Text label,
                Text details,
                LocalizedName title,
                bool unlocked,
                Vector2Int tile,
                int distanceTiles,
                bool crossesDangerZone)
            {
                Label = label;
                Details = details;
                Title = title;
                Unlocked = unlocked;
                Tile = tile;
                DistanceTiles = distanceTiles;
                CrossesDangerZone = crossesDangerZone;
            }
        }
        private RpgMapBeaconNetworkSummary _lastNetworkSummary;
        private RpgWorldMapId? _statusMapId;
        private LocalizedName _displayedMapName;

        // Keep both authored names so a live locale switch does not rebuild any row
        // or replay a warp. string.Format resolves the same pair for the receipt.
        private readonly struct LocalizedName
        {
            public readonly string Zh;
            private readonly string _en;

            public LocalizedName(string zh, string en)
            {
                Zh = zh;
                _en = en;
            }

            public override string ToString() =>
                RpgUiLocalization.Language == RpgUiLocalization.English && !string.IsNullOrEmpty(_en)
                    ? _en : Zh ?? string.Empty;
        }
        private bool _showsEncounterLock;
        private string _statusKey;
        private object[] _statusArgs;
        private string _nearestDiscoveredBeaconId = string.Empty;
        private float _nearestDiscoveredBeaconDistanceTiles;
        private string _nearestUndiscoveredBeaconId = string.Empty;
        private float _nearestUndiscoveredBeaconDistanceTiles;
        private int _unlockedBeaconCount;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapBeaconNetworkSummary LastNetworkSummary => _lastNetworkSummary;
        public string NetworkSummaryText => _lastNetworkSummary.SummaryZh;
        public int DisplayedBeaconRowCount => _spawnedRows.Count;
        public int UnlockedBeaconCount => _unlockedBeaconCount;
        public int TotalBeaconCount => _lastNetworkSummary.TotalBeaconCount;
        public string NearestDiscoveredBeaconId => _nearestDiscoveredBeaconId;
        public float NearestDiscoveredBeaconDistanceTiles => _nearestDiscoveredBeaconDistanceTiles;
        public string NearestUndiscoveredBeaconId => _nearestUndiscoveredBeaconId;
        public float NearestUndiscoveredBeaconDistanceTiles => _nearestUndiscoveredBeaconDistanceTiles;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapFastTravelBeaconHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapFastTravelBeaconHudPanel",
                typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 66;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "BeaconWarpModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.07f, 0.09f, 0.13f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.96f),
                _font, 20, TextAnchor.MiddleLeft,
                new Color(0.76f, 0.92f, 1f, 1f));

            _statusText = CreateText(
                modal.transform,
                "StatusLabel",
                new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.87f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.88f, 0.92f, 0.96f, 1f));

            var rowsGo = new GameObject("BeaconRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowsRect = rowsGo.GetComponent<RectTransform>();
            _rowsRect.anchorMin = new Vector2(0.04f, 0.12f);
            _rowsRect.anchorMax = new Vector2(0.96f, 0.74f);
            _rowsRect.offsetMin = Vector2.zero;
            _rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _closeButton = CreateActionButton(modal.transform, "CloseBeaconPanelButton",
                new Vector2(0.75f, 0.035f), new Vector2(0.96f, 0.102f),
                RpgUiLocalization.Get("map.fast_travel.panel.close"), _font, true, () => Hide());
            _closeButtonText = _closeButton.GetComponentInChildren<Text>(true);

            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());

            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
            RpgUiLocalization.Changed += RefreshActionCaptions;
        }

        private void RefreshHeadingCaption()
        {
            if (_headerText != null && !string.IsNullOrEmpty(_displayedMapName.Zh))
            {
                _headerText.text = string.Format(
                    RpgUiLocalization.Get("map.fast_travel.panel.header"),
                    _displayedMapName,
                    _unlockedBeaconCount,
                    _lastNetworkSummary.TotalBeaconCount);
            }
        }

        private void RefreshActionCaptions()
        {
            if (IsDisposed || _bootstrapper.IsDisposed) return;
            RefreshHeadingCaption();
            if (_closeButtonText != null)
                _closeButtonText.text = RpgUiLocalization.Get("map.fast_travel.panel.close");
            RefreshStatusCaption();
            RefreshRowCopy();
            foreach (var caption in _actionCaptionKeys)
            {
                if (caption.Key != null)
                    caption.Key.text = RpgUiLocalization.Get(caption.Value);
            }
        }

        private void RefreshRowCopy()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                BeaconRowBinding binding = _rowBindings[i];
                if (binding.Label != null)
                    binding.Label.text = FormatRowLabel(binding.Unlocked, binding.Title);
                if (binding.Details != null)
                    binding.Details.text = FormatRowDetails(binding.Tile, binding.DistanceTiles, binding.CrossesDangerZone);
            }
        }

        private static string FormatRowLabel(bool unlocked, LocalizedName title) =>
            string.Format(
                RpgUiLocalization.Get(unlocked ? "map.fast_travel.panel.row.lit" : "map.fast_travel.panel.row.unexplored"),
                title);

        private static string FormatRowDetails(Vector2Int tile, int distanceTiles, bool crossesDangerZone) =>
            string.Format(
                RpgUiLocalization.Get(crossesDangerZone
                    ? "map.fast_travel.panel.row.details_danger"
                    : "map.fast_travel.panel.row.details"),
                tile.x, tile.y, distanceTiles);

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
                ResolveNarrowPortraitBottomAnchors(
                    modalSize.y, out float closeMinY, out float closeMaxY, out float rowsMinY);

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.905f), new Vector2(0.96f, 0.970f));
                _headerText.fontSize = 50;

                SetAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.830f), new Vector2(0.96f, 0.895f));
                _statusText.fontSize = 38;

                SetAnchors(_rowsRect, new Vector2(0.04f, rowsMinY), new Vector2(0.96f, NarrowPortraitRowsAnchorMaxY));

                SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.54f, closeMinY), new Vector2(0.96f, closeMaxY));
                if (_closeButtonText != null)
                {
                    _closeButtonText.fontSize = 44;
                }
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.96f));
                _headerText.fontSize = 20;

                SetAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.87f));
                _statusText.fontSize = 16;

                SetAnchors(_rowsRect, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.74f));

                SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.75f, 0.035f), new Vector2(0.96f, 0.102f));
                if (_closeButtonText != null)
                {
                    _closeButtonText.fontSize = 18;
                }
            }

            RelayoutSpawnedRows();
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            bool opening = !_visible;
            var system = EventSystem.current;
            if (opening)
                _focusBeforeOpen = system != null ? system.currentSelectedGameObject : null;
            _visible = true;
            _rootObject.SetActive(true);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            // Opening the modal never puts Submit directly on a warp action.
            if (opening && system != null && !system.alreadySelecting && CanInvoke(_closeButton))
                system.SetSelectedGameObject(_closeButton.gameObject);
            return true;
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

            RestoreOutsideFocus();
            _visible = false;
            _rootObject.SetActive(false);
            return true;
        }

        public bool TryClickWarp(string markerId)
        {
            if (!CanReceiveInput() || string.IsNullOrEmpty(markerId))
            {
                return false;
            }

            if (_bootstrapper.Driver.Facade.Session.Host.Bridge.IsInDangerEncounter)
            {
                Refresh();
                return false;
            }

            if (!_warpButtons.TryGetValue(markerId, out Button btn) ||
                !CanInvoke(btn))
            {
                return false;
            }

            return HandleWarpClicked(markerId);
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            var system = EventSystem.current;
            var selection = system != null ? system.currentSelectedGameObject : null;
            string selectedBeacon = null;
            if (IsPanelSelection(selection) && selection != _closeButton.gameObject && !system.alreadySelecting)
            {
                foreach (var pair in _warpButtons)
                {
                    if (pair.Value != null && pair.Value.gameObject == selection)
                    {
                        selectedBeacon = pair.Key;
                        break;
                    }
                }
                if (selectedBeacon != null)
                    system.SetSelectedGameObject(null);
            }
            ClearRows();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgMapExplorationHost host = facade.Session.Host;
            RpgWorldMapId mapId = facade.CurrentMapId;
            // A previous region's warp receipt is not evidence of a warp here.
            if (_statusMapId != mapId)
            {
                ClearStatus();
                _showsEncounterLock = false;
                _statusMapId = mapId;
            }
            Vector2 playerPos = host.PlayerPosition;
            RpgMapExplorationTracker tracker = host.Tracker;
            bool encounterActive = host.Bridge.IsInDangerEncounter;
            if (encounterActive)
            {
                SetLocalizedStatus(EncounterBlockedStatusKey);
            }
            else if (_showsEncounterLock)
            {
                ClearStatus();
            }

            _showsEncounterLock = encounterActive;

            _lastNetworkSummary = RpgMapFastTravelRoutePlanner.BuildBeaconNetworkSummary(mapId, tracker);
            _unlockedBeaconCount = _lastNetworkSummary.DiscoveredBeaconCount;

            if (RpgMapFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                mapId, playerPos, tracker, out RpgMapLandmarkMarker nearestDisc, out float discDist))
            {
                _nearestDiscoveredBeaconId = nearestDisc.Id;
                _nearestDiscoveredBeaconDistanceTiles = discDist;
            }
            else
            {
                _nearestDiscoveredBeaconId = string.Empty;
                _nearestDiscoveredBeaconDistanceTiles = 0f;
            }

            if (RpgMapFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                mapId, playerPos, tracker, out RpgMapLandmarkMarker nearestUndisc, out float undiscDist))
            {
                _nearestUndiscoveredBeaconId = nearestUndisc.Id;
                _nearestUndiscoveredBeaconDistanceTiles = undiscDist;
            }
            else
            {
                _nearestUndiscoveredBeaconId = string.Empty;
                _nearestUndiscoveredBeaconDistanceTiles = 0f;
            }

            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(mapId);
            var beacons = new List<RpgMapLandmarkMarker>();
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].SupportsFastTravel)
                {
                    beacons.Add(markers[i]);
                }
            }

            _displayedMapName = new LocalizedName(host.Layout.Spec.DisplayNameZh, host.Layout.Spec.DisplayNameEn);
            RefreshHeadingCaption();

            ResolveRowMetrics(beacons.Count, out float rowHeight, out float spacing);

            for (int i = 0; i < beacons.Count; i++)
            {
                RpgMapLandmarkMarker beacon = beacons[i];
                bool unlocked = tracker.IsMarkerDiscovered(beacon.Id);
                RpgMapRoutePlan plan = RpgMapFastTravelRoutePlanner.PlanRoute(
                    mapId,
                    playerPos,
                    beacon.Tile,
                    tracker: null);

                int distTiles = Mathf.CeilToInt(plan.DirectWalkTiles);
                var title = new LocalizedName(beacon.TitleZh, beacon.TitleEn);
                string label = FormatRowLabel(unlocked, title);
                string details = FormatRowDetails(beacon.Tile, distTiles, plan.CrossesDangerZone);
                string buttonKey = !unlocked ? "map.fast_travel.panel.button.locked"
                    : (encounterActive ? "map.fast_travel.panel.button.in_combat" : "map.fast_travel.panel.button.warp");

                string capturedId = beacon.Id;
                Button btn = SpawnRow(
                    "BeaconRow_" + beacon.Id,
                    i,
                    rowHeight,
                    spacing,
                    label,
                    details,
                    RpgUiLocalization.Get(buttonKey),
                    unlocked && !encounterActive,
                    () => HandleWarpClicked(capturedId),
                    out Text labelText,
                    out Text detailText);

                _warpButtons[beacon.Id] = btn;
                _actionCaptionKeys.Add(btn.GetComponentInChildren<Text>(true), buttonKey);
                _rowBindings.Add(new BeaconRowBinding(
                    labelText, detailText, title, unlocked, beacon.Tile, distTiles, plan.CrossesDangerZone));
            }
            if (selectedBeacon != null && CanReceiveInput())
            {
                bool canRestoreWarp = _warpButtons.TryGetValue(selectedBeacon, out Button replacement) &&
                    CanInvoke(replacement);
                if (canRestoreWarp || CanInvoke(_closeButton))
                    system.SetSelectedGameObject(canRestoreWarp ? replacement.gameObject : _closeButton.gameObject);
            }
        }

        private bool IsPanelSelection(GameObject selected) =>
            selected != null && _rootObject != null && selected.transform.IsChildOf(_rootObject.transform);

        private void RestoreOutsideFocus()
        {
            var system = EventSystem.current;
            var previous = _focusBeforeOpen;
            _focusBeforeOpen = null;
            if (system != null && !system.alreadySelecting && IsPanelSelection(system.currentSelectedGameObject))
                system.SetSelectedGameObject(previous != null && previous.activeInHierarchy &&
                    !IsPanelSelection(previous) ? previous : null);
        }

        private bool CanReceiveInput()
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled && !_bootstrapper.IsDisposed;
        }

        private bool CanInvoke(Button button)
        {
            return CanReceiveInput() && button != null &&
                   button.isActiveAndEnabled && button.gameObject.activeInHierarchy && button.IsInteractable();
        }

        private bool HandleWarpClicked(string markerId)
        {
            if (!CanReceiveInput())
            {
                return false;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgMapExplorationHost host = facade.Session.Host;

            // A previously rendered button may still receive a click before the next refresh.
            if (host.Bridge.IsInDangerEncounter)
            {
                Refresh();
                return false;
            }

            if (host.TryFastTravelToBeacon(markerId, out RpgFastTravelResult _))
            {
                Vector2 newPos = host.PlayerPosition;
                facade.PropSpawner.UpdateFocus(newPos, RpgExpandedWorldScale.DefaultStreamingRadiusChunks);
                facade.DistrictTracker.RecordPlayerTile(newPos, RpgExpandedWorldScale.DefaultStreamingRadiusChunks, out _);
                _bootstrapper.Driver.SyncAfterExternalPositionChange();
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
                var markerTitle = new LocalizedName(markerId, markerId);
                foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                {
                    if (string.Equals(marker.Id, markerId, StringComparison.Ordinal))
                    {
                        markerTitle = new LocalizedName(marker.TitleZh, marker.TitleEn);
                        break;
                    }
                }

                _statusMapId = facade.CurrentMapId;
                _showsEncounterLock = false;
                SetLocalizedStatus("map.fast_travel.panel.status.warped", markerTitle,
                    host.CurrentTile.x, host.CurrentTile.y);
                Refresh();
                return true;
            }

            // A stale row tap is an error in the currently open region.
            _statusMapId = facade.CurrentMapId;
            _showsEncounterLock = false;
            SetLocalizedStatus("map.fast_travel.panel.status.unavailable");
            Refresh();
            return false;
        }

        private void ClearStatus()
        {
            _statusKey = null;
            _statusArgs = null;
            if (_statusText != null)
                _statusText.text = string.Empty;
        }

        private void SetLocalizedStatus(string key, params object[] args)
        {
            _statusKey = key;
            _statusArgs = args;
            RefreshStatusCaption();
        }

        private void RefreshStatusCaption()
        {
            if (_statusText == null || string.IsNullOrEmpty(_statusKey))
                return;

            string template = RpgUiLocalization.Get(_statusKey);
            _statusText.text = _statusArgs != null && _statusArgs.Length > 0
                ? string.Format(template, _statusArgs)
                : template;
        }

        private Button SpawnRow(
            string name,
            int index,
            float height,
            float spacing,
            string label,
            string details,
            string buttonLabel,
            bool interactable,
            Action onClick,
            out Text labelText,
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
                ? new Color(0.12f, 0.16f, 0.22f, 0.90f)
                : new Color(0.12f, 0.12f, 0.15f, 0.80f);

            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.52f) : new Vector2(0.02f, 0.50f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.71f, 0.94f) : new Vector2(0.76f, 0.97f);
            int labelFontSize = _isNarrowPortraitLayout ? 42 : 20;

            labelText = CreateText(
                rowGo.transform,
                "Label",
                labelMin, labelMax,
                _font, labelFontSize, TextAnchor.MiddleLeft,
                Color.white);
            // Unity's CJK line metrics can exceed a half-row even when the glyph ink fits.
            // Keep each line visible; the row anchors still separate their centers.
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
            labelText.text = label;

            Vector2 detailMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.08f) : new Vector2(0.02f, 0.05f);
            Vector2 detailMax = _isNarrowPortraitLayout ? new Vector2(0.71f, 0.48f) : new Vector2(0.76f, 0.47f);
            int detailFontSize = _isNarrowPortraitLayout ? 36 : 16;

            detailText = CreateText(
                rowGo.transform,
                "RouteDetails",
                detailMin, detailMax,
                _font, detailFontSize, TextAnchor.MiddleLeft,
                new Color(0.78f, 0.85f, 0.91f, 1f));
            detailText.verticalOverflow = VerticalWrapMode.Overflow;
            detailText.text = details;

            ResolveWarpButtonVerticalAnchors(height, out float btnMinY, out float btnMaxY);
            Vector2 btnMin = _isNarrowPortraitLayout ? new Vector2(0.73f, btnMinY) : new Vector2(0.78f, 0.14f);
            Vector2 btnMax = _isNarrowPortraitLayout ? new Vector2(0.975f, btnMaxY) : new Vector2(0.98f, 0.86f);
            int btnFontSize = _isNarrowPortraitLayout ? 40 : 18;

            Button btn = CreateActionButton(
                rowGo.transform,
                "WarpButton",
                btnMin, btnMax,
                buttonLabel,
                _font,
                interactable,
                onClick,
                btnFontSize);

            _spawnedRows.Add(rowGo);
            return btn;
        }

        private static Vector2 ResolveNarrowPortraitModalSize(float viewportAspect)
        {
            float logicalViewportHeight = NarrowPortraitReferenceWidth / viewportAspect;
            float modalHeight = Mathf.Min(
                NarrowPortraitMaxModalHeight,
                logicalViewportHeight * NarrowPortraitModalHeightFraction);
            return new Vector2(NarrowPortraitModalWidth, modalHeight);
        }

        private void ResolveRowMetrics(int rowCount, out float rowHeight, out float spacing)
        {
            if (!_isNarrowPortraitLayout)
            {
                rowHeight = 52f;
                spacing = 6f;
                return;
            }

            spacing = NarrowPortraitRowSpacing;
            float modalHeight = _modalRect != null ? _modalRect.sizeDelta.y : NarrowPortraitMaxModalHeight;
            rowHeight = FitPortraitRowHeight(NarrowPortraitPreferredRowHeight, spacing, rowCount, modalHeight);
        }

        private static void ResolveNarrowPortraitBottomAnchors(
            float modalHeight,
            out float closeMinY,
            out float closeMaxY,
            out float rowsMinY)
        {
            float defaultCloseHeight =
                (NarrowPortraitDefaultCloseAnchorMaxY - NarrowPortraitDefaultCloseAnchorMinY) * modalHeight;
            if (modalHeight <= 0f || defaultCloseHeight >= NarrowPortraitMinTouchTargetHeight)
            {
                closeMinY = NarrowPortraitDefaultCloseAnchorMinY;
                closeMaxY = NarrowPortraitDefaultCloseAnchorMaxY;
                rowsMinY = NarrowPortraitRowsAnchorMinY;
                return;
            }

            float closeFraction = NarrowPortraitMinTouchTargetHeight / modalHeight;
            closeMinY = NarrowPortraitShortCloseAnchorMinY;
            closeMaxY = closeMinY + closeFraction;
            rowsMinY = Mathf.Max(NarrowPortraitRowsAnchorMinY, closeMaxY + NarrowPortraitRowsBottomGap);
        }

        private void ResolveWarpButtonVerticalAnchors(
            float rowHeight, out float anchorMinY, out float anchorMaxY)
        {
            const float defaultPad = 0.14f;
            if (!_isNarrowPortraitLayout || rowHeight <= 0f)
            {
                anchorMinY = defaultPad;
                anchorMaxY = 1f - defaultPad;
                return;
            }

            float defaultFraction = 1f - (2f * defaultPad);
            if ((rowHeight * defaultFraction) >= NarrowPortraitMinTouchTargetHeight)
            {
                anchorMinY = defaultPad;
                anchorMaxY = 1f - defaultPad;
                return;
            }

            float neededFraction = Mathf.Clamp(
                NarrowPortraitMinTouchTargetHeight / rowHeight, defaultFraction, 0.92f);
            float pad = (1f - neededFraction) * 0.5f;
            anchorMinY = pad;
            anchorMaxY = 1f - pad;
        }

        private static float FitPortraitRowHeight(
            float preferredHeight, float spacing, int rowCount, float modalHeight)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            ResolveNarrowPortraitBottomAnchors(modalHeight, out _, out _, out float rowsMinY);
            float maxHeight = (NarrowPortraitRowsAnchorMaxY - rowsMinY) * modalHeight;
            float totalHeight = (rowCount * preferredHeight) + ((rowCount - 1) * spacing);
            if (totalHeight <= maxHeight)
            {
                return preferredHeight;
            }

            float fitted = (maxHeight - ((rowCount - 1) * spacing)) / rowCount;
            return Mathf.Max(140f, fitted);
        }

        private void RelayoutSpawnedRows()
        {
            ResolveRowMetrics(_spawnedRows.Count, out float rowHeight, out float spacing);
            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.52f) : new Vector2(0.02f, 0.50f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.71f, 0.94f) : new Vector2(0.76f, 0.97f);
            int labelFontSize = _isNarrowPortraitLayout ? 42 : 20;
            Vector2 detailMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.08f) : new Vector2(0.02f, 0.05f);
            Vector2 detailMax = _isNarrowPortraitLayout ? new Vector2(0.71f, 0.48f) : new Vector2(0.76f, 0.47f);
            int detailFontSize = _isNarrowPortraitLayout ? 36 : 16;
            ResolveWarpButtonVerticalAnchors(rowHeight, out float btnMinY, out float btnMaxY);
            Vector2 btnMin = _isNarrowPortraitLayout ? new Vector2(0.73f, btnMinY) : new Vector2(0.78f, 0.14f);
            Vector2 btnMax = _isNarrowPortraitLayout ? new Vector2(0.975f, btnMaxY) : new Vector2(0.98f, 0.86f);
            int btnFontSize = _isNarrowPortraitLayout ? 40 : 18;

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

                Transform labelTf = rowGo.transform.Find("Label");
                if (labelTf != null)
                {
                    Text labelText = labelTf.GetComponent<Text>();
                    if (labelText != null)
                    {
                        SetAnchors(labelText.rectTransform, labelMin, labelMax);
                        labelText.fontSize = labelFontSize;
                    }
                }

                Transform detailTf = rowGo.transform.Find("RouteDetails");
                if (detailTf != null)
                {
                    Text detailText = detailTf.GetComponent<Text>();
                    if (detailText != null)
                    {
                        SetAnchors(detailText.rectTransform, detailMin, detailMax);
                        detailText.fontSize = detailFontSize;
                    }
                }

                Transform btnTf = rowGo.transform.Find("WarpButton");
                if (btnTf != null)
                {
                    SetAnchors((RectTransform)btnTf, btnMin, btnMax);
                    Text btnText = btnTf.GetComponentInChildren<Text>(true);
                    if (btnText != null)
                    {
                        btnText.fontSize = btnFontSize;
                    }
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
            foreach (Button button in _warpButtons.Values)
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }

            _warpButtons.Clear();
            _actionCaptionKeys.Clear();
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshActionCaptions;
            RestoreOutsideFocus();
            _disposed = true;
            _visible = false;
            ClearRows();
            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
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

        private Button CreateActionButton(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Font font,
            bool interactable,
            Action onClick,
            int fontSize = 18)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = interactable
                ? new Color(0.18f, 0.34f, 0.46f, 0.96f)
                : new Color(0.16f, 0.17f, 0.20f, 0.70f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    if (CanInvoke(btn))
                    {
                        onClick();
                    }
                });
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, fontSize, TextAnchor.MiddleCenter,
                interactable ? new Color(0.88f, 0.96f, 1f, 1f) : new Color(0.56f, 0.58f, 0.62f, 1f));
            txt.text = label;
            return btn;
        }
    }
}
