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
        /// <summary>Held behind a campaign panel opened at a town spot (dock truth, notice).</summary>
        Scene = 4,
        Released = 5
    }

    /// <summary>
    /// Linchao on the night after the M08 workshop, walked on foot between
    /// the workshop and the first world notice. The workshop panel plays
    /// over the town by day; once it is paid night falls and the player
    /// starts on the quay with Shen Li sitting on the quay steps. Three spots are open at
    /// once (RpgStageWalk.AddSpot): sitting down beside Shen Li opens the
    /// existing optional M08 dock truth; Jiang Shen's gate in the West Lane
    /// turns in for the night; by day the dock notice board opens the M08
    /// first world notice. There is no marker on the quay: the night's goal
    /// points home. Turning in while Shen Li still waits (the dock truth can
    /// still open) stops at the gate with her own words and the night goes
    /// on; otherwise the player sleeps until daybreak and boatmen gather at
    /// the notice board.
    ///
    /// Presentation and scene evidence only. The owner (M06MineCampSceneHost)
    /// keeps the campaign entry and the Makinom store; the town writes no
    /// save key and no story fact. Shen Li's presence on the quay and the
    /// observed daybreak are in-memory scene events: the daybreak belongs to
    /// the M05 arrival the night began in, so a new arrival or a new town
    /// (title Continue) starts at night again.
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

        public const string NightGoalKey = "walk.m08.night.goal";
        public const string QuayGoalKey = "walk.m08.quay.goal";
        public const string BoardGoalKey = "walk.m08.board.goal";
        public const string QuayArriveKey = "walk.m08.quay.arrive";
        public const string RestArriveKey = "walk.m08.rest.arrive";
        public const string BoardArriveKey = "walk.m08.board.arrive";
        public const string RestTitleKey = "walk.m08.rest.title";
        public const string RestBodyKey = "walk.m08.rest.body";
        public const string RefusalBodyKey = "walk.m08.refusal.body";

        /// <summary>The player starts on the quay a few steps east of Shen Li, out of her reach.</summary>
        public static readonly Vector2Int SpawnOffset = new Vector2Int(3, 0);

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
        private readonly int nightArrival;
        private LinchaoTownWalk walk;
        private M08NightTownCardView card;
        private bool cardIsRest;
        private M08NightTownPhase phase;
        private int? daybreakArrival;
        private bool refusalShown;
        private bool sceneAtQuay;
        private bool disposed;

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
        /// <summary>True once the player turned in and woke to daylight in this town.</summary>
        public bool IsDay => daybreakArrival.HasValue;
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
            Func<bool> openDockTruth, Func<bool> openNotice, int nightArrival)
        {
            this.parent = parent;
            this.getInt = getInt;
            this.dockTruthOpenable = dockTruthOpenable;
            this.openDockTruth = openDockTruth;
            this.openNotice = openNotice;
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
        /// </summary>
        public static M08LinchaoNightTown Begin(Transform parent, Func<string, int> getInt,
            Func<bool> dockTruthOpenable, Func<bool> openDockTruth, Func<bool> openNotice, bool holdAsBackdrop)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (dockTruthOpenable == null) throw new ArgumentNullException(nameof(dockTruthOpenable));
            if (openDockTruth == null) throw new ArgumentNullException(nameof(openDockTruth));
            if (openNotice == null) throw new ArgumentNullException(nameof(openNotice));
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0)
                return null;

            var town = new M08LinchaoNightTown(parent, getInt, dockTruthOpenable, openDockTruth, openNotice, arrival);
            LinchaoTownWalk walk = LinchaoTownWalk.BeginAtSpots(parent, WalkName, QuayStepsMarker, SpawnOffset,
                Text(NightGoalKey, RpgUiLocalization.English), Text(NightGoalKey, RpgUiLocalization.Chinese));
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
                if (holdAsBackdrop)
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

        public void RefreshSpots()
        {
            if (IsDisposed)
                return;
            bool day = IsDay;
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
            if (day)
                walk.AddSpot(NoticeBoardSpot, NoticeBoardMarker, Vector2Int.zero,
                    Text(BoardArriveKey, RpgUiLocalization.English), Text(BoardArriveKey, RpgUiLocalization.Chinese),
                    OnNoticeBoard);
            else
                walk.RemoveSpot(NoticeBoardSpot);
        }

        /// <summary>The objective's key for the current state of the night.</summary>
        public string GoalKey =>
            IsDay ? BoardGoalKey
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
            if (phase == M08NightTownPhase.Walking)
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
            // The workshop is paid: night falls over the town it played in.
            if (phase == M08NightTownPhase.Backdrop && world != null && !world.IsDisposed && !IsDay)
                FallNight(world);
            // She gets up with the player once her reply is saved.
            if (sceneAtQuay && world != null &&
                M08DockTruthFacts.TryRead(getInt, out M08DockTruthResponse? reply) && reply.HasValue)
                world.RemoveResident(ShenLiKey);
            sceneAtQuay = false;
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
            if (rest)
                BreakDay();
            ResumeWalking();
        }

        // The player slept at Jiang Shen's: the lamps go out over a morning
        // town and a few boatmen gather round the dock notice board. Only
        // for the arrival this night began in.
        private void BreakDay()
        {
            LinchaoSquareWorld world = World;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (world == null || world.IsDisposed || arrival < 0 || arrival != nightArrival)
                return;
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
