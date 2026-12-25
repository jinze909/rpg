using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Fixed-resolution downsampled minimap, expandable world-overview map,
    /// 6-category landmark pin overlay, and live 8-direction quest wayfinding
    /// compass HUD for world-map RPG maps. Bounds minimap texture memory to a
    /// crisp ~192x112 RGBA32 texture regardless of multi-million-tile map scale.
    /// </summary>
    public sealed class RpgMapMinimapHud : IDisposable
    {
        public const int DefaultTextureWidth = 192;
        public const int DefaultTextureHeight = 112;

        // M10: Profiler markers for the per-frame player pin / compass text
        // update and the landmark pin visibility refresh it drives.
        internal static readonly ProfilerMarker UpdatePlayerAndCompassMarker =
            new ProfilerMarker("Rpg.RpgMapMinimapHud.UpdatePlayerAndCompass");
        internal static readonly ProfilerMarker RefreshLandmarkPinsMarker =
            new ProfilerMarker("Rpg.RpgMapMinimapHud.RefreshLandmarkPins");

        private readonly RpgExpandedMapSpec spec;
        private readonly bool useEnglish;
        private readonly RpgMapExplorationTracker tracker;
        private readonly GameObject rootObject;
        private readonly RectTransform mapPanelRect;
        private readonly RawImage mapImage;
        private readonly Texture2D minimapTexture;
        private readonly RectTransform playerPin;
        private readonly RectTransform threatPin;
        private readonly Text compassText;
        private readonly RectTransform compassBounds;
        private readonly RectMask2D compassClip;
        private readonly Dictionary<string, Image> landmarkPins = new Dictionary<string, Image>(StringComparer.Ordinal);
        private readonly IReadOnlyList<RpgMapLandmarkMarker> markers;
        private Vector2 lastValidPlayerTile;
        private bool hasValidPlayerTile;
        private bool overviewMode;
        private bool portraitCompass;
        private bool disposed;

        public GameObject RootObject => rootObject;
        public Texture2D MinimapTexture => minimapTexture;
        public int TextureWidth => minimapTexture != null ? minimapTexture.width : 0;
        public int TextureHeight => minimapTexture != null ? minimapTexture.height : 0;
        public int PinCount => landmarkPins.Count;
        public bool IsOverviewMode => overviewMode;
        public string LastCompassText => compassText != null ? compassText.text : string.Empty;
        public bool IsDisposed => disposed || rootObject == null;

        public RpgMapMinimapHud(
            Transform parent,
            RpgExpandedMapSpec spec,
            Func<int, int, int> tileSampler,
            bool useHarborPalette,
            RpgMapExplorationTracker tracker,
            int textureWidth = DefaultTextureWidth,
            int textureHeight = DefaultTextureHeight,
            bool useEnglish = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (tileSampler == null) throw new ArgumentNullException(nameof(tileSampler));
            if (tracker == null) throw new ArgumentNullException(nameof(tracker));
            if (textureWidth <= 0) throw new ArgumentOutOfRangeException(nameof(textureWidth));
            if (textureHeight <= 0) throw new ArgumentOutOfRangeException(nameof(textureHeight));

            this.spec = spec;
            this.useEnglish = useEnglish;
            this.tracker = tracker;
            markers = RpgWorldLandmarkCatalog.GetMarkers(spec.MapId);

            rootObject = new GameObject("RpgMapMinimapHud_" + spec.MapId,
                typeof(RectTransform), typeof(Canvas));
            rootObject.transform.SetParent(parent, false);
            try
            {
                var canvas = rootObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 40;

                // Share the world HUD's reference scale so an expanded map does not
                // consume a disproportionate amount of the screen at lower resolutions.
                var scaler = rootObject.AddComponent<CanvasScaler>();
                RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

                minimapTexture = BuildDownsampledTexture(
                    spec.ExpandedWidth, spec.ExpandedHeight,
                    textureWidth, textureHeight, tileSampler, useHarborPalette);

                var panelObj = new GameObject("MapPanel", typeof(RectTransform), typeof(Image));
                panelObj.transform.SetParent(rootObject.transform, false);
                mapPanelRect = panelObj.GetComponent<RectTransform>();
                mapPanelRect.anchorMin = new Vector2(1f, 1f);
                mapPanelRect.anchorMax = new Vector2(1f, 1f);
                mapPanelRect.pivot = new Vector2(1f, 1f);
                mapPanelRect.anchoredPosition = new Vector2(-16f, -16f);
                mapPanelRect.sizeDelta = new Vector2(224f, 136f);
                panelObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.11f, 0.88f);

                var rawObj = new GameObject("MinimapImage", typeof(RectTransform), typeof(RawImage));
                rawObj.transform.SetParent(panelObj.transform, false);
                var rawRect = rawObj.GetComponent<RectTransform>();
                rawRect.anchorMin = new Vector2(0.03f, 0.05f);
                rawRect.anchorMax = new Vector2(0.97f, 0.95f);
                rawRect.offsetMin = Vector2.zero;
                rawRect.offsetMax = Vector2.zero;
                mapImage = rawObj.GetComponent<RawImage>();
                mapImage.texture = minimapTexture;

                for (int i = 0; i < markers.Count; i++)
                {
                    RpgMapLandmarkMarker m = markers[i];
                    var pinObj = new GameObject("Pin_" + m.Id, typeof(RectTransform), typeof(Image));
                    pinObj.transform.SetParent(rawObj.transform, false);
                    var pinRect = pinObj.GetComponent<RectTransform>();
                    float nx = Mathf.Clamp01((m.Tile.x + 0.5f) / spec.ExpandedWidth);
                    float ny = Mathf.Clamp01((m.Tile.y + 0.5f) / spec.ExpandedHeight);
                    pinRect.anchorMin = new Vector2(nx, ny);
                    pinRect.anchorMax = new Vector2(nx, ny);
                    pinRect.sizeDelta = m.Category == RpgMapMarkerCategory.MainStory
                        ? new Vector2(7f, 7f)
                        : new Vector2(5f, 5f);
                    var img = pinObj.GetComponent<Image>();
                    img.color = CategoryColor(m.Category);
                    landmarkPins[m.Id] = img;
                }

                var threatObj = new GameObject("ThreatPin", typeof(RectTransform), typeof(Image));
                threatObj.transform.SetParent(rawObj.transform, false);
                threatPin = threatObj.GetComponent<RectTransform>();
                threatPin.sizeDelta = new Vector2(6f, 6f);
                threatObj.GetComponent<Image>().color = new Color(1.0f, 0.20f, 0.20f, 1f);
                threatObj.SetActive(false);

                var playerObj = new GameObject("PlayerPin", typeof(RectTransform), typeof(Image));
                playerObj.transform.SetParent(rawObj.transform, false);
                playerPin = playerObj.GetComponent<RectTransform>();
                playerPin.sizeDelta = new Vector2(7f, 7f);
                playerObj.GetComponent<Image>().color = Color.white;

                // Portrait glyph ink must stay inside the reserved navigation region,
                // even if the font mesh overhangs its measured text rectangle.
                var boundsObject = new GameObject("CompassBannerBounds", typeof(RectTransform));
                boundsObject.transform.SetParent(rootObject.transform, false);
                compassBounds = boundsObject.GetComponent<RectTransform>();
                compassBounds.anchorMin = compassBounds.anchorMax = Vector2.one;
                compassBounds.pivot = Vector2.one;
                compassBounds.anchoredPosition = new Vector2(mapPanelRect.anchoredPosition.x,
                    mapPanelRect.anchoredPosition.y - mapPanelRect.sizeDelta.y - 6f);
                compassBounds.sizeDelta = new Vector2(420f, 54f);
                compassClip = boundsObject.AddComponent<RectMask2D>();
                compassClip.enabled = false;

                var compassObj = new GameObject("CompassBanner", typeof(RectTransform), typeof(RpgCjkText));
                compassObj.transform.SetParent(compassBounds, false);
                var compassRect = compassObj.GetComponent<RectTransform>();
                compassRect.anchorMin = Vector2.zero;
                compassRect.anchorMax = Vector2.one;
                compassRect.pivot = Vector2.one;
                compassRect.offsetMin = compassRect.offsetMax = Vector2.zero;
                compassText = compassObj.GetComponent<RpgCjkText>();
                compassText.font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
                compassText.fontSize = 16;
                compassText.resizeTextForBestFit = true;
                compassText.resizeTextMinSize = 10;
                compassText.resizeTextMaxSize = 16;
                compassText.alignment = TextAnchor.UpperRight;
                compassText.color = new Color(0.95f, 0.93f, 0.86f, 1f);
                RpgCjkText.FollowTextSize(compassText);

                ApplyLiveCompassLayout();
                RefreshLandmarkPins();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public static Color CategoryColor(RpgMapMarkerCategory category)
        {
            switch (category)
            {
                case RpgMapMarkerCategory.MainStory: return new Color(1.0f, 0.85f, 0.25f, 1f);
                case RpgMapMarkerCategory.LandmarkQuest: return new Color(0.98f, 0.62f, 0.22f, 1f);
                case RpgMapMarkerCategory.FastTravelBeacon: return new Color(0.26f, 0.88f, 0.96f, 1f);
                case RpgMapMarkerCategory.CampAndSupply: return new Color(0.34f, 0.86f, 0.48f, 1f);
                case RpgMapMarkerCategory.LoreArchive: return new Color(0.76f, 0.62f, 0.96f, 1f);
                case RpgMapMarkerCategory.DangerZone: return new Color(0.94f, 0.30f, 0.28f, 1f);
                default: return Color.white;
            }
        }

        public bool SetOverviewMode(bool expandedOverview)
        {
            if (IsDisposed)
                return false;
            overviewMode = expandedOverview;
            mapPanelRect.sizeDelta = overviewMode
                ? new Vector2(480f, 280f)
                : new Vector2(224f, 136f);
            // Both views share the same top-right anchor. Keep navigation below
            // the map instead of covering its pins when the overview expands.
            compassBounds.anchoredPosition = new Vector2(mapPanelRect.anchoredPosition.x,
                mapPanelRect.anchoredPosition.y - mapPanelRect.sizeDelta.y - 6f);
            RefreshLandmarkPins();
            return true;
        }

        public int VisiblePinCount
        {
            get
            {
                if (IsDisposed) return 0;
                int count = 0;
                foreach (KeyValuePair<string, Image> kvp in landmarkPins)
                {
                    if (kvp.Value != null && kvp.Value.gameObject.activeSelf)
                        count++;
                }
                return count;
            }
        }

        public bool UpdatePlayerAndCompass(Vector2 playerTile, string currentDistrictZh = null)
        {
            if (IsDisposed || !IsFinite(playerTile))
                return false;
            using (UpdatePlayerAndCompassMarker.Auto())
            {
                ApplyLiveCompassLayout();
                UpdatePlayerAndCompassCore(playerTile, currentDistrictZh);
            }
            return true;
        }

        // The banner alone changes on narrow screens. The existing map/pin and
        // right anchor are intentionally unchanged, including while expanded.
        public void LayoutCompassForViewportAspect(float aspect)
        {
            if (IsDisposed)
                return;
            bool portrait = aspect > 0f && aspect <= 0.60f;
            if (portraitCompass == portrait)
                return;

            portraitCompass = portrait;
            compassText.fontSize = portrait ? 44 : 16;
            compassText.resizeTextMinSize = portrait ? 24 : 10;
            compassText.resizeTextMaxSize = portrait ? 44 : 16;
            compassBounds.sizeDelta = portrait ? new Vector2(464f, 244f) : new Vector2(420f, 54f);
            compassClip.enabled = portrait;
        }

        private void ApplyLiveCompassLayout()
        {
            if (Application.isPlaying && Screen.height > 0)
                LayoutCompassForViewportAspect((float)Screen.width / Screen.height);
        }

        private void UpdatePlayerAndCompassCore(Vector2 playerTile, string currentDistrictZh)
        {
            lastValidPlayerTile = playerTile;
            hasValidPlayerTile = true;

            float nx = Mathf.Clamp01(playerTile.x / spec.ExpandedWidth);
            float ny = Mathf.Clamp01(playerTile.y / spec.ExpandedHeight);
            playerPin.anchorMin = new Vector2(nx, ny);
            playerPin.anchorMax = new Vector2(nx, ny);

            RefreshLandmarkPins();

            string district = string.IsNullOrEmpty(currentDistrictZh)
                ? (useEnglish ? spec.DisplayNameEn : spec.DisplayNameZh) : currentDistrictZh;
            string header = string.Format(Copy("map.minimap.header"), district,
                tracker.DiscoveredMarkerCount, tracker.TotalMarkerCount,
                tracker.CompletedQuestCount, tracker.TotalQuestCount);
            if (tracker.TryGetWayfindingReading(playerTile, out RpgWayfindingReading reading))
            {
                int distTiles = Mathf.RoundToInt(reading.DistanceTiles);
                if (useEnglish)
                {
                    string title = RpgWorldLandmarkCatalog.TryGetQuest(spec.MapId, reading.TargetId, out var quest)
                        ? quest.TitleEn : RpgWorldLandmarkCatalog.TryGetMarker(spec.MapId, reading.TargetId, out var marker)
                            ? marker.TitleEn : reading.TitleZh;
                    compassText.text = header + "\n" + string.Format(Copy("map.minimap.tracking"), title,
                        EnglishBearing(reading.CompassDirectionZh), distTiles);
                }
                else
                    compassText.text = header + "\n" + string.Format(Copy("map.minimap.tracking"), reading.TitleZh,
                        reading.CompassDirectionZh, distTiles);
            }
            else
            {
                compassText.text = header;
            }
        }

        // The minimap is built for one language (useEnglish); read that locale.
        private string Copy(string key) =>
            RpgUiLocalization.Get(key, useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);

        // Pairs a Chinese compass word (zh of map.waypoint.compass.*) with its
        // short English bearing (en of map.minimap.bearing.*).
        private static readonly (string compassKey, string bearingKey)[] Bearings =
        {
            ("map.waypoint.compass.east", "map.minimap.bearing.east"),
            ("map.waypoint.compass.northeast", "map.minimap.bearing.northeast"),
            ("map.waypoint.compass.north", "map.minimap.bearing.north"),
            ("map.waypoint.compass.northwest", "map.minimap.bearing.northwest"),
            ("map.waypoint.compass.west", "map.minimap.bearing.west"),
            ("map.waypoint.compass.southwest", "map.minimap.bearing.southwest"),
            ("map.waypoint.compass.south", "map.minimap.bearing.south"),
            ("map.waypoint.compass.southeast", "map.minimap.bearing.southeast")
        };

        // Anything that is not one of the eight compass words reads as "here".
        private static string EnglishBearing(string bearing)
        {
            foreach (var (compassKey, bearingKey) in Bearings)
            {
                if (bearing == RpgUiLocalization.Get(compassKey, RpgUiLocalization.Chinese))
                    return RpgUiLocalization.Get(bearingKey, RpgUiLocalization.English);
            }
            return RpgUiLocalization.Get("map.minimap.bearing.here", RpgUiLocalization.English);
        }

        public bool UpdateThreatMarker(Vector2 threatTile, bool visible)
        {
            if (IsDisposed)
                return false;
            if (!visible)
            {
                threatPin.gameObject.SetActive(false);
                return true;
            }
            if (!IsFinite(threatTile) || threatTile.x < 0f || threatTile.y < 0f ||
                threatTile.x >= spec.ExpandedWidth || threatTile.y >= spec.ExpandedHeight)
            {
                // Stale data must not leave a red pin at its previous position
                // or invent an enemy on the edge of the current region.
                threatPin.gameObject.SetActive(false);
                return false;
            }

            float nx = threatTile.x / spec.ExpandedWidth;
            float ny = threatTile.y / spec.ExpandedHeight;
            threatPin.anchorMin = new Vector2(nx, ny);
            threatPin.anchorMax = new Vector2(nx, ny);
            threatPin.gameObject.SetActive(true);
            return true;
        }

        public void RefreshLandmarkPins()
        {
            if (IsDisposed)
                return;
            using (RefreshLandmarkPinsMarker.Auto())
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    RpgMapLandmarkMarker m = markers[i];
                    if (!landmarkPins.TryGetValue(m.Id, out Image img) || img == null)
                        continue;
                    bool discovered = tracker.IsMarkerDiscovered(m.Id);
                    bool isTracked = string.Equals(tracker.TrackedMarkerId, m.Id, StringComparison.Ordinal);
                    bool isMain = m.Category == RpgMapMarkerCategory.MainStory;
                    bool show = overviewMode || discovered || isMain || isTracked;
                    img.gameObject.SetActive(show);
                    if (show)
                    {
                        Color c = CategoryColor(m.Category);
                        c.a = (discovered || isMain || isTracked) ? 1f : 0.45f;
                        img.color = c;
                    }
                }
            }
        }

        private static Texture2D BuildDownsampledTexture(
            int mapWidth, int mapHeight, int texWidth, int texHeight,
            Func<int, int, int> tileSampler, bool useHarborPalette)
        {
            var pixels = new Color32[texWidth * texHeight];
            for (int y = 0; y < texHeight; y++)
            {
                int ty = Mathf.Clamp((int)((long)y * mapHeight / texHeight), 0, mapHeight - 1);
                for (int x = 0; x < texWidth; x++)
                {
                    int tx = Mathf.Clamp((int)((long)x * mapWidth / texWidth), 0, mapWidth - 1);
                    int tileId = tileSampler(tx, ty);
                    pixels[y * texWidth + x] = SampleMinimapColor(tileId, useHarborPalette);
                }
            }

            var tex = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, mipChain: false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static Color32 SampleMinimapColor(int tileId, bool useHarborPalette)
        {
            if (useHarborPalette)
            {
                switch ((HarborTileKind)tileId)
                {
                    case HarborTileKind.WaterDeep: return new Color32(18, 30, 48, 255);
                    case HarborTileKind.WaterCalm:
                    case HarborTileKind.WaterShallow: return new Color32(28, 48, 70, 255);
                    case HarborTileKind.WaterFoam: return new Color32(66, 90, 114, 255);
                    case HarborTileKind.BridgePlank:
                    case HarborTileKind.BridgeCable: return new Color32(142, 110, 74, 255);
                    case HarborTileKind.QuayStone: return new Color32(84, 92, 102, 255);
                    default: return new Color32(52, 58, 66, 255);
                }
            }

            switch ((RpgTileKind)tileId)
            {
                case RpgTileKind.WallTop:
                case RpgTileKind.WallGrating:
                case RpgTileKind.WallCorner:
                case RpgTileKind.WallMoss:
                    return new Color32(20, 24, 32, 255);
                case RpgTileKind.GateClosed:
                    return new Color32(160, 96, 52, 255);
                case RpgTileKind.BellPedestal:
                case RpgTileKind.ExtractionHatch:
                    return new Color32(198, 158, 80, 255);
                default:
                    return new Color32(76, 88, 102, 255);
            }
        }

        private static bool IsFinite(Vector2 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
                !float.IsNaN(v.y) && !float.IsInfinity(v.y);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            landmarkPins.Clear();
            RpgPresentationMath.DestroySafe(rootObject);
            RpgPresentationMath.DestroySafe(minimapTexture);
        }
    }
}
