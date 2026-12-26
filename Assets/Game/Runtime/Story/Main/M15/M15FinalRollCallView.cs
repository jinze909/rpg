using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M15RollCallViewStep
    {
        SelectReader = 0,
        SelectIdentityResponse = 1,
        SelectSteleInscription = 2,
        Completed = 3
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M15 final memorial roll call
    /// and stele inscription. Steps through reader selection (Protagonist /
    /// Han Qiao / Aunt Jiang), public vs. private identity response, and stele
    /// inscription (disabling public name carving when consented verified count
    /// is zero, and displaying verified ST-04 Zhongling quarry stone when
    /// delivered), with retry-safe Makinom persistence and ZH/EN localization.
    /// </summary>
    public sealed class M15FinalRollCallView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private float viewportAspect;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button previousButton;
        private readonly Text previousLabel;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly M15FinalRollCallSession session;
        private readonly bool showZhonglingStone;
        private Action<M15RollCallReader, M15FinalIdentityResponse, M15SteleInscription> onRollCallSubmitted;
        private Action<M15FinalRollCallView> onEndingDismissed;
        private M15RollCallViewStep step;
        private M15RollCallReader selectedReader;
        private M15FinalIdentityResponse selectedIdentity;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        private readonly Text nextLabel;
        // In play, the ending page ignores Continue for a moment after it
        // (or its last page) appears, so a double click or mashed Submit
        // cannot close the stele result before it is read.
        private const float EndingDismissGraceSeconds = 0.5f;
        private float endingShownAt = float.NegativeInfinity;

        public M15FinalRollCallSession Session => session;
        public M15RollCallViewStep Step => step;
        public bool ShowZhonglingStone => showZhonglingStone;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the roll call a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button ProtagonistReaderButton => choiceButtons[0];
        public Button HanQiaoReaderButton => choiceButtons[1];
        public Button AuntJiangReaderButton => choiceButtons[2];
        public Button PublicTrueNameButton => choiceButtons[0];
        public Button PrivateCustodianButton => choiceButtons[1];
        public Button KeepOriginalSteleButton => choiceButtons[0];
        public Button AddReturnedAliveSteleButton => choiceButtons[1];
        public Button CarveNamesSteleButton => choiceButtons[2];
        public Button LeaveBlankSteleButton => choiceButtons[3];
        public Button PreviousStepButton => previousButton;
        /// <summary>Closes the roll call once its ending has been read.</summary>
        public Button CloseEndingButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M15FinalRollCallView(
            Transform parent,
            M15FinalRollCallSession session,
            Action<M15RollCallReader, M15FinalIdentityResponse, M15SteleInscription> onRollCallSubmitted,
            bool showZhonglingStone = false,
            Action<M15FinalRollCallView> onEndingDismissed = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onRollCallSubmitted = onRollCallSubmitted ??
                throw new ArgumentNullException(nameof(onRollCallSubmitted));
            this.showZhonglingStone = showZhonglingStone;
            this.onEndingDismissed = onEndingDismissed;
            step = session.IsCompleted
                ? M15RollCallViewStep.Completed
                : M15RollCallViewStep.SelectReader;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M15 final roll call canvas", 142).gameObject;

            var holder = new GameObject("M15 roll call bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M15 roll call border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M15 roll call backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-127f, 102f), new Vector2(588f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 24f), new Vector2(842f, 116f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-216f, -58f),
                new Vector2(216f, -58f),
                new Vector2(-216f, -101f),
                new Vector2(216f, -101f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M15 roll call choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            previousButton = RpgUiTheme.CreateButton(panel, "M15 previous choice",
                new Vector2(306f, 102f), new Vector2(230f, 30f), 14, out previousLabel);
            previousButton.onClick.AddListener(GoBackOneStep);

            // The roll call is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page. The
            // heading doubles as the nameplate while someone on the cast speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Aunt Jiang", "姜婶", "Han Qiao", "韩峤", "Xiaoqi", "小七", "Tao Ji", "陶霁", "Stonemason", "石匠", "Xiaodou", "小豆", "Shen Li", "沈砾", "Hao Lie", "郝烈", "Qi Que", "祁雀", "Oulin", "欧林", "A Yuan", "阿鸢", "Old woman", "老妇人", "Ruiya", "蕊亚", "Yida", "易达", "Uncle Liang", "梁伯", "Chen Yan", "陈砚", "Ding Yue", "丁岳", "Shi Leng", "石棱");
            // Each spoken line gets its own page, so the nameplate turns to
            // whoever answers the roll.
            pager.SpeakerPages = true;
            // Keep the 84px reading area, with a separate footer above the
            // two rows of memorial choices.
            pager.ReserveNextControlFooter = true;
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.HoldChoices(choiceButtons);
            pager.PageTurned += HandlePageTurned;
            if (step == M15RollCallViewStep.Completed)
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
            viewportAspect = aspect;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                    pager.PageIndex > 0);
            ApplyPortraitLayout();
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                KeepFocus();
            }
            else
            {
                pager?.Sync();
            }
        }

        private void ApplyPortraitLayout()
        {
            bool portrait = viewportAspect > 0f && viewportAspect <= 0.6f;
            bool shortPortrait = portrait && viewportAspect >= 0.50f;
            if (portrait == portraitLayout && shortPortrait == shortPortraitLayout) return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Keep the bottom margin and choice order across all M15 steps;
            // expand the panel vertically in portrait so heading, paged body,
            // Next control, and single-column choices stay readable on phone screens.
            // The reading header and body rise with the added paper, but
            // the four choice targets stay at their original screen y.
            float addedHalf = portrait ? 15f : 0f;
            float height = portrait ? 820f + 2f * addedHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height * 0.5f + 10f);

            float headingY = portrait ? 364f + addedHalf : 102f;
            heading.rectTransform.anchoredPosition = new Vector2(heading.rectTransform.anchoredPosition.x, headingY);
            heading.fontSize = heading.resizeTextMaxSize = portrait ? 32 : 19;
            LayoutPreviousCaption();

            body.rectTransform.anchoredPosition = new Vector2(0f, portrait ? 166f + addedHalf : 24f);
            body.rectTransform.sizeDelta = new Vector2(842f, portrait ? 320f : 116f);
            body.fontSize = body.resizeTextMaxSize = portrait ? 29 : 15;

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                // Enlarge into a dedicated portrait footer without covering the body or first choice;
                // on short portrait viewports (e.g. 320x568), reach 44 px rendered height (132 units).
                nextRect.pivot = shortPortrait
                    ? new Vector2(0.75f, 0.88f)
                    : (portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f));
                nextRect.sizeDelta = shortPortrait
                    ? new Vector2(180f, 132f)
                    : (portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f));
            }
            nextLabel.fontSize = nextLabel.resizeTextMaxSize = portrait ? 30 : 14;
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                RectTransform choice = (RectTransform)choiceButtons[i].transform;
                float x = portrait ? 0f : (i % 2 == 0 ? -216f : 216f);
                float y = portrait ? (-58f - addedHalf - 96f * i) : (i < 2 ? -58f : -101f);
                choice.anchoredPosition = new Vector2(x, y);
                choice.sizeDelta = new Vector2(portrait ? 842f : 414f, portrait ? 84f : 36f);
                choiceLabels[i].fontSize = choiceLabels[i].resizeTextMaxSize = portrait ? 28 : 14;
            }
        }

        private void LayoutPreviousCaption()
        {
            bool portrait = portraitLayout;
            bool backStep = portrait && (step == M15RollCallViewStep.SelectIdentityResponse ||
                step == M15RollCallViewStep.SelectSteleInscription);
            float headingY = heading.rectTransform.anchoredPosition.y;
            // Give the 30 pt back action 318 units of text width while
            // preserving both outer edges and the gap to the heading.
            heading.rectTransform.anchoredPosition = new Vector2(backStep ? -168f : portrait ? -140f : -127f, headingY);
            heading.rectTransform.sizeDelta = new Vector2(backStep ? 506f : portrait ? 562f : 588f, portrait ? 56f : 28f);

            RectTransform previous = (RectTransform)previousButton.transform;
            previous.anchoredPosition = new Vector2(backStep ? 256f : portrait ? 290f : 306f, headingY);
            previous.sizeDelta = new Vector2(backStep ? 330f : portrait ? 262f : 230f, portrait ? 56f : 30f);
            previousLabel.fontSize = previousLabel.resizeTextMaxSize = backStep
                ? (step == M15RollCallViewStep.SelectSteleInscription ? 30 : 28)
                : portrait ? 24 : 14;
            previousLabel.resizeTextForBestFit = !backStep;
            previousLabel.rectTransform.offsetMin = backStep ? new Vector2(6f, 2f) : new Vector2(10f, 2f);
            previousLabel.rectTransform.offsetMax = backStep ? new Vector2(-6f, -2f) : new Vector2(-10f, -2f);
        }

        private string CurrentPassageKey() =>
            $"{step}:{selectedReader}:{selectedIdentity}:{showZhonglingStone}:{session.IsCompleted}:{session.CompletedRecord?.SteleInscription}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool completedByReading = samePassage && !pager.IsReading && pager.PageIndex > 0;
            if (completedByReading)
                completedPassageKey = passageKey;
            bool explicitlyCompleted = string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal);
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || explicitlyCompleted);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                    // Reflow a passage the player has already read without replaying its choice fade.
                    pager.RevealPage();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        private void KeepFocus()
        {
            if (submitting)
                return;
            Button target = step == M15RollCallViewStep.Completed ? CloseEndingButton : choiceButtons[0];
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(target));
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            ApplyPortraitLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = previousLabel.font = font;
            bool canGoBack = !submitting && !session.IsCompleted &&
                (step == M15RollCallViewStep.SelectIdentityResponse || step == M15RollCallViewStep.SelectSteleInscription);
            previousLabel.text = step == M15RollCallViewStep.SelectSteleInscription
                ? Copy("m15.final_roll_call.choice.rethink_answer", zh)
                : Copy("m15.final_roll_call.choice.other_reader", zh);
            previousButton.gameObject.SetActive(canGoBack);
            previousButton.interactable = canGoBack;
            LayoutPreviousCaption();
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            switch (step)
            {
                case M15RollCallViewStep.SelectReader:
                    heading.text = Copy("m15.final_roll_call.title.memorial", zh);
                    body.text = FormatHarborAndRosterBody(zh);
                    ShowChoice(0, Copy("m15.final_roll_call.choice.read_myself", zh));
                    ShowChoice(1, Copy("m15.final_roll_call.choice.han_reads", zh));
                    ShowChoice(2, Copy("m15.final_roll_call.choice.jiang_reads", zh));
                    break;

                case M15RollCallViewStep.SelectIdentityResponse:
                    heading.text = Copy("m15.final_roll_call.title.roll_call", zh);
                    body.text = FormatRollCallBody(zh);
                    ShowChoice(0, selectedReader == M15RollCallReader.Protagonist
                        ? Copy("m15.final_roll_call.choice.answer_myself", zh)
                        : Copy("m15.final_roll_call.choice.answer_when_named", zh));
                    ShowChoice(1, Copy("m15.final_roll_call.choice.close_page", zh));
                    break;

                case M15RollCallViewStep.SelectSteleInscription:
                    heading.text = Copy("m15.final_roll_call.title.stele", zh);
                    body.text = FormatIdentityAnswerBody(zh) + "\n" + FormatSteleBody(zh);
                    bool canCarve = session.CanChooseSteleInscription(M15SteleInscription.CarveConsentedVerifiedNames);
                    ShowChoice(0, Copy("m15.final_roll_call.choice.keep_original", zh), !submitting);
                    ShowChoice(1, Copy("m15.final_roll_call.choice.add_alive_line", zh), !submitting);
                    ShowChoice(2, Copy("m15.final_roll_call.choice.carve_names", zh), !submitting && canCarve);
                    ShowChoice(3, Copy("m15.final_roll_call.choice.blank_line", zh), !submitting);
                    break;

                case M15RollCallViewStep.Completed:
                    heading.text = Copy("m15.final_roll_call.title.done", zh);
                    body.text = FormatCompletedBody(zh);
                    // The stele result stays up until the player moves on.
                    ShowChoice(0, Copy("m15.final_roll_call.choice.continue", zh));
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            KeepFocus();
        }

        // Part one of the chapter: the harbor in the days after the passage
        // home, the night that followed, and a year on, the memorial square.
        private string FormatHarborAndRosterBody(bool zh)
        {
            string xiaoqiLine = session.XiaoqiHasCustomName
                ? string.Format(Copy("m15.final_roll_call.harbor.xiaoqi_named", zh), M14StraitArrival.XiaoqiNameIn(session.XiaoqiCustomName, zh))
                : Copy("m15.final_roll_call.harbor.xiaoqi_number", zh);
            string body = string.Format(Copy("m15.final_roll_call.harbor.body", zh), xiaoqiLine);
            // SCENE_SCRIPT_M15 二·对白: by the dying fire that night, after the
            // line about the people wiping their eyes (the body's fifth line).
            if (session.ShenLiAtTheFire)
                body = InsertAfterLines(body, 5, Copy("m15.final_roll_call.harbor.shen_fire", zh));
            // SCENE_SCRIPT_M15 二 (crew_ayuan): a lost or badly hurt A Yuan
            // replaces the night's celebration (the body's fifth line).
            string night = AyuanNight(zh);
            if (night != null)
                body = ReplaceLine(body, 4, night);
            // SCENE_SCRIPT_M15 一: the craftsmen, the medical tent and the
            // settlement ledger come between the cold egg and the registration
            // table (the body's second line).
            string dockside = Copy("m15.final_roll_call.harbor.dockside", zh);
            // 一·安置账: the ledger's last words are "some are yours"; these are.
            foreach (var (flag, key) in OwnDebts)
                if ((session.RouteCosts & flag) != 0)
                    dockside += "\n" + Copy(key, zh);
            if (session.HiredBoatPaid)
                dockside += "\n" + Copy("m15.final_roll_call.harbor.debt_hired_boat", zh);
            // 一·主结局: route B's own page of that ledger, after the common one.
            if (session.BorderForce == M14BorderForceAction.PursueAndSeizeWarehouses)
                dockside += "\n" + Copy("m15.final_roll_call.harbor.warehouses_seized", zh);
            else if (session.BorderForce == M14BorderForceAction.StopAtEscort)
                dockside += "\n" + Copy("m15.final_roll_call.harbor.warehouses_left", zh);
            return InsertAfterLines(body, 2, dockside);
        }

        private static readonly (M07RouteCostFlags Flag, string Key)[] OwnDebts =
        {
            (M07RouteCostFlags.HarborSupplyDebt, "m15.final_roll_call.harbor.debt_harbor_supply"),
            (M07RouteCostFlags.FreightCapacityLoss, "m15.final_roll_call.harbor.debt_freight"),
            (M07RouteCostFlags.PumpOverhaulShiftCost, "m15.final_roll_call.harbor.debt_pump"),
            (M07RouteCostFlags.PierRepairAndInjuryCost, "m15.final_roll_call.harbor.debt_pier"),
            (M07RouteCostFlags.FallbackTransferCost, "m15.final_roll_call.harbor.debt_fallback"),
        };

        private string AyuanNight(bool zh)
        {
            switch (session.AyuanOutcome)
            {
                case M14AyuanOutcome.Lost:
                    return Copy("m15.final_roll_call.harbor.night_lost_open", zh) + "\n" +
                        Copy(session.OulinAtTheDock
                            ? "m15.final_roll_call.harbor.night_lost_oulin"
                            : "m15.final_roll_call.harbor.night_lost_meal", zh) + "\n" +
                        Copy("m15.final_roll_call.harbor.night_lost_qi_que", zh);
                case M14AyuanOutcome.Safe:
                    return Copy(session.OulinAtTheDock
                            ? "m15.final_roll_call.harbor.night_safe_oulin"
                            : "m15.final_roll_call.harbor.night_safe_meal", zh) + "\n" +
                        Copy("m15.final_roll_call.harbor.night_safe_song", zh) + "\n" +
                        Copy(session.OulinAtTheDock
                            ? "m15.final_roll_call.harbor.night_safe_score"
                            : "m15.final_roll_call.harbor.night_safe_toast", zh) + "\n" +
                        Copy("m15.final_roll_call.harbor.night_safe_close", zh);
                case M14AyuanOutcome.SeverelyInjuredRetired:
                    return Copy("m15.final_roll_call.harbor.night_injured", zh);
                default:
                    return null;
            }
        }

        private static string ReplaceLine(string body, int line, string text)
        {
            int start = 0;
            for (int i = 0; i < line; i++)
            {
                int next = body.IndexOf('\n', start);
                if (next < 0)
                    return body;
                start = next + 1;
            }
            int end = body.IndexOf('\n', start);
            return end < 0
                ? body.Substring(0, start) + text
                : body.Substring(0, start) + text + body.Substring(end);
        }

        private static string InsertAfterLines(string body, int lines, string text)
        {
            int index = 0;
            for (int i = 0; i < lines; i++)
            {
                int next = body.IndexOf('\n', index);
                if (next < 0)
                    return body;
                index = next + 1;
            }
            return body.Substring(0, index) + text + "\n" + body.Substring(index);
        }

        // Part two: the roll call itself, read by whoever the player asked,
        // up to the last page and the one name on it.
        private string FormatRollCallBody(bool zh)
        {
            bool named = session.XiaoqiHasCustomName;
            string xiaoqi = M14StraitArrival.XiaoqiNameIn(session.XiaoqiCustomName, zh);
            // Tao Ji comes before Xiaoqi on the roster, as on the Red Salt
            // dock. Her line counts only the answers that actually happened.
            // Script order: companions, Tao Ji, Ruiya, Yida, Xiaoqi, then Liang
            // Bo, A Yuan and the third squad.
            string taoJi = CompanionRollCallLines(zh) + TaoJiRollCallLine(zh) + RuiyaAndYidaRollCallLines(zh);
            if (selectedReader == M15RollCallReader.Protagonist)
            {
                string own = named
                    ? string.Format(Copy("m15.final_roll_call.rollcall.self.xiaoqi_named", zh), xiaoqi)
                    : Copy("m15.final_roll_call.rollcall.self.xiaoqi_number", zh);
                return string.Format(Copy("m15.final_roll_call.rollcall.self.body", zh), taoJi + own + LiangRollCallLine(zh) + AyuanRollCallLine(zh) + ChenYanRollCallLine(zh) + LanRuoRollCallLine(zh) + DingYueRollCallLine(zh) + ThirdSquadRollCallLine(zh) + ShiLengRollCallLine(zh));
            }

            // Han Qiao and Aunt Jiang each keep their own lines, so English
            // pronouns and the Chinese 他/她 stay with the right reader.
            bool han = selectedReader == M15RollCallReader.HanQiao;
            string xiaoqiTurn = named
                ? string.Format(Copy(han ? "m15.final_roll_call.rollcall.han.xiaoqi_named" : "m15.final_roll_call.rollcall.jiang.xiaoqi_named", zh), xiaoqi)
                : Copy(han ? "m15.final_roll_call.rollcall.han.xiaoqi_number" : "m15.final_roll_call.rollcall.jiang.xiaoqi_number", zh);
            return string.Format(Copy(han ? "m15.final_roll_call.rollcall.han.body" : "m15.final_roll_call.rollcall.jiang.body", zh), taoJi + xiaoqiTurn + LiangRollCallLine(zh) + AyuanRollCallLine(zh) + ChenYanRollCallLine(zh) + LanRuoRollCallLine(zh) + DingYueRollCallLine(zh) + ThirdSquadRollCallLine(zh) + ShiLengRollCallLine(zh));
        }

        // RC-05: the third squad's line comes up on the roster. All twelve
        // answer only when they actually came down; those who stayed on the
        // mountain cannot shout across it, so their line is noted instead.
        // SCENE_SCRIPT_M15 三: after "all present", Hao Lie's mother in the
        // front row; then Zheng Yuan, verified, among them under his own name
        // (RC-02 六·M15: he answers once, inside the count, and is not read
        // again). When RC-02 adopted Shi Leng, Zheng Yuan looks at him and at
        // the old woman with the cane, and says nothing.
        private string ThirdSquadRollCallLine(bool zh)
        {
            if (session.ThirdSquadPresent)
            {
                string text = Copy("m15.final_roll_call.rollcall.third_squad", zh);
                if (session.KnowsHaoLiesMother)
                    text += Copy("m15.final_roll_call.rollcall.third_squad_mother", zh);
                if (session.ZhengYuanVerified)
                {
                    text += Copy("m15.final_roll_call.rollcall.third_squad_zheng_yuan", zh);
                    if (session.ShiLengResolution == RC02Resolution.AdoptAsShiLeng)
                        text += Copy("m15.final_roll_call.rollcall.third_squad_zheng_yuan_looks", zh);
                }
                return text;
            }
            if (session.ThirdSquadResolution == RC05Resolution.ContinueSmuggling)
                return Copy("m15.final_roll_call.rollcall.third_squad_mountain", zh);
            return string.Empty;
        }

        // SCENE_SCRIPT_M15 三·阿鸢: after Xiaoqi. He answers with a strum when
        // he came back; when he didn't, nobody answers and Qi Que speaks for him.
        // No M14 record means A Yuan's line is not read out.
        private string AyuanRollCallLine(bool zh)
        {
            switch (session.AyuanOutcome)
            {
                case M14AyuanOutcome.Safe:
                    return Copy("m15.final_roll_call.rollcall.ayuan_safe", zh);
                case M14AyuanOutcome.SeverelyInjuredRetired:
                    return Copy("m15.final_roll_call.rollcall.ayuan_injured", zh);
                case M14AyuanOutcome.Lost:
                    return Copy("m15.final_roll_call.rollcall.ayuan_lost", zh);
                default:
                    return string.Empty;
            }
        }

        // SCENE_SCRIPT_M15 三·总则: only those actually there answer. Shen Li
        // when she is still with you, Qi Que (with the fleet since M13), Oulin
        // when he joined in M11.
        private string CompanionRollCallLines(bool zh)
        {
            string text = string.Empty;
            if (session.ShenLiAtTheFire)
                text += Copy("m15.final_roll_call.rollcall.shen_li", zh);
            text += Copy("m15.final_roll_call.rollcall.qi_que", zh);
            if (session.OulinAtTheDock)
                text += Copy("m15.final_roll_call.rollcall.oulin", zh);
            return text;
        }

        private string RuiyaAndYidaRollCallLines(bool zh)
        {
            string text = string.Empty;
            if (session.RuiyaOutcome == M09RuiyaOutcome.Rescued)
                text += Copy("m15.final_roll_call.rollcall.ruiya", zh);
            else if (session.RuiyaOutcome.HasValue)
                text += Copy("m15.final_roll_call.rollcall.ruiya_not_here", zh);
            // SCENE_SCRIPT_M15 三·总则: absent, he is entered by where he
            // actually is (with the inspectors, or still on the island).
            if (session.YidaChoice == M07YidaChoice.TakeAlong)
                text += Copy("m15.final_roll_call.rollcall.yida", zh);
            else if (session.YidaChoice == M07YidaChoice.HandToInspector)
                text += Copy("m15.final_roll_call.rollcall.yida_inspectors", zh);
            else if (session.YidaChoice == M07YidaChoice.LeaveBehind)
                text += Copy("m15.final_roll_call.rollcall.yida_island", zh);
            return text;
        }

        // SCENE_SCRIPT_M15 三 (RC-01 六·M15): Chen Yan is read after A Yuan.
        // Kept marked dead, nobody answers and his name is not struck.
        // Restored, he answers to it; under the approved new name he answers
        // to that, and it is not spelled out to the player. Either was saved
        // only with his own consent and the registry's approval; coming down
        // for the day is provisional (SCENE_SCRIPT_M15). No RC-01, no line.
        private string ChenYanRollCallLine(bool zh)
        {
            switch (session.ChenYanOutcome)
            {
                case RC01ChenYanOutcome.KeepMarkedDead:
                    return Copy("m15.final_roll_call.rollcall.chen_yan_unanswered", zh);
                case RC01ChenYanOutcome.RestoreLivingName:
                    return Copy("m15.final_roll_call.rollcall.chen_yan_restored", zh);
                case RC01ChenYanOutcome.IssueNewReturneeName:
                    return Copy("m15.final_roll_call.rollcall.chen_yan_new_name", zh);
                default:
                    return string.Empty;
            }
        }

        // SCENE_SCRIPT_M15 三: after Chen Yan. Read out only when she really
        // crossed on the second batch, so she is there to answer.
        private string LanRuoRollCallLine(bool zh) =>
            session.LanRuoPresent
                ? Copy("m15.final_roll_call.rollcall.lan_ruo", zh)
                : string.Empty;

        // SCENE_SCRIPT_M15 三·石棱 (RC-02 六·M15): after the third squad. Only
        // when RC-02 adopted him under his own name does he answer, beside the
        // old woman, who taps her cane once. A pass still pending or an exposed
        // impostor adds no line.
        private string ShiLengRollCallLine(bool zh) =>
            session.ShiLengResolution == RC02Resolution.AdoptAsShiLeng
                ? Copy("m15.final_roll_call.rollcall.shi_leng", zh)
                : string.Empty;

        // SCENE_SCRIPT_M15 三·丁岳 (RC-04 五): after A Yuan, before the third
        // squad. Brought ashore, he answers and hears no echo. Left on the reef
        // (beacon, or the beast killed), nobody answers; no RC-04 record, no line.
        private string DingYueRollCallLine(bool zh)
        {
            switch (session.DingYueResolution)
            {
                case RC04Resolution.BringDingYueBack:
                    return Copy("m15.final_roll_call.rollcall.ding_yue", zh);
                case RC04Resolution.LeaveWithSignalBeacon:
                    return Copy("m15.final_roll_call.rollcall.ding_yue_beacon", zh);
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    return Copy("m15.final_roll_call.rollcall.ding_yue_beast_dead", zh);
                default:
                    return string.Empty;
            }
        }

        private string LiangRollCallLine(bool zh)
        {
            switch (session.LiangChoice)
            {
                case M07LiangChoice.StayOnIsland:
                    return Copy("m15.final_roll_call.rollcall.liang_stays", zh) +
                        (session.LiangFishArrived
                            ? Copy("m15.final_roll_call.rollcall.liang_fish", zh)
                            : string.Empty);
                case M07LiangChoice.PersuadedToLeave:
                    return Copy("m15.final_roll_call.rollcall.liang_here", zh);
                case M07LiangChoice.ForcedToBoard:
                    // Forced aboard with Shen Li still here means you went
                    // back and asked him in M08; that page is in the book too.
                    return Copy("m15.final_roll_call.rollcall.liang_forced", zh) +
                        (session.ShenLiAtTheFire
                            ? Copy("m15.final_roll_call.rollcall.liang_asked_later", zh)
                            : string.Empty);
                default:
                    return string.Empty;
            }
        }

        private string TaoJiRollCallLine(bool zh)
        {
            switch (session.TaoJiEarlierAnswers)
            {
                case 1: return Copy("m15.final_roll_call.rollcall.taoji_second", zh);
                case 2: return Copy("m15.final_roll_call.rollcall.taoji_third", zh);
                default:
                    // ST-06 六·M15: away as the traveling mender, the roster
                    // records where she is and nobody answers for her.
                    return session.TaoJiAway
                        ? Copy("m15.final_roll_call.rollcall.taoji_away", zh)
                        : string.Empty;
            }
        }

        // How the last page was answered, as the square saw it. The player
        // may still go back and answer differently before the stele is cut.
        private string FormatIdentityAnswerBody(bool zh)
        {
            bool han = selectedReader == M15RollCallReader.HanQiao;
            bool jiang = selectedReader == M15RollCallReader.AuntJiang;
            if (selectedIdentity == M15FinalIdentityResponse.PublicTrueName)
            {
                string called = Copy(han ? "m15.final_roll_call.answer.called_han"
                    : jiang ? "m15.final_roll_call.answer.called_jiang"
                    : "m15.final_roll_call.answer.called_self", zh);
                string after = Copy(han ? "m15.final_roll_call.answer.after_han"
                    : jiang ? "m15.final_roll_call.answer.after_jiang"
                    : "m15.final_roll_call.answer.after_self", zh);
                // SCENE_SCRIPT_M15 四·对白: only when M00 was answered on the
                // third call, and only where Han Qiao is the one writing in his ledger.
                if (han && session.AnsweredOnThirdCallAtM00)
                    after += "\n" + Copy("m15.final_roll_call.answer.han_third_call", zh);
                return called + Copy("m15.final_roll_call.answer.voice", zh) + after;
            }

            string closed = Copy(han ? "m15.final_roll_call.answer.closed_han"
                : jiang ? "m15.final_roll_call.answer.closed_jiang"
                : "m15.final_roll_call.answer.closed_self", zh);
            return closed + "\n" + Copy("m15.final_roll_call.answer.closed_rest", zh);
        }

        // Part three: the stone, the old line, and what is cut beneath it.
        private string FormatSteleBody(bool zh)
        {
            int count = session.ConsentedVerifiedNamesCount;
            string stone = showZhonglingStone
                ? Copy("m15.final_roll_call.stele.meng_hui", zh) + "\n" +
                    Copy("m15.final_roll_call.stele.stone_zhongling", zh)
                : Copy("m15.final_roll_call.stele.stone", zh);
            string consent = count > 1
                ? string.Format(Copy("m15.final_roll_call.stele.consent_many", zh), count)
                : count == 1
                    ? Copy("m15.final_roll_call.stele.consent_one", zh)
                    : Copy("m15.final_roll_call.stele.consent_none", zh);
            string mother = !session.KnowsHaoLiesMother
                ? string.Empty
                : Copy(session.ThirdSquadPresent
                    ? "m15.final_roll_call.stele.hao_mother_with_son"
                    : "m15.final_roll_call.stele.hao_mother", zh);
            // 五·家属的问题: only once the false report or the bridge truth is public.
            string family = session.FalseReportPublic
                ? Copy("m15.final_roll_call.stele.family_question", zh)
                : string.Empty;
            return stone + mother + Copy("m15.final_roll_call.stele.old_line", zh) + family + consent;
        }

        private static string XiaodouAnswerKey(M12TruthDisclosure disclosure)
        {
            switch (disclosure)
            {
                case M12TruthDisclosure.WillingKnowersLedger:
                    return "m15.final_roll_call.done.xiaodou_answer_ask_me";
                case M12TruthDisclosure.PublishTruth:
                    return "m15.final_roll_call.done.xiaodou_answer_truth";
                default:
                    return "m15.final_roll_call.done.xiaodou_answer_grow_up";
            }
        }

        private string FormatCompletedBody(bool zh)
        {
            M15SteleInscription? cut = session.CompletedRecord.HasValue
                ? session.CompletedRecord.Value.SteleInscription
                : (M15SteleInscription?)null;
            string stele;
            switch (cut)
            {
                case M15SteleInscription.CarveConsentedVerifiedNames:
                    // SCENE_SCRIPT_M15 五·小豆的问题: she reads the old line and the
                    // new names, asks which is true; your answer follows M12.
                    stele = Copy("m15.final_roll_call.done.carved", zh) + "\n" +
                        Copy("m15.final_roll_call.done.xiaodou_question", zh) + "\n" +
                        Copy(XiaodouAnswerKey(session.TruthDisclosure), zh);
                    break;
                case M15SteleInscription.AddReturnedAliveLine:
                    stele = Copy("m15.final_roll_call.done.alive_line", zh);
                    break;
                case M15SteleInscription.LeaveBlank:
                    stele = Copy("m15.final_roll_call.done.blank", zh);
                    break;
                case M15SteleInscription.KeepOriginal:
                    stele = Copy("m15.final_roll_call.done.kept", zh);
                    break;
                default:
                    stele = string.Empty;
                    break;
            }
            string close = Copy("m15.final_roll_call.done.close", zh);
            return stele.Length > 0 ? stele + "\n" + close : close;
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

        // M9: copy lives in tools/localization/strings/m15_final_roll_call.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void GoBackOneStep()
        {
            if (disposed || submitting || session.IsCompleted || IsDestroyedExternally() ||
                !previousButton.IsActive() || !previousButton.IsInteractable()) return;
            if (step == M15RollCallViewStep.SelectSteleInscription)
                step = M15RollCallViewStep.SelectIdentityResponse;
            else if (step == M15RollCallViewStep.SelectIdentityResponse)
                step = M15RollCallViewStep.SelectReader;
            else
                return;
            Refresh();
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (submitting || index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable()) return;

            if (step == M15RollCallViewStep.Completed)
            {
                if (index != 0 || !session.IsCompleted)
                    return;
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
                if (!disposed)
                    Dispose();
                return;
            }

            if (step == M15RollCallViewStep.SelectReader && index >= 0 && index <= 2)
            {
                selectedReader = (M15RollCallReader)(index + 1);
                step = M15RollCallViewStep.SelectIdentityResponse;
                Refresh();
                return;
            }

            if (step == M15RollCallViewStep.SelectIdentityResponse && index >= 0 && index <= 1)
            {
                selectedIdentity = (M15FinalIdentityResponse)(index + 1);
                step = M15RollCallViewStep.SelectSteleInscription;
                Refresh();
                return;
            }

            if (step == M15RollCallViewStep.SelectSteleInscription && !submitting && index >= 0 && index <= 3)
            {
                M15SteleInscription inscription = (M15SteleInscription)(index + 1);
                if (!session.CanChooseSteleInscription(inscription))
                    return;

                submitting = true;
                Refresh();
                try
                {
                    onRollCallSubmitted?.Invoke(selectedReader, selectedIdentity, inscription);
                    if (session.IsCompleted)
                    {
                        step = M15RollCallViewStep.Completed;
                        onRollCallSubmitted = null;
                        endingShownAt = Time.unscaledTime;
                    }
                }
                finally
                {
                    submitting = false;
                    if (!disposed) Refresh();
                }
            }
        }

        private void HandlePageTurned()
        {
            if (!disposed && !restoringFinishedPager && step == M15RollCallViewStep.Completed)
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
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                pager == null || pager.NextButton == null || nextLabel == null ||
                heading == null || body == null || previousButton == null || previousLabel == null)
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
            onRollCallSubmitted = null;
            onEndingDismissed = null;
            if (pager != null)
                pager.PageTurned -= HandlePageTurned;
            RpgUiLocalization.Changed -= Refresh;
            if (previousButton != null) previousButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
