using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatImpactMicroShakeOverhaulTests
    {
        [Test]
        public void IdleShakeNeverTouchesCameraPosition()
        {
            var host = new GameObject("ShakeIdleHost");
            var cam = new GameObject("ShakeIdleCam");
            cam.transform.localPosition = new Vector3(4.5f, -2.25f, -10f);
            try
            {
                var shake = host.AddComponent<RpgLiveCombatImpactMicroShakeOverhaul>();
                shake.StepShake(cam.transform, 0.05f);

                Assert.That(shake.IsShaking, Is.False);
                Assert.That(shake.AppliedOffset, Is.EqualTo(Vector3.zero));
                Assert.That(cam.transform.localPosition, Is.EqualTo(new Vector3(4.5f, -2.25f, -10f)));
            }
            finally
            {
                Object.DestroyImmediate(cam);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TriggerImpactShakeOffsetsOnPixelGridAndRestoresExactCameraPositionAfterDecay()
        {
            var host = new GameObject("ShakeActiveHost");
            var cam = new GameObject("ShakeActiveCam");
            Vector3 origin = new Vector3(12f, 3f, -10f);
            cam.transform.localPosition = origin;
            try
            {
                var shake = host.AddComponent<RpgLiveCombatImpactMicroShakeOverhaul>();
                shake.TriggerImpactShake(1.0f, Vector2.right);
                Assert.That(shake.IsShaking, Is.True);

                // Initial impact pulse displaces camera on pixel grid without drifting Z.
                shake.StepShake(cam.transform, 0.01f);
                Assert.That(shake.AppliedOffset.magnitude, Is.GreaterThan(0f));
                Assert.That(cam.transform.localPosition.z, Is.EqualTo(origin.z));

                // After decay duration, camera returns to exact original position with zero drift.
                shake.StepShake(cam.transform, 0.50f);
                Assert.That(shake.IsShaking, Is.False);
                Assert.That(shake.AppliedOffset, Is.EqualTo(Vector3.zero));
                Assert.That(Vector3.Distance(cam.transform.localPosition, origin), Is.LessThan(0.0001f));
            }
            finally
            {
                Object.DestroyImmediate(cam);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ClearShakeImmediatelyRestoresCameraPositionMidImpulse()
        {
            var host = new GameObject("ShakeClearHost");
            var cam = new GameObject("ShakeClearCam");
            Vector3 origin = new Vector3(-3f, 7f, -10f);
            cam.transform.localPosition = origin;
            try
            {
                var shake = host.AddComponent<RpgLiveCombatImpactMicroShakeOverhaul>();
                shake.TriggerImpactShake(0.9f, Vector2.up);
                shake.StepShake(cam.transform, 0.01f);
                Assert.That(shake.AppliedOffset.magnitude, Is.GreaterThan(0f));

                shake.ClearShake();
                Assert.That(shake.IsShaking, Is.False);
                Assert.That(Vector3.Distance(cam.transform.localPosition, origin), Is.LessThan(0.0001f));
            }
            finally
            {
                Object.DestroyImmediate(cam);
                Object.DestroyImmediate(host);
            }
        }
    }
}
