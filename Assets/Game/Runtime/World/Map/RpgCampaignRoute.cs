using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>The first stretch of the western road. Only the current
    /// walkable tile crosses the campaign boundary, via the story ledger.
    /// Story stops (the ferry, the touring troupe's stage door) each open
    /// their own panel; the road owns only where the walker stands.</summary>
    public sealed class RpgCampaignRoute : IDisposable
    {
        public const string FerryStop = "white-reed.ferry";
        public const string TroupeStop = "white-reed.troupe";
        private const int Width = 64, Height = 38;
        private static readonly Vector2Int Ferry = new Vector2Int(8, 18);
        // The touring stage on White Reed Plain, east of the ferry. Its
        // stage door is a 2x2 alcove cut into the north row of the plain.
        private static readonly Vector2Int StageDoor = new Vector2Int(21, 24);
        private static readonly Vector2 StageFront = new Vector2(22f, 25.8f);
        private static readonly Vector2 LiuLingSpot = new Vector2(22.7f, 24.6f);
        private static readonly Vector2 LiuManSpot = new Vector2(20.3f, 22.5f);
        private readonly RpgLargeMapExplorerController walker;
        private readonly RpgLargeMapChunkRenderer chunks;
        private readonly RpgMapDecorRenderer decor;
        private readonly RpgMapActorVisualBinder guide;
        // PLACEHOLDER cast (ART_REVIEW_REQUIRED): existing NPC sprites stand
        // in for Liu Ling, Liu Man and A Shao until they have their own.
        private RpgMapActorVisualBinder liuLing, liuMan, aShao;
        private readonly Action leave;
        private readonly int openedFrame;
        private readonly List<Stop> stops = new List<Stop>();
        private IRpgCampaignStopView investigation;
        private readonly GameObject world;

        private sealed class Stop
        {
            public string TriggerId;
            public string LabelKey;
            public Func<bool> Available;
            public Func<IRpgCampaignStopView> Open;
        }

        public RpgCampaignMapHud Hud { get; }
        /// <summary>Interact away from a stop leaves the road (the ledger can
        /// send the player out again). A road that cannot be walked again
        /// leaves only through its Return button.</summary>
        internal bool LeaveOnInteract { get; set; } = true;
        public Vector2 Position => walker.Position;
        public bool AtFerry => AtStop(FerryStop);
        public bool AtWhiteReedTroupe => AtStop(TroupeStop);
        internal int Footing => 1 + Mathf.FloorToInt(Position.x) + Width * Mathf.FloorToInt(Position.y);

        internal RpgCampaignRoute(Transform parent, int savedTile, Action leave,
            string returnCopyPrefix = "ui.campaign_map.return")
        {
            this.leave = leave;
            openedFrame = Time.frameCount;
            walker = new RpgLargeMapExplorerController(Width, Height,
                new Bounds(new Vector3(Width / 2f, Height / 2f), new Vector3(Width, Height, 1)),
                new Vector2(54.5f, 18.5f), Walkable, null,
                new[]
                {
                    new RpgMapTriggerAnchor(FerryStop, Ferry, 2f),
                    new RpgMapTriggerAnchor(TroupeStop, StageDoor, 1.5f)
                }, 6f);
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
                liuLing = Cast("Liu Ling", art.SeranLetterCarrier, LiuLingSpot, Vector2Int.left, 6);
                liuMan = Cast("Liu Man", art.JiangAunt, LiuManSpot, Vector2Int.right, 6);
                // One above the stage's own order: she stands on its boards.
                aShao = Cast("A Shao", art.MiningFamilySaltVendor, StageFront, Vector2Int.down, 7);
                Hud = new RpgCampaignMapHud(parent, world.transform, walker, Leave, returnCopyPrefix);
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
                // The stage door: a 2x2 alcove off the plain.
                if ((x == StageDoor.x || x == StageDoor.x + 1) &&
                    (y == StageDoor.y - 1 || y == StageDoor.y))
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

        private RpgMapActorVisualBinder Cast(string name, Sprite sprite, Vector2 spot,
            Vector2Int facing, int order)
        {
            var actor = new RpgMapActorVisualBinder(chunks.RootObject.transform, name, sprite,
                baseSortingOrder: order);
            actor.Sync(spot, facing, RpgActorVisualState.Idle);
            return actor;
        }

        /// <summary>The touring troupe has left (after its one night between
        /// M02 and M03): the stage stays, the cast goes.</summary>
        public bool HasTroupe => liuLing != null || liuMan != null || aShao != null;

        internal void ClearTroupe()
        {
            liuLing?.Dispose();
            liuMan?.Dispose();
            aShao?.Dispose();
            liuLing = liuMan = aShao = null;
        }

        private static bool Stands(RpgMapActorVisualBinder actor, Vector2 spot, float radius) =>
            actor != null && !actor.IsDisposed && actor.ActorObject.activeInHierarchy &&
            ((Vector2)actor.ActorObject.transform.localPosition - spot).sqrMagnitude <= radius * radius;

        private static Vector2 Centre(Vector2Int tile) => new Vector2(tile.x + 0.5f, tile.y + 0.5f);

        // The cast as the road actually shows them around the stage.
        internal bool LiuLingBackstage => Stands(liuLing, Centre(StageDoor), 2f);
        internal bool LiuManByTheStage => Stands(liuMan, Centre(StageDoor), 3f);
        internal bool AShaoOnStage => Stands(aShao, StageFront, 0.5f);

        private bool AtStop(string id) =>
            walker.TryFindNearestTrigger(out RpgMapTriggerAnchor trigger) && trigger.Id == id;

        private string CurrentTrigger =>
            walker.TryFindNearestTrigger(out RpgMapTriggerAnchor trigger) ? trigger.Id : null;

        private static bool Walkable(int x, int y) =>
            RedSaltHarborMapLayout.IsWalkable(Tile(x, y));

        private static RpgMapDecor Prop(string name, int x, int y) => new RpgMapDecor(name, x, y, 0, 0);

        private static RpgMapDecor[] Dressing() => new[]
        {
            new RpgMapDecor("stall_blue_snacks", 5, 18, 2, 2),
            Prop("boat", 3, 17), Prop("boat", 8, 11), Prop("rope_coil", 10, 14),
            Prop("net_rack", 9, 23), Prop("house_c", 14, 23),
            // The touring troupe: a costume rack beside the stage door.
            Prop("stall_red_cloth", 19, 23), new RpgMapDecor("stage", StageDoor.x, StageDoor.y + 1, 2, 0),
            Prop("barrel", 19, 14), Prop("pot_0", 16, 23), Prop("lantern_pole", 24, 23),
            Prop("boat", 32, 11), Prop("net_pile", 41, 23), Prop("sacks", 42, 14),
            Prop("warehouse", 45, 23), Prop("house_c", 52, 23), Prop("crate_stack", 56, 14),
            Prop("lantern_pole", 49, 23), Prop("crate", 55, 23), Prop("barrel", 57, 23),
            Prop("boat", 50, 11), Prop("boat", 60, 19)
        };

        /// <summary>Binds a story to one trigger on the road. The button
        /// shows only while the walker stands there and it is available.</summary>
        internal void BindStop(string triggerId, string labelKey, Func<bool> available,
            Func<IRpgCampaignStopView> open)
        {
            if (string.IsNullOrEmpty(triggerId)) throw new ArgumentNullException(nameof(triggerId));
            if (string.IsNullOrEmpty(labelKey)) throw new ArgumentNullException(nameof(labelKey));
            if (stops.Exists(stop => stop.TriggerId == triggerId))
                throw new InvalidOperationException("Stop already bound: " + triggerId);
            if (stops.Count == 0)
                Hud.InvestigateButton.onClick.AddListener(Investigate);
            stops.Add(new Stop
            {
                TriggerId = triggerId,
                LabelKey = labelKey,
                Available = available ?? throw new ArgumentNullException(nameof(available)),
                Open = open ?? throw new ArgumentNullException(nameof(open))
            });
            RefreshStop();
        }

        private Stop CurrentStop()
        {
            string id = CurrentTrigger;
            return id == null ? null : stops.Find(stop => stop.TriggerId == id);
        }

        private void RefreshStop()
        {
            Stop stop = CurrentStop();
            Hud.OfferStop(stop != null && stop.Available() ? stop.LabelKey : null);
        }

        private void Investigate()
        {
            if (investigation != null || !RpgInputAdapter.IsWorldMapContextActive) return;
            Stop stop = CurrentStop();
            if (stop == null) return;
            investigation = stop.Available() ? stop.Open() : null;
            if (investigation == null || investigation.IsDisposed)
            {
                investigation = null;
                RefreshStop();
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
                RefreshStop();
                RpgInputAdapter.SetWorldMapContext();
                return;
            }

            // Escape / pad B is consumed once by the enclosing story pause.
            if (!RpgInputAdapter.IsWorldMapContextActive || frame.CloseModalPressed ||
                Time.frameCount == openedFrame) return;
            if (frame.InteractPressed)
            {
                if (Hud.InvestigateButton.isActiveAndEnabled) Investigate();
                else if (LeaveOnInteract) Leave();
                return;
            }
            string wasAt = CurrentTrigger;
            bool moved = walker.StepMovement(frame.Move, frame.Sprint ? seconds * 1.5f : seconds);
            if (moved) chunks.UpdateStreamingFocus(Position);
            guide.Sync(Position, walker.Facing, moved ? RpgActorVisualState.Moving : RpgActorVisualState.Idle, seconds);
            Hud.Follow(seconds);
            if (CurrentTrigger != wasAt) RefreshStop();
        }

        public void Dispose()
        {
            Hud?.Dispose();
            guide?.Dispose();
            liuLing?.Dispose();
            liuMan?.Dispose();
            aShao?.Dispose();
            decor?.Dispose();
            chunks?.Dispose();
            RpgUiTheme.SafeDestroyCanvas(world);
        }
    }
}
