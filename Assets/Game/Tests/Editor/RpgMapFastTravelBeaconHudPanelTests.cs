using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFastTravelBeaconHudPanelTests
    {
        [Test]
        public void FastTravelActionsFollowLanguageWithoutMovingThePlayerOrReplacingFocusedBeacon()
        {
            var root = new GameObject("Bilingual beacon controls");
            var eventObject = EventSystem.current == null ? new GameObject("Beacon event system", typeof(EventSystem)) : null;
            EventSystem events = eventObject != null
                ? eventObject.GetComponent<EventSystem>()
                : EventSystem.current;
            // A new EditMode EventSystem does not necessarily enter the global list.
            // Keep the real fixture component so the focus assertion still exercises selection.
            GameObject previousFocus = events.currentSelectedGameObject;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot);
                var host = boot.Driver.Facade.Session.Host;
                const string marker = "rsh.salt-market";
                Assert.That(host.Tracker.TryDiscoverMarker(marker), Is.True);
                Assert.That(panel.Show(), Is.True);
                // Show first restores the actual host screen layout. Use the same explicit
                // short-portrait layout for both evidence captures after it has opened.
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("BeaconWarpModalBox");
                var rows = modal.Find("BeaconRows");
                Transform targetRow = rows.Find("BeaconRow_" + marker);
                Button warp = targetRow.Find("WarpButton").GetComponent<Button>();
                Button close = modal.Find("CloseBeaconPanelButton").GetComponent<Button>();
                Button locked = null;
                foreach (Transform row in rows)
                {
                    var button = row.Find("WarpButton").GetComponent<Button>();
                    if (!button.interactable) { locked = button; break; }
                }
                Assert.That(locked, Is.Not.Null);
                Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
                var targetLabel = targetRow.Find("Label").GetComponent<Text>();
                var targetDetails = targetRow.Find("RouteDetails").GetComponent<Text>();
                StringAssert.StartsWith("[已点亮] ", targetLabel.text);
                StringAssert.Contains("坐标 ", targetDetails.text);
                var authoredTitle = System.Linq.Enumerable.Single(host.Layout.Markers, item => item.Id == marker);
                Assert.That(targetLabel.text, Is.EqualTo("[已点亮] " + authoredTitle.TitleZh));
                var start = host.CurrentTile;
                int unlocked = panel.UnlockedBeaconCount;
                events.SetSelectedGameObject(warp.gameObject);
                Assert.That(Caption(warp).text, Is.EqualTo("立即传送"));
                AssertAllCaptionGlyphsFit(warp, close, locked);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-beacon-actions-320x568-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Caption(warp).text, Is.EqualTo("Warp now"));
                Assert.That(Caption(close).text, Is.EqualTo("Close beacons"));
                Assert.That(Caption(locked).text, Is.EqualTo("Locked"));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(warp.gameObject));
                Assert.That(rows.Find("BeaconRow_" + marker), Is.SameAs(targetRow));
                Assert.That(targetLabel.text, Is.EqualTo("[Lit] " + authoredTitle.TitleEn));
                StringAssert.Contains("Tile ", targetDetails.text);
                StringAssert.Contains("tiles straight", targetDetails.text);
                Assert.That(host.CurrentTile, Is.EqualTo(start));
                Assert.That(panel.UnlockedBeaconCount, Is.EqualTo(unlocked));
                AssertAllCaptionGlyphsFit(warp, close, locked);
                panel.ApplyLayoutForViewportAspect(960f / 540f);
                AssertAllCaptionGlyphsFit(warp, close, locked);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                AssertAllCaptionGlyphsFit(warp, close, locked);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-beacon-actions-320x568-en", 320, 568);
                Assert.That(locked.interactable, Is.False);
                warp.onClick.Invoke();
                Assert.That(host.CurrentTile, Is.EqualTo(new Vector2Int(1700, 1260)));
                close.onClick.Invoke();
                Assert.That(panel.IsVisible, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(previousFocus);
                Object.DestroyImmediate(eventObject);
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertAllCaptionGlyphsFit(params Button[] buttons)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Button button in buttons)
            {
                var text = button.GetComponentInChildren<Text>(true);
                var size = text.rectTransform.rect.size;
                Assert.That(size.x, Is.Positive, text.text);
                Assert.That(size.y, Is.Positive, text.text);
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), text.text);
                Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(size.y + 1f), text.text);
                var reference = new TextGenerator();
                var config = text.GetGenerationSettings(size);
                config.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(reference.Populate(text.text, config), Is.True, text.text);
                Assert.That(text.cachedTextGenerator.characterCountVisible, Is.EqualTo(reference.characterCountVisible), text.text);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_NarrowPortraitLayout_FitsRowsWarpsAndRestoresLegacyLayout()
        {
            var root = new GameObject("BeaconPortraitLayoutRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    const string marker = "rsh.salt-market";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(marker));
                    Assert.IsTrue(panel.Show());

                    var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("BeaconWarpModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var status = modal.Find("StatusLabel").GetComponent<Text>();
                    var rowsRect = modal.Find("BeaconRows").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseBeaconPanelButton").GetComponent<Button>();
                    var closeLabel = closeBtn.GetComponentInChildren<Text>(true);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(2800f, modal.sizeDelta.y, 0.01f);
                    Assert.AreEqual(50, header.fontSize);
                    Assert.AreEqual(38, status.fontSize);
                    Assert.AreEqual(44, closeLabel.fontSize);
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    Assert.AreEqual(new Vector2(1280f, 720f), scaler.referenceResolution);
                    float phoneScale = Mathf.Min(320f / scaler.referenceResolution.x, 800f / scaler.referenceResolution.y);
                    Assert.GreaterOrEqual(header.fontSize * phoneScale, 12.5f);
                    Assert.GreaterOrEqual(status.fontSize * phoneScale, 9.5f);
                    Assert.GreaterOrEqual(closeLabel.fontSize * phoneScale, 11f);
                    Assert.IsFalse(header.resizeTextForBestFit);
                    Assert.IsFalse(status.resizeTextForBestFit);
                    Assert.IsFalse(closeLabel.resizeTextForBestFit);
                    Assert.That(rowsRect.anchorMin.y, Is.GreaterThan(((RectTransform)closeBtn.transform).anchorMax.y));

                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(header.rectTransform.rect.height + 1f, header.preferredHeight);
                    Assert.GreaterOrEqual(closeLabel.rectTransform.rect.width + 1f, closeLabel.preferredWidth);
                    Assert.GreaterOrEqual(closeLabel.rectTransform.rect.height + 1f, closeLabel.preferredHeight);

                    Assert.Greater(rowsRect.childCount, 0);
                    float rowsContainerHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        var nameText = rowRect.Find("Label").GetComponent<Text>();
                        var detailsText = rowRect.Find("RouteDetails").GetComponent<Text>();
                        var warpRect = (RectTransform)rowRect.Find("WarpButton");
                        var warpLabel = warpRect.GetComponentInChildren<Text>(true);
                        Assert.AreEqual(290f, rowRect.sizeDelta.y, 0.01f);
                        Assert.AreEqual(42, nameText.fontSize);
                        Assert.AreEqual(36, detailsText.fontSize);
                        Assert.AreEqual(40, warpLabel.fontSize);
                        Assert.IsFalse(nameText.resizeTextForBestFit);
                        Assert.IsFalse(detailsText.resizeTextForBestFit);
                        Assert.IsFalse(warpLabel.resizeTextForBestFit);
                        Assert.That(nameText.rectTransform.anchorMin.y, Is.GreaterThan(detailsText.rectTransform.anchorMax.y));
                        Assert.That(detailsText.rectTransform.anchorMax.x, Is.LessThan(warpRect.anchorMin.x));
                        Assert.GreaterOrEqual(warpLabel.rectTransform.rect.width + 1f, warpLabel.preferredWidth);
                        Assert.GreaterOrEqual(warpLabel.rectTransform.rect.height + 1f, warpLabel.preferredHeight);
                        float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                        Assert.LessOrEqual(bottomExtent, rowsContainerHeight + 1f);
                    }

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-beacon-portrait-list-zh", 320, 800);

                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.That(panel.StatusText, Does.Contain((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                    Canvas.ForceUpdateCanvases();
                    Assert.GreaterOrEqual(status.rectTransform.rect.height + 1f, status.preferredHeight);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-beacon-portrait-warped-zh", 320, 800);

                    // Short portrait (320x568) and tall portrait (390x844) recompute modal height and reflow rows.
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    float shortHeight = (1280f / (320f / 568f)) * 0.90f;
                    Assert.AreEqual(shortHeight, modal.sizeDelta.y, 0.1f);
                    float shortScale = Mathf.Min(320f / scaler.referenceResolution.x, 568f / scaler.referenceResolution.y);
                    Assert.LessOrEqual(modal.sizeDelta.y * shortScale, 568f * 0.91f);
                    float shortRowsHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, shortRowsHeight + 1f);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-beacon-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(390f / 844f);
                    Canvas.ForceUpdateCanvases();
                    float tallHeight = Mathf.Min(2800f, (1280f / (390f / 844f)) * 0.90f);
                    Assert.AreEqual(tallHeight, modal.sizeDelta.y, 0.1f);
                    float tallScale = Mathf.Min(390f / scaler.referenceResolution.x, 844f / scaler.referenceResolution.y);
                    Assert.LessOrEqual(modal.sizeDelta.y * tallScale, 844f * 0.91f);
                    float tallRowsHeight = rowsRect.rect.height;
                    for (int i = 0; i < rowsRect.childCount; i++)
                    {
                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                        Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, tallRowsHeight + 1f);
                    }

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(940f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(560f, modal.sizeDelta.y, 0.01f);
                    Assert.AreEqual(20, header.fontSize);
                    Assert.AreEqual(16, status.fontSize);
                    Assert.AreEqual(18, closeLabel.fontSize);
                    var firstRow = rowsRect.GetChild(0).GetComponent<RectTransform>();
                    Assert.AreEqual(52f, firstRow.sizeDelta.y, 0.01f);
                    Assert.AreEqual(20, firstRow.Find("Label").GetComponent<Text>().fontSize);
                    Assert.AreEqual(16, firstRow.Find("RouteDetails").GetComponent<Text>().fontSize);
                    Assert.AreEqual(18, firstRow.Find("WarpButton").GetComponentInChildren<Text>(true).fontSize);

                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "map-beacon-legacy-restored-zh", 960, 540);

                    panel.ApplyLayoutForViewportAspect(0f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(-1f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BeaconDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                    {
                        var host = boot.Driver.Facade.Session.Host;
                        string markerId = null;
                        foreach (var marker in host.Layout.Markers)
                        {
                            if (marker.SupportsFastTravel)
                            {
                                markerId = marker.Id;
                                break;
                            }
                        }

                        Assert.IsNotNull(markerId, spec.MapId.ToString());
                        if (!host.Tracker.IsMarkerDiscovered(markerId))
                            Assert.IsTrue(host.Tracker.TryDiscoverMarker(markerId));
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapFastTravelBeaconHudPanel");
                        var button = canvas.Find("BeaconWarpModalBox/BeaconRows/BeaconRow_" +
                            markerId + "/WarpButton").GetComponent<UnityEngine.UI.Button>();
                        Assert.IsTrue(button.IsInteractable());
                        var warp = button.onClick;
                        var summary = panel.LastNetworkSummary;
                        int rows = panel.DisplayedBeaconRowCount;
                        int unlocked = panel.UnlockedBeaconCount;
                        string nearest = panel.NearestDiscoveredBeaconId;
                        float distance = panel.NearestDiscoveredBeaconDistanceTiles;
                        string header = panel.HeaderText;
                        string status = panel.StatusText;

                        boot.Dispose();
                        warp.Invoke();
                        Assert.IsFalse(panel.TryClickWarp(markerId));
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        warp.Invoke();
                        panel.Refresh();
                        Assert.IsFalse(panel.TryClickWarp(markerId));
                        Assert.AreEqual(summary, panel.LastNetworkSummary);
                        Assert.AreEqual(rows, panel.DisplayedBeaconRowCount);
                        Assert.AreEqual(unlocked, panel.UnlockedBeaconCount);
                        Assert.AreEqual(nearest, panel.NearestDiscoveredBeaconId);
                        Assert.AreEqual(distance, panel.NearestDiscoveredBeaconDistanceTiles);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusText);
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
        public void FastTravelBeaconHudPanel_RebuiltRowsKeepSelectionAndCloseRestoresOutsideFocus()
        {
            var root = new GameObject("BeaconSelectionRoot");
            var system = EventSystem.current;
            GameObject eventObject = null;
            GameObject previousSelection = system != null ? system.currentSelectedGameObject : null;
            bool manuallyRegistered = false;
            var outside = new GameObject("BeaconOutsideAction", typeof(RectTransform), typeof(Button));
            try
            {
                if (system == null)
                {
                    eventObject = new GameObject("BeaconSelectionEvents", typeof(EventSystem));
                    system = eventObject.GetComponent<EventSystem>();
                    // EditMode can construct this component without dispatching OnEnable.
                    // Register through its normal lifecycle rather than assigning current
                    // to an instance the EventSystem does not know about.
                    if (EventSystem.current == null)
                    {
                        typeof(EventSystem).GetMethod("OnEnable",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(system, null);
                        manuallyRegistered = true;
                    }
                }
                Assert.That(EventSystem.current, Is.SameAs(system));
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor, overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    Assert.That(EventSystem.current, Is.SameAs(system));
                    system.SetSelectedGameObject(outside);
                    const string marker = "rsh.salt-market";
                    var host = boot.Driver.Facade.Session.Host;
                    if (!host.Tracker.IsMarkerDiscovered(marker))
                        Assert.That(host.Tracker.TryDiscoverMarker(marker), Is.True);
                    Assert.That(panel.Show(), Is.True);
                    var modal = root.transform.Find("MapFastTravelBeaconHudPanel/BeaconWarpModalBox");
                    var close = modal.Find("CloseBeaconPanelButton").gameObject;
                    Assert.That(system.currentSelectedGameObject, Is.SameAs(close));
                    const string warpPath = "BeaconRows/BeaconRow_rsh.salt-market/WarpButton";
                    GameObject before = modal.Find(warpPath).gameObject;
                    system.SetSelectedGameObject(before);
                    panel.Refresh();
                    var after = modal.Find(warpPath).gameObject;
                    Assert.That(after, Is.Not.SameAs(before));
                    Assert.That(system.currentSelectedGameObject, Is.SameAs(after));
                    Assert.That(panel.Show(), Is.True, "Reopening an open panel must not steal its focus.");
                    Assert.That(system.currentSelectedGameObject, Is.SameAs(modal.Find(warpPath).gameObject));
                    var start = host.PlayerPosition;
                    system.SetSelectedGameObject(close);
                    ExecuteEvents.Execute(close, new BaseEventData(system), ExecuteEvents.submitHandler);
                    Assert.That(panel.IsVisible, Is.False);
                    Assert.That(system.currentSelectedGameObject, Is.SameAs(outside));
                    Assert.That(host.PlayerPosition, Is.EqualTo(start), "Opening and closing must not warp.");
                }
            }
            finally
            {
                if (system != null && EventSystem.current == system)
                    system.SetSelectedGameObject(previousSelection);
                if (manuallyRegistered && system != null)
                    typeof(EventSystem).GetMethod("OnDisable",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(system, null);
                UnityEngine.Object.DestroyImmediate(outside);
                if (eventObject != null)
                    UnityEngine.Object.DestroyImmediate(eventObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_DisabledCanvasRejectsWarpUntilRestored()
        {
            var root = new GameObject("BeaconDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    const string marker = "rsh.salt-market";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(marker));
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                    Assert.That(canvas.GetComponent<GraphicRaycaster>().isActiveAndEnabled, Is.True);
                    var close = canvas.transform.Find("BeaconWarpModalBox/CloseBeaconPanelButton").GetComponent<Button>();
                    var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    var rows = (RectTransform)canvas.transform.Find("BeaconWarpModalBox/BeaconRows");
                    Canvas.ForceUpdateCanvases();
                    Assert.That(rows.rect.height, Is.GreaterThanOrEqualTo(342f));
                    Assert.That(rows.anchorMin.y, Is.GreaterThan(((RectTransform)close.transform).anchorMax.y));
                    var button = canvas.transform.Find("BeaconWarpModalBox/BeaconRows/BeaconRow_rsh.salt-market/WarpButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    Vector2 start = host.PlayerPosition;
                    string status = panel.StatusText;
                    Assert.IsTrue(button.IsInteractable());

                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-beacon-pointer-close-zh");
                    canvas.enabled = false;
                    ExecuteEvents.Execute(close.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    Assert.IsTrue(panel.IsVisible, "A stale pointer callback on an invisible canvas cannot close.");
                    Assert.IsTrue(button.IsInteractable());
                    button.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(start, host.PlayerPosition);
                    Assert.AreEqual(status, panel.StatusText);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.That(panel.StatusText, Does.Contain((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                    ExecuteEvents.Execute(close.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    Assert.IsFalse(panel.IsVisible, "The active beacon panel must have a clickable close action.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_SyncsCameraAndWaypointWithoutAdvancingWorldFrame()
        {
            var root = new GameObject("BeaconImmediatePositionSyncRoot");
            var cameraObject = new GameObject("BeaconFollowCamera", typeof(Camera));
            try
            {
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(0f, 0f, -10f);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    followCamera: camera,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var host = facade.Session.Host;
                    boot.Driver.AutomaticFrameUpdates = false;
                    Vector2 start = host.PlayerPosition;
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker("rsh.salt-market"));
                    Assert.IsTrue(panel.Show());
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Assert.IsTrue(panel.TryClickWarp("rsh.salt-market"));
                    Vector2 arrived = host.PlayerPosition;
                    Assert.AreNotEqual(start, arrived);
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.AreEqual(new Vector3(arrived.x, arrived.y, -10f), camera.transform.position);
                    var nearest = facade.GetTopNearbyWaypoints(1);
                    Assert.AreEqual(1, nearest.Count);
                    Assert.AreEqual(nearest[0].HudReadoutZh, boot.Driver.LastNearestWaypointReadoutZh);
                    Assert.IsTrue(boot.StatusHud.WaypointAndEconomyReadout.Contains(nearest[0].HudReadoutZh));
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_ExplainsEncounterLockAndRestoresWarpAfterVictory()
        {
            var root = new GameObject("BeaconEncounterFeedbackTestRoot");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker("rsh.salt-market"));
                    Assert.IsTrue(panel.Show());
                    const string buttonPath = "MapFastTravelBeaconHudPanel/BeaconWarpModalBox/BeaconRows/BeaconRow_rsh.salt-market/WarpButton";
                    var staleButton = root.transform.Find(buttonPath).GetComponent<UnityEngine.UI.Button>();
                    Assert.IsTrue(staleButton.interactable);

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
                    Vector2 position = host.PlayerPosition;

                    // Exercise the actual click callback before the panel has refreshed.
                    staleButton.onClick.Invoke();
                    Assert.AreEqual(position, host.PlayerPosition);
                    Assert.IsTrue(host.Bridge.IsInDangerEncounter);
                    Assert.That(panel.StatusText, Is.EqualTo("遭遇战进行中，结束后可传送"));
                    var blockedButton = root.transform.Find(buttonPath).GetComponent<UnityEngine.UI.Button>();
                    Assert.IsFalse(blockedButton.interactable);
                    var blockedCaption = blockedButton.GetComponentInChildren<Text>();
                    Assert.That(blockedCaption.text, Is.EqualTo("战斗中"));
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(blockedButton.GetComponentInParent<Canvas>(),
                        "map-beacon-actions-in-combat-320x568-zh", 320, 568);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(panel.StatusText, Is.EqualTo("Encounter in progress; warp when it ends"));
                    Assert.That(blockedCaption.text, Is.EqualTo("In combat"));
                    Assert.That(root.transform.Find(buttonPath).gameObject, Is.SameAs(blockedButton.gameObject));
                    Assert.That(blockedButton.interactable, Is.False);
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    AssertAllCaptionGlyphsFit(blockedButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(blockedButton.GetComponentInParent<Canvas>(),
                        "map-beacon-actions-in-combat-320x568-en", 320, 568);
                    Assert.That(host.PlayerPosition, Is.EqualTo(position));
                    Assert.That(host.Bridge.IsInDangerEncounter, Is.True);
                    Assert.IsFalse(panel.TryClickWarp("rsh.salt-market"));
                    Assert.GreaterOrEqual(panel.UnlockedBeaconCount, 1);

                    Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                    panel.Refresh();
                    Assert.That(panel.StatusText, Is.Empty, "Victory clears the notice regardless of its displayed language.");
                    var restored = root.transform.Find(buttonPath).GetComponent<Button>();
                    Assert.That(restored.interactable, Is.True);
                    Assert.That(restored.GetComponentInChildren<Text>().text, Is.EqualTo("Warp now"));
                    Assert.IsTrue(panel.TryClickWarp("rsh.salt-market"));
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.IsTrue(panel.StatusText.Contains((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(panel.StatusText, Does.Contain("已传送至").And.Contain("1700,1260"),
                        "Locale changes must localize the current region's warp receipt live without clearing it.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_RejectsHiddenDisabledRetiredAndDisposedActions()
        {
            var root = new GameObject("BeaconStaleActionTestRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    Vector2 start = host.PlayerPosition;
                    const string marker = "rsh.salt-market";
                    const string path = "MapFastTravelBeaconHudPanel/BeaconWarpModalBox/BeaconRows/BeaconRow_rsh.salt-market/WarpButton";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(marker));
                    Assert.IsTrue(panel.Show());
                    var button = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    var retiredClick = button.onClick;

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    retiredClick.Invoke();
                    Assert.AreEqual(start, host.PlayerPosition);

                    Assert.IsTrue(panel.Show());
                    retiredClick.Invoke();
                    Assert.AreEqual(start, host.PlayerPosition);

                    button = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    button.interactable = false;
                    button.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(start, host.PlayerPosition);

                    panel.Refresh();
                    button = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    var disposedClick = button.onClick;
                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Vector2 arrived = host.PlayerPosition;
                    panel.Dispose();
                    disposedClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(arrived, host.PlayerPosition);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_RespectsParentInteractionLockAndInactiveHierarchy()
        {
            var root = new GameObject("BeaconParentInteractionLockRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    const string marker = "rsh.salt-market";
                    const string path = "MapFastTravelBeaconHudPanel/BeaconWarpModalBox/BeaconRows/BeaconRow_rsh.salt-market/WarpButton";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(marker));
                    Assert.IsTrue(panel.Show());
                    var button = root.transform.Find(path).GetComponent<UnityEngine.UI.Button>();
                    Vector2 start = host.PlayerPosition;
                    string status = panel.StatusText;
                    var group = button.transform.parent.gameObject.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsTrue(button.interactable);
                    Assert.IsFalse(button.IsInteractable());
                    button.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(start, host.PlayerPosition);
                    Assert.AreEqual(status, panel.StatusText);

                    group.interactable = true;
                    Assert.IsTrue(button.IsInteractable());
                    root.SetActive(false);
                    button.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(start, host.PlayerPosition);
                    Assert.AreEqual(status, panel.StatusText);

                    root.SetActive(true);
                    Assert.IsTrue(button.IsInteractable());
                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.IsTrue(panel.StatusText.Contains((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_ReportsFailureForOutdatedRegionRowAndRecovers()
        {
            var root = new GameObject("BeaconOutdatedRegionRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    const string marker = "rsh.salt-market";
                    var initialHost = boot.Driver.Facade.Session.Host;
                    // Discover through the bridge so the normal persisted discovery survives remounting.
                    initialHost.Bridge.UpdatePlayerPosition(new Vector2(1700.5f, 1260.5f));
                    Assert.IsTrue(initialHost.Tracker.IsMarkerDiscovered(marker));
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.WhitewaterCrossing));
                    var facade = boot.Driver.Facade;
                    Vector2 start = facade.Session.Host.PlayerPosition;
                    float minutes = facade.Atmosphere.TimeOfDayMinutes;
                    int day = facade.Atmosphere.DayCount;
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, facade.CurrentMapId);
                    Assert.AreEqual(start, facade.Session.Host.PlayerPosition);
                    Assert.AreEqual(minutes, facade.Atmosphere.TimeOfDayMinutes);
                    Assert.AreEqual(day, facade.Atmosphere.DayCount);
                    Assert.That(panel.StatusText, Is.EqualTo(RpgUiLocalization.Get("map.fast_travel.panel.status.unavailable")));
                    Assert.IsFalse(panel.TryClickWarp(marker));

                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    Assert.IsTrue(boot.Driver.Facade.Session.Host.Tracker.IsMarkerDiscovered(marker));
                    panel.Refresh();
                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.AreEqual(new Vector2Int(1700, 1260), facade.Session.Host.CurrentTile);
                    Assert.That(panel.StatusText, Does.Contain((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                    string receipt = panel.StatusText;
                    panel.Refresh();
                    Assert.AreEqual(receipt, panel.StatusText, "The receipt remains useful in the same region.");
                    var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-beacon-receipt-red-salt-zh");

                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.WhitewaterCrossing));
                    panel.Refresh();
                    Assert.That(panel.StatusText, Is.Empty, "A different region must not show the previous warp.");
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-beacon-receipt-whitewater-cleared-zh");
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    panel.Refresh();
                    Assert.That(panel.StatusText, Is.Empty, "Returning must not revive the old receipt.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_RespectsParentCanvasGroupInputLock()
        {
            var root = new GameObject("BeaconCanvasGroupLockRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    const string marker = "rsh.salt-market";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(marker));
                    Assert.IsTrue(panel.Show());
                    Transform modal = root.transform.Find("MapFastTravelBeaconHudPanel/BeaconWarpModalBox");
                    var group = modal.gameObject.AddComponent<CanvasGroup>();
                    var button = modal.Find("BeaconRows/BeaconRow_rsh.salt-market/WarpButton")
                        .GetComponent<UnityEngine.UI.Button>();
                    Vector2 start = host.PlayerPosition;
                    string status = panel.StatusText;

                    group.interactable = false;
                    Assert.IsTrue(button.interactable, "The row itself remains enabled.");
                    Assert.IsFalse(button.IsInteractable(), "The ancestor must block selection.");
                    button.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickWarp(marker));
                    Assert.AreEqual(start, host.PlayerPosition);
                    Assert.AreEqual(status, panel.StatusText);

                    group.interactable = true;
                    Assert.IsTrue(button.IsInteractable());
                    Assert.IsTrue(panel.TryClickWarp(marker));
                    Assert.AreEqual(new Vector2Int(1700, 1260), host.CurrentTile);
                    Assert.IsTrue(panel.StatusText.Contains((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconHudPanel_WarpsToDiscoveredBeaconRejectsLockedAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapFastTravelBeaconHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapFastTravelBeaconHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.Greater(panel.DisplayedBeaconRowCount, 0);

                    var saltMarketRow = root.transform.Find(
                        "MapFastTravelBeaconHudPanel/BeaconWarpModalBox/BeaconRows/BeaconRow_rsh.salt-market");
                    var name = saltMarketRow.Find("Label").GetComponent<UnityEngine.UI.Text>();
                    var details = saltMarketRow.Find("RouteDetails").GetComponent<UnityEngine.UI.Text>();
                    bool isChinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    Assert.That(name.text, Does.StartWith(isChinese ? "[未探索]" : "[Unexplored]").And.Not.Contain(isChinese ? "坐标" : "Tile "));
                    Assert.That(details.text, Does.Contain("1700,1260").And.Contain(isChinese ? "直线" : "tiles straight"));
                    Assert.That(name.fontSize, Is.GreaterThan(details.fontSize));
                    Assert.That(name.rectTransform.anchorMin.y, Is.GreaterThan(details.rectTransform.anchorMax.y));
                    Assert.That(details.rectTransform.anchorMax.x,
                        Is.LessThan(((RectTransform)saltMarketRow.Find("WarpButton")).anchorMin.x));

                    // Locked beacon cannot be warped to.
                    Assert.IsFalse(panel.TryClickWarp("rsh.salt-market"));

                    // Discover beacon, refresh panel, and warp via UI click.
                    Assert.IsTrue(boot.Driver.Facade.Session.Host.Tracker.TryDiscoverMarker("rsh.salt-market"));
                    panel.Refresh();
                    Assert.GreaterOrEqual(panel.UnlockedBeaconCount, 1);

                    Assert.IsTrue(panel.TryClickWarp("rsh.salt-market"));
                    Assert.AreEqual(new Vector2Int(1700, 1260), boot.Driver.Facade.Session.Host.CurrentTile);
                    Assert.IsTrue(panel.StatusText.Contains((RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已传送至" : "Warped to")));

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
