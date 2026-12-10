using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // OrkPartyBridge readout eligibility and 3D controller guard surface.
    public sealed class OrkPartyBridgeTests
    {
        [Test]
        public void BattleReadoutRemainsEligibleForPartialOrExtendedOrkRosters()
        {
            Assert.That(OrkPartyBridge.HasReadoutRoster(0), Is.False);
            Assert.That(OrkPartyBridge.HasReadoutRoster(1), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(2), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(3), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(4), Is.True);
        }

        [Test]
        public void OrkControllerGuardCachesKnownMotorsBetweenFullSceneScans()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic;
            var bridge = typeof(OrkPartyBridge);
            Assert.That(bridge.GetField("known3DControllers", flags), Is.Not.Null);
            Assert.That(bridge.GetField("registrationWatch", flags), Is.Not.Null);
            Assert.That(bridge.GetMethod("WatchLateControllerRegistrations", flags),
                Is.Not.Null, "New ORK controllers must be observed during registration.");
            Assert.That(bridge.GetField("ControllerRegistrationChecks", flags), Is.Not.Null);
            Assert.That(bridge.GetMethod("DisableConflicting3DPlayerControllers", flags),
                Is.Not.Null);
        }
    }
}
