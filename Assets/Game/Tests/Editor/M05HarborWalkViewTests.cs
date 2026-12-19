using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05HarborWalkViewTests
    {
        [Test]
        public void RepairRumorAndMarketAccusationAdvanceInScriptOrderOnlyOnce()
        {
            var root = new GameObject("M05 harbor script test");
            M05HarborWalkView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int completed = 0;
                view = new M05HarborWalkView(root.transform, () => completed++);
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.RepairStall));
                Assert.That(view.Dialogue.text, Does.Contain("Tax Collector"));
                Assert.That(view.Dialogue.text, Does.Contain("Shen Li checked our tools this morning"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Dialogue.text, Does.Contain("沈工今早点过这一班的工具"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                Assert.That(view.Dialogue.text, Does.Contain("Three boats"));
                Assert.That(view.Dialogue.text, Does.Contain("rumor"));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.MarketAccusation));
                Assert.That(view.Dialogue.text, Does.Contain("half a bowl"));
                Assert.That(completed, Is.Zero);
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HarborAdvanceLabelRemainsReadableDuringKeyboardFocusAndPress()
        {
            var root = new GameObject("M05 harbor advance contrast");
            M05HarborWalkView view = null;
            try
            {
                view = new M05HarborWalkView(root.transform, () => { });
                Button button = view.AdvanceButton;
                var label = button.GetComponentInChildren<Text>(true);
                Assert.That(label, Is.Not.Null);
                var tint = button.colors;
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.ColorTint));
                Assert.That(button.image.color, Is.EqualTo(Color.white));
                Assert.That(tint.colorMultiplier, Is.EqualTo(1f));
                foreach (Color background in new[] {
                    tint.normalColor, tint.highlightedColor, tint.selectedColor, tint.pressedColor })
                {
                    var ink = label.color.linear;
                    var fill = background.linear;
                    float inkLuminance = 0.2126f * ink.r + 0.7152f * ink.g + 0.0722f * ink.b;
                    float fillLuminance = 0.2126f * fill.r + 0.7152f * fill.g + 0.0722f * fill.b;
                    float ratio = (Mathf.Max(inkLuminance, fillLuminance) + 0.05f) /
                        (Mathf.Min(inkLuminance, fillLuminance) + 0.05f);
                    Assert.That(ratio, Is.GreaterThanOrEqualTo(4.5f));
                }
                Assert.That(tint.selectedColor, Is.Not.EqualTo(tint.normalColor),
                    "Keyboard and gamepad focus still needs its own visible state.");
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SpeakerPortraitTracksEachHarborBeatWithPointFilteredPixelArtAndHidesOnFinish()
        {
            var root = new GameObject("M05 harbor portrait test");
            M05HarborWalkView view = null;
            try
            {
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);

                view = new M05HarborWalkView(root.transform, () => { });
                AssertPortrait(view.SpeakerPortrait, manifest.HarborRepairer);

                view.AdvanceButton.onClick.Invoke();
                AssertPortrait(view.SpeakerPortrait, manifest.OuterHarborFisher);

                view.AdvanceButton.onClick.Invoke();
                AssertPortrait(view.SpeakerPortrait, manifest.MiningFamilySaltVendor);

                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
                Assert.That(view.SpeakerPortrait.sprite, Is.Null);
                Assert.That(view.SpeakerPortrait.enabled, Is.False);
                Assert.That(view.SpeakerPortrait.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void IsolatedHarborBeatShowsOnlyItsOwnLocationAndCanRetryHostFailure()
        {
            foreach (M05HarborBeat beat in new[]
            {
                M05HarborBeat.RepairStall,
                M05HarborBeat.FisherRumor,
                M05HarborBeat.MarketAccusation
            })
            {
                var root = new GameObject("M05 isolated harbor beat " + beat);
                M05HarborWalkView view = null;
                try
                {
                    int attempts = 0;
                    view = new M05HarborWalkView(root.transform, () =>
                    {
                        attempts++;
                        if (attempts == 1)
                            throw new InvalidOperationException("Failed scene handoff");
                    }, beat);
                    Assert.That(view.Beat, Is.EqualTo(beat));
                    Assert.That(view.Dialogue.text,
                        Is.EqualTo(M05HarborWalkCopy.Describe(beat, false)));
                    Assert.Throws<InvalidOperationException>(() =>
                        view.AdvanceButton.onClick.Invoke());
                    Assert.That(view.Beat, Is.EqualTo(beat),
                        "The current location remains open for a retry.");
                    view.AdvanceButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
                    Assert.That(attempts, Is.EqualTo(2));
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var invalidRoot = new GameObject("Invalid harbor beat");
            try
            {
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    new M05HarborWalkView(invalidRoot.transform, () => { },
                        M05HarborBeat.Finished));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(invalidRoot);
            }
        }

        [Test]
        public void LocaleSwitchAndAspectChangesPreserveTheWitnessedBeat()
        {
            var root = new GameObject("M05 language and viewport");
            M05HarborWalkView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M05HarborWalkView(root.transform, () => { });
                view.AdvanceButton.onClick.Invoke();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                Assert.That(view.Dialogue.text, Does.Contain("三条船撞礁"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("我爹那个月只吃半碗"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DialoguePanelIsBottomAnchoredInsteadOfAFullScreenBackdrop()
        {
            var root = new GameObject("M05 lower safe region");
            M05HarborWalkView view = null;
            try
            {
                view = new M05HarborWalkView(root.transform, () => { });
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.anchorMax.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(220f));
                Assert.That(view.Panel.sizeDelta.x,
                    Is.LessThan(RpgUiTheme.ReferenceWidth));
                Assert.That(view.AdvanceButton.name, Is.EqualTo("M05 harbor advance"));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ParentInputLockPreventsWitnessingAndCompletionUntilUnlocked()
        {
            var root = new GameObject("M05 harbor input lock");
            M05HarborWalkView view = null;
            try
            {
                int completed = 0;
                var observed = new System.Collections.Generic.List<M05HarborBeat>();
                view = new M05HarborWalkView(root.transform, () => completed++,
                    observed.Add);
                CanvasGroup group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                foreach (M05HarborBeat beat in new[]
                {
                    M05HarborBeat.RepairStall,
                    M05HarborBeat.FisherRumor,
                    M05HarborBeat.MarketAccusation
                })
                {
                    Assert.That(view.Beat, Is.EqualTo(beat));
                    int previousCount = observed.Count;
                    group.interactable = false;
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.False);
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.Beat, Is.EqualTo(beat));
                    Assert.That(observed.Count, Is.EqualTo(previousCount));
                    Assert.That(completed, Is.Zero);

                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.Beat, Is.EqualTo(beat));
                    Assert.That(observed.Count, Is.EqualTo(previousCount));
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(observed.Count, Is.EqualTo(previousCount + 1));
                    Assert.That(observed[previousCount], Is.EqualTo(beat));
                }
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(observed.Count, Is.EqualTo(3));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedFinalHostTransitionRetainsTheLastBeatForRetry()
        {
            var root = new GameObject("M05 transition retry");
            M05HarborWalkView view = null;
            try
            {
                int attempts = 0;
                view = new M05HarborWalkView(root.transform, () =>
                {
                    attempts++;
                    view.AdvanceButton.onClick.Invoke();
                    if (attempts == 1)
                        throw new InvalidOperationException("Host unavailable");
                });
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() =>
                    view.AdvanceButton.onClick.Invoke());
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.MarketAccusation));
                Assert.That(view.AdvanceButton.interactable, Is.True);
                Assert.That(attempts, Is.EqualTo(1));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalRejectsLateInputAndInvalidStagesNeverInventDialogue()
        {
            var root = new GameObject("M05 teardown");
            M05HarborWalkView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new M05HarborWalkView(null, () => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M05HarborWalkView(root.transform, null));
                int completed = 0;
                view = new M05HarborWalkView(root.transform, () => completed++);
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                ButtonClickAfterDispose(view);
                Assert.That(completed, Is.Zero);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0.5f));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    M05HarborWalkCopy.Title((M05HarborBeat)100, true));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    M05HarborWalkCopy.Describe((M05HarborBeat)(-1), false));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortrait(Image portrait, Sprite expected)
        {
            Assert.That(portrait, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(portrait.sprite, Is.EqualTo(expected));
            Assert.That(portrait.preserveAspect, Is.True);
            Assert.That(portrait.raycastTarget, Is.False);
            Assert.That(portrait.enabled, Is.True);
            Assert.That(portrait.gameObject.activeSelf, Is.True);
            Assert.That(portrait.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(portrait.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
        }

        private static void ButtonClickAfterDispose(M05HarborWalkView view)
        {
            var button = view.AdvanceButton;
            view.Dispose();
            button.onClick.Invoke();
        }

        [Test]
        public void OverheardSpeakersTakeTheNameplateAndNarrationRestoresThePlaceInEnglish() =>
            OverheardSpeakersTakeTheNameplateAndNarrationRestoresThePlace("en", "Miner A", "Miner B", "Miner's daughter", "REPAIR STALL");
        [Test]
        public void OverheardSpeakersTakeTheNameplateAndNarrationRestoresThePlaceInChinese() =>
            OverheardSpeakersTakeTheNameplateAndNarrationRestoresThePlace("zh", "矿工甲", "矿工乙", "矿工家属", "修船摊");

        private void OverheardSpeakersTakeTheNameplateAndNarrationRestoresThePlace(string language,
            string minerA, string minerB, string accuser, string place)
        {
            var root = new GameObject("M05 harbor nameplate " + language);
            M05HarborWalkView view = null;
            M05HarborWalkView market = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                view = new M05HarborWalkView(root.transform, () => { });
                Assert.That(view.Pager.SpeakerPages, Is.True);
                Assert.That(view.Heading.text, Does.Contain(place), "The stall opens on narration.");
                M04QiQueCupTests.TurnToSpeaker(view.Pager, minerA);
                Assert.That(view.Heading.text, Is.EqualTo(minerA));
                M04QiQueCupTests.TurnToSpeaker(view.Pager, minerB);
                Assert.That(view.Heading.text, Is.EqualTo(minerB));
                M04QiQueCupTests.TurnPastSpeech(view.Pager);
                Assert.That(view.Heading.text, Does.Contain(place), "Narration restores the place title.");

                market = new M05HarborWalkView(root.transform, () => { }, M05HarborBeat.MarketAccusation);
                Assert.That(market.Pager.CurrentSpeaker, Is.Null);
                M04QiQueCupTests.TurnToSpeaker(market.Pager, accuser);
                Assert.That(market.Heading.text, Is.EqualTo(accuser));
            }
            finally
            {
                view?.Dispose();
                market?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedHarborWalkAdvanceControlStaysVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M05 harbor walk choice persistence");
            M05HarborWalkView view = null;
            string prevLang = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M05HarborWalkView(root.transform, () => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);

                // Advancing to FisherRumor resets paging to page 0 and preserves after FinishAll.
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedAdvanceControlViaContinuePersistsAcrossPortraitSwitch()
        {
            var root = new GameObject("M05 harbor walk continue portrait persistence");
            M05HarborWalkView view = null;
            string prevLang = RpgUiLocalization.Language;
            float prevTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                view = new M05HarborWalkView(root.transform, () => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.AdvanceButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked advance control must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);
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
