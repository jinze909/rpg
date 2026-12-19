using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace Rpg.Runtime
{
    /// <summary>The light over Linchao: M00 and M01 are day; M02 runs on into dusk and night.</summary>
    public enum LinchaoTimeOfDay
    {
        Day,
        Dusk,
        Night
    }

    /// <summary>
    /// M00 Memorial Day in Linchao as a sunlit harbor town: the memorial
    /// plaza with the stele, statue and small stage, market stalls, rows of
    /// townhouses, the quay and the sea, and a festival crowd. The player
    /// roams the plaza freely (the walk mask comes from the map); the scene
    /// logic in M00MemorialSquare keeps every phase and reach check.
    ///
    /// The town can also be shown at dusk or at night (SetTimeOfDay): the
    /// sky light dims and cools, the lanterns on the lantern poles and
    /// strings and the windows of the houses are lit with real point lights,
    /// and the festival crowd thins out and then goes home. Day, the
    /// default, builds exactly the sunlit town M00 and M01 use.
    ///
    /// Weeks later (M08) the festival is over (SetFestivalOver): only the
    /// stall-keepers and a few passers-by are about, so the plaza reads as
    /// an ordinary working day. The default keeps the festival.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LinchaoSquareWorld : RpgStageWorld
    {
        public const string RootName = "M00 Linchao square world";
        public const string WorldCameraName = "M00 Linchao world camera";

        // M10: Profiler markers. AnimateScene runs every frame (inside
        // Rpg.RpgStageWorld.Animate); the decorative window batch builds queued
        // Light2D objects; SetTimeOfDay rebuilds lights, environment and ambience.
        internal static readonly ProfilerMarker AnimateSceneMarker =
            new ProfilerMarker("Rpg.LinchaoSquareWorld.AnimateScene");
        internal static readonly ProfilerMarker DecorativeWindowBatchMarker =
            new ProfilerMarker("Rpg.LinchaoSquareWorld.BuildDecorativeWindowBatch");
        internal static readonly ProfilerMarker SetTimeOfDayMarker =
            new ProfilerMarker("Rpg.LinchaoSquareWorld.SetTimeOfDay");

        // The two walkable coastal districts on the authored Linchao map.
        private static readonly Vector2 FishingBreezeCentre = new Vector2(112.5f, 17.5f);
        private static readonly Vector2 HeadlandBreezeCentre = new Vector2(177.5f, 24.5f);
        private const float CoastalBreezeReachSquared = 49f;
        // Draw over the world, but below the walking UI (95) and story canvases.
        private const int CoastalBreezeOrder = 94;
        private RpgCoastalSeaBreezePetalsDirector coastalBreeze;
        private bool breezeRequested;
        private float breezeWidth, breezeHeight;

        private const string Stone = "M00 memorial stone";
        private const string Statue = "M00 memorial statue";
        private const string Xiaodou = "M00 Xiaodou in oversized uniform";

        private static readonly HashSet<string> Replaced = new HashSet<string>(StringComparer.Ordinal)
        {
            "M00 daylight harbor sky", "M00 distant harbor water", "M00 memorial square paving",
            "M00 small stage",
        };

        private static readonly HashSet<string> MirroredNames = new HashSet<string>(StringComparer.Ordinal)
        {
            Stone, Statue, Xiaodou, "M00 old woman wiping Hao Lie’s name",
            "M00 blue-cuffed watcher left", "M00 blue-cuffed watcher right", "M00 player",
        };

        // The stele and statue stand on the map's plinth; the stage actor
        // stands on the platform and is drawn in front of it.
        private static readonly Vector2 StoneGround = new Vector2(50.5f, 22.55f);
        private static readonly Vector2 StatueGround = new Vector2(51.95f, 23.7f);
        private const float OnStageLift = 0.45f;
        private const float OnStageSortY = 21.9f;

        private sealed class Townsperson
        {
            public SpriteRenderer Renderer;
            public float Phase;
            public bool Facing;
            public bool Vendor;
        }

        private sealed class Resident
        {
            public string Marker;
            public SpriteRenderer Renderer;
            public Vector2Int Cell;
        }

        private sealed class TownLight
        {
            public Light2D Light;
            public bool Lantern;
            public float Phase;
        }

        // Linchao's atlas has lantern poles and lantern strings (not the
        // night maps' lantern_post or brazier), so the town lights its own.
        private const string LanternPole = "lantern_pole";
        private const string LanternString = "lantern_string";
        private static readonly HashSet<string> Buildings = new HashSet<string>(StringComparer.Ordinal)
        {
            "house_a", "house_b", "house_c", "house_d", "han_house", "jiang_house", "warehouse",
        };
        private static readonly Color LanternColor = new Color(1f, 0.58f, 0.34f);
        private static readonly Color WindowColor = new Color(1f, 0.8f, 0.5f);

        private readonly List<Townsperson> crowd = new List<Townsperson>();
        private readonly List<Resident> residents = new List<Resident>();
        private readonly List<TownLight> townLights = new List<TownLight>();
        private const int DecorativeWindowLightsPerFrame = 6;
        private readonly Queue<RpgStageCellData> pendingWindowLights = new Queue<RpgStageCellData>();
        private LinchaoTimeOfDay timeOfDay = LinchaoTimeOfDay.Day;
        private bool festivalOver;
        private bool townLightsBuilt;

        protected override string ObjectPrefix => "Linchao";
        protected override string MirrorPrefix => "M00 world ";
        protected override string CameraName => WorldCameraName;
        protected override ICollection<string> ReplacedStageArt => Replaced;
        protected override string PlayerStageName => "M00 player";
        protected override Color GlobalLightColor => LightColorAt(timeOfDay);
        protected override float GlobalLightIntensity => LightIntensityAt(timeOfDay);
        protected override Color BackgroundColor => SkyColorAt(timeOfDay);
        // M00 keeps its title and narration plates at the top and the objective
        // footer at the bottom: frame the player in the free band between them.
        protected override float FocusDropBelowPlayer => -0.9f;

        protected override bool IsMirrored(string stageName) => MirroredNames.Contains(stageName);

        public int TownspersonCount => crowd.Count;
        /// <summary>Festival-goers and vendors still out at this time of day.</summary>
        public int VisibleTownspersonCount
        {
            get
            {
                int count = 0;
                foreach (Townsperson person in crowd)
                    if (person.Renderer != null && person.Renderer.enabled)
                        count++;
                return count;
            }
        }
        protected override bool FillPortraitWorldCamera => true;

        /// <summary>False (the default) on the memorial-day festival; true on an ordinary day.</summary>
        public bool FestivalOver => festivalOver;

        /// <summary>Townspeople out by day once the festival is over: the stall-keepers and a few passers-by.</summary>
        public int OrdinaryDayTownspersonCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < crowd.Count; i++)
                    if (IsOut(i, crowd[i].Vendor, LinchaoTimeOfDay.Day, true))
                        count++;
                return count;
            }
        }

        /// <summary>
        /// Whether the townsperson at this place in the crowd is out: all by
        /// day, every other one at dusk, none at night. Once the festival is
        /// over only the vendors and every fourth festival-goer are about at
        /// all, so the same light gives a thinner, everyday town.
        /// </summary>
        internal static bool IsOut(int position, bool vendor, LinchaoTimeOfDay time, bool festivalOver)
        {
            bool byLight = time == LinchaoTimeOfDay.Day || (time == LinchaoTimeOfDay.Dusk && position % 2 == 0);
            return byLight && (!festivalOver || vendor || position % 4 == 0);
        }

        /// <summary>
        /// End (or restore) the festival: on an ordinary day the festival-goers
        /// stay home. Changes nothing else; the light stays as it is.
        /// </summary>
        public void SetFestivalOver(bool value)
        {
            if (IsDisposed)
                return;
            festivalOver = value;
            RefreshCrowd();
        }

        private void RefreshCrowd()
        {
            for (int i = 0; i < crowd.Count; i++)
                if (crowd[i].Renderer != null)
                    crowd[i].Renderer.enabled = IsOut(i, crowd[i].Vendor, timeOfDay, festivalOver);
        }

        public LinchaoTimeOfDay TimeOfDay => timeOfDay;
        /// <summary>Lit lantern lights (poles and strings) at this time of day.</summary>
        public int LanternLightCount => CountLit(true);
        /// <summary>Lit window lights at this time of day.</summary>
        public int WindowLightCount => CountLit(false);
        public int ResidentCount => residents.Count;

        /// <summary>Build the town for a live M00 square; null keeps the flat stage.</summary>
        public static LinchaoSquareWorld Attach(Component owner, Transform authoredView) =>
            AttachWorld<LinchaoSquareWorld>(owner, authoredView, RootName,
                RpgStageMap.LinchaoSquarePath, RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);

        /// <summary>Build the town at a time of day; null keeps the flat stage.</summary>
        public static LinchaoSquareWorld Attach(Component owner, Transform authoredView, LinchaoTimeOfDay timeOfDay)
        {
            LinchaoSquareWorld world = Attach(owner, authoredView);
            if (world != null)
                world.SetTimeOfDay(timeOfDay);
            return world;
        }

        // Day is the sunlit festival town; dusk is warm and low; night is
        // cool moonlight, carried by lanterns and lit windows.
        public static Color LightColorAt(LinchaoTimeOfDay time) =>
            time == LinchaoTimeOfDay.Night ? new Color(0.52f, 0.6f, 0.9f)
            : time == LinchaoTimeOfDay.Dusk ? new Color(1f, 0.74f, 0.6f)
            : new Color(1f, 0.95f, 0.86f);

        public static float LightIntensityAt(LinchaoTimeOfDay time) =>
            time == LinchaoTimeOfDay.Night ? 0.4f : time == LinchaoTimeOfDay.Dusk ? 0.7f : 1f;

        public static Color SkyColorAt(LinchaoTimeOfDay time) =>
            time == LinchaoTimeOfDay.Night ? new Color(0.03f, 0.05f, 0.1f)
            : time == LinchaoTimeOfDay.Dusk ? new Color(0.3f, 0.22f, 0.3f)
            : new Color(0.36f, 0.56f, 0.72f);

        /// <summary>
        /// Change the light over the town: the sky light and background, the
        /// lantern and window lights (built the first time the town is not
        /// in daylight) and how many of the festival crowd are still out.
        /// </summary>
        public void SetTimeOfDay(LinchaoTimeOfDay value)
        {
            if (IsDisposed || !Enum.IsDefined(typeof(LinchaoTimeOfDay), value))
                return;
            using (SetTimeOfDayMarker.Auto())
            {
                timeOfDay = value;
                if (value != LinchaoTimeOfDay.Day && !townLightsBuilt)
                    BuildTownLights();
                RefreshEnvironment();
                RefreshAmbience();
                RefreshWarehouseLanterns(value == LinchaoTimeOfDay.Night);
                foreach (TownLight light in townLights)
                {
                    if (light.Light == null)
                        continue;
                    bool lit = value != LinchaoTimeOfDay.Day;
                    if (light.Light.gameObject.activeSelf != lit)
                        light.Light.gameObject.SetActive(lit);
                    light.Light.intensity = BaseIntensity(light);
                    RefreshLight(light.Light);
                }
                RefreshCrowd();
            }
        }

        private Transform warehouseLanterns;

        private void RefreshWarehouseLanterns(bool lit)
        {
            if (warehouseLanterns == null && lit && WorldRoot != null && GroundTilemap != null &&
                Map != null && Map.TryGetMarker("warehouse_door", out Vector2Int dock))
            {
                var stageGroup = new GameObject("Linchao warehouse floating lanterns");
                stageGroup.layer = WorldRoot.gameObject.layer;
                warehouseLanterns = stageGroup.transform;
                warehouseLanterns.SetParent(WorldRoot, false);
                var waterRenderer = GroundTilemap.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>();
                if (waterRenderer != null)
                {
                    for (int offset = -3; offset <= 3; offset += 3)
                    {
                        var cell = new Vector2Int(dock.x + offset, dock.y - 4);
                        // Retain a water-only buffer for the complete animated
                        // footprint and its reflection, not the tilemap's bounds.
                        bool openWater = true;
                        for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            openWater &= Map.IsWater(cell.x + dx, cell.y + dy) &&
                                !Map.IsBridge(cell.x + dx, cell.y + dy);
                        if (!openWater)
                            continue;

                        var socket = new GameObject($"Warehouse water lantern {cell.x},{cell.y}");
                        socket.layer = stageGroup.layer;
                        socket.transform.SetParent(warehouseLanterns, false);
                        socket.transform.position = GroundTilemap.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
                        var bounds = new Bounds(socket.transform.position, new Vector3(1.3f, 0.9f, 0f));
                        if (!RpgLiveHarborLanternFloatAndGlowOverhaul.AttachLanternPool(
                                socket.transform, bounds, waterRenderer.sortingLayerID, waterRenderer.sortingOrder + 2, 1))
                            continue;
                        var animator = socket.GetComponentInChildren<RpgLiveHarborLanternZoneAnimator>();
                        animator.StageOwned = true;
                        foreach (var child in animator.GetComponentsInChildren<Transform>())
                            child.gameObject.layer = stageGroup.layer;
                    }
                }
            }

            if (warehouseLanterns != null)
                warehouseLanterns.gameObject.SetActive(lit);
        }

        // The festival harbor by day; after dark the quiet night harbor takes
        // over (both loops are built in the world's ambience host; the night
        // one only when the light first leaves day).
        public const float DayAmbienceVolume = 0.28f;
        public const float NightAmbienceVolume = 0.26f;
        private AudioSource harborDay;
        private AudioSource harborNight;

        /// <summary>The current volume of the day and night harbor loops (tests).</summary>
        public float HarborDayVolume => harborDay != null ? harborDay.volume : 0f;
        public float HarborNightVolume => harborNight != null ? harborNight.volume : 0f;

        private void RefreshAmbience()
        {
            if (harborNight == null && timeOfDay != LinchaoTimeOfDay.Day)
                harborNight = AddAmbience(RpgAmbience.HarborNight(2402), 0f);
            float night;
            switch (timeOfDay)
            {
                case LinchaoTimeOfDay.Night: night = 1f; break;
                case LinchaoTimeOfDay.Dusk: night = 0.45f; break;
                default: night = 0f; break;
            }
            if (harborDay != null)
                harborDay.volume = DayAmbienceVolume * (1f - night);
            if (harborNight != null)
                harborNight.volume = NightAmbienceVolume * night;
        }

        private int CountLit(bool lantern)
        {
            int count = 0;
            foreach (TownLight light in townLights)
                if (light.Lantern == lantern && light.Light != null && light.Light.gameObject.activeInHierarchy)
                    count++;
            return count;
        }

        private float BaseIntensity(TownLight light)
        {
            bool night = timeOfDay == LinchaoTimeOfDay.Night;
            return light.Lantern ? (night ? 1.25f : 0.85f) : (night ? 0.95f : 0.55f);
        }

        // Story doors and lanterns light immediately. Queue decorative windows
        // rather than creating the whole town's Light2D objects in one frame.
        // Built lights are reused on later transitions; daylight pauses the queue.
        private void BuildTownLights()
        {
            townLightsBuilt = true;
            RpgStageCellData[] props = Map.Data.props;
            if (props == null)
                return;
            var doors = new List<Vector2Int>();
            if (Map.Data.markers != null)
                foreach (RpgStageMarkerData marker in Map.Data.markers)
                    if (marker != null && marker.name != null &&
                        marker.name.EndsWith("_door", StringComparison.Ordinal))
                        doors.Add(new Vector2Int(marker.x, marker.y));
            foreach (RpgStageCellData prop in props)
            {
                if (prop == null || prop.t == null)
                    continue;
                if (prop.t == LanternPole)
                    AddTownLight(prop, new Vector2(0f, 2.2f), LanternColor, 3.4f, true);
                else if (prop.t == LanternString)
                    AddTownLight(prop, new Vector2(0f, 1.75f), LanternColor, 3.8f, true);
                else if (Buildings.Contains(prop.t))
                {
                    if (HasDoor(prop, doors))
                        AddWindowLight(prop);
                    else if ((prop.x * 7 + prop.y * 11) % 5 < 3)
                        pendingWindowLights.Enqueue(prop);
                }
            }
        }

        private void AddWindowLight(RpgStageCellData prop) =>
            AddTownLight(prop, new Vector2(0.25f, 1.3f), WindowColor,
                prop.t == "warehouse" ? 3.6f : 3f, false);

        private void BuildDecorativeWindowBatch()
        {
            if (timeOfDay == LinchaoTimeOfDay.Day || pendingWindowLights.Count == 0)
                return;
            using (DecorativeWindowBatchMarker.Auto())
                for (int i = 0; i < DecorativeWindowLightsPerFrame && pendingWindowLights.Count > 0; i++)
                    AddWindowLight(pendingWindowLights.Dequeue());
        }

        private static bool HasDoor(RpgStageCellData building, List<Vector2Int> doors)
        {
            foreach (Vector2Int door in doors)
                if (door.y == building.y - 1 && Mathf.Abs(door.x - building.x) <= 2)
                    return true;
            return false;
        }

        private void AddTownLight(RpgStageCellData prop, Vector2 offset, Color color, float radius, bool lantern)
        {
            var anchor = new GameObject(ObjectPrefix + (lantern ? " lantern glow" : " window glow")).transform;
            anchor.SetParent(WorldRoot, false);
            anchor.localPosition = new Vector3(prop.x + 0.5f + offset.x, prop.y + offset.y, 0f);
            Light2D light = NewPointLight(anchor, color, radius, 1f);
            var entry = new TownLight { Light = light, Lantern = lantern, Phase = (prop.x * 0.61f + prop.y * 0.37f) % 1f };
            light.intensity = BaseIntensity(entry);
            townLights.Add(entry);
        }

        /// <summary>
        /// Put a townsperson the story needs at a map marker (e.g. the old
        /// bridge keeper on the ferry warehouse step). Residents are not part
        /// of the festival crowd and stay out at every time of day.
        /// </summary>
        public bool AddResident(string marker, Sprite sprite, Color tint, bool faceLeft) =>
            AddResident(marker, 0, marker, sprite, tint, faceLeft);

        /// <summary>
        /// Put a story character a few cells beside a marker (e.g. Han Qiao
        /// at his office door, left of where the player stands), keyed by
        /// its own name so it never collides with a resident at the marker.
        /// </summary>
        public bool AddResident(string marker, int cellsRight, string key, Sprite sprite, Color tint, bool faceLeft)
        {
            if (IsDisposed || sprite == null || string.IsNullOrEmpty(marker) || string.IsNullOrEmpty(key) ||
                HasResidentAt(key) || Map == null || !Map.TryGetMarker(marker, out Vector2Int cell))
                return false;
            PlaceResident(new Vector2Int(cell.x + cellsRight, cell.y), key, sprite, tint, faceLeft);
            return true;
        }

        /// <summary>
        /// Put a townsperson on a map cell, keyed by name (e.g. the boatmen
        /// round the dock notice board in the M08 morning). False on a
        /// cell outside the map or a key already standing.
        /// </summary>
        public bool AddResidentAtCell(Vector2Int cell, string key, Sprite sprite, Color tint, bool faceLeft)
        {
            if (IsDisposed || sprite == null || string.IsNullOrEmpty(key) || HasResidentAt(key) ||
                Map == null || !Map.InBounds(cell.x, cell.y))
                return false;
            PlaceResident(cell, key, sprite, tint, faceLeft);
            return true;
        }

        private void PlaceResident(Vector2Int cell, string key, Sprite sprite, Color tint, bool faceLeft)
        {
            var ground = new Vector2(cell.x + 0.5f, cell.y + 0.3f);
            // The player walks round a townsperson, not through them.
            Occupy(cell);
            SpriteRenderer renderer = NewSprite("Linchao resident " + key, sprite, ground);
            renderer.color = tint;
            renderer.flipX = faceLeft;
            PlaceOnGround(renderer, ground);
            renderer.sortingOrder = SortingOrderFor(ground.y);
            residents.Add(new Resident { Marker = key, Renderer = renderer, Cell = cell });
        }

        /// <summary>
        /// Send a resident away (e.g. Shen Li getting up from the quay steps):
        /// the sprite goes and the walker may cross the cell again. False when
        /// nobody stands under that key.
        /// </summary>
        public bool RemoveResident(string key)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                Resident resident = residents[i];
                if (resident.Marker != key)
                    continue;
                residents.RemoveAt(i);
                Vacate(resident.Cell);
                if (resident.Renderer != null)
                    DestroyOwned(resident.Renderer.gameObject);
                return true;
            }
            return false;
        }

        // ------------------------------------------------ speech bubble
        // While a dialogue page has a townsperson speaking, a small pixel
        // speech bubble floats over their head (RpgDialoguePager.
        // LineShown) with the tone of the line: talking dots, '!', '?' or a
        // trailing-off '…'. It pops in when the line changes and bobs a
        // pixel while they talk; narration or the scene closing takes it away.
        private SpriteRenderer speechBubble;
        private static readonly Dictionary<char, Sprite> bubbleSprites = new Dictionary<char, Sprite>();
        private float bubbleShownAt = -1f;
        private Vector3 bubbleAnchor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            bubbleSprites.Clear();
        }

        /// <summary>The resident a speech bubble is over (null when nobody speaks).</summary>
        public string SpeakingKey { get; private set; }
        /// <summary>The emote the bubble shows (see <see cref="SpeechMood"/>).</summary>
        public char SpeakingMood { get; private set; } = SpeechMood.Talking;
        public SpriteRenderer SpeechBubble => speechBubble;

        private void OnLineShown(string speaker, char mood)
        {
            if (IsDisposed)
            {
                RpgDialoguePager.LineShown -= OnLineShown;
                return;
            }
            ShowSpeaking(LinchaoDoorCast.ResidentKeyFor(speaker), mood);
        }

        /// <summary>Put the speech bubble over this resident (null or unknown: hide it).</summary>
        public void ShowSpeaking(string key) => ShowSpeaking(key, SpeechMood.Talking);

        /// <summary>Put a speech bubble with this emote over the resident (null or unknown: hide it).</summary>
        public void ShowSpeaking(string key, char mood)
        {
            SpriteRenderer who = key != null && !IsDisposed ? ResidentAt(key) : null;
            SpeakingKey = who != null ? key : null;
            if (who == null)
            {
                if (speechBubble != null)
                    speechBubble.gameObject.SetActive(false);
                return;
            }
            SpeakingMood = BubbleFaces.ContainsKey(mood) ? mood : SpeechMood.Talking;
            if (speechBubble == null)
                speechBubble = NewSprite("Linchao speech bubble", BubbleSprite(SpeakingMood), Vector2.zero);
            speechBubble.sprite = BubbleSprite(SpeakingMood);
            Bounds body = who.bounds;
            bubbleAnchor = new Vector3(body.center.x + 0.35f, body.max.y + 0.4f, who.transform.position.z);
            speechBubble.transform.position = bubbleAnchor;
            speechBubble.transform.localScale = Vector3.one;
            speechBubble.sortingOrder = who.sortingOrder + 2;
            speechBubble.gameObject.SetActive(true);
            bubbleShownAt = -1f;
        }

        // Pop in over a tenth of a second, then bob one pixel while talking
        // (a silence holds still).
        private void AnimateBubble(float time)
        {
            if (speechBubble == null || !speechBubble.gameObject.activeSelf)
                return;
            if (bubbleShownAt < 0f)
                bubbleShownAt = time;
            float age = time - bubbleShownAt;
            float pop = age < 0.12f ? Mathf.Lerp(0.6f, 1f, age / 0.12f) : 1f;
            speechBubble.transform.localScale = new Vector3(pop, pop, 1f);
            float bob = SpeakingMood == SpeechMood.Silence || Mathf.Repeat(age, 0.8f) < 0.4f ? 0f : 1f / 16f;
            speechBubble.transform.position = bubbleAnchor + new Vector3(0f, bob, 0f);
        }

        // 12 x 10 pixels at 16 PPU: a white bubble with a dark outline and a
        // tail at the bottom left pointing at the speaker; the middle five
        // rows show the emote.
        private static readonly Dictionary<char, string[]> BubbleFaces = new Dictionary<char, string[]>
        {
            { SpeechMood.Talking, new[] { "..........", "..........", "..o..o..o.", "..........", ".........." } },
            { SpeechMood.Exclaim, new[] { "....oo....", "....oo....", "....oo....", "..........", "....oo...." } },
            { SpeechMood.Question, new[] { "...oooo...", "......oo..", "....oo....", "..........", "....oo...." } },
            { SpeechMood.Silence, new[] { "..........", "..........", "..........", "..o..o..o.", ".........." } },
        };

        private static Sprite BubbleSprite(char mood)
        {
            if (!BubbleFaces.ContainsKey(mood))
                mood = SpeechMood.Talking;
            if (bubbleSprites.TryGetValue(mood, out Sprite cached) && cached != null)
                return cached;
            string[] face = BubbleFaces[mood];
            string[] rows =
            {
                " ########## ",
                "#" + face[0] + "#",
                "#" + face[1] + "#",
                "#" + face[2] + "#",
                "#" + face[3] + "#",
                "#" + face[4] + "#",
                " ###.###### ",
                "   #.#      ",
                "   ##       ",
                "            ",
            };
            var texture = new Texture2D(12, rows.Length, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Linchao speech bubble " + mood,
                hideFlags = HideFlags.DontSave,
            };
            var ink = new Color32(28, 30, 36, 255);
            var accent = new Color32(170, 58, 40, 255);
            var paper = new Color32(246, 240, 226, 255);
            var clear = new Color32(0, 0, 0, 0);
            Color32 mark = mood == SpeechMood.Exclaim ? accent : ink;
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < 12; x++)
                {
                    char c = rows[rows.Length - 1 - y][x];
                    texture.SetPixel(x, y, c == '#' ? (Color)ink : c == 'o' ? (Color)mark :
                        c == '.' ? (Color)paper : (Color)clear);
                }
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 12, rows.Length), new Vector2(0.25f, 0f), 16f);
            sprite.name = "Linchao speech bubble";
            sprite.hideFlags = HideFlags.DontSave;
            bubbleSprites[mood] = sprite;
            return sprite;
        }

        public bool HasResidentAt(string marker)
        {
            foreach (Resident resident in residents)
                if (resident.Marker == marker && resident.Renderer != null)
                    return true;
            return false;
        }

        /// <summary>The world sprite of the resident at a marker (null when there is none).</summary>
        public SpriteRenderer ResidentAt(string marker)
        {
            foreach (Resident resident in residents)
                if (resident.Marker == marker && resident.Renderer != null)
                    return resident.Renderer;
            return null;
        }

        public SpriteRenderer XiaodouStageActor
        {
            get
            {
                if (IsDisposed) return null;
                foreach (StageMirror mirror in Mirrors)
                    if (mirror.Name == Xiaodou)
                        return mirror.Renderer;
                return null;
            }
        }

        protected override Vector2 GroundPoint(StageMirror mirror, Vector2 stage)
        {
            if (mirror.Name == Stone)
                return StoneGround;
            if (mirror.Name == Statue)
                return StatueGround;
            Vector2 ground = Map.StageToWorld(stage);
            if (mirror.Name == Xiaodou)
                ground.y += OnStageLift;
            return ground;
        }

        protected override int SortingOrderFor(StageMirror mirror, Vector2 ground) =>
            mirror.Name == Xiaodou ? SortingOrderFor(OnStageSortY) : SortingOrderFor(ground.y);

        protected override void BuildScene()
        {
            RpgDialoguePager.LineShown -= OnLineShown;
            RpgDialoguePager.LineShown += OnLineShown;
            // Waves on the quay and a sea breeze over the festival.
            harborDay = AddAmbience(RpgAmbience.HarborDay(2401), DayAmbienceVolume);
            BuildSouthernWaterBackdrop();
            BuildCrowd();
        }

        // The authored map ends in deep water. A portrait shot at Qi Que's
        // warehouse sees below that edge, so continue the same animated sea on
        // a separate, noncolliding renderer. Do not expand the gameplay map.
        private void BuildSouthernWaterBackdrop()
        {
            const int depth = 16;
            const string water = "water_deep";
            if (Map.Width <= 0 || RpgStageMap.GroundGroup(Map.GroundCode(0, 0)) != water)
                return;
            for (int x = 1; x < Map.Width; x++)
                if (RpgStageMap.GroundGroup(Map.GroundCode(x, 0)) != water)
                    return;

            Tilemap backdrop = NewTilemap(GroundTilemap.transform.parent,
                ObjectPrefix + " south sea backdrop", GroundOrder - 1);
            Tile tile = AnimatedGroupTile(water, backdrop);
            if (tile == null)
                return;

            var tiles = new TileBase[Map.Width * depth];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = tile;
            backdrop.SetTilesBlock(new BoundsInt(0, -depth, 0, Map.Width, depth, 1), tiles);
        }

        // Festival-goers and vendors at the map's crowd and vendor markers,
        // drawn from the game's own character art with small tints so the
        // plaza reads as busy without new character sheets.
        private void BuildCrowd()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                return;
            Sprite[] people =
            {
                art.SeranLetterCarrier, art.HarborRepairer, art.WhitewaterRetreatCook, art.OuterHarborFisher,
                art.M03VeteranNetMender, art.WhitewaterYoungShieldBearer, art.RescueRiggerIdle,
                art.M03VeteranTidalGuide, art.HarborRepairer, art.SeranLetterCarrier,
                art.OuterHarborFisher, art.WhitewaterRetreatCook,
            };
            Color[] tints =
            {
                Color.white, new Color(1f, 0.86f, 0.78f), new Color(0.84f, 0.9f, 1f), Color.white,
                new Color(1f, 0.96f, 0.82f), new Color(0.95f, 0.85f, 0.95f), Color.white,
                new Color(0.86f, 1f, 0.9f), new Color(1f, 0.84f, 0.84f), Color.white,
                new Color(0.88f, 0.92f, 1f), new Color(1f, 0.93f, 0.84f),
            };
            for (int i = 0; i < people.Length; i++)
                AddTownsperson("crowd_" + (i + 1), people[i], tints[i], i, false);
            AddTownsperson("vendor_1", art.MiningFamilySaltVendor, Color.white, 20, true);
            AddTownsperson("vendor_2", art.OuterHarborFisher, new Color(0.9f, 0.95f, 1f), 21, true);
            AddTownsperson("vendor_3", art.HarborRepairer, new Color(1f, 0.9f, 0.8f), 22, true);
        }

        private void AddTownsperson(string marker, Sprite sprite, Color tint, int index, bool vendor)
        {
            if (sprite == null || !Map.TryGetMarker(marker, out Vector2Int cell))
                return;
            var ground = new Vector2(cell.x + 0.5f + ((index * 37) % 5 - 2) * 0.08f, cell.y + 0.3f);
            SpriteRenderer renderer = NewSprite("Linchao townsperson " + marker, sprite, ground);
            renderer.color = tint;
            renderer.flipX = index % 2 == 1;
            PlaceOnGround(renderer, ground);
            renderer.sortingOrder = SortingOrderFor(ground.y);
            crowd.Add(new Townsperson { Renderer = renderer, Phase = index * 1.37f, Facing = renderer.flipX, Vendor = vendor });
        }

        internal void TickCoastalBreeze(float deltaTime, float width, float height)
        {
            if (IsDisposed)
                return;

            // Story scenes retain the town backdrop, but not this foreground effect.
            if (HostsScene)
            {
                if (breezeRequested || (coastalBreeze != null && coastalBreeze.IsVisible))
                    coastalBreeze.Hide(immediate: true);
                breezeRequested = false;
                return;
            }

            Vector2 position = WorldRoot.InverseTransformPoint(PlayerWorldPosition);
            bool nearWater = (position - FishingBreezeCentre).sqrMagnitude <= CoastalBreezeReachSquared ||
                             (position - HeadlandBreezeCentre).sqrMagnitude <= CoastalBreezeReachSquared;
            if (nearWater)
            {
                if (coastalBreeze == null)
                    coastalBreeze = new RpgCoastalSeaBreezePetalsDirector(transform, CoastalBreezeOrder);
                if (breezeWidth != width || breezeHeight != height)
                {
                    breezeWidth = width;
                    breezeHeight = height;
                    coastalBreeze.ApplyViewportAspect(width, height);
                }
                if (!breezeRequested)
                    coastalBreeze.Show(RpgSeaBreezePreset.HarborSaltSpray, 0.55f);
            }
            else if (breezeRequested)
                coastalBreeze.Hide();

            breezeRequested = nearWater;
            if (coastalBreeze != null && coastalBreeze.RootObject.activeSelf)
                coastalBreeze.Step(deltaTime);
        }

        protected override void DisposeScene()
        {
            coastalBreeze?.Dispose();
            coastalBreeze = null;
            breezeRequested = false;
        }

        // Festival-goers glance around now and then; lanterns sway a little.
        protected override void AnimateScene(float time)
        {
            using (AnimateSceneMarker.Auto())
            {
                BuildDecorativeWindowBatch();
                AnimateBubble(time);
                TickCoastalBreeze(Time.unscaledDeltaTime, Screen.width, Screen.height);
                if (timeOfDay != LinchaoTimeOfDay.Day)
                    foreach (TownLight light in townLights)
                        if (light.Lantern && light.Light != null)
                            light.Light.intensity = BaseIntensity(light) *
                                (0.9f + 0.16f * Mathf.PerlinNoise(time * 1.7f, light.Phase * 11f));
                foreach (Townsperson person in crowd)
                {
                    if (person.Renderer == null)
                        continue;
                    bool look = Mathf.Repeat(time * 0.23f + person.Phase, 1f) < 0.18f;
                    bool flip = look ? !person.Facing : person.Facing;
                    if (person.Renderer.flipX != flip)
                        person.Renderer.flipX = flip;
                }
            }
        }
    }
}
