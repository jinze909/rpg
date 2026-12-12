using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M01OnLocationPortraitBodyTests
    {
        [Test]
        public void DockBriefingOnLocationEnlargesBodyAndReservesFooterInNarrowPortrait()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("M01 dock on-location portrait");
            M01DockBriefingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M01DockBriefingView(root.transform, () => { }, onLocation: true);
                Canvas canvas = view.Dialogue.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(17));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                AssertOnLocationNextButton(view.Pager, portrait: false);

                view.LayoutForViewportAspect(320f / 800f);
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(24));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: true);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m01-dock-briefing-on-location-portrait-zh", 320, 800);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: true);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m01-dock-briefing-on-location-portrait-en", 320, 800);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(17));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                AssertOnLocationNextButton(view.Pager, portrait: false);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        [Test]
        public void WestLaneOnLocationEnlargesBodyAndReservesFooterInNarrowPortrait()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("M01 west lane on-location portrait");
            M01WestLaneView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M01WestLaneView(
                    root.transform, M00RollCallOutcome.Silent, false, _ => { }, onLocation: true);
                Canvas canvas = view.DialogueText.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(18));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(18));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                AssertOnLocationNextButton(view.Pager, portrait: false);

                view.LayoutForViewportAspect(320f / 800f);
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(24));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: true);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m01-west-lane-on-location-portrait-zh", 320, 800);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Canvas.ForceUpdateCanvases();
                view.Pager.RevealPage();
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: true);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m01-west-lane-on-location-portrait-en", 320, 800);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(18));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(18));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                AssertOnLocationNextButton(view.Pager, portrait: false);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertOnLocationNextButton(RpgDialoguePager pager, bool portrait)
        {
            Assert.That(pager.NextButton, Is.Not.Null);
            var nextRect = (RectTransform)pager.NextButton.transform;
            Assert.That(nextRect.sizeDelta, Is.EqualTo(portrait ? new Vector2(124f, 36f) : new Vector2(64f, 26f)));
            Assert.That(nextRect.pivot, Is.EqualTo(portrait ? new Vector2(0.75f, 0.65f) : new Vector2(0.5f, 0.5f)));
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            Assert.That(nextLabel, Is.Not.Null);
            Assert.That(nextLabel.fontSize, Is.EqualTo(portrait ? 24 : 14));
            Assert.That(nextLabel.resizeTextForBestFit, Is.EqualTo(!portrait));
            Assert.That(nextLabel.rectTransform.offsetMin, Is.EqualTo(portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f)));
            Assert.That(nextLabel.rectTransform.offsetMax, Is.EqualTo(portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f)));
        }
    }
}
