using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldRumorAndLoreHudPanelTests
    {
        [Test]
        public void ChangingLanguageUpdatesNavigationWithoutReplacingRowsOrChangingTab()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("Rumor navigation locale regression");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(RpgMapRumorLoreTab.StorySpots), Is.True);
                var modal = root.transform.Find("MapFieldRumorAndLoreHudPanel/RumorLoreModalBox");
                Transform rows = modal.Find("RumorLoreRows");
                Assert.That(rows.childCount, Is.GreaterThan(0));
                Transform displayedFirst = rows.GetChild(0);
                Text rumors = modal.Find("Tab_FieldRumors").GetComponentInChildren<Text>(true);
                Text lore = modal.Find("Tab_StorySpots").GetComponentInChildren<Text>(true);
                Assert.That(lore.text, Is.EqualTo("风物轶事志"));
                Assert.That(panel.ProgressText, Does.StartWith("传闻 "));
                var canvas = modal.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-lore-navigation-short-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapRumorLoreTab.StorySpots));
                Assert.That(rows.GetChild(0), Is.SameAs(displayedFirst));
                Assert.That(rumors.text, Is.EqualTo("Field rumors"));
                Assert.That(lore.text, Is.EqualTo("Local lore"));
                var spec = boot.Driver.Facade.Session.Host.Layout.Spec;
                Assert.That(panel.HeaderText, Is.EqualTo(spec.DisplayNameEn + " · Field Rumors & Local Lore"));
                Assert.That(panel.ProgressText, Does.StartWith("Rumors "));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-lore-navigation-short-en", 320, 568);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(panel.HeaderText, Is.EqualTo(spec.DisplayNameZh + " · 野外见闻与风物志"));
                Assert.That(rows.GetChild(0), Is.SameAs(displayedFirst));

                Assert.That(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor), Is.True);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(rows.GetChild(0), Is.SameAs(displayedFirst));
                Assert.That(panel.HeaderText, Is.EqualTo(spec.DisplayNameEn + " · Field Rumors & Local Lore"),
                    "A language refresh cannot relabel old rows as belonging to the new map.");
                panel.Refresh();
                var destination = boot.Driver.Facade.Session.Host.Layout.Spec;
                Assert.That(panel.HeaderText, Is.EqualTo(destination.DisplayNameEn + " · Field Rumors & Local Lore"));
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapRumorLoreTab.StorySpots));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangingLanguageUpdatesTrackAndNoLeadWithoutChangingTheLiveRumorTargets()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("Rumor row action locale regression");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot);
                var facade = boot.Driver.Facade;
                var npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell);
                var heard = npcs[0];
                var unheard = npcs[1];
                var tracker = facade.Session.Host.Tracker;
                Assert.That(facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                    new Vector2(heard.Tile.x + 0.5f, heard.Tile.y + 0.5f), 4f,
                    out _, out _, out _), Is.True);
                Assert.That(panel.Show(RpgMapRumorLoreTab.FieldRumors), Is.True);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                var rows = canvas.transform.Find("RumorLoreModalBox/RumorLoreRows");
                Button Find(string id) => rows.Find("RumorRow_" + id + "/TrackButton").GetComponent<Button>();
                var track = Find(heard.Id);
                var disabled = Find(unheard.Id);
                Assert.That(RpgWorldLandmarkCatalog.TryGetMarker(
                    RpgWorldMapId.EchoWell, heard.RumorTargetMarkerId, out var target), Is.True);
                Assert.That(target.TitleEn, Is.Not.Empty.And.Not.EqualTo(target.TitleZh));
                var title = rows.Find("RumorRow_" + heard.Id + "/Title").GetComponent<Text>();
                var detail = rows.Find("RumorRow_" + heard.Id + "/Detail").GetComponent<Text>();
                var trackCaption = track.GetComponentInChildren<Text>(true);
                var disabledCaption = disabled.GetComponentInChildren<Text>(true);
                Assert.That(trackCaption.text, Is.EqualTo("追踪地标"));
                Assert.That(disabledCaption.text, Is.EqualTo("未获取"));
                StringAssert.Contains(heard.DisplayNameZh, title.text);
                StringAssert.Contains(target.TitleZh, detail.text);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-track-actions-320x568-zh", 320, 568);

                string trackedBefore = tracker.TrackedMarkerId;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Find(heard.Id), Is.SameAs(track));
                Assert.That(Find(unheard.Id), Is.SameAs(disabled));
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapRumorLoreTab.FieldRumors));
                Assert.That(panel.HeardRumorCount, Is.EqualTo(1));
                Assert.That(trackCaption.text, Is.EqualTo("Track landmark"));
                Assert.That(disabledCaption.text, Is.EqualTo("No lead"));
                StringAssert.Contains(heard.DisplayNameEn, title.text);
                StringAssert.DoesNotContain(heard.DisplayNameZh, title.text);
                StringAssert.Contains(target.TitleEn, detail.text);
                Assert.That(track.IsInteractable(), Is.True);
                Assert.That(disabled.IsInteractable(), Is.False);
                Assert.That(tracker.TrackedMarkerId, Is.EqualTo(trackedBefore));
                disabled.onClick.Invoke();
                Assert.That(tracker.TrackedMarkerId, Is.EqualTo(trackedBefore));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-track-actions-320x568-en", 320, 568);

                track.onClick.Invoke();
                Assert.That(tracker.TrackedMarkerId, Is.EqualTo(heard.RumorTargetMarkerId));
                StringAssert.Contains(target.TitleEn, panel.StatusText);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-target-tracked-320x568-en", 320, 568);

                var trackedRowButton = Find(heard.Id);
                var trackedDetail = rows.Find("RumorRow_" + heard.Id + "/Detail").GetComponent<Text>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(Find(heard.Id), Is.SameAs(trackedRowButton));
                Assert.That(tracker.TrackedMarkerId, Is.EqualTo(heard.RumorTargetMarkerId));
                StringAssert.Contains(target.TitleZh, trackedDetail.text);
                StringAssert.Contains(target.TitleZh, panel.StatusText);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-target-tracked-320x568-zh", 320, 568);
                Assert.That(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots), Is.True);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapRumorLoreTab.StorySpots));
                Assert.That(tracker.TrackedMarkerId, Is.EqualTo(heard.RumorTargetMarkerId));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AllFourRegions_RumorAndLoreUseBundledChineseFontForDiscoveredAndUnknownEntries()
        {
            Font font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("RumorLoreChinese_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                    {
                        var world = boot.Driver.Facade.ActivityDirector.LivingWorld;
                        var npc = RpgMapLivingWorldCatalog.GetFieldNpcs(spec.MapId)[0];
                        var spot = RpgMapLivingWorldCatalog.GetStorySpots(spec.MapId)[0];
                        Assert.IsTrue(world.TryTalkToNearbyNpc(new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f),
                            4f, out _, out _, out _));
                        Assert.IsTrue(world.TryInspectNearbyStorySpot(new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f),
                            4f, out _, out _));

                        var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                        foreach (var tab in new[] { RpgMapRumorLoreTab.FieldRumors, RpgMapRumorLoreTab.StorySpots })
                        {
                            Assert.IsTrue(panel.Show(tab));
                            Canvas.ForceUpdateCanvases();
                            bool hasDiscoveredEntry = false;
                            bool hasUnknownEntry = false;
                            foreach (Text label in canvas.GetComponentsInChildren<Text>())
                            {
                                if (string.IsNullOrEmpty(label.text))
                                    continue;
                                Assert.AreSame(font, label.font, spec.MapId + ":" + label.name);
                                Assert.IsFalse(label.raycastTarget, spec.MapId + ":" + label.name);
                                Assert.IsTrue(label.resizeTextForBestFit, spec.MapId + ":" + label.name);
                                bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                                hasDiscoveredEntry |= label.text.StartsWith(zh ? "已打听" : "Heard") || label.text.StartsWith(zh ? "已勘察" : "Surveyed");
                                hasUnknownEntry |= label.text.StartsWith(zh ? "未打听" : "Not heard") || label.text.StartsWith(zh ? "未勘察" : "Not surveyed");
                            }
                            Assert.IsTrue(hasDiscoveredEntry && hasUnknownEntry, spec.MapId + ":" + tab);
                            RpgFrameCapture.CaptureStoryCanvas(canvas, "map-rumor-lore-" + spec.MapId + "-" + tab + "-zh");
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void RumorAndLoreHudPanel_UsesReadableLandscapeAndPortraitHierarchy()
        {
            var root = new GameObject("RumorLoreResponsiveLayoutRoot");
            var cameraObject = new GameObject("RumorLore portrait evidence camera", typeof(Camera));
            var portrait = RenderTexture.GetTemporary(320, 800, 24);
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var modal = (RectTransform)canvas.transform.Find("RumorLoreModalBox");
                    var rows = (RectTransform)modal.Find("RumorLoreRows");
                    var firstNpc = RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell)[0];
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(960f, 540f),
                        canvas.GetComponent<CanvasScaler>().referenceResolution);
                    Assert.AreEqual(new Vector2(900f, 500f), modal.sizeDelta);
                    var landscapeRow = (RectTransform)rows.Find("RumorRow_" + firstNpc.Id);
                    var landscapeTitle = landscapeRow.Find("Title").GetComponent<Text>();
                    var landscapeDetail = landscapeRow.Find("Detail").GetComponent<Text>();
                    var landscapeButton = landscapeRow.Find("TrackButton").GetComponent<Button>();
                    var landscapeButtonLabel = landscapeButton.GetComponentInChildren<Text>(true);
                    Assert.AreEqual(46f, landscapeRow.rect.height);
                    Assert.AreEqual(18, landscapeTitle.fontSize);
                    Assert.AreEqual(14, landscapeDetail.fontSize);
                    Assert.AreEqual(16, landscapeButtonLabel.fontSize);
                    Assert.GreaterOrEqual(rows.rect.height, 6f * 46f + 5f * 4f);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(900f, 2160f), modal.sizeDelta);
                    var portraitRow = (RectTransform)rows.Find("RumorRow_" + firstNpc.Id);
                    var portraitTitle = portraitRow.Find("Title").GetComponent<Text>();
                    var portraitDetail = portraitRow.Find("Detail").GetComponent<Text>();
                    var portraitButton = portraitRow.Find("TrackButton").GetComponent<Button>();
                    var portraitButtonLabel = portraitButton.GetComponentInChildren<Text>(true);
                    Assert.AreEqual(180f, portraitRow.rect.height);
                    Assert.AreEqual(66, modal.Find("HeaderLabel").GetComponent<Text>().fontSize);
                    Assert.AreEqual(48, modal.Find("ProgressLabel").GetComponent<Text>().fontSize);
                    Assert.AreEqual(54, portraitTitle.fontSize);
                    Assert.AreEqual(36, portraitDetail.fontSize);
                    Assert.AreEqual(42, portraitButtonLabel.fontSize);
                    Assert.IsFalse(portraitTitle.raycastTarget);
                    Assert.IsFalse(portraitDetail.raycastTarget);
                    Assert.IsTrue(portraitTitle.resizeTextForBestFit);
                    Assert.IsTrue(portraitDetail.resizeTextForBestFit);
                    Assert.GreaterOrEqual(rows.rect.height, 6f * 180f + 5f * 18f);

                    Camera camera = cameraObject.GetComponent<Camera>();
                    camera.enabled = false;
                    camera.targetTexture = portrait;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    Canvas.ForceUpdateCanvases();
                    SaveRumorPortrait(camera, portrait, modal, "map-rumor-lore-EchoWell-FieldRumors-portrait-zh.png");

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Canvas.ForceUpdateCanvases();
                    SaveRumorPortrait(camera, portrait, modal, "map-rumor-lore-EchoWell-StorySpots-portrait-zh.png");
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(portrait);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(root);
            }
        }

        private static void SaveRumorPortrait(
            Camera camera,
            RenderTexture target,
            RectTransform modal,
            string fileName)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            Canvas.ForceUpdateCanvases();
            var previous = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.Render();
                var corners = new Vector3[4];
                modal.GetWorldCorners(corners);
                var lower = camera.WorldToViewportPoint(corners[0]);
                var upper = camera.WorldToViewportPoint(corners[2]);
                Assert.That(lower.x, Is.GreaterThanOrEqualTo(0f));
                Assert.That(upper.x, Is.LessThanOrEqualTo(1f));
                Assert.That(lower.y, Is.GreaterThanOrEqualTo(0f));
                Assert.That(upper.y, Is.LessThanOrEqualTo(1f));

                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                pixels.Apply();
                Color center = pixels.GetPixel(160, 400);
                Assert.That(center.r + center.g + center.b, Is.GreaterThan(0.05f),
                    "Portrait evidence must contain the live rumor/lore panel, not a black render target.");
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, fileName), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(pixels);
            }
        }

        [Test]
        public void RumorAndLoreHudPanel_DisabledCanvasRejectsTrackingTabAndFilterUntilRestored()
        {
            var root = new GameObject("RumorDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var tracker = facade.Session.Host.Tracker;
                    var npc = RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell)[0];
                    Assert.IsTrue(facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                        new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f), 4f,
                        out _, out _, out _));
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("RumorLoreModalBox");
                    var track = modal.Find("RumorLoreRows/RumorRow_" + npc.Id + "/TrackButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    var lore = modal.Find("Tab_StorySpots").GetComponent<UnityEngine.UI.Button>();
                    string marker = tracker.TrackedMarkerId;
                    string status = panel.StatusText;
                    string header = panel.HeaderText;
                    string nearest = panel.NearestUndiscoveredId;
                    float distance = panel.NearestUndiscoveredDistanceTiles;
                    Assert.AreEqual(1, panel.HeardRumorCount);
                    Assert.AreEqual(6, panel.DisplayedRowCount);

                    canvas.enabled = false;
                    Assert.IsTrue(track.IsInteractable());
                    track.onClick.Invoke();
                    lore.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    Assert.IsFalse(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Assert.IsFalse(panel.TrySetUndiscoveredOnly(true));
                    Assert.AreEqual(marker, tracker.TrackedMarkerId);
                    Assert.AreEqual(status, panel.StatusText);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(nearest, panel.NearestUndiscoveredId);
                    Assert.AreEqual(distance, panel.NearestUndiscoveredDistanceTiles);
                    Assert.AreEqual(RpgMapRumorLoreTab.FieldRumors, panel.ActiveTab);
                    Assert.IsFalse(panel.UndiscoveredOnly);
                    Assert.AreEqual(6, panel.DisplayedRowCount);

                    canvas.enabled = true;
                    track.onClick.Invoke();
                    Assert.AreEqual(npc.RumorTargetMarkerId, tracker.TrackedMarkerId);
                    StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "罗盘追踪" : "on the compass", panel.StatusText);
                    Assert.IsTrue(panel.TrySetUndiscoveredOnly(true));
                    Assert.AreEqual(5, panel.DisplayedRowCount);
                    lore.onClick.Invoke();
                    Assert.AreEqual(RpgMapRumorLoreTab.StorySpots, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.FieldRumors));
                    Assert.AreEqual(5, panel.DisplayedRowCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RumorAndLoreHudPanel_RejectsUnheardHiddenDisabledRetiredAndDisposedActions()
        {
            var root = new GameObject("RumorActionLifetimeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var tracker = facade.Session.Host.Tracker;
                    var npc = RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell)[0];
                    UnityEngine.UI.Button FindButton(string path) => root.transform
                        .Find("MapFieldRumorAndLoreHudPanel/RumorLoreModalBox/" + path)
                        .GetComponent<UnityEngine.UI.Button>();
                    UnityEngine.UI.Button TrackButton() => FindButton(
                        "RumorLoreRows/RumorRow_" + npc.Id + "/TrackButton");
                    var loreTab = FindButton("Tab_StorySpots").onClick;
                    string initialMarker = tracker.TrackedMarkerId;
                    string initialStatus = panel.StatusText;
                    loreTab.Invoke();
                    TrackButton().onClick.Invoke();
                    Assert.IsFalse(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Assert.IsFalse(panel.TrySetUndiscoveredOnly(true));
                    Assert.AreEqual(RpgMapRumorLoreTab.FieldRumors, panel.ActiveTab);
                    Assert.IsTrue(panel.Show());
                    TrackButton().onClick.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    Assert.AreEqual(initialMarker, tracker.TrackedMarkerId);
                    Assert.AreEqual(initialStatus, panel.StatusText);

                    Assert.IsTrue(facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                        new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f), 4f,
                        out _, out _, out _));
                    panel.Refresh();
                    initialMarker = tracker.TrackedMarkerId;
                    initialStatus = panel.StatusText;
                    void AssertTrackingUnchanged()
                    {
                        Assert.AreEqual(initialMarker, tracker.TrackedMarkerId);
                        Assert.AreEqual(initialStatus, panel.StatusText);
                    }

                    var retired = TrackButton().onClick;
                    Assert.IsTrue(panel.Hide());
                    retired.Invoke();
                    loreTab.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    Assert.AreEqual(RpgMapRumorLoreTab.FieldRumors, panel.ActiveTab);
                    AssertTrackingUnchanged();

                    Assert.IsTrue(panel.Show());
                    retired.Invoke();
                    var current = TrackButton();
                    current.interactable = false;
                    current.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    AssertTrackingUnchanged();

                    panel.Refresh();
                    var beforeTabSwitch = TrackButton().onClick;
                    Assert.IsFalse(panel.TrySelectTab((RpgMapRumorLoreTab)255));
                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    beforeTabSwitch.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    AssertTrackingUnchanged();

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.FieldRumors));
                    beforeTabSwitch.Invoke();
                    AssertTrackingUnchanged();
                    Assert.IsTrue(panel.TryClickTrackRumorTarget(npc.Id));
                    Assert.AreEqual(npc.RumorTargetMarkerId, tracker.TrackedMarkerId);
                    Assert.IsTrue(panel.StatusText.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "罗盘追踪" : "on the compass"));

                    var disposedTrack = TrackButton().onClick;
                    panel.Dispose();
                    loreTab.Invoke();
                    disposedTrack.Invoke();
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(npc.Id));
                    Assert.IsFalse(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Assert.IsFalse(panel.TrySetUndiscoveredOnly(true));
                    Assert.AreEqual(RpgMapRumorLoreTab.FieldRumors, panel.ActiveTab);
                    Assert.AreEqual(npc.RumorTargetMarkerId, tracker.TrackedMarkerId);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RumorAndLoreHudPanel_TracksHeardRumorSwitchesToLoreTabAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapFieldRumorAndLoreHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectTab(RpgMapRumorLoreTab.StorySpots);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(RpgMapRumorLoreTab.FieldRumors, panel.ActiveTab);
                    Assert.IsFalse(panel.UndiscoveredOnly);
                    Assert.AreEqual(6, panel.DisplayedRowCount);
                    Assert.AreEqual(0, panel.HeardRumorCount);
                    Assert.AreEqual(6, panel.TotalRumorCount);
                    Assert.AreEqual(0, panel.InspectedStorySpotCount);
                    Assert.AreEqual(4, panel.TotalStorySpotCount);
                    Assert.AreEqual(6, panel.LastProgressSummary.TotalRumorCount);
                    Assert.AreEqual(4, panel.LastProgressSummary.TotalStorySpotCount);
                    StringAssert.Contains("【风土与传闻】", panel.ProgressSummaryText);
                    Assert.IsNotEmpty(panel.NearestUndiscoveredId);
                    Assert.GreaterOrEqual(panel.NearestUndiscoveredDistanceTiles, 0f);
                    Assert.IsFalse(string.IsNullOrEmpty(panel.NearestUndiscoveredLabelZh));

                    IReadOnlyList<RpgFieldNpcDef> npcs =
                        RpgMapLivingWorldCatalog.GetFieldNpcs(RpgWorldMapId.EchoWell);
                    RpgFieldNpcDef firstNpc = npcs[0];

                    // Unheard rumor cannot be tracked yet.
                    Assert.IsFalse(panel.TryClickTrackRumorTarget(firstNpc.Id));

                    // Talk to the first NPC via LivingWorldService to unlock rumor, then track from UI.
                    Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryTalkToNearbyNpc(
                        new Vector2(firstNpc.Tile.x + 0.5f, firstNpc.Tile.y + 0.5f),
                        4f,
                        out _,
                        out _,
                        out _));

                    panel.Refresh();
                    Assert.AreEqual(1, panel.HeardRumorCount);
                    Assert.AreEqual(1, panel.LastProgressSummary.HeardRumorCount);
                    Assert.AreEqual(5, panel.LastProgressSummary.RemainingRumorCount);
                    Assert.IsTrue(panel.ProgressText.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese
                        ? "传闻 1/6" : "Rumors 1/6"));
                    Assert.IsTrue(panel.TryClickTrackRumorTarget(firstNpc.Id));
                    Assert.AreEqual(firstNpc.RumorTargetMarkerId, boot.Driver.Facade.Session.Host.Tracker.TrackedMarkerId);
                    Assert.IsTrue(panel.StatusText.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "罗盘追踪" : "on the compass"));

                    // UndiscoveredOnly hides the heard rumor (6 -> 5 rows) and respects CanvasGroup locks.
                    Assert.IsTrue(panel.TrySetUndiscoveredOnly(true));
                    Assert.IsTrue(panel.UndiscoveredOnly);
                    Assert.AreEqual(5, panel.DisplayedRowCount);

                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySetUndiscoveredOnly(false));
                    Assert.IsTrue(panel.UndiscoveredOnly);
                    group.interactable = true;

                    Assert.IsTrue(panel.TrySetUndiscoveredOnly(false));
                    Assert.AreEqual(6, panel.DisplayedRowCount);

                    // Switch to StorySpots tab (4 spots per map) and verify nearest uninspected spot updates.
                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Assert.AreEqual(RpgMapRumorLoreTab.StorySpots, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    string nearestSpotId = panel.NearestUndiscoveredId;
                    Assert.IsNotEmpty(nearestSpotId);
                    Assert.IsFalse(string.IsNullOrEmpty(panel.NearestUndiscoveredLabelZh));

                    IReadOnlyList<RpgStorySpotDef> spots =
                        RpgMapLivingWorldCatalog.GetStorySpots(RpgWorldMapId.EchoWell);
                    RpgStorySpotDef targetSpot = spots[0];
                    for (int i = 0; i < spots.Count; i++)
                    {
                        if (spots[i].Id == nearestSpotId)
                        {
                            targetSpot = spots[i];
                            break;
                        }
                    }

                    Assert.IsTrue(boot.Driver.Facade.ActivityDirector.LivingWorld.TryInspectNearbyStorySpot(
                        new Vector2(targetSpot.Tile.x + 0.5f, targetSpot.Tile.y + 0.5f),
                        4f,
                        out _,
                        out _));
                    panel.Refresh();
                    Assert.AreEqual(1, panel.InspectedStorySpotCount);
                    Assert.AreEqual(1, panel.LastProgressSummary.InspectedStorySpotCount);
                    Assert.AreEqual(3, panel.LastProgressSummary.RemainingStorySpotCount);
                    Assert.AreNotEqual(nearestSpotId, panel.NearestUndiscoveredId);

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
    }
}
