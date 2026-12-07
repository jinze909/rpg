using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for azure tidal vortex counter-pulls:
    /// renders a swirling pixel-art azure-cerulean vortex ring, an inner seafoam flash core, and
    /// 6 inward-spiraling seafoam droplets quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed target anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatAzureTidalVortexOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.62f;
        public const int VortexDropletCount = 6;
        private const int DefaultSortingOrder = 53;

        private static RpgLiveCombatAzureTidalVortexOverhaul s_instance;
        private static Texture2D s_vortexTexture;
        private static Sprite s_vortexSprite;
        private static Texture2D s_coreTexture;
        private static Sprite s_coreSprite;
        private static Texture2D s_dropletTexture;
        private static Sprite s_dropletSprite;

        private SpriteRenderer _vortexRenderer;
        private SpriteRenderer _coreRenderer;
        private SpriteRenderer[] _dropletRenderers;

        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatAzureTidalVortexOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer VortexRenderer => _vortexRenderer;
        public SpriteRenderer CoreRenderer => _coreRenderer;
        public int VortexDropletRendererCount => _dropletRenderers != null ? _dropletRenderers.Length : 0;

        public SpriteRenderer GetVortexDropletRenderer(int index)
        {
            if (_dropletRenderers == null || index < 0 || index >= _dropletRenderers.Length)
            {
                return null;
            }

            return _dropletRenderers[index];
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

        public static RpgLiveCombatAzureTidalVortexOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatAzureTidalVortexOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerTidalVortex(worldOrigin, durationSeconds);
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
            if (!_isEffectActive)
            {
                return;
            }

            AdvanceEffect(Time.deltaTime);
        }

        public void TriggerOnTransform(Transform target, float durationSeconds = DefaultDurationSeconds)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                DeactivateEffect();
                return;
            }

            _followTarget = target;
            _hasFollowTarget = true;
            TriggerInternal(target.position, durationSeconds);
        }

        public void TriggerTidalVortex(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            _followTarget = null;
            _hasFollowTarget = false;
            TriggerInternal(worldOrigin, durationSeconds);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (_hasFollowTarget)
            {
                if (_followTarget == null || !_followTarget.gameObject.activeInHierarchy)
                {
                    DeactivateEffect();
                    return;
                }

                _originWorld = SnapToPixelGrid(_followTarget.position);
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
            _followTarget = null;
            _hasFollowTarget = false;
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
            DestroyObjectSafe(ref s_vortexSprite);
            DestroyObjectSafe(ref s_vortexTexture);
            DestroyObjectSafe(ref s_coreSprite);
            DestroyObjectSafe(ref s_coreTexture);
            DestroyObjectSafe(ref s_dropletSprite);
            DestroyObjectSafe(ref s_dropletTexture);
        }

        private void TriggerInternal(Vector3 worldOrigin, float durationSeconds)
        {
            EnsureVisuals();

            _originWorld = SnapToPixelGrid(worldOrigin);
            _activeDurationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isEffectActive = true;

            SetRenderersEnabled(true);
            ApplyFrameState(0f);
        }

        private void EnsureVisuals()
        {
            EnsureCachedSprites();

            if (_vortexRenderer == null)
            {
                var vortexObj = new GameObject("AzureTidalVortexRing");
                vortexObj.transform.SetParent(transform, false);
                _vortexRenderer = vortexObj.AddComponent<SpriteRenderer>();
                _vortexRenderer.sortingOrder = DefaultSortingOrder;
                _vortexRenderer.enabled = false;
            }

            _vortexRenderer.sprite = s_vortexSprite;

            if (_coreRenderer == null)
            {
                var coreObj = new GameObject("SeafoamVortexCore");
                coreObj.transform.SetParent(transform, false);
                _coreRenderer = coreObj.AddComponent<SpriteRenderer>();
                _coreRenderer.sortingOrder = DefaultSortingOrder + 1;
                _coreRenderer.enabled = false;
            }

            _coreRenderer.sprite = s_coreSprite;

            if (_dropletRenderers == null || _dropletRenderers.Length != VortexDropletCount)
            {
                _dropletRenderers = new SpriteRenderer[VortexDropletCount];
                for (int i = 0; i < VortexDropletCount; i++)
                {
                    var dropObj = new GameObject("VortexFoamDroplet_" + i);
                    dropObj.transform.SetParent(transform, false);
                    var renderer = dropObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _dropletRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < VortexDropletCount; i++)
            {
                if (_dropletRenderers[i] != null)
                {
                    _dropletRenderers[i].sprite = s_dropletSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_vortexRenderer != null)
            {
                _vortexRenderer.enabled = enabledState;
            }

            if (_coreRenderer != null)
            {
                _coreRenderer.enabled = enabledState;
            }

            if (_dropletRenderers != null)
            {
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    if (_dropletRenderers[i] != null)
                    {
                        _dropletRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.62f ? 1f : Mathf.Clamp01(1f - ((t - 0.62f) / 0.38f));

            if (_vortexRenderer != null)
            {
                _vortexRenderer.transform.position = _originWorld;
                float scale = Mathf.Lerp(1.38f, 0.72f, easeOut);
                _vortexRenderer.transform.localScale = new Vector3(scale, scale * 0.72f, 1f);
                _vortexRenderer.color = new Color(0.26f, 0.76f, 0.98f, 0.88f * fadeOut);
            }

            if (_coreRenderer != null)
            {
                _coreRenderer.transform.position = _originWorld;
                float coreScale = Mathf.Lerp(0.45f, 1.18f, easeOut);
                _coreRenderer.transform.localScale = new Vector3(coreScale, coreScale * 0.72f, 1f);
                _coreRenderer.color = new Color(0.84f, 0.98f, 1.00f, 0.82f * fadeOut);
            }

            if (_dropletRenderers != null)
            {
                for (int i = 0; i < _dropletRenderers.Length; i++)
                {
                    var renderer = _dropletRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float spiralAngle = ((i * 60f) * Mathf.Deg2Rad) - (t * 4.4f);
                    float radius = Mathf.Lerp(0.875f, 0.1875f, easeOut);
                    float liftY = Mathf.Sin(t * Mathf.PI) * 0.1875f;

                    Vector3 dropWorld = new Vector3(
                        _originWorld.x + (Mathf.Cos(spiralAngle) * radius),
                        _originWorld.y + (Mathf.Sin(spiralAngle) * radius * 0.60f) + liftY,
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(dropWorld);

                    float glint = 0.65f + (0.35f * Mathf.Sin((t * 14f) + (i * 1.1f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(0.82f, 0.98f, 1.00f, 0.94f * fadeOut * glint)
                        : new Color(0.36f, 0.84f, 1.00f, 0.94f * fadeOut * glint);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_vortexSprite == null || s_vortexTexture == null)
            {
                s_vortexTexture = BuildVortexTexture();
                s_vortexSprite = Sprite.Create(
                    s_vortexTexture,
                    new Rect(0, 0, s_vortexTexture.width, s_vortexTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_coreSprite == null || s_coreTexture == null)
            {
                s_coreTexture = BuildCoreTexture();
                s_coreSprite = Sprite.Create(
                    s_coreTexture,
                    new Rect(0, 0, s_coreTexture.width, s_coreTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_dropletSprite == null || s_dropletTexture == null)
            {
                s_dropletTexture = BuildDropletTexture();
                s_dropletSprite = Sprite.Create(
                    s_dropletTexture,
                    new Rect(0, 0, s_dropletTexture.width, s_dropletTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildVortexTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var azure = new Color32(58, 178, 242, 225);
            var foam = new Color32(204, 246, 255, 240);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float angle = Mathf.Atan2(dy, dx);
                    float spiralBand = Mathf.Sin((angle * 2f) + (dist * 0.45f));

                    if (dist >= 6.4f && dist <= 10.6f && spiralBand > -0.25f)
                    {
                        pixels[(y * size) + x] = spiralBand > 0.55f ? foam : azure;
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

        private static Texture2D BuildCoreTexture()
        {
            const int size = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(236, 252, 255, 255);
            var aqua = new Color32(118, 218, 252, 200);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist <= 2.5f)
                    {
                        pixels[(y * size) + x] = bright;
                    }
                    else if (dist <= 5.0f)
                    {
                        pixels[(y * size) + x] = aqua;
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

        private static Texture2D BuildDropletTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(244, 252, 255, 255);
            var rim = new Color32(106, 206, 252, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.0f)
                    {
                        pixels[(y * size) + x] = core;
                    }
                    else if (manhattan <= 2.0f)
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
