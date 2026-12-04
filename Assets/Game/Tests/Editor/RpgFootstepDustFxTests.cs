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
        public void ResolveSurfaceKind_DistinguishesTimberMistNightAndSunlitStone()
        {
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: true, nearWater: true, isNightOrCamp: true),
                Is.EqualTo(FootstepSurfaceKind.TimberBridge));
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: false, nearWater: true, isNightOrCamp: false),
                Is.EqualTo(FootstepSurfaceKind.ShoreMist));
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: false, nearWater: false, isNightOrCamp: true),
                Is.EqualTo(FootstepSurfaceKind.MoonlitSlate));
            Assert.That(
                RpgFootstepDustFxDirector.ResolveSurfaceKind(isBridge: false, nearWater: false, isNightOrCamp: false),
                Is.EqualTo(FootstepSurfaceKind.SunlitStone));
        }

        [Test]
        public void EmitPuffAndStep_RendersNonBlockingPointFilteredPuffsAndExpiresCleanly()
        {
            _director.EmitPuffAtScreenPosition(
                new Vector2(240f, 180f),
                Vector2.right,
                FootstepSurfaceKind.SunlitStone);

            Assert.That(_director.OverlayCanvas, Is.Not.Null);
            Assert.That(_director.OverlayCanvas.sortingOrder, Is.EqualTo(14));
            Assert.That(_director.OverlayCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsOverlayVisible, Is.True);
            Assert.That(_director.PoolSize, Is.EqualTo(16));
            Assert.That(_director.ActivePuffCount, Is.EqualTo(1));

            var graphics = _director.OverlayCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(16));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            // 7x5 point-filtered pixel cloud has solid core and transparent corners.
            Assert.That(_director.PuffTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.PuffTexture.width, Is.EqualTo(7));
            Assert.That(_director.PuffTexture.height, Is.EqualTo(5));
            Assert.That(_director.PuffTexture.GetPixel(3, 2).a, Is.EqualTo(1f));
            Assert.That(_director.PuffTexture.GetPixel(0, 4).a, Is.EqualTo(0f));

            // Non-finite inputs must be safely ignored.
            _director.EmitPuffAtScreenPosition(
                new Vector2(float.NaN, 100f),
                Vector2.right,
                FootstepSurfaceKind.TimberBridge);
            Assert.That(_director.ActivePuffCount, Is.EqualTo(1));

            _director.StepPuffs(float.NaN);
            Assert.That(_director.ActivePuffCount, Is.EqualTo(1));

            // Mid-life step keeps puff visible; full duration expires and hides overlay.
            _director.StepPuffs(0.18f);
            Assert.That(_director.ActivePuffCount, Is.EqualTo(1));
            Assert.That(_director.IsOverlayVisible, Is.True);

            _director.StepPuffs(0.30f);
            Assert.That(_director.ActivePuffCount, Is.EqualTo(0));
            Assert.That(_director.IsOverlayVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.OverlayCanvas, Is.Null);
            Assert.That(_director.PuffTexture, Is.Null);
        }

        [Test]
        public void LiveWorldMovement_TracksHeroNotCameraAndClearsOnDispose()
        {
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(_host.transform, "Footstep world test",
                    M02HarborTown.StartMarker, M02HarborTown.HarborOfficeDoorMarker,
                    "Reach the harbor office", "前往港务署", () => { }, holdWorldOnArrival: true);
                Assert.That(walk, Is.Not.Null);
                var town = walk.World;
                town.WorldCamera.rect = new Rect(0f, 0f, 1f, 1f);
                town.SnapCameraToFocus();
                Vector3 hero = town.PlayerWorldPosition;
                Assert.That(hero, Is.Not.EqualTo(Vector3.zero));
                _director.RefreshActiveWorld();
                _director.StepWorldTracking(0.05f);

                town.CameraFocus.position += new Vector3(0.75f, 0f, 0f);
                _director.StepWorldTracking(0.05f);
                Assert.That(town.PlayerWorldPosition, Is.EqualTo(hero));
                Assert.That(_director.ActivePuffCount, Is.Zero, "Camera reframing is not a footstep.");

                Vector3 point = town.WorldRoot.InverseTransformPoint(hero);
                var cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                bool moved = false;
                foreach (Vector2Int step in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    if (!town.Map.IsBlocked(cell.x + step.x, cell.y + step.y) && walk.PlaceAtCell(cell + step))
                    {
                        moved = true;
                        break;
                    }
                }
                Assert.That(moved, Is.True, "The authored start has a walkable neighboring cell.");
                town.Sync();
                town.SnapCameraToFocus();
                Assert.That(Vector3.Distance(hero, town.PlayerWorldPosition), Is.GreaterThan(0.52f));
                _director.StepWorldTracking(0.05f);
                Assert.That(_director.ActivePuffCount, Is.EqualTo(1));
                Assert.That(_director.IsOverlayVisible, Is.True);

                walk.PlaceAtTarget();
                town.Sync();
                _director.StepWorldTracking(0.05f);
                Assert.That(_director.ActivePuffCount, Is.EqualTo(1), "Teleporting must not emit dust.");

                walk.Release();
                _director.RefreshActiveWorld();
                Assert.That(_director.ActivePuffCount, Is.Zero);
                Assert.That(_director.IsOverlayVisible, Is.False);
            }
            finally
            {
                walk?.Release();
            }
        }
    }
}
