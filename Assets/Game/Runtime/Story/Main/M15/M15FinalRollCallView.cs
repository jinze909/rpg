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
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Aunt Jiang", "姜婶", "Han Qiao", "韩峤", "Xiaoqi", "小七", "Stonemason", "石匠");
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
            ApplyPortraitLayout();
            pager?.Sync();
        }

        private void ApplyPortraitLayout()
        {
            bool portrait = viewportAspect > 0f && viewportAspect <= 0.6f;
            if (portrait == portraitLayout) return;
            portraitLayout = portrait;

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
                // Enlarge into a dedicated portrait footer without covering the body or first choice.
                nextRect.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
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
            heading.rectTransform.anchoredPosition = new Vector2(backStep ? -156f : portrait ? -140f : -127f, headingY);
            heading.rectTransform.sizeDelta = new Vector2(backStep ? 530f : portrait ? 562f : 588f, portrait ? 56f : 28f);

            RectTransform previous = (RectTransform)previousButton.transform;
            previous.anchoredPosition = new Vector2(backStep ? 268f : portrait ? 290f : 306f, headingY);
            previous.sizeDelta = new Vector2(backStep ? 306f : portrait ? 262f : 230f, portrait ? 56f : 30f);
            previousLabel.fontSize = previousLabel.resizeTextMaxSize = backStep
                ? (step == M15RollCallViewStep.SelectSteleInscription ? 30 : 28)
                : portrait ? 24 : 14;
            previousLabel.resizeTextForBestFit = !backStep;
            previousLabel.rectTransform.offsetMin = backStep ? new Vector2(6f, 2f) : new Vector2(10f, 2f);
            previousLabel.rectTransform.offsetMax = backStep ? new Vector2(-6f, -2f) : new Vector2(-10f, -2f);
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            ApplyPortraitLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = previousLabel.font = font;
            bool canGoBack = !submitting && !session.IsCompleted &&
                (step == M15RollCallViewStep.SelectIdentityResponse || step == M15RollCallViewStep.SelectSteleInscription);
            previousLabel.text = step == M15RollCallViewStep.SelectSteleInscription
                ? (zh ? "再想想怎么应声" : "Rethink your answer")
                : (zh ? "换一个人来念" : "Let someone else read");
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
                    heading.text = zh ? "临潮纪念日 · 最后一次点名" : "LINCHAO MEMORIAL · FINAL ROLL CALL";
                    body.text = FormatHarborAndRosterBody(zh);
                    ShowChoice(0, zh ? "“我自己念。”" : "\"I'll read it myself.\"");
                    ShowChoice(1, zh ? "“韩峤，你来念。”" : "\"Han Qiao, you read it.\"");
                    ShowChoice(2, zh ? "“姜婶，你愿意念吗？”" : "\"Aunt Jiang, will you read?\"");
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M15RollCallViewStep.SelectIdentityResponse:
                    heading.text = zh ? "石碑前 · 点名" : "AT THE STELE · ROLL CALL";
                    body.text = FormatRollCallBody(zh);
                    ShowChoice(0, selectedReader == M15RollCallReader.Protagonist
                        ? (zh ? "念出自己的真名，当众答“在”" : "Read my own name and answer")
                        : (zh ? "念出我的真名，我当众答“在”" : "Say my true name; I'll answer"));
                    ShowChoice(1, zh ? "合上这一页，散场后再应声" : "Close the page; answer later");
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M15RollCallViewStep.SelectSteleInscription:
                    heading.text = zh ? "石碑上写什么" : "WHAT GOES ON THE STELE";
                    body.text = FormatIdentityAnswerBody(zh) + "\n" + FormatSteleBody(zh);
                    bool canCarve = session.CanChooseSteleInscription(M15SteleInscription.CarveConsentedVerifiedNames);
                    ShowChoice(0, zh ? "保留原文，不添一字" : "Leave the stele as it is", !submitting);
                    ShowChoice(1, zh ? "加一行“他们活着回来了”" : "Add \"They came back alive\"", !submitting);
                    ShowChoice(2, zh ? "刻上按过手印的名字" : "Carve the names of the willing", !submitting && canCarve);
                    ShowChoice(3, zh ? "预留新行，不刻字" : "Reserve a blank new line", !submitting);
                    if (!submitting)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M15RollCallViewStep.Completed:
                    heading.text = zh ? "石碑前 · 点名礼成" : "AT THE STELE · THE ROLL CALL IS DONE";
                    body.text = FormatCompletedBody(zh);
                    // The stele result stays up until the player moves on.
                    ShowChoice(0, zh ? "继续" : "Continue");
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(CloseEndingButton));
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // Part one of the chapter: the harbor in the days after the passage
        // home, the night that followed, and a year on, the memorial square.
        private string FormatHarborAndRosterBody(bool zh)
        {
            string xiaoqiLine = session.XiaoqiHasCustomName
                ? (zh
                    ? "名册上，小七那一行写的是他自己起的名字：" + session.XiaoqiCustomName + "。"
                    : "On the roster, Xiaoqi's line carries the name he chose himself: " + session.XiaoqiCustomName + ".")
                : (zh
                    ? "名册上，小七那一行写的还是编号：七十二。他说过，想要一个自己的名字。"
                    : "On the roster, Xiaoqi's line still gives his number: Seventy-two. He has said he wants a name of his own.");
            if (zh)
            {
                return "白天的临潮港。码头上卸船，认亲，抬担架，铺盖卷一卷一卷摆在安置空地上。\n" +
                    "一个妇人站在跳板底下，仰着头，一张一张地看下来的脸。篮子里是一只煮熟的鸡蛋，早已凉透。那个瘦得像竹竿的男人蹲下来，捧着那只凉鸡蛋，没有吃，先哭了。他的袖口上，有一道拆掉蓝布以后留下的针眼。\n" +
                    "登记桌前，核验过的人一个一个报名字，领工钱，领新住处的门牌。也有人摇摇头，说他不回乡，登记的人就在他那一行写上“本人愿留”。\n" +
                    "没有人在码头上宣布谁赢了。你只是在自己做出来的这些事里走，一张脸一张脸地认。\n" +
                    "那天夜里，有人在码头上点了一堆火，煮了一锅很难吃的汤。一人一只碗，没有人评价，所有人都喝完了。有人举碗，也有人背过身，偷偷擦眼睛。你没有看他们。\n" +
                    "又是一年纪念日。石碑前的广场站满了人，比去年的多。糖人摊还在老地方，老汉捏出来的英雄还是那张脸，鼻子很直。\n" +
                    "这一次念的是你的名册。" + xiaoqiLine + "\n" +
                    "谁来念，你想了很久。";
            }
            return "Daytime at Linchao Harbor. Ships unload, families find each other, stretchers go by, and bedrolls are laid out on the open ground.\n" +
                "A woman stands at the foot of a gangplank, studying each face that comes down. In her basket is one boiled egg, long gone cold. The man who stops in front of her, thin as a bamboo pole, crouches, holds the cold egg in both hands, and starts to cry before he can eat it. His cuff still shows the needle holes where the blue cloth was cut away.\n" +
                "At the registration table, the people whose names have been checked come up one by one to give their names and collect their wages and a new house number. One man shakes his head: he isn't going home. The clerk writes \"stays by choice\" on his line.\n" +
                "No one on the dock announces who won. You just walk through what you made happen, one face at a time.\n" +
                "That night someone lights a fire on the dock and cooks a pot of terrible soup. Everyone gets a bowl; nobody comments, and everyone finishes it. Some raise their bowls. Some turn away to wipe their eyes. You don't look at them.\n" +
                "Another year, another memorial day. The square before the stele is fuller than last year. The candy-figure stall is in its old spot; the hero the old man pulls from sugar still has that face, and that very straight nose.\n" +
                "This time, it's your roster being read. " + xiaoqiLine + "\n" +
                "Who should read it? You think about that for a long time.";
        }

        // Part two: the roll call itself, read by whoever the player asked,
        // up to the last page and the one name on it.
        private string FormatRollCallBody(bool zh)
        {
            bool named = session.XiaoqiHasCustomName;
            string xiaoqi = session.XiaoqiCustomName;
            if (selectedReader == M15RollCallReader.Protagonist)
            {
                if (zh)
                {
                    return "你把名册捏在手里。纸很薄，名字很多。\n" +
                        "你先把规矩说在前头：每个名字，念三遍；听见本人答，就停；没有人答的，念满三遍，名字也不划去。\n" +
                        "你开始念。有人答得很轻，有人答得很响，也有人从人群后面一路挤上来，才喊出那一声“在”。\n" +
                        (named
                            ? "念到小七那一行，你念出他自己起的那个名字：“" + xiaoqi + "。”\n" +
                              "小七：“在！”\n" +
                              "台下有人笑出了声，不是笑他。\n"
                            : "念到小七那一行，你念的是编号：“七十二。”\n" +
                              "小七：“在。”\n" +
                              "小七（小声）：“……我还是想有个自己的名字。”\n") +
                        "有几个名字，你念满了三遍，没有人答。你抬起头，对着人群说：“下次。”名字留在册子上，没有划。\n" +
                        "你翻到最后一页。页上只有一个名字：你自己的。\n" +
                        "你知道这一页念出来意味着什么：官署要来核，抚恤要停，这些年的账要一笔一笔重新对。合上它，旧账也还在，谁想查，都查得到。";
                }
                return "You hold the roster. The paper is thin; there are a lot of names.\n" +
                    "You say the rule first: each name, three times. Stop when the person answers. If no one does, read all three, and don't cross the name off.\n" +
                    "You begin. Some answer softly, some loudly; one pushes all the way from the back of the crowd before shouting \"Here.\"\n" +
                    (named
                        ? "At Xiaoqi's line you read the name he chose himself: \"" + xiaoqi + ".\"\n" +
                          "Xiaoqi: \"Here!\"\n" +
                          "Someone in the crowd laughs out loud. Not at him.\n"
                        : "At Xiaoqi's line you read his number: \"Seventy-two.\"\n" +
                          "Xiaoqi: \"Here.\"\n" +
                          "Xiaoqi (quieter): \"...I still want a name of my own.\"\n") +
                    "A few names you read three times, and no one answers. You look up at the crowd and say, \"Next time.\" The names stay on the roster, uncrossed.\n" +
                    "You turn to the last page. There is only one name on it: yours.\n" +
                    "You know what reading it out means. The harbor office will come to check; the pension stops, and twelve years of accounts get opened up again. Close the page, and the old debts are still there for anyone who looks.";
            }

            bool han = selectedReader == M15RollCallReader.HanQiao;
            string reader = han ? (zh ? "韩峤" : "Han Qiao") : (zh ? "姜婶" : "Aunt Jiang");
            if (zh)
            {
                string pr = han ? "他" : "她";
                string opening = han
                    ? "韩峤站在碑的另一侧，手里抱着那本账册。他翻开名册，像核一笔账那样，先把规矩念清楚。\n" +
                      "韩峤：“每个名字，至多念三遍。有人答，就停。没人答的，名字也不划去。”\n"
                    : "姜婶把纸捏在手里，手背上那些细小的裂口在太阳底下很明显。你去问她的时候，她说她不识字。过了几天，她来找你，说她愿意。是小豆一个字一个字教她认的这些名字，教了一个冬天。\n" +
                      "姜婶：“每个名字，念三遍。听见本人答，就停。没有人答的，念满三遍，名字也不划去。”\n";
                string warning = han
                    ? "韩峤：“这一页念出来，官署就要来核。抚恤停发，这些年的账一笔一笔重新算。”\n" +
                      "韩峤：“不念，我就合上它。可账不会因为合上就没了。”"
                    : "姜婶：“这一页念出来，官署就要来核。抚恤要停，这些年的账，要重新对。”\n" +
                      "姜婶：“不念，我就合上。可旧账不会因为合上就没了，谁想查，还是查得到。”";
                return opening +
                    pr + "清了清嗓子，开始念。有人答得很轻，有人答得很响，也有人从人群后面一路挤上来，才喊出那一声“在”。\n" +
                    (named
                        ? "念到小七那一行，" + pr + "停了一下，换了一种念法。\n" +
                          reader + "：“" + xiaoqi + "。”\n" +
                          pr + "只念了一遍，小七的声音已经盖住了" + pr + "。\n" +
                          "小七：“在！”\n" +
                          "台下有人笑出了声，不是笑他。\n"
                        : "念到小七那一行，" + pr + "念的是编号。\n" +
                          reader + "：“七十二。”\n" +
                          "小七：“在。”\n" +
                          "小七（小声）：“……我还是想有个自己的名字。”\n") +
                    "又有几个名字，念满了三遍，没有人答。" + pr + "抬起头，对着人群说：\n" +
                    reader + "：“下次。”\n" +
                    "名字留在册子上，没有划。" + pr + "翻到最后一页，没有马上念。页上只有一个名字。\n" +
                    warning;
            }

            string he = han ? "he" : "she";
            string He = han ? "He" : "She";
            string him = han ? "him" : "her";
            string his = han ? "his" : "her";
            string openingEn = han
                ? "Han Qiao stands on the far side of the stele, his ledger under his arm. He opens the roster the way he would check an account: the rules first.\n" +
                  "Han Qiao: \"Each name, three times at most. Someone answers, I stop. No answer, the name stays. Nobody gets crossed off.\"\n"
                : "Aunt Jiang holds the page tight; the small cracks on the backs of her hands show in the sun. When you asked her, she said she couldn't read. A few days later she came back and said she would. Xiaodou taught her these names one character at a time, all winter.\n" +
                  "Aunt Jiang: \"Each name, three times. If they answer, I stop. If no one answers, I read all three, and the name stays on the list.\"\n";
            string warningEn = han
                ? "Han Qiao: \"Read this page aloud and the office audits it. The pension stops, and every year of it gets reckoned again.\"\n" +
                  "Han Qiao: \"Or I close it. The account doesn't vanish because the book is shut.\""
                : "Aunt Jiang: \"Once I read this out, the harbor office will come to check. The pension stops, and all these years of accounts get opened up again.\"\n" +
                  "Aunt Jiang: \"Or I close it. But closing it won't make the old debts go away. Anyone who wants to look can still find them.\"";
            return openingEn +
                He + " clears " + his + " throat and begins. Some answer softly, some loudly; one pushes all the way from the back of the crowd before shouting \"Here.\"\n" +
                (named
                    ? "At Xiaoqi's line " + he + " pauses and reads it a different way.\n" +
                      reader + ": \"" + xiaoqi + ".\"\n" +
                      He + " reads it only once. Xiaoqi's voice is already drowning " + him + " out.\n" +
                      "Xiaoqi: \"Here!\"\n" +
                      "Someone in the crowd laughs out loud. Not at him.\n"
                    : "At Xiaoqi's line " + he + " reads the number.\n" +
                      reader + ": \"Seventy-two.\"\n" +
                      "Xiaoqi: \"Here.\"\n" +
                      "Xiaoqi (quieter): \"...I still want a name of my own.\"\n") +
                "A few names are read three times, and no one answers. " + He + " looks up at the crowd.\n" +
                reader + ": \"Next time.\"\n" +
                "The names stay on the roster, uncrossed. " + He + " turns to the last page and doesn't read it right away. There is only one name on it.\n" +
                warningEn;
        }

        // How the last page was answered, as the square saw it. The player
        // may still go back and answer differently before the stele is cut.
        private string FormatIdentityAnswerBody(bool zh)
        {
            bool han = selectedReader == M15RollCallReader.HanQiao;
            bool jiang = selectedReader == M15RollCallReader.AuntJiang;
            if (selectedIdentity == M15FinalIdentityResponse.PublicTrueName)
            {
                if (zh)
                {
                    string called = han ? "韩峤念出了你的名字。你没有等，当着所有人的面，答了一声：“在。”\n"
                        : jiang ? "姜婶念出了你的名字。你没有等，当着所有人的面，答了一声：“在。”\n"
                        : "你念出自己的名字，然后当着所有人的面，自己答了一声：“在。”\n";
                    string after = han
                        ? "韩峤翻开手里的账册，翻到最后一页：那个被墨涂了三次的名字。他蘸了蘸墨，在旁边写了一个字：在。"
                        : jiang
                            ? "姜婶从围裙兜里摸出那只铁盒，打开。十二年的抚恤单据一张一张叠着，最上面压着一张纸条：万一人回来要还。\n" +
                              "姜婶：“按官署说的，一笔一笔算。”\n" +
                              "你没有接铁盒，只抽出最上面那张纸条，折了一折，放进口袋。你说：“这张我收着。提醒我欠谁的。”\n" +
                              "姜婶看着你，嘴角动了动，像是想骂一句，最后只是把铁盒合上了。"
                            : "人群后面，官署的书吏低下头，在本子上记了一笔。";
                    return called +
                        "声音比十二年前大。周围的人回过头来，没有人说话。有人在看你的脸，像在和碑上那张鼻子很直的脸比对，看了很久，才发现两张脸一点也不像。\n" +
                        after;
                }
                string calledEn = han ? "Han Qiao reads your name. You don't wait. In front of everyone, you answer: \"Here.\"\n"
                    : jiang ? "Aunt Jiang reads your name. You don't wait. In front of everyone, you answer: \"Here.\"\n"
                    : "You read out your own name, then, in front of everyone, answer it yourself: \"Here.\"\n";
                string afterEn = han
                    ? "Han Qiao opens his ledger to the last page: the name inked out three times. He wets his brush and writes one word beside it: Here."
                    : jiang
                        ? "Aunt Jiang takes the iron box from her apron pocket and opens it. Twelve years of pension slips lie stacked inside; on top is the note: To pay back if the person comes home.\n" +
                          "Aunt Jiang: \"We'll do it the way the office says. One payment at a time.\"\n" +
                          "You don't take the box. You only slip out that top note, fold it once, and put it in your pocket. \"I'll keep this one,\" you say. \"So I remember who I owe.\"\n" +
                          "Aunt Jiang looks at you. Her mouth twitches as if she wants to scold you; in the end she just closes the box."
                        : "At the back of the crowd, a clerk from the harbor office bends his head and writes something down.";
                return calledEn +
                    "Your voice is louder than it was twelve years ago. People turn around; no one speaks. Some look at your face as if comparing it with the one on the stele, the one with the very straight nose, and after a long while realize the two look nothing alike.\n" +
                    afterEn;
            }

            if (zh)
            {
                string closed = han ? "韩峤看了你一眼，把最后一页合上了，没有念。"
                    : jiang ? "姜婶看了你一眼，把最后一页合上了，没有念。"
                    : "你合上了最后一页，没有念。";
                return closed + "\n" +
                    "等散场以后，人走空了，你再私下应声：只对一个信得过的人，低低地答一声“在”。\n" +
                    "旧账还在。被查的风险，也还在。";
            }
            string closedEn = han ? "Han Qiao glances at you and closes the last page without reading it."
                : jiang ? "Aunt Jiang glances at you and closes the last page without reading it."
                : "You close the last page without reading it.";
            return closedEn + "\n" +
                "You will answer privately afterward, once the square has emptied: one quiet \"Here,\" to one person you trust.\n" +
                "The old debts are still there. So is the chance that someone comes looking.";
        }

        // Part three: the stone, the old line, and what is cut beneath it.
        private string FormatSteleBody(bool zh)
        {
            int count = session.ConsentedVerifiedNamesCount;
            if (zh)
            {
                string stone = showZhonglingStone
                    ? "清晨，钟岭采石场运抵临潮的新碑石已立妥，车辙还印在广场的石板上。石匠把凿子架在碑的下端。\n"
                    : "石匠把凿子架在碑的下端。\n";
                string consent = count > 0
                    ? "单子上，有 " + count + " 个归来的人按了手印，愿意把名字刻上去。"
                    : "单子上还没有一个归来的人按手印。没有手印，一个名字也不能刻。";
                return stone +
                    "碑上那一行旧字还在：“敌军火攻浮桥，第三旅死守桥头，全员殉国。”\n" +
                    "石匠：“旧碑原文保留，这是规矩。底下还有地方。刻什么，你说。”\n" +
                    consent;
            }
            string stoneEn = showZhonglingStone
                ? "At dawn the delivered Zhongling quarry stone stands ready beside the old stele, the carts' tracks still pressed into the square. The stonemason sets his chisel at the foot of the stone.\n"
                : "The stonemason sets his chisel at the foot of the stone.\n";
            string consentEn = count > 1
                ? count + " returnees have pressed their thumbprints to the list, willing to have their names carved."
                : count == 1
                    ? "One returnee has pressed a thumbprint to the list, willing to have a name carved."
                    : "No returnee has pressed a thumbprint to the list yet. Without one, not a single name can be carved.";
            return stoneEn +
                "The old line is still there: \"The enemy burned the pontoon bridge. The Third Brigade held the bridgehead; all perished.\"\n" +
                "Stonemason: \"The original inscription remains. That's the rule. There's room below it. What goes there is your call.\"\n" +
                consentEn;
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
                    stele = zh
                        ? "石匠凿完一个名字，就在旁边多刻一个小小的字：在。不是你要求的，是他们自己商量的。"
                        : "Each time the stonemason finishes a name, he cuts one small word beside it: Here. You didn't ask for it. They agreed on it among themselves.";
                    break;
                case M15SteleInscription.AddReturnedAliveLine:
                    stele = zh
                        ? "旧字底下，多了一行新刻的字：他们活着回来了。"
                        : "Beneath the old words, one new line is cut: They came back alive.";
                    break;
                case M15SteleInscription.LeaveBlank:
                    stele = zh
                        ? "旧字底下空出一行，什么也没刻。"
                        : "Beneath the old words, one line is left empty. Nothing is cut there yet.";
                    break;
                case M15SteleInscription.KeepOriginal:
                    stele = zh
                        ? "碑还是原来的碑。归来的人每天从那一行字底下走过。"
                        : "The stele stays as it was. The ones who came back walk under that line every day.";
                    break;
                default:
                    stele = string.Empty;
                    break;
            }
            string close = zh
                ? "点名散了。名字都留在册子上，一个也没有划。"
                : "The roll call is over. Every name stays on the roster; not one is crossed off.";
            return stele.Length > 0 ? stele + "\n" + close : close;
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
            if (!disposed && step == M15RollCallViewStep.Completed)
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
