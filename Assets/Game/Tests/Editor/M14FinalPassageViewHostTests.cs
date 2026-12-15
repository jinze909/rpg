using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M14FinalPassageViewHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static string ChoiceLabel(Button button)
        {
            return button.GetComponentInChildren<Text>(true).text;
        }

        private static void SeedM13Departure(
            Dictionary<string, int> values,
            M13ApproachRoute route,
            bool safetyPrepComplete,
            bool qiWarning = false,
            bool highRiskConsent = false,
            bool threeBellSignal = false)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                route, safetyPrepComplete, qiWarning, highRiskConsent, threeBellSignal),
                read, write), Is.True);
        }

        // FinishAll jumps to the last page and cannot establish that the
        // branch-specific text actually rendered. Capture each revealed page.
        private static void CaptureRevealedPages(M14FinalPassageView view, string prefix)
        {
            var pager = view.Pager;
            pager.Sync();
            Assert.That(pager.PageIndex, Is.Zero, prefix);
            int pageCount = pager.PageCount;
            Assert.That(pageCount, Is.GreaterThan(0), prefix);
            for (int i = 0; i < pageCount; i++)
            {
                pager.RevealPage();
                Assert.That(pager.PageIndex, Is.EqualTo(i), prefix);
                if (pager.HasMorePages)
                {
                    Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True, prefix);
                    Canvas.ForceUpdateCanvases();
                    var bodyCorners = new Vector3[4];
                    var buttonCorners = new Vector3[4];
                    pager.PageText.rectTransform.GetWorldCorners(bodyCorners);
                    ((RectTransform)pager.NextButton.transform).GetWorldCorners(buttonCorners);
                    Assert.That(bodyCorners[0].y, Is.GreaterThan(buttonCorners[1].y),
                        prefix + ": page control must not cover the last line on page " + (i + 1));
                }
                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                    prefix + "-page-" + (i + 1));
                if (pager.HasMorePages)
                    pager.Continue();
            }
        }

        [Test]
        public void HostCannotOpenWithoutM13DeparturePresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("M14 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atStrait = false;
            M14FinalPassageHost host = null;
            try
            {
                host = new M14FinalPassageHost(
                    root.transform, () => atStrait, () => true, () => true,
                    () => true, () => true, () => false,
                    () => new M14CivilianCounts(12, 3, 1), read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
                Assert.That(host.TryOpen(), Is.False);

                atStrait = true;
                values[M14FinalPassageFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M14FinalPassageFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteAFlowVerifiesCredentialsCountsSingleLuDispositionAndSafeOnlyAyuan()
        {
            var root = new GameObject("M14 host route A");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool hasCredentials = false;
            bool hasGuarantee = true;
            M14FinalPassageHost host = null;
            M14FinalPassageHost duplicate = null;
            try
            {
                host = new M14FinalPassageHost(
                    root.transform, () => true, () => hasCredentials, () => hasGuarantee,
                    () => false, () => false, () => false,
                    () => new M14CivilianCounts(16, 4, 2), read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                string entryLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("must verify the supervision credentials", view.Pager.FullText);
                    StringAssert.DoesNotContain("his men fall back", view.Pager.FullText);
                    StringAssert.DoesNotContain("two tables brought out", view.Pager.FullText);
                    CaptureRevealedPages(view, "m14-route-a-before-verification-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("先核清监察凭证和港务担保", view.Pager.FullText);
                    StringAssert.DoesNotContain("军械班退到", view.Pager.FullText);
                    StringAssert.DoesNotContain("搬来两张桌子", view.Pager.FullText);
                    using (var freshZh = new M14FinalPassageView(root.transform, host.Session,
                        () => hasCredentials, () => hasGuarantee, () => false, () => false, () => false,
                        () => new M14CivilianCounts(16, 4, 2), _ => { }))
                        CaptureRevealedPages(freshZh, "m14-route-a-before-verification-zh");
                }
                finally { RpgUiLocalization.SetLanguage(entryLanguage); }

                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Body.text, Does.Contain("supervision credentials are not verified"));
                    hasCredentials = true;
                    hasGuarantee = false;
                    view.DetainLuJunButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.RouteExecution));
                    Assert.That(view.Body.text, Does.Contain("port guarantee is not verified"));
                    view.Pager.FinishAll();
                    foreach (float aspect in new[] { 0.4f, 16f / 9f, 21f / 9f })
                    {
                        view.LayoutForViewportAspect(aspect);
                        var button = (RectTransform)view.DetainLuJunButton.transform;
                        float bodyBottom = view.Body.rectTransform.anchoredPosition.y - view.Body.rectTransform.rect.height / 2f;
                        float buttonTop = button.anchoredPosition.y + button.rect.height / 2f;
                        float headingBottom = view.Heading.rectTransform.anchoredPosition.y - view.Heading.rectTransform.rect.height / 2f;
                        Assert.That(headingBottom, Is.GreaterThan(view.Body.rectTransform.anchoredPosition.y + view.Body.rectTransform.rect.height / 2f));
                        Assert.That(bodyBottom - buttonTop, Is.GreaterThanOrEqualTo(40f));
                        Assert.That(view.Pager.PageText.fontSize,
                            Is.EqualTo(aspect <= 0.60f ? 36 : 18));
                        bool narrow = aspect <= 0.60f;
                        Text choiceCaption = view.DetainLuJunButton.GetComponentInChildren<Text>();
                        Assert.That(choiceCaption.fontSize, Is.EqualTo(narrow ? 36 : 16));
                        Assert.That(choiceCaption.resizeTextMinSize, Is.EqualTo(narrow ? 36 : 14));
                        Assert.That(choiceCaption.resizeTextMaxSize, Is.EqualTo(narrow ? 36 : 16));
                        Assert.That(choiceCaption.resizeTextForBestFit, Is.EqualTo(!narrow));
                        Assert.That(view.Panel.anchoredPosition.y - view.Panel.rect.height / 2f, Is.EqualTo(10f));
                    }
                    view.LayoutForViewportAspect(16f / 9f);
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m14-missing-port-guarantee");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m14-missing-port-guarantee-zh");
                }
                finally { RpgUiLocalization.SetLanguage(language); }

                hasGuarantee = true;
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("his men fall back", view.Pager.FullText);
                    StringAssert.Contains("two tables brought out", view.Pager.FullText);
                    StringAssert.Contains("Supervisor: \"Come back at first light.", view.Pager.FullText);
                    StringAssert.DoesNotContain("Yi Lei", view.Pager.FullText);
                    StringAssert.Contains("The decision is to detain Lu Jun under law", view.Pager.FullText);
                    StringAssert.DoesNotContain("go up the tower", view.Pager.FullText);
                    StringAssert.DoesNotContain("pile of blue cloth", view.Pager.FullText);
                    StringAssert.DoesNotContain("strips of blue cloth", view.Pager.FullText);
                    CaptureRevealedPages(view, "m14-route-a-after-verification-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("军械班退到", view.Pager.FullText);
                    StringAssert.Contains("搬来两张桌子", view.Pager.FullText);
                    StringAssert.Contains("监察人：“天亮了再来。", view.Pager.FullText);
                    StringAssert.DoesNotContain("伊蕾", view.Pager.FullText);
                    StringAssert.Contains("对陆钧的处置是依法拘押", view.Pager.FullText);
                    StringAssert.DoesNotContain("上了钟楼", view.Pager.FullText);
                    StringAssert.DoesNotContain("那摞蓝布", view.Pager.FullText);
                    StringAssert.DoesNotContain("拆下来的蓝布", view.Pager.FullText);
                    using (var freshZh = new M14FinalPassageView(root.transform, host.Session,
                        () => hasCredentials, () => hasGuarantee, () => false, () => false, () => false,
                        () => new M14CivilianCounts(16, 4, 2), _ => { }))
                        CaptureRevealedPages(freshZh, "m14-route-a-after-verification-zh");
                }
                finally { RpgUiLocalization.SetLanguage(entryLanguage); }

                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                Assert.That(ChoiceLabel(view.SettleAyuanSafeButton),
                    Does.Not.Contain("badly hurt").And.Not.Contain("重伤"));
                Assert.That(view.SettleAyuanLostButton.gameObject.activeSelf, Is.False);

                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                Assert.That(saved.Value.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.Detained));
                Assert.That(saved.Value.TotalAccountedCivilians, Is.EqualTo(22));
                Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.Safe));

                duplicate = new M14FinalPassageHost(
                    root.transform, () => true, () => true, () => true,
                    () => false, () => false, () => false,
                    () => new M14CivilianCounts(16, 4, 2), read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteAReliefOfCommandDoesNotInventLuJunLocationOrAbandonedInsignia()
        {
            var root = new GameObject("M14 relief of command evidence");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M14FinalPassageHost(
                    root.transform, () => true, () => true, () => true,
                    () => false, () => false, () => false,
                    () => new M14CivilianCounts(16, 4, 2), Reader(values), (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.Pager.FinishAll();
                    view.RelieveLuJunButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    Assert.That(host.Session.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.RelievedOfCommand));
                    StringAssert.Contains("The decision is to relieve Lu Jun of command", view.Pager.FullText);
                    StringAssert.DoesNotContain("comes down from the tower", view.Pager.FullText);
                    StringAssert.DoesNotContain("seal of command on the table", view.Pager.FullText);
                    StringAssert.DoesNotContain("strips of blue cloth", view.Pager.FullText);
                    CaptureRevealedPages(view, "m14-lu-relieved-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("对陆钧的处置是解除指挥", view.Pager.FullText);
                    StringAssert.DoesNotContain("从钟楼上下来", view.Pager.FullText);
                    StringAssert.DoesNotContain("印信放在桌角", view.Pager.FullText);
                    StringAssert.DoesNotContain("拆下来的蓝布", view.Pager.FullText);
                    using (var freshZh = new M14FinalPassageView(root.transform, host.Session,
                        () => true, () => true, () => false, () => false, () => false,
                        () => new M14CivilianCounts(16, 4, 2), _ => { }))
                        CaptureRevealedPages(freshZh, "m14-lu-relieved-zh");
                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(M14FinalPassageFacts.TryRead(Reader(values), out M14FinalPassageRecord? saved), Is.True);
                    Assert.That(saved.Value.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.RelievedOfCommand));
                    Assert.That(saved.Value.TotalAccountedCivilians, Is.EqualTo(22));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangedCensusBeforeFinalSettlementRequiresFreshReview()
        {
            ChangedCensusBeforeFinalSettlementRequiresReviewOrPreservesTornRecord(false);
        }

        [Test]
        public void ChangedCensusAfterInterruptedSettlementPreservesTornRecord()
        {
            ChangedCensusBeforeFinalSettlementRequiresReviewOrPreservesTornRecord(true);
        }

        private void ChangedCensusBeforeFinalSettlementRequiresReviewOrPreservesTornRecord(bool interruptFirst)
        {
            var root = new GameObject("M14 census settlement recheck");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
            Func<string, int> read = Reader(values);
            var counts = interruptFirst ? new M14CivilianCounts(16, 4, 2) : new M14CivilianCounts(0, 22, 0);
            int writes = 0;
            int confirmations = 0;
            bool interrupt = interruptFirst;
            Action<string, int> write = (key, value) =>
            {
                writes++;
                values[key] = value;
                if (interrupt)
                {
                    interrupt = false;
                    throw new InvalidOperationException("Interrupted after the first settlement field");
                }
                if (key == M14FinalPassageFacts.ConfirmedKey && value == 1)
                    confirmations++;
            };
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M14FinalPassageHost(
                    root.transform, () => true, () => true, () => true,
                    () => false, () => false, () => false, () => counts, read, write))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.DetainLuJunButton.onClick.Invoke();
                    if (!interruptFirst)
                    {
                        StringAssert.Contains("0 departing", view.Pager.FullText);
                        StringAssert.DoesNotContain("a sailor at the foot of the gangplank", view.Pager.FullText);
                        StringAssert.DoesNotContain("Come back at first light", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        StringAssert.DoesNotContain("船工在跳板底下", view.Pager.FullText);
                        StringAssert.DoesNotContain("天亮了再来", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    }
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    if (!interruptFirst)
                    {
                        StringAssert.Contains("Nobody chose to board", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        StringAssert.Contains("没有人选择登船", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    }
                    if (interruptFirst)
                    {
                        Assert.Throws<InvalidOperationException>(() => view.SettleAyuanSafeButton.onClick.Invoke());
                        Assert.That(writes, Is.EqualTo(1));
                    }

                    int writesBeforeChange = writes;
                    counts = new M14CivilianCounts(15, 5, 2);
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(writes, Is.EqualTo(writesBeforeChange));
                    Assert.That(host.IsCompleted, Is.False);
                    Assert.That(confirmations, Is.Zero);

                    if (interruptFirst)
                    {
                        Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                        StringAssert.Contains("Restore the previously verified counts", view.Pager.FullText);
                        counts = new M14CivilianCounts(16, 4, 2);
                    }
                    else
                    {
                        Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                        Assert.That(host.Session.CivilianExitVerified, Is.False);
                        StringAssert.Contains("15 departing", view.Pager.FullText);
                        StringAssert.Contains("Review these updated numbers", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        StringAssert.Contains("再核一遍新的人数", view.Pager.FullText);
                        view.VerifyCivilianExitButton.onClick.Invoke();
                        Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    }

                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(host.IsCompleted, Is.True);
                    Assert.That(confirmations, Is.EqualTo(1));
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                    Assert.That(saved.Value.VerifiedDepartingCount, Is.EqualTo(counts.Departing));
                    Assert.That(saved.Value.VerifiedStayingCount, Is.EqualTo(counts.Staying));
                    Assert.That(saved.Value.UndecidedHoldingTicketCount, Is.EqualTo(counts.Undecided));
                    Assert.That(saved.Value.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.Detained));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteAZeroDeparturesAllStayPreserveVoluntaryCensusThroughSettlement()
        {
            AssertRouteAZeroDeparturesPreserveVoluntaryCensusThroughSettlement(22, 0);
        }

        [Test]
        public void RouteAZeroDeparturesAllUndecidedPreserveVoluntaryCensusThroughSettlement()
        {
            AssertRouteAZeroDeparturesPreserveVoluntaryCensusThroughSettlement(0, 22);
        }

        private void AssertRouteAZeroDeparturesPreserveVoluntaryCensusThroughSettlement(int staying, int undecided)
        {
            var root = new GameObject("M14 zero departures");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
            Func<string, int> read = Reader(values);
            var counts = new M14CivilianCounts(0, staying, undecided);
            int confirmations = 0;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M14FinalPassageHost(
                    root.transform, () => true, () => true, () => true,
                    () => false, () => false, () => false, () => counts, read,
                    (key, value) =>
                    {
                        values[key] = value;
                        if (key == M14FinalPassageFacts.ConfirmedKey && value == 1)
                            confirmations++;
                    }))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.Pager.FinishAll();
                    view.WithdrawLuJunButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    StringAssert.Contains("0 departing", view.Pager.FullText);
                    Assert.That(view.Pager.FullText.Contains("Supervisor: \"Come back at first light"), Is.EqualTo(undecided > 0));
                    StringAssert.DoesNotContain("Yi Lei", view.Pager.FullText);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(view.Pager.FullText.Contains("监察人：“天亮了再来"), Is.EqualTo(undecided > 0));
                    StringAssert.DoesNotContain("伊蕾", view.Pager.FullText);
                    StringAssert.Contains("只有本人愿意跟随他的人", view.Pager.FullText);
                    StringAssert.DoesNotContain("从钟楼上下来", view.Pager.FullText);
                    StringAssert.DoesNotContain("带着他们", view.Pager.FullText);
                    CaptureRevealedPages(view, staying > 0 ? "m14-lu-withdraw-staying-zh" : "m14-lu-withdraw-undecided-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Only those who freely choose to follow him", view.Pager.FullText);
                    StringAssert.DoesNotContain("comes down from the tower", view.Pager.FullText);
                    StringAssert.DoesNotContain("leads them out", view.Pager.FullText);
                    using (var freshEn = new M14FinalPassageView(root.transform, host.Session,
                        () => true, () => true, () => false, () => false, () => false,
                        () => counts, _ => { }))
                        CaptureRevealedPages(freshEn, staying > 0 ? "m14-lu-withdraw-staying-en" : "m14-lu-withdraw-undecided-en");
                    StringAssert.DoesNotContain("a sailor at the foot of the gangplank", view.Pager.FullText);
                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    StringAssert.Contains("Nobody chose to board", view.Pager.FullText);
                    string frame = staying > 0 ? "m14-zero-departures-staying" : "m14-zero-departures-undecided";
                    CaptureRevealedPages(view, frame + "-en");
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), frame);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("没有人选择登船", view.Pager.FullText);
                    Assert.That(view.Pager.IsReading, Is.False);
                    using (var freshZh = new M14FinalPassageView(root.transform, host.Session,
                        () => true, () => true, () => false, () => false, () => false,
                        () => counts, _ => { }))
                        CaptureRevealedPages(freshZh, frame + "-zh");
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), frame + "-zh");
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(host.IsCompleted, Is.True);
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(confirmations, Is.EqualTo(1));
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                    Assert.That(saved.Value.VerifiedDepartingCount, Is.Zero);
                    Assert.That(saved.Value.VerifiedStayingCount, Is.EqualTo(staying));
                    Assert.That(saved.Value.UndecidedHoldingTicketCount, Is.EqualTo(undecided));
                    Assert.That(saved.Value.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.WithdrewWithVolunteers));

                    // The host normally closes on commit. Exercise the completed
                    // view's rendering separately without changing that lifecycle.
                    using (var completed = new M14FinalPassageView(root.transform, host.Session,
                        () => true, () => true, () => false, () => false, () => false,
                        () => counts, _ => Assert.Fail("Completed view must not submit")))
                    {
                        Assert.That(completed.Pager.FullText.Contains("自愿留下的人"), Is.EqualTo(staying > 0));
                        Assert.That(completed.Pager.FullText.Contains("还没决定的人"), Is.EqualTo(undecided > 0));
                        CaptureRevealedPages(completed, frame + "-completed-zh");
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.That(completed.Pager.FullText.Contains("Those who chose to stay"), Is.EqualTo(staying > 0));
                        Assert.That(completed.Pager.FullText.Contains("Those still undecided"), Is.EqualTo(undecided > 0));
                        using (var completedEn = new M14FinalPassageView(root.transform, host.Session,
                            () => true, () => true, () => false, () => false, () => false,
                            () => counts, _ => Assert.Fail("Completed view must not submit")))
                            CaptureRevealedPages(completedEn, frame + "-completed-en");
                        Assert.That(completed.SettleAyuanSafeButton.gameObject.activeSelf, Is.False);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteAInvalidCivilianCensusRequiresRecheckBeforeSigning() =>
            AssertInvalidCivilianCensusRequiresRecheck(M13ApproachRoute.RouteASupervisedCivilian);

        [Test]
        public void RouteBInvalidCivilianCensusRequiresRecheckBeforeSigning() =>
            AssertInvalidCivilianCensusRequiresRecheck(M13ApproachRoute.RouteBBellTowerAssault);

        [Test]
        public void RouteCInvalidCivilianCensusRequiresRecheckBeforeSigning() =>
            AssertInvalidCivilianCensusRequiresRecheck(M13ApproachRoute.RouteCOldCanalNightRun);

        private static void AssertInvalidCivilianCensusRequiresRecheck(M13ApproachRoute route)
        {
            var root = new GameObject("M14 invalid census recovery");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, route, safetyPrepComplete: true,
                threeBellSignal: route == M13ApproachRoute.RouteBBellTowerAssault);
            Func<string, int> read = Reader(values);
            bool routeA = route == M13ApproachRoute.RouteASupervisedCivilian;
            var counts = routeA ? new M14CivilianCounts(0, 0, 0)
                : new M14CivilianCounts(0, 7, 2);
            int writes = 0;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M14FinalPassageHost(root.transform,
                    () => true, () => true, () => true, () => true, () => true,
                    () => false, () => counts, read,
                    (key, value) => { writes++; values[key] = value; }))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.Pager.FinishAll();
                    if (routeA)
                        view.DetainLuJunButton.onClick.Invoke();
                    else if (route == M13ApproachRoute.RouteBBellTowerAssault)
                        view.StopAtEscortButton.onClick.Invoke();
                    else
                        view.CompleteFogRelayButton.onClick.Invoke();

                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    StringAssert.Contains(routeA ? "The census is not valid yet" :
                        "No voluntary departures have been verified safe yet", view.Pager.FullText);
                    StringAssert.Contains("0 departing", view.Pager.FullText);
                    StringAssert.DoesNotContain("The grate rose at the answer", view.Pager.FullText);
                    StringAssert.DoesNotContain("people come ashore in batches", view.Pager.FullText);
                    view.Pager.FinishAll();
                    Assert.That(view.VerifyCivilianExitButton.GetComponentInChildren<Text>().text,
                        Is.EqualTo("Recheck the census"));
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                        "m14-invalid-census-" + route);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains(routeA ? "名册人数尚未核实有效" :
                        "通路还未成立", view.Pager.FullText);
                    view.Pager.FinishAll();
                    Assert.That(view.VerifyCivilianExitButton.GetComponentInChildren<Text>().text,
                        Is.EqualTo("重新核对名册"));
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                        "m14-invalid-census-" + route + "-zh");
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    Assert.That(writes, Is.Zero);

                    counts = new M14CivilianCounts(1, 7, 2);
                    view.Refresh();
                    view.Pager.FinishAll();
                    Assert.That(view.VerifyCivilianExitButton.GetComponentInChildren<Text>().text,
                        Is.EqualTo("重新核对名册"));
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    view.Pager.FinishAll();
                    StringAssert.Contains("按新的人数签字",
                        view.VerifyCivilianExitButton.GetComponentInChildren<Text>().text);
                    Assert.That(writes, Is.Zero);
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                    view.Pager.FinishAll();
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(host.IsCompleted, Is.True);
                    Assert.That(M14FinalPassageFacts.TryRead(read, out var saved), Is.True);
                    Assert.That(saved.Value.VerifiedDepartingCount, Is.EqualTo(1));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteBHighRiskFlowAndInterruptedSaveRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("M14 host route B retry");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteBBellTowerAssault,
                safetyPrepComplete: false, qiWarning: true, highRiskConsent: true, threeBellSignal: true);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M14FinalPassageFacts.PassageOutcomeKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M14FinalPassageFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M14FinalPassageHost host = null;
            ChoiceConsequencesSetting choiceOutcomes = null;
            try
            {
                host = new M14FinalPassageHost(
                    root.transform, () => true, () => false, () => false,
                    () => true, () => false, () => false,
                    () => new M14CivilianCounts(14, 2, 0), read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;

                view.PursueWarehousesButton.onClick.Invoke();
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(view.SettleAyuanInjuredButton.gameObject.activeSelf, Is.True);
                Assert.That(view.SettleAyuanLostButton.gameObject.activeSelf, Is.True);
                // The script's last withdrawal chance has no third, safe option.
                Assert.That(view.Panel.Find("M14 final passage choice 2").gameObject.activeSelf, Is.False);
                // Choice outcomes are off by default: the buttons and the line
                // above them name the two acts without saying how each ends.
                choiceOutcomes = new ChoiceConsequencesSetting(false);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(ChoiceLabel(view.SettleAyuanInjuredButton), Is.EqualTo("拼力拉他回来"));
                    Assert.That(ChoiceLabel(view.SettleAyuanLostButton), Is.EqualTo("守住通路"));
                    Assert.That(view.Pager.FullText, Does.Contain("你只剩最后一次选择").And.Not.Contain("重伤离船"));
                    CaptureRevealedPages(view, "m14-ayuan-last-choice-outcomes-hidden-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(ChoiceLabel(view.SettleAyuanInjuredButton), Is.EqualTo("Drag him back"));
                    Assert.That(ChoiceLabel(view.SettleAyuanLostButton), Is.EqualTo("Hold the passage"));
                    Assert.That(view.Pager.FullText, Does.Contain("One choice is left").And.Not.Contain("badly hurt"));
                    using (var freshHiddenEn = new M14FinalPassageView(root.transform, host.Session,
                        () => false, () => false, () => true, () => false, () => false,
                        () => new M14CivilianCounts(14, 2, 0), _ => { }))
                        CaptureRevealedPages(freshHiddenEn, "m14-ayuan-last-choice-outcomes-hidden-en");

                    // Turning the setting on redraws the open choice at once.
                    RpgChoiceConsequences.Set(true);
                    Assert.That(ChoiceLabel(view.SettleAyuanInjuredButton), Is.EqualTo("Drag him back (badly hurt)"));
                    Assert.That(ChoiceLabel(view.SettleAyuanLostButton), Is.EqualTo("Hold the passage (he's lost)"));
                    Assert.That(view.Pager.FullText, Does.Contain("badly hurt, and his voyage is over"));
                    using (var freshShownEn = new M14FinalPassageView(root.transform, host.Session,
                        () => false, () => false, () => true, () => false, () => false,
                        () => new M14CivilianCounts(14, 2, 0), _ => { }))
                        CaptureRevealedPages(freshShownEn, "m14-ayuan-last-choice-outcomes-shown-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(ChoiceLabel(view.SettleAyuanInjuredButton), Is.EqualTo("拼力拉他回来（重伤）"));
                    Assert.That(ChoiceLabel(view.SettleAyuanLostButton), Is.EqualTo("守住通路（他回不来）"));
                    Assert.That(view.Pager.FullText, Does.Contain("可要重伤离船"));
                    using (var freshShownZh = new M14FinalPassageView(root.transform, host.Session,
                        () => false, () => false, () => true, () => false, () => false,
                        () => new M14CivilianCounts(14, 2, 0), _ => { }))
                        CaptureRevealedPages(freshShownZh, "m14-ayuan-last-choice-outcomes-shown-zh");
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }

                Assert.Throws<InvalidOperationException>(() =>
                    view.SettleAyuanInjuredButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.False);

                Assert.Throws<InvalidOperationException>(() =>
                    view.SettleAyuanInjuredButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.SettleAyuanInjuredButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                Assert.That(saved.Value.BorderForceAction, Is.EqualTo(M14BorderForceAction.PursueAndSeizeWarehouses));
                Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));
            }
            finally
            {
                choiceOutcomes?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RouteCLocaleAspectPresenceWithdrawalAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M14 host route C guards");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteCOldCanalNightRun, true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool atStrait = true;
            M14FinalPassageHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M14FinalPassageHost(
                    root.transform, () => atStrait, () => false, () => false,
                    () => false, () => true, () => true,
                    () => new M14CivilianCounts(20, 0, 1), read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("OLD CANAL NIGHT RUN"));
                Assert.That(view.Body.text, Does.Contain("listen to the fog"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                view.CompleteFogRelayButton.onClick.Invoke();
                view.VerifyCivilianExitButton.onClick.Invoke();
                var safeBtn = view.SettleAyuanSafeButton;

                atStrait = false;
                safeBtn.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);

                atStrait = true;
                host.Dispose();
                safeBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedFinalPassageChoicesStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M14 final passage choice persistence");
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, true);
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M14FinalPassageHost(
                    root.transform, () => true, () => true, () => true,
                    () => false, () => false, () => false,
                    () => new M14CivilianCounts(16, 4, 2), Reader(values), (k, v) => values[k] = v))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    Assert.That(view.Pager, Is.Not.Null);

                    view.Pager.FinishAll();
                    AssertControlVisible(view.DetainLuJunButton);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlVisible(view.DetainLuJunButton);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    view.LayoutForViewportAspect(16f / 9f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlVisible(view.DetainLuJunButton);

                    // Advancing to CivilianExitVerification resets paging to page 0.
                    view.DetainLuJunButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
                    Assert.That(view.Pager.PageIndex, Is.Zero);
                    view.Pager.FinishAll();
                    AssertControlVisible(view.VerifyCivilianExitButton);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.IsReading, Is.False);
                    AssertControlVisible(view.VerifyCivilianExitButton);
                }
            }
            finally
            {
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
