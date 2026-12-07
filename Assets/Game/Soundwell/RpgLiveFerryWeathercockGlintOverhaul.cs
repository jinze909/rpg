using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D ferry pier & bell-tower roofline atmosphere overhaul:
    /// renders a sunlit brass weathercock glint sparkle that flashes rhythmically at the spire
    /// peak, accompanied by 4 slow-drifting ivory sea-breeze cloud wisps quantized to the 1/16
    /// pixel grid (FilterMode.Point). Dormant until activated; zero scene-wide Renderer scans; zero IMGUI;
    /// automatically deactivates if a followed spire anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFerryWeathercockGlintOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int CloudWispCount = 4;
        private const int DefaultSortingOrder = 40;

        private static RpgLiveFerryWeathercockGlintOverhaul s_instance;
        private static Texture2D s_glintTexture;
        private static Sprite s_glintSprite;
        private static Texture2D s_wispTexture;
        private static Sprite s_wispSprite;

        private SpriteRenderer _glintRenderer;
        private SpriteRenderer[] _wispRenderers;

        private Transform _spireAnchor;
        private bool _hasSpireAnchor;
        private Vector3 _spireTopWorld;
        private float _skyTimeSeconds;
        private bool _isSkyActive;

        public static RpgLiveFerryWeathercockGlintOverhaul Instance => s_instance;
        public bool IsSkyActive => _isSkyActive;
        public float SkyTimeSeconds => _skyTimeSeconds;
        public SpriteRenderer GlintRenderer => _glintRenderer;
        public int CloudWispRendererCount => _wispRenderers != null ? _wispRenderers.Length : 0;

        public SpriteRenderer GetCloudWispRenderer(int index)
        {
            if (_wispRenderers == null || index < 0 || index >= _wispRenderers.Length)
            {
                return null;
            }

            return _wispRenderers[index];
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

        public static RpgLiveFerryWeathercockGlintOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveFerryWeathercockGlintOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 spireTopWorld)
        {
            EnsureLiveInstance().ActivateWeathercockGlint(spireTopWorld);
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
            if (!_isSkyActive)
            {
                return;
            }

            AdvanceSkyDrift(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform spireAnchor)
        {
            if (spireAnchor == null || !spireAnchor.gameObject.activeInHierarchy)
            {
                DeactivateWeathercockGlint();
                return;
            }

            _spireAnchor = spireAnchor;
            _hasSpireAnchor = true;
            ActivateInternal(spireAnchor.position);
        }

        public void ActivateWeathercockGlint(Vector3 spireTopWorld)
        {
            _spireAnchor = null;
            _hasSpireAnchor = false;
            ActivateInternal(spireTopWorld);
        }

        public void AdvanceSkyDrift(float deltaTime)
        {
            if (!_isSkyActive)
            {
                return;
            }

            if (_hasSpireAnchor)
            {
                if (_spireAnchor == null || !_spireAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateWeathercockGlint();
                    return;
                }

                _spireTopWorld = SnapToPixelGrid(_spireAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _skyTimeSeconds += deltaTime;
            }

            ApplyFrameState(_skyTimeSeconds);
        }

        public void DeactivateWeathercockGlint()
        {
            _isSkyActive = false;
            _skyTimeSeconds = 0f;
            _spireAnchor = null;
            _hasSpireAnchor = false;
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
            DestroyObjectSafe(ref s_glintSprite);
            DestroyObjectSafe(ref s_glintTexture);
            DestroyObjectSafe(ref s_wispSprite);
            DestroyObjectSafe(ref s_wispTexture);
        }

        private void ActivateInternal(Vector3 spireTopWorld)
        {
            EnsureVisuals();

            _spireTopWorld = SnapToPixelGrid(spireTopWorld);
            _skyTimeSeconds = 0f;
            _isSkyActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_skyTimeSeconds);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_glintRenderer == null)
            {
                var glintObj = new GameObject("WeathercockBrassGlint");
                glintObj.transform.SetParent(transform, false);
                _glintRenderer = glintObj.AddComponent<SpriteRenderer>();
                _glintRenderer.sortingOrder = DefaultSortingOrder + 1;
                _glintRenderer.enabled = false;
            }

            _glintRenderer.sprite = s_glintSprite;

            if (_wispRenderers == null || _wispRenderers.Length != CloudWispCount)
            {
                _wispRenderers = new SpriteRenderer[CloudWispCount];
                for (int i = 0; i < CloudWispCount; i++)
                {
                    var wispObj = new GameObject("SpireCloudWisp_" + i);
                    wispObj.transform.SetParent(transform, false);
                    var renderer = wispObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder;
                    renderer.enabled = false;
                    _wispRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < CloudWispCount; i++)
            {
                if (_wispRenderers[i] != null)
                {
                    _wispRenderers[i].sprite = s_wispSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_glintRenderer != null)
            {
                _glintRenderer.enabled = enabledState;
            }

            if (_wispRenderers != null)
            {
                for (int i = 0; i < _wispRenderers.Length; i++)
                {
                    if (_wispRenderers[i] != null)
                    {
                        _wispRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float timeSeconds)
        {
            if (_glintRenderer != null)
            {
                _glintRenderer.transform.position = _spireTopWorld;
                float flashWave = 0.5f + (0.5f * Mathf.Sin(timeSeconds * 3.4f));
                float scale = Mathf.Lerp(0.65f, 1.30f, flashWave * flashWave);
                _glintRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _glintRenderer.color = new Color(1.00f, 0.96f, 0.72f, 0.35f + (0.62f * flashWave));
            }

            if (_wispRenderers != null)
            {
                for (int i = 0; i < _wispRenderers.Length; i++)
                {
                    var renderer = _wispRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float cycle = Mathf.Repeat((timeSeconds * (0.28f + (0.06f * i))) + (i * 0.25f), 1f);
                    float driftX = Mathf.Lerp(-0.9375f, 1.0625f, cycle);
                    float offsetY = 0.25f + (0.1875f * i) + (Mathf.Sin((cycle * Mathf.PI * 2f) + i) * 0.0625f);
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _spireTopWorld.x + driftX,
                        _spireTopWorld.y + offsetY,
                        _spireTopWorld.z));

                    float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.52f;
                    renderer.color = new Color(0.96f, 0.98f, 1.00f, alpha);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_glintSprite == null || s_glintTexture == null)
            {
                s_glintTexture = BuildGlintTexture();
                s_glintSprite = Sprite.Create(
                    s_glintTexture,
                    new Rect(0, 0, s_glintTexture.width, s_glintTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_wispSprite == null || s_wispTexture == null)
            {
                s_wispTexture = BuildWispTexture();
                s_wispSprite = Sprite.Create(
                    s_wispTexture,
                    new Rect(0, 0, s_wispTexture.width, s_wispTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildGlintTexture()
        {
            const int size = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 254, 234, 255);
            var ray = new Color32(248, 212, 118, 220);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCore = (x == 3 || x == 4) && (y == 3 || y == 4);
                    bool isRay = ((x == 3 || x == 4) && (y >= 0 && y <= 7))
                        || ((y == 3 || y == 4) && (x >= 0 && x <= 7));
                    pixels[(y * size) + x] = isCore ? core : (isRay ? ray : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildWispTexture()
        {
            const int width = 14;
            const int height = 4;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(246, 250, 255, 225);
            var soft = new Color32(214, 232, 248, 145);

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isCore = (y == 1 || y == 2) && (x >= 3 && x <= 10);
                    bool isSoft = (y == 1 || y == 2) && (x >= 1 && x <= 12)
                        || (y == 3 && x >= 4 && x <= 9);
                    pixels[(y * width) + x] = isCore ? bright : (isSoft ? soft : clear);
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
