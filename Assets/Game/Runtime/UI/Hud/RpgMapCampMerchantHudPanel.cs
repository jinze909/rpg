using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum RpgCampMerchantTab : byte
    {
        Supplies = 0,
        Bounties = 1
    }

    /// <summary>
    /// Interactive UGUI Camp Merchant & Regional Bounty Board panel bound to
    /// RpgMapSceneBootstrapper and RpgMapCampHavenService.
    /// Supports switching between reputation-discounted camp supplies and regional
    /// exploration bounties, with live wallet/HUD refresh and zero-leak disposal.
    /// </summary>
    public sealed class RpgMapCampMerchantHudPanel : IDisposable
    {
        private const float NarrowPortraitAspectThreshold = 0.60f;
        private const float NarrowPortraitModalWidth = 916f;
        private const float NarrowPortraitMinModalHeight = 1440f;
        private const float NarrowPortraitMaxModalHeight = 2240f;
        private const float NarrowPortraitModalHeightFraction = 0.90f;
        private const float NarrowPortraitRowsAnchorMinY = 0.025f;
        private const float NarrowPortraitTabAnchorMaxY = 0.902f;
        private const float NarrowPortraitDefaultTabHeightFraction = 0.060f;
        private const float NarrowPortraitFeedbackHeightFraction = 0.062f;
        private const float NarrowPortraitSectionGapFraction = 0.008f;
        // 136 logical units at 960x540 Expand = 45.3 px on 320x568 / 320x800 (>= 44 px touch target).
        private const float NarrowPortraitMinTouchTargetHeight = 136f;
        private static readonly Vector2 LegacyModalSize = new Vector2(900f, 510f);

        private readonly RpgMapSceneBootstrapper _bootstrapper;
        private readonly RpgMapCampHavenService _campHaven;
        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _modalRect;
        private readonly Transform _rowContainer;
        private readonly RectTransform _rowContainerRect;
        private readonly Text _headerText;
        private readonly Text _feedbackText;
        private RpgWorldMapId? _feedbackMap;
        private RpgCampMerchantTab _feedbackTab;
        private string _feedbackKey;
        private object[] _feedbackArgs;
        private readonly Button _suppliesTabButton;
        private readonly Button _bountiesTabButton;
        private readonly Font _font;
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> _buyButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<Text, string> _supplyActionCaptionKeys = new Dictionary<Text, string>();
        private readonly List<MerchantRowBinding> _rowBindings = new List<MerchantRowBinding>();
        private Button _claimBountiesButton;
        private string _displayedFactionNameZh = string.Empty;
        private string _displayedRankNameZh = string.Empty;
        private int _displayedDiscountPercent;
        private int _displayedBalance;
        private RpgCampMerchantTab _currentTab = RpgCampMerchantTab.Supplies;
        private bool _isNarrowPortraitLayout;
        private float _appliedNarrowPortraitModalHeight;
        private bool _visible;
        private bool _disposed;

        public RpgCampMerchantTab CurrentTab => _currentTab;
        public bool IsVisible => !IsDisposed && _visible;
        public bool IsDisposed => _disposed || _rootObject == null;
        public bool IsNarrowPortraitLayout => _isNarrowPortraitLayout;
        public int DisplayedRowCount => _spawnedRows.Count;
        public string HeaderText => _headerText != null ? _headerText.text : string.Empty;
        public string FeedbackText => _feedbackText != null ? _feedbackText.text : string.Empty;

        public RpgMapCampMerchantHudPanel(
            Transform parent,
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapCampHavenService campHaven)
        {
            _bootstrapper = bootstrapper ?? throw new ArgumentNullException(nameof(bootstrapper));
            _campHaven = campHaven ?? throw new ArgumentNullException(nameof(campHaven));
            _font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            _rootObject = new GameObject("MapCampMerchantHudPanel", typeof(RectTransform), typeof(Canvas));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _canvas = _rootObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 62;
            _canvas.pixelPerfect = true;

            var scaler = _rootObject.AddComponent<CanvasScaler>();
            RpgUiTheme.FitReferenceArea(scaler, new Vector2(960f, 540f));

            GameObject modal = CreateBox(
                _rootObject.transform,
                "MerchantModalBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, LegacyModalSize,
                new Color(0.08f, 0.09f, 0.12f, 0.95f));
            _modalRect = modal.GetComponent<RectTransform>();

            _headerText = CreateText(
                modal.transform,
                "HeaderLabel",
                new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.97f),
                _font, 18, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.90f, 0.66f, 1f));

            _suppliesTabButton = CreateActionButton(
                modal.transform,
                "SuppliesTabButton",
                new Vector2(0.04f, 0.78f), new Vector2(0.32f, 0.86f),
                RpgUiLocalization.Get("map.camp.merchant.tab.supplies"),
                _font,
                true,
                () => SetTab(RpgCampMerchantTab.Supplies));

            _bountiesTabButton = CreateActionButton(
                modal.transform,
                "BountiesTabButton",
                new Vector2(0.34f, 0.78f), new Vector2(0.62f, 0.86f),
                RpgUiLocalization.Get("map.camp.merchant.tab.bounties"),
                _font,
                true,
                () => SetTab(RpgCampMerchantTab.Bounties));

            _feedbackText = CreateText(
                modal.transform,
                "FeedbackLabel",
                new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.77f),
                _font, 16, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.91f, 0.94f, 1f));

            var rowsGo = new GameObject("MerchantRows", typeof(RectTransform));
            rowsGo.transform.SetParent(modal.transform, false);
            _rowContainerRect = rowsGo.GetComponent<RectTransform>();
            _rowContainerRect.anchorMin = new Vector2(0.04f, 0.05f);
            _rowContainerRect.anchorMax = new Vector2(0.96f, 0.67f);
            _rowContainerRect.offsetMin = Vector2.zero;
            _rowContainerRect.offsetMax = Vector2.zero;
            _rowContainer = rowsGo.transform;

            _visible = false;
            _rootObject.SetActive(false);
            ApplyLayoutForViewportAspect(ResolveCurrentViewportAspect());
            Refresh();
            RpgUiLocalization.Changed += LocalizeActions;
        }

        private void LocalizeActions()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
                return;

            // Do not rebuild live stock quotes or move the selected tab on a language change.
            _suppliesTabButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.camp.merchant.tab.supplies");
            _bountiesTabButton.GetComponentInChildren<Text>(true).text =
                RpgUiLocalization.Get("map.camp.merchant.tab.bounties");
            foreach (var entry in _supplyActionCaptionKeys)
            {
                if (entry.Key != null)
                    entry.Key.text = RpgUiLocalization.Get(entry.Value);
            }
            RefreshLocalizedRows();
            RefreshHeadingCaption();
            RefreshFeedbackCaption();
        }

        private void RefreshLocalizedRows()
        {
            for (int i = 0; i < _rowBindings.Count; i++)
            {
                MerchantRowBinding binding = _rowBindings[i];
                if (binding.LabelText != null)
                {
                    binding.LabelText.text = FormatRowLabel(binding);
                }
            }
        }

        private static string FormatRowLabel(MerchantRowBinding binding)
        {
            switch (binding.Kind)
            {
                case MerchantRowKind.Supply:
                    return FormatSupplyRowLabel(binding.Title, binding.Detail, binding.PrimaryValue, binding.SecondaryValue);
                case MerchantRowKind.Bounty:
                    return FormatBountyRowLabel(binding.Title, binding.PrimaryValue, binding.SecondaryValue, binding.TertiaryValue, binding.Detail);
                case MerchantRowKind.ClaimAll:
                    return FormatClaimAllRowLabel();
                default:
                    return string.Empty;
            }
        }

        private static string FormatSupplyRowLabel(
            string displayName,
            string effectSummary,
            int discountedCost,
            int remaining)
        {
            return string.Format(
                RpgUiLocalization.Get("map.camp.merchant.supply_row"),
                displayName,
                effectSummary,
                discountedCost,
                remaining);
        }

        private static string FormatBountyRowLabel(
            string title,
            int progress,
            int targetCount,
            int saltSilverReward,
            string description)
        {
            return string.Format(
                RpgUiLocalization.Get("map.camp.merchant.bounty_row"),
                title,
                progress,
                targetCount,
                saltSilverReward,
                description);
        }

        private static string FormatClaimAllRowLabel()
        {
            return RpgUiLocalization.Get("map.camp.merchant.claim_row");
        }

        private void RefreshHeadingCaption()
        {
            if (_headerText == null || string.IsNullOrEmpty(_displayedFactionNameZh))
                return;

            _headerText.text = string.Format(
                RpgUiLocalization.Get("map.camp.merchant.header"),
                _displayedFactionNameZh,
                _displayedRankNameZh,
                _displayedDiscountPercent,
                _displayedBalance);
        }

        public void ApplyLayoutForViewportAspect(float viewportAspect)
        {
            if (IsDisposed || float.IsNaN(viewportAspect) || float.IsInfinity(viewportAspect) || viewportAspect <= 0f)
            {
                return;
            }

            bool nextNarrow = viewportAspect <= NarrowPortraitAspectThreshold;
            float nextModalHeight = nextNarrow ? ComputeNarrowPortraitModalHeight(viewportAspect) : 0f;
            bool changed = nextNarrow != _isNarrowPortraitLayout ||
                (nextNarrow && !Mathf.Approximately(nextModalHeight, _appliedNarrowPortraitModalHeight));
            _isNarrowPortraitLayout = nextNarrow;
            _appliedNarrowPortraitModalHeight = nextModalHeight;

            if (_isNarrowPortraitLayout)
            {
                _modalRect.sizeDelta = new Vector2(NarrowPortraitModalWidth, nextModalHeight);
                ResolveNarrowPortraitVerticalAnchors(
                    nextModalHeight,
                    out float tabMinY,
                    out float feedbackMinY,
                    out float feedbackMaxY,
                    out float rowsMaxY);

                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.910f), new Vector2(0.96f, 0.980f));
                _headerText.fontSize = 34;

                SetAnchors(_suppliesTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, tabMinY), new Vector2(0.49f, NarrowPortraitTabAnchorMaxY));
                SetAnchors(_bountiesTabButton.GetComponent<RectTransform>(), new Vector2(0.51f, tabMinY), new Vector2(0.96f, NarrowPortraitTabAnchorMaxY));
                SetButtonFontSize(_suppliesTabButton, 30);
                SetButtonFontSize(_bountiesTabButton, 30);

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, feedbackMinY), new Vector2(0.96f, feedbackMaxY));
                _feedbackText.fontSize = 28;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, NarrowPortraitRowsAnchorMinY), new Vector2(0.96f, rowsMaxY));
            }
            else
            {
                _modalRect.sizeDelta = LegacyModalSize;
                SetAnchors(_headerText.rectTransform, new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.97f));
                _headerText.fontSize = 18;

                SetAnchors(_suppliesTabButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.78f), new Vector2(0.32f, 0.86f));
                SetAnchors(_bountiesTabButton.GetComponent<RectTransform>(), new Vector2(0.34f, 0.78f), new Vector2(0.62f, 0.86f));
                SetButtonFontSize(_suppliesTabButton, 16);
                SetButtonFontSize(_bountiesTabButton, 16);

                SetAnchors(_feedbackText.rectTransform, new Vector2(0.04f, 0.69f), new Vector2(0.96f, 0.77f));
                _feedbackText.fontSize = 16;

                SetAnchors(_rowContainerRect, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.67f));
            }

            if (changed && !_bootstrapper.IsDisposed)
            {
                Refresh();
            }
        }

        public bool Show(RpgCampMerchantTab? tab = null)
        {
            if (IsDisposed || _bootstrapper.IsDisposed ||
                (tab.HasValue && !Enum.IsDefined(typeof(RpgCampMerchantTab), tab.Value)))
            {
                return false;
            }

            if (tab.HasValue)
            {
                _currentTab = tab.Value;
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

        public bool SetTab(RpgCampMerchantTab tab)
        {
            if (IsDisposed || _bootstrapper.IsDisposed || !Enum.IsDefined(typeof(RpgCampMerchantTab), tab))
            {
                return false;
            }

            _currentTab = tab;
            Refresh();
            return true;
        }

        public bool TryClickBuySupply(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) ||
                !_buyButtons.TryGetValue(itemId, out Button btn) || !CanInvoke(btn))
            {
                return false;
            }

            btn.onClick.Invoke();
            return true;
        }

        public bool TryClickClaimBounties()
        {
            if (!CanInvoke(_claimBountiesButton))
            {
                return false;
            }

            _claimBountiesButton.onClick.Invoke();
            return true;
        }

        private bool CanInvoke(Button button)
        {
            return IsVisible && _canvas != null && _canvas.isActiveAndEnabled &&
                !_bootstrapper.IsDisposed && button != null &&
                button.isActiveAndEnabled && button.gameObject.activeInHierarchy && button.IsInteractable();
        }

        public void Refresh()
        {
            if (IsDisposed || _bootstrapper.IsDisposed)
            {
                return;
            }

            ClearRows();

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgWorldMapId mapId = facade.CurrentMapId;
            if (_feedbackMap.HasValue && (_feedbackMap.Value != mapId || _feedbackTab != _currentTab))
            {
                ClearFeedback();
            }
            RpgRegionalReputationSnapshot rep = _campHaven.Reputation.GetSnapshot(mapId);
            int balance = facade.BountyAndSupply.SaltSilverBalance;

            _displayedFactionNameZh = rep.FactionNameZh;
            _displayedRankNameZh = rep.RankNameZh;
            _displayedDiscountPercent = rep.CampSupplyDiscountPercent;
            _displayedBalance = balance;
            RefreshHeadingCaption();

            if (_currentTab == RpgCampMerchantTab.Supplies)
            {
                BuildSupplyRows(mapId, facade.BountyAndSupply, balance);
            }
            else
            {
                BuildBountyRows(mapId, facade);
            }
        }

        private void BuildSupplyRows(
            RpgWorldMapId mapId,
            RpgMapFieldBountyAndSupplyService supplyService,
            int balance)
        {
            IReadOnlyList<RpgMapCampSupplyItemDef> supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            float spacing = _isNarrowPortraitLayout ? 14f : 6f;
            float rowHeight = _isNarrowPortraitLayout
                ? ComputeNarrowPortraitRowHeight(supplies.Count, spacing, 250f)
                : 46f;

            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                int discountedCost = _campHaven.GetDiscountedUnitCost(mapId, item.Id);
                int remaining = supplyService.GetRemainingStock(item.Id);
                bool canBuy = remaining > 0 && balance >= discountedCost;

                string label = FormatSupplyRowLabel(item.DisplayNameZh, item.EffectSummaryZh, discountedCost, remaining);
                string actionCaptionKey = remaining <= 0 ? "map.camp.merchant.sold_out"
                    : (canBuy ? "map.camp.merchant.buy_one" : "map.camp.merchant.short_of_silver");

                string capturedId = item.Id;
                string capturedName = item.DisplayNameZh;
                Button btn = SpawnRow(
                    "SupplyRow_" + item.Id,
                    i,
                    rowHeight,
                    spacing,
                    label,
                    RpgUiLocalization.Get(actionCaptionKey),
                    canBuy,
                    () => HandleBuySupplyClicked(capturedId, capturedName, mapId, discountedCost),
                    out Text rowLabel);

                _buyButtons[item.Id] = btn;
                _supplyActionCaptionKeys.Add(btn.GetComponentInChildren<Text>(true), actionCaptionKey);
                _rowBindings.Add(new MerchantRowBinding(
                    MerchantRowKind.Supply,
                    rowLabel,
                    item.DisplayNameZh,
                    item.EffectSummaryZh,
                    discountedCost,
                    remaining,
                    0));
            }
        }

        private void BuildBountyRows(RpgWorldMapId mapId, RpgMapGrandRuntimeFacade facade)
        {
            RpgMapCompletionSummary summary = facade.GetCompletionSummary();
            IReadOnlyList<RpgMapFieldBountyDef> bounties = RpgMapBountyAndSupplyCatalog.GetBounties(mapId);
            float spacing = _isNarrowPortraitLayout ? 18f : 8f;
            float rowHeight = _isNarrowPortraitLayout
                ? ComputeNarrowPortraitRowHeight(bounties.Count + 1, spacing, 360f)
                : 52f;
            bool anyReady = false;

            for (int i = 0; i < bounties.Count; i++)
            {
                RpgMapFieldBountyDef b = bounties[i];
                bool claimed = facade.BountyAndSupply.IsBountyClaimed(b);
                int progress = RpgMapFieldBountyAndSupplyService.EvaluateProgressCount(b, summary);
                bool ready = !claimed && progress >= b.TargetCount;
                if (ready)
                {
                    anyReady = true;
                }

                int clampedProgress = Math.Min(progress, b.TargetCount);
                string label = FormatBountyRowLabel(
                    b.TitleZh, clampedProgress, b.TargetCount, b.SaltSilverReward, b.DescriptionZh);
                string statusKey = claimed ? "map.camp.merchant.bounty.claimed"
                    : (ready ? "map.camp.merchant.bounty.ready" : "map.camp.merchant.bounty.in_progress");

                Button statusBtn = SpawnRow(
                    "BountyRow_" + b.Id,
                    i,
                    rowHeight,
                    spacing,
                    label,
                    RpgUiLocalization.Get(statusKey),
                    false,
                    null,
                    out Text rowLabel);
                _supplyActionCaptionKeys.Add(statusBtn.GetComponentInChildren<Text>(true), statusKey);
                _rowBindings.Add(new MerchantRowBinding(
                    MerchantRowKind.Bounty,
                    rowLabel,
                    b.TitleZh,
                    b.DescriptionZh,
                    clampedProgress,
                    b.TargetCount,
                    b.SaltSilverReward));
            }

            string claimCaptionKey = anyReady ? "map.camp.merchant.claim_button" : "map.camp.merchant.claim_none";
            _claimBountiesButton = SpawnRow(
                "ClaimAllBountiesRow",
                bounties.Count,
                rowHeight,
                spacing,
                FormatClaimAllRowLabel(),
                RpgUiLocalization.Get(claimCaptionKey),
                anyReady,
                HandleClaimBountiesClicked,
                out Text claimRowLabel);
            _supplyActionCaptionKeys.Add(_claimBountiesButton.GetComponentInChildren<Text>(true), claimCaptionKey);
            _rowBindings.Add(new MerchantRowBinding(
                MerchantRowKind.ClaimAll,
                claimRowLabel,
                null,
                null,
                0,
                0,
                0));
        }

        private void ClearFeedback()
        {
            _feedbackMap = null;
            _feedbackKey = null;
            _feedbackArgs = null;
            if (_feedbackText != null)
                _feedbackText.text = string.Empty;
        }

        private void SetLocalizedFeedback(string key, params object[] args)
        {
            _feedbackMap = _bootstrapper.Driver.Facade.CurrentMapId;
            _feedbackTab = _currentTab;
            _feedbackKey = key;
            _feedbackArgs = args;
            RefreshFeedbackCaption();
        }

        private void RefreshFeedbackCaption()
        {
            if (_feedbackText == null || string.IsNullOrEmpty(_feedbackKey))
                return;

            string template = RpgUiLocalization.Get(_feedbackKey);
            _feedbackText.text = _feedbackArgs != null && _feedbackArgs.Length > 0
                ? string.Format(template, _feedbackArgs)
                : template;
        }

        private void HandleBuySupplyClicked(string itemId, string itemNameZh,
            RpgWorldMapId quotedMapId, int quotedUnitCost)
        {
            RpgWorldMapId mapId = _bootstrapper.Driver.Facade.CurrentMapId;
            // The price on the visible row is an offer, not permission to
            // silently charge a different regional or reputation-based price.
            if (mapId != quotedMapId || _campHaven.GetDiscountedUnitCost(mapId, itemId) != quotedUnitCost)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.quote_changed");
                Refresh();
                return;
            }

            RpgCampSupplyPurchaseStatus status =
                _campHaven.TryPurchaseDiscountedSupply(mapId, itemId, 1, out int charged);
            if (status == RpgCampSupplyPurchaseStatus.Succeeded)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.bought", itemNameZh, charged);
            }
            else if (status == RpgCampSupplyPurchaseStatus.PurchaseInProgress)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.in_progress");
                return;
            }
            else if (status == RpgCampSupplyPurchaseStatus.QuoteChanged)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.stock_changed");
            }
            else if (status == RpgCampSupplyPurchaseStatus.RollbackFailed)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.rollback_failed", charged);
            }
            else if (status == RpgCampSupplyPurchaseStatus.InventoryWriteFailed)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.inventory_failed");
            }
            else if (status == RpgCampSupplyPurchaseStatus.WalletWriteFailed)
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.wallet_failed");
            }
            else
            {
                SetLocalizedFeedback("map.camp.merchant.feedback.failed", status);
            }

            // A rejected transaction can still change the authoritative balance
            // or stock if compensation failed. Retire the old offer and show
            // the actual state before accepting another click.
            _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
            Refresh();
        }

        private void HandleClaimBountiesClicked()
        {
            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            RpgMapCompletionSummary summary = facade.GetCompletionSummary();
            List<RpgMapFieldBountyDef> claimed = facade.BountyAndSupply.ClaimCompletedBounties(summary);
            if (claimed.Count > 0)
            {
                int totalSilver = 0;
                for (int i = 0; i < claimed.Count; i++)
                {
                    totalSilver += claimed[i].SaltSilverReward;
                }

                SetLocalizedFeedback("map.camp.merchant.feedback.claimed", claimed.Count, totalSilver);
                _bootstrapper.StatusHud.SyncFromDriver(_bootstrapper.Driver);
                Refresh();
            }
        }

        private Button SpawnRow(
            string name,
            int index,
            float height,
            float spacing,
            string label,
            string buttonLabel,
            bool interactable,
            Action onClick,
            out Text rowLabel)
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

            Vector2 labelAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.025f, 0.06f) : new Vector2(0.02f, 0.08f);
            Vector2 labelAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.73f, 0.94f) : new Vector2(0.75f, 0.92f);
            int labelFontSize = _isNarrowPortraitLayout ? 30 : 16;

            Text text = CreateText(
                rowGo.transform,
                "Label",
                labelAnchorMin, labelAnchorMax,
                _font, labelFontSize, TextAnchor.MiddleLeft,
                Color.white);
            text.text = label;

            ResolveActionButtonVerticalAnchors(height, out float btnMinY, out float btnMaxY);
            Vector2 btnAnchorMin = _isNarrowPortraitLayout ? new Vector2(0.75f, btnMinY) : new Vector2(0.77f, 0.14f);
            Vector2 btnAnchorMax = _isNarrowPortraitLayout ? new Vector2(0.975f, btnMaxY) : new Vector2(0.98f, 0.86f);
            int btnFontSize = _isNarrowPortraitLayout ? 30 : 16;

            Button btn = CreateActionButton(
                rowGo.transform,
                "ActionButton",
                btnAnchorMin, btnAnchorMax,
                buttonLabel,
                _font,
                interactable,
                onClick,
                btnFontSize);

            rowLabel = text;
            _spawnedRows.Add(rowGo);
            return btn;
        }

        private void ClearRows()
        {
            foreach (Button button in _buyButtons.Values)
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }

            if (_claimBountiesButton != null)
            {
                _claimBountiesButton.onClick.RemoveAllListeners();
            }

            _buyButtons.Clear();
            _supplyActionCaptionKeys.Clear();
            _rowBindings.Clear();
            _claimBountiesButton = null;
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
            RpgUiLocalization.Changed -= LocalizeActions;
            _visible = false;
            ClearRows();
            if (_suppliesTabButton != null)
            {
                _suppliesTabButton.onClick.RemoveAllListeners();
            }

            if (_bountiesTabButton != null)
            {
                _bountiesTabButton.onClick.RemoveAllListeners();
            }

            RpgPresentationMath.DestroySafe(_rootObject);
        }

        private static float ComputeNarrowPortraitModalHeight(float viewportAspect)
        {
            float canvasHeight = 960f / Mathf.Max(0.25f, viewportAspect);
            return Mathf.Round(Mathf.Clamp(
                canvasHeight * NarrowPortraitModalHeightFraction,
                NarrowPortraitMinModalHeight,
                NarrowPortraitMaxModalHeight));
        }

        private static void ResolveNarrowPortraitVerticalAnchors(
            float modalHeight,
            out float tabMinY,
            out float feedbackMinY,
            out float feedbackMaxY,
            out float rowsMaxY)
        {
            float tabFraction = modalHeight > 0f
                ? Mathf.Max(NarrowPortraitDefaultTabHeightFraction, NarrowPortraitMinTouchTargetHeight / modalHeight)
                : NarrowPortraitDefaultTabHeightFraction;
            tabMinY = NarrowPortraitTabAnchorMaxY - tabFraction;
            feedbackMaxY = tabMinY - NarrowPortraitSectionGapFraction;
            feedbackMinY = feedbackMaxY - NarrowPortraitFeedbackHeightFraction;
            rowsMaxY = feedbackMinY - NarrowPortraitSectionGapFraction;
        }

        private void ResolveActionButtonVerticalAnchors(
            float rowHeight, out float anchorMinY, out float anchorMaxY)
        {
            const float defaultPad = 0.14f;
            if (!_isNarrowPortraitLayout || rowHeight <= 0f)
            {
                anchorMinY = defaultPad;
                anchorMaxY = 1f - defaultPad;
                return;
            }

            float defaultFraction = 1f - (2f * defaultPad);
            if ((rowHeight * defaultFraction) >= NarrowPortraitMinTouchTargetHeight)
            {
                anchorMinY = defaultPad;
                anchorMaxY = 1f - defaultPad;
                return;
            }

            float neededFraction = Mathf.Clamp(
                NarrowPortraitMinTouchTargetHeight / rowHeight, defaultFraction, 0.92f);
            float pad = (1f - neededFraction) * 0.5f;
            anchorMinY = pad;
            anchorMaxY = 1f - pad;
        }

        private float ComputeNarrowPortraitRowHeight(int rowCount, float spacing, float maxRowHeight)
        {
            float containerHeight;
            if (_appliedNarrowPortraitModalHeight > 0f)
            {
                ResolveNarrowPortraitVerticalAnchors(
                    _appliedNarrowPortraitModalHeight, out _, out _, out _, out float rowsMaxY);
                containerHeight = _appliedNarrowPortraitModalHeight * (rowsMaxY - NarrowPortraitRowsAnchorMinY);
            }
            else
            {
                containerHeight = _rowContainerRect.rect.height;
            }
            if (rowCount <= 0 || containerHeight <= 0f)
            {
                return maxRowHeight;
            }

            float available = containerHeight - Mathf.Max(0, rowCount - 1) * spacing;
            return Mathf.Floor(Mathf.Min(maxRowHeight, available / rowCount));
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
                ? new Color(0.22f, 0.30f, 0.38f, 0.95f)
                : new Color(0.16f, 0.18f, 0.21f, 0.70f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    // Unity destruction is deferred in Play Mode; a retained event
                    // must not act on a hidden panel or a retired/disabled row.
                    if (CanInvoke(btn))
                    {
                        onClick();
                    }
                });
            }

            Text txt = CreateText(
                go.transform,
                "Text",
                Vector2.zero, Vector2.one,
                font, fontSize, TextAnchor.MiddleCenter,
                interactable ? new Color(0.98f, 0.90f, 0.56f, 1f) : new Color(0.58f, 0.60f, 0.64f, 1f));
            txt.text = label;
            return btn;
        }

        private enum MerchantRowKind : byte
        {
            Supply = 0,
            Bounty = 1,
            ClaimAll = 2
        }

        private readonly struct MerchantRowBinding
        {
            public MerchantRowBinding(
                MerchantRowKind kind,
                Text labelText,
                string title,
                string detail,
                int primaryValue,
                int secondaryValue,
                int tertiaryValue)
            {
                Kind = kind;
                LabelText = labelText;
                Title = title;
                Detail = detail;
                PrimaryValue = primaryValue;
                SecondaryValue = secondaryValue;
                TertiaryValue = tertiaryValue;
            }

            public MerchantRowKind Kind { get; }
            public Text LabelText { get; }
            public string Title { get; }
            public string Detail { get; }
            public int PrimaryValue { get; }
            public int SecondaryValue { get; }
            public int TertiaryValue { get; }
        }
    }
}
