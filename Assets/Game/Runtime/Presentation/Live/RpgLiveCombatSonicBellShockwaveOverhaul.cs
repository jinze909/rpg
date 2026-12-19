using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 114 live on-screen EchoWell combat resonant bell shockwave rings and 4 golden harmonic notes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveCombatSonicBellShockwaveOverhaul : MonoBehaviour
    {
        public const int RingCount = 2;
        public const int NoteCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.72f;

        private const int RingTextureSize = 22;
        private const int NoteTextureWidth = 6;
        private const int NoteTextureHeight = 8;
        private const int SortingOrderBase = 844;

        private static RpgLiveCombatSonicBellShockwaveOverhaul s_instance;
        private static Sprite s_shockwaveRingSprite;
        private static Sprite s_harmonicNoteSprite;

        private SpriteRenderer[] _ringRenderers;
        private SpriteRenderer[] _noteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveCombatSonicBellShockwaveOverhaul Instance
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
        public bool IsShockwaveActive => _isActive;
        public int RingRendererCount => RingCount;
        public int NoteRendererCount => NoteCount;
        public SpriteRenderer[] RingRenderers => _ringRenderers;
        public SpriteRenderer[] NoteRenderers => _noteRenderers;

        public int ActiveRingCount
        {
            get
            {
                if (!_isActive || _ringRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _ringRenderers.Length; i++)
                {
                    if (_ringRenderers[i] != null && _ringRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int ActiveNoteCount
        {
            get
            {
                if (!_isActive || _noteRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _noteRenderers.Length; i++)
                {
                    if (_noteRenderers[i] != null && _noteRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveCombatSonicBellShockwaveOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatSonicBellShockwaveOverhaul>();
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

            // ORK may pause Time.timeScale while a battle action is chosen;
            // this short feedback must still finish on the real clock.
            StepSonicShockwave(Time.unscaledDeltaTime);
        }

        public void TriggerSonicShockwave(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.15f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepSonicShockwave(float deltaTime)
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

            if (_ringRenderers != null)
            {
                for (int i = 0; i < _ringRenderers.Length; i++)
                {
                    if (_ringRenderers[i] != null)
                    {
                        _ringRenderers[i].enabled = false;
                    }
                }
            }

            if (_noteRenderers != null)
            {
                for (int i = 0; i < _noteRenderers.Length; i++)
                {
                    if (_noteRenderers[i] != null)
                    {
                        _noteRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_shockwaveRingSprite);
            DestroySpriteAndTexture(ref s_harmonicNoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_ringRenderers == null || _ringRenderers.Length != RingCount)
            {
                _ringRenderers = new SpriteRenderer[RingCount];
                for (int i = 0; i < RingCount; i++)
                {
                    GameObject ringGo = new GameObject($"CombatSonicBellRing_{i}");
                    ringGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = ringGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_shockwaveRingSprite;
                    sr.sortingOrder = SortingOrderBase + i;
                    sr.enabled = false;
                    _ringRenderers[i] = sr;
                }
            }

            if (_noteRenderers == null || _noteRenderers.Length != NoteCount)
            {
                _noteRenderers = new SpriteRenderer[NoteCount];
                for (int i = 0; i < NoteCount; i++)
                {
                    GameObject noteGo = new GameObject($"CombatSonicHarmonicNote_{i}");
                    noteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = noteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_harmonicNoteSprite;
                    sr.sortingOrder = SortingOrderBase + RingCount + i;
                    sr.enabled = false;
                    _noteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            for (int i = 0; i < RingCount; i++)
            {
                SpriteRenderer sr = _ringRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - i * 0.15f) / (1f - i * 0.15f));
                float easeOut = 1f - Mathf.Pow(1f - localT, 2.5f);
                float scale = Mathf.Lerp(0.60f, 1.80f + i * 0.25f, easeOut);
                float alpha = (1f - localT) * (i == 0 ? 0.92f : 0.76f);

                sr.enabled = true;
                sr.transform.position = _originWorldPos;
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.color = new Color(1.00f, 0.90f, 0.56f, Mathf.Clamp01(alpha));
            }

            float noteEase = 1f - Mathf.Pow(1f - t, 2.2f);
            for (int i = 0; i < NoteCount; i++)
            {
                SpriteRenderer sr = _noteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float spreadX = (i - 1.5f) * 0.3125f + Mathf.Sin(t * 7.5f + i * 1.4f) * 0.0625f;
                float riseY = Mathf.Lerp(0.125f, 0.9375f + (i % 2) * 0.125f, noteEase);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + spreadX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.94f, 0.66f, Mathf.Clamp01(0.18f + alpha * 0.82f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_shockwaveRingSprite == null)
            {
                s_shockwaveRingSprite = BuildShockwaveRingSprite();
            }

            if (s_harmonicNoteSprite == null)
            {
                s_harmonicNoteSprite = BuildHarmonicNoteSprite();
            }
        }

        private static Sprite BuildShockwaveRingSprite()
        {
            Texture2D tex = new Texture2D(RingTextureSize, RingTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatSonicRingTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 brass = new Color32(244, 202, 108, 220);
            Color32 ivory = new Color32(255, 248, 214, 255);

            Color32[] pixels = new Color32[RingTextureSize * RingTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (RingTextureSize - 1) * 0.5f;
            for (int y = 0; y < RingTextureSize; y++)
            {
                for (int x = 0; x < RingTextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 8.0f && dist <= 9.6f)
                    {
                        pixels[y * RingTextureSize + x] = (dist >= 8.5f && dist <= 9.1f) ? ivory : brass;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, RingTextureSize, RingTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildHarmonicNoteSprite()
        {
            Texture2D tex = new Texture2D(NoteTextureWidth, NoteTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatSonicNoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(252, 224, 118, 255);
            Color32 ivory = new Color32(255, 252, 232, 255);

            Color32[] pixels = new Color32[NoteTextureWidth * NoteTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Simple pixel-art eighth note
            pixels[1 * NoteTextureWidth + 1] = gold;
            pixels[1 * NoteTextureWidth + 2] = ivory;
            pixels[2 * NoteTextureWidth + 1] = ivory;
            pixels[2 * NoteTextureWidth + 2] = gold;
            for (int y = 2; y <= 6; y++)
            {
                pixels[y * NoteTextureWidth + 3] = ivory;
            }
            pixels[6 * NoteTextureWidth + 4] = gold;
            pixels[5 * NoteTextureWidth + 4] = gold;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, NoteTextureWidth, NoteTextureHeight),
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
