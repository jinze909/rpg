using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Four-region E2E regression tests for RpgMapReconPulseHudBar verifying
    /// that changing filter category or switching regions invalidates stale recon
    /// pings without resetting pulse cooldown, while preserving valid pings on
    /// same-filter selection and releasing all native assets cleanly across EchoWell,
    /// RedSaltHarbor, WhitewaterCrossing, and MineCamp.
    /// </summary>
    public sealed class RpgMapFourRegionReconPulseHudInvalidationE2ETests
    {
        [Test]
        public void AllFourRegions_ReconPulseHudInvalidatesOnFilterAndRegionSwitchWithoutResettingCooldown()
        {
            var root = new GameObject("FourRegionReconHudInvalidationRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBar = new RpgMapReconPulseHudBar(root.transform, warmupBoot, cooldownSeconds: 4f))
                {
                    warmupBar.UpdateCooldownDisplay(0f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: specs[0].MapId,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    float clock = 10f;

                    for (int r = 0; r < specs.Count; r++)
                    {
                        RpgExpandedMapSpec spec = specs[r];
                        RpgWorldMapId nextMap = specs[(r + 1) % specs.Count].MapId;

                        Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId);

                        // Reset filter to all categories before baseline scan on this region.
                        Assert.IsTrue(bar.TrySetFilterKind(null));
                        Assert.IsTrue(bar.TryClickPulseScan(clock), $"Baseline scan failed on {spec.MapId}.");
                        Assert.Greater(bar.LastPingCount, 0, $"Expected recon pings on {spec.MapId}.");

                        RpgMapReconPingKind pickedKind = bar.LastPings[0].Kind;

                        // Switching filter clears stale pings and preserves active cooldown.
                        Assert.IsTrue(bar.TrySetFilterKind(pickedKind));
                        Assert.AreEqual(0, bar.LastPingCount, $"Filter switch did not clear pings on {spec.MapId}.");
                        Assert.IsEmpty(bar.PingsText);
                        StringAssert.Contains("重新勘测", bar.BannerText);
                        Assert.IsFalse(bar.TryClickPulseScan(clock + 1f),
                            $"Cooldown was reset after filter switch on {spec.MapId}.");

                        // After cooldown expires, filtered scan returns only matching pings.
                        clock += 4f;
                        Assert.IsTrue(bar.TryClickPulseScan(clock), $"Filtered scan failed on {spec.MapId}.");
                        Assert.Greater(bar.LastPingCount, 0);
                        for (int i = 0; i < bar.LastPings.Count; i++)
                        {
                            Assert.AreEqual(pickedKind, bar.LastPings[i].Kind,
                                $"Filtered ping kind mismatch on {spec.MapId}.");
                        }

                        // Selecting the same filter preserves valid pings.
                        int countBeforeSameFilter = bar.LastPingCount;
                        Assert.IsTrue(bar.TrySetFilterKind(pickedKind));
                        Assert.AreEqual(countBeforeSameFilter, bar.LastPingCount,
                            $"Same-filter selection unexpectedly cleared pings on {spec.MapId}.");

                        // Switching to next region invalidates old-region pings while keeping cooldown intact.
                        Assert.IsTrue(boot.Driver.SwitchMap(nextMap), $"Failed to switch to {nextMap}.");
                        bar.UpdateCooldownDisplay(clock + 1f);
                        Assert.AreEqual(0, bar.LastPingCount,
                            $"Region switch {spec.MapId}->{nextMap} did not clear stale pings.");
                        Assert.IsEmpty(bar.PingsText);
                        StringAssert.Contains("重新勘测", bar.BannerText);
                        Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                        Assert.IsFalse(bar.TryClickPulseScan(clock + 1f));

                        clock += 4f;
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore,
                    "Texture2D leak detected after four-region ReconPulseHudBar sweep.");
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore,
                    "Sprite leak detected after four-region ReconPulseHudBar sweep.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AllFourRegions_ReconHudRejectsRegressedClockEvenWithZeroCooldown()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("ReconRegressedClock_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 0f))
                    {
                        Assert.IsTrue(bar.TryClickPulseScan(10f), spec.MapId.ToString());
                        Assert.Greater(bar.LastPingCount, 0);
                        Assert.IsTrue(bar.IsScanButtonInteractable);
                        string banner = bar.BannerText;
                        string pings = bar.PingsText;
                        string label = bar.ButtonLabelText;
                        int count = bar.LastPingCount;
                        bar.UpdateCooldownDisplay(9f);
                        Assert.IsFalse(bar.TryClickPulseScan(9f));
                        Assert.AreEqual(banner, bar.BannerText);
                        Assert.AreEqual(pings, bar.PingsText);
                        Assert.AreEqual(label, bar.ButtonLabelText);
                        Assert.AreEqual(count, bar.LastPingCount);
                        // Invalid samples must not replace the clock used by the real button.
                        var button = root.GetComponentInChildren<UnityEngine.UI.Button>(true);
                        Assert.IsNotNull(button);
                        button.onClick.Invoke();
                        Assert.AreEqual(banner, bar.BannerText);
                        Assert.AreEqual(pings, bar.PingsText);
                        Assert.IsTrue(bar.TryClickPulseScan(10f));
                        Assert.IsTrue(bar.TryClickPulseScan(11f));
                        Assert.IsFalse(bar.TryClickPulseScan(10f));
                        Assert.IsTrue(bar.IsScanButtonInteractable);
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
        public void AllFourRegions_ReconHudRejectsInvalidFilterAndClockWithoutLosingPings()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string context = spec.MapId.ToString();
                var root = new GameObject("ReconInvalidRequest_" + spec.MapId);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                    {
                        var invalid = (RpgMapReconPingKind)255;
                        string initialBanner = bar.BannerText;
                        Assert.IsFalse(bar.TrySetFilterKind(invalid), context);
                        Assert.IsNull(bar.ActiveFilterKind, context);
                        Assert.AreEqual(initialBanner, bar.BannerText, context);
                        Assert.IsFalse(bar.TryClickPulseScan(-1f), context);
                        Assert.IsTrue(bar.IsScanButtonInteractable, context);

                        Assert.IsTrue(bar.TryClickPulseScan(10f), context);
                        Assert.Greater(bar.LastPingCount, 0, context);
                        var kind = bar.LastPings[0].Kind;
                        Assert.IsTrue(bar.TrySetFilterKind(kind), context);
                        Assert.IsTrue(bar.TryClickPulseScan(14f), context);
                        Assert.Greater(bar.LastPingCount, 0, context);

                        int count = bar.LastPingCount;
                        string pings = bar.PingsText;
                        string banner = bar.BannerText;
                        bar.UpdateCooldownDisplay(15f);
                        string cooldown = bar.ButtonLabelText;
                        Assert.AreEqual("冷却中 (3s)", cooldown, context);

                        Assert.IsFalse(bar.TrySetFilterKind(invalid), context);
                        foreach (float badClock in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                        {
                            bar.UpdateCooldownDisplay(badClock);
                            Assert.IsFalse(bar.TryClickPulseScan(badClock), context);
                            Assert.AreEqual(kind, bar.ActiveFilterKind, context);
                            Assert.AreEqual(count, bar.LastPingCount, context);
                            Assert.AreEqual(pings, bar.PingsText, context);
                            Assert.AreEqual(banner, bar.BannerText, context);
                            Assert.AreEqual(cooldown, bar.ButtonLabelText, context);
                            Assert.IsFalse(bar.IsScanButtonInteractable, context);
                        }

                        Assert.IsTrue(bar.TryPreviewNearestForActiveFilter(out var nearest), context);
                        Assert.AreEqual(kind, nearest.Kind, context);
                        Assert.IsFalse(bar.TryClickPulseScan(17f), context);
                        Assert.IsTrue(bar.TryClickPulseScan(18f), context);
                        Assert.Greater(bar.LastPingCount, 0, context);
                        Assert.IsTrue(bar.TrySetFilterKind(null), context);
                        Assert.IsNull(bar.ActiveFilterKind, context);
                        Assert.AreEqual(0, bar.LastPingCount, context);
                        Assert.IsFalse(bar.TryClickPulseScan(19f), context);
                    }
                    Assert.AreEqual(0, root.transform.childCount, context);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

    }
}
