using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// One walkable place for <see cref="RpgCampaignRoute"/>: its tiles,
    /// stops, dressing, standing cast and the copy its HUD shows. The route
    /// owns the walker and the stops' panels; a place is data only.
    /// </summary>
    internal abstract class RpgCampaignPlace
    {
        /// <summary>A placeholder figure standing on the place.</summary>
        internal readonly struct Figure
        {
            public Figure(string name, Sprite sprite, Vector2 spot, Vector2Int facing, int order = 6,
                System.Func<bool> shown = null)
            {
                Name = name;
                Sprite = sprite;
                Spot = spot;
                Facing = facing;
                Order = order;
                Shown = shown;
            }

            public string Name { get; }
            public Sprite Sprite { get; }
            public Vector2 Spot { get; }
            public Vector2Int Facing { get; }
            public int Order { get; }
            /// <summary>Whether the figure stands there now; null always.</summary>
            public System.Func<bool> Shown { get; }
        }

        /// <summary>A warm glow drawn above the evening wash.</summary>
        internal readonly struct Lamp
        {
            public Lamp(Vector2 position, float radius, Color color)
            {
                Position = position;
                Radius = radius;
                Color = color;
            }

            public Vector2 Position { get; }
            public float Radius { get; }
            public Color Color { get; }
        }

        public abstract string WorldName { get; }
        public abstract string TilesName { get; }
        public abstract int Width { get; }
        public abstract int Height { get; }
        public abstract Vector2 Start { get; }
        public abstract RpgMapTriggerAnchor[] Stops { get; }
        public abstract HarborTileKind Tile(int x, int y);
        public abstract RpgMapDecor[] Dressing();
        /// <summary>The White Reed troupe (Liu Ling, Liu Man, A Shao) stands here.</summary>
        public virtual bool HasTroupe => false;
        public virtual IEnumerable<Figure> Cast(RpgPixelArtManifest art) { yield break; }

        /// <summary>String keys of the place name and the direction hint for where the walker stands.</summary>
        public abstract (string Place, string Direction) Copy(RpgLargeMapExplorerController walker);
        public virtual string ReturnKey => "ui.campaign_map.return";
        public virtual string ReturnPromptKey => "ui.campaign_map.return.prompt";

        /// <summary>The dusk wash over the place, or null by day.</summary>
        public virtual Color? Evening => null;
        /// <summary>Lamps lit above the wash; only drawn in the evening.</summary>
        public virtual IReadOnlyList<Lamp> Lamps => System.Array.Empty<Lamp>();

        public static readonly RpgCampaignPlace WhiteReed = new WhiteReedRoad(evening: false);
        /// <summary>The same road at dusk, the evening after the M02 playbill:
        /// the troupe's one night, its stage and the road's lanterns lit.</summary>
        public static readonly RpgCampaignPlace WhiteReedEvening = new WhiteReedRoad(evening: true);

        /// <summary>The western road, Linchao to the White Reed ferry and plain.</summary>
        private sealed class WhiteReedRoad : RpgCampaignPlace
        {
            private static readonly Vector2Int Ferry = new Vector2Int(8, 18);
            // Dusk, close to Linchao's dusk sky (LinchaoSquareWorld.SkyColorAt):
            // a dim rose-violet wash; lamps in lantern and footlight amber.
            private static readonly Color DuskWash = new Color(0.30f, 0.16f, 0.24f, 0.42f);
            private static readonly Color Lantern = new Color(1f, 0.72f, 0.36f, 0.55f);
            private static readonly Color Footlight = new Color(1f, 0.82f, 0.5f, 0.42f);
            private readonly bool evening;

            public WhiteReedRoad(bool evening) => this.evening = evening;

            public override Color? Evening => evening ? DuskWash : (Color?)null;

            // The lamps sit at the top of each lantern pole (2.75 tiles tall)
            // and along the front of the troupe's stage.
            public override IReadOnlyList<Lamp> Lamps => !evening ? System.Array.Empty<Lamp>() : new[]
            {
                new Lamp(new Vector2(24.5f, 25.4f), 1.4f, Lantern),
                new Lamp(new Vector2(49.5f, 25.4f), 1.4f, Lantern),
                new Lamp(new Vector2(RpgCampaignRoute.HillPath.x + 0.5f, RpgCampaignRoute.HillPath.y + 3.4f), 1.4f, Lantern),
                new Lamp(new Vector2(RpgCampaignRoute.StageDoor.x + 1f, RpgCampaignRoute.StageDoor.y + 1.6f), 2.6f, Footlight),
                new Lamp(new Vector2(RpgCampaignRoute.StageDoor.x - 0.4f, RpgCampaignRoute.StageDoor.y + 2.8f), 0.9f, Lantern),
                new Lamp(new Vector2(RpgCampaignRoute.StageDoor.x + 2.4f, RpgCampaignRoute.StageDoor.y + 2.8f), 0.9f, Lantern)
            };

            public override string WorldName => "White Reed road";
            public override string TilesName => "West road tiles";
            public override int Width => 64;
            public override int Height => 38;
            public override Vector2 Start => new Vector2(54.5f, 18.5f);
            public override bool HasTroupe => true;

            public override RpgMapTriggerAnchor[] Stops => new[]
            {
                new RpgMapTriggerAnchor(RpgCampaignRoute.FerryStop, Ferry, 2f),
                new RpgMapTriggerAnchor(RpgCampaignRoute.TroupeStop, RpgCampaignRoute.StageDoor, 1.5f),
                new RpgMapTriggerAnchor(RpgCampaignRoute.HillPathStop, RpgCampaignRoute.HillPath, 1.5f),
                new RpgMapTriggerAnchor(RpgCampaignRoute.SaltLandingStop, RpgCampaignRoute.SaltLanding, 1.5f)
            };

            // Two plank paths around the inlet. The shore can be approached
            // from either bank, but open water and building footprints block.
            public override HarborTileKind Tile(int x, int y)
            {
                Vector2Int stageDoor = RpgCampaignRoute.StageDoor;
                Vector2Int hillPath = RpgCampaignRoute.HillPath;
                if (x >= 25 && x <= 39)
                {
                    if (y == 15 || y == 16 || y == 20 || y == 21)
                        return HarborTileKind.BridgePlank;
                    if (y == 14 || y == 22)
                        if ((x - 25) % 7 == 0) return HarborTileKind.MooringPost;
                }
                else if (x >= 5 && x <= 59)
                {
                    // The stage door: a 2x2 alcove off the plain.
                    if ((x == stageDoor.x || x == stageDoor.x + 1) &&
                        (y == stageDoor.y - 1 || y == stageDoor.y))
                        return HarborTileKind.PackedEarth;
                    // RC-05: the foot of the hill path toward Zhongling, a
                    // 2x2 alcove like the stage door.
                    if ((x == hillPath.x || x == hillPath.x + 1) &&
                        (y == hillPath.y - 1 || y == hillPath.y))
                        return HarborTileKind.PackedEarth;
                    if (y >= 23 && y <= 26) return HarborTileKind.Footprint;
                    if (y >= 14 && y <= 22)
                    {
                        if (x <= 6 && (y == 18 || y == 19)) return HarborTileKind.Footprint;
                        if (y == 14 && (x == 10 || x == 19 || x == 42 || x == 56))
                            return HarborTileKind.Footprint;
                        if (x < 10) return HarborTileKind.BridgePlank;
                        if (x < 25) return HarborTileKind.PackedEarth;
                        return y >= 17 && y <= 19 ? HarborTileKind.SaltCobble : HarborTileKind.QuayStone;
                    }
                }
                if (y == 13 || x == 4 || x == 60) return HarborTileKind.WaterShallow;
                return (x * 13 + y * 7) % 23 == 0 ? HarborTileKind.WaterFoam :
                    y < 11 || y > 28 ? HarborTileKind.WaterDeep : HarborTileKind.WaterCalm;
            }

            private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

            public override RpgMapDecor[] Dressing()
            {
                Vector2Int stageDoor = RpgCampaignRoute.StageDoor;
                return new[]
                {
                    new RpgMapDecor("stall_blue_snacks", 5, 18, 2, 2),
                    Prop("boat", 3, 17), Prop("boat", 8, 11), Prop("rope_coil", 10, 14),
                    Prop("net_rack", 9, 23), Prop("house_c", 14, 23),
                    // The touring troupe: a costume rack beside the stage door.
                    Prop("stall_red_cloth", 19, 23), new RpgMapDecor("stage", stageDoor.x, stageDoor.y + 1, 2, 0),
                    Prop("barrel", 19, 14), Prop("pot_0", 16, 23), Prop("lantern_pole", 24, 23),
                    Prop("boat", 32, 11), Prop("net_pile", 41, 23), Prop("sacks", 42, 14),
                    Prop("warehouse", 45, 23), Prop("house_c", 52, 23), Prop("crate_stack", 56, 14),
                    Prop("lantern_pole", 49, 23), Prop("crate", 55, 23), Prop("barrel", 57, 23),
                    Prop("boat", 50, 11), Prop("boat", 60, 19),
                    // PLACEHOLDER (ART_REVIEW_REQUIRED): RC-05's hill path is
                    // marked by a lantern pole and the third squad's salt by
                    // sacks on the landing until they have their own art.
                    // The pole stands at the head of the alcove, where the
                    // path climbs: beside it, the house in front hid it and
                    // the alcove read as a gap in the wall.
                    Prop("lantern_pole", RpgCampaignRoute.HillPath.x, RpgCampaignRoute.HillPath.y + 1),
                    Prop("sacks", RpgCampaignRoute.SaltLanding.x + 1, RpgCampaignRoute.SaltLanding.y + 1)
                };
            }

            // The blue stall (5..7, 18..20) is staffed: its cook stands behind
            // the counter, drawn behind the stall with head and shoulders
            // above the awning.
            private static readonly Vector2 StallCookSpot = new Vector2(6f, 19.75f);

            // PLACEHOLDER (ART_REVIEW_REQUIRED): the salt boat's boatman is an
            // existing fisher sprite, and the cook at the blue stall the harbor
            // repairer, until they have their own.
            public override IEnumerable<Figure> Cast(RpgPixelArtManifest art)
            {
                if (art == null) yield break;
                yield return new Figure("Flatbread cook", art.HarborRepairer, StallCookSpot, Vector2Int.down);
                yield return new Figure("Salt boatman", art.OuterHarborFisher,
                    new Vector2(RpgCampaignRoute.SaltLanding.x - 0.6f, RpgCampaignRoute.SaltLanding.y + 0.2f),
                    Vector2Int.right);
            }

            public override (string Place, string Direction) Copy(RpgLargeMapExplorerController walker)
            {
                bool atFerry = walker.TryFindNearestTrigger(out RpgMapTriggerAnchor stop) &&
                    stop.Id == RpgCampaignRoute.FerryStop;
                float x = walker.Position.x;
                if (atFerry)
                    return ("ui.campaign_map.place.white_reed_ferry", "ui.campaign_map.direction.east_to_linchao");
                if (x < 11)
                    return ("ui.campaign_map.place.white_reed_ferry", "ui.campaign_map.direction.blue_awning");
                if (x < 25)
                    return ("ui.campaign_map.place.white_reed_plain", "ui.campaign_map.direction.west_to_ferry");
                if (x < 40)
                    return ("ui.campaign_map.place.boardwalk", "ui.campaign_map.direction.west_to_ferry");
                return ("ui.campaign_map.place.linchao_harbor", "ui.campaign_map.direction.west_bridges");
            }
        }
    }
}
