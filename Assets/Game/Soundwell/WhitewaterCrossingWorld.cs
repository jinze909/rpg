using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// The S00 night crossing as a real 2D world: a 104 x 64 tile map, URP
    /// 2D moonlight and fire, and the shared Cinemachine / Pixel Perfect
    /// camera rig following the player.
    ///
    /// Presentation only. WhitewaterPrelude still owns phases, input, reach
    /// checks, Makinom facts and the ORK defence, all in its stage
    /// coordinates. Each frame this component mirrors the prelude's stage
    /// actors onto world sprites through WhitewaterCrossingMap.StageToWorld
    /// and culls their flat canvas copies; the dialogue, choices and HUD stay
    /// on the UGUI canvas. It never writes the prelude's state.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WhitewaterCrossingWorld : MonoBehaviour
    {
        public const string RootName = "S00 Whitewater crossing world";
        public const string CameraName = "S00 Whitewater world camera";
        // Far from the Bootstrap origin so the entry camera never sees it.
        public static readonly Vector3 WorldOrigin = new Vector3(1024f, 0f, 0f);

        private const int GroundOrder = -4000;
        private const int OverlayOrder = -3990;
        private const int MistOrder = -3980;
        private const int BridgeOrder = -3970;
        private const int LabelOrder = 0;
        private const float WaterFramesPerSecond = 4f;
        private const float FlameFramesPerSecond = 9f;
        // Keep the player above the bottom dialogue band of the canvas.
        private const float FocusDropBelowPlayer = 1.4f;

        // Stage art the world replaces outright (no sprite copy).
        private static readonly HashSet<string> ReplacedStageArt = new HashSet<string>(StringComparer.Ordinal)
        {
            "S00 night backdrop", "S00 ferry water", "S00 shallow water", "S00 bridge wash",
            "S00 bridge walkway", "S00 sinking far span", "S00 main cable",
            "S00 Shen Li thrown rescue line", "S00 evacuation safe line",
        };

        // Stage actors and props mirrored as world sprites.
        private static readonly string[] MirroredPrefixes =
        {
            "Loose cable clamp", "S00 Shen Li", "S00 rescue stretcher", "S00 last boat",
            "S00 Han Qiao in water", "S00 rescue station", "S00 soldier rescue helper",
            "S00 last evacuee", "S00 spare rope at clamp", "S00 bridge defence post",
            "S00 far bank lantern", "S00 forward lookout", "S00 player",
            "S00 far-bank approaching figure", "S00 encircling torch light",
        };

        private sealed class Mirror
        {
            public Image Source;
            public SpriteRenderer Renderer;
            public Light2D Light;
            public bool IsBoat;
            public bool IsHanQiao;
            public bool IsEvacuee;
        }

        private sealed class AnimatedTiles
        {
            public Tilemap Map;
            public Tile[] Frames;
        }

        private sealed class Flame
        {
            public SpriteRenderer Renderer;
            public Light2D Light;
            public float Phase;
            public float BaseIntensity;
        }

        private WhitewaterCrossingMap map;
        private WhitewaterNightAtlas atlas;
        private Canvas stageCanvas;
        private Transform worldRoot;
        private Camera worldCamera;
        private SoundwellCameraRig cameraRig;
        private Transform cameraFocus;
        private Transform cameraFrame;
        private Tilemap groundMap;
        private Tilemap overlayMap;
        private Tilemap farSpanMap;
        private Tilemap nearSpanMap;
        private Transform farSpanRoot;
        private SpriteRenderer mainCable;
        private SpriteRenderer rescueLine;
        private SpriteRenderer safeLine;
        private Light2D playerLight;
        private Canvas labelCanvas;
        private Text escortLabel;
        private Text escortSource;
        private Sprite whiteSprite;
        private IReadOnlyList<Sprite> flameFrames;
        private readonly List<Tile> createdTiles = new List<Tile>();
        private readonly Dictionary<string, Tile> tileCache = new Dictionary<string, Tile>(StringComparer.Ordinal);
        private readonly List<AnimatedTiles> animated = new List<AnimatedTiles>();
        private readonly List<Flame> flames = new List<Flame>();
        private readonly List<Mirror> mirrors = new List<Mirror>();
        private readonly Dictionary<Image, Mirror> mirrorBySource = new Dictionary<Image, Mirror>();
        private readonly HashSet<Image> replacedImages = new HashSet<Image>();
        private readonly HashSet<Image> ignoredImages = new HashSet<Image>();
        private float lastFarSpanSink = -1f;
        private readonly List<SpriteRenderer> mist = new List<SpriteRenderer>();
        private int waterFrame = -1;
        private Mirror playerMirror;
        private WhitewaterPrelude prelude;
        private Vector2? defenseFocus;
        private bool disposed;

        public WhitewaterCrossingMap Map => map;
        public Camera WorldCamera => worldCamera;
        public SoundwellCameraRig CameraRig => cameraRig;
        public Transform WorldRoot => worldRoot;
        public Transform CameraFocus => cameraFocus;
        public Tilemap GroundTilemap => groundMap;
        public Tilemap FarSpanTilemap => farSpanMap;
        public Tilemap NearSpanTilemap => nearSpanMap;
        public int MirrorCount => mirrors.Count;
        public Vector3 PlayerWorldPosition =>
            playerMirror != null && playerMirror.Renderer != null
                ? playerMirror.Renderer.transform.position : Vector3.zero;

        /// <summary>
        /// Build the world for a live prelude. Returns null (and leaves the
        /// flat canvas presentation untouched) if the generated assets are
        /// missing, so the scene logic always keeps working.
        /// </summary>
        public static WhitewaterCrossingWorld Attach(Component owner, Canvas canvas)
        {
            if (owner == null)
                return null;
            WhitewaterCrossingMap loadedMap = WhitewaterCrossingMap.LoadDefault();
            WhitewaterNightAtlas loadedAtlas = loadedMap != null ? WhitewaterNightAtlas.LoadDefault() : null;
            if (loadedMap == null || loadedAtlas == null)
            {
                Debug.LogWarning("Whitewater crossing world assets are missing; S00 keeps its flat stage.");
                loadedAtlas?.Dispose();
                return null;
            }
            var root = new GameObject(RootName);
            root.transform.SetPositionAndRotation(WorldOrigin, Quaternion.identity);
            // Keep world scale 1 under any parent.
            root.transform.SetParent(owner.transform, true);
            var world = root.AddComponent<WhitewaterCrossingWorld>();
            try
            {
                world.prelude = owner as WhitewaterPrelude;
                world.Build(loadedMap, loadedAtlas, canvas);
            }
            catch
            {
                // Destroy is deferred in play mode; never Sync a half-built world.
                world.enabled = false;
                world.Dispose();
                DestroyOwned(root);
                throw;
            }
            return world;
        }

        private void Build(WhitewaterCrossingMap loadedMap, WhitewaterNightAtlas loadedAtlas, Canvas canvas)
        {
            map = loadedMap;
            atlas = loadedAtlas;
            stageCanvas = canvas;
            worldRoot = transform;
            whiteSprite = atlas.Get("white");
            flameFrames = atlas.Frames("flame");

            var grid = new GameObject("Whitewater grid", typeof(Grid));
            grid.transform.SetParent(worldRoot, false);
            groundMap = NewTilemap(grid.transform, "Whitewater ground", GroundOrder);
            overlayMap = NewTilemap(grid.transform, "Whitewater shore and fringe", OverlayOrder);
            farSpanRoot = new GameObject("Whitewater far span").transform;
            farSpanRoot.SetParent(grid.transform, false);
            farSpanMap = NewTilemap(farSpanRoot, "Whitewater far span deck", BridgeOrder);
            nearSpanMap = NewTilemap(grid.transform, "Whitewater near span deck", BridgeOrder);

            BuildGround();
            BuildCells(map.Data.overlays, overlayMap);
            BuildBridge();
            BuildProps();
            BuildMist();
            BuildLines();
            BuildLights();
            BuildLabels();
            BuildCamera();
            Sync();
        }

        // ---------------------------------------------------------------- tiles

        private Tilemap NewTilemap(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sortingOrder = order;
            renderer.mode = TilemapRenderer.Mode.Chunk;
            return go.GetComponent<Tilemap>();
        }

        private Tile TileFor(Sprite sprite)
        {
            if (sprite == null)
                return null;
            if (tileCache.TryGetValue(sprite.name, out Tile cached))
                return cached;
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = sprite.name;
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            createdTiles.Add(tile);
            tileCache[sprite.name] = tile;
            return tile;
        }

        // Animated groups start on frame 0; Update swaps every instance.
        private Tile AnimatedGroupTile(string group, Tilemap target)
        {
            IReadOnlyList<Sprite> frames = atlas.Group(group);
            if (frames == null || frames.Count == 0)
                return TileFor(atlas.Get(group));
            var tiles = new Tile[frames.Count];
            for (int i = 0; i < frames.Count; i++)
                tiles[i] = TileFor(frames[i]);
            bool registered = false;
            foreach (AnimatedTiles entry in animated)
                if (entry.Map == target && entry.Frames[0] == tiles[0])
                    registered = true;
            if (!registered)
                animated.Add(new AnimatedTiles { Map = target, Frames = tiles });
            return tiles[0];
        }

        private static bool IsAnimatedGroup(string name) =>
            name.StartsWith("water_", StringComparison.Ordinal) ||
            name.StartsWith("shore_", StringComparison.Ordinal) ||
            name.StartsWith("pontoon_", StringComparison.Ordinal);

        private void BuildGround()
        {
            var positions = new List<Vector3Int>(map.Width * map.Height);
            var tiles = new List<TileBase>(map.Width * map.Height);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    string group = WhitewaterCrossingMap.GroundGroup(map.GroundCode(x, y));
                    if (group == null)
                        continue;
                    Tile tile;
                    if (IsAnimatedGroup(group))
                        tile = AnimatedGroupTile(group, groundMap);
                    else
                    {
                        IReadOnlyList<Sprite> variants = atlas.Group(group);
                        tile = variants != null && variants.Count > 0
                            ? TileFor(variants[Mathf.Clamp(map.GroundVariant(x, y), 0, variants.Count - 1)])
                            : null;
                    }
                    if (tile == null)
                        continue;
                    positions.Add(new Vector3Int(x, y, 0));
                    tiles.Add(tile);
                }
            groundMap.SetTiles(positions.ToArray(), tiles.ToArray());
        }

        private void BuildCells(WhitewaterCellData[] cells, Tilemap target)
        {
            if (cells == null)
                return;
            var positions = new List<Vector3Int>(cells.Length);
            var tiles = new List<TileBase>(cells.Length);
            foreach (WhitewaterCellData cell in cells)
            {
                if (cell == null || string.IsNullOrEmpty(cell.t))
                    continue;
                Tile tile = IsAnimatedGroup(cell.t) ? AnimatedGroupTile(cell.t, target) : TileFor(atlas.Get(cell.t));
                if (tile == null)
                    continue;
                positions.Add(new Vector3Int(cell.x, cell.y, 0));
                tiles.Add(tile);
            }
            target.SetTiles(positions.ToArray(), tiles.ToArray());
        }

        private void BuildBridge()
        {
            WhitewaterCellData[] cells = map.Data.bridge_tiles;
            if (cells == null)
                return;
            var far = new List<WhitewaterCellData>();
            var near = new List<WhitewaterCellData>();
            foreach (WhitewaterCellData cell in cells)
                (cell.x < map.FarSpanSplitX ? far : near).Add(cell);
            BuildCells(far.ToArray(), farSpanMap);
            BuildCells(near.ToArray(), nearSpanMap);
        }

        // ---------------------------------------------------------------- sprites

        internal static int SortingOrderFor(float worldGroundY) =>
            -2000 - Mathf.RoundToInt(worldGroundY * 16f);

        private SpriteRenderer NewSprite(string name, Sprite sprite, Vector2 cellPoint)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = new Vector3(cellPoint.x, cellPoint.y, 0f);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortingOrderFor(cellPoint.y);
            return renderer;
        }

        private void BuildProps()
        {
            WhitewaterCellData[] props = map.Data.props;
            if (props == null)
                return;
            foreach (WhitewaterCellData prop in props)
            {
                Sprite sprite = prop != null ? atlas.Get(prop.t) : null;
                if (sprite == null)
                    continue;
                // The sprite pivot sits on the bottom-centre of its cell.
                var point = new Vector2(prop.x + 0.5f, prop.y);
                SpriteRenderer renderer = NewSprite("Whitewater prop " + prop.t, sprite, point);
                if (prop.t == "brazier" && flameFrames != null && flameFrames.Count > 0)
                {
                    SpriteRenderer fire = NewSprite("Whitewater brazier flame", flameFrames[0],
                        point + new Vector2(0f, 0.72f));
                    fire.sortingOrder = renderer.sortingOrder + 1;
                    Light2D light = NewPointLight(fire.transform, new Color(1f, 0.6f, 0.28f), 6.5f, 1.35f);
                    flames.Add(new Flame
                    {
                        Renderer = fire, Light = light, BaseIntensity = 1.35f,
                        Phase = (prop.x * 0.37f + prop.y * 0.71f) % 1f,
                    });
                }
                else if (prop.t == "lantern_post")
                {
                    var anchor = new GameObject("Whitewater lantern glow").transform;
                    anchor.SetParent(renderer.transform, false);
                    anchor.localPosition = new Vector3(0.2f, 1.55f, 0f);
                    NewPointLight(anchor, new Color(1f, 0.8f, 0.48f), 3.6f, 0.95f);
                }
            }
        }

        private void BuildMist()
        {
            IReadOnlyList<Sprite> banks = atlas.Group("mist");
            if (banks == null || banks.Count == 0)
                return;
            for (int i = 0; i < 9; i++)
            {
                float x = map.RiverX0 + 2f + (i * 7.3f) % (map.RiverX1 - map.RiverX0 - 4);
                float y = (i * 11.7f) % map.Height;
                SpriteRenderer bank = NewSprite("Whitewater river mist", banks[i % banks.Count], new Vector2(x, y));
                bank.sortingOrder = MistOrder;
                bank.color = new Color(1f, 1f, 1f, 0.55f);
                mist.Add(bank);
            }
        }

        private void BuildLines()
        {
            if (whiteSprite == null)
                return;
            mainCable = NewSprite("Whitewater main cable", whiteSprite, Vector2.zero);
            mainCable.color = new Color(0.55f, 0.44f, 0.29f);
            rescueLine = NewSprite("Whitewater thrown rescue line", whiteSprite, Vector2.zero);
            rescueLine.color = new Color(0.78f, 0.66f, 0.43f);
            rescueLine.gameObject.SetActive(false);
            safeLine = NewSprite("Whitewater evacuation safe line", whiteSprite, Vector2.zero);
            safeLine.gameObject.SetActive(false);
        }

        // Stretch the 4 px white sprite between two world cell points.
        private void StretchBetween(SpriteRenderer line, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 delta = to - from;
            float length = Mathf.Max(0.01f, delta.magnitude);
            float unit = whiteSprite.rect.width / whiteSprite.pixelsPerUnit;
            Transform t = line.transform;
            t.localPosition = new Vector3((from.x + to.x) * 0.5f, (from.y + to.y) * 0.5f, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            t.localScale = new Vector3(length / unit, thickness / unit, 1f);
            line.sortingOrder = SortingOrderFor(Mathf.Min(from.y, to.y)) + 2;
        }

        // ---------------------------------------------------------------- lights

        private Light2D NewPointLight(Transform parent, Color color, float radius, float intensity)
        {
            var go = new GameObject("Whitewater light", typeof(Light2D));
            go.transform.SetParent(parent, false);
            var light = go.GetComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightInnerRadius = radius * 0.12f;
            light.pointLightOuterRadius = radius;
            light.falloffIntensity = 0.72f;
            TargetAllSortingLayers(light);
            return light;
        }

        private void BuildLights()
        {
            // URP logs an error for two global lights on one layer. A world
            // still being torn down (deferred Destroy) may own the moon.
            foreach (Light2D existing in UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (existing == null || !existing.isActiveAndEnabled ||
                    existing.lightType != Light2D.LightType.Global)
                    continue;
                WhitewaterCrossingWorld owner = existing.GetComponentInParent<WhitewaterCrossingWorld>();
                if (owner != null && owner != this)
                    existing.gameObject.SetActive(false);   // a retiring S00 world
                else if (owner == null)
                    return;                                 // the scene already has its own global light
            }
            var moon = new GameObject("Whitewater moonlight", typeof(Light2D));
            moon.transform.SetParent(worldRoot, false);
            var global = moon.GetComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
            global.color = new Color(0.60f, 0.69f, 0.96f);
            global.intensity = 0.92f;
            TargetAllSortingLayers(global);
        }

        // Some URP versions start a code-created Light2D with no target
        // sorting layers. Light every layer the project defines; the world
        // only draws on Default, so this cannot reach unrelated UI.
        private static void TargetAllSortingLayers(Light2D light)
        {
            FieldInfo field = typeof(Light2D).GetField("m_ApplyToSortingLayers",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(int[]))
                return;
            SortingLayer[] layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++)
                ids[i] = layers[i].id;
            field.SetValue(light, ids);
        }

        // ---------------------------------------------------------------- labels

        private void BuildLabels()
        {
            var go = new GameObject("S00 Whitewater world labels", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(worldRoot, false);
            labelCanvas = go.GetComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.WorldSpace;
            labelCanvas.sortingOrder = LabelOrder;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(120f, 24f);
            rect.localScale = new Vector3(1f / 40f, 1f / 40f, 1f);
            // Rasterise glyphs at the pixel-perfect upscale, not 1:1.
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;
            go.SetActive(false);
        }

        private void SyncEscortLabel(Mirror evacuee)
        {
            if (labelCanvas == null)
                return;
            if (escortSource == null && evacuee != null && evacuee.Source != null)
            {
                Transform child = evacuee.Source.transform.Find("S00 evacuee escort status");
                escortSource = child != null ? child.GetComponent<Text>() : null;
            }
            bool show = escortSource != null && escortSource.isActiveAndEnabled &&
                evacuee != null && evacuee.Renderer != null && evacuee.Renderer.gameObject.activeSelf &&
                !string.IsNullOrEmpty(escortSource.text);
            if (escortSource != null)
                escortSource.canvasRenderer.cull = true;
            if (!show)
            {
                if (labelCanvas.gameObject.activeSelf)
                    labelCanvas.gameObject.SetActive(false);
                return;
            }
            if (escortLabel == null)
            {
                var textGo = new GameObject("S00 world escort status", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text));
                textGo.transform.SetParent(labelCanvas.transform, false);
                escortLabel = textGo.GetComponent<Text>();
                escortLabel.alignment = TextAnchor.MiddleCenter;
                escortLabel.raycastTarget = false;
                escortLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                var r = escortLabel.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
                var outline = textGo.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1f, -1f);
            }
            escortLabel.font = escortSource.font;
            escortLabel.fontSize = 14;
            escortLabel.text = escortSource.text;
            escortLabel.color = escortSource.color;
            Bounds bounds = evacuee.Renderer.bounds;
            labelCanvas.transform.position = new Vector3(bounds.center.x, bounds.max.y + 0.35f, 0f);
            if (!labelCanvas.gameObject.activeSelf)
                labelCanvas.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- camera

        private void BuildCamera()
        {
            cameraFocus = new GameObject("S00 Whitewater camera focus").transform;
            cameraFocus.SetParent(worldRoot, false);
            cameraFocus.localPosition = new Vector3(map.StageToWorld(Vector2.zero).x, map.StageToWorld(Vector2.zero).y, 0f);
            cameraFrame = new GameObject("S00 Whitewater camera bounds").transform;
            cameraFrame.SetParent(worldRoot, false);
            cameraFrame.localPosition = new Vector3(map.Width * 0.5f, map.Height * 0.5f, 0f);

            var cameraObject = new GameObject(CameraName, typeof(Camera));
            cameraObject.transform.SetParent(worldRoot, false);
            cameraObject.transform.localPosition = cameraFocus.localPosition + new Vector3(0f, 0f, -10f);
            worldCamera = cameraObject.GetComponent<Camera>();
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = SoundwellCameraRig.ReferenceHeight /
                (2f * SoundwellCameraRig.PixelsPerUnit);
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = new Color(0.02f, 0.03f, 0.05f);
            worldCamera.nearClipPlane = 0.1f;
            worldCamera.farClipPlane = 40f;
            Camera main = Camera.main;
            worldCamera.depth = main != null ? main.depth + 1f : 1f;

            cameraRig = cameraObject.AddComponent<SoundwellCameraRig>();
            cameraRig.InitializeForWorldMap(worldCamera, cameraFocus, cameraFrame,
                new Vector2(map.Width * 0.5f, map.Height * 0.5f));
            // A second brain may exist on the Bootstrap camera. Keep this
            // camera's vcam out of its way and out of its choice.
            if (cameraRig.VirtualCamera != null)
                cameraRig.VirtualCamera.Priority = 0;
            IsolateCinemachineChannel(cameraRig.VirtualCamera, cameraObject);
        }

        // Cinemachine channels are set by reflection so a renamed field in a
        // future package version degrades to the priority-only isolation.
        private static void IsolateCinemachineChannel(Component virtualCamera, GameObject cameraObject)
        {
            if (virtualCamera == null)
                return;
            Component brain = null;
            foreach (Component component in cameraObject.GetComponents<Component>())
                if (component != null && component.GetType().Name == "CinemachineBrain")
                    brain = component;
            if (brain == null)
                return;
            MemberInfo output = FindMember(virtualCamera.GetType(), "OutputChannel");
            MemberInfo mask = FindMember(brain.GetType(), "ChannelMask");
            Type outputType = MemberType(output);
            Type maskType = MemberType(mask);
            if (outputType == null || maskType == null || !outputType.IsEnum || !maskType.IsEnum)
                return;
            const int channel01 = 2;
            SetMember(virtualCamera, output, Enum.ToObject(outputType, channel01));
            SetMember(brain, mask, Enum.ToObject(maskType, channel01));
        }

        private static MemberInfo FindMember(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            return (MemberInfo)type.GetField(name, flags) ?? type.GetProperty(name, flags);
        }

        private static Type MemberType(MemberInfo member) =>
            member is FieldInfo f ? f.FieldType : member is PropertyInfo p && p.CanWrite ? p.PropertyType : null;

        private static void SetMember(object target, MemberInfo member, object value)
        {
            if (member is FieldInfo f) f.SetValue(target, value);
            else if (member is PropertyInfo p) p.SetValue(target, value);
        }

        /// <summary>
        /// Point the camera at its framing target now. Cinemachine does this
        /// every LateUpdate in play mode; evidence capture and edit-mode
        /// checks call it so the image matches the live framing.
        /// </summary>
        public void SnapCameraToFocus()
        {
            if (worldCamera == null || cameraRig == null)
                return;
            cameraRig.RefreshFraming();
            Transform target = cameraRig.FramingTarget;
            if (target == null)
                return;
            worldCamera.transform.position = new Vector3(target.position.x, target.position.y,
                target.position.z - 10f);
        }

        internal void SetDefenseFocus(Vector2? stagePoint)
        {
            defenseFocus = stagePoint.HasValue ? map.StageToWorld(stagePoint.Value) : (Vector2?)null;
            if (!defenseFocus.HasValue)
                cameraRig.SetWorldViewportReference(SoundwellCameraRig.ReferenceWidth,
                    SoundwellCameraRig.ReferenceHeight);
            Sync();
        }

        internal void ReserveDefenseBands(int width, int height, float hudPixels)
        {
            int usableHeight = Mathf.Max(1, height - 2 * (Mathf.CeilToInt(hudPixels) + 2));
            int horizontalScale = Mathf.Max(1, width / SoundwellCameraRig.ReferenceWidth);
            int scale = Mathf.Min(horizontalScale, Mathf.Max(1, usableHeight / 65));
            // Windowbox centers this integer-scaled rectangle on the actual
            // back buffer. Both HUD bands sit beyond that viewport.
            int referenceWidth = Mathf.Max(1, width / scale);
            int referenceHeight = Mathf.Min(SoundwellCameraRig.ReferenceHeight,
                Mathf.Max(1, usableHeight / scale));
            cameraRig.SetWorldViewportReference(referenceWidth, referenceHeight);
        }

        // ---------------------------------------------------------------- frame sync

        private void LateUpdate()
        {
            if (disposed)
                return;
            Sync();
            Animate(Time.unscaledTime);
        }

        /// <summary>Mirror the prelude's stage onto the world. Idempotent.</summary>
        public void Sync()
        {
            if (disposed || map == null)
                return;
            BindNewStageArt();
            Mirror evacuee = null;
            for (int i = mirrors.Count - 1; i >= 0; i--)
            {
                Mirror mirror = mirrors[i];
                if (mirror.Source == null)
                {
                    if (mirror.Renderer != null)
                        DestroyOwned(mirror.Renderer.gameObject);
                    mirrors.RemoveAt(i);
                    continue;
                }
                SyncMirror(mirror);
                if (mirror.IsEvacuee)
                    evacuee = mirror;
            }
            SyncStageStructures();
            SyncEscortLabel(evacuee);
            if (playerMirror != null && playerMirror.Renderer != null && cameraFocus != null)
            {
                Vector3 local = playerMirror.Renderer.transform.localPosition;
                float drop = prelude != null && prelude.Phase == 0 ? 0f : FocusDropBelowPlayer;
                Vector2 focus = defenseFocus ?? new Vector2(local.x, local.y - drop);
                cameraFocus.localPosition = new Vector3(focus.x, focus.y, 0f);
                if (playerLight != null)
                    playerLight.gameObject.SetActive(playerMirror.Renderer.gameObject.activeSelf);
            }
        }

        private void BindNewStageArt()
        {
            if (stageCanvas == null)
                return;
            Transform root = stageCanvas.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                var image = child.GetComponent<Image>();
                if (image == null || mirrorBySource.ContainsKey(image))
                    continue;
                if (replacedImages.Contains(image))
                {
                    image.canvasRenderer.cull = true;
                    continue;
                }
                if (ignoredImages.Contains(image))
                    continue;
                string name = child.gameObject.name;
                if (ReplacedStageArt.Contains(name))
                {
                    replacedImages.Add(image);
                    image.canvasRenderer.cull = true;
                    continue;
                }
                if (!IsMirrored(name))
                {
                    ignoredImages.Add(image);
                    continue;
                }
                var renderer = NewSprite("S00 world " + name, image.sprite, Vector2.zero);
                var mirror = new Mirror
                {
                    Source = image,
                    Renderer = renderer,
                    IsBoat = name == "S00 last boat",
                    IsHanQiao = name == "S00 Han Qiao in water",
                    IsEvacuee = name == "S00 last evacuee",
                };
                if (name.StartsWith("S00 encircling torch light", StringComparison.Ordinal))
                    mirror.Light = NewPointLight(renderer.transform, new Color(1f, 0.52f, 0.22f), 5f, 1.2f);
                else if (name.StartsWith("S00 far bank lantern", StringComparison.Ordinal))
                    mirror.Light = NewPointLight(renderer.transform, new Color(1f, 0.82f, 0.5f), 3.2f, 0.9f);
                if (name == "S00 player")
                {
                    playerMirror = mirror;
                    var lantern = new GameObject("S00 player lantern glow").transform;
                    lantern.SetParent(renderer.transform, false);
                    lantern.localPosition = new Vector3(0.25f, 0.6f, 0f);
                    playerLight = NewPointLight(lantern, new Color(1f, 0.84f, 0.56f), 3.4f, 0.85f);
                }
                mirrors.Add(mirror);
                mirrorBySource[image] = mirror;
            }
        }

        private static bool IsMirrored(string name)
        {
            foreach (string prefix in MirroredPrefixes)
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                    return true;
            return false;
        }

        private void SyncMirror(Mirror mirror)
        {
            Image source = mirror.Source;
            source.canvasRenderer.cull = true;
            SpriteRenderer renderer = mirror.Renderer;
            bool visible = source.isActiveAndEnabled && source.sprite != null && source.color.a > 0.001f;
            if (renderer.gameObject.activeSelf != visible)
                renderer.gameObject.SetActive(visible);
            if (!visible)
                return;
            if (renderer.sprite != source.sprite)
                renderer.sprite = source.sprite;
            renderer.color = source.color;
            RectTransform rect = source.rectTransform;
            renderer.flipX = rect.localScale.x < 0f;
            Vector2 ground = GroundPoint(mirror, rect.anchoredPosition);
            Sprite sprite = renderer.sprite;
            float ppu = sprite.pixelsPerUnit;
            // Feet on the ground point: offset by the sprite's own pivot.
            float offsetX = (sprite.pivot.x - sprite.rect.width * 0.5f) / ppu;
            float offsetY = sprite.pivot.y / ppu;
            if (renderer.flipX)
                offsetX = -offsetX;
            renderer.transform.localPosition = new Vector3(
                Snap(ground.x + offsetX), Snap(ground.y + offsetY), 0f);
            renderer.sortingOrder = SortingOrderFor(ground.y);
            if (mirror.IsBoat)
                renderer.sortingOrder = BridgeOrder + 1;
        }

        // The prologue's last boat sails east across the canvas. On the map
        // it is moored in open water north of the deck and leaves upstream,
        // so its stage x travel turns into northward travel. Han Qiao rides
        // with it once he is aboard (stage x past the boat's berth).
        private const float BoatBerthStageX = 295f;
        private const float HanQiaoAboardStageX = 290f;

        private Vector2 GroundPoint(Mirror mirror, Vector2 stage)
        {
            float px = map.StagePixelsPerCell;
            if (mirror.IsBoat && stage.x > BoatBerthStageX)
                return map.StageToWorld(new Vector2(BoatBerthStageX, stage.y)) +
                    new Vector2(0f, (stage.x - BoatBerthStageX) / px);
            if (mirror.IsHanQiao && stage.x > HanQiaoAboardStageX)
                return map.StageToWorld(new Vector2(HanQiaoAboardStageX, stage.y)) +
                    new Vector2(0f, (stage.x - HanQiaoAboardStageX) / px);
            return map.StageToWorld(stage);
        }

        private static float Snap(float value) => Mathf.Round(value * 16f) / 16f;

        private RectTransform StageRect(string name)
        {
            if (stageCanvas == null)
                return null;
            Transform child = stageCanvas.transform.Find(name);
            return child as RectTransform;
        }

        private void SyncStageStructures()
        {
            // The far span: intact, sinking with the stage art, or gone.
            RectTransform walkway = StageRect("S00 bridge walkway");
            RectTransform sinking = StageRect("S00 sinking far span");
            bool sinkingNow = sinking != null && sinking.gameObject.activeInHierarchy;
            bool collapsed = walkway != null &&
                walkway.anchoredPosition.x - walkway.sizeDelta.x * 0.5f > -300f;
            if (farSpanRoot != null)
            {
                float t = sinkingNow ? Mathf.Clamp01((12f - sinking.anchoredPosition.y) / 52f) : 0f;
                bool show = sinkingNow || !collapsed;
                if (farSpanRoot.gameObject.activeSelf != show)
                    farSpanRoot.gameObject.SetActive(show);
                farSpanRoot.localPosition = new Vector3(0f, -Snap(t * 0.8f), 0f);
                if (!Mathf.Approximately(t, lastFarSpanSink))
                {
                    lastFarSpanSink = t;
                    farSpanMap.color = new Color(1f - 0.5f * t, 1f - 0.45f * t, 1f - 0.3f * t, 1f - t);
                }
            }

            // The main cable follows the stage cable's extent, along the north rail.
            RectTransform cableRect = StageRect("S00 main cable");
            if (mainCable != null)
            {
                bool show = cableRect != null && cableRect.gameObject.activeInHierarchy;
                if (mainCable.gameObject.activeSelf != show)
                    mainCable.gameObject.SetActive(show);
                if (show)
                {
                    float half = cableRect.sizeDelta.x * 0.5f;
                    float y = map.StageToWorld(new Vector2(0f, 12f)).y + 2.75f;
                    Vector2 from = new Vector2(map.StageToWorld(new Vector2(cableRect.anchoredPosition.x - half, 0f)).x, y);
                    Vector2 to = new Vector2(map.StageToWorld(new Vector2(cableRect.anchoredPosition.x + half, 0f)).x, y);
                    StretchBetween(mainCable, from, to, 2f / 16f);
                }
            }

            // Shen Li's thrown line keeps the stage geometry (uniform scale).
            RectTransform lineRect = StageRect("S00 Shen Li thrown rescue line");
            if (rescueLine != null)
            {
                bool show = lineRect != null && lineRect.gameObject.activeInHierarchy;
                if (rescueLine.gameObject.activeSelf != show)
                    rescueLine.gameObject.SetActive(show);
                if (show)
                {
                    float angle = lineRect.localEulerAngles.z * Mathf.Deg2Rad;
                    Vector2 half = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (lineRect.sizeDelta.x * 0.5f);
                    StretchBetween(rescueLine, map.StageToWorld(lineRect.anchoredPosition - half),
                        map.StageToWorld(lineRect.anchoredPosition + half), 2f / 16f);
                }
            }

            // The green safe line becomes a painted band across the deck.
            RectTransform safeRect = StageRect("S00 evacuation safe line");
            if (safeLine != null)
            {
                Image safeImage = safeRect != null ? safeRect.GetComponent<Image>() : null;
                bool show = safeImage != null && safeImage.isActiveAndEnabled;
                if (safeLine.gameObject.activeSelf != show)
                    safeLine.gameObject.SetActive(show);
                if (show)
                {
                    Color c = safeImage.color;
                    safeLine.color = new Color(c.r, c.g, c.b, 0.6f);
                    Vector2 centre = map.StageToWorld(safeRect.anchoredPosition);
                    float unit = whiteSprite.rect.width / whiteSprite.pixelsPerUnit;
                    safeLine.transform.localPosition = new Vector3(Snap(centre.x), Snap(centre.y), 0f);
                    safeLine.transform.localRotation = Quaternion.identity;
                    safeLine.transform.localScale = new Vector3(
                        Mathf.Max(0.25f, safeRect.sizeDelta.x / map.StagePixelsPerCell) / unit,
                        4f / unit, 1f);
                    safeLine.sortingOrder = BridgeOrder + 2;
                }
            }
        }

        private void Animate(float time)
        {
            int frame = Mathf.FloorToInt(time * WaterFramesPerSecond) & 3;
            if (frame != waterFrame)
            {
                foreach (AnimatedTiles entry in animated)
                {
                    if (entry.Map == null || entry.Frames.Length < 2)
                        continue;
                    int from = waterFrame < 0 ? 0 : waterFrame % entry.Frames.Length;
                    int to = frame % entry.Frames.Length;
                    if (from != to && entry.Frames[from] != null && entry.Frames[to] != null)
                        entry.Map.SwapTile(entry.Frames[from], entry.Frames[to]);
                }
                waterFrame = frame;
            }
            if (flameFrames != null && flameFrames.Count > 0)
                foreach (Flame flame in flames)
                {
                    if (flame.Renderer == null)
                        continue;
                    int f = Mathf.FloorToInt((time + flame.Phase) * FlameFramesPerSecond) % flameFrames.Count;
                    flame.Renderer.sprite = flameFrames[f];
                    if (flame.Light != null)
                        flame.Light.intensity = flame.BaseIntensity *
                            (0.82f + 0.3f * Mathf.PerlinNoise(time * 3.1f, flame.Phase * 17f));
                }
            for (int i = 0; i < mist.Count; i++)
            {
                SpriteRenderer bank = mist[i];
                if (bank == null)
                    continue;
                Vector3 p = bank.transform.localPosition;
                float y = p.y - 0.35f * Time.unscaledDeltaTime;
                if (y < -2f)
                    y += map.Height + 4f;
                bank.transform.localPosition = new Vector3(p.x, y, 0f);
            }
        }

        // ---------------------------------------------------------------- teardown

        private void OnDestroy() => Dispose();

        /// <summary>
        /// Release runtime tiles and sprites and restore the flat stage.
        /// Called from OnDestroy; edit-mode callers must call it before
        /// DestroyImmediate, because OnDestroy does not run there.
        /// </summary>
        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            // Show the flat stage again if the world goes away first.
            foreach (Mirror mirror in mirrors)
                if (mirror.Source != null)
                    mirror.Source.canvasRenderer.cull = false;
            if (stageCanvas != null)
                foreach (string name in ReplacedStageArt)
                {
                    Transform child = stageCanvas.transform.Find(name);
                    Image image = child != null ? child.GetComponent<Image>() : null;
                    if (image != null)
                        image.canvasRenderer.cull = false;
                }
            if (escortSource != null)
                escortSource.canvasRenderer.cull = false;
            cameraRig?.Dispose();
            foreach (Tile tile in createdTiles)
                DestroyOwned(tile);
            createdTiles.Clear();
            tileCache.Clear();
            atlas?.Dispose();
            atlas = null;
        }

        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
