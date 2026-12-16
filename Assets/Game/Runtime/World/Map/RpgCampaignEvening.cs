using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Evening over a campaign place: a dusk wash over the whole world and
    /// warm lamp glows above it, so the lamps read as the light sources.
    /// The route owns it and disposes it with the place.
    /// </summary>
    internal sealed class RpgCampaignEvening : IDisposable
    {
        /// <summary>Above every y-sorted prop and actor (6 + 0..200).</summary>
        public const int WashSortingOrder = 400;
        public const int LampSortingOrder = 401;
        private const int HaloPixels = 32;
        private const float Margin = 24f;

        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        public GameObject Root { get; }
        public SpriteRenderer Wash { get; }
        public IReadOnlyList<SpriteRenderer> Lamps => lamps;
        private readonly List<SpriteRenderer> lamps = new List<SpriteRenderer>();

        public RpgCampaignEvening(Transform parent, int width, int height, Color wash,
            IReadOnlyList<RpgCampaignPlace.Lamp> lampSpots)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            Root = new GameObject("Evening");
            Root.transform.SetParent(parent, false);

            var white = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            white.SetPixel(0, 0, Color.white);
            white.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            owned.Add(white);
            Sprite pixel = Sprite.Create(white, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            owned.Add(pixel);

            // The wash runs past the map's edges so the camera's margin is dusk too.
            var washObject = new GameObject("Dusk wash");
            washObject.transform.SetParent(Root.transform, false);
            washObject.transform.localPosition = new Vector3(width * 0.5f, height * 0.5f, 0f);
            washObject.transform.localScale = new Vector3(width + Margin * 2f, height + Margin * 2f, 1f);
            Wash = washObject.AddComponent<SpriteRenderer>();
            Wash.sprite = pixel;
            Wash.color = wash;
            Wash.sortingOrder = WashSortingOrder;

            if (lampSpots == null || lampSpots.Count == 0) return;
            Sprite halo = HaloSprite();
            for (int i = 0; i < lampSpots.Count; i++)
            {
                RpgCampaignPlace.Lamp spot = lampSpots[i];
                var lamp = new GameObject("Lamp " + i);
                lamp.transform.SetParent(Root.transform, false);
                lamp.transform.localPosition = new Vector3(spot.Position.x, spot.Position.y, 0f);
                float diameter = Mathf.Max(0.5f, spot.Radius * 2f);
                lamp.transform.localScale = new Vector3(diameter, diameter, 1f);
                var renderer = lamp.AddComponent<SpriteRenderer>();
                renderer.sprite = halo;
                renderer.color = spot.Color;
                renderer.sortingOrder = LampSortingOrder;
                lamps.Add(renderer);
            }
        }

        // A soft disc in four hard bands, like the map's beacon halos.
        private Sprite HaloSprite()
        {
            var texture = new Texture2D(HaloPixels, HaloPixels, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[HaloPixels * HaloPixels];
            float half = HaloPixels * 0.5f;
            for (int y = 0; y < HaloPixels; y++)
            for (int x = 0; x < HaloPixels; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                float stepped = Mathf.Floor(alpha * alpha * 4f) / 4f;
                pixels[y * HaloPixels + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(stepped * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            owned.Add(texture);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, HaloPixels, HaloPixels),
                new Vector2(0.5f, 0.5f), HaloPixels);
            owned.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            RpgPresentationMath.DestroySafe(Root);
            foreach (UnityEngine.Object item in owned)
                RpgPresentationMath.DestroySafe(item);
            owned.Clear();
            lamps.Clear();
        }
    }
}
