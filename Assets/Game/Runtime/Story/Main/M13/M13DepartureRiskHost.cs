using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Who sits around the upturned crate before the final voyage (the M13
    /// companion scene), read once from facts earlier chapters confirmed.
    /// Read-only: nothing here writes. A fact counts only when its chapter's
    /// record is confirmed (each Facts class writes its confirmed key last,
    /// so an interrupted save leaves it at 0) and the value is in range;
    /// anything missing, torn or unknown counts as absent, so this scene
    /// never calls back someone the player's choices did not keep.
    /// Qi Que is always at the table. A rescue earlier is not presence
    /// (M13 script notes: "M07 获救不等于 M13 必然在场"), so Xiaoqi and
    /// Tao Ji are read from what the save already says about where they
    /// went after it, with no new field: there is no moment that asks them.
    /// - Xiaoqi: his only stated willingness is to follow his master
    ///   ("师傅去哪儿修水闸，我就去哪儿递扳手"), so he is here exactly when the
    ///   M07 record is confirmed (he always sails home on the player's
    ///   vessel) and Shen Li is.
    /// - Tao Ji: here when M07 brought her home aboard a boat (player or
    ///   receiver vessel) and she has not left on the road as a traveling
    ///   mender in ST-06 (M15FinalRollCallSession.ReadTaoJiAway).
    /// </summary>
    public readonly struct M13CompanionPresence
    {
        public M13CompanionPresence(bool shenLiPresent, bool oulinPresent,
            M09RuiyaOutcome? ruiyaOutcome, bool xiaoqiPresent = false, bool taoJiPresent = false,
            bool qiQueLoanCalledIn = false)
        {
            ShenLiPresent = shenLiPresent;
            OulinPresent = oulinPresent;
            RuiyaOutcome = ruiyaOutcome;
            XiaoqiPresent = xiaoqiPresent && shenLiPresent;
            TaoJiPresent = taoJiPresent;
            QiQueLoanCalledIn = qiQueLoanCalledIn;
        }

        /// <summary>Qi Que has the harbor office's demand under her roster (M09QiQueLoan).</summary>
        public bool QiQueLoanCalledIn { get; }
        /// <summary>Xiaoqi is at the shed: he follows Shen Li, who is here.</summary>
        public bool XiaoqiPresent { get; }
        /// <summary>Tao Ji came home aboard a boat and has not left on the road.</summary>
        public bool TaoJiPresent { get; }

        /// <summary>Shen Li still sails with you (confirmed M12 record).</summary>
        public bool ShenLiPresent { get; }
        /// <summary>Oulin joined the extraction (confirmed M11 record).</summary>
        public bool OulinPresent { get; }
        /// <summary>
        /// Ruiya's outcome as settled at the M09 east-shore crossing, or
        /// Deferred when the confirmed table exists and the crossing never
        /// settled her; null when the M09 table is missing, torn or corrupt.
        /// </summary>
        public M09RuiyaOutcome? RuiyaOutcome { get; }
        public bool RuiyaRescued => RuiyaOutcome == M09RuiyaOutcome.Rescued;

        /// <summary>Only Qi Que at the table.</summary>
        public static M13CompanionPresence QiQueOnly => default;

        public static M13CompanionPresence Read(Func<string, int> getInt)
        {
            if (getInt == null)
                return QiQueOnly;
            bool m07 = M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? extraction) &&
                extraction.HasValue;
            return new M13CompanionPresence(
                ConfirmedFlag(getInt, M12BridgeTruthFacts.ConfirmedKey,
                    M12BridgeTruthFacts.ShenLiParticipatingKey),
                ConfirmedFlag(getInt, M11ReverseRescueFacts.ConfirmedKey,
                    M11ReverseRescueFacts.OulinJoinedKey),
                ConfirmedRuiya(getInt),
                xiaoqiPresent: m07,
                taoJiPresent: m07 && TaoJiCameHomeAboard(extraction.Value) &&
                    !M15FinalRollCallSession.ReadTaoJiAway(getInt),
                qiQueLoanCalledIn: M09QiQueLoan.CalledIn(getInt));
        }

        private static bool TaoJiCameHomeAboard(M07ExtractionRecord extraction) =>
            extraction.TaoJiRescued &&
            (extraction.TaoJiVesselAssignment == M07TaoJiVesselAssignment.PlayerVessel ||
             extraction.TaoJiVesselAssignment == M07TaoJiVesselAssignment.ReceiverVessel);

        private static bool ConfirmedFlag(Func<string, int> getInt,
            string confirmedKey, string flagKey)
        {
            return getInt(confirmedKey) == 1 && getInt(flagKey) == 1;
        }

        // Read-only: the M09 facts own the split table/crossing schema,
        // the legacy record that signed Ruiya into the table, and the
        // Deferred default for a crossing that never settled her.
        private static M09RuiyaOutcome? ConfirmedRuiya(Func<string, int> getInt)
        {
            return M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(getInt);
        }
    }

    /// <summary>
    /// Scene-callable M13 approach route and A Yuan risk-consent host.
    /// Enforces live fleet-briefing readiness, live safety-prep revalidation
    /// at commit time, monotonic M05 arrival identity, and clean
    /// M13DepartureRiskFacts state (blocking torn/partial saves and orphaned
    /// downstream Act-3 facts) before opening M13DepartureRiskView.
    /// </summary>
    public sealed class M13DepartureRiskHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> fleetBriefingReady;
        private readonly Func<bool> initialSafetyPrepComplete;
        private readonly Func<bool> canDepartNow;
        private readonly Func<bool> walkThroughPreparations;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M13DepartureRiskSession session;
        private M13DepartureRiskView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool opening;

        public M13DepartureRiskSession Session => session;
        public M13DepartureRiskView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsDeparted =>
            M13DepartureRiskFacts.TryReadDeparture(getInt, out M13DepartureRecord? saved) &&
            saved.HasValue;

        public M13DepartureRiskHost(
            Transform parent,
            Func<bool> fleetBriefingReady,
            Func<bool> initialSafetyPrepComplete,
            Func<bool> canDepartNow,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<bool> walkThroughPreparations = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            // The scene's own walk through the six preparations at the chart
            // table, run when the player presses "check the six preparations".
            // It only produces scene evidence; the live read below decides.
            this.walkThroughPreparations = walkThroughPreparations;
            this.fleetBriefingReady = fleetBriefingReady ??
                throw new ArgumentNullException(nameof(fleetBriefingReady));
            this.initialSafetyPrepComplete = initialSafetyPrepComplete ??
                throw new ArgumentNullException(nameof(initialSafetyPrepComplete));
            this.canDepartNow = canDepartNow ??
                throw new ArgumentNullException(nameof(canDepartNow));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (disposed || parent == null || opening)
                return false;
            opening = true;
            try
            {
                return TryOpenCore();
            }
            finally
            {
                opening = false;
            }
        }

        private bool TryOpenCore()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }

            if (disposed || parent == null || activeView != null)
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 || !fleetBriefingReady() ||
                HasAnyPersistedFacts() ||
                M13DepartureRiskFacts.HasOrphanedDownstreamFacts(getInt))
                return false;

            bool safetyPrep = initialSafetyPrepComplete();
            // Read-only: who the player's earlier choices kept at the table.
            M13CompanionPresence companions = M13CompanionPresence.Read(getInt);
            M13PreparationTable? preparations = M13PreparationTable.Read(getInt);
            if (disposed || parent == null ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            session = new M13DepartureRiskSession(safetyPrep);
            openedArrivalSequence = arrivalSequence;
            activeView = new M13DepartureRiskView(
                parent, session, HandleDepartureRequested, companions,
                TryVerifySafetyPreparation, preparations, TryDeliverQiQueWarning);
            return true;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(M13DepartureRiskFacts.DepartureConfirmedKey) != 0 ||
                getInt(M13DepartureRiskFacts.RouteKey) != 0 ||
                getInt(M13DepartureRiskFacts.SafetyPrepKey) != 0 ||
                getInt(M13DepartureRiskFacts.QiWarningKey) != 0 ||
                getInt(M13DepartureRiskFacts.RiskConsentKey) != 0 ||
                getInt(M13DepartureRiskFacts.ThreeBellSignalKey) != 0 ||
                getInt(M13DepartureRiskFacts.AyuanOutcomeKey) != 0;
        }

        public bool TryDeliverQiQueWarning()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }

            var warningView = activeView;
            var warningSession = session;
            int? arrivalSequence = openedArrivalSequence;
            if (!IsCurrentOwner(warningView, warningSession) ||
                warningSession.IsDeparted || warningSession.QiQueWarningGiven ||
                !arrivalSequence.HasValue ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(warningView, warningSession) ||
                warningSession.IsDeparted || warningSession.QiQueWarningGiven)
                return false;

            warningSession.DeliverQiQueWarning();
            warningView.Refresh();
            return true;
        }

        public bool TryVerifySafetyPreparation()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }

            var verifyingView = activeView;
            var verifyingSession = session;
            int? arrivalSequence = openedArrivalSequence;
            if (!IsCurrentOwner(verifyingView, verifyingSession) ||
                verifyingSession.IsDeparted || !arrivalSequence.HasValue)
                return false;

            walkThroughPreparations?.Invoke();
            if (!IsCurrentOwner(verifyingView, verifyingSession) ||
                verifyingSession.IsDeparted ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value)
                return false;

            // This delegate reads the actual six-preparation state, not a
            // player-selected local flag. Recheck ownership after every live read.
            bool livePreparationComplete = initialSafetyPrepComplete();
            if (!IsCurrentOwner(verifyingView, verifyingSession) ||
                verifyingSession.IsDeparted ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(verifyingView, verifyingSession))
                return false;

            bool confirmed = verifyingSession.TryConfirmSafetyPreparation(livePreparationComplete);
            if (IsCurrentOwner(verifyingView, verifyingSession))
                verifyingView.Refresh();
            return confirmed;
        }

        private void HandleDepartureRequested(M13ApproachRoute route)
        {
            var departingView = activeView;
            var departingSession = session;
            int? arrivalSequence = openedArrivalSequence;
            if (!IsCurrentOwner(departingView, departingSession) ||
                !arrivalSequence.HasValue || !fleetBriefingReady() ||
                !IsCurrentOwner(departingView, departingSession) || !canDepartNow() ||
                !IsCurrentOwner(departingView, departingSession))
                return;

            bool liveSafetyPrepComplete = initialSafetyPrepComplete();
            if (!IsCurrentOwner(departingView, departingSession) ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(departingView, departingSession) ||
                liveSafetyPrepComplete != departingSession.SafetyPreparationComplete)
                return;

            bool StillOwnsDeparture()
            {
                if (!IsCurrentOwner(departingView, departingSession) ||
                    openedArrivalSequence != arrivalSequence)
                    return false;

                int currentArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
                return IsCurrentOwner(departingView, departingSession) &&
                    openedArrivalSequence == arrivalSequence &&
                    currentArrival == arrivalSequence.Value;
            }

            if (!M13DepartureRiskFacts.TryReadDeparture(
                    getInt, out _) ||
                !StillOwnsDeparture())
                return;

            // Stop immediately if a persistence callback retires the panel or
            // changes voyages. A private exception also prevents the session
            // from marking a partially written departure as confirmed.
            void WriteWhileCurrent(string key, int value)
            {
                if (!StillOwnsDeparture())
                    throw new DepartureRetiredException();

                setInt(key, value);

                if (!StillOwnsDeparture())
                    throw new DepartureRetiredException();
            }

            // The session handles a lost acknowledgement without duplicate
            // writes, and verifies every saved departure fact, not just route.
            try
            {
                if (!departingSession.TryConfirmDeparture(route, getInt, WriteWhileCurrent))
                    return;
            }
            catch (DepartureRetiredException)
            {
                return;
            }

            if (!M13DepartureRiskFacts.TryReadDeparture(
                    getInt, out M13DepartureRecord? persisted) ||
                !persisted.HasValue ||
                !departingSession.MatchesConfirmedDeparture(persisted.Value) ||
                !StillOwnsDeparture())
                return;

            // A successful write may retire this panel synchronously.
            // Never close a replacement or dereference a retired owner.
            departingView.Dispose();
            if (ReferenceEquals(activeView, departingView))
            {
                activeView = null;
                openedArrivalSequence = null;
            }
        }

        private sealed class DepartureRetiredException : Exception { }

        private bool IsCurrentOwner(M13DepartureRiskView expectedView,
            M13DepartureRiskSession expectedSession)
        {
            return !disposed && parent != null && expectedView != null &&
                !expectedView.IsDisposed && ReferenceEquals(activeView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }
    }
}
