using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 104 live on-screen coastal cliffside and lighthouse drifting gull feathers and 3 breeze motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborLighthouseGullFeatherDriftOverhaul : MonoBehaviour
    {
        public const int FeatherCount = 3;
        public const int MoteCount = 3;
        public const float PixelsPerUnit = 16f;

        private const int FeatherTextureWidth = 8;
        private const int FeatherTextureHeight = 5;
        private const int MoteTextureSize = 3;
        private const int SortingOrderBase = 764;

        private static RpgLiveHarborLighthouseGullFeatherDriftOverhaul s_instance;
        private static Sprite s_gullFeatherSprite;
        private static Sprite s_breezeMoteSprite;

        private SpriteRenderer[] _featherRenderers;
        private SpriteRenderer[] _moteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborLighthouseGullFeatherDriftOverhaul Instance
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
        public bool IsFeatherDriftActive => _isActive;
        public int FeatherRendererCount => FeatherCount;
        public int MoteRendererCount => MoteCount;
        public SpriteRenderer[] FeatherRenderers => _featherRenderers;
        public SpriteRenderer[] MoteRenderers => _moteRenderers;

        public int ActiveFeatherCount
        {
            get
            {
                if (!_isActive || _featherRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _featherRenderers.Length; i++)
                {
                    if (_featherRenderers[i] != null && _featherRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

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

            GameObject host = new GameObject(nameof(RpgLiveHarborLighthouseGullFeatherDriftOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborLighthouseGullFeatherDriftOverhaul>();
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

            StepFeatherDrift(Time.deltaTime);
        }

        public void SetFeatherDriftActive(bool active, Vector3 cliffWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(cliffWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepFeatherDrift(float deltaTime)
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

            if (_featherRenderers != null)
            {
                for (int i = 0; i < _featherRenderers.Length; i++)
                {
                    if (_featherRenderers[i] != null)
                    {
                        _featherRenderers[i].enabled = false;
                    }
                }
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
            DestroySpriteAndTexture(ref s_gullFeatherSprite);
            DestroySpriteAndTexture(ref s_breezeMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_featherRenderers == null || _featherRenderers.Length != FeatherCount)
            {
                _featherRenderers = new SpriteRenderer[FeatherCount];
                for (int i = 0; i < FeatherCount; i++)
                {
                    GameObject featherGo = new GameObject($"LighthouseGullFeather_{i}");
                    featherGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = featherGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_gullFeatherSprite;
                    sr.sortingOrder = SortingOrderBase + i;
                    sr.enabled = false;
                    _featherRenderers[i] = sr;
                }
            }

            if (_moteRenderers == null || _moteRenderers.Length != MoteCount)
            {
                _moteRenderers = new SpriteRenderer[MoteCount];
                for (int i = 0; i < MoteCount; i++)
                {
                    GameObject moteGo = new GameObject($"LighthouseBreezeMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_breezeMoteSprite;
                    sr.sortingOrder = SortingOrderBase + FeatherCount + i;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            for (int i = 0; i < FeatherCount; i++)
            {
                SpriteRenderer sr = _featherRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.42f + i * 0.06f) + i * 0.33f, 1f);
                float swayX = (i - 1) * 0.5625f + Mathf.Sin(cycle * Mathf.PI * 3f + i) * 0.25f;
                float fallY = Mathf.Lerp(0.875f, -0.375f, cycle);
                float rockAngle = Mathf.Sin(cycle * Mathf.PI * 3f + i) * 26f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + swayX,
                    _originWorldPos.y + fallY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, rockAngle);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.98f, 0.99f, 1.00f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                SpriteRenderer sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.58f + i * 0.09f) + i * 0.33f, 1f);
                float driftX = Mathf.Lerp(-0.625f, 0.75f, cycle);
                float bandY = (i - 1) * 0.3125f + Mathf.Cos(cycle * Mathf.PI * 2f + i) * 0.0625f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + driftX,
                    _originWorldPos.y + bandY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.68f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.96f, 0.80f, Mathf.Clamp01(0.16f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_gullFeatherSprite == null)
            {
                s_gullFeatherSprite = BuildGullFeatherSprite();
            }

            if (s_breezeMoteSprite == null)
            {
                s_breezeMoteSprite = BuildBreezeMoteSprite();
            }
        }

        private static Sprite BuildGullFeatherSprite()
        {
            Texture2D tex = new Texture2D(FeatherTextureWidth, FeatherTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLighthouseGullFeatherTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 slateTip = new Color32(158, 174, 192, 235);
            Color32 ivory = new Color32(246, 250, 255, 255);

            Color32[] pixels = new Color32[FeatherTextureWidth * FeatherTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[2 * FeatherTextureWidth + 1] = ivory;
            pixels[2 * FeatherTextureWidth + 2] = ivory;
            pixels[2 * FeatherTextureWidth + 3] = ivory;
            pixels[2 * FeatherTextureWidth + 4] = ivory;
            pixels[2 * FeatherTextureWidth + 5] = slateTip;
            pixels[2 * FeatherTextureWidth + 6] = slateTip;
            pixels[3 * FeatherTextureWidth + 2] = ivory;
            pixels[3 * FeatherTextureWidth + 3] = ivory;
            pixels[3 * FeatherTextureWidth + 4] = slateTip;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, FeatherTextureWidth, FeatherTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildBreezeMoteSprite()
        {
            Texture2D tex = new Texture2D(MoteTextureSize, MoteTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLighthouseBreezeMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 warmIvory = new Color32(255, 248, 212, 245);

            Color32[] pixels = new Color32[MoteTextureSize * MoteTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * MoteTextureSize + 1] = warmIvory;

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
