using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem.UI;

namespace Rpg.Runtime
{
    public struct RpgMapInputFrame
    {
        public Vector2 Move;
        public bool Sprint;
        public bool InteractPressed;
        public bool ToggleOverviewMapPressed;
        public bool QuickAutoSavePressed;
        public bool CloseModalPressed;
        public bool ReconPulsePressed;
        public int RequestedSupplySlotIndex;
        public RpgMapModalKind RequestedModalToggle;
    }

    /// <summary>
    /// Single-component Play Mode controller uniting RpgMapSceneBootstrapper,
    /// RpgMapCampHavenService, RpgMapSaveSlotManager, the 16-panel
    /// RpgMapMenuRouter, RpgMapQuickMenuDockHud, RpgMapReconPulseHudBar,
    /// RpgMapWeatherAdvisoryHudBadge, and RpgMapFieldSupplyHotbarHud.
    /// Drives movement, interaction, overview map toggle, field recon pulse,
    /// field supply hotbar consumption, quick auto-save, DangerZone victory reward
    /// settlement, expedition digest recap, live weather advisory sync, and
    /// mutually-exclusive modal hotkeys through deterministic RpgMapInputFrame frames.
    /// </summary>
    public sealed class RpgMapPlayModeController : MonoBehaviour
    {
        internal static readonly ProfilerMarker StepWorldFrameMarker =
            new ProfilerMarker("Rpg.RpgMapPlayModeController.StepWorldFrame");
        internal static readonly ProfilerMarker RefreshExplorationHudMarker =
            new ProfilerMarker("Rpg.RpgMapPlayModeController.RefreshExplorationHud");

        private static readonly Vector2 HudReferenceResolution = new Vector2(1280f, 720f);
        private const float BottomHudMargin = 16f;
        private const float BottomHudGap = 8f;
        private const float AutoSaveNoticeBottom = 90f;

        [SerializeField] private RpgWorldMapId initialMapId = RpgWorldMapId.EchoWell;
        [SerializeField] private bool autoInitializeOnStart = true;

        private GameObject _uiRoot;
        private RpgMapSceneBootstrapper _bootstrapper;
        private RpgMapCampHavenService _campHaven;
        private RpgMapSaveSlotManager _saveSlotManager;
        private RpgMapMenuRouter _menuRouter;
        private RpgMapQuickMenuDockHud _quickMenuDockHud;
        private RpgMapReconPulseHudBar _reconPulseHud;
        private RpgMapWeatherAdvisoryHudBadge _weatherAdvisoryHud;
        private RpgMapFieldSupplyHotbarHud _supplyHotbarHud;
        private CanvasGroup _supplyHotbarInputGroup;
        private GameObject _autoSaveNoticeRoot;
        private RectTransform _autoSaveNoticePanel;
        private Text _autoSaveNoticeLabel;
        private float _autoSaveNoticeUntil;
        private bool _autoSaveNoticeSucceeded;
        private float _elapsedPlaySeconds;
        private bool _initialized;
        private bool _allowWorldHudInput;
        private bool _ownsWorldInputContext;
        private string _lastAutoSaveStatusZh = string.Empty;
        private string _lastDangerVictoryBannerZh = string.Empty;
        private bool _isSubscribedToLocaleChanged;

