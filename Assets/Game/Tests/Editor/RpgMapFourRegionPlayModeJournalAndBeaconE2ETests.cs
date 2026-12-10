using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeJournalAndBeaconE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerQuestJournalTrackingAndBeaconModalExclusivity()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionJournalBeacon_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var session = ctrl.Bootstrapper.Driver.Facade.Session;
                    var worldHost = session.Host;
                    var tracker = worldHost.Tracker;
                    var journal = session.JournalPanel;
                    Assert.IsNotNull(journal, spec.MapId.ToString());

                    // Discover one walkable beacon explicitly; a new region need not start with one unlocked.
                    string beaconId = null;
                    Vector2Int beaconTile = default;
                    foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(spec.MapId))
                    {
                        if (!marker.SupportsFastTravel ||
                            !worldHost.Layout.IsWalkable(marker.Tile.x, marker.Tile.y, worldHost.IronGateOpen))
                            continue;
                        beaconId = marker.Id;
                        beaconTile = marker.Tile;
                        break;
                    }
                    Assert.IsNotNull(beaconId, spec.MapId.ToString());
                    if (!tracker.IsMarkerDiscovered(beaconId))
                        Assert.IsTrue(tracker.TryDiscoverMarker(beaconId), spec.MapId.ToString());

                    // 1. Open QuestJournal via hotkey and locate the active JournalPanel opened by MenuRouter.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.QuestJournal
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    // The bootstrapper owns a separate world root; the journal is not
                    // a descendant of the controller's own menu UI root.
                    Transform journalPanel = journal.RootObject.transform.Find("JournalPanel");
                    Assert.IsNotNull(journalPanel, spec.MapId.ToString());
                    Assert.IsTrue(journalPanel.gameObject.activeInHierarchy, spec.MapId.ToString());

                    Transform rowsContent = journalPanel.Find("Rows/Content");
                    Assert.IsNotNull(rowsContent, spec.MapId.ToString());

                    FindInteractableRow(rowsContent, "QuestRow_", out string questId, out Button trackBtn);
                    Assert.IsNotNull(trackBtn, spec.MapId.ToString());
                    trackBtn.onClick.Invoke();
                    Assert.AreEqual(questId, tracker.TrackedQuestId, spec.MapId.ToString());

                    // 2. Switch to FastTravelBeacons tab inside QuestJournal and click an interactable beacon row.
                    var beaconTabBtn = journalPanel.Find("TabBar/Tab_FastTravelBeacons").GetComponent<Button>();
                    Assert.IsNotNull(beaconTabBtn, spec.MapId.ToString());
                    beaconTabBtn.onClick.Invoke();

                    Transform travelAction = rowsContent.Find("BeaconRow_" + beaconId + "/ActionButton");
                    Assert.IsNotNull(travelAction, spec.MapId.ToString());
                    Button travelBtn = travelAction.GetComponent<Button>();
                    Assert.IsNotNull(travelBtn, spec.MapId.ToString());
                    Assert.IsTrue(travelBtn.IsInteractable(), spec.MapId.ToString());
                    travelBtn.onClick.Invoke();
                    Assert.AreEqual(beaconTile, worldHost.CurrentTile, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.IsFalse(journal.IsVisible, spec.MapId.ToString());

                    // A successful warp closes the journal. Reopen it to actually
                    // exercise mutual exclusion rather than switching from None.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.QuestJournal
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.QuestJournal, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    // 3. Switch to FastTravelBeacons modal via hotkey, verify QuestJournal hides, then close.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.FastTravelBeacons
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.FastTravelBeacons, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.IsFalse(journalPanel.gameObject.activeInHierarchy, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        [UnityTest]
        public IEnumerator TrackingQuestBuildsOneSkinnedJournalRowSet()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var host = new GameObject("Live journal first-frame evidence");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.MineCamp,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.ProcessInputFrame(new RpgMapInputFrame
                    { RequestedModalToggle = RpgMapModalKind.QuestJournal }, 0f);
                var session = ctrl.Bootstrapper.Driver.Facade.Session;
                var journal = session.JournalPanel;
                Assert.That(journal.IsVisible, Is.True);
                Transform card = journal.RootObject.transform.Find("JournalPanel");
                RpgMapPlayModeControllerTests.AssertSkinDecoration(card, RpgLiveUiArtSkinOverhaul.PanelFrameName);
                var tab = card.Find("TabBar/Tab_ActiveQuests");
                RpgMapPlayModeControllerTests.AssertSkinDecoration(tab, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                var viewport = card.Find("Rows");
                Assert.That(viewport.GetComponent<Image>().sprite, Is.Null);
                Assert.That(viewport.GetComponent<Image>().raycastTarget, Is.True);
                var rows = viewport.Find("Content");
                FindInteractableRow(rows, "QuestRow_", out string quest, out Button previous);
                Assert.That(previous, Is.Not.Null);
                RpgMapPlayModeControllerTests.AssertSkinDecoration(previous.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);

                int rowCount = journal.DisplayedRowCount;
                int childrenBeforeTrack = rows.childCount;
                previous.onClick.Invoke();
                Assert.That(session.Host.Tracker.TrackedQuestId, Is.EqualTo(quest));
                Assert.That(previous.gameObject.activeInHierarchy, Is.False);
                Assert.That(rows.childCount - childrenBeforeTrack, Is.EqualTo(rowCount),
                    "Deferred destruction leaves retired rows under Content until the frame ends. Tracking creates one replacement set.");
                FindInteractableRow(rows, "QuestRow_", out string rebuiltQuest, out Button current);
                Assert.That(current, Is.Not.Null);
                Assert.That(rebuiltQuest, Is.EqualTo(quest));
                Assert.That(current.GetComponentInChildren<Text>().text, Is.EqualTo("追踪中"));
                RpgMapPlayModeControllerTests.AssertSkinDecoration(current.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                EchoWellSmokeHost.CaptureStoryCanvas(journal.RootObject.GetComponent<Canvas>(), "world-journal-tracked-first-frame");
            }
            finally
            {
                ctrl.Shutdown();
                Object.Destroy(host);
            }

            yield return new ExitPlayMode();
        }

        private static void FindInteractableRow(
            Transform content,
            string prefix,
            out string id,
            out Button actionButton)
        {
            id = null;
            actionButton = null;
            for (int i = 0; i < content.childCount; i++)
            {
                var child = content.GetChild(i);
                if (!child.gameObject.activeInHierarchy || !child.name.StartsWith(prefix))
                    continue;
                var btnTransform = child.Find("ActionButton");
                if (btnTransform == null)
                    continue;
                var btn = btnTransform.GetComponent<Button>();
                if (btn != null && btn.IsInteractable())
                {
                    id = child.name.Substring(prefix.Length);
                    actionButton = btn;
                    return;
                }
            }
        }
    }
}
