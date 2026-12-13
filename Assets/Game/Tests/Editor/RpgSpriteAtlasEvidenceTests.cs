using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.U2D;

namespace Rpg.Tests.Editor
{
    // M7 evidence: what each Sprite Atlas V2 actually changes. A sprite batch
    // breaks whenever the texture changes between consecutive sprites, so the
    // number of distinct textures a region draws from is the upper bound the
    // atlas can lower. For every atlas this packs it for the active build
    // target and compares the source textures it binds (their sprites' own
    // textures) with the atlas pages those sprites resolve to, and their GPU
    // sizes. It logs one RPG_SPRITE_ATLAS_EVIDENCE line per atlas for the
    // BACKLOG M7 record and fails if an atlas makes things worse: more pages
    // than sources, no packed sprites, or block-compressed pages.
    public sealed class RpgSpriteAtlasEvidenceTests
    {
        [Test]
        public void EveryAtlasPacksItsSourcesIntoNoMorePagesThanItHasSources()
        {
            string[] atlasPaths = System.IO.Directory
                .EnumerateFiles("Assets/Game", "*.spriteatlasv2", System.IO.SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToArray();
            Assert.That(atlasPaths.Length, Is.GreaterThanOrEqualTo(7), "BACKLOG M7 lists seven atlases.");
            SpriteAtlas[] atlases = atlasPaths.Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>).ToArray();
            for (int i = 0; i < atlases.Length; i++)
                Assert.That(atlases[i], Is.Not.Null, atlasPaths[i]);

            // Every imported sprite under Assets/Game, grouped by its own texture.
            var spritesByTexture = new Dictionary<Texture2D, Sprite[]>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (sprites.Length > 0 && texture != null)
                    spritesByTexture[texture] = sprites;
            }

            SpriteAtlasUtility.PackAtlases(atlases, EditorUserBuildSettings.activeBuildTarget, false);

            long totalSourceBytes = 0, totalPageBytes = 0;
            int totalSources = 0, totalPages = 0;
            for (int i = 0; i < atlases.Length; i++)
            {
                SpriteAtlas atlas = atlases[i];
                Texture2D[] sources = spritesByTexture
                    .Where(pair => pair.Value.Any(atlas.CanBindTo))
                    .Select(pair => pair.Key)
                    .OrderBy(t => t.name, System.StringComparer.Ordinal)
                    .ToArray();
                Assert.That(sources.Length, Is.GreaterThan(0), atlasPaths[i] + " must bind at least one sprite.");
                int boundSprites = sources.Sum(t => spritesByTexture[t].Count(atlas.CanBindTo));

                var packed = new Sprite[atlas.spriteCount];
                int count = atlas.GetSprites(packed);
                Texture2D[] pages;
                try
                {
                    Assert.That(count, Is.GreaterThan(0), atlasPaths[i] + " must hand out packed sprites.");
                    Assert.That(packed.Take(count).All(s => s != null && s.texture != null), Is.True,
                        atlasPaths[i] + ": every packed sprite must resolve to a page.");
                    pages = packed.Take(count).Select(s => s.texture).Distinct()
                        .OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
                }
                finally
                {
                    foreach (Sprite clone in packed)
                        if (clone != null)
                            Object.DestroyImmediate(clone);
                }

                long sourceBytes = sources.Sum(GpuBytes);
                long pageBytes = pages.Sum(GpuBytes);
                totalSources += sources.Length;
                totalPages += pages.Length;
                totalSourceBytes += sourceBytes;
                totalPageBytes += pageBytes;
                Debug.Log($"RPG_SPRITE_ATLAS_EVIDENCE atlas={System.IO.Path.GetFileName(atlasPaths[i])} " +
                    $"sprites={count} bound={boundSprites} sources={sources.Length} pages={pages.Length} " +
                    $"readable={SpriteAtlasImporter.GetAtPath(atlasPaths[i]) is SpriteAtlasImporter importer && importer.textureSettings.readable} " +
                    $"sourceBytes={sourceBytes} pageBytes={pageBytes} " +
                    $"sourceSizes={string.Join(",", sources.Select(t => t.width + "x" + t.height + ":" + t.graphicsFormat))} " +
                    $"pageSizes={string.Join(",", pages.Select(t => t.width + "x" + t.height + ":" + t.graphicsFormat))} " +
                    $"pageNames={string.Join(",", pages.Select(t => t.name))}");

                Assert.That(pages.Length, Is.GreaterThan(0), atlasPaths[i]);
                Assert.That(pages.Length, Is.LessThanOrEqualTo(sources.Length),
                    atlasPaths[i] + " splits its sources over more pages than it started with.");
                // The sheets are imported uncompressed on purpose: block compression
                // shifts colours inside every 4x4 block, which smears 16px pixel art.
                // An atlas with no platform override recompresses them anyway.
                foreach (Texture2D source in sources)
                    Assert.That(GraphicsFormatUtility.IsCompressedFormat(source.graphicsFormat), Is.False,
                        source.name + " must stay an uncompressed pixel-art sheet.");
                foreach (Texture2D page in pages)
                    Assert.That(GraphicsFormatUtility.IsCompressedFormat(page.graphicsFormat), Is.False,
                        atlasPaths[i] + " packs its pixel art into block-compressed " + page.graphicsFormat + ".");
            }
            Debug.Log($"RPG_SPRITE_ATLAS_EVIDENCE total atlases={atlases.Length} sources={totalSources} " +
                $"pages={totalPages} sourceBytes={totalSourceBytes} pageBytes={totalPageBytes}");
        }

        // GPU-side size of the texture as stored (all mips, one copy).
        private static long GpuBytes(Texture2D texture)
        {
            long bytes = 0;
            int width = texture.width, height = texture.height;
            for (int mip = 0; mip < Mathf.Max(1, texture.mipmapCount); mip++)
            {
                bytes += (long)GraphicsFormatUtility.ComputeMipmapSize(width, height, texture.graphicsFormat);
                width = Mathf.Max(1, width / 2);
                height = Mathf.Max(1, height / 2);
            }
            return bytes;
        }
    }
}
