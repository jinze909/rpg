using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The small amber "NEW" / "新" tag on a command the S00 tutorial has
    /// just unlocked (Shield on T2, Steady on T4). It is a sibling of the
    /// button on the battle HUD, never its child, sits inside the button's
    /// right end so it covers no map, pops in once and then pulses until
    /// the turn ends. Pure presentation: whether it shows comes from the
    /// tutorial's turn and unlock turn.
    /// </summary>
    public sealed class S00CommandNewBadge
    {
        public const int FontSize = 12;
        public static readonly Vector2 Size = new Vector2(30f, 18f);
        private static readonly Color BackgroundLow = new Color(0.84f, 0.64f, 0.22f, 0.96f);
        private static readonly Color BackgroundHigh = new Color(0.98f, 0.84f, 0.38f, 1f);
        private static readonly Color BorderColor = new Color(1f, 0.92f, 0.56f, 0.95f);
        private static readonly Color TextColor = new Color(0.08f, 0.06f, 0.03f, 1f);

        private readonly RectTransform rect;
        private readonly Image background;
        private readonly Text label;
        private float shownAt = float.NegativeInfinity;

        public S00CommandNewBadge(Transform hudRoot, string objectName)
        {
            var go = new GameObject(objectName,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            go.transform.SetParent(hudRoot, false);
            rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = Size;
            background = go.GetComponent<Image>();
            background.color = BackgroundLow;
            background.raycastTarget = false;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = BorderColor;
            outline.effectDistance = new Vector2(1f, -1f);
            label = RpgUiLabels.AddLabel(rect, Caption(), FontSize, TextColor, Vector2.zero, Size);
            label.gameObject.name = objectName + " label";
            // At fractional scale a line can round up in height. Truncate would
            // draw an empty tag, so the caption may never be clipped.
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.font = RpgUiLocalization.PresentationFont(label.font);
            go.SetActive(false);
        }

        public GameObject Root => rect != null ? rect.gameObject : null;
        public Text Label => label;
        public bool IsShown => rect != null && rect.gameObject.activeSelf;

        public static string Caption() =>
            RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "新" : "NEW";

        public void RefreshLocalized(Font font)
        {
            if (label == null)
                return;
            label.text = Caption();
            if (font != null)
                label.font = font;
        }

        /// <summary>
        /// Shows the badge at the right end of <paramref name="button"/> (whose
        /// HUD position and scale are already laid out) or hides it.
        /// </summary>
        public void Sync(RectTransform button, bool visible, float now)
        {
            if (rect == null)
                return;
            if (!visible || button == null || !button.gameObject.activeInHierarchy)
            {
                if (rect.gameObject.activeSelf)
                    rect.gameObject.SetActive(false);
                shownAt = float.NegativeInfinity;
                rect.localScale = button != null ? button.localScale : Vector3.one;
                return;
            }
            if (!rect.gameObject.activeSelf)
            {
                rect.gameObject.SetActive(true);
                shownAt = now;
            }
            string caption = Caption();
            if (label.text != caption)
                label.text = caption;
            float scale = button.localScale.x;
            // Inside the button, 6 units from its right edge, vertically centred.
            rect.anchoredPosition = button.anchoredPosition +
                new Vector2((button.rect.width * 0.5f - 6f) * scale, 0f);
            float elapsed = Mathf.Max(0f, now - shownAt);
            float pop = WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(elapsed);
            rect.localScale = new Vector3(scale * pop, scale * pop, 1f);
            background.color = Color.Lerp(BackgroundLow, BackgroundHigh,
                WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgePulse(elapsed));
        }
    }
}
