using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shared presentation helpers that were previously copied privately into
    /// the presentation directors, overhauls and HUD panels. Each body is the
    /// exact former shared copy, so callers keep identical behavior.
    /// <para>
    /// Public (not internal) so the plain EditMode test assembly
    /// <c>Rpg.Bootstrap.EditorTests</c> can exercise it directly.
    /// </para>
    /// </summary>
    public static class RpgPresentationMath
    {
        /// <summary>
        /// Pixel grid density used by <see cref="SnapToPixelGrid"/>: the
        /// 16 pixels-per-unit every former copy snapped to.
        /// </summary>
        public const float PixelGridPixelsPerUnit = 16f;

        /// <summary>
        /// Destroys <paramref name="obj"/> with <c>Destroy</c> in Play Mode
        /// and <c>DestroyImmediate</c> otherwise; a null (or already
        /// destroyed) object is ignored.
        /// </summary>
        public static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        /// <summary>
        /// Returns <paramref name="fallback"/> when <paramref name="value"/>
        /// is NaN or infinite; otherwise returns <paramref name="value"/>.
        /// </summary>
        public static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        /// <summary>
        /// Rounds x and y to the nearest 1/16 world unit and keeps z unchanged.
        /// </summary>
        public static Vector3 SnapToPixelGrid(Vector3 position)
        {
            return new Vector3(
                SnapScalar(position.x),
                SnapScalar(position.y),
                position.z);
        }

        private static float SnapScalar(float value)
        {
            return Mathf.Round(value * PixelGridPixelsPerUnit) / PixelGridPixelsPerUnit;
        }
    }
}
