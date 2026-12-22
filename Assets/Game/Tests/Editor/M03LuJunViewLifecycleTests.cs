using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M03LuJunViewLifecycleTests
    {
        private GameObject root;
        private M03LuJunView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M03 Lu Jun lifecycle root");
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
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksAdvanceAndVoyageChoiceWithoutMutatingEncounterOrThrowing()
        {
            int finishedCalls = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.FerrymanLog, true, _ => finishedCalls++);
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.GetChoiceButton(0).onClick.Invoke());
            Assert.DoesNotThrow(() => view.AdvanceButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Voyage, Is.Null);
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false, _ =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down Lu Jun view and failed");
            });
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));

            Assert.Throws<InvalidOperationException>(() => view.GetChoiceButton(1).onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Voyage, Is.Null);
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.AdvanceButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.AdvanceButton.transform.parent.localScale, Is.EqualTo(expectedScale));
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
            M03LuJunEncounter deliveredEncounter = null;
            int deliveredCount = 0;

            view = new M03LuJunView(root.transform, M02BridgeEvidence.WarReportDraft, true,
                encounter =>
                {
                    deliveredCount++;
                    deliveredEncounter = encounter;
                });

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>();
            var informantLabel = view.InformantButton.GetComponentInChildren<Text>();
            var choiceButtons = new[]
            {
                view.GetChoiceButton(0),
                view.GetChoiceButton(1),
                view.GetChoiceButton(2),
                view.GetChoiceButton(3),
                view.GetChoiceButton(4)
            };
            var choiceLabels = new[]
            {
                choiceButtons[0].GetComponentInChildren<Text>(),
                choiceButtons[1].GetComponentInChildren<Text>(),
                choiceButtons[2].GetComponentInChildren<Text>(),
                choiceButtons[3].GetComponentInChildren<Text>(),
                choiceButtons[4].GetComponentInChildren<Text>()
            };

            // Stage 1: VisitingVeterans (roll call + informant button stacked).
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(32));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(30));
            AssertNativePortraitRender(canvas,
                new[] { view.InformantButton, view.AdvanceButton },
                new[]
                {
                    (view.HeadingText, 10, "Heading"),
                    (view.Dialogue, 10, "Dialogue"),
                    (informantLabel, 10, "Informant"),
                    (advanceLabel, 10, "Advance")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-portrait-rollcall" + suffix, 320, 800);

            // Advance through roll call and opening -> RespondingToConfession (longest body + 3 choices).
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.RespondingToConfession));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(30));
            AssertNativePortraitRender(canvas,
                new[] { choiceButtons[0], choiceButtons[1], choiceButtons[2] },
                new[]
                {
                    (view.HeadingText, 10, "Heading"),
                    (view.Dialogue, 10, "Dialogue"),
                    (choiceLabels[0], 10, "Choice0"),
                    (choiceLabels[1], 10, "Choice1"),
                    (choiceLabels[2], 10, "Choice2")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-portrait-confession" + suffix, 320, 800);

            // Advance to ChoosingVoyage (5 voyage choices).
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            choiceButtons[0].onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(30));
            AssertNativePortraitRender(canvas,
                choiceButtons,
                new[]
                {
                    (view.HeadingText, 10, "Heading"),
                    (view.Dialogue, 10, "Dialogue"),
                    (choiceLabels[0], 10, "Choice0"),
                    (choiceLabels[1], 10, "Choice1"),
                    (choiceLabels[2], 10, "Choice2"),
                    (choiceLabels[3], 10, "Choice3"),
                    (choiceLabels[4], 10, "Choice4")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-portrait-voyage" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 106f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.HeadingText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 218f)));
            Assert.That(view.HeadingText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(835f, 48f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(23));
            Assert.That(view.HeadingText.resizeTextForBestFit, Is.True);
            Assert.That(view.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 106f)));
            Assert.That(view.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(690f, 151f)));
            Assert.That(view.Dialogue.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(19));
            Assert.That(view.Dialogue.resizeTextForBestFit, Is.True);
            Assert.That(((RectTransform)choiceButtons[0].transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -29f)));
            Assert.That(((RectTransform)choiceButtons[0].transform).sizeDelta, Is.EqualTo(new Vector2(825f, 39f)));
            Assert.That(choiceLabels[0].fontSize, Is.EqualTo(17));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m03-lu-jun-legacy-layout" + suffix, 960, 540);

            // Return to portrait and pick voyage choice to deliver.
            view.LayoutForViewportAspect(320f / 800f);
            choiceButtons[0].onClick.Invoke();
            Assert.That(deliveredCount, Is.EqualTo(1));
            Assert.That(deliveredEncounter, Is.Not.Null);
            Assert.That(deliveredEncounter.Stage, Is.EqualTo(M03LuJunStage.Complete));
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
            var probeObject = new GameObject("M03 Lu Jun 320x800 canvas raycast", typeof(Camera));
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
