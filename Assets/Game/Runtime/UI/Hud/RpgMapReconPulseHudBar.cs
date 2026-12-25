using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Compact non-modal UGUI Field Recon Pulse HUD bar bound to
    /// RpgMapSceneBootstrapper and RpgMapFieldReconScannerService.
    /// Triggers weather-modulated recon scans around the player, supports optional
    /// category filtering and cooldown-free nearest-target preview, displays live
    /// cooldown readiness, and renders the top 3 nearest undiscovered POI pings
    /// under a zero-leak IDisposable lifecycle.
    /// </summary>
    public sealed class RpgMapReconPulseHudBar : IDisposable
    {
        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapFieldReconScannerService _scanner;
        private readonly Func<bool> _canReceiveWorldInput;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _barRect;
        private readonly Button _scanButton;
        private readonly Text _scanButtonLabel;
        private readonly Text _bannerText;
        private readonly Text _pingsText;
        private readonly Font _font;
        private readonly List<RpgMapReconPing> _lastPings = new List<RpgMapReconPing>();
        // The controller supplies its session clock each frame. Mouse and hotkey
        // clicks must share it rather than mixing it with Unity's global clock.
        private float _currentClockSeconds;
        private bool _hasRenderedCooldown;
        private int? _renderedCooldownSeconds;
        private RpgMapReconPingKind? _activeFilterKind;
        private RpgWorldMapId? _lastScanMapId;
        private ulong _lastScanRestoreRevision;
        private bool _disposed;
        private bool _portraitBottomHud;
        private string _renderedLanguage;
        private ReconStatus _status;
        private string _scannerBannerZh = string.Empty;

        private const float PortraitHeaderMinTouchTargetHeight = 180f;
        private const float PortraitMinPanelHeight = 344f;

        private enum ReconStatus { Prompt, Results, Failed, Rescan }

        public bool IsDisposed => _disposed || _rootObject == null;
        internal RectTransform PanelRect => _barRect;
        public bool IsScanButtonInteractable => CanReceiveInput() && _scanButton != null &&
            _scanButton.isActiveAndEnabled && _scanButton.gameObject.activeInHierarchy && _scanButton.IsInteractable();
        public RpgMapReconPingKind? ActiveFilterKind => _activeFilterKind;
        public string ActiveFilterLabelZh => ResolveFilterLabelZh(_activeFilterKind);
        public int LastPingCount => _lastPings.Count;
        public IReadOnlyList<RpgMapReconPing> LastPings => _lastPings;
        public string BannerText => _bannerText != null ? _bannerText.text : string.Empty;
        public string PingsText => _pingsText != null ? _pingsText.text : string.Empty;
        public string ButtonLabelText => _scanButtonLabel != null ? _scanButtonLabel.text : string.Empty;

        public RpgMapReconPulseHudBar(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            float cooldownSeconds = RpgMapFieldReconScannerService.DefaultCooldownSeconds,
            Func<bool> canReceiveWorldInput = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _canReceiveWorldInput = canReceiveWorldInput;
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            _scanner = new RpgMapFieldReconScannerService(
                getInt: k => (_bootstrapper.Store != null && _bootstrapper.Store.TryGetValue(k, out int v)) ? v : 0,
                cooldownSeconds: cooldownSeconds);

            _rootObject = new GameObject("MapReconPulseHudBar", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 58;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject bar = CreateBox(
                _rootObject.transform,
                "ReconPulsePanel",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(16f, 16f), new Vector2(460f, 118f),
                new Color(0.07f, 0.10f, 0.14f, 0.88f));

            _barRect = bar.GetComponent<RectTransform>();

            _scanButton = CreateActionButton(
                bar.transform,
                "PulseScanButton",
                new Vector2(0.03f, 0.66f), new Vector2(0.32f, 0.92f),
                RpgUiLocalization.Get("map.recon.button.ready", RpgUiLocalization.Chinese),
                _font,
                HandleScanButtonClicked,
                out _scanButtonLabel);

            _bannerText = CreateText(
                bar.transform,
                "BannerLabel",
                new Vector2(0.34f, 0.66f), new Vector2(0.97f, 0.92f),
                _font, 14, TextAnchor.MiddleLeft,
                new Color(0.86f, 0.96f, 0.88f, 1f));

            _pingsText = CreateText(
                bar.transform,
                "PingsLabel",
                new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.62f),
                _font, 16, TextAnchor.UpperLeft,
                new Color(0.84f, 0.90f, 0.96f, 1f));
            RenderLocalizedCopy(RpgUiLocalization.Language);
            RpgUiLocalization.Changed += HandleLanguageChanged;
        }

        public static string ResolveFilterLabelZh(RpgMapReconPingKind? filterKind)
        {
            if (!filterKind.HasValue)
            {
                return RpgUiLocalization.Get("map.recon.filter.all", RpgUiLocalization.Chinese);
            }

            switch (filterKind.Value)
            {
                case RpgMapReconPingKind.HiddenCache:
                    return RpgUiLocalization.Get("map.recon.filter.hidden_cache", RpgUiLocalization.Chinese);
                case RpgMapReconPingKind.LockedShortcut:
                    return RpgUiLocalization.Get("map.recon.filter.locked_shortcut", RpgUiLocalization.Chinese);
                case RpgMapReconPingKind.UnheardRumorNpc:
                    return RpgUiLocalization.Get("map.recon.filter.rumor_npc", RpgUiLocalization.Chinese);
                case RpgMapReconPingKind.UninspectedStorySpot:
                    return RpgUiLocalization.Get("map.recon.filter.story_spot", RpgUiLocalization.Chinese);
                case RpgMapReconPingKind.AmbientEventZone:
                    return RpgUiLocalization.Get("map.recon.filter.ambient_zone", RpgUiLocalization.Chinese);
                default:
                    return RpgUiLocalization.Get("map.recon.filter.all", RpgUiLocalization.Chinese);
            }
        }

        public bool TrySetFilterKind(RpgMapReconPingKind? filterKind)
        {
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (filterKind.HasValue && !Enum.IsDefined(typeof(RpgMapReconPingKind), filterKind.Value)))
            {
                return false;
            }

            if (_activeFilterKind != filterKind)
            {
                _activeFilterKind = filterKind;
                InvalidateScanResults();
            }
            return true;
        }

        /// <summary>
        /// Cooldown-free lookup for the nearest undiscovered target matching the active
        /// category filter. Returns false when disposed or when no filter is selected.
        /// </summary>
        public bool TryPreviewNearestForActiveFilter(
            out RpgMapReconPing nearest,
            float maxRadiusTiles = 2000f)
        {
            nearest = default;
            if (IsDisposed || _bootstrapper.IsDisposed || !_activeFilterKind.HasValue)
            {
                return false;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            return _scanner.TryFindNearestByKind(
                facade.CurrentMapId,
                facade.Session.Host.PlayerPosition,
                _activeFilterKind.Value,
                out nearest,
                maxRadiusTiles);
        }

        public void UpdateCooldownDisplay(float nowSeconds)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return;

            // A successful same-map load can change progress and position
            // without changing the region ID. Never retain pre-load pings.
            if (_lastScanMapId.HasValue &&
                (_lastScanMapId.Value != _bootstrapper.Driver.Facade.CurrentMapId ||
                 _lastScanRestoreRevision != _bootstrapper.SaveRestoreRevision))
            {
                InvalidateScanResults();
            }

            if (!_scanner.IsValidPulseClock(nowSeconds))
            {
                if (_renderedLanguage != RpgUiLocalization.Language)
                    RenderLocalizedCopy(RpgUiLocalization.Language);
                return;
            }

            _currentClockSeconds = nowSeconds;
            float remaining = _scanner.GetRemainingCooldown(nowSeconds);
            bool ready = remaining <= 0f;
            _scanButton.interactable = ready && (_canReceiveWorldInput == null || _canReceiveWorldInput());
            // The clock and modal ownership still update every frame; only
            // format the label at visible seconds and retint on readiness changes.
            int? displayedSeconds = ready ? (int?)null : Mathf.CeilToInt(remaining);
            string language = RpgUiLocalization.Language;
            if (_hasRenderedCooldown && _renderedCooldownSeconds == displayedSeconds)
            {
                if (_renderedLanguage != language)
                    RenderLocalizedCopy(language);
                return;
            }

            if (!_hasRenderedCooldown || _renderedCooldownSeconds.HasValue == ready)
            {
                var img = _scanButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = ready
                        ? new Color(0.18f, 0.36f, 0.44f, 0.95f)
                        : new Color(0.16f, 0.18f, 0.22f, 0.72f);
                }
            }

            _hasRenderedCooldown = true;
            _renderedCooldownSeconds = displayedSeconds;
            if (_renderedLanguage != language)
                RenderLocalizedCopy(language);
            else
                RenderCooldownLabel(language == RpgUiLocalization.Chinese);
        }

        private bool CanReceiveInput()
        {
            return !IsDisposed && !_bootstrapper.IsDisposed && _canvas != null && _canvas.isActiveAndEnabled &&
                (_canReceiveWorldInput == null || _canReceiveWorldInput());
        }

        public bool TryClickPulseScan(float nowSeconds)
        {
            if (!CanReceiveInput() || !_scanner.IsValidPulseClock(nowSeconds))
            {
                return false;
            }

            UpdateCooldownDisplay(nowSeconds);
            if (!IsScanButtonInteractable)
            {
                return false;
            }

            _scanButton.onClick.Invoke();
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= HandleLanguageChanged;
            if (_scanButton != null)
            {
                _scanButton.onClick.RemoveAllListeners();
            }

            _lastPings.Clear();
            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private void HandleLanguageChanged()
        {
            if (IsDisposed)
            {
                RpgUiLocalization.Changed -= HandleLanguageChanged;
                return;
            }

            string language = RpgUiLocalization.Language;
            if (_renderedLanguage == language)
            {
                return;
            }

            RenderLocalizedCopy(language);
        }

        private void HandleScanButtonClicked()
        {
            if (!IsScanButtonInteractable)
            {
                return;
            }

            float scanTime = _currentClockSeconds;

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            Vector2 playerPos = facade.Session.Host.PlayerPosition;
            RpgMapAtmosphereSnapshot atmo = facade.Atmosphere.GetSnapshot(mapId);

            if (_scanner.TryPulseScan(
                mapId,
                playerPos,
                scanTime,
                out List<RpgMapReconPing> pings,
                out string banner,
                visibilityMultiplier: atmo.PatrolDetectionMultiplier,
                maxResults: 3,
                filterKind: _activeFilterKind))
            {
                _lastScanMapId = mapId;
                _lastScanRestoreRevision = _bootstrapper.SaveRestoreRevision;
                _lastPings.Clear();
                _lastPings.AddRange(pings);
                _status = ReconStatus.Results;
            }
            else
            {
                _status = ReconStatus.Failed;
            }

            _scannerBannerZh = banner;
            UpdateCooldownDisplay(scanTime);
            RenderLocalizedCopy(RpgUiLocalization.Language);
        }

        private void InvalidateScanResults()
        {
            _lastScanMapId = null;
            _lastPings.Clear();
            _status = ReconStatus.Rescan;
            RenderLocalizedCopy(RpgUiLocalization.Language);
        }

        private void RenderCooldownLabel(bool zh)
        {
            string language = zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
            _scanButtonLabel.text = _renderedCooldownSeconds.HasValue
                ? string.Format(RpgUiLocalization.Get("map.recon.button.cooldown", language),
                    _renderedCooldownSeconds.Value)
                : RpgUiLocalization.Get("map.recon.button.ready", language);
        }

        private void RenderLocalizedCopy(string language)
        {
            _renderedLanguage = language;
            bool zh = language == RpgUiLocalization.Chinese;
            RenderCooldownLabel(zh);

            string filter = zh ? ActiveFilterLabelZh : ResolveFilterLabelEn(_activeFilterKind);
            switch (_status)
            {
                case ReconStatus.Results:
                    string result = zh
                        ? (_lastPings.Count > 0
                            ? string.Format(RpgUiLocalization.Get("map.recon.result.found", RpgUiLocalization.Chinese), _lastPings.Count)
                            : _scannerBannerZh)
                        : (_lastPings.Count == 0 ? RpgUiLocalization.Get("map.recon.result.none", RpgUiLocalization.English)
                            : _lastPings.Count == 1 ? RpgUiLocalization.Get("map.recon.result.found_one", RpgUiLocalization.English)
                            : string.Format(RpgUiLocalization.Get("map.recon.result.found", RpgUiLocalization.English), _lastPings.Count));
                    _bannerText.text = _activeFilterKind.HasValue ? "[" + filter + "] " + result : result;
                    break;
                case ReconStatus.Failed:
                    // The scanner's diagnostic remains exact in Chinese. It does not
                    // expose a typed failure reason for an English translation.
                    _bannerText.text = zh ? _scannerBannerZh : RpgUiLocalization.Get("map.recon.result.unavailable", RpgUiLocalization.English);
                    break;
                case ReconStatus.Rescan:
                    _bannerText.text = "[" + filter + "] " +
                        (zh ? RpgUiLocalization.Get("map.recon.result.rescan", RpgUiLocalization.Chinese) : RpgUiLocalization.Get("map.recon.result.rescan", RpgUiLocalization.English));
                    break;
                default:
                    _bannerText.text = zh ? RpgUiLocalization.Get("map.recon.result.prompt", RpgUiLocalization.Chinese) : RpgUiLocalization.Get("map.recon.result.prompt", RpgUiLocalization.English);
                    break;
            }

            var rows = new StringBuilder(160);
            for (int i = 0; i < _lastPings.Count; i++)
            {
                if (i > 0)
                    rows.Append('\n');
                var ping = _lastPings[i];
                rows.Append(i + 1).Append(". ");
                if (zh)
                    rows.Append(ping.FormattedPingZh);
                else
                    rows.Append(string.Format(RpgUiLocalization.Get("map.recon.ping.line", RpgUiLocalization.English),
                        ResolveFilterLabelEn(ping.Kind),
                        string.IsNullOrEmpty(ping.TitleEn) ? ping.TitleZh : ping.TitleEn,
                        ResolveDirectionEn(ping.DirectionZh),
                        Mathf.CeilToInt(ping.DistanceTiles)));
            }

            _pingsText.text = rows.ToString();
            ResizeForPings();
        }

        private static string ResolveFilterLabelEn(RpgMapReconPingKind? kind)
        {
            switch (kind)
            {
                case RpgMapReconPingKind.HiddenCache: return RpgUiLocalization.Get("map.recon.filter.hidden_cache", RpgUiLocalization.English);
                case RpgMapReconPingKind.LockedShortcut: return RpgUiLocalization.Get("map.recon.filter.locked_shortcut", RpgUiLocalization.English);
                case RpgMapReconPingKind.UnheardRumorNpc: return RpgUiLocalization.Get("map.recon.filter.rumor_npc", RpgUiLocalization.English);
                case RpgMapReconPingKind.UninspectedStorySpot: return RpgUiLocalization.Get("map.recon.filter.story_spot", RpgUiLocalization.English);
                case RpgMapReconPingKind.AmbientEventZone: return RpgUiLocalization.Get("map.recon.filter.ambient_zone", RpgUiLocalization.English);
                default: return RpgUiLocalization.Get("map.recon.filter.all", RpgUiLocalization.English);
            }
        }

        private static string ResolveDirectionEn(string direction)
        {
            if (string.IsNullOrEmpty(direction))
                return RpgUiLocalization.Get("map.recon.direction.unknown", RpgUiLocalization.English);
            // The scanner reports its compass words from the Chinese table;
            // match them there and answer with the English entry.
            if (direction == RpgUiLocalization.Get("map.recon.direction.east", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.east", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.northeast", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.northeast", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.north", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.north", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.northwest", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.northwest", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.west", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.west", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.southwest", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.southwest", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.south", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.south", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.southeast", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.southeast", RpgUiLocalization.English);
            if (direction == RpgUiLocalization.Get("map.recon.direction.here", RpgUiLocalization.Chinese))
                return RpgUiLocalization.Get("map.recon.direction.here", RpgUiLocalization.English);
            return direction;
        }

        internal void LayoutForBottomHud(bool portrait)
        {
            if (_portraitBottomHud == portrait)
                return;

            _portraitBottomHud = portrait;
            _scanButtonLabel.fontSize = portrait ? 44 : 14;
            _bannerText.fontSize = portrait ? 44 : 14;
            _pingsText.fontSize = portrait ? 44 : 16;
            ResizeForPings();
        }

        private void ResizeForPings()
        {
            // Keep the scan controls a fixed height, and reserve the measured
            // wrapped text height rather than clipping long ambient captions.
            float width = _portraitBottomHud ? 1120f : 460f;
            float headerHeight = _portraitBottomHud ? PortraitHeaderMinTouchTargetHeight : 32f;
            float headerTop = _portraitBottomHud ? 20f : 9f;
            if (_renderedLanguage == RpgUiLocalization.English)
            {
                // Expand only the English header when its authored text wraps.
                headerHeight = Mathf.Max(headerHeight, Mathf.Ceil(Mathf.Max(
                    PreferredHeight(_scanButtonLabel, width * 0.29f),
                    PreferredHeight(_bannerText, width * 0.63f))) + 4f);
            }
            float gap = _portraitBottomHud ? 12f : 5f;
            float bottom = _portraitBottomHud ? 18f : 7f;
            float minHeight = _portraitBottomHud ? PortraitMinPanelHeight : 118f;
            var pingsRect = _pingsText.rectTransform;
            float textWidth = width * 0.94f;
            float preferred = PreferredHeight(_pingsText, textWidth);
            float height = Mathf.Max(minHeight, headerTop + headerHeight + gap + bottom +
                Mathf.Ceil(preferred) + 4f);
            _barRect.sizeDelta = new Vector2(width, height);
            SetHeaderBounds(_scanButton.GetComponent<RectTransform>(), 0.03f, 0.32f, headerTop, headerHeight);
            SetHeaderBounds(_bannerText.rectTransform, 0.34f, 0.97f, headerTop, headerHeight);
            pingsRect.anchorMin = new Vector2(0.03f, 0f);
            pingsRect.anchorMax = new Vector2(0.97f, 1f);
            pingsRect.offsetMin = new Vector2(0f, bottom);
            pingsRect.offsetMax = new Vector2(0f, -(headerTop + headerHeight + gap));
        }

        private static float PreferredHeight(Text label, float width)
        {
            var settings = label.GetGenerationSettings(new Vector2(width, 0f));
            return label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) /
                label.pixelsPerUnit;
        }

        private static void SetHeaderBounds(RectTransform rect, float left, float right,
            float top, float height)
        {
            rect.anchorMin = new Vector2(left, 1f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.offsetMin = new Vector2(0f, -(top + height));
            rect.offsetMax = new Vector2(0f, -top);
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
            var background = go.GetComponent<Image>();
            background.color = color;
            // Passive recon readouts must not consume pointer input.
            background.raycastTarget = false;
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
            image.color = new Color(0.18f, 0.36f, 0.44f, 0.95f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = image;
            btn.interactable = true;
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            labelText = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, 14, TextAnchor.MiddleCenter,
                Color.white);
            labelText.text = label;
            return btn;
        }
    }
}
