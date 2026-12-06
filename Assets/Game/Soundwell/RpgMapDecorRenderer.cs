using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Draws a tile map's decor (RpgMapDecor: houses, warehouses, stalls,
    /// lantern poles, boats) as SpriteRenderers from a stage atlas, in the
    /// map's tile units under the chunk root, so they share the chunks'
    /// lighting and y-sort with the actors (same order formula as
    /// RpgMapActorVisualBinder: a sprite whose base is lower draws in front).
    /// Presentation only: walkability stays in the layout's tiles.
    /// </summary>
    public sealed class RpgMapDecorRenderer : IDisposable
    {
        /// <summary>Same base as the actors (RpgMapActorVisualBinder).</summary>
        public const int BaseSortingOrder = 6;

        private readonly GameObject root;
        private readonly RpgStageAtlas atlas;
        private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private readonly Dictionary<RpgMapDecor, SpriteRenderer> renderersByDecor =
            new Dictionary<RpgMapDecor, SpriteRenderer>();
        private bool disposed;

        public GameObject Root => root;
        public int Count => renderers.Count;
        public IReadOnlyList<SpriteRenderer> Renderers => renderers;

        public bool TryGetRenderer(RpgMapDecor decor, out SpriteRenderer renderer)
        {
            renderer = null;
            return !disposed && renderersByDecor.TryGetValue(decor, out renderer) &&
                renderer != null;
        }

        private RpgMapDecorRenderer(GameObject root, RpgStageAtlas atlas)
        {
            this.root = root;
            this.atlas = atlas;
        }

        /// <summary>
        /// Builds the decor under <paramref name="mapRoot"/> (the chunk
        /// renderer's root, whose local units are tiles). Returns a renderer
        /// with no sprites when the atlas cannot be loaded.
        /// </summary>
        public static RpgMapDecorRenderer Build(Transform mapRoot, IReadOnlyList<RpgMapDecor> decor,
            string texturePath, string dataPath)
        {
            if (mapRoot == null) throw new ArgumentNullException(nameof(mapRoot));
            var rootObject = new GameObject("Map decor");
            rootObject.transform.SetParent(mapRoot, false);
            RpgStageAtlas atlas = RpgStageAtlas.Load(texturePath, dataPath);
            var result = new RpgMapDecorRenderer(rootObject, atlas);
            if (atlas == null || decor == null)
                return result;
            for (int i = 0; i < decor.Count; i++)
            {
                RpgMapDecor item = decor[i];
                Sprite sprite = atlas.Get(item.Sprite);
                if (sprite == null)
                    continue;
                var go = new GameObject("Decor_" + item.Sprite + "_" + item.X + "_" + item.Y);
                go.transform.SetParent(rootObject.transform, false);
                go.transform.localPosition = Placement(item, sprite);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = SortingOrderFor(item.Y);
                result.renderers.Add(renderer);
                result.renderersByDecor[item] = renderer;
            }
            return result;
        }

        /// <summary>
        /// The sprite's pivot position: centred on the footprint (or on tile
        /// X for a zero-size one) with its base on the footprint's bottom edge.
        /// </summary>
        public static Vector3 Placement(RpgMapDecor item, Sprite sprite)
        {
            float centreX = item.Width > 0 ? item.X + item.Width * 0.5f : item.X + 0.5f;
            float ppu = sprite != null && sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : 16f;
            Vector2 pivot = sprite != null ? sprite.pivot : Vector2.zero;
            float width = sprite != null ? sprite.rect.width : 0f;
            return new Vector3(centreX + (pivot.x - width * 0.5f) / ppu, item.Y + pivot.y / ppu, 0f);
        }

        /// <summary>The actors' y-sort: lower rows draw in front.</summary>
        public static int SortingOrderFor(int baseRow) =>
            BaseSortingOrder + Mathf.Clamp(200 - baseRow, 0, 200);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            renderers.Clear();
            renderersByDecor.Clear();
            if (root != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
            atlas?.Dispose();
        }
    }
}
