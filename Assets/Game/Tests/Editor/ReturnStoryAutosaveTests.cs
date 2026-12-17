using System;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// TITLE-CONTINUE-001: the story autosave writes once per advance of the
    /// resume point, never before a resume point exists, never during a
    /// battle, load or scene change, and never puts older progress over a
    /// further-along file unless the player chose to start over.
    /// </summary>
    public sealed class ReturnStoryAutosaveTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static ReturnStoryProgress M07Night()
        {
            var values = new Dictionary<string, int>();
            ReturnStoryResumeTests.SeedVerifiedM06(Reader(values), (k, v) => values[k] = v,
                M06RescuePlan.OfficialHandover);
            return ReturnStoryProgress.Read(Reader(values));
        }

        private static ReturnStoryProgress Voyage() =>
            ReturnStoryProgress.Read(Reader(ReturnStoryResumeTests.SeedRollCall()));

        private static ReturnStoryProgress Campaign()
        {
            Dictionary<string, int> values = ReturnStoryResumeTests.SeedRollCall();
            values[M07ExtractionFacts.ReturnVoyageKey] = (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi;
            return ReturnStoryProgress.Read(Reader(values));
        }

        private static ReturnStorySavedFile FileAt(ReturnStoryProgress progress) =>
            new ReturnStorySavedFile(ReturnStoryAutosave.Slot, true, true, progress, true);

        private static ReturnStoryAutosaveDecision Decide(ReturnStoryProgress current,
            ReturnStoryProgress lastSaved, ReturnStorySavedFile file, bool granted = false,
            bool returned = false, bool battle = false, bool loading = false, bool scene = false) =>
            ReturnStoryAutosave.Decide(current, lastSaved, file, granted, returned, battle, loading, scene);

        [Test]
        public void OnlyAFinishedStoryReadsAsALookBackOnTheTitle()
        {
            // A save mid-campaign still says Continue; one past M16 only
            // reopens the ledger, so the title calls it a look back.
            Assert.That(Campaign().StoryFinished, Is.False);
            Assert.That(Voyage().StoryFinished, Is.False);
            Assert.That(ReturnStoryProgress.None.StoryFinished, Is.False);
            var finished = new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry,
                (int)ReturnMainChapter.StoryCompleted, 3);
            Assert.That(finished.StoryFinished, Is.True);
            Assert.That(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry,
                (int)ReturnMainChapter.M16Epilogue).StoryFinished, Is.False);
            // A finished file still offers Continue, and still outranks a mid-campaign one.
            Assert.That(finished.HasResumePoint, Is.True);
            Assert.That(finished.CompareTo(Campaign()), Is.GreaterThan(0));

            Assert.That(RpgTitleEntrance.ContinueCopyKey(false), Is.EqualTo("ui.title.continue"));
            string key = RpgTitleEntrance.ContinueCopyKey(true);
            Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.Chinese), Is.EqualTo("回看旅程"));
            Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.English), Is.EqualTo("Revisit the voyage"));
        }

        [Test]
        public void ResumePointsHaveAnExplicitStoryOrder()
        {
            Assert.That(M07Night().Point, Is.EqualTo(ReturnStoryResumePoint.M07ExtractionNight));
            Assert.That(Voyage().Point, Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
            Assert.That(Campaign().Point, Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));

            // Story order, not enum value order (ReturnVoyage = 1 < M05 = 5).
            var order = new[]
            {
                ReturnStoryResumePoint.None, ReturnStoryResumePoint.M04XiaodouFarewell,
                ReturnStoryResumePoint.M05RedSaltHarbor,
                ReturnStoryResumePoint.M06MineCamp, ReturnStoryResumePoint.M07ExtractionNight,
                ReturnStoryResumePoint.ReturnVoyage, ReturnStoryResumePoint.CampaignEntry,
            };
            for (int i = 1; i < order.Length; i++)
                Assert.That(new ReturnStoryProgress(order[i]).CompareTo(new ReturnStoryProgress(order[i - 1])),
                    Is.GreaterThan(0), order[i].ToString());
            // A new resume point must be placed in the order, or it would never be saved.
            Assert.That(Enum.GetValues(typeof(ReturnStoryResumePoint)).Cast<ReturnStoryResumePoint>()
                .Where(p => p != ReturnStoryResumePoint.None), Is.EquivalentTo(order.Skip(1)));

            // Within the campaign entry, the chapter then settled tales break ties.
            var m08 = new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 8, 3);
            Assert.That(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 12, 0).CompareTo(m08),
                Is.GreaterThan(0));
            Assert.That(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 8, 4).CompareTo(m08),
                Is.GreaterThan(0));
            // Chapter detail never counts before the campaign entry.
            Assert.That(new ReturnStoryProgress(ReturnStoryResumePoint.ReturnVoyage, 12, 9),
                Is.EqualTo(new ReturnStoryProgress(ReturnStoryResumePoint.ReturnVoyage)));
        }

        [Test]
        public void NoResumePointNeverWritesOrReplaces()
        {
            var empty = ReturnStoryProgress.Read(Reader(new Dictionary<string, int>()));
            var prologueOnly = ReturnStoryProgress.Read(Reader(new Dictionary<string, int>
            {
                [WhitewaterPrelude.ThirdBellKey] = 1,
            }));
            Assert.That(ReturnStoryProgress.Read(null).HasResumePoint, Is.False);
            foreach (ReturnStoryProgress current in new[] { empty, prologueOnly })
            {
                Assert.That(current.HasResumePoint, Is.False);
                foreach (ReturnStorySavedFile file in new[]
                         {
                             ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot),
                             ReturnStorySavedFile.Unreadable(ReturnStoryAutosave.Slot),
                             FileAt(ReturnStoryProgress.None), FileAt(Campaign()),
                         })
                foreach (bool granted in new[] { false, true })
                foreach (bool returned in new[] { false, true })
                    Assert.That(Decide(current, Campaign(), file, granted, returned),
                        Is.EqualTo(ReturnStoryAutosaveDecision.NoResumePoint),
                        $"file {file.Progress} granted {granted} returned {returned}");
            }
        }

        [Test]
        public void OlderProgressNeverReplacesNewerFile()
        {
            ReturnStorySavedFile m08File = FileAt(Campaign());
            // Launch, Begin, play up to M07 night, leave: the M08 save stays.
            Assert.That(Decide(M07Night(), ReturnStoryProgress.None, m08File),
                Is.EqualTo(ReturnStoryAutosaveDecision.OlderThanFile));
            Assert.That(Decide(M07Night(), ReturnStoryProgress.None, m08File, returned: true),
                Is.EqualTo(ReturnStoryAutosaveDecision.OlderThanFile));
            Assert.That(Decide(Voyage(), M07Night(), m08File),
                Is.EqualTo(ReturnStoryAutosaveDecision.OlderThanFile));
            // An earlier chapter of the campaign never replaces a later one.
            var later = FileAt(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 12, 2));
            Assert.That(Decide(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 9, 5),
                    ReturnStoryProgress.None, later), Is.EqualTo(ReturnStoryAutosaveDecision.OlderThanFile));

            // Only after the player confirmed "Start over".
            Assert.That(Decide(M07Night(), ReturnStoryProgress.None, m08File, granted: true),
                Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            // The same or further progress (e.g. after loading that file) may replace it.
            Assert.That(Decide(Campaign(), ReturnStoryProgress.None, m08File),
                Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            Assert.That(Decide(new ReturnStoryProgress(ReturnStoryResumePoint.CampaignEntry, 12, 3),
                    ReturnStoryProgress.None, later), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            // A missing or unreadable file names nothing to protect.
            Assert.That(Decide(M07Night(), ReturnStoryProgress.None,
                ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot)), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            Assert.That(Decide(M07Night(), ReturnStoryProgress.None,
                ReturnStorySavedFile.Unreadable(ReturnStoryAutosave.Slot)), Is.EqualTo(ReturnStoryAutosaveDecision.Save));

            // Continue loads the further-along file; the AUTO slot wins ties.
            var checkpoint = new ReturnStorySavedFile(ReturnStoryAutosave.CheckpointSlot, true, true, Voyage(), true);
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(m08File, checkpoint).Slot,
                Is.EqualTo(ReturnStoryAutosave.Slot));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(FileAt(M07Night()), checkpoint).Slot,
                Is.EqualTo(ReturnStoryAutosave.CheckpointSlot));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(FileAt(Voyage()), checkpoint).Slot,
                Is.EqualTo(ReturnStoryAutosave.Slot));
            Assert.That(ReturnStoryAutosave.ChooseContinueFile(
                ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot),
                ReturnStorySavedFile.Missing(0)).CanContinue, Is.False);
        }

        [Test]
        public void AdvanceSavesOnceAndDefersInBattleOrLoading()
        {
            ReturnStorySavedFile file = ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot);
            ReturnStoryProgress saved = ReturnStoryProgress.None;
            int writes = 0;

            // One autosave poll as the title runs it: write on Save only.
            ReturnStoryAutosaveDecision Poll(ReturnStoryProgress current, bool battle = false,
                bool loading = false, bool scene = false, bool returned = false)
            {
                ReturnStoryAutosaveDecision decision = Decide(current, saved, file,
                    returned: returned, battle: battle, loading: loading, scene: scene);
                if (decision == ReturnStoryAutosaveDecision.Save)
                {
                    writes++;
                    saved = current;
                    file = FileAt(current);
                }
                return decision;
            }

            foreach (ReturnStoryProgress step in new[] { M07Night(), Voyage(), Campaign() })
            {
                int before = writes;
                Assert.That(Poll(step, battle: true), Is.EqualTo(ReturnStoryAutosaveDecision.Defer), step.ToString());
                Assert.That(Poll(step, loading: true), Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
                Assert.That(Poll(step, scene: true), Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
                Assert.That(writes, Is.EqualTo(before), "Nothing is written while deferred.");
                Assert.That(Poll(step), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
                Assert.That(Poll(step), Is.EqualTo(ReturnStoryAutosaveDecision.Unchanged));
                Assert.That(Poll(step), Is.EqualTo(ReturnStoryAutosaveDecision.Unchanged));
                Assert.That(writes, Is.EqualTo(before + 1), "One autosave per advance.");
            }
            // Returning to the title saves again, but never during a battle.
            Assert.That(Poll(Campaign(), battle: true, returned: true), Is.EqualTo(ReturnStoryAutosaveDecision.Defer));
            Assert.That(Poll(Campaign(), returned: true), Is.EqualTo(ReturnStoryAutosaveDecision.Save));
            Assert.That(writes, Is.EqualTo(4));
        }

        [Test]
        public void SavedFileFactsAreReadWithoutApplyingThem()
        {
            DataObject Entry(string key, int value)
            {
                var entry = new DataObject();
                entry.Set("key", key);
                entry.Set("value", value);
                return entry;
            }

            var variables = new DataObject();
            variables.Set("intVars", new[]
            {
                Entry(M07ExtractionFacts.ReturnVoyageKey, 2),
                Entry(WhitewaterPrelude.ThirdBellKey, 1),
            });
            var game = new DataObject();
            game.Set("variables", variables);
            var root = new DataObject();
            root.Set("game", game);

            Func<string, int> facts = ReturnStoryAutosave.ReadSavedInts(root);
            Assert.That(facts, Is.Not.Null);
            Assert.That(facts(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
            Assert.That(facts(WhitewaterPrelude.ThirdBellKey), Is.EqualTo(1));
            Assert.That(facts("rpg.story.never-saved"), Is.Zero);
            Assert.That(facts(null), Is.Zero);
            Assert.That(ReturnStoryAutosave.ReadSavedInts(new DataObject()), Is.Null, "No Makinom game root.");
            Assert.That(ReturnStoryAutosave.ReadSavedInts(null), Is.Null);

            // A torn voyage marker without its record names nothing to continue.
            ReturnStorySavedFile described = ReturnStorySavedFile.Describe(ReturnStoryAutosave.Slot, root, true);
            Assert.That(described.Readable, Is.True);
            Assert.That(described.CanContinue, Is.False);
            Assert.That(ReturnStorySavedFile.Describe(ReturnStoryAutosave.Slot, root, false).Readable, Is.False);
            Assert.That(ReturnStoryAutosave.Slot, Is.EqualTo(SaveGameHandler.AUTOSAVE_INDEX));
            Assert.That(ReturnStoryAutosave.Slot, Is.Not.EqualTo(ReturnStoryAutosave.CheckpointSlot),
                "The autosave never shares the player's manual checkpoint slot.");
        }
    }
}
