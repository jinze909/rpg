using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04QiQueCupViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsQiQueCupControlsAt44PxFloorInChinese()
        {
            AssertShortPortraitCup(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsQiQueCupControlsAt44PxFloorInEnglish()
        {
            AssertShortPortraitCup(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitCup(string language, string suffix)
        {
            var root = new GameObject("M04 Qi Que cup short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;
            int completions = 0;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M04QiQueCupView(root.transform, true, true, _ => completions++);
                Canvas canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
                view.LayoutForViewportAspect(320f / 568f);

                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));

                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitTargets(root, canvas, view.Pager.NextButton);
                    view.Pager.FinishAll();
                }

                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
                AssertNativeShortPortraitTargets(root, canvas, view.AdvanceButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-qi-que-cup-short-offering" + suffix, 320, 568);

                // Advance to ChoosingReply (all 4 buttons active when debtKnown == true).
                view.AdvanceButton.onClick.Invoke();
                if (view.Pager.IsReading)
                {
                    AssertNativeShortPortraitTargets(root, canvas, view.Pager.NextButton);
                    view.Pager.FinishAll();
                }

                var activeChoices = new Button[4];
                for (int i = 0; i < 4; i++)
                {
                    activeChoices[i] = view.GetChoiceButton(i);
                    Assert.That(activeChoices[i].gameObject.activeInHierarchy, Is.True, "Choice " + i);
                    Assert.That(((RectTransform)activeChoices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(840f, 136f)), "Choice " + i);
                }
                AssertNativeShortPortraitTargets(root, canvas, activeChoices);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-qi-que-cup-short-choices" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 keeps the >= 44px touch floor and preserves finished pager.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.GetChoiceButton(0).transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.GetChoiceButton(0).transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                activeChoices[0].onClick.Invoke();
                if (view.Pager.IsReading) view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(completions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitTargets(
            GameObject root, Canvas canvas, params Button[] buttons)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var eventSystem = EventSystem.current ?? root.AddComponent<EventSystem>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M04 Qi cup 320x568 raycast", typeof(Camera));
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

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(eventSystem)
                    { button = PointerEventData.InputButton.Left };
                var corners = new Vector3[4];
                foreach (Button button in buttons)
                {
                    Assert.That(button.gameObject.activeInHierarchy, Is.True, button.name);
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px floor.");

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
