using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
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

        // After the notice the day quay walk goes on to Qi Que; Jiang Shen's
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
            Assert.That(scene.ActiveNightTown, Is.Null, "Jiang Shen's gate leaves the town for the ledger.");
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
                // quay walk leaves for the ledger at Jiang Shen's gate, and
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
        private static IEnumerator ReachLedger(Transform root, CampaignRun run)
        {
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(run.Write), Is.True);
            ReturnStoryResumeTests.SeedVerifiedM06(run.Read, run.Write, M06RescuePlan.OfficialHandover);
            Assert.That(M07ExtractionFacts.TryRecord(ReturnStoryResumeTests.RecordFor(
                M06RescuePlan.OfficialHandover, M07LiangChoice.StayOnIsland, false, 120), run.Read, run.Write), Is.True);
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
                RC01TestFacts.ApproveIdentityRegistration(
                    Read, run.Write, RC01ChenYanOutcome.IssueNewReturneeName, RC01Registrar.YiLei);
                writes.Clear();
                ledger.DepartureButton.onClick.Invoke();
                yield return null;

                var map = entry.ActiveMap;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                Assert.That(route.AtFerry, Is.False);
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
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-rc01-ferry-zh", 960, 540);
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RosterCase));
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
        public IEnumerator WhiteReedBackstageWritesOnlyDepartureAndReturnsThroughTheMap()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return SlipBackstageAfterReload();
            yield return new ExitPlayMode();
        }

        // ST-01's first encounter (SCENE_SCRIPT_ST01.md section 一) from the
        // stage door on White Reed Plain, east of the ferry: the talk route.
        private static IEnumerator SlipBackstageAfterReload()
        {
            yield return LoadBootstrap();
            string language = RpgUiLocalization.Language;
            var root = new GameObject("White Reed backstage");
            var run = new CampaignRun();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return ReachLedger(root.transform, run);
                var entry = run.Entry;
                var ledger = entry.CommandHub.LedgerHost.ActiveView;
                var regional = entry.CommandHub.RegionalHub;
                Assert.That(ST01RegionalStoryFacts.TryResetForNewGame(run.Write), Is.True);
                int settled = regional.CountSettledStories();
                Assert.That(regional.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage), Is.True);
                run.Writes.Clear();
                ledger.DepartureButton.onClick.Invoke();
                yield return null;

                var map = entry.ActiveMap;
                var route = map.CampaignRoute;
                var hud = route.Hud;
                var stopLabel = hud.InvestigateButton.GetComponentInChildren<Text>(true);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                Assert.That(route.AtWhiteReedTroupe, Is.False);
                // South bridge, then up the plain to the stage door.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.down },
                    () => route.Position.y <= 15.6f, 2f);
                var west = new RpgMapInputFrame { Move = Vector2.left };
                WalkUntil(map, west, () => route.Position.x <= 22f, 8f);
                Assert.That(route.AtWhiteReedTroupe, Is.False, "The road below the door is not backstage.");
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up }, () => route.AtWhiteReedTroupe, 3f);
                Assert.That(route.Position.y, Is.GreaterThan(23f), "The prompt appears only inside the alcove.");
                Assert.That(route.AtFerry, Is.False);
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                Assert.That(stopLabel.text, Does.StartWith("溜进戏班后台"));
                Vector2 door = route.Position;
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-st01-backstage-door-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(stopLabel.text, Does.StartWith("Slip backstage"));
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-st01-backstage-door-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.RegionalStory));
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False);
                var view = regional.ActiveST01WhiteReedHost.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Body.text, Does.Contain("诸位看官"));
                Assert.That(view.LeaveButton.isActiveAndEnabled, Is.True, "Leaving is open before the choice.");
                map.ProcessInputFrame(west, 1f);
                Assert.That(route.Position, Is.EqualTo(door));
                var storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();

                ReadThenChoose(view, view.WastebasketButton);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-drafts-zh", 960, 540);
                ReadThenChoose(view, view.RehearsalBookButton);
                ReadThenChoose(view, view.LedgerButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.HearLiuLingAndLiuMan));
                ReadThenChoose(view, view.AskLiuManButton);
                Assert.That(view.Body.text, Does.Contain("借伞人").And.Not.Contain("船票"),
                    "Liu Man has not seen the ticket when she is asked.");
                ReadThenChoose(view, view.AskLiuLingButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.DecideDeparture));
                Assert.That(run.Writes, Is.Empty, "Looking and listening is not a decision.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-departure-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("Talk it out").And.Contain("A Shao"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-departure-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                ReadThenChoose(view, view.TalkItOutButton);
                Assert.That(view.LeaveButton.gameObject.activeSelf, Is.False, "No backing out after the choice.");
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("没有人吵").And.Contain("喊退票"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-curtain-zh", 960, 540);
                ReadThenChoose(view, view.PassPropButton);
                ReadThenChoose(view, view.WhisperLineButton);
                Assert.That(run.Writes, Is.Empty, "Nothing is saved before Liu Ling steps in.");
                ReadThenChoose(view, view.SettleRefundButton);
                Assert.That(view.IsDisposed, Is.False, "The farewell must be readable after commit.");
                Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.Completed));
                Assert.That(run.Writes, Is.EqualTo(new[]
                {
                    ST01RegionalStoryFacts.DepartureChoiceKey, ST01RegionalStoryFacts.DepartureConfirmedKey
                }), "The departure choice, then its commit marker, each once. No other writes.");
                Assert.That(ST01RegionalStoryFacts.TryRead(run.Read, out ST01RegionalOutcome saved), Is.True);
                Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.TalkTogether));
                Assert.That(saved.Theater.HasValue, Is.False);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("先给我个准话").And.Contain("去镜湾的船天亮前开"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-farewell-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("tell me straight first")
                    .And.Contain("The boat for Jingwan leaves before dawn."));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-farewell-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ReadThenChoose(view, view.BackToPlainButton);
                yield return null;
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.CampaignMap));
                Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.True);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(route.Position, Is.EqualTo(door));
                Assert.That(route.AtWhiteReedTroupe, Is.True);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False, "The encounter is settled.");
                Assert.That(regional.CountSettledStories(), Is.EqualTo(settled));
                Assert.That(run.Writes.Count, Is.EqualTo(2));
                run.Writes.Clear();
                hud.ReturnButton.onClick.Invoke();
                Assert.That(run.Writes, Is.EquivalentTo(new[] { "rpg.story.map.white-reed.footing" }));
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ledger.DepartureButton.onClick.Invoke();
                Assert.That(entry.ActiveMap.CampaignRoute.AtWhiteReedTroupe, Is.True);
                Assert.That(entry.ActiveMap.CampaignRoute.Hud.InvestigateButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                run.Scene?.Dispose();
                Object.Destroy(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // Walk in small steps until the road says we are there, so the test
        // follows the map's real walkable tiles rather than fixed timings.
        private static void WalkUntil(RpgMapPlayModeController map, RpgMapInputFrame frame,
            System.Func<bool> done, float maxSeconds, float dt = 1f / 30f)
        {
            int steps = Mathf.CeilToInt(maxSeconds / dt);
            for (int i = 0; i < steps && !done(); i++)
                map.ProcessInputFrame(frame, dt);
            Assert.That(done(), Is.True,
                $"Walking {frame.Move} for up to {maxSeconds}s stopped at {map.CampaignRoute.Position}.");
        }

        private static void ReadThenChoose(ST01WhiteReedBackstageView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void ReadThenChoose(RC01ChenYanView view, Button choice)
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
