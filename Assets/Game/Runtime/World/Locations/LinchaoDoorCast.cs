using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// The story characters who wait at Linchao doors while a scene plays on
    /// location: Jiang aunt at her house on the West Lane (M01), Qi Que at
    /// her dock warehouse (M01 and M02) and Han Qiao at the harbor office
    /// (M02). Each stands one cell left of where the player stops, facing
    /// right; the player is put on the door cell and turns to them.
    ///
    /// Presentation only: the scene views keep every story state.
    /// </summary>
    public static class LinchaoDoorCast
    {
        public const string WestLaneDoorMarker = "jiang_house_door";
        public const string WarehouseDoorMarker = "warehouse_door";
        public const string HarborOfficeDoorMarker = "harbor_office_door";

        public const string JiangAuntKey = "jiang_aunt";
        public const string QiQueKey = "qi_que";
        public const string HanQiaoKey = "han_qiao";
        /// <summary>Shen Li on the quay steps on the M08 night (M08LinchaoNightTown); she has no door.</summary>
        public const string ShenLiKey = "shen_li";

        /// <summary>Cells right of the door the speaker stands (left of the player).</summary>
        public const int SpeakerOffset = -1;

        /// <summary>Who waits at this door (null: nobody).</summary>
        public static string SpeakerKey(string doorMarker)
        {
            switch (doorMarker)
            {
                case WestLaneDoorMarker: return JiangAuntKey;
                case WarehouseDoorMarker: return QiQueKey;
                case HarborOfficeDoorMarker: return HanQiaoKey;
                default: return null;
            }
        }

        /// <summary>The resident key of a speaker named on a dialogue page (either language), or null.</summary>
        public static string ResidentKeyFor(string speaker)
        {
            switch (speaker)
            {
                case "Han Qiao": case "韩峤": return HanQiaoKey;
                case "Qi Que": case "祁雀": return QiQueKey;
                case "Aunt Jiang": case "姜婶": case "蒋婶": return JiangAuntKey;
                case "Old keeper": case "老守桥人": return M02HarborTown.BridgeKeeperMarker;
                case "Shen Li": case "沈砾": return ShenLiKey;
                default: return null;
            }
        }

        public static Sprite SpeakerSprite(RpgPixelArtManifest art, string doorMarker)
        {
            if (art == null)
                return null;
            switch (SpeakerKey(doorMarker))
            {
                case JiangAuntKey: return art.JiangAunt;
                case QiQueKey: return art.QiQue;
                case HanQiaoKey: return art.HanQiaoPresentDay;
                default: return null;
            }
        }

        /// <summary>Stand the speaker at this door (no-op without one or without art).</summary>
        public static bool StandAt(LinchaoSquareWorld world, string doorMarker)
        {
            if (world == null || world.IsDisposed)
                return false;
            string key = SpeakerKey(doorMarker);
            if (key == null)
                return false;
            if (world.HasResidentAt(key))
                return true;
            Sprite sprite = SpeakerSprite(RpgPixelArtManifest.LoadDefault(), doorMarker);
            return sprite != null &&
                world.AddResident(doorMarker, SpeakerOffset, key, sprite, Color.white, false);
        }

        /// <summary>
        /// Put the player on the door cell, turned to the speaker standing
        /// there, and cut the camera to the scene framing. False (and the
        /// player stays where they arrived) when nobody waits at the door.
        /// </summary>
        public static bool FaceSpeaker(LinchaoTownWalk walk, string doorMarker)
        {
            LinchaoSquareWorld world = walk != null ? walk.World : null;
            string key = SpeakerKey(doorMarker);
            if (key == null || world == null || world.IsDisposed || world.Map == null || !world.HasResidentAt(key) ||
                !world.Map.TryGetMarker(doorMarker, out Vector2Int door) || !walk.PlaceAtCell(door))
                return false;
            walk.FaceToward(door + new Vector2Int(SpeakerOffset, 0));
            world.CutCameraToFocus();
            return true;
        }
    }
}
