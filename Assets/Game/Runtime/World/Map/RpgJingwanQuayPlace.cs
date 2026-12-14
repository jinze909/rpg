using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// PLACEHOLDER (ART_REVIEW_REQUIRED): the Jingwan quay for M10, built
    /// from the Linchao atlas until Jingwan has its own art. The ferry ties
    /// up at the west berths; the quay runs east past the registry desk,
    /// Yi Lei's bench and a pastry stall to the merchants' hall door.
    /// Existing NPC sprites stand in for the clerk, Ruiya, Yi Lei and Qi Que.
    /// </summary>
    internal sealed class RpgJingwanQuayPlace : RpgCampaignPlace
    {
        public const string RegistryStop = "jingwan.registry";
        public const string BenchStop = "jingwan.yi_lei_bench";
        public const string HallStop = "jingwan.merchants_hall";
        public const string PastryStop = "jingwan.pastry";

        private static readonly Vector2Int Registry = new Vector2Int(15, 18);
        private static readonly Vector2Int Bench = new Vector2Int(26, 16);
        private static readonly Vector2Int Pastry = new Vector2Int(31, 18);
        private static readonly Vector2Int HallDoor = new Vector2Int(38, 19);
        private readonly Func<string> directionKey;

        public RpgJingwanQuayPlace(Func<string> directionKey)
        {
            this.directionKey = directionKey;
        }

        public override string WorldName => "Jingwan quay";
        public override string TilesName => "Jingwan quay tiles";
        public override int Width => 48;
        public override int Height => 30;
        /// <summary>At the head of the west berth, just off the ferry.</summary>
        public override Vector2 Start => new Vector2(7.5f, 10.5f);

        public override RpgMapTriggerAnchor[] Stops => new[]
        {
            new RpgMapTriggerAnchor(RegistryStop, Registry, 1.5f),
            new RpgMapTriggerAnchor(BenchStop, Bench, 1.5f),
            new RpgMapTriggerAnchor(PastryStop, Pastry, 1.5f),
            new RpgMapTriggerAnchor(HallStop, HallDoor, 1.5f)
        };

        public override HarborTileKind Tile(int x, int y)
        {
            // The berths: two plank piers out into the harbour.
            if (y >= 5 && y <= 9 && ((x >= 6 && x <= 8) || (x >= 22 && x <= 23)))
                return HarborTileKind.BridgePlank;
            if (x >= 4 && x <= 44 && y >= 10 && y <= 25)
            {
                // The hall door: an alcove cut into the north row.
                if ((x == HallDoor.x || x == HallDoor.x + 1) && y == HallDoor.y + 1)
                    return HarborTileKind.PackedEarth;
                if (y >= 20) return HarborTileKind.Footprint;
                // The registry desk and the pastry stall stand on the quay.
                if (y == 19 && (x == Registry.x || x == Registry.x + 1 || x == Pastry.x || x == Pastry.x + 1))
                    return HarborTileKind.Footprint;
                if (y == 10 && (x == 12 || x == 18 || x == 28 || x == 34))
                    return HarborTileKind.MooringPost;
                return y == 14 || y == 15 ? HarborTileKind.SaltCobble : HarborTileKind.QuayStone;
            }
            if (y >= 26) return HarborTileKind.Footprint;
            if (y == 9 || x == 3 || x == 45) return HarborTileKind.WaterShallow;
            return (x * 13 + y * 7) % 23 == 0 ? HarborTileKind.WaterFoam :
                y < 5 ? HarborTileKind.WaterDeep : HarborTileKind.WaterCalm;
        }

        private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

        public override RpgMapDecor[] Dressing() => new[]
        {
            Prop("boat", 5, 6), Prop("boat", 10, 5), Prop("boat", 20, 6), Prop("boat", 25, 5),
            Prop("boat", 33, 6), Prop("boat", 41, 5),
            Prop("house_c", 6, 20), Prop("warehouse", 12, 20), Prop("house_c", 20, 20),
            Prop("house_c", 26, 20), Prop("warehouse", 34, 20), Prop("warehouse", 42, 20),
            new RpgMapDecor("stall_red_cloth", Registry.x, 19, 2, 1),
            new RpgMapDecor("stall_blue_snacks", Pastry.x, 19, 2, 1),
            Prop("crate_stack", 10, 11), Prop("sacks", 19, 11), Prop("rope_coil", 24, 11),
            Prop("barrel", 26, 17), Prop("lantern_pole", 36, 19), Prop("lantern_pole", 41, 19),
            Prop("net_pile", 44, 12), Prop("crate", 30, 11)
        };

        public override IEnumerable<Figure> Cast(RpgPixelArtManifest art)
        {
            if (art == null) yield break;
            yield return new Figure("Registry clerk", art.HarborRepairer, new Vector2(16f, 19.6f), Vector2Int.down);
            yield return new Figure("Ruiya", art.SeranLetterCarrier, new Vector2(18.2f, 18.4f), Vector2Int.left);
            yield return new Figure("Yi Lei", art.M00MemorialWoman, new Vector2(27.3f, 17.4f), Vector2Int.left);
            yield return new Figure("Qi Que", art.QiQue, new Vector2(33.4f, 18.4f), Vector2Int.left);
        }

        public override (string Place, string Direction) Copy(RpgLargeMapExplorerController walker)
        {
            float x = walker.Position.x;
            string place = x < 11 ? "m10.jingwan.place.berths"
                : x >= 35 ? "m10.jingwan.place.hall"
                : "m10.jingwan.place.quay";
            string direction = directionKey?.Invoke();
            return (place, string.IsNullOrEmpty(direction) ? "m10.jingwan.goal.registry" : direction);
        }

        public override string ReturnKey => "m10.jingwan.return";
        public override string ReturnPromptKey => "m10.jingwan.return.prompt";
    }
}
