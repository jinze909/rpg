using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveCastSigilElement
    {
        AzureArcane = 0,
        EmeraldHeal = 1,
        AmberFlame = 2,
        VioletShadow = 3,
    }

    /// <summary>
    /// Live 2D pixel-art skill/spell cast charge rune sigil and converging spark motes around a combatant.
    /// Pure URP 2D SpriteRenderer (FilterMode.Point, zero IMGUI), completely dormant when idle,
    /// auto-clears on completion, caster destruction, or scene load, and exposes ReleaseCachedSprites()
    /// for zero-leak EditMode teardown.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveSkillCastChargeSigilOverhaul : MonoBehaviour
    {
        public const float DefaultCastDurationSeconds = 0.55f;
        public const int ConvergingMoteCount = 4;

        private static RpgLiveSkillCastChargeSigilOverhaul activeInstance;
        private static Texture2D cachedSigilTexture;
        private static Sprite cachedSigilSprite;
        private static Texture2D cachedMoteTexture;
        private static Sprite cachedMoteSprite;

        private SpriteRenderer sigilRenderer;
        private SpriteRenderer[] moteRenderers;
        private Transform boundCaster;
        private Color activeColor = Color.white;
        private float elapsed;
        private float duration = DefaultCastDurationSeconds;
        private bool charging;
        private bool visualsInitialized;

        public bool IsCharging => charging && sigilRenderer != null && sigilRenderer.enabled;
        public float NormalizedProgress => charging && duration > 0.001f ? Mathf.Clamp01(elapsed / duration) : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedSigilTexture = null;
            cachedSigilSprite = null;
            cachedMoteTexture = null;
            cachedMoteSprite = null;
        }

        public static RpgLiveSkillCastChargeSigilOverhaul Instance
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
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveSkillCastChargeSigilOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveSkillCastChargeSigilOverhaul>();
        }

        public static bool EmitCastCharge(
            Transform casterTransform,
            RpgLiveCastSigilElement element = RpgLiveCastSigilElement.AzureArcane,
            float castDuration = DefaultCastDurationSeconds)
        {
            var instance = Instance;
            if (instance == null)
                return false;

            return instance.StartCastCharge(casterTransform, element, castDuration);
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedSigilSprite);
            DestroyUnityObject(ref cachedSigilTexture);
            DestroyUnityObject(ref cachedMoteSprite);
            DestroyUnityObject(ref cachedMoteTexture);
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
            obj = null;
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
            StopCharge();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopCharge();
        }

        private void LateUpdate()
        {
            if (!charging)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            StepCharge(dt);
        }

        public void EnsureVisualHierarchy()
        {
            if (visualsInitialized)
                return;

            visualsInitialized = true;

            var sigilGo = new GameObject("CastChargeRuneSigil", typeof(SpriteRenderer));
            sigilGo.transform.SetParent(transform, false);
            sigilRenderer = sigilGo.GetComponent<SpriteRenderer>();
            sigilRenderer.sprite = GetOrCreateSigilSprite();
            sigilRenderer.sortingOrder = 26;
            sigilRenderer.enabled = false;

            moteRenderers = new SpriteRenderer[ConvergingMoteCount];
            Sprite moteSprite = GetOrCreateMoteSprite();
            for (int i = 0; i < ConvergingMoteCount; i++)
            {
                var moteGo = new GameObject("CastChargeMote_" + i, typeof(SpriteRenderer));
                moteGo.transform.SetParent(transform, false);
                var sr = moteGo.GetComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.sortingOrder = 27;
                sr.enabled = false;
                moteRenderers[i] = sr;
            }
        }

        public bool StartCastCharge(
            Transform casterTransform,
            RpgLiveCastSigilElement element = RpgLiveCastSigilElement.AzureArcane,
            float castDuration = DefaultCastDurationSeconds)
        {
            if (casterTransform == null)
                return false;

            EnsureVisualHierarchy();
            boundCaster = casterTransform;
            activeColor = GetElementColor(element);
            duration = float.IsNaN(castDuration) || float.IsInfinity(castDuration)
                ? DefaultCastDurationSeconds
                : Mathf.Max(0.10f, castDuration);
            elapsed = 0f;
            charging = true;
            StepCharge(0f);
            return true;
        }

        public void StepCharge(float deltaTime)
        {
            EnsureVisualHierarchy();

            if (!charging)
                return;

            if (boundCaster == null)
            {
                StopCharge();
                return;
            }

            if (deltaTime > 0f && !float.IsInfinity(deltaTime))
                elapsed += deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            if (t >= 1f)
            {
                StopCharge();
                return;
            }

            SpriteRenderer casterSr = boundCaster.GetComponentInChildren<SpriteRenderer>(false);
            Vector3 center = casterSr != null && casterSr.sprite != null
                ? casterSr.bounds.center
                : boundCaster.position + Vector3.up * 0.25f;
            int layerId = casterSr != null ? casterSr.sortingLayerID : 0;
            int baseOrder = casterSr != null ? casterSr.sortingOrder + 3 : 26;

            float sigilScale = EvaluateSigilScale(t);
            float alpha = EvaluateChargeAlpha(t);
            Color tint = activeColor;
            tint.a = alpha;

            sigilRenderer.transform.position = new Vector3(center.x, center.y, boundCaster.position.z);
            sigilRenderer.transform.localScale = new Vector3(sigilScale, sigilScale, 1f);
            sigilRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, t * 90f);
            sigilRenderer.sortingLayerID = layerId;
            sigilRenderer.sortingOrder = baseOrder;
            sigilRenderer.color = tint;
            sigilRenderer.enabled = true;

            float moteRadius = Mathf.Lerp(0.95f, 0.14f, t * t);
            for (int i = 0; i < moteRenderers.Length; i++)
            {
                SpriteRenderer mote = moteRenderers[i];
                if (mote == null)
                    continue;

                float angle = (i * Mathf.PI * 0.5f) + t * 3.2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * moteRadius, Mathf.Sin(angle) * moteRadius * 0.72f, 0f);
                mote.transform.position = new Vector3(center.x + offset.x, center.y + offset.y, boundCaster.position.z);
                mote.sortingLayerID = layerId;
                mote.sortingOrder = baseOrder + 1;
                mote.color = tint;
                mote.enabled = true;
            }
        }

        public void StopCharge()
        {
            charging = false;
            boundCaster = null;
            elapsed = 0f;
            if (sigilRenderer != null)
                sigilRenderer.enabled = false;
            if (moteRenderers != null)
            {
                for (int i = 0; i < moteRenderers.Length; i++)
                {
                    if (moteRenderers[i] != null)
                        moteRenderers[i].enabled = false;
                }
            }
        }

        public static float EvaluateSigilScale(float normalizedProgress)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            return Mathf.Lerp(0.55f, 1.25f, 1f - (1f - t) * (1f - t));
        }

        public static float EvaluateChargeAlpha(float normalizedProgress)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            if (t < 0.20f)
                return Mathf.Clamp01(t / 0.20f);
            if (t > 0.80f)
                return Mathf.Clamp01((1f - t) / 0.20f);
            return 1f;
        }

        public static Color GetElementColor(RpgLiveCastSigilElement element)
        {
            switch (element)
            {
                case RpgLiveCastSigilElement.EmeraldHeal:
                    return new Color(0.42f, 0.96f, 0.66f, 1f);
                case RpgLiveCastSigilElement.AmberFlame:
                    return new Color(1.00f, 0.64f, 0.24f, 1f);
                case RpgLiveCastSigilElement.VioletShadow:
                    return new Color(0.76f, 0.48f, 1.00f, 1f);
                default:
                    return new Color(0.48f, 0.86f, 1.00f, 1f);
            }
        }

        private static Sprite GetOrCreateSigilSprite()
        {
            if (cachedSigilSprite != null && cachedSigilTexture != null)
                return cachedSigilSprite;

            const int size = 24;
            cachedSigilTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSkillCastSigilTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color bright = new Color(1f, 1f, 1f, 0.96f);
            Color soft = new Color(1f, 1f, 1f, 0.48f);

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool outerRing = dist >= 9.4f && dist <= 10.6f;
                    bool innerDiamond = Mathf.Abs(Mathf.Abs(dx) + Mathf.Abs(dy) - 6.5f) <= 0.75f;
                    bool cardinalNode = (Mathf.Abs(dx) <= 0.6f && Mathf.Abs(Mathf.Abs(dy) - 10f) <= 1.0f) ||
                                        (Mathf.Abs(dy) <= 0.6f && Mathf.Abs(Mathf.Abs(dx) - 10f) <= 1.0f);

                    if (outerRing || cardinalNode)
                        cachedSigilTexture.SetPixel(x, y, bright);
                    else if (innerDiamond)
                        cachedSigilTexture.SetPixel(x, y, soft);
                    else
                        cachedSigilTexture.SetPixel(x, y, clear);
                }
            }

            cachedSigilTexture.Apply(false, false);
            cachedSigilSprite = Sprite.Create(cachedSigilTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedSigilSprite;
        }

        private static Sprite GetOrCreateMoteSprite()
        {
            if (cachedMoteSprite != null && cachedMoteTexture != null)
                return cachedMoteSprite;

            const int size = 5;
            cachedMoteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgSkillCastMoteTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1f);
            Color edge = new Color(1f, 1f, 1f, 0.55f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    if (manhattan == 0)
                        cachedMoteTexture.SetPixel(x, y, core);
                    else if (manhattan == 1)
                        cachedMoteTexture.SetPixel(x, y, edge);
                    else
                        cachedMoteTexture.SetPixel(x, y, clear);
                }
            }

            cachedMoteTexture.Apply(false, false);
            cachedMoteSprite = Sprite.Create(cachedMoteTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedMoteSprite;
        }
    }
}
