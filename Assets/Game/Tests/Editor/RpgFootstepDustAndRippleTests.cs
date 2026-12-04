using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFootstepDustAndRippleTests
    {
        private GameObject _host;
        private RpgFootstepDustAndRippleDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("FootstepDustRippleTestHost");
            _director = _host.AddComponent<RpgFootstepDustAndRippleDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupAll();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void ResolveSurfaceKind_DistinguishesDryBridgeAndShorelineOnLiveLinchaoMap()
        {
            var owner = new GameObject("Linchao footstep surface test");
            LinchaoSquareWorld town = null;
            try
            {
                town = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(town, Is.Not.Null);
                int initialChildCount = town.WorldRoot.childCount;

                bool sawDry = false;
                bool sawBridge = false;
                bool sawShore = false;

                for (int y = 0; y < town.Map.Height; y++)
                {
                    for (int x = 0; x < town.Map.Width; x++)
                    {
                        FootstepSurfaceKind kind = RpgFootstepDustAndRippleDirector.ResolveSurfaceKind(town.Map, x, y);
                        if (town.Map.IsBridge(x, y))
                        {
                            Assert.That(kind, Is.EqualTo(FootstepSurfaceKind.WoodBoard));
                            sawBridge = true;
                        }
                        else if (town.Map.IsWater(x, y))
                        {
                            Assert.That(kind, Is.EqualTo(FootstepSurfaceKind.ShoreRipple));
                            sawShore = true;
                        }
                        else if (kind == FootstepSurfaceKind.DryDust)
                        {
                            sawDry = true;
                        }
                    }
                }

                Assert.That(sawDry, Is.True, "Expected inland dry stone tiles.");
                Assert.That(sawShore, Is.True, "Expected water/shoreline tiles.");
                Assert.That(sawBridge, Is.True, "Expected bridge tiles on Linchao map.");
                Assert.That(town.WorldRoot.childCount, Is.EqualTo(initialChildCount));
                Assert.That(
                    RpgFootstepDustAndRippleDirector.ResolveSurfaceKind(null, 0, 0),
                    Is.EqualTo(FootstepSurfaceKind.DryDust));
            }
            finally
            {
                town?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void EmitFootstepAndStepParticles_UsesPointFilteredSpritesPoolAndCleansUp()
        {
            _director.EmitFootstep(new Vector3(1f, 2f, 0f), Vector2.right, FootstepSurfaceKind.DryDust, 4, true);
            _director.EmitFootstep(new Vector3(2f, 2f, 0f), Vector2.up, FootstepSurfaceKind.ShoreRipple, 4, false);
            _director.EmitFootstep(new Vector3(float.NaN, float.PositiveInfinity, 0f), new Vector2(float.NaN, 1f), FootstepSurfaceKind.WoodBoard);

            Assert.That(_director.WorldVisualsRoot, Is.Not.Null);
            Assert.That(_director.PoolCapacity, Is.EqualTo(RpgFootstepDustAndRippleDirector.DefaultPoolCapacity));
            Assert.That(_director.ActiveParticleCount, Is.EqualTo(3));

            Assert.That(_director.DustPuffTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.DustPuffTexture.GetPixel(4, 3).a, Is.EqualTo(1f));
            Assert.That(_director.DustPuffTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            Assert.That(_director.RippleRingTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.RippleRingTexture.GetPixel(6, 3).a, Is.EqualTo(0f));
            Assert.That(_director.RippleRingTexture.GetPixel(6, 1).a, Is.EqualTo(1f));
            Assert.That(_director.RippleRingTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            for (int i = 0; i < RpgFootstepDustAndRippleDirector.DefaultPoolCapacity + 6; i++)
            {
                _director.EmitFootstep(new Vector3(i * 0.25f, 0f, 0f), Vector2.left, FootstepSurfaceKind.DryDust);
            }

            Assert.That(_director.ActiveParticleCount, Is.EqualTo(RpgFootstepDustAndRippleDirector.DefaultPoolCapacity));

            for (int step = 0; step < 12; step++)
            {
                _director.StepParticles(0.08f);
            }

            Assert.That(_director.ActiveParticleCount, Is.EqualTo(0));

            _director.CleanupAll();
            Assert.That(_director.WorldVisualsRoot, Is.Null);
            Assert.That(_director.DustPuffTexture, Is.Null);
            Assert.That(_director.RippleRingTexture, Is.Null);
            Assert.That(_director.PoolCapacity, Is.EqualTo(0));
        }

        [Test]
        public void RegisterWalkerAndStepWalkers_EmitsOnStrideAndIgnoresTeleports()
        {
            var walkerObj = new GameObject("MockExplorerWalker");
            try
            {
                walkerObj.transform.position = Vector3.zero;
                Assert.That(_director.RegisterWalker(walkerObj.transform, 5), Is.True);
                Assert.That(_director.RegisterWalker(walkerObj.transform, 5), Is.False);
                Assert.That(_director.TrackedWalkerCount, Is.EqualTo(1));

                // Move steadily forward across multiple strides
                for (int i = 1; i <= 10; i++)
                {
                    walkerObj.transform.position = new Vector3(i * 0.12f, 0f, 0f);
                    _director.StepWalkers(0.05f);
                }

                Assert.That(_director.ActiveParticleCount, Is.GreaterThanOrEqualTo(2));
                Assert.That(walkerObj.transform.childCount, Is.EqualTo(0), "Walker hierarchy must stay untouched.");

                // Clear active particles, then simulate a large scene-swap teleport
                for (int step = 0; step < 12; step++)
                {
                    _director.StepParticles(0.08f);
                }

                Assert.That(_director.ActiveParticleCount, Is.EqualTo(0));

                walkerObj.transform.position = new Vector3(40f, 25f, 0f);
                _director.StepWalkers(0.05f);
                Assert.That(_director.ActiveParticleCount, Is.EqualTo(0), "Large teleports must not emit footstep puffs.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(walkerObj);
            }
        }
    }
}
