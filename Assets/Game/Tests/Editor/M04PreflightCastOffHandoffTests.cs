using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
    public sealed class M04PreflightCastOffHandoffTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> data)
        {
            return key => data.TryGetValue(key, out int value) ? value : 0;
        }

        private static Action<string, int> Writer(Dictionary<string, int> data)
        {
            return (key, value) => data[key] = value;
        }

        private static void SeedChosenRoute(Action<string, int> setInt,
            M03VoyageChoice route)
        {
            var encounter = new M03LuJunEncounter(M02BridgeEvidence.None, true);
            encounter.Begin();
            encounter.ObserveRollCall();
            encounter.Ask(M03LuJunOpening.NeedAShip);
            encounter.ChooseVoyage(route);
            Assert.That(M03LuJunFacts.TryRecord(encounter, setInt), Is.True);
        }

        private static void SeedVerifiedDeparture(Action<string, int> setInt,
            M03VoyageChoice route)
        {
            var manifest = new M04DepartureManifest(route,
                "Confirmed hull at the dock", "Confirmed pilot",
                4, "Actual shallow-draft tender", true,
                18, 8, "Actual landing receiver", true, true);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, setInt), Is.True);
        }

        [Test]
        public void CastOffRequiresThisVisitsExactlyMatchingVerifiedAndUnsailedRoute()
        {
            var data = new Dictionary<string, int>();
            Func<string, int> read = Reader(data);
            Action<string, int> write = Writer(data);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(null, out _),
                Is.False);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "No route or ship exists merely because the scene begins.");

            SeedChosenRoute(write, M03VoyageChoice.QiQueMerchant);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "An M03 route choice is not a confirmed departure.");

            SeedVerifiedDeparture(write, M03VoyageChoice.HanQiaoOfficial);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "A different route's readiness cannot hijack this voyage.");

            SeedVerifiedDeparture(write, M03VoyageChoice.QiQueMerchant);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read,
                out M04DepartureRecord? verified), Is.True);
            Assert.That(verified.HasValue, Is.True);
            Assert.That(verified.Value.AssignedCrew, Is.EqualTo(4));
            Assert.That(verified.Value.ReturneesToBook, Is.EqualTo(8));
            Assert.That(data[M04DepartureFacts.SailedKey], Is.Zero,
                "A verified plan does not mark cast-off.");

            data[M04DepartureFacts.SailedKey] = 2;
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "Corrupt sailing bits cannot grant a new cast-off.");
            data[M04DepartureFacts.SailedKey] = 0;
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "An already sailed vessel cannot be launched a second time.");

            Assert.That(M04DepartureFacts.TryResetForNewVisit(write), Is.True);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "The next visit may not inherit a previous ship.");
        }

        [Test]
        public void OpeningContinuationRejectsTornFogBeforeOfferingRealCastOff()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            SeedChosenRoute(write, M03VoyageChoice.QiQueMerchant);
            SeedVerifiedDeparture(write, M03VoyageChoice.QiQueMerchant);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _), Is.True);
            string[] payloadKeys =
            {
                FogListeningFacts.SucceededKey,
                FogListeningFacts.HullIntegrityKey,
                FogListeningFacts.AvoidedHazardsKey,
                FogListeningFacts.MatchedSignalsKey,
                FogListeningFacts.RemainingFocusKey
            };
            foreach (string key in payloadKeys)
            {
                Assert.That(FogListeningFacts.TryResetForNewLeg(write), Is.True);
                values[key] = 1;
                Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read,
                    out M04DepartureRecord? rejected), Is.False, key);
                Assert.That(rejected.HasValue, Is.False);
                Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero);
            }
            Assert.That(FogListeningFacts.TryResetForNewLeg(write), Is.True);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _), Is.True);
        }

        [Test]
        public void CorruptOrIncompletePhysicalManifestCannotUnlockCastOff()
        {
            var data = new Dictionary<string, int>();
            Func<string, int> read = Reader(data);
            Action<string, int> write = Writer(data);
            SeedChosenRoute(write, M03VoyageChoice.LuJunEscort);
            SeedVerifiedDeparture(write, M03VoyageChoice.LuJunEscort);
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.True);

            data[M04DepartureFacts.EscortFlagKey] = 0;
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "Lu Jun's escort flag must actually be accepted.");
            data[M04DepartureFacts.EscortFlagKey] = 1;
            data[M04DepartureFacts.AvailableBerthsKey] = 1;
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "Rescue berths may not exceed verified capacity.");
            data[M04DepartureFacts.AvailableBerthsKey] = 18;
            data[M04DepartureFacts.ConfirmedKey] = 0;
            Assert.That(ReturnOpeningContinuation.TryReadCurrentCastOff(read, out _),
                Is.False, "Interrupted saves cannot publish a prepared ship.");
        }

        [UnityTest]
        public IEnumerator LivePreflightOffersCastOffOnlyWithSavedPhysicalReadiness()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            GameObject owner = null;
            var input = new InputTestFixture();
            input.Setup();
            GameObject failedOwner = null;
            GameObject noShipOwner = null;
            try
            {
                Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!Maki.Initialized || Maki.Game?.Variables == null) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True);

                var vars = Maki.Game.Variables;
                Func<string, int> read = key => vars.GetInt(key);
                Action<string, int> write = (key, value) => vars.Set(key, value);
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                SeedChosenRoute(write, M03VoyageChoice.QiQueMerchant);
                SeedVerifiedDeparture(write, M03VoyageChoice.QiQueMerchant);

                owner = new GameObject("live M04 cast-off handoff owner");
                var continuation = owner.AddComponent<ReturnOpeningContinuation>();
                var completion = typeof(ReturnOpeningContinuation).GetField(
                    "onFinished", BindingFlags.Instance | BindingFlags.NonPublic);
                var finishDock = typeof(ReturnOpeningContinuation).GetMethod(
                    "FinishDockPreflight", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(completion, Is.Not.Null);
                Assert.That(finishDock, Is.Not.Null);
                int deliveries = 0;
                completion.SetValue(continuation, new Action(() => deliveries++));
                finishDock.Invoke(continuation, null);

                Button castOff = owner.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "M04 cast off confirm");
                Assert.That(castOff.interactable, Is.True);
                Assert.That(deliveries, Is.Zero);
                Assert.That(vars.GetInt(M04DepartureFacts.SailedKey), Is.Zero,
                    "Opening a cast-off panel cannot automatically launch a ship.");

                Assert.That(owner.GetComponentsInChildren<Button>(true)
                    .Any(b => b.gameObject.name == "Fog continue"), Is.False);

                castOff.onClick.Invoke();
                Assert.That(vars.GetInt(M04DepartureFacts.SailedKey), Is.EqualTo(1));
                Assert.That(vars.GetInt(FogListeningFacts.CompletedKey), Is.Zero);
                Assert.That(deliveries, Is.Zero, "Cast-off must open the actual fog leg.");
                castOff.onClick.Invoke();
                ReadFogNight(continuation);
                Assert.That(FindButton(owner, "Fog continue").interactable, Is.False);

                FindButton(owner, "Fog focus listen").onClick.Invoke();
                FindButton(owner, "Fog helm slow").onClick.Invoke();
                FindButton(owner, "Fog helm hold").onClick.Invoke();
                FindButton(owner, "Fog helm port").onClick.Invoke();
                FindButton(owner, "Fog helm signal").onClick.Invoke();
                Button finishFog = FindButton(owner, "Fog continue");
                Assert.That(finishFog.interactable, Is.True);
                finishFog.onClick.Invoke();
                ReadFogNight(continuation);
                M04ToM05SeaCrossingHost activeCrossing = continuation.ActiveSeaCrossing;
                Assert.That(activeCrossing, Is.Not.Null);
                Assert.That(activeCrossing.Stage,
                    Is.EqualTo(M04ToM05SeaCrossingStage.LandingObservation));
                Assert.That(deliveries, Is.Zero,
                    "A successful fog passage must continue to observed arrival and M05.");
                Assert.That(FogListeningFacts.TryRead(read, out FogListeningRecord? safe), Is.True);
                Assert.That(safe.HasValue && safe.Value.Succeeded, Is.True);
                Assert.That(safe.Value.AvoidedHazards, Is.EqualTo(2));
                Assert.That(safe.Value.MatchedSignals, Is.EqualTo(1));
                Assert.That(vars.GetInt(M05LandingFacts.ConfirmedKey), Is.Zero,
                    "Passing the reef alone does not record a harbor arrival.");

                M05LandingObservationView landing = activeCrossing.LandingObservationView;
                Assert.That(landing, Is.Not.Null);
                Assert.That(landing.CrewArrived, Is.Zero,
                    "The departure manifest is not copied into actual arrival crew.");
                Assert.That(landing.ReadyRescueBerths, Is.Zero);
                landing.CrewPlusButton.onClick.Invoke();
                landing.CrewPlusButton.onClick.Invoke();
                landing.TenderButton.onClick.Invoke();
                landing.ReceiverButton.onClick.Invoke();
                landing.BerthPlusButton.onClick.Invoke();
                landing.BerthPlusButton.onClick.Invoke();
                landing.BerthPlusButton.onClick.Invoke();
                Assert.That(landing.CanConfirm, Is.True);
                landing.ConfirmButton.onClick.Invoke();

                Assert.That(activeCrossing.Stage,
                    Is.EqualTo(M04ToM05SeaCrossingStage.OuterHarbor));
                Assert.That(activeCrossing.LandingObservationView, Is.Null);
                // Real play walks Red Salt's outer harbor on foot instead of
                // the M05 card flow.
                Assert.That(activeCrossing.OuterHarborHost, Is.Null);
                M05RedSaltHarborSceneHost redSalt = continuation.ActiveRedSaltHarbor;
                Assert.That(redSalt, Is.Not.Null);
                Assert.That(redSalt.CameraRig, Is.Not.Null, "The harbor is seen through the world camera.");
                Assert.That(M05LandingFacts.TryRead(read,
                    out M05LandingReport? savedLanding), Is.True);
                Assert.That(savedLanding.HasValue, Is.True);
                Assert.That(savedLanding.Value.CrewArrived, Is.EqualTo(2));
                Assert.That(savedLanding.Value.ReadyRescueBerths, Is.EqualTo(3));
                Assert.That(savedLanding.Value.TenderArrived, Is.True);
                Assert.That(savedLanding.Value.ReceiverMet, Is.True);

                RedSaltHarborExplorationHost harbor = redSalt.Exploration;
                yield return SurveyOuterBerth(redSalt, input, keyboard, read);
                VisitHarbor(harbor, 50.5f, 26.5f);
                ReadThrough(harbor.ActiveSeranView.Pager);
                harbor.ActiveSeranView.TakeButton.onClick.Invoke();
                ReadThrough(harbor.ActiveSeranView.Pager);
                harbor.ActiveSeranView.ContinueButton.onClick.Invoke();
                // GameView evidence: the player on foot beside the repair stall.
                Assert.That(harbor.Explorer.TryPlaceAtWalkableTile(new Vector2Int(83, 30)), Is.True);
                harbor.StepExploration(Vector2.zero, 0.1f);
                // Placing the player there is a jump; give the following
                // camera time to catch up before the frame is taken.
                Transform heroOnFoot = harbor.HeroVisual.ActorObject.transform;
                for (int settle = 0; settle < 120 &&
                    Mathf.Abs(Camera.main.transform.position.x - heroOnFoot.position.x) > 1f; settle++)
                    yield return new WaitForSecondsRealtime(0.05f);
                yield return null;
                yield return new WaitForEndOfFrame();
                CaptureStoryGameView(owner.transform, "m05-red-salt-harbor-walk.png",
                    harbor.HeroVisual.ActorObject.transform.position, "RedSalt", false);
                // A phone held upright must see the harbor filled at 2x, like the
                // M04 wharf just before it, not a 320x180 strip (M3).
                yield return CaptureNativePortrait(owner.transform, "m05-red-salt-harbor-walk-320x800.png",
                    harbor.HeroVisual.ActorObject.transform.position, "RedSalt");
                string harborLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    yield return CaptureNativePortrait(owner.transform, "m05-red-salt-harbor-district-320x800-zh.png",
                        harbor.HeroVisual.ActorObject.transform.position, "RedSalt");
                }
                finally { RpgUiLocalization.SetLanguage(harborLanguage); }
                yield return CaptureNativeWideShapes(owner.transform, "m05-red-salt-harbor-walk",
                    harbor.HeroVisual.ActorObject.transform.position, "RedSalt");
                VisitHarbor(harbor, 84.5f, 30.5f);
                Assert.That(harbor.ActiveHarborWalkView.Beat, Is.EqualTo(M05HarborBeat.RepairStall));
                ReadThrough(harbor.ActiveHarborWalkView.Pager);
                harbor.ActiveHarborWalkView.AdvanceButton.onClick.Invoke();
                VisitHarbor(harbor, 118.5f, 22.5f);
                Assert.That(harbor.ActiveHarborWalkView.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                ReadThrough(harbor.ActiveHarborWalkView.Pager);
                harbor.ActiveHarborWalkView.AdvanceButton.onClick.Invoke();
                redSalt.Tick(0f);
                Assert.That(continuation.ActiveMineCamp, Is.Null,
                    "The camp waits until every harbor conversation has been heard.");
                // GameView evidence of the dressed harbor: the salt market
                // square and the promenade along the wharf.
                yield return CaptureHarborAt(harbor, owner, new Vector2Int(76, 49), "m05-red-salt-market.png");
                yield return CaptureHarborAt(harbor, owner, new Vector2Int(60, 25), "m05-red-salt-promenade.png");
                VisitHarbor(harbor, 76.5f, 56.5f);
                Assert.That(harbor.ActiveHarborWalkView.Beat, Is.EqualTo(M05HarborBeat.MarketAccusation));
                ReadThrough(harbor.ActiveHarborWalkView.Pager);
                harbor.ActiveHarborWalkView.AdvanceButton.onClick.Invoke();
                // The harbor hands over across two frames (camera first).
                for (int handoverFrames = 0; handoverFrames < 20 &&
                    continuation.ActiveMineCamp == null; handoverFrames++)
                    yield return null;
                Assert.That(redSalt.IsDisposed, Is.True);
                Assert.That(continuation.ActiveRedSaltHarbor, Is.Null);
                Assert.That(deliveries, Is.Zero,
                    "M05 must hand its verified outcome into the playable M06 mine camp, not end the opening.");
                Assert.That(continuation.ActiveSeaCrossing, Is.Null);
                Assert.That(vars.GetInt(M05LandingFacts.ConfirmedKey), Is.EqualTo(1));

                M06MineCampSceneHost activeMineCamp = continuation.ActiveMineCamp;
                Assert.That(activeMineCamp, Is.Not.Null);
                Assert.That(activeMineCamp.CameraRig, Is.Not.Null);
                Assert.That(activeMineCamp.CameraRig.VirtualCamera.Lens.OrthographicSize,
                    Is.EqualTo(ExpectedWorldHalfHeight(Camera.main)).Within(0.001f));

                M06MineCampExplorationHost mineCamp = activeMineCamp.Exploration;
                Vector2 spawn = mineCamp.PlayerPosition;
                Assert.That(mineCamp.StepMovement(Vector2.right, 0.1f), Is.True);
                Assert.That(mineCamp.PlayerPosition.x, Is.GreaterThan(spawn.x));

                // Travel through the authored south-gate, checkpost, and pump-hall
                // corridors instead of teleporting the hero. This lets the live
                // Cinemachine follow camera track the same movement the player uses.
                int movementFrames = 0;
                while (mineCamp.PlayerPosition.x < 50f && movementFrames++ < 80)
                {
                    Assert.That(mineCamp.StepMovement(Vector2.right, 0.1f), Is.True);
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                Assert.That(mineCamp.PlayerPosition.x, Is.GreaterThanOrEqualTo(50f));

                movementFrames = 0;
                while (mineCamp.PlayerPosition.y < 36f && movementFrames++ < 80)
                {
                    Assert.That(mineCamp.StepMovement(Vector2.up, 0.1f), Is.True);
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                Assert.That(mineCamp.PlayerPosition.y, Is.GreaterThanOrEqualTo(36f));

                movementFrames = 0;
                while (mineCamp.PlayerPosition.x < 54f && movementFrames++ < 20)
                {
                    Assert.That(mineCamp.StepMovement(Vector2.right, 0.1f), Is.True);
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                Assert.That(mineCamp.PlayerPosition.x, Is.GreaterThanOrEqualTo(54f));
                yield return null;
                yield return new WaitForEndOfFrame();
                CaptureM06GameView(owner.transform, "m06-mine-camp-map.png",
                    mineCamp.HeroVisual.ActorObject.transform.position);
                // A phone held upright must see the mine camp filled at 2x, like
                // the M04 wharf and M05 harbor before it, not a 320x180 strip (M3).
                yield return CaptureNativePortrait(owner.transform, "m06-mine-camp-map-320x800.png",
                    mineCamp.HeroVisual.ActorObject.transform.position, "M06 ");
                yield return CaptureNativeWideShapes(owner.transform, "m06-mine-camp-map",
                    mineCamp.HeroVisual.ActorObject.transform.position, "M06 ", requireCameraRig: true);
                Assert.That(mineCamp.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                Assert.That(mineCamp.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(mineCamp.ActiveReunionView, Is.Not.Null);
                yield return null;
                yield return new WaitForEndOfFrame();
                CaptureM06GameView(owner.transform, "m06-pump-room-reunion.png",
                    mineCamp.HeroVisual.ActorObject.transform.position);

                // The reunion is read a page at a time; each choice waits
                // for the last page of its beat.
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.GreetingBringBackButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.AdvanceButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.TaoJiLetterButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.LedgerLetterButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.ReturnedLetterButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.AdvanceButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.AdvanceButton.onClick.Invoke();
                Assert.That(mineCamp.ActiveReunionView.Session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.ShenWaitButton.onClick.Invoke();
                ReadThrough(mineCamp.ActiveReunionView.Pager);
                mineCamp.ActiveReunionView.OfficialHandoverButton.onClick.Invoke();

                Assert.That(mineCamp.RescuePlanSettled, Is.True);
                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? savedPlan), Is.True);
                Assert.That(savedPlan.HasValue, Is.True);
                Assert.That(savedPlan.Value.Plan, Is.EqualTo(M06RescuePlan.OfficialHandover));
                Assert.That(savedPlan.Value.LetterDelivery,
                    Is.EqualTo(M06LetterDeliveryOutcome.DeliveredWithPending));
                Assert.That(deliveries, Is.Zero);

                // Capture furnished rooms in the actual rendered mine camp
                // after the uninterrupted movement and reunion have succeeded.
                // These extra camera samples are not walking/interaction tests.
                yield return CaptureMineCampAt(mineCamp, owner.transform, new Vector2Int(18, 34),
                    "m06-shift-barracks.png");
                yield return CaptureMineCampAt(mineCamp, owner.transform, new Vector2Int(42, 12),
                    "m06-escort-checkpost.png");
                yield return CaptureMineCampAt(mineCamp, owner.transform, new Vector2Int(78, 16),
                    "m06-salt-supply-yard.png");

                // Back at the pump, the settled plan opens M07 over the frozen
                // camp: the world stays behind the bottom panel instead of an
                // empty screen, and the camera lifts the hero above the panel.
                Assert.That(mineCamp.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
                Assert.That(mineCamp.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                Assert.That(mineCamp.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(activeMineCamp.ActiveExtractionNight?.ActiveView, Is.Not.Null);
                Assert.That(activeMineCamp.Exploration, Is.SameAs(mineCamp));
                Assert.That(mineCamp.IsFrozen, Is.True);
                yield return CaptureM07OverMineCamp(mineCamp, activeMineCamp.CameraRig, owner.transform,
                    "m07-extraction-night-over-camp.png");

                // Settle the night and sail. The roll call commits M07, and
                // the voyage home shows the boat on the sea card above the
                // panel instead of the camp (hidden, not yet disposed).
                M07ExtractionNightView night = activeMineCamp.ActiveExtractionNight.ActiveView;
                ReadThrough(night.Pager);
                night.ExecutePlanButton.onClick.Invoke();
                ReadThrough(night.Pager);
                night.AdvanceButton.onClick.Invoke();
                ReadThrough(night.Pager);
                night.ArrestRusButton.onClick.Invoke();
                ReadThrough(night.Pager);
                night.AdvanceButton.onClick.Invoke();
                ReadThrough(night.Pager);
                night.LiangStayButton.onClick.Invoke();
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                Assert.That(activeMineCamp.ActiveExtractionNight.IsCompleted, Is.True);
                ReadThrough(night.Pager);
                night.AdvanceButton.onClick.Invoke();
                Assert.That(night.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.RudderTenon));
                Assert.That(night.Session.TaoJiAboard, Is.True,
                    "Tao Ji got her letter in the pump room, so she fixes the rudder tenon.");
                yield return null;
                yield return null;
                Assert.That(activeMineCamp.IsCampHiddenForVoyage, Is.True);
                Assert.That(activeMineCamp.Exploration, Is.SameAs(mineCamp));
                Assert.That(mineCamp.ChunkRenderer.RootObject.activeInHierarchy, Is.False);
                Assert.That(night.VoyageSea, Is.Not.Null);
                Assert.That(night.VoyageSea.Root.gameObject.activeInHierarchy, Is.True);
                Assert.That(night.VoyageSea.FaintSound.gameObject.activeSelf, Is.False);
                yield return new WaitForEndOfFrame();
                CaptureStoryGameView(owner.transform, "m07-return-voyage-rudder.png",
                    mineCamp.HeroVisual.ActorObject.transform.position, "M07 ", false);

                // Leaving mid-voyage exits like an abandoned M07: the record
                // committed at the roll call stays, the voyage home is unplayed.
                activeMineCamp.Exit();
                Assert.That(vars.GetInt(M07ExtractionFacts.ConfirmedKey), Is.EqualTo(1));
                Assert.That(vars.GetInt(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                Assert.That(deliveries, Is.EqualTo(1));
                Assert.That(continuation.ActiveMineCamp, Is.Null);

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                SeedVerifiedDeparture(write, M03VoyageChoice.QiQueMerchant);
                failedOwner = new GameObject("live M04 failed fog passage");
                var failed = failedOwner.AddComponent<ReturnOpeningContinuation>();
                completion.SetValue(failed, new Action(() => deliveries++));
                finishDock.Invoke(failed, null);
                FindButton(failedOwner, "M04 cast off confirm").onClick.Invoke();
                ReadFogNight(failed);
                FindButton(failedOwner, "Fog helm hold").onClick.Invoke();
                FindButton(failedOwner, "Fog helm hold").onClick.Invoke();
                FindButton(failedOwner, "Fog helm starboard").onClick.Invoke();
                FindButton(failedOwner, "Fog continue").onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(2));
                Assert.That(FogListeningFacts.TryRead(read, out FogListeningRecord? failedLeg), Is.True);
                Assert.That(failedLeg.HasValue && !failedLeg.Value.Succeeded, Is.True);
                Assert.That(failedLeg.Value.HullIntegrity, Is.Zero);
                Assert.That(vars.GetInt(M05LandingFacts.ConfirmedKey), Is.Zero);

                // Repeat the same handoff with no physical manifest. The
                // opening returns to dock control; it must not offer sailing.
                Assert.That(M04DepartureFacts.TryResetForNewVisit(write), Is.True);
                noShipOwner = new GameObject("live M04 no-hull handoff owner");
                var noShip = noShipOwner.AddComponent<ReturnOpeningContinuation>();
                int returnedToDock = 0;
                completion.SetValue(noShip, new Action(() => returnedToDock++));
                finishDock.Invoke(noShip, null);
                Assert.That(returnedToDock, Is.EqualTo(1));
                Assert.That(noShipOwner.GetComponentsInChildren<Button>(true)
                    .Any(b => b.gameObject.name == "M04 cast off confirm"), Is.False);
                Assert.That(vars.GetInt(M04DepartureFacts.SailedKey), Is.Zero);
            }
            finally
            {
                if (owner != null) UnityEngine.Object.Destroy(owner);
                if (failedOwner != null) UnityEngine.Object.Destroy(failedOwner);
                if (noShipOwner != null) UnityEngine.Object.Destroy(noShipOwner);
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator WalkTheWharfToConfirmAFirstDeparture()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return VerifyFirstDeparture();
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyFirstDeparture()
        {
            var input = new InputTestFixture();
            input.Setup();
            GameObject owner = null;
            try
            {
                Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!Maki.Initialized || Maki.Game?.Variables == null) &&
                    Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True);

                var variables = Maki.Game.Variables;
                Func<string, int> read = key => variables.GetInt(key);
                Action<string, int> write = (key, value) => variables.Set(key, value);
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                SeedChosenRoute(write, M03VoyageChoice.QiQueMerchant);
                AssertDepartureUnrecorded(read);

                owner = new GameObject("live M04 first departure");
                var continuation = owner.AddComponent<ReturnOpeningContinuation>();
                const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ReturnOpeningContinuation).GetField("onFinished", privateInstance)
                    .SetValue(continuation, new Action(() => { }));
                typeof(ReturnOpeningContinuation).GetMethod("QueueDockPreflight", privateInstance)
                    .Invoke(continuation, null);

                Button next = FindButton(owner, "M04 dock preflight advance");
                for (int page = 0; page < 3; page++)
                    next.onClick.Invoke();
                var dock = continuation.ActiveDockVerification;
                Assert.That(dock, Is.Not.Null);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                AssertWharfHasTheOnlyCameraController(dock);
                AssertDepartureUnrecorded(read);

                Vector2 beforePause = dock.PlayerPosition;
                input.Press(keyboard.escapeKey);
                yield return null;
                input.Release(keyboard.escapeKey);
                yield return null;
                Assert.That(continuation.ActiveDockVerification, Is.SameAs(dock), "Back must not exit the wharf.");
                var pauseCanvas = owner.GetComponentsInChildren<Canvas>()
                    .SingleOrDefault(canvas => canvas.name == "Story pause canvas");
                Assert.That(pauseCanvas, Is.Not.Null);
                var pauseButtons = pauseCanvas.GetComponentsInChildren<Button>();
                Button resume = pauseButtons.Single(button => button.name == "Story pause continue");
                Button exit = pauseButtons.Single(button => button.name == "Story pause return");
                Button audio = pauseButtons.Single(button => button.name == "Story pause audio");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(resume.navigation.selectOnDown, Is.SameAs(audio));
                bool mutedBeforePause = RpgAudioBus.IsMuted;
                Text audioCaption = audio.GetComponentInChildren<Text>();
                string captionBeforeMute = audioCaption.text;
                try
                {
                    audio.onClick.Invoke();
                    Assert.That(RpgAudioBus.IsMuted, Is.Not.EqualTo(mutedBeforePause));
                    Assert.That(audioCaption.text, Is.Not.EqualTo(captionBeforeMute));
                    Assert.That(continuation.ActiveDockVerification, Is.SameAs(dock));
                }
                finally
                {
                    if (RpgAudioBus.IsMuted != mutedBeforePause)
                        audio.onClick.Invoke();
                }
                RpgFrameCapture.CaptureStoryCanvas(pauseCanvas, "m04-live-wharf-pause");
                input.Press(keyboard.dKey);
                yield return null;
                input.Release(keyboard.dKey);
                yield return null;
                Assert.That(dock.PlayerPosition, Is.EqualTo(beforePause), "Movement cannot leak through the pause menu.");
                exit.onClick.Invoke();
                exit.onClick.Invoke();
                Assert.That(continuation.ActiveDockVerification, Is.SameAs(dock), "One frame must not confirm exit.");
                Assert.That(pauseCanvas.isActiveAndEnabled, Is.True);
                Assert.That(audio.gameObject.activeSelf, Is.False, "Exit confirmation is separate from audio settings.");
                Assert.That(resume.navigation.selectOnDown, Is.SameAs(exit));
                Assert.That(resume.GetComponentInChildren<Text>().text, Is.EqualTo(
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "取消" : "Cancel"));
                RpgFrameCapture.CaptureStoryCanvas(pauseCanvas, "m04-live-wharf-pause-exit-cancel");
                resume.onClick.Invoke();
                Assert.That(pauseCanvas.isActiveAndEnabled, Is.True, "Cancel returns to the pause menu.");
                Assert.That(audio.gameObject.activeSelf, Is.True);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(continuation.ActiveDockVerification, Is.SameAs(dock));
                Assert.That(dock.PlayerPosition, Is.EqualTo(beforePause));
                AssertDepartureUnrecorded(read);

                exit.onClick.Invoke();
                yield return null;
                UnityEngine.EventSystems.ExecuteEvents.Execute(resume.gameObject,
                    new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current),
                    UnityEngine.EventSystems.ExecuteEvents.cancelHandler);
                Assert.That(audio.gameObject.activeSelf, Is.True, "Controller Back cancels only the confirmation.");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);

                exit.onClick.Invoke();
                yield return null;
                input.Press(gamepad.startButton);
                yield return null;
                input.Release(gamepad.startButton);
                yield return null;
                Assert.That(audio.gameObject.activeSelf, Is.True, "The pause shortcut must cancel before resuming.");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                AssertDepartureUnrecorded(read);
                resume.onClick.Invoke();
                yield return null;
                Assert.That(pauseCanvas == null || !pauseCanvas.isActiveAndEnabled, Is.True);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                AssertDepartureUnrecorded(read);

                // The wharf uses the same remappable pause shortcut as the
                // rest of the story. Holding the opener cannot close it, and
                // holding the closer cannot open it again after context switch.
                input.Press(keyboard.tabKey);
                yield return null;
                yield return null;
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                    "Tab opens and holds the wharf pause.");
                input.Release(keyboard.tabKey);
                yield return null;
                input.Press(gamepad.startButton);
                yield return null;
                yield return null;
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                    "Start closes the pause without reopening it while held.");
                input.Release(gamepad.startButton);
                yield return null;

                input.Press(gamepad.startButton);
                yield return null;
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                    "Start also opens the wharf pause.");
                input.Release(gamepad.startButton);
                yield return null;
                input.Press(keyboard.tabKey);
                yield return null;
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                    "Tab also closes the wharf pause.");
                input.Release(keyboard.tabKey);
                yield return null;
                Assert.That(dock.PlayerPosition, Is.EqualTo(beforePause));
                Assert.That(continuation.ActiveDockVerification, Is.SameAs(dock));
                AssertDepartureUnrecorded(read);

                yield return Interact(input, keyboard);
                Assert.That(dock.Readiness, Is.Null, "The ledger cannot open while on the other side of the wharf.");

                // Visit the clerk first. A real ledger is available, but out-of-order
                // observation must not manufacture a ship, pilot, tender or berths.
                RpgInputAdapter.GameplayKeyboardInteractionLabel();
                var gameplay = Resources.Load<InputActionAsset>("Input/RpgControls").FindActionMap("Gameplay", true);
                var inspectAction = gameplay.FindAction("Ring", true);
                int keyboardBind = Enumerable.Range(0, inspectAction.bindings.Count).First(i =>
                    inspectAction.bindings[i].path.StartsWith("<Keyboard>/", StringComparison.Ordinal));
                int gamepadBind = Enumerable.Range(0, inspectAction.bindings.Count).First(i =>
                    inspectAction.bindings[i].path.StartsWith("<Gamepad>/", StringComparison.Ordinal));
                var savedBind = inspectAction.bindings[keyboardBind];
                var savedPadBind = inspectAction.bindings[gamepadBind];
                string languageBeforeProbe = RpgUiLocalization.Language;
                string alternateProbeLanguage = languageBeforeProbe == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English : RpgUiLocalization.Chinese;

                void RefreshWharfHint()
                {
                    RpgUiLocalization.SetLanguage(alternateProbeLanguage);
                    RpgUiLocalization.SetLanguage(languageBeforeProbe);
                }

                try
                {
                    inspectAction.ApplyBindingOverride(keyboardBind, string.Empty);
                    yield return WalkAxis(input, keyboard, dock, Key.D, 35.25f);
                    var hint = owner.GetComponentsInChildren<Text>(true)
                        .Single(label => label.transform.parent.name == "Dock interaction");
                    string pad = RpgInputAdapter.GameplayGamepadInteractionLabel();
                    Assert.That(pad, Is.Not.Empty);
                    Assert.That(RpgInputAdapter.GameplayKeyboardInteractionLabel(), Is.Empty);
                    Assert.That(hint.text, Is.EqualTo(pad + "    " +
                        RpgUiLocalization.Get("m04.dock.hud.action.ledger")));
                    yield return CaptureNativeShape(owner.transform, "m04-wharf-unbound-keyboard-320x800.png",
                        dock.PlayerPosition, "M04 wharf HUD", 320, 800);

                    string action = RpgUiLocalization.Get("m04.dock.hud.action.ledger");
                    inspectAction.ApplyBindingOverride(gamepadBind, string.Empty);
                    RefreshWharfHint();
                    Assert.That(RpgInputAdapter.GameplayGamepadInteractionLabel(), Is.Empty);
                    Assert.That(hint.text, Is.EqualTo(action), "No binding leaves only the action.");

                    inspectAction.ApplyBindingOverride(keyboardBind, savedBind);
                    RefreshWharfHint();
                    string key = RpgInputAdapter.GameplayKeyboardInteractionLabel();
                    Assert.That(key, Is.Not.Empty);
                    Assert.That(hint.text, Is.EqualTo(key + "    " + action), "Keyboard-only has no separator.");
                    inspectAction.ApplyBindingOverride(gamepadBind, savedPadBind);
                    RefreshWharfHint();
                    Assert.That(hint.text, Is.EqualTo(key + " / " + pad + "    " + action));
                }
                finally
                {
                    inspectAction.ApplyBindingOverride(keyboardBind, savedBind);
                    inspectAction.ApplyBindingOverride(gamepadBind, savedPadBind);
                    RpgUiLocalization.SetLanguage(languageBeforeProbe);
                }
                yield return Interact(input, keyboard);
                Assert.That(dock.Readiness, Is.Not.Null);
                Assert.That(dock.Readiness.ConfirmButton.interactable, Is.False);
                RpgFrameCapture.CaptureStoryCanvas(dock.Readiness.Details.GetComponentInParent<Canvas>(),
                    "m04-voyage-readiness-blocked");
                AssertDepartureUnrecorded(read);
                dock.Readiness.BackButton.onClick.Invoke();

                yield return WalkAxis(input, keyboard, dock, Key.A, 17.75f);
                yield return WalkAxis(input, keyboard, dock, Key.S, 13.75f);
                yield return Interact(input, keyboard);
                yield return WaitForWharfCameraOnHero(dock);
                AssertWharfHasTheOnlyCameraController(dock);
                string dockReply = RpgUiLocalization.Get("m04.dock.hud.a_yuan_reply");
                if (RpgUiLocalization.Language == RpgUiLocalization.English)
                {
                    Assert.That(dockReply, Does.Contain("I'll take the helm")
                        .And.Contain("tender's tied up east"));
                    Assert.That(owner.GetComponentsInChildren<Text>(false)
                        .Any(label => label.text != null && label.text.Contains(dockReply)), Is.True,
                        "The actual gangway HUD must display the compact English contractions.");
                }
                CaptureStoryGameView(owner.transform, "m04-live-wharf-gangway.png",
                    dock.PlayerPosition, "M04 wharf HUD", false);
                // Let the live URP/Cinemachine loop see the phone target before recording.
                yield return CaptureNativePortraitWharf(owner.transform, dock.PlayerPosition);
                // A short portrait has a different native world crop from 320x800.
                // Use the same real gangway, then continue the input path below.
                Vector2 shortPortraitHero = dock.PlayerPosition;
                Camera wharfCamera = Camera.main;
                RenderTexture wharfTarget = wharfCamera.targetTexture;
                Rect wharfRect = wharfCamera.rect;
                float wharfAspect = wharfCamera.aspect;
                yield return CaptureNativeShape(owner.transform, "m04-live-wharf-gangway-320x568.png",
                    shortPortraitHero, "M04 wharf HUD", 320, 568);
                Assert.That(dock.PlayerPosition, Is.EqualTo(shortPortraitHero));
                Assert.That(Camera.main, Is.SameAs(wharfCamera));
                Assert.That(wharfCamera.rect, Is.EqualTo(wharfRect));
                Assert.That(wharfCamera.aspect, Is.EqualTo(wharfAspect).Within(0.001f));
                Assert.That(wharfCamera.targetTexture, Is.EqualTo(wharfTarget),
                    "A one-off portrait capture must not leave the live camera on a test render target.");
                AssertDepartureUnrecorded(read);
                yield return CaptureNativeWideShapes(owner.transform, "m04-live-wharf-gangway",
                    dock.PlayerPosition, "M04 wharf HUD");

                yield return WalkAxis(input, keyboard, dock, Key.D, 28.25f);
                yield return WalkAxis(input, keyboard, dock, Key.S, 9.75f);
                yield return Interact(input, keyboard);
                yield return WalkAxis(input, keyboard, dock, Key.W, 15.25f);
                yield return WalkAxis(input, keyboard, dock, Key.D, 35.25f);
                input.Press(gamepad.buttonSouth);
                yield return null;
                yield return null;
                yield return null;
                Assert.That(dock.Readiness, Is.Not.Null);
                Assert.That(dock.Readiness.ConfirmButton.interactable, Is.True);
                RpgFrameCapture.CaptureStoryCanvas(dock.Readiness.Details.GetComponentInParent<Canvas>(),
                    "m04-voyage-readiness-ready");
                AssertDepartureUnrecorded(read,
                    "The button that opens the ledger must not confirm it in the same press.");
                input.Release(gamepad.buttonSouth);
                yield return null;
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(M04DepartureFacts.TryRead(read, out M04DepartureRecord? manifest), Is.True);
                Assert.That(manifest.Value.AssignedCrew, Is.EqualTo(3));
                Assert.That(manifest.Value.ReturneesToBook, Is.EqualTo(3));
                Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero);
                Assert.That(continuation.ActiveDockVerification, Is.Null);
                Assert.That(read(M05LandingFacts.ConfirmedKey), Is.Zero);
                yield return null;
                AssertWharfReleasedTheCamera(Camera.main);

                FindButton(owner, "M04 cast off confirm").onClick.Invoke();
                Assert.That(read(M04DepartureFacts.SailedKey), Is.EqualTo(1));
                ReadFogNight(continuation);
                Assert.That(FindButton(owner, "Fog helm hold").interactable, Is.True);
                Assert.That(read(M05LandingFacts.ConfirmedKey), Is.Zero);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
                input.TearDown();
            }
        }

        // M3: the wharf is framed by RpgCameraRig, the one camera controller
        // of every walkable world: a single Brain and pixel camera on the
        // Bootstrap camera, one live virtual camera, and a framing target that
        // follows the hero but never shows past the quay's 48 x 26 tiles.
        private static void AssertWharfHasTheOnlyCameraController(M04DockVerification dock)
        {
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            RpgCameraRig rig = dock.CameraRig;
            Assert.That(rig, Is.Not.Null, "The wharf must be framed by RpgCameraRig.");
            Assert.That(camera.GetComponents<RpgCameraRig>(), Is.EqualTo(new[] { rig }));
            Assert.That(camera.GetComponents<Unity.Cinemachine.CinemachineBrain>().Length, Is.EqualTo(1));
            Assert.That(camera.GetComponents<UnityEngine.Rendering.Universal.PixelPerfectCamera>().Length,
                Is.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<Unity.Cinemachine.CinemachineBrain>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length, Is.EqualTo(1),
                "No second brain may compete for the wharf camera.");
            Assert.That(rig.VirtualCamera, Is.Not.Null);
            Assert.That(rig.VirtualCamera.isActiveAndEnabled, Is.True);
            float halfHeight = ExpectedWorldHalfHeight(camera);
            Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(halfHeight).Within(0.001f));

            Vector3 target = rig.FramingTarget.position;
            Assert.That(target.y, Is.InRange(halfHeight - 0.01f, 26f - halfHeight + 0.01f),
                $"The wharf camera must stay on the quay. Target {target}.");
            Assert.That(target.x, Is.InRange(halfHeight - 0.01f, 48f - halfHeight + 0.01f),
                $"The wharf camera must stay on the quay. Target {target}.");
            Assert.That(Mathf.Abs(target.x * RpgCameraRig.PixelsPerUnit -
                Mathf.Round(target.x * RpgCameraRig.PixelsPerUnit)), Is.LessThan(0.001f),
                "The wharf framing must land on whole world pixels.");
            Assert.That(Mathf.Abs(target.y * RpgCameraRig.PixelsPerUnit -
                Mathf.Round(target.y * RpgCameraRig.PixelsPerUnit)), Is.LessThan(0.001f),
                "The wharf framing must land on whole world pixels.");
        }

        // A landscape screen shows the 320x180 view at a whole zoom plus the
        // extra world of its shape (the editor runner's 640x480 shows 320x240).
        private static float ExpectedWorldHalfHeight(Camera camera)
        {
            RenderTexture target = camera != null ? camera.targetTexture : null;
            int width = target != null ? target.width : Screen.width;
            int height = target != null ? target.height : Screen.height;
            return height > width
                ? RpgCameraRig.ReferenceHeight / (2f * RpgCameraRig.PixelsPerUnit)
                : RpgCameraRig.LandscapeWorldHalfHeight(width, height);
        }

        private static IEnumerator WaitForWharfCameraOnHero(M04DockVerification dock)
        {
            Transform target = dock.CameraRig.FramingTarget;
            float deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline &&
                (Mathf.Abs(Camera.main.transform.position.x - target.position.x) > 0.1f ||
                 Mathf.Abs(Camera.main.transform.position.y - target.position.y) > 0.1f))
                yield return new WaitForSecondsRealtime(0.05f);
            yield return new WaitForEndOfFrame();
            Assert.That(Mathf.Abs(Camera.main.transform.position.x - target.position.x), Is.LessThan(0.1f),
                "The Cinemachine wharf camera must settle on its framing target.");
            Assert.That(Mathf.Abs(Camera.main.transform.position.y - target.position.y), Is.LessThan(0.1f),
                "The Cinemachine wharf camera must settle on its framing target.");
        }

        private static void AssertWharfReleasedTheCamera(Camera camera)
        {
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.GetComponent<RpgCameraRig>() == null, Is.True,
                "Leaving the wharf must hand the Bootstrap camera back.");
            Assert.That(camera.GetComponent<Unity.Cinemachine.CinemachineBrain>() == null, Is.True);
            Assert.That(camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>() == null, Is.True);
            Assert.That(GameObject.Find("M04 wharf camera bounds") == null, Is.True);
        }

        private static void AssertDepartureUnrecorded(Func<string, int> read, string message = null)
        {
            Assert.That(M04DepartureFacts.TryRead(read, out M04DepartureRecord? record), Is.True);
            Assert.That(record, Is.Null, message);
            Assert.That(read(M04DepartureFacts.ConfirmedKey), Is.Zero, message);
            Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero, message);
        }

        private static IEnumerator WalkAxis(InputTestFixture input, Keyboard keyboard,
            M04DockVerification dock, Key key, float target)
        {
            bool horizontal = key == Key.A || key == Key.D;
            bool increasing = key == Key.D || key == Key.W;
            float deadline = Time.realtimeSinceStartup + 10f;
            input.Press(keyboard[key]);
            try
            {
                while (true)
                {
                    float position = horizontal ? dock.PlayerPosition.x : dock.PlayerPosition.y;
                    if (increasing ? position >= target : position <= target)
                        break;
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                        $"Wharf movement {key} towards {target} stalled at {dock.PlayerPosition}.");
                    yield return null;
                }
            }
            finally
            {
                input.Release(keyboard[key]);
            }
            yield return null;
        }

        private static IEnumerator Interact(InputTestFixture input, Keyboard keyboard)
        {
            input.Press(keyboard.eKey);
            yield return null;
            input.Release(keyboard.eKey);
            yield return null;
        }

        private static IEnumerator SurveyOuterBerth(M05RedSaltHarborSceneHost scene,
            InputTestFixture input, Keyboard keyboard, Func<string, int> read)
        {
            // Feed the real action maps to the live scene with deterministic
            // movement durations. No teleport, synthesized quest or second save.
            void Press(Key key, float seconds = 0f)
            {
                input.Press(keyboard[key]);
                InputSystem.Update();
                scene.Tick(seconds);
                input.Release(keyboard[key]);
                InputSystem.Update();
                scene.Tick(0f);
            }

            const string quest = "q.rsh.secure-tender-mooring";
            string progress = RpgMapExplorationTracker.QuestProgressKey(quest);
            string reward = RpgWorldOrkExplorationBridge.QuestRewardedKey(quest);
            var harbor = scene.Exploration;
            var rig = scene.CameraRig;
            Press(Key.D, 6f / harbor.Explorer.MoveSpeedTilesPerSecond);
            Vector2 pier = harbor.PlayerPosition;
            Assert.That(pier.x, Is.EqualTo(22.5f).Within(0.01f));
            Press(Key.E);
            var world = scene.ActiveSurvey;
            Assert.That(world, Is.Not.Null);
            Assert.That(world.CurrentMapId, Is.EqualTo(RpgWorldMapId.RedSaltHarbor));
            Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
            Assert.That(harbor.HeroVisual.ActorObject.activeInHierarchy, Is.False);
            Assert.That(harbor.TryInteractAtCurrentPosition(), Is.False);
            Assert.That(read(progress), Is.Zero);
            Assert.That(read(RpgMapExplorationTracker.MarkerDiscoveryKey("rsh.outer-berth")), Is.EqualTo(1));
            var hero = world.Host.HeroVisual.ActorObject.transform;
            yield return null;
            yield return new WaitForEndOfFrame();
            CaptureStoryGameView(world.Host.ChunkRenderer.RootObject.transform.parent,
                "m05-outer-berth-survey.png", hero.position, "", false);

            Press(Key.J);
            Assert.That(world.JournalPanel.IsVisible, Is.True);
            Assert.That(world.JournalPanel.TryClickTrackQuest(quest), Is.True);
            Assert.That(world.Host.Tracker.TrackedQuestId, Is.EqualTo(quest));
            Vector2 spawn = world.Host.PlayerPosition;
            Press(Key.A, 0.5f);
            Assert.That(world.Host.PlayerPosition, Is.EqualTo(spawn), "Journal owns the input.");
            yield return null;
            yield return new WaitForEndOfFrame();
            CaptureStoryGameView(world.Host.ChunkRenderer.RootObject.transform.parent,
                "m05-outer-berth-journal.png", hero.position, "", false);
            Press(Key.Escape);
            Assert.That(world.JournalPanel.IsVisible, Is.False);
            Assert.That(scene.ActiveSurvey, Is.SameAs(world));

            Press(Key.Tab);
            Assert.That(world.JournalPanel.IsVisible, Is.True);
            Assert.That(world.JournalPanel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.ActiveQuests));
            Press(Key.Escape);
            Assert.That(world.JournalPanel.IsVisible, Is.False);
            Assert.That(scene.ActiveSurvey, Is.SameAs(world));

            Press(Key.T);
            Assert.That(world.JournalPanel.IsVisible, Is.True);
            Assert.That(world.JournalPanel.CurrentTab, Is.EqualTo(RpgQuestJournalTab.FastTravelBeacons));
            Press(Key.D, 0.5f);
            Assert.That(world.Host.PlayerPosition, Is.EqualTo(spawn), "The beacon list owns the input.");
            Press(Key.Escape);
            Assert.That(world.JournalPanel.IsVisible, Is.False);
            Assert.That(scene.ActiveSurvey, Is.SameAs(world));

            Press(Key.M);
            Assert.That(world.MinimapHud.IsOverviewMode, Is.True);
            Press(Key.Escape);
            Assert.That(world.MinimapHud.IsOverviewMode, Is.False);
            Assert.That(scene.ActiveSurvey, Is.SameAs(world), "Back closes the map before returning to the quay.");
            Assert.That(world.CurrentMapId, Is.EqualTo(RpgWorldMapId.RedSaltHarbor));
            Assert.That(world.Host.PlayerPosition, Is.EqualTo(spawn));
            Assert.That(read(progress), Is.Zero, "UI shortcuts do not advance the rope objective.");

            Press(Key.E);
            Assert.That(read(progress), Is.Zero, "Being in the discovery radius is insufficient.");
            Press(Key.A, 5f / world.Host.BaseMoveSpeed);
            Press(Key.E);
            Press(Key.E);
            Assert.That(read(progress), Is.EqualTo(1), "The west post cannot secure the stern.");
            Assert.That(read(reward), Is.Zero);
            Press(Key.D, 10f / world.Host.BaseMoveSpeed);
            Press(Key.E);
            Assert.That(read(progress), Is.EqualTo(2));
            Assert.That(read(reward), Is.EqualTo(1));
            Press(Key.Escape);
            Assert.That(world.IsDisposed, Is.True);
            Assert.That(scene.ActiveSurvey, Is.Null);
            Assert.That(harbor.HeroVisual.ActorObject.activeInHierarchy, Is.True);
            Assert.That(scene.CameraRig, Is.SameAs(rig));
            Assert.That(harbor.PlayerPosition, Is.EqualTo(pier));
            Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
            yield return null;
            Assert.That(Vector2.Distance(rig.FramingTarget.position, pier), Is.LessThan(0.1f));
            Press(Key.E);
            Assert.That(scene.ActiveSurvey.Host.Tracker.GetQuestState(quest),
                Is.EqualTo(RpgLandmarkQuestState.Completed));
            Assert.That(scene.ActiveSurvey.Host.Bridge.IsQuestRewarded(quest), Is.True);
            Press(Key.Escape);
            Assert.That(read(M05LettersFacts.DecisionKey), Is.Zero);
            Assert.That(read(M05HarborVisitFacts.VisitedMaskKey), Is.Zero);
            yield return null;
        }

        // Place the player on a harbor tile, let the following camera catch
        // up, and capture the GameView there.
        private static IEnumerator CaptureHarborAt(RedSaltHarborExplorationHost harbor, GameObject owner,
            Vector2Int tile, string filename)
        {
            Assert.That(harbor.Explorer.TryPlaceAtWalkableTile(tile), Is.True, filename);
            harbor.StepExploration(Vector2.zero, 0.1f);
            Transform hero = harbor.HeroVisual.ActorObject.transform;
            for (int settle = 0; settle < 120 &&
                (Mathf.Abs(Camera.main.transform.position.x - hero.position.x) > 1f ||
                 Mathf.Abs(Camera.main.transform.position.y - hero.position.y) > 1f); settle++)
                yield return new WaitForSecondsRealtime(0.05f);
            yield return null;
            yield return new WaitForEndOfFrame();
            CaptureStoryGameView(owner.transform, filename, hero.position, "RedSalt", false);
        }

        private static IEnumerator CaptureMineCampAt(M06MineCampExplorationHost camp, Transform owner,
            Vector2Int tile, string filename)
        {
            Assert.That(camp.TryPlaceAtWalkableTile(tile), Is.True, filename);
            Transform hero = camp.HeroVisual.ActorObject.transform;
            // Batch mode can run dozens of frames before the damped camera
            // has advanced enough in seconds. Wait for the real image,
            // with a bounded deadline; don't bypass the framing assertions.
            float deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline &&
                (Mathf.Abs(Camera.main.transform.position.x - hero.position.x) > 1f ||
                 Mathf.Abs(Camera.main.transform.position.y - hero.position.y) > 1f))
                yield return new WaitForSecondsRealtime(0.05f);
            yield return new WaitForEndOfFrame();
            CaptureM06GameView(owner, filename, hero.position);
        }

        private static IEnumerator CaptureM07OverMineCamp(M06MineCampExplorationHost camp,
            RpgCameraRig rig, Transform owner, string filename)
        {
            Assert.That(rig, Is.Not.Null);
            Transform hero = camp.HeroVisual.ActorObject.transform;
            Transform target = rig.FramingTarget;
            // Wait for the damped camera to reach the lowered framing target.
            float deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline &&
                (Mathf.Abs(Camera.main.transform.position.x - target.position.x) > 0.25f ||
                 Mathf.Abs(Camera.main.transform.position.y - target.position.y) > 0.25f))
                yield return new WaitForSecondsRealtime(0.05f);
            yield return new WaitForEndOfFrame();

            // The M07 panel's top edge is at about 0.51 of the 960x540 frame.
            float visibleHeight = 2f * rig.VirtualCamera.Lens.OrthographicSize;
            float heroViewportY = 0.5f +
                (hero.position.y - Camera.main.transform.position.y) / visibleHeight;
            Assert.That(heroViewportY, Is.GreaterThan(0.55f),
                $"The frozen hero must sit above the M07 panel. Viewport y={heroViewportY}.");

            CaptureStoryGameView(owner, filename, hero.position, "M07 ", false);

            // The band above the panel shows the camp, not an empty screen.
            byte[] png = File.ReadAllBytes(Path.Combine("artifacts", "p0", "story", filename));
            var image = new Texture2D(2, 2);
            try
            {
                Assert.That(image.LoadImage(png), Is.True);
                Assert.That(image.width, Is.EqualTo(960));
                Assert.That(image.height, Is.EqualTo(540));
                Color32[] pixels = image.GetPixels32();
                var colors = new HashSet<int>();
                // Texture rows start at the bottom; the panel ends near row 274.
                for (int y = 290; y < image.height; y += 3)
                {
                    for (int x = 0; x < image.width; x += 7)
                    {
                        Color32 pixel = pixels[y * image.width + x];
                        colors.Add((pixel.r << 16) | (pixel.g << 8) | pixel.b);
                    }
                }
                Assert.That(colors.Count, Is.GreaterThan(6),
                    "The mine camp must stay visible above the M07 panel.");
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }

        private static void CaptureM06GameView(Transform owner, string filename, Vector3 heroPosition) =>
            CaptureStoryGameView(owner, filename, heroPosition, "M06 ", true);

        private static IEnumerator CaptureNativePortraitWharf(Transform owner, Vector3 heroPosition) =>
            CaptureNativePortrait(owner, "m04-live-wharf-gangway-320x800.png", heroPosition, "M04 wharf HUD");

        private static IEnumerator CaptureNativePortrait(Transform owner, string filename, Vector3 heroPosition,
            string canvasPrefix) =>
            CaptureNativeShape(owner, filename, heroPosition, canvasPrefix, 320, 800);

        // Ultrawide and 4:3 desktop screens (M3 multi-shape evidence): the same
        // live camera, after two real URP frames at that shape.
        private static IEnumerator CaptureNativeWideShapes(Transform owner, string stem, Vector3 heroPosition,
            string canvasPrefix, bool requireCameraRig = false)
        {
            yield return CaptureNativeShape(owner, stem + "-21x9.png", heroPosition, canvasPrefix, 1260, 540,
                requireCameraRig);
            yield return CaptureNativeShape(owner, stem + "-4x3.png", heroPosition, canvasPrefix, 960, 720,
                requireCameraRig);
        }

        private static IEnumerator CaptureNativeShape(Transform owner, string filename, Vector3 heroPosition,
            string canvasPrefix, int width, int height, bool requireCameraRig = false)
        {
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.isActiveAndEnabled, Is.True);
            RenderTexture previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            Rect previousRect = camera.rect;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            int renderedFrames = 0;
            void CountNativeFrame(UnityEngine.Rendering.ScriptableRenderContext context, Camera rendered)
            {
                if (rendered == camera && rendered.targetTexture == target)
                    renderedFrames++;
            }

            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += CountNativeFrame;
                for (int i = 0; i < 12 && renderedFrames < 2; i++)
                    yield return null;
                Assert.That(renderedFrames, Is.GreaterThanOrEqualTo(2),
                    "Use two real URP frames at this screen shape so the live Pixel Perfect and Cinemachine caches agree.");
                CaptureStoryGameView(owner, filename, heroPosition, canvasPrefix, requireCameraRig, width, height);
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= CountNativeFrame;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                camera.rect = previousRect;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void CaptureStoryGameView(Transform owner, string filename, Vector3 heroPosition,
            string canvasPrefix, bool requireCameraRig, int width = 960, int height = 540)
        {
            Assert.That(SystemInfo.graphicsDeviceType,
                Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null),
                "M06 GameView evidence requires a graphics-capable Unity runner.");

            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.orthographic, Is.True);

            Canvas[] canvases = owner.GetComponentsInChildren<Canvas>(true)
                .Where(canvas => canvas != null && canvas.isActiveAndEnabled &&
                    canvas.gameObject.name.StartsWith(canvasPrefix, StringComparison.Ordinal))
                .ToArray();
            Assert.That(canvases.Length, Is.GreaterThan(0));
            if (requireCameraRig)
            {
                Assert.That(canvases.Any(canvas =>
                    canvas.gameObject.name == "M06 mine camp HUD canvas"), Is.True);
                if (filename.Contains("reunion"))
                    Assert.That(canvases.Any(canvas =>
                        canvas.gameObject.name == "M06 pump room reunion canvas"), Is.True);
            }

            var rig = camera.GetComponent<RpgCameraRig>();
            if (requireCameraRig)
                Assert.That(rig?.VirtualCamera, Is.Not.Null);

            RenderMode[] previousModes = canvases.Select(canvas => canvas.renderMode).ToArray();
            Camera[] previousWorldCameras = canvases.Select(canvas => canvas.worldCamera).ToArray();
            float[] previousPlaneDistances = canvases.Select(canvas => canvas.planeDistance).ToArray();
            int[] previousSortingOrders = canvases.Select(canvas => canvas.sortingOrder).ToArray();
            int previousCullingMask = camera.cullingMask;
            float previousOrthographicSize = camera.orthographicSize;
            float previousAspect = camera.aspect;
            Rect previousRect = camera.rect;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            bool portrait = width < height;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();

            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            Texture2D frame = null;

            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                if (portrait)
                {
                    Assert.That(rig?.FillsPortrait, Is.True,
                        "The runtime harbor rig must opt into true portrait world framing.");
                    Assert.That(brain, Is.Not.Null);
                    Assert.That(brain.IsLiveChild(rig.VirtualCamera), Is.True,
                        "The active harbor camera, not another virtual camera, must own the shot.");
                    rig.RefreshFraming();
                    var pixelCamera = camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
                    Assert.That(pixelCamera, Is.Not.Null);
                    Assert.That(pixelCamera.cropFrame,
                        Is.EqualTo(UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame.None));
                    Assert.That(pixelCamera.refResolutionX, Is.EqualTo(144));
                    Assert.That(pixelCamera.assetsPPU, Is.EqualTo(RpgCameraRig.PixelsPerUnit));
                    TestContext.WriteLine($"{filename} phone after live frames: assetsPPU={pixelCamera.assetsPPU}; " +
                        $"URP zoom={pixelCamera.pixelRatio}; CM state lens={rig.VirtualCamera.State.Lens.OrthographicSize}; " +
                        $"output lens={camera.orthographicSize}");
                }
                else if (rig?.VirtualCamera != null)
                {
                    camera.orthographicSize = rig.VirtualCamera.Lens.OrthographicSize;
                }

                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                frame.Apply(false, false);
                Color32[] worldPixels = frame.GetPixels32();
                if (portrait)
                {
                    var pixelCamera = camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
                    float pixelsPerWorldUnit = Mathf.Abs(camera.WorldToScreenPoint(heroPosition + Vector3.up).y -
                        camera.WorldToScreenPoint(heroPosition).y);
                    int integerZoom = Mathf.Max(1, Mathf.Min(width / pixelCamera.refResolutionX,
                        height / pixelCamera.refResolutionY));
                    TestContext.WriteLine($"{filename} native portrait {width}x{height}; host={Screen.width}x{Screen.height}; " +
                        $"URP zoom={pixelCamera.pixelRatio}; vcam lens={rig.VirtualCamera.Lens.OrthographicSize}; " +
                        $"rendered lens={camera.orthographicSize}; viewport={camera.pixelRect}; px/world={pixelsPerWorldUnit}");
                    string evidenceFolder = Path.Combine("artifacts", "p0", "story");
                    Directory.CreateDirectory(evidenceFolder);
                    byte[] portraitWorldPng = frame.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(evidenceFolder, Path.GetFileNameWithoutExtension(filename) + "-world.png"),
                        portraitWorldPng);
                    Assert.That(pixelsPerWorldUnit, Is.EqualTo(integerZoom * RpgCameraRig.PixelsPerUnit).Within(0.5f),
                        $"At {width}x{height}, the harbor must use the expected {integerZoom}x integer world scale.");
                    int worldRows = 0;
                    for (int y = 0; y < height; y++)
                    {
                        int colored = 0;
                        for (int x = 0; x < width; x++)
                        {
                            Color32 p = worldPixels[y * width + x];
                            if (p.r + p.g + p.b > 42) colored++;
                        }
                        if (colored >= width / 8) worldRows++;
                    }
                    Assert.That(worldRows, Is.GreaterThanOrEqualTo(height * 3 / 4),
                        "Full portrait renders must show the quay, not just the old 180-row landscape strip.");
                }

                for (int index = 0; index < canvases.Length; index++)
                {
                    Canvas canvas = canvases[index];
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    // Keep original HUD ordering while preserving the same
                    // foreground position as the real ScreenSpaceOverlay.
                    // New map props use row-based sorting orders up to 206.
                    canvas.sortingOrder = previousSortingOrders[index] + 1000;
                    camera.cullingMask |= 1 << canvas.gameObject.layer;
                }

                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                frame.Apply(false, false);
                Color32[] finalPixels = frame.GetPixels32();

                int changedSamples = 0;
                var sampledColors = new HashSet<int>();
                for (int index = 0; index < finalPixels.Length; index += 3)
                {
                    Color32 before = worldPixels[index];
                    Color32 after = finalPixels[index];
                    int difference = Math.Abs((int)before.r - after.r) +
                        Math.Abs((int)before.g - after.g) + Math.Abs((int)before.b - after.b);
                    if (difference > 24) changedSamples++;
                    if (index % 127 == 0)
                    {
                        sampledColors.Add((after.r << 24) | (after.g << 16) |
                            (after.b << 8) | after.a);
                    }
                }

                Assert.That(changedSamples, Is.GreaterThan(100),
                    "M06 GameView capture must composite the live UGUI canvas over the mine-camp world.");
                Assert.That(sampledColors.Count, Is.GreaterThan(6),
                    "M06 GameView capture must retain the scene's pixel-art color detail.");

                Vector3 viewport = camera.WorldToViewportPoint(heroPosition);
                Assert.That(viewport.z, Is.GreaterThan(0f),
                    $"M06 hero must be in front of the live camera. Hero={heroPosition}, camera={camera.transform.position}.");
                Assert.That(viewport.x, Is.InRange(0.02f, 0.98f),
                    $"M06 hero must remain horizontally visible. Viewport={viewport}, camera={camera.transform.position}, target={rig?.FramingTarget?.position}.");
                Assert.That(viewport.y, Is.InRange(0.02f, 0.98f),
                    $"M06 hero must remain vertically visible. Viewport={viewport}, camera={camera.transform.position}, target={rig?.FramingTarget?.position}, lens={camera.orthographicSize}.");

                string directory = Path.Combine("artifacts", "p0", "story");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, filename);
                File.WriteAllBytes(path, frame.EncodeToPNG());
                Assert.That(new FileInfo(path).Length, Is.GreaterThan(1024));
            }
            finally
            {
                try
                {
                    for (int index = 0; index < canvases.Length; index++)
                    {
                        Canvas canvas = canvases[index];
                        if (canvas == null) continue;
                        canvas.renderMode = previousModes[index];
                        canvas.worldCamera = previousWorldCameras[index];
                        canvas.planeDistance = previousPlaneDistances[index];
                        canvas.sortingOrder = previousSortingOrders[index];
                    }

                    camera.cullingMask = previousCullingMask;
                    camera.orthographicSize = previousOrthographicSize;
                    camera.aspect = previousAspect;
                    camera.targetTexture = previousTarget;
                    camera.rect = previousRect;
                    if (portrait)
                        rig.RefreshFraming();
                }
                finally
                {
                    RenderTexture.active = previousActive;
                    RenderTexture.ReleaseTemporary(target);
                    if (frame != null) UnityEngine.Object.Destroy(frame);
                    Canvas.ForceUpdateCanvases();
                }
            }
        }

        // SCENE_SCRIPT_M05 一·海峡听雾: the story reads the first night's
        // talk before the listening and its last words after a cleared reef.
        private static void ReadFogNight(ReturnOpeningContinuation continuation)
        {
            M04ToM05SeaCrossingHost crossing = continuation.ActiveSeaCrossing;
            Assert.That(crossing, Is.Not.Null);
            Assert.That(crossing.ShowFogNightDialogue, Is.True);
            M05FogNightCard card = crossing.FogNightCard;
            Assert.That(card, Is.Not.Null, "The first night is read around the listening.");
            card.Pager.FinishAll();
            card.ContinueButton.onClick.Invoke();
            Assert.That(crossing.FogNightCard, Is.Null);
        }

        private static Button FindButton(GameObject owner, string name)
        {
            return owner.GetComponentsInChildren<Button>(true)
                .Single(b => b.gameObject.name == name);
        }

        // A held answer waits until the whole conversation has been read:
        // turn every page first, as a player pressing ▼ would. In play a
        // page that is still typing takes one press to finish and one to
        // turn, and spoken lines each have their own page (nameplate).
        private static void ReadThrough(RpgDialoguePager pager)
        {
            if (pager == null) return;
            pager.Sync();
            int budget = 2 * pager.PageCount + 2;
            for (int turns = 0; turns < budget && pager.HasMorePages; turns++)
                pager.NextButton.onClick.Invoke();
            Assert.That(pager.HasMorePages, Is.False, "The conversation must be readable to its end.");
        }

        // Stand on a harbor character's tile and talk to them (the routes
        // themselves are walked in RedSaltHarborExplorationHostTests).
        private static void VisitHarbor(RedSaltHarborExplorationHost harbor, float x, float y)
        {
            Assert.That(harbor.Explorer.TryPlaceAtWalkableTile(
                new Vector2Int(Mathf.FloorToInt(x), Mathf.FloorToInt(y))), Is.True);
            Assert.That(harbor.TryInteractAtCurrentPosition(), Is.True,
                $"Someone must be there to talk to at ({x}, {y}).");
        }
    }
}
