using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02OnLocationPortraitBodyTests
    {
        [Test]
        public void MissingReturnOnLocationEnlargesBodyInNarrowPortraitAndRestoresLandscape()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("M02 missing-return on-location portrait");
            M02MissingReturnView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M02MissingReturnView(
                    root.transform,
                    M01PensionChoice.RequestMissingReturnReview,
                    M02BridgeEvidence.None,
                    assistanceAccepted: false,
                    _ => { },
                    onLocation: true);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: false);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                AssertOnLocationNextButton(view.Pager, portrait: true);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                AssertOnLocationNextButton(view.Pager, portrait: true);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(17));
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
        public void BridgeInquiryOnLocationEnlargesBodyInNarrowPortraitAndRestoresLandscape()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("M02 bridge inquiry on-location portrait");
            M02BridgeInquiryView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var inquiry = new M02BridgeInquiry();
                inquiry.Begin();
                view = new M02BridgeInquiryView(
                    root.transform, inquiry, _ => { }, onObserved: null, onLocation: true);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                AssertOnLocationNextButton(view.Pager, portrait: false);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                AssertOnLocationNextButton(view.Pager, portrait: true);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);
                AssertOnLocationNextButton(view.Pager, portrait: true);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(17));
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
