using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-01's second encounter on the live Jingwan quay (SCENE_SCRIPT_ST01
    /// §二): hear the old boatmen on the theater steps, read the original and
    /// the cut script backstage, watch the rehearsal, argue with Liu Ling at
    /// the stage door, then earn at least one way through in the world
    /// (book the old warehouse and sell the neighbours tickets; get the
    /// boatmen and the manager to agree to a post-show forum; or read the
    /// cut pages aloud under her portrait) and bring it to her: the stage
    /// door then opens the existing ST01TheaterChoiceHost.
    ///
    /// Every step here is an in-memory scene event of this arrival, kept
    /// across ferry trips while the M10 arrival lives and dropped with it
    /// (a Continue plays them again). Only the final choice writes, through
    /// the host. The quay goes away when the assembly commits, so a theater
    /// left unfinished is missed for now with nothing written.
    /// </summary>
    public sealed class ST01JingwanTheaterVisit : IDisposable
    {
        public const string BackstageStop = RpgJingwanQuayPlace.BackstageStop;
        public const string StepsStop = RpgJingwanQuayPlace.StepsStop;
        public const string PortraitStop = RpgJingwanQuayPlace.PortraitStop;
        public const string WarehouseStop = RpgJingwanQuayPlace.WarehouseStop;

        public const string StepsHeadingKey = "st01.jingwan.steps.heading";
        public const string StepsBodyKey = "st01.jingwan.steps.body";
        public const string HearKey = "st01.jingwan.steps.hear";
        public const string HeardKey = "st01.jingwan.steps.heard";
        public const string StepsWaitingKey = "st01.jingwan.steps.waiting";
        public const string TicketsKey = "st01.jingwan.steps.tickets";
        public const string TicketsReplyKey = "st01.jingwan.steps.tickets.reply";
        public const string ForumKey = "st01.jingwan.steps.forum";
        public const string ForumReplyKey = "st01.jingwan.steps.forum.reply";
        public const string BackstageHeadingKey = "st01.jingwan.backstage.heading";
        public const string BackstageClosedKey = "st01.jingwan.backstage.closed";
        public const string BackstageBodyKey = "st01.jingwan.backstage.body";
        public const string OriginalKey = "st01.jingwan.backstage.original";
        public const string OriginalReadKey = "st01.jingwan.backstage.original.read";
        public const string CutKey = "st01.jingwan.backstage.cut";
        public const string CutReadKey = "st01.jingwan.backstage.cut.read";
        public const string RehearsalKey = "st01.jingwan.backstage.rehearsal";
        public const string RehearsalSeenKey = "st01.jingwan.backstage.rehearsal.seen";
        public const string LiuLingHeadingKey = "st01.jingwan.argue.heading";
        public const string ArgueBodyKey = "st01.jingwan.argue.body";
        public const string WhiteReedLineKey = "st01.jingwan.argue.white_reed";
        public const string WhiteReedAfterKey = "st01.jingwan.argue.white_reed.after";
        public const string DoorplatesLineKey = "st01.jingwan.argue.doorplates";
        public const string DoorplatesAfterKey = "st01.jingwan.argue.doorplates.after";
        public const string PrepareKey = "st01.jingwan.backstage.prepare";
        public const string ReadyKey = "st01.jingwan.backstage.ready";
        public const string DecideKey = "st01.jingwan.backstage.decide";
        public const string ManagerKey = "st01.jingwan.backstage.manager";
        public const string ManagerReplyKey = "st01.jingwan.backstage.manager.reply";
        public const string WarehouseHeadingKey = "st01.jingwan.warehouse.heading";
        public const string WarehouseEarlyKey = "st01.jingwan.warehouse.early";
        public const string WarehouseBodyKey = "st01.jingwan.warehouse.body";
        public const string BookKey = "st01.jingwan.warehouse.book";
        public const string BookedKey = "st01.jingwan.warehouse.booked";
        public const string PortraitHeadingKey = "st01.jingwan.portrait.heading";
        public const string PortraitBodyKey = "st01.jingwan.portrait.body";
        public const string ReadAloudKey = "st01.jingwan.portrait.read";
        public const string ReadAloudConfirmKey = "st01.jingwan.portrait.confirm";
        public const string DeclaredKey = "st01.jingwan.portrait.declared";
        public const string SettledKey = "st01.jingwan.settled";
        public const string ClosedKey = "st01.jingwan.closed";
        public const string CloseKey = M10JingwanArrival.CloseKey;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action<IRpgCampaignStopView> present;
        private Action<IRpgCampaignStopView> relayout;
        private RpgStoryChoiceCardView card;
        private StopPanel panel;
        private bool heard, originalRead, cutRead, rehearsal, argued;
        private bool warehouseBooked, ticketsAsked, boatmenAgreed, managerAgreed;
        private bool boycott, boycottArmed;
        private bool disposed;

        /// <param name="live">This visit's arrival is current and the player is on the quay.</param>
        /// <param name="stopHere">The quay stop the player stands at, or null.</param>
        public ST01JingwanTheaterVisit(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, Func<bool> live, Func<string> stopHere)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                AtJingwanTheater = () => AtJingwanTheater,
                LiuLingPresent = () => LiuLingPresent,
                OriginalScriptRead = () => OriginalScriptRead,
                RevisedScriptRead = () => RevisedScriptRead,
                RehearsalObserved = () => RehearsalObserved,
                DisplacedResidentsHeard = () => DisplacedResidentsHeard,
                AlternateStageAndFundingPrepared = () => AlternateStageAndFundingPrepared,
                PostshowResidentsForumArranged = () => PostshowResidentsForumArranged,
                PublicBoycottActuallyDeclared = () => PublicBoycottActuallyDeclared
            }, getInt, setInt);
        }

        private bool Live => !disposed && live();
        private bool At(string stop) => Live && stopHere() == stop;

        /// <summary>At the steps, the stage door or the portrait.</summary>
        public bool AtJingwanTheater => At(StepsStop) || At(BackstageStop) || At(PortraitStop);
        /// <summary>Liu Ling came off after the rehearsal and stands at the stage door.</summary>
        public bool LiuLingAtStageDoor => Live && rehearsal;
        public bool LiuLingPresent => LiuLingAtStageDoor && At(BackstageStop);
        public bool DisplacedResidentsHeard => Live && heard;
        public bool OriginalScriptRead => Live && originalRead;
        public bool RevisedScriptRead => Live && cutRead;
        public bool RehearsalObserved => Live && rehearsal;
        public bool Argued => Live && argued;
        public bool WarehouseBooked => Live && warehouseBooked;
        /// <summary>A public boycott closes the other two ways for this arrival.</summary>
        public bool AlternateStageAndFundingPrepared => Live && warehouseBooked && ticketsAsked && !boycott;
        public bool PostshowResidentsForumArranged => Live && boatmenAgreed && managerAgreed && !boycott;
        public bool PublicBoycottActuallyDeclared => Live && boycott;
        public bool AnyWayReady =>
            AlternateStageAndFundingPrepared || PostshowResidentsForumArranged || PublicBoycottActuallyDeclared;

        /// <summary>
        /// A way she can actually be shown now. A choice half-saved by an
        /// earlier attempt can only be finished, so only its own way counts:
        /// the choice screen has no way back.
        /// </summary>
        public bool ChoosableWayReady
        {
            get
            {
                switch ((ST01TheaterChoice)getInt(ST01RegionalStoryFacts.TheaterChoiceKey))
                {
                    case ST01TheaterChoice.RewritePlayWithFundingRisk: return AlternateStageAndFundingPrepared;
                    case ST01TheaterChoice.KeepContractAndHearResidents: return PostshowResidentsForumArranged;
                    case ST01TheaterChoice.PublicBoycott: return PublicBoycottActuallyDeclared;
                    default: return getInt(ST01RegionalStoryFacts.TheaterChoiceKey) == 0 && AnyWayReady;
                }
            }
        }
        public bool IsSettled => regional.IsStorySettled(ReturnRegionalStoryId.ST01JingwanTheater);
        /// <summary>The ST-01 Jingwan choice can still be played (not settled, facts readable).</summary>
        public bool IsOpen => Live && regional.IsStoryAvailable(ReturnRegionalStoryId.ST01JingwanTheater);

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public ST01TheaterChoiceView ActiveChoiceView => regional.ActiveST01Host?.ActiveView;
        public ReturnRegionalStoriesHubHost Regional => regional;

        /// <summary>The stops this visit answers on the quay.</summary>
        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            present = view => route.Hud.PresentCase(view);
            relayout = view => route.Hud.RefreshCaseLayout(view);
            route.BindStop(StepsStop, "st01.jingwan.stop.steps", () => Live, () => Open(StepsStop));
            route.BindStop(BackstageStop, "st01.jingwan.stop.backstage", () => Live, () => Open(BackstageStop));
            route.BindStop(PortraitStop, "st01.jingwan.stop.portrait", () => Live, () => Open(PortraitStop));
            route.BindStop(WarehouseStop, "st01.jingwan.stop.warehouse", () => Live, () => Open(WarehouseStop));
        }

        /// <summary>Opens the card of the stop the player stands at (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (!At(stop) || ActiveCard != null || ActiveChoiceView != null)
                return null;
            RpgStoryChoiceCardView opened = BuildCard(stop);
            if (opened == null)
                return null;
            panel = new StopPanel { Current = opened };
            return panel;
        }

        private RpgStoryChoiceCardView BuildCard(string stop)
        {
            if (!IsOpen)
                return Card(null, IsSettled ? SettledKey : ClosedKey, (CloseKey, CloseCard));
            switch (stop)
            {
                case StepsStop: return StepsCard();
                case BackstageStop: return BackstageCard();
                case PortraitStop: return PortraitCard();
                case WarehouseStop: return WarehouseCard();
                default: return null;
            }
        }

        // ------------------------------------------------------------ steps

        private RpgStoryChoiceCardView StepsCard()
        {
            if (!heard)
                return Card(StepsHeadingKey, StepsBodyKey, (HearKey, Hear), (CloseKey, CloseCard));
            if (boycott)
                return Card(StepsHeadingKey, DeclaredKey, (CloseKey, CloseCard));
            if (!argued)
                return Card(StepsHeadingKey, HeardKey, (CloseKey, CloseCard));
            bool tickets = warehouseBooked && !ticketsAsked;
            bool forum = !boatmenAgreed;
            if (tickets && forum)
                return Card(StepsHeadingKey, StepsWaitingKey,
                    (TicketsKey, AskTickets), (ForumKey, AskForum), (CloseKey, CloseCard));
            if (tickets)
                return Card(StepsHeadingKey, StepsWaitingKey, (TicketsKey, AskTickets), (CloseKey, CloseCard));
            if (forum)
                return Card(StepsHeadingKey, StepsWaitingKey, (ForumKey, AskForum), (CloseKey, CloseCard));
            return Card(StepsHeadingKey, StepsWaitingKey, (CloseKey, CloseCard));
        }

        private void Hear()
        {
            if (!At(StepsStop)) return;
            heard = true;
            Settle(HeardKey);
        }

        private void AskTickets()
        {
            if (!At(StepsStop) || !argued || !warehouseBooked || boycott) return;
            ticketsAsked = true;
            Settle(TicketsReplyKey);
        }

        private void AskForum()
        {
            if (!At(StepsStop) || !argued || boycott) return;
            boatmenAgreed = true;
            Settle(ForumReplyKey);
        }

        // ------------------------------------------------------------ backstage

        private RpgStoryChoiceCardView BackstageCard()
        {
            if (!heard)
                return Card(BackstageHeadingKey, BackstageClosedKey, (CloseKey, CloseCard));
            if (!originalRead && !cutRead)
                return Card(BackstageHeadingKey, BackstageBodyKey,
                    (OriginalKey, ReadOriginal), (CutKey, ReadCut), (CloseKey, CloseCard));
            if (!originalRead)
                return Card(BackstageHeadingKey, BackstageBodyKey, (OriginalKey, ReadOriginal), (CloseKey, CloseCard));
            if (!cutRead)
                return Card(BackstageHeadingKey, BackstageBodyKey, (CutKey, ReadCut), (CloseKey, CloseCard));
            if (!rehearsal)
                return Card(BackstageHeadingKey, BackstageBodyKey, (RehearsalKey, WatchRehearsal), (CloseKey, CloseCard));
            if (!argued)
            {
                // The White Reed line is hers to hear only if that night happened.
                bool whiteReed = ST01RegionalStoryFacts.TryRead(getInt, out ST01RegionalOutcome outcome) &&
                    outcome.Departure.HasValue;
                return whiteReed
                    ? Card(LiuLingHeadingKey, ArgueBodyKey, (WhiteReedLineKey, () => Argue(WhiteReedAfterKey)),
                        (DoorplatesLineKey, () => Argue(DoorplatesAfterKey)), (CloseKey, CloseCard))
                    : Card(LiuLingHeadingKey, ArgueBodyKey,
                        (DoorplatesLineKey, () => Argue(DoorplatesAfterKey)), (CloseKey, CloseCard));
            }
            bool manager = !managerAgreed && !boycott;
            if (ChoosableWayReady)
                return manager
                    ? Card(LiuLingHeadingKey, ReadyKey, (DecideKey, Decide), (ManagerKey, AskManager), (CloseKey, CloseCard))
                    : Card(LiuLingHeadingKey, ReadyKey, (DecideKey, Decide), (CloseKey, CloseCard));
            return manager
                ? Card(LiuLingHeadingKey, PrepareKey, (ManagerKey, AskManager), (CloseKey, CloseCard))
                : Card(LiuLingHeadingKey, PrepareKey, (CloseKey, CloseCard));
        }

        private void ReadOriginal()
        {
            if (!At(BackstageStop) || !heard) return;
            originalRead = true;
            Settle(OriginalReadKey);
        }

        private void ReadCut()
        {
            if (!At(BackstageStop) || !heard) return;
            cutRead = true;
            Settle(CutReadKey);
        }

        private void WatchRehearsal()
        {
            if (!At(BackstageStop) || !originalRead || !cutRead) return;
            rehearsal = true;
            Settle(RehearsalSeenKey);
        }

        private void Argue(string after)
        {
            if (!At(BackstageStop) || !rehearsal) return;
            argued = true;
            Settle(after);
        }

        private void AskManager()
        {
            if (!At(BackstageStop) || !argued || boycott) return;
            managerAgreed = true;
            Settle(ManagerReplyKey);
        }

        /// <summary>Show her what was prepared: the ST-01 choice replaces this card.</summary>
        private void Decide()
        {
            StopPanel holder = panel;
            if (!At(BackstageStop) || !ChoosableWayReady || holder == null ||
                !regional.TryOpenStory(ReturnRegionalStoryId.ST01JingwanTheater))
                return;
            ST01TheaterChoiceView view = ActiveChoiceView;
            if (view == null)
            {
                regional.CloseActiveStory();
                return;
            }
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            holder.Current = view;
            CloseCard();
            present?.Invoke(holder);
            RpgInputAdapter.SetUiContext();
        }

        // ------------------------------------------------------------ warehouse

        private RpgStoryChoiceCardView WarehouseCard()
        {
            if (warehouseBooked)
                return Card(WarehouseHeadingKey, BookedKey, (CloseKey, CloseCard));
            if (!argued || boycott)
                return Card(WarehouseHeadingKey, WarehouseEarlyKey, (CloseKey, CloseCard));
            return Card(WarehouseHeadingKey, WarehouseBodyKey, (BookKey, Book), (CloseKey, CloseCard));
        }

        private void Book()
        {
            if (!At(WarehouseStop) || !argued || boycott) return;
            warehouseBooked = true;
            Settle(BookedKey);
        }

        // ------------------------------------------------------------ portrait

        private RpgStoryChoiceCardView PortraitCard()
        {
            boycottArmed = false;
            if (boycott)
                return Card(PortraitHeadingKey, DeclaredKey, (CloseKey, CloseCard));
            if (!argued)
                return Card(PortraitHeadingKey, PortraitBodyKey, (CloseKey, CloseCard));
            return Card(PortraitHeadingKey, PortraitBodyKey, (ReadAloudKey, ReadAloud), (CloseKey, CloseCard));
        }

        // The first press says what cannot be taken back; the second reads.
        private void ReadAloud()
        {
            if (!At(PortraitStop) || !argued || !originalRead || !cutRead || boycott) return;
            if (!boycottArmed)
            {
                boycottArmed = true;
                ActiveCard?.ShowBody(ReadAloudConfirmKey);
                if (panel != null) relayout?.Invoke(panel);
                return;
            }
            boycott = true;
            Settle(DeclaredKey);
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

        // The step is done: its result, and the way back to the quay.
        private void Settle(string body)
        {
            RpgStoryChoiceCardView open = ActiveCard;
            if (open == null) return;
            open.ShowOutcome(body, CloseKey, CloseCard);
            // One choice is left: the road above the panel grows to meet it.
            if (panel != null) relayout?.Invoke(panel);
        }

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            boycottArmed = false;
            closing?.Dispose();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            ActiveChoiceView?.LayoutForViewportAspect(aspect);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseCard();
            regional.Dispose();
            panel = null;
            present = relayout = null;
        }

        /// <summary>
        /// The panel the quay holds open for one stop. The stage door hands
        /// its card over to the ST-01 choice without dropping the stop.
        /// </summary>
        private sealed class StopPanel : IRpgCampaignStopView
        {
            public IRpgCampaignStopView Current;
            public RectTransform Panel => Current?.Panel;
            public bool IsDisposed => Current == null || Current.IsDisposed;
            public void LayoutForViewportAspect(float aspect) => Current?.LayoutForViewportAspect(aspect);
        }
    }
}
