using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSkyCloudShadowsAndCoastalDriftOverhaulTests
    {
        [Test]
        public void CloudShadowsStartHiddenWhenExplorationIsInactive()
        {
            var host = new GameObject("CloudShadowsHiddenTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>();
                overhaul.SetExplorationActive(false);

                Assert.That(overhaul.IsExplorationActive, Is.False);
                Assert.That(overhaul.CloudCount, Is.EqualTo(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.CloudShadowCount));
                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.That(sr.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CloudShadowsDriftAndWrapCleanlyWithPointFilteredSprites()
        {
            var host = new GameObject("CloudShadowsDriftTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>();
                overhaul.SetExplorationActive(true);

                Vector2 before = overhaul.GetCloudOffsetAt(0);
                overhaul.StepCloudDrift(new Vector3(5f, 2f, 0f), 2.0f);
                Vector2 after = overhaul.GetCloudOffsetAt(0);

                Assert.That(after.x, Is.GreaterThan(before.x));
                Assert.That(after.y, Is.LessThan(before.y));

                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Assert.That(sr.enabled, Is.True);
                    Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                    Assert.That(sr.color.a, Is.LessThanOrEqualTo(0.15f));
                }

                // Long drift wraps cleanly inside [-WrapHalfExtent, +WrapHalfExtent].
                overhaul.StepCloudDrift(Vector3.zero, 120f);
                Vector2 wrapped = overhaul.GetCloudOffsetAt(0);
                Assert.That(Mathf.Abs(wrapped.x), Is.LessThanOrEqualTo(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.WrapHalfExtentX));
                Assert.That(Mathf.Abs(wrapped.y), Is.LessThanOrEqualTo(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.WrapHalfExtentY));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CloudShadowsHideDuringDirectCombatEvenWhenTheMoverRemains()
        {
            var host = new GameObject("CloudShadowsCombatTransitionTest");
            try
            {
                var shadows = host.AddComponent<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>();
                shadows.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: false);
                Assert.That(shadows.IsExplorationActive, Is.True);
                var sprites = host.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(sprites.Length, Is.EqualTo(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.CloudShadowCount));

                shadows.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: true);
                Assert.That(shadows.IsExplorationActive, Is.False);
                Vector2 offset = shadows.GetCloudOffsetAt(0);
                shadows.StepCloudDrift(Vector3.zero, 1f);
                Assert.That(shadows.GetCloudOffsetAt(0), Is.EqualTo(offset));
                foreach (SpriteRenderer sprite in sprites)
                    Assert.That(sprite.enabled, Is.False);

                shadows.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: false);
                Assert.That(shadows.IsExplorationActive, Is.True);
                foreach (SpriteRenderer sprite in sprites)
                    Assert.That(sprite.enabled, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void WrapCoordinateWrapsSymmetricallyAcrossPositiveAndNegativeBounds()
        {
            Assert.That(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.WrapCoordinate(20f, 18f), Is.EqualTo(-16f).Within(0.001f));
            Assert.That(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.WrapCoordinate(-20f, 18f), Is.EqualTo(16f).Within(0.001f));
            Assert.That(RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.WrapCoordinate(5f, 18f), Is.EqualTo(5f).Within(0.001f));
        }
    }
}
