using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Animates the title backdrop on unscaled time: stars twinkle with pixel
    /// sparkles, the moon halo and Linchao's bell-tower beacon breathe, harbor
    /// and lantern water reflections shimmer, swells and fog drift west, warm
    /// embers rise through the night air, and Han Qiao's boat rides the swell.
    /// Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundwellTitleBackdropMotion : MonoBehaviour
    {
        private Image[] stars;
        private RawImage[] starSparkles;
        private RawImage moonHalo;
        private RawImage towerBeaconGlow;
        private RawImage townHearthGlow;
        private Image[] townReflections;
        private Vector2[] townReflectAt;
        private Image[] glints;
        private RectTransform[] swells;
        private float[] swellX;
        private Image[] fog;
        private float[] fogX;
        private Image[] embers;
        private Vector2[] emberBaseAnchor;
        private Image boat, lantern;
        private RawImage lanternGlow, lanternCore;
        private Image[] lanternReflections;
        private Vector2 boatAt, lanternAt, glowAt, coreAt;
        private Vector2[] lanternReflectAt;

        internal void Bind(
            Image[] starDots,
            RawImage[] sparkles,
            RawImage halo,
            RawImage towerGlow,
            RawImage hearthGlow,
            Image[] harborReflections,
            Image[] moonGlints,
            RectTransform[] swellLines,
            Image[] fogBanks,
            Image[] harborEmbers,
            Image boatImage,
            Image lanternImage,
            RawImage glow,
            RawImage core,
            Image[] boatLanternReflections)
        {
            stars = starDots;
            starSparkles = sparkles;
            moonHalo = halo;
            towerBeaconGlow = towerGlow;
            townHearthGlow = hearthGlow;
            townReflections = harborReflections;
            glints = moonGlints;
            swells = swellLines;
            fog = fogBanks;
            embers = harborEmbers;
            boat = boatImage;
            lantern = lanternImage;
            lanternGlow = glow;
            lanternCore = core;
            lanternReflections = boatLanternReflections;

            townReflectAt = new Vector2[townReflections != null ? townReflections.Length : 0];
            for (int i = 0; i < townReflectAt.Length; i++)
                townReflectAt[i] = townReflections[i] != null ? townReflections[i].rectTransform.anchoredPosition : Vector2.zero;

            swellX = new float[swells != null ? swells.Length : 0];
            for (int i = 0; i < swellX.Length; i++)
                swellX[i] = SoundwellTitleBackdrop.Hash(i * 23 + 7);

            fogX = new float[fog != null ? fog.Length : 0];
            for (int i = 0; i < fogX.Length; i++)
                fogX[i] = i / (float)fog.Length;

            emberBaseAnchor = new Vector2[embers != null ? embers.Length : 0];
            for (int i = 0; i < emberBaseAnchor.Length; i++)
                emberBaseAnchor[i] = embers[i] != null ? embers[i].rectTransform.anchorMin : Vector2.zero;

            boatAt = boat != null ? boat.rectTransform.anchoredPosition : Vector2.zero;
            lanternAt = lantern != null ? lantern.rectTransform.anchoredPosition : Vector2.zero;
            glowAt = lanternGlow != null ? lanternGlow.rectTransform.anchoredPosition : Vector2.zero;
            coreAt = lanternCore != null ? lanternCore.rectTransform.anchoredPosition : Vector2.zero;

            lanternReflectAt = new Vector2[lanternReflections != null ? lanternReflections.Length : 0];
            for (int i = 0; i < lanternReflectAt.Length; i++)
                lanternReflectAt[i] = lanternReflections[i] != null ? lanternReflections[i].rectTransform.anchoredPosition : Vector2.zero;

            Apply(0f);
        }

        /// <summary>
        /// Evaluates the backdrop animation deterministically at the given unscaled time.
        /// </summary>
        public void SampleAt(float unscaledTime)
        {
            Apply(unscaledTime);
        }

        private void Update()
        {
            Apply(Time.unscaledTime);
        }

        private void Apply(float t)
        {
            if (stars == null)
                return;

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null || i % 3 != 0)
                    continue;
                float tw = 0.55f + 0.45f * Mathf.Sin(t * (0.9f + 0.13f * (i % 7)) + i);
                stars[i].canvasRenderer.SetAlpha(Mathf.Clamp01(tw));
            }

            if (starSparkles != null)
            {
                for (int i = 0; i < starSparkles.Length; i++)
                {
                    if (starSparkles[i] == null)
                        continue;
                    float pulse = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * (1.25f + 0.21f * i) + i * 2.1f));
                    starSparkles[i].canvasRenderer.SetAlpha(Mathf.Clamp01(pulse));
                }
            }

            if (moonHalo != null)
                moonHalo.canvasRenderer.SetAlpha(0.84f + 0.16f * Mathf.Sin(t * 0.55f));

            if (towerBeaconGlow != null)
                towerBeaconGlow.canvasRenderer.SetAlpha(0.76f + 0.24f * Mathf.Sin(t * 1.45f + 0.6f));

            if (townHearthGlow != null)
                townHearthGlow.canvasRenderer.SetAlpha(0.85f + 0.15f * Mathf.Sin(t * 0.85f + 1.4f));

            if (townReflections != null)
            {
                for (int i = 0; i < townReflections.Length; i++)
                {
                    if (townReflections[i] == null)
                        continue;
                    float shimmer = 0.55f + 0.45f * Mathf.Sin(t * (1.9f + 0.25f * i) + i * 1.7f);
                    townReflections[i].canvasRenderer.SetAlpha(Mathf.Clamp01(shimmer));
                    float sway = Mathf.Round(2f * Mathf.Sin(t * (1.1f + 0.18f * i) + i));
                    townReflections[i].rectTransform.anchoredPosition = townReflectAt[i] + new Vector2(sway, 0f);
                }
            }

            if (glints != null)
            {
                for (int i = 0; i < glints.Length; i++)
                {
                    if (glints[i] == null)
                        continue;
                    float s = 0.6f + 0.4f * Mathf.Sin(t * 1.7f + i * 1.9f);
                    glints[i].canvasRenderer.SetAlpha(s);
                    RectTransform r = glints[i].rectTransform;
                    r.anchoredPosition = new Vector2(Mathf.Round(3f * Mathf.Sin(t * 0.8f + i)), 0f);
                }
            }

            // Drift in anchor space so the motion fills any screen width.
            if (swells != null)
            {
                for (int i = 0; i < swells.Length; i++)
                {
                    if (swells[i] == null)
                        continue;
                    float x = Mathf.Repeat(swellX[i] - t * (0.010f + 0.004f * (i % 3)), 1.2f) - 0.1f;
                    Vector2 a = swells[i].anchorMin;
                    swells[i].anchorMin = swells[i].anchorMax = new Vector2(x, a.y);
                }
            }

            if (fog != null)
            {
                for (int i = 0; i < fog.Length; i++)
                {
                    if (fog[i] == null)
                        continue;
                    float x = Mathf.Repeat(fogX[i] - t * (0.004f + 0.0015f * (i % 3)), 1.4f) - 0.2f;
                    Vector2 a = fog[i].rectTransform.anchorMin;
                    fog[i].rectTransform.anchorMin = fog[i].rectTransform.anchorMax = new Vector2(x, a.y);
                }
            }

            if (embers != null)
            {
                for (int i = 0; i < embers.Length; i++)
                {
                    if (embers[i] == null)
                        continue;
                    float speed = 0.045f + 0.018f * (i % 4);
                    float phase = SoundwellTitleBackdrop.Hash(i * 37 + 5);
                    float cycle = Mathf.Repeat(phase + t * speed, 1f);
                    float y = emberBaseAnchor[i].y + cycle * 0.20f;
                    float x = emberBaseAnchor[i].x + 0.018f * Mathf.Sin(t * (0.85f + 0.17f * (i % 5)) + i * 1.6f);
                    embers[i].rectTransform.anchorMin = embers[i].rectTransform.anchorMax = new Vector2(x, y);
                    // Smooth fade in and out over the rise cycle so embers never pop.
                    float envelope = Mathf.Sin(cycle * Mathf.PI);
                    float flicker = 0.72f + 0.28f * Mathf.Sin(t * 3.1f + i * 2.3f);
                    embers[i].canvasRenderer.SetAlpha(Mathf.Clamp01(envelope * flicker));
                }
            }

            float bob = Mathf.Round(3f * Mathf.Sin(t * 1.1f));
            float lanternPulse = 0.80f + 0.20f * Mathf.Sin(t * 2.3f);
            if (boat != null)
                boat.rectTransform.anchoredPosition = boatAt + new Vector2(0f, bob);
            if (lantern != null)
                lantern.rectTransform.anchoredPosition = lanternAt + new Vector2(0f, bob);
            if (lanternGlow != null)
            {
                lanternGlow.rectTransform.anchoredPosition = glowAt + new Vector2(0f, bob);
                lanternGlow.canvasRenderer.SetAlpha(lanternPulse);
            }
            if (lanternCore != null)
            {
                lanternCore.rectTransform.anchoredPosition = coreAt + new Vector2(0f, bob);
                lanternCore.canvasRenderer.SetAlpha(0.86f + 0.14f * Mathf.Sin(t * 3.4f + 0.5f));
            }
            if (lanternReflections != null)
            {
                for (int i = 0; i < lanternReflections.Length; i++)
                {
                    if (lanternReflections[i] == null)
                        continue;
                    float sway = Mathf.Round((2f + i * 0.8f) * Mathf.Sin(t * (1.8f + 0.25f * i) + i * 1.3f));
                    lanternReflections[i].rectTransform.anchoredPosition =
                        lanternReflectAt[i] + new Vector2(sway, Mathf.Round(bob * 0.35f));
                    float shimmer = lanternPulse * (0.65f + 0.35f * Mathf.Sin(t * 2.4f + i * 1.6f));
                    lanternReflections[i].canvasRenderer.SetAlpha(Mathf.Clamp01(shimmer));
                }
            }
        }
    }
}
