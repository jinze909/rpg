using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The sea the M04 fog crossing is shown on: a framed strip of night
    /// water seen from above, the ship running east (right) with its bow and
    /// stern wakes, and fog banks drifting across it. Thick fog while the
    /// sound is faint, thinning as it clears; rings of a faint sound ahead
    /// that give no bearing; the ship's signal lamp lit once a signal has
    /// been answered; the hull darkening with damage. Presentation only:
    /// every value comes from the FogListeningSession the view shows.
    /// </summary>
    public sealed class FogSeaStage
    {
        public static readonly Vector2 Size = new Vector2(880f, 270f);
        public static readonly Vector2 Position = new Vector2(0f, 64f);
        public const int FogBankCount = 7;
        private const int PixelScale = 4;

        private static readonly Color SeaColor = new Color(0.05f, 0.10f, 0.13f, 1f);
        private static readonly Color SwellColor = new Color(0.36f, 0.52f, 0.58f, 0.22f);

        private readonly RpgPixelArtManifest art;
        private readonly RectTransform root;
        private readonly Image ship;
        private readonly Image bowWake;
        private readonly Image sternWake;
        private readonly Image shipLamp;
        private readonly Image faintSound;
        private readonly Image reefSurf;
        private readonly Image[] fogBanks = new Image[FogBankCount];
        private readonly RectTransform[] swells = new RectTransform[8];
        private readonly FogSeaMotion motion;

        public RectTransform Root => root;
        public Image Ship => ship;
        public Image ShipLamp => shipLamp;
        public Image FaintSound => faintSound;
        /// <summary>Surf breaking over an identified reef, under its marker.</summary>
        public Image ReefSurf => reefSurf;
        public Image[] FogBanks => fogBanks;
        /// <summary>How thick the fog is drawn (0 clear, 1 opaque).</summary>
        public float FogDensity { get; private set; }

        private int startingHull;

        public FogSeaStage(RectTransform parent, RpgPixelArtManifest art)
        {
            this.art = art;
            var frame = new GameObject("M04 fog sea", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(RectMask2D));
            frame.transform.SetParent(parent, false);
            root = (RectTransform)frame.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Position;
            root.sizeDelta = Size;
            var water = frame.GetComponent<Image>();
            water.color = SeaColor;
            water.raycastTarget = false;
            var border = frame.AddComponent<Outline>();
            border.effectColor = RpgUiTheme.CardBorderColor;
            border.effectDistance = new Vector2(2f, -2f);

            for (int i = 0; i < swells.Length; i++)
            {
                Image swell = Plain("M04 fog swell " + i, SwellColor,
                    new Vector2(-400f + (i * 137) % 800, -110f + (i * 61) % 220), new Vector2(64f + (i % 3) * 24f, 2f));
                swells[i] = swell.rectTransform;
            }

            sternWake = Pixel("M04 fog stern wake", RpgStoryArtResolver.ResolveM04WakeSprite(false, 0, art),
                new Vector2(-300f, -6f));
            ship = Pixel("M04 fog ship", art != null ? art.OfficialVoyageDeck : null, new Vector2(-170f, -6f));
            bowWake = Pixel("M04 fog bow wake", RpgStoryArtResolver.ResolveM04WakeSprite(true, 0, art),
                new Vector2(-40f, -6f));
            shipLamp = Pixel("M04 fog ship lamp", RpgStoryArtResolver.ResolveM04LanternSprite(true, art),
                new Vector2(-118f, 30f), 2);

            // Surf breaking white over a reef once it can be told apart: the
            // submerged-rock marker alone was hard to see on the night sea.
            reefSurf = Pixel("M04 fog reef surf", RpgStoryArtResolver.ResolveM04ReefSprite(
                exposed: false, withWash: true, manifest: art), BearingPosition(FogBearing.Ahead), 5);
            if (reefSurf != null)
                reefSurf.gameObject.SetActive(false);

            faintSound = Plain("M04 fog faint sound", Color.white, new Vector2(230f, 0f), new Vector2(120f, 120f));
            faintSound.sprite = RingSprite();
            faintSound.preserveAspect = true;

            for (int i = 0; i < FogBankCount; i++)
                fogBanks[i] = Pixel("M04 fog bank " + i, RpgStoryArtResolver.ResolveM04FogLayerSprite(false, i, art),
                    new Vector2(-420f + i * 140f, -100f + (i * 83) % 200), 6);

            motion = frame.AddComponent<FogSeaMotion>();
            motion.Bind(this, swells, bowWake, sternWake, art);
        }

        /// <summary>Where a cue on this bearing is drawn: port above, ahead, starboard below.</summary>
        public static Vector2 BearingPosition(FogBearing bearing)
        {
            switch (bearing)
            {
                case FogBearing.Port: return new Vector2(170f, 82f);
                case FogBearing.Starboard: return new Vector2(170f, -88f);
                default: return new Vector2(250f, -4f);
            }
        }

        /// <summary>Show the crossing as the session stands.</summary>
        public void Show(FogListeningSession session, bool cueIdentified)
        {
            if (session == null || root == null)
                return;
            int clarity = session.IsComplete ? 100 : session.EffectiveClarity();
            // Opaque at no clarity, a light veil once a sound can be named.
            FogDensity = session.IsComplete ? 0.15f : Mathf.Lerp(0.95f, 0.3f, clarity / 100f);
            bool dense = !session.IsComplete && clarity < FogListeningView.ClearCueThreshold - 20;
            for (int i = 0; i < fogBanks.Length; i++)
            {
                if (fogBanks[i] == null)
                    continue;
                fogBanks[i].sprite = RpgStoryArtResolver.ResolveM04FogLayerSprite(dense && i % 2 == 0, i, art);
                Color c = fogBanks[i].color;
                c.a = FogDensity * (0.75f + 0.25f * ((i * 37) % 4) / 3f);
                fogBanks[i].color = c;
            }
            // A sound that cannot be placed yet is only rings ahead.
            bool faint = !session.IsComplete && !cueIdentified;
            faintSound.gameObject.SetActive(faint);
            bool surf = !session.IsComplete && cueIdentified &&
                session.CurrentCue.Kind == FogCueKind.ReefSurf && reefSurf != null && reefSurf.sprite != null;
            if (reefSurf != null)
            {
                reefSurf.gameObject.SetActive(surf);
                if (surf)
                    reefSurf.rectTransform.anchoredPosition = BearingPosition(session.CurrentCue.Bearing);
            }
            shipLamp.gameObject.SetActive(session.MatchedSignals > 0 && shipLamp.sprite != null);
            if (startingHull <= 0 || session.HullIntegrity > startingHull)
                startingHull = session.HullIntegrity;
            float hull = startingHull > 0 ? (float)session.HullIntegrity / startingHull : 0f;
            ship.color = Color.Lerp(new Color(0.62f, 0.42f, 0.40f, 1f), Color.white, Mathf.Clamp01(hull));
            motion.Faint = faint;
        }

        /// <summary>
        /// Show the sea as plain sailing with no crossing to listen through
        /// (M07's voyage home): the ship and its wakes under fog of the given
        /// density (0 clear, 1 opaque), with no faint-sound rings, reef surf
        /// or answered-signal lamp, and an undamaged hull. Needs no
        /// FogListeningSession.
        /// </summary>
        public void ShowAmbient(float fogDensity)
        {
            if (root == null)
                return;
            FogDensity = float.IsNaN(fogDensity) ? 0f : Mathf.Clamp01(fogDensity);
            for (int i = 0; i < fogBanks.Length; i++)
            {
                if (fogBanks[i] == null)
                    continue;
                fogBanks[i].sprite = RpgStoryArtResolver.ResolveM04FogLayerSprite(false, i, art);
                Color c = fogBanks[i].color;
                c.a = FogDensity * (0.75f + 0.25f * ((i * 37) % 4) / 3f);
                fogBanks[i].color = c;
            }
            if (faintSound != null)
                faintSound.gameObject.SetActive(false);
            if (reefSurf != null)
                reefSurf.gameObject.SetActive(false);
            if (shipLamp != null)
                shipLamp.gameObject.SetActive(false);
            if (ship != null)
                ship.color = Color.white;
            if (motion != null)
                motion.Faint = false;
        }

        private Image Pixel(string name, Sprite sprite, Vector2 position, int scale = PixelScale)
        {
            Vector2 size = sprite != null ? sprite.rect.size * scale : new Vector2(32f, 32f) * scale;
            Image image = RpgStoryArtResolver.CreateOrUpdatePixelIcon(root, name, position, size, sprite);
            if (image != null && sprite == null)
                image.gameObject.SetActive(false);
            return image;
        }

        private Image Plain(string name, Color color, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite ringSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ringSprite = null;
        }

        // Two thin pixel rings (24 x 24): a sound somewhere in the fog.
        private static Sprite RingSprite()
        {
            if (ringSprite != null)
                return ringSprite;
            const int n = 24;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "M04 fog faint sound",
                hideFlags = HideFlags.DontSave,
            };
            var ink = new Color(0.78f, 0.86f, 0.88f, 0.9f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 11.5f) * (x - 11.5f) + (y - 11.5f) * (y - 11.5f));
                    bool ring = Mathf.Abs(d - 10.5f) < 0.6f || Mathf.Abs(d - 6f) < 0.6f;
                    texture.SetPixel(x, y, ring ? ink : Color.clear);
                }
            texture.Apply(false, true);
            ringSprite = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 16f);
            ringSprite.name = "M04 fog faint sound";
            ringSprite.hideFlags = HideFlags.DontSave;
            return ringSprite;
        }
    }
}
