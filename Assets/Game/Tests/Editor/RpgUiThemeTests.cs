using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgUiThemeTests
    {
        [Test]
        public void CompactBattleTargetsReach26PixelsWithoutEnteringTheWorld()
        {
            var growth = typeof(EchoWellView).GetMethod("CompactBattleRowGrowth",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(growth, Is.Not.Null);
            foreach (float scale in new[] { 320f / 960f, 480f / 960f, 640f / 960f })
            {
                float available = (800f - 540f * scale) / (2f * scale);
                float taller = (float)growth.Invoke(null, new object[] { true, scale, available });
                Assert.That((38f + taller) * scale, Is.EqualTo(26f).Within(0.001f));
                Assert.That(266f + 4f * taller + 12f, Is.LessThanOrEqualTo(available));
            }
        }

        [Test]
        public void CompactBattleTargetsUseSpareWidthWithoutOverlappingTheirNeighbors()
        {
            var widthCap = typeof(EchoWellView).GetMethod("BattleButtonWidthCap",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(widthCap, Is.Not.Null);
            foreach (float scale in new[] { 320f / 960f, 480f / 960f, 640f / 960f })
            {
                float commandWidth = (float)widthCap.Invoke(null, new object[] { 116f, 84f, scale, true });
                float directionWidth = (float)widthCap.Invoke(null, new object[] { 88f, 56f, scale, true });
                float confirmWidth = (float)widthCap.Invoke(null, new object[] { 151f, 100f, scale, true });
                Assert.That(commandWidth * scale, Is.GreaterThanOrEqualTo(83.999f));
                Assert.That(commandWidth * 3f + 16f, Is.LessThan(936f));
                Assert.That(directionWidth * 4f + 18f, Is.LessThan(936f));
                Assert.That(confirmWidth * 2f + 31f, Is.LessThan(936f));
            }
            Assert.That(widthCap.Invoke(null, new object[] { 146f, 84f, 1f / 3f, false }), Is.EqualTo(146f));
        }

        [Test]
        public void CompactBattleTargetsDoNotGrowInTightOrLandscapeViews()
        {
            var growth = typeof(EchoWellView).GetMethod("CompactBattleRowGrowth",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(growth, Is.Not.Null);
            Assert.That(growth.Invoke(null, new object[] { true, 1f / 3f, 300f }), Is.EqualTo(0f));
            Assert.That(growth.Invoke(null, new object[] { false, 1f / 3f, 900f }), Is.EqualTo(0f));
        }

        [Test]
        public void CreateOverlayCanvasConfiguresStandardResolutionAndSafeTeardown()
        {
            var root = new GameObject("UiTheme canvas test");
            GameObject canvasObject = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    RpgUiTheme.CreateOverlayCanvas(null, "Missing parent", 100, out _));
                Assert.Throws<ArgumentException>(() =>
                    RpgUiTheme.CreateOverlayCanvas(root.transform, " ", 100, out _));

                canvasObject = RpgUiTheme.CreateOverlayCanvas(
                    root.transform, "Shared test canvas", 132, out RectTransform authored);
                var canvas = canvasObject.GetComponent<Canvas>();
                var scaler = canvasObject.GetComponent<CanvasScaler>();

                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvas.sortingOrder, Is.EqualTo(132));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(authored.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));

                RpgUiTheme.SafeDestroyCanvas(canvasObject);
                Assert.That(canvasObject == null, Is.True);
                RpgUiTheme.SafeDestroyCanvas(null);
            }
            finally
            {
                RpgUiTheme.SafeDestroyCanvas(canvasObject);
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
                canvasObject = RpgUiTheme.CreateOverlayCanvas(
                    root.transform, "Controls canvas", 133, out RectTransform authored);
                Text heading = RpgUiTheme.CreateLabel(
                    authored, 22, new Vector2(0f, 180f), new Vector2(600f, 40f));
                Button action = RpgUiTheme.CreateButton(
                    authored, "Shared action button", new Vector2(0f, -120f),
                    new Vector2(300f, 44f), 17, out Text buttonLabel);

                Assert.That(heading.raycastTarget, Is.False);
                Assert.That(heading.resizeTextForBestFit, Is.True);
                Assert.That(action.targetGraphic, Is.Not.Null);
                Assert.That(action.targetGraphic.canvasRenderer.GetColor(),
                    Is.EqualTo(action.colors.normalColor * action.colors.colorMultiplier),
                    "A new themed button must not flash white before the first UI tick.");
                Assert.That(buttonLabel.raycastTarget, Is.False);
                Assert.That(buttonLabel.resizeTextMaxSize, Is.EqualTo(17));
            }
            finally
            {
                RpgUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SharedLabelFactoryBuildsCentredUiFontTextUnderItsParent()
        {
            var root = new GameObject("UiLabels factory test", typeof(RectTransform));
            try
            {
                var color = new Color(0.2f, 0.4f, 0.6f, 1f);
                Text label = RpgUiLabels.AddLabel(root.transform, "Shared label", 17, color,
                    new Vector2(12f, -34f), new Vector2(240f, 28f));

                Assert.That(label.transform.parent, Is.SameAs(root.transform));
                Assert.That(label.gameObject.name, Is.EqualTo("Trial label"),
                    "The shared factory keeps the original label object name.");
                Assert.That(label.text, Is.EqualTo("Shared label"));
                Assert.That(label.fontSize, Is.EqualTo(17));
                Assert.That(label.color, Is.EqualTo(color));
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.MiddleCenter));
                Assert.That(label.raycastTarget, Is.False);
                Assert.That(label.resizeTextForBestFit, Is.False);
                Assert.That(label.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(12f, -34f)));
                Assert.That(label.rectTransform.sizeDelta, Is.EqualTo(new Vector2(240f, 28f)));
                Assert.That(label.font, Is.Not.Null);
                Assert.That(label.font, Is.SameAs(RpgUiLocalization.UiFontOr(
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))),
                    "Labels use the shared UI font, falling back to the built-in face.");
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
                Vector2 canvas = RpgUiTheme.LogicalCanvasSize(aspect);
                string screen = screens[i, 0] + "x" + screens[i, 1];
                Assert.That(canvas.x, Is.GreaterThanOrEqualTo(960f - 0.01f), screen);
                Assert.That(canvas.y, Is.GreaterThanOrEqualTo(540f - 0.01f), screen);
                Assert.That(canvas.x / canvas.y, Is.EqualTo(aspect).Within(0.001f), screen);
                Assert.That(Mathf.Min(canvas.x - 960f, canvas.y - 540f), Is.LessThan(0.01f),
                    screen + ": the spare room goes to one side only.");
            }
            Assert.That(RpgUiTheme.LogicalCanvasSize(21f / 9f).y, Is.EqualTo(540f).Within(0.01f),
                "21:9 keeps the full height (the old 0.5 match left 467).");
            Assert.That(RpgUiTheme.LogicalCanvasSize(4f / 3f).x, Is.EqualTo(960f).Within(0.01f),
                "4:3 keeps the full width (the old 0.5 match left 832).");
            Assert.That(RpgUiTheme.LogicalCanvasSize(float.NaN), Is.EqualTo(new Vector2(960f, 540f)));

            var root = new GameObject("UiTheme screen fit test");
            GameObject canvasObject = null;
            try
            {
                canvasObject = RpgUiTheme.CreateOverlayCanvas(root.transform, "Fit canvas", 134, out _);
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
            }
            finally
            {
                RpgUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MapHudReferenceFitKeepsItsOwnReferenceAndExpands()
        {
            var mapHud = new Vector2(1280f, 720f);
            Assert.That(RpgUiTheme.LogicalCanvasSize(16f / 9f, mapHud), Is.EqualTo(mapHud));
            Vector2 ultrawide = RpgUiTheme.LogicalCanvasSize(32f / 9f, mapHud);
            Assert.That(ultrawide.y, Is.EqualTo(720f).Within(0.01f),
                "32:9 keeps the full height (the old width match left 360).");
            Assert.That(ultrawide.x, Is.EqualTo(2560f).Within(0.01f));
            Vector2 portrait = RpgUiTheme.LogicalCanvasSize(0.4f, mapHud);
            Assert.That(portrait.x, Is.EqualTo(1280f).Within(0.01f),
                "Portrait keeps the full width (the old 0.5 match left 607).");
            Assert.That(portrait.y, Is.EqualTo(3200f).Within(0.01f));
            Assert.That(RpgUiTheme.LogicalCanvasSize(-1f, mapHud), Is.EqualTo(mapHud));
            Assert.That(RpgUiTheme.LogicalCanvasSize(float.PositiveInfinity, mapHud), Is.EqualTo(mapHud));

            // A 1280x720 canvas is the 960x540 one scaled by 4/3 on every screen shape.
            foreach (float aspect in new[] { 0.4f, 4f / 3f, 16f / 9f, 21f / 9f, 32f / 9f })
            {
                Vector2 small = RpgUiTheme.LogicalCanvasSize(aspect);
                Vector2 large = RpgUiTheme.LogicalCanvasSize(aspect, mapHud);
                Assert.That(large.x / small.x, Is.EqualTo(4f / 3f).Within(0.0001f), aspect.ToString());
                Assert.That(large.y / small.y, Is.EqualTo(4f / 3f).Within(0.0001f), aspect.ToString());
            }

            var root = new GameObject("UiTheme map HUD fit test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var scaler = root.AddComponent<CanvasScaler>();
                RpgUiTheme.FitReferenceArea(scaler, mapHud);
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(mapHud));
                RpgUiTheme.FitReferenceArea(scaler);
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.DoesNotThrow(() => RpgUiTheme.FitReferenceArea(null, mapHud));
            }
            finally
            {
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
                canvasObject = RpgUiTheme.CreateOverlayCanvas(
                    root.transform, "Aspect canvas", 134, out RectTransform authored);

                RpgUiTheme.ApplyViewportAspectScale(authored, 16f / 9f);
                Assert.That(authored.localScale.x, Is.EqualTo(1f).Within(0.001f));

                // The Expand fit keeps the whole reference area on screen,
                // so portrait and ultrawide panels keep their full size.
                foreach (float aspect in new[] { 9f / 16f, 4f / 3f, 16f / 10f, 21f / 9f, 32f / 9f })
                {
                    authored.localScale = new Vector3(0.5f, 0.5f, 1f);
                    RpgUiTheme.ApplyViewportAspectScale(authored, aspect);
                    Assert.That(authored.localScale.x, Is.EqualTo(1f).Within(0.001f), aspect.ToString());
                }

                authored.localScale = new Vector3(0.75f, 0.75f, 1f);
                RpgUiTheme.ApplyViewportAspectScale(authored, 0f);
                RpgUiTheme.ApplyViewportAspectScale(authored, float.NaN);
                RpgUiTheme.ApplyViewportAspectScale(authored, float.PositiveInfinity);
                Assert.That(authored.localScale.x, Is.EqualTo(0.75f), "Invalid aspects leave the panel alone.");
            }
            finally
            {
                RpgUiTheme.SafeDestroyCanvas(canvasObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompactRetreatCaptionKeepsItsWholeShortcutOnTheSecondLine()
        {
            var formatter = typeof(EchoWellView).GetMethod("FormatBattleRetreatCaption",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(formatter, Is.Not.Null);

            var cases = new (string Caption, bool Compact, string Expected)[]
            {
                ("RETREAT [Esc / B]", true, "RETREAT\n[Esc / B]"),
                ("撤退 [Esc / B]", true, "撤退\n[Esc / B]"),
                ("RETREAT [Esc / B]", false, "RETREAT [Esc / B]"),
                ("撤退", true, "撤退"),
            };
            foreach (var scenario in cases)
            {
                Assert.That(formatter.Invoke(null, new object[] { scenario.Caption, scenario.Compact }),
                    Is.EqualTo(scenario.Expected), scenario.Caption);
            }
        }

        [Test]
        public void ReferenceAreaCounterScaleRestoresAuthoredSizeOnCompactScreens()
        {
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(320, 800),
                Is.EqualTo(3f).Within(0.001f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(640, 800),
                Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(640, 360),
                Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(960, 540),
                Is.EqualTo(1f).Within(0.001f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(1920, 1080),
                Is.EqualTo(1f).Within(0.001f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(0, 800), Is.EqualTo(1f));
            Assert.That(RpgUiTheme.ReferenceAreaCounterScale(320, 0), Is.EqualTo(1f));
        }

        [Test]
        public void StageWalkObjectiveLayoutPreservesReadableSizeOnCompactAndPortraitScreens()
        {
            var scaleMethod = typeof(RpgStageWalk).GetMethod("ObjectiveLayoutScale",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var layoutMethod = typeof(RpgStageWalk).GetMethod("ApplyObjectiveLayout",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(scaleMethod, Is.Not.Null);
            Assert.That(layoutMethod, Is.Not.Null);

            Assert.That(scaleMethod.Invoke(null, new object[] { 320, 800 }), Is.EqualTo(3f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 960, 2400 }), Is.EqualTo(40f / 15f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 1080, 2400 }), Is.EqualTo(40f / 15f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 640, 800 }), Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 960, 540 }), Is.EqualTo(1f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 1920, 1080 }), Is.EqualTo(1f).Within(0.001f));
            Assert.That(scaleMethod.Invoke(null, new object[] { 0, 800 }), Is.EqualTo(1f));

            var root = new GameObject("Stage walk objective layout test", typeof(RectTransform));
            try
            {
                var barObject = new GameObject("Objective bar", typeof(RectTransform));
                barObject.transform.SetParent(root.transform, false);
                var labelObject = new GameObject("Objective label",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                labelObject.transform.SetParent(barObject.transform, false);

                RectTransform bar = barObject.GetComponent<RectTransform>();
                RectTransform label = labelObject.GetComponent<RectTransform>();
                Text text = labelObject.GetComponent<Text>();
                layoutMethod.Invoke(null, new object[] { bar, label, text, 3f });

                Assert.That(bar.offsetMin, Is.EqualTo(new Vector2(72f, 36f)));
                Assert.That(bar.offsetMax, Is.EqualTo(new Vector2(-72f, 156f)));
                Assert.That(label.offsetMin, Is.EqualTo(new Vector2(36f, 6f)));
                Assert.That(label.offsetMax, Is.EqualTo(new Vector2(-36f, -6f)));
                Assert.That(text.fontSize, Is.EqualTo(45));
                Assert.That(text.resizeTextMinSize, Is.EqualTo(36));
                Assert.That(text.resizeTextMaxSize, Is.EqualTo(45));

                const float portraitCanvasScale = 1f / 3f;
                Assert.That((bar.offsetMax.y - bar.offsetMin.y) * portraitCanvasScale,
                    Is.EqualTo(40f).Within(0.001f), "The footer remains 40 physical pixels high at 320x800.");
                Assert.That(bar.offsetMin.y * portraitCanvasScale,
                    Is.EqualTo(12f).Within(0.001f), "The footer keeps its 12px bottom inset.");
                Assert.That(text.fontSize * portraitCanvasScale,
                    Is.EqualTo(15f).Within(0.001f), "The objective keeps its authored 15px font size.");
                Assert.That(text.resizeTextMinSize * portraitCanvasScale,
                    Is.EqualTo(12f).Within(0.001f), "Best-fit text cannot shrink below 12px.");

                float hiDpiPortraitScale = (float)scaleMethod.Invoke(null, new object[] { 960, 2400 });
                layoutMethod.Invoke(null, new object[] { bar, label, text, hiDpiPortraitScale });
                Assert.That(text.fontSize, Is.EqualTo(40));
                Assert.That(text.resizeTextMinSize, Is.EqualTo(32));
                Assert.That(bar.offsetMax.y - bar.offsetMin.y, Is.GreaterThan(100f));

                layoutMethod.Invoke(null, new object[] { bar, label, text, 1f });
                Assert.That(bar.offsetMin, Is.EqualTo(new Vector2(24f, 12f)),
                    "Landscape and full-size screens retain the existing layout.");
                Assert.That(bar.offsetMax, Is.EqualTo(new Vector2(-24f, 52f)));
                Assert.That(text.fontSize, Is.EqualTo(15));
                Assert.That(text.resizeTextMinSize, Is.EqualTo(12));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ApplyButtonRestingTintTargetsTheGraphicAndSeedsEachPaletteImmediately()
        {
            var root = new GameObject("UiTheme resting tint test", typeof(RectTransform));
            try
            {
                var buttonObject = new GameObject("Resting tint button",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(root.transform, false);
                Image image = buttonObject.GetComponent<Image>();
                image.color = Color.white;
                Button button = buttonObject.GetComponent<Button>();

                ColorBlock first = RpgUiTheme.ButtonTint(new Color(0.12f, 0.16f, 0.20f, 1f));
                button.colors = first;
                RpgUiTheme.ApplyButtonRestingTint(button);
                Assert.That(button.targetGraphic, Is.SameAs(image));
                Assert.That(image.canvasRenderer.GetColor(),
                    Is.EqualTo(first.normalColor * first.colorMultiplier));
                Assert.That(image.color, Is.EqualTo(Color.white),
                    "The white image base preserves the palette's tint and focus glow.");

                ColorBlock second = RpgUiTheme.ButtonTint(new Color(0.22f, 0.18f, 0.12f, 0.9f));
                button.colors = second;
                RpgUiTheme.ApplyButtonRestingTint(button);
                Assert.That(image.canvasRenderer.GetColor(),
                    Is.EqualTo(second.normalColor * second.colorMultiplier));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
