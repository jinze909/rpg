using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveMeadowButterflyFlutterPairOverhaulTests
    {
        [Test]
        public void MeadowButterflies_StartsDormant_FluttersPixelSnappedPair_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("MeadowButterfliesTestHost");
            try
            {
                RpgLiveMeadowButterflyFlutterPairOverhaul overhaul =
                    host.AddComponent<RpgLiveMeadowButterflyFlutterPairOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsMeadowButterfliesActive);
                Assert.AreEqual(RpgLiveMeadowButterflyFlutterPairOverhaul.ButterflyCount, overhaul.ButterflyRendererCount);
                Assert.AreEqual(0, overhaul.ActiveButterflyCount);
                Assert.AreEqual(RpgLiveMeadowButterflyFlutterPairOverhaul.PollenCount, overhaul.PollenRendererCount);
                Assert.AreEqual(0, overhaul.ActivePollenCount);

                Vector3 rawOrigin = new Vector3(2.89f, -1.41f, 0f);
                overhaul.SetMeadowButterfliesActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsMeadowButterfliesActive);
                Assert.AreEqual(RpgLiveMeadowButterflyFlutterPairOverhaul.ButterflyCount, overhaul.ActiveButterflyCount);
                Assert.AreEqual(RpgLiveMeadowButterflyFlutterPairOverhaul.PollenCount, overhaul.ActivePollenCount);

                Vector3 initialButterflyPos = overhaul.ButterflyRenderers[0].transform.position;

                overhaul.StepMeadowButterflies(0.42f);

                Assert.IsTrue(overhaul.IsMeadowButterfliesActive);
                Assert.AreNotEqual(initialButterflyPos, overhaul.ButterflyRenderers[0].transform.position);

                for (int i = 0; i < overhaul.ButterflyRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.ButterflyRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveMeadowButterflyFlutterPairOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                for (int i = 0; i < overhaul.PollenRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.PollenRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveMeadowButterflyFlutterPairOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetMeadowButterfliesActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsMeadowButterfliesActive);
                Assert.AreEqual(0, overhaul.ActiveButterflyCount);
                Assert.AreEqual(0, overhaul.ActivePollenCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveMeadowButterflyFlutterPairOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
