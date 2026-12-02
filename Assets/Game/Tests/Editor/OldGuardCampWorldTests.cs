using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // M03 is a place: the player walks down the camp road onto the tidal
    // flats at dusk, past the old guard's ranks, to Lu Jun's roll table,
    // and the conversation plays there over the camp. The informant is a
    // walk to the ragged tent at the camp's east edge.
    public sealed class OldGuardCampWorldTests
    {
        private static readonly string[] NamedMarkers =
        {
            "camp_road", "player_start", "roll_table", "lu_jun", "crippled_veteran", "carpenter",
            "informant_tent", "informant", "muster_ground", "walkway_end",
        };

        // Where the held camp frames the player in the authored 960x540 view
        // (camera centre CampSceneFocusDrop units below the feet), with margin.
        private static readonly Bounds PlayerBand =
            new Bounds(new Vector3(0f, 60f, 0f), new Vector3(160f, 160f, 1f));

        private GameObject root;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            root = new GameObject("M03 old guard camp probe");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.DestroyImmediate(root);
            SoundwellUiLocalization.SetLanguage(previousLanguage);
        }

        private static RpgStageMap LoadMap()
        {
            RpgStageMap map = RpgStageMap.Load(RpgStageMap.OldGuardCampPath);
            Assert.That(map, Is.Not.Null, "The generated old guard camp map must load from Resources.");
            return map;
        }

        private static IEnumerable<string> AllMarkers()
        {
            foreach (string marker in NamedMarkers)
                yield return marker;
            for (int i = 1; i <= OldGuardCampWorld.RankedVeterans; i++)
                yield return "veteran_" + i;
        }

        [Test]
        public void CampIsAFullScaleMapWithAWalkMaskAndEveryMarker()
        {
            RpgStageMap map = LoadMap();
            Assert.That(map.Width, Is.GreaterThanOrEqualTo(90));
            Assert.That(map.Height, Is.GreaterThanOrEqualTo(60));
            Assert.That(map.HasWalkMask, Is.True);
            foreach (string marker in AllMarkers())
                Assert.That(map.TryGetMarker(marker, out _), Is.True, marker);
            Assert.That(map.TryGetMarker("roll_table", out Vector2Int table), Is.True);
            Assert.That(map.IsBlocked(table.x, table.y), Is.True, "Lu Jun's table is solid.");
        }

        [Test]
        public void EveryMarkerAndBothWalkTargetsAreReachableFromTheCampRoad()
        {
            RpgStageMap map = LoadMap();
            Assert.That(map.TryGetMarker(OldGuardCampWalk.StartMarker, out Vector2Int start), Is.True);
            Assert.That(map.IsBlocked(start.x, start.y), Is.False, "The walk starts on open ground.");
            HashSet<Vector2Int> reached = Reachable(map, start);

            foreach (string marker in AllMarkers())
            {
                Assert.That(map.TryGetMarker(marker, out Vector2Int cell), Is.True, marker);
                bool approach = reached.Contains(cell) ||
                    Neighbours(cell).Any(reached.Contains);
                Assert.That(approach, Is.True, marker + " must be reachable on foot from " +
                    OldGuardCampWalk.StartMarker + ".");
            }

            Assert.That(map.TryGetMarker(OldGuardCampWalk.TableMarker, out Vector2Int table), Is.True);
            Vector2Int front = table + OldGuardCampWalk.TableFrontOffset;
            Assert.That(reached.Contains(front), Is.True,
                "The player can stand in front of Lu Jun's table.");
            Assert.That(map.TryGetMarker(OldGuardCampWalk.InformantTentMarker, out Vector2Int tent), Is.True);
            Assert.That(reached.Contains(tent), Is.True, "The informant's tent door is reachable.");
            Assert.That(map.TryGetMarker(OldGuardCampWorld.LuJunMarker, out Vector2Int luJun), Is.True);
            Assert.That(front.y, Is.LessThan(luJun.y), "The player faces Lu Jun across the table.");
            Assert.That(reached.Count, Is.GreaterThan(2000), "The flats are a place to walk, not a corridor.");
        }

        [Test]
        public void CampBuildsTheRanksNamedCastFireLightAndAmbience()
        {
            NewCanvas("M03 camp probe canvas", out RectTransform view);
            var art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            RpgStageMap map = LoadMap();
            Assert.That(map.TryGetMarker(OldGuardCampWalk.TableMarker, out Vector2Int table), Is.True);
            Vector2Int front = table + OldGuardCampWalk.TableFrontOffset;
            Vector2 playerStage = map.WorldToStage(new Vector2(front.x + 0.5f, front.y + 0.5f));
            Image player = NewImage(view, OldGuardCampWorld.PlayerName, art.FerryGuideIdle, playerStage);
            Image footer = NewImage(view, "M03 objective footer", null, new Vector2(0f, -240f));

            OldGuardCampWorld world = OldGuardCampWorld.Attach(root.transform, view);
            try
            {
                Assert.That(world, Is.Not.Null, "The camp must build from its generated assets.");
                Assert.That(player.canvasRenderer.cull, Is.True, "The player walks in the camp, not on the card.");
                Assert.That(footer.canvasRenderer.cull, Is.False, "UI stays on the canvas.");
                Assert.That(world.MirrorCount, Is.EqualTo(1));
                Assert.That(world.GroundTilemap.GetUsedTilesCount(), Is.GreaterThan(0));

                Assert.That(world.VeteranCount, Is.EqualTo(OldGuardCampWorld.RankedVeterans),
                    "Two dozen veterans stand in three ranks.");
                Assert.That(world.CastCount, Is.GreaterThanOrEqualTo(OldGuardCampWorld.RankedVeterans + 4));
                foreach (string marker in new[]
                         {
                             OldGuardCampWorld.LuJunMarker, OldGuardCampWorld.CrippledVeteranMarker,
                             OldGuardCampWorld.CarpenterMarker, OldGuardCampWorld.InformantMarker,
                         })
                    Assert.That(world.HasCastAt(marker), Is.True, marker);

                Light2D[] lights = world.WorldRoot.GetComponentsInChildren<Light2D>(true);
                Assert.That(lights.Count(l => l.lightType == Light2D.LightType.Global), Is.LessThanOrEqualTo(1));
                Assert.That(world.CookfireLightCount, Is.GreaterThanOrEqualTo(1), "Cookfires light the camp.");
                Assert.That(lights.Count(l => l.transform.parent != null &&
                        l.transform.parent.name == "Old guard camp cookfire glow"),
                    Is.EqualTo(world.CookfireLightCount));
                Assert.That(lights.Count(l => l.lightType == Light2D.LightType.Point),
                    Is.GreaterThan(world.CookfireLightCount), "Braziers and lantern posts glow too.");
                Assert.That(world.AmbienceLoopCount, Is.EqualTo(2), "Surf and wind, and the fires.");

                SpriteRenderer sprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Single(r => r.gameObject.name == "M03 world " + OldGuardCampWorld.PlayerName);
                Assert.That(sprite.transform.localPosition.x, Is.EqualTo(front.x + 0.5f).Within(0.6f));
                SoundwellSmokeHost.CaptureWorldWithCanvas(world, null, "m03-camp-overview");

                world.Dispose();
                Assert.That(player.canvasRenderer.cull, Is.False, "Disposing restores the flat stage.");
            }
            finally
            {
                if (world != null)
                    world.Dispose();
            }
        }

        [Test]
        public void ShoreDuskAmbienceIsAMonoLoop()
        {
            AudioClip clip = RpgAmbience.ShoreDusk(5, 1f);
            try
            {
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.name, Is.EqualTo("Tidal flats at dusk"));
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.frequency, Is.EqualTo(RpgAmbience.SampleRate));
                Assert.That(clip.samples, Is.EqualTo(RpgAmbience.SampleRate));
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void LuJunTalksOnLocationAndTheInformantIsAWalkToHisTent()
        {
            const string walkName = "M03 camp probe walk";
            OldGuardCampWalk walk = null;
            M03LuJunView view = null;
            int arrivals = 0;
            try
            {
                walk = OldGuardCampWalk.BeginToRollTable(root.transform, walkName, () => arrivals++);
                Assert.That(walk, Is.Not.Null, "The camp must build for the walk.");
                OldGuardCampWorld world = walk.World;
                Assert.That(world, Is.Not.Null);
                Assert.That(walk.CanArrive, Is.False, "The walk starts on the camp road.");
                Assert.That(walk.ObjectiveText, Does.Contain("Lu Jun's roll table"));
                Assert.That(world.HostsScene, Is.False);
                SoundwellSmokeHost.CaptureWorldWithCanvas(world, null, "m03-camp-road");

                walk.PlaceAtTarget();
                Assert.That(walk.CanArrive, Is.True);
                Assert.That(walk.ObjectiveText, Does.Contain("Lu Jun's table"));
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(arrivals, Is.EqualTo(1));
                Assert.That(walk.IsHolding, Is.True, "The camp stays on screen for the conversation.");
                Assert.That(world.HostsScene, Is.True);
                walk.FaceMarker(OldGuardCampWorld.LuJunMarker);
                Assert.That(walk.PlayerFacing, Is.EqualTo(RpgHeroFacing.Up),
                    "The player turns to Lu Jun across the table.");
                Vector2 tableStop = walk.WalkerPosition;

                SpriteRenderer playerSprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Single(r => r.gameObject.name == "M03 world " + OldGuardCampWorld.PlayerName);
                Assert.That(playerSprite.gameObject.activeSelf, Is.True);
                Assert.That(playerSprite.transform.localPosition.y - world.CameraFocus.localPosition.y,
                    Is.EqualTo(OldGuardCampWalk.CampSceneFocusDrop).Within(0.001f),
                    "The camera frames the player above the dialogue box with Lu Jun in view.");
                Image objective = root.GetComponentsInChildren<Image>(true)
                    .Single(image => image.gameObject.name == walkName + " objective");
                Assert.That(objective.gameObject.activeSelf, Is.False);

                view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false,
                    _ => Assert.Fail("The informant cannot book passage."), onLocation: true);
                M03LuJunView live = view;
                OldGuardCampWalk held = walk;
                view.InformantWalk = () => held.ContinueToInformant(live.ArriveAtInformant);
                view.InformantLeft = () =>
                {
                    held.PlaceWalker(tableStop);
                    held.FaceMarker(OldGuardCampWorld.LuJunMarker);
                };
                view.Refresh();
                Assert.That(view.OnLocation, Is.True);

                const string canvasName = "M03 Lu Jun camp canvas";
                Transform canvas = root.transform.Find(canvasName);
                Assert.That(canvas, Is.Not.Null);
                AssertTransparent(canvas.Find(canvasName + " backdrop"));
                var authored = (RectTransform)canvas.Find(canvasName + " panel");
                AssertTransparent(authored.Find(canvasName + " paper"));
                Bounds box = AssertDarkPanel(authored, "M03 Lu Jun dialogue box");
                AssertClearOfPlayer(authored, box, view);
                Assert.That(view.InformantButton.gameObject.activeSelf, Is.True);
                Assert.That(view.InformantButton.GetComponentInChildren<Text>().text,
                    Does.Contain("informant's tent"));
                SoundwellSmokeHost.CaptureStoryCanvas(canvas.GetComponent<Canvas>(), "m03-lu-jun-on-location");

                // The optional informant: walk to his tent instead of a button report.
                view.InformantButton.onClick.Invoke();
                Assert.That(view.WalkingToInformant, Is.True);
                Assert.That(view.InformantVisited, Is.False, "Nothing is learned before reaching the tent.");
                Assert.That(canvas.gameObject.activeSelf, Is.False, "The conversation steps aside for the walk.");
                Assert.That(walk.IsHolding, Is.False);
                Assert.That(world.HostsScene, Is.False);
                Assert.That(objective.gameObject.activeSelf, Is.True);
                Assert.That(walk.ObjectiveText, Does.Contain("ragged tent"));
                Assert.That(walk.CanArrive, Is.False);
                view.InformantButton.onClick.Invoke();
                Assert.That(walk.IsHolding, Is.False, "A second press cannot restart the walk.");

                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(view.WalkingToInformant, Is.False);
                Assert.That(view.InformantVisited, Is.True);
                Assert.That(canvas.gameObject.activeSelf, Is.True);
                Assert.That(view.Dialogue.text, Does.Contain("alternate landing lead"));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
                Assert.That(view.RollCallBeat, Is.Zero);
                Assert.That(walk.IsHolding, Is.True);
                Assert.That(world.HostsScene, Is.True);
                AssertClearOfPlayer(authored, box, view);
                SoundwellSmokeHost.CaptureStoryCanvas(canvas.GetComponent<Canvas>(), "m03-informant-on-location");

                view.AdvanceButton.onClick.Invoke();
                Assert.That(walk.WalkerPosition, Is.EqualTo(tableStop), "Back at the table for the roll call.");
                Assert.That(view.InformantButton.gameObject.activeSelf, Is.False);
                Assert.That(view.RollCallBeat, Is.Zero,
                    "Returning from the tent cannot skip the first missing name.");

                for (int beat = 0; beat < 4; beat++)
                    view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
                RectTransform choicePanel = (RectTransform)authored.Find("M03 Lu Jun choice panel");
                Assert.That(choicePanel, Is.Not.Null);
                Assert.That(choicePanel.gameObject.activeSelf, Is.True);
                Bounds column = Relative(authored, choicePanel);
                for (int i = 0; i < 3; i++)
                {
                    Button choice = view.GetChoiceButton(i);
                    Assert.That(choice.gameObject.activeSelf, Is.True);
                    Bounds bounds = Relative(authored, choice.transform);
                    Assert.That(ContainsXY(column, bounds), Is.True,
                        "Answer " + i + " sits in the choice column.");
                    Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(box.max.y - 1f),
                        "Answers stay above the dialogue box.");
                }
                Assert.That(view.GetChoiceButton(3).gameObject.activeSelf, Is.False);
                AssertClearOfPlayer(authored, box, view);
                SoundwellSmokeHost.CaptureStoryCanvas(canvas.GetComponent<Canvas>(), "m03-lu-jun-on-location-choices");
            }
            finally
            {
                view?.Dispose();
                if (walk != null)
                    walk.Release();
            }
        }

        [Test]
        public void DefaultLuJunLayoutKeepsItsPaperCard()
        {
            var view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false, _ => { });
            try
            {
                Assert.That(view.OnLocation, Is.False);
                const string canvasName = "M03 Lu Jun camp canvas";
                Transform canvas = root.transform.Find(canvasName);
                Assert.That(canvas.Find(canvasName + " backdrop").GetComponent<Image>().color.a,
                    Is.GreaterThan(0.9f));
                Assert.That(canvas.Find(canvasName + " panel").Find(canvasName + " paper")
                    .GetComponent<Image>().color.a, Is.GreaterThan(0.9f));
                Assert.That(root.GetComponentsInChildren<Transform>(true)
                    .Any(t => t.name.EndsWith(" dialogue box")), Is.False);
                Assert.That(((RectTransform)view.AdvanceButton.transform).anchoredPosition,
                    Is.EqualTo(new Vector2(210f, -238f)));
                Assert.That(view.InformantButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo("Ask the miner informant"));
                view.InformantWalk = () =>
                {
                    Assert.Fail("The card never walks.");
                    return true;
                };
                view.InformantButton.onClick.Invoke();
                Assert.That(view.InformantVisited, Is.True, "On the card the button asks directly.");
            }
            finally
            {
                view.Dispose();
            }
        }

        // ------------------------------------------------------------ helpers

        private static HashSet<Vector2Int> Reachable(RpgStageMap map, Vector2Int start)
        {
            var seen = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int next in Neighbours(cell))
                    if (!map.IsBlocked(next.x, next.y) && seen.Add(next))
                        queue.Enqueue(next);
            }
            return seen;
        }

        private static IEnumerable<Vector2Int> Neighbours(Vector2Int cell)
        {
            yield return cell + Vector2Int.right;
            yield return cell + Vector2Int.left;
            yield return cell + Vector2Int.up;
            yield return cell + Vector2Int.down;
        }

        private static void AssertTransparent(Transform panel)
        {
            Assert.That(panel, Is.Not.Null);
            Image image = panel.GetComponent<Image>();
            Assert.That(image.color.a, Is.EqualTo(0f), panel.name + " must let the camp show through.");
            Assert.That(image.raycastTarget, Is.False, panel.name);
        }

        private static Bounds AssertDarkPanel(RectTransform authored, string boxName)
        {
            Transform box = authored.Find(boxName);
            Assert.That(box, Is.Not.Null, boxName);
            Image fill = box.Find(boxName + " fill").GetComponent<Image>();
            Assert.That(fill.color.grayscale, Is.LessThan(0.15f), "The dialogue box is dark.");
            Assert.That(fill.color.a, Is.GreaterThan(0.8f));
            Bounds bounds = Relative(authored, box);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(-270f), "The box stays on screen.");
            Assert.That(bounds.max.y, Is.LessThan(PlayerBand.min.y), "The box stays below the player.");
            return bounds;
        }

        // Nothing interactive or written covers the band where the player stands.
        private static void AssertClearOfPlayer(RectTransform authored, Bounds box, M03LuJunView view)
        {
            var parts = new List<Transform>
            {
                view.Dialogue.transform, view.AdvanceButton.transform, view.InformantButton.transform,
            };
            if (view.StageIcon != null)
                parts.Add(view.StageIcon.transform);
            for (int i = 0; i < 5; i++)
                parts.Add(view.GetChoiceButton(i).transform);
            foreach (Transform part in parts)
            {
                if (!part.gameObject.activeInHierarchy)
                    continue;
                Bounds bounds = Relative(authored, part);
                Assert.That(bounds.Intersects(PlayerBand), Is.False, part.name + " covers the player.");
            }
            foreach (Transform part in new[] { view.Dialogue.transform, view.AdvanceButton.transform })
                if (part.gameObject.activeInHierarchy)
                {
                    Bounds bounds = Relative(authored, part);
                    Assert.That(box.Contains(new Vector3(bounds.center.x, bounds.center.y, 0f)), Is.True,
                        part.name + " belongs in the dialogue box.");
                }
        }

        private static bool ContainsXY(Bounds outer, Bounds inner) =>
            inner.min.x >= outer.min.x - 0.01f && inner.max.x <= outer.max.x + 0.01f &&
            inner.min.y >= outer.min.y - 0.01f && inner.max.y <= outer.max.y + 0.01f;

        private static Bounds Relative(RectTransform authored, Transform part)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(authored, part);
            bounds.center = new Vector3(bounds.center.x, bounds.center.y, 0f);
            bounds.size = new Vector3(bounds.size.x, bounds.size.y, 1f);
            return bounds;
        }

        private Canvas NewCanvas(string name, out RectTransform view)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var viewObject = new GameObject(name + " authored view", typeof(RectTransform));
            viewObject.transform.SetParent(canvas.transform, false);
            view = (RectTransform)viewObject.transform;
            return canvas;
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
