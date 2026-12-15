using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // M03 is a place: the player walks down the camp road onto the tidal
    // flats at dusk and takes their place at the end of the old guard's
    // front rank before Lu Jun's roll table; the conversation plays there
    // over the camp, with the whole roll call in view. The informant is a
    // walk to the ragged tent at the camp's east edge.
    public sealed class OldGuardCampWorldTests
    {
        private static readonly string[] NamedMarkers =
        {
            "camp_road", "player_start", "roll_table", "roll_call_place", "lu_jun", "crippled_veteran",
            "carpenter", "informant_tent", "informant", "muster_ground", "walkway_end",
        };

        // People stand on their cells; the walk mask keeps the player out of them.
        private static readonly string[] NamedCast =
        {
            OldGuardCampWorld.LuJunMarker, OldGuardCampWorld.CrippledVeteranMarker,
            OldGuardCampWorld.CarpenterMarker, OldGuardCampWorld.InformantMarker,
        };

        // The world camera shows 320x180 pixels at 16 PPU on the authored
        // 960x540 view: 48 authored px per world unit (as in the capture).
        private const float AuthoredPerUnit = RpgUiTheme.ReferenceHeight /
            ((float)RpgCameraRig.ReferenceHeight / RpgCameraRig.PixelsPerUnit);
        private const int MaxChoices = 5;

        private GameObject root;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M03 old guard camp probe");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        private static RpgStageMap LoadMap()
        {
            RpgStageMap map = RpgStageMap.Load(RpgStageMap.OldGuardCampPath);
            Assert.That(map, Is.Not.Null, "The generated old guard camp map must load from Resources.");
            return map;
        }

        private static IEnumerable<string> Veterans()
        {
            for (int i = 1; i <= OldGuardCampWorld.RankedVeterans; i++)
                yield return "veteran_" + i;
        }

        private static IEnumerable<string> AllMarkers() => NamedMarkers.Concat(Veterans());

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
        public void EveryMarkerIsReachableAndThePlayerCannotWalkThroughTheCast()
        {
            RpgStageMap map = LoadMap();
            Assert.That(map.TryGetMarker(OldGuardCampWalk.StartMarker, out Vector2Int start), Is.True);
            Assert.That(map.IsBlocked(start.x, start.y), Is.False, "The walk starts on open ground.");
            HashSet<Vector2Int> reached = Reachable(map, start);
            var ranks = new HashSet<Vector2Int>(Veterans().Select(name => Marker(map, name)));

            foreach (string name in NamedCast.Concat(Veterans()))
            {
                Vector2Int cell = Marker(map, name);
                Assert.That(map.IsBlocked(cell.x, cell.y), Is.True, name + " is a person, not open ground.");
            }

            foreach (string marker in AllMarkers())
            {
                Vector2Int cell = Marker(map, marker);
                // A ranked veteran inside the formation is approached through
                // the formation: some veteran of it has open ground beside them.
                IEnumerable<Vector2Int> body = ranks.Contains(cell)
                    ? (IEnumerable<Vector2Int>)Formation(cell, ranks) : new[] { cell };
                bool approach = reached.Contains(cell) ||
                    body.SelectMany(c => Neighbours(c)).Any(c => reached.Contains(c)) ||
                    (marker == OldGuardCampWalk.TableMarker &&
                     Enumerable.Range(-1, 3).Select(dx => cell + new Vector2Int(dx, 0))
                         .SelectMany(c => Neighbours(c)).Any(c => reached.Contains(c)));
                Assert.That(approach, Is.True, marker + " must be reachable on foot from " +
                    OldGuardCampWalk.StartMarker + ".");
            }

            Vector2Int place = Marker(map, OldGuardCampWalk.RollCallMarker);
            Assert.That(reached.Contains(place), Is.True, "The player can take their place in the front rank.");
            Vector2Int tent = Marker(map, OldGuardCampWalk.InformantTentMarker);
            Assert.That(reached.Contains(tent), Is.True, "The informant's tent door is reachable.");
            Vector2Int luJun = Marker(map, OldGuardCampWorld.LuJunMarker);
            Assert.That(place.y, Is.LessThan(luJun.y), "The player faces Lu Jun across the table.");
            Assert.That(ranks.Any(cell => cell.y == place.y && Mathf.Abs(cell.x - place.x) == 1), Is.True,
                "The player stands beside a veteran of the front rank.");
            Assert.That(reached.Count, Is.GreaterThan(2000), "The flats are a place to walk, not a corridor.");
        }

        [Test]
        public void CampBuildsTheRanksNamedCastFireLightAndAmbience()
        {
            NewCanvas("M03 camp probe canvas", out RectTransform view);
            var art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            RpgStageMap map = LoadMap();
            Vector2Int place = Marker(map, OldGuardCampWalk.RollCallMarker);
            Vector2 playerStage = map.WorldToStage(new Vector2(place.x + 0.5f, place.y + 0.5f));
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
                foreach (string marker in NamedCast)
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

                SpriteRenderer sprite = PlayerSprite(world);
                Assert.That(sprite.transform.localPosition.x, Is.EqualTo(place.x + 0.5f).Within(0.6f));
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m03-camp-overview");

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
        public void LuJunTalksOnLocationWithTheWholeRollCallInViewAndTheInformantIsAWalk()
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
                Assert.That(walk.ObjectiveText, Does.Contain("front rank"));
                Assert.That(world.HostsScene, Is.False);
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m03-camp-road");

                walk.PlaceAtTarget();
                Assert.That(walk.CanArrive, Is.True);
                Assert.That(walk.ObjectiveText, Does.Contain("fall in"));
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(arrivals, Is.EqualTo(1));
                Assert.That(walk.IsHolding, Is.True, "The camp stays on screen for the conversation.");
                Assert.That(world.HostsScene, Is.True);
                Assert.That(walk.TakeRollCallPlace(), Is.True);
                Assert.That(walk.PlayerFacing, Is.EqualTo(RpgHeroFacing.Side),
                    "The player turns along the rank toward Lu Jun's table.");
                Vector2 place = walk.WalkerPosition;

                SpriteRenderer playerSprite = PlayerSprite(world);
                Assert.That(playerSprite.gameObject.activeSelf, Is.True);
                AssertFraming(world, playerSprite, OldGuardCampWalk.CampSceneFocusDrop,
                    OldGuardCampWalk.CampSceneFocusShift);
                Image objective = root.GetComponentsInChildren<Image>(true)
                    .Single(image => image.gameObject.name == walkName + " objective");
                Assert.That(objective.gameObject.activeSelf, Is.False);

                view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false,
                    _ => Assert.Fail("Looking at the voyage terms cannot book passage."), onLocation: true);
                M03LuJunView live = view;
                OldGuardCampWalk held = walk;
                view.InformantWalk = () => held.ContinueToInformant(live.ArriveAtInformant);
                view.InformantLeft = () => held.TakeRollCallPlace();
                view.Refresh();
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.OnLocation, Is.True);

                const string canvasName = "M03 Lu Jun camp canvas";
                Transform canvasTransform = root.transform.Find(canvasName);
                Assert.That(canvasTransform, Is.Not.Null);
                Canvas canvas = canvasTransform.GetComponent<Canvas>();
                AssertTransparent(canvasTransform.Find(canvasName + " backdrop"));
                var authored = (RectTransform)canvasTransform.Find(canvasName + " panel");
                AssertTransparent(authored.Find(canvasName + " paper"));
                Rect box = AssertDarkPanel(authored, "M03 Lu Jun dialogue box");
                Rect nameplate = Relative(authored, authored.Find("M03 Lu Jun nameplate"));
                Rect column = MaxChoiceColumn();

                IList<SpriteRenderer> rollCall = RollCallCast(world);
                Assert.That(rollCall.Count, Is.EqualTo(OldGuardCampWorld.RankedVeterans + 5),
                    "Veterans, Lu Jun, the disabled veteran, the carpenter, the table and the player.");
                AssertCastInFreeBand(world, rollCall, box, nameplate, column, "roll call");
                AssertTextInBox(authored, box, view);
                Assert.That(view.InformantButton.gameObject.activeSelf, Is.True);
                Assert.That(view.InformantButton.GetComponentInChildren<Text>().text,
                    Does.Contain("informant's tent"));
                Assert.That(view.Dialogue.resizeTextMinSize,
                    Is.GreaterThanOrEqualTo(M03LuJunView.OnLocationMinTextSize));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Dialogue.text, Does.Contain("陆钧"));
                AssertTextInBox(authored, box, view);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                // The optional informant: walk to his tent instead of a button report.
                view.InformantButton.onClick.Invoke();
                Assert.That(view.WalkingToInformant, Is.True);
                Assert.That(view.InformantVisited, Is.False, "Nothing is learned before reaching the tent.");
                Assert.That(canvasTransform.gameObject.activeSelf, Is.False,
                    "The conversation steps aside for the walk.");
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
                Assert.That(canvasTransform.gameObject.activeSelf, Is.True);
                Assert.That(view.Dialogue.text, Does.Contain("only shows at low tide"));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
                Assert.That(view.RollCallBeat, Is.Zero);
                Assert.That(walk.IsHolding, Is.True);
                Assert.That(world.HostsScene, Is.True);
                AssertFraming(world, playerSprite, OldGuardCampWalk.InformantSceneFocusDrop,
                    OldGuardCampWalk.InformantSceneFocusShift);
                // No answers are offered at the tent: only the box and nameplate are on screen.
                Assert.That(authored.Find("M03 Lu Jun choice panel").gameObject.activeSelf, Is.False);
                var tentScene = new List<SpriteRenderer> { playerSprite, CastSprite(world, OldGuardCampWorld.InformantMarker) };
                tentScene.AddRange(world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.gameObject.name == "Old guard camp prop tent_ragged"));
                Assert.That(tentScene.Count, Is.EqualTo(3));
                AssertCastInFreeBand(world, tentScene, box, nameplate, null, "informant's tent");
                AssertTextInBox(authored, box, view);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-informant-on-location");

                view.AdvanceButton.onClick.Invoke();
                Assert.That(walk.WalkerPosition, Is.EqualTo(place), "Back in the front rank for the roll call.");
                AssertFraming(world, playerSprite, OldGuardCampWalk.CampSceneFocusDrop,
                    OldGuardCampWalk.CampSceneFocusShift);
                Assert.That(view.InformantButton.gameObject.activeSelf, Is.False);
                Assert.That(view.RollCallBeat, Is.Zero,
                    "Returning from the tent cannot skip the first missing name.");

                for (int beat = 0; beat < 4; beat++)
                {
                    view.AdvanceButton.onClick.Invoke();
                    AssertCastInFreeBand(world, rollCall, box, nameplate, column, "roll call beat " + beat);
                }
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
                Assert.That(view.Pager.HasMorePages, Is.True, "The opening exchange spans multiple pages.");
                Assert.That(authored.Find("M03 Lu Jun choice panel").gameObject.activeSelf, Is.False);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location-reading");
                ReadToVisibleChoices(view, authored);
                AssertAnswersInColumn(authored, box, column, view, 3);
                AssertCastInFreeBand(world, rollCall, box, nameplate, column, "opening question");
                AssertTextInBox(authored, box, view);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location-choices");

                // The beat with the most answers: the voyage terms.
                view.GetChoiceButton((int)M03LuJunOpening.NeedAShip).onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
                ReadToVisibleChoices(view, authored);
                AssertAnswersInColumn(authored, box, column, view, MaxChoices);
                AssertCastInFreeBand(world, rollCall, box, nameplate, column, "voyage terms");
                AssertTextInBox(authored, box, view);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location-voyage");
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
                var paper = (RectTransform)canvas.Find(canvasName + " panel").Find(canvasName + " paper");
                Assert.That(paper.GetComponent<Image>().color.a, Is.GreaterThan(0.9f));
                Assert.That(root.GetComponentsInChildren<Transform>(true)
                    .Any(t => t.name.EndsWith(" dialogue box")), Is.False);
                var advance = (RectTransform)view.AdvanceButton.transform;
                var informant = (RectTransform)view.InformantButton.transform;
                Assert.That(advance.anchoredPosition, Is.EqualTo(new Vector2(210f, -222f)));
                Assert.That(informant.anchoredPosition, Is.EqualTo(new Vector2(-210f, -222f)));
                float paperBottomInset = paper.anchoredPosition.y + paper.rect.yMin + 16f;
                Assert.That(advance.anchoredPosition.y + advance.rect.yMin,
                    Is.GreaterThanOrEqualTo(paperBottomInset));
                Assert.That(informant.anchoredPosition.y + informant.rect.yMin,
                    Is.GreaterThanOrEqualTo(paperBottomInset));
                Assert.That(view.InformantButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo("Ask the miner informant"));
                view.InformantWalk = () =>
                {
                    Assert.Fail("The card never walks.");
                    return true;
                };
                view.InformantButton.onClick.Invoke();
                Assert.That(view.InformantVisited, Is.True, "On the card the button asks directly.");
                Assert.That(advance.anchoredPosition, Is.EqualTo(new Vector2(0f, -222f)));
                Assert.That(advance.anchoredPosition.y + advance.rect.yMin,
                    Is.GreaterThanOrEqualTo(paperBottomInset));
            }
            finally
            {
                view.Dispose();
            }
        }

        // ------------------------------------------------------------ helpers

        private static Vector2Int Marker(RpgStageMap map, string name)
        {
            Assert.That(map.TryGetMarker(name, out Vector2Int cell), Is.True, name);
            return cell;
        }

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

        private static HashSet<Vector2Int> Formation(Vector2Int cell, HashSet<Vector2Int> ranks)
        {
            var group = new HashSet<Vector2Int> { cell };
            var todo = new Stack<Vector2Int>();
            todo.Push(cell);
            while (todo.Count > 0)
                foreach (Vector2Int next in Neighbours(todo.Pop()))
                    if (ranks.Contains(next) && group.Add(next))
                        todo.Push(next);
            return group;
        }

        private static IEnumerable<Vector2Int> Neighbours(Vector2Int cell)
        {
            yield return cell + Vector2Int.right;
            yield return cell + Vector2Int.left;
            yield return cell + Vector2Int.up;
            yield return cell + Vector2Int.down;
        }

        private static SpriteRenderer PlayerSprite(RpgStageWorld world) =>
            world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.gameObject.name == "M03 world " + OldGuardCampWorld.PlayerName);

        private static SpriteRenderer CastSprite(RpgStageWorld world, string marker) =>
            world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.gameObject.name == "M03 camp " + marker);

        // Everyone the roll call is about: every ranked veteran, Lu Jun, the
        // disabled veteran, the carpenter, Lu Jun's table and the player.
        private static IList<SpriteRenderer> RollCallCast(RpgStageWorld world)
        {
            var cast = Veterans().Select(name => CastSprite(world, name)).ToList();
            cast.Add(CastSprite(world, OldGuardCampWorld.LuJunMarker));
            cast.Add(CastSprite(world, OldGuardCampWorld.CrippledVeteranMarker));
            cast.Add(CastSprite(world, OldGuardCampWorld.CarpenterMarker));
            cast.Add(world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.gameObject.name == "Old guard camp prop roll_table"));
            cast.Add(PlayerSprite(world));
            return cast;
        }

        private static void AssertFraming(RpgStageWorld world, SpriteRenderer player, float drop, float shift)
        {
            Vector3 pivot = player.transform.localPosition;
            Vector3 focus = world.CameraFocus.localPosition;
            Assert.That(pivot.y - focus.y, Is.EqualTo(drop).Within(0.001f), "camera drop below the player");
            Assert.That(focus.x - pivot.x, Is.EqualTo(shift).Within(0.001f), "camera shift right of the player");
        }

        // The choice column sized for the most answers M03 ever offers, with its border.
        private static Rect MaxChoiceColumn()
        {
            Vector2 size = RpgUiTheme.ChoiceColumnSize(MaxChoices) +
                2f * RpgUiTheme.DialogueBorderWidth * Vector2.one;
            Vector2 centre = RpgUiTheme.ChoiceColumnPosition(MaxChoices);
            return new Rect(centre - size * 0.5f, size);
        }

        // Project each sprite's bounds through the world camera exactly as
        // the GameView capture frames it (16:9, 320x180 reference, camera
        // snapped to its framing target) into authored 960x540 coordinates,
        // and require it fully on screen and clear of the dialogue UI.
        private static void AssertCastInFreeBand(RpgStageWorld world, IEnumerable<SpriteRenderer> cast,
            Rect box, Rect nameplate, Rect? column, string beat)
        {
            Camera camera = world.WorldCamera;
            Assert.That(camera, Is.Not.Null);
            camera.aspect = 16f / 9f;
            try
            {
                world.Sync();
                world.SnapCameraToFocus();
                Vector3 eye = camera.transform.position;
                var screen = new Rect(-RpgUiTheme.ReferenceWidth * 0.5f, -RpgUiTheme.ReferenceHeight * 0.5f,
                    RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
                foreach (SpriteRenderer person in cast)
                {
                    Assert.That(person.gameObject.activeInHierarchy, Is.True, person.name + " at " + beat);
                    Bounds b = person.bounds;
                    Rect sprite = Rect.MinMaxRect(
                        (b.min.x - eye.x) * AuthoredPerUnit, (b.min.y - eye.y) * AuthoredPerUnit,
                        (b.max.x - eye.x) * AuthoredPerUnit, (b.max.y - eye.y) * AuthoredPerUnit);
                    string where = person.name + " at " + beat + " " + sprite;
                    Assert.That(sprite.xMin >= screen.xMin && sprite.xMax <= screen.xMax &&
                        sprite.yMin >= screen.yMin && sprite.yMax <= screen.yMax, Is.True,
                        where + " must be on screen.");
                    Assert.That(sprite.Overlaps(box), Is.False, where + " is hidden by the dialogue box " + box);
                    Assert.That(sprite.Overlaps(nameplate), Is.False, where + " is hidden by the nameplate " + nameplate);
                    if (column.HasValue)
                        Assert.That(sprite.Overlaps(column.Value), Is.False,
                            where + " is hidden by the choice column " + column.Value);
                }
            }
            finally
            {
                camera.ResetAspect();
            }
        }

        private static void ReadToVisibleChoices(M03LuJunView view, RectTransform authored)
        {
            var panel = authored.Find("M03 Lu Jun choice panel").gameObject;
            var pager = view.Pager;
            int pageLimit = pager.PageCount;
            for (int i = 0; i < pageLimit && pager.HasMorePages; i++)
            {
                pager.RevealPage();
                Assert.That(panel.activeSelf, Is.False, "No empty choice backing while reading.");
                Assert.That(pager.ChoiceAlpha, Is.Zero);
                Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
                pager.NextButton.onClick.Invoke();
            }
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.False);
            Assert.That(panel.activeSelf, Is.True, "The backing returns with the actual answers.");
            Assert.That(pager.ChoiceAlpha, Is.EqualTo(1f));
        }

        private static void AssertAnswersInColumn(RectTransform authored, Rect box, Rect column,
            M03LuJunView view, int count)
        {
            var panel = (RectTransform)authored.Find("M03 Lu Jun choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Rect panelRect = Relative(authored, panel);
            Assert.That(ContainsRect(column, panelRect), Is.True, "The choice panel fits the column.");
            for (int i = 0; i < MaxChoices; i++)
            {
                Button choice = view.GetChoiceButton(i);
                Assert.That(choice.gameObject.activeSelf, Is.EqualTo(i < count), "answer " + i);
                if (i >= count)
                    continue;
                Rect bounds = Relative(authored, choice.transform);
                Assert.That(ContainsRect(panelRect, bounds), Is.True, "Answer " + i + " sits in the choice panel.");
                Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(box.yMax - 1f), "Answers stay above the dialogue box.");
            }
        }

        // The story text and the action row live in the dialogue box.
        private static void AssertTextInBox(RectTransform authored, Rect box, M03LuJunView view)
        {
            foreach (Transform part in new[]
                     {
                         view.Dialogue.transform, view.AdvanceButton.transform, view.InformantButton.transform,
                     })
            {
                if (!part.gameObject.activeInHierarchy)
                    continue;
                Assert.That(ContainsRect(box, Relative(authored, part)), Is.True, part.name + " belongs in the dialogue box.");
            }
        }

        private static void AssertTransparent(Transform panel)
        {
            Assert.That(panel, Is.Not.Null);
            Image image = panel.GetComponent<Image>();
            Assert.That(image.color.a, Is.EqualTo(0f), panel.name + " must let the camp show through.");
            Assert.That(image.raycastTarget, Is.False, panel.name);
        }

        private static Rect AssertDarkPanel(RectTransform authored, string boxName)
        {
            Transform box = authored.Find(boxName);
            Assert.That(box, Is.Not.Null, boxName);
            Image fill = box.Find(boxName + " fill").GetComponent<Image>();
            Assert.That(fill.color.grayscale, Is.LessThan(0.15f), "The dialogue box is dark.");
            Assert.That(fill.color.a, Is.GreaterThan(0.8f));
            Rect bounds = Relative(authored, box);
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(-270f), "The box stays on screen.");
            return bounds;
        }

        private static bool ContainsRect(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f &&
            inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        private static Rect Relative(RectTransform authored, Transform part)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(authored, part);
            return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }

        private void NewCanvas(string name, out RectTransform view)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var viewObject = new GameObject(name + " authored view", typeof(RectTransform));
            viewObject.transform.SetParent(canvas.transform, false);
            view = (RectTransform)viewObject.transform;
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
