using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 107 live on-screen harbor channel bell buoy blinking beacon glow and 4 concentric sea ripples.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborBellBuoyWaveBobOverhaul : MonoBehaviour
    {
        public const int RippleCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int BeaconTextureSize = 12;
        private const int RippleTextureWidth = 18;
        private const int RippleTextureHeight = 8;
        private const int SortingOrderBase = 788;

        private static RpgLiveHarborBellBuoyWaveBobOverhaul s_instance;
        private static Sprite s_beaconGlowSprite;
        private static Sprite s_seaRippleSprite;

        private SpriteRenderer _beaconGlowRenderer;
        private SpriteRenderer[] _rippleRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborBellBuoyWaveBobOverhaul Instance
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
        public bool IsBellBuoyActive => _isActive;
        public int RippleRendererCount => RippleCount;
        public SpriteRenderer BeaconGlowRenderer => _beaconGlowRenderer;
        public SpriteRenderer[] RippleRenderers => _rippleRenderers;

        public int ActiveRippleCount
        {
            get
            {
                if (!_isActive || _rippleRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    if (_rippleRenderers[i] != null && _rippleRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborBellBuoyWaveBobOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborBellBuoyWaveBobOverhaul>();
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

            StepBellBuoy(Time.deltaTime);
        }

        public void SetBellBuoyActive(bool active, Vector3 buoyWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(buoyWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepBellBuoy(float deltaTime)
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

            if (_beaconGlowRenderer != null)
            {
                _beaconGlowRenderer.enabled = false;
            }

            if (_rippleRenderers != null)
            {
                for (int i = 0; i < _rippleRenderers.Length; i++)
                {
                    if (_rippleRenderers[i] != null)
                    {
                        _rippleRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_beaconGlowSprite);
            DestroySpriteAndTexture(ref s_seaRippleSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_beaconGlowRenderer == null)
            {
                GameObject beaconGo = new GameObject("HarborBellBuoyBeacon");
                beaconGo.transform.SetParent(transform, false);
                _beaconGlowRenderer = beaconGo.AddComponent<SpriteRenderer>();
                _beaconGlowRenderer.sprite = s_beaconGlowSprite;
                _beaconGlowRenderer.sortingOrder = SortingOrderBase;
                _beaconGlowRenderer.enabled = false;
            }

            if (_rippleRenderers == null || _rippleRenderers.Length != RippleCount)
            {
                _rippleRenderers = new SpriteRenderer[RippleCount];
                for (int i = 0; i < RippleCount; i++)
                {
                    GameObject rippleGo = new GameObject($"HarborBellBuoyRipple_{i}");
                    rippleGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = rippleGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_seaRippleSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _rippleRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float bobY = Mathf.Sin(_elapsedSeconds * 2.4f) * 0.0625f;
            float blink = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 3.8f);

            _beaconGlowRenderer.enabled = true;
            _beaconGlowRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y + 0.50f + bobY,
                _originWorldPos.z));
            _beaconGlowRenderer.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.25f, blink);
            _beaconGlowRenderer.color = new Color(1.00f, 0.72f, 0.34f, Mathf.Lerp(0.28f, 0.96f, blink));

            for (int i = 0; i < RippleCount; i++)
            {
                SpriteRenderer sr = _rippleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * 0.65f + i * 0.25f, 1f);
                float scale = Mathf.Lerp(0.70f, 1.65f, cycle);
                float alpha = (1f - cycle) * 0.80f;

                sr.enabled = true;
                sr.transform.position = _originWorldPos;
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(0.80f, 0.95f, 1.00f, Mathf.Clamp01(0.12f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_beaconGlowSprite == null)
            {
                s_beaconGlowSprite = BuildBeaconGlowSprite();
            }

            if (s_seaRippleSprite == null)
            {
                s_seaRippleSprite = BuildSeaRippleSprite();
            }
        }

        private static Sprite BuildBeaconGlowSprite()
        {
            Texture2D tex = new Texture2D(BeaconTextureSize, BeaconTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborBuoyBeaconTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 amber = new Color32(246, 152, 54, 185);
            Color32 core = new Color32(255, 244, 192, 255);

            Color32[] pixels = new Color32[BeaconTextureSize * BeaconTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (BeaconTextureSize - 1) * 0.5f;
            for (int y = 0; y < BeaconTextureSize; y++)
            {
                for (int x = 0; x < BeaconTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 2.3f)
                    {
                        pixels[y * BeaconTextureSize + x] = core;
                    }
                    else if (dist <= 4.8f)
                    {
                        pixels[y * BeaconTextureSize + x] = amber;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, BeaconTextureSize, BeaconTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildSeaRippleSprite()
        {
            Texture2D tex = new Texture2D(RippleTextureWidth, RippleTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborBuoyRippleTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 foam = new Color32(214, 244, 255, 225);

            Color32[] pixels = new Color32[RippleTextureWidth * RippleTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float cx = (RippleTextureWidth - 1) * 0.5f;
            float cy = (RippleTextureHeight - 1) * 0.5f;
            for (int y = 0; y < RippleTextureHeight; y++)
            {
                for (int x = 0; x < RippleTextureWidth; x++)
                {
                    float nx = (x - cx) / 7.5f;
                    float ny = (y - cy) / 2.8f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.78f && r <= 1.05f)
                    {
                        pixels[y * RippleTextureWidth + x] = foam;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RippleTextureWidth, RippleTextureHeight),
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
