using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D harbor wharf mooring lantern atmosphere overhaul:
    /// renders a warm brass hanging mooring lantern gently swaying in the sea breeze along
    /// a pixel-snapped pendulum arc, wrapped in a pulsing salt-mist amber halo and 4 drifting
    /// warm mist motes quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until activated; zero scene-wide Renderer scans; zero legacy IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborWharfMooringLanternSwayOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int MistMoteCount = 4;
        private const int DefaultSortingOrder = 36;

        private static RpgLiveHarborWharfMooringLanternSwayOverhaul s_instance;
        private static Texture2D s_lanternTexture;
        private static Sprite s_lanternSprite;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _lanternRenderer;
        private SpriteRenderer _haloRenderer;
        private SpriteRenderer[] _moteRenderers;

        private Vector3 _anchorWorld;
        private float _swayPhaseSeconds;
        private bool _isLanternActive;

        public static RpgLiveHarborWharfMooringLanternSwayOverhaul Instance => s_instance;
        public bool IsLanternActive => _isLanternActive;
        public float SwayPhaseSeconds => _swayPhaseSeconds;
        public SpriteRenderer LanternRenderer => _lanternRenderer;
        public SpriteRenderer HaloRenderer => _haloRenderer;
        public int MistMoteRendererCount => _moteRenderers != null ? _moteRenderers.Length : 0;

        public SpriteRenderer GetMistMoteRenderer(int index)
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

        public static RpgLiveHarborWharfMooringLanternSwayOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveHarborWharfMooringLanternSwayOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborWharfMooringLanternSwayOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 anchorWorld)
        {
            EnsureLiveInstance().ActivateWharfLantern(anchorWorld);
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
            if (!_isLanternActive)
            {
                return;
            }

            AdvanceSway(Time.deltaTime);
        }

        public void ActivateWharfLantern(Vector3 anchorWorld)
        {
            EnsureVisuals();

            _anchorWorld = SnapToPixelGrid(anchorWorld);
            _swayPhaseSeconds = 0f;
            _isLanternActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_swayPhaseSeconds);
        }

        public void AdvanceSway(float deltaTime)
        {
            if (!_isLanternActive)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                _swayPhaseSeconds += deltaTime;
            }

            ApplyFrameState(_swayPhaseSeconds);
        }

        public void DeactivateWharfLantern()
        {
            _isLanternActive = false;
            _swayPhaseSeconds = 0f;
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
            DestroyObjectSafe(ref s_lanternSprite);
            DestroyObjectSafe(ref s_lanternTexture);
            DestroyObjectSafe(ref s_haloSprite);
            DestroyObjectSafe(ref s_haloTexture);
            DestroyObjectSafe(ref s_moteSprite);
            DestroyObjectSafe(ref s_moteTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_haloRenderer == null)
            {
                var haloObj = new GameObject("WharfLanternSaltMistHalo");
                haloObj.transform.SetParent(transform, false);
                _haloRenderer = haloObj.AddComponent<SpriteRenderer>();
                _haloRenderer.sortingOrder = DefaultSortingOrder;
                _haloRenderer.enabled = false;
            }

            _haloRenderer.sprite = s_haloSprite;

            if (_lanternRenderer == null)
            {
                var lanternObj = new GameObject("WharfMooringLantern");
                lanternObj.transform.SetParent(transform, false);
                _lanternRenderer = lanternObj.AddComponent<SpriteRenderer>();
                _lanternRenderer.sortingOrder = DefaultSortingOrder + 1;
                _lanternRenderer.enabled = false;
            }

            _lanternRenderer.sprite = s_lanternSprite;

            if (_moteRenderers == null || _moteRenderers.Length != MistMoteCount)
            {
                _moteRenderers = new SpriteRenderer[MistMoteCount];
                for (int i = 0; i < MistMoteCount; i++)
                {
                    var moteObj = new GameObject("SaltMistMote_" + i);
                    moteObj.transform.SetParent(transform, false);
                    var renderer = moteObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _moteRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < MistMoteCount; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].sprite = s_moteSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_haloRenderer != null)
            {
                _haloRenderer.enabled = enabledState;
            }

            if (_lanternRenderer != null)
            {
                _lanternRenderer.enabled = enabledState;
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
            float swayAngle = Mathf.Sin(timeSeconds * 1.85f) * 0.16f;
            float pendulumX = Mathf.Sin(swayAngle) * 0.625f;
            float pendulumY = -0.375f + ((1f - Mathf.Cos(swayAngle)) * 0.25f);
            Vector3 lanternWorld = SnapToPixelGrid(new Vector3(
                _anchorWorld.x + pendulumX,
                _anchorWorld.y + pendulumY,
                _anchorWorld.z));

            float pulse = 0.84f + (0.16f * Mathf.Sin(timeSeconds * 3.1f));

            if (_lanternRenderer != null)
            {
                _lanternRenderer.transform.position = lanternWorld;
                _lanternRenderer.color = new Color(1.00f, 0.96f, 0.86f, 1f);
            }

            if (_haloRenderer != null)
            {
                _haloRenderer.transform.position = lanternWorld;
                float haloScale = 1.00f + (0.12f * Mathf.Sin(timeSeconds * 2.4f));
                _haloRenderer.transform.localScale = new Vector3(haloScale, haloScale, 1f);
                _haloRenderer.color = new Color(1.00f, 0.82f, 0.44f, 0.46f * pulse);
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

                    float orbitPhase = (timeSeconds * (0.95f + (0.22f * i))) + (i * 1.57f);
                    float driftX = Mathf.Cos(orbitPhase) * (0.3125f + (0.0625f * i));
                    float driftY = Mathf.Sin(orbitPhase * 1.25f) * 0.25f + 0.0625f;
                    Vector3 moteWorld = SnapToPixelGrid(new Vector3(
                        lanternWorld.x + driftX,
                        lanternWorld.y + driftY,
                        lanternWorld.z));

                    renderer.transform.position = moteWorld;
                    float twinkle = 0.45f + (0.55f * Mathf.Abs(Mathf.Sin((timeSeconds * 2.7f) + (i * 1.3f))));
                    renderer.color = new Color(1.00f, 0.91f, 0.64f, 0.78f * twinkle);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_lanternSprite == null || s_lanternTexture == null)
            {
                s_lanternTexture = BuildLanternTexture();
                s_lanternSprite = Sprite.Create(
                    s_lanternTexture,
                    new Rect(0, 0, s_lanternTexture.width, s_lanternTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_haloSprite == null || s_haloTexture == null)
            {
                s_haloTexture = BuildHaloTexture();
                s_haloSprite = Sprite.Create(
                    s_haloTexture,
                    new Rect(0, 0, s_haloTexture.width, s_haloTexture.height),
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

        private static Texture2D BuildLanternTexture()
        {
            const int width = 10;
            const int height = 14;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var brass = new Color32(158, 120, 62, 255);
            var glassAmber = new Color32(252, 212, 114, 245);
            var flameCore = new Color32(255, 250, 224, 255);

            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isCapOrBase = (y == 1 || y == 2 || y == 10 || y == 11) && x >= 2 && x <= 7;
                    bool isRing = (y == 12 || y == 13) && (x == 4 || x == 5);
                    bool isFrame = y >= 3 && y <= 9 && (x == 2 || x == 7);
                    bool isGlass = y >= 3 && y <= 9 && x >= 3 && x <= 6;
                    bool isFlame = y >= 5 && y <= 7 && (x == 4 || x == 5);

                    if (isFlame)
                    {
                        pixels[(y * width) + x] = flameCore;
                    }
                    else if (isGlass)
                    {
                        pixels[(y * width) + x] = glassAmber;
                    }
                    else if (isCapOrBase || isRing || isFrame)
                    {
                        pixels[(y * width) + x] = brass;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildHaloTexture()
        {
            const int size = 24;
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
                        byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 210f);
                        pixels[(y * size) + x] = new Color32(255, 224, 152, alpha);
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
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 248, 212, 255);
            var rim = new Color32(246, 206, 128, 170);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCore = (x == 1 || x == 2) && (y == 1 || y == 2);
                    bool isRim = (x == 1 || x == 2) || (y == 1 || y == 2);
                    pixels[(y * size) + x] = isCore ? core : (isRim ? rim : clear);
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
