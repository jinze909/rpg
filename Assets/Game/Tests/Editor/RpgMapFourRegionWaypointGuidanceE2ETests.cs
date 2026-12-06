using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionWaypointGuidanceE2ETests
    {
        [Test]
        public void ATrackedQuestShowsOneWorldBeaconAndSwitchingMapsClearsIt()
        {
            var root = new GameObject("world quest beacon");
            var cameraObject = new GameObject("waypoint evidence camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            var driver = root.AddComponent<RpgMapRuntimeDriver>();
            driver.FollowCamera = camera;
            try
            {
                driver.Initialize(RpgWorldMapId.Soundwell);
                var host = driver.Facade.Session.Host;
                bool closeEnough = host.TryPlaceAtWalkablePosition(new Vector2(224.5f, 672.5f));
                for (int y = -2; y <= 2 && !closeEnough; y++)
                    for (int x = -2; x <= 2 && !closeEnough; x++)
                        closeEnough = host.TryPlaceAtWalkablePosition(new Vector2(224.5f + x, 672.5f + y));
                Assert.That(closeEnough, Is.True, "Use an actual nearby walkable tile.");
                driver.TickFrame(Vector2.zero, 0.02f);
                Assert.That(root.GetComponentInChildren<RpgLiveQuestWaypointBeaconOverhaul>(), Is.Null);
                var before = CaptureWorld(camera, "map-tracked-quest-nearby-before");
                Assert.That(host.Tracker.TrySetTrackedQuest("q.sw.check-rope-rig"), Is.True);
                driver.TickFrame(Vector2.zero, 0.02f);
                var effect = root.GetComponentInChildren<RpgLiveQuestWaypointBeaconOverhaul>();
                Assert.That(effect, Is.Not.Null);
                Assert.That(effect.WaypointPosition, Is.EqualTo(new Vector3(224.5f, 672.5f, 0f)));
                effect.AdvanceBeacon(0.18f);
                var after = CaptureWorld(camera, "map-tracked-quest-nearby-beacon");
                if (before != null && after != null)
                {
                    Assert.That(before, Is.Not.EqualTo(after),
                        "The pin must be visible in the real world camera.");
                }
                driver.TickFrame(Vector2.zero, 0.02f);
                Assert.That(root.GetComponentsInChildren<RpgLiveQuestWaypointBeaconOverhaul>(), Has.Length.EqualTo(1));
                Assert.That(driver.SwitchMap(RpgWorldMapId.MineCamp), Is.True);
                Assert.That(effect.HasActiveWaypoint, Is.False);
            }
            finally
            {
                driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static byte[] CaptureWorld(Camera camera, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return null;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(960, 540, 24);
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            var prior = camera.targetTexture;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                image.Apply();
                byte[] png = image.EncodeToPNG();
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), png);
                return png;
            }
            finally
            {
                camera.targetTexture = prior;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        [Test]
        public void AllFourRegions_WaypointGuidancePrefersLiveCacheAndShortcutStateAndTracksLandmarks()
        {
            int verifiedRegions = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                RpgMapLayout layout = RpgMapLayout.Build(spec.MapId);
                var caches = RpgMapContentCatalog.GetCaches(layout.MapId);
                var shortcuts = RpgMapContentCatalog.GetShortcuts(layout.MapId);
                Assert.IsNotEmpty(caches, "Expected supply caches in " + spec.MapId);
                Assert.IsNotEmpty(shortcuts, "Expected shortcuts in " + spec.MapId);

                var cache = caches[0];
                var shortcut = shortcuts[0];
                var live = new Dictionary<string, int>(StringComparer.Ordinal);
                var stale = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [cache.MakinomKey] = 1,
                    [shortcut.MakinomKey] = 1
                };
                Func<string, int> readLive = k => live.TryGetValue(k, out int v) ? v : 0;
                Func<string, int> readStale = k => stale.TryGetValue(k, out int v) ? v : 0;

                var controller = new RpgMapCachesAndShortcutsController(
                    layout, readLive, (k, v) => live[k] = v);
                var cacheCenter = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                var shortcutCenter = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);

                // Mounted controller state takes precedence over stale persisted flags (e.g. after save rollback).
                Assert.IsTrue(RpgMapWaypointNavigator.TryFindNearestTarget(
                    layout, cacheCenter, RpgMapWaypointCategory.UnlootedCache,
                    out var cacheTarget, cachesCtrl: controller, getInt: readStale));
                Assert.AreEqual(cache.Id, cacheTarget.EntityId);
                Assert.IsFalse(string.IsNullOrEmpty(cacheTarget.HudReadoutZh));

                Assert.IsTrue(RpgMapWaypointNavigator.TryFindNearestTarget(
                    layout, shortcutCenter, RpgMapWaypointCategory.LockedShortcut,
                    out var shortcutTarget, cachesCtrl: controller, getInt: readStale));
                Assert.AreEqual(shortcut.Id, shortcutTarget.EntityId);
                Assert.IsFalse(string.IsNullOrEmpty(shortcutTarget.HudReadoutZh));

                var nearbyLive = RpgMapWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, cacheCenter, int.MaxValue, cachesCtrl: controller, getInt: readStale);
                Assert.IsTrue(nearbyLive.Exists(p => p.EntityId == cache.Id &&
                    p.Category == RpgMapWaypointCategory.UnlootedCache));
                Assert.IsTrue(nearbyLive.Exists(p => p.EntityId == shortcut.Id &&
                    p.Category == RpgMapWaypointCategory.LockedShortcut));

                // Standalone guidance without a controller falls back to the persisted reader.
                var standalone = RpgMapWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, cacheCenter, int.MaxValue, getInt: readStale);
                Assert.IsFalse(standalone.Exists(p => p.EntityId == cache.Id &&
                    p.Category == RpgMapWaypointCategory.UnlootedCache));
                Assert.IsFalse(standalone.Exists(p => p.EntityId == shortcut.Id &&
                    p.Category == RpgMapWaypointCategory.LockedShortcut));

                // Looting and unlocking removes both targets even when the separate reader is stale at zero.
                stale.Clear();
                Assert.IsTrue(controller.TryLootNearbyCache(cacheCenter, 0.5f, out var looted));
                Assert.AreEqual(cache.Id, looted.Id);
                Assert.IsTrue(controller.TryUnlockNearbyShortcut(shortcutCenter, 0.5f, out var unlocked));
                Assert.AreEqual(shortcut.Id, unlocked.Id);

                var nearbyAfter = RpgMapWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, cacheCenter, int.MaxValue, cachesCtrl: controller, getInt: readStale);
                Assert.IsFalse(nearbyAfter.Exists(p => p.EntityId == cache.Id &&
                    p.Category == RpgMapWaypointCategory.UnlootedCache));
                Assert.IsFalse(nearbyAfter.Exists(p => p.EntityId == shortcut.Id &&
                    p.Category == RpgMapWaypointCategory.LockedShortcut));

                // Undiscovered landmark guidance resolves cleanly with Chinese HUD readout in every region.
                Assert.IsTrue(RpgMapWaypointNavigator.TryFindNearestTarget(
                    layout, cacheCenter, RpgMapWaypointCategory.UndiscoveredLandmark,
                    out var landmarkTarget, arrivalThresholdTiles: 8f));
                Assert.IsFalse(string.IsNullOrEmpty(landmarkTarget.HudReadoutZh));

                verifiedRegions++;
            }

            Assert.AreEqual(4, verifiedRegions);
        }
    }
}
