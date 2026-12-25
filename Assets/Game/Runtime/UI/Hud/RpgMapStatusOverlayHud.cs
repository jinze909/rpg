using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Lightweight, zero-leak UGUI status overlay HUD bound to RpgMapRuntimeDriver.
    /// Displays active district, 24h clock & regional weather, nearest 8-direction waypoint
    /// guidance, Salt-Silver wallet balance, map completion percentage, and latest toast banner.
    /// </summary>
    public sealed class RpgMapStatusOverlayHud : IDisposable
    {
        internal static readonly ProfilerMarker ReadCompletionSummaryMarker =
            new ProfilerMarker("Rpg.RpgMapStatusOverlayHud.ReadCompletionSummary");

        private const float ToastVisibleSeconds = 4f;
        private readonly Func<float> _unscaledClock;
        private readonly GameObject _rootObject;
        private readonly Text _environmentText;
        private readonly Text _waypointAndEconomyText;
        private readonly Text _toastText;
        private readonly GameObject _toastPanel;
        private readonly RectTransform _environmentPanel;
        private readonly RectTransform _waypointPanel;
        private float _lastAspect = -1f;
        private string _lastDistrictName;
        private string _lastEnvironmentCaption;
        private string _lastWaypointCaption;
        private bool _lastEconomyIsChinese;
        private int _lastSilver;
        private int _lastCompletionPercent;
        private RpgMapRuntimeDriver _lastDriver;
        private bool _disposed;

        public bool IsDisposed => _disposed || _rootObject == null;
        public string EnvironmentReadout => _environmentText != null ? _environmentText.text : string.Empty;
        public string WaypointAndEconomyReadout => _waypointAndEconomyText != null ? _waypointAndEconomyText.text : string.Empty;
        public string ToastReadout => _toastText != null ? _toastText.text : string.Empty;
        public bool IsToastVisible => _toastPanel != null && _toastPanel.activeSelf;

        public RpgMapStatusOverlayHud(Transform parent, Func<float> unscaledClock = null)
        {
            _unscaledClock = unscaledClock ?? (() => Time.unscaledTime);
            _rootObject = new GameObject("MapStatusOverlayHud");
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            var canvas = _rootObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(ReferenceWidth, ReferenceHeight));

            Font font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            GameObject leftPanel = CreatePanel(
                _rootObject.transform,
                "EnvironmentStatusPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -16f), new Vector2(440f, 56f),
                new Color(0.08f, 0.10f, 0.13f, 0.82f));
            _environmentPanel = (RectTransform)leftPanel.transform;
            _environmentText = CreateLabel(leftPanel.transform, "EnvironmentLabel", font, 18, TextAnchor.MiddleLeft);

            GameObject rightPanel = CreatePanel(
                _rootObject.transform,
                "WaypointEconomyPanel",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -16f), new Vector2(460f, 56f),
                new Color(0.08f, 0.10f, 0.13f, 0.82f));
            _waypointPanel = (RectTransform)rightPanel.transform;
            _waypointAndEconomyText = CreateLabel(rightPanel.transform, "WaypointEconomyLabel", font, 18, TextAnchor.MiddleRight);

            _toastPanel = CreatePanel(
                _rootObject.transform,
                "ToastBannerPanel",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, ToastBottom), new Vector2(540f, 42f),
                new Color(0.14f, 0.11f, 0.08f, 0.90f));
            _toastText = CreateLabel(_toastPanel.transform, "ToastLabel", font, 17, TextAnchor.MiddleCenter);
            _toastPanel.SetActive(false);
            LayoutForViewportAspect(CurrentAspect());
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(_rootObject.transform);
            RpgUiLocalization.Changed += HandleLanguageChanged;
        }

        private const float ReferenceWidth = 1280f;
        private const float ReferenceHeight = 720f;
        private const float SidePadding = 16f;
        private const float ToastBottom = 20f;
        private const float StatusHeight = 56f;
        private const float NarrowPortraitAspect = 0.60f;
        private const float PortraitStatusWidth = 900f;
        // At 320 physical pixels wide the shared Expand scale is 0.25.
        // Allow up to three wrapped lines rather than shrinking the live
        // district and waypoint text down to unreadably small glyphs.
        private const float PortraitStatusHeight = 144f;
        // The environment contains district, clock/weather, and the optional
        // ambient event. Give this card an extra wrapped row without expanding the waypoints card.
        private const float PortraitEnvironmentHeight = 200f;
        private const float PortraitRowGap = 12f;
        private const int PortraitTextSize = 44;
        private const int PortraitMinTextSize = 36;

        /// <summary>
        /// The overlay's canvas size for a screen of this shape. Like every
        /// world-map HUD it uses the shared Expand fit of its 1280x720
        /// reference, so it is never narrower than 1280 or shorter than 720.
        /// </summary>
        internal static Vector2 LogicalCanvasSize(float aspect) =>
            RpgUiTheme.LogicalCanvasSize(aspect, new Vector2(ReferenceWidth, ReferenceHeight));

        private static float AvailableWidth(float aspect) =>
            Mathf.Max(1f, LogicalCanvasSize(aspect).x - 2f * SidePadding);

        /// <summary>
        /// Lower edge of the status rows, measured down from the top of the
        /// canvas. The other 1280x720 map HUD canvases share this Expand fit,
        /// so the value is already in their units.
        /// </summary>
        internal static float StatusRowsBottom(float aspect) =>
            IsNarrowPortrait(aspect)
                ? SidePadding + PortraitEnvironmentHeight + PortraitStatusHeight + PortraitRowGap
                : SidePadding + StatusHeight;

        private static bool IsNarrowPortrait(float aspect) => aspect > 0f && aspect <= NarrowPortraitAspect;

        internal void SetToastLift(float lift)
        {
            if (IsDisposed || _toastPanel == null)
                return;
            var rect = (RectTransform)_toastPanel.transform;
            var position = new Vector2(0f, ToastBottom + lift);
            if (rect.anchoredPosition != position)
                rect.anchoredPosition = position;
        }

        private static float CurrentAspect() =>
            (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);

        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed || aspect <= 0f || float.IsNaN(aspect) || float.IsInfinity(aspect) ||
                Mathf.Abs(aspect - _lastAspect) < 0.001f)
                return;

            bool wasPortrait = IsNarrowPortrait(_lastAspect);
            _lastAspect = aspect;
            // Expand guarantees a wide logical canvas, but a phone still maps
            // those units to few screen pixels. Stack and enlarge text there.
            float available = AvailableWidth(aspect);
            bool portrait = IsNarrowPortrait(aspect);
            float rowHeight = portrait ? PortraitStatusHeight : StatusHeight;
            float environmentHeight = portrait ? PortraitEnvironmentHeight : StatusHeight;
            _environmentPanel.sizeDelta = new Vector2(Mathf.Min(portrait ? PortraitStatusWidth : 440f, available), environmentHeight);
            _waypointPanel.sizeDelta = new Vector2(Mathf.Min(portrait ? PortraitStatusWidth : 460f, available), rowHeight);
            _waypointPanel.anchorMin = _waypointPanel.anchorMax =
                _waypointPanel.pivot = new Vector2(portrait ? 0f : 1f, 1f);
            _waypointPanel.anchoredPosition = portrait
                ? new Vector2(SidePadding, -(SidePadding + environmentHeight + PortraitRowGap))
                : new Vector2(-SidePadding, -SidePadding);
            _waypointAndEconomyText.alignment = portrait ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            SetStatusFontSize(_environmentText, portrait);
            SetStatusFontSize(_waypointAndEconomyText, portrait);
            if (wasPortrait != portrait)
                SetEnvironmentReadout(portrait);
            ((RectTransform)_toastPanel.transform).sizeDelta = new Vector2(Mathf.Min(540f, available), 42f);
        }

        private static void SetStatusFontSize(Text label, bool portrait)
        {
            int size = portrait ? PortraitTextSize : 18;
            label.fontSize = size;
            label.resizeTextMinSize = portrait ? PortraitMinTextSize : 12;
            label.resizeTextMaxSize = size;
        }

        private void SetEnvironmentReadout(bool portrait)
        {
            string caption = _lastEnvironmentCaption ?? string.Empty;
            // The unbroken weather/event segment could get discarded by
            // UGUI wrapping after the clock's middle dot on a narrow canvas.
            // "｜" is the caption's segment separator (a layout token, not copy).
            if (portrait)
                caption = caption.Replace("｜", "\n");
            _environmentText.text = string.IsNullOrEmpty(_lastDistrictName)
                ? caption : _lastDistrictName + "\n" + caption;
        }

        public bool SyncFromDriver(RpgMapRuntimeDriver driver)
        {
            if (IsDisposed || driver == null || !driver.IsInitialized)
            {
                return false;
            }

            LayoutForViewportAspect(CurrentAspect());
            return SyncReadoutsFromDriver(driver);
        }

        private bool SyncReadoutsFromDriver(RpgMapRuntimeDriver driver)
        {
            if (IsDisposed || driver == null || !driver.IsInitialized)
            {
                return false;
            }

            _lastDriver = driver;
            RpgMapGrandRuntimeFacade facade = driver.Facade;
            RpgMapCompletionSummary summary;
            using (ReadCompletionSummaryMarker.Auto())
                summary = facade.GetCompletionSummary();

            string districtName = string.Empty;
            Vector2 pos = facade.Session.Host.PlayerPosition;
            var tile = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
            if (RpgMapDistrictCatalog.TryResolveDistrictAtTile(facade.CurrentMapId, tile, out RpgMapDistrictDef dist))
            {
                districtName = dist.DisplayNameZh;
            }

            // Map travel, camp rest and save import can change the live
            // atmosphere while the modal router pauses normal world frames.
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            string envCaption = facade.ReadEnvironmentCaption(chinese);

            // Source values still come from the live map on every sync. Avoid
            // allocating a concatenated Text label while those values are unchanged.
            if (_lastDistrictName != districtName || _lastEnvironmentCaption != envCaption)
            {
                _lastDistrictName = districtName;
                _lastEnvironmentCaption = envCaption;
                SetEnvironmentReadout(IsNarrowPortrait(_lastAspect));
            }

            int silver = facade.BountyAndSupply.SaltSilverBalance;
            string wp = string.IsNullOrEmpty(driver.LastNearestWaypointReadoutZh)
                ? RpgUiLocalization.Get("map.status.no_waypoint")
                : driver.LastNearestWaypointReadoutZh;
            int completionPercent = summary.OverallCompletionPercent;
            if (_lastWaypointCaption != wp || _lastSilver != silver || _lastCompletionPercent != completionPercent ||
                _lastEconomyIsChinese != chinese)
            {
                _lastWaypointCaption = wp;
                _lastSilver = silver;
                _lastCompletionPercent = completionPercent;
                _lastEconomyIsChinese = chinese;
                string economy = string.Format(RpgUiLocalization.Get("map.status.economy"), silver, completionPercent);
                _waypointAndEconomyText.text = wp + "\n" + economy;
            }

            // Toast history stays available, but a display message stops
            // occupying the HUD even when no additional world event occurs.
            float age = _unscaledClock() - driver.LastToastTime;
            bool showToast = driver.RecentToasts.Count > 0 && age >= 0f && age < ToastVisibleSeconds;
            string toast = showToast ? driver.RecentToasts[driver.RecentToasts.Count - 1] : string.Empty;
            if (_toastText.text != toast)
                _toastText.text = toast;
            if (_toastPanel.activeSelf != showToast)
                _toastPanel.SetActive(showToast);

            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lastDriver = null;
            RpgUiLocalization.Changed -= HandleLanguageChanged;
            if (_rootObject != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_rootObject);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_rootObject);
                }
            }
        }

        private void HandleLanguageChanged()
        {
            if (IsDisposed)
            {
                _lastDriver = null;
                RpgUiLocalization.Changed -= HandleLanguageChanged;
                return;
            }

            if (_lastDriver != null && _lastDriver.IsInitialized)
            {
                SyncReadoutsFromDriver(_lastDriver);
            }
        }

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color backgroundColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = backgroundColor;
            img.raycastTarget = false;
            var edge = go.AddComponent<Outline>();
            edge.effectColor = RpgUiTheme.DialogueBorderColor;
            edge.effectDistance = new Vector2(1f, -1f);
            return go;
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int fontSize, TextAnchor alignment)
        {
            // Keep status overlay labels on the shared UGUI factory while preserving
            // the overlay's stretch bounds and best-fit sizing.
            Text text = RpgUiTheme.CreateLabel(parent, fontSize, Vector2.zero, Vector2.zero,
                new Color(0.95f, 0.93f, 0.87f, 1f));
            text.gameObject.name = name;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10f, 4f);
            rect.offsetMax = new Vector2(-10f, -4f);

            text.font = font;
            text.fontSize = fontSize;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = fontSize;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            RpgCjkText.FollowTextSize(text);
            return text;
        }
    }
}
