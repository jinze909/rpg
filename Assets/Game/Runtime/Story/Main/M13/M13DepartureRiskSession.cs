using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Authoritative M13 departure readiness & A Yuan risk-consent controller.
    /// Blocks Route B/C departure when safety preparation is incomplete and no
    /// separate high-risk consent has been given after Qi Que's warning, and
    /// ensures combat retries never alter A Yuan's settled M14 fate.
    /// </summary>
    public sealed class M13DepartureRiskSession
    {
        public bool SafetyPreparationComplete { get; private set; }
        public bool QiQueWarningGiven { get; private set; }
        public bool ExplicitHighRiskConsent { get; private set; }
        public bool ThreeBellReverseSignalAgreed { get; private set; }
        public M13ApproachRoute? ConfirmedRoute { get; private set; }
        public bool IsDeparted => ConfirmedRoute.HasValue;
        private bool committing;

        public M13DepartureRiskSession(bool safetyPreparationComplete = false)
        {
            SafetyPreparationComplete = safetyPreparationComplete;
        }

        // Only the host may pass a live read of the six preparation facts.
        // A button press alone is never evidence that preparation is complete.
        public bool TryConfirmSafetyPreparation(bool livePreparationComplete)
        {
            if (committing || IsDeparted || !livePreparationComplete ||
                SafetyPreparationComplete)
                return false;

            SafetyPreparationComplete = true;
            // Once safety prep is complete, high-risk consent is no longer active.
            ExplicitHighRiskConsent = false;
            return true;
        }

        public void AgreeThreeBellReverseSignal()
        {
            if (committing || IsDeparted) return;
            ThreeBellReverseSignalAgreed = true;
        }

        public void DeliverQiQueWarning()
        {
            if (committing || IsDeparted) return;
            QiQueWarningGiven = true;
        }

        public bool TryAcceptHighRiskConsent()
        {
            if (committing || IsDeparted || SafetyPreparationComplete || !QiQueWarningGiven)
                return false;
            ExplicitHighRiskConsent = true;
            return true;
        }

        public bool CanConfirmDeparture(M13ApproachRoute route)
        {
            if (committing || IsDeparted)
                return false;
            return M13DepartureRiskFacts.IsValidDeparture(BuildRecord(route));
        }

        public bool TryConfirmDeparture(
            M13ApproachRoute route,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanConfirmDeparture(route))
                return false;

            committing = true;
            try
            {
                var record = BuildRecord(route);
                if (!M13DepartureRiskFacts.TryReadDeparture(getInt, out var existing))
                    return false;

                // A lost acknowledgement may be recovered only for the exact
                // original route AND all safety/consent facts.
                if (existing.HasValue)
                {
                    if (!Matches(record, existing.Value))
                        return false;
                }
                else if (!M13DepartureRiskFacts.TryRecordDeparture(record, getInt, setInt))
                {
                    return false;
                }

                if (!M13DepartureRiskFacts.TryReadDeparture(getInt, out var persisted) ||
                    !persisted.HasValue || !Matches(record, persisted.Value))
                    return false;

                ConfirmedRoute = persisted.Value.Route;
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        internal bool MatchesConfirmedDeparture(M13DepartureRecord record) =>
            IsDeparted && Matches(BuildRecord(ConfirmedRoute.Value), record);

        private static bool Matches(M13DepartureRecord expected, M13DepartureRecord actual) =>
            expected.Route == actual.Route &&
            expected.SafetyPreparationComplete == actual.SafetyPreparationComplete &&
            expected.QiQueWarningGiven == actual.QiQueWarningGiven &&
            expected.ExplicitHighRiskConsent == actual.ExplicitHighRiskConsent &&
            expected.ThreeBellReverseSignalAgreed == actual.ThreeBellReverseSignalAgreed;

        private M13DepartureRecord BuildRecord(M13ApproachRoute route)
        {
            return new M13DepartureRecord(
                route,
                SafetyPreparationComplete,
                QiQueWarningGiven,
                ExplicitHighRiskConsent,
                ThreeBellReverseSignalAgreed);
        }
    }
}
