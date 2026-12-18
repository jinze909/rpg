using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    [Serializable]
    internal sealed class RpgTileSkinFaceData
    {
        public string wall;
        public string face;
    }

    [Serializable]
    internal sealed class RpgTileSkinLedgeData
    {
        public string[] upper;
        public string[] lower;
        public string group;
    }

    [Serializable]
    internal sealed class RpgTileSkinRareData
    {
        public string group;
        public int from;
    }

    [Serializable]
    internal sealed class RpgTileSkinData
    {
        public int pixelsPerUnit;
        public int width;
        public int height;
        public RpgStageAtlasSpriteData[] sprites;
        public string[] kinds;
        public string[] walls;
        public RpgTileSkinFaceData[] faces;
        public RpgTileSkinLedgeData[] ledges;
        public RpgTileSkinRareData[] rare;
    }

    /// <summary>
    /// A generated look for the tile-kind maps (RpgTileKind or
    /// HarborTileKind) drawn by RpgLargeMapChunkRenderer: several 16x16
    /// variants per kind picked per cell, rare detailed variants, a front
    /// face for walls whose lower neighbour is open, ledge transitions where
    /// lower tiles sit below upper tiles (such as quay walls and bridge
    /// undersides over harbor water), and a soft shadow on floor directly
    /// under a wall. Pure data and pixels; the layouts and their walkability
    /// never change.
    /// </summary>
    public sealed class RpgTileSkin
    {
        public const string UndergroundPath = "World/Skins/underground_skin";
        public const string HarborPath = "World/Skins/harbor_skin";
        public const int TilePixels = 16;
        private const int RarePercent = 8;
        private const int ShadowRows = 4;

        // One sprite group: variants [0, CommonCount) are common, the rest
        // (from the group's `rare` entry) are picked for RarePercent of cells.
        private sealed class VariantPool
        {
            public readonly Color32[][] Variants;
            public readonly int CommonCount;

            public VariantPool(Color32[][] variants, int commonCount)
            {
                Variants = variants;
                CommonCount = commonCount;
            }
        }

        private sealed class LedgeRule
        {
            public readonly bool[] Upper;
            public readonly bool[] Lower;
            public readonly VariantPool Pool;

            public LedgeRule(bool[] upper, bool[] lower, VariantPool pool)
            {
                Upper = upper;
                Lower = lower;
                Pool = pool;
            }
        }

        private readonly VariantPool[] variants;
        private readonly VariantPool[] faceVariants;
        private readonly bool[] walls;
        private readonly LedgeRule[] ledges;

        public int KindCount => variants.Length;

        private RpgTileSkin(VariantPool[] variants, VariantPool[] faceVariants, bool[] walls, LedgeRule[] ledges)
        {
            this.variants = variants;
            this.faceVariants = faceVariants;
            this.walls = walls;
            this.ledges = ledges;
        }

        private static readonly Dictionary<string, RpgTileSkin> cache = new Dictionary<string, RpgTileSkin>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cache.Clear();
        }

        /// <summary>
        /// Load a skin from Resources, cached per domain once it loads; null
        /// when missing or invalid. Failures are not cached, so a later call
        /// retries (for example after an import makes the texture readable).
        /// </summary>
        public static RpgTileSkin Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;
            if (cache.TryGetValue(resourcePath, out RpgTileSkin cached))
                return cached;
            RpgTileSkin skin = LoadUncached(resourcePath);
            if (skin != null)
                cache[resourcePath] = skin;
            return skin;
        }

        private static VariantPool MakePool(string group, List<Color32[]> list, Dictionary<string, int> rareOf)
        {
            int common = rareOf.TryGetValue(group, out int from) && from > 0 && from < list.Count
                ? from : list.Count;
            return new VariantPool(list.ToArray(), common);
        }

        private static RpgTileSkin LoadUncached(string resourcePath)
        {
            var texture = Resources.Load<Texture2D>(resourcePath);
            var text = Resources.Load<TextAsset>(resourcePath);
            if (texture == null || text == null || !texture.isReadable)
                return null;
            RpgTileSkinData data = JsonUtility.FromJson<RpgTileSkinData>(text.text);
            if (data == null || data.sprites == null || data.kinds == null || data.kinds.Length == 0)
                return null;

            var groups = new Dictionary<string, List<Color32[]>>(StringComparer.Ordinal);
            foreach (RpgStageAtlasSpriteData entry in data.sprites)
            {
                if (entry == null || entry.w != TilePixels || entry.h != TilePixels ||
                    entry.x < 0 || entry.y < 0 || entry.x + entry.w > texture.width ||
                    entry.y + entry.h > texture.height)
                    continue;
                string group = string.IsNullOrEmpty(entry.group) ? entry.name : entry.group;
                Color[] raw = texture.GetPixels(entry.x, entry.y, TilePixels, TilePixels);
                var pixels = new Color32[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                    pixels[i] = raw[i];
                if (!groups.TryGetValue(group, out List<Color32[]> list))
                    groups[group] = list = new List<Color32[]>();
                list.Add(pixels);
            }

            int kinds = data.kinds.Length;
            var kindVariants = new VariantPool[kinds];
            var kindFaces = new VariantPool[kinds];
            var wallKinds = new bool[kinds];
            var kindIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            var wallNames = new HashSet<string>(data.walls ?? Array.Empty<string>(), StringComparer.Ordinal);
            var faceOf = new Dictionary<string, string>(StringComparer.Ordinal);
            if (data.faces != null)
                foreach (RpgTileSkinFaceData face in data.faces)
                    if (face != null && !string.IsNullOrEmpty(face.wall) && !string.IsNullOrEmpty(face.face))
                        faceOf[face.wall] = face.face;
            var rareOf = new Dictionary<string, int>(StringComparer.Ordinal);
            if (data.rare != null)
                foreach (RpgTileSkinRareData entry in data.rare)
                    if (entry != null && !string.IsNullOrEmpty(entry.group))
                        rareOf[entry.group] = entry.from;

            int usable = 0;
            for (int id = 0; id < kinds; id++)
            {
                string name = data.kinds[id];
                if (string.IsNullOrEmpty(name))
                    continue;
                kindIndex[name] = id;
                if (!groups.TryGetValue(name, out List<Color32[]> list))
                    continue;
                kindVariants[id] = MakePool(name, list, rareOf);
                wallKinds[id] = wallNames.Contains(name);
                if (faceOf.TryGetValue(name, out string faceGroup) &&
                    groups.TryGetValue(faceGroup, out List<Color32[]> faces) && faces.Count > 0)
                    kindFaces[id] = MakePool(faceGroup, faces, rareOf);
                usable++;
            }

            var ledgeRules = new List<LedgeRule>();
            if (data.ledges != null)
            {
                foreach (RpgTileSkinLedgeData ledge in data.ledges)
                {
                    if (ledge == null || string.IsNullOrEmpty(ledge.group) ||
                        ledge.upper == null || ledge.lower == null ||
                        !groups.TryGetValue(ledge.group, out List<Color32[]> ledgeSprites) ||
                        ledgeSprites.Count == 0)
                        continue;
                    var upper = new bool[kinds];
                    bool hasUpper = false;
                    foreach (string upperName in ledge.upper)
                        if (!string.IsNullOrEmpty(upperName) && kindIndex.TryGetValue(upperName, out int upperId))
                        {
                            upper[upperId] = true;
                            hasUpper = true;
                        }
                    var lower = new bool[kinds];
                    bool hasLower = false;
                    foreach (string lowerName in ledge.lower)
                        if (!string.IsNullOrEmpty(lowerName) && kindIndex.TryGetValue(lowerName, out int lowerId))
                        {
                            lower[lowerId] = true;
                            hasLower = true;
                        }
                    if (hasUpper && hasLower)
                        ledgeRules.Add(new LedgeRule(upper, lower, MakePool(ledge.group, ledgeSprites, rareOf)));
                }
            }

            return usable > 0
                ? new RpgTileSkin(kindVariants, kindFaces, wallKinds, ledgeRules.ToArray())
                : null;
        }

        public bool HasKind(int kind) => kind >= 0 && kind < variants.Length && variants[kind] != null;

        public bool IsWall(int kind) => kind >= 0 && kind < walls.Length && walls[kind];

        internal static uint CellHash(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                n = (n ^ (n >> 13)) * 1274126177u;
                return n ^ (n >> 16);
            }
        }

        /// <summary>
        /// The 16x16 pixels (bottom row first, like Texture2D) for the tile of
        /// this kind at (x, y), or null when the skin does not cover the kind.
        /// tileAt reads neighbours; it returns -1 outside the map.
        /// </summary>
        public Color32[] PixelsFor(int kind, int x, int y, Func<int, int, int> tileAt)
        {
            if (!HasKind(kind))
                return null;
            VariantPool pool = variants[kind];
            if (IsWall(kind) && faceVariants[kind] != null)
            {
                int below = tileAt(x, y - 1);
                if (below >= 0 && !IsWall(below))
                    pool = faceVariants[kind];
            }
            if (ledges != null && ledges.Length > 0)
            {
                int above = tileAt(x, y + 1);
                if (above >= 0 && above < variants.Length)
                {
                    for (int i = 0; i < ledges.Length; i++)
                    {
                        LedgeRule rule = ledges[i];
                        if (rule.Lower[kind] && rule.Upper[above])
                            pool = rule.Pool;
                    }
                }
            }
            uint h = CellHash(x, y);
            Color32[][] pixels = pool.Variants;
            int common = pool.CommonCount;
            int index;
            if (common < pixels.Length && (h % 100) < RarePercent)
                index = common + (int)((h >> 8) % (uint)(pixels.Length - common));
            else
                index = (int)((h >> 8) % (uint)Mathf.Max(1, common));
            return pixels[index];
        }

        /// <summary>Darken the top rows of an open tile that sits directly under a wall.</summary>
        public void ApplyWallShadow(Color32[] dest, int destWidth, int ox, int oy, int kind, int x, int y,
            Func<int, int, int> tileAt)
        {
            if (IsWall(kind))
                return;
            int above = tileAt(x, y + 1);
            if (above < 0 || !IsWall(above))
                return;
            for (int row = 0; row < ShadowRows; row++)
            {
                // Texture rows run bottom-up: the tile's top row is TilePixels - 1.
                int ty = TilePixels - 1 - row;
                float k = 0.55f + 0.1f * row;
                int start = (oy + ty) * destWidth + ox;
                for (int px = 0; px < TilePixels; px++)
                {
                    Color32 c = dest[start + px];
                    dest[start + px] = new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
                }
            }
        }
    }
}
