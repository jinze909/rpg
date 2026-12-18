using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Luting's river at night behind ST-02's cards and scene panel: a dark
    /// full-screen backing first under the panel's own canvas, a sky and the
    /// far bank with its lantern racks, and lanterns drifting on the water
    /// between the bank and the top of the panel. Lives inside the panel's
    /// canvas, so it goes when the panel goes. Presentation only
    /// (PLACEHOLDER: Luting has no painted town yet).
    /// </summary>
    public sealed class ST02LutingRiverBackdrop : IDisposable
    {
        public static readonly Color WaterColor = new Color(0.04f, 0.08f, 0.11f, 1f);
        public static readonly Color SkyColor = new Color(0.06f, 0.06f, 0.12f, 1f);
        public static readonly Color BankColor = new Color(0.02f, 0.03f, 0.04f, 1f);
        public static readonly Color RackLanternColor = new Color(1f, 0.78f, 0.46f, 0.92f);
        /// <summary>Where the far bank meets the water, as a share of the screen height.</summary>
        public const float BankLine = 0.62f;
        public const int RackLanternCount = 11;

        private RpgRiverLanternGlowDriftDirector lanterns;

        public Image Backing { get; private set; }
        public RectTransform Water { get; private set; }
        public RpgRiverLanternGlowDriftDirector Lanterns => lanterns;
        public bool IsDisposed => Backing == null || Water == null;

        public ST02LutingRiverBackdrop(Canvas canvas)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            Backing = RpgUiTheme.CreatePanel(canvas.transform, "ST02 Luting river backing",
                Vector2.zero, WaterColor);
            Backing.raycastTarget = false;
            RectTransform rect = Backing.rectTransform;
            Stretch(rect, Vector2.zero, Vector2.one);
            rect.SetAsFirstSibling();

            Image sky = RpgUiTheme.CreatePanel(rect, "ST02 Luting sky", Vector2.zero, SkyColor);
            sky.raycastTarget = false;
            Stretch(sky.rectTransform, new Vector2(0f, BankLine + 0.06f), Vector2.one);
            Image bank = RpgUiTheme.CreatePanel(rect, "ST02 Luting far bank", Vector2.zero, BankColor);
            bank.raycastTarget = false;
            Stretch(bank.rectTransform, new Vector2(0f, BankLine), new Vector2(1f, BankLine + 0.06f));
            // The bamboo racks along the far bank, a lantern on each.
            for (int i = 0; i < RackLanternCount; i++)
            {
                Image lamp = RpgUiTheme.CreatePanel(bank.rectTransform, "ST02 Luting rack lantern " + i,
                    new Vector2(6f, 8f), RackLanternColor);
                lamp.raycastTarget = false;
                RectTransform lampRect = lamp.rectTransform;
                float x = (i + 0.5f) / RackLanternCount;
                lampRect.anchorMin = lampRect.anchorMax = new Vector2(x, 1f);
                lampRect.pivot = new Vector2(0.5f, 0f);
                lampRect.anchoredPosition = new Vector2(0f, 2f);
            }

            var water = new GameObject("ST02 Luting water", typeof(RectTransform));
            water.transform.SetParent(rect, false);
            Water = (RectTransform)water.transform;
            Stretch(Water, Vector2.zero, new Vector2(1f, BankLine));
            // Nested under the panel's canvas, the lanterns draw with it,
            // behind the panel (the backing is its first child).
            lanterns = new RpgRiverLanternGlowDriftDirector(Water);
            lanterns.StartDrift(RpgRiverLanternPreset.LinchaoHarborFerry, 1f);
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>The water runs from the top of a bottom panel up to the far bank.</summary>
        public void Layout(RectTransform panel)
        {
            if (IsDisposed) return;
            RectTransform canvasRect = Backing.rectTransform;
            float height = canvasRect.rect.height;
            if (height <= 1f) return;
            float panelTop = panel != null
                ? panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f * panel.localScale.y
                : 0f;
            float bottom = Mathf.Clamp01(panelTop / height);
            // Keep a strip of water even where a tall portrait panel reaches the bank.
            bottom = Mathf.Min(bottom, BankLine - 0.08f);
            Stretch(Water, new Vector2(0f, bottom), new Vector2(1f, BankLine));
            lanterns?.Step(0f);
        }

        public void Tick(float deltaTime)
        {
            if (IsDisposed) return;
            lanterns?.Step(deltaTime);
        }

        public void Dispose()
        {
            lanterns?.Dispose();
            lanterns = null;
            Image closing = Backing;
            Backing = null;
            Water = null;
            if (closing != null)
                RpgUiTheme.SafeDestroyCanvas(closing.gameObject);
        }
    }
}
