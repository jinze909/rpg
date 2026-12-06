using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art Coastal Harbor Seagull glide &amp; alternating wingbeat
    /// (2 pooled gulls with wings-up / wings-down sprites) rendered via URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel quantization. Dormant until SetSeagullsActive is called.
    /// </summary>
    public sealed class RpgLiveHarborSeagullGlideWingbeatOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const int GullCount = 2;
        private const int GullSortingOrder = 1365;
        private const float GlideSpan = 6.5f;

        private static readonly Vector2[] BaseOffsets =
        {
            new Vector2(-1.6f, 2.2f),
            new Vector2(0.9f, 2.75f)
        };

        private static RpgLiveHarborSeagullGlideWingbeatOverhaul s_instance;
        private static Sprite s_wingsUpSprite;
        private static Texture2D s_wingsUpTexture;
        private static Sprite s_wingsDownSprite;
        private static Texture2D s_wingsDownTexture;

        private readonly SpriteRenderer[] _gullRenderers = new SpriteRenderer[GullCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private bool _isActive;

        public static RpgLiveHarborSeagullGlideWingbeatOverhaul Instance => s_instance;
        public bool IsSeagullsActive => _isActive;
        public int GullRendererCount => _gullRenderers.Length;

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

        public static RpgLiveHarborSeagullGlideWingbeatOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveHarborSeagullGlideWingbeatOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveHarborSeagullGlideWingbeatOverhaul>();
            return s_instance;
        }

        public static bool SetSeagullsActiveGlobal(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                if (s_instance != null)
                {
                    s_instance.ClearSeagulls();
                }

                return false;
            }

            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.SetSeagullsActive(true, anchorWorldPos);
            return true;
        }

        public void SetSeagullsActive(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                ClearSeagulls();
                return;
            }

            EnsureRenderers();
            _anchorWorldPos = anchorWorldPos;
            _isActive = true;

            var upSprite = GetOrCreateWingsUpSprite();
            GetOrCreateWingsDownSprite();
            for (int i = 0; i < GullCount; i++)
            {
                _gullRenderers[i].sprite = upSprite;
                _gullRenderers[i].enabled = true;
            }

            ApplyVisualFrame(_elapsed);
        }

        public void ClearSeagulls()
        {
            _isActive = false;
            _elapsed = 0f;
            for (int i = 0; i < GullCount; i++)
            {
                if (_gullRenderers[i] != null)
                {
                    _gullRenderers[i].enabled = false;
                }
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isActive || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            ApplyVisualFrame(_elapsed);
        }

        public SpriteRenderer GetGullRenderer(int index)
        {
            if (index < 0 || index >= _gullRenderers.Length)
            {
                return null;
            }

            return _gullRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearSeagulls();
        }

        private void Update()
        {
            if (_isActive)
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
            for (int i = 0; i < GullCount; i++)
            {
                if (_gullRenderers[i] == null)
                {
                    var gullGo = new GameObject($"CoastalHarborSeagull_{i}");
                    gullGo.transform.SetParent(transform, false);
                    var sr = gullGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = GullSortingOrder;
                    sr.enabled = false;
                    _gullRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
            var upSprite = GetOrCreateWingsUpSprite();
            var downSprite = GetOrCreateWingsDownSprite();

            for (int i = 0; i < GullCount; i++)
            {
                float speed = 0.72f + i * 0.18f;
                float cycle = ((t * speed + i * 2.8f) % GlideSpan) - (GlideSpan * 0.5f);
                float bobY = Mathf.Sin(t * 2.6f + i * 1.7f) * (2.5f / PixelsPerUnit);
                bool wingsUp = Mathf.Sin(t * 5.4f + i * 1.9f) >= 0f;

                Vector3 pos = QuantizeToPixel(new Vector3(
                    _anchorWorldPos.x + BaseOffsets[i].x + cycle,
                    _anchorWorldPos.y + BaseOffsets[i].y + bobY,
                    _anchorWorldPos.z));

                float edgeFade = 1f - Mathf.Clamp01((Mathf.Abs(cycle) - (GlideSpan * 0.35f)) / (GlideSpan * 0.15f));
                _gullRenderers[i].sprite = wingsUp ? upSprite : downSprite;
                _gullRenderers[i].transform.position = pos;
                _gullRenderers[i].color = new Color(1f, 1f, 1f, 0.92f * edgeFade);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateWingsUpSprite()
        {
            if (s_wingsUpSprite != null && s_wingsUpTexture != null)
            {
                return s_wingsUpSprite;
            }

            string[] mask =
            {
                ".SS.......SS.",
                "..WW.....WW..",
                "...WW...WW...",
                "....WWWWW....",
                ".....SWS.....",
                "......B......",
                "............."
            };

            BuildGullSprite(mask, "RpgLiveHarborSeagullUp", out s_wingsUpTexture, out s_wingsUpSprite);
            return s_wingsUpSprite;
        }

        public static Sprite GetOrCreateWingsDownSprite()
        {
            if (s_wingsDownSprite != null && s_wingsDownTexture != null)
            {
                return s_wingsDownSprite;
            }

            string[] mask =
            {
                ".............",
                ".....SWS.....",
                "....WWWWW....",
                "...WW...WW...",
                "..WW.....WW..",
                ".SS.......SS.",
                "......B......"
            };

            BuildGullSprite(mask, "RpgLiveHarborSeagullDown", out s_wingsDownTexture, out s_wingsDownSprite);
            return s_wingsDownSprite;
        }

        private static void BuildGullSprite(string[] mask, string baseName, out Texture2D tex, out Sprite sprite)
        {
            const int w = 13;
            const int h = 7;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"{baseName}Tex"
            };

            var clear = new Color32(0, 0, 0, 0);
            var white = new Color32(246, 246, 242, 255);
            var slate = new Color32(118, 134, 152, 255);
            var beak = new Color32(226, 168, 56, 255);

            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int y = h - 1 - row;
                string line = mask[row];
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = line[x] switch
                    {
                        'W' => white,
                        'S' => slate,
                        'B' => beak,
                        _ => clear
                    };
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            sprite.name = $"{baseName}Sprite";
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_wingsUpSprite);
            DestroyUnityObject(s_wingsUpTexture);
            DestroyUnityObject(s_wingsDownSprite);
            DestroyUnityObject(s_wingsDownTexture);

            s_wingsUpSprite = null;
            s_wingsUpTexture = null;
            s_wingsDownSprite = null;
            s_wingsDownTexture = null;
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
