using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>A walkable campaign place: by default the first stretch of
    /// the western road (Only the current walkable tile crosses the campaign
    /// boundary, via the story ledger), or another <see cref="RpgCampaignPlace"/>
    /// such as the Jingwan quay. Story stops (the ferry, the touring troupe's
    /// stage door, the Jingwan desks) each open their own panel; the route
    /// owns only where the walker stands.</summary>
    public sealed class RpgCampaignRoute : IDisposable
    {
        public const string FerryStop = "white-reed.ferry";
        public const string TroupeStop = "white-reed.troupe";
        // RC-05: the hill path up toward Zhongling (a 2x2 alcove in the
        // plain's north row, west of the troupe's stage door) and the salt
        // landing on the planks south of the ferry, where a boat waits.
        public const string HillPathStop = "white-reed.hill-path";
        public const string SaltLandingStop = "white-reed.salt-landing";
        internal static readonly Vector2Int HillPath = new Vector2Int(11, 24);
        internal static readonly Vector2Int SaltLanding = new Vector2Int(8, 14);
        // The touring stage on White Reed Plain, east of the ferry. Its
        // stage door is a 2x2 alcove cut into the north row of the plain.
        internal static readonly Vector2Int StageDoor = new Vector2Int(21, 24);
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
        private readonly RpgCampaignPlace place;
        private readonly RpgMapTriggerAnchor[] routeAnchors;
        private readonly List<RpgMapActorVisualBinder> figures = new List<RpgMapActorVisualBinder>();
        private readonly List<(RpgMapActorVisualBinder Actor, Func<bool> Shown)> comings =
            new List<(RpgMapActorVisualBinder, Func<bool>)>();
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
        /// <summary>The dusk wash and lamps, or null on a daytime place.</summary>
        internal RpgCampaignEvening Evening { get; private set; }
        /// <summary>Interact away from a stop leaves the road (the ledger can
        /// send the player out again). A road that cannot be walked again
        /// leaves only through its Return button.</summary>
        internal bool LeaveOnInteract
        {
            get => leaveOnInteract;
            set
            {
                leaveOnInteract = value;
                if (Hud != null) Hud.InteractLeaves = value;
            }
        }
        private bool leaveOnInteract = true;

        /// <summary>Once this holds, nothing is left to miss on the road:
        /// Interact away from a stop leaves it again and Return reads plainly.</summary>
        internal Func<bool> NothingLeftToMiss { get; set; }
        /// <summary>How long a first Interact on a road that one press must
        /// not leave keeps Return armed for the second.</summary>
        internal const float ReturnConfirmSeconds = 3f;
        public Vector2 Position => walker.Position;
        public bool AtFerry => AtStop(FerryStop);
        public bool AtWhiteReedTroupe => AtStop(TroupeStop);
        internal int Footing => 1 + Mathf.FloorToInt(Position.x) + place.Width * Mathf.FloorToInt(Position.y);
        /// <summary>The trigger id of the stop the walker stands at, or null.</summary>
        public string StopHere => CurrentTrigger;

        /// <param name="returnCopyPrefix">String key of the Return label (its
        /// ".prompt" variant names the interact key); null uses the place's.</param>
        internal RpgCampaignRoute(Transform parent, int savedTile, Action leave,
            string returnCopyPrefix = null, RpgCampaignPlace place = null)
        {
            this.leave = leave;
            this.place = place ?? RpgCampaignPlace.WhiteReed;
            routeAnchors = this.place.Stops ?? Array.Empty<RpgMapTriggerAnchor>();
            openedFrame = Time.frameCount;
            int width = this.place.Width, height = this.place.Height;
            walker = new RpgLargeMapExplorerController(width, height,
                new Bounds(new Vector3(width / 2f, height / 2f), new Vector3(width, height, 1)),
                this.place.Start, Walkable, null, routeAnchors, 6f);
            if (savedTile > 0 && savedTile <= width * height)
                walker.TryPlaceAtWalkableTile(new Vector2Int((savedTile - 1) % width, (savedTile - 1) / width));

            // Isolate the route from the existing scene camera and lights.
            world = new GameObject(this.place.WorldName);
            world.transform.position = new Vector3(4096, 4096, 0);
            try
            {
                chunks = RpgLargeMapChunkRenderer.BuildStreaming(world.transform, this.place.TilesName,
                    width, height, (x, y) => (int)this.place.Tile(x, y), true, null, Position, 1);
                decor = RpgMapDecorRenderer.Build(chunks.RootObject.transform, this.place.Dressing(),
                    RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
                var art = RpgPixelArtManifest.LoadDefault();
                guide = new RpgMapActorVisualBinder(chunks.RootObject.transform, "Wayfarer",
                    art.FerryGuideIdle, art.FerryGuideWalk1, art.FerryGuideWalk2, art.FerryGuideBrace);
                guide.Sync(Position, walker.Facing, RpgActorVisualState.Idle);
                if (this.place.HasTroupe)
                {
                    liuLing = Cast("Liu Ling", art.SeranLetterCarrier, LiuLingSpot, Vector2Int.left, 6);
                    liuMan = Cast("Liu Man", art.JiangAunt, LiuManSpot, Vector2Int.right, 6);
                    // One above the stage's own order: she stands on its boards.
                    aShao = Cast("A Shao", art.MiningFamilySaltVendor, StageFront, Vector2Int.down, 7);
                }
                foreach (RpgCampaignPlace.Figure figure in this.place.Cast(art))
                {
                    if (figure.Sprite == null) continue;
                    RpgMapActorVisualBinder actor = Cast(figure.Name, figure.Sprite, figure.Spot, figure.Facing, figure.Order);
                    figures.Add(actor);
                    if (figure.Shown != null) comings.Add((actor, figure.Shown));
                }
                SyncFigures();
                if (this.place.Evening.HasValue)
                    Evening = new RpgCampaignEvening(chunks.RootObject.transform, width, height,
                        this.place.Evening.Value, this.place.Lamps);
                Hud = new RpgCampaignMapHud(parent, world.transform, walker, Leave, this.place, returnCopyPrefix);
            }
            catch
            {
                Dispose();
                throw;
            }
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

        private bool Walkable(int x, int y) =>
            RedSaltHarborMapLayout.IsWalkable(place.Tile(x, y));

        /// <summary>Binds a story to one trigger on the road. The button
        /// shows only while the walker stands there and it is available.</summary>
        internal void BindStop(string triggerId, string labelKey, Func<bool> available,
            Func<IRpgCampaignStopView> open)
        {
            if (string.IsNullOrEmpty(triggerId)) throw new ArgumentNullException(nameof(triggerId));
            if (string.IsNullOrEmpty(labelKey)) throw new ArgumentNullException(nameof(labelKey));
            if (!Array.Exists(routeAnchors, anchor =>
                    string.Equals(anchor.Id, triggerId, StringComparison.Ordinal)))
                throw new ArgumentException($"Stop '{triggerId}' has no anchor in '{place.WorldName}'.", nameof(triggerId));
            if (stops.Exists(stop => stop.TriggerId == triggerId))
                throw new InvalidOperationException("Stop already bound: " + triggerId);
            if (available == null) throw new ArgumentNullException(nameof(available));
            if (open == null) throw new ArgumentNullException(nameof(open));
            if (stops.Count == 0)
                Hud.InvestigateButton.onClick.AddListener(Investigate);
            stops.Add(new Stop
            {
                TriggerId = triggerId,
                LabelKey = labelKey,
                Available = available,
                Open = open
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

        /// <summary>
        /// Shows a story card over the frozen road as a stop would (e.g. one
        /// that Return opens); the walk resumes once the card is closed.
        /// A panel that has just closed can hand straight on to the next one
        /// (e.g. a case's decision to its ending) without a frame of walking.
        /// </summary>
        internal bool PresentCase(IRpgCampaignStopView view)
        {
            if ((investigation != null && !investigation.IsDisposed) || view == null || view.IsDisposed)
                return false;
            investigation = view;
            Hud.PresentCase(view);
            return true;
        }

        private void Leave()
        {
            if (RpgInputAdapter.IsWorldMapContextActive) leave();
        }

        /// <summary>A figure a story places on the road, shown while
        /// <paramref name="shown"/> holds (e.g. Tao Ji at the stage).</summary>
        internal void AddFigure(string name, Sprite sprite, Vector2 spot, Vector2Int facing,
            int order, Func<bool> shown)
        {
            if (sprite == null || chunks == null) return;
            RpgMapActorVisualBinder actor = Cast(name, sprite, spot, facing, order);
            figures.Add(actor);
            if (shown != null) comings.Add((actor, shown));
            SyncFigures();
        }

        // Figures that come and go with the story (e.g. Liu Ling at a stage door).
        private void SyncFigures()
        {
            foreach (var (actor, shown) in comings)
            {
                if (actor == null || actor.IsDisposed) continue;
                bool show = shown();
                if (actor.ActorObject.activeSelf != show) actor.ActorObject.SetActive(show);
            }
        }

        internal void Step(RpgMapInputFrame frame, float seconds)
        {
            SyncFigures();
            if (!leaveOnInteract && NothingLeftToMiss != null && NothingLeftToMiss())
            {
                NothingLeftToMiss = null;
                LeaveOnInteract = true;
                Hud.ReturnArmed = false;
                Hud.UseReturnCopy(null);
            }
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
                else if (Hud.ReturnArmed) Leave();
                else Hud.ReturnArmed = true;
                return;
            }
            // A second press is a confirmation, not a later accident: the
            // armed Return lapses after a few seconds or a few steps.
            if (Hud.ReturnArmed && Time.unscaledTime - Hud.ReturnArmedAt > ReturnConfirmSeconds)
                Hud.ReturnArmed = false;
            string wasAt = CurrentTrigger;
            bool moved = walker.StepMovement(frame.Move, frame.Sprint ? seconds * 1.5f : seconds);
            if (moved) chunks.UpdateStreamingFocus(Position);
            guide.Sync(Position, walker.Facing, moved ? RpgActorVisualState.Moving : RpgActorVisualState.Idle, seconds);
            Hud.Follow(seconds);
            if (CurrentTrigger != wasAt) RefreshStop();
        }

        public void Dispose()
        {
            if (Hud != null && Hud.InvestigateButton != null)
                Hud.InvestigateButton.onClick.RemoveListener(Investigate);
            Hud?.Dispose();
            guide?.Dispose();
            liuLing?.Dispose();
            liuMan?.Dispose();
            aShao?.Dispose();
            foreach (RpgMapActorVisualBinder figure in figures)
                figure?.Dispose();
            figures.Clear();
            comings.Clear();
            decor?.Dispose();
            Evening?.Dispose();
            Evening = null;
            chunks?.Dispose();
            RpgUiTheme.SafeDestroyCanvas(world);
        }
    }
}
