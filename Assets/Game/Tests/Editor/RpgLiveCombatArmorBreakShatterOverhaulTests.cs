using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatArmorBreakShatterOverhaulTests
    {
        [Test]
        public void ProceduralArmorBreakSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var left = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateLeftHalfSprite();
                var right = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateRightHalfSprite();
                var splinter = RpgLiveCombatArmorBreakShatterOverhaul.GetOrCreateSplinterSprite();

                Assert.IsNotNull(left);
                Assert.IsNotNull(right);
                Assert.IsNotNull(splinter);

                Assert.AreEqual(FilterMode.Point, left.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, right.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, splinter.texture.filterMode);

                Assert.AreEqual(7, left.texture.width);
                Assert.AreEqual(13, left.texture.height);
                Assert.AreEqual(7, right.texture.width);
                Assert.AreEqual(13, right.texture.height);
                Assert.AreEqual(4, splinter.texture.width);
                Assert.AreEqual(4, splinter.texture.height);
            }
            finally
            {
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerArmorBreak_AnimatesSplitAndCompletesCleanly()
        {
            var go = new GameObject("TestArmorBreakShatterOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();
                Assert.IsFalse(overhaul.IsShatterActive);

                overhaul.TriggerArmorBreak(new Vector3(2f, 0f, 0f), 0.6f);
                Assert.IsTrue(overhaul.IsShatterActive);

                overhaul.AdvanceShatter(0.25f);
                Assert.IsTrue(overhaul.IsShatterActive);
                Assert.Greater(overhaul.ShatterElapsed, 0.2f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(6, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvanceShatter(0.45f);
                Assert.IsFalse(overhaul.IsShatterActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerArmorBreak_FollowsMovingFigureAndDetachesWhenFigureLeaves()
        {
            var go = new GameObject("TestAnchoredArmorBreakShatterOverhaul");
            var figure = new GameObject("Moving spearman figure");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();
                figure.transform.position = new Vector3(2f, 3f, 0f);
                Vector3 offset = new Vector3(0.125f, 0.25f, 0f);
                overhaul.TriggerArmorBreak(figure.transform, offset, 0.6f);

                var left = go.transform.Find("ArmorBreakLeftHalf")?.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(left);
                Vector3 before = left.transform.position;
                Vector3 recoil = new Vector3(0.5f, 0.25f, 0f);
                figure.transform.position += recoil;
                overhaul.AdvanceShatter(0f);
                Assert.AreEqual(before.x + recoil.x, left.transform.position.x, 1e-4f);
                Assert.AreEqual(before.y + recoil.y, left.transform.position.y, 1e-4f);

                figure.SetActive(false);
                Vector3 detached = left.transform.position;
                figure.transform.position += new Vector3(2f, 0f, 0f);
                overhaul.AdvanceShatter(0f);
                Assert.AreEqual(detached.x, left.transform.position.x, 1e-4f,
                    "A hidden figure releases its anchor without teleporting the remaining effect.");
                Assert.AreEqual(detached.y, left.transform.position.y, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(figure);
                Object.DestroyImmediate(go);
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerArmorBreak_SupportsThreeConcurrentShattersWithoutInterruptingEarlierBursts()
        {
            var go = new GameObject("TestConcurrentArmorBreakShatterOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();

                overhaul.TriggerArmorBreak(new Vector3(1f, 0f, 0f), 0.5f);
                overhaul.AdvanceShatter(0.1f);
                overhaul.TriggerArmorBreak(new Vector3(3f, 0f, 0f), 0.5f);
                overhaul.AdvanceShatter(0.1f);
                overhaul.TriggerArmorBreak(new Vector3(5f, 0f, 0f), 0.5f);

                Assert.IsTrue(overhaul.IsShatterActive);
                Assert.AreEqual(3, overhaul.ActiveShatterCount);

                var left0 = go.transform.Find("ArmorBreakLeftHalf")?.GetComponent<SpriteRenderer>();
                var left1 = go.transform.Find("ArmorBreakLeftHalf_1")?.GetComponent<SpriteRenderer>();
                var left2 = go.transform.Find("ArmorBreakLeftHalf_2")?.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(left0);
                Assert.IsNotNull(left1);
                Assert.IsNotNull(left2);
                Assert.IsTrue(left0.enabled);
                Assert.IsTrue(left1.enabled);
                Assert.IsTrue(left2.enabled);
                Assert.Less(left0.transform.position.x, 1.0f);
                Assert.Greater(left1.transform.position.x, 2.0f);
                Assert.Less(left1.transform.position.x, 3.0f);
                Assert.Greater(left2.transform.position.x, 4.0f);

                // First burst finishes at 0.5s total while bursts 2 and 3 keep animating.
                overhaul.AdvanceShatter(0.35f);
                Assert.IsTrue(overhaul.IsShatterActive);
                Assert.AreEqual(2, overhaul.ActiveShatterCount);
                Assert.IsFalse(left0.enabled);
                Assert.IsTrue(left1.enabled);
                Assert.IsTrue(left2.enabled);

                // Exceeding MaxConcurrentShatters recycles the oldest slot without growing the pool.
                for (int i = 0; i < RpgLiveCombatArmorBreakShatterOverhaul.MaxConcurrentShatters + 2; i++)
                {
                    overhaul.TriggerArmorBreak(new Vector3(i * 2f, 0f, 0f), 0.5f);
                }

                Assert.AreEqual(RpgLiveCombatArmorBreakShatterOverhaul.MaxConcurrentShatters, overhaul.ActiveShatterCount);
                Assert.AreEqual(RpgLiveCombatArmorBreakShatterOverhaul.MaxConcurrentShatters * 6,
                    go.GetComponentsInChildren<SpriteRenderer>(true).Length);

                var retained = new System.Collections.Generic.List<int>();
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.enabled && sr.name.StartsWith("ArmorBreakLeftHalf", System.StringComparison.Ordinal))
                        retained.Add(Mathf.RoundToInt(sr.transform.position.x / 2f));
                }
                var expected = new System.Collections.Generic.List<int>();
                for (int i = 2; i < RpgLiveCombatArmorBreakShatterOverhaul.MaxConcurrentShatters + 2; i++)
                    expected.Add(i);
                CollectionAssert.AreEquivalent(expected, retained);

                overhaul.StopShatter();
                Assert.IsFalse(overhaul.IsShatterActive);
                Assert.AreEqual(0, overhaul.ActiveShatterCount);
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Assert.IsFalse(sr.enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
