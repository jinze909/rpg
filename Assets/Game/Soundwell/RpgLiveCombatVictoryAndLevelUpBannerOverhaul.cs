using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen combat victory golden crown crest, rising level-up light pillar,
    /// and 8-mote pixel sparkle burst rendered via URP 2D SpriteRenderers.
    /// Automatically triggers when direct Soundwell combat completes, and exposes
    /// explicit triggers for victory/level-up celebrations.
    /// </summary>
    public sealed class RpgLiveCombatVictoryAndLevelUpBannerOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int SparkleCount = 8;
        private const float DefaultDurationSeconds = 2.4f;
        private const int SortingOrderPillar = 148;
        private const int SortingOrderCrown = 152;
        private const int SortingOrderSparkle = 154;

        private static RpgLiveCombatVictoryAndLevelUpBannerOverhaul s_instance;
        private static Texture2D s_crownTexture;
        private static Sprite s_crownSprite;
        private static Texture2D s_pillarTexture;
        private static Sprite s_pillarSprite;
        private static Texture2D s_sparkleTexture;
        private static Sprite s_sparkleSprite;

        private SpriteRenderer _crownRenderer;
        private SpriteRenderer _pillarRenderer;
        private SpriteRenderer[] _sparkleRenderers;
        private Vector2[] _sparkleDirections;
        private float[] _sparklePhaseOffsets;

        private bool _active;
        private bool _isLevelUpStyle;
        private float _elapsed;
        private float _duration = DefaultDurationSeconds;
        private Vector3 _anchorPosition;
        private bool _wasDirectCombatActive;
        private float _pollTimer;

        public static RpgLiveCombatVictoryAndLevelUpBannerOverhaul Instance => s_instance;
        public bool IsCelebrationActive => _active;
        public float CelebrationElapsed => _elapsed;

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

        public static RpgLiveCombatVictoryAndLevelUpBannerOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var existing = FindFirstObjectByType<RpgLiveCombatVictoryAndLevelUpBannerOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveCombatVictoryAndLevelUpBannerOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveCombatVictoryAndLevelUpBannerOverhaul>();
            return s_instance;
        }

        public static Sprite GetOrCreateCrownSprite()
        {
            if (s_crownSprite != null)
            {
                return s_crownSprite;
            }

            const int width = 15;
            const int height = 11;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgVictoryCrownSpriteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(58, 34, 14, 255);
            var goldDark = new Color32(194, 134, 34, 255);
            var goldMid = new Color32(238, 190, 62, 255);
            var goldBright = new Color32(255, 240, 152, 255);
            var gemRuby = new Color32(218, 52, 68, 255);
            var gemSapphire = new Color32(72, 168, 232, 255);

            // 15x11 pixel-art golden crown emblem (top row to bottom row)
            string[] rows =
            {
                ".......o.......",
                "..o...oBo...o..",
                ".oBo.oBMB..oBo.",
                ".oMBoBMGMB.oMo.",
                ".oMMoBMMBBoMMo.",
                "..oMMBMMBMMMo..",
                "..oMDMMRMDDMo..",
                "..oMDSMMMSDMo..",
                "..oDDDDDDDDDo..",
                "...oBBBBBBBo...",
                "....ooooooo...."
            };

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    Color32 col = clear;
                    switch (c)
                    {
                        case 'o': col = outline; break;
                        case 'D': col = goldDark; break;
                        case 'M': col = goldMid; break;
                        case 'B': col = goldBright; break;
                        case 'R': col = gemRuby; break;
                        case 'S': col = gemSapphire; break;
                        case 'G': col = goldBright; break;
                    }
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_crownTexture = tex;
            s_crownSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_crownSprite.name = "RpgVictoryCrownSprite";
            return s_crownSprite;
        }

        public static Sprite GetOrCreatePillarSprite()
        {
            if (s_pillarSprite != null)
            {
                return s_pillarSprite;
            }

            const int width = 10;
            const int height = 28;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgLevelUpPillarSpriteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float verticalFade = 1f - (y / (float)(height - 1));
                float softBottom = Mathf.Clamp01((y + 1) / 3f);
                float alphaProfile = verticalFade * verticalFade * softBottom;

                for (int x = 0; x < width; x++)
                {
                    float distFromCenter = Mathf.Abs(x - 4.5f) / 4.5f;
                    float horiz = Mathf.Clamp01(1f - distFromCenter);
                    float intensity = horiz * alphaProfile;

                    if (intensity <= 0.04f)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col = Color.Lerp(
                        new Color(0.95f, 0.68f, 0.18f, intensity * 0.65f),
                        new Color(1.0f, 0.96f, 0.78f, Mathf.Min(0.88f, intensity * 0.92f)),
                        horiz);
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_pillarTexture = tex;
            s_pillarSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.0f),
                PixelsPerUnit);
            s_pillarSprite.name = "RpgLevelUpPillarSprite";
            return s_pillarSprite;
        }

        public static Sprite GetOrCreateSparkleSprite()
        {
            if (s_sparkleSprite != null)
            {
                return s_sparkleSprite;
            }

            const int size = 5;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RpgVictorySparkleSpriteTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var clear = new Color32(0, 0, 0, 0);
            var warm = new Color32(252, 212, 92, 235);
            var core = new Color32(255, 252, 230, 255);

            string[] rows =
            {
                "..w..",
                "..c..",
                "wcccw",
                "..c..",
                "..w.."
            };

            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                for (int x = 0; x < size; x++)
                {
                    char c = rows[row][x];
                    pixels[y * size + x] = c == 'c' ? core : (c == 'w' ? warm : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            s_sparkleTexture = tex;
            s_sparkleSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_sparkleSprite.name = "RpgVictorySparkleSprite";
            return s_sparkleSprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_crownSprite);
            DestroySafe(ref s_crownTexture);
            DestroySafe(ref s_pillarSprite);
            DestroySafe(ref s_pillarTexture);
            DestroySafe(ref s_sparkleSprite);
            DestroySafe(ref s_sparkleTexture);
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
            _wasDirectCombatActive = false;
            _pollTimer = 0f;
            StopCelebration();
        }

        private void EnsurePoolInitialized()
        {
            if (_crownRenderer != null && _pillarRenderer != null && _sparkleRenderers != null)
            {
                return;
            }

            var pillarGo = new GameObject("VictoryLightPillar");
            pillarGo.transform.SetParent(transform, false);
            _pillarRenderer = pillarGo.AddComponent<SpriteRenderer>();
            _pillarRenderer.sprite = GetOrCreatePillarSprite();
            _pillarRenderer.sortingOrder = SortingOrderPillar;

            var crownGo = new GameObject("VictoryCrownCrest");
            crownGo.transform.SetParent(transform, false);
            _crownRenderer = crownGo.AddComponent<SpriteRenderer>();
            _crownRenderer.sprite = GetOrCreateCrownSprite();
            _crownRenderer.sortingOrder = SortingOrderCrown;

            _sparkleRenderers = new SpriteRenderer[SparkleCount];
            _sparkleDirections = new Vector2[SparkleCount];
            _sparklePhaseOffsets = new float[SparkleCount];

            var sparkleSprite = GetOrCreateSparkleSprite();
            for (int i = 0; i < SparkleCount; i++)
            {
                var spGo = new GameObject($"VictorySparkle_{i}");
                spGo.transform.SetParent(transform, false);
                var sr = spGo.AddComponent<SpriteRenderer>();
                sr.sprite = sparkleSprite;
                sr.sortingOrder = SortingOrderSparkle;
                _sparkleRenderers[i] = sr;

                float angle = (i / (float)SparkleCount) * Mathf.PI * 2f + 0.25f;
                _sparkleDirections[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.65f + 0.55f);
                _sparklePhaseOffsets[i] = i * 0.14f;
            }
        }

        public void TriggerVictoryCelebration(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds)
        {
            StartCelebration(worldPosition, isLevelUp: false, durationSeconds);
        }

        public void TriggerLevelUpBurst(Vector3 worldPosition, float durationSeconds = DefaultDurationSeconds)
        {
            StartCelebration(worldPosition, isLevelUp: true, durationSeconds);
        }

        public void StopCelebration()
        {
            _active = false;
            _elapsed = 0f;
            HideAllVisuals();
        }

        private void StartCelebration(Vector3 worldPosition, bool isLevelUp, float durationSeconds)
        {
            EnsurePoolInitialized();
            _anchorPosition = worldPosition;
            _isLevelUpStyle = isLevelUp;
            _duration = Mathf.Max(0.4f, durationSeconds);
            _elapsed = 0f;
            _active = true;
            ApplyFrame(0f);
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                PollDirectCombatCompletion(Time.unscaledDeltaTime);
            }

            if (_active)
            {
                AdvanceCelebration(Time.unscaledDeltaTime);
            }
        }

        public void AdvanceCelebration(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float normalized = _elapsed / _duration;
            if (normalized >= 1f)
            {
                StopCelebration();
                return;
            }

            ApplyFrame(normalized);
        }

        private void PollDirectCombatCompletion(float deltaTime)
        {
            _pollTimer -= deltaTime;
            if (_pollTimer > 0f)
            {
                return;
            }

            _pollTimer = 0.12f;

            var mover = FindFirstObjectByType<PartyMovement2D>();
            var trial = mover != null ? FindFirstObjectByType<TrialFlowController>() : null;
            bool validPair = mover != null && trial != null && trial.gameObject.scene == mover.gameObject.scene;

            if (!validPair)
            {
                _wasDirectCombatActive = false;
                return;
            }

            bool directBattleActive = trial.DirectCombatStarted && !trial.DirectCombatComplete;
            if (_wasDirectCombatActive && trial.DirectCombatComplete)
            {
                _wasDirectCombatActive = false;
                TriggerVictoryCelebration(mover.transform.position);
                return;
            }

            _wasDirectCombatActive = directBattleActive;
        }

        private void ApplyFrame(float t)
        {
            if (_crownRenderer == null || _pillarRenderer == null || _sparkleRenderers == null)
            {
                return;
            }

            float fadeIn = Mathf.Clamp01(t / 0.14f);
            float fadeOut = Mathf.Clamp01((1f - t) / 0.28f);
            float alpha = fadeIn * fadeOut;

            // Rising golden light pillar anchored at character feet
            _pillarRenderer.enabled = true;
            float pillarRise = Mathf.SmoothStep(0.35f, _isLevelUpStyle ? 1.55f : 1.2f, Mathf.Clamp01(t * 1.45f));
            float pillarWidth = Mathf.Lerp(1.15f, 0.72f, t);
            _pillarRenderer.transform.position = Quantize(new Vector3(_anchorPosition.x, _anchorPosition.y - 0.15f, 0f));
            _pillarRenderer.transform.localScale = new Vector3(pillarWidth, pillarRise, 1f);
            _pillarRenderer.color = _isLevelUpStyle
                ? new Color(1.0f, 0.94f, 0.62f, alpha * 0.85f)
                : new Color(1.0f, 0.86f, 0.45f, alpha * 0.68f);

            // Floating golden laurel crown emblem above character head
            _crownRenderer.enabled = true;
            float riseOffset = Mathf.SmoothStep(0.75f, 1.32f, Mathf.Clamp01(t * 2.2f));
            float bobOffset = Mathf.Sin(t * Mathf.PI * 4f) * 0.06f;
            _crownRenderer.transform.position = Quantize(new Vector3(_anchorPosition.x, _anchorPosition.y + riseOffset + bobOffset, 0f));
            float crownScale = Mathf.Lerp(0.75f, 1.05f, Mathf.Clamp01(t * 3.5f));
            _crownRenderer.transform.localScale = new Vector3(crownScale, crownScale, 1f);
            _crownRenderer.color = new Color(1f, 1f, 1f, alpha);

            // 8-mote radiating golden pixel sparkles
            for (int i = 0; i < SparkleCount; i++)
            {
                var sr = _sparkleRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float localT = Mathf.Clamp01((t - _sparklePhaseOffsets[i] * 0.25f) / 0.85f);
                if (localT <= 0f || localT >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }

                sr.enabled = true;
                Vector2 dir = _sparkleDirections[i];
                float radius = Mathf.SmoothStep(0.18f, _isLevelUpStyle ? 1.35f : 1.05f, localT);
                float lift = localT * 0.65f;
                Vector3 pos = new Vector3(
                    _anchorPosition.x + dir.x * radius,
                    _anchorPosition.y + 0.55f + dir.y * radius * 0.65f + lift,
                    0f);
                sr.transform.position = Quantize(pos);

                float twinkle = 0.65f + 0.35f * Mathf.Sin((t * 16f) + i * 1.1f);
                float sparkleAlpha = Mathf.Sin(localT * Mathf.PI) * twinkle;
                sr.color = new Color(1f, 0.96f, 0.78f, sparkleAlpha);
            }
        }

        private void HideAllVisuals()
        {
            if (_crownRenderer != null)
            {
                _crownRenderer.enabled = false;
            }

            if (_pillarRenderer != null)
            {
                _pillarRenderer.enabled = false;
            }

            if (_sparkleRenderers != null)
            {
                for (int i = 0; i < _sparkleRenderers.Length; i++)
                {
                    if (_sparkleRenderers[i] != null)
                    {
                        _sparkleRenderers[i].enabled = false;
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
