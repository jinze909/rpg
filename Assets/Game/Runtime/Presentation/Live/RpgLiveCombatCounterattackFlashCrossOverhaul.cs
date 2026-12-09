using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen pixel-art Combat Counterattack / Riposte golden cross-flash &amp;
    /// 4 outward steel-gold duel sparks rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until TriggerCounterattackFlash is called.
    /// </summary>
    public sealed class RpgLiveCombatCounterattackFlashCrossOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 0.65f;
        private const float PopDuration = 0.14f;
        private const float FadeOutDuration = 0.27f;
        private const int SparkCount = 4;
        private const int CrossSortingOrder = 1370;
        private const int SparkSortingOrder = 1371;

        private static RpgLiveCombatCounterattackFlashCrossOverhaul s_instance;
        private static Sprite s_crossSprite;
        private static Texture2D s_crossTexture;
        private static Sprite s_sparkSprite;
        private static Texture2D s_sparkTexture;

        private SpriteRenderer _crossRenderer;
        private readonly SpriteRenderer[] _sparkRenderers = new SpriteRenderer[SparkCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isFlashing;

        public static RpgLiveCombatCounterattackFlashCrossOverhaul Instance => s_instance;
        public bool IsFlashing => _isFlashing;
        public SpriteRenderer CrossRenderer => _crossRenderer;
        public int SparkRendererCount => _sparkRenderers.Length;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureRuntimeInstance();
        }

        public static RpgLiveCombatCounterattackFlashCrossOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatCounterattackFlashCrossOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatCounterattackFlashCrossOverhaul>();
            return s_instance;
        }

        public static bool TriggerCounterattackFlashGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerCounterattackFlash(worldPos, duration);
            return true;
        }

        public static void ClearCounterattackFlashGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearCounterattackFlash();
            }
        }

        public void TriggerCounterattackFlash(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.35f, duration);
            _elapsed = 0f;
            _isFlashing = true;

            _crossRenderer.sprite = GetOrCreateCrossSprite();
            _crossRenderer.enabled = true;

            var sparkSprite = GetOrCreateSparkSprite();
            for (int i = 0; i < SparkCount; i++)
            {
                _sparkRenderers[i].sprite = sparkSprite;
                _sparkRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearCounterattackFlash()
        {
            _isFlashing = false;
            _elapsed = 0f;
            if (_crossRenderer != null)
            {
                _crossRenderer.enabled = false;
            }

            for (int i = 0; i < SparkCount; i++)
            {
                if (_sparkRenderers[i] != null)
                {
                    _sparkRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isFlashing || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearCounterattackFlash();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetSparkRenderer(int index)
        {
            if (index < 0 || index >= _sparkRenderers.Length)
            {
                return null;
            }

            return _sparkRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearCounterattackFlash();
        }

        private void Update()
        {
            if (_isFlashing)
            {
                // ORK may pause Time.timeScale while a battle action is chosen;
                // this short feedback must still finish on the real clock.
                StepSimulation(Time.unscaledDeltaTime);
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void EnsureRenderers()
        {
            if (_crossRenderer == null)
            {
                var crossGo = new GameObject("CounterattackFlashCross");
                crossGo.transform.SetParent(transform, false);
                _crossRenderer = crossGo.AddComponent<SpriteRenderer>();
                _crossRenderer.sortingOrder = CrossSortingOrder;
                _crossRenderer.enabled = false;
            }

            for (int i = 0; i < SparkCount; i++)
            {
                if (_sparkRenderers[i] == null)
                {
                    var sparkGo = new GameObject($"CounterattackRiposteSpark_{i}");
                    sparkGo.transform.SetParent(transform, false);
                    var sr = sparkGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = SparkSortingOrder;
                    sr.enabled = false;
                    _sparkRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
            float u = Mathf.Clamp01(t / _duration);
            float baseAlpha = 1f;
            float remaining = _duration - t;
            if (remaining < FadeOutDuration)
            {
                baseAlpha = Mathf.Clamp01(remaining / FadeOutDuration);
            }

            Vector3 center = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x,
                _anchorWorldPos.y + (6f / PixelsPerUnit),
                _anchorWorldPos.z));

            float popU = Mathf.Clamp01(t / PopDuration);
            float scale = t < PopDuration ? Mathf.Lerp(0.45f, 1.25f, popU) : Mathf.Lerp(1.25f, 0.95f, u);
            _crossRenderer.transform.position = center;
            _crossRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            _crossRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            for (int i = 0; i < SparkCount; i++)
            {
                float angle = (i * Mathf.PI * 0.5f) + (Mathf.PI * 0.25f);
                float radius = Mathf.Lerp(3f, 14f, u) / PixelsPerUnit;
                Vector3 sparkPos = QuantizeToPixel(new Vector3(
                    center.x + Mathf.Cos(angle) * radius,
                    center.y + Mathf.Sin(angle) * radius,
                    center.z));

                _sparkRenderers[i].transform.position = sparkPos;
                _sparkRenderers[i].color = new Color(1f, 1f, 1f, (1f - u * 0.85f) * baseAlpha);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateCrossSprite()
        {
            if (s_crossSprite != null && s_crossTexture != null)
            {
                return s_crossSprite;
            }

            const int size = 17;
            s_crossTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCounterattackCrossTex"
            };

            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(236, 178, 56, 235);
            var ivory = new Color32(255, 242, 186, 250);
            var core = new Color32(255, 255, 246, 255);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            for (int i = 0; i < size; i++)
            {
                int j = size - 1 - i;
                int distFromCenter = Mathf.Abs(i - 8);
                Color32 c = distFromCenter <= 2 ? core : (distFromCenter <= 5 ? ivory : gold);

                pixels[i * size + i] = c;
                pixels[i * size + j] = c;

                if (distFromCenter <= 4)
                {
                    if (i + 1 < size) pixels[(i + 1) * size + i] = gold;
                    if (i - 1 >= 0) pixels[(i - 1) * size + i] = gold;
                    if (j + 1 < size) pixels[i * size + (j + 1)] = gold;
                    if (j - 1 >= 0) pixels[i * size + (j - 1)] = gold;
                }
            }

            s_crossTexture.SetPixels32(pixels);
            s_crossTexture.Apply(false, false);

            s_crossSprite = Sprite.Create(s_crossTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_crossSprite.name = "RpgLiveCounterattackCrossSprite";
            return s_crossSprite;
        }

        public static Sprite GetOrCreateSparkSprite()
        {
            if (s_sparkSprite != null && s_sparkTexture != null)
            {
                return s_sparkSprite;
            }

            const int size = 5;
            s_sparkTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCounterattackSparkTex"
            };

            string[] mask =
            {
                "..G..",
                "..S..",
                "GSWSG",
                "..S..",
                "..G.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(236, 178, 56, 240);
            var steel = new Color32(214, 232, 246, 245);
            var white = new Color32(255, 255, 246, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        'G' => gold,
                        'S' => steel,
                        'W' => white,
                        _ => clear
                    };
                }
            }

            s_sparkTexture.SetPixels32(pixels);
            s_sparkTexture.Apply(false, false);

            s_sparkSprite = Sprite.Create(s_sparkTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_sparkSprite.name = "RpgLiveCounterattackSparkSprite";
            return s_sparkSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_crossSprite);
            DestroyUnityObject(s_crossTexture);
            DestroyUnityObject(s_sparkSprite);
            DestroyUnityObject(s_sparkTexture);

            s_crossSprite = null;
            s_crossTexture = null;
            s_sparkSprite = null;
            s_sparkTexture = null;
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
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
        }
    }
}
