using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel driving M07ExtractionNightSession
    /// through route execution (or blocked fallback), Oulin's reverse lock and
    /// Yida's gate, Rus's ledger confrontation, real return-letter collection,
    /// and pre-dawn dock roll call with retry-safe Makinom persistence.
    /// </summary>
    public sealed class M07ExtractionNightView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image primaryIcon;
        private readonly Image secondaryIcon;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Button advanceButton;
        private readonly Text advanceLabel;
        private readonly M07ExtractionNightSession session;
        private readonly int defaultBoardedCount;
        private readonly int fallbackBoardedCount;
        private readonly M07YidaChoice defaultYidaChoice;
        private readonly Func<bool> taoJiRescuedInScene;
        private Action<M07LiangChoice, M07YidaChoice> onRollCallConfirmed;
        private bool submittingRollCall;
        private bool disposed;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;

        public M07ExtractionNightSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the night's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button AdvanceButton => advanceButton;
        public Button ExecutePlanButton => choiceButtons[0];
        public Button PivotFallbackButton => choiceButtons[1];
        public Button ArrestRusButton => choiceButtons[0];
        public Button RusFledButton => choiceButtons[1];
        public Button RusLostContractButton => choiceButtons[2];
        public Button RusShelteredButton => choiceButtons[3];
        public Button LiangStayButton => choiceButtons[0];
        public Button LiangPersuadeButton => choiceButtons[1];
        public Button LiangForceButton => choiceButtons[2];
        public bool IsDisposed
        {
            get
            {
                if (!disposed && CanvasDestroyed())
                    Dispose();
                return disposed;
            }
        }

        public M07ExtractionNightView(
            Transform parent,
            M07ExtractionNightSession session,
            Action<M07LiangChoice, M07YidaChoice> onRollCallConfirmed,
            int defaultBoardedCount = 300,
            int fallbackBoardedCount = 180,
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector,
            Func<bool> taoJiRescuedInScene = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onRollCallConfirmed = onRollCallConfirmed ??
                throw new ArgumentNullException(nameof(onRollCallConfirmed));
            if (defaultBoardedCount <= 0 || defaultBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(defaultBoardedCount));
            if (fallbackBoardedCount <= 0 || fallbackBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(fallbackBoardedCount));

            this.defaultBoardedCount = defaultBoardedCount;
            this.fallbackBoardedCount = fallbackBoardedCount;
            this.defaultYidaChoice = defaultYidaChoice;
            this.taoJiRescuedInScene = taoJiRescuedInScene;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M07 extraction night canvas", 136).gameObject;

            var holder = new GameObject("M07 extraction bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 264f);
            panel.anchoredPosition = new Vector2(0f, 142f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M07 extraction border",
                new Vector2(904f, 264f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M07 extraction backing",
                new Vector2(900f, 260f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-40f, 106f), new Vector2(762f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(-40f, 28f), new Vector2(762f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Keep both sprite slots inside the existing bottom panel in the
            // column reserved beside the heading and body.
            artManifest = RpgPixelArtManifest.LoadDefault();
            var iconSize = new Vector2(64f, 64f);
            primaryIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M07 route art", new Vector2(388f, 90f), iconSize, null);
            secondaryIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M07 route detail art", new Vector2(388f, 24f), iconSize, null);

            var positions = new[]
            {
                new Vector2(-216f, -54f),
                new Vector2(216f, -54f),
                new Vector2(-216f, -100f),
                new Vector2(216f, -100f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M07 extraction choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            advanceButton = RpgUiTheme.CreateButton(
                panel, "M07 extraction advance", new Vector2(302f, -100f),
                new Vector2(222f, 36f), 15, out advanceLabel);
            advanceButton.onClick.AddListener(HandleAdvanceClick);

            // The night is read a page at a time at the body's own size
            // (no best-fit shrinking); choices wait for the last page. While
            // one of the cast speaks, the heading shows their name and the
            // line gets its own page; narration shows the place again.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Shen Li", "沈砾", "Rus", "鲁斯", "Yida", "易达", "Uncle Liang", "梁伯",
                "Tao Ji", "陶霁", "Oulin", "欧林", "Xiaoqi", "小七");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Keep the original reading height; put pagination in a separate footer.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(advanceButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 820f : 264f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height * 0.5f + 10f);

            SetRect(heading.rectTransform, portrait ? -80f : -40f, portrait ? 360f : 106f,
                portrait ? 682f : 762f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, portrait ? 0f : -40f, portrait ? 148f : 28f,
                portrait ? 842f : 762f, portrait ? 336f : 120f);
            SetType(body, portrait ? 29 : 15);

            if (primaryIcon != null)
                primaryIcon.rectTransform.anchoredPosition = portrait
                    ? new Vector2(314f, 360f) : new Vector2(388f, 90f);
            if (secondaryIcon != null)
                secondaryIcon.rectTransform.anchoredPosition = portrait
                    ? new Vector2(388f, 360f) : new Vector2(388f, 24f);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (i % 2 == 0 ? -216f : 216f);
                float y = portrait ? (-82f - 86f * i) : (i < 2 ? -54f : -100f);
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 414f, portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)advanceButton.transform,
                portrait ? 0f : 302f, portrait ? -340f : -100f,
                portrait ? 842f : 222f, portrait ? 72f : 36f);
            SetType(advanceLabel, portrait ? 28 : 15);

            var next = pager.NextButton;
            ((RectTransform)next.transform).sizeDelta = portrait
                ? new Vector2(124f, 38f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 24 : 14);
            pager.Sync();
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
            if (disposed || IsDestroyedExternally()) return;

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

            UpdateStageArt();

            switch (session.Stage)
            {
                case M07ExtractionStage.RouteExecution:
                    heading.text = zh ? "赤盐营救之夜" : "RED SALT EXTRACTION NIGHT";
                    body.text = FormatNightOpening(zh) + "\n" + (zh
                        ? $"沈砾：“首批按 {defaultBoardedCount} 人筹备。路要是走不通，就转伊蕾的分批移交——花掉的不往回算，首批缩为 {fallbackBoardedCount} 人。人照样接。”"
                        : $"Shen Li: \"We prepare for {defaultBoardedCount} in the first group. If the way is shut, we switch to Yi Lei's handover; what's spent stays spent, and we continue with {fallbackBoardedCount} in the first group.\"");
                    ShowChoice(0, zh ? "照计划走，动手。" : "We go as planned. Now.");
                    ShowChoice(1, zh ? "路堵死了，转伊蕾的移交" : "Blocked. Go with Yi Lei's handover");
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M07ExtractionStage.OulinLockAndYidaGate:
                    heading.text = zh ? "泵房与矿道" : "PUMP ROOM AND TUNNEL";
                    string fallbackLine = session.ExecutedRoute == M07ExecutedRoute.FallbackOfficialHandover
                        ? (zh
                            ? "选好的路在现场走不通。你认下已经付出的损耗，伊蕾连夜重新核验，转成分批的监察移交。营救慢下来，但还在继续。\n"
                            : "The way you chose will not open on the night. You accept what it has already cost; Yi Lei re-verifies through the night and turns it into a batch handover. The rescue slows, but it goes on.\n")
                        : string.Empty;
                    string pumpLine = session.OldZhangFarewellSpoken
                        ? (zh
                            ? "下层的铁板一块块掀开，五百人踩着铁梯往上走，没有人跑，也没有人说话。小七在梯子口一个一个地数，数错了，又从头数。\n接手的人把修泵的步骤又背了一遍。手摇备用泵接通了，两人一组摇着，排水口传来哗哗的水声。\n沈砾走到主泵跟前，在机壳上拍了拍，像拍一头老牲口的脖子。\n沈砾：“对不住了，老张。”\n她没有解释。她拉下总闸，轰鸣一点一点低下去，泵房里静得能听见水滴。她盯着排水口，一直等到备用排水转起来，才转过身。\n沈砾：“三个小时。走。”\n接手的人把一本账推到你面前：往后的检修和轮班都要钱。你在那一页上按了手印。\n"
                            : "The plates over the lower level come up one by one, and five hundred people climb the iron ladders. Nobody runs; nobody speaks. Xiaoqi counts them at the ladder head, loses count, and starts again.\nThe man taking over recites the pump steps once more. The hand pumps are coupled; two to a handle, they crank, and water rushes from the outlet.\nShen Li goes up to the main pump and pats its casing like the neck of an old mule.\nShen Li: \"Sorry, Old Zhang.\"\nShe does not explain. She pulls the main breaker. The roar sinks bit by bit until you can hear water dripping. She watches the outlet until the backup drainage is running, and only then turns around.\nShen Li: \"Three hours. Go.\"\nThe man taking over pushes a ledger at you: repairs and extra shifts cost money from now on. You press your thumbprint on the page.\n")
                        : (zh
                            ? "主泵由留守工匠维持运转，轰鸣一刻没停，总闸没有人碰。\n"
                            : "The main pump stays running under the relief crew. Its roar never stops; nobody touches the breaker.\n");
                    body.text = fallbackLine + pumpLine + (zh
                        ? "欧林带人一路开锁。每到一道门前，他先把耳朵贴上去听一会儿，然后才伸手。\n轮到最外层那把暗锁，他站住了。他没有说话，手指在锁眼边上摸了一下，用的是反着的手法。锁开了，声音很轻。\n他在通道边的水桶里把手洗了很久。洗完了，又洗了一遍。\n通道尽头，一道本该上锁的闸被人从里面拨开了。管事易达站在暗处，手里没有提灯。他没有看你。"
                        : "Oulin leads the way, opening lock after lock. At every door he lays his ear to it for a moment before he reaches out.\nAt the outermost hidden lock he stops. He says nothing, runs a finger along the keyhole, and works it backwards. It opens with a very small sound.\nAt the bucket by the passage he washes his hands for a long time. When he is done, he washes them again.\nAt the end of the tunnel a gate that should be locked has been unlatched from the inside. Steward Yida stands in the dark without a lamp. He does not look at you.");
                    ShowAdvance(zh ? "去账房找鲁斯" : "Find Rus in the ledger office");
                    break;

                case M07ExtractionStage.RusLedgerConfrontation:
                    heading.text = zh ? "矿务账房" : "THE LEDGER OFFICE";
                    body.text = zh
                        ? "你把鲁斯逼进了账房。他没有去拔武器，坐在桌子后面，先给你倒了一杯热茶。\n鲁斯：“路上晕不晕船？”\n你没有接那杯茶。他把账本翻开，转过来推到你面前。口粮单价一行一行，后面一栏写着“损耗”，每个死去的矿工占一行。你在里面看见了老张。\n鲁斯：“你们要把人带走，明年谁给留下的人付粮？”\n你答不上来。他也没有等你答，把账本推向炭盆，火苗一下子窜了起来。\n这一本烧了也不算什么。矿工有自己记的账，船上有船单，伊蕾手里有监察副本。可撤离的窗口在一点一点缩短，你只来得及做一件事。"
                        : "You have Rus cornered in the ledger office. He does not reach for a weapon. He sits behind his desk and pours you a cup of hot tea first.\nRus: \"Did the crossing turn your stomach?\"\nYou leave the tea where it is. He opens the ledger, turns it around and slides it across. Ration prices, line after line; then a column headed \"losses\", one line for every miner who died. Old Zhang is in it.\nRus: \"You take these people away. Who pays grain for the ones left behind next year?\"\nYou have no answer. He does not wait for one. He pushes the ledger toward the brazier and the flames leap up.\nOne burned book changes little. The miners kept their own accounts, the boats have manifests, Yi Lei holds the inspection copy. But the window is closing, and you have time for one thing.";
                    ShowChoice(0, zh ? "扣下鲁斯，从火里抢出账本" : "Seize Rus, pull the ledger out");
                    ShowChoice(1, zh ? "放走鲁斯，先护船（账本烧掉一半）" : "Let Rus go; guard the boats (ledger burns)");
                    ShowChoice(2, zh ? "抢出账本，让他丢掉矿务合同" : "Save the ledger; he loses the contract");
                    ShowChoice(3, zh ? "抢出账本，任他躲进庇护所" : "Save the ledger; he runs for shelter");
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M07ExtractionStage.ReturnLettersCheck:
                    heading.text = zh ? "出营的通道" : "THE WAY OUT";
                    body.text = session.HasReturnLetters
                        ? (zh
                            ? "你往外走的时候，送信时那几个矿工找到了你，把回信塞进你手里。\n有一封写了一整页。有一个人什么也没写，只托你带一句话。\n那个说要想想怎么回的人没有来。他的那封信，还在你口袋里。"
                            : "On your way out, the miners you brought letters to find you and press their replies into your hands.\nOne wrote a full page. One wrote nothing and only asks you to carry a few words.\nThe man who wanted to think about his answer does not come. His letter is still in your pocket.")
                        : (zh
                            ? "你往外走。通道里只有脚步声，和远处的水声。这一趟你没有替谁带信进来，也就没有人等着把回信塞给你。"
                            : "You walk out. Only footsteps in the tunnel, and water somewhere far off. You carried no letters in this time, so no one is waiting to press a reply into your hands.");
                    ShowAdvance(zh ? "去码头，天快亮了" : "To the pier before dawn");
                    break;

                case M07ExtractionStage.DockRollCall:
                    bool taoJiPresent = taoJiRescuedInScene != null && taoJiRescuedInScene();
                    if (disposed || IsDestroyedExternally()) return;
                    heading.text = zh ? "黎明前 · 赤盐码头" : "BEFORE DAWN · RED SALT PIER";
                    string taoJiRollCall = taoJiPresent
                        ? (zh
                            ? "\n沈砾：“陶霁。”\n陶霁：“在。”"
                            : "\nShen Li: \"Tao Ji.\"\nTao Ji: \"Here.\"")
                        : (zh
                            ? "\n沈砾：“陶霁。”\n码头上没人应声。沈砾停了一息，在名字旁边画了道横线。"
                            : "\nShen Li: \"Tao Ji.\"\nNo one answers on the pier. Shen Li pauses a beat and draws a line beside the name.");
                    body.text = (zh
                            ? "黎明前，天边刚有一点灰。沈砾站在跳板前，手里拿着"
                            : "Before dawn, the sky barely gray. Shen Li stands at the gangway with ") +
                        session.FormatRollCallRosterSource(zh) +
                        (zh
                            ? "，一个一个念名字。\n沈砾：“七十二。”\n小七愣了一下，然后挺直身子，用比谁都大的声音答了一声“在！”码头上有人笑了，他红着脸跑上了跳板。"
                            : ", reading out the names one by one.\nShen Li: \"Seventy-two.\"\nXiaoqi freezes, then straightens and answers louder than anyone: \"Here!\" Someone on the pier laughs, and he runs up the gangway red to the ears.") +
                        taoJiRollCall +
                        (zh
                            ? "\n易达站在码头边上，没有人念他的名字。他自己走了过来。\n易达：“我也在名册里。刚才那道闸是我开的。”\n沈砾：“梁伯。”\n梁伯：“在。——我不走。我在营里娶了瑟兰寡妇，有两个孙辈，这儿有人给我留饭。”\n他身后站着一个瑟兰女人，手里牵着两个孩子。"
                            : "\nYida stands at the edge of the pier. No one has called his name. He walks over anyway.\nYida: \"I'm on that roster too. That gate back there, I opened it.\"\nShen Li: \"Uncle Liang.\"\nUncle Liang: \"Here. —I'm not going. I married a Seran widow in the camp, I have two grandchildren, and somebody here keeps a meal for me.\"\nBehind him stands a Seran woman holding two children by the hand.");
                    ShowChoice(0, zh ? "好，留在岛上保重。" : "All right. Stay well here.", !submittingRollCall);
                    ShowChoice(1, zh ? "船上还有空位，跟我们走一趟？" : "There's a berth. Come with us a while?", !submittingRollCall);
                    ShowChoice(2, zh ? "强行带他上船（沈砾会拦）" : "Force him aboard (Shen Li objects)", !submittingRollCall);
                    if (!submittingRollCall)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[0]));
                    break;

                case M07ExtractionStage.Completed:
                    heading.text = zh ? "赤盐码头 · 起航" : "RED SALT PIER · CAST OFF";
                    body.text = zh
                        ? $"沈砾最后一个踏上船板，把名册合上。船离了码头。\n这一班载走 {session.BoardedFirstBatchCount} 人。" +
                            (session.LowerLevelEvacuatedCount > 0
                                ? $"还有 {session.LowerLevelEvacuatedCount} 人在上层等着天亮，等泵重新转起来。"
                                : string.Empty)
                        : $"Shen Li is the last up the gangway. She closes the roster, and the boat pulls away from the pier.\nThis run carries {session.BoardedFirstBatchCount} people off the island." +
                            (session.LowerLevelEvacuatedCount > 0
                                ? $" Another {session.LowerLevelEvacuatedCount} wait on the upper level for dawn, and for the pump to turn again."
                                : string.Empty);
                    break;
            }
            if (pager != null)
                pager.Sync();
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

        // How the chosen plan looks as the night begins.
        private string FormatNightOpening(bool zh)
        {
            switch (session.M06Record.Plan)
            {
                case M06RescuePlan.MinerShutdown:
                    return zh
                        ? "夜。接手的人攥着沈砾画的修泵图站在主泵旁边，修理班提着灯，守在每一道梯子口。"
                        : "Night. The man taking over stands by the main pump with Shen Li's drawing; the repair crew wait with lamps at every ladder.";
                case M06RescuePlan.OfficialHandover:
                    return zh
                        ? "夜。伊蕾的核验副本压在通行名单上，第一批人在检查口外排起了队。"
                        : "Night. Yi Lei's copy lies on the pass list; the first group lines up at the checkpoint.";
                case M06RescuePlan.CargoCover:
                    return zh
                        ? "夜。盐箱一只只撬开，承运人的浅艇在礁里等着夜间货单。"
                        : "Night. Salt crates are pried open; the carrier's boats wait inside the reef.";
                case M06RescuePlan.ForceBreakout:
                    return zh
                        ? "夜。自愿的护卫在栈桥下系紧护臂，不打仗的矿工已经躲进了掩体。"
                        : "Night. Volunteers strap on arm guards under the pier; the miners who won't fight take cover.";
                default:
                    return zh ? "夜。" : "Night.";
            }
        }

        private void UpdateStageArt()
        {
            Sprite primary = null;
            Sprite secondary = null;
            if (artManifest != null)
            {
                switch (session.Stage)
                {
                    case M07ExtractionStage.RouteExecution:
                        primary = session.M06Record.Plan switch
                        {
                            M06RescuePlan.MinerShutdown => artManifest.M07BackupHandPumpIdle,
                            M06RescuePlan.OfficialHandover => artManifest.M07InspectionPendingPass,
                            M06RescuePlan.CargoCover => artManifest.M07CargoCoverCrateClosed,
                            M06RescuePlan.ForceBreakout => artManifest.M07InspectionBarrierClosed,
                            _ => null
                        };
                        secondary = artManifest.M07OulinHiddenLockClosed;
                        break;
                    case M07ExtractionStage.OulinLockAndYidaGate:
                        primary = artManifest.M07SluiceReleasedOpen;
                        secondary = session.OldZhangFarewellSpoken
                            ? artManifest.M07BackupHandPumpWorking : artManifest.M07OulinHiddenLockOpen;
                        break;
                    case M07ExtractionStage.DockRollCall:
                        primary = artManifest.M07BoardingGangwayLowered;
                        secondary = artManifest.M07BerthTagAvailable;
                        break;
                    case M07ExtractionStage.Completed:
                        primary = artManifest.M07BoardingGangwayRaised;
                        secondary = artManifest.M07BerthTagBoarded;
                        break;
                }
            }
            if (primaryIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(primaryIcon, primary);
            if (secondaryIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(secondaryIcon, secondary);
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
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advanceButton));
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;

            if (index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            if (session.Stage == M07ExtractionStage.RouteExecution && (index == 0 || index == 1))
            {
                bool blocked = index == 1;
                session.ExecuteRoute(blocked, blocked ? fallbackBoardedCount : defaultBoardedCount);
                Refresh();
                return;
            }

            if (session.Stage == M07ExtractionStage.RusLedgerConfrontation && index >= 0 && index <= 3)
            {
                M07RusFate fate = (M07RusFate)(index + 1);
                M07LedgerState ledger = index == 1
                    ? M07LedgerState.PartiallyBurned
                    : M07LedgerState.Preserved;
                session.ResolveRusConfrontation(fate, ledger);
                Refresh();
                return;
            }

            if (session.Stage == M07ExtractionStage.DockRollCall && !submittingRollCall && index >= 0 && index <= 2)
            {
                M07LiangChoice liang = (M07LiangChoice)(index + 1);
                submittingRollCall = true;
                Refresh();
                try
                {
                    onRollCallConfirmed?.Invoke(liang, defaultYidaChoice);
                    if (session.Stage == M07ExtractionStage.Completed)
                        onRollCallConfirmed = null;
                }
                finally
                {
                    submittingRollCall = false;
                    if (!disposed) Refresh();
                }
            }
        }

        private void HandleAdvanceClick()
        {
            if (disposed || IsDestroyedExternally()) return;

            if (!advanceButton.IsActive() || !advanceButton.IsInteractable())
                return;

            if (session.Stage == M07ExtractionStage.OulinLockAndYidaGate)
            {
                session.AdvanceTunnelOpening();
                Refresh();
            }
            else if (session.Stage == M07ExtractionStage.ReturnLettersCheck)
            {
                session.AdvanceReturnLettersCheck();
                Refresh();
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || pager == null || pager.NextButton == null ||
                nextLabel == null || heading == null || body == null ||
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
            onRollCallConfirmed = null;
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
