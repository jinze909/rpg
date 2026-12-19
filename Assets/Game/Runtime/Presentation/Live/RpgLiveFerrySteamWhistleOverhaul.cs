using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art harbor ferry funnel steam puffs & brass whistle acoustic ring:
    /// renders an expanding 15x15 pale brass-ivory whistle ring and 3 pooled 9x7 billowing
    /// warm ivory steam puffs rising leeward on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerFerryWhistle(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFerrySteamWhistleOverhaul : MonoBehaviour
    {
        public const int SteamPuffCount = 3;
        public const float DefaultEffectDuration = 1.00f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RingSortingOrder = 44;
        private const int PuffSortingOrder = 47;

        private static readonly float[] PuffDelay = { 0.00f, 0.12f, 0.24f };
        private static readonly float[] PuffDriftX = { 0.25f, 0.375f, 0.3125f };
        private static readonly float[] PuffRiseY = { 0.875f, 1.0625f, 0.9375f };

        private static RpgLiveFerrySteamWhistleOverhaul s_instance;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_puffTexture;
        private static Sprite s_puffSprite;

        private SpriteRenderer _whistleRingRenderer;
        private SpriteRenderer[] _puffRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveFerrySteamWhistleOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return s_instance;
            }
        }

        public bool IsEffectActive => _isEffectActive;
        public SpriteRenderer WhistleRingRenderer => _whistleRingRenderer;
        public int SteamPuffRendererCount => SteamPuffCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetSteamPuffRenderer(int index)
        {
            if (_puffRenderers == null || index < 0 || index >= _puffRenderers.Length)
            {
                return null;
            }

            return _puffRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject("RpgLiveFerrySteamWhistleOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveFerrySteamWhistleOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    RpgPresentationMath.DestroySafe(gameObject);
                    return;
                }

                s_instance = this;
            }
        }

        private void LateUpdate()
        {
            if (!_isEffectActive)
            {
                return;
            }

            AdvanceEffect(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        public void TriggerFerryWhistle(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.3f, duration);
            _elapsedTime = 0f;
            _isEffectActive = true;
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            if (_elapsedTime >= _effectDuration)
            {
                StopEffect();
                return;
            }

            float normalized = Mathf.Clamp01(_elapsedTime / _effectDuration);
            ApplyFrameState(normalized);
        }

        public void StopEffect()
        {
            _isEffectActive = false;
            _elapsedTime = 0f;

            if (_whistleRingRenderer != null)
            {
                _whistleRingRenderer.enabled = false;
            }

            if (_puffRenderers != null)
            {
                for (int i = 0; i < _puffRenderers.Length; i++)
                {
                    if (_puffRenderers[i] != null)
                    {
                        _puffRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_ringSprite);
            DestroyUnityObject(ref s_ringTexture);
            DestroyUnityObject(ref s_puffSprite);
            DestroyUnityObject(ref s_puffTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_whistleRingRenderer == null)
            {
                var obj = new GameObject("FerryWhistleRing");
                obj.transform.SetParent(transform, false);
                _whistleRingRenderer = obj.AddComponent<SpriteRenderer>();
                _whistleRingRenderer.sprite = s_ringSprite;
                _whistleRingRenderer.sortingOrder = RingSortingOrder;
                _whistleRingRenderer.enabled = false;
            }

            if (_puffRenderers == null || _puffRenderers.Length != SteamPuffCount)
            {
                _puffRenderers = new SpriteRenderer[SteamPuffCount];
                for (int i = 0; i < SteamPuffCount; i++)
                {
                    var obj = new GameObject("FerrySteamPuff_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_puffSprite;
                    sr.sortingOrder = PuffSortingOrder;
                    sr.enabled = false;
                    _puffRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_whistleRingRenderer != null)
            {
                if (normalizedTime >= 0.55f)
                {
                    _whistleRingRenderer.enabled = false;
                }
                else
                {
                    float ringT = normalizedTime / 0.55f;
                    float scale = Mathf.Lerp(0.60f, 1.65f, 1f - (1f - ringT) * (1f - ringT));
                    float alpha = Mathf.Lerp(0.85f, 0.0f, ringT);

                    _whistleRingRenderer.transform.position = Quantize(_originWorld);
                    _whistleRingRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                    _whistleRingRenderer.color = new Color(1.0f, 0.92f, 0.72f, Mathf.Clamp01(alpha));
                    _whistleRingRenderer.enabled = alpha > 0.02f;
                }
            }

            if (_puffRenderers != null)
            {
                for (int i = 0; i < _puffRenderers.Length; i++)
                {
                    SpriteRenderer sr = _puffRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float delay = PuffDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.25f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float ease = 1f - (1f - localT) * (1f - localT);
                    float x = _originWorld.x + PuffDriftX[i] * ease;
                    float y = _originWorld.y + 0.125f + PuffRiseY[i] * ease;
                    float scale = Mathf.Lerp(0.75f, 1.30f, localT);
                    float alpha = localT < 0.18f
                        ? Mathf.Lerp(0.25f, 0.86f, localT / 0.18f)
                        : Mathf.Lerp(0.86f, 0.0f, (localT - 0.18f) / 0.82f);

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    sr.color = new Color(0.96f, 0.96f, 0.94f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / PixelStep) * PixelStep,
                Mathf.Round(pos.y / PixelStep) * PixelStep,
                pos.z);
        }

        private static void EnsureSprites()
        {
            if (s_ringSprite == null || s_ringTexture == null)
            {
                s_ringTexture = BuildWhistleRingTexture();
                s_ringSprite = Sprite.Create(
                    s_ringTexture,
                    new Rect(0, 0, s_ringTexture.width, s_ringTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_puffSprite == null || s_puffTexture == null)
            {
                s_puffTexture = BuildPuffTexture();
                s_puffSprite = Sprite.Create(
                    s_puffTexture,
                    new Rect(0, 0, s_puffTexture.width, s_puffTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildWhistleRingTexture()
        {
            const int size = 15;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveFerryWhistleRingTex"
            };

            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / 6.5f;
                    Color32 col = new Color32(0, 0, 0, 0);
                    if (dist >= 0.78f && dist <= 1.05f)
                    {
                        byte alpha = dist >= 0.86f && dist <= 0.98f ? (byte)230 : (byte)135;
                        col = new Color32(255, 240, 198, alpha);
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPuffTexture()
        {
            const int width = 9;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveFerrySteamPuffTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = new Color32(226, 228, 232, 155);
            Color32 body = new Color32(250, 250, 248, 235);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, edge,  edge,  edge,  clear, clear, clear,
                clear, clear, edge,  body,  body,  body,  edge,  clear, clear,
                clear, edge,  body,  body,  body,  body,  body,  edge,  clear,
                edge,  body,  body,  body,  body,  body,  body,  body,  edge,
                clear, edge,  body,  body,  body,  body,  body,  edge,  clear,
                clear, clear, edge,  body,  body,  body,  edge,  clear, clear,
                clear, clear, clear, edge,  edge,  edge,  clear, clear, clear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int srcRow = height - 1 - y;
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowsTopToBottom[srcRow * width + x];
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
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
