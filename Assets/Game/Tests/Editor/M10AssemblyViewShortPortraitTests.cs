using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M10AssemblyViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInChinese()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void ShortPortraitLayoutKeepsAllControlsAtPhoneTouchFloorInEnglish()
        {
            VerifyShortPortraitLayout(RpgUiLocalization.English);
        }

        private static void VerifyShortPortraitLayout(string language)
        {
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M10 assembly short portrait");
            M10AssemblyView view = null;
            int commitRequests = 0;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = M10AssemblyViewLifecycleTests.CreateVerifiedSession();
                view = new M10AssemblyView(
                    root.transform,
                    session,
                    threeRecordsMatched: () => true,
                    carriesM02BattleReport: () => true,
                    rc02LeverageWeakened: () => false,
                    rc05NeedsSupplyContract: () => true,
                    onCommitRequested: () => commitRequests++);
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1004f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitControls(canvas, new[] { view.Pager.NextButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m10-assembly-short-reading" + suffix, 320, 568);
                    FinishReading(view);
                }

                // Step to HanQiaoConfrontation ledger choice where all 3 choice buttons are active.
                view.ObserveNoticeButton.onClick.Invoke();
                FinishReading(view);
                view.ReconcileRecordsButton.onClick.Invoke();
                FinishReading(view);
                view.PresentM02CopyButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                Assert.That(session.BattleReportSource, Is.EqualTo(M10BattleReportSource.CarriedFromM02));

                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitControls(canvas, new[] { view.Pager.NextButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m10-assembly-short-corridor-reading" + suffix, 320, 568);
                    FinishReading(view);
                }

                AssertNativeShortPortraitControls(canvas, new[]
                {
                    view.PublishDraftButton,
                    view.TradeForConcessionsButton,
                    view.KeepConfidentialButton
                });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m10-assembly-short-ledger" + suffix, 320, 568);

                // Switch 320x568 <-> 320x800 preserving finished pager state and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 940f)));
                Assert.That(((RectTransform)view.PublishDraftButton.transform).sizeDelta.y,
                    Is.EqualTo(132f));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(180f, 72f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1004f)));
                Assert.That(((RectTransform)view.PublishDraftButton.transform).sizeDelta.y,
                    Is.EqualTo(136f));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(commitRequests, Is.EqualTo(0));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void FinishReading(M10AssemblyView view)
        {
            if (view.Pager != null && view.Pager.IsReading)
            {
                view.Pager.FinishAll();
                view.Pager.RevealPage();
            }
        }

        private static void AssertNativeShortPortraitControls(Canvas canvas, Button[] controls)
        {
            foreach (var button in controls)
            {
                var rect = (RectTransform)button.transform;
                Assert.That(rect.sizeDelta.y, Is.EqualTo(136f), button.name);
                Assert.That(rect.sizeDelta.x, Is.GreaterThanOrEqualTo(136f), button.name);
            }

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
            var probeObject = new GameObject("M10 assembly 320x568 raycast", typeof(Camera));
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
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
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
