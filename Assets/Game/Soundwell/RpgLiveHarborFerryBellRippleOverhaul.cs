using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art Harbor Ferry / Soundwell Brass Bell chime &amp;
    /// dual expanding acoustic ripple rings rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until TriggerBellChime is called.
    /// </summary>
    public sealed class RpgLiveHarborFerryBellRippleOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.45f;
        private const float FadeOutDuration = 0.30f;
        private const int RingCount = 2;
        private const int RingSortingOrder = 1329;
        private const int BellSortingOrder = 1330;

        private static RpgLiveHarborFerryBellRippleOverhaul s_instance;
        private static Sprite s_bellSprite;
        private static Texture2D s_bellTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_ringTexture;

        private SpriteRenderer _bellRenderer;
        private readonly SpriteRenderer[] _ringRenderers = new SpriteRenderer[RingCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isChiming;

        public static RpgLiveHarborFerryBellRippleOverhaul Instance => s_instance;
        public bool IsChiming => _isChiming;
        public SpriteRenderer BellRenderer => _bellRenderer;
        public int RingRendererCount => _ringRenderers.Length;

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

        public static RpgLiveHarborFerryBellRippleOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveHarborFerryBellRippleOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveHarborFerryBellRippleOverhaul>();
            return s_instance;
        }

        public static bool TriggerBellChimeGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerBellChime(worldPos, duration);
            return true;
        }

        public static void ClearBellChimeGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearBellChime();
            }
        }

        public void TriggerBellChime(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.55f, duration);
            _elapsed = 0f;
            _isChiming = true;

            _bellRenderer.sprite = GetOrCreateBellSprite();
            _bellRenderer.enabled = true;

            var ringSprite = GetOrCreateRingSprite();
            for (int i = 0; i < RingCount; i++)
            {
                _ringRenderers[i].sprite = ringSprite;
                _ringRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearBellChime()
        {
            _isChiming = false;
            _elapsed = 0f;
            if (_bellRenderer != null)
            {
                _bellRenderer.enabled = false;
            }

            for (int i = 0; i < RingCount; i++)
            {
                if (_ringRenderers[i] != null)
                {
                    _ringRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isChiming || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearBellChime();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearBellChime();
        }

        private void Update()
        {
            if (_isChiming)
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
            if (_bellRenderer == null)
            {
                var bellGo = new GameObject("HarborBrassBell");
                bellGo.transform.SetParent(transform, false);
                _bellRenderer = bellGo.AddComponent<SpriteRenderer>();
                _bellRenderer.sortingOrder = BellSortingOrder;
                _bellRenderer.enabled = false;
            }

            for (int i = 0; i < RingCount; i++)
            {
                if (_ringRenderers[i] == null)
                {
                    var ringGo = new GameObject($"HarborBellRippleRing_{i}");
                    ringGo.transform.SetParent(transform, false);
                    var sr = ringGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = RingSortingOrder;
                    sr.enabled = false;
                    _ringRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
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

            // Damped pendulum rock for the brass bell
            float decay = Mathf.Exp(-t * 2.6f);
            float swingDeg = Mathf.Sin(t * 17f) * 18f * decay;
            _bellRenderer.transform.position = center;
            _bellRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, swingDeg);
            _bellRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // Two staggered expanding acoustic ripple rings
            for (int i = 0; i < RingCount; i++)
            {
                float delay = i * 0.24f;
                float ringT = t - delay;
                if (ringT < 0f)
                {
                    _ringRenderers[i].color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                float ringLife = Mathf.Max(0.35f, _duration - delay);
                float u = Mathf.Clamp01(ringT / ringLife);
                float scale = Mathf.Lerp(0.65f, 2.35f, u);
                float ringAlpha = (1f - u) * 0.85f * baseAlpha;

                _ringRenderers[i].transform.position = center;
                _ringRenderers[i].transform.localScale = new Vector3(scale, scale, 1f);
                _ringRenderers[i].color = new Color(1f, 1f, 1f, ringAlpha);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateBellSprite()
        {
            if (s_bellSprite != null && s_bellTexture != null)
            {
                return s_bellSprite;
            }

            const int w = 11;
            const int h = 13;
            s_bellTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborBrassBellTex"
            };

            string[] mask =
            {
                "....###....",
                "...#GGG#...",
                "....#G#....",
                "...#BGB#...",
                "..#BGGGB#..",
                "..#BGAAB#..",
                "..#BGGGB#..",
                ".#BBGGGBB#.",
                ".#BBGGGBB#.",
                "#BBBBBBBBB#",
                "###########",
                "....#C#....",
                "....###...."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(54, 38, 22, 255);
            var bronze = new Color32(174, 126, 44, 255);
            var gold = new Color32(226, 180, 74, 255);
            var gleam = new Color32(252, 232, 154, 255);
            var clapper = new Color32(118, 86, 46, 255);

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
                        'B' => bronze,
                        'G' => gold,
                        'A' => gleam,
                        'C' => clapper,
                        _ => clear
                    };
                }
            }

            s_bellTexture.SetPixels32(pixels);
            s_bellTexture.Apply(false, false);

            s_bellSprite = Sprite.Create(s_bellTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.85f), PixelsPerUnit);
            s_bellSprite.name = "RpgLiveHarborBrassBellSprite";
            return s_bellSprite;
        }

        public static Sprite GetOrCreateRingSprite()
        {
            if (s_ringSprite != null && s_ringTexture != null)
            {
                return s_ringSprite;
            }

            const int size = 19;
            const float center = (size - 1) * 0.5f;
            s_ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborBellRippleRingTex"
            };

            var clear = new Color32(0, 0, 0, 0);
            var outerWave = new Color32(182, 226, 222, 210);
            var innerGold = new Color32(248, 228, 162, 235);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 7.6f && dist <= 8.8f)
                    {
                        pixels[y * size + x] = outerWave;
                    }
                    else if (dist >= 6.4f && dist < 7.6f)
                    {
                        pixels[y * size + x] = innerGold;
                    }
                    else
                    {
                        pixels[y * size + x] = clear;
                    }
                }
            }

            s_ringTexture.SetPixels32(pixels);
            s_ringTexture.Apply(false, false);

            s_ringSprite = Sprite.Create(s_ringTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_ringSprite.name = "RpgLiveHarborBellRippleRingSprite";
            return s_ringSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_bellSprite);
            DestroyUnityObject(s_bellTexture);
            DestroyUnityObject(s_ringSprite);
            DestroyUnityObject(s_ringTexture);

            s_bellSprite = null;
            s_bellTexture = null;
            s_ringSprite = null;
            s_ringTexture = null;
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
