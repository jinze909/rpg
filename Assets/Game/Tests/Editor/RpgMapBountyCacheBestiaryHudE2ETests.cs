using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBountyCacheBestiaryHudE2ETests
    {
        [Test]
        public void BountyCacheAndBestiaryHudUpgrades_SyncSharedWorldStateAndDisposeWithZeroLeak()
        {
            var panelRoot = new GameObject("MapBountyCacheBestiaryPanelRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches across all three panels before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupCache = new RpgMapCacheAndShortcutHudPanel(panelRoot.transform, warmupBoot))
                using (var warmupBounty = new RpgMapBountyBoardHudPanel(panelRoot.transform, warmupBoot))
                using (var warmupBestiary = new RpgMapBestiaryHudPanel(panelRoot.transform, warmupBoot))
                {
                    warmupCache.Show();
                    warmupCache.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts);
                    warmupCache.Hide();

                    warmupBounty.Show();
                    warmupBounty.TrySelectScope(RpgMapBountyBoardScope.AllRegions);
                    warmupBounty.TryClickClose();

                    warmupBestiary.Show();
                    warmupBestiary.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;

                    // 1. CacheAndShortcutHudPanel: remaining silver, nearest target, and IncompleteOnly filter.
                    using (var cachePanel = new RpgMapCacheAndShortcutHudPanel(panelRoot.transform, boot))
                    {
                        Assert.IsTrue(cachePanel.Show(), "CacheAndShortcutHudPanel.Show failed.");
                        Assert.AreEqual(12, cachePanel.DisplayedRowCount, "Expected 12 EchoWell caches.");
                        Assert.Greater(cachePanel.RemainingCacheSaltSilver, 0, "Expected positive remaining cache silver.");
                        Assert.IsFalse(string.IsNullOrEmpty(cachePanel.NearestIncompleteLabelZh), "Expected nearest cache label.");
                        StringAssert.Contains("未领补给盐银", cachePanel.SummaryText);

                        Assert.IsTrue(cachePanel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts), "Switch to Shortcuts tab failed.");
                        Assert.AreEqual(4, cachePanel.DisplayedRowCount, "Expected 4 EchoWell shortcuts.");

                        IReadOnlyList<RpgWorldShortcutDef> shortcuts =
                            RpgMapContentCatalog.GetShortcuts(RpgWorldMapId.EchoWell);
                        Assert.GreaterOrEqual(shortcuts.Count, 2);
                        for (int i = 0; i < 2; i++)
                        {
                            Vector2 pos = new Vector2(shortcuts[i].TriggerTile.x + 0.5f, shortcuts[i].TriggerTile.y + 0.5f);
                            Assert.IsTrue(facade.ActivityDirector.CachesAndShortcuts.TryUnlockNearbyShortcut(pos, 6f, out _),
                                "Failed to unlock shortcut index " + i);
                        }

                        cachePanel.Refresh();
                        Assert.AreEqual(2, cachePanel.UnlockedShortcutCount);
                        Assert.IsTrue(cachePanel.TrySetIncompleteOnly(true), "TrySetIncompleteOnly(true) failed.");
                        Assert.AreEqual(2, cachePanel.DisplayedRowCount);
                        Assert.IsTrue(cachePanel.Hide());
                    }

                    // 2. BountyBoardHudPanel: live BuildBountyBoardSummary readout and idempotent claim.
                    int silverBeforeBountyClaim = facade.BountyAndSupply.SaltSilverBalance;
                    using (var bountyPanel = new RpgMapBountyBoardHudPanel(panelRoot.transform, boot))
                    {
                        Assert.IsTrue(bountyPanel.Show(), "BountyBoardHudPanel.Show failed.");
                        Assert.AreEqual(1, bountyPanel.ClaimableCount);
                        Assert.AreEqual(60, bountyPanel.ClaimableSaltSilver);
                        Assert.AreEqual(150, bountyPanel.RemainingSaltSilver);
                        StringAssert.Contains("+60 盐银", bountyPanel.ClaimButtonLabelText);
                        StringAssert.Contains("可领 1 项（+60 盐银）", bountyPanel.ActiveMapSummaryZh);

                        Assert.IsTrue(bountyPanel.TryClickClaimEligible(), "TryClickClaimEligible failed.");
                        Assert.AreEqual(1, bountyPanel.ClaimedCount);
                        Assert.AreEqual(0, bountyPanel.ClaimableCount);
                        Assert.AreEqual(0, bountyPanel.ClaimableSaltSilver);
                        Assert.AreEqual(90, bountyPanel.RemainingSaltSilver);
                        Assert.AreEqual("领取本境已达标悬赏", bountyPanel.ClaimButtonLabelText);
                        Assert.AreEqual(silverBeforeBountyClaim + 60, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsTrue(bountyPanel.TryClickClose());
                    }

                    // 3. BestiaryHudPanel: remaining study silver, UnstudiedOnly filter, and batch study.
                    int silverBeforeBestiary = facade.BountyAndSupply.SaltSilverBalance;
                    using (var bestiaryPanel = new RpgMapBestiaryHudPanel(panelRoot.transform, boot))
                    {
                        Assert.IsTrue(bestiaryPanel.Show(), "BestiaryHudPanel.Show failed.");
                        int totalDossiers = bestiaryPanel.TotalDossierCount;
                        Assert.Greater(totalDossiers, 1);
                        int totalStudySilver = bestiaryPanel.RemainingStudySilver;
                        Assert.Greater(totalStudySilver, 0);

                        List<RpgMapDangerZoneDossier> dossiers =
                            facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                        Assert.IsTrue(bestiaryPanel.TryClickStudyDossier(dossiers[0].MarkerId), "TryClickStudyDossier failed.");
                        Assert.IsTrue(bestiaryPanel.TrySetUnstudiedOnly(true), "TrySetUnstudiedOnly(true) failed.");
                        Assert.AreEqual(totalDossiers - 1, bestiaryPanel.DisplayedDossierRowCount);

                        Assert.IsTrue(bestiaryPanel.TryStudyAllUnstudied(out int batchCount, out _), "TryStudyAllUnstudied failed.");
                        Assert.AreEqual(totalDossiers - 1, batchCount);
                        Assert.AreEqual(totalDossiers, bestiaryPanel.StudiedCount);
                        Assert.AreEqual(0, bestiaryPanel.RemainingStudySilver);
                        Assert.AreEqual(0, bestiaryPanel.DisplayedDossierRowCount);
                        Assert.AreEqual(silverBeforeBestiary + totalStudySilver, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsTrue(bestiaryPanel.Hide());
                    }
                }

                Assert.AreEqual(0, panelRoot.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(panelRoot);
            }
        }
    }
}