        public RpgCampaignRoute CampaignRoute { get; private set; }
        public bool IsInitialized => _initialized &&
            (CampaignRoute != null || (_bootstrapper != null && !_bootstrapper.IsDisposed));
        public RpgMapSceneBootstrapper Bootstrapper => _bootstrapper;
        public RpgMapCampHavenService CampHaven => _campHaven;
        public RpgMapSaveSlotManager SaveSlotManager => _saveSlotManager;
        public RpgMapMenuRouter MenuRouter => _menuRouter;
        public RpgMapQuickMenuDockHud QuickMenuDockHud => _quickMenuDockHud;
        public RpgMapReconPulseHudBar ReconPulseHud => _reconPulseHud;
        public RpgMapWeatherAdvisoryHudBadge WeatherAdvisoryHud => _weatherAdvisoryHud;
        public RpgMapFieldSupplyHotbarHud SupplyHotbarHud => _supplyHotbarHud;
        public string LastAutoSaveStatusZh => _lastAutoSaveStatusZh;
        public string LastDangerVictoryBannerZh => _lastDangerVictoryBannerZh;
        public bool IsAutoSaveNoticeVisible => _autoSaveNoticeRoot != null && _autoSaveNoticeRoot.activeSelf;
        public string AutoSaveNoticeText => _autoSaveNoticeLabel != null ? _autoSaveNoticeLabel.text : string.Empty;

        // Default keyboard key for each modal. Live input reads the
        // World/Modal* actions of the project action asset (rebindable).
        public static bool TryResolveModalHotkey(KeyCode key, out RpgMapModalKind modalKind)
        {
            switch (key)
            {
                case KeyCode.J: modalKind = RpgMapModalKind.QuestJournal; return true;
                case KeyCode.M: modalKind = RpgMapModalKind.WorldAtlas; return true;
                case KeyCode.B: modalKind = RpgMapModalKind.CampMerchant; return true;
                case KeyCode.K: modalKind = RpgMapModalKind.Bestiary; return true;
                case KeyCode.T: modalKind = RpgMapModalKind.FastTravelBeacons; return true;
                case KeyCode.N: modalKind = RpgMapModalKind.CartographyReputation; return true;
                case KeyCode.O: modalKind = RpgMapModalKind.SaveSlots; return true;
                case KeyCode.L: modalKind = RpgMapModalKind.FieldRumorAndLore; return true;
                case KeyCode.U: modalKind = RpgMapModalKind.ExpeditionMilestones; return true;
                case KeyCode.C: modalKind = RpgMapModalKind.CacheAndShortcut; return true;
                case KeyCode.H: modalKind = RpgMapModalKind.ExpeditionDigest; return true;
                case KeyCode.V: modalKind = RpgMapModalKind.BountyBoard; return true;
                case KeyCode.P: modalKind = RpgMapModalKind.ExpeditionReadiness; return true;
                case KeyCode.X: modalKind = RpgMapModalKind.DangerTacticalBrief; return true;
                case KeyCode.G: modalKind = RpgMapModalKind.WorldGazetteer; return true;
                case KeyCode.Y: modalKind = RpgMapModalKind.TravelItinerary; return true;
                default: modalKind = RpgMapModalKind.None; return false;
            }
        }

        private void Start()
        {
            if (autoInitializeOnStart && !_initialized)
            {
                Initialize(initialMapId);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !IsInitialized || CampaignRoute != null)
            {
                return;
            }

            RpgMapInputFrame frame = PollHardwareInput();
            ProcessInputFrame(frame, Time.deltaTime);
            SyncCoastalDrizzle(RpgLiveCoastalRainAndPuddleSplashOverhaul.Instance);
        }

        private void LateUpdate()
        {
            // Let the EventSystem and the enclosing story pause consume
            // their inputs before a world action can restore ledger focus.
            if (Application.isPlaying && IsInitialized && CampaignRoute != null)
            {
                ProcessInputFrame(PollHardwareInput(), Time.deltaTime);
                return;
            }
            // The EventSystem can resize the recon card after our Update.
            if (Application.isPlaying && IsInitialized)
                LayoutBottomHudForViewportAspect(CurrentViewportAspect());
        }

