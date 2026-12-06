using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art Investigation Clue Discovery visual:
    /// sweeping brass-rimmed magnifying glass lens &amp; 3 sequential ivory-gold discovery glints
    /// rendered via pooled URP 2D SpriteRenderers with 1/16 world-unit pixel quantization.
    /// Dormant until TriggerClueDiscovery is called.
    /// </summary>
    public sealed class RpgLiveInvestigationClueMagnifierGlintOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.35f;
        private const float SweepDuration = 0.85f;
        private const float FadeOutDuration = 0.25f;
        private const int GlintCount = 3;
        private const int LensSortingOrder = 1350;
        private const int GlintSortingOrder = 1351;

        private static RpgLiveInvestigationClueMagnifierGlintOverhaul s_instance;
        private static Sprite s_lensSprite;
        private static Texture2D s_lensTexture;
        private static Sprite s_glintSprite;
        private static Texture2D s_glintTexture;

        private SpriteRenderer _lensRenderer;
        private readonly SpriteRenderer[] _glintRenderers = new SpriteRenderer[GlintCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private float _duration;
        private bool _isDiscovering;

        public static RpgLiveInvestigationClueMagnifierGlintOverhaul Instance => s_instance;
        public bool IsDiscovering => _isDiscovering;
        public SpriteRenderer LensRenderer => _lensRenderer;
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

        public static RpgLiveInvestigationClueMagnifierGlintOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveInvestigationClueMagnifierGlintOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveInvestigationClueMagnifierGlintOverhaul>();
            return s_instance;
        }

        public static bool TriggerClueDiscoveryGlobal(Vector3 worldPos, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerClueDiscovery(worldPos, duration);
            return true;
        }

        public static void ClearClueDiscoveryGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearClueDiscovery();
            }
        }

        public void TriggerClueDiscovery(Vector3 worldPos, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _duration = Mathf.Max(0.65f, duration);
            _elapsed = 0f;
            _isDiscovering = true;

            _lensRenderer.sprite = GetOrCreateLensSprite();
            _lensRenderer.enabled = true;

            var glintSprite = GetOrCreateGlintSprite();
            for (int i = 0; i < GlintCount; i++)
            {
                _glintRenderers[i].sprite = glintSprite;
                _glintRenderers[i].enabled = true;
            }

            ApplyVisualFrame(0f);
        }

        public void ClearClueDiscovery()
        {
            _isDiscovering = false;
            _elapsed = 0f;
            if (_lensRenderer != null)
            {
                _lensRenderer.enabled = false;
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
            if (!_isDiscovering || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearClueDiscovery();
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
            ClearClueDiscovery();
        }

        private void Update()
        {
            if (_isDiscovering)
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
            if (_lensRenderer == null)
            {
                var lensGo = new GameObject("ClueMagnifierLens");
                lensGo.transform.SetParent(transform, false);
                _lensRenderer = lensGo.AddComponent<SpriteRenderer>();
                _lensRenderer.sortingOrder = LensSortingOrder;
                _lensRenderer.enabled = false;
            }

            for (int i = 0; i < GlintCount; i++)
            {
                if (_glintRenderers[i] == null)
                {
                    var glintGo = new GameObject($"ClueDiscoveryGlint_{i}");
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

            // Gentle magnifying sweep arc over the clue
            float sweepU = Mathf.Clamp01(t / SweepDuration);
            float sweepX = Mathf.Sin(sweepU * Mathf.PI * 2f) * (4f / PixelsPerUnit);
            float sweepY = Mathf.Sin(sweepU * Mathf.PI) * (3f / PixelsPerUnit);

            Vector3 lensPos = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x + sweepX,
                _anchorWorldPos.y + (11f / PixelsPerUnit) + sweepY,
                _anchorWorldPos.z));

            _lensRenderer.transform.position = lensPos;
            _lensRenderer.color = new Color(1f, 1f, 1f, baseAlpha);

            // 3 staggered ivory-gold discovery glints around the clue
            for (int i = 0; i < GlintCount; i++)
            {
                float delay = i * 0.18f;
                float gt = t - delay;
                if (gt < 0f)
                {
                    _glintRenderers[i].color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                float gu = Mathf.Clamp01(gt / Mathf.Max(0.35f, _duration - delay));
                float offsetX = (i - 1) * (6f / PixelsPerUnit);
                float offsetY = (9f + gu * 7f) / PixelsPerUnit + (i == 1 ? 3f / PixelsPerUnit : 0f);
                float twinkle = Mathf.Sin(gu * Mathf.PI) * baseAlpha;

                Vector3 glintPos = QuantizeToPixel(new Vector3(
                    _anchorWorldPos.x + offsetX,
                    _anchorWorldPos.y + offsetY,
                    _anchorWorldPos.z));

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

        public static Sprite GetOrCreateLensSprite()
        {
            if (s_lensSprite != null && s_lensTexture != null)
            {
                return s_lensSprite;
            }

            const int size = 13;
            s_lensTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveClueMagnifierLensTex"
            };

            string[] mask =
            {
                "....#####....",
                "..##GGGGG##..",
                ".#GGCCWCCGG#.",
                ".#GCWCCCG#G#.",
                "#GCCCCCGGG#..",
                "#GCCCCCG#....",
                "#GCCCCCGG#...",
                ".#GCCCCGG#...",
                ".#GGGGGG#H#..",
                "..######HH#..",
                ".......#HHH#.",
                "........#HH#.",
                ".........##.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(48, 36, 26, 255);
            var brass = new Color32(216, 168, 64, 255);
            var glass = new Color32(174, 228, 242, 220);
            var gleam = new Color32(246, 252, 255, 255);
            var handle = new Color32(126, 78, 44, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        '#' => outline,
                        'G' => brass,
                        'C' => glass,
                        'W' => gleam,
                        'H' => handle,
                        _ => clear
                    };
                }
            }

            s_lensTexture.SetPixels32(pixels);
            s_lensTexture.Apply(false, false);

            s_lensSprite = Sprite.Create(s_lensTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_lensSprite.name = "RpgLiveClueMagnifierLensSprite";
            return s_lensSprite;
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
                name = "RpgLiveClueDiscoveryGlintTex"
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
            var gold = new Color32(232, 182, 68, 255);
            var ivory = new Color32(252, 236, 168, 255);
            var white = new Color32(255, 254, 242, 255);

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
            s_glintSprite.name = "RpgLiveClueDiscoveryGlintSprite";
            return s_glintSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_lensSprite);
            DestroyUnityObject(s_lensTexture);
            DestroyUnityObject(s_glintSprite);
            DestroyUnityObject(s_glintTexture);

            s_lensSprite = null;
            s_lensTexture = null;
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
