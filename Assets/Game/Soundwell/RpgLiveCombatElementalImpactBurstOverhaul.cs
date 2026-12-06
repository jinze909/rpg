using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen elemental combat spell impact bursts (Lightning bolt strike,
    /// Tidal sea-foam wave splash, Gale wind crescent) with 4 radial secondary motes,
    /// rendered via pooled URP 2D SpriteRenderers with FilterMode.Point and 1/16 pixel quantization.
    /// </summary>
    public sealed class RpgLiveCombatElementalImpactBurstOverhaul : MonoBehaviour
    {
        public enum ElementKind
        {
            Lightning = 0,
            Tide = 1,
            Gale = 2
        }

        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int MoteCount = 4;
        private const float DefaultDurationSeconds = 0.46f;
        private const int SortingOrderCore = 160;
        private const int SortingOrderMotes = 162;

        private static RpgLiveCombatElementalImpactBurstOverhaul s_instance;
        private static Texture2D s_lightningTexture;
        private static Sprite s_lightningSprite;
        private static Texture2D s_tideTexture;
        private static Sprite s_tideSprite;
        private static Texture2D s_galeTexture;
        private static Sprite s_galeSprite;
        private static Texture2D s_moteTexture;
        private static Sprite s_moteSprite;

        private SpriteRenderer _coreRenderer;
        private SpriteRenderer[] _moteRenderers;
        private Vector2[] _moteDirections;

        private bool _active;
        private ElementKind _kind;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _origin;

        public static RpgLiveCombatElementalImpactBurstOverhaul Instance => s_instance;
        public bool IsImpactActive => _active;
        public float ImpactElapsed => _elapsed;
        public ElementKind ActiveElement => _kind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            EnsureRuntimeInstance();
        }

        public static RpgLiveCombatElementalImpactBurstOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatElementalImpactBurstOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatElementalImpactBurstOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatElementalImpactBurstOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateElementSprite(ElementKind kind)
        {
            switch (kind)
            {
                case ElementKind.Tide:
                    return GetOrCreateTideSprite();
                case ElementKind.Gale:
                    return GetOrCreateGaleSprite();
                default:
                    return GetOrCreateLightningSprite();
            }
        }

        public static Sprite GetOrCreateLightningSprite()
        {
            if (s_lightningSprite != null)
            {
                return s_lightningSprite;
            }

            const int width = 9;
            const int height = 24;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgElementLightningBoltTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "....oBo..",
                "...oBBo..",
                "...oBo...",
                "..oBBo...",
                "..oBo....",
                ".oBBo....",
                ".oBMMBo..",
                "..oBBBMo.",
                "....oBBo.",
                "...oBBo..",
                "...oBo...",
                "..oBBo...",
                "..oBMMBo.",
                "...oBBBMo",
                ".....oBBo",
                "....oBBo.",
                "...oBBo..",
                "..oBBo...",
                "..oBMBo..",
                "...oBBo..",
                "...oBo...",
                "....oBo..",
                "....oBo..",
                ".....o..."
            };

            FillGrid(
                tex,
                rows,
                width,
                height,
                outline: new Color32(72, 162, 236, 220),
                mid: new Color32(158, 228, 255, 245),
                bright: new Color32(252, 255, 255, 255));

            s_lightningTexture = tex;
            s_lightningSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.08f), PixelsPerUnit);
            s_lightningSprite.name = "RpgElementLightningBoltSprite";
            return s_lightningSprite;
        }

        public static Sprite GetOrCreateTideSprite()
        {
            if (s_tideSprite != null)
            {
                return s_tideSprite;
            }

            const int width = 17;
            const int height = 13;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgElementTideSplashTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "......oBBBo......",
                "....oBMMMMMBo....",
                "...oBMMBBBMMBo...",
                "..oBMMB...BMMBo..",
                ".oBMMo..B..oMMBo.",
                ".oMMo..oBo..oMMo.",
                "oBMMo..oMo..oMMBo",
                "oMMMo.oMMMo.oMMMo",
                "oMMMMoMMMMMoMMMMo",
                ".oMMMMMMMMMMMMMo.",
                "..oBMMMMMMMMMBo..",
                "...oBBBBBBBBBo...",
                "....ooooooooo...."
            };

            FillGrid(
                tex,
                rows,
                width,
                height,
                outline: new Color32(34, 96, 152, 235),
                mid: new Color32(78, 174, 226, 245),
                bright: new Color32(226, 248, 255, 255));

            s_tideTexture = tex;
            s_tideSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.25f), PixelsPerUnit);
            s_tideSprite.name = "RpgElementTideSplashSprite";
            return s_tideSprite;
        }

        public static Sprite GetOrCreateGaleSprite()
        {
            if (s_galeSprite != null)
            {
                return s_galeSprite;
            }

            const int width = 16;
            const int height = 14;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgElementGaleCrescentTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                ".....oooooo.....",
                "...ooBBBBBBoo...",
                "..oBBMMMMMMBBo..",
                ".oBMoo....ooMBo.",
                "oBMo........oMBo",
                "oBo...oooo...oBo",
                "oBo..oBBBB....oo",
                "oBo..oBMMBo.....",
                ".oBo..ooMBo.....",
                "..oBo...oBo.....",
                "...oBooooBo.....",
                "....oBBBBoo.....",
                ".....oooo.......",
                "................"
            };

            FillGrid(
                tex,
                rows,
                width,
                height,
                outline: new Color32(54, 138, 112, 230),
                mid: new Color32(128, 218, 182, 245),
                bright: new Color32(236, 255, 244, 255));

            s_galeTexture = tex;
            s_galeSprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_galeSprite.name = "RpgElementGaleCrescentSprite";
            return s_galeSprite;
        }

        public static Sprite GetOrCreateMoteSprite()
        {
            if (s_moteSprite != null)
            {
                return s_moteSprite;
            }

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgElementMoteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..o..",
                ".oBo.",
                "oBBBo",
                ".oBo.",
                "..o.."
            };

            FillGrid(
                tex,
                rows,
                size,
                size,
                outline: new Color32(190, 236, 255, 215),
                mid: new Color32(226, 246, 255, 240),
                bright: new Color32(255, 255, 255, 255));

            s_moteTexture = tex;
            s_moteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s_moteSprite.name = "RpgElementMoteSprite";
            return s_moteSprite;
        }

        private static void FillGrid(
            Texture2D tex,
            string[] rows,
            int width,
            int height,
            Color32 outline,
            Color32 mid,
            Color32 bright)
        {
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    pixels[y * width + x] = c == 'B' ? bright : (c == 'M' ? mid : (c == 'o' ? outline : clear));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_lightningSprite);
            DestroySafe(ref s_lightningTexture);
            DestroySafe(ref s_tideSprite);
            DestroySafe(ref s_tideTexture);
            DestroySafe(ref s_galeSprite);
            DestroySafe(ref s_galeTexture);
            DestroySafe(ref s_moteSprite);
            DestroySafe(ref s_moteTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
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

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsurePoolInitialized();
            HideAllVisuals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopImpact();
        }

        private void EnsurePoolInitialized()
        {
            if (_coreRenderer != null && _moteRenderers != null)
            {
                return;
            }

            var coreGo = new GameObject("ElementalImpactCore");
            coreGo.transform.SetParent(transform, false);
            _coreRenderer = coreGo.AddComponent<SpriteRenderer>();
            _coreRenderer.sprite = GetOrCreateLightningSprite();
            _coreRenderer.sortingOrder = SortingOrderCore;

            _moteRenderers = new SpriteRenderer[MoteCount];
            _moteDirections = new Vector2[MoteCount];
            var moteSprite = GetOrCreateMoteSprite();

            for (int i = 0; i < MoteCount; i++)
            {
                var moteGo = new GameObject($"ElementalImpactMote_{i}");
                moteGo.transform.SetParent(transform, false);
                var sr = moteGo.AddComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.sortingOrder = SortingOrderMotes;
                _moteRenderers[i] = sr;

                float angle = (i / (float)MoteCount) * Mathf.PI * 2f + 0.6f;
                _moteDirections[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.4f);
            }
        }

        public void TriggerElementalImpact(Vector3 worldPosition, ElementKind kind, float durationSeconds = DefaultDurationSeconds)
        {
            EnsurePoolInitialized();
            _origin = worldPosition;
            _kind = kind;
            _duration = Mathf.Max(0.16f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            _coreRenderer.sprite = GetOrCreateElementSprite(kind);
            ApplyFrame(0f);
        }

        public void StopImpact()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void Update()
        {
            if (_active)
            {
                AdvanceImpact(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceImpact(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _elapsed / _duration;
            if (t >= 1f)
            {
                StopImpact();
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            if (_coreRenderer == null || _moteRenderers == null)
            {
                return;
            }

            Color moteTint = _kind == ElementKind.Gale
                ? new Color(0.75f, 1.0f, 0.88f, 1f)
                : (_kind == ElementKind.Tide
                    ? new Color(0.72f, 0.92f, 1.0f, 1f)
                    : new Color(0.88f, 0.96f, 1.0f, 1f));

            _coreRenderer.enabled = true;
            float coreAlpha = 1f - Mathf.Pow(t, 1.8f);
            float coreScale = _kind == ElementKind.Lightning
                ? Mathf.Lerp(1.15f, 0.85f, t)
                : Mathf.Lerp(0.65f, 1.35f, Mathf.Sqrt(t));
            _coreRenderer.transform.position = Quantize(_origin);
            _coreRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
            _coreRenderer.transform.rotation = _kind == ElementKind.Gale
                ? Quaternion.Euler(0f, 0f, t * 240f)
                : Quaternion.identity;
            _coreRenderer.color = new Color(1f, 1f, 1f, coreAlpha);

            for (int i = 0; i < MoteCount; i++)
            {
                var sr = _moteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                sr.enabled = true;
                Vector2 dir = _moteDirections[i];
                float dist = Mathf.Lerp(0.15f, 1.15f, Mathf.Sqrt(t));
                sr.transform.position = Quantize(new Vector3(_origin.x + dir.x * dist, _origin.y + 0.2f + dir.y * dist, 0f));
                sr.color = new Color(moteTint.r, moteTint.g, moteTint.b, (1f - t) * 0.95f);
            }
        }

        private void HideAllVisuals()
        {
            if (_coreRenderer != null)
            {
                _coreRenderer.enabled = false;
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

        private static Vector3 Quantize(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x / QuantizeStep) * QuantizeStep,
                Mathf.Round(pos.y / QuantizeStep) * QuantizeStep,
                pos.z);
        }
    }
}
