using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art Door / Gate / Chest Unlock Brass Key turn &amp;
    /// 4-glint golden gleam burst rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until TriggerUnlockKey is called.
    /// </summary>
    public sealed class RpgLiveDoorUnlockKeySparkleOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.25f;
        private const float SlideDuration = 0.22f;
        private const float TurnEndTime = 0.65f;
        private const float BurstStartTime = 0.55f;
        private const float FadeOutDuration = 0.25f;
        private const int GlintCount = 4;
        private const int KeySortingOrder = 1345;
        private const int GlintSortingOrder = 1346;

        private static RpgLiveDoorUnlockKeySparkleOverhaul s_instance;
        private static Sprite s_keySprite;
        private static Texture2D s_keyTexture;
        private static Sprite s_glintSprite;
        private static Texture2D s_glintTexture;

        private SpriteRenderer _keyRenderer;
        private readonly SpriteRenderer[] _glintRenderers = new SpriteRenderer[GlintCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isUnlocking;

        public static RpgLiveDoorUnlockKeySparkleOverhaul Instance => s_instance;
        public bool IsUnlocking => _isUnlocking;
        public SpriteRenderer KeyRenderer => _keyRenderer;
        public int GlintRendererCount => _glintRenderers.Length;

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

        public static RpgLiveDoorUnlockKeySparkleOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveDoorUnlockKeySparkleOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveDoorUnlockKeySparkleOverhaul>();
            return s_instance;
        }

        public static bool TriggerUnlockKeyGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerUnlockKey(worldPos, duration);
            return true;
        }

        public static void ClearUnlockKeyGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearUnlockKey();
            }
        }

        public void TriggerUnlockKey(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.75f, duration);
            _elapsed = 0f;
            _isUnlocking = true;

            _keyRenderer.sprite = GetOrCreateKeySprite();
            _keyRenderer.enabled = true;

            var glintSprite = GetOrCreateGlintSprite();
            for (int i = 0; i < GlintCount; i++)
            {
                _glintRenderers[i].sprite = glintSprite;
                _glintRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearUnlockKey()
        {
            _isUnlocking = false;
            _elapsed = 0f;
            if (_keyRenderer != null)
            {
                _keyRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] != null)
                {
                    _glintRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isUnlocking || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearUnlockKey();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetGlintRenderer(int index)
        {
            if (index < 0 || index >= _glintRenderers.Length)
            {
                return null;
            }

            return _glintRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearUnlockKey();
        }

        private void Update()
        {
            if (_isUnlocking)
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
            if (_keyRenderer == null)
            {
                var keyGo = new GameObject("DoorUnlockBrassKey");
                keyGo.transform.SetParent(transform, false);
                _keyRenderer = keyGo.AddComponent<SpriteRenderer>();
                _keyRenderer.sortingOrder = KeySortingOrder;
                _keyRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] == null)
                {
                    var glintGo = new GameObject($"DoorUnlockGlint_{i}");
                    glintGo.transform.SetParent(transform, false);
                    var sr = glintGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = GlintSortingOrder;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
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

            // Key slides in from left, rotates 0 -> -90 deg, then holds and fades
            float slideU = Mathf.Clamp01(t / SlideDuration);
            float slideOffsetX = Mathf.Lerp(-5f / PixelsPerUnit, 0f, slideU);
            float turnU = t <= SlideDuration ? 0f : Mathf.Clamp01((t - SlideDuration) / (TurnEndTime - SlideDuration));
            float angleDeg = Mathf.Lerp(0f, -90f, turnU * turnU * (3f - 2f * turnU));

            Vector3 keyPos = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x + slideOffsetX,
                _anchorWorldPos.y + (12f / PixelsPerUnit),
                _anchorWorldPos.z));

            _keyRenderer.transform.position = keyPos;
            _keyRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            _keyRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // 4 radial golden glints burst outward when the lock clicks open
            float burstLife = Mathf.Max(0.25f, _duration - BurstStartTime);
            for (int i = 0; i < GlintCount; i++)
            {
                if (t < BurstStartTime)
                {
                    _glintRenderers[i].color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                float bu = Mathf.Clamp01((t - BurstStartTime) / burstLife);
                float angle = (i * Mathf.PI * 0.5f) + (Mathf.PI * 0.25f);
                float radius = Mathf.Lerp(2f, 11f, bu) / PixelsPerUnit;
                float glintAlpha = (1f - bu) * baseAlpha;

                Vector3 glintPos = QuantizeToPixel(new Vector3(
                    keyPos.x + Mathf.Cos(angle) * radius,
                    keyPos.y + Mathf.Sin(angle) * radius,
                    keyPos.z));

                _glintRenderers[i].transform.position = glintPos;
                _glintRenderers[i].color = new Color(1f, 1f, 1f, glintAlpha);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateKeySprite()
        {
            if (s_keySprite != null && s_keyTexture != null)
            {
                return s_keySprite;
            }

            const int w = 13;
            const int h = 9;
            s_keyTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveDoorUnlockKeyTex"
            };

            string[] mask =
            {
                "..###........",
                ".#GGG#.......",
                "#GA#AG#######",
                "#G###GAAAGGG#",
                "#GA#AG#######",
                ".#GGG#..#B#B#",
                "..###...#B#B#",
                "........###.#",
                "............."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(54, 38, 22, 255);
            var bronze = new Color32(176, 128, 46, 255);
            var gold = new Color32(232, 186, 74, 255);
            var gleam = new Color32(252, 236, 158, 255);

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
                        _ => clear
                    };
                }
            }

            s_keyTexture.SetPixels32(pixels);
            s_keyTexture.Apply(false, false);

            s_keySprite = Sprite.Create(s_keyTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_keySprite.name = "RpgLiveDoorUnlockKeySprite";
            return s_keySprite;
        }

        public static Sprite GetOrCreateGlintSprite()
        {
            if (s_glintSprite != null && s_glintTexture != null)
            {
                return s_glintSprite;
            }

            const int size = 5;
            s_glintTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveDoorUnlockGlintTex"
            };

            string[] mask =
            {
                "..G..",
                "..A..",
                "GAWAG",
                "..A..",
                "..G.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(226, 174, 62, 255);
            var amber = new Color32(252, 226, 132, 255);
            var white = new Color32(255, 252, 238, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        'G' => gold,
                        'A' => amber,
                        'W' => white,
                        _ => clear
                    };
                }
            }

            s_glintTexture.SetPixels32(pixels);
            s_glintTexture.Apply(false, false);

            s_glintSprite = Sprite.Create(s_glintTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_glintSprite.name = "RpgLiveDoorUnlockGlintSprite";
            return s_glintSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_keySprite);
            DestroyUnityObject(s_keyTexture);
            DestroyUnityObject(s_glintSprite);
            DestroyUnityObject(s_glintTexture);

            s_keySprite = null;
            s_keyTexture = null;
            s_glintSprite = null;
            s_glintTexture = null;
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
