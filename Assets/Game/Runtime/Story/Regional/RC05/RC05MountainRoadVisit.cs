using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-05 ("山上的第三班") on the west road (SCENE_SCRIPT_RC05 一–四).
    /// At the hill path toward Zhongling the player follows the smugglers'
    /// trail, lies in wait at the pass and finds the mill; the squad asks them
    /// to carry a load of salt down to a boat. The player walks the sacks down
    /// to the salt landing below the ferry, where the boatman counts them.
    /// Back up the hill path the case opens at the mill: the old woman at the
    /// stele, the left-handed scout, the morning standoff (hear them out, or
    /// guard the salt in the ORK skirmish) and the three-party decision.
    ///
    /// The night at the pass and the count at the boat are in-memory scene
    /// events of this arrival (leaving the road plays them again). Only the
    /// settled resolution writes, through <see cref="RC05ThirdSquadHost"/>.
    /// </summary>
    public sealed class RC05MountainRoadVisit : IDisposable
    {
        public const string HillPathStop = RpgCampaignRoute.HillPathStop;
        public const string SaltLandingStop = RpgCampaignRoute.SaltLandingStop;

        public const string HillPathLabelKey = "rc05.west_road.stop.hill_path";
        public const string SaltLandingLabelKey = "rc05.west_road.stop.salt_landing";
        public const string CarryingKey = "rc05.west_road.hill.carrying";
        public const string ClosedKey = "rc05.west_road.hill.closed";
        public const string LandingHeadingKey = "rc05.west_road.landing.title";
        public const string LandingIdleKey = "rc05.west_road.landing.idle";
        public const string LandingWaitingKey = "rc05.west_road.landing.waiting";
        public const string LandingCountKey = "rc05.west_road.landing.count";
        public const string LandingGoneKey = "rc05.west_road.landing.gone";
        public const string HandOverKey = "rc05.west_road.choice.hand_over";
        public const string CloseKey = M10JingwanArrival.CloseKey;

        private readonly Transform parent;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly Func<bool> caseAvailable;
        private readonly RC05ThirdSquadHost host;
        private Action<IRpgCampaignStopView> relayout;
        private RpgStoryChoiceCardView card;
        private bool carrying, delivered;
        private bool disposed;

        /// <param name="live">This visit's arrival is current and the player is on the road.</param>
        /// <param name="stopHere">The road stop the player stands at, or null.</param>
        /// <param name="caseAvailable">The first notice lists case 5 and nothing of it is saved yet.</param>
        public RC05MountainRoadVisit(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Func<bool> live, Func<string> stopHere, Func<bool> caseAvailable)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            this.caseAvailable = caseAvailable ?? throw new ArgumentNullException(nameof(caseAvailable));
            // The trail and the mill are up the hill path; the squad book and
            // the scout are at the mill, after the count at the boat.
            host = new RC05ThirdSquadHost(parent,
                () => At(HillPathStop),
                () => getInt(M00MemorialSquare.OldWomanStoneKey) != 0,
                () => SaltDelivered,
                () => AtMill,
                () => AtMill,
                () => false,
                getInt, setInt);
        }

        private bool Live => !disposed && live();
        private bool At(string stop) => Live && stopHere() == stop;

        /// <summary>The player carries the squad's salt down the mountain.</summary>
        public bool CarryingSalt => Live && carrying && !delivered;
        /// <summary>The boatman counted every sack and took them (this arrival).</summary>
        public bool SaltDelivered => Live && delivered;
        /// <summary>Up the hill path, after the count at the boat.</summary>
        public bool AtMill => SaltDelivered && At(HillPathStop);
        public bool IsSettled => host.IsResolved;

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RC05ThirdSquadView ActiveView => host.ActiveView;
        public RC05ThirdSquadHost Host => host;
        public bool HasOpenPanel => ActiveCard != null || ActiveView != null;
        /// <summary>The road offers the hill path and the landing while the
        /// case is open (CAMPAIGN_MAP: no entry once it is settled).</summary>
        public bool Offered => Live && !IsSettled && (carrying || caseAvailable());

        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            relayout = view => route.Hud.RefreshCaseLayout(view);
            route.BindStop(HillPathStop, HillPathLabelKey, () => Offered, () => Open(HillPathStop));
            route.BindStop(SaltLandingStop, SaltLandingLabelKey, () => Offered, () => Open(SaltLandingStop));
        }

        /// <summary>Opens the stop the player stands at (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (!At(stop) || HasOpenPanel || !Offered)
                return null;
            return stop == HillPathStop ? OpenHillPath() : stop == SaltLandingStop ? LandingCard() : null;
        }

        // ------------------------------------------------------------ hill path

        private IRpgCampaignStopView OpenHillPath()
        {
            if (carrying && !delivered)
                return Card(null, CarryingKey, (CloseKey, CloseCard));
            bool opened = delivered ? host.TryOpen(UpToTheMill) : host.TryOpen();
            RC05ThirdSquadView view = ActiveView;
            if (!opened || view == null)
                return Card(null, ClosedKey, (CloseKey, CloseCard));
            view.LeaveAfterReading = CloseView;
            if (!delivered) view.CarrySaltAway = ShoulderTheSacks;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            RpgInputAdapter.SetUiContext();
            return view;
        }

        // The night at the pass and the count at the boat, already played.
        private bool UpToTheMill(RC05ThirdSquadSession session) =>
            session.TryObserveMountainPassRollCall() &&
            SaltDelivered && session.TryVerifySaltGrainBoatDelivery(true);

        // "Carry the salt down to the boat": the panel closes and the walk is the player's.
        private void ShoulderTheSacks()
        {
            if (!At(HillPathStop) || delivered) return;
            carrying = true;
            CloseView();
        }

        private void CloseView() => ActiveView?.Dispose();

        // ------------------------------------------------------------ landing

        private IRpgCampaignStopView LandingCard()
        {
            if (delivered)
                return Card(LandingHeadingKey, LandingGoneKey, (CloseKey, CloseCard));
            if (!carrying)
                return Card(LandingHeadingKey, LandingIdleKey, (CloseKey, CloseCard));
            return Card(LandingHeadingKey, LandingWaitingKey, (HandOverKey, HandOver), (CloseKey, CloseCard));
        }

        private void HandOver()
        {
            if (!At(SaltLandingStop) || !carrying || delivered) return;
            delivered = true;
            RpgStoryChoiceCardView open = ActiveCard;
            if (open == null) return;
            open.ShowOutcome(LandingCountKey, CloseKey, CloseCard);
            relayout?.Invoke(open);
        }

        // ------------------------------------------------------------ cards

        private RpgStoryChoiceCardView Card(string heading, string body, params (string, Action)[] choices)
        {
            CloseCard();
            card = new RpgStoryChoiceCardView(parent, heading, body, choices)
            {
                LargePortraitChoiceTargets = true
            };
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(card.Panel);
            RpgInputAdapter.SetUiContext();
            return card;
        }

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            closing?.Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseCard();
            host.Dispose();
            relayout = null;
        }
    }
}
