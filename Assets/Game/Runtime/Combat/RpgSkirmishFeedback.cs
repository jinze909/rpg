using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// What a story skirmish round looks like as it lands (FUN-001): the
    /// fighter who was hit flashes, and the damage floats up from them and
    /// fades. Presentation only: it reads a finished round and changes
    /// nothing in the fight. The view adds it in Play Mode only, so an
    /// edit-mode view never keeps a half-played effect.
    /// </summary>
    public sealed class RpgSkirmishFeedback : MonoBehaviour
    {
        public const float FlashSeconds = 0.35f;
        public const float PopupSeconds = 0.9f;
        /// <summary>Lines between numbers stacked on one fighter.</summary>
        public const float StackLines = 1.15f;
        public const float LungeSeconds = 0.28f;

        private sealed class Move
        {
            public RectTransform Rect;
            public Vector2 Rest;
            public Vector2 Delta;
            public float Start;
        }

        private readonly List<Move> moves = new List<Move>();

        /// <summary>Called every frame, for state the view follows live (such as keyboard focus).</summary>
        public System.Action Tick;

        public int ActiveMoves => moves.Count;

        /// <summary>A quick step toward the other side and back: who just acted.</summary>
        public void Lunge(RectTransform rect, Vector2 delta)
        {
            if (rect == null) return;
            Move existing = moves.Find(m => m.Rect == rect);
            Vector2 rest = existing != null ? existing.Rest : rect.anchoredPosition;
            moves.RemoveAll(m => m.Rect == rect);
            moves.Add(new Move { Rect = rect, Rest = rest, Delta = delta, Start = Time.unscaledTime });
        }

        /// <summary>Puts every moving figure back where the layout placed it, at once.</summary>
        public void SettleMoves()
        {
            foreach (Move move in moves)
                if (move.Rect != null) move.Rect.anchoredPosition = move.Rest;
            moves.Clear();
        }

        private sealed class Flash
        {
            public Image Image;
            public Color Tint;
            public float Start;
        }

        private sealed class Popup
        {
            public Text Label;
            public Vector2 Anchor;
            public Vector2 From;
            public float Rise;
            public float Start;
        }

        private readonly List<Flash> flashes = new List<Flash>();
        private readonly List<Popup> popups = new List<Popup>();

        public int ActivePopups => popups.Count;

        public void FlashImage(Image image, Color tint)
        {
            if (image == null) return;
            flashes.RemoveAll(flash => flash.Image == image);
            flashes.Add(new Flash { Image = image, Tint = tint, Start = Time.unscaledTime });
            Apply(image, tint);
        }

        public Text Pop(RectTransform parent, Vector2 at, float rise, string text, Color color, int size, Font font)
        {
            if (parent == null) return null;
            // Several numbers on one fighter in the same moment (a strike and
            // a hit, or this round over the last) would print on top of each
            // other: start each new one a line above the ones still showing.
            int stacked = 0;
            foreach (Popup live in popups)
                if (live.Label != null && Mathf.Abs(live.Anchor.x - at.x) < size * 2f)
                    stacked++;
            Vector2 anchor = at;
            at += new Vector2(0f, stacked * size * StackLines);
            Text label = RpgUiTheme.CreateLabel(parent, size, at, new Vector2(size * 4f, size * 1.4f), color);
            label.gameObject.name = "Skirmish popup";
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            if (font != null) label.font = font;
            label.text = text;
            var shadow = label.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1f, -1f);
            popups.Add(new Popup { Label = label, Anchor = anchor, From = at, Rise = rise, Start = Time.unscaledTime });
            return label;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = moves.Count - 1; i >= 0; i--)
            {
                Move move = moves[i];
                float t = (now - move.Start) / LungeSeconds;
                if (move.Rect == null || t >= 1f)
                {
                    if (move.Rect != null) move.Rect.anchoredPosition = move.Rest;
                    moves.RemoveAt(i);
                    continue;
                }
                // Out fast, back slower.
                float reach = t < 0.3f ? t / 0.3f : 1f - (t - 0.3f) / 0.7f;
                move.Rect.anchoredPosition = move.Rest + move.Delta * reach;
            }
            Tick?.Invoke();
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                Flash flash = flashes[i];
                float t = (now - flash.Start) / FlashSeconds;
                if (flash.Image == null || t >= 1f)
                {
                    if (flash.Image != null) Apply(flash.Image, Color.white);
                    flashes.RemoveAt(i);
                    continue;
                }
                Apply(flash.Image, Color.Lerp(flash.Tint, Color.white, t * t));
            }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup popup = popups[i];
                float t = (now - popup.Start) / PopupSeconds;
                if (popup.Label == null || t >= 1f)
                {
                    if (popup.Label != null) Destroy(popup.Label.gameObject);
                    popups.RemoveAt(i);
                    continue;
                }
                popup.Label.rectTransform.anchoredPosition = popup.From + new Vector2(0f, popup.Rise * Mathf.Sqrt(t));
                Color c = popup.Label.color;
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popup.Label.color = c;
            }
        }

        // Tint the colour, keep the alpha: a fighter who is down stays faded.
        private static void Apply(Image image, Color tint)
        {
            float alpha = image.color.a;
            image.color = new Color(tint.r, tint.g, tint.b, alpha);
        }

        private void OnDisable()
        {
            SettleMoves();
            foreach (Flash flash in flashes)
                if (flash.Image != null) Apply(flash.Image, Color.white);
            flashes.Clear();
            foreach (Popup popup in popups)
                if (popup.Label != null) Destroy(popup.Label.gameObject);
            popups.Clear();
        }
    }
}
