using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapReconPulseHudBarTests
    {
        private string _originalLanguage;

        [SetUp]
        public void UseChineseForOriginalCopyAssertions()
        {
            _originalLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
        }

        [TearDown]
        public void RestoreOriginalLanguage()
        {
            RpgUiLocalization.SetLanguage(_originalLanguage);
        }

        [Test]
        public void ReconPulseHudBar_LiveLanguageSwitchPreservesFilteredResultsAndCooldown()
        {
            var root = new GameObject("ReconLiveLanguageRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.AreEqual("Recon ready", bar.ButtonLabelText);
                    Assert.AreEqual("Scan for supplies, shortcuts and rumors", bar.BannerText);
                    var button = root.transform.Find("MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    var image = button.GetComponent<UnityEngine.UI.Image>();
                    bar.UpdateCooldownDisplay(10f);
                    var readyColor = image.color;

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    bar.UpdateCooldownDisplay(10f);
                    Assert.AreEqual("野外勘测 [就绪]", bar.ButtonLabelText);
                    Assert.AreEqual("扫描附近补给、捷径与传闻", bar.BannerText);
                    Assert.AreEqual(readyColor, image.color);
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);

                    var kind = RpgMapReconPingKind.UnheardRumorNpc;
                    Assert.IsTrue(bar.TrySetFilterKind(kind));
                    Assert.IsTrue(bar.TryClickPulseScan(14f));
                    Assert.Greater(bar.LastPingCount, 0);
                    var ping = bar.LastPings[0];
                    Assert.AreEqual("sw_npc_01", ping.EntityId);
                    var zhPings = bar.PingsText;
                    StringAssert.Contains("守井老索工", zhPings);
                    var zhBanner = bar.BannerText;
                    int count = bar.LastPingCount;
                    var coolingColor = image.color;
                    Assert.AreNotEqual(readyColor, coolingColor);

                    ApplyPortraitLayout(bar);
                    var canvas = root.GetComponentInChildren<Canvas>();
                    CaptureFilteredPortrait(canvas, "map-recon-locale-filtered-320x800-echo-well-zh");

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    bar.UpdateCooldownDisplay(14f); // Same displayed second; still relocalize.
                    Assert.AreEqual("Wait (4s)", bar.ButtonLabelText);
                    StringAssert.Contains("] Found ", bar.BannerText);
                    StringAssert.Contains("Veteran Well Rigger", bar.PingsText);
                    StringAssert.DoesNotContain(ping.TitleZh, bar.PingsText);
                    StringAssert.Contains(" tiles)", bar.PingsText);
                    Assert.AreEqual(kind, bar.ActiveFilterKind);
                    Assert.AreEqual(count, bar.LastPingCount);
                    Assert.AreEqual(ping.EntityId, bar.LastPings[0].EntityId);
                    Assert.AreSame(button, root.transform.Find("MapReconPulseHudBar/ReconPulsePanel/PulseScanButton")
                        .GetComponent<UnityEngine.UI.Button>());
                    Assert.AreEqual(coolingColor, image.color);
                    CaptureFilteredPortrait(canvas, "map-recon-locale-filtered-320x800-echo-well-en");
                    Assert.IsFalse(bar.TryClickPulseScan(15f));
                    Assert.AreEqual("Wait (3s)", bar.ButtonLabelText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    bar.UpdateCooldownDisplay(15f);
                    Assert.AreEqual("冷却中 (3s)", bar.ButtonLabelText);
                    Assert.AreEqual(zhPings, bar.PingsText);
                    Assert.AreEqual(zhBanner, bar.BannerText);
                    bar.UpdateCooldownDisplay(18f);
                    Assert.IsTrue(bar.IsScanButtonInteractable);
                    Assert.AreEqual(readyColor, image.color);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconPulseHudBar_EnglishPortraitHeaderLeavesRoomForResultRows()
        {
            var root = new GameObject("ReconEnglishPortraitRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    ApplyPortraitLayout(bar);
                    var panel = (RectTransform)root.transform.Find("MapReconPulseHudBar/ReconPulsePanel");
                    Canvas.ForceUpdateCanvases();
                    AssertFitsPortrait(panel);
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);
                    AssertFitsPortrait(panel);
                    Assert.IsTrue(bar.TrySetFilterKind(bar.LastPings[0].Kind));
                    Assert.IsEmpty(bar.PingsText);
                    StringAssert.Contains("Scan again for nearby targets", bar.BannerText);
                    AssertFitsPortrait(panel);
                    Assert.IsFalse(bar.TryClickPulseScan(11f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconEnglishMineCampPortraitShowsLongestRumorNameWithAnotherResult()
        {
            const RpgWorldMapId map = RpgWorldMapId.MineCamp;
            const RpgMapReconPingKind kind = RpgMapReconPingKind.UnheardRumorNpc;
            var root = new GameObject("Mine Camp portrait rumor evidence");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: map,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot))
                {
                    // A plain walkable tile in the south-gate corridor; both
                    // authored targets are inside even the minimum weather radius.
                    var host = boot.Driver.Facade.Session.Host;
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(656, 280)), Is.True);
                    ApplyPortraitLayout(bar);
                    Assert.That(bar.TrySetFilterKind(kind), Is.True);
                    Assert.That(bar.TryClickPulseScan(10f), Is.True);
                    Assert.That(bar.LastPingCount, Is.EqualTo(2));
                    var canvas = root.GetComponentInChildren<Canvas>();
                    Assert.That(bar.PingsText, Does.Contain("South Gate Quarantine Attendant"));
                    Assert.That(bar.PingsText, Does.Contain("Night Patrol Worker"));
                    CaptureFilteredPortrait(canvas, "map-recon-mine-camp-long-rumor-320x800-en");

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    bar.UpdateCooldownDisplay(10f);
                    Assert.That(bar.ButtonLabelText, Is.EqualTo("冷却中 (4s)"));
                    Assert.That(bar.PingsText, Does.Contain("南门检疫杂役"));
                    Assert.That(bar.PingsText, Does.Contain("夜班巡道工"));
                    CaptureFilteredPortrait(canvas, "map-recon-mine-camp-long-rumor-320x800-zh");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ApplyPortraitLayout(RpgMapReconPulseHudBar bar)
        {
            var layout = typeof(RpgMapReconPulseHudBar).GetMethod("LayoutForBottomHud",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(layout);
            layout.Invoke(bar, new object[] { true });
        }

        private static void CaptureFilteredPortrait(Canvas canvas, string name)
        {
            const int width = 320, height = 800;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool scalerEnabled = scaler.enabled;
            var oldTarget = RenderTexture.active;
            var cameraObject = new GameObject("Recon portrait evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var panel = (RectTransform)canvas.transform.Find("ReconPulsePanel");
                AssertFitsPortrait(panel);
                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var position = camera.WorldToViewportPoint(corner);
                    Assert.That(position.x, Is.InRange(-.001f, 1.001f));
                    Assert.That(position.y, Is.InRange(-.001f, 1.001f));
                }

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                frame.Apply();
                int visible = 0;
                foreach (Color32 pixel in frame.GetPixels32())
                    if (pixel.r > 100 && pixel.g > 100 && pixel.b > 100)
                        visible++;
                Assert.Greater(visible, 40, "Recon labels must render, not only the panel background.");
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = scalerEnabled;
                camera.targetTexture = null;
                RenderTexture.active = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(cameraObject);
            }
        }

        private static void AssertFitsPortrait(RectTransform panel)
        {
            // World HUD reference width is 1280, so 320 px is a 1/4 scale.
            const float scale = 320f / 1280f;
            var button = (RectTransform)panel.Find("PulseScanButton");
            var banner = (RectTransform)panel.Find("BannerLabel");
            var pings = (RectTransform)panel.Find("PingsLabel");
            Assert.LessOrEqual(panel.rect.width * scale, 320f);
            Assert.Less(button.anchorMax.x, banner.anchorMin.x);
            Assert.Less(pings.offsetMax.y, banner.offsetMin.y);

            foreach (var label in panel.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                if (string.IsNullOrEmpty(label.text))
                    continue;
                Rect rect = label.rectTransform.rect;
                Assert.GreaterOrEqual(label.fontSize * scale, 11f, label.text);
                var settings = label.GetGenerationSettings(new Vector2(rect.width, 0f));
                float height = label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) /
                    label.pixelsPerUnit;
                Assert.GreaterOrEqual(rect.height + .01f, height, label.text);
            }
        }

        [Test]
        public void ReconPulseHudBar_CooldownLabelTicksAndReadyButtonStillTracksModalInput()
        {
            var root = new GameObject("ReconCooldownRenderRoot");
            try
            {
                bool worldInput = true;
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBar = new RpgMapReconPulseHudBar(root.transform, warmupBoot))
                {
                    warmupBar.TryClickPulseScan(1f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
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
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.IsNull(bar.ActiveFilterKind);
                    Assert.AreEqual("全部分类", bar.ActiveFilterLabelZh);
                    Assert.IsFalse(bar.TryPreviewNearestForActiveFilter(out _));

                    // Discover at least one live ping category in range around the EchoWell spawn.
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

        [Test]
        public void ReconPulseHudBarLiveLocale_TranslatesButtonBannerAndPingsImmediatelyWithoutUpdateCooldownDisplay()
        {
            var root = new GameObject("ReconImmediateLiveLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f);
                    try
                    {
                        var kind = RpgMapReconPingKind.UnheardRumorNpc;
                        Assert.IsTrue(bar.TrySetFilterKind(kind));
                        Assert.IsTrue(bar.TryClickPulseScan(10f));
                        Assert.Greater(bar.LastPingCount, 0);
                        ApplyPortraitLayout(bar);

                        string zhBanner = bar.BannerText;
                        string zhPings = bar.PingsText;
                        StringAssert.Contains("冷却中 (4s)", bar.ButtonLabelText);
                        StringAssert.Contains("守井老索工", zhPings);

                        // Switch to English without calling UpdateCooldownDisplay().
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("Wait (4s)", bar.ButtonLabelText);
                        StringAssert.Contains("] Found ", bar.BannerText);
                        StringAssert.Contains("Veteran Well Rigger", bar.PingsText);
                        Canvas.ForceUpdateCanvases();
                        AssertFitsPortrait(bar.PanelRect);

                        // Switch back to Chinese without calling UpdateCooldownDisplay().
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual("冷却中 (4s)", bar.ButtonLabelText);
                        Assert.AreEqual(zhBanner, bar.BannerText);
                        Assert.AreEqual(zhPings, bar.PingsText);
                        Canvas.ForceUpdateCanvases();
                        AssertFitsPortrait(bar.PanelRect);
                    }
                    finally
                    {
                        bar.Dispose();
                    }

                    // Disposed bar must stay unsubscribed from live locale switches without throwing.
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
