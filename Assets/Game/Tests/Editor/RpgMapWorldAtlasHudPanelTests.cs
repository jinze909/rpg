using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldAtlasHudPanelTests
    {
        [Test]
        public void WorldAtlasOpenAndRebuildKeepARealSelectableWithoutTravelOrRest()
        {
            var root = new GameObject("AtlasKeyboardFocusProof");
            EventSystem previousSystem = EventSystem.current;
            try
            {
                var events = root.AddComponent<EventSystem>();
                EventSystem.current = events;
                var openButton = new GameObject("Atlas Dock focus", typeof(RectTransform), typeof(UnityEngine.UI.Button));
                openButton.transform.SetParent(root.transform, false);
                events.SetSelectedGameObject(openButton);

                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot);
                var facade = boot.Driver.Facade;
                float minutes = facade.Atmosphere.TimeOfDayMinutes;
                Assert.IsTrue(panel.Show());
                GameObject first = events.currentSelectedGameObject;
                Assert.That(first, Is.Not.Null);
                Assert.That(first.name, Is.EqualTo("TravelButton"));
                Assert.That(first.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.True);
                string focusedRoute = first.transform.parent.name;

                panel.Refresh();
                GameObject rebuilt = events.currentSelectedGameObject;
                Assert.That(rebuilt, Is.Not.Null);
                Assert.That(rebuilt, Is.Not.SameAs(first));
                Assert.That(rebuilt.transform.parent.name, Is.EqualTo(focusedRoute));
                Assert.That(rebuilt.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.True);
                Assert.That(facade.CurrentMapId, Is.EqualTo(RpgWorldMapId.Soundwell));
                Assert.That(facade.Atmosphere.TimeOfDayMinutes, Is.EqualTo(minutes));
                Assert.That(panel.LastCampSaveJson, Is.Empty);

                Assert.IsTrue(panel.Hide());
                Assert.That(events.currentSelectedGameObject, Is.SameAs(openButton));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (previousSystem != null)
                    EventSystem.current = previousSystem;
            }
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
                        var expectedFont = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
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
                    initialMapId: RpgWorldMapId.Soundwell,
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

        private static void CaptureAtlasFrame(Canvas canvas, string name)
        {
            // Nonblank panels alone are insufficient: the old Latin font drew
            // the backgrounds and digits but omitted all Chinese labels.
            Font expectedFont = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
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
            const int width = 960;
            const int height = 540;
            var cameraObject = new GameObject("Atlas UI evidence camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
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
                Canvas.ForceUpdateCanvases();
                camera.Render();

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                frame.Apply();
                int visiblePixels = 0;
                foreach (Color32 pixel in frame.GetPixels32())
                    if (pixel.r > 24 || pixel.g > 24 || pixel.b > 24)
                        visiblePixels++;
                Assert.That(visiblePixels, Is.GreaterThan(16000), "Atlas capture cannot be blank.");

                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                byte[] png = frame.EncodeToPNG();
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
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                camera.targetTexture = null;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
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
                        initialMapId: RpgWorldMapId.Soundwell,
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

                        Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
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
                    initialMapId: RpgWorldMapId.Soundwell,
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
                    Assert.IsTrue(panel.StatusBannerText.Contains("遭遇战进行中"));
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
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
                    initialMapId: RpgWorldMapId.Soundwell,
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
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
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
                    initialMapId: RpgWorldMapId.Soundwell,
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
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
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
                    Assert.AreEqual(RpgWorldMapId.Soundwell, facade.CurrentMapId);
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
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapWorldAtlasHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TryClickTravelTo(RpgWorldMapId.RedSaltHarbor);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot))
                {
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(4, panel.DisplayedRegionRowCount);

                    // Non-adjacent MineCamp travel button is disabled from Soundwell.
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
