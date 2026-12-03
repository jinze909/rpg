using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Rpg.Soundwell
{
    [Serializable]
    public struct RpgMapIntKeyEntry
    {
        public string key;
        public int value;
    }

    [Serializable]
    public struct RpgMapStringKeyEntry
    {
        public string key;
        public string value;
    }

    [Serializable]
    public sealed class RpgMapSaveSnapshot
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public int activeMapId;
        public float playerTileX;
        public float playerTileY;
        public List<RpgMapIntKeyEntry> worldIntFlags = new List<RpgMapIntKeyEntry>();
        public List<RpgMapStringKeyEntry> atmosphereState = new List<RpgMapStringKeyEntry>();
        public string checksum = string.Empty;
    }

    /// <summary>
    /// Deterministic, versioned, checksum-verified JSON snapshot serializer for the
    /// world-map RPG world state. Strictly filters keys to the rpg.return.world.*
    /// namespace so main-story M00-M16 / ST01-ST06 / RC01-RC05 flags are never clobbered.
    /// </summary>
    public static class RpgMapSaveSnapshotSerializer
    {
        public static RpgMapSaveSnapshot Capture(
            RpgWorldMapId activeMapId,
            Vector2 playerTile,
            IReadOnlyDictionary<string, int> intStore,
            RpgMapWeatherAndTimeOfDayService atmosphere = null)
        {
            var snapshot = new RpgMapSaveSnapshot
            {
                schemaVersion = RpgMapSaveSnapshot.CurrentSchemaVersion,
                activeMapId = (int)activeMapId,
                playerTileX = IsFinite(playerTile.x) ? playerTile.x : 0f,
                playerTileY = IsFinite(playerTile.y) ? playerTile.y : 0f,
                worldIntFlags = new List<RpgMapIntKeyEntry>(),
                atmosphereState = new List<RpgMapStringKeyEntry>()
            };

            if (intStore != null)
            {
                var keys = new List<string>();
                foreach (string k in intStore.Keys)
                {
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(k))
                    {
                        keys.Add(k);
                    }
                }

                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count; i++)
                {
                    string k = keys[i];
                    snapshot.worldIntFlags.Add(new RpgMapIntKeyEntry
                    {
                        key = k,
                        value = intStore[k]
                    });
                }
            }

            if (atmosphere != null)
            {
                Dictionary<string, string> exported = atmosphere.ExportPersistenceState();
                var keys = new List<string>(exported.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count; i++)
                {
                    string k = keys[i];
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(k))
                    {
                        snapshot.atmosphereState.Add(new RpgMapStringKeyEntry
                        {
                            key = k,
                            value = exported[k] ?? string.Empty
                        });
                    }
                }
            }

            snapshot.checksum = ComputeChecksum(snapshot);
            return snapshot;
        }

        public static string Serialize(RpgMapSaveSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            snapshot.checksum = ComputeChecksum(snapshot);
            return JsonUtility.ToJson(snapshot, false);
        }

        public static bool TryDeserialize(
            string json,
            out RpgMapSaveSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Save JSON is empty.";
                return false;
            }

            RpgMapSaveSnapshot parsed;
            try
            {
                parsed = JsonUtility.FromJson<RpgMapSaveSnapshot>(json);
            }
            catch (Exception ex)
            {
                error = "Malformed save JSON: " + ex.Message;
                return false;
            }

            if (parsed == null)
            {
                error = "Save JSON deserialized to null.";
                return false;
            }

            if (parsed.schemaVersion != RpgMapSaveSnapshot.CurrentSchemaVersion)
            {
                error = "Unsupported schemaVersion: " + parsed.schemaVersion;
                return false;
            }

            if (!Enum.IsDefined(typeof(RpgWorldMapId), parsed.activeMapId))
            {
                error = "Invalid activeMapId: " + parsed.activeMapId;
                return false;
            }

            if (!IsFinite(parsed.playerTileX) || !IsFinite(parsed.playerTileY))
            {
                error = "Non-finite player coordinates.";
                return false;
            }

            string expectedChecksum = ComputeChecksum(parsed);
            if (!string.Equals(parsed.checksum, expectedChecksum, StringComparison.Ordinal))
            {
                error = "Save checksum mismatch (data corrupted or tampered).";
                return false;
            }

            // Canonical captures contain at most one entry per key in each
            // store. Reject ambiguous payloads instead of silently restoring
            // the last duplicate value, even when the checksum is valid.
            var seenInts = new HashSet<string>(StringComparer.Ordinal);
            if (parsed.worldIntFlags != null)
            {
                foreach (RpgMapIntKeyEntry entry in parsed.worldIntFlags)
                {
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(entry.key) &&
                        !seenInts.Add(entry.key))
                    {
                        error = "Duplicate world integer key: " + entry.key;
                        return false;
                    }
                }
            }

            var seenAtmosphere = new HashSet<string>(StringComparer.Ordinal);
            if (parsed.atmosphereState != null)
            {
                foreach (RpgMapStringKeyEntry entry in parsed.atmosphereState)
                {
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(entry.key) &&
                        !seenAtmosphere.Add(entry.key))
                    {
                        error = "Duplicate atmosphere key: " + entry.key;
                        return false;
                    }
                }
            }

            snapshot = parsed;
            return true;
        }

        public static void ApplyToStore(
            RpgMapSaveSnapshot snapshot,
            Action<string, int> setInt,
            RpgMapWeatherAndTimeOfDayService atmosphere = null)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (setInt != null && snapshot.worldIntFlags != null)
            {
                for (int i = 0; i < snapshot.worldIntFlags.Count; i++)
                {
                    RpgMapIntKeyEntry entry = snapshot.worldIntFlags[i];
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(entry.key))
                    {
                        setInt(entry.key, entry.value);
                    }
                }
            }

            if (atmosphere != null && snapshot.atmosphereState != null)
            {
                var dict = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < snapshot.atmosphereState.Count; i++)
                {
                    RpgMapStringKeyEntry entry = snapshot.atmosphereState[i];
                    if (RpgMapEnrichedContentAuditor.IsSafeWorldKey(entry.key))
                    {
                        dict[entry.key] = entry.value ?? string.Empty;
                    }
                }

                atmosphere.ImportPersistenceState(dict);
            }
        }

        public static string ComputeChecksum(RpgMapSaveSnapshot snapshot)
        {
            var sb = new StringBuilder(512);
            sb.Append(snapshot.schemaVersion).Append('|')
              .Append(snapshot.activeMapId).Append('|')
              .Append(snapshot.playerTileX.ToString("F2", CultureInfo.InvariantCulture)).Append('|')
              .Append(snapshot.playerTileY.ToString("F2", CultureInfo.InvariantCulture)).Append('|');

            if (snapshot.worldIntFlags != null)
            {
                for (int i = 0; i < snapshot.worldIntFlags.Count; i++)
                {
                    sb.Append(snapshot.worldIntFlags[i].key).Append('=')
                      .Append(snapshot.worldIntFlags[i].value).Append(';');
                }
            }

            sb.Append('|');
            if (snapshot.atmosphereState != null)
            {
                for (int i = 0; i < snapshot.atmosphereState.Count; i++)
                {
                    sb.Append(snapshot.atmosphereState[i].key).Append('=')
                      .Append(snapshot.atmosphereState[i].value).Append(';');
                }
            }

            // Deterministic 64-bit FNV-1a hex digest.
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            string payload = sb.ToString();
            for (int i = 0; i < payload.Length; i++)
            {
                hash ^= payload[i];
                hash *= prime;
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
