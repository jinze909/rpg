using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 89 live on-screen combat lightning bolt arc strike and ground static sparks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatLightningArcStrikeOverhaul : MonoBehaviour
    {
        public const int SparkCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.42f;

        private const int BoltTextureWidth = 10;
        private const int BoltTextureHeight = 28;
        private const int SparkTextureSize = 6;
        private const int SortingOrderBase = 654;

        private static RpgLiveCombatLightningArcStrikeOverhaul s_instance;
        private static Sprite s_lightningBoltSprite;
        private static Sprite s_staticSparkSprite;

        private SpriteRenderer _boltRenderer;
        private SpriteRenderer[] _sparkRenderers;
        private Vector3 _targetWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatLightningArcStrikeOverhaul Instance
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
        public bool IsLightningActive => _isActive;
        public int SparkRendererCount => SparkCount;
        public SpriteRenderer BoltRenderer => _boltRenderer;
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

            GameObject host = new GameObject(nameof(RpgLiveCombatLightningArcStrikeOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatLightningArcStrikeOverhaul>();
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

            StepLightningStrike(Time.deltaTime);
        }

        public void TriggerLightningStrike(Vector3 targetWorldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _targetWorldPos = QuantizeToPixelGrid(targetWorldPos);
            _durationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepLightningStrike(float deltaTime)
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

            if (_boltRenderer != null)
            {
                _boltRenderer.enabled = false;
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
            DestroySpriteAndTexture(ref s_lightningBoltSprite);
            DestroySpriteAndTexture(ref s_staticSparkSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_boltRenderer == null)
            {
                GameObject boltGo = new GameObject("CombatLightningBolt");
                boltGo.transform.SetParent(transform, false);
                _boltRenderer = boltGo.AddComponent<SpriteRenderer>();
                _boltRenderer.sprite = s_lightningBoltSprite;
                _boltRenderer.sortingOrder = SortingOrderBase;
                _boltRenderer.enabled = false;
            }

            if (_sparkRenderers == null || _sparkRenderers.Length != SparkCount)
            {
                _sparkRenderers = new SpriteRenderer[SparkCount];
                for (int i = 0; i < SparkCount; i++)
                {
                    GameObject sparkGo = new GameObject($"CombatLightningSpark_{i}");
                    sparkGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_staticSparkSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _sparkRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float flicker = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(t * 28f));
            float boltAlpha = (1f - t * t) * flicker;
            float boltScaleX = Mathf.Lerp(1.15f, 0.75f, t);

            _boltRenderer.enabled = true;
            _boltRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _targetWorldPos.x,
                _targetWorldPos.y + 0.875f,
                _targetWorldPos.z));
            _boltRenderer.transform.localScale = new Vector3(boltScaleX, 1f, 1f);
            _boltRenderer.color = new Color(1f, 0.96f, 0.70f, Mathf.Clamp01(boltAlpha));

            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float sparkFade = 1f - t;

            for (int i = 0; i < SparkCount; i++)
            {
                SpriteRenderer sr = _sparkRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float side = (i % 2 == 0) ? -1f : 1f;
                float tier = (i < 2) ? 0.5625f : 0.9375f;
                float offsetX = side * Mathf.Lerp(0.125f, tier, easeOut);
                float arcY = Mathf.Sin(t * Mathf.PI) * (i < 2 ? 0.25f : 0.125f);

                Vector3 rawPos = new Vector3(
                    _targetWorldPos.x + offsetX,
                    _targetWorldPos.y + arcY,
                    _targetWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1f, 0.92f, 0.45f, Mathf.Clamp01(sparkFade));
            }
        }

        private static void EnsureSprites()
        {
            if (s_lightningBoltSprite == null)
            {
                s_lightningBoltSprite = BuildLightningBoltSprite();
            }

            if (s_staticSparkSprite == null)
            {
                s_staticSparkSprite = BuildStaticSparkSprite();
            }
        }

        private static Sprite BuildLightningBoltSprite()
        {
            Texture2D tex = new Texture2D(BoltTextureWidth, BoltTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatLightningBoltTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 glow = new Color32(138, 212, 255, 210);
            Color32 gold = new Color32(255, 232, 118, 255);
            Color32 core = new Color32(255, 254, 240, 255);

            Color32[] pixels = new Color32[BoltTextureWidth * BoltTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int y = 0; y < BoltTextureHeight; y++)
            {
                int centerX;
                if (y > 20)
                {
                    centerX = 6 - (y - 20) / 3;
                }
                else if (y > 12)
                {
                    centerX = 3 + (y - 12) / 2;
                }
                else if (y > 5)
                {
                    centerX = 7 - (y - 5) / 2;
                }
                else
                {
                    centerX = 4 + y / 3;
                }

                centerX = Mathf.Clamp(centerX, 2, BoltTextureWidth - 3);
                pixels[y * BoltTextureWidth + (centerX - 2)] = glow;
                pixels[y * BoltTextureWidth + (centerX - 1)] = gold;
                pixels[y * BoltTextureWidth + centerX] = core;
                pixels[y * BoltTextureWidth + (centerX + 1)] = gold;
                pixels[y * BoltTextureWidth + (centerX + 2)] = glow;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, BoltTextureWidth, BoltTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildStaticSparkSprite()
        {
            Texture2D tex = new Texture2D(SparkTextureSize, SparkTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatLightningSparkTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 amber = new Color32(255, 216, 86, 225);
            Color32 core = new Color32(255, 252, 224, 255);

            Color32[] pixels = new Color32[SparkTextureSize * SparkTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[2 * SparkTextureSize + 2] = core;
            pixels[2 * SparkTextureSize + 3] = core;
            pixels[3 * SparkTextureSize + 2] = core;
            pixels[3 * SparkTextureSize + 3] = core;
            pixels[1 * SparkTextureSize + 2] = amber;
            pixels[4 * SparkTextureSize + 3] = amber;
            pixels[2 * SparkTextureSize + 1] = amber;
            pixels[3 * SparkTextureSize + 4] = amber;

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
