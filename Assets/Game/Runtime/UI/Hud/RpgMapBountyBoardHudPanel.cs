using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgMapBountyBoardScope : byte
    {
        ActiveMap = 0,
        AllRegions = 1
    }

    /// <summary>
    /// Interactive UGUI Field Bounty Board &amp; Contract Tracker panel bound to
    /// RpgMapSceneBootstrapper and RpgMapFieldBountyAndSupplyService.
    /// Lists active-region (3) or cross-region (12) exploration bounties with live
    /// progress counts, Salt-Silver rewards, read-only active-map bounty summary,
    /// idempotent claim action, parent CanvasGroup interactability guards, and
    /// zero-leak IDisposable cleanup.
    /// </summary>
    public sealed class RpgMapBountyBoardHudPanel : IDisposable
    {
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitMaxModalHeight = 2800f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.145f;
        private const float NarrowPortraitRowsAnchorMaxY = 0.765f;
        private static readonly Vector2 LegacyModalSize = new Vector2(1120f, 680f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly Text _feedbackText;
        private readonly Button _activeMapTabButton;
        private readonly Text _activeMapTabLabel;
        private readonly Button _allRegionsTabButton;
        private readonly Text _allRegionsTabLabel;
        private readonly Button _claimButton;
        private readonly Text _claimButtonLabel;
        private readonly Button _closeButton;
        private readonly Text _closeButtonLabel;
        private readonly Font _font;
        private readonly struct RowBinding
        {
            public readonly Text Label;
            public readonly bool IsAllRegions;
            public readonly bool Claimed;
            public readonly bool Ready;
            public readonly bool HasActiveProgress;
            public readonly string RegionDisplayNameZh;
            public readonly string TitleZh;
            public readonly string DescriptionZh;
            public readonly int SaltSilverReward;
            public readonly int ClampedProgress;
            public readonly int TargetCount;

            public RowBinding(
                Text label,
                bool isAllRegions,
                bool claimed,
                bool ready,
                bool hasActiveProgress,
                string regionDisplayNameZh,
                string titleZh,
                string descriptionZh,
                int saltSilverReward,
                int clampedProgress,
                int targetCount)
            {
                Label = label;
                IsAllRegions = isAllRegions;
                Claimed = claimed;
                Ready = ready;
                HasActiveProgress = hasActiveProgress;
                RegionDisplayNameZh = regionDisplayNameZh;
                TitleZh = titleZh;
                DescriptionZh = descriptionZh;
                SaltSilverReward = saltSilverReward;
                ClampedProgress = clampedProgress;
                TargetCount = targetCount;
            }
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<RowBinding> _rowBindings = new List<RowBinding>();
        private readonly HashSet<string> _displayedClaimIds = new HashSet<string>(StringComparer.Ordinal);
        private RpgMapBountyBoardScope _activeScope = RpgMapBountyBoardScope.ActiveMap;
        private RpgMapBountyBoardSummary _activeMapSummary;
        private ulong _displayedRestoreRevision;
        private int _claimedCount;
        private int _claimableCount;
        private int _totalBountyCount;
        private string _displayedActiveMapNameZh = string.Empty;
        private int _displayedRemainingSaltSilver;
        private int _displayedSaltSilverBalance;
        private string _feedbackKey = "map.bounty.board.intro";
        private int _feedbackClaimedCount;
        private int _feedbackClaimedSilver;
        private bool _isNarrowPortraitLayout;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public RpgMapBountyBoardScope ActiveScope => _activeScope;
        public RpgMapBountyBoardSummary ActiveMapSummary => _activeMapSummary;
        public int DisplayedRowCount => _spawnedRows.Count;
        public int ClaimedCount => _claimedCount;
        public int ClaimableCount => _claimableCount;
        public int ClaimableSaltSilver => _activeMapSummary.ClaimableSaltSilver;
        public int RemainingSaltSilver => _activeMapSummary.RemainingSaltSilver;
        public int TotalBountyCount => _totalBountyCount;
        public string ActiveMapSummaryZh => _activeMapSummary.SummaryZh;
        public string ClaimButtonLabelText => _claimButtonLabel != null ? _claimButtonLabel.text : string.Empty;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string FeedbackText => _feedbackText != null ? _feedbackText.text : string.Empty;

        public RpgMapBountyBoardHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapBountyBoardHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 71;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "BountyBoardModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.96f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f),
                _font, 20, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.88f, 0.58f, 1f));

            _activeMapTabButton = CreateActionButton(
                modal.transform, "Tab_ActiveMap",
                new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f),
                RpgUiLocalization.Get("map.bounty.board.tab.active_map"), _font,
                () =>
                {
                    if (!CanClick(_activeMapTabButton))
                    {
                        return;
                    }

                    _activeScope = RpgMapBountyBoardScope.ActiveMap;
                    Refresh();
                });
            _activeMapTabLabel = _activeMapTabButton.GetComponentInChildren<Text>();

            _allRegionsTabButton = CreateActionButton(
                modal.transform, "Tab_AllRegions",
                new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f),
                RpgUiLocalization.Get("map.bounty.board.tab.all_regions"), _font,
                () =>
                {
                    if (!CanClick(_allRegionsTabButton))
                    {
                        return;
                    }

                    _activeScope = RpgMapBountyBoardScope.AllRegions;
                    Refresh();
                });
            _allRegionsTabLabel = _allRegionsTabButton.GetComponentInChildren<Text>();

            _feedbackText = CreateText(
                modal.transform,
                "FeedbackLabel",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.79f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));
            RefreshLocalizedFeedback();

            var rowsGo = new GameObject("BountyRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.16f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.71f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _claimButton = CreateActionButton(
                modal.transform, "ClaimEligibleBountiesButton",
                new Vector2(0.04f, 0.05f), new Vector2(0.58f, 0.13f),
                RpgUiLocalization.Get("map.bounty.board.claim"), _font,
                HandleClaimClicked);
            _claimButtonLabel = _claimButton.GetComponentInChildren<Text>();

            _closeButton = CreateActionButton(
                modal.transform, "CloseBountyBoardButton",
                new Vector2(0.62f, 0.05f), new Vector2(0.96f, 0.13f),
                RpgUiLocalization.Get("map.bounty.board.close"), _font,
                () =>
                {
                    if (!CanClick(_closeButton))
                    {
                        return;
                    }

                    Hide();
                });
            _closeButtonLabel = _closeButton.GetComponentInChildren<Text>();

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            RpgUiLocalization.Changed += RefreshLocalizedControls;
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            _isNarrowPortraitLayout = viewportAspect <= NarrowPortraitAspectThreshold;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = ResolveNarrowPortraitModalSize(viewportAspect);
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.905f), new Vector2(0.96f, 0.975f));
                UpdateHeaderFit();

                SetAnchors(_activeMapTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.845f), new Vector2(0.49f, 0.895f));
                SetAnchors(_allRegionsTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.845f), new Vector2(0.96f, 0.895f));
                if (_activeMapTabLabel != null)
                {
                    _activeMapTabLabel.fontSize = 42;
                }
                if (_allRegionsTabLabel != null)
                {
                    _allRegionsTabLabel.fontSize = 42;
                }

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.835f));
                _feedbackText.fontSize = 38;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, NarrowPortraitRowsAnchorMaxY));

                SetAnchors(_claimButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.082f), new Vector2(0.96f, 0.132f));
                if (_claimButtonLabel != null)
                {
                    _claimButtonLabel.fontSize = 42;
                }

                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.022f), new Vector2(0.96f, 0.072f));
                if (_closeButtonLabel != null)
                {
                    _closeButtonLabel.fontSize = 42;
                }
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));
                UpdateHeaderFit();

                SetAnchors(_activeMapTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.80f), new Vector2(0.49f, 0.88f));
                SetAnchors(_allRegionsTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, 0.80f), new Vector2(0.96f, 0.88f));
                if (_activeMapTabLabel != null)
                {
                    _activeMapTabLabel.fontSize = 18;
                }
                if (_allRegionsTabLabel != null)
                {
                    _allRegionsTabLabel.fontSize = 18;
                }

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.79f));
                _feedbackText.fontSize = 18;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.71f));

                SetAnchors(_claimButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.05f), new Vector2(0.58f, 0.13f));
                if (_claimButtonLabel != null)
                {
                    _claimButtonLabel.fontSize = 18;
                }

                SetAnchors(_closeButton.GetComponent<RectTransform>(), new Vector2(0.62f, 0.05f), new Vector2(0.96f, 0.13f));
                if (_closeButtonLabel != null)
                {
                    _closeButtonLabel.fontSize = 18;
                }
            }

            RelayoutSpawnedRows();
        }

        public bool Show(RpgMapBountyBoardScope? scope = null)
        {
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (scope.HasValue && !IsKnownScope(scope.Value)))
            {
                return false;
            }

            if (scope.HasValue)
            {
                _activeScope = scope.Value;
            }

            _visible = true;
            _rootObject.SetActive(true);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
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

        private static bool IsKnownScope(RpgMapBountyBoardScope scope)
        {
            return scope == RpgMapBountyBoardScope.ActiveMap ||
                scope == RpgMapBountyBoardScope.AllRegions;
        }

        public bool TrySelectScope(RpgMapBountyBoardScope scope)
        {
            if (!IsKnownScope(scope))
            {
                return false;
            }

            Button btn = scope == RpgMapBountyBoardScope.ActiveMap
                ? _activeMapTabButton
                : _allRegionsTabButton;
            if (!CanClick(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TryClickClaimEligible()
        {
            if (!CanClick(_claimButton))
            {
                return false;
            }

            _claimButton.onClick.Invoke();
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

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId activeMapId = facade.CurrentMapId;
            string activeMapNameZh = facade.Session.Host.Layout.Spec.DisplayNameZh;
            RpgMapCompletionSummary activeSummary = facade.GetCompletionSummary();
            RpgMapFieldBountyAndSupplyService bountySvc = facade.BountyAndSupply;

            _activeMapSummary = bountySvc.BuildBountyBoardSummary(activeSummary);
            _displayedClaimIds.Clear();
            foreach (RpgMapFieldBountyDef bounty in RpgMapBountyAndSupplyCatalog.GetBounties(activeMapId))
            {
                if (IsClaimable(bountySvc, bounty, activeSummary))
                    _displayedClaimIds.Add(bounty.Id);
            }
            _displayedRestoreRevision = _bootstrapper.SaveRestoreRevision;
            _claimableCount = _activeMapSummary.ClaimableCount;

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            _claimedCount = 0;
            _totalBountyCount = 0;

            for (int s = 0; s < specs.Count; s++)
            {
                IReadOnlyList<RpgMapFieldBountyDef> regionBounties =
                    RpgMapBountyAndSupplyCatalog.GetBounties(specs[s].MapId);
                for (int i = 0; i < regionBounties.Count; i++)
                {
                    RpgMapFieldBountyDef b = regionBounties[i];
                    _totalBountyCount++;
                    if (bountySvc.IsBountyClaimed(b))
                    {
                        _claimedCount++;
                    }
                }
            }

            _displayedActiveMapNameZh = activeMapNameZh;
            _displayedRemainingSaltSilver = _activeMapSummary.RemainingSaltSilver;
            _displayedSaltSilverBalance = bountySvc.SaltSilverBalance;

            UpdateTabHighlight();
            _claimButton.interactable = _claimableCount > 0;
            SetButtonColor(_claimButton, _claimableCount > 0);
            RefreshLocalizedControls();

            int expectedRowCount = _activeScope == RpgMapBountyBoardScope.ActiveMap
                ? RpgMapBountyAndSupplyCatalog.GetBounties(activeMapId).Count
                : _totalBountyCount;
            ResolveRowMetrics(expectedRowCount, out float rowHeight, out float spacing, out int rowFontSize);

            if (_activeScope == RpgMapBountyBoardScope.ActiveMap)
            {
                IReadOnlyList<RpgMapFieldBountyDef> activeBounties =
                    RpgMapBountyAndSupplyCatalog.GetBounties(activeMapId);

                for (int i = 0; i < activeBounties.Count; i++)
                {
                    RpgMapFieldBountyDef b = activeBounties[i];
                    bool claimed = bountySvc.IsBountyClaimed(b);
                    int progress = RpgMapFieldBountyAndSupplyService.EvaluateProgressCount(b, activeSummary);
                    bool ready = !claimed && progress >= b.TargetCount;

                    var binding = new RowBinding(
                        null,
                        false,
                        claimed,
                        ready,
                        true,
                        string.Empty,
                        b.TitleZh,
                        b.DescriptionZh,
                        b.SaltSilverReward,
                        Math.Min(progress, b.TargetCount),
                        b.TargetCount);
                    string line = FormatRowText(binding);

                    Color rowColor = claimed
                        ? new Color(0.15f, 0.22f, 0.16f, 0.90f)
                        : (ready
                            ? new Color(0.24f, 0.30f, 0.14f, 0.94f)
                            : new Color(0.12f, 0.14f, 0.20f, 0.90f));

                    Text label = SpawnInfoRow("BountyRow_" + b.Id, i, rowHeight, spacing, rowFontSize, line, rowColor);
                    _rowBindings.Add(new RowBinding(
                        label,
                        binding.IsAllRegions,
                        binding.Claimed,
                        binding.Ready,
                        binding.HasActiveProgress,
                        binding.RegionDisplayNameZh,
                        binding.TitleZh,
                        binding.DescriptionZh,
                        binding.SaltSilverReward,
                        binding.ClampedProgress,
                        binding.TargetCount));
                }
            }
            else
            {
                int rowIndex = 0;

                for (int s = 0; s < specs.Count; s++)
                {
                    RpgExpandedMapSpec spec = specs[s];
                    IReadOnlyList<RpgMapFieldBountyDef> regionBounties =
                        RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId);

                    for (int i = 0; i < regionBounties.Count; i++)
                    {
                        RpgMapFieldBountyDef b = regionBounties[i];
                        bool claimed = bountySvc.IsBountyClaimed(b);
                        bool hasActiveProgress = !claimed && spec.MapId == activeMapId;
                        int activeProgress = hasActiveProgress
                            ? RpgMapFieldBountyAndSupplyService.EvaluateProgressCount(b, activeSummary)
                            : 0;
                        bool ready = hasActiveProgress && activeProgress >= b.TargetCount;
                        var binding = new RowBinding(
                            null,
                            true,
                            claimed,
                            ready,
                            hasActiveProgress,
                            spec.DisplayNameZh,
                            b.TitleZh,
                            string.Empty,
                            b.SaltSilverReward,
                            activeProgress,
                            b.TargetCount);
                        string line = FormatRowText(binding);

                        Color rowColor = claimed
                            ? new Color(0.15f, 0.21f, 0.16f, 0.88f)
                            : new Color(0.12f, 0.14f, 0.19f, 0.88f);

                        Text label = SpawnInfoRow("AllBountyRow_" + b.Id, rowIndex++, rowHeight, spacing, rowFontSize, line, rowColor);
                        _rowBindings.Add(new RowBinding(
                            label,
                            binding.IsAllRegions,
                            binding.Claimed,
                            binding.Ready,
                            binding.HasActiveProgress,
                            binding.RegionDisplayNameZh,
                            binding.TitleZh,
                            binding.DescriptionZh,
                            binding.SaltSilverReward,
                            binding.ClampedProgress,
                            binding.TargetCount));
                    }
                }
            }
        }

        private void RefreshLocalizedControls()
        {
            if (IsDisposed)
            {
                return;
            }

            // Keep authored bounty titles and descriptions intact. Updating
            // controls and the last settlement message must not rebuild rows,
            // refresh the displayed quote or perform another settlement.
            RefreshLocalizedHeader();
            RefreshLocalizedFeedback();
            RefreshLocalizedRows();
            if (_activeMapTabLabel != null)
            {
                _activeMapTabLabel.text = RpgUiLocalization.Get("map.bounty.board.tab.active_map");
            }

            if (_allRegionsTabLabel != null)
            {
                _allRegionsTabLabel.text = RpgUiLocalization.Get("map.bounty.board.tab.all_regions");
            }

            if (_claimButtonLabel != null)
            {
                _claimButtonLabel.text = _claimableCount > 0
                    ? string.Format(RpgUiLocalization.Get("map.bounty.board.claim_amount"), _activeMapSummary.ClaimableSaltSilver)
                    : RpgUiLocalization.Get("map.bounty.board.claim");
            }

            if (_closeButtonLabel != null)
            {
                _closeButtonLabel.text = RpgUiLocalization.Get("map.bounty.board.close");
            }
        }

        private void RefreshLocalizedRows()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                RowBinding binding = _rowBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = FormatRowText(binding);
                }
            }
        }

        private static string FormatRowText(in RowBinding binding)
        {
            if (!binding.IsAllRegions)
            {
                string tag = binding.Claimed
                    ? RpgUiLocalization.Get("map.bounty.board.row.claimed")
                    : (binding.Ready
                        ? RpgUiLocalization.Get("map.bounty.board.row.ready")
                        : RpgUiLocalization.Get("map.bounty.board.row.in_progress"));
                return string.Format(
                           RpgUiLocalization.Get("map.bounty.board.row"),
                           tag,
                           binding.TitleZh,
                           binding.SaltSilverReward,
                           binding.ClampedProgress,
                           binding.TargetCount) + "\n" +
                       binding.DescriptionZh;
            }

            string statusTag;
            if (binding.Claimed)
            {
                statusTag = RpgUiLocalization.Get("map.bounty.board.all.claimed");
            }
            else if (binding.HasActiveProgress)
            {
                statusTag = binding.Ready
                    ? RpgUiLocalization.Get("map.bounty.board.all.ready")
                    : "[" + binding.ClampedProgress + "/" + binding.TargetCount + "]";
            }
            else
            {
                statusTag = RpgUiLocalization.Get("map.bounty.board.all.unclaimed");
            }

            return string.Format(
                RpgUiLocalization.Get("map.bounty.board.all.row"),
                statusTag,
                binding.RegionDisplayNameZh,
                binding.TitleZh,
                binding.TargetCount,
                binding.SaltSilverReward);
        }

        private void RefreshLocalizedHeader()
        {
            if (_headerText == null)
            {
                return;
            }

            UpdateHeaderFit();
            if (string.IsNullOrEmpty(_displayedActiveMapNameZh))
            {
                return;
            }

            _headerText.text = string.Format(
                RpgUiLocalization.Get("map.bounty.board.header"),
                _displayedActiveMapNameZh,
                _claimedCount,
                _totalBountyCount,
                _claimableCount,
                _displayedRemainingSaltSilver,
                _displayedSaltSilverBalance);
        }

        private void UpdateHeaderFit()
        {
            // Keep the wider English heading inside two portrait lines without vertical clipping.
            _headerText.fontSize = !_isNarrowPortraitLayout ? 20
                : RpgUiLocalization.Language == RpgUiLocalization.English ? 36 : 44;
        }

        private void SetFeedback(string key, int claimedCount = 0, int claimedSilver = 0)
        {
            _feedbackKey = key;
            _feedbackClaimedCount = claimedCount;
            _feedbackClaimedSilver = claimedSilver;
            RefreshLocalizedFeedback();
        }

        private void RefreshLocalizedFeedback()
        {
            string template = RpgUiLocalization.Get(_feedbackKey);
            _feedbackText.text = _feedbackKey == "map.bounty.board.feedback.claimed"
                ? string.Format(template, _feedbackClaimedCount, _feedbackClaimedSilver)
                : template;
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
            if (_activeMapTabButton != null)
            {
                _activeMapTabButton.onClick.RemoveAllListeners();
            }

            if (_allRegionsTabButton != null)
            {
                _allRegionsTabButton.onClick.RemoveAllListeners();
            }

            if (_claimButton != null)
            {
                _claimButton.onClick.RemoveAllListeners();
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private static float ResolveCurrentViewportAspect()
        {
            return Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        }

        private static Vector2 ResolveNarrowPortraitModalSize(float viewportAspect)
        {
            float logicalViewportHeight = NarrowPortraitReferenceWidth / viewportAspect;
            float modalHeight = Mathf.Min(
                NarrowPortraitMaxModalHeight,
                logicalViewportHeight * NarrowPortraitModalHeightFraction);
            return new Vector2(NarrowPortraitModalWidth, modalHeight);
        }

        private static float FitPortraitRowHeight(
            float preferredHeight, float spacing, int rowCount, float modalHeight)
        {
            if (rowCount <= 0)
            {
                return preferredHeight;
            }

            float maxHeight = (NarrowPortraitRowsAnchorMaxY - NarrowPortraitRowsAnchorMinY) * modalHeight;
            float totalHeight = (rowCount * preferredHeight) + ((rowCount - 1) * spacing);
            if (totalHeight <= maxHeight)
            {
                return preferredHeight;
            }

            return Mathf.Max(24f, (maxHeight - ((rowCount - 1) * spacing)) / rowCount);
        }

        private void ResolveRowMetrics(int rowCount, out float rowHeight, out float spacing, out int fontSize)
        {
            if (_activeScope == RpgMapBountyBoardScope.ActiveMap)
            {
                if (_isNarrowPortraitLayout)
                {
                    spacing = 24f;
                    rowHeight = FitPortraitRowHeight(360f, spacing, rowCount, _modalRect.sizeDelta.y);
                    fontSize = 42;
                }
                else
                {
                    rowHeight = 76f;
                    spacing = 10f;
                    fontSize = 18;
                }
            }
            else
            {
                if (_isNarrowPortraitLayout)
                {
                    spacing = 8f;
                    rowHeight = FitPortraitRowHeight(136f, spacing, rowCount, _modalRect.sizeDelta.y);
                    fontSize = rowHeight >= 110f ? 36 : 32;
                }
                else
                {
                    rowHeight = 29f;
                    spacing = 2f;
                    fontSize = 18;
                }
            }
        }

        private void RelayoutSpawnedRows()
        {
            if (_spawnedRows.Count == 0)
            {
                return;
            }

            ResolveRowMetrics(_spawnedRows.Count, out float rowHeight, out float spacing, out int fontSize);
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row == null)
                {
                    continue;
                }

                var rect = row.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchoredPosition = new Vector2(0f, -(i * (rowHeight + spacing)));
                    rect.sizeDelta = new Vector2(0f, rowHeight);
                }

                Text label = row.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.fontSize = fontSize;
                }
            }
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

        private bool CanClick(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.IsInteractable();
        }

        private void HandleClaimClicked()
        {
            if (!CanClick(_claimButton))
            {
                return;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            // A claim belongs to the displayed region and save revision. A
            // same-region restore can replace eligibility and wallet state.
            if (facade.CurrentMapId != _activeMapSummary.MapId ||
                _bootstrapper.SaveRestoreRevision != _displayedRestoreRevision)
            {
                SetFeedback("map.bounty.board.feedback.changed");
                Refresh();
                return;
            }

            RpgMapCompletionSummary summary = facade.GetCompletionSummary();
            foreach (RpgMapFieldBountyDef bounty in RpgMapBountyAndSupplyCatalog.GetBounties(summary.MapId))
            {
                if (IsClaimable(facade.BountyAndSupply, bounty, summary) !=
                    _displayedClaimIds.Contains(bounty.Id))
                {
                    SetFeedback("map.bounty.board.feedback.changed");
                    Refresh();
                    return;
                }
            }
            List<RpgMapFieldBountyDef> claimed = facade.BountyAndSupply.ClaimCompletedBounties(summary);

            if (claimed.Count > 0)
            {
                int totalSilver = 0;
                for (int i = 0; i < claimed.Count; i++)
                {
                    totalSilver += claimed[i].SaltSilverReward;
                }

                SetFeedback("map.bounty.board.feedback.claimed", claimed.Count, totalSilver);
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            }
            else
            {
                SetFeedback("map.bounty.board.feedback.none");
            }

            Refresh();
        }

        private static bool IsClaimable(RpgMapFieldBountyAndSupplyService bountySvc,
            RpgMapFieldBountyDef bounty, RpgMapCompletionSummary summary) =>
            !bountySvc.IsBountyClaimed(bounty) &&
            RpgMapFieldBountyAndSupplyService.EvaluateProgressCount(bounty, summary) >= bounty.TargetCount;

        private void UpdateTabHighlight()
        {
            SetButtonColor(_activeMapTabButton, _activeScope == RpgMapBountyBoardScope.ActiveMap);
            SetButtonColor(_allRegionsTabButton, _activeScope == RpgMapBountyBoardScope.AllRegions);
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
            int fontSize,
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
                _font, fontSize, TextAnchor.MiddleLeft,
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
            _rowBindings.Clear();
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
            text.resizeTextForBestFit = false;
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
                font, 18, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            return btn;
        }
    }
}
