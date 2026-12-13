using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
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
            M16DeliveredLettersFlags.RC05ThirdSquad,
            M16DeliveredLettersFlags.ST02RiverLanterns
        };

        private readonly GameObject canvasObject;
        private readonly Canvas canvas;
        private readonly RectTransform panel;
        private readonly RectTransform border;
        private readonly RectTransform backing;
        private bool narrowViewport;
        private enum ChoiceLayout { Default, PortraitAfternoon, PortraitDesk, PortraitEvening, PortraitCompleted }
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
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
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
                if (!disposed && !CanvasDestroyed())
                    Refresh();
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
            narrowViewport = aspect <= 0.60f;
            if (ApplyChoiceLayout())
                pager?.Sync();
        }

        private bool ApplyChoiceLayout()
        {
            var layout = !narrowViewport ? ChoiceLayout.Default :
                session.Phase == M16Phase.AfternoonWalk ? ChoiceLayout.PortraitAfternoon :
                session.Phase == M16Phase.DeskLettersAndRegister ? ChoiceLayout.PortraitDesk :
                session.Phase == M16Phase.FinalStandingAndFadeOut ? ChoiceLayout.PortraitEvening :
                ChoiceLayout.PortraitCompleted;
            if (choiceLayout == layout)
                return false;
            choiceLayout = layout;
            bool afternoon = layout == ChoiceLayout.PortraitAfternoon;
            bool desk = layout == ChoiceLayout.PortraitDesk;
            bool evening = layout == ChoiceLayout.PortraitEvening;
            bool completed = layout == ChoiceLayout.PortraitCompleted;
            bool portrait = layout != ChoiceLayout.Default;

            float panelHeight = afternoon ? 820f : evening ? 704f : desk ? 600f : completed ? 520f : 256f;
            panel.sizeDelta = border.sizeDelta = new Vector2(904f, panelHeight);
            backing.sizeDelta = panel.sizeDelta - new Vector2(4f, 4f);
            panel.anchoredPosition = new Vector2(0f, panelHeight / 2f + 10f);
            float headingY = afternoon ? 360f : evening ? 305f : desk ? 249f : completed ? 209f : 102f;
            Place(heading.rectTransform, portrait ? 0f : -110f, headingY,
                portrait ? 842f : 620f, portrait ? 62f : 28f);
            float bodyY = afternoon ? 174f : evening ? 130f : desk ? 65f : completed ? 25f : 22f;
            float bodyH = afternoon ? 292f : evening ? 288f : (desk || completed) ? 276f : 120f;
            Place(body.rectTransform, 0f, bodyY, 842f, bodyH);
            SetType(heading, portrait ? 32 : 19);
            SetType(body, portrait ? 29 : 15);

            bool fullWidthAdvance = afternoon || desk || completed;
            float advanceY = afternoon ? -302f : desk ? -238f : completed ? -194f : 102f;
            Place((RectTransform)advanceButton.transform, fullWidthAdvance ? 0f : 312f,
                advanceY, fullWidthAdvance ? 842f : 218f, fullWidthAdvance ? 80f : 28f);
            SetType(advanceLabel, fullWidthAdvance ? 30 : 12);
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
            }
            return true;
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
                    heading.text = zh ? "临潮 · 一个普通的下午" : "LINCHAO · AN ORDINARY AFTERNOON";
                    body.text = FormatAfternoonBody(zh);
                    ShowChoice(0, zh ? "去沈砾的工坊" : "Go to Shen Li's workshop",
                        (session.StopsVisited & M16WalkStops.WorkshopStop) == 0);
                    ShowChoice(1, zh ? "去祁雀的货栈" : "Go to Qi Que's warehouse",
                        (session.StopsVisited & M16WalkStops.QiQueWarehouseStop) == 0);
                    bool oulinDone = (session.StopsVisited & M16WalkStops.OulinDinnerTableStop) != 0;
                    bool westDone = (session.StopsVisited & M16WalkStops.WestLaneAndHarborOfficeStop) != 0;
                    ShowChoice(2,
                        !oulinDone
                            ? (zh ? "去东巷欧林家" : "Go to Oulin's house")
                            : (zh ? "去西巷和港务署" : "Go to West Lane and the office"),
                        !oulinDone || !westDone);
                    ShowAdvance(zh ? "回屋看桌上的信" : "Go home to the desk");
                    FocusFirstInteractable();
                    break;

                case M16Phase.DeskLettersAndRegister:
                    heading.text = zh ? "桌上的来信" : "LETTERS ON THE DESK";
                    M16DeliveredLettersFlags nextLetter = FindNextUnreadLetter();
                    body.text = deskBodyOverrideForTests != null
                        ? deskBodyOverrideForTests()
                        : FormatDeskBody(nextLetter, zh);
                    bool receivedAnyLetters = session.EligibleLetters != M16DeliveredLettersFlags.None;
                    ShowChoice(0, receivedAnyLetters
                        ? FormatNextLetterButtonLabel(nextLetter, zh)
                        : (zh ? "还没有信来" : "No letters yet"),
                        nextLetter != M16DeliveredLettersFlags.None);
                    ShowChoice(1, zh ? "翻看名册上的笔迹" : "Read the register notes",
                        !session.DeskRegisterReviewed);
                    int unreadLetters = CountUnreadDeliveredLetters();
                    ShowAdvance(unreadLetters > 0
                        ? (zh ? $"出门（{unreadLetters} 封未读）" : $"Step outside ({unreadLetters} unread)")
                        : (zh ? "走出屋门" : "Step outside"));
                    FocusFirstInteractable();
                    break;

                case M16Phase.FinalStandingAndFadeOut:
                    heading.text = zh ? "傍晚的港口" : "EVENING AT THE HARBOR";
                    body.text = FormatClosingBody(zh);
                    ShowChoice(0, zh ? "在码头边吹吹海风" : "Stand by the pier a while", !submitting);
                    ShowChoice(1, zh ? "就在石碑这儿，看会儿夕阳" : "Watch the sunset by the stele", !submitting);
                    ShowChoice(2, zh ? "回工坊门口靠一会儿" : "Lean by the workshop door", !submitting);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case M16Phase.Completed:
                    heading.text = zh ? "临潮 · 傍晚" : "LINCHAO · EVENING";
                    body.text = FormatCompletedBody(zh) + (zh ? "\n全剧终。" : "\nThe end.");
                    ShowAdvance(zh ? "结束尾声" : "Close the epilogue");
                    FocusFirstInteractable();
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // The last line follows where the player chose to stand, and whether
        // Shen Li is still walking home with them.
        private string FormatCompletedBody(bool zh)
        {
            bool shenLiStayed = session.ShenLiWillingToMeet &&
                session.ClosingTone != M16RespectAgencyTone.PartedWaysWithClosure &&
                session.ClosingTone != M16RespectAgencyTone.ShenLiDeclinedMeeting;
            if (!shenLiStayed)
                return zh ? "海风吹过港口，远处的渡船归港。"
                          : "The sea wind crosses the harbor, and the distant ferry comes home.";
            if (session.ClosingTone == M16RespectAgencyTone.NeutralMixedExperience)
            {
                switch (session.StandingSpot)
                {
                    case M16StandingSpot.PierSeaBreeze:
                        return zh ? "你们在码头边又站了一会儿。" : "The two of you stand by the pier a while longer.";
                    case M16StandingSpot.MemorialSteleSunset:
                        return zh ? "你们在石碑前又站了一会儿。" : "The two of you stand by the stele a while longer.";
                    case M16StandingSpot.WorkshopDoorway:
                        return zh ? "你们在工坊门口又站了一会儿。" : "The two of you stand at the workshop door a while longer.";
                    default:
                        return zh ? "你们又站了一会儿。" : "The two of you stand there a while longer.";
                }
            }
            switch (session.StandingSpot)
            {
                case M16StandingSpot.PierSeaBreeze:
                    return zh ? "你在码头边又站了一会儿，等风凉下来，才跟上去。"
                              : "You stay by the pier until the wind turns cool. Then you go after her.";
                case M16StandingSpot.MemorialSteleSunset:
                    return zh ? "你又看了一眼石碑，太阳落下去了。你跟上去。"
                              : "You look at the stele once more as the sun goes down. Then you go after her.";
                case M16StandingSpot.WorkshopDoorway:
                    return zh ? "你在工坊门口追上她，靠着门框，看她点灯。"
                              : "You catch up with her at the workshop door and lean there while she lights the lamp.";
                default:
                    return zh ? "你跟上去。" : "You go after her.";
            }
        }

        // The walk itself: the harbor at first, then whichever place the
        // player last walked to (only that place, so the pager does not
        // replay the opening after every stop).
        private string FormatAfternoonBody(bool zh)
        {
            switch (lastVisitedStop)
            {
                case M16WalkStops.WorkshopStop:
                    if (session.ShenLiWillingToMeet &&
                        session.ClosingTone != M16RespectAgencyTone.PartedWaysWithClosure)
                    {
                        return zh
                            ? "工坊在西街的拐角。门口挂着她的招牌，字是她自己写的，写得很硬。门里那台小绞盘还在吊货。它叫“债主”，转起来吱呀一声，像在催账。\n" +
                              "墙根底下有人用粉笔写了一个名字，写歪了。是名字的主人自己写上去的。\n" +
                              "沈砾擦着手出来，看见你，没有停下手里的事。你问她，今天工坊接了什么活。\n" +
                              "沈砾：“上午的活儿交了。这会儿就缺个人搬凳子。”\n" +
                              "你去搬了凳子。她看了一眼，没说什么，把一把扳手递给你。你认得它，那是“税务官”。"
                            : "The workshop sits on the corner of West Street. Her sign hangs over the door, lettered in her own hard, square hand. Inside, the little winch is still hauling cargo. It's called the Creditor, and it creaks on every turn like it's calling in a debt.\n" +
                              "Low on the wall, someone has chalked a name, crooked. Whoever it belongs to wrote it there themselves.\n" +
                              "Shen Li comes out wiping her hands, sees you, and doesn't stop working. You ask what came in today.\n" +
                              "Shen Li: \"Morning's job is delivered. Right now I'm short someone to carry stools.\"\n" +
                              "You carry the stools. She looks, says nothing, and hands you a wrench. You know this one. It's the Tax Collector.";
                    }
                    if (session.ShenLiWillingToMeet)
                    {
                        return zh
                            ? "工坊在西街的拐角。门口挂着她的招牌，字写得很硬。门里的小绞盘吱呀一声，还在吊货。\n" +
                              "沈砾从工作台后抬头看了你一眼，点点头，又低下头干活。你没有进去。"
                            : "The workshop sits on the corner of West Street, her sign over the door in that hard, square hand. Inside, the little winch creaks and keeps hauling.\n" +
                              "Shen Li looks up from the bench, nods once, and goes back to work. You don't go in.";
                    }
                    return zh
                        ? "工坊在西街的拐角。门口挂着她的招牌，字写得很硬。门里的小绞盘吱呀一声，还在吊货。\n" +
                          "你在街对面站了一会儿。她没有出来，你也没有过去。"
                        : "The workshop sits on the corner of West Street, her sign over the door in that hard, square hand. Inside, the little winch creaks and keeps hauling.\n" +
                          "You stand across the street a while. She doesn't come out, and you don't go over.";

                case M16WalkStops.QiQueWarehouseStop:
                    return zh
                        ? "货栈的门开着，里面堆着麻袋和木箱。旧桌子上摊着一本账簿，一页一页盖满了商号的印。印泥调错了色，红得发紫。\n" +
                          "祁雀到码头上去了。帮工说，刻章那天，掌柜盯着这个颜色看了半夜，最后决定就用它：全港独一份，谁也仿不出来。\n" +
                          "桌子底下露出半截小木箱，里面装的全是各地最难看的杯子。"
                        : "The warehouse door stands open on sacks and crates. On an old table lies a ledger, every page stamped with the company seal. The ink was mixed wrong; it comes out a purplish red.\n" +
                          "Qi Que is out on the dock; the hired hand says that the day the seal was cut, the boss stared at that color half the night, then decided to keep it: the only one like it in the harbor, and nobody can forge it.\n" +
                          "Under the table sits a small wooden crate full of the ugliest cups from every port.";

                case M16WalkStops.OulinDinnerTableStop:
                    return zh
                        ? "欧林家在东边的巷子里，门口晒着鱼干。门上换了一把新锁，门框上有人用粉笔写了个“3”，又划掉了。\n" +
                          "饭桌上多摆了一副碗筷。这扇门，不用再从外头反锁了。"
                        : "Oulin's house is in the east lane, dried fish hanging by the door. There's a new lock on it; someone has chalked a \"3\" on the frame, then crossed it out.\n" +
                          "The table inside is set with one extra bowl. Nobody has to lock this door from the outside anymore.";

                case M16WalkStops.WestLaneAndHarborOfficeStop:
                    return zh
                        ? "西巷里，竹竿上搭了一排被子，太阳晒得被面发烫。窗台上放着那只铁盒。\n" +
                          "小豆站在石凳上，对着一群更小的孩子，一句一句地教台词。孩子们喊得乱七八糟，小豆跺了一下脚，又教了一遍。\n" +
                          "港务署那边，窗口前还排着队。账簿上每一笔旁边，都留着让人复核的空格。"
                        : "In West Lane, a row of quilts hangs over bamboo poles, the covers hot from the sun. The iron box sits on the windowsill.\n" +
                          "Standing on a stone bench, Xiaodou teaches a crowd of smaller children their lines, one at a time. They shout it all wrong. Xiaodou stamps her foot and teaches it again.\n" +
                          "Over at the harbor office there's still a line at the window, and beside every entry in the books is a space left for someone to check it.";

                default:
                    return zh
                        ? "晴朗的下午。纪念日过去之后的某一天。\n" +
                          "没有要去的地方，也没有人等着跟你打。你从住处出来，站在巷口，想了一会儿往哪边走。\n" +
                          "码头上有人在卸货，有人在补网。港务署门口排着领工钱的队，一个一个报自己的名字。轮到其中一个，他报完名字，回头看了一眼身后的人，笑了一下，像是第一次听见自己的名字被这样念出来。"
                        : "A clear afternoon, some day after the memorial.\n" +
                          "Nowhere you have to be, and no one waiting to fight you. You step out of your lodging and stand at the mouth of the lane a while, deciding which way to go.\n" +
                          "On the dock, people unload cargo and mend nets. Outside the harbor office a line waits for wages, each person giving their name in turn. One man says his, glances back at the people behind him, and smiles, as if hearing his name spoken like that for the first time.";
            }
        }

        private string FormatDeskBody(M16DeliveredLettersFlags nextLetter, bool zh)
        {
            bool anyLetters = session.EligibleLetters != M16DeliveredLettersFlags.None;
            string tail = !anyLetters
                ? (zh ? "桌上暂时没有来信。" : "No letters have arrived yet.")
                : nextLetter != M16DeliveredLettersFlags.None
                    ? (zh ? "桌上还有信没拆。" : "There are still unopened letters on the desk.")
                    : (zh ? "你把信一封一封叠好，放回桌上。" : "You fold the letters one by one and set them back on the desk.");

            if (registerJustReviewed)
            {
                bool knowsLinSu = (session.EligibleLetters & M16DeliveredLettersFlags.RC01ChenYan) != 0;
                string register = zh
                    ? "你翻开那本名册。重要的那几页上，多了一行一行不同人的笔迹。" +
                      (knowsLinSu ? "砚叔那一页，是林素的字。" : string.Empty) +
                      "还有些名字旁边写着“下次”，墨迹比别处新。"
                    : "You open the register. On the pages that matter, there are new lines in different hands." +
                      (knowsLinSu ? " On Chen Yan's page, the writing is Lin Su's." : string.Empty) +
                      " Beside some names it still says \"next time,\" the ink fresher than the rest.";
                return register + "\n" + tail;
            }

            if (!anyLetters)
                return zh ? "回到屋里，桌上暂时没有来信。名册摊在桌上。"
                          : "Back inside. No letters have arrived yet. The register lies on the desk.";

            if (lastReadLetter != M16DeliveredLettersFlags.None)
                return FormatDeliveredLetterBody(lastReadLetter, zh) + "\n" + tail;

            return nextLetter != M16DeliveredLettersFlags.None
                ? (zh ? "回到屋里，桌上放着寄来的信。你坐下来，一封一封地读。"
                      : "Back inside, the mail waits on the desk. You sit down and read it, one letter at a time.")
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
                            return zh ? "查看白苇油纸包" : "Open White Reed parcel";
                        case RC01ChenYanOutcome.RestoreLivingName:
                            return zh ? "拆读砚叔来信" : "Read Chen Yan's letter";
                        default:
                            return zh ? "查看白苇消息" : "Read White Reed message";
                    }
                case M16DeliveredLettersFlags.RC02ZhengYuan:
                    switch (session.BorrowedNameLetterResolution)
                    {
                        case RC02Resolution.AdoptAsShiLeng:
                            return zh ? "拆读石棱来信" : "Read Shi Leng's letter";
                        case RC02Resolution.ExposeImpostor:
                            return zh ? "拆读伊蕾来信" : "Read Yi Lei's letter";
                        case RC02Resolution.AllowByException:
                            return zh ? "拆读临时通行回执" : "Read the temporary permit";
                        default:
                            return zh ? "拆读镜湾来信" : "Read the letter from Jingwan";
                    }
                case M16DeliveredLettersFlags.RC05ThirdSquad:
                    return zh ? "拆读第三班来信" : "Read the Third Squad's letter";
                case M16DeliveredLettersFlags.ST02RiverLanterns:
                    return zh ? "拆读两盏河灯来信" : "Read the River Lanterns letter";
                default:
                    return zh ? "信都读完了" : "All the letters are read";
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
                            return zh
                                ? "白苇渡口，砚叔来信。\n“当初选了恢复在世。旧婚登记和抚恤追缴，还得按手续核清。陈婉愿不愿见我，由她自己回答。”"
                                : "From White Reed Ferry, a letter from Chen Yan.\n\"I chose to restore my living name. The old marriage registration and pension repayment still need checking. Whether Chen Wan wants to see me is hers to answer.\"";
                        case RC01ChenYanOutcome.KeepMarkedDead:
                            return zh
                                ? "白苇渡口捎来一只油纸包。\n里面是两张掺了炒盐的葱油饼，没有署名。"
                                : "An unsigned parcel from White Reed Ferry.\nInside are two scallion pancakes made with toasted salt.";
                        case RC01ChenYanOutcome.IssueNewReturneeName:
                            return zh
                                ? "白苇的名册记着当初选择了新名字。\n新登记是否获批、本人是否寄信，还得核实。"
                                : "The White Reed register records the choice of a new name.\nWhether the registration was approved or a letter was sent still needs checking.";
                        default:
                            return zh ? "白苇渡口的消息尚待核实。" : "Word from White Reed Ferry remains unverified.";
                    }
                case M16DeliveredLettersFlags.RC02ZhengYuan:
                    switch (session.BorrowedNameLetterResolution)
                    {
                        case RC02Resolution.AdoptAsShiLeng:
                            return zh
                                ? "镜湾的棚屋，石棱来信。\n“屋顶的瓦片今年一滴雨也没漏。老人家现在顺口就叫我‘石棱’了。”"
                                : "From the shacks at Jingwan, a letter from Shi Leng.\n\"Not one drop of rain came through the roof this year. The old woman calls me Shi Leng now without even thinking about it.\"";
                        case RC02Resolution.ExposeImpostor:
                            return zh
                                ? "伊蕾来信。\n“石棱已经回矿区抵债。那家人的亲属名额没有被占，还是他们的。老人家常坐在窗边，听海。”"
                                : "A letter from Yi Lei.\n\"Shi Leng has returned to the mines to work off his debt. The family's place was never taken; it is still theirs. The old woman often sits by the window, listening to the sea.\"";
                        case RC02Resolution.AllowByException:
                            return zh
                                ? "镜湾寄来一个信封，里面夹着一张伊蕾签发的临时通行备查单。\n背面是伊蕾的字：“这张能让他们先住下。可这张单子不算正式户籍，要等另行核验。”"
                                : "An envelope from Jingwan, holding a temporary permit signed by Yi Lei.\nOn the back, in her hand: \"This lets them stay for now. But it is not a permanent household registration; that waits on a separate check.\"";
                        default:
                            return zh ? "镜湾寄来一封信。" : "A letter from Jingwan.";
                    }
                case M16DeliveredLettersFlags.RC05ThirdSquad:
                    // RC05 records the chosen resolution, not a final census,
                    // post-war location, or actual delivery of the M10 supplies.
                    switch (session.ThirdSquadLetterResolution)
                    {
                        case RC05Resolution.CivilianPardon:
                            return zh
                                ? "第三班来信。\n“赦免的事说定了。谁下山、谁接受登记，还得逐个核实。矿营家属的粮食缺口，也要接着安排。”"
                                : "A letter from the Third Squad.\n\"The pardon was agreed. Who came down and who accepted registration still need checking, one by one. Supplies for the miners' families still need arranging.\"";
                        case RC05Resolution.EnlistUnderLuJun:
                            return zh
                                ? "郝烈来信。\n“第三班当初选了入陆钧麾下。回澜关之后各人的去向，还得按各自的实际选择核清。”"
                                : "A letter from Hao Lie.\n\"The Third Squad chose to enlist under Lu Jun. Where each person went after Huilan Pass still needs checking against their own choices.\"";
                        case RC05Resolution.ContinueSmuggling:
                            return zh
                                ? "第三班从山里捎来消息。\n“当初选的还是山道上的私运。盐粮后来走了多少、各家收到多少，得另算这笔账。”"
                                : "Word from the Third Squad in the mountains.\n\"We chose to keep smuggling along the mountain road. How much salt and grain moved afterward, and what each family received, needs its own reckoning.\"";
                        default:
                            return zh ? "第三班捎来消息，后来的去向尚待核实。"
                                      : "Word from the Third Squad; their later whereabouts remain unverified.";
                    }
                case M16DeliveredLettersFlags.ST02RiverLanterns:
                    switch (session.LanternLetterBidMode)
                    {
                        case ST02BidMode.IndependentWithSubcontract:
                            return zh
                                ? "两盏河灯那边来了两封信，谢枝和闻笙各自署名。\n各写各接到的订单。分包到哪儿，修到哪儿为止，都写得清清楚楚。"
                                : "Two letters from the River Lanterns; Xie Zhi and Wen Sheng sign separately.\nEach writes about their own orders, and spells out exactly where subcontracting and repairs stop.";
                        case ST02BidMode.JointBidWithWrittenTerms:
                            return zh
                                ? "两盏河灯来信，谢枝和闻笙联名。\n有位顾客把联名当成了“修什么都免费”。两个人一起拒绝了，还是照写明的联标条款办。"
                                : "A letter from the River Lanterns, signed by Xie Zhi and Wen Sheng together.\nA customer took the joint bid to mean free repairs on anything. They refused together and kept to the written terms.";
                        default:
                            return zh ? "两盏河灯来信。\n河埠水闸边的夜灯照旧点着。“得空再来。”"
                                      : "A letter from the River Lanterns.\nThe lock lanterns still burn at dusk. \"Come again when you can.\"";
                    }
                default:
                    return string.Empty;
            }
        }

        private string FormatSteleReadback(bool zh)
        {
            switch (session.SteleInscription)
            {
                case M15SteleInscription.CarveConsentedVerifiedNames:
                    return zh ? "下面刻着同意留下的名字，每个名字旁边一个“在”。\n"
                              : "Below it are the names their bearers agreed to leave, each beside a small Here.\n";
                case M15SteleInscription.AddReturnedAliveLine:
                    return zh ? "下面多了一行：他们活着回来了。\n"
                              : "Below it is one more line: They came back alive.\n";
                case M15SteleInscription.LeaveBlank:
                    return zh ? "下面空出一行，什么也没刻。\n"
                              : "Below it, a space was left for a line, but nothing was carved.\n";
                default:
                    return string.Empty;
            }
        }

        // The last evening. Shen Li speaks only if she is willing to meet;
        // what she says follows how the player treated other people's choices.
        private string FormatClosingBody(bool zh)
        {
            string opening = zh
                ? "傍晚。你走出屋门，太阳已经很低了，海面上一片金。\n" +
                  "你走到石碑前。上面那一行旧字还在：“敌军火攻浮桥，第三旅死守桥头，全员殉国。”\n"
                : "Evening. You step outside. The sun is low, and the sea has gone gold.\n" +
                  "You walk to the stele. The old line is still there: \"The enemy burned the pontoon bridge. The Third Brigade held the bridgehead; all perished.\"\n";
            opening += FormatSteleReadback(zh);
            opening += zh ? "你站在那儿，看了很久。\n" : "You stand there a long time.\n";
            string arrives = zh
                ? "身后有脚步声。是沈砾。她把扳手插在腰间，手上还有油。\n" +
                  "太阳一点一点沉下去。街巷里的灯一盏一盏亮起来，从码头那头，一直亮到你们身后。\n"
                : "Footsteps behind you. Shen Li, wrench tucked in her belt, oil still on her hands.\n" +
                  "The sun sinks a little at a time. Lamps come on along the lanes one by one, from the far end of the dock all the way to the street behind you.\n";
            switch (session.ClosingTone)
            {
                case M16RespectAgencyTone.RespectedOthersChoices:
                    return opening + arrives + (zh
                        ? "沈砾：“这一路，你没替他们把日子过完。每个人都自己选了路，挺好。”\n" +
                          "沈砾：“……天黑了，回去吃饭吧。椅子给你留着。”\n" +
                          "她转身往工坊走。走了两步，停下来，等你。"
                        : "Shen Li: \"All this way, you didn't live their lives for them. Everyone picked their own road. That's good.\"\n" +
                          "Shen Li: \"...It's getting dark. Come home and eat. I saved you a chair.\"\n" +
                          "She starts back toward the workshop, stops after two steps, and waits for you.");
                case M16RespectAgencyTone.DecidedForOthersOften:
                    return opening + arrives + (zh
                        ? "她拍了拍腰间的扳手，偏头看了你一眼。\n" +
                          "沈砾：“你这人啊，连别人上哪条船都要替人挑。”\n" +
                          "沈砾：“下回替人拿主意之前，先问一句人家自己想不想。……走吧，进屋吃饭。”\n" +
                          "她往回走了两步，停下来，等你。"
                        : "She taps the wrench at her belt and gives you a sideways look.\n" +
                          "Shen Li: \"You. You'd even pick which boat other people get on.\"\n" +
                          "Shen Li: \"Next time, before you decide for someone, ask them what they want. ...Come on. Let's eat.\"\n" +
                          "She walks two steps, stops, and waits for you.");
                case M16RespectAgencyTone.PartedWaysWithClosure:
                    return opening + (zh
                        ? "身后有脚步声。是沈砾。她不是来陪你看海的，是来作最后的交代。\n" +
                          "她平静地把一件修好的旧物件递还给你。\n" +
                          "沈砾：“这件东西修好了，账也清了。往后各走各的路。海上风大，自己保重。”\n" +
                          "她转身走了。太阳一点一点沉下去，街巷里的灯一盏一盏亮起来。"
                        : "Footsteps behind you. Shen Li. She hasn't come to watch the sea with you; she's come to settle things.\n" +
                          "She calmly hands back something old of yours, mended.\n" +
                          "Shen Li: \"It's fixed, and the account is clear. We go our own ways from here. The wind's strong at sea. Take care of yourself.\"\n" +
                          "She turns and goes. The sun sinks a little at a time, and lamps come on along the lanes one by one.");
                case M16RespectAgencyTone.NeutralMixedExperience:
                    return opening + arrives + (zh
                        ? "她把扳手往腰间塞了塞。\n" +
                          "沈砾：“我还想在这儿站一会儿。你呢？”\n" +
                          "她等你开口。"
                        : "She pushes the wrench further into her belt.\n" +
                          "Shen Li: \"I want to stand here a while longer. You?\"\n" +
                          "She waits for you to answer.");
                default:
                    return opening + (zh
                        ? "太阳一点一点沉下去。海风吹过港口，远处的渡船归港。街巷里的灯一盏一盏亮起来，从码头那头，一直亮到你身后。\n" +
                          "你还不想回去。"
                        : "The sun sinks a little at a time. The sea wind crosses the harbor; out on the water, the ferry is coming home. Lamps come on along the lanes one by one, from the far end of the dock all the way to the street behind you.\n" +
                          "You're not ready to go in yet.");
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
            pager.Sync();
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        private void FocusFirstInteractable()
        {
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
                    if (submitting) return;
                    var spot = (M16StandingSpot)(index + 1);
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
                    break;
            }
        }

        private void HandlePageTurned()
        {
            if (!disposed && session.Phase == M16Phase.Completed)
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
