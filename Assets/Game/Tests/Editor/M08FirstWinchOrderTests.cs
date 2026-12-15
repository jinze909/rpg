using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M08FirstWinchOrderTests
    {
        [Test]
        public void WorkshopOrderRequiresBothRealPartsAndNeverDuplicatesThem()
        {
            var session = new M08FirstWinchOrderSession();
            Assert.That(session.TryAssemble(), Is.False);
            Assert.That(session.TryAcquirePart((M08WinchPart)99), Is.False);
            Assert.That(session.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(session.TryAcquirePart(M08WinchPart.DockCable), Is.False);
            Assert.That(session.TryTestLift(), Is.False);
            Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.SourceParts));
            Assert.That(session.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.Assemble));
            Assert.That(session.TryAcquirePart(M08WinchPart.ScrapGear), Is.False);
            Assert.That(session.WorkshopDepositEarned, Is.False);
        }

        [Test]
        public void FailedLiftIsRecoverableWithoutDuplicateRewards()
        {
            var session = ReadyToTest();
            Assert.That(session.TryTestLift(), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.RepairLooseCable));
            Assert.That(session.RecoverableFaults, Is.EqualTo(1));
            Assert.That(session.TestAttempts, Is.EqualTo(1));
            Assert.That(session.WorkshopDepositEarned, Is.False);
            Assert.That(session.TryTestLift(), Is.False);
            Assert.That(session.TryRepairLooseCable(), Is.True);
            Assert.That(session.CableTension, Is.EqualTo(
                M08FirstWinchOrderSession.MinimumSafeTension));
            Assert.That(session.TryTestLift(), Is.True);
            Assert.That(session.IsCompleted, Is.True);
            Assert.That(session.TestAttempts, Is.EqualTo(2));
            Assert.That(session.TryTestLift(), Is.False);
            Assert.That(session.TryRepairLooseCable(), Is.False);
            Assert.That(session.TestAttempts, Is.EqualTo(2));
        }

        [Test]
        public void InspectionBeforeLiftCanSucceedOnFirstAttempt()
        {
            var session = ReadyToTest();
            Assert.That(session.TryTightenCable(), Is.True);
            Assert.That(session.TryTightenCable(), Is.False);
            Assert.That(session.TryTestLift(), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.Completed));
            Assert.That(session.RecoverableFaults, Is.Zero);
            Assert.That(session.TestAttempts, Is.EqualTo(1));
        }

        [Test]
        public void ViewDisplaysLocalizedStepsAndRetriesFailedHostReward()
        {
            var root = new GameObject("M08 winch UI test");
            var session = new M08FirstWinchOrderSession();
            M08FirstWinchOrderView view = null;
            int deliveries = 0;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M08FirstWinchOrderView(root.transform, session, completed =>
                {
                    Assert.That(completed.WorkshopDepositEarned, Is.True);
                    deliveries++;
                    if (deliveries == 1)
                        throw new InvalidOperationException("Host interrupted before save commit");
                });
                Assert.That(root.transform.childCount, Is.EqualTo(1));
                Assert.That(view.FinishButton.interactable, Is.False);
                view.ThirdButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.SourceParts));
                view.PrimaryButton.onClick.Invoke();
                view.SecondaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.Assemble));
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.TestLift));
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.RepairLooseCable));
                Assert.That(session.WorkshopDepositEarned, Is.False);
                view.PrimaryButton.onClick.Invoke();
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.IsCompleted, Is.True);
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(view.FinishButton.interactable, Is.True);
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(2));
                view.FinishButton.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(2));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.Refresh();
                Assert.That(view.Body.text, Does.Contain("完工"));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            }
        }

        [Test]
        public void WorkshopDialogueReservesPaginationFooterInBothLanguages()
        {
            var root = new GameObject("M08 winch footer test");
            var language = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M08FirstWinchOrderView(root.transform,
                    new M08FirstWinchOrderSession(), _ => { });
                AssertAndCaptureFooter(view, "m08-winch-dialogue-footer-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertAndCaptureFooter(view, "m08-winch-dialogue-footer-zh");
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertAndCaptureFooter(M08FirstWinchOrderView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();
            var page = new Vector3[4];
            var next = new Vector3[4];
            var choice = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(82f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y),
                "The next control must clear the dialogue.");
            foreach (var button in new[] { view.PrimaryButton, view.SecondaryButton,
                view.ThirdButton, view.FinishButton })
            {
                ((RectTransform)button.transform).GetWorldCorners(choice);
                Assert.That(next[0].y, Is.GreaterThan(choice[1].y),
                    "The next control must clear each action.");
            }
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void NarrowWorkshopOrderStacksChoicesAndFinishCleanlyInBothLanguages()
        {
            var root = new GameObject("M08 portrait workshop regression");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    var session = new M08FirstWinchOrderSession();
                    int completedCalls = 0;
                    using (var view = new M08FirstWinchOrderView(
                        root.transform, session, _ => completedCalls++))
                    {
                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        var choices = new[] { view.PrimaryButton, view.SecondaryButton };
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullText = view.Pager.FullText;
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                        var printed = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(printed.anchoredPosition.y + printed.rect.yMin));
                        Assert.That(next.anchoredPosition.x + next.rect.xMax,
                            Is.LessThanOrEqualTo(view.Panel.rect.width / 2f));
                        foreach (Button button in choices)
                        {
                            var group = button.GetComponent<CanvasGroup>();
                            Assert.That(group.alpha, Is.EqualTo(0f));
                            Assert.That(group.blocksRaycasts, Is.False);
                        }
                        AssertPortraitOverlayEdges(canvas, new[] { view.Pager.NextButton }, choices);
                        var nextButton = view.Pager.NextButton;
                        var nextCaption = nextButton.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(nextCaption.fontSize, Is.EqualTo(30));
                        Assert.That(nextCaption.resizeTextMaxSize, Is.EqualTo(30));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.False);
                        Assert.That(nextCaption.preferredWidth,
                            Is.LessThanOrEqualTo(nextCaption.rectTransform.rect.width));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m08-winch-portrait-reading" + suffix, 320, 800);

                        var readingStage = session.Stage;
                        Assert.That(view.Pager.PageIndex, Is.Zero);
                        nextButton.onClick.Invoke();
                        Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(session.Stage, Is.EqualTo(readingStage));
                        Assert.That(completedCalls, Is.Zero);
                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        float edge = next.anchoredPosition.y + next.rect.yMin;
                        float panelBottom = -view.Panel.rect.height / 2f;
                        foreach (Button button in choices)
                        {
                            var rect = (RectTransform)button.transform;
                            Assert.That(button.IsInteractable(), Is.True);
                            Assert.That(rect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                            Assert.That(button.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                            Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(edge));
                            edge = rect.anchoredPosition.y - rect.rect.height / 2f;
                            Assert.That(edge, Is.GreaterThan(panelBottom));
                        }
                        Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                        AssertPortraitOverlayEdges(canvas, choices, new[] { view.Pager.NextButton });
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m08-winch-portrait-choices" + suffix, 320, 800);

                        // Switching back to 16:9 restores legacy layout and preserves full text.
                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(nextCaption.fontSize, Is.EqualTo(14));
                        Assert.That(nextCaption.resizeTextForBestFit, Is.True);
                        Assert.That(((RectTransform)choices[0].transform).sizeDelta,
                            Is.EqualTo(new Vector2(270f, 36f)));
                        Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta,
                            Is.EqualTo(new Vector2(360f, 34f)));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m08-winch-legacy-layout" + suffix, 320, 800);

                        // Walk through to Completed in portrait and verify FinishButton geometry and submit.
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        view.PrimaryButton.onClick.Invoke();
                        view.Pager.FinishAll();
                        view.SecondaryButton.onClick.Invoke();
                        view.Pager.FinishAll();
                        view.PrimaryButton.onClick.Invoke();
                        view.Pager.FinishAll();
                        view.SecondaryButton.onClick.Invoke();
                        view.Pager.FinishAll();
                        view.PrimaryButton.onClick.Invoke();
                        Assert.That(session.Stage, Is.EqualTo(M08WinchOrderStage.Completed));
                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        var finishRect = (RectTransform)view.FinishButton.transform;
                        Assert.That(view.FinishButton.IsInteractable(), Is.True);
                        Assert.That(finishRect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                        Assert.That(view.FinishButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                        AssertPortraitOverlayEdges(canvas, new[] { view.FinishButton },
                            new[] { view.Pager.NextButton });
                        Assert.That(completedCalls, Is.Zero);
                        view.FinishButton.onClick.Invoke();
                        Assert.That(completedCalls, Is.EqualTo(1));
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
                var root = new GameObject("M08 missing portrait child");
                try
                {
                    using (var view = new M08FirstWinchOrderView(
                        root.transform, new M08FirstWinchOrderSession(), _ => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "border" ? view.Panel.Find("M08 winch border").gameObject :
                            child == "backing" ? view.Panel.Find("M08 winch backing").gameObject :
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

        private static void AssertPortraitOverlayEdges(Canvas canvas, Button[] hits, Button[] hidden)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M08 viewport edge raycast", typeof(Camera));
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
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= 800f,
                        Is.True, button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    Assert.That(Receiver(new Vector2(mid, rb.y + 1f)), Is.SameAs(button.gameObject));
                }
                foreach (Button button in hidden)
                    Assert.That(
                        Receiver(RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)),
                        Is.Not.SameAs(button.gameObject));
            }
            finally
            {
                RenderTexture.active = priorTarget;
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                scaler.enabled = priorScaler;
                canvas.scaleFactor = priorScale;
                camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static M08FirstWinchOrderSession ReadyToTest()
        {
            var session = new M08FirstWinchOrderSession();
            Assert.That(session.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(session.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(session.TryAssemble(), Is.True);
            return session;
        }

        [Test]
        public void FinishedWinchOrderControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M08 winch choice persistence");
            string previousLanguage = RpgUiLocalization.Language;
            M08FirstWinchOrderView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M08FirstWinchOrderSession();
                view = new M08FirstWinchOrderView(root.transform, session, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.PrimaryButton);
                AssertControlVisible(view.SecondaryButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.PrimaryButton);
                AssertControlVisible(view.SecondaryButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.PrimaryButton);

                // Acquiring the gear advances the passage and resets paging to page 0.
                view.PrimaryButton.onClick.Invoke();
                Assert.That(session.HasScrapGear, Is.True);
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.SecondaryButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SecondaryButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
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
