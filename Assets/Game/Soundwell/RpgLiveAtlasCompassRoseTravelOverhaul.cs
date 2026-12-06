using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art World Atlas / Expedition Travel Brass Compass Rose &amp;
    /// 4 spiraling sea-gold cardinal motes rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until TriggerAtlasCompass is called.
    /// </summary>
    public sealed class RpgLiveAtlasCompassRoseTravelOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.35f;
        private const float AlignDuration = 0.75f;
        private const float FadeOutDuration = 0.28f;
        private const int MoteCount = 4;
        private const int CompassSortingOrder = 1375;
        private const int MoteSortingOrder = 1376;

        private static RpgLiveAtlasCompassRoseTravelOverhaul s_instance;
        private static Sprite s_compassSprite;
        private static Texture2D s_compassTexture;
        private static Sprite s_moteSprite;
        private static Texture2D s_moteTexture;

        private SpriteRenderer _compassRenderer;
        private readonly SpriteRenderer[] _moteRenderers = new SpriteRenderer[MoteCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isPlayingCompass;

        public static RpgLiveAtlasCompassRoseTravelOverhaul Instance => s_instance;
        public bool IsPlayingCompass => _isPlayingCompass;
        public SpriteRenderer CompassRenderer => _compassRenderer;
        public int MoteRendererCount => _moteRenderers.Length;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureRuntimeInstance();
        }

        public static RpgLiveAtlasCompassRoseTravelOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveAtlasCompassRoseTravelOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveAtlasCompassRoseTravelOverhaul>();
            return s_instance;
        }

        public static bool TriggerAtlasCompassGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerAtlasCompass(worldPos, duration);
            return true;
        }

        public static void ClearAtlasCompassGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearAtlasCompass();
            }
        }

        public void TriggerAtlasCompass(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.65f, duration);
            _elapsed = 0f;
            _isPlayingCompass = true;

            _compassRenderer.sprite = GetOrCreateCompassSprite();
            _compassRenderer.enabled = true;

            var moteSprite = GetOrCreateMoteSprite();
            for (int i = 0; i < MoteCount; i++)
            {
                _moteRenderers[i].sprite = moteSprite;
                _moteRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearAtlasCompass()
        {
            _isPlayingCompass = false;
            _elapsed = 0f;
            if (_compassRenderer != null)
            {
                _compassRenderer.enabled = false;
            }

            for (int i = 0; i < MoteCount; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isPlayingCompass || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearAtlasCompass();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetMoteRenderer(int index)
        {
            if (index < 0 || index >= _moteRenderers.Length)
            {
                return null;
            }

            return _moteRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearAtlasCompass();
        }

        private void Update()
        {
            if (_isPlayingCompass)
            {
                StepSimulation(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void EnsureRenderers()
        {
            if (_compassRenderer == null)
            {
                var compassGo = new GameObject("AtlasCompassRose");
                compassGo.transform.SetParent(transform, false);
                _compassRenderer = compassGo.AddComponent<SpriteRenderer>();
                _compassRenderer.sortingOrder = CompassSortingOrder;
                _compassRenderer.enabled = false;
            }

            for (int i = 0; i < MoteCount; i++)
            {
                if (_moteRenderers[i] == null)
                {
                    var moteGo = new GameObject($"AtlasCompassMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    var sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = MoteSortingOrder;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
            float u = Mathf.Clamp01(t / _duration);
            float baseAlpha = 1f;
            float remaining = _duration - t;
            if (remaining < FadeOutDuration)
            {
                baseAlpha = Mathf.Clamp01(remaining / FadeOutDuration);
            }

            Vector3 center = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x,
                _anchorWorldPos.y + (13f / PixelsPerUnit),
                _anchorWorldPos.z));

            // Smooth ease-out rotation aligning to true north (0 deg)
            float alignU = Mathf.Clamp01(t / AlignDuration);
            float eased = 1f - (1f - alignU) * (1f - alignU);
            float angleDeg = Mathf.Lerp(-180f, 0f, eased);

            _compassRenderer.transform.position = center;
            _compassRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            _compassRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // 4 cardinal sea-gold motes spiraling gently inward
            for (int i = 0; i < MoteCount; i++)
            {
                float angle = (i * Mathf.PI * 0.5f) + t * 2.5f;
                float radius = Mathf.Lerp(12f, 5f, u) / PixelsPerUnit;
                Vector3 motePos = QuantizeToPixel(new Vector3(
                    center.x + Mathf.Cos(angle) * radius,
                    center.y + Mathf.Sin(angle) * radius,
                    center.z));

                float twinkle = (0.55f + 0.45f * Mathf.Sin(t * 9f + i * 1.4f)) * baseAlpha;
                _moteRenderers[i].transform.position = motePos;
                _moteRenderers[i].color = new Color(1f, 1f, 1f, twinkle);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateCompassSprite()
        {
            if (s_compassSprite != null && s_compassTexture != null)
            {
                return s_compassSprite;
            }

            const int size = 15;
            s_compassTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveAtlasCompassRoseTex"
            };

            string[] mask =
            {
                ".......#.......",
                "......#R#......",
                "......#R#......",
                ".....#GRG#.....",
                "....#G#R#G#....",
                "...#GG#R#GG#...",
                ".###G#WWW#G###.",
                "#GGG#WWGWW#GGG#",
                ".###G#WWW#G###.",
                "...#GG#I#GG#...",
                "....#G#I#G#....",
                ".....#GIG#.....",
                "......#I#......",
                "......#I#......",
                ".......#......."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(48, 36, 24, 255);
            var gold = new Color32(226, 178, 66, 255);
            var northRed = new Color32(198, 56, 48, 255);
            var ivory = new Color32(246, 238, 214, 255);
            var core = new Color32(255, 252, 236, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        '#' => outline,
                        'G' => gold,
                        'R' => northRed,
                        'I' => ivory,
                        'W' => core,
                        _ => clear
                    };
                }
            }

            s_compassTexture.SetPixels32(pixels);
            s_compassTexture.Apply(false, false);

            s_compassSprite = Sprite.Create(s_compassTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_compassSprite.name = "RpgLiveAtlasCompassRoseSprite";
            return s_compassSprite;
        }

        public static Sprite GetOrCreateMoteSprite()
        {
            if (s_moteSprite != null && s_moteTexture != null)
            {
                return s_moteSprite;
            }

            const int size = 5;
            s_moteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveAtlasCompassMoteTex"
            };

            string[] mask =
            {
                "..C..",
                "..G..",
                "CGWGC",
                "..G..",
                "..C.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var seaCyan = new Color32(138, 218, 226, 225);
            var gold = new Color32(244, 206, 98, 245);
            var core = new Color32(255, 254, 240, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        'C' => seaCyan,
                        'G' => gold,
                        'W' => core,
                        _ => clear
                    };
                }
            }

            s_moteTexture.SetPixels32(pixels);
            s_moteTexture.Apply(false, false);

            s_moteSprite = Sprite.Create(s_moteTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_moteSprite.name = "RpgLiveAtlasCompassMoteSprite";
            return s_moteSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_compassSprite);
            DestroyUnityObject(s_compassTexture);
            DestroyUnityObject(s_moteSprite);
            DestroyUnityObject(s_moteTexture);

            s_compassSprite = null;
            s_compassTexture = null;
            s_moteSprite = null;
            s_moteTexture = null;
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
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
        }
    }
}
