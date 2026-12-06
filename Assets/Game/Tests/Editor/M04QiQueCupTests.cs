using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04QiQueCupTests
    {
        [Test]
        public void UnknownDebtCannotBeInventedByAReply()
        {
            var cup = new M04QiQueCupEncounter(true, false);
            cup.Begin();
            cup.ExamineGift();
            Assert.That(M04QiQueCupCopy.Choices(cup, true), Has.Length.EqualTo(2));
            Assert.That(cup.CanChoose(M04QiQueCupReply.PromiseToSettleDebt), Is.False);
            Assert.Throws<InvalidOperationException>(() =>
                cup.Choose(M04QiQueCupReply.PromiseToSettleDebt));
            Assert.That(cup.CupTaken, Is.False);
            cup.Choose(M04QiQueCupReply.AskForReplacement);
            Assert.That(cup.CupTaken, Is.True);
            Assert.That(M04QiQueCupCopy.Narration(cup, true), Does.Contain("沈砾"));
            cup.Finish();
            Assert.That(cup.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
        }

        [Test]
        public void DebtReplyIsAvailableOnlyWhenPreviouslyKnown()
        {
            var cup = new M04QiQueCupEncounter(true, true);
            cup.Begin();
            cup.ExamineGift();
            Assert.That(M04QiQueCupCopy.Choices(cup, false), Has.Length.EqualTo(3));
            cup.Choose(M04QiQueCupReply.PromiseToSettleDebt);
            Assert.That(M04QiQueCupCopy.Narration(cup, true), Does.Contain("船贷"));
            Assert.That(M04QiQueCupCopy.Narration(cup, false), Does.Contain("ship loan"));
            Assert.That(cup.CupTaken, Is.True);
        }

        [Test]
        public void MissingQiQueNeverAwardsTheCup()
        {
            var cup = new M04QiQueCupEncounter(false, true);
            Assert.Throws<InvalidOperationException>(() => M04QiQueCupFacts.TryRecord(cup));
            cup.Begin();
            Assert.That(cup.Stage, Is.EqualTo(M04QiQueCupStage.WithoutCup));
            Assert.That(M04QiQueCupCopy.Narration(cup, false),
                Does.Contain("signal lamp"));
            Assert.Throws<InvalidOperationException>(() => cup.ExamineGift());
            Assert.Throws<InvalidOperationException>(() =>
                cup.Choose(M04QiQueCupReply.TeaseUglyCup));
            cup.Finish();
            Assert.That(cup.CupTaken, Is.False);
            Assert.Throws<InvalidOperationException>(() => cup.Finish());
        }

        [Test]
        public void GiftIconTracksCupCrateAndSignalLampFallbackWithPointFiltering()
        {
            var root = new GameObject("M04 cup gift icon");
            M04QiQueCupView presentView = null;
            M04QiQueCupView absentView = null;
            try
            {
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);

                presentView = new M04QiQueCupView(root.transform, true, false, _ => { });
                AssertGiftIcon(presentView.GiftIcon, manifest.M07CargoCoverCrateClosed);

                presentView.AdvanceButton.onClick.Invoke();
                AssertGiftIcon(presentView.GiftIcon, manifest.M07CargoCoverCrateOpen);

                presentView.GetChoiceButton(0).onClick.Invoke();
                AssertGiftIcon(presentView.GiftIcon, manifest.M07CargoCoverCrateOpen);

                absentView = new M04QiQueCupView(root.transform, false, true, _ => { });
                AssertGiftIcon(absentView.GiftIcon, manifest.FogSignalLanternOff);
            }
            finally
            {
                presentView?.Dispose();
                absentView?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertGiftIcon(Image icon, Sprite expected)
        {
            Assert.That(icon, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(icon.sprite, Is.EqualTo(expected));
            Assert.That(icon.preserveAspect, Is.True);
            Assert.That(icon.raycastTarget, Is.False);
            Assert.That(icon.enabled, Is.True);
            Assert.That(icon.gameObject.activeSelf, Is.True);
            Assert.That(icon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(icon.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
        }

        [Test]
        public void UguiDoesNotAwardCupUntilPlayerChoosesAndFinishes()
        {
            var root = new GameObject("M04 cup regression");
            M04QiQueCupView view = null;
            string previousLanguage = SoundwellUiLocalization.Language;
            try
            {
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                int called = 0;
                M04QiQueCupEncounter result = null;
                view = new M04QiQueCupView(root.transform, true, false,
                    c => { called++; result = c; });
                Assert.That(view.Encounter.CupTaken, Is.False);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.ChoosingReply));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
                Assert.That(view.GetChoiceButton(2).gameObject.activeSelf, Is.False);
                view.GetChoiceButton(2).onClick.Invoke();
                Assert.That(view.Encounter.CupTaken, Is.False);
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.Encounter.CupTaken, Is.True);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(called, Is.EqualTo(1));
                Assert.That(result.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(called, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                SoundwellUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void FailedGiftSaveRestoresReplyAndAllowsExactlyOneSuccessfulRetry()
        {
            var root = new GameObject("M04 gift save retry");
            M04QiQueCupView view = null;
            try
            {
                int attempts = 0;
                int persisted = 0;
                bool interrupt = true;
                view = new M04QiQueCupView(root.transform, true, true, cup =>
                {
                    attempts++;
                    Assert.That(cup.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                    Assert.That(cup.CupTaken, Is.True);
                    Assert.That(cup.Reply, Is.EqualTo(M04QiQueCupReply.PromiseToSettleDebt));
                    // Even a manually invoked hidden button cannot resubmit
                    // the callback while Makinom is writing the chosen gift.
                    view.AdvanceButton.onClick.Invoke();
                    if (interrupt)
                        throw new InvalidOperationException("Interrupted cup save");
                    persisted++;
                });
                view.AdvanceButton.onClick.Invoke();
                view.GetChoiceButton(2).onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Responding));
                Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(persisted, Is.Zero);
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Responding));
                Assert.That(view.Encounter.CupTaken, Is.True);
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);

                interrupt = false;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(persisted, Is.EqualTo(1));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(persisted, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FailedNoGiftSaveRemainsExplicitlyWithoutTheCup()
        {
            var root = new GameObject("M04 no-cup retry");
            M04QiQueCupView view = null;
            try
            {
                int attempts = 0;
                view = new M04QiQueCupView(root.transform, false, true, cup =>
                {
                    attempts++;
                    Assert.That(cup.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                    Assert.That(cup.CupTaken, Is.False);
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted no-gift record");
                });
                Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.WithoutCup));
                Assert.That(view.Encounter.CupTaken, Is.False);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                Assert.That(view.Encounter.CupTaken, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DecliningOfferedCupUsesOrdinaryLampAndRetriesWithoutGrantingGift()
        {
            foreach (bool debtKnown in new[] { false, true })
            {
                var root = new GameObject("M04 declined gift");
                M04QiQueCupView view = null;
                try
                {
                    int attempts = 0;
                    view = new M04QiQueCupView(root.transform, true, debtKnown, cup =>
                    {
                        attempts++;
                        Assert.That(cup.CupRefused, Is.True);
                        Assert.That(cup.CupTaken, Is.False);
                        Assert.That(cup.Reply.HasValue, Is.False);
                        view.AdvanceButton.onClick.Invoke();
                        if (attempts == 1)
                            throw new InvalidOperationException("Interrupted refusal write");
                    });
                    Assert.That(view.GetChoiceButton(3).gameObject.activeSelf, Is.False);
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.GetChoiceButton(3).gameObject.activeSelf, Is.True);
                    Assert.That(view.GetChoiceButton(2).gameObject.activeSelf, Is.EqualTo(debtKnown));
                    view.GetChoiceButton(3).onClick.Invoke();
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.WithoutCup));
                    Assert.That(M04QiQueCupCopy.Narration(view.Encounter, true), Does.Contain("谢过祁雀"));
                    Assert.That(M04QiQueCupCopy.Narration(view.Encounter, false), Does.Contain("ordinary signal lamp"));
                    AssertGiftIcon(view.GiftIcon, RpgPixelArtManifest.LoadDefault().FogSignalLanternOff);
                    Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.WithoutCup));
                    view.AdvanceButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(attempts, Is.EqualTo(2));
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Complete));
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NoGiftViewIsAPlayableNoCupOutcome()
        {
            var root = new GameObject("M04 no gift");
            M04QiQueCupView view = null;
            try
            {
                int called = 0;
                view = new M04QiQueCupView(root.transform, false, true, c =>
                {
                    called++;
                    Assert.That(c.CupTaken, Is.False);
                });
                view.AdvanceButton.onClick.Invoke();
                Assert.That(called, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishCupNameplateTurnsToQiQueAndBackToThePlace() =>
            AssertCupNameplate(SoundwellUiLocalization.English, "Qi Que", "QI QUE'S CUP", "seal carved", "en");

        [Test]
        public void ChineseCupNameplateTurnsToQiQueAndBackToThePlace() =>
            AssertCupNameplate(SoundwellUiLocalization.Chinese, "祁雀", "祁雀的丑杯子", "刻个印章", "zh");

        private static void AssertCupNameplate(string language, string speaker, string place,
            string reply, string suffix)
        {
            var root = new GameObject("M04 cup nameplate " + suffix);
            M04QiQueCupView view = null;
            string previousLanguage = SoundwellUiLocalization.Language;
            try
            {
                SoundwellUiLocalization.SetLanguage(language);
                view = new M04QiQueCupView(root.transform, true, false, _ => { });
                SoundwellDialoguePager pager = view.Pager;
                Color speakerColor = SoundwellDialoguePager.SpeakerColor(speaker).Value;
                Assert.That(pager.SpeakerPages, Is.True);
                Assert.That(pager.CurrentSpeaker, Is.Null, "The cup scene opens on narration.");
                Assert.That(view.Heading.text, Does.Contain(place));

                // The offer: Qi Que's line has its own page, under her name.
                TurnToSpeaker(pager, speaker);
                pager.RevealPage();
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                Assert.That(view.Heading.color, Is.EqualTo(speakerColor));
                Assert.That(pager.PageText.text, Does.Not.StartWith(speaker),
                    "The nameplate says who speaks; the page shows only the line.");
                SoundwellSmokeHost.CaptureStoryCanvas(view.Dialogue.GetComponentInParent<Canvas>(),
                    "m04-qi-que-cup-nameplate-" + suffix);

                // The reply: "You say" is narration under the title, Qi Que
                // answers under her name, and packing the cup away is
                // narration again, so the place title comes back.
                pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                pager.FinishAll();
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04QiQueCupStage.Responding));
                Assert.That(pager.CurrentSpeaker, Is.Null);
                Assert.That(view.Heading.text, Does.Contain(place));
                TurnToSpeaker(pager, speaker);
                pager.RevealPage();
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                Assert.That(pager.PageText.text, Does.Contain(reply));
                TurnPastSpeech(pager);
                Assert.That(pager.CurrentSpeaker, Is.Null);
                Assert.That(view.Heading.text, Does.Contain(place), "Narration restores the place title.");
                Assert.That(view.Heading.color, Is.Not.EqualTo(speakerColor));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                SoundwellUiLocalization.SetLanguage(previousLanguage);
            }
        }

        // Read on (as ▼ would) until this speaker's page is on screen.
        internal static void TurnToSpeaker(SoundwellDialoguePager pager, string speaker)
        {
            for (int i = 0; i < pager.PageCount * 2 + 2 && pager.CurrentSpeaker != speaker; i++)
                pager.Continue();
            Assert.That(pager.CurrentSpeaker, Is.EqualTo(speaker), "No page has " + speaker + " speaking.");
        }

        // Read on from a spoken page to the next narration page.
        internal static void TurnPastSpeech(SoundwellDialoguePager pager)
        {
            int spoken = pager.PageIndex;
            for (int i = 0; i < pager.PageCount * 2 + 2 &&
                (pager.PageIndex == spoken || pager.CurrentSpeaker != null); i++)
                pager.Continue();
            Assert.That(pager.PageIndex, Is.GreaterThan(spoken), "Narration follows the spoken line.");
        }

        [Test]
        public void DestroyedViewCannotReceiveStaleLocaleChangesOrFailOnDispose()
        {
            var root = new GameObject("M04 cup destroyed");
            M04QiQueCupView view = null;
            string previousLanguage = SoundwellUiLocalization.Language;
            try
            {
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                view = new M04QiQueCupView(root.transform, true, false, _ => { });

                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                Assert.DoesNotThrow(() =>
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.DoesNotThrow(() =>
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English));
            }
            finally
            {
                view?.Dispose();
                SoundwellUiLocalization.SetLanguage(previousLanguage);
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
