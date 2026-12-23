using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M08FirstWorldNoticeTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int v) ? v : 0;
        }

        internal static void SeedVerifiedM08Winch(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);
            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
        }

        [Test]
        public void OldWorldNoticeCannotUnlockRosterCasesAfterIdenticalReplay()
        {
            var root = new GameObject("M08 notice replay identity");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M08FirstWorldNoticeHost oldHost = null;
            M08FirstWorldNoticeHost newHost = null;
            try
            {
                int oldArrival = read(M05LandingFacts.ArrivalSequenceKey);
                oldHost = new M08FirstWorldNoticeHost(root.transform, () => true, read, write);
                Assert.That(oldHost.TryOpen(), Is.True);
                var oldView = oldHost.ActiveView;

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                oldView.AcknowledgeButton.onClick.Invoke();
                Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero);

                SeedVerifiedM08Winch(values);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(oldArrival));
                oldView.AcknowledgeButton.onClick.Invoke();
                Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero);
                Assert.That(oldHost.IsCaseAvailable(1), Is.False);
                Assert.That(oldHost.ActiveView, Is.SameAs(oldView));

                oldHost.Dispose();
                oldHost = null;
                newHost = new M08FirstWorldNoticeHost(root.transform, () => true, read, write);
                Assert.That(newHost.TryOpen(), Is.True);
                newHost.ActiveView.AcknowledgeButton.onClick.Invoke();
                Assert.That(newHost.NoticeRead, Is.True);
                Assert.That(newHost.IsCaseAvailable(1), Is.True);
                Assert.That(newHost.ActiveView, Is.Null);
            }
            finally
            {
                oldHost?.Dispose();
                newHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FirstNoticeCannotAppearBeforePaidWinchAndObservedRealDawn()
        {
            var root = new GameObject("M08 first notice prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool dawn = true;
            M08FirstWorldNoticeHost host = null;
            try
            {
                host = new M08FirstWorldNoticeHost(
                    root.transform, () => dawn, read, write);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.False);
                Assert.That(values, Is.Empty);
                SeedVerifiedM08Winch(values);
                dawn = false;
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(false, read, write), Is.False);
                dawn = true;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.NoticeRead, Is.False);
                for (int i = 1; i <= 5; i++)
                    Assert.That(host.IsCaseAvailable(i), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadingRealDawnNoticeOpensFiveCasesWithoutInventingOutcomes()
        {
            var root = new GameObject("M08 first notice cases");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string language = RpgUiLocalization.Language;
            M08FirstWorldNoticeHost host = null;
            M08FirstWorldNoticeHost duplicate = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M08FirstWorldNoticeHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Notice.text, Does.Contain("回澜关加收通行税"));
                Assert.That(view.CaseList.text, Does.Contain("陈砚"));
                Assert.That(view.CaseList.text, Does.Contain("郝烈"));
                Assert.That(view.CaseList.text, Does.Contain("后面什么也没有"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.AcknowledgeButton.interactable, Is.True);
                view.AcknowledgeButton.onClick.Invoke();

                Assert.That(host.NoticeRead, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(values[M08FirstWorldNoticeFacts.ConfirmedKey], Is.EqualTo(1));
                for (int i = 1; i <= 5; i++)
                    Assert.That(host.IsCaseAvailable(i), Is.True,
                        "Availability is not a case resolution.");
                Assert.That(host.IsCaseAvailable(0), Is.False);
                Assert.That(host.IsCaseAvailable(6), Is.False);
                Assert.That(M08FirstWorldNoticeFacts.TryCaseAvailable(
                    6, read, out bool invalid), Is.False);
                Assert.That(invalid, Is.False);

                Assert.That(values.ContainsKey(RC04DingYueReefFacts.ConfirmedKey), Is.False);
                Assert.That(values.ContainsKey(M09BerthTableFacts.ConfirmedKey), Is.False);
                duplicate = new M08FirstWorldNoticeHost(
                    root.transform, () => true, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RealTimeDaybreakWithdrawalAndInterruptedSaveBothRetry()
        {
            var root = new GameObject("M08 first notice interrupted");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            bool dawn = true;
            int attempts = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M08FirstWorldNoticeFacts.ConfirmedKey && attempts++ == 0)
                    throw new InvalidOperationException("Interrupted notice save");
                values[k] = v;
            };
            M08FirstWorldNoticeHost host = null;
            try
            {
                host = new M08FirstWorldNoticeHost(
                    root.transform, () => dawn, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                dawn = false;
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(host.NoticeRead, Is.False);
                Assert.That(attempts, Is.Zero);
                dawn = true;
                Assert.Throws<InvalidOperationException>(() =>
                    view.AcknowledgeButton.onClick.Invoke());
                Assert.That(view.AcknowledgeButton.interactable, Is.True);
                Assert.That(host.NoticeRead, Is.False);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(host.NoticeRead, Is.True);
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CommittedThenThrewIsAcknowledgedWithoutDuplicateNotices()
        {
            var root = new GameObject("M08 first notice lost ack");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            int writes = 0;
            Action<string, int> lostAck = (k, v) =>
            {
                values[k] = v;
                if (k == M08FirstWorldNoticeFacts.ConfirmedKey && ++writes == 1)
                    throw new InvalidOperationException("Acknowledgement lost");
            };
            M08FirstWorldNoticeHost host = null;
            try
            {
                host = new M08FirstWorldNoticeHost(
                    root.transform, () => true, read, lostAck);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.Throws<InvalidOperationException>(() =>
                    view.AcknowledgeButton.onClick.Invoke());
                Assert.That(host.NoticeRead, Is.True);
                view.AcknowledgeButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidOrPreviousVoyageFactNeverOpensRosterCases()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            values[M08FirstWorldNoticeFacts.ConfirmedKey] = 2;
            Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool readBack), Is.True);
            Assert.That(readBack, Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryCaseAvailable(
                1, read, out bool available), Is.True);
            Assert.That(available, Is.False);

            values[M08FirstWorldNoticeFacts.ConfirmedKey] = 1;
            Assert.That(M07ExtractionFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out readBack), Is.True);
            Assert.That(readBack, Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryCaseAvailable(
                1, read, out available), Is.True);
            Assert.That(available, Is.False);

            Assert.That(M08FirstWorldNoticeFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(values[M08FirstWorldNoticeFacts.ConfirmedKey], Is.Zero);
            Assert.That(M08FirstWorldNoticeFacts.TryResetForNewVoyage(null), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryRead(null, out readBack), Is.False);
        }

        [Test]
        public void LandscapeEveningPageFitsShenLiDivisionLineAtFullFontSize()
        {
            var root = new GameObject("M08 landscape notice height");
            string language = RpgUiLocalization.Language;
            M08FirstWorldNoticeView view = null;
            try
            {
                view = new M08FirstWorldNoticeView(root.transform, () => true,
                    shenContinuesTogether: true);
                view.LayoutForViewportAspect(16f / 9f);
                foreach (string lang in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    AssertNoticeLayout(view, 16f / 9f);
                    Rect rect = view.Evening.rectTransform.rect;
                    TextGenerationSettings settings = view.Evening.GetGenerationSettings(rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = 16;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    settings.scaleFactor = 1f;
                    var generator = new TextGenerator();
                    float preferredHeight = generator.GetPreferredHeight(view.Evening.text, settings);
                    Assert.That(preferredHeight, Is.LessThanOrEqualTo(rect.height),
                        "The landscape evening page should hold the next boat's plan and Shen Li's division line at 16pt (" + lang + ").");
                }
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNoticeLayout(M08FirstWorldNoticeView view, float aspect)
        {
            Canvas.ForceUpdateCanvases();
            bool portrait = aspect <= 0.60f;
            var heading = new Vector3[4];
            var notice = new Vector3[4];
            var roster = new Vector3[4];
            var button = new Vector3[4];
            var panel = new Vector3[4];
            view.Heading.rectTransform.GetWorldCorners(heading);
            view.Notice.rectTransform.GetWorldCorners(notice);
            view.CaseList.rectTransform.GetWorldCorners(roster);
            ((RectTransform)view.AcknowledgeButton.transform).GetWorldCorners(button);
            view.Panel.GetWorldCorners(panel);
            Assert.That(view.Notice.rectTransform.rect.height,
                Is.EqualTo(portrait ? 276f : 92f).Within(0.5f));
            Assert.That(view.CaseList.rectTransform.rect.height,
                Is.EqualTo(portrait ? 544f : 105f).Within(0.5f));
            Assert.That(heading[0].y, Is.GreaterThan(notice[1].y));
            Assert.That(notice[0].y, Is.GreaterThan(roster[1].y),
                "The dawn notice must not overlap the five-case roster.");
            Assert.That(roster[0].y, Is.GreaterThan(button[1].y),
                "The roster must clear the acknowledgment button.");
            Assert.That(button[0].y, Is.GreaterThan(panel[0].y));
            Assert.That(heading[1].y, Is.LessThan(panel[1].y));
        }

        [Test]
        public void EnglishNoticeCanSwitchToChineseAndDisposeWithoutAwardingAnything()
        {
            var root = new GameObject("M08 first notice localization");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string language = RpgUiLocalization.Language;
            M08FirstWorldNoticeHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M08FirstWorldNoticeHost(
                    root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Notice.text, Does.Contain("Huilan Pass"));
                Assert.That(view.CaseList.text, Does.Contain("Ding Yue"));
                // Turn from the evening before to the dawn notice itself.
                view.ReadOnButton.onClick.Invoke();
                Assert.That(view.EveningPending, Is.False);
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                    AssertNoticeLayout(view, aspect);
                }
                view.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                    "m08-dawn-notice-roster-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Notice.text, Does.Contain("祁雀"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                {
                    view.LayoutForViewportAspect(aspect);
                    AssertNoticeLayout(view, aspect);
                }
                view.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                    "m08-dawn-notice-roster-zh");
                var button = view.AcknowledgeButton;
                host.Dispose();
                button.onClick.Invoke();
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool seen), Is.True);
                Assert.That(seen, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
