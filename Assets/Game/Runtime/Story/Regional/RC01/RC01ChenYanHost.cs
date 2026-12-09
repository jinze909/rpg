using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-01 ("砚叔的两个家") host. Enforces M08 case-1
    /// availability, live ferry presence, monotonic M05 arrival identity, and
    /// clean ConfirmedKey before opening RC01ChenYanView.
    /// </summary>
    public sealed class RC01ChenYanHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atWhiteReedFerry;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC01ChenYanSession session;
        private RC01ChenYanView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool settling;

        public RC01ChenYanSession Session => session;
        public RC01ChenYanView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? saved) &&
            saved.HasValue;

        public RC01ChenYanHost(
            Transform parent,
            Func<bool> atWhiteReedFerry,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
            this.atWhiteReedFerry = atWhiteReedFerry ??
                throw new ArgumentNullException(nameof(atWhiteReedFerry));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
            if (disposed || parent == null || activeView != null || !atWhiteReedFerry() ||
                getInt(RC01ChenYanFacts.ConfirmedKey) != 0 ||
                getInt(RC01ChenYanFacts.PendingSignatureKey) != 0 ||
                getInt(RC01ChenYanFacts.CluesMaskKey) != 0 ||
                getInt(RC01ChenYanFacts.TalkOrderKey) != 0 ||
                getInt(RC01ChenYanFacts.OutcomeKey) != 0 ||
                getInt(RC01ChenYanFacts.LinSuNoteKey) != 0)
                return false;

            if (!RC01ChenYanSession.TryCreateFromSavedFacts(
                    getInt, out RC01ChenYanSession created))
                return false;

            session = created;
            openedArrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            activeView = new RC01ChenYanView(parent, session, HandleOutcomeSubmitted);
            return true;
        }

        private void HandleOutcomeSubmitted(RC01ChenYanOutcome outcome)
        {
            var expectedView = activeView;
            var expectedSession = session;
            int? expectedArrival = openedArrivalSequence;

            bool IsCurrent() =>
                !disposed && parent != null && expectedView != null &&
                !expectedView.IsDisposed && ReferenceEquals(activeView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession) &&
                expectedArrival.HasValue && openedArrivalSequence == expectedArrival;

            if (settling || !IsCurrent())
                return;

            settling = true;
            try
            {
                // A save callback can retire the view, move the player or
                // replace the voyage. Check the original encounter around
                // each fact callback, not only when the player clicks.
                void RequireCurrent()
                {
                    if (!IsCurrent() || !atWhiteReedFerry() || !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent() || !atWhiteReedFerry() || !IsCurrent())
                        throw new AbandonedRosterException();
                }

                int ReadWhileCurrent(string key)
                {
                    RequireCurrent();
                    int value = getInt(key);
                    RequireCurrent();
                    return value;
                }

                void WriteWhileCurrent(string key, int value)
                {
                    RequireCurrent();
                    setInt(key, value);
                    RequireCurrent();
                }

                RequireCurrent();
                if (!expectedSession.TrySettleRosterEntry(outcome,
                        ReadWhileCurrent, WriteWhileCurrent) || !IsCurrent())
                    return;

                expectedView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
            catch (AbandonedRosterException)
            {
                // Preserve an already-written intent for the existing
                // exact-choice recovery path; never invent confirmation.
            }
            finally
            {
                settling = false;
            }
        }

        private sealed class AbandonedRosterException : Exception { }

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
