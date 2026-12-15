using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuestJournalPanelTests
    {
        private GameObject root;
        private RpgMapQuestJournalPanel panel;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("MapQuestJournalTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            panel?.Dispose();
            panel = null;
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void JournalHasScrollableSizedRowsAndClickableInWorldTabControls()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.MineCamp);
            panel = new RpgMapQuestJournalPanel(root.transform, tracker);

            Assert.That(panel.Show(), Is.True);
            var scroll = panel.RootObject.GetComponentInChildren<ScrollRect>(true);
            Assert.That(scroll, Is.Not.Null);
            Assert.That(scroll.vertical, Is.True);
            Assert.That(scroll.horizontal, Is.False);
            Assert.That(scroll.content.GetComponent<VerticalLayoutGroup>(), Is.Not.Null);
            Assert.That(scroll.content.GetComponent<ContentSizeFitter>(), Is.Not.Null);
            Assert.That(scroll.content.childCount, Is.EqualTo(tracker.TotalQuestCount));

            var firstRow = scroll.content.GetChild(0).GetComponent<RectTransform>();
            Assert.That(firstRow.GetComponent<LayoutElement>().preferredHeight, Is.EqualTo(80f));
            var questTitle = firstRow.Find("Label").GetComponent<Text>();
            var questDetail = firstRow.Find("DetailText").GetComponent<Text>();
            Assert.That(questTitle.text, Does.Contain("("), "Progress belongs in the title line.");
            Assert.That(questDetail.text, Is.Not.Empty, "Chinese objective copy gets its own detail line.");
            Assert.That(questTitle.resizeTextForBestFit, Is.True);
            Assert.That(questDetail.resizeTextForBestFit, Is.True);
            Assert.That(questTitle.raycastTarget, Is.False);
            Assert.That(questDetail.raycastTarget, Is.False);
            var actionRect = firstRow.Find("ActionButton").GetComponent<RectTransform>();
            Assert.That(actionRect.offsetMax.x - actionRect.offsetMin.x, Is.GreaterThanOrEqualTo(64f));
            Assert.That(actionRect.anchorMax.y - actionRect.anchorMin.y, Is.GreaterThan(0.5f));

            // The tabs must be actual UGUI buttons available to players, not
            // hidden API-only navigation used by automation tests.
            var fastTravelTab = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_FastTravelBeacons");
            Assert.That(fastTravelTab, Is.Not.Null);
            var tabRect = fastTravelTab.GetComponent<RectTransform>();
            Assert.That(tabRect.anchorMax.x - tabRect.anchorMin.x, Is.GreaterThan(0.3f));
            fastTravelTab.GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.FastTravelBeacons));
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(5));
            Assert.That(scroll.content.childCount, Is.EqualTo(5));
            var beaconRow = scroll.content.GetChild(0);
            Assert.That(beaconRow.Find("Label").GetComponent<Text>().text, Is.Not.Empty);
            StringAssert.StartsWith("格位 ", beaconRow.Find("DetailText").GetComponent<Text>().text);

            var completedTab = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_CompletedQuests");
            completedTab.GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.CompletedQuests));
            Assert.That(panel.DisplayedRowCount, Is.Zero);
            Assert.That(scroll.content.childCount, Is.Zero);

            var activeTab = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_ActiveQuests");
            activeTab.GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.ActiveQuests));
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(tracker.TotalQuestCount));
        }

        [Test]
        public void JournalFitsPortraitWithoutShrinkingTextOrRebuildingTheOpenTab()
        {
            panel = new RpgMapQuestJournalPanel(root.transform, new RpgMapExplorationTracker(RpgWorldMapId.MineCamp));
            Assert.That(panel.Show(RpgQuestJournalTab.FastTravelBeacons), Is.True);

            Canvas canvas = panel.RootObject.GetComponent<Canvas>();
            var panelRect = (RectTransform)canvas.transform.Find("JournalPanel");
            var header = panelRect.Find("HeaderText").GetComponent<Text>();
            var summary = panelRect.Find("SummaryText").GetComponent<Text>();
            var tabs = (RectTransform)panelRect.Find("TabBar");
            var scroll = panelRect.Find("Rows").GetComponent<ScrollRect>();
            Transform firstRow = scroll.content.GetChild(0);
            var rowTitle = firstRow.Find("Label").GetComponent<Text>();
            var rowDetail = firstRow.Find("DetailText").GetComponent<Text>();
            Assert.That(rowTitle.fontSize, Is.EqualTo(18));
            Assert.That(rowDetail.fontSize, Is.EqualTo(16));
            Assert.That(rowTitle.resizeTextForBestFit, Is.True);
            Assert.That(rowDetail.resizeTextForBestFit, Is.True);
            Assert.That(rowTitle.font, Is.SameAs(header.font));
            Assert.That(rowDetail.font, Is.SameAs(header.font));
            RpgMapPlayModeControllerTests.AssertSkinDecoration(panelRect, RpgLiveUiArtSkinOverhaul.PanelFrameName);
            RpgMapPlayModeControllerTests.AssertSkinDecoration(firstRow.Find("ActionButton"),
                RpgLiveUiArtSkinOverhaul.ButtonRimName);
            var cameraObject = new GameObject("Journal portrait evidence", typeof(Camera));
            var portrait = RenderTexture.GetTemporary(320, 800, 24);
            var desktop = RenderTexture.GetTemporary(960, 540, 24);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            try
            {
                // Set the camera target before presenting the Canvas, as a
                // camera switch may initially retain the Editor display rect.
                camera.targetTexture = portrait;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                Assert.That(panelRect.rect.width, Is.EqualTo(296f).Within(0.1f));
                Assert.That(panelRect.rect.height, Is.EqualTo(440f).Within(0.1f));
                Assert.That(header.text, Does.EndWith("\n地标日志与传送灯标"));
                Assert.That(header.preferredHeight, Is.LessThanOrEqualTo(header.rectTransform.rect.height),
                    "Both the region and screen title must fit inside the portrait header.");
                Assert.That(header.rectTransform.anchorMin.y, Is.GreaterThan(summary.rectTransform.anchorMax.y));
                Assert.That(summary.fontSize, Is.EqualTo(16));
                Assert.That(tabs.anchorMax.y, Is.LessThan(summary.rectTransform.anchorMin.y));
                Assert.That(scroll.viewport.anchorMax.y, Is.LessThan(tabs.anchorMin.y));
                Assert.That(((RectTransform)firstRow.Find("ActionButton")).rect.width, Is.EqualTo(64f).Within(0.1f));

                var track = panelRect.Find("RowScrollTrack") as RectTransform;
                Assert.That(track, Is.Not.Null, "The clipped rows need a visible scroll cue in portrait.");
                var thumb = (RectTransform)track.Find("Thumb");
                Assert.That(track.GetComponent<Image>().raycastTarget, Is.False);
                Assert.That(thumb.GetComponent<Image>().raycastTarget, Is.False);
                scroll.verticalNormalizedPosition = 1f;
                Canvas.ForceUpdateCanvases();
                Assert.That(track.gameObject.activeInHierarchy, Is.True);
                var gutter = RectTransformUtility.CalculateRelativeRectTransformBounds(panelRect, track);
                var viewport = RectTransformUtility.CalculateRelativeRectTransformBounds(panelRect, scroll.viewport);
                Assert.That(gutter.min.x, Is.GreaterThan(viewport.max.x));
                Assert.That(gutter.max.x, Is.LessThan(panelRect.rect.xMax));
                Assert.That(thumb.anchorMax.y, Is.EqualTo(1f).Within(0.002f));
                Assert.That(thumb.anchorMin.y, Is.GreaterThan(0f));
                SaveJournalPortrait(camera, portrait, panelRect);

                scroll.verticalNormalizedPosition = 0f;
                Canvas.ForceUpdateCanvases();
                Assert.That(thumb.anchorMin.y, Is.EqualTo(0f).Within(0.002f));
                Assert.That(thumb.anchorMax.y, Is.LessThan(1f));
                SaveJournalPortrait(camera, portrait, panelRect, "world-journal-portrait-bottom-320x800.png");

                scroll.verticalNormalizedPosition = 1f;
                camera.targetTexture = desktop;
                Canvas.ForceUpdateCanvases();
                Assert.That(panelRect.rect.width, Is.EqualTo(640f).Within(0.1f));
                Assert.That(panel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.FastTravelBeacons));
                Assert.That(scroll.content.GetChild(0), Is.SameAs(firstRow));
                camera.targetTexture = portrait;
                Canvas.ForceUpdateCanvases();
                tabs.Find("Tab_CompletedQuests").GetComponent<Button>().onClick.Invoke();
                // Capture the first frame immediately after the user's action; no
                // test-side canvas or layout force until the settled reference.
                Color32[] emptyFirst = SaveJournalPortrait(camera, portrait, panelRect,
                    "world-journal-portrait-empty-first-render-320x800.png", readPixelProof: true);
                Assert.That(panel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.CompletedQuests));
                Assert.That(panel.DisplayedRowCount, Is.Zero);
                Assert.That(track.gameObject.activeInHierarchy, Is.False, "An empty tab cannot be scrolled.");
                AssertGutterInk(camera, portrait, track, emptyFirst, false);
                Canvas.ForceUpdateCanvases();
                Color32[] emptySettled = SaveJournalPortrait(camera, portrait, panelRect,
                    "world-journal-portrait-empty-320x800.png", readPixelProof: true);
                if (emptyFirst != null)
                    CollectionAssert.AreEqual(emptySettled, emptyFirst, "The empty tab must be right on its first frame.");

                Assert.That(panel.Hide(), Is.True);
                Assert.That(panel.Show(RpgQuestJournalTab.FastTravelBeacons), Is.True);
                Color32[] reopenedFirst = SaveJournalPortrait(camera, portrait, panelRect,
                    "world-journal-portrait-reopen-first-render-320x800.png", readPixelProof: true);
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                Assert.That(track.gameObject.activeInHierarchy, Is.True, "The reopened list overflows immediately.");
                AssertGutterInk(camera, portrait, track, reopenedFirst, true);
                Canvas.ForceUpdateCanvases();
                Color32[] reopenedSettled = SaveJournalPortrait(camera, portrait, panelRect,
                    "world-journal-portrait-reopen-settled-320x800.png", readPixelProof: true);
                if (reopenedFirst != null)
                    CollectionAssert.AreEqual(reopenedSettled, reopenedFirst, "Reopening must render the final cue immediately.");
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(portrait);
                RenderTexture.ReleaseTemporary(desktop);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static void AssertGutterInk(Camera camera, RenderTexture portrait, RectTransform track,
            Color32[] pixels, bool expected)
        {
            if (pixels == null)
                return;

            var bounds = new Vector3[4];
            track.GetWorldCorners(bounds);
            Vector3 min = camera.WorldToViewportPoint(bounds[0]);
            Vector3 max = camera.WorldToViewportPoint(bounds[2]);
            int xMin = Mathf.Max(0, Mathf.CeilToInt(min.x * portrait.width));
            int xMax = Mathf.Min(portrait.width, Mathf.FloorToInt(max.x * portrait.width));
            int yMin = Mathf.Max(0, Mathf.CeilToInt(min.y * portrait.height));
            int yMax = Mathf.Min(portrait.height, Mathf.FloorToInt(max.y * portrait.height));
            Assert.That(xMax - xMin, Is.GreaterThan(0), "Sample the rendered cue's actual gutter.");
            Assert.That(yMax - yMin, Is.GreaterThan(0));
            int gold = 0;
            for (int iy = yMin; iy < yMax; iy++)
            for (int ix = xMin; ix < xMax; ix++)
            {
                Color32 pixel = pixels[iy * portrait.width + ix];
                if (pixel.r >= 140 && pixel.r >= pixel.g + 12 && pixel.g >= pixel.b + 25)
                    gold++;
            }
            if (expected)
                Assert.That(gold, Is.GreaterThan(0), "The first frame must draw the gold thumb.");
            else
                Assert.That(gold, Is.Zero, "The empty tab's first frame must not draw the stale thumb.");
        }

        private static Color32[] SaveJournalPortrait(Camera camera, RenderTexture portrait, RectTransform panel,
            string fileName = "world-journal-portrait-320x800.png", bool readPixelProof = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return null;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            var active = RenderTexture.active;
            var pixels = new Texture2D(portrait.width, portrait.height, TextureFormat.RGB24, false);
            try
            {
                camera.Render();
                var bounds = new Vector3[4];
                panel.GetWorldCorners(bounds);
                var lower = camera.WorldToViewportPoint(bounds[0]);
                var upper = camera.WorldToViewportPoint(bounds[2]);
                Assert.That(lower.x, Is.GreaterThanOrEqualTo(0f));
                Assert.That(upper.x, Is.LessThanOrEqualTo(1f));
                Assert.That(lower.y, Is.GreaterThanOrEqualTo(0f));
                Assert.That(upper.y, Is.LessThanOrEqualTo(1f));
                RenderTexture.active = portrait;
                pixels.ReadPixels(new Rect(0f, 0f, portrait.width, portrait.height), 0, 0);
                pixels.Apply();
                var center = pixels.GetPixel(160, 400);
                Assert.That(center.r + center.g + center.b, Is.GreaterThan(0.05f),
                    "The portrait evidence must contain the live journal, not a black render target.");
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, fileName),
                    pixels.EncodeToPNG());
                return readPixelProof ? pixels.GetPixels32() : null;
            }
            finally
            {
                RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }

        [Test]
        public void JournalFocusRevealsOffscreenQuestAndSurvivesTrackingRefresh()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.MineCamp);
            var events = EventSystem.current != null ? EventSystem.current : root.AddComponent<EventSystem>();
            var previous = events.currentSelectedGameObject;
            try
            {
                panel = new RpgMapQuestJournalPanel(root.transform, tracker);
                Assert.That(panel.Show(), Is.True);
                var scroll = panel.RootObject.GetComponentInChildren<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                scroll.verticalNormalizedPosition = 1f;
                var oldRow = (RectTransform)scroll.content.GetChild(scroll.content.childCount - 1);
                string rowName = oldRow.name;
                string quest = rowName.Substring("QuestRow_".Length);
                var oldButton = oldRow.Find("ActionButton").GetComponent<Button>();
                Assert.That(RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, oldRow).min.y,
                    Is.LessThan(scroll.viewport.rect.yMin - 1f), "The final quest begins below the viewport.");

                events.SetSelectedGameObject(oldButton.gameObject);
                AssertRowVisible(scroll, oldRow);
                Assert.That(tracker.TrackedQuestId, Is.Not.EqualTo(quest), "Focusing a row is not submitting it.");
                oldButton.onClick.Invoke();
                Assert.That(tracker.TrackedQuestId, Is.EqualTo(quest));
                var newRow = (RectTransform)scroll.content.Find(rowName);
                Assert.That(newRow, Is.Not.Null);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(newRow.Find("ActionButton").gameObject));
                AssertRowVisible(scroll, newRow);

                var first = (RectTransform)scroll.content.GetChild(0);
                events.SetSelectedGameObject(first.Find("ActionButton").gameObject);
                AssertRowVisible(scroll, first);
            }
            finally
            {
                if (events != null)
                    events.SetSelectedGameObject(previous);
            }
        }

        private static void AssertRowVisible(ScrollRect scroll, RectTransform row)
        {
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, row);
            Assert.That(b.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin - 0.5f));
            Assert.That(b.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 0.5f));
        }

        [Test]
        public void JournalDisabledCanvasRejectsTrackingTabsAndTravelUntilRestored()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.MineCamp);
            int tracked = 0;
            int travelled = 0;
            string destination = null;
            Vector2Int destinationTile = default;
            panel = new RpgMapQuestJournalPanel(root.transform, tracker,
                onFastTravelRequested: (id, tile) =>
                {
                    travelled++;
                    destination = id;
                    destinationTile = tile;
                },
                onTrackedQuestChanged: id => tracked++);

            const string questId = "q.mc.inspect-main-pump";
            const string markerId = "mc.main-pump-hall";
            Button RowButton(string name) => panel.RootObject.transform
                .Find("JournalPanel/Rows/Content/" + name + "/ActionButton").GetComponent<Button>();

            Assert.IsTrue(panel.Show());
            var canvas = panel.RootObject.GetComponent<Canvas>();
            var track = RowButton("QuestRow_" + questId);
            var beaconTab = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_FastTravelBeacons")
                .GetComponent<Button>();
            var activeTab = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_ActiveQuests")
                .GetComponent<Button>();
            string initialTracked = tracker.TrackedQuestId;
            string summary = panel.BodySummaryText;
            int rows = panel.DisplayedRowCount;

            canvas.enabled = false;
            Assert.IsTrue(track.IsInteractable());
            track.onClick.Invoke();
            beaconTab.onClick.Invoke();
            Assert.IsFalse(panel.TryClickTrackQuest(questId));
            Assert.AreEqual(0, tracked);
            Assert.AreEqual(initialTracked, tracker.TrackedQuestId);
            Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
            Assert.AreEqual(rows, panel.DisplayedRowCount);
            Assert.AreEqual(summary, panel.BodySummaryText);

            canvas.enabled = true;
            track.onClick.Invoke();
            Assert.AreEqual(1, tracked);
            Assert.AreEqual(questId, tracker.TrackedQuestId);
            Assert.IsTrue(tracker.TryAdvanceQuest(questId, 2));

            // Programmatic tab selection and refresh are not player input.
            canvas.enabled = false;
            Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.FastTravelBeacons));
            var travel = RowButton("BeaconRow_" + markerId);
            Assert.IsTrue(travel.IsInteractable());
            travel.onClick.Invoke();
            activeTab.onClick.Invoke();
            Assert.IsFalse(panel.TryClickFastTravel(markerId));
            Assert.AreEqual(0, travelled);
            Assert.IsNull(destination);
            Assert.AreEqual(RpgQuestJournalTab.FastTravelBeacons, panel.CurrentTab);
            Assert.AreEqual(5, panel.DisplayedRowCount);

            canvas.enabled = true;
            travel.onClick.Invoke();
            Assert.AreEqual(1, travelled);
            Assert.AreEqual(markerId, destination);
            Assert.AreEqual(new Vector2Int(1720, 1080), destinationTile);
            activeTab.onClick.Invoke();
            Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
            Assert.AreEqual(tracker.TotalQuestCount - 1, panel.DisplayedRowCount);
        }

        [Test]
        public void JournalRejectsHiddenDisabledRetiredAndDisposedButtonEvents()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.MineCamp);
            int tracked = 0;
            int travelled = 0;
            panel = new RpgMapQuestJournalPanel(root.transform, tracker,
                onFastTravelRequested: (id, tile) => travelled++,
                onTrackedQuestChanged: id => tracked++);

            const string questId = "q.mc.inspect-main-pump";
            const string markerId = "mc.main-pump-hall";
            Button RowButton(string name) => panel.RootObject.transform
                .Find("JournalPanel/Rows/Content/" + name + "/ActionButton").GetComponent<Button>();

            Assert.IsFalse(panel.TryClickTrackQuest(questId));
            Assert.IsTrue(panel.Show());
            var retiredTrack = RowButton("QuestRow_" + questId).onClick;
            var tabEvent = panel.RootObject.transform.Find("JournalPanel/TabBar/Tab_FastTravelBeacons")
                .GetComponent<Button>().onClick;
            panel.Hide();
            retiredTrack.Invoke();
            tabEvent.Invoke();
            Assert.IsFalse(panel.TryClickTrackQuest(questId));
            Assert.AreEqual(RpgQuestJournalTab.ActiveQuests, panel.CurrentTab);
            Assert.AreEqual(0, tracked);

            panel.Show();
            retiredTrack.Invoke();
            var currentTrack = RowButton("QuestRow_" + questId);
            currentTrack.interactable = false;
            currentTrack.onClick.Invoke();
            Assert.IsFalse(panel.TryClickTrackQuest(questId));
            Assert.AreEqual(0, tracked);
            currentTrack.interactable = true;
            Assert.IsTrue(panel.TryClickTrackQuest(questId));
            Assert.AreEqual(1, tracked);
            Assert.AreEqual(questId, tracker.TrackedQuestId);

            Assert.IsTrue(tracker.TryAdvanceQuest(questId, 2));
            Assert.IsTrue(panel.SetTab(RpgQuestJournalTab.FastTravelBeacons));
            var retiredTravel = RowButton("BeaconRow_" + markerId).onClick;
            panel.Refresh();
            retiredTravel.Invoke();
            Assert.AreEqual(0, travelled);
            Assert.IsTrue(panel.TryClickFastTravel(markerId));
            Assert.AreEqual(1, travelled);

            var hiddenTravel = RowButton("BeaconRow_" + markerId).onClick;
            panel.Hide();
            hiddenTravel.Invoke();
            Assert.IsFalse(panel.TryClickFastTravel(markerId));
            Assert.AreEqual(1, travelled);

            panel.Show();
            var disposedTravel = RowButton("BeaconRow_" + markerId).onClick;
            panel.Dispose();
            disposedTravel.Invoke();
            tabEvent.Invoke();
            Assert.AreEqual(1, travelled);
        }

        [Test]
        public void JournalFiltersActiveCompletedQuestsTracksObjectivesAndGatesFastTravelButtons()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.MineCamp);
            string lastTracked = null;
            string lastFastTravelId = null;
            Vector2Int lastFastTravelTile = default;

            panel = new RpgMapQuestJournalPanel(
                root.transform,
                tracker,
                onFastTravelRequested: (id, tile) =>
                {
                    lastFastTravelId = id;
                    lastFastTravelTile = tile;
                },
                onTrackedQuestChanged: qid => lastTracked = qid);

            Assert.That(panel.IsVisible, Is.False);
            Assert.That(panel.Show(RpgQuestJournalTab.ActiveQuests), Is.True);
            Assert.That(panel.IsVisible, Is.True);
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(tracker.TotalQuestCount));

            // Click to track an active landmark quest.
            Assert.That(panel.TryClickTrackQuest("q.mc.inspect-main-pump"), Is.True);
            Assert.That(lastTracked, Is.EqualTo("q.mc.inspect-main-pump"));
            Assert.That(tracker.TrackedQuestId, Is.EqualTo("q.mc.inspect-main-pump"));

            // Complete that quest and verify it moves from Active to Completed tab.
            Assert.That(tracker.TryAdvanceQuest("q.mc.inspect-main-pump", 2), Is.True);
            panel.Refresh();
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(tracker.TotalQuestCount - 1));
            Assert.That(panel.SetTab(RpgQuestJournalTab.CompletedQuests), Is.True);
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(1));
            Assert.That(panel.TryClickTrackQuest("q.mc.inspect-main-pump"), Is.False);

            // Fast-travel tab allows clicking only discovered beacons.
            Assert.That(panel.SetTab(RpgQuestJournalTab.FastTravelBeacons), Is.True);
            Assert.That(panel.DisplayedRowCount, Is.EqualTo(5));
            Assert.That(panel.TryClickFastTravel("mc.south-gate"), Is.False);
            Assert.That(panel.TryClickFastTravel("mc.main-pump-hall"), Is.True);
            Assert.That(lastFastTravelId, Is.EqualTo("mc.main-pump-hall"));
            Assert.That(lastFastTravelTile, Is.EqualTo(new Vector2Int(1720, 1080)));

            Assert.That(panel.Hide(), Is.True);
            Assert.That(panel.IsVisible, Is.False);
            panel.Dispose();
            Assert.That(panel.IsDisposed, Is.True);
            Assert.That(panel.Show(), Is.False);
        }
    }
}
