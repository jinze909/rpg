using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Soundwell
{
    // JSON shapes written by tools/art/*_map.py and the matching tile-sheet
    // generators (whitewater_night.py, linchao_day.py). Field names match
    // the JSON keys.
    [Serializable]
    internal sealed class RpgStageMappingData
    {
        public float originX;
        public float originY;
        public float pxPerCell;
        public float laneY;
        public int farSpanSplitX;
    }

    [Serializable]
    internal sealed class RpgStageCellData
    {
        public int x;
        public int y;
        public string t;
    }

    [Serializable]
    internal sealed class RpgStageMarkerData
    {
        public string name;
        public int x;
        public int y;
    }

    [Serializable]
    internal sealed class RpgStageMapData
    {
        public int width;
        public int height;
        public int cell;
        public int riverX0;
        public int riverX1;
        public RpgStageMappingData stage;
        public string[] rows;
        public string[] variants;
        public RpgStageCellData[] bridge_tiles;
        public RpgStageCellData[] overlays;
        public RpgStageCellData[] props;
        public RpgStageMarkerData[] markers;
        // Optional: one string per row, '1' blocked, '0' walkable.
        public string[] blocked;
    }

    [Serializable]
    internal sealed class RpgStageAtlasSpriteData
    {
        public string name;
        public string group;
        public int x;
        public int y;
        public int w;
        public int h;
        public float pivotX;
        public float pivotY;
    }

    [Serializable]
    internal sealed class RpgStageAtlasData
    {
        public int pixelsPerUnit;
        public int width;
        public int height;
        public RpgStageAtlasSpriteData[] sprites;
    }

    /// <summary>
    /// A generated region map: a 16 PPU tile grid from tools/art/*_map.py.
    /// It owns the single mapping from a story scene's stage coordinates
    /// (the canvas pixels its logic and tests use) to world cells, so the
    /// world presentation never moves the reach checks the scene validates,
    /// and an optional walk mask for scenes that roam freely.
    /// </summary>
    public sealed class RpgStageMap
    {
        public const string WhitewaterPath = "World/Whitewater/whitewater_crossing_map";
        public const string LinchaoSquarePath = "World/Linchao/linchao_square_map";
        public const string OldGuardCampPath = "World/OldGuardCamp/oldguard_camp_map";
        public const string ResourcePath = WhitewaterPath;

        private readonly RpgStageMapData data;
        private readonly HashSet<Vector2Int> bridgeCells = new HashSet<Vector2Int>();
        private readonly Dictionary<string, Vector2Int> markers =
            new Dictionary<string, Vector2Int>(StringComparer.Ordinal);

        internal RpgStageMapData Data => data;
        public int Width => data.width;
        public int Height => data.height;
        public int RiverX0 => data.riverX0;
        public int RiverX1 => data.riverX1;
        public float StagePixelsPerCell => data.stage.pxPerCell;
        /// <summary>Bridge columns west of this x belong to the far span that sinks.</summary>
        public int FarSpanSplitX => data.stage.farSpanSplitX;

        private RpgStageMap(RpgStageMapData data)
        {
            this.data = data;
            if (data.bridge_tiles != null)
                foreach (RpgStageCellData cell in data.bridge_tiles)
                    bridgeCells.Add(new Vector2Int(cell.x, cell.y));
            if (data.markers != null)
                foreach (RpgStageMarkerData marker in data.markers)
                    if (!string.IsNullOrEmpty(marker.name))
                        markers[marker.name] = new Vector2Int(marker.x, marker.y);
        }

        public static RpgStageMap LoadDefault() => Load(WhitewaterPath);

        public static RpgStageMap Load(string resourcePath)
        {
            var text = Resources.Load<TextAsset>(resourcePath);
            return text != null ? Parse(text.text) : null;
        }

        public static RpgStageMap Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            RpgStageMapData data = JsonUtility.FromJson<RpgStageMapData>(json);
            if (data == null || data.width <= 0 || data.height <= 0 || data.stage == null ||
                data.stage.pxPerCell <= 0f || data.rows == null || data.rows.Length != data.height ||
                data.variants == null || data.variants.Length != data.height)
                return null;
            for (int y = 0; y < data.height; y++)
                if (data.rows[y] == null || data.rows[y].Length != data.width ||
                    data.variants[y] == null || data.variants[y].Length != data.width)
                    return null;
            if (data.blocked != null && data.blocked.Length > 0)
            {
                if (data.blocked.Length != data.height)
                    return null;
                foreach (string row in data.blocked)
                    if (row == null || row.Length != data.width)
                        return null;
            }
            return new RpgStageMap(data);
        }

        /// <summary>Stage canvas pixels (the prologue's own coordinates) to world cells.</summary>
        public Vector2 StageToWorld(Vector2 stage)
        {
            RpgStageMappingData m = data.stage;
            return new Vector2(m.originX + stage.x / m.pxPerCell,
                m.originY + (stage.y - m.laneY) / m.pxPerCell);
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < data.width && y < data.height;

        /// <summary>g grass, d dark grass, m mud, p path, w deep water, s shallow water.</summary>
        public char GroundCode(int x, int y) => InBounds(x, y) ? data.rows[y][x] : '\0';

        public int GroundVariant(int x, int y)
        {
            if (!InBounds(x, y))
                return 0;
            char digit = data.variants[y][x];
            return digit >= '0' && digit <= '9' ? digit - '0' : 0;
        }

        public bool IsWater(int x, int y)
        {
            char code = GroundCode(x, y);
            return code == 'w' || code == 's';
        }

        public bool IsBridge(int x, int y) => bridgeCells.Contains(new Vector2Int(x, y));

        public bool HasWalkMask => data.blocked != null && data.blocked.Length == data.height;

        /// <summary>True where the walk mask marks a cell blocked (buildings, stalls, water).</summary>
        public bool IsBlocked(int x, int y) =>
            !InBounds(x, y) || (HasWalkMask && data.blocked[y][x] == '1');

        public bool IsWalkableSurface(Vector2 world)
        {
            int x = Mathf.FloorToInt(world.x);
            int y = Mathf.FloorToInt(world.y);
            if (!InBounds(x, y))
                return false;
            if (HasWalkMask)
                return !IsBlocked(x, y);
            return IsBridge(x, y) || !IsWater(x, y);
        }

        public Vector2 WorldToStage(Vector2 world)
        {
            RpgStageMappingData m = data.stage;
            return new Vector2((world.x - m.originX) * m.pxPerCell,
                (world.y - m.originY) * m.pxPerCell + m.laneY);
        }

        /// <summary>Walkable check in the scene's own stage coordinates.</summary>
        public bool IsWalkableStage(Vector2 stage) => IsWalkableSurface(StageToWorld(stage));

        public bool TryGetMarker(string name, out Vector2Int cell) =>
            markers.TryGetValue(name ?? string.Empty, out cell);

        public static string GroundGroup(char code)
        {
            switch (code)
            {
                case 'g': return "grass";
                case 'd': return "grass_dark";
                case 'm': return "mud";
                case 'p': return "path";
                case 'w': return "water_deep";
                case 's': return "water_shallow";
                case 'c': return "cobble";
                case 'r': return "road";
                case 'n': return "sand";
                case 'q': return "quay";
                case 'e': return "earth";
                default: return null;
            }
        }
    }

    /// <summary>
    /// Sprites for a generated tile sheet. The sheet is imported as a
    /// Multiple-sprite texture (tools/art/unity_sprite_meta.py, M7), so the
    /// sprites are real assets that Sprite Atlas V2 packs; the JSON keeps
    /// the groups and their frame order. A sheet without imported sprites
    /// falls back to cutting runtime sprites from the JSON rects.
    /// </summary>
    public sealed class RpgStageAtlas : IDisposable
    {
        public const string TexturePath = "World/Whitewater/whitewater_night";
        public const string DataPath = "World/Whitewater/whitewater_night_atlas";
        public const string LinchaoTexturePath = "World/Linchao/linchao_day";
        public const string LinchaoDataPath = "World/Linchao/linchao_day_atlas";
        public const string OldGuardTexturePath = "World/OldGuardCamp/oldguard_dusk";
        public const string OldGuardDataPath = "World/OldGuardCamp/oldguard_dusk_atlas";

        private readonly Dictionary<string, Sprite> sprites =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Sprite>> groups =
            new Dictionary<string, List<Sprite>>(StringComparer.Ordinal);

        // Runtime cuts are ours to destroy; imported sprite assets are not.
        private readonly List<Sprite> createdSprites = new List<Sprite>();

        public Texture2D Texture { get; private set; }
        public int PixelsPerUnit { get; private set; }
        public int Count => sprites.Count;
        /// <summary>True when every sprite came from the imported asset.</summary>
        public bool UsesImportedSprites { get; private set; }

        public static RpgStageAtlas LoadDefault() => Load(TexturePath, DataPath);

        public static RpgStageAtlas Load(string texturePath, string dataPath)
        {
            var texture = Resources.Load<Texture2D>(texturePath);
            var text = Resources.Load<TextAsset>(dataPath);
            if (texture == null || text == null)
                return null;
            RpgStageAtlasData data = JsonUtility.FromJson<RpgStageAtlasData>(text.text);
            if (data == null || data.sprites == null || data.pixelsPerUnit <= 0)
                return null;
            var atlas = new RpgStageAtlas { Texture = texture, PixelsPerUnit = data.pixelsPerUnit };
            var imported = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (Sprite asset in Resources.LoadAll<Sprite>(texturePath))
                if (asset != null && !imported.ContainsKey(asset.name))
                    imported[asset.name] = asset;
            bool allImported = imported.Count > 0;
            foreach (RpgStageAtlasSpriteData entry in data.sprites)
            {
                if (entry == null || string.IsNullOrEmpty(entry.name) || entry.w <= 0 || entry.h <= 0 ||
                    entry.x < 0 || entry.y < 0 || entry.x + entry.w > texture.width ||
                    entry.y + entry.h > texture.height)
                    continue;
                if (!imported.TryGetValue(entry.name, out Sprite sprite))
                {
                    allImported = false;
                    sprite = Sprite.Create(texture, new Rect(entry.x, entry.y, entry.w, entry.h),
                        new Vector2(entry.pivotX, entry.pivotY), data.pixelsPerUnit, 0,
                        SpriteMeshType.FullRect);
                    sprite.name = entry.name;
                    atlas.createdSprites.Add(sprite);
                }
                atlas.sprites[entry.name] = sprite;
                string group = string.IsNullOrEmpty(entry.group) ? entry.name : entry.group;
                if (!atlas.groups.TryGetValue(group, out List<Sprite> list))
                    atlas.groups[group] = list = new List<Sprite>();
                list.Add(sprite);
            }
            atlas.UsesImportedSprites = allImported && atlas.sprites.Count > 0;
            return atlas;
        }

        public Sprite Get(string name) =>
            name != null && sprites.TryGetValue(name, out Sprite sprite) ? sprite : null;

        public IReadOnlyList<Sprite> Group(string group) =>
            group != null && groups.TryGetValue(group, out List<Sprite> list) ? list : null;

        /// <summary>An animated group's frames, or the single named sprite.</summary>
        public IReadOnlyList<Sprite> Frames(string name)
        {
            IReadOnlyList<Sprite> frames = Group(name);
            if (frames != null && frames.Count > 0)
                return frames;
            Sprite single = Get(name);
            return single != null ? new[] { single } : null;
        }

        public void Dispose()
        {
            foreach (Sprite sprite in createdSprites)
                if (sprite != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(sprite);
                    else UnityEngine.Object.DestroyImmediate(sprite);
                }
            createdSprites.Clear();
            sprites.Clear();
            groups.Clear();
            Texture = null;
        }
    }
}
