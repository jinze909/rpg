using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampExplorationHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(
            Dictionary<string, int> values,
            M05LetterDecision? letterDecision = M05LetterDecision.TakePacket)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            if (letterDecision.HasValue)
                Assert.That(M05LettersFacts.TryRecord(letterDecision.Value, read, write), Is.True);
        }

        [Test]
        public void HostRequiresVerifiedM05LandingToOpenReconOrReunion()
        {
            var root = new GameObject("M06 host unverified landing");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.FindNearbyInteractableTriggerId(), Is.Null);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False);

                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False);
                Assert.That(host.IsDialogueOpen, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SearchingFromTheMineGateDoesNotReadDistantJourneyFacts()
        {
            var root = new GameObject("M06 distant prompts");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            int landingReads = 0;
            try
            {
                using (var host = new M06MineCampExplorationHost(root.transform, key =>
                {
                    if (key == M05LandingFacts.ConfirmedKey) landingReads++;
                    return read(key);
                }, (key, value) => values[key] = value))
                {
                    landingReads = 0;
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.Null);
                    Assert.That(landingReads, Is.Zero);

                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                    landingReads = 0;
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.recon.escort-schedule"));
                    Assert.That(landingReads, Is.EqualTo(1), "Only the nearby clue should verify the landing.");

                    values[M05LandingFacts.ConfirmedKey] = 0;
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.Null,
                        "A nearby clue must still honor live landing eligibility.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PumpPromptAndMinimapMatchTheActualEntryGateWhenLetterFactsAreMalformed()
        {
            var root = new GameObject("M06 pump entry gate");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            try
            {
                using (var host = new M06MineCampExplorationHost(root.transform,
                    read, (key, value) => values[key] = value))
                {
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                    Assert.That(host.PromptBanner.text, Is.Not.Empty);
                    Assert.That(host.MinimapHud.ActiveBeaconCount, Is.EqualTo(5));
                    var minimapCanvas = host.MinimapHud.Panel.GetComponentInParent<Canvas>();
                    // Move the player dot away from the pump dot for the two images.
                    // The actual interaction checks below still take place at the pump.
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                    SoundwellSmokeHost.CaptureStoryCanvas(minimapCanvas, "m06-pump-minimap-available");
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);

                    int savedAnswer = read(M05LettersFacts.DecisionKey);
                    values[M05LettersFacts.DecisionKey] = 999;
                    host.RefreshHud();
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.Null);
                    Assert.That(host.PromptBanner.text, Is.Empty);
                    Assert.That(host.MinimapHud.ActiveBeaconCount, Is.EqualTo(4));
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                    SoundwellSmokeHost.CaptureStoryCanvas(minimapCanvas, "m06-pump-minimap-unavailable");
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                    Assert.That(host.TryInteractAtCurrentPosition(), Is.False);
                    Assert.That(host.IsDialogueOpen, Is.False);
                    Assert.That(read(M05LettersFacts.DecisionKey), Is.EqualTo(999));

                    values[M05LettersFacts.DecisionKey] = savedAnswer;
                    host.RefreshHud();
                    Assert.That(host.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                    Assert.That(host.MinimapHud.ActiveBeaconCount, Is.EqualTo(5));
                    Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                    Assert.That(host.IsDialogueOpen, Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PumpPromptShowsTheGameplayInteractionKeysInBothLanguages()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            // Complete shared input initialization before applying temporary overrides.
            SoundwellInputAdapter.GameplayKeyboardInteractionLabel();
            var asset = Resources.Load<InputActionAsset>("Input/SoundwellControls");
            var ring = asset.FindActionMap("Gameplay", true).FindAction("Ring", true);
            int keyboard = -1;
            int gamepad = -1;
            for (int i = 0; i < ring.bindings.Count; i++)
            {
                if (ring.bindings[i].path.StartsWith("<Keyboard>/", StringComparison.Ordinal))
                    keyboard = i;
                else if (ring.bindings[i].path.StartsWith("<Gamepad>/", StringComparison.Ordinal))
                    gamepad = i;
            }
            Assert.GreaterOrEqual(keyboard, 0);
            Assert.GreaterOrEqual(gamepad, 0);
            var oldKeyboard = ring.bindings[keyboard];
            var oldGamepad = ring.bindings[gamepad];
            string previousLanguage = SoundwellUiLocalization.Language;
            var root = new GameObject("M06 interaction prompt");
            try
            {
                ring.ApplyBindingOverride(keyboard, "<Keyboard>/k");
                ring.ApplyBindingOverride(gamepad, "<Gamepad>/buttonNorth");
                string keyLabel = ring.GetBindingDisplayString(keyboard);
                string padLabel = ring.GetBindingDisplayString(gamepad);
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                using (var host = new M06MineCampExplorationHost(root.transform,
                    Reader(values), (key, value) => values[key] = value))
                {
                    Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                    Assert.That(host.PromptBanner.text,
                        Is.EqualTo("[" + keyLabel + " / " + padLabel + "] Meet Shen Li at the Main Pump"));
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    Assert.That(host.PromptBanner.text,
                        Is.EqualTo("[" + keyLabel + " / " + padLabel + "] 走近主排水泵与沈砾会合"));
                    ring.ApplyBindingOverride(keyboard, "");
                    host.RefreshHud();
                    Assert.That(host.PromptBanner.text,
                        Is.EqualTo("[" + padLabel + "] 走近主排水泵与沈砾会合"));
                }
            }
            finally
            {
                ring.ApplyBindingOverride(keyboard, oldKeyboard);
                ring.ApplyBindingOverride(gamepad, oldGamepad);
                SoundwellUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WalkingBetweenDistrictsClearsStaleNameInCorridorAndBlocksWalls()
        {
            var root = new GameObject("M06 host movement");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = SoundwellUiLocalization.Language;
            M06MineCampExplorationHost host = null;
            try
            {
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.CurrentDistrict.HasValue, Is.True);
                Assert.That(host.CurrentDistrict.Value.Id, Is.EqualTo("minecamp.south-gate"));
                Assert.That(host.DistrictBanner.text, Does.Contain("矿营入山口"));
                // The district sits on a dark plate in the top-left corner; the
                // interact prompt plate shows only when there is something to do.
                var badge = (RectTransform)host.DistrictBanner.transform.parent;
                Assert.That(badge.GetComponent<UnityEngine.UI.Image>(), Is.Not.Null);
                Assert.That(badge.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
                GameObject promptPlate = host.PromptBanner.transform.parent.gameObject;
                Assert.That(promptPlate.activeSelf, Is.EqualTo(host.PromptBanner.text.Length > 0));

                // Place into connector corridor between SouthGate and EscortCheckpost.
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(30, 12)), Is.True);
                Assert.That(host.CurrentDistrict.HasValue, Is.False);
                Assert.That(host.DistrictBanner.text, Does.Contain("赤盐矿营连廊"));

                // Walk east into EscortCheckpost.
                for (int i = 0; i < 12; i++)
                    host.StepMovement(Vector2.right, 0.1f);
                Assert.That(host.CurrentDistrict.HasValue, Is.True);
                Assert.That(host.CurrentDistrict.Value.Id, Is.EqualTo("minecamp.escort-checkpost"));

                // Walking into solid outer wall at (0,0) is rejected.
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(0, 0)), Is.False);
            }
            finally
            {
                host?.Dispose();
                SoundwellUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InspectingReconLeadsAtTheirPhysicalTriggersPersistsAcrossHostReload()
        {
            var root = new GameObject("M06 host recon");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.ObservedReconCount, Is.Zero);

                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.recon.escort-schedule"));
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(host.ActiveReconView, Is.Not.Null);
                Assert.That(host.StepMovement(Vector2.right, 0.2f), Is.False,
                    "Movement must lock while a dialogue view is open.");

                var recon = host.ActiveReconView;
                var group = recon.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(recon.ConfirmButton.IsInteractable(), Is.False);
                recon.ConfirmButton.onClick.Invoke();
                Assert.That(host.IsDialogueOpen, Is.True);
                Assert.That(host.ObservedReconCount, Is.Zero);
                group.interactable = true;
                recon.Panel.gameObject.SetActive(false);
                recon.ConfirmButton.onClick.Invoke();
                Assert.That(host.ObservedReconCount, Is.Zero);
                recon.Panel.gameObject.SetActive(true);
                recon.ConfirmButton.onClick.Invoke();
                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(host.ObservedReconCount, Is.EqualTo(1));
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False,
                    "Already inspected lead must not re-open at the same anchor.");

                // Reload host and verify persistence.
                host.Dispose();
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.ObservedReconCount, Is.EqualTo(1));
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StaleReconViewCannotSaveIntoIdenticalSecondVoyage()
        {
            var root = new GameObject("M06 old recon view versus next voyage");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                var oldView = host.ActiveReconView;
                int oldSequence = read(M05LandingFacts.ArrivalSequenceKey);

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                SeedVerifiedM05Arrival(values);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(oldSequence));
                Assert.Throws<InvalidOperationException>(() =>
                    oldView.ConfirmButton.onClick.Invoke());
                Assert.That(read(M06MineCampReconFacts.ObservedMaskKey), Is.Zero);
                Assert.That(host.ActiveReconView, Is.SameAs(oldView),
                    "A rejected stale save leaves the old conversation retryable.");

                host.Dispose();
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                host.ActiveReconView.ConfirmButton.onClick.Invoke();
                Assert.That(read(M06MineCampReconFacts.ObservedMaskKey), Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WalkingToPumpHallCompletesReunionAndSettlesRescuePlan()
        {
            var root = new GameObject("M06 host reunion");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.RescuePlanSettled, Is.False);

                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(host.ActiveReunionView, Is.Not.Null);

                var reunion = host.ActiveReunionView;
                reunion.GreetingBringBackButton.onClick.Invoke();
                reunion.AdvanceButton.onClick.Invoke();
                Assert.That(reunion.Session.Stage, Is.EqualTo(M06ReunionStage.LetterHandoff));
                reunion.TaoJiLetterButton.onClick.Invoke();
                reunion.LedgerLetterButton.onClick.Invoke();
                reunion.ReturnedLetterButton.onClick.Invoke();
                reunion.AdvanceButton.onClick.Invoke();
                reunion.AdvanceButton.onClick.Invoke();
                Assert.That(reunion.Session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                host.ActiveReunionView.ShenWaitButton.onClick.Invoke();
                host.ActiveReunionView.OfficialHandoverButton.onClick.Invoke();

                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(host.RescuePlanSettled, Is.True);
                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Plan, Is.EqualTo(M06RescuePlan.OfficialHandover));
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False,
                    "Settled reunion must not re-open.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OldPumpRoomViewCannotSettleIdenticalReplayedLanding()
        {
            var root = new GameObject("M06 stale pump room view");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: null);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                var oldView = host.ActiveReunionView;
                oldView.GreetingBringBackButton.onClick.Invoke();
                oldView.AdvanceButton.onClick.Invoke();
                oldView.AdvanceButton.onClick.Invoke();
                oldView.ShenWaitButton.onClick.Invoke();
                Assert.That(oldView.Session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                int oldSequence = read(M05LandingFacts.ArrivalSequenceKey);

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                SeedVerifiedM05Arrival(values, letterDecision: null);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(oldSequence));
                Assert.Throws<InvalidOperationException>(() =>
                    oldView.OfficialHandoverButton.onClick.Invoke());
                Assert.That(read(M06RescuePlanFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveReunionView, Is.SameAs(oldView));

                host.Dispose();
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                var freshView = host.ActiveReunionView;
                freshView.GreetingBringBackButton.onClick.Invoke();
                freshView.AdvanceButton.onClick.Invoke();
                freshView.AdvanceButton.onClick.Invoke();
                freshView.ShenWaitButton.onClick.Invoke();
                freshView.OfficialHandoverButton.onClick.Invoke();
                Assert.That(host.RescuePlanSettled, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ArrivalReadClosingDialogueCannotPersistRecon()
        {
            AssertArrivalReadClosingDialogueCannotPersistReconOrRescuePlan(false);
        }

        [Test]
        public void ArrivalReadClosingDialogueCannotPersistRescuePlan()
        {
            AssertArrivalReadClosingDialogueCannotPersistReconOrRescuePlan(true);
        }

        private static void AssertArrivalReadClosingDialogueCannotPersistReconOrRescuePlan(bool reunion)
        {
            var root = new GameObject("M06 dialogue closes during fact read");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: null);
            var read = Reader(values);
            M06MineCampExplorationHost host = null;
            bool closeOnArrival = false;
            int writes = 0;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, key =>
                {
                    int value = read(key);
                    if (closeOnArrival && key == M05LandingFacts.ArrivalSequenceKey)
                    {
                        closeOnArrival = false;
                        host.Dispose();
                    }
                    return value;
                }, (key, value) =>
                {
                    writes++;
                    values[key] = value;
                });
                Assert.That(host.TryPlaceAtWalkableTile(reunion
                    ? new Vector2Int(54, 36) : new Vector2Int(42, 12)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                Action submit;
                if (reunion)
                {
                    var view = host.ActiveReunionView;
                    view.GreetingBringBackButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    view.ShenWaitButton.onClick.Invoke();
                    Assert.That(view.Session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                    var button = view.OfficialHandoverButton;
                    submit = () => button.onClick.Invoke();
                }
                else
                {
                    var button = host.ActiveReconView.ConfirmButton;
                    submit = () => button.onClick.Invoke();
                }
                writes = 0;
                closeOnArrival = true;
                Assert.Throws<InvalidOperationException>(() => submit());
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(writes, Is.Zero);
                Assert.That(read(M06MineCampReconFacts.ObservedMaskKey), Is.Zero);
                Assert.That(read(M06RescuePlanFacts.ConfirmedKey), Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PumpRoomViewRetriesCommittedPlanAfterLostAcknowledgement()
        {
            var root = new GameObject("M06 pump plan lost ack");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: null);
            Func<string, int> read = Reader(values);
            int committed = 0;
            Action<string, int> write = (key, value) =>
            {
                values[key] = value;
                if (key == M06RescuePlanFacts.ConfirmedKey && value == 1 && ++committed == 1)
                    throw new InvalidOperationException("Lost acknowledgement");
            };
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                var view = host.ActiveReunionView;
                view.GreetingBringBackButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                view.ShenWaitButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                Assert.Throws<InvalidOperationException>(() =>
                    view.OfficialHandoverButton.onClick.Invoke());
                Assert.That(host.IsDialogueOpen, Is.True);
                Assert.That(host.RescuePlanSettled, Is.True);
                view.OfficialHandoverButton.onClick.Invoke();
                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(view.Session.Stage, Is.EqualTo(M06ReunionStage.Completed));
                Assert.That(committed, Is.EqualTo(1));
                Assert.That(host.TryInteractAtCurrentPosition(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        [Test]
        public void DestroyedReconCanvasReleasesDialogueLockAndAllowsReopening()
        {
            var root = new GameObject("M06 recon destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                M06MineCampReconView oldView = host.ActiveReconView;
                Canvas canvas = oldView.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                Assert.That(oldView.IsDisposed, Is.True);
                Assert.That(host.ActiveReconView, Is.Null);
                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(host.ActiveReconView, Is.Not.Null);
                Assert.That(host.ActiveReconView, Is.Not.SameAs(oldView));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedPumpRoomCanvasReleasesDialogueLockAndAllowsReopening()
        {
            var root = new GameObject("M06 pump room destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: null);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(host.TryPlaceAtWalkableTile(new Vector2Int(54, 36)), Is.True);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                M06PumpRoomReunionView oldView = host.ActiveReunionView;
                Canvas canvas = oldView.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                Assert.That(oldView.IsDisposed, Is.True);
                Assert.That(host.ActiveReunionView, Is.Null);
                Assert.That(host.IsDialogueOpen, Is.False);
                Assert.That(host.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(host.ActiveReunionView, Is.Not.Null);
                Assert.That(host.ActiveReunionView, Is.Not.SameAs(oldView));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
