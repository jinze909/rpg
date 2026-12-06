using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art River Lantern floating candle &amp; water reflection shimmer
    /// (3 paper lanterns + 3 paired water reflections) rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until SetLanternsActive is called.
    /// </summary>
    public sealed class RpgLiveRiverLanternWaterFloatGlowOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const int LanternCount = 3;
        private const int ReflectionSortingOrder = 1360;
        private const int LanternSortingOrder = 1361;

        private static readonly Vector2[] BaseOffsets =
        {
            new Vector2(-1.15f, 0.15f),
            new Vector2(0.05f, -0.25f),
            new Vector2(1.20f, 0.20f)
        };

        private static RpgLiveRiverLanternWaterFloatGlowOverhaul s_instance;
        private static Sprite s_lanternSprite;
        private static Texture2D s_lanternTexture;
        private static Sprite s_reflectionSprite;
        private static Texture2D s_reflectionTexture;

        private readonly SpriteRenderer[] _lanternRenderers = new SpriteRenderer[LanternCount];
        private readonly SpriteRenderer[] _reflectionRenderers = new SpriteRenderer[LanternCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private bool _isActive;

        public static RpgLiveRiverLanternWaterFloatGlowOverhaul Instance => s_instance;
        public bool IsLanternsActive => _isActive;
        public int LanternRendererCount => _lanternRenderers.Length;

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

        public static RpgLiveRiverLanternWaterFloatGlowOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveRiverLanternWaterFloatGlowOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveRiverLanternWaterFloatGlowOverhaul>();
            return s_instance;
        }

        public static bool SetLanternsActiveGlobal(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                if (s_instance != null)
                {
                    s_instance.ClearLanterns();
                }

                return false;
            }

            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.SetLanternsActive(true, anchorWorldPos);
            return true;
        }

        public void SetLanternsActive(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                ClearLanterns();
                return;
            }

            EnsureRenderers();
            _anchorWorldPos = anchorWorldPos;
            _isActive = true;

            var lanternSprite = GetOrCreateLanternSprite();
            var reflectionSprite = GetOrCreateReflectionSprite();
            for (int i = 0; i < LanternCount; i++)
            {
                _lanternRenderers[i].sprite = lanternSprite;
                _lanternRenderers[i].enabled = true;
                _reflectionRenderers[i].sprite = reflectionSprite;
                _reflectionRenderers[i].enabled = true;
            }

            ApplyVisualFrame(_elapsed);
        }

        public void ClearLanterns()
        {
            _isActive = false;
            _elapsed = 0f;
            for (int i = 0; i < LanternCount; i++)
            {
                if (_lanternRenderers[i] != null)
                {
                    _lanternRenderers[i].enabled = false;
                }

                if (_reflectionRenderers[i] != null)
                {
                    _reflectionRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isActive || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetLanternRenderer(int index)
        {
            if (index < 0 || index >= _lanternRenderers.Length)
            {
                return null;
            }

            return _lanternRenderers[index];
        }

        public SpriteRenderer GetReflectionRenderer(int index)
        {
            if (index < 0 || index >= _reflectionRenderers.Length)
            {
                return null;
            }

            return _reflectionRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearLanterns();
        }

        private void Update()
        {
            if (_isActive)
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
            for (int i = 0; i < LanternCount; i++)
            {
                if (_lanternRenderers[i] == null)
                {
                    var lanternGo = new GameObject($"RiverPaperLantern_{i}");
                    lanternGo.transform.SetParent(transform, false);
                    var sr = lanternGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = LanternSortingOrder;
                    sr.enabled = false;
                    _lanternRenderers[i] = sr;
                }

                if (_reflectionRenderers[i] == null)
                {
                    var reflGo = new GameObject($"RiverLanternReflection_{i}");
                    reflGo.transform.SetParent(transform, false);
                    var sr = reflGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = ReflectionSortingOrder;
                    sr.enabled = false;
                    _reflectionRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
            for (int i = 0; i < LanternCount; i++)
            {
                float phase = i * 1.9f;
                float driftX = Mathf.Sin(t * 0.45f + phase) * 0.24f;
                float bobY = Mathf.Sin(t * 1.65f + phase) * (1.25f / PixelsPerUnit);
                float flicker = 0.84f + 0.16f * Mathf.Sin(t * 6.5f + phase * 1.4f);

                Vector3 lanternPos = QuantizeToPixel(new Vector3(
                    _anchorWorldPos.x + BaseOffsets[i].x + driftX,
                    _anchorWorldPos.y + BaseOffsets[i].y + bobY,
                    _anchorWorldPos.z));

                Vector3 reflPos = QuantizeToPixel(new Vector3(
                    lanternPos.x,
                    lanternPos.y - (5f / PixelsPerUnit),
                    lanternPos.z));

                _lanternRenderers[i].transform.position = lanternPos;
                _lanternRenderers[i].color = new Color(1f, 1f, 1f, flicker);

                _reflectionRenderers[i].transform.position = reflPos;
                _reflectionRenderers[i].color = new Color(1f, 1f, 1f, flicker * 0.62f);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateLanternSprite()
        {
            if (s_lanternSprite != null && s_lanternTexture != null)
            {
                return s_lanternSprite;
            }

            const int w = 9;
            const int h = 11;
            s_lanternTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveRiverLanternTex"
            };

            string[] mask =
            {
                "...###...",
                "..#PPP#..",
                ".#PPAPP#.",
                ".#PAWAP#.",
                ".#PAWAP#.",
                ".#PPAPP#.",
                ".#PPPPP#.",
                "#BBBBBBB#",
                "#WWWWWWW#",
                ".#######.",
                "........."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(72, 46, 30, 255);
            var paper = new Color32(246, 214, 148, 248);
            var amber = new Color32(252, 182, 74, 255);
            var flame = new Color32(255, 248, 206, 255);
            var baseWood = new Color32(138, 86, 48, 255);

            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int y = h - 1 - row;
                string line = mask[row];
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = line[x] switch
                    {
                        '#' => outline,
                        'P' => paper,
                        'A' => amber,
                        'W' => flame,
                        'B' => baseWood,
                        _ => clear
                    };
                }
            }

            s_lanternTexture.SetPixels32(pixels);
            s_lanternTexture.Apply(false, false);

            s_lanternSprite = Sprite.Create(s_lanternTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.25f), PixelsPerUnit);
            s_lanternSprite.name = "RpgLiveRiverLanternSprite";
            return s_lanternSprite;
        }

        public static Sprite GetOrCreateReflectionSprite()
        {
            if (s_reflectionSprite != null && s_reflectionTexture != null)
            {
                return s_reflectionSprite;
            }

            const int w = 11;
            const int h = 5;
            s_reflectionTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveRiverLanternReflectionTex"
            };

            string[] mask =
            {
                "..GGGGGGG..",
                ".GGAAAAAGG.",
                "..GGGGGGG..",
                "...GGGGG...",
                "....GGG...."
            };

            var clear = new Color32(0, 0, 0, 0);
            var glow = new Color32(244, 188, 88, 130);
            var bright = new Color32(255, 232, 152, 190);

            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int y = h - 1 - row;
                string line = mask[row];
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = line[x] switch
                    {
                        'G' => glow,
                        'A' => bright,
                        _ => clear
                    };
                }
            }

            s_reflectionTexture.SetPixels32(pixels);
            s_reflectionTexture.Apply(false, false);

            s_reflectionSprite = Sprite.Create(s_reflectionTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_reflectionSprite.name = "RpgLiveRiverLanternReflectionSprite";
            return s_reflectionSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_lanternSprite);
            DestroyUnityObject(s_lanternTexture);
            DestroyUnityObject(s_reflectionSprite);
            DestroyUnityObject(s_reflectionTexture);

            s_lanternSprite = null;
            s_lanternTexture = null;
            s_reflectionSprite = null;
            s_reflectionTexture = null;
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
