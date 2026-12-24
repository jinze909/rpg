using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-05 ("山上的第三班") host. Enforces M08 case-5
    /// availability, live mountain-mill presence, monotonic M05 arrival identity,
    /// commit-time live mill evidence revalidation, and clean RC05ThirdSquadFacts
    /// state (blocking torn/partial saves) before opening RC05ThirdSquadView.
    /// </summary>
    public sealed class RC05ThirdSquadHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atAbandonedMill;
        private readonly Func<bool> oldWomanStoneTriggered;
        private readonly Func<bool> boatmanCountMatched;
        private readonly Func<bool> squadRosterChecked;
        private readonly Func<bool> zhengYuanTestimonyConfirmed;
        private readonly Func<bool> skirmishTriggered;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC05ThirdSquadSession session;
        private RC05ThirdSquadView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool submitting;
        // The mountain-trail skirmish of this opening, and whether ORK
        // ended it won. Only that win counts as "交战" evidence.
        private RC05MountainSkirmish activeSkirmish;
        private bool skirmishWon;

        public RC05MountainSkirmish ActiveSkirmish =>
            activeSkirmish != null && !activeSkirmish.IsDisposed ? activeSkirmish : null;

        public RC05ThirdSquadSession Session => session;
        public RC05ThirdSquadView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? saved) &&
            saved.HasValue;

        public RC05ThirdSquadHost(
            Transform parent,
            Func<bool> atAbandonedMill,
            Func<bool> oldWomanStoneTriggered,
            Func<bool> boatmanCountMatched,
            Func<bool> squadRosterChecked,
            Func<bool> zhengYuanTestimonyConfirmed,
            Func<bool> skirmishTriggered,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atAbandonedMill = atAbandonedMill ??
                throw new ArgumentNullException(nameof(atAbandonedMill));
            this.oldWomanStoneTriggered = oldWomanStoneTriggered ??
                throw new ArgumentNullException(nameof(oldWomanStoneTriggered));
            this.boatmanCountMatched = boatmanCountMatched ??
                throw new ArgumentNullException(nameof(boatmanCountMatched));
            this.squadRosterChecked = squadRosterChecked ??
                throw new ArgumentNullException(nameof(squadRosterChecked));
            this.zhengYuanTestimonyConfirmed = zhengYuanTestimonyConfirmed ??
                throw new ArgumentNullException(nameof(zhengYuanTestimonyConfirmed));
            this.skirmishTriggered = skirmishTriggered ??
                throw new ArgumentNullException(nameof(skirmishTriggered));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen() => TryOpen(null);

        /// <summary>
        /// Opens the case on a walkable place. <paramref name="advance"/> plays
        /// what the player already did on the road into the fresh session (the
        /// night at the pass, the count at the boat) and may refuse. Nothing is
        /// written until a resolution is settled.
        /// </summary>
        public bool TryOpen(Func<RC05ThirdSquadSession, bool> advance)
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
            if (disposed || parent == null || activeView != null || !atAbandonedMill() ||
                HasAnyPersistedFacts())
                return false;

            if (!RC05ThirdSquadSession.TryCreateFromSavedFacts(
                    getInt, oldWomanStoneTriggered(), out RC05ThirdSquadSession created))
                return false;
            if (advance != null && (!advance(created) || disposed || activeView != null))
                return false;

            session = created;
            EndSkirmish();
            skirmishWon = false;
            openedArrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            activeView = new RC05ThirdSquadView(
                parent,
                session,
                boatmanCountMatched,
                squadRosterChecked,
                zhengYuanTestimonyConfirmed,
                SkirmishEvidence,
                HandleResolutionSubmitted,
                StartSkirmish,
                HeardShiLengRoof,
                getInt);
            return true;
        }

        private bool SkirmishEvidence() => skirmishWon || skirmishTriggered();

        // RC-05 三: Zheng Yuan names the roof and the man who stood in for
        // him only when RC-02 was settled, which needs Shi Leng's confession.
        internal bool HeardShiLengRoof() =>
            RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? rc02) &&
            rc02.HasValue && rc02.Value.RoofConfessionHeard;

        private IDisposable StartSkirmish(Action<bool> finished)
        {
            if (disposed || parent == null || finished == null || ActiveSkirmish != null)
                return null;
            RC05ThirdSquadSession owner = session;
            activeSkirmish = new RC05MountainSkirmish(parent, won =>
            {
                activeSkirmish = null;
                if (disposed || session != owner) return;
                skirmishWon = won;
                finished(won);
            });
            return activeSkirmish;
        }

        private void EndSkirmish()
        {
            RC05MountainSkirmish skirmish = activeSkirmish;
            activeSkirmish = null;
            skirmish?.Dispose();
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(RC05ThirdSquadFacts.ConfirmedKey) != 0 ||
                getInt(RC05ThirdSquadFacts.PendingSignatureKey) != 0 ||
                getInt(RC05ThirdSquadFacts.TrialDeliveryKey) != 0 ||
                getInt(RC05ThirdSquadFacts.ResolutionKey) != 0 ||
                getInt(RC05ThirdSquadFacts.SkirmishKey) != 0 ||
                getInt(RC05ThirdSquadFacts.RealZhengYuanVerifiedKey) != 0 ||
                getInt(RC05ThirdSquadFacts.OldWomanStoneMentionedKey) != 0;
        }

        private sealed class RetiredDecision : Exception { }

        private void HandleResolutionSubmitted(RC05Resolution resolution)
        {
            var view = activeView;
            var decision = session;
            int? arrival = openedArrivalSequence;
            if (submitting || disposed || decision == null || view == null || view.IsDisposed ||
                !arrival.HasValue)
                return;

            bool OwnsDecision() => !disposed && parent != null && activeView == view &&
                !view.IsDisposed && session == decision && openedArrivalSequence == arrival;
            bool HasCurrentArrival()
            {
                if (!OwnsDecision())
                    return false;
                int current = getInt(M05LandingFacts.ArrivalSequenceKey);
                return OwnsDecision() && current == arrival.Value;
            }
            void RequireArrival()
            {
                if (!HasCurrentArrival())
                    throw new RetiredDecision();
            }
            bool CheckEvidence(Func<bool> read)
            {
                RequireArrival();
                bool present = read();
                RequireArrival();
                return present;
            }
            void RequireCurrent()
            {
                // Ownership alone cannot prove that the player is still at
                // the mill or that the witnessed outcome remains supported.
                if (!CheckEvidence(atAbandonedMill) || !CheckEvidence(boatmanCountMatched) ||
                    (decision.OldWomanStoneMentioned && !CheckEvidence(oldWomanStoneTriggered)) ||
                    (decision.RealZhengYuanVerified &&
                        (!CheckEvidence(squadRosterChecked) || !CheckEvidence(zhengYuanTestimonyConfirmed))) ||
                    decision.SkirmishOccurred != CheckEvidence(SkirmishEvidence))
                    throw new RetiredDecision();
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

            submitting = true;
            try
            {
                // Recheck the same live evidence around every store callback;
                // preserve the immutable pending signature if proof is lost.
                RequireCurrent();
                if (!decision.TrySettleResolution(resolution, ReadCurrent, WriteCurrent))
                    return;

                // A journey keeps the settled last page on screen; only its
                // return button is live. Standalone callers close now.
                if (view.LeaveAfterReading != null)
                {
                    openedArrivalSequence = null;
                    return;
                }
                view.Dispose();
                if (activeView == view)
                {
                    activeView = null;
                    openedArrivalSequence = null;
                }
            }
            catch (RetiredDecision)
            {
                // A replaced discussion cannot be resolved by its old button.
            }
            finally
            {
                submitting = false;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            EndSkirmish();
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }
    }
}
