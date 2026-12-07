using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D archive reading-desk candle atmosphere overhaul:
    /// renders a warm flickering tallow-candle flame and amber wax-pool glow paired with 5
    /// slow-drifting candlelit parchment-dust motes floating gently in the warm updraft,
    /// quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until activated; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed candle anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveArchiveCandleDustMoteOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int ParchmentDustCount = 5;
        private const int DefaultSortingOrder = 37;

        private static RpgLiveArchiveCandleDustMoteOverhaul s_instance;
        private static Texture2D s_flameTexture;
        private static Sprite s_flameSprite;
        private static Texture2D s_glowTexture;
        private static Sprite s_glowSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _flameRenderer;
        private SpriteRenderer _glowRenderer;
        private SpriteRenderer[] _moteRenderers;

        private Transform _candleAnchor;
        private bool _hasCandleAnchor;
        private Vector3 _candleTipWorld;
        private float _candleTimeSeconds;
        private bool _isCandleActive;

        public static RpgLiveArchiveCandleDustMoteOverhaul Instance => s_instance;
        public bool IsCandleActive => _isCandleActive;
        public float CandleTimeSeconds => _candleTimeSeconds;
        public SpriteRenderer FlameRenderer => _flameRenderer;
        public SpriteRenderer GlowRenderer => _glowRenderer;
        public int ParchmentDustRendererCount => _moteRenderers != null ? _moteRenderers.Length : 0;

        public SpriteRenderer GetParchmentDustRenderer(int index)
        {
            if (_moteRenderers == null || index < 0 || index >= _moteRenderers.Length)
            {
                return null;
            }

            return _moteRenderers[index];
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

        public static RpgLiveArchiveCandleDustMoteOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveArchiveCandleDustMoteOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveArchiveCandleDustMoteOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 candleTipWorld)
        {
            EnsureLiveInstance().ActivateArchiveCandle(candleTipWorld);
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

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
            if (!_isCandleActive)
            {
                return;
            }

            AdvanceCandlelight(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform candleAnchor)
        {
            if (candleAnchor == null || !candleAnchor.gameObject.activeInHierarchy)
            {
                DeactivateArchiveCandle();
                return;
            }

            _candleAnchor = candleAnchor;
            _hasCandleAnchor = true;
            ActivateInternal(candleAnchor.position);
        }

        public void ActivateArchiveCandle(Vector3 candleTipWorld)
        {
            _candleAnchor = null;
            _hasCandleAnchor = false;
            ActivateInternal(candleTipWorld);
        }

        public void AdvanceCandlelight(float deltaTime)
        {
            if (!_isCandleActive)
            {
                return;
            }

            if (_hasCandleAnchor)
            {
                if (_candleAnchor == null || !_candleAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateArchiveCandle();
                    return;
                }

                _candleTipWorld = SnapToPixelGrid(_candleAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _candleTimeSeconds += deltaTime;
            }

            ApplyFrameState(_candleTimeSeconds);
        }

        public void DeactivateArchiveCandle()
        {
            _isCandleActive = false;
            _candleTimeSeconds = 0f;
            _candleAnchor = null;
            _hasCandleAnchor = false;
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
            DestroyObjectSafe(ref s_flameSprite);
            DestroyObjectSafe(ref s_flameTexture);
            DestroyObjectSafe(ref s_glowSprite);
            DestroyObjectSafe(ref s_glowTexture);
            DestroyObjectSafe(ref s_moteSprite);
            DestroyObjectSafe(ref s_moteTexture);
        }

        private void ActivateInternal(Vector3 candleTipWorld)
        {
            EnsureVisuals();

            _candleTipWorld = SnapToPixelGrid(candleTipWorld);
            _candleTimeSeconds = 0f;
            _isCandleActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_candleTimeSeconds);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_glowRenderer == null)
            {
                var glowObj = new GameObject("ArchiveCandleGlow");
                glowObj.transform.SetParent(transform, false);
                _glowRenderer = glowObj.AddComponent<SpriteRenderer>();
                _glowRenderer.sortingOrder = DefaultSortingOrder;
                _glowRenderer.enabled = false;
            }

            _glowRenderer.sprite = s_glowSprite;

            if (_flameRenderer == null)
            {
                var flameObj = new GameObject("ArchiveCandleFlame");
                flameObj.transform.SetParent(transform, false);
                _flameRenderer = flameObj.AddComponent<SpriteRenderer>();
                _flameRenderer.sortingOrder = DefaultSortingOrder + 1;
                _flameRenderer.enabled = false;
            }

            _flameRenderer.sprite = s_flameSprite;

            if (_moteRenderers == null || _moteRenderers.Length != ParchmentDustCount)
            {
                _moteRenderers = new SpriteRenderer[ParchmentDustCount];
                for (int i = 0; i < ParchmentDustCount; i++)
                {
                    var moteObj = new GameObject("ArchiveParchmentDust_" + i);
                    moteObj.transform.SetParent(transform, false);
                    var renderer = moteObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _moteRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < ParchmentDustCount; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].sprite = s_moteSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_glowRenderer != null)
            {
                _glowRenderer.enabled = enabledState;
            }

            if (_flameRenderer != null)
            {
                _flameRenderer.enabled = enabledState;
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null)
                    {
                        _moteRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            float flicker = 0.86f + (0.14f * Mathf.Sin(timeSeconds * 7.2f));

            if (_flameRenderer != null)
            {
                _flameRenderer.transform.position = _candleTipWorld;
                float stretchY = 0.94f + (0.12f * Mathf.Sin(timeSeconds * 6.5f));
                _flameRenderer.transform.localScale = new Vector3(1f, stretchY, 1f);
                _flameRenderer.color = new Color(1.00f, 0.94f, 0.72f, 0.96f * flicker);
            }

            if (_glowRenderer != null)
            {
                _glowRenderer.transform.position = _candleTipWorld;
                float glowScale = 1.00f + (0.09f * Mathf.Sin(timeSeconds * 3.4f));
                _glowRenderer.transform.localScale = new Vector3(glowScale, glowScale, 1f);
                _glowRenderer.color = new Color(1.00f, 0.82f, 0.44f, 0.45f * flicker);
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    var renderer = _moteRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float cycle = Mathf.Repeat((timeSeconds * (0.42f + (0.09f * i))) + (i * 0.20f), 1f);
                    float swayX = (Mathf.Sin((cycle * Mathf.PI * 2f) + (i * 1.3f)) * 0.25f) + ((i - 2) * 0.125f);
                    float liftY = 0.125f + (cycle * 0.8125f);
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _candleTipWorld.x + swayX,
                        _candleTipWorld.y + liftY,
                        _candleTipWorld.z));

                    float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.76f;
                    renderer.color = new Color(1.00f, 0.93f, 0.70f, alpha);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_flameSprite == null || s_flameTexture == null)
            {
                s_flameTexture = BuildFlameTexture();
                s_flameSprite = Sprite.Create(
                    s_flameTexture,
                    new Rect(0, 0, s_flameTexture.width, s_flameTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_glowSprite == null || s_glowTexture == null)
            {
                s_glowTexture = BuildGlowTexture();
                s_glowSprite = Sprite.Create(
                    s_glowTexture,
                    new Rect(0, 0, s_glowTexture.width, s_glowTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_moteSprite == null || s_moteTexture == null)
            {
                s_moteTexture = BuildMoteTexture();
                s_moteSprite = Sprite.Create(
                    s_moteTexture,
                    new Rect(0, 0, s_moteTexture.width, s_moteTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildFlameTexture()
        {
            const int width = 6;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var whiteCore = new Color32(255, 252, 232, 255);
            var amberMid = new Color32(252, 198, 86, 240);
            var tipOrange = new Color32(236, 134, 48, 210);

            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isCore = (x == 2 || x == 3) && (y >= 1 && y <= 4);
                    bool isMid = (x >= 1 && x <= 4 && y >= 1 && y <= 5) || ((x == 2 || x == 3) && y == 6);
                    bool isTip = (x == 2 || x == 3) && y == 7;

                    if (isCore)
                    {
                        pixels[(y * width) + x] = whiteCore;
                    }
                    else if (isMid)
                    {
                        pixels[(y * width) + x] = amberMid;
                    }
                    else if (isTip)
                    {
                        pixels[(y * width) + x] = tipOrange;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildGlowTexture()
        {
            const int size = 22;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float maxRadius = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist <= maxRadius)
                    {
                        float falloff = Mathf.Clamp01(1f - (dist / maxRadius));
                        byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 190f);
                        pixels[(y * size) + x] = new Color32(255, 214, 132, alpha);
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

        private static Texture2D BuildMoteTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 246, 206, 255);
            var rim = new Color32(240, 212, 146, 170);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x == 1 && y == 1)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (x == 1 || y == 1)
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
