using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// PLACEHOLDER (ART_REVIEW_REQUIRED): Baiji Island in the Red Salt
    /// islands for RC-03 ("白矶岛的多数"), built from the Linchao atlas until
    /// the island has its own art. The short-haul boat ties up at a plank
    /// pier; at its head stands the rota board where Chairman Luo meets
    /// whoever comes to "take people away", with miners and their crowbars
    /// along the quay (SCENE_SCRIPT_RC03 一). Behind the quay, the canteen,
    /// the night school and the Pump Two house; Lan Ruo stands at the pump
    /// house door. Existing NPC sprites stand in for the islanders.
    /// </summary>
    internal sealed class RpgBaijiIslandPlace : RpgCampaignPlace
    {
        public const string BoardStop = "baiji.rota_board";

        /// <summary>The rota board, just off the pier head.</summary>
        internal static readonly Vector2Int Board = new Vector2Int(12, 12);
        private static readonly Vector2Int Canteen = new Vector2Int(16, 18);
        private static readonly Vector2Int NightSchool = new Vector2Int(22, 18);
        private static readonly Vector2Int PumpHouse = new Vector2Int(28, 18);
        private readonly Func<string> directionKey;

        public RpgBaijiIslandPlace(Func<string> directionKey) => this.directionKey = directionKey;

        public override string WorldName => "Baiji Island";
        public override string TilesName => "Baiji Island tiles";
        public override int Width => 36;
        public override int Height => 26;
        /// <summary>On the pier, just off the boat.</summary>
        public override Vector2 Start => new Vector2(9.5f, 6.5f);

        public override RpgMapTriggerAnchor[] Stops => new[]
        {
            new RpgMapTriggerAnchor(BoardStop, Board, 1.5f)
        };

        public override HarborTileKind Tile(int x, int y)
        {
            // The pier: planks out from the quay to the boat.
            if (y >= 3 && y <= 9 && x >= 8 && x <= 10)
                return HarborTileKind.BridgePlank;
            if (x >= 4 && x <= 32 && y >= 10 && y <= 22)
            {
                // The canteen, the night school and the pump house stand in
                // one row; the rocks of the island rise behind them.
                if (y >= 19) return HarborTileKind.Footprint;
                // The rota board stands on the quay behind its stop.
                if (x == Board.x && y == Board.y + 1)
                    return HarborTileKind.Footprint;
                if (y == 10 && (x == 6 || x == 14 || x == 22 || x == 28))
                    return HarborTileKind.MooringPost;
                return y <= 12 ? HarborTileKind.QuayStone : HarborTileKind.PackedEarth;
            }
            if (y >= 23) return HarborTileKind.Footprint;
            if (y == 9 || x == 3 || x == 33) return HarborTileKind.WaterShallow;
            return (x * 11 + y * 5) % 19 == 0 ? HarborTileKind.WaterFoam :
                y < 4 ? HarborTileKind.WaterDeep : HarborTileKind.WaterCalm;
        }

        private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

        public override RpgMapDecor[] Dressing() => new[]
        {
            Prop("boat", 7, 5), Prop("boat", 14, 4), Prop("boat", 26, 5),
            Prop("notice_board", Board.x, Board.y + 1),
            // PLACEHOLDER buildings: the canteen, the night school's draughty
            // shed and the Pump Two house.
            Prop("house_c", Canteen.x, Canteen.y + 2), Prop("house_c", NightSchool.x, NightSchool.y + 2),
            Prop("warehouse", PumpHouse.x, PumpHouse.y + 2),
            Prop("barrel", PumpHouse.x + 2, PumpHouse.y + 1), Prop("barrel", PumpHouse.x + 3, PumpHouse.y + 1),
            Prop("crate_stack", 18, 11), Prop("sacks", 24, 11), Prop("rope_coil", 6, 11),
            Prop("net_pile", 31, 12), Prop("lantern_pole", NightSchool.x + 2, NightSchool.y + 1),
            Prop("crate", 26, 11)
        };

        public override IEnumerable<Figure> Cast(RpgPixelArtManifest art)
        {
            if (art == null) yield break;
            // Chairman Luo, white-haired, by his rota board.
            yield return new Figure("Chairman Luo", art.M00Veteran, new Vector2(13.4f, 12.8f), Vector2Int.left);
            // The miners who watch the boat come in, crowbars at their feet.
            yield return new Figure("Miner by the pier", art.M03VeteranNetMender, new Vector2(7.4f, 11.6f), Vector2Int.right);
            yield return new Figure("Miner with a crowbar", art.RescueRiggerIdle, new Vector2(11.0f, 11.3f), Vector2Int.down);
            yield return new Figure("Old miner", art.OuterHarborFisher, new Vector2(16.6f, 18.4f), Vector2Int.down);
            // Lan Ruo at the pump house door.
            yield return new Figure("Lan Ruo", art.WhitewaterRetreatCook, new Vector2(28.5f, 18.4f), Vector2Int.down);
        }

        public override (string Place, string Direction) Copy(RpgLargeMapExplorerController walker)
        {
            string place = walker.Position.y < 10f ? "rc03.baiji.place.pier" : "rc03.baiji.place.island";
            string direction = directionKey?.Invoke();
            return (place, string.IsNullOrEmpty(direction) ? "rc03.baiji.goal.board" : direction);
        }

        public override string ReturnKey => "rc03.baiji.return";
        public override string ReturnPromptKey => "rc03.baiji.return.prompt";
    }
}
