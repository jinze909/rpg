using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// M16's afternoon on foot: the player walks Linchao to the people they
    /// want to see, goes home to the desk when they like, and in the evening
    /// walks to the place they want to stand. The epilogue view keeps all the
    /// copy, the session all the state and the host the save; this only
    /// decides which of them opens, by where the player walks.
    ///
    /// The town belongs to ReturnFinaleBackdrop. Without it (or once it goes
    /// away) the view offers its buttons as before.
    /// </summary>
    public sealed class M16AfternoonWalk : IDisposable
    {
        public const string WorkshopSpot = "m16_workshop";
        public const string WarehouseSpot = "m16_warehouse";
        public const string OulinSpot = "m16_oulin";
        public const string WestLaneSpot = "m16_west_lane";
        public const string OfficeSpot = "m16_office";
        public const string HomeSpot = "m16_home";
        public const string PierSpot = "m16_pier";
        public const string SteleSpot = "m16_stele";
        public const string WorkshopDoorSpot = "m16_workshop_door";

        private const string Prefix = "m16.epilogue.walk.";
        // The house the player has lodged in since M08.
        private const string HomeMarker = LinchaoDoorCast.WestLaneDoorMarker;
        private const string QuayMarker = M08LinchaoNightTown.QuayStepsMarker;
        private const string SteleMarker = M15DocksideWalk.SteleMarker;
        // West Street's corner house, from the quay steps; Oulin's door on the east lane, from the stele.
        private static readonly Vector2Int WorkshopOffset = new Vector2Int(-16, 1);
        private static readonly Vector2Int OulinOffset = new Vector2Int(21, 2);
        private static readonly Vector2Int WestLaneOffset = new Vector2Int(4, -1);

        private readonly LinchaoTownWalk walk;
        private readonly M16EpilogueView view;
        private readonly List<string> spots = new List<string>();
        private readonly List<string> people = new List<string>();
        private bool evening;
        private bool disposed;

        public LinchaoTownWalk Walk => walk;
        public bool IsEvening => evening;
        public bool IsDisposed => disposed || walk == null || walk.World == null || walk.World.IsDisposed;
        public bool IsWalking => !IsDisposed && !walk.IsHolding && !walk.HasArrived;

        private M16AfternoonWalk(LinchaoTownWalk walk, M16EpilogueView view)
        {
            this.walk = walk;
            this.view = view;
        }

        /// <summary>Take the open epilogue out into a town that is held behind it.</summary>
        public static bool TryBegin(LinchaoTownWalk town, M16EpilogueView view, out M16AfternoonWalk afternoon)
        {
            afternoon = null;
            if (view == null || view.IsDisposed || view.Session.Phase != M16Phase.AfternoonWalk ||
                town == null || !town.IsHolding || town.World == null || town.World.IsDisposed)
                return false;
            var opened = new M16AfternoonWalk(town, view);
            if (!opened.StepOut())
            {
                opened.Dispose();
                return false;
            }
            view.BeginOnFoot(opened.WalkOn);
            afternoon = opened;
            return true;
        }

        // "You come out of your lodgings and stand at the mouth of the lane."
        private bool StepOut()
        {
            if (!AddStop(WorkshopSpot, QuayMarker, WorkshopOffset, "workshop", M16WalkStops.WorkshopStop, M16WestLanePart.Both) ||
                !AddStop(WarehouseSpot, LinchaoDoorCast.WarehouseDoorMarker, Vector2Int.zero, "warehouse",
                    M16WalkStops.QiQueWarehouseStop, M16WestLanePart.Both) ||
                !AddStop(OulinSpot, SteleMarker, OulinOffset, "oulin", M16WalkStops.OulinDinnerTableStop, M16WestLanePart.Both) ||
                !AddStop(WestLaneSpot, HomeMarker, WestLaneOffset, "west_lane",
                    M16WalkStops.WestLaneAndHarborOfficeStop, M16WestLanePart.WestLane) ||
                !AddStop(OfficeSpot, LinchaoDoorCast.HarborOfficeDoorMarker, Vector2Int.zero, "office",
                    M16WalkStops.WestLaneAndHarborOfficeStop, M16WestLanePart.HarborOffice) ||
                !AddSpot(HomeSpot, HomeMarker, Vector2Int.zero, "home", () =>
                {
                    if (!view.GoHomeToDesk())
                        WalkOn();
                }))
                return false;

            LinchaoSquareWorld world = walk.World;
            if (!world.Map.TryGetMarker(HomeMarker, out Vector2Int home) ||
                !walk.PlaceAtCell(home + Vector2Int.down))
                return false;
            world.CutCameraToFocus();
            StandPeople(world, home);
            return true;
        }

        private bool AddStop(string spot, string marker, Vector2Int offset, string copy, M16WalkStops stop,
            M16WestLanePart part) =>
            AddSpot(spot, marker, offset, copy, () =>
            {
                walk.RemoveSpot(spot);
                spots.Remove(spot);
                if (!view.ShowStop(stop, part))
                    WalkOn();
            });

        private bool AddSpot(string spot, string marker, Vector2Int offset, string copy, Action arrived)
        {
            string key = Prefix + copy + ".arrive";
            if (!walk.AddSpot(spot, marker, offset, RpgUiLocalization.Get(key, RpgUiLocalization.English),
                RpgUiLocalization.Get(key, RpgUiLocalization.Chinese), arrived))
                return false;
            spots.Add(spot);
            return true;
        }

        // The view's "Walk on": the panel closes and the town is walked again.
        private void WalkOn()
        {
            if (IsDisposed || view.IsDisposed || !walk.IsHolding)
                return;
            string goal = Prefix + (evening ? "goal_evening" : "goal");
            view.SetHidden(true);
            if (!walk.ResumeWalk(RpgUiLocalization.Get(goal, RpgUiLocalization.English),
                RpgUiLocalization.Get(goal, RpgUiLocalization.Chinese)))
            {
                view.SetHidden(false);
                view.EndOnFoot();
            }
        }

        /// <summary>Follow the session: leaving the desk, it is evening and you are at the stele.</summary>
        public void Tick()
        {
            if (IsDisposed || evening || view.IsDisposed || view.Session.Phase != M16Phase.FinalStandingAndFadeOut)
                return;
            evening = true;
            ClearTown();
            if (!AddEvening(PierSpot, QuayMarker, Vector2Int.zero, "pier", M16StandingSpot.PierSeaBreeze) ||
                !AddEvening(SteleSpot, SteleMarker, Vector2Int.zero, "stele", M16StandingSpot.MemorialSteleSunset) ||
                !AddEvening(WorkshopDoorSpot, QuayMarker, WorkshopOffset, "workshop_door", M16StandingSpot.WorkshopDoorway))
            {
                view.EndOnFoot();
                return;
            }
            LinchaoSquareWorld world = walk.World;
            world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
            if (world.Map.TryGetMarker(SteleMarker, out Vector2Int front))
            {
                walk.PlaceAtCell(front);
                walk.FaceToward(front + Vector2Int.up);
                M16EpilogueSession session = view.Session;
                RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
                if (art != null && session.ShenLiWillingToMeet)
                    Stand(world, front + Vector2Int.right * 2, "shen_li", art.ShenLiBridgeIdle, true);
            }
            world.CutCameraToFocus();
        }

        private bool AddEvening(string spot, string marker, Vector2Int offset, string copy, M16StandingSpot standing) =>
            AddSpot(spot, marker, offset, copy, () => view.StandAt(standing));

        private void StandPeople(LinchaoSquareWorld world, Vector2Int home)
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                return;
            M16EpilogueSession session = view.Session;
            Stand(world, home + WestLaneOffset + Vector2Int.right, "aunt_jiang", art.JiangAunt, true);
            Stand(world, home + WestLaneOffset + Vector2Int.right * 2, "xiaodou", art.M00Xiaodou, true);
            if (world.Map.TryGetMarker(QuayMarker, out Vector2Int quay) && session.ShenLiWillingToMeet)
                Stand(world, quay + WorkshopOffset + Vector2Int.left, "shen_li", art.ShenLiBridgeWrench, false);
            if (world.Map.TryGetMarker(LinchaoDoorCast.WarehouseDoorMarker, out Vector2Int warehouse))
                Stand(world, warehouse + Vector2Int.left, "qi_que", art.QiQue, false);
            if (!session.HanQiaoLostHisSeat &&
                world.Map.TryGetMarker(LinchaoDoorCast.HarborOfficeDoorMarker, out Vector2Int office))
                Stand(world, office + Vector2Int.left, "han_qiao", art.HanQiaoPresentDay, false);
        }

        private void Stand(LinchaoSquareWorld world, Vector2Int cell, string who, Sprite sprite, bool faceLeft)
        {
            string key = "m16_afternoon_" + who;
            if (world.AddResidentAtCell(cell, key, sprite, Color.white, faceLeft))
                people.Add(key);
        }

        private void ClearTown()
        {
            foreach (string spot in spots)
                walk.RemoveSpot(spot);
            spots.Clear();
            foreach (string key in people)
                walk.World.RemoveResident(key);
            people.Clear();
        }

        /// <summary>End the walk where the player stands; the town stays with its owner, held.</summary>
        public void Dispose()
        {
            if (disposed)
                return;
            bool townStands = !IsDisposed;
            disposed = true;
            if (!view.IsDisposed)
                view.EndOnFoot();
            if (!townStands)
                return;
            ClearTown();
            if (!walk.IsHolding)
                walk.HoldHere();
        }
    }
}
