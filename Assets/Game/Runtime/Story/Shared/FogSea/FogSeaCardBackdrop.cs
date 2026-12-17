using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The sea behind a story card that is read on board: a dark full-screen
    /// backing under the card's own canvas (so the town the boat left is no
    /// longer shown) and the ship on the fog-sea card above the panel, sized
    /// and placed the way the M07 voyage home places it. Lives inside the
    /// card's canvas, so it goes when the card goes.
    /// </summary>
    public sealed class FogSeaCardBackdrop
    {
        public static readonly Color BackingColor = new Color(0.03f, 0.06f, 0.08f, 1f);

        private readonly RpgStoryChoiceCardView card;

        public Image Backing { get; }
        public FogSeaStage Sea { get; }

        public FogSeaCardBackdrop(RpgStoryChoiceCardView card, float fogDensity)
        {
            this.card = card ?? throw new System.ArgumentNullException(nameof(card));
            Canvas canvas = card.Canvas;
            if (canvas == null)
                throw new System.InvalidOperationException("The card has no canvas.");
            Backing = RpgUiTheme.CreatePanel(canvas.transform, "Story card sea backdrop",
                Vector2.zero, BackingColor);
            Backing.raycastTarget = false;
            RectTransform rect = Backing.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.SetAsFirstSibling();
            Sea = new FogSeaStage(rect, RpgPixelArtManifest.LoadDefault());
            Sea.ShowAmbient(fogDensity);
            card.LaidOut += Layout;
            Layout(card.LayoutAspect > 0f ? card.LayoutAspect
                : (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        private void Layout(float aspect)
        {
            if (Sea.Root == null || card.Panel == null)
                return;
            M07ExtractionNightView.ComputeVoyageSeaFrame(aspect, card.PanelTop,
                out Vector2 center, out float scale);
            RectTransform root = Sea.Root;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.localScale = new Vector3(scale, scale, 1f);
            root.anchoredPosition = center;
        }
    }
}
