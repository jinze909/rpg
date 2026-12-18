using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveInteractCrestStyle
    {
        MechanismGold = 0,
        DialogueIvory = 1,
        WaypointAzure = 2,
    }

    /// <summary>
    /// Live runtime world-space 2D pixel-art floating interaction crest over
    /// nearby TrialMechanismInteractable mechanisms and exploration interactables
    /// (pure URP 2D SpriteRenderer, zero IMGUI). Only activates when the hero
    /// (PartyMovement2D) approaches within proximity radius so distant/idle
    /// smoke frames remain untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul : MonoBehaviour
    {
        public const string CrestObjectName = "RpgLiveInteractCrest";
        public const float DefaultProximityRadius = 3.2f;
        private const float ScanIntervalSeconds = 0.25f;

        private static RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul instance;
        private static Texture2D crestTexture;
        private static Sprite crestSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            crestSprite = null;
            crestTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindActiveInteractables();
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
            BindActiveInteractables();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveInteractables();
        }

        public static int BindActiveInteractables()
        {
            int attached = 0;
            TrialMechanismInteractable[] mechanisms = FindObjectsByType<TrialMechanismInteractable>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            for (int i = 0; i < mechanisms.Length; i++)
            {
                if (AttachBellCrest(mechanisms[i]))
                    attached++;
            }

            return attached;
        }

        private static bool AttachBellCrest(TrialMechanismInteractable mechanism)
        {
            Transform bell = mechanism.BellVisualAnchor;
            if (!AttachCrest(bell, RpgLiveInteractCrestStyle.MechanismGold))
                return false;

            bell.Find(CrestObjectName).GetComponent<RpgLiveInteractCrestBobber>().BindBellPrompt(mechanism);
            return true;
        }

        public static bool AttachCrest(Transform targetRoot, RpgLiveInteractCrestStyle style)
        {
            if (targetRoot == null || targetRoot.Find(CrestObjectName) != null)
                return false;

            EnsureCrestSprite();

            SpriteRenderer targetSr = targetRoot.GetComponentInChildren<SpriteRenderer>(false);
            float baseOffsetY = targetSr != null && targetSr.sprite != null
                ? targetSr.sprite.bounds.max.y + 0.42f
                : 0.95f;

            var crestGo = new GameObject(CrestObjectName, typeof(SpriteRenderer));
            crestGo.transform.SetParent(targetRoot, false);
            crestGo.transform.localPosition = new Vector3(0f, baseOffsetY, 0f);

            var sr = crestGo.GetComponent<SpriteRenderer>();
            sr.sprite = crestSprite;
            sr.sortingLayerID = targetSr != null ? targetSr.sortingLayerID : 0;
            sr.sortingOrder = targetSr != null ? targetSr.sortingOrder + 4 : 25;
            sr.color = GetStyleColor(style);
            sr.enabled = false;

            var bobber = crestGo.AddComponent<RpgLiveInteractCrestBobber>();
            bobber.Bind(targetRoot, sr, baseOffsetY, GetStyleColor(style), DefaultProximityRadius);
            return true;
        }

        private static Color GetStyleColor(RpgLiveInteractCrestStyle style)
        {
            switch (style)
            {
                case RpgLiveInteractCrestStyle.DialogueIvory:
                    return new Color(0.98f, 0.96f, 0.88f, 0.96f);
                case RpgLiveInteractCrestStyle.WaypointAzure:
                    return new Color(0.56f, 0.90f, 1.00f, 0.96f);
                default:
                    return new Color(1.00f, 0.84f, 0.42f, 0.98f);
            }
        }

        private static void EnsureCrestSprite()
        {
            if (crestSprite != null && crestTexture != null)
                return;

            const int size = 11;
            crestTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveInteractCrestTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.10f, 0.08f, 0.07f, 0.96f);
            Color fill = new Color(1f, 1f, 1f, 1.00f);
            Color inner = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - 5);
                    int dy = Mathf.Abs(y - 5);
                    int diamond = dx + dy;

                    if (diamond == 5)
                        crestTexture.SetPixel(x, y, outline);
                    else if (diamond <= 4)
                    {
                        bool isExclamation = x == 5 && (y == 3 || (y >= 5 && y <= 7));
                        crestTexture.SetPixel(x, y, isExclamation ? outline : (diamond <= 2 ? fill : inner));
                    }
                    else
                        crestTexture.SetPixel(x, y, clear);
                }
            }

            crestTexture.Apply(false, false);
            crestSprite = Sprite.Create(crestTexture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
        }
    }

    /// <summary>
    /// Displays and gently bobs the floating interaction crest when the hero
    /// enters interaction proximity.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveInteractCrestBobber : MonoBehaviour
    {
        private Transform owner;
        private SpriteRenderer crestRenderer;
        private float baseLocalY;
        private Color baseColor;
        private float proximityRadius;
        private float elapsed;
        private bool usesBellPrompt;
        private TrialMechanismInteractable bellPrompt;

        public bool IsVisible => crestRenderer != null && crestRenderer.enabled;

        internal void Bind(Transform ownerTransform, SpriteRenderer renderer, float localY, Color color, float radius)
        {
            owner = ownerTransform;
            crestRenderer = renderer;
            baseLocalY = localY;
            baseColor = color;
            proximityRadius = Mathf.Max(0.5f, radius);
        }

        internal void BindBellPrompt(TrialMechanismInteractable mechanism)
        {
            usesBellPrompt = true;
            bellPrompt = mechanism;
        }

        public void EvaluateProximity(Vector3 heroWorldPosition, float deltaTime)
        {
            if (owner == null || crestRenderer == null)
                return;

            Vector2 diff = new Vector2(heroWorldPosition.x - owner.position.x, heroWorldPosition.y - owner.position.y);
            bool inRange = usesBellPrompt
                ? bellPrompt != null && bellPrompt.CanShowBellCrest
                : diff.sqrMagnitude <= proximityRadius * proximityRadius;
            if (crestRenderer.enabled != inRange)
                crestRenderer.enabled = inRange;

            if (!inRange)
                return;

            if (deltaTime > 0f)
                elapsed += deltaTime;

            float bob = Mathf.Sin(elapsed * 4.8f) * 0.10f;
            transform.localPosition = new Vector3(0f, baseLocalY + bob, 0f);

            float pulse = 0.84f + 0.16f * Mathf.Sin(elapsed * 5.6f);
            Color c = baseColor;
            c.a = Mathf.Clamp01(baseColor.a * pulse);
            crestRenderer.color = c;
        }

        private void LateUpdate()
        {
            if (usesBellPrompt)
            {
                EvaluateProximity(Vector3.zero, Mathf.Min(Time.unscaledDeltaTime, 0.15f));
                return;
            }

            PartyMovement2D hero = FindFirstObjectByType<PartyMovement2D>();
            if (hero == null)
            {
                if (crestRenderer != null && crestRenderer.enabled)
                    crestRenderer.enabled = false;
                return;
            }

            EvaluateProximity(hero.transform.position, Mathf.Min(Time.unscaledDeltaTime, 0.15f));
        }
    }
}
