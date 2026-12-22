using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shared UGUI label factory for title, HUD, story and trial views.
    /// Creates a centred, non-raycasting legacy <see cref="Text"/> in the
    /// game's bundled UI font. Owns no state and no save authority.
    /// </summary>
    public static class RpgUiLabels
    {
        // The object name predates the move out of the Echo Well trial; it is
        // kept so every existing hierarchy stays identical.
        internal const string LabelObjectName = "Trial label";

        public static Text AddLabel(Transform parent, string content, int fontSize, Color color,
            Vector2 position, Vector2 size)
        {
            // RpgCjkText draws Chinese copy without a closing mark at a line start.
            var label = new GameObject(LabelObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RpgCjkText))
                .GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = size;
            label.font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.text = content;
            return label;
        }
    }
}
