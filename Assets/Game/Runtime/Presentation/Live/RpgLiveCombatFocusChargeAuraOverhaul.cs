using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen pixel-art combat/listening Focus Charge Aura:
    /// contracting cerulean-gold ground ring and 4 rising azure energy wisps
    /// rendered via pooled URP 2D SpriteRenderers with 1/16 world-unit pixel quantization.
    /// Dormant until TriggerFocusCharge is called.
    /// </summary>
    public sealed class RpgLiveCombatFocusChargeAuraOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.2f;
        private const float FadeOutDuration = 0.24f;
        private const int WispCount = 4;
        private const int RingSortingOrder = 1340;
        private const int WispSortingOrder = 1341;

        private static RpgLiveCombatFocusChargeAuraOverhaul s_instance;
        private static Sprite s_ringSprite;
        private static Texture2D s_ringTexture;
        private static Sprite s_wispSprite;
        private static Texture2D s_wispTexture;

        private SpriteRenderer _ringRenderer;
        private readonly SpriteRenderer[] _wispRenderers = new SpriteRenderer[WispCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isCharging;

        public static RpgLiveCombatFocusChargeAuraOverhaul Instance => s_instance;
        public bool IsCharging => _isCharging;
        public SpriteRenderer RingRenderer => _ringRenderer;
        public int WispRendererCount => _wispRenderers.Length;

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

        public static RpgLiveCombatFocusChargeAuraOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatFocusChargeAuraOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatFocusChargeAuraOverhaul>();
            return s_instance;
        }

        public static bool TriggerFocusChargeGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerFocusCharge(worldPos, duration);
            return true;
        }

        public static void ClearFocusChargeGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearFocusCharge();
            }
        }

        public void TriggerFocusCharge(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.45f, duration);
            _elapsed = 0f;
            _isCharging = true;

            _ringRenderer.sprite = GetOrCreateRingSprite();
            _ringRenderer.enabled = true;

            var wispSprite = GetOrCreateWispSprite();
            for (int i = 0; i < WispCount; i++)
            {
                _wispRenderers[i].sprite = wispSprite;
                _wispRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearFocusCharge()
        {
            _isCharging = false;
            _elapsed = 0f;
            if (_ringRenderer != null)
            {
                _ringRenderer.enabled = false;
            }

            for (int i = 0; i < WispCount; i++)
            {
                if (_wispRenderers[i] != null)
                {
                    _wispRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isCharging || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearFocusCharge();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetWispRenderer(int index)
        {
            if (index < 0 || index >= _wispRenderers.Length)
            {
                return null;
            }

            return _wispRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearFocusCharge();
        }

        private void Update()
        {
            if (_isCharging)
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
            if (_ringRenderer == null)
            {
                var ringGo = new GameObject("FocusChargeGroundRing");
                ringGo.transform.SetParent(transform, false);
                _ringRenderer = ringGo.AddComponent<SpriteRenderer>();
                _ringRenderer.sortingOrder = RingSortingOrder;
                _ringRenderer.enabled = false;
            }

            for (int i = 0; i < WispCount; i++)
            {
                if (_wispRenderers[i] == null)
                {
                    var wispGo = new GameObject($"FocusChargeWisp_{i}");
                    wispGo.transform.SetParent(transform, false);
                    var sr = wispGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = WispSortingOrder;
                    sr.enabled = false;
                    _wispRenderers[i] = sr;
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

            // Contracting ground focus ring (1.35x -> 0.85x)
            Vector3 ringCenter = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x,
                _anchorWorldPos.y - (2f / PixelsPerUnit),
                _anchorWorldPos.z));

            float ringScale = Mathf.Lerp(1.35f, 0.85f, u);
            _ringRenderer.transform.position = ringCenter;
            _ringRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            _ringRenderer.color = new Color(1f, 1f, 1f, baseAlpha * 0.9f);

            // 4 staggered rising azure-gold wisps around the character
            for (int i = 0; i < WispCount; i++)
            {
                float angle = (i * Mathf.PI * 0.5f) + t * 2.4f;
                float radiusX = Mathf.Lerp(9f, 5f, u) / PixelsPerUnit;
                float radiusY = Mathf.Lerp(4f, 2f, u) / PixelsPerUnit;
                float cycle = (u * 1.4f + i * 0.25f) % 1f;
                float riseY = cycle * (16f / PixelsPerUnit);
                float wispAlpha = Mathf.Sin(cycle * Mathf.PI) * baseAlpha;

                Vector3 wispPos = QuantizeToPixel(new Vector3(
                    _anchorWorldPos.x + Mathf.Cos(angle) * radiusX,
                    _anchorWorldPos.y + Mathf.Sin(angle) * radiusY + riseY,
                    _anchorWorldPos.z));

                _wispRenderers[i].transform.position = wispPos;
                _wispRenderers[i].color = new Color(1f, 1f, 1f, wispAlpha);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateRingSprite()
        {
            if (s_ringSprite != null && s_ringTexture != null)
            {
                return s_ringSprite;
            }

            const int w = 18;
            const int h = 10;
            const float cx = (w - 1) * 0.5f;
            const float cy = (h - 1) * 0.5f;

            s_ringTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveFocusChargeRingTex"
            };

            var clear = new Color32(0, 0, 0, 0);
            var cerulean = new Color32(82, 186, 236, 220);
            var gold = new Color32(248, 224, 134, 240);

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / 7.8f;
                    float ny = (y - cy) / 3.8f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    if (dist >= 0.86f && dist <= 1.05f)
                    {
                        pixels[y * w + x] = cerulean;
                    }
                    else if (dist >= 0.68f && dist < 0.86f)
                    {
                        pixels[y * w + x] = gold;
                    }
                    else
                    {
                        pixels[y * w + x] = clear;
                    }
                }
            }

            s_ringTexture.SetPixels32(pixels);
            s_ringTexture.Apply(false, false);

            s_ringSprite = Sprite.Create(s_ringTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_ringSprite.name = "RpgLiveFocusChargeRingSprite";
            return s_ringSprite;
        }

        public static Sprite GetOrCreateWispSprite()
        {
            if (s_wispSprite != null && s_wispTexture != null)
            {
                return s_wispSprite;
            }

            const int w = 5;
            const int h = 9;
            s_wispTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveFocusChargeWispTex"
            };

            string[] mask =
            {
                "..C..",
                "..G..",
                ".CWC.",
                ".CWC.",
                "..G..",
                "..C..",
                "..C..",
                "..B..",
                "....."
            };

            var clear = new Color32(0, 0, 0, 0);
            var deepBlue = new Color32(58, 134, 206, 175);
            var cyan = new Color32(118, 214, 248, 225);
            var gold = new Color32(248, 226, 142, 245);
            var core = new Color32(255, 254, 238, 255);

            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int y = h - 1 - row;
                string line = mask[row];
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = line[x] switch
                    {
                        'B' => deepBlue,
                        'C' => cyan,
                        'G' => gold,
                        'W' => core,
                        _ => clear
                    };
                }
            }

            s_wispTexture.SetPixels32(pixels);
            s_wispTexture.Apply(false, false);

            s_wispSprite = Sprite.Create(s_wispTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.15f), PixelsPerUnit);
            s_wispSprite.name = "RpgLiveFocusChargeWispSprite";
            return s_wispSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_ringSprite);
            DestroyUnityObject(s_ringTexture);
            DestroyUnityObject(s_wispSprite);
            DestroyUnityObject(s_wispTexture);

            s_ringSprite = null;
            s_ringTexture = null;
            s_wispSprite = null;
            s_wispTexture = null;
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
