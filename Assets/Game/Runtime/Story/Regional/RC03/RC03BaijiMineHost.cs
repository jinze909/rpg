using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-03 ("白矶岛的多数") host. Enforces M08 case-3
    /// availability, live island presence, monotonic M05 arrival identity, live
    /// diagram/training/consent proof revalidation at commit time, and clean
    /// RC03BaijiMineFacts state (blocking torn/partial saves) before opening.
    /// </summary>
    public sealed class RC03BaijiMineHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> onBaijiIsland;
        private readonly Func<bool> diagramMatchedAtPumpTwo;
        private readonly Func<bool> successorTrainingConfirmed;
        private readonly Func<bool> lanRuoWillingToStayOneYear;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC03BaijiMineSession session;
        private RC03BaijiMineView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool settling;

        public RC03BaijiMineSession Session => session;
        public RC03BaijiMineView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC03BaijiMineFacts.TryRead(getInt, out RC03BaijiMineRecord? saved) &&
            saved.HasValue;

        public RC03BaijiMineHost(
            Transform parent,
            Func<bool> onBaijiIsland,
            Func<bool> diagramMatchedAtPumpTwo,
            Func<bool> successorTrainingConfirmed,
            Func<bool> lanRuoWillingToStayOneYear,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.onBaijiIsland = onBaijiIsland ??
                throw new ArgumentNullException(nameof(onBaijiIsland));
            this.diagramMatchedAtPumpTwo = diagramMatchedAtPumpTwo ??
                throw new ArgumentNullException(nameof(diagramMatchedAtPumpTwo));
            this.successorTrainingConfirmed = successorTrainingConfirmed ??
                throw new ArgumentNullException(nameof(successorTrainingConfirmed));
            this.lanRuoWillingToStayOneYear = lanRuoWillingToStayOneYear ??
                throw new ArgumentNullException(nameof(lanRuoWillingToStayOneYear));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        /// <summary>Called once a resolution is saved and the panel has closed.</summary>
        public Action Settled { get; set; }

        public bool TryOpen()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
            if (disposed || parent == null || activeView != null || !onBaijiIsland() ||
                HasAnyPersistedFacts())
                return false;

            if (!RC03BaijiMineSession.TryCreateFromSavedFacts(
                    getInt, out RC03BaijiMineSession created))
                return false;

            session = created;
            openedArrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            activeView = new RC03BaijiMineView(
                parent,
                session,
                diagramMatchedAtPumpTwo,
                successorTrainingConfirmed,
                lanRuoWillingToStayOneYear,
                HandleResolutionSubmitted,
                // Read-only: Shen Li still travels with you after M08.
                shenLiAlongside: M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out M08ShenDivision division) &&
                    division == M08ShenDivision.ContinueTogether);
            return true;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(RC03BaijiMineFacts.ConfirmedKey) != 0 ||
                getInt(RC03BaijiMineFacts.PendingSignatureKey) != 0 ||
                getInt(RC03BaijiMineFacts.VisitsMaskKey) != 0 ||
                getInt(RC03BaijiMineFacts.ResolutionKey) != 0 ||
                getInt(RC03BaijiMineFacts.PumpDiagramKey) != 0 ||
                getInt(RC03BaijiMineFacts.SuccessorTrainingKey) != 0 ||
                getInt(RC03BaijiMineFacts.LanRuoStayConsentKey) != 0 ||
                getInt(RC03BaijiMineFacts.ChairmanLuoNoteKey) != 0;
        }

        private void HandleResolutionSubmitted(RC03Resolution resolution)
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
                // A storage callback can retire the encounter, replace the
                // voyage or withdraw the proof required for this decision.
                void RequireCurrent()
                {
                    if (!IsCurrent() || !onBaijiIsland() || !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent() ||
                        (resolution == RC03Resolution.AmendCharterWithSuccessors &&
                            (!diagramMatchedAtPumpTwo() || !IsCurrent() ||
                             !successorTrainingConfirmed())) ||
                        !IsCurrent() ||
                        (resolution == RC03Resolution.StayOneYearByConsent &&
                            !lanRuoWillingToStayOneYear()) ||
                        !IsCurrent() || !onBaijiIsland() || !IsCurrent())
                        throw new AbandonedIslandException();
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
                if (!expectedSession.TrySettleResolution(resolution,
                        ReadWhileCurrent, WriteWhileCurrent) || !IsCurrent())
                    return;

                expectedView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
                Settled?.Invoke();
            }
            catch (AbandonedIslandException)
            {
                // A written intent remains locked to its exact choice.
                // Do not fabricate confirmation or undo a committed save.
            }
            finally
            {
                settling = false;
            }
        }

        private sealed class AbandonedIslandException : Exception { }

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
