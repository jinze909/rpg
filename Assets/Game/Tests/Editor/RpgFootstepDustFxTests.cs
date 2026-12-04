using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFootstepDustFxTests
    {
        private GameObject _host;
        private RpgFootstepDustFxDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("FootstepDustFxTestHost");
            _director = _host.AddComponent<RpgFootstepDustFxDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void WorldTracking_DoesNotMakeFootstepsWhenOnlyTheCameraReframes()
        {
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(_host.transform, "Footstep world test",
                    M02HarborTown.StartMarker, M02HarborTown.HarborOfficeDoorMarker,
                    "Reach the harbor office", "前往港务署", () => { }, holdWorldOnArrival: true);
                Assert.That(walk, Is.Not.Null);
                var world = walk.World;
                Assert.That(world.PlayerWorldPosition, Is.Not.EqualTo(Vector3.zero));
                _director.RefreshActiveWorld();
                _director.StepWorldTracking(0.016f);

                Vector3 hero = world.PlayerWorldPosition;
                world.CameraFocus.position += new Vector3(0.75f, 0f, 0f);
                _director.StepWorldTracking(0.016f);
                Assert.That(world.PlayerWorldPosition, Is.EqualTo(hero));
                Assert.That(_director.EmittedCount, Is.Zero);
            }
            finally
            {
                walk?.Release();
            }
        }

        [Test]
        public void ResolveSurfaceKindAndFrameIndex_ClassifySurfacesAndFramesCleanly()
        {
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: true, isNightOrDusk: false, isWaterAdjacent: true),
                Is.EqualTo(FootstepSurfaceKind.WeatheredTimber));
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: false, isNightOrDusk: true, isWaterAdjacent: false),
                Is.EqualTo(FootstepSurfaceKind.DampHarborMist));
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: false, isNightOrDusk: false, isWaterAdjacent: false),
                Is.EqualTo(FootstepSurfaceKind.WarmStone));

            Assert.That(RpgFootstepDustFxDirector.ResolveFrameIndex(0.0f), Is.EqualTo(0));
            Assert.That(RpgFootstepDustFxDirector.ResolveFrameIndex(0.45f), Is.EqualTo(1));
            Assert.That(RpgFootstepDustFxDirector.ResolveFrameIndex(0.90f), Is.EqualTo(2));
            Assert.That(RpgFootstepDustFxDirector.ResolveFrameIndex(float.NaN), Is.EqualTo(0));
        }

        [Test]
        public void EmitPuffAndStepLifecycle_CreatesNonBlockingPointFilteredPuffsAndExpiresCleanly()
        {
            _director.EmitPuffAtScreenPosition(new Vector2(240f, 180f), Vector2.right, FootstepSurfaceKind.WarmStone);
            _director.EmitPuffAtScreenPosition(new Vector2(260f, 184f), Vector2.left, FootstepSurfaceKind.WeatheredTimber);

            Assert.That(_director.DustCanvas, Is.Not.Null);
            Assert.That(_director.DustCanvas.sortingOrder, Is.EqualTo(14));
            Assert.That(_director.DustCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.PoolCount, Is.EqualTo(14));
            Assert.That(_director.ActivePuffCount, Is.EqualTo(2));
            Assert.That(_director.EmittedCount, Is.EqualTo(2));

            var graphics = _director.DustCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(14));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.FrameTextures, Is.Not.Null);
            Assert.That(_director.FrameTextures.Length, Is.EqualTo(3));
            for (int f = 0; f < _director.FrameTextures.Length; f++)
            {
                Texture2D tex = _director.FrameTextures[f];
                Assert.That(tex.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(tex.GetPixel(0, 0).a, Is.EqualTo(0f));
                Assert.That(tex.GetPixel(6, 6).a, Is.EqualTo(0f));
            }

            Assert.That(_director.FrameTextures[0].GetPixel(3, 3).a, Is.GreaterThan(0.5f));
            Assert.That(_director.FrameTextures[1].GetPixel(3, 3).a, Is.EqualTo(1f));

            // Advance past lifetime so all puffs expire cleanly.
            for (int step = 0; step < 12; step++)
            {
                _director.StepPuffs(0.05f);
            }

            Assert.That(_director.ActivePuffCount, Is.EqualTo(0));

            // Non-finite positions are safely ignored.
            int beforeInvalid = _director.EmittedCount;
            _director.EmitPuffAtScreenPosition(new Vector2(float.NaN, 100f), Vector2.right, FootstepSurfaceKind.DampHarborMist);
            Assert.That(_director.EmittedCount, Is.EqualTo(beforeInvalid));

            _director.CleanupVisuals();
            Assert.That(_director.DustCanvas, Is.Null);
            Assert.That(_director.FrameTextures, Is.Null);
            Assert.That(_director.PoolCount, Is.EqualTo(0));
        }

        [Test]
        public void WorldTracking_EmitsOnWalkStrideIgnoresTeleportAndClearsOnDispose()
        {
            var owner = new GameObject("Linchao footstep dust test");
            LinchaoSquareWorld town = null;
            try
            {
                town = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(town, Is.Not.Null);

                _director.RefreshActiveWorld();
                Assert.That(_director.IsWorldTrackingActive, Is.True);

                if (town.CameraFocus != null)
                {
                    Vector3 start = town.CameraFocus.position;
                    _director.StepWorldTracking(0.02f);

                    // Walk forward in small steps exceeding stride threshold.
                    town.CameraFocus.position = start + new Vector3(0.30f, 0f, 0f);
                    _director.StepWorldTracking(0.02f);
                    town.CameraFocus.position = start + new Vector3(0.70f, 0f, 0f);
                    _director.StepWorldTracking(0.02f);

                    Assert.That(_director.EmittedCount, Is.GreaterThanOrEqualTo(1));
                    Assert.That(_director.ActivePuffCount, Is.GreaterThanOrEqualTo(1));

                    // Large teleport jump should not emit a dust puff.
                    int beforeTeleport = _director.EmittedCount;
                    town.CameraFocus.position = start + new Vector3(12f, 0f, 0f);
                    _director.StepWorldTracking(0.02f);
                    Assert.That(_director.EmittedCount, Is.EqualTo(beforeTeleport));
                }

                town.Dispose();
                _director.RefreshActiveWorld();
                Assert.That(_director.IsWorldTrackingActive, Is.False);
                Assert.That(_director.ActivePuffCount, Is.EqualTo(0));
            }
            finally
            {
                town?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }
    }
}
