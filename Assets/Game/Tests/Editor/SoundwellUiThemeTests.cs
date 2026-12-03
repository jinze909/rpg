using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class SoundwellUiThemeTests
    {
        [Test]
        public void CreateOverlayCanvasConfiguresStandardResolutionAndSafeTeardown()
        {
            var root = new GameObject("UiTheme canvas test");
            GameObject canvasObject = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    SoundwellUiTheme.CreateOverlayCanvas(null, "Missing parent", 100, out _));
                Assert.Throws<ArgumentException>(() =>
                    SoundwellUiTheme.CreateOverlayCanvas(root.transform, " ", 100, out _));

                canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                    root.transform, "Shared test canvas", 132, out RectTransform authored);
                var canvas = canvasObject.GetComponent<Canvas>();
                var scaler = canvasObject.GetComponent<CanvasScaler>();

                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvas.sortingOrder, Is.EqualTo(132));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(authored.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));

                SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
                Assert.That(canvasObject == null, Is.True);
                SoundwellUiTheme.SafeDestroyCanvas(null);
            }
            finally
            {
                SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CreateButtonAndLabelUseThemeDefaultsWithoutRaycastLeaks()
        {
            var root = new GameObject("UiTheme controls test");
            GameObject canvasObject = null;
            try
            {
                canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                    root.transform, "Controls canvas", 133, out RectTransform authored);
                Text heading = SoundwellUiTheme.CreateLabel(
                    authored, 22, new Vector2(0f, 180f), new Vector2(600f, 40f));
                Button action = SoundwellUiTheme.CreateButton(
                    authored, "Shared action button", new Vector2(0f, -120f),
                    new Vector2(300f, 44f), 17, out Text buttonLabel);

                Assert.That(heading.raycastTarget, Is.False);
                Assert.That(heading.resizeTextForBestFit, Is.True);
                Assert.That(action.targetGraphic, Is.Not.Null);
                Assert.That(buttonLabel.raycastTarget, Is.False);
                Assert.That(buttonLabel.resizeTextMaxSize, Is.EqualTo(17));
            }
            finally
            {
                SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EditModeStoryCaptureResolvesPendingWhiteTintsAndRestoresRenderers()
        {
            var root = new GameObject("Story capture tint test");
            try
            {
                GameObject page = SoundwellUiTheme.CreateOverlayCanvas(
                    root.transform, "Capture canvas", 130, out RectTransform authored);
                var canvas = page.GetComponent<Canvas>();
                RectTransform panel = authored;
                Button Add(string name) => SoundwellUiTheme.CreateButton(panel, name, Vector2.zero,
                    new Vector2(200f, 40f), 16, out _);
                Button settled = Add("Already colored");
                Button normal = Add("Available");
                Button blocked = Add("Unavailable");
                blocked.interactable = false;
                CanvasRenderer settledRenderer = settled.targetGraphic.canvasRenderer;
                CanvasRenderer normalRenderer = normal.targetGraphic.canvasRenderer;
                CanvasRenderer blockedRenderer = blocked.targetGraphic.canvasRenderer;
                settledRenderer.SetColor(Color.gray);
                normalRenderer.SetColor(Color.white);
                blockedRenderer.SetColor(Color.white);

                using (SoundwellSmokeHost.ResolveEditModeButtonTints(canvas))
                {
                    Assert.That(settledRenderer.GetColor(), Is.EqualTo(Color.gray));
                    Assert.That(normalRenderer.GetColor(),
                        Is.EqualTo(normal.colors.normalColor * normal.colors.colorMultiplier));
                    Assert.That(blockedRenderer.GetColor(),
                        Is.EqualTo(blocked.colors.disabledColor * blocked.colors.colorMultiplier));
                    Assert.That(blocked.IsInteractable(), Is.False);
                }

                Assert.That(settledRenderer.GetColor(), Is.EqualTo(Color.gray));
                Assert.That(normalRenderer.GetColor(), Is.EqualTo(Color.white));
                Assert.That(blockedRenderer.GetColor(), Is.EqualTo(Color.white));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryScreenShapeGetsTheWholeReferenceArea()
        {
            // 1920x1080, 2560x1440, 3840x2160, 1366x768, 1280x800, 1920x1200,
            // 2560x1600, 1024x768, 2560x1080, 3440x1440, 5120x1440.
            int[,] screens =
            {
                { 1920, 1080 }, { 2560, 1440 }, { 3840, 2160 }, { 1366, 768 }, { 1280, 800 },
                { 1920, 1200 }, { 2560, 1600 }, { 1024, 768 }, { 2560, 1080 }, { 3440, 1440 },
                { 5120, 1440 }
            };
            for (int i = 0; i < screens.GetLength(0); i++)
            {
                float aspect = (float)screens[i, 0] / screens[i, 1];
                Vector2 canvas = SoundwellUiTheme.LogicalCanvasSize(aspect);
                string screen = screens[i, 0] + "x" + screens[i, 1];
                Assert.That(canvas.x, Is.GreaterThanOrEqualTo(960f - 0.01f), screen);
                Assert.That(canvas.y, Is.GreaterThanOrEqualTo(540f - 0.01f), screen);
                Assert.That(canvas.x / canvas.y, Is.EqualTo(aspect).Within(0.001f), screen);
                Assert.That(Mathf.Min(canvas.x - 960f, canvas.y - 540f), Is.LessThan(0.01f),
                    screen + ": the spare room goes to one side only.");
            }
            Assert.That(SoundwellUiTheme.LogicalCanvasSize(21f / 9f).y, Is.EqualTo(540f).Within(0.01f),
                "21:9 keeps the full height (the old 0.5 match left 467).");
            Assert.That(SoundwellUiTheme.LogicalCanvasSize(4f / 3f).x, Is.EqualTo(960f).Within(0.01f),
                "4:3 keeps the full width (the old 0.5 match left 832).");
            Assert.That(SoundwellUiTheme.LogicalCanvasSize(float.NaN), Is.EqualTo(new Vector2(960f, 540f)));

            var root = new GameObject("UiTheme screen fit test");
            GameObject canvasObject = null;
            try
            {
                canvasObject = SoundwellUiTheme.CreateOverlayCanvas(root.transform, "Fit canvas", 134, out _);
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
            }
            finally
            {
                SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ApplyViewportAspectScaleHandlesPortraitUltrawideAndInvalidValues()
        {
            var root = new GameObject("UiTheme aspect test");
            GameObject canvasObject = null;
            try
            {
                canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                    root.transform, "Aspect canvas", 134, out RectTransform authored);

                SoundwellUiTheme.ApplyViewportAspectScale(authored, 16f / 9f);
                Assert.That(authored.localScale.x, Is.EqualTo(1f).Within(0.001f));

                // The Expand fit keeps the whole reference area on screen,
                // so portrait and ultrawide panels keep their full size.
                foreach (float aspect in new[] { 9f / 16f, 4f / 3f, 16f / 10f, 21f / 9f, 32f / 9f })
                {
                    authored.localScale = new Vector3(0.5f, 0.5f, 1f);
                    SoundwellUiTheme.ApplyViewportAspectScale(authored, aspect);
                    Assert.That(authored.localScale.x, Is.EqualTo(1f).Within(0.001f), aspect.ToString());
                }

                authored.localScale = new Vector3(0.75f, 0.75f, 1f);
                SoundwellUiTheme.ApplyViewportAspectScale(authored, 0f);
                SoundwellUiTheme.ApplyViewportAspectScale(authored, float.NaN);
                SoundwellUiTheme.ApplyViewportAspectScale(authored, float.PositiveInfinity);
                Assert.That(authored.localScale.x, Is.EqualTo(0.75f), "Invalid aspects leave the panel alone.");
            }
            finally
            {
                SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
