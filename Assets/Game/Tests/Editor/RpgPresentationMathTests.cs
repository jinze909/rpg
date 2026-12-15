using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Pins the shared presentation helpers to the bodies of the private
    /// copies they replaced, so the deduplication stays behavior-neutral.
    /// </summary>
    public sealed class RpgPresentationMathTests
    {
        [Test]
        public void SanitizeFiniteReturnsFallbackForNaNAndInfinity()
        {
            Assert.That(RpgPresentationMath.SanitizeFinite(float.NaN, 1.5f), Is.EqualTo(1.5f));
            Assert.That(RpgPresentationMath.SanitizeFinite(float.PositiveInfinity, -2f), Is.EqualTo(-2f));
            Assert.That(RpgPresentationMath.SanitizeFinite(float.NegativeInfinity, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void SanitizeFiniteReturnsFiniteValuesUnchanged()
        {
            Assert.That(RpgPresentationMath.SanitizeFinite(0f, 9f), Is.EqualTo(0f));
            Assert.That(RpgPresentationMath.SanitizeFinite(-3.25f, 9f), Is.EqualTo(-3.25f));
            Assert.That(RpgPresentationMath.SanitizeFinite(float.MaxValue, 9f), Is.EqualTo(float.MaxValue));
            // No clamping: large but finite values pass through.
            Assert.That(RpgPresentationMath.SanitizeFinite(1e30f, 9f), Is.EqualTo(1e30f));
        }

        [Test]
        public void SnapToPixelGridRoundsXYToSixteenthsAndKeepsZ()
        {
            Assert.That(RpgPresentationMath.PixelGridPixelsPerUnit, Is.EqualTo(16f));

            var samples = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1.03f, -2.97f, 5.123f),
                new Vector3(0.03125f, -0.03125f, -1f),
                new Vector3(12.34567f, 89.0101f, 0.5f),
                new Vector3(-7.77f, 3.3333f, -0.001f),
            };

            foreach (Vector3 sample in samples)
            {
                // The former per-type formula: Mathf.Round(v * 16) / 16 on x
                // and y, z untouched.
                var expected = new Vector3(
                    Mathf.Round(sample.x * 16f) / 16f,
                    Mathf.Round(sample.y * 16f) / 16f,
                    sample.z);
                Vector3 actual = RpgPresentationMath.SnapToPixelGrid(sample);
                Assert.That(actual.x, Is.EqualTo(expected.x), sample.ToString("F5"));
                Assert.That(actual.y, Is.EqualTo(expected.y), sample.ToString("F5"));
                Assert.That(actual.z, Is.EqualTo(sample.z), sample.ToString("F5"));
            }

            Vector3 snapped = RpgPresentationMath.SnapToPixelGrid(new Vector3(1.03f, -2.97f, 5.123f));
            Assert.That(snapped.x, Is.EqualTo(1f));
            Assert.That(snapped.y, Is.EqualTo(-3f));
            Assert.That(snapped.z, Is.EqualTo(5.123f));

            // Mathf.Round uses banker's rounding at exact halves: 0.5/16 -> 0, 1.5/16 -> 2/16.
            Vector3 halves = RpgPresentationMath.SnapToPixelGrid(new Vector3(0.03125f, 0.09375f, 0f));
            Assert.That(halves.x, Is.EqualTo(0f));
            Assert.That(halves.y, Is.EqualTo(0.125f));
        }

        [Test]
        public void DestroySafeIgnoresNull()
        {
            Assert.DoesNotThrow(() => RpgPresentationMath.DestroySafe(null));
        }

        [Test]
        public void DestroySafeDestroysImmediatelyOutsidePlayMode()
        {
            Assert.That(Application.isPlaying, Is.False, "EditMode test expects the DestroyImmediate path.");

            var go = new GameObject("RpgPresentationMathTests.DestroySafe");
            try
            {
                RpgPresentationMath.DestroySafe(go);
                // DestroyImmediate takes effect at once; the Unity null check
                // reports the object as destroyed without waiting a frame.
                Assert.That(go == null, Is.True);

                // A second call on the destroyed object is a no-op.
                Assert.DoesNotThrow(() => RpgPresentationMath.DestroySafe(go));
            }
            finally
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
