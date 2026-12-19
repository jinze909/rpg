using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art combat poison/venom status tick visual feedback:
    /// renders a swirling 14x8 translucent violet-chartreuse toxic mist ring and 3 pooled
    /// 5x5 rising venom bubbles with bright lime highlights on the 1/16 pixel grid.
    /// Dormant until triggered via TriggerVenomTick(worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatVenomBubbleMistOverhaul : MonoBehaviour
    {
        public const int VenomBubbleCount = 3;
        public const float DefaultEffectDuration = 0.85f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int MistSortingOrder = 47;
        private const int BubbleSortingOrder = 50;

        private static readonly float[] BubbleOffsetX = { -0.25f, 0.0f, 0.25f };
        private static readonly float[] BubbleDelay = { 0.00f, 0.10f, 0.05f };
        private static readonly float[] BubbleRiseY = { 0.5625f, 0.75f, 0.625f };
        private static readonly float[] BubblePhase = { 0.3f, 2.0f, 3.8f };

        private static RpgLiveCombatVenomBubbleMistOverhaul s_instance;
        private static Texture2D s_mistTexture;
        private static Sprite s_mistSprite;
        private static Texture2D s_bubbleTexture;
        private static Sprite s_bubbleSprite;

        private SpriteRenderer _mistRingRenderer;
        private SpriteRenderer[] _bubbleRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatVenomBubbleMistOverhaul Instance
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
        public SpriteRenderer MistRingRenderer => _mistRingRenderer;
        public int VenomBubbleRendererCount => VenomBubbleCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetVenomBubbleRenderer(int index)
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

            var host = new GameObject("RpgLiveCombatVenomBubbleMistOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatVenomBubbleMistOverhaul>();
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

        public void TriggerVenomTick(Vector3 worldOrigin, float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _effectDuration = Mathf.Max(0.25f, duration);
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

            if (_mistRingRenderer != null)
            {
                _mistRingRenderer.enabled = false;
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

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_mistSprite);
            DestroyUnityObject(ref s_mistTexture);
            DestroyUnityObject(ref s_bubbleSprite);
            DestroyUnityObject(ref s_bubbleTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_mistRingRenderer == null)
            {
                var obj = new GameObject("CombatVenomMistRing");
                obj.transform.SetParent(transform, false);
                _mistRingRenderer = obj.AddComponent<SpriteRenderer>();
                _mistRingRenderer.sprite = s_mistSprite;
                _mistRingRenderer.sortingOrder = MistSortingOrder;
                _mistRingRenderer.enabled = false;
            }

            if (_bubbleRenderers == null || _bubbleRenderers.Length != VenomBubbleCount)
            {
                _bubbleRenderers = new SpriteRenderer[VenomBubbleCount];
                for (int i = 0; i < VenomBubbleCount; i++)
                {
                    var obj = new GameObject("CombatVenomBubble_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_bubbleSprite;
                    sr.sortingOrder = BubbleSortingOrder;
                    sr.enabled = false;
                    _bubbleRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_mistRingRenderer != null)
            {
                float scale = Mathf.Lerp(0.82f, 1.24f, normalizedTime);
                float alpha = normalizedTime < 0.22f
                    ? Mathf.Lerp(0.20f, 0.76f, normalizedTime / 0.22f)
                    : Mathf.Lerp(0.76f, 0.0f, (normalizedTime - 0.22f) / 0.78f);

                _mistRingRenderer.transform.position = Quantize(_originWorld);
                _mistRingRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                _mistRingRenderer.color = new Color(0.62f, 0.88f, 0.36f, Mathf.Clamp01(alpha));
                _mistRingRenderer.enabled = alpha > 0.02f;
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

                    float delay = BubbleDelay[i];
                    float localT = (normalizedTime - delay) / Mathf.Max(0.2f, 1f - delay);
                    if (localT < 0f || localT >= 1f)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float swayX = Mathf.Sin(localT * Mathf.PI * 2.5f + BubblePhase[i]) * 0.0625f;
                    float ease = 1f - (1f - localT) * (1f - localT);
                    float y = _originWorld.y + 0.0625f + BubbleRiseY[i] * ease;
                    float alpha = localT < 0.16f
                        ? Mathf.Lerp(0.30f, 0.96f, localT / 0.16f)
                        : Mathf.Lerp(0.96f, 0.0f, (localT - 0.16f) / 0.84f);

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + BubbleOffsetX[i] + swayX,
                        y,
                        _originWorld.z));
                    sr.color = new Color(0.76f, 0.96f, 0.42f, Mathf.Clamp01(alpha));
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
            if (s_mistSprite == null || s_mistTexture == null)
            {
                s_mistTexture = BuildMistTexture();
                s_mistSprite = Sprite.Create(
                    s_mistTexture,
                    new Rect(0, 0, s_mistTexture.width, s_mistTexture.height),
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

        private static Texture2D BuildMistTexture()
        {
            const int width = 14;
            const int height = 8;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatVenomMistTex"
            };

            var pixels = new Color32[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = 6.0f;
            float ry = 3.0f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);

                    if (dist >= 0.55f && dist <= 1.05f)
                    {
                        byte alpha = dist >= 0.72f && dist <= 0.94f ? (byte)215 : (byte)125;
                        c = new Color32(154, 112, 212, alpha);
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
                name = "RpgLiveCombatVenomBubbleTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(124, 68, 178, 235);
            Color32 fill = new Color32(158, 224, 88, 175);
            Color32 glint = new Color32(240, 255, 198, 255);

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
