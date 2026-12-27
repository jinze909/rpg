using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>What the player has seen on the quay before the roll call.</summary>
    [Flags]
    public enum M15DocksideParts
    {
        None = 0,
        Family = 1,
        Ground = 2,
        Ledger = 4,
        Registration = 8
    }

    /// <summary>
    /// SCENE_SCRIPT_M15 一: the player walks through what they made happen
    /// instead of reading it. After coming ashore they walk the Linchao quay:
    /// the woman with the cold egg, the craftsmen and the hurt, the
    /// settlement ledger, the registration table. Each is optional; the stele
    /// ends the walk. The roll call then tells only what was not seen
    /// (M15FinalRollCallSession.DocksideSeen).
    ///
    /// Evidence of this visit only: it saves nothing and writes no fact. The
    /// town belongs to ReturnFinaleBackdrop, which keeps it as the place
    /// behind the roll call. The people are placeholder townsfolk
    /// (PLACEHOLDER / ART_REVIEW_REQUIRED).
    /// </summary>
    public sealed class M15DocksideWalk : IDisposable
    {
        public const string FamilySpot = "m15_family";
        public const string GroundSpot = "m15_ground";
        public const string LedgerSpot = "m15_ledger";
        public const string RegistrationSpot = "m15_registration";
        public const string SteleSpot = "m15_stele";
        public const string SteleMarker = "stele_front";

        private const string Prefix = "m15.dockside.";
        private const string HeadingKey = Prefix + "heading";
        private const string GoalKey = Prefix + "goal";
        private const string GoOnKey = Prefix + "go_on";
        private const string ArriveSuffix = ".arrive";
        private const string QuayMarker = M08LinchaoNightTown.QuayStepsMarker;

        private readonly struct Stop
        {
            public readonly string Spot, Copy;
            public readonly M15DocksideParts Part;
            /// <summary>Where the player stands, in cells from the quay steps.</summary>
            public readonly Vector2Int Offset;
            /// <summary>Who they turn to, in cells from the quay steps.</summary>
            public readonly Vector2Int Facing;

            public Stop(string spot, string copy, M15DocksideParts part, Vector2Int offset, Vector2Int facing)
            {
                Spot = spot;
                Copy = copy;
                Part = part;
                Offset = offset;
                Facing = facing;
            }
        }

        private static readonly Stop[] Stops =
        {
            new Stop(FamilySpot, "family", M15DocksideParts.Family, new Vector2Int(-2, 1), new Vector2Int(-2, 0)),
            new Stop(GroundSpot, "ground", M15DocksideParts.Ground, new Vector2Int(8, 0), new Vector2Int(9, 0)),
            new Stop(LedgerSpot, "ledger", M15DocksideParts.Ledger, new Vector2Int(2, 3), new Vector2Int(2, 4)),
            new Stop(RegistrationSpot, "registration", M15DocksideParts.Registration, new Vector2Int(10, 2), new Vector2Int(10, 3)),
        };

        private readonly Transform parent;
        private readonly LinchaoTownWalk walk;
        private readonly Func<string, int> read;
        private readonly Action atStele;
        private readonly List<string> people = new List<string>();
        private RpgStoryChoiceCardView card;
        private bool disposed;

        public M15DocksideParts Seen { get; private set; }
        public LinchaoTownWalk Walk => walk;
        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        /// <summary>The town went away, or the walk was closed.</summary>
        public bool IsDisposed => disposed || walk == null || walk.World == null || walk.World.IsDisposed;
        public bool IsWalking => !IsDisposed && !walk.IsHolding && !walk.HasArrived;

        private M15DocksideWalk(Transform parent, LinchaoTownWalk walk, Func<string, int> read, Action atStele)
        {
            this.parent = parent;
            this.walk = walk;
            this.read = read;
            this.atStele = atStele;
        }

        /// <summary>
        /// Walk on in a town that is held at the quay. False, with the town
        /// still held, when it cannot be walked.
        /// </summary>
        public static bool TryBegin(Transform parent, LinchaoTownWalk town, Func<string, int> read, Action atStele,
            out M15DocksideWalk dockside)
        {
            dockside = null;
            if (parent == null || read == null || atStele == null || town == null || !town.IsHolding ||
                town.World == null || town.World.IsDisposed)
                return false;
            var opened = new M15DocksideWalk(parent, town, read, atStele);
            if (!opened.Begin())
            {
                opened.Dispose();
                return false;
            }
            dockside = opened;
            return true;
        }

        private bool Begin()
        {
            foreach (Stop stop in Stops)
            {
                string key = Prefix + stop.Copy + ArriveSuffix;
                Stop here = stop;
                if (!walk.AddSpot(stop.Spot, QuayMarker, stop.Offset, English(key), Chinese(key), () => ShowStop(here)))
                    return false;
            }
            const string stele = Prefix + "stele" + ArriveSuffix;
            if (!walk.AddSpot(SteleSpot, SteleMarker, Vector2Int.zero, English(stele), Chinese(stele), atStele))
                return false;
            StandPeople();
            return Resume();
        }

        private bool Resume() => !IsDisposed && walk.ResumeWalk(English(GoalKey), Chinese(GoalKey));

        private void ShowStop(Stop stop)
        {
            if (IsDisposed)
                return;
            if (walk.World.Map.TryGetMarker(QuayMarker, out Vector2Int quay))
                walk.FaceToward(quay + stop.Facing);
            try
            {
                string[] keys = Keys(stop.Part);
                card = new RpgStoryChoiceCardView(parent, HeadingKey, keys[0], true,
                    (GoOnKey, () => Leave(stop)));
                // The ledger can run to several lines of the player's own debts.
                string[] pages = card.PackBodyPages(keys);
                card.ShowPages(pages, GoOnKey, () => Leave(stop));
                RpgInputAdapter.SetUiContext();
            }
            catch (Exception error)
            {
                // Not seen here: the roll call still tells it.
                Debug.LogWarning("M15 dockside stop unavailable: " + error);
                CloseCard();
                walk.RemoveSpot(stop.Spot);
                Resume();
            }
        }

        private void Leave(Stop stop)
        {
            if (IsDisposed || card == null)
                return;
            Seen |= stop.Part;
            CloseCard();
            walk.RemoveSpot(stop.Spot);
            Resume();
        }

        /// <summary>A card destroyed without its button gives the walk back.</summary>
        public void RecoverLostCard()
        {
            if (IsDisposed || card == null || ActiveCard != null)
                return;
            CloseCard();
            Resume();
        }

        private string[] Keys(M15DocksideParts part)
        {
            switch (part)
            {
                case M15DocksideParts.Family: return new[] { Prefix + "family" };
                case M15DocksideParts.Registration: return new[] { Prefix + "registration" };
                case M15DocksideParts.Ground: return GroundKeys;
                default:
                    M07RouteCostFlags costs = M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? m07) &&
                        m07.HasValue ? m07.Value.RouteCosts : M07RouteCostFlags.None;
                    return LedgerKeys(costs, M15FinalRollCallSession.ReadHiredBoatPaid(read),
                        M15FinalRollCallSession.ReadBorderForce(read)).ToArray();
            }
        }

        private static readonly string[] GroundKeys = { Prefix + "craftsmen", Prefix + "medic" };

        private static readonly (M07RouteCostFlags Flag, string Key)[] OwnDebts =
        {
            (M07RouteCostFlags.HarborSupplyDebt, "m15.final_roll_call.harbor.debt_harbor_supply"),
            (M07RouteCostFlags.FreightCapacityLoss, "m15.final_roll_call.harbor.debt_freight"),
            (M07RouteCostFlags.PumpOverhaulShiftCost, "m15.final_roll_call.harbor.debt_pump"),
            (M07RouteCostFlags.PierRepairAndInjuryCost, "m15.final_roll_call.harbor.debt_pier"),
            (M07RouteCostFlags.FallbackTransferCost, "m15.final_roll_call.harbor.debt_fallback"),
        };

        // 一·安置账: the common line, then the player's own debts, then what
        // route B did to the warehouses.
        private static List<string> LedgerKeys(M07RouteCostFlags costs, bool hiredBoatPaid, M14BorderForceAction force)
        {
            var keys = new List<string> { Prefix + "ledger" };
            foreach (var (flag, key) in OwnDebts)
                if ((costs & flag) != 0)
                    keys.Add(key);
            if (hiredBoatPaid)
                keys.Add("m15.final_roll_call.harbor.debt_hired_boat");
            if (force == M14BorderForceAction.PursueAndSeizeWarehouses)
                keys.Add("m15.final_roll_call.harbor.warehouses_seized");
            else if (force == M14BorderForceAction.StopAtEscort)
                keys.Add("m15.final_roll_call.harbor.warehouses_left");
            return keys;
        }

        /// <summary>The harbor's day as the roll call tells it: only what was not seen on foot, in script order.</summary>
        public static List<string> UnseenKeys(M15DocksideParts seen, M07RouteCostFlags costs, bool hiredBoatPaid,
            M14BorderForceAction force)
        {
            var keys = new List<string>();
            if ((seen & M15DocksideParts.Family) == 0)
                keys.Add(Prefix + "family");
            if ((seen & M15DocksideParts.Ground) == 0)
                keys.AddRange(GroundKeys);
            if ((seen & M15DocksideParts.Ledger) == 0)
                keys.AddRange(LedgerKeys(costs, hiredBoatPaid, force));
            if ((seen & M15DocksideParts.Registration) == 0)
                keys.Add(Prefix + "registration");
            return keys;
        }

        private void StandPeople()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null || !walk.World.Map.TryGetMarker(QuayMarker, out Vector2Int quay))
                return;
            Stand(quay, new Vector2Int(-2, 0), "woman", art.M00MemorialWoman, Color.white, true);
            Stand(quay, new Vector2Int(-3, 0), "man", art.HarborRepairer, new Color(0.86f, 0.9f, 1f), false);
            Stand(quay, new Vector2Int(9, 0), "carpenter", art.RescueRiggerIdle, Color.white, true);
            Stand(quay, new Vector2Int(10, 0), "net_mender", art.M03VeteranNetMender, Color.white, true);
            Stand(quay, new Vector2Int(2, 4), "ledger_reader", art.SeranLetterCarrier, new Color(1f, 0.93f, 0.84f), false);
            Stand(quay, new Vector2Int(3, 4), "ledger_listener", art.OuterHarborFisher, Color.white, true);
            Stand(quay, new Vector2Int(10, 3), "registrar", art.SeranLetterCarrier, Color.white, false);
            Stand(quay, new Vector2Int(11, 3), "returnee", art.WhitewaterYoungShieldBearer, Color.white, true);
        }

        private void Stand(Vector2Int quay, Vector2Int offset, string who, Sprite sprite, Color tint, bool faceLeft)
        {
            string key = "m15_dockside_" + who;
            if (walk.World.AddResidentAtCell(quay + offset, key, sprite, tint, faceLeft))
                people.Add(key);
        }

        public void LayoutForViewportAspect(float aspect) => ActiveCard?.LayoutForViewportAspect(aspect);

        private void CloseCard()
        {
            card?.Dispose();
            card = null;
        }

        private static string English(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);
        private static string Chinese(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        /// <summary>Send the people home and stop the walk; the town stays with its owner, held.</summary>
        public void Dispose()
        {
            if (disposed)
                return;
            bool townStands = !IsDisposed;
            disposed = true;
            CloseCard();
            if (!townStands)
                return;
            foreach (string key in people)
                walk.World.RemoveResident(key);
            foreach (Stop stop in Stops)
                walk.RemoveSpot(stop.Spot);
            walk.RemoveSpot(SteleSpot);
            if (!walk.IsHolding)
                walk.HoldHere();
        }
    }
}
