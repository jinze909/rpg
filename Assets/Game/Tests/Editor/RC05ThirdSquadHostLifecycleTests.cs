using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RC05ThirdSquadHostLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedM08RosterCasesAvailable(Dictionary<string, int> values)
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

        [Test]
        public void ExternalViewDisposalClearsActiveViewAndAllowsCleanReopen()
        {
            var root = new GameObject("RC05 lifecycle external dispose");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC05ThirdSquadHost host = null;
            try
            {
                host = new RC05ThirdSquadHost(
                    root.transform, () => true, () => false, () => true,
                    () => true, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);
                Assert.That(firstView.IsDisposed, Is.False);

                firstView.Dispose();
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(firstView));
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedCanvasMarksViewDisposedAndAllowsHostReopen()
        {
            var root = new GameObject("RC05 lifecycle destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC05ThirdSquadHost host = null;
            try
            {
                host = new RC05ThirdSquadHost(
                    root.transform, () => true, () => false, () => true,
                    () => true, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                UnityEngine.Object.DestroyImmediate(firstView.Panel.parent.gameObject);
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(firstView));
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static RC05ThirdSquadView OpenDecision(RC05ThirdSquadHost host)
        {
            Assert.That(host.TryOpen(), Is.True);
            var view = host.ActiveView;
            view.ObserveRollCallButton.onClick.Invoke();
            view.DeliverSaltGrainButton.onClick.Invoke();
            view.ProceedTalksButton.onClick.Invoke();
            // The morning standoff: hear them out (no fight).
            view.ProceedTalksButton.onClick.Invoke();
            Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
            Assert.That(view.CivilianPardonButton.interactable, Is.True);
            return view;
        }

        [Test]
        public void ResolutionArrivalReadCanRetireHostWithoutThrowingOrWriting()
        {
            var root = new GameObject("RC05 retired during resolution arrival read");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> raw = Reader(values);
            RC05ThirdSquadHost host = null;
            bool armed = false;
            int writes = 0;
            try
            {
                host = new RC05ThirdSquadHost(root.transform, () => true, () => false,
                    () => true, () => false, () => false, () => false,
                    key =>
                    {
                        int value = raw(key);
                        if (armed && key == M05LandingFacts.ArrivalSequenceKey)
                        {
                            armed = false;
                            host.Dispose();
                        }
                        return value;
                    }, (key, value) => { writes++; values[key] = value; });
                var view = OpenDecision(host);

                armed = true;
                Assert.DoesNotThrow(() => view.CivilianPardonButton.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(writes, Is.Zero);
                Assert.That(raw(RC05ThirdSquadFacts.ConfirmedKey), Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithdrawalDuringMillEvidenceLeavesReplacementDecisionUnsubmitted()
        {
            var root = new GameObject("RC05 replacement during mill evidence");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> raw = Reader(values);
            RC05ThirdSquadHost host = null;
            RC05ThirdSquadView original = null;
            RC05ThirdSquadView replacement = null;
            bool armed = false;
            int writes = 0;
            try
            {
                host = new RC05ThirdSquadHost(root.transform, () => true, () => false,
                    () =>
                    {
                        if (armed)
                        {
                            armed = false;
                            original.Dispose();
                            replacement = OpenDecision(host);
                        }
                        return true;
                    }, () => false, () => false, () => false, raw,
                    (key, value) => { writes++; values[key] = value; });
                original = OpenDecision(host);

                armed = true;
                Assert.DoesNotThrow(() => original.CivilianPardonButton.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(replacement, Is.Not.Null.And.Not.SameAs(original));
                Assert.That(host.ActiveView, Is.SameAs(replacement));
                Assert.That(writes, Is.Zero);
                Assert.That(raw(RC05ThirdSquadFacts.ConfirmedKey), Is.Zero);

                replacement.CivilianPardonButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_MillRead()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("mill-read");
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_Boat()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("boat");
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_Stone()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("stone");
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_Roster()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("roster");
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_Testimony()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("testimony");
        }

        [Test]
        public void SettlementRequiresLiveProofAcrossFactCallbacks_Skirmish()
        {
            SettlementRequiresLiveProofAcrossFactCallbacks("skirmish");
        }

        private void SettlementRequiresLiveProofAcrossFactCallbacks(string proof)
        {
            var root = new GameObject("RC05 live proof during settlement");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> raw = Reader(values);
            bool mill = true, boat = true, stone = true, roster = true, testimony = true;
            bool skirmish = false, armed = false;
            int writes = 0;
            RC05ThirdSquadHost host = null;

            void Withdraw()
            {
                armed = false;
                switch (proof)
                {
                    case "mill-read": mill = false; break;
                    case "boat": boat = false; break;
                    case "stone": stone = false; break;
                    case "roster": roster = false; break;
                    case "testimony": testimony = false; break;
                    case "skirmish": skirmish = true; break;
                }
            }

            try
            {
                host = new RC05ThirdSquadHost(root.transform, () => mill, () => stone,
                    () => boat, () => roster, () => testimony, () => skirmish,
                    key =>
                    {
                        int value = raw(key);
                        if (armed && proof == "mill-read" && key == RC05ThirdSquadFacts.ConfirmedKey)
                            Withdraw();
                        return value;
                    },
                    (key, value) =>
                    {
                        writes++;
                        values[key] = value;
                        if (armed && proof != "mill-read" && key == RC05ThirdSquadFacts.PendingSignatureKey)
                            Withdraw();
                    });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ObserveRollCallButton.onClick.Invoke();
                view.DeliverSaltGrainButton.onClick.Invoke();
                view.MentionStoneButton.onClick.Invoke();
                view.VerifyZhengYuanButton.onClick.Invoke();
                view.ProceedTalksButton.onClick.Invoke();
                // The morning standoff: hear them out (no fight).
                view.ProceedTalksButton.onClick.Invoke();
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(host.Session.OldWomanStoneMentioned, Is.True);
                Assert.That(host.Session.RealZhengYuanVerified, Is.True);

                armed = true;
                Assert.DoesNotThrow(() => view.CivilianPardonButton.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(raw(RC05ThirdSquadFacts.ConfirmedKey), Is.Zero);
                Assert.That(raw(RC05ThirdSquadFacts.ResolutionKey), Is.Zero);
                Assert.That(writes, Is.EqualTo(proof == "mill-read" ? 0 : 1));

                mill = boat = stone = roster = testimony = true;
                skirmish = false;
                if (proof != "mill-read")
                {
                    int pending = raw(RC05ThirdSquadFacts.PendingSignatureKey);
                    Assert.That(pending, Is.Not.Zero);
                    view.EnlistLuJunButton.onClick.Invoke();
                    Assert.That(raw(RC05ThirdSquadFacts.PendingSignatureKey), Is.EqualTo(pending));
                    Assert.That(raw(RC05ThirdSquadFacts.ConfirmedKey), Is.Zero);
                    Assert.That(writes, Is.EqualTo(1));
                }

                view.CivilianPardonButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(raw(RC05ThirdSquadFacts.ResolutionKey), Is.EqualTo((int)RC05Resolution.CivilianPardon));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentFailsClosedWithoutThrowingOnTryOpen()
        {
            var root = new GameObject("RC05 lifecycle destroyed parent");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC05ThirdSquadHost host = null;
            try
            {
                host = new RC05ThirdSquadHost(
                    root.transform, () => true, () => false, () => true,
                    () => true, () => true, () => false, read, write);
                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                bool opened = false;
                Assert.DoesNotThrow(() => opened = host.TryOpen());
                Assert.That(opened, Is.False);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
