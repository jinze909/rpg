using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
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
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private static readonly Vector2 LegacyModalSize = new Vector2(940f, 560f);
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        // CanvasScaler uses 1280x720 Expand (scale = 0.25 at 320px width), so 180u >= 45.0px.
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private const float NarrowPortraitDefaultRowsAnchorMinY = 0.190f;
        private const float NarrowPortraitDefaultRowsAnchorMaxY = 0.615f;

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldSupplyUseService _supplyUseService;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _summaryBannerRect;
        private readonly RectTransform _rowsRect;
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
        private readonly List<LegRowBinding> _legRowBindings = new List<LegRowBinding>();

        private readonly struct LegRowBinding
        {
            public readonly Text Label;
            public readonly int LegNumber;
            public readonly RpgMapItineraryLeg Leg;

            public LegRowBinding(Text label, int legNumber, RpgMapItineraryLeg leg)
            {
                Label = label;
                LegNumber = legNumber;
                Leg = leg;
            }
        }
        private RpgWorldMapId _selectedDestination;
        private RpgMapTravelItinerary _lastItinerary;
        private RpgMapProvisioningPlan _lastProvisioningPlan;
        private RpgMapProvisioningReceipt _lastProvisioningReceipt;
        private string _displayedOriginNameZh = string.Empty;
        private bool _hasDisplayedItinerary;
        private string _feedbackKey;
        private float _lastElapsedSeconds;
        private GameObject _focusBeforeOpen;
        private bool _visible;
        private bool _disposed;
        private bool _isNarrowPortraitLayout;
        private float _narrowPortraitRowsAnchorMinY = NarrowPortraitDefaultRowsAnchorMinY;
        private float _narrowPortraitRowsAnchorMaxY = NarrowPortraitDefaultRowsAnchorMaxY;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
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
                ? RpgWorldMapId.EchoWell
                : RpgWorldMapId.MineCamp;
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapTravelItineraryHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 76;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "ItineraryModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = modal.GetComponent<RectTransform>();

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
            _summaryBannerRect = bannerRect;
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
            SetLocalizedFeedback("map.itinerary.panel.intro");

            var rowsGo = new GameObject("ItineraryLegRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            var rowsRect = rowsGo.GetComponent<RectTransform>();
            rowsRect.anchorMin = new Vector2(0.04f, 0.16f);
            rowsRect.anchorMax = new Vector2(0.96f, 0.60f);
            rowsRect.offsetMin = Vector2.zero;
            rowsRect.offsetMax = Vector2.zero;
            _rowsRect = rowsRect;
            _rowContainer = rowsGo.transform;

            _autoProvisionButton = CreateActionButton(
                modal.transform, "AutoProvisionItineraryButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.38f, 0.13f),
                RpgUiLocalization.Get("map.itinerary.panel.button.provision"), _font,
                HandleAutoProvisionClicked);
            _autoProvisionButtonLabel = _autoProvisionButton.GetComponentInChildren<Text>();

            _departFirstLegButton = CreateActionButton(
                modal.transform, "DepartFirstLegButton",
                new Vector2(0.40f, 0.05f), new Vector2(0.72f, 0.13f),
                RpgUiLocalization.Get("map.itinerary.panel.button.depart"), _font,
                HandleDepartFirstLegClicked);

            _closeButton = CreateActionButton(
                modal.transform, "CloseItineraryButton",
                new Vector2(0.74f, 0.05f), new Vector2(0.96f, 0.13f),
                RpgUiLocalization.Get("map.itinerary.panel.button.close"), _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });

            ApplyLayoutForViewportAspect(ResolveLiveViewportAspect(), refreshRows: false);
            _visible = false;
            _rootObject.SetActive(false);
            Refresh(0f);
            RpgUiLocalization.Changed += RefreshTravelActionCopy;
        }

        private void RefreshTravelActionCopy()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return;

            // Keep the route, stale-quote guards, enabled states and controller focus intact.
            _departFirstLegButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.itinerary.panel.button.depart");
            _closeButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.itinerary.panel.button.close");
            RefreshAutoProvisionButtonCopy();
            RefreshHeaderCopy();
            RefreshSummaryBannerCopy();
            RefreshFeedbackCopy();
            RefreshLegRowCopy();
        }

        private void RefreshLegRowCopy()
        {
            for (int i = 0; i < _legRowBindings.Count; i++)
            {
                LegRowBinding binding = _legRowBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = FormatLegRowCopy(binding.LegNumber, binding.Leg);
                }
            }
        }

        private static string FormatLegRowCopy(int legNumber, RpgMapItineraryLeg leg) =>
            string.Format(RpgUiLocalization.Get("map.itinerary.panel.leg"),
                legNumber,
                leg.Route.RouteNameZh,
                leg.Route.TravelMinutesInGame,
                LocalizedRiskLabel(leg.DestinationRiskLevel)) + "\n" +
            leg.Route.FlavorNoteZh;

        private void SetLocalizedFeedback(string key)
        {
            _feedbackKey = key;
            RefreshFeedbackCopy();
        }

        private void SetRawFeedback(string text)
        {
            _feedbackKey = null;
            if (_feedbackText != null)
            {
                _feedbackText.text = text ?? string.Empty;
            }
        }

        private void RefreshFeedbackCopy()
        {
            if (_feedbackText == null || string.IsNullOrEmpty(_feedbackKey))
            {
                return;
            }

            _feedbackText.text = RpgUiLocalization.Get(_feedbackKey);
        }

        private void RefreshAutoProvisionButtonCopy()
        {
            UpdateAutoProvisionButtonFit();
            if (_autoProvisionButtonLabel == null)
            {
                return;
            }

            if (_autoProvisionButton.interactable)
            {
                // Use the quote already displayed, not a newly computed price.
                _autoProvisionButtonLabel.text = CurrentProvisioningCostCaption();
            }
            else if (_hasDisplayedItinerary)
            {
                _autoProvisionButtonLabel.text =
                    RpgMapCampProvisioningService.FormatPlanBreakdownLocalized(_lastProvisioningPlan);
            }
        }

        private void UpdateAutoProvisionButtonFit()
        {
            if (_autoProvisionButtonLabel == null)
            {
                return;
            }

            bool englishBreakdown = !_autoProvisionButton.interactable &&
                RpgUiLocalization.Language == RpgUiLocalization.English;
            _autoProvisionButtonLabel.fontSize = _isNarrowPortraitLayout
                ? (englishBreakdown ? 36 : 44)
                : (englishBreakdown ? 11 : 16);
        }

        private void RefreshHeaderCopy()
        {
            if (_headerText == null)
                return;

            UpdateHeaderFit();
            if (string.IsNullOrEmpty(_displayedOriginNameZh))
                return;

            _headerText.text = string.Format(
                RpgUiLocalization.Get("map.itinerary.panel.header"),
                _displayedOriginNameZh);
        }

        private void UpdateHeaderFit()
        {
            // The full English title is wider; keep its single line inside the portrait header.
            _headerText.fontSize = !_isNarrowPortraitLayout ? 20
                : RpgUiLocalization.Language == RpgUiLocalization.English ? 36 : 52;
        }

        private void RefreshSummaryBannerCopy()
        {
            UpdateSummaryBannerFit();
            if (_summaryBannerText == null || !_hasDisplayedItinerary)
            {
                return;
            }

            _summaryBannerText.text = FormatSummaryBannerCopy(_lastItinerary);
        }

        private void UpdateSummaryBannerFit()
        {
            if (_summaryBannerText == null)
            {
                return;
            }

            bool english = RpgUiLocalization.Language == RpgUiLocalization.English;
            _summaryBannerText.fontSize = _isNarrowPortraitLayout
                ? (english ? 34 : 42)
                : (english ? 14 : 16);
        }

        private static string FormatSummaryBannerCopy(RpgMapTravelItinerary itinerary)
        {
            if (!itinerary.IsReachable)
            {
                return RpgUiLocalization.Get(
                    TryResolveMapNameZh(itinerary.OriginMapId, out _) &&
                    TryResolveMapNameZh(itinerary.DestinationMapId, out _)
                        ? "map.itinerary.unreachable"
                        : "map.itinerary.no_path");
            }

            if (itinerary.OriginMapId == itinerary.DestinationMapId)
            {
                string destNameZh = TryResolveMapNameZh(itinerary.DestinationMapId, out string name)
                    ? name
                    : itinerary.DestinationMapId.ToString();
                return string.Format(
                    RpgUiLocalization.Get("map.itinerary.already_there"),
                    destNameZh);
            }

            string originNameZh = TryResolveMapNameZh(itinerary.OriginMapId, out string oName)
                ? oName
                : itinerary.OriginMapId.ToString();
            string targetNameZh = TryResolveMapNameZh(itinerary.DestinationMapId, out string dName)
                ? dName
                : itinerary.DestinationMapId.ToString();
            string summary = string.Format(
                RpgUiLocalization.Get("map.itinerary.summary.shortest"),
                originNameZh,
                targetNameZh,
                itinerary.HopCount,
                itinerary.TotalTravelMinutesInGame,
                LocalizedRiskLabel(itinerary.HighestRiskLevel));
            if (itinerary.RecommendCampfireStop)
            {
                summary = string.Format(
                    RpgUiLocalization.Get("map.itinerary.summary.campfire_rest"),
                    summary);
            }

            return summary;
        }

        private static bool TryResolveMapNameZh(RpgWorldMapId mapId, out string displayNameZh)
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i].MapId == mapId)
                {
                    displayNameZh = specs[i].DisplayNameZh;
                    return true;
                }
            }

            displayNameZh = string.Empty;
            return false;
        }

        private static string LocalizedRiskLabel(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return RpgUiLocalization.Get("map.weather.risk.hazardous");
                case RpgMapTravelRiskLevel.Caution:
                    return RpgUiLocalization.Get("map.weather.risk.caution");
                case RpgMapTravelRiskLevel.StealthAdvantage:
                    return RpgUiLocalization.Get("map.weather.risk.stealth");
                case RpgMapTravelRiskLevel.Safe:
                default:
                    return RpgUiLocalization.Get("map.weather.risk.safe");
            }
        }

        private string CurrentProvisioningCostCaption() =>
            string.Format(RpgUiLocalization.Get("map.itinerary.panel.button.provision_cost"),
                _lastProvisioningPlan.TotalRequiredSaltSilver);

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
            ApplyLayoutForViewportAspect(ResolveLiveViewportAspect(), refreshRows: false);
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
            bool changed = narrowPortrait != _isNarrowPortraitLayout;
            Vector2 previousModalSize = _modalRect.sizeDelta;
            _isNarrowPortraitLayout = narrowPortrait;

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            if (narrowPortrait)
            {
                Vector2 modalSize = ResolveNarrowPortraitModalSize(viewportAspect);
                _modalRect.sizeDelta = modalSize;
                float safeModalHeight = Mathf.Max(1f, modalSize.y);
                float destBtnHeight = Mathf.Max(0.060f, NarrowPortraitMinTouchTargetHeight / safeModalHeight);
                float destRow0MaxY = 0.934f;
                float destRow0MinY = destRow0MaxY - destBtnHeight;
                float destRow1MaxY = destRow0MinY - 0.008f;
                float destRow1MinY = destRow1MaxY - destBtnHeight;
                float summaryMaxY = destRow1MinY - 0.008f;
                float summaryMinY = summaryMaxY - 0.092f;
                float feedbackMaxY = summaryMinY - 0.006f;
                float feedbackMinY = feedbackMaxY - 0.052f;

                float actionBtnHeight = Mathf.Max(0.070f, NarrowPortraitMinTouchTargetHeight / safeModalHeight);
                float bottomActionMinY = 0.018f;
                float bottomActionMaxY = bottomActionMinY + actionBtnHeight;
                float provisionMinY = bottomActionMaxY + 0.008f;
                float provisionMaxY = provisionMinY + actionBtnHeight;
                float rowsMinY = provisionMaxY + 0.010f;
                float rowsMaxY = feedbackMinY - 0.008f;
                _narrowPortraitRowsAnchorMinY = rowsMinY;
                _narrowPortraitRowsAnchorMaxY = rowsMaxY;

                SetRectAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.942f), new Vector2(0.96f, 0.986f));
                UpdateHeaderFit();

                for (int i = 0; i < specs.Count; i++)
                {
                    if (!_destinationButtons.TryGetValue(specs[i].MapId, out Button btn))
                    {
                        continue;
                    }

                    int row = i / 2;
                    int col = i % 2;
                    float xMin = col == 0 ? 0.04f : 0.51f;
                    float xMax = col == 0 ? 0.49f : 0.96f;
                    float yMax = row == 0 ? destRow0MaxY : destRow1MaxY;
                    float yMin = row == 0 ? destRow0MinY : destRow1MinY;
                    SetButtonLayout(btn, new Vector2(xMin, yMin), new Vector2(xMax, yMax), 44);
                }

                SetRectAnchors(_summaryBannerRect, new Vector2(0.04f, summaryMinY), new Vector2(0.96f, summaryMaxY));
                UpdateSummaryBannerFit();

                SetRectAnchors(_feedbackText.rectTransform, new Vector2(0.04f, feedbackMinY), new Vector2(0.96f, feedbackMaxY));
                _feedbackText.fontSize = 40;

                SetRectAnchors(_rowsRect, new Vector2(0.04f, rowsMinY), new Vector2(0.96f, rowsMaxY));

                SetButtonLayout(_autoProvisionButton, new Vector2(0.04f, provisionMinY), new Vector2(0.96f, provisionMaxY), 44);
                UpdateAutoProvisionButtonFit();
                SetButtonLayout(_departFirstLegButton, new Vector2(0.04f, bottomActionMinY), new Vector2(0.49f, bottomActionMaxY), 44);
                SetButtonLayout(_closeButton, new Vector2(0.51f, bottomActionMinY), new Vector2(0.96f, bottomActionMaxY), 44);
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetRectAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                UpdateHeaderFit();

                float width = specs.Count > 0 ? 0.92f / specs.Count : 0.92f;
                for (int i = 0; i < specs.Count; i++)
                {
                    if (!_destinationButtons.TryGetValue(specs[i].MapId, out Button btn))
                    {
                        continue;
                    }

                    float xMin = 0.04f + (i * width) + 0.004f;
                    float xMax = 0.04f + ((i + 1) * width) - 0.004f;
                    SetButtonLayout(btn, new Vector2(xMin, 0.80f), new Vector2(xMax, 0.88f), 16);
                }

                SetRectAnchors(_summaryBannerRect, new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.78f));
                UpdateSummaryBannerFit();

                SetRectAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.68f));
                _feedbackText.fontSize = 16;

                SetRectAnchors(_rowsRect, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.60f));

                SetButtonLayout(_autoProvisionButton, new Vector2(0.04f, 0.05f), new Vector2(0.38f, 0.13f), 16);
                UpdateAutoProvisionButtonFit();
                SetButtonLayout(_departFirstLegButton, new Vector2(0.40f, 0.05f), new Vector2(0.72f, 0.13f), 16);
                SetButtonLayout(_closeButton, new Vector2(0.74f, 0.05f), new Vector2(0.96f, 0.13f), 16);
            }

            bool modalSizeChanged = _modalRect.sizeDelta != previousModalSize;
            if (refreshRows && (changed || modalSizeChanged) && !_bootstrapper.IsDisposed)
            {
                Refresh(_lastElapsedSeconds);
            }
        }

        private static Vector2 ResolveNarrowPortraitModalSize(float viewportAspect)
        {
            // This canvas uses a 1280x720 Expand reference. In portrait, width
            // determines the scale factor, so the logical viewport height is
            // 1280 / aspect. Keep the modal inside 90% of that height, capped
            // for very tall phones so the route remains a compact planning view.
            float logicalViewportHeight = NarrowPortraitReferenceWidth / viewportAspect;
            float modalHeight = Mathf.Min(
                NarrowPortraitMaxModalHeight,
                logicalViewportHeight * NarrowPortraitModalHeightFraction);
            return new Vector2(NarrowPortraitModalWidth, modalHeight);
        }

        private static float FitPortraitRowHeight(
            float preferredHeight, float spacing, int rowCount, float modalHeight, float rowsHeightFraction)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            float maxHeight = Mathf.Max(0.1f, rowsHeightFraction) * modalHeight;
            float totalHeight = (rowCount * preferredHeight) + ((rowCount - 1) * spacing);
            if (totalHeight <= maxHeight)
            {
                return preferredHeight;
            }

            return Mathf.Floor((maxHeight - ((rowCount - 1) * spacing)) / rowCount);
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
            Text text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.fontSize = fontSize;
            }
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

            _displayedOriginNameZh = facade.Session.Host.Layout.Spec.DisplayNameZh;
            _hasDisplayedItinerary = true;
            RefreshHeaderCopy();
            _summaryBannerImage.color = ResolveRiskColor(_lastItinerary.HighestRiskLevel);
            RefreshSummaryBannerCopy();

            UpdateDestinationHighlights();

            bool needsProvisioning = _lastProvisioningPlan.Lines.Count > 0;
            _autoProvisionButton.interactable = needsProvisioning;
            SetButtonColor(_autoProvisionButton, needsProvisioning);
            RefreshAutoProvisionButtonCopy();

            bool canDepart = _lastItinerary.IsReachable && _lastItinerary.HopCount > 0;
            _departFirstLegButton.interactable = canDepart;
            SetButtonColor(_departFirstLegButton, canDepart);

            float spacing = _isNarrowPortraitLayout ? 24f : 8f;
            float rowHeight = _isNarrowPortraitLayout
                ? FitPortraitRowHeight(
                    320f,
                    spacing,
                    _lastItinerary.Legs.Count,
                    _modalRect.sizeDelta.y,
                    _narrowPortraitRowsAnchorMaxY - _narrowPortraitRowsAnchorMinY)
                : 70f;
            for (int i = 0; i < _lastItinerary.Legs.Count; i++)
            {
                RpgMapItineraryLeg leg = _lastItinerary.Legs[i];
                string line = FormatLegRowCopy(i + 1, leg);
                Color rowColor = leg.DestinationRiskLevel == RpgMapTravelRiskLevel.Hazardous
                    ? new Color(0.32f, 0.14f, 0.16f, 0.92f)
                    : new Color(0.13f, 0.15f, 0.21f, 0.90f);

                Text rowLabel = SpawnInfoRow("LegRow_" + i + "_" + leg.Route.RouteId, i, rowHeight, spacing, line, rowColor);
                _legRowBindings.Add(new LegRowBinding(rowLabel, i + 1, leg));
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
            RpgUiLocalization.Changed -= RefreshTravelActionCopy;
            _visible = false;
            ClearRows();
            foreach (Button btn in _destinationButtons.Values)
            {
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                }
            }

            _destinationButtons.Clear();
            if (_autoProvisionButton != null)
            {
                _autoProvisionButton.onClick.RemoveAllListeners();
            }

            if (_departFirstLegButton != null)
            {
                _departFirstLegButton.onClick.RemoveAllListeners();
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
                SetLocalizedFeedback("map.itinerary.panel.feedback.origin_changed_quote");
                Refresh(_lastElapsedSeconds);
                return;
            }

            var livePlan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                _bootstrapper, _selectedDestination, _lastElapsedSeconds, _supplyUseService);
            if (!MatchesProvisioningQuote(_lastProvisioningPlan, livePlan))
            {
                SetLocalizedFeedback("map.itinerary.panel.feedback.stock_changed_quote");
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

            SetRawFeedback(_lastProvisioningReceipt.SummaryZh);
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
                SetLocalizedFeedback("map.itinerary.panel.feedback.origin_changed_route");
                Refresh(_lastElapsedSeconds);
                return;
            }

            if (RpgMapWorldAtlasPortalService.TryTravelToConnectedRegion(
                _bootstrapper,
                firstLeg.Route.ToMap,
                out RpgMapRegionTravelResult result))
            {
                SetRawFeedback(result.ArrivalBannerZh);
            }
            else
            {
                SetLocalizedFeedback("map.itinerary.panel.feedback.cannot_depart");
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

        private Text SpawnInfoRow(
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
                _font, _isNarrowPortraitLayout ? 42 : 16, TextAnchor.MiddleLeft,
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
            _legRowBindings.Clear();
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
                font, 16, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            return btn;
        }
    }
}
