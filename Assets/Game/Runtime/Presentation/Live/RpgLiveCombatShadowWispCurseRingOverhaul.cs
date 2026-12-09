using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 110 live on-screen combat shadow/curse hex ring and 4 inward-spiraling violet wisps.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatShadowWispCurseRingOverhaul : MonoBehaviour
    {
        public const int WispCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.78f;

        private const int RingTextureSize = 20;
        private const int WispTextureSize = 6;
        private const int SortingOrderBase = 812;

        private static RpgLiveCombatShadowWispCurseRingOverhaul s_instance;
        private static Sprite s_curseRingSprite;
        private static Sprite s_shadowWispSprite;

        private SpriteRenderer _curseRingRenderer;
        private SpriteRenderer[] _wispRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatShadowWispCurseRingOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureLiveBootstrap();
                }

                return s_instance;
            }
        }
        public bool IsShadowCurseActive => _isActive;
        public int WispRendererCount => WispCount;
        public SpriteRenderer CurseRingRenderer => _curseRingRenderer;
        public SpriteRenderer[] WispRenderers => _wispRenderers;

        public int ActiveWispCount
        {
            get
            {
                if (!_isActive || _wispRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _wispRenderers.Length; i++)
                {
                    if (_wispRenderers[i] != null && _wispRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureLiveBootstrap()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            GameObject host = new GameObject(nameof(RpgLiveCombatShadowWispCurseRingOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatShadowWispCurseRingOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (s_instance != null && s_instance != this)
                {
                    Destroy(gameObject);
                    return;
                }

                s_instance = this;
            }

            EnsureRenderers();
            SetDormant();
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
            if (!_isActive)
            {
                return;
            }

            StepShadowCurse(Time.deltaTime);
        }

        public void TriggerShadowCurse(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepShadowCurse(float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            if (_elapsedSeconds >= _durationSeconds)
            {
                SetDormant();
                return;
            }

            float normalizedTime = Mathf.Clamp01(_elapsedSeconds / _durationSeconds);
            ApplyVisualState(normalizedTime);
        }

        public void SetDormant()
        {
            _isActive = false;
            _elapsedSeconds = 0f;

            if (_curseRingRenderer != null)
            {
                _curseRingRenderer.enabled = false;
            }

            if (_wispRenderers != null)
            {
                for (int i = 0; i < _wispRenderers.Length; i++)
                {
                    if (_wispRenderers[i] != null)
                    {
                        _wispRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static Vector3 QuantizeToPixelGrid(Vector3 position)
        {
            return new Vector3(
                Mathf.Round(position.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(position.y * PixelsPerUnit) / PixelsPerUnit,
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySpriteAndTexture(ref s_curseRingSprite);
            DestroySpriteAndTexture(ref s_shadowWispSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_curseRingRenderer == null)
            {
                GameObject ringGo = new GameObject("CombatShadowCurseRing");
                ringGo.transform.SetParent(transform, false);
                _curseRingRenderer = ringGo.AddComponent<SpriteRenderer>();
                _curseRingRenderer.sprite = s_curseRingSprite;
                _curseRingRenderer.sortingOrder = SortingOrderBase;
                _curseRingRenderer.enabled = false;
            }

            if (_wispRenderers == null || _wispRenderers.Length != WispCount)
            {
                _wispRenderers = new SpriteRenderer[WispCount];
                for (int i = 0; i < WispCount; i++)
                {
                    GameObject wispGo = new GameObject($"CombatShadowCurseWisp_{i}");
                    wispGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = wispGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_shadowWispSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _wispRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.3f);
            float ringAlpha = Mathf.Sin(t * Mathf.PI);
            float ringScale = Mathf.Lerp(1.30f, 0.78f, easeOut);

            _curseRingRenderer.enabled = true;
            _curseRingRenderer.transform.position = _originWorldPos;
            _curseRingRenderer.transform.localScale = new Vector3(ringScale, ringScale * 0.65f, 1f);
            _curseRingRenderer.color = new Color(0.68f, 0.42f, 0.96f, Mathf.Clamp01(0.24f + ringAlpha * 0.72f));

            float radius = Mathf.Lerp(0.8125f, 0.1875f, easeOut);
            for (int i = 0; i < WispCount; i++)
            {
                SpriteRenderer sr = _wispRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = -t * Mathf.PI * 2.2f + i * (Mathf.PI * 0.5f);
                float liftY = Mathf.Sin(t * Mathf.PI) * 0.25f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angle) * radius,
                    _originWorldPos.y + Mathf.Sin(angle) * radius * 0.70f + liftY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.82f, 0.54f, 1.00f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_curseRingSprite == null)
            {
                s_curseRingSprite = BuildCurseRingSprite();
            }

            if (s_shadowWispSprite == null)
            {
                s_shadowWispSprite = BuildShadowWispSprite();
            }
        }

        private static Sprite BuildCurseRingSprite()
        {
            Texture2D tex = new Texture2D(RingTextureSize, RingTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatShadowCurseRingTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 indigo = new Color32(104, 58, 172, 220);
            Color32 violet = new Color32(204, 146, 255, 255);

            Color32[] pixels = new Color32[RingTextureSize * RingTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (RingTextureSize - 1) * 0.5f;
            for (int y = 0; y < RingTextureSize; y++)
            {
                for (int x = 0; x < RingTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist >= 6.8f && dist <= 8.6f)
                    {
                        bool accent = Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) <= 1.2f;
                        pixels[y * RingTextureSize + x] = accent ? violet : indigo;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RingTextureSize, RingTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildShadowWispSprite()
        {
            Texture2D tex = new Texture2D(WispTextureSize, WispTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatShadowWispTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 violet = new Color32(158, 92, 232, 215);
            Color32 core = new Color32(236, 206, 255, 255);

            Color32[] pixels = new Color32[WispTextureSize * WispTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[2 * WispTextureSize + 2] = core;
            pixels[2 * WispTextureSize + 3] = core;
            pixels[3 * WispTextureSize + 2] = core;
            pixels[3 * WispTextureSize + 3] = core;
            pixels[1 * WispTextureSize + 2] = violet;
            pixels[4 * WispTextureSize + 3] = violet;
            pixels[2 * WispTextureSize + 1] = violet;
            pixels[3 * WispTextureSize + 4] = violet;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, WispTextureSize, WispTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static void DestroySpriteAndTexture(ref Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            Texture2D tex = sprite.texture;
            if (Application.isPlaying)
            {
                Destroy(sprite);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
            else
            {
                DestroyImmediate(sprite);
                if (tex != null)
                {
                    DestroyImmediate(tex);
                }
            }

            sprite = null;
        }
    }
}
