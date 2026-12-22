using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02BridgeInquiryViewLifecycleTests
    {
        private GameObject root;
        private M02BridgeInquiryView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 bridge inquiry lifecycle root");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        [Test]
        public void IsDisposedTracksExplicitDisposeAndExternalCanvasDestruction()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.PreferredFocusTarget, Is.Null);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksExamineAndArchiveAdvanceWithoutMutatingInquiryOrThrowing()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            int observedCalls = 0;
            int completedCalls = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry,
                _ => completedCalls++, _ => observedCalls++);
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetEvidenceButton(0).onClick.Invoke());
            Assert.DoesNotThrow(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
            Assert.That(observedCalls, Is.Zero);
            Assert.That(completedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down bridge inquiry view and failed");
            });
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));

            Assert.Throws<InvalidOperationException>(() => view.ContinueButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.ContinueButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.ContinueButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitCardLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitCardLayout(RpgUiLocalization.English);
        }

        private void AssertPortraitCardLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            M02BridgeEvidence completedEvidence = M02BridgeEvidence.None;
            int completedCount = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry, found =>
            {
                completedCount++;
                completedEvidence = found;
            });

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var clueButtons = new[]
            {
                view.GetEvidenceButton(0),
                view.GetEvidenceButton(1),
                view.GetEvidenceButton(2)
            };
            var clueLabels = new[]
            {
                clueButtons[0].GetComponentInChildren<Text>(),
                clueButtons[1].GetComponentInChildren<Text>(),
                clueButtons[2].GetComponentInChildren<Text>()
            };
            var continueLabel = view.ContinueButton.GetComponentInChildren<Text>();

            // Warehouse state after examining ThirdBellSignal (intro + clue text + 3 clue buttons + continue).
            view.LayoutForViewportAspect(320f / 800f);
            clueButtons[2].onClick.Invoke();
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1760f)));
            Assert.That(view.Heading.fontSize, Is.EqualTo(32));
            Assert.That(view.Narrative.fontSize, Is.EqualTo(30));
            RectTransform bodyRect = view.Narrative.rectTransform;
            Assert.That(bodyRect.anchoredPosition.y + bodyRect.sizeDelta.y * 0.5f,
                Is.EqualTo(668f), "Reserve room for the header without moving this top edge.");
            Assert.That(bodyRect.sizeDelta.y, Is.EqualTo(932f),
                "Keep headroom for the complete long English witness response.");
            var firstClue = (RectTransform)clueButtons[0].transform;
            Assert.That(bodyRect.anchoredPosition.y - bodyRect.sizeDelta.y * 0.5f,
                Is.GreaterThan(firstClue.anchoredPosition.y + firstClue.sizeDelta.y * 0.5f),
                "Readable portrait copy must leave the first clue target clear.");
            AssertNativePortraitRender(canvas,
                new[] { clueButtons[0], clueButtons[1], clueButtons[2], view.ContinueButton },
                new[]
                {
                    (view.Heading, 8, "Heading"),
                    (view.Narrative, 10, "Narrative"),
                    (clueLabels[0], 10, "Clue0"),
                    (clueLabels[1], 10, "Clue1"),
                    (clueLabels[2], 10, "Clue2"),
                    (continueLabel, 10, "ContinueButton")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-portrait-warehouse" + suffix, 320, 800);

            // Enter the archive at the same aspect: Leave must move without a resize.
            var archiveContinue = (RectTransform)view.ContinueButton.transform;
            Vector2 warehouseContinue = archiveContinue.anchoredPosition;
            Assert.That(warehouseContinue, Is.EqualTo(new Vector2(0f, -724f)));
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(completedCount, Is.Zero);
            Assert.That(archiveContinue.anchoredPosition, Is.EqualTo(new Vector2(0f, -458f)));
            var archiveClue = (RectTransform)clueButtons[0].transform;
            float separation = archiveClue.anchoredPosition.y - archiveClue.sizeDelta.y * 0.5f -
                (archiveContinue.anchoredPosition.y + archiveContinue.sizeDelta.y * 0.5f);
            Assert.That(separation, Is.EqualTo(20f));
            Assert.That(Mathf.Abs(warehouseContinue.y - archiveContinue.anchoredPosition.y),
                Is.GreaterThan(archiveContinue.sizeDelta.y), "An old warehouse press cannot hit Leave.");
            Assert.That(clueButtons[0].gameObject.activeSelf, Is.True);
            Assert.That(clueButtons[1].gameObject.activeSelf, Is.False);
            Assert.That(clueButtons[2].gameObject.activeSelf, Is.False);
            clueButtons[0].onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            AssertNativePortraitRender(canvas,
                new[] { clueButtons[0], view.ContinueButton },
                new[]
                {
                    (view.Heading, 8, "Heading"),
                    (view.Narrative, 10, "Narrative"),
                    (clueLabels[0], 10, "ArchiveClue"),
                    (continueLabel, 10, "ContinueButton")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-portrait-archive" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 58f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 215f)));
            Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 50f)));
            Assert.That(view.Heading.fontSize, Is.EqualTo(24));
            Assert.That(view.Heading.resizeTextForBestFit, Is.True);
            Assert.That(view.Narrative.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 58f)));
            Assert.That(view.Narrative.rectTransform.sizeDelta, Is.EqualTo(new Vector2(692f, 205f)));
            Assert.That(view.Narrative.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.Narrative.fontSize, Is.EqualTo(19));
            Assert.That(((RectTransform)clueButtons[0].transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -69f)));
            Assert.That(((RectTransform)clueButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(820f, 46f)));
            Assert.That(clueLabels[0].fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.ContinueButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -225f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta, Is.EqualTo(new Vector2(450f, 46f)));
            Assert.That(continueLabel.fontSize, Is.EqualTo(17));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-legacy-layout" + suffix, 960, 540);

            // Return to portrait and keep the two archive actions adjacent.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(archiveContinue.anchoredPosition, Is.EqualTo(new Vector2(0f, -458f)));
            view.ContinueButton.onClick.Invoke();
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(completedEvidence, Is.EqualTo(
                M02BridgeEvidence.ThirdBellSignal | M02BridgeEvidence.WarReportDraft));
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
            var probeObject = new GameObject("M02 Bridge Inquiry 320x800 canvas raycast", typeof(Camera));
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
