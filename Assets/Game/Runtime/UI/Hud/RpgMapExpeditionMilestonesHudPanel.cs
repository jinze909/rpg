using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Interactive UGUI Cross-Map Expedition Milestones &amp; 4-Region World Completion
    /// panel bound to RpgMapSceneBootstrapper and RpgMapExpeditionMilestoneService.
    /// Displays global world-map world progress across all 4 maps, read-only milestone summary
    /// with next target and claimable Salt-Silver preview, optional unclaimed-only filtering,
    /// and one-click claiming of eligible Salt-Silver milestone bonuses under a zero-leak lifecycle.
    /// </summary>
    public sealed class RpgMapExpeditionMilestonesHudPanel : IDisposable
    {
        // Authored milestone titles, descriptions, and SummaryLineZh are authored in Chinese,
        // while panel chrome and row badges/framing follow the active locale.

        public const float NarrowPortraitAspectThreshold = 0.60f;

        private static readonly Vector2 LegacyModalSize = new Vector2(760f, 500f);
        private const float NarrowPortraitModalWidth = 1220f;
        private const float NarrowPortraitModalMaxHeight = 2800f;
        private const float NarrowPortraitModalMinHeight = 1600f;
        private const float NarrowPortraitModalViewportHeightRatio = 0.90f;
        private const float NarrowPortraitReferenceWidth = 1280f;
        private const float NarrowPortraitHeaderAnchorMinY = 0.940f;
        private const float NarrowPortraitHeaderAnchorMaxY = 0.985f;
        private const float NarrowPortraitButtonsAnchorMaxY = 0.934f;
        private const float NarrowPortraitDefaultButtonsHeightFraction = 0.050f;
        private const float NarrowPortraitSummaryHeightFraction = 0.108f;
        private const float NarrowPortraitStatusHeightFraction = 0.040f;
        private const float NarrowPortraitRowsAnchorMinY = 0.014f;
        // 180 logical units at 1280x720 Expand = 45.0 px on 320x568 / 320x800 (>= 44 px touch target).
        private const float NarrowPortraitMinTouchTargetHeight = 180f;
        private const float NarrowPortraitPreferredRowHeight = 200f;
        private const float NarrowPortraitRowSpacing = 8f;

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly Dictionary<string, int> _localClaimOverlay =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly RpgMapExpeditionMilestoneService _milestoneService;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly RectTransform _rowsRect;
        private readonly Transform _rowContainer;
        private readonly Text _headerText;
        private readonly Text _summaryText;
        private readonly Text _statusText;
        private readonly Button _claimAllButton;
        private readonly Text _claimAllButtonText;
        private readonly Button _filterButton;
        private readonly Text _filterButtonText;
        private readonly struct RowBinding
        {
            public readonly Text Label;
            public readonly bool IsClaimed;
            public readonly bool IsSatisfied;
            public readonly string TitleZh;
            public readonly int CurrentCount;
            public readonly int TargetCount;
            public readonly string DescriptionZh;
            public readonly int SaltSilverReward;

            public RowBinding(
                Text label,
                bool isClaimed,
                bool isSatisfied,
                string titleZh,
                int currentCount,
                int targetCount,
                string descriptionZh,
                int saltSilverReward)
            {
                Label = label;
                IsClaimed = isClaimed;
                IsSatisfied = isSatisfied;
                TitleZh = titleZh;
                CurrentCount = currentCount;
                TargetCount = targetCount;
                DescriptionZh = descriptionZh;
                SaltSilverReward = saltSilverReward;
            }
        }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly List<RowBinding> _rowBindings = new List<RowBinding>();
        private RpgMapMilestoneSummary _lastMilestoneSummary;
        private bool _isNarrowPortraitLayout;
        private bool _unclaimedOnly;
        private int _claimableCount;
        private int _claimedCount;
        private int _milestoneCount;
        private int _overallCompletionPercent;
        private RpgMapCrossMapProgressSnapshot _lastProgress;
        private bool _hasProgress;
        private bool _hasClaimedStatus;
        private int _lastClaimedCount;
        private int _lastClaimedSilver;
        private int _lastClaimedBalance;
        private bool _visible;
        private bool _disposed;

        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public bool UnclaimedOnly => _unclaimedOnly;
        public RpgMapMilestoneSummary LastMilestoneSummary => _lastMilestoneSummary;
        public int ClaimableSaltSilver => _lastMilestoneSummary.UnclaimedSaltSilverReward;
        public string MilestoneSummaryLineZh => _lastMilestoneSummary.SummaryLineZh;
        public int DisplayedMilestoneRowCount => _spawnedRows.Count;
        public int ClaimableCount => _claimableCount;
        public int ClaimedCount => _claimedCount;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string SummaryText => _summaryText != null ? _summaryText.text : string.Empty;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;

        public RpgMapExpeditionMilestonesHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));

            Action<RpgMapExpeditionMilestoneDef> onUnlocked = def =>
            {
                if (!_bootstrapper.IsDisposed)
                {
                    _bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(def.SaltSilverReward);
                }
            };

            if (getInt == null && setInt == null)
            {
                // Read and write live save state; never shadow a restored claim flag.
                _milestoneService = _bootstrapper.CreateExpeditionMilestoneService(onUnlocked);
            }
            else if (getInt != null && setInt != null)
            {
                // A fully supplied external store is likewise authoritative.
                _milestoneService = new RpgMapExpeditionMilestoneService(getInt, setInt, onUnlocked);
            }
            else
            {
                // Preserve the standalone partial-delegate fallback for callers
                // without a complete writable/readable store pair.
                Func<string, int> reader = k =>
                {
                    if (_localClaimOverlay.TryGetValue(k, out int localVal))
                    {
                        return localVal;
                    }

                    if (getInt != null)
                    {
                        return getInt(k);
                    }

                    IReadOnlyDictionary<string, int> store = _bootstrapper.Store;
                    return (store != null && store.TryGetValue(k, out int v)) ? v : 0;
                };

                Action<string, int> writer = (k, v) =>
                {
                    _localClaimOverlay[k] = v;
                    setInt?.Invoke(k, v);
                };

                _milestoneService = new RpgMapExpeditionMilestoneService(reader, writer, onUnlocked);
            }

            _rootObject = new GameObject("MapExpeditionMilestonesHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 69;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(1280f, 720f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "MilestonesModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.89f), new Vector2(0.70f, 0.96f),
                15, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.86f, 0.56f, 1f));

            _claimAllButton = CreateActionButton(
                modal.transform,
                "ClaimAllButton",
                new Vector2(0.72f, 0.89f), new Vector2(0.96f, 0.96f),
                RpgUiLocalization.Get("map.expedition.milestones.claim_all_button"),
                interactable: false,
                HandleClaimAllClicked);
            _claimAllButtonText = _claimAllButton.GetComponentInChildren<Text>(true);

            _summaryText = CreateText(
                modal.transform,
                "SummaryLabel",
                new Vector2(0.04f, 0.77f), new Vector2(0.96f, 0.88f),
                12, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.92f, 0.96f, 1f));

            _statusText = CreateText(
                modal.transform,
                "StatusLabel",
                new Vector2(0.04f, 0.69f), new Vector2(0.73f, 0.76f),
                12, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.90f, 0.68f, 1f));

            _filterButton = CreateActionButton(
                modal.transform, "ToggleUnclaimedFilterButton",
                new Vector2(0.75f, 0.69f), new Vector2(0.96f, 0.76f),
                RpgUiLocalization.Get("map.expedition.milestones.filter_all"), interactable: true,
                () =>
                {
                    if (CanReceiveInput() && _filterButton != null &&
                        _filterButton.isActiveAndEnabled && _filterButton.IsInteractable())
                    {
                        TrySetUnclaimedOnly(!_unclaimedOnly);
                    }
                });
            _filterButtonText = _filterButton.GetComponentInChildren<Text>(true);

            var rowsGo = new GameObject("MilestoneRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowsRect = rowsGo.GetComponent<RectTransform>();
            _rowsRect.anchorMin = new Vector2(0.04f, 0.04f);
            _rowsRect.anchorMax = new Vector2(0.96f, 0.67f);
            _rowsRect.offsetMin = Vector2.zero;
            _rowsRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            RpgUiLocalization.Changed += RefreshLocalizedCopy;
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());

            _visible = false;
            _rootObject.SetActive(false);
            Refresh();
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed)
            {
                return;
            }

            bool narrow = !float.IsNaN(viewportAspect) &&
                          !float.IsInfinity(viewportAspect) &&
                          viewportAspect > 0f &&
                          viewportAspect <= NarrowPortraitAspectThreshold;
            _isNarrowPortraitLayout = narrow;

            if (narrow)
            {
                Vector2 modalSize = ComputeNarrowPortraitModalSize(viewportAspect);
                _modalRect.sizeDelta = modalSize;
                ResolveNarrowPortraitVerticalAnchors(
                    modalSize.y,
                    out float btnMinY,
                    out float summaryMinY,
                    out float summaryMaxY,
                    out float statusMinY,
                    out float statusMaxY,
                    out float rowsMaxY);

                SetAnchors(_headerText.rectTransform,
                    new Vector2(0.04f, NarrowPortraitHeaderAnchorMinY),
                    new Vector2(0.96f, NarrowPortraitHeaderAnchorMaxY));

                SetAnchors((RectTransform)_claimAllButton.transform,
                    new Vector2(0.04f, btnMinY),
                    new Vector2(0.64f, NarrowPortraitButtonsAnchorMaxY));
                if (_claimAllButtonText != null)
                {
                    SetTextFontSize(_claimAllButtonText, 40);
                }

                SetAnchors((RectTransform)_filterButton.transform,
                    new Vector2(0.66f, btnMinY),
                    new Vector2(0.96f, NarrowPortraitButtonsAnchorMaxY));
                if (_filterButtonText != null)
                {
                    SetTextFontSize(_filterButtonText, 40);
                }

                SetAnchors(_summaryText.rectTransform,
                    new Vector2(0.04f, summaryMinY),
                    new Vector2(0.96f, summaryMaxY));

                SetAnchors(_statusText.rectTransform,
                    new Vector2(0.04f, statusMinY),
                    new Vector2(0.96f, statusMaxY));

                SetAnchors(_rowsRect,
                    new Vector2(0.04f, NarrowPortraitRowsAnchorMinY),
                    new Vector2(0.96f, rowsMaxY));
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.70f, 0.96f));

                SetAnchors((RectTransform)_claimAllButton.transform, new Vector2(0.72f, 0.89f), new Vector2(0.96f, 0.96f));
                if (_claimAllButtonText != null)
                {
                    SetTextFontSize(_claimAllButtonText, 12);
                }

                SetAnchors((RectTransform)_filterButton.transform, new Vector2(0.75f, 0.69f), new Vector2(0.96f, 0.76f));
                if (_filterButtonText != null)
                {
                    SetTextFontSize(_filterButtonText, 12);
                }

                SetAnchors(_summaryText.rectTransform, new Vector2(0.04f, 0.77f), new Vector2(0.96f, 0.88f));

                SetAnchors(_statusText.rectTransform, new Vector2(0.04f, 0.69f), new Vector2(0.73f, 0.76f));

                SetAnchors(_rowsRect, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.67f));
            }

            UpdateHeaderFit();
            UpdateSummaryAndStatusFit();
            RelayoutSpawnedRows();
        }

        public bool Show()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return false;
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

        public bool TrySetUnclaimedOnly(bool unclaimedOnly)
        {
            if (!IsPanelInteractable())
            {
                return false;
            }

            _unclaimedOnly = unclaimedOnly;
            Refresh();
            return true;
        }

        public bool TryClickClaimAllEligible()
        {
            if (!CanClaimFromButton())
            {
                return false;
            }

            _claimAllButton.onClick.Invoke();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();
            _claimableCount = 0;
            _claimedCount = 0;

            _lastMilestoneSummary = _milestoneService.BuildMilestoneSummary();
            List<RpgMapMilestoneStatus> statuses =
                _milestoneService.BuildStatusList(out RpgMapCrossMapProgressSnapshot progress);

            for (int i = 0; i < statuses.Count; i++)
            {
                if (statuses[i].IsClaimed)
                {
                    _claimedCount++;
                }
                else if (statuses[i].IsSatisfied)
                {
                    _claimableCount++;
                }
            }

            _overallCompletionPercent = progress.OverallWorldCompletionPercent;
            _milestoneCount = statuses.Count;
            _lastProgress = progress;
            _hasProgress = true;
            UpdateHeaderCopy();
            UpdateSummaryCopy();

            UpdateClaimButtonState();
            UpdateFilterButtonCopy();

            int visibleRowCount = 0;
            for (int i = 0; i < statuses.Count; i++)
            {
                if (!_unclaimedOnly || !statuses[i].IsClaimed)
                {
                    visibleRowCount++;
                }
            }

            ResolveRowMetrics(visibleRowCount, out float rowHeight, out float spacing);
            int rowIndex = 0;

            for (int i = 0; i < statuses.Count; i++)
            {
                RpgMapMilestoneStatus st = statuses[i];
                if (_unclaimedOnly && st.IsClaimed)
                {
                    continue;
                }

                RpgMapExpeditionMilestoneDef d = st.Definition;
                string line = FormatRowText(
                    st.IsClaimed,
                    st.IsSatisfied,
                    d.TitleZh,
                    st.CurrentCount,
                    d.TargetCount,
                    d.DescriptionZh,
                    d.SaltSilverReward);

                Color bg = st.IsClaimed
                    ? new Color(0.16f, 0.22f, 0.16f, 0.90f)
                    : (st.IsSatisfied ? new Color(0.26f, 0.23f, 0.14f, 0.94f) : new Color(0.12f, 0.14f, 0.19f, 0.86f));

                Text label = SpawnInfoRow("MilestoneRow_" + d.Id, rowIndex++, rowHeight, spacing, line, bg);
                _rowBindings.Add(new RowBinding(
                    label,
                    st.IsClaimed,
                    st.IsSatisfied,
                    d.TitleZh,
                    st.CurrentCount,
                    d.TargetCount,
                    d.DescriptionZh,
                    d.SaltSilverReward));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            RpgUiLocalization.Changed -= RefreshLocalizedCopy;
            if (_claimAllButton != null)
            {
                _claimAllButton.onClick.RemoveAllListeners();
            }

            if (_filterButton != null)
            {
                _filterButton.onClick.RemoveAllListeners();
            }

            _visible = false;
            ClearRows();
            RpgPresentationMath.DestroySafe(_rootObject);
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

        private bool CanClaimFromButton()
        {
            return CanReceiveInput() && _claimAllButton != null &&
                _claimAllButton.isActiveAndEnabled && _claimAllButton.gameObject.activeInHierarchy &&
                _claimAllButton.IsInteractable();
        }

        private void HandleClaimAllClicked()
        {
            // UnityEvent.Invoke bypasses Selectable's normal input guards.
            if (!CanClaimFromButton())
            {
                return;
            }

            List<RpgMapExpeditionMilestoneDef> claimed = _milestoneService.EvaluateAndClaimAll(out _);
            if (claimed.Count > 0)
            {
                int totalSilver = 0;
                for (int i = 0; i < claimed.Count; i++)
                {
                    totalSilver += claimed[i].SaltSilverReward;
                }

                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
                _hasClaimedStatus = true;
                _lastClaimedCount = claimed.Count;
                _lastClaimedSilver = totalSilver;
                _lastClaimedBalance = _bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                UpdateStatusCopy();
            }

            Refresh();
        }

        private void UpdateClaimButtonState()
        {
            if (_claimAllButton == null)
            {
                return;
            }

            bool canClaim = _claimableCount > 0;
            _claimAllButton.interactable = canClaim;
            var img = _claimAllButton.GetComponent<Image>();
            if (img != null)
            {
                img.color = canClaim
                    ? new Color(0.34f, 0.28f, 0.14f, 0.96f)
                    : new Color(0.16f, 0.17f, 0.20f, 0.70f);
            }

            UpdateClaimButtonCopy();
        }

        private void RefreshLocalizedCopy()
        {
            if (IsDisposed)
            {
                return;
            }

            UpdateHeaderCopy();
            UpdateSummaryCopy();
            UpdateStatusCopy();
            UpdateClaimButtonCopy();
            UpdateFilterButtonCopy();
            RefreshLocalizedRows();
        }

        private void RefreshLocalizedRows()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                RowBinding binding = _rowBindings[i];
                if (binding.Label != null)
                {
                    binding.Label.text = FormatRowText(
                        binding.IsClaimed,
                        binding.IsSatisfied,
                        binding.TitleZh,
                        binding.CurrentCount,
                        binding.TargetCount,
                        binding.DescriptionZh,
                        binding.SaltSilverReward);
                }
            }
        }

        private static string FormatRowText(
            bool isClaimed,
            bool isSatisfied,
            string titleZh,
            int currentCount,
            int targetCount,
            string descriptionZh,
            int saltSilverReward)
        {
            string badge = RpgUiLocalization.Get(isClaimed
                ? "map.expedition.milestones.badge_claimed"
                : (isSatisfied ? "map.expedition.milestones.badge_claimable" : "map.expedition.milestones.badge_in_progress"));
            return badge + string.Format(
                RpgUiLocalization.Get("map.expedition.milestones.row"),
                titleZh,
                currentCount,
                targetCount,
                descriptionZh,
                saltSilverReward);
        }

        private void UpdateSummaryAndStatusFit()
        {
            if (_summaryText != null)
            {
                SetTextFontSize(_summaryText, !_isNarrowPortraitLayout ? 12
                    : RpgUiLocalization.Language == RpgUiLocalization.English ? 26 : 36);
            }

            if (_statusText != null)
            {
                SetTextFontSize(_statusText, !_isNarrowPortraitLayout ? 12
                    : RpgUiLocalization.Language == RpgUiLocalization.English ? 30 : 34);
            }
        }

        private void UpdateSummaryCopy()
        {
            if (_summaryText == null)
            {
                return;
            }

            UpdateSummaryAndStatusFit();
            if (!_hasProgress)
            {
                return;
            }

            _summaryText.text = string.Format(RpgUiLocalization.Get("map.expedition.milestones.progress_line1"),
                                    _lastProgress.LootedCaches, _lastProgress.TotalCaches,
                                    _lastProgress.UnlockedShortcuts, _lastProgress.TotalShortcuts,
                                    _lastProgress.HeardRumors, _lastProgress.TotalFieldNpcs,
                                    _lastProgress.InspectedStorySpots, _lastProgress.TotalStorySpots) + "\n" +
                                string.Format(RpgUiLocalization.Get("map.expedition.milestones.progress_line2"),
                                    _lastProgress.ClaimedBounties, _lastProgress.TotalBounties,
                                    _lastProgress.ClaimedCartographyMilestones, _lastProgress.TotalCartographyMilestones,
                                    _lastProgress.SwornFactions, _lastProgress.TotalFactions) + "\n" +
                                _lastMilestoneSummary.SummaryLineZh;
        }

        private void UpdateStatusCopy()
        {
            if (_statusText == null)
            {
                return;
            }

            UpdateSummaryAndStatusFit();
            if (!_hasClaimedStatus)
            {
                return;
            }

            _statusText.text = string.Format(RpgUiLocalization.Get("map.expedition.milestones.claimed_status"),
                _lastClaimedCount, _lastClaimedSilver, _lastClaimedBalance);
        }

        private void UpdateHeaderCopy()
        {
            UpdateHeaderFit();
            _headerText.text = string.Format(RpgUiLocalization.Get("map.expedition.milestones.header"),
                _overallCompletionPercent, _claimedCount, _milestoneCount);
        }

        private void UpdateHeaderFit()
        {
            // The full English title is wider. Keep its single line inside the portrait header.
            SetTextFontSize(_headerText, !_isNarrowPortraitLayout ? 15
                : RpgUiLocalization.Language == RpgUiLocalization.English ? 36 : 44);
        }

        private void UpdateClaimButtonCopy()
        {
            if (_claimAllButtonText == null)
            {
                return;
            }

            bool canClaim = _claimableCount > 0;
            _claimAllButtonText.text = canClaim
                ? string.Format(RpgUiLocalization.Get("map.expedition.milestones.claim_button"),
                    _claimableCount, _lastMilestoneSummary.UnclaimedSaltSilverReward)
                : RpgUiLocalization.Get("map.expedition.milestones.claim_none");
        }

        private void UpdateFilterButtonCopy()
        {
            if (_filterButtonText == null)
            {
                return;
            }

            _filterButtonText.text = RpgUiLocalization.Get(_unclaimedOnly
                ? "map.expedition.milestones.filter_unclaimed"
                : "map.expedition.milestones.filter_all");
        }

        private Text SpawnInfoRow(
            string name,
            int index,
            float height,
            float spacing,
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

            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.02f) : new Vector2(0.02f, 0.05f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.98f) : new Vector2(0.98f, 0.95f);
            int rowFontSize = _isNarrowPortraitLayout ? 32 : 11;

            Text text = CreateText(
                rowGo.transform,
                "Label",
                labelMin, labelMax,
                rowFontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            _spawnedRows.Add(rowGo);
            return text;
        }

        private void RelayoutSpawnedRows()
        {
            ResolveRowMetrics(_spawnedRows.Count, out float rowHeight, out float spacing);
            int rowFontSize = _isNarrowPortraitLayout ? 32 : 11;
            Vector2 labelMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.02f) : new Vector2(0.02f, 0.05f);
            Vector2 labelMax = _isNarrowPortraitLayout ? new Vector2(0.975f, 0.98f) : new Vector2(0.98f, 0.95f);

            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject rowGo = _spawnedRows[i];
                if (rowGo == null)
                {
                    continue;
                }

                var rect = rowGo.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchoredPosition = new Vector2(0f, -(i * (rowHeight + spacing)));
                    rect.sizeDelta = new Vector2(0f, rowHeight);
                }

                Text text = rowGo.GetComponentInChildren<Text>(true);
                if (text != null)
                {
                    SetAnchors(text.rectTransform, labelMin, labelMax);
                    SetTextFontSize(text, rowFontSize);
                }
            }
        }

        private static Vector2 ComputeNarrowPortraitModalSize(float viewportAspect)
        {
            float logicalViewportHeight = NarrowPortraitReferenceWidth / viewportAspect;
            float targetHeight = Mathf.Clamp(
                logicalViewportHeight * NarrowPortraitModalViewportHeightRatio,
                NarrowPortraitModalMinHeight,
                NarrowPortraitModalMaxHeight);
            return new Vector2(NarrowPortraitModalWidth, targetHeight);
        }

        private static void ResolveNarrowPortraitVerticalAnchors(
            float modalHeight,
            out float btnMinY,
            out float summaryMinY,
            out float summaryMaxY,
            out float statusMinY,
            out float statusMaxY,
            out float rowsMaxY)
        {
            float btnFraction = modalHeight > 0f
                ? Mathf.Max(NarrowPortraitDefaultButtonsHeightFraction, NarrowPortraitMinTouchTargetHeight / modalHeight)
                : NarrowPortraitDefaultButtonsHeightFraction;
            btnMinY = NarrowPortraitButtonsAnchorMaxY - btnFraction;
            summaryMaxY = btnMinY - 0.006f;
            summaryMinY = summaryMaxY - NarrowPortraitSummaryHeightFraction;
            statusMaxY = summaryMinY - 0.004f;
            statusMinY = statusMaxY - NarrowPortraitStatusHeightFraction;
            rowsMaxY = statusMinY - 0.004f;
        }

        private void ResolveRowMetrics(int rowCount, out float rowHeight, out float spacing)
        {
            if (!_isNarrowPortraitLayout)
            {
                rowHeight = 32f;
                spacing = 5f;
                return;
            }

            spacing = NarrowPortraitRowSpacing;
            float modalHeight = _modalRect != null ? _modalRect.sizeDelta.y : NarrowPortraitModalMinHeight;
            ResolveNarrowPortraitVerticalAnchors(modalHeight, out _, out _, out _, out _, out _, out float rowsMaxY);
            float availableHeight = modalHeight * (rowsMaxY - NarrowPortraitRowsAnchorMinY);
            if (rowCount <= 0)
            {
                rowHeight = NarrowPortraitPreferredRowHeight;
                return;
            }

            float fitted = (availableHeight - spacing * (rowCount - 1)) / rowCount;
            rowHeight = Mathf.Min(NarrowPortraitPreferredRowHeight, Mathf.Max(80f, fitted));
        }

        private static float ResolveCurrentViewportAspect()
        {
            return Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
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
            go.GetComponent<Image>().color = interactable
                ? new Color(0.34f, 0.28f, 0.14f, 0.96f)
                : new Color(0.16f, 0.17f, 0.20f, 0.70f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                12, TextAnchor.MiddleCenter,
                Color.white);
            txt.text = label;
            return btn;
        }
    }
}
