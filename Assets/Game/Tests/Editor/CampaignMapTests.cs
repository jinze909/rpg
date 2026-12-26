using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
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

        [UnityTest]
        public IEnumerator WhiteReedReturnButtonNamesTheMissedShowInBothLanguages()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return CheckWhiteReedReturnLabel();
            yield return new ExitPlayMode();
        }

        private static IEnumerator CheckWhiteReedReturnLabel()
        {
            var input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed missed-show return label");
            ReturnWhiteReedDetour detour = null;
            try
            {
                InputSystem.AddDevice<Keyboard>();
                RpgInputAdapter.EnsureEventSystem(root.transform);
                RpgInputAdapter.SetUiContext();
                var values = new Dictionary<string, int>();
                int Read(string key) => values.TryGetValue(key, out int value) ? value : 0;
                void Write(string key, int value) => values[key] = value;

                bool wentOn = false;
                detour = ReturnWhiteReedDetour.TryOffer(root.transform, Read, Write, () => wentOn = true);
                Assert.That(detour, Is.Not.Null);
                Assert.That(detour.Card, Is.Not.Null);
                detour.Card.Choice(ReturnWhiteReedDetour.GoChoice).onClick.Invoke();
                yield return null;
                Assert.That(detour.Map, Is.Not.Null);

                var map = detour.Map;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                Text returnLabel = hud.ReturnButton.GetComponentInChildren<Text>(true);

                // Follow the actual walkable bridge before approaching the
                // troupe's stage door; do not call the HUD's internal stop API.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.Position.y >= 20.5f, 0.75f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.left },
                    () => route.Position.x <= 22.5f, 8f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.AtWhiteReedTroupe, 2.5f);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.True,
                    "The real stage-door trigger offers the backstage stop.");

                // The playbill's road is the evening road: a dusk wash over
                // every prop and actor, lamps above it, the stage lit.
                RpgCampaignEvening evening = route.Evening;
                Assert.That(evening, Is.Not.Null, "The road after the playbill is at dusk.");
                Assert.That(evening.Wash.sortingOrder, Is.GreaterThan(RpgMapDecorRenderer.SortingOrderFor(0)),
                    "The wash covers every y-sorted prop and actor.");
                Assert.That(evening.Lamps.Count, Is.GreaterThanOrEqualTo(3));
                Assert.That(evening.Lamps.All(lamp => lamp.sortingOrder > evening.Wash.sortingOrder), Is.True);
                var stage = new Vector2(RpgCampaignRoute.StageDoor.x + 1f, RpgCampaignRoute.StageDoor.y + 1.6f);
                Assert.That(evening.Lamps.Any(lamp =>
                    Vector2.Distance(lamp.transform.localPosition, stage) < 0.5f), Is.True, "The stage is lit.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-white-reed-dusk-stage-zh", 960, 540);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(returnLabel.text, Is.EqualTo("返回主线（错过今晚的戏）"),
                    "The stop-state button keeps the one-night deadline visible.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(returnLabel.text, Is.EqualTo("Return (Miss Tonight's Show)"));

                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.down },
                    () => !hud.InvestigateButton.gameObject.activeSelf, 2.5f);
                // One stray press must not leave this road (missing the show
                // is final), but a keyboard or controller player still needs a
                // way off it: two presses away from the stage door.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(returnLabel.text, Does.StartWith("返回主线（错过今晚的戏）").And.Contain("连按两下"),
                    "The idle prompt keeps the one-night deadline visible.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(returnLabel.text, Does.StartWith("Return (Miss Tonight's Show)").And.EndWith("/ A twice"));

                var press = new RpgMapInputFrame { InteractPressed = true };
                map.ProcessInputFrame(press, 1f / 30f);
                Assert.That(wentOn, Is.False, "One press only arms Return.");
                Assert.That(detour.Map, Is.Not.Null);
                Assert.That(returnLabel.text, Does.StartWith("Press ").And.Contain("again"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(returnLabel.text, Does.StartWith("再按一下"));
                map.ProcessInputFrame(press, 1f / 30f);
                Assert.That(wentOn, Is.True, "The second press goes on to Lu Jun, missing the show.");
            }
            finally
            {
                detour?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                Object.Destroy(root);
                input.TearDown();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator WhiteReedRoadAfterTheShowLeavesOnOnePressWithAPlainReturn()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return CheckWhiteReedAfterTheShow();
            yield return new ExitPlayMode();
        }

        // Found by the gamepad playthrough: after the show the player chose
        // 回到白苇平原, and the road still read "miss tonight's show" and
        // would not let one press of A leave it.
        private static IEnumerator CheckWhiteReedAfterTheShow()
        {
            var input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed after the show");
            ReturnWhiteReedDetour detour = null;
            try
            {
                InputSystem.AddDevice<Keyboard>();
                RpgInputAdapter.EnsureEventSystem(root.transform);
                RpgInputAdapter.SetUiContext();
                var values = new Dictionary<string, int>();
                int Read(string key) => values.TryGetValue(key, out int value) ? value : 0;
                void Write(string key, int value) => values[key] = value;

                bool wentOn = false;
                detour = ReturnWhiteReedDetour.TryOffer(root.transform, Read, Write, () => wentOn = true);
                detour.Card.Choice(ReturnWhiteReedDetour.GoChoice).onClick.Invoke();
                yield return null;
                var map = detour.Map;
                var route = map.CampaignRoute;
                Text returnLabel = route.Hud.ReturnButton.GetComponentInChildren<Text>(true);
                Assert.That(route.NothingLeftToMiss, Is.Not.Null, "The road knows when the show is over.");
                Assert.That(route.NothingLeftToMiss(), Is.False, "Before the show there is something to miss.");

                // The show settled (as the backstage story records it).
                route.NothingLeftToMiss = () => true;
                var still = new RpgMapInputFrame();
                map.ProcessInputFrame(still, 1f / 30f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(returnLabel.text, Does.StartWith("返回主线").And.Not.Contain("错过").And.Not.Contain("连按两下"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(returnLabel.text, Does.StartWith("Return").And.Not.Contain("Miss").And.Not.Contain("twice"));
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 1f / 30f);
                Assert.That(wentOn, Is.True, "After the show one press of A goes on to Lu Jun.");
            }
            finally
            {
                detour?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                Object.Destroy(root);
                input.TearDown();
            }
            yield return null;
        }

        // After the notice the day quay walk goes on to Qi Que; Aunt Jiang's
        // gate leaves it for the story ledger (and its departure). In play
        // mode the walk hands off on its next Update.
        private static IEnumerator WalkFromTheQuayToTheLedger(M06MineCampSceneHost scene)
        {
            M08LinchaoNightTown town = scene.ActiveNightTown;
            Assert.That(town, Is.Not.Null);
            Assert.That(town.IsAfterNotice, Is.True);
            Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.LedgerSpot), Is.True);
            Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
            for (int i = 0; i < 10 && scene.ActiveNightTown != null; i++)
            {
                yield return null;
                scene.Tick(0.016f);
            }
            Assert.That(scene.ActiveNightTown, Is.Null, "Aunt Jiang's gate leaves the town for the ledger.");
            Assert.That(scene.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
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
                // Daybreak and the first notice are walked in the night town
                // (M08LinchaoNightTownLoopTests); after the notice the day
                // quay walk leaves for the ledger at Aunt Jiang's gate, and
                // the map leaves from that ledger. The ledger's
                // rest-until-dawn fallback, for a town that is lost, is
                // covered in M08LinchaoNightTownTests.
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, Read, Write), Is.True);
                int exits = 0;
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, Read, Write, () => exits++, out scene), Is.True);
                yield return null;
                yield return WalkFromTheQuayToTheLedger(scene);
                var entry = scene.ActiveCampaignEntry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(scene.ActiveNightTown, Is.Null);
                Assert.That(ledger, Is.Not.Null);
                Assert.That(ledger.DepartureButton, Is.Not.Null);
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
                Assert.That(route.Evening, Is.Null, "The daytime road has no dusk wash.");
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

        [UnityTest]
        public IEnumerator WhiteReedJourneyWritesOnlyChenYanAndReturnsThroughTheMap()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return InvestigateAfterReload();
            yield return new ExitPlayMode();
        }

        // Maki variables of the loaded Bootstrap scene, with every write
        // recorded so a journey can prove exactly which facts it saved.
        private sealed class CampaignRun
        {
            public readonly List<string> Writes = new List<string>();
            public M06MineCampSceneHost Scene;
            public ReturnCampaignEntryHost Entry => Scene.ActiveCampaignEntry;
            public int Read(string key) => Maki.Game.Variables.GetInt(key);
            public void Write(string key, int value)
            {
                Writes.Add(key);
                Maki.Game.Variables.Set(key, value);
            }
        }

        // Load Bootstrap (Single: anything created before is unloaded).
        private static IEnumerator LoadBootstrap()
        {
            EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((!Maki.Initialized || Maki.Game?.Variables == null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True);
        }

        // The post-workshop campaign: M07 returned, the deposit paid and the
        // first notice read, walked to the ledger the map leaves from (the
        // M09 berth table is next).
        private static IEnumerator ReachLedger(Transform root, CampaignRun run, bool taoJiRescued = false)
        {
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(run.Write), Is.True);
            ReturnStoryResumeTests.SeedVerifiedM06(run.Read, run.Write, M06RescuePlan.OfficialHandover);
            Assert.That(M07ExtractionFacts.TryRecord(ReturnStoryResumeTests.RecordFor(
                M06RescuePlan.OfficialHandover, M07LiangChoice.StayOnIsland, taoJiRescued, 120), run.Read, run.Write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(run.Read, run.Write), Is.True);
            ReturnStoryResumeTests.PayWorkshopDeposit(run.Read, run.Write);
            // The night town walks the player to the first notice; this
            // journey starts from the ledger the day quay leaves for.
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, run.Read, run.Write), Is.True);
            Assert.That(M06MineCampSceneHost.TryCreateResume(root,
                ReturnStoryResumePoint.CampaignEntry, run.Read, run.Write, () => { }, out run.Scene), Is.True);
            yield return WalkFromTheQuayToTheLedger(run.Scene);
            Assert.That(run.Scene.ActiveNightTown, Is.Null);
        }

        private static IEnumerator InvestigateAfterReload()
        {
            yield return LoadBootstrap();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed campaign");
            var run = new CampaignRun();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return ReachLedger(root.transform, run);
                var entry = run.Entry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                var writes = run.Writes;
                int Read(string key) => run.Read(key);
                writes.Clear();
                ledger.DepartureButton.onClick.Invoke();
                yield return null;

                var map = entry.ActiveMap;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                Assert.That(route.AtFerry, Is.False);
                Assert.That(route.HasTroupe, Is.False,
                    "The troupe played its one night between M02 and M03 (ST01PlaybillDetourTests).");
                // Take the southern bridge. The case is still hidden at midspan.
                map.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.down }, 0.5f);
                var west = new RpgMapInputFrame { Move = Vector2.left };
                map.ProcessInputFrame(west, 4f);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                map.ProcessInputFrame(west, 22f / 6f);
                map.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.up }, 0.5f);
                Assert.That(route.AtFerry, Is.True);
                Vector2 ferry = route.Position;
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                int invalidAvailabilityChecks = 0, invalidOpenAttempts = 0;
                foreach (string missing in new[] { "white-reed.Ferry", RC02JingwanIntakeVisit.WindowStop })
                {
                    var error = Assert.Throws<System.ArgumentException>(() => route.BindStop(
                        missing, "campaign.test.missing-stop",
                        () => { invalidAvailabilityChecks++; return true; },
                        () => { invalidOpenAttempts++; return null; }));
                    Assert.That(error.ParamName, Is.EqualTo("triggerId"));
                    Assert.That(error.Message, Does.Contain(missing));
                }
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True,
                    "Bad bindings must not hide the real ferry interaction.");
                Assert.That(invalidAvailabilityChecks, Is.Zero);
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-rc01-ferry-zh", 960, 540);
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase));
                Assert.That(invalidOpenAttempts, Is.Zero);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False);
                var view = entry.CommandHub.RosterHub.ActiveRC01Host.ActiveView;
                map.ProcessInputFrame(west, 1f);
                Assert.That(route.Position, Is.EqualTo(ferry));
                var storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                var backdrop = storyCanvas.GetComponentInChildren<RawImage>();
                Assert.That(backdrop.uvRect.yMax, Is.EqualTo(1f).Within(0.001f));
                Assert.That(backdrop.uvRect.width, Is.EqualTo(1f).Within(0.001f));
                Assert.That(hud.WorldCamera.aspect * backdrop.uvRect.width / backdrop.uvRect.height,
                    Is.EqualTo(960f / (540f - 274f)).Within(0.01f), "The dock keeps square pixels above the dialogue.");
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc01-flatbread-zh", 960, 540);

                ReadThenChoose(view, view.WristScarButton);
                ReadThenChoose(view, view.DoughTuneButton);
                ReadThenChoose(view, view.ShrineTabletButton);
                ReadThenChoose(view, view.ConfrontButton);
                ReadThenChoose(view, view.TalkLinSuButton);
                ReadThenChoose(view, view.TalkQiuniangButton);
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.RosterDecision));
                Assert.That(writes, Is.Empty, "Investigating is not a roster decision.");
                ReadThenChoose(view, view.NewReturneeNameButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas,
                    "campaign-rc01-chen-yan-consent-zh", 960, 540);
                ReadThenChoose(view, view.ConfirmChenYanButton);
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.AwaitingRegistration));
                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.LinSuConsent));
                Assert.That(Read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                Assert.That(Read(RC01ChenYanFacts.LinSuNewNameConsentKey), Is.Zero);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("林素"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas,
                    "campaign-rc01-registration-lin-su-zh", 960, 540);
                ReadThenChoose(view, view.RegistrationAgreeButton);

                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.QiuniangConsent));
                Assert.That(Read(RC01ChenYanFacts.LinSuNewNameConsentKey), Is.EqualTo(1));
                Assert.That(Read(RC01ChenYanFacts.QiuniangNewNameConsentKey), Is.Zero);
                Assert.That(Read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("秋娘"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas,
                    "campaign-rc01-registration-qiuniang-zh", 960, 540);
                ReadThenChoose(view, view.RegistrationAgreeButton);

                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.AuthorityApproval));
                Assert.That(Read(RC01ChenYanFacts.QiuniangNewNameConsentKey), Is.EqualTo(1));
                Assert.That(Read(RC01ChenYanFacts.AuthorityNewNameApprovalKey), Is.Zero);
                Assert.That(Read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                foreach (var locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    string lang = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (int height in new[] { 800, 568 })
                    {
                        hud.LayoutCaseForViewportAspect(view, 320f / height);
                        hud.WorldCamera.Render();
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Does.Contain(lang == "zh" ? "伊蕾" : "Yi Lei"));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(38));
                        var button = view.RegistrarYiLeiButton;
                        Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.True);
                        Assert.That(((RectTransform)button.transform).rect.height * 320f / 960f,
                            Is.GreaterThanOrEqualTo(44f));
                        var label = button.GetComponentInChildren<Text>(true);
                        Assert.That(label.resizeTextForBestFit, Is.False);
                        Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                        string width = height == 800 ? "portrait" : "short";
                        RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas,
                            $"campaign-rc01-registration-authority-{width}-{lang}", 320, height);
                    }
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                hud.WorldCamera.Render();
                ReadThenChoose(view, view.RegistrarYiLeiButton);
                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.Approved));
                Assert.That(Read(RC01ChenYanFacts.AuthorityNewNameApprovalKey), Is.EqualTo((int)RC01Registrar.YiLei));
                Assert.That(Read(RC01ChenYanFacts.ConfirmedKey), Is.Zero,
                    "The registrar's approval is not the roster commit.");
                ReadThenChoose(view, view.RecheckRegistrationButton);
                Assert.That(view.IsDisposed, Is.False, "The farewell must be readable after commit.");
                Assert.That(RC01ChenYanFacts.TryRead(Read, out RC01ChenYanRecord? result), Is.True);
                Assert.That(result.HasValue, Is.True);
                Assert.That(result.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.IssueNewReturneeName));
                Assert.That(result.Value.CluesFound, Is.EqualTo(RC01FerryClues.All));
                Assert.That(result.Value.TalkOrder, Is.EqualTo(RC01TalkOrder.LinSuFirst));
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("批文到了").And.Contain("写下他的新名字"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc01-farewell-zh", 960, 540);
                ReadThenChoose(view, view.ReturnToFerryButton);
                yield return null;
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.True);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(route.Position, Is.EqualTo(ferry));
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                Assert.That(writes, Is.EquivalentTo(new[]
                {
                    RC01ChenYanFacts.PendingCluesMaskKey, RC01ChenYanFacts.PendingTalkOrderKey,
                    RC01ChenYanFacts.PendingOutcomeKey, RC01ChenYanFacts.ChenYanNewNameConsentKey,
                    RC01ChenYanFacts.LinSuNewNameConsentKey, RC01ChenYanFacts.QiuniangNewNameConsentKey,
                    RC01ChenYanFacts.AuthorityNewNameApprovalKey,
                    RC01ChenYanFacts.ApprovalSignatureKey, RC01ChenYanFacts.PendingSignatureKey,
                    RC01ChenYanFacts.CluesMaskKey, RC01ChenYanFacts.TalkOrderKey,
                    RC01ChenYanFacts.OutcomeKey,
                    RC01ChenYanFacts.LinSuNoteKey, RC01ChenYanFacts.ConfirmedKey
                }), "Each RC-01 key exactly once, including the commit marker. No unrelated writes.");
                writes.Clear();
                hud.ReturnButton.onClick.Invoke();
                Assert.That(writes, Is.EquivalentTo(new[] { "rpg.story.map.white-reed.footing" }));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                    Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                Assert.That(entry.TryBuildProgressSnapshot(out var snapshot), Is.True);
                Assert.That(snapshot.SettledRosterCaseCount, Is.EqualTo(1));
                Assert.That(snapshot.RC01State, Is.EqualTo(ReturnRosterCaseState.Settled));
                ledger.DepartureButton.onClick.Invoke();
                Assert.That(entry.ActiveMap.CampaignRoute.AtFerry, Is.True);
                Assert.That(entry.ActiveMap.CampaignRoute.Hud.InvestigateButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                run.Scene?.Dispose();
                Object.Destroy(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        [UnityTest]
        public IEnumerator WhiteReedHillPathPlaysTheThirdSquadAndWritesOnlyItsResolution()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return ClimbTheHillPathAfterReload(guardSalt: false);
            yield return new ExitPlayMode();
        }

        // RC05-SKIRMISH-001: the ORK fight at the standoff, fought on the
        // west road itself, hands the screen from the case to the battle
        // panel and back, with the road frozen underneath.
        [UnityTest]
        public IEnumerator WhiteReedHillPathFightsForTheSaltAndReturnsToTheTalks()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return ClimbTheHillPathAfterReload(guardSalt: true);
            yield return new ExitPlayMode();
        }

        // RC-05 on the west road: the night at the pass up the hill path,
        // the sacks walked down to the salt boat, then the mill, the
        // standoff and the decision back up the hill path.
        private static IEnumerator ClimbTheHillPathAfterReload(bool guardSalt)
        {
            yield return LoadBootstrap();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed hill path");
            var run = new CampaignRun();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return ReachLedger(root.transform, run);
                // M00: the player saw an old woman wiping Hao Lie's name.
                run.Write(M00MemorialSquare.OldWomanStoneKey, 1);
                var entry = run.Entry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                var writes = run.Writes;
                int Read(string key) => run.Read(key);
                Assert.That(entry.CommandHub.RosterHub.IsCaseAvailable(ReturnRosterCaseId.RC05ThirdSquad), Is.True);
                writes.Clear();
                ledger.DepartureButton.onClick.Invoke();
                yield return null;

                var map = entry.ActiveMap;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                var visit = entry.ActiveMountainRoad;
                Assert.That(visit, Is.Not.Null);
                Assert.That(visit.Offered, Is.True);

                // Over the northern bridge and west along the plain to the
                // foot of the hill path, past the empty stage.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.Position.y >= 20.5f, 0.75f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.left },
                    () => route.Position.x <= 11.9f, 9f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.StopHere == RC05MountainRoadVisit.HillPathStop, 2.5f);
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True,
                    "The real hill-path trigger offers the third squad's trail.");
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-rc05-hill-path-zh", 960, 540);

                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase));
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                var view = visit.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Session.Stage, Is.EqualTo(RC05Stage.MountainPassTracking));
                var storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc05-pass-zh", 960, 540);
                ReadThenChoose(view, view.ObserveRollCallButton);
                Assert.That(view.Session.Stage, Is.EqualTo(RC05Stage.SaltGrainBoatTrial));
                ReadThenChoose(view, view.DeliverSaltGrainButton);
                Assert.That(view.IsDisposed, Is.True, "Carrying the sacks is a walk, not a line of text.");
                Assert.That(visit.CarryingSalt, Is.True);
                map.ProcessInputFrame(new RpgMapInputFrame(), 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(writes, Is.Empty, "The trail and the sacks are scene events.");

                // Not up the mountain again until the boat has the sacks.
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(visit.ActiveCard, Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(RC05MountainRoadVisit.CarryingKey));
                visit.ActiveCard.Choice(0).onClick.Invoke();
                map.ProcessInputFrame(new RpgMapInputFrame(), 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));

                // Down to the planks south of the ferry, where the boat waits.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.down },
                    () => route.Position.y <= 15.6f, 2f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.left },
                    () => route.StopHere == RC05MountainRoadVisit.SaltLandingStop, 1.5f);
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                var card = visit.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingWaitingKey));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase));
                hud.LayoutCaseForViewportAspect(card, 16f / 9f);
                hud.WorldCamera.Render();
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "campaign-rc05-salt-boat-zh", 960, 540);
                card.Choice(0).onClick.Invoke();
                Assert.That(visit.SaltDelivered, Is.True);
                Assert.That(card.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingCountKey));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("数对了"));
                hud.WorldCamera.Render();
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "campaign-rc05-count-zh", 960, 540);
                card.Choice(0).onClick.Invoke();
                Assert.That(card.IsDisposed, Is.True);
                map.ProcessInputFrame(new RpgMapInputFrame(), 0.016f);
                Assert.That(writes, Is.Empty, "The count at the boat is a scene event.");

                // Back up the hill path: the squad meets the player at the mill.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.right },
                    () => route.Position.x >= 11.6f, 1.5f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.StopHere == RC05MountainRoadVisit.HillPathStop, 2.5f);
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                view = visit.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Session.Stage, Is.EqualTo(RC05Stage.MillMeeting));
                storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                view.Pager.FinishAll();
                Assert.That(view.Pager.FullText, Does.Contain("十二个人"));
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc05-mill-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.Pager.FinishAll();
                Assert.That(view.Pager.FullText, Does.Contain("Twelve men"));
                hud.WorldCamera.Render();
                if (!guardSalt) RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc05-mill-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                ReadThenChoose(view, view.MentionStoneButton);
                Assert.That(view.Session.OldWomanStoneMentioned, Is.True);
                ReadThenChoose(view, view.VerifyZhengYuanButton);
                Assert.That(view.Session.RealZhengYuanVerified, Is.True,
                    "The squad book and the scout are at the mill.");
                ReadThenChoose(view, view.ProceedTalksButton);
                Assert.That(view.AtStandoff, Is.True);
                view.Pager.FinishAll();
                Assert.That(view.GuardSaltButton.isActiveAndEnabled && view.GuardSaltButton.IsInteractable(),
                    Is.True, "Guarding the salt (the ORK skirmish) is offered on the road.");
                if (!guardSalt)
                {
                    RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc05-standoff-zh", 960, 540);
                    ReadThenChoose(view, view.ProceedTalksButton); // hear them out
                }
                else
                {
                    yield return GuardTheSaltOnTheRoad(entry, map, visit, view, storyCanvas);
                }
                Assert.That(view.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(view.Session.SkirmishOccurred, Is.EqualTo(guardSalt));
                Assert.That(writes, Is.Empty, "Investigating is not a decision.");
                ReadThenChoose(view, view.CivilianPardonButton);
                Assert.That(view.IsDisposed, Is.False, "The ending stays readable after the commit.");
                Assert.That(view.Session.Stage, Is.EqualTo(RC05Stage.Completed));
                Assert.That(RC05ThirdSquadFacts.TryRead(Read, out RC05ThirdSquadRecord? record), Is.True);
                Assert.That(record.HasValue, Is.True);
                Assert.That(record.Value.Resolution, Is.EqualTo(RC05Resolution.CivilianPardon));
                Assert.That(Read(RC05ThirdSquadFacts.RealZhengYuanVerifiedKey), Is.EqualTo(1));
                Assert.That(Read(RC05ThirdSquadFacts.OldWomanStoneMentionedKey), Is.EqualTo(1));
                Assert.That(Read(RC05ThirdSquadFacts.SkirmishKey), Is.EqualTo(guardSalt ? 1 : 0));
                Assert.That(writes, Is.Not.Empty);
                Assert.That(writes.All(key => key.StartsWith("rpg.story.rc05.")), Is.True,
                    "Only RC-05 facts: " + string.Join(", ", writes));
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas,
                    guardSalt ? "campaign-rc05-ending-fought-zh" : "campaign-rc05-ending-zh", 960, 540);
                ReadThenChoose(view, view.BackToRoadButton);
                Assert.That(view.IsDisposed, Is.True);
                map.ProcessInputFrame(new RpgMapInputFrame(), 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);

                // A settled case lists no entry on the road (CAMPAIGN_MAP.md).
                Assert.That(route.StopHere, Is.EqualTo(RC05MountainRoadVisit.HillPathStop));
                Assert.That(visit.Offered, Is.False);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);

                writes.Clear();
                hud.ReturnButton.onClick.Invoke();
                Assert.That(writes, Is.EquivalentTo(new[] { "rpg.story.map.white-reed.footing" }));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(entry.ActiveMountainRoad, Is.Null);
                Assert.That(entry.TryBuildProgressSnapshot(out var snapshot), Is.True);
                Assert.That(snapshot.RC05State, Is.EqualTo(ReturnRosterCaseState.Settled));
            }
            finally
            {
                run.Scene?.Dispose();
                Object.Destroy(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // At the standoff on the road: "guard the salt" starts the ORK fight.
        // The case panel (with the frozen road above it) gives way to the
        // battle panel, the road takes no steps or presses meanwhile, and
        // winning brings the same case panel back for the talks.
        private static IEnumerator GuardTheSaltOnTheRoad(ReturnCampaignEntryHost entry,
            RpgMapPlayModeController map, RC05MountainRoadVisit visit, RC05ThirdSquadView view, Canvas storyCanvas)
        {
            double deadline = UnityEditor.EditorApplication.timeSinceStartup + 30;
            while (!GamingIsLove.ORKFramework.ORK.Initialized && UnityEditor.EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(GamingIsLove.ORKFramework.ORK.Initialized, Is.True);
            var party = GamingIsLove.ORKFramework.ORK.Game.PlayerHandler.GetGroup(0);
            var route = map.CampaignRoute;
            var hud = route.Hud;
            Vector2 standing = route.Position;

            ReadThenChoose(view, view.GuardSaltButton);
            RC05MountainSkirmish skirmish = visit.Host.ActiveSkirmish;
            Assert.That(skirmish, Is.Not.Null, "Guarding the salt starts the fight on the road.");
            RpgSkirmishRunner runner = skirmish.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                45, "the ORK party on the road", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting),
                "The road runs in Bootstrap, so the fight borrows its ORK bridge: " +
                runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                "the first chooser", runner);
            yield return RC05MountainSkirmishTests.WaitFor(() => skirmish.View.Commands[0].gameObject.activeSelf, 5,
                "the first commands", runner);

            // Only the battle panel is up: no case text, no road HUD, no map input.
            Canvas battle = skirmish.View.Panel.GetComponentInParent<Canvas>();
            Assert.That(battle.isActiveAndEnabled, Is.True);
            Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False, "The fight panel replaces the case panel.");
            Assert.That(storyCanvas.gameObject.activeInHierarchy, Is.False,
                "The frozen road above the case text goes with the case panel.");
            Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False, "The road HUD stays down during the fight.");
            Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase));
            Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
            yield return RC05MountainSkirmishTests.WaitFor(() => EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == skirmish.View.Commands[0].gameObject,
                5, "Strike receives focus on the road", runner);
            for (int i = 0; i < 15; i++)
                map.ProcessInputFrame(new RpgMapInputFrame { Move = Vector2.left }, 1f / 30f);
            map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 1f / 30f);
            Assert.That(route.Position, Is.EqualTo(standing), "The road does not walk under the fight.");
            Assert.That(visit.ActiveCard, Is.Null);
            Assert.That(visit.Host.ActiveSkirmish, Is.SameAs(skirmish), "A press on the road does not end the fight.");
            Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False);
            RpgFrameCapture.CaptureOverlayCanvasAt(battle, "campaign-rc05-skirmish-zh", 960, 540);

            yield return RC05MountainSkirmishTests.Fight(runner, RC05MountainSkirmishTests.WinningLine, 6,
                skirmish.View);
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                "ORK to end the fight on the road", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
            Assert.That(GamingIsLove.ORKFramework.ORK.Game.Combatants.GetInBattle(), Is.Empty);
            Assert.That(GamingIsLove.ORKFramework.ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(party),
                "The road's own ORK party comes back after the fight.");
            RpgFrameCapture.CaptureOverlayCanvasAt(battle, "campaign-rc05-skirmish-won-zh", 960, 540);
            Assert.That(route.Position, Is.EqualTo(standing));

            RC05MountainSkirmishTests.SubmitBattleButton(skirmish.View.Commands[0]); // go on
            Assert.That(skirmish.IsDisposed, Is.True);
            Assert.That(visit.Host.ActiveSkirmish, Is.Null);
            Assert.That(view.IsDisposed, Is.False);
            Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True, "The case panel comes back for the talks.");
            Assert.That(storyCanvas.gameObject.activeInHierarchy, Is.True);
            map.ProcessInputFrame(new RpgMapInputFrame(), 1f / 30f);
            Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase),
                "The talks are still the open case, not the road.");
            Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False);
            Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
            yield return RC05MountainSkirmishTests.WaitFor(() =>
            {
                GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                return selected != null && selected.transform.IsChildOf(storyCanvas.transform);
            }, 5, "focus back on the case panel");
            view.Pager.FinishAll();
            Assert.That(view.Pager.FullText, Does.Contain("山路上那一仗打完"));
            hud.LayoutCaseForViewportAspect(view, 4f / 3f);
            hud.LayoutCaseForViewportAspect(view, 16f / 9f);
            hud.WorldCamera.Render();
            RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-rc05-after-fight-zh", 960, 540);
        }

        // Walk in small steps until the road says we are there, so the test
        // follows the map's real walkable tiles rather than fixed timings.
        // ST-06 on the west road: Tao Ji, home from Red Salt, waits at the
        // empty stage that stands on Qiaoxi's filled-in well.
        [UnityTest]
        public IEnumerator WhiteReedStageTakesTaoJiHomeAndWritesOnlyHerFacts()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return GoHomeWithTaoJiAfterReload();
            yield return new ExitPlayMode();
        }

        private static IEnumerator GoHomeWithTaoJiAfterReload()
        {
            yield return LoadBootstrap();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed stage");
            var run = new CampaignRun();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return ReachLedger(root.transform, run, taoJiRescued: true);
                var entry = run.Entry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                var writes = run.Writes;
                int Read(string key) => run.Read(key);
                writes.Clear();
                ledger.DepartureButton.onClick.Invoke();
                yield return null;

                var map = entry.ActiveMap;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                var visit = entry.ActiveHomecoming;
                Assert.That(visit, Is.Not.Null);
                Assert.That(visit.Offered && visit.TaoJiByTheStage, Is.True);

                // Over the northern bridge and west along the plain to the
                // empty stage, where Tao Ji stands.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.Position.y >= 20.5f, 0.75f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.left },
                    () => route.Position.x <= 21.9f, 9f);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up },
                    () => route.StopHere == ST06WhiteReedStageVisit.StageStop, 2.5f);
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True,
                    "The real stage trigger offers Tao Ji's homecoming.");
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-st06-stage-zh", 960, 540);

                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                var card = visit.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.BodyKey, Is.EqualTo(ST06WhiteReedStageVisit.WellBodyKey));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RegionalStory));
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                hud.LayoutCaseForViewportAspect(card, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "campaign-st06-well-zh", 960, 540);
                hud.LayoutCaseForViewportAspect(card, 320f / 800f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "campaign-st06-well-320x800-zh", 320, 800);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                hud.LayoutCaseForViewportAspect(card, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "campaign-st06-well-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                card.Choice(0).onClick.Invoke(); // go with her
                yield return null;
                var view = visit.ActiveView;
                Assert.That(view, Is.Not.Null, "Going with her opens the ST-06 story on the road.");
                Assert.That(visit.ActiveCard, Is.Null);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RegionalStory));
                var storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st06-chair-zh", 960, 540);

                view.Pager.FinishAll();
                view.TeachJointButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                view.Pager.FinishAll();
                // 三·柜里的刨子: that night, the plane in the cabinet.
                view.LookInAtNightButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Plane));
                view.Pager.FinishAll();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st06-plane-zh", 960, 540);
                hud.LayoutCaseForViewportAspect(view, 320f / 800f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st06-plane-320x800-zh", 320, 800);
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                view.TalkItOverButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(writes, Is.Empty, "Nothing is saved before the goodbye.");
                view.Pager.FinishAll();
                // 五·渡亭: market day, the old ferry pavilion.
                view.MarketDayButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Pavilion));
                view.Pager.FinishAll();
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st06-pavilion-zh", 960, 540);
                view.KeepOldPavilionButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(writes, Is.Empty, "Nothing is saved before the goodbye.");
                view.Pager.FinishAll();
                view.SettleButton.onClick.Invoke();
                yield return null;

                Assert.That(view.IsDisposed, Is.True);
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(Read, out ST06HomecomingRecord? saved) && saved.HasValue, Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.TeachJointTogether));
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.True);
                Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.SharedOnWorkbench));
                Assert.That(saved.Value.PavilionRepair, Is.EqualTo(ST06PavilionRepair.KeepOldOpenPassage));
                Assert.That(writes.All(key => key.StartsWith("rpg.story.st06.")), Is.True,
                    "Only ST-06 facts: " + string.Join(", ", writes));

                var ending = visit.ActiveCard;
                Assert.That(ending, Is.Not.Null, "The homecoming ends by the stage.");
                Assert.That(ending.BodyKey, Is.EqualTo(ST06WhiteReedStageVisit.EndingBodyKey));
                hud.LayoutCaseForViewportAspect(ending, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "campaign-st06-ending-zh", 960, 540);
                ending.Choice(0).onClick.Invoke();
                map.ProcessInputFrame(new RpgMapInputFrame(), 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);

                // She has gone home: the stage lists no entry (CAMPAIGN_MAP.md).
                Assert.That(route.StopHere, Is.EqualTo(ST06WhiteReedStageVisit.StageStop));
                Assert.That(visit.Offered || visit.TaoJiByTheStage, Is.False);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);

                writes.Clear();
                hud.ReturnButton.onClick.Invoke();
                Assert.That(writes, Is.EquivalentTo(new[] { "rpg.story.map.white-reed.footing" }));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(entry.ActiveHomecoming, Is.Null);
            }
            finally
            {
                run.Scene?.Dispose();
                Object.Destroy(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void WalkUntil(RpgMapPlayModeController map, RpgMapInputFrame frame,
            System.Func<bool> done, float maxSeconds, float dt = 1f / 30f)
        {
            int steps = Mathf.CeilToInt(maxSeconds / dt);
            for (int i = 0; i < steps && !done(); i++)
                map.ProcessInputFrame(frame, dt);
            Assert.That(done(), Is.True,
                $"Walking {frame.Move} for up to {maxSeconds}s stopped at {map.CampaignRoute.Position}.");
        }

        private static void ReadThenChoose(RC01ChenYanView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void ReadThenChoose(RC05ThirdSquadView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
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
