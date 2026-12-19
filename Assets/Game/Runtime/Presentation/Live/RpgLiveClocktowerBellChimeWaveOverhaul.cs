using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 88 live on-screen harbor clocktower brass bell acoustic chime ripples and sunlit dust motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveClocktowerBellChimeWaveOverhaul : MonoBehaviour
    {
        public const int RingCount = 2;
        public const int MoteCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 1.10f;

        private const int ChimeRingTextureSize = 22;
        private const int MoteTextureSize = 5;
        private const int SortingOrderBase = 646;

        private static RpgLiveClocktowerBellChimeWaveOverhaul s_instance;
        private static Sprite s_chimeRingSprite;
        private static Sprite s_dustMoteSprite;

        private SpriteRenderer[] _chimeRingRenderers;
        private SpriteRenderer[] _moteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveClocktowerBellChimeWaveOverhaul Instance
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
        public bool IsBellChimeActive => _isActive;
        public int ChimeRingCount => RingCount;
        public int MoteRendererCount => MoteCount;
        public SpriteRenderer[] ChimeRingRenderers => _chimeRingRenderers;
        public SpriteRenderer[] MoteRenderers => _moteRenderers;

        public int ActiveRingCount
        {
            get
            {
                if (!_isActive || _chimeRingRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _chimeRingRenderers.Length; i++)
                {
                    if (_chimeRingRenderers[i] != null && _chimeRingRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveClocktowerBellChimeWaveOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveClocktowerBellChimeWaveOverhaul>();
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

            StepBellChime(Time.deltaTime);
        }

        public void TriggerBellChime(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.20f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepBellChime(float deltaTime)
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

            if (_chimeRingRenderers != null)
            {
                for (int i = 0; i < _chimeRingRenderers.Length; i++)
                {
                    if (_chimeRingRenderers[i] != null)
                    {
                        _chimeRingRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_chimeRingSprite);
            DestroySpriteAndTexture(ref s_dustMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_chimeRingRenderers == null || _chimeRingRenderers.Length != RingCount)
            {
                _chimeRingRenderers = new SpriteRenderer[RingCount];
                for (int i = 0; i < RingCount; i++)
                {
                    GameObject ringGo = new GameObject($"ClocktowerChimeRing_{i}");
                    ringGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = ringGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_chimeRingSprite;
                    sr.sortingOrder = SortingOrderBase + i;
                    sr.enabled = false;
                    _chimeRingRenderers[i] = sr;
                }
            }

            if (_moteRenderers == null || _moteRenderers.Length != MoteCount)
            {
                _moteRenderers = new SpriteRenderer[MoteCount];
                for (int i = 0; i < MoteCount; i++)
                {
                    GameObject moteGo = new GameObject($"ClocktowerBellMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_dustMoteSprite;
                    sr.sortingOrder = SortingOrderBase + RingCount + i;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            for (int i = 0; i < RingCount; i++)
            {
                SpriteRenderer ring = _chimeRingRenderers[i];
                if (ring == null)
                {
                    continue;
                }

                float phaseT = Mathf.Clamp01((t - i * 0.14f) / (1f - i * 0.14f));
                float easeOut = 1f - Mathf.Pow(1f - phaseT, 2.4f);
                float scale = Mathf.Lerp(0.55f, 1.85f + i * 0.25f, easeOut);
                float alpha = (1f - phaseT) * (i == 0 ? 0.90f : 0.72f);

                ring.enabled = true;
                ring.transform.position = _originWorldPos;
                ring.transform.localScale = new Vector3(scale, scale, 1f);
                ring.color = new Color(0.99f, 0.88f, 0.56f, Mathf.Clamp01(alpha));
            }

            for (int i = 0; i < MoteCount; i++)
            {
                SpriteRenderer mote = _moteRenderers[i];
                if (mote == null)
                {
                    continue;
                }

                float spreadX = (i - 1.5f) * 0.28f;
                float swayX = Mathf.Sin(t * 7.5f + i * 1.4f) * 0.09f;
                float dropY = -Mathf.Lerp(0.0625f, 0.5625f + (i % 2) * 0.125f, t);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX + swayX,
                    _originWorldPos.y + dropY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI) * 0.85f;
                mote.enabled = true;
                mote.transform.position = QuantizeToPixelGrid(rawPos);
                mote.transform.localScale = Vector3.one;
                mote.color = new Color(1f, 0.93f, 0.68f, Mathf.Clamp01(0.18f + alpha));
            }
        }

        private static void EnsureSprites()
        {
            if (s_chimeRingSprite == null)
            {
                s_chimeRingSprite = BuildChimeRingSprite();
            }

            if (s_dustMoteSprite == null)
            {
                s_dustMoteSprite = BuildDustMoteSprite();
            }
        }

        private static Sprite BuildChimeRingSprite()
        {
            Texture2D tex = new Texture2D(ChimeRingTextureSize, ChimeRingTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveClocktowerChimeRingTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 warmBrass = new Color32(246, 206, 114, 220);
            Color32 brightGold = new Color32(255, 242, 192, 255);

            Color32[] pixels = new Color32[ChimeRingTextureSize * ChimeRingTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (ChimeRingTextureSize - 1) * 0.5f;
            for (int y = 0; y < ChimeRingTextureSize; y++)
            {
                for (int x = 0; x < ChimeRingTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist >= 8.2f && dist <= 9.8f)
                    {
                        bool accent = Mathf.Abs(dx) <= 1.2f || Mathf.Abs(dy) <= 1.2f;
                        pixels[y * ChimeRingTextureSize + x] = accent ? brightGold : warmBrass;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, ChimeRingTextureSize, ChimeRingTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildDustMoteSprite()
        {
            Texture2D tex = new Texture2D(MoteTextureSize, MoteTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveClocktowerBellMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 softGold = new Color32(244, 212, 132, 195);
            Color32 core = new Color32(255, 248, 216, 255);

            Color32[] pixels = new Color32[MoteTextureSize * MoteTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = MoteTextureSize / 2;
            pixels[c * MoteTextureSize + c] = core;
            pixels[(c - 1) * MoteTextureSize + c] = softGold;
            pixels[(c + 1) * MoteTextureSize + c] = softGold;
            pixels[c * MoteTextureSize + (c - 1)] = softGold;
            pixels[c * MoteTextureSize + (c + 1)] = softGold;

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
