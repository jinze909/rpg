using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for radiant dawnbreak lotus pulses:
    /// renders a blooming pixel-art 8-petal rose-gold dawnbreak lotus crest, a warm pearlescent
    /// sunrise ring, and 6 rising rose-gold pollen motes quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed target anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatDawnbreakLotusPulseOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.68f;
        public const int PollenMoteCount = 6;
        private const int DefaultSortingOrder = 55;

        private static RpgLiveCombatDawnbreakLotusPulseOverhaul s_instance;
        private static Texture2D s_lotusTexture;
        private static Sprite s_lotusSprite;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _lotusRenderer;
        private SpriteRenderer _ringRenderer;
        private SpriteRenderer[] _moteRenderers;

        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatDawnbreakLotusPulseOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer LotusRenderer => _lotusRenderer;
        public SpriteRenderer RingRenderer => _ringRenderer;
        public int PollenMoteRendererCount => _moteRenderers != null ? _moteRenderers.Length : 0;

        public SpriteRenderer GetPollenMoteRenderer(int index)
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

        public static RpgLiveCombatDawnbreakLotusPulseOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatDawnbreakLotusPulseOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerDawnbreakPulse(worldOrigin, durationSeconds);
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

        public void TriggerDawnbreakPulse(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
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
            DestroyObjectSafe(ref s_lotusSprite);
            DestroyObjectSafe(ref s_lotusTexture);
            DestroyObjectSafe(ref s_ringSprite);
            DestroyObjectSafe(ref s_ringTexture);
            DestroyObjectSafe(ref s_moteSprite);
            DestroyObjectSafe(ref s_moteTexture);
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

            if (_ringRenderer == null)
            {
                var ringObj = new GameObject("DawnbreakSunriseRing");
                ringObj.transform.SetParent(transform, false);
                _ringRenderer = ringObj.AddComponent<SpriteRenderer>();
                _ringRenderer.sortingOrder = DefaultSortingOrder;
                _ringRenderer.enabled = false;
            }

            _ringRenderer.sprite = s_ringSprite;

            if (_lotusRenderer == null)
            {
                var lotusObj = new GameObject("DawnbreakLotusCrest");
                lotusObj.transform.SetParent(transform, false);
                _lotusRenderer = lotusObj.AddComponent<SpriteRenderer>();
                _lotusRenderer.sortingOrder = DefaultSortingOrder + 1;
                _lotusRenderer.enabled = false;
            }

            _lotusRenderer.sprite = s_lotusSprite;

            if (_moteRenderers == null || _moteRenderers.Length != PollenMoteCount)
            {
                _moteRenderers = new SpriteRenderer[PollenMoteCount];
                for (int i = 0; i < PollenMoteCount; i++)
                {
                    var moteObj = new GameObject("DawnbreakPollenMote_" + i);
                    moteObj.transform.SetParent(transform, false);
                    var renderer = moteObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _moteRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < PollenMoteCount; i++)
            {
                if (_moteRenderers[i] != null)
                {
                    _moteRenderers[i].sprite = s_moteSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_ringRenderer != null)
            {
                _ringRenderer.enabled = enabledState;
            }

            if (_lotusRenderer != null)
            {
                _lotusRenderer.enabled = enabledState;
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

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.62f ? 1f : Mathf.Clamp01(1f - ((t - 0.62f) / 0.38f));

            if (_lotusRenderer != null)
            {
                _lotusRenderer.transform.position = _originWorld;
                float scale = Mathf.Lerp(0.50f, 1.36f, easeOut);
                _lotusRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _lotusRenderer.color = new Color(1.00f, 0.86f, 0.78f, 0.94f * fadeOut);
            }

            if (_ringRenderer != null)
            {
                _ringRenderer.transform.position = _originWorld;
                float ringScale = Mathf.Lerp(0.65f, 1.58f, easeOut);
                _ringRenderer.transform.localScale = new Vector3(ringScale, ringScale * 0.78f, 1f);
                _ringRenderer.color = new Color(1.00f, 0.94f, 0.82f, 0.68f * fadeOut);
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

                    float angle = ((i * 60f) * Mathf.Deg2Rad) + (t * 1.8f);
                    float radius = Mathf.Lerp(0.25f, 0.8125f, easeOut);
                    float liftY = easeOut * (0.4375f + (0.0625f * (i % 3)));
                    Vector3 moteWorld = new Vector3(
                        _originWorld.x + (Mathf.Cos(angle) * radius),
                        _originWorld.y + (Mathf.Sin(angle) * radius * 0.55f) + liftY,
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(moteWorld);

                    float shimmer = 0.62f + (0.38f * Mathf.Sin((t * 13f) + (i * 1.2f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(1.00f, 0.82f, 0.78f, 0.95f * fadeOut * shimmer)
                        : new Color(1.00f, 0.95f, 0.72f, 0.95f * fadeOut * shimmer);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_lotusSprite == null || s_lotusTexture == null)
            {
                s_lotusTexture = BuildLotusTexture();
                s_lotusSprite = Sprite.Create(
                    s_lotusTexture,
                    new Rect(0, 0, s_lotusTexture.width, s_lotusTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_ringSprite == null || s_ringTexture == null)
            {
                s_ringTexture = BuildRingTexture();
                s_ringSprite = Sprite.Create(
                    s_ringTexture,
                    new Rect(0, 0, s_ringTexture.width, s_ringTexture.height),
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

        private static Texture2D BuildLotusTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var pearlCore = new Color32(255, 250, 236, 255);
            var roseGold = new Color32(252, 188, 166, 235);
            var dawnGold = new Color32(250, 218, 134, 215);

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
                    float petalWave = 6.2f + (3.8f * Mathf.Abs(Mathf.Cos(angle * 4f)));

                    if (dist <= 3.0f)
                    {
                        pixels[(y * size) + x] = pearlCore;
                    }
                    else if (dist <= petalWave)
                    {
                        pixels[(y * size) + x] = dist <= 6.2f ? dawnGold : roseGold;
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

        private static Texture2D BuildRingTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var ring = new Color32(255, 236, 198, 225);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    pixels[(y * size) + x] = (dist >= 8.2f && dist <= 10.2f) ? ring : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMoteTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var core = new Color32(255, 252, 238, 255);
            var rim = new Color32(252, 202, 178, 210);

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
