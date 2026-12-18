using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveTargetReticleTone
    {
        HostileAmberCrimson = 0,
        AllyEmerald = 1,
    }

    /// <summary>
    /// Live 2D pixel-art combat turn-aura ground halo (under the acting combatant) and
    /// pulsing 4-corner bracket target reticle (around the selected combat target).
    /// Pure URP 2D SpriteRenderer (zero IMGUI), completely hidden outside bound combat turns,
    /// and automatically clears on scene load or target destruction.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatTurnAuraAndTargetReticleOverhaul : MonoBehaviour
    {
        private static readonly Color TurnAuraGold = new Color(0.98f, 0.84f, 0.36f, 0.88f);
        private static readonly Color HostileReticleColor = new Color(1.00f, 0.42f, 0.28f, 0.96f);
        private static readonly Color AllyReticleColor = new Color(0.42f, 0.96f, 0.66f, 0.96f);

        private static RpgLiveCombatTurnAuraAndTargetReticleOverhaul activeInstance;
        private static Sprite cachedAuraSprite;
        private static Sprite cachedReticleSprite;

        private SpriteRenderer auraRenderer;
        private SpriteRenderer reticleRenderer;
        private Transform activeActorTarget;
        private Transform selectedTarget;
        private RpgLiveTargetReticleTone reticleTone = RpgLiveTargetReticleTone.HostileAmberCrimson;
        private bool visualsInitialized;
        private float elapsed;

        public bool IsAuraVisible => auraRenderer != null && auraRenderer.enabled;
        public bool IsReticleVisible => reticleRenderer != null && reticleRenderer.enabled;
        public Transform ActiveActorTarget => activeActorTarget;
        public Transform SelectedTarget => selectedTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedAuraSprite = null;
            cachedReticleSprite = null;
        }

        public static RpgLiveCombatTurnAuraAndTargetReticleOverhaul Instance
        {
            get
            {
                if (activeInstance == null && RpgLazyEffectHost.CanCreate)
                {
                    EnsureRuntimeInstance();
                }

                return activeInstance;
            }
        }

        private static void EnsureRuntimeInstance()
        {
            if (activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCombatTurnAuraAndTargetReticleOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCombatTurnAuraAndTargetReticleOverhaul>();
        }

        public static void SetActiveTurnActor(Transform actorTransform)
        {
            // Clearing (null) never creates the host; binding a real actor does.
            var instance = actorTransform != null ? Instance : activeInstance;
            if (instance != null)
                instance.BindActiveTurnActor(actorTransform);
        }

        public static void SetSelectedTarget(Transform targetTransform, RpgLiveTargetReticleTone tone = RpgLiveTargetReticleTone.HostileAmberCrimson)
        {
            var instance = targetTransform != null ? Instance : activeInstance;
            if (instance != null)
                instance.BindSelectedTarget(targetTransform, tone);
        }

        public static void ClearCombatIndicators()
        {
            if (activeInstance != null)
                activeInstance.ClearAll();
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            activeInstance = this;
            EnsureVisualHierarchy();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            ClearAll();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearAll();
        }

        private void LateUpdate()
        {
            if (activeActorTarget == null && selectedTarget == null && !IsAuraVisible && !IsReticleVisible)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            StepIndicators(dt);
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;

            var auraGo = new GameObject("CombatTurnAuraRing", typeof(SpriteRenderer));
            auraGo.transform.SetParent(transform, false);
            auraRenderer = auraGo.GetComponent<SpriteRenderer>();
            auraRenderer.sprite = GetOrCreateAuraSprite();
            auraRenderer.color = TurnAuraGold;
            auraRenderer.sortingOrder = 4;
            auraRenderer.enabled = false;

            var reticleGo = new GameObject("CombatTargetReticle", typeof(SpriteRenderer));
            reticleGo.transform.SetParent(transform, false);
            reticleRenderer = reticleGo.GetComponent<SpriteRenderer>();
            reticleRenderer.sprite = GetOrCreateReticleSprite();
            reticleRenderer.color = HostileReticleColor;
            reticleRenderer.sortingOrder = 32;
            reticleRenderer.enabled = false;
        }

        public void BindActiveTurnActor(Transform actorTransform)
        {
            EnsureVisualHierarchy();
            activeActorTarget = actorTransform;
            StepIndicators(0f);
        }

        public void BindSelectedTarget(Transform targetTransform, RpgLiveTargetReticleTone tone)
        {
            EnsureVisualHierarchy();
            selectedTarget = targetTransform;
            reticleTone = tone;
            StepIndicators(0f);
        }

        public void ClearAll()
        {
            activeActorTarget = null;
            selectedTarget = null;
            if (auraRenderer != null)
                auraRenderer.enabled = false;
            if (reticleRenderer != null)
                reticleRenderer.enabled = false;
        }

        public void StepIndicators(float deltaTime)
        {
            EnsureVisualHierarchy();

            if (deltaTime > 0f)
                elapsed += deltaTime;

            if (activeActorTarget != null)
            {
                SpriteRenderer actorSr = activeActorTarget.GetComponentInChildren<SpriteRenderer>(false);
                float footY = actorSr != null && actorSr.sprite != null
                    ? actorSr.bounds.min.y + 0.04f
                    : activeActorTarget.position.y - 0.35f;

                auraRenderer.transform.position = new Vector3(activeActorTarget.position.x, footY, activeActorTarget.position.z);
                float auraScale = EvaluateAuraPulseScale(elapsed);
                auraRenderer.transform.localScale = new Vector3(auraScale, auraScale, 1f);
                auraRenderer.sortingLayerID = actorSr != null ? actorSr.sortingLayerID : 0;
                auraRenderer.sortingOrder = actorSr != null ? actorSr.sortingOrder - 1 : 4;

                Color c = TurnAuraGold;
                c.a = TurnAuraGold.a * (0.80f + 0.20f * Mathf.Sin(elapsed * 4.2f));
                auraRenderer.color = c;
                auraRenderer.enabled = true;
            }
            else if (auraRenderer != null && auraRenderer.enabled)
            {
                auraRenderer.enabled = false;
            }

            if (selectedTarget != null)
            {
                SpriteRenderer targetSr = selectedTarget.GetComponentInChildren<SpriteRenderer>(false);
                Vector3 center = targetSr != null && targetSr.sprite != null
                    ? targetSr.bounds.center
                    : selectedTarget.position + Vector3.up * 0.2f;

                reticleRenderer.transform.position = new Vector3(center.x, center.y, selectedTarget.position.z);
                float reticleScale = EvaluateReticlePulseScale(elapsed);
                reticleRenderer.transform.localScale = new Vector3(reticleScale, reticleScale, 1f);
                reticleRenderer.sortingLayerID = targetSr != null ? targetSr.sortingLayerID : 0;
                reticleRenderer.sortingOrder = targetSr != null ? targetSr.sortingOrder + 6 : 32;
                reticleRenderer.color = reticleTone == RpgLiveTargetReticleTone.AllyEmerald
                    ? AllyReticleColor
                    : HostileReticleColor;
                reticleRenderer.enabled = true;
            }
            else if (reticleRenderer != null && reticleRenderer.enabled)
            {
                reticleRenderer.enabled = false;
            }
        }

        public static float EvaluateAuraPulseScale(float timeSeconds)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(timeSeconds * 4.2f);
            return 0.94f + wave * 0.14f;
        }

        public static float EvaluateReticlePulseScale(float timeSeconds)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(timeSeconds * 6.0f);
            float stepped = Mathf.Round(wave * 3f) / 3f;
            return 0.96f + stepped * 0.12f;
        }

        private static Sprite GetOrCreateAuraSprite()
        {
            if (cachedAuraSprite != null)
                return cachedAuraSprite;

            const int w = 24;
            const int h = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCombatTurnAuraTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rim = new Color(1f, 1f, 1f, 0.95f);
            Color glow = new Color(1f, 1f, 1f, 0.35f);

            float rx = (w - 2) * 0.5f;
            float ry = (h - 2) * 0.5f;
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    if (dist >= 0.78f && dist <= 1.02f)
                        tex.SetPixel(x, y, rim);
                    else if (dist < 0.78f && dist >= 0.50f)
                        tex.SetPixel(x, y, glow);
                    else
                        tex.SetPixel(x, y, clear);
                }
            }

            tex.Apply(false, false);
            cachedAuraSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedAuraSprite;
        }

        private static Sprite GetOrCreateReticleSprite()
        {
            if (cachedReticleSprite != null)
                return cachedReticleSprite;

            const int size = 20;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgCombatTargetReticleTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.08f, 0.06f, 0.09f, 0.96f);
            Color bright = new Color(1f, 1f, 1f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, clear);
            }

            // 4 pixel-art corner L-brackets
            const int arm = 5;
            for (int i = 0; i < arm; i++)
            {
                // Bottom-left
                tex.SetPixel(1 + i, 1, bright);
                tex.SetPixel(1, 1 + i, bright);
                tex.SetPixel(1 + i, 0, outline);
                tex.SetPixel(0, 1 + i, outline);

                // Bottom-right
                tex.SetPixel(size - 2 - i, 1, bright);
                tex.SetPixel(size - 2, 1 + i, bright);
                tex.SetPixel(size - 2 - i, 0, outline);
                tex.SetPixel(size - 1, 1 + i, outline);

                // Top-left
                tex.SetPixel(1 + i, size - 2, bright);
                tex.SetPixel(1, size - 2 - i, bright);
                tex.SetPixel(1 + i, size - 1, outline);
                tex.SetPixel(0, size - 2 - i, outline);

                // Top-right
                tex.SetPixel(size - 2 - i, size - 2, bright);
                tex.SetPixel(size - 2, size - 2 - i, bright);
                tex.SetPixel(size - 2 - i, size - 1, outline);
                tex.SetPixel(size - 1, size - 2 - i, outline);
            }

            tex.Apply(false, false);
            cachedReticleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedReticleSprite;
        }
    }
}
