using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC01ChenYanViewHostTests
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

        private static void ReachTwoHomesTalk(RC01ChenYanView view)
        {
            view.WristScarButton.onClick.Invoke();
            view.DoughTuneButton.onClick.Invoke();
            view.ShrineTabletButton.onClick.Invoke();
            view.ConfrontButton.onClick.Invoke();
        }

        [Test]
        public void HostCannotOpenWithoutM08NoticePresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("RC01 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atFerry = false;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => atFerry, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedM08RosterCasesAvailable(values);
                Assert.That(host.TryOpen(), Is.False);

                atFerry = true;
                values[RC01ChenYanFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[RC01ChenYanFacts.ConfirmedKey] = 0;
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
        public void OpeningReservationRejectsStaleOrNestedPublication_Ferry()
        {
            OpeningReservationRejectsStaleOrNestedPublication("ferry");
        }

        [Test]
        public void OpeningReservationRejectsStaleOrNestedPublication_Arrival()
        {
            OpeningReservationRejectsStaleOrNestedPublication("arrival");
        }

        [Test]
        public void OpeningReservationRejectsStaleOrNestedPublication_Dispose()
        {
            OpeningReservationRejectsStaleOrNestedPublication("dispose");
        }

        [Test]
        public void OpeningReservationRejectsStaleOrNestedPublication_Nested()
        {
            OpeningReservationRejectsStaleOrNestedPublication("nested");
        }

        private void OpeningReservationRejectsStaleOrNestedPublication(string interruption)
        {
            var root = new GameObject("RC01 opening reservation");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var raw = Reader(values);
            bool atFerry = true;
            bool armed = true;
            bool? nestedResult = null;
            int writes = 0;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => atFerry, key =>
                {
                    int value = raw(key);
                    if (armed && key == RC01ChenYanFacts.ConfirmedKey)
                    {
                        armed = false;
                        switch (interruption)
                        {
                            case "ferry": atFerry = false; break;
                            case "arrival":
                                values[M05LandingFacts.ArrivalSequenceKey] =
                                    raw(M05LandingFacts.ArrivalSequenceKey) + 1;
                                break;
                            case "dispose": host.Dispose(); break;
                            case "nested": nestedResult = host.TryOpen(); break;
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
                    Assert.That(host.ActiveView.Session, Is.SameAs(host.Session));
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

                atFerry = true;
                values[M05LandingFacts.ArrivalSequenceKey] = originalArrival;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView.Session, Is.SameAs(host.Session));
                Assert.That(writes, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TornUnconfirmedRosterFactsCannotOpenFreshChenYanCase()
        {
            var root = new GameObject("RC01 torn roster outcome");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
                foreach (string orphanedKey in new[]
                {
                    RC01ChenYanFacts.PendingSignatureKey,
                    RC01ChenYanFacts.ApprovalSignatureKey,
                    RC01ChenYanFacts.CluesMaskKey,
                    RC01ChenYanFacts.TalkOrderKey,
                    RC01ChenYanFacts.OutcomeKey,
                    RC01ChenYanFacts.LinSuNoteKey
                })
                {
                    values[orphanedKey] = 1;
                    Assert.That(host.TryOpen(), Is.False,
                        "A partially recorded roster choice must not reopen: " + orphanedKey);
                    Assert.That(host.ActiveView, Is.Null);
                    values[orphanedKey] = 0;
                }

                Assert.That(host.TryOpen(), Is.True,
                    "A new voyage with clean RC01 keys remains playable.");
                Assert.That(host.ActiveView, Is.Not.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LinSuFirstFlowShowsGuardedAtmosphereAndSettlesRestoreLivingOnce()
        {
            var root = new GameObject("RC01 host lin su first");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            RC01ChenYanHost host = null;
            RC01ChenYanHost duplicate = null;
            RC01TestFacts.ApproveIdentityRegistration(read, write, RC01ChenYanOutcome.RestoreLivingName);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);

                view.TalkLinSuButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("林素：").And.Contain("鞋底"));
                view.TalkQiuniangButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("绷着"));
                view.RestoreLivingButton.onClick.Invoke();
                view.ConfirmChenYanButton.onClick.Invoke();

                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC01ChenYanFacts.TryRead(read, out RC01ChenYanRecord? saved), Is.True);
                Assert.That(saved.Value.Atmosphere, Is.EqualTo(RC01TalkAtmosphere.GuardedWithQiuniang));
                Assert.That(saved.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.RestoreLivingName));

                duplicate = new RC01ChenYanHost(root.transform, () => true, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiuniangFirstFlowShowsCalmAtmosphereAndSettlesNewName()
        {
            var root = new GameObject("RC01 host qiuniang first");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            RC01ChenYanHost host = null;
            RC01TestFacts.ApproveIdentityRegistration(read, write, RC01ChenYanOutcome.IssueNewReturneeName, RC01Registrar.YiLei);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);

                view.TalkQiuniangButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("秋娘：").And.Contain("油纸包"));
                view.TalkLinSuButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("很平静"));
                view.NewReturneeNameButton.onClick.Invoke();
                view.ConfirmChenYanButton.onClick.Invoke();

                Assert.That(host.IsResolved, Is.True);
                Assert.That(RC01ChenYanFacts.TryRead(read, out RC01ChenYanRecord? saved), Is.True);
                Assert.That(saved.Value.Atmosphere, Is.EqualTo(RC01TalkAtmosphere.CalmWithLinSu));
                Assert.That(saved.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.IssueNewReturneeName));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeferredIdentityChangeReopensAndCompletesThroughTheHouseholdAndRegistrarChoices()
        {
            var root = new GameObject("RC01 deferred registration");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            string language = RpgUiLocalization.Language;
            RC01ChenYanHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new RC01ChenYanHost(root.transform, () => true, read,
                    (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var first = host.ActiveView;
                ReachTwoHomesTalk(first);
                first.TalkLinSuButton.onClick.Invoke();
                first.TalkQiuniangButton.onClick.Invoke();
                Assert.That(first.Session.Stage, Is.EqualTo(RC01InvestigationStage.RosterDecision));
                first.RestoreLivingButton.onClick.Invoke();
                Assert.That(first.Session.Stage, Is.EqualTo(RC01InvestigationStage.ChenYanConsent));
                first.ConfirmChenYanButton.onClick.Invoke();

                Assert.That(host.IsResolved, Is.False);
                Assert.That(first.Session.Stage, Is.EqualTo(RC01InvestigationStage.AwaitingRegistration));
                Assert.That(read(RC01ChenYanFacts.OutcomeKey), Is.Zero);
                Assert.That(first.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.LinSuConsent));
                Assert.That(first.Body.text, Does.Contain("林素"));
                // Lin Su answers for herself; Chen Yan's own nod was the
                // page before, so the button must not name him again.
                Assert.That(first.RegistrationAgreeButton.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("林素点头"));

                first.RegistrationDeferButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.True);

                var resumed = host.ActiveView;
                Assert.That(resumed.Session.Stage, Is.EqualTo(RC01InvestigationStage.AwaitingRegistration));
                Assert.That(resumed.Session.SelectedOutcome,
                    Is.EqualTo(RC01ChenYanOutcome.RestoreLivingName));
                Assert.That(resumed.Session.TalkOrder, Is.EqualTo(RC01TalkOrder.LinSuFirst));
                Assert.That(resumed.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.LinSuConsent));

                resumed.RegistrationAgreeButton.onClick.Invoke();
                Assert.That(resumed.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.QiuniangConsent));
                Assert.That(read(RC01ChenYanFacts.LinSuRestoreConsentKey), Is.EqualTo(1));
                Assert.That(resumed.RegistrationAgreeButton.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("秋娘点头"));
                resumed.RegistrationAgreeButton.onClick.Invoke();
                Assert.That(resumed.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.AuthorityApproval));
                Assert.That(read(RC01ChenYanFacts.QiuniangRestoreConsentKey), Is.EqualTo(1));
                resumed.RegistrarYiLeiButton.onClick.Invoke();
                Assert.That(resumed.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.Approved));
                Assert.That(read(RC01ChenYanFacts.AuthorityRestoreApprovalKey), Is.EqualTo((int)RC01Registrar.YiLei));

                resumed.RecheckRegistrationButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC01ChenYanFacts.TryRead(read, out RC01ChenYanRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.RestoreLivingName));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HouseholdRefusalRemainsFinalAndKeepsTheRosterEntryUnchanged()
        {
            var root = new GameObject("RC01 household refusal");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            string language = RpgUiLocalization.Language;
            RC01ChenYanHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new RC01ChenYanHost(root.transform, () => true, read,
                    (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);
                view.TalkLinSuButton.onClick.Invoke();
                view.TalkQiuniangButton.onClick.Invoke();
                view.NewReturneeNameButton.onClick.Invoke();
                view.ConfirmChenYanButton.onClick.Invoke();

                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.LinSuConsent));
                view.RegistrationDeclineButton.onClick.Invoke();
                Assert.That(view.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.Refused));
                Assert.That(view.Body.text, Does.Contain("没有同意"));
                Assert.That(read(RC01ChenYanFacts.LinSuNewNameConsentKey), Is.EqualTo(2));
                Assert.That(read(RC01ChenYanFacts.AuthorityNewNameApprovalKey), Is.Zero);
                Assert.That(read(RC01ChenYanFacts.OutcomeKey), Is.Zero);
                Assert.That(read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);

                view.RegistrationDeferButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.True);
                var resumed = host.ActiveView;
                Assert.That(resumed.CurrentRegistrationPrompt, Is.EqualTo(RC01RegistrationPrompt.Refused));
                Assert.That(resumed.RegistrationAgreeButton.gameObject.activeSelf, Is.False);
                Assert.That(resumed.RegistrationDeclineButton.gameObject.activeSelf, Is.False);
                Assert.That(resumed.RegistrationDeferButton.gameObject.activeSelf, Is.True);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSaveAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("RC01 host retry");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == RC01ChenYanFacts.OutcomeKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == RC01ChenYanFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);
                view.TalkLinSuButton.onClick.Invoke();
                view.TalkQiuniangButton.onClick.Invoke();

                view.KeepDeadButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmChenYanButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmChenYanButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.ConfirmChenYanButton.onClick.Invoke();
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
        public void LostFerryPresenceDuringFactReadStopsRosterSettlement()
        {
            AssertLostFerryPresenceDuringFactCallbackStopsRosterSettlement(false);
        }

        [Test]
        public void LostFerryPresenceDuringFactWriteStopsRosterSettlement()
        {
            AssertLostFerryPresenceDuringFactCallbackStopsRosterSettlement(true);
        }

        private void AssertLostFerryPresenceDuringFactCallbackStopsRosterSettlement(bool leaveDuringWrite)
        {
            var root = new GameObject("RC01 departure during roster settlement");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var read = Reader(values);
            var writes = new List<string>();
            bool atFerry = true;
            bool armed = false;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => atFerry, key =>
                {
                    int value = read(key);
                    if (armed && !leaveDuringWrite && key == RC01ChenYanFacts.ConfirmedKey)
                    {
                        armed = false;
                        atFerry = false;
                    }
                    return value;
                }, (key, value) =>
                {
                    writes.Add(key);
                    values[key] = value;
                    if (armed && leaveDuringWrite && key == RC01ChenYanFacts.PendingCluesMaskKey)
                    {
                        armed = false;
                        atFerry = false;
                    }
                });

                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);
                view.TalkLinSuButton.onClick.Invoke();
                view.TalkQiuniangButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.RosterDecision));

                view.KeepDeadButton.onClick.Invoke();
                armed = true;
                Assert.DoesNotThrow(() => view.ConfirmChenYanButton.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(writes.Count, Is.EqualTo(leaveDuringWrite ? 1 : 0));
                Assert.That(read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.ChenYanConsent));

                atFerry = true;
                if (leaveDuringWrite)
                {
                    Assert.That(writes[0], Is.EqualTo(RC01ChenYanFacts.PendingCluesMaskKey));
                    Assert.That(view.Session.SelectedOutcome,
                        Is.EqualTo(RC01ChenYanOutcome.KeepMarkedDead));
                    Assert.That(view.Session.TrySelectOutcome(RC01ChenYanOutcome.RestoreLivingName), Is.False);
                    Assert.That(writes.Count, Is.EqualTo(1));
                    Assert.That(host.IsResolved, Is.False);
                }
                view.ConfirmChenYanButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC01ChenYanFacts.TryRead(read, out RC01ChenYanRecord? saved), Is.True);
                Assert.That(saved.Value.Outcome, Is.EqualTo(RC01ChenYanOutcome.KeepMarkedDead));
                Assert.That(saved.Value.TalkOrder, Is.EqualTo(RC01TalkOrder.LinSuFirst));
                Assert.That(saved.Value.LinSuRegisterNoteRecorded, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangedArrivalDuringFactReadCannotSettleOldRoster()
        {
            var root = new GameObject("RC01 arrival changed during roster settlement");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var read = Reader(values);
            bool armed = false;
            int writes = 0;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, key =>
                {
                    int value = read(key);
                    if (armed && key == RC01ChenYanFacts.ConfirmedKey)
                    {
                        armed = false;
                        values[M05LandingFacts.ArrivalSequenceKey] =
                            read(M05LandingFacts.ArrivalSequenceKey) + 1;
                    }
                    return value;
                }, (key, value) => { writes++; values[key] = value; });

                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachTwoHomesTalk(view);
                view.TalkLinSuButton.onClick.Invoke();
                view.TalkQiuniangButton.onClick.Invoke();
                view.KeepDeadButton.onClick.Invoke();
                armed = true;
                view.ConfirmChenYanButton.onClick.Invoke();
                Assert.That(armed, Is.False);
                Assert.That(writes, Is.Zero);
                Assert.That(read(RC01ChenYanFacts.ConfirmedKey), Is.Zero);
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.ChenYanConsent));
                view.ConfirmChenYanButton.onClick.Invoke();
                Assert.That(writes, Is.Zero);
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
            var root = new GameObject("RC01 host guards");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool atFerry = true;
            RC01ChenYanHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new RC01ChenYanHost(root.transform, () => atFerry, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("WHITE REED FERRY"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                ReachTwoHomesTalk(view);
                view.TalkLinSuButton.onClick.Invoke();
                view.TalkQiuniangButton.onClick.Invoke();
                var keepBtn = view.KeepDeadButton;
                keepBtn.onClick.Invoke();
                var confirmBtn = view.ConfirmChenYanButton;

                atFerry = false;
                confirmBtn.onClick.Invoke();
                Assert.That(host.IsResolved, Is.False);

                atFerry = true;
                host.Dispose();
                confirmBtn.onClick.Invoke();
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

        [Test]
        public void FinishedChenYanChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("RC01 choice persistence");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            RC01ChenYanHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Pager, Is.Not.Null);

                // Stage 1: FerryClues (3 clue buttons).
                view.Pager.FinishAll();
                AssertControlVisible(view.WristScarButton);
                AssertControlVisible(view.DoughTuneButton);
                AssertControlVisible(view.ShrineTabletButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.WristScarButton);
                AssertControlVisible(view.DoughTuneButton);
                AssertControlVisible(view.ShrineTabletButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.WristScarButton);

                // Observing clues and advancing to TwoHomesTalk resets paging per passage.
                view.WristScarButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.DoughTuneButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.ShrineTabletButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.IdentityConfrontation));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.ConfrontButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(RC01InvestigationStage.TwoHomesTalk));
                Assert.That(view.Pager.PageIndex, Is.Zero);

                // Stage 3: TwoHomesTalk choices persist across locale & aspect changes.
                view.Pager.FinishAll();
                AssertControlVisible(view.TalkLinSuButton);
                AssertControlVisible(view.TalkQiuniangButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TalkLinSuButton);
                AssertControlVisible(view.TalkQiuniangButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TalkLinSuButton);
                AssertControlVisible(view.TalkQiuniangButton);
            }
            finally
            {
                host?.Dispose();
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
