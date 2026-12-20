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
    /// The west end, right off the ferry, is the new theater (ST-01's second
    /// encounter): its stage door, the steps where the old boatmen wait
    /// with their doorplates, Liu Ling's portrait by the door, and the old
    /// warehouse at the far east end. Liu Ling's sprite (as on the White
    /// Reed road) appears at the stage door once the rehearsal is seen.
    /// On the house row, the courtyard gate of doors 17 and 18 (ST-05),
    /// with Yu He and Cheng Wu at their doors. M16 route C walks the same
    /// quay a year on: its cast is whoever the save puts in Jingwan.
    /// </summary>
    internal sealed class RpgJingwanQuayPlace : RpgCampaignPlace
    {
        public const string RegistryStop = "jingwan.registry";
        public const string BenchStop = "jingwan.yi_lei_bench";
        public const string HallStop = "jingwan.merchants_hall";
        public const string PastryStop = "jingwan.pastry";
        public const string BackstageStop = "jingwan.theater_backstage";
        public const string StepsStop = "jingwan.theater_steps";
        public const string PortraitStop = "jingwan.theater_portrait";
        public const string WarehouseStop = "jingwan.old_warehouse";
        public const string IntakeWindowStop = "jingwan.intake_window";
        public const string ShackStop = "jingwan.shi_leng_shack";
        public const string CourtyardStop = "jingwan.two_doors_courtyard";

        private static readonly Vector2Int Registry = new Vector2Int(15, 18);
        private static readonly Vector2Int Bench = new Vector2Int(26, 16);
        private static readonly Vector2Int Pastry = new Vector2Int(31, 18);
        private static readonly Vector2Int HallDoor = new Vector2Int(38, 19);
        private static readonly Vector2Int Backstage = new Vector2Int(7, 19);
        private static readonly Vector2Int Steps = new Vector2Int(10, 17);
        private static readonly Vector2Int Portrait = new Vector2Int(4, 18);
        private static readonly Vector2Int Warehouse = new Vector2Int(43, 19);
        private static readonly Vector2Int IntakeWindow = new Vector2Int(20, 19);
        private static readonly Vector2Int Shack = new Vector2Int(42, 14);
        private static readonly Vector2Int Courtyard = new Vector2Int(27, 19);
        private readonly Func<string> directionKey;
        private readonly Func<bool> liuLingAtStageDoor;
        private readonly Func<bool> yiLeiAtWindow;
        private readonly Func<bool> pairAtShack;
        private readonly Func<bool> chengWuAway;
        private readonly Func<bool> shiLengShown;
        private readonly Func<bool> oldWomanAtWindow;
        private readonly bool m16;
        private readonly Func<bool> ruiyaShown;

        /// <param name="yiLeiAtWindow">Yi Lei has left the bench for the intake window (RC-02).</param>
        /// <param name="pairAtShack">Shi Leng and the old woman were sent home to the shack.</param>
        /// <param name="chengWuAway">Cheng Wu took the survey job (ST-05) and is gone.</param>
        /// <param name="shiLengShown">Shi Leng is in Jingwan at all (default: yes, as in M10).</param>
        /// <param name="oldWomanAtWindow">The old woman sits outside the intake window
        /// (default: until the pair is sent home, as in M10).</param>
        /// <param name="m16">A year on (M16 route C): Ruiya, Yi Lei and Qi Que are in Linchao.</param>
        /// <param name="ruiyaShown">Ruiya came over on this crossing (M09 Rescued; default: yes).
        /// Otherwise the miner held at the registry stands in her place.</param>
        public RpgJingwanQuayPlace(Func<string> directionKey, Func<bool> liuLingAtStageDoor = null,
            Func<bool> yiLeiAtWindow = null, Func<bool> pairAtShack = null, Func<bool> chengWuAway = null,
            Func<bool> shiLengShown = null, Func<bool> oldWomanAtWindow = null, bool m16 = false,
            Func<bool> ruiyaShown = null)
        {
            this.chengWuAway = chengWuAway ?? (() => false);
            this.directionKey = directionKey;
            this.liuLingAtStageDoor = liuLingAtStageDoor ?? (() => false);
            this.yiLeiAtWindow = yiLeiAtWindow ?? (() => false);
            this.pairAtShack = pairAtShack ?? (() => false);
            this.shiLengShown = shiLengShown ?? (() => true);
            this.oldWomanAtWindow = oldWomanAtWindow ?? (() => !this.pairAtShack());
            this.m16 = m16;
            this.ruiyaShown = ruiyaShown ?? (() => true);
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
            new RpgMapTriggerAnchor(HallStop, HallDoor, 1.5f),
            new RpgMapTriggerAnchor(BackstageStop, Backstage, 1.5f),
            new RpgMapTriggerAnchor(StepsStop, Steps, 1.5f),
            new RpgMapTriggerAnchor(PortraitStop, Portrait, 1.5f),
            new RpgMapTriggerAnchor(WarehouseStop, Warehouse, 1.5f),
            new RpgMapTriggerAnchor(IntakeWindowStop, IntakeWindow, 1.5f),
            new RpgMapTriggerAnchor(ShackStop, Shack, 1.5f),
            new RpgMapTriggerAnchor(CourtyardStop, Courtyard, 1.5f)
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
                // The theater's stage door, the same kind of alcove.
                if ((x == Backstage.x || x == Backstage.x + 1) && y == Backstage.y + 1)
                    return HarborTileKind.PackedEarth;
                // The intake window: an alcove in the house front (RC-02).
                if ((x == IntakeWindow.x || x == IntakeWindow.x + 1) && y == IntakeWindow.y + 1)
                    return HarborTileKind.PackedEarth;
                // The courtyard gate of doors 17 and 18 (ST-05).
                if ((x == Courtyard.x || x == Courtyard.x + 1) && y == Courtyard.y + 1)
                    return HarborTileKind.PackedEarth;
                // Shi Leng's shack by the net racks (a placeholder rack).
                if ((x == Shack.x - 1 || x == Shack.x) && y == Shack.y + 1)
                    return HarborTileKind.Footprint;
                // Her portrait stands on a board by the theater.
                if (x == Portrait.x && y == Portrait.y + 1)
                    return HarborTileKind.Footprint;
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
            // PLACEHOLDER theater: a warehouse front hung with red banners;
            // the notice board stands in for Liu Ling's portrait.
            Prop("warehouse", 7, 20), Prop("banner_red", 6, 20), Prop("banner_red", 9, 20),
            Prop("notice_board", Portrait.x, Portrait.y + 1), Prop("warehouse", 12, 20), Prop("house_c", 20, 20),
            Prop("house_c", 26, 20), Prop("warehouse", 34, 20), Prop("warehouse", 42, 20),
            new RpgMapDecor("stall_red_cloth", Registry.x, 19, 2, 1),
            new RpgMapDecor("stall_blue_snacks", Pastry.x, 19, 2, 1),
            Prop("crate_stack", 10, 11), Prop("sacks", 19, 11), Prop("rope_coil", 24, 11),
            Prop("barrel", 26, 17), Prop("lantern_pole", 36, 19), Prop("lantern_pole", 41, 19),
            Prop("net_pile", 44, 12), Prop("crate", 30, 11),
            // PLACEHOLDER (ART_REVIEW_REQUIRED): Shi Leng's shack on the slope
            // is a net rack and pots until it has its own art.
            Prop("net_rack", Shack.x - 1, Shack.y + 1), Prop("pot_1", Shack.x + 1, Shack.y + 1),
            // PLACEHOLDER (ART_REVIEW_REQUIRED): the courtyard of doors 17
            // and 18 is the house front with a lantern until it has its own art.
            Prop("lantern_pole", Courtyard.x + 2, Courtyard.y)
        };

        public override IEnumerable<Figure> Cast(RpgPixelArtManifest art)
        {
            if (art == null) yield break;
            yield return new Figure("Registry clerk", art.HarborRepairer, new Vector2(16f, 19.6f), Vector2Int.down);
            // A year on (M16) Ruiya, Yi Lei and Qi Que are in Linchao.
            Func<bool> inM10 = () => !m16;
            // PLACEHOLDER (ART_REVIEW_REQUIRED): Ruiya, the fish-market
            // bookkeeper, borrows the evacuee hugging a bundle (her ledgers)
            // so she never shares Liu Ling's look at the theater door.
            yield return new Figure("Ruiya", art.WhitewaterRetreatCook, new Vector2(18.2f, 18.4f), Vector2Int.left,
                shown: () => !m16 && ruiyaShown());
            // Ruiya was not fetched on this crossing (SCENE_SCRIPT_M10 二·补):
            // the Third Brigade miner the war-dead roll lists waits there instead.
            // PLACEHOLDER (ART_REVIEW_REQUIRED): a Third Brigade veteran's sprite.
            yield return new Figure("Stopped miner", art.M03VeteranStandardBearer, new Vector2(18.2f, 18.4f),
                Vector2Int.left, shown: () => !m16 && !ruiyaShown());
            yield return new Figure("Yi Lei", art.M00MemorialWoman, new Vector2(27.3f, 17.4f), Vector2Int.left,
                shown: () => !m16 && !yiLeiAtWindow());
            yield return new Figure("Yi Lei at the window", art.M00MemorialWoman, new Vector2(20.5f, 19.7f),
                Vector2Int.down, shown: () => !m16 && yiLeiAtWindow());
            yield return new Figure("Shi Leng", art.M03VeteranTidalGuide, new Vector2(20.4f, 18.2f), Vector2Int.up,
                shown: () => shiLengShown() && !pairAtShack());
            yield return new Figure("Old woman", art.JiangAunt, new Vector2(21.3f, 18.0f), Vector2Int.up,
                shown: oldWomanAtWindow);
            yield return new Figure("Shi Leng at the shack", art.M03VeteranTidalGuide, new Vector2(41.6f, 14.2f),
                Vector2Int.down, shown: () => shiLengShown() && pairAtShack());
            // ST-05: Yu He by her oven, Cheng Wu at his window (borrowed sprites).
            // PLACEHOLDER (ART_REVIEW_REQUIRED): Yu He borrows the M00 veteran,
            // a look no one else wears on this quay; never the hero's own.
            yield return new Figure("Yu He", art.M00Veteran, new Vector2(26.6f, 19.7f), Vector2Int.down);
            yield return new Figure("Cheng Wu", art.M03VeteranForwardLookout, new Vector2(28.4f, 19.7f),
                Vector2Int.down, shown: () => !chengWuAway());
            yield return new Figure("Qi Que", art.QiQue, new Vector2(33.4f, 18.4f), Vector2Int.left, shown: inM10);
            yield return new Figure("Old boatman", art.OuterHarborFisher, new Vector2(10.5f, 17.6f), Vector2Int.up);
            yield return new Figure("Old boatman 2", art.M03VeteranNetMender, new Vector2(11.6f, 17.2f), Vector2Int.left);
            yield return new Figure("Warehouse owner", art.MiningFamilySaltVendor, new Vector2(43.6f, 19.5f), Vector2Int.down);
            yield return new Figure("Liu Ling", art.SeranLetterCarrier, new Vector2(7.9f, 19.7f), Vector2Int.down,
                shown: liuLingAtStageDoor);
        }

        public override (string Place, string Direction) Copy(RpgLargeMapExplorerController walker)
        {
            float x = walker.Position.x;
            float y = walker.Position.y;
            string place = x < 11 && y >= 15f ? "m10.jingwan.place.theater"
                : x < 11 ? "m10.jingwan.place.berths"
                : x >= 35 ? "m10.jingwan.place.hall"
                : "m10.jingwan.place.quay";
            string direction = directionKey?.Invoke();
            return (place, string.IsNullOrEmpty(direction) ? "m10.jingwan.goal.registry" : direction);
        }

        public override string ReturnKey => "m10.jingwan.return";
        public override string ReturnPromptKey => "m10.jingwan.return.prompt";
    }
}
