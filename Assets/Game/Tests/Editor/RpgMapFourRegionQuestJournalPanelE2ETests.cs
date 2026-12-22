using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionQuestJournalPanelE2ETests
    {
        [Test]
        public void AllFourRegions_QuestJournalUsesReadableChineseAndRaycastableScrollViewport()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("QuestJournalReadable_" + spec.MapId);
                try
                {
                    var tracker = new RpgMapExplorationTracker(spec.MapId);
                    using (var panel = new RpgMapQuestJournalPanel(root.transform, tracker))
                    {
                        Assert.IsTrue(panel.Show());
                        var journal = panel.RootObject.transform.Find("JournalPanel");
                        var scroll = journal.GetComponentInChildren<ScrollRect>(true);
                        Assert.IsNotNull(scroll);
                        var surface = scroll.viewport.GetComponent<Image>();
                        Assert.IsNotNull(surface);
                        Assert.IsTrue(surface.raycastTarget);
                        Assert.AreEqual(0f, surface.color.a);
                        Assert.IsFalse(surface.canvasRenderer.cullTransparentMesh);
                        Assert.AreSame(scroll.gameObject,
                            ExecuteEvents.GetEventHandler<IScrollHandler>(surface.gameObject));
                        Assert.Greater(scroll.content.childCount, 0);

                        foreach (var tab in new[] { RpgQuestJournalTab.ActiveQuests,
                            RpgQuestJournalTab.CompletedQuests, RpgQuestJournalTab.FastTravelBeacons })
                        {
                            var button = journal.Find("TabBar/Tab_" + tab).GetComponent<Button>();
                            button.onClick.Invoke();
                            Assert.AreEqual(tab, panel.CurrentTab);
                            foreach (var label in journal.GetComponentsInChildren<Text>(true))
                            {
                                Assert.AreSame(font, label.font, label.name);
                                Assert.GreaterOrEqual(label.fontSize, 16, label.name);
                            }
                            foreach (var row in scroll.content.GetComponentsInChildren<LayoutElement>(true))
                                Assert.GreaterOrEqual(row.preferredHeight, 80f);
                            if (tab != RpgQuestJournalTab.CompletedQuests)
                            {
                                Assert.Greater(panel.DisplayedRowCount, 0);
                                var firstRow = scroll.content.GetChild(0);
                                var title = firstRow.Find("Label").GetComponent<Text>();
                                var detail = firstRow.Find("DetailText").GetComponent<Text>();
                                Assert.IsTrue(detail.gameObject.activeInHierarchy,
                                    "Every visible Chinese journal row separates its title from secondary detail.");
                                Assert.IsTrue(title.resizeTextForBestFit);
                                Assert.IsTrue(detail.resizeTextForBestFit);
                                Assert.IsFalse(title.raycastTarget);
                                Assert.IsFalse(detail.raycastTarget);
                            }
                            RpgFrameCapture.CaptureStoryCanvas(panel.RootObject.GetComponent<Canvas>(),
                                "map-quest-journal-" + spec.MapId + "-" + tab + "-zh");
                            if (tab == RpgQuestJournalTab.ActiveQuests)
                            {
                                // Exercise the actual ScrollRect event handler on the viewport,
                                // not merely its presence in the hierarchy.
                                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                                Canvas.ForceUpdateCanvases();
                                Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
                                scroll.verticalNormalizedPosition = 1f;
                                float startY = scroll.content.anchoredPosition.y;
                                var wheel = new PointerEventData(EventSystem.current)
                                {
                                    scrollDelta = new Vector2(0f, -4f)
                                };
                                Assert.IsTrue(ExecuteEvents.Execute<IScrollHandler>(
                                    surface.gameObject, wheel, ExecuteEvents.scrollHandler));
                                Assert.Greater(scroll.content.anchoredPosition.y, startY + 1f);
                                Assert.Less(scroll.verticalNormalizedPosition, 0.999f);
                                RpgFrameCapture.CaptureStoryCanvas(panel.RootObject.GetComponent<Canvas>(),
                                    "map-quest-journal-" + spec.MapId + "-scrolled-zh");
                                scroll.verticalNormalizedPosition = 1f;
                            }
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
        public void AllFourRegions_EnglishJournalShowsTheAuthoredObjectiveInEveryActiveRow()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("EnglishJournalObjectives_" + spec.MapId);
                try
                {
                    var tracker = new RpgMapExplorationTracker(spec.MapId);
                    using var panel = new RpgMapQuestJournalPanel(root.transform, tracker, useEnglish: true);
                    Assert.IsTrue(panel.Show(RpgQuestJournalTab.ActiveQuests));
                    var modal = panel.RootObject.transform.Find("JournalPanel");
                    var content = modal.Find("Rows").GetComponent<ScrollRect>().content;
                    var quests = RpgWorldLandmarkCatalog.GetQuests(spec.MapId);
                    Assert.AreEqual(quests.Count, content.childCount);
                    foreach (var quest in quests)
                    {
                        var row = content.Find("QuestRow_" + quest.QuestId);
                        Assert.That(row, Is.Not.Null, quest.QuestId);
                        var title = row.Find("Label").GetComponent<Text>();
                        var detail = row.Find("DetailText").GetComponent<Text>();
                        Assert.That(quest.ObjectiveSummaryEn, Is.Not.Empty, quest.QuestId);
                        Assert.That(detail.text, Is.EqualTo(quest.ObjectiveSummaryEn), quest.QuestId);
                        Assert.That(detail.gameObject.activeSelf, Is.True, quest.QuestId);
                        Assert.That(detail.raycastTarget, Is.False, quest.QuestId);
                        Assert.That(title.text, Does.StartWith(quest.TitleEn), quest.QuestId);
                    }
                    Canvas canvas = panel.RootObject.GetComponent<Canvas>();
                    var cameraObject = new GameObject("English journal 320x800 probe", typeof(Camera));
                    var target = RenderTexture.GetTemporary(320, 800, 24);
                    Camera camera = cameraObject.GetComponent<Camera>();
                    camera.enabled = false;
                    RenderMode previousMode = canvas.renderMode;
                    Camera previousCamera = canvas.worldCamera;
                    float previousDistance = canvas.planeDistance;
                    try
                    {
                        camera.targetTexture = target;
                        canvas.worldCamera = camera;
                        canvas.planeDistance = 1f;
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(((RectTransform)modal).rect.width, Is.EqualTo(296f).Within(0.1f));
                        var summary = modal.Find("SummaryText").GetComponent<Text>();
                        StringAssert.Contains("\nBeacons " + panel.UnlockedBeaconCount + "/" + panel.TotalBeaconCount,
                            summary.text, "Beacons and its progress belong together.");
                        Assert.That(AssertCompleteObjectiveInk(summary), Is.EqualTo(2),
                            "The narrow journal uses two deliberate summary lines.");
                        foreach (Transform row in content)
                            AssertCompleteObjectiveInk(row.Find("DetailText").GetComponent<Text>());
                    }
                    finally
                    {
                        canvas.renderMode = previousMode;
                        canvas.worldCamera = previousCamera;
                        canvas.planeDistance = previousDistance;
                        camera.targetTexture = null;
                        RenderTexture.ReleaseTemporary(target);
                        Object.DestroyImmediate(cameraObject);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "map-quest-journal-objectives-en-native-portrait-" + spec.MapId, 320, 800);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static int AssertCompleteObjectiveInk(Text label)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            var constrained = new TextGenerator();
            Assert.That(constrained.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, label.text);
            if (settings.resizeTextForBestFit)
                settings.fontSize = constrained.fontSizeUsedForBestFit;
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var unbounded = new TextGenerator();
            Assert.That(unbounded.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, label.text);
            Assert.That(unbounded.characterCountVisible, Is.GreaterThan(0), label.text);
            Assert.That(constrained.characterCountVisible, Is.EqualTo(unbounded.characterCountVisible),
                "The portrait journal cuts off text: " + label.text);
            return constrained.lineCount;
        }

        [Test]
        public void AllFourRegions_QuestJournalEmptyFeedbackFollowsActualCompletion()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("QuestJournalEmptyState_" + spec.MapId);
                try
                {
                    var tracker = new RpgMapExplorationTracker(spec.MapId);
                    var quests = RpgWorldLandmarkCatalog.GetQuests(spec.MapId);
                    Assert.Greater(quests.Count, 1);
                    using (var panel = new RpgMapQuestJournalPanel(root.transform, tracker))
                    {
                        Assert.IsTrue(panel.Show(RpgQuestJournalTab.CompletedQuests));
                        var empty = panel.RootObject.transform.Find("JournalPanel/EmptyStateText").GetComponent<Text>();
                        Assert.IsTrue(empty.gameObject.activeInHierarchy);
                        Assert.IsFalse(empty.raycastTarget);
                        StringAssert.Contains("尚未完成", empty.text);
                        Assert.AreEqual(0, panel.DisplayedRowCount);
                        Assert.AreEqual(0, panel.RootObject.GetComponentInChildren<ScrollRect>().content.childCount);

                        Assert.IsTrue(tracker.TryAdvanceQuest(quests[0].QuestId, quests[0].RequiredSteps));
                        panel.Refresh();
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreEqual(1, panel.DisplayedRowCount);
                        RpgFrameCapture.CaptureStoryCanvas(panel.RootObject.GetComponent<Canvas>(),
                            "map-quest-journal-" + spec.MapId + "-completed-populated-zh");

                        Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.ActiveQuests));
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreEqual(quests.Count - 1, panel.DisplayedRowCount);
                        for (int i = 1; i < quests.Count; i++)
                            Assert.IsTrue(tracker.TryAdvanceQuest(quests[i].QuestId, quests[i].RequiredSteps));
                        panel.Refresh();
                        Assert.IsTrue(empty.gameObject.activeInHierarchy);
                        StringAssert.Contains("已全部完成", empty.text);
                        Assert.AreEqual(0, panel.DisplayedRowCount);
                        Assert.AreEqual(0, panel.RootObject.GetComponentInChildren<ScrollRect>().content.childCount);
                        RpgFrameCapture.CaptureStoryCanvas(panel.RootObject.GetComponent<Canvas>(),
                            "map-quest-journal-" + spec.MapId + "-all-done-zh");

                        Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.FastTravelBeacons));
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.Greater(panel.DisplayedRowCount, 0);
                        Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.CompletedQuests));
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreEqual(quests.Count, panel.DisplayedRowCount);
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
        public void FourRegion_QuestJournalPanel_RejectsUnknownTabBeforeChangingVisibilityOrSelection()
        {
            var invalidTab = (RpgQuestJournalTab)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("QuestJournalUnknownTab_" + spec.MapId);
                try
                {
                    var tracker = new RpgMapExplorationTracker(spec.MapId);
                    int tracked = 0;
                    int travelled = 0;
                    using (var panel = new RpgMapQuestJournalPanel(
                        root.transform, tracker,
                        onFastTravelRequested: (id, tile) => travelled++,
                        onTrackedQuestChanged: id => tracked++))
                    {
                        int initialRows = panel.DisplayedRowCount;
                        string initialHeader = panel.HeaderText;
                        string initialSummary = panel.BodySummaryText;
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(panel.RootObject.activeSelf);
                        Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
                        Assert.AreEqual(initialRows, panel.DisplayedRowCount);
                        Assert.AreEqual(initialHeader, panel.HeaderText);
                        Assert.AreEqual(initialSummary, panel.BodySummaryText);

                        Assert.IsTrue(panel.Show(RpgQuestJournalTab.FastTravelBeacons));
                        int rows = panel.DisplayedRowCount;
                        string header = panel.HeaderText;
                        string summary = panel.BodySummaryText;
                        string network = panel.BeaconNetworkSummaryText;
                        string quest = tracker.TrackedQuestId;
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.SetTab(invalidTab));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(panel.RootObject.activeSelf);
                        Assert.AreEqual(RpgQuestJournalTab.FastTravelBeacons, panel.CurrentTab);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(summary, panel.BodySummaryText);
                        Assert.AreEqual(network, panel.BeaconNetworkSummaryText);
                        Assert.AreEqual(quest, tracker.TrackedQuestId);
                        Assert.AreEqual(0, tracked);
                        Assert.AreEqual(0, travelled);

                        Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.ActiveQuests));
                        Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.IsVisible);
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
        public void FourRegion_QuestJournalPanel_TabsTrackQuestAndBeaconFastTravelAcrossAllFourRegionsWithZeroSpriteLeak()
        {
            var root = new GameObject("MapFourRegionQuestJournalRoot");
            try
            {
                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                for (int w = 0; w < specs.Count; w++)
                {
                    var warmupTracker = new RpgMapExplorationTracker(specs[w].MapId);
                    using (var warmupPanel = new RpgMapQuestJournalPanel(root.transform, warmupTracker))
                    {
                        warmupPanel.Show();
                        warmupPanel.SetTab(RpgQuestJournalTab.FastTravelBeacons);
                        warmupPanel.Hide();
                    }
                }

                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                for (int i = 0; i < specs.Count; i++)
                {
                    RpgExpandedMapSpec spec = specs[i];
                    var regionRoot = new GameObject("RegionQuestJournal_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);
                    try
                    {
                        var tracker = new RpgMapExplorationTracker(spec.MapId);
                        string lastTrackedQuestId = null;
                        int trackCallbacks = 0;
                        string lastTravelMarkerId = null;
                        Vector2Int lastTravelTile = default;
                        int travelCallbacks = 0;

                        using (var panel = new RpgMapQuestJournalPanel(
                            regionRoot.transform,
                            tracker,
                            onFastTravelRequested: (id, tile) =>
                            {
                                lastTravelMarkerId = id;
                                lastTravelTile = tile;
                                travelCallbacks++;
                            },
                            onTrackedQuestChanged: id =>
                            {
                                lastTrackedQuestId = id;
                                trackCallbacks++;
                            }))
                        {
                            Assert.IsTrue(panel.Show(), $"QuestJournalPanel failed to show on {spec.MapId}.");
                            Assert.IsTrue(panel.IsVisible);
                            Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
                            Assert.Greater(tracker.TotalQuestCount, 0);
                            Assert.AreEqual(tracker.TotalQuestCount, panel.DisplayedRowCount);

                            ScrollRect scroll = panel.RootObject.GetComponentInChildren<ScrollRect>(true);
                            Assert.IsNotNull(scroll);
                            Assert.IsTrue(scroll.vertical);
                            Assert.IsFalse(scroll.horizontal);
                            Assert.AreEqual(tracker.TotalQuestCount, scroll.content.childCount);

                            // Extract first quest ID from spawned row and click Track.
                            string rowName = scroll.content.GetChild(0).name;
                            const string questPrefix = "QuestRow_";
                            StringAssert.StartsWith(questPrefix, rowName);
                            string firstQuestId = rowName.Substring(questPrefix.Length);

                            Assert.IsTrue(panel.TryClickTrackQuest(firstQuestId));
                            Assert.AreEqual(1, trackCallbacks);
                            Assert.AreEqual(firstQuestId, lastTrackedQuestId);
                            Assert.AreEqual(firstQuestId, tracker.TrackedQuestId);

                            // Switch to CompletedQuests tab via UGUI tab button.
                            Button completedTab = panel.RootObject.transform
                                .Find("JournalPanel/TabBar/Tab_CompletedQuests")
                                .GetComponent<Button>();
                            completedTab.onClick.Invoke();
                            Assert.AreEqual(RpgQuestJournalTab.CompletedQuests, panel.CurrentTab);
                            Assert.AreEqual(0, panel.DisplayedRowCount);

                            // Switch to FastTravelBeacons tab via UGUI tab button.
                            Button beaconsTab = panel.RootObject.transform
                                .Find("JournalPanel/TabBar/Tab_FastTravelBeacons")
                                .GetComponent<Button>();
                            beaconsTab.onClick.Invoke();
                            Assert.AreEqual(RpgQuestJournalTab.FastTravelBeacons, panel.CurrentTab);
                            Assert.Greater(panel.DisplayedRowCount, 0);

                            // Find first FastTravelBeacon marker and verify locked -> discovered fast travel.
                            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(spec.MapId);
                            RpgMapLandmarkMarker beacon = default;
                            bool foundBeacon = false;
                            for (int m = 0; m < markers.Count; m++)
                            {
                                if (markers[m].Category == RpgMapMarkerCategory.FastTravelBeacon)
                                {
                                    beacon = markers[m];
                                    foundBeacon = true;
                                    break;
                                }
                            }

                            Assert.IsTrue(foundBeacon, $"Expected a FastTravelBeacon marker on {spec.MapId}.");
                            if (!tracker.IsMarkerDiscovered(beacon.Id))
                            {
                                Assert.IsFalse(panel.TryClickFastTravel(beacon.Id));
                                Assert.AreEqual(0, travelCallbacks);
                                Assert.IsTrue(tracker.TryDiscoverMarker(beacon.Id));
                                panel.Refresh();
                            }

                            Assert.IsTrue(panel.TryClickFastTravel(beacon.Id));
                            Assert.AreEqual(1, travelCallbacks);
                            Assert.AreEqual(beacon.Id, lastTravelMarkerId);
                            Assert.AreEqual(beacon.Tile, lastTravelTile);

                            Assert.IsTrue(panel.Hide());
                            Assert.IsFalse(panel.IsVisible);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(regionRoot);
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FourRegion_QuestJournalPanel_RejectsHiddenAncestorCanvasGroupLockAndPostDisposeActions()
        {
            var root = new GameObject("MapFourRegionQuestJournalGuardRoot");
            RpgMapQuestJournalPanel disposedPanel = null;
            try
            {
                var tracker = new RpgMapExplorationTracker(RpgWorldMapId.WhitewaterCrossing);
                int trackCallbacks = 0;

                using (var panel = new RpgMapQuestJournalPanel(
                    root.transform,
                    tracker,
                    onTrackedQuestChanged: _ => trackCallbacks++))
                {
                    disposedPanel = panel;

                    ScrollRect scroll = panel.RootObject.GetComponentInChildren<ScrollRect>(true);
                    string firstQuestId = scroll.content.GetChild(0).name.Substring("QuestRow_".Length);
                    Button beaconsTab = panel.RootObject.transform
                        .Find("JournalPanel/TabBar/Tab_FastTravelBeacons")
                        .GetComponent<Button>();

                    // Hidden panel rejects Track and UGUI tab clicks.
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TryClickTrackQuest(firstQuestId));
                    beaconsTab.onClick.Invoke();
                    Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
                    Assert.AreEqual(0, trackCallbacks);

                    // Ancestor CanvasGroup lock blocks Track and UGUI tab clicks.
                    Assert.IsTrue(panel.Show());
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TryClickTrackQuest(firstQuestId));
                    beaconsTab.onClick.Invoke();
                    Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
                    Assert.AreEqual(0, trackCallbacks);

                    // Unlocking restores normal interaction.
                    group.interactable = true;
                    Assert.IsTrue(panel.TryClickTrackQuest(firstQuestId));
                    Assert.AreEqual(1, trackCallbacks);
                    beaconsTab.onClick.Invoke();
                    Assert.AreEqual(RpgQuestJournalTab.FastTravelBeacons, panel.CurrentTab);
                }

                Assert.IsNotNull(disposedPanel);
                Assert.IsTrue(disposedPanel.IsDisposed);
                Assert.IsFalse(disposedPanel.IsVisible);
                Assert.IsFalse(disposedPanel.SetTab(RpgQuestJournalTab.ActiveQuests));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
