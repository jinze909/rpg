using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveQuestWaypointBeaconOverhaulTests
    {
        [Test]
        public void ProceduralWaypointSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var pin = RpgLiveQuestWaypointBeaconOverhaul.GetOrCreatePinSprite();
                var pulse = RpgLiveQuestWaypointBeaconOverhaul.GetOrCreatePulseRingSprite();

                Assert.IsNotNull(pin);
                Assert.IsNotNull(pulse);
                Assert.AreEqual(FilterMode.Point, pin.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, pulse.texture.filterMode);
                Assert.AreEqual(11, pin.texture.width);
                Assert.AreEqual(13, pin.texture.height);
                Assert.AreEqual(18, pulse.texture.width);
                Assert.AreEqual(10, pulse.texture.height);
            }
            finally
            {
                RpgLiveQuestWaypointBeaconOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SetAndClearWaypoint_ControlsBeaconVisibilityCleanly()
        {
            var go = new GameObject("TestQuestWaypointBeaconOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveQuestWaypointBeaconOverhaul>();
                Assert.IsFalse(overhaul.HasActiveWaypoint);

                overhaul.SetWaypointTarget(new Vector3(5f, -2f, 0f));
                Assert.IsTrue(overhaul.HasActiveWaypoint);

                overhaul.AdvanceBeacon(0.4f);
                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(2, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.ClearWaypoint();
                Assert.IsFalse(overhaul.HasActiveWaypoint);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveQuestWaypointBeaconOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
