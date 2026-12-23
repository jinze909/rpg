using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rpg.Runtime
{
    /// <summary>
    /// The only EchoWell camera controller. Cinemachine owns the real
    /// Camera's pose and orthographic lens; UI presentation may only read it.
    /// Tracks a small, clamped fraction of player motion so the entire
    /// 14 x 6.4 prototype room and labels stay visible while exploring.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RpgCameraRig : MonoBehaviour
    {
        // 16 PPU matches the persisted wall sprites; do not rescale ORK physics.
        public const int PixelsPerUnit = 16;
        public const int ReferenceWidth = 320;
        public const int ReferenceHeight = 180;
        [SerializeField] private Vector2 trialHalfExtents = new Vector2(8.1f, 3.2f);
        [SerializeField] private Vector2 followFactors = new Vector2(0.14f, 0.15f);
        [SerializeField] private Vector2 maxFollowOffsets = new Vector2(0.85f, 0.5f);
        [SerializeField, Min(0f)] private float trialEdgeMargin = 0.12f;
        private Camera sceneCamera;
        private Transform player;
        private Rigidbody2D playerBody;
        private Transform trialRoot;
        private Transform framingTarget;
        private CinemachineCamera virtualCamera;
        private PixelPerfectCamera createdPixelCamera;
        private CinemachineBrain createdBrain;
        private bool worldMapFraming;
        private bool fillPortraitWorld;
        private bool fitPortraitLens;
        private bool fitPortraitContentLens;
        private int portraitContentWidth;
        private Vector2 framingBias;
        private bool disposed;

        public CinemachineCamera VirtualCamera => virtualCamera;
        public Transform FramingTarget => framingTarget;
        public Vector2 FramingBias => framingBias;

        /// <summary>
        /// Shifts the framing target by a world-space offset that is still
        /// clamped to the visible map, for example to lift a frozen hero above
        /// a bottom story panel. Zero restores the normal follow framing.
        /// </summary>
        public void SetFramingBias(Vector2 worldBias)
        {
            if (disposed)
                return;
            framingBias = new Vector2(
                FiniteOrDefault(worldBias.x, 0f), FiniteOrDefault(worldBias.y, 0f));
            RefreshFraming();
        }

        /// <summary>
        /// Frames a walkable world. On a landscape screen the world keeps the
        /// largest whole zoom that shows the 320x180 view and fills the rest
        /// of a wider or taller screen with more world (no black bars); on a
        /// portrait screen it fills only when fillPortrait is set and
        /// otherwise keeps the 320x180 windowbox.
        /// </summary>
        public void InitializeForWorldMap(Camera camera, Transform leader,
            Transform mapFrame, Vector2 halfExtents, bool fillPortrait = false,
            bool matchLensToPortraitZoom = false)
        {
            if (halfExtents.x <= 0f || halfExtents.y <= 0f ||
                float.IsNaN(halfExtents.x) || float.IsNaN(halfExtents.y) ||
                float.IsInfinity(halfExtents.x) || float.IsInfinity(halfExtents.y))
                throw new ArgumentOutOfRangeException(nameof(halfExtents));

            trialHalfExtents = halfExtents;
            followFactors = Vector2.one;
            maxFollowOffsets = halfExtents;
            worldMapFraming = true;
            fillPortraitWorld = fillPortrait;
            fitPortraitLens = matchLensToPortraitZoom;
            Initialize(camera, leader, mapFrame);
        }

        // Both maps use the same world axes and camera frame. Cut on a map
        // transition so the lens never travels through unloaded chunks.
        internal void FollowWorldMap(Transform leader, Vector2 halfExtents)
        {
            if (disposed || !worldMapFraming || leader == null || virtualCamera == null)
                throw new InvalidOperationException("A mounted world camera and leader are required.");
            player = leader;
            playerBody = leader.GetComponent<Rigidbody2D>();
            trialHalfExtents = maxFollowOffsets = halfExtents;
            trialRoot.localPosition = halfExtents;
            RefreshFraming();
            virtualCamera.PreviousStateIsValid = false;
        }

        public void Initialize(Camera camera, Transform leader, Transform sceneRoot)
        {
            if (disposed || sceneCamera != null || camera == null || leader == null || sceneRoot == null)
                throw new InvalidOperationException("EchoWell camera rig must be initialized exactly once.");
            if (!camera.orthographic || camera.GetComponent<CinemachineBrain>() != null)
                throw new InvalidOperationException("EchoWell requires one orthographic Camera without a competing Brain.");

            if (camera.GetComponent<PixelPerfectCamera>() != null ||
                Array.Exists(camera.GetComponents<MonoBehaviour>(), component =>
                    component != null && component.GetType().FullName == "UnityEngine.U2D.PixelPerfectCamera"))
                throw new InvalidOperationException("Only the native URP 2D Pixel Perfect Camera may control EchoWell.");
            sceneCamera = camera;
            player = leader;
            trialRoot = sceneRoot;
            // The checkpoint can update physics position before its next
            // rendered Transform. Camera presentation follows that real body.
            playerBody = leader.GetComponent<Rigidbody2D>();
            var pixelCamera = camera.gameObject.AddComponent<PixelPerfectCamera>();
            createdPixelCamera = pixelCamera;
            pixelCamera.assetsPPU = PixelsPerUnit;
            pixelCamera.refResolutionX = ReferenceWidth;
            pixelCamera.refResolutionY = ReferenceHeight;
            pixelCamera.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;
            pixelCamera.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;

            var focus = new GameObject("EchoWell Cinemachine framing target");
            focus.transform.SetParent(sceneRoot, false);
            framingTarget = focus.transform;
            RefreshFraming();

            var vcamObject = new GameObject("EchoWell Cinemachine 3 Camera");
            vcamObject.transform.SetParent(sceneRoot, false);
            vcamObject.transform.position = framingTarget.position + new Vector3(0f, 0f, -10f);
            virtualCamera = vcamObject.AddComponent<CinemachineCamera>();
            // Cinemachine 3 must cooperate with URP's pixel lens, not fight it.
            vcamObject.AddComponent<CinemachinePixelPerfect>();
            var follow = vcamObject.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 0f, -10f);
            virtualCamera.Follow = framingTarget;
            virtualCamera.Priority = 100;
            RefreshFraming();

            createdBrain = sceneCamera.gameObject.AddComponent<CinemachineBrain>();
        }

        // Broken or uninitialized serialized floats must not produce an
        // invalid Cinemachine lens or move the focus to NaN coordinates.
        // Valid authored values remain unchanged.
        private static float FiniteOrDefault(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        public void SetPortraitContentWidth(int artPixels, bool matchLensToZoom = false)
        {
            portraitContentWidth = Mathf.Clamp(artPixels, 0, ReferenceWidth);
            fitPortraitContentLens = portraitContentWidth > 0 && matchLensToZoom;
        }

        /// <summary>True while a portrait screen is filled with world at the content width's zoom.</summary>
        public bool FillsPortrait => fillPortraitWorld;

        /// <summary>
        /// Turns the portrait fill (see InitializeForWorldMap) on or off after
        /// initialisation, for example for one battle. Landscape framing is the
        /// same either way; turning it off restores the 320x180 windowbox.
        /// </summary>
        public void SetFillPortrait(bool fill)
        {
            if (disposed || fillPortraitWorld == fill)
                return;
            fillPortraitWorld = fill;
            if (!fill && createdPixelCamera != null)
            {
                createdPixelCamera.refResolutionX = ReferenceWidth;
                createdPixelCamera.refResolutionY = ReferenceHeight;
                createdPixelCamera.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;
            }
            RefreshFraming();
        }

        /// <summary>
        /// The world pixels a landscape screen of width x height shows: the
        /// largest whole zoom that fits the 320x180 view, and as many more
        /// whole pixels as the screen has room for at that zoom.
        /// </summary>
        public static Vector2Int LandscapeWorldView(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return new Vector2Int(ReferenceWidth, ReferenceHeight);
            int zoom = Mathf.Max(1, Mathf.Min(width / ReferenceWidth, height / ReferenceHeight));
            return new Vector2Int(Mathf.Max(ReferenceWidth, width / zoom),
                Mathf.Max(ReferenceHeight, height / zoom));
        }

        /// <summary>
        /// The same view, never wider or taller than the map it frames
        /// (in world pixels). A near-square desktop window (about 1251 to
        /// 1279 pixels a side, still the 3x zoom) would otherwise see past
        /// the top and bottom of the 26-tile M04 wharf. A map no larger than
        /// the 320x180 reference keeps the reference view. Capped reports
        /// whether the map trimmed the view, so the camera windowboxes it.
        /// </summary>
        public static Vector2Int LandscapeWorldView(int width, int height,
            int mapPixelWidth, int mapPixelHeight, out bool capped)
        {
            Vector2Int view = LandscapeWorldView(width, height);
            int cappedX = mapPixelWidth > 0 ? Mathf.Max(ReferenceWidth, Mathf.Min(view.x, mapPixelWidth)) : view.x;
            int cappedY = mapPixelHeight > 0 ? Mathf.Max(ReferenceHeight, Mathf.Min(view.y, mapPixelHeight)) : view.y;
            capped = cappedX != view.x || cappedY != view.y;
            return new Vector2Int(cappedX, cappedY);
        }

        /// <summary>The orthographic half height that view gives (world units).</summary>
        public static float LandscapeWorldHalfHeight(int width, int height) =>
            LandscapeWorldView(width, height).y / (2f * PixelsPerUnit);

        public void RefreshFraming()
        {
            if (sceneCamera == null || player == null || framingTarget == null)
                return;

            // The visible trial corners are authored at local +/-8.1 X and
            // +/-3.2 Y. For a relocated, rotated or scaled room, those edges
            // must be enclosed in WORLD screen axes, not the old local X
            // assumption. Cinemachine still owns the camera pose and lens.
            float aspect = FiniteOrDefault(sceneCamera.aspect, 16f / 9f);
            if (aspect <= 0f)
                aspect = 16f / 9f;
            float portraitClampSize = 0f;
            float landscapeClampSize = 0f;
            if ((fillPortraitWorld || worldMapFraming) && createdPixelCamera != null && createdPixelCamera.enabled)
            {
                // Camera.pixelWidth can describe the previously cropped viewport.
                // Use the actual target's dimensions when resizing or rendering offscreen.
                var target = sceneCamera.targetTexture;
                int width = target != null ? target.width : Screen.width;
                int height = target != null ? target.height : Screen.height;
                bool portrait = width > 0 && height > width;
                if (portrait && fillPortraitWorld)
                {
                    aspect = (float)width / height;
                    int nativeWidth = Mathf.Clamp(
                        Mathf.Max(Mathf.FloorToInt(ReferenceHeight * aspect), portraitContentWidth),
                        1, ReferenceWidth);
                    SetPixelView(nativeWidth, ReferenceHeight, PixelPerfectCamera.CropFrame.None);
                    // Budget pan against the larger of the authored lens and the
                    // no-crop integer zoom's actual vertical extent.
                    int zoom = Mathf.Max(1, Mathf.Min(width / nativeWidth, height / ReferenceHeight));
                    portraitClampSize = height / (2f * PixelsPerUnit * zoom);
                }
                else if (!portrait && worldMapFraming && width > 0 && height > 0)
                {
                    // Ultrawide, 4:3 and 16:10 screens see more world at the
                    // same whole zoom instead of a 320x180 window in black bars
                    // (DISPLAY-003). Exact 16:9 multiples are unchanged.
                    // Never past the map's own edges (near-square windows).
                    Vector3 mapX = trialRoot.TransformVector(new Vector3(
                        Mathf.Max(0.01f, FiniteOrDefault(trialHalfExtents.x, 8.1f)), 0f, 0f));
                    Vector3 mapY = trialRoot.TransformVector(new Vector3(
                        0f, Mathf.Max(0.01f, FiniteOrDefault(trialHalfExtents.y, 3.2f)), 0f));
                    int mapPixelWidth = Mathf.FloorToInt(2f * (Mathf.Abs(mapX.x) + Mathf.Abs(mapY.x)) * PixelsPerUnit);
                    int mapPixelHeight = Mathf.FloorToInt(2f * (Mathf.Abs(mapX.y) + Mathf.Abs(mapY.y)) * PixelsPerUnit);
                    Vector2Int view = LandscapeWorldView(width, height,
                        mapPixelWidth, mapPixelHeight, out bool cappedByMap);
                    bool reference = view.x == ReferenceWidth && view.y == ReferenceHeight;
                    SetPixelView(view.x, view.y, reference || cappedByMap
                        ? PixelPerfectCamera.CropFrame.Windowbox : PixelPerfectCamera.CropFrame.None);
                    aspect = (float)view.x / view.y;
                    landscapeClampSize = view.y / (2f * PixelsPerUnit);
                }
                else
                {
                    SetPixelView(ReferenceWidth, ReferenceHeight, PixelPerfectCamera.CropFrame.Windowbox);
                }
            }
            float trialHalfWidth = Mathf.Max(0.01f,
                FiniteOrDefault(trialHalfExtents.x, 8.1f));
            float trialHalfHeight = Mathf.Max(0.01f,
                FiniteOrDefault(trialHalfExtents.y, 3.2f));
            float edgeMargin = Mathf.Max(0f,
                FiniteOrDefault(trialEdgeMargin, 0.12f));
            Vector3 trialX = trialRoot.TransformVector(new Vector3(trialHalfWidth, 0f, 0f));
            Vector3 trialY = trialRoot.TransformVector(new Vector3(0f, trialHalfHeight, 0f));
            float worldHalfWidth = Mathf.Abs(trialX.x) + Mathf.Abs(trialY.x);
            float worldHalfHeight = Mathf.Abs(trialX.y) + Mathf.Abs(trialY.y);
            // Fit the rotated visible corners, but preserve the established
            // unrotated 8.5-unit square viewport. The older blanket 0.85
            // slack enlarged that square view to 9.07 and regressed the
            // live ORK battle's camera contract.
            // Horizontal and vertical padding include the 0.12 edge margin.
            float desiredSize = worldMapFraming
                ? ReferenceHeight / (2f * PixelsPerUnit)
                : Mathf.Max(ReferenceHeight / (2f * PixelsPerUnit),
                    worldHalfHeight + edgeMargin + 0.5f,
                    (worldHalfWidth + edgeMargin + 0.28f) / aspect);
            float visibleHalfHeight = Mathf.Max(desiredSize, portraitClampSize);
            // With no crop the Pixel Perfect extension otherwise rounds the landscape
            // lens to a higher integer zoom, even though pan used the wider portrait view.
            if ((fitPortraitLens || fitPortraitContentLens) && portraitClampSize > 0f)
                desiredSize = portraitClampSize;
            // The same holds for a landscape screen that is taller than 16:9:
            // a 5.625 lens on 960x720 would round to 4x and crop the sides.
            if (landscapeClampSize > 0f)
                desiredSize = visibleHalfHeight = landscapeClampSize;
            float availablePanX = worldMapFraming
                ? Mathf.Max(0f, worldHalfWidth - visibleHalfHeight * aspect - edgeMargin)
                : Mathf.Max(0f, desiredSize * aspect - worldHalfWidth - edgeMargin);
            float availablePanY = worldMapFraming
                ? Mathf.Max(0f, worldHalfHeight - visibleHalfHeight - edgeMargin)
                : Mathf.Max(0f, desiredSize - worldHalfHeight - edgeMargin);
            Vector2 sourceWorld = playerBody != null ? playerBody.position :
                (Vector2)player.position;
            Vector3 sourceLocal = trialRoot.InverseTransformPoint(sourceWorld);
            float followX = FiniteOrDefault(followFactors.x, 0.14f);
            float followY = FiniteOrDefault(followFactors.y, 0.15f);
            float maxFollowX = Mathf.Max(0f,
                FiniteOrDefault(maxFollowOffsets.x, 0.85f));
            float maxFollowY = Mathf.Max(0f,
                FiniteOrDefault(maxFollowOffsets.y, 0.5f));
            Vector3 followWorld = trialRoot.TransformVector(new Vector3(
                Mathf.Clamp(sourceLocal.x * followX, -maxFollowX, maxFollowX),
                Mathf.Clamp(sourceLocal.y * followY, -maxFollowY, maxFollowY), 0f)) +
                new Vector3(framingBias.x, framingBias.y, 0f);
            // Quantize and clamp BOTH screen-axis pans after transforming to
            // world space: a local X follow becomes world Y at 90 degrees.
            // Clamping before rotation let a far exit leave the screen.
            // The scene root can move by a fractional world pixel when the
            // authored trial is translated or rotated. Snap the FINAL world
            // target, not just its local follow delta, without allowing the
            // camera to pan beyond the visible room's world-axis margins.
            Vector3 roomOrigin = trialRoot.position;
            float x = PixelSafeWorldPan(roomOrigin.x, followWorld.x, availablePanX);
            float y = PixelSafeWorldPan(roomOrigin.y, followWorld.y, availablePanY);
            framingTarget.position = new Vector3(x, y, roomOrigin.z);

            if (virtualCamera == null)
                return;
            var lens = virtualCamera.Lens;
            if (Mathf.Approximately(lens.OrthographicSize, desiredSize))
                return;
            lens.OrthographicSize = desiredSize;
            virtualCamera.Lens = lens;
        }

        private void SetPixelView(int width, int height, PixelPerfectCamera.CropFrame crop)
        {
            if (createdPixelCamera.refResolutionX != width)
                createdPixelCamera.refResolutionX = width;
            if (createdPixelCamera.refResolutionY != height)
                createdPixelCamera.refResolutionY = height;
            if (createdPixelCamera.cropFrame != crop)
                createdPixelCamera.cropFrame = crop;
        }

        // Choose a whole WORLD pixel inside the actual world-axis pan range.
        // Quantizing only the follow delta leaves half-pixel camera targets
        // when a scene root is moved to a fractional world coordinate.
        internal static float PixelSafeWorldPan(float origin, float delta, float maxPan)
        {
            if (float.IsNaN(origin) || float.IsInfinity(origin))
                return 0f;
            float limit = Mathf.Max(0f, FiniteOrDefault(maxPan, 0f));
            float safeDelta = FiniteOrDefault(delta, 0f);
            int minPixel = Mathf.CeilToInt((origin - limit) * PixelsPerUnit);
            int maxPixel = Mathf.FloorToInt((origin + limit) * PixelsPerUnit);
            if (minPixel > maxPixel)
                return origin; // No complete pixel fits; never crop the room.
            int targetPixel = Mathf.RoundToInt((origin + safeDelta) * PixelsPerUnit);
            return (float)Mathf.Clamp(targetPixel, minPixel, maxPixel) / PixelsPerUnit;
        }

        // Preserve the existing isolated relative-pan contract for smoke
        // validation and non-translated callers. The live camera above uses
        // PixelSafeWorldPan so relocated rooms snap in world coordinates.
        internal static float PixelSafeHorizontalPan(float target, float maxPan)
        {
            int maxPixels = Mathf.Max(0, Mathf.FloorToInt(maxPan * PixelsPerUnit));
            int pixels = Mathf.Clamp(Mathf.RoundToInt(target * PixelsPerUnit),
                -maxPixels, maxPixels);
            return (float)pixels / PixelsPerUnit;
        }

        private void LateUpdate()
        {
            RefreshFraming();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (virtualCamera != null)
            {
                virtualCamera.Priority = 0;
                virtualCamera.enabled = false;
                DestroyOwned(virtualCamera.gameObject);
            }
            if (createdBrain != null)
            {
                createdBrain.enabled = false;
                DestroyOwned(createdBrain);
                createdBrain = null;
            }
            if (createdPixelCamera != null)
            {
                createdPixelCamera.enabled = false;
                DestroyOwned(createdPixelCamera);
                createdPixelCamera = null;
            }
            sceneCamera = null;
            player = null;
            playerBody = null;
            trialRoot = null;
            framingTarget = null;
            virtualCamera = null;
        }

        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }

        private void OnDestroy() { Dispose(); }
    }
}
