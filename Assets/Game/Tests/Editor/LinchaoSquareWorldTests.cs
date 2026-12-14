using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // M00 plays in the Linchao harbor town. The walk mask must keep every
    // authored lane position and station reachable, give the player real
    // room to roam the plaza, and keep the stage platform and the stele
    // plinth solid.
    public sealed class LinchaoSquareWorldTests
    {
        // Mirrors M00MemorialSquare's private stage constants.
        private const float LaneMinX = -430f, LaneMaxX = 430f, LaneReachY = 42f, LaneY = 12f;
        private const float StatueX = 70f, OldWomanX = 210f, StageX = -45f;

        private static RpgStageMap LoadMap()
        {
            RpgStageMap map = RpgStageMap.Load(RpgStageMap.LinchaoSquarePath);
            Assert.That(map, Is.Not.Null, "The generated Linchao map must load from Resources.");
            return map;
        }

        [Test]
        public void VisibleWorldRegistry_FollowsCameraDepthAndReleasesDisposedWorlds()
        {
            var firstRoot = new GameObject("First stage");
            var secondRoot = new GameObject("Second stage");
            LinchaoSquareWorld first = null, second = null;
            try
            {
                first = LinchaoSquareWorld.Attach(firstRoot.transform, firstRoot.transform);
                second = LinchaoSquareWorld.Attach(secondRoot.transform, secondRoot.transform);
                Assert.That(first, Is.Not.Null);
                Assert.That(second, Is.Not.Null);
                first.WorldCamera.depth = 3f;
                second.WorldCamera.depth = 4f;
                Assert.That(RpgStageWorld.FindVisibleWorld(), Is.SameAs(second));

                second.WorldCamera.cullingMask = 0;
                Assert.That(RpgStageWorld.FindVisibleWorld(), Is.SameAs(first));
                second.WorldCamera.cullingMask = -1;
                second.Dispose();
                Assert.That(RpgStageWorld.FindVisibleWorld(), Is.SameAs(first));

                first.Dispose();
                Assert.That(RpgStageWorld.FindVisibleWorld(), Is.Null);
            }
            finally
            {
                second?.Dispose();
                first?.Dispose();
                Object.DestroyImmediate(secondRoot);
                Object.DestroyImmediate(firstRoot);
            }
        }

        [Test]
        public void LinchaoIsAFullScaleTownWithAWalkMask()
        {
            RpgStageMap map = LoadMap();
            Assert.That(map.Width, Is.GreaterThanOrEqualTo(90));
            Assert.That(map.Height, Is.GreaterThanOrEqualTo(60));
            Assert.That(map.HasWalkMask, Is.True);
            Assert.That(map.TryGetMarker("player_start", out _), Is.True);
            for (int i = 1; i <= 12; i++)
                Assert.That(map.TryGetMarker("crowd_" + i, out _), Is.True, "crowd_" + i);
        }

        [Test]
        public void DistrictBadgeCounterScalesToReadablePhoneSizeAndReturnsToLandscapeLayout()
        {
            var root = new GameObject("Linchao district badge portrait scale test");
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, "District walk", "player_start",
                    "harbor_archive_door", "Reach the archive", "前往档案室",
                    () => Assert.Fail("A district badge cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                Image badge = walk.GetComponentsInChildren<Image>(true)
                    .Single(image => image.name == "Linchao district badge");
                Text label = badge.GetComponentInChildren<Text>(true);
                Image fill = badge.transform.Find("Linchao district badge fill").GetComponent<Image>();
                Assert.That(label, Is.Not.Null);
                Assert.That(fill, Is.Not.Null);

                var layout = typeof(LinchaoTownWalk).GetMethod("ApplyDistrictBadgeLayoutIfNeeded",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(layout, Is.Not.Null);
                Vector2 authoredPlateSize = badge.rectTransform.sizeDelta;
                Vector2 authoredLabelSize = label.rectTransform.sizeDelta;
                Vector2 authoredFillSize = fill.rectTransform.sizeDelta;
                int authoredFontSize = label.fontSize;

                layout.Invoke(walk, new object[] { 320, 800 });
                Assert.That(badge.rectTransform.localScale, Is.EqualTo(new Vector3(3f, 3f, 1f)));
                Assert.That(badge.rectTransform.sizeDelta, Is.EqualTo(authoredPlateSize));
                Assert.That(fill.rectTransform.sizeDelta, Is.EqualTo(authoredFillSize));
                Assert.That(label.rectTransform.sizeDelta, Is.EqualTo(authoredLabelSize));
                Assert.That(label.fontSize, Is.EqualTo(authoredFontSize));
                Assert.That(badge.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 225f)));

                layout.Invoke(walk, new object[] { 960, 540 });
                Assert.That(badge.rectTransform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(badge.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-306f, 225f)));
            }
            finally
            {
                walk?.Release();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NewDistrictBadgeUpdatesWithoutChangingTheStoryObjective()
        {
            var root = new GameObject("Linchao district badge test");
            LinchaoTownWalk walk = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                walk = LinchaoTownWalk.Begin(root.transform, "District walk", "player_start", "harbor_archive_door",
                    "Reach the archive", "前往档案室", () => Assert.Fail("A district badge cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                var badge = walk.GetComponentsInChildren<Image>(true)
                    .Single(image => image.name == "Linchao district badge");
                Assert.That(badge.gameObject.activeSelf, Is.False);
                var refresh = typeof(LinchaoTownWalk).GetMethod("RefreshDistrictBadge",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);

                Assert.That(walk.PlaceAtCell(new Vector2Int(112, 17)), Is.True);
                refresh.Invoke(walk, null);
                Assert.That(badge.gameObject.activeSelf, Is.True);
                Assert.That(badge.GetComponentInChildren<Text>().text, Is.EqualTo("Fishing Village"));
                Assert.That(walk.ObjectiveText, Does.Contain("Reach the archive"));
                Assert.That(walk.HasArrived, Is.False);
                RpgFrameCapture.CaptureWorldWithCanvas(walk.World, badge.GetComponentInParent<Canvas>(),
                    "m02-linchao-fishing-district-badge");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(walk.PlaceAtCell(new Vector2Int(48, 111)), Is.True);
                refresh.Invoke(walk, null);
                Assert.That(badge.GetComponentInChildren<Text>().text, Is.EqualTo("神社院落"));
                Assert.That(walk.PlaceAtCell(Marker(walk.World.Map, "player_start")), Is.True);
                refresh.Invoke(walk, null);
                Assert.That(badge.gameObject.activeSelf, Is.False, "Do not mislabel the original plaza.");

                Assert.That(walk.PlaceAtCell(new Vector2Int(112, 17)), Is.True);
                refresh.Invoke(walk, null);
                Assert.That(badge.gameObject.activeSelf, Is.True);
                walk.World.Dispose();
                refresh.Invoke(walk, null);
                Assert.That(badge.gameObject.activeSelf, Is.False, "A disposed map cannot keep a district badge.");
                Assert.That(walk.HasArrived, Is.False, "A lost map cannot advance the story objective.");
            }
            finally
            {
                walk?.Release();
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LinchaoFishingVillageShowsSeaBreezeOnlyOnFreeOutdoorWalk()
        {
            var root = new GameObject("Linchao coastal breeze test");
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, "Coastal walk", "player_start", "harbor_archive_door",
                    "Reach the archive", "前往档案室", () => Assert.Fail("Coastal decoration cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                var world = walk.World;
                Assert.That(world, Is.Not.Null);
                var tickBreeze = typeof(LinchaoSquareWorld).GetMethod("TickCoastalBreeze",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(tickBreeze, Is.Not.Null, "Drive the same update hook as the live world.");
                void TickBreeze() => tickBreeze.Invoke(world, new object[] { 0.2f, 960f, 540f });
                TickBreeze();
                Assert.That(root.GetComponentsInChildren<Canvas>(true)
                    .Any(canvas => canvas.name == "RpgCoastalSeaBreezePetalsDirector"), Is.False);

                Assert.That(walk.PlaceAtCell(new Vector2Int(112, 17)), Is.True);
                world.Sync();
                Vector2 feetInDistrict = world.WorldRoot.InverseTransformPoint(world.PlayerWorldPosition);
                Assert.That((feetInDistrict - new Vector2(112.5f, 17.5f)).sqrMagnitude, Is.LessThan(9f),
                    "The visual world is offset; the coastline uses local map coordinates.");
                for (int i = 0; i < 4; i++)
                    TickBreeze();
                var breeze = root.GetComponentsInChildren<Canvas>()
                    .Single(canvas => canvas.name == "RpgCoastalSeaBreezePetalsDirector");
                Assert.That(breeze.sortingOrder, Is.LessThan(95));
                Assert.That(breeze.GetComponentsInChildren<Image>().Any(image => image.color.a > 0.05f), Is.True);
                Assert.That(breeze.GetComponentsInChildren<Image>().Any(image => image.raycastTarget), Is.False);
                world.SnapCameraToFocus();
                RpgFrameCapture.CaptureWorldWithCanvas(world, breeze, "m02-linchao-coast-breeze-player");
                // Match the camera and world exactly so review can tell whether the
                // subtle layer was truly rendered, rather than seeing a valid world-only PNG.
                breeze.gameObject.SetActive(false);
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m02-linchao-coast-breeze-control");
                breeze.gameObject.SetActive(true);

                world.FrameForScene(0f);
                TickBreeze();
                Assert.That(breeze.gameObject.activeSelf, Is.False, "No sea spray over a held story scene.");
                world.FrameForScene(null);
                Assert.That(walk.PlaceAtCell(Marker(world.Map, "player_start")), Is.True);
                world.Sync();
                TickBreeze();
                Assert.That(breeze.gameObject.activeSelf, Is.False, "No sea spray in the inland plaza.");
                Assert.That(walk.HasArrived, Is.False);
                walk.Release();
                walk = null;
                Assert.That(breeze == null, Is.True);
            }
            finally
            {
                walk?.Release();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryAuthoredLanePointAndStationIsWalkable()
        {
            RpgStageMap map = LoadMap();
            for (float x = LaneMinX; x <= LaneMaxX; x += 5f)
                foreach (float y in new[] { -LaneReachY, 0f, LaneReachY })
                    Assert.That(map.IsWalkableStage(new Vector2(x, LaneY + y)), Is.True,
                        $"Lane point ({x}, {y}) must stay walkable.");
            foreach (float station in new[] { StatueX, OldWomanX, StageX, -360f, -275f, -230f })
                Assert.That(map.IsWalkableStage(new Vector2(station, LaneY)), Is.True, $"x={station}");
        }

        [Test]
        public void PlazaOffersRoomToRoamBeyondTheOldLane()
        {
            RpgStageMap map = LoadMap();
            int beyond = 0;
            for (float x = LaneMinX; x <= LaneMaxX; x += 20f)
                for (float y = -200f; y <= 300f; y += 20f)
                    if (Mathf.Abs(y) > LaneReachY + 20f && map.IsWalkableStage(new Vector2(x, LaneY + y)))
                        beyond++;
            Assert.That(beyond, Is.GreaterThan(200),
                "Free roam must open the plaza, not just the promenade strip.");
            foreach (string solid in new[] { "stage", "stele", "statue" })
            {
                Assert.That(map.TryGetMarker(solid, out Vector2Int cell), Is.True, solid);
                Assert.That(map.IsBlocked(cell.x, cell.y), Is.True, $"{solid} must be solid.");
            }
        }

        [Test]
        public void TownBuildsCrowdMirrorsActorsAndHidesTheFlatSquare()
        {
            var root = new GameObject("Linchao probe");
            LinchaoSquareWorld world = null;
            try
            {
                var canvas = new GameObject("M00 memorial square canvas", typeof(RectTransform), typeof(Canvas))
                    .GetComponent<Canvas>();
                canvas.transform.SetParent(root.transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var view = new GameObject("M00 responsive authored view", typeof(RectTransform));
                view.transform.SetParent(canvas.transform, false);
                var art = RpgPixelArtManifest.LoadDefault();
                Assert.That(art, Is.Not.Null);
                Image paving = NewImage(view.transform, "M00 memorial square paving", art.M00SquarePaving, new Vector2(0f, -112f));
                Image player = NewImage(view.transform, "M00 player", art.FerryGuideIdle, new Vector2(-45f, 12f));
                Image stone = NewImage(view.transform, "M00 memorial stone", art.M00MemorialStele, new Vector2(70f, 29f));
                Image footer = NewImage(view.transform, "M00 objective footer", null, new Vector2(0f, -240f));

                world = LinchaoSquareWorld.Attach(root.transform, view.transform);
                Assert.That(world, Is.Not.Null);
                Assert.That(paving.canvasRenderer.cull, Is.True, "The flat paving gives way to the town.");
                Assert.That(player.canvasRenderer.cull, Is.True);
                Assert.That(stone.canvasRenderer.cull, Is.True);
                Assert.That(footer.canvasRenderer.cull, Is.False, "UI stays on the canvas.");
                Assert.That(world.MirrorCount, Is.EqualTo(2));
                Assert.That(world.TownspersonCount, Is.GreaterThanOrEqualTo(12), "The festival needs a crowd.");
                Assert.That(world.AmbienceLoopCount, Is.EqualTo(1), "Harbor waves and breeze.");
                Assert.That(world.HarborDayVolume, Is.EqualTo(LinchaoSquareWorld.DayAmbienceVolume));
                // After dark the festival harbor gives way to the quiet night harbor.
                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Assert.That(world.AmbienceLoopCount, Is.EqualTo(2), "The night harbor loop joins at dusk.");
                Assert.That(world.HarborDayVolume, Is.GreaterThan(0f).And.LessThan(LinchaoSquareWorld.DayAmbienceVolume));
                Assert.That(world.HarborNightVolume, Is.GreaterThan(0f));
                world.SetTimeOfDay(LinchaoTimeOfDay.Night);
                var lanterns = world.WorldRoot.GetComponentsInChildren<RpgLiveHarborLanternZoneAnimator>();
                Assert.That(lanterns.Length, Is.EqualTo(3), "The authored warehouse approach has three legal night lanterns.");
                Assert.That(world.Map.TryGetMarker("warehouse_door", out Vector2Int dock), Is.True);
                foreach (var lantern in lanterns)
                {
                    Vector3Int cell = world.GroundTilemap.WorldToCell(lantern.transform.parent.position);
                    Assert.That(world.Map.IsWater(cell.x, cell.y), Is.True);
                    Assert.That(world.Map.IsBridge(cell.x, cell.y), Is.False);
                    Assert.That(lantern.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(2));
                    Assert.That(lantern.AreLanternsVisible, Is.True);
                }
                Vector2 previousFocus = player.rectTransform.anchoredPosition;
                player.rectTransform.anchoredPosition = world.Map.WorldToStage(new Vector2(dock.x + 0.5f, dock.y + 0.5f));
                world.Sync();
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m02-night-warehouse-water-lanterns");
                player.rectTransform.anchoredPosition = previousFocus;
                world.Sync();
                Assert.That(world.HarborDayVolume, Is.Zero, "No daytime harbor after dark.");
                Assert.That(world.HarborNightVolume, Is.EqualTo(LinchaoSquareWorld.NightAmbienceVolume));
                world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                Assert.That(world.WorldRoot.GetComponentsInChildren<RpgLiveHarborLanternZoneAnimator>(), Is.Empty,
                    "The stage hides its night lanterns during daylight.");
                Assert.That(world.AmbienceLoopCount, Is.EqualTo(2));
                Assert.That(world.HarborDayVolume, Is.EqualTo(LinchaoSquareWorld.DayAmbienceVolume));
                Assert.That(world.HarborNightVolume, Is.Zero);
                Assert.That(world.GroundTilemap.GetUsedTilesCount(), Is.GreaterThan(0));
                var sprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Single(r => r.gameObject.name == "M00 world M00 player");
                Vector2 expected = world.Map.StageToWorld(new Vector2(-45f, 12f));
                Assert.That(sprite.transform.localPosition.x, Is.EqualTo(expected.x).Within(0.6f));
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m00-linchao-stage-overview");
                // DISPLAY-002: the same daylight view through the live Pixel
                // Perfect camera, to tell soft capture pixels from soft play.
                RpgFrameCapture.CaptureWorldWithNativePixelCrop(world, "m00-linchao-stage-overview-native", 960, 540);

                player.rectTransform.anchoredPosition = new Vector2(150f, 12f);
                world.Sync();
                RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m00-linchao-stele-overview");

                Assert.That(world.Map.Width, Is.EqualTo(192));
                Assert.That(world.Map.Height, Is.EqualTo(128));
                var visited = Reachable(world.Map, Marker(world.Map, "player_start"), new HashSet<Vector2Int>());
                var districts = new[]
                {
                    new Vector2Int(112, 17), // Fishing village apron
                    new Vector2Int(120, 20), // East market
                    new Vector2Int(177, 24), // Headland path
                    new Vector2Int(130, 76), // Upper village street
                    new Vector2Int(20, 90),  // Terrace path
                    new Vector2Int(48, 111), // Shrine courtyard
                };
                foreach (Vector2Int tile in districts)
                    Assert.That(visited.Contains(tile), Is.True, $"The expanded route from the old plaza must reach {tile}.");

                foreach (int i in new[] { 0, 3, 5 })
                {
                    Vector2Int tile = districts[i];
                    player.rectTransform.anchoredPosition =
                        world.Map.WorldToStage(new Vector2(tile.x + 0.5f, tile.y + 0.5f));
                    world.Sync();
                    RpgFrameCapture.CaptureWorldWithCanvas(world, null, "m02-linchao-expanded-" + i);
                }

                world.Dispose();
                Assert.That(paving.canvasRenderer.cull, Is.False, "Disposing restores the flat square.");
            }
            finally
            {
                if (world != null)
                    world.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OnlyTheWorldCameraDrawsWhileTheTownIsUp()
        {
            // M3: one camera draws the game at a time. The Bootstrap camera
            // keeps existing (Camera.main stays valid) but renders nothing
            // until the world is disposed.
            var root = new GameObject("Linchao single camera probe");
            var mainObject = new GameObject("Bootstrap main camera probe", typeof(Camera));
            LinchaoSquareWorld world = null;
            try
            {
                mainObject.tag = "MainCamera";
                Camera main = mainObject.GetComponent<Camera>();
                main.cullingMask = ~0;
                var canvas = new GameObject("M00 memorial square canvas", typeof(RectTransform), typeof(Canvas))
                    .GetComponent<Canvas>();
                canvas.transform.SetParent(root.transform, false);
                var view = new GameObject("M00 responsive authored view", typeof(RectTransform));
                view.transform.SetParent(canvas.transform, false);
                NewImage(view.transform, "M00 player", RpgPixelArtManifest.LoadDefault().FerryGuideIdle,
                    new Vector2(-45f, 12f));

                world = LinchaoSquareWorld.Attach(root.transform, view.transform);
                Assert.That(world, Is.Not.Null);
                Assert.That(world.SilencedMainCamera, Is.SameAs(Camera.main));
                Assert.That(Camera.main.cullingMask, Is.EqualTo(0), "The Bootstrap camera draws nothing under the world.");
                Assert.That(world.WorldCamera.depth, Is.GreaterThan(Camera.main.depth));

                world.Dispose();
                Assert.That(main.cullingMask, Is.EqualTo(~0), "Disposing the world gives the view back.");
            }
            finally
            {
                if (world != null)
                    world.Dispose();
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(mainObject);
            }
        }

        // M00/M02 keep the full festival; M08 (weeks later) ends it, leaving
        // stall-keepers and a few passers-by in the same light.
        [Test]
        public void FestivalSwitchThinsTheDayCrowdAndDefaultsToTheFestival()
        {
            var root = new GameObject("Linchao festival switch test");
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, "Festival walk", "player_start",
                    "harbor_archive_door", "Reach the archive", "前往档案室",
                    () => Assert.Fail("The festival switch cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                LinchaoSquareWorld world = walk.World;
                Assert.That(world, Is.Not.Null);
                int all = world.TownspersonCount;
                Assert.That(all, Is.GreaterThanOrEqualTo(12), "The festival needs a crowd.");

                // The default is the memorial-day festival, exactly as before.
                Assert.That(world.FestivalOver, Is.False);
                Assert.That(world.VisibleTownspersonCount, Is.EqualTo(all));
                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                int festivalDusk = world.VisibleTownspersonCount;
                Assert.That(festivalDusk, Is.EqualTo((all + 1) / 2), "Every other one is still out at dusk.");
                world.SetTimeOfDay(LinchaoTimeOfDay.Night);
                Assert.That(world.VisibleTownspersonCount, Is.Zero);

                // An ordinary day: vendors and every fourth festival-goer.
                world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                world.SetFestivalOver(true);
                Assert.That(world.FestivalOver, Is.True);
                Assert.That(world.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day), "The switch leaves the light alone.");
                int ordinaryDay = world.VisibleTownspersonCount;
                Assert.That(ordinaryDay, Is.EqualTo(world.OrdinaryDayTownspersonCount));
                Assert.That(ordinaryDay, Is.GreaterThan(0), "Thinned, not emptied: the town still works.");
                Assert.That(ordinaryDay, Is.LessThanOrEqualTo(all / 2), "No festival crowd on an ordinary day.");
                int vendorsOut = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Count(r => r.enabled && r.name.StartsWith("Linchao townsperson vendor_"));
                Assert.That(vendorsOut, Is.EqualTo(3), "The stall-keepers are at work.");
                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Assert.That(world.VisibleTownspersonCount, Is.GreaterThan(0).And.LessThan(ordinaryDay));
                Assert.That(world.FestivalOver, Is.True, "Dusk does not bring the festival back.");
                world.SetTimeOfDay(LinchaoTimeOfDay.Night);
                Assert.That(world.VisibleTownspersonCount, Is.Zero);

                // Back to the festival: the full crowd returns.
                world.SetFestivalOver(false);
                world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                Assert.That(world.VisibleTownspersonCount, Is.EqualTo(all));
                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Assert.That(world.VisibleTownspersonCount, Is.EqualTo(festivalDusk));
            }
            finally
            {
                walk?.Release();
                Object.DestroyImmediate(root);
            }
        }

        // The M08 morning: the three boatmen at the quay notice board are the
        // only gathering; nobody left out after the festival stands near it.
        [Test]
        public void OrdinaryDayLeavesTheNoticeBoardToTheBoatmen()
        {
            var root = new GameObject("Linchao ordinary day board test");
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, "Ordinary day walk", "player_start",
                    "harbor_archive_door", "Reach the archive", "前往档案室",
                    () => Assert.Fail("The ordinary day cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                LinchaoSquareWorld world = walk.World;
                Assert.That(world, Is.Not.Null);
                world.SetFestivalOver(true);
                Vector2Int board = Marker(world.Map, M08LinchaoNightTown.NoticeBoardMarker);
                const string prefix = "Linchao townsperson ";
                SpriteRenderer[] outNow = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.enabled && r.name.StartsWith(prefix)).ToArray();
                Assert.That(outNow.Length, Is.EqualTo(world.VisibleTownspersonCount));
                foreach (SpriteRenderer person in outNow)
                {
                    Vector2Int cell = Marker(world.Map, person.name.Substring(prefix.Length));
                    Assert.That(Vector2Int.Distance(cell, board), Is.GreaterThanOrEqualTo(8f),
                        person.name + " would blur into the boatmen at the notice board.");
                }
            }
            finally
            {
                walk?.Release();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheTownspeopleStandOnOpenGroundAndNeverCloseARoute()
        {
            RpgStageMap map = LoadMap();
            // Where the story's townspeople stand: the M02 residents at their
            // markers and each door scene's speaker one cell left of the door.
            var people = new HashSet<Vector2Int>
            {
                Marker(map, M02HarborTown.BridgeKeeperMarker),
                Marker(map, M02HarborTown.ArchiveClerkMarker),
            };
            foreach (string door in new[]
                     {
                         LinchaoDoorCast.WestLaneDoorMarker, LinchaoDoorCast.WarehouseDoorMarker,
                         LinchaoDoorCast.HarborOfficeDoorMarker,
                     })
            {
                Assert.That(LinchaoDoorCast.SpeakerKey(door), Is.Not.Null, door);
                people.Add(Marker(map, door) + new Vector2Int(LinchaoDoorCast.SpeakerOffset, 0));
            }
            foreach (Vector2Int cell in people)
                Assert.That(map.IsBlocked(cell.x, cell.y), Is.False, cell + " is open ground, not a wall.");

            Vector2Int start = Marker(map, "player_start");
            HashSet<Vector2Int> open = Reachable(map, start, new HashSet<Vector2Int>());
            HashSet<Vector2Int> round = Reachable(map, start, people);
            foreach (string marker in new[]
                     {
                         "han_qiao_house_door", LinchaoDoorCast.WestLaneDoorMarker, LinchaoDoorCast.WarehouseDoorMarker,
                         LinchaoDoorCast.HarborOfficeDoorMarker, M02HarborTown.FerryWarehouseDoorMarker,
                         M02HarborTown.ArchiveDoorMarker,
                     })
            {
                Vector2Int cell = Marker(map, marker);
                Assert.That(people.Contains(cell), Is.False, marker + " is where the player stops, not a person.");
                Assert.That(round.Contains(cell), Is.True, marker + " is still reachable round the townspeople.");
            }
            Assert.That(round.Count, Is.EqualTo(open.Count - people.Count),
                "Standing people close their own cells and nothing else.");
        }

        private static Vector2Int Marker(RpgStageMap map, string name)
        {
            Assert.That(map.TryGetMarker(name, out Vector2Int cell), Is.True, name);
            return cell;
        }

        private static HashSet<Vector2Int> Reachable(RpgStageMap map, Vector2Int start, HashSet<Vector2Int> filled)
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
                    if (!map.IsBlocked(next.x, next.y) && !filled.Contains(next) && seen.Add(next))
                        queue.Enqueue(next);
            }
            return seen;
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
