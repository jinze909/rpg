using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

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

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(17));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(24));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(17));
                Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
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

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(18));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(18));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(24));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.DialogueText.fontSize, Is.EqualTo(18));
                Assert.That(view.DialogueText.resizeTextMaxSize, Is.EqualTo(18));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