        private void SyncCoastalDrizzle(RpgLiveCoastalRainAndPuddleSplashOverhaul effect)
        {
            if (effect == null)
                return;
            if (!IsInitialized)
            {
                effect.ReleaseCoastalDrizzle(this);
                return;
            }

            var driver = _bootstrapper.Driver;
            var facade = driver.Facade;
            RpgWorldMapId map = facade.CurrentMapId;
            bool coast = map == RpgWorldMapId.RedSaltHarbor || map == RpgWorldMapId.WhitewaterCrossing;
            if (coast && facade.Atmosphere.GetWeather(map) == RpgMapWeatherKind.RainDrizzle)
                effect.ApplyCoastalDrizzle(this, driver.FollowCamera != null ? driver.FollowCamera : Camera.main);
            else
                effect.ReleaseCoastalDrizzle(this);
        }

        private void ReleaseCoastalDrizzle()
        {
            var rainEffect = RpgLiveCoastalRainAndPuddleSplashOverhaul.Instance;
            if (rainEffect != null)
                rainEffect.ReleaseCoastalDrizzle(this);
        }

        private void OnDisable()
        {
            ReleaseCoastalDrizzle();
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        // Campaign facts, inventory and saves already belong to Makinom/ORK.
        // Do not bootstrap standalone map slots, quests, or their menus here.
        internal void InitializeCampaign(int savedTile, Action leave,
            string returnCopyPrefix = null, RpgCampaignPlace place = null)
        {
            autoInitializeOnStart = false;
            Shutdown();
            CampaignRoute = new RpgCampaignRoute(transform, savedTile, leave, returnCopyPrefix, place);
            RpgInputAdapter.SetWorldMapContext();
            _ownsWorldInputContext = true;
            _initialized = true;
        }

        public void Initialize(
            RpgWorldMapId? overrideMap = null,
            Camera followCamera = null,
            IRpgMapSaveSlotStorage saveStorage = null,
            Func<DateTime> utcNowProvider = null,
            Sprite[] overrideTileSlices = null)
        {
            RpgWorldMapId targetMap = overrideMap ?? initialMapId;
            // Validate the public play-mode entry before shutting down the live
            // controller; the driver's lower-level guard cannot restore a disposed UI.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), targetMap))
            {
                throw new ArgumentOutOfRangeException(nameof(overrideMap), targetMap, "Unknown map id.");
            }

            Shutdown();
            _uiRoot = new GameObject("MapPlayModeUiRoot");
            _uiRoot.transform.SetParent(transform, false);

            _bootstrapper = new RpgMapSceneBootstrapper(
                hostObject: null,
                initialMapId: targetMap,
                followCamera: followCamera,
                overrideTileSlices: overrideTileSlices);

            _campHaven = _bootstrapper.CreateCampHavenService();

            IRpgMapSaveSlotStorage resolvedStorage = saveStorage ??
                (Application.isPlaying
                    ? (IRpgMapSaveSlotStorage)new RpgMapPlayerPrefsSaveSlotStorage()
                    : new RpgMapInMemorySaveSlotStorage());

            _saveSlotManager = new RpgMapSaveSlotManager(resolvedStorage, utcNowProvider);
            _menuRouter = new RpgMapMenuRouter(_uiRoot.transform, _bootstrapper, _campHaven, _saveSlotManager);
            _quickMenuDockHud = new RpgMapQuickMenuDockHud(_uiRoot.transform, _menuRouter);
            _reconPulseHud = new RpgMapReconPulseHudBar(_uiRoot.transform, _bootstrapper,
                canReceiveWorldInput: () => IsInitialized && _allowWorldHudInput && !_menuRouter.HasAnyModalOpen);
            _weatherAdvisoryHud = new RpgMapWeatherAdvisoryHudBadge(_uiRoot.transform, _bootstrapper);
            _supplyHotbarHud = new RpgMapFieldSupplyHotbarHud(
                _uiRoot.transform,
                _bootstrapper,
                _bootstrapper.CreateFieldSupplyUseService(),
                () => _elapsedPlaySeconds,
                canReceiveWorldInput: () => IsInitialized && _allowWorldHudInput && !_menuRouter.HasAnyModalOpen);
            _supplyHotbarInputGroup = _supplyHotbarHud.PanelRect.gameObject.AddComponent<CanvasGroup>();
            _elapsedPlaySeconds = 0f;

            // The standalone world owns only its own input setup; never add a
            // second EventSystem when a containing scene already provides one.
            foreach (Canvas canvas in _uiRoot.GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.GetComponent<GraphicRaycaster>() == null)
                    canvas.gameObject.AddComponent<GraphicRaycaster>();
            }
            if (EventSystem.current == null &&
                UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                _uiRoot.AddComponent<EventSystem>();
                _uiRoot.AddComponent<InputSystemUIInputModule>();
            }

            AttachAutoSaveNotice();
            LayoutBottomHudForViewportAspect(CurrentViewportAspect());
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(_uiRoot.transform);
            _lastAutoSaveStatusZh = string.Empty;
            _lastDangerVictoryBannerZh = string.Empty;
            _allowWorldHudInput = true;
            _initialized = true;

            // Live play reads the project's action asset (player remaps and
            // gamepads); edit-mode tests drive ProcessInputFrame directly.
            if (Application.isPlaying)
            {
                RpgInputAdapter.SetWorldMapContext();
                _ownsWorldInputContext = true;
            }
        }

