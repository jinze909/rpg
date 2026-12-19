using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 101 live on-screen sunlit coastal meadow pair of pixel-art butterflies and 3 drifting pollen motes.
    /// Pure modern Unity 6 URP 2D SpriteRenderer VFX with 1/16 pixel quantization,
    /// dormant until activated, zero scene-wide Renderer scans, and zero IMGUI.
    /// </summary>
    public sealed class RpgLiveMeadowButterflyFlutterPairOverhaul : MonoBehaviour
    {
        public const int ButterflyCount = 2;
        public const int PollenCount = 3;
        public const float PixelsPerUnit = 16f;

        private const int ButterflyTextureWidth = 9;
        private const int ButterflyTextureHeight = 7;
        private const int PollenTextureSize = 3;
        private const int SortingOrderBase = 740;

        private static RpgLiveMeadowButterflyFlutterPairOverhaul s_instance;
        private static Sprite s_butterflySprite;
        private static Sprite s_pollenMoteSprite;

        private SpriteRenderer[] _butterflyRenderers;
        private SpriteRenderer[] _pollenRenderers;
        private Vector3 _originWorldPos;
        private float _elapsedSeconds;
        private bool _isActive;

        public static RpgLiveMeadowButterflyFlutterPairOverhaul Instance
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
        public bool IsMeadowButterfliesActive => _isActive;
        public int ButterflyRendererCount => ButterflyCount;
        public int PollenRendererCount => PollenCount;
        public SpriteRenderer[] ButterflyRenderers => _butterflyRenderers;
        public SpriteRenderer[] PollenRenderers => _pollenRenderers;

        public int ActiveButterflyCount
        {
            get
            {
                if (!_isActive || _butterflyRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _butterflyRenderers.Length; i++)
                {
                    if (_butterflyRenderers[i] != null && _butterflyRenderers[i].enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int ActivePollenCount
        {
            get
            {
                if (!_isActive || _pollenRenderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _pollenRenderers.Length; i++)
                {
                    if (_pollenRenderers[i] != null && _pollenRenderers[i].enabled)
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

            GameObject host = new GameObject(nameof(RpgLiveMeadowButterflyFlutterPairOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveMeadowButterflyFlutterPairOverhaul>();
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

            StepMeadowButterflies(Time.deltaTime);
        }

        public void SetMeadowButterfliesActive(bool active, Vector3 meadowWorldPos)
        {
            if (!active)
            {
                SetDormant();
                return;
            }

            EnsureRenderers();
            _originWorldPos = QuantizeToPixelGrid(meadowWorldPos);
            _elapsedSeconds = 0f;
            _isActive = true;

            ApplyVisualState();
        }

        public void StepMeadowButterflies(float deltaTime)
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

            if (_butterflyRenderers != null)
            {
                for (int i = 0; i < _butterflyRenderers.Length; i++)
                {
                    if (_butterflyRenderers[i] != null)
                    {
                        _butterflyRenderers[i].enabled = false;
                    }
                }
            }

            if (_pollenRenderers != null)
            {
                for (int i = 0; i < _pollenRenderers.Length; i++)
                {
                    if (_pollenRenderers[i] != null)
                    {
                        _pollenRenderers[i].enabled = false;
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
            DestroySpriteAndTexture(ref s_butterflySprite);
            DestroySpriteAndTexture(ref s_pollenMoteSprite);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_butterflyRenderers == null || _butterflyRenderers.Length != ButterflyCount)
            {
                _butterflyRenderers = new SpriteRenderer[ButterflyCount];
                for (int i = 0; i < ButterflyCount; i++)
                {
                    GameObject butterflyGo = new GameObject($"MeadowButterfly_{i}");
                    butterflyGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = butterflyGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_butterflySprite;
                    sr.sortingOrder = SortingOrderBase + i;
                    sr.enabled = false;
                    _butterflyRenderers[i] = sr;
                }
            }

            if (_pollenRenderers == null || _pollenRenderers.Length != PollenCount)
            {
                _pollenRenderers = new SpriteRenderer[PollenCount];
                for (int i = 0; i < PollenCount; i++)
                {
                    GameObject pollenGo = new GameObject($"MeadowPollenMote_{i}");
                    pollenGo.transform.SetParent(transform, false);
                    SpriteRenderer sr = pollenGo.AddComponent<SpriteRenderer>();
                    sr.sprite = s_pollenMoteSprite;
                    sr.sortingOrder = SortingOrderBase + ButterflyCount + i;
                    sr.enabled = false;
                    _pollenRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualState()
        {
            for (int i = 0; i < ButterflyCount; i++)
            {
                SpriteRenderer sr = _butterflyRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float phase = _elapsedSeconds * (1.85f + i * 0.25f) + i * 2.1f;
                float offsetX = Mathf.Sin(phase) * 0.625f + (i == 0 ? -0.25f : 0.25f);
                float offsetY = Mathf.Sin(phase * 2f) * 0.25f + 0.3125f;
                float wingFlapX = Mathf.Lerp(0.45f, 1.05f, 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 14f + i * 1.4f));

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + offsetX,
                    _originWorldPos.y + offsetY,
                    _originWorldPos.z);

                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = new Vector3(wingFlapX, 1f, 1f);
                sr.color = (i == 0)
                    ? new Color(1.00f, 0.84f, 0.38f, 0.96f)
                    : new Color(0.62f, 0.88f, 1.00f, 0.96f);
            }

            for (int i = 0; i < PollenCount; i++)
            {
                SpriteRenderer sr = _pollenRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float cycle = Mathf.Repeat(_elapsedSeconds * (0.55f + i * 0.10f) + i * 0.33f, 1f);
                float driftX = (i - 1) * 0.4375f + Mathf.Sin(cycle * Mathf.PI * 2f + i) * 0.125f;
                float riseY = Mathf.Lerp(0.0625f, 0.6875f, cycle);

                Vector3 rawPos = new Vector3(
                    _originWorldPos.x + driftX,
                    _originWorldPos.y + riseY,
                    _originWorldPos.z);

                float alpha = Mathf.Sin(cycle * Mathf.PI);
                sr.enabled = true;
                sr.transform.position = QuantizeToPixelGrid(rawPos);
                sr.transform.localScale = Vector3.one;
                sr.color = new Color(1.00f, 0.95f, 0.66f, Mathf.Clamp01(0.18f + alpha * 0.72f));
            }
        }

        private static void EnsureSprites()
        {
            if (s_butterflySprite == null)
            {
                s_butterflySprite = BuildButterflySprite();
            }

            if (s_pollenMoteSprite == null)
            {
                s_pollenMoteSprite = BuildPollenMoteSprite();
            }
        }

        private static Sprite BuildButterflySprite()
        {
            Texture2D tex = new Texture2D(ButterflyTextureWidth, ButterflyTextureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMeadowButterflyTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 body = new Color32(54, 42, 38, 255);
            Color32 wingOuter = new Color32(236, 236, 244, 240);
            Color32 wingBright = new Color32(255, 255, 255, 255);

            Color32[] pixels = new Color32[ButterflyTextureWidth * ButterflyTextureHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Center body
            for (int y = 1; y <= 5; y++)
            {
                pixels[y * ButterflyTextureWidth + 4] = body;
            }

            // Upper & lower wings (left & right symmetric)
            int[] leftX = { 1, 2, 3 };
            foreach (int lx in leftX)
            {
                int rx = ButterflyTextureWidth - 1 - lx;
                pixels[5 * ButterflyTextureWidth + lx] = wingOuter;
                pixels[5 * ButterflyTextureWidth + rx] = wingOuter;
                pixels[4 * ButterflyTextureWidth + lx] = wingBright;
                pixels[4 * ButterflyTextureWidth + rx] = wingBright;
                if (lx >= 2)
                {
                    pixels[2 * ButterflyTextureWidth + lx] = wingOuter;
                    pixels[2 * ButterflyTextureWidth + rx] = wingOuter;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, ButterflyTextureWidth, ButterflyTextureHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }

        private static Sprite BuildPollenMoteSprite()
        {
            Texture2D tex = new Texture2D(PollenTextureSize, PollenTextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMeadowPollenTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 pollen = new Color32(255, 246, 178, 255);

            Color32[] pixels = new Color32[PollenTextureSize * PollenTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * PollenTextureSize + 1] = pollen;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0, 0, PollenTextureSize, PollenTextureSize),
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
