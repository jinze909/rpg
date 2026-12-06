using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSprintTrailAndAfterimageOverhaulTests
    {
        [Test]
        public void ProceduralTrailSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var wisp = RpgLiveSprintTrailAndAfterimageOverhaul.GetOrCreateWispSprite();
                var speck = RpgLiveSprintTrailAndAfterimageOverhaul.GetOrCreateSpeckSprite();

                Assert.IsNotNull(wisp);
                Assert.IsNotNull(speck);
                Assert.AreEqual(FilterMode.Point, wisp.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, speck.texture.filterMode);
                Assert.AreEqual(7, wisp.texture.width);
                Assert.AreEqual(3, wisp.texture.height);
                Assert.AreEqual(3, speck.texture.width);
                Assert.AreEqual(2, speck.texture.height);
            }
            finally
            {
                RpgLiveSprintTrailAndAfterimageOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void MovementTrailSamplesTheConfiguredActorRatherThanTheTrialRoot()
        {
            var owner = new GameObject("Fixed Soundwell trial root");
            var hero = new GameObject("Actual leader body");
            var replacement = new GameObject("Replacement leader");
            var pool = new GameObject("Trail visuals");
            var config = ScriptableObject.CreateInstance<SoundwellPartyConfig>();
            try
            {
                var mover = owner.AddComponent<PartyMovement2D>();
                mover.Configure(hero.transform, config);
                var fx = pool.AddComponent<RpgLiveSprintTrailAndAfterimageOverhaul>();
                var step = fx.GetType().GetMethod("SampleLeaderStep",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(step, Is.Not.Null);
                void Step() => step.Invoke(fx, new object[] { mover });

                Step();
                owner.transform.position = Vector3.right * 0.65f;
                Step();
                Assert.That(fx.ActiveParticleCount, Is.Zero, "Moving only the host cannot emit dust.");
                hero.transform.position = Vector3.right * 0.65f;
                Step();
                Assert.That(fx.ActiveParticleCount, Is.EqualTo(1), "Moving the actual hero emits the visual trail.");
                hero.transform.position = Vector3.right * 10f;
                Step();
                Assert.That(fx.ActiveParticleCount, Is.Zero, "A warp clears the old trail and does not emit dust.");
                replacement.transform.position = Vector3.right * 10.8f;
                mover.Configure(replacement.transform, config);
                Step();
                Assert.That(fx.ActiveParticleCount, Is.Zero, "Changing leaders cannot emit a cross-character trail.");
                replacement.transform.position += Vector3.right * 0.65f;
                Step();
                Assert.That(fx.ActiveParticleCount, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(pool);
                Object.DestroyImmediate(replacement);
                Object.DestroyImmediate(hero);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void SpawnTrailWisp_AnimatesAndExpiresCleanly()
        {
            var go = new GameObject("TestSprintTrailOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveSprintTrailAndAfterimageOverhaul>();
                Assert.AreEqual(0, overhaul.ActiveParticleCount);

                overhaul.SpawnTrailWisp(new Vector3(3f, 2f, 0f), Vector2.right);
                overhaul.SpawnTrailWisp(new Vector3(3.6f, 2f, 0f), Vector2.right);
                Assert.AreEqual(2, overhaul.ActiveParticleCount);

                overhaul.AdvanceParticles(0.2f);
                Assert.AreEqual(2, overhaul.ActiveParticleCount);

                overhaul.AdvanceParticles(0.3f);
                Assert.AreEqual(0, overhaul.ActiveParticleCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveSprintTrailAndAfterimageOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
