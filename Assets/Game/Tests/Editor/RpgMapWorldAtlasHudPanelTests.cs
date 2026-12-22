using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldAtlasHudPanelTests
    {
        private string _previousLanguage;

        [SetUp]
        public void PinChineseLocale()
        {
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
        }

        [TearDown]
        public void RestoreLocale()
        {
            RpgUiLocalization.SetLanguage(_previousLanguage);
        }

        [Test]
        public void WorldAtlasHudPanel_AllFourRegions_ReadableRowsFitAndDoNotMutateWorld()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("AtlasReadable_" + spec.MapId);
                try
                {
                    var manager = new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage());
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot, saveSlotManager: manager))
                    {
                        var facade = boot.Driver.Facade;
                        float minutes = facade.Atmosphere.TimeOfDayMinutes;
                        int day = facade.Atmosphere.DayCount;
                        Vector2 position = facade.Session.Host.PlayerPosition;
                        Assert.IsTrue(panel.Show());
                        var canvas = root.GetComponentInChildren<Canvas>();
                        var rows = canvas.transform.Find("AtlasModalBox/RegionRows").GetComponent<RectTransform>();
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(canvas.pixelPerfect);
                        Assert.AreEqual(new Vector2(960f, 540f),
                            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution);
                        Assert.AreEqual(4, panel.DisplayedRegionRowCount);
                        foreach (var entry in panel.LastAtlasSummary.Entries)
                        {
                            var row = rows.Find("RegionRow_" + entry.MapId);
                            var title = row.Find("Title").GetComponent<UnityEngine.UI.Text>();
                            var detail = row.Find("Detail").GetComponent<UnityEngine.UI.Text>();
                            Assert.AreEqual(entry.DisplayNameZh, title.text);
                            StringAssert.Contains(entry.Reputation.FactionNameZh, detail.text);
                            StringAssert.Contains(entry.Reputation.RankNameZh, detail.text);
                            StringAssert.Contains(entry.ClaimedBounties + "/" + entry.TotalBounties, detail.text);
                            Assert.AreEqual(FontStyle.Bold, title.fontStyle);
                            Assert.AreEqual(18, title.fontSize);
                            Assert.AreEqual(16, detail.fontSize);
                            Assert.Greater(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y);
                        }
                        var expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
                        Assert.IsNotNull(expectedFont);
                        foreach (var label in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
                        {
                            Assert.AreSame(expectedFont, label.font, label.name);
                            Assert.GreaterOrEqual(label.fontSize, 16, label.name);
                            Assert.IsFalse(label.raycastTarget, label.name);
                            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                        }
                        float previousBottom = 0f;
                        foreach (Transform child in rows)
                        {
                            if (!child.gameObject.activeInHierarchy)
                                continue;
                            var rect = child.GetComponent<RectTransform>();
                            Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                            previousBottom = rect.anchoredPosition.y - rect.rect.height;
                            Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                        }
                        var current = rows.Find("RegionRow_" + spec.MapId + "/TravelButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        Assert.IsFalse(current.IsInteractable());
                        StringAssert.Contains("当前所在", current.GetComponentInChildren<UnityEngine.UI.Text>().text);
                        panel.Refresh();
                        CaptureAtlasFrame(canvas, "map-atlas-readable-" + spec.MapId);
                        Assert.AreEqual(spec.MapId, facade.CurrentMapId);
                        Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                        Assert.AreEqual(day, facade.Atmosphere.DayCount);
                        Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                        Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void WorldAtlasHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("AtlasDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(), spec.MapId.ToString());
                        var canvas = root.transform.Find("MapAtlasHudPanel");
                        Assert.IsNotNull(canvas);
                        var rest = canvas.Find("AtlasModalBox/CampRestButton")
                            .GetComponent<UnityEngine.UI.Button>().onClick;
                        var summary = panel.LastAtlasSummary;
                        int rows = panel.DisplayedRegionRowCount;
                        string header = panel.HeaderText;
                        string status = panel.StatusBannerText;
                        string save = panel.LastCampSaveJson;

                        boot.Dispose();
                        rest.Invoke();
                        Assert.IsFalse(panel.TryClickCampRest());
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        rest.Invoke();
                        panel.Refresh();
                        Assert.IsFalse(panel.TryClickCampRest());
                        Assert.AreEqual(summary, panel.LastAtlasSummary);
                        Assert.AreEqual(rows, panel.DisplayedRegionRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusBannerText);
                        Assert.AreEqual(save, panel.LastCampSaveJson);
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
        public void WorldAtlasHudPanel_CapturesEncounterBlockedAndRecoveredFrames()
        {
            var root = new GameObject("WorldAtlasVisualEvidenceRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var host = boot.Driver.Facade.Session.Host;
                    RpgMapLandmarkMarker danger = default;
                    bool found = false;
                    foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            danger = marker;
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found);
                    Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                        danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                    panel.Refresh();
                    var canvas = root.GetComponentInChildren<Canvas>();
                    Assert.IsNotNull(canvas);
                    Assert.IsTrue(panel.StatusBannerText.Contains("遭遇战进行中"));
                    CaptureAtlasFrame(canvas, "map-atlas-encounter-blocked");

                    Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                    panel.Refresh();
                    Assert.IsFalse(panel.StatusBannerText.Contains("遭遇战进行中"));
                    CaptureAtlasFrame(canvas, "map-atlas-encounter-recovered");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }


        [Test]
        public void WorldAtlasHudPanel_PortraitNativeRowsFitAndLandscapeDrawsIdenticallyAfterResize()
        {
            var root = new GameObject("WorldAtlasPortraitEvidenceRoot");
            var cameraObject = new GameObject("Fixed landscape Atlas evidence camera", typeof(Camera));
            var landscapeCamera = cameraObject.GetComponent<Camera>();
            landscapeCamera.enabled = false;
            landscapeCamera.allowMSAA = false;
            landscapeCamera.allowHDR = false;
            var landscapeTarget = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1
            };
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot,
                    saveSlotManager: new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage())))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.GetComponentInChildren<Canvas>();
                    var rows = canvas.transform.Find("AtlasModalBox/RegionRows");
                    var facade = boot.Driver.Facade;
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    CaptureAtlasFrame(canvas, "map-atlas-landscape-cold-before-portrait",
                        fixedCamera: landscapeCamera, fixedTarget: landscapeTarget);
                    var coldGeometry = CaptureAtlasLayoutState(canvas);
                    CaptureAtlasFrame(canvas, "map-atlas-320x800-echo-well-before", 320, 800);
                    panel.LayoutForViewportAspect(320f / 800f);
                    CaptureAtlasFrame(canvas, "map-atlas-320x800-echo-well-after", 320, 800, true);
                    Assert.AreEqual(4, panel.DisplayedRegionRowCount);
                    foreach (var item in panel.LastAtlasSummary.Entries)
                    {
                        var row = rows.Find("RegionRow_" + item.MapId);
                        Assert.IsNotNull(row, item.MapId.ToString());
                        var action = row.Find("TravelButton").GetComponent<UnityEngine.UI.Button>();
                        var title = row.Find("Title").GetComponent<UnityEngine.UI.Text>();
                        var detail = row.Find("Detail").GetComponent<UnityEngine.UI.Text>();
                        Assert.AreEqual(item.DisplayNameZh, title.text);
                        StringAssert.Contains(item.Reputation.FactionNameZh, detail.text);
                        StringAssert.Contains(item.Reputation.RankNameZh, detail.text);
                        StringAssert.Contains("悬赏 ", detail.text);
                        Assert.AreEqual(54, title.fontSize);
                        Assert.AreEqual(36, detail.fontSize);
                        Assert.Greater(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y);
                        Assert.Less(title.rectTransform.anchorMax.x, action.GetComponent<RectTransform>().anchorMin.x);
                        Assert.Less(detail.rectTransform.anchorMax.x, action.GetComponent<RectTransform>().anchorMin.x);
                        string label = action.GetComponentInChildren<UnityEngine.UI.Text>().text;
                        if (item.MapId == RpgWorldMapId.EchoWell)
                        {
                            Assert.IsFalse(action.IsInteractable());
                            Assert.AreEqual("当前所在", label);
                        }
                        else if (item.MapId == RpgWorldMapId.RedSaltHarbor)
                        {
                            Assert.IsTrue(action.IsInteractable());
                            Assert.AreEqual("启程（120分）", label);
                        }
                        else
                        {
                            Assert.IsFalse(action.IsInteractable());
                            Assert.AreEqual("未直连", label);
                        }
                    }
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    panel.LayoutForViewportAspect(960f / 540f);
                    CollectionAssert.AreEqual(coldGeometry, CaptureAtlasLayoutState(canvas),
                        "The first real rotation must restore exact geometry, text, and control state.");

                    // The cold portrait draw above requests the second set of
                    // glyph sizes. Freeze the output conditions and compare a
                    // real warmed rotation, without admitting any pixel threshold.
                    var landscapeBefore = CaptureAtlasFrame(canvas, "map-atlas-landscape-before-portrait-roundtrip",
                        fixedCamera: landscapeCamera, fixedTarget: landscapeTarget);
                    CollectionAssert.AreEqual(landscapeBefore, CaptureAtlasFrame(canvas, null,
                        fixedCamera: landscapeCamera, fixedTarget: landscapeTarget),
                        "No-resize control: the capture itself must be repeatable.");
                    panel.LayoutForViewportAspect(320f / 800f);
                    CaptureAtlasFrame(canvas, null, 320, 800, true);
                    panel.LayoutForViewportAspect(960f / 540f);
                    CollectionAssert.AreEqual(coldGeometry, CaptureAtlasLayoutState(canvas),
                        "Landscape layout and contents must match after the measured rotation.");
                    var landscapeAfter = CaptureAtlasFrame(canvas, "map-atlas-landscape-after-portrait-roundtrip",
                        fixedCamera: landscapeCamera, fixedTarget: landscapeTarget);
                    CollectionAssert.AreEqual(landscapeBefore, landscapeAfter);
                    panel.LayoutForViewportAspect(320f / 800f);
                    rows.Find("RegionRow_RedSaltHarbor/TravelButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                    Assert.IsNotEmpty(panel.StatusBannerText);
                    CaptureAtlasFrame(canvas, "map-atlas-320x800-red-salt-arrival", 320, 800, true);
                }
            }
            finally
            {
                landscapeCamera.targetTexture = null;
                landscapeTarget.Release();
                UnityEngine.Object.DestroyImmediate(landscapeTarget);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WorldAtlasHudPanel_ComposesPortraitWithLiveWorldAndHudAndRestoresInput()
        {
            // The projected fixture also exercises the runtime UGUI raycaster registry.
            // Enter before allocating scene objects so OnEnable can register each canvas.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            Assert.IsTrue(Application.isPlaying);
            AssertComposedPortraitAndAtlasPointerRouting();
            yield return new ExitPlayMode();
        }

        private static void AssertComposedPortraitAndAtlasPointerRouting()
        {
            const int width = 320, height = 800;
            const float aspect = (float)width / height;
            var host = new GameObject("AtlasComposedWorldEvidence");
            var cameraObject = new GameObject("Atlas world evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var controller = host.AddComponent<RpgMapPlayModeController>();
            string previousLanguage = RpgUiLocalization.Language;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                camera.targetTexture = target;
                // Use the actual map resources, camera follow, controller, router
                // and all live HUDs rather than a detached Atlas canvas.
                controller.Initialize(overrideMap: RpgWorldMapId.EchoWell, followCamera: camera,
                    saveStorage: new RpgMapInMemorySaveSlotStorage());
                var atlas = controller.MenuRouter.AtlasPanel;
                var facade = controller.Bootstrapper.Driver.Facade;
                controller.LayoutBottomHudForViewportAspect(aspect);
                camera.Render(); // Overlay canvases do not draw into this texture.
                var world = ReadAtlasComposition(target, "map-atlas-composed-320x800-world-only");
                int visibleWorldPixels = 0;
                foreach (var pixel in world)
                    if (pixel.r > 24 || pixel.g > 24 || pixel.b > 24)
                        visibleWorldPixels++;
                Assert.Greater(visibleWorldPixels, 1000, "The actual map camera must render the world.");

                var closed = CaptureAtlasComposition(controller, camera, "map-atlas-composed-320x800-closed");
                var position = facade.Session.Host.PlayerPosition;
                controller.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.WorldAtlas,
                    Move = Vector2.right
                }, 0.25f);
                Assert.IsTrue(atlas.IsVisible);
                Assert.AreEqual(position, facade.Session.Host.PlayerPosition, "Opening Atlas must block movement.");
                controller.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.right }, 0.25f);
                Assert.AreEqual(position, facade.Session.Host.PlayerPosition, "Open Atlas must block movement.");
                atlas.LayoutForViewportAspect(aspect);
                controller.LayoutBottomHudForViewportAspect(aspect);
                var canvas = System.Array.Find(host.GetComponentsInChildren<Canvas>(),
                    child => child.name == "MapAtlasHudPanel");
                Assert.IsNotNull(canvas);
                var close = canvas.transform.Find("AtlasModalBox/AtlasCloseButton").GetComponent<Button>();
                var events = EventSystem.current ?? host.GetComponentInChildren<EventSystem>(true);
                Assert.IsNotNull(events);
                atlas.LayoutForViewportAspect(16f / 9f);
                Assert.IsFalse(close.gameObject.activeInHierarchy, "Wide Atlas keeps its original controls.");
                atlas.LayoutForViewportAspect(aspect);
                Assert.IsTrue(close.gameObject.activeInHierarchy);
                var closeLabel = close.GetComponentInChildren<Text>();
                var rest = canvas.transform.Find("AtlasModalBox/CampRestButton").GetComponent<Button>();
                var restLabel = rest.GetComponentInChildren<Text>();
                Transform regionRows = canvas.transform.Find("AtlasModalBox/RegionRows");
                Transform FindActiveRegionRow(string rowName)
                {
                    Transform match = null;
                    int activeCount = 0;
                    for (int i = 0; i < regionRows.childCount; i++)
                    {
                        Transform child = regionRows.GetChild(i);
                        if (child.gameObject.activeSelf && child.name == rowName)
                        {
                            match = child;
                            activeCount++;
                        }
                    }
                    Assert.AreEqual(1, activeCount, "Expected one active row named " + rowName);
                    return match;
                }
                Transform displayedRow = FindActiveRegionRow("RegionRow_EchoWell");
                Text hereTravelLabel = displayedRow.Find("TravelButton/Text").GetComponent<Text>();
                Text directTravelLabel = FindActiveRegionRow("RegionRow_RedSaltHarbor").Find("TravelButton/Text").GetComponent<Text>();
                Text noDirectTravelLabel = FindActiveRegionRow("RegionRow_MineCamp").Find("TravelButton/Text").GetComponent<Text>();
                events.SetSelectedGameObject(close.gameObject);
                string beforeSave = atlas.LastCampSaveJson;
                Assert.AreEqual("返回\n[Esc / B]", closeLabel.text);
                Assert.AreEqual("营地休整并存档", restLabel.text);
                Assert.AreEqual("当前所在", hereTravelLabel.text);
                Assert.AreEqual("启程（120分）", directTravelLabel.text);
                Assert.AreEqual("未直连", noDirectTravelLabel.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("BACK\n[Esc / B]", closeLabel.text, "An open atlas must relabel without refresh.");
                Assert.AreEqual("Rest at camp and save", restLabel.text);
                Assert.AreEqual("You are here", hereTravelLabel.text);
                Assert.AreEqual("Set out (120 min)", directTravelLabel.text);
                Assert.AreEqual("No direct route", noDirectTravelLabel.text);
                Assert.AreSame(displayedRow, FindActiveRegionRow("RegionRow_EchoWell"));
                Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
                Assert.AreEqual(beforeSave, atlas.LastCampSaveJson);
                Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                CaptureAtlasComposition(controller, camera, "map-atlas-composed-320x800-open-en");
                atlas.LayoutForViewportAspect(320f / 568f);
                CaptureAtlasFrame(canvas, "map-atlas-live-actions-320x568-en", 320, 568, verifyPortrait: true);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual("返回\n[Esc / B]", closeLabel.text);
                Assert.AreEqual("营地休整并存档", restLabel.text);
                Assert.AreEqual("当前所在", hereTravelLabel.text);
                Assert.AreEqual("启程（120分）", directTravelLabel.text);
                Assert.AreEqual("未直连", noDirectTravelLabel.text);
                Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
                CaptureAtlasFrame(canvas, "map-atlas-live-actions-320x568-zh", 320, 568, verifyPortrait: true);
                Assert.AreSame(displayedRow, FindActiveRegionRow("RegionRow_EchoWell"));
                Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
                atlas.LayoutForViewportAspect(aspect);

                var opened = CaptureAtlasComposition(controller, camera, "map-atlas-composed-320x800-open",
                    projectedCanvas =>
                    {
                        Assert.AreSame(canvas, projectedCanvas);
                        ClickCloseNearLowerRightEdge(projectedCanvas, camera, close, events);
                    });
                int changed = 0;
                for (int i = 0; i < opened.Length; i++)
                    if (!opened[i].Equals(closed[i]))
                        changed++;
                Assert.Greater(changed, 1000, "The composed frame must include the visible Atlas.");
                Assert.IsTrue(atlas.IsVisible, "Pointer input is deferred until the routed frame.");

                controller.ProcessInputFrame(new RpgMapInputFrame
                {
                    RequestedModalToggle = RpgMapModalKind.SaveSlots,
                    Move = Vector2.right,
                    InteractPressed = true,
                    ReconPulsePressed = true
                }, 0.25f);
                Assert.IsFalse(atlas.IsVisible);
                Assert.IsFalse(controller.MenuRouter.HasAnyModalOpen, "Closing must win over a competing modal toggle.");
                Assert.AreEqual(position, facade.Session.Host.PlayerPosition, "Pointer closing frame must not leak movement.");
                controller.LayoutBottomHudForViewportAspect(aspect);
                CaptureAtlasComposition(controller, camera, "map-atlas-composed-320x800-dismissed");
                Assert.IsTrue(controller.MenuRouter.OpenModal(RpgMapModalKind.WorldAtlas));
                controller.ProcessInputFrame(default, 0.25f);
                Assert.IsTrue(atlas.IsVisible, "A consumed pointer request must not survive a reopen.");
                controller.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.25f);
                Assert.IsFalse(atlas.IsVisible, "Existing keyboard/gamepad close remains supported.");
                Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                Assert.IsFalse(controller.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
            }
            finally
            {
                controller.Shutdown();
                RpgUiLocalization.SetLanguage(previousLanguage);
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ClickCloseNearLowerRightEdge(Canvas canvas, Camera camera, Button close,
            EventSystem events)
        {
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            Assert.IsNotNull(raycaster);
            var bounds = new Vector3[4];
            ((RectTransform)close.transform).GetWorldCorners(bounds);
            Vector3 bottomLeft = camera.WorldToScreenPoint(bounds[0]);
            Vector3 topRight = camera.WorldToScreenPoint(bounds[2]);
            Assert.GreaterOrEqual(topRight.x - bottomLeft.x, 44f);
            Assert.GreaterOrEqual(topRight.y - bottomLeft.y, 44f);
            var click = new PointerEventData(events)
            {
                button = PointerEventData.InputButton.Left,
                position = new Vector2(topRight.x - 3f, bottomLeft.y + 3f)
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            // Use the same global ordering as the pointer input module: active world HUD
            // raycasters must not intercept the modal even when their controls overlap it.
            var localHits = new System.Collections.Generic.List<RaycastResult>();
            raycaster.Raycast(click, localHits);
            Assert.IsNotEmpty(localHits, "The projected edge must hit the Atlas GraphicRaycaster before global dispatch.");
            events.RaycastAll(click, hits);
            Assert.IsNotEmpty(hits,
                $"Runtime EventSystem filtered all hits at {click.position} despite {localHits.Count} local Atlas hits; " +
                $"Atlas active={raycaster.isActiveAndEnabled}, canvas mode={canvas.renderMode}, " +
                $"event camera={raycaster.eventCamera?.name}, EventSystem active={events.isActiveAndEnabled}.");

            Assert.AreSame(raycaster, hits[0].module,
                "The composed Atlas must win global pointer ordering over other raycasters.");
            GameObject target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreSame(close.gameObject, target, "The first eligible edge hit must be the Atlas return button.");
            Assert.IsTrue(ExecuteEvents.Execute(target, click, ExecuteEvents.pointerClickHandler));
        }

        private static Color32[] CaptureAtlasComposition(RpgMapPlayModeController controller, Camera camera,
            string name, System.Action<Canvas> onProjectedAtlas = null)
        {
            // The headless editor does not provide a native player framebuffer.
            // Render the actual map camera and every active overlay together at
            // native target size, retaining their existing sorting order. This
            // is composed camera evidence, not a Linux Player screenshot.
            var canvases = new System.Collections.Generic.List<Canvas>(
                controller.GetComponentsInChildren<Canvas>());
            canvases.AddRange(controller.Bootstrapper.Driver.GetComponentsInChildren<Canvas>());
            var restore = new System.Collections.Generic.List<System.Action>();
            Canvas atlasCanvas = null;
            try
            {
                foreach (var canvas in canvases)
                {
                    if (!canvas.isActiveAndEnabled || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                        continue;
                    var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                    var oldMode = canvas.renderMode;
                    var oldCamera = canvas.worldCamera;
                    float oldPlane = canvas.planeDistance;
                    float oldScale = canvas.scaleFactor;
                    bool oldScaler = scaler != null && scaler.enabled;
                    restore.Add(() =>
                    {
                        canvas.renderMode = oldMode;
                        canvas.worldCamera = oldCamera;
                        canvas.planeDistance = oldPlane;
                        canvas.scaleFactor = oldScale;
                        if (scaler != null)
                            scaler.enabled = oldScaler;
                    });
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    if (scaler != null)
                    {
                        scaler.enabled = false;
                        canvas.scaleFactor = Mathf.Min(camera.targetTexture.width / scaler.referenceResolution.x,
                            camera.targetTexture.height / scaler.referenceResolution.y);
                    }
                    if (canvas.gameObject.name == "MapAtlasHudPanel")
                        atlasCanvas = canvas;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                if (controller.MenuRouter.AtlasPanel.IsVisible)
                {
                    Assert.IsNotNull(atlasCanvas);
                    AssertNativeAtlasLabelFit(atlasCanvas, camera);
                    foreach (var canvas in canvases)
                        if (canvas != atlasCanvas && canvas.isActiveAndEnabled &&
                            canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == camera)
                            Assert.Less(canvas.sortingOrder, atlasCanvas.sortingOrder,
                                "World HUD must not draw above the Atlas: " + canvas.name);
                }
                Color32[] rendered = ReadAtlasComposition(camera.targetTexture, name);
                if (onProjectedAtlas != null)
                {
                    Assert.IsNotNull(atlasCanvas);
                    onProjectedAtlas(atlasCanvas);
                }
                return rendered;
            }
            finally
            {
                for (int i = restore.Count - 1; i >= 0; i--)
                    restore[i]();
            }
        }

        private static Color32[] ReadAtlasComposition(RenderTexture target, string name)
        {
            var oldActive = RenderTexture.active;
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                frame.Apply();
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
                return frame.GetPixels32();
            }
            finally
            {
                RenderTexture.active = oldActive;
                UnityEngine.Object.DestroyImmediate(frame);
            }
        }

        private static void AssertNativeAtlasLabelFit(Canvas canvas, Camera camera)
        {
            const float tolerance = 0.001f;
            Rect Project(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                var min = camera.WorldToViewportPoint(corners[0]);
                var max = camera.WorldToViewportPoint(corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            var modal = (RectTransform)canvas.transform.Find("AtlasModalBox");
            var panel = Project(modal);
            Assert.That(panel.xMin, Is.GreaterThanOrEqualTo(-tolerance));
            Assert.That(panel.xMax, Is.LessThanOrEqualTo(1f + tolerance));
            Assert.That(panel.yMin, Is.GreaterThanOrEqualTo(-tolerance));
            Assert.That(panel.yMax, Is.LessThanOrEqualTo(1f + tolerance));

            var rest = Project((RectTransform)modal.Find("CampRestButton"));
            var header = Project((RectTransform)modal.Find("HeaderLabel"));
            var status = Project((RectTransform)modal.Find("StatusBannerLabel"));
            Assert.GreaterOrEqual(rest.width * camera.targetTexture.width, 44f);
            Assert.GreaterOrEqual(rest.height * camera.targetTexture.height, 44f);
            Assert.Less(rest.yMax, header.yMin);
            Assert.Greater(rest.yMin, status.yMax);
            var closeButton = (RectTransform)modal.Find("AtlasCloseButton");
            Assert.IsTrue(closeButton.gameObject.activeInHierarchy);
            var close = Project(closeButton);
            Assert.GreaterOrEqual(close.width * camera.targetTexture.width, 44f);
            Assert.GreaterOrEqual(close.height * camera.targetTexture.height, 44f);
            Assert.Less(rest.xMax, close.xMin);
            Assert.Less(close.yMax, header.yMin);
            Assert.Greater(close.yMin, status.yMax);
            foreach (Text label in new[] {
                modal.Find("CampRestButton/Text").GetComponent<Text>(),
                closeButton.Find("Text").GetComponent<Text>() })
            {
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, label.text);
            }

            var rows = modal.Find("RegionRows");
            float previousBottom = 1f;
            foreach (Transform row in rows)
            {
                if (!row.gameObject.activeInHierarchy)
                    continue;
                Rect rowPixels = Project((RectTransform)row);
                Assert.LessOrEqual(rowPixels.yMax, previousBottom + tolerance, row.name);
                previousBottom = rowPixels.yMin;
                Rect title = Project((RectTransform)row.Find("Title"));
                Rect detail = Project((RectTransform)row.Find("Detail"));
                Rect action = Project((RectTransform)row.Find("TravelButton"));
                Assert.Less(title.xMax, action.xMin, row.name);
                Assert.Less(detail.xMax, action.xMin, row.name);
                Assert.Less(detail.yMax, title.yMin, row.name);
                Assert.GreaterOrEqual(action.width * camera.targetTexture.width, 44, row.name);
                Assert.GreaterOrEqual(action.height * camera.targetTexture.height, 44, row.name);
            }
            foreach (var label in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                if (string.IsNullOrEmpty(label.text))
                    continue;
                Rect box = Project(label.rectTransform);
                Assert.GreaterOrEqual(box.xMin, panel.xMin - tolerance, label.text);
                Assert.LessOrEqual(box.xMax, panel.xMax + tolerance, label.text);
                Assert.GreaterOrEqual(box.yMin, panel.yMin - tolerance, label.text);
                Assert.LessOrEqual(box.yMax, panel.yMax + tolerance, label.text);
                Assert.That(label.fontSize * canvas.scaleFactor + tolerance, Is.GreaterThanOrEqualTo(12f), label.text);
                var actual = label.cachedTextGenerator;
                var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                using (var unclipped = new TextGenerator())
                {
                    Assert.IsTrue(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), label.text);
                    Assert.Greater(actual.characterCountVisible, 0, label.text);
                    Assert.AreEqual(unclipped.characterCountVisible, actual.characterCountVisible, label.text);
                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                }
            }
        }

        private static object[] CaptureAtlasLayoutState(Canvas canvas)
        {
            var state = new System.Collections.Generic.List<object>();
            foreach (RectTransform rect in canvas.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.gameObject == canvas.gameObject)
                    continue;
                state.Add(rect.name);
                state.Add(rect.gameObject.activeSelf);
                state.Add(rect.anchorMin);
                state.Add(rect.anchorMax);
                state.Add(rect.anchoredPosition);
                state.Add(rect.sizeDelta);
                state.Add(rect.localScale);
                var label = rect.GetComponent<UnityEngine.UI.Text>();
                if (label != null)
                {
                    state.Add(label.text);
                    state.Add(label.fontSize);
                    state.Add(label.color);
                }
                var button = rect.GetComponent<UnityEngine.UI.Button>();
                if (button != null)
                    state.Add(button.IsInteractable());
            }
            return state.ToArray();
        }

        private static byte[] CaptureAtlasFrame(Canvas canvas, string name, int width = 960, int height = 540,
            bool verifyPortrait = false, Camera fixedCamera = null, RenderTexture fixedTarget = null)
        {
            // Nonblank panels alone are insufficient: the old Latin font drew
            // the backgrounds and digits but omitted all Chinese labels.
            Font expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(expectedFont);
            foreach (UnityEngine.UI.Text label in canvas.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                Assert.AreSame(expectedFont, label.font, label.name);
                foreach (char glyph in label.text)
                {
                    if (glyph >= '\u4e00' && glyph <= '\u9fff')
                        Assert.IsTrue(label.font.HasCharacter(glyph), "Missing atlas glyph: " + glyph);
                }
            }

            // Use the same actual UGUI camera render approach as M04 readiness evidence.
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            bool originalScalerEnabled = scaler.enabled;
            float originalScaleFactor = canvas.scaleFactor;
            var cameraObject = fixedCamera == null
                ? new GameObject("Atlas UI evidence camera", typeof(Camera)) : null;
            Camera camera = fixedCamera != null ? fixedCamera : cameraObject.GetComponent<Camera>();
            RenderTexture target = fixedTarget != null ? fixedTarget : RenderTexture.GetTemporary(width, height, 24);
            bool setExplicitScale = fixedTarget != null || width != 960 || height != 540;
            RenderTexture previousActive = RenderTexture.active;
            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            float previousPlane = canvas.planeDistance;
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
                if (setExplicitScale)
                {
                    // Match the original overlay's Expand factor at the actual target pixel dimensions.
                    scaler.enabled = false;
                    canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                if (verifyPortrait)
                    AssertNativeAtlasLabelFit(canvas, camera);

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                frame.Apply();
                int visiblePixels = 0;
                foreach (Color32 pixel in frame.GetPixels32())
                    if (pixel.r > 24 || pixel.g > 24 || pixel.b > 24)
                        visiblePixels++;
                Assert.That(visiblePixels, Is.GreaterThan(16000), "Atlas capture cannot be blank.");

                byte[] png = frame.EncodeToPNG();
                if (name == null)
                    return png;
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                Assert.That(png.Length, Is.GreaterThan(2000));
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), png);
                // The GitHub-only reviewer can reconstruct the exact archived PNG from
                // bounded, indexed log lines without requiring a local Unity checkout.
                string encoded = System.Convert.ToBase64String(png);
                const int chunkSize = 3000;
                for (int offset = 0; offset < encoded.Length; offset += chunkSize)
                {
                    int count = System.Math.Min(chunkSize, encoded.Length - offset);
                    TestContext.Out.WriteLine("ATLAS_PNG " + name + " " + offset + "/" + encoded.Length +
                        " " + encoded.Substring(offset, count));
                }
                return png;
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                if (setExplicitScale)
                {
                    canvas.scaleFactor = originalScaleFactor;
                    scaler.enabled = originalScalerEnabled;
                }
                camera.targetTexture = null;
                RenderTexture.active = previousActive;
                if (fixedTarget == null)
                    RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
                if (cameraObject != null)
                    UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_SameRegionRestoreRequiresFreshTravelAndRestConfirmation()
        {
            for (int path = 0; path < 4; path++)
            {
                var root = new GameObject("AtlasRestoredView_" + path);
                try
                {
                    var manager = new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage());
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: RpgWorldMapId.EchoWell,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot, saveSlotManager: manager))
                    {
                        string snapshot = boot.ExportSaveJson();
                        Assert.IsNotEmpty(snapshot);
                        Assert.IsTrue(panel.Show());
                        var modal = root.transform.Find("MapAtlasHudPanel/AtlasModalBox");
                        var travel = modal.Find("RegionRows/RegionRow_RedSaltHarbor/TravelButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        var rest = modal.Find("CampRestButton").GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(travel.IsInteractable());
                        Assert.IsTrue(rest.IsInteractable());
                        Assert.IsTrue(boot.TryImportSaveJson(snapshot, out string error), error);
                        var facade = boot.Driver.Facade;
                        float minutes = facade.Atmosphere.TimeOfDayMinutes;
                        int day = facade.Atmosphere.DayCount;
                        Vector2 position = facade.Session.Host.PlayerPosition;
                        string saved = panel.LastCampSaveJson;
                        Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);

                        switch (path)
                        {
                            case 0: Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor)); break;
                            case 1: travel.onClick.Invoke(); break;
                            case 2: Assert.IsFalse(panel.TryClickCampRest()); break;
                            case 3: rest.onClick.Invoke(); break;
                        }

                        Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                        Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                        Assert.AreEqual(day, facade.Atmosphere.DayCount);
                        Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                        Assert.AreEqual(saved, panel.LastCampSaveJson);
                        Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                        StringAssert.Contains(path < 2 ? "重新确认启程" : "重新确认休整", panel.StatusBannerText);
                        Assert.AreEqual(4, panel.DisplayedRegionRowCount);

                        if (path < 2)
                        {
                            Assert.IsTrue(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                            Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                            StringAssert.Contains("已沿", panel.StatusBannerText);
                        }
                        else
                        {
                            Assert.IsTrue(panel.TryClickCampRest());
                            Assert.IsTrue(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                            StringAssert.Contains("已存档", panel.StatusBannerText);
                        }
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void WorldAtlasHudPanel_RejectsStaleOriginBeforeChargingTravelTime()
        {
            var root = new GameObject("AtlasStaleOriginRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    const string path = "MapAtlasHudPanel/AtlasModalBox/RegionRows/RegionRow_MineCamp/TravelButton";
                    UnityEngine.UI.Button ButtonAt() => root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(panel.Show());
                    Assert.That(ButtonAt().GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("180"));
                    var staleAction = ButtonAt().onClick;
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    var facade = boot.Driver.Facade;
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Vector2 position = facade.Session.Host.PlayerPosition;
                    staleAction.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                    Assert.That(panel.StatusBannerText, Does.Contain("重新确认启程"));
                    Assert.That(ButtonAt().GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("150"));

                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.WhitewaterCrossing));
                    minutes = facade.Atmosphere.TimeOfDayMinutes;
                    day = facade.Atmosphere.DayCount;
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, facade.CurrentMapId);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.That(ButtonAt().GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("180"));
                    Assert.IsTrue(panel.TryClickTravelTo(RpgWorldMapId.MineCamp));
                    Assert.AreEqual(RpgWorldMapId.MineCamp, boot.Driver.Facade.CurrentMapId);
                    Assert.That(panel.StatusBannerText, Does.Contain("已沿"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_StaleRouteToCurrentRegionCannotChargeTravelTime()
        {
            var root = new GameObject("AtlasAlreadyArrivedRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    const string path = "MapAtlasHudPanel/AtlasModalBox/RegionRows/RegionRow_MineCamp/TravelButton";
                    UnityEngine.UI.Button ButtonAt() =>
                        root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(panel.Show());
                    var staleAction = ButtonAt().onClick;
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.MineCamp));
                    var facade = boot.Driver.Facade;
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Vector2 position = facade.Session.Host.PlayerPosition;

                    staleAction.Invoke();
                    Assert.That(panel.StatusBannerText, Does.Contain("重新确认启程"));
                    Assert.IsFalse(ButtonAt().IsInteractable());
                    Assert.That(ButtonAt().GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Does.Contain("当前所在"));
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.MineCamp));
                    staleAction.Invoke();
                    Assert.AreEqual(RpgWorldMapId.MineCamp, facade.CurrentMapId);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_BlocksTravelAndCampRestDuringEncounterThenRecovers()
        {
            var root = new GameObject("WorldAtlasEncounterActionTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var facade = boot.Driver.Facade;
                    var host = facade.Session.Host;
                    const string travelPath = "MapAtlasHudPanel/AtlasModalBox/RegionRows/RegionRow_RedSaltHarbor/TravelButton";
                    const string restPath = "MapAtlasHudPanel/AtlasModalBox/CampRestButton";
                    var staleTravel = root.transform.Find(travelPath).GetComponent<UnityEngine.UI.Button>();
                    var rest = root.transform.Find(restPath).GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(staleTravel.interactable);
                    Assert.IsTrue(rest.interactable);

                    RpgMapLandmarkMarker danger = default;
                    bool found = false;
                    foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            danger = marker;
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found);
                    Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                        danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Vector2 pos = host.PlayerPosition;
                    string before = panel.LastCampSaveJson;

                    // Direct callbacks exercise stale rendered buttons as well.
                    staleTravel.onClick.Invoke();
                    rest.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsFalse(panel.TryClickCampRest());
                    Assert.IsFalse(root.transform.Find(travelPath).GetComponent<UnityEngine.UI.Button>().interactable);
                    Assert.IsFalse(rest.interactable);
                    string language = RpgUiLocalization.Language;
                    try
                    {
                        var battleTravelButton = root.transform.Find(travelPath).GetComponent<UnityEngine.UI.Button>();
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("In battle", rest.GetComponentInChildren<Text>().text);
                        Assert.AreEqual("In battle", battleTravelButton.GetComponentInChildren<Text>().text);
                        Assert.IsFalse(rest.interactable);
                        Assert.IsFalse(battleTravelButton.interactable);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual("战斗中", rest.GetComponentInChildren<Text>().text);
                        Assert.AreEqual("战斗中", battleTravelButton.GetComponentInChildren<Text>().text);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.IsFalse(panel.TryClickCampRest());
                        Assert.AreEqual("In battle", rest.GetComponentInChildren<Text>().text);
                        Assert.AreEqual("In battle",
                            root.transform.Find(travelPath).GetComponent<UnityEngine.UI.Button>()
                                .GetComponentInChildren<Text>().text);
                    }
                    finally
                    {
                        RpgUiLocalization.SetLanguage(language);
                    }
                    Assert.IsTrue(panel.StatusBannerText.Contains("遭遇战进行中"));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(pos, host.PlayerPosition);
                    Assert.AreEqual(danger.Id, host.Bridge.ActiveEncounterMarkerId);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.AreEqual(before, panel.LastCampSaveJson);

                    Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                    panel.Refresh();
                    Assert.IsFalse(panel.StatusBannerText.Contains("遭遇战进行中"));
                    Assert.IsTrue(rest.interactable);
                    Assert.IsTrue(panel.TryClickCampRest());
                    Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(panel.LastCampSaveJson, out _, out _));
                    Assert.IsTrue(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_DisabledCanvasRejectsTravelAndAutosaveUntilRestored()
        {
            var root = new GameObject("AtlasDisabledCanvasRoot");
            try
            {
                var manager = new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage());
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot, saveSlotManager: manager))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapAtlasHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("AtlasModalBox");
                    var travel = modal.Find("RegionRows/RegionRow_RedSaltHarbor/TravelButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    var rest = modal.Find("CampRestButton").GetComponent<UnityEngine.UI.Button>();
                    var facade = boot.Driver.Facade;
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Vector2 position = facade.Session.Host.PlayerPosition;
                    string header = panel.HeaderText;
                    string status = panel.StatusBannerText;
                    string saved = panel.LastCampSaveJson;
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);

                    canvas.enabled = false;
                    Assert.IsTrue(travel.IsInteractable());
                    Assert.IsTrue(rest.IsInteractable());
                    travel.onClick.Invoke();
                    rest.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsFalse(panel.TryClickCampRest());
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(position, facade.Session.Host.PlayerPosition);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(status, panel.StatusBannerText);
                    Assert.AreEqual(saved, panel.LastCampSaveJson);
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                    Assert.AreEqual(4, panel.DisplayedRegionRowCount);
                    Assert.IsTrue(panel.IsVisible);
                    Assert.IsTrue(panel.TryPreviewShortestRouteTo(RpgWorldMapId.RedSaltHarbor, out _));

                    canvas.enabled = true;
                    travel.onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                    Assert.That(panel.StatusBannerText, Does.Contain("已沿"));
                    Assert.IsTrue(panel.TryClickCampRest());
                    Assert.IsTrue(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                    Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(panel.LastCampSaveJson, out _, out _));
                    Assert.That(panel.StatusBannerText, Does.Contain("已存档"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_RejectsHiddenDisabledRetiredAndDisposedActions()
        {
            var root = new GameObject("WorldAtlasActionLifetimeRoot");
            try
            {
                var manager = new RpgMapSaveSlotManager(new RpgMapInMemorySaveSlotStorage());
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot, saveSlotManager: manager))
                {
                    const string travelPath = "MapAtlasHudPanel/AtlasModalBox/RegionRows/RegionRow_RedSaltHarbor/TravelButton";
                    const string restPath = "MapAtlasHudPanel/AtlasModalBox/CampRestButton";
                    UnityEngine.UI.Button ButtonAt(string path) => root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    var facade = boot.Driver.Facade;
                    float time = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;

                    Assert.IsFalse(panel.TryClickCampRest());
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    panel.Show();
                    var retiredTravel = ButtonAt(travelPath).onClick;
                    var rest = ButtonAt(restPath);
                    panel.Hide();
                    retiredTravel.Invoke();
                    rest.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickCampRest());
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.AreEqual(time, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);

                    panel.Show();
                    retiredTravel.Invoke();
                    var travel = ButtonAt(travelPath);
                    travel.interactable = false;
                    travel.onClick.Invoke();
                    rest.interactable = false;
                    rest.onClick.Invoke();
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);

                    panel.Refresh();
                    Assert.IsTrue(panel.TryClickCampRest());
                    Assert.IsTrue(manager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied);
                    Assert.IsTrue(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, facade.CurrentMapId);
                    var disposedRest = rest.onClick;
                    string saved = panel.LastCampSaveJson;
                    panel.Dispose();
                    disposedRest.Invoke();
                    Assert.AreEqual(saved, panel.LastCampSaveJson);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldAtlasHudPanel_TravelsConnectedRegionsRestsAtCampAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapAtlasHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapWorldAtlasHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(4, panel.DisplayedRegionRowCount);

                    // Non-adjacent MineCamp travel button is disabled from EchoWell.
                    Assert.IsFalse(panel.TryClickTravelTo(RpgWorldMapId.MineCamp));

                    // Adjacent RedSaltHarbor travel button succeeds and switches map.
                    Assert.IsTrue(panel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor));
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                    Assert.IsTrue(panel.StatusBannerText.Contains("已沿"));

                    // Camp rest button advances to 06:00 Dawn and produces valid checksum save JSON.
                    Assert.IsTrue(panel.TryClickCampRest());
                    Assert.IsTrue(panel.StatusBannerText.Contains("营地休整完成"));
                    Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(panel.LastCampSaveJson, out _, out _));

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
