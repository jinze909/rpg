using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampReconViewLifecycleTests
    {
        [Test]
        public void LayoutForViewportAspectIgnoresNonFiniteAndNonPositiveAspects()
        {
            var root = new GameObject("M06 recon view invalid aspect");
            M06MineCampReconView view = null;
            try
            {
                view = new M06MineCampReconView(
                    root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Vector3 initialScale = view.Panel.localScale;

                foreach (float aspect in new[]
                    { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1.5f })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(initialScale));
                    Assert.That(view.IsDisposed, Is.False);
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedHeadingDisposesViewDuringLayoutWithoutThrowing()
        {
            var root = new GameObject("M06 recon view destroyed heading");
            M06MineCampReconView view = null;
            try
            {
                view = new M06MineCampReconView(
                    root.transform, M06MineCampLead.SupplyLedger, _ => { });
                UnityEngine.Object.DestroyImmediate(view.Heading);

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialCanvasDestructionDisposesOnConfirmClickWithoutInvokingCallback()
        {
            var root = new GameObject("M06 recon view partial destroy confirm");
            M06MineCampReconView view = null;
            try
            {
                int callbacks = 0;
                view = new M06MineCampReconView(
                    root.transform, M06MineCampLead.EscortSchedule, _ => callbacks++);
                Button confirmBtn = view.ConfirmButton;

                UnityEngine.Object.DestroyImmediate(view.Summary);
                Assert.DoesNotThrow(() => confirmBtn.onClick.Invoke());
                Assert.That(callbacks, Is.Zero);
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowReconPanelReadsPagesAndConfirmCleanlyInBothLanguages()
        {
            var root = new GameObject("M06 portrait recon regression");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    int recordedCalls = 0;
                    M06MineCampLead? recordedLead = null;
                    using (var view = new M06MineCampReconView(
                        root.transform,
                        M06MineCampLead.MineTunnelAndPump,
                        lead =>
                        {
                            recordedCalls++;
                            recordedLead = lead;
                        }))
                    {
                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullText = view.Pager.FullText;
                        Assert.That(view.Heading.fontSize, Is.EqualTo(30));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                        var printed = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(printed.anchoredPosition.y - printed.rect.height / 2f));
                        Assert.That(next.anchoredPosition.x + next.rect.xMax,
                            Is.LessThanOrEqualTo(view.Panel.rect.width / 2f));
                        var confirmGroup = view.ConfirmButton.GetComponent<CanvasGroup>();
                        Assert.That(confirmGroup.alpha, Is.EqualTo(0f));
                        Assert.That(confirmGroup.blocksRaycasts, Is.False);
                        Assert.That(next.rect.size, Is.EqualTo(new Vector2(144f, 76f)));
                        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.75f, 0.78f)));
                        Assert.That(next.rect.yMax, Is.LessThanOrEqualTo(19f),
                            "The larger Next must grow downward, not into the reader.");
                        var nextButton = view.Pager.NextButton;
                        var nextCaption = nextButton.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(nextCaption.fontSize, Is.EqualTo(30));
                        Assert.That(nextCaption.resizeTextMaxSize, Is.EqualTo(30));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.False);
                        Assert.That(nextCaption.preferredWidth,
                            Is.LessThanOrEqualTo(nextCaption.rectTransform.rect.width));
                        var captionBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                            next, nextCaption.rectTransform);
                        Assert.That(next.rect.Contains(captionBounds.min, true) &&
                            next.rect.Contains(captionBounds.max, true), Is.True,
                            "The caption remains centered within the visible and clickable Next button.");
                        Assert.That(captionBounds.center.y, Is.EqualTo(next.rect.center.y).Within(0.1f));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m06-recon-portrait-reading" + suffix, 320, 800);

                        Assert.That(view.Pager.PageIndex, Is.Zero);
                        AssertPortraitOverlayEdges(canvas, new[] { nextButton },
                            new[] { view.ConfirmButton }, activate: nextButton);
                        Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(recordedCalls, Is.Zero);

                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        var confirmRect = (RectTransform)view.ConfirmButton.transform;
                        float panelBottom = -view.Panel.rect.height / 2f;
                        Assert.That(view.ConfirmButton.IsInteractable(), Is.True);
                        Assert.That(confirmRect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                        Assert.That(view.ConfirmButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                        Assert.That(confirmRect.anchoredPosition.y + confirmRect.rect.height / 2f,
                            Is.LessThan(next.anchoredPosition.y + next.rect.yMin));
                        Assert.That(confirmRect.anchoredPosition.y - confirmRect.rect.height / 2f,
                            Is.GreaterThan(panelBottom));
                        AssertPortraitOverlayEdges(canvas, new[] { view.ConfirmButton },
                            new[] { view.Pager.NextButton });
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m06-recon-portrait-confirm" + suffix, 320, 800);

                        // Switching back to 16:9 restores legacy layout and preserves full text.
                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 206f)));
                        Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(16));
                        Assert.That(confirmRect.sizeDelta, Is.EqualTo(new Vector2(222f, 35f)));
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                        Assert.That(nextCaption.fontSize, Is.EqualTo(14));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.True);
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m06-recon-legacy-layout" + suffix, 320, 800);

                        // Confirming in portrait records the lead cleanly once.
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        Assert.That(recordedCalls, Is.Zero);
                        view.ConfirmButton.onClick.Invoke();
                        Assert.That(recordedCalls, Is.EqualTo(1));
                        Assert.That(recordedLead, Is.EqualTo(M06MineCampLead.MineTunnelAndPump));
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            foreach (string child in new[] { "border", "backing", "next", "next-label" })
            {
                var root = new GameObject("M06 recon missing portrait child");
                try
                {
                    using (var view = new M06MineCampReconView(
                        root.transform, M06MineCampLead.MineTunnelAndPump, _ => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "border" ? view.Panel.Find("M06 recon border").gameObject :
                            child == "backing" ? view.Panel.Find("M06 recon backing").gameObject :
                            child == "next" ? view.Pager.NextButton.gameObject :
                            view.Pager.NextButton.GetComponentInChildren<Text>(true).gameObject;
                        UnityEngine.Object.DestroyImmediate(missing);
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f), child);
                        Assert.That(view.IsDisposed, Is.True, child);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void AssertPortraitOverlayEdges(Canvas canvas, Button[] hits, Button[] hidden,
            Button activate = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                activate?.onClick.Invoke();
                return;
            }
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M06 recon viewport edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                };
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    results.Clear();
                    raycaster.Raycast(data, results);
                    return results.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }
                var points = new Vector3[4];
                Vector2 activationPoint = default;
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= 800f,
                        Is.True, button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    Assert.That(lt.y - rb.y,
                        Is.EqualTo(((RectTransform)button.transform).rect.height / 3f).Within(0.1f),
                        button.name);
                    Assert.That(lt.y - rb.y, Is.GreaterThanOrEqualTo(23.9f), button.name);
                    Assert.That(Receiver(new Vector2(mid, rb.y + 1f)), Is.SameAs(button.gameObject));
                    if (button == activate)
                        activationPoint = new Vector2(mid, rb.y + 1f);
                }
                foreach (Button button in hidden)
                    Assert.That(
                        Receiver(RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)),
                        Is.Not.SameAs(button.gameObject));
                if (activate != null)
                {
                    GameObject receiver = Receiver(activationPoint);
                    Assert.That(receiver, Is.SameAs(activate.gameObject));
                    Assert.That(ExecuteEvents.Execute(receiver, data, ExecuteEvents.pointerClickHandler), Is.True);
                }
            }
            finally
            {
                RenderTexture.active = priorTarget;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                canvas.scaleFactor = priorScale;
                scaler.enabled = priorScaler;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }
    }
}
