using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Procedural ambience loops for the stage worlds: no audio files, no
    /// licensing, deterministic per seed. Each loop is a mono 22.05 kHz
    /// clip whose tail is crossfaded into its head so it repeats without a
    /// click. Clips are owned by the caller and must be destroyed with it.
    /// </summary>
    public static class RpgAmbience
    {
        public const int SampleRate = 22050;

        /// <summary>The three finite signal strikes at Huilan Pass, not a looping ambience.</summary>
        public static AudioClip HuilanSignalBells()
        {
            const float length = 2.48f;
            const float strikeLength = 0.54f;
            var clip = AudioClip.Create("Huilan Pass three signal bells",
                Mathf.RoundToInt(length * SampleRate), 1, SampleRate, false);
            var samples = new float[clip.samples];
            for (int strike = 0; strike < 3; strike++)
            {
                int onset = Mathf.RoundToInt((0.06f + strike * 0.78f) * SampleRate);
                int count = Mathf.RoundToInt(strikeLength * SampleRate);
                for (int i = 0; i < count; i++)
                {
                    float time = (float)i / SampleRate;
                    float edge = Mathf.Min(1f, time * 180f) *
                        Mathf.Min(1f, (strikeLength - time) * 30f);
                    float ring = 0.56f * Mathf.Sin(2f * Mathf.PI * 215f * time) +
                        0.26f * Mathf.Sin(2f * Mathf.PI * 433f * time) +
                        0.10f * Mathf.Sin(2f * Mathf.PI * 709f * time);
                    samples[onset + i] = ring * edge * Mathf.Exp(-5f * time);
                }
            }
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>A wide river at night: a low current, slow swells, a little wind.</summary>
        public static AudioClip RiverNight(int seed, float seconds = 12f) =>
            Build("Whitewater river at night", seconds, seed, (rng, n) =>
            {
                var data = new float[n];
                float brown = 0f, wind = 0f, hiss = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    brown = Mathf.Clamp(brown * 0.995f + white * 0.06f, -1f, 1f);
                    hiss = hiss * 0.6f + white * 0.4f;
                    wind = wind * 0.9985f + white * 0.0015f * 20f;
                    // Current swells: two slow, incommensurate cycles that fit the loop.
                    float swell = 0.65f + 0.2f * Mathf.Sin(2f * Mathf.PI * t * 3f / seconds) +
                                  0.15f * Mathf.Sin(2f * Mathf.PI * t * 7f / seconds + 1.3f);
                    float gust = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t * 2f / seconds + 0.4f);
                    data[i] = 0.55f * brown * swell + 0.06f * hiss * swell + 0.18f * wind * gust;
                }
                return data;
            });

        /// <summary>A brazier: soft roar with sparse cracks and pops.</summary>
        public static AudioClip FireCrackle(int seed, float seconds = 6f) =>
            Build("Brazier crackle", seconds, seed, (rng, n) =>
            {
                var data = new float[n];
                float roar = 0f;
                for (int i = 0; i < n; i++)
                {
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    roar = roar * 0.98f + white * 0.02f;
                    data[i] = 0.5f * roar;
                }
                int pops = Mathf.RoundToInt(seconds * 7f);
                for (int p = 0; p < pops; p++)
                {
                    int start = rng.Next(0, n);
                    float amp = 0.15f + 0.5f * (float)rng.NextDouble();
                    int length = rng.Next(40, 260);
                    float decay = 4f / length;
                    for (int k = 0; k < length && start + k < n; k++)
                    {
                        float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                        data[start + k] += amp * white * Mathf.Exp(-k * decay);
                    }
                }
                return data;
            });

        /// <summary>A sunny harbor: waves washing the quay and a light sea breeze.</summary>
        public static AudioClip HarborDay(int seed, float seconds = 12f) =>
            Build("Linchao harbor by day", seconds, seed, (rng, n) =>
            {
                var data = new float[n];
                float brown = 0f, breeze = 0f, foam = 0f;
                int waves = 4;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    brown = Mathf.Clamp(brown * 0.996f + white * 0.05f, -1f, 1f);
                    breeze = breeze * 0.9992f + white * 0.0008f * 25f;
                    foam = foam * 0.7f + white * 0.3f;
                    // Waves arrive on the quay a few times per loop: swell, then wash.
                    float phase = Mathf.Repeat(t * waves / seconds, 1f);
                    float wash = phase < 0.35f ? Mathf.Sin(phase / 0.35f * Mathf.PI * 0.5f)
                        : Mathf.Exp(-(phase - 0.35f) * 5f);
                    data[i] = 0.4f * brown * (0.5f + 0.5f * wash) + 0.14f * foam * wash * wash +
                              0.12f * breeze;
                }
                return data;
            });

        /// <summary>
        /// The harbor after dark, the festival gone home: a low swell under
        /// the quay, soft water slapping the pilings now and then, a faint
        /// breeze and the odd creak of a moored hull.
        /// </summary>
        public static AudioClip HarborNight(int seed, float seconds = 12f) =>
            Build("Linchao harbor at night", seconds, seed, (rng, n) =>
            {
                var data = new float[n];
                float brown = 0f, breeze = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    brown = Mathf.Clamp(brown * 0.997f + white * 0.035f, -1f, 1f);
                    breeze = breeze * 0.9995f + white * 0.0005f * 18f;
                    float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t * 2f / seconds + 0.7f);
                    data[i] = 0.42f * brown * swell + 0.06f * breeze;
                }
                // Water slapping the pilings: short, soft, band-limited bursts.
                int slaps = Mathf.Max(1, Mathf.RoundToInt(seconds * 1.1f));
                for (int s = 0; s < slaps; s++)
                {
                    int start = rng.Next(0, n);
                    float amp = 0.12f + 0.18f * (float)rng.NextDouble();
                    int length = SampleRate / 12 + rng.Next(0, SampleRate / 10);
                    float low = 0f, lower = 0f;
                    for (int k = 0; k < length && start + k < n; k++)
                    {
                        float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                        low = low * 0.82f + white * 0.18f;
                        lower = lower * 0.96f + white * 0.04f;
                        float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k / (length * 0.15f)) * 0.5f) *
                                    Mathf.Exp(-4f * k / length);
                        data[start + k] += amp * (low - lower) * 3f * env;
                    }
                }
                // A moored hull creaks once or twice a loop: a low, wavering tone.
                int creaks = Mathf.Max(1, Mathf.RoundToInt(seconds / 6f));
                for (int c = 0; c < creaks; c++)
                {
                    int start = rng.Next(0, Mathf.Max(1, n - SampleRate / 2));
                    float pitch = 95f + 60f * (float)rng.NextDouble();
                    int length = SampleRate * 2 / 5;
                    float phase = 0f;
                    for (int k = 0; k < length && start + k < n; k++)
                    {
                        float u = (float)k / length;
                        phase += 2f * Mathf.PI * pitch * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * 7f * u)) /
                                 SampleRate;
                        float env = Mathf.Sin(Mathf.PI * u);
                        // A rough, reedy wave: a sine with its odd harmonic.
                        float tone = Mathf.Sin(phase) + 0.35f * Mathf.Sin(3f * phase);
                        data[start + k] += 0.05f * env * env * tone;
                    }
                }
                return data;
            });

        /// <summary>
        /// Tidal flats at dusk: distant low surf rolling in a few times per
        /// loop, a steady onshore wind with slow gusts, no quay wash.
        /// </summary>
        public static AudioClip ShoreDusk(int seed, float seconds = 14f) =>
            Build("Tidal flats at dusk", seconds, seed, (rng, n) =>
            {
                var data = new float[n];
                float brown = 0f, wind = 0f, hiss = 0f;
                int rollers = 3;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    brown = Mathf.Clamp(brown * 0.997f + white * 0.04f, -1f, 1f);
                    hiss = hiss * 0.75f + white * 0.25f;
                    wind = wind * 0.9988f + white * 0.0012f * 22f;
                    // Far rollers: a slow rise and a long fall, far out on the flats.
                    float phase = Mathf.Repeat(t * rollers / seconds, 1f);
                    float roll = phase < 0.45f ? Mathf.Sin(phase / 0.45f * Mathf.PI * 0.5f)
                        : Mathf.Exp(-(phase - 0.45f) * 3.5f);
                    float gust = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t * 2f / seconds + 0.9f);
                    data[i] = 0.5f * brown * (0.45f + 0.55f * roll) + 0.05f * hiss * roll +
                              0.2f * wind * gust;
                }
                return data;
            });

        private static AudioClip Build(string name, float seconds, int seed, Func<System.Random, int, float[]> synth)
        {
            int n = Mathf.Max(SampleRate / 2, Mathf.RoundToInt(seconds * SampleRate));
            int fade = SampleRate / 4;
            float[] raw = synth(new System.Random(seed), n + fade);
            float[] data = Loop(raw, n, fade);
            Normalize(data, 0.7f);
            AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Fold `fade` extra samples into the head: sample 0 continues from
        /// sample n-1 exactly as raw[n] continued raw[n-1], so the loop has
        /// no seam.
        /// </summary>
        internal static float[] Loop(float[] raw, int n, int fade)
        {
            var data = new float[n];
            Array.Copy(raw, data, n);
            fade = Mathf.Clamp(fade, 0, Mathf.Min(n, raw.Length - n));
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                data[i] = raw[i] * w + raw[n + i] * (1f - w);
            }
            return data;
        }

        internal static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            foreach (float v in data)
                max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 1e-5f)
                return;
            float k = peak / max;
            for (int i = 0; i < data.Length; i++)
                data[i] *= k;
        }

        /// <summary>A looping 2D ambience source on the M6 mixer's Ambient group (mute aware).</summary>
        public static AudioSource Play(GameObject host, AudioClip clip, float volume)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            // Ambience belongs on the Ambient group, not SFX. An edit-mode
            // source never plays, so it is routed only in play mode.
            if (Application.isPlaying)
            {
                SoundwellAudioBus.RouteAmbient(source);
                source.Play();
            }
            return source;
        }
    }
}
