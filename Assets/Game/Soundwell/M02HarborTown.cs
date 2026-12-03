using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>The places in Linchao where M02 plays on location.</summary>
    public enum M02HarborPlace
    {
        /// <summary>Han Qiao's desk at the harbor office, by day.</summary>
        HarborOffice,
        /// <summary>The old bridge keeper and the Whitewater cable, in the afternoon.</summary>
        FerryWarehouse,
        /// <summary>The old archive in the side house behind the office, at dusk.</summary>
        HarborArchive,
        /// <summary>Back at Han Qiao's desk in the emptied front hall, after dark.</summary>
        FrontHall,
        /// <summary>Qi Que's dock warehouse, at night.</summary>
        QiQueWarehouse
    }

    /// <summary>
    /// M02 on foot through Linchao: where each conversation plays, the light
    /// it plays in, how the camera frames it, and the objective copy for the
    /// walk there. The day runs on as the player walks: Han Qiao's desk and
    /// the ferry warehouse by day, the archive and the front hall at dusk,
    /// Qi Que's warehouse at night.
    ///
    /// Presentation only: the held LinchaoTownWalk moves the player and the
    /// M02 views keep every story state.
    /// </summary>
    public static class M02HarborTown
    {
        /// <summary>The M01 dock briefing ends at Qi Que's warehouse door; M02 starts there.</summary>
        public const string StartMarker = "warehouse_door";
        public const string HarborOfficeDoorMarker = "harbor_office_door";
        public const string FerryWarehouseDoorMarker = "ferry_warehouse_door";
        public const string BridgeKeeperMarker = "bridge_keeper";
        public const string ArchiveDoorMarker = "harbor_archive_door";
        public const string ArchiveClerkMarker = "archive_clerk";
        public const string QiQueWarehouseDoorMarker = "warehouse_door";

        // Camera framing while a scene plays (world units from the player's
        // sprite pivot). The drop keeps the player above the dialogue box and
        // nameplate. At the ferry warehouse the camera sits right of the
        // player so the old keeper on the step stays left of the clue column
        // (see M02OnLocationTests).
        public const float SceneFocusDrop = RpgStageWalk.SceneFocusDrop;
        public const float FerrySceneFocusShift = 1.5f;

        public const string HarborOfficeGoalEnglish =
            "Walk up to the harbor office on the north side of the plaza. Han Qiao said to talk ships there today.";
        public const string HarborOfficeGoalChinese = "去广场北边的港务署。韩峤说过，船的事今天去那儿谈。";
        public const string HarborOfficeArriveEnglish = "The harbor office. Press {0} / Pad A to go in.";
        public const string HarborOfficeArriveChinese = "港务署门口。按 {0}／手柄 A 进去。";

        public static string DoorMarker(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                case M02HarborPlace.FrontHall:
                    return HarborOfficeDoorMarker;
                case M02HarborPlace.FerryWarehouse:
                    return FerryWarehouseDoorMarker;
                case M02HarborPlace.HarborArchive:
                    return ArchiveDoorMarker;
                case M02HarborPlace.QiQueWarehouse:
                    return QiQueWarehouseDoorMarker;
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        /// <summary>The light the scene at this place plays in (and the walk there).</summary>
        public static LinchaoTimeOfDay TimeAt(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborArchive:
                case M02HarborPlace.FrontHall:
                    return LinchaoTimeOfDay.Dusk;
                case M02HarborPlace.QiQueWarehouse:
                    return LinchaoTimeOfDay.Night;
                default:
                    return LinchaoTimeOfDay.Day;
            }
        }

        /// <summary>Camera shift right of the player while the scene at this place plays.</summary>
        public static float SceneShiftAt(M02HarborPlace place) =>
            place == M02HarborPlace.FerryWarehouse ? FerrySceneFocusShift : 0f;

        /// <summary>The most rows the scene at this place ever shows in its choice column.</summary>
        public static int MaxChoicesAt(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                    // Four topics and the way out.
                    return 5;
                case M02HarborPlace.FerryWarehouse:
                    return 3;
                case M02HarborPlace.HarborArchive:
                    return 1;
                case M02HarborPlace.FrontHall:
                    return 2;
                default:
                    return 0;
            }
        }

        /// <summary>The resident the player talks to at this place (null: they face the door).</summary>
        public static string CompanionMarker(M02HarborPlace place) =>
            place == M02HarborPlace.FerryWarehouse ? BridgeKeeperMarker : null;

        public static string GoalEnglish(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                    return HarborOfficeGoalEnglish;
                case M02HarborPlace.FerryWarehouse:
                    return "Walk down to the ferry warehouse on the west quay. The old bridge keeper sits on its step; he kept the cable from Whitewater.";
                case M02HarborPlace.HarborArchive:
                    return "Dusk. The harbor archive is the side house behind the office, on the back street. The old clerk keeps the lamp.";
                case M02HarborPlace.FrontHall:
                    return "Go back round to the harbor office. The hall has emptied; only Han Qiao's window is still lit.";
                case M02HarborPlace.QiQueWarehouse:
                    return "Night. Go back to the dock warehouse and find Qi Que. Her lamp is still burning.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        public static string GoalChinese(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                    return HarborOfficeGoalChinese;
                case M02HarborPlace.FerryWarehouse:
                    return "去西边渡口的仓库。守桥老人坐在门口石阶上，白水渡那截断缆他一直留着。";
                case M02HarborPlace.HarborArchive:
                    return "天擦黑了。港务署旧档案室在署后的偏房，临着后街。管档案的老吏守着灯。";
                case M02HarborPlace.FrontHall:
                    return "绕回港务署前厅。长廊上的人散了，只有韩峤那扇窗还亮着。";
                case M02HarborPlace.QiQueWarehouse:
                    return "夜里了。回码头货栈找祁雀，她那盏灯还亮着。";
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        public static string ArriveEnglish(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                    return HarborOfficeArriveEnglish;
                case M02HarborPlace.FerryWarehouse:
                    return "The ferry warehouse. Press {0} / Pad A to sit down by the old keeper.";
                case M02HarborPlace.HarborArchive:
                    return "The archive door. Press {0} / Pad A to take the lamp from the clerk.";
                case M02HarborPlace.FrontHall:
                    return "Han Qiao's door. Press {0} / Pad A to go in.";
                case M02HarborPlace.QiQueWarehouse:
                    return "The warehouse door. Press {0} / Pad A to go in.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        public static string ArriveChinese(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                    return HarborOfficeArriveChinese;
                case M02HarborPlace.FerryWarehouse:
                    return "渡口仓库。按 {0}／手柄 A 在老人身边坐下。";
                case M02HarborPlace.HarborArchive:
                    return "档案室门口。按 {0}／手柄 A 从老吏手里接过灯。";
                case M02HarborPlace.FrontHall:
                    return "韩峤的门口。按 {0}／手柄 A 推门进去。";
                case M02HarborPlace.QiQueWarehouse:
                    return "货栈门口。按 {0}／手柄 A 进去。";
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        /// <summary>
        /// The townspeople M02 needs that the festival town does not have:
        /// the old bridge keeper on the ferry warehouse step and the archive
        /// clerk dozing by his door. Both are existing character art, tinted
        /// like the town crowd.
        /// </summary>
        public static void Populate(LinchaoSquareWorld world)
        {
            if (world == null || world.IsDisposed)
                return;
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                return;
            world.AddResident(BridgeKeeperMarker, Either(art.M03VeteranNetMender, art.OuterHarborFisher),
                new Color(0.86f, 0.84f, 0.8f), false);
            world.AddResident(ArchiveClerkMarker, Either(art.SeranLetterCarrier, art.HarborRepairer),
                new Color(0.9f, 0.86f, 0.78f), false);
        }

        /// <summary>
        /// From a held stop, walk on to the place (RpgStageWalk.ContinueTo).
        /// The light changes to the place's time of day as the player sets
        /// off; on arrival the walk holds again and calls arrived. Returns
        /// false (and changes nothing) unless the walk is holding.
        /// </summary>
        public static bool ContinueTo(LinchaoTownWalk walk, M02HarborPlace place, Action arrived)
        {
            if (arrived == null)
                throw new ArgumentNullException(nameof(arrived));
            if (walk == null || !walk.IsHolding || walk.World == null || walk.World.IsDisposed)
                return false;
            if (!walk.ContinueTo(DoorMarker(place), Vector2Int.zero, GoalEnglish(place), GoalChinese(place),
                    arrived, ArriveEnglish(place), ArriveChinese(place)))
                return false;
            walk.World.SetTimeOfDay(TimeAt(place));
            // Applies when the walk holds again at the place.
            walk.SetSceneFraming(SceneFocusDrop, SceneShiftAt(place));
            return true;
        }

        /// <summary>
        /// Stand exactly at the place, facing the person the scene is with
        /// (or the door), in the place's light, with the camera cut to the
        /// scene framing. Arrival allows a small radius; the framing is tuned
        /// for this one spot.
        /// </summary>
        public static bool TakePlace(LinchaoTownWalk walk, M02HarborPlace place)
        {
            LinchaoSquareWorld world = walk != null ? walk.World : null;
            if (walk == null || !walk.IsHolding || world == null || world.IsDisposed || world.Map == null ||
                !world.Map.TryGetMarker(DoorMarker(place), out Vector2Int door))
                return false;
            world.SetTimeOfDay(TimeAt(place));
            walk.SetSceneFraming(SceneFocusDrop, SceneShiftAt(place));
            if (!walk.PlaceAtCell(door))
                return false;
            string companion = CompanionMarker(place);
            if (companion != null && world.Map.TryGetMarker(companion, out Vector2Int who))
                walk.FaceToward(who);
            else
                walk.FaceToward(door + Vector2Int.up);
            world.CutCameraToFocus();
            return true;
        }

        // Unity null semantics: a missing reference is not a sprite.
        private static Sprite Either(Sprite preferred, Sprite fallback) =>
            preferred != null ? preferred : fallback;
    }
}
