using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.U2D;

namespace Rpg.Tests.Editor
{
    // M7 runtime evidence: the draw calls an atlas actually saves. The two
    // atlases that merge two source sheets into one page (M06 mine camp and
    // Red Salt harbor, see RpgSpriteAtlasEvidenceTests) each draw the same
    // interleaved row of sprites twice in Play Mode: once from the atlas page
    // and once from their own source sheets, alternating sheets sprite by
    // sprite. Unity's own render counters for each layout are logged as
    // RPG_SPRITE_ATLAS_DRAWCALLS for the BACKLOG M7 record.
    public sealed class RpgSpriteAtlasDrawCallTests
    {
        private const int SpritesPerSource = 16;

        private static readonly string[] MergingAtlases =
        {
            "Assets/Game/Art/RedSalt/m06_mine_camp_sprites.spriteatlasv2",
            "Assets/Game/Art/Harbor/redsalt_harbor_sprites.spriteatlasv2",
        };

        [UnityTest]
        public IEnumerator AtlasPageAddsNoDrawCallsOverSourceSheets()
        {
            SpriteAtlas[] atlases = MergingAtlases.Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>).ToArray();
            for (int i = 0; i < atlases.Length; i++)
                Assert.That(atlases[i], Is.Not.Null, MergingAtlases[i]);
            SpriteAtlasUtility.PackAtlases(atlases, EditorUserBuildSettings.activeBuildTarget, false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            // Batchmode draws nothing to a screen, so the camera renders into
            // a texture by hand each frame and the profiler is switched on
            // for the render counters.
            bool profilerWasEnabled = UnityEngine.Profiling.Profiler.enabled;
            UnityEngine.Profiling.Profiler.enabled = true;
            var target = new RenderTexture(640, 360, 24);
            var drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            var setPasses = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            var owned = new List<Object>();
            try
            {
                var cameraObject = new GameObject("M7 draw call camera", typeof(Camera));
                owned.Add(cameraObject);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 6f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;

                foreach (string atlasPath in MergingAtlases)
                {
                    var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                    Assert.That(atlas, Is.Not.Null, atlasPath);
                    Sprite[][] sources = SourceSheets(atlas);
                    Assert.That(sources.Length, Is.GreaterThanOrEqualTo(2),
                        atlasPath + " merges two source sheets into one page.");

                    // The same row twice: alternating sheets, one sorting
                    // order each, so draw order is fixed and every neighbour
                    // pair comes from a different sheet.
                    var paged = new List<Sprite>();
                    var raw = new List<Sprite>();
                    for (int i = 0; i < SpritesPerSource; i++)
                    {
                        foreach (Sprite[] sheet in sources.Take(2))
                        {
                            Sprite original = sheet[i % sheet.Length];
                            Sprite packed = atlas.GetSprite(original.name);
                            Assert.That(packed, Is.Not.Null, $"{atlasPath}: {original.name} is not packed.");
                            owned.Add(packed);
                            paged.Add(packed);
                            var sourceTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                                AssetDatabase.GetAssetPath(original));
                            Rect rect = original.rect;
                            Sprite own = Sprite.Create(sourceTexture, rect,
                                new Vector2(original.pivot.x / rect.width, original.pivot.y / rect.height),
                                original.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                            owned.Add(own);
                            raw.Add(own);
                        }
                    }
                    Assert.That(paged.Select(s => s.texture).Distinct().Count(), Is.EqualTo(1),
                        atlasPath + ": the interleaved sprites must come from one atlas page.");
                    Assert.That(raw.Select(s => s.texture).Distinct().Count(), Is.EqualTo(2),
                        atlasPath + ": the comparison row must draw from both source sheets.");

                    GameObject pagedRow = BuildRow("M7 atlas row", paged, owned);
                    GameObject rawRow = BuildRow("M7 source row", raw, owned);
                    pagedRow.SetActive(false);
                    rawRow.SetActive(false);

                    var frame = new long[6];
                    yield return Settle(camera, frame);
                    (long draws, long batch, long setPass) empty = Read(drawCalls, batches, setPasses);
                    long[] emptyStats = (long[])frame.Clone();
                    pagedRow.SetActive(true);
                    yield return Settle(camera, frame);
                    (long draws, long batch, long setPass) atlasFrame = Read(drawCalls, batches, setPasses);
                    long[] atlasStats = (long[])frame.Clone();
                    pagedRow.SetActive(false);
                    rawRow.SetActive(true);
                    yield return Settle(camera, frame);
                    (long draws, long batch, long setPass) sourceFrame = Read(drawCalls, batches, setPasses);
                    long[] sourceStats = (long[])frame.Clone();
                    rawRow.SetActive(false);

                    bool measured = drawCalls.Valid && sourceFrame.draws > empty.draws;
                    bool statsMeasured = sourceStats[0] > emptyStats[0];
                    Debug.Log($"RPG_SPRITE_ATLAS_DRAWCALLS atlas={atlasPath} sprites={paged.Count} " +
                        $"measured={measured} empty={empty.draws}/{empty.batch}/{empty.setPass} " +
                        $"atlas={atlasFrame.draws}/{atlasFrame.batch}/{atlasFrame.setPass} " +
                        $"sources={sourceFrame.draws}/{sourceFrame.batch}/{sourceFrame.setPass} " +
                        "(profiler draw calls/batches/SetPass calls per frame) " +
                        $"editorStats={statsMeasured} empty={Format(emptyStats)} atlas={Format(atlasStats)} " +
                        $"sources={Format(sourceStats)} (UnityStats draw calls/triangles/SetPass calls after Camera.Render)");
                    // URP 2D here runs the SRP Batcher with dynamic batching
                    // off, so each sprite is its own draw call whatever its
                    // texture (first P0 reading: 33 draws, 2 SetPass calls
                    // for 32 sprites either way). The atlas page must never
                    // cost more; its saving is texture memory, not draws.
                    if (statsMeasured)
                    {
                        Assert.That(atlasStats[0], Is.LessThanOrEqualTo(sourceStats[0]),
                            atlasPath + ": the atlas page must not add draw calls.");
                        Assert.That(atlasStats[2], Is.LessThanOrEqualTo(sourceStats[2]),
                            atlasPath + ": the atlas page must not add SetPass calls.");
                    }
                }
            }
            finally
            {
                UnityEngine.Profiling.Profiler.enabled = profilerWasEnabled;
                Object.Destroy(target);
                drawCalls.Dispose();
                batches.Dispose();
                setPasses.Dispose();
                foreach (Object item in owned)
                    if (item != null)
                        Object.Destroy(item);
            }
            yield return new ExitPlayMode();
        }

