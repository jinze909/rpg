using System.Collections;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // The S00 tile-map world is presentation for WhitewaterPrelude. These
    // checks pin the one stage-to-world mapping to the authored stations, so
    // every place the prologue lets the player reach is solid footing and
    // every actor that belongs in the river is in the river.
    public sealed class WhitewaterCrossingWorldTests
    {
        // Mirrors WhitewaterPrelude's private stage constants.
        private const float WalkMinX = -325f, WalkMaxX = 275f, WalkReachY = 43f, LaneY = 12f;
        private const float ClampX = 178f, BridgePostX = ClampX + 30f, FarBankLookoutX = 75f;
        private const float EvacueeStartX = -72f, EvacueeSafeX = -265f;

        private static RpgStageMap LoadMap()
        {
            RpgStageMap map = RpgStageMap.LoadDefault();
            Assert.That(map, Is.Not.Null, "The generated crossing map must load from Resources.");
            return map;
        }

        private static Vector2Int Cell(RpgStageMap map, Vector2 stage)
        {
            Vector2 world = map.StageToWorld(stage);
            return new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
        }

        [Test]
        public void CrossingMapIsAFullScaleRegionAroundTheBridge()
        {
            RpgStageMap map = LoadMap();
            Assert.That(map.Width, Is.GreaterThanOrEqualTo(96));
            Assert.That(map.Height, Is.GreaterThanOrEqualTo(60));
            Assert.That(map.RiverX1 - map.RiverX0, Is.GreaterThanOrEqualTo(20),
                "The river must read as a river, not a ditch.");
            // The stage's x = 0 is the boundary between the far span that
            // sinks and the near span that holds.
            Assert.That(map.StageToWorld(new Vector2(0f, LaneY)).x, Is.EqualTo(map.FarSpanSplitX).Within(0.001f));
        }

        [Test]
        public void EveryReachableStagePointIsSolidFooting()
        {
            RpgStageMap map = LoadMap();
            for (float x = WalkMinX; x <= WalkMaxX; x += 5f)
                foreach (float y in new[] { -WalkReachY, 0f, WalkReachY })
                {
                    Vector2 world = map.StageToWorld(new Vector2(x, LaneY + y));
                    Assert.That(map.IsWalkableSurface(world), Is.True,
                        $"Stage ({x}, {y}) maps to {world}, which is open water.");
                }
            foreach (float station in new[] { ClampX, BridgePostX, FarBankLookoutX, EvacueeStartX, EvacueeSafeX, 60f, -70f })
            {
                Vector2Int cell = Cell(map, new Vector2(station, LaneY));
                Assert.That(map.IsBridge(cell.x, cell.y) || !map.IsWater(cell.x, cell.y), Is.True,
                    $"Station x={station} must stand on the deck or the bank.");
            }
        }

        [Test]
        public void RiverActorsAreInOpenWater()
        {
            RpgStageMap map = LoadMap();
            // Han Qiao is swept along the upstream side of the deck, and the
            // last boat waits in open water north of the near landing.
            foreach (Vector2 stage in new[] { new Vector2(-70f, 92f), new Vector2(110f, 96f), new Vector2(295f, 91f) })
            {
                Vector2Int cell = Cell(map, stage);
                Assert.That(map.IsWater(cell.x, cell.y) && !map.IsBridge(cell.x, cell.y), Is.True,
                    $"Stage {stage} maps to cell {cell}, which must be open water.");
            }
            // The far-bank lanterns stand on the bank, not in the river.
            foreach (Vector2 stage in new[] { new Vector2(-293f, 90f), new Vector2(-256f, 90f) })
            {
                Vector2Int cell = Cell(map, stage);
                Assert.That(map.IsWater(cell.x, cell.y), Is.False, $"Lantern {stage} must be on land.");
            }
        }

        [Test]
        public void GeneratedSheetHasEverySpriteTheMapUses()
        {
            RpgStageMap map = LoadMap();
            var texture = Resources.Load<Texture2D>("World/Whitewater/whitewater_night");
            Assert.That(texture, Is.Not.Null);
            Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(texture.mipmapCount, Is.EqualTo(1));
            var canvas = new GameObject("World sheet probe");
            WhitewaterCrossingWorld world = null;
            try
            {
                world = WhitewaterCrossingWorld.Attach(canvas.transform, null);
                Assert.That(world, Is.Not.Null);
                Assert.That(world.GroundTilemap.GetUsedTilesCount(), Is.GreaterThan(0));
                Assert.That(world.GroundTilemap.cellBounds.size.x, Is.EqualTo(map.Width));
                Assert.That(world.GroundTilemap.cellBounds.size.y, Is.EqualTo(map.Height));
                Assert.That(world.NearSpanTilemap.GetUsedTilesCount(), Is.GreaterThan(0));
                Assert.That(world.FarSpanTilemap.GetUsedTilesCount(), Is.GreaterThan(0));
                int props = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Count(r => r.gameObject.name.StartsWith("Whitewater prop "));
                Assert.That(props, Is.GreaterThan(100), "The banks need real set dressing.");
                Assert.That(world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.gameObject.name.StartsWith("Whitewater prop ")).All(r => r.sprite != null), Is.True);
                var lights = world.WorldRoot.GetComponentsInChildren<Light2D>(true);
                // The world brings the moon unless the scene already has a global light.
                Assert.That(lights.Count(l => l.lightType == Light2D.LightType.Global), Is.LessThanOrEqualTo(1));
                Assert.That(Object.FindObjectsByType<Light2D>()
                    .Count(l => l.isActiveAndEnabled && l.lightType == Light2D.LightType.Global), Is.EqualTo(1));
                Assert.That(lights.Count(l => l.lightType == Light2D.LightType.Point), Is.GreaterThan(4));
                Assert.That(world.AmbienceLoopCount, Is.EqualTo(2), "River and brazier ambience.");
                Assert.That(world.WorldRoot.GetComponentsInChildren<AudioSource>(true)
                    .All(source => source.loop && source.clip != null && !source.playOnAwake), Is.True);
            }
            finally
            {
                // OnDestroy does not run in edit mode; release tiles and sprites.
                if (world != null)
                    world.Dispose();
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void AuthoredWhitewaterBrazierRendersLiveSmokeAboveTheProp()
        {
            var root = new GameObject("Whitewater smoke render test");
            // The runtime smoke director is a separate root. Parenting the world
            // under the test director makes the recursion guard reject every prop.
            var smokeRoot = new GameObject("Whitewater smoke director test");
            WhitewaterCrossingWorld world = null;
            try
            {
                world = WhitewaterCrossingWorld.Attach(root.transform, null);
                Assert.That(world, Is.Not.Null);
                var props = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.gameObject.name == "Whitewater prop brazier").ToArray();
                Assert.That(props, Is.Not.Empty, "Exercise the authored prologue scene.");
                var emitter = smokeRoot.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
                var scan = typeof(RpgLiveChimneyAndBrazierSmokePlumesOverhaul).GetMethod(
                    "ScanSceneForSmokeSources", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(scan, Is.Not.Null);
                scan.Invoke(emitter, null);
                Assert.That(emitter.ActiveEmitterCount, Is.GreaterThan(0),
                    "The real scanner, not a hand-planted emitter, must find an authored source.");
                emitter.AdvancePlumes(0.75f);
                var puffs = emitter.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.enabled && r.color.a > 0.15f).ToArray();
                var source = props.FirstOrDefault(prop => puffs.Any(puff =>
                    Mathf.Abs(puff.transform.position.x - prop.transform.position.x) < 0.6f &&
                    puff.transform.position.y > prop.transform.position.y &&
                    puff.transform.position.y < prop.transform.position.y + 2.8f));
                Assert.That(source, Is.Not.Null, "A visible puff must rise from a real brazier.");
                Assert.That(puffs.Any(puff =>
                    (world.WorldCamera.cullingMask & (1 << puff.gameObject.layer)) != 0), Is.True);

                // Keep the real scene camera and geometry identical for the
                // active and control frames, framing the same fire prop.
                void FrameBrazier(int width, int height)
                {
                    Vector3 p = source.transform.position;
                    var camera = world.WorldCamera;
                    camera.transform.position = new Vector3(p.x, p.y + 0.8f, camera.transform.position.z);
                }

                RpgFrameCapture.CaptureWorldWithCanvas(world, null,
                    "s00-whitewater-authored-brazier-smoke", 960, 540, FrameBrazier);
                emitter.SetCombatPaused(true);
                Assert.That(puffs.All(puff => !puff.enabled), Is.True);
                RpgFrameCapture.CaptureWorldWithCanvas(world, null,
                    "s00-whitewater-authored-brazier-smoke-control", 960, 540, FrameBrazier);
            }
            finally
            {
                world?.Dispose();
                Object.DestroyImmediate(smokeRoot);
                Object.DestroyImmediate(root);
                RpgLiveChimneyAndBrazierSmokePlumesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void WorldEscortLabelCounterScalesForPhonePortraitAndRestoresLandscape()
        {
            var root = new GameObject("S00 world label portrait scale test");
            var canvas = new GameObject("S00 world label source canvas",
                typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            WhitewaterCrossingWorld world = null;
            try
            {
                var art = RpgPixelArtManifest.LoadDefault();
                Assert.That(art, Is.Not.Null);
                Image evacuee = NewImage(canvas.transform, "S00 last evacuee",
                    art.FerryGuideIdle, new Vector2(-72f, 12f));
                var sourceObject = new GameObject("S00 evacuee escort status",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                sourceObject.transform.SetParent(evacuee.transform, false);
                Text source = sourceObject.GetComponent<Text>();
                source.font = RpgUiLocalization.PresentationFont(source.font);
                source.text = "跟随队伍";
                source.alignment = TextAnchor.MiddleCenter;
                source.raycastTarget = false;

                world = WhitewaterCrossingWorld.Attach(root.transform, canvas);
                Assert.That(world, Is.Not.Null);
                world.Sync();
                Transform labels = world.WorldRoot.Find("S00 Whitewater world labels");
                Assert.That(labels, Is.Not.Null);
                Text escort = labels.GetComponentInChildren<Text>(true);
                Assert.That(escort, Is.Not.Null);
                Assert.That(escort.gameObject.name, Is.EqualTo("S00 world escort status"));

                var applyScale = typeof(WhitewaterCrossingWorld).GetMethod("ApplyLabelCanvasScale",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(applyScale, Is.Not.Null);
                Assert.That(applyScale.Invoke(world, new object[] { 320, 800 }),
                    Is.EqualTo(3f).Within(0.001f));
                Assert.That(labels.localScale.x, Is.EqualTo(3f / 40f).Within(0.0001f));
                Assert.That(labels.localScale.y, Is.EqualTo(3f / 40f).Within(0.0001f));
                Assert.That(escort.fontSize, Is.EqualTo(14));

                Assert.That(applyScale.Invoke(world, new object[] { 960, 540 }),
                    Is.EqualTo(1f).Within(0.001f));
                Assert.That(labels.localScale.x, Is.EqualTo(1f / 40f).Within(0.0001f));
                Assert.That(labels.localScale.y, Is.EqualTo(1f / 40f).Within(0.0001f));
            }
            finally
            {
                world?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldMirrorsStageActorsAndHidesTheFlatStage()
        {
            var root = new GameObject("World mirror probe");
            WhitewaterCrossingWorld world = null;
            try
            {
                var canvas = new GameObject("S00 Whitewater playable canvas", typeof(RectTransform), typeof(Canvas))
                    .GetComponent<Canvas>();
                canvas.transform.SetParent(root.transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var art = RpgPixelArtManifest.LoadDefault();
                Assert.That(art, Is.Not.Null);
                Image water = NewImage(canvas.transform, "S00 ferry water", art.HarborTiles[0], Vector2.zero);
                Image player = NewImage(canvas.transform, "S00 player", art.FerryGuideIdle, new Vector2(178f, 12f));
                Image menu = NewImage(canvas.transform, "S00 dialogue box", null, new Vector2(0f, -112f));

                world = WhitewaterCrossingWorld.Attach(root.transform, canvas);
                Assert.That(world, Is.Not.Null);
                Assert.That(water.canvasRenderer.cull, Is.True, "The flat water must give way to the tile map.");
                Assert.That(player.canvasRenderer.cull, Is.True, "The flat actor is replaced by its world sprite.");
                Assert.That(menu.canvasRenderer.cull, Is.False, "Dialogue UI stays on the canvas.");
                Assert.That(world.MirrorCount, Is.EqualTo(1));
                var sprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Single(r => r.gameObject.name == "S00 world S00 player");
                Assert.That(sprite.sprite, Is.SameAs(art.FerryGuideIdle));
                Vector2 expected = world.Map.StageToWorld(new Vector2(178f, 12f));
                Vector3 local = sprite.transform.localPosition;
                Assert.That(local.x, Is.EqualTo(expected.x).Within(0.6f));
                Assert.That(local.y, Is.EqualTo(expected.y).Within(1.6f));

                // The actor walks; the mirror and camera focus follow.
                player.rectTransform.anchoredPosition = new Vector2(-200f, 30f);
                player.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                world.Sync();
                Vector2 moved = world.Map.StageToWorld(new Vector2(-200f, 30f));
                Assert.That(sprite.transform.localPosition.x, Is.EqualTo(moved.x).Within(0.6f));
                Assert.That(sprite.flipX, Is.True);
                Assert.That(world.CameraFocus.localPosition.x, Is.EqualTo(sprite.transform.localPosition.x).Within(0.01f));

                // A hidden stage actor hides its world sprite too.
                player.gameObject.SetActive(false);
                world.Sync();
                Assert.That(sprite.gameObject.activeSelf, Is.False);

                Assert.That(world.WorldCamera.orthographic, Is.True);
                Assert.That(world.WorldCamera.GetComponent<PixelPerfectCamera>(), Is.Not.Null);
                Assert.That(world.CameraRig.VirtualCamera, Is.Not.Null);

                player.gameObject.SetActive(true);
                player.rectTransform.anchoredPosition = new Vector2(40f, 12f);
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "s00-world-bridge-overview");

                // Disposing restores the flat stage it had hidden.
                world.Dispose();
                Assert.That(water.canvasRenderer.cull, Is.False);
            }
            finally
            {
                if (world != null)
                    world.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator LivePrologueRendersTheWorldBehindItsDialogue()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            WhitewaterPrelude prelude = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 5f;
                var entrance = Object.FindAnyObjectByType<RpgTitleEntrance>();
                while (entrance == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    entrance = Object.FindAnyObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entrance, Is.Not.Null);
                entrance.OpenPrelude();
                yield return null;
                prelude = entrance.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(prelude, Is.Not.Null);
                WhitewaterCrossingWorld world = prelude.CrossingWorld;
                Assert.That(world, Is.Not.Null, "The live prologue must build its tile-map world.");
                Assert.That(world.WorldCamera.depth, Is.GreaterThan(
                    Camera.main != null ? Camera.main.depth : float.MinValue));
                for (int i = 0; i < 3; i++)
                    yield return null;
                RpgFrameCapture.CaptureWhitewater(prelude, "s00-world-roll-call");
                // The same moment on other screen shapes: the whole stage
                // stays on screen at full size, the extra room goes to the
                // sides (21:9) or above and below (16:10, 4:3).
                foreach (var shape in RpgFrameCapture.ScreenShapes)
                {
                    prelude.LayoutForAspect((float)shape.Width / shape.Height);
                    RpgFrameCapture.CaptureWhitewaterAt(prelude, "s00-world-roll-call-" + shape.Name,
                        shape.Width, shape.Height);
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        var pager = prelude.GetComponentsInChildren<RpgDialoguePager>(false)
                            .FirstOrDefault(p => p.PageCount > 0 && p.PageText != null);
                        Assert.That(pager, Is.Not.Null, "The resized roll call keeps a live dialogue page.");
                        string rendered = pager.PageText.text;
                        int page = pager.PageIndex;
                        pager.RevealPage();
                        Assert.That(rendered, Is.Not.Empty, "Evidence must include the roll-call text.");
                        Assert.That(rendered, Is.EqualTo(pager.PageText.text),
                            "Capture must finish the current page without advancing it: " + shape.Name);
                        Assert.That(pager.PageIndex, Is.EqualTo(page));
                        var namePlate = prelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 speaker plate") as RectTransform;
                        Assert.That(namePlate, Is.Not.Null);
                        RectTransform body = pager.PageText.rectTransform;
                        float bodyTop = body.anchoredPosition.y + body.rect.yMax;
                        float plateBottom = namePlate.anchoredPosition.y + namePlate.rect.yMin;
                        Assert.That(plateBottom - bodyTop, Is.GreaterThanOrEqualTo(6f),
                            "Speaker plate must clear the first line including its outline: " + shape.Name);
                    }
                }
                prelude.LayoutForAspect(0f);

                Click(prelude, "S00 choice 0"); // answer the roll call
                Click(prelude, "S00 choice 0"); // ask about the wrench
                Assert.That(prelude.Phase, Is.EqualTo(1));
                var walker = typeof(WhitewaterPrelude).GetField("walker",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(walker, Is.Not.Null);
                foreach (var stop in new[] { (new Vector2(-60f, 0f), "s00-world-mid-bridge"),
                                             (new Vector2(150f, 10f), "s00-world-near-clamp") })
                {
                    walker.SetValue(prelude, stop.Item1);
                    for (int i = 0; i < 4; i++)
                        yield return null;
                    Vector2 feet = world.Map.StageToWorld(new Vector2(stop.Item1.x, LaneY + stop.Item1.y));
                    Vector3 local = world.PlayerWorldPosition - world.WorldRoot.position;
                    Assert.That(local.x, Is.EqualTo(feet.x).Within(0.6f),
                        "The world player must stand where the prologue's walker is.");
                    RpgFrameCapture.CaptureWhitewater(prelude, stop.Item2);
                }
            }
            finally
            {
                if (prelude != null)
                    prelude.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
            yield return new ExitPlayMode();
        }

        private static void Click(WhitewaterPrelude prelude, string name)
        {
            prelude.GetComponentsInChildren<Button>(true)
                .Single(button => button.gameObject.name == name).onClick.Invoke();
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = new Vector2(32f, 48f);
            return image;
        }
    }
}
