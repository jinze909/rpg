using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05SeranLettersViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksChoiceAndCompletion()
        {
            var root = new GameObject("M05SeranCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M05SeranLettersView view = null;

            try
            {
                int completions = 0;
                view = new M05SeranLettersView(root.transform, _ => completions++);
                Assert.That(view.IsDisposed, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                var take = view.TakeButton;
                var readPacket = view.ReadPacketButton;
                var cont = view.ContinueButton;

                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => take.onClick.Invoke());
                Assert.DoesNotThrow(() => readPacket.onClick.Invoke());
                Assert.DoesNotThrow(() => cont.onClick.Invoke());
                Assert.That(view.SelectedDecision, Is.Null);
                Assert.That(completions, Is.Zero);

                string alternate = previousLanguage == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English
                    : RpgUiLocalization.Chinese;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(alternate));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutThrowingOrDisposing()
        {
            var root = new GameObject("M05SeranAspectRoot");
            M05SeranLettersView view = null;

            try
            {
                view = new M05SeranLettersView(root.transform, _ => { });
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NegativeInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(-1f));
                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedControlsViaContinuePersistAcrossPortraitSwitch()
        {
            var root = new GameObject("M05SeranContinuePortraitPersistence");
            M05SeranLettersView view = null;
            string prevLang = RpgUiLocalization.Language;
            float prevTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                view = new M05SeranLettersView(root.transform, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked decision controls must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = prevTyping;
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ShortPortraitViewportUsesMinimumTouchTargetHeightInChinese()
        {
            AssertShortPortraitViewportTouchTargets(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void ShortPortraitViewportUsesMinimumTouchTargetHeightInEnglish()
        {
            AssertShortPortraitViewportTouchTargets(RpgUiLocalization.English, "en");
        }

        private static void AssertShortPortraitViewportTouchTargets(string language, string localeTag)
        {
            var root = new GameObject("M05SeranShortPortrait_" + localeTag);
            string previousLanguage = RpgUiLocalization.Language;
            M05SeranLettersView view = null;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M05SeranLettersView(root.transform, _ => { });
                var canvas = view.TakeButton.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager, Is.Not.Null);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);

                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var takeLabel = view.TakeButton.GetComponentInChildren<Text>(true);
                var leaveLabel = view.LeaveButton.GetComponentInChildren<Text>(true);
                var readLabel = view.ReadPacketButton.GetComponentInChildren<Text>(true);
                var continueLabel = view.ContinueButton.GetComponentInChildren<Text>(true);
                Assert.That(nextLabel, Is.Not.Null);
                Assert.That(takeLabel, Is.Not.Null);
                Assert.That(leaveLabel, Is.Not.Null);
                Assert.That(readLabel, Is.Not.Null);
                Assert.That(continueLabel, Is.Not.Null);

                AssertNativeShortPortraitRender(
                    canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (nextLabel, 8, "next")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-seran-letters-short-portrait-reading-" + localeTag, 320, 568);

                int guard = 0;
                while (view.Pager.IsReading && guard++ < 24)
                    view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                AssertNativeShortPortraitRender(
                    canvas,
                    new[] { view.TakeButton, view.LeaveButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (takeLabel, 8, "take"),
                        (leaveLabel, 8, "leave")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-seran-letters-short-portrait-choices-" + localeTag, 320, 568);

                // Switching between short portrait and tall portrait must keep the >= 44px
                // touch floor without rewinding finished reading state.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta, Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)view.TakeButton.transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta, Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativeShortPortraitRender(
                    canvas,
                    new[] { view.TakeButton, view.LeaveButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (takeLabel, 8, "take"),
                        (leaveLabel, 8, "leave")
                    },
                    320,
                    800);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                // Taking the packet reveals ReadPacketButton and ContinueButton at >= 44px height.
                view.TakeButton.onClick.Invoke();
                guard = 0;
                while (view.Pager.IsReading && guard++ < 24)
                    view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ReadPacketButton);
                AssertControlVisible(view.ContinueButton);

                AssertNativeShortPortraitRender(
                    canvas,
                    new[] { view.ReadPacketButton, view.ContinueButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (readLabel, 8, "readPacket"),
                        (continueLabel, 8, "continue")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-seran-letters-short-portrait-packet-" + localeTag, 320, 568);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 568)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M05Seran 320x568 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(viewportWidth, viewportHeight, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(viewportWidth / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= viewportWidth && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= 43.5f, Is.True, $"{button.name} must reach 44px inside {viewportWidth}x{viewportHeight}.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at short portrait size.");
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
