using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Playable 2D exploration runtime for 4x-scale RPG maps (Soundwell 96x60
    /// and Red Salt Harbor 140x84). Provides axis-separated wall-sliding
    /// movement, iron-gate collision gating, district/zone entry events,
    /// proximity interaction trigger lookup, clamped smooth camera follow,
    /// and hitstop/screen-shake game-feel timers.
    /// </summary>
    public sealed class RpgLargeMapExplorerController
    {
        // M10: Profiler marker for the per-frame movement/collision substeps.
        internal static readonly ProfilerMarker StepMovementMarker =
            new ProfilerMarker("Rpg.RpgLargeMapExplorerController.StepMovement");

        private const float MaxStepDistance = 0.35f;
        private const int MaxMovementSubsteps = 128;

        private readonly int width;
        private readonly int height;
        private readonly Func<int, int, bool> isWalkable;
        private readonly IReadOnlyList<RpgMapZone> zones;
        private readonly IReadOnlyList<RpgMapTriggerAnchor> triggers;

        public Vector2 Position { get; private set; }
        public Vector2Int Facing { get; private set; } = Vector2Int.down;
        public Bounds CameraBounds { get; }
        public float MoveSpeedTilesPerSecond { get; }
        public RpgMapZone? CurrentZone { get; private set; }
        public float HitstopRemaining { get; private set; }
        public float ShakeRemaining { get; private set; }
        public float ShakeIntensity { get; private set; }

        public event Action<RpgMapZone> ZoneEntered;

        public static RpgLargeMapExplorerController ForSoundwell(
            SoundwellLargeMapLayout layout, Func<bool> isGateOpen,
            float moveSpeedTilesPerSecond = 6.5f)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (isGateOpen == null) throw new ArgumentNullException(nameof(isGateOpen));

            var triggers = new[]
            {
                new RpgMapTriggerAnchor("soundwell.bell", layout.BronzeBellTile, 2.2f),
                new RpgMapTriggerAnchor("soundwell.wet-cloth", layout.WetClothTile, 2.2f),
                new RpgMapTriggerAnchor("soundwell.gate-lever", layout.GateLeverTile, 2.4f),
                new RpgMapTriggerAnchor("soundwell.extraction", layout.ExtractionTile, 2.5f)
            };

            return new RpgLargeMapExplorerController(
                layout.Width, layout.Height, layout.CameraBounds,
                new Vector2(layout.PlayerSpawn.x + 0.5f, layout.PlayerSpawn.y + 0.5f),
                (x, y) => SoundwellLargeMapLayout.IsWalkable(layout.Tiles[x, y], isGateOpen()),
                layout.Zones, triggers, moveSpeedTilesPerSecond);
        }

        public static RpgLargeMapExplorerController ForRedSaltHarbor(
            RedSaltHarborMapLayout layout, float moveSpeedTilesPerSecond = 7.0f)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));

            return new RpgLargeMapExplorerController(
                layout.Width, layout.Height, layout.CameraBounds,
                new Vector2(layout.PlayerSpawn.x + 0.5f, layout.PlayerSpawn.y + 0.5f),
                (x, y) => RedSaltHarborMapLayout.IsWalkable(layout.Tiles[x, y]),
                layout.Districts, layout.Triggers, moveSpeedTilesPerSecond);
        }

        internal RpgLargeMapExplorerController(int width, int height, Bounds cameraBounds,
            Vector2 startPosition, Func<int, int, bool> isWalkable,
            IReadOnlyList<RpgMapZone> zones, IReadOnlyList<RpgMapTriggerAnchor> triggers,
            float moveSpeedTilesPerSecond)
        {
            this.width = width;
            this.height = height;
            CameraBounds = cameraBounds;
            Position = startPosition;
            this.isWalkable = isWalkable;
            this.zones = zones ?? Array.Empty<RpgMapZone>();
            this.triggers = triggers ?? Array.Empty<RpgMapTriggerAnchor>();
            MoveSpeedTilesPerSecond = IsFinite(moveSpeedTilesPerSecond)
                ? Mathf.Max(0.5f, moveSpeedTilesPerSecond)
                : 6.5f;
            UpdateCurrentZone(raiseEvent: false);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        // Re-entry uses the same collision footprint as ordinary movement.
        // This can restore a witnessed M05 tile, but never teleport through
        // walls, water, outside the current map, or a closed gate.
        public bool TryPlaceAtWalkableTile(Vector2Int tile)
        {
            var destination = new Vector2(tile.x + 0.5f, tile.y + 0.5f);
            if (!IsPositionWalkable(destination))
                return false;
            Position = destination;
            CurrentZone = null;
            UpdateCurrentZone(raiseEvent: false);
            return true;
        }

        public void TriggerHitstop(float seconds)
        {
            if (!IsFinite(seconds) || seconds <= 0f) return;
            if (seconds > HitstopRemaining)
                HitstopRemaining = seconds;
        }

        public void TriggerScreenShake(float intensity, float durationSeconds)
        {
            if (!IsFinite(intensity) || !IsFinite(durationSeconds) ||
                intensity <= 0f || durationSeconds <= 0f)
                return;
            ShakeIntensity = Mathf.Max(ShakeIntensity, intensity);
            ShakeRemaining = Mathf.Max(ShakeRemaining, durationSeconds);
        }

        public bool StepMovement(Vector2 rawInput, float deltaTime) =>
            StepMovement(rawInput, deltaTime, null);

        internal bool StepMovement(Vector2 rawInput, float deltaTime, Action<Vector2> onWalkableStep)
        {
            using (StepMovementMarker.Auto())
                return StepMovementCore(rawInput, deltaTime, onWalkableStep);
        }

        private bool StepMovementCore(Vector2 rawInput, float deltaTime, Action<Vector2> onWalkableStep)
        {
            if (!IsFinite(deltaTime) || deltaTime <= 0f) return false;

            if (HitstopRemaining > 0f)
            {
                HitstopRemaining = Mathf.Max(0f, HitstopRemaining - deltaTime);
                return false;
            }

            if (!IsFinite(rawInput.x) || !IsFinite(rawInput.y))
                return false;

            float strength = rawInput.sqrMagnitude;
            if (!IsFinite(strength) || strength < 0.0001f)
                return false;

            Vector2 dir = strength > 1f ? rawInput.normalized : rawInput;
            Vector2 delta = dir * (MoveSpeedTilesPerSecond * deltaTime);
            float needed = Mathf.Ceil(delta.magnitude / MaxStepDistance);
            // Do not turn a suspended/oversized frame into a teleport or an
            // unbounded callback loop. Real slow frames still substep gates.
            if (!IsFinite(needed) || needed > MaxMovementSubsteps)
                return false;

            if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
                Facing = dir.x >= 0f ? Vector2Int.right : Vector2Int.left;
            else
                Facing = dir.y >= 0f ? Vector2Int.up : Vector2Int.down;

            int steps = Mathf.Max(1, (int)needed);
            Vector2 stepDelta = delta / steps;
            bool moved = false;

            for (int i = 0; i < steps; i++)
            {
                Vector2 candidateX = new Vector2(Position.x + stepDelta.x, Position.y);
                // A zero/blocked axis is not movement. Otherwise a wall hit
                // reports movement via the unchanged orthogonal coordinate,
                // triggering walk animations and beast patrol hearing.
                if (candidateX.x != Position.x && IsPositionWalkable(candidateX))
                {
                    Position = candidateX;
                    onWalkableStep?.Invoke(Position);
                    moved = true;
                }

                Vector2 candidateY = new Vector2(Position.x, Position.y + stepDelta.y);
                if (candidateY.y != Position.y && IsPositionWalkable(candidateY))
                {
                    Position = candidateY;
                    onWalkableStep?.Invoke(Position);
                    moved = true;
                }
            }

            if (moved)
                UpdateCurrentZone(raiseEvent: true);
            return moved;
        }

        public Vector3 ComputeClampedCameraPosition(Vector3 currentCameraPos, float deltaTime,
            float halfViewWidth = RpgWorldMapScale.LogicalScreenTilesX * 0.5f,
            float halfViewHeight = RpgWorldMapScale.LogicalScreenTilesY * 0.5f,
            float smoothSpeed = 8f)
        {
            float safeHalfW = IsFinite(halfViewWidth) && halfViewWidth >= 0f
                ? halfViewWidth
                : RpgWorldMapScale.LogicalScreenTilesX * 0.5f;
            float safeHalfH = IsFinite(halfViewHeight) && halfViewHeight >= 0f
                ? halfViewHeight
                : RpgWorldMapScale.LogicalScreenTilesY * 0.5f;
            float safeSmooth = IsFinite(smoothSpeed) ? smoothSpeed : 8f;

            float minX = CameraBounds.min.x + safeHalfW;
            float maxX = CameraBounds.max.x - safeHalfW;
            float minY = CameraBounds.min.y + safeHalfH;
            float maxY = CameraBounds.max.y - safeHalfH;

            float targetX = minX <= maxX ? Mathf.Clamp(Position.x, minX, maxX) : CameraBounds.center.x;
            float targetY = minY <= maxY ? Mathf.Clamp(Position.y, minY, maxY) : CameraBounds.center.y;

            float startX = IsFinite(currentCameraPos.x) ? currentCameraPos.x : targetX;
            float startY = IsFinite(currentCameraPos.y) ? currentCameraPos.y : targetY;
            float startZ = IsFinite(currentCameraPos.z) ? currentCameraPos.z : -10f;

            bool validStep = IsFinite(deltaTime) && deltaTime > 0f;
            // A paused or non-finite frame must retain the camera's last framing
            // rather than teleporting to the player; the bounds clamp below still applies.
            float t = validStep ? 1f - Mathf.Exp(-Mathf.Max(0.1f, safeSmooth) * deltaTime) : 0f;
            float x = Mathf.Lerp(startX, targetX, t);
            float y = Mathf.Lerp(startY, targetY, t);

            if (ShakeRemaining > 0f && validStep)
            {
                ShakeRemaining = Mathf.Max(0f, ShakeRemaining - deltaTime);
                float wave = Mathf.Sin(ShakeRemaining * 90f) * ShakeIntensity;
                x += wave;
                y += Mathf.Cos(ShakeRemaining * 73f) * ShakeIntensity * 0.6f;
                if (ShakeRemaining <= 0f)
                    ShakeIntensity = 0f;
            }

            if (minX <= maxX) x = Mathf.Clamp(x, minX, maxX);
            if (minY <= maxY) y = Mathf.Clamp(y, minY, maxY);
            return new Vector3(x, y, startZ);
        }

        public bool TryFindNearestTrigger(out RpgMapTriggerAnchor trigger)
        {
            trigger = default;
            float bestDistSq = float.MaxValue;
            bool found = false;

            for (int i = 0; i < triggers.Count; i++)
            {
                RpgMapTriggerAnchor candidate = triggers[i];
                Vector2 center = new Vector2(candidate.Tile.x + 0.5f, candidate.Tile.y + 0.5f);
                float distSq = (center - Position).sqrMagnitude;
                float radiusSq = candidate.RadiusTiles * candidate.RadiusTiles;
                if (distSq <= radiusSq && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    trigger = candidate;
                    found = true;
                }
            }
            return found;
        }

        private bool IsPositionWalkable(Vector2 worldPos)
        {
            const float radius = 0.28f;
            return IsTileWalkable(worldPos.x - radius, worldPos.y - radius) &&
                IsTileWalkable(worldPos.x + radius, worldPos.y - radius) &&
                IsTileWalkable(worldPos.x - radius, worldPos.y + radius) &&
                IsTileWalkable(worldPos.x + radius, worldPos.y + radius);
        }

        private bool IsTileWalkable(float x, float y)
        {
            int tx = Mathf.FloorToInt(x);
            int ty = Mathf.FloorToInt(y);
            if (tx < 0 || tx >= width || ty < 0 || ty >= height)
                return false;
            return isWalkable(tx, ty);
        }

        private void UpdateCurrentZone(bool raiseEvent)
        {
            var tile = new Vector2Int(Mathf.FloorToInt(Position.x), Mathf.FloorToInt(Position.y));
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].Bounds.Contains(tile))
                {
                    if (!CurrentZone.HasValue || CurrentZone.Value.Id != zones[i].Id)
                    {
                        CurrentZone = zones[i];
                        if (raiseEvent)
                            ZoneEntered?.Invoke(zones[i]);
                    }
                    return;
                }
            }

            // Walkable connector corridors sit between named zones. Leaving a
            // room must clear its label; otherwise the HUD falsely shows the
            // previous room until another named zone is reached.
            CurrentZone = null;
        }
    }
}
