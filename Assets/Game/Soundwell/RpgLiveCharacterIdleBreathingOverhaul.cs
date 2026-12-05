using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live runtime 2D pixel-art idle breathing animation for standing exploration characters
    /// (hero and party followers). Applies a subtle volume-preserving vertical breathing pulse
    /// only while stationary, and immediately restores exact baseline localScale when walking
    /// or disabled so 2D Animator walk cycles and character proportions remain completely intact.
    /// Scoped strictly to exploration scenes (PartyMovement2D != null); zero IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCharacterIdleBreathingOverhaul : MonoBehaviour
    {
        private const float ScanIntervalSeconds = 0.35f;

        private static RpgLiveCharacterIdleBreathingOverhaul activeInstance;
        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (activeInstance != null)
                return;

            var host = new GameObject("RpgLiveCharacterIdleBreathingOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCharacterIdleBreathingOverhaul>();
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            activeInstance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindActiveCharacters();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveCharacters();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveCharacters();
        }

        public static int BindActiveCharacters()
        {
            PartyMovement2D hero = FindFirstObjectByType<PartyMovement2D>();
            if (hero == null)
                return 0;

            int attached = 0;
            if (AttachBreather(hero.transform, 0f))
                attached++;

            PartyFollower2D[] followers = FindObjectsByType<PartyFollower2D>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < followers.Length; i++)
            {
                if (AttachBreather(followers[i].transform, (i + 1) * 0.65f))
                    attached++;
            }

            return attached;
        }

        public static bool AttachBreather(Transform actorRoot, float phaseOffset)
        {
            if (actorRoot == null)
                return false;

            SpriteRenderer visual = actorRoot.GetComponentInChildren<SpriteRenderer>(false);
            if (visual == null)
                return false;

            Transform visualTf = visual.transform;
            if (visualTf.GetComponent<RpgLiveCharacterIdleBreather>() != null)
                return false;

            var breather = visualTf.gameObject.AddComponent<RpgLiveCharacterIdleBreather>();
            breather.Bind(actorRoot, phaseOffset);
            return true;
        }
    }

    /// <summary>
    /// Applies a subtle stepped-feel idle breathing squash/stretch to a character's visual transform
    /// while the owning actor is stationary, restoring exact baseline localScale while moving or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCharacterIdleBreather : MonoBehaviour
    {
        public const float BreathAmplitudeY = 0.032f;
        public const float BreathAmplitudeX = 0.016f;
        public const float BreathSpeedRadians = 2.6f;
        public const float MovementThresholdUnits = 0.004f;

        private Transform actorRoot;
        private Vector3 baseLocalScale = Vector3.one;
        private Vector3 lastActorPosition;
        private bool initialized;
        private float elapsed;
        private float phaseOffset;
        private bool isIdleBreathing;

        public bool IsIdleBreathing => isIdleBreathing;
        public Vector3 BaseLocalScale => baseLocalScale;

        internal void Bind(Transform ownerRoot, float phase)
        {
            actorRoot = ownerRoot != null ? ownerRoot : transform;
            baseLocalScale = transform.localScale;
            lastActorPosition = actorRoot.position;
            phaseOffset = phase;
            elapsed = 0f;
            isIdleBreathing = false;
            initialized = true;
        }

        private void Awake()
        {
            if (!initialized)
                Bind(transform, 0f);
        }

        private void OnDisable()
        {
            RestoreBaselineScale();
        }

        private void LateUpdate()
        {
            if (!initialized || actorRoot == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            StepBreathing(actorRoot.position, dt);
        }

        public void StepBreathing(Vector3 currentActorWorldPosition, float deltaTime)
        {
            if (!initialized)
                Bind(transform, 0f);

            float moved = Vector2.Distance(
                new Vector2(currentActorWorldPosition.x, currentActorWorldPosition.y),
                new Vector2(lastActorPosition.x, lastActorPosition.y));
            lastActorPosition = currentActorWorldPosition;

            if (moved > MovementThresholdUnits)
            {
                isIdleBreathing = false;
                RestoreBaselineScale();
                return;
            }

            isIdleBreathing = true;
            if (deltaTime > 0f)
                elapsed += deltaTime;

            Vector2 multiplier = EvaluateBreathScaleMultiplier(elapsed + phaseOffset);
            transform.localScale = new Vector3(
                baseLocalScale.x * multiplier.x,
                baseLocalScale.y * multiplier.y,
                baseLocalScale.z);
        }

        public void RestoreBaselineScale()
        {
            if (!initialized)
                return;

            transform.localScale = baseLocalScale;
        }

        public static Vector2 EvaluateBreathScaleMultiplier(float timeSeconds)
        {
            // Smooth 0..1 breath wave quantized gently into 4 crisp pixel-art micro-steps.
            float wave01 = 0.5f - 0.5f * Mathf.Cos(timeSeconds * BreathSpeedRadians);
            float stepped = Mathf.Round(wave01 * 4f) * 0.25f;
            float scaleY = 1f + stepped * BreathAmplitudeY;
            float scaleX = 1f - stepped * BreathAmplitudeX;
            return new Vector2(scaleX, scaleY);
        }
    }
}
