using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The fogbound sea behind RC-04's listening and reef panels: a dark
    /// full-screen backing first under the panel's own canvas (the town the
    /// boat left is no longer shown) and the boat on the fog-sea strip above
    /// the panel, placed the way the voyage cards place it. Lives inside the
    /// panel's canvas, so it goes when the panel goes. Presentation only.
    /// </summary>
    public sealed class RC04ReefFogBackdrop : IDisposable
    {
        public Image Backing { get; private set; }
        public FogSeaStage Sea { get; }
        public bool IsDisposed => Backing == null || Sea == null || Sea.Root == null;

        public RC04ReefFogBackdrop(Canvas canvas, float fogDensity)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            Backing = RpgUiTheme.CreatePanel(canvas.transform, "RC04 reef fog backing",
                Vector2.zero, FogSeaCardBackdrop.BackingColor);
            Backing.raycastTarget = false;
            RectTransform rect = Backing.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.SetAsFirstSibling();
            Sea = new FogSeaStage(rect, RpgPixelArtManifest.LoadDefault());
            Sea.ShowAmbient(fogDensity);
        }

        /// <summary>Places the boat above a bottom panel (null: a panel of the voyage cards' height).</summary>
        public void Layout(float aspect, RectTransform panel)
        {
            if (IsDisposed || float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            float panelTop = panel != null
                ? panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f * panel.localScale.y
                : 300f;
            M07ExtractionNightView.ComputeVoyageSeaFrame(aspect, panelTop, out Vector2 center, out float scale);
            RectTransform root = Sea.Root;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.localScale = new Vector3(scale, scale, 1f);
            root.anchoredPosition = center;
        }

        public void Dispose()
        {
            Image closing = Backing;
            Backing = null;
            if (closing != null)
                RpgUiTheme.SafeDestroyCanvas(closing.gameObject);
        }
    }
}
