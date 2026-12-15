using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05SeranLettersViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksChoiceAndCompletion()
        {
            var root = new GameObject("M05SeranCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M05SeranLettersView view = null;

            try
            {
                int completions = 0;
                view = new M05SeranLettersView(root.transform, _ => completions++);
                Assert.That(view.IsDisposed, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                var take = view.TakeButton;
                var readPacket = view.ReadPacketButton;
                var cont = view.ContinueButton;

                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => take.onClick.Invoke());
                Assert.DoesNotThrow(() => readPacket.onClick.Invoke());
                Assert.DoesNotThrow(() => cont.onClick.Invoke());
                Assert.That(view.SelectedDecision, Is.Null);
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
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutThrowingOrDisposing()
        {
            var root = new GameObject("M05SeranAspectRoot");
            M05SeranLettersView view = null;

            try
            {
                view = new M05SeranLettersView(root.transform, _ => { });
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

        [Test]
        public void FinishedControlsViaContinuePersistAcrossPortraitSwitch()
        {
            var root = new GameObject("M05SeranContinuePortraitPersistence");
            M05SeranLettersView view = null;
            string prevLang = RpgUiLocalization.Language;
            float prevTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                view = new M05SeranLettersView(root.transform, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked decision controls must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = prevTyping;
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