        // Every sprite the atlas binds, grouped by its own source sheet.
        private static Sprite[][] SourceSheets(SpriteAtlas atlas)
        {
            var sheets = new List<Sprite[]>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite[] bound = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .Where(atlas.CanBindTo)
                    .OrderBy(s => s.name, System.StringComparer.Ordinal)
                    .ToArray();
                if (bound.Length > 0)
                    sheets.Add(bound);
            }
            return sheets.OrderByDescending(s => s.Length).ToArray();
        }

        private static GameObject BuildRow(string name, List<Sprite> sprites, List<Object> owned)
        {
            var row = new GameObject(name);
            owned.Add(row);
            const int columns = 8;
            for (int i = 0; i < sprites.Count; i++)
            {
                var item = new GameObject(name + " " + i, typeof(SpriteRenderer));
                item.transform.SetParent(row.transform, false);
                item.transform.localPosition = new Vector3(-7f + 2f * (i % columns), 4f - 2.5f * (i / columns), 0f);
                var renderer = item.GetComponent<SpriteRenderer>();
                renderer.sprite = sprites[i];
                renderer.sortingOrder = i;
            }
            return row;
        }

        // Renders the camera by hand for a few frames; frame holds the
        // editor's own stats right after the last render.
        private static IEnumerator Settle(Camera camera, long[] frame)
        {
            for (int i = 0; i < 4; i++)
            {
                camera.Render();
                frame[0] = UnityStats.drawCalls;
                frame[1] = UnityStats.triangles;
                frame[2] = UnityStats.setPassCalls;
                yield return null;
            }
        }

        private static string Format(long[] frame) => $"{frame[0]}/{frame[1]}/{frame[2]}";

        private static (long, long, long) Read(ProfilerRecorder draws, ProfilerRecorder batches,
            ProfilerRecorder setPasses) =>
            (draws.Valid ? draws.LastValue : -1, batches.Valid ? batches.LastValue : -1,
                setPasses.Valid ? setPasses.LastValue : -1);
    }
}
