using System;
using UnityEngine;

namespace Rpg.Runtime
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
        public const float FerrySceneFocusDrop = SceneFocusDrop - 0.5f;
        public const float ArchiveSceneFocusDrop = SceneFocusDrop - 0.5f;
        public const float QiQueWarehouseSceneFocusDrop = SceneFocusDrop - 1f;
        // The warehouse occupies 80 art pixels; allow four pixels each side.
        public const float QiQueWarehouseSceneFocusShift = -1f;
        private const int QiQueWarehousePortraitArtWidth = 88;
        public const float HarborOfficeSceneFocusDrop = SceneFocusDrop - 0.5f;
        public const float HarborOfficeSceneFocusShift = 0.875f;

        // Walk copy lives in the EchoWell StringTables (M9).
        public static string HarborOfficeGoalEnglish => GoalEnglish(M02HarborPlace.HarborOffice);
        public static string HarborOfficeGoalChinese => GoalChinese(M02HarborPlace.HarborOffice);
        public static string HarborOfficeArriveEnglish => ArriveEnglish(M02HarborPlace.HarborOffice);
        public static string HarborOfficeArriveChinese => ArriveChinese(M02HarborPlace.HarborOffice);

        private static string Key(M02HarborPlace place, string kind)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice: return "walk.m02.harbor_office." + kind;
                case M02HarborPlace.FerryWarehouse: return "walk.m02.ferry_warehouse." + kind;
                case M02HarborPlace.HarborArchive: return "walk.m02.harbor_archive." + kind;
                case M02HarborPlace.FrontHall: return "walk.m02.front_hall." + kind;
                case M02HarborPlace.QiQueWarehouse: return "walk.m02.qi_que_warehouse." + kind;
                default: throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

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

        private static bool UsesOfficeFacade(M02HarborPlace place) =>
            place == M02HarborPlace.HarborOffice || place == M02HarborPlace.FrontHall;

        // Keep both the roof and the facade clear of the choice column.
        private static float SceneDropAt(M02HarborPlace place)
        {
            if (UsesOfficeFacade(place))
                return HarborOfficeSceneFocusDrop;
            // The archive uses the same 56-pixel roof height as the ferry.
            // Qi Que's 64-pixel warehouse needs another half tile at the same setback.
            switch (place)
            {
                case M02HarborPlace.FerryWarehouse: return FerrySceneFocusDrop;
                case M02HarborPlace.HarborArchive: return ArchiveSceneFocusDrop;
                case M02HarborPlace.QiQueWarehouse: return QiQueWarehouseSceneFocusDrop;
                default: return SceneFocusDrop;
            }
        }

        /// <summary>Camera shift right of the player while the scene at this place plays.</summary>
        public static float SceneShiftAt(M02HarborPlace place)
        {
            if (UsesOfficeFacade(place))
                return HarborOfficeSceneFocusShift;
            if (place == M02HarborPlace.QiQueWarehouse)
                return QiQueWarehouseSceneFocusShift;
            return place == M02HarborPlace.FerryWarehouse ? FerrySceneFocusShift : 0f;
        }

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

        public static string GoalEnglish(M02HarborPlace place) =>
            RpgUiLocalization.Get(Key(place, "goal"), RpgUiLocalization.English);

        public static string GoalChinese(M02HarborPlace place) =>
            RpgUiLocalization.Get(Key(place, "goal"), RpgUiLocalization.Chinese);

        public static string ArriveEnglish(M02HarborPlace place) =>
            RpgUiLocalization.Get(Key(place, "arrive"), RpgUiLocalization.English);

        public static string ArriveChinese(M02HarborPlace place) =>
            RpgUiLocalization.Get(Key(place, "arrive"), RpgUiLocalization.Chinese);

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
            // The people the M02 conversations are with stand at their doors
            // (LinchaoDoorCast): Han Qiao at the harbor office, Qi Que at her
            // dock warehouse.
            LinchaoDoorCast.StandAt(world, HarborOfficeDoorMarker);
            LinchaoDoorCast.StandAt(world, QiQueWarehouseDoorMarker);
        }

        public const string HanQiaoKey = LinchaoDoorCast.HanQiaoKey;
        public const string QiQueKey = LinchaoDoorCast.QiQueKey;

        /// <summary>
        /// The story character standing one cell left of the door at this
        /// place (null: nobody waits there). The player turns to them.
        /// </summary>
        public static string SpeakerKey(M02HarborPlace place)
        {
            switch (place)
            {
                case M02HarborPlace.HarborOffice:
                case M02HarborPlace.FrontHall:
                    return HanQiaoKey;
                case M02HarborPlace.QiQueWarehouse:
                    return QiQueKey;
                default:
                    return null;
            }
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
            var bannerDirector = RpgObjectiveUpdateBannerDirector.Instance;
            if (bannerDirector != null)
                bannerDirector.EnqueueBanner(ObjectiveBannerKind.ObjectiveUpdated,
                    RpgUiLocalization.Language == RpgUiLocalization.Chinese ? GoalChinese(place) : GoalEnglish(place));
            // Applies when the walk holds again at the place.
            walk.SetSceneFraming(SceneDropAt(place), SceneShiftAt(place),
                place == M02HarborPlace.QiQueWarehouse ? QiQueWarehousePortraitArtWidth : 0);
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
            walk.SetSceneFraming(SceneDropAt(place), SceneShiftAt(place),
                place == M02HarborPlace.QiQueWarehouse ? QiQueWarehousePortraitArtWidth : 0);
            if (!walk.PlaceAtCell(door))
                return false;
            string companion = CompanionMarker(place);
            string speaker = SpeakerKey(place);
            if (companion != null && world.Map.TryGetMarker(companion, out Vector2Int who))
                walk.FaceToward(who);
            else if (speaker != null && world.HasResidentAt(speaker))
                walk.FaceToward(door + new Vector2Int(LinchaoDoorCast.SpeakerOffset, 0));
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
