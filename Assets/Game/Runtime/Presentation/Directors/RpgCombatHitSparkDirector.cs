using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum CombatHitSparkKind
    {
        Hit,
        Critical,
        GuardParry,
        Resonance
    }

    /// <summary>
    /// Non-blocking pooled 2D pixel-art combat impact starburst and radial spark particle director.
    /// Renders crisp point-filtered starburst flashes and flying pixel sparks at normalized screen
    /// coordinates for hits, crits, guard parries, and EchoWell resonance bursts, staying completely
    /// inactive when idle and cleaning up automatically when combat ends.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgCombatHitSparkDirector : MonoBehaviour
    {
        public const int MaxPooledSparks = 24;
        private const int SparkSortingOrder = 182;
        private const float ContextPollInterval = 0.35f;
        private const float FlashDuration = 0.16f;
        private const float SparkLifetime = 0.34f;
        private const float SparkGravityPx = 220f;

        private sealed class SparkParticle
        {
            public GameObject Root;
            public RectTransform Rect;
            public RawImage Image;
            public bool Active;
            public float Age;
            public float Lifetime;
            public Vector2 Position;
            public Vector2 Velocity;
            public Color BaseColor;
            public float StartSize;
        }

        private static RpgCombatHitSparkDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RawImage _flashImage;
        private RectTransform _flashRect;
        private Texture2D _starburstTexture;
        private Texture2D _pixelDotTexture;
        private readonly List<SparkParticle> _pool = new List<SparkParticle>(MaxPooledSparks);

        private float _flashAge;
        private float _flashDuration;
        private float _flashStartSize;
        private Color _flashColor = Color.white;
        private bool _flashActive;
        private int _activeSparkCount;
        private float _pollTimer;

        public static RpgCombatHitSparkDirector Instance
        {
            get
            {
                if (_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return _instance;
            }
        }
        public Canvas SparkCanvas => _canvas;
        public Texture2D StarburstTexture => _starburstTexture;
        public Texture2D PixelDotTexture => _pixelDotTexture;
        public int ActiveSparkCount => _activeSparkCount;
        public bool IsFlashActive => _flashActive;
        public bool IsOverlayActive => _canvasRoot != null && _canvasRoot.activeSelf;

        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgCombatHitSparkDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgCombatHitSparkDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupVisuals();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (!_flashActive && _activeSparkCount == 0)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = ContextPollInterval;
                if (!IsBattleActive())
                {
                    ClearBursts();
                    return;
                }
            }

            StepBursts(dt);
        }

        /// <summary>
        /// Triggers a pixel-art starburst and radial spark burst at normalized viewport coordinates (0..1).
        /// </summary>
        public void TriggerBurst(
            CombatHitSparkKind kind,
            Vector2 normalizedViewportPos,
            float viewportWidth = 1280f,
            float viewportHeight = 720f)
        {
            EnsureVisualsBuilt();

            float safeW = Mathf.Clamp(SanitizeFinite(viewportWidth, 1280f), 160f, 8192f);
            float safeH = Mathf.Clamp(SanitizeFinite(viewportHeight, 720f), 160f, 8192f);
            float nx = Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.x, 0.5f));
            float ny = Mathf.Clamp01(SanitizeFinite(normalizedViewportPos.y, 0.5f));

            Vector2 origin = new Vector2((nx - 0.5f) * safeW, (ny - 0.5f) * safeH);
            ResolveBurstStyle(kind, out Color primary, out Color secondary, out int sparkCount, out float flashSize, out float speedScale);

            _flashActive = true;
            _flashAge = 0f;
            _flashDuration = FlashDuration;
            _flashStartSize = flashSize;
            _flashColor = primary;
            _flashRect.anchoredPosition = origin;
            _flashRect.sizeDelta = new Vector2(flashSize, flashSize);
            _flashImage.color = primary;
            _flashImage.gameObject.SetActive(true);

            int spawned = 0;
            for (int i = 0; i < _pool.Count && spawned < sparkCount; i++)
            {
                SparkParticle p = _pool[i];
                if (p.Active)
                {
                    continue;
                }

                float angle = (Mathf.PI * 2f * spawned / sparkCount) + (spawned % 2 == 0 ? 0.18f : -0.14f);
                float speed = (88f + ((spawned % 3) * 34f)) * speedScale;
                p.Active = true;
                p.Age = 0f;
                p.Lifetime = SparkLifetime * (0.85f + ((spawned % 3) * 0.12f));
                p.Position = origin;
                p.Velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed + 36f);
                p.BaseColor = spawned % 2 == 0 ? primary : secondary;
                p.StartSize = kind == CombatHitSparkKind.Critical ? 6f : 4f;

                p.Rect.anchoredPosition = origin;
                p.Rect.sizeDelta = new Vector2(p.StartSize, p.StartSize);
                p.Image.color = p.BaseColor;
                p.Root.SetActive(true);

                spawned++;
            }

            RecountActiveSparks();
            _pollTimer = ContextPollInterval;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }
        }

        /// <summary>Show an impact only for an on-camera, observed loss of real health.</summary>
        public bool TryTriggerHealthLoss(int before, int after, Camera view, Vector3 worldPosition)
        {
            if (after >= before || view == null)
                return false;

            Vector3 point = view.WorldToViewportPoint(worldPosition);
            if (!(point.z > 0f && point.x >= 0f && point.x <= 1f &&
                point.y >= 0f && point.y <= 1f))
                return false;

            Rect viewport = view.rect;
            var anchor = new Vector2(viewport.x + point.x * viewport.width,
                viewport.y + point.y * viewport.height);
            TriggerBurst(CombatHitSparkKind.Hit, anchor, Screen.width, Screen.height);
            return true;
        }

        public void StepBursts(float deltaTime)
        {
            if (_canvasRoot == null)
            {
                return;
            }

            float dt = Mathf.Clamp(SanitizeFinite(deltaTime, 0f), 0f, 0.25f);

            if (_flashActive)
            {
                _flashAge += dt;
                if (_flashAge >= _flashDuration)
                {
                    _flashActive = false;
                    if (_flashImage != null)
                    {
                        _flashImage.gameObject.SetActive(false);
                    }
                }
                else if (_flashImage != null && _flashRect != null)
                {
                    float t = Mathf.Clamp01(_flashAge / _flashDuration);
                    float scale = Mathf.Lerp(0.65f, 1.35f, t);
                    _flashRect.sizeDelta = new Vector2(_flashStartSize * scale, _flashStartSize * scale);
                    Color c = _flashColor;
                    c.a = 1f - (t * t);
                    _flashImage.color = c;
                }
            }

            int activeCount = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                SparkParticle p = _pool[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    p.Root.SetActive(false);
                    continue;
                }

                p.Velocity.y -= SparkGravityPx * dt;
                p.Position += p.Velocity * dt;
                float t = Mathf.Clamp01(p.Age / p.Lifetime);
                float size = Mathf.Max(2f, p.StartSize * (1f - (0.55f * t)));

                p.Rect.anchoredPosition = p.Position;
                p.Rect.sizeDelta = new Vector2(size, size);
                Color c = p.BaseColor;
                c.a = 1f - t;
                p.Image.color = c;
                activeCount++;
            }

            _activeSparkCount = activeCount;
            if (!_flashActive && _activeSparkCount == 0 && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void ClearBursts()
        {
            _flashActive = false;
            if (_flashImage != null)
            {
                _flashImage.gameObject.SetActive(false);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].Active = false;
                if (_pool[i].Root != null)
                {
                    _pool[i].Root.SetActive(false);
                }
            }

            _activeSparkCount = 0;
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void CleanupVisuals()
        {
            _flashActive = false;
            _activeSparkCount = 0;
            _pool.Clear();

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _canvasRect = null;
                _flashImage = null;
                _flashRect = null;
            }

            if (_starburstTexture != null)
            {
                DestroySafe(_starburstTexture);
                _starburstTexture = null;
            }

            if (_pixelDotTexture != null)
            {
                DestroySafe(_pixelDotTexture);
                _pixelDotTexture = null;
            }
        }

        public static void ResolveBurstStyle(
            CombatHitSparkKind kind,
            out Color primaryColor,
            out Color secondaryColor,
            out int sparkCount,
            out float flashSize,
            out float speedScale)
        {
            switch (kind)
            {
                case CombatHitSparkKind.Critical:
                    primaryColor = new Color(1.00f, 0.86f, 0.36f, 1f);
                    secondaryColor = new Color(0.98f, 0.38f, 0.30f, 1f);
                    sparkCount = 12;
                    flashSize = 40f;
                    speedScale = 1.35f;
                    break;

                case CombatHitSparkKind.GuardParry:
                    primaryColor = new Color(0.76f, 0.90f, 1.00f, 1f);
                    secondaryColor = new Color(0.96f, 0.96f, 0.98f, 1f);
                    sparkCount = 8;
                    flashSize = 30f;
                    speedScale = 1.10f;
                    break;

                case CombatHitSparkKind.Resonance:
                    primaryColor = new Color(0.36f, 0.88f, 0.92f, 1f);
                    secondaryColor = new Color(0.84f, 0.96f, 0.88f, 1f);
                    sparkCount = 10;
                    flashSize = 36f;
                    speedScale = 1.15f;
                    break;

                default:
                    primaryColor = new Color(0.98f, 0.82f, 0.42f, 1f);
                    secondaryColor = new Color(0.96f, 0.94f, 0.84f, 1f);
                    sparkCount = 6;
                    flashSize = 26f;
                    speedScale = 0.95f;
                    break;
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _starburstTexture = BuildStarburstTexture();
            _pixelDotTexture = BuildPixelDotTexture();

            _canvasRoot = new GameObject("CombatHitSparkCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = SparkSortingOrder;
            _canvas.pixelPerfect = true;

            _canvasRect = _canvasRoot.GetComponent<RectTransform>();

            var flashGo = new GameObject("StarburstFlash", typeof(RectTransform), typeof(RawImage));
            flashGo.transform.SetParent(_canvasRoot.transform, false);
            _flashRect = flashGo.GetComponent<RectTransform>();
            _flashRect.anchorMin = new Vector2(0.5f, 0.5f);
            _flashRect.anchorMax = new Vector2(0.5f, 0.5f);
            _flashRect.pivot = new Vector2(0.5f, 0.5f);
            _flashImage = flashGo.GetComponent<RawImage>();
            _flashImage.texture = _starburstTexture;
            _flashImage.raycastTarget = false;
            flashGo.SetActive(false);

            _pool.Clear();
            for (int i = 0; i < MaxPooledSparks; i++)
            {
                var sparkGo = new GameObject("HitSpark_" + i, typeof(RectTransform), typeof(RawImage));
                sparkGo.transform.SetParent(_canvasRoot.transform, false);
                var rect = sparkGo.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                var img = sparkGo.GetComponent<RawImage>();
                img.texture = _pixelDotTexture;
                img.raycastTarget = false;
                sparkGo.SetActive(false);

                _pool.Add(new SparkParticle
                {
                    Root = sparkGo,
                    Rect = rect,
                    Image = img,
                    Active = false
                });
            }

            _canvasRoot.SetActive(false);
        }

        private void RecountActiveSparks()
        {
            int count = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].Active)
                {
                    count++;
                }
            }

            _activeSparkCount = count;
        }

        private static Texture2D BuildStarburstTexture()
        {
            string[] rows =
            {
                "....#....",
                ".#..#..#.",
                "..#oOo#..",
                "...OOO...",
                "##OOOOO##",
                "...OOO...",
                "..#oOo#..",
                ".#..#..#.",
                "....#...."
            };

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgCombatHitStarburst",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color edge = new Color(1f, 0.95f, 0.85f, 0.72f);
            Color mid = new Color(1f, 0.98f, 0.92f, 0.92f);
            Color core = Color.white;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[size - 1 - y];
                for (int x = 0; x < size; x++)
                {
                    char c = row[x];
                    pixels[y * size + x] = c == 'O' ? core : (c == 'o' ? mid : (c == '#' ? edge : clear));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelDotTexture()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "RpgCombatHitSparkDot",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static bool IsBattleActive()
        {
            foreach (OrkRoleEncounter encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>())
            {
                if (encounter != null && encounter.isActiveAndEnabled && encounter.IsActive)
                {
                    return true;
                }
            }

            foreach (WhitewaterDefenseEncounter encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>())
            {
                if (encounter == null || !encounter.isActiveAndEnabled || !encounter.IsActive)
                {
                    continue;
                }

                OrkPartyBridge party = encounter.GetComponent<OrkPartyBridge>();
                if (party != null && party.BattleInProgress)
                {
                    return true;
                }
            }

            return false;
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
