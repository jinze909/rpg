using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST04EchoValleyTests
    {
        private static Func<string, int> Read(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int found) ? found : 0;
        }

        private static Action<string, int> Write(Dictionary<string, int> values)
        {
            return (key, value) => values[key] = value;
        }

        private static ST04EchoValleySession ReachResolution(
            Dictionary<string, int> values,
            ST04BeastHandling handling,
            ST04ValleyEntry entry = ST04ValleyEntry.EnterQuietly)
        {
            Assert.That(ST04EchoValleySession.TryCreate(Read(values),
                out ST04EchoValleySession session), Is.True);
            Assert.That(session.TryInspectClue(ST04RoadClue.SlippedClawsAtOldBellRope), Is.True);
            Assert.That(session.TryInspectClue(ST04RoadClue.HoofprintsTurningToRockCrack), Is.True);
            Assert.That(session.TryInspectClue(ST04RoadClue.MossFellOnBellFacingSide), Is.True);
            Assert.That(session.TryChooseEntry(entry), Is.True);
            Assert.That(session.TryRescueSurveyors(2), Is.True);
            Assert.That(session.TryVerifySoundAndRainMechanism(true, true, true, true, true),
                Is.True);
            Assert.That(session.TryEnterInnerChamber(ST04ChamberEntry.LureWithBell), Is.True);
            Assert.That(session.TryOpenDrain(true, true), Is.True);
            Assert.That(session.TryResolveBeasts(handling), Is.True);
            return session;
        }

        [Test]
        public void RoadCluesTwoSurveyorsSoundRulesAndCompanionSafetyGateInnerChamber()
        {
            var values = new Dictionary<string, int>();
            Assert.That(ST04EchoValleySession.TryCreate(Read(values),
                out ST04EchoValleySession session), Is.True);
            Assert.That(session.TryChooseEntry(ST04ValleyEntry.FollowSangJingAndBell), Is.False);
            Assert.That(session.TryInspectClue(ST04RoadClue.SlippedClawsAtOldBellRope), Is.True);
            Assert.That(session.TryInspectClue(ST04RoadClue.SlippedClawsAtOldBellRope), Is.False);
            Assert.That(session.TryInspectClue(ST04RoadClue.HoofprintsTurningToRockCrack), Is.True);
            Assert.That(session.TryInspectClue(ST04RoadClue.MossFellOnBellFacingSide), Is.True);
            Assert.That(session.TryChooseEntry(ST04ValleyEntry.SurveyEchoesFromRidge), Is.True);
            Assert.That(session.TryRescueSurveyors(1), Is.False);
            Assert.That(session.TryRescueSurveyors(2), Is.True);
            Assert.That(session.TryVerifySoundAndRainMechanism(
                true, true, false, true, true), Is.False);
            Assert.That(session.TryEnterInnerChamber(ST04ChamberEntry.OpenVentGrate), Is.False);
            Assert.That(session.TryVerifySoundAndRainMechanism(
                true, true, true, true, true), Is.True);
            Assert.That(session.TryEnterInnerChamber(ST04ChamberEntry.OpenVentGrate), Is.True);
            Assert.That(session.TryOpenDrain(false, true), Is.False);
            Assert.That(session.TryOpenDrain(true, true), Is.True);
            Assert.That(session.TryResolveBeasts(ST04BeastHandling.LedBackToOldHabitat),
                Is.True);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad, false, false),
                Is.False);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad, true, false),
                Is.True);
            Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
        }

        [Test]
        public void EveryEndingHasItsOwnBeastTreatmentAndHonestRoadConsequence()
        {
            var choices = new[]
            {
                ST04RoadResolution.KillAdultsAndCloseWell,
                ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad,
                ST04RoadResolution.PreserveRainWallAndCloseRoad
            };
            var handling = new[]
            {
                ST04BeastHandling.Slain,
                ST04BeastHandling.LedBackToOldHabitat,
                ST04BeastHandling.ContainedAwayFromClosedRoad
            };
            for (int i = 0; i < choices.Length; i++)
            {
                var values = new Dictionary<string, int>();
                var session = ReachResolution(values, handling[i]);
                bool pay = i == 1;
                bool worksite = i == 2;
                Assert.That(session.TryChooseResolution(choices[(i + 1) % choices.Length],
                    false, false), Is.False);
                Assert.That(session.TryChooseResolution(choices[i], pay, worksite), Is.True);
                Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
                Assert.That(ST04EchoValleyFacts.TryRead(Read(values),
                    out ST04EchoValleyOutcome? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Story.RainWallPartlyCollapsed, Is.EqualTo(i == 0));
                Assert.That(saved.Value.Story.UsesFundedLongRoad, Is.EqualTo(i == 1));
                Assert.That(saved.Value.Story.OriginalTransportRoadPermanentlyClosed,
                    Is.EqualTo(i == 2));
                Assert.That(saved.Value.ShowZhonglingStoneOnM15Monument, Is.False,
                    "An operating route does not mean the quarry accepted or delivered an order.");
            }
        }

        [Test]
        public void MonumentStoneRequiresActualOrderAndDeliveryAndPreservedRoadNeedsAlternativeRoute()
        {
            var first = new Dictionary<string, int>();
            var ordinary = ReachResolution(first, ST04BeastHandling.Slain);
            Assert.That(ordinary.TryChooseResolution(
                ST04RoadResolution.KillAdultsAndCloseWell, false, false), Is.True);
            Assert.That(ordinary.TryCommit(Read(first), Write(first)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(Read(first), Write(first)),
                Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(Read(first), Write(first)),
                Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(Read(first),
                out ST04EchoValleyOutcome? ordered), Is.True);
            Assert.That(ordered.Value.ShowZhonglingStoneOnM15Monument, Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(Read(first), Write(first)),
                Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(Read(first),
                out ST04EchoValleyOutcome? delivered), Is.True);
            Assert.That(delivered.Value.ShowZhonglingStoneOnM15Monument, Is.True);

            var preserved = new Dictionary<string, int>();
            var preserveSession = ReachResolution(preserved,
                ST04BeastHandling.ContainedAwayFromClosedRoad);
            Assert.That(preserveSession.TryChooseResolution(
                ST04RoadResolution.PreserveRainWallAndCloseRoad, false, false), Is.False,
                "Alternative worker livelihood must be arranged first.");
            Assert.That(preserveSession.TryChooseResolution(
                ST04RoadResolution.PreserveRainWallAndCloseRoad, false, true), Is.True);
            Assert.That(preserveSession.TryCommit(Read(preserved), Write(preserved)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(
                Read(preserved), Write(preserved)), Is.False,
                "An alternative worksite does not automatically create a stone delivery road.");
            Assert.That(ST04EchoValleyFacts.TryVerifyAdditionalStoneTransport(
                Read(preserved), Write(preserved)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(
                Read(preserved), Write(preserved)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(
                Read(preserved), Write(preserved)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(Read(preserved),
                out ST04EchoValleyOutcome? actualDelivery), Is.True);
            Assert.That(actualDelivery.Value.ShowZhonglingStoneOnM15Monument, Is.True);
        }

        [Test]
        public void TornWriteCannotChangeDecisionAndSameChoiceMayReplayFromNewSession()
        {
            var values = new Dictionary<string, int>();
            var session = ReachResolution(values,
                ST04BeastHandling.ContainedAwayFromClosedRoad);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.PreserveRainWallAndCloseRoad, false, true), Is.True);
            var read = Read(values);
            var write = Write(values);
            Assert.Throws<InvalidOperationException>(() => session.TryCommit(read,
                (key, value) =>
                {
                    write(key, value);
                    if (key == ST04EchoValleyFacts.IntentKey)
                        throw new InvalidOperationException("Interrupted immediately after intent");
                }));
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            var competing = new ST04EchoValleyRecord(
                ST04ValleyEntry.EnterQuietly, ST04ChamberEntry.LureWithBell,
                ST04BeastHandling.Slain, ST04RoadResolution.KillAdultsAndCloseWell,
                2, true, true, true, false, false);
            Assert.That(ST04EchoValleyFacts.TryRecord(competing, read, write), Is.False);
            Assert.That(session.TryCommit(read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? saved), Is.True);
            Assert.That(saved.Value.Story.Resolution,
                Is.EqualTo(ST04RoadResolution.PreserveRainWallAndCloseRoad));
            Assert.That(ST04EchoValleySession.TryCreate(read, out _), Is.False);
        }

        [Test]
        public void StoneOrderAndDeliveryProofAreIndependentAndRequiredForM15()
        {
            var values = new Dictionary<string, int>();
            var session = ReachResolution(values, ST04BeastHandling.Slain);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.KillAdultsAndCloseWell, false, false), Is.True);
            Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
            var read = Read(values);
            var write = Write(values);

            values[ST04EchoValleyFacts.StoneShipmentKey] = 1;
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.False);
            values[ST04EchoValleyFacts.StoneShipmentKey] = 0;
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, write), Is.True);
            Assert.That(read(ST04EchoValleyFacts.StoneOrderEvidenceKey), Is.EqualTo(1));
            Assert.That(read(ST04EchoValleyFacts.StoneDeliveryEvidenceKey), Is.Zero);
            values[ST04EchoValleyFacts.StoneShipmentKey] = 2;
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            values[ST04EchoValleyFacts.StoneShipmentKey] = 1;
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? arrived), Is.True);
            Assert.That(arrived.Value.ShowZhonglingStoneOnM15Monument, Is.True);
        }

        [Test]
        public void TornOrderOrArrivalIsInvisibleUntilSameMilestoneRetry()
        {
            var values = new Dictionary<string, int>();
            var session = ReachResolution(values, ST04BeastHandling.Slain);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.KillAdultsAndCloseWell, false, false), Is.True);
            Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
            var read = Read(values);
            var write = Write(values);
            Assert.Throws<InvalidOperationException>(() =>
                ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, (key, value) =>
                {
                    write(key, value);
                    if (key == ST04EchoValleyFacts.StoneOrderEvidenceKey)
                        throw new InvalidOperationException("Order intent stored before status");
                }));
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? order), Is.True);
            Assert.That(order.Value.ShowZhonglingStoneOnM15Monument, Is.False);

            Assert.Throws<InvalidOperationException>(() =>
                ST04EchoValleyFacts.TryMarkStoneDelivered(read, (key, value) =>
                {
                    write(key, value);
                    if (key == ST04EchoValleyFacts.StoneDeliveryEvidenceKey)
                        throw new InvalidOperationException("Delivery intent stored before status");
                }));
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, write), Is.False);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? final), Is.True);
            Assert.That(final.Value.ShowZhonglingStoneOnM15Monument, Is.True);
        }

        [Test]
        public void CorruptFlagsCannotForgeStoneAndExplicitNewGameClearsEverything()
        {
            var values = new Dictionary<string, int>();
            var session = ReachResolution(values, ST04BeastHandling.Slain);
            Assert.That(session.TryChooseResolution(
                ST04RoadResolution.KillAdultsAndCloseWell, false, false), Is.True);
            Assert.That(session.TryCommit(Read(values), Write(values)), Is.True);
            var read = Read(values);
            values[ST04EchoValleyFacts.StoneShipmentKey] =
                (int)ST04StoneShipment.DeliveredToLinchao;
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? deliveredWithoutOrder), Is.False,
                "Delivery status alone cannot fabricate order and arrival evidence.");
            Assert.That(deliveredWithoutOrder.HasValue, Is.False);
            values[ST04EchoValleyFacts.StoneShipmentKey] = 0;
            values[ST04EchoValleyFacts.SurveyorsKey] = 3;
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            values[ST04EchoValleyFacts.SurveyorsKey] = 2;
            values[ST04EchoValleyFacts.AlternativeTransportKey] = 1;
            Assert.That(ST04EchoValleyFacts.TryRead(read, out _), Is.False);
            Assert.That(ST04EchoValleyFacts.TryResetForNewGame(Write(values)), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRead(read,
                out ST04EchoValleyOutcome? reset), Is.True);
            Assert.That(reset.HasValue, Is.False);
        }

        [Test]
        public void FinishedEchoValleyChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("ST04 echo valley choice persistence");
            ST04EchoValleyView view = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var values = new Dictionary<string, int>();
                Assert.That(ST04EchoValleySession.TryCreate(Read(values),
                    out ST04EchoValleySession session), Is.True);
                var world = new AllVerifiedValleyWorld();
                view = new ST04EchoValleyView(root.transform, session, world,
                    _ => true, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                // Phase 1: InspectEmptyMuleCart (3 clue options).
                view.Pager.FinishAll();
                AssertControlVisible(view.FirstOption);
                AssertControlVisible(view.SecondOption);
                AssertControlVisible(view.ThirdOption);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.FirstOption);
                AssertControlVisible(view.SecondOption);
                AssertControlVisible(view.ThirdOption);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.FirstOption);

                // Inspecting all 3 clues resets paging per clue and advances to ChooseValleyEntry.
                view.FirstOption.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.SecondOption.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.ThirdOption.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(ST04EchoValleyPhase.ChooseValleyEntry));
                Assert.That(view.Pager.PageIndex, Is.Zero);

                // Verify ChooseValleyEntry (3 entry options) persists across locale & aspect changes.
                view.Pager.FinishAll();
                AssertControlVisible(view.FirstOption);
                AssertControlVisible(view.SecondOption);
                AssertControlVisible(view.ThirdOption);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.FirstOption);
                AssertControlVisible(view.SecondOption);
                AssertControlVisible(view.ThirdOption);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.FirstOption);
                AssertControlVisible(view.SecondOption);
                AssertControlVisible(view.ThirdOption);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }

        private sealed class AllVerifiedValleyWorld : IST04EchoValleyWorldEvidence
        {
            public bool AtValley => true;
            public bool SangJingAndMengHuiPresent => true;
            public bool HasInspected(ST04RoadClue clue) => true;
            public bool HasEnteredVia(ST04ValleyEntry approach) => true;
            public int SurveyorsActuallyRescued => 2;
            public bool ClearContinuousEchoAttractsBeasts => true;
            public bool LowVoicesDoNotAttractBeasts => true;
            public bool WetBellLosesBeastTarget => true;
            public bool AncientRainAmplifierIdentified => true;
            public bool QuarryWaterDiversionConfirmed => true;
            public bool HasEnteredChamberVia(ST04ChamberEntry approach) => true;
            public bool CompanionsMarkedBeforeDrain => true;
            public bool DrainActuallyOpened => true;
            public bool HasResolvedBeastsAs(ST04BeastHandling outcome) => true;
            public bool RoadOutcomeActuallyEstablished(ST04RoadResolution outcome) => true;
            public bool LongRoadActuallyFunded => true;
            public bool AlternativeWorksiteActuallyArranged => true;
        }
    }
}
