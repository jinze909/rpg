using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapSaveSlotId : byte
    {
        AutoSave = 0,
        Slot1 = 1,
        Slot2 = 2,
        Slot3 = 3
    }

    public interface IRpgMapSaveSlotStorage
    {
        bool TryRead(string storageKey, out string payload);
        void Write(string storageKey, string payload);
        void Delete(string storageKey);
    }

    public sealed class RpgMapInMemorySaveSlotStorage : IRpgMapSaveSlotStorage
    {
        private readonly Dictionary<string, string> _entries =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public bool TryRead(string storageKey, out string payload)
        {
            if (string.IsNullOrEmpty(storageKey))
            {
                payload = string.Empty;
                return false;
            }

            return _entries.TryGetValue(storageKey, out payload);
        }

        public void Write(string storageKey, string payload)
        {
            if (string.IsNullOrEmpty(storageKey))
            {
                return;
            }

            _entries[storageKey] = payload ?? string.Empty;
        }

        public void Delete(string storageKey)
        {
            if (string.IsNullOrEmpty(storageKey))
            {
                return;
            }

            _entries.Remove(storageKey);
        }
    }

    public sealed class RpgMapPlayerPrefsSaveSlotStorage : IRpgMapSaveSlotStorage
    {
        public bool TryRead(string storageKey, out string payload)
        {
            payload = string.Empty;
            if (string.IsNullOrEmpty(storageKey) || !PlayerPrefs.HasKey(storageKey))
            {
                return false;
            }

            payload = PlayerPrefs.GetString(storageKey, string.Empty);
            // A present key with damaged/empty content is still an occupied slot.
            return true;
        }

        public void Write(string storageKey, string payload)
        {
            if (string.IsNullOrEmpty(storageKey))
            {
                return;
            }

            PlayerPrefs.SetString(storageKey, payload ?? string.Empty);
            PlayerPrefs.Save();
        }

        public void Delete(string storageKey)
        {
            if (string.IsNullOrEmpty(storageKey))
            {
                return;
            }

            if (PlayerPrefs.HasKey(storageKey))
            {
                PlayerPrefs.DeleteKey(storageKey);
                PlayerPrefs.Save();
            }
        }
    }

    public readonly struct RpgMapSaveSlotSummary
    {
        public RpgMapSaveSlotSummary(
            RpgMapSaveSlotId slotId,
            string slotDisplayNameZh,
            bool isOccupied,
            bool isCorrupted,
            string diagnosticMessageZh,
            RpgWorldMapId mapId,
            string mapDisplayNameZh,
            int saltSilverBalance,
            int worldFlagCount,
            int dayCount,
            string formattedClock,
            string savedAtUtcIso,
            string customLabelZh)
        {
            SlotId = slotId;
            SlotDisplayNameZh = slotDisplayNameZh ?? string.Empty;
            IsOccupied = isOccupied;
            IsCorrupted = isCorrupted;
            DiagnosticMessageZh = diagnosticMessageZh ?? string.Empty;
            MapId = mapId;
            MapDisplayNameZh = mapDisplayNameZh ?? string.Empty;
            SaltSilverBalance = saltSilverBalance;
            WorldFlagCount = worldFlagCount;
            DayCount = dayCount;
            FormattedClock = formattedClock ?? string.Empty;
            SavedAtUtcIso = savedAtUtcIso ?? string.Empty;
            CustomLabelZh = customLabelZh ?? string.Empty;
        }

        public RpgMapSaveSlotId SlotId { get; }
        public string SlotDisplayNameZh { get; }
        public bool IsOccupied { get; }
        public bool IsCorrupted { get; }
        public string DiagnosticMessageZh { get; }
        public RpgWorldMapId MapId { get; }
        public string MapDisplayNameZh { get; }
        public int SaltSilverBalance { get; }
        public int WorldFlagCount { get; }
        public int DayCount { get; }
        public string FormattedClock { get; }
        public string SavedAtUtcIso { get; }
        public string CustomLabelZh { get; }
    }

    /// <summary>
    /// Multi-slot expedition save manager for the world-map RPG world (1 AutoSave + 3 manual slots).
    /// Wraps RpgMapSaveSnapshotSerializer with versioned envelopes, corrupt-slot isolation,
    /// deterministic metadata summaries, and strict rpg.world.save_slot.* key isolation.
    /// </summary>
    public sealed class RpgMapSaveSlotManager
    {
        public const string StorageKeyPrefix = "rpg.world.save_slot.";
        private const string SaltSilverKey = "rpg.world.supply.salt_silver_balance";
        private const int CurrentEnvelopeVersion = 1;
        private const string LegacyTimestampFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
        private const string PreciseTimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

        // Slot names, player-facing errors and diagnostics are display copy
        // for the Chinese (*Zh) channel; they read the zh-Hans Rpg UI table
        // whatever the current UI language. Storage keys, the envelope and
        // the saved autosave label below are serialized data and stay inline.
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private static readonly RpgMapSaveSlotId[] OrderedSlots =
        {
            RpgMapSaveSlotId.AutoSave,
            RpgMapSaveSlotId.Slot1,
            RpgMapSaveSlotId.Slot2,
            RpgMapSaveSlotId.Slot3
        };

        [Serializable]
        private sealed class SaveSlotEnvelope
        {
            public int envelopeVersion = CurrentEnvelopeVersion;
            public string savedAtUtcIso = string.Empty;
            public string customLabelZh = string.Empty;
            public string snapshotJson = string.Empty;
        }

        private readonly IRpgMapSaveSlotStorage _storage;
        private readonly Func<DateTime> _utcNowProvider;

        public RpgMapSaveSlotManager(
            IRpgMapSaveSlotStorage storage = null,
            Func<DateTime> utcNowProvider = null)
        {
            _storage = storage ?? new RpgMapInMemorySaveSlotStorage();
            _utcNowProvider = utcNowProvider ?? (() => DateTime.UtcNow);
        }

        public static IReadOnlyList<RpgMapSaveSlotId> AllSlots => OrderedSlots;

        private static bool IsKnownSlot(RpgMapSaveSlotId slotId) =>
            slotId == RpgMapSaveSlotId.AutoSave || slotId == RpgMapSaveSlotId.Slot1 ||
            slotId == RpgMapSaveSlotId.Slot2 || slotId == RpgMapSaveSlotId.Slot3;

        public static string GetStorageKey(RpgMapSaveSlotId slotId)
        {
            switch (slotId)
            {
                case RpgMapSaveSlotId.Slot1: return StorageKeyPrefix + "slot_1";
                case RpgMapSaveSlotId.Slot2: return StorageKeyPrefix + "slot_2";
                case RpgMapSaveSlotId.Slot3: return StorageKeyPrefix + "slot_3";
                case RpgMapSaveSlotId.AutoSave: return StorageKeyPrefix + "autosave";
                default: throw new ArgumentOutOfRangeException(nameof(slotId), slotId, "Unknown save slot.");
            }
        }

        private static string SlotNameKey(RpgMapSaveSlotId slotId)
        {
            switch (slotId)
            {
                case RpgMapSaveSlotId.Slot1: return "map.save_slot.name.slot1";
                case RpgMapSaveSlotId.Slot2: return "map.save_slot.name.slot2";
                case RpgMapSaveSlotId.Slot3: return "map.save_slot.name.slot3";
                case RpgMapSaveSlotId.AutoSave: return "map.save_slot.name.autosave";
                default: return "map.save_slot.name.invalid";
            }
        }

        public static string GetSlotDisplayNameZh(RpgMapSaveSlotId slotId) => Zh(SlotNameKey(slotId));

        internal static string GetLocalizedSlotDisplayName(RpgMapSaveSlotId slotId) =>
            RpgUiLocalization.Get(SlotNameKey(slotId));

        public bool TrySaveSlot(
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapSaveSlotId slotId,
            out RpgMapSaveSlotSummary summary,
            out string error,
            string customLabelZh = null)
        {
            summary = BuildEmptySummary(slotId);
            error = string.Empty;

            if (!IsKnownSlot(slotId))
            {
                error = "Unknown save slot.";
                return false;
            }

            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                error = "Bootstrapper is null or disposed.";
                return false;
            }

            // In-flight encounters are deliberately transient and are not
            // serialized. Never overwrite a usable checkpoint with an
            // incomplete encounter state, including via the quick-save key.
            if (bootstrapper.Driver.Facade.Session.Host.Bridge.IsInDangerEncounter)
            {
                error = Zh("map.save_slot.error.encounter");
                return false;
            }

            string snapshotJson = bootstrapper.ExportSaveJson();
            if (!RpgMapSaveSnapshotSerializer.TryDeserialize(
                snapshotJson, out RpgMapSaveSnapshot verifiedSnapshot, out error))
            {
                return false;
            }

            DateTime utcNow = _utcNowProvider().ToUniversalTime();
            // Preserve legacy whole-second strings, but retain sub-second ordering
            // when a manual checkpoint follows an autosave within the same second.
            string utcIso = utcNow.ToString(
                utcNow.Ticks % TimeSpan.TicksPerSecond == 0 ? LegacyTimestampFormat : PreciseTimestampFormat,
                CultureInfo.InvariantCulture);
            var envelope = new SaveSlotEnvelope
            {
                envelopeVersion = CurrentEnvelopeVersion,
                savedAtUtcIso = utcIso,
                customLabelZh = string.IsNullOrWhiteSpace(customLabelZh) ? string.Empty : customLabelZh.Trim(),
                snapshotJson = snapshotJson
            };

            string encoded = JsonUtility.ToJson(envelope, false);
            if (!TryWriteVerified(slotId, encoded, out error))
            {
                return false;
            }

            summary = BuildValidSummary(slotId, envelope, verifiedSnapshot);
            return true;
        }

        public bool TryAutoSave(
            RpgMapSceneBootstrapper bootstrapper,
            out RpgMapSaveSlotSummary summary,
            out string error,
            string reasonLabelZh = null)
        {
            // Saved value: the label is written into the slot envelope (customLabelZh).
            string label = string.IsNullOrWhiteSpace(reasonLabelZh) ? "营地自动记录" : reasonLabelZh.Trim();
            return TrySaveSlot(bootstrapper, RpgMapSaveSlotId.AutoSave, out summary, out error, label);
        }

        public bool TryLoadSlot(
            RpgMapSceneBootstrapper bootstrapper,
            RpgMapSaveSlotId slotId,
            out RpgMapSaveSlotSummary summary,
            out string error)
        {
            summary = BuildEmptySummary(slotId);
            error = string.Empty;

            if (!IsKnownSlot(slotId))
            {
                error = "Unknown save slot.";
                return false;
            }

            if (bootstrapper == null || bootstrapper.IsDisposed)
            {
                error = "Bootstrapper is null or disposed.";
                return false;
            }

            if (!TryReadAndVerifyEnvelope(
                slotId, out SaveSlotEnvelope envelope, out RpgMapSaveSnapshot snapshot, out bool occupied, out error))
            {
                summary = occupied ? BuildCorruptedSummary(slotId, error) : BuildEmptySummary(slotId);
                return false;
            }

            if (!bootstrapper.TryImportSaveJson(envelope.snapshotJson, out error))
            {
                summary = BuildCorruptedSummary(slotId, error);
                return false;
            }

            summary = BuildValidSummary(slotId, envelope, snapshot);
            return true;
        }

        public bool TryCopySlot(
            RpgMapSaveSlotId sourceSlotId,
            RpgMapSaveSlotId targetSlotId,
            out string error)
        {
            error = string.Empty;
            if (!IsKnownSlot(sourceSlotId) || !IsKnownSlot(targetSlotId))
            {
                error = "Unknown save slot.";
                return false;
            }

            if (sourceSlotId == targetSlotId)
            {
                error = "Source and target save slots must differ.";
                return false;
            }

            if (!TryReadAndVerifyEnvelope(sourceSlotId, out SaveSlotEnvelope envelope, out _, out _, out error))
            {
                return false;
            }

            string encoded = JsonUtility.ToJson(envelope, false);
            return TryWriteVerified(targetSlotId, encoded, out error);
        }

        public bool DeleteSlot(RpgMapSaveSlotId slotId)
        {
            if (!IsKnownSlot(slotId))
            {
                return false;
            }

            string key = GetStorageKey(slotId);
            string previous;
            try
            {
                if (!_storage.TryRead(key, out previous))
                    return false;
            }
            catch (Exception)
            {
                // Never mutate an unreadable slot.
                return false;
            }

            try
            {
                _storage.Delete(key);
                if (!_storage.TryRead(key, out _))
                    return true;
            }
            catch (Exception)
            {
                // A failed delete may already have changed the stored payload.
            }

            // Match failed-save compensation: preserve the exact previous
            // envelope (including corrupt or blank records) if deletion was
            // not confirmed. A failed recovery is still a failed deletion.
            TryRestorePreviousSlot(key, true, previous);
            return false;
        }

        private bool TryWriteVerified(RpgMapSaveSlotId slotId, string encoded, out string error)
        {
            error = string.Empty;
            string key = GetStorageKey(slotId);
            bool hadPrevious;
            string previous;
            try
            {
                // Do not overwrite a checkpoint whose previous payload cannot
                // be read. Keep even a corrupt prior envelope byte-for-byte.
                hadPrevious = _storage.TryRead(key, out previous);
            }
            catch (Exception)
            {
                error = Zh("map.save_slot.error.previous_unreadable");
                return false;
            }

            try
            {
                _storage.Write(key, encoded);
                if (_storage.TryRead(key, out string stored) &&
                    string.Equals(encoded, stored, StringComparison.Ordinal))
                {
                    return true;
                }

                error = Zh("map.save_slot.error.write_unconfirmed");
            }
            catch (Exception)
            {
                error = Zh("map.save_slot.error.storage_failed");
            }

            // A void write may have partially replaced or removed the previous
            // slot. Compensate only after observing its current state; the
            // adapter does not provide an atomic transaction.
            if (!TryRestorePreviousSlot(key, hadPrevious, previous))
                error = string.Format(Zh("map.save_slot.error.restore_unconfirmed"), error);
            return false;
        }

        private bool TryRestorePreviousSlot(string key, bool hadPrevious, string previous)
        {
            try
            {
                bool occupied = _storage.TryRead(key, out string current);
                if (occupied == hadPrevious &&
                    (!occupied || string.Equals(current, previous, StringComparison.Ordinal)))
                    return true;

                if (hadPrevious)
                    _storage.Write(key, previous);
                else
                    _storage.Delete(key);

                occupied = _storage.TryRead(key, out current);
                return occupied == hadPrevious &&
                    (!occupied || string.Equals(current, previous, StringComparison.Ordinal));
            }
            catch (Exception)
            {
                // An unavailable reader or failed compensation cannot prove
                // the original checkpoint is intact.
                return false;
            }
        }

        // The HUD uses the exact stored envelope as its revision token, including
        // corrupt payloads and same-timestamp replacements. No save format change.
        internal bool TryReadSlotRevision(RpgMapSaveSlotId slotId, out string revision)
        {
            revision = null;
            if (!IsKnownSlot(slotId)) return false;
            try
            {
                bool occupied = _storage.TryRead(GetStorageKey(slotId), out string payload);
                revision = MakeSlotRevision(occupied, payload);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // An occupied null/blank payload must remain distinct from an empty slot.
        private static string MakeSlotRevision(bool occupied, string payload) =>
            !occupied ? "E" : payload == null ? "N" : "P" + payload;

        public RpgMapSaveSlotSummary InspectSlot(RpgMapSaveSlotId slotId) =>
            InspectSlotWithRevision(slotId, out _, out _);

        internal RpgMapSaveSlotSummary InspectSlotWithRevision(
            RpgMapSaveSlotId slotId, out string revision, out bool readable)
        {
            if (!TryReadAndVerifyEnvelope(
                slotId, out SaveSlotEnvelope envelope, out RpgMapSaveSnapshot snapshot,
                out bool occupied, out string error, out revision))
            {
                readable = revision != null;
                return occupied ? BuildCorruptedSummary(slotId, error) : BuildEmptySummary(slotId);
            }

            readable = true;
            return BuildValidSummary(slotId, envelope, snapshot);
        }

        public List<RpgMapSaveSlotSummary> ListAllSlots()
        {
            var result = new List<RpgMapSaveSlotSummary>(OrderedSlots.Length);
            for (int i = 0; i < OrderedSlots.Length; i++)
            {
                result.Add(InspectSlot(OrderedSlots[i]));
            }

            return result;
        }

        public bool TryFindMostRecentValidSlot(out RpgMapSaveSlotSummary summary)
        {
            summary = default;
            bool found = false;
            DateTime bestTimestamp = DateTime.MinValue;

            for (int i = 0; i < OrderedSlots.Length; i++)
            {
                RpgMapSaveSlotSummary candidate = InspectSlot(OrderedSlots[i]);
                if (!candidate.IsOccupied || candidate.IsCorrupted)
                {
                    continue;
                }

                // Compare actual UTC instants, not strings: a legacy timestamp
                // ending in Z sorts after a fractional timestamp in the same second.
                DateTime timestamp = ParseSavedAtUtc(candidate.SavedAtUtcIso);
                if (!found || timestamp > bestTimestamp)
                {
                    found = true;
                    bestTimestamp = timestamp;
                    summary = candidate;
                }
            }

            return found;
        }

        // Sub-second precision is persistence metadata, not a wider HUD label.
        internal static string FormatSavedAtUtcForDisplay(string timestamp)
        {
            const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            return DateTime.TryParseExact(timestamp, PreciseTimestampFormat, CultureInfo.InvariantCulture, styles, out DateTime precise)
                ? precise.ToString(LegacyTimestampFormat, CultureInfo.InvariantCulture)
                : timestamp ?? string.Empty;
        }

        private static DateTime ParseSavedAtUtc(string timestamp)
        {
            const DateTimeStyles styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            if (DateTime.TryParseExact(timestamp, PreciseTimestampFormat, CultureInfo.InvariantCulture, styles, out DateTime precise) ||
                DateTime.TryParseExact(timestamp, LegacyTimestampFormat, CultureInfo.InvariantCulture, styles, out precise))
            {
                return precise;
            }

            // A valid snapshot with damaged or missing date metadata stays loadable,
            // but cannot outrank a checkpoint with a known creation time.
            return DateTime.MinValue;
        }

        private bool TryReadAndVerifyEnvelope(
            RpgMapSaveSlotId slotId,
            out SaveSlotEnvelope envelope,
            out RpgMapSaveSnapshot snapshot,
            out bool occupied,
            out string error) =>
            TryReadAndVerifyEnvelope(slotId, out envelope, out snapshot, out occupied, out error, out _);

        private bool TryReadAndVerifyEnvelope(
            RpgMapSaveSlotId slotId,
            out SaveSlotEnvelope envelope,
            out RpgMapSaveSnapshot snapshot,
            out bool occupied,
            out string error,
            out string revision)
        {
            revision = null;
            envelope = null;
            snapshot = null;
            occupied = false;
            error = string.Empty;

            if (!IsKnownSlot(slotId))
            {
                error = "Unknown save slot.";
                return false;
            }

            string rawPayload;
            try
            {
                occupied = _storage.TryRead(GetStorageKey(slotId), out rawPayload);
                revision = MakeSlotRevision(occupied, rawPayload);
            }
            catch (Exception)
            {
                // Unknown occupancy must not be treated as a confirmed empty slot.
                occupied = true;
                error = Zh("map.save_slot.error.slot_unreadable");
                return false;
            }

            if (!occupied)
            {
                error = "Save slot is empty.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(rawPayload))
            {
                error = "Save slot payload is missing or blank.";
                return false;
            }
            try
            {
                envelope = JsonUtility.FromJson<SaveSlotEnvelope>(rawPayload);
            }
            catch (Exception ex)
            {
                error = "Corrupted save envelope JSON: " + ex.Message;
                return false;
            }

            if (envelope == null || envelope.envelopeVersion != CurrentEnvelopeVersion)
            {
                error = "Unsupported or null save slot envelope.";
                return false;
            }

            if (!RpgMapSaveSnapshotSerializer.TryDeserialize(
                envelope.snapshotJson, out snapshot, out error))
            {
                return false;
            }

            return true;
        }

        private static RpgMapSaveSlotSummary BuildEmptySummary(RpgMapSaveSlotId slotId)
        {
            return new RpgMapSaveSlotSummary(
                slotId,
                GetSlotDisplayNameZh(slotId),
                isOccupied: false,
                isCorrupted: false,
                diagnosticMessageZh: Zh("map.save_slot.diagnostic.empty"),
                mapId: RpgWorldMapId.EchoWell,
                mapDisplayNameZh: string.Empty,
                saltSilverBalance: 0,
                worldFlagCount: 0,
                dayCount: 0,
                formattedClock: string.Empty,
                savedAtUtcIso: string.Empty,
                customLabelZh: string.Empty);
        }

        private static RpgMapSaveSlotSummary BuildCorruptedSummary(
            RpgMapSaveSlotId slotId,
            string error)
        {
            return new RpgMapSaveSlotSummary(
                slotId,
                GetSlotDisplayNameZh(slotId),
                isOccupied: true,
                isCorrupted: true,
                diagnosticMessageZh: string.Format(Zh("map.save_slot.diagnostic.corrupted"), error ?? string.Empty),
                mapId: RpgWorldMapId.EchoWell,
                mapDisplayNameZh: string.Empty,
                saltSilverBalance: 0,
                worldFlagCount: 0,
                dayCount: 0,
                formattedClock: string.Empty,
                savedAtUtcIso: string.Empty,
                customLabelZh: string.Empty);
        }

        private static RpgMapSaveSlotSummary BuildValidSummary(
            RpgMapSaveSlotId slotId,
            SaveSlotEnvelope envelope,
            RpgMapSaveSnapshot snapshot)
        {
            RpgWorldMapId mapId = (RpgWorldMapId)snapshot.activeMapId;
            int saltSilver = 0;
            int flagCount = snapshot.worldIntFlags != null ? snapshot.worldIntFlags.Count : 0;
            if (snapshot.worldIntFlags != null)
            {
                for (int i = 0; i < snapshot.worldIntFlags.Count; i++)
                {
                    if (string.Equals(snapshot.worldIntFlags[i].key, SaltSilverKey, StringComparison.Ordinal))
                    {
                        // Match the live wallet's non-negative balance without rewriting the saved fact.
                        saltSilver = Math.Max(0, snapshot.worldIntFlags[i].value);
                        break;
                    }
                }
            }

            var atmo = new RpgMapWeatherAndTimeOfDayService();
            if (snapshot.atmosphereState != null && snapshot.atmosphereState.Count > 0)
            {
                var atmoDict = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < snapshot.atmosphereState.Count; i++)
                {
                    atmoDict[snapshot.atmosphereState[i].key] = snapshot.atmosphereState[i].value ?? string.Empty;
                }

                atmo.ImportPersistenceState(atmoDict);
            }

            RpgMapAtmosphereSnapshot atmoSnap = atmo.GetSnapshot(mapId);

            return new RpgMapSaveSlotSummary(
                slotId,
                GetSlotDisplayNameZh(slotId),
                isOccupied: true,
                isCorrupted: false,
                diagnosticMessageZh: Zh("map.save_slot.diagnostic.verified"),
                mapId: mapId,
                mapDisplayNameZh: ResolveMapDisplayNameZh(mapId),
                saltSilverBalance: saltSilver,
                worldFlagCount: flagCount,
                dayCount: atmoSnap.DayCount,
                formattedClock: atmoSnap.FormattedClock,
                savedAtUtcIso: envelope.savedAtUtcIso ?? string.Empty,
                customLabelZh: envelope.customLabelZh ?? string.Empty);
        }

        private static string ResolveMapDisplayNameZh(RpgWorldMapId mapId)
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                if (spec.MapId == mapId)
                {
                    return spec.DisplayNameZh;
                }
            }

            return mapId.ToString();
        }
    }
}
