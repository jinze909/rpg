using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// TITLE-CONTINUE M04: a player who chose the M03 voyage route and quit
    /// before landing at M05 picks the story up at Xiaodou's dockside
    /// farewell with the route kept, never replaying the bridge battle or
    /// Lu Jun's camp. Torn saves offer nothing; earlier progress still offers
    /// nothing; M05 and later points are unchanged; M04 ranks below M05 for
    /// the autosave; Continue offers the most recently written file.
    /// </summary>
    public sealed class ReturnStoryResumeM04Tests
    {
        private const M03VoyageChoice Route = M03VoyageChoice.QiQueMerchant;

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Action<string, int> Writer(Dictionary<string, int> values) =>
            (key, value) => values[key] = value;

        // M03 as the camp records it: the bridge question, the confession
        // heard in silence, secrecy promised, then the merchant passage.
        internal static void RecordRoute(Action<string, int> write, M03VoyageChoice route = Route)
        {
            var visit = new M03LuJunEncounter(M02BridgeEvidence.WarReportDraft, true);
            visit.Begin();
            visit.ObserveRollCall();
            visit.Ask(M03LuJunOpening.AskWhoCutBridge);
            visit.Respond(M03ConfessionResponse.RemainSilent);
            visit.AnswerSecrecy(M03SecrecyAnswer.PromiseSecrecy);
            visit.ChooseVoyage(route);
            Assert.That(M03LuJunFacts.TryRecord(visit, write), Is.True);
        }

        // M00 answered (Xiaodou prompted on stage), M02's debt heard, and the
        // M03 route chosen: the moment the camp hands over to the farewell.
        internal static void SeedChosenRoute(Action<string, int> write, M03VoyageChoice route = Route)
        {
            write(M00MemorialSquare.XiaodouPromptedKey, 1);
            write(M02QiQueDebtFacts.DebtKnownKey, 1);
            RecordRoute(write, route);
        }

        internal static void ConfirmDeparture(Action<string, int> write, M03VoyageChoice route = Route)
        {
            var manifest = new M04DepartureManifest(route,
                "Confirmed hull at the dock", "Confirmed pilot",
                4, "Actual shallow-draft tender", true,
                18, 8, "Actual landing receiver", true, true);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
        }

        internal static void RecordSucceededFog(Action<string, int> write)
        {
            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
        }

        private static Dictionary<string, int> ChosenRoute()
        {
            var values = new Dictionary<string, int>();
            SeedChosenRoute(Writer(values));
            return values;
        }

        // Farewell answered, cup carried, departure confirmed (not sailed).
        private static Dictionary<string, int> Confirmed()
        {
            Dictionary<string, int> values = ChosenRoute();
            values[M04XiaodouFarewellFacts.RealLineKey] = 1;
            values[M04QiQueCupFacts.CupCarriedKey] = 1;
            ConfirmDeparture(Writer(values));
            return values;
        }

        private static Dictionary<string, int> Sailed()
        {
            Dictionary<string, int> values = Confirmed();
            Assert.That(M04DepartureFacts.TryMarkSailed(Reader(values), Writer(values)), Is.True);
            return values;
        }

        private static Dictionary<string, int> AcrossTheFog()
        {
            Dictionary<string, int> values = Sailed();
            RecordSucceededFog(Writer(values));
            return values;
        }

        private static ReturnStoryResumePoint Evaluate(Dictionary<string, int> values) =>
            ReturnStoryResume.Evaluate(Reader(values));

        private static Dictionary<string, int> With(Dictionary<string, int> values, string key, int value) =>
            new Dictionary<string, int>(values) { [key] = value };

        // ---------------------------------------------------- 1. resume point

        [Test]
        public void M03RouteWithoutLandingResumesAtM04()
        {
            Assert.That(Evaluate(ChosenRoute()), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                "The route alone, right after Lu Jun's camp.");
            Assert.That(Evaluate(With(ChosenRoute(), M00MemorialSquare.XiaodouPromptedKey, 0)),
                Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell), "Not prompted on stage is an answer too.");
            Assert.That(Evaluate(With(ChosenRoute(), M04XiaodouFarewellFacts.RealLineKey, 2)),
                Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell), "Farewell answered.");
            foreach (int cup in new[] { 1, 2, 3 })
                Assert.That(Evaluate(With(ChosenRoute(), M04QiQueCupFacts.CupCarriedKey, cup)),
                    Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell), $"cup {cup}");
            Assert.That(Evaluate(Confirmed()), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                "Departure confirmed, not yet sailed.");
            Assert.That(Evaluate(Sailed()), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                "Sailed, fog leg not yet played.");
            Assert.That(Evaluate(AcrossTheFog()), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                "Through the fog, the landing not yet committed.");

            // Every M03 route is kept as chosen.
            foreach (M03VoyageChoice route in Enum.GetValues(typeof(M03VoyageChoice)).Cast<M03VoyageChoice>())
            {
                var values = new Dictionary<string, int>();
                SeedChosenRoute(Writer(values), route);
                Assert.That(Evaluate(values), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell), route.ToString());
                Assert.That(M03LuJunFacts.TryRead(Reader(values), out _, out _, out M03VoyageChoice? kept), Is.True);
                Assert.That(kept, Is.EqualTo(route));
            }
        }

        // ---------------------------------------------------- 2. torn saves

        [Test]
        public void TornM04OrSuccessorFactsHaveNoResumePoint()
        {
            var torn = new List<(string Why, Dictionary<string, int> Values)>
            {
                // Unreadable M00 prompt, M04 farewell, cup, roster or departure.
                ("M00 prompt 2", With(ChosenRoute(), M00MemorialSquare.XiaodouPromptedKey, 2)),
                ("Xiaodou line 3", With(ChosenRoute(), M04XiaodouFarewellFacts.RealLineKey, 3)),
                ("Xiaodou line -1", With(ChosenRoute(), M04XiaodouFarewellFacts.RealLineKey, -1)),
                ("cup 4", With(ChosenRoute(), M04QiQueCupFacts.CupCarriedKey, 4)),
                ("cup -1", With(ChosenRoute(), M04QiQueCupFacts.CupCarriedKey, -1)),
                ("roster 2", With(ChosenRoute(), M04RosterFacts.ReconciledKey, 2)),
                ("roster without counts", With(With(ChosenRoute(), M04RosterFacts.ReconciledKey, 1),
                    M04RosterFacts.BookedCountKey, -1)),
                ("departure marker 2", With(ChosenRoute(), M04DepartureFacts.ConfirmedKey, 2)),
                ("departure without its crew", With(Confirmed(), M04DepartureFacts.AssignedCrewKey, 0)),
                ("sailed marker 2", With(Confirmed(), M04DepartureFacts.SailedKey, 2)),
                ("negative sailing sequence", With(Confirmed(), M04DepartureFacts.SailingSequenceKey, -1)),
                // Sailed without a confirmed departure.
                ("sailed, never confirmed", With(ChosenRoute(), M04DepartureFacts.SailedKey, 1)),
                ("sailed, confirmation lost", With(Sailed(), M04DepartureFacts.ConfirmedKey, 0)),
                // Fog: an interrupted write before sailing, or a failed or
                // unreadable crossing after it.
                ("fog payload before sailing", With(Confirmed(), FogListeningFacts.HullIntegrityKey, 1)),
                ("fog payload after sailing", With(Sailed(), FogListeningFacts.HullIntegrityKey, 1)),
                ("fog record unreadable", With(AcrossTheFog(), FogListeningFacts.SucceededKey, 2)),
                ("fog failed", FailedFog()),
                // Any M05+ fact while the landing is uncommitted.
                ("landing marker without a crossing", With(Sailed(), M05LandingFacts.ConfirmedKey, 1)),
                ("landing marker 2", With(AcrossTheFog(), M05LandingFacts.ConfirmedKey, 2)),
                ("pending landing", With(AcrossTheFog(), M05LandingFacts.PendingSignatureKey, 7)),
                ("landing crew", With(AcrossTheFog(), M05LandingFacts.CrewArrivedKey, 2)),
                ("Seran letters", With(ChosenRoute(), M05LettersFacts.DecisionKey,
                    (int)M05LetterDecision.TakePacket)),
                ("harbor visits", With(ChosenRoute(), M05HarborVisitFacts.VisitedMaskKey, 1)),
                ("harbor position", With(ChosenRoute(), M05HarborPositionFacts.PositionKey, 5)),
                ("mine camp recon", With(ChosenRoute(), M06MineCampReconFacts.ObservedMaskKey, 1)),
                ("family letters", With(ChosenRoute(), M06FamilyLetterDeliveryFacts.StatusMaskKey, 1)),
                ("rescue plan", With(ChosenRoute(), M06RescuePlanFacts.PlanKey,
                    (int)M06RescuePlan.OfficialHandover)),
                ("extraction field", With(ChosenRoute(), M07ExtractionFacts.ExecutedRouteKey, 1)),
                ("extraction marker", With(ChosenRoute(), M07ExtractionFacts.ConfirmedKey, 1)),
                ("orphaned M08", With(ChosenRoute(), M08DockTruthFacts.ShenRelationResponseKey, 2)),
                ("orphaned M08 deposit", With(ChosenRoute(), M08WorkshopDepositFacts.CompletedKey, 1)),
                // Torn M03 confession/secrecy, or an unknown route.
                ("confession cleared", With(ChosenRoute(), M03LuJunFacts.ConfessionKey, 0)),
                ("secrecy without confession", With(With(ChosenRoute(), M03LuJunFacts.ConfessionKey,
                    (int)M03LuConfession.NotAsked + 1), M03LuJunFacts.SecrecyKey,
                    (int)M03SecrecyAnswer.PromiseSecrecy + 1)),
                ("unknown route", With(ChosenRoute(), M03LuJunFacts.VoyageKey, 99)),
            };

            // A departure confirmed for another route than the M03 choice.
            var otherRoute = ChosenRoute();
            ConfirmDeparture(Writer(otherRoute), M03VoyageChoice.HanQiaoOfficial);
            torn.Add(("departure for another route", otherRoute));

            foreach ((string why, Dictionary<string, int> values) in torn)
                Assert.That(Evaluate(values), Is.EqualTo(ReturnStoryResumePoint.None), why);

            // The live steps those facts would hang on refuse them too: the
            // farewell needs a canonical prompt; the cup a readable debt.
            Assert.That(ReturnOpeningContinuation.TryReadXiaodouPrompted(
                Reader(With(ChosenRoute(), M00MemorialSquare.XiaodouPromptedKey, 2)), out _), Is.False);
        }

        private static Dictionary<string, int> FailedFog()
        {
            Dictionary<string, int> values = Sailed();
            values[FogListeningFacts.CompletedKey] = 1;
            values[FogListeningFacts.SucceededKey] = 0;
            values[FogListeningFacts.HullIntegrityKey] = 0;
            Assert.That(FogListeningFacts.TryRead(Reader(values), out FogListeningRecord? failed), Is.True);
            Assert.That(failed.HasValue && !failed.Value.Succeeded, Is.True);
            return values;
        }

        // ---------------------------------------------------- 3. unchanged points

        [Test]
        public void EarlierProgressStillNoneAndM05OnwardUnchanged()
        {
            Assert.That(Evaluate(new Dictionary<string, int>()), Is.EqualTo(ReturnStoryResumePoint.None), "Nothing");
            Assert.That(Evaluate(new Dictionary<string, int> { [WhitewaterPrelude.ThirdBellKey] = 1 }),
                Is.EqualTo(ReturnStoryResumePoint.None), "S00");
            var m02 = new Dictionary<string, int>
            {
                [WhitewaterPrelude.ThirdBellKey] = 1,
                [M00MemorialSquare.XiaodouPromptedKey] = 1,
                [M02QiQueDebtFacts.DebtKnownKey] = 1,
                [M02BridgeEvidenceFacts.EvidenceKey] = (int)M02BridgeEvidence.WarReportDraft,
            };
            Assert.That(Evaluate(m02), Is.EqualTo(ReturnStoryResumePoint.None), "M00-M02");

            // Mid-M03: the camp cleared the route (and the previous voyage)
            // and nothing is chosen yet.
            Dictionary<string, int> midCamp = Confirmed();
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(Writer(midCamp)), Is.True);
            Assert.That(M03LuJunFacts.TryResetForNewVisit(Writer(midCamp)), Is.True);
            Assert.That(Evaluate(midCamp), Is.EqualTo(ReturnStoryResumePoint.None), "mid-M03");
            Assert.That(M03LuJunFacts.TryResetForNewVisit(null), Is.False);

            // M05 onward: the same points as before M04 existed, with or
            // without the M03 route that sailed there.
            foreach (bool withRoute in new[] { false, true })
            {
                Dictionary<string, int> landed = Landed(withRoute, letters: null);
                Assert.That(Evaluate(landed), Is.EqualTo(ReturnStoryResumePoint.M05RedSaltHarbor), $"M05 route {withRoute}");
                Dictionary<string, int> letters = Landed(withRoute, M05LetterDecision.TakePacket);
                Assert.That(Evaluate(letters), Is.EqualTo(ReturnStoryResumePoint.M06MineCamp), $"M06 route {withRoute}");
            }
            var m06 = new Dictionary<string, int>();
            ReturnStoryResumeTests.SeedVerifiedM06(Reader(m06), Writer(m06), M06RescuePlan.OfficialHandover);
            Assert.That(Evaluate(m06), Is.EqualTo(ReturnStoryResumePoint.M07ExtractionNight));
            Dictionary<string, int> rollCall = ReturnStoryResumeTests.SeedRollCall();
            Assert.That(Evaluate(rollCall), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
            rollCall[M07ExtractionFacts.ReturnVoyageKey] = (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi;
            Assert.That(Evaluate(rollCall), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));

            // A committed landing with a torn letter value still offers nothing
            // (it never falls back to M04).
            Dictionary<string, int> tornLetters = Landed(true, letters: null);
            tornLetters[M05LettersFacts.DecisionKey] = 99;
            Assert.That(Evaluate(tornLetters), Is.EqualTo(ReturnStoryResumePoint.None));
        }

        private static Dictionary<string, int> Landed(bool withRoute, M05LetterDecision? letters)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = Writer(values);
            if (withRoute)
                SeedChosenRoute(write);
            ConfirmDeparture(write);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);
            RecordSucceededFog(write);
            Assert.That(M05LandingFacts.TryRecord(new M05LandingReport(3, 10, true, true), read, write), Is.True);
            if (letters.HasValue)
                Assert.That(M05LettersFacts.TryRecord(letters.Value, read, write), Is.True);
            return values;
        }

        // ---------------------------------------------------- 4. rank and autosave

        private static ReturnStorySavedFile FileAt(ReturnStoryProgress progress, int? slot = null, int time = 0) =>
            new ReturnStorySavedFile(slot ?? ReturnStoryAutosave.Slot, true, true, progress, true, time);

        [Test]
        public void M04RanksBelowM05AndAutosavesOnce()
        {
            var m04 = ReturnStoryProgress.Read(Reader(Confirmed()));
            Assert.That(m04.Point, Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
            Assert.That(ReturnStoryProgress.RankOf(ReturnStoryResumePoint.M04XiaodouFarewell), Is.EqualTo(1));
            Assert.That(m04.HasResumePoint, Is.True);
            var later = Enum.GetValues(typeof(ReturnStoryResumePoint)).Cast<ReturnStoryResumePoint>()
                .Where(p => p != ReturnStoryResumePoint.None && p != ReturnStoryResumePoint.M04XiaodouFarewell)
                .ToArray();
            Assert.That(later, Is.Not.Empty);
            foreach (ReturnStoryResumePoint point in later)
                Assert.That(ReturnStoryProgress.RankOf(point), Is.GreaterThan(1), point.ToString());

            ReturnStoryAutosaveDecision Decide(ReturnStoryProgress current, ReturnStoryProgress lastSaved,
                ReturnStorySavedFile file, bool granted = false, bool battle = false, bool loading = false,
                bool scene = false) =>
                ReturnStoryAutosave.Decide(current, lastSaved, file, granted, false, battle, loading, scene);

            ReturnStorySavedFile none = ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot);
            // Defer while a battle, a load or a scene change runs.
            Assert.That(Decide(m04, ReturnStoryProgress.None, none, battle: true),
                Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
            Assert.That(Decide(m04, ReturnStoryProgress.None, none, loading: true),
                Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
            Assert.That(Decide(m04, ReturnStoryProgress.None, none, scene: true),
                Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
            // Saved once when M04 is first reached, then unchanged through the
            // farewell, cup, wharf and crossing (one point until the landing).
            Assert.That(Decide(m04, ReturnStoryProgress.None, none), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            foreach (Dictionary<string, int> step in new[] { ChosenRoute(), Confirmed(), Sailed(), AcrossTheFog() })
                Assert.That(Decide(ReturnStoryProgress.Read(Reader(step)), m04, FileAt(m04)),
                    Is.EqualTo(ReturnStoryAutosaveDecision.Unchanged));
            // Before M03's route there is nothing to write.
            Assert.That(Decide(ReturnStoryProgress.Read(Reader(new Dictionary<string, int>
                {
                    [M00MemorialSquare.XiaodouPromptedKey] = 1,
                })), ReturnStoryProgress.None, none), Is.EqualTo(ReturnStoryAutosaveDecision.NoResumePoint));

            // Never over an M05+ file unless the player chose Start over.
            foreach (ReturnStoryResumePoint point in later)
            {
                ReturnStorySavedFile further = FileAt(new ReturnStoryProgress(point, 8, 1));
                Assert.That(Decide(m04, ReturnStoryProgress.None, further),
                    Is.EqualTo(ReturnStoryAutosaveDecision.OlderThanFile), point.ToString());
                Assert.That(Decide(m04, ReturnStoryProgress.None, further, granted: true),
                    Is.EqualTo(ReturnStoryAutosaveDecision.Save), point.ToString());
            }
            // An M05 point reached later replaces the M04 file.
            var m05 = new ReturnStoryProgress(ReturnStoryResumePoint.M05RedSaltHarbor);
            Assert.That(Decide(m05, m04, FileAt(m04)), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
        }

        // ---------------------------------------------------- 7. latest file

        [Test]
        public void ContinueOffersTheLatestFileNotTheFurthest()
        {
            var m08 = new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 8, 2);
            var m04 = new ReturnStoryProgress(ReturnStoryResumePoint.M04XiaodouFarewell);
            int Auto = ReturnStoryAutosave.Slot;
            const int Checkpoint = ReturnStoryAutosave.CheckpointSlot;

            // Manual M08 checkpoint, then Start over and a new run to M04 in
            // the AUTO slot: Continue offers the new run.
            ReturnStorySavedFile oldCheckpoint = FileAt(m08, Checkpoint, 1_700_000_000);
            ReturnStorySavedFile newAuto = FileAt(m04, Auto, 1_700_000_600);
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(newAuto, oldCheckpoint).Slot, Is.EqualTo(Auto));
            // And the other way round: a newer manual save behind an older AUTO.
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(m08, Auto, 1_700_000_000), FileAt(m04, Checkpoint, 1_700_000_600)).Slot,
                Is.EqualTo(Checkpoint));
            // Equal or missing times fall back to the furthest file, AUTO on ties.
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(m04, Auto, 1_700_000_000), FileAt(m08, Checkpoint, 1_700_000_000)).Slot,
                Is.EqualTo(Checkpoint));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(m04, Auto, 1_700_000_600), FileAt(m08, Checkpoint)).Slot, Is.EqualTo(Checkpoint));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(m04, Auto), FileAt(m08, Checkpoint, 1_700_000_000)).Slot, Is.EqualTo(Checkpoint));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(m04, Auto, 5), FileAt(m04, Checkpoint, 5)).Slot, Is.EqualTo(Auto));
            // A newer torn file (voyage facts, no resume point) never wins.
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                FileAt(ReturnStoryProgress.None, Auto, 1_700_000_600), oldCheckpoint).Slot,
                Is.EqualTo(Checkpoint));
            // TITLE-CONTINUE-001 ②: "Start over" rewrites AUTO with no voyage
            // at all. At or after the checkpoint's time it offers nothing.
            var startedOver = new ReturnStorySavedFile(Auto, true, true, ReturnStoryProgress.None, false, 1_700_000_600);
            Assert.That(startedOver.StartsOver, Is.True);
            Assert.That(FileAt(ReturnStoryProgress.None, Auto, 1_700_000_600).StartsOver, Is.False);
            Assert.That(ReturnStorySavedFile.Missing(Auto).StartsOver, Is.False);
            Assert.That(ReturnStorySavedFile.Unreadable(Auto).StartsOver, Is.False);
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(startedOver, oldCheckpoint).CanContinue, Is.False);
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(startedOver,
                FileAt(m08, Checkpoint, 1_700_000_600)).CanContinue, Is.False, "Same second: Start over still wins.");
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(startedOver, FileAt(m08, Checkpoint)).CanContinue,
                Is.False, "A checkpoint of unknown age does not outrank Start over.");
            // A manual save made after starting over is offered again.
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(startedOver,
                FileAt(m08, Checkpoint, 1_700_000_900)).Slot, Is.EqualTo(Checkpoint));
            // An old start-over file without a save time falls back as before.
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                new ReturnStorySavedFile(Auto, true, true, ReturnStoryProgress.None, false), oldCheckpoint).Slot,
                Is.EqualTo(Checkpoint));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                ReturnStorySavedFile.Unreadable(Auto), oldCheckpoint).Slot, Is.EqualTo(Checkpoint));

            // Describe reads Makinom's own save time (SaveGameHandler.GetSaveData
            // writes "savetimestamp" at the file root) and adds no key of ours.
            Assert.That(ReturnStorySavedFile.SaveTimestampKey, Is.EqualTo("savetimestamp"));
            DataObject saved = SavedFile(Confirmed(), 1_700_000_600);
            ReturnStorySavedFile described = ReturnStorySavedFile.Describe(Auto, saved, true);
            Assert.That(described.CanContinue, Is.True);
            Assert.That(described.Progress.Point, Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
            Assert.That(described.SaveTimestamp, Is.EqualTo(1_700_000_600));
            Assert.That(described.HasOutboundFacts, Is.True, "A confirmed departure is outbound progress.");
            ReturnStorySavedFile routeOnly = ReturnStorySavedFile.Describe(Auto, SavedFile(ChosenRoute(), 0), true);
            Assert.That(routeOnly.CanContinue, Is.True);
            Assert.That(routeOnly.SaveTimestamp, Is.Zero, "No save time: fall back to the furthest.");
            Assert.That(ReturnStorySavedFile.Describe(Auto, saved, false).SaveTimestamp, Is.Zero);
        }

        private static DataObject SavedFile(Dictionary<string, int> facts, int saveTimestamp)
        {
            var entries = facts.Select(pair =>
            {
                var entry = new DataObject();
                entry.Set("key", pair.Key);
                entry.Set("value", pair.Value);
                return entry;
            }).ToArray();
            var variables = new DataObject();
            variables.Set("intVars", entries);
            var game = new DataObject();
            game.Set("variables", variables);
            var root = new DataObject();
            root.Set("game", game);
            if (saveTimestamp != 0)
                root.Set(ReturnStorySavedFile.SaveTimestampKey, saveTimestamp);
            return root;
        }

        // ---------------------------------------------------- 5. resumed M04

        [UnityTest, Timeout(180000)]
        public IEnumerator ResumedM04KeepsRouteAndReachesTheCrossing()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            string previousLanguage = RpgUiLocalization.Language;
            GameObject owner = null;
            try
            {
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!Maki.Initialized || Maki.Game?.Variables == null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True,
                    "The resumed opening needs the live Makinom story store.");
                var variables = Maki.Game.Variables;
                Func<string, int> read = key => variables.GetInt(key);
                Action<string, int> write = (key, value) => variables.Set(key, value);
                string[] routeKeys = { M03LuJunFacts.VoyageKey, M03LuJunFacts.ConfessionKey, M03LuJunFacts.SecrecyKey };

                // Three saves: the route only; the farewell, cup and departure
                // already confirmed; and a ship that sailed (landing pending).
                foreach (string stage in new[] { "route", "confirmed", "sailed" })
                {
                    Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                    SeedChosenRoute(write);
                    if (stage != "route")
                    {
                        write(M04XiaodouFarewellFacts.RealLineKey, 2);
                        write(M04QiQueCupFacts.CupCarriedKey, 1);
                        ConfirmDeparture(write);
                    }
                    if (stage == "sailed")
                        Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);
                    Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell), stage);
                    int[] route = routeKeys.Select(read).ToArray();

                    owner = new GameObject("Resumed M04 owner · " + stage);
                    var opening = owner.AddComponent<ReturnOpeningContinuation>();
                    int finished = 0;
                    Assert.That(opening.BeginResume(ReturnStoryResumePoint.M04XiaodouFarewell, () => finished++),
                        Is.True, stage);
                    Assert.That(opening.ActiveXiaodouFarewell, Is.Not.Null, "Xiaodou's farewell opens first.");
                    Assert.That(opening.ActiveLuJun, Is.Null, "Lu Jun's camp is never replayed.");
                    Assert.That(opening.ActiveCampWalk, Is.Null);
                    Assert.That(opening.ActiveSceneBackdrop, Is.Null, "The farewell plays on its own card.");
                    Assert.That(opening.BeginResume(ReturnStoryResumePoint.M04XiaodouFarewell, () => finished++),
                        Is.False, "A second resume opens nothing more.");
                    Assert.That(routeKeys.Select(read), Is.EqualTo(route), "BeginResume keeps the M03 facts.");
                    Assert.That(read(M04XiaodouFarewellFacts.RealLineKey), Is.Zero,
                        "The replayed farewell starts unanswered.");
                    Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                        "Still continuable if the player leaves now.");

                    Button sweet = FindButton(owner, "M04 Xiaodou advance");
                    Assert.That(sweet.gameObject.activeInHierarchy, Is.True);
                    if (stage == "route")
                    {
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        opening.ActiveXiaodouFarewell.LayoutForViewportAspect(16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        Canvas card = owner.GetComponentsInChildren<Canvas>(true)
                            .Single(c => c.gameObject.name == "M04 Xiaodou farewell canvas");
                        Assert.That(opening.ActiveXiaodouFarewell.Dialogue.text, Is.Not.Empty);
                        RpgFrameCapture.CaptureOverlayCanvasAt(card, "m04-resumed-xiaodou-farewell-zh", 960, 540);
                    }
                    sweet.onClick.Invoke();
                    FindButton(owner, "M04 Xiaodou choice 0").onClick.Invoke();
                    sweet.onClick.Invoke();
                    Assert.That(read(M04XiaodouFarewellFacts.RealLineKey), Is.EqualTo(1));

                    Button cup = FindButton(owner, "M04 Qi cup continue");
                    Assert.That(cup.gameObject.activeInHierarchy, Is.True, "The cup follows the farewell.");
                    Assert.That(read(M04QiQueCupFacts.CupCarriedKey), Is.Zero, "The replayed cup starts unoffered.");
                    cup.onClick.Invoke();
                    FindButton(owner, "M04 Qi cup choice 0").onClick.Invoke();
                    cup.onClick.Invoke();
                    Assert.That(read(M04QiQueCupFacts.CupCarriedKey), Is.EqualTo(1));
                    Assert.That(routeKeys.Select(read), Is.EqualTo(route),
                        "The Xiaodou and cup resets leave the M03 route alone.");

                    Button preflight = FindButton(owner, "M04 dock preflight advance");
                    Assert.That(opening.ActiveDockPreflight, Is.Not.Null);
                    for (int beat = 0; beat < 8 && opening.ActiveDockPreflight != null; beat++)
                        preflight.onClick.Invoke();
                    Assert.That(finished, Is.Zero, $"{stage}: preflight never closes the opening.");
                    Assert.That(routeKeys.Select(read), Is.EqualTo(route));
                    switch (stage)
                    {
                        case "route":
                            Assert.That(opening.ActiveDockVerification, Is.Not.Null,
                                "An unconfirmed departure is verified on the wharf.");
                            Assert.That(opening.ActiveSeaCrossing, Is.Null);
                            break;
                        case "confirmed":
                            Assert.That(opening.ActiveSeaCrossing, Is.Not.Null, "A confirmed departure casts off.");
                            Assert.That(opening.ActiveSeaCrossing.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.CastOff));
                            Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero);
                            break;
                        default:
                            Assert.That(opening.ActiveSeaCrossing, Is.Not.Null,
                                "A sailed ship goes back on board, not to the title.");
                            Assert.That(opening.ActiveSeaCrossing.Stage,
                                Is.EqualTo(M04ToM05SeaCrossingStage.FogPassage));
                            Assert.That(read(M04DepartureFacts.SailedKey), Is.EqualTo(1));
                            break;
                    }
                    Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
                    UnityEngine.Object.Destroy(owner);
                    owner = null;
                    yield return null;
                }
            }
            finally
            {
                if (owner != null)
                    UnityEngine.Object.Destroy(owner);
                if (previousLanguage == RpgUiLocalization.Chinese || previousLanguage == RpgUiLocalization.English)
                    RpgUiLocalization.SetLanguage(previousLanguage);
            }
            yield return new ExitPlayMode();
        }

        private static Button FindButton(GameObject owner, string name) =>
            owner.GetComponentsInChildren<Button>(true).Single(button => button.gameObject.name == name);

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (UnityEditor.EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
