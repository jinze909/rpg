using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    // RpgAudioBus mixer routing and its direct AudioSource mute fallback.
    public sealed class RpgAudioBusTests
    {
        [Test]
        public void MissingMixerFallbackDetachesAnEarlierSfxRoute()
        {
            // A scene-local AudioSource can outlive a mixer routing failure.
            // When the saved bus goes unavailable, a previously routed bell
            // must use direct playback rather than a stale muted SFX group.
            var mixer = Resources.Load<AudioMixer>(RpgAudioBus.MixerResource);
            Assert.That(mixer, Is.Not.Null);
            AudioMixerGroup sfx = null;
            foreach (AudioMixerGroup group in mixer.FindMatchingGroups("SFX"))
                if (group.name == "SFX")
                {
                    sfx = group;
                    break;
                }
            Assert.That(sfx, Is.Not.Null);
            var source = new GameObject("Fallback with stale SFX routing");
            bool hadMutePreference = PlayerPrefs.HasKey(RpgAudioBus.MutePreferenceKey);
            int originalMutePreference = PlayerPrefs.GetInt(RpgAudioBus.MutePreferenceKey, 0);
            bool initiallyMuted = RpgAudioBus.IsMuted;
            try
            {
                var bell = source.AddComponent<AudioSource>();
                bell.outputAudioMixerGroup = sfx;
                var route = typeof(RpgAudioBus).GetMethod("RouteWithMixer",
                    BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(route, Is.Not.Null);
                LogAssert.Expect(UnityEngine.LogType.Error,
                    "M6 EchoWell AudioMixer asset is missing; using direct AudioSource mute fallback.");
                Assert.That(route.Invoke(null, new object[] { bell, null }), Is.EqualTo(false));
                Assert.That(bell.outputAudioMixerGroup, Is.Null,
                    "Fallback must detach the old mixer before using source-level mute.");
                Assert.That(bell.mute, Is.EqualTo(RpgAudioBus.IsMuted),
                    "The existing player mute preference must remain authoritative.");
                Assert.That(RpgAudioBus.SetMuted(null, !initiallyMuted), Is.True,
                    "Missing mixer must not prevent muting a live direct-fallback bell.");
                Assert.That(RpgAudioBus.IsMuted, Is.EqualTo(!initiallyMuted));
                Assert.That(bell.mute, Is.EqualTo(!initiallyMuted),
                    "The audible fallback source must follow the new mute setting.");
            }
            finally
            {
                // Restore both source state and persisted preference, including
                // the distinction between absent and explicitly unmuted.
                RpgAudioBus.SetMuted(null, initiallyMuted);
                if (hadMutePreference)
                    PlayerPrefs.SetInt(RpgAudioBus.MutePreferenceKey, originalMutePreference);
                else
                    PlayerPrefs.DeleteKey(RpgAudioBus.MutePreferenceKey);
                PlayerPrefs.Save();
                Object.DestroyImmediate(source);
            }
        }
    }
}
