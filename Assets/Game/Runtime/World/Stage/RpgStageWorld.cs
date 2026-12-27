using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// A story scene's playable region as a real 2D world: a generated tile
    /// map (RpgStageMap + RpgStageAtlas), y-sorted lit props, URP 2D light
    /// and the shared Cinemachine / Pixel Perfect camera rig.
    ///
    /// Presentation only. The story scene keeps its phases, input, reach
    /// checks and facts in its own stage coordinates (canvas pixels). Each
    /// frame this component mirrors the scene's stage actors onto world
    /// sprites through RpgStageMap.StageToWorld and culls their flat canvas
    /// copies; dialogue, choices and HUD stay on the UGUI canvas. It never
    /// writes the scene's state. Subclasses name the art to replace or
    /// mirror and add scene-specific structures.
    /// </summary>
    public abstract class RpgStageWorld : MonoBehaviour
    {
        // Far from the Bootstrap origin so the entry camera never sees it.
        public static readonly Vector3 WorldOrigin = new Vector3(1024f, 0f, 0f);
        private static readonly List<RpgStageWorld> LiveWorlds = new List<RpgStageWorld>(2);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            LiveWorlds.Clear();
        }

        // M10: Profiler markers for the per-frame stage mirror and animation.
        // LateUpdate contains Sync (stage -> world mirror, SyncScene) and
        // Animate (water/flame frames, then the subclass AnimateScene).
        internal static readonly ProfilerMarker LateUpdateMarker =
            new ProfilerMarker("Rpg.RpgStageWorld.LateUpdate");
        internal static readonly ProfilerMarker SyncMarker =
            new ProfilerMarker("Rpg.RpgStageWorld.Sync");
        internal static readonly ProfilerMarker AnimateMarker =
            new ProfilerMarker("Rpg.RpgStageWorld.Animate");

        protected const int GroundOrder = -4000;
        protected const int OverlayOrder = -3990;
        protected const int MistOrder = -3980;
        protected const int BridgeOrder = -3970;
        protected const int LabelOrder = 0;
        private const float WaterFramesPerSecond = 4f;
        private const float FlameFramesPerSecond = 9f;

        protected sealed class StageMirror
        {
            public string Name;
            public Image Source;
            public SpriteRenderer Renderer;
            public Light2D Light;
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

        private RpgStageMap map;
        private RpgStageAtlas atlas;
        private Transform stageRoot;
        private Transform worldRoot;
        private Camera worldCamera;
        // M3: one camera draws the game. While this world is up the
        // Bootstrap camera renders nothing; Dispose gives its view back.
        private Camera silencedMainCamera;
        private int silencedMainMask;
        private RpgCameraRig cameraRig;
        private Transform cameraFocus;
        private Transform cameraFrame;
        private Tilemap groundMap;
        private Tilemap overlayMap;
        private Tilemap farSpanMap;
        private Tilemap nearSpanMap;
        private Transform farSpanRoot;
        private Light2D playerLight;
        private IReadOnlyList<Sprite> flameFrames;
        private readonly List<Tile> createdTiles = new List<Tile>();
        private readonly Dictionary<string, Tile> tileCache = new Dictionary<string, Tile>(StringComparer.Ordinal);
        private readonly List<AnimatedTiles> animated = new List<AnimatedTiles>();
        private readonly List<Flame> flames = new List<Flame>();
        private readonly List<StageMirror> mirrors = new List<StageMirror>();
        private readonly Dictionary<Image, StageMirror> mirrorBySource = new Dictionary<Image, StageMirror>();
        private readonly HashSet<Image> replacedImages = new HashSet<Image>();
        private readonly HashSet<Image> ignoredImages = new HashSet<Image>();
        private readonly List<AudioClip> ambienceClips = new List<AudioClip>();
        private GameObject ambienceHost;
        private int waterFrame = -1;
        private StageMirror playerMirror;
        private Light2D globalLight;
        private float? sceneFocusDrop;
        private int scenePortraitContentWidth;
        private int battlePortraitContentWidth;
        private float sceneFocusShift;
        private bool disposed;

        public RpgStageMap Map => map;

        // Cells a standing story character fills: the walker goes round them.
        private readonly HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();

        /// <summary>Mark a map cell as filled by a standing character (the walker goes round it).</summary>
        protected void Occupy(Vector2Int cell) => occupiedCells.Add(cell);

        /// <summary>Free a map cell a standing character has left (the walker may cross it again).</summary>
        protected void Vacate(Vector2Int cell) => occupiedCells.Remove(cell);

        /// <summary>Whether a standing character fills this map cell.</summary>
        public bool IsOccupied(Vector2Int cell) => occupiedCells.Contains(cell);

        /// <summary>
        /// Whether the walker may stand at this stage point: the map's walk
        /// mask, minus the cells standing characters fill.
        /// </summary>
        public bool IsWalkableStage(Vector2 stage)
        {
            if (map == null)
                return false;
            Vector2 world = map.StageToWorld(stage);
            return map.IsWalkableSurface(world) &&
                (occupiedCells.Count == 0 ||
                 !occupiedCells.Contains(new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y))));
        }
        /// <summary>The Bootstrap camera this world silenced, if any (tests).</summary>
        public Camera SilencedMainCamera => silencedMainCamera;

        public Camera WorldCamera => worldCamera;

        // The stage cameras are already known at attach/disposal. Presentation
        // overlays can ask for the visible world without allocating a fresh
        // scene search on every poll.
        public static RpgStageWorld FindVisibleWorld()
        {
            RpgStageWorld front = null;
            foreach (RpgStageWorld world in LiveWorlds)
            {
                if (world == null || !world.isActiveAndEnabled || world.IsDisposed || world.WorldRoot == null ||
                    !world.WorldRoot.gameObject.activeInHierarchy || world.WorldCamera == null ||
                    !world.WorldCamera.isActiveAndEnabled || world.WorldCamera.cullingMask == 0)
                    continue;

                if (front == null || world.WorldCamera.depth >= front.WorldCamera.depth)
                    front = world;
            }

            return front;
        }
        public RpgCameraRig CameraRig => cameraRig;
        public Transform WorldRoot => worldRoot;
        public Transform CameraFocus => cameraFocus;
        // Keep the established composition during battle lunges. The player
        // sprite and its light still move, and the rig still handles resizes.
        internal bool HoldBattleFocus { get; set; }
        public Tilemap GroundTilemap => groundMap;
        public Tilemap FarSpanTilemap => farSpanMap;
        public Tilemap NearSpanTilemap => nearSpanMap;
        public int MirrorCount => mirrors.Count;
        public bool IsDisposed => disposed;
        /// <summary>True while a story scene plays over this world (see FrameForScene).</summary>
        public bool HostsScene => sceneFocusDrop.HasValue && !disposed;
        public Vector3 PlayerWorldPosition =>
            playerMirror != null && playerMirror.Renderer != null
                ? playerMirror.Renderer.transform.position : Vector3.zero;

        internal RpgStageAtlas Atlas => atlas;

        /// <summary>True when this world presents the stage art under the given canvas.</summary>
        public bool Presents(Canvas canvas) =>
            canvas != null && stageRoot != null && !disposed &&
            (stageRoot == canvas.transform || stageRoot.IsChildOf(canvas.transform));
        protected Transform StageRoot => stageRoot;
        protected Transform FarSpanRoot => farSpanRoot;
        protected IReadOnlyList<StageMirror> Mirrors => mirrors;

        // ---------------------------------------------------------------- scene configuration

        /// <summary>Prefix for world objects, e.g. "Whitewater".</summary>
        protected abstract string ObjectPrefix { get; }
        /// <summary>Prefix for world copies of stage actors, e.g. "S00 world ".</summary>
        protected abstract string MirrorPrefix { get; }
        protected abstract string CameraName { get; }
        /// <summary>Stage art the world replaces outright (no sprite copy).</summary>
        protected abstract ICollection<string> ReplacedStageArt { get; }
        protected abstract bool IsMirrored(string stageName);
        protected abstract string PlayerStageName { get; }
        protected abstract Color GlobalLightColor { get; }
        protected abstract float GlobalLightIntensity { get; }
        protected virtual Color BackgroundColor => new Color(0.02f, 0.03f, 0.05f);
        /// <summary>Keep the player above the bottom dialogue band of the canvas.</summary>
        protected virtual float FocusDropBelowPlayer => 1.4f;
        /// <summary>Bridge columns west of this x go to the far-span tilemap.</summary>
        protected virtual int FarSpanSplitX => int.MinValue;
        protected virtual bool PlayerCarriesLantern => false;
        /// <summary>Animated fire and lantern lights on map props (night scenes).</summary>
        protected virtual bool PropsCastLight => false;

        protected virtual void BuildScene() { }
        protected virtual void OnMirrorBound(StageMirror mirror) { }
        protected virtual void SyncScene() { }
        protected virtual void AnimateScene(float time) { }
        protected virtual void DisposeScene() { }

        /// <summary>Stage point (canvas pixels) to the world ground point under this actor.</summary>
        protected virtual Vector2 GroundPoint(StageMirror mirror, Vector2 stage) => map.StageToWorld(stage);

        protected virtual int SortingOrderFor(StageMirror mirror, Vector2 ground) => SortingOrderFor(ground.y);

        // ---------------------------------------------------------------- construction

        /// <summary>
        /// Build a world of type T under owner. Returns null (and leaves the
        /// flat canvas presentation untouched) if the generated assets are
        /// missing, so the story scene always keeps working.
        /// </summary>
        protected static T AttachWorld<T>(Component owner, Transform stage, string rootName,
            string mapPath, string texturePath, string atlasPath) where T : RpgStageWorld
        {
            if (owner == null)
                return null;
            RpgStageMap loadedMap = RpgStageMap.Load(mapPath);
            RpgStageAtlas loadedAtlas = loadedMap != null ? RpgStageAtlas.Load(texturePath, atlasPath) : null;
            if (loadedMap == null || loadedAtlas == null)
            {
                Debug.LogWarning(rootName + ": world assets are missing; the scene keeps its flat stage.");
                loadedAtlas?.Dispose();
                return null;
            }
            var root = new GameObject(rootName);
            root.transform.SetPositionAndRotation(WorldOrigin, Quaternion.identity);
            // Keep world scale 1 under any parent.
            root.transform.SetParent(owner.transform, true);
            var world = root.AddComponent<T>();
            try
            {
                world.Build(loadedMap, loadedAtlas, stage);
            }
            catch
            {
                // Destroy is deferred in play mode; never Sync a half-built world.
                world.enabled = false;
                world.Dispose();
                DestroyOwned(root);
                throw;
            }
            LiveWorlds.Add(world);
            return world;
        }

        private void Build(RpgStageMap loadedMap, RpgStageAtlas loadedAtlas, Transform stage)
        {
            map = loadedMap;
            atlas = loadedAtlas;
            stageRoot = stage;
            worldRoot = transform;
            flameFrames = atlas.Frames("flame");

            var grid = new GameObject(ObjectPrefix + " grid", typeof(Grid));
            grid.transform.SetParent(worldRoot, false);
            groundMap = NewTilemap(grid.transform, ObjectPrefix + " ground", GroundOrder);
            overlayMap = NewTilemap(grid.transform, ObjectPrefix + " shore and fringe", OverlayOrder);
            farSpanRoot = new GameObject(ObjectPrefix + " far span").transform;
            farSpanRoot.SetParent(grid.transform, false);
            farSpanMap = NewTilemap(farSpanRoot, ObjectPrefix + " far span deck", BridgeOrder);
            nearSpanMap = NewTilemap(grid.transform, ObjectPrefix + " near span deck", BridgeOrder);

            BuildGround();
            BuildCells(map.Data.overlays, overlayMap);
            BuildBridge();
            BuildProps();
            BuildLights();
            BuildScene();
            BuildCamera();
            Sync();
        }

        // ---------------------------------------------------------------- tiles

        protected static Tilemap NewTilemap(Transform parent, string name, int order)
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

        // Animated groups start on frame 0; Animate swaps every instance.
        protected Tile AnimatedGroupTile(string group, Tilemap target)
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
                    string group = RpgStageMap.GroundGroup(map.GroundCode(x, y));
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

        private void BuildCells(RpgStageCellData[] cells, Tilemap target)
        {
            if (cells == null)
                return;
            var positions = new List<Vector3Int>(cells.Length);
            var tiles = new List<TileBase>(cells.Length);
            foreach (RpgStageCellData cell in cells)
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
            RpgStageCellData[] cells = map.Data.bridge_tiles;
            if (cells == null)
                return;
            var far = new List<RpgStageCellData>();
            var near = new List<RpgStageCellData>();
            int split = FarSpanSplitX;
            foreach (RpgStageCellData cell in cells)
                if (cell != null)
                    (cell.x < split ? far : near).Add(cell);
            BuildCells(far.ToArray(), farSpanMap);
            BuildCells(near.ToArray(), nearSpanMap);
        }

        // ---------------------------------------------------------------- sprites

        internal static int SortingOrderFor(float worldGroundY) =>
            -2000 - Mathf.RoundToInt(worldGroundY * 16f);

        protected SpriteRenderer NewSprite(string name, Sprite sprite, Vector2 cellPoint)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = new Vector3(cellPoint.x, cellPoint.y, 0f);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortingOrderFor(cellPoint.y);
            return renderer;
        }

        /// <summary>Place a sprite so its pivot-defined feet sit on a world ground point.</summary>
        protected static void PlaceOnGround(SpriteRenderer renderer, Vector2 ground)
        {
            Sprite sprite = renderer.sprite;
            if (sprite == null)
                return;
            float ppu = sprite.pixelsPerUnit;
            float offsetX = (sprite.pivot.x - sprite.rect.width * 0.5f) / ppu;
            float offsetY = sprite.pivot.y / ppu;
            if (renderer.flipX)
                offsetX = -offsetX;
            renderer.transform.localPosition = new Vector3(
                Snap(ground.x + offsetX), Snap(ground.y + offsetY), 0f);
        }

        private void BuildProps()
        {
            RpgStageCellData[] props = map.Data.props;
            if (props == null)
                return;
            foreach (RpgStageCellData prop in props)
            {
                Sprite sprite = prop != null ? atlas.Get(prop.t) : null;
                if (sprite == null)
                    continue;
                // The sprite pivot sits on the bottom-centre of its cell.
                var point = new Vector2(prop.x + 0.5f, prop.y);
                SpriteRenderer renderer = NewSprite(ObjectPrefix + " prop " + prop.t, sprite, point);
                if (!PropsCastLight)
                    continue;
                if (prop.t == "brazier" && flameFrames != null && flameFrames.Count > 0)
                {
                    SpriteRenderer fire = NewSprite(ObjectPrefix + " brazier flame", flameFrames[0],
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
                    var anchor = new GameObject(ObjectPrefix + " lantern glow").transform;
                    anchor.SetParent(renderer.transform, false);
                    anchor.localPosition = new Vector3(0.2f, 1.55f, 0f);
                    NewPointLight(anchor, new Color(1f, 0.8f, 0.48f), 3.6f, 0.7f);
                }
            }
        }

        // ---------------------------------------------------------------- ambience

        /// <summary>
        /// Loop a procedural ambience clip in this world (routed through the
        /// SFX bus, so mute applies). The world owns and releases the clip.
        /// </summary>
        protected AudioSource AddAmbience(AudioClip clip, float volume)
        {
            if (clip == null)
                return null;
            ambienceClips.Add(clip);
            if (ambienceHost == null)
            {
                ambienceHost = new GameObject(ObjectPrefix + " ambience");
                ambienceHost.transform.SetParent(worldRoot, false);
            }
            return RpgAmbience.Play(ambienceHost, clip, volume);
        }

        public int AmbienceLoopCount => ambienceClips.Count;

        // ---------------------------------------------------------------- lights

        protected Light2D NewPointLight(Transform parent, Color color, float radius, float intensity)
        {
            // Build the light switched off and switch it on once it is in
            // place: a Light2D works out its shape, bounds and target layers
            // when it wakes, and one woken at the origin as the default
            // light type kept those until its next LateUpdate (a capture or
            // the first frame after a time-of-day change showed the town's
            // lanterns without any glow).
            var go = new GameObject(ObjectPrefix + " light");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightInnerRadius = radius * 0.12f;
            light.pointLightOuterRadius = radius;
            light.falloffIntensity = 0.72f;
            TargetAllSortingLayers(light);
            go.SetActive(true);
            RefreshLight(light);
            return light;
        }

        private void BuildLights()
        {
            // URP logs an error for two global lights on one layer. A world
            // still being torn down (deferred Destroy) may own the last one.
            // The stand-in that lit the moment between two places goes first:
            // this place brings its own sky.
            RpgLiveWorldStreetlampLight2DOverhaul.RetireAmbientStandIns(false);
            foreach (Light2D existing in UnityEngine.Object.FindObjectsByType<Light2D>())
            {
                if (existing == null || !existing.isActiveAndEnabled ||
                    existing.lightType != Light2D.LightType.Global)
                    continue;
                RpgStageWorld owner = existing.GetComponentInParent<RpgStageWorld>();
                if (owner != null && owner != this)
                    existing.gameObject.SetActive(false);   // a retiring stage world
                else if (owner == null)
                    return;                                 // the scene already has its own global light
            }
            var sky = new GameObject(ObjectPrefix + " global light", typeof(Light2D));
            sky.transform.SetParent(worldRoot, false);
            var global = sky.GetComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
            global.color = GlobalLightColor;
            global.intensity = GlobalLightIntensity;
            TargetAllSortingLayers(global);
            globalLight = global;
        }

        /// <summary>The world's own global light (null when the scene already lit itself).</summary>
        public Light2D GlobalLight => globalLight;

        /// <summary>
        /// Re-apply GlobalLightColor, GlobalLightIntensity and BackgroundColor
        /// after a subclass changed them (e.g. a time of day). A scene that
        /// brought its own global light keeps it.
        /// </summary>
        protected void RefreshEnvironment()
        {
            if (disposed)
                return;
            if (globalLight != null)
            {
                globalLight.color = GlobalLightColor;
                globalLight.intensity = GlobalLightIntensity;
            }
            if (worldCamera != null)
                worldCamera.backgroundColor = BackgroundColor;
        }

        // Bring a light's mesh and bounds up to date now instead of at its
        // next LateUpdate (URP keeps that update internal).
        private static readonly MethodInfo LightLateUpdate = typeof(Light2D).GetMethod("LateUpdate",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        internal static void RefreshLight(Light2D light)
        {
            if (light == null || !light.isActiveAndEnabled || LightLateUpdate == null ||
                LightLateUpdate.GetParameters().Length != 0)
                return;
            LightLateUpdate.Invoke(light, null);
        }

        /// <summary>Bring every live light under this world up to date (captures, tests).</summary>
        public void RefreshLights()
        {
            if (worldRoot == null)
                return;
            foreach (Light2D light in worldRoot.GetComponentsInChildren<Light2D>())
                RefreshLight(light);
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

        // ---------------------------------------------------------------- camera

        protected virtual bool FillPortraitWorldCamera => false;

        private void BuildCamera()
        {
            cameraFocus = new GameObject(ObjectPrefix + " camera focus").transform;
            cameraFocus.SetParent(worldRoot, false);
            Vector2 start = map.StageToWorld(Vector2.zero);
            cameraFocus.localPosition = new Vector3(start.x, start.y, 0f);
            cameraFrame = new GameObject(ObjectPrefix + " camera bounds").transform;
            cameraFrame.SetParent(worldRoot, false);
            cameraFrame.localPosition = new Vector3(map.Width * 0.5f, map.Height * 0.5f, 0f);

            var cameraObject = new GameObject(CameraName, typeof(Camera));
            cameraObject.transform.SetParent(worldRoot, false);
            cameraObject.transform.localPosition = cameraFocus.localPosition + new Vector3(0f, 0f, -10f);
            worldCamera = cameraObject.GetComponent<Camera>();
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = RpgCameraRig.ReferenceHeight /
                (2f * RpgCameraRig.PixelsPerUnit);
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = BackgroundColor;
            worldCamera.nearClipPlane = 0.1f;
            worldCamera.farClipPlane = 40f;
            Camera main = Camera.main;
            worldCamera.depth = main != null ? main.depth + 1f : 1f;
            if (main != null && main != worldCamera)
            {
                silencedMainCamera = main;
                silencedMainMask = main.cullingMask;
                main.cullingMask = 0;
            }

            cameraRig = cameraObject.AddComponent<RpgCameraRig>();
            cameraRig.InitializeForWorldMap(worldCamera, cameraFocus, cameraFrame,
                new Vector2(map.Width * 0.5f, map.Height * 0.5f), FillPortraitWorldCamera);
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

        /// <summary>
        /// Frame the player for a story scene that plays over this world:
        /// the camera centre sits focusDrop world units below the player so
        /// the player stays in the free band above the scene's dialogue box,
        /// and focusShiftX world units to the right of the player (negative:
        /// left) so the people the scene is about stay clear of a choice
        /// column. A positive portrait content width fits that many art pixels
        /// without changing landscape zoom. Null restores the world's own framing.
        /// </summary>
        public void FrameForScene(float? focusDrop, float focusShiftX = 0f, int portraitContentWidth = 0)
        {
            if (disposed)
                return;
            sceneFocusDrop = focusDrop.HasValue && !float.IsNaN(focusDrop.Value) &&
                !float.IsInfinity(focusDrop.Value) ? focusDrop : null;
            sceneFocusShift = sceneFocusDrop.HasValue && !float.IsNaN(focusShiftX) &&
                !float.IsInfinity(focusShiftX) ? focusShiftX : 0f;
            scenePortraitContentWidth = sceneFocusDrop.HasValue ? Mathf.Max(0, portraitContentWidth) : 0;
            if (cameraRig != null && battlePortraitContentWidth <= 0)
                cameraRig.SetPortraitContentWidth(scenePortraitContentWidth);
            Sync();
        }

        /// <summary>
        /// Frames a battle on a portrait screen: the world fills the screen at
        /// the largest whole zoom that still shows contentWidth art pixels,
        /// with the camera moved focusShift world units from the player so
        /// the fight sits in the screen's open middle. Zero width restores the
        /// world's own framing. Callers set this only while the screen is
        /// portrait; landscape screens keep their own framing either way (the
        /// 320x180 view at a whole zoom, plus the extra world of a wider or
        /// taller screen).
        /// </summary>
        public void FramePortraitBattle(int contentWidth, Vector2 focusShift = default)
        {
            if (disposed || cameraRig == null)
                return;
            bool wasFraming = battlePortraitContentWidth > 0;
            battlePortraitContentWidth = Mathf.Clamp(contentWidth, 0, RpgCameraRig.ReferenceWidth);
            bool framing = battlePortraitContentWidth > 0;
            if (!framing && !wasFraming)
                return;
            bool finite = !float.IsNaN(focusShift.x) && !float.IsInfinity(focusShift.x) &&
                !float.IsNaN(focusShift.y) && !float.IsInfinity(focusShift.y);
            cameraRig.SetFillPortrait(framing || FillPortraitWorldCamera);
            // Battle framing budgets for an authored width; use that same pixel zoom for
            // the virtual lens so Pixel Perfect cannot round back to a tighter landscape lens.
            cameraRig.SetPortraitContentWidth(framing ? battlePortraitContentWidth : scenePortraitContentWidth,
                matchLensToZoom: framing);
            cameraRig.SetFramingBias(framing && finite ? focusShift : Vector2.zero);
            Sync();
        }

        /// <summary>The portrait battle content width in art pixels (0 when not framing a battle).</summary>
        public int PortraitBattleContentWidth => disposed ? 0 : battlePortraitContentWidth;

        /// <summary>Horizontal camera offset from the player while a scene plays (world units).</summary>
        public float SceneFocusShift => HostsScene ? sceneFocusShift : 0f;

        /// <summary>
        /// Cut the camera to its framing target now, without the follow
        /// damping gliding across the map (after the player is moved, e.g.
        /// back from another place in the same world).
        /// </summary>
        public void CutCameraToFocus()
        {
            if (disposed)
                return;
            Sync();
            SnapCameraToFocus();
            // Cinemachine damps from its previous state; drop it so the next
            // frame starts at the new target. Set by reflection, like the
            // channel isolation, so a renamed member only loses the cut.
            Component virtualCamera = cameraRig != null ? cameraRig.VirtualCamera : null;
            if (virtualCamera == null)
                return;
            PropertyInfo valid = virtualCamera.GetType().GetProperty("PreviousStateIsValid",
                BindingFlags.Instance | BindingFlags.Public);
            if (valid != null && valid.CanWrite && valid.PropertyType == typeof(bool))
                valid.SetValue(virtualCamera, false);
        }

        // ---------------------------------------------------------------- frame sync

        private void LateUpdate()
        {
            if (disposed)
                return;
            using (LateUpdateMarker.Auto())
            {
                Sync();
                Animate(Time.unscaledTime);
            }
        }

        /// <summary>Mirror the scene's stage onto the world. Idempotent.</summary>
        public void Sync()
        {
            using (SyncMarker.Auto())
                SyncCore();
        }

        private void SyncCore()
        {
            if (disposed || map == null)
                return;
            BindNewStageArt();
            for (int i = mirrors.Count - 1; i >= 0; i--)
            {
                StageMirror mirror = mirrors[i];
                if (mirror.Source == null)
                {
                    if (mirror.Renderer != null)
                        DestroyOwned(mirror.Renderer.gameObject);
                    mirrors.RemoveAt(i);
                    continue;
                }
                SyncMirror(mirror);
            }
            SyncScene();
            if (playerMirror != null && playerMirror.Renderer != null && cameraFocus != null)
            {
                Vector3 local = playerMirror.Renderer.transform.localPosition;
                float drop = sceneFocusDrop ?? FocusDropBelowPlayer;
                float shift = sceneFocusDrop.HasValue ? sceneFocusShift : 0f;
                if (!HoldBattleFocus)
                    cameraFocus.localPosition = new Vector3(local.x + shift, local.y - drop, 0f);
                if (playerLight != null)
                    playerLight.gameObject.SetActive(playerMirror.Renderer.gameObject.activeSelf);
            }
        }

        private void BindNewStageArt()
        {
            if (stageRoot == null)
                return;
            for (int i = 0; i < stageRoot.childCount; i++)
            {
                Transform child = stageRoot.GetChild(i);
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
                var mirror = new StageMirror
                {
                    Name = name,
                    Source = image,
                    Renderer = NewSprite(MirrorPrefix + name, image.sprite, Vector2.zero),
                };
                if (name == PlayerStageName)
                {
                    playerMirror = mirror;
                    if (PlayerCarriesLantern)
                    {
                        var lantern = new GameObject(ObjectPrefix + " player lantern glow").transform;
                        lantern.SetParent(mirror.Renderer.transform, false);
                        lantern.localPosition = new Vector3(0.25f, 0.6f, 0f);
                        playerLight = NewPointLight(lantern, new Color(1f, 0.84f, 0.56f), 3.4f, 0.85f);
                    }
                }
                OnMirrorBound(mirror);
                mirrors.Add(mirror);
                mirrorBySource[image] = mirror;
            }
        }

        private void SyncMirror(StageMirror mirror)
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
            PlaceOnGround(renderer, ground);
            renderer.sortingOrder = SortingOrderFor(mirror, ground);
        }

        protected static float Snap(float value) => Mathf.Round(value * 16f) / 16f;

        protected RectTransform StageRect(string name)
        {
            if (stageRoot == null)
                return null;
            return stageRoot.Find(name) as RectTransform;
        }

        private void Animate(float time)
        {
            using (AnimateMarker.Auto())
                AnimateCore(time);
        }

        private void AnimateCore(float time)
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
            AnimateScene(time);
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
            LiveWorlds.Remove(this);
            // Show the flat stage again if the world goes away first.
            foreach (StageMirror mirror in mirrors)
                if (mirror.Source != null)
                    mirror.Source.canvasRenderer.cull = false;
            foreach (Image image in replacedImages)
                if (image != null)
                    image.canvasRenderer.cull = false;
            DisposeScene();
            if (ambienceHost != null)
                foreach (AudioSource source in ambienceHost.GetComponents<AudioSource>())
                    if (source != null)
                        source.Stop();
            foreach (AudioClip clip in ambienceClips)
                DestroyOwned(clip);
            ambienceClips.Clear();
            cameraRig?.Dispose();
            if (silencedMainCamera != null && silencedMainCamera.cullingMask == 0)
                silencedMainCamera.cullingMask = silencedMainMask;
            silencedMainCamera = null;
            foreach (Tile tile in createdTiles)
                DestroyOwned(tile);
            createdTiles.Clear();
            tileCache.Clear();
            atlas?.Dispose();
            atlas = null;
        }

        protected static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
