using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>Physical departure preparations for the selected M03 voyage.</summary>
    public sealed class M04DockVerification : IDisposable
    {
        internal const int Width = 48;
        internal const int Height = 26;
        private const int Berths = 3;
        private const float SafeBand = 0.12f;
        private static readonly RpgMapTriggerAnchor[] Stations =
        {
            new RpgMapTriggerAnchor("gangway", new Vector2Int(17, 13), 1.65f),
            new RpgMapTriggerAnchor("tender", new Vector2Int(28, 9), 1.65f),
            new RpgMapTriggerAnchor("ledger", new Vector2Int(35, 15), 1.65f)
        };

        private readonly Transform parent;
        private readonly Camera camera;
        private readonly Vector3 savedCameraPosition;
        private readonly float savedOrthographicSize;
        private readonly Rect savedCameraRect;
        private readonly M03VoyageChoice route;
        private readonly Func<string, int> read;
        private readonly Action<M04DepartureManifest> confirm;
        private readonly Action leave;
        private readonly RpgLargeMapChunkRenderer map;
        private readonly RpgLargeMapExplorerController explorer;
        private readonly RpgMapActorVisualBinder hero;
        private readonly SpriteRenderer ship;
        private readonly SpriteRenderer tender;
        private readonly SpriteRenderer ledger;
        private readonly SpriteRenderer[] crew;
        private readonly Canvas hud;
        private readonly Transform cameraFrame;
        private RpgCameraRig cameraRig;
        private readonly Text heading;
        private readonly Text prompt;
        private readonly bool official;
        private bool hullVerified;
        private bool tenderVerified;
        private bool ledgerInspectionPending;
        private bool disposed;
        private float viewportAspect;
        private string shownStation;
        private string lastInspectedStation;
        private M04DepartureReadinessView readiness;
        private RpgStoryPauseView pause;
        private int resumedPauseFrame = -1;

        public Vector2 PlayerPosition => explorer.Position;
        public M04DepartureReadinessView Readiness => readiness;

        internal M04DockVerification(Transform parent, Camera camera,
            M03VoyageChoice route, Func<string, int> read,
            Action<M04DepartureManifest> confirm, Action leave)
        {
            this.parent = parent;
            this.camera = camera != null ? camera :
                throw new InvalidOperationException("Dock verification requires the Bootstrap camera.");
            this.route = route;
            this.read = read;
            this.confirm = confirm;
            this.leave = leave;
            official = route == M03VoyageChoice.HanQiaoOfficial ||
                route == M03VoyageChoice.MixedWithOfficial;
            savedCameraRect = camera.rect;
            savedCameraPosition = camera.transform.position;
            savedOrthographicSize = camera.orthographicSize;

            HarborTileKind[,] tiles = BuildDock();
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            var spawn = new Vector2(12.5f, 16.5f);
            map = RpgLargeMapChunkRenderer.BuildStreaming(parent, "Linchao working wharf",
                Width, Height, (x, y) => (int)tiles[x, y], true, null, spawn,
                streamingRadiusChunks: 1);
            explorer = new RpgLargeMapExplorerController(Width, Height,
                RpgWorldMapScale.BuildCameraBounds(Width, Height), spawn,
                (x, y) => RedSaltHarborMapLayout.IsWalkable(tiles[x, y]),
                null, Stations, 7f);

            bool hasArt = art != null;
            Transform world = map.RootObject.transform;
            hero = new RpgMapActorVisualBinder(world, "Linchao player",
                hasArt ? art.FerryGuideIdle : null,
                hasArt ? art.FerryGuideWalk1 : null,
                hasArt ? art.FerryGuideWalk2 : null, sortByY: false);
            hero.Sync(spawn, explorer.Facing, RpgActorVisualState.Idle, 0f);
            Sprite deck = !hasArt ? null : official ? art.OfficialVoyageDeck :
                route == M03VoyageChoice.LuJunEscort ? art.EscortVoyageDeck : art.WhitewaterFerryDeck;
            ship = AddSprite(world, "Moored voyage hull", deck, new Vector2(16.5f, 9f));
            ship.sortingOrder = 2;
            crew = new[]
            {
                AddSprite(world, "A Yuan", hasArt ? art.HarborRepairer : null, new Vector2(17.5f, 12.5f)),
                AddSprite(world, "Forward deckhand", hasArt ? art.RescueRiggerIdle : null, new Vector2(14.5f, 11.5f)),
                AddSprite(world, "Aft deckhand", hasArt ? art.OuterHarborFisher : null, new Vector2(19f, 11f))
            };
            Sprite[] harborTiles = hasArt ? art.HarborTiles : null;
            tender = AddSprite(world, "Shallow tender",
                harborTiles != null ? harborTiles[(int)HarborTileKind.TenderBoat] : null,
                new Vector2(28.5f, 6.5f));
            tender.transform.localScale = Vector3.one * 2f;
            AddSprite(world, "Harbor clerk", hasArt ? art.SeranLetterCarrier : null, new Vector2(35.5f, 15f));
            ledger = AddSprite(world, "Mooring ledger", hasArt ? art.M02BridgeKeeperOpenLedger : null,
                new Vector2(36.5f, 15.5f));
            // The wharf is at work around the voyage: a salt seller at her
            // stall, a porter by the brazier and a fisher mending at the
            // east cargo yard. Scenery only; they stand off the walk.
            AddSprite(world, "Wharf salt seller", hasArt ? art.MiningFamilySaltVendor : null, new Vector2(28.5f, 20.4f));
            AddSprite(world, "Wharf porter", hasArt ? art.RescueRiggerIdle : null, new Vector2(10.4f, 18.6f));
            AddSprite(world, "Wharf fisher", hasArt ? art.OuterHarborFisher : null, new Vector2(42.4f, 15.6f)).flipX = true;

            var hudObject = new GameObject("M04 wharf HUD", typeof(RectTransform), typeof(Canvas));
            hudObject.transform.SetParent(parent, false);
            hud = hudObject.GetComponent<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.sortingOrder = 128;
            heading = AddHudBand(hud.transform, "Departure checks", 1f);
            prompt = AddHudBand(hud.transform, "Dock interaction", 0f);
            RpgUiLocalization.Changed += RefreshHud;
            RpgInputAdapter.SetGameplayContext();

            // M3: the wharf is framed by the same single camera controller as
            // every other walkable world (Cinemachine + URP pixel camera), not
            // by a hand-written follow. The rig frames the hero, clamps to the
            // quay and snaps to whole world pixels; Dispose hands the camera back.
            var frame = new GameObject("M04 wharf camera bounds");
            frame.transform.SetParent(parent, false);
            frame.transform.SetPositionAndRotation(
                world.TransformPoint(new Vector3(Width * 0.5f, Height * 0.5f, 0f)), world.rotation);
            frame.transform.localScale = world.localScale;
            cameraFrame = frame.transform;
            try
            {
                cameraRig = camera.gameObject.AddComponent<RpgCameraRig>();
                // Use the same pixel-perfect portrait fill as the overworld, not a
                // landscape strip inside the phone. At 320 px, 144 art px reserves
                // a 2x integer view: show more quay without changing the landscape.
                cameraRig.SetPortraitContentWidth(144);
                cameraRig.InitializeForWorldMap(camera, hero.ActorObject.transform, cameraFrame,
                    new Vector2(Width * 0.5f, Height * 0.5f), fillPortrait: true,
                    matchLensToPortraitZoom: true);
            }
            catch
            {
                Dispose();
                throw;
            }
            LayoutForViewportAspect(Aspect());
            RefreshHud();
        }

        private static HarborTileKind[,] BuildDock()
        {
            var tiles = new HarborTileKind[Width, Height];
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (y >= 12)
                        tiles[x, y] = y >= 24 || x <= 1 || x >= 46
                            ? HarborTileKind.Crates : HarborTileKind.QuayStone;
                    else if ((x >= 14 && x <= 19 && y >= 10) ||
                             (x >= 27 && x <= 30 && y >= 8))
                        tiles[x, y] = HarborTileKind.BridgePlank;
                    else
                        tiles[x, y] = y == 11 ? HarborTileKind.WaterFoam : HarborTileKind.WaterCalm;
                }
            }
            tiles[8, 14] = HarborTileKind.SaltSacks;
            tiles[13, 12] = HarborTileKind.MooringPost;
            tiles[20, 12] = HarborTileKind.MooringPost;
            tiles[22, 19] = HarborTileKind.RepairStall;
            tiles[24, 18] = HarborTileKind.Crates;
            tiles[31, 12] = HarborTileKind.MooringPost;
            tiles[36, 16] = HarborTileKind.LanternPost;
            tiles[38, 15] = HarborTileKind.Crates;
            DressWorkingWharf(tiles);
            return tiles;
        }

        // A working wharf, not an empty square of paving: a plank quay edge
        // along the water, mooring posts, lamp and brazier posts along the
        // walk, and the back of the quay stacked with cargo, salt and a
        // salt stall. Only the back rows (18 and up), the far ends and the
        // waterline change: the walk between the gangway, the tender and the
        // ledger (rows 13-16, x 12-36) stays open.
        private static void DressWorkingWharf(HarborTileKind[,] tiles)
        {
            for (int x = 2; x <= 45; x++)
                if (tiles[x, 12] == HarborTileKind.QuayStone)
                    tiles[x, 12] = HarborTileKind.BridgePlank;
            foreach (int x in new[] { 4, 8, 25, 35, 40, 44 })
                tiles[x, 12] = HarborTileKind.MooringPost;

            // Lamp and brazier posts along the back of the walk.
            foreach (int x in new[] { 6, 16, 28, 42 })
                tiles[x, 18] = HarborTileKind.LanternPost;
            tiles[11, 18] = HarborTileKind.Brazier;
            tiles[33, 18] = HarborTileKind.Brazier;

            // Cargo stacked against the warehouse wall (rows 21-23), with
            // gaps between the stacks.
            for (int x = 2; x <= 45; x++)
            {
                int stack = x % 7;
                if (stack >= 5)
                    continue;
                tiles[x, 23] = stack % 2 == 0 ? HarborTileKind.Crates : HarborTileKind.SaltSacks;
                if (stack <= 2)
                    tiles[x, 22] = stack == 1 ? HarborTileKind.SaltSacks : HarborTileKind.Crates;
                if (stack == 1)
                    tiles[x, 21] = HarborTileKind.Crates;
            }
            tiles[29, 20] = HarborTileKind.SaltStall;
            tiles[30, 20] = HarborTileKind.SaltSacks;
            tiles[23, 19] = HarborTileKind.Crates;
            tiles[21, 19] = HarborTileKind.SaltSacks;

            // Within sight of the walk (row 17, just behind it): cargo
            // waiting to be loaded, salt sacks and a lamp, so the quay
            // around the player is at work too. Row 16 and below stay open.
            foreach (var item in new[]
            {
                (5, HarborTileKind.Crates), (6, HarborTileKind.SaltSacks), (9, HarborTileKind.LanternPost),
                (12, HarborTileKind.SaltSacks), (19, HarborTileKind.Crates), (20, HarborTileKind.Crates),
                (26, HarborTileKind.SaltSacks), (31, HarborTileKind.LanternPost), (38, HarborTileKind.Crates),
                (39, HarborTileKind.SaltSacks)
            })
                tiles[item.Item1, 17] = item.Item2;

            // The far ends of the quay are cargo yards.
            foreach (var cell in new[]
            {
                new Vector2Int(3, 16), new Vector2Int(3, 17), new Vector2Int(4, 17),
                new Vector2Int(43, 14), new Vector2Int(44, 14), new Vector2Int(44, 15),
                new Vector2Int(43, 17), new Vector2Int(44, 17)
            })
                tiles[cell.x, cell.y] = (cell.x + cell.y) % 2 == 0
                    ? HarborTileKind.Crates : HarborTileKind.SaltSacks;
        }

        private static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite,
            Vector2 position)
        {
            var actor = new GameObject(name, typeof(SpriteRenderer));
            actor.transform.SetParent(parent, false);
            actor.transform.localPosition = position;
            var renderer = actor.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 5;
            return renderer;
        }

        private static Text AddHudBand(Transform parent, string name, float edge)
        {
            var band = new GameObject(name, typeof(RectTransform), typeof(Image));
            band.transform.SetParent(parent, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = new Vector2(0, edge == 0f ? 0f : 1f - SafeBand);
            rect.anchorMax = new Vector2(1, edge == 0f ? SafeBand : 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var backing = band.GetComponent<Image>();
            backing.color = new Color(0.06f, 0.10f, 0.12f);
            backing.raycastTarget = false;
            var border = band.AddComponent<Outline>();
            border.effectColor = new Color(0.62f, 0.55f, 0.40f);
            border.effectDistance = Vector2.one;
            Text label = RpgUiTheme.CreateLabel(rect, 18, Vector2.zero, Vector2.zero,
                new Color32(224, 233, 222, 255));
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8f, 2f);
            label.rectTransform.offsetMax = new Vector2(-8f, -2f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 23;
            return label;
        }

        internal void Tick(RpgControlFrame frame, float deltaTime)
        {
            if (disposed || resumedPauseFrame == Time.frameCount)
                return;
            if (pause != null)
            {
                // The same remappable control opens and closes the pause.
                // UI context leaves only this gameplay action enabled.
                if (RpgInputAdapter.ToggleMenuPressed())
                    pause.TogglePause();
                return;
            }
            if (readiness != null)
                return;
            if (frame.Back || RpgInputAdapter.ToggleMenuPressed())
            {
                RpgInputAdapter.SetUiContext();
                pause = new RpgStoryPauseView(parent, viewportAspect, ResumeFromPause, leave);
                return;
            }

            if (ledgerInspectionPending)
            {
                ledgerInspectionPending = false;
                OpenReadiness();
                return;
            }

            bool moved = explorer.StepMovement(frame.Movement, deltaTime);
            hero.Sync(explorer.Position, explorer.Facing, moved ? RpgActorVisualState.Moving :
                RpgActorVisualState.Idle, deltaTime);
            if (moved) map.UpdateStreamingFocus(explorer.Position);
            if (frame.Ring)
            {
                Inspect();
                if (readiness == null) RefreshHud();
            }
            else if (moved && NearbyStation() != shownStation)
            {
                lastInspectedStation = null;
                RefreshHud();
            }
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            if (disposed || (float.IsNaN(aspect) || float.IsInfinity(aspect)) || aspect <= 0f) return;
            viewportAspect = aspect;
            readiness?.LayoutForViewportAspect(aspect);
            pause?.LayoutForViewportAspect(aspect);
            if (cameraRig != null)
                cameraRig.RefreshFraming();
        }

        /// <summary>The wharf's only camera controller while the wharf is open.</summary>
        public RpgCameraRig CameraRig => cameraRig;

        private static float Aspect() => (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);

        private void Inspect()
        {
            if (!explorer.TryFindNearestTrigger(out RpgMapTriggerAnchor nearby)) return;
            switch (nearby.Id)
            {
                case "gangway":
                    hullVerified = ship.sprite != null && Array.TrueForAll(crew, member => member.sprite != null);
                    if (hullVerified) lastInspectedStation = nearby.Id;
                    break;
                case "tender":
                    tenderVerified = tender.sprite != null;
                    if (tenderVerified) lastInspectedStation = nearby.Id;
                    break;
                case "ledger":
                    // The interact button also drives UGUI Submit. Give the
                    // new confirmation button focus on the next input frame.
                    ledgerInspectionPending = true;
                    break;
            }
        }

        internal const string OfficialHullManifestLabel = "韩峤官船 / Han Qiao's official vessel";
        internal const string EscortHullManifestLabel = "陆钧护航船 / Lu Jun's escort";
        internal const string MerchantHullManifestLabel = "祁雀民船 / Qi Que's merchant vessel";
        internal const string PilotManifestLabel = "阿鸢 / A Yuan";
        internal const string TenderManifestLabel = "浅水驳船 / Shallow tender";
        internal const string ReceiverManifestLabel = "赤盐外港接应人 / Red Salt landing contact";

        private void OpenReadiness()
        {
            // Verify the physical preparations in this visit. Route flags
            // alone fill no fields, and the receiver note is an arrangement
            // for arrival, never an M05 report of having met the receiver.
            if (ledger.sprite == null || !M02OfficialDockFacts.TryReadEffective(read, out bool registered))
                return;

            string vessel = official ? OfficialHullManifestLabel :
                route == M03VoyageChoice.LuJunEscort ? EscortHullManifestLabel :
                    MerchantHullManifestLabel;
            bool escortFlagAccepted = route == M03VoyageChoice.LuJunEscort;
            var manifest = new M04DepartureManifest(route,
                hullVerified ? vessel : null, hullVerified ? PilotManifestLabel : null,
                hullVerified ? crew.Length : 0, tenderVerified ? TenderManifestLabel : null,
                hullVerified && tenderVerified, hullVerified ? Berths : 0, hullVerified ? Berths : 0,
                tenderVerified ? ReceiverManifestLabel : null,
                official && registered, escortFlagAccepted);

            readiness = new M04DepartureReadinessView(parent, manifest, confirm, ResumeWalking);
            readiness.LayoutForViewportAspect(viewportAspect);
            readiness.ConfirmButton.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(ResumeWalking);
            readiness.BackButton.gameObject.AddComponent<RpgActionMenuCancelHandler>()
                .Initialize(ResumeWalking);
            RpgInputAdapter.SetUiContext();
            map.RootObject.SetActive(false);
            hud.gameObject.SetActive(false);
        }

        private void ResumeFromPause()
        {
            if (disposed || pause == null) return;
            pause.Dispose();
            pause = null;
            resumedPauseFrame = Time.frameCount;
            RpgInputAdapter.SetGameplayContext();
        }

        private void ResumeWalking()
        {
            if (disposed || readiness == null) return;
            readiness.Dispose();
            readiness = null;
            map.RootObject.SetActive(true);
            hud.gameObject.SetActive(true);
            RpgInputAdapter.SetGameplayContext();
            RefreshHud();
        }

        private string NearbyStation() =>
            explorer.TryFindNearestTrigger(out RpgMapTriggerAnchor nearby) ? nearby.Id : null;

        private static string FormatWharfInteractionHint(string keyboard, string gamepad, string action)
        {
            string keys = string.IsNullOrEmpty(keyboard) ? gamepad
                : string.IsNullOrEmpty(gamepad) ? keyboard : keyboard + " / " + gamepad;
            return string.IsNullOrEmpty(keys) ? action : keys + "    " + action;
        }

        private void RefreshHud()
        {
            heading.font = prompt.font = RpgUiLocalization.ResolveUiTextFont();
            int checkedStations = (hullVerified ? 1 : 0) + (tenderVerified ? 1 : 0);
            heading.text = string.Format(RpgUiLocalization.Get("m04.dock.hud.heading"), checkedStations);
            string text;
            shownStation = NearbyStation();
            if (shownStation == lastInspectedStation && shownStation == "gangway")
                text = RpgUiLocalization.Get("m04.dock.hud.a_yuan_reply");
            else if (shownStation == lastInspectedStation && shownStation == "tender")
                text = RpgUiLocalization.Get("m04.dock.hud.tender_note");
            else if (shownStation != null)
            {
                string action = shownStation == "gangway"
                    ? RpgUiLocalization.Get("m04.dock.hud.action.gangway")
                    : shownStation == "tender"
                        ? RpgUiLocalization.Get("m04.dock.hud.action.tender")
                        : RpgUiLocalization.Get("m04.dock.hud.action.ledger");
                text = FormatWharfInteractionHint(RpgInputAdapter.GameplayKeyboardInteractionLabel(),
                    RpgInputAdapter.GameplayGamepadInteractionLabel(), action);
            }
            else if (!hullVerified)
                text = RpgUiLocalization.Get("m04.dock.hud.goal.gangway");
            else if (!tenderVerified)
                text = RpgUiLocalization.Get("m04.dock.hud.goal.tender");
            else
                text = RpgUiLocalization.Get("m04.dock.hud.goal.ledger");
            prompt.text = text;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= RefreshHud;
            pause?.Dispose();
            pause = null;
            readiness?.Dispose();
            readiness = null;
            if (cameraRig != null)
            {
                cameraRig.Dispose();
                DestroyOwned(cameraRig);
                cameraRig = null;
            }
            if (cameraFrame != null)
                DestroyOwned(cameraFrame.gameObject);
            hero.Dispose();
            map.Dispose();
            RpgUiTheme.SafeDestroyCanvas(hud.gameObject);
            if (camera != null)
            {
                camera.transform.position = savedCameraPosition;
                camera.orthographicSize = savedOrthographicSize;
                camera.rect = savedCameraRect;
            }
            RpgInputAdapter.SetUiContext();
        }

        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
