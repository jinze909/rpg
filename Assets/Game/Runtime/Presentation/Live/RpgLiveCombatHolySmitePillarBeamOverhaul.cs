using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 108 live on-screen combat holy smite vertical sun-pillar beam and 4 rising halo sparks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatHolySmitePillarBeamOverhaul : MonoBehaviour
    {
        public const int SparkCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.68f;

        private const int PillarTextureWidth = 12;
        private const int PillarTextureHeight = 32;
        private const int SparkTextureSize = 7;
        private const int SortingOrderBase = 796;

        private static RpgLiveCombatHolySmitePillarBeamOverhaul s_instance;
        private static Sprite s_pillarBeamSprite;
        private static Sprite s_haloSparkSprite;

        private SpriteRenderer _pillarBeamRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private Vector3 _targetWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatHolySmitePillarBeamOverhaul Instance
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
        public bool IsHolySmiteActive => _isActive;
        public int SparkRendererCount => SparkCount;
        public SpriteRenderer PillarBeamRenderer => _pillarBeamRenderer;
        public SpriteRenderer[] SparkRenderers => _sparkRenderers;

        public int ActiveSparkCount
        {
            get
            {
                if (!_isActive || _sparkRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null && _sparkRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatHolySmitePillarBeamOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatHolySmitePillarBeamOverhaul>();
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

            StepHolySmite(Time.deltaTime);
        }

        public void TriggerHolySmite(Vector3 targetWorldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _targetWorldPos = QuantizeToPixelGrid(targetWorldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepHolySmite(float deltaTime)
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

            if (_pillarBeamRenderer != null)
            {
                _pillarBeamRenderer.enabled = false;
            }

            if (_sparkRenderers != null)
            {
                for (int i = 0; i < _sparkRenderers.Length; i++)
                {
                    if (_sparkRenderers[i] != null)
                    {
                        _sparkRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_pillarBeamSprite);
            DestroySpriteAndTexture(ref s_haloSparkSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_pillarBeamRenderer == null)
            {
                GameObject pillarGo = new GameObject("CombatHolySmitePillar");
                pillarGo.transform.SetParent(transform, false);
                _pillarBeamRenderer = pillarGo.AddComponent<SpriteRenderer>();
                _pillarBeamRenderer.sprite = s_pillarBeamSprite;
                _pillarBeamRenderer.sortingOrder = SortingOrderBase;
                _pillarBeamRenderer.enabled = false;
            }

            if (_sparkRenderers == null || _sparkRenderers.Length != SparkCount)
            {
                _sparkRenderers = new SpriteRenderer[SparkCount];
                for (int i = 0; i < SparkCount; i++)
                {
                    GameObject sparkGo = new GameObject($"CombatHolySmiteSpark_{i}");
                    sparkGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_haloSparkSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _sparkRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float beamAlpha = Mathf.Sin(t * Mathf.PI);
            float beamWidth = Mathf.Lerp(1.20f, 0.55f, t);

            _pillarBeamRenderer.enabled = true;
            _pillarBeamRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _targetWorldPos.x,
                _targetWorldPos.y + 1.00f,
                _targetWorldPos.z));
            _pillarBeamRenderer.transform.localScale = new Vector3(beamWidth, 1f, 1f);
            _pillarBeamRenderer.color = new Color(1.00f, 0.96f, 0.76f, Mathf.Clamp01(0.24f + beamAlpha * 0.74f));

            for (int i = 0; i < SparkCount; i++)
            {
                SpriteRenderer sr = _sparkRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float spreadX = (i - 1.5f) * 0.25f;
                float swayX = Mathf.Sin(t * 7.8f + i * 1.4f) * 0.0625f;
                float riseY = Mathf.Lerp(0.125f, 1.375f + (i % 2) * 0.1875f, easeOut);

                Vector3 rawPos = new Vector3(
                    _targetWorldPos.x + spreadX + swayX,
                    _targetWorldPos.y + riseY,
                    _targetWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.95f, 0.68f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_pillarBeamSprite == null)
            {
                s_pillarBeamSprite = BuildPillarBeamSprite();
            }

            if (s_haloSparkSprite == null)
            {
                s_haloSparkSprite = BuildHaloSparkSprite();
            }
        }

        private static Sprite BuildPillarBeamSprite()
        {
            Texture2D tex = new Texture2D(PillarTextureWidth, PillarTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatHolyPillarTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 goldEdge = new Color32(248, 214, 108, 170);
            Color32 ivoryCore = new Color32(255, 252, 232, 245);

            Color32[] pixels = new Color32[PillarTextureWidth * PillarTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < PillarTextureHeight; y++)
            {
                for (int x = 2; x < PillarTextureWidth - 2; x++)
                {
                    bool core = x >= 4 && x <= 7;
                    pixels[y * PillarTextureWidth + x] = core ? ivoryCore : goldEdge;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, PillarTextureWidth, PillarTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildHaloSparkSprite()
        {
            Texture2D tex = new Texture2D(SparkTextureSize, SparkTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatHolySparkTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(252, 218, 106, 215);
            Color32 core = new Color32(255, 254, 238, 255);

            Color32[] pixels = new Color32[SparkTextureSize * SparkTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = SparkTextureSize / 2;
            pixels[c * SparkTextureSize + c] = core;
            pixels[(c - 1) * SparkTextureSize + c] = core;
            pixels[(c + 1) * SparkTextureSize + c] = core;
            pixels[c * SparkTextureSize + (c - 1)] = core;
            pixels[c * SparkTextureSize + (c + 1)] = core;
            pixels[(c - 2) * SparkTextureSize + c] = gold;
            pixels[(c + 2) * SparkTextureSize + c] = gold;
            pixels[c * SparkTextureSize + (c - 2)] = gold;
            pixels[c * SparkTextureSize + (c + 2)] = gold;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, SparkTextureSize, SparkTextureSize),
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
