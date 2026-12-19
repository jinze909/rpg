using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 93 live on-screen save shrine / memory lantern checkpoint golden crest and rising starlight motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until triggered, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveSaveBellShrineChimeAuraOverhaul : MonoBehaviour
    {
        public const int MoteCount = 4;
        public const float PixelsPerUnit = 16f;
        public const float DefaultDurationSeconds = 0.95f;

        private const int CrestTextureSize = 20;
        private const int MoteTextureSize = 5;
        private const int SortingOrderBase = 680;

        private static RpgLiveSaveBellShrineChimeAuraOverhaul s_instance;
        private static Sprite s_saveCrestSprite;
        private static Sprite s_memoryMoteSprite;

        private SpriteRenderer _crestRenderer;
        private SpriteRenderer[] _moteRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private float _durationSeconds = DefaultDurationSeconds;
        private bool _isActive;

        public static RpgLiveSaveBellShrineChimeAuraOverhaul Instance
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
        public bool IsSaveAuraActive => _isActive;
        public int MoteRendererCount => MoteCount;
        public SpriteRenderer CrestRenderer => _crestRenderer;
        public SpriteRenderer[] MoteRenderers => _moteRenderers;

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

            GameObject host = new GameObject(nameof(RpgLiveSaveBellShrineChimeAuraOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveSaveBellShrineChimeAuraOverhaul>();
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

            StepSaveShrineAura(Time.deltaTime);
        }

        public void TriggerSaveShrineAura(Vector3 worldPos, float durationSeconds = DefaultDurationSeconds)
        {
            EnsureRenderers();

            _originWorldPos = QuantizeToPixelGrid(worldPos);
            _durationSeconds = Mathf.Max(0.20f, durationSeconds);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState(0f);
        }

        public void StepSaveShrineAura(float deltaTime)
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

            if (_crestRenderer != null)
            {
                _crestRenderer.enabled = false;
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
            DestroySpriteAndTexture(ref s_saveCrestSprite);
            DestroySpriteAndTexture(ref s_memoryMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_crestRenderer == null)
            {
                GameObject crestGo = new GameObject("SaveShrineMemoryCrest");
                crestGo.transform.SetParent(transform, false);
                _crestRenderer = crestGo.AddComponent<SpriteRenderer>();
                _crestRenderer.sprite = s_saveCrestSprite;
                _crestRenderer.sortingOrder = SortingOrderBase;
                _crestRenderer.enabled = false;
            }

            if (_moteRenderers == null || _moteRenderers.Length != MoteCount)
            {
                _moteRenderers = new SpriteRenderer[MoteCount];
                for (int i = 0; i < MoteCount; i++)
                {
                    GameObject moteGo = new GameObject($"SaveShrineMemoryMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_memoryMoteSprite;
                    sr.sortingOrder = SortingOrderBase + 1 + i;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState(float t)
        {
            float easeOut = 1f - Mathf.Pow(1f - t, 2.3f);
            float crestAlpha = Mathf.Sin(t * Mathf.PI);
            float crestScale = Mathf.Lerp(0.70f, 1.38f, easeOut);

            _crestRenderer.enabled = true;
            _crestRenderer.transform.position = _originWorldPos;
            _crestRenderer.transform.localScale = new Vector3(crestScale, crestScale, 1f);
            _crestRenderer.color = new Color(1.00f, 0.90f, 0.56f, Mathf.Clamp01(0.22f + crestAlpha * 0.74f));

            for (int i = 0; i < MoteCount; i++)
            {
                SpriteRenderer sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float angle = t * 4.5f + i * (Mathf.PI * 0.5f);
                float radius = Mathf.Lerp(0.1875f, 0.4375f, easeOut);
                float riseY = Mathf.Lerp(0.0625f, 0.9375f + (i % 2) * 0.125f, easeOut);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + Mathf.Cos(angle) * radius,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(t * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.95f, 0.72f, Mathf.Clamp01(0.20f + alpha * 0.80f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_saveCrestSprite == null)
            {
                s_saveCrestSprite = BuildSaveCrestSprite();
            }

            if (s_memoryMoteSprite == null)
            {
                s_memoryMoteSprite = BuildMemoryMoteSprite();
            }
        }

        private static Sprite BuildSaveCrestSprite()
        {
            Texture2D tex = new Texture2D(CrestTextureSize, CrestTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSaveShrineCrestTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(246, 206, 98, 220);
            Color32 bright = new Color32(255, 248, 210, 255);

            Color32[] pixels = new Color32[CrestTextureSize * CrestTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            float center = (CrestTextureSize - 1) * 0.5f;
            for (int y = 0; y < CrestTextureSize; y++)
            {
                for (int x = 0; x < CrestTextureSize; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float diamond = dx + dy;

                    if (diamond >= 6.8f && diamond <= 8.6f)
                    {
                        bool tip = dx <= 1.1f || dy <= 1.1f;
                        pixels[y * CrestTextureSize + x] = tip ? bright : gold;
                    }
                    else if (dx <= 1.0f && dy <= 4.5f || dy <= 1.0f && dx <= 4.5f)
                    {
                        pixels[y * CrestTextureSize + x] = bright;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, CrestTextureSize, CrestTextureSize),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildMemoryMoteSprite()
        {
            Texture2D tex = new Texture2D(MoteTextureSize, MoteTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSaveShrineMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(252, 220, 124, 210);
            Color32 core = new Color32(255, 252, 232, 255);

            Color32[] pixels = new Color32[MoteTextureSize * MoteTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            int c = MoteTextureSize / 2;
            pixels[c * MoteTextureSize + c] = core;
            pixels[(c - 1) * MoteTextureSize + c] = gold;
            pixels[(c + 1) * MoteTextureSize + c] = gold;
            pixels[c * MoteTextureSize + (c - 1)] = gold;
            pixels[c * MoteTextureSize + (c + 1)] = gold;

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
