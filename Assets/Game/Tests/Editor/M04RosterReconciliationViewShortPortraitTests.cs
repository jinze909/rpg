using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04RosterReconciliationViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsAllRosterButtonsAt44PxFloorInChinese()
        {
            AssertShortPortraitLayout(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsAllRosterButtonsAt44PxFloorInEnglish()
        {
            AssertShortPortraitLayout(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitLayout(string language, string suffix)
        {
            var root = new GameObject("M04 roster short portrait" + suffix);
            M04RosterReconciliationView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var ledger = new M04RosterLedger();
                ledger.AddEntry("dead-1", language == RpgUiLocalization.Chinese ? "陈砚" : "Chen Yan",
                    M04RosterStatus.ListedDead);
                ledger.MarkConfirmedAtDock("dead-1");
                ledger.AddEntry("booked-1", language == RpgUiLocalization.Chinese ? "周明" : "Zhou Ming",
                    M04RosterStatus.ConfirmedAtDock);
                ledger.AddEntry("booked-2", language == RpgUiLocalization.Chinese ? "林安" : "Lin An",
                    M04RosterStatus.ConfirmedAtDock);
                Assert.That(ledger.TryBookForVoyage("booked-1", 2), Is.True);
                Assert.That(ledger.TryBookForVoyage("booked-2", 2), Is.True);

                int completions = 0;
                view = new M04RosterReconciliationView(
                    root.transform, ledger, 1, _ => completions++, () => { });

                Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
                Button[] allButtons =
                {
                    view.PrevButton,
                    view.NextButton,
                    view.ConfirmDockButton,
                    view.ResolveRollButton,
                    view.BookButton,
                    view.UnbookButton,
                    view.DeclineButton,
                    view.FinishButton,
                    view.BackButton
                };

                (Text label, int minRenderedPx, string fieldName)[] allLabels =
                {
                    (view.Heading, 10, "heading"),
                    (view.Summary, 9, "summary"),
                    (view.SelectedDetails, 9, "selectedDetails"),
                    (view.PrevButton.GetComponentInChildren<Text>(), 9, "prevLabel"),
                    (view.NextButton.GetComponentInChildren<Text>(), 9, "nextLabel"),
                    (view.ConfirmDockButton.GetComponentInChildren<Text>(), 9, "confirmDockLabel"),
                    (view.ResolveRollButton.GetComponentInChildren<Text>(), 9, "resolveRollLabel"),
                    (view.BookButton.GetComponentInChildren<Text>(), 9, "bookLabel"),
                    (view.UnbookButton.GetComponentInChildren<Text>(), 9, "unbookLabel"),
                    (view.DeclineButton.GetComponentInChildren<Text>(), 9, "declineLabel"),
                    (view.FinishButton.GetComponentInChildren<Text>(), 9, "finishLabel"),
                    (view.BackButton.GetComponentInChildren<Text>(), 9, "backLabel")
                };

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                foreach (var button in allButtons)
                    Assert.That(((RectTransform)button.transform).sizeDelta.y, Is.EqualTo(136f), button.name);
                AssertNativeShortPortraitRender(root, canvas, allButtons, allLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-roster-short-discrepancy" + suffix, 320, 568);

                // Resolve discrepancy and unbook excess berth in short portrait.
                view.ResolveRollButton.onClick.Invoke();
                view.NextButton.onClick.Invoke();
                view.UnbookButton.onClick.Invoke();
                Assert.That(view.SelectedIndex, Is.EqualTo(1));
                Assert.That(view.FinishButton.interactable, Is.True);
                AssertNativeShortPortraitRender(root, canvas, allButtons, allLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-roster-short-ready" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 preserves selected entry and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.SelectedIndex, Is.EqualTo(1));
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1480f)));
                Assert.That(((RectTransform)view.PrevButton.transform).sizeDelta.y, Is.EqualTo(84f));
                Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta.y, Is.EqualTo(88f));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.SelectedIndex, Is.EqualTo(1));
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.FinishButton.transform).sizeDelta.y, Is.EqualTo(136f));

                view.FinishButton.onClick.Invoke();
                Assert.That(completions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitRender(
            GameObject root,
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
            var probeObject = new GameObject("M04Roster 320x568 canvas raycast", typeof(Camera));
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
                var screenRects = new List<Rect>(controls.Length);
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
                    var rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    foreach (var other in screenRects)
                        Assert.That(rect.Overlaps(other), Is.False, button.name + " must not overlap another button.");
                    screenRects.Add(rect);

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
                        fieldName + " must render unclipped at 320x568.");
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
