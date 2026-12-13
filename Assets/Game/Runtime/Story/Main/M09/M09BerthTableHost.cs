using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M09 second-batch berth table host. The owning scene
    /// supplies live location, party and berth count facts; Makinom remains
    /// the only persistence authority. Ruiya is not a table input: the
    /// east-shore night crossing settles her after the table is confirmed.
    /// </summary>
    public sealed class M09BerthTableHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atSecondBatchTable;
        private readonly Func<bool> shenLiPresent;
        private readonly Func<bool> qiDebtAlreadyKnown;
        private readonly Func<int> baseBerths;
        private readonly Func<int> pendingNames;
        private readonly Func<bool> shipwrightFeePaidInWorld;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        // M05's monotonic arrival identity distinguishes otherwise identical
        // replayed voyages; an old berth negotiation must not settle the next one.
        private int? openedArrivalSequence;
        private M09BerthTableSession session;
        private M09BerthTableView view;
        private M09CabinOpeningView openingView;
        private bool disposed;
        private bool opening;

        public M09BerthTableSession Session => session;
        public M09BerthTableView ActiveView =>
            view != null && !view.IsDisposed ? view : null;
        public M09CabinOpeningView ActiveOpeningView =>
            openingView != null && !openingView.IsDisposed ? openingView : null;
        public bool IsDisposed => disposed;
        public bool HasRecordedTable =>
            M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? record) &&
            record.HasValue;

        public M09BerthTableHost(
            Transform parent,
            Func<bool> atSecondBatchTable,
            Func<bool> shenLiPresent,
            Func<bool> qiDebtAlreadyKnown,
            Func<int> baseBerths,
            Func<int> pendingNames,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<bool> shipwrightFeePaidInWorld = null)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
            this.atSecondBatchTable = atSecondBatchTable ??
                throw new ArgumentNullException(nameof(atSecondBatchTable));
            this.shenLiPresent = shenLiPresent ??
                throw new ArgumentNullException(nameof(shenLiPresent));
            this.qiDebtAlreadyKnown = qiDebtAlreadyKnown ??
                throw new ArgumentNullException(nameof(qiDebtAlreadyKnown));
            this.baseBerths = baseBerths ?? throw new ArgumentNullException(nameof(baseBerths));
            this.pendingNames = pendingNames ?? throw new ArgumentNullException(nameof(pendingNames));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.shipwrightFeePaidInWorld = shipwrightFeePaidInWorld ?? (() => false);
        }

        public bool TryOpen()
        {
            if (disposed || parent == null || opening)
                return false;

            // Scene/fact readers may synchronously dispatch another open.
            // Reserve the slot until the original caller publishes its view.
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
            if ((view != null && view.IsDisposed) ||
                (openingView != null && openingView.IsDisposed))
            {
                view?.Dispose();
                openingView?.Dispose();
                view = null;
                openingView = null;
                session = null;
                openedArrivalSequence = null;
            }

            if (disposed || parent == null || view != null || openingView != null)
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 || !atSecondBatchTable() ||
                // A corrupt or already-confirmed M09 record must not be rewritten.
                getInt(M09BerthTableFacts.ConfirmedKey) != 0 ||
                HasUnconfirmedBerthPayload() ||
                M09BerthTableFacts.HasOrphanedDownstreamFacts(getInt) ||
                !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) ||
                !m07.HasValue)
                return false;

            if (!M09SecondWorldNoticeFacts.TryRead(getInt, out bool secondWorldNoticeSeen))
                return false;

            int available = baseBerths();
            int waiting = pendingNames();
            if (available <= 0 || waiting <= 0)
                return false;

            bool shenPresent = shenLiPresent();
            bool debtKnown = qiDebtAlreadyKnown();
            if (!M02OfficialDockFacts.TryReadEffective(
                    getInt, out bool officialRegistrationEffective))
                return false;
            // A live reader can retire the host or replace the voyage before
            // the view exists. Never publish that stale negotiation.
            if (disposed || parent == null ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            // The view's first refresh can call the scene-owned shipwright
            // fee reader. Keep the candidate private until that callback and
            // the final live checks have completed.
            var created = new M09BerthTableSession(
                available, waiting, shenPresent, debtKnown, officialRegistrationEffective);
            var createdView = new M09BerthTableView(parent, created, ConfirmTable,
                shipwrightFeePaidInWorld: shipwrightFeePaidInWorld,
                showSecondWorldNotice: false);
            M09CabinOpeningView createdOpeningView = null;
            bool published = false;
            try
            {
                if (!secondWorldNoticeSeen)
                    createdOpeningView = new M09CabinOpeningView(parent, ContinueOpening);

                if (!M02OfficialDockFacts.TryReadEffective(
                        getInt, out bool currentOfficialRegistrationEffective) ||
                    currentOfficialRegistrationEffective != officialRegistrationEffective)
                    return false;
                if (disposed || parent == null || createdView.IsDisposed ||
                    (createdOpeningView != null && createdOpeningView.IsDisposed) ||
                    !atSecondBatchTable() || disposed || parent == null ||
                    getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                    disposed || parent == null || createdView.IsDisposed)
                    return false;

                openedArrivalSequence = arrivalSequence;
                session = created;
                view = createdView;
                openingView = createdOpeningView;
                published = true;
                return true;
            }
            finally
            {
                if (!published)
                {
                    createdOpeningView?.Dispose();
                    createdView.Dispose();
                }
            }
        }

        private void ContinueOpening()
        {
            M09CabinOpeningView expected = openingView;
            if (disposed || expected == null || expected.IsDisposed || session == null ||
                !LiveSceneStillMatches() || openingView != expected)
                return;

            if (!M09SecondWorldNoticeFacts.TryRead(getInt, out bool seen))
                return;
            if (!seen)
            {
                // An interrupted Makinom write leaves the opening on screen.
                // The player can press Continue again; the fact writer is idempotent.
                try
                {
                    if (!M09SecondWorldNoticeFacts.TryRecord(getInt, setInt))
                        return;
                }
                catch (Exception)
                {
                    return;
                }
            }

            if (disposed || expected.IsDisposed || openingView != expected ||
                !LiveSceneStillMatches())
                return;

            expected.Dispose();
            openingView = null;
            if (view != null && !view.IsDisposed)
                view.Refresh();
        }

        // A previous Makinom write can stop before ConfirmedKey is set.
        // A reopened table must not replace that unfinished manifest with
        // a newly negotiated capacity. A Ruiya outcome without a confirmed
        // table is also unfinished (a torn pre-split save) and blocks it.
        // The original live panel can still retry its own interrupted write.
        private bool HasUnconfirmedBerthPayload()
        {
            return getInt(M09BerthTableFacts.PendingSignatureKey) != 0 ||
                getInt(M09BerthTableFacts.TotalBerthsKey) != 0 ||
                getInt(M09BerthTableFacts.PendingNamesKey) != 0 ||
                getInt(M09BerthTableFacts.ExchangesKey) != 0 ||
                getInt(M09BerthTableFacts.RuiyaOutcomeKey) != 0 ||
                getInt(M09BerthTableFacts.QiDebtDisclosedKey) != 0 ||
                getInt(M09BerthTableFacts.ShenReconciledKey) != 0 ||
                getInt(M09BerthTableFacts.ShipwrightFeePaidKey) != 0;
        }

        private bool LiveSceneStillMatches()
        {
            if (session == null)
                return false;
            // Only a selected Han Qiao voyage depends on this upstream paper.
            // A later unrelated registration change must not block other deals.
            if (session.OfficialLivingRegistrationRequired &&
                (!M02OfficialDockFacts.TryReadEffective(
                    getInt, out bool currentOfficialRegistrationEffective) ||
                 !currentOfficialRegistrationEffective))
                return false;

            return !disposed && atSecondBatchTable() &&
                openedArrivalSequence.HasValue &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == openedArrivalSequence.Value &&
                shenLiPresent() == session.ShenLiPresent &&
                qiDebtAlreadyKnown() == session.QiDebtPreviouslyKnown &&
                baseBerths() == session.BaseBerths &&
                pendingNames() == session.PendingNames &&
                M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) &&
                m07.HasValue;
        }

        private void ConfirmTable(M09BerthTableSession proposed)
        {
            if (openingView != null && !openingView.IsDisposed)
                return;
            M09BerthTableView submittingView = view;
            if (!IsCurrentTable(submittingView, proposed) || !LiveSceneStillMatches() ||
                !IsCurrentTable(submittingView, proposed))
                return;

            // Live callbacks can close the table or change its scene while
            // returning evidence. Recheck the original table before saving.
            if ((proposed.ShipwrightFeePaid && !shipwrightFeePaidInWorld()) ||
                !IsCurrentTable(submittingView, proposed) || !LiveSceneStillMatches() ||
                !IsCurrentTable(submittingView, proposed) ||
                !M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? existing) ||
                !IsCurrentTable(submittingView, proposed))
                return;

            // The confirmed flag is a commit marker. If a prior write
            // committed but its acknowledgement was lost, recognize the
            // identical snapshot and never write it a second time.
            if (existing.HasValue)
            {
                if (!Matches(existing.Value, proposed))
                    return;
            }
            else
            {
                if (getInt(M09BerthTableFacts.ConfirmedKey) != 0 ||
                    !IsCurrentVoyage(submittingView, proposed))
                    return;

                // Fact readers and writers can retire a table or replace its
                // voyage inside TryRecord. Stop before any further write,
                // without marking the abandoned negotiation as settled.
                void WriteWhileCurrent(string key, int value)
                {
                    if (!IsCurrentVoyage(submittingView, proposed))
                        throw new AbandonedSettlementException();
                    setInt(key, value);
                    if (!IsCurrentVoyage(submittingView, proposed))
                        throw new AbandonedSettlementException();
                }

                try
                {
                    if (!proposed.TrySettleBerthTable(getInt, WriteWhileCurrent))
                        return;
                }
                catch (AbandonedSettlementException)
                {
                    return;
                }
            }

            if (!M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? saved) ||
                !saved.HasValue || !Matches(saved.Value, proposed) ||
                !IsCurrentVoyage(submittingView, proposed))
                return;

            // A save callback can retire the original panel. Never close a
            // replacement view or dereference a host that has been disposed.
            if (view == submittingView)
            {
                submittingView.Dispose();
                view = null;
            }
        }

        private sealed class AbandonedSettlementException : Exception { }

        private bool IsCurrentVoyage(M09BerthTableView expected, M09BerthTableSession proposed)
        {
            int? arrival = openedArrivalSequence;
            if (!IsCurrentTable(expected, proposed) || parent == null || !arrival.HasValue)
                return false;
            int currentArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            return IsCurrentTable(expected, proposed) && parent != null &&
                openedArrivalSequence == arrival && currentArrival == arrival.Value;
        }

        private bool IsCurrentTable(M09BerthTableView expected, M09BerthTableSession proposed)
        {
            return !disposed && expected != null && view == expected &&
                !expected.IsDisposed && session == proposed;
        }

        private static bool Matches(
            M09BerthTableRecord record,
            M09BerthTableSession active)
        {
            return record.TotalBerths == active.TotalBerths &&
                record.PendingNames == active.PendingNames &&
                record.Exchanges == active.NegotiatedExchanges &&
                record.QiDebtDisclosedHere == active.QiDebtDisclosedHere &&
                record.ShenReconciled == active.ShenReconciled &&
                record.ShipwrightFeePaid == active.ShipwrightFeePaid;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            openingView?.Dispose();
            openingView = null;
            view?.Dispose();
            view = null;
            session = null;
            openedArrivalSequence = null;
        }
    }
}
