using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M13DepartureRiskHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void HostCannotOpenBeforeFleetBriefingReadyOrWhenConfirmedKeyNonZero()
        {
            var root = new GameObject("M13 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool briefingReady = false;
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(
                    root.transform, () => briefingReady, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.TryDeliverQiQueWarning(), Is.False);

                briefingReady = true;
                values[M13DepartureRiskFacts.DepartureConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M13DepartureRiskFacts.DepartureConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsDeparted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreparationButtonCannotSelfAssertAndOnlyConfirmsLiveSixPrepEvidence()
        {
            var root = new GameObject("M13 live preparation proof");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            bool livePreparationComplete = false;
            int writes = 0;
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(root.transform, () => true,
                    () => livePreparationComplete, () => true, read, (key, value) =>
                    {
                        writes++;
                        values[key] = value;
                    });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.CompletePrepButton.IsInteractable(), Is.True);

                view.CompletePrepButton.onClick.Invoke();
                Assert.That(host.Session.SafetyPreparationComplete, Is.False,
                    "Clicking the verification control cannot manufacture six completed preparations.");
                Assert.That(view.RouteCButton.interactable, Is.False);
                Assert.That(writes, Is.Zero);

                livePreparationComplete = true;
                view.CompletePrepButton.onClick.Invoke();
                Assert.That(host.Session.SafetyPreparationComplete, Is.True);
                Assert.That(view.RouteCButton.interactable, Is.True);
                Assert.That(writes, Is.Zero,
                    "Reading the live preparation proof must not itself persist a departure.");

                view.RouteCButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.True);
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(
                    read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.SafetyPreparationComplete, Is.True);
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LivePreparationWithdrawalBlocksDepartureUntilProofReturns()
        {
            var root = new GameObject("M13 live preparation withdrawal");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            bool livePreparationComplete = true;
            int writes = 0;
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(root.transform, () => true,
                    () => livePreparationComplete, () => true, read, (key, value) =>
                    {
                        writes++;
                        values[key] = value;
                    });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;

                livePreparationComplete = false;
                view.RouteAButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(writes, Is.Zero);

                livePreparationComplete = true;
                view.RouteAButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.True);
                Assert.That(writes, Is.GreaterThan(0));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiQueWarningAndConsentFlowDepartsRouteCOnceAndBlocksReopen()
        {
            var root = new GameObject("M13 host route C");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskHost host = null;
            M13DepartureRiskHost duplicate = null;
            try
            {
                host = new M13DepartureRiskHost(
                    root.transform, () => true, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.RouteCButton.interactable, Is.False);

                Assert.That(host.TryDeliverQiQueWarning(), Is.True);
                Assert.That(host.TryDeliverQiQueWarning(), Is.False);
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.True);

                view.AcceptRiskConsentButton.onClick.Invoke();
                Assert.That(view.RouteCButton.interactable, Is.True);

                view.RouteCButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(
                    read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Route, Is.EqualTo(M13ApproachRoute.RouteCOldCanalNightRun));
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.True);

                duplicate = new M13DepartureRiskHost(
                    root.transform, () => true, () => false, () => true, read, write);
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
        public void InterruptedWriteAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("M13 host retry");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M13DepartureRiskFacts.RouteKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M13DepartureRiskFacts.DepartureConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(
                    root.transform, () => true, () => true, () => true, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.AgreeThreeBellsButton.onClick.Invoke();

                Assert.Throws<InvalidOperationException>(() =>
                    view.RouteBButton.onClick.Invoke());
                Assert.That(host.IsDeparted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.RouteBButton.onClick.Invoke());
                Assert.That(host.IsDeparted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.RouteBButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DepartureConditionWithdrawalBlocksWriteUntilReadyAgain()
        {
            var root = new GameObject("M13 host gate");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool canDepart = false;
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(
                    root.transform, () => true, () => true, () => canDepart, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;

                view.RouteAButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                canDepart = true;
                view.RouteAButton.onClick.Invoke();
                Assert.That(host.IsDeparted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalCleansUpViewAndIgnoresStaleRouteButtonClicks()
        {
            var root = new GameObject("M13 host dispose");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M13DepartureRiskHost host = null;
            try
            {
                host = new M13DepartureRiskHost(
                    root.transform, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var routeABtn = host.ActiveView.RouteAButton;

                host.Dispose();
                routeABtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsDeparted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // --- Who sits at the crate: read-only companion facts ---

        private static readonly string[] CompanionKeys =
        {
            M12BridgeTruthFacts.ConfirmedKey, M12BridgeTruthFacts.ShenLiParticipatingKey,
            M11ReverseRescueFacts.ConfirmedKey, M11ReverseRescueFacts.OulinJoinedKey,
            M09BerthTableFacts.ConfirmedKey, M09BerthTableFacts.RuiyaOutcomeKey
        };

        // Ruiya is read beside a verified M09 berth table: seed a real one,
        // then apply this case's confirmation marker and crossing outcome.
        internal static Dictionary<string, int> CompanionFacts(int confirmed, int shenLi,
            int oulin, int ruiya, bool taoJiRescued = false)
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedConfirmedTable(values, taoJiRescued);
            values[M12BridgeTruthFacts.ConfirmedKey] = confirmed;
            values[M12BridgeTruthFacts.ShenLiParticipatingKey] = shenLi;
            values[M11ReverseRescueFacts.ConfirmedKey] = confirmed;
            values[M11ReverseRescueFacts.OulinJoinedKey] = oulin;
            values[M09BerthTableFacts.ConfirmedKey] = confirmed;
            values[M09BerthTableFacts.RuiyaOutcomeKey] = ruiya;
            return values;
        }

        // Opens the M13 host over these facts in Chinese and returns who it
        // seated and the summary it wrote, proving the open wrote nothing
        // and left every companion fact as it was.
        internal static M13CompanionPresence OpenWithCompanionFacts(
            Dictionary<string, int> values, out string summary)
        {
            var root = new GameObject("M13 host companions");
            var before = new Dictionary<string, int>(values);
            int writes = 0;
            Action<string, int> write = (k, v) =>
            {
                writes++;
                values[k] = v;
            };
            string previousLanguage = RpgUiLocalization.Language;
            M13DepartureRiskHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M13DepartureRiskHost(
                    root.transform, () => true, () => false, () => true, Reader(values), write);
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(writes, Is.Zero, "Opening the chart table writes nothing.");
                foreach (string key in CompanionKeys)
                {
                    before.TryGetValue(key, out int was);
                    values.TryGetValue(key, out int now);
                    Assert.That(now, Is.EqualTo(was), key);
                    Assert.That(values.ContainsKey(key), Is.EqualTo(before.ContainsKey(key)), key);
                }
                Assert.That(values.Count, Is.EqualTo(before.Count));
                M13CompanionPresence seated = host.ActiveView.Companions;
                summary = host.ActiveView.Summary.text;
                Assert.That(host.ActiveView.ShowsCompanionScene, Is.True);

                // Qi Que's warning moves the table on: only her answer
                // shows, never the companion scene again.
                Assert.That(host.TryDeliverQiQueWarning(), Is.True);
                Assert.That(host.ActiveView.ShowsCompanionScene, Is.False);
                StringAssert.DoesNotContain("倒扣的木箱", host.ActiveView.Summary.text);
                StringAssert.Contains("会有人回不来", host.ActiveView.Summary.text);
                Assert.That(writes, Is.Zero);
                return seated;
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ConfirmedCompanionFactsSeatEachCompanionWithoutWriting()
        {
            // With M07 confirmed and Shen Li here, Xiaoqi follows his master;
            // Tao Ji, brought home aboard and not away on the road, is here.
            Dictionary<string, int> facts = CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued,
                taoJiRescued: true);
            Assert.That(facts[M07ExtractionFacts.ConfirmedKey], Is.EqualTo(1));
            Assert.That(facts[M07ExtractionFacts.TaoJiRescuedKey], Is.EqualTo(1));
            M13CompanionPresence everyone = OpenWithCompanionFacts(facts, out string summary);
            Assert.That(everyone.ShenLiPresent, Is.True);
            Assert.That(everyone.OulinPresent, Is.True);
            Assert.That(everyone.RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
            Assert.That(everyone.RuiyaRescued, Is.True);
            StringAssert.Contains("不接受拿工匠和伤员去填路的命令", summary);
            StringAssert.Contains("我要带蕊亚回家吃饭", summary);
            Assert.That(everyone.XiaoqiPresent, Is.True);
            Assert.That(everyone.TaoJiPresent, Is.True);
            StringAssert.Contains("师傅去哪儿修水闸，我就去哪儿递扳手！", summary);
            StringAssert.Contains("比小七的零件还整齐", summary);

            foreach (M09RuiyaOutcome outcome in new[] { M09RuiyaOutcome.Deferred, M09RuiyaOutcome.NotRescued })
            {
                M13CompanionPresence notHome = OpenWithCompanionFacts(
                    CompanionFacts(1, 1, 1, (int)outcome), out summary);
                Assert.That(notHome.RuiyaOutcome, Is.EqualTo(outcome));
                Assert.That(notHome.RuiyaRescued, Is.False);
                StringAssert.Contains("不替全体东岸人发言", summary);
                StringAssert.DoesNotContain("回家吃饭", summary);
            }
        }

        [Test]
        public void MissingTornOrInvalidCompanionFactsCountAsAbsent()
        {
            var cases = new Dictionary<string, Dictionary<string, int>>
            {
                ["missing"] = new Dictionary<string, int>(),
                // Each Facts class writes its confirmed key last: values
                // without it are an interrupted (torn) save.
                ["torn"] = CompanionFacts(0, 1, 1, (int)M09RuiyaOutcome.Rescued),
                ["not-confirmed"] = CompanionFacts(2, 1, 1, (int)M09RuiyaOutcome.Rescued),
                ["out-of-range"] = CompanionFacts(1, 2, -1, 9),
                // A confirmed table whose crossing never settled Ruiya reads
                // as Deferred (M09 script default), which is not a rescue.
                ["explicitly-absent"] = CompanionFacts(1, 0, 0, 0)
            };
            foreach (var entry in cases)
            {
                M13CompanionPresence seated = OpenWithCompanionFacts(entry.Value, out string summary);
                Assert.That(seated.ShenLiPresent, Is.False, entry.Key);
                Assert.That(seated.OulinPresent, Is.False, entry.Key);
                if (entry.Key == "explicitly-absent")
                    Assert.That(seated.RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Deferred), entry.Key);
                else
                    Assert.That(seated.RuiyaOutcome, Is.Null, entry.Key);
                Assert.That(seated.RuiyaRescued, Is.False, entry.Key);
                foreach (string absent in new[] { "沈砾", "水闸", "欧林", "蕊亚", "陶霁", "舵榫", "小七" })
                    StringAssert.DoesNotContain(absent, summary, entry.Key + ": " + absent);
                StringAssert.Contains("得按我的吃水线来", summary, entry.Key);
                StringAssert.Contains("倒扣的木箱", summary, entry.Key);
            }

            // One chapter's torn record never hides another's confirmed fact.
            Dictionary<string, int> mixed = CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued);
            mixed[M11ReverseRescueFacts.ConfirmedKey] = 0;
            M13CompanionPresence partial = OpenWithCompanionFacts(mixed, out string partialSummary);
            Assert.That(partial.ShenLiPresent, Is.True);
            Assert.That(partial.OulinPresent, Is.False);
            Assert.That(partial.RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
            StringAssert.DoesNotContain("欧林", partialSummary);
            StringAssert.DoesNotContain("回家吃饭", partialSummary);
        }
    }
}
