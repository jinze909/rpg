using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 111 live on-screen moored harbor rowboat warm water reflection and 4 trailing oar-wake ripples.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborRowboatOarRippleOverhaul : MonoBehaviour
    {
        public const int WakeCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int ReflectionTextureWidth = 18;
        private const int ReflectionTextureHeight = 6;
        private const int WakeTextureWidth = 12;
        private const int WakeTextureHeight = 4;
        private const int SortingOrderBase = 820;

        private static RpgLiveHarborRowboatOarRippleOverhaul s_instance;
        private static Sprite s_hullReflectionSprite;
        private static Sprite s_wakeRippleSprite;

        private SpriteRenderer _hullReflectionRenderer;
        private SpriteRenderer[] _wakeRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborRowboatOarRippleOverhaul Instance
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
        public bool IsRowboatWakeActive => _isActive;
        public int WakeRendererCount => WakeCount;
        public SpriteRenderer HullReflectionRenderer => _hullReflectionRenderer;
        public SpriteRenderer[] WakeRenderers => _wakeRenderers;

        public int ActiveWakeCount
        {
            get
            {
                if (!_isActive || _wakeRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _wakeRenderers.Length; i++)
                {
                    if (_wakeRenderers[i] != null && _wakeRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborRowboatOarRippleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborRowboatOarRippleOverhaul>();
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

            StepRowboatWake(Time.deltaTime);
        }

        public void SetRowboatWakeActive(bool active, Vector3 boatWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(boatWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepRowboatWake(float deltaTime)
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

            if (_hullReflectionRenderer != null)
            {
                _hullReflectionRenderer.enabled = false;
            }

            if (_wakeRenderers != null)
            {
                for (int i = 0; i < _wakeRenderers.Length; i++)
                {
                    if (_wakeRenderers[i] != null)
                    {
                        _wakeRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_hullReflectionSprite);
            DestroySpriteAndTexture(ref s_wakeRippleSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_hullReflectionRenderer == null)
            {
                GameObject reflGo = new GameObject("HarborRowboatHullReflection");
                reflGo.transform.SetParent(transform, false);
                _hullReflectionRenderer = reflGo.AddComponent<SpriteRenderer>();
                _hullReflectionRenderer.sprite = s_hullReflectionSprite;
                _hullReflectionRenderer.sortingOrder = SortingOrderBase;
                _hullReflectionRenderer.enabled = false;
            }

            if (_wakeRenderers == null || _wakeRenderers.Length != WakeCount)
            {
                _wakeRenderers = new SpriteRenderer[WakeCount];
                for (int i = 0; i < WakeCount; i++)
                {
                    GameObject wakeGo = new GameObject($"HarborRowboatWakeRipple_{i}");
                    wakeGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = wakeGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_wakeRippleSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _wakeRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float sway = Mathf.Sin(_elapsedSeconds * 2.1f);
            float reflOffsetY = -0.1875f + sway * 0.0625f;

            _hullReflectionRenderer.enabled = true;
            _hullReflectionRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y + reflOffsetY,
                _originWorldPos.z));
            _hullReflectionRenderer.transform.localScale = new Vector3(1f + sway * 0.06f, 1f, 1f);
            _hullReflectionRenderer.color = new Color(0.96f, 0.88f, 0.68f, 0.42f + 0.14f * (0.5f + 0.5f * sway));

            for (int i = 0; i < WakeCount; i++)
            {
                SpriteRenderer sr = _wakeRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * 0.70f + i * 0.25f, 1f);
                float side = (i % 2 == 0) ? -1f : 1f;
                float driftX = side * Mathf.Lerp(0.1875f, 0.9375f, cycle);
                float driftY = -0.125f - cycle * 0.375f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + driftX,
                    _originWorldPos.y + driftY,
                    _originWorldPos.z);

                float alpha = (1f - cycle) * 0.82f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = new Vector3(Mathf.Lerp(0.80f, 1.30f, cycle), 1f, 1f);
                sr.color = new Color(0.86f, 0.96f, 1.00f, Mathf.Clamp01(0.14f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_hullReflectionSprite == null)
            {
                s_hullReflectionSprite = BuildHullReflectionSprite();
            }

            if (s_wakeRippleSprite == null)
            {
                s_wakeRippleSprite = BuildWakeRippleSprite();
            }
        }

        private static Sprite BuildHullReflectionSprite()
        {
            Texture2D tex = new Texture2D(ReflectionTextureWidth, ReflectionTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborRowboatReflTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 warmReflect = new Color32(236, 206, 148, 175);
            Color32 core = new Color32(252, 238, 198, 225);

            Color32[] pixels = new Color32[ReflectionTextureWidth * ReflectionTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 2; x < ReflectionTextureWidth - 2; x++)
            {
                pixels[2 * ReflectionTextureWidth + x] = (x >= 5 && x <= 12) ? core : warmReflect;
                if (x >= 4 && x <= 13)
                {
                    pixels[3 * ReflectionTextureWidth + x] = warmReflect;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, ReflectionTextureWidth, ReflectionTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildWakeRippleSprite()
        {
            Texture2D tex = new Texture2D(WakeTextureWidth, WakeTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborRowboatWakeTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 foam = new Color32(204, 240, 255, 225);
            Color32 crest = new Color32(248, 254, 255, 255);

            Color32[] pixels = new Color32[WakeTextureWidth * WakeTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int x = 1; x < WakeTextureWidth - 1; x++)
            {
                pixels[1 * WakeTextureWidth + x] = (x >= 4 && x <= 7) ? crest : foam;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, WakeTextureWidth, WakeTextureHeight),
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
