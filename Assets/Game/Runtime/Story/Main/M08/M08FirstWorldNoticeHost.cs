using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M08 end-of-chapter notice host. The scene supplies
    /// actual dawn observation, not a fabricated timer. Shen Li's optional
    /// night-dock response never becomes a compulsory chapter gate.
    /// </summary>
    public sealed class M08FirstWorldNoticeHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> realDaybreakObserved;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        // Old dawn notices cannot unlock RC-01..RC-05 for a replayed voyage
        // whose M05 arrival happened to have identical facts.
        private int? openedArrivalSequence;
        private M08FirstWorldNoticeView activeView;
        private bool disposed;
        private bool opening;

        public M08FirstWorldNoticeView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;
        public bool IsDisposed => disposed;
        public bool NoticeRead =>
            M08FirstWorldNoticeFacts.TryRead(getInt, out bool read) && read;

        public M08FirstWorldNoticeHost(Transform parent,
            Func<bool> realDaybreakObserved,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.realDaybreakObserved = realDaybreakObserved ??
                throw new ArgumentNullException(nameof(realDaybreakObserved));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (disposed || parent == null || opening)
                return false;

            // Dawn and fact readers can synchronously dispatch another open.
            // Reserve the slot before invoking either external reader.
            opening = true;
            try { return TryOpenCore(); }
            finally { opening = false; }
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
            if (arrivalSequence < 0 || !realDaybreakObserved() ||
                getInt(M08FirstWorldNoticeFacts.ConfirmedKey) != 0 ||
                M08FirstWorldNoticeFacts.HasOrphanedRosterCaseFacts(getInt) ||
                M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(getInt))
                return false;
            if (!M08WorkshopDepositFacts.TryRead(getInt, out bool paid) ||
                !paid)
                return false;

            // A callback may retire the host or replace the voyage before
            // the panel exists. Do not publish that stale opening.
            if (disposed || parent == null ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;
            openedArrivalSequence = arrivalSequence;
            // The evening before the notice. After a forced M07 boarding she
            // first asks about Uncle Liang, and the answer decides whether
            // she sails with you (provisional, 暂定待 John 确认); a retry of
            // an interrupted write shows the division already saved.
            M08ShenDivision pending = M08FirstWorldNoticeFacts.PendingDivision(getInt);
            activeView = new M08FirstWorldNoticeView(parent, ConfirmNotice,
                shenContinuesTogether: true,
                askAboutLiang: pending == M08ShenDivision.Unset &&
                    M08FirstWorldNoticeFacts.SplitPossible(getInt),
                presetDivision: pending);
            return true;
        }

        public bool IsCaseAvailable(int caseNumber)
        {
            return !disposed &&
                M08FirstWorldNoticeFacts.TryCaseAvailable(
                    caseNumber, getInt, out bool available) &&
                available;
        }

        private bool ConfirmNotice()
        {
            if (disposed || activeView == null || activeView.IsDisposed ||
                !openedArrivalSequence.HasValue ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != openedArrivalSequence.Value ||
                !realDaybreakObserved())
                return false;

            if (!M08FirstWorldNoticeFacts.TryRead(getInt, out bool existing))
                return false;

            // A successful commit with a lost acknowledgement is complete.
            // Never write or publish the notice twice.
            if (!existing &&
                !M08FirstWorldNoticeFacts.TryRecord(
                    true, getInt, setInt, activeView.ChosenDivision))
                return false;
            if (!M08FirstWorldNoticeFacts.TryRead(getInt, out bool saved) ||
                !saved)
                return false;

            // Mirror the established M08 workshop host: the view is owned
            // by this host and is closed only after verified persistence.
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
            return true;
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
