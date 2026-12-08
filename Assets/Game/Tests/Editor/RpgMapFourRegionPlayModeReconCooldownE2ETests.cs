using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeReconCooldownE2ETests
    {
        [Test]
        public void AllFourRegions_ReconHudChineseLabelsRemainReadableDuringScanAndCooldown()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("ReconReadable_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var hud = ctrl.ReconPulseHud;
                    Assert.IsNotNull(hud);
                    var panel = host.transform.Find("MapPlayModeUiRoot/MapReconPulseHudBar/ReconPulsePanel");
                    Assert.IsNotNull(panel);
                    var canvas = panel.GetComponentInParent<Canvas>();
                    Assert.IsNotNull(canvas);
                    var raycaster = canvas.GetComponent<GraphicRaycaster>();
                    Assert.IsNotNull(raycaster, spec.MapId.ToString());
                    var scan = panel.Find("PulseScanButton").GetComponent<Button>();
                    Assert.AreEqual(1, panel.GetComponentsInChildren<Button>(true).Length);
                    foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                        Assert.AreEqual(graphic == scan.GetComponent<Image>(), graphic.raycastTarget,
                            spec.MapId + ":" + graphic.name);
                    Canvas.ForceUpdateCanvases();
                    var events = EventSystem.current != null ? EventSystem.current :
                        UnityEngine.Object.FindFirstObjectByType<EventSystem>();
                    Assert.IsNotNull(events, spec.MapId.ToString());
                    // The headless EditMode runner has no rendered screen hit
                    // for this overlay. Verify target eligibility above and
                    // dispatch the actual UGUI click handler below, without
                    // treating this as a physical screen-raycast test.
                    var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
                    var labels = panel.GetComponentsInChildren<Text>(true);
                    Assert.AreEqual(3, labels.Length);
                    foreach (var label in labels)
                    {
                        Assert.AreSame(font, label.font, label.name);
                        Assert.AreEqual(label.name == "PingsLabel" ? 16 : 14, label.fontSize, label.name);
                    }
                    Assert.IsTrue(hud.IsScanButtonInteractable);
                    AssertReconTextFits(labels);
                    EchoWellSmokeHost.CaptureStoryCanvas(canvas,
                        "map-recon-" + spec.MapId + "-ready-zh");
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.25f);
                    Assert.Greater(hud.LastPingCount, 0);
                    Assert.IsFalse(hud.IsScanButtonInteractable);
                    StringAssert.Contains("冷却中", hud.ButtonLabelText);
                    Assert.IsNotEmpty(hud.PingsText);
                    AssertReconTextFits(labels);
                    EchoWellSmokeHost.CaptureStoryCanvas(canvas,
                        "map-recon-" + spec.MapId + "-cooldown-zh");
                    foreach (var label in labels)
                        Assert.AreSame(font, label.font, label.name);

                    // Clicking during cooldown must not replace the scan result.
                    string pings = hud.PingsText;
                    string banner = hud.BannerText;
                    Assert.IsTrue(ExecuteEvents.Execute<IPointerClickHandler>(
                        scan.gameObject, pointer, ExecuteEvents.pointerClickHandler));
                    Assert.AreEqual(pings, hud.PingsText, spec.MapId.ToString());
                    Assert.AreEqual(banner, hud.BannerText, spec.MapId.ToString());
                    Assert.IsFalse(hud.IsScanButtonInteractable);

                    // The same real Button.OnPointerClick path is available again
                    // after the exact scanner cooldown has elapsed.
                    hud.UpdateCooldownDisplay(0.25f + RpgMapFieldReconScannerService.DefaultCooldownSeconds + 1f);
                    Assert.IsTrue(hud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.IsTrue(ExecuteEvents.Execute<IPointerClickHandler>(
                        scan.gameObject, pointer, ExecuteEvents.pointerClickHandler));
                    Assert.Greater(hud.LastPingCount, 0, spec.MapId.ToString());
                    Assert.IsFalse(hud.IsScanButtonInteractable, spec.MapId.ToString());
                    StringAssert.Contains("冷却中", hud.ButtonLabelText);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        private static void AssertReconTextFits(Text[] labels)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var label in labels)
            {
                if (string.IsNullOrEmpty(label.text))
                    continue;
                Assert.Greater(label.rectTransform.rect.width, 0f, label.name);
                Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f,
                    label.preferredHeight, label.name + ": " + label.text);
            }
        }

        [Test]
        public void AllFourRegions_ReconHudWaitsForExactCooldownBoundary()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            var host = new GameObject("FourRegionReconExactCooldown");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ctrl.Initialize(
                    overrideMap: specs[0].MapId,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var hud = ctrl.ReconPulseHud;
                Assert.IsNotNull(hud);
                for (int i = 0; i < specs.Count; i++)
                {
                    if (i > 0)
                        Assert.IsTrue(ctrl.Bootstrapper.Driver.SwitchMap(specs[i].MapId));
                    float start = i * 8f;
                    Assert.IsTrue(hud.TryClickPulseScan(start));
                    Assert.Greater(hud.LastPingCount, 0);
                    float boundary = start + RpgMapFieldReconScannerService.DefaultCooldownSeconds;
                    float early = boundary - 0.000025f;
                    hud.UpdateCooldownDisplay(early);
                    Assert.IsFalse(hud.IsScanButtonInteractable);
                    Assert.AreEqual("冷却中 (1s)", hud.ButtonLabelText);
                    Assert.IsFalse(hud.TryClickPulseScan(early));
                    hud.UpdateCooldownDisplay(boundary);
                    Assert.IsTrue(hud.IsScanButtonInteractable);
                    Assert.IsTrue(hud.TryClickPulseScan(boundary));
                    Assert.IsFalse(hud.IsScanButtonInteractable);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AllFourRegions_ReconHotkeyInvalidatesOldRegionPingsWithoutResettingCooldown()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            var host = new GameObject("FourRegionPlayModeReconCooldown");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ctrl.Initialize(
                    overrideMap: specs[0].MapId,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var hud = ctrl.ReconPulseHud;
                Assert.IsNotNull(hud);
                Assert.IsTrue(hud.IsScanButtonInteractable);

                // Start the cooldown through the controller's actual R input path.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.25f);
                Assert.Greater(hud.LastPingCount, 0);
                Assert.IsFalse(hud.IsScanButtonInteractable);

                // Visit every other region, then return to the original region.
                // An early R press must neither retain old pings nor reset the timer.
                for (int i = 1; i <= specs.Count; i++)
                {
                    RpgWorldMapId nextMap = specs[i % specs.Count].MapId;
                    Assert.IsTrue(ctrl.Bootstrapper.Driver.SwitchMap(nextMap), nextMap.ToString());
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 1f);

                    Assert.AreEqual(nextMap, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(0, hud.LastPingCount, nextMap.ToString());
                    Assert.IsEmpty(hud.PingsText, nextMap.ToString());
                    StringAssert.Contains("重新勘测", hud.BannerText, nextMap.ToString());
                    Assert.IsFalse(hud.IsScanButtonInteractable, nextMap.ToString());
                    Assert.AreEqual("冷却中 (3s)", hud.ButtonLabelText, nextMap.ToString());

                    // Let the original cooldown expire, without a second clock or
                    // direct HUD mutation. The next R press scans the new region.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(),
                        RpgMapFieldReconScannerService.DefaultCooldownSeconds - 1f + 0.125f);
                    Assert.IsTrue(hud.IsScanButtonInteractable, nextMap.ToString());
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { ReconPulsePressed = true }, 0.125f);
                    Assert.Greater(hud.LastPingCount, 0, nextMap.ToString());
                    Assert.IsFalse(hud.IsScanButtonInteractable, nextMap.ToString());
                    Assert.IsFalse(string.IsNullOrEmpty(hud.PingsText), nextMap.ToString());
                }

                ctrl.Shutdown();
                Assert.AreEqual(0, host.transform.childCount);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }
    }
}
