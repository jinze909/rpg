using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Interactive UGUI Multi-Hop Cross-Region Travel Itinerary modal panel bound to
    /// RpgMapSceneBootstrapper, RpgMapFastTravelItineraryService,
    /// RpgMapCampProvisioningService, and RpgMapWorldAtlasPortalService.
    /// Lets players pick any of the 4 world-map maps, inspect the shortest-time multi-hop
    /// route and per-leg weather risks, auto-provision route supplies in one click
    /// (respecting active timed supply buffs), and depart along the first hop with
    /// parent CanvasGroup interactability guards and zero-leak cleanup.
    /// </summary>
    public sealed class RpgMapTravelItineraryHudPanel : IDisposable
    {
        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldSupplyUseService _supplyUseService;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Image _summaryBannerImage;
        private readonly Text _summaryBannerText;
        private readonly Text _feedbackText;
        private readonly Dictionary<RpgWorldMapId, Button> _destinationButtons =
            new Dictionary<RpgWorldMapId, Button>();
        private readonly Button _autoProvisionButton;
        private readonly Text _autoProvisionButtonLabel;
        private readonly Button _departFirstLegButton;
        private readonly Button _closeButton;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private RpgWorldMapId _selectedDestination;
        private RpgMapTravelItinerary _lastItinerary;
        private RpgMapProvisioningPlan _lastProvisioningPlan;
        private RpgMapProvisioningReceipt _lastProvisioningReceipt;
        private float _lastElapsedSeconds;
        private GameObject _focusBeforeOpen;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public RpgWorldMapId SelectedDestination => _selectedDestination;
        public RpgMapTravelItinerary LastItinerary => _lastItinerary;
        public RpgMapProvisioningPlan LastProvisioningPlan => _lastProvisioningPlan;
        public RpgMapProvisioningReceipt LastProvisioningReceipt => _lastProvisioningReceipt;
        public int DisplayedLegRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string SummaryBannerText => _summaryBannerText != null ? _summaryBannerText.text : string.Empty;
        public string FeedbackText => _feedbackText != null ? _feedbackText.text : string.Empty;

        public RpgMapTravelItineraryHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _supplyUseService = supplyUseService;
            _selectedDestination = _bootstrapper.Driver.Facade.CurrentMapId == RpgWorldMapId.MineCamp
                ? RpgWorldMapId.Soundwell
                : RpgWorldMapId.MineCamp;
            _font = ResolveUiFont();

            _rootObject = new GameObject("MapTravelItineraryHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 76;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            SoundwellUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "ItineraryModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(940f, 560f),
                new Color(0.08f, 0.09f, 0.12f, 0.96f));

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 20, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.89f, 0.60f, 1f));

            BuildDestinationButtons(modal.transform);

            GameObject bannerBox = CreateBox(
                modal.transform,
                "SummaryBannerBox",
                new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.78f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.28f, 0.22f, 0.94f));
            var bannerRect = bannerBox.GetComponent<RectTransform>();
            bannerRect.offsetMin = Vector2.zero;
            bannerRect.offsetMax = Vector2.zero;
            _summaryBannerImage = bannerBox.GetComponent<Image>();

            _summaryBannerText = CreateText(
                bannerBox.transform,
                "SummaryBannerLabel",
                new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f),
                _font, 16, TextAnchor.MiddleLeft,
                Color.white);

            _feedbackText = CreateText(
                modal.transform,
                "FeedbackLabel",
                new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.68f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));
            _feedbackText.text = "选择目标区域查看最优多跳路线、耗时与沿途天时风险。";

            var rowsGo = new GameObject("ItineraryLegRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.anchorMin = new Vector2(0.04f, 0.16f);
            rowsRect.anchorMax = new Vector2(0.96f, 0.60f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _autoProvisionButton = CreateActionButton(
                modal.transform, "AutoProvisionItineraryButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.38f, 0.13f),
                "按行程一键整备", _font,
                HandleAutoProvisionClicked);
            _autoProvisionButtonLabel = _autoProvisionButton.GetComponentInChildren<Text>();

            _departFirstLegButton = CreateActionButton(
                modal.transform, "DepartFirstLegButton",
                new Vector2(0.40f, 0.05f), new Vector2(0.72f, 0.13f),
                "沿首段路线启程", _font,
                HandleDepartFirstLegClicked);

            _closeButton = CreateActionButton(
                modal.transform, "CloseItineraryButton",
                new Vector2(0.74f, 0.05f), new Vector2(0.96f, 0.13f),
                "关闭行程规划", _font,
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
            Refresh(0f);
        }

        public bool Show(RpgWorldMapId? destination = null, float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (destination.HasValue && !_destinationButtons.ContainsKey(destination.Value)))
            {
                return false;
            }

            if (destination.HasValue)
            {
                _selectedDestination = destination.Value;
            }

            var events = EventSystem.current;
            bool opening = !_visible;
            if (opening)
                _focusBeforeOpen = events != null ? events.currentSelectedGameObject : null;
            _visible = true;
            _rootObject.SetActive(true);
            Refresh(elapsedSeconds);
            if (opening)
                FocusDestination(events);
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

        public bool TrySelectDestination(RpgWorldMapId destination)
        {
            if (!_destinationButtons.TryGetValue(destination, out Button btn) || !CanClick(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TryClickAutoProvision()
        {
            if (!CanClick(_autoProvisionButton))
            {
                return false;
            }

            _autoProvisionButton.onClick.Invoke();
            return true;
        }

        public bool TryClickDepartFirstLeg()
        {
            if (!CanClick(_departFirstLegButton))
            {
                return false;
            }

            _departFirstLegButton.onClick.Invoke();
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

            var eventsBeforeRefresh = EventSystem.current;
            bool hadPanelFocus = eventsBeforeRefresh != null &&
                IsPanelSelection(eventsBeforeRefresh.currentSelectedGameObject);
            ClearRows();
            _lastElapsedSeconds = elapsedSeconds;

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId origin = facade.CurrentMapId;
            _lastItinerary = RpgMapFastTravelItineraryService.PlanShortestItinerary(
                origin,
                _selectedDestination,
                facade.Atmosphere);
            _lastProvisioningPlan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                _bootstrapper,
                _selectedDestination,
                _lastElapsedSeconds,
                _supplyUseService);

            _headerText.text = "【四境多跳行程规划】当前位置：" + facade.Session.Host.Layout.Spec.DisplayNameZh;
            _summaryBannerImage.color = ResolveRiskColor(_lastItinerary.HighestRiskLevel);
            _summaryBannerText.text = _lastItinerary.SummaryZh;

            UpdateDestinationHighlights();

            bool needsProvisioning = _lastProvisioningPlan.Lines.Count > 0;
            _autoProvisionButton.interactable = needsProvisioning;
            SetButtonColor(_autoProvisionButton, needsProvisioning);
            if (_autoProvisionButtonLabel != null)
            {
                _autoProvisionButtonLabel.text = needsProvisioning
                    ? "一键整备(" + _lastProvisioningPlan.TotalRequiredSaltSilver + "盐银)"
                    : RpgMapCampProvisioningService.FormatPlanBreakdownZh(_lastProvisioningPlan);
            }

            bool canDepart = _lastItinerary.IsReachable && _lastItinerary.HopCount > 0;
            _departFirstLegButton.interactable = canDepart;
            SetButtonColor(_departFirstLegButton, canDepart);

            const float rowHeight = 70f;
            const float spacing = 8f;
            for (int i = 0; i < _lastItinerary.Legs.Count; i++)
            {
                RpgMapItineraryLeg leg = _lastItinerary.Legs[i];
                string line = "第 " + (i + 1) + " 段：" + leg.Route.RouteNameZh +
                              "（耗时 " + leg.Route.TravelMinutesInGame + " 分钟｜落点风险：" + leg.DestinationRiskLabelZh + "）\n" +
                              leg.Route.FlavorNoteZh;
                Color rowColor = leg.DestinationRiskLevel == RpgMapTravelRiskLevel.Hazardous
                    ? new Color(0.32f, 0.14f, 0.16f, 0.92f)
                    : new Color(0.13f, 0.15f, 0.21f, 0.90f);

                SpawnInfoRow("LegRow_" + i + "_" + leg.Route.RouteId, i, rowHeight, spacing, line, rowColor);
            }

            if (IsVisible)
                RefreshNavigation(eventsBeforeRefresh, hadPanelFocus);
        }

        private bool IsPanelSelection(GameObject selected) => selected != null &&
            _rootObject != null && selected.transform.IsChildOf(_rootObject.transform);

        private Button AvailableDestination()
        {
            if (_destinationButtons.TryGetValue(_selectedDestination, out Button selected) && CanClick(selected))
                return selected;
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
                if (_destinationButtons.TryGetValue(spec.MapId, out Button button) && CanClick(button))
                    return button;
            return CanClick(_closeButton) ? _closeButton : null;
        }

        private void FocusDestination(EventSystem events)
        {
            if (events == null || events.alreadySelecting)
                return;
            Button next = AvailableDestination();
            if (next != null)
                events.SetSelectedGameObject(next.gameObject);
            else if (IsPanelSelection(events.currentSelectedGameObject))
                events.SetSelectedGameObject(null);
        }

        private void RestoreOutsideFocus()
        {
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting && IsPanelSelection(events.currentSelectedGameObject))
            {
                var previous = _focusBeforeOpen != null ? _focusBeforeOpen.GetComponent<Selectable>() : null;
                events.SetSelectedGameObject(previous != null && previous.isActiveAndEnabled &&
                    previous.IsInteractable() && !IsPanelSelection(previous.gameObject)
                        ? previous.gameObject : null);
            }
            _focusBeforeOpen = null;
        }

        private void RefreshNavigation(EventSystem eventsBeforeRefresh, bool hadPanelFocus)
        {
            var destinations = new List<Button>(_destinationButtons.Count);
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
                if (_destinationButtons.TryGetValue(spec.MapId, out Button button) && CanClick(button))
                    destinations.Add(button);

            var actions = new List<Button>(3);
            if (CanClick(_autoProvisionButton)) actions.Add(_autoProvisionButton);
            if (CanClick(_departFirstLegButton)) actions.Add(_departFirstLegButton);
            if (CanClick(_closeButton)) actions.Add(_closeButton);

            Button focusDestination = AvailableDestination();
            for (int i = 0; i < destinations.Count; i++)
            {
                // The rows have a different number of buttons. Map across the
                // rows in visual order and skip actions that cannot run.
                int actionIndex = destinations.Count > 1
                    ? Mathf.RoundToInt(i * (actions.Count - 1f) / (destinations.Count - 1)) : 0;
                SetNavigation(destinations, i, null, actions.Count > 0 ? actions[actionIndex] : null);
            }
            for (int i = 0; i < actions.Count; i++)
                SetNavigation(actions, i, focusDestination == actions[i] ? null : focusDestination, null);

            var events = EventSystem.current;
            GameObject selection = events != null ? events.currentSelectedGameObject : null;
            // UGUI clears selection when a focused Selectable is disabled.
            // If we owned that focus before the refresh, give it back to a
            // safe destination; never steal a new focus outside this panel.
            if ((selection == null && events == eventsBeforeRefresh && hadPanelFocus) ||
                (IsPanelSelection(selection) && !CanClick(selection.GetComponent<Button>())))
                FocusDestination(events);
        }

        private static void SetNavigation(List<Button> row, int index, Button up, Button down)
        {
            row[index].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = index > 0 ? row[index - 1] : null,
                selectOnRight = index + 1 < row.Count ? row[index + 1] : null,
                selectOnUp = up,
                selectOnDown = down,
            };
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RestoreOutsideFocus();
            _disposed = true;
            _visible = false;
            ClearRows();
            _destinationButtons.Clear();
            DestroySafe(_rootObject);
        }

        private bool CanClick(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private void BuildDestinationButtons(Transform parent)
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            float width = specs.Count > 0 ? 0.92f / specs.Count : 0.92f;
            for (int i = 0; i < specs.Count; i++)
            {
                RpgExpandedMapSpec spec = specs[i];
                float xMin = 0.04f + (i * width) + 0.004f;
                float xMax = 0.04f + ((i + 1) * width) - 0.004f;
                RpgWorldMapId captured = spec.MapId;
                Button btn = null;
                btn = CreateActionButton(
                    parent,
                    "Dest_" + spec.MapId,
                    new Vector2(xMin, 0.80f), new Vector2(xMax, 0.88f),
                    spec.DisplayNameZh,
                    _font,
                    () =>
                    {
                        if (!CanClick(btn))
                        {
                            return;
                        }

                        _selectedDestination = captured;
                        Refresh(_lastElapsedSeconds);
                    });
                _destinationButtons[spec.MapId] = btn;
            }
        }

        private void HandleAutoProvisionClicked()
        {
            if (!CanClick(_autoProvisionButton))
            {
                return;
            }

            // A region switch or save import invalidates the displayed camp quote.
            // Replan without purchasing until the player confirms the new origin.
            if (_lastItinerary.OriginMapId != _bootstrapper.Driver.Facade.CurrentMapId)
            {
                _feedbackText.text = "当前位置已变化，整备报价已更新，请确认后重新整备。";
                Refresh(_lastElapsedSeconds);
                return;
            }

            var livePlan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                _bootstrapper, _selectedDestination, _lastElapsedSeconds, _supplyUseService);
            if (!MatchesProvisioningQuote(_lastProvisioningPlan, livePlan))
            {
                _feedbackText.text = "物资或盐银已变化，整备报价已更新，请确认后重新整备。";
                Refresh(_lastElapsedSeconds);
                return;
            }

            _lastProvisioningReceipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                _bootstrapper,
                _selectedDestination,
                allowPartialIfUnderBudget: true,
                elapsedSeconds: _lastElapsedSeconds,
                supplyUseService: _supplyUseService,
                maxBudgetSaltSilver: Math.Min(livePlan.TotalRequiredSaltSilver, livePlan.AvailableSaltSilver));

            _feedbackText.text = _lastProvisioningReceipt.SummaryZh;
            if (_lastProvisioningReceipt.TotalSpentSaltSilver > 0)
            {
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            }

            Refresh(_lastElapsedSeconds);
        }

        private static bool MatchesProvisioningQuote(
            RpgMapProvisioningPlan displayed, RpgMapProvisioningPlan live)
        {
            if (displayed.OriginMapId != live.OriginMapId ||
                displayed.DestinationMapId != live.DestinationMapId ||
                displayed.Itinerary.IsReachable != live.Itinerary.IsReachable ||
                displayed.TotalRequiredSaltSilver != live.TotalRequiredSaltSilver ||
                displayed.AvailableSaltSilver != live.AvailableSaltSilver ||
                displayed.Lines.Count != live.Lines.Count)
                return false;

            // Order is significant: partial purchases follow the priority of
            // the displayed list, not just its total cost.
            for (int i = 0; i < displayed.Lines.Count; i++)
            {
                var a = displayed.Lines[i];
                var b = live.Lines[i];
                if (!string.Equals(a.ItemId, b.ItemId, StringComparison.Ordinal) ||
                    a.Quantity != b.Quantity || a.UnitCostSaltSilver != b.UnitCostSaltSilver)
                    return false;
            }
            return true;
        }

        private void HandleDepartFirstLegClicked()
        {
            if (!CanClick(_departFirstLegButton) || !_lastItinerary.IsReachable || _lastItinerary.Legs.Count == 0)
            {
                return;
            }

            RpgMapItineraryLeg firstLeg = _lastItinerary.Legs[0];
            // A save import or external map switch can invalidate the displayed
            // first leg even when its target is also adjacent to the new map.
            // Refresh the plan, but never turn that stale click into a new trip.
            RpgWorldMapId liveOrigin = _bootstrapper.Driver.Facade.CurrentMapId;
            if (_lastItinerary.OriginMapId != liveOrigin || firstLeg.Route.FromMap != liveOrigin)
            {
                _feedbackText.text = "当前位置已变化，行程已更新，请确认后重新启程。";
                Refresh(_lastElapsedSeconds);
                return;
            }

            if (RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                _bootstrapper,
                firstLeg.Route.ToMap,
                out RpgMapRegionTravelResult result))
            {
                _feedbackText.text = result.ArrivalBannerZh;
            }
            else
            {
                _feedbackText.text = "当前无法启程，请确认未处于危险遭遇战中。";
            }

            Refresh(_lastElapsedSeconds);
        }

        private void UpdateDestinationHighlights()
        {
            foreach (KeyValuePair<RpgWorldMapId, Button> kv in _destinationButtons)
            {
                SetButtonColor(kv.Value, kv.Key == _selectedDestination);
            }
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
                _font, 16, TextAnchor.MiddleLeft,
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
                font, 16, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            return btn;
        }

        private static Font ResolveUiFont()
        {
            // Match the pinned font used by the Chinese world and supply HUDs.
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
