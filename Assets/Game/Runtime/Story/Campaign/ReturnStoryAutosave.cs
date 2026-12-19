using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>
    /// How far a set of saved facts has carried the story, in an explicit
    /// order (ReturnStoryResumePoint values are names, not an order). Within
    /// the post-M07 campaign entry the main chapter and the number of settled
    /// roster cases and regional tales break ties.
    /// </summary>
    public readonly struct ReturnStoryProgress : IComparable<ReturnStoryProgress>, IEquatable<ReturnStoryProgress>
    {
        public ReturnStoryProgress(ReturnStoryResumePoint point, int chapter = 0, int settledStories = 0)
        {
            Point = point;
            bool campaign = point == ReturnStoryResumePoint.CampaignEntry;
            Chapter = campaign ? Math.Max(0, chapter) : 0;
            SettledStories = campaign ? Math.Max(0, settledStories) : 0;
        }

        public ReturnStoryResumePoint Point { get; }
        public int Chapter { get; }
        public int SettledStories { get; }
        public int Rank => RankOf(Point);
        public bool HasResumePoint => Rank > 0;
        /// <summary>
        /// The whole story is recorded (M16 confirmed): Continue can only
        /// reopen the story ledger, so the title names it as a look back.
        /// </summary>
        public bool StoryFinished =>
            Point == ReturnStoryResumePoint.CampaignEntry &&
            Chapter == (int)ReturnMainChapter.StoryCompleted;

        public static readonly ReturnStoryProgress None = new ReturnStoryProgress(ReturnStoryResumePoint.None);

        /// <summary>Story order of the resume points; 0 means nothing to continue.</summary>
        public static int RankOf(ReturnStoryResumePoint point)
        {
            switch (point)
            {
                case ReturnStoryResumePoint.M04XiaodouFarewell: return 1;
                case ReturnStoryResumePoint.M05RedSaltHarbor: return 2;
                case ReturnStoryResumePoint.M06MineCamp: return 3;
                case ReturnStoryResumePoint.M07ExtractionNight: return 4;
                case ReturnStoryResumePoint.ReturnVoyage: return 5;
                case ReturnStoryResumePoint.CampaignEntry: return 6;
                default: return 0;
            }
        }

        /// <summary>Reads the progress named by saved facts (memory or a save file).</summary>
        public static ReturnStoryProgress Read(Func<string, int> getInt)
        {
            if (getInt == null)
                return None;
            ReturnStoryResumePoint point = ReturnStoryResume.Evaluate(getInt);
            if (point != ReturnStoryResumePoint.CampaignEntry ||
                !ReturnStoryLedger.TryBuildSnapshot(getInt, out ReturnStoryProgressSnapshot snapshot))
                return new ReturnStoryProgress(point);
            return new ReturnStoryProgress(point, (int)snapshot.ActiveChapter,
                snapshot.SettledRosterCaseCount + snapshot.SettledRegionalStoryCount);
        }

        public int CompareTo(ReturnStoryProgress other)
        {
            int byRank = Rank.CompareTo(other.Rank);
            if (byRank != 0)
                return byRank;
            int byChapter = Chapter.CompareTo(other.Chapter);
            return byChapter != 0 ? byChapter : SettledStories.CompareTo(other.SettledStories);
        }

        public bool Equals(ReturnStoryProgress other) =>
            Point == other.Point && Chapter == other.Chapter && SettledStories == other.SettledStories;

        public override bool Equals(object obj) => obj is ReturnStoryProgress other && Equals(other);

        public override int GetHashCode() => ((int)Point * 397 + Chapter) * 397 + SettledStories;

        public override string ToString() => $"{Point} chapter {Chapter} settled {SettledStories}";
    }

    /// <summary>What a save file on disk holds, read without applying it.</summary>
    public readonly struct ReturnStorySavedFile
    {
        public ReturnStorySavedFile(int slot, bool exists, bool readable,
            ReturnStoryProgress progress, bool hasOutboundFacts, int saveTimestamp = 0)
        {
            Slot = slot;
            Exists = exists;
            Readable = exists && readable;
            Progress = Readable ? progress : ReturnStoryProgress.None;
            HasOutboundFacts = Readable && hasOutboundFacts;
            SaveTimestamp = Readable ? Math.Max(0, saveTimestamp) : 0;
        }

        /// <summary>
        /// Makinom's own save time: the root "savetimestamp" that
        /// SaveGameHandler.GetSaveData writes (seconds since 1970, local
        /// clock). 0 when the file carries none.
        /// </summary>
        public const string SaveTimestampKey = "savetimestamp";

        public int Slot { get; }
        public bool Exists { get; }
        public bool Readable { get; }
        public ReturnStoryProgress Progress { get; }
        /// <summary>True when Begin the story would start over this file's voyage.</summary>
        public bool HasOutboundFacts { get; }
        /// <summary>When Makinom wrote the file (see <see cref="SaveTimestampKey"/>); 0 if unknown.</summary>
        public int SaveTimestamp { get; }
        public bool CanContinue => Readable && Progress.HasResumePoint;
        /// <summary>
        /// A readable file with neither a resume point nor any voyage: what
        /// "Start over" writes to the AUTO slot once the old voyage is gone
        /// (the in-story autosave never writes a file without a resume point).
        /// </summary>
        public bool StartsOver => Readable && !Progress.HasResumePoint && !HasOutboundFacts;

        public static ReturnStorySavedFile Missing(int slot) =>
            new ReturnStorySavedFile(slot, false, false, ReturnStoryProgress.None, false);

        public static ReturnStorySavedFile Unreadable(int slot) =>
            new ReturnStorySavedFile(slot, true, false, ReturnStoryProgress.None, false);

        /// <summary>Describes a file's facts; <paramref name="readable"/> is the caller's root/scene check.</summary>
        public static ReturnStorySavedFile Describe(int slot, DataObject data, bool readable)
        {
            Func<string, int> facts = readable ? ReturnStoryAutosave.ReadSavedInts(data) : null;
            if (facts == null)
                return Unreadable(slot);
            int saveTimestamp = 0;
            data.Get(SaveTimestampKey, ref saveTimestamp);
            return new ReturnStorySavedFile(slot, true, true, ReturnStoryProgress.Read(facts),
                ReturnOpeningContinuation.HasPreviousOutboundFacts(facts), saveTimestamp);
        }
    }

    public enum ReturnStoryAutosaveDecision
    {
        /// <summary>Write the autosave now.</summary>
        Save = 0,
        /// <summary>The facts name no resume point: never write (S00, M00-M03, torn saves).</summary>
        NoResumePoint = 1,
        /// <summary>The resume point has not moved since the last autosave.</summary>
        Unchanged = 2,
        /// <summary>A battle, a load or a scene change is running: try again later.</summary>
        Defer = 3,
        /// <summary>The file on disk is further along and the player never chose to replace it.</summary>
        OlderThanFile = 4
    }

    /// <summary>
    /// The automatic save of the story (TITLE-CONTINUE-001). Decides when
    /// Makinom/ORK write their own AUTO slot and reads a file's Makinom
    /// facts without loading it. Every write goes through Maki.SaveGame.
    /// </summary>
    public static class ReturnStoryAutosave
    {
        /// <summary>Makinom's first AUTO slot (SaveGameHandler.AUTOSAVE_INDEX, file "savegameAUTO0").</summary>
        public static int Slot => SaveGameHandler.AUTOSAVE_INDEX;

        /// <summary>The manual checkpoint slot of the title's Save / Load buttons.</summary>
        public const int CheckpointSlot = 0;

        public static ReturnStoryAutosaveDecision Decide(
            ReturnStoryProgress current,
            ReturnStoryProgress lastSaved,
            ReturnStorySavedFile file,
            bool overwriteGranted,
            bool storyReturned,
            bool inBattle,
            bool loading,
            bool sceneLoading)
        {
            if (!current.HasResumePoint)
                return ReturnStoryAutosaveDecision.NoResumePoint;
            if (!storyReturned && current.Equals(lastSaved))
                return ReturnStoryAutosaveDecision.Unchanged;
            if (inBattle || loading || sceneLoading)
                return ReturnStoryAutosaveDecision.Defer;
            if (file.Readable && !overwriteGranted && current.CompareTo(file.Progress) < 0)
                return ReturnStoryAutosaveDecision.OlderThanFile;
            return ReturnStoryAutosaveDecision.Save;
        }

        /// <summary>
        /// The file Continue loads when nothing is in memory: the most
        /// recently written one that can continue, by Makinom's own save time.
        /// When the times are equal or either is missing, the furthest one,
        /// AUTO on ties. (A new run after Start over may be behind an older
        /// manual checkpoint; it must still be the one Continue offers.)
        /// An AUTO file written by Start over at or after the checkpoint's
        /// time offers nothing: the player chose to leave that voyage, and the
        /// checkpoint stays loadable from its own button.
        /// </summary>
        public static ReturnStorySavedFile ChooseContinueFile(ReturnStorySavedFile autosave, ReturnStorySavedFile checkpoint)
        {
            if (!checkpoint.CanContinue)
                return autosave;
            if (autosave.StartsOver && autosave.SaveTimestamp > 0 &&
                autosave.SaveTimestamp >= checkpoint.SaveTimestamp)
                return autosave;
            if (!autosave.CanContinue)
                return checkpoint;
            if (autosave.SaveTimestamp > 0 && checkpoint.SaveTimestamp > 0 &&
                autosave.SaveTimestamp != checkpoint.SaveTimestamp)
                return checkpoint.SaveTimestamp > autosave.SaveTimestamp ? checkpoint : autosave;
            return checkpoint.Progress.CompareTo(autosave.Progress) > 0 ? checkpoint : autosave;
        }

        /// <summary>
        /// Makinom's saved integer variables ("game" / "variables" / "intVars",
        /// as VariableHandler.SaveGame writes them), read into a lookup without
        /// touching the live game. Null when the file has no Makinom game root.
        /// </summary>
        public static Func<string, int> ReadSavedInts(DataObject data)
        {
            DataObject game = data?.GetFile("game");
            if (game == null)
                return null;
            var values = new Dictionary<string, int>(StringComparer.Ordinal);
            DataObject[] entries = game.GetFile("variables")?.GetFileArray("intVars");
            if (entries != null)
            {
                foreach (DataObject entry in entries)
                {
                    if (entry == null)
                        continue;
                    string key = null;
                    int value = 0;
                    if (entry.Get("key", ref key) && !string.IsNullOrEmpty(key) && entry.Get("value", ref value))
                        values[key] = value;
                }
            }
            return name => name != null && values.TryGetValue(name, out int found) ? found : 0;
        }
    }
}
