using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// A free walk through Linchao between two story scenes: the player
    /// leaves one place in the town on foot and the next scene opens only
    /// when they reach its door and interact. The walk owns no story state;
    /// it reports arrival once and removes itself.
    ///
    /// The town is the shared LinchaoSquareWorld. The walker moves in stage
    /// coordinates against the map's walk mask, exactly like M00's plaza
    /// (see RpgStageWalk for the shared walk, hold and release behaviour).
    ///
    /// With holdWorldOnArrival the walk does not remove itself on arrival:
    /// it stops taking input, hides its objective, keeps the player standing
    /// at the door and frames the town for the scene that opens there, so
    /// that scene plays on location. Its owner calls Release when the scene
    /// ends.
    /// </summary>
    public sealed class LinchaoTownWalk : RpgStageWalk
    {
        public LinchaoSquareWorld World => StageWorld as LinchaoSquareWorld;

        protected override string PlayerStageName => "M00 player";

        protected override RpgStageWorld AttachStageWorld(RectTransform authoredView) =>
            LinchaoSquareWorld.Attach(this, authoredView);

        // The memorial stands on its plinth in every town scene.
        protected override void AddStageArt(RectTransform view, RpgPixelArtManifest manifest)
        {
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(view, "M00 memorial stone",
                Vector2.zero, new Vector2(48f, 48f), manifest.M00MemorialStele);
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(view, "M00 memorial statue",
                Vector2.zero, new Vector2(48f, 64f), manifest.M00MemorialStatue);
        }

        /// <summary>
        /// Start a walk from one map marker to another. Returns null when the
        /// town cannot be built; callers then continue to the next scene
        /// directly, as before the town existed.
        /// </summary>
        public static LinchaoTownWalk Begin(Transform parent, string name, string fromMarker, string toMarker,
            string englishGoal, string chineseGoal, Action arrived,
            string englishArrive = "You are there. Press {0} / Pad A.",
            string chineseArrive = "到了。按 {0}／手柄 A。",
            bool holdWorldOnArrival = false) =>
            BeginWalk<LinchaoTownWalk>(parent, name, fromMarker, toMarker, Vector2Int.zero,
                englishGoal, chineseGoal, arrived, englishArrive, chineseArrive, holdWorldOnArrival,
                ArriveRadius, SceneFocusDrop);
    }
}
