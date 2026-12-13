using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI DangerZone Bestiary &amp; Tactical Prep panel bound to
    /// RpgMapSceneBootstrapper. Lists all or filtered DangerZones on the active
    /// world-map map with threat tier, weakness hints, recommended camp supplies (+ owned count),
    /// codex summary &amp; remaining study Salt-Silver totals, fast-travel route guidance,
    /// and one-click or batch dossier study unlock.
    /// </summary>
    public sealed class RpgMapBestiaryHudPanel : IDisposable
    {
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 530f);
        private static readonly Vector2 NarrowPortraitModalSize = new Vector2(916f, 1520f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly Text _detailText;
        private readonly Text _emptyText;
        private readonly Button _filterButton;
        private readonly Button _tierButton;
        private readonly Button _closeButton;
        private readonly Font _font;
        private readonly Dictionary<string, string> _supplyNameById = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> _studyButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private bool _unstudiedOnly;
        private RpgMapThreatTier? _tierFilter;
        private RpgMapCodexSummary _lastCodexSummary;
        private int _studiedCount;
        private int _totalDossierCount;
        private int _remainingStudySilver;
        private RpgWorldMapId? _displayedMapId;
        private ulong _displayedRestoreRevision;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public bool UnstudiedOnly => _unstudiedOnly;
        public RpgMapThreatTier? TierFilter => _tierFilter;
        public RpgMapCodexSummary LastCodexSummary => _lastCodexSummary;
        public string CodexSummaryText => _lastCodexSummary.SummaryZh;
        public IReadOnlyList<string> RecommendedUnstudiedSupplyIds => _lastCodexSummary.RecommendedSupplyIds;
        public int StudiedCount => _studiedCount;
        public int TotalDossierCount => _totalDossierCount;
        public int RemainingStudySilver => _remainingStudySilver;
        public int DisplayedDossierRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string DetailText => _detailText != null ? _detailText.text : string.Empty;

        public RpgMapBestiaryHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            IReadOnlyList<RpgMapCampSupplyItemDef> supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplies.Count; i++)
            {
                _supplyNameById[supplies[i].Id] = supplies[i].DisplayNameZh;
            }

            _rootObject = new GameObject("MapBestiaryHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 64;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "BestiaryModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.08f, 0.11f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.92f), new Vector2(0.96f, 0.99f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.82f, 0.62f, 1f));

            _detailText = CreateText(
                modal.transform,
                "DetailLabel",
                new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.91f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.86f, 0.90f, 0.94f, 1f));

            var rowsGo = new GameObject("DossierRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.12f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.765f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _emptyText = CreateText(modal.transform, "EmptyDossierLabel",
                new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.58f),
                _font, 16, TextAnchor.MiddleCenter, Color.white);
            _emptyText.raycastTarget = false;

            _filterButton = CreateActionButton(modal.transform, "ToggleUnstudiedFilterButton",
                new Vector2(0.04f, 0.025f), new Vector2(0.32f, 0.105f),
                "显示：全部图鉴", _font, true, () => TrySetUnstudiedOnly(!_unstudiedOnly));
            _tierButton = CreateActionButton(modal.transform, "CycleDossierTierButton",
                new Vector2(0.35f, 0.025f), new Vector2(0.64f, 0.105f),
                "类型：全部", _font, true, () => TrySetTierFilter(NextTier(_tierFilter)));
            _closeButton = CreateActionButton(modal.transform, "CloseBestiaryButton",
                new Vector2(0.67f, 0.025f), new Vector2(0.96f, 0.105f),
                "关闭图鉴", _font, true, () => Hide());

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool nextNarrow = viewportAspect <= NarrowPortraitAspectThreshold;
            bool changed = nextNarrow != _isNarrowPortraitLayout;
            _isNarrowPortraitLayout = nextNarrow;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = NarrowPortraitModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.915f), new Vector2(0.96f, 0.980f));
                _headerText.fontSize = 26;

                SetAnchors(_detailText.rectTransform, new Vector2(0.04f, 0.800f), new Vector2(0.96f, 0.908f));
                _detailText.fontSize = 22;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.165f), new Vector2(0.96f, 0.790f));

                SetAnchors(_emptyText.rectTransform, new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.56f));
                _emptyText.fontSize = 24;

                SetAnchors(_filterButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.090f), new Vector2(0.49f, 0.148f));
                SetAnchors(_tierButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.090f), new Vector2(0.96f, 0.148f));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.022f), new Vector2(0.96f, 0.080f));
                SetButtonFontSize(_filterButton, 24);
                SetButtonFontSize(_tierButton, 24);
                SetButtonFontSize(_closeButton, 24);
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.92f), new Vector2(0.96f, 0.99f));
                _headerText.fontSize = 18;

                SetAnchors(_detailText.rectTransform, new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.91f));
                _detailText.fontSize = 16;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.765f));

                SetAnchors(_emptyText.rectTransform, new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.58f));
                _emptyText.fontSize = 16;

                SetAnchors(_filterButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.025f), new Vector2(0.32f, 0.105f));
                SetAnchors(_tierButton.GetComponent<RectTransform>(), new Vector2(0.35f, 0.025f), new Vector2(0.64f, 0.105f));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.67f, 0.025f), new Vector2(0.96f, 0.105f));
                SetButtonFontSize(_filterButton, 16);
                SetButtonFontSize(_tierButton, 16);
                SetButtonFontSize(_closeButton, 16);
            }

            if (changed && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
            }

            _visible = true;
            _rootObject.SetActive(true);
            Refresh();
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

        public bool TrySetUnstudiedOnly(bool unstudiedOnly)
        {
            if (!IsPanelInteractable())
            {
                return false;
            }

            _unstudiedOnly = unstudiedOnly;
            Refresh();
            return true;
        }

        public bool TrySetTierFilter(RpgMapThreatTier? tierFilter)
        {
            if (!IsPanelInteractable() ||
                (tierFilter.HasValue && !Enum.IsDefined(typeof(RpgMapThreatTier), tierFilter.Value)))
            {
                return false;
            }

            _tierFilter = tierFilter;
            Refresh();
            return true;
        }

        public bool TryClickStudyDossier(string markerId)
        {
            if (string.IsNullOrEmpty(markerId) ||
                !_studyButtons.TryGetValue(markerId, out Button btn) ||
                !CanInvoke(btn) || !EnsureCurrentStudyView())
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        /// <summary>
        /// Idempotently studies all remaining unstudied DangerZone dossiers on the
        /// active map when the panel is visible and not locked by an ancestor CanvasGroup.
        /// </summary>
        public bool TryStudyAllUnstudied(out int studiedCount, out int totalSilverAwarded)
        {
            studiedCount = 0;
            totalSilverAwarded = 0;
            if (!IsPanelInteractable() || !EnsureCurrentStudyView())
            {
                return false;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            List<RpgMapDangerZoneDossier> dossiers =
                facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);

            for (int i = 0; i < dossiers.Count; i++)
            {
                RpgMapDangerZoneDossier d = dossiers[i];
                if (d.IsStudied)
                {
                    continue;
                }

                if (facade.ThreatCodex.TryRecordDangerZoneStudied(mapId, d.MarkerId, out RpgMapDangerZoneDossier studied))
                {
                    studiedCount++;
                    totalSilverAwarded += studied.Profile.CodexStudySilverBonus;
                }
            }

            if (studiedCount == 0)
            {
                return false;
            }

            _detailText.text = "已批量研读 " + studiedCount + " 份威胁图鉴，入账盐银 +" + totalSilverAwarded + "！";
            _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            Refresh();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgMapLayout layout = facade.Session.Host.Layout;
            if (_displayedMapId != facade.CurrentMapId ||
                _displayedRestoreRevision != _bootstrapper.SaveRestoreRevision)
            {
                _detailText.text = string.Empty;
            }
            _displayedMapId = facade.CurrentMapId;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            _lastCodexSummary = facade.ThreatCodex.BuildMapCodexSummary(layout);
            _studiedCount = _lastCodexSummary.StudiedCount;
            _totalDossierCount = _lastCodexSummary.TotalDossiers;
            _remainingStudySilver = _lastCodexSummary.RemainingStudySilverBonus;

            _headerText.text = layout.Spec.DisplayNameZh + " · 危险区威胁图鉴（已收录 " +
                               _studiedCount + "/" + _totalDossierCount +
                               "｜待研读盐银 +" + _remainingStudySilver + "）";

            List<RpgMapDangerZoneDossier> visibleDossiers =
                facade.ThreatCodex.FilterDossiers(layout, unstudiedOnly: _unstudiedOnly, tierFilter: _tierFilter);

            _filterButton.GetComponentInChildren<Text>(true).text =
                _unstudiedOnly ? "显示：未研读" : "显示：全部图鉴";
            _tierButton.GetComponentInChildren<Text>(true).text =
                "类型：" + (_tierFilter.HasValue ? GetTierLabelZh(_tierFilter.Value) : "全部");
            _emptyText.text = _unstudiedOnly && _studiedCount == _totalDossierCount
                ? "本境图鉴均已研读，切换全部图鉴可回顾战术。"
                : "没有符合当前筛选的图鉴，请调整筛选条件。";
            _emptyText.gameObject.SetActive(visibleDossiers.Count == 0);

            // Reserve full lines for long Chinese weakness hints in both legacy and narrow-portrait layouts.
            float rowHeight = _isNarrowPortraitLayout ? 172f : 64f;
            float spacing = _isNarrowPortraitLayout ? 14f : 4f;
            for (int i = 0; i < visibleDossiers.Count; i++)
            {
                RpgMapDangerZoneDossier d = visibleDossiers[i];
                string supplyName = _supplyNameById.TryGetValue(d.Profile.RecommendedSupplyId, out string nameZh)
                    ? nameZh
                    : d.Profile.RecommendedSupplyId;
                int ownedSupply = facade.BountyAndSupply.GetOwnedSupplyCount(d.Profile.RecommendedSupplyId);

                // Separate identical threat profiles by their actual map site, without changing study keys or rewards.
                string site = RpgWorldLandmarkCatalog.TryGetMarker(layout.Spec.MapId, d.MarkerId, out RpgMapLandmarkMarker marker)
                    ? "｜坐标 " + marker.Tile.x + "," + marker.Tile.y
                    : string.Empty;
                string title = "[" + GetTierLabelZh(d.Profile.Tier) + "] " + d.Profile.EnemyNameZh;
                string detail = "弱点：" + d.Profile.WeaknessHintZh +
                                "｜推荐补给：" + supplyName + "（持有 " + ownedSupply + "）" + site;
                string reward = "+" + d.Profile.CodexStudySilverBonus + "盐银";
                string btnLabel = d.IsStudied ? "已收录" :
                    _isNarrowPortraitLayout ? "研读\n" + reward : "研读（" + reward + "）";

                string capturedMarkerId = d.MarkerId;
                Button btn = SpawnRow(
                    "DossierRow_" + d.MarkerId,
                    i,
                    rowHeight,
                    spacing,
                    title,
                    detail,
                    btnLabel,
                    !d.IsStudied,
                    () => HandleStudyClicked(capturedMarkerId));

                _studyButtons[d.MarkerId] = btn;
            }
        }

        private bool EnsureCurrentStudyView()
        {
            if (_displayedMapId == _bootstrapper.Driver.Facade.CurrentMapId &&
                _displayedRestoreRevision == _bootstrapper.SaveRestoreRevision)
                return true;

            Refresh();
            _detailText.text = "图鉴状态已更新，请确认后重新研读。";
            return false;
        }

        private void HandleStudyClicked(string markerId)
        {
            if (!EnsureCurrentStudyView())
                return;

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;

            if (facade.ThreatCodex.TryRecordDangerZoneStudied(mapId, markerId, out RpgMapDangerZoneDossier studied))
            {
                string routeSummary = string.Empty;
                if (RpgWorldLandmarkCatalog.TryGetMarker(mapId, markerId, out RpgMapLandmarkMarker marker))
                {
                    RpgMapRoutePlan plan = RpgMapCampHavenService.PlanRouteFromCurrentPosition(
                        _bootstrapper, marker.Tile);
                    routeSummary = "｜路线：" + plan.SummaryZh;
                }

                _detailText.text = "战术建议：" + studied.Profile.CounterplayNoteZh + routeSummary;
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
                Refresh();
            }
        }

        private static RpgMapThreatTier? NextTier(RpgMapThreatTier? tier)
        {
            if (!tier.HasValue) return RpgMapThreatTier.Skirmisher;
            switch (tier.Value)
            {
                case RpgMapThreatTier.Skirmisher: return RpgMapThreatTier.ElitePatrol;
                case RpgMapThreatTier.ElitePatrol: return RpgMapThreatTier.HazardBoss;
                default: return null;
            }
        }

        private static string GetTierLabelZh(RpgMapThreatTier tier)
        {
            switch (tier)
            {
                case RpgMapThreatTier.HazardBoss: return "危险头目";
                case RpgMapThreatTier.ElitePatrol: return "精英巡逻";
                case RpgMapThreatTier.Skirmisher:
                default: return "游击哨兵";
            }
        }

        private Button SpawnRow(
            string name,
            int index,
            float height,
            float spacing,
            string title,
            string detail,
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
            var rowImage = rowGo.GetComponent<Image>();
            rowImage.color = new Color(0.13f, 0.14f, 0.18f, 0.88f);
            rowImage.raycastTarget = false;

            Vector2 titleAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.54f) : new Vector2(0.02f, 0.54f);
            Vector2 titleAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.73f, 0.96f) : new Vector2(0.78f, 0.96f);
            Vector2 detailAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.04f) : new Vector2(0.02f, 0.04f);
            Vector2 detailAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.73f, 0.50f) : new Vector2(0.78f, 0.50f);
            int titleFontSize = _isNarrowPortraitLayout ? 32 : 18;
            int detailFontSize = _isNarrowPortraitLayout ? 24 : 16;

            Text titleText = CreateText(
                rowGo.transform,
                "Title",
                titleAnchorMin, titleAnchorMax,
                _font, titleFontSize, TextAnchor.MiddleLeft,
                RpgUiTheme.CardAccentColor);
            titleText.fontStyle = FontStyle.Bold;
            titleText.text = title;

            Text detailText = CreateText(
                rowGo.transform,
                "Detail",
                detailAnchorMin, detailAnchorMax,
                _font, detailFontSize, TextAnchor.MiddleLeft,
                RpgUiTheme.CardInkColor);
            detailText.text = detail;

            Vector2 btnAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.75f, 0.1f) : new Vector2(0.80f, 0.10f);
            Vector2 btnAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.90f) : new Vector2(0.98f, 0.90f);
            int btnFontSize = _isNarrowPortraitLayout ? 26 : 16;

            Button btn = CreateActionButton(
                rowGo.transform,
                "StudyButton",
                btnAnchorMin, btnAnchorMax,
                buttonLabel,
                _font,
                interactable,
                onClick,
                btnFontSize);

            _spawnedRows.Add(rowGo);
            return btn;
        }

        private bool CanReceiveInput()
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled && !_bootstrapper.IsDisposed;
        }

        private bool IsPanelInteractable()
        {
            if (!CanReceiveInput() || !_rootObject.activeInHierarchy)
            {
                return false;
            }

            CanvasGroup[] groups = _rootObject.GetComponentsInParent<CanvasGroup>(false);
            for (int i = 0; i < groups.Length; i++)
            {
                if (!groups[i].interactable)
                {
                    return false;
                }

                if (groups[i].ignoreParentGroups)
                {
                    break;
                }
            }

            return true;
        }

        private bool CanInvoke(Button button)
        {
            return CanReceiveInput() && button != null &&
                button.isActiveAndEnabled && button.gameObject.activeInHierarchy && button.IsInteractable();
        }

        private void ClearRows()
        {
            _studyButtons.Clear();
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

            _disposed = true;
            _visible = false;
            ClearRows();
            RpgPresentationMath.DestroySafe(_rootObject);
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
            Action onClick,
            int fontSize = 16)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = interactable
                ? new Color(0.28f, 0.22f, 0.20f, 0.95f)
                : new Color(0.16f, 0.18f, 0.21f, 0.70f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    // A retired or hidden dossier row must not grant a study reward.
                    if (CanInvoke(btn))
                        onClick();
                });
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, fontSize, TextAnchor.MiddleCenter,
                interactable ? new Color(0.98f, 0.88f, 0.56f, 1f) : new Color(0.58f, 0.60f, 0.64f, 1f));
            txt.text = label;
            return btn;
        }
    }
}
