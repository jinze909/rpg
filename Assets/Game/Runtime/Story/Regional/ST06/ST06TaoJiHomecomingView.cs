using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ST06HomecomingViewStep
    {
        ResolveChair = 0,
        PostResolution = 1,
        Completed = 2,
        // 三·柜里的刨子, the night of the welcome supper.
        Plane = 3,
        // 五·渡亭, on market day.
        Pavilion = 4,
        // 六·回访, some days later: Tao Ji settles her own work and lodging.
        Livelihood = 5
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-06 Tao Ji homecoming.
    /// Drives the broken-chair joint choice (RefundAndRebuild / TeachJoint /
    /// TaoJiExplains / CoverUp), surfaces explicit cover-up remediation only
    /// when CoverUp was chosen, records welcome dinner occurrence, offers the
    /// plane in the cabinet the night of the supper (三·柜里的刨子), takes
    /// the old ferry pavilion on market day (五·渡亭), hears what you think
    /// of her work and lodging some days later (六·回访), and
    /// supports retry-safe Makinom settlement with ZH/EN localization.
    /// </summary>
    public sealed class ST06TaoJiHomecomingView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly ST06TaoJiHomecomingSession session;
        private Action<ST06TaoJiHomecomingSession> onSettleRequested;
        private ST06HomecomingViewStep step;
        private bool settling;
        private bool disposed;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        // Presentation only: which beat the player just played, so the page
        // shows that answer rather than the whole visit again.
        private bool dinnerJustHeld;
        private bool remedyJustMade;
        private bool planeJustKept;
        private bool pavilionJustRepaired;
        private bool livelihoodJustChosen;

        public ST06TaoJiHomecomingSession Session => session;
        public ST06HomecomingViewStep Step => step;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button RefundRebuildButton => choiceButtons[0];
        public Button TeachJointButton => choiceButtons[1];
        public Button TaoJiExplainsButton => choiceButtons[2];
        public Button CoverUpButton => choiceButtons[3];
        public Button RemediateCoverUpButton => choiceButtons[0];
        public Button HoldWelcomeDinnerButton => choiceButtons[1];
        public Button SettleButton => choiceButtons[2];
        /// <summary>After the supper: look in at the shop that night.</summary>
        public Button LookInAtNightButton => choiceButtons[3];
        public Button TalkItOverButton => choiceButtons[0];
        public Button FamilyMatterButton => choiceButtons[1];
        public Button HandOilButton => choiceButtons[2];
        /// <summary>
        /// The same slot as LookInAtNightButton: once the night is past (or
        /// there was no supper), market day and the old ferry pavilion.
        /// </summary>
        public Button MarketDayButton => choiceButtons[3];
        public Button KeepOldPavilionButton => choiceButtons[0];
        public Button RebuildPavilionButton => choiceButtons[1];
        public Button TheirOwnCallButton => choiceButtons[2];
        public Button ComeBackLaterButton => choiceButtons[3];
        public Button PartnerWithXiaomanButton => choiceButtons[0];
        public Button RepairStallButton => choiceButtons[1];
        public Button TravelingMenderButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        // SCENE_SCRIPT_ST06 二·门槛那封信: Xiaoman owns up to the letter at
        // supper only when Tao Ji herself received it in M06.
        private readonly Func<bool> taoJiReadTheDoorstepLetter;

        public ST06TaoJiHomecomingView(
            Transform parent,
            ST06TaoJiHomecomingSession session,
            Action<ST06TaoJiHomecomingSession> onSettleRequested,
            Func<bool> taoJiReadTheDoorstepLetter = null)
        {
            this.taoJiReadTheDoorstepLetter = taoJiReadTheDoorstepLetter;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onSettleRequested = onSettleRequested ??
                throw new ArgumentNullException(nameof(onSettleRequested));

            if (session.IsSettled)
                step = ST06HomecomingViewStep.Completed;
            else if (session.ChairResolution.HasValue)
                step = ST06HomecomingViewStep.PostResolution;
            else
                step = ST06HomecomingViewStep.ResolveChair;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST06 taoji homecoming canvas", 144).gameObject;

            var holder = new GameObject("ST06 homecoming bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST06 homecoming border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST06 homecoming backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 40f), new Vector2(842f, 84f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-216f, -44f),
                new Vector2(216f, -44f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "ST06 homecoming choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Tao Ji", "陶霁", "Xiaoman", "小满", "Old customer", "老顾客", "Father", "父亲",
                "Cart vendor", "推货车的商贩", "Old man in a wheelchair", "坐轮椅的老人");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool wasFinishedBeforeLayout = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // On the narrow short screen, 132 authored units are 44 pixels,
            // not the old 24. Grow the panel rather than shrinking the story or text.
            float height = shortPortrait ? 1068f : portrait ? 860f : 256f;
            float lift = shortPortrait ? 104f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f + lift : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 382f + lift : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 178f + lift : 40f, 842f, portrait ? 316f : 84f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-216f, -44f),
                new Vector2(216f, -44f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = shortPortrait
                    ? new Vector2(0f, 30f - 144f * i)
                    : portrait ? new Vector2(0f, -114f - 84f * i) : legacyPositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 414f, shortPortrait ? 132f : portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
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
                SyncPagerPreservingFinishedState(wasFinishedBeforeLayout && !pager.HasMorePages);
                if (step == ST06HomecomingViewStep.ResolveChair ||
                    step == ST06HomecomingViewStep.Plane ||
                    step == ST06HomecomingViewStep.Pavilion ||
                    step == ST06HomecomingViewStep.Livelihood)
                    KeepFocus(choiceButtons[0]);
                else if (step == ST06HomecomingViewStep.PostResolution && !settling)
                    KeepFocus(choiceButtons[2]);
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
            $"{step}:{session.ChairResolution}:{session.HasUnremediatedCoverUpTrustLoss}:{session.WelcomeDinnerHeld}:{session.PlaneKeeper}:{session.PavilionRepair}:{session.Livelihood}:{dinnerJustHeld}:{remedyJustMade}:{planeJustKept}:{pavilionJustRepaired}:{livelihoodJustChosen}:{settling}";

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            Button focusChoice = null;
            switch (step)
            {
                case ST06HomecomingViewStep.ResolveChair:
                    heading.text = Copy("st06.taoji_homecoming.title.chair", zh);
                    // 二·旧铺: the walk over the two new bridges and Xiaoman
                    // at the door come first, then the chair she fixed wrong.
                    body.text = Copy("st06.taoji_homecoming.arrival.body", zh) +
                        Copy("st06.taoji_homecoming.chair.body", zh);
                    ShowChoice(0, Copy("st06.taoji_homecoming.choice.refund", zh));
                    ShowChoice(1, Copy("st06.taoji_homecoming.choice.teach", zh));
                    ShowChoice(2, Copy("st06.taoji_homecoming.choice.tell_herself", zh));
                    ShowChoice(3, Copy("st06.taoji_homecoming.choice.cover", zh));
                    focusChoice = choiceButtons[0];
                    break;

                case ST06HomecomingViewStep.PostResolution:
                    heading.text = Copy("st06.taoji_homecoming.title.shop", zh);
                    if (livelihoodJustChosen)
                        body.text = LivelihoodOutcome(zh);
                    else if (pavilionJustRepaired)
                        body.text = PavilionOutcome(zh);
                    else if (planeJustKept)
                        body.text = PlaneOutcome(zh);
                    else if (dinnerJustHeld)
                        body.text = WelcomeDinner(zh);
                    else if (remedyJustMade)
                        body.text = Copy("st06.taoji_homecoming.shop.owned_up", zh);
                    else
                        body.text = ChairOutcome(zh);

                    bool active = !settling;
                    if (session.HasUnremediatedCoverUpTrustLoss)
                        ShowChoice(0, Copy("st06.taoji_homecoming.choice.own_up", zh), active);
                    ShowChoice(1, Copy("st06.taoji_homecoming.choice.supper", zh), active && !session.WelcomeDinnerHeld);
                    ShowChoice(2, Copy("st06.taoji_homecoming.choice.leave", zh), active);
                    // One slot for whatever the days bring next: the night of
                    // the supper (三), then market day (五), then going back
                    // some days later (六).
                    if (LookInIsNext())
                        ShowChoice(3, Copy("st06.taoji_homecoming.choice.look_in", zh), active);
                    else if (session.PavilionRepair == ST06PavilionRepair.NotDecided)
                        ShowChoice(3, Copy("st06.taoji_homecoming.choice.market_day", zh), active);
                    else if (session.Livelihood == ST06Livelihood.NotDecided)
                        ShowChoice(3, Copy("st06.taoji_homecoming.choice.come_back", zh), active);
                    if (active)
                        focusChoice = choiceButtons[2];
                    break;

                case ST06HomecomingViewStep.Plane:
                    heading.text = Copy("st06.taoji_homecoming.title.plane", zh);
                    body.text = Copy("st06.taoji_homecoming.plane.body", zh);
                    ShowChoice(0, Copy("st06.taoji_homecoming.choice.plane_talk", zh));
                    ShowChoice(1, Copy("st06.taoji_homecoming.choice.plane_family", zh));
                    ShowChoice(2, Copy("st06.taoji_homecoming.choice.plane_oil", zh));
                    focusChoice = choiceButtons[0];
                    break;

                case ST06HomecomingViewStep.Pavilion:
                    heading.text = Copy("st06.taoji_homecoming.title.pavilion", zh);
                    body.text = Copy("st06.taoji_homecoming.pavilion.body", zh);
                    ShowChoice(0, Copy("st06.taoji_homecoming.choice.pavilion_keep", zh));
                    ShowChoice(1, Copy("st06.taoji_homecoming.choice.pavilion_rebuild", zh));
                    ShowChoice(2, Copy("st06.taoji_homecoming.choice.pavilion_theirs", zh));
                    focusChoice = choiceButtons[0];
                    break;

                case ST06HomecomingViewStep.Livelihood:
                    heading.text = Copy("st06.taoji_homecoming.title.livelihood", zh);
                    body.text = Copy("st06.taoji_homecoming.livelihood.body", zh);
                    ShowChoice(0, Copy("st06.taoji_homecoming.choice.livelihood_partner", zh));
                    ShowChoice(1, Copy("st06.taoji_homecoming.choice.livelihood_stall", zh));
                    ShowChoice(2, Copy("st06.taoji_homecoming.choice.livelihood_travel", zh));
                    focusChoice = choiceButtons[0];
                    break;

                case ST06HomecomingViewStep.Completed:
                    heading.text = Copy("st06.taoji_homecoming.title.stage", zh);
                    body.text = Copy("st06.taoji_homecoming.stage.body", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (focusChoice != null)
                KeepFocus(focusChoice);
        }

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

        // How the chair was settled with the old customer.
        private string ChairOutcome(bool zh)
        {
            switch (session.ChairResolution)
            {
                case ST06ChairResolution.RefundAndRebuild:
                    return Copy("st06.taoji_homecoming.repair.refund", zh);
                case ST06ChairResolution.TeachJointTogether:
                    return Copy("st06.taoji_homecoming.repair.teach", zh);
                case ST06ChairResolution.CoverUp:
                    if (session.HasUnremediatedCoverUpTrustLoss)
                        return Copy("st06.taoji_homecoming.repair.cover", zh);
                    return Copy("st06.taoji_homecoming.repair.cover_owned_up", zh);
                default:
                    return Copy("st06.taoji_homecoming.repair.tell_herself", zh);
            }
        }

        private bool LookInIsNext() =>
            session.WelcomeDinnerHeld && session.PlaneKeeper == ST06PlaneKeeper.NotDecided;

        // How the pavilion was repaired, the day it is decided.
        private string PavilionOutcome(bool zh)
        {
            switch (session.PavilionRepair)
            {
                case ST06PavilionRepair.RebuildMoveSignInside:
                    return Copy("st06.taoji_homecoming.pavilion.rebuilt", zh);
                case ST06PavilionRepair.TheirOwnCall:
                    return Copy("st06.taoji_homecoming.pavilion.theirs", zh);
                default:
                    return Copy("st06.taoji_homecoming.pavilion.kept", zh);
            }
        }

        // Who keeps the plane, the night it is decided.
        private string LivelihoodOutcome(bool zh)
        {
            switch (session.Livelihood)
            {
                case ST06Livelihood.RepairStallAcrossTheStreet:
                    return Copy("st06.taoji_homecoming.livelihood.stall", zh);
                case ST06Livelihood.TravelingMender:
                    return Copy("st06.taoji_homecoming.livelihood.travel", zh);
                default:
                    return Copy("st06.taoji_homecoming.livelihood.partner", zh);
            }
        }

        private string PlaneOutcome(bool zh)
        {
            switch (session.PlaneKeeper)
            {
                case ST06PlaneKeeper.SharedOnWorkbench:
                    return Copy("st06.taoji_homecoming.plane.shared", zh);
                case ST06PlaneKeeper.FatherKeepsIt:
                    return Copy("st06.taoji_homecoming.plane.father", zh);
                default:
                    return Copy("st06.taoji_homecoming.plane.taoji", zh);
            }
        }

        // The family's welcome supper, the evening it is held.
        private string WelcomeDinner(bool zh)
        {
            return Copy("st06.taoji_homecoming.supper.body", zh) +
                (taoJiReadTheDoorstepLetter != null && taoJiReadTheDoorstepLetter()
                    ? Copy("st06.taoji_homecoming.supper.doorstep_letter", zh)
                    : string.Empty) +
                Copy("st06.taoji_homecoming.supper.roll_name", zh);
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null)
            {
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                    choice = pager.NextButton;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (settling || index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable()) return;

            if (step == ST06HomecomingViewStep.ResolveChair && index >= 0 && index <= 3)
            {
                session.ResolveBrokenChair((ST06ChairResolution)(index + 1));
                step = ST06HomecomingViewStep.PostResolution;
                dinnerJustHeld = remedyJustMade = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                Refresh();
                return;
            }

            if (step == ST06HomecomingViewStep.Plane && index >= 0 && index <= 2)
            {
                if (session.TryKeepPlane((ST06PlaneKeeper)(index + 1)))
                {
                    step = ST06HomecomingViewStep.PostResolution;
                    planeJustKept = true;
                    dinnerJustHeld = remedyJustMade = pavilionJustRepaired = livelihoodJustChosen = false;
                }
                Refresh();
                return;
            }

            if (step == ST06HomecomingViewStep.Pavilion && index >= 0 && index <= 2)
            {
                if (session.TryRepairPavilion((ST06PavilionRepair)(index + 1)))
                {
                    step = ST06HomecomingViewStep.PostResolution;
                    pavilionJustRepaired = true;
                    dinnerJustHeld = remedyJustMade = planeJustKept = livelihoodJustChosen = false;
                }
                Refresh();
                return;
            }

            if (step == ST06HomecomingViewStep.Livelihood && index >= 0 && index <= 2)
            {
                if (session.TryChooseLivelihood((ST06Livelihood)(index + 1)))
                {
                    step = ST06HomecomingViewStep.PostResolution;
                    livelihoodJustChosen = true;
                    dinnerJustHeld = remedyJustMade = planeJustKept = pavilionJustRepaired = false;
                }
                Refresh();
                return;
            }

            if (step == ST06HomecomingViewStep.PostResolution && !settling)
            {
                if (index == 0 && session.TryRemediateCoverUp())
                {
                    remedyJustMade = true;
                    dinnerJustHeld = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                    Refresh();
                    return;
                }
                if (index == 1 && !session.WelcomeDinnerHeld)
                {
                    session.RecordWelcomeDinner();
                    dinnerJustHeld = true;
                    remedyJustMade = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                    Refresh();
                    return;
                }
                if (index == 3 && LookInIsNext())
                {
                    step = ST06HomecomingViewStep.Plane;
                    dinnerJustHeld = remedyJustMade = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                    Refresh();
                    return;
                }
                if (index == 3 && session.PavilionRepair == ST06PavilionRepair.NotDecided)
                {
                    step = ST06HomecomingViewStep.Pavilion;
                    dinnerJustHeld = remedyJustMade = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                    Refresh();
                    return;
                }
                if (index == 3 && session.Livelihood == ST06Livelihood.NotDecided)
                {
                    step = ST06HomecomingViewStep.Livelihood;
                    dinnerJustHeld = remedyJustMade = planeJustKept = pavilionJustRepaired = livelihoodJustChosen = false;
                    Refresh();
                    return;
                }
                if (index == 2)
                {
                    settling = true;
                    Refresh();
                    try
                    {
                        onSettleRequested?.Invoke(session);
                        if (session.IsSettled)
                        {
                            step = ST06HomecomingViewStep.Completed;
                            onSettleRequested = null;
                        }
                    }
                    finally
                    {
                        settling = false;
                        if (!disposed) Refresh();
                    }
                }
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onSettleRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
