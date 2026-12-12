using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored UGUI dialogue and decision panel for M06 ("她没有在原地等你").
    /// Steps cleanly through Shen Li's vessel/draft briefing (N77), pump-room
    /// witnesses, optional family-letter delivery (N76), Oulin's retaliation
    /// truth, and the four mutually exclusive rescue plans with save retry.
    /// </summary>
    public sealed class M06PumpRoomReunionView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly M06PumpRoomReunionSession session;
        private Action<M06RescuePlan> onPlanConfirmed;
        private bool submittingPlan;
        private bool portraitLayout;
        private bool disposed;
        // The letter whose handoff was just played (presentation only).
        private M06FamilyLetterRecipient? lastLetter;
        private RpgDialoguePager pager;
        private Text nextLabel;

        public M06PumpRoomReunionSession Session => session;
        /// <summary>Reads each reunion beat a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public RectTransform Panel => panel;
        public bool IsDisposed
        {
            get
            {
                if (!disposed && CanvasDestroyed()) Dispose();
                return disposed;
            }
        }
        public Text Heading => heading;
        public Text Body => body;
        public Button AdvanceButton => advanceButton;
        public Button GreetingBringBackButton => choiceButtons[0];
        public Button GreetingWrenchButton => choiceButtons[1];
        public Button GreetingWithdrawalOrChannelButton => choiceButtons[2];
        public Button OfficialHandoverButton => choiceButtons[0];
        public Button CargoCoverButton => choiceButtons[1];
        public Button MinerShutdownButton => choiceButtons[2];
        public Button ForceBreakoutButton => choiceButtons[3];
        public Button ShenAskButton => choiceButtons[0];
        public Button ShenHelpButton => choiceButtons[1];
        public Button ShenWaitButton => choiceButtons[2];
        public Button TaoJiLetterButton => choiceButtons[0];
        public Button LedgerLetterButton => choiceButtons[1];
        public Button ReturnedLetterButton => choiceButtons[2];

        public M06PumpRoomReunionView(
            Transform parent,
            M06PumpRoomReunionSession session,
            Action<M06RescuePlan> onPlanConfirmed)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onPlanConfirmed = onPlanConfirmed ?? throw new ArgumentNullException(nameof(onPlanConfirmed));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M06 pump room reunion canvas", 134).gameObject;

            var holder = new GameObject("M06 reunion bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 244f);
            panel.anchoredPosition = new Vector2(0f, 132f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M06 reunion border",
                new Vector2(904f, 244f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M06 reunion backing",
                new Vector2(900f, 240f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 96f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 27f), new Vector2(842f, 102f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-216f, -46f),
                new Vector2(216f, -46f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M06 reunion choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            advanceButton = RpgUiTheme.CreateButton(
                panel, "M06 reunion advance", new Vector2(302f, -92f),
                new Vector2(222f, 36f), 15, out advanceLabel);
            advanceButton.onClick.AddListener(HandleAdvanceClick);

            // Each beat is read a page at a time at the authored size rather
            // than best-fit shrunk into the box; the replies, plans and the
            // advance control wait for the reading. The heading is the beat's
            // place title on narration and turns into a nameplate while
            // someone speaks ("沈砾：“……”" / "Shen Li: \"...\"" shows
            // 沈砾 / Shen Li over the line alone); Refresh rewrites the title
            // before every page sync, so narration pages always restore it.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Shen Li", "沈砾", "Xiaoqi", "小七", "Oulin", "欧林", "Uncle Liang", "梁伯",
                "Yida", "易达", "Miner", "矿工");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(advanceButton);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float addedHalf = portrait ? 22f : 0f;
            float height = portrait ? 836f + 2f * addedHalf : 244f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 428f + addedHalf : 132f);

            SetRect(heading.rectTransform, 0f, portrait ? 370f + addedHalf : 96f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 142f + addedHalf : 27f, 842f, portrait ? 376f : 102f);
            SetType(body, portrait ? 29 : 15);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);

            var legacyChoicePositions = new[]
            {
                new Vector2(-216f, -46f),
                new Vector2(216f, -46f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -98f - addedHalf - 86f * i) : legacyChoicePositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 414f, portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
            }

            float legacyAdvanceX = session.Stage == M06ReunionStage.LetterHandoff ? 216f : 302f;
            SetRect((RectTransform)advanceButton.transform,
                portrait ? 0f : legacyAdvanceX, portrait ? -356f - addedHalf : -92f,
                portrait ? 842f : 222f, portrait ? 72f : 36f);
            SetType(advanceLabel, portrait ? 28 : 15);

            LayoutRescuePlanChoices();
            pager.Sync();
        }

        private void LayoutRescuePlanChoices()
        {
            bool planning = session.Stage == M06ReunionStage.RescuePlanDecision;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, portraitLayout ? (planning ? 82f : 72f) : 36f);
                SetType(choiceLabels[i], portraitLayout ? (planning ? 32 : 28) : 14);
                // Fit the two lines without dropping the font size on the narrow canvas.
                choiceLabels[i].lineSpacing = portraitLayout && planning ? 0.88f : 1f;
            }

            if (!planning)
                return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            for (int i = 0; i < choiceLabels.Length; i++)
            {
                string label = M06PumpRoomReunionSession.FormatPlanLabel((M06RescuePlan)(i + 1), zh);
                int cost = portraitLayout ? label.IndexOf(zh ? '（' : '(') : -1;
                choiceLabels[i].text = cost > 0
                    ? label.Substring(0, cost).TrimEnd() + "\n" + label.Substring(cost) : label;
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

        public void Refresh()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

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

            switch (session.Stage)
            {
                case M06ReunionStage.VesselBriefing:
                    heading.text = zh ? "地下主泵房 · 重逢" : "UNDERGROUND PUMP HALL · REUNION";
                    body.text = (zh
                        ? "夜。巨大的排水泵在铁壁之间轰鸣，水声大得要提高嗓子才听得清。旁边一个小阀被拆开了，零件按顺序摆在一块布上。\n沈砾蹲在阀前，背对着门。她没有先看你，先看你身后那条水道，像在估那里能走多大的船。\n沈砾：“几个人？吃水线多深？”\n"
                        : "Night. The great drainage pump roars between the iron walls, so loud you have to raise your voice. Beside it a small valve lies stripped, its parts laid out in order on a cloth.\nShen Li crouches at the valve with her back to the door. She does not look at you first. She looks past you, at the channel you came in by, as if judging what size of boat it could take.\nShen Li: \"How many? How deep is the draft?\"\n") +
                        session.FormatVesselBriefing(zh) +
                        (zh
                            ? "\n沈砾听完，点了点头，像在核一张图纸。\n沈砾：“……行。”\n然后她才转过头来看你。那一眼很短，短得像是怕看久了会出什么事。\n沈砾：“你瘦了。这不公平，被关的是我。”"
                            : "\nShen Li hears you out and nods, as if checking a blueprint.\nShen Li: \"...Fine.\"\nOnly then does she turn to look at you. The look is short, as if a longer one might break something.\nShen Li: \"You got thin. That's not fair. I'm the one who was locked up.\"");
                    ShowChoice(0, zh ? "沈砾，我来接你了。" : "Shen Li. I came to bring you back.");
                    ShowChoice(1, zh ? "三个月没见，你给扳手起的名字还是那么难听。" : "Three months, and your wrench names are still ugly.");
                    ShowChoice(2, session.FormatWithdrawalOrChannelChoice(zh));
                    KeepReadingFocus(choiceButtons[0]);
                    break;

                case M06ReunionStage.PumpRoomWitnesses:
                    heading.text = zh ? "地下主泵房 · 泵房里的人" : "UNDERGROUND PUMP HALL · THE PUMP CREW";
                    body.text = zh
                        ? "沈砾（擦了把汗，没有笑）：“迟到三个月。你知道三个月我能修多少台泵吗？”\n她没给你留出感动的工夫，把一把扳手塞进你手里，朝拆开的阀努了努嘴。\n沈砾：“别站着。扶住那边，我拧这边。”\n你扶住了。铁很凉，全是油。她拧螺母时，你看见她虎口裂了一道口子，结着黑痂，她大概自己都不记得了。\n泵台底下，一个十五岁上下的少年往上递工具，递得比她拧得还快。她叫他小七，他叫她“师傅”。\n沈砾朝他伸手要扳手。小七问：“哪把？”“税务官。”“它为什么叫税务官？”“因为你不敲它，它不理你。”\n小七又去问门边修锁的欧林，手指着最外层通道口那把暗锁。\n小七：“那把几分？”\n欧林（擦锁的手停了一下）：“那把不评。”\n角落里，梁伯蹲在铁炉前偷偷煎盐鱼，火开得很大，油星子噼啪往外跳。沈砾喊了一声“火太大了！”\n梁伯：“这是梁伯的规矩，鱼要大火！”\n管事易达提着灯进来巡查，看了一眼多出来的你，在本子上划了一道，把一包茶放在铁台上。\n易达：“鲁斯先生问沈工好。”\n他转身走了。那包茶沈砾没碰，也没扔。每个人经过铁台，都绕开一点。"
                        : "Shen Li wipes the sweat off her face. She does not smile.\nShen Li: \"Three months late. Do you know how many pumps I can fix in three months?\"\nShe gives you no time to be moved. She shoves a wrench into your hand and jerks her chin at the stripped valve.\nShen Li: \"Don't just stand there. Hold that side, I'll turn this one.\"\nYou hold it. The iron is cold and slick with oil. As she turns the nut you see a split across the web of her hand, crusted black. She has probably forgotten it.\nUnder the pump platform a boy of about fifteen passes tools up faster than she can use them. She calls him Xiaoqi; he calls her \"Master.\"\nShen Li holds out her hand for the wrench. \"Which one?\" Xiaoqi asks. \"The Tax Collector.\" \"Why's it called the Tax Collector?\" \"Because it won't listen till you hit it.\"\nXiaoqi turns to Oulin, mending a lock by the door, and points at the hidden lock on the outermost passage.\nXiaoqi: \"What score is that one?\"\nOulin (pausing): \"That one I don't score.\"\nIn the corner Uncle Liang crouches at the stove, frying salt fish on the sly over a roaring flame, fat spitting. \"Your fire's too high!\" Shen Li calls over.\nUncle Liang: \"Uncle Liang's rule: fish wants a big fire!\"\nSteward Yida comes through on his rounds with a lamp. He looks at you, the one extra face in the room, makes a mark in his book and sets a packet of tea on the iron bench.\nYida: \"Mr. Rus sends his regards to Engineer Shen.\"\nHe leaves. Shen Li neither touches the tea nor throws it out. Everyone who passes the bench steps a little wide of it.";
                    ShowAdvance(session.HasCarriedLetters && !session.LettersHandled
                        ? (zh ? "把带来的信拿出来" : "Take out the letters")
                        : (zh ? "等换班的钟响" : "Wait for the shift bell"));
                    break;

                case M06ReunionStage.LetterHandoff:
                    heading.text = zh ? "换班之前 · 家书" : "BEFORE THE SHIFT CHANGE · LETTERS";
                    body.text = FormatLetterScene(zh);
                    PositionLetterHandoffControls();
                    ShowChoice(0, FormatLetterChoice(M06FamilyLetterRecipient.TaoJi, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.TaoJi));
                    ShowChoice(1, FormatLetterChoice(M06FamilyLetterRecipient.LedgerMiner, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.LedgerMiner));
                    ShowChoice(2, FormatLetterChoice(M06FamilyLetterRecipient.PendingMiner, zh),
                        !session.IsLetterHandled(M06FamilyLetterRecipient.PendingMiner));
                    if (session.LettersHandled)
                        ShowAdvance(zh ? "跟着换班的人往外走" : "Walk out with the shift");
                    else if (!session.IsLetterHandled(M06FamilyLetterRecipient.TaoJi))
                        KeepReadingFocus(choiceButtons[0]);
                    else if (!session.IsLetterHandled(M06FamilyLetterRecipient.LedgerMiner))
                        KeepReadingFocus(choiceButtons[1]);
                    else
                        KeepReadingFocus(choiceButtons[2]);
                    break;

                case M06ReunionStage.OulinRetaliationTruth:
                    heading.text = zh ? "换班廊道 · 欧林" : "SHIFT CORRIDOR · OULIN";
                    body.text = zh
                        ? "换班的钟响了。你跟着换班的人往外走。欧林走在你旁边，擦着手里那把锁，不看你，声音压得很低。\n欧林：“沈砾在这儿替鲁斯修了十年的升降机和排水泵。产量翻了一倍，口粮跟产量挂钩。三百人因此吃饱了，鲁斯的账也更漂亮。”\n欧林：“矿工里有人叫她‘救命的’，有人叫她‘鲁斯的工程师’。”\n欧林：“你逃走以后那个月，鲁斯扣了半数口粮报复。有两个老矿工没熬过去，其中一个叫老张。”\n欧林：“她自己没说。她打算自己扛。”\n你回过头。泵房的门半开着，沈砾还蹲在那个阀前，低着头。"
                        : "The shift bell rings. You walk out with the changing shift. Oulin falls in beside you, polishing the lock in his hands, not looking at you, his voice very low.\nOulin: \"Ten years she's kept Rus's lifts and drainage pumps running. Output doubled, and rations are tied to output. Three hundred people ate because of her, and Rus's books looked all the better for it.\"\nOulin: \"Some of the miners call her 'the one who saved us.' Some call her 'Rus's engineer'.\"\nOulin: \"The month after you got out, Rus cut half the rations to get even. Two old miners didn't make it. One of them was Old Zhang.\"\nOulin: \"She hasn't told you. She means to carry it alone.\"\nYou look back. The pump-room door stands half open. Shen Li is still crouched at the valve, head down.";
                    ShowAdvance(zh ? "回泵房去" : "Go back to the pump room");
                    break;

                case M06ReunionStage.ShenResponse:
                    heading.text = zh ? "地下主泵房 · 阀前" : "UNDERGROUND PUMP HALL · AT THE VALVE";
                    body.text = zh
                        ? "你走回泵台。沈砾还在跟阀上最难缠的那颗螺母较劲，没有抬头。水声一直在响。"
                        : "You walk back to the pump platform. Shen Li is still fighting the worst nut on the valve and does not look up. The water keeps roaring.";
                    ShowChoice(0, zh ? "“老张的事，你怎么不跟我说？”" : "\"Why didn't you tell me about Old Zhang?\"");
                    ShowChoice(1, zh ? "拿起税务官，帮她稳住螺母" : "Take the Tax Collector, hold the nut");
                    ShowChoice(2, zh ? "把工具递过去，等她开口" : "Pass her tools, wait for her to talk");
                    KeepReadingFocus(choiceButtons[0]);
                    break;

                case M06ReunionStage.RescuePlanDecision:
                    heading.text = zh ? "地下主泵房 · 下层五百人" : "UNDERGROUND PUMP HALL · FIVE HUNDRED BELOW";
                    body.text = FormatShenReply(zh) + "\n" + (zh
                        ? "沈砾带你走到泵房尽头，掀开一块铁板。热气和人声一起涌上来：一整层铺位，铺板挨着铺板，有人打鼾，有人咳，有个孩子在梦里喊了一声什么。\n沈砾：“下层，五百人。”\n她把铁板放下，指着那台比一间屋子还大的主泵。\n沈砾：“这台泵要是无准备停转，下层的排水就停，三天水漫。我不是不想走。”\n沈砾：“不管走哪条路，都得先把接手的人教会、把手摇备用泵留下。不能为了出港，淹了后面的人。”\n欧林报出哪道门的锁几分，小七说哪段矿道夜里漏水，梁伯说哪个看守爱吃他的鱼。四条路慢慢在铁台上摆开。\n沈砾：“你挑。我干活。”"
                        : "Shen Li takes you to the far end of the pump room and lifts an iron plate. Heat and voices rise together: a whole level of bunks, board against board. Someone snores, someone coughs, a child cries out in its sleep.\nShen Li: \"Down there. Five hundred people.\"\nShe drops the plate and points at the main pump, bigger than a house.\nShen Li: \"Stop that pump unprepared and their drainage stops. Three days and the water's over them. It's not that I don't want to leave.\"\nShen Li: \"Whatever way we go, first someone learns to run it and a hand pump stays behind. We don't drown the people behind us just to get out.\"\nOulin scores the locks on each door, Xiaoqi tells you which tunnel leaks at night, Uncle Liang which guard likes his fish. Four ways out take shape on the iron bench.\nShen Li: \"You pick. I'll do the work.\"");
                    ShowChoice(0, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.OfficialHandover, zh), !submittingPlan);
                    ShowChoice(1, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.CargoCover, zh), !submittingPlan);
                    ShowChoice(2, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.MinerShutdown, zh), !submittingPlan);
                    ShowChoice(3, M06PumpRoomReunionSession.FormatPlanLabel(M06RescuePlan.ForceBreakout, zh), !submittingPlan);
                    if (!submittingPlan)
                        KeepReadingFocus(choiceButtons[0]);
                    break;

                case M06ReunionStage.Completed:
                    heading.text = zh ? "地下主泵房 · 定下了" : "UNDERGROUND PUMP HALL · DECIDED";
                    body.text = session.ConfirmedPlan.HasValue
                        ? (zh
                            ? "沈砾点了点头，把税务官插回腰间。\n沈砾：“就这么办。我先去把接手的人教会。”"
                            : "Shen Li nods and slides the Tax Collector back into her belt.\nShen Li: \"That's how we do it. I'll go teach whoever takes over.\"")
                        : string.Empty;
                    break;
            }
            LayoutRescuePlanChoices();
            if (pager != null)
                pager.Sync();
        }

        // The body was just written: page it, then keep focus on the next
        // control while more of the beat waits (Submit / Pad A turns the
        // page), otherwise on the scene's own control.
        private void KeepReadingFocus(Button target)
        {
            if (pager != null)
            {
                pager.Sync();
                if (pager.IsReading && pager.NextButton != null &&
                    pager.NextButton.gameObject.activeInHierarchy)
                    target = pager.NextButton;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, target);
        }

        private string FormatLetterChoice(M06FamilyLetterRecipient recipient, bool zh)
        {
            M06FamilyLetterStatus status = session.LetterDelivery.StatusFor(recipient);
            switch (recipient)
            {
                case M06FamilyLetterRecipient.TaoJi:
                    if (status == M06FamilyLetterStatus.DeliveredAndReadTwice)
                        return zh ? "陶霁 · 她读了两遍" : "Tao Ji · she read it twice";
                    return zh ? "把「我把门槛修好了」交给女木匠陶霁"
                        : "Give \"I fixed the doorstep\" to Tao Ji";
                case M06FamilyLetterRecipient.LedgerMiner:
                    if (status == M06FamilyLetterStatus.DeliveredUnread)
                        return zh ? "账目家书 · 揣进怀里，没拆" : "Ledger letter · kept, unopened";
                    return zh ? "把整页账目的家书交给矿工"
                        : "Hand the ledger letter to the miner";
                case M06FamilyLetterRecipient.PendingMiner:
                    if (status == M06FamilyLetterStatus.ReturnedPending)
                        return zh ? "第三封 · 他说想想怎么回" : "Third letter · he'll think on a reply";
                    return zh ? "把第三封信递给那位矿工"
                        : "Offer the third letter to the miner";
                default:
                    throw new ArgumentOutOfRangeException(nameof(recipient));
            }
        }

        // After a handoff only that handoff plays, so the reader does not
        // page through the opening again after every letter.
        private string FormatLetterScene(bool zh)
        {
            switch (lastLetter)
            {
                case M06FamilyLetterRecipient.TaoJi:
                    return zh
                        ? "收到“我把门槛修好了”的，是女木匠陶霁。她当场拆开，读了两遍，折成很小的一块，塞进工具包最里面的夹层，又把工具包的带子勒紧了一格。\n她没有问你外面是什么样子。"
                        : "\"I fixed the doorstep\" goes to Tao Ji, the carpenter. She opens it on the spot and reads it twice, folds it very small, tucks it into the innermost pocket of her tool bag and pulls the strap one notch tighter.\nShe does not ask you what it is like outside.";
                case M06FamilyLetterRecipient.LedgerMiner:
                    return zh
                        ? "收到一整页账目的矿工没有拆。他把信揣进怀里，隔着衣服拍了拍。"
                        : "The miner whose letter is a full page of household accounts does not open it. He tucks it inside his shirt and pats it through the cloth.";
                case M06FamilyLetterRecipient.PendingMiner:
                    return zh
                        ? "还有一个矿工，看了一眼信皮，把信还给你。\n矿工：“我想想怎么回。”\n那封信又回到了你的口袋里。"
                        : "Another miner glances at the envelope and hands it back.\nMiner: \"Let me think how to answer.\"\nThe letter goes back into your pocket.";
                default:
                    return zh
                        ? "换班之前，你把带来的信一封一封拿出来。八封信里，有三位收信人今晚就在泵房附近；剩下的五封，还得等你找到人。"
                        : "Before the shift changes you take out the letters you brought, one by one. Of the eight, three are for people working near the pump room tonight; the other five will have to wait until you find who they're for.";
            }
        }

        private void PositionLetterHandoffControls()
        {
            if (portraitLayout)
            {
                ((RectTransform)choiceButtons[2].transform).anchoredPosition =
                    new Vector2(0f, -292f);
                ((RectTransform)advanceButton.transform).anchoredPosition =
                    new Vector2(0f, -378f);
                return;
            }
            ((RectTransform)choiceButtons[2].transform).anchoredPosition =
                new Vector2(-216f, -92f);
            ((RectTransform)advanceButton.transform).anchoredPosition =
                new Vector2(216f, -92f);
        }

        private string FormatShenReply(bool zh)
        {
            switch (session.SelectedShenResponse)
            {
                case M06ShenResponse.AskAboutMiners:
                    return zh
                        ? "你问她老张的事。她手里的扳手停住了。\n沈砾：“我顶得住。——是，顶得住和该顶是两回事，别拿那种眼神看我。”"
                        : "You ask her about Old Zhang. The wrench stops in her hand.\nShen Li: \"I can take it. —Yes, being able to take it and having to are two different things. Don't look at me like that.\"";
                case M06ShenResponse.HelpRepairValve:
                    return zh
                        ? "你拿起税务官，替她稳住阀上最难缠的那颗螺母。她没有说话，把垫片递给你。你们蹲在泵边拧了很久。阀装回去，试通，水流过去的声音变得平顺了。\n她靠在铁壳上，低声跟你说了老张走的那天。她说得很慢，一句和一句之间隔得很长。你没有打断她，泵在你们背后一直转。"
                        : "You pick up the Tax Collector and hold the worst nut on the valve steady for her. She says nothing and passes you a washer. You crouch at the pump and work for a long time. The valve goes back on, you test it, and the water runs smooth.\nShe leans against the casing and tells you, quietly, about the day Old Zhang died. She speaks slowly, with long gaps between the sentences. You do not interrupt. Behind you the pump keeps turning.";
                case M06ShenResponse.LetHerSpeak:
                    return zh
                        ? "你把旁边的工具递过去，一句也没问。她把阀盖扣回去，才低声开口。\n沈砾：“那个月少了两副碗。先把这班人送出去，行吗？”"
                        : "You pass her the tools beside you and ask nothing. Only when she has the valve cover back on does she speak, low.\nShen Li: \"We set out two fewer bowls that month. Let's get this shift out first. All right?\"";
                default:
                    return string.Empty;
            }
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
            KeepReadingFocus(advanceButton);
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            if (session.Stage == M06ReunionStage.LetterHandoff && index >= 0 && index <= 2)
            {
                if (!session.TryDeliverCarriedLetter((M06FamilyLetterRecipient)index))
                    throw new InvalidOperationException(
                        "Unable to record the current M06 family-letter handoff.");
                lastLetter = (M06FamilyLetterRecipient)index;
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.VesselBriefing && index >= 0 && index <= 2)
            {
                session.AnswerVesselBriefing((M06ReunionGreeting)index);
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.ShenResponse && index >= 0 && index <= 2)
            {
                session.RespondToShen((M06ShenResponse)(index + 1));
                Refresh();
                return;
            }

            if (session.Stage == M06ReunionStage.RescuePlanDecision && !submittingPlan && index >= 0 && index <= 3)
            {
                M06RescuePlan plan = (M06RescuePlan)(index + 1);
                submittingPlan = true;
                Refresh();
                try
                {
                    onPlanConfirmed?.Invoke(plan);
                    if (session.Stage == M06ReunionStage.Completed)
                        onPlanConfirmed = null;
                }
                finally
                {
                    submittingPlan = false;
                    if (!disposed) Refresh();
                }
            }
        }

        private void HandleAdvanceClick()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!advanceButton.IsActive() || !advanceButton.IsInteractable())
                return;

            switch (session.Stage)
            {
                case M06ReunionStage.PumpRoomWitnesses:
                    session.WitnessPumpRoomAndInspection();
                    Refresh();
                    break;
                case M06ReunionStage.LetterHandoff:
                    if (session.ContinueAfterLetterHandoff())
                        Refresh();
                    break;
                case M06ReunionStage.OulinRetaliationTruth:
                    session.HearOulinRetaliationTruth();
                    Refresh();
                    break;
            }
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || body == null ||
                advanceButton == null || advanceLabel == null ||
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
            onPlanConfirmed = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advanceButton != null) advanceButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
