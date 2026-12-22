using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02HarborDeskShortPortraitTests
    {
        private GameObject root;
        private M02HarborDeskView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 harbor desk short portrait root");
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
            int completions = 0;
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ => completions++);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Button[] actionButtons =
            {
                view.GetActionButton(0),
                view.GetActionButton(1),
                view.GetActionButton(2),
                view.GetActionButton(3)
            };
            Text[] actionLabels =
            {
                actionButtons[0].GetComponentInChildren<Text>(),
                actionButtons[1].GetComponentInChildren<Text>(),
                actionButtons[2].GetComponentInChildren<Text>(),
                actionButtons[3].GetComponentInChildren<Text>()
            };
            Text leaveLabel = view.LeaveButton.GetComponentInChildren<Text>();

            // All 5 controls (4 actions + Leave) must clear 44 px with longest combined copy.
            view.LayoutForViewportAspect(320f / 568f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1680f)));
            actionButtons[1].onClick.Invoke();
            Assert.That(view.Desk.QiQueDebtDiscovered, Is.True);

            Button[] allControls =
            {
                actionButtons[0],
                actionButtons[1],
                actionButtons[2],
                actionButtons[3],
                view.LeaveButton
            };
            AssertNativeShortPortraitRender(canvas, allControls, new[]
            {
                (view.TitleText, 10, "title"),
                (view.Dialogue, 7, "dialogue"),
                (actionLabels[0], 8, "action 0"),
                (actionLabels[1], 8, "action 1"),
                (actionLabels[2], 8, "action 2"),
                (actionLabels[3], 8, "action 3"),
                (leaveLabel, 9, "leaveLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-short-card" + suffix, 320, 568);

            // Tall portrait and landscape restore exact geometry.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 96f)));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(400f, 40f)));

            view.LayoutForViewportAspect(320f / 568f);
            view.LeaveButton.onClick.Invoke();
            Assert.That(completions, Is.EqualTo(1));
        }

        private void AssertShortPortraitOnLocation(string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            int completions = 0;
            view = new M02HarborDeskView(root.transform,
                M01PensionChoice.RegisterLivingIdentity, _ => completions++, onLocation: true);

            Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Button[] actionButtons =
            {
                view.GetActionButton(0),
                view.GetActionButton(1),
                view.GetActionButton(2),
                view.GetActionButton(3)
            };
            Text[] actionLabels =
            {
                actionButtons[0].GetComponentInChildren<Text>(),
                actionButtons[1].GetComponentInChildren<Text>(),
                actionButtons[2].GetComponentInChildren<Text>(),
                actionButtons[3].GetComponentInChildren<Text>()
            };
            Text leaveLabel = view.LeaveButton.GetComponentInChildren<Text>();

            // State 1: Reading with pager Next button + always-visible Leave button >= 44 px, zero overlap.
            view.LayoutForViewportAspect(320f / 568f);
            Canvas.ForceUpdateCanvases();
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            AssertNativeShortPortraitRender(canvas, new[] { view.Pager.NextButton, view.LeaveButton }, new[]
            {
                (view.TitleText, 8, "title"),
                (view.Pager.PageText, 9, "page text"),
                (leaveLabel, 9, "leaveLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-on-location-short-reading" + suffix, 320, 568);

            // State 2: All 4 action buttons + Leave stacked above nameplate, >= 44 px, zero overlap.
            view.Pager.FinishAll();
            Button[] allControls =
            {
                actionButtons[0],
                actionButtons[1],
                actionButtons[2],
                actionButtons[3],
                view.LeaveButton
            };
            AssertNativeShortPortraitRender(canvas, allControls, new[]
            {
                (view.TitleText, 8, "title"),
                (view.Pager.PageText, 9, "page text"),
                (actionLabels[0], 8, "action 0"),
                (actionLabels[1], 8, "action 1"),
                (actionLabels[2], 8, "action 2"),
                (actionLabels[3], 8, "action 3"),
                (leaveLabel, 9, "leaveLabel")
            });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-harbor-desk-on-location-short-choices" + suffix, 320, 568);

            // Restore tall portrait and landscape cleanly without losing finished choices.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta.y,
                Is.EqualTo(96f));
            Assert.That(actionButtons[0].gameObject.activeSelf, Is.True);

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta,
                Is.EqualTo(RpgUiTheme.ChoiceSize));

            view.LayoutForViewportAspect(320f / 568f);
            view.LeaveButton.onClick.Invoke();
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
            var probeObject = new GameObject("M02HarborDesk 320x568 canvas raycast", typeof(Camera));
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
