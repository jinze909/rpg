using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBountyAndDigestHudE2ETests
    {
        [Test]
        public void BountyBoardClaimAndExpeditionDigestWeatherRisk_IntegrateEndToEndWithZeroLeak()
        {
            var root = new GameObject("MapBountyDigestHudE2ERoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBounty = new RpgMapBountyBoardHudPanel(root.transform, warmupBoot))
                using (var warmupDigest = new RpgMapExpeditionDigestHudPanel(root.transform, warmupBoot))
                {
                    warmupBounty.Show();
                    warmupBounty.Hide();
                    warmupDigest.Show(0f);
                    warmupDigest.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bountyPanel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                using (var digestPanel = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    RpgMapExplorationTracker tracker = facade.Session.Host.Tracker;

                    // 1. Discover landmarks in EchoWell to satisfy at least one regional bounty.
                    IReadOnlyList<RpgMapLandmarkMarker> markers =
                        RpgWorldLandmarkCatalog.GetMarkers(RpgWorldMapId.EchoWell);
                    int discovered = 0;
                    for (int i = 0; i < markers.Count && discovered < 8; i++)
                    {
                        if (tracker.TryDiscoverMarker(markers[i].Id))
                        {
                            discovered++;
                        }
                    }

                    Assert.IsTrue(bountyPanel.Show());
                    Assert.AreEqual(RpgMapBountyBoardScope.ActiveMap, bountyPanel.ActiveScope);
                    Assert.AreEqual(3, bountyPanel.DisplayedRowCount);
                    Assert.GreaterOrEqual(bountyPanel.ClaimableCount, 1);

                    int claimableSilver = bountyPanel.ClaimableSaltSilver;
                    int initialRemaining = bountyPanel.RemainingSaltSilver;
                    int initialBalance = facade.BountyAndSupply.SaltSilverBalance;
                    Assert.Greater(claimableSilver, 0);
                    Assert.GreaterOrEqual(initialRemaining, claimableSilver);
                    StringAssert.Contains("+" + claimableSilver + " 盐银", bountyPanel.ClaimButtonLabelText);
                    StringAssert.Contains("可领", bountyPanel.ActiveMapSummaryZh);

                    // Toggle scope ActiveMap (3) <-> AllRegions (12).
                    Assert.IsTrue(bountyPanel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    Assert.AreEqual(12, bountyPanel.DisplayedRowCount);
                    Assert.IsTrue(bountyPanel.TrySelectScope(RpgMapBountyBoardScope.ActiveMap));
                    Assert.AreEqual(3, bountyPanel.DisplayedRowCount);

                    // Claim eligible bounties and verify Salt-Silver balance & remaining summary update.
                    Assert.IsTrue(bountyPanel.TryClickClaimEligible());
                    Assert.GreaterOrEqual(bountyPanel.ClaimedCount, 1);
                    Assert.AreEqual(0, bountyPanel.ClaimableCount);
                    Assert.AreEqual(0, bountyPanel.ClaimableSaltSilver);
                    Assert.AreEqual(initialRemaining - claimableSilver, bountyPanel.RemainingSaltSilver);
                    Assert.AreEqual(initialBalance + claimableSilver, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsFalse(bountyPanel.TryClickClaimEligible());
                    Assert.IsTrue(bountyPanel.Hide());

                    // 2. ExpeditionDigestHudPanel reflects updated Salt-Silver wallet and 4-region weather risk.
                    foreach (RpgWorldMapId map in Enum.GetValues(typeof(RpgWorldMapId)))
                    {
                        facade.Atmosphere.SetWeather(map, RpgMapWeatherKind.Clear);
                    }

                    Assert.IsTrue(digestPanel.Show(10f));
                    StringAssert.Contains("盐银 " + facade.BountyAndSupply.SaltSilverBalance, digestPanel.StatusRibbonText);
                    StringAssert.Contains("【四境气象速报】", digestPanel.WorldWeatherBulletinText);
                    StringAssert.Contains("【四境声望总览】", digestPanel.WorldReputationSummaryText);
                    StringAssert.Contains("【远征里程碑】", digestPanel.MilestoneSummaryText);
                    StringAssert.Contains("高危区域", digestPanel.RiskBannerText);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, digestPanel.LastDigest.TravelRiskLevel);

                    facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    Assert.IsTrue(digestPanel.TryClickRefresh(15f));
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, digestPanel.LastDigest.TravelRiskLevel);
                    Assert.GreaterOrEqual(digestPanel.HazardousRegionCount, 1);
                    StringAssert.Contains("高危", digestPanel.RiskBannerText);

                    Assert.IsTrue(digestPanel.TryClickClose());
                    Assert.IsFalse(digestPanel.IsVisible);
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
