using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Zhongling at night behind ST-03's cards and scene panel: a dark
    /// full-screen backing first under the panel's own canvas, the hill
    /// with the care home's lit windows high up, and the town's roofline
    /// along the foot of the hill with the bathhouse door lit. Lives inside
    /// the panel's canvas, so it goes when the panel goes. Presentation only
    /// (PLACEHOLDER: Zhongling has no painted town yet).
    /// </summary>
    public sealed class ST03ZhonglingNightBackdrop : IDisposable
    {
        public static readonly Color GroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);
        public static readonly Color SkyColor = new Color(0.07f, 0.07f, 0.12f, 1f);
        public static readonly Color HillColor = new Color(0.035f, 0.04f, 0.055f, 1f);
        public static readonly Color RoofColor = new Color(0.02f, 0.025f, 0.035f, 1f);
        public static readonly Color WindowColor = new Color(1f, 0.74f, 0.42f, 0.9f);
        /// <summary>Where the town's roofline stands, as a share of the screen height.</summary>
        public const float RoofLine = 0.62f;
        public const int TownWindowCount = 9;
        public const int CareHomeWindowCount = 4;

        public Image Backing { get; private set; }
        public Image BathhouseDoor { get; private set; }
        public bool IsDisposed => Backing == null;

        public ST03ZhonglingNightBackdrop(Canvas canvas)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            Backing = RpgUiTheme.CreatePanel(canvas.transform, "ST03 Zhongling backing",
                Vector2.zero, GroundColor);
            Backing.raycastTarget = false;
            RectTransform rect = Backing.rectTransform;
            Stretch(rect, Vector2.zero, Vector2.one);
            rect.SetAsFirstSibling();

            Image sky = Panel(rect, "ST03 Zhongling sky", SkyColor);
            Stretch(sky.rectTransform, new Vector2(0f, RoofLine), Vector2.one);
            // The hill rises behind the town to the right; the care home sits near its top.
            Image hill = Panel(rect, "ST03 Zhongling hill", HillColor);
            Stretch(hill.rectTransform, new Vector2(0.42f, RoofLine), new Vector2(1f, RoofLine + 0.22f));
            Image shoulder = Panel(rect, "ST03 Zhongling hill shoulder", HillColor);
            Stretch(shoulder.rectTransform, new Vector2(0.2f, RoofLine), new Vector2(0.6f, RoofLine + 0.12f));
            for (int i = 0; i < CareHomeWindowCount; i++)
            {
                Image window = Panel(hill.rectTransform, "ST03 Zhongling care home window " + i, WindowColor);
                Place(window.rectTransform, new Vector2(0.55f + i * 0.07f, 0.78f), new Vector2(5f, 5f));
            }

            Image roofs = Panel(rect, "ST03 Zhongling roofline", RoofColor);
            Stretch(roofs.rectTransform, new Vector2(0f, RoofLine - 0.02f), new Vector2(1f, RoofLine + 0.05f));
            for (int i = 0; i < TownWindowCount; i++)
            {
                Image window = Panel(roofs.rectTransform, "ST03 Zhongling window " + i, WindowColor);
                Place(window.rectTransform, new Vector2((i + 0.5f) / TownWindowCount, 0.45f), new Vector2(6f, 7f));
            }
            // The bathhouse: the one wide, lit doorway on the street.
            BathhouseDoor = Panel(roofs.rectTransform, "ST03 Zhongling bathhouse door", WindowColor);
            Place(BathhouseDoor.rectTransform, new Vector2(0.3f, 0.3f), new Vector2(14f, 12f));
        }

        private static Image Panel(RectTransform parent, string name, Color color)
        {
            Image image = RpgUiTheme.CreatePanel(parent, name, Vector2.zero, color);
            image.raycastTarget = false;
            return image;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }

        public void Dispose()
        {
            Image closing = Backing;
            Backing = null;
            BathhouseDoor = null;
            if (closing != null)
                RpgUiTheme.SafeDestroyCanvas(closing.gameObject);
        }
    }
}
