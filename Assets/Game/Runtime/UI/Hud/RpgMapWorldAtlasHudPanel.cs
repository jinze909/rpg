using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI World Atlas &amp; Camp Haven panel bound to RpgMapSceneBootstrapper.
    /// Displays all four world-map regions' reputation/bounty status, 4-region atlas summary and
    /// multi-hop shortest-route preview, clickable travel buttons for directly connected
    /// regions, and a one-click Camp Rest &amp; Auto-Save button.
    /// </summary>
    public sealed class RpgMapWorldAtlasHudPanel : IDisposable
    {
        private enum StatusBannerKind : byte
        {
            None = 0,
            EncounterBlocked = 1,
            StaleTravel = 2,
            StaleRest = 3,
            RestSaved = 4,
            RestSaveFailed = 5,
            Raw = 6
        }

        private readonly struct RegionRowDetailBinding
        {
            public readonly Text DetailText;
            public readonly string FactionName;
            public readonly string RankName;
            public readonly int ClaimedBounties;
            public readonly int TotalBounties;

            public RegionRowDetailBinding(
                Text detailText,
                string factionName,
                string rankName,
                int claimedBounties,
                int totalBounties)
            {
                DetailText = detailText;
                FactionName = factionName;
                RankName = rankName;
                ClaimedBounties = claimedBounties;
                TotalBounties = totalBounties;
            }
        }

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapCampHavenService _campHaven;
        private readonly RpgMapSaveSlotManager _saveSlotManager;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Transform _rowContainer;
        private readonly RectTransform _modalRect;
        private bool _portrait;
        private readonly Text _headerText;
        private readonly Text _statusBannerText;
        private readonly Button _campRestButton;
        private readonly Button _closeButton;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly struct TravelActionCaption
        {
            public readonly string Key;
            public readonly int? TravelMinutes;

            public TravelActionCaption(string key, int? travelMinutes = null)
            {
                Key = key;
                TravelMinutes = travelMinutes;
            }
        }

        private readonly Dictionary<RpgWorldMapId, Button> _travelButtons = new Dictionary<RpgWorldMapId, Button>();
        private readonly Dictionary<Text, TravelActionCaption> _travelActionCaptions = new Dictionary<Text, TravelActionCaption>();
        private readonly List<RegionRowDetailBinding> _rowDetailBindings = new List<RegionRowDetailBinding>();
        private StatusBannerKind _statusBannerKind;
        private string _statusBannerArg = string.Empty;
        private RpgMapWorldAtlasSummary _lastAtlasSummary;
        private RpgWorldMapId _displayedMapId;
        private ulong _displayedRestoreRevision;
        private int _displayedDayCount;
        private string _displayedClock;
        private string _displayedWeatherName;
        private bool _campRestFeedbackPending;
        private RpgWorldMapId _restedMap;
        private ulong _restedRestoreRevision;
        private RpgLiveInnRestRecoveryZzzOverhaul _restEffect;
        private GameObject _focusBeforeOpen;
        private bool _visible;
        private bool _closeRequested;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public RpgMapWorldAtlasSummary LastAtlasSummary => _lastAtlasSummary;
        public string AtlasSummaryText => _lastAtlasSummary.SummaryZh;
        public int TotalClaimedBounties => _lastAtlasSummary.TotalClaimedBounties;
        public int TotalBounties => _lastAtlasSummary.TotalBounties;
        public int TotalReputationPoints => _lastAtlasSummary.TotalReputationPoints;
        public RpgWorldMapId HighestReputationMap => _lastAtlasSummary.HighestReputationMap;
        public int DisplayedRegionRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusBannerText => _statusBannerText != null ? _statusBannerText.text : string.Empty;
        public string LastCampSaveJson { get; private set; } = string.Empty;

        public RpgMapWorldAtlasHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapCampHavenService campHaven = null,
            RpgMapSaveSlotManager saveSlotManager = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _campHaven = campHaven ?? _bootstrapper.CreateCampHavenService();
            _saveSlotManager = saveSlotManager ?? new RpgMapSaveSlotManager();

            _rootObject = new GameObject("MapAtlasHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 60;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject panel = CreateBox(
                _rootObject.transform,
                "AtlasModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 510f),
                new Color(0.07f, 0.09f, 0.12f, 0.94f));

            _modalRect = (RectTransform)panel.transform;
            _headerText = CreateText(
                panel.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.86f), new Vector2(0.68f, 0.96f),
                18, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.90f, 0.66f, 1f));

            _campRestButton = CreateActionButton(
                panel.transform,
                "CampRestButton",
                new Vector2(0.70f, 0.86f), new Vector2(0.96f, 0.96f),
                RpgUiLocalization.Get("map.atlas.panel.camp_rest_button"),
                true,
                HandleCampRestClicked);

            // Only portrait needs a dedicated touch target; leave the wide layout unchanged.
            _closeButton = CreateActionButton(panel.transform, "AtlasCloseButton",
                new Vector2(0.68f, 0.800f), new Vector2(0.96f, 0.892f),
                PortraitBackLabel(), true, () => _closeRequested = true);
            SetTextFontSize(_closeButton.GetComponentInChildren<Text>(), 36);
            _closeButton.gameObject.SetActive(false);

            _statusBannerText = CreateText(
                panel.transform,
                "StatusBannerLabel",
                new Vector2(0.04f, 0.75f), new Vector2(0.96f, 0.84f),
                16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.90f, 0.94f, 1f));

            var rowsGo = new GameObject("RegionRows", typeof(RectTransform));
            rowsGo.transform.SetParent(panel.transform, false);
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.anchorMin = new Vector2(0.04f, 0.06f);
            rowsRect.anchorMax = new Vector2(0.96f, 0.72f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
            RpgUiLocalization.Changed += RefreshActionLabels;
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            var system = EventSystem.current;
            if (!_visible)
            {
                _closeRequested = false;
                _focusBeforeOpen = system != null ? system.currentSelectedGameObject : null;
            }
            _visible = true;
            _rootObject.SetActive(true);
            if (Application.isPlaying)
            {
                Canvas.preWillRenderCanvases -= RefreshLiveViewport;
                Canvas.preWillRenderCanvases += RefreshLiveViewport;
                RefreshLiveViewport();
            }
            Refresh();
            if (system != null && !IsPanelSelection(system.currentSelectedGameObject))
                FocusAvailableAction(system, null, false);
            return true;
        }


        /// <summary>Applies the same viewport policy used by the live overlay.</summary>
        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed)
                return;
            bool portrait = aspect > 0f && aspect <= 0.60f;
            if (_portrait == portrait)
                return;
            _portrait = portrait;
            var system = EventSystem.current;
            bool wasCloseFocused = !portrait && system != null &&
                system.currentSelectedGameObject == _closeButton.gameObject;
            _closeButton.gameObject.SetActive(portrait);
            if (!portrait)
                _closeRequested = false;

            _modalRect.sizeDelta = new Vector2(900f, portrait ? 1500f : 510f);
            SetLayout(_headerText.rectTransform, 0.04f, portrait ? 0.895f : 0.86f,
                portrait ? 0.96f : 0.68f, portrait ? 0.98f : 0.96f);
            SetTextFontSize(_headerText, portrait ? 38 : 18);

            SetLayout((RectTransform)_campRestButton.transform, portrait ? 0.04f : 0.70f,
                portrait ? 0.800f : 0.86f, portrait ? 0.65f : 0.96f, portrait ? 0.892f : 0.96f);
            SetTextFontSize(_campRestButton.GetComponentInChildren<Text>(), portrait ? 36 : 16);
            SetLayout(_statusBannerText.rectTransform, 0.04f, portrait ? 0.705f : 0.75f,
                0.96f, portrait ? 0.795f : 0.84f);
            SetTextFontSize(_statusBannerText, portrait ? 36 : 16);
            SetLayout((RectTransform)_rowContainer, 0.04f, portrait ? 0.025f : 0.06f,
                0.96f, portrait ? 0.695f : 0.72f);
            for (int i = 0; i < _spawnedRows.Count; i++)
                LayoutRegionRow(_spawnedRows[i], i, portrait);
            if (wasCloseFocused)
                FocusAvailableAction(system, null, false);
        }

        private void RefreshActionLabels()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return;

            // A locale change updates the displayed heading, status banner, row details, and controls without rebuilding rows or moving focus.
            RefreshHeadingCopy();
            RefreshStatusBanner();
            RefreshRowDetails();
            _campRestButton.GetComponentInChildren<Text>(true).text = RpgUiLocalization.Get(
                _campRestButton.interactable ? "map.atlas.panel.camp_rest_button" : "map.atlas.panel.in_battle");
            _closeButton.GetComponentInChildren<Text>(true).text = PortraitBackLabel();
            foreach (var entry in _travelActionCaptions)
            {
                if (entry.Key != null)
                    entry.Key.text = FormatTravelActionCaption(entry.Value.Key, entry.Value.TravelMinutes);
            }
        }

        private void RefreshRowDetails()
        {
            for (int i = 0; i < _rowDetailBindings.Count; i++)
            {
                RegionRowDetailBinding binding = _rowDetailBindings[i];
                if (binding.DetailText != null)
                {
                    binding.DetailText.text = FormatRowDetail(
                        binding.FactionName,
                        binding.RankName,
                        binding.ClaimedBounties,
                        binding.TotalBounties);
                }
            }
        }

        private static string FormatRowDetail(
            string factionName,
            string rankName,
            int claimedBounties,
            int totalBounties)
        {
            return string.Format(
                RpgUiLocalization.Get("map.atlas.panel.row_detail"),
                factionName,
                rankName,
                claimedBounties,
                totalBounties);
        }

        private void SetStatusBanner(StatusBannerKind kind, string arg = null)
        {
            _statusBannerKind = kind;
            _statusBannerArg = arg ?? string.Empty;
            RefreshStatusBanner();
        }

        private void RefreshStatusBanner()
        {
            if (_statusBannerText == null)
                return;

            switch (_statusBannerKind)
            {
                case StatusBannerKind.EncounterBlocked:
                    _statusBannerText.text = RpgUiLocalization.Get("map.atlas.panel.encounter_blocked");
                    break;
                case StatusBannerKind.StaleTravel:
                    _statusBannerText.text = RpgUiLocalization.Get("map.atlas.panel.stale_travel");
                    break;
                case StatusBannerKind.StaleRest:
                    _statusBannerText.text = RpgUiLocalization.Get("map.atlas.panel.stale_rest");
                    break;
                case StatusBannerKind.RestSaved:
                    _statusBannerText.text = string.Format(
                        RpgUiLocalization.Get("map.atlas.panel.rest_saved"), _statusBannerArg);
                    break;
                case StatusBannerKind.RestSaveFailed:
                    _statusBannerText.text = string.Format(
                        RpgUiLocalization.Get("map.atlas.panel.rest_save_failed"), _statusBannerArg);
                    break;
                case StatusBannerKind.Raw:
                    _statusBannerText.text = _statusBannerArg;
                    break;
                default:
                    _statusBannerText.text = string.Empty;
                    break;
            }
        }

        private void RefreshHeadingCopy()
        {
            if (_headerText == null || string.IsNullOrEmpty(_displayedClock))
                return;

            _headerText.text = string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                _displayedDayCount, _displayedClock, _displayedWeatherName ?? string.Empty);
        }

        private static string FormatTravelActionCaption(string key, int? travelMinutes)
        {
            string template = RpgUiLocalization.Get(key);
            return travelMinutes.HasValue ? string.Format(template, travelMinutes.Value) : template;
        }

        private static string PortraitBackLabel()
        {
            string label = RpgUiLocalization.Get("action.back");
            // Keep the action word and the complete device hint on separate lines at phone width.
            int hint = label.LastIndexOf(" [", StringComparison.Ordinal);
            return hint < 0 ? label : label.Substring(0, hint).TrimEnd() + "\n" + label.Substring(hint + 1);
        }

        private void RefreshLiveViewport()
        {
            if (IsDisposed)
            {
                Canvas.preWillRenderCanvases -= RefreshLiveViewport;
                return;
            }
            if (IsVisible && _canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                LayoutForViewportAspect((float)Screen.width / Mathf.Max(1, Screen.height));
        }

        private static void SetLayout(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetTextFontSize(Text label, int fontSize)
        {
            if (label == null)
                return;
            label.fontSize = fontSize;
            label.resizeTextMaxSize = fontSize;
        }

        private static void LayoutRegionRow(GameObject row, int index, bool portrait)
        {
            var rect = (RectTransform)row.transform;
            float height = portrait ? 244f : 72f;
            float spacing = portrait ? 9f : 8f;
            rect.anchoredPosition = new Vector2(0f, -index * (height + spacing));
            rect.sizeDelta = new Vector2(0f, height);

            var title = row.transform.Find("Title").GetComponent<Text>();
            SetLayout(title.rectTransform, 0.02f, portrait ? 0.58f : 0.54f, portrait ? 0.62f : 0.72f, portrait ? 0.99f : 0.96f);
            SetTextFontSize(title, portrait ? 54 : 18);

            var detail = row.transform.Find("Detail").GetComponent<Text>();
            SetLayout(detail.rectTransform, 0.02f, portrait ? 0.01f : 0.05f, portrait ? 0.62f : 0.72f, portrait ? 0.56f : 0.50f);
            SetTextFontSize(detail, portrait ? 36 : 16);

            var action = (RectTransform)row.transform.Find("TravelButton");
            SetLayout(action, portrait ? 0.65f : 0.74f, 0.14f, 0.98f, 0.86f);
            SetTextFontSize(action.GetComponentInChildren<Text>(), portrait ? 36 : 16);
        }

        /// <summary>Consume at the world input boundary, not inside a UI callback.</summary>
        internal bool TryTakeCloseRequest()
        {
            bool requested = _closeRequested;
            _closeRequested = false;
            return requested && _portrait && CanInvoke(_closeButton);
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

            _closeRequested = false;
            Canvas.preWillRenderCanvases -= RefreshLiveViewport;
            RestoreOutsideFocus();
            _visible = false;
            _rootObject.SetActive(false);
            PresentCampRestFeedback();
            return true;
        }

        public bool TryPreviewShortestRouteTo(
            RpgWorldMapId targetMap,
            out RpgMapRegionPathPlan plan)
        {
            plan = default;
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            RpgWorldMapId currentMap = _bootstrapper.Driver.Facade.CurrentMapId;
            return RpgMapWorldAtlasPortalService.TryFindShortestRegionPath(currentMap, targetMap, out plan);
        }

        public bool TryClickTravelTo(RpgWorldMapId targetMap)
        {
            if (!CanReceiveInput() || RejectEncounterAction() ||
                RejectStaleTravelOrigin(_displayedMapId, _displayedRestoreRevision))
            {
                return false;
            }

            if (!_travelButtons.TryGetValue(targetMap, out Button btn) ||
                !CanInvoke(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TryClickCampRest()
        {
            if (!CanReceiveInput() || RejectEncounterAction() ||
                RejectStaleCampOrigin() || !CanInvoke(_campRestButton))
            {
                return false;
            }

            _campRestButton.onClick.Invoke();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            var system = EventSystem.current;
            GameObject selection = system != null ? system.currentSelectedGameObject : null;
            bool keepFocus = IsPanelSelection(selection);
            bool hadRestFocus = keepFocus && selection == _campRestButton.gameObject;
            bool hadCloseFocus = keepFocus && selection == _closeButton.gameObject;
            RpgWorldMapId? selectedRegion = null;
            if (keepFocus && !hadRestFocus && !hadCloseFocus)
            {
                foreach (var row in _travelButtons)
                    if (row.Value != null && row.Value.gameObject == selection)
                    {
                        selectedRegion = row.Key;
                        break;
                    }
                // Do not leave EventSystem pointing to a row being rebuilt.
                if (!system.alreadySelecting)
                    system.SetSelectedGameObject(null);
            }

            ClearRows();

            bool encounterActive = _bootstrapper.Driver.Facade.Session.Host.Bridge.IsInDangerEncounter;
            _campRestButton.interactable = !encounterActive;
            RefreshActionLabels();
            if (encounterActive)
            {
                SetStatusBanner(StatusBannerKind.EncounterBlocked);
            }
            else if (_statusBannerKind == StatusBannerKind.EncounterBlocked)
            {
                SetStatusBanner(StatusBannerKind.None);
            }

            RpgWorldMapId currentMap = _bootstrapper.Driver.Facade.CurrentMapId;
            _displayedMapId = currentMap;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            ulong quotedRestoreRevision = _displayedRestoreRevision;
            RpgMapAtmosphereSnapshot atmo = _bootstrapper.Driver.Facade.Atmosphere.GetSnapshot(currentMap);
            _displayedDayCount = atmo.DayCount;
            _displayedClock = atmo.FormattedClock;
            _displayedWeatherName = atmo.WeatherDisplayName;
            RefreshHeadingCopy();

            _lastAtlasSummary = RpgMapWorldAtlasPortalService.BuildWorldAtlasSummary(_bootstrapper.Store);
            IReadOnlyList<RpgMapRegionAtlasEntry> entries = _lastAtlasSummary.Entries;

            const float rowHeight = 72f;
            const float rowSpacing = 8f;
            for (int i = 0; i < entries.Count; i++)
            {
                RpgMapRegionAtlasEntry entry = entries[i];
                bool isCurrent = entry.MapId == currentMap;
                RpgMapRegionRouteDef route = default;
                bool hasDirectRoute = !isCurrent && RpgMapWorldAtlasPortalService.TryFindDirectRoute(
                    currentMap, entry.MapId, out route);

                string rowDetail = FormatRowDetail(
                    entry.Reputation.FactionNameZh, entry.Reputation.RankNameZh,
                    entry.ClaimedBounties, entry.TotalBounties);

                string btnKey;
                int? btnTravelMinutes = null;
                if (isCurrent)
                {
                    btnKey = "map.atlas.panel.here_button";
                }
                else if (hasDirectRoute)
                {
                    if (encounterActive)
                    {
                        btnKey = "map.atlas.panel.in_battle";
                    }
                    else
                    {
                        btnKey = "map.atlas.panel.travel_button";
                        btnTravelMinutes = route.TravelMinutesInGame;
                    }
                }
                else
                {
                    btnKey = "map.atlas.panel.no_direct_route";
                }

                string btnLabel = FormatTravelActionCaption(btnKey, btnTravelMinutes);

                RpgWorldMapId capturedTarget = entry.MapId;
                Button travelBtn = SpawnRegionRow(
                    "RegionRow_" + entry.MapId,
                    i,
                    rowHeight,
                    rowSpacing,
                    entry.DisplayNameZh,
                    rowDetail,
                    isCurrent ? RpgUiTheme.CardAccentColor : RpgUiTheme.CardInkColor,
                    btnLabel,
                    hasDirectRoute && !encounterActive,
                    () => HandleTravelClicked(currentMap, quotedRestoreRevision, capturedTarget),
                    out Text detailText);

                _travelButtons[entry.MapId] = travelBtn;
                _rowDetailBindings.Add(new RegionRowDetailBinding(
                    detailText,
                    entry.Reputation.FactionNameZh,
                    entry.Reputation.RankNameZh,
                    entry.ClaimedBounties,
                    entry.TotalBounties));
                Text travelBtnText = travelBtn.GetComponentInChildren<Text>(true);
                if (travelBtnText != null)
                {
                    _travelActionCaptions[travelBtnText] = new TravelActionCaption(btnKey, btnTravelMinutes);
                }
            }
            if (keepFocus && (!hadCloseFocus || !CanInvoke(_closeButton)))
                FocusAvailableAction(system, selectedRegion, hadRestFocus);
        }

        private bool IsPanelSelection(GameObject selected) =>
            selected != null && _rootObject != null && selected.transform.IsChildOf(_rootObject.transform);

        private void FocusAvailableAction(EventSystem system, RpgWorldMapId? preferredRegion, bool preferRest)
        {
            if (system == null || system.alreadySelecting || !IsVisible)
                return;
            Button next = null;
            if (preferRest && CanInvoke(_campRestButton))
                next = _campRestButton;
            else if (preferredRegion.HasValue && _travelButtons.TryGetValue(preferredRegion.Value, out var preferred) &&
                CanInvoke(preferred))
                next = preferred;

            if (next == null)
                foreach (var entry in _lastAtlasSummary.Entries)
                    if (_travelButtons.TryGetValue(entry.MapId, out var route) && CanInvoke(route))
                    {
                        next = route;
                        break;
                    }

            if (next == null && CanInvoke(_campRestButton))
                next = _campRestButton;
            if (next == null && CanInvoke(_closeButton))
                next = _closeButton;
            system.SetSelectedGameObject(next != null ? next.gameObject : null);
        }

        private void RestoreOutsideFocus()
        {
            var system = EventSystem.current;
            if (system != null && !system.alreadySelecting && IsPanelSelection(system.currentSelectedGameObject))
            {
                GameObject previous = _focusBeforeOpen;
                var selectable = previous != null ? previous.GetComponent<Selectable>() : null;
                system.SetSelectedGameObject(selectable != null && selectable.isActiveAndEnabled &&
                    selectable.IsInteractable() && !IsPanelSelection(previous) ? previous : null);
            }
            _focusBeforeOpen = null;
        }

        private bool RejectEncounterAction()
        {
            if (!_bootstrapper.Driver.Facade.Session.Host.Bridge.IsInDangerEncounter)
            {
                return false;
            }

            Refresh();
            return true;
        }

        private bool RejectStaleTravelOrigin(RpgWorldMapId quotedOrigin, ulong quotedRestoreRevision)
        {
            if (_bootstrapper.Driver.Facade.CurrentMapId == quotedOrigin &&
                _bootstrapper.SaveRestoreRevision == quotedRestoreRevision)
            {
                return false;
            }

            SetStatusBanner(StatusBannerKind.StaleTravel);
            Refresh();
            return true;
        }

        private void HandleTravelClicked(RpgWorldMapId quotedOrigin, ulong quotedRestoreRevision, RpgWorldMapId targetMap)
        {
            if (IsDisposed || _bootstrapper.IsDisposed || RejectEncounterAction() ||
                RejectStaleTravelOrigin(quotedOrigin, quotedRestoreRevision))
            {
                return;
            }

            if (RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                _bootstrapper, targetMap, out RpgMapRegionTravelResult travel))
            {
                SetStatusBanner(StatusBannerKind.Raw, travel.ArrivalBannerZh);
                Refresh();
            }
        }

        private bool RejectStaleCampOrigin()
        {
            if (_bootstrapper.Driver.Facade.CurrentMapId == _displayedMapId &&
                _bootstrapper.SaveRestoreRevision == _displayedRestoreRevision)
            {
                return false;
            }

            SetStatusBanner(StatusBannerKind.StaleRest);
            Refresh();
            return true;
        }

        private void HandleCampRestClicked()
        {
            if (IsDisposed || _bootstrapper.IsDisposed || RejectEncounterAction() || RejectStaleCampOrigin())
            {
                return;
            }

            RpgMapCampHavenSummary summary = _campHaven.RestAndSyncCampHaven(_bootstrapper);
            LastCampSaveJson = summary.SaveSnapshotJson;
            // Empty means the authoritative service rejected the rest. Do
            // not play recovery on a blocked/stale tap or infer rest from a
            // successful storage write (rest and autosave are independent).
            if (!string.IsNullOrWhiteSpace(summary.SaveSnapshotJson))
            {
                _campRestFeedbackPending = true;
                _restedMap = summary.MapId;
                _restedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            }
            // Commit the rested world through the same slot manager as the save menu.
            // An exported JSON snapshot alone is not a loadable checkpoint.
            if (_saveSlotManager.TryAutoSave(_bootstrapper, out _, out string error))
                SetStatusBanner(StatusBannerKind.RestSaved, summary.SummaryZh);
            else
                SetStatusBanner(StatusBannerKind.RestSaveFailed, error);
            Refresh();
        }

        private void PresentCampRestFeedback()
        {
            if (!_campRestFeedbackPending)
                return;
            _campRestFeedbackPending = false;
            RpgWorldMapId map = _restedMap;
            ulong revision = _restedRestoreRevision;
            bool SameWorld() => !IsDisposed && !_bootstrapper.IsDisposed &&
                _bootstrapper.SaveRestoreRevision == revision &&
                _bootstrapper.Driver.Facade.CurrentMapId == map;
            if (!SameWorld())
                return;

            // The atlas covers the player. Present the collected feedback
            // in exploration only when the atlas is dismissed.
            var driver = _bootstrapper.Driver;
            if (_restEffect == null)
                _restEffect = RpgLiveInnRestRecoveryZzzOverhaul.CreateForWorld(driver.transform);
            _restEffect.TriggerRestRecovery(driver.Facade.Session.Host.PlayerPosition, stillInOrigin: SameWorld);
        }

        private Button SpawnRegionRow(
            string name,
            int index,
            float height,
            float spacing,
            string title,
            string detail,
            Color titleColor,
            string buttonLabel,
            bool interactable,
            Action onClick,
            out Text detailTextOut)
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
            rowImage.color = new Color(0.12f, 0.15f, 0.20f, 0.88f);
            rowImage.raycastTarget = false;

            Text titleText = CreateText(
                rowGo.transform,
                "Title",
                new Vector2(0.02f, 0.54f), new Vector2(0.72f, 0.96f),
                18, TextAnchor.MiddleLeft,
                titleColor);
            titleText.fontStyle = FontStyle.Bold;
            titleText.text = title;

            Text detailText = CreateText(
                rowGo.transform,
                "Detail",
                new Vector2(0.02f, 0.05f), new Vector2(0.72f, 0.50f),
                16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.89f, 0.94f, 1f));
            detailText.text = detail;

            Button btn = CreateActionButton(
                rowGo.transform,
                "TravelButton",
                new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f),
                buttonLabel,
                interactable,
                onClick);

            if (_portrait)
                LayoutRegionRow(rowGo, index, true);
            RpgLiveUiArtSkinOverhaul.SkinButton(btn);
            detailTextOut = detailText;
            _spawnedRows.Add(rowGo);
            return btn;
        }

        private bool CanReceiveInput()
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled && !_bootstrapper.IsDisposed;
        }

        private bool CanInvoke(Button btn)
        {
            return CanReceiveInput() && btn != null &&
                btn.isActiveAndEnabled && btn.gameObject.activeInHierarchy && btn.IsInteractable();
        }

        private void ClearRows()
        {
            foreach (Button button in _travelButtons.Values)
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }

            _travelButtons.Clear();
            _travelActionCaptions.Clear();
            _rowDetailBindings.Clear();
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

            RestoreOutsideFocus();
            _disposed = true;
            RpgUiLocalization.Changed -= RefreshActionLabels;
            _closeRequested = false;
            Canvas.preWillRenderCanvases -= RefreshLiveViewport;
            _visible = false;
            ClearRows();
            _campRestFeedbackPending = false;
            if (_restEffect != null)
                _restEffect.DestroyWorldOwned();
            if (_campRestButton != null)
            {
                _campRestButton.onClick.RemoveAllListeners();
            }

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
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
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
            Action onClick)
        {
            Color fill = interactable
                ? new Color(0.22f, 0.30f, 0.38f, 0.95f)
                : new Color(0.16f, 0.18f, 0.21f, 0.70f);
            Color ink = interactable
                ? new Color(0.98f, 0.90f, 0.56f, 1f)
                : new Color(0.58f, 0.60f, 0.64f, 1f);
            Button btn = RpgUiTheme.CreateButton(
                parent, name, Vector2.zero, Vector2.zero, 16, out Text text, fill, ink);
            RectTransform rect = btn.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            text.gameObject.name = "Text";
            text.text = label;
            RpgCjkText.FollowTextSize(text);
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    if (CanInvoke(btn))
                        onClick();
                });
            }

            return btn;
        }
    }
}
