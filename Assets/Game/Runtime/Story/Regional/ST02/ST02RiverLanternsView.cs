using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-02 ("河面上两盏头灯").
    /// Drives inspecting both Xie Zhi's old sample boat and Wen Sheng's new boat,
    /// optionally relaying their original words, gathering dock feedback, choosing
    /// trial-result disclosure and bidding mode, and resolving the old-lock rescue
    /// with ZH/EN localization.
    /// </summary>
    public sealed class ST02RiverLanternsView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly ST02RiverLanternsSession session;
        private Action<ST02LockRescueMethod> onRescueSubmitted;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        // Presentation only: which boat the player just looked over, so the
        // next page can show what they found there.
        private ST02InspectionFlags lastInspected = ST02InspectionFlags.None;

        public ST02RiverLanternsSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button InspectXieZhiBoatButton => choiceButtons[0];
        public Button InspectWenShengBoatButton => choiceButtons[1];
        public Button RelayOriginalWordsButton => choiceButtons[0];
        public Button GatherDockFeedbackButton => choiceButtons[1];
        public Button PublishToBothButton => choiceButtons[0];
        public Button ReturnPrivatelyButton => choiceButtons[1];
        public Button IndependentBidButton => choiceButtons[0];
        public Button JointBidButton => choiceButtons[1];
        public Button BraceHullStressButton => choiceButtons[0];
        public Button DismantleLanternButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST02RiverLanternsView(
            Transform parent,
            ST02RiverLanternsSession session,
            Action<ST02LockRescueMethod> onRescueSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onRescueSubmitted = onRescueSubmitted ??
                throw new ArgumentNullException(nameof(onRescueSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST02 river lanterns canvas", 158).gameObject;

            var holder = new GameObject("ST02 river lanterns bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST02 river lanterns border",
                new Vector2(904f, 256f), new Color(0.68f, 0.58f, 0.36f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST02 river lanterns backing",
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
                    panel, "ST02 river lanterns choice " + i, positions[i],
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
            }, "Xie Zhi", "谢枝", "Wen Sheng", "闻笙", "Town clerk", "承办人");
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

            float height = portrait ? 760f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 390f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 332f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 144f : 38f, 842f, portrait ? 296f : 88f);
            SetType(body, portrait ? 29 : 15);
            pager.ReserveNextControlFooter = portrait;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (-282f + 282f * i);
                float y = portrait ? (-114f - 86f * i) : -72f;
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
                case ST02Stage.WorkshopInspection:
                    heading.text = zh ? "芦汀镇 · 两家作坊，一批灯骨" : "LUTING — TWO WORKSHOPS, ONE BATCH OF FRAMES";
                    if (lastInspected != ST02InspectionFlags.None)
                        body.text = BoatFinding(lastInspected, zh) + "\n" + (zh
                            ? "还有一条船没看。"
                            : "There is still one boat to look over.");
                    else
                        body.text = zh
                            ? "河灯节前夜，芦汀镇两岸的竹架还空着，空气里是新竹和桐油的味道。两家作坊同时雇你去买同一批灯骨；卖家一会儿说两家都能供，一会儿又说货只有这一批。\n" +
                              "船坊里，谢枝在刨木头，刨花一卷一卷落在脚边，她头也不抬。\n" +
                              "谢枝：“我今年一定要赢下三年渡灯订单。闻笙当年走的时候，把我们俩一起画的图纸带走了，连声招呼都没打。”\n" +
                              "谢枝：“我要让他亲口承认，第一条灯舟是我们两个人一起做的。”\n" +
                              "漆铺里，闻笙用竹片挑起一团发黑的生漆，对着光看。\n" +
                              "闻笙：“我在外头学艺回来投标，想要一次不被叫作‘谢枝的帮手’的胜利。”\n" +
                              "两个人谁也不肯承认自己想念对方。也许他们的船会说。"
                            : "On the eve of the lantern festival the bamboo racks along Luting's banks stand empty, and the air smells of fresh bamboo and tung oil. Two workshops have each hired you to buy up the same batch of lantern frames; the seller says both can have it, then that there is only the one lot.\n" +
                              "In the boatyard Xie Zhi is planing a plank, shavings curling around her feet. She does not look up.\n" +
                              "Xie Zhi: \"This year I win the three-year ferry-lantern contract. When Wen Sheng left, he took the plans we drew together. Not a word of goodbye.\"\n" +
                              "Xie Zhi: \"I want to hear him say it himself: the first lantern boat was ours, both of ours.\"\n" +
                              "In the lacquer shop Wen Sheng lifts a dark blob of raw lacquer on a bamboo slip and holds it to the light.\n" +
                              "Wen Sheng: \"I learned my trade elsewhere and came back to bid. I want one win where nobody calls me Xie Zhi's helper.\"\n" +
                              "Neither will admit to missing the other. Maybe their boats will.";
                    ShowChoice(0, zh ? "看看谢枝的旧样舟" : "Look over Xie Zhi's old boat",
                        (session.Inspections & ST02InspectionFlags.XieZhiOldBoat) == 0);
                    ShowChoice(1, zh ? "看看闻笙的新灯舟" : "Look over Wen Sheng's new boat",
                        (session.Inspections & ST02InspectionFlags.WenShengNewBoat) == 0);
                    FocusFirstInteractable();
                    break;

                case ST02Stage.DockTrialAndFeedback:
                    heading.text = zh ? "芦汀渡口 · 试航" : "LUTING FERRY — THE TRIAL RUN";
                    if (session.OriginalWordsRelayed)
                        body.text = zh
                            ? "你没有替谁评理，只把谢枝那句“第一条灯舟是我们两个人一起做的”带给了闻笙，又把闻笙那句“不被叫作谢枝的帮手”带给了谢枝。\n" +
                              "闻笙听完，竹片在漆碗里搅了好几圈，没有说话。谢枝听完，把刨子放下，坐了一会儿。"
                            : "You don't play judge. You carry Xie Zhi's words to Wen Sheng (\"the first lantern boat was ours, both of ours\") and his to her (\"one win where nobody calls me Xie Zhi's helper\").\n" +
                              "Wen Sheng stirs his lacquer bowl round and round with the slip and says nothing. Xie Zhi sets down her plane and sits for a while.";
                    else
                        body.text = (lastInspected != ST02InspectionFlags.None
                                ? BoatFinding(lastInspected, zh) + "\n"
                                : string.Empty) + (zh
                            ? "两边的船上，都有他们没说出口的事。\n" +
                              "傍晚，两条舟在芦汀渡口下水试航。谢枝的舟很稳，水波推过来纹丝不动，可船帮太高，岸边的孩子踮着脚也看不见灯。\n" +
                              "闻笙的舟转弯好看，一摆一摆像鱼尾巴，可载上真灯架就往一边歪，水差点漫过船舷。"
                            : "Both boats carry something their makers never said out loud.\n" +
                              "At dusk the two boats take the water at Luting Ferry. Xie Zhi's sits steady, unmoved by the swell, but her gunwales are so high the children on the bank can't see the lamps even on tiptoe.\n" +
                              "Wen Sheng's turns beautifully, swaying like a fish's tail, but with a real lamp frame aboard it lists to one side and water nearly slops over the rail.");
                    ShowChoice(0, zh ? "把两人的原话带给对方" : "Pass on what each one said",
                        !session.OriginalWordsRelayed);
                    ShowChoice(1, zh ? "陪他们去渡口问问人" : "Ask around the ferry with them");
                    FocusFirstInteractable();
                    break;

                case ST02Stage.TrialDisclosureChoice:
                    heading.text = zh ? "芦汀渡口 · 试航之后" : "LUTING FERRY — AFTER THE TRIAL";
                    body.text = zh
                        ? "掌灯人说要稳，老人说要看得见，装卸工说灯架太沉不好搬。每个人说的都对一半。\n" +
                          "两条舟的长短，你都记在纸上了。这张纸怎么交出去，由你。"
                        : "The lamp keeper wants steady, the old folk want to see the lamps, the porters say the frames are too heavy to haul. Each of them is half right.\n" +
                          "You have both boats' strengths and flaws on paper. How you hand it over is up to you.";
                    ShowChoice(0, zh ? "公开结果，两家对照着改" : "Post both results side by side");
                    ShowChoice(1, zh ? "各交各家，公开与否由他们" : "Give each their own result");
                    FocusFirstInteractable();
                    break;

                case ST02Stage.BiddingDecision:
                    heading.text = zh ? "镇公所 · 一份主合同" : "TOWN OFFICE — ONE MAIN CONTRACT";
                    body.text = (session.TrialDisclosure == ST02TrialDisclosure.PublishToBoth
                        ? (zh
                            ? "两张结果并排贴在渡口的木板上。谢枝和闻笙一前一后走过来，各看了对方那一张，谁也没吭声。第二天，谢枝的船帮矮了一截，闻笙的灯架底下多了一根压舱的横木。\n"
                            : "The two results go up side by side on the ferry noticeboard. Xie Zhi and Wen Sheng come by one after the other, each reads the other's sheet, and neither says a word. Next day Xie Zhi's gunwales are a hand lower, and a ballast beam sits under Wen Sheng's lamp frame.\n")
                        : (zh
                            ? "你把结果分别交还两家。各自的短处，各自收着。\n"
                            : "You hand each workshop its own result. Each keeps its weak points to itself.\n")) + (zh
                        ? "镇公所的承办人把两个人叫到一起。\n" +
                          "承办人：“主合同只给一份。分包可以列明。”"
                        : "The clerk at the town office calls the two of them in together.\n" +
                          "Town clerk: \"There's one main contract. Subcontracts can be named on it.\"");
                    ShowChoice(0, zh ? "一人争冠，一人拿分包" : "One leads, one subcontracts");
                    ShowChoice(1, zh ? "联合投标，白纸黑字写清" : "Bid together, terms in writing");
                    FocusFirstInteractable();
                    break;

                case ST02Stage.OldLockRescue:
                    heading.text = zh ? "河灯节之夜 · 旧水闸" : "LANTERN NIGHT — THE OLD LOCK";
                    body.text = (session.BidMode == ST02BidMode.JointBidWithWrittenTerms
                        ? (zh
                            ? "谈的时候吵了三回。收益怎么分，坏了谁修，修到什么程度，一条一条写进去。最后两个人在同一张纸上签了名，谢枝在上，闻笙在下，中间隔了一行空白。\n"
                            : "They argue three times over it: how to split the takings, who mends what breaks, how far the mending goes, writing each one in, line by line. At last both sign the same sheet, Xie Zhi above, Wen Sheng below, one blank line between.\n")
                        : (zh
                            ? "一个独立争冠，一个拿下专项分包，两家各守各的署名。\n"
                            : "One bids for the prize alone, the other takes a named subcontract, and each keeps their own name on their work.\n")) + (zh
                        ? "河灯节当夜，两岸挤满了人，河面上漂着一片一片的灯。闸口很窄，闻笙船上最漂亮的那架灯卡在了闸口，进不去，也退不出来。后面一艘游船正在逼近，船夫在喊，可船停不下来。\n" +
                          "根本没等你开口，谢枝先抛出缆绳，一把拉住了闻笙的船。闻笙没去护那层昂贵的漆面，直接爬上灯架，去拆他自己最得意的那个机关。\n" +
                          "两个人谁也没看谁，手上的活一下也没停。"
                        : "On festival night both banks are packed and the river is strewn with floating lamps. The old lock is narrow, and Wen Sheng's finest lamp frame jams in it, unable to go on or back. A pleasure boat bears down behind; its boatman shouts, but it cannot stop.\n" +
                          "Before you can say a word, Xie Zhi throws a line and hauls Wen Sheng's boat in. Wen Sheng spares no thought for his costly lacquer; he climbs the frame and starts taking apart the mechanism he is proudest of.\n" +
                          "Neither looks at the other. Neither's hands stop for a moment.");
                    ShowChoice(0, zh ? "照试航时的受力点撑开" : "Brace at the trial's stress point", !submitting);
                    ShowChoice(1, zh
                        ? RpgChoiceConsequences.Label("卸掉灯架拖舟", "伤得重", true)
                        : RpgChoiceConsequences.Label("Strip the frame and tow", "heavy damage", false), !submitting);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case ST02Stage.Completed:
                    heading.text = zh ? "河灯节之夜 · 两盏头灯" : "LANTERN NIGHT — TWO LEAD LANTERNS";
                    body.text = (session.LockRescue == ST02LockRescueMethod.DismantleLanternFrame
                        ? (zh
                            ? "灯架被卸了下来，舟拖上了岸。人都没事，可灯舟伤得重，评奖时要吃亏。\n"
                            : "The lamp frame comes off and the boat is towed ashore. Nobody is hurt, but the boat is badly damaged, and the judges will see it.\n")
                        : (zh
                            ? "你记得试航那天船身受力的地方。你抄起一根长篙，抵住闸壁和船帮之间那一处，用力一撑。船身轻轻一晃，灯架从闸口滑了出来，游船擦着船尾过去了。\n"
                            : "You remember where the hull took the strain on trial day. You grab a long pole, wedge it between the lock wall and the gunwale at that spot, and shove. The boat rocks once, the frame slides free, and the pleasure boat scrapes past its stern.\n")) + (zh
                        ? "散开的灯片顺水漂走，岸边的孩子追着灯跑，一边跑一边喊灯上写的名字。靠岸以后，两个人站在观众面前，指着刚才受力的灯架和船底。人群安静下来。\n" +
                          "谢枝：“这部分我修不了，得让他来。”\n" +
                          "闻笙：“船底那道暗榫我也动不了，得让她来。”"
                        : "Loose lamps drift off downstream, children running along the bank after them, shouting the names written on them. Ashore, the two of them stand before the crowd and point to the frame and the hull that took the strain. The crowd goes quiet.\n" +
                          "Xie Zhi: \"This part I can't mend. It has to be him.\"\n" +
                          "Wen Sheng: \"And the hidden joint in the keel, I can't touch that. It has to be her.\"");
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // What the player finds on a boat they have just looked over.
        private static string BoatFinding(ST02InspectionFlags boat, bool zh)
        {
            return boat == ST02InspectionFlags.XieZhiOldBoat
                ? (zh
                    ? "旧样舟的船头上画着一只鹭鸟，画歪了，脖子拧得很别扭。那是闻笙当年画的第一只。谢枝这些年修过这条船好几回，那只歪鹭鸟一直留着，漆都没补过。"
                    : "A heron is painted on the old boat's prow, crooked, its neck twisted at an awkward angle: the first one Wen Sheng ever painted. Xie Zhi has mended this boat many times, and the crooked heron is still there, its paint never touched up.")
                : (zh
                    ? "你蹲到闻笙的新舟底下，伸手摸了摸接缝。用的是谢枝的榫法。"
                    : "You crouch under Wen Sheng's new boat and run a hand along the seams. The joints are cut Xie Zhi's way.");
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
                case ST02Stage.WorkshopInspection:
                    var boat = index == 0
                        ? ST02InspectionFlags.XieZhiOldBoat
                        : ST02InspectionFlags.WenShengNewBoat;
                    if (session.TryInspectBoat(boat))
                    {
                        lastInspected = boat;
                        Refresh();
                    }
                    break;

                case ST02Stage.DockTrialAndFeedback:
                    if (index == 0 && session.TryRelayOriginalWords()) Refresh();
                    else if (index == 1 && session.TryGatherDockFeedback()) Refresh();
                    break;

                case ST02Stage.TrialDisclosureChoice:
                    var disclosure = index == 0
                        ? ST02TrialDisclosure.PublishToBoth
                        : ST02TrialDisclosure.ReturnPrivatelyToEach;
                    if (session.TryChooseTrialDisclosure(disclosure)) Refresh();
                    break;

                case ST02Stage.BiddingDecision:
                    var bid = index == 0
                        ? ST02BidMode.IndependentWithSubcontract
                        : ST02BidMode.JointBidWithWrittenTerms;
                    if (session.TryChooseBidMode(bid)) Refresh();
                    break;

                case ST02Stage.OldLockRescue:
                    if (submitting) return;
                    var rescue = index == 0
                        ? ST02LockRescueMethod.BraceHullStressPoint
                        : ST02LockRescueMethod.DismantleLanternFrame;
                    submitting = true;
                    Refresh();
                    try
                    {
                        onRescueSubmitted?.Invoke(rescue);
                        if (session.IsCompleted)
                            onRescueSubmitted = null;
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
            onRescueSubmitted = null;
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
