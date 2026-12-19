using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    // M02 is played in Linchao, not on paper cards: the player walks from
    // Qi Que's warehouse up to the harbor office (Han Qiao's desk, by day),
    // down to the ferry warehouse on the west quay (the old bridge keeper,
    // in the afternoon), to the archive behind the office at dusk, round to
    // the lit front hall, and at night back to the dock warehouse (Qi Que).
    // Every conversation plays in the dark dialogue box over the town. The
    // player, conversation partner, speaking door and its building stay in
    // frame and clear of the box, nameplate and choice column.
    public sealed class M02OnLocationTests
    {
        private static readonly string[] M02Markers =
        {
            M02HarborTown.StartMarker, M02HarborTown.HarborOfficeDoorMarker, M02HarborTown.FerryWarehouseDoorMarker,
            M02HarborTown.BridgeKeeperMarker, M02HarborTown.ArchiveDoorMarker, M02HarborTown.ArchiveClerkMarker,
            M02HarborTown.QiQueWarehouseDoorMarker,
        };

        // The world camera shows 320x180 pixels at 16 PPU on the authored
        // 960x540 view: 48 authored px per world unit (as in the capture).
        private const float AuthoredPerUnit = RpgUiTheme.ReferenceHeight /
            ((float)RpgCameraRig.ReferenceHeight / RpgCameraRig.PixelsPerUnit);
        private const string PlayerSpriteName = "M00 world M00 player";

        private GameObject root;
        private string previousLanguage;
        // The town walks switch the shared EchoWell action maps (gameplay,
        // then UI on arrival) and may create an EventSystem; the tests put
        // both back so later edit-mode suites see what they left.
        private InputActionAsset echoWellControls;
        private readonly List<InputAction> previouslyEnabledActions = new List<InputAction>();
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            echoWellControls = Resources.Load<InputActionAsset>("Input/RpgControls");
            previouslyEnabledActions.Clear();
            if (echoWellControls != null)
                previouslyEnabledActions.AddRange(echoWellControls.Where(action => action.enabled));
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M02 on-location probe");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.DestroyImmediate(root);
            foreach (EventSystem system in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            if (echoWellControls != null)
            {
                echoWellControls.Disable();
                foreach (InputAction action in previouslyEnabledActions)
                    action.Enable();
            }
            previouslyEnabledActions.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        // ------------------------------------------------------------ the town

        [Test]
        public void EveryM02PlaceIsMarkedOnOpenGroundAndReachableOnFoot()
        {
            RpgStageMap map = RpgStageMap.Load(RpgStageMap.LinchaoSquarePath);
            Assert.That(map, Is.Not.Null);
            foreach (string marker in M02Markers)
            {
                Vector2Int cell = Marker(map, marker);
                Assert.That(map.IsBlocked(cell.x, cell.y), Is.False, marker + " is open ground.");
            }
            HashSet<Vector2Int> reached = Reachable(map, Marker(map, M02HarborTown.StartMarker));
            foreach (string marker in M02Markers)
                Assert.That(reached.Contains(Marker(map, marker)), Is.True,
                    marker + " can be reached on foot from Qi Que's warehouse.");
            Assert.That(reached.Contains(Marker(map, "player_start")), Is.True,
                "M02's places are part of the same town as M00's plaza.");

            // Each door stands right in front of its building, and the
            // people sit beside the doors the player walks to.
            foreach (string door in new[]
                     {
                         M02HarborTown.HarborOfficeDoorMarker, M02HarborTown.ArchiveDoorMarker,
                         M02HarborTown.FerryWarehouseDoorMarker, M02HarborTown.QiQueWarehouseDoorMarker,
                     })
            {
                Vector2Int cell = Marker(map, door);
                Assert.That(map.IsBlocked(cell.x, cell.y + 1), Is.True, door + " faces a building.");
            }
            Vector2Int keeper = Marker(map, M02HarborTown.BridgeKeeperMarker);
            Vector2Int ferry = Marker(map, M02HarborTown.FerryWarehouseDoorMarker);
            Assert.That(keeper.y, Is.EqualTo(ferry.y));
            Assert.That(Mathf.Abs(keeper.x - ferry.x), Is.InRange(1, 3), "The keeper sits on the warehouse step.");
            Vector2Int clerk = Marker(map, M02HarborTown.ArchiveClerkMarker);
            Vector2Int archive = Marker(map, M02HarborTown.ArchiveDoorMarker);
            Assert.That(clerk.y, Is.EqualTo(archive.y));
            Assert.That(Mathf.Abs(clerk.x - archive.x), Is.InRange(1, 3), "The clerk dozes by the archive door.");
            // The archive is the side house behind the office, across the back street.
            Vector2Int office = Marker(map, M02HarborTown.HarborOfficeDoorMarker);
            Assert.That(archive.y, Is.GreaterThan(office.y));
            Assert.That(Mathf.Abs(archive.x - office.x), Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void M02ScenesRunFromDayIntoDuskAndNight()
        {
            Assert.That(M02HarborTown.TimeAt(M02HarborPlace.HarborOffice), Is.EqualTo(LinchaoTimeOfDay.Day));
            Assert.That(M02HarborTown.TimeAt(M02HarborPlace.FerryWarehouse), Is.EqualTo(LinchaoTimeOfDay.Day));
            Assert.That(M02HarborTown.TimeAt(M02HarborPlace.HarborArchive), Is.EqualTo(LinchaoTimeOfDay.Dusk));
            Assert.That(M02HarborTown.TimeAt(M02HarborPlace.FrontHall), Is.EqualTo(LinchaoTimeOfDay.Dusk));
            Assert.That(M02HarborTown.TimeAt(M02HarborPlace.QiQueWarehouse), Is.EqualTo(LinchaoTimeOfDay.Night));
            foreach (M02HarborPlace place in (M02HarborPlace[])Enum.GetValues(typeof(M02HarborPlace)))
            {
                Assert.That(M02HarborTown.GoalEnglish(place), Is.Not.Empty, place.ToString());
                Assert.That(M02HarborTown.GoalChinese(place), Is.Not.Empty, place.ToString());
                Assert.That(M02HarborTown.ArriveEnglish(place), Does.Contain("{0}"), place.ToString());
                Assert.That(M02HarborTown.ArriveChinese(place), Does.Contain("{0}"), place.ToString());
            }
            Assert.That(M02HarborTown.GoalEnglish(M02HarborPlace.FrontHall), Does.Contain("Han Qiao's window"));
            Assert.That(M02HarborTown.GoalChinese(M02HarborPlace.FrontHall), Does.Contain("韩峤那扇窗还亮着"));
        }

        [Test]
        public void SouthernWaterBackdropContinuesTheSeaWithoutExtendingThePlayableMap()
        {
            RectTransform view = NewStage(out _);
            LinchaoSquareWorld world = LinchaoSquareWorld.Attach(root.transform, view, LinchaoTimeOfDay.Night);
            try
            {
                Assert.That(world, Is.Not.Null);
                Tilemap backdrop = world.WorldRoot.GetComponentsInChildren<Tilemap>()
                    .Single(t => t.name.EndsWith(" south sea backdrop", StringComparison.Ordinal));
                int x = world.Map.Width / 2;
                var edge = new Vector3Int(x, -1, 0);
                Assert.That(backdrop.GetTile(edge), Is.SameAs(world.GroundTilemap.GetTile(new Vector3Int(x, 0, 0))));
                Assert.That(backdrop.GetTile(new Vector3Int(x, -16, 0)), Is.Not.Null);
                Assert.That(backdrop.GetTile(new Vector3Int(x, -17, 0)), Is.Null);
                Assert.That(backdrop.GetTile(new Vector3Int(x, 0, 0)), Is.Null);
                Assert.That(world.GroundTilemap.GetTile(edge), Is.Null);
                Assert.That(world.Map.IsWalkableSurface(new Vector2(x + 0.5f, -0.5f)), Is.False);
                Assert.That(backdrop.GetComponent<TilemapCollider2D>(), Is.Null);
                Assert.That(backdrop.GetComponent<TilemapRenderer>().sortingOrder,
                    Is.LessThan(world.GroundTilemap.GetComponent<TilemapRenderer>().sortingOrder));
            }
            finally
            {
                world?.Dispose();
            }
        }

        [Test]
        public void TownTimeOfDayDimsTheSkyAndLightsLanternsAndWindows()
        {
            RectTransform view = NewStage(out _);
            LinchaoSquareWorld world = LinchaoSquareWorld.Attach(root.transform, view);
            try
            {
                Assert.That(world, Is.Not.Null, "The Linchao town must build from its generated assets.");
                // Day is the default: exactly the sunlit town M00 and M01 use.
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                AssertLight(world, LinchaoTimeOfDay.Day);
                Assert.That(world.GlobalLight.intensity, Is.EqualTo(1f));
                Assert.That(PointLights(world), Is.Zero, "The sunlit town carries no lamps.");
                Assert.That(world.VisibleTownspersonCount, Is.EqualTo(world.TownspersonCount));
                Assert.That(world.ResidentCount, Is.Zero, "The festival town has no M02 residents of its own.");
                int dayMirrors = world.MirrorCount;

                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
                AssertLight(world, LinchaoTimeOfDay.Dusk);
                Assert.That(world.GlobalLight.intensity, Is.LessThan(1f));
                Assert.That(world.LanternLightCount, Is.EqualTo(13), "Old town, east market, headland and shrine lanterns light immediately.");
                Assert.That(world.WindowLightCount, Is.EqualTo(6), "Story windows light immediately; the 92 decorative windows are deferred.");
                Assert.That(PointLights(world), Is.EqualTo(19), "Only 13 lanterns and six story windows are built on entry.");
                var animate = typeof(LinchaoSquareWorld).GetMethod("AnimateScene",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(animate, Is.Not.Null);
                animate.Invoke(world, new object[] { 1f });
                Assert.That(world.WindowLightCount, Is.EqualTo(12), "Only six decorative lights are created per frame.");

                world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                int builtAtDawn = world.WorldRoot.GetComponentsInChildren<Light2D>(true).Length;
                animate.Invoke(world, new object[] { 2f });
                Assert.That(world.WorldRoot.GetComponentsInChildren<Light2D>(true).Length,
                    Is.EqualTo(builtAtDawn), "Daylight does not allocate queued lights.");
                Assert.That(world.WindowLightCount, Is.Zero);

                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Assert.That(world.WindowLightCount, Is.EqualTo(12), "Returning to dusk reuses the lights built so far.");
                for (int frame = 0; frame < 16; frame++)
                    animate.Invoke(world, new object[] { 3f + frame * 0.02f });
                Assert.That(world.WindowLightCount, Is.EqualTo(98), "The expanded map’s complete authored set comes on without duplicates.");
                Assert.That(PointLights(world), Is.EqualTo(world.LanternLightCount + world.WindowLightCount));
                Assert.That(world.VisibleTownspersonCount, Is.GreaterThan(0));
                Assert.That(world.VisibleTownspersonCount, Is.LessThan(world.TownspersonCount),
                    "At dusk the festival crowd thins out.");
                float duskLantern = LanternIntensity(world);
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m02-linchao-dusk-overview");

                world.SetTimeOfDay(LinchaoTimeOfDay.Night);
                AssertLight(world, LinchaoTimeOfDay.Night);
                Assert.That(world.GlobalLight.intensity, Is.LessThan(LinchaoSquareWorld.LightIntensityAt(LinchaoTimeOfDay.Dusk)));
                Assert.That(world.WorldCamera.backgroundColor.grayscale, Is.LessThan(0.1f));
                Assert.That(world.LanternLightCount, Is.EqualTo(13));
                Assert.That(LanternIntensity(world), Is.GreaterThan(duskLantern), "Lanterns carry the night.");
                Assert.That(world.VisibleTownspersonCount, Is.Zero, "At night the plaza has emptied.");
                Assert.That(world.MirrorCount, Is.EqualTo(dayMirrors), "The player is still mirrored at night.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m02-linchao-night-overview");

                world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                AssertLight(world, LinchaoTimeOfDay.Day);
                Assert.That(world.LanternLightCount + world.WindowLightCount, Is.Zero, "Daylight puts the lamps out.");
                Assert.That(world.VisibleTownspersonCount, Is.EqualTo(world.TownspersonCount));

                world.Dispose();
                Assert.That(() => world.SetTimeOfDay(LinchaoTimeOfDay.Night), Throws.Nothing);
            }
            finally
            {
                if (world != null)
                    world.Dispose();
            }

            LinchaoSquareWorld night = LinchaoSquareWorld.Attach(root.transform, NewStage(out _), LinchaoTimeOfDay.Night);
            try
            {
                Assert.That(night, Is.Not.Null);
                Assert.That(night.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night), "A town can be attached at night.");
                AssertLight(night, LinchaoTimeOfDay.Night);
                Assert.That(night.LanternLightCount, Is.EqualTo(13));
            }
            finally
            {
                if (night != null)
                    night.Dispose();
            }
        }

        // ------------------------------------------------------------ the flow

        [Test]
        public void M02PlaysOnLocationFromHanQiaosDeskToQiQuesWarehouseAtNight()
        {
            const string walkName = "M02 on-location probe walk";
            LinchaoTownWalk walk = null;
            M02HarborDeskView desk = null;
            M02BridgeInquiryView inquiry = null;
            M02MissingReturnView review = null;
            M02QiQueNightView night = null;
            int arrivals = 0;
            try
            {
                // Up from Qi Que's warehouse to the harbor office, by day.
                walk = LinchaoTownWalk.Begin(root.transform, walkName, M02HarborTown.StartMarker,
                    M02HarborTown.HarborOfficeDoorMarker, M02HarborTown.HarborOfficeGoalEnglish,
                    M02HarborTown.HarborOfficeGoalChinese, () => arrivals++,
                    M02HarborTown.HarborOfficeArriveEnglish, M02HarborTown.HarborOfficeArriveChinese,
                    holdWorldOnArrival: true);
                Assert.That(walk, Is.Not.Null, "The Linchao town must build for M02.");
                LinchaoSquareWorld world = walk.World;
                M02HarborTown.Populate(world);
                Assert.That(world.HasResidentAt(M02HarborTown.BridgeKeeperMarker), Is.True);
                Assert.That(world.HasResidentAt(M02HarborTown.ArchiveClerkMarker), Is.True);
                Assert.That(world.HasResidentAt(M02HarborTown.HanQiaoKey), Is.True, "Han Qiao waits at his door.");
                Assert.That(world.HasResidentAt(M02HarborTown.QiQueKey), Is.True, "Qi Que waits at her warehouse.");
                Assert.That(world.HasResidentAt(M02HarborTown.HarborOfficeDoorMarker), Is.False,
                    "The cast is keyed by name, not by the door the player stops at.");
                // The player walks round the townspeople, never through them.
                Vector2Int keeperCell = Marker(world.Map, M02HarborTown.BridgeKeeperMarker);
                Vector2Int hanQiaoCell = Marker(world.Map, M02HarborTown.HarborOfficeDoorMarker) +
                    new Vector2Int(LinchaoDoorCast.SpeakerOffset, 0);
                foreach (Vector2Int filled in new[] { keeperCell, hanQiaoCell })
                {
                    Assert.That(world.IsOccupied(filled), Is.True, filled.ToString());
                    Assert.That(walk.PlaceAtCell(filled), Is.False, "Nobody stands inside a townsperson at " + filled);
                }
                Assert.That(world.IsOccupied(Marker(world.Map, M02HarborTown.HarborOfficeDoorMarker)), Is.False,
                    "The door the player stops at stays open.");
                SpriteRenderer hanQiao = world.ResidentAt(M02HarborTown.HanQiaoKey);
                // A speech bubble floats over whoever speaks on the page.
                Assert.That(LinchaoDoorCast.ResidentKeyFor("韩峤"), Is.EqualTo(M02HarborTown.HanQiaoKey));
                Assert.That(LinchaoDoorCast.ResidentKeyFor("Lu Jun"), Is.Null);
                world.ShowSpeaking(M02HarborTown.HanQiaoKey);
                Assert.That(world.SpeakingKey, Is.EqualTo(M02HarborTown.HanQiaoKey));
                Assert.That(world.SpeechBubble.gameObject.activeSelf, Is.True);
                Assert.That(world.SpeechBubble.bounds.min.y,
                    Is.GreaterThan(world.ResidentAt(M02HarborTown.HanQiaoKey).bounds.max.y),
                    "The bubble sits over the speaker's head.");
                Sprite talking = world.SpeechBubble.sprite;
                // The bubble shows the tone of the line.
                Assert.That(RpgDialoguePager.MoodOf("“港口今晚封了！”"), Is.EqualTo(SpeechMood.Exclaim));
                Assert.That(RpgDialoguePager.MoodOf("'Where did he go?'"), Is.EqualTo(SpeechMood.Question));
                Assert.That(RpgDialoguePager.MoodOf("“……”"), Is.EqualTo(SpeechMood.Silence));
                Assert.That(RpgDialoguePager.MoodOf("（头也不抬）“在，修着呢。”"), Is.EqualTo(SpeechMood.Talking));
                world.ShowSpeaking(M02HarborTown.HanQiaoKey, SpeechMood.Question);
                Assert.That(world.SpeakingMood, Is.EqualTo(SpeechMood.Question));
                Assert.That(world.SpeechBubble.sprite, Is.Not.SameAs(talking), "A question has its own bubble.");
                world.ShowSpeaking(M02HarborTown.HanQiaoKey, 'x');
                Assert.That(world.SpeakingMood, Is.EqualTo(SpeechMood.Talking), "Unknown tones talk.");
                Assert.That(world.SpeechBubble.sprite, Is.SameAs(talking));
                world.ShowSpeaking(null);
                Assert.That(world.SpeakingKey, Is.Null);
                Assert.That(world.SpeechBubble.gameObject.activeSelf, Is.False, "Narration hides the bubble.");
                SpriteRenderer qiQue = world.ResidentAt(M02HarborTown.QiQueKey);
                Assert.That(hanQiao.sprite, Is.SameAs(RpgPixelArtManifest.LoadDefault().HanQiaoPresentDay));
                Assert.That(qiQue.sprite, Is.SameAs(RpgPixelArtManifest.LoadDefault().QiQue));
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(walk.CanArrive, Is.False, "The walk starts at the dock warehouse.");
                Assert.That(walk.ObjectiveText, Does.Contain("harbor office"));
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(arrivals, Is.EqualTo(1));
                Assert.That(M02HarborTown.TakePlace(walk, M02HarborPlace.HarborOffice), Is.True);
                Assert.That(walk.PlayerFacing, Is.EqualTo(RpgHeroFacing.Side), "The player turns to Han Qiao.");
                SpriteRenderer player = PlayerSprite(world);
                AssertFraming(world, player, M02HarborTown.HarborOfficeSceneFocusDrop,
                    M02HarborTown.HarborOfficeSceneFocusShift);
                Image objective = root.GetComponentsInChildren<Image>(true)
                    .Single(image => image.gameObject.name == walkName + " objective");
                Assert.That(objective.gameObject.activeSelf, Is.False);

                // Han Qiao's desk: four topics and the way out are the most it offers.
                M02HarborDeskOutcome deskOutcome = null;
                desk = new M02HarborDeskView(root.transform, M01PensionChoice.RegisterLivingIdentity,
                    outcome => deskOutcome = outcome, onLocation: true);
                desk.LayoutForViewportAspect(16f / 9f);
                Assert.That(desk.OnLocation, Is.True);
                RectTransform authored = AssertTransparentCanvas("M02 harbor desk canvas");
                Rect box = AssertDarkPanel(authored, "M02 harbor desk dialogue box");
                Rect nameplate = Relative(authored, authored.Find("M02 harbor desk nameplate"));
                Rect column = ChoiceColumn(M02HarborTown.MaxChoicesAt(M02HarborPlace.HarborOffice));
                Button[] topics = Enumerable.Range(0, 4).Select(desk.GetActionButton).ToArray();
                Button[] rows = topics.Concat(new[] { desk.LeaveButton }).ToArray();
                var deskPager = desk.Dialogue.GetComponent<RpgDialoguePager>();
                Assert.That(deskPager, Is.Not.Null);
                Assert.That(deskPager.HasMorePages, Is.True, "The full English opening must paginate.");
                Vector2 desktopPageSize = deskPager.PageText.rectTransform.sizeDelta;
                Vector2 desktopPagePosition = deskPager.PageText.rectTransform.anchoredPosition;
                Assert.That(deskPager.PageText.fontSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize));
                AssertPageFooterClear(authored, box, deskPager);
                AssertAnswersInColumn(authored, box, ChoiceColumn(1), "M02 harbor desk choice panel",
                    new[] { desk.LeaveButton }, 5);
                AssertInBox(authored, box, desk.Dialogue.transform, desk.StageIcon.transform);
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, column, "harbor office");
                // The office facade is directly north of harbor_office_door; han_house belongs to M01.
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, column, "harbor office");
                // The opening carries Han Qiao's abacus and the Jingwan warrant.
                Assert.That(desk.Dialogue.text, Does.Contain("abacus"));
                Assert.That(desk.Dialogue.text, Does.Contain("ransom warrant from Jingwan"));
                Assert.That(desk.Dialogue.resizeTextMinSize, Is.GreaterThanOrEqualTo(M02HarborDeskView.OnLocationMinTextSize));
                Assert.That(desk.Dialogue.resizeTextMaxSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize));
                // The panels sit behind the scene's own text and buttons.
                Assert.That(authored.Find("M02 harbor desk dialogue box").GetSiblingIndex(),
                    Is.LessThan(desk.Dialogue.transform.GetSiblingIndex()));
                Assert.That(authored.Find("M02 harbor desk choice panel").GetSiblingIndex(),
                    Is.LessThan(desk.GetActionButton(0).transform.GetSiblingIndex()));
                Canvas deskCanvas = root.transform.Find("M02 harbor desk canvas").GetComponent<Canvas>();
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas, "m02-harbor-office-on-location");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    // Capture must not pin later CPU-side projections to the
                    // photographed desk while the story moves to another location.
                    Camera captureCamera = world.WorldCamera;
                    Vector3 restoredPosition = captureCamera.transform.position;
                    try
                    {
                        captureCamera.transform.position = restoredPosition + new Vector3(1.25f, -0.75f, 0f);
                        Vector3 center = captureCamera.WorldToViewportPoint(
                            captureCamera.transform.position + captureCamera.transform.forward * 5f);
                        Assert.That(center.x, Is.EqualTo(0.5f).Within(0.002f),
                            "Story capture must not retain a stale Pixel Perfect view matrix on X.");
                        Assert.That(center.y, Is.EqualTo(0.5f).Within(0.002f),
                            "Story capture must not retain a stale Pixel Perfect view matrix on Y.");
                    }
                    finally
                    {
                        captureCamera.transform.position = restoredPosition;
                    }
                }
                // The old body preference is still available on desktop. For the controlled
                // native A/B, render that preference at 320x800 on the same live UGUI canvas.
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-original-body-control-en", 320, 800);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(desk.Dialogue.text, Does.Contain("算盘"));
                Assert.That(desk.Dialogue.text, Does.Contain("镜湾赎人文书"));
                Assert.That(desk.Dialogue.resizeTextMaxSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize),
                    "The dialogue box keeps one body size in both languages.");
                AssertInBox(authored, box, desk.Dialogue.transform);
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas, "m02-harbor-office-on-location-zh");
                desk.LayoutForViewportAspect(4f / 3f);
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, column,
                    "harbor office 4:3", width: 960, height: 720);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, column,
                    "harbor office 4:3", width: 960, height: 720);
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-4x3-zh", 960, 720);
                Assert.That(deskPager.PageText.fontSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize));
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-original-body-control-zh", 320, 800);
                // 960x2134 is a phone-shaped 9:20 logical canvas at reference width.
                desk.LayoutForViewportAspect(960f / 2134f);
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, column,
                    "harbor office portrait", width: 960, height: 2134);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, column,
                    "harbor office portrait", width: 960, height: 2134);
                Assert.That(deskPager.HasMorePages, Is.True, "The Chinese opening still has unread pages.");
                AssertHarborPortraitBody(deskPager, desktopPageSize, desktopPagePosition);
                AssertPageFooterClear(authored, box, deskPager);
                AssertHarborPortraitChoices(authored, box, new[] { desk.LeaveButton });
                AssertM02NativeHitTargets(deskCanvas, new[] { desk.LeaveButton }, topics);
                AssertInBox(authored, box, desk.Dialogue.transform, desk.StageIcon.transform);
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-portrait-zh", 960, 2134);
                desk.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-first-zh", 320, 800);
                ReadFullHarborOpening(desk, deskPager, topics, authored, box);
                Assert.That(deskPager.HasMorePages, Is.False);
                AssertHarborPortraitChoices(authored, box, rows);
                AssertM02NativeHitTargets(deskCanvas, rows);
                Assert.That(Relative(authored, desk.LeaveButton.transform).yMax,
                    Is.LessThan(Relative(authored, topics[3].transform).yMin), "The way out is the last row.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-portrait-choices-zh", 960, 2134);
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-choices-zh", 320, 800);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                desk.LayoutForViewportAspect(21f / 9f);
                Assert.That(deskPager.PageText.fontSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize));
                Assert.That(deskPager.PageText.rectTransform.sizeDelta, Is.EqualTo(desktopPageSize));
                Assert.That(deskPager.PageText.rectTransform.anchoredPosition, Is.EqualTo(desktopPagePosition));
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, column,
                    "harbor office 21:9", width: 1260, height: 540);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, column,
                    "harbor office 21:9", width: 1260, height: 540);
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-21x9-en", 1260, 540);
                desk.LayoutForViewportAspect(320f / 800f);
                AssertHarborPortraitBody(deskPager, desktopPageSize, desktopPagePosition);
                Assert.That(deskPager.IsReading, Is.False,
                    "Switching language and aspect after finishing the opening keeps choices available.");
                Assert.That(deskPager.HasMorePages, Is.False);
                AssertHarborPortraitChoices(authored, box, rows);
                AssertM02NativeHitTargets(deskCanvas, rows);

                // Verify a fresh English opening from page one through full portrait pagination and captures.
                desk.Dispose();
                desk = new M02HarborDeskView(root.transform, M01PensionChoice.RegisterLivingIdentity,
                    outcome => deskOutcome = outcome, onLocation: true);
                desk.LayoutForViewportAspect(16f / 9f);
                authored = AssertTransparentCanvas("M02 harbor desk canvas");
                box = AssertDarkPanel(authored, "M02 harbor desk dialogue box");
                nameplate = Relative(authored, authored.Find("M02 harbor desk nameplate"));
                topics = Enumerable.Range(0, 4).Select(desk.GetActionButton).ToArray();
                rows = topics.Concat(new[] { desk.LeaveButton }).ToArray();
                deskPager = desk.Dialogue.GetComponent<RpgDialoguePager>();
                deskCanvas = root.transform.Find("M02 harbor desk canvas").GetComponent<Canvas>();
                desk.LayoutForViewportAspect(320f / 800f);
                AssertHarborPortraitBody(deskPager, desktopPageSize, desktopPagePosition);
                Assert.That(deskPager.PageIndex, Is.Zero, "A fresh English opening starts on its first page.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-portrait-en", 960, 2134);
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-first-en", 320, 800);
                ReadFullHarborOpening(desk, deskPager, topics, authored, box);
                Rect portraitColumn = AssertHarborPortraitChoices(authored, box, rows);
                AssertM02NativeHitTargets(deskCanvas, rows);
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, portraitColumn,
                    "harbor office portrait with all five choices", width: 960, height: 2134);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, portraitColumn,
                    "harbor office portrait with all five choices", width: 960, height: 2134);
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-on-location-portrait-choices-en", 960, 2134);
                RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                    "m02-harbor-office-320x800-choices-en", 320, 800);
                desk.LayoutForViewportAspect(16f / 9f);
                Assert.That(deskPager.PageText.fontSize, Is.EqualTo(M02HarborDeskView.OnLocationTextSize));

                AssertAnswersInColumn(authored, box, column, "M02 harbor desk choice panel", rows, 5);
                foreach (Button answer in rows)
                {
                    Assert.That(((RectTransform)answer.transform).rect.height, Is.EqualTo(44f).Within(0.01f));
                    Assert.That(answer.GetComponentInChildren<Text>(true).fontSize, Is.EqualTo(16));
                }

                // Stamping the papers leaves three topics and the way out in a column that fits them.
                desk.GetActionButton((int)M02HarborDeskAction.PresentLivingRegistration).onClick.Invoke();
                Assert.That(desk.Desk.LivingRegistryStamped, Is.True);
                Assert.That(deskPager.PageIndex, Is.Zero, "A new desk answer starts on its first page.");
                deskPager.FinishAll();
                Button shipTopic = desk.GetActionButton((int)M02HarborDeskAction.AskAboutQiQueShip);
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    shipTopic.onClick.Invoke(); // Keep the domain regression in headless test runs.
                else
                {
                    desk.LayoutForViewportAspect(320f / 800f);
                    deskPager.FinishAll();
                    AssertM02NativeHitTargets(deskCanvas, rows.Where(t => t.gameObject.activeSelf).ToArray(),
                        activate: shipTopic);
                    deskPager.RevealPage();
                    RpgFrameCapture.CaptureOverlayCanvasAt(deskCanvas,
                        "m02-harbor-office-320x800-ship-answer-en", 320, 800);
                    desk.LayoutForViewportAspect(16f / 9f);
                }
                Assert.That(desk.Desk.QiQueDebtDiscovered, Is.True);
                Assert.That(desk.Desk.LuJunEscortDiscussed || desk.Desk.TransferAssistanceAccepted, Is.False,
                    "A click near the edge of the ship topic must not select a neighboring topic.");
                Assert.That(desk.Dialogue.text, Does.Contain("mortgaged"),
                    "The box shows Han Qiao's answer to the topic just raised.");
                Assert.That(desk.Dialogue.text, Does.Not.Contain("abacus"));
                var visibleAnswer = new System.Text.StringBuilder();
                for (int remaining = deskPager.PageCount; remaining > 0; remaining--)
                {
                    deskPager.RevealPage();
                    AssertPageFooterClear(authored, box, deskPager);
                    Assert.That(deskPager.PageText.gameObject.activeInHierarchy, Is.True);
                    visibleAnswer.Append(deskPager.PageText.text);
                    if (!deskPager.HasMorePages)
                        break;
                    int before = deskPager.PageIndex;
                    deskPager.NextButton.onClick.Invoke();
                    Assert.That(deskPager.PageIndex, Is.EqualTo(before + 1));
                }
                Assert.That(visibleAnswer.ToString().Replace("\n", string.Empty), Does.Contain("mortgaged"),
                    "The ship answer must appear in the actual pager after restoring landscape.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, deskCanvas,
                    "m02-harbor-office-ship-answer-landscape-en");
                deskPager.FinishAll();
                AssertAnswersInColumn(authored, box, column, "M02 harbor desk choice panel",
                    rows.Where(t => t.gameObject.activeSelf).ToArray(), 5);
                Assert.That(rows.Count(t => t.gameObject.activeSelf), Is.EqualTo(4));
                desk.LeaveButton.onClick.Invoke();
                Assert.That(deskOutcome, Is.Not.Null);
                Assert.That(deskOutcome.LivingRegistryStamped, Is.True);
                Assert.That(deskOutcome.QiQueDebtDiscovered, Is.True);
                desk.Dispose();
                desk = null;

                // Down to the ferry warehouse on the west quay, still by day.
                int ferryArrivals = 0;
                Assert.That(M02HarborTown.ContinueTo(walk, M02HarborPlace.FerryWarehouse, () => ferryArrivals++), Is.True);
                Assert.That(walk.IsHolding, Is.False, "The player walks again.");
                Assert.That(world.HostsScene, Is.False);
                Assert.That(objective.gameObject.activeSelf, Is.True);
                Assert.That(walk.ObjectiveText, Does.Contain("ferry warehouse"));
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(walk.CanArrive, Is.False);
                walk.PlaceAtTarget();
                Assert.That(walk.ObjectiveText, Does.Contain("old keeper"));
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(ferryArrivals, Is.EqualTo(1));
                Assert.That(M02HarborTown.TakePlace(walk, M02HarborPlace.FerryWarehouse), Is.True);
                Assert.That(walk.PlayerFacing, Is.EqualTo(RpgHeroFacing.Side), "The player turns to the old keeper.");
                AssertFraming(world, player, M02HarborTown.FerrySceneFocusDrop, M02HarborTown.FerrySceneFocusShift);

                var observed = new List<M02BridgeEvidence>();
                M02BridgeEvidence? completed = null;
                var investigation = new M02BridgeInquiry();
                investigation.Begin();
                inquiry = new M02BridgeInquiryView(root.transform, investigation, found => completed = found,
                    observed.Add, onLocation: true);
                M02BridgeInquiryView live = inquiry;
                LinchaoTownWalk held = walk;
                int archiveWalks = 0;
                inquiry.ArchiveWalk = () =>
                {
                    archiveWalks++;
                    return M02HarborTown.ContinueTo(held, M02HarborPlace.HarborArchive, () =>
                    {
                        M02HarborTown.TakePlace(held, M02HarborPlace.HarborArchive);
                        live.ArriveAtArchive();
                    });
                };
                inquiry.Refresh();
                inquiry.LayoutForViewportAspect(16f / 9f);
                Assert.That(inquiry.OnLocation, Is.True);
                authored = AssertTransparentCanvas("M02 bridge evidence canvas");
                box = AssertDarkPanel(authored, "M02 bridge inquiry dialogue box");
                nameplate = Relative(authored, authored.Find("M02 bridge inquiry nameplate"));
                column = ChoiceColumn(M02HarborTown.MaxChoicesAt(M02HarborPlace.FerryWarehouse));
                Button[] clues = Enumerable.Range(0, 3).Select(inquiry.GetEvidenceButton).ToArray();
                AssertAnswersInColumn(authored, box, column, "M02 bridge inquiry choice panel", clues, 3);
                AssertInBox(authored, box, inquiry.Narrative.transform, inquiry.ContinueButton.transform);
                SpriteRenderer keeper = world.ResidentAt(M02HarborTown.BridgeKeeperMarker);
                Assert.That(keeper, Is.Not.Null);
                AssertCastInFreeBand(world, new[] { player, keeper }, box, nameplate, column, "ferry warehouse");
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.FerryWarehouseDoorMarker,
                    MapProp(world, "house_d", 22, 14), box, nameplate, column, "ferry warehouse");
                Assert.That(inquiry.ContinueButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo("Walk to the harbor archive"));
                Canvas inquiryCanvas = root.transform.Find("M02 bridge evidence canvas").GetComponent<Canvas>();
                Assert.That(inquiry.Pager.HasMorePages, Is.True, "The opening must include unread pages.");
                AssertPageFooterClear(authored, box, inquiry.Pager);
                var inquiryBacking = authored.Find("M02 bridge inquiry choice panel").GetComponent<CanvasGroup>();
                Assert.That(inquiryBacking.gameObject.activeSelf, Is.False,
                    "An empty choice backing must be inactive so the map remains visible.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, inquiryCanvas, "m02-bridge-keeper-on-location");
                inquiry.Pager.FinishAll();
                Assert.That(inquiryBacking.gameObject.activeSelf, Is.True,
                    "The backing returns when the choices appear.");

                inquiry.GetEvidenceButton(0).onClick.Invoke();
                Assert.That(investigation.Has(M02BridgeEvidence.CleanCableCut), Is.True);
                Assert.That(observed, Is.EqualTo(new[] { M02BridgeEvidence.CleanCableCut }));
                AssertInBox(authored, box, inquiry.Narrative.transform, inquiry.ContinueButton.transform);

                // To the archive behind the office: the light goes to dusk on the way.
                inquiry.ContinueButton.onClick.Invoke();
                Assert.That(archiveWalks, Is.EqualTo(1));
                Assert.That(inquiry.WalkingToArchive, Is.True);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.FerryWarehouse),
                    "The archive is entered on arrival, not on the press.");
                Assert.That(inquiryCanvas.gameObject.activeSelf, Is.False, "The inquiry steps aside for the walk.");
                Assert.That(walk.IsHolding, Is.False);
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
                Assert.That(walk.ObjectiveText, Does.Contain("archive"));
                inquiry.ContinueButton.onClick.Invoke();
                inquiry.GetEvidenceButton(1).onClick.Invoke();
                Assert.That(archiveWalks, Is.EqualTo(1), "A second press cannot restart the walk.");
                Assert.That(investigation.Has(M02BridgeEvidence.FerrymanLog), Is.False,
                    "Nothing is read at the warehouse once the player has left it.");

                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(inquiry.WalkingToArchive, Is.False);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
                Assert.That(inquiryCanvas.gameObject.activeSelf, Is.True);
                Assert.That(walk.IsHolding, Is.True);
                Assert.That(walk.PlayerFacing, Is.EqualTo(RpgHeroFacing.Up));
                AssertFraming(world, player, M02HarborTown.ArchiveSceneFocusDrop, 0f);
                column = ChoiceColumn(M02HarborTown.MaxChoicesAt(M02HarborPlace.HarborArchive));
                AssertAnswersInColumn(authored, box, column, "M02 bridge inquiry choice panel",
                    new[] { inquiry.GetEvidenceButton(0) }, 3);
                SpriteRenderer clerk = world.ResidentAt(M02HarborTown.ArchiveClerkMarker);
                Assert.That(clerk, Is.Not.Null);
                AssertCastInFreeBand(world, new[] { player, clerk }, box, nameplate, column, "archive");
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.ArchiveDoorMarker,
                    MapProp(world, "house_a", 56, 40), box, nameplate, column, "archive");
                AssertInBox(authored, box, inquiry.Narrative.transform, inquiry.ContinueButton.transform);
                RpgFrameCapture.CaptureWorldWithCanvas(world, inquiryCanvas, "m02-archive-dusk-on-location");

                inquiry.GetEvidenceButton(0).onClick.Invoke();
                Assert.That(inquiry.Narrative.text, Does.Contain("Han Qiao's signature"));
                inquiry.ContinueButton.onClick.Invoke();
                Assert.That(completed, Is.EqualTo(M02BridgeEvidence.CleanCableCut | M02BridgeEvidence.WarReportDraft),
                    "The walk changes nothing the inquiry records.");
                inquiry.Dispose();
                inquiry = null;

                // Round to Han Qiao's lit door in the emptied front hall.
                int hallArrivals = 0;
                Assert.That(M02HarborTown.ContinueTo(walk, M02HarborPlace.FrontHall, () => hallArrivals++), Is.True);
                Assert.That(walk.ObjectiveText, Does.Contain("Han Qiao's window"));
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
                Assert.That(walk.CanArrive, Is.False, "The front hall is round the corner from the archive.");
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(hallArrivals, Is.EqualTo(1));
                Assert.That(M02HarborTown.TakePlace(walk, M02HarborPlace.FrontHall), Is.True);
                AssertFraming(world, player, M02HarborTown.HarborOfficeSceneFocusDrop,
                    M02HarborTown.HarborOfficeSceneFocusShift);
                M02MissingReturnOutcome reviewOutcome = null;
                review = new M02MissingReturnView(root.transform, M01PensionChoice.RequestMissingReturnReview,
                    M02BridgeEvidence.CleanCableCut | M02BridgeEvidence.WarReportDraft, false,
                    outcome => reviewOutcome = outcome, onLocation: true);
                review.LayoutForViewportAspect(16f / 9f);
                Assert.That(review.OnLocation, Is.True);
                authored = AssertTransparentCanvas("M02 missing-return canvas");
                box = AssertDarkPanel(authored, "M02 missing-return dialogue box");
                nameplate = Relative(authored, authored.Find("M02 missing-return nameplate"));
                column = ChoiceColumn(M02HarborTown.MaxChoicesAt(M02HarborPlace.FrontHall));
                AssertAnswersInColumn(authored, box, column, "M02 missing-return choice panel",
                    new[] { review.RequestButton }, 2);
                AssertCastInFreeBand(world, new[] { player, hanQiao }, box, nameplate, column, "front hall");
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.HarborOfficeDoorMarker,
                    MapProp(world, "house_c", 57, 34), box, nameplate, column, "front hall");
                AssertInBox(authored, box, review.Narrative.transform, review.LeaveButton.transform,
                    review.DocumentIcon.transform);
                Canvas reviewCanvas = root.transform.Find("M02 missing-return canvas").GetComponent<Canvas>();
                Assert.That(review.Pager.HasMorePages, Is.True, "The opening must include unread pages.");
                AssertPageFooterClear(authored, box, review.Pager);
                var reviewBacking = authored.Find("M02 missing-return choice panel").GetComponent<CanvasGroup>();
                Assert.That(reviewBacking.gameObject.activeSelf, Is.False,
                    "An empty choice backing must be inactive so the map remains visible.");
                RpgFrameCapture.CaptureWorldWithCanvas(world, reviewCanvas, "m02-front-hall-on-location");
                review.Pager.FinishAll();
                Assert.That(reviewBacking.gameObject.activeSelf, Is.True,
                    "The backing returns when the choices appear.");
                review.RequestButton.onClick.Invoke();
                AssertAnswersInColumn(authored, box, column, "M02 missing-return choice panel",
                    new[] { review.StampButton }, 2);
                review.StampButton.onClick.Invoke();
                review.LeaveButton.onClick.Invoke();
                Assert.That(reviewOutcome, Is.Not.Null);
                Assert.That(reviewOutcome.Approved, Is.True);
                review.Dispose();
                review = null;

                // Night falls on the walk back to the dock warehouse.
                int nightArrivals = 0;
                Assert.That(M02HarborTown.ContinueTo(walk, M02HarborPlace.QiQueWarehouse, () => nightArrivals++), Is.True);
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(world.LanternLightCount, Is.GreaterThan(0));
                Assert.That(walk.ObjectiveText, Does.Contain("Qi Que"));
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(nightArrivals, Is.EqualTo(1));
                Assert.That(M02HarborTown.TakePlace(walk, M02HarborPlace.QiQueWarehouse), Is.True);
                AssertFraming(world, player, M02HarborTown.QiQueWarehouseSceneFocusDrop, -1f);
                Assert.That(world.WindowLightCount, Is.GreaterThan(0), "Qi Que's lamp is still burning.");
                int finished = 0;
                night = new M02QiQueNightView(root.transform, true, () => finished++, onLocation: true);
                night.LayoutForViewportAspect(16f / 9f);
                Assert.That(night.OnLocation, Is.True);
                authored = AssertTransparentCanvas("M02 Qi Que warehouse canvas");
                box = AssertDarkPanel(authored, "M02 Qi Que dialogue box");
                nameplate = Relative(authored, authored.Find("M02 Qi Que nameplate"));
                AssertCastInFreeBand(world, new[] { player, qiQue }, box, nameplate, null, "Qi Que's warehouse");
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.QiQueWarehouseDoorMarker,
                    MapProp(world, "warehouse", 78, 14), box, nameplate, null, "Qi Que's warehouse");
                AssertInBox(authored, box, night.Dialogue.transform, night.ProgressButton.transform);
                Assert.That(night.Dialogue.text, Does.Contain("osmanthus cake"));
                AssertPageFooterClear(authored, box, night.Dialogue.GetComponent<RpgDialoguePager>());
                Canvas warehouseCanvas = root.transform.Find("M02 Qi Que warehouse canvas").GetComponent<Canvas>();
                RpgFrameCapture.CaptureWorldWithCanvas(world, warehouseCanvas, "m02-qi-que-night-on-location");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                night.LayoutForViewportAspect(4f / 3f);
                Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(18));
                box = AssertDarkPanel(authored, "M02 Qi Que dialogue box");
                nameplate = Relative(authored, authored.Find("M02 Qi Que nameplate"));
                AssertCastInFreeBand(world, new[] { player, qiQue }, box, nameplate, null,
                    "Qi Que's warehouse 4:3", width: 960, height: 720);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.QiQueWarehouseDoorMarker,
                    MapProp(world, "warehouse", 78, 14), box, nameplate, null,
                    "Qi Que's warehouse 4:3", width: 960, height: 720);
                AssertInBox(authored, box, night.Dialogue.transform, night.ProgressButton.transform);
                Assert.That(night.Dialogue.text, Does.Not.Contain("osmanthus cake"));
                AssertPageFooterClear(authored, box, night.Dialogue.GetComponent<RpgDialoguePager>());
                RpgFrameCapture.CaptureWorldWithCanvas(world, warehouseCanvas,
                    "m02-qi-que-night-on-location-4x3-zh", 960, 720);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                night.LayoutForViewportAspect(21f / 9f);
                Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(18));
                box = AssertDarkPanel(authored, "M02 Qi Que dialogue box");
                nameplate = Relative(authored, authored.Find("M02 Qi Que nameplate"));
                AssertCastInFreeBand(world, new[] { player, qiQue }, box, nameplate, null,
                    "Qi Que's warehouse 21:9", width: 1260, height: 540);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.QiQueWarehouseDoorMarker,
                    MapProp(world, "warehouse", 78, 14), box, nameplate, null,
                    "Qi Que's warehouse 21:9", width: 1260, height: 540);
                AssertInBox(authored, box, night.Dialogue.transform, night.ProgressButton.transform);
                RpgFrameCapture.CaptureWorldWithCanvas(world, warehouseCanvas,
                    "m02-qi-que-night-on-location-21x9-en", 1260, 540);

                night.LayoutForViewportAspect(960f / 2134f);
                AssertCastInFreeBand(world, new[] { player, qiQue }, box, nameplate, null,
                    "Qi Que's warehouse portrait", width: 960, height: 2134);
                AssertDoorAndBuildingInFreeBand(world, M02HarborTown.QiQueWarehouseDoorMarker,
                    MapProp(world, "warehouse", 78, 14), box, nameplate, null,
                    "Qi Que's warehouse portrait", width: 960, height: 2134);
                AssertInBox(authored, box, night.Dialogue.transform, night.ProgressButton.transform);
                RpgFrameCapture.CaptureWorldWithCanvas(world, warehouseCanvas,
                    "m02-qi-que-night-on-location-portrait-en", 960, 2134);
                // Isolate the real stage camera with its normal URP crop,
                // rather than inferring native bars from the logical crop.
                SpriteRenderer qiQueWarehouse = MapProp(world, "warehouse", 78, 14);
                RpgFrameCapture.CaptureWorldWithNativePixelCrop(world,
                    "m02-qi-que-night-native-fill-320x800", 320, 800, requirePictureAtVerticalEdges: true,
                    inspectRenderedCamera: rendered =>
                    {
                        AssertNativeFrameContains(rendered, qiQueWarehouse, player, qiQue);
                        float projectedWidth = rendered.WorldToViewportPoint(qiQueWarehouse.bounds.max).x -
                            rendered.WorldToViewportPoint(qiQueWarehouse.bounds.min).x;
                        Assert.That(projectedWidth * 320f, Is.EqualTo(240f).Within(4f),
                            "The 80-pixel facade needs a native 3x integer zoom plus side margin.");
                    });
                // Return to landscape in the same session to catch a stuck
                // portrait profile after a display rotation or target change.
                RpgFrameCapture.CaptureWorldWithNativePixelCrop(world,
                    "m02-qi-que-night-native-landscape-640x360", 640, 360, requirePictureAtVerticalEdges: true,
                    inspectRenderedCamera: rendered => AssertNativeFrameContains(rendered, qiQueWarehouse, player, qiQue));

                // Read through the actual warehouse entry before selecting its
                // real story action. The short entry may fit on a single page.
                night.LayoutForViewportAspect(320f / 800f);
                Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(30));
                Assert.That(((RectTransform)night.Pager.NextButton.transform).rect.size,
                    Is.EqualTo(new Vector2(144f, 76f)));
                box = AssertDarkPanel(authored, "M02 Qi Que dialogue box");
                ReadWarehousePages(night, warehouseCanvas, authored, box, capture: null);
                ClickWarehouseControl(warehouseCanvas, night.ProgressButton);
                Assert.That(night.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt));
                Assert.That(night.Night.DebtConfronted, Is.False);
                string warehouseLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(30),
                        "Changing language in portrait keeps the enlarged page text.");
                    CaptureWarehouseDebtComposition(world, warehouseCanvas, authored, box,
                        qiQueWarehouse, player, qiQue, "zh");
                    ReadWarehousePages(night, warehouseCanvas, authored, box,
                        "m02-qi-que-debt-320x800-overlay-zh", "船契");

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(30),
                        "Changing language in portrait keeps the enlarged page text.");
                    Assert.That(night.Pager.IsReading, Is.False,
                        "Switching language after finishing the debt passage keeps the story action usable.");
                    Assert.That(night.Pager.HasMorePages, Is.False);
                    CanvasGroup progressAfterSwitch = night.ProgressButton.GetComponent<CanvasGroup>();
                    Assert.That(night.ProgressButton.gameObject.activeInHierarchy &&
                        night.ProgressButton.interactable && progressAfterSwitch != null &&
                        progressAfterSwitch.alpha > 0.99f && progressAfterSwitch.blocksRaycasts, Is.True);

                    Assert.That(night.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt),
                        "Turning a page must not advance the story stage.");
                    Assert.That(night.Night.DebtConfronted, Is.False);
                    ClickWarehouseControl(warehouseCanvas, night.ProgressButton);
                    Assert.That(night.Night.Stage, Is.EqualTo(M02QiQueNightStage.OfferingCake));
                    Assert.That(night.Night.DebtConfronted, Is.True);
                    Assert.That(finished, Is.Zero);

                    // Verify a fresh English debt passage from page one through full portrait pagination and captures.
                    warehouseCanvas.gameObject.SetActive(false);
                    var englishNight = new M02QiQueNightView(root.transform, true, () => { }, onLocation: true);
                    try
                    {
                        englishNight.LayoutForViewportAspect(320f / 800f);
                        englishNight.Pager.FinishAll();
                        englishNight.ProgressButton.onClick.Invoke();
                        Assert.That(englishNight.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt));
                        Assert.That(englishNight.Pager.PageText.fontSize, Is.EqualTo(30));
                        Canvas englishCanvas = englishNight.Dialogue.GetComponentInParent<Canvas>();
                        var englishAuthored = (RectTransform)englishCanvas.transform.Find("M02 Qi Que warehouse canvas panel");
                        Rect englishBox = AssertDarkPanel(englishAuthored, "M02 Qi Que dialogue box");
                        CaptureWarehouseDebtComposition(world, englishCanvas, englishAuthored, englishBox,
                            qiQueWarehouse, player, qiQue, "en");
                        ReadWarehousePages(englishNight, englishCanvas, englishAuthored, englishBox,
                            "m02-qi-que-debt-320x800-overlay-en", "cleared the deed");
                    }
                    finally
                    {
                        englishNight.Dispose();
                        warehouseCanvas.gameObject.SetActive(true);
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(warehouseLanguage);
                    night.LayoutForViewportAspect(16f / 9f);
                }

                Assert.That(night.Pager.PageText.fontSize, Is.EqualTo(18),
                    "Landscape restores the existing type without reopening the warehouse.");
                Assert.That(((RectTransform)night.Pager.NextButton.transform).rect.size,
                    Is.EqualTo(new Vector2(64f, 26f)), "Landscape restores the existing hit target.");
                box = AssertDarkPanel(authored, "M02 Qi Que dialogue box");
                ReadWarehousePages(night, warehouseCanvas, authored, box, capture: null,
                    nativeRaycast: false);
                night.ProgressButton.onClick.Invoke();
                Assert.That(night.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));
                Assert.That(night.Night.ChartStudied, Is.True);
                Assert.That(finished, Is.Zero);
                ReadWarehousePages(night, warehouseCanvas, authored, box, capture: null,
                    nativeRaycast: false);
                night.ProgressButton.onClick.Invoke();
                Assert.That(night.Night.Stage, Is.EqualTo(M02QiQueNightStage.Finished));
                Assert.That(finished, Is.EqualTo(1));
                Assert.That(night.Night.DebtConfronted, Is.True);

                walk.Release();
                Assert.That(world.IsDisposed, Is.True, "Leaving Linchao releases the town.");
            }
            finally
            {
                desk?.Dispose();
                inquiry?.Dispose();
                review?.Dispose();
                night?.Dispose();
                if (walk != null)
                    walk.Release();
            }
        }

        [Test]
        public void ArchiveWalkHidesTheInquiryOnlyOnLocationAndCanBeCancelled()
        {
            var investigation = new M02BridgeInquiry();
            investigation.Begin();
            var view = new M02BridgeInquiryView(root.transform, investigation, _ => { }, onLocation: true);
            try
            {
                Transform canvas = root.transform.Find("M02 bridge evidence canvas");
                // Without a hook (no town) continue enters the archive at once.
                Assert.That(view.ContinueButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo("Continue to the harbor archive"));

                // A hook that cannot walk falls back to the card behaviour.
                view.ArchiveWalk = () => false;
                view.Refresh();
                view.ContinueButton.onClick.Invoke();
                Assert.That(view.WalkingToArchive, Is.False);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
                Assert.That(canvas.gameObject.activeSelf, Is.True);
            }
            finally
            {
                view.Dispose();
            }

            investigation = new M02BridgeInquiry();
            investigation.Begin();
            view = new M02BridgeInquiryView(root.transform, investigation, _ => { }, onLocation: true);
            try
            {
                Transform canvas = root.transform.Find("M02 bridge evidence canvas");
                view.ArchiveWalk = () => true;
                view.Refresh();
                view.ContinueButton.onClick.Invoke();
                Assert.That(view.WalkingToArchive, Is.True);
                Assert.That(canvas.gameObject.activeSelf, Is.False);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.FerryWarehouse));

                // The town was lost on the way: the warehouse comes back as it was.
                view.CancelArchiveWalk();
                Assert.That(view.WalkingToArchive, Is.False);
                Assert.That(canvas.gameObject.activeSelf, Is.True);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.FerryWarehouse));
                Assert.That(() => view.ArriveAtArchive(), Throws.Nothing);
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.FerryWarehouse),
                    "A stale arrival cannot move the inquiry.");

                view.ContinueButton.onClick.Invoke();
                Assert.That(view.WalkingToArchive, Is.True);
                view.Dispose();
                Assert.That(() => view.ArriveAtArchive(), Throws.Nothing, "Arriving after disposal is ignored.");
                Assert.That(() => view.CancelArchiveWalk(), Throws.Nothing);
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void HarborVisitOnlyWalksOnLocationAndCanLeaveTheTown()
        {
            int walks = 0;
            Func<M02HarborPlace, Action, bool> hook = (place, arrived) =>
            {
                walks++;
                return true;
            };
            using (var card = new M02HarborVisit(root.transform, M01PensionChoice.LeaveWithoutDecision, () => { },
                       false, hook))
            {
                Assert.That(card.OnLocation, Is.False, "Off location the walk hook is ignored.");
                Assert.That(card.IsWalking, Is.False);
            }
            using (var onLocation = new M02HarborVisit(root.transform, M01PensionChoice.LeaveWithoutDecision,
                       () => { }, true, hook))
            {
                Assert.That(onLocation.OnLocation, Is.True);
                Assert.That(onLocation.WalkingTo, Is.Null, "Nothing walks before Han Qiao's desk is left.");
                Assert.That(() => onLocation.CancelWalk(), Throws.Nothing);
                onLocation.LeaveLocation();
                Assert.That(onLocation.OnLocation, Is.False, "Without the town the rest of M02 uses its cards.");
            }
            Assert.That(walks, Is.Zero);
        }

        // ------------------------------------------------------------ the host

        [Test]
        public void NightWalkToQiQueOpensOnLocationAndReleasesTheTownWhenSheIsDone()
        {
            // No completion callback: finishing the night must not walk on
            // into Lu Jun's camp in this probe.
            var continuation = root.AddComponent<ReturnOpeningContinuation>();
            Invoke(continuation, "WalkToQiQueAtNight", true);
            LinchaoTownWalk walk = continuation.ActiveTownWalk;
            Assert.That(walk, Is.Not.Null, "Without a held M02 town a night walk starts from the harbor office.");
            Assert.That(walk.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
            Assert.That(walk.ObjectiveText, Does.Contain("dock warehouse"));
            Assert.That(continuation.ActiveQiQueNight, Is.Null, "Qi Que is reached on foot.");
            walk.PlaceAtTarget();
            Assert.That(walk.TryArrive(), Is.True);

            M02QiQueNightView night = continuation.ActiveQiQueNight;
            Assert.That(night, Is.Not.Null);
            Assert.That(night.OnLocation, Is.True);
            Assert.That(continuation.ActiveSceneBackdrop, Is.SameAs(walk));
            Assert.That(walk.IsHolding, Is.True);
            Assert.That(walk.World.HostsScene, Is.True);
            LinchaoSquareWorld world = walk.World;
            for (int i = 0; i < 4; i++)
                night.ProgressButton.onClick.Invoke();
            Assert.That(continuation.ActiveQiQueNight, Is.Null);
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null, "Finishing the night leaves Linchao.");
            Assert.That(world.IsDisposed, Is.True);
        }

        [Test]
        public void HeldHarborTownWalksOnToQiQueAndRecoversWhenTheTownIsLost()
        {
            var continuation = root.AddComponent<ReturnOpeningContinuation>();
            SetOnFinished(continuation);
            LinchaoTownWalk held = HoldTownAtTheFrontHall(continuation);
            Invoke(continuation, "WalkToQiQueAtNight", false);
            Assert.That(continuation.ActiveTownWalk, Is.Null, "The held M02 town walks on; no new town is built.");
            Assert.That(held.IsHolding, Is.False);
            Assert.That(held.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
            held.PlaceAtTarget();
            Assert.That(held.TryArrive(), Is.True);
            M02QiQueNightView night = continuation.ActiveQiQueNight;
            Assert.That(night, Is.Not.Null);
            Assert.That(night.OnLocation, Is.True);
            Assert.That(night.Night.DebtAlreadyKnown, Is.False);

            // Now remove the actual held town while Qi Que is still speaking.
            // The dialogue and its page stay open instead of showing the entry scene.
            var activePager = root.GetComponentsInChildren<RpgDialoguePager>(false)
                .Single(pager => pager.PageCount > 0);
            int page = activePager.PageIndex;
            bool couldProgress = night.ProgressButton.IsInteractable();
            var canvas = activePager.GetComponentInParent<Canvas>();
            var background = canvas.transform.Find(canvas.name + " backdrop").GetComponent<Image>();
            Assert.That(background.color.a, Is.Zero);
            held.World.Dispose();
            Assert.That(held != null, Is.True, "The controller outlives the disposed world.");
            Invoke(continuation, "RecoverLostHarborWalk");
            Assert.That(held == null, Is.True, "Recovery removes the abandoned walk controller.");
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null);
            Assert.That(continuation.ActiveQiQueNight, Is.SameAs(night));
            Assert.That(activePager.PageIndex, Is.EqualTo(page));
            Assert.That(background.color, Is.EqualTo(RpgUiTheme.DefaultBackdropColor));
            Assert.That(background.raycastTarget, Is.False);
            Assert.That(background.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(background.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(night.ProgressButton.IsInteractable(), Is.EqualTo(couldProgress));
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m02-qi-que-night-after-town-loss");

            Invoke(continuation, "CloseOpening");
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null, "Closing the opening releases the town.");
            Assert.That(held == null, Is.True);

            // The town is torn down while the player walks: Qi Que opens on her card.
            continuation = root.AddComponent<ReturnOpeningContinuation>();
            SetOnFinished(continuation);
            held = HoldTownAtTheFrontHall(continuation);
            Invoke(continuation, "WalkToQiQueAtNight", true);
            Assert.That(continuation.ActiveQiQueNight, Is.Null);
            held.Release();
            Invoke(continuation, "RecoverLostHarborWalk");
            Assert.That(continuation.ActiveQiQueNight, Is.Not.Null);
            Assert.That(continuation.ActiveQiQueNight.OnLocation, Is.False);
            Assert.That(continuation.ActiveQiQueNight.Night.DebtAlreadyKnown, Is.True);
        }

        [Test]
        public void HarborWalksReleaseTheTownWhenTheVisitIsGoneOrTheSceneFailsToOpen()
        {
            var continuation = root.AddComponent<ReturnOpeningContinuation>();
            SetOnFinished(continuation);
            var visit = new M02HarborVisit(root.transform, M01PensionChoice.LeaveWithoutDecision, () => { },
                true, (place, arrived) => false);
            SetField(continuation, "harborVisit", visit);

            // A scene that throws on arrival releases the town and restores UI input.
            LinchaoTownWalk held = HoldTownAtTheFrontHall(continuation);
            Func<M02HarborPlace, Action, bool> walkHarborTo = WalkHarborTo(continuation);
            Assert.That(walkHarborTo(M02HarborPlace.FerryWarehouse,
                () => throw new InvalidOperationException("scene failed")), Is.True);
            Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True, "The player walks.");
            held.PlaceAtTarget();
            Assert.Throws<InvalidOperationException>(() => held.TryArrive());
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null);
            Assert.That(held == null, Is.True, "The town is not left frozen behind nothing.");
            Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
            Assert.That(visit.OnLocation, Is.False, "The rest of M02 opens on its cards.");

            // Without a held town the visit is told to use its cards.
            visit.Dispose();
            visit = new M02HarborVisit(root.transform, M01PensionChoice.LeaveWithoutDecision, () => { },
                true, (place, arrived) => false);
            SetField(continuation, "harborVisit", visit);
            Assert.That(WalkHarborTo(continuation)(M02HarborPlace.FrontHall, () => Assert.Fail("No walk.")),
                Is.False);
            Assert.That(visit.OnLocation, Is.False);

            // The visit is disposed while the player walks: arriving releases the town.
            visit.Dispose();
            visit = new M02HarborVisit(root.transform, M01PensionChoice.LeaveWithoutDecision, () => { },
                true, (place, arrived) => false);
            SetField(continuation, "harborVisit", visit);
            held = HoldTownAtTheFrontHall(continuation);
            int arrivedScenes = 0;
            Assert.That(WalkHarborTo(continuation)(M02HarborPlace.HarborArchive, () => arrivedScenes++), Is.True);
            Assert.That(held.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
            visit.Dispose();
            held.PlaceAtTarget();
            Assert.That(held.TryArrive(), Is.True);
            Assert.That(arrivedScenes, Is.Zero);
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null);
            Assert.That(held == null, Is.True);
        }

        // ------------------------------------------------------------ default layouts

        [Test]
        public void DefaultM02LayoutsKeepTheirPaperCards()
        {
            var desk = new M02HarborDeskView(root.transform, M01PensionChoice.RegisterLivingIdentity, _ => { });
            var investigation = new M02BridgeInquiry();
            investigation.Begin();
            var inquiry = new M02BridgeInquiryView(root.transform, investigation, _ => { });
            var review = new M02MissingReturnView(root.transform, M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { });
            var night = new M02QiQueNightView(root.transform, true, () => { });
            try
            {
                Assert.That(desk.OnLocation || inquiry.OnLocation || review.OnLocation || night.OnLocation, Is.False);
                foreach (string canvasName in new[]
                         {
                             "M02 harbor desk canvas", "M02 bridge evidence canvas", "M02 missing-return canvas",
                             "M02 Qi Que warehouse canvas",
                         })
                {
                    Transform canvas = root.transform.Find(canvasName);
                    Assert.That(canvas, Is.Not.Null, canvasName);
                    Assert.That(canvas.Find(canvasName + " backdrop").GetComponent<Image>().color.a,
                        Is.GreaterThan(0.9f), canvasName);
                    Assert.That(canvas.Find(canvasName + " panel").Find(canvasName + " paper")
                        .GetComponent<Image>().color.a, Is.GreaterThan(0.9f), canvasName);
                }
                Assert.That(root.GetComponentsInChildren<Transform>(true)
                    .Any(t => t.name.EndsWith(" dialogue box") || t.name.EndsWith(" nameplate") ||
                              t.name.EndsWith(" portrait frame") || t.name.EndsWith(" choice panel")), Is.False);

                // The card positions are the ones the cards always had.
                Assert.That(Position(desk.GetActionButton(0)), Is.EqualTo(new Vector2(0f, -58f)));
                Assert.That(Position(desk.GetActionButton(3)), Is.EqualTo(new Vector2(0f, -58f - 3 * 43f)));
                Assert.That(Position(desk.LeaveButton), Is.EqualTo(new Vector2(0f, -230f)));
                Assert.That(desk.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 74f)));
                Assert.That(desk.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(696f, 206f)));
                Assert.That(desk.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 74f)));
                Assert.That(Position(inquiry.GetEvidenceButton(2)), Is.EqualTo(new Vector2(0f, -69f - 53f * 2)));
                Assert.That(Position(inquiry.ContinueButton), Is.EqualTo(new Vector2(0f, -225f)));
                Assert.That(inquiry.Narrative.rectTransform.sizeDelta, Is.EqualTo(new Vector2(692f, 205f)));
                Assert.That(Position(review.RequestButton), Is.EqualTo(new Vector2(0f, -90f)));
                Assert.That(Position(review.StampButton), Is.EqualTo(new Vector2(0f, -150f)));
                Assert.That(Position(review.LeaveButton), Is.EqualTo(new Vector2(0f, -211f)));
                Assert.That(review.Narrative.rectTransform.sizeDelta, Is.EqualTo(new Vector2(678f, 225f)));
                Assert.That(Position(night.ProgressButton), Is.EqualTo(new Vector2(0f, -213f)));
                Assert.That(night.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(678f, 265f)));

                // The card's desk text keeps the opening above each answer.
                desk.GetActionButton((int)M02HarborDeskAction.AskAboutQiQueShip).onClick.Invoke();
                Assert.That(desk.Dialogue.text, Does.Contain("abacus"));
                Assert.That(desk.Dialogue.text, Does.Contain("mortgaged"));

                // The card never walks: continue enters the archive directly.
                inquiry.ArchiveWalk = () =>
                {
                    Assert.Fail("The card never walks.");
                    return true;
                };
                inquiry.Refresh();
                Assert.That(inquiry.ContinueButton.GetComponentInChildren<Text>().text,
                    Is.EqualTo("Continue to the harbor archive"));
                inquiry.ContinueButton.onClick.Invoke();
                Assert.That(investigation.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
                Assert.That(inquiry.WalkingToArchive, Is.False);
            }
            finally
            {
                desk.Dispose();
                inquiry.Dispose();
                review.Dispose();
                night.Dispose();
            }
        }

        // ------------------------------------------------------------ helpers

        // A held town walk standing at Han Qiao's door in the front hall, as
        // the M02 review leaves it, registered as the continuation's backdrop.
        private LinchaoTownWalk HoldTownAtTheFrontHall(ReturnOpeningContinuation continuation)
        {
            LinchaoTownWalk walk = LinchaoTownWalk.Begin(continuation.transform, "M02 held probe walk",
                M02HarborTown.ArchiveDoorMarker, M02HarborTown.HarborOfficeDoorMarker, "Walk.", "走。",
                () => { }, holdWorldOnArrival: true);
            Assert.That(walk, Is.Not.Null);
            walk.PlaceAtTarget();
            Assert.That(walk.TryArrive(), Is.True);
            Assert.That(M02HarborTown.TakePlace(walk, M02HarborPlace.FrontHall), Is.True);
            SetField(continuation, "sceneBackdrop", walk);
            return walk;
        }

        private static Func<M02HarborPlace, Action, bool> WalkHarborTo(ReturnOpeningContinuation continuation)
        {
            MethodInfo method = typeof(ReturnOpeningContinuation).GetMethod("WalkHarborTo",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (Func<M02HarborPlace, Action, bool>)Delegate.CreateDelegate(
                typeof(Func<M02HarborPlace, Action, bool>), continuation, method);
        }

        private static void Invoke(ReturnOpeningContinuation continuation, string name, params object[] args)
        {
            MethodInfo method = typeof(ReturnOpeningContinuation).GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, name);
            try
            {
                method.Invoke(continuation, args);
            }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                throw error.InnerException;
            }
        }

        private static void SetField(ReturnOpeningContinuation continuation, string name, object value)
        {
            FieldInfo field = typeof(ReturnOpeningContinuation).GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(continuation, value);
        }

        private static void SetOnFinished(ReturnOpeningContinuation continuation) =>
            SetField(continuation, "onFinished", new Action(() => { }));

        private static Vector2 Position(Button button) => ((RectTransform)button.transform).anchoredPosition;

        private RectTransform NewStage(out Image player)
        {
            var canvas = new GameObject("M02 town probe canvas", typeof(RectTransform), typeof(Canvas))
                .GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var view = new GameObject("M02 town probe authored view", typeof(RectTransform));
            view.transform.SetParent(canvas.transform, false);
            var go = new GameObject("M00 player", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(view.transform, false);
            player = go.GetComponent<Image>();
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            player.sprite = art != null ? art.FerryGuideIdle : null;
            player.rectTransform.anchorMin = player.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            player.rectTransform.anchoredPosition = new Vector2(-45f, 12f);
            player.rectTransform.sizeDelta = new Vector2(32f, 48f);
            return (RectTransform)view.transform;
        }

        private static void AssertLight(LinchaoSquareWorld world, LinchaoTimeOfDay time)
        {
            Light2D global = world.GlobalLight;
            Assert.That(global, Is.Not.Null, "The town brings its own sky light.");
            Assert.That(global.lightType, Is.EqualTo(Light2D.LightType.Global));
            Assert.That(global.color, Is.EqualTo(LinchaoSquareWorld.LightColorAt(time)), time.ToString());
            Assert.That(global.intensity, Is.EqualTo(LinchaoSquareWorld.LightIntensityAt(time)), time.ToString());
            Assert.That(world.WorldCamera.backgroundColor, Is.EqualTo(LinchaoSquareWorld.SkyColorAt(time)));
            Assert.That(world.WorldRoot.GetComponentsInChildren<Light2D>(true)
                .Count(light => light.lightType == Light2D.LightType.Global), Is.EqualTo(1));
        }

        private static int PointLights(LinchaoSquareWorld world) =>
            world.WorldRoot.GetComponentsInChildren<Light2D>(false)
                .Count(light => light.lightType == Light2D.LightType.Point);

        private static float LanternIntensity(LinchaoSquareWorld world) =>
            world.WorldRoot.GetComponentsInChildren<Light2D>(false)
                .Where(light => light.transform.parent != null && light.transform.parent.name == "Linchao lantern glow")
                .Max(light => light.intensity);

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
                foreach (Vector2Int next in new[]
                         {
                             cell + Vector2Int.right, cell + Vector2Int.left, cell + Vector2Int.up, cell + Vector2Int.down,
                         })
                    if (!map.IsBlocked(next.x, next.y) && seen.Add(next))
                        queue.Enqueue(next);
            }
            return seen;
        }

        private static SpriteRenderer PlayerSprite(RpgStageWorld world) =>
            world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.gameObject.name == PlayerSpriteName);

        private static void AssertFraming(RpgStageWorld world, SpriteRenderer player, float drop, float shift)
        {
            Vector3 pivot = player.transform.localPosition;
            Vector3 focus = world.CameraFocus.localPosition;
            Assert.That(pivot.y - focus.y, Is.EqualTo(drop).Within(0.001f), "camera drop below the player");
            Assert.That(focus.x - pivot.x, Is.EqualTo(shift).Within(0.001f), "camera shift right of the player");
        }

        // The choice column sized for the most answers a scene offers, with its border.
        private static Rect ChoiceColumn(int count)
        {
            Vector2 size = RpgUiTheme.ChoiceColumnSize(count) +
                2f * RpgUiTheme.DialogueBorderWidth * Vector2.one;
            Vector2 centre = RpgUiTheme.ChoiceColumnPosition(count);
            return new Rect(centre - size * 0.5f, size);
        }

        private static void CaptureWarehouseDebtComposition(LinchaoSquareWorld world, Canvas canvas,
            RectTransform authored, Rect logicalBox, SpriteRenderer warehouse, SpriteRenderer player,
            SpriteRenderer qiQue, string language)
        {
            const int width = 320, height = 800;
            Assert.That(world.Map.TryGetMarker(M02HarborTown.QiQueWarehouseDoorMarker, out Vector2Int door),
                Is.True);
            RpgFrameCapture.CaptureWorldWithNativePixelCrop(world,
                "m02-qi-que-debt-320x800-composed-" + language, width, height,
                requirePictureAtVerticalEdges: true, overlayCanvas: canvas, inspectRenderedCamera: camera =>
                {
                    AssertNativeFrameContains(camera, warehouse, player, qiQue);
                    Rect ProjectCanvasRect(RectTransform rect)
                    {
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                        Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                    }
                    Rect panel = ProjectCanvasRect((RectTransform)authored.Find("M02 Qi Que dialogue box"));
                    Rect name = ProjectCanvasRect((RectTransform)authored.Find("M02 Qi Que nameplate"));
                    Rect screen = new Rect(0f, 0f, width, height);
                    Assert.That(panel.width, Is.EqualTo(logicalBox.width / 3f).Within(2f));
                    Assert.That(ContainsRect(screen, panel) && ContainsRect(screen, name), Is.True);
                    Vector3 doorWorld = world.GroundTilemap.GetCellCenterWorld(new Vector3Int(door.x, door.y, 0));
                    Vector3 doorScreen = camera.WorldToScreenPoint(doorWorld);
                    Assert.That(doorScreen.z, Is.GreaterThan(0f));
                    var doorway = new Rect(doorScreen.x - 24f, doorScreen.y - 24f, 48f, 48f);
                    Assert.That(ContainsRect(screen, doorway) && !doorway.Overlaps(panel) &&
                        !doorway.Overlaps(name), Is.True, "The actual door cell stays clear of the dialogue.");
                    foreach (SpriteRenderer sprite in new[] { warehouse, player, qiQue })
                    {
                        Vector3 min = camera.WorldToScreenPoint(sprite.bounds.min);
                        Vector3 max = camera.WorldToScreenPoint(sprite.bounds.max);
                        Rect projected = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                        Assert.That(!projected.Overlaps(panel) && !projected.Overlaps(name), Is.True, sprite.name);
                    }
                });
        }

        private static void AssertNativeFrameContains(Camera camera, params SpriteRenderer[] sprites)
        {
            foreach (var sprite in sprites)
            {
                var min = camera.WorldToViewportPoint(sprite.bounds.min);
                var max = camera.WorldToViewportPoint(sprite.bounds.max);
                Assert.That(min.z, Is.GreaterThan(0f), sprite.name + " must be in front of the rendered camera.");
                Assert.That(min.x, Is.GreaterThan(0.01f), sprite.name + " is clipped on the left.");
                Assert.That(max.x, Is.LessThan(0.99f), sprite.name + " is clipped on the right.");
                Assert.That(min.y, Is.GreaterThan(0.01f), sprite.name + " is clipped at the bottom.");
                Assert.That(max.y, Is.LessThan(0.99f), sprite.name + " is clipped at the top.");
            }
        }

        // Find an authored map prop by its stable sprite name and cell pivot.
        private static SpriteRenderer MapProp(LinchaoSquareWorld world, string propName, int x, int y)
        {
            Vector2 pivot = new Vector2(x + 0.5f, y);
            return world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(renderer => renderer.gameObject.name == "Linchao prop " + propName &&
                    Vector2.Distance((Vector2)renderer.transform.localPosition, pivot) < 0.001f);
        }

        // The player and speaker are not enough: the door they meet at and
        // the actual building must remain visible outside the dialogue UI.
        private static void AssertDoorAndBuildingInFreeBand(LinchaoSquareWorld world, string doorMarker,
            SpriteRenderer building, Rect box, Rect nameplate, Rect? column, string beat,
            int width = 960, int height = 540)
        {
            Assert.That(building, Is.Not.Null, beat + " building");
            Assert.That(building.sprite, Is.Not.Null, beat + " building sprite");
            AssertCastInFreeBand(world, new[] { building }, box, nameplate, column,
                beat + " building", width, height);

            Assert.That(world.Map.TryGetMarker(doorMarker, out Vector2Int door), Is.True, doorMarker);
            Camera camera = world.WorldCamera;
            camera.aspect = (float)width / height;
            try
            {
                world.Sync();
                world.SnapCameraToFocus();
                Vector3 doorWorld = world.GroundTilemap.GetCellCenterWorld(new Vector3Int(door.x, door.y, 0));
                Vector3 viewport = camera.WorldToViewportPoint(doorWorld);
                Rect doorCell = new Rect((viewport.x - 0.5f) * width - 24f,
                    (viewport.y - 0.5f) * height - 24f, 48f, 48f);
                Rect screen = new Rect(-width * 0.5f, -height * 0.5f, width, height);
                string where = doorMarker + " at " + beat + " " + doorCell;
                Assert.That(viewport.z, Is.GreaterThan(0f), where + " must be in front of the camera.");
                Assert.That(ContainsRect(screen, doorCell), Is.True, where + " must be fully on screen.");
                Assert.That(doorCell.Overlaps(box), Is.False, where + " is hidden by the dialogue box " + box);
                Assert.That(doorCell.Overlaps(nameplate), Is.False, where + " is hidden by the nameplate " + nameplate);
                if (column.HasValue)
                    Assert.That(doorCell.Overlaps(column.Value), Is.False,
                        where + " is hidden by the choice column " + column.Value);
            }
            finally
            {
                camera.ResetAspect();
            }
        }

        // Project each sprite's bounds through the world camera exactly as
        // the GameView capture frames it (3x integer zoom from 320x180,
        // camera snapped to its framing target) into authored UI coordinates,
        // and require it fully on screen and clear of the dialogue UI.
        private static void AssertCastInFreeBand(RpgStageWorld world, IEnumerable<SpriteRenderer> cast,
            Rect box, Rect nameplate, Rect? column, string beat, int width = 960, int height = 540)
        {
            Camera camera = world.WorldCamera;
            Assert.That(camera, Is.Not.Null);
            camera.aspect = (float)width / height;
            try
            {
                world.Sync();
                world.SnapCameraToFocus();
                Vector3 eye = camera.transform.position;
                var screen = new Rect(-width * 0.5f, -height * 0.5f, width, height);
                foreach (SpriteRenderer person in cast)
                {
                    Assert.That(person.gameObject.activeInHierarchy && person.enabled, Is.True, person.name + " at " + beat);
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

        // The visible answers sit in a panel that fits the column sized for
        // the scene's most answers, above the dialogue box.
        private static void AssertAnswersInColumn(RectTransform authored, Rect box, Rect column, string panelName,
            Button[] visible, int maxAnswers)
        {
            var panel = (RectTransform)authored.Find(panelName);
            Assert.That(panel, Is.Not.Null, panelName);
            Rect panelRect = Relative(authored, panel);
            Assert.That(ContainsRect(column, panelRect), Is.True, "The choice panel fits the column " + column);
            Assert.That(ContainsRect(ChoiceColumn(maxAnswers), panelRect), Is.True);
            Assert.That(panelRect.yMin, Is.GreaterThanOrEqualTo(box.yMax - 1f), "The column sits above the dialogue box.");
            foreach (Button answer in visible)
            {
                Assert.That(answer.gameObject.activeSelf, Is.True, answer.name);
                Rect bounds = Relative(authored, answer.transform);
                Assert.That(ContainsRect(panelRect, bounds), Is.True, answer.name + " sits in the choice panel.");
                Text label = answer.GetComponentInChildren<Text>(true);
                Assert.That(label.text, Is.Not.Empty, answer.name);
                Assert.That(label.resizeTextForBestFit, Is.True, answer.name + " must shrink to fit.");
            }
        }

        // The story text, the portrait and the action row live in the dialogue box.
        private static void AssertInBox(RectTransform authored, Rect box, params Transform[] parts)
        {
            foreach (Transform part in parts)
            {
                if (part == null || !part.gameObject.activeInHierarchy)
                    continue;
                Assert.That(ContainsRect(box, Relative(authored, part)), Is.True, part.name + " belongs in the dialogue box.");
            }
            Text text = parts.Select(p => p != null ? p.GetComponent<Text>() : null).FirstOrDefault(t => t != null);
            if (text != null)
            {
                Assert.That(text.text, Is.Not.Empty);
                Assert.That(text.color.grayscale, Is.GreaterThan(0.7f), "Dialogue text is light on the dark box.");
            }
        }

        private RectTransform AssertTransparentCanvas(string canvasName)
        {
            Transform canvas = root.transform.Find(canvasName);
            Assert.That(canvas, Is.Not.Null, canvasName);
            AssertTransparent(canvas.Find(canvasName + " backdrop"));
            var authored = (RectTransform)canvas.Find(canvasName + " panel");
            Assert.That(authored, Is.Not.Null);
            AssertTransparent(authored.Find(canvasName + " paper"));
            return authored;
        }

        private static void AssertTransparent(Transform panel)
        {
            Assert.That(panel, Is.Not.Null);
            Image image = panel.GetComponent<Image>();
            Assert.That(image.color.a, Is.EqualTo(0f), panel.name + " must let the town show through.");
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

        private static void AssertHarborPortraitBody(RpgDialoguePager pager, Vector2 desktopSize,
            Vector2 desktopPosition)
        {
            Assert.That(pager.PageText.fontSize, Is.EqualTo(M02HarborDeskView.OnLocationPortraitTextSize));
            Assert.That(pager.PageText.fontSize, Is.GreaterThan(M02HarborDeskView.OnLocationTextSize));
            CanvasScaler scaler = pager.PageText.canvas.GetComponent<CanvasScaler>();
            float nativeScale = Mathf.Min(320f / scaler.referenceResolution.x, 800f / scaler.referenceResolution.y);
            Assert.That(pager.PageText.resizeTextForBestFit, Is.False,
                "Readability cannot depend on Best Fit silently shrinking a story page.");
            Assert.That(pager.PageText.fontSize * nativeScale, Is.GreaterThanOrEqualTo(10f - 0.01f),
                "Both locale paths must reach ten display pixels on the 320x800 reference.");
            Assert.That(pager.PageText.rectTransform.sizeDelta, Is.EqualTo(desktopSize));
            Assert.That(pager.PageText.rectTransform.anchoredPosition, Is.EqualTo(desktopPosition));
        }

        private static Rect AssertHarborPortraitChoices(RectTransform authored, Rect box, Button[] visible)
        {
            Rect panel = Relative(authored, authored.Find("M02 harbor desk choice panel"));
            Rect desktop = ChoiceColumn(5);
            Assert.That(panel.xMin, Is.EqualTo(desktop.xMin).Within(1f));
            Assert.That(panel.xMax, Is.EqualTo(desktop.xMax).Within(1f));
            Assert.That(panel.yMin, Is.GreaterThanOrEqualTo(box.yMax - 1f));
            float priorBottom = panel.yMax;
            var generator = new TextGenerator();
            foreach (Button answer in visible)
            {
                Rect target = Relative(authored, answer.transform);
                Assert.That(answer.gameObject.activeSelf && answer.interactable, Is.True);
                Assert.That(ContainsRect(panel, target), Is.True, answer.name);
                Assert.That(target.yMax, Is.LessThan(priorBottom), answer.name + " has a clear gap above it.");
                priorBottom = target.yMin;
                Text label = answer.GetComponentInChildren<Text>(true);
                Assert.That(label.text, Is.Not.Empty);
                Assert.That(label.fontSize, Is.GreaterThan(16));
                Vector2 extent = label.rectTransform.rect.size;
                TextGenerationSettings settings = label.GetGenerationSettings(extent);
                settings.resizeTextForBestFit = false;
                settings.fontSize = label.fontSize;
                settings.scaleFactor = 1f;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(generator.GetPreferredHeight(label.text, settings),
                    Is.LessThanOrEqualTo(extent.y + 0.5f), answer.name + " fits at its full portrait size.");
            }
            return panel;
        }

        private static void AssertM02NativeHitTargets(Canvas canvas, Button[] visible, Button[] hidden = null,
            Button activate = null, float minimumHeight = 31.95f)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return; // The paired native-frame gate must run with a graphics device.
            const int width = 320;
            const int height = 800;
            var cameraObject = new GameObject("M02 native raycast probe", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();

                var hits = new List<RaycastResult>();
                var probe = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                Button Hit(Vector2 point)
                {
                    hits.Clear();
                    probe.position = point;
                    raycaster.Raycast(probe, hits);
                    if (hits.Count == 0)
                        return null;
                    var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                    return handler == null ? null : handler.GetComponent<Button>();
                }

                var corners = new Vector3[4];
                float previousBottom = height;
                foreach (Button answer in visible)
                {
                    ((RectTransform)answer.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    float x = (low.x + high.x) * 0.5f;
                    Assert.That(high.y - low.y, Is.GreaterThanOrEqualTo(minimumHeight), answer.name);
                    Assert.That(low.x >= 0f && high.x <= width && low.y >= 0f && high.y <= height,
                        Is.True, answer.name + " must be reachable on screen.");
                    Assert.That(Hit(new Vector2(x, low.y + 1f)), Is.SameAs(answer), answer.name + " lower edge.");
                    Assert.That(Hit(new Vector2(x, high.y - 1f)), Is.SameAs(answer), answer.name + " upper edge.");
                    if (previousBottom < height)
                        Assert.That(Hit(new Vector2(x, (previousBottom + high.y) * 0.5f)), Is.Null,
                            "The gap between the topic buttons must not activate a neighbor.");
                    previousBottom = low.y;
                }
                if (hidden != null)
                {
                    hits.Clear();
                    // Hidden topics must not return click handlers even while their old positions exist.
                    foreach (Button answer in hidden)
                    {
                        Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, answer.transform.position);
                        Assert.That(Hit(point), Is.Not.SameAs(answer));
                    }
                }
                if (activate != null)
                {
                    ((RectTransform)activate.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Button hit = Hit(new Vector2((low.x + high.x) * 0.5f, low.y + 1f));
                    Assert.That(hit, Is.SameAs(activate));
                    Assert.That(ExecuteEvents.Execute(hit.gameObject, probe, ExecuteEvents.pointerClickHandler),
                        Is.True, "Use the actual handler resolved by the native raycast.");
                }
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                scaler.enabled = oldScaler;
                canvas.scaleFactor = oldScale;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(cameraObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void ReadFullHarborOpening(M02HarborDeskView desk, RpgDialoguePager pager,
            Button[] topics, RectTransform authored, Rect box)
        {
            var read = new System.Text.StringBuilder();
            var generator = new TextGenerator();
            int count = pager.PageCount;
            for (int i = 0; i < count; ++i)
            {
                pager.RevealPage();
                Assert.That(pager.PageIndex, Is.EqualTo(i));
                Assert.That(desk.LeaveButton.gameObject.activeSelf, Is.True,
                    "Leaving remains possible before the full conversation is read.");
                Text body = pager.PageText;
                Assert.That(body.gameObject.activeInHierarchy && body.enabled, Is.True);
                Assert.That(body.text, Is.Not.Empty, "The revealed story page must actually be rendered.");
                // Speaker pages put the name in the plate instead of the body.
                read.Append(pager.CurrentPage);
                Vector2 size = body.rectTransform.rect.size;
                TextGenerationSettings settings = body.GetGenerationSettings(size);
                settings.resizeTextForBestFit = false;
                settings.fontSize = body.fontSize;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                // Pages are broken for the scale they are drawn at.
                settings.scaleFactor = body.pixelsPerUnit > 0f ? body.pixelsPerUnit : 1f;
                Assert.That(generator.GetPreferredHeight(body.text, settings) / settings.scaleFactor,
                    Is.LessThanOrEqualTo(size.y + 0.5f),
                    "Every printed page fits its actual body height above the Next control.");
                AssertPageFooterClear(authored, box, pager);
                if (i + 1 == count)
                {
                    Assert.That(topics.All(t => t.gameObject.activeSelf && t.interactable &&
                        t.GetComponent<CanvasGroup>().alpha > 0.99f && t.GetComponent<CanvasGroup>().blocksRaycasts), Is.True);
                    Assert.That(pager.NextButton.gameObject.activeSelf, Is.False);
                }
                else
                {
                    Assert.That(topics.All(t => t.GetComponent<CanvasGroup>().alpha == 0f &&
                        !t.GetComponent<CanvasGroup>().blocksRaycasts), Is.True,
                        "The shared pager keeps hidden choices alive but makes them non-clickable.");
                    Assert.That(desk.PreferredFocusTarget, Is.SameAs(pager.NextButton));
                    pager.NextButton.onClick.Invoke();
                }
            }

            Assert.That(WithoutLayoutWhitespace(read.ToString()),
                Is.EqualTo(WithoutLayoutWhitespace(pager.FullText)),
                "The larger font may repaginate but must not omit or rewrite any words.");
        }

        private static string WithoutLayoutWhitespace(string text) =>
            new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

        private static void ClickWarehouseControl(Canvas canvas, Button control, float minimumHeight = 3f,
            Button hidden = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                control.onClick.Invoke(); // Model/text proof only on no-graphics runs.
            else
                AssertM02NativeHitTargets(canvas, new[] { control },
                    hidden: hidden == null ? null : new[] { hidden }, activate: control,
                    minimumHeight: minimumHeight);
        }

        private static void ReadWarehousePages(M02QiQueNightView night, Canvas canvas,
            RectTransform authored, Rect box, string capture, string expectedPhrase = null,
            bool nativeRaycast = true)
        {
            RpgDialoguePager pager = night.Pager;
            pager.Sync();
            Assert.That(pager.PageIndex, Is.Zero, "A new localized story passage starts at page one.");
            int count = pager.PageCount;
            if (capture != null)
            {
                Assert.That(count, Is.GreaterThan(1), "The debt dialogue has an actual page-turn control.");
                var scaler = canvas.GetComponent<CanvasScaler>();
                float nativeScale = Mathf.Min(320f / scaler.referenceResolution.x, 800f / scaler.referenceResolution.y);
                Assert.That(pager.PageText.fontSize * nativeScale, Is.GreaterThanOrEqualTo(10f - 0.01f),
                    "The warehouse debt prose should reach ten display pixels at the portrait reference.");
            }
            var read = new System.Text.StringBuilder();
            var visible = new System.Text.StringBuilder();
            var generator = new TextGenerator();
            float densestFooterPage = -1f;
            int densestLength = -1;
            for (int page = 0; page < count; page++)
            {
                pager.RevealPage();
                Assert.That(pager.PageIndex, Is.EqualTo(page));
                read.Append(pager.CurrentPage);
                Text body = pager.PageText;
                visible.Append(body.text);
                Assert.That(body.gameObject.activeInHierarchy && body.enabled, Is.True);
                Vector2 size = body.rectTransform.rect.size;
                var settings = body.GetGenerationSettings(size);
                settings.resizeTextForBestFit = false;
                settings.fontSize = body.fontSize;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                // Pages are broken for the scale they are drawn at.
                settings.scaleFactor = body.pixelsPerUnit > 0f ? body.pixelsPerUnit : 1f;
                float height = generator.GetPreferredHeight(body.text, settings) / settings.scaleFactor;
                Assert.That(height, Is.GreaterThan(0f).And.LessThanOrEqualTo(size.y + 0.5f),
                    "The full visible page fits above the footer.");
                AssertPageFooterClear(authored, box, pager);

                if (page + 1 < count)
                {
                    Assert.That(pager.NextButton.gameObject.activeInHierarchy && pager.NextButton.interactable, Is.True);
                    if (capture != null &&
                        (height > densestFooterPage || (Mathf.Approximately(height, densestFooterPage) &&
                            body.text.Length > densestLength)))
                    {
                        // Keep the densest page that actually has a footer; this
                        // is the live scene's Editor overlay, not a Player capture.
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, capture, 320, 800);
                        densestFooterPage = height;
                        densestLength = body.text.Length;
                    }
                    if (nativeRaycast)
                        ClickWarehouseControl(canvas, pager.NextButton, minimumHeight: 24f,
                            hidden: night.ProgressButton);
                    else
                        pager.NextButton.onClick.Invoke(); // Existing landscape/model continuation.
                }
                else
                {
                    Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.False);
                    CanvasGroup progress = night.ProgressButton.GetComponent<CanvasGroup>();
                    Assert.That(night.ProgressButton.gameObject.activeInHierarchy &&
                        night.ProgressButton.interactable && progress != null &&
                        progress.alpha > 0.99f && progress.blocksRaycasts, Is.True,
                        "The story action is usable after revealing the last page.");
                }
            }

            if (expectedPhrase != null)
                Assert.That(WithoutLayoutWhitespace(visible.ToString()),
                    Does.Contain(WithoutLayoutWhitespace(expectedPhrase)),
                    "The actually traversed pages show this locale's debt wording.");
            Assert.That(WithoutLayoutWhitespace(read.ToString()), Is.EqualTo(WithoutLayoutWhitespace(pager.FullText)),
                "All rendered pages retain the localized warehouse passage in order.");
        }

        private static void AssertPageFooterClear(RectTransform authored, Rect box, RpgDialoguePager pager)
        {
            Assert.That(pager, Is.Not.Null);
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.Sync();
            Assert.That(ContainsRect(box, Relative(authored, pager.PageText.transform)), Is.True);
            if (!pager.NextButton.gameObject.activeInHierarchy)
                return;
            Rect page = Relative(authored, pager.PageText.transform);
            Rect footer = Relative(authored, pager.NextButton.transform);
            Assert.That(ContainsRect(box, footer), Is.True, "The page control stays inside the dialogue box.");
            Assert.That(page.yMin, Is.GreaterThanOrEqualTo(footer.yMax + 1f),
                "The page counter and next control must never cover the last line of dialogue.");
        }

        private static Rect Relative(RectTransform authored, Transform part)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(authored, part);
            return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }
    }
}
