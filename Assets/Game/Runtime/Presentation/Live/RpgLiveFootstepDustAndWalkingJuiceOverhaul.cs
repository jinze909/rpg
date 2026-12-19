using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    public enum RpgLiveDustSurfaceTint
    {
        HarborMistStone = 0,
        MineLimestoneDust = 1,
        LinchaoCobble = 2,
    }

    /// <summary>
    /// Live runtime 2D pixel-art footstep dust puff emitter that hooks onto
    /// exploring party actors (PartyMovement2D &amp; PartyFormationFollower) alongside
    /// their existing 2D Animator walk cycles without altering physics or Animator
    /// state. Spawns nothing when standing still so idle captures stay untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFootstepDustAndWalkingJuiceOverhaul : MonoBehaviour
    {
        public const float DefaultStrideDistance = 0.55f;
        public const float DefaultPuffDuration = 0.36f;
        private const float ScanIntervalSeconds = 0.25f;

        private static RpgLiveFootstepDustAndWalkingJuiceOverhaul instance;
        private static Texture2D dustPuffTexture;
        private static Sprite dustPuffSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            dustPuffSprite = null;
            dustPuffTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveFootstepDustAndWalkingJuiceOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveFootstepDustAndWalkingJuiceOverhaul>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindActivePartyActors();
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
            BindActivePartyActors();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActivePartyActors();
        }

        public static int BindActivePartyActors()
        {
            int bound = 0;

            PartyMovement2D[] heroes = FindObjectsByType<PartyMovement2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < heroes.Length; i++)
                if (BindVisibleActor(heroes[i].LeaderVisualActor))
                    bound++;

            PartyFormationFollower[] formations = FindObjectsByType<PartyFormationFollower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < formations.Length; i++)
            {
                PartyFormationFollower formation = formations[i];
                for (int slot = 1; slot < formation.FollowerSlotCount; slot++)
                    if (BindVisibleActor(formation.FollowerVisualActor(slot)))
                        bound++;
            }

            return bound;
        }

        private static bool BindVisibleActor(GameObject actor) =>
            actor != null && actor.activeInHierarchy && AttachEmitter(actor);

        public static bool AttachEmitter(GameObject actorObject)
        {
            if (actorObject == null || actorObject.GetComponent<RpgLiveActorFootstepDustEmitter>() != null)
                return false;

            var emitter = actorObject.AddComponent<RpgLiveActorFootstepDustEmitter>();
            emitter.Bind(actorObject.GetComponentInChildren<SpriteRenderer>(false));
            return true;
        }

        public static RpgLiveDustSurfaceTint ResolveSurfaceTint(string sceneName)
        {
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.IndexOf("Mine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("RedSalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Camp", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveDustSurfaceTint.MineLimestoneDust;

                if (sceneName.IndexOf("Linchao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Square", StringComparison.OrdinalIgnoreCase) >= 0)
                    return RpgLiveDustSurfaceTint.LinchaoCobble;
            }

            return RpgLiveDustSurfaceTint.HarborMistStone;
        }

        public static RpgLiveFootstepDustPuff SpawnDustPuff(
            Vector3 worldPos,
            Vector2 moveDir,
            RpgLiveDustSurfaceTint tint,
            int sortingLayerId = 0,
            int sortingOrder = 0)
        {
            EnsureDustSprite();

            var go = new GameObject("RpgLiveFootstepDustPuff", typeof(SpriteRenderer));
            go.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);

            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = dustPuffSprite;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = sortingOrder;

            var puff = go.AddComponent<RpgLiveFootstepDustPuff>();
            puff.Initialize(sr, moveDir, GetTintColor(tint));
            return puff;
        }

        private static Color GetTintColor(RpgLiveDustSurfaceTint tint)
        {
            switch (tint)
            {
                case RpgLiveDustSurfaceTint.MineLimestoneDust:
                    return new Color(0.86f, 0.74f, 0.56f, 0.72f);
                case RpgLiveDustSurfaceTint.LinchaoCobble:
                    return new Color(0.84f, 0.84f, 0.80f, 0.68f);
                default:
                    return new Color(0.76f, 0.88f, 0.94f, 0.70f);
            }
        }

        private static void EnsureDustSprite()
        {
            if (dustPuffSprite != null && dustPuffTexture != null)
                return;

            const int width = 8;
            const int height = 6;
            dustPuffTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveFootstepDustPuffTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 0.95f);
            Color soft = new Color(1f, 1f, 1f, 0.55f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool mainPuff = x >= 2 && x <= 5 && y >= 1 && y <= 4;
                    bool sideWisp = ((x == 1 || x == 6) && (y == 2 || y == 3)) ||
                                    ((x == 3 || x == 4) && (y == 0 || y == 5));
                    dustPuffTexture.SetPixel(x, y, mainPuff ? core : (sideWisp ? soft : clear));
                }
            }

            dustPuffTexture.Apply(false, false);
            dustPuffSprite = Sprite.Create(dustPuffTexture, new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
        }
    }

    /// <summary>
    /// Tracks an actor's real world displacement and emits crisp pixel dust puffs
    /// at stride intervals behind the character's feet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveActorFootstepDustEmitter : MonoBehaviour
    {
        private SpriteRenderer actorRenderer;
        private Vector3 lastPosition;
        private bool initialized;
        private float accumulatedDistance;

        public int EmittedCount { get; private set; }

        internal void Bind(SpriteRenderer renderer)
        {
            actorRenderer = renderer;
            lastPosition = transform.position;
            initialized = true;
            accumulatedDistance = 0f;
        }

        public RpgLiveFootstepDustPuff EvaluateMovement(Vector3 currentWorldPosition, string sceneNameOverride = null)
        {
            if (!initialized)
            {
                lastPosition = currentWorldPosition;
                initialized = true;
                return null;
            }

            Vector3 delta = currentWorldPosition - lastPosition;
            delta.z = 0f;
            float dist = delta.magnitude;
            lastPosition = currentWorldPosition;

            // The first stride after a teleport belongs entirely to the new position.
            if (dist > 3.0f)
            {
                accumulatedDistance = 0f;
                return null;
            }
            if (dist < 0.001f)
                return null;

            const float stride = RpgLiveFootstepDustAndWalkingJuiceOverhaul.DefaultStrideDistance;
            accumulatedDistance += dist;
            if (accumulatedDistance < stride)
                return null;

            // Keep cadence steady across frame sizes without spawning a burst after a hitch.
            accumulatedDistance %= stride;
            EmittedCount++;

            Vector2 moveDir = new Vector2(delta.x, delta.y).normalized;
            float footY = actorRenderer != null && actorRenderer.sprite != null
                ? actorRenderer.bounds.min.y + 0.06f
                : currentWorldPosition.y - 0.35f;
            Vector3 spawnPos = new Vector3(currentWorldPosition.x - moveDir.x * 0.14f, footY, 0f);

            int layer = actorRenderer != null ? actorRenderer.sortingLayerID : 0;
            int order = actorRenderer != null ? actorRenderer.sortingOrder - 1 : 0;
            string sceneName = sceneNameOverride ?? gameObject.scene.name;
            RpgLiveDustSurfaceTint tint = RpgLiveFootstepDustAndWalkingJuiceOverhaul.ResolveSurfaceTint(sceneName);

            return RpgLiveFootstepDustAndWalkingJuiceOverhaul.SpawnDustPuff(spawnPos, moveDir, tint, layer, order);
        }

        private void LateUpdate()
        {
            EvaluateMovement(transform.position);
        }
    }

    /// <summary>
    /// Short-lived self-cleaning pixel-art footstep dust puff.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveFootstepDustPuff : MonoBehaviour
    {
        private SpriteRenderer puffRenderer;
        private Vector3 velocity;
        private Color baseColor;
        private float elapsed;
        private bool finished;

        public bool IsFinished => finished;

        internal void Initialize(SpriteRenderer renderer, Vector2 moveDir, Color color)
        {
            puffRenderer = renderer;
            baseColor = color;
            Vector2 drift = moveDir.sqrMagnitude > 0.0001f ? -moveDir.normalized * 0.45f : Vector2.zero;
            velocity = new Vector3(drift.x, drift.y + 0.32f, 0f);
            StepPuff(0f);
        }

        public void StepPuff(float deltaTime)
        {
            if (finished)
                return;

            if (deltaTime > 0f)
            {
                elapsed += deltaTime;
                transform.position += velocity * deltaTime;
            }

            float t = Mathf.Clamp01(elapsed / RpgLiveFootstepDustAndWalkingJuiceOverhaul.DefaultPuffDuration);
            float scale = Mathf.Lerp(0.75f, 1.35f, t);
            transform.localScale = new Vector3(scale, scale, 1f);

            if (puffRenderer != null)
            {
                Color c = baseColor;
                c.a = Mathf.Clamp01(baseColor.a * (1f - t));
                puffRenderer.color = c;
            }

            if (elapsed >= RpgLiveFootstepDustAndWalkingJuiceOverhaul.DefaultPuffDuration)
            {
                finished = true;
                if (Application.isPlaying)
                    Destroy(gameObject);
            }
        }

        private void Update()
        {
            StepPuff(Mathf.Min(Time.unscaledDeltaTime, 0.15f));
        }
    }
}
