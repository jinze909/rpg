using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat armor-break / guard-shatter feedback:
    /// splitting 7x13 cracked shield halves with crimson fissure edge and
    /// 4 tumbling 4x4 armor splinter shards rendered via pooled URP 2D SpriteRenderers
    /// with FilterMode.Point and 1/16 world-unit pixel quantization.
    /// </summary>
    public sealed class RpgLiveCombatArmorBreakShatterOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int SplinterCount = 4;
        private const float DefaultDurationSeconds = 0.62f;
        private const int SortingOrderHalves = 159;
        private const int SortingOrderSplinters = 161;

        private static RpgLiveCombatArmorBreakShatterOverhaul s_instance;
        private static Texture2D s_leftHalfTexture;
        private static Sprite s_leftHalfSprite;
        private static Texture2D s_rightHalfTexture;
        private static Sprite s_rightHalfSprite;
        private static Texture2D s_splinterTexture;
        private static Sprite s_splinterSprite;

        private SpriteRenderer _leftHalfRenderer;
        private SpriteRenderer _rightHalfRenderer;
        private SpriteRenderer[] _splinterRenderers;
        private Vector2[] _splinterVelocities;

        private bool _active;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatArmorBreakShatterOverhaul Instance => s_instance;
        public bool IsShatterActive => _active;
        public float ShatterElapsed => _elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            EnsureRuntimeInstance();
        }

        public static RpgLiveCombatArmorBreakShatterOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatArmorBreakShatterOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatArmorBreakShatterOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatArmorBreakShatterOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateLeftHalfSprite()
        {
            if (s_leftHalfSprite != null)
            {
                return s_leftHalfSprite;
            }

            const int width = 7;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakLeftHalfTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..ooooC",
                ".oBBBBc",
                "oBMMMc.",
                "oBMMMc.",
                "oBMMMC.",
                "oBMMMc.",
                "oDMMc..",
                ".oDMc..",
                ".oDDc..",
                "..oDC..",
                "...oc..",
                "....c..",
                "......."
            };

            FillShatterGrid(tex, rows, width, height);
            s_leftHalfTexture = tex;
            s_leftHalfSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.8f, 0.5f), PixelsPerUnit);
            s_leftHalfSprite.name = "RpgArmorBreakLeftHalfSprite";
            return s_leftHalfSprite;
        }

        public static Sprite GetOrCreateRightHalfSprite()
        {
            if (s_rightHalfSprite != null)
            {
                return s_rightHalfSprite;
            }

            const int width = 7;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakRightHalfTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "Coooo..",
                "cBBBBo.",
                ".cMMMBo",
                ".cMMMBo",
                ".CMMMBo",
                ".cMMMBo",
                "..cMMDo",
                "..cMDo.",
                "..cDDo.",
                "..CDo..",
                "..co...",
                "..c....",
                "......."
            };

            FillShatterGrid(tex, rows, width, height);
            s_rightHalfTexture = tex;
            s_rightHalfSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.2f, 0.5f), PixelsPerUnit);
            s_rightHalfSprite.name = "RpgArmorBreakRightHalfSprite";
            return s_rightHalfSprite;
        }

        public static Sprite GetOrCreateSplinterSprite()
        {
            if (s_splinterSprite != null)
            {
                return s_splinterSprite;
            }

            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgArmorBreakSplinterTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                ".oo.",
                "oBBo",
                "oDCo",
                ".oo."
            };

            FillShatterGrid(tex, rows, size, size);
            s_splinterTexture = tex;
            s_splinterSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_splinterSprite.name = "RpgArmorBreakSplinterSprite";
            return s_splinterSprite;
        }

        private static void FillShatterGrid(Texture2D tex, string[] rows, int width, int height)
        {
            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(46, 36, 34, 255);
            var dark = new Color32(114, 118, 128, 245);
            var mid = new Color32(166, 174, 186, 250);
            var bright = new Color32(226, 232, 240, 255);
            var crackHot = new Color32(252, 112, 68, 255);
            var crackCore = new Color32(255, 224, 128, 255);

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
                        case 'D': col = dark; break;
                        case 'M': col = mid; break;
                        case 'B': col = bright; break;
                        case 'c': col = crackHot; break;
                        case 'C': col = crackCore; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_leftHalfSprite);
            DestroySafe(ref s_leftHalfTexture);
            DestroySafe(ref s_rightHalfSprite);
            DestroySafe(ref s_rightHalfTexture);
            DestroySafe(ref s_splinterSprite);
            DestroySafe(ref s_splinterTexture);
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
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsurePoolInitialized();
            HideAllVisuals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopShatter();
        }

        private void EnsurePoolInitialized()
        {
            if (_leftHalfRenderer != null && _rightHalfRenderer != null && _splinterRenderers != null)
            {
                return;
            }

            var leftGo = new GameObject("ArmorBreakLeftHalf");
            leftGo.transform.SetParent(transform, false);
            _leftHalfRenderer = leftGo.AddComponent<SpriteRenderer>();
            _leftHalfRenderer.sprite = GetOrCreateLeftHalfSprite();
            _leftHalfRenderer.sortingOrder = SortingOrderHalves;

            var rightGo = new GameObject("ArmorBreakRightHalf");
            rightGo.transform.SetParent(transform, false);
            _rightHalfRenderer = rightGo.AddComponent<SpriteRenderer>();
            _rightHalfRenderer.sprite = GetOrCreateRightHalfSprite();
            _rightHalfRenderer.sortingOrder = SortingOrderHalves;

            _splinterRenderers = new SpriteRenderer[SplinterCount];
            _splinterVelocities = new Vector2[SplinterCount]
            {
                new Vector2(-1.35f, 1.15f),
                new Vector2(1.35f, 1.10f),
                new Vector2(-0.95f, 0.55f),
                new Vector2(0.95f, 0.60f)
            };

            var splinterSprite = GetOrCreateSplinterSprite();
            for (int i = 0; i < SplinterCount; i++)
            {
                var spGo = new GameObject($"ArmorBreakSplinter_{i}");
                spGo.transform.SetParent(transform, false);
                var sr = spGo.AddComponent<SpriteRenderer>();
                sr.sprite = splinterSprite;
                sr.sortingOrder = SortingOrderSplinters;
                _splinterRenderers[i] = sr;
            }
        }

        public void TriggerArmorBreak(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _duration = Mathf.Max(0.2f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        public void StopShatter()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceShatter(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceShatter(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopShatter();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_leftHalfRenderer == null || _rightHalfRenderer == null || _splinterRenderers == null)
            {
                return;
            }

            float alpha = 1f - Mathf.Pow(t, 1.8f);
            float splitX = Mathf.SmoothStep(0.04f, 0.42f, t);
            float dropY = -0.35f * t * t;
            float tilt = Mathf.Lerp(0f, 26f, t);

            _leftHalfRenderer.enabled = true;
            _leftHalfRenderer.transform.position = Quantize(new Vector3(_origin.x - splitX, _origin.y + 0.35f + dropY, 0f));
            _leftHalfRenderer.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            _leftHalfRenderer.color = new Color(1f, 1f, 1f, alpha);

            _rightHalfRenderer.enabled = true;
            _rightHalfRenderer.transform.position = Quantize(new Vector3(_origin.x + splitX, _origin.y + 0.35f + dropY, 0f));
            _rightHalfRenderer.transform.rotation = Quaternion.Euler(0f, 0f, -tilt);
            _rightHalfRenderer.color = new Color(1f, 1f, 1f, alpha);

            for (int i = 0; i < SplinterCount; i++)
            {
                var sr = _splinterRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                Vector2 vel = _splinterVelocities[i];
                float x = _origin.x + vel.x * t * 0.72f;
                float y = _origin.y + 0.35f + vel.y * t * 0.65f - 1.45f * t * t;
                sr.transform.position = Quantize(new Vector3(x, y, 0f));
                sr.transform.rotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * t * 240f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private void HideAllVisuals()
        {
            if (_leftHalfRenderer != null)
            {
                _leftHalfRenderer.enabled = false;
            }

            if (_rightHalfRenderer != null)
            {
                _rightHalfRenderer.enabled = false;
            }

            if (_splinterRenderers != null)
            {
                for (int i = 0; i < _splinterRenderers.Length; i++)
                {
                    if (_splinterRenderers[i] != null)
                    {
                        _splinterRenderers[i].enabled = false;
                    }
                }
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
