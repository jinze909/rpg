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
        private const string EncounterBlockedStatus = "遭遇战进行中，结束后可旅行或休整";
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
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<RpgWorldMapId, Button> _travelButtons = new Dictionary<RpgWorldMapId, Button>();
        private RpgMapWorldAtlasSummary _lastAtlasSummary;
        private RpgWorldMapId _displayedMapId;
        private ulong _displayedRestoreRevision;
        private bool _campRestFeedbackPending;
        private RpgWorldMapId _restedMap;
        private ulong _restedRestoreRevision;
        private RpgLiveInnRestRecoveryZzzOverhaul _restEffect;
        private GameObject _focusBeforeOpen;
        private bool _visible;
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
            _font = ResolveUiFont();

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
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.90f, 0.66f, 1f));

            _campRestButton = CreateActionButton(
                panel.transform,
                "CampRestButton",
                new Vector2(0.70f, 0.86f), new Vector2(0.96f, 0.96f),
                "营地休整并存档",
                _font,
                true,
                HandleCampRestClicked);

            _statusBannerText = CreateText(
                panel.transform,
                "StatusBannerLabel",
                new Vector2(0.04f, 0.75f), new Vector2(0.96f, 0.84f),
                _font, 16, TextAnchor.MiddleLeft,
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
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            var system = EventSystem.current;
            if (!_visible)
                _focusBeforeOpen = system != null ? system.currentSelectedGameObject : null;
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

            _modalRect.sizeDelta = new Vector2(900f, portrait ? 1500f : 510f);
            SetLayout(_headerText.rectTransform, 0.04f, portrait ? 0.895f : 0.86f,
                portrait ? 0.96f : 0.68f, 0.96f);
            _headerText.fontSize = portrait ? 40 : 18;

            SetLayout((RectTransform)_campRestButton.transform, portrait ? 0.04f : 0.70f,
                portrait ? 0.800f : 0.86f, portrait ? 0.65f : 0.96f, portrait ? 0.892f : 0.96f);
            _campRestButton.GetComponentInChildren<Text>().fontSize = portrait ? 36 : 16;
            SetLayout(_statusBannerText.rectTransform, 0.04f, portrait ? 0.705f : 0.75f,
                0.96f, portrait ? 0.795f : 0.84f);
            _statusBannerText.fontSize = portrait ? 36 : 16;
            SetLayout((RectTransform)_rowContainer, 0.04f, portrait ? 0.025f : 0.06f,
                0.96f, portrait ? 0.695f : 0.72f);
            for (int i = 0; i < _spawnedRows.Count; i++)
                LayoutRegionRow(_spawnedRows[i], i, portrait);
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

        private static void LayoutRegionRow(GameObject row, int index, bool portrait)
        {
            var rect = (RectTransform)row.transform;
            float height = portrait ? 234f : 72f;
            float spacing = portrait ? 16f : 8f;
            rect.anchoredPosition = new Vector2(0f, -index * (height + spacing));
            rect.sizeDelta = new Vector2(0f, height);
            var caption = row.transform.Find("Label").GetComponent<Text>();
            SetLayout(caption.rectTransform, 0.02f, 0.08f, portrait ? 0.62f : 0.72f, 0.92f);
            caption.fontSize = portrait ? 36 : 16;
            var action = (RectTransform)row.transform.Find("TravelButton");
            SetLayout(action, portrait ? 0.65f : 0.74f, 0.14f, 0.98f, 0.86f);
            action.GetComponentInChildren<Text>().fontSize = portrait ? 36 : 16;
        }

        public bool Hide()
        {
            if (IsDisposed)
            {
                return false;
            }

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
            RpgWorldMapId? selectedRegion = null;
            if (keepFocus && !hadRestFocus)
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
            _campRestButton.GetComponentInChildren<Text>().text = encounterActive ? "战斗中" : "营地休整并存档";
            if (encounterActive)
            {
                _statusBannerText.text = EncounterBlockedStatus;
            }
            else if (_statusBannerText.text == EncounterBlockedStatus)
            {
                _statusBannerText.text = string.Empty;
            }

            RpgWorldMapId currentMap = _bootstrapper.Driver.Facade.CurrentMapId;
            _displayedMapId = currentMap;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            ulong quotedRestoreRevision = _displayedRestoreRevision;
            RpgMapAtmosphereSnapshot atmo = _bootstrapper.Driver.Facade.Atmosphere.GetSnapshot(currentMap);
            _headerText.text = "四境世界图册 · 第 " + atmo.DayCount + " 日 " + atmo.FormattedClock + " " + atmo.WeatherDisplayName;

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

                string rowLabel = entry.DisplayNameZh + "｜" + entry.Reputation.FactionNameZh +
                                  "（" + entry.Reputation.RankNameZh + "）｜悬赏 " +
                                  entry.ClaimedBounties + "/" + entry.TotalBounties;

                string btnLabel = isCurrent
                    ? "当前所在"
                    : (hasDirectRoute ? (encounterActive ? "战斗中" : "启程（" + route.TravelMinutesInGame + "分）") : "未直连");

                RpgWorldMapId capturedTarget = entry.MapId;
                Button travelBtn = SpawnRegionRow(
                    "RegionRow_" + entry.MapId,
                    i,
                    rowHeight,
                    rowSpacing,
                    rowLabel,
                    btnLabel,
                    hasDirectRoute && !encounterActive,
                    () => HandleTravelClicked(currentMap, quotedRestoreRevision, capturedTarget));

                _travelButtons[entry.MapId] = travelBtn;
            }
            if (keepFocus)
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

            _statusBannerText.text = "所在区域或存档已变化，请重新确认启程";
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
                _statusBannerText.text = travel.ArrivalBannerZh;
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

            _statusBannerText.text = "所在区域或存档已变化，请重新确认休整";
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
                _statusBannerText.text = summary.SummaryZh + "｜已存档";
            else
                _statusBannerText.text = "休整完成，自动存档失败：" + error;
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
            string label,
            string buttonLabel,
            bool interactable,
            Action onClick)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(_rowContainer, false);
            var rect = rowGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(index * (height + spacing)));
            rect.sizeDelta = new Vector2(0f, height);
            rowGo.GetComponent<Image>().color = new Color(0.12f, 0.15f, 0.20f, 0.88f);

            Text text = CreateText(
                rowGo.transform,
                "Label",
                new Vector2(0.02f, 0.08f), new Vector2(0.72f, 0.92f),
                _font, 16, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            Button btn = CreateActionButton(
                rowGo.transform,
                "TravelButton",
                new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f),
                buttonLabel,
                _font,
                interactable,
                onClick);

            if (_portrait)
                LayoutRegionRow(rowGo, index, true);
            RpgLiveUiArtSkinOverhaul.SkinButton(btn);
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
            _travelButtons.Clear();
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            RestoreOutsideFocus();
            _disposed = true;
            Canvas.preWillRenderCanvases -= RefreshLiveViewport;
            _visible = false;
            ClearRows();
            _campRestFeedbackPending = false;
            if (_restEffect != null)
                _restEffect.DestroyWorldOwned();
            DestroySafe(_rootObject);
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
            text.raycastTarget = false;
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
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = interactable
                ? new Color(0.22f, 0.30f, 0.38f, 0.95f)
                : new Color(0.16f, 0.18f, 0.21f, 0.70f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = image;
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    if (CanInvoke(btn))
                        onClick();
                });
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, 16, TextAnchor.MiddleCenter,
                interactable ? new Color(0.98f, 0.90f, 0.56f, 1f) : new Color(0.58f, 0.60f, 0.64f, 1f));
            txt.text = label;
            return btn;
        }

        private static Font ResolveUiFont()
        {
            // Atlas copy is currently authored in Chinese regardless of the
            // story locale. Use the existing pinned OFL CJK font, not the
            // Latin-only built-in font that produced blank labels in CI.
            Font font = Resources.Load<Font>("Fonts/RpgCjk");
            if (font == null || !font.HasCharacter('图') || !font.HasCharacter('战') ||
                !font.HasCharacter('营'))
            {
                throw new InvalidOperationException("The pinned atlas Chinese font is missing or lacks required glyphs.");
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
