using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Pre-Departure Expedition Readiness &amp; Camp Shopping Checklist
    /// modal panel bound to RpgMapSceneBootstrapper and
    /// RpgMapExpeditionReadinessService. Displays live 0-100 readiness score,
    /// color-coded readiness grade banner, four readiness checks, prioritized missing
    /// camp supplies, one-click auto-restock, remote destination readiness preview,
    /// and cross-region destination auto-provisioning (with optional Salt-Silver
    /// budget cap, safest-route planning &amp; itemized breakdown) via
    /// RpgMapCampProvisioningService with parent CanvasGroup interactability
    /// guards and zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapExpeditionReadinessHudPanel : IDisposable
    {
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private const float NarrowPortraitFooterBottomAnchorY = 0.022f;
        private const float NarrowPortraitButtonMinAnchorHeight = 0.058f;
        private const float NarrowPortraitButtonGapAnchor = 0.012f;
        private const float NarrowPortraitRowsBottomGapAnchor = 0.015f;
        private const float NarrowPortraitDefaultRowsAnchorMinY = 0.165f;
        private const float NarrowPortraitRowsAnchorMaxY = 0.630f;
        private static readonly Vector2 LegacyModalSize = new Vector2(760f, 500f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldSupplyUseService _supplyUseService;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly RectTransform _gradeBannerRect;
        private readonly Image _gradeBannerImage;
        private readonly Text _gradeBannerText;
        // Heading, feedback banners, checklist rows, and action button labels
        // follow the active UI language.
        private readonly Text _feedbackText;
        private readonly Button _buyRecommendedButton;
        private readonly Button _refreshButton;
        private readonly Button _closeButton;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<CheckRowBinding> _checkRowBindings = new List<CheckRowBinding>();

        private readonly struct CheckRowBinding
        {
            public readonly Text Label;
            public readonly bool Ready;
            public readonly string Key;

            public CheckRowBinding(Text label, bool ready, string key)
            {
                Label = label;
                Ready = ready;
                Key = key;
            }
        }
        private RpgMapExpeditionReadinessReport _lastReport;
        private RpgMapProvisioningReceipt _lastProvisioningReceipt;
        private RpgWorldMapId? _previewTargetMapId;
        private RpgWorldMapId _displayedOriginMapId;
        private int _displayedSaltSilverBalance;
        private bool _displayedRemotePreview;
        private ulong _displayedRestoreRevision;
        private string _feedbackKey;
        private int? _feedbackArg0;
        private int? _feedbackArg1;
        private float _lastElapsedSeconds;
        private float _narrowPortraitRowsAnchorMinY = NarrowPortraitDefaultRowsAnchorMinY;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapExpeditionReadinessReport LastReport => _lastReport;
        public RpgMapProvisioningReceipt LastProvisioningReceipt => _lastProvisioningReceipt;
        public RpgWorldMapId EvaluatedMapId => _lastReport.MapId;
        public bool IsPreviewingRemoteMap =>
            !IsDisposed && !_bootstrapper.IsDisposed &&
            _previewTargetMapId.HasValue &&
            _previewTargetMapId.Value != _bootstrapper.Driver.Facade.CurrentMapId;
        public int DisplayedRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string GradeBannerText => _gradeBannerText != null ? _gradeBannerText.text : string.Empty;
        public string FeedbackText => _feedbackText != null ? _feedbackText.text : string.Empty;

        public RpgMapExpeditionReadinessHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _supplyUseService = supplyUseService;
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapExpeditionReadinessHudPanel", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 73;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "ReadinessModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 15, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.89f, 0.60f, 1f));

            GameObject gradeBox = CreateBox(
                modal.transform,
                "GradeBannerBox",
                // Leave room for wrapped supply recommendations and the
                // trailing hazardous-weather rest advice at the same text size.
                new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.87f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.30f, 0.22f, 0.94f));
            _gradeBannerRect = gradeBox.GetComponent<RectTransform>();
            _gradeBannerRect.offsetMin = Vector2.zero;
            _gradeBannerRect.offsetMax = Vector2.zero;
            _gradeBannerImage = gradeBox.GetComponent<Image>();

            _gradeBannerText = CreateText(
                gradeBox.transform,
                "GradeBannerLabel",
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f),
                _font, 13, TextAnchor.MiddleLeft,
                Color.white);

            _feedbackText = CreateText(
                modal.transform,
                "FeedbackLabel",
                new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.68f),
                _font, 12, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));
            SetLocalizedFeedback("map.expedition.readiness.intro");

            var rowsGo = new GameObject("ReadinessRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.16f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.60f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _buyRecommendedButton = CreateActionButton(
                modal.transform, "BuyRecommendedSuppliesButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.46f, 0.13f),
                RpgUiLocalization.Get("map.expedition.readiness.buy_button"), _font,
                () => { HandleBuyRecommendedClicked(); });

            _refreshButton = CreateActionButton(
                modal.transform, "RefreshReadinessButton",
                new Vector2(0.49f, 0.05f), new Vector2(0.72f, 0.13f),
                RpgUiLocalization.Get("map.expedition.readiness.refresh_button"), _font,
                () =>
                {
                    if (!CanClick(_refreshButton))
                    {
                        return;
                    }

                    Refresh(_lastElapsedSeconds);
                });

            _closeButton = CreateActionButton(
                modal.transform, "CloseReadinessButton",
                new Vector2(0.75f, 0.05f), new Vector2(0.96f, 0.13f),
                RpgUiLocalization.Get("map.expedition.readiness.close_button"), _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });

            RpgUiLocalization.Changed += RefreshActionButtonCopy;
            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh(0f);
        }

        private void SetLocalizedFeedback(string key, int? arg0 = null, int? arg1 = null)
        {
            _feedbackKey = key;
            _feedbackArg0 = arg0;
            _feedbackArg1 = arg1;
            RefreshFeedbackCopy();
        }

        private void RefreshFeedbackCopy()
        {
            if (_feedbackText == null || string.IsNullOrEmpty(_feedbackKey))
                return;

            string template = RpgUiLocalization.Get(_feedbackKey);
            if (_feedbackArg0.HasValue && _feedbackArg1.HasValue)
                _feedbackText.text = string.Format(template, _feedbackArg0.Value, _feedbackArg1.Value);
            else if (_feedbackArg0.HasValue)
                _feedbackText.text = string.Format(template, _feedbackArg0.Value);
            else
                _feedbackText.text = template;
        }

        private void RefreshHeadingCopy()
        {
            if (_headerText != null && !string.IsNullOrEmpty(_lastReport.MapDisplayNameZh))
            {
                _headerText.text = string.Format(
                    RpgUiLocalization.Get(_displayedRemotePreview
                        ? "map.expedition.readiness.header_preview"
                        : "map.expedition.readiness.header"),
                    LocalizedRegionName(_lastReport),
                    _displayedSaltSilverBalance,
                    _lastReport.LockedShortcutCount);
            }
        }

        private void RefreshGradeBannerCopy()
        {
            UpdateGradeBannerFit();
            if (_gradeBannerText == null || string.IsNullOrEmpty(_lastReport.MapDisplayNameZh))
                return;

            _gradeBannerText.text = FormatGradeBannerCopy(_lastReport);
        }

        private void UpdateGradeBannerFit()
        {
            if (_gradeBannerText == null)
                return;

            bool english = RpgUiLocalization.Language == RpgUiLocalization.English;
            _gradeBannerText.fontSize = _isNarrowPortraitLayout
                ? (english ? 32 : 38)
                : (english ? 12 : 13);
        }

        private static string FormatGradeBannerCopy(RpgMapExpeditionReadinessReport report)
        {
            if (RpgUiLocalization.Language == RpgUiLocalization.Chinese &&
                !string.IsNullOrEmpty(report.ChecklistSummaryZh))
            {
                return report.ChecklistSummaryZh;
            }

            var sb = new StringBuilder(192);
            sb.Append(string.Format(
                RpgUiLocalization.Get("map.expedition.readiness.summary_head"),
                LocalizedRegionName(report),
                report.Score,
                LocalizedGradeLabel(report.Grade),
                LocalizedRiskLabel(report.TravelRiskLevel)));

            bool recommendRest = !string.IsNullOrEmpty(report.ChecklistSummaryZh) &&
                report.ChecklistSummaryZh.IndexOf(
                    RpgUiLocalization.Get("map.expedition.readiness.summary_rest", RpgUiLocalization.Chinese),
                    StringComparison.Ordinal) >= 0;

            if (report.RecommendedSupplyIds != null && report.RecommendedSupplyIds.Count > 0)
            {
                sb.Append(RpgUiLocalization.Get("map.expedition.readiness.summary_buy"));
                string sep = RpgUiLocalization.Get("map.expedition.readiness.list_separator");
                for (int i = 0; i < report.RecommendedSupplyIds.Count; i++)
                {
                    if (i > 0)
                        sb.Append(sep);
                    sb.Append(LocalizedSupplyShortName(report.RecommendedSupplyIds[i]));
                }
            }
            else
            {
                bool allReady = report.HasHealingStock && report.HasVisibilityPrep &&
                    report.HasStealthOrFlarePrep && report.HasShortcutTools;
                sb.Append(RpgUiLocalization.Get(allReady
                    ? "map.expedition.readiness.summary_all_ready"
                    : "map.expedition.readiness.summary_optional"));
                if (!recommendRest)
                    sb.Append(RpgUiLocalization.Get("map.expedition.readiness.summary_depart"));
            }

            if (recommendRest)
                sb.Append(RpgUiLocalization.Get("map.expedition.readiness.summary_rest"));

            return sb.ToString();
        }

        private static string LocalizedRegionName(RpgMapExpeditionReadinessReport report)
        {
            if (RpgUiLocalization.Language != RpgUiLocalization.Chinese)
            {
                foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
                {
                    if (spec.MapId == report.MapId && !string.IsNullOrEmpty(spec.DisplayNameEn))
                        return spec.DisplayNameEn;
                }
            }

            return report.MapDisplayNameZh;
        }

        private static string LocalizedGradeLabel(RpgMapReadinessGrade grade)
        {
            switch (grade)
            {
                case RpgMapReadinessGrade.WellPrepared:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.well_prepared");
                case RpgMapReadinessGrade.Ready:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.ready");
                case RpgMapReadinessGrade.Underprepared:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.underprepared");
                default:
                    return RpgUiLocalization.Get("map.expedition.readiness.grade.critical");
            }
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

        private static string LocalizedSupplyShortName(string supplyId)
        {
            switch (supplyId)
            {
                case "gauze": return RpgUiLocalization.Get("map.field.supply.short.gauze");
                case "rations": return RpgUiLocalization.Get("map.field.supply.short.rations");
                case "lamp_oil": return RpgUiLocalization.Get("map.field.supply.short.lamp_oil");
                case "damp_cloth": return RpgUiLocalization.Get("map.field.supply.short.damp_cloth");
                case "flare": return RpgUiLocalization.Get("map.field.supply.short.flare");
                case "iron_clamps": return RpgUiLocalization.Get("map.field.supply.short.iron_clamps");
                default: return supplyId;
            }
        }

        private void RefreshCheckRowCopy()
        {
            for (int i = 0; i < _checkRowBindings.Count; i++)
            {
                CheckRowBinding binding = _checkRowBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = CheckLabel(binding.Ready, binding.Key);
                }
            }
        }

        private void RefreshActionButtonCopy()
        {
            if (IsDisposed)
                return;

            RefreshHeadingCopy();
            RefreshGradeBannerCopy();
            RefreshFeedbackCopy();
            RefreshCheckRowCopy();

            if (_buyRecommendedButton != null)
            {
                var label = _buyRecommendedButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = RpgUiLocalization.Get("map.expedition.readiness.buy_button");
            }

            if (_refreshButton != null)
            {
                var label = _refreshButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = RpgUiLocalization.Get("map.expedition.readiness.refresh_button");
            }

            if (_closeButton != null)
            {
                var label = _closeButton.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = RpgUiLocalization.Get("map.expedition.readiness.close_button");
            }
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool nextNarrow = viewportAspect <= NarrowPortraitAspectThreshold;
            Vector2 nextModalSize = nextNarrow
                ? ResolveNarrowPortraitModalSize(viewportAspect)
                : LegacyModalSize;
            bool changed = nextNarrow != _isNarrowPortraitLayout || _modalRect.sizeDelta != nextModalSize;
            _isNarrowPortraitLayout = nextNarrow;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = nextModalSize;
                ResolveNarrowPortraitVerticalAnchors(
                    nextModalSize.y,
                    out float footerRowAnchorMinY,
                    out float footerRowAnchorMaxY,
                    out float buyRowAnchorMinY,
                    out float buyRowAnchorMaxY,
                    out float rowsAnchorMinY);
                _narrowPortraitRowsAnchorMinY = rowsAnchorMinY;

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.905f), new Vector2(0.96f, 0.975f));
                _headerText.fontSize = 34;

                SetAnchors(_gradeBannerRect, new Vector2(0.04f, 0.720f), new Vector2(0.96f, 0.895f));
                UpdateGradeBannerFit();

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.640f), new Vector2(0.96f, 0.710f));
                _feedbackText.fontSize = 36;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, rowsAnchorMinY), new Vector2(0.96f, NarrowPortraitRowsAnchorMaxY));

                SetAnchors(_buyRecommendedButton.GetComponent<RectTransform>(), new Vector2(0.04f, buyRowAnchorMinY), new Vector2(0.96f, buyRowAnchorMaxY));
                SetAnchors(_refreshButton.GetComponent<RectTransform>(), new Vector2(0.04f, footerRowAnchorMinY), new Vector2(0.49f, footerRowAnchorMaxY));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.51f, footerRowAnchorMinY), new Vector2(0.96f, footerRowAnchorMaxY));
                SetButtonFontSize(_buyRecommendedButton, 40);
                SetButtonFontSize(_refreshButton, 40);
                SetButtonFontSize(_closeButton, 40);
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                _headerText.fontSize = 15;

                SetAnchors(_gradeBannerRect, new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.87f));
                UpdateGradeBannerFit();

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.68f));
                _feedbackText.fontSize = 12;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.60f));

                SetAnchors(_buyRecommendedButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.05f), new Vector2(0.46f, 0.13f));
                SetAnchors(_refreshButton.GetComponent<RectTransform>(), new Vector2(0.49f, 0.05f), new Vector2(0.72f, 0.13f));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.75f, 0.05f), new Vector2(0.96f, 0.13f));
                SetButtonFontSize(_buyRecommendedButton, 12);
                SetButtonFontSize(_refreshButton, 12);
                SetButtonFontSize(_closeButton, 12);
            }

            if (changed && !_bootstrapper.IsDisposed)
            {
                Refresh(_lastElapsedSeconds);
            }
        }

        public bool Show(float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            if (!_visible)
            {
                // A remote preview belongs to the closed panel session. Reopening
                // through the map shortcut should not offer another region's basket.
                _previewTargetMapId = null;
                SetLocalizedFeedback("map.expedition.readiness.intro");
            }
            _visible = true;
            _rootObject.SetActive(true);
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

        public bool TryPreviewTargetMap(RpgWorldMapId? targetMapId)
        {
            if (!CanClick(_refreshButton))
            {
                return false;
            }

            // Preserve the current valid report and purchase targets on a stale/invalid selection.
            if (targetMapId.HasValue && !RpgMapExpeditionReadinessService.IsSupportedMap(targetMapId.Value))
                return false;

            _previewTargetMapId = targetMapId;
            Refresh(_lastElapsedSeconds);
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
            _displayedOriginMapId = _bootstrapper.Driver.Facade.CurrentMapId;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            _lastReport = _previewTargetMapId.HasValue
                ? RpgMapExpeditionReadinessService.EvaluateReadinessForMap(
                    _bootstrapper,
                    _previewTargetMapId.Value,
                    elapsedSeconds,
                    _supplyUseService)
                : RpgMapExpeditionReadinessService.EvaluateReadiness(
                    _bootstrapper,
                    elapsedSeconds,
                    _supplyUseService);

            _displayedSaltSilverBalance = _bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance;
            _displayedRemotePreview = IsPreviewingRemoteMap;
            RefreshHeadingCopy();

            _gradeBannerImage.color = ResolveGradeColor(_lastReport.Grade);
            RefreshGradeBannerCopy();

            bool hasRecommendations = _lastReport.RecommendedSupplyIds.Count > 0;
            _buyRecommendedButton.interactable = hasRecommendations;
            SetButtonColor(_buyRecommendedButton, hasRecommendations);

            float spacing = _isNarrowPortraitLayout ? 24f : 8f;
            float rowHeight = _isNarrowPortraitLayout
                ? FitPortraitRowHeight(280f, spacing, 4, _modalRect.sizeDelta.y, _narrowPortraitRowsAnchorMinY)
                : 42f;
            SpawnCheckRow("Check_Healing", 0, rowHeight, spacing,
                "map.expedition.readiness.check.healing",
                _lastReport.HasHealingStock);
            SpawnCheckRow("Check_Visibility", 1, rowHeight, spacing,
                "map.expedition.readiness.check.visibility",
                _lastReport.HasVisibilityPrep);
            SpawnCheckRow("Check_StealthFlare", 2, rowHeight, spacing,
                "map.expedition.readiness.check.stealth_flare",
                _lastReport.HasStealthOrFlarePrep);
            SpawnCheckRow("Check_ShortcutTools", 3, rowHeight, spacing,
                "map.expedition.readiness.check.shortcut_tools",
                _lastReport.HasShortcutTools);
        }

        private static string CheckLabel(bool ready, string key) =>
            RpgUiLocalization.Get(ready ? "map.expedition.readiness.check_ready" : "map.expedition.readiness.check_missing")
            + RpgUiLocalization.Get(key);

        public bool TryClickBuyRecommended()
        {
            return HandleBuyRecommendedClicked();
        }

        public string FormatProvisioningBreakdownForDestination(
            RpgWorldMapId destinationMapId,
            bool preferSafestRoute = false)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return string.Empty;
            }

            RpgMapProvisioningPlan plan = RpgMapCampProvisioningService.BuildProvisioningPlan(
                _bootstrapper,
                destinationMapId,
                _lastElapsedSeconds,
                _supplyUseService,
                preferSafestRoute);
            return RpgMapCampProvisioningService.FormatPlanBreakdownZh(plan);
        }

        public bool TryAutoProvisionForDestination(
            RpgWorldMapId destinationMapId,
            bool allowPartialIfUnderBudget = true,
            int? maxBudgetSaltSilver = null,
            bool preferSafestRoute = false)
        {
            if (!CanClick(_refreshButton) || RejectStalePurchaseView())
            {
                return false;
            }

            _lastProvisioningReceipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                _bootstrapper,
                destinationMapId,
                allowPartialIfUnderBudget,
                _lastElapsedSeconds,
                _supplyUseService,
                maxBudgetSaltSilver,
                preferSafestRoute);

            _feedbackKey = null;
            _feedbackArg0 = null;
            _feedbackArg1 = null;
            _feedbackText.text = _lastProvisioningReceipt.SummaryZh;
            if (_lastProvisioningReceipt.TotalSpentSaltSilver > 0)
            {
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            }

            Refresh(_lastElapsedSeconds);
            return true;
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RefreshActionButtonCopy;
            _visible = false;
            ClearRows();
            if (_buyRecommendedButton != null)
            {
                _buyRecommendedButton.onClick.RemoveAllListeners();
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

        private bool RejectStalePurchaseView()
        {
            bool originChanged = _displayedOriginMapId != _bootstrapper.Driver.Facade.CurrentMapId;
            bool saveChanged = _displayedRestoreRevision != _bootstrapper.SaveRestoreRevision;
            if (!originChanged && !saveChanged)
                return false;

            // A restored wallet or new departure region is a different purchase
            // context even when a remote preview still names the same destination.
            Refresh(_lastElapsedSeconds);
            SetLocalizedFeedback(originChanged
                ? "map.expedition.readiness.stale_region"
                : "map.expedition.readiness.stale_save");
            return true;
        }

        private bool HandleBuyRecommendedClicked()
        {
            if (!CanClick(_buyRecommendedButton) || RejectStalePurchaseView())
            {
                return false;
            }

            // A different HUD can buy supplies while this panel is open.
            // Re-evaluate against the authoritative inventory before spending.
            var current = _previewTargetMapId.HasValue
                ? RpgMapExpeditionReadinessService.EvaluateReadinessForMap(
                    _bootstrapper, _previewTargetMapId.Value, _lastElapsedSeconds, _supplyUseService)
                : RpgMapExpeditionReadinessService.EvaluateReadiness(
                    _bootstrapper, _lastElapsedSeconds, _supplyUseService);
            if (current.MapId != _lastReport.MapId)
            {
                SetLocalizedFeedback("map.expedition.readiness.stale_region");
                Refresh(_lastElapsedSeconds);
                return false;
            }

            IReadOnlyList<string> rec = current.RecommendedSupplyIds;
            var displayed = new HashSet<string>(_lastReport.RecommendedSupplyIds, StringComparer.Ordinal);
            for (int i = 0; i < rec.Count; i++)
            {
                // Items no longer needed can be skipped, but a purchase must
                // never silently add supplies absent from the visible list.
                if (!displayed.Contains(rec[i]))
                {
                    Refresh(_lastElapsedSeconds);
                    SetLocalizedFeedback("map.expedition.readiness.stale_recommendations");
                    return false;
                }
            }

            RpgMapFieldBountyAndSupplyService shop = _bootstrapper.Driver.Facade.BountyAndSupply;
            if (rec.Count == 0)
            {
                SetLocalizedFeedback("map.expedition.readiness.nothing_to_buy");
                Refresh(_lastElapsedSeconds);
                return true;
            }
            int bought = 0;
            int skipped = 0;

            for (int i = 0; i < rec.Count; i++)
            {
                if (shop.TryPurchaseSupply(rec[i], 1) == RpgCampSupplyPurchaseStatus.Succeeded)
                {
                    bought++;
                }
                else
                {
                    skipped++;
                }
            }

            if (bought > 0)
            {
                if (skipped == 0)
                    SetLocalizedFeedback("map.expedition.readiness.bought", bought);
                else
                    SetLocalizedFeedback("map.expedition.readiness.bought_partial", bought, skipped);
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            }
            else
            {
                SetLocalizedFeedback("map.expedition.readiness.insufficient_silver");
            }

            Refresh(_lastElapsedSeconds);
            return true;
        }

        private void SpawnCheckRow(
            string name,
            int index,
            float height,
            float spacing,
            string copyKey,
            bool passed)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            rowGo.GetComponent<Image>().color = passed
                ? new Color(0.15f, 0.25f, 0.18f, 0.92f)
                : new Color(0.26f, 0.16f, 0.16f, 0.90f);

            int rowFontSize = _isNarrowPortraitLayout ? 38 : 12;
            Text text = CreateText(
                rowGo.transform,
                "Label",
                new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f),
                _font, rowFontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = CheckLabel(passed, copyKey);

            _spawnedRows.Add(rowGo);
            _checkRowBindings.Add(new CheckRowBinding(text, passed, copyKey));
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
            _checkRowBindings.Clear();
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
            out float footerRowAnchorMinY,
            out float footerRowAnchorMaxY,
            out float buyRowAnchorMinY,
            out float buyRowAnchorMaxY,
            out float rowsAnchorMinY)
        {
            float safeModalHeight = modalHeight > 1f ? modalHeight : NarrowPortraitMaxModalHeight;
            float buttonAnchorHeight = Mathf.Max(
                NarrowPortraitButtonMinAnchorHeight,
                NarrowPortraitMinTouchTargetHeight / safeModalHeight);

            footerRowAnchorMinY = NarrowPortraitFooterBottomAnchorY;
            footerRowAnchorMaxY = footerRowAnchorMinY + buttonAnchorHeight;

            buyRowAnchorMinY = footerRowAnchorMaxY + NarrowPortraitButtonGapAnchor;
            buyRowAnchorMaxY = buyRowAnchorMinY + buttonAnchorHeight;

            rowsAnchorMinY = buyRowAnchorMaxY + NarrowPortraitRowsBottomGapAnchor;
        }

        private static float FitPortraitRowHeight(
            float preferredHeight,
            float spacing,
            int rowCount,
            float modalHeight,
            float rowsAnchorMinY)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            float maxHeight = (NarrowPortraitRowsAnchorMaxY - rowsAnchorMinY) * modalHeight;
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
            }
        }

        private static Color ResolveGradeColor(RpgMapReadinessGrade grade)
        {
            switch (grade)
            {
                case RpgMapReadinessGrade.WellPrepared:
                    return new Color(0.14f, 0.34f, 0.22f, 0.95f);
                case RpgMapReadinessGrade.Ready:
                    return new Color(0.16f, 0.30f, 0.40f, 0.95f);
                case RpgMapReadinessGrade.Underprepared:
                    return new Color(0.46f, 0.34f, 0.14f, 0.95f);
                default:
                    return new Color(0.52f, 0.16f, 0.16f, 0.95f);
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
                    ? new Color(0.22f, 0.36f, 0.48f, 0.96f)
                    : new Color(0.14f, 0.16f, 0.21f, 0.80f);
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
