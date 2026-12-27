using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// M03 on foot: the player comes down the camp road onto the tidal flats
    /// at dusk and takes their place at the west end of the old guard's front
    /// rank, before Lu Jun's roll table, where the conversation plays on
    /// location. The optional visit to the mine informant continues the same
    /// held walk to the ragged tent at the camp's east edge
    /// (RpgStageWalk.ContinueTo); leaving him cuts back to the roll call.
    /// The walk owns no story state; see RpgStageWalk.
    /// </summary>
    public sealed class OldGuardCampWalk : RpgStageWalk
    {
        public const string StartMarker = "player_start";
        public const string TableMarker = "roll_table";
        /// <summary>The player's place at the roll call: the west end of the front rank.</summary>
        public const string RollCallMarker = "roll_call_place";
        public const string InformantTentMarker = "informant_tent";
        public const float RollCallArriveRadius = 1.5f;

        // Camera framing while a scene plays, from the player's sprite pivot
        // (feet + 3 px). At the roll call the camera sits right of the player
        // so Lu Jun, his table, the disabled veteran, the carpenter and all
        // three ranks fit the free band of the on-location dialogue: above
        // the dialogue box and the nameplate, left of a five-answer choice
        // column (see OldGuardCampWorldTests and tools/art/preview_oldguard.py).
        /// <summary>Camera centre below the player at the roll call (world units).</summary>
        public const float CampSceneFocusDrop = 1.875f;
        /// <summary>Camera centre right of the player at the roll call (world units).</summary>
        public const float CampSceneFocusShift = 7.125f;
        /// <summary>Camera centre below the player at the informant's tent (world units).</summary>
        public const float InformantSceneFocusDrop = 1.875f;
        public const float InformantSceneFocusShift = 0f;

        public OldGuardCampWorld World => StageWorld as OldGuardCampWorld;

        protected override string PlayerStageName => OldGuardCampWorld.PlayerName;

        protected override RpgStageWorld AttachStageWorld(RectTransform authoredView) =>
            OldGuardCampWorld.Attach(this, authoredView);

        /// <summary>
        /// Walk from the camp road to the player's place at the roll call.
        /// Returns null when the camp cannot be built; M03 then opens on its card.
        /// </summary>
        public static OldGuardCampWalk BeginToRollTable(Transform parent, string name, Action arrived,
            bool holdWorldOnArrival = true) =>
            BeginWalk<OldGuardCampWalk>(parent, name, StartMarker, RollCallMarker, Vector2Int.zero,
                RpgUiLocalization.Get("walk.m03.camp.goal", RpgUiLocalization.English),
                RpgUiLocalization.Get("walk.m03.camp.goal", RpgUiLocalization.Chinese),
                arrived,
                RpgUiLocalization.Get("walk.m03.camp.arrive", RpgUiLocalization.English),
                RpgUiLocalization.Get("walk.m03.camp.arrive", RpgUiLocalization.Chinese),
                holdWorldOnArrival, RollCallArriveRadius, CampSceneFocusDrop, CampSceneFocusShift);

        /// <summary>
        /// The camp held still from the start with the player at the roll-call
        /// place: a backdrop for a panel, never walked. Null when the camp
        /// cannot be built.
        /// </summary>
        public static OldGuardCampWalk BeginHeldAtRollCall(Transform parent, string name)
        {
            OldGuardCampWalk walk = BeginSpotWalk<OldGuardCampWalk>(parent, name, RollCallMarker, Vector2Int.zero,
                string.Empty, string.Empty, CampSceneFocusDrop);
            if (walk == null)
                return null;
            if (walk.HoldHere() && walk.TakeRollCallPlace())
                return walk;
            walk.Release();
            return null;
        }

        /// <summary>
        /// Stand exactly at the roll-call place, facing Lu Jun, with the camera
        /// cut to the roll-call framing (arrival allows a small radius; the
        /// framing is tuned for this one spot).
        /// </summary>
        public bool TakeRollCallPlace()
        {
            if (!IsHolding || StageWorld == null || StageWorld.Map == null ||
                !StageWorld.Map.TryGetMarker(RollCallMarker, out Vector2Int place))
                return false;
            SetSceneFraming(CampSceneFocusDrop, CampSceneFocusShift);
            if (!PlaceAtCell(place))
                return false;
            FaceMarker(OldGuardCampWorld.LuJunMarker);
            StageWorld.CutCameraToFocus();
            return true;
        }

        /// <summary>From the held roll call, walk on to the informant's tent.</summary>
        public bool ContinueToInformant(Action arrived)
        {
            if (!ContinueTo(InformantTentMarker, Vector2Int.zero,
                    RpgUiLocalization.Get("walk.m03.informant.goal", RpgUiLocalization.English),
                    RpgUiLocalization.Get("walk.m03.informant.goal", RpgUiLocalization.Chinese),
                    arrived,
                    RpgUiLocalization.Get("walk.m03.informant.arrive", RpgUiLocalization.English),
                    RpgUiLocalization.Get("walk.m03.informant.arrive", RpgUiLocalization.Chinese)))
                return false;
            // Applies when the walk holds again at the tent.
            SetSceneFraming(InformantSceneFocusDrop, InformantSceneFocusShift);
            return true;
        }

        /// <summary>Turn the standing player toward a camp marker (e.g. Lu Jun).</summary>
        public void FaceMarker(string marker)
        {
            if (StageWorld != null && StageWorld.Map != null &&
                StageWorld.Map.TryGetMarker(marker, out Vector2Int cell))
                FaceToward(cell);
        }
    }
}
