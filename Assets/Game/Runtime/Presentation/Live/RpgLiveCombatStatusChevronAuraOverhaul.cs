using UnityEngine;

namespace Rpg.Runtime
{
    public enum CombatStatusDirection
    {
        BuffUp = 0,
        DebuffDown = 1
    }

    /// <summary>
    /// Live URP 2D pixel-art combat buff/debuff directional chevron aura:
    /// renders 3 pooled 7x5 crisp pixel chevrons rising in emerald-gold for buffs
    /// or descending in crimson-violet for debuffs on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerStatusChevrons(worldOrigin, direction).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatStatusChevronAuraOverhaul : MonoBehaviour
    {
        public const int ChevronCount = 3;
        public const float DefaultEffectDuration = 0.80f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int ChevronSortingOrder = 50;

        private static readonly float[] ChevronOffsetX = { -0.25f, 0.0f, 0.25f };
        private static readonly float[] ChevronDelay = { 0.00f, 0.08f, 0.16f };
        private static readonly float[] ChevronTravelY = { 0.5625f, 0.6875f, 0.5625f };

        private static RpgLiveCombatStatusChevronAuraOverhaul s_instance;
        private static Texture2D s_chevronTexture;
        private static Sprite s_chevronSprite;

        private SpriteRenderer[] _chevronRenderers;
        private bool _isEffectActive;
        private CombatStatusDirection _activeDirection = CombatStatusDirection.BuffUp;
        private Vector3 _originWorld;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatStatusChevronAuraOverhaul Instance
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

        public bool IsEffectActive => _isEffectActive;
        public CombatStatusDirection ActiveDirection => _activeDirection;
        public int ChevronRendererCount => ChevronCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;

        public SpriteRenderer GetChevronRenderer(int index)
        {
            if (_chevronRenderers == null || index < 0 || index >= _chevronRenderers.Length)
            {
                return null;
            }

            return _chevronRenderers[index];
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

            var host = new GameObject("RpgLiveCombatStatusChevronAuraOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatStatusChevronAuraOverhaul>();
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
            if (!_isEffectActive)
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

        public void TriggerStatusChevrons(
            Vector3 worldOrigin,
            CombatStatusDirection direction = CombatStatusDirection.BuffUp,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _activeDirection = direction;
            _effectDuration = Mathf.Max(0.25f, duration);
            _elapsedTime = 0f;
            _isEffectActive = true;
            ApplyFrameState(0f);
        }

        public void AdvanceEffect(float deltaTime)
        {
            if (!_isEffectActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _elapsedTime += deltaTime;
            if (_elapsedTime >= _effectDuration)
            {
                StopEffect();
                return;
            }

            float normalized = Mathf.Clamp01(_elapsedTime / _effectDuration);
            ApplyFrameState(normalized);
        }

        public void StopEffect()
        {
            _isEffectActive = false;
            _elapsedTime = 0f;

            if (_chevronRenderers != null)
            {
                for (int i = 0; i < _chevronRenderers.Length; i++)
                {
                    if (_chevronRenderers[i] != null)
                    {
                        _chevronRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_chevronSprite);
            DestroyUnityObject(ref s_chevronTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_chevronRenderers == null || _chevronRenderers.Length != ChevronCount)
            {
                _chevronRenderers = new SpriteRenderer[ChevronCount];
                for (int i = 0; i < ChevronCount; i++)
                {
                    var obj = new GameObject("CombatStatusChevron_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_chevronSprite;
                    sr.sortingOrder = ChevronSortingOrder;
                    sr.enabled = false;
                    _chevronRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_chevronRenderers == null)
            {
                return;
            }

            bool isDebuff = _activeDirection == CombatStatusDirection.DebuffDown;
            Color baseColor = isDebuff
                ? new Color(0.92f, 0.36f, 0.62f, 1f)
                : new Color(0.42f, 0.96f, 0.64f, 1f);

            for (int i = 0; i < _chevronRenderers.Length; i++)
            {
                SpriteRenderer sr = _chevronRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float delay = ChevronDelay[i];
                float localT = (normalizedTime - delay) / Mathf.Max(0.2f, 1f - delay);
                if (localT < 0f || localT >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }

                float ease = 1f - (1f - localT) * (1f - localT);
                float startY = isDebuff ? _originWorld.y + 0.625f : _originWorld.y + 0.0625f;
                float dirSign = isDebuff ? -1f : 1f;
                float y = startY + dirSign * ChevronTravelY[i] * ease;
                float alpha = localT < 0.18f
                    ? Mathf.Lerp(0.30f, 1.0f, localT / 0.18f)
                    : Mathf.Lerp(1.0f, 0.0f, (localT - 0.18f) / 0.82f);

                sr.transform.position = Quantize(new Vector3(
                    _originWorld.x + ChevronOffsetX[i],
                    y,
                    _originWorld.z));
                sr.flipY = isDebuff;
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
                sr.enabled = alpha > 0.02f;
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
            if (s_chevronSprite == null || s_chevronTexture == null)
            {
                s_chevronTexture = BuildChevronTexture();
                s_chevronSprite = Sprite.Create(
                    s_chevronTexture,
                    new Rect(0, 0, s_chevronTexture.width, s_chevronTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildChevronTexture()
        {
            const int width = 7;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatStatusChevronTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 rim = new Color32(210, 235, 225, 220);
            Color32 core = new Color32(255, 255, 255, 255);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, core,  clear, clear, clear,
                clear, clear, core,  core,  core,  clear, clear,
                clear, core,  core,  rim,   core,  core,  clear,
                rim,   core,  rim,   clear, rim,   core,  rim,
                rim,   rim,   clear, clear, clear, rim,   rim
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
