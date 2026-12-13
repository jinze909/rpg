using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Playable M06 ("她没有在原地等你") Red Salt Mine Camp exploration host
    /// connecting the 96x64 4x-scale M06MineCampMapLayout with physical trigger
    /// discovery for the four M06MineCampReconView leads and the underground
    /// M06PumpRoomReunionView decision, strictly gated on verified M05 landing,
    /// M05 arrival voyage identity, and clean M06RescuePlanFacts state.
    /// </summary>
    public sealed class M06MineCampExplorationHost : IDisposable
    {
        public const float MoveSpeedTilesPerSecond = 6.5f;
        // Matches M00MemorialSquare and RedSaltHarborExplorationHost: at 320x800
        // the 960x540 Expand canvas is 960x2400 logical units, so 30pt reads at
        // ~10 physical pixels instead of a third-size 14-15pt label (DISPLAY-003).
        public const float NarrowPortraitAspect = 0.60f;
        public const int LandscapeDistrictTextSize = 15;
        public const int LandscapePromptTextSize = 14;
        public const int NarrowPortraitHudTextSize = 30;

        public static bool IsNarrowPortrait(float aspect) =>
            aspect > 0f && !float.IsInfinity(aspect) && aspect <= NarrowPortraitAspect;

        private const int MaxMovementSubsteps = 4096;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly Action onProceedToExtraction;
        private readonly M06MineCampMapLayout layout;
        private readonly RpgLargeMapChunkRenderer chunkRenderer;
        private readonly RpgMapDecorRenderer decorRenderer;
        private readonly RpgLargeMapMinimapAndBeaconHud minimapHud;
        private readonly RpgMapActorVisualBinder heroVisual;
        private readonly RpgMapActorVisualBinder shenLiVisual;
        private readonly GameObject hudCanvasObject;
        private readonly Text districtBanner;
        private readonly Text promptBanner;
        private readonly GameObject districtPlate;
        private readonly RectTransform districtPlateRect;
        private readonly GameObject promptPlate;
        private readonly RectTransform promptPlateRect;
        private readonly ViewportAspectWatcher aspectWatcher;
        private bool? narrowPortraitHud;
        private M06MineCampReconView activeReconView;
        private M06PumpRoomReunionView activeReunionView;
        private Vector2 playerPosition;
        private Vector2 facing = Vector2.up;
        private bool disposed;
        private bool frozen;

        public M06MineCampMapLayout Layout => layout;
        public RpgLargeMapChunkRenderer ChunkRenderer => chunkRenderer;
        /// <summary>The camp's tents, shelters, crates and fires (Old Guard dusk atlas).</summary>
        public RpgMapDecorRenderer DecorRenderer => decorRenderer;
        public RpgLargeMapMinimapAndBeaconHud MinimapHud => minimapHud;
        public RpgMapActorVisualBinder HeroVisual => heroVisual;
        public RpgMapActorVisualBinder ShenLiVisual => shenLiVisual;
        public Vector2 PlayerPosition => playerPosition;
        public Vector2 Facing => facing;
        public RpgMapZone? CurrentDistrict => layout.FindDistrictAtTile(CurrentTile);
        public Vector2Int CurrentTile => new Vector2Int(
            Mathf.FloorToInt(playerPosition.x),
            Mathf.FloorToInt(playerPosition.y));
        public M06MineCampReconView ActiveReconView
        {
            get { PruneDisposedDialogs(); return activeReconView; }
        }
        public M06PumpRoomReunionView ActiveReunionView
        {
            get { PruneDisposedDialogs(); return activeReunionView; }
        }
        public bool IsDialogueOpen
        {
            get { PruneDisposedDialogs(); return activeReconView != null || activeReunionView != null; }
        }

        private void PruneDisposedDialogs()
        {
            if (activeReconView != null && activeReconView.IsDisposed)
                activeReconView = null;
            if (activeReunionView != null && activeReunionView.IsDisposed)
                activeReunionView = null;
        }
        public bool IsDisposed => disposed;
        /// <summary>
        /// True while a later story panel (M07 extraction night) plays over
        /// the camp: the world stays rendered behind it, but movement and
        /// interaction are rejected and the camp HUD stays hidden.
        /// </summary>
        public bool IsFrozen => frozen;
        public Text DistrictBanner => districtBanner;
        public Text PromptBanner => promptBanner;

        public bool RescuePlanSettled =>
            M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? saved) &&
            saved.HasValue;

        public int ObservedReconCount =>
            HasVerifiedLanding() && M06MineCampReconFacts.TryRead(getInt, out int mask)
                ? M06MineCampReconFacts.CountObserved(mask)
                : 0;

        public M06MineCampExplorationHost(
            Transform parent,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action onProceedToExtraction = null)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.onProceedToExtraction = onProceedToExtraction;

            layout = M06MineCampMapLayout.Build();
            playerPosition = new Vector2(layout.PlayerSpawn.x + 0.5f, layout.PlayerSpawn.y + 0.5f);

            // The previous host only constructed a HUD. Mount the authored
            // 96x64 map and its actual 16-PPU party/NPC sprites as visible
            // world objects without giving Unity a second ORK fact store.
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            chunkRenderer = RpgLargeMapChunkRenderer.BuildForMineCamp(parent, layout);
            decorRenderer = RpgMapDecorRenderer.Build(chunkRenderer.RootObject.transform,
                layout.Decor, RpgStageAtlas.OldGuardTexturePath, RpgStageAtlas.OldGuardDataPath);
            minimapHud = RpgLargeMapMinimapAndBeaconHud.BuildForMineCamp(parent, layout);
            Transform actors = chunkRenderer.RootObject.transform;
            heroVisual = new RpgMapActorVisualBinder(
                actors, "M06 mine camp player",
                art != null ? art.FerryGuideIdle : null,
                art != null ? art.FerryGuideWalk1 : null,
                art != null ? art.FerryGuideWalk2 : null,
                art != null ? art.FerryGuideBrace : null);
            heroVisual.Sync(playerPosition, Vector2Int.up, RpgActorVisualState.Idle);
            shenLiVisual = new RpgMapActorVisualBinder(
                actors, "M06 Shen Li by main pump",
                art != null ? art.ShenLiBridgeIdle : null);
            shenLiVisual.Sync(new Vector2(54.5f, 36.5f),
                Vector2Int.down, RpgActorVisualState.Idle);
            // Never reveal an NPC in this voyage before a real M05 landing.
            shenLiVisual.ActorObject.SetActive(HasVerifiedLanding());

            hudCanvasObject = new GameObject("M06 mine camp HUD canvas",
                typeof(RectTransform), typeof(Canvas));
            hudCanvasObject.transform.SetParent(parent, false);
            var canvas = hudCanvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = hudCanvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
            RpgUiTheme.FitReferenceArea(scaler);

            // The same HUD as Red Salt Harbor: a district badge in the top
            // left corner and an interact prompt above the bottom edge, both
            // dark plates with a brass border, the prompt only when there is
            // something to do (plain text over the cave floor was hard to read).
            var hudRoot = (RectTransform)hudCanvasObject.transform;
            districtBanner = RpgUiTheme.CreateHudPlate(hudRoot, "M06 district badge",
                new Vector2(0f, 1f), new Vector2(200f, -30f), new Vector2(380f, 34f),
                LandscapeDistrictTextSize, RpgUiTheme.CardInkColor, out districtPlate);
            districtPlateRect = (RectTransform)districtPlate.transform;
            promptBanner = RpgUiTheme.CreateHudPlate(hudRoot, "M06 interact prompt",
                new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(440f, 32f),
                LandscapePromptTextSize, RpgUiTheme.CardAccentColor, out promptPlate);
            promptPlateRect = (RectTransform)promptPlate.transform;

            aspectWatcher = hudCanvasObject.AddComponent<ViewportAspectWatcher>();
            aspectWatcher.AspectChanged = LayoutForViewportAspect;
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));

            RefreshHud();
            RpgUiLocalization.Changed += RefreshHud;
        }

        /// <summary>
        /// Freezes the camp as a backdrop for a story panel, or releases it.
        /// While frozen, the district badge, interact prompt and minimap are
        /// hidden so no camp title competes with the panel, and a
        /// localization refresh does not bring them back.
        /// </summary>
        public void SetFrozen(bool value)
        {
            if (disposed || frozen == value)
                return;
            frozen = value;
            if (hudCanvasObject != null)
                hudCanvasObject.SetActive(!value);
            if (value)
            {
                if (minimapHud != null && !minimapHud.IsDisposed && minimapHud.Panel != null)
                    minimapHud.Panel.gameObject.SetActive(false);
                SyncHero(moving: false, deltaSeconds: 0f);
                return;
            }
            RefreshHud();
        }

        public bool TryPlaceAtWalkableTile(Vector2Int tile)
        {
            if (disposed || frozen || parent == null || !IsWalkableTile(tile.x, tile.y))
                return false;

            playerPosition = new Vector2(tile.x + 0.5f, tile.y + 0.5f);
            SyncHero(moving: false, deltaSeconds: 0f);
            if (minimapHud != null && !minimapHud.IsDisposed)
                minimapHud.UpdatePlayerPosition(playerPosition);
            RefreshHud();
            return true;
        }

        public bool StepMovement(Vector2 input, float deltaSeconds)
        {
            if (disposed || frozen || parent == null)
                return false;
            float inputMagnitudeSquared = input.sqrMagnitude;
            if (IsDialogueOpen || !IsFinite(input) ||
                !IsFinite(inputMagnitudeSquared) || !IsFinite(deltaSeconds) ||
                deltaSeconds <= 0f || inputMagnitudeSquared < 0.0001f ||
                !IsFinite(playerPosition))
            {
                SyncHero(moving: false, deltaSeconds: 0f);
                return false;
            }

            // Preserve the stick's strength for careful movement near a
            // trigger. Cap diagonal/full-strength input without normalizing
            // every non-zero gamepad sample to a full-speed walk.
            Vector2 moveInput = Vector2.ClampMagnitude(input, 1f);
            Vector2 delta = moveInput * (MoveSpeedTilesPerSecond * deltaSeconds);
            float distance = delta.magnitude;
            float requiredSteps = Mathf.Ceil(distance / 0.35f);
            // A paused or corrupted frame must not turn into an unbounded
            // collision loop. Reject it without changing position or facing.
            if (!IsFinite(delta) || !IsFinite(distance) ||
                !IsFinite(requiredSteps) || requiredSteps > MaxMovementSubsteps)
            {
                SyncHero(moving: false, deltaSeconds: 0f);
                return false;
            }

            facing = moveInput.normalized;
            // The final destination alone may be walkable even when a wall
            // separates it from the player. Check short intermediate steps so
            // a slow frame cannot skip the mine-camp walls or sealed rooms.
            // Preserve independent axis movement for wall sliding.
            int steps = Mathf.Max(1, Mathf.CeilToInt(requiredSteps));
            Vector2 step = delta / steps;
            Vector2 next = playerPosition;
            bool moved = false;

            for (int i = 0; i < steps; i++)
            {
                float candidateX = next.x + step.x;
                if (!Mathf.Approximately(candidateX, next.x) &&
                    IsWalkableWorld(candidateX, next.y))
                {
                    next.x = candidateX;
                    moved = true;
                }

                float candidateY = next.y + step.y;
                if (!Mathf.Approximately(candidateY, next.y) &&
                    IsWalkableWorld(next.x, candidateY))
                {
                    next.y = candidateY;
                    moved = true;
                }
            }

            if (moved)
            {
                playerPosition = next;
                if (minimapHud != null && !minimapHud.IsDisposed)
                    minimapHud.UpdatePlayerPosition(playerPosition);
                RefreshHud();
            }
            SyncHero(moving: moved, deltaSeconds: deltaSeconds);
            return moved;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector2 value)
        {
            return IsFinite(value.x) && IsFinite(value.y);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private void SyncHero(bool moving, float deltaSeconds)
        {
            if (heroVisual == null || heroVisual.IsDisposed)
                return;
            Vector2Int cardinal = Mathf.Abs(facing.x) >= Mathf.Abs(facing.y)
                ? (facing.x >= 0f ? Vector2Int.right : Vector2Int.left)
                : (facing.y >= 0f ? Vector2Int.up : Vector2Int.down);
            heroVisual.Sync(playerPosition, cardinal,
                moving ? RpgActorVisualState.Moving : RpgActorVisualState.Idle,
                deltaSeconds);
        }

        // The map is larger than one screen; let the owning scene drive its
        // only camera (Cinemachine/Pixel Perfect remains the final authority).
        public Vector3 StepCamera(Vector3 currentCameraPosition, float deltaSeconds)
        {
            if (disposed || parent == null || !IsFinite(currentCameraPosition) ||
                !IsFinite(playerPosition) || !IsFinite(deltaSeconds) ||
                deltaSeconds < 0f)
                return currentCameraPosition;

            float halfW = RpgWorldMapScale.LogicalScreenTilesX * 0.5f;
            float halfH = RpgWorldMapScale.LogicalScreenTilesY * 0.5f;
            float minX = layout.CameraBounds.min.x + halfW;
            float maxX = layout.CameraBounds.max.x - halfW;
            float minY = layout.CameraBounds.min.y + halfH;
            float maxY = layout.CameraBounds.max.y - halfH;
            float targetX = minX <= maxX
                ? Mathf.Clamp(playerPosition.x, minX, maxX) : layout.CameraBounds.center.x;
            float targetY = minY <= maxY
                ? Mathf.Clamp(playerPosition.y, minY, maxY) : layout.CameraBounds.center.y;
            float t = deltaSeconds > 0f ? 1f - Mathf.Exp(-8f * deltaSeconds) : 0f;
            return new Vector3(
                Mathf.Clamp(Mathf.Lerp(currentCameraPosition.x, targetX, t), minX, maxX),
                Mathf.Clamp(Mathf.Lerp(currentCameraPosition.y, targetY, t), minY, maxY),
                currentCameraPosition.z);
        }

        public string FindNearbyInteractableTriggerId()
        {
            if (disposed || frozen || parent == null || IsDialogueOpen)
                return null;

            string bestId = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < layout.Triggers.Count; i++)
            {
                RpgMapTriggerAnchor anchor = layout.Triggers[i];
                Vector2 center = new Vector2(anchor.Tile.x + 0.5f, anchor.Tile.y + 0.5f);
                float distSq = (playerPosition - center).sqrMagnitude;
                float radiusSq = anchor.RadiusTiles * anchor.RadiusTiles;
                // Avoid traversing the saved voyage and chapter facts for distant clues.
                if (distSq > radiusSq || distSq >= bestDistSq || !CanOfferTrigger(anchor.Id))
                    continue;

                bestDistSq = distSq;
                bestId = anchor.Id;
            }
            return bestId;
        }

        public bool TryInteractAtCurrentPosition()
        {
            if (disposed || frozen || parent == null || IsDialogueOpen)
                return false;

            string triggerId = FindNearbyInteractableTriggerId();
            if (string.IsNullOrEmpty(triggerId))
                return false;

            if (TryMapReconTrigger(triggerId, out M06MineCampLead lead))
                return TryOpenReconLead(lead);

            if (triggerId == "m06.pump-reunion")
            {
                if (CanProceedToExtraction())
                {
                    onProceedToExtraction();
                    return true;
                }
                return TryOpenPumpRoomReunion();
            }

            return false;
        }

        public void RefreshHud()
        {
            // A frozen camp keeps its HUD hidden; SetFrozen(false) refreshes it.
            if (disposed || frozen || parent == null || hudCanvasObject == null ||
                districtBanner == null || promptBanner == null)
                return;

            PruneDisposedDialogs();

            // The established M05 landing is a live scene prerequisite;
            // do not leak Shen Li into an unverified visit.
            bool landed = HasVerifiedLanding();
            if (shenLiVisual != null && !shenLiVisual.IsDisposed && shenLiVisual.ActorObject != null)
                shenLiVisual.ActorObject.SetActive(landed);

            // Do not advertise active objectives from a prior, unverified
            // voyage. Recon completion reads only the Makinom facts, never
            // a shadow UI-progress store.
            if (minimapHud != null && !minimapHud.IsDisposed && minimapHud.Panel != null)
            {
                minimapHud.Panel.gameObject.SetActive(landed);
                minimapHud.UpdatePlayerPosition(playerPosition);
                M06MineCampReconFacts.TryRead(getInt, out int mask);
                for (int i = 0; i < 4; i++)
                {
                    M06MineCampLead lead = (M06MineCampLead)i;
                    string id;
                    switch (lead)
                    {
                        case M06MineCampLead.EscortSchedule:
                            id = "m06.recon.escort-schedule"; break;
                        case M06MineCampLead.GuardPatrol:
                            id = "m06.recon.guard-patrol"; break;
                        case M06MineCampLead.SupplyLedger:
                            id = "m06.recon.supply-ledger"; break;
                        default:
                            id = "m06.recon.mine-tunnel-pump"; break;
                    }
                    minimapHud.SetBeaconCompleted(id,
                        landed && M06MineCampReconFacts.Contains(mask, lead));
                }
                // Highlight the pump only when its interaction can actually open.
                // Reuse the same saved-fact gate as the nearby prompt.
                minimapHud.SetBeaconCompleted("m06.pump-reunion",
                    landed && !CanOfferTrigger("m06.pump-reunion"));
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            districtBanner.font = promptBanner.font = font;

            RpgMapZone? zone = CurrentDistrict;
            string zoneTitle = zone.HasValue
                ? (zh ? zone.Value.DisplayNameZh : zone.Value.DisplayNameEn)
                : RpgUiLocalization.Get("m06.hud.corridor");

            // M9: HUD copy is read from the saved EchoWell StringTables
            // (m06.hud.*); district names stay with the map zone data.
            string planStatus = RescuePlanSettled
                ? RpgUiLocalization.Get("m06.hud.plan_settled")
                : string.Format(RpgUiLocalization.Get("m06.hud.recon"),
                    ObservedReconCount, 4);

            districtBanner.text = $"{zoneTitle} · {planStatus}";

            string nearby = FindNearbyInteractableTriggerId();
            promptBanner.text = string.IsNullOrEmpty(nearby)
                ? string.Empty
                : FormatTriggerPrompt(nearby, CanProceedToExtraction());
            if (promptPlate != null && promptPlate.activeSelf != (promptBanner.text.Length > 0))
                promptPlate.SetActive(promptBanner.text.Length > 0);
        }

        private bool HasVerifiedLanding()
        {
            return M05LandingFacts.TryRead(getInt, out M05LandingReport? saved) &&
                saved.HasValue;
        }

        private bool CanProceedToExtraction()
        {
            return onProceedToExtraction != null &&
                HasVerifiedLanding() &&
                getInt(M05LandingFacts.ArrivalSequenceKey) >= 0 &&
                RescuePlanSettled &&
                !M07ExtractionFacts.HasAnyPersistedFacts(getInt) &&
                !M07ExtractionFacts.HasOrphanedM08SuccessorFacts(getInt);
        }

        private bool HasAnyPersistedRescuePlanFacts()
        {
            return getInt(M06RescuePlanFacts.ConfirmedKey) != 0 ||
                getInt(M06RescuePlanFacts.PendingSignatureKey) != 0 ||
                getInt(M06RescuePlanFacts.PlanKey) != 0 ||
                getInt(M06RescuePlanFacts.UsableCapacityKey) != 0 ||
                getInt(M06RescuePlanFacts.LetterDeliveryKey) != 0 ||
                getInt(M06RescuePlanFacts.RetaliationHeardKey) != 0 ||
                getInt(M06RescuePlanFacts.ShenResponseKey) != 0;
        }

        private bool CanOfferTrigger(string triggerId)
        {
            if (!HasVerifiedLanding() || getInt(M05LandingFacts.ArrivalSequenceKey) < 0)
                return false;

            if (TryMapReconTrigger(triggerId, out M06MineCampLead lead))
            {
                return M06MineCampReconFacts.TryRead(getInt, out int mask) &&
                    !M06MineCampReconFacts.Contains(mask, lead);
            }

            if (triggerId == "m06.pump-reunion")
            {
                if (CanProceedToExtraction())
                    return true;
                // Keep the HUD prompt and the actual entry gate in agreement without
                // allocating a reunion session for each nearby HUD refresh.
                return !RescuePlanSettled &&
                    !HasAnyPersistedRescuePlanFacts() &&
                    M06PumpRoomReunionSession.CanOpenFromSavedFacts(getInt);
            }

            return false;
        }

        private bool TryOpenReconLead(M06MineCampLead lead)
        {
            if (parent == null)
                return false;
            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0)
                return false;

            if (!M06MineCampReconSession.TryLoad(getInt, out M06MineCampReconSession session) ||
                session.IsLeadObserved(lead))
                return false;

            M06MineCampReconView openedView = null;
            openedView = new M06MineCampReconView(parent, lead, inspected =>
            {
                if (!CanSubmitDialog(() => activeReconView == openedView &&
                        openedView != null && !openedView.IsDisposed, arrivalSequence))
                    throw new InvalidOperationException(
                        "The M06 mine-camp recon belongs to a previous or invalid voyage.");

                if (!session.TryInspectLead(inspected, getInt, setInt))
                    throw new InvalidOperationException(
                        "Unable to persist the inspected M06 mine-camp reconnaissance lead.");

                if (activeReconView == openedView)
                {
                    openedView.Dispose();
                    activeReconView = null;
                }
                RefreshHud();
            });
            activeReconView = openedView;
            RefreshHud();
            return true;
        }

        private bool TryOpenPumpRoomReunion()
        {
            if (parent == null)
                return false;
            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 ||
                RescuePlanSettled ||
                HasAnyPersistedRescuePlanFacts() ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt) ||
                !M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    getInt, setInt, out M06PumpRoomReunionSession session))
                return false;

            M06PumpRoomReunionView openedView = null;
            openedView = new M06PumpRoomReunionView(parent, session, plan =>
            {
                if (!CanSubmitDialog(() => activeReunionView == openedView &&
                        openedView != null && !openedView.IsDisposed, arrivalSequence))
                    throw new InvalidOperationException(
                        "The M06 pump-room reunion belongs to a previous or invalid voyage.");

                if (!session.TryConfirmRescuePlan(plan, getInt, setInt))
                    throw new InvalidOperationException(
                        "Unable to persist the M06 rescue plan decision.");

                if (activeReunionView == openedView)
                {
                    openedView.Dispose();
                    activeReunionView = null;
                }
                RefreshHud();
            });
            activeReunionView = openedView;
            RefreshHud();
            return true;
        }

        // Fact readers may synchronously retire the scene or its dialogue.
        // Recheck the captured view after each external read before settlement.
        private bool CanSubmitDialog(Func<bool> isSameLiveView, int arrivalSequence)
        {
            bool IsLive() => !disposed && parent != null && isSameLiveView();
            return IsLive() &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == arrivalSequence &&
                IsLive() && HasVerifiedLanding() && IsLive() &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == arrivalSequence &&
                IsLive();
        }

        private static bool TryMapReconTrigger(string triggerId, out M06MineCampLead lead)
        {
            switch (triggerId)
            {
                case "m06.recon.escort-schedule":
                    lead = M06MineCampLead.EscortSchedule;
                    return true;
                case "m06.recon.guard-patrol":
                    lead = M06MineCampLead.GuardPatrol;
                    return true;
                case "m06.recon.supply-ledger":
                    lead = M06MineCampLead.SupplyLedger;
                    return true;
                case "m06.recon.mine-tunnel-pump":
                    lead = M06MineCampLead.MineTunnelAndPump;
                    return true;
                default:
                    lead = default;
                    return false;
            }
        }

        private static string FormatTriggerPrompt(string triggerId, bool proceedToExtraction)
        {
            string label = null;
            string textKey = null;
            switch (triggerId)
            {
                case "m06.pump-reunion":
                    if (proceedToExtraction)
                    {
                        label = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                            ? "动身执行夜撤"
                            : "Begin Night Extraction";
                        break;
                    }
                    textKey = "m06.hud.prompt.pump_reunion"; break;
                case "m06.recon.escort-schedule":
                    textKey = "m06.hud.prompt.escort_schedule"; break;
                case "m06.recon.guard-patrol":
                    textKey = "m06.hud.prompt.guard_patrol"; break;
                case "m06.recon.supply-ledger":
                    textKey = "m06.hud.prompt.supply_ledger"; break;
                case "m06.recon.mine-tunnel-pump":
                    textKey = "m06.hud.prompt.mine_tunnel_pump"; break;
                default:
                    return RpgUiLocalization.Get("explore.prompt.inspect");
            }

            // The Mine Camp scene consumes Gameplay/Ring. Print its actual
            // bindings instead of telling the player to press an unnamed key.
            string keyboard = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            string pad = RpgInputAdapter.GameplayGamepadInteractionLabel();
            string keys = string.IsNullOrEmpty(keyboard) ? pad
                : string.IsNullOrEmpty(pad) ? keyboard : keyboard + " / " + pad;
            if (label == null)
                label = RpgUiLocalization.Get(textKey);
            return string.IsNullOrEmpty(keys) ? label : "[" + keys + "] " + label;
        }

        private bool IsWalkableWorld(float wx, float wy)
        {
            return IsWalkableTile(Mathf.FloorToInt(wx), Mathf.FloorToInt(wy));
        }

        private bool IsWalkableTile(int tx, int ty)
        {
            if (tx < 0 || tx >= layout.Width || ty < 0 || ty >= layout.Height)
                return false;
            return M06MineCampMapLayout.IsWalkable(layout.Tiles[tx, ty]);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || hudCanvasObject == null)
                return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            bool portrait = IsNarrowPortrait(aspect);
            if (narrowPortraitHud == portrait)
                return;
            narrowPortraitHud = portrait;

            if (districtPlateRect != null && districtBanner != null)
            {
                Vector2 badgeSize = portrait ? new Vector2(880f, 76f) : new Vector2(380f, 34f);
                districtPlateRect.anchoredPosition = portrait
                    ? new Vector2(458f, -54f)
                    : new Vector2(200f, -30f);
                districtPlateRect.sizeDelta = badgeSize;
                districtBanner.rectTransform.sizeDelta = badgeSize -
                    new Vector2(portrait ? 32f : 16f, portrait ? 16f : 6f);
                districtBanner.fontSize = portrait
                    ? NarrowPortraitHudTextSize
                    : LandscapeDistrictTextSize;
                districtBanner.resizeTextForBestFit = true;
                districtBanner.resizeTextMaxSize = portrait
                    ? NarrowPortraitHudTextSize
                    : LandscapeDistrictTextSize;
                districtBanner.resizeTextMinSize = portrait
                    ? NarrowPortraitHudTextSize - 6
                    : Mathf.Max(10, LandscapeDistrictTextSize - 4);
            }

            if (promptPlateRect != null && promptBanner != null)
            {
                Vector2 promptSize = portrait ? new Vector2(880f, 104f) : new Vector2(440f, 32f);
                promptPlateRect.anchoredPosition = portrait
                    ? new Vector2(0f, 84f)
                    : new Vector2(0f, 40f);
                promptPlateRect.sizeDelta = promptSize;
                promptBanner.rectTransform.sizeDelta = promptSize -
                    new Vector2(portrait ? 32f : 16f, portrait ? 16f : 6f);
                promptBanner.fontSize = portrait
                    ? NarrowPortraitHudTextSize
                    : LandscapePromptTextSize;
                promptBanner.resizeTextForBestFit = true;
                promptBanner.resizeTextMaxSize = portrait
                    ? NarrowPortraitHudTextSize
                    : LandscapePromptTextSize;
                promptBanner.resizeTextMinSize = portrait
                    ? NarrowPortraitHudTextSize - 6
                    : Mathf.Max(10, LandscapePromptTextSize - 4);
            }
        }

        private sealed class ViewportAspectWatcher : UIBehaviour
        {
            public Action<float> AspectChanged;

            protected override void OnRectTransformDimensionsChange()
            {
                if (AspectChanged == null)
                    return;
                var rectTransform = transform as RectTransform;
                if (rectTransform == null)
                    return;
                Rect rect = rectTransform.rect;
                if (rect.width > 0f && rect.height > 0f)
                    AspectChanged(rect.width / rect.height);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (aspectWatcher != null)
                aspectWatcher.AspectChanged = null;
            RpgUiLocalization.Changed -= RefreshHud;
            activeReconView?.Dispose();
            activeReconView = null;
            activeReunionView?.Dispose();
            activeReunionView = null;
            heroVisual?.Dispose();
            shenLiVisual?.Dispose();
            minimapHud?.Dispose();
            decorRenderer?.Dispose();
            chunkRenderer?.Dispose();
            RpgUiTheme.SafeDestroyCanvas(hudCanvasObject);
        }
    }
}