        public bool TryResolveActiveDangerVictory(
            bool lockBreakAchieved,
            out RpgDangerZoneEncounterResult encounterResult,
            out RpgMapDangerVictoryReward reward)
        {
            encounterResult = default;
            reward = default;
            if (!IsInitialized || CampaignRoute != null)
            {
                return false;
            }

            RpgMapGrandRuntimeFacade facade = _bootstrapper.Driver.Facade;
            if (!facade.Session.ResolveActiveDangerVictory(lockBreakAchieved, out encounterResult))
            {
                return false;
            }

            reward = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                _bootstrapper,
                _campHaven,
                facade.CurrentMapId,
                encounterResult.MarkerId,
                lockBreakAchieved);

            _lastDangerVictoryBannerZh = reward.SummaryBannerZh;
            return true;
        }

        public RpgMapExpeditionDigest BuildExpeditionDigest()
        {
            if (!IsInitialized || CampaignRoute != null)
            {
                return default;
            }

            return RpgMapCampfireJournalDigestService.BuildDigest(
                _bootstrapper,
                _elapsedPlaySeconds,
                _supplyHotbarHud != null ? _supplyHotbarHud.SupplyUseService : null);
        }

        public RpgMapEffectiveExplorationModifiers ProcessInputFrame(
            RpgMapInputFrame frame,
            float deltaSeconds)
        {
            if (!IsInitialized)
            {
                return default;
            }

            if (CampaignRoute != null)
            {
                CampaignRoute.Step(frame, deltaSeconds);
                return default;
            }

            if (deltaSeconds > 0f && !float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds))
            {
                _elapsedPlaySeconds += deltaSeconds;
            }

            // Consume pointer Close here, so the same closing-frame guard also
            // blocks movement, world interaction and competing modal hotkeys.
            bool wasModalOpen = _menuRouter.HasAnyModalOpen;
            bool closeAtlasRequested = _menuRouter.AtlasPanel.TryTakeCloseRequest();
            if ((frame.CloseModalPressed || closeAtlasRequested) && wasModalOpen)
            {
                _menuRouter.CloseAll();
            }
            else if (frame.RequestedModalToggle != RpgMapModalKind.None)
            {
                _menuRouter.ToggleModal(frame.RequestedModalToggle);
            }

