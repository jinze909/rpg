using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveLightSourceKind
    {
        StreetLantern = 0,
        CampfireBrazier = 1,
        HarborBeacon = 2,
        HeroTravelAura = 3,
    }

    /// <summary>
    /// Live runtime URP 2D Light2D + pixel-art lantern halo enhancer that
    /// automatically illuminates streetlamps, harbor lanterns, campfires,
    /// braziers, beacons, and the exploring hero across live scenes.
    /// Ensures a soft Global Light2D exists whenever Point Light2Ds are added
    /// so URP 2D never darkens lit sprites outside point-light radii.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveWorldStreetlampLight2DOverhaul : MonoBehaviour
    {
        public const string LightRigName = "RpgLiveUrpLight2DRig";
        public const string GlowHaloName = "RpgLiveLanternGlowHalo";
        public const string HeroAuraName = "RpgLiveHeroLanternLight";
        public const string GlobalAmbientName = "RpgLiveAmbientGlobalLight2D";
        private const float ScanIntervalSeconds = 0.25f;

        private static RpgLiveWorldStreetlampLight2DOverhaul instance;
        private static Texture2D haloTexture;
        private static Sprite haloSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            haloSprite = null;
            haloTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveWorldStreetlampLight2DOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveWorldStreetlampLight2DOverhaul>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            IlluminateActiveScene();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            IlluminateActiveScene();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            IlluminateActiveScene();
        }

        /// <summary>
        /// Scans live world props and the active hero during exploration scenes
        /// (when PartyMovement2D is present) to attach URP 2D Point Light2D
        /// fixtures and crisp pixel-art warm lantern halos.
        /// </summary>
        public static int IlluminateActiveScene()
        {
            // The Bootstrap title host also carries a PartyMovement2D; do not
            // light it (or add a global light) while the title menu is shown.
            if (RpgTitleEntrance.AnyTitleMenuVisible)
                return 0;
            RetireAmbientStandIns(true);

            PartyMovement2D[] heroes = FindObjectsByType<PartyMovement2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (heroes.Length == 0)
                return 0;

            int illuminated = 0;

            SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (TryClassifyLightProp(renderers[i], out RpgLiveLightSourceKind kind))
                {
                    if (AttachLightFixture(renderers[i], kind))
                        illuminated++;
                }
            }

            for (int i = 0; i < heroes.Length; i++)
            {
                if (AttachHeroTravelLight(heroes[i].transform))
                    illuminated++;
            }

            if (illuminated > 0)
                EnsureGlobalAmbientLight();

            return illuminated;
        }

        public static void EnsureGlobalAmbientLight()
        {
            Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].lightType == Light2D.LightType.Global)
                    return;
            }

            var ambientGo = new GameObject(GlobalAmbientName);
            var globalLight = ambientGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.96f, 0.97f, 1.00f, 1f);
            globalLight.intensity = 0.90f;
        }

        /// <summary>
        /// Remove the stand-in global light. It only fills a moment between
        /// two story places; left on, every later place would take it for the
        /// scene's own light and never show its dusk or night. With
        /// onlyWhenReplaced it stays until another global light is on.
        /// </summary>
        public static void RetireAmbientStandIns(bool onlyWhenReplaced)
        {
            Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (onlyWhenReplaced)
            {
                bool replaced = false;
                foreach (Light2D light in lights)
                    replaced |= light != null && light.isActiveAndEnabled &&
                        light.lightType == Light2D.LightType.Global && light.name != GlobalAmbientName;
                if (!replaced)
                    return;
            }
            foreach (Light2D light in lights)
            {
                if (light == null || light.name != GlobalAmbientName)
                    continue;
                light.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(light.gameObject);
                else
                    DestroyImmediate(light.gameObject);
            }
        }

        public static bool TryClassifyLightProp(SpriteRenderer renderer, out RpgLiveLightSourceKind kind)
        {
            kind = RpgLiveLightSourceKind.StreetLantern;
            if (renderer == null || IsExcludedHierarchy(renderer.transform))
                return false;

            string n = renderer.gameObject.name;
            string spriteName = renderer.sprite != null ? renderer.sprite.name : string.Empty;

            if (ContainsAny(n, spriteName, "campfire", "brazier", "hearth", "bonfire", "firepit"))
            {
                kind = RpgLiveLightSourceKind.CampfireBrazier;
                return true;
            }

            if (ContainsAny(n, spriteName, "beacon", "lighthouse", "belltower", "signal"))
            {
                kind = RpgLiveLightSourceKind.HarborBeacon;
                return true;
            }

            if (ContainsAny(n, spriteName, "lantern", "lamp", "torch", "sconce", "streetlight"))
            {
                kind = RpgLiveLightSourceKind.StreetLantern;
                return true;
            }

            return false;
        }

        public static bool AttachLightFixture(SpriteRenderer propRenderer, RpgLiveLightSourceKind kind)
        {
            if (propRenderer == null || propRenderer.transform.Find(LightRigName) != null)
                return false;

            EnsureHaloSprite();
            GetFixtureProfile(kind, out Color lightColor, out float intensity, out float innerRadius, out float outerRadius, out float haloScale, out float haloAlpha);

            var rigGo = new GameObject(LightRigName);
            rigGo.transform.SetParent(propRenderer.transform, false);
            float lightY = propRenderer.sprite != null ? propRenderer.sprite.bounds.center.y + propRenderer.sprite.bounds.extents.y * 0.35f : 0.25f;
            rigGo.transform.localPosition = new Vector3(0f, lightY, 0f);

            var light2D = rigGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Point;
            light2D.color = lightColor;
            light2D.intensity = intensity;
            light2D.pointLightInnerRadius = innerRadius;
            light2D.pointLightOuterRadius = outerRadius;
            light2D.falloffIntensity = 0.55f;

            var haloGo = new GameObject(GlowHaloName, typeof(SpriteRenderer));
            haloGo.transform.SetParent(rigGo.transform, false);
            haloGo.transform.localPosition = Vector3.zero;
            haloGo.transform.localScale = new Vector3(haloScale, haloScale, 1f);

            var haloRenderer = haloGo.GetComponent<SpriteRenderer>();
            haloRenderer.sprite = haloSprite;
            haloRenderer.sortingLayerID = propRenderer.sortingLayerID;
            haloRenderer.sortingOrder = propRenderer.sortingOrder + 1;
            haloRenderer.color = new Color(lightColor.r, lightColor.g, lightColor.b, haloAlpha);

            var flicker = rigGo.AddComponent<RpgLiveLanternLightFlicker>();
            flicker.Bind(light2D, haloRenderer, intensity, haloAlpha, propRenderer.transform.position.x * 1.7f + propRenderer.transform.position.y * 0.9f);
            return true;
        }

        public static bool AttachHeroTravelLight(Transform heroRoot)
        {
            if (heroRoot == null || heroRoot.Find(HeroAuraName) != null)
                return false;

            var auraGo = new GameObject(HeroAuraName);
            auraGo.transform.SetParent(heroRoot, false);
            auraGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);

            var light2D = auraGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Point;
            light2D.color = new Color(1.00f, 0.86f, 0.62f, 1f);
            light2D.intensity = 0.52f;
            light2D.pointLightInnerRadius = 0.40f;
            light2D.pointLightOuterRadius = 2.60f;
            light2D.falloffIntensity = 0.62f;
            return true;
        }

        private static void GetFixtureProfile(
            RpgLiveLightSourceKind kind,
            out Color color,
            out float intensity,
            out float innerRadius,
            out float outerRadius,
            out float haloScale,
            out float haloAlpha)
        {
            switch (kind)
            {
                case RpgLiveLightSourceKind.CampfireBrazier:
                    color = new Color(1.00f, 0.58f, 0.24f, 1f);
                    intensity = 1.15f;
                    innerRadius = 0.65f;
                    outerRadius = 3.80f;
                    haloScale = 1.65f;
                    haloAlpha = 0.38f;
                    break;
                case RpgLiveLightSourceKind.HarborBeacon:
                    color = new Color(0.96f, 0.84f, 0.48f, 1f);
                    intensity = 1.25f;
                    innerRadius = 0.80f;
                    outerRadius = 4.60f;
                    haloScale = 1.90f;
                    haloAlpha = 0.34f;
                    break;
                default:
                    color = new Color(1.00f, 0.74f, 0.36f, 1f);
                    intensity = 0.95f;
                    innerRadius = 0.55f;
                    outerRadius = 3.20f;
                    haloScale = 1.35f;
                    haloAlpha = 0.34f;
                    break;
            }
        }

        private static bool IsExcludedHierarchy(Transform current)
        {
            while (current != null)
            {
                string n = current.name;
                if (n.IndexOf("backdrop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Director", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("RpgLive", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                current = current.parent;
            }

            return false;
        }

        private static bool ContainsAny(string a, string b, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i];
                if ((!string.IsNullOrEmpty(a) && a.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(b) && b.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0))
                    return true;
            }

            return false;
        }

        private static void EnsureHaloSprite()
        {
            if (haloSprite != null && haloTexture != null)
                return;

            const int size = 24;
            haloTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveLanternGlowHaloTex",
            };

            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / (center + 0.5f);
                    float dy = (y - center) / (center + 0.5f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist <= 0.25f ? 0.90f
                        : (dist <= 0.55f ? 0.48f
                        : (dist <= 0.85f ? 0.20f
                        : (dist <= 1.00f ? 0.07f : 0f)));
                    haloTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            haloTexture.Apply(false, false);
            haloSprite = Sprite.Create(haloTexture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
        }
    }

    /// <summary>
    /// Applies gentle, organic dual-sine flicker to a live URP 2D lantern light
    /// and its paired pixel-art warm glow halo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveLanternLightFlicker : MonoBehaviour
    {
        private Light2D targetLight;
        private SpriteRenderer targetHalo;
        private float baseIntensity;
        private float baseHaloAlpha;
        private float phase;

        internal void Bind(Light2D light2D, SpriteRenderer halo, float intensity, float haloAlpha, float phaseOffset)
        {
            targetLight = light2D;
            targetHalo = halo;
            baseIntensity = intensity;
            baseHaloAlpha = haloAlpha;
            phase = phaseOffset;
        }

        public void EvaluateAt(float unscaledTime)
        {
            float flicker = 0.90f + 0.10f * Mathf.Sin(unscaledTime * 5.3f + phase) * Mathf.Cos(unscaledTime * 2.4f + phase * 0.5f);
            if (targetLight != null)
                targetLight.intensity = baseIntensity * flicker;
            if (targetHalo != null)
            {
                Color c = targetHalo.color;
                c.a = Mathf.Clamp01(baseHaloAlpha * flicker);
                targetHalo.color = c;
            }
        }

        private void Update()
        {
            EvaluateAt(Time.unscaledTime);
        }
    }
}
