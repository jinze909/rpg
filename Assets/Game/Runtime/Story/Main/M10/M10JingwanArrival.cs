using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>What the M10 arrival is doing now (M10JingwanArrival).</summary>
    public enum M10JingwanPhase
    {
        None = 0,
        /// <summary>The player walks Linchao on the morning after the M09 table.</summary>
        TownWalking = 1,
        /// <summary>Held at the ferry notice board behind the M10 notice.</summary>
        TownNotice = 2,
        /// <summary>The ferry deadline card is open over the town.</summary>
        FerryCard = 3,
        /// <summary>The sea-crossing card, over the town the boat is leaving.</summary>
        Crossing = 4,
        /// <summary>The player walks the Jingwan quay (or reads one of its stops).</summary>
        Quay = 5,
        /// <summary>Left the town at Aunt Jiang's gate for the story ledger.</summary>
        Ledger = 6,
        Released = 7
    }

    /// <summary>
    /// M10 on foot. After the M09 berth table the day goes on in Linchao:
    /// the third world notice hangs on the ferry notice board (the M10
    /// world-notice view opens there: AtLinchaoFerry), then the Jingwan
    /// ferry waits at the quay steps behind a deadline card (board now, or
    /// keep walking: there is no timer; Aunt Jiang's gate still opens the
    /// story ledger). Boarding crosses the strait to the
    /// Jingwan quay, where the registry desk stops Ruiya (or, when M09 did
    /// not bring her over, a Third Brigade miner the war-dead roll lists),
    /// Yi Lei's bench matches the name (ThreeRecordsMatched) and the merchants' hall door
    /// opens the M10 assembly (AtJingwanAssembly). Its Return ferries back
    /// to Linchao.
    ///
    /// Presentation and scene evidence only. The owner
    /// (M06MineCampSceneHost) keeps the campaign entry and the Makinom
    /// store: the notice and the assembly write their own facts. The
    /// registry visit and the matched name are in-memory scene events of
    /// the M05 arrival this walk began in; a Continue plays them again.
    /// </summary>
    public sealed class M10JingwanArrival : IDisposable
    {
        public const string WalkName = "M10 Linchao morning";
        public const string NoticeBoardMarker = M08LinchaoNightTown.NoticeBoardMarker;
        /// <summary>The Jingwan ferry ties up below the quay steps.</summary>
        public const string FerryMarker = M08LinchaoNightTown.QuayStepsMarker;
        public const string GateMarker = LinchaoDoorCast.WestLaneDoorMarker;
        public const string NoticeSpot = "m10.notice_board";
        public const string FerrySpot = "m10.ferry";
        public const string LedgerSpot = "m10.ledger";

        public const string BoardGoalKey = "walk.m10.board.goal";
        public const string BoardArriveKey = "walk.m10.board.arrive";
        public const string FerryGoalKey = "walk.m10.ferry.goal";
        public const string FerryArriveKey = "walk.m10.ferry.arrive";
        public const string LedgerArriveKey = "walk.m10.ledger.arrive";
        public const string FerryHeadingKey = "m10.ferry.heading";
        public const string FerryBodyKey = "m10.ferry.body";
        public const string BoardKey = "m10.ferry.board";
        public const string NotYetKey = "m10.ferry.not_yet";
        public const string CrossingHeadingKey = "m10.crossing.heading";
        public const string CrossingBodyKey = "m10.crossing.body";
        public const string LandKey = "m10.crossing.land";
        public const string RegistryGoalKey = "m10.jingwan.goal.registry";
        public const string BenchGoalKey = "m10.jingwan.goal.bench";
        public const string HallGoalKey = "m10.jingwan.goal.hall";
        /// <summary>Goal after the match while RC-02, ST-01 or ST-05 is still open
        /// on the quay: business is left before the hall. Names no place.</summary>
        public const string HallErrandsGoalKey = "m10.jingwan.goal.hall_errands";
        public const string RegistryHeadingKey = "m10.jingwan.registry.heading";
        public const string RegistryBodyKey = "m10.jingwan.registry.body";
        public const string BenchHeadingKey = "m10.jingwan.bench.heading";
        public const string BenchBodyKey = "m10.jingwan.bench.body";
        public const string OwnNameKey = "m10.jingwan.bench.own_name";
        public const string FamilyKey = "m10.jingwan.bench.family";
        public const string BerthKey = "m10.jingwan.bench.berth";
        public const string MatchedKey = "m10.jingwan.bench.matched";
        // Ruiya not on this crossing (M09 Deferred or NotRescued; SCENE_SCRIPT_M10
        // 二·补): a Third Brigade miner reported dead is held at the desk instead.
        public const string RegistryDeferredBodyKey = "m10.jingwan.registry.body_deferred";
        public const string RegistryNotRescuedBodyKey = "m10.jingwan.registry.body_not_rescued";
        public const string MinerBenchBodyKey = "m10.jingwan.bench.miner_body";
        public const string MinerNameKey = "m10.jingwan.bench.miner_name";
        public const string CampTagKey = "m10.jingwan.bench.camp_tag";
        public const string MinerMismatchKey = "m10.jingwan.bench.miner_mismatch";
        public const string MinerMatchedKey = "m10.jingwan.bench.miner_matched";
        // Companions at the bench (SCENE_SCRIPT_M10 一·补, 二·协助): each rules
        // out or points near a comparison without naming the right one.
        public const string OulinTagKey = "m10.jingwan.bench.oulin_tag";
        public const string ShenManifestKey = "m10.jingwan.bench.shen_manifest";
        /// <summary>A wrong comparison: the line goes to the back of the queue, retry at once.</summary>
        public const string MismatchKey = "m10.assembly.one_name.delay";
        public const string HallLockedKey = "m10.jingwan.hall.locked";
        /// <summary>Said once at the hall door while a quay case is still open:
        /// RC-02 at the intake window, ST-01 at the theater, ST-05 at doors 17
        /// and 18, or any mix of them.</summary>
        public const string HallIntakeOpenKey = "m10.jingwan.hall.intake_open";
        public const string HallTheaterOpenKey = "m10.jingwan.hall.theater_open";
        public const string HallBothOpenKey = "m10.jingwan.hall.both_open";
        public const string HallCourtyardOpenKey = "m10.jingwan.hall.courtyard_open";
        public const string HallIntakeCourtyardOpenKey = "m10.jingwan.hall.intake_courtyard_open";
        public const string HallTheaterCourtyardOpenKey = "m10.jingwan.hall.theater_courtyard_open";
        public const string HallAllOpenKey = "m10.jingwan.hall.all_open";
        public const string PastryKey = "m10.jingwan.pastry.body";
        public const string CloseKey = "m10.jingwan.close";
        public const int BoardChoice = 0;
        public const int NotYetChoice = 1;
        /// <summary>Bench choices, in card order; only the family's names match.</summary>
        public const int OwnNameChoice = 0, FamilyChoice = 1, BerthChoice = 2;
        /// <summary>The miner's bench, same order: only his camp tag matches (slot 2, as the family's).</summary>
        public const int CampTagChoice = FamilyChoice;

        public const string RegistryStop = RpgJingwanQuayPlace.RegistryStop;
        public const string BenchStop = RpgJingwanQuayPlace.BenchStop;
        public const string HallStop = RpgJingwanQuayPlace.HallStop;
        public const string PastryStop = RpgJingwanQuayPlace.PastryStop;

        /// <summary>The player starts on the quay a few steps east of the steps (as in M08).</summary>
        public static readonly Vector2Int SpawnOffset = M08LinchaoNightTown.SpawnOffset;

        /// <summary>
        /// Two early travellers stopped at the ferry notice board (SCENE_SCRIPT_M10:
        /// "早起赶船的人在告示前停下来"), keyed by name.
        /// </summary>
        public static readonly string[] TravellerKeys = { "m10_traveller_1", "m10_traveller_2" };
        // Cells relative to the notice-board marker: either side of the
        // board front (the M08 boatmen's cells), so the front stays open.
        internal static readonly Vector2Int[] TravellerOffsets =
        {
            new Vector2Int(-1, 0), new Vector2Int(2, 0),
        };

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> openNotice;
        private readonly Func<IRpgCampaignStopView> openAssembly;
        private readonly int arrival;
        // The quay's stories: ST-01's theater at the west end, and RC-02 at
        // Yi Lei's intake window and Shi Leng's shack once the name is matched.
        private readonly ST01JingwanTheaterVisit theater;
        private readonly RC02JingwanIntakeVisit intake;
        // ST-05's courtyard of doors 17 and 18 on the house row.
        private readonly ST05JingwanCourtyardVisit courtyard;
        private LinchaoTownWalk walk;
        private RpgStoryChoiceCardView card;
        private GameObject quayRoot;
        private M10JingwanPhase phase;
        private bool registryVisited;
        private bool hallReminded;
        private bool matched;
        private bool disposed;

        public M10JingwanPhase Phase => phase;
        public LinchaoTownWalk Walk => walk != null ? walk : null;
        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RpgMapPlayModeController Map { get; private set; }
        public RpgCampaignRoute Quay => Map != null ? Map.CampaignRoute : null;
        public bool RegistryVisited => registryVisited;
        /// <summary>ST-01's second encounter at the quay's west end (kept across ferry trips).</summary>
        public ST01JingwanTheaterVisit Theater => theater;
        /// <summary>RC-02 at the intake window and Shi Leng's shack (kept across ferry trips).</summary>
        public RC02JingwanIntakeVisit Intake => intake;
        /// <summary>ST-05 at the courtyard of doors 17 and 18 (kept across ferry trips).</summary>
        public ST05JingwanCourtyardVisit Courtyard => courtyard;

        private bool SameArrival => getInt(M05LandingFacts.ArrivalSequenceKey) == arrival;

        public bool IsDisposed
        {
            get
            {
                if (disposed) return true;
                switch (phase)
                {
                    case M10JingwanPhase.TownWalking:
                    case M10JingwanPhase.TownNotice:
                        return walk == null || walk.World == null || walk.World.IsDisposed;
                    case M10JingwanPhase.FerryCard:
                    case M10JingwanPhase.Crossing:
                        return ActiveCard == null;
                    case M10JingwanPhase.Quay:
                        return Map == null || Quay == null;
                    case M10JingwanPhase.Ledger:
                        return false;
                    default:
                        return true;
                }
            }
        }

        /// <summary>The player has control in the town.</summary>
        public bool IsWalkingTown => !IsDisposed && phase == M10JingwanPhase.TownWalking && !walk.HasArrived;
        public bool IsOnQuay => !IsDisposed && phase == M10JingwanPhase.Quay;
        public bool HasCard => !IsDisposed && (phase == M10JingwanPhase.FerryCard || phase == M10JingwanPhase.Crossing);
        public bool IsHeldForNotice => !IsDisposed && phase == M10JingwanPhase.TownNotice;
        public bool WantsLedger => !disposed && phase == M10JingwanPhase.Ledger;

        /// <summary>
        /// Held at the ferry notice board in the live town, in this arrival
        /// (ReturnFinaleFlowContext.AtLinchaoFerry).
        /// </summary>
        public bool AtLinchaoFerry => IsHeldForNotice && SameArrival;

        /// <summary>
        /// At the merchants' hall door on the live Jingwan quay, in this
        /// arrival (ReturnFinaleFlowContext.AtJingwanAssembly).
        /// </summary>
        public bool AtJingwanAssembly =>
            IsOnQuay && SameArrival && Quay.StopHere == HallStop;

        /// <summary>
        /// The held name (Ruiya, or the miner when she was not fetched) was
        /// matched at Yi Lei's bench in this arrival
        /// (ReturnFinaleFlowContext.ThreeRecordsMatched). Never saved.
        /// </summary>
        public bool ThreeRecordsMatched => !disposed && matched && SameArrival;

        /// <summary>
        /// Ruiya's M09 outcome, read through the berth table's own reader;
        /// an unsettled or unreadable record is Deferred (the script's default).
        /// </summary>
        public M09RuiyaOutcome RuiyaOutcome =>
            M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(getInt) ?? M09RuiyaOutcome.Deferred;

        /// <summary>Ruiya came over on this crossing: she is the one held at the registry.</summary>
        public bool RuiyaAboard => RuiyaOutcome == M09RuiyaOutcome.Rescued;

        internal static string RegistryBodyFor(M09RuiyaOutcome outcome) =>
            outcome == M09RuiyaOutcome.Rescued ? RegistryBodyKey
            : outcome == M09RuiyaOutcome.NotRescued ? RegistryNotRescuedBodyKey
            : RegistryDeferredBodyKey;

        /// <summary>
        /// The bench body: the three records, then Oulin on the miner's tag
        /// plate (Ruiya's papers have none), then Shen Li on the ship's
        /// manifest while she still travels with the player.
        /// </summary>
        internal static string BenchBodyFor(bool ruiyaAboard, bool shenLiAboard)
        {
            string body = ruiyaAboard ? BenchBodyKey
                : RpgStoryChoiceCardView.JoinBodyKeys(MinerBenchBodyKey, OulinTagKey);
            return shenLiAboard ? RpgStoryChoiceCardView.JoinBodyKeys(body, ShenManifestKey) : body;
        }

        /// <summary>Shen Li did not part ways at the M08 notice.</summary>
        internal bool ShenLiAboard =>
            M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out M08ShenDivision division) &&
            division == M08ShenDivision.ContinueTogether;

        /// <summary>The bench's three buttons in card order; slot FamilyChoice matches.</summary>
        internal static string[] BenchChoicesFor(bool ruiyaAboard) => ruiyaAboard
            ? new[] { OwnNameKey, FamilyKey, BerthKey }
            : new[] { MinerNameKey, CampTagKey, BerthKey };

        internal static string MismatchFor(bool ruiyaAboard) => ruiyaAboard ? MismatchKey : MinerMismatchKey;
        internal static string MatchedFor(bool ruiyaAboard) => ruiyaAboard ? MatchedKey : MinerMatchedKey;

        public string QuayGoalKey => QuayGoalFor(registryVisited, ThreeRecordsMatched, HallReminderKey);

        /// <summary>
        /// The quay goal: the registry desk, then Yi Lei's bench, then the
        /// hall. While the hall door would still warn about an open quay case
        /// (hallReminderKey), the goal says business is left first, so a
        /// player who never walked west or down the house row hears it
        /// before the door, not only at it.
        /// </summary>
        internal static string QuayGoalFor(bool registryVisited, bool matched, string hallReminderKey) =>
            !registryVisited ? RegistryGoalKey
            : !matched ? BenchGoalKey
            : hallReminderKey != null ? HallErrandsGoalKey
            : HallGoalKey;

        private bool NoticeRead() =>
            M10WorldNoticeThreeFacts.TryReadForCurrentArrival(getInt, out bool read) && read;

        public string TownGoalKey => NoticeRead() ? FerryGoalKey : BoardGoalKey;

        private M10JingwanArrival(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Func<bool> openNotice, Func<IRpgCampaignStopView> openAssembly, int arrival)
        {
            this.parent = parent;
            this.getInt = getInt;
            this.openNotice = openNotice;
            this.openAssembly = openAssembly;
            this.arrival = arrival;
            theater = new ST01JingwanTheaterVisit(parent, getInt, setInt,
                () => IsOnQuay && SameArrival, () => Quay?.StopHere);
            intake = new RC02JingwanIntakeVisit(parent, getInt, setInt,
                () => IsOnQuay && SameArrival, () => Quay?.StopHere, () => ThreeRecordsMatched);
            courtyard = new ST05JingwanCourtyardVisit(parent, getInt, setInt,
                () => IsOnQuay && SameArrival, () => Quay?.StopHere);
        }

        /// <summary>
        /// Build the morning town with the player on the quay. openNotice
        /// opens the M10 world notice (the owner's finale entry, which reads
        /// AtLinchaoFerry); openAssembly opens the M10 assembly at the hall
        /// door and returns its view. Null when the voyage has no arrival or
        /// the town cannot be built; the owner then goes on without it.
        /// </summary>
        public static M10JingwanArrival Begin(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, Func<bool> openNotice, Func<IRpgCampaignStopView> openAssembly)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            if (openNotice == null) throw new ArgumentNullException(nameof(openNotice));
            if (openAssembly == null) throw new ArgumentNullException(nameof(openAssembly));
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0)
                return null;
            var trip = new M10JingwanArrival(parent, getInt, setInt, openNotice, openAssembly, arrival);
            if (!trip.BuildTown())
            {
                trip.Dispose();
                return null;
            }
            return trip;
        }

        // ------------------------------------------------------------ town

        private bool BuildTown()
        {
            string goal = TownGoalKey;
            walk = LinchaoTownWalk.BeginAtSpots(parent, WalkName, FerryMarker, SpawnOffset,
                Text(goal, RpgUiLocalization.English), Text(goal, RpgUiLocalization.Chinese));
            if (walk == null || walk.World == null)
                return false;
            LinchaoSquareWorld world = walk.World;
            world.SetTimeOfDay(LinchaoTimeOfDay.Day);
            // Weeks after the memorial day: an ordinary early morning, not
            // the M00 festival crowd; the travellers at the board are the
            // only gathering, so the fresh notice reads as news.
            world.SetFestivalOver(true);
            PlaceTravellers(world);
            if (world.Map.TryGetMarker(NoticeBoardMarker, out Vector2Int board))
                walk.FaceToward(board);
            phase = M10JingwanPhase.TownWalking;
            RefreshSpots();
            return true;
        }

        private static void PlaceTravellers(LinchaoSquareWorld world)
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null || world.Map == null || !world.Map.TryGetMarker(NoticeBoardMarker, out Vector2Int board))
                return;
            // PLACEHOLDER / ART_REVIEW_REQUIRED: borrowed townsfolk sprites,
            // tinted so they do not read as the M08 boatmen.
            Sprite[] sprites = { art.MiningFamilySaltVendor, art.OuterHarborFisher };
            Color[] tints = { new Color(0.95f, 0.92f, 0.86f), new Color(0.86f, 0.9f, 0.97f) };
            for (int i = 0; i < TravellerKeys.Length; i++)
            {
                Vector2Int cell = board + TravellerOffsets[i];
                // Face the board: the one east of it looks west.
                world.AddResidentAtCell(cell, TravellerKeys[i], sprites[i], tints[i], TravellerOffsets[i].x > 0);
            }
        }

        private void RefreshSpots()
        {
            if (walk == null)
                return;
            bool read = NoticeRead();
            if (!read)
                walk.AddSpot(NoticeSpot, NoticeBoardMarker, Vector2Int.zero,
                    Text(BoardArriveKey, RpgUiLocalization.English), Text(BoardArriveKey, RpgUiLocalization.Chinese),
                    OnNoticeBoard);
            else
                walk.RemoveSpot(NoticeSpot);
            if (read)
                walk.AddSpot(FerrySpot, FerryMarker, Vector2Int.zero,
                    Text(FerryArriveKey, RpgUiLocalization.English), Text(FerryArriveKey, RpgUiLocalization.Chinese),
                    OnFerry);
            else
                walk.RemoveSpot(FerrySpot);
            walk.AddSpot(LedgerSpot, GateMarker, Vector2Int.zero,
                Text(LedgerArriveKey, RpgUiLocalization.English), Text(LedgerArriveKey, RpgUiLocalization.Chinese),
                OnLedger);
        }

        private bool ResumeTown()
        {
            if (walk == null || walk.World == null || walk.World.IsDisposed)
                return false;
            RefreshSpots();
            string goal = TownGoalKey;
            if (!walk.ResumeWalk(Text(goal, RpgUiLocalization.English), Text(goal, RpgUiLocalization.Chinese)))
                return false;
            phase = M10JingwanPhase.TownWalking;
            return true;
        }

        private void OnNoticeBoard()
        {
            if (disposed || NoticeRead())
            {
                ResumeTown();
                return;
            }
            phase = M10JingwanPhase.TownNotice;
            FaceMarker(NoticeBoardMarker, Vector2Int.up);
            if (!openNotice())
                ResumeTown();
        }

        /// <summary>
        /// The owner calls this once the notice panel the town was held
        /// behind has closed: the walk goes on, to the ferry once it is read.
        /// </summary>
        public bool ContinueAfterNotice() => IsHeldForNotice && ResumeTown();

        private void OnFerry()
        {
            if (disposed)
                return;
            if (!NoticeRead())
            {
                ResumeTown();
                return;
            }
            FaceMarker(FerryMarker, Vector2Int.down);
            phase = M10JingwanPhase.FerryCard;
            card = new RpgStoryChoiceCardView(parent, FerryHeadingKey, FerryBodyKey,
                (BoardKey, Board), (NotYetKey, NotYet))
            {
                LargePortraitChoiceTargets = true
            };
        }

        private void NotYet()
        {
            if (disposed || phase != M10JingwanPhase.FerryCard)
                return;
            CloseCard();
            ResumeTown();
        }

        private void Board()
        {
            if (disposed || phase != M10JingwanPhase.FerryCard)
                return;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            phase = M10JingwanPhase.Crossing;
            var crossing = new RpgStoryChoiceCardView(parent, CrossingHeadingKey, CrossingBodyKey, (LandKey, Land))
            {
                LargePortraitChoiceTargets = true
            };
            card = crossing;
            // The card is read at the rail (SCENE_SCRIPT_M10 一): the boat on
            // the open sea, the last of the morning fog lifting, not the town.
            CrossingSea = new FogSeaCardBackdrop(crossing, CrossingFogDensity);
        }

        /// <summary>Morning fog lifting off the rail on the crossing.</summary>
        public const float CrossingFogDensity = 0.25f;

        /// <summary>The sea behind the crossing card while it is up; it goes with the card.</summary>
        internal FogSeaCardBackdrop CrossingSea { get; private set; }

        private void OnLedger()
        {
            if (disposed)
                return;
            FaceMarker(GateMarker, Vector2Int.up);
            phase = M10JingwanPhase.Ledger;
        }

        /// <summary>
        /// The owner has opened the ledger: the town goes away. Closing the
        /// ledger begins a new walk (Begin) while M10 is still to come.
        /// </summary>
        public void LeaveForLedger()
        {
            ReleaseTown();
            Dispose();
        }

        private void FaceMarker(string marker, Vector2Int offset)
        {
            LinchaoSquareWorld world = walk != null ? walk.World : null;
            if (world != null && world.Map != null && world.Map.TryGetMarker(marker, out Vector2Int cell))
                walk.FaceToward(cell + offset);
        }

        private void ReleaseTown()
        {
            LinchaoTownWalk held = walk;
            walk = null;
            if (!ReferenceEquals(held, null))
                held.Release();
        }

        // ------------------------------------------------------------ quay

        private void Land()
        {
            if (disposed || phase != M10JingwanPhase.Crossing)
                return;
            CloseCard();
            ReleaseTown();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            try
            {
                quayRoot = new GameObject("M10 Jingwan quay");
                quayRoot.transform.SetParent(parent, false);
                Map = quayRoot.AddComponent<RpgMapPlayModeController>();
                Map.InitializeCampaign(0, FerryBack, place: new RpgJingwanQuayPlace(() => QuayGoalKey,
                    () => theater.LiuLingAtStageDoor, () => intake.YiLeiAtWindow, () => intake.SentHome,
                    () => courtyard.ChengWuAway, ruiyaShown: () => RuiyaAboard));
                // Interact away from a stop is the keyboard and pad way to
                // the Return ferry (its button has no navigation); taking it
                // by mistake only costs a crossing, nothing is lost.
                Map.CampaignRoute.BindStop(RegistryStop, "m10.jingwan.stop.registry", () => IsOnQuay, OpenRegistry);
                Map.CampaignRoute.BindStop(BenchStop, "m10.jingwan.stop.bench",
                    () => IsOnQuay && registryVisited, OpenBench);
                Map.CampaignRoute.BindStop(PastryStop, "m10.jingwan.stop.pastry", () => IsOnQuay, OpenPastry);
                Map.CampaignRoute.BindStop(HallStop, "m10.jingwan.stop.hall", () => IsOnQuay, OpenHall);
                theater.Bind(Map.CampaignRoute);
                intake.Bind(Map.CampaignRoute);
                courtyard.Bind(Map.CampaignRoute);
                phase = M10JingwanPhase.Quay;
            }
            catch (Exception error)
            {
                // Without the quay, go back to the Linchao ferry rather than stall.
                Debug.LogWarning("Jingwan quay unavailable; back to the Linchao ferry: " + error);
                FerryBack();
            }
        }

        private IRpgCampaignStopView StopCard(string heading, string body)
        {
            var stop = new RpgStoryChoiceCardView(parent, heading, body, (CloseKey, CloseCard))
            {
                LargePortraitChoiceTargets = true
            };
            card = stop;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(stop.Panel);
            RpgInputAdapter.SetUiContext();
            return stop;
        }

        internal IRpgCampaignStopView OpenRegistry()
        {
            registryVisited = true;
            return StopCard(RegistryHeadingKey, RegistryBodyFor(RuiyaOutcome));
        }

        internal IRpgCampaignStopView OpenBench()
        {
            if (!registryVisited)
                return null;
            bool ruiya = RuiyaAboard;
            if (ThreeRecordsMatched)
                return StopCard(BenchHeadingKey, MatchedFor(ruiya));
            string[] choices = BenchChoicesFor(ruiya);
            var bench = new RpgStoryChoiceCardView(parent, BenchHeadingKey, BenchBodyFor(ruiya, ShenLiAboard),
                (choices[OwnNameChoice], Mismatch), (choices[FamilyChoice], Match), (choices[BerthChoice], Mismatch))
            {
                LargePortraitChoiceTargets = true
            };
            card = bench;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(bench.Panel);
            RpgInputAdapter.SetUiContext();
            return bench;
        }

        // A wrong comparison costs nothing: the same three records, again.
        private void Mismatch() => ActiveCard?.ShowBody(MismatchFor(RuiyaAboard));

        private void Match()
        {
            if (disposed || !SameArrival)
                return;
            matched = true;
            RpgStoryChoiceCardView bench = ActiveCard;
            bench?.ShowOutcome(MatchedFor(RuiyaAboard), CloseKey, CloseCard);
            // One choice is left: the road above the panel grows to meet it.
            if (bench != null) Quay?.Hud.RefreshCaseLayout(bench);
        }

        private IRpgCampaignStopView OpenPastry() => StopCard(null, PastryKey);

        /// <summary>What the hall door says first, or null when no quay case is open.</summary>
        public string HallReminderKey
        {
            get
            {
                bool intakeOpen = intake.YiLeiAtWindow && !intake.IsSettled;
                bool theaterOpen = theater.IsOpen && !theater.IsSettled;
                // ST-05 now pays off at the M15 banquet, so missing it here
                // costs the player something later: name it too.
                bool courtyardOpen = courtyard.IsOpen && !courtyard.IsSettled;
                if (courtyardOpen)
                    return intakeOpen && theaterOpen ? HallAllOpenKey
                        : intakeOpen ? HallIntakeCourtyardOpenKey
                        : theaterOpen ? HallTheaterCourtyardOpenKey
                        : HallCourtyardOpenKey;
                return intakeOpen && theaterOpen ? HallBothOpenKey
                    : intakeOpen ? HallIntakeOpenKey
                    : theaterOpen ? HallTheaterOpenKey
                    : null;
            }
        }

        private IRpgCampaignStopView OpenHall()
        {
            if (!ThreeRecordsMatched)
                return StopCard(null, HallLockedKey);
            // Submitting the assembly releases the quay, and an open RC-02,
            // ST-01 or ST-05 is missed for this visit. Say so once; the next press goes in.
            string reminder = hallReminded ? null : HallReminderKey;
            if (reminder != null)
            {
                hallReminded = true;
                return StopCard(null, reminder);
            }
            return openAssembly();
        }

        /// <summary>The Jingwan Return: the ferry back to Linchao, by day, at the quay steps.</summary>
        private void FerryBack()
        {
            if (disposed)
                return;
            CloseCard();
            ReleaseQuay();
            if (!BuildTown())
            {
                Debug.LogWarning("Linchao town unavailable after the Jingwan ferry.");
                phase = M10JingwanPhase.Released;
                return;
            }
            walk.PlaceAtSpot(FerrySpot);
        }

        private void ReleaseQuay()
        {
            var current = Map;
            Map = null;
            if (current != null) current.Shutdown();
            if (quayRoot != null) RpgUiTheme.SafeDestroyCanvas(quayRoot);
            quayRoot = null;
        }

        // ------------------------------------------------------------ cards

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            CrossingSea = null;
            closing?.Dispose();
        }

        /// <summary>Lay the open card out for the screen shape.</summary>
        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            theater.LayoutForViewportAspect(aspect);
            intake.LayoutForViewportAspect(aspect);
            courtyard.LayoutForViewportAspect(aspect);
        }

        private static string Text(string key, string language) => RpgUiLocalization.Get(key, language);

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            phase = M10JingwanPhase.Released;
            CloseCard();
            theater.Dispose();
            intake.Dispose();
            courtyard.Dispose();
            ReleaseQuay();
            ReleaseTown();
        }
    }
}
