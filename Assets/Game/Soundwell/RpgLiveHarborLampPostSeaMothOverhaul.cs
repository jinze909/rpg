using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D harbor dockside lamp-post dusk atmosphere overhaul:
    /// renders a warm golden-honey lamp-glow halo encircled by 4 fluttering pale-cream pixel-art
    /// sea-moths orbiting along figure-eight paths with flickering wingbeats quantized to the
    /// 1/16 pixel grid (FilterMode.Point). Dormant until activated; zero scene-wide Renderer scans; zero IMGUI;
    /// automatically deactivates if a followed lamp anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborLampPostSeaMothOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int SeaMothCount = 4;
        private const int DefaultSortingOrder = 39;

        private static RpgLiveHarborLampPostSeaMothOverhaul s_instance;
        private static Texture2D s_haloTexture;
        private static Sprite s_haloSprite;
        private static Texture2D s_mothTexture;
        private static Sprite s_mothSprite;

        private SpriteRenderer _haloRenderer;
        private SpriteRenderer[] _mothRenderers;

        private Transform _lampAnchor;
        private bool _hasLampAnchor;
        private Vector3 _lampHeadWorld;
        private float _flutterTimeSeconds;
        private bool _isLampActive;

        public static RpgLiveHarborLampPostSeaMothOverhaul Instance => s_instance;
        public bool IsLampActive => _isLampActive;
        public float FlutterTimeSeconds => _flutterTimeSeconds;
        public SpriteRenderer HaloRenderer => _haloRenderer;
        public int SeaMothRendererCount => _mothRenderers != null ? _mothRenderers.Length : 0;

        public SpriteRenderer GetSeaMothRenderer(int index)
        {
            if (_mothRenderers == null || index < 0 || index >= _mothRenderers.Length)
            {
                return null;
            }

            return _mothRenderers[index];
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

        public static RpgLiveHarborLampPostSeaMothOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveHarborLampPostSeaMothOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 lampHeadWorld)
        {
            EnsureLiveInstance().ActivateLampMoths(lampHeadWorld);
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
            if (!_isLampActive)
            {
                return;
            }

            AdvanceFlutter(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform lampAnchor)
        {
            if (lampAnchor == null || !lampAnchor.gameObject.activeInHierarchy)
            {
                DeactivateLampMoths();
                return;
            }

            _lampAnchor = lampAnchor;
            _hasLampAnchor = true;
            ActivateInternal(lampAnchor.position);
        }

        public void ActivateLampMoths(Vector3 lampHeadWorld)
        {
            _lampAnchor = null;
            _hasLampAnchor = false;
            ActivateInternal(lampHeadWorld);
        }

        public void AdvanceFlutter(float deltaTime)
        {
            if (!_isLampActive)
            {
                return;
            }

            if (_hasLampAnchor)
            {
                if (_lampAnchor == null || !_lampAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateLampMoths();
                    return;
                }

                _lampHeadWorld = SnapToPixelGrid(_lampAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _flutterTimeSeconds += deltaTime;
            }

            ApplyFrameState(_flutterTimeSeconds);
        }

        public void DeactivateLampMoths()
        {
            _isLampActive = false;
            _flutterTimeSeconds = 0f;
            _lampAnchor = null;
            _hasLampAnchor = false;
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
            DestroyObjectSafe(ref s_haloSprite);
            DestroyObjectSafe(ref s_haloTexture);
            DestroyObjectSafe(ref s_mothSprite);
            DestroyObjectSafe(ref s_mothTexture);
        }

        private void ActivateInternal(Vector3 lampHeadWorld)
        {
            EnsureVisuals();

            _lampHeadWorld = SnapToPixelGrid(lampHeadWorld);
            _flutterTimeSeconds = 0f;
            _isLampActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_flutterTimeSeconds);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_haloRenderer == null)
            {
                var haloObj = new GameObject("DocksideLampHoneyHalo");
                haloObj.transform.SetParent(transform, false);
                _haloRenderer = haloObj.AddComponent<SpriteRenderer>();
                _haloRenderer.sortingOrder = DefaultSortingOrder;
                _haloRenderer.enabled = false;
            }

            _haloRenderer.sprite = s_haloSprite;

            if (_mothRenderers == null || _mothRenderers.Length != SeaMothCount)
            {
                _mothRenderers = new SpriteRenderer[SeaMothCount];
                for (int i = 0; i < SeaMothCount; i++)
                {
                    var mothObj = new GameObject("DocksideSeaMoth_" + i);
                    mothObj.transform.SetParent(transform, false);
                    var renderer = mothObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 1;
                    renderer.enabled = false;
                    _mothRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < SeaMothCount; i++)
            {
                if (_mothRenderers[i] != null)
                {
                    _mothRenderers[i].sprite = s_mothSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_haloRenderer != null)
            {
                _haloRenderer.enabled = enabledState;
            }

            if (_mothRenderers != null)
            {
                for (int i = 0; i < _mothRenderers.Length; i++)
                {
                    if (_mothRenderers[i] != null)
                    {
                        _mothRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            if (_haloRenderer != null)
            {
                _haloRenderer.transform.position = _lampHeadWorld;
                float pulse = 1.00f + (0.08f * Mathf.Sin(timeSeconds * 2.5f));
                _haloRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
                float alpha = 0.42f + (0.10f * Mathf.Sin(timeSeconds * 3.3f));
                _haloRenderer.color = new Color(1.00f, 0.86f, 0.50f, alpha);
            }

            if (_mothRenderers != null)
            {
                for (int i = 0; i < _mothRenderers.Length; i++)
                {
                    var renderer = _mothRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float speed = 1.55f + (0.28f * i);
                    float phase = (timeSeconds * speed) + (i * 1.57f);
                    float radiusX = 0.375f + (0.0625f * (i % 2));
                    float radiusY = 0.250f + (0.0625f * ((i + 1) % 2));

                    float offsetX = Mathf.Sin(phase) * radiusX;
                    float offsetY = Mathf.Sin(phase * 2f) * radiusY * 0.65f;
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _lampHeadWorld.x + offsetX,
                        _lampHeadWorld.y + offsetY,
                        _lampHeadWorld.z));

                    float wingBeat = 0.55f + (0.45f * Mathf.Abs(Mathf.Sin((timeSeconds * 16f) + (i * 1.3f))));
                    renderer.transform.localScale = new Vector3(1f, wingBeat, 1f);
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.96f, 0.84f, 0.92f)
                        : new Color(0.96f, 0.90f, 0.72f, 0.88f);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_haloSprite == null || s_haloTexture == null)
            {
                s_haloTexture = BuildHaloTexture();
                s_haloSprite = Sprite.Create(
                    s_haloTexture,
                    new Rect(0, 0, s_haloTexture.width, s_haloTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_mothSprite == null || s_mothTexture == null)
            {
                s_mothTexture = BuildMothTexture();
                s_mothSprite = Sprite.Create(
                    s_mothTexture,
                    new Rect(0, 0, s_mothTexture.width, s_mothTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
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
                        byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 195f);
                        pixels[(y * size) + x] = new Color32(255, 224, 146, alpha);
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

        private static Texture2D BuildMothTexture()
        {
            const int width = 6;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var wing = new Color32(252, 244, 218, 255);
            var body = new Color32(182, 146, 94, 255);

            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isBody = (x == 2 || x == 3) && (y == 1 || y == 2);
                    bool isWing = ((x == 0 || x == 1 || x == 4 || x == 5) && (y == 1 || y == 2))
                        || ((x == 1 || x == 4) && y == 3);
                    if (isBody)
                    {
                        pixels[(y * width) + x] = body;
                    }
                    else if (isWing)
                    {
                        pixels[(y * width) + x] = wing;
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
