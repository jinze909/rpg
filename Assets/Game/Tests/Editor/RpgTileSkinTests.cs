using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // The large tile-kind maps (Soundwell underground, M06 mine camp, Red
    // Salt Harbor, Whitewater battle, M04 wharf, the world-map world) draw through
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

        // Counts how often each distinct face variant is picked for wall cells
        // that sit directly above open floor (every odd row over an even one).
        private static List<int> FaceVariantCounts(RpgTileSkin skin, int wall, int floor, out int total)
        {
            Func<int, int, int> rows = (x, y) => y < 0 ? -1 : (y % 2 == 0 ? floor : wall);
            var counts = new Dictionary<Color32[], int>();
            total = 0;
            for (int x = 0; x < 64; x++)
                for (int y = 1; y < 128; y += 2)
                {
                    Color32[] face = skin.PixelsFor(wall, x, y, rows);
                    Assert.That(face, Is.Not.Null);
                    counts.TryGetValue(face, out int n);
                    counts[face] = n + 1;
                    total++;
                }
            var sorted = new List<int>(counts.Values);
            sorted.Sort();
            return sorted;
        }

        [Test]
        public void RareFromAppliesToWallFaceGroups()
        {
            RpgTileSkin skin = Load(RpgTileSkin.UndergroundPath);
            int floor = (int)SoundwellTileKind.FloorPlain;

            // WallGratingFace: 7 variants, rare from 4 -> the 3 rare ones are
            // picked for about 8% of face cells, not 3/7 of them.
            List<int> grating = FaceVariantCounts(skin, (int)SoundwellTileKind.WallGrating, floor, out int total);
            Assert.That(grating.Count, Is.EqualTo(7), "All grating faces, common and rare, still appear.");
            int rareGrating = grating[0] + grating[1] + grating[2];
            Assert.That(rareGrating, Is.LessThan(total * 0.2f),
                "WallGratingFace's rare variants must stay rare (rare.from = 4).");

            // WallMossFace: 4 variants, rare from 3 -> one rare face.
            List<int> moss = FaceVariantCounts(skin, (int)SoundwellTileKind.WallMoss, floor, out total);
            Assert.That(moss.Count, Is.EqualTo(4));
            Assert.That(moss[0], Is.LessThan(total * 0.15f),
                "WallMossFace's rare variant must stay rare (rare.from = 3).");
        }

        [Test]
        public void FailedLoadIsNotCached()
        {
            const string missing = "World/Skins/__missing_skin_probe";
            FieldInfo field = typeof(RpgTileSkin).GetField("cache", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(field, Is.Not.Null, "RpgTileSkin keeps its per-domain cache in a static 'cache' field.");
            var cache = (Dictionary<string, RpgTileSkin>)field.GetValue(null);

            Assert.That(RpgTileSkin.Load(missing), Is.Null);
            Assert.That(cache.ContainsKey(missing), Is.False, "A failed load must not be cached for the domain.");

            RpgTileSkin loaded = Load(RpgTileSkin.UndergroundPath);
            Assert.That(cache.ContainsKey(RpgTileSkin.UndergroundPath), Is.True);
            Assert.That(RpgTileSkin.Load(RpgTileSkin.UndergroundPath), Is.SameAs(loaded),
                "A loaded skin is cached once per domain.");
        }

        private static void AssertDrawsWithSkin(Func<Transform, RpgLargeMapChunkRenderer> build)
        {
            var root = new GameObject("Skin probe");
            RpgLargeMapChunkRenderer renderer = null;
            try
            {
                renderer = build(root.transform);
                Assert.That(renderer.UsedSkin, Is.True);
                Assert.That(renderer.UsedRealArtSlices, Is.False,
                    "The skin covers every kind on the map, so no authored slice is drawn.");
                Assert.That(renderer.ChunkCount, Is.GreaterThan(0));
            }
            finally
            {
                renderer?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MineCampMapDrawsWithTheSkin()
        {
            AssertDrawsWithSkin(parent =>
                RpgLargeMapChunkRenderer.BuildForMineCamp(parent, M06MineCampMapLayout.Build()));
        }

        [Test]
        public void RedSaltHarborMapDrawsWithTheSkin()
        {
            AssertDrawsWithSkin(parent =>
                RpgLargeMapChunkRenderer.BuildForRedSaltHarbor(parent, RedSaltHarborMapLayout.Build()));
        }

        [Test]
        public void WhitewaterCrossingMapDrawsWithTheSkin()
        {
            AssertDrawsWithSkin(parent =>
                RpgLargeMapChunkRenderer.BuildForWhitewaterCrossing(parent, WhitewaterCrossingMapLayout.Build()));
        }

        [Test]
        public void StreamingHarborMapDrawsWithTheSkin()
        {
            AssertDrawsWithSkin(parent =>
                RpgLargeMapChunkRenderer.BuildStreaming(parent, "Skin streaming harbor", 96, 64,
                    (x, y) => y < 20 ? (int)HarborTileKind.WaterCalm : (int)HarborTileKind.QuayStone,
                    useHarborPalette: true, lights: null, initialFocusTile: new Vector2(40f, 20f),
                    streamingRadiusChunks: 1));
        }

        [Test]
        public void SkinCanBeSwitchedOffAndTheMapStillRenders()
        {
            var root = new GameObject("No-skin probe");
            RpgLargeMapChunkRenderer renderer = null;
            try
            {
                renderer = RpgLargeMapChunkRenderer.BuildForMineCamp(root.transform, M06MineCampMapLayout.Build(),
                    new Sprite[] { null }, useSkin: false);
                Assert.That(renderer.UsedSkin, Is.False);
                Assert.That(renderer.UsedRealArtSlices, Is.False, "Null slices draw the fallback palette.");
                Assert.That(renderer.ChunkCount, Is.GreaterThan(0));
                foreach (SpriteRenderer sr in renderer.RootObject.GetComponentsInChildren<SpriteRenderer>())
                    Assert.That(sr.sprite, Is.Not.Null);
            }
            finally
            {
                renderer?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
