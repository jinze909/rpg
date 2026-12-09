using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RC02ZhengYuanViewHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedM08RosterCasesAvailable(Dictionary<string, int> values)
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
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
        }

        private static void ReachDeskDecision(RC02ZhengYuanView view)
        {
            view.ToothCheckButton.onClick.Invoke();
            view.FlankQuestionButton.onClick.Invoke();
            view.HandQuestionButton.onClick.Invoke();
            view.HearConfessionButton.onClick.Invoke();
        }

        [Test]
        public void HostCannotOpenWithoutM08NoticePresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("RC02 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atDesk = false;
            RC02ZhengYuanHost host = null;
            try
            {
                host = new RC02ZhengYuanHost(
                    root.transform, () => atDesk, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedM08RosterCasesAvailable(values);
                Assert.That(host.TryOpen(), Is.False);

                atDesk = true;
                values[RC02ZhengYuanFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[RC02ZhengYuanFacts.ConfirmedKey] = 0;
                values[RC02ZhengYuanFacts.PendingSignatureKey] = 1200;
                Assert.That(host.TryOpen(), Is.False,
                    "A pending identity decision cannot reopen the intake desk.");
                values[RC02ZhengYuanFacts.PendingSignatureKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsResolved, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OpeningReservationKeepsIntakeAndIdentityCurrent_Desk()
        {
            OpeningReservationKeepsIntakeAndIdentityCurrent("desk");
        }

        [Test]
        public void OpeningReservationKeepsIntakeAndIdentityCurrent_Arrival()
        {
            OpeningReservationKeepsIntakeAndIdentityCurrent("arrival");
        }

        [Test]
        public void OpeningReservationKeepsIntakeAndIdentityCurrent_Dispose()
        {
            OpeningReservationKeepsIntakeAndIdentityCurrent("dispose");
        }

        [Test]
        public void OpeningReservationKeepsIntakeAndIdentityCurrent_Nested()
        {
            OpeningReservationKeepsIntakeAndIdentityCurrent("nested");
        }

        [Test]
        public void OpeningReservationKeepsIntakeAndIdentityCurrent_Identity()
        {
            OpeningReservationKeepsIntakeAndIdentityCurrent("identity");
        }

        private void OpeningReservationKeepsIntakeAndIdentityCurrent(string interruption)
        {
            var root = new GameObject("RC02 opening reservation");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var raw = Reader(values);
            bool atDesk = true;
            bool found = false;
            bool armed = true;
            bool? nestedResult = null;
            int writes = 0;
            RC02ZhengYuanHost host = null;
            try
            {
                host = new RC02ZhengYuanHost(root.transform, () => atDesk,
                    () => found, () => true, key =>
                    {
                        int value = raw(key);
                        if (armed && key == RC02ZhengYuanFacts.ConfirmedKey)
                        {
                            armed = false;
                            switch (interruption)
                            {
                                case "desk": atDesk = false; break;
                                case "arrival":
                                    values[M05LandingFacts.ArrivalSequenceKey] =
                                        raw(M05LandingFacts.ArrivalSequenceKey) + 1;
                                    break;
                                case "dispose": host.Dispose(); break;
                                case "nested": nestedResult = host.TryOpen(); break;
                                case "identity": found = true; break;
                            }
                        }
                        return value;
                    }, (key, value) => { writes++; values[key] = value; });

                int originalArrival = raw(M05LandingFacts.ArrivalSequenceKey);
                bool opened = host.TryOpen();
                Assert.That(armed, Is.False);
                Assert.That(writes, Is.Zero);
                if (interruption == "nested")
                {
                    Assert.That(nestedResult, Is.False);
                    Assert.That(opened, Is.True);
                    Assert.That(host.ActiveView, Is.Not.Null);
                    Assert.That(host.Session.RealZhengYuanFound, Is.False);
                    Assert.That(host.TryOpen(), Is.False);
                    return;
                }

                Assert.That(opened, Is.False);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
                Assert.That(root.GetComponentsInChildren<Canvas>(true), Is.Empty);
                if (interruption == "dispose")
                {
                    Assert.That(host.IsDisposed, Is.True);
                    Assert.That(host.TryOpen(), Is.False);
                    return;
                }

                atDesk = true;
                values[M05LandingFacts.ArrivalSequenceKey] = originalArrival;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.Session.RealZhengYuanFound,
                    Is.EqualTo(interruption == "identity"));
                Assert.That(writes, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AdoptionSpeakForHerReturnsToDeskWhileWaitQuietlySettlesAdoptOnce()
        {
            var root = new GameObject("RC02 host adoption");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC02ZhengYuanHost host = null;
            RC02ZhengYuanHost duplicate = null;
            try
            {
                host = new RC02ZhengYuanHost(
                    root.transform, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachDeskDecision(view);

                view.BeginAdoptionButton.onClick.Invoke();
                Assert.That(host.Session.Stage, Is.EqualTo(RC02Stage.AdoptionNameMoment));

                view.SpeakForHerButton.onClick.Invoke();
                Assert.That(host.Session.Stage, Is.EqualTo(RC02Stage.DeskDecision));

                view.BeginAdoptionButton.onClick.Invoke();
                view.WaitQuietlyButton.onClick.Invoke();
                Assert.That(host.Session.MotherCalledShiLeng, Is.True);
                Assert.That(host.Session.ShiLengConsented, Is.True);

                view.ConfirmAdoptionButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC02ZhengYuanFacts.TryRead(read, out RC02ZhengYuanRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC02Resolution.AdoptAsShiLeng));
                Assert.That(saved.Value.RealZhengYuanFound, Is.True);

                duplicate = new RC02ZhengYuanHost(
                    root.transform, () => true, () => true, () => true, read, write);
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
        public void ExceptionResolutionSettlesDirectlyAndFlagsNegotiationRisk()
        {
            var root = new GameObject("RC02 host exception");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC02ZhengYuanHost host = null;
            try
            {
                host = new RC02ZhengYuanHost(
                    root.transform, () => true, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachDeskDecision(view);

                view.ExceptionButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC02ZhengYuanFacts.TryRead(read, out RC02ZhengYuanRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC02Resolution.AllowByException));
                Assert.That(saved.Value.WeakensNegotiationCard, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSaveAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("RC02 host retry");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == RC02ZhengYuanFacts.ResolutionKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == RC02ZhengYuanFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            RC02ZhengYuanHost host = null;
            try
            {
                host = new RC02ZhengYuanHost(
                    root.transform, () => true, () => false, () => true, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachDeskDecision(view);

                Assert.Throws<InvalidOperationException>(() =>
                    view.ExposeButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.ExposeButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.ExposeButton.onClick.Invoke();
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
        public void RealZhengYuanEvidenceMustStillMatchOpenPanelAtSettlement()
        {
            // Discovery can be recorded by RC-05 while this registration desk
            // remains open, or its upstream evidence can be reset. Neither
            // transition may silently persist the old snapshot.
            foreach (bool initiallyFound in new[] { false, true })
            {
                var root = new GameObject("RC02 live Zheng Yuan recheck");
                var values = new Dictionary<string, int>();
                SeedM08RosterCasesAvailable(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (key, value) => values[key] = value;
                bool found = initiallyFound;
                RC02ZhengYuanHost host = null;
                try
                {
                    host = new RC02ZhengYuanHost(root.transform,
                        () => true, () => found, () => true, read, write);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    ReachDeskDecision(view);
                    Assert.That(host.Session.RealZhengYuanFound, Is.EqualTo(initiallyFound));

                    found = !initiallyFound;
                    view.ExceptionButton.onClick.Invoke();
                    Assert.That(host.IsResolved, Is.False,
                        "Changed real-identity proof must block stale registration.");
                    Assert.That(host.ActiveView, Is.Not.Null);
                    Assert.That(values.ContainsKey(RC02ZhengYuanFacts.ConfirmedKey),
                        Is.False);

                    found = initiallyFound;
                    view.ExceptionButton.onClick.Invoke();
                    Assert.That(host.IsResolved, Is.True);
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(RC02ZhengYuanFacts.TryRead(
                        read, out RC02ZhengYuanRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.RealZhengYuanFound, Is.EqualTo(initiallyFound));
                }
                finally
                {
                    host?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void LiveIntakeProofMustSurviveFactCallbacks_Desk()
        {
            LiveIntakeProofMustSurviveFactCallbacks("desk");
        }

        [Test]
        public void LiveIntakeProofMustSurviveFactCallbacks_Identity()
        {
            LiveIntakeProofMustSurviveFactCallbacks("identity");
        }

        [Test]
        public void LiveIntakeProofMustSurviveFactCallbacks_Consent()
        {
            LiveIntakeProofMustSurviveFactCallbacks("consent");
        }

        [Test]
        public void LiveIntakeProofMustSurviveFactCallbacks_Arrival()
        {
            LiveIntakeProofMustSurviveFactCallbacks("arrival");
        }

        private void LiveIntakeProofMustSurviveFactCallbacks(string lostProof)
        {
            var root = new GameObject("RC02 live intake proof during settlement");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var read = Reader(values);
            var writes = new List<string>();
            bool atDesk = true;
            bool found = false;
            bool willing = true;
            bool armed = false;
            bool adopt = lostProof == "consent";
            RC02ZhengYuanHost host = null;
            try
            {
                host = new RC02ZhengYuanHost(root.transform,
                    () => atDesk, () => found, () => willing, key =>
                    {
                        int value = read(key);
                        if (armed && !adopt && key == RC02ZhengYuanFacts.ConfirmedKey)
                        {
                            armed = false;
                            if (lostProof == "desk")
                                atDesk = false;
                            else if (lostProof == "identity")
                                found = true;
                            else
                                values[M05LandingFacts.ArrivalSequenceKey] =
                                    read(M05LandingFacts.ArrivalSequenceKey) + 1;
                        }
                        return value;
                    }, (key, value) =>
                    {
                        writes.Add(key);
                        values[key] = value;
                        if (armed && adopt && key == RC02ZhengYuanFacts.PendingSignatureKey)
                        {
                            armed = false;
                            willing = false;
                        }
                    });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachDeskDecision(view);
                if (adopt)
                {
                    view.BeginAdoptionButton.onClick.Invoke();
                    view.WaitQuietlyButton.onClick.Invoke();
                    Assert.That(host.Session.ShiLengConsented, Is.True);
                }

                var submit = adopt ? view.ConfirmAdoptionButton : view.ExceptionButton;
                armed = true;
                Assert.DoesNotThrow(() => submit.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(writes.Count, Is.EqualTo(adopt ? 1 : 0));
                Assert.That(read(RC02ZhengYuanFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(host.Session.Stage, Is.EqualTo(adopt
                    ? RC02Stage.AdoptionNameMoment : RC02Stage.DeskDecision));
                if (adopt)
                    Assert.That(writes[0], Is.EqualTo(RC02ZhengYuanFacts.PendingSignatureKey));

                // No retry can settle against the withdrawn evidence.
                submit.onClick.Invoke();
                Assert.That(writes.Count, Is.EqualTo(adopt ? 1 : 0));
                Assert.That(read(RC02ZhengYuanFacts.ConfirmedKey), Is.Zero);
                if (lostProof == "arrival")
                    return; // An old panel cannot settle a new voyage.

                atDesk = true;
                found = false;
                willing = true;
                submit.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC02ZhengYuanFacts.TryRead(read,
                    out RC02ZhengYuanRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(adopt
                    ? RC02Resolution.AdoptAsShiLeng : RC02Resolution.AllowByException));
                Assert.That(saved.Value.ShiLengConsented, Is.EqualTo(adopt));
                Assert.That(saved.Value.RealZhengYuanFound, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleAspectPresenceWithdrawalAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("RC02 host guards");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool atDesk = true;
            RC02ZhengYuanHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new RC02ZhengYuanHost(
                    root.transform, () => atDesk, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("JINGWAN INTAKE"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                ReachDeskDecision(view);
                var exposeBtn = view.ExposeButton;

                atDesk = false;
                exposeBtn.onClick.Invoke();
                Assert.That(host.IsResolved, Is.False);

                atDesk = true;
                host.Dispose();
                exposeBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsResolved, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
