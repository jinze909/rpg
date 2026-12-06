using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art dusk firefly &amp; warm lantern-mote drift cluster
    /// rendered via 6 pooled URP 2D SpriteRenderers with 1/16 world-unit pixel snapping.
    /// Dormant until explicitly activated via SetFirefliesActive.
    /// </summary>
    public sealed class RpgLiveCoastalLanternFireflyDriftOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const int FireflyCount = 6;
        private const int FireflySortingOrder = 1335;

        private static readonly Vector2[] BaseOffsets =
        {
            new Vector2(-1.4f, 0.35f),
            new Vector2(-0.6f, 0.95f),
            new Vector2(0.45f, 0.60f),
            new Vector2(1.35f, 0.25f),
            new Vector2(-0.95f, -0.35f),
            new Vector2(0.85f, -0.45f)
        };

        private static RpgLiveCoastalLanternFireflyDriftOverhaul s_instance;
        private static Sprite s_fireflySprite;
        private static Texture2D s_fireflyTexture;

        private readonly SpriteRenderer[] _fireflyRenderers = new SpriteRenderer[FireflyCount];
        private Vector3 _anchorWorldPos;
        private float _elapsed;
        private bool _isActive;

        public static RpgLiveCoastalLanternFireflyDriftOverhaul Instance => s_instance;
        public bool IsFirefliesActive => _isActive;
        public int FireflyRendererCount => _fireflyRenderers.Length;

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

        public static RpgLiveCoastalLanternFireflyDriftOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveCoastalLanternFireflyDriftOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCoastalLanternFireflyDriftOverhaul>();
            return s_instance;
        }

        public static bool SetFirefliesActiveGlobal(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                if (s_instance != null)
                {
                    s_instance.ClearFireflies();
                }

                return false;
            }

            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.SetFirefliesActive(true, anchorWorldPos);
            return true;
        }

        public void SetFirefliesActive(bool active, Vector3 anchorWorldPos)
        {
            if (!active)
            {
                ClearFireflies();
                return;
            }

            EnsureRenderers();
            _anchorWorldPos = anchorWorldPos;
            _isActive = true;

            var sprite = GetOrCreateFireflySprite();
            for (int i = 0; i < FireflyCount; i++)
            {
                _fireflyRenderers[i].sprite = sprite;
                _fireflyRenderers[i].enabled = true;
            }

            ApplyVisualFrame(_elapsed);
        }

        public void ClearFireflies()
        {
            _isActive = false;
            _elapsed = 0f;
            for (int i = 0; i < FireflyCount; i++)
            {
                if (_fireflyRenderers[i] != null)
                {
                    _fireflyRenderers[i].enabled = false;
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

        public SpriteRenderer GetFireflyRenderer(int index)
        {
            if (index < 0 || index >= _fireflyRenderers.Length)
            {
                return null;
            }

            return _fireflyRenderers[index];
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearFireflies();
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
            for (int i = 0; i < FireflyCount; i++)
            {
                if (_fireflyRenderers[i] == null)
                {
                    var moteGo = new GameObject($"CoastalFireflyMote_{i}");
                    moteGo.transform.SetParent(transform, false);
                    var sr = moteGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = FireflySortingOrder;
                    sr.enabled = false;
                    _fireflyRenderers[i] = sr;
                }
            }
        }

        private void ApplyVisualFrame(float t)
        {
            for (int i = 0; i < FireflyCount; i++)
            {
                float phase = i * 1.15f;
                float speedX = 0.72f + (i % 3) * 0.19f;
                float speedY = 1.05f + (i % 2) * 0.27f;

                float driftX = Mathf.Sin(t * speedX + phase) * 0.32f;
                float driftY = Mathf.Cos(t * speedY + phase * 1.3f) * 0.22f;

                Vector3 snapped = QuantizeToPixel(new Vector3(
                    _anchorWorldPos.x + BaseOffsets[i].x + driftX,
                    _anchorWorldPos.y + BaseOffsets[i].y + driftY,
                    _anchorWorldPos.z));

                float glow = 0.22f + 0.78f * (0.5f + 0.5f * Mathf.Sin(t * (2.2f + (i % 3) * 0.55f) + phase * 2f));
                _fireflyRenderers[i].transform.position = snapped;
                _fireflyRenderers[i].color = new Color(1f, 1f, 1f, glow);
            }
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateFireflySprite()
        {
            if (s_fireflySprite != null && s_fireflyTexture != null)
            {
                return s_fireflySprite;
            }

            const int size = 5;
            s_fireflyTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveCoastalFireflyTex"
            };

            string[] mask =
            {
                "..H..",
                ".HGH.",
                "HGWGH",
                ".HGH.",
                "..H.."
            };

            var clear = new Color32(0, 0, 0, 0);
            var halo = new Color32(236, 178, 64, 115);
            var gold = new Color32(252, 218, 108, 225);
            var core = new Color32(255, 250, 218, 255);

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = line[x] switch
                    {
                        'H' => halo,
                        'G' => gold,
                        'W' => core,
                        _ => clear
                    };
                }
            }

            s_fireflyTexture.SetPixels32(pixels);
            s_fireflyTexture.Apply(false, false);

            s_fireflySprite = Sprite.Create(s_fireflyTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_fireflySprite.name = "RpgLiveCoastalFireflySprite";
            return s_fireflySprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_fireflySprite);
            DestroyUnityObject(s_fireflyTexture);
            s_fireflySprite = null;
            s_fireflyTexture = null;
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
