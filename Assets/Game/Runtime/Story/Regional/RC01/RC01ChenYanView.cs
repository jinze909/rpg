using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-01 ("砚叔的两个家").
    /// Steps through the 3 ferry clues, Chen Yan's identity confrontation,
    /// order-sensitive interviews with Lin Su and Qiuniang, and the three-way
    /// roster decision with retry-safe Makinom persistence and ZH/EN support.
    /// </summary>
    public sealed class RC01ChenYanView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC01ChenYanSession session;
        private Action<RC01ChenYanOutcome> onOutcomeSubmitted;
        private Action onDeferred;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        // The ferry detail the player last came across (presentation only:
        // the session owns which clues are found).
        private RC01FerryClues lastClue = RC01FerryClues.None;

        internal Action LeaveAfterReading { get; set; }
        public Button ReturnToFerryButton => choiceButtons[0];
        public RC01ChenYanSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button WristScarButton => choiceButtons[0];
        public Button DoughTuneButton => choiceButtons[1];
        public Button ShrineTabletButton => choiceButtons[2];
        public Button ConfrontButton => choiceButtons[0];
        public Button TalkLinSuButton => choiceButtons[0];
        public Button TalkQiuniangButton => choiceButtons[1];
        public Button RestoreLivingButton => choiceButtons[0];
        public Button KeepDeadButton => choiceButtons[1];
        public Button NewReturneeNameButton => choiceButtons[2];
        public Button ConfirmChenYanButton => choiceButtons[0];
        public Button RecheckRegistrationButton => choiceButtons[0];
        public Button DeferButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC01ChenYanView(
            Transform parent,
            RC01ChenYanSession session,
            Action<RC01ChenYanOutcome> onOutcomeSubmitted,
            Action onDeferred = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onOutcomeSubmitted = onOutcomeSubmitted ??
                throw new ArgumentNullException(nameof(onOutcomeSubmitted));
            this.onDeferred = onDeferred;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC01 chen yan canvas", 145).gameObject;

            var holder = new GameObject("RC01 chen yan bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC01 chen yan border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC01 chen yan backing",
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
                    panel, "RC01 chen yan choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Uncle Yan", "砚叔", "Chen Yan", "陈砚", "Qiuniang", "秋娘", "Lin Su", "林素");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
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

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (-282f + 282f * i);
                float y = portrait ? (-138f - 86f * i) : -72f;
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 272f, portrait ? 72f : 38f);
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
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

            switch (session.Stage)
            {
                case RC01InvestigationStage.FerryClues:
                    heading.text = zh ? "白苇渡口" : "WHITE REED FERRY";
                    body.text = lastClue != RC01FerryClues.None
                        ? ClueScene(lastClue, zh)
                        : (zh
                            ? "白苇平原，渡口。河水很缓，芦苇贴着水面伏下去，又慢慢直起来。岸边支着一口平底锅，油在锅底滋滋地响。\n摆渡人砚叔正在锅前烙葱油饼。面里掺着炒过的盐，香气和当年第三旅炊事班的一模一样。他把一张饼装进纸袋递给你。\n砚叔：“刚出锅的，趁热。要过河还是歇脚？”\n盐粒在牙间碎开。你问他，是不是在第三旅炊事班待过。\n砚叔：“客官认错人了。我从没当过兵，一辈子就会撑船、烙饼。”\n他把下一团面拍进锅里。秋娘坐在跳板头上数铜钱，抬头看了你一眼，又低下头去。\n你在渡口住了下来，帮他撑船、跑腿。他不赶你，也不问你为什么还不走。"
                            : "White Reed Plain, at the ferry. The river runs slow; the reeds lie flat on the water, then slowly rise again. A flat pan sits on the bank, oil hissing in it.\nThe ferryman everyone calls Uncle Yan is frying scallion flatbread. The salt in the dough was roasted first, and the smell is the Third Brigade cookhouse all over again. He slips one into a paper bag for you.\nUncle Yan: \"Fresh off the pan. Eat it hot. Crossing, or resting?\"\nThe salt crunches between your teeth. You ask whether he ever cooked for the Third Brigade.\nUncle Yan: \"You've got the wrong man, friend. Never been a soldier. All I know is poling a boat and frying bread.\"\nHe slaps the next round of dough into the pan. Qiuniang, counting coins on the end of the gangplank, glances up at you, then back down.\nYou stay on at the ferry, poling and running errands for him. He doesn't send you off, and he doesn't ask why you haven't left.");
                    ShowChoice(0, zh ? "晌午帮他劈柴" : "Split firewood with him at noon",
                        (session.CluesFound & RC01FerryClues.WristScar) == 0);
                    ShowChoice(1, zh ? "傍晚陪他收摊" : "Help him close up at dusk",
                        (session.CluesFound & RC01FerryClues.DoughHumTune) == 0);
                    ShowChoice(2, zh ? "去渡口边的小祠看看" : "Look in at the little shrine",
                        (session.CluesFound & RC01FerryClues.BlankShrineTablet) == 0);
                    FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.IdentityConfrontation:
                    heading.text = zh ? "渡口岸边" : "THE FERRY BANK";
                    body.text = (lastClue != RC01FerryClues.None ? ClueScene(lastClue, zh) + "\n" : string.Empty) + (zh
                        ? "晚上，渡口岸边。河风吹着芦苇，沙沙地响。秋娘带阿河睡下了，屋里的灯灭了一盏。\n砚叔坐在凉了的锅边。你手里有三样东西：一道烫疤，半句小调，一块没有字的牌位。\n还有临潮旧档里的那一行：陈砚，第三旅炊事兵，下落待查。"
                        : "Night on the ferry bank. The river wind hisses through the reeds. Qiuniang has put A-He to bed; one of the lamps in the house goes out.\nUncle Yan sits by the cold pan. You have three things: a burn scar, half a tune, a tablet with no name.\nAnd one line from the Linchao archive: Chen Yan, Third Brigade cook, whereabouts unknown.");
                    ShowChoice(0, zh ? "把三处细节和旧档摆在他面前" : "Lay the clues and the archive out");
                    FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.TwoHomesTalk:
                    heading.text = zh ? "两个家" : "TWO HOMES";
                    if (!session.LinSuTalked && !session.QiuniangTalked)
                    {
                        body.text = zh
                            ? "你把烫疤、小调、牌位和旧档上的那一行，一样一样摆在他面前。\n他看着那页纸，沉默了很久。锅早就凉了，他还是伸手摸了一下锅沿，像是要确认它还在。终于，他点了点头。\n陈砚：“是我。我叫陈砚。”\n你问他，八年前就逃出来了，为什么不回临潮家里。\n陈砚：“停战那年我从营区逃出来，走了几个月走回临潮。刚到城门外，就看见我妻子林素挽着另一个男人，牵着我们的女儿陈婉从集上回来。”\n陈砚：“那个男人手里提着菜，正低头给婉儿擦嘴角。我被官府登记了战死，林素是合法改嫁的。”\n陈砚：“我没有敲门，顺着河走了三个月，到这渡口落了脚。小祠里那块无字牌位，是我给自己立的。陈砚那个人，十二年前就已经死在白水渡了。”\n他把那页纸推回给你，像推回一笔不该收的饼钱。\n名册上这一行，牵着两个家。"
                            : "You lay them out in front of him one by one: the scar, the tune, the tablet, and the line from the archive.\nHe looks at the page a long while. The pan went cold hours ago, but he reaches out and touches its rim, as if to make sure it is still there. At last, he nods.\nChen Yan: \"It's me. My name is Chen Yan.\"\nYou ask why, having escaped eight years ago, he never went home to Linchao.\nChen Yan: \"I got out of the camp the year of the ceasefire and walked for months to reach Linchao. Right outside the city gate, I saw my wife, Lin Su, on another man's arm, leading our daughter Chen Wan home from market.\"\nChen Yan: \"He was carrying the groceries, bending down to wipe Wan's mouth. The office had me down as killed in action. Lin Su remarried lawfully.\"\nChen Yan: \"I didn't knock. I followed the river for three months and stopped at this ferry. That blank tablet in the shrine, I put it up for myself. Chen Yan died at Whitewater twelve years ago.\"\nHe pushes the page back to you, like money for bread he shouldn't have taken.\nThis one line on the roster holds two homes.";
                    }
                    else if (session.Atmosphere == RC01TalkAtmosphere.GuardedWithQiuniang)
                    {
                        body.text = LinSuScene(zh, false);
                    }
                    else
                    {
                        body.text = QiuniangScene(zh, false);
                    }
                    ShowChoice(0, zh ? "去临潮城里找林素谈" : "Talk to Lin Su in Linchao", !session.LinSuTalked);
                    ShowChoice(1, zh ? "在白苇渡口找秋娘谈" : "Talk to Qiuniang at the ferry", !session.QiuniangTalked);
                    FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.RosterDecision:
                    heading.text = zh ? "名册上的一行" : "ONE LINE ON THE ROSTER";
                    string secondTalk = session.Atmosphere == RC01TalkAtmosphere.GuardedWithQiuniang
                        ? QiuniangScene(zh, true) + "\n"
                        : session.Atmosphere == RC01TalkAtmosphere.CalmWithLinSu
                            ? LinSuScene(zh, true) + "\n"
                            : string.Empty;
                    body.text = secondTalk + (zh
                        ? "你回到渡口。陈砚坐在船头，等你把两家的话都带回来。\n秋娘的话他听着，点头。林素那句“他走得很稳”，他听完，把脸转向了河。\n她们愿不愿见他、孩子愿不愿来往，是她们自己的事。你能定的，只有名册上这一笔怎么写。\n陈砚：“你把哪条路要还谁的账告诉我。写我的名字，等我自己点头。”\n你把三条路一条一条讲给他听。\n恢复在世：林素的再婚作废，抚恤追缴，婉儿的婚事受牵连；他和秋娘的婚事也不作数，阿河成了没户籍的孩子。\n保持战死：两个家各自完整，他再也用不回本名，点名那天不能答。\n办一个归还者的新名字：两边都不推翻，可“陈砚”在法律上永远死了，婉儿没法在官册上认他做父亲。"
                        : "You go back to the ferry. Chen Yan sits in the bow, waiting for what both homes said.\nHe listens to Qiuniang's words and nods. When you get to Lin Su's \"he walked so steadily,\" he turns his face to the river.\nWhether they want to see him, whether the children keep in touch, is theirs to decide. All you decide is how this line is written.\nChen Yan: \"Tell me what each road costs, and who pays. Write my name, then wait for me to nod.\"\nYou lay out the three roads for him, one by one.\nRestore him as living: Lin Su's remarriage is void, the pension is clawed back, Wan's betrothal suffers; his marriage to Qiuniang is void too, and A-He is left with no household registration.\nKeep him dead: both homes stay whole. He never uses his own name again, and at the roll call he cannot answer.\nA new returnee name: nothing is overturned, but Chen Yan is dead in law for good, and Wan can never list him as her father.");
                    ShowChoice(0, zh
                        ? RpgChoiceConsequences.Label("恢复在世", "林素再婚作废", true)
                        : RpgChoiceConsequences.Label("Restore him", "void her remarriage", false), !submitting);
                    ShowChoice(1, zh
                        ? RpgChoiceConsequences.Label("保持战死", "两家各自完整", true)
                        : RpgChoiceConsequences.Label("Keep him dead", "both homes whole", false), !submitting);
                    ShowChoice(2, zh ? "办归还者新名字" : "Give him a new returnee name", !submitting);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.ChenYanConsent:
                    heading.text = zh ? "等陈砚点头" : "WAIT FOR CHEN YAN";
                    string selectedPath = session.SelectedOutcome == RC01ChenYanOutcome.RestoreLivingName
                        ? (zh ? "恢复在世" : "restore him as living")
                        : session.SelectedOutcome == RC01ChenYanOutcome.KeepMarkedDead
                            ? (zh ? "保持战死" : "keep him recorded as dead")
                            : (zh ? "新名字" : "a new returnee name");
                    body.text = zh
                        ? $"你已经把“{selectedPath}”的后果讲清。陈砚要自己点头；你不能替他决定。"
                        : $"You have explained what {selectedPath} would cost. Chen Yan must agree for himself; you cannot decide in his place.";
                    ShowChoice(0, zh ? "陈砚点头" : "Chen Yan agrees", !submitting);
                    ShowChoice(1, zh ? "他还没点头，改日再谈" : "Not yet. Come back later", !submitting);
                    FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.AwaitingRegistration:
                    heading.text = zh ? "名册暂留空白" : "REGISTRATION ON HOLD";
                    body.text = zh
                        ? "陈砚已经点头。这项身份变更还要等林素、秋娘各自谈妥，并由伊蕾或韩峤正式核定。批文和两家的答复没有齐全前，名册这一页先空着，改日再谈。"
                        : "Chen Yan has agreed. This identity change still needs Lin Su's and Qiuniang's separate agreement, then formal approval from Yi Lei or Han Qiao. Until both answers and the official seal are in place, this roster page stays blank.";
                    ShowChoice(0, zh ? "重新核验" : "Check again", !submitting);
                    ShowChoice(1, zh ? "改日再谈" : "Come back later", !submitting);
                    FocusFirstInteractable();
                    break;

                case RC01InvestigationStage.Completed:
                    heading.text = zh ? "名册上的一行" : "ONE LINE ON THE ROSTER";
                    RC01ChenYanOutcome? chosen = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Outcome
                        : (RC01ChenYanOutcome?)null;
                    string entry = chosen == RC01ChenYanOutcome.RestoreLivingName
                        ? (zh
                            ? "你在陈砚那一页写下“在世”。那一页底下多了一行字，是林素亲手写的。"
                            : "On Chen Yan's page you write: living. Beneath it is one more line, in Lin Su's own hand.")
                        : chosen == RC01ChenYanOutcome.IssueNewReturneeName
                            ? (zh
                                ? "陈砚那一页没有改。批文到了，你另起一页，写下他的新名字。旧的那一页底下多了一行字，是林素亲手写的。"
                                : "Chen Yan's page stays as it was. With the approval in hand, you write his new name on a fresh page. Beneath the old page is one more line, in Lin Su's own hand.")
                            : (zh
                                ? "名册上陈砚那一页没有改。可是你翻开它的时候，那一页底下多了一行字，是林素亲手写的。"
                                : "Chen Yan's page on the roster is unchanged. But when you open it, there is one more line at the bottom, in Lin Su's own hand.");
                    body.text = (zh
                        ? "他听完，很久没出声。然后他把船篙从水里提起来，横放在船头，点了头。\n"
                        : "He hears you out and says nothing for a long time. Then he lifts the pole from the water, lays it across the bow, and nods.\n") + entry;
                    if (LeaveAfterReading != null)
                    {
                        ShowChoice(0, zh ? "回到渡口" : "Back to the ferry");
                        FocusFirstInteractable();
                    }
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        private static string ClueScene(RC01FerryClues clue, bool zh)
        {
            switch (clue)
            {
                case RC01FerryClues.WristScar:
                    return zh
                        ? "晌午劈柴。砚叔挽起袖子，斧头落下去，木柴应声裂成两半。\n他左手腕内侧有一道弯月形的旧烫疤，边缘发白。\n那形状你认得：军中行军大铜锅的耳扣烫出来的。"
                        : "Noon, splitting firewood. Uncle Yan rolls up his sleeves; the axe comes down and the log splits clean in two.\nOn the inside of his left wrist is an old crescent-shaped burn, white at the edges.\nYou know that shape. It's what the handle clasp of an army field cauldron leaves.";
                case RC01FerryClues.DoughHumTune:
                    return zh
                        ? "傍晚收摊。他低着头擦案板，抹布一圈一圈地转，嘴里无意识地哼了半句小调。\n那是第三旅炊事班天没亮揉面时才会唱的调子。\n你等他哼下半句。他没有再哼，把抹布搭在了锅沿上。"
                        : "Dusk, closing the stall. He wipes down the board with his head bowed, the rag going round and round, and half a tune slips out of him.\nIt's the song the Third Brigade cooks sang kneading dough before dawn.\nYou wait for the second half. It doesn't come. He hangs the rag on the rim of the pan.";
                default:
                    return zh
                        ? "渡口边有一座极小的小祠，矮得要弯腰才进得去。角落里立着一块没有字的木牌位，被香火熏得发黑。\n镇上的人说，砚叔是八年前一个人从下游走来的，后来娶了秋娘，生了阿河。每月初一，他都独自来这儿上一炷香，从没说过是给谁上的。\n香炉里的灰是新的。"
                        : "By the ferry stands a tiny shrine; you have to stoop to get in. In the corner is a wooden tablet with no name on it, blackened by incense smoke.\nThe townsfolk say Uncle Yan walked up from downstream alone eight years ago, married Qiuniang and had A-He. On the first of every month he comes here alone to burn incense, and he has never said for whom.\nThe ash in the burner is fresh.";
            }
        }

        // Lin Su's side. Heard first, she sends the half-stitched sole back
        // with you; heard second, the flatbread has already told her he is safe.
        private static string LinSuScene(bool zh, bool afterQiuniang)
        {
            string arrival = afterQiuniang
                ? (zh
                    ? "你带着那包饼去了临潮。林素坐在屋里缝陈婉的嫁衣，红布摊在膝上，针脚很密。\n你把油纸包放在桌角，还没开口，她一闻到面里炒盐的香气，手里的针就停住了。不用你多说，她便知道他在渡口过得安稳。\n"
                    : "You take the flatbread to Linchao. Lin Su sits sewing Chen Wan's wedding dress, red cloth spread across her knees, the stitches tight.\nYou set the oilpaper parcel on the corner of the table. Before you can speak, she catches the smell of roasted salt and her needle stops. You don't need to explain; she knows he is safe at the ferry.\n")
                : (zh
                    ? "临潮城里。林素坐在屋里缝一件陈婉的嫁衣，红布摊在膝上，针脚很密。\n你把渡口的事说了。她没有惊讶。\n"
                    : "Linchao. Lin Su sits sewing a wedding dress for Chen Wan, red cloth spread across her knees, the stitches tight.\nYou tell her about the ferry. She isn't surprised.\n");
            string talk = zh
                ? "林素：“八年前在城门外，我其实在人群里认出他了。”\n你问她，认出了为什么没喊住他。\n林素：“他走得很稳。我那时候想，他是想好了的。我就没喊。”\n她低头看着手里的布。这件事她一个人藏了八年。窗外有人挑着担子走过去，扁担吱呀了几声。\n林素：“我现在的丈夫是个老实木匠，待我和婉儿极好；婉儿下个月就要定亲了。”\n林素：“如果你让‘陈砚’活过来，我的再婚在法理上就作废了，十二年的抚恤要追缴，婉儿的婚事也会受牵连。”\n"
                : "Lin Su: \"Eight years ago, outside the city gate, I did see him in the crowd.\"\nYou ask why she didn't call out to him.\nLin Su: \"He walked so steadily. I thought, he's made up his mind. So I didn't call.\"\nShe looks down at the cloth. She has kept this to herself for eight years. Outside the window someone passes with a carrying pole that creaks a few times.\nLin Su: \"My husband now is an honest carpenter, and he's very good to Wan and me. Wan is to be betrothed next month.\"\nLin Su: \"If you bring 'Chen Yan' back to life, my marriage is void in law, twelve years of pension get clawed back, and Wan's betrothal goes down with it.\"\n";
            string close = afterQiuniang
                ? (zh
                    ? "她把针重新穿过红布，这一针走得很直。整场谈话都很平静，像是她早就在等一个人来问这些话。"
                    : "She draws the needle back through the red cloth, and the stitch runs straight. The whole talk is calm, as if she has long been waiting for someone to ask.")
                : (zh
                    ? "她没有哭。她从针线笸箩最底层取出一只纳了一半的旧布鞋底，托你带去渡口。那只鞋底，她藏了八年。"
                    : "She doesn't cry. From the bottom of her sewing basket she takes an old, half-stitched shoe sole and asks you to carry it to the ferry. She has kept it hidden for eight years.");
            return arrival + talk + close;
        }

        // Qiuniang's side. Heard first, she still sends you off with
        // flatbread; heard after Lin Su, the shoe sole puts her on guard.
        private static string QiuniangScene(bool zh, bool afterLinSu)
        {
            string arrival = afterLinSu
                ? (zh
                    ? "你带着那只鞋底回到渡口。\n秋娘一眼看见它，脸色就变了，把阿河紧紧护在身后。\n"
                    : "You carry the shoe sole back to the ferry.\nThe moment Qiuniang sees it her face changes, and she pulls A-He tight behind her.\n")
                : (zh
                    ? "秋娘把阿河拉到身后，看着渡口的船。船绳在木桩上勒出一道很深的印子。\n"
                    : "Qiuniang draws A-He behind her and watches the ferry boat. The mooring rope has worn a deep groove into the post.\n");
            string talk = zh
                ? "秋娘：“我不管他以前在石碑上叫什么。这八年渡口发大水、阿河生病，是他一篙一篙撑过来的。”\n秋娘：“如果官府恢复他的旧名、恢复他前头的婚事，那我和阿河算什么？阿河一辈子都要当个没户籍的孩子吗？”\n"
                : "Qiuniang: \"I don't care what he was called on some stone. These eight years, the floods, A-He's fever, he poled us through every one of them.\"\nQiuniang: \"If the office gives him back his old name and his old marriage, what are A-He and I? Is A-He to be a child with no household registration his whole life?\"\n";
            string close = afterLinSu
                ? (zh
                    ? "阿河从她身后探出脑袋看你，又被她按了回去。这一场谈话，从头到尾都绷着。"
                    : "A-He peeks out at you from behind her, and she pushes his head back down. The whole talk stays taut from start to finish.")
                : (zh
                    ? "阿河从她身后探出脑袋看你，又被她按了回去。\n你要走的时候，她追到门口，把一个还热着的油纸包塞进你手里：两张刚出锅的葱油饼。\n秋娘：“路上吃。”"
                    : "A-He peeks out at you from behind her, and she pushes his head back down.\nAs you leave she follows you to the door and presses a warm oilpaper parcel into your hands: two flatbreads, fresh off the pan.\nQiuniang: \"For the road.\"");
            return arrival + talk + close;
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
            if (submitting || !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Stage)
            {
                case RC01InvestigationStage.FerryClues:
                    RC01FerryClues clue = index == 0
                        ? RC01FerryClues.WristScar
                        : index == 1
                            ? RC01FerryClues.DoughHumTune
                            : RC01FerryClues.BlankShrineTablet;
                    if (session.TryObserveClue(clue))
                    {
                        lastClue = clue;
                        Refresh();
                    }
                    break;

                case RC01InvestigationStage.IdentityConfrontation:
                    if (index == 0 && session.TryConfrontAtFerry()) Refresh();
                    break;

                case RC01InvestigationStage.TwoHomesTalk:
                    if (index == 0 && session.TryTalkToLinSu()) Refresh();
                    else if (index == 1 && session.TryTalkToQiuniang()) Refresh();
                    break;

                case RC01InvestigationStage.Completed:
                    if (index == 0 && !pager.IsReading) LeaveAfterReading?.Invoke();
                    break;

                case RC01InvestigationStage.RosterDecision:
                    var outcome = (RC01ChenYanOutcome)(index + 1);
                    if (session.TrySelectOutcome(outcome))
                        Refresh();
                    break;

                case RC01InvestigationStage.ChenYanConsent:
                    if (index == 0 && session.SelectedOutcome.HasValue)
                        SubmitSelectedOutcome();
                    else if (index == 1)
                        onDeferred?.Invoke();
                    break;

                case RC01InvestigationStage.AwaitingRegistration:
                    if (index == 0)
                        SubmitSelectedOutcome();
                    else if (index == 1)
                        onDeferred?.Invoke();
                    break;
            }
        }

        private void SubmitSelectedOutcome()
        {
            if (submitting || !session.SelectedOutcome.HasValue)
                return;

            submitting = true;
            Refresh();
            try
            {
                onOutcomeSubmitted?.Invoke(session.SelectedOutcome.Value);
                if (session.IsResolved)
                    onOutcomeSubmitted = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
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
            LeaveAfterReading = null;
            onOutcomeSubmitted = null;
            onDeferred = null;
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
