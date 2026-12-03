using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampMapLayoutTests
    {
        private static readonly Vector2Int[] CardinalSteps =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        private static HashSet<Vector2Int> FloodFill(M06MineCampMapLayout map)
        {
            var visited = new HashSet<Vector2Int>();
            if (!M06MineCampMapLayout.IsWalkable(map.Tiles[map.PlayerSpawn.x, map.PlayerSpawn.y]))
                return visited;

            var queue = new Queue<Vector2Int>();
            visited.Add(map.PlayerSpawn);
            queue.Enqueue(map.PlayerSpawn);
            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                for (int i = 0; i < CardinalSteps.Length; i++)
                {
                    int nx = cur.x + CardinalSteps[i].x;
                    int ny = cur.y + CardinalSteps[i].y;
                    if (nx < 0 || nx >= map.Width || ny < 0 || ny >= map.Height)
                        continue;
                    var next = new Vector2Int(nx, ny);
                    if (!visited.Contains(next) &&
                        M06MineCampMapLayout.IsWalkable(map.Tiles[nx, ny]))
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            return visited;
        }

        [Test]
        public void MineCampLargeMapMeets4xScaleAndConnectsEveryM06Trigger()
        {
            M06MineCampMapLayout map = M06MineCampMapLayout.Build();

            Assert.That(map.Width, Is.GreaterThanOrEqualTo(M06MineCampMapLayout.MinWidth));
            Assert.That(map.Height, Is.GreaterThanOrEqualTo(M06MineCampMapLayout.MinHeight));
            Assert.That(map.Width / RpgWorldMapScale.LogicalScreenTilesX, Is.GreaterThanOrEqualTo(4.5f));
            Assert.That(map.Height / RpgWorldMapScale.LogicalScreenTilesY, Is.GreaterThanOrEqualTo(5.0f));
            Assert.That(map.Districts.Count, Is.EqualTo(6));
            Assert.That(map.Triggers.Count, Is.EqualTo(6));
            Assert.That(map.PointLights.Count, Is.GreaterThanOrEqualTo(5));

            HashSet<Vector2Int> reachable = FloodFill(map);
            foreach (RpgMapTriggerAnchor trigger in map.Triggers)
            {
                Assert.That(reachable.Contains(trigger.Tile), Is.True,
                    "M06 trigger must be walkable from south gate spawn: " + trigger.Id);
            }

            foreach (RpgMapZone district in map.Districts)
            {
                var center = new Vector2Int(
                    district.Bounds.xMin + district.Bounds.width / 2,
                    district.Bounds.yMin + district.Bounds.height / 2);
                Assert.That(reachable.Contains(center), Is.True,
                    "District center must be reachable from spawn: " + district.Id);
            }

            foreach (RpgLight2DAnchor light in map.PointLights)
            {
                Assert.That(map.CameraBounds.Contains(new Vector3(light.Tile.x, light.Tile.y, 0f)),
                    Is.True, light.Id);
            }
        }

        [Test]
        public void MineCampDistrictsAreDistinctAndCoverAllTriggers()
        {
            M06MineCampMapLayout map = M06MineCampMapLayout.Build();
            var ids = new HashSet<string>();

            foreach (RpgMapZone district in map.Districts)
            {
                Assert.That(ids.Add(district.Id), Is.True, "Duplicate district ID: " + district.Id);
                Assert.That(district.DisplayNameEn, Is.Not.Empty);
                Assert.That(district.DisplayNameZh, Is.Not.Empty);
                Assert.That(district.Bounds.width, Is.GreaterThan(0));
                Assert.That(district.Bounds.height, Is.GreaterThan(0));
            }

            foreach (RpgMapTriggerAnchor trigger in map.Triggers)
            {
                Assert.That(map.FindDistrictAtTile(trigger.Tile).HasValue, Is.True,
                    "Trigger must belong to a named M06 district: " + trigger.Id);
            }
        }

        // The seven 4-tile-wide connector corridors the layout carves.
        private static readonly RectInt[] ConnectorCorridors =
        {
            new RectInt(27, 10, 8, 4), new RectInt(61, 10, 8, 4), new RectInt(14, 17, 4, 10),
            new RectInt(31, 32, 8, 4), new RectInt(48, 17, 4, 10), new RectInt(68, 25, 4, 4),
            new RectInt(52, 45, 4, 6)
        };

        private static bool PartyFits(M06MineCampMapLayout map, int x, int y)
        {
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                {
                    int tx = x + dx, ty = y + dy;
                    if (tx < 0 || ty < 0 || tx >= map.Width || ty >= map.Height ||
                        !M06MineCampMapLayout.IsWalkable(map.Tiles[tx, ty]))
                        return false;
                }
            return true;
        }

        // Flood fill over 2x2 footprints (keyed by their bottom-left tile):
        // the structure must leave room for the party, not one-tile slits.
        private static HashSet<Vector2Int> PartyFloodFill(M06MineCampMapLayout map)
        {
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                {
                    var start = new Vector2Int(map.PlayerSpawn.x - dx, map.PlayerSpawn.y - dy);
                    if (PartyFits(map, start.x, start.y) && visited.Add(start))
                        queue.Enqueue(start);
                }
            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                for (int i = 0; i < CardinalSteps.Length; i++)
                {
                    Vector2Int next = cur + CardinalSteps[i];
                    if (!visited.Contains(next) && PartyFits(map, next.x, next.y))
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            return visited;
        }

        private static bool PartyCanStandOn(HashSet<Vector2Int> partyReach, Vector2Int tile)
        {
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                    if (partyReach.Contains(new Vector2Int(tile.x - dx, tile.y - dy)))
                        return true;
            return false;
        }

        [Test]
        public void StructureKeepsEveryAnchorCorridorAndDistrictReachableForTheParty()
        {
            M06MineCampMapLayout map = M06MineCampMapLayout.Build();
            HashSet<Vector2Int> reachable = FloodFill(map);
            HashSet<Vector2Int> party = PartyFloodFill(map);

            var anchors = new List<KeyValuePair<string, Vector2Int>>
            {
                new KeyValuePair<string, Vector2Int>("spawn", map.PlayerSpawn)
            };
            foreach (RpgMapTriggerAnchor trigger in map.Triggers)
                anchors.Add(new KeyValuePair<string, Vector2Int>(trigger.Id, trigger.Tile));
            foreach (RpgLight2DAnchor light in map.PointLights)
                anchors.Add(new KeyValuePair<string, Vector2Int>(light.Id, light.Tile));
            foreach (RpgMapZone district in map.Districts)
                anchors.Add(new KeyValuePair<string, Vector2Int>(district.Id + " centre", new Vector2Int(
                    district.Bounds.xMin + district.Bounds.width / 2,
                    district.Bounds.yMin + district.Bounds.height / 2)));

            foreach (KeyValuePair<string, Vector2Int> anchor in anchors)
            {
                Assert.That(reachable.Contains(anchor.Value), Is.True,
                    "Anchor must stay walkable and reachable from spawn: " + anchor.Key);
                Assert.That(PartyCanStandOn(party, anchor.Value), Is.True,
                    "A 2x2 party footprint must reach anchor: " + anchor.Key);
            }

            foreach (RectInt corridor in ConnectorCorridors)
                for (int x = corridor.xMin; x < corridor.xMax; x++)
                    for (int y = corridor.yMin; y < corridor.yMax; y++)
                        Assert.That(reachable.Contains(new Vector2Int(x, y)), Is.True,
                            "Connector corridors stay fully open: " + x + "," + y);
        }

        [Test]
        public void MainPumpHallHasSupportPillarsDrainLineAndWetFloorUnlikeTheBarracks()
        {
            M06MineCampMapLayout map = M06MineCampMapLayout.Build();
            RectInt hall = map.Districts[4].Bounds;
            Assert.That(map.Districts[4].Id, Is.EqualTo("minecamp.main-pump-hall"));

            Assert.That(M06MineCampMapLayout.PumpHallPillars.Count, Is.GreaterThanOrEqualTo(4));
            foreach (Vector2Int corner in M06MineCampMapLayout.PumpHallPillars)
            {
                Assert.That(corner.x, Is.GreaterThan(hall.xMin));
                Assert.That(corner.y, Is.GreaterThan(hall.yMin));
                Assert.That(corner.x + 2, Is.LessThan(hall.xMax));
                Assert.That(corner.y + 2, Is.LessThan(hall.yMax));
                for (int dx = 0; dx < 2; dx++)
                    for (int dy = 0; dy < 2; dy++)
                        Assert.That(M06MineCampMapLayout.IsWalkable(
                            map.Tiles[corner.x + dx, corner.y + dy]), Is.False,
                            "Pillar " + corner + " must be solid.");
            }

            // A continuous line of floor grates leads from the west entrance to the pump.
            for (int x = 40; x <= 54; x++)
                Assert.That(map.Tiles[x, 37], Is.EqualTo(SoundwellTileKind.FloorDrain), "Drain line at x=" + x);
            Assert.That(map.Tiles[54, 38], Is.EqualTo(SoundwellTileKind.FloorDrain));
            Assert.That(map.Tiles[62, 36], Is.EqualTo(SoundwellTileKind.FloorDrain));

            int hallWet = CountKinds(map, hall, SoundwellTileKind.FloorPuddle, SoundwellTileKind.FloorMoss);
            int barracksWet = CountKinds(map, map.Districts[3].Bounds,
                SoundwellTileKind.FloorPuddle, SoundwellTileKind.FloorMoss);
            Assert.That(hallWet, Is.GreaterThan(hall.width * hall.height / 8),
                "The pump hall reads as wet ground.");
            Assert.That(barracksWet, Is.Zero, "The barracks stay dry.");

            // Every light anchor has a wall torch close by, so the light has a source.
            foreach (RpgLight2DAnchor light in map.PointLights)
            {
                bool torch = false;
                for (int dx = -3; dx <= 3 && !torch; dx++)
                    for (int dy = -3; dy <= 3 && !torch; dy++)
                    {
                        int tx = light.Tile.x + dx, ty = light.Tile.y + dy;
                        torch = tx >= 0 && ty >= 0 && tx < map.Width && ty < map.Height &&
                            map.Tiles[tx, ty] == SoundwellTileKind.WallTorch;
                    }
                Assert.That(torch, Is.True, "Wall torch near " + light.Id);
            }
        }

        private static int CountKinds(M06MineCampMapLayout map, RectInt rect, params SoundwellTileKind[] kinds)
        {
            int count = 0;
            for (int x = rect.xMin; x < rect.xMax; x++)
                for (int y = rect.yMin; y < rect.yMax; y++)
                    if (System.Array.IndexOf(kinds, map.Tiles[x, y]) >= 0)
                        count++;
            return count;
        }

        [Test]
        public void FindDistrictAtTileReturnsExactRoomAndClearsInConnectorCorridors()
        {
            M06MineCampMapLayout map = M06MineCampMapLayout.Build();

            RpgMapZone? spawnZone = map.FindDistrictAtTile(map.PlayerSpawn);
            Assert.That(spawnZone.HasValue, Is.True);
            Assert.That(spawnZone.Value.Id, Is.EqualTo("minecamp.south-gate"));

            RpgMapZone? pumpZone = map.FindDistrictAtTile(new Vector2Int(54, 36));
            Assert.That(pumpZone.HasValue, Is.True);
            Assert.That(pumpZone.Value.Id, Is.EqualTo("minecamp.main-pump-hall"));

            var corridorTile = new Vector2Int(30, 12);
            Assert.That(M06MineCampMapLayout.IsWalkable(map.Tiles[corridorTile.x, corridorTile.y]),
                Is.True);
            Assert.That(map.FindDistrictAtTile(corridorTile).HasValue, Is.False,
                "Connector corridor between districts must not report a stale room name.");
        }
    }
}
