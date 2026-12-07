using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen Unity 6 URP 2D combat visual effect for emerald venom-spore cloud bursts:
    /// renders an expanding pixel-art emerald-jade venom mist ring, a central alchemical spore core,
    /// and 6 rising chartreuse-emerald spore droplets drifting upward with gentle lateral sway
    /// quantized to the 1/16 pixel grid (FilterMode.Point).
    /// Dormant until triggered; zero scene-wide Renderer scans; zero legacy IMGUI; automatically
    /// deactivates if a followed target anchor Transform is disabled or destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatEmeraldVenomSporeBurstOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.66f;
        public const int SporeDropletCount = 6;
        private const int DefaultSortingOrder = 51;

        private static RpgLiveCombatEmeraldVenomSporeBurstOverhaul s_instance;
        private static Texture2D s_mistTexture;
        private static Sprite s_mistSprite;
        private static Texture2D s_coreTexture;
        private static Sprite s_coreSprite;
        private static Texture2D s_sporeTexture;
        private static Sprite s_sporeSprite;

        private SpriteRenderer _mistRenderer;
        private SpriteRenderer _coreRenderer;
        private SpriteRenderer[] _sporeRenderers;

        private Transform _followTarget;
        private bool _hasFollowTarget;
        private Vector3 _originWorld;
        private float _elapsedSeconds;
        private float _activeDurationSeconds;
        private bool _isEffectActive;

        public static RpgLiveCombatEmeraldVenomSporeBurstOverhaul Instance => s_instance;
        public bool IsEffectActive => _isEffectActive;
        public float ElapsedSeconds => _elapsedSeconds;
        public float ActiveDurationSeconds => _activeDurationSeconds;
        public SpriteRenderer MistRenderer => _mistRenderer;
        public SpriteRenderer CoreRenderer => _coreRenderer;
        public int SporeDropletRendererCount => _sporeRenderers != null ? _sporeRenderers.Length : 0;

        public SpriteRenderer GetSporeDropletRenderer(int index)
        {
            if (_sporeRenderers == null || index < 0 || index >= _sporeRenderers.Length)
            {
                return null;
            }

            return _sporeRenderers[index];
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

        public static RpgLiveCombatEmeraldVenomSporeBurstOverhaul EnsureLiveInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var host = new GameObject("RpgLiveCombatEmeraldVenomSporeBurstOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();
            return s_instance;
        }

        public static void TriggerGlobal(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureLiveInstance().TriggerSporeBurst(worldOrigin, durationSeconds);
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

        public void TriggerSporeBurst(Vector3 worldOrigin, float durationSeconds = DefaultDurationSeconds)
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
            DestroyObjectSafe(ref s_mistSprite);
            DestroyObjectSafe(ref s_mistTexture);
            DestroyObjectSafe(ref s_coreSprite);
            DestroyObjectSafe(ref s_coreTexture);
            DestroyObjectSafe(ref s_sporeSprite);
            DestroyObjectSafe(ref s_sporeTexture);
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

            if (_mistRenderer == null)
            {
                var mistObj = new GameObject("VenomMistRing");
                mistObj.transform.SetParent(transform, false);
                _mistRenderer = mistObj.AddComponent<SpriteRenderer>();
                _mistRenderer.sortingOrder = DefaultSortingOrder;
                _mistRenderer.enabled = false;
            }

            _mistRenderer.sprite = s_mistSprite;

            if (_coreRenderer == null)
            {
                var coreObj = new GameObject("VenomSporeCore");
                coreObj.transform.SetParent(transform, false);
                _coreRenderer = coreObj.AddComponent<SpriteRenderer>();
                _coreRenderer.sortingOrder = DefaultSortingOrder + 1;
                _coreRenderer.enabled = false;
            }

            _coreRenderer.sprite = s_coreSprite;

            if (_sporeRenderers == null || _sporeRenderers.Length != SporeDropletCount)
            {
                _sporeRenderers = new SpriteRenderer[SporeDropletCount];
                for (int i = 0; i < SporeDropletCount; i++)
                {
                    var sporeObj = new GameObject("VenomSporeDroplet_" + i);
                    sporeObj.transform.SetParent(transform, false);
                    var renderer = sporeObj.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = DefaultSortingOrder + 2;
                    renderer.enabled = false;
                    _sporeRenderers[i] = renderer;
                }
            }

            for (int i = 0; i < SporeDropletCount; i++)
            {
                if (_sporeRenderers[i] != null)
                {
                    _sporeRenderers[i].sprite = s_sporeSprite;
                }
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_mistRenderer != null)
            {
                _mistRenderer.enabled = enabledState;
            }

            if (_coreRenderer != null)
            {
                _coreRenderer.enabled = enabledState;
            }

            if (_sporeRenderers != null)
            {
                for (int i = 0; i < _sporeRenderers.Length; i++)
                {
                    if (_sporeRenderers[i] != null)
                    {
                        _sporeRenderers[i].enabled = enabledState;
                    }
                }
            }
        }

        private void ApplyFrameState(float t)
        {
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fadeOut = t < 0.60f ? 1f : Mathf.Clamp01(1f - ((t - 0.60f) / 0.40f));

            if (_mistRenderer != null)
            {
                _mistRenderer.transform.position = _originWorld;
                float mistScale = Mathf.Lerp(0.65f, 1.48f, easeOut);
                _mistRenderer.transform.localScale = new Vector3(mistScale, mistScale * 0.85f, 1f);
                _mistRenderer.color = new Color(0.32f, 0.90f, 0.56f, 0.72f * fadeOut);
            }

            if (_coreRenderer != null)
            {
                _coreRenderer.transform.position = _originWorld;
                float coreScale = Mathf.Lerp(0.50f, 1.15f, Mathf.Clamp01(t * 2.0f));
                _coreRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
                float coreAlpha = t < 0.50f ? Mathf.Clamp01(1f - (t / 0.50f)) : 0f;
                _coreRenderer.color = new Color(0.76f, 1.00f, 0.46f, 0.94f * coreAlpha);
            }

            if (_sporeRenderers != null)
            {
                for (int i = 0; i < _sporeRenderers.Length; i++)
                {
                    var renderer = _sporeRenderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    float angle = (i * 60f) * Mathf.Deg2Rad;
                    float spread = Mathf.Lerp(0.1875f, 0.6875f, easeOut);
                    float swayX = Mathf.Sin((t * 8.5f) + (i * 1.4f)) * 0.125f;
                    float riseY = easeOut * (0.50f + (0.0625f * (i % 3)));

                    Vector3 sporeWorld = new Vector3(
                        _originWorld.x + (Mathf.Cos(angle) * spread) + swayX,
                        _originWorld.y + (Mathf.Sin(angle) * spread * 0.45f) + riseY,
                        _originWorld.z);
                    renderer.transform.position = SnapToPixelGrid(sporeWorld);

                    float pulse = 0.65f + (0.35f * Mathf.Sin((t * 13f) + (i * 1.1f)));
                    renderer.color = (i % 2 == 0)
                        ? new Color(0.68f, 1.00f, 0.38f, 0.94f * fadeOut * pulse)
                        : new Color(0.28f, 0.92f, 0.62f, 0.94f * fadeOut * pulse);
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_mistSprite == null || s_mistTexture == null)
            {
                s_mistTexture = BuildMistTexture();
                s_mistSprite = Sprite.Create(
                    s_mistTexture,
                    new Rect(0, 0, s_mistTexture.width, s_mistTexture.height),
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

            if (s_sporeSprite == null || s_sporeTexture == null)
            {
                s_sporeTexture = BuildSporeTexture();
                s_sporeSprite = Sprite.Create(
                    s_sporeTexture,
                    new Rect(0, 0, s_sporeTexture.width, s_sporeTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildMistTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outerJade = new Color32(58, 198, 126, 200);
            var innerLime = new Color32(158, 242, 114, 155);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist >= 7.2f && dist <= 10.6f)
                    {
                        pixels[(y * size) + x] = outerJade;
                    }
                    else if (dist >= 4.8f && dist < 7.2f)
                    {
                        pixels[(y * size) + x] = innerLime;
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
            var bright = new Color32(224, 255, 168, 255);
            var mid = new Color32(104, 232, 132, 215);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));

                    if (dist <= 2.6f)
                    {
                        pixels[(y * size) + x] = bright;
                    }
                    else if (dist <= 5.2f)
                    {
                        pixels[(y * size) + x] = mid;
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

        private static Texture2D BuildSporeTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var bright = new Color32(236, 255, 190, 255);
            var rim = new Color32(84, 224, 134, 210);

            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.0f)
                    {
                        pixels[(y * size) + x] = bright;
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
