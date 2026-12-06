using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art Unread Mail / Epilogue Letter arrival cue:
    /// fluttering cream-parchment wax-sealed envelope &amp; 2 ivory-gold arrival glints
    /// rendered via pooled URP 2D SpriteRenderers with 1/16 world-unit pixel quantization.
    /// Dormant until TriggerLetterArrival is called.
    /// </summary>
    public sealed class RpgLiveMailLetterEnvelopeArrivalOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.45f;
        private const float FadeOutDuration = 0.28f;
        private const int GlintCount = 2;
        private const int EnvelopeSortingOrder = 1355;
        private const int GlintSortingOrder = 1356;

        private static RpgLiveMailLetterEnvelopeArrivalOverhaul s_instance;
        private static Sprite s_envelopeSprite;
        private static Texture2D s_envelopeTexture;
        private static Sprite s_glintSprite;
        private static Texture2D s_glintTexture;

        private SpriteRenderer _envelopeRenderer;
        private readonly SpriteRenderer[] _glintRenderers = new SpriteRenderer[GlintCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isPlayingArrival;

        public static RpgLiveMailLetterEnvelopeArrivalOverhaul Instance => s_instance;
        public bool IsPlayingArrival => _isPlayingArrival;
        public SpriteRenderer EnvelopeRenderer => _envelopeRenderer;
        public int GlintRendererCount => _glintRenderers.Length;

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

        public static RpgLiveMailLetterEnvelopeArrivalOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveMailLetterEnvelopeArrivalOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveMailLetterEnvelopeArrivalOverhaul>();
            return s_instance;
        }

        public static bool TriggerLetterArrivalGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerLetterArrival(worldPos, duration);
            return true;
        }

        public static void ClearLetterArrivalGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearLetterArrival();
            }
        }

        public void TriggerLetterArrival(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.60f, duration);
            _elapsed = 0f;
            _isPlayingArrival = true;

            _envelopeRenderer.sprite = GetOrCreateEnvelopeSprite();
            _envelopeRenderer.enabled = true;

            var glintSprite = GetOrCreateGlintSprite();
            for (int i = 0; i < GlintCount; i++)
            {
                _glintRenderers[i].sprite = glintSprite;
                _glintRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearLetterArrival()
        {
            _isPlayingArrival = false;
            _elapsed = 0f;
            if (_envelopeRenderer != null)
            {
                _envelopeRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] != null)
                {
                    _glintRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isPlayingArrival || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearLetterArrival();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetGlintRenderer(int index)
        {
            if (index < 0 || index >= _glintRenderers.Length)
            {
                return null;
            }

            return _glintRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearLetterArrival();
        }

        private void Update()
        {
            if (_isPlayingArrival)
            {
                StepSimulation(Time.deltaTime);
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
            if (_envelopeRenderer == null)
            {
                var envGo = new GameObject("MailLetterEnvelope");
                envGo.transform.SetParent(transform, false);
                _envelopeRenderer = envGo.AddComponent<SpriteRenderer>();
                _envelopeRenderer.sortingOrder = EnvelopeSortingOrder;
                _envelopeRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] == null)
                {
                    var glintGo = new GameObject($"MailLetterGlint_{i}");
                    glintGo.transform.SetParent(transform, false);
                    var sr = glintGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = GlintSortingOrder;
                    sr.enabled = false;
                    _glintRenderers[i] = sr;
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

            // Gentle envelope flutter downward then soft hover
            float flutterX = Mathf.Sin(t * 5.2f) * (2.5f / PixelsPerUnit) * (1f - u * 0.5f);
            float flutterY = (14f - Mathf.Min(1f, u * 1.6f) * 3f + Mathf.Sin(t * 3.8f) * 1.2f) / PixelsPerUnit;
            float tiltDeg = Mathf.Sin(t * 5.2f) * 10f * (1f - u * 0.45f);

            Vector3 envPos = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x + flutterX,
                _anchorWorldPos.y + flutterY,
                _anchorWorldPos.z));

            _envelopeRenderer.transform.position = envPos;
            _envelopeRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
            _envelopeRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // Two corner glints twinkling gently
            for (int i = 0; i < GlintCount; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float phase = i * 1.6f;
                float twinkle = (0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(t * 9f + phase))) * baseAlpha;

                Vector3 glintPos = QuantizeToPixel(new Vector3(
                    envPos.x + side * (7.5f / PixelsPerUnit),
                    envPos.y + (i == 0 ? 4f : -3f) / PixelsPerUnit,
                    envPos.z));

                _glintRenderers[i].transform.position = glintPos;
                _glintRenderers[i].color = new Color(1f, 1f, 1f, twinkle);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateEnvelopeSprite()
        {
            if (s_envelopeSprite != null && s_envelopeTexture != null)
            {
                return s_envelopeSprite;
            }

            const int w = 13;
            const int h = 9;
            s_envelopeTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMailEnvelopeTex"
            };

            string[] mask =
            {
                "#############",
                "#PPPPPPPPPPP#",
                "#P#PPPPPPP#P#",
                "#PP#PPPPP#PP#",
                "#PPP#RRR#PPP#",
                "#PP#P#R#P#PP#",
                "#P#PPPPPPP#P#",
                "#SSSSSSSSSSS#",
                "#############"
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(58, 44, 34, 255);
            var parchment = new Color32(248, 240, 218, 255);
            var shade = new Color32(224, 210, 180, 255);
            var waxRed = new Color32(192, 46, 48, 255);

            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int y = h - 1 - row;
                string line = mask[row];
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = line[x] switch
                    {
                        '#' => outline,
                        'P' => parchment,
                        'S' => shade,
                        'R' => waxRed,
                        _ => clear
                    };
                }
            }

            s_envelopeTexture.SetPixels32(pixels);
            s_envelopeTexture.Apply(false, false);

            s_envelopeSprite = Sprite.Create(s_envelopeTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_envelopeSprite.name = "RpgLiveMailEnvelopeSprite";
            return s_envelopeSprite;
        }

        public static Sprite GetOrCreateGlintSprite()
        {
            if (s_glintSprite != null && s_glintTexture != null)
            {
                return s_glintSprite;
            }

            const int size = 5;
            s_glintTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveMailGlintTex"
            };

            string[] mask =
            {
                "..G..",
                "..I..",
                "GIWIG",
                "..I..",
                "..G.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(228, 178, 66, 255);
            var ivory = new Color32(252, 234, 158, 255);
            var white = new Color32(255, 254, 240, 255);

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
                        'I' => ivory,
                        'W' => white,
                        _ => clear
                    };
                }
            }

            s_glintTexture.SetPixels32(pixels);
            s_glintTexture.Apply(false, false);

            s_glintSprite = Sprite.Create(s_glintTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_glintSprite.name = "RpgLiveMailGlintSprite";
            return s_glintSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_envelopeSprite);
            DestroyUnityObject(s_envelopeTexture);
            DestroyUnityObject(s_glintSprite);
            DestroyUnityObject(s_glintTexture);

            s_envelopeSprite = null;
            s_envelopeTexture = null;
            s_glintSprite = null;
            s_glintTexture = null;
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
