using System;
using GamingIsLove.Makinom;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Connects the M02 office, clue search and review to the live opening.
    ///
    /// With onLocation every scene plays on location in Linchao, and with a
    /// walkTo hook the player walks between them: from Han Qiao's desk to
    /// the ferry warehouse, from the warehouse to the archive, and round to
    /// the front hall. walkTo(place, arrived) returns true when a walk
    /// started (the next scene opens when the host calls arrived) and false
    /// to open the next scene at once. The walks change only presentation:
    /// every scene, outcome and Makinom write is the one the cards produce.
    /// </summary>
    public sealed class M02HarborVisit : IDisposable
    {
        private readonly Transform parent;
        private readonly M01PensionChoice priorChoice;
        private Action onFinished;
        private M02HarborDeskView desk;
        private M02BridgeInquiryView inquiry;
        private M02MissingReturnView review;
        private M02HarborDeskOutcome deskOutcome;
        private M02MissingReturnOutcome reviewOutcome;
        private M02BridgeEvidence evidenceFound;
        private M02BridgeEvidence unwrittenEvidence;
        private bool started;
        private bool finishedInquiry;
        private bool deskRecorded;
        private bool disposed;
        private bool ticking;
        private float layoutAspect;
        private bool onLocation;
        private Func<M02HarborPlace, Action, bool> walkTo;
        private M02HarborPlace? walkingTo;
        private int reachedPlaces;

        public bool IsDisposed => disposed || parent == null;
        /// <summary>True while the scenes open on location instead of on paper cards.</summary>
        public bool OnLocation => onLocation;
        /// <summary>The place the player is walking to between two scenes (null when no walk is under way).</summary>
        public M02HarborPlace? WalkingTo => walkingTo;
        public bool IsWalking => walkingTo.HasValue;

        public M02HarborVisit(Transform parent, M01PensionChoice priorChoice, Action onFinished)
            : this(parent, priorChoice, onFinished, false, null)
        {
        }

        public M02HarborVisit(Transform parent, M01PensionChoice priorChoice, Action onFinished,
            bool onLocation, Func<M02HarborPlace, Action, bool> walkTo = null)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (!Enum.IsDefined(typeof(M01PensionChoice), priorChoice))
                throw new ArgumentOutOfRangeException(nameof(priorChoice));
            if (onFinished == null)
                throw new ArgumentNullException(nameof(onFinished));
            this.parent = parent;
            this.priorChoice = priorChoice;
            this.onFinished = onFinished;
            this.onLocation = onLocation;
            this.walkTo = onLocation ? walkTo : null;
            Tick((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        public void Tick(float aspect)
        {
            if (disposed || onFinished == null)
                return;
            ticking = true;
            try
            {
                TickOnce(aspect);
            }
            finally
            {
                ticking = false;
            }
        }

        private void TickOnce(float aspect)
        {
            if (parent == null)
            {
                Dispose();
                return;
            }

            bool validAspect = !float.IsNaN(aspect) && !float.IsInfinity(aspect) && aspect > 0f;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables != null)
            {
                if (!started)
                {
                    // A replay that reaches M02 starts a new visit. An approval
                    // or clue from that earlier opening must not qualify it.
                    variables.Set(M02OfficialDockFacts.LivingRegistrationStampedKey, 0);
                    variables.Set(M02MissingReturnFacts.ApprovalKey, 0);
                    variables.Set(M02BridgeEvidenceFacts.EvidenceKey, 0);
                    variables.Set(M02QiQueDebtFacts.DebtKnownKey, 0);
                    desk = new M02HarborDeskView(parent, priorChoice, LeaveDesk, onLocation);
                    if (layoutAspect > 0f)
                        desk.LayoutForViewportAspect(layoutAspect);
                    started = true;
                }

                if (deskOutcome != null && !finishedInquiry && inquiry == null && review == null &&
                    !walkingTo.HasValue)
                    OpenInquiry();

                if (unwrittenEvidence != M02BridgeEvidence.None)
                    RetryEvidence();

                if (finishedInquiry && unwrittenEvidence == M02BridgeEvidence.None && review == null &&
                    !walkingTo.HasValue)
                    OpenReview();

                if (reviewOutcome != null)
                {
                    if (reviewOutcome.Approved && !M02MissingReturnFacts.TryRecordApproved(reviewOutcome))
                        return;
                    CompleteReview();
                    return;
                }
            }

            if (validAspect && !Mathf.Approximately(layoutAspect, aspect))
            {
                layoutAspect = aspect;
                desk?.LayoutForViewportAspect(aspect);
                inquiry?.LayoutForViewportAspect(aspect);
                review?.LayoutForViewportAspect(aspect);
            }
        }

        // The host may fail to transition after Makinom has recorded an
        // approval. Keep the observed outcome and completion delegate until
        // the handoff actually succeeds, so a subsequent Tick can retry.
        // Clearing them before invoking the callback permanently strands the
        // completed review on transient host failures.
        private void CompleteReview()
        {
            if (reviewOutcome == null || onFinished == null)
                return;

            Action completed = onFinished;
            completed();
            onFinished = null;
            reviewOutcome = null;
            review?.Dispose();
            review = null;
        }

        private void LeaveDesk(M02HarborDeskOutcome outcome)
        {
            deskOutcome = outcome;
        }

        private void OpenInquiry()
        {
            if (!deskRecorded)
            {
                if (deskOutcome.LivingRegistryStamped && !M02OfficialDockFacts.TryRecordLivingRegistration(deskOutcome))
                    return;
                if (deskOutcome.QiQueDebtDiscovered && !M02QiQueDebtFacts.TryRecordDiscovered())
                    return;
                deskRecorded = true;
            }

            desk?.Dispose();
            desk = null;
            // On location the warehouse is across town: walk there first.
            if (!Reach(M02HarborPlace.FerryWarehouse))
                return;
            var investigation = new M02BridgeInquiry();
            investigation.Begin();
            inquiry = new M02BridgeInquiryView(parent, investigation, FinishInquiry, ObserveClue, onLocation);
            if (layoutAspect > 0f)
                inquiry.LayoutForViewportAspect(layoutAspect);
            if (walkTo != null)
            {
                inquiry.ArchiveWalk = WalkToArchive;
                inquiry.Refresh();
            }
        }

        // True when the scene at the place may open now: off location, once
        // the player is there, or when the host has no walk to offer.
        private bool Reach(M02HarborPlace place)
        {
            if (walkTo == null || Reached(place))
                return true;
            if (walkingTo.HasValue)
                return false;
            walkingTo = place;
            bool walking = StartWalk(place);
            if (Reached(place))
                return true;
            if (walking && walkingTo == place)
                return false;
            // No walk: open the scene here.
            walkingTo = null;
            reachedPlaces |= Bit(place);
            return true;
        }

        private bool StartWalk(M02HarborPlace place)
        {
            Func<M02HarborPlace, Action, bool> hook = walkTo;
            if (hook == null)
                return false;
            try
            {
                return hook(place, () => ArriveAt(place));
            }
            catch (Exception error)
            {
                // The host restores its own input and town; the scene opens
                // where the player stands instead of stranding the visit.
                Debug.LogWarning("M02 walk to " + place + " unavailable; opening the scene directly: " + error);
                return false;
            }
        }

        // The archive walk starts from the inquiry's continue button.
        private bool WalkToArchive()
        {
            if (disposed || walkTo == null || walkingTo.HasValue || inquiry == null)
                return false;
            walkingTo = M02HarborPlace.HarborArchive;
            bool walking = StartWalk(M02HarborPlace.HarborArchive);
            if (!walking && walkingTo == M02HarborPlace.HarborArchive)
                walkingTo = null;
            return walking;
        }

        private void ArriveAt(M02HarborPlace place)
        {
            if (disposed || walkingTo != place)
                return;
            walkingTo = null;
            reachedPlaces |= Bit(place);
            if (place == M02HarborPlace.HarborArchive)
            {
                inquiry?.ArriveAtArchive();
                return;
            }
            OpenArrivedScene();
        }

        /// <summary>
        /// The host could not finish the walk under way (e.g. the town was
        /// torn down): the next scene opens where the player is.
        /// </summary>
        public void CancelWalk()
        {
            if (disposed || !walkingTo.HasValue)
                return;
            M02HarborPlace place = walkingTo.Value;
            walkingTo = null;
            if (place == M02HarborPlace.HarborArchive)
            {
                inquiry?.CancelArchiveWalk();
                return;
            }
            reachedPlaces |= Bit(place);
            OpenArrivedScene();
        }

        /// <summary>
        /// The town is gone: stop walking and open the remaining scenes on
        /// their paper cards. Keep the active page and choices on a dark background.
        /// </summary>
        public void LeaveLocation()
        {
            if (disposed)
                return;
            if (onLocation)
            {
                desk?.RestoreLostWorldBackdrop();
                inquiry?.RestoreLostWorldBackdrop();
                review?.RestoreLostWorldBackdrop();
            }
            onLocation = false;
            walkTo = null;
            if (inquiry != null)
                inquiry.ArchiveWalk = null;
            CancelWalk();
        }

        private void OpenArrivedScene()
        {
            if (ticking || disposed)
                return;
            Tick(layoutAspect > 0f ? layoutAspect
                : (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        private bool Reached(M02HarborPlace place) => (reachedPlaces & Bit(place)) != 0;

        private static int Bit(M02HarborPlace place) => 1 << (int)place;

        private void ObserveClue(M02BridgeEvidence clue)
        {
            if (!RecordClue(clue))
                unwrittenEvidence |= clue;
        }

        private void RetryEvidence()
        {
            foreach (M02BridgeEvidence clue in (M02BridgeEvidence[])Enum.GetValues(typeof(M02BridgeEvidence)))
            {
                if (clue != M02BridgeEvidence.None)
                    RetryClue(clue);
            }
        }

        private void RetryClue(M02BridgeEvidence clue)
        {
            if ((unwrittenEvidence & clue) != 0 && RecordClue(clue))
                unwrittenEvidence &= ~clue;
        }

        private bool RecordClue(M02BridgeEvidence clue)
        {
            bool alreadyRecorded = M02BridgeEvidenceFacts.TryRead(out var observed) && (observed & clue) != 0;
            if (!M02BridgeEvidenceFacts.TryRecordObserved(clue)) return false;
            if (alreadyRecorded || !M02BridgeEvidenceFacts.TryRead(out observed) || (observed & clue) == 0)
                return true;

            // M9: toast labels live in tools/localization/strings/m02_harbor_visit.json.
            string label;
            switch (clue)
            {
                case M02BridgeEvidence.CleanCableCut: label = RpgUiLocalization.Get("m02.harbor_visit.clue.clean_cable_cut"); break;
                case M02BridgeEvidence.FerrymanLog: label = RpgUiLocalization.Get("m02.harbor_visit.clue.ferryman_log"); break;
                case M02BridgeEvidence.ThirdBellSignal: label = RpgUiLocalization.Get("m02.harbor_visit.clue.third_bell_signal"); break;
                case M02BridgeEvidence.WarReportDraft: label = RpgUiLocalization.Get("m02.harbor_visit.clue.war_report_draft"); break;
                default: return true;
            }
            var kind = clue == M02BridgeEvidence.FerrymanLog || clue == M02BridgeEvidence.WarReportDraft
                ? ItemPickupToastKind.Document : ItemPickupToastKind.Clue;
            // The lower right contains the clue choices and the dialogue pager.
            var toastDirector = RpgItemPickupToastDirector.Instance;
            if (toastDirector != null)
                toastDirector.ShowPickup(kind, label, upperLeft: true, scope: this);
            return true;
        }

        private void FinishInquiry(M02BridgeEvidence observed)
        {
            evidenceFound = observed;
            finishedInquiry = true;
        }

        private void OpenReview()
        {
            inquiry?.Dispose();
            inquiry = null;
            // On location: round from the archive to Han Qiao's lit door.
            if (!Reach(M02HarborPlace.FrontHall))
                return;
            review = new M02MissingReturnView(parent, priorChoice, evidenceFound,
                deskOutcome.TransferAssistanceAccepted, outcome => reviewOutcome = outcome, onLocation);
            if (layoutAspect > 0f)
                review.LayoutForViewportAspect(layoutAspect);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            var toastDirector = RpgItemPickupToastDirector.Instance;
            if (toastDirector != null)
                toastDirector.DismissForScope(this);
            onFinished = null;
            walkTo = null;
            walkingTo = null;
            desk?.Dispose();
            desk = null;
            inquiry?.Dispose();
            inquiry = null;
            review?.Dispose();
            review = null;
        }
    }
}
