using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// 96x64 (6,144-tile) 4x-scale Red Salt Mine Camp and Underground Pump Room
    /// map layout for M06 ("她没有在原地等你"), mapped directly to the existing
    /// 16-PPU SoundwellTileKind tileset for chunk rendering and 2D lighting.
    /// </summary>
    public sealed class M06MineCampMapLayout
    {
        public const int MinWidth = 96;
        public const int MinHeight = 64;

        public int Width { get; }
        public int Height { get; }
        public SoundwellTileKind[,] Tiles { get; }
        public Bounds CameraBounds { get; }
        public Vector2Int PlayerSpawn { get; }
        public IReadOnlyList<RpgMapZone> Districts { get; }
        public IReadOnlyList<RpgMapTriggerAnchor> Triggers { get; }
        public IReadOnlyList<RpgLight2DAnchor> PointLights { get; }
        public Color GlobalLightColor { get; }
        public float GlobalLightIntensity { get; }

        private M06MineCampMapLayout(
            int width,
            int height,
            SoundwellTileKind[,] tiles,
            Vector2Int playerSpawn,
            IReadOnlyList<RpgMapZone> districts,
            IReadOnlyList<RpgMapTriggerAnchor> triggers,
            IReadOnlyList<RpgLight2DAnchor> pointLights)
        {
            Width = width;
            Height = height;
            Tiles = tiles;
            CameraBounds = RpgWorldMapScale.BuildCameraBounds(width, height);
            PlayerSpawn = playerSpawn;
            Districts = districts;
            Triggers = triggers;
            PointLights = pointLights;
            GlobalLightColor = new Color(0.58f, 0.62f, 0.72f, 1f);
            GlobalLightIntensity = 0.40f;
        }

        public static bool IsWalkable(SoundwellTileKind tile)
        {
            return SoundwellLargeMapLayout.IsWalkable(tile, gateOpen: true);
        }

        public RpgMapZone? FindDistrictAtTile(Vector2Int tile)
        {
            for (int i = 0; i < Districts.Count; i++)
            {
                if (Districts[i].Bounds.Contains(tile))
                    return Districts[i];
            }
            return null;
        }

        // ---- Authored structure. Every list below is placed by Build() after
        // the floors are carved and the wall faces are applied; the layout
        // tests prove that no piece cuts the party off from a trigger, a light,
        // the spawn or a connector corridor.

        /// <summary>2x2 timber support pillars in two rows across the main pump hall.</summary>
        public static IReadOnlyList<Vector2Int> PumpHallPillars { get; } = Array.AsReadOnly(new[]
        {
            new Vector2Int(41, 30), new Vector2Int(46, 30), new Vector2Int(61, 30), new Vector2Int(66, 30),
            new Vector2Int(41, 40), new Vector2Int(46, 40), new Vector2Int(61, 40), new Vector2Int(66, 40)
        });

        /// <summary>The main drainage pump's grated housing, north of the reunion spot.</summary>
        public static readonly RectInt PumpHousing = new RectInt(52, 39, 5, 3);

        private static readonly Vector2Int[] GatePosts = { new Vector2Int(10, 8), new Vector2Int(19, 8) };

        private static readonly Vector2Int[] CheckpostPosts =
        {
            new Vector2Int(37, 7), new Vector2Int(45, 7), new Vector2Int(53, 7), new Vector2Int(59, 7),
            new Vector2Int(37, 15), new Vector2Int(45, 15), new Vector2Int(53, 15), new Vector2Int(59, 15)
        };

        private static readonly Vector2Int[] UpperGalleryPosts =
        {
            new Vector2Int(41, 54), new Vector2Int(47, 54), new Vector2Int(65, 54), new Vector2Int(71, 54)
        };

        private static readonly RectInt[] SupplyStacks =
        {
            new RectInt(73, 19, 3, 2), new RectInt(83, 19, 3, 2), new RectInt(83, 11, 3, 2), new RectInt(73, 14, 3, 2)
        };

        private static readonly RectInt[] BarracksBunks =
        {
            new RectInt(8, 37, 4, 1), new RectInt(21, 37, 4, 1), new RectInt(26, 37, 4, 1),
            new RectInt(8, 30, 4, 1), new RectInt(21, 30, 4, 1), new RectInt(26, 30, 4, 1)
        };

        private static readonly Vector2Int[] RubbleCells =
        {
            new Vector2Int(7, 7), new Vector2Int(8, 7), new Vector2Int(7, 8),
            new Vector2Int(6, 16), new Vector2Int(6, 15), new Vector2Int(7, 16),
            new Vector2Int(25, 16), new Vector2Int(26, 16), new Vector2Int(26, 15),
            new Vector2Int(6, 26), new Vector2Int(7, 26), new Vector2Int(6, 27),
            new Vector2Int(30, 26), new Vector2Int(31, 26), new Vector2Int(31, 27),
            new Vector2Int(6, 41), new Vector2Int(7, 41),
            new Vector2Int(38, 26), new Vector2Int(39, 26), new Vector2Int(38, 27),
            new Vector2Int(69, 45), new Vector2Int(68, 45), new Vector2Int(69, 44),
            new Vector2Int(38, 45), new Vector2Int(39, 45),
            new Vector2Int(69, 38), new Vector2Int(69, 39),
            new Vector2Int(69, 8), new Vector2Int(70, 8),
            new Vector2Int(88, 25), new Vector2Int(89, 25), new Vector2Int(89, 24),
            new Vector2Int(89, 8), new Vector2Int(89, 9),
            new Vector2Int(36, 50), new Vector2Int(37, 50), new Vector2Int(36, 51),
            new Vector2Int(79, 59), new Vector2Int(78, 59), new Vector2Int(79, 58),
            new Vector2Int(79, 50), new Vector2Int(78, 50)
        };

        private static readonly Vector2Int[] SumpPuddles =
        {
            new Vector2Int(55, 37), new Vector2Int(56, 37), new Vector2Int(53, 38), new Vector2Int(55, 38)
        };

        // Wall torches beside the light anchors and at room entrances.
        private static readonly Vector2Int[] WallTorches =
        {
            new Vector2Int(13, 18), new Vector2Int(18, 18), new Vector2Int(47, 18), new Vector2Int(52, 18),
            new Vector2Int(78, 26), new Vector2Int(51, 46), new Vector2Int(56, 46), new Vector2Int(57, 60),
            new Vector2Int(59, 60), new Vector2Int(36, 36), new Vector2Int(33, 36), new Vector2Int(67, 14),
            new Vector2Int(31, 14)
        };

        private static readonly Vector2Int[] Hatches =
        {
            new Vector2Int(86, 23), new Vector2Int(87, 23), new Vector2Int(40, 57), new Vector2Int(76, 57)
        };

        private static readonly Vector2Int[] WetCloth =
        {
            new Vector2Int(12, 29), new Vector2Int(27, 36), new Vector2Int(9, 36)
        };

        /// <summary>The shift-change bell in the barracks corridor.</summary>
        public static readonly Vector2Int ShiftBell = new Vector2Int(18, 39);

        private enum FloorProfile { Dry, Entry, Checkpost, Wet, Gallery }

        private readonly struct FloorPatch
        {
            public readonly float CenterX;
            public readonly float CenterY;
            public readonly float Radius;
            public readonly SoundwellTileKind Kind;
            public readonly int Percent;
            public readonly int Salt;

            public FloorPatch(float centerX, float centerY, float radius, SoundwellTileKind kind, int percent, int salt)
            {
                CenterX = centerX;
                CenterY = centerY;
                Radius = radius;
                Kind = kind;
                Percent = percent;
                Salt = salt;
            }
        }

        // Clustered wet / worn ground, so each district has its own floor
        // character instead of one evenly sprinkled field.
        private static readonly FloorPatch[] FloorPatches =
        {
            new FloorPatch(54f, 37f, 6.5f, SoundwellTileKind.FloorPuddle, 30, 11),
            new FloorPatch(41f, 43f, 4.5f, SoundwellTileKind.FloorMoss, 55, 12),
            new FloorPatch(66f, 28f, 4.0f, SoundwellTileKind.FloorMoss, 50, 13),
            new FloorPatch(66f, 43f, 4.0f, SoundwellTileKind.FloorPuddle, 40, 14),
            new FloorPatch(41f, 28f, 3.5f, SoundwellTileKind.FloorPuddle, 35, 15),
            new FloorPatch(9f, 10f, 3.5f, SoundwellTileKind.FloorCracked, 45, 16),
            new FloorPatch(24f, 15f, 3.0f, SoundwellTileKind.FloorCracked, 40, 17),
            new FloorPatch(86f, 12f, 3.0f, SoundwellTileKind.FloorCracked, 40, 18),
            new FloorPatch(44f, 58f, 4.0f, SoundwellTileKind.FloorMoss, 45, 19),
            new FloorPatch(74f, 52f, 3.5f, SoundwellTileKind.FloorMoss, 40, 20)
        };

        public static M06MineCampMapLayout Build()
        {
            const int width = MinWidth;
            const int height = MinHeight;
            var tiles = new SoundwellTileKind[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    tiles[x, y] = SoundwellTileKind.WallTop;

            var southGate = new RectInt(6, 6, 22, 12);
            var escortCheckpost = new RectInt(34, 6, 28, 12);
            var supplyYard = new RectInt(68, 8, 22, 18);
            var shiftBarracks = new RectInt(6, 26, 26, 16);
            var mainPumpHall = new RectInt(38, 26, 32, 20);
            var upperAssembly = new RectInt(36, 50, 44, 10);

            // Each district carves its own floor character: the barracks and
            // supply yard are dry, the pump hall is wet, the gate is worn.
            CarveFloor(tiles, southGate, FloorProfile.Entry);
            CarveFloor(tiles, escortCheckpost, FloorProfile.Checkpost);
            CarveFloor(tiles, supplyYard, FloorProfile.Dry);
            CarveFloor(tiles, shiftBarracks, FloorProfile.Dry);
            CarveFloor(tiles, mainPumpHall, FloorProfile.Wet);
            CarveFloor(tiles, upperAssembly, FloorProfile.Gallery);

            // 4-tile-wide connector corridors so a 3-member party moves cleanly.
            CarveFloor(tiles, new RectInt(27, 10, 8, 4), FloorProfile.Entry);  // SouthGate -> EscortCheckpost
            CarveFloor(tiles, new RectInt(61, 10, 8, 4), FloorProfile.Entry);  // EscortCheckpost -> SupplyYard
            CarveFloor(tiles, new RectInt(14, 17, 4, 10), FloorProfile.Entry); // SouthGate -> ShiftBarracks
            CarveFloor(tiles, new RectInt(31, 32, 8, 4), FloorProfile.Entry);  // ShiftBarracks -> MainPumpHall
            CarveFloor(tiles, new RectInt(48, 17, 4, 10), FloorProfile.Entry); // EscortCheckpost -> MainPumpHall
            CarveFloor(tiles, new RectInt(68, 25, 4, 4), FloorProfile.Entry);  // SupplyYard -> MainPumpHall
            CarveFloor(tiles, new RectInt(52, 45, 4, 6), FloorProfile.Entry);  // MainPumpHall -> UpperAssembly

            for (int i = 0; i < FloorPatches.Length; i++)
                ApplyPatch(tiles, FloorPatches[i]);

            // Apply grating/moss wall face immediately north of walkable floor.
            for (int x = 1; x < width - 1; x++)
            {
                for (int y = 1; y < height - 1; y++)
                {
                    if (tiles[x, y] == SoundwellTileKind.WallTop &&
                        IsWalkable(tiles[x, y - 1]))
                    {
                        tiles[x, y] = (x + y) % 5 == 0
                            ? SoundwellTileKind.WallMoss
                            : SoundwellTileKind.WallGrating;
                    }
                }
            }

            // Structure inside the rooms, placed after the face pass.
            FillSquares(tiles, PumpHallPillars, SoundwellTileKind.WallCorner);
            FillSquares(tiles, CheckpostPosts, SoundwellTileKind.WallCorner);
            FillSquares(tiles, UpperGalleryPosts, SoundwellTileKind.WallCorner);
            FillSquares(tiles, GatePosts, SoundwellTileKind.WallCorner);
            FillRects(tiles, SupplyStacks, SoundwellTileKind.WallCorner);
            FillRects(tiles, BarracksBunks, SoundwellTileKind.WallCorner);
            FillRect(tiles, PumpHousing, SoundwellTileKind.WallGrating);
            PutCells(tiles, RubbleCells, SoundwellTileKind.Rubble);
            PutCells(tiles, SumpPuddles, SoundwellTileKind.FloorPuddle);

            // Drainage channels: a line of floor grates runs from the west
            // entrance to the pump sump, a shorter one in from the east wall.
            for (int x = 40; x <= 54; x++)
                tiles[x, 37] = SoundwellTileKind.FloorDrain;
            for (int x = 62; x <= 69; x++)
                tiles[x, 36] = SoundwellTileKind.FloorDrain;
            tiles[54, 38] = SoundwellTileKind.FloorDrain;

            PutCells(tiles, WallTorches, SoundwellTileKind.WallTorch);
            for (int y = 10; y <= 13; y++)
            {
                tiles[30, y] = SoundwellTileKind.GateOpen; // checkpoint gate, south gate -> checkpost
                tiles[64, y] = SoundwellTileKind.GateOpen; // yard gate, checkpost -> supply yard
            }
            PutCells(tiles, Hatches, SoundwellTileKind.ExtractionHatch);
            PutCells(tiles, WetCloth, SoundwellTileKind.WetClothSpot);
            tiles[ShiftBell.x, ShiftBell.y] = SoundwellTileKind.BellPedestal;

            var districts = new[]
            {
                new RpgMapZone("minecamp.south-gate", "Mine Camp South Gate", "矿营入山口", southGate),
                new RpgMapZone("minecamp.escort-checkpost", "Escort & Patrol Checkpost", "押运与看守哨口", escortCheckpost),
                new RpgMapZone("minecamp.supply-yard", "Supply Ledger & Salt Yard", "物资账房与盐箱坪", supplyYard),
                new RpgMapZone("minecamp.shift-barracks", "Shift Change Corridor", "班组换班廊道", shiftBarracks),
                new RpgMapZone("minecamp.main-pump-hall", "Underground Main Pump Hall", "地下主排水泵房", mainPumpHall),
                new RpgMapZone("minecamp.upper-assembly", "Upper Level Evacuation Gallery", "上层安全集结区", upperAssembly)
            };

            var triggers = new[]
            {
                new RpgMapTriggerAnchor("m06.pump-reunion", new Vector2Int(54, 36), 3.5f),
                new RpgMapTriggerAnchor("m06.recon.escort-schedule", new Vector2Int(42, 12), 3.0f),
                new RpgMapTriggerAnchor("m06.recon.guard-patrol", new Vector2Int(56, 12), 3.0f),
                new RpgMapTriggerAnchor("m06.recon.supply-ledger", new Vector2Int(78, 16), 3.0f),
                new RpgMapTriggerAnchor("m06.recon.mine-tunnel-pump", new Vector2Int(62, 34), 3.5f),
                new RpgMapTriggerAnchor("m06.oulin-truth", new Vector2Int(18, 34), 3.0f)
            };

            Color warmLantern = new Color(1.0f, 0.78f, 0.44f, 1f);
            Color pumpAmber = new Color(0.98f, 0.68f, 0.34f, 1f);
            var lights = new[]
            {
                new RpgLight2DAnchor("light.m06-south-gate", new Vector2Int(14, 17), 8f, 0.90f, warmLantern),
                new RpgLight2DAnchor("light.m06-checkpost", new Vector2Int(48, 17), 8.5f, 0.90f, warmLantern),
                new RpgLight2DAnchor("light.m06-supply-yard", new Vector2Int(78, 24), 8.5f, 0.95f, warmLantern),
                new RpgLight2DAnchor("light.m06-main-pump", new Vector2Int(54, 44), 10f, 1.05f, pumpAmber),
                new RpgLight2DAnchor("light.m06-upper-assembly", new Vector2Int(58, 58), 9.5f, 0.95f, warmLantern)
            };

            return new M06MineCampMapLayout(
                width,
                height,
                tiles,
                playerSpawn: new Vector2Int(14, 12),
                districts,
                triggers,
                lights);
        }

        private static void CarveFloor(SoundwellTileKind[,] tiles, RectInt rect, FloorProfile profile)
        {
            int cracked, puddle, moss, salt;
            switch (profile)
            {
                case FloorProfile.Dry: cracked = 3; puddle = 0; moss = 0; salt = 1; break;
                case FloorProfile.Entry: cracked = 7; puddle = 1; moss = 0; salt = 2; break;
                case FloorProfile.Checkpost: cracked = 5; puddle = 0; moss = 0; salt = 3; break;
                case FloorProfile.Wet: cracked = 2; puddle = 9; moss = 7; salt = 4; break;
                default: cracked = 6; puddle = 0; moss = 4; salt = 5; break; // Gallery
            }
            for (int x = rect.xMin; x < rect.xMax; x++)
            {
                for (int y = rect.yMin; y < rect.yMax; y++)
                {
                    int roll = FloorHash(x, y, salt);
                    tiles[x, y] = roll < cracked ? SoundwellTileKind.FloorCracked
                        : roll < cracked + puddle ? SoundwellTileKind.FloorPuddle
                        : roll < cracked + puddle + moss ? SoundwellTileKind.FloorMoss
                        : SoundwellTileKind.FloorPlain;
                }
            }
        }

        private static void ApplyPatch(SoundwellTileKind[,] tiles, FloorPatch patch)
        {
            int width = tiles.GetLength(0);
            int height = tiles.GetLength(1);
            float r2 = patch.Radius * patch.Radius;
            for (int x = (int)(patch.CenterX - patch.Radius); x <= (int)(patch.CenterX + patch.Radius); x++)
            {
                for (int y = (int)(patch.CenterY - patch.Radius); y <= (int)(patch.CenterY + patch.Radius); y++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height)
                        continue;
                    float dx = x - patch.CenterX;
                    float dy = y - patch.CenterY;
                    if (dx * dx + dy * dy <= r2 && IsWalkable(tiles[x, y]) &&
                        FloorHash(x, y, patch.Salt) < patch.Percent)
                        tiles[x, y] = patch.Kind;
                }
            }
        }

        /// <summary>Deterministic, non-linear 0..99 roll per cell (no lattice pattern).</summary>
        private static int FloorHash(int x, int y, int salt)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (int)(n % 100u);
            }
        }

        private static void FillSquares(SoundwellTileKind[,] tiles, IReadOnlyList<Vector2Int> corners, SoundwellTileKind kind)
        {
            for (int i = 0; i < corners.Count; i++)
                FillRect(tiles, new RectInt(corners[i].x, corners[i].y, 2, 2), kind);
        }

        private static void FillRects(SoundwellTileKind[,] tiles, RectInt[] rects, SoundwellTileKind kind)
        {
            for (int i = 0; i < rects.Length; i++)
                FillRect(tiles, rects[i], kind);
        }

        private static void FillRect(SoundwellTileKind[,] tiles, RectInt rect, SoundwellTileKind kind)
        {
            for (int x = rect.xMin; x < rect.xMax; x++)
                for (int y = rect.yMin; y < rect.yMax; y++)
                    tiles[x, y] = kind;
        }

        private static void PutCells(SoundwellTileKind[,] tiles, Vector2Int[] cells, SoundwellTileKind kind)
        {
            for (int i = 0; i < cells.Length; i++)
                tiles[cells[i].x, cells[i].y] = kind;
        }
    }
}
