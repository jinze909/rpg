using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Gate for presentation effects that create their DontDestroyOnLoad host
    /// on first use instead of at scene load. A dormant effect that is never
    /// triggered therefore never exists and never runs Update.
    /// <para>
    /// Each converted effect's static <c>Instance</c> getter, its public
    /// <c>Ensure*Instance</c> creator and the static <c>*Global</c> trigger
    /// APIs that call them create the host only while
    /// <see cref="CanCreate"/> is true: in Play Mode, and not while the
    /// application or Play Mode session is shutting down, so teardown code
    /// cannot spawn a new host. Outside Play Mode the getter returns only an
    /// instance a caller bound explicitly (for example an EditMode test).
    /// </para>
    /// </summary>
    public static class RpgLazyEffectHost
    {
        private static bool s_quitting;

        /// <summary>True when a lazy effect may create its Play Mode host.</summary>
        public static bool CanCreate => Application.isPlaying && !s_quitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            // Also runs on each Play Mode entry with domain reload disabled.
            s_quitting = false;
            Application.quitting -= MarkQuitting;
            Application.quitting += MarkQuitting;
        }

        private static void MarkQuitting()
        {
            s_quitting = true;
        }
    }
}
