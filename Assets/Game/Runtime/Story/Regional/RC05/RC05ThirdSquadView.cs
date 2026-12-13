using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-05 ("山上的第三班").
    /// Steps through mountain-pass roll-call tracking, salt-grain boat delivery
    /// trial, abandoned-mill meeting (M00 stele callback &amp; real Zheng Yuan
    /// roster+testimony check), and three-party decision with ZH/EN support.
    /// </summary>
    public sealed class RC05ThirdSquadView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC05ThirdSquadSession session;
        private readonly Func<bool> boatmanCountMatched;
        private readonly Func<bool> squadRosterChecked;
        private readonly Func<bool> zhengYuanTestimonyConfirmed;
        private readonly Func<bool> skirmishTriggered;
        private Action<RC05Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // What the player last tried and whether it worked (presentation
        // only: the session owns the case state).
        private bool boatCountRefused;
        private int? lastMillQuestion;
        private bool lastMillAnswered;

        public RC05ThirdSquadSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button ObserveRollCallButton => choiceButtons[0];
        public Button DeliverSaltGrainButton => choiceButtons[0];
        public Button MentionStoneButton => choiceButtons[0];
        public Button VerifyZhengYuanButton => choiceButtons[1];
        public Button ProceedTalksButton => choiceButtons[2];
        public Button CivilianPardonButton => choiceButtons[0];
        public Button EnlistLuJunButton => choiceButtons[1];
        public Button ContinueSmugglingButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC05ThirdSquadView(
            Transform parent,
            RC05ThirdSquadSession session,
            Func<bool> boatmanCountMatched,
            Func<bool> squadRosterChecked,
            Func<bool> zhengYuanTestimonyConfirmed,
            Func<bool> skirmishTriggered,
            Action<RC05Resolution> onResolutionSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.boatmanCountMatched = boatmanCountMatched ??
                throw new ArgumentNullException(nameof(boatmanCountMatched));
            this.squadRosterChecked = squadRosterChecked ??
                throw new ArgumentNullException(nameof(squadRosterChecked));
            this.zhengYuanTestimonyConfirmed = zhengYuanTestimonyConfirmed ??
                throw new ArgumentNullException(nameof(zhengYuanTestimonyConfirmed));
            this.skirmishTriggered = skirmishTriggered ??
                throw new ArgumentNullException(nameof(skirmishTriggered));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC05 third squad canvas", 148).gameObject;

            var holder = new GameObject("RC05 third squad bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC05 third squad border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC05 third squad backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 32f), new Vector2(842f, 100f), ink);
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
                    panel, "RC05 third squad choice " + i, positions[i],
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
            }, "Hao Lie", "郝烈", "Zheng Yuan", "郑沅", "Tax officer", "税吏",
                "Recruiter", "招募人", "Market-goer", "赶集的人", "A voice", "声音",
                "Boatman", "船工");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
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

            SetRect(body.rectTransform, 0f, portrait ? 136f : 32f, 842f, portrait ? 320f : 100f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -124f - 104f * i) : legacyPositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, portrait ? 90f : 38f);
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

            switch (session.Stage)
            {
                case RC05Stage.MountainPassTracking:
                    heading.text = zh ? "过关前的报数" : "MOUNTAIN PASS ROLL CALL";
                    body.text = zh
                        ? "白苇与钟岭交界的山路。山路窄，一边是崖，一边是松林，风从谷底卷上来，带着松脂的味道。\n这条路上有伙走私客，专运粮和盐去停战线另一侧的矿营家属。韩峤的巡船和陆钧的招募人都在找他们。\n镇上赶集的人说起这伙人，都压低了声音。\n赶集的人：“规矩怪得很。每次过山关前都要先报数，从不丢人。”\n你在山道上跟了几天。白天赶集打听，夜里沿着山路找第三旅旧军留下的路标。暗号刻在石头背阴的一面，一道横，两道竖，和你在营里学过的一样。"
                        : "The mountain road where White Reed meets Zhongling. It is narrow, a cliff on one side and pine forest on the other; the wind rolls up from the valley floor, smelling of resin.\nA band of smugglers works this road, running grain and salt to the miners' families across the ceasefire line. Han Qiao's patrol boats and Lu Jun's recruiters are both looking for them.\nIn town, the market-goers lower their voices when they talk about them.\nMarket-goer: \"Odd lot. Before every pass they count off, and they've never lost a man.\"\nYou follow the trail for days: asking around the market by day, and at night hunting for the old Third Brigade trail marks. They are cut on the shady side of the stones, one bar across and two down, just as you learned in the camp.";
                    ShowChoice(0, zh ? "夜里伏在关口等他们" : "Lie in wait at the pass tonight");
                    FocusFirstInteractable();
                    break;

                case RC05Stage.SaltGrainBoatTrial:
                    heading.text = zh ? "过关前的报数" : "MOUNTAIN PASS ROLL CALL";
                    body.text = boatCountRefused
                        ? (zh
                            ? "船工把盐包一袋一袋点了两遍，数目对不上。他合上账本，不肯收。\n船工：“少一袋都不行。这是给人家救命的。”"
                            : "The boatman counts the sacks twice over, and the numbers don't match. He shuts his ledger and won't take them.\nBoatman: \"Not one sack short. This is what keeps people alive.\"")
                        : (zh
                            ? "夜里，你在山道关口旁伏下身子。露水打湿了袖子。\n雾里走来一队背着盐包的人，脚步很轻，在过关前停下。一个接一个，低声报数。\n声音：“一。二。三。”\n一直报下去。\n声音：“十一。十二。”\n郝烈：“到齐。走。”\n队伍重新动起来，从你面前过去，没有一个人回头。\n你顺着他们的脚印，找到了半山腰的一座废磨坊。磨盘裂成两半，靠在墙边。\n他们没有亮身份，只托你把一批要送往东岸的盐粮扛到山下交船。"
                            : "That night you lie low beside the pass. Dew soaks your sleeves.\nOut of the fog comes a file of people with salt sacks on their backs, treading lightly. They stop before the pass and, one after another, count off under their breath.\nA voice: \"One. Two. Three.\"\nOn and on.\nA voice: \"Eleven. Twelve.\"\nHao Lie: \"All here. Move.\"\nThe file moves on and passes right in front of you. Nobody looks back.\nYou follow their tracks to an abandoned mill halfway up the mountain. The millstone has split in two and leans against the wall.\nThey don't say who they are. They only ask you to carry a load of salt and grain down the mountain to a boat bound for the east shore.");
                    ShowChoice(0, zh ? "扛盐包下山交船" : "Carry the salt down to the boat");
                    FocusFirstInteractable();
                    break;

                case RC05Stage.MillMeeting:
                    heading.text = zh ? "半山废磨坊" : "THE MILL ON THE MOUNTAIN";
                    body.text = lastMillQuestion.HasValue
                        ? MillAnswer(lastMillQuestion.Value, lastMillAnswered, zh)
                        : MillMeetingScene(zh);

                    if (session.OldWomanStoneTriggered)
                        ShowChoice(0, zh ? "“我看见一位老妇人擦你的名字。”" : "\"I saw an old woman wipe your name.\"", !session.OldWomanStoneMentioned);
                    ShowChoice(1, zh ? "问那个左手削木头的斥候" : "Ask the left-handed scout", !session.RealZhengYuanVerified);
                    ShowChoice(2, zh ? "在磨坊过一夜" : "Stay the night at the mill");
                    FocusFirstInteractable();
                    break;

                case RC05Stage.ThreePartyDecision:
                    heading.text = zh ? "裂开的磨盘" : "THE SPLIT MILLSTONE";
                    body.text = zh
                        ? (session.SkirmishOccurred
                              ? "山路上那一仗打完，税吏和招募人才隔着裂开的磨盘坐下来。\n"
                              : "第二天上午，税吏和招募人前后脚找上磨坊，隔着裂开的磨盘坐下。\n") +
                          "郝烈：“我只想让弟兄们不再当逃犯，也别断了矿营家属那口救命粮。”\n" +
                          "税吏：“民用身份可以给，走私也可以赦。条件是立刻停手，按章纳税。”\n" +
                          "招募人：“三班重新入伍，原班不拆，陆将军立刻给粮，给正式军籍。”\n" +
                          "赦免要停走私，粮线得靠供给合同接上；继续走私能保粮，但损商路，郝烈也下不了山。"
                        : (session.SkirmishOccurred
                              ? "After the fight on the trail, a tax officer and a recruiter sit at the millstone.\n"
                              : "Next morning a tax officer and a recruiter sit down across the split millstone.\n") +
                          "Hao Lie: \"No more running for my men, and the miners' families keep their grain.\"\n" +
                          "Tax officer: \"Papers and a pardon. Stop smuggling and pay your taxes.\"\n" +
                          "Recruiter: \"Re-enlist as one squad. General Lu gives rations and papers.\"\n" +
                          "A pardon cuts the grain line until a supply contract takes over; smuggling hurts trade.";
                    ShowChoice(0, zh
                        ? RpgChoiceConsequences.Label("赦免登记", "走私要停", true)
                        : RpgChoiceConsequences.Label("Take the pardon", "stop smuggling", false), !submitting);
                    ShowChoice(1, zh
                        ? RpgChoiceConsequences.Label("引荐陆钧", "原班入伍", true)
                        : RpgChoiceConsequences.Label("Enlist under Lu Jun", "as one squad", false), !submitting);
                    ShowChoice(2, zh
                        ? RpgChoiceConsequences.Label("替他们遮掩", "商路受损", true)
                        : RpgChoiceConsequences.Label("Cover for them", "trade suffers", false), !submitting);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case RC05Stage.Completed:
                    heading.text = zh ? "裂开的磨盘" : "THE SPLIT MILLSTONE";
                    RC05Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC05Resolution?)null;
                    if (settled == RC05Resolution.EnlistUnderLuJun)
                    {
                        body.text = zh
                            ? "招募人把军籍册摊在磨盘上。郝烈按了手印，十一个人跟着按，原班一个没拆。\n当天下午，粮车就上了山。他们背上包，跟着招募人下山去了营地。"
                            : "The recruiter spreads the muster book on the millstone. Hao Lie presses his thumbprint, and the other eleven follow; not one man is split off.\nThat afternoon the grain carts come up the mountain. They shoulder their packs and follow the recruiter down to the camp.";
                    }
                    else if (settled == RC05Resolution.ContinueSmuggling)
                    {
                        body.text = zh
                            ? "税吏和招募人都走了，谁也没拿到想要的。\n那天夜里，山道关口又响起了低低的报数，从一到十二。你把巡查的人引去了另一条沟。\n郝烈还是没有下山。"
                            : "The tax officer and the recruiter both leave with nothing they came for.\nThat night the low count-off sounds at the pass again, one to twelve. You lead the patrols off down another gully.\nHao Lie still doesn't come down the mountain.";
                    }
                    else
                    {
                        body.text = zh
                            ? "税吏把文书摊在磨盘上，一张一张写。郝烈看着他写，看了很久，然后在最上面那张按了手印。十一个人跟着按，一个接一个，像报数一样。\n郝烈：“粮线断了，那边怎么办？”\n你说：“会盟上要谈供给合同。我去谈。”\n郝烈没有再问。他把墙上挂着的那串报数用的木牌摘了下来，揣进怀里。"
                            : "The tax officer spreads his papers on the millstone and fills them out one by one. Hao Lie watches him for a long time, then presses his thumbprint on the top sheet. The other eleven follow, one after another, like a count-off.\nHao Lie: \"With the grain line cut, what happens on the other side?\"\nYou say, \"There's a supply contract to be argued at the assembly. I'll argue it.\"\nHao Lie asks nothing more. He takes down the string of count-off tags hanging on the mill wall and tucks it inside his coat.";
                    }
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        private string MillMeetingScene(bool zh)
        {
            string arrival = zh
                ? "接货的船工把盐包一袋一袋点清，收下了。\n第二天，郝烈才在磨坊里正式见你。屋里坐着整整十二个人：有人在补麻袋，有人在磨刀，有人靠着墙打盹，听见你进来，全都睁开了眼。他们正是八年前停战时集体逃出营区的第三旅一营三班。\n郝烈：“这八年我们没干别的，就是在山道上跑私盐私粮，把吃食送回矿营家属手里。”\n郝烈：“三个月前你从赤盐逃出来的那个月，鲁斯扣了营里一半口粮。是我们十二个人顶着巡逻，把三车盐粮从山道运到海边，托船送进赤盐的。没有那三车粮，那个月死的不止两位老矿工。”\n你想起那个月。你没有说话。\n"
                : "The boatman counts the sacks one by one and takes them.\nThe next day Hao Lie meets you properly at the mill. Twelve men sit inside: one mending sacks, one whetting a blade, one dozing against the wall. When you come in, every eye opens. They are the Third Brigade's First Battalion, Third Squad, who walked out of the camp together the year of the ceasefire.\nHao Lie: \"Eight years, and we've done nothing else: running salt and grain over this road, getting food back to the miners' families.\"\nHao Lie: \"Three months ago, the month you broke out of Red Salt, Rus cut the camp's rations by half. It was the twelve of us who slipped the patrols and hauled three carts of salt and grain down to the coast, and got them shipped into Red Salt. Without those three carts, more than two old miners would have died that month.\"\nYou remember that month. You say nothing.\n";
            string whyNotHome = session.OldWomanStoneTriggered
                ? string.Empty
                : (zh
                    ? "你问他们，既然逃出来了，为什么不下山回家。郝烈把盐包推到墙边。\n" + StayInHillsLine(zh) + "\n"
                    : "You ask why, having got out, they never went home. Hao Lie shoves a salt sack against the wall.\n" + StayInHillsLine(zh) + "\n");
            return arrival + whyNotHome + (zh
                ? "你看见十二个人里，有一个斥候一直用左手削木头。"
                : "Among the twelve you notice a scout who whittles with his left hand the whole time.");
        }

        private static string StayInHillsLine(bool zh)
        {
            return zh
                ? "郝烈：“我们怎么下山？下山就是逃兵。陆钧找到了，会让我们重新入伍去打仗；韩峤抓住了，会把走私当罪办。我娘以为我是死守桥头的英雄，我连下山见她一面，都得想想会不会把税吏带到她门口。”"
                : "Hao Lie: \"How do we come down? Down there we're deserters. If Lu Jun finds us, he puts us back in uniform to fight; if Han Qiao catches us, the smuggling's a crime. My mother thinks I'm a hero who held the bridge to the last. Just to go down and see her, I'd have to wonder whether I'm leading the tax men to her door.\"";
        }

        private static string MillAnswer(int question, bool answered, bool zh)
        {
            if (question == 0)
                return zh
                    ? "你说，纪念日那天，你看见一位老妇人在碑前擦他的名字。\n郝烈攥紧了手里的麻袋口。\n郝烈：“我娘。她每个月都去。”\n他把麻袋放下，过了一会儿才接着说。\n" + StayInHillsLine(zh)
                    : "You tell him that on the memorial day you saw an old woman wiping his name on the stone.\nHao Lie's fist tightens on the neck of the sack.\nHao Lie: \"My mother. She goes every month.\"\nHe puts the sack down, and it is a while before he goes on.\n" + StayInHillsLine(zh);
            if (!answered)
                return zh
                    ? "你问那个左手削木头的斥候叫什么。他看了郝烈一眼，没有答。\n郝烈：“班册不在手边，同袍也得问过。等对清楚了再说。”"
                    : "You ask the left-handed scout his name. He glances at Hao Lie and doesn't answer.\nHao Lie: \"The squad book isn't on hand, and the others need asking too. We'll talk once it's all checked.\"";
            return zh
                ? "你问那个斥候的名字，问他从前在哪个班，问他那一仗从哪边进的。他一样一样答了。\n郝烈翻出旧班册，手指顺着一行一行往下找，停在一个名字上，抬头冲你点了点头。几个老弟兄也跟着点头。\n他是郑沅。\n郑沅：“我不敢下山……我不知道下山以后，该怎么面对我娘。”\n他手里的木头削了一半，削成了一只碗的样子。\n你说：“等你自己愿意了，再下山。”\n他把那只没削完的碗攥在左手里，没有说好，也没有说不好。"
                : "You ask the scout his name, which squad he served in, which side he went in on in that battle. He answers each in turn.\nHao Lie pulls out the old squad book and runs his finger down the lines, stops on a name, and looks up at you with a nod. A few of the old hands nod too.\nHe is Zheng Yuan.\nZheng Yuan: \"I don't dare go down... I don't know how I'd face my mother once I did.\"\nThe wood in his hands is half carved, into the shape of a bowl.\nYou tell him, \"Go down when you're ready. Not before.\"\nHe closes his left hand around the unfinished bowl. He doesn't say yes, and he doesn't say no.";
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

            switch (session.Stage)
            {
                case RC05Stage.MountainPassTracking:
                    if (index == 0 && session.TryObserveMountainPassRollCall()) Refresh();
                    break;

                case RC05Stage.SaltGrainBoatTrial:
                    if (index == 0)
                    {
                        boatCountRefused = !session.TryVerifySaltGrainBoatDelivery(boatmanCountMatched());
                        Refresh();
                    }
                    break;

                case RC05Stage.MillMeeting:
                    if (index == 0 && session.TryMentionOldWomanAtStele())
                    {
                        lastMillQuestion = 0;
                        lastMillAnswered = true;
                        Refresh();
                    }
                    else if (index == 1)
                    {
                        lastMillQuestion = 1;
                        lastMillAnswered = session.TryVerifyRealZhengYuan(
                            squadRosterChecked(), zhengYuanTestimonyConfirmed());
                        Refresh();
                    }
                    else if (index == 2 && session.TryProceedToThreePartyTalks(skirmishTriggered())) Refresh();
                    break;

                case RC05Stage.ThreePartyDecision:
                    if (submitting) return;
                    var resolution = (RC05Resolution)(index + 1);
                    submitting = true;
                    Refresh();
                    try
                    {
                        onResolutionSubmitted?.Invoke(resolution);
                        if (session.IsResolved)
                            onResolutionSubmitted = null;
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
            onResolutionSubmitted = null;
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
