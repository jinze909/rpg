using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Phase 109 live on-screen harbor dock drying fishing-net dewdrop glints and warm sea-mist halo.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveHarborFishermanNetSparkleOverhaul : MonoBehaviour
    {
        public const int DewdropCount = 4;
        public const float PixelsPerUnit = 16f;

        private const int HaloTextureWidth = 18;
        private const int HaloTextureHeight = 10;
        private const int DewdropTextureSize = 5;
        private const int SortingOrderBase = 804;

        private static readonly Vector2[] s_dewdropOffsets =
        {
            new Vector2(-0.5625f,  0.1875f),
            new Vector2(-0.1875f, -0.0625f),
            new Vector2( 0.2500f,  0.1250f),
            new Vector2( 0.5625f, -0.1250f)
        };

        private static RpgLiveHarborFishermanNetSparkleOverhaul s_instance;
        private static Sprite s_mistHaloSprite;
        private static Sprite s_dewdropGlintSprite;

        private SpriteRenderer _mistHaloRenderer;
        private SpriteRenderer[] _dewdropRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveHarborFishermanNetSparkleOverhaul Instance => s_instance;
        public bool IsNetSparkleActive => _isActive;
        public int DewdropRendererCount => DewdropCount;
        public SpriteRenderer MistHaloRenderer => _mistHaloRenderer;
        public SpriteRenderer[] DewdropRenderers => _dewdropRenderers;

        public int ActiveDewdropCount
        {
            get
            {
                if (!_isActive || _dewdropRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _dewdropRenderers.Length; i++)
                {
                    if (_dewdropRenderers[i] != null && _dewdropRenderers[i].enabled)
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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

            GameObject host = new GameObject(nameof(RpgLiveHarborFishermanNetSparkleOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveHarborFishermanNetSparkleOverhaul>();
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

            StepNetSparkle(Time.deltaTime);
        }

        public void SetNetSparkleActive(bool active, Vector3 dockWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(dockWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepNetSparkle(float deltaTime)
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

            if (_mistHaloRenderer != null)
            {
                _mistHaloRenderer.enabled = false;
            }

            if (_dewdropRenderers != null)
            {
                for (int i = 0; i < _dewdropRenderers.Length; i++)
                {
                    if (_dewdropRenderers[i] != null)
                    {
                        _dewdropRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_mistHaloSprite);
            DestroySpriteAndTexture(ref s_dewdropGlintSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_mistHaloRenderer == null)
            {
                GameObject haloGo = new GameObject("HarborFishingNetMistHalo");
                haloGo.transform.SetParent(transform, false);
                _mistHaloRenderer = haloGo.AddComponent<SpriteRenderer>();
                _mistHaloRenderer.sprite = s_mistHaloSprite;
                _mistHaloRenderer.sortingOrder = SortingOrderBase;
                _mistHaloRenderer.enabled = false;
            }

            if (_dewdropRenderers == null || _dewdropRenderers.Length != DewdropCount)
            {
                _dewdropRenderers = new SpriteRenderer[DewdropCount];
                for (int i = 0; i < DewdropCount; i++)
                {
                    GameObject dewGo = new GameObject($"HarborFishingNetDewdrop_{i}");
                    dewGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = dewGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_dewdropGlintSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _dewdropRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 2.2f);

            _mistHaloRenderer.enabled = true;
            _mistHaloRenderer.transform.position = _originWorldPos;
            _mistHaloRenderer.transform.localScale = new Vector3(Mathf.Lerp(0.95f, 1.08f, pulse), 1f, 1f);
            _mistHaloRenderer.color = new Color(0.86f, 0.96f, 1.00f, Mathf.Lerp(0.18f, 0.34f, pulse));

            for (int i = 0; i < DewdropCount; i++)
            {
                SpriteRenderer sr = _dewdropRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float phase = _elapsedSeconds * (2.6f + i * 0.4f) + i * 1.25f;
                float twinkle = 0.5f + 0.5f * Mathf.Sin(phase);
                float swayX = Mathf.Sin(phase * 0.5f) * 0.0625f;

                Vector2 baseOffset = s_dewdropOffsets[i];
                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + baseOffset.x + swayX,
                    _originWorldPos.y + baseOffset.y,
                    _originWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(0.92f, 0.99f, 1.00f, Mathf.Lerp(0.22f, 0.96f, twinkle));
            }
        }

        private static void EnsureSprites()
        {
            if (s_mistHaloSprite == null)
            {
                s_mistHaloSprite = BuildMistHaloSprite();
            }

            if (s_dewdropGlintSprite == null)
            {
                s_dewdropGlintSprite = BuildDewdropGlintSprite();
            }
        }

        private static Sprite BuildMistHaloSprite()
        {
            Texture2D tex = new Texture2D(HaloTextureWidth, HaloTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborNetMistTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(186, 232, 248, 125);

            Color32[] pixels = new Color32[HaloTextureWidth * HaloTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float cx = (HaloTextureWidth - 1) * 0.5f;
            float cy = (HaloTextureHeight - 1) * 0.5f;
            for (int y = 0; y < HaloTextureHeight; y++)
            {
                for (int x = 0; x < HaloTextureWidth; x++)
                {
                    float nx = (x - cx) / 7.8f;
                    float ny = (y - cy) / 3.8f;
                    if (nx * nx + ny * ny <= 1f)
                    {
                        pixels[y * HaloTextureWidth + x] = mist;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, HaloTextureWidth, HaloTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildDewdropGlintSprite()
        {
            Texture2D tex = new Texture2D(DewdropTextureSize, DewdropTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveHarborNetDewTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 cyan = new Color32(168, 234, 255, 215);
            Color32 core = new Color32(250, 254, 255, 255);

            Color32[] pixels = new Color32[DewdropTextureSize * DewdropTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = DewdropTextureSize / 2;
            pixels[c * DewdropTextureSize + c] = core;
            pixels[(c - 1) * DewdropTextureSize + c] = cyan;
            pixels[(c + 1) * DewdropTextureSize + c] = cyan;
            pixels[c * DewdropTextureSize + (c - 1)] = cyan;
            pixels[c * DewdropTextureSize + (c + 1)] = cyan;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, DewdropTextureSize, DewdropTextureSize),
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
