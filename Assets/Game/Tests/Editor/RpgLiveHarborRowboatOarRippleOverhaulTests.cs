using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborRowboatOarRippleOverhaulTests
    {
        [Test]
        public void HarborRowboatWake_StartsDormant_DriftsPixelSnappedRipples_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborRowboatWakeTestHost");
            try
            {
                RpgLiveHarborRowboatOarRippleOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborRowboatOarRippleOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsRowboatWakeActive);
                Assert.AreEqual(RpgLiveHarborRowboatOarRippleOverhaul.WakeCount, overhaul.WakeRendererCount);
                Assert.AreEqual(0, overhaul.ActiveWakeCount);

                Vector3 rawOrigin = new Vector3(-3.89f, -1.73f, 0f);
                overhaul.SetRowboatWakeActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsRowboatWakeActive);
                Assert.NotNull(overhaul.HullReflectionRenderer);
                Assert.IsTrue(overhaul.HullReflectionRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HullReflectionRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborRowboatOarRippleOverhaul.WakeCount, overhaul.ActiveWakeCount);

                float initialWakeX = overhaul.WakeRenderers[0].transform.position.x;

                overhaul.StepRowboatWake(0.40f);

                Assert.IsTrue(overhaul.IsRowboatWakeActive);
                Assert.AreNotEqual(initialWakeX, overhaul.WakeRenderers[0].transform.position.x);

                for (int i = 0; i < overhaul.WakeRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.WakeRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborRowboatOarRippleOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetRowboatWakeActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsRowboatWakeActive);
                Assert.IsFalse(overhaul.HullReflectionRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveWakeCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborRowboatOarRippleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
