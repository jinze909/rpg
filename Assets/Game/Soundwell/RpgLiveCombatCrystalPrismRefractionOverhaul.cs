using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for crystal prism refraction slashes:
    /// renders a crisp pixel-art faceted cyan-violet prism arc, a central refraction flash diamond,
    /// and 5 radially fanning prismatic crystal shards quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatCrystalPrismRefractionOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.56f;
        public const int PrismShardCount = 5;
        private const int DefaultSortingOrder = 49;

        private static RpgLiveCombatCrystalPrismRefractionOverhaul s_instance;
        private static Texture2D s_arcTexture;
        private static Sprite s_arcSprite;
        private static Texture2D s_flashTexture;
        private static Sprite s_flashSprite;
        private static Texture2D s_shardTexture;
        private static Sprite s_shardSprite;

        private SpriteRenderer _arcRenderer;
        private SpriteRenderer _flashRenderer;
        private SpriteRenderer[] _shardRenderers;
        private Vector2[] _shardDirections;

        private Vector3 _originWorld;
        private float _facingSign = 1f;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatCrystalPrismRefractionOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer ArcRenderer => _arcRenderer;
        public SpriteRenderer FlashRenderer => _flashRenderer;
        public int PrismShardRendererCount => _shardRenderers != null ? _shardRenderers.Length : 0;

        public SpriteRenderer GetPrismShardRenderer(int index)
        {
            if (_shardRenderers == null || index < 0 || index >= _shardRenderers.Length)
            {
                return null;
            }

            return _shardRenderers[index];
        }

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

            EnsureLiveInstance();
        }

        public static RpgLiveCombatCrystalPrismRefractionOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatCrystalPrismRefractionOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatCrystalPrismRefractionOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(
            Vector3 worldOrigin,
            float slashDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerPrismSlash(worldOrigin, slashDirectionX, durationSeconds);
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (!_isEffectActive)
            {
                return;
            }

            AdvanceEffect(Time.deltaTime);
        }

        public void TriggerPrismSlash(
            Vector3 worldOrigin,
            float slashDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            EnsureVisuals();

            _originWorld = SnapToPixelGrid(worldOrigin);
            _facingSign = slashDirectionX < 0f ? -1f : 1f;
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                _elapsedSeconds += deltaTime;
            }

            float normalized = _activeDurationSeconds > 0f
                ? Mathf.Clamp01(_elapsedSeconds / _activeDurationSeconds)
                : 1f;

            if (_elapsedSeconds >= _activeDurationSeconds)
            {
                DeactivateEffect();
                return;
            }

            ApplyFrameState(normalized);
        }

        public void DeactivateEffect()
        {
            _isEffectActive = false;
            _elapsedSeconds = 0f;
            _activeDurationSeconds = 0f;
            SetRenderersEnabled(false);
        }

        public static float SnapScalar(float value)
        {
            return Mathf.Round(value * PixelsPerUnit) / PixelsPerUnit;
        }

        public static Vector3 SnapToPixelGrid(Vector3 position)
        {
            return new Vector3(
                SnapScalar(position.x),
                SnapScalar(position.y),
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyObjectSafe(ref s_arcSprite);
            DestroyObjectSafe(ref s_arcTexture);
            DestroyObjectSafe(ref s_flashSprite);
            DestroyObjectSafe(ref s_flashTexture);
            DestroyObjectSafe(ref s_shardSprite);
            DestroyObjectSafe(ref s_shardTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_arcRenderer == null)
            {
                var arcObj = new GameObject("PrismSlashArc");
                arcObj.transform.SetParent(transform, false);
                _arcRenderer = arcObj.AddComponent<SpriteRenderer>();
                _arcRenderer.sortingOrder = DefaultSortingOrder;
                _arcRenderer.enabled = false;
            }

            _arcRenderer.sprite = s_arcSprite;

            if (_flashRenderer == null)
            {
                var flashObj = new GameObject("PrismRefractionFlash");
                flashObj.transform.SetParent(transform, false);
                _flashRenderer = flashObj.AddComponent<SpriteRenderer>();
                _flashRenderer.sortingOrder = DefaultSortingOrder + 1;
                _flashRenderer.enabled = false;
            }

            _flashRenderer.sprite = s_flashSprite;

            if (_shardRenderers == null || _shardRenderers.Length != PrismShardCount)
            {
                _shardRenderers = new SpriteRenderer[PrismShardCount];
                _shardDirections = new Vector2[PrismShardCount];

                for (int i = 0; i < PrismShardCount; i++)
                {
                    var shardObj = new GameObject("PrismShard_" + i);
                    shardObj.transform.SetParent(transform, false);
                    var renderer = shardObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _shardRenderers[i] = renderer;

                    float angleDeg = -52f + (i * 26f);
                    float angleRad = angleDeg * Mathf.Deg2Rad;
                    _shardDirections[i] = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
                }
            }

            for (int i = 0; i < PrismShardCount; i++)
            {
                if (_shardRenderers[i] != null)
                {
                    _shardRenderers[i].sprite = s_shardSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_arcRenderer != null)
            {
                _arcRenderer.enabled = enabledState;
            }

            if (_flashRenderer != null)
            {
                _flashRenderer.enabled = enabledState;
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    if (_shardRenderers[i] != null)
                    {
                        _shardRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.60f ? 1f : Mathf.Clamp01(1f - ((t - 0.60f) / 0.40f));

            if (_arcRenderer != null)
            {
                float sweepOffset = Mathf.Lerp(-0.25f, 0.375f, easeOut) * _facingSign;
                _arcRenderer.transform.position = SnapToPixelGrid(new Vector3(
                    _originWorld.x + sweepOffset,
                    _originWorld.y,
                    _originWorld.z));
                float scale = Mathf.Lerp(0.75f, 1.30f, easeOut);
                _arcRenderer.transform.localScale = new Vector3(scale * _facingSign, scale, 1f);
                _arcRenderer.color = new Color(0.66f, 0.94f, 1.00f, 0.94f * fadeOut);
            }

            if (_flashRenderer != null)
            {
                _flashRenderer.transform.position = _originWorld;
                float flashScale = Mathf.Lerp(0.45f, 1.25f, Mathf.Clamp01(t * 2.2f));
                _flashRenderer.transform.localScale = new Vector3(flashScale, flashScale, 1f);
                float flashAlpha = t < 0.45f ? Mathf.Clamp01(1f - (t / 0.45f)) : 0f;
                _flashRenderer.color = new Color(0.96f, 0.88f, 1.00f, 0.95f * flashAlpha);
            }

            if (_shardRenderers != null)
            {
                for (int i = 0; i < _shardRenderers.Length; i++)
                {
                    var renderer = _shardRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    Vector2 dir = _shardDirections[i];
                    float dist = Mathf.Lerp(0.125f, 0.875f + (0.0625f * (i % 2)), easeOut);
                    Vector3 shardWorld = new Vector3(
                        _originWorld.x + (dir.x * dist * _facingSign),
                        _originWorld.y + (dir.y * dist),
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(shardWorld);

                    float twinkle = 0.65f + (0.35f * Mathf.Sin((t * 15f) + (i * 1.2f)));
                    Color tint = (i % 2 == 0)
                        ? new Color(0.58f, 0.96f, 1.00f, 0.95f * fadeOut * twinkle)
                        : new Color(0.86f, 0.68f, 1.00f, 0.95f * fadeOut * twinkle);
                    renderer.color = tint;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_arcSprite == null || s_arcTexture == null)
            {
                s_arcTexture = BuildArcTexture();
                s_arcSprite = Sprite.Create(
                    s_arcTexture,
                    new Rect(0, 0, s_arcTexture.width, s_arcTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_flashSprite == null || s_flashTexture == null)
            {
                s_flashTexture = BuildFlashTexture();
                s_flashSprite = Sprite.Create(
                    s_flashTexture,
                    new Rect(0, 0, s_flashTexture.width, s_flashTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_shardSprite == null || s_shardTexture == null)
            {
                s_shardTexture = BuildShardTexture();
                s_shardSprite = Sprite.Create(
                    s_shardTexture,
                    new Rect(0, 0, s_shardTexture.width, s_shardTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildArcTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var brightCore = new Color32(236, 252, 255, 255);
            var cyanEdge = new Color32(124, 224, 255, 235);
            var violetTail = new Color32(194, 146, 255, 190);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float centerX = 8.5f;
            float centerY = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - centerX;
                    float dy = y - centerY;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    if (dx >= 1.5f && dist >= 7.0f && dist <= 11.2f)
                    {
                        if (dist >= 9.4f && dist <= 10.6f)
                        {
                            pixels[(y * size) + x] = brightCore;
                        }
                        else if (dist >= 8.2f)
                        {
                            pixels[(y * size) + x] = cyanEdge;
                        }
                        else
                        {
                            pixels[(y * size) + x] = violetTail;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildFlashTexture()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 255, 255, 255);
            var rim = new Color32(214, 184, 255, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 2.6f)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (manhattan <= 5.2f)
                    {
                        pixels[(y * size) + x] = rim;
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildShardTexture()
        {
            const int size = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(255, 255, 255, 255);
            var prismRim = new Color32(168, 232, 255, 210);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.2f)
                    {
                        pixels[(y * size) + x] = bright;
                    }
                    else if (manhattan <= 2.3f)
                    {
                        pixels[(y * size) + x] = prismRim;
                    }
                    else
                    {
                        pixels[(y * size) + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyObjectSafe<T>(ref T obj) where T : Object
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
    }
}
