using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 102 live on-screen combat gale slash wind-blade crescent and 4 swirling wind streaks.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatWindBladeGustArcOverhaul : MonoBehaviour
    {
        public const int StreakCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.50f;

        private const int CrescentTextureWidth = 14;
        private const int CrescentTextureHeight = 20;
        private const int StreakTextureWidth = 10;
        private const int StreakTextureHeight = 3;
        private const int SortingOrderBase = 748;

        private static RpgLiveCombatWindBladeGustArcOverhaul s_instance;
        private static Sprite s_windCrescentSprite;
        private static Sprite s_windStreakSprite;

        private SpriteRenderer _crescentRenderer;
        private SpriteRenderer[] _streakRenderers;
        private Vector3 _originWorldPos;
        private float _facingSign = 1f;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatWindBladeGustArcOverhaul Instance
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
        public bool IsWindBladeActive => _isActive;
        public int StreakRendererCount => StreakCount;
        public SpriteRenderer CrescentRenderer => _crescentRenderer;
        public SpriteRenderer[] StreakRenderers => _streakRenderers;

        public int ActiveStreakCount
        {
            get
            {
                if (!_isActive || _streakRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _streakRenderers.Length; i++)
                {
                    if (_streakRenderers[i] != null && _streakRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatWindBladeGustArcOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatWindBladeGustArcOverhaul>();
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

            StepWindBladeGust(Time.deltaTime);
        }

        public void TriggerWindBladeGust(
            Vector3 worldPos,
            float facingDirectionX = 1f,
            float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _facingSign = facingDirectionX < 0f ? -1f : 1f;
            _durationSeconds = Mathf.Max(0.12f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepWindBladeGust(float deltaTime)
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

            if (_crescentRenderer != null)
            {
                _crescentRenderer.enabled = false;
            }

            if (_streakRenderers != null)
            {
                for (int i = 0; i < _streakRenderers.Length; i++)
                {
                    if (_streakRenderers[i] != null)
                    {
                        _streakRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_windCrescentSprite);
            DestroySpriteAndTexture(ref s_windStreakSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_crescentRenderer == null)
            {
                GameObject crescentGo = new GameObject("CombatWindBladeCrescent");
                crescentGo.transform.SetParent(transform, false);
                _crescentRenderer = crescentGo.AddComponent<SpriteRenderer>();
                _crescentRenderer.sprite = s_windCrescentSprite;
                _crescentRenderer.sortingOrder = SortingOrderBase;
                _crescentRenderer.enabled = false;
            }

            if (_streakRenderers == null || _streakRenderers.Length != StreakCount)
            {
                _streakRenderers = new SpriteRenderer[StreakCount];
                for (int i = 0; i < StreakCount; i++)
                {
                    GameObject streakGo = new GameObject($"CombatWindGustStreak_{i}");
                    streakGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = streakGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_windStreakSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _streakRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.6f);
            float sweepX = _facingSign * Mathf.Lerp(-0.1875f, 0.875f, easeOut);
            float crescentAlpha = 1f - t * t;

            _crescentRenderer.enabled = true;
            _crescentRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x + sweepX,
                _originWorldPos.y,
                _originWorldPos.z));
            _crescentRenderer.transform.localScale = new Vector3(_facingSign * Mathf.Lerp(0.85f, 1.25f, easeOut), 1f, 1f);
            _crescentRenderer.color = new Color(0.76f, 0.99f, 0.88f, Mathf.Clamp01(crescentAlpha));

            for (int i = 0; i < StreakCount; i++)
            {
                SpriteRenderer sr = _streakRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float bandY = (i - 1.5f) * 0.25f + Mathf.Sin(t * Mathf.PI * 2f + i) * 0.0625f;
                float streakOffsetX = _facingSign * Mathf.Lerp(-0.3125f, 1.0625f + (i % 2) * 0.1875f, easeOut);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + streakOffsetX,
                    _originWorldPos.y + bandY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = new Vector3(_facingSign, 1f, 1f);
                sr.color = new Color(0.84f, 1.00f, 0.92f, Mathf.Clamp01(0.18f + alpha * 0.78f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_windCrescentSprite == null)
            {
                s_windCrescentSprite = BuildWindCrescentSprite();
            }

            if (s_windStreakSprite == null)
            {
                s_windStreakSprite = BuildWindStreakSprite();
            }
        }

        private static Sprite BuildWindCrescentSprite()
        {
            Texture2D tex = new Texture2D(CrescentTextureWidth, CrescentTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatWindCrescentTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 celadon = new Color32(138, 236, 194, 215);
            Color32 ivoryEdge = new Color32(242, 255, 246, 255);

            Color32[] pixels = new Color32[CrescentTextureWidth * CrescentTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float cy = (CrescentTextureHeight - 1) * 0.5f;
            for (int y = 1; y < CrescentTextureHeight - 1; y++)
            {
                float ny = (y - cy) / 9.2f;
                int outerX = Mathf.RoundToInt(11.5f - ny * ny * 7.5f);
                int innerX = Mathf.RoundToInt(8.0f - ny * ny * 5.2f);
                for (int x = Mathf.Max(0, innerX); x <= Mathf.Min(CrescentTextureWidth - 1, outerX); x++)
                {
                    pixels[y * CrescentTextureWidth + x] = (x >= outerX - 1) ? ivoryEdge : celadon;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, CrescentTextureWidth, CrescentTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildWindStreakSprite()
        {
            Texture2D tex = new Texture2D(StreakTextureWidth, StreakTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatWindStreakTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(168, 244, 212, 200);
            Color32 edge = new Color32(244, 255, 248, 245);

            Color32[] pixels = new Color32[StreakTextureWidth * StreakTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < StreakTextureWidth - 1; x++)
            {
                pixels[1 * StreakTextureWidth + x] = (x >= 5 && x <= 7) ? edge : mist;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, StreakTextureWidth, StreakTextureHeight),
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
