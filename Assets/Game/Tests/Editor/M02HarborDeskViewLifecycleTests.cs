using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02HarborDeskViewLifecycleTests
    {
        private GameObject root;
        private M02HarborDeskView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 harbor desk lifecycle root");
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
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.PreferredFocusTarget, Is.Null);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksChooseAndLeaveWithoutMutatingDeskOrThrowing()
        {
            int finishedCalls = 0;
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ => finishedCalls++);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetActionButton(0).onClick.Invoke());
            Assert.DoesNotThrow(() => view.GetActionButton(1).onClick.Invoke());
            Assert.DoesNotThrow(() => view.LeaveButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Desk.LivingRegistryStamped, Is.False);
            Assert.That(view.Desk.QiQueDebtDiscovered, Is.False);
            Assert.That(view.Desk.Stage, Is.EqualTo(M02HarborDeskStage.Discussing));
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Host tore down harbor desk view and failed");
                });

            Assert.Throws<InvalidOperationException>(() => view.LeaveButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Desk.Stage, Is.EqualTo(M02HarborDeskStage.Discussing));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.LeaveButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.LeaveButton.transform.parent.localScale, Is.EqualTo(expectedScale));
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
            M02HarborDeskOutcome deliveredOutcome = null;
            int deliveredCount = 0;

            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, outcome =>
                {
                    deliveredCount++;
                    deliveredOutcome = outcome;
                });

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var actionButtons = new[]
            {
                view.GetActionButton(0),
                view.GetActionButton(1),
                view.GetActionButton(2),
                view.GetActionButton(3)
            };
            var actionLabels = new[]
            {
                actionButtons[0].GetComponentInChildren<Text>(),
                actionButtons[1].GetComponentInChildren<Text>(),
                actionButtons[2].GetComponentInChildren<Text>(),
                actionButtons[3].GetComponentInChildren<Text>()
            };
            var leaveLabel = view.LeaveButton.GetComponentInChildren<Text>();

            // Initial portrait layout: all 4 actions + leave button visible.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(view.TitleText.fontSize, Is.EqualTo(32));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(26));
            Assert.That(((RectTransform)actionButtons[0].transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 96f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 96f)));
            AssertNativePortraitRender(canvas,
                new[] { actionButtons[0], actionButtons[1], actionButtons[2], actionButtons[3], view.LeaveButton },
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.Dialogue, 8, "Dialogue"),
                    (actionLabels[0], 8, "Action0"),
                    (actionLabels[1], 8, "Action1"),
                    (actionLabels[2], 8, "Action2"),
                    (actionLabels[3], 8, "Action3"),
                    (leaveLabel, 8, "Leave")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-portrait-initial" + suffix, 320, 800);

            // Stamp living papers and ask about Qi Que's ship (intro + reply text).
            actionButtons[0].onClick.Invoke();
            Assert.That(view.Desk.LivingRegistryStamped, Is.True);
            Assert.That(actionButtons[0].gameObject.activeSelf, Is.False);
            actionButtons[1].onClick.Invoke();
            Assert.That(view.Desk.QiQueDebtDiscovered, Is.True);
            AssertNativePortraitRender(canvas,
                new[] { actionButtons[1], actionButtons[2], actionButtons[3], view.LeaveButton },
                new[]
                {
                    (view.TitleText, 8, "Title"),
                    (view.Dialogue, 8, "Dialogue"),
                    (actionLabels[1], 8, "Action1"),
                    (actionLabels[2], 8, "Action2"),
                    (actionLabels[3], 8, "Action3"),
                    (leaveLabel, 8, "Leave")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-portrait-reply" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 74f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.TitleText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 216f)));
            Assert.That(view.TitleText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 45f)));
            Assert.That(view.TitleText.fontSize, Is.EqualTo(24));
            Assert.That(view.TitleText.resizeTextForBestFit, Is.True);
            Assert.That(view.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 74f)));
            Assert.That(view.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(696f, 206f)));
            Assert.That(view.Dialogue.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(18));
            Assert.That(view.Dialogue.resizeTextForBestFit, Is.True);
            Assert.That(((RectTransform)actionButtons[0].transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -58f)));
            Assert.That(((RectTransform)actionButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(825f, 39f)));
            Assert.That(actionLabels[0].fontSize, Is.EqualTo(16));
            Assert.That(((RectTransform)view.LeaveButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -230f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta, Is.EqualTo(new Vector2(400f, 40f)));
            Assert.That(leaveLabel.fontSize, Is.EqualTo(16));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-legacy-layout" + suffix, 960, 540);

            // Return to portrait and leave to deliver outcome.
            view.LayoutForViewportAspect(320f / 800f);
            view.LeaveButton.onClick.Invoke();
            Assert.That(deliveredCount, Is.EqualTo(1));
            Assert.That(deliveredOutcome, Is.Not.Null);
            Assert.That(deliveredOutcome.OfficialShipOffered, Is.True);
            Assert.That(deliveredOutcome.QiQueDebtDiscovered, Is.True);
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
            var probeObject = new GameObject("M02 Harbor Desk 320x800 canvas raycast", typeof(Camera));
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
