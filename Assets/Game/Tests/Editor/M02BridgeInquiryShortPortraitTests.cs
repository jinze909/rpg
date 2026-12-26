using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02BridgeInquiryShortPortraitTests
    {
        private GameObject root;
        private M02BridgeInquiryView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 bridge inquiry short portrait root");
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
        public void ShortPortraitCardReaches44PxTouchFloorInChinese()
        {
            AssertShortPortraitCard(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitCardReaches44PxTouchFloorInEnglish()
        {
            AssertShortPortraitCard(RpgUiLocalization.English, "-en");
        }

        [Test]
        public void ShortPortraitOnLocationReaches44PxTouchFloorInChinese()
        {
            AssertShortPortraitOnLocation(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitOnLocationReaches44PxTouchFloorInEnglish()
        {
            AssertShortPortraitOnLocation(RpgUiLocalization.English, "-en");
        }

        private void AssertShortPortraitCard(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            int completions = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => completions++);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Button[] clueButtons =
            {
                view.GetEvidenceButton(0),
                view.GetEvidenceButton(1),
                view.GetEvidenceButton(2)
            };
            Text[] clueLabels =
            {
                clueButtons[0].GetComponentInChildren<Text>(),
                clueButtons[1].GetComponentInChildren<Text>(),
                clueButtons[2].GetComponentInChildren<Text>()
            };
            Text continueLabel = view.ContinueButton.GetComponentInChildren<Text>();

            // State 1: Warehouse with longest combined copy (intro + third bell clue).
            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1660f)));
            clueButtons[2].onClick.Invoke();
            Assert.That(inquiry.LastExamined, Is.EqualTo(M02BridgeEvidence.ThirdBellSignal));

            Button[] warehouseControls =
            {
                clueButtons[0],
                clueButtons[1],
                clueButtons[2],
                view.ContinueButton
            };
            AssertNativeShortPortraitRender(canvas, warehouseControls, new[]
            {
                (view.Heading, 10, "heading"),
                (view.Narrative, 8, "narrative"),
                (clueLabels[0], 9, "clue 0"),
                (clueLabels[1], 9, "clue 1"),
                (clueLabels[2], 9, "clue 2"),
                (continueLabel, 10, "continueLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-short-warehouse" + suffix, 320, 568);

            // State 2: Harbor archive (1 clue + Leave button stacked cleanly below it).
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            clueButtons[0].onClick.Invoke();
            Assert.That(inquiry.LastExamined, Is.EqualTo(M02BridgeEvidence.WarReportDraft));

            Button[] archiveControls =
            {
                clueButtons[0],
                view.ContinueButton
            };
            AssertNativeShortPortraitRender(canvas, archiveControls, new[]
            {
                (view.Heading, 10, "heading"),
                (view.Narrative, 8, "narrative"),
                (clueLabels[0], 9, "archive clue"),
                (continueLabel, 10, "continueLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-short-archive" + suffix, 320, 568);

            // Tall portrait and landscape restore exact geometry.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1760f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 104f)));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(450f, 46f)));

            view.LayoutForViewportAspect(320f / 568f);
            view.ContinueButton.onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
        }

        private void AssertShortPortraitOnLocation(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            int completions = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => completions++, onLocation: true);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Button[] clueButtons =
            {
                view.GetEvidenceButton(0),
                view.GetEvidenceButton(1),
                view.GetEvidenceButton(2)
            };
            Text[] clueLabels =
            {
                clueButtons[0].GetComponentInChildren<Text>(),
                clueButtons[1].GetComponentInChildren<Text>(),
                clueButtons[2].GetComponentInChildren<Text>()
            };
            Text continueLabel = view.ContinueButton.GetComponentInChildren<Text>();

            // State 1: Reading with pager Next button >= 44 px.
            view.LayoutForViewportAspect(320f / 568f);
            Canvas.ForceUpdateCanvases();
            view.Pager.RevealPage();
            // The trimmed English intro (FUN-001) fits one short-portrait page,
            // so there is only a Next button to measure while more pages wait.
            if (view.Pager.HasMorePages)
            {
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                AssertNativeShortPortraitRender(canvas, new[] { view.Pager.NextButton }, new[]
                {
                    (view.Heading, 8, "heading"),
                    (view.Pager.PageText, 8, "page text")
                });
            }
            else
            {
                AssertNativeShortPortraitRender(canvas, new Button[0], new[]
                {
                    (view.Heading, 8, "heading"),
                    (view.Pager.PageText, 8, "page text")
                });
            }
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-on-location-short-reading" + suffix, 320, 568);

            // State 2: Warehouse 3 clues + Continue button >= 44 px with zero overlap.
            view.Pager.FinishAll();
            Button[] warehouseControls =
            {
                clueButtons[0],
                clueButtons[1],
                clueButtons[2],
                view.ContinueButton
            };
            AssertNativeShortPortraitRender(canvas, warehouseControls, new[]
            {
                (view.Heading, 8, "heading"),
                (view.Pager.PageText, 8, "page text"),
                (clueLabels[0], 9, "clue 0"),
                (clueLabels[1], 9, "clue 1"),
                (clueLabels[2], 9, "clue 2"),
                (continueLabel, 9, "continueLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-on-location-short-warehouse" + suffix, 320, 568);

            // State 3: Harbor archive 1 clue + Leave button >= 44 px.
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            view.Pager.FinishAll();
            Button[] archiveControls =
            {
                clueButtons[0],
                view.ContinueButton
            };
            AssertNativeShortPortraitRender(canvas, archiveControls, new[]
            {
                (view.Heading, 8, "heading"),
                (view.Pager.PageText, 8, "page text"),
                (clueLabels[0], 9, "archive clue"),
                (continueLabel, 9, "continueLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-bridge-inquiry-on-location-short-archive" + suffix, 320, 568);

            // Restore tall portrait and landscape cleanly without losing finished choices.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(124f, 36f)));
            Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.DialogueAdvanceSize));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(((RectTransform)view.Narrative.transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.DialogueTextSize));

            view.LayoutForViewportAspect(320f / 568f);
            view.ContinueButton.onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
        }

        private static void AssertNativeShortPortraitRender(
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
            var probeObject = new GameObject("M02BridgeInquiry 320x568 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 568, 24);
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
                    568f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var screenRects = new List<(string name, Rect rect)>(controls.Length);
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    float heightPx = high.y - low.y;
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f,
                        Is.True, button.name + " must fit 320x568 viewport.");
                    Assert.That(heightPx, Is.GreaterThanOrEqualTo(44f),
                        button.name + " must meet 44 px mobile touch-target floor on 320x568.");
                    var rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    foreach (var prev in screenRects)
                    {
                        Assert.That(rect.Overlaps(prev.rect), Is.False,
                            button.name + " must not overlap " + prev.name + ".");
                    }
                    screenRects.Add((button.name, rect));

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
                        fieldName + " rendered font size must reach short-portrait readability floor.");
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
                        fieldName + " must render unclipped on 320x568.");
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
