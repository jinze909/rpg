using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // The large tile-kind maps (Soundwell underground, M06 mine camp, Red
    // Salt Harbor, Whitewater battle, M04 wharf, the 500x world) draw through
    // generated skins: every kind covered, varied per cell, walls with faces.
    public sealed class RpgTileSkinTests
    {
        private static RpgTileSkin Load(string path)
        {
            RpgTileSkin skin = RpgTileSkin.Load(path);
            Assert.That(skin, Is.Not.Null, path + " must load from Resources (readable texture + JSON).");
            return skin;
        }

        [Test]
        public void UndergroundSkinCoversEverySoundwellTileKind()
        {
            RpgTileSkin skin = Load(RpgTileSkin.UndergroundPath);
            foreach (SoundwellTileKind kind in Enum.GetValues(typeof(SoundwellTileKind)))
                Assert.That(skin.HasKind((int)kind), Is.True, kind.ToString());
            Assert.That(skin.IsWall((int)SoundwellTileKind.WallTop), Is.True);
            Assert.That(skin.IsWall((int)SoundwellTileKind.FloorPlain), Is.False);
        }

        [Test]
        public void HarborSkinCoversEveryHarborTileKind()
        {
            RpgTileSkin skin = Load(RpgTileSkin.HarborPath);
            foreach (HarborTileKind kind in Enum.GetValues(typeof(HarborTileKind)))
                Assert.That(skin.HasKind((int)kind), Is.True, kind.ToString());
        }

        [Test]
        public void FloorsVaryPerCellAndRepeatDeterministically()
        {
            RpgTileSkin skin = Load(RpgTileSkin.UndergroundPath);
            int floor = (int)SoundwellTileKind.FloorPlain;
            Func<int, int, int> open = (x, y) => floor;
            var distinct = new HashSet<Color32[]>();
            for (int x = 0; x < 24; x++)
                for (int y = 0; y < 24; y++)
                {
                    Color32[] pixels = skin.PixelsFor(floor, x, y, open);
                    Assert.That(pixels, Is.Not.Null);
                    Assert.That(pixels.Length, Is.EqualTo(RpgTileSkin.TilePixels * RpgTileSkin.TilePixels));
                    Assert.That(skin.PixelsFor(floor, x, y, open), Is.SameAs(pixels));
                    distinct.Add(pixels);
                }
            Assert.That(distinct.Count, Is.GreaterThanOrEqualTo(4), "A floor field must not be one repeated tile.");
        }

        [Test]
        public void WallsShowAFaceAboveOpenGroundAndShadeTheFloorBelow()
        {
            RpgTileSkin skin = Load(RpgTileSkin.UndergroundPath);
            int wall = (int)SoundwellTileKind.WallTop;
            int floor = (int)SoundwellTileKind.FloorPlain;
            // Column: floor at y = 0, wall at y >= 1.
            Func<int, int, int> column = (x, y) => y < 0 ? -1 : y == 0 ? floor : wall;
            var interior = new HashSet<Color32[]>();
            for (int x = 0; x < 16; x++)
                interior.Add(skin.PixelsFor(wall, x, 5, column));
            Color32[] face = skin.PixelsFor(wall, 3, 1, column);
            Assert.That(interior.Contains(face), Is.False, "The wall's lowest row shows its face.");

            const int size = RpgTileSkin.TilePixels;
            var tile = new Color32[size * size];
            for (int i = 0; i < tile.Length; i++)
                tile[i] = new Color32(200, 200, 200, 255);
            skin.ApplyWallShadow(tile, size, 0, 0, floor, 3, 0, column);
            Assert.That(tile[(size - 1) * size].r, Is.LessThan(200), "The floor under a wall is shaded.");
            Assert.That(tile[0].r, Is.EqualTo(200), "Only its top rows.");
        }

        [Test]
        public void HarborWaterShowsQuayLedgeAndBridgeUndersideBelowUpperTiles()
        {
            RpgTileSkin skin = Load(RpgTileSkin.HarborPath);
            int shallow = (int)HarborTileKind.WaterShallow;
            int deep = (int)HarborTileKind.WaterDeep;
            int quay = (int)HarborTileKind.QuayStone;
            int bridge = (int)HarborTileKind.BridgePlank;

            Func<int, int, int> openShallow = (x, y) => shallow;
            var plainShallow = new HashSet<Color32[]>();
            for (int x = 0; x < 32; x++)
                plainShallow.Add(skin.PixelsFor(shallow, x, 4, openShallow));

            Func<int, int, int> openDeep = (x, y) => deep;
            var plainDeep = new HashSet<Color32[]>();
            for (int x = 0; x < 32; x++)
                plainDeep.Add(skin.PixelsFor(deep, x, 4, openDeep));

            // Quay at y >= 1, shallow water at y == 0 -> QuayLedge.
            Func<int, int, int> belowQuay = (x, y) => y < 0 ? -1 : y == 0 ? shallow : quay;
            Color32[] quayLedge = skin.PixelsFor(shallow, 5, 0, belowQuay);
            Assert.That(quayLedge, Is.Not.Null);
            Assert.That(quayLedge.Length, Is.EqualTo(RpgTileSkin.TilePixels * RpgTileSkin.TilePixels));
            Assert.That(skin.PixelsFor(shallow, 5, 0, belowQuay), Is.SameAs(quayLedge));
            Assert.That(plainShallow.Contains(quayLedge), Is.False,
                "Water directly below a quay tile must draw the QuayLedge sprite.");

            // Bridge at y >= 1, deep water at y == 0 -> BridgeUnderside.
            Func<int, int, int> belowBridge = (x, y) => y < 0 ? -1 : y == 0 ? deep : bridge;
            Color32[] bridgeUnderside = skin.PixelsFor(deep, 5, 0, belowBridge);
            Assert.That(bridgeUnderside, Is.Not.Null);
            Assert.That(bridgeUnderside.Length, Is.EqualTo(RpgTileSkin.TilePixels * RpgTileSkin.TilePixels));
            Assert.That(skin.PixelsFor(deep, 5, 0, belowBridge), Is.SameAs(bridgeUnderside));
            Assert.That(plainDeep.Contains(bridgeUnderside), Is.False,
                "Water directly below a bridge tile must draw the BridgeUnderside sprite.");
            Assert.That(bridgeUnderside, Is.Not.SameAs(quayLedge));
        }

        [Test]
        public void MineCampMapDrawsWithTheSkin()
        {
            var root = new GameObject("Skin probe");
            RpgLargeMapChunkRenderer renderer = null;
            try
            {
                renderer = RpgLargeMapChunkRenderer.BuildForMineCamp(root.transform, M06MineCampMapLayout.Build());
                Assert.That(renderer.UsedSkin, Is.True);
                Assert.That(renderer.ChunkCount, Is.GreaterThan(0));
            }
            finally
            {
                renderer?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
