using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborWindvaneBreezeStreamerOverhaulTests
    {
        [Test]
        public void HarborWindvaneStreamer_StartsDormant_DriftsPixelSnappedRibbons_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborWindvaneStreamerTestHost");
            try
            {
                RpgLiveHarborWindvaneBreezeStreamerOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborWindvaneBreezeStreamerOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsWindStreamerActive);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.RibbonRendererCount);
                Assert.AreEqual(0, overhaul.ActiveRibbonCount);

                Vector3 rawOrigin = new Vector3(-2.63f, 3.81f, 0f);
                overhaul.SetWindStreamerActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsWindStreamerActive);
                Assert.NotNull(overhaul.PennantRenderer);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.PennantRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.ActiveRibbonCount);

                float initialRibbonX = overhaul.RibbonRenderers[0].transform.position.x;

                overhaul.StepWindStreamer(0.35f);

                Assert.IsTrue(overhaul.IsWindStreamerActive);
                Assert.Greater(overhaul.RibbonRenderers[0].transform.position.x, initialRibbonX);

                for (int i = 0; i < overhaul.RibbonRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.RibbonRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborWindvaneBreezeStreamerOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetWindStreamerActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsWindStreamerActive);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveRibbonCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborWindvaneBreezeStreamerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActiveStreamer_RebuildsDestroyedChildrenWithoutDuplicatingSurvivors()
        {
            GameObject host = new GameObject("WindvaneRendererRecovery");
            try
            {
                var overhaul = host.AddComponent<RpgLiveHarborWindvaneBreezeStreamerOverhaul>();
                Vector3 origin = new Vector3(1.13f, -2.37f, 0f);
                overhaul.SetWindStreamerActive(true, origin);
                SpriteRenderer survivor = overhaul.RibbonRenderers[1];

                Object.DestroyImmediate(overhaul.PennantRenderer.gameObject);
                Object.DestroyImmediate(overhaul.RibbonRenderers[0].gameObject);
                Assert.DoesNotThrow(() => overhaul.StepWindStreamer(0.25f));

                Assert.IsTrue(overhaul.IsWindStreamerActive);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.QuantizeToPixelGrid(origin),
                    overhaul.PennantRenderer.transform.position);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.ActiveRibbonCount);
                Assert.AreSame(survivor, overhaul.RibbonRenderers[1]);
                Assert.AreEqual(1 + RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, host.transform.childCount);

                overhaul.StepWindStreamer(0.25f);
                Assert.AreEqual(1 + RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, host.transform.childCount);
                overhaul.SetDormant();
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveRibbonCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborWindvaneBreezeStreamerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActiveStreamer_RebindsReleasedSpritesToExistingRenderers()
        {
            GameObject host = new GameObject("WindvaneSpriteRecovery");
            try
            {
                var overhaul = host.AddComponent<RpgLiveHarborWindvaneBreezeStreamerOverhaul>();
                overhaul.SetWindStreamerActive(true, Vector3.zero);
                SpriteRenderer pennant = overhaul.PennantRenderer;
                SpriteRenderer ribbon = overhaul.RibbonRenderers[0];

                RpgLiveHarborWindvaneBreezeStreamerOverhaul.ReleaseCachedSprites();
                overhaul.StepWindStreamer(0.1f);

                Assert.AreSame(pennant, overhaul.PennantRenderer);
                Assert.AreSame(ribbon, overhaul.RibbonRenderers[0]);
                Assert.IsTrue(pennant.sprite != null);
                Assert.AreEqual(FilterMode.Point, pennant.sprite.texture.filterMode);
                foreach (SpriteRenderer renderer in overhaul.RibbonRenderers)
                {
                    Assert.IsTrue(renderer.sprite != null);
                    Assert.AreEqual(FilterMode.Point, renderer.sprite.texture.filterMode);
                }

                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.ActiveRibbonCount);
                Assert.AreEqual(1 + RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, host.transform.childCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborWindvaneBreezeStreamerOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
