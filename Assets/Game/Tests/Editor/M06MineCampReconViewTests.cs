using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampReconViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(Dictionary<string, int> values)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
        }

        [Test]
        public void RecordingReconLeadPersistsOnceAndHidesConfirmButton()
        {
            var root = new GameObject("M06 recon view confirm");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampReconSession.TryLoad(read, out var session), Is.True);
                int callbacks = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.MineTunnelAndPump, lead =>
                {
                    callbacks++;
                    Assert.That(session.TryInspectLead(lead, read, write), Is.True);
                });

                Assert.That(view.Heading.text, Does.Contain("矿道与主排水泵"));
                Assert.That(view.Summary.text, Does.Contain("五百人"));
                Assert.That(session.IsLeadObserved(M06MineCampLead.MineTunnelAndPump), Is.False);

                view.ConfirmButton.onClick.Invoke();
                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(view.ConfirmButton.gameObject.activeSelf, Is.False);
                Assert.That(session.IsLeadObserved(M06MineCampLead.MineTunnelAndPump), Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BottomPanelStaysInSafeRegionAndSupportsLocaleAndAspectSwitches()
        {
            var root = new GameObject("M06 recon view layout");
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.anchorMax.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(220f));
                Assert.That(view.Panel.sizeDelta.x, Is.LessThan(RpgUiTheme.ReferenceWidth));
                Assert.That(view.Heading.text, Does.Contain("RED SALT MINE CAMP"));
                Assert.That(view.Summary.text, Does.Contain("20 minutes"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("赤盐矿营侦察"));
                Assert.That(view.Summary.text, Does.Contain("二十分钟"));

                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.ConfirmButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedHostSaveRetainsConfirmButtonForExactlyOneRetry()
        {
            var root = new GameObject("M06 recon view retry");
            M06MineCampReconView view = null;
            try
            {
                int attempts = 0;
                int successes = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.EscortSchedule, _ =>
                {
                    attempts++;
                    view.ConfirmButton.onClick.Invoke();
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom recon write");
                    successes++;
                });

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmButton.onClick.Invoke());
                Assert.That(view.ConfirmButton.interactable, Is.True);
                Assert.That(attempts, Is.EqualTo(1));

                view.ConfirmButton.onClick.Invoke();
                view.ConfirmButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(successes, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidLeadOrNullArgumentsAreRejectedAndDisposalBlocksLateCallbacks()
        {
            var root = new GameObject("M06 recon view guards");
            M06MineCampReconView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new M06MineCampReconView(null, M06MineCampLead.SupplyLedger, _ => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, null));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    new M06MineCampReconView(root.transform, (M06MineCampLead)99, _ => { }));

                int calls = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, _ => calls++);
                var button = view.ConfirmButton;
                view.Dispose();
                button.onClick.Invoke();
                Assert.That(calls, Is.Zero);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(1f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitleInEnglish() =>
            ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle("en", "Old man", "Skinny boy", "Old guard", "RED SALT MINE CAMP");
        [Test]
        public void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitleInChinese() =>
            ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle("zh", "煎鱼的老头", "一个瘦小的少年", "押运处的老兵", "赤盐矿营侦察");

        private void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle(string language,
            string fishFryer, string boy, string guard, string camp)
        {
            var root = new GameObject("M06 recon nameplate " + language);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView patrol = null;
            M06MineCampReconView ledger = null;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                patrol = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(patrol.Pager.SpeakerPages, Is.True);
                Assert.That(patrol.Heading.text, Does.Contain(camp), "A lead opens on what you see.");
                M04QiQueCupTests.TurnToSpeaker(patrol.Pager, fishFryer);
                Assert.That(patrol.Heading.text, Is.EqualTo(fishFryer));

                ledger = new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, _ => { });
                Assert.That(ledger.Heading.text, Does.Contain(camp));
                M04QiQueCupTests.TurnToSpeaker(ledger.Pager, boy);
                Assert.That(ledger.Heading.text, Is.EqualTo(boy));
                M04QiQueCupTests.TurnToSpeaker(ledger.Pager, guard);
                Assert.That(ledger.Heading.text, Is.EqualTo(guard));
            }
            finally
            {
                patrol?.Dispose();
                ledger?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReconConfirmButtonStaysVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M06 recon choice persistence");
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReconConfirmViaContinuePersistsAcrossPortraitSwitch()
        {
            var root = new GameObject("M06 recon continue portrait persistence");
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.ConfirmButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked confirm button must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                RpgUiLocalization.SetLanguage(previousLanguage);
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
