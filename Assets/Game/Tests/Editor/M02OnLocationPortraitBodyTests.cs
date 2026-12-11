using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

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

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(17));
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
                var inquiry = new M02BridgeInquiry(M02BridgeEvidence.None);
                inquiry.Begin();
                view = new M02BridgeInquiryView(
                    root.transform, inquiry, _ => { }, onObserved: null, onLocation: true);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(24));
                Assert.That(view.Pager.PageText.text, Is.Not.Empty);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Narrative.fontSize, Is.EqualTo(17));
                Assert.That(view.Narrative.resizeTextMaxSize, Is.EqualTo(17));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(17));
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
