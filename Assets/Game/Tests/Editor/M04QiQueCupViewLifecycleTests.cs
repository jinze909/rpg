using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M04QiQueCupViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksEncounterMutation()
        {
            var root = new GameObject("M04QiQueCupCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;

            try
            {
                int completions = 0;
                view = new M04QiQueCupView(root.transform, true, true, _ => completions++);
                Assert.That(view.IsDisposed, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                var advance = view.AdvanceButton;
                var choice0 = view.GetChoiceButton(0);

                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => advance.onClick.Invoke());
                Assert.DoesNotThrow(() => choice0.onClick.Invoke());
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.OfferingCup));
                Assert.That(view.Encounter.CupTaken, Is.False);
                Assert.That(completions, Is.Zero);

                string alternate = previousLanguage == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English
                    : RpgUiLocalization.Chinese;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(alternate));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FarewellPageControlDoesNotOverlapTheBodyInEitherLanguage()
        {
            var root = new GameObject("M04QiQueCupFooterRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04QiQueCupView view = null;

            try
            {
                view = new M04QiQueCupView(root.transform, true, true, _ => { });
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    bool chinese = language == RpgUiLocalization.Chinese;
                    RpgUiLocalization.SetLanguage(language);
                    view.LayoutForViewportAspect(chinese ? 9f / 20f : 21f / 9f);
                    // Repeat the authored narration to exercise a full body page,
                    // regardless of later edits to the length of the opening.
                    string narration = view.Dialogue.text;
                    Assert.That(narration, Is.Not.Empty);
                    view.Dialogue.text = string.Concat(System.Linq.Enumerable.Repeat(narration + "\n", 10));
                    view.Pager.Sync();
                    Assert.That(view.Pager.HasMorePages, Is.True);
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);

                    var body = new Vector3[4];
                    var next = new Vector3[4];
                    view.Pager.PageText.rectTransform.GetWorldCorners(body);
                    ((RectTransform)view.Pager.NextButton.transform).GetWorldCorners(next);
                    Assert.That(body[0].y, Is.GreaterThan(next[1].y),
                        "The next control must be below the last usable body line (" + language + ").");
                }
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutThrowingOrDisposing()
        {
            var root = new GameObject("M04QiQueCupAspectRoot");
            M04QiQueCupView view = null;

            try
            {
                view = new M04QiQueCupView(root.transform, true, false, _ => { });
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NegativeInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(-1f));
                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
