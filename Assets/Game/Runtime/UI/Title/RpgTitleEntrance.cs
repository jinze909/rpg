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
        public const string BootstrapSceneName = "Bootstrap";

        // The title offers only the story and ordinary settings. Developer
        // sandboxes live outside it and may only use the type-neutral hooks
        // below (LeaveForScene, ReturnSummarySource); F2 / Pad A never open
        // anything from here.

        // Optional extra summary shown under the footer, supplied by a
        // developer tool (its last exit). Unset in player sessions, where the
        // line stays empty. Not reset with the title's own static state.
        internal static Func<string> ReturnSummarySource { get; set; }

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
            startOverGranted = false;
            fileContinuePending = fileContinueLoaded = false;
            fileContinueIdleSince = -1f;
        }

        // ---------------------------------------------------- autosave
        // TITLE-CONTINUE-001: Makinom/ORK write their own AUTO slot when the
        // story's resume point advances and when a story returns to the
        // title (ReturnStoryAutosave decides). Static where a save load
        // reloads Bootstrap and with it this title.

        // The player confirmed "Start over": a later autosave may replace a
        // further-along file. Cleared whenever a file is loaded.
        private static bool startOverGranted;
        // Continue at boot loads a file through Maki.SaveGame.Load; once
        // Makinom raises GameLoaded the (possibly rebuilt) title resumes it.
        private static bool fileContinuePending, fileContinueLoaded;
        private static float fileContinueIdleSince = -1f;
        internal const float ContinueIdleGraceSeconds = 1.0f;
        private const float AutosaveCheckInterval = 0.20f;
        private float nextAutosaveCheckAt;
        private bool autosaveDeferred;
        private ReturnStoryProgress lastAutosaved = ReturnStoryProgress.None;
        private bool savedFilesRead;
        private ReturnStorySavedFile savedAutosave = ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot);
        private ReturnStorySavedFile savedCheckpoint = ReturnStorySavedFile.Missing(ReturnStoryAutosave.CheckpointSlot);

        /// <summary>The save file Continue would load while nothing is in memory.</summary>
        public ReturnStorySavedFile ContinueFile =>
            ReturnStoryAutosave.ChooseContinueFile(savedAutosave, savedCheckpoint);
        /// <summary>The last autosave decision, for tests and logs.</summary>
        public ReturnStoryAutosaveDecision LastAutosaveDecision { get; private set; } =
            ReturnStoryAutosaveDecision.NoResumePoint;

        private bool EntryMenuOnScreen =>
            entryCanvas != null && entryCanvas.isActiveAndEnabled && currentPrelude == null &&
            currentMemorial == null && currentResume == null && sceneLoad == null;

        public bool IsTitleMenuVisible => EntryMenuOnScreen && !checkpointLoading && !fileContinuePending;

        public bool SceneLoadRequested => sceneLoad != null;
        internal AsyncOperation PendingSceneLoad => sceneLoad;

        // A committed single-mode load of another scene (developer tools only).
        private AsyncOperation sceneLoad;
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
        private float checkpointLoadIdleSince = -1f;
        private Canvas entryCanvas;
        private WhitewaterPrelude currentPrelude;
        private M00MemorialSquare currentMemorial;
        // The saved story picked up again by Continue (voyage home or the
        // post-M07 campaign entry). Facts stay in Makinom; this only owns
        // the running scene objects, like currentMemorial.
        private ReturnOpeningContinuation currentResume;
        // Continue exists only while the saved facts name a resume point;
        // otherwise the button is not created, so navigation cannot reach it.
        private Button continueButton;
        private RectTransform continueRect;
        private Text continueText;
        private ReturnStoryResumePoint offeredResume;
        // The offered save has finished the story; Continue reads as a look back.
        private bool offeredFinishedStory;
        // Begin the story over a resume point asks first (modal, built only
        // while shown).
        private GameObject startOverDialog;
        private RectTransform startOverCard;
        private Text startOverMessage, startOverConfirmText, startOverBackText;
        private Button startOverConfirmButton, startOverBackButton;
        // A UGUI Submit that closes S00 can be the same gamepad-A event
        // read by the entry menu on that frame. Do not treat it as a second
        // request to reopen the prologue or start a developer scene load.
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
        private string shownReturnSummary;

        public string ReturnSummaryText => outcomeText != null ? outcomeText.text : string.Empty;
        public bool MemorialSquareOpen => currentMemorial != null;
        public M00MemorialSquare CurrentMemorialSquare => currentMemorial;
        /// <summary>Where Continue would pick the story up (None hides Continue).</summary>
        public ReturnStoryResumePoint OfferedResumePoint => offeredResume;
        /// <summary>The Continue button while it is offered; null otherwise.</summary>
        public Button ContinueButton => continueButton;
        /// <summary>The story picked up by Continue while it runs; null otherwise.</summary>
        public ReturnOpeningContinuation CurrentResume => currentResume;
        public bool StartOverConfirmationOpen => startOverDialog != null;
        public Button StartOverConfirmButton => startOverConfirmButton;
        public Button StartOverBackButton => startOverBackButton;

        /// <summary>Logged once per process when the title menu first has focus.</summary>
        public const string TitleReadyMarker = "RPG_TITLE_READY";
        private static bool titleReadyLogged;

        private void Awake()
        {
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

            titleText = RpgUiLabels.AddLabel(canvas.transform, "ECHO WELL SIGNAL TRIAL", 32,
                new Color(0.86f, 0.93f, 0.97f), new Vector2(0f, 70f), new Vector2(520f, 48f));
            // Only this heading is eligible for the title crest; other labels keep their generic name.
            titleText.gameObject.name = "EchoWell entry title heading";

            // The title offers only the story and ordinary settings. A
            // developer sandbox has no button, prompt or shortcut here.
            footerText = RpgUiLabels.AddLabel(canvas.transform, "CLICK / ENTER / PAD A TO BEGIN", 15,
                new Color(0.65f, 0.78f, 0.83f), new Vector2(0f, -65f), new Vector2(440f, 28f));
            outcomeText = RpgUiLabels.AddLabel(canvas.transform, "", 17,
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
            sfxText = RpgUiLabels.AddLabel(sfxRect, "", 16,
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
            languageText = RpgUiLabels.AddLabel(languageRect, "", 16,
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
            prologueButton.onClick.AddListener(BeginStoryFromTitle);
            var prologueLabel = RpgUiLabels.AddLabel(prologueRect,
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
            RefreshContinueText();
            RefreshStartOverConfirmationText();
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
            var entry = Resources.Load<InputActionAsset>(RpgInputAdapter.ResourcePath)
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
            if (continueButton != null)
            {
                ConfigureContinueNavigation(ultrawide, save, load);
                return;
            }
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


        // Continue sits directly above Begin the story and is the story
        // column's first stop: Language -> Continue -> Begin -> Sound,
        // wrapping; on 32:9 the two story buttons share the left column and
        // every settings button returns left to Continue.
        private void ConfigureContinueNavigation(bool ultrawide, Button save, Button load)
        {
            if (ultrawide)
            {
                continueButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = prologueButton,
                    selectOnDown = prologueButton,
                    selectOnRight = languageButton
                };
                prologueButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = continueButton,
                    selectOnDown = continueButton,
                    selectOnRight = sfxButton
                };
                languageButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = continueButton,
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

            continueButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = languageButton,
                selectOnDown = prologueButton
            };
            prologueButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = continueButton,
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
                selectOnDown = continueButton,
                selectOnLeft = save ?? load,
                selectOnRight = load ?? save
            };
            saveCheckpointButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = load ?? languageButton,
                selectOnRight = languageButton,
                selectOnUp = sfxButton,
                selectOnDown = continueButton
            };
            loadCheckpointButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = languageButton,
                selectOnRight = save ?? languageButton,
                selectOnUp = sfxButton,
                selectOnDown = continueButton
            };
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

            // A manual read disables both checkpoint buttons but leaves
            // the settings on screen. Continue and modals still own focus
            // while they transition or await input.
            if ((!retiringSave && !retiringLoad) || !EntryMenuOnScreen || fileContinuePending ||
                startOverDialog != null || events == null || events != EventSystem.current || events.alreadySelecting ||
                (events.currentSelectedGameObject != null && events.currentSelectedGameObject != selected))
                return;

            Button fallback = retiringLoad && Focusable(saveCheckpointButton) ? saveCheckpointButton
                : checkpointLoading ? languageButton : DefaultStoryButton;
            if (Focusable(fallback))
                events.SetSelectedGameObject(fallback.gameObject);
        }

        private bool CheckpointReady => CheckpointSettled && lastOpeningExitFrame != Time.frameCount;

        // Everything CheckpointReady asks except the one-frame guard against a
        // Submit carried over from the story that just closed. That guard only
        // holds the buttons for a frame; it is no reason to tell the player
        // that saving is unavailable.
        private bool CheckpointSettled =>
            entryCanvas != null && entryCanvas.isActiveAndEnabled && sceneLoad == null &&
            currentPrelude == null && currentMemorial == null && currentResume == null &&
            !fileContinuePending && !SaveGameLoading &&
            SceneManager.GetActiveScene().name == BootstrapSceneName &&
            Maki.Initialized && ORK.Initialized && Maki.Game?.Variables != null;

        private Button NewCheckpointButton(Transform parent, string name,
            out RectTransform rect, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(168f, 36f);
            go.GetComponent<Image>().color = new Color(0.15f, 0.24f, 0.30f);
            label = RpgUiLabels.AddLabel(rect, "", 15,
                new Color(0.85f, 0.92f, 0.94f), Vector2.zero, new Vector2(132f, 30f));
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = 15;
            // Consent belongs to this visit to the button. A cancel or
            // focus change must take effect even within one input frame.
            var trigger = go.AddComponent<EventTrigger>();
            foreach (var id in new[] { EventTriggerType.Deselect, EventTriggerType.Cancel })
            {
                var entry = new EventTrigger.Entry { eventID = id };
                entry.callback.AddListener(CancelCheckpointConfirmation);
                trigger.triggers.Add(entry);
            }
            return go.GetComponent<Button>();
        }

        private void CancelCheckpointConfirmation(BaseEventData unused)
        {
            if (!confirmCheckpointOverwrite && !confirmCheckpointLoad)
                return;
            confirmCheckpointOverwrite = confirmCheckpointLoad = false;
            RefreshCheckpointControls();
        }

        private void RefreshCheckpointControls()
        {
            if (saveCheckpointButton == null)
                return;
            bool settled = CheckpointSettled && !checkpointLoading;
            bool exists = false;
            if (settled)
            {
                try { exists = Maki.SaveGame.FileExists(0); }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("ORK checkpoint unavailable: " + ex.Message);
                    settled = false;
                }
            }
            // In the frame a story closes the buttons wait; the labels already
            // read as they will a frame later (Update refreshes them then).
            bool ready = settled && lastOpeningExitFrame != Time.frameCount;
            SetCheckpointAvailability(ready, ready && exists);
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            var font = RpgUiLocalization.PresentationFont(englishFont);
            saveCheckpointText.font = loadCheckpointText.font = font;
            saveCheckpointText.text = !settled ? TitleCopy("ui.title.checkpoint.save_unavailable", zh)
                : confirmCheckpointOverwrite && exists ? TitleCopy("ui.title.checkpoint.confirm_overwrite", zh)
                : checkpointSaved && exists ? TitleCopy("ui.title.checkpoint.saved", zh)
                : TitleCopy("ui.title.checkpoint.save", zh);
            // A valid AUTO file is not the manual checkpoint. Keep the
            // unavailable manual control disabled, without saying there is no
            // saved progress just above a working Continue button.
            string unavailableCheckpointKey = settled && !exists && savedAutosave.CanContinue
                ? "ui.title.checkpoint.load"
                : "ui.title.checkpoint.none";
            loadCheckpointText.text = checkpointLoading ? TitleCopy("ui.title.checkpoint.loading", zh)
                : checkpointReadFailed ? TitleCopy("ui.title.checkpoint.read_failed", zh)
                : !exists || !settled ? TitleCopy(unavailableCheckpointKey, zh)
                : confirmCheckpointLoad ? TitleCopy("ui.title.checkpoint.confirm_load", zh)
                : TitleCopy("ui.title.checkpoint.load", zh);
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
                savedCheckpoint = ReadSavedFile(ReturnStoryAutosave.CheckpointSlot);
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

        // Story exits are safe points: write Makinom's AUTO slot (never the
        // player's manual slot 0), then read it back before announcing it.
        // Never asks and never prevents returning to the title; the same
        // rules as the in-story autosave keep older progress off a newer file.
        private void SaveCheckpointAfterStoryReturn()
        {
            checkpointSaved = false;
            checkpointReadFailed = false;
            confirmCheckpointOverwrite = confirmCheckpointLoad = false;
            bool saved = TryAutosave(storyReturned: true);
            RefreshCheckpointControls();
            if (saved)
                RpgSaveSealToastDirector.Instance?.ShowToast(SaveSealKind.Saved);
        }

        private static bool SaveGameLoading
        {
            get
            {
                try { return Maki.Initialized && Maki.SaveGame != null && Maki.SaveGame.IsLoading; }
                catch (Exception) { return false; }
            }
        }

        private static bool FrameworksReady =>
            Maki.Initialized && ORK.Initialized && Maki.Game?.Variables != null;

        private static Func<string, int> LiveFacts()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables == null ? (Func<string, int>)null : key => variables.GetInt(key);
        }

        private static ReturnStoryProgress LiveProgress() => ReturnStoryProgress.Read(LiveFacts());

        // Reads both save files' facts without applying them (cached; the
        // files only change through this title or a load).
        private void RefreshSavedFiles()
        {
            if (!FrameworksReady)
                return;
            savedFilesRead = true;
            savedAutosave = ReadSavedFile(ReturnStoryAutosave.Slot);
            savedCheckpoint = ReadSavedFile(ReturnStoryAutosave.CheckpointSlot);
        }

        private void EnsureSavedFilesRead()
        {
            if (!savedFilesRead)
                RefreshSavedFiles();
        }

        private static ReturnStorySavedFile ReadSavedFile(int slot)
        {
            try
            {
                var saves = Maki.SaveGame;
                if (slot < 0 && Maki.SaveGameSettings.autoSaveSlots <= 0)
                    return ReturnStorySavedFile.Missing(slot);
                if (!saves.FileExists(slot))
                    return ReturnStorySavedFile.Missing(slot);
                DataObject data = saves.LoadFile(slot);
                return ReturnStorySavedFile.Describe(slot, data, CanReadCheckpoint(data));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Saved story file " + slot + " could not be read: " + ex.Message);
                return ReturnStorySavedFile.Unreadable(slot);
            }
        }

        private bool StoryRunning => currentPrelude != null || currentMemorial != null || currentResume != null;

        // One autosave per advance of the resume point, while a story runs
        // (or while an earlier advance waits for a battle or load to end).
        private void PollStoryAutosave()
        {
            if ((!StoryRunning && !autosaveDeferred) || Time.unscaledTime < nextAutosaveCheckAt)
                return;
            nextAutosaveCheckAt = Time.unscaledTime + AutosaveCheckInterval;
            TryAutosave(storyReturned: false);
        }

        private bool TryAutosave(bool storyReturned)
        {
            if (!FrameworksReady)
                return false;
            ReturnStoryAutosaveDecision decision;
            ReturnStoryProgress current;
            try
            {
                current = LiveProgress();
                EnsureSavedFilesRead();
                decision = ReturnStoryAutosave.Decide(current, lastAutosaved, savedAutosave,
                    startOverGranted, storyReturned,
                    inBattle: ORK.Control != null && ORK.Control.InBattle,
                    loading: checkpointLoading || fileContinuePending || SaveGameLoading,
                    sceneLoading: sceneLoad != null ||
                        SceneManager.GetActiveScene().name != BootstrapSceneName);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Story autosave skipped: " + ex.Message);
                return false;
            }
            LastAutosaveDecision = decision;
            autosaveDeferred = decision == ReturnStoryAutosaveDecision.Defer;
            if (decision == ReturnStoryAutosaveDecision.NoResumePoint)
                lastAutosaved = ReturnStoryProgress.None;
            if (decision != ReturnStoryAutosaveDecision.Save)
                return false;

            HideCheckpointSeal();
            bool saved = false;
            try
            {
                var saves = Maki.SaveGame;
                saves.Save(ReturnStoryAutosave.Slot);
                savedAutosave = ReadSavedFile(ReturnStoryAutosave.Slot);
                saved = savedAutosave.Readable;
                if (saved)
                    lastAutosaved = current;
                Debug.Log("[Save] story autosave " + (saved ? "written" : "unreadable") + " at " + current);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Automatic ORK save failed: " + ex.Message);
            }
            return saved;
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
                checkpointLoadIdleSince = -1f;
                saves.GameLoaded += OnCheckpointLoaded;
                saves.Load(0);
                if (checkpointLoading && !saves.IsLoading)
                    throw new System.IO.IOException("The checkpoint disappeared before loading began.");
            }
            catch (System.Exception ex)
            {
                saves.GameLoaded -= OnCheckpointLoaded;
                checkpointLoading = false;
                checkpointLoadIdleSince = -1f;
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
            checkpointLoadIdleSince = -1f;
            checkpointReadFailed = false;
            confirmCheckpointOverwrite = confirmCheckpointLoad = checkpointSaved = false;
            // The manual checkpoint is now the live story: it does not grant
            // replacing a further-along autosave, and is not itself an advance.
            startOverGranted = false;
            lastAutosaved = LiveProgress();
            RefreshSavedFiles();
            RefreshReturnOutcome(true);
            RefreshPreludeProgress(true);
            RefreshCheckpointControls();
            // The loaded checkpoint may name a different resume point.
            RefreshContinueOffer();
        }

        // Makinom finished loading the file Continue chose. Bootstrap (and
        // this title) may have been rebuilt by the load, so only flag it; the
        // live title resumes on its next Update.
        private static void OnContinueFileLoaded()
        {
            if (Maki.Initialized)
                Maki.SaveGame.GameLoaded -= OnContinueFileLoaded;
            if (fileContinuePending)
                fileContinueLoaded = true;
        }

        // If the native loader is still active, don't unlock its controls
        // or start a second load. Only a continuously idle initialized
        // loader without a completion event can be recovered.
        internal static bool ContinueLoadLostItsCallback(float now, bool pending, bool loaded,
            bool nativeReady, bool nativeLoading, ref float idleSince)
        {
            if (!pending || loaded || !nativeReady || nativeLoading)
            {
                idleSince = -1f;
                return false;
            }

            if (idleSince < 0f || now < idleSince)
                idleSince = now;
            return now - idleSince >= ContinueIdleGraceSeconds;
        }

        private void RecoverSilentContinueFailure()
        {
            Maki.SaveGame.GameLoaded -= OnContinueFileLoaded;
            fileContinuePending = fileContinueLoaded = false;
            fileContinueIdleSince = -1f;
            checkpointLoading = false;
            checkpointReadFailed = true;
            RefreshSavedFiles();
            RefreshCheckpointControls();
            RefreshContinueOffer();
        }

        private void ResumeLoadedFile()
        {
            fileContinuePending = fileContinueLoaded = false;
            fileContinueIdleSince = -1f;
            checkpointLoading = false;
            startOverGranted = false;
            lastAutosaved = LiveProgress();
            RefreshSavedFiles();
            RefreshReturnOutcome(true);
            RefreshPreludeProgress(true);
            RefreshCheckpointControls();
            RefreshContinueOffer();
            if (ReturnStoryResume.Evaluate() == ReturnStoryResumePoint.None)
            {
                // The file read back without a resume point: stay on the title.
                checkpointReadFailed = true;
                RefreshCheckpointControls();
                return;
            }
            ContinueStory();
        }

        // Continue with nothing in memory: load the chosen file with
        // Makinom/ORK's own Load, which clears the live session first.
        private bool TryContinueFromSavedFile()
        {
            if (!FrameworksReady || !CheckpointReady)
                return false;
            RefreshSavedFiles();
            ReturnStorySavedFile file = ContinueFile;
            if (!file.CanContinue)
                return false;
            var saves = Maki.SaveGame;
            HideCheckpointSeal();
            confirmCheckpointOverwrite = confirmCheckpointLoad = checkpointSaved = checkpointReadFailed = false;
            try
            {
                if (!CanReadCheckpoint(saves.LoadFile(file.Slot)))
                    throw new System.IO.InvalidDataException("The saved story is incomplete or its scene is unavailable.");
                checkpointLoading = true;
                fileContinuePending = true;
                fileContinueLoaded = false;
                fileContinueIdleSince = -1f;
                saves.GameLoaded += OnContinueFileLoaded;
                Debug.Log("[Save] Continue loads save slot " + file.Slot + " at " + file.Progress);
                saves.Load(file.Slot);
                if (fileContinuePending && !fileContinueLoaded && !saves.IsLoading)
                    throw new System.IO.IOException("The saved story disappeared before loading began.");
            }
            catch (Exception ex)
            {
                saves.GameLoaded -= OnContinueFileLoaded;
                fileContinuePending = fileContinueLoaded = false;
                fileContinueIdleSince = -1f;
                checkpointLoading = false;
                checkpointReadFailed = true;
                Debug.LogWarning("The saved story could not be loaded. " + ex.Message);
                RefreshSavedFiles();
            }
            RefreshCheckpointControls();
            RefreshContinueOffer();
            return true;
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
            // Continue, when a saved story can be picked up, else "Begin the
            // story", is the title's default focus.
            lastAutosaved = LiveProgress();
            RefreshSavedFiles();
            RefreshContinueOffer();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(DefaultStoryButton.gameObject);
            RefreshReturnOutcome();
            // The M11 Release Player boot check has no test hooks: it reads
            // this line in the Player log to know the title came up. Players
            // only: Editor tests that assert on their exact log stay quiet.
            if (!titleReadyLogged && !Application.isEditor)
            {
                titleReadyLogged = true;
                Debug.Log(TitleReadyMarker);
            }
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
            bool offersContinue = continueRect != null;
            if (offersContinue)
            {
                // Continue above Begin inside one taller menu panel, kept
                // between the title rule and the control hint.
                Place(menuPanel.rectTransform, 0f, compact ? 36f : 6f * k, column + 34f, compact ? 136f : 144f);
                Place(continueRect, 0f, compact ? 66f : 36f * k, column, 52f);
                Place(prologueRect, 0f, compact ? 6f : -24f * k, column, 52f);
            }
            else
            {
                Place(menuPanel.rectTransform, 0f, compact ? 21f : 16f * k, column + 34f, 84f);
                Place(prologueRect, 0f, compact ? 21f : 16f * k, column, 52f);
            }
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
            if (continueText != null)
            {
                continueText.rectTransform.sizeDelta = new Vector2(column - 20f, narrowPortrait ? 28f : 46f);
                continueText.fontSize = narrowPortrait ? 20 : 17;
                continueText.resizeTextMinSize = narrowPortrait ? 15 : 12;
                continueText.resizeTextMaxSize = narrowPortrait ? 21 : 17;
                continueText.color = narrowPortrait ? new Color(0.99f, 0.95f, 0.84f, 1f) : Brass;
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
                // The pair's bottom edge (212) stays above the brass crest
                // that sits 9 above the title's top (192): 195 to 207.
                // On a short portrait device expand settings upward and
                // sound downward, leaving the crest, story and outcome clear.
                bool shortPortrait = layoutAspect >= 0.5f;
                Place(languageRect, 0f, shortPortrait ? 332f : 281f, 176f, shortPortrait ? 78f : 40f);
                Place(saveCheckpointRect, -122f, shortPortrait ? 250f : 231f, 216f, shortPortrait ? 78f : 38f);
                Place(loadCheckpointRect, 122f, shortPortrait ? 250f : 231f, 216f, shortPortrait ? 78f : 38f);
                Place(footerText.rectTransform, 0f, -70f, 500f, 52f);
                Place(sfxRect, 0f, shortPortrait ? -248f : -230f, 228f, shortPortrait ? 78f : 42f);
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
                if (offersContinue)
                {
                    // Both story buttons stay in the left column.
                    Place(continueRect, -270f, 20f, 460f, 52f);
                    Place(prologueRect, -270f, -38f, 460f, 52f);
                    Place(footerText.rectTransform, -270f, -88f, 440f, 30f);
                    Place(outcomeText.rectTransform, -270f, -150f, 500f, 64f);
                }
                else
                {
                    Place(prologueRect, -270f, 20f, 460f, 52f);
                    Place(footerText.rectTransform, -270f, -30f, 440f, 30f);
                    Place(outcomeText.rectTransform, -270f, -100f, 500f, 64f);
                }

                Place(languageRect, 300f, 66f, 168f, 32f);
                Place(sfxRect, 300f, 12f, 280f, 38f);
                Place(saveCheckpointRect, 205f, -42f, 168f, 32f);
                Place(loadCheckpointRect, 405f, -42f, 168f, 32f);
            }

            ConfigureEntrySettingsNavigation(ultrawide);
            if (startOverCard != null)
                startOverCard.localScale = new Vector3(titleControlScale, titleControlScale, 1f);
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

            // The wider portrait footer keeps both input actions on one line,
            // with a readable minimum size and breathing room below the menu.
            footerText.resizeTextMinSize = narrowPortrait ? 18 : 11;
            footerText.resizeTextMaxSize = narrowPortrait ? 19 : 15;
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
            subtitleText = RpgUiLabels.AddLabel(canvas, "", 15, new Color(0.74f, 0.72f, 0.66f, 1f),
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
                RpgUiTheme.ApplyButtonRestingTint(button);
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
            PollStoryAutosave();
            // Keep ownership of the story objects without polling the hidden Entry UI.
            if (currentPrelude != null || currentMemorial != null || currentResume != null)
                return;
            if (fileContinueLoaded && !SaveGameLoading)
            {
                ResumeLoadedFile();
                return;
            }
            if (ContinueLoadLostItsCallback(Time.unscaledTime, fileContinuePending,
                    fileContinueLoaded, FrameworksReady, SaveGameLoading, ref fileContinueIdleSince))
                RecoverSilentContinueFailure();

            // Manual checkpoint load shares the busy UI but owns a different
            // callback. Never let its watchdog release a pending Continue.
            if (ContinueLoadLostItsCallback(Time.unscaledTime,
                    checkpointLoading && !fileContinuePending, false, FrameworksReady,
                    SaveGameLoading, ref checkpointLoadIdleSince))
            {
                Maki.SaveGame.GameLoaded -= OnCheckpointLoaded;
                checkpointLoading = false;
                checkpointReadFailed = true;
                checkpointLoadIdleSince = -1f;
                RefreshSavedFiles();
                RefreshCheckpointControls();
                RefreshContinueOffer();
            }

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
            // Poll its authoritative state at a bounded UI cadence, and once
            // in the frame after a story closes, when the checkpoint buttons
            // are free again.
            if (Time.unscaledTime >= nextOutcomeRefreshAt || lastOpeningExitFrame == Time.frameCount - 1)
            {
                // Makinom finishes initializing after Start in a fresh boot.
                EnsureSavedFilesRead();
                RefreshReturnOutcome();
                RefreshPreludeProgress();
                RefreshCheckpointControls();
                RefreshContinueOffer();
                nextOutcomeRefreshAt = Time.unscaledTime + OutcomeRefreshInterval;
            }
            // Esc / pad B backs out of the start-over question.
            if (startOverDialog != null && UiCancelPressed())
                CloseStartOverConfirmation(true);
            float aspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
            if (!Mathf.Approximately(aspect, layoutAspect))
                LayoutForViewportAspect(aspect);

            // The title has no trial shortcut: F2 and Pad A (Entry/Interact)
            // are not read here. Pad A only reaches the focused UGUI button.
        }

        public void OpenPrelude()
        {
            if (!CanOpenStory)
                return;
            CloseStartOverConfirmation(false);
            ForgetPreviousRoute();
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
                        SaveCheckpointAfterStoryReturn();
                        RefreshContinueOffer();
                        if (EventSystem.current != null)
                            EventSystem.current.SetSelectedGameObject(DefaultStoryButton.gameObject);
                    });
                    return;
                }
                entryCanvas.gameObject.SetActive(true);
                RpgInputAdapter.SetEntryContext();
                SaveCheckpointAfterStoryReturn();
                RefreshContinueOffer();
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(DefaultStoryButton.gameObject);
            });
        }

        private bool CanOpenStory =>
            !checkpointLoading && !fileContinuePending && !SaveGameLoading && currentPrelude == null && currentMemorial == null &&
            currentResume == null && sceneLoad == null && lastOpeningExitFrame != Time.frameCount;

        private Button DefaultStoryButton => continueButton != null ? continueButton : prologueButton;

        /// <summary>
        /// "Begin the story": straight into S00 unless the new voyage would
        /// overwrite existing outbound progress (even when it cannot resume)
        /// or a resume point (M04's chosen route included) in memory or on disk.
        /// </summary>
        public void BeginStoryFromTitle()
        {
            if (!CanOpenStory)
                return;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            // A voyage in memory, or one saved on disk at boot, asks first.
            EnsureSavedFilesRead();
            // The manual checkpoint is never replaced by starting over; it only
            // counts while Continue would offer it.
            if ((variables != null && ReturnOpeningContinuation.HasPreviousOutboundFacts(key => variables.GetInt(key))) ||
                ReturnStoryResume.Evaluate() != ReturnStoryResumePoint.None ||
                savedAutosave.HasOutboundFacts || ContinueFile.CanContinue)
            {
                OpenStartOverConfirmation();
                return;
            }
            OpenPrelude();
        }

        // A new run must not carry the previous run's M03 route: with the new
        // M00 answers it would read back as an M04 resume point mixing both
        // runs. A confirmed "Start over" already cleared the whole voyage
        // (DropPreviousVoyage); this covers the prologue opened directly
        // (developer tools and tests). A committed M05 landing never reads
        // back as M04, so that voyage keeps its route intact until the
        // camp's own reset.
        private static void ForgetPreviousRoute()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return;
            Func<string, int> read = key => variables.GetInt(key);
            if (M05LandingFacts.TryRead(read, out M05LandingReport? landing) && landing.HasValue)
                return;
            M03LuJunFacts.TryResetForNewVisit((key, value) => variables.Set(key, value));
        }

        /// <summary>
        /// Continue: pick the saved story up where ReturnStoryResume says
        /// (the voyage home, or the post-M07 campaign entry).
        /// </summary>
        public void ContinueStory()
        {
            if (!CanOpenStory || startOverDialog != null)
                return;
            ReturnStoryResumePoint point = ReturnStoryResume.Evaluate();
            if (point == ReturnStoryResumePoint.None)
            {
                // Nothing in memory: pick the saved story up from its file.
                if (!TryContinueFromSavedFile())
                    RefreshContinueOffer();
                return;
            }

            HideCheckpointSeal();
            confirmCheckpointOverwrite = confirmCheckpointLoad = checkpointSaved = checkpointReadFailed = false;
            entryCanvas.gameObject.SetActive(false);
            RpgTitleScreenAtmosphereDirector.Instance?.HideAtmosphere();
            var runObject = new GameObject("Return story · continued");
            runObject.transform.SetParent(transform, false);
            var run = runObject.AddComponent<ReturnOpeningContinuation>();
            currentResume = run;
            bool started = false;
            try
            {
                started = run.BeginResume(point, FinishResumedStory);
            }
            finally
            {
                if (!started && currentResume == run)
                {
                    // The saved facts changed under the title: stay here.
                    currentResume = null;
                    Destroy(runObject);
                    entryCanvas.gameObject.SetActive(true);
                    RpgInputAdapter.SetEntryContext();
                    RefreshContinueOffer();
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(DefaultStoryButton.gameObject);
                }
            }
        }

        private void FinishResumedStory()
        {
            lastOpeningExitFrame = Time.frameCount;
            ReturnOpeningContinuation finished = currentResume;
            currentResume = null;
            if (finished != null)
                Destroy(finished.gameObject);
            entryCanvas.gameObject.SetActive(true);
            RpgInputAdapter.SetEntryContext();
            SaveCheckpointAfterStoryReturn();
            RefreshContinueOffer();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(DefaultStoryButton.gameObject);
            nextOutcomeRefreshAt = 0f;
        }

        // Offer Continue exactly while the saved facts name a resume point.
        // Called on the outcome poll, after a checkpoint load and whenever
        // the title is shown again.
        private void RefreshContinueOffer()
        {
            if (entryCanvas == null || prologueButton == null)
                return;
            ReturnStoryResumePoint point = ReturnStoryResume.Evaluate();
            ReturnStoryProgress offered = point == ReturnStoryResumePoint.CampaignEntry
                ? LiveProgress() : new ReturnStoryProgress(point);
            // Nothing in memory (a fresh launch): offer the saved file's point.
            if (point == ReturnStoryResumePoint.None && savedFilesRead)
            {
                offered = ContinueFile.Progress;
                point = offered.Point;
            }
            offeredResume = point;
            bool offer = point != ReturnStoryResumePoint.None;
            if (offered.StoryFinished != offeredFinishedStory)
            {
                offeredFinishedStory = offered.StoryFinished;
                RefreshContinueText();
            }
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (offer && continueButton == null)
            {
                CreateContinueButton();
                LayoutForViewportAspect(layoutAspect > 0f ? layoutAspect
                    : (float)Screen.width / Mathf.Max(Screen.height, 1));
                // A newly offered Continue takes the default focus, unless
                // the player is already on another title control.
                if (events != null && IsTitleMenuVisible && startOverDialog == null &&
                    (selected == null || selected == prologueButton.gameObject))
                    events.SetSelectedGameObject(continueButton.gameObject);
            }
            else if (!offer && continueButton != null)
            {
                bool wasSelected = selected == continueButton.gameObject;
                GameObject retired = continueButton.gameObject;
                continueButton = null;
                continueRect = null;
                continueText = null;
                retired.SetActive(false);
                Destroy(retired);
                LayoutForViewportAspect(layoutAspect > 0f ? layoutAspect
                    : (float)Screen.width / Mathf.Max(Screen.height, 1));
                if (wasSelected && events != null && IsTitleMenuVisible && startOverDialog == null)
                    events.SetSelectedGameObject(prologueButton.gameObject);
            }
            if (continueButton != null)
                continueButton.interactable = !checkpointLoading && !fileContinuePending && sceneLoad == null;
        }

        private void CreateContinueButton()
        {
            var continueObject = new GameObject("Continue story button",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            continueObject.transform.SetParent(entryCanvas.transform, false);
            // Directly above Begin the story in the hierarchy as on screen.
            continueObject.transform.SetSiblingIndex(prologueRect.GetSiblingIndex());
            continueRect = (RectTransform)continueObject.transform;
            continueRect.anchorMin = continueRect.anchorMax = new Vector2(0.5f, 0.5f);
            continueRect.sizeDelta = new Vector2(254f, 36f);
            var image = continueObject.GetComponent<Image>();
            image.color = Color.white;
            continueButton = continueObject.GetComponent<Button>();
            continueButton.targetGraphic = image;
            continueButton.transition = Selectable.Transition.ColorTint;
            continueButton.colors = MenuTint();
            RpgUiTheme.ApplyButtonRestingTint(continueButton);
            var border = continueObject.AddComponent<Outline>();
            border.effectColor = PanelBorder;
            border.effectDistance = new Vector2(1f, -1f);
            continueButton.onClick.AddListener(ContinueStory);
            continueText = RpgUiLabels.AddLabel(continueRect, "", 17, Brass,
                Vector2.zero, new Vector2(242f, 33f));
            continueText.resizeTextForBestFit = true;
            continueText.resizeTextMinSize = 12;
            continueText.resizeTextMaxSize = 17;
            RefreshContinueText();
        }

        private void RefreshContinueText()
        {
            if (continueText == null)
                return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            continueText.font = RpgUiLocalization.PresentationFont(englishFont);
            continueText.text = TitleCopy(ContinueCopyKey(offeredFinishedStory), zh);
        }

        // A modal over the title menu: a dim full-screen backing that takes
        // the pointer, and one dark bordered card with the question and two
        // buttons. Focus starts on Back; Esc / pad B also go back.
        private void OpenStartOverConfirmation()
        {
            if (startOverDialog != null || entryCanvas == null)
                return;
            Image backing = NewPlainImage(entryCanvas.transform, "Start over confirmation",
                new Color(0.01f, 0.015f, 0.02f, 0.78f));
            backing.raycastTarget = true;
            RectTransform backingRect = backing.rectTransform;
            backingRect.anchorMin = Vector2.zero;
            backingRect.anchorMax = Vector2.one;
            backingRect.offsetMin = backingRect.offsetMax = Vector2.zero;
            backingRect.SetAsLastSibling();
            startOverDialog = backing.gameObject;

            Image card = RpgUiTheme.CreateBorderedPanel(backingRect, "Start over confirmation card",
                Vector2.zero, new Vector2(440f, 176f),
                new Color(0.03f, 0.045f, 0.065f, 0.97f), PanelBorder);
            startOverCard = card.rectTransform;
            startOverCard.localScale = new Vector3(titleControlScale, titleControlScale, 1f);
            startOverMessage = RpgUiLabels.AddLabel(startOverCard, "", 18,
                new Color(0.93f, 0.89f, 0.81f, 1f), new Vector2(0f, 30f), new Vector2(392f, 80f));
            startOverMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            startOverMessage.resizeTextForBestFit = true;
            startOverMessage.resizeTextMinSize = 13;
            startOverMessage.resizeTextMaxSize = 18;
            startOverConfirmButton = NewStartOverButton("Start over confirm button",
                new Vector2(-104f, -50f), out startOverConfirmText);
            startOverBackButton = NewStartOverButton("Start over back button",
                new Vector2(104f, -50f), out startOverBackText);
            startOverConfirmButton.onClick.AddListener(ConfirmStartOver);
            startOverBackButton.onClick.AddListener(() => CloseStartOverConfirmation(true));
            startOverConfirmButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = startOverBackButton,
                selectOnRight = startOverBackButton
            };
            startOverBackButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = startOverConfirmButton,
                selectOnRight = startOverConfirmButton
            };
            RefreshStartOverConfirmationText();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(startOverBackButton.gameObject);
        }

        private Button NewStartOverButton(string name, Vector2 position, out Text label)
        {
            Button button = RpgUiTheme.CreateButton(startOverCard, name, position,
                new Vector2(184f, 40f), 17, out label);
            button.colors = MenuTint();
            RpgUiTheme.ApplyButtonRestingTint(button);
            var border = button.gameObject.AddComponent<Outline>();
            border.effectColor = PanelBorder;
            border.effectDistance = new Vector2(1f, -1f);
            label.color = Brass;
            return button;
        }

        private void RefreshStartOverConfirmationText()
        {
            if (startOverDialog == null || startOverMessage == null)
                return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.PresentationFont(englishFont);
            startOverMessage.font = startOverConfirmText.font = startOverBackText.font = font;
            startOverMessage.text = TitleCopy("ui.title.start_over.message", zh);
            startOverConfirmText.text = TitleCopy("ui.title.start_over.confirm", zh);
            startOverBackText.text = TitleCopy("ui.title.start_over.back", zh);
        }

        /// <summary>
        /// Continue's label: a finished story only reopens the story ledger,
        /// so it reads as looking back on the voyage rather than going on.
        /// </summary>
        public static string ContinueCopyKey(bool storyFinished) =>
            storyFinished ? "ui.title.continue_finished" : "ui.title.continue";

        private static string TitleCopy(string key, bool zh) =>
            RpgUiLocalization.Get(key, zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ConfirmStartOver()
        {
            if (startOverDialog == null)
                return;
            CloseStartOverConfirmation(false);
            if (!CanOpenStory)
                return;
            // The player chose to replace the saved voyage: a later autosave
            // may overwrite a further-along file (never before a resume point).
            startOverGranted = true;
            DropPreviousVoyage();
            OpenPrelude();
        }

        // TITLE-CONTINUE-001 ②: the start-over question says the voyage is
        // replaced, so replace it now rather than at the next M03 camp visit.
        // The live store loses the old voyage (the camp's own reset plus the
        // M03 answers), so Continue cannot resume it mixed with the new
        // opening, and Makinom's AUTO slot is rewritten from that store, so a
        // restart offers no Continue either. The player's manual checkpoint
        // (slot 0) is never written here; it stays loadable from its button.
        private void DropPreviousVoyage()
        {
            if (!FrameworksReady)
                return;
            var variables = Maki.Game.Variables;
            Action<string, int> set = (key, value) => variables.Set(key, value);
            if (!ReturnOpeningContinuation.TryResetPreviousOutboundFacts(set) ||
                !M03LuJunFacts.TryResetForNewVisit(set))
            {
                // The camp retries the same reset before the next route.
                Debug.LogWarning("Start over could not clear the previous voyage; the M03 camp resets it.");
                return;
            }
            lastAutosaved = ReturnStoryProgress.None;
            autosaveDeferred = false;
            HideCheckpointSeal();
            try
            {
                if (Maki.SaveGameSettings.autoSaveSlots > 0)
                {
                    Maki.SaveGame.Save(ReturnStoryAutosave.Slot);
                    Debug.Log("[Save] start over rewrote the story autosave without the previous voyage");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Start over could not rewrite the story autosave: " + ex.Message);
            }
            RefreshSavedFiles();
            RefreshContinueOffer();
        }

        // Back keeps every saved fact and returns focus to Begin the story.
        private void CloseStartOverConfirmation(bool returnFocus)
        {
            if (startOverDialog == null)
                return;
            GameObject dialog = startOverDialog;
            startOverDialog = null;
            startOverCard = null;
            startOverMessage = startOverConfirmText = startOverBackText = null;
            startOverConfirmButton = startOverBackButton = null;
            dialog.SetActive(false);
            Destroy(dialog);
            if (returnFocus && EventSystem.current != null && prologueButton != null)
                EventSystem.current.SetSelectedGameObject(prologueButton.gameObject);
        }

        private static bool UiCancelPressed()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            var module = events.currentInputModule as InputSystemUIInputModule;
            return module != null && module.cancel != null && module.cancel.action != null &&
                module.cancel.action.WasPressedThisFrame();
        }

        public void RefreshReturnOutcome(bool force = false)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return;

            // A developer tool may supply its own last-exit summary; the
            // title neither reads nor interprets that tool's state. Without a
            // registered source (every player session) the line stays empty.
            string returnSummary = ReturnSummarySource?.Invoke() ?? string.Empty;
            if (!force && returnSummary == shownReturnSummary)
                return;

            shownReturnSummary = returnSummary;
            outcomeText.text = returnSummary;
        }

        // Developer tools (see the sandbox's own entry) may leave the title
        // for another scene. The title never calls this itself and offers no
        // control or shortcut for it.
        internal bool CanLeaveTitle =>
            !checkpointLoading && sceneLoad == null &&
            currentPrelude == null && currentMemorial == null && currentResume == null &&
            lastOpeningExitFrame != Time.frameCount;

        internal AsyncOperation LeaveForScene(string sceneName)
        {
            if (!CanLeaveTitle)
                return sceneLoad;
            // The scene transition is committed. Disable the title buttons on
            // the same frame, before the async scene unload, so extra
            // Submit/clicks cannot change preferences or open the story.
            sfxButton.interactable = false;
            languageButton.interactable = false;
            prologueButton.interactable = false;
            if (continueButton != null)
                continueButton.interactable = false;
            CloseStartOverConfirmation(false);
            saveCheckpointButton.interactable = false;
            loadCheckpointButton.interactable = false;
            RpgTitleScreenAtmosphereDirector.Instance?.HideAtmosphere();
            sceneLoad = SceneManager.LoadSceneAsync(sceneName);
            return sceneLoad;
        }
    }
}
