using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 92 live on-screen coastal tavern stone-hearth warm amber glow and floating ember sparks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveTavernHearthFireflyMoteOverhaul : MonoBehaviour
    {
        public const int EmberCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int GlowTextureSize = 18;
        private const int EmberTextureSize = 4;
        private const int SortingOrderBase = 674;

        private static RpgLiveTavernHearthFireflyMoteOverhaul s_instance;
        private static Sprite s_hearthGlowSprite;
        private static Sprite s_hearthEmberSprite;

        private SpriteRenderer _hearthGlowRenderer;
        private SpriteRenderer[] _emberRenderers;
        private Vector3 _hearthWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveTavernHearthFireflyMoteOverhaul Instance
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
        public bool IsHearthGlowActive => _isActive;
        public int EmberRendererCount => EmberCount;
        public SpriteRenderer HearthGlowRenderer => _hearthGlowRenderer;
        public SpriteRenderer[] EmberRenderers => _emberRenderers;

        public int ActiveEmberCount
        {
            get
            {
                if (!_isActive || _emberRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null && _emberRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveTavernHearthFireflyMoteOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveTavernHearthFireflyMoteOverhaul>();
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

            StepHearthGlow(Time.deltaTime);
        }

        public void SetHearthGlowActive(bool active, Vector3 hearthWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _hearthWorldPos = QuantizeToPixelGrid(hearthWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepHearthGlow(float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            ApplyVisualState();
        }

        public void SetDormant()
        {
            _isActive = false;
            _elapsedSeconds = 0f;

            if (_hearthGlowRenderer != null)
            {
                _hearthGlowRenderer.enabled = false;
            }

            if (_emberRenderers != null)
            {
                for (int i = 0; i < _emberRenderers.Length; i++)
                {
                    if (_emberRenderers[i] != null)
                    {
                        _emberRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_hearthGlowSprite);
            DestroySpriteAndTexture(ref s_hearthEmberSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_hearthGlowRenderer == null)
            {
                GameObject glowGo = new GameObject("TavernHearthGlow");
                glowGo.transform.SetParent(transform, false);
                _hearthGlowRenderer = glowGo.AddComponent<SpriteRenderer>();
                _hearthGlowRenderer.sprite = s_hearthGlowSprite;
                _hearthGlowRenderer.sortingOrder = SortingOrderBase;
                _hearthGlowRenderer.enabled = false;
            }

            if (_emberRenderers == null || _emberRenderers.Length != EmberCount)
            {
                _emberRenderers = new SpriteRenderer[EmberCount];
                for (int i = 0; i < EmberCount; i++)
                {
                    GameObject emberGo = new GameObject($"TavernHearthEmber_{i}");
                    emberGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = emberGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_hearthEmberSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _emberRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 4.2f);
            float glowScale = Mathf.Lerp(0.94f, 1.12f, pulse);

            _hearthGlowRenderer.enabled = true;
            _hearthGlowRenderer.transform.position = _hearthWorldPos;
            _hearthGlowRenderer.transform.localScale = new Vector3(glowScale, glowScale * 0.78f, 1f);
            _hearthGlowRenderer.color = new Color(1.00f, 0.66f, 0.28f, Mathf.Lerp(0.32f, 0.54f, pulse));

            for (int i = 0; i < EmberCount; i++)
            {
                SpriteRenderer sr = _emberRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.62f + i * 0.08f) + i * 0.25f, 1f);
                float spreadX = (i - 1.5f) * 0.1875f;
                float swayX = Mathf.Sin(cycle * Mathf.PI * 2f + i * 1.2f) * 0.0625f;
                float riseY = Mathf.Lerp(0.0625f, 0.8125f, cycle);

                Vector3 rawPos = new Vector3(
                    _hearthWorldPos.x + spreadX + swayX,
                    _hearthWorldPos.y + riseY,
                    _hearthWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, Mathf.Lerp(0.58f, 0.90f, 1f - cycle), 0.26f, Mathf.Clamp01(0.18f + alpha * 0.82f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_hearthGlowSprite == null)
            {
                s_hearthGlowSprite = BuildHearthGlowSprite();
            }

            if (s_hearthEmberSprite == null)
            {
                s_hearthEmberSprite = BuildHearthEmberSprite();
            }
        }

        private static Sprite BuildHearthGlowSprite()
        {
            Texture2D tex = new Texture2D(GlowTextureSize, GlowTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTavernHearthGlowTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outer = new Color32(236, 128, 48, 120);
            Color32 mid = new Color32(252, 184, 78, 190);
            Color32 core = new Color32(255, 232, 148, 240);

            Color32[] pixels = new Color32[GlowTextureSize * GlowTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (GlowTextureSize - 1) * 0.5f;
            for (int y = 0; y < GlowTextureSize; y++)
            {
                for (int x = 0; x < GlowTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 3.2f)
                    {
                        pixels[y * GlowTextureSize + x] = core;
                    }
                    else if (dist <= 5.8f)
                    {
                        pixels[y * GlowTextureSize + x] = mid;
                    }
                    else if (dist <= 8.2f)
                    {
                        pixels[y * GlowTextureSize + x] = outer;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, GlowTextureSize, GlowTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildHearthEmberSprite()
        {
            Texture2D tex = new Texture2D(EmberTextureSize, EmberTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveTavernHearthEmberTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(255, 152, 54, 210);
            Color32 core = new Color32(255, 244, 188, 255);

            Color32[] pixels = new Color32[EmberTextureSize * EmberTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * EmberTextureSize + 1] = core;
            pixels[1 * EmberTextureSize + 2] = core;
            pixels[2 * EmberTextureSize + 1] = rim;
            pixels[2 * EmberTextureSize + 2] = rim;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, EmberTextureSize, EmberTextureSize),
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
