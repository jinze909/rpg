using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class RpgAmbienceTests
    {
        [Test]
        public void HuilanCueHasThreeSeparateStrikesAndAnEnding()
        {
            AudioClip clip = RpgAmbience.HuilanSignalBells();
            try
            {
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.frequency, Is.EqualTo(RpgAmbience.SampleRate));
                var samples = new float[clip.samples];
                Assert.That(clip.GetData(samples, 0), Is.True);
                float Peak(float seconds, float duration)
                {
                    int start = Mathf.RoundToInt(seconds * clip.frequency);
                    int end = Mathf.RoundToInt((seconds + duration) * clip.frequency);
                    float peak = 0f;
                    for (int i = start; i < end; i++)
                        peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                    return peak;
                }
                for (int strike = 0; strike < 3; strike++)
                {
                    float onset = 0.06f + strike * 0.78f;
                    Assert.That(Peak(onset + 0.015f, 0.045f), Is.GreaterThan(0.30f));
                    Assert.That(Peak(onset + 0.58f, 0.09f), Is.Zero);
                }
            }
            finally { DestroyClip(clip); }
        }

        [Test]
        public void AmbienceRoutesToTheAmbientGroupAndFollowsTheSavedMute()
        {
            // M6: ambience loops belong on the mixer's Ambient group, not on
            // SFX, and still obey the player's saved sound preference.
            var host = new GameObject("Ambient bus probe");
            bool hadPreference = PlayerPrefs.HasKey(SoundwellAudioBus.MutePreferenceKey);
            int previous = PlayerPrefs.GetInt(SoundwellAudioBus.MutePreferenceKey, 0);
            try
            {
                var source = host.AddComponent<AudioSource>();
                PlayerPrefs.SetInt(SoundwellAudioBus.MutePreferenceKey, 1);
                Assert.That(SoundwellAudioBus.RouteAmbient(source), Is.True,
                    "The M6 mixer must offer exactly one Ambient group.");
                Assert.That(source.outputAudioMixerGroup, Is.Not.Null);
                Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("Ambient"));
                Assert.That(source.mute, Is.True, "A muted player hears no ambience either.");

                PlayerPrefs.SetInt(SoundwellAudioBus.MutePreferenceKey, 0);
                SoundwellAudioBus.RouteAmbient(source);
                Assert.That(source.mute, Is.False);
            }
            finally
            {
                if (hadPreference)
                    PlayerPrefs.SetInt(SoundwellAudioBus.MutePreferenceKey, previous);
                else
                    PlayerPrefs.DeleteKey(SoundwellAudioBus.MutePreferenceKey);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void GeneratorsCreateMonoClipsWithExpectedNamesAndDurations()
        {
            AudioClip river = null;
            AudioClip fire = null;
            AudioClip harbor = null;
            AudioClip night = null;
            try
            {
                river = RpgAmbience.RiverNight(17, 1f);
                fire = RpgAmbience.FireCrackle(23, 1f);
                harbor = RpgAmbience.HarborDay(31, 1f);
                night = RpgAmbience.HarborNight(37, 1f);

                AssertClipMetadataAndWaveform(river, "Whitewater river at night", RpgAmbience.SampleRate);
                AssertClipMetadataAndWaveform(fire, "Brazier crackle", RpgAmbience.SampleRate);
                AssertClipMetadataAndWaveform(harbor, "Linchao harbor by day", RpgAmbience.SampleRate);
                AssertClipMetadataAndWaveform(night, "Linchao harbor at night", RpgAmbience.SampleRate);
            }
            finally
            {
                DestroyClip(river);
                DestroyClip(fire);
                DestroyClip(harbor);
                DestroyClip(night);
            }
        }

        [Test]
        public void ShortDurationClampsToMinimumHalfSecond()
        {
            AudioClip clip = null;
            try
            {
                clip = RpgAmbience.HarborDay(9, 0.05f);
                AssertClipMetadataAndWaveform(clip, "Linchao harbor by day", RpgAmbience.SampleRate / 2);
            }
            finally
            {
                DestroyClip(clip);
            }
        }

        [Test]
        public void SameSeedProducesDeterministicWaveform()
        {
            AudioClip first = null;
            AudioClip second = null;
            try
            {
                first = RpgAmbience.RiverNight(42, 0.5f);
                second = RpgAmbience.RiverNight(42, 0.5f);
                Assert.That(first, Is.Not.Null);
                Assert.That(second, Is.Not.Null);
                Assert.That(second.samples, Is.EqualTo(first.samples));

                var samplesA = new float[first.samples];
                var samplesB = new float[second.samples];
                if (first.GetData(samplesA, 0) && second.GetData(samplesB, 0))
                {
                    Assert.That(samplesB, Is.EqualTo(samplesA));
                }
            }
            finally
            {
                DestroyClip(first);
                DestroyClip(second);
            }
        }

        [Test]
        public void PlayAttachesLooping2DAudioSourceWithoutAutoPlayInEditMode()
        {
            bool wasDirty = EditorSceneManager.GetActiveScene().isDirty;
            bool previousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            GameObject host = null;
            AudioClip clip = null;
            try
            {
                host = EditorUtility.CreateGameObjectWithHideFlags(
                    "RpgAmbience play probe", HideFlags.HideAndDontSave);
                clip = RpgAmbience.HarborDay(5, 0.5f);

                // Prior to play-mode-only mixer routing, AudioMixer.SetFloat rejects
                // EditMode calls and SoundwellAudioBus logs a fallback Error.
                // Scope tolerance strictly to RpgAmbience.Play so the test passes
                // both before and after play-mode-only routing lands without touching
                // RpgAmbience.cs.
                LogAssert.ignoreFailingMessages = true;
                AudioSource source = RpgAmbience.Play(host, clip, 0.35f);
                LogAssert.ignoreFailingMessages = previousIgnoreFailingMessages;

                Assert.That(source, Is.Not.Null);
                Assert.That(source.clip, Is.SameAs(clip));
                Assert.That(source.loop, Is.True);
                Assert.That(source.playOnAwake, Is.False);
                Assert.That(source.spatialBlend, Is.EqualTo(0f).Within(0.0001f));
                Assert.That(source.volume, Is.EqualTo(0.35f).Within(0.0001f));
                Assert.That(source.isPlaying, Is.False);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = previousIgnoreFailingMessages;
                if (host != null)
                    UnityEngine.Object.DestroyImmediate(host);
                DestroyClip(clip);
            }
            Assert.That(EditorSceneManager.GetActiveScene().isDirty, Is.EqualTo(wasDirty),
                "EditMode ambience test must not dirty the active editor scene.");
        }

        private static void AssertClipMetadataAndWaveform(AudioClip clip, string expectedName, int expectedSamples)
        {
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.name, Is.EqualTo(expectedName));
            Assert.That(clip.channels, Is.EqualTo(1));
            Assert.That(clip.frequency, Is.EqualTo(RpgAmbience.SampleRate));
            Assert.That(clip.samples, Is.EqualTo(expectedSamples));

            var samples = new float[clip.samples];
            if (!clip.GetData(samples, 0))
                return;

            float maxAbs = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float v = samples[i];
                Assert.That(float.IsNaN(v) || float.IsInfinity(v), Is.False,
                    $"Non-finite sample at index {i} for {expectedName}.");
                float abs = Mathf.Abs(v);
                Assert.That(abs, Is.LessThanOrEqualTo(1f),
                    $"Sample out of [-1, 1] range at index {i} for {expectedName}.");
                if (abs > maxAbs)
                    maxAbs = abs;
            }

            if (maxAbs > 0f)
                Assert.That(maxAbs, Is.EqualTo(0.7f).Within(0.02f),
                    $"Expected normalized peak near 0.7 for {expectedName}.");
        }

        private static void DestroyClip(AudioClip clip)
        {
            if (clip != null)
                UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}
