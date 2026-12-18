using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen world-space quest objective waypoint beacon:
    /// 11x13 bobbing antique-gold diamond compass pin and 18x10 expanding ground
    /// pulse ring rendered via pooled URP 2D SpriteRenderers with FilterMode.Point
    /// and 1/16 world-unit pixel quantization. Dormant until a waypoint is pinned.
    /// </summary>
    public sealed class RpgLiveQuestWaypointBeaconOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const float PulseCycleSeconds = 1.6f;
        // Leave the tile's actor silhouette clear even at the bottom of the bob.
        // The pulse and target remain centered on the original ground tile.
        private const float PinLiftAboveGround = 1.4f;
        private const int SortingOrderRing = 110;
        private const int SortingOrderPin = 126;

        private static RpgLiveQuestWaypointBeaconOverhaul s_instance;
        private static Texture2D s_pinTexture;
        private static Sprite s_pinSprite;
        private static Texture2D s_pulseTexture;
        private static Sprite s_pulseSprite;

        private SpriteRenderer _pinRenderer;
        private SpriteRenderer _pulseRenderer;

        private static int s_liveOwners;
        private bool _isWorldOwned;
        private bool _registered;
        private bool _hasWaypoint;
        private Vector3 _waypointPosition;
        private float _elapsed;

        public static RpgLiveQuestWaypointBeaconOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureRuntimeInstance() : s_instance;
        public bool HasActiveWaypoint => _hasWaypoint;
        public Vector3 WaypointPosition => _waypointPosition;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            s_liveOwners = 0;
            ReleaseCachedSprites();
        }

        public static RpgLiveQuestWaypointBeaconOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var go = new GameObject("RpgLiveQuestWaypointBeaconOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveQuestWaypointBeaconOverhaul>();
            return s_instance;
        }

        internal static RpgLiveQuestWaypointBeaconOverhaul CreateForWorld(Transform parent)
        {
            var root = new GameObject("Tracked Quest World Beacon");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var effect = root.AddComponent<RpgLiveQuestWaypointBeaconOverhaul>();
            effect._isWorldOwned = true;
            root.SetActive(true);
            return effect;
        }

        public static Sprite GetOrCreatePinSprite()
        {
            if (s_pinSprite != null)
            {
                return s_pinSprite;
            }

            const int width = 11;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgQuestWaypointPinTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(56, 36, 16, 255);
            var goldDark = new Color32(196, 138, 38, 255);
            var goldMid = new Color32(244, 198, 72, 255);
            var core = new Color32(255, 250, 212, 255);

            string[] rows =
            {
                ".....o.....",
                "....oBo....",
                "...oBMBo...",
                "..oBMMMBo..",
                ".oBMMBMMBo.",
                "oBMMBBBMMBo",
                ".oDMMBMMDo.",
                "..oDMMMDo..",
                "...oDMDo...",
                "....oDo....",
                "....oDo....",
                ".....o.....",
                ".....o....."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    Color32 col = clear;
                    switch (c)
                    {
                        case 'o': col = outline; break;
                        case 'D': col = goldDark; break;
                        case 'M': col = goldMid; break;
                        case 'B': col = core; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_pinTexture = tex;
            s_pinSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.1f), PixelsPerUnit);
            s_pinSprite.name = "RpgQuestWaypointPinSprite";
            return s_pinSprite;
        }

        public static Sprite GetOrCreatePulseRingSprite()
        {
            if (s_pulseSprite != null)
            {
                return s_pulseSprite;
            }

            const int width = 18;
            const int height = 10;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgQuestWaypointPulseRingTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outer = new Color32(236, 186, 68, 195);
            var inner = new Color32(255, 246, 194, 240);

            var pixels = new Color32[width * height];
            float rx = (width - 2) * 0.5f;
            float ry = (height - 2) * 0.5f;
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.72f && r <= 1.03f)
                    {
                        pixels[y * width + x] = r >= 0.88f ? outer : inner;
                    }
                    else
                    {
                        pixels[y * width + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_pulseTexture = tex;
            s_pulseSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_pulseSprite.name = "RpgQuestWaypointPulseRingSprite";
            return s_pulseSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_pinSprite);
            DestroySafe(ref s_pinTexture);
            DestroySafe(ref s_pulseSprite);
            DestroySafe(ref s_pulseTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }

            obj = null;
        }

        private void Awake()
        {
            if (!_isWorldOwned)
            {
                if (s_instance != null && s_instance != this)
                {
                    RpgPresentationMath.DestroySafe(gameObject);
                    return;
                }
                s_instance = this;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            s_liveOwners++;
            _registered = true;
            EnsurePoolInitialized();
            HideAll();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
                s_instance = null;
            if (_registered && --s_liveOwners <= 0)
            {
                s_liveOwners = 0;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearWaypoint();
        }

        private void EnsurePoolInitialized()
        {
            if (_pinRenderer != null && _pulseRenderer != null)
            {
                return;
            }

            var pulseGo = new GameObject("QuestWaypointPulseRing");
            pulseGo.transform.SetParent(transform, false);
            _pulseRenderer = pulseGo.AddComponent<SpriteRenderer>();
            _pulseRenderer.sprite = GetOrCreatePulseRingSprite();
            _pulseRenderer.sortingOrder = SortingOrderRing;

            var pinGo = new GameObject("QuestWaypointDiamondPin");
            pinGo.transform.SetParent(transform, false);
            _pinRenderer = pinGo.AddComponent<SpriteRenderer>();
            _pinRenderer.sprite = GetOrCreatePinSprite();
            _pinRenderer.sortingOrder = SortingOrderPin;
        }

        public void SetWaypointTarget(Vector3 worldPosition)
        {
            EnsurePoolInitialized();
            _waypointPosition = worldPosition;
            _hasWaypoint = true;
            _elapsed = 0f;
            AdvanceBeacon(0f);
        }

        public void ClearWaypoint()
        {
            _hasWaypoint = false;
            _elapsed = 0f;
            HideAll();
        }

        private void Update()
        {
            if (_hasWaypoint)
            {
                AdvanceBeacon(Time.deltaTime);
            }
        }

        public void AdvanceBeacon(float deltaTime)
        {
            if (!_hasWaypoint || _pinRenderer == null || _pulseRenderer == null)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);

            float bob = Mathf.Sin(_elapsed * 3.4f) * 0.10f;
            _pinRenderer.enabled = true;
            _pinRenderer.transform.position = Quantize(new Vector3(_waypointPosition.x, _waypointPosition.y + PinLiftAboveGround + bob, 0f));
            _pinRenderer.color = Color.white;

            float pulseT = Mathf.Repeat(_elapsed / PulseCycleSeconds, 1f);
            _pulseRenderer.enabled = true;
            _pulseRenderer.transform.position = Quantize(new Vector3(_waypointPosition.x, _waypointPosition.y, 0f));
            float ringScale = Mathf.Lerp(0.55f, 1.55f, pulseT);
            _pulseRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            _pulseRenderer.color = new Color(1f, 0.96f, 0.78f, (1f - pulseT) * 0.78f);
        }

        private void HideAll()
        {
            if (_pinRenderer != null)
            {
                _pinRenderer.enabled = false;
            }

            if (_pulseRenderer != null)
            {
                _pulseRenderer.enabled = false;
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / QuantizeStep) * QuantizeStep,
                Mathf.Round(pos.y / QuantizeStep) * QuantizeStep,
                pos.z);
        }
    }
}
