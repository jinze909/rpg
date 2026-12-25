using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Compact non-modal UGUI Weather &amp; Ambient Window Advisory badge bound to
    /// RpgMapSceneBootstrapper and RpgMapWeatherTravelAdvisoryService.
    /// Renders color-coded travel risk status, tactical advisory text, next phase
    /// countdown, 4-region weather digest readout, and nearest ambient micro-event
    /// window under a zero-leak lifecycle.
    /// </summary>
    public sealed class RpgMapWeatherAdvisoryHudBadge : IDisposable
    {
        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Image _riskPillImage;
        private readonly RectTransform _cardRect;
        private readonly Text _riskPillText;
        private readonly Text _advisoryText;
        private readonly Text _ambientForecastText;
        private readonly Font _font;
        private RpgMapTravelRiskLevel _lastRiskLevel;
        private bool _lastRecommendCampfireRest;
        private readonly RpgMapAtmosphereSnapshot[] _digestSnapshots =
            new RpgMapAtmosphereSnapshot[RpgExpandedWorldScale.AllSpecs.Count];
        private RpgMapTravelAdvisoryReport _currentReport;
        private RpgMapAtmosphereSnapshot _currentSnapshot;
        private float _digestElapsedSeconds;
        private RpgMapWorldWeatherDigest? _lastWorldDigest;
        private bool _disposed;

        public bool IsDisposed => _disposed || _rootObject == null;
        internal RectTransform PanelRect => _cardRect;
        public RpgMapTravelRiskLevel LastRiskLevel => _lastRiskLevel;
        public bool LastRecommendCampfireRest => _lastRecommendCampfireRest;
        public RpgMapWorldWeatherDigest LastWorldDigest
        {
            get
            {
                if (!_lastWorldDigest.HasValue)
                {
                    _lastWorldDigest = RpgMapWeatherTravelAdvisoryService.BuildWorldWeatherDigest(
                        _digestSnapshots, _digestElapsedSeconds, _currentReport);
                }

                return _lastWorldDigest.Value;
            }
        }
        public int HazardousRegionCount => LastWorldDigest.HazardousRegionCount;
        public RpgWorldMapId SafestRegionMapId => LastWorldDigest.SafestMapId;
        public string WorldBulletinText => LastWorldDigest.WorldBulletinZh ?? string.Empty;
        public string RiskLabelText => _riskPillText != null ? _riskPillText.text : string.Empty;
        public string AdvisoryText => _advisoryText != null ? _advisoryText.text : string.Empty;
        public string AmbientForecastText => _ambientForecastText != null ? _ambientForecastText.text : string.Empty;

        public RpgMapWeatherAdvisoryHudBadge(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapWeatherAdvisoryHudBadge", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            var canvas = _rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 57;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject card = CreateBox(
                _rootObject.transform,
                "WeatherAdvisoryCard",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                // Keep the card top at 134, leaving the hotbar its required 8-unit gap.
                new Vector2(-16f, 16f), new Vector2(440f, 118f),
                new Color(0.07f, 0.09f, 0.13f, 0.88f));

            _cardRect = (RectTransform)card.transform;
            GameObject pill = CreateBox(
                card.transform,
                "RiskPill",
                new Vector2(0.03f, 0.62f), new Vector2(0.24f, 0.91f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                new Color(0.16f, 0.34f, 0.24f, 0.96f));
            var pillRect = pill.GetComponent<RectTransform>();
            pillRect.offsetMin = Vector2.zero;
            pillRect.offsetMax = Vector2.zero;
            _riskPillImage = pill.GetComponent<Image>();

            _riskPillText = CreateText(
                pill.transform,
                "RiskLabel",
                Vector2.zero, Vector2.one,
                _font, 14, TextAnchor.MiddleCenter,
                Color.white);

            _advisoryText = CreateText(
                card.transform,
                "AdvisoryLabel",
                new Vector2(0.26f, 0.44f), new Vector2(0.97f, 0.99f),
                _font, 14, TextAnchor.MiddleLeft,
                new Color(0.92f, 0.95f, 0.98f, 1f));

            _ambientForecastText = CreateText(
                card.transform,
                "AmbientForecastLabel",
                new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.43f),
                _font, 14, TextAnchor.MiddleLeft,
                new Color(0.78f, 0.88f, 0.96f, 1f));

            Refresh(0f);
            RpgUiLocalization.Changed += RenderCurrentReport;
        }

        internal void LayoutForBottomHud(bool portrait, float bottom)
        {
            Vector2 size = portrait ? new Vector2(1120f, 580f) : new Vector2(440f, 118f);
            Vector2 position = new Vector2(-16f, bottom);
            if (_cardRect.sizeDelta != size) _cardRect.sizeDelta = size;
            if (_cardRect.anchoredPosition != position) _cardRect.anchoredPosition = position;

            // At 320x800 the 1280-wide Expand canvas scales by 0.25.
            // Keep all advisory labels at least 12 physical pixels in that viewport.
            int fontSize = portrait ? 48 : 14;
            if (_advisoryText.fontSize == fontSize)
                return;

            int minFontSize = portrait ? 36 : 10;
            SetBestFitFontSize(_riskPillText, fontSize, minFontSize);
            SetBestFitFontSize(_advisoryText, fontSize, minFontSize);
            SetBestFitFontSize(_ambientForecastText, fontSize, minFontSize);
            // In portrait, stack the risk, advisory and forecast in separate rows.
            // Long localized advisories must not share a narrow column with the pill.
            // Reserve 162.4 logical units for the forecast (128 required by the
            // active-tide regression) and 272.6 for the advisory at 12 native px.
            var pill = _riskPillImage.rectTransform;
            pill.anchorMin = new Vector2(0.03f, portrait ? 0.81f : 0.62f);
            pill.anchorMax = new Vector2(portrait ? 0.60f : 0.24f, portrait ? 0.97f : 0.91f);
            _advisoryText.rectTransform.anchorMin = new Vector2(portrait ? 0.03f : 0.26f, portrait ? 0.33f : 0.44f);
            _advisoryText.rectTransform.anchorMax = new Vector2(0.97f, portrait ? 0.80f : 0.99f);
            _ambientForecastText.rectTransform.anchorMax = new Vector2(0.97f, portrait ? 0.32f : 0.43f);
        }

        public void Refresh(float elapsedSeconds = 0f)
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId currentMapId = facade.CurrentMapId;
            RpgMapAtmosphereSnapshot currentSnapshot = null;

            // Store the frame's weather and time, not the live service: a bulletin
            // requested later must still describe the last refresh.
            var specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                RpgMapAtmosphereSnapshot snapshot = facade.Atmosphere.GetSnapshot(specs[i].MapId);
                _digestSnapshots[i] = snapshot;
                if (snapshot.MapId == currentMapId)
                {
                    currentSnapshot = snapshot;
                }
            }

            // The visible badge needs only the current region's full forecast.
            currentSnapshot = currentSnapshot ?? facade.Atmosphere.GetSnapshot(currentMapId);
            RpgMapTravelAdvisoryReport report =
                RpgMapWeatherTravelAdvisoryService.BuildAdvisory(currentSnapshot, elapsedSeconds);
            _currentReport = report;
            _currentSnapshot = currentSnapshot;
            _digestElapsedSeconds = elapsedSeconds;
            _lastWorldDigest = null;

            _lastRiskLevel = report.RiskLevel;
            _lastRecommendCampfireRest = report.RecommendCampfireRest;
            RenderCurrentReport();
        }

        private void RenderCurrentReport()
        {
            if (IsDisposed || _bootstrapper.IsDisposed || _currentSnapshot == null)
                return;

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            RpgMapTravelAdvisoryReport report = _currentReport;
            _riskPillText.text = chinese ? report.RiskLabelZh : EnglishRisk(report.RiskLevel);
            _riskPillImage.color = ResolveRiskColor(report.RiskLevel);
            _advisoryText.text = chinese ? report.TacticalAdvisoryZh : EnglishAdvisory(_currentSnapshot, report);

            if (!RpgMapWeatherTravelAdvisoryService.IsValidAmbientClock(_digestElapsedSeconds))
            {
                _ambientForecastText.text = RpgUiLocalization.Get("map.weather.badge.forecast_unavailable");
            }
            else if (report.AmbientWindows.Count > 0)
            {
                RpgMapAmbientWindowForecast best = report.AmbientWindows[0];
                for (int i = 1; i < report.AmbientWindows.Count; i++)
                {
                    RpgMapAmbientWindowForecast cand = report.AmbientWindows[i];
                    if ((cand.IsCurrentlyActive && !best.IsCurrentlyActive) ||
                        (cand.IsCurrentlyActive == best.IsCurrentlyActive &&
                         cand.SecondsUntilNextChange < best.SecondsUntilNextChange))
                    {
                        best = cand;
                    }
                }

                int sec = Mathf.CeilToInt(best.SecondsUntilNextChange);
                string stateText = string.Format(RpgUiLocalization.Get(best.IsCurrentlyActive
                    ? "map.weather.badge.event_active"
                    : "map.weather.badge.event_next"), sec);
                _ambientForecastText.text = stateText + (chinese ? best.CaptionZh : EnglishAmbient(best.Kind));
            }
            else
            {
                _ambientForecastText.text = RpgUiLocalization.Get("map.weather.badge.no_events");
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RenderCurrentReport;
            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private static string EnglishRisk(RpgMapTravelRiskLevel risk) => RpgUiLocalization.Get(risk switch
        {
            RpgMapTravelRiskLevel.Hazardous => "map.weather.risk.hazardous",
            RpgMapTravelRiskLevel.Caution => "map.weather.risk.caution",
            RpgMapTravelRiskLevel.StealthAdvantage => "map.weather.risk.stealth",
            _ => "map.weather.risk.safe"
        }, RpgUiLocalization.English);

        private static string EnglishAdvisory(RpgMapAtmosphereSnapshot snapshot, RpgMapTravelAdvisoryReport report)
        {
            string weather = snapshot.Weather switch
            {
                RpgMapWeatherKind.MistFog => "Fog",
                RpgMapWeatherKind.RainDrizzle => "Drizzle",
                RpgMapWeatherKind.GaleStorm => "Gale",
                RpgMapWeatherKind.AshHaze => "Ash haze",
                _ => "Clear"
            };
            if (report.RecommendCampfireRest)
            {
                // The clock counts to the next time phase, not the end of the
                // recommended rest or a prediction that the gale will clear.
                return string.Format(RpgUiLocalization.Get("map.weather.badge.rest_clock", RpgUiLocalization.English),
                    weather, report.NextPhase, report.MinutesUntilNextPhase);
            }
            string advice = report.RiskLevel switch
            {
                RpgMapTravelRiskLevel.StealthAdvantage => "Poor patrol visibility favors stealth.",
                RpgMapTravelRiskLevel.Caution => "Pack rations and a lantern.",
                _ => "Good conditions for travel."
            };
            return weather + ": " + advice + " " + report.NextPhase + " in " +
                report.MinutesUntilNextPhase + " min.";
        }

        private static string EnglishAmbient(RpgAmbientMicroEventKind kind) => kind switch
        {
            RpgAmbientMicroEventKind.EchoTremor => "Echo tremor",
            RpgAmbientMicroEventKind.TideSurge => "Tide surge",
            RpgAmbientMicroEventKind.FogGust => "Fog gust",
            RpgAmbientMicroEventKind.LanternShift => "Lantern shift",
            RpgAmbientMicroEventKind.KilnPlume => "Kiln plume",
            _ => "Local event"
        };

        private static Color ResolveRiskColor(RpgMapTravelRiskLevel level)
        {
            switch (level)
            {
                case RpgMapTravelRiskLevel.Hazardous:
                    return new Color(0.56f, 0.16f, 0.16f, 0.96f);
                case RpgMapTravelRiskLevel.Caution:
                    return new Color(0.50f, 0.36f, 0.12f, 0.96f);
                case RpgMapTravelRiskLevel.StealthAdvantage:
                    return new Color(0.14f, 0.36f, 0.44f, 0.96f);
                case RpgMapTravelRiskLevel.Safe:
                default:
                    return new Color(0.16f, 0.36f, 0.24f, 0.96f);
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
            var image = go.GetComponent<Image>();
            image.color = color;
            // This HUD is informational, including when the controller attaches a raycaster.
            image.raycastTarget = false;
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
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 10;
            text.resizeTextMaxSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            RpgCjkText.FollowTextSize(text);
            return text;
        }

        private static void SetBestFitFontSize(Text label, int fontSize, int minFontSize)
        {
            label.fontSize = fontSize;
            label.resizeTextMinSize = minFontSize;
            label.resizeTextMaxSize = fontSize;
        }
    }
}