            if (frame.QuickAutoSavePressed)
            {
                // Saved value: the reason label is written into the slot envelope.
                if (_saveSlotManager.TryAutoSave(_bootstrapper, out RpgMapSaveSlotSummary sum, out string err, "快速自动存档"))
                {
                    // The *Zh status reads the zh-Hans table whatever the UI language.
                    _lastAutoSaveStatusZh = string.Format(
                        RpgUiLocalization.Get("map.runtime.autosave.succeeded", RpgUiLocalization.Chinese),
                        sum.MapDisplayNameZh, sum.SaltSilverBalance);
                    ShowAutoSaveNotice(true);

                    // F5 is available while the save book is open. Refresh its
                    // displayed revision immediately so the new checkpoint can
                    // be loaded without closing the panel or retrying a stale row.
                    if (_menuRouter.SaveSlotPanel.IsVisible)
                    {
                        _menuRouter.SaveSlotPanel.Refresh();
                    }
                }
                else
                {
                    _lastAutoSaveStatusZh = string.Format(
                        RpgUiLocalization.Get("map.runtime.autosave.failed", RpgUiLocalization.Chinese), err);
                    ShowAutoSaveNotice(false);
                }
            }

            bool allowOpenWorldActions = !wasModalOpen && !_menuRouter.HasAnyModalOpen;
            // Raw UGUI callbacks must obey the live modal and closing-frame guard.
            _allowWorldHudInput = allowOpenWorldActions;
            // Mouse and keyboard must share the modal guard, including the closing frame.
            if (_supplyHotbarInputGroup != null)
            {
                _supplyHotbarInputGroup.interactable = allowOpenWorldActions;
                _supplyHotbarInputGroup.blocksRaycasts = allowOpenWorldActions;
            }

            if (frame.ToggleOverviewMapPressed && allowOpenWorldActions)
            {
                _bootstrapper.Driver.Facade.Session.ToggleOverviewMap();
            }

            _reconPulseHud?.UpdateCooldownDisplay(_elapsedPlaySeconds);
            if (frame.ReconPulsePressed && allowOpenWorldActions)
            {
                _reconPulseHud?.TryClickPulseScan(_elapsedPlaySeconds);
            }

            if (frame.RequestedSupplySlotIndex > 0 && allowOpenWorldActions && _supplyHotbarHud != null)
            {
                IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                    RpgMapBountyAndSupplyCatalog.GetCampSupplies();
                int idx = frame.RequestedSupplySlotIndex - 1;
                if (idx >= 0 && idx < supplies.Count)
                {
                    _supplyHotbarHud.TryClickUseSupply(supplies[idx].Id, _elapsedPlaySeconds);
                }
            }

            RpgMapEffectiveExplorationModifiers mods;
            using (StepWorldFrameMarker.Auto())
            {
                mods = _menuRouter.StepFrameWithModalGuard(
                    wasModalOpen ? Vector2.zero : frame.Move,
                    wasModalOpen ? 0f : deltaSeconds,
                    !wasModalOpen && frame.Sprint,
                    !wasModalOpen && frame.InteractPressed);
            }

