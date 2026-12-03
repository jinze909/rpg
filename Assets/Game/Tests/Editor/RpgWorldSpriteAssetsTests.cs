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
    // imported sprite with the generator's rect, pivot and 16 PPU.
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
