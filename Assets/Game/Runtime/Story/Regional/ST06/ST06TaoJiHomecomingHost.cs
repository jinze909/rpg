using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable ST-06 ("陶霁返乡") homecoming host. Enforces verified
    /// M07 Tao Ji rescue, monotonic M05 arrival identity, live woodshop presence,
    /// and clean ST06TaoJiHomecomingFacts state (blocking torn/partial saves)
    /// before opening ST06TaoJiHomecomingView.
    /// </summary>
    public sealed class ST06TaoJiHomecomingHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> taoJiAtWoodshop;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly Action completed;
        private ST06TaoJiHomecomingSession session;
        private ST06TaoJiHomecomingView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool opening;
        private bool settling;

        public ST06TaoJiHomecomingSession Session => session;
        public ST06TaoJiHomecomingView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsSettled =>
            ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? saved) &&
            saved.HasValue;

        public ST06TaoJiHomecomingHost(
            Transform parent,
            Func<bool> taoJiAtWoodshop,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action completed = null)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
            this.taoJiAtWoodshop = taoJiAtWoodshop ??
                throw new ArgumentNullException(nameof(taoJiAtWoodshop));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.completed = completed;
        }

        public bool TryOpen()
        {
            if (opening || disposed || parent == null)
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
            if (disposed || parent == null || activeView != null || !taoJiAtWoodshop() ||
                HasAnyPersistedFacts())
                return false;

            if (!ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(
                    getInt, out ST06TaoJiHomecomingSession created))
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            // The live presence and saved-fact callbacks may retire this host.
            // Do not publish a session or canvas after that retirement.
            if (disposed || parent == null || activeView != null)
                return false;

            session = created;
            openedArrivalSequence = arrivalSequence;
            activeView = new ST06TaoJiHomecomingView(
                parent, session, HandleSettleRequested);
            return true;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(ST06TaoJiHomecomingFacts.ConfirmedKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.ChairResolutionKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.CoverUpRemediatedKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.WelcomeDinnerKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.TraveledFarKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.LetterStatusKey) != 0 ||
                getInt(ST06TaoJiHomecomingFacts.MarketTicketKey) != 0;
        }

        private sealed class RetiredHomecoming : Exception { }

        private void HandleSettleRequested(ST06TaoJiHomecomingSession activeSession)
        {
            ST06TaoJiHomecomingView view = activeView;
            int? arrival = openedArrivalSequence;
            if (settling || disposed || view == null || view.IsDisposed ||
                activeSession == null || activeSession != session ||
                !activeSession.ChairResolution.HasValue || !arrival.HasValue)
                return;

            // A callback can retire this view or report a different landing.
            // Check ownership around each external call so that an observed
            // change stops the remaining writes and cannot close another view.
            bool OwnsView() => !disposed && parent != null && activeView == view &&
                !view.IsDisposed && session == activeSession && openedArrivalSequence == arrival;
            bool HasCurrentArrival()
            {
                if (!OwnsView())
                    return false;
                int current = getInt(M05LandingFacts.ArrivalSequenceKey);
                return OwnsView() && current == arrival.Value;
            }
            // Presence can disappear while the original canvas and arrival
            // remain valid. Recheck it on both sides of the arrival callback.
            bool HasCurrentWoodshop()
            {
                return OwnsView() && taoJiAtWoodshop() &&
                    HasCurrentArrival() && taoJiAtWoodshop() && OwnsView();
            }
            void RequireCurrent()
            {
                if (!HasCurrentWoodshop())
                    throw new RetiredHomecoming();
            }
            int ReadCurrent(string key)
            {
                RequireCurrent();
                int value = getInt(key);
                RequireCurrent();
                return value;
            }
            void WriteCurrent(string key, int value)
            {
                RequireCurrent();
                setInt(key, value);
                RequireCurrent();
            }

            settling = true;
            try
            {
                if (!HasCurrentWoodshop() ||
                    !ST06TaoJiHomecomingFacts.TryRead(ReadCurrent,
                        out ST06HomecomingRecord? existing))
                    return;

                // A successful write with a lost acknowledgement must not be
                // repeated. Keep the existing matching/read-back gate.
                if (existing.HasValue)
                {
                    if (!MatchesSession(existing.Value, activeSession))
                        return;
                }
                else if (!activeSession.TrySettle(ReadCurrent, WriteCurrent))
                {
                    return;
                }

                if (!ST06TaoJiHomecomingFacts.TryRead(ReadCurrent,
                        out ST06HomecomingRecord? persisted) ||
                    !persisted.HasValue || !MatchesSession(persisted.Value, activeSession) ||
                    !HasCurrentWoodshop())
                    return;

                view.Dispose();
                if (activeView == view)
                {
                    activeView = null;
                    openedArrivalSequence = null;
                }
                // The homecoming is saved: the scene may show how it ended.
                if (!disposed) completed?.Invoke();
            }
            catch (RetiredHomecoming)
            {
                // A retired or absent Submit cannot finish the homecoming.
                // Issued writes remain available for an identical retry.
            }
            finally
            {
                settling = false;
            }
        }

        private static bool MatchesSession(ST06HomecomingRecord saved,
            ST06TaoJiHomecomingSession current)
        {
            return current != null && current.ChairResolution.HasValue &&
                saved.ChairResolution == current.ChairResolution.Value &&
                saved.CoverUpRemediated == current.CoverUpRemediated &&
                saved.WelcomeDinnerHeld == current.WelcomeDinnerHeld &&
                saved.TaoJiTraveledFar == current.TaoJiTraveledFar &&
                saved.LetterStatus == current.LetterStatus &&
                saved.MarketTicketEnclosed == current.MarketTicketEnclosed;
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
