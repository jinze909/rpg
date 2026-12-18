using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live 2D pixel-quantized coastal wind sway for foliage, reeds, trees, banners, and awnings in exploration scenes.
    /// Zero texture allocations, zero IMGUI, scoped strictly to exploration scenes (PartyMovement2D != null)
    /// so Title/Entry/Bootstrap smoke captures remain completely untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFoliageAndBannerWindSwayOverhaul : MonoBehaviour
    {
        private const float ScanIntervalSeconds = 0.5f;

        private static readonly string[] FoliageTokens =
        {
            "Tree",
            "Canopy",
            "Foliage",
            "Bush",
            "Shrub",
            "Reed",
            "Grass",
            "Willow",
            "Pine",
            "Leaf",
        };

        private static readonly string[] BannerTokens =
        {
            "Banner",
            "Flag",
            "Pennant",
            "Awning",
            "Cloth",
            "Ribbon",
            "Sail",
        };

        private static RpgLiveFoliageAndBannerWindSwayOverhaul activeInstance;
        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveFoliageAndBannerWindSwayOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveFoliageAndBannerWindSwayOverhaul>();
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
            BindActiveWindTargets();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveWindTargets();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveWindTargets();
        }

        public static int BindActiveWindTargets()
        {
            if (FindFirstObjectByType<PartyMovement2D>() == null)
                return 0;

            int attached = 0;
            SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (!IsWindSwayCandidate(sr, out bool isBanner))
                    continue;

                if (AttachWindSway(sr.transform, isBanner))
                    attached++;
            }

            return attached;
        }

        public static bool IsWindSwayCandidate(SpriteRenderer renderer, out bool isBanner)
        {
            isBanner = false;
            if (renderer == null || !IsWindSwayName(renderer.gameObject.name, out isBanner))
                return false;

            return CanOwnSwayTransform(renderer.transform);
        }

        public static bool IsWindSwayName(string objectName, out bool isBanner)
        {
            isBanner = false;
            if (string.IsNullOrWhiteSpace(objectName))
                return false;

            for (int i = 0; i < BannerTokens.Length; i++)
            {
                if (objectName.IndexOf(BannerTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isBanner = true;
                    return true;
                }
            }

            for (int i = 0; i < FoliageTokens.Length; i++)
            {
                if (objectName.IndexOf(FoliageTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static bool CanOwnSwayTransform(Transform target)
        {
            // A static Collider2D may have no Rigidbody2D. Moving the
            // renderer transform also moves any physics geometry it owns.
            return target != null &&
                target.GetComponentInParent<RpgLiveWindSwayTarget>(true) == null &&
                target.GetComponentInParent<PartyMovement2D>(true) == null &&
                target.GetComponentInParent<PartyFormationFollower>(true) == null &&
                target.GetComponentInParent<Rigidbody2D>(true) == null &&
                target.GetComponentInChildren<Rigidbody2D>(true) == null &&
                target.GetComponentInChildren<Collider2D>(true) == null;
        }

        public static bool AttachWindSway(Transform target, bool isBanner)
        {
            if (!CanOwnSwayTransform(target))
                return false;

            var sway = target.gameObject.AddComponent<RpgLiveWindSwayTarget>();
            sway.Configure(isBanner);
            return true;
        }
    }

    /// <summary>
    /// Applies reversible, pixel-quantized coastal breeze sway to a foliage or banner sprite transform.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWindSwayTarget : MonoBehaviour
    {
        private Quaternion baselineLocalRotation = Quaternion.identity;
        private Vector3 baselineLocalPosition;
        private bool baselineCaptured;
        private bool isBannerStyle;
        private float maxAngleDegrees = 1.6f;
        private float windSpeed = 1.65f;
        private float spatialPhase;
        private float elapsed;

        public bool IsBannerStyle => isBannerStyle;
        public float MaxAngleDegrees => maxAngleDegrees;

        public void Configure(bool bannerStyle)
        {
            CaptureBaselineIfNeeded();
            isBannerStyle = bannerStyle;
            maxAngleDegrees = bannerStyle ? 2.6f : 1.5f;
            windSpeed = bannerStyle ? 2.35f : 1.55f;
            spatialPhase = transform.position.x * 0.45f + transform.position.y * 0.22f;
        }

        private void Awake()
        {
            CaptureBaselineIfNeeded();
        }

        private void OnDisable()
        {
            ResetToBaseline();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepWind(dt);
        }

        public void StepWind(float deltaTime)
        {
            CaptureBaselineIfNeeded();
            if (deltaTime > 0f)
                elapsed += deltaTime;

            float angle = EvaluateQuantizedSwayAngle(elapsed * windSpeed + spatialPhase, maxAngleDegrees);
            transform.localRotation = baselineLocalRotation * Quaternion.Euler(0f, 0f, angle);

            if (isBannerStyle)
            {
                float microShift = Mathf.Round((angle / Mathf.Max(0.01f, maxAngleDegrees)) * 1f) / 16f;
                transform.localPosition = new Vector3(
                    baselineLocalPosition.x + microShift,
                    baselineLocalPosition.y,
                    baselineLocalPosition.z);
            }
            else
            {
                transform.localPosition = baselineLocalPosition;
            }
        }

        public void ResetToBaseline()
        {
            if (!baselineCaptured)
                return;

            transform.localRotation = baselineLocalRotation;
            transform.localPosition = baselineLocalPosition;
        }

        public static float EvaluateQuantizedSwayAngle(float phaseRadians, float maxDegrees)
        {
            float primary = Mathf.Sin(phaseRadians);
            float gust = 0.25f * Mathf.Sin(phaseRadians * 2.1f + 0.7f);
            float combined = Mathf.Clamp(primary * 0.8f + gust, -1f, 1f);
            float quantized = Mathf.Round(combined * 4f) * 0.25f;
            return quantized * Mathf.Abs(maxDegrees);
        }

        private void CaptureBaselineIfNeeded()
        {
            if (baselineCaptured)
                return;

            baselineLocalRotation = transform.localRotation;
            baselineLocalPosition = transform.localPosition;
            baselineCaptured = true;
        }
    }
}
