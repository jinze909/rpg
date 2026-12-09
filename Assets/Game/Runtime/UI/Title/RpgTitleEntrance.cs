using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public sealed class RpgTitleEntrance : MonoBehaviour
    {
        public const string SceneName = "EchoWellTrial";
        public const string BootstrapSceneName = "Bootstrap";
        public static bool RoleEncounterRequested { get; private set; }

        // The selected player-facing encounter applies only to the next loaded
        // EchoWell scene. Otherwise a later prototype comparison or reload
        // can silently inherit the previous battle mode.
        internal static bool ConsumeRoleEncounterRequest()
        {
            if (!RoleEncounterRequested) return false;
            RoleEncounterRequested = false;
            return true;
        }

        // ------------------------------------------------ developer trial entry
        // The EchoWell signal trial is a development play sample, not part of
        // the story. The title never shows it and F2 / Pad A never open it.
        // Editor sessions (tests, smoke, CI) and players started with this
        // explicit argument may still enter it through OpenDevTrial/OpenTrial.
        public const string DevTrialArgument = "-rpg-dev-trial";
        private static bool? devTrialArgumentPresent;

        public static bool DevTrialEntryEnabled
        {
            get
            {
                if (Application.isEditor)
                    return true;
                devTrialArgumentPresent ??= HasDevTrialArgument(Environment.GetCommandLineArgs());
                return devTrialArgumentPresent.Value;
            }
        }

        // Exact, case-sensitive match only: a prefix, a value or a similar
        // switch never unlocks the developer entry in a player build.
        public static bool HasDevTrialArgument(string[] args)
        {
            if (args == null)
                return false;
            foreach (string arg in args)
                if (string.Equals(arg, DevTrialArgument, StringComparison.Ordinal))
                    return true;
            return false;
        }

        // World effects that scan the scene (embers, smoke) ask this before
        // spawning, so nothing is drawn over the title, subtitle or menu.
        private static readonly List<RpgTitleEntrance> liveEntrances = new List<RpgTitleEntrance>();

        public static bool AnyTitleMenuVisible
        {
            get
            {
                for (int i = liveEntrances.Count - 1; i >= 0; i--)
                {
                    if (liveEntrances[i] == null)
                        liveEntrances.RemoveAt(i);
                    else if (liveEntrances[i].IsTitleMenuVisible)
                        return true;
                }
                return false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            liveEntrances.Clear();
            devTrialArgumentPresent = null;
            RoleEncounterRequested = false;
        }

        public bool IsTitleMenuVisible =>
            entryCanvas != null && entryCanvas.isActiveAndEnabled && currentPrelude == null &&
            currentMemorial == null && trialLoad == null && !checkpointLoading;

        public bool TrialLoadRequested => trialLoad != null;

        private AsyncOperation trialLoad;
        private Text titleText;
        private Text footerText;
        private Text outcomeText;
        private Button sfxButton;
        private Button prologueButton;
        private RectTransform prologueRect;
        private Button saveCheckpointButton, loadCheckpointButton;
        private RectTransform saveCheckpointRect, loadCheckpointRect;
        private Text saveCheckpointText, loadCheckpointText;
        private bool confirmCheckpointOverwrite, confirmCheckpointLoad;
        private bool checkpointReadFailed;
        private bool checkpointLoading, checkpointSaved;
        private Canvas entryCanvas;
        private WhitewaterPrelude currentPrelude;
        private M00MemorialSquare currentMemorial;
        // A UGUI Submit that closes S00 can be the same gamepad-A event
        // read by the entry menu on that frame. Do not treat it as a second
        // request to reopen the prologue or start a developer trial load.
        private int lastOpeningExitFrame = -1;
        private Button languageButton;
        private RectTransform languageRect;
        private Text languageText;
        private RectTransform sfxRect;
        private Text sfxText;
        private Font englishFont;
        private float layoutAspect = -1f;
        private float titleControlScale = 1f;
        private float nextOutcomeRefreshAt;
        private const float OutcomeRefreshInterval = 0.20f;
        private string shownPreludeProgressKey;
        private int shownOutcome = -1;
        private bool shownOutcomeRecorded;
        private bool shownCartKitRecovered;
        private bool shownSafeRouteMarked;
        private int shownBeastContacts = -1;
        private bool shownRescueSettled;
        private string shownRescuerExperience = string.Empty;

        public int LastReturnOutcome => shownOutcome;
        public string ReturnSummaryText => outcomeText != null ? outcomeText.text : string.Empty;
        public bool LastReturnCartKitRecovered => shownCartKitRecovered;
        public bool LastReturnSafeRouteMarked => shownSafeRouteMarked;
        public int LastReturnBeastContacts => shownBeastContacts;
        public bool MemorialSquareOpen => currentMemorial != null;
        public M00MemorialSquare CurrentMemorialSquare => currentMemorial;

        private void Awake()
        {
            RoleEncounterRequested = false;
            RpgInputAdapter.SetEntryContext();
            RpgInputAdapter.EnsureEventSystem(transform);
            var canvas = new GameObject("EchoWell entry prompt", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            entryCanvas = canvas;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540);
            RpgUiTheme.FitReferenceArea(scaler);
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            titleText = EchoWellView.AddLabel(canvas.transform, "ECHO WELL SIGNAL TRIAL", 32,
                new Color(0.86f, 0.93f, 0.97f), new Vector2(0f, 70f), new Vector2(520f, 48f));
            // Only this heading is eligible for the title crest; other labels keep their generic name.
            titleText.gameObject.name = "EchoWell entry title heading";

            // The title offers only the story and ordinary settings. The
            // developer EchoWell trial has no button, prompt or shortcut here.
            footerText = EchoWellView.AddLabel(canvas.transform, "CLICK / ENTER / PAD A TO BEGIN", 15,
                new Color(0.65f, 0.78f, 0.83f), new Vector2(0f, -65f), new Vector2(440f, 28f));
            outcomeText = EchoWellView.AddLabel(canvas.transform, "", 17,
                new Color(0.58f, 0.88f, 0.76f), new Vector2(0f, -126f), new Vector2(600f, 64f));

            // Player-facing control for the existing persistent SFX mixer bus.
            // Keep it on the entry screen so it never competes with ORK turns.
            var sfxObject = new GameObject("EchoWell SFX toggle",
                typeof(RectTransform), typeof(Image), typeof(Button));
            sfxObject.transform.SetParent(canvas.transform, false);
            sfxRect = (RectTransform)sfxObject.transform;
            sfxRect.anchorMin = sfxRect.anchorMax = new Vector2(0.5f, 0.5f);
            sfxRect.anchoredPosition = new Vector2(0f, -230f);
            sfxRect.sizeDelta = new Vector2(320f, 40f);
            sfxObject.GetComponent<Image>().color = new Color(0.15f, 0.24f, 0.30f);
            sfxButton = sfxObject.GetComponent<Button>();
            sfxButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            sfxButton.onClick.AddListener(ToggleSfx);
            sfxText = EchoWellView.AddLabel(sfxRect, "", 16,
                new Color(0.80f, 0.91f, 0.93f), Vector2.zero, new Vector2(314f, 36f));

            // Let keyboard and gamepad users select their language BEFORE
            // starting the story. This uses the same saved StringTables and
            // PlayerPrefs-backed toggle as the trial's existing UGUI button.
            var languageObject = new GameObject("EchoWell entry Language button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            languageObject.transform.SetParent(canvas.transform, false);
            languageRect = (RectTransform)languageObject.transform;
            languageRect.anchorMin = languageRect.anchorMax = new Vector2(0.5f, 0.5f);
            languageRect.anchoredPosition = new Vector2(0f, 160f);
            languageRect.sizeDelta = new Vector2(204f, 40f);
            languageObject.GetComponent<Image>().color = new Color(0.15f, 0.24f, 0.30f);
            languageButton = languageObject.GetComponent<Button>();
            languageButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            languageButton.onClick.AddListener(RpgUiLocalization.Toggle);
            languageText = EchoWellView.AddLabel(languageRect, "", 16,
                new Color(0.80f, 0.91f, 0.93f), Vector2.zero, new Vector2(198f, 36f));
            // The story entry: the title's primary (and default-focused) action.
            var prologueObject = new GameObject("S00 Whitewater prologue button",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            prologueObject.transform.SetParent(canvas.transform, false);
            prologueRect = (RectTransform)prologueObject.transform;
            prologueRect.anchorMin = prologueRect.anchorMax = new Vector2(0.5f, 0.5f);
            prologueRect.sizeDelta = new Vector2(254f, 36f);
            prologueObject.GetComponent<Image>().color = new Color(0.15f, 0.24f, 0.30f);
            prologueButton = prologueObject.GetComponent<Button>();
            prologueButton.onClick.AddListener(OpenPrelude);
            var prologueLabel = EchoWellView.AddLabel(prologueRect,
                RpgUiLocalization.Get("entry.whitewater_prologue"), 17,
                new Color(0.98f, 0.80f, 0.52f), Vector2.zero, new Vector2(242f, 33f));
            // The compact 220px button must fit both authored languages;
            // UGUI shrinks the glyphs only when needed, never the hit target.
            prologueLabel.resizeTextForBestFit = true;
            prologueLabel.resizeTextMinSize = 12;
            prologueLabel.resizeTextMaxSize = 17;
            saveCheckpointButton = NewCheckpointButton(canvas.transform,
                "Save ORK checkpoint button", out saveCheckpointRect, out saveCheckpointText);
            loadCheckpointButton = NewCheckpointButton(canvas.transform,
                "Load ORK checkpoint button", out loadCheckpointRect, out loadCheckpointText);
            saveCheckpointButton.onClick.AddListener(SaveCheckpoint);
            loadCheckpointButton.onClick.AddListener(LoadCheckpoint);
            DressTitleScreen(canvas.transform);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 24;
            titleText.resizeTextMaxSize = 60;
            footerText.resizeTextForBestFit = true;
            footerText.resizeTextMinSize = 11;
            footerText.resizeTextMaxSize = 15;
            outcomeText.resizeTextForBestFit = true;
            outcomeText.resizeTextMinSize = 13;
            outcomeText.resizeTextMaxSize = 17;
            englishFont = titleText.font;
            RefreshLocalizedPresentation();
            LayoutForViewportAspect((float)Screen.width / Mathf.Max(Screen.height, 1));
        }

        private void OnEnable()
        {
            RpgUiLocalization.Changed += RefreshLocalizedPresentation;
            if (!liveEntrances.Contains(this))
                liveEntrances.Add(this);
            // Refresh immediately when this screen is shown again.
            nextOutcomeRefreshAt = 0f;
        }

        private void OnDisable()
        {
            RpgUiLocalization.Changed -= RefreshLocalizedPresentation;
            liveEntrances.Remove(this);
        }

        private void RefreshLocalizedPresentation()
        {
            if (titleText == null)
                return;
            // Keep the return screen in the same authored StringTables as
            // EchoWell's UGUI controls. ORK and Makinom remain authoritative.
            Font font = RpgUiLocalization.PresentationFont(englishFont);
            titleText.font = footerText.font = outcomeText.font = font;
            titleText.text = RpgUiLocalization.Get("entry.title");
            if (subtitleText != null)
            {
                subtitleText.font = font;
                subtitleText.text = RpgUiLocalization.Get("entry.subtitle");
            }
            footerText.text = RpgUiLocalization.Get("entry.footer");
            RefreshReturnOutcome(true);
            RefreshSfxText();
            languageText.font = font;
            languageText.text = RpgUiLocalization.Get("action.language");
            RefreshPreludeProgress(true);
            RefreshCheckpointControls();
        }

        // S00 only records what the player ACTUALLY reached in Makinom.
        // The prologue button always starts from the opening; when a prior
        // visit exists it must say Replay, never falsely promise Resume.
        public static string PreludeProgressKey(bool evacueeSafe,
            bool secondBellHeard, bool cableHeld, bool thirdBellHeard = false)
        {
            // This flag is earned only from the real S00 ORK victory callback.
            // Earlier scene exits may only advertise what the player reached.
            if (thirdBellHeard)
                return "entry.whitewater_replay_third_bell";
            if (cableHeld)
                return "entry.whitewater_replay_cable";
            if (secondBellHeard)
                return "entry.whitewater_replay_bell";
            if (evacueeSafe)
                return "entry.whitewater_replay_evacuee";
            return "entry.whitewater_prologue";
        }

        private void RefreshPreludeProgress(bool force = false)
        {
            if (prologueButton == null)
                return;
            var state = Maki.Initialized ? Maki.Game?.Variables : null;
            string key = PreludeProgressKey(
                state != null && state.GetInt(WhitewaterPrelude.EvacueeEscortedKey) != 0,
                state != null && state.GetInt(WhitewaterPrelude.SecondBellKey) != 0,
                state != null && state.GetInt(WhitewaterPrelude.CableHoldKey) != 0,
                state != null && state.GetInt(WhitewaterPrelude.ThirdBellKey) != 0);
            if (!force && key == shownPreludeProgressKey)
                return;
            Text label = prologueButton.GetComponentInChildren<Text>();
            if (label == null)
                return;
            shownPreludeProgressKey = key;
            label.font = RpgUiLocalization.PresentationFont(englishFont);
            label.text = RpgUiLocalization.Get(key);
        }

        // Developer-facing label for the Entry/Interact binding (entry.action
        // with the effective remapped keys). Never shown on the title, which
        // has no trial shortcut; retained for tooling and binding regressions.
        public static string EntryActionPromptForCurrentBindings()
        {
            string authored = RpgUiLocalization.Get("entry.action");
            int end = authored.IndexOf(']');
            if (authored.Length == 0 || authored[0] != '[' || end < 0)
                return authored;

            string keyboard = RpgInputAdapter.EntryKeyboardShortcutLabel();
            var entry = Resources.Load<InputActionAsset>("Input/RpgControls")
                ?.FindActionMap("Entry", false)?.FindAction("Interact", false);
            string gamepad = string.Empty;
            if (entry != null)
            {
                for (int i = 0; i < entry.bindings.Count; i++)
                {
                    var binding = entry.bindings[i];
                    if (binding.isComposite || binding.isPartOfComposite ||
                        string.IsNullOrEmpty(binding.effectivePath) ||
                        !binding.effectivePath.StartsWith("<Gamepad>/",
                            System.StringComparison.OrdinalIgnoreCase))
                        continue;
                    // Retain the authored default A; display remapped buttons
                    // using the real Input System binding rather than Pad A.
                    gamepad = string.Equals(binding.effectivePath,
                        "<Gamepad>/buttonSouth",
                        System.StringComparison.OrdinalIgnoreCase)
                        ? "A" : entry.GetBindingDisplayString(i);
                    break;
                }
            }

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            string padLabel = string.IsNullOrEmpty(gamepad) ? string.Empty :
                (chinese ? "手柄 " : "Pad ") + gamepad;
            string combined = !string.IsNullOrEmpty(keyboard) && !string.IsNullOrEmpty(padLabel)
                ? keyboard + (chinese ? "／" : " / ") + padLabel
                : !string.IsNullOrEmpty(keyboard) ? keyboard : padLabel;
            return string.IsNullOrEmpty(combined)
                ? authored.Substring(end + 1).TrimStart()
                : "[" + combined + "]" + authored.Substring(end + 1);
        }

        // Use the actual UGUI navigation graph for D-pad and keyboard arrows:
        // Language row (top) -> Begin the story (menu) -> Sound (bottom),
        // wrapping at the ends; Left/Right walk the top utility row. Every
        // target is an available title button: disabled checkpoint entries
        // are skipped rather than silently gaining focus. Automatic spatial
        // navigation could skip the small settings controls on narrow layouts.
        private void ConfigureEntrySettingsNavigation(bool ultrawide)
        {
            var save = Focusable(saveCheckpointButton) ? saveCheckpointButton : null;
            var load = Focusable(loadCheckpointButton) ? loadCheckpointButton : null;
            if (ultrawide)
            {
                // Match the two-column layout: story on the left, language,
                // sound and checkpoint pair on the right. Keep an immediate
                // return to the story even when checkpoint buttons are disabled.
                prologueButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnRight = sfxButton
                };
                languageButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = prologueButton,
                    selectOnDown = sfxButton
                };
                sfxButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = prologueButton,
                    selectOnUp = languageButton,
                    selectOnDown = save ?? load
                };
                saveCheckpointButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = prologueButton,
                    selectOnRight = load,
                    selectOnUp = sfxButton
                };
                loadCheckpointButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = save ?? prologueButton,
                    selectOnUp = sfxButton
                };
                return;
            }

            prologueButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = languageButton,
                selectOnDown = sfxButton
            };
            sfxButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = prologueButton,
                selectOnDown = languageButton
            };
            languageButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = sfxButton,
                selectOnDown = prologueButton,
                selectOnLeft = save ?? load,
                selectOnRight = load ?? save
            };
            saveCheckpointButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = load ?? languageButton,
                selectOnRight = languageButton,
                selectOnUp = sfxButton,
                selectOnDown = prologueButton
            };
            loadCheckpointButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = languageButton,
                selectOnRight = save ?? languageButton,
                selectOnUp = sfxButton,
                selectOnDown = prologueButton
            };
            // DressTitleScreen gives every title button the same brass
            // ColorTint selection, so focus is visible on each target.
        }


        private static bool Focusable(Button button) =>
            button != null && button.IsActive() && button.IsInteractable();

        private void SetCheckpointAvailability(bool canSave, bool canLoad)
        {
            // uGUI clears a currently selected button when it is disabled,
            // so remember the exact selection before touching interactability.
            var events = EventSystem.current;
            GameObject selected = events == null ? null : events.currentSelectedGameObject;
            bool retiringSave = !canSave && selected == saveCheckpointButton.gameObject;
            bool retiringLoad = !canLoad && selected == loadCheckpointButton.gameObject;
            bool changed = saveCheckpointButton.interactable != canSave ||
                loadCheckpointButton.interactable != canLoad;
            saveCheckpointButton.interactable = canSave;
            loadCheckpointButton.interactable = canLoad;
            if (changed)
                ConfigureEntrySettingsNavigation(layoutAspect >= 2.55f);

            if ((!retiringSave && !retiringLoad) || !IsTitleMenuVisible ||
                events == null || events != EventSystem.current || events.alreadySelecting ||
                (events.currentSelectedGameObject != null && events.currentSelectedGameObject != selected))
                return;

            Button fallback = retiringLoad && Focusable(saveCheckpointButton) ? saveCheckpointButton : prologueButton;
            if (Focusable(fallback))
                events.SetSelectedGameObject(fallback.gameObject);
        }

        private bool CheckpointReady =>
            entryCanvas != null && entryCanvas.isActiveAndEnabled && trialLoad == null &&
            currentPrelude == null && currentMemorial == null &&
            lastOpeningExitFrame != Time.frameCount &&
            SceneManager.GetActiveScene().name == BootstrapSceneName &&
            Maki.Initialized && ORK.Initialized && Maki.Game?.Variables != null;

        private static Button NewCheckpointButton(Transform parent, string name,
            out RectTransform rect, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(168f, 36f);
            go.GetComponent<Image>().color = new Color(0.15f, 0.24f, 0.30f);
            label = EchoWellView.AddLabel(rect, "", 15,
                new Color(0.85f, 0.92f, 0.94f), Vector2.zero, new Vector2(132f, 30f));
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = 15;
            return go.GetComponent<Button>();
        }

        private void RefreshCheckpointControls()
        {
            if (saveCheckpointButton == null)
                return;
            bool ready = CheckpointReady && !checkpointLoading;
            bool exists = false;
            if (ready)
            {
                try { exists = Maki.SaveGame.FileExists(0); }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("ORK checkpoint unavailable: " + ex.Message);
                    ready = false;
                }
            }
            SetCheckpointAvailability(ready, ready && exists);
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            var font = RpgUiLocalization.PresentationFont(englishFont);
            saveCheckpointText.font = loadCheckpointText.font = font;
            saveCheckpointText.text = !ready ? (zh ? "存档暂不可用" : "Save unavailable")
                : confirmCheckpointOverwrite && exists ? (zh ? "确认覆盖存档" : "Confirm overwrite")
                : checkpointSaved && exists ? (zh ? "已存档" : "Checkpoint saved")
                : (zh ? "保存检查点" : "Save checkpoint");
            loadCheckpointText.text = checkpointLoading ? (zh ? "正在读档" : "Loading checkpoint")
                : checkpointReadFailed ? (zh ? "无法读取存档" : "Could not read checkpoint")
                : !exists || !ready ? (zh ? "暂无存档" : "No saved checkpoint")
                : confirmCheckpointLoad ? (zh ? "确认读取存档" : "Confirm load")
                : (zh ? "读取检查点" : "Load checkpoint");
        }

        private void SaveCheckpoint()
        {
            if (!CheckpointReady || checkpointLoading)
                return;
            HideCheckpointSeal();
            var saves = Maki.SaveGame;
            try
            {
                bool exists = saves.FileExists(0);
                if (exists && !confirmCheckpointOverwrite)
                {
                    confirmCheckpointOverwrite = true;
                    confirmCheckpointLoad = false;
                    checkpointSaved = false;
                    RefreshCheckpointControls();
                    return;
                }
                saves.Save(0);
                confirmCheckpointOverwrite = confirmCheckpointLoad = false;
                checkpointReadFailed = false;
                // A file entry alone is not enough to announce a usable
                // checkpoint. Run the same read-back guard as the Load button.
                checkpointSaved = saves.FileExists(0) && CanReadCheckpoint(saves.LoadFile(0));
            }
            catch (System.Exception ex)
            {
                confirmCheckpointOverwrite = checkpointSaved = false;
                Debug.LogError("ORK checkpoint save failed: " + ex);
            }
            RefreshCheckpointControls();
            if (checkpointSaved)
                RpgSaveSealToastDirector.Instance?.ShowToast(SaveSealKind.Saved);
        }

        private static void HideCheckpointSeal()
        {
            var toast = RpgSaveSealToastDirector.Instance;
            if (toast != null && toast.CurrentKind == SaveSealKind.Saved)
                toast.HideToast();
        }

        private void LoadCheckpoint()
        {
            if (!CheckpointReady || checkpointLoading)
                return;
            HideCheckpointSeal();
            var saves = Maki.SaveGame;
            try
            {
                if (!saves.FileExists(0))
                    return;
                if (!confirmCheckpointLoad)
                {
                    confirmCheckpointLoad = true;
                    confirmCheckpointOverwrite = checkpointSaved = false;
                    checkpointReadFailed = false;
                    RefreshCheckpointControls();
                    return;
                }
                confirmCheckpointLoad = false;
                // ORK clears the live session before parsing in Load.
                // Check the file's required roots and scene before allowing that reset.
                if (!CanReadCheckpoint(saves.LoadFile(0)))
                    throw new System.IO.InvalidDataException("The checkpoint is incomplete or its scene is unavailable.");
                checkpointLoading = true;
                saves.GameLoaded += OnCheckpointLoaded;
                saves.Load(0);
                if (checkpointLoading && !saves.IsLoading)
                    throw new System.IO.IOException("The checkpoint disappeared before loading began.");
            }
            catch (System.Exception ex)
            {
                saves.GameLoaded -= OnCheckpointLoaded;
                checkpointLoading = false;
                checkpointReadFailed = true;
                Debug.LogWarning("ORK checkpoint could not be read. " + ex.Message);
            }
            RefreshCheckpointControls();
        }

        private static bool CanReadCheckpoint(DataObject data)
        {
            var ork = data?.GetFile("ORK");
            if (data?.GetFile("game") == null || ork?.GetFile("game") == null)
                return false;
            var settings = ORK.SaveGameSettings;
            if (settings.saveGroups && ork.GetFile("groups") == null)
                return false;
            string scene = settings.saveSceneName;
            if (settings.saveGroups && settings.saveGroupPosition)
                ork.Get("scenename", ref scene);
            return !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);
        }

        private void OnCheckpointLoaded()
        {
            Maki.SaveGame.GameLoaded -= OnCheckpointLoaded;
            checkpointLoading = false;
            checkpointReadFailed = false;
            confirmCheckpointOverwrite = confirmCheckpointLoad = checkpointSaved = false;
            RefreshReturnOutcome(true);
            RefreshPreludeProgress(true);
            RefreshCheckpointControls();
        }

        private void OnDestroy()
        {
            RpgTitleScreenAtmosphereDirector.Instance?.HideAtmosphere();
            HideCheckpointSeal();
            if (checkpointLoading && Maki.Initialized)
                Maki.SaveGame.GameLoaded -= OnCheckpointLoaded;
        }

        private void ToggleSfx()
        {
            // Missing or malformed audio configuration is visible in the
            // console, but must not crash the entry menu or change the saved
            // mute choice without a successful mixer operation.
            if (RpgAudioBus.ToggleMuted())
                RefreshSfxText();
        }

        private void RefreshSfxText()
        {
            if (sfxText == null)
                return;
            sfxText.font = RpgUiLocalization.PresentationFont(englishFont);
            sfxText.text = RpgUiLocalization.Get(
                RpgAudioBus.IsMuted ? "entry.sfx_unmute" : "entry.sfx_mute");
        }

        private void Start()
        {
            // A real selection allows the standard UI Submit mapping (Enter / pad A)
            // without inventing a parallel focus/navigation implementation.
            // "Begin the story" is the title's default focus.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(prologueButton.gameObject);
            RefreshReturnOutcome();
        }

        // Responsive scene-local UGUI layout; no new scene or parallel input stack.
        // Widths below are canvas units, with CanvasScaler handling screen pixels.
        public void LayoutForViewportAspect(float aspect)
        {
            layoutAspect = Mathf.Max(0.1f, aspect);
            bool compact = layoutAspect <= 1.25f;
            bool narrowPortrait = layoutAspect <= 0.60f;
            bool ultrawide = layoutAspect >= 2.55f;
            // The 960-wide reference fits 320 pixels at one-third scale. On
            // tall screens expand the menu itself into unused space, without
            // changing the harbor picture or the shared canvas policy.
            titleControlScale = Mathf.Lerp(1f, 1.8f, Mathf.InverseLerp(1f, 0.5f, layoutAspect));
            // One centred title-screen column: utility row on top, the game
            // title, the menu panel (begin the story), the control hint, the
            // return summary and the sound setting.
            float column = compact ? 310f : 460f;
            // Squeeze the column vertically only if the logical height ever
            // drops below the reference (the shared Expand fit keeps 540).
            float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(layoutAspect).y;
            float k = compact ? 1f : Mathf.Min(1f, (halfHeight - 8f) / 262f);
            if (k > 0.99f)
                k = 1f;
            // The utility row stays small and quiet at the top edge.
            Place(languageRect, 0f, compact ? 230f : 232f * k, compact ? 150f : 128f, compact ? 32f : 28f);
            Place(saveCheckpointRect, compact ? -160f : -150f, compact ? 230f : 232f * k, compact ? 144f : 156f, compact ? 32f : 28f);
            Place(loadCheckpointRect, compact ? 160f : 150f, compact ? 230f : 232f * k, compact ? 144f : 156f, compact ? 32f : 28f);
            Place(titleText.rectTransform, 0f, compact ? 165f : 152f * k, compact ? 340f : 560f, compact ? 54f : 72f);
            titleText.fontSize = compact ? 38 : 58;
            titleText.resizeTextMaxSize = titleText.fontSize;
            Place(subtitleText.rectTransform, 0f, compact ? 130f : 104f * k, compact ? 340f : 560f, 24f);
            Place(titleRule.rectTransform, 0f, compact ? 113f : 88f * k, compact ? 220f : 300f, 2f);
            Place(menuPanel.rectTransform, 0f, compact ? 21f : 16f * k, column + 34f, 84f);
            Place(prologueRect, 0f, compact ? 21f : 16f * k, column, 52f);
            var prologueLabel = prologueButton.GetComponentInChildren<Text>();
            if (prologueLabel != null)
            {
                prologueLabel.rectTransform.sizeDelta = new Vector2(column - 20f, narrowPortrait ? 28f : 46f);
                // On narrow Player surfaces the small brass text blends into
                // the focused brass fill. Keep that focus treatment and make
                // only the foreground label larger and brighter.
                prologueLabel.fontSize = narrowPortrait ? 20 : 17;
                prologueLabel.resizeTextMinSize = narrowPortrait ? 15 : 12;
                prologueLabel.resizeTextMaxSize = narrowPortrait ? 21 : 17;
                prologueLabel.color = narrowPortrait ? new Color(0.99f, 0.95f, 0.84f, 1f) : Brass;
            }
            Place(footerText.rectTransform, 0f, compact ? -75f : -95f * k, compact ? 320f : 460f, 30f);
            footerText.fontSize = narrowPortrait ? 18 : compact ? 12 : 14;
            // The return summary sits BETWEEN the footer and the settings row.
            Place(outcomeText.rectTransform, 0f, compact ? -148f : -168f * k, compact ? 350f : 600f, compact ? 102f : 100f * k);
            outcomeText.fontSize = compact ? 15 : 17;
            Place(sfxRect, 0f, compact ? -230f : -240f * k, compact ? 220f : 240f, compact ? 38f : 32f);
            sfxText.rectTransform.sizeDelta =
                new Vector2(compact ? 210f : 230f, compact ? 34f : 28f);
            sfxText.resizeTextForBestFit = true;
            languageText.rectTransform.sizeDelta = compact ? new Vector2(140f, 30f) : new Vector2(120f, 26f);
            saveCheckpointText.rectTransform.sizeDelta = loadCheckpointText.rectTransform.sizeDelta =
                compact ? new Vector2(132f, 30f) : new Vector2(144f, 26f);
            if (narrowPortrait)
            {
                // Leave a separate row for the checkpoint pair so even a
                // disabled slot can be read at the actual Player resolution.
                Place(languageRect, 0f, 269f, 176f, 40f);
                Place(saveCheckpointRect, -122f, 219f, 216f, 38f);
                Place(loadCheckpointRect, 122f, 219f, 216f, 38f);
                Place(footerText.rectTransform, 0f, -66f, 428f, 52f);
                Place(sfxRect, 0f, -230f, 228f, 42f);
                languageText.rectTransform.sizeDelta = new Vector2(164f, 34f);
                saveCheckpointText.rectTransform.sizeDelta = loadCheckpointText.rectTransform.sizeDelta =
                    new Vector2(198f, 34f);
                sfxText.rectTransform.sizeDelta = new Vector2(212f, 36f);
            }
            ApplyUtilityTextLegibility(narrowPortrait);
            menuPanel.gameObject.SetActive(!ultrawide);
            titleRule.gameObject.SetActive(!ultrawide);

            // Very wide screens (32:9 and up) get two clear columns: the
            // title and the story left, the settings right.
            if (ultrawide)
            {
                Place(titleText.rectTransform, -270f, 115f, 520f, 50f);
                Place(subtitleText.rectTransform, -270f, 66f, 520f, 24f);
                Place(prologueRect, -270f, 20f, 460f, 52f);
                Place(footerText.rectTransform, -270f, -30f, 440f, 30f);
                Place(outcomeText.rectTransform, -270f, -100f, 500f, 64f);

                Place(languageRect, 300f, 66f, 168f, 32f);
                Place(sfxRect, 300f, 12f, 280f, 38f);
                Place(saveCheckpointRect, 205f, -42f, 168f, 32f);
                Place(loadCheckpointRect, 405f, -42f, 168f, 32f);
            }

            ConfigureEntrySettingsNavigation(ultrawide);
        }

        private void ApplyUtilityTextLegibility(bool narrowPortrait)
        {
            Color utilityInk = narrowPortrait
                ? new Color(0.96f, 0.94f, 0.88f, 1f)
                : new Color(0.80f, 0.78f, 0.72f, 1f);
            languageText.color = saveCheckpointText.color = loadCheckpointText.color = sfxText.color = utilityInk;
            languageText.fontSize = narrowPortrait ? 21 : 16;

            saveCheckpointText.resizeTextMinSize = loadCheckpointText.resizeTextMinSize = narrowPortrait ? 17 : 11;
            saveCheckpointText.resizeTextMaxSize = loadCheckpointText.resizeTextMaxSize = narrowPortrait ? 21 : 15;
            sfxText.resizeTextMinSize = narrowPortrait ? 17 : 11;
            sfxText.resizeTextMaxSize = narrowPortrait ? 21 : 16;

            // The hint may wrap to two lines on a tall screen, but scaling
            // it down must not make it disappear into the harbor backdrop.
            footerText.resizeTextMinSize = narrowPortrait ? 16 : 11;
            footerText.resizeTextMaxSize = narrowPortrait ? 20 : 15;
            footerText.color = narrowPortrait
                ? new Color(0.92f, 0.94f, 0.89f, 1f)
                : new Color(0.62f, 0.66f, 0.66f, 1f);
        }

        private void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y) * titleControlScale;
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = new Vector3(titleControlScale, titleControlScale, 1f);
        }

        // ------------------------------------------------------ title screen
        // A night-harbor backdrop, a brass title over a thin rule, one dark
        // bordered menu panel, and every button in the same dark style with
        // a brass glow on the focused one (keyboard, pad and mouse alike).

        private Text subtitleText;
        private Image titleRule;
        private Image menuPanel;
        private static readonly Color Brass = new Color(0.94f, 0.78f, 0.48f, 1f);
        private static readonly Color PanelBorder = new Color(0.66f, 0.55f, 0.36f, 0.95f);
        private static readonly Color QuietBorder = new Color(0.66f, 0.55f, 0.36f, 0.40f);

        private void DressTitleScreen(Transform canvas)
        {
            // A night over Linchao harbor: stars and moon, the far shore with
            // its bell tower, the broken posts of the last bridge, fog on the
            // horizon and Han Qiao's boat under its lantern (animated).
            RectTransform backdrop = RpgTitleBackdrop.Build(canvas, RpgPixelArtManifest.LoadDefault());
            backdrop.SetAsFirstSibling();

            menuPanel = NewPlainImage(canvas, "EchoWell entry menu panel", new Color(0.03f, 0.045f, 0.065f, 0.86f));
            menuPanel.gameObject.AddComponent<Outline>().effectColor = PanelBorder;
            menuPanel.transform.SetSiblingIndex(backdrop.GetSiblingIndex() + 1);
            titleRule = NewPlainImage(canvas, "EchoWell entry title rule", PanelBorder);

            titleText.color = Brass;
            // A hard pixel drop shadow keeps the title crisp over the sky.
            var titleShadow = titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.95f);
            titleShadow.effectDistance = new Vector2(3f, -3f);
            subtitleText = EchoWellView.AddLabel(canvas, "", 15, new Color(0.74f, 0.72f, 0.66f, 1f),
                Vector2.zero, new Vector2(560f, 24f));
            subtitleText.gameObject.name = "EchoWell entry subtitle";
            subtitleText.raycastTarget = false;
            footerText.color = new Color(0.62f, 0.66f, 0.66f, 1f);
            outcomeText.color = new Color(0.66f, 0.86f, 0.74f, 1f);

            // The story button is the menu; sound, language and the
            // checkpoint pair are quieter utilities: a translucent fill,
            // a dim border and smaller, dimmer text.
            ColorBlock tint = MenuTint();
            ColorBlock quiet = QuietTint();
            foreach (Button button in new[]
                     {
                         prologueButton, sfxButton, languageButton,
                         saveCheckpointButton, loadCheckpointButton,
                     })
            {
                bool primary = button == prologueButton;
                var image = button.GetComponent<Image>();
                image.color = Color.white;
                button.targetGraphic = image;
                button.transition = Selectable.Transition.ColorTint;
                button.colors = primary ? tint : quiet;
                Outline border = button.GetComponent<Outline>();
                if (border == null)
                    border = button.gameObject.AddComponent<Outline>();
                border.effectColor = primary ? PanelBorder : QuietBorder;
                border.effectDistance = new Vector2(1f, -1f);
            }
            foreach (Text label in new[] { sfxText, languageText, saveCheckpointText, loadCheckpointText })
                if (label != null)
                    label.color = new Color(0.80f, 0.78f, 0.72f, 1f);
            Text prologueLabel = prologueButton.GetComponentInChildren<Text>();
            if (prologueLabel != null)
                prologueLabel.color = Brass;
        }

        // Dark buttons that glow brass when focused: the tint multiplies a
        // white image, so the dark normal colour and the brass glow are both
        // visible (a dark image would swallow the glow).
        private static ColorBlock MenuTint()
        {
            ColorBlock tint = ColorBlock.defaultColorBlock;
            tint.normalColor = new Color(0.09f, 0.12f, 0.15f, 0.96f);
            tint.highlightedColor = new Color(0.30f, 0.24f, 0.14f, 1f);
            tint.selectedColor = new Color(0.42f, 0.32f, 0.16f, 1f);
            tint.pressedColor = new Color(0.56f, 0.42f, 0.20f, 1f);
            tint.disabledColor = new Color(0.07f, 0.08f, 0.09f, 0.6f);
            tint.colorMultiplier = 1f;
            tint.fadeDuration = 0.08f;
            return tint;
        }

        // Utilities sit over the night sky: see-through until focused, then
        // the same brass glow as the menu so focus is never ambiguous.
        private static ColorBlock QuietTint()
        {
            ColorBlock tint = MenuTint();
            tint.normalColor = new Color(0.05f, 0.07f, 0.09f, 0.62f);
            tint.highlightedColor = new Color(0.24f, 0.19f, 0.11f, 0.92f);
            return tint;
        }

        private static Image NewPlainImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            return image;
        }

        private void RefreshTitleAtmosphere()
        {
            var atmosphere = RpgTitleScreenAtmosphereDirector.Instance;
            if (atmosphere == null)
                return;

            bool titleVisible = IsTitleMenuVisible;
            if (titleVisible && !atmosphere.IsAtmosphereActive)
            {
                atmosphere.SetAtmosphereMood(TitleAtmosphereMood.HarborDusk, Screen.width, Screen.height);
            }
            else if (!titleVisible && atmosphere.IsAtmosphereActive)
            {
                atmosphere.HideAtmosphere();
            }
        }

        private void Update()
        {
            RefreshTitleAtmosphere();
            // Keep ownership of the story objects without polling the hidden Entry UI.
            if (currentPrelude != null || currentMemorial != null)
                return;

            // ORK can create or reactivate its own EventSystem after this
            // component's Awake. While Entry is visible, restore the single
            // New Input System UI owner and keep navigation/Submit enabled.
            if (entryCanvas != null && entryCanvas.isActiveAndEnabled)
            {
                EventSystem current = EventSystem.current;
                if (current == null ||
                    current.GetComponent<InputSystemUIInputModule>() == null ||
                    !current.sendNavigationEvents)
                    RpgInputAdapter.EnsureEventSystem(transform);
            }

            // Makinom lacks a public outcome/marker change notification.
            // Poll its authoritative state at a bounded UI cadence.
            if (Time.unscaledTime >= nextOutcomeRefreshAt)
            {
                RefreshReturnOutcome();
                RefreshPreludeProgress();
                RefreshCheckpointControls();
                nextOutcomeRefreshAt = Time.unscaledTime + OutcomeRefreshInterval;
            }
            float aspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
            if (!Mathf.Approximately(aspect, layoutAspect))
                LayoutForViewportAspect(aspect);

            // The title has no trial shortcut: F2 and Pad A (Entry/Interact)
            // are not read here. Pad A only reaches the focused UGUI button.
        }

        public void OpenPrelude()
        {
            if (checkpointLoading || currentPrelude != null || currentMemorial != null || trialLoad != null ||
                lastOpeningExitFrame == Time.frameCount)
                return;
            // Confirmation applies to this visit to the entry screen.
            HideCheckpointSeal();
            confirmCheckpointOverwrite = confirmCheckpointLoad = checkpointSaved = checkpointReadFailed = false;
            // Disable the whole menu to prevent hidden Selectables from
            // retaining focus or intercepting pointer/gamepad Submit.
            entryCanvas.gameObject.SetActive(false);
            RpgTitleScreenAtmosphereDirector.Instance?.HideAtmosphere();
            var scene = new GameObject("S00 Whitewater Bridge · playable opening");
            scene.transform.SetParent(transform, false);
            currentPrelude = scene.AddComponent<WhitewaterPrelude>();
            currentPrelude.Begin(() =>
            {
                // The M00 jump is earned by the actual S00 third bell. Leaving
                // early still returns to the normal entry screen.
                bool openMemorial = currentPrelude != null && currentPrelude.ThirdBellStarted;
                lastOpeningExitFrame = Time.frameCount;
                currentPrelude = null;
                if (openMemorial)
                {
                    var memorialObject = new GameObject("M00 Memorial Square · playable opening");
                    memorialObject.transform.SetParent(transform, false);
                    currentMemorial = memorialObject.AddComponent<M00MemorialSquare>();
                    currentMemorial.Begin(() =>
                    {
                        lastOpeningExitFrame = Time.frameCount;
                        currentMemorial = null;
                        entryCanvas.gameObject.SetActive(true);
                        if (EventSystem.current != null)
                            EventSystem.current.SetSelectedGameObject(prologueButton.gameObject);
                    });
                    return;
                }
                entryCanvas.gameObject.SetActive(true);
                RpgInputAdapter.SetEntryContext();
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(prologueButton.gameObject);
            });
        }

        public void RefreshReturnOutcome(bool force = false)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return;

            int result = variables.GetInt(EchoWellTrial.EntryOutcomeKey);
            bool outcomeRecorded = variables.GetInt(EchoWellTrial.EntryOutcomeRecordedKey) != 0;
            bool cartKitRecovered = result == 2 &&
                variables.GetInt(EchoWellTrial.EntryCartKitKey) != 0;
            bool safeRouteMarked = cartKitRecovered &&
                variables.GetInt(EchoWellTrial.EntrySafeRouteKey) != 0;
            int contacts = Mathf.Clamp(
                variables.GetInt(EchoWellTrial.EntryBeastContactsKey), 0, 999);
            bool rescueSettled = EchoWellOrkParty.RescueSettled;
            // Read the banked progress from the actual ORK player group.
            // The result screen may outlive a replay or scene transition:
            // never invent a duplicate UI experience balance.
            string rescuerExperience = rescueSettled ? ReadRescuerExperience() : string.Empty;
            if (!force && rescueSettled == shownRescueSettled &&
                rescuerExperience == shownRescuerExperience &&
                result == shownOutcome && outcomeRecorded == shownOutcomeRecorded &&
                cartKitRecovered == shownCartKitRecovered &&
                safeRouteMarked == shownSafeRouteMarked && contacts == shownBeastContacts)
                return;

            shownOutcome = result;
            shownRescueSettled = rescueSettled;
            shownRescuerExperience = rescuerExperience;
            shownOutcomeRecorded = outcomeRecorded;
            shownCartKitRecovered = cartKitRecovered;
            shownSafeRouteMarked = safeRouteMarked;
            shownBeastContacts = contacts;
            string encounterReport = contacts > 0
                ? string.Format(RpgUiLocalization.Get("entry.contacts"), contacts)
                : result > 0 ? RpgUiLocalization.Get("entry.clean_evasion") : "";
            outcomeText.text = result == 2
                ? RpgUiLocalization.Get("entry.safe_corrected") +
                    (cartKitRecovered ? RpgUiLocalization.Get("entry.kit_recovered") : "") +
                    (safeRouteMarked ? RpgUiLocalization.Get("entry.route_posted") : "") +
                    encounterReport
                : result == 1 ? RpgUiLocalization.Get("entry.safe_pending") +
                    encounterReport
                : contacts > 0 || outcomeRecorded
                    ? string.Format(RpgUiLocalization.Get("entry.withdrawn"), contacts)
                    : "";
            if (rescueSettled)
            {
                outcomeText.text += (outcomeText.text.Length > 0 ? "\n" : "") +
                    string.Format(RpgUiLocalization.Get("entry.rescue_experience"),
                        EchoWellOrkParty.RescueExperience);
                if (rescuerExperience.Length > 0)
                    outcomeText.text += "\n" + rescuerExperience;
            }
        }

        private static string ReadRescuerExperience()
        {
            if (!ORK.Initialized || ORK.Game?.PlayerHandler == null)
                return string.Empty;
            Group group = ORK.Game.PlayerHandler.GetGroup(0);
            var members = group?.GetGroup();
            if (members == null || members.Count != 3)
                return string.Empty;

            var amount = new string[members.Count];
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] == null)
                    return string.Empty;
                amount[i] = members[i].Status[EchoWellOrkParty.ExperienceStatus].GetValue()
                    .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            }
            // "Rescuer" is already authored in the single saved EN/zh UI
            // StringTables. Numbers come directly from ORK, not an extra
            // wallet, Makinom flag, or PlayerPrefs shadow-save.
            return RpgUiLocalization.Get("battle.rescuer") +
                " 1-3: " + string.Join(" / ", amount);
        }

        // Developer / CI entry into the EchoWell role encounter (the former
        // title "Enter the trial" button). Not reachable from any title
        // control or shortcut; see DevTrialEntryEnabled.
        public AsyncOperation OpenDevTrial()
        {
            if (!DevTrialEntryEnabled || checkpointLoading || trialLoad != null ||
                currentPrelude != null || currentMemorial != null ||
                lastOpeningExitFrame == Time.frameCount)
                return trialLoad;
            RoleEncounterRequested = true;
            AsyncOperation load = OpenTrial();
            if (load == null)
                RoleEncounterRequested = false;
            return load;
        }

        // Developer / CI entry into the original movement/formation prototype
        // (fixed formation is chosen in code: OrkPartyBridge.SetPreferredFixedFormation).
        public AsyncOperation OpenTrial()
        {
            if (!DevTrialEntryEnabled || checkpointLoading || trialLoad != null ||
                currentPrelude != null || currentMemorial != null ||
                lastOpeningExitFrame == Time.frameCount)
                return trialLoad;
            // The scene transition is committed. Disable the title buttons on
            // the same frame, before the async scene unload, so extra
            // Submit/clicks cannot change preferences or open the story.
            sfxButton.interactable = false;
            languageButton.interactable = false;
            prologueButton.interactable = false;
            saveCheckpointButton.interactable = false;
            loadCheckpointButton.interactable = false;
            RpgTitleScreenAtmosphereDirector.Instance?.HideAtmosphere();
            trialLoad = SceneManager.LoadSceneAsync(SceneName);
            return trialLoad;
        }
    }
}
