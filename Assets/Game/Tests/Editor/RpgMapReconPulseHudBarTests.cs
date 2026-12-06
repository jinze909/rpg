using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapReconPulseHudBarTests
    {
        [Test]
        public void ReconPulseHudBar_CooldownLabelTicksAndReadyButtonStillTracksModalInput()
        {
            var root = new GameObject("ReconCooldownRenderRoot");
            try
            {
                bool worldInput = true;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot,
                    cooldownSeconds: 4f, canReceiveWorldInput: () => worldInput))
                {
                    var button = root.transform.Find("MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    bar.UpdateCooldownDisplay(10f);
                    var background = button.GetComponent<UnityEngine.UI.Image>();
                    var readyColor = background.color;
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.AreEqual("冷却中 (4s)", bar.ButtonLabelText);
                    var coolingColor = background.color;
                    Assert.AreNotEqual(readyColor, coolingColor);

                    bar.UpdateCooldownDisplay(10.99f);
                    Assert.AreEqual("冷却中 (4s)", bar.ButtonLabelText);
                    bar.UpdateCooldownDisplay(11f);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                    Assert.AreEqual(coolingColor, background.color);
                    bar.UpdateCooldownDisplay(float.NaN);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);

                    worldInput = false;
                    bar.UpdateCooldownDisplay(14f);
                    Assert.AreEqual("野外勘测 [就绪]", bar.ButtonLabelText);
                    Assert.AreEqual(readyColor, background.color);
                    Assert.IsFalse(button.interactable);
                    Assert.IsFalse(bar.TryClickPulseScan(14f));

                    worldInput = true;
                    bar.UpdateCooldownDisplay(14f); // Same display, new modal ownership.
                    Assert.IsTrue(button.interactable);
                    Assert.IsTrue(bar.TryClickPulseScan(14f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_ChangingRegionOrFilterClearsOldPingsWithoutResettingCooldown()
        {
            var root = new GameObject("ReconContextChangeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    var kind = bar.LastPings[0].Kind;
                    Assert.IsTrue(bar.TrySetFilterKind(kind));
                    Assert.AreEqual(0, bar.LastPingCount);
                    Assert.IsEmpty(bar.PingsText);
                    StringAssert.Contains("重新勘测", bar.BannerText);
                    Assert.IsFalse(bar.TryClickPulseScan(11f));
                    Assert.IsTrue(bar.TryClickPulseScan(14f));
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.IsTrue(bar.TrySetFilterKind(kind));
                    Assert.Greater(bar.LastPingCount, 0, "Selecting the same filter must preserve valid pings.");

                    Assert.IsTrue(boot.Driver.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    bar.UpdateCooldownDisplay(15f);
                    Assert.AreEqual(0, bar.LastPingCount);
                    Assert.IsEmpty(bar.PingsText);
                    StringAssert.Contains("重新勘测", bar.BannerText);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                    Assert.IsFalse(bar.TryClickPulseScan(15f));
                    Assert.IsTrue(bar.TryClickPulseScan(18f));
                    foreach (var ping in bar.LastPings)
                        Assert.AreEqual(kind, ping.Kind);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AllFourRegions_ReconHudClearsSameMapSaveResultsWithoutResettingCooldown()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            var root = new GameObject("ReconSameMapRestoreRoot");
            try
            {
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                    {
                        string checkpoint = boot.ExportSaveJson();
                        Assert.IsNotEmpty(checkpoint);
                        Assert.IsTrue(bar.TryClickPulseScan(10f));
                        Assert.Greater(bar.LastPingCount, 0, spec.MapId.ToString());
                        int originalCount = bar.LastPingCount;
                        string originalText = bar.PingsText;
                        Assert.IsFalse(boot.TryImportSaveJson("invalid", out _));
                        bar.UpdateCooldownDisplay(11f);
                        Assert.AreEqual(originalCount, bar.LastPingCount);
                        Assert.AreEqual(originalText, bar.PingsText);
                        Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);

                        // Same map and even identical position do not imply
                        // the scan belongs to the newly loaded save context.
                        Assert.IsTrue(boot.TryImportSaveJson(checkpoint, out string error), error);
                        Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId);
                        bar.UpdateCooldownDisplay(11f);
                        Assert.AreEqual(0, bar.LastPingCount);
                        Assert.IsEmpty(bar.PingsText);
                        StringAssert.Contains("重新勘测", bar.BannerText);
                        Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                        Assert.IsFalse(bar.TryClickPulseScan(13f));
                        Assert.IsTrue(bar.TryClickPulseScan(14f));
                        Assert.Greater(bar.LastPingCount, 0);
                        bar.UpdateCooldownDisplay(15f);
                        Assert.Greater(bar.LastPingCount, 0);
                        Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_DisabledButtonCannotScanOrConsumeCooldown()
        {
            var root = new GameObject("ReconDisabledButtonRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    var button = root.transform.Find("MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    bar.UpdateCooldownDisplay(10f);
                    button.enabled = false;
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                    button.onClick.Invoke();
                    Assert.IsFalse(bar.TryClickPulseScan(10f));
                    Assert.AreEqual(0, bar.LastPingCount);
                    button.enabled = true;
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_DisabledCanvasRejectsMouseAndHotkeyWithoutConsumingCooldown()
        {
            var root = new GameObject("ReconDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Transform hud = root.transform.Find("MapReconPulseHudBar");
                    var canvas = hud.GetComponent<Canvas>();
                    var button = hud.Find("ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    bar.UpdateCooldownDisplay(10f);
                    string originalBanner = bar.BannerText;
                    canvas.enabled = false;
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                    button.onClick.Invoke();
                    Assert.IsFalse(bar.TryClickPulseScan(10f));
                    Assert.AreEqual(0, bar.LastPingCount);
                    Assert.AreEqual(originalBanner, bar.BannerText);
                    Assert.IsEmpty(bar.PingsText);

                    canvas.enabled = true;
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                    bar.UpdateCooldownDisplay(14f);
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_MouseEventAndHotkeyShareSessionClock()
        {
            var root = new GameObject("ReconSharedClockRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    var button = root.transform.Find("MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    // Use a separate, exactly representable session clock. Adding a live
                    // fractional time near a float boundary can round now + 9f to less
                    // than one second after now + 8f, so the label correctly rounds up.
                    const float now = 4096f;
                    bar.UpdateCooldownDisplay(now);
                    button.onClick.Invoke();
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                    bar.UpdateCooldownDisplay(now + 1f);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                    Assert.IsFalse(bar.TryClickPulseScan(now + 1f));
                    Assert.IsTrue(bar.TryClickPulseScan(now + 4f));
                    bar.UpdateCooldownDisplay(now + 7f);
                    Assert.AreEqual("冷却中 (1s)", bar.ButtonLabelText);
                    bar.UpdateCooldownDisplay(now + 8f);
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    button.onClick.Invoke();
                    bar.UpdateCooldownDisplay(now + 9f);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_ScansNearbyTargetsRespectsCooldownAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapReconPulseHudBarTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBar = new RpgMapReconPulseHudBar(root.transform, warmupBoot))
                {
                    warmupBar.TryClickPulseScan(1f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.LessOrEqual(bar.LastPingCount, 3);
                    Assert.IsTrue(bar.BannerText.Contains("勘测发现"));
                    Assert.IsFalse(string.IsNullOrEmpty(bar.PingsText));

                    // During cooldown, button is disabled and click is rejected.
                    Assert.IsFalse(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.ButtonLabelText.Contains("冷却中"));
                    Assert.IsFalse(bar.TryClickPulseScan(12f));

                    // After cooldown expires, button becomes ready again.
                    bar.UpdateCooldownDisplay(15f);
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.ButtonLabelText.Contains("就绪"));
                    Assert.IsTrue(bar.TryClickPulseScan(15f));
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
        public void ReconPulseHudBar_SupportsCategoryFilterAndCooldownFreeNearestPreview()
        {
            var root = new GameObject("ReconFilterPreviewRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.IsNull(bar.ActiveFilterKind);
                    Assert.AreEqual("全部分类", bar.ActiveFilterLabelZh);
                    Assert.IsFalse(bar.TryPreviewNearestForActiveFilter(out _));

                    // Discover at least one live ping category in range around the Soundwell spawn.
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    RpgMapReconPingKind inRangeKind = bar.LastPings[0].Kind;

                    // After cooldown expires, set the filter and verify cooldown-free nearest preview.
                    bar.UpdateCooldownDisplay(15f);
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.IsTrue(bar.TrySetFilterKind(inRangeKind));
                    Assert.AreEqual(inRangeKind, bar.ActiveFilterKind);
                    Assert.IsTrue(bar.TryPreviewNearestForActiveFilter(out RpgMapReconPing nearest));
                    Assert.AreEqual(inRangeKind, nearest.Kind);
                    Assert.IsTrue(bar.IsScanButtonInteractable);

                    // Filtered pulse scan returns only pings of the selected category and tags the banner.
                    Assert.IsTrue(bar.TryClickPulseScan(15f));
                    Assert.Greater(bar.LastPingCount, 0);
                    Assert.IsTrue(bar.BannerText.Contains("[" + bar.ActiveFilterLabelZh + "]"));
                    for (int i = 0; i < bar.LastPings.Count; i++)
                    {
                        Assert.AreEqual(inRangeKind, bar.LastPings[i].Kind);
                    }

                    // Clearing the filter restores default all-category behavior.
                    Assert.IsTrue(bar.TrySetFilterKind(null));
                    Assert.IsNull(bar.ActiveFilterKind);
                    Assert.AreEqual("全部分类", bar.ActiveFilterLabelZh);
                    Assert.IsFalse(bar.TryPreviewNearestForActiveFilter(out _));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}