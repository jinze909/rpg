using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06ToCampaignEntryHandoffTests
    {
        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(Dictionary<string, int> values, M06RescuePlan plan)
        {
            SeedVerifiedM05Landing(values, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
            {
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            }
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        // Seran's packet was left for the next boat: no letter reaches Tao Ji,
        // so the player never meets her in the pump room.
        private static void SeedM06WithoutCarriedLetters(Dictionary<string, int> values)
        {
            SeedVerifiedM05Landing(values, M05LetterDecision.LeaveForNextBoat);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true, M06LetterDeliveryOutcome.NotCarried, true),
                read, write), Is.True);
        }

        // A legacy unsigned M06 plan stays readable without the per-recipient
        // proof. Its letter mask belongs to another arrival, so it is stale.
        private static void SeedLegacyM06WithStaleLetterMask(Dictionary<string, int> values)
        {
            SeedVerifiedM05Landing(values, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            values[M06FamilyLetterDeliveryFacts.StatusMaskKey] = 57;
            values[M06FamilyLetterDeliveryFacts.ArrivalIdentityKey] =
                read(M05LandingFacts.ArrivalSequenceKey) + 2;
            values[M06RescuePlanFacts.PendingSignatureKey] = 0;
            values[M06RescuePlanFacts.PlanKey] = (int)M06RescuePlan.OfficialHandover;
            values[M06RescuePlanFacts.UsableCapacityKey] = 1;
            values[M06RescuePlanFacts.LetterDeliveryKey] =
                (int)M06LetterDeliveryOutcome.DeliveredWithPending;
            values[M06RescuePlanFacts.RetaliationHeardKey] = 1;
            values[M06RescuePlanFacts.ShenResponseKey] = 0;
            values[M06RescuePlanFacts.ConfirmedKey] = 1;
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True, "The legacy unsigned plan must stay readable.");
            Assert.That(M06FamilyLetterDeliveryFacts.TryRead(
                read, out M06FamilyLetterDeliverySnapshot letters), Is.True);
            Assert.That(letters.IsHandled(M06FamilyLetterRecipient.TaoJi), Is.False,
                "A letter mask from another arrival must not count for this voyage.");
        }

        private static void SeedVerifiedM05Landing(
            Dictionary<string, int> values, M05LetterDecision letterDecision)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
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
            Assert.That(M05LettersFacts.TryRecord(letterDecision, read, write), Is.True);
        }

        private static bool Chinese => RpgUiLocalization.Language == RpgUiLocalization.Chinese;

        private static string TaoJiAnswerLine => Chinese ? "陶霁：“在。”" : "Tao Ji: \"Here.\"";

        private static string TaoJiSilenceLine =>
            Chinese ? "码头上没人应声" : "No one answers on the pier";

        private static string RollCallText(M07ExtractionNightView view) =>
            view.Pager != null ? view.Pager.FullText : view.Body.text;

        private static Camera CreateCamera(GameObject root)
        {
            var cameraGo = new GameObject("M06ToCampaignCamera", typeof(Camera));
            cameraGo.transform.SetParent(root.transform, false);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            return camera;
        }

        private static void OpenM07FromPump(M06MineCampSceneHost sceneHost)
        {
            Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
            Assert.That(sceneHost.Exploration.FindNearbyInteractableTriggerId(),
                Is.EqualTo("m06.pump-reunion"));
            Assert.That(sceneHost.Exploration.TryInteractAtCurrentPosition(), Is.True);
            Assert.That(sceneHost.ActiveExtractionNight, Is.Not.Null);
            Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);
        }

        private static bool HasNamedChild(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Any(t => t.name == name);

        // The camp stays rendered behind the bottom M07 panel; no camp title,
        // prompt or minimap competes with it, and the hero cannot act.
        private static void AssertCampFrozenBehindM07(M06MineCampSceneHost sceneHost)
        {
            M06MineCampExplorationHost camp = sceneHost.Exploration;
            Assert.That(camp, Is.Not.Null, "The camp world must stay behind the M07 panel.");
            Assert.That(camp.IsDisposed, Is.False);
            Assert.That(camp.IsFrozen, Is.True);
            Assert.That(sceneHost.CameraRig, Is.Not.Null);
            Assert.That(sceneHost.CameraRig.VirtualCamera, Is.Not.Null);
            Assert.That(camp.HeroVisual.ActorObject.activeInHierarchy, Is.True);
            Assert.That(camp.ChunkRenderer.RootObject.activeInHierarchy, Is.True);
            Assert.That(camp.DistrictBanner.gameObject.activeInHierarchy, Is.False,
                "The camp district badge must not overlap the M07 heading.");
            Assert.That(camp.PromptBanner.gameObject.activeInHierarchy, Is.False);
            Assert.That(camp.MinimapHud.Panel.gameObject.activeInHierarchy, Is.False,
                "The minimap title must not overlap the M07 panel.");
            Assert.That(sceneHost.IsDisposed, Is.False);
        }

        private static void AdvanceM07ToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
        }

        // Read the four pages of the voyage home and close its roster.
        private static void CompleteReturnVoyage(M07ExtractionNightView view)
        {
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            for (int page = 0; page < 4; page++)
                view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
        }

        private static void CompleteM08Winch(M08FirstWinchOrderView view)
        {
            view.PrimaryButton.onClick.Invoke();
            view.SecondaryButton.onClick.Invoke();
            view.PrimaryButton.onClick.Invoke();
            view.SecondaryButton.onClick.Invoke();
            view.PrimaryButton.onClick.Invoke();
            Assert.That(view.Session.IsCompleted, Is.True);
        }

        [Test]
        public void SettledM06OffersAndInvokesNightExtractionProceedCallbackOnlyWhenWired()
        {
            var root = new GameObject("M06ProceedTriggerRoot");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampExplorationHost unwired = null;
            M06MineCampExplorationHost wired = null;
            try
            {
                // Default unwired host preserves legacy behavior: settled pump offers nothing.
                unwired = new M06MineCampExplorationHost(root.transform, read, write);
                Assert.That(unwired.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
                Assert.That(unwired.FindNearbyInteractableTriggerId(), Is.Null);
                unwired.Dispose();
                unwired = null;

                // Wired host offers the pump trigger to proceed into M07 night extraction.
                int proceedCalls = 0;
                wired = new M06MineCampExplorationHost(
                    root.transform, read, write, () => proceedCalls++);
                Assert.That(wired.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
                Assert.That(wired.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));

                // Any partial/persisted M07 payload must fail closed and suppress the pump trigger.
                values[M07ExtractionFacts.ExecutedRouteKey] = 1;
                wired.RefreshHud();
                Assert.That(wired.FindNearbyInteractableTriggerId(), Is.Null);
                Assert.That(wired.TryInteractAtCurrentPosition(), Is.False);
                Assert.That(proceedCalls, Is.Zero);
                Assert.That(read(M07ExtractionFacts.ExecutedRouteKey), Is.EqualTo(1));
                values.Remove(M07ExtractionFacts.ExecutedRouteKey);
                wired.RefreshHud();
                Assert.That(wired.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));

                Assert.That(wired.TryInteractAtCurrentPosition(), Is.True);
                Assert.That(proceedCalls, Is.EqualTo(1));
            }
            finally
            {
                unwired?.Dispose();
                wired?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MineCampSceneHostBridgesSettledM06IntoM07M08WorkshopAndNightTown()
        {
            var root = new GameObject("M06ToCampaignSceneHostRoot");
            Camera camera = CreateCamera(root);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exitCount = 0;
                sceneHost = new M06MineCampSceneHost(
                    root.transform, camera, read, write, () => exitCount++);

                // 1. Interact at the main pump after M06 rescue plan is settled -> opens M07.
                Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
                Assert.That(sceneHost.Exploration.FindNearbyInteractableTriggerId(), Is.EqualTo("m06.pump-reunion"));
                Assert.That(sceneHost.Exploration.TryInteractAtCurrentPosition(), Is.True);

                AssertCampFrozenBehindM07(sceneHost);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Not.Null);
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
                Assert.That(sceneHost.IsDisposed, Is.False);
                Assert.That(exitCount, Is.Zero);

                // Complete M07 dock roll call.
                M07ExtractionNightView night = sceneHost.ActiveExtractionNight.ActiveView;
                AdvanceM07ToDockRollCall(night);
                night.LiangStayButton.onClick.Invoke();
                Assert.That(sceneHost.ActiveExtractionNight.IsCompleted, Is.True);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? m07), Is.True);
                Assert.That(m07.HasValue && m07.Value.TaoJiRescued, Is.True,
                    "Tao Ji received her letter in M06, so she answers the dock roll call.");

                // The committed roll call keeps M07 open for the voyage home;
                // the camp stays alive (hidden) until the roster closes.
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.SameAs(night));
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
                Assert.That(sceneHost.Exploration, Is.Not.Null);
                Assert.That(sceneHost.IsCampHiddenForVoyage, Is.True);
                CompleteReturnVoyage(night);
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Null);
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                    Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));

                // 2. Tick advances M07 -> ReturnCampaignEntryHost (M08 Workshop Order)
                // and releases the frozen camp backdrop first.
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Null);
                Assert.That(sceneHost.Exploration, Is.Null);
                Assert.That(sceneHost.CameraRig, Is.Null);
                Assert.That(camera.GetComponent<RpgCameraRig>() == null, Is.True);
                Assert.That(HasNamedChild(root, "M06 mine camp camera bounds"), Is.False);
                Assert.That(HasNamedChild(root, "M06 mine camp HUD canvas"), Is.False);
                Assert.That(HasNamedChild(root, "M06 Red Salt Mine Camp chunks"), Is.False);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Not.Null);
                Assert.That(sceneHost.ActiveCampaignEntry.ActiveMode,
                    Is.EqualTo(ReturnCampaignEntryMode.MidgameFlow));
                Assert.That(sceneHost.ActiveCampaignEntry.MidgameHub.CurrentStage,
                    Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));

                M08FirstWinchOrderView workshopView =
                    sceneHost.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                Assert.That(workshopView, Is.Not.Null);
                CompleteM08Winch(workshopView);
                workshopView.FinishButton.onClick.Invoke();
                Assert.That(M08WorkshopDepositFacts.TryRead(read, out bool depositPaid) && depositPaid, Is.True);
                Assert.That(sceneHost.ActiveCampaignEntry.HasAnyActivePanel, Is.False);

                // 3. The workshop played over the town by day; the next tick
                // lets night fall and hands the town to the player. No
                // daybreak is fabricated, so neither the notice nor the ledger
                // opens and the walk never leaves on its own
                // (M08LinchaoNightTownTests).
                M08LinchaoNightTown town = sceneHost.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));
                M08LinchaoNightTownTests.EatCourtyardDinner(sceneHost);
                sceneHost.Tick(0.016f);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.RealDaybreakObserved, Is.False);
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveCampaignEntry.ActiveMode,
                    Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(exitCount, Is.Zero);

                // 4. Disposing the scene host releases the town without an exit.
                sceneHost.Dispose();
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(exitCount, Is.Zero);
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M07DockRollCallAnswersForTaoJiWhenHerLetterWasDeliveredInM06()
        {
            var root = new GameObject("M07TaoJiPresentRoot");
            Camera camera = CreateCamera(root);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => { });
                OpenM07FromPump(sceneHost);
                M07ExtractionNightView view = sceneHost.ActiveExtractionNight.ActiveView;
                AdvanceM07ToDockRollCall(view);
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                string rollCall = RollCallText(view);
                Assert.That(rollCall, Does.Contain(TaoJiAnswerLine));
                Assert.That(rollCall, Does.Not.Contain(TaoJiSilenceLine));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.TaoJiRescued, Is.True,
                    "The saved roll call must match the answer the player saw.");
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M07DockRollCallLeavesTaoJiUnrescuedWhenSeranPacketWasNeverCarried()
        {
            var values = new Dictionary<string, int>();
            SeedM06WithoutCarriedLetters(values);
            AssertTaoJiUnrescuedAtDockRollCall(values, "M07TaoJiNoPacketRoot");
        }

        [Test]
        public void M07DockRollCallLeavesTaoJiUnrescuedForLegacyPlanWithStaleLetterMask()
        {
            var values = new Dictionary<string, int>();
            SeedLegacyM06WithStaleLetterMask(values);
            AssertTaoJiUnrescuedAtDockRollCall(values, "M07TaoJiStaleMaskRoot");
        }

        private static void AssertTaoJiUnrescuedAtDockRollCall(
            Dictionary<string, int> values, string rootName)
        {
            var root = new GameObject(rootName);
            Camera camera = CreateCamera(root);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => { });
                OpenM07FromPump(sceneHost);
                M07ExtractionNightView view = sceneHost.ActiveExtractionNight.ActiveView;
                Assert.DoesNotThrow(() => AdvanceM07ToDockRollCall(view));
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                string rollCall = RollCallText(view);
                Assert.That(rollCall, Does.Not.Contain(TaoJiAnswerLine),
                    "Tao Ji cannot answer a roll call when the player never met her in M06.");

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.TaoJiRescued, Is.False);
                Assert.That(read(M07ExtractionFacts.TaoJiRescuedKey), Is.Zero);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M07KeepsMineCampFrozenBehindPanelWithHudHiddenAndHeroFramedAbovePanel()
        {
            var root = new GameObject("M07FrozenCampRoot");
            Camera camera = CreateCamera(root);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
                sceneHost.CameraRig.RefreshFraming();
                float exploringTargetY = sceneHost.CameraRig.FramingTarget.position.y;
                Assert.That(sceneHost.Exploration.DistrictBanner.gameObject.activeInHierarchy, Is.True);
                Assert.That(sceneHost.Exploration.MinimapHud.Panel.gameObject.activeInHierarchy, Is.True);

                OpenM07FromPump(sceneHost);
                M06MineCampExplorationHost camp = sceneHost.Exploration;
                Vector2 heroTile = camp.PlayerPosition;
                Vector3 heroWorld = camp.HeroVisual.ActorObject.transform.position;
                AssertCampFrozenBehindM07(sceneHost);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.False);

                // The camera drops so the bottom panel (top edge at about 0.51
                // of the reference area) does not cover the frozen hero.
                RpgCameraRig rig = sceneHost.CameraRig;
                float visibleHeight = RpgCameraRig.ReferenceHeight / (float)RpgCameraRig.PixelsPerUnit;
                Assert.That(rig.FramingBias.y, Is.LessThan(0f));
                float framedTargetY = rig.FramingTarget.position.y;
                Assert.That(framedTargetY, Is.LessThan(exploringTargetY - 1f));
                float heroViewportY = 0.5f + (heroWorld.y - framedTargetY) / visibleHeight;
                Assert.That(heroViewportY, Is.GreaterThan(0.6f),
                    $"Hero viewport y {heroViewportY} must sit above the M07 panel.");

                // Ticks, a real language change and stray input keep it frozen.
                for (int i = 0; i < 3; i++)
                    sceneHost.Tick(0.016f);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(previousLanguage == RpgUiLocalization.Chinese
                        ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                    AssertCampFrozenBehindM07(sceneHost);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
                Assert.That(camp.StepMovement(Vector2.right, 0.5f), Is.False);
                Assert.That(camp.TryPlaceAtWalkableTile(new Vector2Int(42, 12)), Is.False);
                Assert.That(camp.FindNearbyInteractableTriggerId(), Is.Null);
                Assert.That(camp.TryInteractAtCurrentPosition(), Is.False,
                    "The pump cannot reopen M07 while it is already open.");
                Assert.That(camp.PlayerPosition, Is.EqualTo(heroTile));
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);
                AssertCampFrozenBehindM07(sceneHost);
                Assert.That(exits, Is.Zero);

                // Pause still opens over M07 and resumes into UI focus with the
                // camp unchanged.
                Assert.That(sceneHost.OpenPause(), Is.True);
                object pause = HostPauseField.GetValue(sceneHost);
                Assert.That(pause, Is.Not.Null);
                OpenedFrameField.SetValue(pause, Time.frameCount - 2);
                Button resume = root.GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause continue");
                resume.onClick.Invoke();
                Assert.That(sceneHost.IsPaused, Is.False);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.False);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(camp.PlayerPosition, Is.EqualTo(heroTile));
                AssertCampFrozenBehindM07(sceneHost);
                Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AbandonedM07ExitsOnceAndReleasesFrozenMineCamp()
        {
            var root = new GameObject("M07AbandonedRoot");
            Camera camera = CreateCamera(root);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                OpenM07FromPump(sceneHost);
                M06MineCampExplorationHost camp = sceneHost.Exploration;
                AssertCampFrozenBehindM07(sceneHost);

                // The M07 panel closes without a settled roll call.
                sceneHost.ActiveExtractionNight.ActiveView.Dispose();
                sceneHost.Tick(0.016f);
                sceneHost.Tick(0.016f);
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Null);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
                Assert.That(sceneHost.Exploration, Is.Null);
                Assert.That(sceneHost.CameraRig, Is.Null);
                Assert.That(camp.IsDisposed, Is.True);
                Assert.That(camera.GetComponent<RpgCameraRig>() == null, Is.True);
                Assert.That(HasNamedChild(root, "M06 mine camp camera bounds"), Is.False);
                Assert.That(HasNamedChild(root, "M06 mine camp HUD canvas"), Is.False);
                Assert.That(HasNamedChild(root, "M07 extraction night canvas"), Is.False);
                Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposeDuringM07ReleasesFrozenMineCampAndM07Once()
        {
            var root = new GameObject("M07DisposeRoot");
            Camera camera = CreateCamera(root);
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                OpenM07FromPump(sceneHost);
                M06MineCampExplorationHost camp = sceneHost.Exploration;
                M07ExtractionNightHost night = sceneHost.ActiveExtractionNight;

                sceneHost.Dispose();
                sceneHost.Dispose();
                Assert.DoesNotThrow(() => sceneHost.Tick(0.016f));
                Assert.That(exits, Is.Zero, "Dispose does not report an exit.");
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(night.IsDisposed, Is.True);
                Assert.That(camp.IsDisposed, Is.True);
                Assert.That(sceneHost.Exploration, Is.Null);
                Assert.That(sceneHost.CameraRig, Is.Null);
                Assert.That(camera.GetComponent<RpgCameraRig>() == null, Is.True);
                Assert.That(HasNamedChild(root, "M06 mine camp camera bounds"), Is.False);
                Assert.That(HasNamedChild(root, "M06 mine camp HUD canvas"), Is.False);
                Assert.That(HasNamedChild(root, "M07 extraction night canvas"), Is.False);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
