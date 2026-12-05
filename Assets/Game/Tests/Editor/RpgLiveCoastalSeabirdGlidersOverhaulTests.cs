using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalSeabirdGlidersOverhaulTests
    {
        [Test]
        public void FlockBuildsPointFilteredBirdsMovesHorizontallyAndHidesOutsideExploration()
        {
            var host = new GameObject("SeabirdHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCoastalSeabirdGlidersOverhaul>();
                Assert.That(overhaul.IsFlockVisible, Is.False);

                overhaul.SetExplorationVisible(true);
                Assert.That(overhaul.BirdCount, Is.EqualTo(RpgLiveCoastalSeabirdGlidersOverhaul.FlockSize));
                Assert.That(overhaul.IsFlockVisible, Is.True);

                SpriteRenderer[] renderers = host.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(RpgLiveCoastalSeabirdGlidersOverhaul.FlockSize));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                overhaul.StepFlock(0f, Vector3.zero, 8f, 5f);
                float xBefore = renderers[0].transform.position.x;

                overhaul.StepFlock(0.5f, Vector3.zero, 8f, 5f);
                Assert.That(renderers[0].transform.position.x, Is.Not.EqualTo(xBefore));

                overhaul.SetExplorationVisible(false);
                Assert.That(overhaul.IsFlockVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCoastalSeabirdGlidersOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SeabirdsHideDuringDirectCombatEvenWhenMoverRemains()
        {
            var host = new GameObject("SeabirdCombatHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCoastalSeabirdGlidersOverhaul>();
                overhaul.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: false);
                Assert.That(overhaul.IsFlockVisible, Is.True);

                overhaul.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: true);
                Assert.That(overhaul.IsFlockVisible, Is.False);

                overhaul.ApplyExplorationVisibility(hasExplorationMover: true, directBattleActive: false);
                Assert.That(overhaul.IsFlockVisible, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCoastalSeabirdGlidersOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateWingUpFrameAlternatesBetweenFlapAndGlidePhases()
        {
            Assert.That(RpgLiveCoastalSeabirdGlidersOverhaul.EvaluateWingUpFrame(0.10f, 0.80f), Is.True);
            Assert.That(RpgLiveCoastalSeabirdGlidersOverhaul.EvaluateWingUpFrame(0.55f, 0.80f), Is.False);
        }
    }
}
