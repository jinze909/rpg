using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeCacheLootPersistenceE2ETests
    {
        [Test]
        public void ConfirmedWorldCacheCreditShowsOneVisibleCoinAndMapSwitchClearsIt()
        {
            var host = new GameObject("Confirmed cache effect");
            var effectHost = new GameObject("Cache coin effect");
            var cameraObject = new GameObject("Cache world camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.06f, 0.08f);
            var field = typeof(RpgLiveLootPickupCoinSparkleOverhaul).GetField("s_instance",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            object previous = field.GetValue(null);
            var fx = effectHost.AddComponent<RpgLiveLootPickupCoinSparkleOverhaul>();
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                // EditMode does not run the behaviour's runtime scene bootstrap.
                // Bind its real component while leaving gameplay and credit paths intact.
                field.SetValue(null, fx);
                ctrl.Initialize(overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage());
                var facade = ctrl.Bootstrapper.Driver.Facade;
                var session = facade.Session.Host;
                bool onCache = false;
                foreach (var cache in RpgMapContentCatalog.GetCaches(facade.CurrentMapId))
                {
                    if (cache.SaltSilverReward > 0 && session.TryPlaceAtWalkableTile(cache.Tile))
                    {
                        onCache = true;
                        break;
                    }
                }
                Assert.That(onCache, Is.True);
                Vector2 where = session.PlayerPosition;
                camera.transform.position = session.ChunkRenderer.RootObject.transform.TransformPoint(where)
                    + new Vector3(0f, 0f, -10f);
                Assert.That(fx.IsPickupActive, Is.False);
                int before = facade.BountyAndSupply.SaltSilverBalance;
                Assert.That(facade.TryInteractUnified(0.5f, out var earned, out _), Is.True);
                Assert.That(earned.Kind, Is.EqualTo(RpgMapInteractionKind.CacheLooted));
                Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.GreaterThan(before));
                Assert.That(fx.IsPickupActive, Is.True);
                Assert.That(fx.ActiveKind, Is.EqualTo(RpgLiveLootPickupCoinSparkleOverhaul.LootVisualKind.SilverCoin));
                fx.AdvancePickup(0.22f);
                Assert.That(fx.PickupElapsed, Is.GreaterThan(0.2f));
                float firstPhase = fx.PickupElapsed;
                CaptureSettledCacheCoin(camera);
                int after = facade.BountyAndSupply.SaltSilverBalance;
                facade.TryInteractUnified(0.5f, out var repeated, out _);
                Assert.That(repeated.Kind, Is.Not.EqualTo(RpgMapInteractionKind.CacheLooted));
                Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(after));
                Assert.That(fx.PickupElapsed, Is.EqualTo(firstPhase), "A repeated interaction must not replay the coin.");
                Assert.That(facade.SwitchMap(RpgWorldMapId.RedSaltHarbor), Is.True);
                Assert.That(fx.IsPickupActive, Is.False);
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(effectHost);
                field.SetValue(null, previous);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(host);
            }
        }

        private static void CaptureSettledCacheCoin(Camera camera)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            const int width = 960, height = 540;
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.ResetAspect();
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                const string directory = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory,
                    "map-soundwell-first-cache-coin.png"), frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget;
                camera.ResetAspect();
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
            }
        }

        [Test]
        public void AllFourRegions_PlayModeControllerCacheLootIsIdempotentAndPersistsAcrossSaveReload()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionCacheLootPersist_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var facade = ctrl.Bootstrapper.Driver.Facade;
                    var cachesSvc = facade.ActivityDirector.CachesAndShortcuts;
                    var shop = facade.BountyAndSupply;

                    IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(spec.MapId);
                    Assert.Greater(caches.Count, 0, spec.MapId.ToString());
                    // Use a reachable cache tile and the actual facade interaction path:
                    // the low-level cache controller records loot, but the facade credits the wallet.
                    RpgSupplyCacheDef cache = default;
                    bool placed = false;
                    foreach (var candidate in caches)
                    {
                        if (facade.Session.Host.TryPlaceAtWalkableTile(candidate.Tile))
                        {
                            cache = candidate;
                            placed = true;
                            break;
                        }
                    }

                    Assert.IsTrue(placed, "Expected a walkable cache tile in " + spec.MapId);
                    Vector2 cachePos = facade.Session.Host.PlayerPosition;

                    int beforeSilver = shop.SaltSilverBalance;
                    Assert.IsFalse(cachesSvc.IsCacheLooted(cache.Id), spec.MapId.ToString());

                    // 1. Loot the regional cache once and verify silver credit + looted state.
                    Assert.IsTrue(facade.TryInteractUnified(0.5f, out var looted, out _), spec.MapId.ToString());
                    Assert.AreEqual(RpgMapInteractionKind.CacheLooted, looted.Kind, spec.MapId.ToString());
                    Assert.AreEqual(cache.Id, looted.EntityId, spec.MapId.ToString());
                    Assert.AreEqual(cache.SaltSilverReward, looted.SaltSilverGranted, spec.MapId.ToString());
                    Assert.IsTrue(cachesSvc.IsCacheLooted(cache.Id), spec.MapId.ToString());
                    int afterLootSilver = shop.SaltSilverBalance;
                    Assert.GreaterOrEqual(afterLootSilver, beforeSilver + cache.SaltSilverReward, spec.MapId.ToString());

                    // 2. Duplicate loot attempt must fail cleanly without double-crediting.
                    facade.TryInteractUnified(0.5f, out var repeated, out _);
                    Assert.AreNotEqual(RpgMapInteractionKind.CacheLooted, repeated.Kind, spec.MapId.ToString());
                    Assert.IsFalse(cachesSvc.TryLootNearbyCache(cachePos, 0.5f, out _), spec.MapId.ToString());
                    Assert.AreEqual(afterLootSilver, shop.SaltSilverBalance, spec.MapId.ToString());

                    // 3. Export save snapshot and reload into a fresh bootstrapper initialized on another map
                    // so TryImportSaveJson rebuilds the target region facade from the imported save store.
                    string saved = ctrl.Bootstrapper.ExportSaveJson();
                    RpgWorldMapId otherMap = spec.MapId == RpgWorldMapId.Soundwell
                        ? RpgWorldMapId.RedSaltHarbor
                        : RpgWorldMapId.Soundwell;
                    using (var restored = new RpgMapSceneBootstrapper(
                        initialMapId: otherMap,
                        overrideTileSlices: new Sprite[] { null }))
                    {
                        Assert.IsTrue(restored.TryImportSaveJson(saved, out string error), error);
                        Assert.AreEqual(spec.MapId, restored.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                        Assert.AreEqual(1, restored.Store[cache.MakinomKey], spec.MapId.ToString());
                        var restoredCaches = restored.Driver.Facade.ActivityDirector.CachesAndShortcuts;
                        Assert.IsTrue(restoredCaches.IsCacheLooted(cache.Id), spec.MapId.ToString());
                        Assert.AreEqual(
                            afterLootSilver,
                            restored.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                            spec.MapId.ToString());
                        Assert.IsTrue(restored.Driver.Facade.Session.Host.TryPlaceAtWalkableTile(cache.Tile));
                        restored.Driver.Facade.TryInteractUnified(0.5f, out var repeatedAfterLoad, out _);
                        Assert.AreNotEqual(RpgMapInteractionKind.CacheLooted, repeatedAfterLoad.Kind, spec.MapId.ToString());
                        Assert.IsFalse(restoredCaches.TryLootNearbyCache(cachePos, 0.5f, out _), spec.MapId.ToString());
                        Assert.AreEqual(afterLootSilver, restored.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    }

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }
    }
}
