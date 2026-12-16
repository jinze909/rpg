using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionCartographyReputationHudE2ETests
    {
        private static readonly RpgWorldMapId[] FourRegions =
        {
            RpgWorldMapId.EchoWell,
            RpgWorldMapId.RedSaltHarbor,
            RpgWorldMapId.WhitewaterCrossing,
            RpgWorldMapId.MineCamp
        };

        [Test]
        public void FourRegion_CartographyReputationHudPanel_RejectsInvisibleAndDisposedOwnerInput()
        {
            for (int i = 0; i < FourRegions.Length; i++)
            {
                var current = FourRegions[i];
                var remote = FourRegions[(i + 1) % FourRegions.Length];
                var root = new GameObject("CartographyOwnerGuard_" + current);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: current, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapCartographyReputationHudPanel")
                            .GetComponent<Canvas>();
                        var tab = canvas.transform.Find("CartographyReputationModalBox/RegionTabs/Tab_" + remote)
                            .GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(tab.IsInteractable());
                        string header = panel.HeaderText;
                        string summary = panel.SummaryText;
                        int rows = panel.DisplayedRowCount;
                        int silver = panel.RemainingMilestoneSaltSilver;

                        canvas.enabled = false;
                        Assert.IsTrue(tab.IsInteractable());
                        tab.onClick.Invoke();
                        Assert.IsFalse(panel.TrySelectRegion(remote));
                        Assert.IsFalse(panel.TrySelectHighestStandingRegion());
                        Assert.AreEqual(current, panel.SelectedMapId);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.SummaryText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(silver, panel.RemainingMilestoneSaltSilver);
                        canvas.enabled = true;

                        Assert.IsTrue(panel.TrySelectRegion(remote));
                        Assert.AreEqual(remote, panel.SelectedMapId);
                        Assert.IsFalse(panel.HasCurrentMapCartographyPreview);
                        Assert.IsTrue(panel.Hide());
                        string remoteHeader = panel.HeaderText;
                        string remoteSummary = panel.SummaryText;
                        int remoteRows = panel.DisplayedRowCount;
                        boot.Dispose();

                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        tab.onClick.Invoke();
                        Assert.IsFalse(panel.TrySelectRegion(current));
                        Assert.IsFalse(panel.TrySelectHighestStandingRegion());
                        Assert.AreEqual(remote, panel.SelectedMapId);
                        Assert.AreEqual(remoteHeader, panel.HeaderText);
                        Assert.AreEqual(remoteSummary, panel.SummaryText);
                        Assert.AreEqual(remoteRows, panel.DisplayedRowCount);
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
        public void FourRegion_CartographyReputationHudPanel_LivePreviewAndRemoteTabsAcrossAllFourRegionsWithZeroSpriteLeak()
        {
            // Warm up one-time UGUI/font and per-region caches before steady-state leak baseline.
            var warmupGo = new GameObject("MapFourRegionCartographyWarmupHost");
            var warmupCtrl = warmupGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                warmupCtrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                for (int i = 1; i < FourRegions.Length; i++)
                {
                    Assert.IsTrue(warmupCtrl.Bootstrapper.SwitchMap(FourRegions[i]));
                }

                Assert.IsTrue(warmupCtrl.MenuRouter.OpenModal(RpgMapModalKind.CartographyReputation));
                warmupCtrl.MenuRouter.CloseAll();
            }
            finally
            {
                warmupCtrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(warmupGo);
            }

            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            var hostGo = new GameObject("MapFourRegionCartographyE2EHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var panel = ctrl.MenuRouter.CartographyPanel;

                for (int i = 0; i < FourRegions.Length; i++)
                {
                    RpgWorldMapId currentRegion = FourRegions[i];
                    if (boot.Driver.Facade.CurrentMapId != currentRegion)
                    {
                        Assert.IsTrue(boot.SwitchMap(currentRegion));
                    }

                    Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CartographyReputation));
                    Assert.IsTrue(panel.IsVisible);
                    Assert.IsTrue(panel.TrySelectRegion(currentRegion));
                    Assert.AreEqual(currentRegion, panel.SelectedMapId);
                    Assert.IsTrue(panel.HasCurrentMapCartographyPreview);
                    Assert.AreEqual(currentRegion, panel.LastCartographyPreview.MapId);
                    StringAssert.Contains(RpgUiLocalization.Get("map.reputation.panel.current_suffix"), panel.HeaderText);
                    StringAssert.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "综合堪舆度" : "Overall survey:",
                        panel.SummaryText);
                    StringAssert.Contains("【堪舆里程碑】", panel.CartographyPreviewSummaryZh);
                    StringAssert.Contains("【四境声望总览】", panel.WorldReputationSummaryZh);
                    Assert.AreEqual(panel.RemainingMilestoneSaltSilver, panel.LastCartographyPreview.RemainingSaltSilver);
                    Assert.GreaterOrEqual(panel.ActiveDistrictCoverageRatio, 0f);
                    Assert.LessOrEqual(panel.ActiveDistrictCoverageRatio, 1f);
                    Assert.AreEqual(3, panel.TotalMilestoneCount);
                    Assert.Greater(panel.DisplayedRowCount, 3);

                    for (int j = 0; j < FourRegions.Length; j++)
                    {
                        RpgWorldMapId otherRegion = FourRegions[j];
                        if (otherRegion == currentRegion)
                        {
                            continue;
                        }

                        Assert.IsTrue(panel.TrySelectRegion(otherRegion));
                        Assert.AreEqual(otherRegion, panel.SelectedMapId);
                        Assert.IsFalse(panel.HasCurrentMapCartographyPreview);
                        Assert.AreEqual(string.Empty, panel.CartographyPreviewSummaryZh);
                        Assert.AreEqual(0f, panel.ActiveDistrictCoverageRatio, 0.0001f);
                        StringAssert.Contains(
                            RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "非当前所在区域" : "Not your current region",
                            panel.SummaryText);
                        Assert.Greater(panel.DisplayedRowCount, 3);
                    }
                }

                ctrl.MenuRouter.CloseAll();
                Assert.IsFalse(panel.IsVisible);
                Assert.IsFalse(ctrl.MenuRouter.HasAnyModalOpen);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }

        [Test]
        public void FourRegion_CartographyReputationHudPanel_TrySelectHighestStandingRegionTracksDynamicLeader()
        {
            var hostGo = new GameObject("MapFourRegionCartographyLeaderHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var panel = ctrl.MenuRouter.CartographyPanel;
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CartographyReputation));

                int[] cumulativePoints = { 100, 250, 450, 700 };
                for (int i = 0; i < FourRegions.Length; i++)
                {
                    RpgWorldMapId leader = FourRegions[i];
                    RpgWorldMapId nonLeader = FourRegions[(i + 1) % FourRegions.Length];

                    ctrl.CampHaven.Reputation.AddPoints(leader, cumulativePoints[i]);
                    Assert.IsTrue(panel.TrySelectRegion(nonLeader));
                    Assert.AreEqual(nonLeader, panel.SelectedMapId);

                    panel.Refresh();
                    Assert.AreEqual(leader, panel.LastWorldReputationOverview.HighestStandingMapId);
                    Assert.IsTrue(panel.TrySelectHighestStandingRegion());
                    Assert.AreEqual(leader, panel.SelectedMapId);
                    StringAssert.Contains("【四境声望总览】", panel.WorldReputationSummaryZh);
                }

                ctrl.MenuRouter.CloseAll();
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void FourRegion_CartographyReputationHudPanel_EnforcesModalExclusionAndPostShutdownGuard()
        {
            var hostGo = new GameObject("MapFourRegionCartographyLifecycleHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            RpgMapCartographyReputationHudPanel panel = null;
            try
            {
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                panel = ctrl.MenuRouter.CartographyPanel;
                var milestones = ctrl.MenuRouter.MilestonesPanel;

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CartographyReputation));
                Assert.IsTrue(panel.IsVisible);
                Assert.IsFalse(milestones.IsVisible);

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.ExpeditionMilestones));
                Assert.IsFalse(panel.IsVisible);
                Assert.IsTrue(milestones.IsVisible);

                ctrl.MenuRouter.CloseAll();
                Assert.IsFalse(panel.IsVisible);
                Assert.IsFalse(milestones.IsVisible);
                Assert.IsFalse(ctrl.MenuRouter.HasAnyModalOpen);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }

            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.IsDisposed);
            Assert.IsFalse(panel.IsVisible);
            Assert.IsFalse(panel.TrySelectRegion(RpgWorldMapId.MineCamp));
            Assert.IsFalse(panel.TrySelectHighestStandingRegion());
        }
    }
}
