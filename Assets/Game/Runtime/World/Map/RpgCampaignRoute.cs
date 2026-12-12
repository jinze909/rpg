using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>The first stretch of the western road. Only the current
    /// walkable tile crosses the campaign boundary, via the story ledger.</summary>
    public sealed class RpgCampaignRoute : IDisposable
    {
        private const int Width = 64, Height = 38;
        private static readonly Vector2Int Ferry = new Vector2Int(8, 18);
        private readonly RpgLargeMapExplorerController walker;
        private readonly RpgLargeMapChunkRenderer chunks;
        private readonly RpgMapDecorRenderer decor;
        private readonly RpgMapActorVisualBinder guide;
        private readonly Action leave;
        private readonly int openedFrame;
        private Func<bool> canInvestigate;
        private Func<RC01ChenYanView> openCase;
        private RC01ChenYanView investigation;
        private readonly GameObject world;

        public RpgCampaignMapHud Hud { get; }
        public Vector2 Position => walker.Position;
        public bool AtFerry => walker.TryFindNearestTrigger(out _);
        internal int Footing => 1 + Mathf.FloorToInt(Position.x) + Width * Mathf.FloorToInt(Position.y);

        internal RpgCampaignRoute(Transform parent, int savedTile, Action leave)
        {
            this.leave = leave;
            openedFrame = Time.frameCount;
            walker = new RpgLargeMapExplorerController(Width, Height,
                new Bounds(new Vector3(Width / 2f, Height / 2f), new Vector3(Width, Height, 1)),
                new Vector2(54.5f, 18.5f), Walkable, null,
                new[] { new RpgMapTriggerAnchor("white-reed.ferry", Ferry, 2f) }, 6f);
            if (savedTile > 0 && savedTile <= Width * Height)
                walker.TryPlaceAtWalkableTile(new Vector2Int((savedTile - 1) % Width, (savedTile - 1) / Width));

            // Isolate the route from the existing scene camera and lights.
            world = new GameObject("White Reed road");
            world.transform.position = new Vector3(4096, 4096, 0);
            try
            {
                chunks = RpgLargeMapChunkRenderer.BuildStreaming(world.transform, "West road tiles",
                    Width, Height, (x, y) => (int)Tile(x, y), true, null, Position, 1);
                decor = RpgMapDecorRenderer.Build(chunks.RootObject.transform, Dressing(),
                    RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
                var art = RpgPixelArtManifest.LoadDefault();
                guide = new RpgMapActorVisualBinder(chunks.RootObject.transform, "Wayfarer",
                    art.FerryGuideIdle, art.FerryGuideWalk1, art.FerryGuideWalk2, art.FerryGuideBrace);
                guide.Sync(Position, walker.Facing, RpgActorVisualState.Idle);
                Hud = new RpgCampaignMapHud(parent, world.transform, walker, Leave);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Two plank paths around the inlet. The shore can be approached
        // from either bank, but open water and building footprints block.
        private static HarborTileKind Tile(int x, int y)
        {
            if (x >= 25 && x <= 39)
            {
                if (y == 15 || y == 16 || y == 20 || y == 21)
                    return HarborTileKind.BridgePlank;
                if (y == 14 || y == 22)
                    if ((x - 25) % 7 == 0) return HarborTileKind.MooringPost;
            }
            else if (x >= 5 && x <= 59)
            {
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

        private static bool Walkable(int x, int y) =>
            RedSaltHarborMapLayout.IsWalkable(Tile(x, y));

        private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

        private static RpgMapDecor[] Dressing() => new[]
        {
            new RpgMapDecor("stall_blue_snacks", 5, 18, 2, 2),
            Prop("boat", 3, 17), Prop("boat", 8, 11), Prop("rope_coil", 10, 14),
            Prop("net_rack", 9, 23), Prop("house_c", 14, 23), Prop("fish_rack", 19, 23),
            Prop("barrel", 19, 14), Prop("pot_0", 16, 23), Prop("lantern_pole", 24, 23),
            Prop("boat", 32, 11), Prop("net_pile", 41, 23), Prop("sacks", 42, 14),
            Prop("warehouse", 45, 23), Prop("house_c", 52, 23), Prop("crate_stack", 56, 14),
            Prop("lantern_pole", 49, 23), Prop("crate", 55, 23), Prop("barrel", 57, 23),
            Prop("boat", 50, 11), Prop("boat", 60, 19)
        };

        internal void BindFerry(Func<bool> available, Func<RC01ChenYanView> open)
        {
            canInvestigate = available;
            openCase = open;
            Hud.InvestigateButton.onClick.AddListener(Investigate);
            RefreshFerry();
        }

        private void RefreshFerry() =>
            Hud.OfferInvestigation(AtFerry && canInvestigate != null && canInvestigate());

        private void Investigate()
        {
            if (investigation != null || !RpgInputAdapter.IsWorldMapContextActive || !AtFerry) return;
            investigation = openCase?.Invoke();
            if (investigation == null)
            {
                RefreshFerry();
                return;
            }
            Hud.PresentCase(investigation);
        }

        private void Leave()
        {
            if (RpgInputAdapter.IsWorldMapContextActive) leave();
        }

        internal void Step(RpgMapInputFrame frame, float seconds)
        {
            if (investigation != null)
            {
                if (!investigation.IsDisposed)
                {
                    Hud.LayoutCase(investigation);
                    return;
                }
                investigation = null;
                Hud.ResumeJourney();
                RefreshFerry();
                RpgInputAdapter.SetWorldMapContext();
                return;
            }

            // Escape / pad B is consumed once by the enclosing story pause.
            if (!RpgInputAdapter.IsWorldMapContextActive || frame.CloseModalPressed ||
                Time.frameCount == openedFrame) return;
            if (frame.InteractPressed)
            {
                if (Hud.InvestigateButton.isActiveAndEnabled) Investigate();
                else Leave();
                return;
            }
            bool wasAtFerry = AtFerry;
            bool moved = walker.StepMovement(frame.Move, frame.Sprint ? seconds * 1.5f : seconds);
            if (moved) chunks.UpdateStreamingFocus(Position);
            guide.Sync(Position, walker.Facing, moved ? RpgActorVisualState.Moving : RpgActorVisualState.Idle, seconds);
            Hud.Follow(seconds);
            if (AtFerry != wasAtFerry) RefreshFerry();
        }

        public void Dispose()
        {
            Hud?.Dispose();
            guide?.Dispose();
            decor?.Dispose();
            chunks?.Dispose();
            RpgUiTheme.SafeDestroyCanvas(world);
        }
    }
}
