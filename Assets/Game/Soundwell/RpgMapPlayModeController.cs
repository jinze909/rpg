using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Rpg.Soundwell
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
        private static readonly KeyCode[] ModalHotkeyOrder =
        {
            KeyCode.J,
            KeyCode.M,
            KeyCode.B,
            KeyCode.K,
            KeyCode.T,
            KeyCode.N,
            KeyCode.O,
            KeyCode.L,
            KeyCode.U,
            KeyCode.C,
            KeyCode.H,
            KeyCode.V,
            KeyCode.P,
            KeyCode.X,
            KeyCode.G,
            KeyCode.Y
        };

        [SerializeField] private RpgWorldMapId initialMapId = RpgWorldMapId.Soundwell;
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
        private float _elapsedPlaySeconds;
        private bool _initialized;
        private bool _allowWorldHudInput;
        private string _lastAutoSaveStatusZh = string.Empty;
        private string _lastDangerVictoryBannerZh = string.Empty;

        public bool IsInitialized => _initialized && _bootstrapper != null && !_bootstrapper.IsDisposed;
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
            if (!Application.isPlaying || !IsInitialized)
            {
                return;
            }

            RpgMapInputFrame frame = PollHardwareInput();
            ProcessInputFrame(frame, Time.deltaTime);
        }

        private void OnDestroy()
        {
            Shutdown();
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
            // Reserve the bottom row for recon, weather and transient world toasts.
            // Position the hotbar above that row when composing the live world HUD.
            var supplyPanel = _uiRoot.transform.Find("MapFieldSupplyHotbarHud/SupplyHotbarPanel") as RectTransform;
            if (supplyPanel != null)
            {
                _supplyHotbarInputGroup = supplyPanel.gameObject.AddComponent<CanvasGroup>();
                supplyPanel.anchoredPosition = new Vector2(0f, 142f);
                // Font and text sizing belong to the hotbar itself. Composition
                // only owns the panel position and the world-input lock.
            }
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
#if ENABLE_INPUT_SYSTEM
                _uiRoot.AddComponent<InputSystemUIInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER
                _uiRoot.AddComponent<StandaloneInputModule>();
#endif
            }

            _lastAutoSaveStatusZh = string.Empty;
            _lastDangerVictoryBannerZh = string.Empty;
            _allowWorldHudInput = true;
            _initialized = true;
        }

        public bool TryResolveActiveDangerVictory(
            bool lockBreakAchieved,
            out RpgDangerZoneEncounterResult encounterResult,
            out RpgMapDangerVictoryReward reward)
        {
            encounterResult = default;
            reward = default;
            if (!IsInitialized)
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
            if (!IsInitialized)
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

            if (deltaSeconds > 0f && !float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds))
            {
                _elapsedPlaySeconds += deltaSeconds;
            }

            // Do not let world movement or interaction leak through in the same
            // input frame that dismisses a modal (Escape or its toggle hotkey).
            bool wasModalOpen = _menuRouter.HasAnyModalOpen;
            if (frame.CloseModalPressed && wasModalOpen)
            {
                _menuRouter.CloseAll();
            }
            else if (frame.RequestedModalToggle != RpgMapModalKind.None)
            {
                _menuRouter.ToggleModal(frame.RequestedModalToggle);
            }

            if (frame.QuickAutoSavePressed)
            {
                if (_saveSlotManager.TryAutoSave(_bootstrapper, out RpgMapSaveSlotSummary sum, out string err, "快速自动存档"))
                {
                    _lastAutoSaveStatusZh = "自动存档成功：" + sum.MapDisplayNameZh + "（盐银 " + sum.SaltSilverBalance + "）";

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
                    _lastAutoSaveStatusZh = "自动存档失败：" + err;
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

            RpgMapEffectiveExplorationModifiers mods = _menuRouter.StepFrameWithModalGuard(
                wasModalOpen ? Vector2.zero : frame.Move,
                wasModalOpen ? 0f : deltaSeconds,
                !wasModalOpen && frame.Sprint,
                !wasModalOpen && frame.InteractPressed);

            _quickMenuDockHud?.RefreshActiveHighlight();
            _weatherAdvisoryHud?.Refresh(_elapsedPlaySeconds);
            _supplyHotbarHud?.Refresh(_elapsedPlaySeconds);
            return mods;
        }

        public void Shutdown()
        {
            _initialized = false;
            _allowWorldHudInput = false;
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

        private static RpgMapInputFrame PollHardwareInput()
        {
            var frame = new RpgMapInputFrame();
#if ENABLE_LEGACY_INPUT_MANAGER
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            frame.Move = new Vector2(h, v);
            frame.Sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            frame.InteractPressed = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
            frame.ToggleOverviewMapPressed = Input.GetKeyDown(KeyCode.Tab);
            frame.QuickAutoSavePressed = Input.GetKeyDown(KeyCode.F5);
            frame.CloseModalPressed = Input.GetKeyDown(KeyCode.Escape);
            frame.ReconPulsePressed = Input.GetKeyDown(KeyCode.R);

            if (Input.GetKeyDown(KeyCode.Alpha1)) frame.RequestedSupplySlotIndex = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) frame.RequestedSupplySlotIndex = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) frame.RequestedSupplySlotIndex = 3;
            else if (Input.GetKeyDown(KeyCode.Alpha4)) frame.RequestedSupplySlotIndex = 4;
            else if (Input.GetKeyDown(KeyCode.Alpha5)) frame.RequestedSupplySlotIndex = 5;
            else if (Input.GetKeyDown(KeyCode.Alpha6)) frame.RequestedSupplySlotIndex = 6;

            for (int i = 0; i < ModalHotkeyOrder.Length; i++)
            {
                if (Input.GetKeyDown(ModalHotkeyOrder[i]) &&
                    TryResolveModalHotkey(ModalHotkeyOrder[i], out RpgMapModalKind modalKind))
                {
                    frame.RequestedModalToggle = modalKind;
                    break;
                }
            }
#endif
            return frame;
        }
    }
}
