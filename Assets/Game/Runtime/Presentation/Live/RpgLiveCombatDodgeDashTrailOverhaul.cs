using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live URP 2D pixel-art combat dodge/evade afterimage dash trail:
    /// renders 3 pooled 11x9 translucent cerulean-ivory motion-echo dash silhouettes
    /// staggered along the evade vector on the 1/16 world-unit pixel grid.
    /// Dormant until triggered via TriggerDodgeTrail(worldOrigin, dashDirectionX).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatDodgeDashTrailOverhaul : MonoBehaviour
    {
        public const int EchoCount = 3;
        public const float DefaultEffectDuration = 0.45f;
        private const float PixelsPerUnit = 16f;
        private const float PixelStep = 1f / PixelsPerUnit;
        private const int BaseEchoSortingOrder = 46;

        private static readonly float[] EchoStepOffsetX = { 0.125f, 0.375f, 0.625f };
        private static readonly float[] EchoAlphaWeight = { 0.85f, 0.62f, 0.42f };

        private static RpgLiveCombatDodgeDashTrailOverhaul s_instance;
        private static Texture2D s_echoTexture;
        private static Sprite s_echoSprite;

        private SpriteRenderer[] _echoRenderers;
        private bool _isEffectActive;
        private Vector3 _originWorld;
        private float _dashDirectionX = -1f;
        private float _elapsedTime;
        private float _effectDuration = DefaultEffectDuration;

        public static RpgLiveCombatDodgeDashTrailOverhaul Instance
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
        public int EchoRendererCount => EchoCount;
        public float ElapsedTime => _elapsedTime;
        public float EffectDuration => _effectDuration;
        public float DashDirectionX => _dashDirectionX;

        public SpriteRenderer GetEchoRenderer(int index)
        {
            if (_echoRenderers == null || index < 0 || index >= _echoRenderers.Length)
            {
                return null;
            }

            return _echoRenderers[index];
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

            var host = new GameObject("RpgLiveCombatDodgeDashTrailOverhaul");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();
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

        public void TriggerDodgeTrail(
            Vector3 worldOrigin,
            float dashDirectionX = -1f,
            float duration = DefaultEffectDuration)
        {
            EnsureRenderers();
            _originWorld = worldOrigin;
            _dashDirectionX = dashDirectionX < 0f ? -1f : 1f;
            _effectDuration = Mathf.Max(0.18f, duration);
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

            if (_echoRenderers != null)
            {
                for (int i = 0; i < _echoRenderers.Length; i++)
                {
                    if (_echoRenderers[i] != null)
                    {
                        _echoRenderers[i].enabled = false;
                    }
                }
            }
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref s_echoSprite);
            DestroyUnityObject(ref s_echoTexture);
        }

        private void EnsureRenderers()
        {
            EnsureSprites();

            if (_echoRenderers == null || _echoRenderers.Length != EchoCount)
            {
                _echoRenderers = new SpriteRenderer[EchoCount];
                for (int i = 0; i < EchoCount; i++)
                {
                    var obj = new GameObject("CombatDodgeEcho_" + i);
                    obj.transform.SetParent(transform, false);
                    var sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = s_echoSprite;
                    sr.sortingOrder = BaseEchoSortingOrder + (EchoCount - i);
                    sr.enabled = false;
                    _echoRenderers[i] = sr;
                }
            }
        }

        private void ApplyFrameState(float normalizedTime)
        {
            if (_echoRenderers == null)
            {
                return;
            }

            float fadeOut = 1f - normalizedTime;
            for (int i = 0; i < _echoRenderers.Length; i++)
            {
                SpriteRenderer sr = _echoRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float drift = (EchoStepOffsetX[i] + normalizedTime * 0.1875f) * -_dashDirectionX;
                float alpha = EchoAlphaWeight[i] * fadeOut;

                sr.transform.position = Quantize(new Vector3(
                    _originWorld.x + drift,
                    _originWorld.y,
                    _originWorld.z));
                sr.flipX = _dashDirectionX < 0f;
                sr.color = new Color(0.68f, 0.92f, 1.0f, Mathf.Clamp01(alpha));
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
            if (s_echoSprite == null || s_echoTexture == null)
            {
                s_echoTexture = BuildEchoTexture();
                s_echoSprite = Sprite.Create(
                    s_echoTexture,
                    new Rect(0, 0, s_echoTexture.width, s_echoTexture.height),
                    new Vector2(0.5f, 0.5f),
                    PixelsPerUnit);
            }
        }

        private static Texture2D BuildEchoTexture()
        {
            const int width = 11;
            const int height = 9;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCombatDodgeEchoTex"
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 trail = new Color32(142, 218, 252, 145);
            Color32 edge = new Color32(236, 250, 255, 240);

            Color32[] rowsTopToBottom =
            {
                clear, clear, clear, clear, trail, edge,  clear, clear, clear, clear, clear,
                clear, clear, clear, trail, trail, edge,  edge,  clear, clear, clear, clear,
                clear, clear, trail, trail, trail, trail, edge,  edge,  clear, clear, clear,
                clear, trail, trail, trail, trail, trail, trail, edge,  edge,  clear, clear,
                trail, trail, trail, trail, trail, trail, trail, trail, edge,  edge,  clear,
                clear, trail, trail, trail, trail, trail, trail, edge,  edge,  clear, clear,
                clear, clear, trail, trail, trail, trail, edge,  edge,  clear, clear, clear,
                clear, clear, clear, trail, trail, edge,  edge,  clear, clear, clear, clear,
                clear, clear, clear, clear, trail, edge,  clear, clear, clear, clear, clear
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
