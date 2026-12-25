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
        // Authored enemy names, weakness hints, and counterplay notes are authored in Chinese,
        // while all panel chrome, row labels, coordinates, and tactics/route banners follow the active locale.
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitReferenceWidth = 960f;
        private const float NarrowPortraitModalWidth = 916f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2240f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMaxY = 0.785f;
        private const float NarrowPortraitCloseAnchorMinY = 0.022f;
        private const float NarrowPortraitDefaultButtonHeightFraction = 0.058f;
        private const float NarrowPortraitButtonGapFraction = 0.010f;
        private const float NarrowPortraitRowsGapFraction = 0.012f;
        // 136 logical units at 960x540 Expand = 45.3 px on 320x568 / 320x800 (>= 44 px touch target).
        private const float NarrowPortraitMinTouchTargetHeight = 136f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 530f);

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
        private readonly Dictionary<string, string> _supplyNameById = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly struct StudyButtonBinding
        {
            public readonly Text Label;
            public readonly bool IsStudied;
            public readonly int StudySilverBonus;

            public StudyButtonBinding(Text label, bool isStudied, int studySilverBonus)
            {
                Label = label;
                IsStudied = isStudied;
                StudySilverBonus = studySilverBonus;
            }
        }

        private readonly struct DossierRowBinding
        {
            public readonly Text TitleLabel;
            public readonly Text DetailLabel;
            public readonly RpgMapThreatTier Tier;
            public readonly string EnemyNameZh;
            public readonly string WeaknessHintZh;
            public readonly string SupplyName;
            public readonly int OwnedSupply;
            public readonly bool HasTile;
            public readonly int TileX;
            public readonly int TileY;

            public DossierRowBinding(
                Text titleLabel,
                Text detailLabel,
                RpgMapThreatTier tier,
                string enemyNameZh,
                string weaknessHintZh,
                string supplyName,
                int ownedSupply,
                bool hasTile,
                int tileX,
                int tileY)
            {
                TitleLabel = titleLabel;
                DetailLabel = detailLabel;
                Tier = tier;
                EnemyNameZh = enemyNameZh;
                WeaknessHintZh = weaknessHintZh;
                SupplyName = supplyName;
                OwnedSupply = ownedSupply;
                HasTile = hasTile;
                TileX = tileX;
                TileY = tileY;
            }
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> _studyButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly List<StudyButtonBinding> _studyButtonBindings = new List<StudyButtonBinding>();
        private readonly List<DossierRowBinding> _dossierRowBindings = new List<DossierRowBinding>();
        private bool _unstudiedOnly;
        private RpgMapThreatTier? _tierFilter;
        private RpgMapCodexSummary _lastCodexSummary;
        private enum DetailBannerKind : byte { None = 0, BatchStudied = 1, Stale = 2, Tactics = 3 }

        private int _studiedCount;
        private int _totalDossierCount;
        private int _remainingStudySilver;
        private DetailBannerKind _detailBannerKind;
        private int _lastBatchStudiedCount;
        private int _lastBatchSilverAwarded;
        private string _lastTacticsCounterplayNoteZh = string.Empty;
        private string _lastTacticsRouteSummaryZh = string.Empty;
        private RpgWorldMapId? _displayedMapId;
        private string _displayedMapNameZh = string.Empty;
        private ulong _displayedRestoreRevision;
        private bool _isNarrowPortraitLayout;
        private float _lastModalHeight = LegacyModalSize.y;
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
                18, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.82f, 0.62f, 1f));

            _detailText = CreateText(
                modal.transform,
                "DetailLabel",
                new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.91f),
                16, TextAnchor.MiddleLeft,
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
                16, TextAnchor.MiddleCenter, Color.white);
            _emptyText.raycastTarget = false;

            _filterButton = CreateActionButton(modal.transform, "ToggleUnstudiedFilterButton",
                new Vector2(0.04f, 0.025f), new Vector2(0.32f, 0.105f),
                RpgUiLocalization.Get("map.bestiary.filter.all"), true, () => TrySetUnstudiedOnly(!_unstudiedOnly));
            _tierButton = CreateActionButton(modal.transform, "CycleDossierTierButton",
                new Vector2(0.35f, 0.025f), new Vector2(0.64f, 0.105f),
                string.Format(RpgUiLocalization.Get("map.bestiary.tier.button"),
                    RpgUiLocalization.Get("map.bestiary.tier.all")), true, () => TrySetTierFilter(NextTier(_tierFilter)));
            _closeButton = CreateActionButton(modal.transform, "CloseBestiaryButton",
                new Vector2(0.67f, 0.025f), new Vector2(0.96f, 0.105f),
                RpgUiLocalization.Get("map.bestiary.close"), true, () => Hide());

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            RpgUiLocalization.Changed += RefreshLocalizedControls;
        }

        private static void ResolveNarrowPortraitVerticalAnchors(
            float modalHeight,
            out float closeMaxY,
            out float filterMinY,
            out float filterMaxY,
            out float rowsMinY)
        {
            float buttonFraction = modalHeight > 0f
                ? Mathf.Max(NarrowPortraitDefaultButtonHeightFraction, NarrowPortraitMinTouchTargetHeight / modalHeight)
                : NarrowPortraitDefaultButtonHeightFraction;
            closeMaxY = NarrowPortraitCloseAnchorMinY + buttonFraction;
            filterMinY = closeMaxY + NarrowPortraitButtonGapFraction;
            filterMaxY = filterMinY + buttonFraction;
            rowsMinY = filterMaxY + NarrowPortraitRowsGapFraction;
        }

        private static float ResolveNarrowPortraitModalHeight(float viewportAspect)
        {
            float clampedAspect = Mathf.Max(0.25f, viewportAspect);
            float canvasHeight = NarrowPortraitReferenceWidth / clampedAspect;
            return Mathf.Clamp(
                Mathf.Round(canvasHeight * NarrowPortraitModalHeightFraction),
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight);
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool nextNarrow = viewportAspect <= NarrowPortraitAspectThreshold;
            float nextModalHeight = nextNarrow
                ? ResolveNarrowPortraitModalHeight(viewportAspect)
                : LegacyModalSize.y;
            bool changed = nextNarrow != _isNarrowPortraitLayout || !Mathf.Approximately(nextModalHeight, _lastModalHeight);
            _isNarrowPortraitLayout = nextNarrow;
            _lastModalHeight = nextModalHeight;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, nextModalHeight);
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.915f), new Vector2(0.96f, 0.985f));
                SetTextFontSize(_headerText, 34);

                SetAnchors(_detailText.rectTransform, new Vector2(0.04f, 0.795f), new Vector2(0.96f, 0.910f));
                SetTextFontSize(_detailText, 30);

                ResolveNarrowPortraitVerticalAnchors(
                    nextModalHeight,
                    out float closeMaxY,
                    out float filterMinY,
                    out float filterMaxY,
                    out float rowsMinY);

                SetAnchors(_rowContainerRect, new Vector2(0.04f, rowsMinY), new Vector2(0.96f, NarrowPortraitRowsAnchorMaxY));

                SetAnchors(_emptyText.rectTransform, new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.56f));
                SetTextFontSize(_emptyText, 32);

                SetAnchors(_filterButton.GetComponent<RectTransform>(), new Vector2(0.04f, filterMinY), new Vector2(0.49f, filterMaxY));
                SetAnchors(_tierButton.GetComponent<RectTransform>(), new Vector2(0.51f, filterMinY), new Vector2(0.96f, filterMaxY));
                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.04f, NarrowPortraitCloseAnchorMinY), new Vector2(0.96f, closeMaxY));
                SetButtonFontSize(_filterButton, 32);
                SetButtonFontSize(_tierButton, 32);
                SetButtonFontSize(_closeButton, 32);
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.92f), new Vector2(0.96f, 0.99f));
                SetTextFontSize(_headerText, 18);

                SetAnchors(_detailText.rectTransform, new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.91f));
                SetTextFontSize(_detailText, 16);

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.765f));

                SetAnchors(_emptyText.rectTransform, new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.58f));
                SetTextFontSize(_emptyText, 16);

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

            _detailBannerKind = DetailBannerKind.BatchStudied;
            _lastBatchStudiedCount = studiedCount;
            _lastBatchSilverAwarded = totalSilverAwarded;
            RefreshDetailBanner();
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
                _detailBannerKind = DetailBannerKind.None;
                _detailText.text = string.Empty;
            }
            _displayedMapId = facade.CurrentMapId;
            _displayedMapNameZh = layout.Spec.DisplayNameZh;
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            _lastCodexSummary = facade.ThreatCodex.BuildMapCodexSummary(layout);
            _studiedCount = _lastCodexSummary.StudiedCount;
            _totalDossierCount = _lastCodexSummary.TotalDossiers;
            _remainingStudySilver = _lastCodexSummary.RemainingStudySilverBonus;

            List<RpgMapDangerZoneDossier> visibleDossiers =
                facade.ThreatCodex.FilterDossiers(layout, unstudiedOnly: _unstudiedOnly, tierFilter: _tierFilter);

            RefreshLocalizedControls();
            _emptyText.gameObject.SetActive(visibleDossiers.Count == 0);

            // Reserve full lines for long Chinese weakness hints in both legacy and narrow-portrait layouts.
            float spacing = _isNarrowPortraitLayout ? 14f : 4f;
            float rowHeight;
            if (_isNarrowPortraitLayout)
            {
                int rowCount = Math.Max(1, visibleDossiers.Count);
                ResolveNarrowPortraitVerticalAnchors(_lastModalHeight, out _, out _, out _, out float rowsMinY);
                float availableHeight = _lastModalHeight * (NarrowPortraitRowsAnchorMaxY - rowsMinY);
                float maxFitHeight = Mathf.Floor((availableHeight - spacing * (rowCount - 1)) / rowCount);
                rowHeight = Mathf.Min(260f, maxFitHeight);
            }
            else
            {
                rowHeight = 82f;
            }
            for (int i = 0; i < visibleDossiers.Count; i++)
            {
                RpgMapDangerZoneDossier d = visibleDossiers[i];
                string supplyName = _supplyNameById.TryGetValue(d.Profile.RecommendedSupplyId, out string nameZh)
                    ? nameZh
                    : d.Profile.RecommendedSupplyId;
                int ownedSupply = facade.BountyAndSupply.GetOwnedSupplyCount(d.Profile.RecommendedSupplyId);

                // Separate identical threat profiles by their actual map site, without changing study keys or rewards.
                bool hasMarker = RpgWorldLandmarkCatalog.TryGetMarker(layout.Spec.MapId, d.MarkerId, out RpgMapLandmarkMarker marker);
                string title = FormatRowTitle(d.Profile.Tier, d.Profile.EnemyNameZh);
                string detail = FormatRowDetail(
                    d.Profile.WeaknessHintZh,
                    supplyName,
                    ownedSupply,
                    hasMarker,
                    hasMarker ? marker.Tile.x : 0,
                    hasMarker ? marker.Tile.y : 0);
                string btnLabel = FormatStudyButtonLabel(d.IsStudied, d.Profile.CodexStudySilverBonus);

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
                    () => HandleStudyClicked(capturedMarkerId),
                    out Text titleText,
                    out Text detailText);

                _studyButtons[d.MarkerId] = btn;
                _studyButtonBindings.Add(new StudyButtonBinding(
                    btn.GetComponentInChildren<Text>(true),
                    d.IsStudied,
                    d.Profile.CodexStudySilverBonus));
                _dossierRowBindings.Add(new DossierRowBinding(
                    titleText,
                    detailText,
                    d.Profile.Tier,
                    d.Profile.EnemyNameZh,
                    d.Profile.WeaknessHintZh,
                    supplyName,
                    ownedSupply,
                    hasMarker,
                    hasMarker ? marker.Tile.x : 0,
                    hasMarker ? marker.Tile.y : 0));
            }
        }

        private void RefreshLocalizedControls()
        {
            if (IsDisposed || _bootstrapper.IsDisposed) return;

            // Reuse the same displayed map and summary as the rows. A language switch never
            // studies a dossier or refreshes the grid just to reformat these counters.
            if (_displayedMapId.HasValue)
            {
                _headerText.text = string.Format(RpgUiLocalization.Get("map.bestiary.header"),
                    _displayedMapNameZh, _studiedCount, _totalDossierCount, _remainingStudySilver);
            }

            _filterButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get(_unstudiedOnly ? "map.bestiary.filter.unstudied" : "map.bestiary.filter.all");
            _tierButton.GetComponentInChildren<Text>(true).text = string.Format(
                RpgUiLocalization.Get("map.bestiary.tier.button"),
                RpgUiLocalization.Get(_tierFilter.HasValue ? GetTierKey(_tierFilter.Value) : "map.bestiary.tier.all"));
            _closeButton.GetComponentInChildren<Text>(true).text = RpgUiLocalization.Get("map.bestiary.close");
            _emptyText.text = RpgUiLocalization.Get(_unstudiedOnly && _studiedCount == _totalDossierCount
                ? "map.bestiary.empty.all_studied" : "map.bestiary.empty.no_match");
            for (int i = 0; i < _studyButtonBindings.Count; i++)
            {
                StudyButtonBinding binding = _studyButtonBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = FormatStudyButtonLabel(binding.IsStudied, binding.StudySilverBonus);
                }
            }
            RefreshLocalizedRows();
            RefreshDetailBanner();
        }

        private void RefreshLocalizedRows()
        {
            for (int i = 0; i < _dossierRowBindings.Count; i++)
            {
                DossierRowBinding binding = _dossierRowBindings[i];
                if (binding.TitleLabel != null)
                {
                    binding.TitleLabel.text = FormatRowTitle(binding.Tier, binding.EnemyNameZh);
                }

                if (binding.DetailLabel != null)
                {
                    binding.DetailLabel.text = FormatRowDetail(
                        binding.WeaknessHintZh,
                        binding.SupplyName,
                        binding.OwnedSupply,
                        binding.HasTile,
                        binding.TileX,
                        binding.TileY);
                }
            }
        }

        private static string FormatRowTitle(RpgMapThreatTier tier, string enemyNameZh)
        {
            return "[" + RpgUiLocalization.Get(GetTierKey(tier)) + "] " + enemyNameZh;
        }

        private string FormatRowDetail(
            string weaknessHintZh,
            string supplyName,
            int ownedSupply,
            bool hasTile,
            int tileX,
            int tileY)
        {
            string site = hasTile
                ? string.Format(RpgUiLocalization.Get("map.bestiary.row.site"), tileX, tileY)
                : string.Empty;
            string detail = string.Format(RpgUiLocalization.Get("map.bestiary.row.detail"),
                weaknessHintZh, supplyName, ownedSupply, site);
            return FormatRowDetailText(detail, _isNarrowPortraitLayout);
        }

        private static string FormatRowDetailText(string detail, bool isNarrowPortraitLayout)
        {
            if (isNarrowPortraitLayout || string.IsNullOrEmpty(detail))
            {
                return detail;
            }

            // Keep the supply count and map coordinates on one line below
            // the weakness. Portrait already wraps into its taller row.
            int fullwidthDivider = detail.IndexOf('｜');
            if (fullwidthDivider > 0)
            {
                return detail.Substring(0, fullwidthDivider) + "\n" + detail.Substring(fullwidthDivider + 1);
            }

            int asciiDivider = detail.IndexOf(" | ", StringComparison.Ordinal);
            if (asciiDivider > 0)
            {
                return detail.Substring(0, asciiDivider) + "\n" + detail.Substring(asciiDivider + 3);
            }

            return detail;
        }

        private void RefreshDetailBanner()
        {
            if (_detailText == null)
                return;

            if (_detailBannerKind == DetailBannerKind.BatchStudied)
            {
                _detailText.text = string.Format(RpgUiLocalization.Get("map.bestiary.batch_studied"),
                    _lastBatchStudiedCount, _lastBatchSilverAwarded);
            }
            else if (_detailBannerKind == DetailBannerKind.Stale)
            {
                _detailText.text = RpgUiLocalization.Get("map.bestiary.stale");
            }
            else if (_detailBannerKind == DetailBannerKind.Tactics)
            {
                string routeSummary = string.IsNullOrEmpty(_lastTacticsRouteSummaryZh)
                    ? string.Empty
                    : string.Format(RpgUiLocalization.Get("map.bestiary.route"), _lastTacticsRouteSummaryZh);
                _detailText.text = string.Format(RpgUiLocalization.Get("map.bestiary.tactics"),
                    _lastTacticsCounterplayNoteZh, routeSummary);
            }
        }

        private string FormatStudyButtonLabel(bool isStudied, int studySilverBonus)
        {
            if (isStudied)
            {
                return RpgUiLocalization.Get("map.bestiary.row.studied");
            }

            string reward = string.Format(RpgUiLocalization.Get("map.bestiary.row.reward"), studySilverBonus);
            return _isNarrowPortraitLayout
                ? RpgUiLocalization.Get("map.bestiary.row.study_verb") + "\n" + reward
                : string.Format(RpgUiLocalization.Get("map.bestiary.row.study"), reward);
        }

        private bool EnsureCurrentStudyView()
        {
            if (_displayedMapId == _bootstrapper.Driver.Facade.CurrentMapId &&
                _displayedRestoreRevision == _bootstrapper.SaveRestoreRevision)
                return true;

            Refresh();
            _detailBannerKind = DetailBannerKind.Stale;
            RefreshDetailBanner();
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
                string routeSummaryZh = string.Empty;
                if (RpgWorldLandmarkCatalog.TryGetMarker(mapId, markerId, out RpgMapLandmarkMarker marker))
                {
                    RpgMapRoutePlan plan = RpgMapCampHavenService.PlanRouteFromCurrentPosition(
                        _bootstrapper, marker.Tile);
                    routeSummaryZh = plan.SummaryZh ?? string.Empty;
                }

                _detailBannerKind = DetailBannerKind.Tactics;
                _lastTacticsCounterplayNoteZh = studied.Profile.CounterplayNoteZh ?? string.Empty;
                _lastTacticsRouteSummaryZh = routeSummaryZh;
                RefreshDetailBanner();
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

        private static string GetTierKey(RpgMapThreatTier tier)
        {
            switch (tier)
            {
                case RpgMapThreatTier.HazardBoss: return "map.bestiary.tier.hazard_boss";
                case RpgMapThreatTier.ElitePatrol: return "map.bestiary.tier.elite_patrol";
                case RpgMapThreatTier.Skirmisher:
                default: return "map.bestiary.tier.skirmisher";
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
            Action onClick,
            out Text titleText,
            out Text detailText)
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

            Vector2 titleAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.56f) : new Vector2(0.02f, 0.63f);
            Vector2 titleAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.73f, 0.96f) : new Vector2(0.78f, 0.96f);
            Vector2 detailAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.04f) : new Vector2(0.02f, 0.04f);
            Vector2 detailAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.73f, 0.54f) : new Vector2(0.78f, 0.60f);
            int titleFontSize = _isNarrowPortraitLayout ? 36 : 18;
            int detailFontSize = _isNarrowPortraitLayout ? 28 : 16;

            titleText = CreateText(
                rowGo.transform,
                "Title",
                titleAnchorMin, titleAnchorMax,
                titleFontSize, TextAnchor.MiddleLeft,
                RpgUiTheme.CardAccentColor);
            titleText.fontStyle = FontStyle.Bold;
            titleText.text = title;

            detailText = CreateText(
                rowGo.transform,
                "Detail",
                detailAnchorMin, detailAnchorMax,
                detailFontSize, TextAnchor.MiddleLeft,
                RpgUiTheme.CardInkColor);
            detailText.text = detail;

            Vector2 btnAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.75f, 0.1f) : new Vector2(0.80f, 0.10f);
            Vector2 btnAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.90f) : new Vector2(0.98f, 0.90f);
            int btnFontSize = _isNarrowPortraitLayout ? 30 : 16;

            Button btn = CreateActionButton(
                rowGo.transform,
                "StudyButton",
                btnAnchorMin, btnAnchorMax,
                buttonLabel,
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
            foreach (Button button in _studyButtons.Values)
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }

            _studyButtons.Clear();
            _studyButtonBindings.Clear();
            _dossierRowBindings.Clear();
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

            RpgUiLocalization.Changed -= RefreshLocalizedControls;
            _disposed = true;
            _visible = false;
            ClearRows();
            if (_filterButton != null)
            {
                _filterButton.onClick.RemoveAllListeners();
            }

            if (_tierButton != null)
            {
                _tierButton.onClick.RemoveAllListeners();
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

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

        private static void SetTextFontSize(Text label, int fontSize)
        {
            if (label == null)
            {
                return;
            }

            label.fontSize = fontSize;
            label.resizeTextMaxSize = fontSize;
        }

        private static void SetButtonFontSize(Button button, int fontSize)
        {
            if (button == null)
            {
                return;
            }

            SetTextFontSize(button.GetComponentInChildren<Text>(true), fontSize);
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
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            RpgCjkText.FollowTextSize(text);
            return text;
        }

        private Button CreateActionButton(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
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
                fontSize, TextAnchor.MiddleCenter,
                interactable ? new Color(0.98f, 0.88f, 0.56f, 1f) : new Color(0.58f, 0.60f, 0.64f, 1f));
            txt.text = label;
            return btn;
        }
    }
}
