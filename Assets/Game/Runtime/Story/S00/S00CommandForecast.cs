using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    // A read-only preview in the help column. The actual HP card, including
    // its damage trail, stays untouched until ORK resolves the command.
    internal sealed class S00CommandForecast
    {
        internal const float Height = 64f;
        private static readonly Color Safe = new Color32(119, 232, 188, 255);
        private static readonly Color Hurt = new Color32(255, 199, 104, 255);
        private static readonly Color Fatal = new Color32(255, 132, 115, 255);
        private static readonly Color Track = new Color32(9, 16, 23, 255);

        private readonly Image root;
        private readonly Image pose;
        private readonly Text outcome;
        private readonly Text current;
        private readonly Text remaining;
        private readonly Image health;
        private readonly Image loss;
        private readonly RectTransform meter;
        // Last render inputs only. No forecast is used to drive an action.
        private (Sprite pose, int hp, int maxHp, int damage, string language) painted;

        public S00CommandForecast(RectTransform panel, float width, float padding)
        {
            root = Ink(panel, "S00 command forecast", Vector2.zero, new Vector2(width, Height), Track);
            var rect = root.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(padding, padding);

            pose = Ink(rect, "S00 forecast pose", new Vector2(-57f, 6f), new Vector2(48f, 48f), Color.white);
            pose.preserveAspect = true;
            outcome = Label(rect, "S00 forecast damage", 15, 22f, 18f, 120f);
            current = Label(rect, "S00 forecast current", 15, 1f, -5f, 66f);
            var arrow = Ink(rect, "S00 forecast arrow", new Vector2(42f, -5f),
                new Vector2(14f, 14f), Color.white);
            arrow.sprite = RpgLiveUiArtSkinOverhaul.FocusArrow;
            remaining = Label(rect, "S00 forecast remaining", 18, 63f, -5f, 32f);

            var bar = new Vector2(width - 16f, 8f);
            meter = Ink(rect, "S00 forecast meter", new Vector2(0f, -22f), bar, Track).rectTransform;
            loss = Ink(meter, "S00 forecast loss", Vector2.zero, Vector2.zero, Hurt);
            health = Ink(meter, "S00 forecast health", Vector2.zero, Vector2.zero, Safe);
            Hide();
        }

        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf)
                root.gameObject.SetActive(false);
        }

        public void SetFont(Font font)
        {
            if (font != null)
                outcome.font = current.font = remaining.font = font;
        }

        public void Show(Sprite sprite, int hp, int maxHp, int damage)
        {
            var inputs = (sprite, hp, maxHp, damage, RpgUiLocalization.Language);
            if (root.gameObject.activeSelf && painted == inputs)
                return;
            painted = inputs;
            int after = Mathf.Max(0, hp - damage);
            bool lethal = after == 0;
            Color accent = lethal ? Fatal : damage > 0 ? Hurt : Safe;
            root.color = Color.Lerp(Track, accent, 0.13f);
            pose.sprite = sprite;
            pose.enabled = sprite != null;
            outcome.color = remaining.color = accent;
            outcome.text = damage == 0 ? RpgUiLocalization.Get("s00.tutorial.forecast.safe") :
                string.Format(RpgUiLocalization.Get(lethal ? "s00.tutorial.forecast.fatal" :
                    "s00.tutorial.help.preview"), damage);
            current.text = string.Format(RpgUiLocalization.Get("s00.tutorial.forecast.hp"), hp);
            remaining.text = after.ToString();

            // Show the exact loss, not the sum of overkill hits. Each notch
            // represents one HP. For large pools keep a continuous bar.
            loss.color = lethal ? Fatal : Hurt;
            float unit = 1f / Mathf.Max(1, maxHp);
            SetRange(health.rectTransform, 0f, after * unit);
            SetRange(loss.rectTransform, after * unit, hp * unit);
            int notches = maxHp <= 20 ? Mathf.Max(0, maxHp - 1) : 0;
            for (int i = 1; i <= notches; i++)
            {
                RectTransform notch = meter.childCount > i + 1 ? (RectTransform)meter.GetChild(i + 1)
                    : Ink(meter, "HP notch", Vector2.zero, new Vector2(2f, meter.sizeDelta.y), Track).rectTransform;
                notch.anchoredPosition = new Vector2(Mathf.Round((i * unit - 0.5f) * meter.sizeDelta.x), 0f);
                notch.gameObject.SetActive(true);
            }
            for (int i = notches + 2; i < meter.childCount; i++)
                meter.GetChild(i).gameObject.SetActive(false);
            if (!root.gameObject.activeSelf)
                root.gameObject.SetActive(true);
        }

        private static void SetRange(RectTransform rect, float start, float end)
        {
            rect.anchorMin = new Vector2(Mathf.Clamp01(start), 0f);
            rect.anchorMax = new Vector2(Mathf.Clamp01(end), 1f);
        }

        private static Text Label(Transform parent, string name, int size, float x, float y, float width)
        {
            Text text = RpgUiLabels.AddLabel(parent, string.Empty, size, Color.white,
                new Vector2(x, y), new Vector2(width, 24f));
            text.name = name;
            return text;
        }

        private static Image Ink(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
