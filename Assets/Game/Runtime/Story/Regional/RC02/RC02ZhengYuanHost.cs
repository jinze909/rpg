using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-02 ("借来的名字") host. Enforces M08 case-2
    /// availability, live intake-desk presence, monotonic M05 arrival identity,
    /// live adoption consent revalidation at commit time, and clean
    /// RC02ZhengYuanFacts state (blocking torn/partial saves) before opening.
    /// </summary>
    public sealed class RC02ZhengYuanHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atIntakeDesk;
        private readonly Func<bool> realZhengYuanFound;
        private readonly Func<bool> shiLengWillingForAdoption;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC02ZhengYuanSession session;
        private RC02ZhengYuanView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool settling;
        private bool opening;

        public RC02ZhengYuanSession Session => session;
        public RC02ZhengYuanView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? saved) &&
            saved.HasValue;

        public RC02ZhengYuanHost(
            Transform parent,
            Func<bool> atIntakeDesk,
            Func<bool> realZhengYuanFound,
            Func<bool> shiLengWillingForAdoption,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atIntakeDesk = atIntakeDesk ??
                throw new ArgumentNullException(nameof(atIntakeDesk));
            this.realZhengYuanFound = realZhengYuanFound ??
                throw new ArgumentNullException(nameof(realZhengYuanFound));
            this.shiLengWillingForAdoption = shiLengWillingForAdoption ??
                throw new ArgumentNullException(nameof(shiLengWillingForAdoption));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen() => TryOpen(null, null);

        /// <summary>
        /// Opens the case on a walkable place. <paramref name="advance"/> plays
        /// what the player already did in the world into the fresh session (the
        /// window's checks, the night at the shack) and may refuse; the view
        /// then ends the sitting through <paramref name="leftForNow"/> at
        /// "come back tomorrow" or after a naming that did not happen. Nothing
        /// is written until a resolution is settled.
        /// </summary>
        public bool TryOpen(Func<RC02ZhengYuanSession, bool> advance, Action leftForNow)
        {
            if (opening || settling || disposed || parent == null)
                return false;

            opening = true;
            try
            {
                if (activeView != null && activeView.IsDisposed)
                {
                    activeView.Dispose();
                    activeView = null;
                    openedArrivalSequence = null;
                }

                bool CanPublish() => !disposed && parent != null && activeView == null;
                if (!CanPublish() || !atIntakeDesk() || !CanPublish())
                    return false;

                int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);

                void RequireOpening()
                {
                    if (!CanPublish() || !atIntakeDesk() || !CanPublish() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != arrival ||
                        !CanPublish() || !atIntakeDesk() || !CanPublish())
                        throw new AbandonedIntakeException();
                }

                int ReadWhileOpening(string key)
                {
                    RequireOpening();
                    int value = getInt(key);
                    RequireOpening();
                    return value;
                }

                RequireOpening();
                bool identity = realZhengYuanFound();
                RequireOpening();

                void RequireIdentity()
                {
                    RequireOpening();
                    if (realZhengYuanFound() != identity)
                        throw new AbandonedIntakeException();
                    RequireOpening();
                }

                if (HasAnyPersistedFacts(ReadWhileOpening) ||
                    !RC02ZhengYuanSession.TryCreateFromSavedFacts(
                        ReadWhileOpening, identity, out RC02ZhengYuanSession created))
                    return false;

                RequireIdentity();
                if (advance != null && !advance(created))
                    return false;
                RequireIdentity();
                RC02ZhengYuanView view = null;
                Action leave = null;
                if (leftForNow != null)
                    leave = () =>
                    {
                        if (settling || disposed || view == null || !ReferenceEquals(activeView, view))
                            return;
                        view.Dispose();
                        activeView = null;
                        session = null;
                        openedArrivalSequence = null;
                        leftForNow();
                    };
                view = new RC02ZhengYuanView(
                    parent, created, shiLengWillingForAdoption, HandleResolutionSubmitted, leave);
                try
                {
                    RequireIdentity();
                    if (view.IsDisposed)
                        throw new AbandonedIntakeException();
                }
                catch
                {
                    view.Dispose();
                    throw;
                }

                session = created;
                openedArrivalSequence = arrival;
                activeView = view;
                return true;
            }
            catch (AbandonedIntakeException)
            {
                return false;
            }
            finally
            {
                opening = false;
            }
        }

        private static bool HasAnyPersistedFacts(Func<string, int> read)
        {
            return read(RC02ZhengYuanFacts.ConfirmedKey) != 0 ||
                read(RC02ZhengYuanFacts.PendingSignatureKey) != 0 ||
                read(RC02ZhengYuanFacts.ChecksMaskKey) != 0 ||
                read(RC02ZhengYuanFacts.RoofConfessionKey) != 0 ||
                read(RC02ZhengYuanFacts.ResolutionKey) != 0 ||
                read(RC02ZhengYuanFacts.MotherCalledKey) != 0 ||
                read(RC02ZhengYuanFacts.ShiLengConsentedKey) != 0 ||
                read(RC02ZhengYuanFacts.RealZhengYuanFoundKey) != 0;
        }

        private void HandleResolutionSubmitted(RC02Resolution resolution)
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
                // Keep the original intake, voyage, identity evidence and
                // adoption consent live throughout synchronous persistence.
                void RequireCurrent()
                {
                    if (!IsCurrent() || !atIntakeDesk() || !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent() ||
                        realZhengYuanFound() != expectedSession.RealZhengYuanFound ||
                        !IsCurrent() ||
                        (resolution == RC02Resolution.AdoptAsShiLeng && !shiLengWillingForAdoption()) ||
                        !IsCurrent() || !atIntakeDesk() || !IsCurrent())
                        throw new AbandonedIntakeException();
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
            }
            catch (AbandonedIntakeException)
            {
                // Preserve an already-issued intent for exact-choice recovery.
                // Never invent confirmation or undo a committed save.
            }
            finally
            {
                settling = false;
            }
        }

        private sealed class AbandonedIntakeException : Exception { }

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
