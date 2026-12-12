using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-05 ("两扇门的乔迁宴").
    /// Drives staircase bed clearance, flea-market gift testing, courtyard wind
    /// mediation, partner-to-guest talks, mutual living arrangement commit, and
    /// Cheng Wu's own local vs outside-survey decision with ZH/EN localization.
    /// </summary>
    public sealed class ST05TwoDoorsView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly ST05TwoDoorsSession session;
        private readonly Func<bool> returnHaulageFeePaid;
        private readonly Func<bool> marketGiftsTested;
        private readonly Func<bool> courtyardResolved;
        private readonly Func<bool> partnersHeard;
        private readonly Func<bool> mutualTrialConsent;
        private readonly Func<bool> chengJobTermsReady;
        private Action onHomeCommitRequested;
        private Action onAssignmentCommitRequested;
        private ST05HomeArrangement? pendingArrangement;
        private ST05ChengAssignment? pendingAssignment;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // Presentation only: how the bed came off the stairs, shown next.
        private ST05BedResolution? lastBed;

        public ST05TwoDoorsSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button RemoveDoorFrameButton => choiceButtons[0];
        public Button ConvertToBenchesButton => choiceButtons[1];
        public Button ReturnBedButton => choiceButtons[2];
        public Button TestMarketGiftsButton => choiceButtons[0];
        public Button ResolveCourtyardButton => choiceButtons[0];
        public Button HearBothPartnersButton => choiceButtons[0];
        public Button KeepTwoDoorsButton => choiceButtons[0];
        public Button TrialSharedHomeButton => choiceButtons[1];
        public Button ChengStayLocalButton => choiceButtons[0];
        public Button ChengOutsideSurveyButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST05TwoDoorsView(
            Transform parent,
            ST05TwoDoorsSession session,
            Func<bool> returnHaulageFeePaid,
            Func<bool> marketGiftsTested,
            Func<bool> courtyardResolved,
            Func<bool> partnersHeard,
            Func<bool> mutualTrialConsent,
            Func<bool> chengJobTermsReady,
            Action onHomeCommitRequested,
            Action onAssignmentCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.returnHaulageFeePaid = returnHaulageFeePaid ??
                throw new ArgumentNullException(nameof(returnHaulageFeePaid));
            this.marketGiftsTested = marketGiftsTested ??
                throw new ArgumentNullException(nameof(marketGiftsTested));
            this.courtyardResolved = courtyardResolved ??
                throw new ArgumentNullException(nameof(courtyardResolved));
            this.partnersHeard = partnersHeard ??
                throw new ArgumentNullException(nameof(partnersHeard));
            this.mutualTrialConsent = mutualTrialConsent ??
                throw new ArgumentNullException(nameof(mutualTrialConsent));
            this.chengJobTermsReady = chengJobTermsReady ??
                throw new ArgumentNullException(nameof(chengJobTermsReady));
            this.onHomeCommitRequested = onHomeCommitRequested ??
                throw new ArgumentNullException(nameof(onHomeCommitRequested));
            this.onAssignmentCommitRequested = onAssignmentCommitRequested ??
                throw new ArgumentNullException(nameof(onAssignmentCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST05 two doors canvas", 164).gameObject;

            var holder = new GameObject("ST05 two doors bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST05 two doors border",
                new Vector2(904f, 256f), new Color(0.68f, 0.55f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST05 two doors backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 38f), new Vector2(842f, 88f), ink);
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
                    panel, "ST05 two doors choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Yu He", "郁禾", "Cheng Wu", "程午");
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);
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
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 780f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 400f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 342f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 136f : 38f, 842f, portrait ? 320f : 88f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -138f - 86f * i) : legacyPositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, portrait ? 72f : 38f);
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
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
            heading.font = body.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            switch (session.Phase)
            {
                case ST05TwoDoorsPhase.UnblockStaircase:
                    heading.text = zh ? "镜湾 · 卡在楼梯上的双人床" : "JINGWAN — THE BED STUCK ON THE STAIRS";
                    body.text = zh
                        ? "一张比门还宽的大双人床，死死卡在楼梯上。抬床的人上面推，下面顶，谁也动不了。楼梯底下堵着提礼物的客人，请帖上的门牌只差一个数字：一张写十七号，一张写十八号。\n" +
                          "面包师郁禾和绘图员程午相恋多年，刚在同一个院子里租下两间小屋，各住一间。亲友们把乔迁宴当成了合住的庆宴，擅自送来了这张床。\n" +
                          "郁禾站在烤炉边叹气。\n" +
                          "郁禾：“姨妈非说两个人过日子就得合住一间屋，可我的面粉袋和他的海图纸根本搁不到一块儿。”\n" +
                          "程午：“我朋友还笑我是‘有退路才分房’。我得当面跟他们把话说清楚。”\n" +
                          "床在楼梯上又往下滑了一寸，底下的人一阵惊叫。"
                        : "A double bed wider than the door is wedged fast on the stairs. The bearers push from above and heave from below, and nothing moves. Guests with gifts crowd the foot of the stairs; their invitations differ by one number, Door 17 on one, Door 18 on the other.\n" +
                          "Yu He the baker and Cheng Wu the draftsman have loved each other for years. They have just rented two small rooms off the same yard, one each. Their relatives and friends took the housewarming for a moving-in-together party and sent this bed unasked.\n" +
                          "Yu He sighs beside her oven.\n" +
                          "Yu He: \"My aunt insists two people sharing a life must share a room. But my flour sacks and his sea charts will never fit in one.\"\n" +
                          "Cheng Wu: \"My friends joke I only want my own room to keep a way out. I need to tell them to their faces.\"\n" +
                          "The bed slips another inch down the stairs. A shriek goes up from below.";
                    ShowChoice(0, zh ? "拆门框，回头再重装" : "Take the frame off; refit later");
                    ShowChoice(1, zh ? "请木匠改成两张长椅" : "Get a carpenter: two benches");
                    ShowChoice(2, zh ? "退货，搬运费自己出" : "Send it back; pay the haulage");
                    FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.TestMarketGifts:
                    heading.text = zh ? "镜湾 · 旧货市场" : "JINGWAN — THE FLEA MARKET";
                    body.text = BedOutcome(zh) + (zh
                        ? "下午，两个人分别找到你，托你去旧货市场给对方挑一份乔迁礼物。\n" +
                          "郁禾：“给他挑一盏夜里画图用的灯。光要匀，不能晃眼。”\n" +
                          "程午：“帮我找一块石板，让她的面包出炉以后好散热。”\n" +
                          "旧货市场里人挤人，摊子一个挨一个。"
                        : "In the afternoon each of them finds you separately and asks you to pick out a housewarming gift for the other at the flea market.\n" +
                          "Yu He: \"Find him a lamp for drawing at night. Even light, nothing that glares.\"\n" +
                          "Cheng Wu: \"Find me a stone slab, something her bread can cool on when it comes out.\"\n" +
                          "The market is packed, the stalls jammed one against the next.");
                    ShowChoice(0, zh ? "试灯，摸石板的裂纹" : "Try the lamps; feel the slabs");
                    FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.ClearCourtyardConflict:
                    heading.text = zh ? "镜湾 · 小院晚宴" : "JINGWAN — SUPPER IN THE YARD";
                    body.text = zh
                        ? "你一盏一盏地试灯，看光匀不匀，晃不晃眼；又蹲在石料摊前，拿手指一寸一寸摸石板。最贵的那块底下有一道暗裂，摊主自己都没看出来。你跟摊主换了一段街区的消息，他把旁边一块不起眼的石板便宜让给了你。\n" +
                          "挑礼物的时候你发现：郁禾知道程午画图要什么样的光，程午知道面包出炉要晾多久。可程午出差时谁来照看店，来访的客人能不能穿过另一个人的屋子，他们从来没谈过。\n" +
                          "傍晚，小院里摆开了乔迁晚宴。一阵海风刮过来，把程午晒着的地图吹散了，几张图页打着旋，落到了烤炉边上。\n" +
                          "程午：“晒图架不能离烤炉这么近！火星子一飘，半个月的测绘图就废了！”\n" +
                          "郁禾：“那你的访客每次从我烤炉前面穿过去，我的发酵箱就不用看火候了吗？”\n" +
                          "客人们端着碗，面面相觑。"
                        : "You try the lamps one by one for even light and glare, then crouch at the stone stall and run your fingers over each slab inch by inch. The priciest has a hidden crack underneath that even the stallholder missed. You trade him a bit of neighborhood news, and he lets you have a plain slab beside it for less.\n" +
                          "Choosing the gifts, you notice something: Yu He knows exactly what light Cheng Wu draws by, and he knows how long her loaves must cool. But they have never once discussed who minds the shop when he travels, or whether visitors may walk through the other's room.\n" +
                          "At dusk the housewarming supper is laid out in the yard. A gust off the sea scatters the maps Cheng Wu has pegged out to dry; sheets spin through the air and land by the oven.\n" +
                          "Cheng Wu: \"The drying rack can't sit this close to the oven! One spark and half a month of survey work is ash!\"\n" +
                          "Yu He: \"And every time your visitors cut past my oven, am I supposed to stop minding my proofing box?\"\n" +
                          "The guests hold their bowls and stare at one another.";
                    ShowChoice(0, zh ? "追回图页，挪开晒图架" : "Chase the maps; move the rack");
                    FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.HearBothPartners:
                    heading.text = zh ? "镜湾 · 小院晚宴" : "JINGWAN — SUPPER IN THE YARD";
                    body.text = zh
                        ? "你从炉边捡回一张图页，边角已经烤焦了一点。晾图架搬到了院子另一头，挡在中间的客人也让开了路。\n" +
                          "有人要你评理。你没有接这个话：这是他们俩的家，话得他们自己去说。"
                        : "You rescue a sheet from beside the oven, its corner already singed. The drying rack goes to the far end of the yard, and the guests in the way step aside.\n" +
                          "Someone asks you to judge between them. You don't take it up: it's their home, and the talking is theirs to do.";
                    ShowChoice(0, zh ? "请两人各写一条底线" : "Ask each for one hard line");
                    FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.AgreeHomeAndKeys:
                    heading.text = zh ? "镜湾 · 院中长桌" : "JINGWAN — THE LONG TABLE";
                    body.text = zh
                        ? "郁禾把热心的姨妈拉到一边，自己跟她解释：两间屋，两扇门，不是不好，是各有各的活计。姨妈嘴上还在念叨，脸色却松了。\n" +
                          "程午把那几个朋友叫到院子里，也当面把话说清楚了。朋友们笑了一阵，没再提“退路”两个字。\n" +
                          "你只问了他们俩一句：钥匙怎么分？炉子谁看？\n" +
                          "你把两个人请到长桌边，请他们各写一件自己不能迁就的事。\n" +
                          "郁禾写的是：烤炉前面不过人。程午写的是：晒图架边上不生火。\n" +
                          "两张纸并排放在桌上。两个人看着，谁也没先说话，后来不知道谁先笑了一声。\n" +
                          "钱、钥匙、时间怎么分，他们一样一样定了下来。剩下的，是这两扇门往后怎么开。"
                        : "Yu He draws her well-meaning aunt aside and explains it herself: two rooms, two doors, nothing wrong with that; each of them has their own work. Her aunt keeps grumbling, but her face softens.\n" +
                          "Cheng Wu calls his friends into the yard and says his piece to their faces. They laugh a while, and nobody mentions a way out again.\n" +
                          "You ask the two of them only this: how will the keys be shared? Who watches the oven?\n" +
                          "You bring the two of them to the long table and ask each to write down one thing they cannot give way on.\n" +
                          "Yu He writes: nobody walks past the front of the oven. Cheng Wu writes: no fire near the drying rack.\n" +
                          "The two slips lie side by side on the table. Neither speaks first; then one of them, nobody can say who, laughs.\n" +
                          "Money, keys, time: they settle each in turn. What remains is how these two doors will open from now on.";
                    ShowChoice(0, zh ? "保留两扇门，院里放长桌" : "Two doors and a yard table",
                        !submitting && (!pendingArrangement.HasValue ||
                            pendingArrangement.Value == ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable));
                    ShowChoice(1, zh ? "试住合用，另间做工作室" : "Share one; make one a studio",
                        !submitting && mutualTrialConsent() && (!pendingArrangement.HasValue ||
                            pendingArrangement.Value == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio));
                    if (!submitting) FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.AwaitChengOwnJobDecision:
                    heading.text = zh ? "镜湾 · 程午的信" : "JINGWAN — CHENG WU'S LETTER";
                    ST05HomeArrangement? home = session.CompletedHome.HasValue
                        ? session.CompletedHome.Value.Arrangement : pendingArrangement;
                    body.text = (home == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio
                        ? (zh
                            ? "他们说好先试住一间，另一间改成工作室。\n"
                            : "They agree to try sharing one room and turn the other into a studio.\n")
                        : (zh
                            ? "他们决定保留两扇门，院子里放一张长桌。\n"
                            : "They decide to keep both doors and put a long table in the yard.\n")) + (zh
                        ? "宴席快散的时候，程午拿出一封信。下一季，外地有一份测绘活来请他。\n" +
                          "他和郁禾把店铺谁照看、钥匙放哪、什么时候回来，一条一条对过。你在旁边帮他们把每一样的代价说清楚。\n" +
                          "最后，得程午自己拿主意。"
                        : "As the supper winds down, Cheng Wu takes out a letter. Next season, a survey job out of town is asking for him.\n" +
                          "He and Yu He go through it point by point: who minds the shop, where the keys live, when he comes back. You help them spell out what each one costs.\n" +
                          "In the end it is Cheng Wu's to decide.");
                    ShowChoice(0, zh ? "他留在镜湾" : "He stays in Jingwan",
                        !submitting && (!pendingAssignment.HasValue ||
                            pendingAssignment.Value == ST05ChengAssignment.StayLocal));
                    ShowChoice(1, zh ? "他接下外地的活" : "He takes the survey job",
                        !submitting && (!pendingAssignment.HasValue ||
                            pendingAssignment.Value == ST05ChengAssignment.AcceptOutsideSurvey));
                    if (!submitting) FocusFirstInteractable();
                    break;

                case ST05TwoDoorsPhase.Completed:
                    heading.text = zh ? "镜湾 · 两扇门" : "JINGWAN — TWO DOORS";
                    ST05ChengAssignment? job = session.CompletedAssignment ?? pendingAssignment;
                    body.text = job == ST05ChengAssignment.AcceptOutsideSurvey
                        ? (zh
                            ? "程午把信又看了一遍，抬起头。\n" +
                              "程午：“我去。”\n" +
                              "郁禾把一把钥匙放进他手心里，没说话。"
                            : "Cheng Wu reads the letter once more and looks up.\n" +
                              "Cheng Wu: \"I'll go.\"\n" +
                              "Yu He presses a key into his palm and says nothing.")
                        : (zh
                            ? "程午把信折好，收了起来。他留在镜湾，日子照晚宴上定下的钥匙、访客和工作室的规矩过。"
                            : "Cheng Wu folds the letter and puts it away. He stays in Jingwan, and they live by the rules they set at supper: keys, visitors, the studio.");
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // How the bed came off the stairs, if the player settled it here.
        private string BedOutcome(bool zh)
        {
            if (!lastBed.HasValue)
                return string.Empty;
            switch (lastBed.Value)
            {
                case ST05BedResolution.ConvertBedToCourtyardBenches:
                    return zh
                        ? "你去街口请来了木匠。他绕着床走了两圈，敲了敲床板，点点头。锯子一响，看热闹的人都围了过来。到傍晚，一张床变成了两张长椅，一张放在郁禾门口，一张放在程午窗下。\n"
                        : "You fetch a carpenter from the corner. He walks around the bed twice, raps the boards and nods. The saw starts and the onlookers crowd in. By evening the bed is two benches, one at Yu He's door, one under Cheng Wu's window.\n";
                case ST05BedResolution.RemoveDoorFrame:
                    return zh
                        ? "门框拆了下来，床总算挪出了楼梯。门框还得找人重新装上。\n"
                        : "The doorframe comes off and the bed finally clears the stairs. Someone will have to fit the frame back.\n";
                default:
                    return zh
                        ? "你联系了店家。床被原样抬走，搬运费是你们自己出的。\n"
                        : "You send word to the shop. The bed is carried off as it came, and the haulage is on you.\n";
            }
        }

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void FocusFirstInteractable()
        {
            // Read on before choosing: the next page comes first.
            if (pager != null)
            {
                pager.Sync();
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                    return;
                }
            }
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i].gameObject.activeSelf && choiceButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choiceButtons[i]);
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case ST05TwoDoorsPhase.UnblockStaircase:
                    var bed = (ST05BedResolution)(index + 1);
                    if (session.TryClearStaircase(bed, returnHaulageFeePaid()))
                    {
                        lastBed = bed;
                        Refresh();
                    }
                    break;

                case ST05TwoDoorsPhase.TestMarketGifts:
                    bool giftsOk = marketGiftsTested();
                    if (index == 0 && session.TryChoosePracticalGifts(giftsOk, giftsOk, giftsOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.ClearCourtyardConflict:
                    bool yardOk = courtyardResolved();
                    if (index == 0 && session.TryResolveSharedCourtyard(yardOk, yardOk, yardOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.HearBothPartners:
                    bool heardOk = partnersHeard();
                    if (index == 0 && session.TryHearOwnWords(heardOk, heardOk, heardOk, heardOk, heardOk))
                        Refresh();
                    break;

                case ST05TwoDoorsPhase.AgreeHomeAndKeys:
                    if (submitting) return;
                    var arr = index == 0
                        ? ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable
                        : ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio;
                    if (pendingArrangement.HasValue && pendingArrangement.Value != arr)
                        return;
                    if (!pendingArrangement.HasValue)
                    {
                        bool consent = arr == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio &&
                            mutualTrialConsent();
                        if (!session.TryAgreeLivingArrangement(arr, consent)) return;
                        pendingArrangement = arr;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onHomeCommitRequested?.Invoke();
                    }
                    finally
                    {
                        submitting = false;
                        if (!disposed) Refresh();
                    }
                    break;

                case ST05TwoDoorsPhase.AwaitChengOwnJobDecision:
                    if (submitting) return;
                    var job = index == 0
                        ? ST05ChengAssignment.StayLocal
                        : ST05ChengAssignment.AcceptOutsideSurvey;
                    if (pendingAssignment.HasValue && pendingAssignment.Value != job)
                        return;
                    if (!pendingAssignment.HasValue)
                    {
                        bool termsOk = chengJobTermsReady();
                        if (!session.TryHearChengAssignment(job, termsOk, termsOk, termsOk, termsOk))
                            return;
                        pendingAssignment = job;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onAssignmentCommitRequested?.Invoke();
                        if (session.Phase == ST05TwoDoorsPhase.Completed)
                        {
                            onHomeCommitRequested = null;
                            onAssignmentCommitRequested = null;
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
            onHomeCommitRequested = null;
            onAssignmentCommitRequested = null;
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
