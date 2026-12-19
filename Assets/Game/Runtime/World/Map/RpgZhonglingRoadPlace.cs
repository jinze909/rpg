using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// PLACEHOLDER (ART_REVIEW_REQUIRED): the Zhongling mountain road for
    /// ST-04 ("钟岭的回声会咬人"), built from the Linchao atlas until
    /// Zhongling has its own art. The road runs west from where the player
    /// comes down from town, past the emptied mule cart and the old bell
    /// under the cliff, to the valley mouth where Sang Jing and Meng Hui
    /// wait. A path climbs the cliff to the high ground above the valley.
    /// Existing NPC sprites stand in for Sang Jing and Meng Hui; the gong
    /// stands in for the old bell, crates and sacks for the strewn load.
    /// </summary>
    internal sealed class RpgZhonglingRoadPlace : RpgCampaignPlace
    {
        public const string CartStop = "zhongling.mule_cart";
        public const string BellStop = "zhongling.old_bell";
        public const string RidgeStop = "zhongling.ridge";
        public const string MouthStop = "zhongling.valley_mouth";

        // The road is the band y 9..13 from x 4 to 35, under a rocky verge
        // (y 14..16) and the cliff. The ridge path climbs x 12..16 to y 21.
        internal static readonly Vector2Int Cart = new Vector2Int(28, 10);
        internal static readonly Vector2Int Bell = new Vector2Int(22, 16);
        internal static readonly Vector2Int Ridge = new Vector2Int(14, 20);
        internal static readonly Vector2Int Mouth = new Vector2Int(5, 12);
        private const int RoadWest = 4, RoadEast = 35;
        private const int RidgeWest = 12, RidgeEast = 16, RidgeTop = 21;
        private readonly Func<string> directionKey;

        public RpgZhonglingRoadPlace(Func<string> directionKey) => this.directionKey = directionKey;

        public override string WorldName => "Zhongling road";
        public override string TilesName => "Zhongling road tiles";
        public override int Width => 40;
        public override int Height => 26;
        /// <summary>At the east end, where the road comes down from town.</summary>
        public override Vector2 Start => new Vector2(34.5f, 11.5f);

        public override RpgMapTriggerAnchor[] Stops => new[]
        {
            new RpgMapTriggerAnchor(CartStop, Cart, 1.5f),
            new RpgMapTriggerAnchor(BellStop, Bell, 1.5f),
            new RpgMapTriggerAnchor(RidgeStop, Ridge, 1.5f),
            new RpgMapTriggerAnchor(MouthStop, Mouth, 1.5f)
        };

        public override HarborTileKind Tile(int x, int y)
        {
            if (x >= RoadWest && x <= RoadEast)
            {
                // The emptied cart and its strewn load block the road's
                // south edge; the old bell hangs on a frame at the cliff foot.
                if (y == Cart.y - 1 && x >= Cart.x - 1 && x <= Cart.x + 2)
                    return HarborTileKind.Footprint;
                if (y >= 9 && y <= 13) return HarborTileKind.PackedEarth;
                if (y >= 14 && y <= 16) return HarborTileKind.QuayStone;
                if (y == 8) return HarborTileKind.WaterShallow;
            }
            // The path up the cliff to the high ground over the valley.
            if (x >= RidgeWest && x <= RidgeEast && y >= 17 && y <= RidgeTop)
                return HarborTileKind.QuayStone;
            if (y >= 9) return HarborTileKind.Footprint;
            // The stream below the road.
            return (x * 13 + y * 7) % 23 == 0 ? HarborTileKind.WaterFoam :
                y < 4 ? HarborTileKind.WaterDeep : HarborTileKind.WaterCalm;
        }

        private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

        public override RpgMapDecor[] Dressing() => new[]
        {
            // PLACEHOLDER: the emptied mule cart and its load.
            Prop("crate_marked", Cart.x - 1, Cart.y - 1), Prop("crate", Cart.x, Cart.y - 1),
            Prop("sacks", Cart.x + 1, Cart.y - 1), Prop("rope_coil", Cart.x + 2, Cart.y - 1),
            // PLACEHOLDER: the gong stands in for the old bell on its frame.
            Prop("gong", Bell.x, Bell.y + 1),
            // The valley mouth between two trees at the west end.
            Prop("tree_big", 3, 14), Prop("tree_big", 3, 9),
            // The cliff above the road.
            Prop("tree_big", 8, 18), Prop("tree_big", 19, 19), Prop("tree_big", 27, 18),
            Prop("tree_big", 33, 19), Prop("tree_big", RidgeEast + 2, RidgeTop - 1)
        };

        // PLACEHOLDER (ART_REVIEW_REQUIRED): Sang Jing and Meng Hui wait at
        // the valley mouth in borrowed sprites.
        public override IEnumerable<Figure> Cast(RpgPixelArtManifest art)
        {
            if (art == null) yield break;
            yield return new Figure("Sang Jing", art.RescueRiggerIdle,
                new Vector2(Mouth.x + 1.6f, Mouth.y + 1.4f), Vector2Int.left);
            yield return new Figure("Meng Hui", art.M00MemorialWoman,
                new Vector2(Mouth.x + 2.6f, Mouth.y + 1.2f), Vector2Int.left);
        }

        public override (string Place, string Direction) Copy(RpgLargeMapExplorerController walker)
        {
            Vector2 at = walker.Position;
            string place = at.y >= 17f ? "st04.zhongling_road.place.ridge"
                : at.x < 9f ? "st04.zhongling_road.place.valley_mouth"
                : "st04.zhongling_road.place.road";
            string direction = directionKey?.Invoke();
            return (place, string.IsNullOrEmpty(direction) ? "st04.zhongling_road.goal.clues" : direction);
        }

        public override string ReturnKey => "st04.zhongling_road.return";
        public override string ReturnPromptKey => "st04.zhongling_road.return.prompt";
    }
}
