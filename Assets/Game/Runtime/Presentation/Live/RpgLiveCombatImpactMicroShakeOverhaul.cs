using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-snapped camera impact micro-shake for combat strikes and critical hits.
    /// Uses reversible additive offset tracking so camera tracking rigs never drift, stays
    /// completely dormant at zero trauma (zero Title/Entry frame impact), and resets cleanly
    /// on scene load or disable. Zero IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCombatImpactMicroShakeOverhaul : MonoBehaviour
    {
        public const float MaxOffsetUnits = 0.25f;
        public const float DecayPerSecond = 4.5f;
        public const float PixelGridStep = 1f / 16f;
        private const float OscillationFrequency = 46f;

        private static RpgLiveCombatImpactMicroShakeOverhaul activeInstance;

        private Transform boundCameraTransform;
        private Vector3 appliedOffset;
        private Vector2 impulseDirection = Vector2.right;
        private float trauma;
        private float elapsed;

        public float CurrentTrauma => trauma;
        public Vector3 AppliedOffset => appliedOffset;
        public bool IsShaking => trauma > 0.0001f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
        }

        public static RpgLiveCombatImpactMicroShakeOverhaul Instance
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

            var host = new GameObject("RpgLiveCombatImpactMicroShakeOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveCombatImpactMicroShakeOverhaul>();
        }

        public static void EmitStrikeShake(float intensity = 0.55f, Vector2? direction = null)
        {
            var instance = Instance;
            if (instance == null)
                return;

            instance.TriggerImpactShake(intensity, direction ?? Vector2.right);
        }

        public static void EmitCriticalShake(Vector2? direction = null)
        {
            var instance = Instance;
            if (instance == null)
                return;

            instance.TriggerImpactShake(1.0f, direction ?? Vector2.right);
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            activeInstance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            ClearShake();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ClearShake();
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearShake();
        }

        private void LateUpdate()
        {
            if (!IsShaking && appliedOffset == Vector3.zero)
                return;

            Camera mainCam = Camera.main;
            Transform camTf = mainCam != null ? mainCam.transform : null;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            StepShake(camTf, dt);
        }

        public void TriggerImpactShake(float intensity, Vector2 direction)
        {
            float clamped = Mathf.Clamp01(intensity);
            if (clamped <= 0.001f)
                return;

            trauma = Mathf.Clamp01(Mathf.Max(trauma, clamped));
            impulseDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            elapsed = 0f;
        }

        public void StepShake(Transform cameraTransform, float deltaTime)
        {
            if (boundCameraTransform != cameraTransform)
                RemoveAppliedOffset();

            if (cameraTransform == null)
            {
                trauma = 0f;
                return;
            }

            boundCameraTransform = cameraTransform;

            // Remove previous frame's reversible offset before computing the next step.
            RemoveAppliedOffset();

            if (trauma <= 0.0001f)
            {
                trauma = 0f;
                return;
            }

            if (deltaTime > 0f)
            {
                elapsed += deltaTime;
                trauma = Mathf.Max(0f, trauma - DecayPerSecond * deltaTime);
            }

            if (trauma <= 0.0001f)
            {
                trauma = 0f;
                return;
            }

            Vector2 rawOffset = EvaluateDampedOffset(trauma, elapsed, impulseDirection);
            Vector3 snapped = new Vector3(
                SnapToPixelGrid(rawOffset.x),
                SnapToPixelGrid(rawOffset.y),
                0f);

            cameraTransform.localPosition += snapped;
            appliedOffset = snapped;
        }

        public void ClearShake()
        {
            RemoveAppliedOffset();
            trauma = 0f;
            elapsed = 0f;
            boundCameraTransform = null;
        }

        public static Vector2 EvaluateDampedOffset(float currentTrauma, float timeSeconds, Vector2 direction)
        {
            float t = Mathf.Clamp01(currentTrauma);
            if (t <= 0.0001f)
                return Vector2.zero;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float mag = t * t * MaxOffsetUnits;
            float primary = Mathf.Cos(timeSeconds * OscillationFrequency) * mag;
            float secondary = Mathf.Sin(timeSeconds * (OscillationFrequency * 1.37f)) * (mag * 0.45f);
            return dir * primary + perp * secondary;
        }

        public static float SnapToPixelGrid(float value)
        {
            return Mathf.Round(value / PixelGridStep) * PixelGridStep;
        }

        private void RemoveAppliedOffset()
        {
            if (boundCameraTransform != null && appliedOffset != Vector3.zero)
                boundCameraTransform.localPosition -= appliedOffset;

            appliedOffset = Vector3.zero;
        }
    }
}
