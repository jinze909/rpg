using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgMapDistrictDef
    {
        public RpgMapDistrictDef(
            string id,
            RpgWorldMapId mapId,
            string displayNameZh,
            RectInt boundsTiles)
        {
            Id = id;
            MapId = mapId;
            DisplayNameZh = displayNameZh;
            BoundsTiles = boundsTiles;
        }

        public string Id { get; }
        public RpgWorldMapId MapId { get; }
        public string DisplayNameZh { get; }
        public RectInt BoundsTiles { get; }
        public bool ContainsTile(Vector2Int tile) => BoundsTiles.Contains(tile);
    }

    public readonly struct RpgMapCartographyMilestone
    {
        public RpgMapCartographyMilestone(
            RpgWorldMapId mapId,
            int thresholdPercent,
            int saltSilverReward,
            string titleZh)
        {
            MapId = mapId;
            ThresholdPercent = thresholdPercent;
            SaltSilverReward = saltSilverReward;
            TitleZh = titleZh;
        }

        public RpgWorldMapId MapId { get; }
        public int ThresholdPercent { get; }
        public int SaltSilverReward { get; }
        public string TitleZh { get; }
        public string MakinomKey =>
            "rpg.world.cartography." + MapId.ToString().ToLowerInvariant() + ".tier" + ThresholdPercent;
    }

    public readonly struct RpgMapCartographyProgressPreview
    {
        public RpgMapCartographyProgressPreview(
            RpgWorldMapId mapId,
            int completionPercent,
            int claimedCount,
            int totalMilestones,
            int claimableCount,
            int claimableSaltSilver,
            int remainingSaltSilver,
            bool hasNextThreshold,
            int nextThresholdPercent,
            string summaryZh)
        {
            MapId = mapId;
            CompletionPercent = completionPercent;
            ClaimedCount = claimedCount;
            TotalMilestones = totalMilestones;
            ClaimableCount = claimableCount;
            ClaimableSaltSilver = claimableSaltSilver;
            RemainingSaltSilver = remainingSaltSilver;
            HasNextThreshold = hasNextThreshold;
            NextThresholdPercent = nextThresholdPercent;
            SummaryZh = summaryZh ?? string.Empty;
        }

        public RpgWorldMapId MapId { get; }
        public int CompletionPercent { get; }
        public int ClaimedCount { get; }
        public int TotalMilestones { get; }
        public int ClaimableCount { get; }
        public int ClaimableSaltSilver { get; }
        public int RemainingSaltSilver { get; }
        public bool HasNextThreshold { get; }
        public int NextThresholdPercent { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapCompletionSummary
    {
        public RpgMapCompletionSummary(
            RpgWorldMapId mapId,
            int visitedChunks,
            int totalChunks,
            int discoveredMarkers,
            int totalMarkers,
            int lootedCaches,
            int totalCaches,
            int unlockedShortcuts,
            int totalShortcuts,
            int inspectedStorySpots,
            int totalStorySpots)
        {
            MapId = mapId;
            VisitedChunks = visitedChunks;
            TotalChunks = totalChunks;
            DiscoveredMarkers = discoveredMarkers;
            TotalMarkers = totalMarkers;
            LootedCaches = lootedCaches;
            TotalCaches = totalCaches;
            UnlockedShortcuts = unlockedShortcuts;
            TotalShortcuts = totalShortcuts;
            InspectedStorySpots = inspectedStorySpots;
            TotalStorySpots = totalStorySpots;
        }

        public RpgWorldMapId MapId { get; }
        public int VisitedChunks { get; }
        public int TotalChunks { get; }
        public int DiscoveredMarkers { get; }
        public int TotalMarkers { get; }
        public int LootedCaches { get; }
        public int TotalCaches { get; }
        public int UnlockedShortcuts { get; }
        public int TotalShortcuts { get; }
        public int InspectedStorySpots { get; }
        public int TotalStorySpots { get; }

        public float ChunkCoverageRatio => TotalChunks > 0 ? Mathf.Clamp01((float)VisitedChunks / TotalChunks) : 0f;

        public float PoiCompletionRatio
        {
            get
            {
                int total = TotalMarkers + TotalCaches + TotalShortcuts + TotalStorySpots;
                if (total <= 0)
                {
                    return 0f;
                }

                int completed = DiscoveredMarkers + LootedCaches + UnlockedShortcuts + InspectedStorySpots;
                return Mathf.Clamp01((float)completed / total);
            }
        }

        public int OverallCompletionPercent
        {
            get
            {
                float poi = PoiCompletionRatio;
                float coverage = ChunkCoverageRatio;
                int rounded = Mathf.Clamp(
                    Mathf.RoundToInt(((poi * 0.75f) + (coverage * 0.25f)) * 100f), 0, 100);

                // The final cartography milestone means the whole region was
                // explored, not merely that the weighted score rounds to 100.
                return rounded == 100 && (poi < 1f || coverage < 1f) ? 99 : rounded;
            }
        }
    }

    /// <summary>
    /// Canonical 15-district partition and cartography milestone catalog across all
    /// four world-map maps (exact non-overlapping full-area tiling).
    /// </summary>
    public static class RpgMapDistrictCatalog
    {
        private static readonly RpgMapDistrictDef[] EchoWellDistricts =
        {
            new RpgMapDistrictDef("sw_dist_nw", RpgWorldMapId.EchoWell, "北廊听音带", new RectInt(0, 672, 1120, 672)),
            new RpgMapDistrictDef("sw_dist_ne", RpgWorldMapId.EchoWell, "东室铜铃区", new RectInt(1120, 672, 1024, 672)),
            new RpgMapDistrictDef("sw_dist_sw", RpgWorldMapId.EchoWell, "西侧铁闸暗廊", new RectInt(0, 0, 1120, 672)),
            new RpgMapDistrictDef("sw_dist_se", RpgWorldMapId.EchoWell, "主井厅与撤离井", new RectInt(1120, 0, 1024, 672))
        };

        private static readonly RpgMapDistrictDef[] RedSaltHarborDistricts =
        {
            new RpgMapDistrictDef("rsh_dist_sw", RpgWorldMapId.RedSaltHarbor, "外港泊位与税关", new RectInt(0, 0, 1568, 960)),
            new RpgMapDistrictDef("rsh_dist_se", RpgWorldMapId.RedSaltHarbor, "干船坞与防波堤", new RectInt(1568, 0, 1568, 960)),
            new RpgMapDistrictDef("rsh_dist_nw", RpgWorldMapId.RedSaltHarbor, "西货场与北口矿道", new RectInt(0, 960, 1568, 928)),
            new RpgMapDistrictDef("rsh_dist_ne", RpgWorldMapId.RedSaltHarbor, "赤盐市集与伤病棚", new RectInt(1568, 960, 1568, 928))
        };

        private static readonly RpgMapDistrictDef[] WhitewaterDistricts =
        {
            new RpgMapDistrictDef("ww_dist_west", RpgWorldMapId.WhitewaterCrossing, "西岸营地与旧渡口", new RectInt(0, 0, 576, 992)),
            new RpgMapDistrictDef("ww_dist_pontoon", RpgWorldMapId.WhitewaterCrossing, "江心浮桥战线", new RectInt(576, 0, 640, 992)),
            new RpgMapDistrictDef("ww_dist_east", RpgWorldMapId.WhitewaterCrossing, "东岸哨塔与撤离山口", new RectInt(1216, 0, 576, 992))
        };

        private static readonly RpgMapDistrictDef[] MineCampDistricts =
        {
            new RpgMapDistrictDef("mc_dist_sw", RpgWorldMapId.MineCamp, "南门检疫与外围哨楼", new RectInt(0, 0, 1120, 704)),
            new RpgMapDistrictDef("mc_dist_se", RpgWorldMapId.MineCamp, "盐煤堆场与物资账房", new RectInt(1120, 0, 1024, 704)),
            new RpgMapDistrictDef("mc_dist_nw", RpgWorldMapId.MineCamp, "矿工宿舍与提升机区", new RectInt(0, 704, 1120, 736)),
            new RpgMapDistrictDef("mc_dist_ne", RpgWorldMapId.MineCamp, "地下主泵房与水压廊", new RectInt(1120, 704, 1024, 736))
        };

        public static IReadOnlyList<RpgMapDistrictDef> GetDistricts(RpgWorldMapId mapId)
        {
            switch (mapId)
            {
                case RpgWorldMapId.EchoWell: return EchoWellDistricts;
                case RpgWorldMapId.RedSaltHarbor: return RedSaltHarborDistricts;
                case RpgWorldMapId.WhitewaterCrossing: return WhitewaterDistricts;
                case RpgWorldMapId.MineCamp: return MineCampDistricts;
                default: throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "Unknown map id.");
            }
        }

        public static bool TryResolveDistrictAtTile(RpgWorldMapId mapId, Vector2Int tile, out RpgMapDistrictDef district)
        {
            IReadOnlyList<RpgMapDistrictDef> list = GetDistricts(mapId);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].ContainsTile(tile))
                {
                    district = list[i];
                    return true;
                }
            }

            district = default;
            return false;
        }

        public static RpgMapCartographyMilestone[] GetMilestones(RpgWorldMapId mapId)
        {
            return new[]
            {
                new RpgMapCartographyMilestone(mapId, 25, 45, "初绘堪舆（探索度 25%）"),
                new RpgMapCartographyMilestone(mapId, 50, 90, "半境通明（探索度 50%）"),
                new RpgMapCartographyMilestone(mapId, 100, 180, "全图踏遍（探索度 100%）")
            };
        }
    }

    /// <summary>
    /// Tracks chunk-level fog-of-war cartography, active district transitions,
    /// cross-system POI completion, per-district fog coverage, read-only cartography
    /// milestone previews, and idempotent regional cartography rewards.
    /// </summary>
    public sealed class RpgMapDistrictProgressTracker
    {
        // SummaryZh is the preview's Chinese record; read zh-Hans whatever the language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private readonly RpgWorldMapId _mapId;
        private readonly int _chunksWide;
        private readonly int _chunksHigh;
        private readonly int _mapWidth;
        private readonly int _mapHeight;
        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly Action<RpgMapCartographyMilestone> _onMilestoneClaimed;
        // Thirty bits per existing integer save fact: compact, non-negative
        // and compatible with the current world snapshot schema.
        private const int FogBitsPerBlock = 30;
        private readonly HashSet<int> _visitedChunkIndices = new HashSet<int>();
        private readonly bool _hasFogStore;
        private readonly int[] _fogMasks;
        private readonly string[] _fogKeys;
        private readonly RpgMapCartographyMilestone[] _milestones;
        private string _currentDistrictId = string.Empty;
        // Same-thread callbacks may enter another tracker sharing this save.
        // Reserve across instances just as expedition milestone claims do.
        [ThreadStatic] private static bool _claimInProgress;
        private bool _recordInProgress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _claimInProgress = false;
        }

        public RpgWorldMapId MapId => _mapId;
        public int TotalChunks => _chunksWide * _chunksHigh;
        public int VisitedChunkCount => _visitedChunkIndices.Count;
        public string CurrentDistrictId => _currentDistrictId;

        public RpgMapDistrictProgressTracker(
            RpgExpandedMapSpec spec,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<RpgMapCartographyMilestone> onMilestoneClaimed = null)
        {
            _mapId = spec.MapId;
            _mapWidth = spec.ExpandedWidth;
            _mapHeight = spec.ExpandedHeight;
            _chunksWide = Math.Max(1, spec.ExpandedWidth / RpgLargeMapChunkRenderer.ChunkSizeTiles);
            _chunksHigh = Math.Max(1, spec.ExpandedHeight / RpgLargeMapChunkRenderer.ChunkSizeTiles);
            _hasFogStore = getInt != null || setInt != null;
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt ?? ((_, __) => { });
            _onMilestoneClaimed = onMilestoneClaimed;
            _milestones = RpgMapDistrictCatalog.GetMilestones(_mapId);
            int blockCount = (TotalChunks + FogBitsPerBlock - 1) / FogBitsPerBlock;
            _fogMasks = new int[blockCount];
            _fogKeys = new string[blockCount];
            for (int block = 0; block < blockCount; block++)
            {
                _fogKeys[block] = "rpg.world.cartography.fog." +
                    _mapId.ToString().ToLowerInvariant() + ".block." +
                    block.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            ReloadVisitedChunks();
        }

        // A same-map save import retains the tracker instance, so it must
        // replace its cached coverage rather than union it with the old save.
        internal void ReloadVisitedChunks()
        {
            _visitedChunkIndices.Clear();
            _currentDistrictId = string.Empty;
            for (int block = 0; block < _fogMasks.Length; block++)
            {
                ApplyFogMask(block, _getInt(_fogKeys[block]));
            }
        }

        private void ApplyFogMask(int block, int rawMask)
        {
            int start = block * FogBitsPerBlock;
            int count = Math.Min(FogBitsPerBlock, TotalChunks - start);
            int mask = Math.Max(0, rawMask) & ((1 << count) - 1);
            _fogMasks[block] = mask;
            for (int bit = 0; bit < count; bit++)
            {
                if ((mask & (1 << bit)) != 0)
                    _visitedChunkIndices.Add(start + bit);
                else
                    _visitedChunkIndices.Remove(start + bit);
            }
        }

        public bool RecordPlayerTile(Vector2 playerTile, int revealRadiusChunks, out RpgMapDistrictDef enteredDistrict)
        {
            enteredDistrict = default;
            // A persistence delegate can synchronously reenter this tracker before
            // the outer block mask is confirmed. Reject nested reveals rather
            // than overwrite the nested bit or publish a stale district transition.
            if (_recordInProgress)
                return false;

            _recordInProgress = true;
            try
            {
                return RecordPlayerTileCore(playerTile, revealRadiusChunks, out enteredDistrict);
            }
            finally
            {
                _recordInProgress = false;
            }
        }

        private bool RecordPlayerTileCore(Vector2 playerTile, int revealRadiusChunks, out RpgMapDistrictDef enteredDistrict)
        {
            enteredDistrict = default;
            if (float.IsNaN(playerTile.x) || float.IsInfinity(playerTile.x) ||
                float.IsNaN(playerTile.y) || float.IsInfinity(playerTile.y) ||
                playerTile.x < 0f || playerTile.x >= _mapWidth ||
                playerTile.y < 0f || playerTile.y >= _mapHeight)
            {
                return false;
            }

            var tile = new Vector2Int(Mathf.FloorToInt(playerTile.x), Mathf.FloorToInt(playerTile.y));
            int centerCx = Mathf.Clamp(tile.x / RpgLargeMapChunkRenderer.ChunkSizeTiles, 0, _chunksWide - 1);
            int centerCy = Mathf.Clamp(tile.y / RpgLargeMapChunkRenderer.ChunkSizeTiles, 0, _chunksHigh - 1);
            // Bound work to the map, even for a malformed oversized reveal radius.
            int radius = Mathf.Clamp(revealRadiusChunks, 0, Math.Max(_chunksWide, _chunksHigh));
            int minCy = Math.Max(0, centerCy - radius);
            int maxCy = Math.Min(_chunksHigh - 1, centerCy + radius);
            int minCx = Math.Max(0, centerCx - radius);
            int maxCx = Math.Min(_chunksWide - 1, centerCx + radius);

            for (int cy = minCy; cy <= maxCy; cy++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    int index = (cy * _chunksWide) + cx;
                    if (!_visitedChunkIndices.Contains(index))
                    {
                        int block = index / FogBitsPerBlock;
                        int proposedMask = _fogMasks[block] | (1 << (index % FogBitsPerBlock));
                        if (!_hasFogStore)
                        {
                            // Keep standalone, session-only cartography previews working.
                            _fogMasks[block] = proposedMask;
                            _visitedChunkIndices.Add(index);
                            continue;
                        }

                        // A different tracker may have revealed another chunk in
                        // this block since our last read. Merge into the current
                        // persisted mask rather than overwriting its discoveries.
                        ApplyFogMask(block, _getInt(_fogKeys[block]));
                        if (_visitedChunkIndices.Contains(index))
                            continue;

                        proposedMask = _fogMasks[block] | (1 << (index % FogBitsPerBlock));
                        _setInt(_fogKeys[block], proposedMask);
                        // Reconcile the whole block with persisted truth, including
                        // rejected or partial writes. Unconfirmed chunks remain retryable.
                        ApplyFogMask(block, _getInt(_fogKeys[block]));
                    }
                }
            }

            if (RpgMapDistrictCatalog.TryResolveDistrictAtTile(_mapId, tile, out RpgMapDistrictDef resolved))
            {
                bool changed = !string.Equals(_currentDistrictId, resolved.Id, StringComparison.Ordinal);
                _currentDistrictId = resolved.Id;
                enteredDistrict = resolved;
                return changed;
            }

            return false;
        }

        public bool IsChunkVisited(int chunkX, int chunkY)
        {
            if (chunkX < 0 || chunkX >= _chunksWide || chunkY < 0 || chunkY >= _chunksHigh)
            {
                return false;
            }

            return _visitedChunkIndices.Contains((chunkY * _chunksWide) + chunkX);
        }

        /// <summary>
        /// Computes the fraction [0, 1] of map chunks within the specified district
        /// that have been revealed in fog-of-war.
        /// </summary>
        public float ComputeDistrictChunkCoverageRatio(string districtId)
        {
            if (string.IsNullOrEmpty(districtId))
            {
                return 0f;
            }

            IReadOnlyList<RpgMapDistrictDef> districts = RpgMapDistrictCatalog.GetDistricts(_mapId);
            RpgMapDistrictDef target = default;
            bool found = false;
            for (int i = 0; i < districts.Count; i++)
            {
                if (string.Equals(districts[i].Id, districtId, StringComparison.Ordinal))
                {
                    target = districts[i];
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return 0f;
            }

            int chunkSize = Math.Max(1, RpgLargeMapChunkRenderer.ChunkSizeTiles);
            int minCx = Mathf.Clamp(target.BoundsTiles.xMin / chunkSize, 0, _chunksWide - 1);
            int maxCx = Mathf.Clamp((target.BoundsTiles.xMax - 1) / chunkSize, 0, _chunksWide - 1);
            int minCy = Mathf.Clamp(target.BoundsTiles.yMin / chunkSize, 0, _chunksHigh - 1);
            int maxCy = Mathf.Clamp((target.BoundsTiles.yMax - 1) / chunkSize, 0, _chunksHigh - 1);

            int total = 0;
            int visited = 0;
            for (int cy = minCy; cy <= maxCy; cy++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    total++;
                    if (_visitedChunkIndices.Contains((cy * _chunksWide) + cx))
                    {
                        visited++;
                    }
                }
            }

            return total > 0 ? Mathf.Clamp01((float)visited / total) : 0f;
        }

        /// <summary>
        /// Builds a read-only preview of cartography milestone progress and claimable
        /// Salt-Silver for the given completion percent without mutating claim flags.
        /// </summary>
        public RpgMapCartographyProgressPreview BuildCartographyPreview(int completionPercent)
        {
            int clamped = Mathf.Clamp(completionPercent, 0, 100);
            int claimedCount = 0;
            int claimableCount = 0;
            int claimableSilver = 0;
            int remainingSilver = 0;
            bool hasNext = false;
            int nextThreshold = 0;

            for (int i = 0; i < _milestones.Length; i++)
            {
                RpgMapCartographyMilestone m = _milestones[i];
                if (_getInt(m.MakinomKey) == 1)
                {
                    claimedCount++;
                    continue;
                }

                remainingSilver += m.SaltSilverReward;
                if (clamped >= m.ThresholdPercent)
                {
                    claimableCount++;
                    claimableSilver += m.SaltSilverReward;
                }
                else if (!hasNext)
                {
                    hasNext = true;
                    nextThreshold = m.ThresholdPercent;
                }
            }

            string summaryZh;
            if (claimedCount >= _milestones.Length)
            {
                summaryZh = string.Format(CopyZh("map.district.milestones.summary_done"), claimedCount, _milestones.Length);
            }
            else if (claimableCount > 0)
            {
                summaryZh = string.Format(CopyZh("map.district.milestones.summary_claimable"), claimedCount,
                    _milestones.Length, claimableCount, claimableSilver, remainingSilver);
            }
            else
            {
                summaryZh = string.Format(CopyZh("map.district.milestones.summary_next"), claimedCount,
                    _milestones.Length, nextThreshold, clamped, remainingSilver);
            }

            return new RpgMapCartographyProgressPreview(
                _mapId,
                clamped,
                claimedCount,
                _milestones.Length,
                claimableCount,
                claimableSilver,
                remainingSilver,
                hasNext,
                nextThreshold,
                summaryZh);
        }

        public RpgMapCompletionSummary ComputeCompletionSummary(
            RpgMapLayout layout,
            RpgMapExplorationTracker explorationTracker,
            RpgMapCachesAndShortcutsController cachesAndShortcuts)
        {
            // Completion is scoped to this district tracker's region. A retired
            // layout or exploration tracker must not contribute another region's facts
            // or shrink the denominator while the current map is being mounted.
            IReadOnlyList<RpgMapLandmarkMarker> markers = layout != null && layout.MapId == _mapId
                ? layout.Markers
                : RpgWorldLandmarkCatalog.GetMarkers(_mapId);
            int totalMarkers = markers.Count;
            int discoveredMarkers = 0;
            if (explorationTracker != null && explorationTracker.MapId == _mapId)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    if (explorationTracker.IsMarkerDiscovered(markers[i].Id))
                    {
                        discoveredMarkers++;
                    }
                }
            }

            IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(_mapId);
            IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(_mapId);
            int lootedCaches = 0;
            int unlockedShortcuts = 0;
            if (cachesAndShortcuts != null)
            {
                // Query the local catalog IDs, not the controller's aggregate counts:
                // a controller from another region has no matching IDs.
                for (int i = 0; i < caches.Count; i++)
                    if (cachesAndShortcuts.IsCacheLooted(caches[i].Id))
                        lootedCaches++;
                for (int i = 0; i < shortcuts.Count; i++)
                    if (cachesAndShortcuts.IsShortcutUnlocked(shortcuts[i].Id))
                        unlockedShortcuts++;
            }

            IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(_mapId);
            int inspectedSpots = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                if (_getInt(spots[i].MakinomKey) == 1)
                {
                    inspectedSpots++;
                }
            }

            return new RpgMapCompletionSummary(
                _mapId,
                _visitedChunkIndices.Count,
                TotalChunks,
                discoveredMarkers,
                totalMarkers,
                lootedCaches,
                caches.Count,
                unlockedShortcuts,
                shortcuts.Count,
                inspectedSpots,
                spots.Count);
        }

        public List<RpgMapCartographyMilestone> ClaimEligibleMilestones(int completionPercent)
        {
            var claimed = new List<RpgMapCartographyMilestone>();
            // Persistence and reward callbacks can synchronously reenter this
            // tracker or another tracker sharing the save. Reserve before either callback.
            if (_claimInProgress)
                return claimed;

            _claimInProgress = true;
            try
            {
                for (int i = 0; i < _milestones.Length; i++)
                {
                    RpgMapCartographyMilestone m = _milestones[i];
                    if (completionPercent < m.ThresholdPercent)
                    {
                        continue;
                    }

                    if (_getInt(m.MakinomKey) == 1)
                    {
                        continue;
                    }

                    _setInt(m.MakinomKey, 1);
                    // A rejected or read-only write must not pay a repeatable reward.
                    if (_getInt(m.MakinomKey) != 1)
                    {
                        continue;
                    }

                    _onMilestoneClaimed?.Invoke(m);
                    claimed.Add(m);
                }

                return claimed;
            }
            finally
            {
                _claimInProgress = false;
            }
        }
    }
}
