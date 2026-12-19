using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art coastal shrine incense smoke & blessing aura:
    /// renders 2 pooled 5x11 translucent lavender-ivory incense smoke ribbons and 3 pooled
    /// 3x3 warm golden blessing motes orbiting gently on the 1/16 world-unit pixel grid.
    /// Dormant until explicitly activated via SetShrineAuraActive(true, worldOrigin).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveShrineIncenseAuraOverhaul : MonoBehaviour
    {
        public const int IncenseRibbonCount = 2;
        public const int BlessingMoteCount = 3;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int IncenseSortingOrder = 42;
        private const int MoteSortingOrder = 45;
        private const float IncenseCycleSeconds = 3.0f;
        private const float OrbitPeriodSeconds = 4.2f;

        private static readonly float[] IncensePhaseOffset = { 0.0f, 0.5f };
        private static readonly float[] IncenseBaseX = { -0.0625f, 0.0625f };
        private static readonly float[] MoteAngleOffset = { 0.0f, 2.094395f, 4.18879f };

        private static RpgLiveShrineIncenseAuraOverhaul s_instance;
        private static Texture2D s_incenseTexture;
        private static Sprite s_incenseSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer[] _incenseRenderers;
        private SpriteRenderer[] _moteRenderers;
        private bool _isShrineAuraActive;
        private Vector3 _originWorld;
        private float _elapsedTime;

        public static RpgLiveShrineIncenseAuraOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return s_instance;
            }
        }

        public bool IsShrineAuraActive => _isShrineAuraActive;
        public int IncenseRibbonRendererCount => IncenseRibbonCount;
        public int BlessingMoteRendererCount => BlessingMoteCount;
        public float ElapsedTime => _elapsedTime;

        public SpriteRenderer GetIncenseRibbonRenderer(int index)
        {
            if (_incenseRenderers == null || index < 0 || index >= _incenseRenderers.Length)
            {
                return null;
            }

            return _incenseRenderers[index];
        }

        public SpriteRenderer GetBlessingMoteRenderer(int index)
        {
            if (_moteRenderers == null || index < 0 || index >= _moteRenderers.Length)
            {
                return null;
            }

            return _moteRenderers[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject("RpgLiveShrineIncenseAuraOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveShrineIncenseAuraOverhaul>();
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
        }

        private void LateUpdate()
        {
            if (!_isShrineAuraActive)
            {
                return;
            }

            AdvanceEffect(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        public void SetShrineAuraActive(bool active, Vector3 worldOrigin)
        {
            _originWorld = worldOrigin;
            _isShrineAuraActive = active;

            if (!active)
            {
                _elapsedTime = 0f;
                DisableAllRenderers();
                return;
            }

            EnsureRenderers();
            ApplyFrameState(_elapsedTime);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isShrineAuraActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            ApplyFrameState(_elapsedTime);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_incenseSprite);
            DestroyUnityObject(ref s_incenseTexture);
            DestroyUnityObject(ref s_moteSprite);
            DestroyUnityObject(ref s_moteTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_incenseRenderers == null || _incenseRenderers.Length != IncenseRibbonCount)
            {
                _incenseRenderers = new SpriteRenderer[IncenseRibbonCount];
                for (int i = 0; i < IncenseRibbonCount; i++)
                {
                    var obj = new GameObject("ShrineIncenseRibbon_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_incenseSprite;
                    sr.sortingOrder = IncenseSortingOrder;
                    sr.flipX = (i % 2) == 1;
                    sr.enabled = false;
                    _incenseRenderers[i] = sr;
                }
            }

            if (_moteRenderers == null || _moteRenderers.Length != BlessingMoteCount)
            {
                _moteRenderers = new SpriteRenderer[BlessingMoteCount];
                for (int i = 0; i < BlessingMoteCount; i++)
                {
                    var obj = new GameObject("ShrineBlessingMote_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_moteSprite;
                    sr.sortingOrder = MoteSortingOrder;
                    sr.enabled = false;
                    _moteRenderers[i] = sr;
                }
            }
        }

        private void DisableAllRenderers()
        {
            if (_incenseRenderers != null)
            {
                for (int i = 0; i < _incenseRenderers.Length; i++)
                {
                    if (_incenseRenderers[i] != null)
                    {
                        _incenseRenderers[i].enabled = false;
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

        private void ApplyFrameState(float elapsed)
        {
            if (_incenseRenderers != null)
            {
                for (int i = 0; i < _incenseRenderers.Length; i++)
                {
                    SpriteRenderer sr = _incenseRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float t = Mathf.Repeat(elapsed / IncenseCycleSeconds + IncensePhaseOffset[i], 1f);
                    float swayX = Mathf.Sin(t * Mathf.PI * 2.0f + i * 1.4f) * 0.09375f;
                    float y = _originWorld.y + 0.125f + 0.9375f * t;
                    float alpha = t < 0.2f
                        ? Mathf.Lerp(0.10f, 0.56f, t / 0.2f)
                        : Mathf.Lerp(0.56f, 0.0f, (t - 0.2f) / 0.8f);

                    sr.transform.position = Quantize(new Vector3(
                        _originWorld.x + IncenseBaseX[i] + swayX,
                        y,
                        _originWorld.z));
                    sr.color = new Color(0.92f, 0.90f, 0.98f, Mathf.Clamp01(alpha));
                    sr.enabled = alpha > 0.02f;
                }
            }

            if (_moteRenderers != null)
            {
                float baseAngle = (elapsed / OrbitPeriodSeconds) * Mathf.PI * 2f;
                for (int i = 0; i < _moteRenderers.Length; i++)
                {
                    SpriteRenderer sr = _moteRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    float angle = baseAngle + MoteAngleOffset[i];
                    float x = _originWorld.x + Mathf.Cos(angle) * 0.4375f;
                    float y = _originWorld.y + 0.4375f + Mathf.Sin(angle) * 0.1875f;
                    float shimmer = 0.55f + 0.40f * (0.5f + 0.5f * Mathf.Sin(elapsed * 2.8f + i * 1.9f));

                    sr.transform.position = Quantize(new Vector3(x, y, _originWorld.z));
                    sr.color = new Color(1.0f, 0.94f, 0.66f, Mathf.Clamp01(shimmer));
                    sr.enabled = true;
                }
            }
        }

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / PixelStep) * PixelStep,
                Mathf.Round(pos.y / PixelStep) * PixelStep,
                pos.z);
        }

        private static void EnsureSprites()
        {
            if (s_incenseSprite == null || s_incenseTexture == null)
            {
                s_incenseTexture = BuildIncenseTexture();
                s_incenseSprite = Sprite.Create(
                    s_incenseTexture,
                    new Rect(0, 0, s_incenseTexture.width, s_incenseTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }

            if (s_moteSprite == null || s_moteTexture == null)
            {
                s_moteTexture = BuildMoteTexture();
                s_moteSprite = Sprite.Create(
                    s_moteTexture,
                    new Rect(0, 0, s_moteTexture.width, s_moteTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildIncenseTexture()
        {
            const int width = 5;
            const int height = 11;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveShrineIncenseTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 mist = new Color32(228, 224, 246, 125);
            Color32 core = new Color32(246, 244, 255, 210);

            Color32[] rowsTopToBottom =
            {
                clear, clear, mist,  clear, clear,
                clear, mist,  core,  clear, clear,
                clear, core,  mist,  clear, clear,
                clear, mist,  core,  clear, clear,
                clear, clear, core,  mist,  clear,
                clear, clear, mist,  core,  clear,
                clear, clear, core,  mist,  clear,
                clear, mist,  core,  clear, clear,
                clear, core,  mist,  clear, clear,
                clear, mist,  core,  clear, clear,
                clear, clear, mist,  clear, clear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int srcRow = height - 1 - y;
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowsTopToBottom[srcRow * width + x];
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildMoteTexture()
        {
            const int size = 3;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveShrineBlessingMoteTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 226, 132, 180);
            Color32 core = new Color32(255, 255, 240, 255);

            Color32[] pixels =
            {
                clear, gold,  clear,
                gold,  core,  gold,
                clear, gold,  clear
            };

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }

            obj = null;
        }
    }
}
