using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>West Lane and the harbor office are one stop but two places to walk to.</summary>
    public enum M16WestLanePart
    {
        Both,
        WestLane,
        HarborOffice
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M16 ("一个普通的下午").
    /// Drives the pressure-free afternoon harbor walk, desk register &amp; eligible
    /// delivered letters (never fabricating letters for uncompleted cases), and
    /// final evening standing spot with respect_agency closing line (or silent
    /// harbor fade-out if Shen Li declined to meet), supporting ZH/EN.
    /// </summary>
    public sealed class M16EpilogueView : IDisposable
    {
        private static readonly M16DeliveredLettersFlags[] LetterOrder =
        {
            M16DeliveredLettersFlags.RC01ChenYan,
            M16DeliveredLettersFlags.RC02ZhengYuan,
            M16DeliveredLettersFlags.RC03Baiji,
            M16DeliveredLettersFlags.RC04DingYue,
            M16DeliveredLettersFlags.RC05ThirdSquad,
            M16DeliveredLettersFlags.ST01LiuLing,
            M16DeliveredLettersFlags.ST02RiverLanterns,
            M16DeliveredLettersFlags.ST03Bathhouse,
            M16DeliveredLettersFlags.ST04EchoValley,
            M16DeliveredLettersFlags.ST05TwoDoors,
            M16DeliveredLettersFlags.ST06TaoJi
        };

        private readonly GameObject canvasObject;
        private readonly Canvas canvas;
        private readonly RectTransform panel;
        private readonly RectTransform border;
        private readonly RectTransform backing;
        private bool narrowViewport;
        private bool shortPortraitViewport;
        private enum ChoiceLayout { Default, PortraitAfternoon, PortraitDesk, PortraitEvening, ShortPortraitEvening, PortraitCompleted }
        private ChoiceLayout choiceLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly M16EpilogueSession session;
        private Action<M16StandingSpot> onStandingSpotSubmitted;
        private Action<M16EpilogueView> onEndingDismissed;
        private M16DeliveredLettersFlags lastReadLetter;
        // Presentation only: the place the player last walked to, and
        // whether the register is what lies open on the desk now.
        private M16WalkStops lastVisitedStop;
        private bool registerJustReviewed;
        private M16WestLanePart westLanePart;
        // Set while the player walks the town between the pages
        // (M16AfternoonWalk): places open by walking there, not by button.
        private Action walkOn;
        private bool hidden;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private Image portraitDeskNextHitArea;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        // In play, the closing page ignores its close control for a moment
        // after it (or its last page) appears, so mashed Submit / Pad A at
        // Instant text speed cannot skip the final line unread.
        private const float EndingDismissGraceSeconds = 0.5f;
        private float endingShownAt = float.NegativeInfinity;
        // Scoped test-only override for synthetic pagination stress; always null in production.
        private Func<string> deskBodyOverrideForTests;

        public M16EpilogueSession Session => session;
        public M16DeliveredLettersFlags LastReadLetter => lastReadLetter;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the epilogue and its letters a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button VisitWorkshopButton => choiceButtons[0];
        public Button VisitQiQueButton => choiceButtons[1];
        /// <summary>At Qi Que's table with the M04 cup: set it down to trade.</summary>
        public Button TradeInCupButton => choiceButtons[0];
        /// <summary>At Qi Que's table with the M04 cup: keep it in the bag.</summary>
        public Button KeepCupButton => choiceButtons[1];
        public Button VisitOulinAndWestLaneButton => choiceButtons[2];
        public Button ProceedToDeskButton => advanceButton;
        public Button ReadNextLetterButton => choiceButtons[0];
        public Button ReviewRegisterButton => choiceButtons[1];
        public Button StepOutsideButton => advanceButton;
        public Button PierButton => choiceButtons[0];
        public Button SteleButton => choiceButtons[1];
        public Button WorkshopDoorButton => choiceButtons[2];
        public Button CloseEndingButton => advanceButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M16EpilogueView(
            Transform parent,
            M16EpilogueSession session,
            Action<M16StandingSpot> onStandingSpotSubmitted,
            Action<M16EpilogueView> onEndingDismissed = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onStandingSpotSubmitted = onStandingSpotSubmitted ??
                throw new ArgumentNullException(nameof(onStandingSpotSubmitted));
            this.onEndingDismissed = onEndingDismissed;

            canvas = RpgUiTheme.CreateScreenCanvas(parent, "M16 epilogue canvas", 162);
            canvasObject = canvas.gameObject;

            var holder = new GameObject("M16 epilogue bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            border = RpgUiTheme.CreatePanel(panel, "M16 epilogue border",
                new Vector2(904f, 256f), new Color(0.66f, 0.59f, 0.46f, 1f)).rectTransform;
            backing = RpgUiTheme.CreatePanel(panel, "M16 epilogue backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-110f, 102f), new Vector2(620f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            advanceButton = RpgUiTheme.CreateButton(
                panel, "M16 epilogue advance button", new Vector2(312f, 102f),
                new Vector2(218f, 28f), 12, out advanceLabel);
            advanceButton.onClick.AddListener(HandleAdvanceClick);

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 22f), new Vector2(842f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M16 epilogue choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The afternoon and its letters are read a page at a time at the
            // body's own size (no best-fit shrinking); the choices wait for
            // the last page. The heading doubles as Shen Li's nameplate.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾");
            // Each spoken line gets its own page, so the nameplate turns to
            // Shen Li while she speaks.
            pager.SpeakerPages = true;
            // Keep the original 88px reading area and put the next-page
            // control in the reserved space below the text.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(advanceButton);
            pager.PageTurned += HandlePageTurned;
            if (session.Phase == M16Phase.Completed)
                endingShownAt = Time.unscaledTime;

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
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 pager.PageIndex > 0);
            narrowViewport = aspect <= 0.60f;
            shortPortraitViewport = narrowViewport && aspect >= 0.50f;
            if (ApplyChoiceLayout())
            {
                if (sameRenderedPassage)
                {
                    SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    if (!submitting)
                        FocusFirstInteractable();
                }
                else
                {
                    pager?.Sync();
                }
            }
        }

        private bool ApplyChoiceLayout()
        {
            var layout = !narrowViewport ? ChoiceLayout.Default :
                session.Phase == M16Phase.AfternoonWalk ? ChoiceLayout.PortraitAfternoon :
                session.Phase == M16Phase.DeskLettersAndRegister ? ChoiceLayout.PortraitDesk :
                session.Phase == M16Phase.FinalStandingAndFadeOut ?
                    (shortPortraitViewport ? ChoiceLayout.ShortPortraitEvening : ChoiceLayout.PortraitEvening) :
                ChoiceLayout.PortraitCompleted;
            if (choiceLayout == layout)
                return false;
            choiceLayout = layout;
            bool afternoon = layout == ChoiceLayout.PortraitAfternoon;
            bool desk = layout == ChoiceLayout.PortraitDesk;
            bool shortEvening = layout == ChoiceLayout.ShortPortraitEvening;
            bool evening = shortEvening || layout == ChoiceLayout.PortraitEvening;
            bool completed = layout == ChoiceLayout.PortraitCompleted;
            bool portrait = layout != ChoiceLayout.Default;

            float panelHeight = afternoon ? 820f : evening ? (shortEvening ? 880f : 704f) : desk ? 600f : completed ? 520f : 256f;
            panel.sizeDelta = border.sizeDelta = new Vector2(904f, panelHeight);
            backing.sizeDelta = panel.sizeDelta - new Vector2(4f, 4f);
            panel.anchoredPosition = new Vector2(0f, panelHeight / 2f + 10f);
            float headingY = afternoon ? 360f : evening ? (shortEvening ? 393f : 305f) : desk ? 249f : completed ? 209f : 102f;
            Place(heading.rectTransform, portrait ? 0f : -110f, headingY,
                portrait ? 842f : 620f, portrait ? 62f : 28f);
            float bodyY = afternoon ? 174f : evening ? (shortEvening ? 202f : 130f) : desk ? 65f : completed ? 25f : 22f;
            float bodyH = afternoon ? 292f : evening ? 288f : (desk || completed) ? 276f : 120f;
            Place(body.rectTransform, 0f, bodyY, 842f, bodyH);
            SetType(heading, portrait ? 32 : 19);
            SetType(body, portrait ? 29 : 15);

            bool fullWidthAdvance = afternoon || desk || completed;
            float advanceY = afternoon ? -302f : desk ? -238f : completed ? -194f : 102f;
            Place((RectTransform)advanceButton.transform, fullWidthAdvance ? 0f : 312f,
                advanceY, fullWidthAdvance ? 842f : 218f, fullWidthAdvance ? 80f : 28f);
            // The final screen has a single action; let it stand apart from reading text.
            SetType(advanceLabel, completed ? 36 : fullWidthAdvance ? 30 : 12);
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                if (afternoon)
                {
                    Place(rect, 0f, -32f - i * 86f, 842f, 72f);
                    SetType(choiceLabels[i], 30);
                }
                else if (evening)
                {
                    // 132 canvas units give a 44 px target at 320 px width.
                    // Grow only the final short-portrait footer; leave
                    // the body dimensions and other phases unchanged.
                    if (shortEvening)
                        Place(rect, 0f, -42f - i * 147f, 842f, 132f);
                    else
                        Place(rect, 0f, -90f - i * 87f, 842f, 72f);
                    SetType(choiceLabels[i], 30);
                }
                else if (desk && i < 2)
                {
                    Place(rect, -217f + 434f * i, -144f, 414f, 76f);
                    SetType(choiceLabels[i], 28);
                }
                else
                {
                    Place(rect, -282f + 282f * i, -72f, 272f, 38f);
                    SetType(choiceLabels[i], 13);
                }
            }

            // The shared pager reserves 32 units and positions Next at bottom+12.
            // Its 38-unit rect stops below the printed body and above the choices.
            if (pager != null)
            {
                var next = (RectTransform)pager.NextButton.transform;
                next.sizeDelta = new Vector2(portrait ? 124f : 64f, portrait ? 38f : 26f);
                var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    // The portrait counter font needs 120 logical units for
                    // two-digit page numbers. Leave 122 for the label inside
                    // the unchanged 124-unit target; keep normal wrapping.
                    nextLabel.verticalOverflow = portrait ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(1f, 1f) : new Vector2(8f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-1f, -1f) : new Vector2(-8f, -2f);
                }
                ConfigureDeskNextHitArea(next, portrait);
            }
            return true;
        }

        // The 38-unit visual pager is about 13 px high at 320 px wide.
        // Keep the ink and counter exactly where they are, and use the
        // otherwise empty footer below it across portrait phases for 44 px pointer hits while reading.
        private void ConfigureDeskNextHitArea(RectTransform next, bool enabled)
        {
            if (portraitDeskNextHitArea == null && enabled)
            {
                var target = new GameObject("M16 portrait desk page tap area",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                target.transform.SetParent(next, false);
                target.transform.SetAsFirstSibling();
                portraitDeskNextHitArea = target.GetComponent<Image>();
                portraitDeskNextHitArea.color = Color.clear;
                portraitDeskNextHitArea.raycastTarget = true;
                portraitDeskNextHitArea.canvasRenderer.cullTransparentMesh = false;
                var rect = portraitDeskNextHitArea.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(132f, 132f);
            }
            if (portraitDeskNextHitArea != null)
                portraitDeskNextHitArea.gameObject.SetActive(enabled);
        }

        private static void SetType(Text text, int size)
        {
            text.fontSize = size;
            text.resizeTextMaxSize = size;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            ApplyChoiceLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = advanceLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }
            advanceButton.gameObject.SetActive(false);
            advanceButton.interactable = false;

            switch (session.Phase)
            {
                case M16Phase.AfternoonWalk:
                    heading.text = Copy("m16.epilogue.title.afternoon", zh);
                    body.text = FormatAfternoonBody(zh);
                    if (session.QiQueCupPending)
                    {
                        ShowChoice(0, Copy("m16.epilogue.choice.cup_trade_in", zh), true);
                        ShowChoice(1, Copy("m16.epilogue.choice.cup_keep", zh), true);
                        break;
                    }
                    if (walkOn != null)
                    {
                        ShowChoice(0, Copy("m16.epilogue.walk.go_on", zh));
                        break;
                    }
                    ShowChoice(0, Copy("m16.epilogue.choice.workshop", zh),
                        (session.StopsVisited & M16WalkStops.WorkshopStop) == 0);
                    ShowChoice(1, Copy("m16.epilogue.choice.warehouse", zh),
                        (session.StopsVisited & M16WalkStops.QiQueWarehouseStop) == 0);
                    bool oulinDone = (session.StopsVisited & M16WalkStops.OulinDinnerTableStop) != 0;
                    bool westDone = (session.StopsVisited & M16WalkStops.WestLaneAndHarborOfficeStop) != 0;
                    ShowChoice(2,
                        !oulinDone
                            ? Copy("m16.epilogue.choice.east_lane", zh)
                            : Copy("m16.epilogue.choice.west_lane", zh),
                        !oulinDone || !westDone);
                    ShowAdvance(Copy("m16.epilogue.choice.desk", zh));
                    break;

                case M16Phase.DeskLettersAndRegister:
                    heading.text = Copy("m16.epilogue.title.desk", zh);
                    M16DeliveredLettersFlags nextLetter = FindNextUnreadLetter();
                    body.text = deskBodyOverrideForTests != null
                        ? deskBodyOverrideForTests()
                        : FormatDeskBody(nextLetter, zh);
                    bool receivedAnyLetters = session.EligibleLetters != M16DeliveredLettersFlags.None;
                    ShowChoice(0, receivedAnyLetters
                        ? FormatNextLetterButtonLabel(nextLetter, zh)
                        : Copy("m16.epilogue.choice.no_letters", zh),
                        nextLetter != M16DeliveredLettersFlags.None);
                    ShowChoice(1, Copy("m16.epilogue.choice.register", zh),
                        !session.DeskRegisterReviewed);
                    int unreadLetters = CountUnreadDeliveredLetters();
                    ShowAdvance(unreadLetters > 0
                        ? string.Format(Copy("m16.epilogue.choice.step_outside_unread", zh), unreadLetters)
                        : Copy("m16.epilogue.choice.step_outside", zh));
                    break;

                case M16Phase.FinalStandingAndFadeOut:
                    heading.text = Copy("m16.epilogue.title.harbor_evening", zh);
                    body.text = FormatClosingBody(zh);
                    if (walkOn != null)
                    {
                        ShowChoice(0, Copy("m16.epilogue.walk.go_on", zh), !submitting);
                        break;
                    }
                    ShowChoice(0, Copy("m16.epilogue.choice.dock", zh), !submitting);
                    ShowChoice(1, Copy("m16.epilogue.choice.stele", zh), !submitting);
                    ShowChoice(2, Copy("m16.epilogue.choice.workshop_door", zh), !submitting);
                    break;

                case M16Phase.Completed:
                    heading.text = Copy("m16.epilogue.title.evening", zh);
                    body.text = FormatCompletedBody(zh) + Copy("m16.epilogue.the_end", zh);
                    ShowAdvance(Copy("m16.epilogue.choice.close", zh));
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (!submitting)
                FocusFirstInteractable();
        }

        private string CurrentPassageKey()
        {
            int overrideKey = deskBodyOverrideForTests != null
                ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(deskBodyOverrideForTests)
                : 0;
            return $"{session.Phase}:{lastVisitedStop}:{westLanePart}:{lastReadLetter}:{registerJustReviewed}:{FindNextUnreadLetter()}:{session.StandingSpot}:{overrideKey}";
        }

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool finishedCurrentPassage =
                samePassage &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            if (finishedCurrentPassage)
                completedPassageKey = passageKey;
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || finishedCurrentPassage);
            pager.Sync();
            if (restoreFinishedPager)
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

        // The last line follows where the player chose to stand, and whether
        // Shen Li is still walking home with them.
        private string FormatCompletedBody(bool zh)
        {
            bool shenLiStayed = session.ShenLiWillingToMeet &&
                session.ClosingTone != M16RespectAgencyTone.PartedWaysWithClosure &&
                session.ClosingTone != M16RespectAgencyTone.ShenLiDeclinedMeeting;
            if (!shenLiStayed)
                return Copy("m16.epilogue.completed.body", zh);
            if (session.ClosingTone == M16RespectAgencyTone.NeutralMixedExperience)
            {
                switch (session.StandingSpot)
                {
                    case M16StandingSpot.PierSeaBreeze:
                        return Copy("m16.epilogue.completed.together_dock", zh);
                    case M16StandingSpot.MemorialSteleSunset:
                        return Copy("m16.epilogue.completed.together_stele", zh);
                    case M16StandingSpot.WorkshopDoorway:
                        return Copy("m16.epilogue.completed.together_workshop", zh);
                    default:
                        return Copy("m16.epilogue.completed.together", zh);
                }
            }
            switch (session.StandingSpot)
            {
                case M16StandingSpot.PierSeaBreeze:
                    return Copy("m16.epilogue.completed.alone_dock", zh);
                case M16StandingSpot.MemorialSteleSunset:
                    return Copy("m16.epilogue.completed.alone_stele", zh);
                case M16StandingSpot.WorkshopDoorway:
                    return Copy("m16.epilogue.completed.alone_workshop", zh);
                default:
                    return Copy("m16.epilogue.completed.follow", zh);
            }
        }

        // The walk itself: the harbor at first, then whichever place the
        // player last walked to (only that place, so the pager does not
        // replay the opening after every stop).
        // Tao Ji's wood rack leans by the door of the open workshop only
        // when ST-06 was played and she stayed home (SCENE_SCRIPT_M16 二).
        // The workshop copy itself is unchanged; the rack line goes in after
        // the given number of lines.
        private string WithTaoJiWoodRack(string workshop, int afterLines, bool zh)
        {
            if (!session.TaoJiLeftWoodRack || string.IsNullOrEmpty(workshop))
                return workshop;
            return InsertLineAfter(workshop, afterLines,
                Copy("m16.epilogue.afternoon.taoji_wood_rack", zh));
        }

        // SCENE_SCRIPT_M16 二·小七写名: the open workshop's second line (a
        // name chalked crooked on the wall) becomes Xiaoqi's own scene when he
        // chose a name at M15; with no name of his own, nobody writes one for
        // him and the line is left out. The wood rack follows either way.
        private string WithXiaoqiAndWoodRack(string workshop, bool zh)
        {
            if (string.IsNullOrEmpty(workshop))
                return workshop;
            var lines = new System.Collections.Generic.List<string>(workshop.Split('\n'));
            int afterLines = 2;
            if (lines.Count > 1)
            {
                if (session.XiaoqiChoseHisName)
                {
                    string xiaoqi = Copy("m16.epilogue.afternoon.workshop_xiaoqi", zh);
                    lines[1] = xiaoqi;
                    afterLines = 1 + xiaoqi.Split('\n').Length;
                }
                else
                {
                    lines.RemoveAt(1);
                    afterLines = 1;
                }
            }
            return WithTaoJiWoodRack(string.Join("\n", lines), afterLines, zh);
        }

        private static string InsertLineAfter(string text, int afterLines, string line)
        {
            if (string.IsNullOrEmpty(line))
                return text;
            int index = 0;
            for (int i = 0; i < afterLines; i++)
            {
                int next = text.IndexOf('\n', index);
                if (next < 0)
                    return text + "\n" + line;
                index = next + 1;
            }
            return text.Substring(0, index) + line + "\n" + text.Substring(index);
        }

        private string FormatAfternoonBody(bool zh)
        {
            switch (lastVisitedStop)
            {
                case M16WalkStops.WorkshopStop:
                    if (session.ShenLiWillingToMeet &&
                        session.ClosingTone != M16RespectAgencyTone.PartedWaysWithClosure)
                    {
                        // After the name on the wall, before Shen Li comes out.
                        return WithXiaoqiAndWoodRack(Copy("m16.epilogue.afternoon.workshop_open", zh), zh);
                    }
                    if (session.ShenLiWillingToMeet)
                    {
                        // After the sign and the winch, before Shen Li looks up.
                        return WithTaoJiWoodRack(Copy("m16.epilogue.afternoon.workshop_busy", zh), 1, zh);
                    }
                    return Copy("m16.epilogue.afternoon.workshop_closed", zh);

                case M16WalkStops.QiQueWarehouseStop:
                    return FormatWarehouseBody(zh);

                case M16WalkStops.OulinDinnerTableStop:
                    // SCENE_SCRIPT_M16 一·欧林家的饭桌.
                    return Copy("m16.epilogue.afternoon.east_lane_oulin", zh) + "\n" +
                        (session.RuiyaAtOulinsTable
                            ? Copy("m16.epilogue.afternoon.east_lane_ruiya", zh) + "\n"
                            : string.Empty) +
                        (session.LiangFishOnTheTable
                            ? Copy("m16.epilogue.afternoon.east_lane_liang_fish", zh) + "\n"
                            : string.Empty) +
                        Copy("m16.epilogue.afternoon.east_lane_sit_down", zh);

                case M16WalkStops.WestLaneAndHarborOfficeStop:
                    // SCENE_SCRIPT_M16 一·西巷: the iron box by the M15 pension
                    // closure, Xiaodou's line by what M04 taught her.
                    if (westLanePart == M16WestLanePart.HarborOffice)
                        return FormatHarborOffice(zh);
                    return Copy("m16.epilogue.afternoon.west_lane_quilts", zh) +
                        Copy(session.PensionReconciled
                            ? "m16.epilogue.afternoon.west_lane_box_reconciled"
                            : "m16.epilogue.afternoon.west_lane_box_closed", zh) + "\n" +
                        Copy(session.XiaodouKnowsTheRealLine
                            ? "m16.epilogue.afternoon.west_lane_xiaodou_rope"
                            : "m16.epilogue.afternoon.west_lane_xiaodou_stage", zh) +
                        (westLanePart == M16WestLanePart.WestLane ? string.Empty : "\n" + FormatHarborOffice(zh));

                default:
                    return Copy("m16.epilogue.afternoon.free", zh) +
                        (session.ShoreWarehousesSeized
                            ? "\n" + Copy("m16.epilogue.afternoon.warehouses_seized", zh)
                            : string.Empty);
            }
        }

        // SCENE_SCRIPT_M16 一·港务署和案卷: Han Qiao by the M10 battle-report
        // choice, Yi Lei's two files by Rus's M07 fate and Yida's testimony.
        private string FormatHarborOffice(bool zh)
        {
            string text = Copy(session.HanQiaoLostHisSeat
                ? "m16.epilogue.afternoon.office_han_empty_desk"
                : "m16.epilogue.afternoon.office_han_register", zh);
            // 分岔: once he has lost the chair, the desk is empty because the
            // hearing is on, and the ransomed who were willing wait outside.
            if (session.HanQiaoLostHisSeat)
                text += "\n" + Copy("m16.epilogue.afternoon.office_han_hearing", zh);
            else if (session.HanLedgerUse == M10HanLedgerUse.TradeForConcessions)
                text += Copy("m16.epilogue.afternoon.office_han_notice", zh);
            else if (session.HanLedgerUse == M10HanLedgerUse.KeepConfidential)
                text += Copy("m16.epilogue.afternoon.office_han_favour", zh);
            text += "\n" + Copy("m16.epilogue.afternoon.office_yi_lei_files", zh);
            switch (session.RusFate)
            {
                case M07RusFate.Arrested:
                    text += Copy("m16.epilogue.afternoon.office_rus_arrested", zh);
                    break;
                case M07RusFate.Fled:
                    text += Copy("m16.epilogue.afternoon.office_rus_fled", zh);
                    break;
                case M07RusFate.LostContract:
                    text += Copy("m16.epilogue.afternoon.office_rus_lost_contract", zh);
                    break;
                case M07RusFate.Sheltered:
                    text += Copy("m16.epilogue.afternoon.office_rus_sheltered", zh);
                    break;
            }
            // 易达: only his verified whereabouts; helping open the gate neither
            // clears him nor is erased.
            if (session.YidaTestimonyInFile)
                text += Copy("m16.epilogue.afternoon.office_yida", zh);
            else if (session.YidaChoice == M07YidaChoice.TakeAlong)
                text += Copy("m16.epilogue.afternoon.office_yida_took_along", zh);
            else if (session.YidaChoice == M07YidaChoice.LeaveBehind)
                text += Copy("m16.epilogue.afternoon.office_yida_left_behind", zh);
            string luJun;
            switch (session.LuJunDisposition)
            {
                case M14LuJunDisposition.WithdrewWithVolunteers:
                    luJun = "m16.epilogue.afternoon.office_lu_jun_withdrew";
                    break;
                case M14LuJunDisposition.RelievedOfCommand:
                    luJun = "m16.epilogue.afternoon.office_lu_jun_relieved";
                    break;
                case M14LuJunDisposition.Detained:
                    luJun = "m16.epilogue.afternoon.office_lu_jun_detained";
                    break;
                default:
                    luJun = "m16.epilogue.afternoon.office_lu_jun";
                    break;
            }
            text += Copy(luJun, zh);
            if (session.LuJunRemembersBrokenPromise)
                text += Copy("m16.epilogue.afternoon.office_lu_jun_promise", zh);
            return text + "\n" + Copy("m16.epilogue.afternoon.office_yi_lei_line", zh);
        }

        // SCENE_SCRIPT_M16 一·祁雀: she is at her table stamping the ledger;
        // the cup lines follow only when the M04 cup is still in your bag.
        private string FormatWarehouseBody(bool zh)
        {
            string text = Copy("m16.epilogue.afternoon.warehouse_qi_que", zh);
            if (session.QiQuePaidLate)
                text += "\n" + Copy("m16.epilogue.afternoon.warehouse_paid_late", zh);
            if (session.QiQueLoanCalledIn)
                text += "\n" + Copy("m16.epilogue.afternoon.warehouse_loan_called_in", zh);
            if (!session.CarriesQiQueCup)
                return text;
            switch (session.QiQueCupChoice)
            {
                case M16QiQueCupChoice.TradedIn:
                    return text + "\n" + Copy("m16.epilogue.afternoon.cup_traded_in", zh);
                case M16QiQueCupChoice.KeptInBag:
                    return text + "\n" + Copy("m16.epilogue.afternoon.cup_kept", zh);
                default:
                    return text + "\n" + Copy("m16.epilogue.afternoon.cup_in_bag", zh);
            }
        }

        // M15 二·最后一页: your own name, and how you answered to it.
        private string OwnPageKey()
        {
            if (session.IdentityResponse != M15FinalIdentityResponse.PublicTrueName)
                return "m16.epilogue.desk.own_page_private";
            switch (session.RollCallReader)
            {
                case M15RollCallReader.HanQiao:
                    return "m16.epilogue.desk.own_page_han";
                case M15RollCallReader.AuntJiang:
                    return "m16.epilogue.desk.own_page_jiang";
                default:
                    return "m16.epilogue.desk.own_page_self";
            }
        }

        private string FormatDeskBody(M16DeliveredLettersFlags nextLetter, bool zh)
        {
            bool anyLetters = session.EligibleLetters != M16DeliveredLettersFlags.None;
            string tail = !anyLetters
                ? Copy("m16.epilogue.desk.no_letters", zh)
                : nextLetter != M16DeliveredLettersFlags.None
                    ? Copy("m16.epilogue.desk.unopened", zh)
                    : Copy("m16.epilogue.desk.all_read", zh);

            if (registerJustReviewed)
            {
                bool knowsLinSu = (session.EligibleLetters & M16DeliveredLettersFlags.RC01ChenYan) != 0;
                // Only the hands that actually wrote on a settled case's page.
                bool baiji = (session.EligibleLetters & M16DeliveredLettersFlags.RC03Baiji) != 0;
                bool reef = (session.EligibleLetters & M16DeliveredLettersFlags.RC04DingYue) != 0;
                string register = Copy("m16.epilogue.desk.register", zh) +
                      (knowsLinSu ? Copy("m16.epilogue.desk.register_lin_su", zh) : string.Empty) +
                      (baiji ? Copy("m16.epilogue.desk.register_chairman_luo", zh) : string.Empty) +
                      (reef ? Copy("m16.epilogue.desk.register_fisherwoman", zh) : string.Empty) +
                      Copy("m16.epilogue.desk.register_next_time", zh) +
                      Copy(OwnPageKey(), zh);
                return register + "\n" + tail;
            }

            if (!anyLetters)
                return Copy("m16.epilogue.desk.back_empty", zh);

            if (lastReadLetter != M16DeliveredLettersFlags.None)
                return FormatDeliveredLetterBody(lastReadLetter, zh) + "\n" + tail;

            return nextLetter != M16DeliveredLettersFlags.None
                ? Copy("m16.epilogue.desk.back_mail", zh)
                : tail;
        }

        private string FormatNextLetterButtonLabel(M16DeliveredLettersFlags nextLetter, bool zh)
        {
            switch (nextLetter)
            {
                case M16DeliveredLettersFlags.RC01ChenYan:
                    switch (session.ChenYanLetterOutcome)
                    {
                        case RC01ChenYanOutcome.KeepMarkedDead:
                            return Copy("m16.epilogue.letter_button.white_reed_parcel", zh);
                        case RC01ChenYanOutcome.RestoreLivingName:
                            return Copy("m16.epilogue.letter_button.chen_yan", zh);
                        default:
                            return Copy("m16.epilogue.letter_button.white_reed_news", zh);
                    }
                case M16DeliveredLettersFlags.RC02ZhengYuan:
                    switch (session.BorrowedNameLetterResolution)
                    {
                        case RC02Resolution.AdoptAsShiLeng:
                            return Copy("m16.epilogue.letter_button.shi_leng", zh);
                        case RC02Resolution.ExposeImpostor:
                            return Copy("m16.epilogue.letter_button.yi_lei", zh);
                        case RC02Resolution.AllowByException:
                            return Copy("m16.epilogue.letter_button.pass_receipt", zh);
                        default:
                            return Copy("m16.epilogue.letter_button.jingwan", zh);
                    }
                case M16DeliveredLettersFlags.RC05ThirdSquad:
                    return Copy("m16.epilogue.letter_button.third_squad", zh);
                case M16DeliveredLettersFlags.ST02RiverLanterns:
                    return Copy("m16.epilogue.letter_button.two_lamps", zh);
                case M16DeliveredLettersFlags.RC03Baiji:
                    return Copy(session.BaijiLetterResolution == RC03Resolution.SecretlyEvacuateLanRuo
                        ? "m16.epilogue.letter_button.baiji_receipt"
                        : session.LanRuoInLinchao
                            ? "m16.epilogue.letter_button.lan_ruo"
                            : "m16.epilogue.letter_button.baiji", zh);
                case M16DeliveredLettersFlags.RC04DingYue:
                    return Copy(session.DingYueLetterResolution == RC04Resolution.LeaveWithSignalBeacon
                        ? "m16.epilogue.letter_button.reef_beacon"
                        : "m16.epilogue.letter_button.ding_yue", zh);
                case M16DeliveredLettersFlags.ST03Bathhouse:
                    return Copy("m16.epilogue.letter_button.zhongling", zh);
                case M16DeliveredLettersFlags.ST01LiuLing:
                    return Copy("m16.epilogue.letter_button.liu_ling", zh);
                case M16DeliveredLettersFlags.ST05TwoDoors:
                    return Copy("m16.epilogue.letter_button.two_doors", zh);
                case M16DeliveredLettersFlags.ST04EchoValley:
                    return Copy("m16.epilogue.letter_button.echo_valley", zh);
                case M16DeliveredLettersFlags.ST06TaoJi:
                    return Copy("m16.epilogue.letter_button.tao_ji", zh);
                default:
                    return Copy("m16.epilogue.letter_button.all_read", zh);
            }
        }

        // SCENE_SCRIPT_M16 来信, ST-04: the corrected notice board comes in
        // every ending; the road follows the saved resolution, and stone is
        // mentioned only once it actually reached Linchao over a proven route.
        private string FormatEchoValleyLetter(bool zh)
        {
            string road;
            switch (session.EchoValleyLetterResolution)
            {
                case ST04RoadResolution.KillAdultsAndCloseWell:
                    road = "m16.epilogue.letter.echo_valley_short_road";
                    break;
                case ST04RoadResolution.PreserveRainWallAndCloseRoad:
                    road = session.EchoValleyLetterAlternativeRoute
                        ? "m16.epilogue.letter.echo_valley_closed_other_quarry"
                        : "m16.epilogue.letter.echo_valley_closed";
                    break;
                default:
                    road = "m16.epilogue.letter.echo_valley_long_road";
                    break;
            }
            string letter = Copy("m16.epilogue.letter.echo_valley_board", zh) + Copy(road, zh);
            if (session.EchoValleyLetterStoneDelivered)
                letter += Copy("m16.epilogue.letter.echo_valley_stone", zh);
            return letter;
        }

        // SCENE_SCRIPT_ST06 六·来信: the traveling mender grumbles about the
        // wood; a ticket back for the market only when she enclosed one; a
        // chair that was covered up and never put right still weighs on the shop.
        private string FormatTaoJiLetter(bool zh)
        {
            string letter = Copy("m16.epilogue.letter.tao_ji", zh);
            if (session.TaoJiLetterMarketTicket)
                letter += Copy("m16.epilogue.letter.tao_ji_ticket", zh);
            if (session.TaoJiLetterUnremediatedCoverUp)
                letter += Copy("m16.epilogue.letter.tao_ji_chairs", zh);
            return letter;
        }

        // M11: what you said to Hao Lie at the ticket table comes back in his
        // letter. Without a saved night at Huilan he writes nothing about it.
        private string HaoLieTicketsLine(bool zh)
        {
            switch (session.ThirdSquadAtHuilan)
            {
                case M11ThirdSquadConscriptionStance.RefusedForcedConscription:
                    return Copy("m16.epilogue.letter.third_squad_left_tickets", zh);
                case M11ThirdSquadConscriptionStance.ParticipatedInEnforcement:
                    return Copy("m16.epilogue.letter.third_squad_took_tickets", zh);
                default:
                    return string.Empty;
            }
        }

        private string FormatDeliveredLetterBody(M16DeliveredLettersFlags letter, bool zh)
        {
            switch (letter)
            {
                case M16DeliveredLettersFlags.RC01ChenYan:
                    // The saved case records the choice, not new-name approval
                    // or whether either household agreed to a later meeting.
                    switch (session.ChenYanLetterOutcome)
                    {
                        case RC01ChenYanOutcome.RestoreLivingName:
                            return Copy("m16.epilogue.letter.chen_yan", zh);
                        case RC01ChenYanOutcome.KeepMarkedDead:
                            return Copy("m16.epilogue.letter.white_reed_parcel", zh);
                        case RC01ChenYanOutcome.IssueNewReturneeName:
                            return Copy("m16.epilogue.letter.white_reed_register", zh);
                        default:
                            return Copy("m16.epilogue.letter.white_reed_unverified", zh);
                    }
                case M16DeliveredLettersFlags.RC02ZhengYuan:
                    switch (session.BorrowedNameLetterResolution)
                    {
                        case RC02Resolution.AdoptAsShiLeng:
                            return Copy("m16.epilogue.letter.shi_leng", zh) +
                                (session.ZhengYuanUnderTheSameRoof
                                    ? Copy("m16.epilogue.letter.shi_leng_zheng_yuan", zh)
                                    : string.Empty);
                        case RC02Resolution.ExposeImpostor:
                            return Copy("m16.epilogue.letter.yi_lei", zh);
                        case RC02Resolution.AllowByException:
                            return Copy("m16.epilogue.letter.jingwan_envelope", zh);
                        default:
                            return Copy("m16.epilogue.letter.jingwan", zh);
                    }
                case M16DeliveredLettersFlags.RC05ThirdSquad:
                    // RC05 records the chosen resolution, not a final census,
                    // post-war location, or actual delivery of the M10 supplies.
                    switch (session.ThirdSquadLetterResolution)
                    {
                        case RC05Resolution.CivilianPardon:
                            return Copy("m16.epilogue.letter.third_squad_pardon", zh);
                        case RC05Resolution.EnlistUnderLuJun:
                            return Copy("m16.epilogue.letter.third_squad_hao_lie", zh) + HaoLieTicketsLine(zh);
                        case RC05Resolution.ContinueSmuggling:
                            return Copy("m16.epilogue.letter.third_squad_mountains", zh);
                        default:
                            return Copy("m16.epilogue.letter.third_squad_later", zh);
                    }
                case M16DeliveredLettersFlags.ST02RiverLanterns:
                    switch (session.LanternLetterBidMode)
                    {
                        case ST02BidMode.IndependentWithSubcontract:
                            return Copy("m16.epilogue.letter.two_lamps_two", zh);
                        case ST02BidMode.JointBidWithWrittenTerms:
                            return Copy("m16.epilogue.letter.two_lamps_xie_wen", zh);
                        default:
                            return Copy("m16.epilogue.letter.two_lamps", zh);
                    }
                case M16DeliveredLettersFlags.RC03Baiji:
                    // RC-03 saves the chosen resolution; Lan Ruo's crossing
                    // and the training's actual end date are not tracked.
                    switch (session.BaijiLetterResolution)
                    {
                        case RC03Resolution.SecretlyEvacuateLanRuo:
                            return Copy("m16.epilogue.letter.baiji_receipt", zh);
                        case RC03Resolution.StayOneYearByConsent:
                            return Copy("m16.epilogue.letter.baiji_one_year", zh);
                        default:
                            return Copy(session.LanRuoInLinchao
                                ? "m16.epilogue.letter.baiji_lan_ruo"
                                : "m16.epilogue.letter.baiji_charter", zh);
                    }
                case M16DeliveredLettersFlags.RC04DingYue:
                    // No patrol roster or settled compensation is saved, so
                    // the beacon has no keeper and the talks are still open.
                    switch (session.DingYueLetterResolution)
                    {
                        case RC04Resolution.KillMimicBeastWithAyuanSong:
                        case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                            return Copy("m16.epilogue.letter.ding_yue_beast", zh);
                        case RC04Resolution.LeaveWithSignalBeacon:
                            return Copy("m16.epilogue.letter.reef_beacon", zh);
                        default:
                            return Copy("m16.epilogue.letter.ding_yue_ashore", zh);
                    }
                case M16DeliveredLettersFlags.ST03Bathhouse:
                    switch (session.BathhouseLetterChoice)
                    {
                        case ST03BathhouseChoice.ElderRunLaundryBackroom:
                            return Copy("m16.epilogue.letter.zhongling_backroom", zh);
                        case ST03BathhouseChoice.SellAndRelocateToCareHome:
                            return Copy("m16.epilogue.letter.zhongling_care_home", zh);
                        default:
                            return Copy("m16.epilogue.letter.zhongling_sign", zh);
                    }
                case M16DeliveredLettersFlags.ST04EchoValley:
                    return FormatEchoValleyLetter(zh);
                case M16DeliveredLettersFlags.ST06TaoJi:
                    return FormatTaoJiLetter(zh);
                case M16DeliveredLettersFlags.ST01LiuLing:
                    return Copy(session.LiuLingLetterTheater == ST01TheaterChoice.KeepContractAndHearResidents
                        ? "m16.epilogue.letter.liu_ling_grand_theater"
                        : "m16.epilogue.letter.liu_ling_small_stage", zh);
                case M16DeliveredLettersFlags.ST05TwoDoors:
                    // Keys, rooms and the studio as they agreed at supper,
                    // then how Cheng Wu's own call on the survey turned out.
                    return Copy(session.TwoDoorsLetterArrangement ==
                            ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio
                            ? "m16.epilogue.letter.two_doors_shared"
                            : "m16.epilogue.letter.two_doors_kept", zh) +
                        Copy(session.TwoDoorsLetterAssignment == ST05ChengAssignment.AcceptOutsideSurvey
                            ? "m16.epilogue.letter.two_doors_away"
                            : "m16.epilogue.letter.two_doors_local", zh);
                default:
                    return string.Empty;
            }
        }

        private string FormatSteleReadback(bool zh)
        {
            switch (session.SteleInscription)
            {
                case M15SteleInscription.CarveConsentedVerifiedNames:
                    return Copy("m16.epilogue.stele.carved", zh);
                case M15SteleInscription.AddReturnedAliveLine:
                    return Copy("m16.epilogue.stele.alive_line", zh);
                case M15SteleInscription.LeaveBlank:
                    return Copy("m16.epilogue.stele.blank", zh);
                default:
                    return string.Empty;
            }
        }

        // The last evening. Shen Li speaks only if she is willing to meet;
        // what she says follows how the player treated other people's choices.
        private string FormatClosingBody(bool zh)
        {
            string opening = Copy("m16.epilogue.closing.opening", zh);
            opening += FormatSteleReadback(zh);
            if (session.BridgeTruthPublished)
                opening += Copy("m16.epilogue.stele.still_asked", zh);
            opening += Copy("m16.epilogue.closing.stood", zh);
            string arrives = Copy("m16.epilogue.closing.arrives", zh);
            switch (session.ClosingTone)
            {
                case M16RespectAgencyTone.RespectedOthersChoices:
                    return opening + arrives + Copy("m16.epilogue.closing.respected", zh);
                case M16RespectAgencyTone.DecidedForOthersOften:
                    return opening + arrives + Copy("m16.epilogue.closing.decided", zh);
                case M16RespectAgencyTone.PartedWaysWithClosure:
                    return opening + Copy("m16.epilogue.closing.parted", zh);
                case M16RespectAgencyTone.NeutralMixedExperience:
                    return opening + arrives + Copy("m16.epilogue.closing.neutral", zh);
                default:
                    return opening + Copy("m16.epilogue.closing.alone", zh);
            }
        }

        private int CountUnreadDeliveredLetters()
        {
            int count = 0;
            M16DeliveredLettersFlags unread = session.EligibleLetters & ~session.LettersRead;
            // Count only the actual messages this desk can open, never infer
            // any from an unfinished story or unknown save capability bit.
            foreach (M16DeliveredLettersFlags letter in LetterOrder)
                if ((unread & letter) != 0)
                    count++;
            return count;
        }

        private M16DeliveredLettersFlags FindNextUnreadLetter()
        {
            for (int i = 0; i < LetterOrder.Length; i++)
            {
                M16DeliveredLettersFlags candidate = LetterOrder[i];
                if ((session.EligibleLetters & candidate) != 0 &&
                    (session.LettersRead & candidate) == 0)
                    return candidate;
            }
            return M16DeliveredLettersFlags.None;
        }

        // M9: copy lives in tools/localization/strings/m16_epilogue.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void ShowAdvance(string text)
        {
            advanceLabel.text = text;
            advanceButton.gameObject.SetActive(true);
            advanceButton.interactable = true;
        }

        // Read on before choosing: while the body has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        // ---- on foot (M16AfternoonWalk) ----

        /// <summary>From now on the places open by walking to them; "Walk on" closes the panel.</summary>
        public void BeginOnFoot(Action onWalkOn)
        {
            walkOn = onWalkOn ?? throw new ArgumentNullException(nameof(onWalkOn));
            Refresh();
        }

        /// <summary>Back to the panel's own buttons (the town is gone, or the epilogue is over).</summary>
        public void EndOnFoot()
        {
            if (walkOn == null)
                return;
            walkOn = null;
            if (session.Phase == M16Phase.AfternoonWalk)
                westLanePart = M16WestLanePart.Both;
            if (hidden)
                SetHidden(false);
            else
                Refresh();
        }

        /// <summary>The panel is put away while the player walks, and comes back where they stop.</summary>
        public void SetHidden(bool value)
        {
            if (disposed || IsDestroyedExternally() || hidden == value)
                return;
            hidden = value;
            canvas.enabled = !value;
            if (value)
            {
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                if (events != null && events.currentSelectedGameObject != null &&
                    events.currentSelectedGameObject.transform.IsChildOf(canvasObject.transform))
                    events.SetSelectedGameObject(null);
                return;
            }
            RpgInputAdapter.SetUiContext();
            Refresh();
        }

        /// <summary>The player walked up to a place: read what is there.</summary>
        public bool ShowStop(M16WalkStops stop, M16WestLanePart part)
        {
            if (disposed || walkOn == null || session.Phase != M16Phase.AfternoonWalk || session.QiQueCupPending ||
                ((session.StopsVisited & stop) == 0 && !session.TryVisitStop(stop)))
                return false;
            lastVisitedStop = stop;
            westLanePart = part;
            SetHidden(false);
            return true;
        }

        /// <summary>The player walked home: the desk and its letters.</summary>
        public bool GoHomeToDesk()
        {
            if (disposed || walkOn == null || !session.TryProceedToDesk())
                return false;
            SetHidden(false);
            return true;
        }

        /// <summary>The player stopped here for the evening.</summary>
        public void StandAt(M16StandingSpot spot)
        {
            if (disposed || walkOn == null || session.Phase != M16Phase.FinalStandingAndFadeOut)
                return;
            SetHidden(false);
            SubmitStandingSpot(spot);
        }

        private void SubmitStandingSpot(M16StandingSpot spot)
        {
            if (submitting) return;
            submitting = true;
            Refresh();
            try
            {
                onStandingSpotSubmitted?.Invoke(spot);
                if (session.IsCompleted)
                {
                    onStandingSpotSubmitted = null;
                    endingShownAt = Time.unscaledTime;
                }
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
            }
        }

        private void FocusFirstInteractable()
        {
            if (hidden)
                return;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i].IsActive() && choiceButtons[i].IsInteractable())
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
                    return;
                }
            }
            if (advanceButton.IsActive() && advanceButton.IsInteractable())
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advanceButton));
        }

        private void HandleAdvanceClick()
        {
            if (disposed || IsDestroyedExternally() || !canvas.isActiveAndEnabled || !advanceButton.IsActive() ||
                !advanceButton.IsInteractable())
                return;

            if (session.Phase == M16Phase.AfternoonWalk && session.TryProceedToDesk())
                Refresh();
            else if (session.Phase == M16Phase.DeskLettersAndRegister && session.TryStepOutsideForEvening())
                Refresh();
            else if (session.Phase == M16Phase.Completed)
            {
                if (Application.isPlaying)
                {
                    if (pager != null && pager.IsReading)
                    {
                        pager.Continue();
                        endingShownAt = Time.unscaledTime;
                        return;
                    }
                    if (Time.unscaledTime - endingShownAt < EndingDismissGraceSeconds)
                        return;
                }
                if (onEndingDismissed != null)
                    onEndingDismissed(this);
                else
                    Dispose();
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || !canvas.isActiveAndEnabled ||
                index < 0 || index >= choiceButtons.Length)
                return;
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case M16Phase.AfternoonWalk:
                    if (session.QiQueCupPending)
                    {
                        if (index < 2 && session.TryDecideQiQueCup(index == 0
                                ? M16QiQueCupChoice.TradedIn
                                : M16QiQueCupChoice.KeptInBag))
                            Refresh();
                        break;
                    }
                    if (walkOn != null)
                    {
                        walkOn();
                        break;
                    }
                    if (index == 0 && session.TryVisitStop(M16WalkStops.WorkshopStop))
                    {
                        lastVisitedStop = M16WalkStops.WorkshopStop;
                        Refresh();
                    }
                    else if (index == 1 && session.TryVisitStop(M16WalkStops.QiQueWarehouseStop))
                    {
                        lastVisitedStop = M16WalkStops.QiQueWarehouseStop;
                        Refresh();
                    }
                    else if (index == 2)
                    {
                        M16WalkStops stop = (session.StopsVisited & M16WalkStops.OulinDinnerTableStop) == 0
                            ? M16WalkStops.OulinDinnerTableStop
                            : M16WalkStops.WestLaneAndHarborOfficeStop;
                        if (session.TryVisitStop(stop))
                        {
                            lastVisitedStop = stop;
                            Refresh();
                        }
                    }
                    break;

                case M16Phase.DeskLettersAndRegister:
                    if (index == 0)
                    {
                        M16DeliveredLettersFlags next = FindNextUnreadLetter();
                        if (next != M16DeliveredLettersFlags.None && session.TryReadLetter(next))
                        {
                            lastReadLetter = next;
                            registerJustReviewed = false;
                            Refresh();
                        }
                    }
                    else if (index == 1 && session.TryReviewRegisterNotes())
                    {
                        registerJustReviewed = true;
                        Refresh();
                    }
                    break;

                case M16Phase.FinalStandingAndFadeOut:
                    if (walkOn != null)
                        walkOn();
                    else
                        SubmitStandingSpot((M16StandingSpot)(index + 1));
                    break;
            }
        }

        private void HandlePageTurned()
        {
            if (!disposed && !restoringFinishedPager && session.Phase == M16Phase.Completed)
                endingShownAt = Time.unscaledTime;
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || canvas == null || panel == null || heading == null || body == null ||
                advanceButton == null || advanceLabel == null)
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
            onStandingSpotSubmitted = null;
            onEndingDismissed = null;
            walkOn = null;
            if (pager != null)
                pager.PageTurned -= HandlePageTurned;
            RpgUiLocalization.Changed -= Refresh;
            if (advanceButton != null)
                advanceButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
