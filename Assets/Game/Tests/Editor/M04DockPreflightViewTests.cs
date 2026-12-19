using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04DockPreflightViewTests
    {
        [Test]
        public void CupHandoffShowsDawnRouteAndRealResourceChecksWithoutClaimingDeparture()
        {
            var root = new GameObject("M04 dock preflight");
            M04DockPreflightView view = null;
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int completions = 0;
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.QiQueMerchant, () => completions++);

                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.DawnSupply));
                Assert.That(view.Dialogue.text, Does.Contain("delivers supplies"));
                Assert.That(view.Dialogue.text, Does.Contain("not"));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                Assert.That(view.Dialogue.text, Does.Contain("Qi Que"));
                Assert.That(view.Dialogue.text, Does.Contain("does not put me aboard"));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyPhysicalReadiness));
                Assert.That(view.Dialogue.text, Does.Contain("Reserve at least one berth"));
                Assert.That(view.Dialogue.text, Does.Contain("not a cast-off"));
                var label = view.AdvanceButton.GetComponentInChildren<UnityEngine.UI.Text>();
                Assert.That(label.text, Is.EqualTo("Finish reviewing the checklist"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(label.text, Is.EqualTo("读完清单"));
                Assert.That(completions, Is.Zero);
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.Finished));
                Assert.That(completions, Is.EqualTo(1));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DawnNameplateNamesCourierAndContactThenRestoresTheCheckInEnglish() =>
            DawnNameplateNamesCourierAndContactThenRestoresTheCheck("en", "Courier", "Lu Jun's contact", "LINCHAO · TWO OFFERS AT DAWN");
        [Test]
        public void DawnNameplateNamesCourierAndContactThenRestoresTheCheckInChinese() =>
            DawnNameplateNamesCourierAndContactThenRestoresTheCheck("zh", "随从", "陆钧的联络人", "临潮港 · 黎明的两份善意");

        private void DawnNameplateNamesCourierAndContactThenRestoresTheCheck(string language,
            string courier, string contact, string title)
        {
            var root = new GameObject("M04 dock preflight nameplate " + language);
            M04DockPreflightView view = null;
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.QiQueMerchant, () => { });
                Assert.That(view.Pager.SpeakerPages, Is.True);
                Assert.That(view.Heading.text, Is.EqualTo(title), "The dawn opens on narration.");

                M04QiQueCupTests.TurnToSpeaker(view.Pager, courier);
                Assert.That(view.Heading.text, Is.EqualTo(courier));
                M04QiQueCupTests.TurnPastSpeech(view.Pager);
                Assert.That(view.Heading.text, Is.EqualTo(title), "Narration restores the check's title.");
                M04QiQueCupTests.TurnToSpeaker(view.Pager, contact);
                Assert.That(view.Heading.text, Is.EqualTo(contact));

                view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                Assert.That(view.Pager.CurrentSpeaker, Is.Null);
                M04QiQueCupTests.TurnToSpeaker(view.Pager, language == "zh" ? "祁雀" : "Qi Que");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StageIconTracksEachPreflightBeatWithPointFilteredPixelArtAndHidesOnFinish()
        {
            var root = new GameObject("M04 preflight stage icon");
            M04DockPreflightView view = null;
            try
            {
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);

                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.QiQueMerchant, () => { });
                AssertStageIcon(view.StageIcon, manifest.M07CargoCoverCrateClosed);

                view.AdvanceButton.onClick.Invoke();
                AssertStageIcon(view.StageIcon, manifest.M03TidalChartOpen);

                view.AdvanceButton.onClick.Invoke();
                AssertStageIcon(view.StageIcon, manifest.M02BridgeKeeperOpenLedger);

                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.Finished));
                Assert.That(view.StageIcon.sprite, Is.Null);
                Assert.That(view.StageIcon.enabled, Is.False);
                Assert.That(view.StageIcon.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertStageIcon(Image icon, Sprite expected)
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
        public void EveryCommittedRouteHasItsOwnPhysicalVerificationRequirements()
        {
            foreach (M03VoyageChoice route in Enum.GetValues(typeof(M03VoyageChoice)))
            {
                string copy = M04DockPreflightCopy.Describe(
                    M04DockPreflightStage.VerifyVoyageRoute, route, false);
                Assert.That(copy.Length, Is.GreaterThan(80), route.ToString());
                Assert.That(copy, Does.Contain("ship").Or.Contain("hull"),
                    route.ToString());
            }
            string official = M04DockPreflightCopy.Describe(
                M04DockPreflightStage.VerifyVoyageRoute,
                M03VoyageChoice.HanQiaoOfficial, false);
            Assert.That(official, Does.Contain("effective registration"));
            string escort = M04DockPreflightCopy.Describe(
                M04DockPreflightStage.VerifyVoyageRoute,
                M03VoyageChoice.LuJunEscort, false);
            Assert.That(escort, Does.Contain("accepted flag"));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                M04DockPreflightCopy.Describe(
                    M04DockPreflightStage.VerifyVoyageRoute,
                    (M03VoyageChoice)99, false));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                M04DockPreflightCopy.Title((M04DockPreflightStage)99, false));
        }

        [Test]
        public void LocaleAndAspectReflowKeepPreviouslyChosenRouteAndStage()
        {
            var root = new GameObject("M04 dock locale test");
            M04DockPreflightView view = null;
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.MixedWithOfficial, () => { });
                view.AdvanceButton.onClick.Invoke();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                Assert.That(view.Route, Is.EqualTo(M03VoyageChoice.MixedWithOfficial));
                Assert.That(view.Dialogue.text, Does.Contain("混合航路"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.anchorMax.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(245f),
                    "Only a small bottom panel should cover the dock map.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FailedHostTransitionCanRetryWithoutReplayingTheEntireFarewell()
        {
            var root = new GameObject("M04 preflight retry");
            M04DockPreflightView view = null;
            try
            {
                int attempts = 0;
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.HanQiaoOfficial, () =>
                    {
                        attempts++;
                        // A reentrant direct invocation must not consume a
                        // second transition or a second scene completion.
                        view.AdvanceButton.onClick.Invoke();
                        if (attempts == 1)
                            throw new InvalidOperationException("Temporary host error");
                    });
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() =>
                    view.AdvanceButton.onClick.Invoke());
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyPhysicalReadiness));
                Assert.That(view.AdvanceButton.interactable, Is.True);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.Finished));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidConstructorAndDisposalCannotConsumeCallbacks()
        {
            var root = new GameObject("M04 teardown test");
            M04DockPreflightView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new M04DockPreflightView(null, M03VoyageChoice.QiQueMerchant, () => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M04DockPreflightView(root.transform,
                        M03VoyageChoice.QiQueMerchant, null));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    new M04DockPreflightView(root.transform,
                        (M03VoyageChoice)(-1), () => { }));
                int complete = 0;
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.LuJunEscort, () => complete++);
                var button = view.AdvanceButton;
                view.Dispose();
                button.onClick.Invoke();
                Assert.That(complete, Is.Zero);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0.7f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DockPreflightUsesDarkDialogueBackingInsteadOfPaperCard()
        {
            var root = new GameObject("M04 dock preflight dark dialogue panel");
            M04DockPreflightView view = null;
            try
            {
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.QiQueMerchant, () => { });

                var backing = view.Panel.Find("M04 preflight dark backing");
                Assert.That(backing, Is.Not.Null);
                var image = backing.GetComponent<Image>();
                Assert.That(image, Is.Not.Null);
                Assert.That(image.color.r, Is.LessThan(0.1f));
                Assert.That(image.color.g, Is.LessThan(0.12f));
                Assert.That(image.color.b, Is.LessThan(0.14f));
                Assert.That(image.color.a, Is.GreaterThan(0.9f));
                Assert.That(view.Heading.color.r, Is.GreaterThan(image.color.r));
                Assert.That(view.Heading.color.g, Is.GreaterThan(image.color.g));
                Assert.That(view.Dialogue.color.r, Is.GreaterThan(image.color.r));
                Assert.That(view.Dialogue.color.g, Is.GreaterThan(image.color.g));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(245f),
                    "The dark dialogue panel must remain a compact overlay, not an opaque full-screen card.");
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedAdvanceButtonStaysVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M04 dock preflight finished persistence");
            M04DockPreflightView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M04DockPreflightView(root.transform,
                    M03VoyageChoice.QiQueMerchant, () => { });
                view.LayoutForViewportAspect(16f / 9f);

                // Stage 1: DawnSupply
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.DawnSupply));
                view.Pager.FinishAll();
                AssertFinishedAdvanceVisible(view);
                ExerciseLanguageAndAspectChanges(view);

                // Stage 2: VerifyVoyageRoute
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                view.Pager.FinishAll();
                AssertFinishedAdvanceVisible(view);
                ExerciseLanguageAndAspectChanges(view);

                // Stage 3: VerifyPhysicalReadiness
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyPhysicalReadiness));
                view.Pager.FinishAll();
                AssertFinishedAdvanceVisible(view);
                ExerciseLanguageAndAspectChanges(view);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ExerciseLanguageAndAspectChanges(M04DockPreflightView view)
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            AssertFinishedAdvanceVisible(view);

            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedAdvanceVisible(view);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            AssertFinishedAdvanceVisible(view);

            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedAdvanceVisible(view);
        }

        private static void AssertFinishedAdvanceVisible(M04DockPreflightView view)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.AdvanceButton.interactable, Is.True);
            CanvasGroup group = view.AdvanceButton.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
