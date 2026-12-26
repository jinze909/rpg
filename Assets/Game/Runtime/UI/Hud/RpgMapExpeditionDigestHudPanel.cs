using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Campfire Journal &amp; Expedition Digest modal panel bound to
    /// RpgMapSceneBootstrapper and RpgMapCampfireJournalDigestService.
    /// Displays live map/district context, weather risk severity banner, 4-region
    /// weather/reputation/milestone summary accessors, faction standing, Salt-Silver
    /// &amp; supply summary, map/global completion, active supply buffs, and prioritized
    /// next-objective guidance with zero-leak lifecycle.
    /// </summary>
    public sealed class RpgMapExpeditionDigestHudPanel : IDisposable
    {
        private const float NarrowPortraitAspect = 0.60f;
        private const float ReferenceWidth = 960f;
        private const float NarrowPortraitModalWidth = 920f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2240f;
        private const float NarrowPortraitViewportHeightShare = 0.90f;
        private const float ShortPortraitHeightThreshold = 1850f;
        // At 320px wide, the 960x540 Expand canvas scales by 1/3, so 136 units >= 45px (>= 44px touch target).
        private const float NarrowPortraitMinButtonHeight = 136f;

        // Authored digest records (district, weather, faction, body) stay Chinese;
        // the heading and action buttons follow the active UI language.

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldSupplyUseService _supplyUseService;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _riskRect;
        private readonly RectTransform _bodyRect;
        private readonly Text _headerText;
        private readonly Text _statusRibbonText;
        private readonly Image _riskBannerImage;
        private readonly Text _riskBannerText;
        private readonly Text _digestBodyText;
        private readonly Button _refreshButton;
        private readonly Text _refreshLabel;
        private readonly Button _closeButton;
        private readonly Text _closeLabel;
        private readonly Font _font;
        private RpgMapExpeditionDigest _lastDigest;
        private string _lastDigestBodyEn = string.Empty;
        private float _lastElapsedSeconds;
        private int _refreshCount;
        private GameObject _focusBeforeOpen;
        private bool _portraitLayout;
        private float _lastModalHeight;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public RpgMapExpeditionDigest LastDigest => _lastDigest;
        public int HazardousRegionCount => _lastDigest.HazardousRegionCount;
        public string WorldWeatherBulletinText => _lastDigest.WorldWeatherBulletinZh ?? string.Empty;
        public string WorldReputationSummaryText => _lastDigest.WorldReputationSummaryZh ?? string.Empty;
        public string MilestoneSummaryText => _lastDigest.MilestoneSummaryZh ?? string.Empty;
        public float LastElapsedSeconds => _lastElapsedSeconds;
        public int RefreshCount => _refreshCount;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string StatusRibbonText => _statusRibbonText != null ? _statusRibbonText.text : string.Empty;
        public string RiskBannerText => _riskBannerText != null ? _riskBannerText.text : string.Empty;
        public string DigestBodyText => _digestBodyText != null ? _digestBodyText.text : string.Empty;

        public RpgMapExpeditionDigestHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapFieldSupplyUseService supplyUseService = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _supplyUseService = supplyUseService;
            _font = ResolveUiFont();

            _rootObject = new GameObject("MapExpeditionDigestHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 72;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            // Use the native 960x540 acceptance frame as the design size; avoid
            // rendering CJK text at fractional sub-12-pixel glyph sizes there.
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "DigestModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 510f),
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.90f), new Vector2(0.96f, 0.97f),
                _font, 20, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.89f, 0.62f, 1f));

            _statusRibbonText = CreateText(
                modal.transform,
                "StatusRibbonLabel",
                new Vector2(0.04f, 0.82f), new Vector2(0.96f, 0.89f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            GameObject riskBox = CreateBox(
                modal.transform,
                "RiskBannerBox",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.81f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.28f, 0.20f, 0.92f));
            _riskRect = riskBox.GetComponent<RectTransform>();
            _riskRect.offsetMin = Vector2.zero;
            _riskRect.offsetMax = Vector2.zero;
            _riskBannerImage = riskBox.GetComponent<Image>();

            _riskBannerText = CreateText(
                riskBox.transform,
                "RiskBannerLabel",
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f),
                _font, 16, TextAnchor.MiddleLeft,
                Color.white);

            GameObject bodyBox = CreateBox(
                modal.transform,
                "DigestBodyBox",
                new Vector2(0.04f, 0.145f), new Vector2(0.96f, 0.71f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.11f, 0.13f, 0.17f, 0.92f));
            _bodyRect = bodyBox.GetComponent<RectTransform>();
            _bodyRect.offsetMin = Vector2.zero;
            _bodyRect.offsetMax = Vector2.zero;

            _digestBodyText = CreateText(
                bodyBox.transform,
                "DigestBodyLabel",
                new Vector2(0.025f, 0.035f), new Vector2(0.975f, 0.965f),
                _font, 16, TextAnchor.UpperLeft,
                new Color(0.94f, 0.95f, 0.97f, 1f));

            _refreshButton = CreateActionButton(
                modal.transform,
                "RefreshDigestButton",
                new Vector2(0.04f, 0.025f), new Vector2(0.48f, 0.125f),
                RpgUiLocalization.Get("map.expedition.digest.refresh_button"),
                _font,
                () =>
                {
                    if (!CanClick(_refreshButton))
                    {
                        return;
                    }

                    Refresh(_lastElapsedSeconds);
                },
                out _refreshLabel);

            _closeButton = CreateActionButton(
                modal.transform,
                "CloseDigestButton",
                new Vector2(0.52f, 0.025f), new Vector2(0.96f, 0.125f),
                RpgUiLocalization.Get("map.expedition.digest.close_button"),
                _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                },
                out _closeLabel);

            ConfigureActionNavigation(false);
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            _visible = false;
            _rootObject.SetActive(false);
            Refresh(0f);
            RpgUiLocalization.Changed += RefreshLocalizedChrome;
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

            bool portrait = aspect <= NarrowPortraitAspect;
            float modalHeight = portrait ? ResolveNarrowPortraitModalHeight(aspect) : 510f;
            ApplyLayout(portrait, modalHeight);
        }

        private static float ResolveNarrowPortraitModalHeight(float aspect)
        {
            float logicalViewportHeight = ReferenceWidth / aspect;
            return Mathf.Clamp(
                logicalViewportHeight * NarrowPortraitViewportHeightShare,
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight);
        }

        private void ApplyLayout(bool portrait, float modalHeight)
        {
            if (portrait == _portraitLayout && Mathf.Abs(modalHeight - _lastModalHeight) <= 0.5f)
            {
                return;
            }
            _portraitLayout = portrait;
            _lastModalHeight = modalHeight;

            if (portrait)
            {
                bool shortPortrait = modalHeight < ShortPortraitHeightThreshold;
                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, modalHeight);
                if (shortPortrait)
                {
                    float buttonAnchorHeight = Mathf.Max(0.066f, NarrowPortraitMinButtonHeight / modalHeight);
                    const float bottomMargin = 0.014f;
                    const float buttonGap = 0.008f;
                    float closeMaxY = bottomMargin + buttonAnchorHeight;
                    float refreshMinY = closeMaxY + buttonGap;
                    float refreshMaxY = refreshMinY + buttonAnchorHeight;
                    float bodyMinY = refreshMaxY + buttonGap;

                    SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.950f), new Vector2(0.96f, 0.988f));
                    SetTextFontSize(_headerText, 28);

                    SetAnchors(_statusRibbonText.rectTransform, new Vector2(0.04f, 0.868f), new Vector2(0.96f, 0.946f));
                    SetTextFontSize(_statusRibbonText, 28);

                    SetAnchors(_riskRect, new Vector2(0.04f, 0.776f), new Vector2(0.96f, 0.862f));
                    SetAnchors(_riskBannerText.rectTransform, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f));
                    UpdateRiskBannerFit();

                    SetAnchors(_bodyRect, new Vector2(0.04f, bodyMinY), new Vector2(0.96f, 0.768f));
                    SetAnchors(_digestBodyText.rectTransform, new Vector2(0.025f, 0.020f), new Vector2(0.975f, 0.980f));
                    UpdateDigestBodyFit();

                    SetAnchors((RectTransform)_refreshButton.transform, new Vector2(0.04f, refreshMinY), new Vector2(0.96f, refreshMaxY));
                    SetTextFontSize(_refreshLabel, 32);

                    SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.04f, bottomMargin), new Vector2(0.96f, closeMaxY));
                    SetTextFontSize(_closeLabel, 32);
                }
                else
                {
                    SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.935f), new Vector2(0.96f, 0.980f));
                    SetTextFontSize(_headerText, 32);

                    SetAnchors(_statusRibbonText.rectTransform, new Vector2(0.04f, 0.848f), new Vector2(0.96f, 0.930f));
                    SetTextFontSize(_statusRibbonText, 32);

                    SetAnchors(_riskRect, new Vector2(0.04f, 0.752f), new Vector2(0.96f, 0.840f));
                    SetAnchors(_riskBannerText.rectTransform, new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f));
                    UpdateRiskBannerFit();

                    SetAnchors(_bodyRect, new Vector2(0.04f, 0.168f), new Vector2(0.96f, 0.742f));
                    SetAnchors(_digestBodyText.rectTransform, new Vector2(0.025f, 0.035f), new Vector2(0.975f, 0.965f));
                    UpdateDigestBodyFit();

                    SetAnchors((RectTransform)_refreshButton.transform, new Vector2(0.04f, 0.092f), new Vector2(0.96f, 0.158f));
                    SetTextFontSize(_refreshLabel, 38);

                    SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.04f, 0.018f), new Vector2(0.96f, 0.084f));
                    SetTextFontSize(_closeLabel, 38);
                }

                ConfigureActionNavigation(true);
                return;
            }

            _modalRect.sizeDelta = new Vector2(900f, 510f);
            SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.90f), new Vector2(0.96f, 0.97f));
            SetTextFontSize(_headerText, 20);

            SetAnchors(_statusRibbonText.rectTransform, new Vector2(0.04f, 0.82f), new Vector2(0.96f, 0.89f));
            SetTextFontSize(_statusRibbonText, 16);

            SetAnchors(_riskRect, new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.81f));
            SetAnchors(_riskBannerText.rectTransform, new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f));
            UpdateRiskBannerFit();

            SetAnchors(_bodyRect, new Vector2(0.04f, 0.145f), new Vector2(0.96f, 0.71f));
            SetAnchors(_digestBodyText.rectTransform, new Vector2(0.025f, 0.035f), new Vector2(0.975f, 0.965f));
            UpdateDigestBodyFit();

            SetAnchors((RectTransform)_refreshButton.transform, new Vector2(0.04f, 0.025f), new Vector2(0.48f, 0.125f));
            SetTextFontSize(_refreshLabel, 16);

            SetAnchors((RectTransform)_closeButton.transform, new Vector2(0.52f, 0.025f), new Vector2(0.96f, 0.125f));
            SetTextFontSize(_closeLabel, 16);

            ConfigureActionNavigation(false);
        }

        private void ConfigureActionNavigation(bool stacked)
        {
            // Keep controller/keyboard navigation inside the two modal actions.
            _refreshButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnRight = _closeButton,
                selectOnDown = stacked ? _closeButton : null
            };
            _closeButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = _refreshButton,
                selectOnUp = stacked ? _refreshButton : null
            };
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public bool Show(float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            var events = EventSystem.current;
            bool opening = !_visible;
            if (opening)
                _focusBeforeOpen = events != null ? events.currentSelectedGameObject : null;
            _visible = true;
            _rootObject.SetActive(true);
            if (opening)
            {
                RpgUiTheme.ApplyButtonRestingTint(_refreshButton);
                RpgUiTheme.ApplyButtonRestingTint(_closeButton);
            }
            Refresh(elapsedSeconds);
            if (opening && events != null && !events.alreadySelecting && CanClick(_refreshButton))
                events.SetSelectedGameObject(_refreshButton.gameObject);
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

        public void Refresh(float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            _lastElapsedSeconds = elapsedSeconds;
            _lastDigest = RpgMapCampfireJournalDigestService.BuildDigest(
                _bootstrapper,
                elapsedSeconds,
                _supplyUseService,
                out _lastDigestBodyEn);
            _refreshCount++;

            RefreshLocalizedHeading();
            _riskBannerImage.color = ResolveRiskColor(_lastDigest.TravelRiskLevel);
            RefreshLocalizedBanners();
            RefreshLocalizedDigestBody();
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

        private void RefreshLocalizedHeading()
        {
            _headerText.text = string.Format(RpgUiLocalization.Get("map.expedition.digest.header"),
                _lastDigest.MapDisplayNameZh, _lastDigest.DistrictDisplayNameZh);
        }

        private void RefreshLocalizedBanners()
        {
            if (_statusRibbonText != null)
            {
                _statusRibbonText.text = string.Format(
                    RpgUiLocalization.Get("map.expedition.digest.status_ribbon"),
                    _lastDigest.DayCount, _lastDigest.FormattedClock, _lastDigest.WeatherDisplayNameZh,
                    _lastDigest.FactionNameZh, _lastDigest.ReputationRankZh, _lastDigest.SaltSilverBalance,
                    _lastDigest.TotalOwnedSupplyItemsDisplayZh);
            }

            if (_riskBannerText != null)
            {
                _riskBannerText.text = ResolveRiskLabel(_lastDigest.TravelRiskLevel) +
                    string.Format(
                        RpgUiLocalization.Get("map.expedition.digest.risk_banner"),
                        _lastDigest.ActiveMapCompletionPercent, _lastDigest.GlobalWorldCompletionPercent,
                        _lastDigest.ClaimableMilestoneCount, _lastDigest.HazardousRegionCount);
                UpdateRiskBannerFit();
            }
        }

        private void UpdateRiskBannerFit()
        {
            if (_riskBannerText == null)
            {
                return;
            }

            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            if (_portraitLayout)
            {
                bool shortPortrait = _lastModalHeight < ShortPortraitHeightThreshold;
                SetTextFontSize(_riskBannerText, shortPortrait
                    ? (isEnglish ? 24 : 28)
                    : (isEnglish ? 28 : 32));
            }
            else
            {
                SetTextFontSize(_riskBannerText, isEnglish ? 13 : 16);
            }
        }

        private void RefreshLocalizedDigestBody()
        {
            if (_digestBodyText == null)
            {
                return;
            }

            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            _digestBodyText.text = isEnglish && !string.IsNullOrEmpty(_lastDigestBodyEn)
                ? _lastDigestBodyEn
                : _lastDigest.FormattedDigestZh;
            UpdateDigestBodyFit();
        }

        private void UpdateDigestBodyFit()
        {
            if (_digestBodyText == null)
            {
                return;
            }

            bool isEnglish = RpgUiLocalization.Language == RpgUiLocalization.English;
            if (_portraitLayout)
            {
                bool shortPortrait = _lastModalHeight < ShortPortraitHeightThreshold;
                SetTextFontSize(_digestBodyText, shortPortrait
                    ? (isEnglish ? 22 : 26)
                    : (isEnglish ? 26 : 32));
            }
            else
            {
                SetTextFontSize(_digestBodyText, isEnglish ? 13 : 16);
            }
        }

        private void RefreshLocalizedChrome()
        {
            if (IsDisposed)
            {
                return;
            }

            RefreshLocalizedHeading();
            RefreshLocalizedBanners();
            RefreshLocalizedDigestBody();

            if (_refreshLabel != null)
            {
                _refreshLabel.text = RpgUiLocalization.Get("map.expedition.digest.refresh_button");
            }

            if (_closeLabel != null)
            {
                _closeLabel.text = RpgUiLocalization.Get("map.expedition.digest.close_button");
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RpgUiLocalization.Changed -= RefreshLocalizedChrome;
            if (_refreshButton != null)
            {
                _refreshButton.onClick.RemoveAllListeners();
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

            RestoreOutsideFocus();
            _disposed = true;
            _visible = false;
            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private bool IsPanelSelection(GameObject selected) => selected != null &&
            _rootObject != null && selected.transform.IsChildOf(_rootObject.transform);

        private void RestoreOutsideFocus()
        {
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting &&
                IsPanelSelection(events.currentSelectedGameObject))
            {
                var previous = _focusBeforeOpen != null
                    ? _focusBeforeOpen.GetComponent<Selectable>() : null;
                events.SetSelectedGameObject(previous != null && previous.isActiveAndEnabled &&
                    previous.IsInteractable() && !IsPanelSelection(previous.gameObject)
                        ? previous.gameObject : null);
            }
            _focusBeforeOpen = null;
        }

        private bool CanClick(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private static Color ResolveRiskColor(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return new Color(0.50f, 0.16f, 0.16f, 0.94f);
                case RpgMapTravelRiskLevel.Caution:
                    return new Color(0.46f, 0.34f, 0.14f, 0.94f);
                default:
                    return new Color(0.14f, 0.32f, 0.22f, 0.94f);
            }
        }

        private static string ResolveRiskLabel(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return RpgUiLocalization.Get("map.expedition.digest.risk.hazardous");
                case RpgMapTravelRiskLevel.Caution:
                    return RpgUiLocalization.Get("map.expedition.digest.risk.caution");
                default:
                    return RpgUiLocalization.Get("map.expedition.digest.risk.safe");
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

        private static void SetTextFontSize(Text label, int fontSize)
        {
            if (label == null)
            {
                return;
            }

            label.fontSize = fontSize;
            label.resizeTextMaxSize = fontSize;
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
            if (font != null)
            {
                text.font = font;
            }

            text.resizeTextForBestFit = false;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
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
            Action onClick,
            out Text labelText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = Color.white;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = image;
            btn.interactable = true;
            // Warm, dark focus keeps the white label readable and makes the
            // keyboard/handheld selection distinct from inactive slate buttons.
            var colors = btn.colors;
            colors.normalColor = new Color(0.20f, 0.28f, 0.38f, 0.95f);
            colors.highlightedColor = new Color(0.28f, 0.37f, 0.46f, 1f);
            colors.pressedColor = new Color(0.30f, 0.24f, 0.13f, 1f);
            colors.selectedColor = new Color(0.45f, 0.35f, 0.19f, 1f);
            colors.disabledColor = new Color(0.14f, 0.17f, 0.21f, 0.95f);
            btn.colors = colors;
            RpgUiTheme.ApplyButtonRestingTint(btn);
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            labelText = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, 16, TextAnchor.MiddleCenter,
                Color.white);
            labelText.text = label;
            return btn;
        }

        private static Font ResolveUiFont()
        {
            // This panel presents Chinese text regardless of the story UI language.
            // Use the same pinned OFL font as EchoWell localization rather than
            // the Latin-only builtin font (blank CJK glyphs in CI GameView).
            Font font = RpgUiLocalization.UiFont;
            if (font == null || !font.HasCharacter('远') ||
                !font.HasCharacter('险') || !font.HasCharacter('境'))
            {
                throw new InvalidOperationException("The pinned Chinese font is missing or lacks expedition digest glyphs.");
            }

            return font;
        }
    }
}
