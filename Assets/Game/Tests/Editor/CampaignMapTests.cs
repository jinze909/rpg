using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class CampaignMapTests
    {
        [UnityTest]
        public IEnumerator CampaignJourneyOpensAfterDawnAndReturnsToTheSameLedger()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return TravelAfterReload();
            yield return new ExitPlayMode();
        }

        private static IEnumerator TravelAfterReload()
        {
            var input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Campaign journey");
            M06MineCampSceneHost scene = null;
            try
            {
                var kb = InputSystem.AddDevice<Keyboard>();
                var pad = InputSystem.AddDevice<Gamepad>();
                RpgInputAdapter.EnsureEventSystem(root.transform);
                RpgInputAdapter.SetUiContext();
                var facts = ReturnStoryResumeTests.SeedRollCall();
                int Read(string key) => facts.TryGetValue(key, out int value) ? value : 0;
                void Write(string key, int value) => facts[key] = value;
                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(Read, Write), Is.True);
                ReturnStoryResumeTests.PayWorkshopDeposit(Read, Write);
                int exits = 0;
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, Read, Write, () => exits++, out scene), Is.True);
                yield return null;
                yield return null;
                var entry = scene.ActiveCampaignEntry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger.DepartureButton, Is.Not.Null);
                ledger.DepartureButton.onClick.Invoke();
                Assert.That(entry.ActiveMap, Is.Null);
                Assert.That(entry.DawnNotice, Is.Not.Null);
                Assert.That(Read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero);
                entry.DawnNotice.AcknowledgeButton.onClick.Invoke();
                Assert.That(entry.DawnNotice, Is.Null);
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                var before = new Dictionary<string, int>(facts);
                ledger.DepartureButton.onClick.Invoke();
                var map = entry.ActiveMap;
                Assert.That(map, Is.Not.Null);
                yield return null; // Start must not bootstrap the standalone save slots.
                Assert.That(map.IsInitialized, Is.True);
                Assert.That(map.SaveSlotManager, Is.Null);
                Assert.That(ledger.Panel.gameObject.activeInHierarchy, Is.False);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                var route = map.CampaignRoute;
                CaptureRoute(route.Hud);
                var left = new RpgMapInputFrame { Move = Vector2.left };
                Vector2 origin = route.Position;
                map.ProcessInputFrame(left, 0.5f);
                Assert.That(route.Position.x, Is.LessThan(origin.x));
                foreach (var cancel in new UnityEngine.InputSystem.Controls.ButtonControl[]
                    { kb.escapeKey, pad.buttonEast })
                {
                    yield return null;
                    // The fixture queues events in Play Mode. Pump the
                    // device once before the manual story tick, in the same
                    // update in which UI Cancel.WasPressedThisFrame is true.
                    input.Press(cancel);
                    InputSystem.Update();
                    Assert.That(cancel.isPressed, Is.True, cancel.path);
                    scene.Tick(0.016f);
                    Assert.That(scene.IsPaused, Is.True, cancel.path);
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                    Vector2 stopped = route.Position;
                    map.ProcessInputFrame(left, 0.5f);
                    Assert.That(route.Position, Is.EqualTo(stopped));
                    input.Release(cancel);
                    InputSystem.Update();
                    yield return null;
                    root.GetComponentsInChildren<Button>().Single(b =>
                        b.name == "Story pause continue").onClick.Invoke();
                    Assert.That(scene.IsPaused, Is.False);
                    Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                }

                // The inlet blocks a straight dash. Take the northern bridge.
                map.ProcessInputFrame(left, 3f);
                Assert.That(route.Position.x, Is.GreaterThanOrEqualTo(40f));
                map.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.up }, 0.5f);
                map.ProcessInputFrame(left, 5.25f);
                map.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.down }, 0.5f);
                Assert.That(route.AtFerry, Is.True, route.Position.ToString());
                Vector2Int tile = Vector2Int.FloorToInt(route.Position);
                route.Hud.ReturnButton.onClick.Invoke();
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(entry.CommandHub.LedgerHost.ActiveView, Is.SameAs(ledger));
                Assert.That(ledger.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(exits, Is.Zero);
                Assert.That(facts.Where(kv => kv.Key != "rpg.story.map.white-reed.footing"),
                    Is.EquivalentTo(before));
                yield return null;
                Assert.That(map == null, Is.True);
                ledger.DepartureButton.onClick.Invoke();
                Assert.That(Vector2Int.FloorToInt(entry.ActiveMap.CampaignRoute.Position), Is.EqualTo(tile));
                Assert.That(entry.TryStartNewVoyageReset(), Is.True);
                Assert.That(entry.ActiveMap, Is.Null);
                Assert.That(Read("rpg.story.map.white-reed.footing"), Is.Zero);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.False);
            }
            finally
            {
                scene?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                Object.Destroy(root);
                input.TearDown();
            }
        }

        private static void CaptureRoute(RpgCampaignMapHud hud)
        {
            foreach (var code in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                RpgUiLocalization.SetLanguage(code);
                foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1260, 540),
                             new Vector2Int(720, 540), new Vector2Int(320, 800) })
                {
                    hud.LayoutForViewportAspect((float)size.x / size.y);
                    hud.WorldCamera.Render();
                    string lang = code == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas,
                        $"campaign-map-{size.x}x{size.y}-{lang}", size.x, size.y);
                }
            }
        }
    }
}
