using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatSilverPhantomStepOverhaulTests
    {
        [Test]
        public void PhantomStep_ActivatesPixelSnappedTrailAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("SilverPhantomStepTestHost");
                var overhaul = host.AddComponent<RpgLiveCombatSilverPhantomStepOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerPhantomStep(
                    new Vector3(1.03f, 2.07f, 0f),
                    new Vector3(3.11f, 2.07f, 0f),
                    0.40f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(RpgLiveCombatSilverPhantomStepOverhaul.AfterimageCount, overhaul.AfterimageRenderers.Count);
                Assert.AreEqual(RpgLiveCombatSilverPhantomStepOverhaul.StreakCount, overhaul.StreakRenderers.Count);
                Assert.AreEqual(RpgLiveCombatSilverPhantomStepOverhaul.MoteCount, overhaul.MoteRenderers.Count);

                for (int i = 0; i < overhaul.AfterimageRenderers.Count; i++)
                {
                    var sr = overhaul.AfterimageRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    Assert.AreEqual(RpgLiveCombatSilverPhantomStepOverhaul.PixelsPerUnit, sr.sprite.pixelsPerUnit, 1e-3f);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.StreakRenderers.Count; i++)
                {
                    var sr = overhaul.StreakRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.MoteRenderers.Count; i++)
                {
                    var sr = overhaul.MoteRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.StepEffect(0.20f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                Assert.Greater(overhaul.AfterimageRenderers[2].color.a, 0f);
                Assert.Less(overhaul.AfterimageRenderers[2].color.a, 1f);

                overhaul.StepEffect(0.25f);
                Assert.IsFalse(overhaul.IsActive);

                for (int i = 0; i < overhaul.AfterimageRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.AfterimageRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.StreakRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.StreakRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.MoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.MoteRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatSilverPhantomStepOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PhantomStep_RejectsInactiveActorDeactivatesOnDisableAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject actor = null;
            try
            {
                host = new GameObject("SilverPhantomStepLifecycleHost");
                actor = new GameObject("SilverPhantomStepActorAnchor");
                actor.transform.position = new Vector3(1.5f, 2.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatSilverPhantomStepOverhaul>();

                overhaul.TriggerFromAnchor(null, Vector3.right);
                Assert.IsFalse(overhaul.IsActive);

                actor.SetActive(false);
                overhaul.TriggerFromAnchor(actor.transform, Vector3.right);
                Assert.IsFalse(overhaul.IsActive);

                actor.SetActive(true);
                overhaul.TriggerFromAnchor(actor.transform, new Vector3(2.0f, 0f, 0f), 0.40f);
                Assert.IsTrue(overhaul.IsActive);

                actor.SetActive(false);
                overhaul.StepEffect(0.08f);
                Assert.IsFalse(overhaul.IsActive);
                for (int i = 0; i < overhaul.AfterimageRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.AfterimageRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.StreakRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.StreakRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.MoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.MoteRenderers[i].enabled);
                }

                actor.SetActive(true);
                overhaul.TriggerFromAnchor(actor.transform, new Vector3(2.0f, 0f, 0f), 0.40f);
                overhaul.TriggerPhantomStep(new Vector3(0.5f, 1.0f, 0f), new Vector3(2.5f, 1.0f, 0f), 0.40f);
                actor.SetActive(false);
                overhaul.StepEffect(0.08f);
                Assert.IsTrue(overhaul.IsActive);
            }
            finally
            {
                if (actor != null)
                {
                    Object.DestroyImmediate(actor);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatSilverPhantomStepOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatSilverPhantomStepOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatSilverPhantomStepOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
