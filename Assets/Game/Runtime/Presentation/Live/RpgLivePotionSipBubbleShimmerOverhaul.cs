using System;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum PotionTonicTint
    {
        VitalityEmerald = 0,
        CrimsonElixir = 1,
        CeruleanFocus = 2,
        AmberAntidote = 3
    }

    /// <summary>
    /// Live URP 2D pixel-art potion & tonic consumption visual feedback:
    /// renders a rising 16x8 translucent vitality shimmer ring and 5 pooled 5x5
    /// specular tonic bubbles quantized to the 1/16 world-unit pixel grid.
    /// Dormant until triggered so there is zero idle per-frame overhead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLivePotionSipBubbleShimmerOverhaul : MonoBehaviour
    {
        public const int BubbleCount = 5;
        public const float DefaultEffectDuration = 0.85f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int RingSortingOrder = 46;
        private const int BubbleSortingOrder = 48;

        private static readonly float[] BubbleBaseX = { -0.25f, -0.125f, 0.0f, 0.125f, 0.25f };
        private static readonly float[] BubbleStartDelay = { 0.00f, 0.08f, 0.04f, 0.14f, 0.10f };
        private static readonly float[] BubbleRiseHeight = { 0.625f, 0.75f, 0.875f, 0.6875f, 0.5625f };
        private static readonly float[] BubblePhase = { 0.0f, 1.4f, 2.7f, 4.1f, 5.2f };

        private static RpgLivePotionSipBubbleShimmerOverhaul s_instance;
        private static Texture2D s_ringTexture;
        private static Sprite s_ringSprite;
        private static Texture2D s_bubbleTexture;
        private static Sprite s_bubbleSprite;

        private SpriteRenderer _shimmerRingRenderer;
        private SpriteRenderer[] _bubbleRenderers;
        private bool _isEffectActive;
        private PotionTonicTint _activeTint = PotionTonicTint.VitalityEmerald;
        private Vector3 _originWorld;
        private Transform _followTarget;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLivePotionSipBubbleShimmerOverhaul Instance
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
        public PotionTonicTint ActiveTint => _activeTint;
        public int BubbleRendererCount => BubbleCount;
        public SpriteRenderer ShimmerRingRenderer => _shimmerRingRenderer;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetBubbleRenderer(int index)
        {
            if (_bubbleRenderers == null || index < 0 || index >= _bubbleRenderers.Length)
            {
                return null;
            }

            return _bubbleRenderers[index];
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

            var host = new GameObject("RpgLivePotionSipBubbleShimmerOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLivePotionSipBubbleShimmerOverhaul>();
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

        public void TriggerPotionSip(
            Vector3 worldOrigin,
            PotionTonicTint tint = PotionTonicTint.VitalityEmerald,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _followTarget = null;
            _originWorld = worldOrigin;
            _activeTint = tint;
            _effectDuration = Mathf.Max(0.2f, duration);
            _elapsedTime = 0f;
            _isEffectActive = true;
            ApplyFrameState(0f);
        }

        public void TriggerPotionSipOnTransform(
            Transform target,
            PotionTonicTint tint = PotionTonicTint.VitalityEmerald,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _followTarget = target;
            _originWorld = target != null ? target.position : transform.position;
            _activeTint = tint;
            _effectDuration = Mathf.Max(0.2f, duration);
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
            _followTarget = null;
            _elapsedTime = 0f;

            if (_shimmerRingRenderer != null)
            {
                _shimmerRingRenderer.enabled = false;
            }

            if (_bubbleRenderers != null)
            {
                for (int i = 0; i < _bubbleRenderers.Length; i++)
                {
                    if (_bubbleRenderers[i] != null)
                    {
                        _bubbleRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static Color GetTintColor(PotionTonicTint tint)
        {
            switch (tint)
            {
                case PotionTonicTint.CrimsonElixir:
                    return new Color(0.95f, 0.34f, 0.42f, 1f);
                case PotionTonicTint.CeruleanFocus:
                    return new Color(0.36f, 0.78f, 0.98f, 1f);
                case PotionTonicTint.AmberAntidote:
                    return new Color(0.98f, 0.78f, 0.30f, 1f);
                case PotionTonicTint.VitalityEmerald:
                default:
                    return new Color(0.38f, 0.92f, 0.62f, 1f);
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_ringSprite);
            DestroyUnityObject(ref s_ringTexture);
            DestroyUnityObject(ref s_bubbleSprite);
            DestroyUnityObject(ref s_bubbleTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_shimmerRingRenderer == null)
            {
                var ringObj = new GameObject("PotionShimmerRing");
                ringObj.transform.SetParent(transform, false);
                _shimmerRingRenderer = ringObj.AddComponent<SpriteRenderer>();
                _shimmerRingRenderer.sprite = s_ringSprite;
                _shimmerRingRenderer.sortingOrder = RingSortingOrder;
                _shimmerRingRenderer.enabled = false;
            }

            if (_bubbleRenderers == null || _bubbleRenderers.Length != BubbleCount)
            {
                _bubbleRenderers = new SpriteRenderer[BubbleCount];
                for (int i = 0; i < BubbleCount; i++)
                {
                    var bubbleObj = new GameObject("PotionTonicBubble_" + i);
                    bubbleObj.transform.SetParent(transform, false);
                    var sr = bubbleObj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_bubbleSprite;
                    sr.sortingOrder = BubbleSortingOrder;
                    sr.enabled = false;
                    _bubbleRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            Vector3 anchor = _followTarget != null ? _followTarget.position : _originWorld;
            Color baseTint = GetTintColor(_activeTint);

            if (_shimmerRingRenderer != null)
            {
                float ringRise = Mathf.Lerp(0.0f, 0.5625f, EaseOutCubic(normalizedTime));
                float ringAlpha = normalizedTime < 0.2f
                    ? Mathf.Lerp(0.25f, 0.88f, normalizedTime / 0.2f)
                    : Mathf.Lerp(0.88f, 0.0f, (normalizedTime - 0.2f) / 0.8f);
                float ringScaleX = Mathf.Lerp(0.9f, 1.18f, normalizedTime);
                float ringScaleY = Mathf.Lerp(0.85f, 1.05f, normalizedTime);

                _shimmerRingRenderer.transform.position = Quantize(new Vector3(
                    anchor.x,
                    anchor.y + ringRise,
                    anchor.z));
                _shimmerRingRenderer.transform.localScale = new Vector3(ringScaleX, ringScaleY, 1f);
                _shimmerRingRenderer.color = new Color(baseTint.r, baseTint.g, baseTint.b, Mathf.Clamp01(ringAlpha));
                _shimmerRingRenderer.enabled = ringAlpha > 0.02f;
            }

            if (_bubbleRenderers != null)
            {
                for (int i = 0; i < _bubbleRenderers.Length; i++)
                {
                    SpriteRenderer sr = _bubbleRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float delay = BubbleStartDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.15f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float sway = Mathf.Sin(localT * Mathf.PI * 2.2f + BubblePhase[i]) * 0.0625f;
                    float rise = BubbleRiseHeight[i] * EaseOutQuad(localT);
                    float alpha = localT < 0.18f
                        ? Mathf.Lerp(0.3f, 0.96f, localT / 0.18f)
                        : Mathf.Lerp(0.96f, 0.0f, (localT - 0.18f) / 0.82f);

                    sr.transform.position = Quantize(new Vector3(
                        anchor.x + BubbleBaseX[i] + sway,
                        anchor.y + 0.0625f + rise,
                        anchor.z));
                    sr.color = new Color(
                        Mathf.Lerp(baseTint.r, 1f, 0.22f),
                        Mathf.Lerp(baseTint.g, 1f, 0.22f),
                        Mathf.Lerp(baseTint.b, 1f, 0.22f),
                        Mathf.Clamp01(alpha));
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

        private static float EaseOutQuad(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv;
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static void EnsureSprites()
        {
            if (s_ringSprite == null || s_ringTexture == null)
            {
                s_ringTexture = BuildShimmerRingTexture();
                s_ringSprite = Sprite.Create(
                    s_ringTexture,
                    new Rect(0, 0, s_ringTexture.width, s_ringTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_bubbleSprite == null || s_bubbleTexture == null)
            {
                s_bubbleTexture = BuildBubbleTexture();
                s_bubbleSprite = Sprite.Create(
                    s_bubbleTexture,
                    new Rect(0, 0, s_bubbleTexture.width, s_bubbleTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildShimmerRingTexture()
        {
            const int width = 16;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePotionShimmerRingTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 6.8f;
            float ry = 3.0f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist >= 0.72f && dist <= 1.05f)
                    {
                        byte alpha = dist >= 0.82f && dist <= 0.96f ? (byte)245 : (byte)155;
                        c = new Color32(255, 255, 255, alpha);
                    }
                    else if (dist < 0.72f && dist >= 0.45f)
                    {
                        c = new Color32(235, 255, 245, 58);
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildBubbleTexture()
        {
            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLivePotionBubbleTex"
            };

            // 5x5 pixel-art translucent bubble with crisp rim and top-left specular glint
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(235, 245, 255, 225);
            Color32 fill = new Color32(215, 235, 255, 110);
            Color32 glint = new Color32(255, 255, 255, 255);

            Color32[] rowsTopToBottom =
            {
                clear, rim,   rim,  rim,  clear,
                rim,   glint, fill, fill, rim,
                rim,   fill,  fill, fill, rim,
                rim,   fill,  fill, fill, rim,
                clear, rim,   rim,  rim,  clear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int srcRow = size - 1 - y;
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = rowsTopToBottom[srcRow * size + x];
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
