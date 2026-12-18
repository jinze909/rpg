using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live runtime camera framing and character grounding overhaul:
    /// 1. Expands cramped 320x180 desktop framing on widescreen monitors (>=1152x640)
    ///    to a spacious HD-2D RPG vantage (426x240 on 720p, 480x270 on 1080p+) with
    ///    live player scroll-wheel / bracket zoom control so characters never feel
    ///    pasted in the player's face.
    /// 2. Automatically attaches crisp point-filtered elliptical contact shadows
    ///    beneath live characters, party followers, and beasts to ground them in
    ///    the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveCameraFramingAndCharacterGroundingOverhaul : MonoBehaviour
    {
        public const string ContactShadowName = "RpgLiveContactShadow";
        public const float MinZoomMultiplier = 0.80f;
        public const float MaxZoomMultiplier = 1.45f;
        public const int DesktopMinWidth = 1152;
        public const int DesktopMinHeight = 640;
        private const float ScanIntervalSeconds = 0.20f;

        private static RpgLiveCameraFramingAndCharacterGroundingOverhaul instance;
        private static Texture2D shadowTexture;
        private static Sprite shadowSprite;

        private float targetZoomMultiplier = 1.0f;
        private float currentZoomMultiplier = 1.0f;
        private float nextScanTime;
        private readonly List<RaycastResult> wheelHits = new List<RaycastResult>();
        private EventSystem wheelEventSystem;
        private PointerEventData wheelPointer;
        private Camera desktopCamera;
        private CinemachineCamera[] desktopVirtualCameras;
        private float nextDesktopTopologyScan;

        public float ZoomMultiplier => currentZoomMultiplier;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            shadowSprite = null;
            shadowTexture = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;

            var host = new GameObject("RpgLiveCameraFramingAndCharacterGroundingOverhaul");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<RpgLiveCameraFramingAndCharacterGroundingOverhaul>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            AttachContactShadowsInActiveScene();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ResetDesktopTopology();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResetDesktopTopology();
            AttachContactShadowsInActiveScene();
        }

        private void Update()
        {
            PollLiveZoomInput();
            currentZoomMultiplier = Mathf.Lerp(currentZoomMultiplier, targetZoomMultiplier,
                Mathf.Clamp01(Time.unscaledDeltaTime * 10f));

            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
                AttachContactShadowsInActiveScene();
            }
        }

        private void LateUpdate()
        {
            ApplyLiveDesktopFraming(Camera.main, Screen.width, Screen.height, Time.unscaledTime);
        }

        private void ApplyLiveDesktopFraming(Camera camera, int width, int height, float now)
        {
            Vector2Int logical = ComputeComfortableLogicalSize(width, height, currentZoomMultiplier);
            if (camera == null || !camera.orthographic || logical == Vector2Int.zero)
            {
                ResetDesktopTopology();
                return;
            }

            // Zoom interpolation still applies every frame. As cameras are
            // discovered separately, steady desktop frames allocate no
            // scene-wide Cinemachine search array.
            if (desktopVirtualCameras == null || desktopCamera != camera || now >= nextDesktopTopologyScan)
            {
                desktopCamera = camera;
                desktopVirtualCameras = FindObjectsByType<CinemachineCamera>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                nextDesktopTopologyScan = now + ScanIntervalSeconds;
            }
            ApplyDesktopFraming(camera, logical, desktopVirtualCameras);
        }

        private void ResetDesktopTopology()
        {
            desktopCamera = null;
            desktopVirtualCameras = null;
        }

        private void PollLiveZoomInput()
        {
            bool menuOwnsInput = RpgInputAdapter.IsEntryContextActive ||
                                 RpgInputAdapter.IsUiContextActive;
            if (menuOwnsInput || ComputeComfortableLogicalSize(Screen.width, Screen.height) == Vector2Int.zero)
                return;

            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            bool editingText = selected != null && selected.TryGetComponent<InputField>(out var field) &&
                               field.isActiveAndEnabled && field.IsInteractable() && field.isFocused;
            Mouse mouse = Mouse.current;
            if (mouse != null && !editingText)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f &&
                    !HasGraphicUnderWheel(events, mouse.position.ReadValue()))
                {
                    // Scroll up = zoom closer (smaller logical view), scroll down = pull wider.
                    float step = scrollY > 0f ? -0.08f : 0.08f;
                    targetZoomMultiplier = Mathf.Clamp(targetZoomMultiplier + step, MinZoomMultiplier, MaxZoomMultiplier);
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && CanConsumeZoomGesture(menuOwnsInput, editingText, false))
            {
                if (kb.leftBracketKey.wasPressedThisFrame)
                    targetZoomMultiplier = Mathf.Clamp(targetZoomMultiplier - 0.10f, MinZoomMultiplier, MaxZoomMultiplier);
                else if (kb.rightBracketKey.wasPressedThisFrame)
                    targetZoomMultiplier = Mathf.Clamp(targetZoomMultiplier + 0.10f, MinZoomMultiplier, MaxZoomMultiplier);
                else if (kb.backslashKey.wasPressedThisFrame)
                    targetZoomMultiplier = 1.0f;
            }
        }

        private bool HasGraphicUnderWheel(EventSystem events, Vector2 position)
        {
            if (events == null)
                return false;
            if (wheelPointer == null || wheelEventSystem != events)
            {
                wheelEventSystem = events;
                wheelPointer = new PointerEventData(events);
            }

            // Query the current pointer, not the input module's previous hover state.
            wheelPointer.Reset();
            wheelPointer.position = position;
            events.RaycastAll(wheelPointer, wheelHits);
            bool hitUi = HasUiGraphicHit(wheelHits);
            wheelHits.Clear();
            return hitUi;
        }

        private static bool HasUiGraphicHit(IReadOnlyList<RaycastResult> hits)
        {
            for (int i = 0; i < hits.Count; i++)
                if (hits[i].module is GraphicRaycaster)
                    return true;
            return false;
        }

        internal static bool CanConsumeZoomGesture(bool menuOwnsInput, bool editingText, bool uiOwnsGesture)
        {
            return !menuOwnsInput && !editingText && !uiOwnsGesture;
        }

        /// <summary>
        /// Computes a comfortable HD-2D logical resolution for desktop widescreen
        /// displays while returning Vector2Int.zero on compact/portrait viewports
        /// (such as 320x800 or 960x540) so their existing smoke layout stays intact.
        /// </summary>
        public static Vector2Int ComputeComfortableLogicalSize(int screenWidth, int screenHeight, float zoomMultiplier = 1.0f)
        {
            if (screenWidth < DesktopMinWidth || screenHeight < DesktopMinHeight)
                return Vector2Int.zero;

            float clampedZoom = Mathf.Clamp(zoomMultiplier, MinZoomMultiplier, MaxZoomMultiplier);
            // Target ~270 logical px height on 1080p+ (4x crisp integer scale) and
            // ~240 logical px height on 720p (3x crisp integer scale), scaled by player zoom.
            int baseHeight = screenHeight >= 960 ? 270 : 240;
            int logicalHeight = Mathf.Clamp(Mathf.RoundToInt(baseHeight * clampedZoom), 180, 396);
            float aspect = screenWidth / (float)Mathf.Max(1, screenHeight);
            int logicalWidth = Mathf.Clamp(Mathf.RoundToInt(logicalHeight * aspect), 320, 720);

            // Keep even dimensions so pixel-perfect centering stays crisp.
            logicalWidth = (logicalWidth / 2) * 2;
            logicalHeight = (logicalHeight / 2) * 2;
            return new Vector2Int(logicalWidth, logicalHeight);
        }

        public static bool ApplyDesktopFraming(Camera camera, int screenWidth, int screenHeight, float zoomMultiplier = 1.0f)
        {
            if (camera == null || !camera.orthographic)
                return false;

            Vector2Int logical = ComputeComfortableLogicalSize(screenWidth, screenHeight, zoomMultiplier);
            if (logical.x <= 0 || logical.y <= 0)
                return false;

            var vcams = FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            ApplyDesktopFraming(camera, logical, vcams);
            return true;
        }

        private static void ApplyDesktopFraming(Camera camera, Vector2Int logical, CinemachineCamera[] vcams)
        {
            int ppu = RpgCameraRig.PixelsPerUnit;
            var pixelCamera = camera.GetComponent<PixelPerfectCamera>();
            if (pixelCamera != null)
            {
                ppu = Mathf.Max(1, pixelCamera.assetsPPU);
                if (pixelCamera.refResolutionX != logical.x)
                    pixelCamera.refResolutionX = logical.x;
                if (pixelCamera.refResolutionY != logical.y)
                    pixelCamera.refResolutionY = logical.y;
            }

            float targetOrtho = logical.y / (2f * ppu);
            if (!Mathf.Approximately(camera.orthographicSize, targetOrtho))
                camera.orthographicSize = targetOrtho;

            for (int i = 0; i < vcams.Length; i++)
            {
                CinemachineCamera cameraRig = vcams[i];
                if (cameraRig == null || !cameraRig.isActiveAndEnabled)
                    continue;
                LensSettings lens = cameraRig.Lens;
                if (Mathf.Approximately(lens.OrthographicSize, targetOrtho))
                    continue;
                lens.OrthographicSize = targetOrtho;
                cameraRig.Lens = lens;
            }
        }

        /// <summary>
        /// Scans active scene actors (player, party followers, beasts, and character
        /// sprites) and attaches a crisp pixel-art ground contact shadow beneath their feet.
        /// </summary>
        public static int AttachContactShadowsInActiveScene()
        {
            int attached = 0;

            PartyMovement2D[] players = FindObjectsByType<PartyMovement2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                if (AttachToActorHierarchy(players[i].transform))
                    attached++;
            }

            PartyFormationFollower[] followers = FindObjectsByType<PartyFormationFollower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < followers.Length; i++)
            {
                if (AttachToActorHierarchy(followers[i].transform))
                    attached++;
            }

            BeastPatrolAndChase[] beasts = FindObjectsByType<BeastPatrolAndChase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < beasts.Length; i++)
            {
                if (AttachToActorHierarchy(beasts[i].transform))
                    attached++;
            }

            RpgPlayerVisualAnimation[] visuals = FindObjectsByType<RpgPlayerVisualAnimation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < visuals.Length; i++)
            {
                if (AttachToActorHierarchy(visuals[i].transform))
                    attached++;
            }

            return attached;
        }

        private static bool AttachToActorHierarchy(Transform root)
        {
            if (root == null)
                return false;
            SpriteRenderer renderer = root.GetComponentInChildren<SpriteRenderer>(false);
            return AttachContactShadow(renderer);
        }

        public static bool AttachContactShadow(SpriteRenderer actorRenderer)
        {
            if (actorRenderer == null || actorRenderer.gameObject.name == ContactShadowName)
                return false;
            if (actorRenderer.transform.Find(ContactShadowName) != null)
                return false;

            EnsureShadowSprite();

            var shadowGo = new GameObject(ContactShadowName, typeof(SpriteRenderer));
            shadowGo.transform.SetParent(actorRenderer.transform, false);

            float footOffsetY = actorRenderer.sprite != null
                ? actorRenderer.sprite.bounds.min.y + 0.05f
                : -0.45f;
            shadowGo.transform.localPosition = new Vector3(0f, footOffsetY, 0f);
            shadowGo.transform.localRotation = Quaternion.identity;
            shadowGo.transform.localScale = Vector3.one;

            var shadowRenderer = shadowGo.GetComponent<SpriteRenderer>();
            shadowRenderer.sprite = shadowSprite;
            shadowRenderer.sortingLayerID = actorRenderer.sortingLayerID;
            shadowRenderer.sortingOrder = actorRenderer.sortingOrder - 1;
            shadowRenderer.color = new Color(0.05f, 0.07f, 0.12f, 0.46f);

            var follower = shadowGo.AddComponent<RpgLiveContactShadowFollower>();
            follower.Bind(actorRenderer, shadowRenderer);
            return true;
        }

        private static void EnsureShadowSprite()
        {
            if (shadowSprite != null && shadowTexture != null)
                return;

            const int width = 14;
            const int height = 6;
            shadowTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveContactShadowTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 6.2f;
                    float ny = (y - cy) / 2.4f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d <= 0.62f)
                        shadowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, 1.00f));
                    else if (d <= 0.96f)
                        shadowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.52f));
                    else
                        shadowTexture.SetPixel(x, y, clear);
                }
            }

            shadowTexture.Apply(false, false);
            shadowSprite = Sprite.Create(shadowTexture, new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), RpgCameraRig.PixelsPerUnit);
        }
    }

    /// <summary>
    /// Keeps an actor's pixel contact shadow synchronized with visibility,
    /// sorting order, and subtle stride compression during movement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveContactShadowFollower : MonoBehaviour
    {
        private SpriteRenderer actor;
        private SpriteRenderer shadow;
        private Vector3 lastWorldPos;

        internal void Bind(SpriteRenderer actorRenderer, SpriteRenderer shadowRenderer)
        {
            actor = actorRenderer;
            shadow = shadowRenderer;
            lastWorldPos = actor != null ? actor.transform.position : Vector3.zero;
        }

        private void LateUpdate()
        {
            if (actor == null || shadow == null)
                return;

            shadow.enabled = actor.enabled && actor.gameObject.activeInHierarchy;
            shadow.sortingLayerID = actor.sortingLayerID;
            shadow.sortingOrder = actor.sortingOrder - 1;

            Vector3 currentPos = actor.transform.position;
            bool moving = (currentPos - lastWorldPos).sqrMagnitude > 0.00001f;
            lastWorldPos = currentPos;

            float stride = moving ? 0.96f + 0.08f * Mathf.Sin(Time.unscaledTime * 11f) : 1.0f;
            transform.localScale = new Vector3(stride, 1f, 1f);
        }
    }
}
