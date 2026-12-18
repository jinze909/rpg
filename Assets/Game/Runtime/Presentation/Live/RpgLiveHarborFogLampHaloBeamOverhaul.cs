using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 103 live on-screen harbor pier fog-lamp warm amber cone beam and 4 drifting sea-mist motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborFogLampHaloBeamOverhaul : MonoBehaviour
    {
        public const int MistCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int BeamTextureWidth = 18;
        private const int BeamTextureHeight = 20;
        private const int MistTextureSize = 5;
        private const int SortingOrderBase = 756;

        private static RpgLiveHarborFogLampHaloBeamOverhaul s_instance;
        private static Sprite s_beamConeSprite;
        private static Sprite s_mistMoteSprite;

        private SpriteRenderer _beamConeRenderer;
        private SpriteRenderer[] _mistRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborFogLampHaloBeamOverhaul Instance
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
        public bool IsFogLampActive => _isActive;
        public int MistRendererCount => MistCount;
        public SpriteRenderer BeamConeRenderer => _beamConeRenderer;
        public SpriteRenderer[] MistRenderers => _mistRenderers;

        public int ActiveMistCount
        {
            get
            {
                if (!_isActive || _mistRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _mistRenderers.Length; i++)
                {
                    if (_mistRenderers[i] != null && _mistRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveHarborFogLampHaloBeamOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborFogLampHaloBeamOverhaul>();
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

            StepFogLamp(Time.deltaTime);
        }

        public void SetFogLampActive(bool active, Vector3 lampWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(lampWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepFogLamp(float deltaTime)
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

            if (_beamConeRenderer != null)
            {
                _beamConeRenderer.enabled = false;
            }

            if (_mistRenderers != null)
            {
                for (int i = 0; i < _mistRenderers.Length; i++)
                {
                    if (_mistRenderers[i] != null)
                    {
                        _mistRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_beamConeSprite);
            DestroySpriteAndTexture(ref s_mistMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_beamConeRenderer == null)
            {
                GameObject beamGo = new GameObject("HarborFogLampBeamCone");
                beamGo.transform.SetParent(transform, false);
                _beamConeRenderer = beamGo.AddComponent<SpriteRenderer>();
                _beamConeRenderer.sprite = s_beamConeSprite;
                _beamConeRenderer.sortingOrder = SortingOrderBase;
                _beamConeRenderer.enabled = false;
            }

            if (_mistRenderers == null || _mistRenderers.Length != MistCount)
            {
                _mistRenderers = new SpriteRenderer[MistCount];
                for (int i = 0; i < MistCount; i++)
                {
                    GameObject mistGo = new GameObject($"HarborFogLampMistMote_{i}");
                    mistGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = mistGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_mistMoteSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _mistRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 2.4f);

            _beamConeRenderer.enabled = true;
            _beamConeRenderer.transform.position = QuantizeToPixelGrid(new Vector3(
                _originWorldPos.x,
                _originWorldPos.y - 0.5625f,
                _originWorldPos.z));
            _beamConeRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.96f, 1.06f, pulse), 1f, 1f);
            _beamConeRenderer.color = new Color(1.00f, 0.84f, 0.52f, Mathf.Lerp(0.28f, 0.44f, pulse));

            for (int i = 0; i < MistCount; i++)
            {
                SpriteRenderer sr = _mistRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.48f + i * 0.07f) + i * 0.25f, 1f);
                float driftX = Mathf.Lerp(-0.4375f, 0.4375f, cycle);
                float levelY = -0.1875f - i * 0.25f + Mathf.Sin(cycle * Mathf.PI * 2f + i) * 0.0625f;

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + driftX,
                    _originWorldPos.y + levelY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.65f;
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.94f, 0.78f, Mathf.Clamp01(0.14f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_beamConeSprite == null)
            {
                s_beamConeSprite = BuildBeamConeSprite();
            }

            if (s_mistMoteSprite == null)
            {
                s_mistMoteSprite = BuildMistMoteSprite();
            }
        }

        private static Sprite BuildBeamConeSprite()
        {
            Texture2D tex = new Texture2D(BeamTextureWidth, BeamTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborFogLampBeamTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[BeamTextureWidth * BeamTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float centerX = (BeamTextureWidth - 1) * 0.5f;
            for (int y = 0; y < BeamTextureHeight; y++)
            {
                float verticalT = 1f - (y / (float)(BeamTextureHeight - 1));
                float halfWidth = Mathf.Lerp(2.0f, 8.2f, verticalT);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 48f, verticalT));

                for (int x = 0; x < BeamTextureWidth; x++)
                {
                    if (Mathf.Abs(x - centerX) <= halfWidth)
                    {
                        pixels[y * BeamTextureWidth + x] = new Color32(255, 224, 148, alpha);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, BeamTextureWidth, BeamTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildMistMoteSprite()
        {
            Texture2D tex = new Texture2D(MistTextureSize, MistTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborFogLampMistTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(246, 236, 206, 180);
            Color32 core = new Color32(255, 250, 234, 240);

            Color32[] pixels = new Color32[MistTextureSize * MistTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = MistTextureSize / 2;
            pixels[c * MistTextureSize + c] = core;
            pixels[(c - 1) * MistTextureSize + c] = mist;
            pixels[(c + 1) * MistTextureSize + c] = mist;
            pixels[c * MistTextureSize + (c - 1)] = mist;
            pixels[c * MistTextureSize + (c + 1)] = mist;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, MistTextureSize, MistTextureSize),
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
