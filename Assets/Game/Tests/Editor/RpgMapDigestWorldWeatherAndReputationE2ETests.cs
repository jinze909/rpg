using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDigestWorldWeatherAndReputationE2ETests
    {
        [Test]
        public void PlayModeE2E_GazetteerSafestToggleReadinessProvisioningAndWorldDigestZeroLeak()
        {
            var hostGo = new GameObject("MapDigestWeatherRepE2ETestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.WhitewaterCrossing,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.MenuRouter.OpenModal(RpgMapModalKind.WorldGazetteer);
                ctrl.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                DateTime clock = new DateTime(2026, 11, 26, 1, 30, 0, DateTimeKind.Utc);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.WhitewaterCrossing,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    utcNowProvider: () => clock,
                    overrideTileSlices: new Sprite[] { null });

                RpgMapGrandRuntimeFacade facade = ctrl.Bootstrapper.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);

                // 1. Open WorldGazetteer (G) and toggle safest-route mode -> MineCamp shows clear 1-hop route.
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.G, out RpgMapModalKind gazetteerModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = gazetteerModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal);
                Assert.IsTrue(ctrl.MenuRouter.GazetteerPanel.TryToggleSafestRoute());
                Assert.IsTrue(ctrl.MenuRouter.GazetteerPanel.PreferSafestRoute);
                Assert.IsTrue(ctrl.MenuRouter.GazetteerPanel.StatusText.Contains(
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：避险优先" : "Route: safest first"));

                RpgMapRegionGazetteerCard mineCard = FindCard(ctrl.MenuRouter.GazetteerPanel.LastCards, RpgWorldMapId.MineCamp);
                Assert.AreEqual(1, mineCard.RouteHopCount);
                Assert.IsFalse(mineCard.IsHazardousRoute);
                Assert.IsTrue(mineCard.FormattedCardZh.Contains("1跳可达"));

                // 2. Open ExpeditionReadiness (P), fund Salt-Silver, and auto-provision with preferSafestRoute=true.
                facade.BountyAndSupply.AddSaltSilver(300);
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.P, out RpgMapModalKind prepModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = prepModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.MenuRouter.ActiveModal);
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryAutoProvisionForDestination(
                    RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, preferSafestRoute: true));
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.LastProvisioningReceipt.FullyProvisioned);
                Assert.AreEqual(
                    "当前路线无需补购，仍可选备辅助物资",
                    ctrl.MenuRouter.ReadinessPanel.FormatProvisioningBreakdownForDestination(
                        RpgWorldMapId.MineCamp, preferSafestRoute: true));

                // 3. Build live Expedition Digest -> includes 4-region weather bulletin, world reputation overview, and milestone summary.
                RpgMapExpeditionDigest digest = ctrl.BuildExpeditionDigest();
                Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, digest.MapId);
                Assert.GreaterOrEqual(digest.HazardousRegionCount, 1);
                Assert.IsTrue(digest.WorldWeatherBulletinZh.Contains("【四境气象速报】"));
                Assert.IsTrue(digest.WorldWeatherBulletinZh.Contains("高危预警"));
                Assert.IsTrue(digest.WorldReputationSummaryZh.Contains("【四境声望总览】"));
                Assert.IsTrue(digest.MilestoneSummaryZh.Contains("【远征里程碑】"));
                Assert.IsTrue(digest.FormattedDigestZh.Contains("【四境气象速报】"));
                Assert.IsTrue(digest.FormattedDigestZh.Contains("【四境声望总览】"));
                Assert.IsTrue(digest.FormattedDigestZh.Contains("【远征里程碑】"));

                ctrl.Shutdown();
                Assert.AreEqual(0, hostGo.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private static RpgMapRegionGazetteerCard FindCard(
            IReadOnlyList<RpgMapRegionGazetteerCard> cards,
            RpgWorldMapId mapId)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].MapId == mapId)
                {
                    return cards[i];
                }
            }

            Assert.Fail("Expected gazetteer card for map: " + mapId);
            return default;
        }
    }
}
