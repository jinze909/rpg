using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveTavernTeaSteamCurlOverhaulTests
    {
        [Test]
        public void SetSteamActive_RendersPointFilteredQuantizedSteamWisps_AndDisablesCleanly()
        {
            var host = new GameObject("TavernTeaSteamTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveTavernTeaSteamCurlOverhaul>();

                Assert.IsFalse(overhaul.IsSteamActive);
                Assert.AreEqual(RpgLiveTavernTeaSteamCurlOverhaul.SteamWispCount, overhaul.SteamWispRendererCount);

                Vector3 origin = new Vector3(1.0f, 0.5f, 0.0f);
                overhaul.SetSteamActive(true, origin);

                Assert.IsTrue(overhaul.IsSteamActive);
                float initialWisp0Y = overhaul.GetSteamWispRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.45f);

                Assert.Greater(overhaul.GetSteamWispRenderer(0).transform.position.y, initialWisp0Y);

                int enabledWisps = 0;
                for (int i = 0; i < overhaul.SteamWispRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSteamWispRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledWisps++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledWisps, 2);

                overhaul.SetSteamActive(false, origin);

                Assert.IsFalse(overhaul.IsSteamActive);
                for (int i = 0; i < overhaul.SteamWispRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSteamWispRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveTavernTeaSteamCurlOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 pos)
        {
            const float step = 1f / 16f;
            float snappedX = Mathf.Round(pos.x / step) * step;
            float snappedY = Mathf.Round(pos.y / step) * step;
            Assert.AreEqual(snappedX, pos.x, 1e-4f);
            Assert.AreEqual(snappedY, pos.y, 1e-4f);
        }
    }
}
