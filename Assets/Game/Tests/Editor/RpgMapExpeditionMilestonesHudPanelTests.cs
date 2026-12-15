using System.Linq;
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionMilestonesHudPanelTests
    {
        [Test]
        public void ExpeditionMilestonesHudPanel_NarrowPortraitLayout_FitsRowsAndRestoresLegacyLayout()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MilestonePortraitLayoutRoot");
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var region in RpgExpandedWorldScale.AllSpecs)
            {
                store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                    RpgMapRegionalReputationService.SwornThreshold;
            }

            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionMilestonesHudPanel(
                    root.transform,
                    boot,
                    k => store.TryGetValue(k, out int value) ? value : 0,
                    (k, v) => store[k] = v))
                {
                    var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("MilestonesModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var summary = modal.Find("SummaryLabel").GetComponent<Text>();
                    var status = modal.Find("StatusLabel").GetComponent<Text>();
                    var claimBtn = modal.Find("ClaimAllButton").GetComponent<Button>();
                    var claimLabel = claimBtn.GetComponentInChildren<Text>(true);
                    var filterBtn = modal.Find("ToggleUnclaimedFilterButton").GetComponent<Button>();
                    var filterLabel = filterBtn.GetComponentInChildren<Text>(true);
                    var rowsRect = modal.Find("MilestoneRows").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show());
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(2800f, modal.sizeDelta.y, 0.01f);
                    Assert.AreEqual(44, header.fontSize);
                    Assert.AreEqual(36, summary.fontSize);
                    Assert.AreEqual(34, status.fontSize);
                    Assert.AreEqual(40, claimLabel.fontSize);
                    Assert.AreEqual(40, filterLabel.fontSize);
                    Assert.IsFalse(header.resizeTextForBestFit);
                    Assert.IsFalse(summary.resizeTextForBestFit);
                    Assert.IsFalse(status.resizeTextForBestFit);
                    Assert.IsFalse(claimLabel.resizeTextForBestFit);
                    Assert.IsFalse(filterLabel.resizeTextForBestFit);

                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(header.rectTransform.rect.height + 1f, header.preferredHeight);
                    Assert.GreaterOrEqual(summary.rectTransform.rect.height + 1f, summary.preferredHeight);
                    Assert.GreaterOrEqual(claimLabel.rectTransform.rect.width + 1f, claimLabel.preferredWidth);
                    Assert.GreaterOrEqual(claimLabel.rectTransform.rect.height + 1f, claimLabel.preferredHeight);
                    Assert.GreaterOrEqual(filterLabel.rectTransform.rect.width + 1f, filterLabel.preferredWidth);
                    Assert.GreaterOrEqual(filterLabel.rectTransform.rect.height + 1f, filterLabel.preferredHeight);

                    Assert.AreEqual(8, rowsRect.childCount);
                    float rowsContainerHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        var rowLabel = rowRect.GetComponentInChildren<Text>(true);
                        Assert.AreEqual(200f, rowRect.sizeDelta.y, 0.01f);
                        Assert.AreEqual(32, rowLabel.fontSize);
                        Assert.IsFalse(rowLabel.resizeTextForBestFit);
                        Assert.GreaterOrEqual(rowLabel.rectTransform.rect.height + 1f, rowLabel.preferredHeight);
                        float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                        Assert.LessOrEqual(bottomExtent, rowsContainerHeight + 1f);
                    }

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-milestones-portrait-claimable-zh", 320, 800);

                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(2044.8f, modal.sizeDelta.y, 0.5f);
                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(header.rectTransform.rect.height + 1f, header.preferredHeight);
                    Assert.GreaterOrEqual(summary.rectTransform.rect.height + 1f, summary.preferredHeight);
                    float shortRowsHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        var rowLabel = rowRect.GetComponentInChildren<Text>(true);
                        Assert.AreEqual(32, rowLabel.fontSize);
                        Assert.GreaterOrEqual(rowLabel.rectTransform.rect.height + 1f, rowLabel.preferredHeight);
                        float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                        Assert.LessOrEqual(bottomExtent, shortRowsHeight + 1f);
                    }

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-milestones-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);

                    Assert.IsTrue(panel.TryClickClaimAllEligible());
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1, panel.ClaimedCount);
                    Assert.IsTrue(panel.StatusText.Contains("300"));
                    Assert.IsTrue(panel.TrySetUnclaimedOnly(true));
                    Assert.AreEqual(7, panel.DisplayedMilestoneRowCount);

                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(status.rectTransform.rect.height + 1f, status.preferredHeight);
                    Assert.GreaterOrEqual(claimLabel.rectTransform.rect.width + 1f, claimLabel.preferredWidth);
                    Assert.GreaterOrEqual(filterLabel.rectTransform.rect.width + 1f, filterLabel.preferredWidth);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-milestones-portrait-claimed-unclaimed-filter-zh", 320, 800);

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(760f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(500f, modal.sizeDelta.y, 0.01f);
                    Assert.AreEqual(15, header.fontSize);
                    Assert.AreEqual(12, summary.fontSize);
                    Assert.AreEqual(12, status.fontSize);
                    Assert.AreEqual(12, claimLabel.fontSize);
                    Assert.AreEqual(12, filterLabel.fontSize);
                    Assert.AreEqual(32f, rowsRect.GetChild(0).GetComponent<RectTransform>().sizeDelta.y, 0.01f);
                    Assert.AreEqual(11, rowsRect.GetChild(0).GetComponentInChildren<Text>(true).fontSize);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-milestones-legacy-restored-zh", 960, 540);

                    panel.ApplyLayoutForViewportAspect(0f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(-0.5f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_AllFourRegions_UnclaimedFilterButtonChangesRowsWithoutPayingRewards()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("MilestoneFilter_" + spec.MapId);
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var region in RpgExpandedWorldScale.AllSpecs)
                    store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                        RpgMapRegionalReputationService.SwornThreshold;
                int writes = 0;
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot,
                        k => store.TryGetValue(k, out int value) ? value : 0,
                        (k, v) => { writes++; store[k] = v; }))
                    {
                        var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("MilestonesModalBox");
                        var filter = modal.Find("ToggleUnclaimedFilterButton").GetComponent<Button>();
                        var label = filter.GetComponentInChildren<Text>(true);
                        var supply = boot.Driver.Facade.BountyAndSupply;
                        int initialSilver = supply.SaltSilverBalance;
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.UnclaimedOnly);
                        Assert.IsTrue(panel.Show());
                        Assert.AreSame(font, label.font);
                        Assert.AreEqual("显示：全部", label.text);
                        Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        Assert.AreEqual("显示：未领取", label.text);
                        Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                        Assert.AreEqual(0, writes);
                        Assert.AreEqual(initialSilver, supply.SaltSilverBalance);
                        canvas.enabled = false;
                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        canvas.enabled = true;
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        group.interactable = true;
                        filter.interactable = false;
                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        filter.interactable = true;
                        Assert.IsTrue(panel.TryClickClaimAllEligible());
                        Assert.AreEqual(7, panel.DisplayedMilestoneRowCount);
                        Assert.AreEqual(1, panel.ClaimedCount);
                        Assert.AreEqual(0, panel.ClaimableCount);
                        int paidWrites = writes;
                        Assert.AreEqual(initialSilver + 300, supply.SaltSilverBalance);
                        Canvas.ForceUpdateCanvases();
                        Assert.GreaterOrEqual(label.rectTransform.rect.width + 1f, label.preferredWidth);
                        Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f, label.preferredHeight);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-milestones-filter-" + spec.MapId + "-unclaimed-zh");
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.UnclaimedOnly);
                        Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                        Assert.AreEqual("显示：全部", label.text);
                        Assert.AreEqual(paidWrites, writes);
                        Assert.AreEqual(initialSilver + 300, supply.SaltSilverBalance);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-milestones-filter-" + spec.MapId + "-all-zh");
                        boot.Dispose();
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.UnclaimedOnly);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("ExpeditionDisposedOwner_" + spec.MapId);
                try
                {
                    var store = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var region in RpgExpandedWorldScale.AllSpecs)
                    {
                        store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                            RpgMapRegionalReputationService.SwornThreshold;
                    }

                    int writes = 0;
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot,
                        k => store.TryGetValue(k, out int value) ? value : 0,
                        (k, v) => { writes++; store[k] = v; }))
                    {
                        Assert.IsTrue(panel.Show());
                        Assert.AreEqual(1, panel.ClaimableCount);
                        Assert.AreEqual(300, panel.ClaimableSaltSilver);
                        Assert.IsTrue(panel.TrySetUnclaimedOnly(true));
                        var action = root.transform
                            .Find("MapExpeditionMilestonesHudPanel/MilestonesModalBox/ClaimAllButton")
                            .GetComponent<UnityEngine.UI.Button>().onClick;
                        Assert.IsTrue(panel.Hide());
                        string header = panel.HeaderText;
                        string summary = panel.SummaryText;
                        string status = panel.StatusText;
                        int rows = panel.DisplayedMilestoneRowCount;
                        boot.Dispose();

                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        Assert.IsFalse(panel.TrySetUnclaimedOnly(false));
                        Assert.IsTrue(panel.UnclaimedOnly);
                        Assert.AreEqual(1, panel.ClaimableCount);
                        Assert.AreEqual(0, panel.ClaimedCount);
                        Assert.AreEqual(300, panel.ClaimableSaltSilver);
                        Assert.AreEqual(rows, panel.DisplayedMilestoneRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryText);
                        Assert.AreEqual(status, panel.StatusText);
                        Assert.AreEqual(0, writes);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_DisabledCanvasRejectsClaimAndFilterUntilRestored()
        {
            var root = new GameObject("ExpeditionDisabledCanvasRoot");
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            const string claimKey = "rpg.world.milestone.four_regions_sworn";
            try
            {
                foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
                {
                    store[RpgMapRegionalReputationService.ReputationKey(spec.MapId)] =
                        RpgMapRegionalReputationService.SwornThreshold;
                }

                int writes = 0;
                int Read(string key) => store.TryGetValue(key, out int value) ? value : 0;
                void Write(string key, int value)
                {
                    writes++;
                    store[key] = value;
                }

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot, Read, Write))
                {
                    Assert.IsTrue(panel.Show());
                    var supply = boot.Driver.Facade.BountyAndSupply;
                    int initialSilver = supply.SaltSilverBalance;
                    var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                    var button = canvas.transform.Find("MilestonesModalBox/ClaimAllButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    var action = button.onClick;
                    Assert.AreEqual(1, panel.ClaimableCount);
                    Assert.AreEqual(300, panel.ClaimableSaltSilver);
                    Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                    string status = panel.StatusText;
                    string summary = panel.SummaryText;

                    canvas.enabled = false;
                    Assert.IsTrue(button.IsInteractable());
                    action.Invoke();
                    Assert.IsFalse(panel.TryClickClaimAllEligible());
                    Assert.IsFalse(panel.TrySetUnclaimedOnly(true));
                    Assert.IsFalse(panel.UnclaimedOnly);
                    Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                    Assert.AreEqual(1, panel.ClaimableCount);
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(0, Read(claimKey));
                    Assert.AreEqual(0, writes);
                    Assert.AreEqual(initialSilver, supply.SaltSilverBalance);
                    Assert.AreEqual(status, panel.StatusText);
                    Assert.AreEqual(summary, panel.SummaryText);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TrySetUnclaimedOnly(true));
                    action.Invoke();
                    Assert.AreEqual(1, panel.ClaimedCount);
                    Assert.AreEqual(0, panel.ClaimableCount);
                    Assert.AreEqual(7, panel.DisplayedMilestoneRowCount);
                    Assert.AreEqual(1, Read(claimKey));
                    Assert.AreEqual(initialSilver + 300, supply.SaltSilverBalance);
                    int writesAfterClaim = writes;
                    action.Invoke();
                    Assert.IsFalse(panel.TryClickClaimAllEligible());
                    Assert.AreEqual(writesAfterClaim, writes);
                    Assert.AreEqual(initialSilver + 300, supply.SaltSilverBalance);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_ClaimFlagsAndWalletFollowRestoredSave()
        {
            var root = new GameObject("ExpeditionClaimSaveRoot");
            var ctrl = root.AddComponent<RpgMapPlayModeController>();
            const string claimKey = "rpg.world.milestone.four_regions_sworn";
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var boot = ctrl.Bootstrapper;
                foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
                {
                    ctrl.CampHaven.Reputation.AddPoints(spec.MapId, RpgMapRegionalReputationService.SwornThreshold);
                }

                int initialSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                string before = boot.ExportSaveJson();
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.ExpeditionMilestones));
                var panel = ctrl.MenuRouter.MilestonesPanel;
                Assert.AreEqual(1, panel.ClaimableCount);
                Assert.AreEqual(300, panel.ClaimableSaltSilver);
                StringAssert.Contains("【远征里程碑】", panel.MilestoneSummaryLineZh);
                Assert.IsTrue(panel.TryClickClaimAllEligible());
                Assert.AreEqual(1, boot.Store[claimKey]);
                Assert.AreEqual(initialSilver + 300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                string after = boot.ExportSaveJson();

                Assert.IsTrue(boot.TryImportSaveJson(before, out string beforeError), beforeError);
                panel.Refresh();
                Assert.AreEqual(0, panel.ClaimedCount);
                Assert.AreEqual(1, panel.ClaimableCount);
                Assert.AreEqual(initialSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.IsTrue(panel.TryClickClaimAllEligible());
                Assert.AreEqual(initialSilver + 300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                // A new controller/panel reading the claimed save must not pay it again.
                ctrl.Shutdown();
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                boot = ctrl.Bootstrapper;
                Assert.IsTrue(boot.TryImportSaveJson(after, out string afterError), afterError);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.ExpeditionMilestones));
                panel = ctrl.MenuRouter.MilestonesPanel;
                Assert.AreEqual(1, panel.ClaimedCount);
                Assert.AreEqual(0, panel.ClaimableCount);
                Assert.AreEqual(0, panel.ClaimableSaltSilver);
                Assert.IsFalse(panel.TryClickClaimAllEligible());
                Assert.AreEqual(1, boot.Store[claimKey]);
                Assert.AreEqual(initialSilver + 300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_RejectsHiddenDisabledAndDisposedClaimActions()
        {
            var root = new GameObject("ExpeditionClaimLifetimeRoot");
            var externalStore = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                for (int i = 0; i < specs.Count; i++)
                {
                    externalStore[RpgMapRegionalReputationService.ReputationKey(specs[i].MapId)] =
                        RpgMapRegionalReputationService.SwornThreshold;
                }

                int writes = 0;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    int initialSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    int Read(string key) => externalStore.TryGetValue(key, out int value) ? value : 0;
                    void Write(string key, int value)
                    {
                        writes++;
                        externalStore[key] = value;
                    }

                    UnityEngine.UI.Button ClaimButton() => root.transform
                        .Find("MapExpeditionMilestonesHudPanel/MilestonesModalBox/ClaimAllButton")
                        .GetComponent<UnityEngine.UI.Button>();

                    void AssertUnclaimed()
                    {
                        Assert.AreEqual(0, writes);
                        Assert.AreEqual(initialSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    }

                    using (var panel = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot, Read, Write))
                    {
                        Assert.AreEqual(1, panel.ClaimableCount);
                        Assert.IsFalse(panel.TrySetUnclaimedOnly(true));
                        var button = ClaimButton();
                        var action = button.onClick;
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        AssertUnclaimed();

                        Assert.IsTrue(panel.Show());
                        button.interactable = false;
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        AssertUnclaimed();

                        panel.Refresh();
                        Assert.IsTrue(button.interactable);
                        root.SetActive(false);
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        Assert.IsFalse(panel.TrySetUnclaimedOnly(true));
                        AssertUnclaimed();
                        root.SetActive(true);

                        Assert.IsTrue(panel.Hide());
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        AssertUnclaimed();

                        Assert.IsTrue(panel.Show());
                        panel.Dispose();
                        action.Invoke();
                        Assert.IsFalse(panel.TryClickClaimAllEligible());
                        Assert.IsFalse(panel.TrySetUnclaimedOnly(true));
                        AssertUnclaimed();
                    }

                    using (var reopened = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot, Read, Write))
                    {
                        Assert.IsTrue(reopened.Show());
                        Assert.AreEqual(1, reopened.ClaimableCount);
                        var action = ClaimButton().onClick;
                        action.Invoke();
                        Assert.AreEqual(1, reopened.ClaimedCount);
                        Assert.AreEqual(0, reopened.ClaimableCount);
                        Assert.AreEqual(initialSilver + 300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.Greater(writes, 0);
                        int writesAfterClaim = writes;
                        action.Invoke();
                        Assert.IsFalse(reopened.TryClickClaimAllEligible());
                        Assert.AreEqual(writesAfterClaim, writes);
                        Assert.AreEqual(initialSilver + 300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionMilestonesHudPanel_ClaimsEligibleRewardsCreditsSilverAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapExpeditionMilestonesHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapExpeditionMilestonesHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var externalStore = new Dictionary<string, int>(StringComparer.Ordinal);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionMilestonesHudPanel(
                    root.transform,
                    boot,
                    getInt: k => externalStore.TryGetValue(k, out int v) ? v : 0,
                    setInt: (k, v) => externalStore[k] = v))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);
                    Assert.AreEqual(0, panel.ClaimableCount);
                    Assert.AreEqual(0, panel.ClaimableSaltSilver);
                    Assert.IsFalse(panel.UnclaimedOnly);
                    Assert.IsFalse(panel.TryClickClaimAllEligible());
                    StringAssert.Contains("【远征里程碑】", panel.SummaryText);

                    // Satisfy four_regions_sworn (+300 Salt-Silver).
                    IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                    for (int i = 0; i < specs.Count; i++)
                    {
                        externalStore[RpgMapRegionalReputationService.ReputationKey(specs[i].MapId)] =
                            RpgMapRegionalReputationService.SwornThreshold;
                    }

                    panel.Refresh();
                    Assert.AreEqual(1, panel.ClaimableCount);
                    Assert.AreEqual(300, panel.ClaimableSaltSilver);
                    Assert.IsTrue(panel.TryClickClaimAllEligible());
                    Assert.AreEqual(0, panel.ClaimableCount);
                    Assert.AreEqual(0, panel.ClaimableSaltSilver);
                    Assert.AreEqual(1, panel.ClaimedCount);
                    Assert.AreEqual(300, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.StatusText.Contains("300"));

                    // UnclaimedOnly hides the claimed milestone (8 -> 7) and respects ancestor CanvasGroup lock.
                    Assert.IsTrue(panel.TrySetUnclaimedOnly(true));
                    Assert.IsTrue(panel.UnclaimedOnly);
                    Assert.AreEqual(7, panel.DisplayedMilestoneRowCount);

                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySetUnclaimedOnly(false));
                    Assert.IsTrue(panel.UnclaimedOnly);
                    group.interactable = true;

                    Assert.IsTrue(panel.TrySetUnclaimedOnly(false));
                    Assert.AreEqual(8, panel.DisplayedMilestoneRowCount);

                    // Duplicate claim is disabled/idempotent.
                    Assert.IsFalse(panel.TryClickClaimAllEligible());

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionMilestonesLiveLocale_TranslatesActionButtonsWithoutResettingRowsOrClaimState()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MilestoneLiveLocaleRoot");
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var region in RpgExpandedWorldScale.AllSpecs)
            {
                store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                    RpgMapRegionalReputationService.SwornThreshold;
            }

            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    using (var panel = new RpgMapExpeditionMilestonesHudPanel(
                        root.transform,
                        boot,
                        k => store.TryGetValue(k, out int value) ? value : 0,
                        (k, v) => store[k] = v))
                    {
                        var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("MilestonesModalBox").GetComponent<RectTransform>();
                        var claimBtn = modal.Find("ClaimAllButton").GetComponent<Button>();
                        var filterBtn = modal.Find("ToggleUnclaimedFilterButton").GetComponent<Button>();
                        var rowsRect = modal.Find("MilestoneRows").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show());
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();

                        int expectedClaimable = panel.ClaimableCount;
                        int expectedSilver = panel.ClaimableSaltSilver;
                        Assert.Greater(expectedClaimable, 0);
                        Assert.Greater(expectedSilver, 0);
                        Assert.Greater(rowsRect.childCount, 0);

                        var firstRow = rowsRect.GetChild(0);
                        var claimAction = claimBtn.onClick;
                        var filterAction = filterBtn.onClick;
                        int balanceBefore = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;

                        Text headerLabel = modal.Find("HeaderLabel").GetComponent<Text>();
                        string originalHeader = panel.HeaderText;
                        StringAssert.StartsWith("四境远征总录", originalHeader);

                        string expectedClaimZh = $"领取奖励（{expectedClaimable}｜+{expectedSilver}盐银）";
                        string expectedClaimEn = $"Claim rewards ({expectedClaimable} | +{expectedSilver} salt silver)";

                        AssertButtonCopy(claimBtn, expectedClaimZh, checkWidth: true);
                        AssertButtonCopy(filterBtn, "显示：全部", checkWidth: true);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        AssertButtonCopy(claimBtn, expectedClaimEn, checkWidth: true);
                        AssertButtonCopy(filterBtn, "Show: all", checkWidth: true);
                        StringAssert.StartsWith("Four-Region Expedition Record", panel.HeaderText);
                        var numbers = System.Text.RegularExpressions.Regex.Matches(originalHeader, @"\d+")
                            .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray();
                        var localizedNumbers = System.Text.RegularExpressions.Regex.Matches(panel.HeaderText, @"\d+")
                            .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray();
                        CollectionAssert.AreEqual(numbers, localizedNumbers, "Switching language must not change progress counts.");
                        Assert.LessOrEqual(headerLabel.preferredWidth, headerLabel.rectTransform.rect.width + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-milestones-actions-320x568-en", 320, 568);

                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsFalse(panel.UnclaimedOnly);
                        Assert.AreEqual(expectedClaimable, panel.ClaimableCount);
                        Assert.AreEqual(balanceBefore, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreSame(firstRow, rowsRect.GetChild(0));
                        Assert.AreSame(claimAction, claimBtn.onClick);
                        Assert.AreSame(filterAction, filterBtn.onClick);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        AssertButtonCopy(claimBtn, expectedClaimZh, checkWidth: true);
                        AssertButtonCopy(filterBtn, "显示：全部", checkWidth: true);
                        Assert.AreEqual(originalHeader, panel.HeaderText);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-milestones-actions-320x568-zh", 320, 568);
                        Assert.AreSame(firstRow, rowsRect.GetChild(0));

                        // Filter toggle under English stays localized across live switches.
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        filterBtn.onClick.Invoke();
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        AssertButtonCopy(filterBtn, "Show: unclaimed", checkWidth: true);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.UnclaimedOnly);
                        AssertButtonCopy(filterBtn, "显示：未领取", checkWidth: true);

                        // Claiming transitions ClaimAllButton to the empty-claim state in both locales.
                        Assert.IsTrue(panel.TryClickClaimAllEligible());
                        Assert.AreEqual(0, panel.ClaimableCount);
                        AssertButtonCopy(claimBtn, "暂无可领", checkWidth: true);

                        foreach (float aspect in new[] { 320f / 800f, 16f / 9f })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                            Canvas.ForceUpdateCanvases();
                            AssertButtonCopy(claimBtn, "Nothing to claim", checkWidth: true);
                            AssertButtonCopy(filterBtn, "Show: unclaimed", checkWidth: true);
                            Assert.LessOrEqual(headerLabel.preferredWidth, headerLabel.rectTransform.rect.width + 1f);

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Canvas.ForceUpdateCanvases();
                            AssertButtonCopy(claimBtn, "暂无可领", checkWidth: true);
                            AssertButtonCopy(filterBtn, "显示：未领取", checkWidth: true);
                        }
                    }

                    // Disposed panel must stay unsubscribed from live locale changes.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertButtonCopy(Button button, string expectedText, bool checkWidth)
        {
            var label = button.GetComponentInChildren<Text>(true);
            Assert.IsNotNull(label, button.name);
            Assert.AreEqual(expectedText, label.text, button.name);
            if (checkWidth)
            {
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, button.name + ":" + label.text);
            }
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, button.name + ":" + label.text);
        }
    }
}
