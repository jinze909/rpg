using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D harbor watchtower/pier atmosphere overhaul:
    /// renders a crisp pixel-art crimson-and-ivory maritime signal pennant rippling smoothly in
    /// the sea breeze, paired with a warm brass masthead finial glint and 3 drifting breeze motes
    /// quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until activated; zero scene-wide Renderer scans; zero legacy IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveHarborSignalFlagBreezeOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const int BreezeMoteCount = 3;
        private const int DefaultSortingOrder = 38;

        private static RpgLiveHarborSignalFlagBreezeOverhaul s_instance;
        private static Texture2D s_pennantTexture;
        private static Sprite s_pennantSprite;
        private static Texture2D s_finialTexture;
        private static Sprite s_finialSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _pennantRenderer;
        private SpriteRenderer _finialRenderer;
        private SpriteRenderer[] _moteRenderers;

        private Transform _mastAnchor;
        private bool _hasMastAnchor;
        private Vector3 _mastTopWorld;
        private float _breezeTimeSeconds;
        private bool _isFlagActive;

        public static RpgLiveHarborSignalFlagBreezeOverhaul Instance =>
            RpgLazyEffectHost.CanCreate ? EnsureLiveInstance() : s_instance;
        public bool IsFlagActive => _isFlagActive;
        public float BreezeTimeSeconds => _breezeTimeSeconds;
        public Transform MastAnchor => _mastAnchor;
        public SpriteRenderer PennantRenderer => _pennantRenderer;
        public SpriteRenderer FinialRenderer => _finialRenderer;
        public int BreezeMoteRendererCount => _moteRenderers != null ? _moteRenderers.Length : 0;

        public SpriteRenderer GetBreezeMoteRenderer(int index)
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

        public static RpgLiveHarborSignalFlagBreezeOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var host = new GameObject("RpgLiveHarborSignalFlagBreezeOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
            return s_instance;
        }

        public static void ActivateGlobal(Vector3 mastTopWorld)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.ActivateSignalFlag(mastTopWorld);
            }
        }

        public static void ActivateGlobalOnTransform(Transform mastAnchor)
        {
            var instance = EnsureLiveInstance();
            if (instance != null)
            {
                instance.ActivateOnTransform(mastAnchor);
            }
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }

                return;
            }

            s_instance = this;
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
            if (!_isFlagActive)
            {
                return;
            }

            AdvanceBreeze(Time.deltaTime);
        }

        public void ActivateSignalFlag(Vector3 mastTopWorld)
        {
            EnsureVisuals();

            _mastAnchor = null;
            _hasMastAnchor = false;
            _mastTopWorld = SnapToPixelGrid(mastTopWorld);
            _breezeTimeSeconds = 0f;
            _isFlagActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_breezeTimeSeconds);
        }

        public void ActivateOnTransform(Transform mastAnchor)
        {
            if (mastAnchor == null || !mastAnchor.gameObject.activeInHierarchy)
            {
                DeactivateSignalFlag();
                return;
            }

            EnsureVisuals();

            _mastAnchor = mastAnchor;
            _hasMastAnchor = true;
            _mastTopWorld = SnapToPixelGrid(mastAnchor.position);
            _breezeTimeSeconds = 0f;
            _isFlagActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(_breezeTimeSeconds);
        }

        public void AdvanceBreeze(float deltaTime)
        {
            if (!_isFlagActive)
            {
                return;
            }

            if (_hasMastAnchor)
            {
                if (_mastAnchor == null || !_mastAnchor.gameObject.activeInHierarchy)
                {
                    DeactivateSignalFlag();
                    return;
                }

                _mastTopWorld = SnapToPixelGrid(_mastAnchor.position);
            }

            if (deltaTime > 0f)
            {
                _breezeTimeSeconds += deltaTime;
            }

            ApplyFrameState(_breezeTimeSeconds);
        }

        public void DeactivateSignalFlag()
        {
            _isFlagActive = false;
            _breezeTimeSeconds = 0f;
            _mastAnchor = null;
            _hasMastAnchor = false;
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
            DestroyObjectSafe(ref s_pennantSprite);
            DestroyObjectSafe(ref s_pennantTexture);
            DestroyObjectSafe(ref s_finialSprite);
            DestroyObjectSafe(ref s_finialTexture);
            DestroyObjectSafe(ref s_moteSprite);
            DestroyObjectSafe(ref s_moteTexture);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_pennantRenderer == null)
            {
                var pennantObj = new GameObject("HarborSignalPennant");
                pennantObj.transform.SetParent(transform, false);
                _pennantRenderer = pennantObj.AddComponent<SpriteRenderer>();
                _pennantRenderer.sortingOrder = DefaultSortingOrder;
                _pennantRenderer.enabled = false;
            }

            _pennantRenderer.sprite = s_pennantSprite;

            if (_finialRenderer == null)
            {
                var finialObj = new GameObject("MastheadFinialGlint");
                finialObj.transform.SetParent(transform, false);
                _finialRenderer = finialObj.AddComponent<SpriteRenderer>();
                _finialRenderer.sortingOrder = DefaultSortingOrder + 1;
                _finialRenderer.enabled = false;
            }

            _finialRenderer.sprite = s_finialSprite;

            if (_moteRenderers == null || _moteRenderers.Length != BreezeMoteCount)
            {
                _moteRenderers = new SpriteRenderer[BreezeMoteCount];
                for (int i = 0; i < BreezeMoteCount; i++)
                {
                    var moteObj = new GameObject("SeaBreezeMote_" + i);
                    moteObj.transform.SetParent(transform, false);
                    var renderer = moteObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _moteRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < BreezeMoteCount; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].sprite = s_moteSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_pennantRenderer != null)
            {
                _pennantRenderer.enabled = enabledState;
            }

            if (_finialRenderer != null)
            {
                _finialRenderer.enabled = enabledState;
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
            if (_pennantRenderer != null)
            {
                float flutterY = Mathf.Sin(timeSeconds * 4.2f) * 0.0625f;
                _pennantRenderer.transform.position = SnapToPixelGrid(new Vector3(
                    _mastTopWorld.x + 0.50f,
                    _mastTopWorld.y - 0.125f + flutterY,
                    _mastTopWorld.z));
                float stretchX = 1.00f + (0.09f * Mathf.Sin(timeSeconds * 3.8f));
                float waveY = 1.00f + (0.06f * Mathf.Cos(timeSeconds * 4.6f));
                _pennantRenderer.transform.localScale = new Vector3(stretchX, waveY, 1f);
                _pennantRenderer.color = Color.white;
            }

            if (_finialRenderer != null)
            {
                _finialRenderer.transform.position = SnapToPixelGrid(new Vector3(
                    _mastTopWorld.x,
                    _mastTopWorld.y + 0.125f,
                    _mastTopWorld.z));
                float glint = 0.50f + (0.50f * Mathf.Sin(timeSeconds * 3.2f));
                _finialRenderer.color = new Color(1.00f, 0.94f, 0.68f, 0.45f + (0.50f * glint));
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

                    float cycle = Mathf.Repeat((timeSeconds * (0.65f + (0.18f * i))) + (i * 0.33f), 1f);
                    float driftX = 0.1875f + (cycle * 1.125f);
                    float driftY = (Mathf.Sin((cycle * Mathf.PI * 2f) + i) * 0.1875f) + (0.0625f * (i - 1));
                    renderer.transform.position = SnapToPixelGrid(new Vector3(
                        _mastTopWorld.x + driftX,
                        _mastTopWorld.y + driftY,
                        _mastTopWorld.z));

                    float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.72f;
                    renderer.color = new Color(0.92f, 0.96f, 1.00f, alpha);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_pennantSprite == null || s_pennantTexture == null)
            {
                s_pennantTexture = BuildPennantTexture();
                s_pennantSprite = Sprite.Create(
                    s_pennantTexture,
                    new Rect(0, 0, s_pennantTexture.width, s_pennantTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_finialSprite == null || s_finialTexture == null)
            {
                s_finialTexture = BuildFinialTexture();
                s_finialSprite = Sprite.Create(
                    s_finialTexture,
                    new Rect(0, 0, s_finialTexture.width, s_finialTexture.height),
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

        private static Texture2D BuildPennantTexture()
        {
            const int width = 16;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var crimson = new Color32(198, 56, 62, 255);
            var crimsonShade = new Color32(152, 38, 46, 255);
            var ivoryStripe = new Color32(246, 238, 214, 255);

            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 0; x < width; x++)
            {
                int halfSpan = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(3.5f, 0.8f, x / (float)(width - 1))));
                int minY = Mathf.Max(0, 4 - halfSpan);
                int maxY = Mathf.Min(height - 1, 3 + halfSpan);
                for (int y = minY; y <= maxY; y++)
                {
                    if (y == 3 || y == 4)
                    {
                        pixels[(y * width) + x] = ivoryStripe;
                    }
                    else if (y == minY)
                    {
                        pixels[(y * width) + x] = crimsonShade;
                    }
                    else
                    {
                        pixels[(y * width) + x] = crimson;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildFinialTexture()
        {
            const int size = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 252, 224, 255);
            var brass = new Color32(228, 184, 92, 220);

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCore = (x == 2 || x == 3) && (y == 2 || y == 3);
                    bool isCross = ((x == 2 || x == 3) && (y >= 1 && y <= 4))
                        || ((y == 2 || y == 3) && (x >= 1 && x <= 4));
                    pixels[(y * size) + x] = isCore ? core : (isCross ? brass : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMoteTexture()
        {
            const int width = 4;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var bright = new Color32(240, 248, 255, 235);
            var tail = new Color32(190, 218, 245, 145);
            var pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[(y * width) + x] = x >= 2 ? bright : tail;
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
