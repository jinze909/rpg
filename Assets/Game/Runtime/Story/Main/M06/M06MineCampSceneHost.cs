using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live M06 mine-camp scene owner entered only after the current M05
    /// arrival and Seran letter choice have been verified. Drives the existing
    /// exploration host from the shared Gameplay input map, owns the single
    /// EchoWell Cinemachine/Pixel Perfect camera for the 96x64 camp, and
    /// hands off settled M06 rescue plans into M07 extraction night and the
    /// post-M07 ReturnCampaignEntryHost. The camp world, hero and camera stay
    /// frozen behind the M07 panel; once the roll call is settled and the
    /// boat sails (M07's voyage home) the camp world and hero are hidden
    /// behind M07's sea, and everything is released when M07 ends. The
    /// title's Continue reuses the same post-mine-camp flow without the camp
    /// (TryCreateResume).
    ///
    /// From the M08 workshop until the first world notice the campaign
    /// panels play over Linchao (M08LinchaoNightTown): the workshop opens
    /// over the town by day, and once it is paid night falls and the player
    /// walks the town; the optional dock truth and the notice open only from
    /// the town's own spots. While the player walks or reads a town card the
    /// campaign entry never advances on its own (no ledger, no exit), and
    /// Esc / pad B pauses the walk like any other scene. After the notice
    /// the day goes on in the town until the M09 berth table: Qi Que's door
    /// opens the table over the quay, and Aunt Jiang's gate leaves for the
    /// story ledger (and the campaign map), whose Close walks back out onto
    /// the quay.
    /// </summary>
    public sealed class M06MineCampSceneHost : IDisposable
    {
        /// <summary>
        /// Share of the visible height the camera drops while M07 is open, so
        /// the frozen hero sits in the upper half above the bottom panel
        /// (its top edge is at about 0.51 of the 960x540 reference area).
        /// </summary>
        public const float M07BackdropFramingDrop = 0.18f;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M06MineCampExplorationHost exploration;
        private RpgCameraRig cameraRig;
        private GameObject cameraFrame;
        private M07ExtractionNightHost extractionNight;
        private ReturnCampaignEntryHost campaignEntry;
        private ReturnMidgameFlowContext midgameContext;
        private M08LinchaoNightTown nightTown;
        private M08NightTownCardView shipwrightFeeCard;
        private M08CourtyardDinnerView courtyardDinner;
        private M10JingwanArrival jingwan;
        private M11HuilanArrival huilanArrival;
        private RpgStoryChoiceCardView huilanFerryCard;
        private int? huilanOfferArrival;
        private M12BellTowerArrival bellTower;
        private RpgStoryChoiceCardView bellTowerCard;
        private int? bellTowerOfferArrival;
        private M13DockEveArrival dockEve;
        private RpgStoryChoiceCardView dockEveCard;
        private int? dockEveOfferArrival;
        private M14StraitArrival strait;
        private RpgStoryChoiceCardView straitCard;
        private int? straitOfferArrival;
        private M15HomecomingArrival homecoming;
        private RpgStoryChoiceCardView homecomingCard;
        private int? homecomingOfferArrival;
        private RpgStoryChoiceCardView banquetCard;
        private int? banquetArrival;
        private int? banquetGuestsArrival;
        private bool banquetSeating;
        private M16AfternoonArrival afternoon;
        private RpgStoryChoiceCardView afternoonCard;
        private M16JingwanAfternoon jingwanAfternoon;
        private RC03BaijiVoyage baijiVoyage;
        private RC04DingYueVoyage reefVoyage;
        private int? afternoonOfferArrival;
        private ReturnFinaleBackdrop finaleBackdrop;
        private M15DocksideWalk dockside;
        private M15DocksideParts docksideSeen;
        private M16AfternoonWalk afternoonWalk;
        private bool campaignLedgerShown;
        private bool campHiddenForVoyage;
        private float layoutAspect;
        private Action onExit;
        private bool disposed;
        private bool ownsGameplayContext;
        private RpgStoryPauseView pause;
        private bool pauseFromGameplay;
        private GameObject pauseSelection;
        private int resumedPauseFrame = -1;

        public bool IsPaused => pause != null;
        public M06MineCampExplorationHost Exploration => exploration;
        public RpgCameraRig CameraRig => cameraRig;
        public M07ExtractionNightHost ActiveExtractionNight => extractionNight;
        /// <summary>True while M07's voyage home hides the frozen camp world and hero.</summary>
        public bool IsCampHiddenForVoyage => campHiddenForVoyage;
        public ReturnCampaignEntryHost ActiveCampaignEntry => campaignEntry;
        /// <summary>Linchao on the M08 night and the day after (null outside the workshop-to-M09-table stretch).</summary>
        public M08LinchaoNightTown ActiveNightTown => nightTown;
        /// <summary>M10 on foot: Linchao's ferry and the Jingwan quay (null outside the stretch from the M09 table to the assembly).</summary>
        public M10JingwanArrival ActiveJingwanArrival => jingwan;
        public RpgStoryChoiceCardView ActiveHuilanFerryCard =>
            huilanFerryCard != null && !huilanFerryCard.IsDisposed ? huilanFerryCard : null;
        /// <summary>M12: the appointment slip outside Huilan Pass (null outside the stretch from the M11 cove to the bell tower).</summary>
        public RpgStoryChoiceCardView ActiveBellTowerCard =>
            bellTowerCard != null && !bellTowerCard.IsDisposed ? bellTowerCard : null;
        public M12BellTowerArrival ActiveBellTowerArrival => bellTower;
        public RpgStoryChoiceCardView ActiveDockEveCard =>
            dockEveCard != null && !dockEveCard.IsDisposed ? dockEveCard : null;
        public M13DockEveArrival ActiveDockEveArrival => dockEve;
        public RpgStoryChoiceCardView ActiveStraitCard =>
            straitCard != null && !straitCard.IsDisposed ? straitCard : null;
        public M14StraitArrival ActiveStraitArrival => strait;
        public RpgStoryChoiceCardView ActiveHomecomingCard =>
            homecomingCard != null && !homecomingCard.IsDisposed ? homecomingCard : null;
        public M15HomecomingArrival ActiveHomecomingArrival => homecoming;
        public RpgStoryChoiceCardView ActiveBanquetCard =>
            banquetCard != null && !banquetCard.IsDisposed ? banquetCard : null;
        public RpgStoryChoiceCardView ActiveAfternoonCard =>
            afternoonCard != null && !afternoonCard.IsDisposed ? afternoonCard : null;
        public M16AfternoonArrival ActiveAfternoonArrival => afternoon;
        /// <summary>M16 route C: the afternoon taken in Jingwan instead.</summary>
        public M16JingwanAfternoon ActiveJingwanAfternoon =>
            jingwanAfternoon != null && !jingwanAfternoon.IsDisposed ? jingwanAfternoon : null;
        /// <summary>RC-03: the boat to Baiji Island from the M09-day quay, and the island.</summary>
        public RC03BaijiVoyage ActiveBaijiVoyage =>
            baijiVoyage != null && !baijiVoyage.IsDisposed ? baijiVoyage : null;
        /// <summary>RC-04: Qi Que's boat from the M09-day quay into the fog, and the reef.</summary>
        public RC04DingYueVoyage ActiveReefVoyage =>
            reefVoyage != null && !reefVoyage.IsDisposed ? reefVoyage : null;
        /// <summary>The M08 courtyard supper, open between the paid workshop and nightfall.</summary>
        public M08CourtyardDinnerView ActiveCourtyardDinner =>
            courtyardDinner != null && !courtyardDinner.IsDisposed ? courtyardDinner : null;
        public M08NightTownCardView ActiveShipwrightFeeCard =>
            shipwrightFeeCard != null && !shipwrightFeeCard.IsDisposed ? shipwrightFeeCard : null;
        public bool IsDisposed =>
            disposed || parent == null ||
            (extractionNight == null && campaignEntry == null &&
             (exploration == null || exploration.IsDisposed));

        public M06MineCampSceneHost(
            Transform parent, Camera camera,
            Func<string, int> getInt, Action<string, int> setInt, Action onExit,
            ReturnMidgameFlowContext midgameContext = null)
        {
            this.midgameContext = midgameContext;
            this.parent = parent != null ? parent :
                throw new ArgumentNullException(nameof(parent));
            this.onExit = onExit ?? throw new ArgumentNullException(nameof(onExit));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));

            if (!M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue ||
                !M05LettersFacts.TryRead(getInt, out _))
                throw new InvalidOperationException(
                    "M06 requires the verified current M05 landing and a readable Seran letter choice.");

            exploration = new M06MineCampExplorationHost(
                parent, getInt, setInt, BeginExtractionNight);
            try
            {
                camera = camera != null ? camera : Camera.main;
                if (camera == null)
                    throw new InvalidOperationException(
                        "M06 mine-camp exploration requires the Bootstrap Main Camera.");

                M06MineCampMapLayout layout = exploration.Layout;
                Transform mapRoot = exploration.ChunkRenderer.RootObject.transform;
                cameraFrame = new GameObject("M06 mine camp camera bounds");
                cameraFrame.transform.SetParent(parent, false);
                cameraFrame.transform.SetPositionAndRotation(
                    mapRoot.TransformPoint(new Vector3(
                        layout.Width * 0.5f, layout.Height * 0.5f, 0f)),
                    mapRoot.rotation);
                cameraFrame.transform.localScale = mapRoot.localScale;

                cameraRig = camera.gameObject.AddComponent<RpgCameraRig>();
                // A phone held upright sees the mine camp, not a 320x180 strip:
                // the same 144 art px, 2x portrait fill as the M04 wharf and
                // M05 harbor before it, so the zoom stays consistent.
                // Landscape framing is unchanged.
                cameraRig.SetPortraitContentWidth(144);
                cameraRig.InitializeForWorldMap(
                    camera, exploration.HeroVisual.ActorObject.transform,
                    cameraFrame.transform,
                    new Vector2(layout.Width * 0.5f, layout.Height * 0.5f),
                    fillPortrait: true, matchLensToPortraitZoom: true);

                RpgInputAdapter.SetGameplayContext();
                ownsGameplayContext = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Title Continue: no camp world, hero, camera rig or gameplay input;
        // only the post-mine-camp flow (M07's voyage home or the campaign
        // entry) under the UI input context. onExit is attached only once
        // something is open, so a refused resume never reports an exit.
        private M06MineCampSceneHost(
            Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            ReturnMidgameFlowContext midgameContext = null)
        {
            this.midgameContext = midgameContext;
            this.parent = parent;
            this.getInt = getInt;
            this.setInt = setInt;
            RpgInputAdapter.SetUiContext();
            ownsGameplayContext = true;
        }

        /// <summary>
        /// Open the story where the title's Continue picks it up: the voyage
        /// home of a saved extraction whose roster was never closed, or the
        /// post-M07 campaign entry (next main chapter, else the story ledger).
        /// The mine camp itself is not rebuilt. Fails closed, without calling
        /// onExit, when the saved facts no longer name that resume point or
        /// nothing can be shown; the caller then returns to the title.
        /// </summary>
        public static bool TryCreateResume(
            Transform parent, ReturnStoryResumePoint point,
            Func<string, int> getInt, Action<string, int> setInt, Action onExit,
            out M06MineCampSceneHost host, Camera camera = null,
            ReturnMidgameFlowContext midgameContext = null)
        {
            host = null;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            if (onExit == null) throw new ArgumentNullException(nameof(onExit));
            if (point == ReturnStoryResumePoint.None || ReturnStoryResume.Evaluate(getInt) != point)
                return false;

            if (point == ReturnStoryResumePoint.M06MineCamp)
            {
                Camera activeCamera = camera != null ? camera : Camera.main;
                if (activeCamera == null)
                    return false;
                host = new M06MineCampSceneHost(
                    parent, activeCamera, getInt, setInt, onExit, midgameContext);
                return true;
            }

            var resumed = new M06MineCampSceneHost(parent, getInt, setInt, midgameContext);
            try
            {
                if (point == ReturnStoryResumePoint.M07ExtractionNight)
                    resumed.BeginExtractionNight();
                else if (point == ReturnStoryResumePoint.ReturnVoyage)
                    resumed.OpenResumedReturnVoyage();
                else
                    resumed.OpenCampaignEntry();
            }
            catch
            {
                resumed.Dispose();
                throw;
            }

            bool opened = !resumed.disposed &&
                (resumed.extractionNight?.ActiveView != null ||
                 (resumed.campaignEntry != null && resumed.campaignEntry.HasAnyActivePanel) ||
                 (resumed.nightTown != null && !resumed.nightTown.IsDisposed) ||
                 (resumed.jingwan != null && !resumed.jingwan.IsDisposed) ||
                 resumed.ActiveHuilanFerryCard != null ||
                 resumed.ActiveBellTowerCard != null ||
                 resumed.ActiveDockEveCard != null ||
                 resumed.ActiveStraitCard != null ||
                 resumed.ActiveHomecomingCard != null ||
                 resumed.ActiveBanquetCard != null ||
                 resumed.ActiveAfternoonCard != null);
            if (!opened)
            {
                resumed.Dispose();
                return false;
            }
            resumed.onExit = onExit;
            host = resumed;
            return true;
        }

        private void OpenResumedReturnVoyage()
        {
            if (disposed || parent == null || extractionNight != null || campaignEntry != null)
                return;
            var next = new M07ExtractionNightHost(
                parent,
                nightExtractionReady: () =>
                    !disposed && extractionNight != null && !extractionNight.IsDisposed,
                taoJiRescuedInScene: TaoJiMetInMineCamp,
                getInt, setInt);
            extractionNight = next;
            if (!next.TryOpenReturnVoyage())
            {
                extractionNight = null;
                next.Dispose();
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (disposed) return;
            if (parent == null)
            {
                Exit();
                return;
            }

            if (pause != null)
            {
                float pausedAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                pause.LayoutForViewportAspect(pausedAspect);
                if (RpgInputAdapter.ToggleMenuPressed())
                    pause.TogglePause();
                return;
            }
            if (resumedPauseFrame == Time.frameCount)
                return;

            if (extractionNight != null || campaignEntry != null)
            {
                TickPostMineCampFlow();
                return;
            }

            if (exploration == null || exploration.IsDisposed)
            {
                Exit();
                return;
            }

            var frame = RpgInputAdapter.ReadGameplay();
            if ((frame.Back || RpgInputAdapter.ToggleMenuPressed()) && !exploration.IsDialogueOpen)
            {
                OpenPause();
                return;
            }
            if (exploration.IsDialogueOpen) return;

            if (!float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds) && deltaSeconds > 0f)
                exploration.StepMovement(frame.Movement, deltaSeconds);
            if (frame.Ring) exploration.TryInteractAtCurrentPosition();
        }

        private void BeginExtractionNight()
        {
            if (disposed || parent == null || extractionNight != null || campaignEntry != null)
                return;
            if (!M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? savedPlan) ||
                !savedPlan.HasValue)
                return;

            // 强行突围 is fought for on the pier (M07PierBattle) and 货运掩护
            // gets its crates past an inspection (M07CargoInspection) before
            // the night records its route; the other plans are unchanged.
            var next = new M07ExtractionNightHost(
                parent,
                nightExtractionReady: () =>
                    !disposed && extractionNight != null && !extractionNight.IsDisposed,
                taoJiRescuedInScene: TaoJiMetInMineCamp,
                getInt, setInt,
                offerPierBattle: true,
                offerCargoInspection: true);
            extractionNight = next;
            if (!next.TryOpen())
            {
                extractionNight = null;
                next.Dispose();
                return;
            }

            // Keep the camp, hero and camera rendered behind the bottom M07
            // panel instead of an empty screen. Freezing hides the camp HUD
            // (district badge, prompt, minimap) so no title overlaps M07.
            exploration?.SetFrozen(true);
            // Lower the camera (still clamped to the camp) so the panel does
            // not cover the hero. The world-map lens shows exactly
            // ReferenceHeight / PixelsPerUnit world units vertically.
            cameraRig?.SetFramingBias(new Vector2(0f,
                -M07BackdropFramingDrop *
                (RpgCameraRig.ReferenceHeight / (float)RpgCameraRig.PixelsPerUnit)));
            RpgInputAdapter.SetUiContext();
        }

        // SCENE_SCRIPT_M06/M07: Tao Ji comes to the gangway and answers the
        // roll call only if the player actually met her in M06, i.e. handed
        // her the letter in the pump room. Read live when the dock roll call
        // is shown and settled.
        private bool TaoJiMetInMineCamp()
        {
            return M06FamilyLetterDeliveryFacts.TryRead(
                    getInt, out M06FamilyLetterDeliverySnapshot letters) &&
                letters.IsHandled(M06FamilyLetterRecipient.TaoJi);
        }

        private void OpenCampaignEntry()
        {
            if (disposed || parent == null || campaignEntry != null)
                return;

            midgameContext ??= new ReturnMidgameFlowContext();
            midgameContext.QiDebtAlreadyKnown = () =>
                M02QiQueDebtFacts.TryRead(getInt, out bool debtKnown) && debtKnown;
            // Only the live night town supplies these scene events.
            midgameContext.ShenLiPresentAtDock = () =>
                nightTown != null && nightTown.ShenLiOnQuay;
            midgameContext.RealDaybreakObserved = () =>
                nightTown != null && nightTown.RealDaybreakObserved;
            // M09 table inputs: the scene event (Qi Que's door in the live
            // town) and saved facts; each fails closed on its own. Assigned
            // unconditionally so a caller-supplied context cannot override
            // them.
            midgameContext.AtSecondBatchTable = () =>
                nightTown != null && nightTown.AtSecondBatchTable &&
                M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out _);
            midgameContext.ShenLiPresentAtTable = () =>
                M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out M08ShenDivision division) &&
                division != M08ShenDivision.SplitPaths;
            midgameContext.ShipwrightFeePaidInWorld = () =>
                nightTown != null && nightTown.ShipwrightFeePaidInWorld;
            midgameContext.BaseBerths = () => M09WaitingList.DeriveBaseBerths(getInt);
            midgameContext.PendingNames = () => M09WaitingList.Derive(getInt);
            // M10's scene inputs come from the live arrival (the ferry notice
            // board, the hall door, the name matched at Yi Lei's bench) and
            // the saved M02 evidence; each fails closed on its own.
            var finaleContext = new ReturnFinaleFlowContext
            {
                AtLinchaoFerry = () => jingwan != null && jingwan.AtLinchaoFerry,
                AtJingwanAssembly = () => jingwan != null && jingwan.AtJingwanAssembly,
                ThreeRecordsMatched = () => jingwan != null && jingwan.ThreeRecordsMatched,
                AtHuilanPass = () => huilanArrival?.AtHuilanPass == true,
                // M11 asks while landing outside the pass; M12 asks at the
                // bell tower, where only a saved M11 rescue puts her on the boat.
                ShenLiAccompanying = () => bellTower != null
                    ? bellTower.ShenLiAccompanying
                    : huilanArrival?.ShenLiAccompanying == true,
                OulinParticipating = () => huilanArrival?.OulinParticipating == true,
                AtBellTowerCamp = () => bellTower?.AtBellTowerCamp == true,
                M03PriorConfession = () => bellTower?.M03PriorConfession == true,
                M03SecrecyPromised = () => bellTower?.M03SecrecyPromised == true,
                LinSuPresent = () => bellTower?.LinSuPresent == true,
                JiangShenPresence = () => bellTower?.JiangShenPresence ?? M12JiangShenPresence.None,
                YiLeiPresentWithAuthority = () => bellTower?.YiLeiPresentWithAuthority == true,
                // M13 counts as a briefing only once the crew is called to
                // the boatyard; the six preparations count only after the
                // player walks through them at the chart table.
                FleetBriefingReady = () => dockEve?.FleetBriefingReady == true,
                SafetyPrepComplete = () => dockEve?.SafetyPrepComplete == true,
                WalkThroughSixPreparations = () => dockEve?.TryWalkThroughSixPreparations() == true,
                CanDepartNow = () => dockEve?.CanDepartNow == true,
                // M14 runs only after the landing at Huilan; papers and
                // presence come from the saved bell-tower record.
                AtStraitAction = () => strait?.AtStraitAction == true,
                ValidSupervisionCredentials = () => strait?.ValidSupervisionCredentials == true,
                ValidPortGuarantee = () => strait?.ValidPortGuarantee == true,
                ReadCivilianCounts = () => strait != null ? strait.CivilianCounts : default,
                // Night routes: the tower bells and the fog relay are the
                // route's own action, run after the approach card.
                ThreeOpenDoorBellsRung = () => strait?.ThreeOpenDoorBellsRung == true,
                OfferBellTowerFight = true,
                FogRelayCompleted = () => strait?.FogRelayCompleted == true,
                FogMasteryBonusAvailable = () => strait?.FogMasteryBonusAvailable == true,
                M14YiLeiPresentWithAuthority = () => strait?.YiLeiPresentWithAuthority == true,
                M14LuJunPresentAtPass = () => strait?.LuJunPresentAtPass == true,
                // M15 opens only once the fleet is home at Linchao.
                CeremonyReady = () => homecoming?.CeremonyReady == true,
                ConsentedVerifiedNamesCount = () => homecoming?.ConsentedNames ?? 0,
                M15DocksideSeen = () => docksideSeen,
                // Xiaoqi's own name, told on deck as the boats left the yard.
                XiaoqiCustomName = () => M14StraitArrival.ChosenXiaoqiName(getInt),
                // M16 opens once the player stays in Linchao and steps out;
                // Shen Li and the closing line come from saved choices.
                AtLinchaoAfternoon = () => afternoon?.AtLinchaoAfternoon == true,
                ShenLiWillingToMeet = () => M16AfternoonArrival.ShenLiStillAround(getInt),
                ResolveClosingTone = () => M16AfternoonArrival.ResolveClosingTone(getInt),
                CarriesM02BattleReport = () =>
                    M02BridgeEvidenceFacts.TryRead(getInt, out M02BridgeEvidence evidence) &&
                    (evidence & M02BridgeEvidence.WarReportDraft) != 0
            };
            campaignEntry = new ReturnCampaignEntryHost(
                parent, getInt, setInt, midgameContext: midgameContext, finaleContext: finaleContext);
            campaignLedgerShown = false;
            BeginNightTownIfDue();
            if (nightTown != null && nightTown.IsWalking)
                return;
            AdvanceCampaignEntry();
        }

        private bool JingwanDue =>
            campaignEntry != null && !campaignEntry.IsDisposed &&
            campaignEntry.MidgameHub.EvaluateNextRequiredStage() == ReturnMidgameStage.ReadyForActThree &&
            campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() == ReturnFinaleStage.M10Assembly;

        // After the M09 table the day goes on in Linchao: the ferry notice,
        // the Jingwan ferry and the quay up to the assembly (M10JingwanArrival).
        private bool BeginJingwanIfDue()
        {
            if (disposed || parent == null || jingwan != null || nightTown != null ||
                campaignEntry == null || campaignEntry.HasAnyActivePanel || !JingwanDue)
                return false;
            try
            {
                jingwan = M10JingwanArrival.Begin(parent, getInt, setInt, OpenM10FromArrival, OpenAssemblyFromArrival);
            }
            catch (Exception error)
            {
                Debug.LogWarning("M10 Linchao ferry unavailable: " + error);
                ReleaseJingwan();
            }
            return jingwan != null;
        }

        private bool OpenM10FromArrival() =>
            campaignEntry != null && !campaignEntry.IsDisposed && !campaignEntry.HasAnyActivePanel &&
            JingwanDue && campaignEntry.TryOpenNextMainStoryStage();

        private IRpgCampaignStopView OpenAssemblyFromArrival()
        {
            if (!OpenM10FromArrival())
                return null;
            M10AssemblyView view = campaignEntry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView;
            if (view == null)
            {
                campaignEntry.CommandHub.CloseActivePanel();
                return null;
            }
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            RpgInputAdapter.SetUiContext();
            return view;
        }

        private bool BeginHuilanFerryIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M11ReverseRescue)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (huilanOfferArrival == arrival || !M11HuilanArrival.TryBegin(getInt, out var crossing))
                return false;

            // Only the authored together route shows Oulin's arrival. The
            // split route still explicitly prepares the existing paid boat.
            bool standard = crossing.AuthoredCompanionsAvailable;
            huilanArrival = crossing;
            huilanOfferArrival = arrival;
            try
            {
                var card = new RpgStoryChoiceCardView(parent, "m11.huilan_ferry.heading",
                    standard ? "m11.huilan_ferry.together" : "m11.huilan_ferry.split", true,
                    ("m11.huilan_ferry.land", () => LandAtHuilan(crossing, standard)));
                huilanFerryCard = card;
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseHuilanFerry();
                Debug.LogWarning("M11 ferry unavailable: " + error);
                return false;
            }
        }

        private void LandAtHuilan(M11HuilanArrival crossing, bool oulinArranged)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveHuilanFerryCard == null || !ReferenceEquals(huilanArrival, crossing))
                return;

            if (!crossing.TryLand(oulinArranged))
            {
                ReleaseHuilanFerry();
                AdvanceCampaignEntry();
                return;
            }

            huilanFerryCard.Dispose();
            huilanFerryCard = null;
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                return;
            }
            ReleaseHuilanFerry();
            AdvanceCampaignEntry();
        }

        // After the M11 cove the player sends an appointment slip into the
        // pass; only then can Lu Jun's bell-tower talk open (M12).
        private bool BeginBellTowerIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || campaignEntry == null ||
                campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M12BridgeTruth)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (bellTowerOfferArrival == arrival || !M12BellTowerArrival.TryBegin(getInt, out var visit))
                return false;

            bellTower = visit;
            bellTowerOfferArrival = arrival;
            try
            {
                bellTowerCard = new RpgStoryChoiceCardView(parent, "m12.bell_tower_slip.heading",
                    visit.ShenLiGuardingBoat ? "m12.bell_tower_slip.with_shen" : "m12.bell_tower_slip.alone", true,
                    ("m12.bell_tower_slip.send", () => EnterBellTower(visit)));
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseBellTower();
                Debug.LogWarning("M12 bell tower appointment unavailable: " + error);
                return false;
            }
        }

        private void EnterBellTower(M12BellTowerArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveBellTowerCard == null || !ReferenceEquals(bellTower, visit))
                return;

            if (!visit.TryEnterBellTower())
            {
                ReleaseBellTower();
                AdvanceCampaignEntry();
                return;
            }

            bellTowerCard.Dispose();
            bellTowerCard = null;
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM12Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                return;
            }
            ReleaseBellTower();
            AdvanceCampaignEntry();
        }

        // After the bell tower the player calls everyone willing to the
        // boatyard; only then does the M13 departure table open.
        private bool BeginDockEveIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || dockEve != null || campaignEntry == null ||
                campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M13DepartureRisk)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (dockEveOfferArrival == arrival || !M13DockEveArrival.TryBegin(getInt, out var visit))
                return false;

            dockEve = visit;
            dockEveOfferArrival = arrival;
            try
            {
                // First what the people at the bell-tower table did after the
                // choice (the M12 panel closes as soon as it is saved), then
                // the call to the boatyard.
                dockEveCard = new RpgStoryChoiceCardView(parent, "m13.dock_eve.heading",
                    M12BridgeTruthAftermath.BodyKeys(getInt), true,
                    ("m13.dock_eve.continue", () => ShowDockEveCall(visit)));
                // Several lines after the willing-knowers ledger, turned
                // through in pages when together they would not fit.
                dockEveCard.Tall = dockEveCard.BodyKey.IndexOf(RpgStoryChoiceCardView.BodyKeySeparator) >= 0;
                string[] evePages = dockEveCard.PackBodyPages(
                    dockEveCard.BodyKey.Split(RpgStoryChoiceCardView.BodyKeySeparator));
                if (evePages.Length > 1)
                    dockEveCard.ShowPages(evePages, "m13.dock_eve.continue", () => ShowDockEveCall(visit));
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseDockEve();
                Debug.LogWarning("M13 boatyard briefing unavailable: " + error);
                return false;
            }
        }

        private void ShowDockEveCall(M13DockEveArrival visit)
        {
            if (disposed || ActiveDockEveCard == null || !ReferenceEquals(dockEve, visit))
                return;
            ActiveDockEveCard.Tall = false;
            ActiveDockEveCard.ShowOutcome("m13.dock_eve.body", "m13.dock_eve.gather",
                () => GatherAtBoatyard(visit));
        }

        private void GatherAtBoatyard(M13DockEveArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveDockEveCard == null || !ReferenceEquals(dockEve, visit))
                return;

            if (!visit.TryGatherAtBoatyard())
            {
                ReleaseDockEve();
                AdvanceCampaignEntry();
                return;
            }

            dockEveCard.Dispose();
            dockEveCard = null;
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM13Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                return;
            }
            ReleaseDockEve();
            AdvanceCampaignEntry();
        }

        // After the M13 departure the fleet makes the landing at Huilan by
        // day; only then does the M14 square open.
        private bool BeginStraitIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || dockEve != null || strait != null ||
                campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M14FinalPassage)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (straitOfferArrival == arrival || !M14StraitArrival.TryBegin(getInt, out var visit))
                return false;

            strait = visit;
            straitOfferArrival = arrival;
            try
            {
                // With Han Qiao out of office, the berth guarantee is asked of
                // the current harbor staff before the anchor comes up.
                straitCard = visit.NeedsActingPortGuarantee
                    ? new RpgStoryChoiceCardView(parent, "m14.harbor_office.heading",
                        "m14.harbor_office.body", true,
                        ("m14.harbor_office.go", () => SecureActingPortGuarantee(visit)))
                    : LandingCard(visit);
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseStrait();
                Debug.LogWarning("M14 landing unavailable: " + error);
                return false;
            }
        }

        // The approach follows the saved departure: the dock by day, the
        // bell tower or the old canal by night.
        private RpgStoryChoiceCardView LandingCard(M14StraitArrival visit)
        {
            string body, go;
            switch (visit.Route)
            {
                case M13ApproachRoute.RouteBBellTowerAssault:
                    body = "m14.landing.tower.body";
                    go = "m14.landing.tower.go";
                    break;
                case M13ApproachRoute.RouteCOldCanalNightRun:
                    body = "m14.landing.canal.body";
                    go = "m14.landing.canal.go";
                    break;
                default:
                    body = "m14.landing.body";
                    go = "m14.landing.go";
                    break;
            }
            // The yard first (A Yuan at the helm, then Xiaoqi's last screw),
            // one page for each that is true of this crossing, then the
            // approach on Go On.
            string[] castOff = M14StraitArrival.CastOffPages(getInt);
            if (castOff.Length == 0)
                return new RpgStoryChoiceCardView(parent, "m14.landing.heading", body, true,
                    (go, () => LandAtSquare(visit)));
            return new RpgStoryChoiceCardView(parent, "m14.landing.heading", castOff[0], true,
                ("m14.landing.cast_off_go", () => ShowCastOffPage(visit, castOff, 1, body, go)));
        }

        private void ShowCastOffPage(M14StraitArrival visit, string[] pages, int next, string body, string go)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveStraitCard == null || !ReferenceEquals(strait, visit))
                return;
            if (next >= pages.Length)
                straitCard.ShowOutcome(body, go, () => LandAtSquare(visit));
            else
                straitCard.ShowOutcome(pages[next], "m14.landing.cast_off_go",
                    () => ShowCastOffPage(visit, pages, next + 1, body, go));
        }

        private void SecureActingPortGuarantee(M14StraitArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveStraitCard == null || !ReferenceEquals(strait, visit))
                return;

            straitCard.Dispose();
            straitCard = null;
            if (!visit.TrySecureActingPortGuarantee())
            {
                ReleaseStrait();
                AdvanceCampaignEntry();
                return;
            }
            try
            {
                straitCard = LandingCard(visit);
                RpgInputAdapter.SetUiContext();
            }
            catch (Exception error)
            {
                ReleaseStrait();
                Debug.LogWarning("M14 landing unavailable: " + error);
                AdvanceCampaignEntry();
            }
        }

        private void LandAtSquare(M14StraitArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveStraitCard == null || !ReferenceEquals(strait, visit))
                return;

            if (!visit.TryLandAtSquare())
            {
                ReleaseStrait();
                AdvanceCampaignEntry();
                return;
            }

            straitCard.Dispose();
            straitCard = null;
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM14Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                return;
            }
            ReleaseStrait();
            AdvanceCampaignEntry();
        }

        // After the M14 passage the fleet comes home to Linchao; only then
        // does the anniversary at the stele open.
        private bool BeginHomecomingIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || dockEve != null || strait != null ||
                homecoming != null || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M15FinalRollCall)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (homecomingOfferArrival == arrival || !M15HomecomingArrival.TryBegin(getInt, out var visit))
                return false;

            homecoming = visit;
            homecomingOfferArrival = arrival;
            try
            {
                homecomingCard = new RpgStoryChoiceCardView(parent, "m15.homecoming.heading",
                    "m15.homecoming.body", true,
                    ("m15.homecoming.go", () => ComeAshore(visit)));
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseHomecoming();
                Debug.LogWarning("M15 homecoming unavailable: " + error);
                return false;
            }
        }

        private void ComeAshore(M15HomecomingArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveHomecomingCard == null || !ReferenceEquals(homecoming, visit))
                return;

            if (!visit.StoneSettled && visit.IsCurrent && M15QuarryStone.IsDue(getInt) &&
                ShowQuarryStone(visit))
                return;
            if (!visit.NamesSettled && visit.IsCurrent && M15SteleConsent.Read(getInt).Count > 0 &&
                ShowSteleNames(visit))
                return;

            if (!visit.TryComeAshore())
            {
                ReleaseHomecoming();
                AdvanceCampaignEntry();
                return;
            }

            homecomingCard.Dispose();
            homecomingCard = null;
            docksideSeen = M15DocksideParts.None;
            // The quay is already behind the card: walk it to the stele.
            // Without a town the roll call tells the harbor's day itself.
            if (!M15DocksideWalk.TryBegin(parent, finaleBackdrop?.HeldTown, getInt, ReachStele, out dockside))
                OpenRollCall();
        }

        private void ReachStele()
        {
            if (disposed || dockside == null)
                return;
            docksideSeen = dockside.Seen;
            ReleaseDockside();
            OpenRollCall();
        }

        private void OpenRollCall()
        {
            // Guests from the regional stories come for the anniversary now,
            // before any M15 fact is saved; most saves have none.
            M15BanquetGuests.TryArrive(getInt, setInt);
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM15Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                return;
            }
            ReleaseHomecoming();
            AdvanceCampaignEntry();
        }

        // Once ashore, whose stone the stele uses, asked only when ST-04 left
        // a road open. The visit stays the same; the card is replaced because
        // this one has two answers.
        private bool ShowQuarryStone(M15HomecomingArrival visit)
        {
            RpgStoryChoiceCardView card;
            try
            {
                card = M15QuarryStone.OrderAlreadyAccepted(getInt)
                    ? new RpgStoryChoiceCardView(parent, M15QuarryStone.HeadingKey,
                        M15QuarryStone.AcceptedKey(getInt), true,
                        (M15QuarryStone.GoOnKey, () => FinishQuarryStone(visit, true)))
                    : new RpgStoryChoiceCardView(parent, M15QuarryStone.HeadingKey,
                        M15QuarryStone.QuestionKey, true,
                        (M15QuarryStone.OrderKey, () => OrderQuarryStone(visit)),
                        (M15QuarryStone.HarborStoneKey, () => FinishQuarryStone(visit, false)));
            }
            catch (Exception error)
            {
                Debug.LogWarning("M15 quarry stone question unavailable: " + error);
                return false;
            }
            homecomingCard.Dispose();
            homecomingCard = card;
            RpgInputAdapter.SetUiContext();
            return true;
        }

        private void OrderQuarryStone(M15HomecomingArrival visit)
        {
            if (disposed || ActiveHomecomingCard == null || !ReferenceEquals(homecoming, visit) ||
                !visit.IsCurrent)
                return;
            if (!M15QuarryStone.TryOrder(getInt, setInt))
            {
                FinishQuarryStone(visit, false);
                return;
            }
            homecomingCard.ShowOutcome(M15QuarryStone.AcceptedKey(getInt), M15QuarryStone.GoOnKey,
                () => FinishQuarryStone(visit, true));
        }

        private void FinishQuarryStone(M15HomecomingArrival visit, bool ordered)
        {
            if (disposed || ActiveHomecomingCard == null || !ReferenceEquals(homecoming, visit))
                return;
            if (ordered && visit.IsCurrent)
                M15QuarryStone.TryDeliver(getInt, setInt);
            visit.SettleStone();
            ComeAshore(visit);
        }

        // Whether to go round with the list before the anniversary: a name
        // is cut only when its owner pressed a thumbprint to it.
        private bool ShowSteleNames(M15HomecomingArrival visit)
        {
            RpgStoryChoiceCardView card;
            try
            {
                card = new RpgStoryChoiceCardView(parent, M15SteleConsent.HeadingKey,
                    M15SteleConsent.QuestionKey, true,
                    (M15SteleConsent.AskKey, () => AskForSteleNames(visit)),
                    (M15SteleConsent.NotNowKey, () => FinishSteleNames(visit, 0)));
            }
            catch (Exception error)
            {
                Debug.LogWarning("M15 list of names unavailable: " + error);
                return false;
            }
            homecomingCard.Dispose();
            homecomingCard = card;
            RpgInputAdapter.SetUiContext();
            return true;
        }

        private void AskForSteleNames(M15HomecomingArrival visit)
        {
            if (disposed || ActiveHomecomingCard == null || !ReferenceEquals(homecoming, visit) ||
                !visit.IsCurrent)
                return;
            M15SteleConsent consent = M15SteleConsent.Read(getInt);
            if (consent.Count == 0)
            {
                FinishSteleNames(visit, 0);
                return;
            }
            homecomingCard.ShowPages(homecomingCard.PackBodyPages(consent.LineKeys()),
                M15SteleConsent.DoneKey, () => FinishSteleNames(visit, consent.Count));
        }

        private void FinishSteleNames(M15HomecomingArrival visit, int consented)
        {
            if (disposed || ActiveHomecomingCard == null || !ReferenceEquals(homecoming, visit))
                return;
            visit.SettleNames(consented);
            ComeAshore(visit);
        }

        // The evening of the roll call: at the small banquet Shen Li asks
        // what you mean to do next. Your answer is the one fact saved here
        // (M15FinalRollCallFacts owns it); a save without her at the table
        // goes straight on to the epilogue. Guests from the regional stories
        // (M15BanquetGuests) take their seats first, with or without her.
        private bool BeginBanquetIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || dockEve != null || strait != null ||
                homecoming != null || afternoon != null || banquetCard != null ||
                campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M16Epilogue)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (banquetGuestsArrival != arrival && M15BanquetGuests.Due(getInt))
                return BeginBanquetGuests(arrival);
            if (banquetArrival == arrival || !M16AfternoonArrival.BanquetDue(getInt))
                return false;

            banquetArrival = arrival;
            try
            {
                // Once the guests have set the scene, the card goes straight to her.
                string body = M15BanquetGuests.Seated(getInt)
                    ? M15BanquetGuests.SeatedShenBodyKey : "m15.banquet.body";
                banquetCard = new RpgStoryChoiceCardView(parent, "m15.banquet.heading", body,
                    ("m15.banquet.workshop", () => AnswerShenLi(M15ShenFuturePlan.OpenWorkshopTogether)),
                    ("m15.banquet.sail", () => AnswerShenLi(M15ShenFuturePlan.KeepSailing)),
                    ("m15.banquet.part", () => AnswerShenLi(M15ShenFuturePlan.PartWays)));
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseBanquet();
                Debug.LogWarning("M15 banquet unavailable: " + error);
                return false;
            }
        }

        private bool BeginBanquetGuests(int arrival)
        {
            banquetGuestsArrival = arrival;
            try
            {
                banquetSeating = true;
                banquetCard = new RpgStoryChoiceCardView(parent, "m15.banquet.heading",
                    M15BanquetGuests.BodyKey(getInt), (M15BanquetGuests.SeatLabelKey, () => TakeBanquetSeat()));
                // Up to five lines of guests (ST-05, the ticket or playbill,
                // the lamps, the bathhouse, Tao Ji): turned through in pages
                // when together they would not fit the card.
                banquetCard.Tall = true;
                string[] guestPages = banquetCard.PackBodyPages(
                    banquetCard.BodyKey.Split(RpgStoryChoiceCardView.BodyKeySeparator));
                if (guestPages.Length > 1)
                    banquetCard.ShowPages(guestPages, M15BanquetGuests.SeatLabelKey, () => TakeBanquetSeat());
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseBanquet();
                Debug.LogWarning("M15 banquet guests unavailable: " + error);
                return false;
            }
        }

        // The guests only set the scene (they arrived when the fleet came
        // ashore); Shen Li's question, if she is here, follows.
        private void TakeBanquetSeat()
        {
            if (disposed || ActiveBanquetCard == null || !banquetSeating)
                return;
            ReleaseBanquet();
            AdvanceCampaignEntry();
        }

        private bool BanquetGuestsStillCurrent =>
            banquetGuestsArrival.HasValue &&
            getInt(M05LandingFacts.ArrivalSequenceKey) == banquetGuestsArrival.Value &&
            M15BanquetGuests.Due(getInt);

        private bool BanquetStillCurrent =>
            banquetSeating ? BanquetGuestsStillCurrent :
            banquetArrival.HasValue && getInt(M05LandingFacts.ArrivalSequenceKey) == banquetArrival.Value &&
            M15FinalRollCallFacts.TryRead(getInt, out M15FinalRollCallRecord? rollCall) && rollCall.HasValue &&
            M15FinalRollCallFacts.TryReadShenFuturePlan(getInt, out _) &&
            !M16EpilogueFacts.HasAnyPersistedFacts(getInt);

        private void AnswerShenLi(M15ShenFuturePlan plan)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveBanquetCard == null || banquetSeating || !BanquetStillCurrent ||
                !M16AfternoonArrival.BanquetDue(getInt) ||
                !M15FinalRollCallFacts.TryRecordShenFuturePlan(plan, getInt, setInt))
            {
                ReleaseBanquet();
                AdvanceCampaignEntry();
                return;
            }

            banquetCard.ShowOutcome(plan == M15ShenFuturePlan.PartWays
                    ? "m15.banquet.after_part" : "m15.banquet.after",
                "m15.banquet.go", LeaveBanquet);
        }

        private void LeaveBanquet()
        {
            if (disposed || ActiveBanquetCard == null)
                return;
            ReleaseBanquet();
            AdvanceCampaignEntry();
        }

        private void ReleaseBanquet()
        {
            banquetCard?.Dispose();
            banquetCard = null;
            banquetSeating = false;
        }

        // After the roll call some days pass; the epilogue's afternoon opens
        // only once the player chooses to stay in Linchao and step outside.
        private bool BeginAfternoonIfDue()
        {
            if (disposed || parent == null || nightTown != null || jingwan != null ||
                huilanArrival != null || bellTower != null || dockEve != null || strait != null ||
                homecoming != null || afternoon != null || banquetCard != null ||
                campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.ReadyForActThree ||
                campaignEntry.CommandHub.FinaleHub.EvaluateNextStage() != ReturnFinaleStage.M16Epilogue)
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (afternoonOfferArrival == arrival || !M16AfternoonArrival.TryBegin(getInt, out var visit))
                return false;

            afternoon = visit;
            afternoonOfferArrival = arrival;
            try
            {
                afternoonCard = new RpgStoryChoiceCardView(parent, "m16.afternoon.heading",
                    "m16.afternoon.body", true,
                    ("m16.afternoon.go", () => StepOutside(visit)),
                    ("m16.afternoon.jingwan", () => TakeBoatToJingwan(visit)));
                RpgInputAdapter.SetUiContext();
                return true;
            }
            catch (Exception error)
            {
                ReleaseAfternoon();
                Debug.LogWarning("M16 afternoon unavailable: " + error);
                return false;
            }
        }

        private void StepOutside(M16AfternoonArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveAfternoonCard == null || !ReferenceEquals(afternoon, visit))
                return;

            if (!visit.TryStepOutside())
            {
                ReleaseAfternoon();
                AdvanceCampaignEntry();
                return;
            }

            afternoonCard.Dispose();
            afternoonCard = null;
            if (campaignEntry.TryOpenNextMainStoryStage() &&
                campaignEntry.CommandHub.FinaleHub.ActiveM16Host?.ActiveView != null)
            {
                RpgInputAdapter.SetUiContext();
                // The town is already behind the panel: walk to the people.
                // Without it the panel offers its places as buttons.
                M16AfternoonWalk.TryBegin(finaleBackdrop?.HeldTown,
                    campaignEntry.CommandHub.FinaleHub.ActiveM16Host.ActiveView, out afternoonWalk);
                return;
            }
            ReleaseAfternoon();
            AdvanceCampaignEntry();
        }

        // Route C: book the passage, cross, and spend the afternoon on the
        // Jingwan quay. Nothing is written until its evening.
        private void TakeBoatToJingwan(M16AfternoonArrival visit)
        {
            if (disposed || campaignEntry == null || campaignEntry.HasAnyActivePanel ||
                ActiveAfternoonCard == null || !ReferenceEquals(afternoon, visit) ||
                jingwanAfternoon != null)
                return;

            if (!visit.TryTakeBoatToJingwan())
            {
                ReleaseAfternoon();
                AdvanceCampaignEntry();
                return;
            }

            afternoonCard.Dispose();
            afternoonCard = null;
            try
            {
                if (M16JingwanAfternoon.TryBegin(parent, getInt, setInt, visit,
                        JingwanAfternoonFinished, out M16JingwanAfternoon trip))
                {
                    jingwanAfternoon = trip;
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("M16 Jingwan afternoon unavailable: " + error);
            }
            // The card comes back: nothing was saved.
            ReleaseJingwanAfternoon();
            ReleaseAfternoon();
            afternoonOfferArrival = null;
            AdvanceCampaignEntry();
        }

        private void JingwanAfternoonFinished()
        {
            ReleaseJingwanAfternoon();
            ReleaseAfternoon();
            AdvanceCampaignEntry();
        }

        private void ReleaseJingwanAfternoon()
        {
            M16JingwanAfternoon trip = jingwanAfternoon;
            jingwanAfternoon = null;
            trip?.Dispose();
        }

        private void TickJingwanAfternoon()
        {
            if (jingwanAfternoon.IsDisposed)
            {
                // The quay went away before the evening was saved: offer the
                // afternoon again (an ended one has already handed off).
                bool ended = jingwanAfternoon.Ended;
                ReleaseJingwanAfternoon();
                ReleaseAfternoon();
                if (!ended) afternoonOfferArrival = null;
                AdvanceCampaignEntry();
                return;
            }
            if (PostMineCampPauseRequested())
            {
                OpenPause();
                return;
            }
            SyncPostMineCampAspect();
        }

        private void TickAfternoonWalk()
        {
            if (afternoonWalk.IsDisposed)
            {
                // The town went away: the panel's own buttons take over.
                afternoonWalk.Dispose();
                afternoonWalk = null;
                RpgInputAdapter.SetUiContext();
                return;
            }
            afternoonWalk.Tick();
        }

        private void ReleaseAfternoon()
        {
            afternoonWalk?.Dispose();
            afternoonWalk = null;
            afternoonCard?.Dispose();
            afternoonCard = null;
            afternoon?.Dispose();
            afternoon = null;
        }

        private void ReleaseDockside()
        {
            dockside?.Dispose();
            dockside = null;
        }

        private void TickDockside()
        {
            if (homecoming?.IsCurrent != true)
            {
                ReleaseHomecoming();
                AdvanceCampaignEntry();
                return;
            }
            if (dockside.IsDisposed)
            {
                // The town went away under the walk.
                docksideSeen = dockside.Seen;
                ReleaseDockside();
                OpenRollCall();
                return;
            }
            dockside.RecoverLostCard();
            if ((dockside.IsWalking || dockside.ActiveCard != null) && NightTownPauseRequested())
                OpenPause();
            else
                SyncPostMineCampAspect();
        }

        private void ReleaseHomecoming()
        {
            ReleaseDockside();
            homecomingCard?.Dispose();
            homecomingCard = null;
            homecoming?.Dispose();
            homecoming = null;
        }

        private void ReleaseStrait()
        {
            straitCard?.Dispose();
            straitCard = null;
            strait?.Dispose();
            strait = null;
        }

        private void ReleaseDockEve()
        {
            dockEveCard?.Dispose();
            dockEveCard = null;
            dockEve?.Dispose();
            dockEve = null;
        }

        private void ReleaseBellTower()
        {
            bellTowerCard?.Dispose();
            bellTowerCard = null;
            bellTower?.Dispose();
            bellTower = null;
        }

        private void ReleaseHuilanFerry()
        {
            huilanFerryCard?.Dispose();
            huilanFerryCard = null;
            huilanArrival?.Dispose();
            huilanArrival = null;
        }

        private void ReleaseJingwan()
        {
            M10JingwanArrival trip = jingwan;
            jingwan = null;
            trip?.Dispose();
        }

        private void LeaveJingwanForLedger()
        {
            jingwan.LeaveForLedger();
            jingwan = null;
            if (campaignEntry.TryOpenStoryLedger(ReturnToLinchaoFromLedger))
                return;
            AdvanceCampaignEntry();
        }

        private void ReturnToLinchaoFromLedger()
        {
            if (disposed || campaignEntry == null || campaignEntry.IsDisposed)
                return;
            if (BeginJingwanIfDue())
                return;
            Exit();
        }

        private void TickJingwan()
        {
            if (jingwan.IsDisposed)
            {
                // The town or the quay went away under us: whatever it held
                // open can no longer be confirmed (closing writes nothing).
                ReleaseJingwan();
                if (campaignEntry.CommandHub.ActiveMode == ReturnCommandHubMode.FinaleFlow)
                    campaignEntry.CommandHub.CloseActivePanel();
                AdvanceCampaignEntry();
                return;
            }
            if (jingwan.WantsLedger)
            {
                if (!campaignEntry.HasAnyActivePanel)
                    LeaveJingwanForLedger();
                return;
            }
            if (jingwan.IsWalkingTown)
            {
                if (NightTownPauseRequested())
                    OpenPause();
                return;
            }
            if (jingwan.IsHeldForNotice && !campaignEntry.HasAnyActivePanel)
            {
                // The notice was read (or closed): walk on, or recover a
                // town that cannot resume.
                if (!jingwan.ContinueAfterNotice())
                {
                    ReleaseJingwan();
                    AdvanceCampaignEntry();
                }
                return;
            }
            if (jingwan.IsOnQuay && !campaignEntry.HasAnyActivePanel && !JingwanDue)
            {
                // The assembly is saved: Act 3 goes on from the campaign entry.
                ReleaseJingwan();
                AdvanceCampaignEntry();
                return;
            }
            if (PostMineCampPauseRequested())
            {
                OpenPause();
                return;
            }
            SyncPostMineCampAspect();
        }

        // The workshop plays over the town by day; after it is paid (and on
        // a Continue after it) the player walks the night town until the
        // first world notice has been read, then on by day to Qi Que's door
        // until the M09 berth table is confirmed (a Continue in between
        // starts there, by day).
        private void BeginNightTownIfDue()
        {
            if (disposed || parent == null || nightTown != null || campaignEntry == null)
                return;
            ReturnMidgameStage next = campaignEntry.MidgameHub.EvaluateNextRequiredStage();
            if (next != ReturnMidgameStage.M08WorkshopOrder && next != ReturnMidgameStage.M08FirstWorldNotice &&
                next != ReturnMidgameStage.M09BerthTable)
                return;
            try
            {
                nightTown = M08LinchaoNightTown.Begin(parent, getInt,
                    () => campaignEntry != null && !campaignEntry.IsDisposed &&
                        campaignEntry.MidgameHub.CanOpenOptionalDockTruth(),
                    () => campaignEntry != null && !campaignEntry.IsDisposed &&
                        campaignEntry.TryOpenOptionalM08DockTruth(),
                    OpenNoticeFromNightTown,
                    holdAsBackdrop: next == ReturnMidgameStage.M08WorkshopOrder,
                    openBerthTable: OpenBerthTableFromNightTown,
                    openShipwrightFee: OpenShipwrightFeeFromNightTown,
                    noticeAlreadyRead: next == ReturnMidgameStage.M09BerthTable,
                    baijiBoatOffered: () => RC03BaijiVoyage.Offered(getInt),
                    reefBoatOffered: () => RC04DingYueVoyage.Offered(getInt));
                // ShenLiPresentAtDock reads nightTown, so the spots of a town
                // that starts walking can only be offered after the
                // assignment above. A workshop backdrop offers them when the
                // walk resumes. Begin returns null when the town cannot be
                // built; the campaign panels then open without it.
                if (nightTown != null && next != ReturnMidgameStage.M08WorkshopOrder)
                    nightTown.RefreshSpots();
            }
            catch (Exception error)
            {
                // The campaign panels still open, as before the town existed.
                // A town built before the failure is released with its walk,
                // world and language subscription.
                Debug.LogWarning("M08 night town unavailable: " + error);
                ReleaseNightTown();
            }
        }

        private bool OpenNoticeFromNightTown() =>
            campaignEntry != null && !campaignEntry.IsDisposed && !campaignEntry.HasAnyActivePanel &&
            campaignEntry.MidgameHub.EvaluateNextRequiredStage() == ReturnMidgameStage.M08FirstWorldNotice &&
            campaignEntry.TryOpenNextMainStoryStage();

        private bool OpenBerthTableFromNightTown()
        {
            if (campaignEntry == null || campaignEntry.IsDisposed || campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.M09BerthTable)
                return false;
            if (!campaignEntry.TryOpenNextMainStoryStage())
            {
                // A missing or invalid input keeps the table closed (M09WaitingList,
                // M08FirstWorldNoticeFacts.TryReadShenDivision); the walk goes on.
                Debug.LogWarning("[M08] berth table refused at " + M08LinchaoNightTown.QiQueMarker +
                    ": an M09 input is missing or invalid.");
                return false;
            }
            Debug.Log("[M08] berth table opened at " + M08LinchaoNightTown.QiQueMarker +
                " arrival=" + getInt(M05LandingFacts.ArrivalSequenceKey));
            return true;
        }

        // SCENE_SCRIPT_M08 一·小院饭桌. Tao Ji wedges the table leg only when
        // she came home on the voyage; the family reads the full-page reply
        // only when the letters were carried in M06. Closing the supper lets
        // night fall: the held town goes on through ContinueNightTownAfterPanel.
        private bool TryOpenCourtyardDinner()
        {
            if (disposed || parent == null || ActiveCourtyardDinner != null)
                return false;
            bool taoJiHome = M07ExtractionFacts.TryReadReturnVoyage(getInt, out M07ReturnVoyageOutcome voyage) &&
                (voyage == M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder ||
                 voyage == M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel);
            bool letters = M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? m06) && m06.HasValue &&
                m06.Value.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending;
            try
            {
                courtyardDinner = new M08CourtyardDinnerView(parent, taoJiHome, letters,
                    advice => M08CourtyardDinnerFacts.TryRecord(advice, getInt, setInt),
                    () =>
                    {
                        M08CourtyardDinnerView closing = courtyardDinner;
                        courtyardDinner = null;
                        closing?.Dispose();
                    });
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[M08] Courtyard supper unavailable: " + error);
                courtyardDinner?.Dispose();
                courtyardDinner = null;
                return false;
            }
        }

        private bool OpenShipwrightFeeFromNightTown()
        {
            if (disposed || parent == null || campaignEntry == null || campaignEntry.IsDisposed ||
                campaignEntry.HasAnyActivePanel ||
                campaignEntry.MidgameHub.EvaluateNextRequiredStage() != ReturnMidgameStage.M09BerthTable ||
                nightTown == null || !nightTown.AtShipwright || ActiveShipwrightFeeCard != null ||
                !M09BerthTableFacts.CanRecordShipwrightFeePaidInWorld(getInt))
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0)
                return false;
            try
            {
                shipwrightFeeCard = new M08NightTownCardView(parent,
                    M08LinchaoNightTown.ShipwrightFeeHeadingKey,
                    M08LinchaoNightTown.ShipwrightFeeBodyKey,
                    () => ConfirmShipwrightFee(arrival), largePortraitContinueTarget: true);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[M09] Shipwright quote unavailable: " + error);
                shipwrightFeeCard = null;
                return false;
            }
        }

        private void ConfirmShipwrightFee(int arrival)
        {
            M08NightTownCardView closing = shipwrightFeeCard;
            shipwrightFeeCard = null;
            closing?.Dispose();

            if (disposed || nightTown == null || !nightTown.AtShipwright ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrival)
            {
                Debug.LogWarning("[M09] Shipwright quote expired before payment confirmation; no fee proof was written.");
                return;
            }

            try
            {
                if (!M09BerthTableFacts.TryRecordShipwrightFeePaidInWorld(getInt, setInt))
                    Debug.LogWarning("[M09] Shipwright fee proof was not recorded; the extra-berth offer remains unavailable.");
            }
            catch (Exception error)
            {
                Debug.LogWarning("[M09] Shipwright fee proof write failed: " + error);
            }
        }


        // RC-03: below the quay steps, the boat for Baiji Island. Its card
        // plays over the held town; boarding lets the town go for the
        // crossing and the island, and the boat comes back to the same steps.
        private void OfferBaijiBoat()
        {
            try
            {
                if (RC03BaijiVoyage.TryBegin(parent, getInt, setInt, ReleaseNightTown,
                        BaijiVoyageFinished, out RC03BaijiVoyage voyage))
                {
                    baijiVoyage = voyage;
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("RC-03 Baiji boat unavailable: " + error);
                ReleaseBaijiVoyage();
            }
            if (nightTown != null && !nightTown.TryResumeWalking())
            {
                ReleaseNightTown();
                AdvanceCampaignEntry();
            }
        }

        private void BaijiVoyageFinished()
        {
            ReleaseBaijiVoyage();
            ResumeTownAfterVoyage();
        }

        // Kept on walking (the town was only held) or back from the sea:
        // the walk goes on from the quay.
        private void ResumeTownAfterVoyage()
        {
            if (disposed || campaignEntry == null || campaignEntry.IsDisposed)
                return;
            // Kept on walking: the town was only held.
            if (nightTown != null)
            {
                if (nightTown.TryResumeWalking())
                    return;
                ReleaseNightTown();
            }
            // Back from the island: the walk goes on from the quay steps.
            BeginNightTownIfDue();
            if (nightTown != null && nightTown.IsWalking)
                return;
            ReleaseNightTown();
            AdvanceCampaignEntry();
        }

        // RC-04: at the west end of the quay, Qi Que's boat for the reef. Its
        // card plays over the held town; boarding lets the town go for the
        // fog and the reef, and the boat comes back to the same quay.
        private void OfferReefBoat()
        {
            try
            {
                if (RC04DingYueVoyage.TryBegin(parent, getInt, setInt, ReleaseNightTown,
                        ReefVoyageFinished, out RC04DingYueVoyage voyage))
                {
                    reefVoyage = voyage;
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("RC-04 reef boat unavailable: " + error);
                ReleaseReefVoyage();
            }
            if (nightTown != null && !nightTown.TryResumeWalking())
            {
                ReleaseNightTown();
                AdvanceCampaignEntry();
            }
        }

        private void ReefVoyageFinished()
        {
            ReleaseReefVoyage();
            ResumeTownAfterVoyage();
        }

        private void ReleaseReefVoyage()
        {
            RC04DingYueVoyage voyage = reefVoyage;
            reefVoyage = null;
            voyage?.Dispose();
        }

        private void TickReefVoyage()
        {
            if (reefVoyage.IsDisposed)
            {
                // The panels or the card went away under us: back to Linchao.
                ReefVoyageFinished();
                return;
            }
            if (PostMineCampPauseRequested())
            {
                OpenPause();
                return;
            }
            SyncPostMineCampAspect();
            reefVoyage?.Tick();
        }

        private void ReleaseBaijiVoyage()
        {
            RC03BaijiVoyage voyage = baijiVoyage;
            baijiVoyage = null;
            voyage?.Dispose();
        }

        private void TickBaijiVoyage()
        {
            if (baijiVoyage.IsDisposed)
            {
                // The island or the card went away under us: back to Linchao.
                BaijiVoyageFinished();
                return;
            }
            if (PostMineCampPauseRequested())
            {
                OpenPause();
                return;
            }
            SyncPostMineCampAspect();
        }

        // Aunt Jiang's gate by day: the town gives way to the story ledger
        // (and its departure to the campaign map). Closing the ledger walks
        // back out onto the quay while the berth table is still to come.
        private void LeaveNightTownForLedger()
        {
            ReleaseNightTown();
            if (campaignEntry.TryOpenStoryLedger(ReturnToQuayFromLedger))
                return;
            AdvanceCampaignEntry();
        }

        private void ReturnToQuayFromLedger()
        {
            if (disposed || campaignEntry == null || campaignEntry.IsDisposed)
                return;
            BeginNightTownIfDue();
            if (nightTown != null && nightTown.IsWalking)
                return;
            ReleaseNightTown();
            Exit();
        }

        private void ReleaseNightTown()
        {
            shipwrightFeeCard?.Dispose();
            shipwrightFeeCard = null;
            courtyardDinner?.Dispose();
            courtyardDinner = null;
            M08LinchaoNightTown town = nightTown;
            nightTown = null;
            town?.Dispose();
        }

        private void AdvanceCampaignEntry()
        {
            if (disposed || campaignEntry == null || campaignEntry.IsDisposed)
                return;
            if (campaignEntry.HasAnyActivePanel)
                return;
            // Walking the night town or reading one of its cards is play, not
            // an empty screen: never open the ledger or leave from under it.
            if (nightTown != null && !nightTown.IsDisposed && !nightTown.IsHoldingForPanel)
                return;
            if (jingwan != null || jingwanAfternoon != null || baijiVoyage != null || reefVoyage != null)
                return;
            if (campaignEntry.TryOpenOptionalM09NightCrossing())
                return;
            if (BeginJingwanIfDue() || BeginHuilanFerryIfDue() || BeginBellTowerIfDue() ||
                BeginDockEveIfDue() || BeginStraitIfDue() ||
                BeginHomecomingIfDue() || BeginBanquetIfDue() || BeginAfternoonIfDue())
                return;
            if (campaignEntry.TryOpenNextMainStoryStage())
                return;
            ReleaseNightTown();
            if (!campaignLedgerShown)
            {
                campaignLedgerShown = true;
                if (campaignEntry.TryOpenStoryLedger(Exit))
                    return;
            }
            Exit();
        }

        private void TickPostMineCampFlow()
        {
            if (extractionNight != null)
            {
                M07ExtractionNightView night = extractionNight.ActiveView;
                if (night != null)
                {
                    M07ExtractionStage stage = night.Session.Stage;
                    if (stage == M07ExtractionStage.ReturnVoyage ||
                        stage == M07ExtractionStage.Completed)
                        HideMineCampForVoyage();
                    if (PostMineCampPauseRequested())
                    {
                        OpenPause();
                        return;
                    }
                    SyncPostMineCampAspect();
                    return;
                }
                // M07 hands off only after its voyage home reached the closed
                // roster. A view closed earlier (even after the roll call has
                // committed) exits like an abandoned M07.
                bool completed = extractionNight.IsReturnVoyageCompleted;
                extractionNight.Dispose();
                extractionNight = null;
                if (completed)
                {
                    // The frozen camp backdrop ends with M07.
                    DisposeMineCampWorld();
                    OpenCampaignEntry();
                }
                else
                {
                    Exit();
                }
                return;
            }

            if (campaignEntry != null)
            {
                SyncFinaleBackdrop();
                // The Baiji boat card plays over the held town; the voyage
                // is ticked before the town so the town is not resumed under it.
                if (baijiVoyage != null)
                {
                    TickBaijiVoyage();
                    return;
                }
                if (reefVoyage != null)
                {
                    TickReefVoyage();
                    return;
                }
                if (nightTown != null)
                {
                    TickNightTown();
                    return;
                }
                if (jingwan != null)
                {
                    TickJingwan();
                    return;
                }
                if (jingwanAfternoon != null)
                {
                    TickJingwanAfternoon();
                    return;
                }
                if (ActiveHuilanFerryCard != null && huilanArrival?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (huilanArrival != null && !huilanArrival.IsCurrent)
                {
                    ReleaseHuilanFerry();
                    if (campaignEntry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (ActiveBellTowerCard != null && bellTower?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (bellTower != null && !bellTower.IsCurrent)
                {
                    ReleaseBellTower();
                    if (campaignEntry.CommandHub.FinaleHub.ActiveM12Host?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (ActiveDockEveCard != null && dockEve?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (dockEve != null && !dockEve.IsCurrent)
                {
                    ReleaseDockEve();
                    if (campaignEntry.CommandHub.FinaleHub.ActiveM13Host?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (ActiveStraitCard != null && strait?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (strait != null && !strait.IsCurrent)
                {
                    ReleaseStrait();
                    if (campaignEntry.CommandHub.FinaleHub.ActiveM14Host?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (dockside != null)
                {
                    TickDockside();
                    return;
                }
                if (ActiveHomecomingCard != null && homecoming?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (homecoming != null && !homecoming.IsCurrent)
                {
                    // A saved roll call still shows its closing page.
                    var m15 = campaignEntry.CommandHub.FinaleHub.ActiveM15Host;
                    bool completed = m15?.IsCompleted == true;
                    ReleaseHomecoming();
                    if (!completed && m15?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (ActiveBanquetCard != null)
                {
                    if (!BanquetStillCurrent)
                    {
                        ReleaseBanquet();
                        AdvanceCampaignEntry();
                        return;
                    }
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (ActiveAfternoonCard != null && afternoon?.IsCurrent == true)
                {
                    if (PostMineCampPauseRequested())
                        OpenPause();
                    else
                        SyncPostMineCampAspect();
                    return;
                }
                if (afternoon != null && !afternoon.IsCurrent)
                {
                    // A saved epilogue still shows its closing page.
                    var m16 = campaignEntry.CommandHub.FinaleHub.ActiveM16Host;
                    bool completed = m16?.IsCompleted == true;
                    ReleaseAfternoon();
                    if (!completed && m16?.ActiveView != null)
                        campaignEntry.CommandHub.CloseActivePanel();
                }
                if (!campaignEntry.HasAnyActivePanel)
                {
                    ReleaseHuilanFerry();
                    ReleaseBellTower();
                    ReleaseDockEve();
                    ReleaseStrait();
                    ReleaseHomecoming();
                    ReleaseBanquet();
                    ReleaseAfternoon();
                    AdvanceCampaignEntry();
                    return;
                }
                if (afternoonWalk != null)
                    TickAfternoonWalk();
                if (afternoonWalk?.IsWalking == true ? NightTownPauseRequested() : PostMineCampPauseRequested())
                {
                    OpenPause();
                    return;
                }
                SyncPostMineCampAspect();
            }
        }

        /// <summary>The place shown behind the open M11 to M16 panel, or null before one was needed.</summary>
        public ReturnFinaleBackdrop ActiveFinaleBackdrop => finaleBackdrop;
        /// <summary>The walk from the boat to the stele (M15), while it lasts.</summary>
        public M15DocksideWalk ActiveDocksideWalk => dockside;
        /// <summary>M16's afternoon on foot, until the epilogue is saved.</summary>
        public M16AfternoonWalk ActiveAfternoonWalk => afternoonWalk;

        // M11 to M16 are read in a panel along the bottom of the screen;
        // behind it the player sees where that chapter plays.
        private void SyncFinaleBackdrop()
        {
            ReturnFinalePlace place = FinalePlace(out float seaPanelTop);
            if (finaleBackdrop == null)
            {
                if (place == ReturnFinalePlace.None)
                    return;
                finaleBackdrop = new ReturnFinaleBackdrop(parent);
            }
            finaleBackdrop.Show(place);
            if (place == ReturnFinalePlace.Sea)
                finaleBackdrop.LayoutSea((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height), seaPanelTop);
        }

        private ReturnFinalePlace FinalePlace(out float seaPanelTop)
        {
            seaPanelTop = 0f;
            // These bring their own world.
            if (campaignEntry.IsDisposed || nightTown != null || jingwan != null || jingwanAfternoon != null ||
                baijiVoyage != null || reefVoyage != null)
                return ReturnFinalePlace.None;
            ReturnFinaleFlowHost finale = campaignEntry.CommandHub.FinaleHub;
            // The harbor office's word is asked for before the anchor comes up.
            if (ActiveStraitCard != null && strait?.NeedsActingPortGuarantee == true)
                return ReturnFinalePlace.QuayDay;
            RpgStoryChoiceCardView crossing = ActiveHuilanFerryCard ?? ActiveStraitCard;
            if (crossing != null)
            {
                seaPanelTop = crossing.PanelTop;
                return ReturnFinalePlace.Sea;
            }
            RectTransform cove = finale.ActiveM11Host?.ActiveView?.Panel;
            if (cove != null)
            {
                seaPanelTop = cove.anchoredPosition.y + cove.sizeDelta.y * 0.5f * cove.localScale.y;
                return ReturnFinalePlace.Sea;
            }
            if (ActiveBellTowerCard != null || finale.ActiveM12Host?.ActiveView != null)
                return ReturnFinalePlace.LuJunAlone;
            if (ActiveDockEveCard != null || finale.ActiveM13Host?.ActiveView != null)
                return ReturnFinalePlace.QuayDusk;
            if (finale.ActiveM14Host?.ActiveView != null)
                return M13DepartureRiskFacts.TryReadDeparture(getInt, out M13DepartureRecord? departure) &&
                    departure.HasValue && departure.Value.Route != M13ApproachRoute.RouteASupervisedCivilian
                    ? ReturnFinalePlace.SquareNight : ReturnFinalePlace.SquareDay;
            if (ActiveHomecomingCard != null || dockside != null)
                return ReturnFinalePlace.QuayDay;
            if (finale.ActiveM15Host?.ActiveView != null)
                return ReturnFinalePlace.SteleFestival;
            if (ActiveBanquetCard != null)
                return ReturnFinalePlace.QuayNight;
            if (ActiveAfternoonCard != null || finale.ActiveM16Host?.ActiveView != null)
                return ReturnFinalePlace.QuayDay;
            return ReturnFinalePlace.None;
        }

        private void TickNightTown()
        {
            if (shipwrightFeeCard != null && shipwrightFeeCard.IsDisposed)
                shipwrightFeeCard = null;
            if (courtyardDinner != null && courtyardDinner.IsDisposed)
                courtyardDinner = null;
            if (nightTown.IsDisposed)
            {
                // The town went away under us (e.g. its world was destroyed).
                ReleaseNightTown();
                CloseTownBoundPanel();
                AdvanceCampaignEntry();
                return;
            }
            // Nightfall or daybreak behind the curtain: no input, no pause,
            // until it opens on the new time.
            if (nightTown.IsInCurtain)
            {
                nightTown.TickCurtain(Time.unscaledDeltaTime);
                return;
            }
            if (nightTown.IsWalking)
            {
                if (NightTownPauseRequested())
                    OpenPause();
                return;
            }
            if (nightTown.WantsLedger && !campaignEntry.HasAnyActivePanel)
            {
                LeaveNightTownForLedger();
                return;
            }
            if (nightTown.WantsBaijiBoat && !campaignEntry.HasAnyActivePanel)
            {
                OfferBaijiBoat();
                return;
            }
            if (nightTown.WantsReefBoat && !campaignEntry.HasAnyActivePanel)
            {
                OfferReefBoat();
                return;
            }
            if (nightTown.HasCard || ActiveShipwrightFeeCard != null || ActiveCourtyardDinner != null ||
                (nightTown.IsHoldingForPanel && campaignEntry.HasAnyActivePanel))
            {
                if (PostMineCampPauseRequested())
                {
                    OpenPause();
                    return;
                }
                SyncPostMineCampAspect();
                return;
            }
            if (nightTown.IsHoldingForPanel)
            {
                ContinueNightTownAfterPanel();
                return;
            }
            // A lost card gives the walk back; otherwise an interaction is
            // handing off to its scene this frame.
            nightTown.TryRecoverLostCard();
        }

        // The dock truth, the first notice and the berth table read Shen Li
        // on the quay, daybreak and Qi Que's door from the live town
        // (ShenLiPresentAtDock / RealDaybreakObserved / AtSecondBatchTable),
        // so once the town is lost none can be confirmed and the player
        // would be stuck behind it. Close it (closing a host or its view
        // writes nothing) so the entry falls back to the ledger: at night
        // its Departure rests until dawn, by day it leaves for the map. The
        // workshop does not read the town and stays open.
        private void CloseTownBoundPanel()
        {
            shipwrightFeeCard?.Dispose();
            shipwrightFeeCard = null;
            if (campaignEntry == null || campaignEntry.IsDisposed)
                return;
            ReturnMidgameFlowHost midgame = campaignEntry.MidgameHub;
            if (midgame.ActiveDockTruthHost != null || midgame.ActiveFirstNoticeHost != null ||
                midgame.ActiveBerthTableHost != null)
                midgame.CloseActiveHost();
        }

        // The panel the town was held behind has closed: walk on while the
        // notice or the berth table is still to come, open the workshop again
        // if it was not paid, else leave the town for the campaign entry.
        private void ContinueNightTownAfterPanel()
        {
            ReturnMidgameStage next = campaignEntry.MidgameHub.EvaluateNextRequiredStage();
            // The workshop is paid and it is still evening: the courtyard
            // supper comes before night falls, once per voyage.
            if (next == ReturnMidgameStage.M08FirstWorldNotice && nightTown.IsBackdrop &&
                M08CourtyardDinnerFacts.IsPending(getInt) && TryOpenCourtyardDinner())
                return;
            if ((next == ReturnMidgameStage.M08FirstWorldNotice || next == ReturnMidgameStage.M09BerthTable) &&
                nightTown.TryResumeWalking())
                return;
            if (next == ReturnMidgameStage.M08WorkshopOrder && nightTown.IsBackdrop &&
                campaignEntry.TryOpenNextMainStoryStage())
                return;
            ReleaseNightTown();
            AdvanceCampaignEntry();
        }

        private static bool NightTownPauseRequested() =>
            RpgInputAdapter.ToggleMenuPressed() ||
            (RpgInputAdapter.IsGameplayContextActive ? RpgInputAdapter.ReadGameplay().Back : UiCancelPressed());

        public bool OpenPause()
        {
            if (disposed || parent == null || pause != null)
                return false;
            bool inPostMineCamp = extractionNight != null || campaignEntry != null;
            bool walkingTown = (nightTown != null && nightTown.IsWalking) ||
                (jingwan != null && jingwan.IsWalkingTown) || (dockside != null && dockside.IsWalking) ||
                (afternoonWalk != null && afternoonWalk.IsWalking);
            if (inPostMineCamp)
            {
                bool hasPanel = extractionNight?.ActiveView != null ||
                    (campaignEntry != null && campaignEntry.HasAnyActivePanel) ||
                    walkingTown || (nightTown != null && nightTown.HasCard) ||
                    (jingwan != null && !jingwan.IsDisposed) ||
                    ActiveShipwrightFeeCard != null || ActiveCourtyardDinner != null ||
                    ActiveHuilanFerryCard != null ||
                    ActiveBellTowerCard != null || ActiveDockEveCard != null ||
                    ActiveStraitCard != null || ActiveHomecomingCard != null ||
                    ActiveBanquetCard != null || ActiveAfternoonCard != null ||
                    ActiveJingwanAfternoon != null || dockside != null;
                if (!hasPanel)
                    return false;
            }
            else if (exploration == null || exploration.IsDisposed || exploration.IsDialogueOpen)
            {
                return false;
            }

            // Resuming a walk (the camp or the night town) hands the world
            // input back; resuming over a panel keeps the UI input.
            pauseFromGameplay = (!inPostMineCamp || walkingTown) && RpgInputAdapter.IsGameplayContextActive;
            EventSystem events = EventSystem.current;
            pauseSelection = events != null ? events.currentSelectedGameObject : null;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            pause = new RpgStoryPauseView(parent, aspect, ResumeFromPause, Exit);
            RpgInputAdapter.SetUiContext();
            return true;
        }

        private static bool PostMineCampPauseRequested() =>
            RpgInputAdapter.ToggleMenuPressed() || UiCancelPressed();

        private static bool UiCancelPressed()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            var module = events.currentInputModule as InputSystemUIInputModule;
            return module != null && module.cancel != null && module.cancel.action != null &&
                module.cancel.action.WasPressedThisFrame();
        }

        // The boat has left the pier: the camp map, its props and the frozen
        // hero stop rendering behind M07's sea. They stay alive (hidden) and
        // are disposed with the rest of the camp when M07 ends.
        private void HideMineCampForVoyage()
        {
            if (campHiddenForVoyage || exploration == null || exploration.IsDisposed)
                return;
            campHiddenForVoyage = true;
            GameObject world = exploration.ChunkRenderer?.RootObject;
            if (world != null)
                world.SetActive(false);
        }

        private void SyncPostMineCampAspect()
        {
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (Mathf.Approximately(aspect, layoutAspect))
                return;
            layoutAspect = aspect;
            extractionNight?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveWorkshopHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveDockTruthHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveFirstNoticeHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveBerthTableHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveNightCrossingHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.LedgerHost?.ActiveView?.LayoutForViewportAspect(aspect);
            nightTown?.LayoutForViewportAspect(aspect);
            jingwan?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM10Host?.ActiveWorldNoticeView?.LayoutForViewportAspect(aspect);
            ActiveShipwrightFeeCard?.LayoutForViewportAspect(aspect);
            ActiveCourtyardDinner?.LayoutForViewportAspect(aspect);
            ActiveHuilanFerryCard?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM11Host?.ActiveView?.LayoutForViewportAspect(aspect);
            ActiveBellTowerCard?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM12Host?.ActiveView?.LayoutForViewportAspect(aspect);
            ActiveDockEveCard?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM13Host?.ActiveView?.LayoutForViewportAspect(aspect);
            ActiveStraitCard?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM14Host?.ActiveView?.LayoutForViewportAspect(aspect);
            ActiveHomecomingCard?.LayoutForViewportAspect(aspect);
            dockside?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM15Host?.ActiveView?.LayoutForViewportAspect(aspect);
            ActiveBanquetCard?.LayoutForViewportAspect(aspect);
            ActiveAfternoonCard?.LayoutForViewportAspect(aspect);
            ActiveJingwanAfternoon?.LayoutForViewportAspect(aspect);
            ActiveBaijiVoyage?.LayoutForViewportAspect(aspect);
            ActiveReefVoyage?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.FinaleHub?.ActiveM16Host?.ActiveView?.LayoutForViewportAspect(aspect);
        }

        private void DisposeMineCampWorld()
        {
            pause?.Dispose();
            pause = null;
            pauseSelection = null;
            cameraRig?.Dispose();
            if (cameraRig != null) DestroyOwned(cameraRig);
            cameraRig = null;
            exploration?.Dispose();
            exploration = null;
            campHiddenForVoyage = false;
            if (cameraFrame != null) DestroyOwned(cameraFrame);
            cameraFrame = null;
        }

        private void ResumeFromPause()
        {
            if (disposed || pause == null) return;
            pause.Dispose();
            pause = null;
            resumedPauseFrame = Time.frameCount;
            if (pauseFromGameplay)
                RpgInputAdapter.SetGameplayContext();
            else
                RpgInputAdapter.SetUiContext();
            EventSystem events = EventSystem.current;
            if (events != null && pauseSelection != null && pauseSelection.activeInHierarchy)
                events.SetSelectedGameObject(pauseSelection);
            pauseSelection = null;
            // The Jingwan quay walks on the world-map input, not gameplay's.
            if (ActiveJingwanAfternoon?.IsWalkingQuay == true)
                RpgInputAdapter.SetWorldMapContext();
        }

        public void Exit()
        {
            if (disposed) return;
            Action completed = onExit;
            onExit = null;
            Dispose();
            completed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            extractionNight?.Dispose();
            extractionNight = null;
            ReleaseNightTown();
            ReleaseJingwan();
            ReleaseHuilanFerry();
            ReleaseBellTower();
            ReleaseDockEve();
            ReleaseStrait();
            ReleaseHomecoming();
            ReleaseBanquet();
            ReleaseJingwanAfternoon();
            ReleaseAfternoon();
            ReleaseBaijiVoyage();
            ReleaseReefVoyage();
            finaleBackdrop?.Dispose();
            finaleBackdrop = null;
            campaignEntry?.Dispose();
            campaignEntry = null;
            campaignLedgerShown = false;
            DisposeMineCampWorld();
            if (ownsGameplayContext)
            {
                RpgInputAdapter.SetEntryContext();
                ownsGameplayContext = false;
            }
            onExit = null;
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
