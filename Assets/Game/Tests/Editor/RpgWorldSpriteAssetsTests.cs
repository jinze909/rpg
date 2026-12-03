using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

namespace Rpg.Tests.Editor
{
    // M7: the generated world sheets are imported Multiple-sprite textures
    // packed by a Sprite Atlas V2 each, not runtime Sprite.Create cuts. The
    // atlas JSON still names the groups; every name resolves to the
    // imported sprite with the generator's rect, pivot and 16 PPU. The
    // authored Art/ sheets that M06 and Red Salt Harbor draw are packed by
    // region atlases, each sprite by exactly one atlas.
    public sealed class RpgWorldSpriteAssetsTests
    {
        private static readonly string[][] Sheets =
        {
            new[] { "World/Whitewater/whitewater_night", "World/Whitewater/whitewater_night_atlas", "Assets/Game/Resources/World/Whitewater/whitewater_night_sprites.spriteatlasv2" },
            new[] { "World/Linchao/linchao_day", "World/Linchao/linchao_day_atlas", "Assets/Game/Resources/World/Linchao/linchao_day_sprites.spriteatlasv2" },
            new[] { "World/OldGuardCamp/oldguard_dusk", "World/OldGuardCamp/oldguard_dusk_atlas", "Assets/Game/Resources/World/OldGuardCamp/oldguard_dusk_sprites.spriteatlasv2" },
            new[] { "World/Characters/hero_walk", "World/Characters/hero_walk_atlas", "Assets/Game/Resources/World/Characters/hero_walk_sprites.spriteatlasv2" },
        };

        [Test]
        public void EveryWorldSheetIsImportedAsSpritesAndPackedByAnAtlas()
        {
            foreach (string[] sheet in Sheets)
            {
                Sprite[] imported = Resources.LoadAll<Sprite>(sheet[0]);
                Assert.That(imported.Length, Is.GreaterThan(0), sheet[0] + " must be imported as sprites.");
                var text = Resources.Load<TextAsset>(sheet[1]);
                Assert.That(text, Is.Not.Null, sheet[1]);
                string[] names = JsonUtility.FromJson<SheetData>(text.text).sprites.Select(s => s.name).ToArray();
                CollectionAssert.AreEquivalent(names, imported.Select(s => s.name).ToArray(),
                    sheet[0] + ": the import and the atlas JSON must name the same sprites.");
                Assert.That(imported.All(s => Mathf.Approximately(s.pixelsPerUnit, 16f)), Is.True);

                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(sheet[2]);
                Assert.That(atlas, Is.Not.Null, sheet[2] + " must be a Sprite Atlas V2 asset.");
                Assert.That(imported.All(atlas.CanBindTo), Is.True, sheet[2] + " must pack every sprite of the sheet.");
            }
        }

        [Test]
        public void StageAtlasUsesTheImportedSpritesWithTheGeneratorsRects()
        {
            foreach (string[] sheet in Sheets)
            {
                RpgStageAtlas atlas = RpgStageAtlas.Load(sheet[0], sheet[1]);
                Assert.That(atlas, Is.Not.Null, sheet[0]);
                try
                {
                    Assert.That(atlas.UsesImportedSprites, Is.True, sheet[0] + " must not fall back to runtime cuts.");
                    var text = Resources.Load<TextAsset>(sheet[1]);
                    foreach (SpriteEntry entry in JsonUtility.FromJson<SheetData>(text.text).sprites)
                    {
                        Sprite sprite = atlas.Get(entry.name);
                        Assert.That(sprite, Is.Not.Null, entry.name);
                        Assert.That(sprite.rect, Is.EqualTo(new Rect(entry.x, entry.y, entry.w, entry.h)), entry.name);
                        Assert.That(sprite.pivot.x / entry.w, Is.EqualTo(entry.pivotX).Within(0.01f), entry.name);
                        Assert.That(sprite.pivot.y / entry.h, Is.EqualTo(entry.pivotY).Within(0.01f), entry.name);
                    }
                }
                finally
                {
                    atlas.Dispose();
                }
                Assert.That(Resources.LoadAll<Sprite>(sheet[0]).All(s => s != null), Is.True,
                    "Disposing a stage atlas must not destroy imported sprite assets.");
            }
        }

        // M7 region atlases over the authored Art/ sheets the M06 mine camp and
        // Red Salt Harbor draw: path, packed textures, and whether the packed
        // texture must stay readable. The harbor tileset is CPU-blitted by
        // RpgLargeMapChunkRenderer from sprite.texture, which is the atlas
        // texture once packed, so that atlas must be readable.
        private static readonly (string atlas, string[] textures, bool readable)[] RegionAtlases =
        {
            ("Assets/Game/Art/RedSalt/m06_mine_camp_sprites.spriteatlasv2",
                new[] { "Assets/Game/Art/Characters/return_characters_sheet.png", "Assets/Game/Art/Harbor/whitewater_rescue_cast.png" },
                false),
            ("Assets/Game/Art/Harbor/redsalt_harbor_sprites.spriteatlasv2",
                new[] { "Assets/Game/Art/Harbor/whitewater_harbor_tileset.png", "Assets/Game/Art/Harbor/outer_harbor_story_cast.png" },
                true),
        };

        [Test]
        public void RegionAtlasesPackTheirSheetsOnceWithPixelArtSettings()
        {
            SpriteAtlas[] allAtlases = System.IO.Directory
                .EnumerateFiles("Assets/Game", "*.spriteatlas*", System.IO.SearchOption.AllDirectories)
                .Where(p => !p.EndsWith(".meta"))
                .Select(p => AssetDatabase.LoadAssetAtPath<SpriteAtlas>(p.Replace('\\', '/')))
                .Where(a => a != null)
                .ToArray();
            Assert.That(allAtlases.Length, Is.GreaterThanOrEqualTo(RegionAtlases.Length));
            foreach ((string path, string[] textures, bool readable) in RegionAtlases)
            {
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
                Assert.That(atlas, Is.Not.Null, path + " must be a Sprite Atlas V2 asset.");
                var importer = AssetImporter.GetAtPath(path) as UnityEditor.U2D.SpriteAtlasImporter;
                Assert.That(importer, Is.Not.Null, path + " must import with the V2 importer.");
                Assert.That(importer.includeInBuild, Is.True, path);
                var packing = importer.packingSettings;
                Assert.That(packing.padding, Is.EqualTo(2), path);
                Assert.That(packing.enableRotation, Is.False, path);
                Assert.That(packing.enableTightPacking, Is.False, path);
                var texture = importer.textureSettings;
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(texture.generateMipMaps, Is.False, path);
                Assert.That(texture.readable, Is.EqualTo(readable), path);

                foreach (string texturePath in textures)
                {
                    Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
                    Assert.That(sprites.Length, Is.GreaterThan(0), texturePath + " must be imported as sprites.");
                    foreach (Sprite sprite in sprites)
                    {
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16f), sprite.name);
                        Assert.That(atlas.CanBindTo(sprite), Is.True, path + " must pack " + sprite.name);
                        // A sprite in two default-bound atlases binds to either at random.
                        Assert.That(allAtlases.Count(a => a.CanBindTo(sprite)), Is.EqualTo(1),
                            sprite.name + " from " + texturePath + " must be packed by exactly one atlas.");
                    }
                }
            }
        }

        [System.Serializable]
        private sealed class SpriteEntry
        {
            public string name;
            public int x;
            public int y;
            public int w;
            public int h;
            public float pivotX;
            public float pivotY;
        }

        [System.Serializable]
        private sealed class SheetData
        {
            public SpriteEntry[] sprites;
        }
    }
}