            using (RefreshExplorationHudMarker.Auto())
            {
                _quickMenuDockHud?.RefreshActiveHighlight();
                _weatherAdvisoryHud?.Refresh(_elapsedPlaySeconds);
                _supplyHotbarHud?.Refresh(_elapsedPlaySeconds);
                LayoutBottomHudForViewportAspect(CurrentViewportAspect());
                RefreshAutoSaveNotice();
            }
            return mods;
        }

        // These overlay canvases share the same Expand reference, so their
        // horizontal extents can be compared directly in logical screen units.
        public void LayoutBottomHudForViewportAspect(float aspect)
        {
            RectTransform supply = _supplyHotbarHud?.PanelRect;
            RectTransform recon = _reconPulseHud?.PanelRect;
            RectTransform weather = _weatherAdvisoryHud?.PanelRect;
            if (supply == null || recon == null || weather == null || _autoSaveNoticePanel == null ||
                aspect <= 0f || float.IsNaN(aspect) || float.IsInfinity(aspect))
                return;

            _supplyHotbarHud.LayoutForViewportAspect(aspect);
            bool portrait = aspect <= 0.60f;
            _reconPulseHud.LayoutForBottomHud(portrait);
            // Keep the portrait weather card readable without scaling the world
            // or stacking over the currently measured recon results.
            float weatherBottom = portrait
                ? recon.anchoredPosition.y + recon.sizeDelta.y + BottomHudGap
                : BottomHudMargin;
            _weatherAdvisoryHud.LayoutForBottomHud(portrait, weatherBottom);
            if (portrait)
            {
                float supplyY = weatherBottom + weather.sizeDelta.y + BottomHudGap;
                SetBottomPosition(supply, supplyY);
                float noticeLift = supplyY + supply.sizeDelta.y + BottomHudGap;
                _bootstrapper.StatusHud.SetToastLift(noticeLift);
                SetBottomPosition(_autoSaveNoticePanel, AutoSaveNoticeBottom + noticeLift);
                return;
            }

            float width = RpgUiTheme.LogicalCanvasSize(aspect, HudReferenceResolution).x;
            float supplyLeft = (width - supply.sizeDelta.x) * 0.5f;
            float supplyRight = width - supplyLeft;
            float reconRight = recon.anchoredPosition.x + recon.sizeDelta.x;
            float weatherLeft = width + weather.anchoredPosition.x - weather.sizeDelta.x;
            bool overlapsRecon = supplyLeft < reconRight + BottomHudGap;
            bool overlapsWeather = supplyRight > weatherLeft - BottomHudGap;

            // When the center gap is wide enough, use the actual bottom edge.
            // Otherwise stack above the side cards that share the same space.
            float liftNotices = 0f;
            float supplyBottom = BottomHudMargin;
            if (overlapsRecon || overlapsWeather)
            {
                float sideTop = Mathf.Max(
                    overlapsRecon ? recon.anchoredPosition.y + recon.sizeDelta.y : 0f,
                    overlapsWeather ? weather.anchoredPosition.y + weather.sizeDelta.y : 0f);
                float noticeTop = AutoSaveNoticeBottom + _autoSaveNoticePanel.sizeDelta.y;
                supplyBottom = Mathf.Max(sideTop, noticeTop) + BottomHudGap;
            }
            else
            {
                liftNotices = supply.sizeDelta.y + BottomHudGap;
            }

            SetBottomPosition(supply, supplyBottom);
            _bootstrapper.StatusHud.SetToastLift(liftNotices);
            SetBottomPosition(_autoSaveNoticePanel, AutoSaveNoticeBottom + liftNotices);
        }

        private static void SetBottomPosition(RectTransform panel, float y)
        {
            var position = new Vector2(0f, y);
            if (panel.anchoredPosition != position)
                panel.anchoredPosition = position;
        }

        private static float CurrentViewportAspect() =>
            (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);

        private void AttachAutoSaveNotice()
        {
            _autoSaveNoticeRoot = new GameObject("Map quick save notice", typeof(RectTransform), typeof(Canvas));
            _autoSaveNoticeRoot.transform.SetParent(_uiRoot.transform, false);
            var canvas = _autoSaveNoticeRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;
            RpgUiTheme.FitReferenceArea(_autoSaveNoticeRoot.AddComponent<CanvasScaler>(), HudReferenceResolution);
            var backing = RpgUiTheme.CreatePanel(canvas.transform,
                "Map quick save notice backing", new Vector2(300f, 36f), RpgUiTheme.DialogueBoxColor);
            backing.raycastTarget = false;
            _autoSaveNoticePanel = backing.rectTransform;
            _autoSaveNoticePanel.anchorMin = _autoSaveNoticePanel.anchorMax = new Vector2(0.5f, 0f);
            _autoSaveNoticePanel.pivot = new Vector2(0.5f, 0f);
            SetBottomPosition(_autoSaveNoticePanel, AutoSaveNoticeBottom);
            _autoSaveNoticeLabel = RpgUiLabels.AddLabel(backing.transform, "", 16,
                RpgUiTheme.DefaultPaperColor, Vector2.zero, new Vector2(282f, 32f));
            _autoSaveNoticeRoot.SetActive(false);
            _autoSaveNoticeUntil = 0f;
            SubscribeLocaleChanged();
        }

        private void ShowAutoSaveNotice(bool succeeded)
        {
            _autoSaveNoticeSucceeded = succeeded;
            _autoSaveNoticeUntil = _elapsedPlaySeconds + 3f;
            RefreshAutoSaveNotice();
        }

        private void RefreshAutoSaveNotice()
        {
            if (_autoSaveNoticeRoot == null || _autoSaveNoticeLabel == null) return;
            bool visible = _elapsedPlaySeconds < _autoSaveNoticeUntil;
            if (_autoSaveNoticeRoot.activeSelf != visible)
                _autoSaveNoticeRoot.SetActive(visible);
            if (!visible) return;
            string message = RpgUiLocalization.Get(_autoSaveNoticeSucceeded
                ? "map.runtime.quick_save.complete"
                : "map.runtime.quick_save.failed");
            Font font = RpgUiLocalization.ResolveUiTextFont();
            if (font != null && _autoSaveNoticeLabel.font != font)
                _autoSaveNoticeLabel.font = font;
            if (_autoSaveNoticeLabel.text != message)
                _autoSaveNoticeLabel.text = message;
        }

        private void SubscribeLocaleChanged()
        {
            if (_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed += HandleLocaleChanged;
            _isSubscribedToLocaleChanged = true;
        }

        private void UnsubscribeLocaleChanged()
        {
            if (!_isSubscribedToLocaleChanged)
            {
                return;
            }

            RpgUiLocalization.Changed -= HandleLocaleChanged;
            _isSubscribedToLocaleChanged = false;
        }

        private void HandleLocaleChanged()
        {
            if (!IsInitialized || CampaignRoute != null)
            {
                return;
            }

            RefreshAutoSaveNotice();
        }

        public void Shutdown()
        {
            UnsubscribeLocaleChanged();
            ReleaseCoastalDrizzle();
            if (CampaignRoute != null)
            {
                CampaignRoute.Dispose();
                CampaignRoute = null;
                if (RpgInputAdapter.IsWorldMapContextActive) RpgInputAdapter.SetUiContext();
            }
            _initialized = false;
            _allowWorldHudInput = false;
            if (_ownsWorldInputContext)
            {
                _ownsWorldInputContext = false;
                RpgInputAdapter.ReleaseWorldMapContext();
            }
            _supplyHotbarHud?.Dispose();
            _supplyHotbarHud = null;
            _supplyHotbarInputGroup = null;
            _weatherAdvisoryHud?.Dispose();
            _weatherAdvisoryHud = null;
            _reconPulseHud?.Dispose();
            _reconPulseHud = null;
            _quickMenuDockHud?.Dispose();
            _quickMenuDockHud = null;
            _menuRouter?.Dispose();
            _menuRouter = null;
            _bootstrapper?.Dispose();
            _bootstrapper = null;
            _campHaven = null;
            _saveSlotManager = null;
            _autoSaveNoticeRoot = null;
            _autoSaveNoticePanel = null;
            _autoSaveNoticeLabel = null;

            if (_uiRoot != null)
            {
                // Disable owned input immediately; Destroy is deferred in Play Mode.
                _uiRoot.SetActive(false);
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_uiRoot);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_uiRoot);
                }

                _uiRoot = null;
            }
        }

        // M2: the only hardware source is the project's Input System action
        // asset via RpgInputAdapter (Gameplay Move/Ring/Back/ToggleMenu
        // plus World actions), never the legacy UnityEngine.Input API.
        private static RpgMapInputFrame PollHardwareInput() =>
            RpgInputAdapter.ReadWorldMap();
    }
}
