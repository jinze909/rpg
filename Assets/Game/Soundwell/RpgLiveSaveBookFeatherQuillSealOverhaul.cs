using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art expedition save-book confirmation visual:
    /// crimson wax seal stamp, animated ivory feather quill writing flourish,
    /// and 3 antique-gold ink glints rendered via pooled URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until TriggerSaveSeal is called.
    /// </summary>
    public sealed class RpgLiveSaveBookFeatherQuillSealOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.45f;
        private const float StampDuration = 0.22f;
        private const float QuillWriteEnd = 0.78f;
        private const float FadeOutDuration = 0.25f;
        private const int GlintCount = 3;
        private const int SealSortingOrder = 1325;
        private const int QuillSortingOrder = 1326;
        private const int GlintSortingOrder = 1327;

        private static RpgLiveSaveBookFeatherQuillSealOverhaul s_instance;
        private static Sprite s_sealSprite;
        private static Texture2D s_sealTexture;
        private static Sprite s_quillSprite;
        private static Texture2D s_quillTexture;
        private static Sprite s_glintSprite;
        private static Texture2D s_glintTexture;

        private SpriteRenderer _sealRenderer;
        private SpriteRenderer _quillRenderer;
        private readonly SpriteRenderer[] _glintRenderers = new SpriteRenderer[GlintCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isPlayingSeal;

        public static RpgLiveSaveBookFeatherQuillSealOverhaul Instance => s_instance;
        public bool IsPlayingSeal => _isPlayingSeal;
        public SpriteRenderer SealRenderer => _sealRenderer;
        public SpriteRenderer QuillRenderer => _quillRenderer;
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

        public static RpgLiveSaveBookFeatherQuillSealOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveSaveBookFeatherQuillSealOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveSaveBookFeatherQuillSealOverhaul>();
            return s_instance;
        }

        public static bool TriggerSaveSealGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerSaveSeal(worldPos, duration);
            return true;
        }

        public static void ClearSaveSealGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearSaveSeal();
            }
        }

        public void TriggerSaveSeal(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.55f, duration);
            _elapsed = 0f;
            _isPlayingSeal = true;

            _sealRenderer.sprite = GetOrCreateSealSprite();
            _quillRenderer.sprite = GetOrCreateQuillSprite();
            var glintSprite = GetOrCreateGlintSprite();

            _sealRenderer.enabled = true;
            _quillRenderer.enabled = true;
            for (int i = 0; i < GlintCount; i++)
            {
                _glintRenderers[i].sprite = glintSprite;
                _glintRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearSaveSeal()
        {
            _isPlayingSeal = false;
            _elapsed = 0f;
            if (_sealRenderer != null)
            {
                _sealRenderer.enabled = false;
            }

            if (_quillRenderer != null)
            {
                _quillRenderer.enabled = false;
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
            if (!_isPlayingSeal || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearSaveSeal();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearSaveSeal();
        }

        private void Update()
        {
            if (_isPlayingSeal)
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
            if (_sealRenderer == null)
            {
                var sealGo = new GameObject("SaveBookWaxSeal");
                sealGo.transform.SetParent(transform, false);
                _sealRenderer = sealGo.AddComponent<SpriteRenderer>();
                _sealRenderer.sortingOrder = SealSortingOrder;
                _sealRenderer.enabled = false;
            }

            if (_quillRenderer == null)
            {
                var quillGo = new GameObject("SaveBookFeatherQuill");
                quillGo.transform.SetParent(transform, false);
                _quillRenderer = quillGo.AddComponent<SpriteRenderer>();
                _quillRenderer.sortingOrder = QuillSortingOrder;
                _quillRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] == null)
                {
                    var glintGo = new GameObject($"SaveBookGoldGlint_{i}");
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
            float baseAlpha = 1f;
            float remaining = _duration - t;
            if (remaining < FadeOutDuration)
            {
                baseAlpha = Mathf.Clamp01(remaining / FadeOutDuration);
            }

            // 1. Wax seal stamps down sharply then rests steady
            float stampU = Mathf.Clamp01(t / StampDuration);
            float sealScale = t < StampDuration ? Mathf.Lerp(1.42f, 1f, stampU * stampU) : 1f;
            Vector3 sealPos = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x,
                _anchorWorldPos.y + (12f / PixelsPerUnit),
                _anchorWorldPos.z));

            _sealRenderer.transform.position = sealPos;
            _sealRenderer.transform.localScale = new Vector3(sealScale, sealScale, 1f);
            _sealRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // 2. Feather quill writes two quick calligraphic strokes then lifts off
            float quillOffsetX;
            float quillOffsetY;
            float quillAlpha = baseAlpha;
            if (t < QuillWriteEnd)
            {
                float writeU = Mathf.Clamp01(t / QuillWriteEnd);
                quillOffsetX = Mathf.Sin(writeU * Mathf.PI * 4f) * (3.5f / PixelsPerUnit) + (2f / PixelsPerUnit);
                quillOffsetY = (5f / PixelsPerUnit) + Mathf.Abs(Mathf.Cos(writeU * Mathf.PI * 4f)) * (1.5f / PixelsPerUnit);
            }
            else
            {
                float liftU = Mathf.Clamp01((t - QuillWriteEnd) / Mathf.Max(0.15f, _duration - QuillWriteEnd));
                quillOffsetX = (2f + liftU * 4f) / PixelsPerUnit;
                quillOffsetY = (6f + liftU * 5f) / PixelsPerUnit;
                quillAlpha = baseAlpha * (1f - liftU * 0.7f);
            }

            _quillRenderer.transform.position = QuantizeToPixel(new Vector3(
                sealPos.x + quillOffsetX,
                sealPos.y + quillOffsetY,
                sealPos.z));
            _quillRenderer.color = new Color(1f, 1f, 1f, quillAlpha);

            // 3. Three antique-gold glints rise and twinkle around the seal
            for (int i = 0; i < GlintCount; i++)
            {
                float phase = i * 2.0943951f; // 120 deg apart
                float rise = (t / _duration) * (8f / PixelsPerUnit);
                float radius = (6.5f / PixelsPerUnit) + (t / _duration) * (2.5f / PixelsPerUnit);
                float angle = phase + t * 2.1f;

                Vector3 glintPos = QuantizeToPixel(new Vector3(
                    sealPos.x + Mathf.Cos(angle) * radius,
                    sealPos.y + Mathf.Sin(angle) * (radius * 0.65f) + rise,
                    sealPos.z));

                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * 11f + phase);
                _glintRenderers[i].transform.position = glintPos;
                _glintRenderers[i].color = new Color(1f, 1f, 1f, baseAlpha * twinkle);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateSealSprite()
        {
            if (s_sealSprite != null && s_sealTexture != null)
            {
                return s_sealSprite;
            }

            const int size = 13;
            s_sealTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSaveBookWaxSealTex"
            };

            string[] mask =
            {
                "....#####....",
                "..##RRRRR##..",
                ".#RRGGGGGRR#.",
                ".#RGRRRRRGR#.",
                "#RGRRGGGRRGR#",
                "#RGRGAAAGRRR#",
                "#RGRGAAAGRRR#",
                "#RGRRGGGRRGR#",
                ".#RGRRRRRGR#.",
                ".#RRGGGGGRR#.",
                "..##RRRRR##..",
                "...#RR#RR#...",
                "..##R###R##.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var darkRim = new Color32(72, 20, 22, 255);
            var waxRed = new Color32(182, 42, 46, 255);
            var gold = new Color32(232, 184, 72, 255);
            var brightGold = new Color32(252, 232, 148, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        '#' => darkRim,
                        'R' => waxRed,
                        'G' => gold,
                        'A' => brightGold,
                        _ => clear
                    };
                }
            }

            s_sealTexture.SetPixels32(pixels);
            s_sealTexture.Apply(false, false);

            s_sealSprite = Sprite.Create(s_sealTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_sealSprite.name = "RpgLiveSaveBookWaxSealSprite";
            return s_sealSprite;
        }

        public static Sprite GetOrCreateQuillSprite()
        {
            if (s_quillSprite != null && s_quillTexture != null)
            {
                return s_quillSprite;
            }

            const int w = 11;
            const int h = 13;
            s_quillTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveSaveBookQuillTex"
            };

            string[] mask =
            {
                ".......###.",
                "......#WW#.",
                ".....#WWG#.",
                "....#WWWG#.",
                "....#WGG#..",
                "...#WWG#...",
                "...#WG#....",
                "..#WW#.....",
                "..#GG#.....",
                ".#GG#......",
                ".#I#.......",
                "#I#........",
                "##........."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(52, 42, 36, 255);
            var ivory = new Color32(248, 244, 230, 255);
            var goldShaft = new Color32(224, 178, 76, 255);
            var inkNib = new Color32(36, 30, 44, 255);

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
                        'W' => ivory,
                        'G' => goldShaft,
                        'I' => inkNib,
                        _ => clear
                    };
                }
            }

            s_quillTexture.SetPixels32(pixels);
            s_quillTexture.Apply(false, false);

            s_quillSprite = Sprite.Create(s_quillTexture, new Rect(0, 0, w, h), new Vector2(0.1f, 0.05f), PixelsPerUnit);
            s_quillSprite.name = "RpgLiveSaveBookQuillSprite";
            return s_quillSprite;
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
                name = "RpgLiveSaveBookGlintTex"
            };

            string[] mask =
            {
                "..G..",
                "..A..",
                "GAWAG",
                "..A..",
                "..G.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(224, 172, 60, 255);
            var amber = new Color32(250, 224, 128, 255);
            var white = new Color32(255, 252, 236, 255);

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
                        'A' => amber,
                        'W' => white,
                        _ => clear
                    };
                }
            }

            s_glintTexture.SetPixels32(pixels);
            s_glintTexture.Apply(false, false);

            s_glintSprite = Sprite.Create(s_glintTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_glintSprite.name = "RpgLiveSaveBookGlintSprite";
            return s_glintSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_sealSprite);
            DestroyUnityObject(s_sealTexture);
            DestroyUnityObject(s_quillSprite);
            DestroyUnityObject(s_quillTexture);
            DestroyUnityObject(s_glintSprite);
            DestroyUnityObject(s_glintTexture);

            s_sealSprite = null;
            s_sealTexture = null;
            s_quillSprite = null;
            s_quillTexture = null;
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
