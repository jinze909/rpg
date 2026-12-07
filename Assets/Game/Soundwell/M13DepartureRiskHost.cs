using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Who sits around the upturned crate before the final voyage (the M13
    /// companion scene), read once from facts earlier chapters confirmed.
    /// Read-only: nothing here writes. A fact counts only when its chapter's
    /// record is confirmed (each Facts class writes its confirmed key last,
    /// so an interrupted save leaves it at 0) and the value is in range;
    /// anything missing, torn or unknown counts as absent, so this scene
    /// never calls back someone the player's choices did not keep.
    /// Qi Que is always at the table. Xiaoqi and Tao Ji have no fact that
    /// they are willing and actually here (a rescue earlier is not
    /// presence, per the M13 script notes), so neither is written in.
    /// </summary>
    public readonly struct M13CompanionPresence
    {
        public M13CompanionPresence(bool shenLiPresent, bool oulinPresent,
            M09RuiyaOutcome? ruiyaOutcome)
        {
            ShenLiPresent = shenLiPresent;
            OulinPresent = oulinPresent;
            RuiyaOutcome = ruiyaOutcome;
        }

        /// <summary>Shen Li still sails with you (confirmed M12 record).</summary>
        public bool ShenLiPresent { get; }
        /// <summary>Oulin joined the extraction (confirmed M11 record).</summary>
        public bool OulinPresent { get; }
        /// <summary>Ruiya's outcome from the confirmed M09 table; null when unknown.</summary>
        public M09RuiyaOutcome? RuiyaOutcome { get; }
        public bool RuiyaRescued => RuiyaOutcome == M09RuiyaOutcome.Rescued;

        /// <summary>Only Qi Que at the table.</summary>
        public static M13CompanionPresence QiQueOnly => default;

        public static M13CompanionPresence Read(Func<string, int> getInt)
        {
            if (getInt == null)
                return QiQueOnly;
            return new M13CompanionPresence(
                ConfirmedFlag(getInt, M12BridgeTruthFacts.ConfirmedKey,
                    M12BridgeTruthFacts.ShenLiParticipatingKey),
                ConfirmedFlag(getInt, M11ReverseRescueFacts.ConfirmedKey,
                    M11ReverseRescueFacts.OulinJoinedKey),
                ConfirmedRuiya(getInt));
        }

        private static bool ConfirmedFlag(Func<string, int> getInt,
            string confirmedKey, string flagKey)
        {
            return getInt(confirmedKey) == 1 && getInt(flagKey) == 1;
        }

        private static M09RuiyaOutcome? ConfirmedRuiya(Func<string, int> getInt)
        {
            if (getInt(M09BerthTableFacts.ConfirmedKey) != 1)
                return null;
            int raw = getInt(M09BerthTableFacts.RuiyaOutcomeKey);
            return Enum.IsDefined(typeof(M09RuiyaOutcome), raw)
                ? (M09RuiyaOutcome?)(M09RuiyaOutcome)raw
                : null;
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
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M13DepartureRiskSession session;
        private M13DepartureRiskView activeView;
        private int? openedArrivalSequence;
        private bool openedSafetyPrepComplete;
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
            Action<string, int> setInt)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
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
            if (disposed || parent == null ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            session = new M13DepartureRiskSession(safetyPrep);
            openedArrivalSequence = arrivalSequence;
            openedSafetyPrepComplete = safetyPrep;
            activeView = new M13DepartureRiskView(
                parent, session, HandleDepartureRequested, companions);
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

        private void HandleDepartureRequested(M13ApproachRoute route)
        {
            var departingView = activeView;
            var departingSession = session;
            int? arrivalSequence = openedArrivalSequence;
            bool safetyPrep = openedSafetyPrepComplete;
            if (!IsCurrentOwner(departingView, departingSession) ||
                !arrivalSequence.HasValue || !fleetBriefingReady() || !canDepartNow() ||
                initialSafetyPrepComplete() != safetyPrep ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(departingView, departingSession))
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
                    getInt, out M13DepartureRecord? existing) ||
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

            // Handle a write that succeeded before a lost acknowledgement
            // without issuing duplicate writes.
            if (existing.HasValue)
            {
                if (existing.Value.Route != route)
                    return;
            }
            else
            {
                try
                {
                    if (!departingSession.TryConfirmDeparture(route, getInt, WriteWhileCurrent))
                        return;
                }
                catch (DepartureRetiredException)
                {
                    return;
                }
            }

            if (!M13DepartureRiskFacts.TryReadDeparture(
                    getInt, out M13DepartureRecord? persisted) ||
                !persisted.HasValue ||
                persisted.Value.Route != route ||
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
