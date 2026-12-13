#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// GameView frame capture for story, map and title evidence
    /// (<c>artifacts/p0/story</c>). Owned by no scene: mainline tests capture
    /// through here instead of the Echo Well trial's smoke host, which keeps
    /// only its trial-specific capture.
    /// </summary>
    public static class RpgFrameCapture
    {
        public static void CaptureWhitewater(WhitewaterPrelude prelude, string stage)
        {
            var canvas = prelude.GetComponentsInChildren<Canvas>(true).SingleOrDefault(
                candidate => candidate.gameObject.name == "S00 Whitewater playable canvas");
            WhitewaterCrossingWorld world = prelude.CrossingWorld;
            if (world != null && world.WorldCamera != null)
                CaptureWorldWithCanvas(world, canvas, stage);
            else
                CaptureStoryCanvas(canvas, stage);
        }

        /// <summary>
        /// Screen shapes other than 16:9 that every fitted scene is captured
        /// at: ultrawide 21:9 (2560x1080, 3440x1440), 16:10 laptops
        /// (1920x1200, 2560x1600) and 4:3. Sizes are the logical canvas the
        /// shared Expand fit gives them, at 1x.
        /// </summary>
        public static readonly (int Width, int Height, string Name)[] ScreenShapes =
        {
            (1280, 540, "21x9"), (960, 600, "16x10"), (960, 720, "4x3"),
        };

        /// <summary>Capture the S00 world and its canvas as a screen of another shape.</summary>
        public static void CaptureWhitewaterAt(WhitewaterPrelude prelude, string stage, int width, int height)
        {
            var canvas = prelude.GetComponentsInChildren<Canvas>(true).SingleOrDefault(
                candidate => candidate.gameObject.name == "S00 Whitewater playable canvas");
            CaptureWorldWithCanvas(prelude.CrossingWorld, canvas, stage, width, height);
        }

        // The live S00 is the tile-map world camera plus the dialogue canvas
        // on top. Render both through the world camera in one pass: the
        // overlay canvas is briefly presented on that camera, as the real
        // overlay is omitted by Camera.Render().
        public static void CaptureWorldWithCanvas(RpgStageWorld world, Canvas canvas, string stage) =>
            CaptureWorldWithCanvas(world, canvas, stage, 960, 540);

        /// <summary>
        /// Capture the world and canvas as a screen of width x height logical
        /// pixels. Sizes other than 960x540 give the canvas the size the
        /// shared Expand fit gives that screen shape (the views lay out for
        /// that shape first: see ScreenShapes).
        /// </summary>
        public static void CaptureWorldWithCanvas(RpgStageWorld world, Canvas canvas, string stage,
            int width, int height, Action<int, int> beforeRender = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            Require(world != null && world.WorldCamera != null,
                $"GameView evidence needs the live crossing world camera: {stage}");
            Require(width >= 960 && height >= 540,
                $"Captures cover at least the 960x540 reference area: {stage}");
            bool reshaped = width != 960 || height != 540;
            CanvasScaler scaler = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
            CanvasScaler.ScaleMode previousScaleMode = scaler != null ? scaler.uiScaleMode : default;
            float previousScaleFactor = scaler != null ? scaler.scaleFactor : 1f;
            Camera camera = world.WorldCamera;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previousActive = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            Rect previousViewport = camera.rect;
            Vector3 previousPosition = camera.transform.position;
            RenderMode previousMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera previousCamera = canvas != null ? canvas.worldCamera : null;
            float previousPlane = canvas != null ? canvas.planeDistance : 100f;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            // Frame exactly the 320x180 reference view the player sees at the
            // whole zoom this target gives, through the live Pixel Perfect
            // camera. Disabling it rendered visibly soft pixels that players
            // never see (DISPLAY-002), so it stays on, set to this target.
            var pixelPerfect = camera.GetComponent<PixelPerfectCamera>();
            bool pixelPerfectWasEnabled = pixelPerfect != null && pixelPerfect.enabled;
            int previousRefX = pixelPerfect != null ? pixelPerfect.refResolutionX : 0;
            int previousRefY = pixelPerfect != null ? pixelPerfect.refResolutionY : 0;
            PixelPerfectCamera.CropFrame previousCrop = pixelPerfect != null ? pixelPerfect.cropFrame : default;
            float previousSize = camera.orthographicSize;
            try
            {
                world.Sync();
                // Lights made or switched on this frame (a time-of-day change
                // just before the capture) would otherwise wait for their
                // first LateUpdate.
                world.RefreshLights();
                // Clamp the framing for the 16:9 capture, not for whatever
                // aspect the editor's Game view has: otherwise a target near
                // the map edge shows background beyond the map.
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                world.SnapCameraToFocus();
                // Pixel Perfect shows the 320x180 view at the largest whole
                // zoom that fits, and the rest of a screen of another shape
                // as extra world around it.
                int zoom = Mathf.Max(1, Mathf.Min(width / 320, height / 180));
                camera.orthographicSize = height / (2f * RpgCameraRig.PixelsPerUnit * zoom);
                if (pixelPerfect != null)
                {
                    // A reference of target / zoom makes it pick exactly this
                    // zoom; no crop keeps the extra world of other shapes.
                    pixelPerfect.refResolutionX = width / zoom;
                    pixelPerfect.refResolutionY = height / zoom;
                    pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
                    pixelPerfect.enabled = true;
                    // Resolve its lens and viewport against this target before
                    // the canvas is laid out on the camera.
                    camera.Render();
                }
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                }
                if (reshaped && scaler != null)
                {
                    // The capture target is exactly the logical canvas: 1x.
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 1f;
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
                beforeRender?.Invoke(width, height);
                FinishStoryCaptureLayout(canvas);
                camera.Render();

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                var colors = frame.GetPixels32().Where((_, index) => index % 173 == 0).Distinct();
                Require(colors.Take(7).Count() == 7,
                    $"The GameView capture was blank or incomplete: {stage}");
                const string directory = "artifacts/p0/story";
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, stage + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                if (canvas != null)
                {
                    canvas.renderMode = previousMode;
                    canvas.worldCamera = previousCamera;
                    canvas.planeDistance = previousPlane;
                }
                if (reshaped && scaler != null)
                {
                    scaler.uiScaleMode = previousScaleMode;
                    scaler.scaleFactor = previousScaleFactor;
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
                camera.targetTexture = previousTarget;
                camera.rect = previousViewport;
                camera.transform.position = previousPosition;
                camera.orthographicSize = previousSize;
                camera.ResetAspect();
                if (pixelPerfect != null)
                {
                    pixelPerfect.refResolutionX = previousRefX;
                    pixelPerfect.refResolutionY = previousRefY;
                    pixelPerfect.cropFrame = previousCrop;
                    pixelPerfect.enabled = pixelPerfectWasEnabled;
                    // URP Pixel Perfect installs a snapped view matrix on render.
                    // Restore pose-driven projection between renders, not the
                    // now-stale matrix for the photographed part of the map.
                    camera.ResetWorldToCameraMatrix();
                }
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(frame);
                else
                    UnityEngine.Object.DestroyImmediate(frame);
                Canvas.ForceUpdateCanvases();
            }
        }

        /// <summary>
        /// Render a test-only evidence camera, one no <see cref="RpgCameraRig"/>
        /// owns, the way the player's camera renders: through a temporary URP
        /// Pixel Perfect camera at 16 PPU, at the largest whole zoom of the
        /// 320x180 view that fits its target. A bare orthographic camera at the
        /// same size renders visibly soft pixels in these captures that players
        /// never see (DISPLAY-002, M8).
        /// </summary>
        public static void RenderPixelPerfect(Camera camera)
        {
            Require(camera != null && camera.orthographic && camera.targetTexture != null,
                "Pixel Perfect evidence needs an orthographic camera with a capture target.");
            Require(camera.GetComponent<PixelPerfectCamera>() == null,
                "A live Pixel Perfect camera captures through CaptureWorldWithCanvas.");
            RenderTexture target = camera.targetTexture;
            int zoom = Mathf.Max(1, Mathf.Min(target.width / RpgCameraRig.ReferenceWidth,
                target.height / RpgCameraRig.ReferenceHeight));
            var pixelPerfect = camera.gameObject.AddComponent<PixelPerfectCamera>();
            try
            {
                pixelPerfect.assetsPPU = RpgCameraRig.PixelsPerUnit;
                // A reference of target / zoom makes it pick exactly this zoom;
                // no crop keeps the extra world of other screen shapes.
                pixelPerfect.refResolutionX = target.width / zoom;
                pixelPerfect.refResolutionY = target.height / zoom;
                pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
                pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
                // The first render resolves its lens against this target.
                camera.Render();
                camera.Render();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(pixelPerfect);
                // It installs a snapped view matrix on render; go back to the
                // pose-driven one.
                camera.ResetWorldToCameraMatrix();
            }
        }

        /// <summary>Capture the authored world camera without disabling its live URP crop.</summary>
        public static void CaptureWorldWithNativePixelCrop(RpgStageWorld world, string stage, int width, int height,
            bool requirePictureAtVerticalEdges = false, Action<Camera> inspectRenderedCamera = null,
            Canvas overlayCanvas = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            Require(world != null && world.WorldCamera != null && width > 0 && height > 0,
                $"Native crop evidence needs the live world camera and a positive target: {stage}");
            Camera camera = world.WorldCamera;
            var pixelPerfect = camera.GetComponent("PixelPerfectCamera") as Behaviour;
            Require(pixelPerfect != null && pixelPerfect.enabled,
                $"Native crop evidence must leave the real Pixel Perfect controller active: {stage}");

            var target = RenderTexture.GetTemporary(width, height, 24);
            var previousActive = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            Vector3 previousPosition = camera.transform.position;
            Rect previousRect = camera.rect;
            float previousSize = camera.orthographicSize;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            var scaler = overlayCanvas != null ? overlayCanvas.GetComponent<CanvasScaler>() : null;
            bool oldScalerEnabled = scaler != null && scaler.enabled;
            float oldScale = overlayCanvas != null ? overlayCanvas.scaleFactor : 1f;
            RenderMode oldMode = overlayCanvas != null ? overlayCanvas.renderMode : default;
            Camera oldUiCamera = overlayCanvas != null ? overlayCanvas.worldCamera : null;
            float oldPlane = overlayCanvas != null ? overlayCanvas.planeDistance : 1f;
            try
            {
                world.Sync();
                world.RefreshLights();
                camera.targetTexture = target;
                camera.ResetAspect();
                world.SnapCameraToFocus();
                // The crop may leave some pixels outside its viewport. Clear the
                // temporary target first so those pixels never contain old frames.
                RenderTexture.active = target;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = previousActive;
                void ReportCompositionGeometry(string checkpoint)
                {
                    if (overlayCanvas == null) return;
                    Debug.Log($"RPG_NATIVE_COMPOSITION {stage} {checkpoint} screen={Screen.width}x{Screen.height} target={target.width}x{target.height} " +
                        $"cameraRect={camera.pixelRect} lens={camera.orthographicSize:R} projection={camera.projectionMatrix.m00:R},{camera.projectionMatrix.m11:R} " +
                        $"canvasRect={overlayCanvas.pixelRect} rootRect={((RectTransform)overlayCanvas.transform).rect} mode={overlayCanvas.renderMode} scale={overlayCanvas.scaleFactor:R}");
                }
                if (overlayCanvas != null)
                {
                    Require(scaler != null && overlayCanvas.isActiveAndEnabled && overlayCanvas.isRootCanvas,
                        $"Native composition needs the active authored root Canvas and scaler: {stage}");
                    ReportCompositionGeometry("before-native-warmup");
                    // Resolve the live Pixel Perfect camera against this real
                    // destination before sizing the screen-camera Canvas.
                    camera.Render();
                    ReportCompositionGeometry("after-native-warmup");
                    overlayCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    overlayCanvas.worldCamera = camera;
                    overlayCanvas.planeDistance = 1f;
                    scaler.enabled = false;
                    overlayCanvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                        height / scaler.referenceResolution.y);
                    FinishStoryCaptureLayout(overlayCanvas);
                    ReportCompositionGeometry("canvas-ready");
                }
                // Do not prescribe a viewport or replace the orthographic lens.
                // Unlike the logical-layout frame, this probe leaves URP crop on.
                camera.Render();
                ReportCompositionGeometry("after-composed-render");
                if (overlayCanvas == null) inspectRenderedCamera?.Invoke(camera);
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                Color32[] pixels = frame.GetPixels32();
                Require(pixels.Where((_, i) => i % 59 == 0).Distinct().Take(7).Count() == 7,
                    $"Native crop evidence was blank or incomplete: {stage}");
                if (requirePictureAtVerticalEdges)
                {
                    // Cropping produces entirely black outer rows; the authored
                    // dusk/night sky clear colour is not (0,0,0). Detect bars,
                    // not expected dark pixels or paper-thin edge rounding.
                    bool HasPicture(int row)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            Color32 pixel = pixels[row * width + x];
                            if (pixel.r != 0 || pixel.g != 0 || pixel.b != 0)
                                return true;
                        }
                        return false;
                    }
                    int inset = Mathf.Min(4, (height - 1) / 2);
                    Require(HasPicture(inset) && HasPicture(height - 1 - inset),
                        $"Unexpected black top/bottom bars in the authored viewport: {stage}");
                }
                const string directory = "artifacts/p0/story";
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, stage + ".png"), frame.EncodeToPNG());
                if (overlayCanvas != null) inspectRenderedCamera?.Invoke(camera);
            }
            finally
            {
                if (overlayCanvas != null)
                {
                    overlayCanvas.renderMode = oldMode;
                    overlayCanvas.worldCamera = oldUiCamera;
                    overlayCanvas.planeDistance = oldPlane;
                    if (scaler != null) scaler.enabled = oldScalerEnabled;
                    overlayCanvas.scaleFactor = oldScale;
                }
                camera.targetTexture = previousTarget;
                camera.rect = previousRect;
                camera.ResetAspect();
                world.SnapCameraToFocus();
                camera.transform.position = previousPosition;
                camera.orthographicSize = previousSize;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(frame);
                else
                    UnityEngine.Object.DestroyImmediate(frame);
                if (overlayCanvas != null) Canvas.ForceUpdateCanvases();
            }
        }

        private static void FinishStoryCaptureLayout(Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            if (canvas == null)
                return;
            // For evidence only: finish the current page after the capture
            // size is established. Direct stage and overlay captures must
            // both show the full text instead of an in-progress typewriter frame.
            RpgDialoguePager.RevealPages(canvas.transform);
            Canvas.ForceUpdateCanvases();
        }

        // The tile-map world a story canvas is played over, if any.
        private static RpgStageWorld PresentingWorld(Canvas canvas)
        {
            RpgStageWorld world = null;
            if (canvas != null && canvas.transform.parent != null)
            {
                foreach (RpgStageWorld candidate in
                    canvas.transform.parent.GetComponentsInChildren<RpgStageWorld>(false))
                {
                    if (candidate == null || candidate.IsDisposed || candidate.WorldCamera == null)
                        continue;
                    if (candidate.Presents(canvas))
                    {
                        world = candidate;
                        break;
                    }
                    if (world == null && candidate.HostsScene)
                        world = candidate;
                }
            }
            return world;
        }

        /// <summary>
        /// Capture a story scene played over a tile-map world as a screen of
        /// another shape (see ScreenShapes); the scene lays itself out for
        /// that shape first.
        /// </summary>
        public static void CaptureStoryCanvasAt(Canvas canvas, string stage, int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            RpgStageWorld world = PresentingWorld(canvas);
            Require(world != null, $"Screen-shape captures need the scene's world: {stage}");
            CaptureWorldWithCanvas(world, canvas, stage, width, height);
        }

        public static void CaptureStoryCanvas(Canvas canvas, string stage)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            // A story scene that plays in a tile-map world (S00, M00) is
            // captured as the player sees it: world camera plus its canvas.
            // A scene that plays on location (over a held town walk) is a
            // sibling of that world's owner and is captured the same way.
            RpgStageWorld world = PresentingWorld(canvas);
            if (world != null)
            {
                CaptureWorldWithCanvas(world, canvas, stage);
                return;
            }
            CaptureOverlayCanvasAt(canvas, stage, 960, 540);
        }

        /// <summary>
        /// Capture a live ScreenSpaceOverlay canvas (such as the title menu)
        /// at another screen shape. The caller lays the canvas out for that
        /// aspect first; CanvasScaler follows the evidence target size.
        /// </summary>
        public static void CaptureOverlayCanvasAt(Canvas canvas, string stage, int width, int height) =>
            CaptureOverlayCanvasAt(canvas, stage, width, height, false);

        internal static void CaptureOverlayCanvasAt(Canvas canvas, string stage, int width, int height,
            bool isolateTrialHud)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            Require(canvas != null && canvas.isActiveAndEnabled &&
                canvas.renderMode == RenderMode.ScreenSpaceOverlay,
                $"GameView evidence must come from the live story canvas: {stage}");

            // Use the real runtime UGUI canvas. Temporarily present it on an
            // evidence camera because an overlay is omitted by Camera.Render().
            var cameraObject = new GameObject("Story UI evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previousActive = RenderTexture.active;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            float previousPlane = canvas.planeDistance;
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                // Keep world sprites out of the isolated HUD evidence camera.
                // Unlike the live world camera this has no Pixel Perfect component.
                camera.transform.position = isolateTrialHud
                    ? new Vector3(10000f, 10000f, -10f)
                    : new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                FinishStoryCaptureLayout(canvas);
                camera.Render();

                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                var colors = frame.GetPixels32().Where((_, index) => index % 173 == 0).Distinct();
                Require(colors.Take(7).Count() == 7,
                    $"The GameView capture was blank or incomplete: {stage}");
                string directory = isolateTrialHud ? "artifacts/p0/trial" : "artifacts/p0/story";
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, stage + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                camera.targetTexture = null;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(frame);
                    UnityEngine.Object.Destroy(cameraObject);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(frame);
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                }
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
#endif
