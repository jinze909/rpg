#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Title and overlay occlusion probes: which exploration effects must stay
    /// dormant behind the title menu, and which world renderers the overlay
    /// evidence camera would draw over an overlay canvas's buttons. Owned by
    /// no scene: mainline title tests probe through here instead of the Echo
    /// Well trial's smoke host, which keeps only its trial-specific checks.
    /// </summary>
    public static class RpgTitleOverlayProbes
    {
        /// <summary>
        /// The exploration-scoped world effects that used to treat the Bootstrap
        /// title host's PartyMovement2D as a live exploration scene.
        /// </summary>
        public static void RequireTitleExplorationEffectsDormant()
        {
            Require(RpgTitleEntrance.AnyTitleMenuVisible, "The title menu must be shown while checking its effects.");
            Require(!UnityEngine.Object.FindObjectsByType<RpgLiveCoastalBreezePetalsAndLeavesOverhaul>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Any(petals => petals.IsExplorationVisible),
                "No coastal petals or leaves may drift over the title.");
            Require(!UnityEngine.Object.FindObjectsByType<RpgLiveCoastalSeabirdGlidersOverhaul>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Any(birds => birds.IsFlockVisible),
                "No seabird flock may glide over the title.");
            Require(!UnityEngine.Object.FindObjectsByType<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Any(ambient => ambient.IsActive),
                "No fireflies or sea mist may drift over the title.");
            Require(!UnityEngine.Object.FindObjectsByType<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Any(clouds => clouds.IsExplorationActive),
                "No exploration cloud shadows may cross the title.");
            Require(UnityEngine.Object.FindObjectsByType<RpgLiveTreasureGleamAnimator>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0,
                "No relic gleam may be attached while the title is shown.");
            Require(UnityEngine.Object.FindObjectsByType<RpgLiveWaterShimmerZoneAnimator>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0,
                "No water shimmer pool may be attached while the title is shown.");
            Require(!UnityEngine.Object.FindObjectsByType<RpgLiveHarborLanternZoneAnimator>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Any(zone => zone.AreLanternsVisible),
                "No floating harbor lantern may show over the title.");
            Require(!UnityEngine.Object.FindObjectsByType<PartyMovement2D>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(mover => mover.transform.Find(RpgLiveWorldStreetlampLight2DOverhaul.HeroAuraName) != null),
                "The title host must not carry the exploring hero's lantern light.");
        }

        /// <summary>
        /// Every enabled world renderer the overlay evidence camera would draw
        /// over a title button, at each captured title shape (16:9, portrait
        /// 0.6 and 32:9). Restores the 16:9 title layout. There is no allow-list:
        /// Bootstrap has no authored world art, so every hit is a mis-scoped effect.
        /// </summary>
        public static string[] WorldRenderersOverTitleButtons(RpgTitleEntrance entrance)
        {
            Require(entrance != null, "A title entrance is required.");
            Canvas canvas = entrance.GetComponentInChildren<Canvas>();
            var hits = new List<string>();
            (float aspect, int width, int height)[] shapes =
            {
                (16f / 9f, 960, 540),
                (0.6f, 324, 540),
                (32f / 9f, 1920, 540),
            };
            try
            {
                foreach (var shape in shapes)
                {
                    entrance.LayoutForViewportAspect(shape.aspect);
                    Canvas.ForceUpdateCanvases();
                    hits.AddRange(WorldRenderersOverOverlayButtons(canvas, shape.width, shape.height)
                        .Select(hit => shape.width + "x" + shape.height + ": " + hit));
                }
            }
            finally
            {
                entrance.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();
            }
            return hits.ToArray();
        }

        /// <summary>
        /// The overlay evidence camera (<see cref="RpgFrameCapture.CaptureOverlayCanvasAt"/>)
        /// sits at the world origin and draws the canvas layer, so world
        /// sprites sort against the canvas there. Lists each enabled world
        /// SpriteRenderer (with a sprite and visible alpha) or ParticleSystem
        /// with live particles that this camera would draw over one of the
        /// canvas's active buttons when presented at <paramref name="width"/> x
        /// <paramref name="height"/>. Without a graphics device the probe uses
        /// the live screen shape instead of a render target of that size.
        /// </summary>
        public static string[] WorldRenderersOverOverlayButtons(Canvas canvas, int width, int height)
        {
            Require(canvas != null && canvas.isActiveAndEnabled &&
                canvas.renderMode == RenderMode.ScreenSpaceOverlay,
                "The button probe needs the live ScreenSpaceOverlay canvas.");
            RectTransform[] buttons = canvas.GetComponentsInChildren<Button>(false)
                .Where(button => button.isActiveAndEnabled)
                .Select(button => (RectTransform)button.transform).ToArray();
            Require(buttons.Length > 0, "The overlay canvas has no active buttons to probe.");

            int cullingMask = 1 << canvas.gameObject.layer;
            var drawn = new List<Renderer>();
            foreach (SpriteRenderer sprite in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (sprite.enabled && sprite.sprite != null && sprite.color.a > 0.001f &&
                    (cullingMask & (1 << sprite.gameObject.layer)) != 0)
                    drawn.Add(sprite);
            }
            foreach (ParticleSystem system in UnityEngine.Object.FindObjectsByType<ParticleSystem>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var particles = system.GetComponent<ParticleSystemRenderer>();
                if (system.particleCount > 0 && particles != null && particles.enabled &&
                    (cullingMask & (1 << system.gameObject.layer)) != 0)
                    drawn.Add(particles);
            }
            if (drawn.Count == 0)
                return Array.Empty<string>();

            bool hasDevice = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            var cameraObject = new GameObject("Title button occlusion probe camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            RenderTexture target = hasDevice ? RenderTexture.GetTemporary(width, height, 24) : null;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            float previousPlane = canvas.planeDistance;
            var hits = new List<string>();
            try
            {
                // Same presentation as RpgFrameCapture.CaptureOverlayCanvasAt.
                camera.cullingMask = cullingMask;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();

                var view = new Rect(0f, 0f, 1f, 1f);
                var corners = new Vector3[4];
                var buttonRects = buttons.Select(button =>
                {
                    button.GetWorldCorners(corners);
                    Vector3 low = camera.WorldToViewportPoint(corners[0]);
                    Vector3 high = camera.WorldToViewportPoint(corners[2]);
                    return (name: button.name, rect: Rect.MinMaxRect(low.x, low.y, high.x, high.y));
                }).ToArray();
                foreach (Renderer renderer in drawn)
                {
                    Bounds bounds = renderer.bounds;
                    Vector3 low = camera.WorldToViewportPoint(bounds.min);
                    Vector3 high = camera.WorldToViewportPoint(bounds.max);
                    float depth = camera.WorldToViewportPoint(bounds.center).z;
                    var area = Rect.MinMaxRect(
                        Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y),
                        Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
                    if (depth < camera.nearClipPlane || depth > camera.farClipPlane || !area.Overlaps(view))
                        continue;
                    foreach (var button in buttonRects)
                    {
                        if (area.Overlaps(button.rect))
                            hits.Add(DescribeRenderer(renderer) + " over " + button.name);
                    }
                }
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                camera.targetTexture = null;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(cameraObject);
                else
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                Canvas.ForceUpdateCanvases();
            }
            return hits.ToArray();
        }

        private static string DescribeRenderer(Renderer renderer)
        {
            var path = new List<string>();
            for (Transform node = renderer.transform; node != null; node = node.parent)
                path.Insert(0, node.name);
            return renderer.GetType().Name + " " + string.Join("/", path) +
                " (" + renderer.gameObject.scene.name + ")";
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
#endif
