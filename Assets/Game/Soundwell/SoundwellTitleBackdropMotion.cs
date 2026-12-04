using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Animates the title backdrop on unscaled time: stars twinkle, the
    /// moonlight glints, swells and fog drift west, the boat rides the
    /// swell and its lantern breathes. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundwellTitleBackdropMotion : MonoBehaviour
    {
        private Image[] stars;
        private float[] starAlpha;
        private Image[] glints;
        private RectTransform[] swells;
        private float[] swellX;
        private Image[] fog;
        private float[] fogX;
        private Image boat, lantern;
        private RawImage lanternGlow;
        private Vector2 boatAt, lanternAt, glowAt;

        internal void Bind(Image[] starDots, Image[] moonGlints, RectTransform[] swellLines, Image[] fogBanks,
            Image boatImage, Image lanternImage, RawImage glow)
        {
            stars = starDots;
            glints = moonGlints;
            swells = swellLines;
            fog = fogBanks;
            boat = boatImage;
            lantern = lanternImage;
            lanternGlow = glow;
            starAlpha = new float[stars.Length];
            for (int i = 0; i < stars.Length; i++)
                starAlpha[i] = stars[i] != null ? stars[i].color.a : 0f;
            swellX = new float[swells.Length];
            for (int i = 0; i < swells.Length; i++)
                swellX[i] = SoundwellTitleBackdrop.Hash(i * 23 + 7);
            fogX = new float[fog.Length];
            for (int i = 0; i < fog.Length; i++)
                fogX[i] = i / (float)fog.Length;
            boatAt = boat != null ? boat.rectTransform.anchoredPosition : Vector2.zero;
            lanternAt = lantern != null ? lantern.rectTransform.anchoredPosition : Vector2.zero;
            glowAt = lanternGlow != null ? lanternGlow.rectTransform.anchoredPosition : Vector2.zero;
            Apply(0f);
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
            for (int i = 0; i < glints.Length; i++)
            {
                if (glints[i] == null)
                    continue;
                float s = 0.6f + 0.4f * Mathf.Sin(t * 1.7f + i * 1.9f);
                glints[i].canvasRenderer.SetAlpha(s);
                RectTransform r = glints[i].rectTransform;
                r.anchoredPosition = new Vector2(Mathf.Round(3f * Mathf.Sin(t * 0.8f + i)), 0f);
            }
            // Drift in anchor space so the motion fills any screen width.
            for (int i = 0; i < swells.Length; i++)
            {
                if (swells[i] == null)
                    continue;
                float x = Mathf.Repeat(swellX[i] - t * (0.010f + 0.004f * (i % 3)), 1.2f) - 0.1f;
                Vector2 a = swells[i].anchorMin;
                swells[i].anchorMin = swells[i].anchorMax = new Vector2(x, a.y);
            }
            for (int i = 0; i < fog.Length; i++)
            {
                if (fog[i] == null)
                    continue;
                float x = Mathf.Repeat(fogX[i] - t * (0.004f + 0.0015f * (i % 3)), 1.4f) - 0.2f;
                Vector2 a = fog[i].rectTransform.anchorMin;
                fog[i].rectTransform.anchorMin = fog[i].rectTransform.anchorMax = new Vector2(x, a.y);
            }
            float bob = Mathf.Round(3f * Mathf.Sin(t * 1.1f));
            if (boat != null)
                boat.rectTransform.anchoredPosition = boatAt + new Vector2(0f, bob);
            if (lantern != null)
                lantern.rectTransform.anchoredPosition = lanternAt + new Vector2(0f, bob);
            if (lanternGlow != null)
            {
                lanternGlow.rectTransform.anchoredPosition = glowAt + new Vector2(0f, bob);
                lanternGlow.canvasRenderer.SetAlpha(0.8f + 0.2f * Mathf.Sin(t * 2.3f));
            }
        }
    }
}
