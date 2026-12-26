using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>What the M08 night town is doing now (M08LinchaoNightTown).</summary>
    public enum M08NightTownPhase
    {
        None = 0,
        /// <summary>Held, by day, behind a campaign panel the town did not open (the M08 workshop).</summary>
        Backdrop = 1,
        /// <summary>The player walks the town.</summary>
        Walking = 2,
        /// <summary>A town card (the gate refusal or the night's rest) is open.</summary>
        Card = 3,
        /// <summary>Held behind a campaign panel opened at a town spot (dock truth, notice, M09 berth table), or leaving for the ledger.</summary>
        Scene = 4,
        Released = 5,
        /// <summary>
        /// Night falls (after the workshop) or day breaks (after the rest)
        /// behind the transition curtain: the walk is held and takes no input.
        /// </summary>
        Curtain = 6
    }

    /// <summary>
    /// Linchao on the night after the M08 workshop, walked on foot between
    /// the workshop and the first world notice. The workshop panel plays
    /// over the town by day; once it is paid night falls and the player
    /// starts on the quay with Shen Li sitting on the quay steps. Three spots are open at
    /// once (RpgStageWalk.AddSpot): sitting down beside Shen Li opens the
    /// existing optional M08 dock truth; Aunt Jiang's gate in the West Lane
    /// turns in for the night; by day the dock notice board opens the M08
    /// first world notice. There is no marker on the quay: the night's goal
    /// points home. Turning in while Shen Li still waits (the dock truth can
    /// still open) stops at the gate with her own words and the night goes
    /// on; otherwise the player sleeps until daybreak and boatmen gather at
    /// the notice board.
    /// Nightfall after the workshop and daybreak after the rest play behind
    /// the Linchao transition curtain (RpgSceneTransitionCurtainDirector)
    /// when it exists: the town changes while the curtain is shut and the
    /// walk, held meanwhile, resumes once it opens. Without a director (edit
    /// mode) the change is instant; a title Continue never plays it.
    ///
    /// Once the notice is read the day goes on in the same town: the
    /// warehouse-door interaction (warehouse_door) opens the M09 berth table.
    /// Qi Que's portrait is optional presentation and never gates that stop.
    /// Aunt Jiang's
    /// gate, by day, leaves the town for the story ledger (WantsLedger), from
    /// which the player can set out on the campaign map. A title Continue
    /// after the notice and before the table starts the town here, by day.
    ///
    /// Presentation and scene evidence only. The owner (M06MineCampSceneHost)
    /// keeps the campaign entry and the Makinom store; the town writes no
    /// save key and no story fact. Shen Li's presence on the quay, the
    /// observed daybreak and reaching Qi Que's door are in-memory scene
    /// events: they belong to the M05 arrival the town began in, so a new
    /// arrival or a new town (title Continue) never inherits them.
    /// </summary>
    public sealed class M08LinchaoNightTown : IDisposable
    {
        public const string WalkName = "M08 Linchao night town";
        public const string QuayStepsMarker = "quay_steps";
        public const string NoticeBoardMarker = "quay_notice_board";
        public const string RestMarker = LinchaoDoorCast.WestLaneDoorMarker;
        public const string QuayStepsSpot = "m08.quay_steps";
        public const string RestSpot = "m08.rest";
        public const string NoticeBoardSpot = "m08.notice_board";
        public const string ShenLiKey = LinchaoDoorCast.ShenLiKey;
        /// <summary>Qi Que's warehouse door on the quay, where the M09 berth table opens.</summary>
        public const string QiQueMarker = LinchaoDoorCast.WarehouseDoorMarker;
        public const string QiQueKey = LinchaoDoorCast.QiQueKey;
        public const string QiQueSpot = "m08.qi_que";
        /// <summary>The HarborRepairer boatman beside the notice board is the shipwright.</summary>
        public const string ShipwrightKey = "m08_boatman_2";
        public const string ShipwrightSpot = "m08.shipwright";
        private static readonly Vector2Int ShipwrightApproachOffset = new Vector2Int(2, -1);
        /// <summary>Aunt Jiang's gate by day, after the notice: the story ledger.</summary>
        public const string LedgerSpot = "m08.ledger";

        public const string NightGoalKey = "walk.m08.night.goal";
        public const string QuayGoalKey = "walk.m08.quay.goal";
        public const string BoardGoalKey = "walk.m08.board.goal";
        public const string QuayArriveKey = "walk.m08.quay.arrive";
        public const string RestArriveKey = "walk.m08.rest.arrive";
        public const string BoardArriveKey = "walk.m08.board.arrive";
        public const string RestTitleKey = "walk.m08.rest.title";
        public const string RestBodyKey = "walk.m08.rest.body";
        public const string RefusalBodyKey = "walk.m08.refusal.body";
        public const string QiQueGoalKey = "walk.m08.qi_que.goal";
        public const string QiQueArriveKey = "walk.m08.qi_que.arrive";
        public const string LedgerArriveKey = "walk.m08.ledger.arrive";
        public const string ShipwrightGoalKey = "walk.m09.shipwright_fee.goal";
        public const string ShipwrightArriveKey = "walk.m09.shipwright_fee.arrive";
        public const string ShipwrightFeeHeadingKey = "m09.shipwright_fee.heading";
        public const string ShipwrightFeeBodyKey = "m09.shipwright_fee.body";
        /// <summary>RC-03: the short-haul boat for Baiji Island below the quay steps, by day after the notice.</summary>
        public const string BaijiBoatSpot = "m09.baiji_boat";
        public const string BaijiBoatArriveKey = "walk.m09.baiji_boat.arrive";
        /// <summary>RC-04: Qi Que's boat for the Ding Yue reef, at the west end of the quay, by day after the notice.</summary>
        public const string ReefBoatSpot = "m09.reef_boat";
        public const string ReefBoatArriveKey = "walk.m09.reef_boat.arrive";
        /// <summary>West along the quay from the steps, at a bollard where the fishing boats tie up.</summary>
        public static readonly Vector2Int ReefBoatOffset = new Vector2Int(-12, 0);

        /// <summary>The player starts on the quay a few steps east of Shen Li, out of her reach.</summary>
        public static readonly Vector2Int SpawnOffset = new Vector2Int(3, 0);

        // The Linchao curtain that hides nightfall and daybreak: it closes,
        // holds shut while the town changes, then opens on the new time.
        public const float CurtainCloseSeconds = 0.28f;
        public const float CurtainHoldSeconds = 0.30f;
        public const float CurtainOpenSeconds = 0.40f;
        /// <summary>The longest the walk waits for a curtain that stalls or is restarted by someone else.</summary>
        public const float CurtainTimeoutSeconds = 2.5f;
        private const float MaxCurtainFrameSeconds = 0.05f;

        /// <summary>
        /// The curtain director, or null to change the time at once (edit
        /// mode has no Instance). Tests substitute a director they step.
        /// </summary>
        internal static Func<RpgSceneTransitionCurtainDirector> CurtainSource = DefaultCurtainSource;

        internal static RpgSceneTransitionCurtainDirector DefaultCurtainSource() =>
            RpgSceneTransitionCurtainDirector.Instance;

        /// <summary>The boatmen round the notice board by day, keyed by name.</summary>
        public static readonly string[] BoatmanKeys = { "m08_boatman_1", "m08_boatman_2", "m08_boatman_3" };
        // Cells relative to the notice-board marker: either side of the
        // board front and one behind the west one; the front stays open.
        private static readonly Vector2Int[] BoatmanOffsets =
        {
            new Vector2Int(-1, 0), new Vector2Int(2, 0), new Vector2Int(-1, -1),
        };

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> dockTruthOpenable;
        private readonly Func<bool> openDockTruth;
        private readonly Func<bool> openNotice;
        private readonly Func<bool> openBerthTable;
        private readonly Func<bool> openShipwrightFee;
        private readonly Func<bool> baijiBoatOffered;
        private readonly Func<bool> reefBoatOffered;
        private readonly int nightArrival;
        private LinchaoTownWalk walk;
        private M08NightTownCardView card;
        private bool cardIsRest;
        private M08NightTownPhase phase;
        private int? daybreakArrival;
        // The arrival in which this town has seen the notice read (by day).
        private int? quayDayArrival;
        // The arrival in which the player sat down at Qi Que's door; only
        // while that scene holds the town.
        private int? qiQueArrival;
        // The arrival in which the player approached the shipwright on the split route.
        private int? shipwrightArrival;
        private bool leavingForLedger;
        private bool boardingForBaiji;
        private bool boardingForReef;
        private bool refusalShown;
        private bool sceneAtQuay;
        private bool disposed;
        // The curtain playing over a time change, and whether that change
        // (daybreak, else nightfall) still waits for the curtain to shut.
        private RpgSceneTransitionCurtainDirector curtain;
        private bool curtainChangePending;
        private bool curtainIsDaybreak;
        private float curtainElapsed;

        public M08NightTownPhase Phase => phase;
        public LinchaoTownWalk Walk => walk != null ? walk : null;
        public LinchaoSquareWorld World => walk != null ? walk.World : null;
        public M08NightTownCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        // A town whose world was destroyed under a live walk is gone too:
        // the walk stops updating, so the owner must see it and recover.
        public bool IsDisposed => disposed || walk == null || walk.World == null || walk.World.IsDisposed;
        /// <summary>The player has control (not while an interaction hands off to its scene).</summary>
        public bool IsWalking => !IsDisposed && phase == M08NightTownPhase.Walking && !walk.HasArrived;
        public bool HasCard => !IsDisposed && phase == M08NightTownPhase.Card && ActiveCard != null;
        /// <summary>Held behind a campaign panel (the workshop, the dock truth or the notice).</summary>
        public bool IsHoldingForPanel =>
            !IsDisposed && (phase == M08NightTownPhase.Backdrop || phase == M08NightTownPhase.Scene);
        public bool IsBackdrop => !IsDisposed && phase == M08NightTownPhase.Backdrop;
        /// <summary>Night falls or day breaks behind the curtain; the owner calls TickCurtain each frame.</summary>
        public bool IsInCurtain => !IsDisposed && phase == M08NightTownPhase.Curtain;
        /// <summary>True once the player turned in and woke to daylight in this town, or it began after the notice.</summary>
        public bool IsDay => daybreakArrival.HasValue || quayDayArrival.HasValue;

        /// <summary>
        /// The first world notice has been read and the day goes on in this
        /// town, in the M05 arrival it began in: Qi Que waits at her door.
        /// </summary>
        public bool IsAfterNotice =>
            !IsDisposed && quayDayArrival.HasValue &&
            getInt(M05LandingFacts.ArrivalSequenceKey) == quayDayArrival.Value;

        /// <summary>True while a split-route arrival still needs the shipwright's quoted fee.</summary>
        private static bool IsShipwrightFeePathPending(Func<string, int> read, Func<bool> openFee)
        {
            return openFee != null &&
                M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division) &&
                division == M08ShenDivision.SplitPaths &&
                M09BerthTableFacts.TryReadShipwrightFeePaidInWorld(read, out bool paid) && !paid;
        }

        private bool NeedsShipwrightFeePath => IsShipwrightFeePathPending(getInt, openShipwrightFee);

        /// <summary>The player has approached the shipwright's post beside the notice board on this arrival.</summary>
        public bool AtShipwright
        {
            get
            {
                if (!IsAfterNotice || !shipwrightArrival.HasValue ||
                    phase != M08NightTownPhase.Scene || !NeedsShipwrightFeePath)
                    return false;
                LinchaoSquareWorld world = World;
                return world != null && !world.IsDisposed && world.TimeOfDay == LinchaoTimeOfDay.Day &&
                    world.Map != null && world.Map.TryGetMarker(NoticeBoardMarker, out _) &&
                    getInt(M05LandingFacts.ArrivalSequenceKey) == shipwrightArrival.Value;
            }
        }

        public bool ShipwrightFeePaidInWorld
        {
            get
            {
                if (!IsAfterNotice ||
                    !M09BerthTableFacts.TryReadShipwrightFeePaidInWorld(getInt, out bool paid))
                    return false;
                return paid && getInt(M05LandingFacts.ArrivalSequenceKey) == nightArrival;
            }
        }

        /// <summary>
        /// The player reached Qi Que's warehouse door, by day, after the
        /// notice, in this arrival, and that scene still holds the live town.
        /// A missing character portrait does not invalidate the location.
        /// </summary>
        public bool AtSecondBatchTable
        {
            get
            {
                if (!IsAfterNotice || !qiQueArrival.HasValue || phase != M08NightTownPhase.Scene)
                    return false;
                LinchaoSquareWorld world = World;
                return world != null && !world.IsDisposed && world.TimeOfDay == LinchaoTimeOfDay.Day &&
                    getInt(M05LandingFacts.ArrivalSequenceKey) == qiQueArrival.Value;
            }
        }

        /// <summary>
        /// The player went to Aunt Jiang's gate by day to open the story
        /// ledger. The owner releases the town and opens the ledger.
        /// </summary>
        public bool WantsLedger => !IsDisposed && phase == M08NightTownPhase.Scene && leavingForLedger;
        /// <summary>
        /// The player went down the quay steps to the Baiji boat (RC-03). The
        /// owner shows the boat card over the held town; keeping on walking
        /// resumes it (TryResumeWalking).
        /// </summary>
        public bool WantsBaijiBoat => !IsDisposed && phase == M08NightTownPhase.Scene && boardingForBaiji;
        /// <summary>
        /// The player went west along the quay to Qi Que's boat for the reef
        /// (RC-04). The owner shows the boat card over the held town; keeping
        /// on walking resumes it (TryResumeWalking).
        /// </summary>
        public bool WantsReefBoat => !IsDisposed && phase == M08NightTownPhase.Scene && boardingForReef;
        /// <summary>True once the player was stopped at the gate this night.</summary>
        public bool RefusalShown => refusalShown;

        /// <summary>Shen Li sits on the quay steps in this live town (ReturnMidgameFlowContext.ShenLiPresentAtDock).</summary>
        public bool ShenLiOnQuay
        {
            get
            {
                LinchaoSquareWorld world = IsDisposed ? null : World;
                return world != null && !world.IsDisposed && world.HasResidentAt(ShenLiKey);
            }
        }

        /// <summary>
        /// The player slept until daylight in this town during the current M05
        /// arrival (ReturnMidgameFlowContext.RealDaybreakObserved).
        /// </summary>
        public bool RealDaybreakObserved
        {
            get
            {
                if (IsDisposed || !daybreakArrival.HasValue)
                    return false;
                LinchaoSquareWorld world = World;
                return world != null && !world.IsDisposed && world.TimeOfDay == LinchaoTimeOfDay.Day &&
                    getInt(M05LandingFacts.ArrivalSequenceKey) == daybreakArrival.Value;
            }
        }

        private M08LinchaoNightTown(Transform parent, Func<string, int> getInt, Func<bool> dockTruthOpenable,
            Func<bool> openDockTruth, Func<bool> openNotice, Func<bool> openBerthTable,
            Func<bool> openShipwrightFee, Func<bool> baijiBoatOffered, Func<bool> reefBoatOffered, int nightArrival)
        {
            this.baijiBoatOffered = baijiBoatOffered;
            this.reefBoatOffered = reefBoatOffered;
            this.parent = parent;
            this.getInt = getInt;
            this.dockTruthOpenable = dockTruthOpenable;
            this.openDockTruth = openDockTruth;
            this.openNotice = openNotice;
            this.openBerthTable = openBerthTable;
            this.openShipwrightFee = openShipwrightFee;
            this.nightArrival = nightArrival;
        }

        /// <summary>
        /// Build the town with the player on the quay. With holdAsBackdrop
        /// the player stands still in the daytime town, framed above the
        /// panel the owner opens next (the workshop), and night falls when
        /// the walk resumes; otherwise the walk starts at once, at night. dockTruthOpenable is the refusal rule
        /// (ReturnMidgameFlowHost.CanOpenOptionalDockTruth: the saved facts
        /// and Shen Li placed on the quay, never the player's distance).
        /// Null when the voyage has no arrival or the town assets are
        /// missing; the owner then goes on without the town.
        /// With noticeAlreadyRead (a Continue after the notice, before the
        /// M09 table) the walk starts by day. On SplitPaths, an unpaid
        /// shipwright quote is settled at the notice board first; otherwise
        /// Qi Que is the next stop. openShipwrightFee owns that quote card,
        /// while openBerthTable opens the table at her door. While
        /// baijiBoatOffered holds, the RC-03 boat for Baiji Island waits below
        /// the quay steps by day (WantsBaijiBoat), and while reefBoatOffered
        /// holds Qi Que's RC-04 boat for the reef waits at the west end of the
        /// quay (WantsReefBoat).
        /// </summary>
        public static M08LinchaoNightTown Begin(Transform parent, Func<string, int> getInt,
            Func<bool> dockTruthOpenable, Func<bool> openDockTruth, Func<bool> openNotice, bool holdAsBackdrop,
            Func<bool> openBerthTable = null, bool noticeAlreadyRead = false, Func<bool> openShipwrightFee = null,
            Func<bool> baijiBoatOffered = null, Func<bool> reefBoatOffered = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (dockTruthOpenable == null) throw new ArgumentNullException(nameof(dockTruthOpenable));
            if (openDockTruth == null) throw new ArgumentNullException(nameof(openDockTruth));
            if (openNotice == null) throw new ArgumentNullException(nameof(openNotice));
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0)
                return null;

            if (noticeAlreadyRead && holdAsBackdrop)
                throw new ArgumentException("A town after the notice is never a workshop backdrop.");
            var town = new M08LinchaoNightTown(parent, getInt, dockTruthOpenable, openDockTruth, openNotice,
                openBerthTable, openShipwrightFee, baijiBoatOffered, reefBoatOffered, arrival);
            bool needsShipwrightFee = noticeAlreadyRead && IsShipwrightFeePathPending(getInt, openShipwrightFee);
            string goal = noticeAlreadyRead
                ? (needsShipwrightFee ? ShipwrightGoalKey : QiQueGoalKey)
                : NightGoalKey;
            LinchaoTownWalk walk = LinchaoTownWalk.BeginAtSpots(parent, WalkName, QuayStepsMarker, SpawnOffset,
                Text(goal, RpgUiLocalization.English), Text(goal, RpgUiLocalization.Chinese));
            if (walk == null)
            {
                town.Dispose();
                return null;
            }
            town.walk = walk;
            try
            {
                LinchaoSquareWorld world = walk.World;
                if (world == null)
                {
                    town.Dispose();
                    return null;
                }
                if (world.Map.TryGetMarker(QuayStepsMarker, out Vector2Int steps))
                    walk.FaceToward(steps);
                // Weeks after the memorial day: an ordinary working town on
                // every branch (workshop day, night, morning quay), so the
                // boatmen at the notice board are the only gathering.
                world.SetFestivalOver(true);
                if (noticeAlreadyRead)
                {
                    // The morning after the notice: no night falls again.
                    // The caller offers the spots right after Begin returns.
                    world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                    town.EnterQuayDay(world, arrival);
                    town.phase = M08NightTownPhase.Walking;
                }
                else if (holdAsBackdrop)
                {
                    // The workshop is a day in town ("Daytime in the Linchao
                    // lanes"), with Shen Li at the bench: the night falls,
                    // and she goes down to the steps, once it is paid.
                    world.SetTimeOfDay(LinchaoTimeOfDay.Day);
                    walk.HoldHere();
                    town.phase = M08NightTownPhase.Backdrop;
                }
                else
                {
                    // The quay-steps spot depends on the host's view of this
                    // town, which only exists once Begin returns: the host
                    // calls RefreshSpots right after the assignment.
                    town.FallNight(world);
                    town.phase = M08NightTownPhase.Walking;
                }
            }
            catch
            {
                town.Dispose();
                throw;
            }
            return town;
        }

        private void FallNight(LinchaoSquareWorld world)
        {
            world.SetTimeOfDay(LinchaoTimeOfDay.Night);
            PlaceShenLi(world);
        }

        // Shen Li waits on the steps on every route, until she has had her
        // say: a saved (or half-saved) dock-truth reply means she is not
        // waiting there any more.
        private void PlaceShenLi(LinchaoSquareWorld world)
        {
            if (getInt(M08DockTruthFacts.ConfirmedKey) != 0 ||
                getInt(M08DockTruthFacts.ShenRelationResponseKey) != 0)
                return;
            Sprite sprite = RpgPixelArtManifest.LoadDefault()?.ShenLiBridgeIdle;
            if (sprite != null)
                world.AddResident(QuayStepsMarker, 0, ShenLiKey, sprite, Color.white, false);
        }

        // The notice has been read: the day goes on in this town. Try to place
        // Qi Que at her warehouse door, but keep the door usable without art.
        private void EnterQuayDay(LinchaoSquareWorld world, int arrival)
        {
            quayDayArrival = arrival;
            world.RemoveResident(ShenLiKey);
            LinchaoDoorCast.StandAt(world, QiQueMarker);
            if (!world.HasResidentAt(BoatmanKeys[0]))
                PlaceBoatmen(world);
        }

        private bool NoticeRead() => M08FirstWorldNoticeFacts.TryRead(getInt, out bool read) && read;

        public void RefreshSpots()
        {
            if (IsDisposed)
                return;
            bool day = IsDay;
            bool afterNotice = IsAfterNotice;
            if (!day && dockTruthOpenable())
                walk.AddSpot(QuayStepsSpot, QuayStepsMarker, Vector2Int.zero,
                    Text(QuayArriveKey, RpgUiLocalization.English), Text(QuayArriveKey, RpgUiLocalization.Chinese),
                    OnQuaySteps);
            else
                walk.RemoveSpot(QuayStepsSpot);
            if (!day)
                walk.AddSpot(RestSpot, RestMarker, Vector2Int.zero,
                    Text(RestArriveKey, RpgUiLocalization.English), Text(RestArriveKey, RpgUiLocalization.Chinese),
                    OnRest);
            else
                walk.RemoveSpot(RestSpot);
            if (day && !afterNotice)
                walk.AddSpot(NoticeBoardSpot, NoticeBoardMarker, Vector2Int.zero,
                    Text(BoardArriveKey, RpgUiLocalization.English), Text(BoardArriveKey, RpgUiLocalization.Chinese),
                    OnNoticeBoard);
            else
                walk.RemoveSpot(NoticeBoardSpot);
            // Only when Shen Li has gone her own way does the player settle
            // the shipwright's quoted fee personally before the M09 table.
            // The quay post remains a valid target if the optional boatman sprite is missing.
            if (afterNotice && NeedsShipwrightFeePath)
                walk.AddSpot(ShipwrightSpot, NoticeBoardMarker, ShipwrightApproachOffset,
                    Text(ShipwrightArriveKey, RpgUiLocalization.English),
                    Text(ShipwrightArriveKey, RpgUiLocalization.Chinese), OnShipwright);
            else
                walk.RemoveSpot(ShipwrightSpot);

            // Qi Que's door is the next stop only after any split-route
            // shipwright quote has been settled.
            // The warehouse door is the interaction target; Qi Que's portrait is
            // optional presentation and must never gate access to the M09 table.
            if (afterNotice && !NeedsShipwrightFeePath && openBerthTable != null)
                walk.AddSpot(QiQueSpot, QiQueMarker, Vector2Int.zero,
                    Text(QiQueArriveKey, RpgUiLocalization.English), Text(QiQueArriveKey, RpgUiLocalization.Chinese),
                    OnQiQue);
            else
                walk.RemoveSpot(QiQueSpot);
            // RC-03: the Baiji boat waits below the steps while the case is open.
            if (afterNotice && baijiBoatOffered != null && baijiBoatOffered())
                walk.AddSpot(BaijiBoatSpot, QuayStepsMarker, Vector2Int.zero,
                    Text(BaijiBoatArriveKey, RpgUiLocalization.English),
                    Text(BaijiBoatArriveKey, RpgUiLocalization.Chinese), OnBaijiBoat);
            else
                walk.RemoveSpot(BaijiBoatSpot);
            // RC-04: Qi Que's boat and her chart at the west end of the quay.
            if (afterNotice && reefBoatOffered != null && reefBoatOffered())
                walk.AddSpot(ReefBoatSpot, QuayStepsMarker, ReefBoatOffset,
                    Text(ReefBoatArriveKey, RpgUiLocalization.English),
                    Text(ReefBoatArriveKey, RpgUiLocalization.Chinese), OnReefBoat);
            else
                walk.RemoveSpot(ReefBoatSpot);
            if (afterNotice)
                walk.AddSpot(LedgerSpot, RestMarker, Vector2Int.zero,
                    Text(LedgerArriveKey, RpgUiLocalization.English), Text(LedgerArriveKey, RpgUiLocalization.Chinese),
                    OnLedger);
            else
                walk.RemoveSpot(LedgerSpot);
        }

        /// <summary>The objective's key for the current state of the night.</summary>
        public string GoalKey =>
            IsAfterNotice ? (NeedsShipwrightFeePath ? ShipwrightGoalKey : QiQueGoalKey)
            : IsDay ? BoardGoalKey
            : refusalShown && dockTruthOpenable() ? QuayGoalKey
            : NightGoalKey;

        /// <summary>
        /// The owner calls this once the campaign panel the town was held
        /// behind has closed: the walk goes on with the spots and goal of
        /// the current state. False when the town is not held for a panel.
        /// </summary>
        public bool TryResumeWalking()
        {
            if (IsDisposed || card != null)
                return false;
            // The walk comes back by itself once the curtain opens.
            if (phase == M08NightTownPhase.Walking || phase == M08NightTownPhase.Curtain)
                return true;
            if (phase != M08NightTownPhase.Backdrop && phase != M08NightTownPhase.Scene)
                return false;
            return ResumeWalking();
        }

        /// <summary>
        /// A town card that was destroyed without Continue (e.g. its canvas
        /// went away) gives the walk back without its outcome: no daybreak.
        /// </summary>
        public bool TryRecoverLostCard()
        {
            if (IsDisposed || phase != M08NightTownPhase.Card || ActiveCard != null)
                return false;
            card = null;
            return ResumeWalking();
        }

        private bool ResumeWalking()
        {
            if (IsDisposed || !walk.IsHolding)
                return false;
            LinchaoSquareWorld world = World;
            // The workshop is paid: night falls over the town it played in,
            // behind the curtain when there is one.
            if (phase == M08NightTownPhase.Backdrop && world != null && !world.IsDisposed && !IsDay)
            {
                if (TryBeginCurtain(daybreak: false))
                    return true;
                FallNight(world);
            }
            // She gets up with the player once her reply is saved.
            if (sceneAtQuay && world != null &&
                M08DockTruthFacts.TryRead(getInt, out M08DockTruthResponse? reply) && reply.HasValue)
                world.RemoveResident(ShenLiKey);
            sceneAtQuay = false;
            // Walking away from Qi Que's door (or the gate) ends that scene.
            qiQueArrival = null;
            shipwrightArrival = null;
            leavingForLedger = false;
            boardingForBaiji = false;
            boardingForReef = false;
            // The notice was read at the board this morning: walk on to Qi Que.
            if (!quayDayArrival.HasValue && world != null && !world.IsDisposed &&
                RealDaybreakObserved && NoticeRead())
                EnterQuayDay(world, daybreakArrival.Value);
            RefreshSpots();
            string key = GoalKey;
            if (!walk.ResumeWalk(Text(key, RpgUiLocalization.English), Text(key, RpgUiLocalization.Chinese)))
                return false;
            phase = M08NightTownPhase.Walking;
            return true;
        }

        // ------------------------------------------------------------ spots

        private void OnQuaySteps()
        {
            if (IsDisposed)
                return;
            phase = M08NightTownPhase.Scene;
            sceneAtQuay = true;
            FaceMarker(QuayStepsMarker, Vector2Int.zero);
            if (!openDockTruth())
                ResumeWalking();
        }

        private void OnRest()
        {
            if (IsDisposed)
                return;
            if (IsDay)
            {
                ResumeWalking();
                return;
            }
            FaceMarker(RestMarker, Vector2Int.up);
            bool refuse = dockTruthOpenable();
            if (refuse)
                refusalShown = true;
            ShowCard(refuse ? null : RestTitleKey, refuse ? RefusalBodyKey : RestBodyKey, !refuse);
        }

        private void OnNoticeBoard()
        {
            if (IsDisposed)
                return;
            if (!RealDaybreakObserved)
            {
                ResumeWalking();
                return;
            }
            phase = M08NightTownPhase.Scene;
            FaceMarker(NoticeBoardMarker, Vector2Int.up);
            if (!openNotice())
                ResumeWalking();
        }

        private void OnShipwright()
        {
            if (IsDisposed || !IsAfterNotice || !NeedsShipwrightFeePath)
            {
                ResumeWalking();
                return;
            }

            phase = M08NightTownPhase.Scene;
            shipwrightArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            FaceMarker(NoticeBoardMarker, BoatmanOffsets[1]);
            if (!AtShipwright || !openShipwrightFee())
                ResumeWalking();
        }

        private void OnQiQue()
        {
            if (IsDisposed)
                return;
            if (!IsAfterNotice || NeedsShipwrightFeePath || openBerthTable == null)
            {
                ResumeWalking();
                return;
            }
            phase = M08NightTownPhase.Scene;
            qiQueArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            // Face the optional resident when present; otherwise the door marker
            // still supplies a valid interaction scene with no portrait.
            if (!LinchaoDoorCast.FaceSpeaker(walk, QiQueMarker))
                FaceMarker(QiQueMarker, new Vector2Int(LinchaoDoorCast.SpeakerOffset, 0));
            if (!openBerthTable())
                ResumeWalking();
        }

        private void OnLedger()
        {
            if (IsDisposed)
                return;
            if (!IsAfterNotice)
            {
                ResumeWalking();
                return;
            }
            phase = M08NightTownPhase.Scene;
            leavingForLedger = true;
            FaceMarker(RestMarker, Vector2Int.up);
        }

        private void OnBaijiBoat()
        {
            if (IsDisposed)
                return;
            if (!IsAfterNotice || baijiBoatOffered == null || !baijiBoatOffered())
            {
                ResumeWalking();
                return;
            }
            phase = M08NightTownPhase.Scene;
            boardingForBaiji = true;
            FaceMarker(QuayStepsMarker, Vector2Int.down);
        }

        private void OnReefBoat()
        {
            if (IsDisposed)
                return;
            if (!IsAfterNotice || reefBoatOffered == null || !reefBoatOffered())
            {
                ResumeWalking();
                return;
            }
            phase = M08NightTownPhase.Scene;
            boardingForReef = true;
            FaceMarker(QuayStepsMarker, ReefBoatOffset + Vector2Int.down);
        }

        private void FaceMarker(string marker, Vector2Int offset)
        {
            LinchaoSquareWorld world = World;
            if (world != null && world.Map != null && world.Map.TryGetMarker(marker, out Vector2Int cell))
                walk.FaceToward(cell + offset);
        }

        // ------------------------------------------------------------ cards

        private void ShowCard(string headingKey, string bodyKey, bool rest)
        {
            card?.Dispose();
            cardIsRest = rest;
            phase = M08NightTownPhase.Card;
            card = new M08NightTownCardView(parent, headingKey, bodyKey, OnCardContinue);
        }

        private void OnCardContinue()
        {
            if (IsDisposed)
                return;
            bool rest = cardIsRest;
            M08NightTownCardView closing = card;
            card = null;
            closing?.Dispose();
            if (rest && CanBreakDay())
            {
                if (TryBeginCurtain(daybreak: true))
                    return;
                BreakDay();
            }
            ResumeWalking();
        }

        // ---------------------------------------------------------- curtain

        // Close the curtain over a time change; false (change at once) when
        // there is no live director to play it.
        private bool TryBeginCurtain(bool daybreak)
        {
            RpgSceneTransitionCurtainDirector director = CurtainSource != null ? CurtainSource() : null;
            if (director == null || !director.enabled || !director.gameObject.activeInHierarchy)
                return false;
            director.TriggerTransition(TransitionCurtainMood.TideMist,
                CurtainCloseSeconds, CurtainHoldSeconds, CurtainOpenSeconds);
            if (!director.IsTransitioning)
                return false;
            curtain = director;
            curtainChangePending = true;
            curtainIsDaybreak = daybreak;
            curtainElapsed = 0f;
            phase = M08NightTownPhase.Curtain;
            return true;
        }

        /// <summary>
        /// The owner calls this every frame while IsInCurtain. The time
        /// changes once the curtain is shut and the walk resumes once it has
        /// opened. A curtain that is destroyed, cancelled or stalls past
        /// CurtainTimeoutSeconds still changes the time and gives the walk
        /// back, so the player is never stranded behind it.
        /// </summary>
        public void TickCurtain(float deltaSeconds)
        {
            if (!IsInCurtain)
                return;
            // One frame counts for at most MaxCurtainFrameSeconds, as in the
            // director, so a long hitch cannot cut the curtain short.
            if (deltaSeconds > 0f)
                curtainElapsed += Mathf.Min(deltaSeconds, MaxCurtainFrameSeconds);
            RpgSceneTransitionCurtainDirector director = curtain;
            bool playing = director != null && director.IsTransitioning;
            bool shut = playing && director.Phase != TransitionCurtainPhase.Closing;
            bool timedOut = curtainElapsed >= CurtainTimeoutSeconds;
            if (curtainChangePending && (shut || !playing || timedOut))
                ApplyCurtainChange();
            if (playing && !timedOut)
                return;
            curtain = null;
            if (!ResumeWalking())
            {
                // The walk cannot come back: hand the town to the owner as a
                // held scene with no panel, which it resumes or releases.
                phase = M08NightTownPhase.Scene;
            }
        }

        private void ApplyCurtainChange()
        {
            curtainChangePending = false;
            if (curtainIsDaybreak)
            {
                BreakDay();
                return;
            }
            LinchaoSquareWorld world = World;
            if (world != null && !world.IsDisposed && !IsDay)
                FallNight(world);
        }

        // The player slept at Aunt Jiang's: the lamps go out over a morning
        // town and a few boatmen gather round the dock notice board. Only
        // for the arrival this night began in. The festival stays over (set
        // once in Begin), so daylight brings back stall-keepers, not a crowd.
        private bool CanBreakDay()
        {
            LinchaoSquareWorld world = World;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            return world != null && !world.IsDisposed && arrival >= 0 && arrival == nightArrival;
        }

        private void BreakDay()
        {
            if (!CanBreakDay())
                return;
            LinchaoSquareWorld world = World;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            world.RemoveResident(ShenLiKey);
            world.SetTimeOfDay(LinchaoTimeOfDay.Day);
            daybreakArrival = arrival;
            PlaceBoatmen(world);
        }

        private static void PlaceBoatmen(LinchaoSquareWorld world)
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null || world.Map == null || !world.Map.TryGetMarker(NoticeBoardMarker, out Vector2Int board))
                return;
            Sprite[] sprites = { art.OuterHarborFisher, art.HarborRepairer, art.RescueRiggerIdle };
            Color[] tints = { Color.white, new Color(0.9f, 0.95f, 1f), new Color(1f, 0.93f, 0.84f) };
            for (int i = 0; i < BoatmanKeys.Length; i++)
            {
                Vector2Int cell = board + BoatmanOffsets[i];
                // Face the board: the ones west of it look east.
                world.AddResidentAtCell(cell, BoatmanKeys[i], sprites[i], tints[i], BoatmanOffsets[i].x > 0);
            }
        }

        /// <summary>Lay the open card out for the screen shape.</summary>
        public void LayoutForViewportAspect(float aspect) => ActiveCard?.LayoutForViewportAspect(aspect);

        private static string Text(string key, string language) => RpgUiLocalization.Get(key, language);

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            phase = M08NightTownPhase.Released;
            qiQueArrival = null;
            shipwrightArrival = null;
            leavingForLedger = false;
            boardingForBaiji = false;
            boardingForReef = false;
            // A curtain already playing opens by itself over whatever comes next.
            curtain = null;
            curtainChangePending = false;
            M08NightTownCardView closing = card;
            card = null;
            closing?.Dispose();
            LinchaoTownWalk held = walk;
            walk = null;
            if (!ReferenceEquals(held, null))
                held.Release();
        }
    }
}
