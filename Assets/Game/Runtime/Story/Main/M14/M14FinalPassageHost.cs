using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M14 ("同一个海峡，不同的进场") host. Enforces verified
    /// M13DepartureRiskFacts, live strait-action presence, live route-proof
    /// revalidation at commit time, monotonic M05 arrival identity, and clean
    /// M14FinalPassageFacts state (blocking torn/partial saves) before opening
    /// M14FinalPassageView.
    /// </summary>
    public sealed class M14FinalPassageHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atStraitAction;
        private readonly Func<bool> validSupervisionCredentials;
        private readonly Func<bool> validPortGuarantee;
        private readonly Func<bool> threeOpenDoorBellsRung;
        private readonly Func<bool> fogRelayCompleted;
        private readonly Func<bool> fogMasteryBonusAvailable;
        private readonly Func<M14CivilianCounts> readCivilianCounts;
        private readonly Func<bool> yiLeiPresentWithAuthority;
        private readonly Func<bool> luJunPresentAtPass;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M14FinalPassageSession session;
        private M14FinalPassageView activeView;
        private int? openedArrivalSequence;
        private bool openedYiLeiPresentWithAuthority;
        private bool openedLuJunPresentAtPass;
        private bool disposed;
        private bool opening;
        private M14BellTowerFight bellTowerFight;

        /// <summary>
        /// Route B is fought for on the tower stairs (M14BellTowerFight)
        /// before the bell. Off unless the scene asks for it.
        /// </summary>
        public bool OfferBellTowerFight { get; set; }
        /// <summary>The tower fight on screen, if any.</summary>
        public M14BellTowerFight ActiveBellTowerFight =>
            bellTowerFight != null && !bellTowerFight.IsDisposed ? bellTowerFight : null;
        /// <summary>Builds the fight; tests replace it to report an outcome without ORK.</summary>
        internal Func<Transform, Action<M14BellTowerFightOutcome>, IDisposable> BellTowerFightFactory { get; set; } =
            (uiParent, finished) => new M14BellTowerFight(uiParent, finished);

        public M14FinalPassageSession Session => session;
        public M14FinalPassageView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsCompleted =>
            M14FinalPassageFacts.TryRead(getInt, out M14FinalPassageRecord? saved) &&
            saved.HasValue;

        public M14FinalPassageHost(
            Transform parent,
            Func<bool> atStraitAction,
            Func<bool> validSupervisionCredentials,
            Func<bool> validPortGuarantee,
            Func<bool> threeOpenDoorBellsRung,
            Func<bool> fogRelayCompleted,
            Func<bool> fogMasteryBonusAvailable,
            Func<M14CivilianCounts> readCivilianCounts,
            Func<string, int> getInt,
            Action<string, int> setInt)
            : this(
                parent,
                atStraitAction,
                validSupervisionCredentials,
                validPortGuarantee,
                threeOpenDoorBellsRung,
                fogRelayCompleted,
                fogMasteryBonusAvailable,
                readCivilianCounts,
                () => false,
                () => false,
                getInt,
                setInt)
        {
        }

        public M14FinalPassageHost(
            Transform parent,
            Func<bool> atStraitAction,
            Func<bool> validSupervisionCredentials,
            Func<bool> validPortGuarantee,
            Func<bool> threeOpenDoorBellsRung,
            Func<bool> fogRelayCompleted,
            Func<bool> fogMasteryBonusAvailable,
            Func<M14CivilianCounts> readCivilianCounts,
            Func<bool> yiLeiPresentWithAuthority,
            Func<bool> luJunPresentAtPass,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atStraitAction = atStraitAction ??
                throw new ArgumentNullException(nameof(atStraitAction));
            this.validSupervisionCredentials = validSupervisionCredentials ??
                throw new ArgumentNullException(nameof(validSupervisionCredentials));
            this.validPortGuarantee = validPortGuarantee ??
                throw new ArgumentNullException(nameof(validPortGuarantee));
            this.threeOpenDoorBellsRung = threeOpenDoorBellsRung ??
                throw new ArgumentNullException(nameof(threeOpenDoorBellsRung));
            this.fogRelayCompleted = fogRelayCompleted ??
                throw new ArgumentNullException(nameof(fogRelayCompleted));
            this.fogMasteryBonusAvailable = fogMasteryBonusAvailable ??
                throw new ArgumentNullException(nameof(fogMasteryBonusAvailable));
            this.readCivilianCounts = readCivilianCounts ??
                throw new ArgumentNullException(nameof(readCivilianCounts));
            this.yiLeiPresentWithAuthority = yiLeiPresentWithAuthority ??
                throw new ArgumentNullException(nameof(yiLeiPresentWithAuthority));
            this.luJunPresentAtPass = luJunPresentAtPass ??
                throw new ArgumentNullException(nameof(luJunPresentAtPass));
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
            if (arrivalSequence < 0 || !atStraitAction() || disposed || parent == null || HasAnyPersistedFacts())
                return false;

            bool yiLeiAuthority = yiLeiPresentWithAuthority();
            bool luJunPresent = luJunPresentAtPass();
            if (disposed || parent == null ||
                !M14FinalPassageSession.TryCreateFromSavedFacts(
                    getInt, yiLeiAuthority, luJunPresent,
                    out M14FinalPassageSession created) ||
                HasAnyPersistedFacts() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            session = created;
            openedArrivalSequence = arrivalSequence;
            openedYiLeiPresentWithAuthority = created.YiLeiPresentWithAuthority;
            openedLuJunPresentAtPass = created.LuJunPresentAtPass;
            activeView = new M14FinalPassageView(
                parent,
                session,
                validSupervisionCredentials,
                validPortGuarantee,
                threeOpenDoorBellsRung,
                fogRelayCompleted,
                fogMasteryBonusAvailable,
                readCivilianCounts,
                HandleAyuanSubmitted,
                M13CompanionPresence.Read(getInt),
                HanQiaoInOffice(getInt),
                OfferBellTowerFight ? StartBellTowerFight : (Func<Action<M14BellTowerFightOutcome>, IDisposable>)null);
            return true;
        }

        // The view owns the fight and ends it with itself; its report reaches
        // only the view that asked. The fight writes no fact.
        private IDisposable StartBellTowerFight(Action<M14BellTowerFightOutcome> finished)
        {
            if (disposed || parent == null || ActiveView == null)
                return null;
            IDisposable started = BellTowerFightFactory(parent, outcome =>
            {
                bellTowerFight = null;
                finished(outcome);
            });
            bellTowerFight = started as M14BellTowerFight;
            return started;
        }

        // A·港务: Han Qiao walks in with his box of credentials only while
        // the confirmed M12 record does not have him out of office.
        internal static bool HanQiaoInOffice(Func<string, int> getInt) =>
            getInt != null &&
            M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12) &&
            m12.HasValue && !m12.Value.HanQiaoAlreadyOutOfOffice;

        private bool HasAnyPersistedFacts()
        {
            return getInt(M14FinalPassageFacts.ConfirmedKey) != 0 ||
                getInt(M14FinalPassageFacts.ExecutedRouteKey) != 0 ||
                getInt(M14FinalPassageFacts.PassageOutcomeKey) != 0 ||
                getInt(M14FinalPassageFacts.CivilianExitVerifiedKey) != 0 ||
                getInt(M14FinalPassageFacts.DepartingCountKey) != 0 ||
                getInt(M14FinalPassageFacts.StayingCountKey) != 0 ||
                getInt(M14FinalPassageFacts.UndecidedCountKey) != 0 ||
                getInt(M14FinalPassageFacts.BorderForceActionKey) != 0 ||
                getInt(M14FinalPassageFacts.LuJunDispositionKey) != 0 ||
                getInt(M14FinalPassageFacts.FogMasteryBonusKey) != 0 ||
                getInt(M14FinalPassageFacts.YiLeiAuthorityKey) != 0 ||
                getInt(M14FinalPassageFacts.LuJunPresentKey) != 0;
        }

        private bool HasLiveRouteProofs(M14FinalPassageSession expectedSession)
        {
            switch (expectedSession.Departure.Route)
            {
                case M13ApproachRoute.RouteASupervisedCivilian:
                    return validSupervisionCredentials() && validPortGuarantee() &&
                        yiLeiPresentWithAuthority() == openedYiLeiPresentWithAuthority &&
                        luJunPresentAtPass() == openedLuJunPresentAtPass;
                case M13ApproachRoute.RouteBBellTowerAssault:
                    return threeOpenDoorBellsRung();
                case M13ApproachRoute.RouteCOldCanalNightRun:
                    return fogRelayCompleted() &&
                        (!expectedSession.FogMasteryBonusApplied || fogMasteryBonusAvailable());
                default:
                    return false;
            }
        }

        private void HandleAyuanSubmitted(M14AyuanOutcome outcome)
        {
            var settlingView = activeView;
            var settlingSession = session;
            int? arrivalSequence = openedArrivalSequence;
            if (!IsCurrentOwner(settlingView, settlingSession) ||
                !arrivalSequence.HasValue || !atStraitAction() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(settlingView, settlingSession) ||
                !HasLiveRouteProofs(settlingSession) ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(settlingView, settlingSession))
                return;

            // The census can change after the player signs it but before A Yuan
            // is settled. Never save counts that are no longer the live counts.
            M14CivilianCounts liveCounts = readCivilianCounts();
            if (getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                !IsCurrentOwner(settlingView, settlingSession))
                return;

            if (!settlingSession.MatchesVerifiedCivilianCounts(liveCounts))
            {
                bool hasSettlementFacts = M14FinalPassageFacts.HasAnyPersistedFacts(getInt);
                if (getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence.Value ||
                    !IsCurrentOwner(settlingView, settlingSession))
                    return;

                // Once any field is persisted, keep the original retry record
                // immutable. Do not mix a new census into a torn settlement.
                if (!hasSettlementFacts && settlingSession.TryReopenCivilianExitVerification())
                    settlingView.RequireCivilianCountReview();
                else
                    settlingView.NotifyCivilianCountRetryBlocked();
                return;
            }

            // A storage callback can retire this view or change voyages between
            // fields. Stop the old submission before writing any further keys.
            bool abandoned = false;
            bool StillOwnsSettlement()
            {
                if (!IsCurrentOwner(settlingView, settlingSession) ||
                    openedArrivalSequence != arrivalSequence)
                    return false;
                int currentArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
                return IsCurrentOwner(settlingView, settlingSession) &&
                    openedArrivalSequence == arrivalSequence &&
                    currentArrival == arrivalSequence.Value;
            }

            void WriteWhileCurrent(string key, int value)
            {
                if (abandoned || !StillOwnsSettlement())
                {
                    abandoned = true;
                    return;
                }
                setInt(key, value);
            }

            if (!settlingSession.TrySettleAyuanAndCommit(outcome, getInt, WriteWhileCurrent) ||
                abandoned || !StillOwnsSettlement())
                return;

            // Persistence can synchronously retire the old view. Never close
            // a replacement opened by another callback.
            settlingView.Dispose();
            if (ReferenceEquals(activeView, settlingView))
            {
                activeView = null;
                openedArrivalSequence = null;
            }
        }

        private bool IsCurrentOwner(M14FinalPassageView expectedView,
            M14FinalPassageSession expectedSession)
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
            bellTowerFight = null;
            openedArrivalSequence = null;
        }
    }
}
