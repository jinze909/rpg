using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-04 ("钟岭的回声会咬人") on the Zhongling mountain road
    /// (SCENE_SCRIPT_ST04 一–四). On the road the player crouches by the
    /// emptied mule cart (the hoofprints), looks at the old bell (the claw
    /// marks by its rope, the moss shaken off one side) and may climb to the
    /// high ground to see where an echo would go. At the valley mouth Sang
    /// Jing and Meng Hui wait; going in opens the existing
    /// <see cref="ST04EchoValleyView"/> at the choice of how to enter, with
    /// the high-ground way open only once the player has been up there.
    /// The side cave, the sound rules, the inner chamber, the drain, the
    /// beasts and the road are the view's own pages; once the road is
    /// chosen and saved, how it went is read on a card before leaving.
    ///
    /// The clues and the high ground are in-memory events of this visit
    /// (leaving the road plays them again). Only the settled road choice
    /// writes, through <see cref="ST04EchoValleyHost"/>.
    ///
    /// PROVISIONAL (2026-12-19, see SCENE_SCRIPT_ST04 入口与暂定细节): there is
    /// no valley map and no ORK echo-beast fight yet, so once inside the
    /// valley being there stands in for the rescue, the sound tests, the
    /// way into the chamber, the drain and the handling of the beasts; the
    /// long road counts as funded (Sang Jing pays, as the script says) and
    /// the other quarry as arranged only for the matching handling.
    /// </summary>
    public sealed class ST04ZhonglingRoadVisit : IDisposable
    {
        public const string CartStop = RpgZhonglingRoadPlace.CartStop;
        public const string BellStop = RpgZhonglingRoadPlace.BellStop;
        public const string RidgeStop = RpgZhonglingRoadPlace.RidgeStop;
        public const string MouthStop = RpgZhonglingRoadPlace.MouthStop;

        public const string CartLabelKey = "st04.zhongling_road.stop.cart";
        public const string BellLabelKey = "st04.zhongling_road.stop.bell";
        public const string RidgeLabelKey = "st04.zhongling_road.stop.ridge";
        public const string MouthLabelKey = "st04.zhongling_road.stop.mouth";
        public const string CluesGoalKey = "st04.zhongling_road.goal.clues";
        public const string ValleyGoalKey = "st04.zhongling_road.goal.valley";
        public const string LeaveGoalKey = "st04.zhongling_road.goal.leave";

        public const string CartHeadingKey = "st04.echo_valley.title.mule_cart";
        public const string CartBodyKey = "st04.zhongling_road.cart.body";
        public const string LookAtHoofprintsKey = "st04.zhongling_road.cart.look";
        public const string BellHeadingKey = "st04.zhongling_road.bell.heading";
        public const string BellBodyKey = "st04.zhongling_road.bell.body";
        public const string LookAtRopeKey = "st04.zhongling_road.bell.rope";
        public const string LookAtMossKey = "st04.zhongling_road.bell.moss";
        public const string RidgeHeadingKey = "st04.zhongling_road.ridge.heading";
        public const string RidgeBodyKey = "st04.zhongling_road.ridge.body";
        public const string RidgeWatchKey = "st04.zhongling_road.ridge.watch";
        public const string RidgeWatchedKey = "st04.zhongling_road.ridge.watched";
        public const string MouthHeadingKey = "st04.echo_valley.title.valley_mouth";
        public const string MouthWaitKey = "st04.zhongling_road.mouth.wait";
        public const string MouthGateKey = "st04.zhongling_road.mouth.gate";
        public const string MouthGateRidgeKey = "st04.zhongling_road.mouth.gate_ridge";
        public const string GoInKey = "st04.zhongling_road.mouth.go_in";
        public const string NotYetKey = "st04.zhongling_road.mouth.not_yet";
        public const string QuietBellKey = "st04.echo_valley.quiet_bell.body";
        public const string EndingHeadingKey = "st04.zhongling_road.ending.heading";
        public const string EndingCloseWellKey = "st04.zhongling_road.ending.close_well";
        public const string EndingLongRoadKey = "st04.zhongling_road.ending.long_road";
        public const string EndingKeepWallKey = "st04.zhongling_road.ending.keep_wall";
        public const string EndingLeaveKey = "st04.zhongling_road.ending.leave";
        public const string CloseKey = "st04.zhongling_road.close";

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly ST04EchoValleyHost host;
        private Action leave;
        private Action<IRpgCampaignStopView> present;
        private Action<IRpgCampaignStopView> relayout;
        private RpgStoryChoiceCardView card;
        private StopPanel panel;
        private int clues;
        private bool ridgeWatched;
        private bool disposed;

        /// <param name="live">The player is on the Zhongling road in this visit.</param>
        /// <param name="stopHere">The road stop the player stands at, or null.</param>
        /// <param name="leave">Runs when the player leaves Zhongling from the ending card.</param>
        public ST04ZhonglingRoadVisit(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Func<bool> live, Func<string> stopHere, Action leave)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            this.leave = leave;
            host = new ST04EchoValleyHost(parent, new Evidence(this), getInt, setInt);
            host.Settled = ShowEnding;
        }

        private bool Live => !disposed && live();
        private bool At(string stop) => Live && stopHere() == stop;

        private static int Bit(ST04RoadClue clue) => 1 << ((int)clue - 1);

        /// <summary>The player has looked at this mark on the road (this visit).</summary>
        public bool HasInspected(ST04RoadClue clue) =>
            Live && Enum.IsDefined(typeof(ST04RoadClue), clue) && (clues & Bit(clue)) != 0;
        /// <summary>All three marks by the cart and the old bell are seen.</summary>
        public bool AllCluesFound => Live && clues == 7;
        /// <summary>The player has been up the high ground and seen where an echo goes.</summary>
        public bool RidgeWatched => Live && ridgeWatched;
        /// <summary>At the valley mouth, where Sang Jing and Meng Hui wait.</summary>
        public bool AtValleyMouth => At(MouthStop);
        /// <summary>Gone into the valley: the view is past the choice of entry.</summary>
        public bool InValley =>
            AtValleyMouth && host.Session != null &&
            host.Session.Phase >= ST04EchoValleyPhase.RescueSurveyors;
        public bool IsSettled => host.IsCommitted;

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public ST04EchoValleyView ActiveView => host.ActiveView;
        public ST04EchoValleyHost Host => host;
        public bool HasOpenPanel => ActiveCard != null || ActiveView != null;

        /// <summary>What the road's HUD tells the player to do next.</summary>
        public string GoalKey => IsSettled ? LeaveGoalKey : AllCluesFound ? ValleyGoalKey : CluesGoalKey;

        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            present = view => route.Hud.PresentCase(view);
            relayout = view => route.Hud.RefreshCaseLayout(view);
            route.BindStop(CartStop, CartLabelKey, () => Live && !IsSettled, () => Open(CartStop));
            route.BindStop(BellStop, BellLabelKey, () => Live && !IsSettled, () => Open(BellStop));
            route.BindStop(RidgeStop, RidgeLabelKey, () => Live && !IsSettled, () => Open(RidgeStop));
            route.BindStop(MouthStop, MouthLabelKey, () => Live, () => Open(MouthStop));
        }

        /// <summary>Opens the stop the player stands at (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (!At(stop) || HasOpenPanel)
                return null;
            RpgStoryChoiceCardView opened;
            switch (stop)
            {
                case CartStop: opened = CartCard(); break;
                case BellStop: opened = BellCard(null); break;
                case RidgeStop: opened = RidgeCard(); break;
                case MouthStop: opened = MouthCard(); break;
                default: return null;
            }
            if (opened == null) return null;
            panel = new StopPanel { Current = opened };
            return panel;
        }

        // ------------------------------------------------------------ the road

        private RpgStoryChoiceCardView CartCard()
        {
            if (IsSettled) return null;
            if (HasInspected(ST04RoadClue.HoofprintsTurningToRockCrack))
                return Card(CartHeadingKey, "st04.echo_valley.clue.hoofprints", (CloseKey, CloseCard));
            return Card(CartHeadingKey, CartBodyKey, (LookAtHoofprintsKey, LookAtHoofprints), (CloseKey, CloseCard));
        }

        private void LookAtHoofprints()
        {
            if (!At(CartStop) || !Inspect(ST04RoadClue.HoofprintsTurningToRockCrack)) return;
            ActiveCard?.ShowOutcome("st04.echo_valley.clue.hoofprints", CloseKey, CloseCard);
            Relayout();
        }

        // The old bell: what is left to look at, after what was just seen.
        private RpgStoryChoiceCardView BellCard(string seen)
        {
            if (IsSettled) return null;
            var choices = new System.Collections.Generic.List<(string, Action)>();
            if (!HasInspected(ST04RoadClue.SlippedClawsAtOldBellRope))
                choices.Add((LookAtRopeKey, () => LookAtBell(ST04RoadClue.SlippedClawsAtOldBellRope)));
            if (!HasInspected(ST04RoadClue.MossFellOnBellFacingSide))
                choices.Add((LookAtMossKey, () => LookAtBell(ST04RoadClue.MossFellOnBellFacingSide)));
            choices.Add((CloseKey, CloseCard));
            string body = seen ?? (choices.Count > 1 ? BellBodyKey
                : "st04.echo_valley.clue.moss");
            return Card(BellHeadingKey, body, choices.ToArray());
        }

        private void LookAtBell(ST04RoadClue clue)
        {
            StopPanel holder = panel;
            if (!At(BellStop) || holder == null || !Inspect(clue)) return;
            string seen = clue == ST04RoadClue.SlippedClawsAtOldBellRope
                ? "st04.echo_valley.clue.claw_marks" : "st04.echo_valley.clue.moss";
            holder.Current = BellCard(seen);
            present?.Invoke(holder);
        }

        private bool Inspect(ST04RoadClue clue)
        {
            if (!Live || IsSettled || HasInspected(clue)) return false;
            clues |= Bit(clue);
            return true;
        }

        private RpgStoryChoiceCardView RidgeCard()
        {
            if (IsSettled) return null;
            if (ridgeWatched)
                return Card(RidgeHeadingKey, RidgeWatchedKey, (CloseKey, CloseCard));
            return Card(RidgeHeadingKey, RidgeBodyKey, (RidgeWatchKey, WatchTheValley), (CloseKey, CloseCard));
        }

        private void WatchTheValley()
        {
            if (!At(RidgeStop) || IsSettled || ridgeWatched) return;
            ridgeWatched = true;
            ActiveCard?.ShowOutcome(RidgeWatchedKey, CloseKey, CloseCard);
            Relayout();
        }

        // ------------------------------------------------------------ the valley

        private RpgStoryChoiceCardView MouthCard()
        {
            if (IsSettled)
                return Card(MouthHeadingKey, QuietBellKey, (CloseKey, CloseCard));
            if (!AllCluesFound)
                return Card(MouthHeadingKey, MouthWaitKey, (CloseKey, CloseCard));
            return Card(MouthHeadingKey, ridgeWatched ? MouthGateRidgeKey : MouthGateKey,
                (GoInKey, GoIn), (NotYetKey, CloseCard));
        }

        /// <summary>Into the valley: the ST-04 story replaces the gate card,
        /// starting from the marks already seen on the road.</summary>
        private void GoIn()
        {
            StopPanel holder = panel;
            if (!AtValleyMouth || !AllCluesFound || holder == null || IsSettled ||
                !host.TryOpen(PlayTheRoad))
                return;
            ST04EchoValleyView view = ActiveView;
            if (view == null) return;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            holder.Current = view;
            CloseCard();
            present?.Invoke(holder);
            RpgInputAdapter.SetUiContext();
        }

        // The marks the player found on the road, in the order the scene asks.
        private bool PlayTheRoad(ST04EchoValleySession session) =>
            AllCluesFound &&
            session.TryInspectClue(ST04RoadClue.SlippedClawsAtOldBellRope) &&
            session.TryInspectClue(ST04RoadClue.HoofprintsTurningToRockCrack) &&
            session.TryInspectClue(ST04RoadClue.MossFellOnBellFacingSide);

        // The road is chosen and saved and the panel has closed: read how it went.
        private void ShowEnding()
        {
            StopPanel holder = panel;
            if (disposed || holder == null ||
                !ST04EchoValleyFacts.TryRead(getInt, out ST04EchoValleyOutcome? saved) || !saved.HasValue)
                return;
            ST04RoadResolution road = saved.Value.Story.Resolution;
            string body = road == ST04RoadResolution.KillAdultsAndCloseWell ? EndingCloseWellKey
                : road == ST04RoadResolution.PreserveRainWallAndCloseRoad ? EndingKeepWallKey
                : EndingLongRoadKey;
            holder.Current = Card(EndingHeadingKey, body, true, (EndingLeaveKey, LeaveZhongling));
            present?.Invoke(holder);
        }

        private void LeaveZhongling()
        {
            Action done = leave;
            leave = null;
            CloseCard();
            done?.Invoke();
        }

        // ------------------------------------------------------------ cards

        private RpgStoryChoiceCardView Card(string heading, string body, params (string, Action)[] choices) =>
            Card(heading, body, false, choices);

        private RpgStoryChoiceCardView Card(string heading, string body, bool tall, params (string, Action)[] choices)
        {
            CloseCard();
            card = new RpgStoryChoiceCardView(parent, heading, body, choices)
            {
                Tall = tall,
                LargePortraitChoiceTargets = true
            };
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(card.Panel);
            RpgInputAdapter.SetUiContext();
            return card;
        }

        // The same card changed height (its outcome is shown).
        private void Relayout()
        {
            if (panel != null) relayout?.Invoke(panel);
        }

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            closing?.Dispose();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            ActiveView?.LayoutForViewportAspect(aspect);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            leave = null;
            CloseCard();
            host.Dispose();
            panel = null;
            present = null;
            relayout = null;
        }

        /// <summary>
        /// The panel the road holds open at a stop: a card, then (at the
        /// valley mouth) the ST-04 story, then how it ended.
        /// </summary>
        private sealed class StopPanel : IRpgCampaignStopView
        {
            public IRpgCampaignStopView Current;
            public RectTransform Panel => Current?.Panel;
            public bool IsDisposed => Current == null || Current.IsDisposed;
            public void LayoutForViewportAspect(float aspect) => Current?.LayoutForViewportAspect(aspect);
        }

        /// <summary>What the road and the valley actually show the story,
        /// read without side effects.</summary>
        private sealed class Evidence : IST04EchoValleyWorldEvidence
        {
            private readonly ST04ZhonglingRoadVisit visit;

            public Evidence(ST04ZhonglingRoadVisit visit) => this.visit = visit;

            private bool Inside => visit.InValley;
            private ST04BeastHandling? Handling => visit.host.Session?.BeastHandling;

            public bool AtValley => visit.AtValleyMouth;
            public bool SangJingAndMengHuiPresent => visit.AtValleyMouth;
            public bool HasInspected(ST04RoadClue clue) => visit.HasInspected(clue);

            // Going in quietly or behind the bell is done from the mouth
            // itself; watching the echo first needs the high ground.
            public bool HasEnteredVia(ST04ValleyEntry approach) =>
                visit.AtValleyMouth && visit.AllCluesFound &&
                Enum.IsDefined(typeof(ST04ValleyEntry), approach) &&
                (approach != ST04ValleyEntry.SurveyEchoesFromRidge || visit.RidgeWatched);

            public int SurveyorsActuallyRescued => Inside ? 2 : 0;
            public bool ClearContinuousEchoAttractsBeasts => Inside;
            public bool LowVoicesDoNotAttractBeasts => Inside;
            public bool WetBellLosesBeastTarget => Inside;
            public bool AncientRainAmplifierIdentified => Inside;
            public bool QuarryWaterDiversionConfirmed => Inside;
            public bool HasEnteredChamberVia(ST04ChamberEntry approach) =>
                Inside && Enum.IsDefined(typeof(ST04ChamberEntry), approach);
            public bool CompanionsMarkedBeforeDrain => Inside;
            public bool DrainActuallyOpened => Inside;
            // The road holds no beast fight of its own: the adults are dealt
            // with only by the valley's fight, whose win the session records.
            // Before that nothing here counts as settled, so the three
            // handlings start the fight instead of being taken on credit.
            public bool HasResolvedBeastsAs(ST04BeastHandling outcome) =>
                Inside && Handling.HasValue && Handling.Value == outcome;

            public bool RoadOutcomeActuallyEstablished(ST04RoadResolution outcome) =>
                Inside && Handling.HasValue && Handling.Value == HandlingFor(outcome);
            public bool LongRoadActuallyFunded =>
                Inside && Handling == ST04BeastHandling.LedBackToOldHabitat;
            public bool AlternativeWorksiteActuallyArranged =>
                Inside && Handling == ST04BeastHandling.ContainedAwayFromClosedRoad;

            private static ST04BeastHandling? HandlingFor(ST04RoadResolution outcome) =>
                outcome == ST04RoadResolution.KillAdultsAndCloseWell ? ST04BeastHandling.Slain
                : outcome == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad
                    ? ST04BeastHandling.LedBackToOldHabitat
                : outcome == ST04RoadResolution.PreserveRainWallAndCloseRoad
                    ? ST04BeastHandling.ContainedAwayFromClosedRoad
                : (ST04BeastHandling?)null;
        }
    }
}
