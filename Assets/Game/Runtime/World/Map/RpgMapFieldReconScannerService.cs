using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapReconPingKind : byte
    {
        HiddenCache = 1,
        LockedShortcut = 2,
        UnheardRumorNpc = 3,
        UninspectedStorySpot = 4,
        AmbientEventZone = 5
    }

    public readonly struct RpgMapReconPing
    {
        public RpgMapReconPing(
            RpgMapReconPingKind kind,
            string entityId,
            string titleZh,
            Vector2Int tile,
            float distanceTiles,
            string directionZh,
            string formattedPingZh,
            string titleEn = null)
        {
            Kind = kind;
            EntityId = entityId ?? string.Empty;
            TitleZh = titleZh ?? string.Empty;
            TitleEn = titleEn ?? string.Empty;
            Tile = tile;
            DistanceTiles = distanceTiles;
            DirectionZh = directionZh ?? string.Empty;
            FormattedPingZh = formattedPingZh ?? string.Empty;
        }

        public RpgMapReconPingKind Kind { get; }
        public string EntityId { get; }
        public string TitleZh { get; }
        public string TitleEn { get; }
        public Vector2Int Tile { get; }
        public float DistanceTiles { get; }
        public string DirectionZh { get; }
        public string FormattedPingZh { get; }
    }

    /// <summary>
    /// Field Recon Pulse / Tactical Scanner for world-map RPG maps. Scans within a
    /// weather-modulated radius around the player and returns distance-sorted,
    /// 8-direction Chinese compass pings for unlooted caches, locked shortcuts,
    /// unheard rumor NPCs, uninspected story spots, and nearby ambient zones,
    /// with optional kind filtering and cooldown-free nearest-by-kind lookup.
    /// </summary>
    public sealed class RpgMapFieldReconScannerService
    {
        public const float DefaultBaseScanRadiusTiles = 420f;
        public const float DefaultCooldownSeconds = 4f;

        private readonly Func<string, int> _getInt;
        private readonly float _cooldownSeconds;
        private float _lastScanTimeSeconds = float.NegativeInfinity;
        private bool _pulseInProgress;

        public float CooldownSeconds => _cooldownSeconds;

        public RpgMapFieldReconScannerService(
            Func<string, int> getInt = null,
            float cooldownSeconds = DefaultCooldownSeconds)
        {
            _getInt = getInt ?? (_ => 0);
            _cooldownSeconds = (!float.IsNaN(cooldownSeconds) && !float.IsInfinity(cooldownSeconds) && cooldownSeconds >= 0f)
                ? cooldownSeconds
                : DefaultCooldownSeconds;
        }

        // A zero-length cooldown still requires a non-regressing scan clock.
        public bool IsValidPulseClock(float nowSeconds) =>
            IsFinite(nowSeconds) && nowSeconds >= 0f && nowSeconds >= _lastScanTimeSeconds;

        public float GetRemainingCooldown(float nowSeconds)
        {
            if (!IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                return _cooldownSeconds;
            }

            if (float.IsNegativeInfinity(_lastScanTimeSeconds))
            {
                return 0f;
            }

            float elapsed = nowSeconds - _lastScanTimeSeconds;
            if (elapsed < 0f)
            {
                // A stale timestamp cannot make a previously used pulse ready.
                return _cooldownSeconds;
            }

            return Mathf.Max(0f, _cooldownSeconds - elapsed);
        }

        public bool TryPulseScan(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float nowSeconds,
            out List<RpgMapReconPing> pings,
            out string summaryBannerZh,
            float baseRadiusTiles = DefaultBaseScanRadiusTiles,
            float visibilityMultiplier = 1f,
            int maxResults = 8,
            RpgMapReconPingKind? filterKind = null)
        {
            pings = new List<RpgMapReconPing>();
            summaryBannerZh = string.Empty;

            if (!IsFinite(playerTile) || !IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.invalid_input", RpgUiLocalization.Chinese);
                return false;
            }

            // Invalid map requests must not consume a valid session's pulse cooldown.
            if (!TryGetPlayableMapSpec(mapId, out RpgExpandedMapSpec spec))
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.invalid_map", RpgUiLocalization.Chinese);
                return false;
            }

            // Invalid positions and categories are not real scans and must
            // never start or reset a valid player's pulse cooldown.
            if (!IsInsideMap(playerTile, spec))
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.out_of_bounds", RpgUiLocalization.Chinese);
                return false;
            }

            if (filterKind.HasValue && !Enum.IsDefined(typeof(RpgMapReconPingKind), filterKind.Value))
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.invalid_filter", RpgUiLocalization.Chinese);
                return false;
            }

            // Reject clock regression even when cooldown is configured to zero.
            // Keep the previous successful scan timestamp as the authority.
            if (!IsValidPulseClock(nowSeconds))
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.invalid_clock", RpgUiLocalization.Chinese);
                return false;
            }

            float remaining = GetRemainingCooldown(nowSeconds);
            // Any positive remaining time is still an active cooldown.
            if (remaining > 0f)
            {
                summaryBannerZh = string.Format(RpgUiLocalization.Get("map.recon.banner.cooldown", RpgUiLocalization.Chinese), Mathf.CeilToInt(remaining));
                return false;
            }

            // A progress reader can synchronously invoke this service again.
            // Reserve the pulse without spending cooldown until results exist.
            if (_pulseInProgress)
            {
                summaryBannerZh = RpgUiLocalization.Get("map.recon.banner.in_progress", RpgUiLocalization.Chinese);
                return false;
            }

            _pulseInProgress = true;
            try
            {
                float safeRadius = (IsFinite(baseRadiusTiles) && baseRadiusTiles > 0f)
                    ? baseRadiusTiles
                    : DefaultBaseScanRadiusTiles;
                float safeVis = (IsFinite(visibilityMultiplier) && visibilityMultiplier > 0.1f)
                    ? Mathf.Clamp(visibilityMultiplier, 0.35f, 1.50f)
                    : 1f;
                // A scan cannot reach beyond the diagonal of its playable region.
                // Multiply in double precision before clamping so even finite
                // float inputs cannot overflow the displayed radius.
                double maxUsefulRadius = Math.Sqrt(
                    (double)spec.ExpandedWidth * spec.ExpandedWidth +
                    (double)spec.ExpandedHeight * spec.ExpandedHeight);
                float effectiveRadius = (float)Math.Min((double)safeRadius * safeVis, maxUsefulRadius);
                int cap = Math.Max(1, maxResults);

                CollectByFilter(mapId, playerTile, effectiveRadius, filterKind, pings);

                pings.Sort((a, b) =>
                {
                    int cmp = a.DistanceTiles.CompareTo(b.DistanceTiles);
                    return cmp != 0 ? cmp : string.Compare(a.EntityId, b.EntityId, StringComparison.Ordinal);
                });

                if (pings.Count > cap)
                {
                    pings.RemoveRange(cap, pings.Count - cap);
                }

                if (pings.Count == 0)
                {
                    summaryBannerZh = string.Format(RpgUiLocalization.Get("map.recon.banner.none_in_radius", RpgUiLocalization.Chinese), Mathf.RoundToInt(effectiveRadius));
                }
                else
                {
                    summaryBannerZh = string.Format(RpgUiLocalization.Get("map.recon.banner.found", RpgUiLocalization.Chinese), pings.Count, pings[0].FormattedPingZh);
                }

                _lastScanTimeSeconds = nowSeconds;
                return true;
            }
            catch
            {
                // Preserve the previous successful timestamp and discard
                // incomplete results. Keep the existing exception contract.
                pings.Clear();
                summaryBannerZh = string.Empty;
                throw;
            }
            finally
            {
                _pulseInProgress = false;
            }
        }

        public bool TryFindNearestByKind(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            RpgMapReconPingKind kind,
            out RpgMapReconPing nearest,
            float maxRadiusTiles = 2000f)
        {
            nearest = default;
            if (!IsFinite(playerTile) ||
                !TryGetPlayableMapSpec(mapId, out RpgExpandedMapSpec spec) ||
                !IsInsideMap(playerTile, spec) ||
                !Enum.IsDefined(typeof(RpgMapReconPingKind), kind))
            {
                return false;
            }

            float safeRadius = (IsFinite(maxRadiusTiles) && maxRadiusTiles > 0f)
                ? maxRadiusTiles
                : 2000f;
            var candidates = new List<RpgMapReconPing>();
            CollectByFilter(mapId, playerTile, safeRadius, kind, candidates);
            if (candidates.Count == 0)
            {
                return false;
            }

            candidates.Sort((a, b) =>
            {
                int cmp = a.DistanceTiles.CompareTo(b.DistanceTiles);
                return cmp != 0 ? cmp : string.Compare(a.EntityId, b.EntityId, StringComparison.Ordinal);
            });
            nearest = candidates[0];
            return true;
        }

        public static string ResolveDirection8Zh(Vector2 fromTile, Vector2Int toTile)
        {
            float dx = (toTile.x + 0.5f) - fromTile.x;
            float dy = (toTile.y + 0.5f) - fromTile.y;
            if ((dx * dx) + (dy * dy) < 1f)
            {
                return RpgUiLocalization.Get("map.recon.direction.here", RpgUiLocalization.Chinese);
            }

            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (angle < 0f)
            {
                angle += 360f;
            }

            int sector = Mathf.RoundToInt(angle / 45f) % 8;
            switch (sector)
            {
                case 0: return RpgUiLocalization.Get("map.recon.direction.east", RpgUiLocalization.Chinese);
                case 1: return RpgUiLocalization.Get("map.recon.direction.northeast", RpgUiLocalization.Chinese);
                case 2: return RpgUiLocalization.Get("map.recon.direction.north", RpgUiLocalization.Chinese);
                case 3: return RpgUiLocalization.Get("map.recon.direction.northwest", RpgUiLocalization.Chinese);
                case 4: return RpgUiLocalization.Get("map.recon.direction.west", RpgUiLocalization.Chinese);
                case 5: return RpgUiLocalization.Get("map.recon.direction.southwest", RpgUiLocalization.Chinese);
                case 6: return RpgUiLocalization.Get("map.recon.direction.south", RpgUiLocalization.Chinese);
                case 7: return RpgUiLocalization.Get("map.recon.direction.southeast", RpgUiLocalization.Chinese);
                default: return RpgUiLocalization.Get("map.recon.direction.east", RpgUiLocalization.Chinese);
            }
        }

        private void CollectByFilter(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            RpgMapReconPingKind? filterKind,
            List<RpgMapReconPing> output)
        {
            if (!filterKind.HasValue || filterKind.Value == RpgMapReconPingKind.HiddenCache)
            {
                CollectUnlootedCaches(mapId, playerTile, radius, output);
            }

            if (!filterKind.HasValue || filterKind.Value == RpgMapReconPingKind.LockedShortcut)
            {
                CollectLockedShortcuts(mapId, playerTile, radius, output);
            }

            if (!filterKind.HasValue || filterKind.Value == RpgMapReconPingKind.UnheardRumorNpc)
            {
                CollectUnheardRumors(mapId, playerTile, radius, output);
            }

            if (!filterKind.HasValue || filterKind.Value == RpgMapReconPingKind.UninspectedStorySpot)
            {
                CollectUninspectedStorySpots(mapId, playerTile, radius, output);
            }

            if (!filterKind.HasValue || filterKind.Value == RpgMapReconPingKind.AmbientEventZone)
            {
                CollectAmbientZones(mapId, playerTile, radius, output);
            }
        }

        private void CollectUnlootedCaches(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output)
        {
            IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(mapId);
            for (int i = 0; i < caches.Count; i++)
            {
                RpgSupplyCacheDef c = caches[i];
                if (_getInt(c.MakinomKey) == 1)
                {
                    continue;
                }

                TryAppendPing(RpgMapReconPingKind.HiddenCache, RpgUiLocalization.Get("map.recon.tag.hidden_cache", RpgUiLocalization.Chinese),
                    c.Id, c.TitleZh, c.Tile, playerTile, radius, output,
                    titleEn: RpgMapCatalogNames.English(c.Id));
            }
        }

        private void CollectLockedShortcuts(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output)
        {
            IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(mapId);
            for (int i = 0; i < shortcuts.Count; i++)
            {
                RpgWorldShortcutDef sc = shortcuts[i];
                if (_getInt(sc.MakinomKey) == 1)
                {
                    continue;
                }

                TryAppendPing(RpgMapReconPingKind.LockedShortcut, RpgUiLocalization.Get("map.recon.tag.locked_shortcut", RpgUiLocalization.Chinese),
                    sc.Id, sc.TitleZh, sc.TriggerTile, playerTile, radius, output,
                    titleEn: RpgMapCatalogNames.English(sc.Id));
            }
        }

        private void CollectUnheardRumors(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output)
        {
            IReadOnlyList<RpgFieldNpcDef> npcs = RpgMapLivingWorldCatalog.GetFieldNpcs(mapId);
            for (int i = 0; i < npcs.Count; i++)
            {
                RpgFieldNpcDef npc = npcs[i];
                if (_getInt(npc.RumorMakinomKey) == 1)
                {
                    continue;
                }

                TryAppendPing(RpgMapReconPingKind.UnheardRumorNpc, RpgUiLocalization.Get("map.recon.tag.rumor_npc", RpgUiLocalization.Chinese),
                    npc.Id, npc.DisplayNameZh,
                    npc.Tile, playerTile, radius, output, titleEn: npc.DisplayNameEn);
            }
        }

        private void CollectUninspectedStorySpots(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output)
        {
            IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(mapId);
            for (int i = 0; i < spots.Count; i++)
            {
                RpgStorySpotDef spot = spots[i];
                if (_getInt(spot.MakinomKey) == 1)
                {
                    continue;
                }

                TryAppendPing(RpgMapReconPingKind.UninspectedStorySpot, RpgUiLocalization.Get("map.recon.tag.story_spot", RpgUiLocalization.Chinese),
                    spot.Id, spot.TitleZh, spot.Tile, playerTile, radius, output,
                    titleEn: RpgMapCatalogNames.English(spot.Id));
            }
        }

        private void CollectAmbientZones(
            RpgWorldMapId mapId,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output)
        {
            IReadOnlyList<RpgAmbientMicroEventZoneDef> zones = RpgMapLivingWorldCatalog.GetAmbientZones(mapId);
            for (int i = 0; i < zones.Count; i++)
            {
                RpgAmbientMicroEventZoneDef z = zones[i];
                TryAppendPing(RpgMapReconPingKind.AmbientEventZone, RpgUiLocalization.Get("map.recon.tag.ambient_zone", RpgUiLocalization.Chinese),
                    z.Id, z.CaptionZh, z.CenterTile, playerTile, radius, output,
                    titleEn: RpgMapCatalogNames.English(z.Id));
            }
        }

        private static void TryAppendPing(
            RpgMapReconPingKind kind,
            string kindTagZh,
            string id,
            string titleZh,
            Vector2Int tile,
            Vector2 playerTile,
            float radius,
            List<RpgMapReconPing> output,
            string titleEn = null)
        {
            float dist = Vector2.Distance(playerTile, new Vector2(tile.x + 0.5f, tile.y + 0.5f));
            if (dist > radius)
            {
                return;
            }

            string dir = ResolveDirection8Zh(playerTile, tile);
            string formatted = string.Format(RpgUiLocalization.Get("map.recon.ping.line", RpgUiLocalization.Chinese),
                kindTagZh, titleZh, dir, Mathf.CeilToInt(dist));
            output.Add(new RpgMapReconPing(kind, id, titleZh, tile, dist, dir, formatted, titleEn));
        }

        private static bool TryGetPlayableMapSpec(RpgWorldMapId mapId, out RpgExpandedMapSpec spec)
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i].MapId == mapId)
                {
                    spec = specs[i];
                    return true;
                }
            }

            spec = default;
            return false;
        }

        private static bool IsInsideMap(Vector2 tile, RpgExpandedMapSpec spec) =>
            tile.x >= 0f && tile.x < spec.ExpandedWidth &&
            tile.y >= 0f && tile.y < spec.ExpandedHeight;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vector2 v) => IsFinite(v.x) && IsFinite(v.y);
    }
}
