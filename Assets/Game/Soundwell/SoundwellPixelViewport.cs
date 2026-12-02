using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rpg.Soundwell
{
    internal static class SoundwellPixelViewport
    {
        internal static void Fit(Camera camera, float reservedBottomPixels, float reservedTopPixels,
            Vector2Int minimumLogicalSize)
        {
            if (camera == null)
                return;

            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            int padding = Mathf.Min((height - 1) / 2,
                Mathf.CeilToInt(Mathf.Max(reservedBottomPixels, reservedTopPixels)) + 2);
            int drawableHeight = height - 2 * padding;
            // The role battle spans x=37..45 around camera x=41 plus the full
            // beast sprite width. Requiring at least 192 logical px (12 world
            // units at 16 PPU, x in [35, 47]) prevents narrow portrait windows
            // (320x800) from selecting 2x zoom (160 logical px, [36, 46]) and
            // clipping the beast, while keeping 960x540 at 2x zoom.
            int minLogicalWidth = Mathf.Max(192, minimumLogicalSize.x);
            int zoom = Mathf.Max(1, Mathf.Min(width / minLogicalWidth,
                drawableHeight / minimumLogicalSize.y));

            // URP recomputes zoom against the entire back buffer. Use a reference
            // width that prevents it selecting the next integer scale and
            // drawing the arena into the reserved HUD bands.
            int viewWidth = width / zoom;
            int viewHeight = drawableHeight / zoom;
            var pixelCamera = camera.GetComponent<PixelPerfectCamera>();
            if (pixelCamera != null)
            {
                pixelCamera.refResolutionX = viewWidth;
                pixelCamera.refResolutionY = viewHeight;
                pixelCamera.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;
            }

            // Make the matching viewport and lens available before the next render.
            // The URP camera derives these same values from the windowbox settings.
            int pixelWidth = viewWidth * zoom;
            int pixelHeight = viewHeight * zoom;
            camera.pixelRect = new Rect((width - pixelWidth) / 2, (height - pixelHeight) / 2,
                pixelWidth, pixelHeight);
            int pixelsPerUnit = pixelCamera != null ? pixelCamera.assetsPPU : SoundwellCameraRig.PixelsPerUnit;
            camera.orthographicSize = viewHeight / (2f * pixelsPerUnit);
        }
    }
}
