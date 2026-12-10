using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M06ToCampaignEntryHandoffTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(Dictionary<string, int> values, M06RescuePlan plan)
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
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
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

        private static void AdvanceM07ToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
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
        public void MineCampSceneHostBridgesSettledM06IntoM07M08WorkshopAndStoryLedger()
        {
            var root = new GameObject("M06ToCampaignSceneHostRoot");
            var cameraGo = new GameObject("M06ToCampaignCamera", typeof(Camera));
            cameraGo.transform.SetParent(root.transform, false);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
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

                Assert.That(sceneHost.Exploration, Is.Null);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Not.Null);
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
                Assert.That(sceneHost.IsDisposed, Is.False);
                Assert.That(exitCount, Is.Zero);

                // Complete M07 dock roll call.
                AdvanceM07ToDockRollCall(sceneHost.ActiveExtractionNight.ActiveView);
                sceneHost.ActiveExtractionNight.ActiveView.LiangStayButton.onClick.Invoke();
                Assert.That(sceneHost.ActiveExtractionNight.IsCompleted, Is.True);
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Null);

                // 2. Tick advances M07 -> ReturnCampaignEntryHost (M08 Workshop Order).
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Null);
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

                // 3. Next tick opens the Story Ledger (without fabricating unwired M08 daybreak).
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveCampaignEntry.ActiveMode,
                    Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                ReturnStoryLedgerView ledgerView =
                    sceneHost.ActiveCampaignEntry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledgerView, Is.Not.Null);
                Assert.That(exitCount, Is.Zero);

                // 4. Closing the Story Ledger cleanly exits the scene host.
                ledgerView.CloseButton.onClick.Invoke();
                Assert.That(exitCount, Is.EqualTo(1));
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
