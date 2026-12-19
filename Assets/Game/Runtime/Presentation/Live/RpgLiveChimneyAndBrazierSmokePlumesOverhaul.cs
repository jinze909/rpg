using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live on-screen world-space pixel smoke plumes for town chimneys, hearths,
    /// smithies, kilns, campfires, and harbor braziers. Renders pooled, pixel-quantized
    /// URP 2D SpriteRenderer puffs drifting upward in coastal breeze and pauses cleanly
    /// during direct EchoWell combat.
    /// </summary>
    public sealed class RpgLiveChimneyAndBrazierSmokePlumesOverhaul : MonoBehaviour
    {
        private const float PixelsPerUnit = 16f;
        private const float QuantizeStep = 1f / PixelsPerUnit;
        private const int MaxEmitters = 16;
        private const int PuffsPerEmitter = 3;
        private const int SortingOrderSmoke = 112;
        private const float CycleDurationSeconds = 3.2f;

        private static readonly string[] SmokeKeywords =
        {
            "chimney",
            "hearth",
            "brazier",
            "campfire",
            "smithy",
            "forge",
            "kiln",
            "cookfire",
            "stove",
            "smokestack"
        };

        private static RpgLiveChimneyAndBrazierSmokePlumesOverhaul s_instance;
        private static Texture2D s_largePuffTexture;
        private static Sprite s_largePuffSprite;
        private static Texture2D s_smallPuffTexture;
        private static Sprite s_smallPuffSprite;

        private sealed class EmitterSlot
        {
            public Transform Source;
            public Renderer ScannedRenderer;
            public bool IsScanned;
            public Vector3 Offset;
            public float PhaseSeed;
            public SpriteRenderer[] Puffs;
        }

        private readonly List<EmitterSlot> _emitters = new List<EmitterSlot>(MaxEmitters);
        private readonly HashSet<Transform> _trackedSources = new HashSet<Transform>();
        private float _elapsed;
        private float _scanTimer;
        private float _combatPollTimer;
        private bool _combatPaused;

        public static RpgLiveChimneyAndBrazierSmokePlumesOverhaul Instance => s_instance;
        public int ActiveEmitterCount => _emitters.Count;
        public bool IsCombatPaused => _combatPaused;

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

        public static RpgLiveChimneyAndBrazierSmokePlumesOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            if (!RpgLazyEffectHost.CanCreate)
            {
                return null;
            }

            var existing = FindFirstObjectByType<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("RpgLiveChimneyAndBrazierSmokePlumesOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>();
            return s_instance;
        }

        public static bool MatchesSmokeSourceName(string objectName)
        {
            // Stage props spawn a separate animated flame beside each brazier body.
            // Only the body owns smoke; accepting the overlay doubles the same plume.
            if (string.IsNullOrEmpty(objectName) ||
                objectName.EndsWith(" brazier flame", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            for (int i = 0; i < SmokeKeywords.Length; i++)
            {
                if (objectName.IndexOf(SmokeKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static Sprite GetOrCreateLargePuffSprite()
        {
            if (s_largePuffSprite != null)
            {
                return s_largePuffSprite;
            }

            const int width = 9;
            const int height = 7;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgSmokePuffLargeTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..lllll..",
                ".lllllll.",
                "lllmmllll",
                "llmmmmlll",
                "llmmmmmml",
                ".lmmmmml.",
                "..mmmmm.."
            };

            FillPuffTexture(tex, rows, width, height);
            s_largePuffTexture = tex;
            s_largePuffSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_largePuffSprite.name = "RpgSmokePuffLargeSprite";
            return s_largePuffSprite;
        }

        public static Sprite GetOrCreateSmallPuffSprite()
        {
            if (s_smallPuffSprite != null)
            {
                return s_smallPuffSprite;
            }

            const int width = 7;
            const int height = 5;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RpgSmokePuffSmallTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            string[] rows =
            {
                "..lll..",
                ".lllll.",
                "llmmmml",
                ".lmmml.",
                "..mmm.."
            };

            FillPuffTexture(tex, rows, width, height);
            s_smallPuffTexture = tex;
            s_smallPuffSprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            s_smallPuffSprite.name = "RpgSmokePuffSmallSprite";
            return s_smallPuffSprite;
        }

        private static void FillPuffTexture(Texture2D tex, string[] rows, int width, int height)
        {
            var clear = new Color32(0, 0, 0, 0);
            var light = new Color32(236, 230, 218, 220);
            var mid = new Color32(188, 180, 168, 195);

            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                string line = rows[row];
                for (int x = 0; x < width; x++)
                {
                    char c = x < line.Length ? line[x] : '.';
                    pixels[y * width + x] = c == 'l' ? light : (c == 'm' ? mid : clear);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySafe(ref s_largePuffSprite);
            DestroySafe(ref s_largePuffTexture);
            DestroySafe(ref s_smallPuffSprite);
            DestroySafe(ref s_smallPuffTexture);
        }

        private static void DestroySafe<T>(ref T obj) where T : UnityEngine.Object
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
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            s_instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ClearEmitters();
            if (s_instance == this)
            {
                s_instance = null;
                ReleaseCachedSprites();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearEmitters();
            _scanTimer = 0.25f;
            _combatPollTimer = 0f;
            _combatPaused = false;
        }

        public bool RegisterEmitter(Transform source, Vector3 localOffset)
        {
            return RegisterEmitter(source, localOffset, null);
        }

        private bool RegisterEmitter(Transform source, Vector3 localOffset, Renderer scannedRenderer)
        {
            if (source == null || _emitters.Count >= MaxEmitters)
            {
                return false;
            }

            // Track the Transform itself; a hash is only a visual phase seed.
            if (!_trackedSources.Add(source))
                return false;

            var slot = new EmitterSlot
            {
                Source = source,
                ScannedRenderer = scannedRenderer,
                IsScanned = scannedRenderer != null,
                Offset = localOffset,
                PhaseSeed = Mathf.Abs(source.GetHashCode() % 97) * 0.13f,
                Puffs = new SpriteRenderer[PuffsPerEmitter]
            };

            var large = GetOrCreateLargePuffSprite();
            var small = GetOrCreateSmallPuffSprite();

            for (int i = 0; i < PuffsPerEmitter; i++)
            {
                var puffGo = new GameObject($"SmokePlumePuff_{_emitters.Count}_{i}");
                puffGo.transform.SetParent(transform, false);
                var sr = puffGo.AddComponent<SpriteRenderer>();
                sr.sprite = (i % 2 == 0) ? large : small;
                sr.sortingOrder = SortingOrderSmoke;
                sr.enabled = false;
                slot.Puffs[i] = sr;
            }

            _emitters.Add(slot);
            return true;
        }

        public void SetCombatPaused(bool paused)
        {
            if (_combatPaused == paused)
            {
                return;
            }

            _combatPaused = paused;
            if (_combatPaused)
            {
                HideAllPuffs();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            // No plumes over the title menu, subtitle or buttons.
            if (Application.isPlaying && RpgTitleEntrance.AnyTitleMenuVisible)
            {
                HideAllPuffs();
                return;
            }

            if (Application.isPlaying)
            {
                PollCombatState(dt);
                _scanTimer -= dt;
                if (_scanTimer <= 0f)
                {
                    _scanTimer = 2.0f;
                    ScanSceneForSmokeSources();
                }
            }

            AdvancePlumes(dt);
        }

        private void PollCombatState(float dt)
        {
            _combatPollTimer -= dt;
            if (_combatPollTimer > 0f)
            {
                return;
            }

            _combatPollTimer = 0.2f;
            var mover = FindFirstObjectByType<PartyMovement2D>();
            var trial = mover != null ? FindFirstObjectByType<TrialFlowController>() : null;
            bool directBattleActive = trial != null
                && mover != null
                && trial.gameObject.scene == mover.gameObject.scene
                && trial.DirectCombatStarted
                && !trial.DirectCombatComplete;

            SetCombatPaused(directBattleActive);
        }

        public static bool IsSmokeSourceRenderer(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.transform is RectTransform || !MatchesSmokeSourceName(renderer.gameObject.name))
            {
                return false;
            }

            // Generated fire and smoke renderers are presentation, not authored
            // sources. Their names also match the hearth/campfire/forge keywords.
            return renderer.GetComponentInParent<RpgLiveChimneyAndBrazierSmokePlumesOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveCampfireEmberZoneAnimator>(true) == null &&
                renderer.GetComponentInParent<RpgLiveCampfireEmberSmokeOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveTavernHearthFireflyMoteOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveBakeryChimneySmokeOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveMineCampBrazierEmberGlowOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveForgeAnvilSparkShowerOverhaul>(true) == null &&
                renderer.GetComponentInParent<RpgLiveCombatAmberAnvilSlamOverhaul>(true) == null;
        }

        public bool RegisterSmokeSource(Renderer renderer)
        {
            if (!IsSmokeSourceRenderer(renderer))
            {
                return false;
            }

            return RegisterEmitter(renderer.transform, Vector3.zero, renderer);
        }

        private void ScanSceneForSmokeSources()
        {
            PruneInvalidEmitters();
            if (_emitters.Count >= MaxEmitters)
            {
                return;
            }

            var renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length && _emitters.Count < MaxEmitters; i++)
            {
                RegisterSmokeSource(renderers[i]);
            }
        }

        public void AdvancePlumes(float deltaTime)
        {
            _elapsed += Mathf.Max(0f, deltaTime);
            PruneInvalidEmitters();

            if (_combatPaused)
            {
                HideAllPuffs();
                return;
            }

            for (int e = _emitters.Count - 1; e >= 0; e--)
            {
                var slot = _emitters[e];
                bool sourceActive = slot.Source.gameObject.activeInHierarchy;
                // Authored stage sprites use a feet/bottom pivot, not their bounds center.
                // Re-read world bounds so a moved, scaled or animated prop keeps its plume
                // above the visible roof. Explicit transform emitters retain their offset.
                Vector3 basePos = slot.Source.position + slot.Offset;
                if (slot.IsScanned)
                {
                    Bounds bounds = slot.ScannedRenderer.bounds;
                    basePos.x = bounds.center.x;
                    basePos.y = bounds.max.y;
                }

                for (int i = 0; i < slot.Puffs.Length; i++)
                {
                    var sr = slot.Puffs[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    if (!sourceActive)
                    {
                        sr.enabled = false;
                        continue;
                    }

                    float cycle = ((_elapsed + slot.PhaseSeed) / CycleDurationSeconds + (i / (float)PuffsPerEmitter)) % 1f;
                    float rise = cycle * 1.35f;
                    float breezeDrift = cycle * 0.42f + Mathf.Sin((_elapsed * 1.4f) + slot.PhaseSeed + i * 1.7f) * 0.09f;

                    sr.enabled = true;
                    sr.transform.position = Quantize(new Vector3(basePos.x + breezeDrift, basePos.y + rise, 0f));

                    float scale = Mathf.Lerp(0.65f, 1.35f, cycle);
                    sr.transform.localScale = new Vector3(scale, scale, 1f);

                    float fadeIn = Mathf.Clamp01(cycle / 0.18f);
                    float fadeOut = Mathf.Clamp01((1f - cycle) / 0.35f);
                    float alpha = fadeIn * fadeOut * 0.56f;
                    sr.color = new Color(0.94f, 0.92f, 0.88f, alpha);
                }
            }
        }

        private void PruneInvalidEmitters()
        {
            for (int e = _emitters.Count - 1; e >= 0; e--)
            {
                var slot = _emitters[e];
                // Explicit transform emitters may be temporarily inactive. Scanned
                // props must still have a visible renderer to own a smoke slot.
                bool invalid = slot.Source == null || (slot.IsScanned &&
                    (slot.ScannedRenderer == null || !slot.ScannedRenderer.enabled ||
                     !slot.Source.gameObject.activeInHierarchy));
                if (!invalid)
                {
                    continue;
                }

                _trackedSources.Remove(slot.Source);
                DestroySlotPuffs(slot);
                _emitters.RemoveAt(e);
            }
        }

        private void HideAllPuffs()
        {
            for (int e = 0; e < _emitters.Count; e++)
            {
                var puffs = _emitters[e].Puffs;
                if (puffs == null)
                {
                    continue;
                }

                for (int i = 0; i < puffs.Length; i++)
                {
                    if (puffs[i] != null)
                    {
                        puffs[i].enabled = false;
                    }
                }
            }
        }

        private void ClearEmitters()
        {
            for (int i = 0; i < _emitters.Count; i++)
            {
                DestroySlotPuffs(_emitters[i]);
            }

            _emitters.Clear();
            _trackedSources.Clear();
        }

        private static void DestroySlotPuffs(EmitterSlot slot)
        {
            if (slot == null || slot.Puffs == null)
            {
                return;
            }

            for (int i = 0; i < slot.Puffs.Length; i++)
            {
                if (slot.Puffs[i] != null)
                {
                    slot.Puffs[i].enabled = false;
                    var go = slot.Puffs[i].gameObject;
                    if (Application.isPlaying)
                    {
                        Destroy(go);
                    }
                    else
                    {
                        DestroyImmediate(go);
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
