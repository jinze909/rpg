using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

namespace Rpg.Runtime
{
    /// <summary>
    /// A single routed bell source. Runtime only reads the Unity-authored mixer;
    /// ORK remains battle authority, and there is no parallel audio playback.
    /// </summary>
    public static class RpgAudioBus
    {
        public const string MixerResource = "Audio/RpgMixer";
        public const string VolumeParameter = "SfxVolume";
        public const string MutePreferenceKey = "rpg.settings.sfx-muted.v1";
        public static bool IsMuted => PlayerPrefs.GetInt(MutePreferenceKey, 0) != 0;

        // A EchoWell stage can create more than one bell source. Keep the
        // authored mixer and SFX group across scene-local source replacements.
        private static AudioMixer cachedMixer;
        private static AudioMixerGroup cachedSfxGroup;
        private static AudioMixerGroup cachedAmbientGroup;
        // If a damaged/missing mixer forces direct output, these live sources
        // still need to follow a later successful SFX mute change.
        private static readonly List<AudioSource> directMuteSources = new List<AudioSource>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cachedMixer = null;
            cachedSfxGroup = null;
            cachedAmbientGroup = null;
            directMuteSources.Clear();
        }

        private static void TrackDirectMuteSource(AudioSource source)
        {
            directMuteSources.RemoveAll(existing => existing == null);
            if (!directMuteSources.Contains(source))
                directMuteSources.Add(source);
            source.mute = IsMuted;
        }

        private static void ApplyDirectMute(bool muted)
        {
            for (int i = directMuteSources.Count - 1; i >= 0; i--)
            {
                AudioSource source = directMuteSources[i];
                if (source == null)
                    directMuteSources.RemoveAt(i);
                else
                    source.mute = muted;
            }
        }

        private static AudioMixer CurrentMixer()
        {
            if (cachedMixer == null)
                cachedMixer = Resources.Load<AudioMixer>(MixerResource);
            return cachedMixer;
        }

        public static void Route(AudioSource bell)
        {
            if (bell == null)
                throw new ArgumentNullException(nameof(bell));
            RouteWithMixer(bell, CurrentMixer());
        }

        // Every direct-source fallback must detach an earlier SFX output.
        // Otherwise an audible bell can remain routed through a stale muted mixer.
        // Missing/edited resources should not crash the scene while the
        // player is walking or rescuing someone. Keep a muted source muted
        // even if the authored SFX bus cannot be loaded or controlled.
        private static bool RouteWithMixer(AudioSource bell, AudioMixer mixer)
        {
            if (mixer == null)
            {
                bell.outputAudioMixerGroup = null;
                TrackDirectMuteSource(bell);
                Debug.LogError("M6 EchoWell AudioMixer asset is missing; using direct AudioSource mute fallback.");
                return false;
            }

            AudioMixerGroup output = cachedSfxGroup;
            if (output == null || output.audioMixer != mixer)
            {
                var outputs = mixer.FindMatchingGroups("SFX")
                    .Where(group => group.name == "SFX").ToArray();
                if (outputs.Length != 1)
                {
                    bell.outputAudioMixerGroup = null;
                    TrackDirectMuteSource(bell);
                    Debug.LogError("M6 EchoWell mixer must have exactly one SFX output; using direct AudioSource mute fallback.");
                    return false;
                }
                cachedSfxGroup = output = outputs[0];
            }

            bell.outputAudioMixerGroup = output;
            if (!mixer.SetFloat(VolumeParameter, IsMuted ? -80f : 0f))
            {
                bell.outputAudioMixerGroup = null;
                TrackDirectMuteSource(bell);
                Debug.LogError("M6 EchoWell SFX volume parameter is unavailable; using direct AudioSource mute fallback.");
                return false;
            }

            // The saved mixer is authoritative again; do not retain a stale
            // per-source mute or direct-fallback tracking from an earlier route.
            directMuteSources.Remove(bell);
            bell.mute = false;
            return true;
        }

        /// <summary>
        /// Route a looping ambience source to the M6 mixer's Ambient group.
        /// The saved sound preference still mutes it: the exposed volume
        /// parameter only drives SFX, so ambience follows the preference
        /// directly on the source. Without the mixer or the group it plays
        /// unrouted, still muted when the player muted sound.
        /// </summary>
        public static bool RouteAmbient(AudioSource source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            AudioMixer mixer = CurrentMixer();
            AudioMixerGroup output = null;
            if (mixer != null)
            {
                if (cachedAmbientGroup == null || cachedAmbientGroup.audioMixer != mixer)
                {
                    var groups = mixer.FindMatchingGroups("Ambient")
                        .Where(group => group.name == "Ambient").ToArray();
                    cachedAmbientGroup = groups.Length == 1 ? groups[0] : null;
                }
                output = cachedAmbientGroup;
            }
            source.outputAudioMixerGroup = output;
            TrackDirectMuteSource(source);
            if (output == null)
                Debug.LogWarning("M6 EchoWell mixer has no single Ambient group; ambience plays unrouted.");
            return output != null;
        }

        public static bool ToggleMuted()
        {
            if (SetMuted(CurrentMixer(), !IsMuted))
                return true;
            Debug.LogError("M6 EchoWell SFX toggle unavailable; keeping the player's saved preference.");
            return false;
        }

        public static bool SetMuted(AudioMixer mixer, bool muted)
        {
            // If the authored mixer fails, a bell already routed through the
            // direct-source fallback must still obey the player's SFX toggle.
            // Do not claim success when neither a mixer nor a live fallback
            // source can be controlled.
            if (mixer == null || !mixer.SetFloat(VolumeParameter, muted ? -80f : 0f))
            {
                directMuteSources.RemoveAll(source => source == null);
                if (directMuteSources.Count == 0)
                    return false;
            }
            PlayerPrefs.SetInt(MutePreferenceKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            // The mixer cannot mute a source that previously fell back to
            // direct output. Keep that same saved choice effective for it.
            ApplyDirectMute(muted);
            return true;
        }

        public static bool TryGetVolume(AudioMixer mixer, out float decibels)
        {
            decibels = 0f;
            return mixer != null && mixer.GetFloat(VolumeParameter, out decibels);
        }
    }
}
