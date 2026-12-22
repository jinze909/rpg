using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04DepartureReadinessViewLifecycleTests
    {
        private GameObject root;
        private M04DepartureReadinessView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M04 departure readiness lifecycle root");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        private static M04DepartureManifest ReadyManifest()
        {
            return new M04DepartureManifest(M03VoyageChoice.HanQiaoOfficial,
                "Inspected hull", "Confirmed pilot", 3, "Inspected tender",
                true, 18, 13, "Named landing receiver", true, false);
        }

        private static M04DepartureManifest BlockedManifest()
        {
            return new M04DepartureManifest(M03VoyageChoice.HanQiaoOfficial,
                "Inspected hull", "", 0, "", false, 6, 8, "", false, false);
        }

        [Test]
        public void IsDisposedTracksExplicitDisposeAndExternalCanvasDestruction()
        {
            view = new M04DepartureReadinessView(root.transform, ReadyManifest(),
                _ => { }, () => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void FailedConfirmCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            M04DepartureManifest manifest = ReadyManifest();
            view = new M04DepartureReadinessView(root.transform, manifest,
                _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Host tore down readiness view during confirm");
                }, () => { });

            Assert.Throws<InvalidOperationException>(() => view.ConfirmButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(manifest.DepartureConfirmed, Is.False);
        }

        [Test]
        public void FailedBackCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M04DepartureReadinessView(root.transform, ReadyManifest(),
                _ => { }, () =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Host tore down readiness view during back");
                });

            Assert.Throws<InvalidOperationException>(() => view.BackButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M04DepartureReadinessView(root.transform, ReadyManifest(),
                _ => { }, () => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.ConfirmButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.ConfirmButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitViewportRendersReadableAndHittableInChinese()
        {
            AssertPortraitViewportReadableAndHittable(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void PortraitViewportRendersReadableAndHittableInEnglish()
        {
            AssertPortraitViewportReadableAndHittable(RpgUiLocalization.English, "en");
        }

        private void AssertPortraitViewportReadableAndHittable(string language, string localeTag)
        {
            RpgUiLocalization.SetLanguage(language);
            int confirmedCount = 0;
            view = new M04DepartureReadinessView(root.transform, ReadyManifest(),
                _ => confirmedCount++, () => { });
            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);

            var confirmLabel = view.ConfirmButton.GetComponentInChildren<Text>(true);
            var backLabel = view.BackButton.GetComponentInChildren<Text>(true);
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
            Assert.That(confirmLabel, Is.Not.Null);
            Assert.That(backLabel, Is.Not.Null);
            Assert.That(nextLabel, Is.Not.Null);

            // Portrait ready state at 320x800.
            view.LayoutForViewportAspect(320f / 800f);
            view.Pager.FinishAll();
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1480f)));
            Assert.That(view.Heading.fontSize, Is.EqualTo(34));
            Assert.That(view.Details.fontSize, Is.EqualTo(30));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(nextLabel.fontSize, Is.EqualTo(30));
            Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
            Assert.That(nextLabel.resizeTextForBestFit, Is.False);
            AssertNativePortraitRender(
                canvas,
                new[] { view.ConfirmButton, view.BackButton },
                new[]
                {
                    (view.Heading, 8, "heading"),
                    (view.Pager.PageText, 8, "details"),
                    (confirmLabel, 8, "confirm"),
                    (backLabel, 8, "back")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m04-departure-readiness-portrait-ready-" + localeTag, 320, 800);

            // Portrait blocked checklist state.
            view.SetConfirmedManifest(BlockedManifest());
            view.Pager.FinishAll();
            Assert.That(view.ConfirmButton.interactable, Is.False);
            Assert.That(view.BackButton.interactable, Is.True);
            AssertNativePortraitRender(
                canvas,
                new[] { view.ConfirmButton, view.BackButton },
                new[]
                {
                    (view.Heading, 8, "heading"),
                    (view.Pager.PageText, 8, "details"),
                    (confirmLabel, 8, "confirm"),
                    (backLabel, 8, "back")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m04-departure-readiness-portrait-blocked-" + localeTag, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.SetConfirmedManifest(ReadyManifest());
            view.LayoutForViewportAspect(16f / 9f);
            view.Pager.FinishAll();
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.Heading.fontSize, Is.EqualTo(24));
            Assert.That(view.Details.fontSize, Is.EqualTo(18));
            Assert.That(((RectTransform)view.ConfirmButton.transform).anchoredPosition,
                Is.EqualTo(new Vector2(-210f, -207f)));
            Assert.That(((RectTransform)view.BackButton.transform).anchoredPosition,
                Is.EqualTo(new Vector2(210f, -207f)));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            Assert.That(nextLabel.fontSize, Is.EqualTo(14));
            Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
            Assert.That(nextLabel.resizeTextForBestFit, Is.True);
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m04-departure-readiness-legacy-layout-" + localeTag, 960, 540);

            // Return to portrait and verify confirmation works cleanly.
            view.LayoutForViewportAspect(320f / 800f);
            view.Pager.FinishAll();
            view.ConfirmButton.onClick.Invoke();
            Assert.That(confirmedCount, Is.EqualTo(1));
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels)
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
            var probeObject = new GameObject("M04Readiness 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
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
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y >= 23.5f, Is.True, button.name + " must fit the evidence viewport.");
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
                        fieldName + " must render unclipped at portrait size.");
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
    }
}
