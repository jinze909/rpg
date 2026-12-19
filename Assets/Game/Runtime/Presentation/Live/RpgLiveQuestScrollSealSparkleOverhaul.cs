using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 98 live on-screen quest accepted / chronicle entry wax-seal bloom and 4 golden quill motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveQuestScrollSealSparkleOverhaul : MonoBehaviour
    {
        public const int MoteCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.88f;

        private const int SealTextureSize = 16;
        private const int MoteTextureSize = 5;
        private const int SortingOrderBase = 716;

        private static RpgLiveQuestScrollSealSparkleOverhaul s_instance;
        private static Sprite s_waxSealSprite;
        private static Sprite s_quillMoteSprite;

        private SpriteRenderer _sealCrestRenderer;
        private SpriteRenderer[] _moteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveQuestScrollSealSparkleOverhaul Instance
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
        public bool IsQuestSealActive => _isActive;
        public int MoteRendererCount => MoteCount;
        public SpriteRenderer SealCrestRenderer => _sealCrestRenderer;
        public SpriteRenderer[] MoteRenderers => _moteRenderers;

        public int ActiveMoteCount
        {
            get
            {
                if (!_isActive || _moteRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null && _moteRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveQuestScrollSealSparkleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveQuestScrollSealSparkleOverhaul>();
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

            StepQuestSealBloom(Time.deltaTime);
        }

        public void TriggerQuestSealBloom(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.18f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepQuestSealBloom(float deltaTime)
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

            if (_sealCrestRenderer != null)
            {
                _sealCrestRenderer.enabled = false;
            }

            if (_moteRenderers != null)
            {
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    if (_moteRenderers[i] != null)
                    {
                        _moteRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_waxSealSprite);
            DestroySpriteAndTexture(ref s_quillMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_sealCrestRenderer == null)
            {
                GameObject sealGo = new GameObject("QuestScrollWaxSeal");
                sealGo.transform.SetParent(transform, false);
                _sealCrestRenderer = sealGo.AddComponent<SpriteRenderer>();
                _sealCrestRenderer.sprite = s_waxSealSprite;
                _sealCrestRenderer.sortingOrder = SortingOrderBase;
                _sealCrestRenderer.enabled = false;
            }

            if (_moteRenderers == null || _moteRenderers.Length != MoteCount)
            {
                _moteRenderers = new SpriteRenderer[MoteCount];
                for (int i = 0; i < MoteCount; i++)
                {
                    GameObject moteGo = new GameObject($"QuestScrollQuillMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_quillMoteSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.4f);
            float sealAlpha = Mathf.Sin(t * Mathf.PI);
            float sealScale = Mathf.Lerp(0.75f, 1.28f, easeOut);

            _sealCrestRenderer.enabled = true;
            _sealCrestRenderer.transform.position = _originWorldPos;
            _sealCrestRenderer.transform.localScale = new Vector3(sealScale, sealScale, 1f);
            _sealCrestRenderer.color = new Color(1.00f, 0.96f, 0.90f, Mathf.Clamp01(0.24f + sealAlpha * 0.76f));

            for (int i = 0; i < MoteCount; i++)
            {
                SpriteRenderer sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float spreadX = (i - 1.5f) * 0.25f;
                float swayX = Mathf.Sin(t * 7.2f + i * 1.45f) * 0.0625f;
                float riseY = Mathf.Lerp(0.0625f, 0.875f + (i % 2) * 0.125f, easeOut);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX + swayX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.92f, 0.62f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_waxSealSprite == null)
            {
                s_waxSealSprite = BuildWaxSealSprite();
            }

            if (s_quillMoteSprite == null)
            {
                s_quillMoteSprite = BuildQuillMoteSprite();
            }
        }

        private static Sprite BuildWaxSealSprite()
        {
            Texture2D tex = new Texture2D(SealTextureSize, SealTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveQuestWaxSealTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 deepRed = new Color32(168, 42, 46, 240);
            Color32 waxCrimson = new Color32(214, 68, 62, 255);
            Color32 goldCrest = new Color32(252, 224, 134, 255);

            Color32[] pixels = new Color32[SealTextureSize * SealTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (SealTextureSize - 1) * 0.5f;
            for (int y = 0; y < SealTextureSize; y++)
            {
                for (int x = 0; x < SealTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 6.2f)
                    {
                        if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 2.4f)
                        {
                            pixels[y * SealTextureSize + x] = goldCrest;
                        }
                        else if (dist >= 4.9f)
                        {
                            pixels[y * SealTextureSize + x] = deepRed;
                        }
                        else
                        {
                            pixels[y * SealTextureSize + x] = waxCrimson;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SealTextureSize, SealTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildQuillMoteSprite()
        {
            Texture2D tex = new Texture2D(MoteTextureSize, MoteTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveQuestQuillMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(248, 212, 108, 220);
            Color32 core = new Color32(255, 252, 226, 255);

            Color32[] pixels = new Color32[MoteTextureSize * MoteTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = MoteTextureSize / 2;
            pixels[c * MoteTextureSize + c] = core;
            pixels[(c - 1) * MoteTextureSize + c] = gold;
            pixels[(c + 1) * MoteTextureSize + c] = gold;
            pixels[c * MoteTextureSize + (c - 1)] = gold;
            pixels[c * MoteTextureSize + (c + 1)] = gold;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, MoteTextureSize, MoteTextureSize),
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
