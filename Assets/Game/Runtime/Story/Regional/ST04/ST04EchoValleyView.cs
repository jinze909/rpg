using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-safe UGUI expedition panel for ST-04 Echo Valley. Buttons
    /// advance only when the scene has actually established each clue,
    /// rescue, sound experiment, entrance, drain action and beast outcome.
    /// No button can spawn a rescued surveyor or bypass ORK combat.
    /// </summary>
    public sealed class ST04EchoValleyView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly ST04EchoValleySession session;
        private readonly IST04EchoValleyWorldEvidence world;
        private readonly Func<ST04RoadResolution, bool> canChooseRoad;
        private Action<ST04RoadResolution> onRoadChoice;
        private bool submitting;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        // Presentation only: what the player just found or did, shown as
        // the next page.
        private ST04RoadClue? lastClue;
        private ST04ValleyEntry? lastEntry;
        private ST04ChamberEntry? lastChamber;
        // The adult-beast story battle (docs/gameplay/STORY_ENCOUNTERS.md).
        // Offered only while the world has not already settled the beasts;
        // reports true once ORK ended it won.
        private readonly Func<ST04BeastHandling, Action<bool>, IDisposable> startBeastFight;
        private IDisposable activeBeastFight;
        private bool fellBack;

        public ST04EchoValleyView(Transform parent,
            ST04EchoValleySession session,
            IST04EchoValleyWorldEvidence world,
            Func<ST04RoadResolution, bool> canChooseRoad,
            Action<ST04RoadResolution> onRoadChoice)
            : this(parent, session, world, canChooseRoad, onRoadChoice, null)
        {
        }

        /// <param name="startBeastFight">Starts the adult-beast fight for the
        /// chosen handling and reports true once it was won; null when this
        /// scene has no story battle.</param>
        public ST04EchoValleyView(Transform parent,
            ST04EchoValleySession session,
            IST04EchoValleyWorldEvidence world,
            Func<ST04RoadResolution, bool> canChooseRoad,
            Action<ST04RoadResolution> onRoadChoice,
            Func<ST04BeastHandling, Action<bool>, IDisposable> startBeastFight)
        {
            this.startBeastFight = startBeastFight;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            this.canChooseRoad = canChooseRoad ??
                throw new ArgumentNullException(nameof(canChooseRoad));
            this.onRoadChoice = onRoadChoice ??
                throw new ArgumentNullException(nameof(onRoadChoice));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST04 Echo Valley canvas", 149).gameObject;

            var holder = new GameObject("ST04 Echo Valley bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "ST04 valley border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST04 valley backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 100f), new Vector2(840f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, 30f), new Vector2(840f, 106f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -86f),
                new Vector2(0f, -86f),
                new Vector2(282f, -86f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                int slot = i;
                buttons[i] = RpgUiTheme.CreateButton(
                    panel, "ST04 valley option " + i, positions[i],
                    new Vector2(272f, 42f), 13, out labels[i]);
                buttons[i].onClick.AddListener(() => OnClick(slot));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Sang Jing", "桑荆", "Meng Hui", "孟茴", "Surveyor", "测路人");
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public ST04EchoValleySession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button FirstOption => buttons[0];
        public Button SecondOption => buttons[1];
        public Button ThirdOption => buttons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>The adult-beast fight is on screen in place of this panel.</summary>
        public bool BeastFightActive => activeBeastFight != null;
        /// <summary>The beast choices start the story battle (the world has not settled them).</summary>
        public bool OffersBeastFight =>
            startBeastFight != null && session.Phase == ST04EchoValleyPhase.HandleBeasts &&
            !WorldSettledBeasts();

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed()) { Dispose(); return; }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool wasFinishedBeforeLayout = lastPagerPassageKey != null &&
                pager != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = portrait ? 960f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 490f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 432f : 100f, 840f, portrait ? 56f : 30f);
            SetType(heading, portrait ? 32 : 19);

            // Lift the portrait reading box enough to leave a full 44px pager target below it.
            SetRect(body.rectTransform, 0f, shortPortrait ? 241f : portrait ? 226f : 30f,
                840f, shortPortrait ? 312f : portrait ? 320f : 106f);
            SetType(body, portrait ? 29 : 14);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -86f),
                new Vector2(0f, -86f),
                new Vector2(282f, -86f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -108f - 146f * i) : legacyPositions[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 840f : 272f, portrait ? 132f : 42f);
                SetType(labels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (lastPagerPassageKey != null)
            {
                bool preserveFinishedPager = wasFinishedBeforeLayout && !pager.HasMorePages;
                SyncPagerPreservingFinishedState(preserveFinishedPager);
                if (preserveFinishedPager)
                    FocusFirstInteractable();
            }
            else
            {
                pager.Sync();
            }
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{session.Phase}:{lastClue}:{lastEntry}:{lastChamber}:{fellBack}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager) return;
            if (CanvasDestroyed()) { Dispose(); return; }
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].font = font;
                buttons[i].gameObject.SetActive(false);
                buttons[i].interactable = false;
            }

            bool present = world.AtValley && world.SangJingAndMengHuiPresent;
            switch (session.Phase)
            {
                case ST04EchoValleyPhase.InspectEmptyMuleCart:
                    heading.text = Copy("st04.echo_valley.title.mule_cart", zh);
                    body.text = lastClue.HasValue
                        ? ClueFinding(lastClue.Value, zh)
                        : Copy("st04.echo_valley.cart.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.claw_marks", zh),
                        present && world.HasInspected(ST04RoadClue.SlippedClawsAtOldBellRope));
                    Choice(1, Copy("st04.echo_valley.choice.hoofprints", zh),
                        present && world.HasInspected(ST04RoadClue.HoofprintsTurningToRockCrack));
                    Choice(2, Copy("st04.echo_valley.choice.moss", zh),
                        present && world.HasInspected(ST04RoadClue.MossFellOnBellFacingSide));
                    break;
                case ST04EchoValleyPhase.ChooseValleyEntry:
                    heading.text = Copy("st04.echo_valley.title.valley_mouth", zh);
                    body.text = (lastClue.HasValue ? ClueFinding(lastClue.Value, zh) + "\n" : string.Empty) + Copy("st04.echo_valley.valley_mouth.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.enter_quietly", zh),
                        present && world.HasEnteredVia(ST04ValleyEntry.EnterQuietly));
                    Choice(1, Copy("st04.echo_valley.choice.ridge", zh),
                        present && world.HasEnteredVia(ST04ValleyEntry.SurveyEchoesFromRidge));
                    Choice(2, Copy("st04.echo_valley.choice.follow_bell", zh),
                        present && world.HasEnteredVia(ST04ValleyEntry.FollowSangJingAndBell));
                    break;
                case ST04EchoValleyPhase.RescueSurveyors:
                    heading.text = Copy("st04.echo_valley.title.side_cave", zh);
                    body.text = EntryScene(zh) + Copy("st04.echo_valley.side_cave.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.lead_out", zh),
                        present && world.SurveyorsActuallyRescued == 2);
                    break;
                case ST04EchoValleyPhase.VerifyEchoBehavior:
                    heading.text = Copy("st04.echo_valley.title.side_cave_surveyors", zh);
                    body.text = Copy("st04.echo_valley.surveyors.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.tested", zh),
                        present && SoundEvidenceComplete());
                    break;
                case ST04EchoValleyPhase.EnterInnerChamber:
                    heading.text = Copy("st04.echo_valley.title.sound_rule", zh);
                    body.text = Copy("st04.echo_valley.sound_rule.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.fight_guard", zh),
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.ClearGuardBeast));
                    Choice(1, Copy("st04.echo_valley.choice.lure_guard", zh),
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.LureWithBell));
                    Choice(2, Copy("st04.echo_valley.choice.vent_grate", zh),
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.OpenVentGrate));
                    break;
                case ST04EchoValleyPhase.MarkAlliesAndOpenDrain:
                    heading.text = Copy("st04.echo_valley.title.chamber", zh);
                    body.text = ChamberEntryScene(zh) + Copy("st04.echo_valley.chamber.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.mark_and_drain", zh),
                        present && world.CompanionsMarkedBeforeDrain &&
                        world.DrainActuallyOpened);
                    break;
                case ST04EchoValleyPhase.HandleBeasts when OffersBeastFight:
                    // The choice comes first; the fight decides whether it holds.
                    heading.text = Copy("st04.echo_valley.title.changed_echo", zh);
                    body.text = (fellBack ? Copy("st04.beast_fight.fell_back", zh) : string.Empty) +
                        Copy("st04.echo_valley.changed_echo.body", zh);
                    Choice(0, Copy("st04.beast_fight.choice.hunt", zh), present && activeBeastFight == null);
                    Choice(1, Copy("st04.beast_fight.choice.lead_home", zh), present && activeBeastFight == null);
                    Choice(2, Copy("st04.beast_fight.choice.wall_off", zh), present && activeBeastFight == null);
                    break;
                case ST04EchoValleyPhase.HandleBeasts:
                    heading.text = Copy("st04.echo_valley.title.changed_echo", zh);
                    body.text = Copy("st04.echo_valley.changed_echo.body", zh);
                    Choice(0, Copy("st04.echo_valley.drained.defeated", zh),
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.Slain));
                    Choice(1, Copy("st04.echo_valley.drained.led_home", zh),
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.LedBackToOldHabitat));
                    Choice(2, Copy("st04.echo_valley.drained.walled_off", zh),
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.ContainedAwayFromClosedRoad));
                    break;
                case ST04EchoValleyPhase.DecideRoadAndRainWall:
                    heading.text = Copy("st04.echo_valley.title.sluice", zh);
                    body.text = Copy("st04.echo_valley.sluice.body", zh);
                    Choice(0, Copy("st04.echo_valley.choice.close_well", zh),
                        present && canChooseRoad(ST04RoadResolution.KillAdultsAndCloseWell));
                    Choice(1, Copy("st04.echo_valley.choice.lead_home", zh),
                        present && canChooseRoad(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad));
                    Choice(2, Copy("st04.echo_valley.choice.keep_wall", zh),
                        present && canChooseRoad(ST04RoadResolution.PreserveRainWallAndCloseRoad));
                    break;
                default:
                    heading.text = Copy("st04.echo_valley.title.quiet_bell", zh);
                    body.text = Copy("st04.echo_valley.quiet_bell.body", zh);
                    break;
            }

            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            FocusFirstInteractable();
        }

        private void FocusFirstInteractable()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].gameObject.activeSelf && buttons[i].interactable)
                {
                    KeepFocus(buttons[i]);
                    break;
                }
            }
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                choice = pager.NextButton;
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        // What the player finds at the clue they have just looked at.
        private static string ClueFinding(ST04RoadClue clue, bool zh)
        {
            switch (clue)
            {
                case ST04RoadClue.SlippedClawsAtOldBellRope:
                    return Copy("st04.echo_valley.clue.claw_marks", zh);
                case ST04RoadClue.HoofprintsTurningToRockCrack:
                    return Copy("st04.echo_valley.clue.hoofprints", zh);
                default:
                    return Copy("st04.echo_valley.clue.moss", zh);
            }
        }

        // How the party came into the valley, if the player chose it here.
        private string EntryScene(bool zh)
        {
            if (!lastEntry.HasValue)
                return string.Empty;
            switch (lastEntry.Value)
            {
                case ST04ValleyEntry.SurveyEchoesFromRidge:
                    return Copy("st04.echo_valley.entry.ridge", zh);
                case ST04ValleyEntry.EnterQuietly:
                    return Copy("st04.echo_valley.entry.quiet", zh);
                default:
                    return Copy("st04.echo_valley.entry.bell", zh);
            }
        }

        // How the party got past the guard beast, if the player did it here.
        private string ChamberEntryScene(bool zh)
        {
            if (!lastChamber.HasValue)
                return string.Empty;
            switch (lastChamber.Value)
            {
                case ST04ChamberEntry.LureWithBell:
                    return Copy("st04.echo_valley.chamber_entry.lure", zh);
                case ST04ChamberEntry.ClearGuardBeast:
                    return Copy("st04.echo_valley.chamber_entry.guard", zh);
                default:
                    return Copy("st04.echo_valley.chamber_entry.vent", zh);
            }
        }

        private bool SoundEvidenceComplete()
        {
            return world.ClearContinuousEchoAttractsBeasts &&
                world.LowVoicesDoNotAttractBeasts &&
                world.WetBellLosesBeastTarget &&
                world.AncientRainAmplifierIdentified &&
                world.QuarryWaterDiversionConfirmed;
        }

        // M9: copy lives in tools/localization/strings/st04_echo_valley.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void Choice(int index, string label, bool enabled)
        {
            labels[index].text = label;
            buttons[index].gameObject.SetActive(true);
            buttons[index].interactable = enabled && !submitting;
        }

        private void OnClick(int index)
        {
            if (disposed || submitting || CanvasDestroyed() ||
                index < 0 || index >= buttons.Length ||
                !buttons[index].IsActive() ||
                !buttons[index].IsInteractable() ||
                !world.AtValley || !world.SangJingAndMengHuiPresent)
                return;
            submitting = true;
            try
            {
                switch (session.Phase)
                {
                    case ST04EchoValleyPhase.InspectEmptyMuleCart:
                        var clue = (ST04RoadClue)(index + 1);
                        if (world.HasInspected(clue) && session.TryInspectClue(clue))
                            lastClue = clue;
                        break;
                    case ST04EchoValleyPhase.ChooseValleyEntry:
                        var entry = (ST04ValleyEntry)(index + 1);
                        if (world.HasEnteredVia(entry) && session.TryChooseEntry(entry))
                            lastEntry = entry;
                        break;
                    case ST04EchoValleyPhase.RescueSurveyors:
                        if (index == 0)
                            session.TryRescueSurveyors(world.SurveyorsActuallyRescued);
                        break;
                    case ST04EchoValleyPhase.VerifyEchoBehavior:
                        if (index == 0 && SoundEvidenceComplete())
                            session.TryVerifySoundAndRainMechanism(
                                world.ClearContinuousEchoAttractsBeasts,
                                world.LowVoicesDoNotAttractBeasts,
                                world.WetBellLosesBeastTarget,
                                world.AncientRainAmplifierIdentified,
                                world.QuarryWaterDiversionConfirmed);
                        break;
                    case ST04EchoValleyPhase.EnterInnerChamber:
                        var chamber = (ST04ChamberEntry)(index + 1);
                        if (world.HasEnteredChamberVia(chamber) &&
                            session.TryEnterInnerChamber(chamber))
                            lastChamber = chamber;
                        break;
                    case ST04EchoValleyPhase.MarkAlliesAndOpenDrain:
                        if (index == 0)
                            session.TryOpenDrain(world.CompanionsMarkedBeforeDrain,
                                world.DrainActuallyOpened);
                        break;
                    case ST04EchoValleyPhase.HandleBeasts:
                        var beast = (ST04BeastHandling)(index + 1);
                        if (world.HasResolvedBeastsAs(beast))
                            session.TryResolveBeasts(beast);
                        else if (OffersBeastFight && activeBeastFight == null)
                            BeginBeastFight(beast);
                        break;
                    case ST04EchoValleyPhase.DecideRoadAndRainWall:
                        var resolution = (ST04RoadResolution)(index + 1);
                        if (canChooseRoad(resolution))
                            onRoadChoice?.Invoke(resolution);
                        break;
                }
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
            }
        }

        private bool WorldSettledBeasts() =>
            world.HasResolvedBeastsAs(ST04BeastHandling.Slain) ||
            world.HasResolvedBeastsAs(ST04BeastHandling.LedBackToOldHabitat) ||
            world.HasResolvedBeastsAs(ST04BeastHandling.ContainedAwayFromClosedRoad);

        private void BeginBeastFight(ST04BeastHandling handling)
        {
            canvasObject.SetActive(false);
            IDisposable started = null;
            try
            {
                started = startBeastFight(handling, won => HandleBeastFightFinished(handling, won));
            }
            finally
            {
                if (started == null && canvasObject != null)
                    canvasObject.SetActive(true);
            }
            activeBeastFight = started;
        }

        // Won: the chosen handling holds, written by the session exactly as
        // the world-settled button does. Fell back: nothing is written and
        // the three choices are open again.
        private void HandleBeastFightFinished(ST04BeastHandling handling, bool won)
        {
            activeBeastFight = null;
            if (disposed || CanvasDestroyed()) return;
            canvasObject.SetActive(true);
            if (won && session.Phase == ST04EchoValleyPhase.HandleBeasts &&
                world.AtValley && world.SangJingAndMengHuiPresent)
            {
                fellBack = false;
                session.TryResolveBeasts(handling);
            }
            else
            {
                fellBack = true;
            }
            Refresh();
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onRoadChoice = null;
            IDisposable fight = activeBeastFight;
            activeBeastFight = null;
            fight?.Dispose();
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null)
                    buttons[i].onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
