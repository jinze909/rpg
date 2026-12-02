using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// M03 on foot: the player comes down the camp road onto the tidal flats
    /// at dusk, walks past the ranks of the old guard and stops in front of
    /// Lu Jun's roll table, where the conversation plays on location. The
    /// optional visit to the mine informant continues the same held walk to
    /// the ragged tent at the east edge (RpgStageWalk.ContinueTo).
    /// The walk owns no story state; see RpgStageWalk.
    /// </summary>
    public sealed class OldGuardCampWalk : RpgStageWalk
    {
        public const string StartMarker = "player_start";
        public const string TableMarker = "roll_table";
        /// <summary>The player stops on the muster side of the table, facing Lu Jun across it.</summary>
        public static readonly Vector2Int TableFrontOffset = new Vector2Int(0, -2);
        public const string InformantTentMarker = "informant_tent";
        public const float TableArriveRadius = 2f;
        /// <summary>
        /// Camera centre below the player while Lu Jun talks: low enough that
        /// Lu Jun behind his table stays in frame above the player and the
        /// dialogue box keeps the bottom band.
        /// </summary>
        public const float CampSceneFocusDrop = 0.7f;

        public OldGuardCampWorld World => StageWorld as OldGuardCampWorld;

        protected override string PlayerStageName => OldGuardCampWorld.PlayerName;

        protected override RpgStageWorld AttachStageWorld(RectTransform authoredView) =>
            OldGuardCampWorld.Attach(this, authoredView);

        /// <summary>
        /// Walk from the camp road to the front of Lu Jun's roll table. Returns
        /// null when the camp cannot be built; M03 then opens on its card.
        /// </summary>
        public static OldGuardCampWalk BeginToRollTable(Transform parent, string name, Action arrived,
            bool holdWorldOnArrival = true) =>
            BeginWalk<OldGuardCampWalk>(parent, name, StartMarker, TableMarker, TableFrontOffset,
                "Walk down onto the flats. Lu Jun's roll table stands before the ranks.",
                "下到滩涂上去。陆钧的点名桌就在队列前头。",
                arrived,
                "Lu Jun's table. Press {0} / Pad A to stand before it.",
                "陆钧的桌前。按 {0}／手柄 A 站定。",
                holdWorldOnArrival, TableArriveRadius, CampSceneFocusDrop);

        /// <summary>From the held table, walk on to the informant's tent.</summary>
        public bool ContinueToInformant(Action arrived) =>
            ContinueTo(InformantTentMarker, Vector2Int.zero,
                "The mine informant's ragged tent is at the east edge of the camp. Walk there.",
                "矿区线人的破帐篷在营地东边。走过去。",
                arrived,
                "The informant's tent. Press {0} / Pad A to duck inside.",
                "线人的帐篷。按 {0}／手柄 A 掀帘进去。");

        /// <summary>Turn the standing player toward a camp marker (e.g. Lu Jun).</summary>
        public void FaceMarker(string marker)
        {
            if (StageWorld != null && StageWorld.Map != null &&
                StageWorld.Map.TryGetMarker(marker, out Vector2Int cell))
                FaceToward(cell);
        }
    }
}
