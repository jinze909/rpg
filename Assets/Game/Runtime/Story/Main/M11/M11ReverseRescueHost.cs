using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M11 ("这次轮到她来找你") host. Enforces verified
    /// M10AssemblyFacts, live Huilan Pass presence, live Shen Li / Oulin
    /// participation revalidation at commit time, monotonic M05 arrival identity,
    /// and clean M11ReverseRescueFacts state (blocking torn/partial saves) before
    /// opening M11ReverseRescueView, and persists the outcome with retry safety.
    /// </summary>
    public sealed class M11ReverseRescueHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atHuilanPass;
        private readonly Func<bool> shenLiAccompanying;
        private readonly Func<bool> oulinParticipating;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M11ReverseRescueSession session;
        private M11ReverseRescueView activeView;
        private int? openedArrivalSequence;
        private bool openedShenLiAccompanying;
        private bool openedOulinParticipating;
        private bool disposed;
        private bool opening;

        public M11ReverseRescueSession Session => session;
        public M11ReverseRescueView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsCompleted =>
            M11ReverseRescueFacts.TryRead(getInt, out M11ReverseRescueRecord? saved) &&
            saved.HasValue;

        public M11ReverseRescueHost(
            Transform parent,
            Func<bool> atHuilanPass,
            Func<bool> shenLiAccompanying,
            Func<bool> oulinParticipating,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atHuilanPass = atHuilanPass ??
                throw new ArgumentNullException(nameof(atHuilanPass));
            this.shenLiAccompanying = shenLiAccompanying ??
                throw new ArgumentNullException(nameof(shenLiAccompanying));
            this.oulinParticipating = oulinParticipating ??
                throw new ArgumentNullException(nameof(oulinParticipating));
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
            if (arrivalSequence < 0 || !atHuilanPass() || HasAnyPersistedFacts())
                return false;

            bool shenLi = shenLiAccompanying();
            bool oulin = oulinParticipating();
            if (!M11ReverseRescueSession.TryCreateFromSavedFacts(
                    getInt, shenLi, oulin,
                    out M11ReverseRescueSession created) ||
                disposed || parent == null ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            session = created;
            openedArrivalSequence = arrivalSequence;
            openedShenLiAccompanying = shenLi;
            openedOulinParticipating = oulin;
            activeView = new M11ReverseRescueView(
                parent,
                session,
                HandleCommitRequested);
            return true;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(M11ReverseRescueFacts.ConfirmedKey) != 0 ||
                getInt(M11ReverseRescueFacts.ThreeBellsKey) != 0 ||
                getInt(M11ReverseRescueFacts.EntryMethodKey) != 0 ||
                getInt(M11ReverseRescueFacts.ConscriptionObservedKey) != 0 ||
                getInt(M11ReverseRescueFacts.ThirdSquadStanceKey) != 0 ||
                getInt(M11ReverseRescueFacts.RescueProviderKey) != 0 ||
                getInt(M11ReverseRescueFacts.EchoCallsKey) != 0 ||
                getInt(M11ReverseRescueFacts.OulinJoinedKey) != 0 ||
                getInt(M11ReverseRescueFacts.DivisionPactKey) != 0;
        }

        private void HandleCommitRequested()
        {
            // Capture the owner before reading live evidence: these callbacks
            // may retire the original dialogue or synchronously open a replacement.
            var committingView = activeView;
            var committingSession = session;
            int? arrival = openedArrivalSequence;
            bool shenLi = openedShenLiAccompanying;
            bool oulin = openedOulinParticipating;
            if (!IsCurrentRescue(committingView, committingSession, arrival) ||
                !atHuilanPass() || shenLiAccompanying() != shenLi ||
                oulinParticipating() != oulin ||
                !IsCurrentVoyage(committingView, committingSession, arrival))
                return;

            // Before confirmation, every persistence operation needs the live owner.
            // Once the final marker has been written, only readback is allowed:
            // closing the panel must not discard a successful same-voyage save.
            bool confirmationWritten = false;

            bool OwnsReadback()
            {
                return ReferenceEquals(session, committingSession) &&
                    (activeView == null || ReferenceEquals(activeView, committingView));
            }

            void RequireReadback()
            {
                if (!confirmationWritten)
                {
                    if (!IsCurrentVoyage(committingView, committingSession, arrival))
                        throw new AbandonedRescueException();
                    return;
                }

                if (!OwnsReadback() ||
                    getInt(M05LandingFacts.ArrivalSequenceKey) != arrival.Value ||
                    !OwnsReadback())
                    throw new AbandonedRescueException();
            }

            int ReadWhileCurrent(string key)
            {
                RequireReadback();
                int value = getInt(key);
                RequireReadback();
                return value;
            }

            void WriteWhileCurrent(string key, int value)
            {
                if (confirmationWritten ||
                    !IsCurrentVoyage(committingView, committingSession, arrival))
                    throw new AbandonedRescueException();
                setInt(key, value);
                confirmationWritten = key == M11ReverseRescueFacts.ConfirmedKey && value == 1;
                RequireReadback();
            }

            try
            {
                if (!committingSession.TryCommit(ReadWhileCurrent, WriteWhileCurrent))
                    return;
            }
            catch (AbandonedRescueException)
            {
                return;
            }

            if (IsCurrentRescue(committingView, committingSession, arrival))
            {
                committingView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
        }

        private sealed class AbandonedRescueException : Exception { }

        private bool IsCurrentRescue(M11ReverseRescueView view,
            M11ReverseRescueSession proposed, int? arrival)
        {
            return !disposed && parent != null && view != null && !view.IsDisposed &&
                ReferenceEquals(activeView, view) && proposed != null &&
                ReferenceEquals(session, proposed) && arrival.HasValue &&
                openedArrivalSequence == arrival;
        }

        private bool IsCurrentVoyage(M11ReverseRescueView view,
            M11ReverseRescueSession proposed, int? arrival)
        {
            if (!IsCurrentRescue(view, proposed, arrival))
                return false;
            int current = getInt(M05LandingFacts.ArrivalSequenceKey);
            return current == arrival.Value && IsCurrentRescue(view, proposed, arrival);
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
