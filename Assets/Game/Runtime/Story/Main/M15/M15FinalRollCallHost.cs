using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M15 memorial roll-call and stele inscription host.
    /// Enforces live ceremony readiness, monotonic M05 arrival identity, and
    /// clean M15FinalRollCallFacts state (blocking torn/partial saves and
    /// orphaned downstream Act-3 facts) before opening M15FinalRollCallView.
    /// </summary>
    public sealed class M15FinalRollCallHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> ceremonyReady;
        private readonly Func<bool> bridgeTruthSealed;
        private readonly Func<int> consentedVerifiedNamesCount;
        private readonly Func<string> xiaoqiCustomName;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly Func<M15DocksideParts> docksideSeen;
        private M15FinalRollCallSession session;
        private M15FinalRollCallView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool opening;

        public M15FinalRollCallSession Session => session;
        public M15FinalRollCallView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsCompleted =>
            M15FinalRollCallFacts.TryRead(getInt, out M15FinalRollCallRecord? saved) &&
            saved.HasValue;
        public bool ShowZhonglingStoneOnMonument =>
            ST04EchoValleyFacts.TryRead(getInt, out ST04EchoValleyOutcome? st04) &&
            st04.HasValue &&
            st04.Value.ShowZhonglingStoneOnM15Monument;

        public M15FinalRollCallHost(
            Transform parent,
            Func<bool> ceremonyReady,
            Func<bool> bridgeTruthSealed,
            Func<int> consentedVerifiedNamesCount,
            Func<string> xiaoqiCustomName,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<M15DocksideParts> docksideSeen = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.ceremonyReady = ceremonyReady ??
                throw new ArgumentNullException(nameof(ceremonyReady));
            this.bridgeTruthSealed = bridgeTruthSealed ??
                throw new ArgumentNullException(nameof(bridgeTruthSealed));
            this.consentedVerifiedNamesCount = consentedVerifiedNamesCount ??
                throw new ArgumentNullException(nameof(consentedVerifiedNamesCount));
            this.xiaoqiCustomName = xiaoqiCustomName;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.docksideSeen = docksideSeen;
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
            if (arrivalSequence < 0 || !ceremonyReady() ||
                HasAnyPersistedFacts() ||
                M15FinalRollCallFacts.HasOrphanedDownstreamFacts(getInt))
                return false;

            int consentedCount = consentedVerifiedNamesCount();
            if (consentedCount < 0)
                return false;

            bool sealedTruth = bridgeTruthSealed();
            string customName = xiaoqiCustomName?.Invoke();
            bool showStone = ShowZhonglingStoneOnMonument;
            int taoJiEarlierAnswers = M15FinalRollCallSession.CountTaoJiEarlierAnswers(getInt);
            M12TruthDisclosure? truthDisclosure = M15FinalRollCallSession.ReadTruthDisclosure(getInt);
            RC05ThirdSquadRecord? thirdSquad = M15FinalRollCallSession.ReadThirdSquad(getInt);
            M07ExtractionRecord? m07Record =
                M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) ? m07 : null;
            if (getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            session = new M15FinalRollCallSession(
                sealedTruth, consentedCount, customName, taoJiEarlierAnswers, truthDisclosure,
                M16AfternoonArrival.ShenLiStillAround(getInt),
                M15FinalRollCallSession.ReadAnsweredOnThirdCallAtM00(getInt),
                thirdSquad?.Resolution,
                thirdSquad.HasValue && thirdSquad.Value.RealZhengYuanVerified,
                M15FinalRollCallSession.ReadAyuanOutcome(getInt),
                M13CompanionPresence.Read(getInt).OulinPresent,
                M15FinalRollCallSession.ReadFalseReportPublic(getInt),
                M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(getInt),
                m07Record?.YidaChoice,
                m07Record?.LiangChoice,
                M15FinalRollCallSession.ReadDingYueResolution(getInt),
                M15FinalRollCallSession.ReadChenYanOutcome(getInt),
                M15FinalRollCallSession.ReadShiLengResolution(getInt),
                M15FinalRollCallSession.ReadTaoJiAway(getInt),
                M15FinalRollCallSession.ReadBorderForce(getInt),
                m07Record?.RouteCosts ?? M07RouteCostFlags.None,
                M15FinalRollCallSession.ReadHiredBoatPaid(getInt),
                M15FinalRollCallSession.ReadLiangFishArrived(getInt),
                M09WaitingList.LanRuoCameOver(getInt),
                docksideSeen?.Invoke() ?? M15DocksideParts.None);
            openedArrivalSequence = arrivalSequence;
            activeView = new M15FinalRollCallView(
                parent, session, HandleRollCallSubmitted, showStone, HandleEndingDismissed);
            return true;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(M15FinalRollCallFacts.ConfirmedKey) != 0 ||
                getInt(M15FinalRollCallFacts.ReaderKey) != 0 ||
                getInt(M15FinalRollCallFacts.IdentityResponseKey) != 0 ||
                getInt(M15FinalRollCallFacts.PensionClosureKey) != 0 ||
                getInt(M15FinalRollCallFacts.SteleInscriptionKey) != 0 ||
                getInt(M15FinalRollCallFacts.ConsentedNamesCountKey) != 0 ||
                getInt(M15FinalRollCallFacts.XiaoqiByNumberKey) != 0;
        }

        private bool LiveCeremonyEvidenceMatchesSession(M15FinalRollCallSession expectedSession)
        {
            if (expectedSession == null ||
                bridgeTruthSealed() != expectedSession.BridgeTruthSealed ||
                consentedVerifiedNamesCount() != expectedSession.ConsentedVerifiedNamesCount)
                return false;

            // The name may change after the page opened. Compare the same
            // trimmed representation used by the roll-call session.
            string currentName = xiaoqiCustomName?.Invoke();
            currentName = string.IsNullOrWhiteSpace(currentName)
                ? null : currentName.Trim();
            return string.Equals(currentName, expectedSession.XiaoqiCustomName,
                StringComparison.Ordinal);
        }

        private static bool MatchesPersistedRollCall(
            M15FinalRollCallRecord saved,
            M15FinalRollCallSession current,
            M15RollCallReader reader,
            M15FinalIdentityResponse identityResponse,
            M15SteleInscription steleInscription)
        {
            M15PensionClosure pension =
                identityResponse == M15FinalIdentityResponse.PublicTrueName
                    ? M15PensionClosure.StoppedAndReconciled
                    : M15PensionClosure.UnchangedOrPrivate;
            return saved.Reader == reader &&
                saved.IdentityResponse == identityResponse &&
                saved.PensionClosure == pension &&
                saved.SteleInscription == steleInscription &&
                saved.ConsentedVerifiedNamesCount == current.ConsentedVerifiedNamesCount &&
                saved.XiaoqiCalledByNumberSeventyTwo == !current.XiaoqiHasCustomName;
        }

        private void HandleRollCallSubmitted(
            M15RollCallReader reader,
            M15FinalIdentityResponse identityResponse,
            M15SteleInscription steleInscription)
        {
            // Live ceremony callbacks can retire or replace the submitting view.
            var submittingView = activeView;
            var submittingSession = session;
            int? arrivalSequence = openedArrivalSequence;
            if (!IsCurrentOwner(submittingView, submittingSession) ||
                !arrivalSequence.HasValue || !ceremonyReady() ||
                !IsCurrentOwner(submittingView, submittingSession) ||
                !LiveCeremonyEvidenceMatchesSession(submittingSession) ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(submittingView, submittingSession))
                return;

            if (!M15FinalRollCallFacts.TryRead(
                    getInt, out M15FinalRollCallRecord? existing) ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(submittingView, submittingSession))
                return;

            bool StillOwnsSettlement()
            {
                if (!IsCurrentOwner(submittingView, submittingSession) ||
                    openedArrivalSequence != arrivalSequence)
                    return false;
                int currentArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
                return IsCurrentOwner(submittingView, submittingSession) &&
                    openedArrivalSequence == arrivalSequence &&
                    currentArrival == arrivalSequence.Value;
            }

            // Abort the session's synchronous commit, not merely its later
            // writes, so an interrupted ceremony cannot mark itself completed.
            void WriteWhileCurrent(string key, int value)
            {
                if (!StillOwnsSettlement())
                    throw new SettlementRetiredException();
                // Payload writes may synchronously change the live ceremony.
                // Revalidate the authority before publishing the final marker;
                // partial payloads remain retryable by the original session.
                if (key == M15FinalRollCallFacts.ConfirmedKey &&
                    (!ceremonyReady() ||
                     !LiveCeremonyEvidenceMatchesSession(submittingSession) ||
                     !StillOwnsSettlement()))
                    throw new SettlementRetiredException();
                setInt(key, value);
                if (!StillOwnsSettlement())
                    throw new SettlementRetiredException();
            }

            // A write can succeed before its acknowledgement is lost. Such a
            // commit-then-throw retry must acknowledge the *entire* previously
            // saved outcome, not just the three UI buttons, and must never
            // write again: the session only reads the matching record back,
            // so the view still reaches Completed and shows the ending.
            if (existing.HasValue &&
                !MatchesPersistedRollCall(
                    existing.Value, submittingSession, reader, identityResponse, steleInscription))
                return;

            Action<string, int> writer = existing.HasValue
                ? (Action<string, int>)((_, __) => throw new SettlementRetiredException())
                : WriteWhileCurrent;
            try
            {
                if (!submittingSession.IsCompleted &&
                    !submittingSession.TryCompleteRollCall(
                        reader, identityResponse, steleInscription, getInt, writer))
                    return;
            }
            catch (SettlementRetiredException)
            {
                return;
            }

            if (!M15FinalRollCallFacts.TryRead(
                    getInt, out M15FinalRollCallRecord? persisted) ||
                !persisted.HasValue ||
                !MatchesPersistedRollCall(
                    persisted.Value, submittingSession, reader, identityResponse, steleInscription) ||
                !StillOwnsSettlement())
                return;

            // The roll call is saved and the session is Completed. Keep this
            // view so the player can read what was carved before closing it.
        }

        private void HandleEndingDismissed(M15FinalRollCallView endingView)
        {
            if (endingView == null ||
                !IsCurrentOwner(endingView, endingView.Session) ||
                !endingView.Session.IsCompleted)
                return;

            activeView = null;
            openedArrivalSequence = null;
            endingView.Dispose();
        }

        private sealed class SettlementRetiredException : Exception { }

        private bool IsCurrentOwner(M15FinalRollCallView expectedView,
            M15FinalRollCallSession expectedSession)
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
