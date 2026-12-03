using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Moves the fog sea: fog banks and swells drift west past the ship, the
    /// wakes flicker, a faint sound pulses. Unscaled time, presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FogSeaMotion : MonoBehaviour
    {
        private FogSeaStage stage;
        private RectTransform[] swells;
        private Image bowWake;
        private Image sternWake;
        private RpgPixelArtManifest art;
        private float[] fogStartX;
        private float[] swellStartX;

        /// <summary>True while the faint-sound rings should pulse.</summary>
        public bool Faint { get; set; }

        internal void Bind(FogSeaStage owner, RectTransform[] swellLines, Image bow, Image stern,
            RpgPixelArtManifest manifest)
        {
            stage = owner;
            swells = swellLines;
            bowWake = bow;
            sternWake = stern;
            art = manifest;
            fogStartX = new float[owner.FogBanks.Length];
            for (int i = 0; i < fogStartX.Length; i++)
                fogStartX[i] = owner.FogBanks[i] != null ? owner.FogBanks[i].rectTransform.anchoredPosition.x : 0f;
            swellStartX = new float[swells.Length];
            for (int i = 0; i < swells.Length; i++)
                swellStartX[i] = swells[i] != null ? swells[i].anchoredPosition.x : 0f;
        }

        private void Update()
        {
            if (stage == null)
                return;
            float t = Time.unscaledTime;
            float width = FogSeaStage.Size.x + 200f;
            Image[] fogs = stage.FogBanks;
            for (int i = 0; i < fogs.Length; i++)
            {
                if (fogs[i] == null)
                    continue;
                RectTransform rect = fogs[i].rectTransform;
                float x = Wrap(fogStartX[i] - t * (10f + 3f * (i % 3)), width);
                rect.anchoredPosition = new Vector2(Mathf.Round(x), rect.anchoredPosition.y);
            }
            for (int i = 0; i < swells.Length; i++)
            {
                if (swells[i] == null)
                    continue;
                float x = Wrap(swellStartX[i] - t * 26f, width);
                swells[i].anchoredPosition = new Vector2(Mathf.Round(x), swells[i].anchoredPosition.y);
            }
            int frame = Mathf.FloorToInt(t * 4f);
            Sprite bow = RpgStoryArtResolver.ResolveM04WakeSprite(true, frame, art);
            if (bowWake != null && bowWake.gameObject.activeSelf && bow != null)
                bowWake.sprite = bow;
            Sprite stern = RpgStoryArtResolver.ResolveM04WakeSprite(false, frame, art);
            if (sternWake != null && sternWake.gameObject.activeSelf && stern != null)
                sternWake.sprite = stern;
            // The surf over a reef rises and falls with the swell.
            Image surf = stage.ReefSurf;
            if (surf != null && surf.gameObject.activeSelf)
                surf.canvasRenderer.SetAlpha(0.65f + 0.35f * Mathf.Sin(t * 2.2f));
            Image faint = stage.FaintSound;
            if (faint != null && Faint)
            {
                float pulse = Mathf.Repeat(t, 1.6f) / 1.6f;
                float scale = Mathf.Lerp(0.7f, 1.15f, pulse);
                faint.rectTransform.localScale = new Vector3(scale, scale, 1f);
                faint.canvasRenderer.SetAlpha(Mathf.Lerp(0.8f, 0.1f, pulse));
            }
        }

        // Keep x inside the stage width plus a margin, wrapping east.
        private static float Wrap(float x, float width) =>
            Mathf.Repeat(x + width * 0.5f, width) - width * 0.5f;
    }
}
