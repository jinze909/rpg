using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-03 ("白矶岛的多数").
    /// Steps through the 3 island visits, live pump-diagram / successor-training
    /// / Lan Ruo consent checks, and the three-way charter decision with
    /// retry-safe Makinom persistence and ZH/EN localization.
    /// </summary>
    public sealed class RC03BaijiMineView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] topButtons = new Button[3];
        private readonly Text[] topLabels = new Text[3];
        private readonly Button[] bottomButtons = new Button[3];
        private readonly Text[] bottomLabels = new Text[3];
        private readonly RC03BaijiMineSession session;
        private readonly Func<bool> diagramMatchedAtPumpTwo;
        private readonly Func<bool> successorTrainingConfirmed;
        private readonly Func<bool> lanRuoWillingToStayOneYear;
        private Action<RC03Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // The place the player last visited and the step they last tried
        // (presentation only: the session owns the case state).
        private RC03IslandVisits lastVisit = RC03IslandVisits.None;
        private int? lastStep;
        private bool lastStepWorked;

        public RC03BaijiMineSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button CanteenVisitButton => topButtons[0];
        public Button PumpRoomVisitButton => topButtons[1];
        public Button CharterTalksButton => topButtons[2];
        public Button VerifyDiagramButton => topButtons[0];
        public Button SecureTrainingButton => topButtons[1];
        public Button AskLanRuoStayButton => topButtons[2];
        public Button AmendCharterButton => bottomButtons[0];
        public Button SecretEvacuateButton => bottomButtons[1];
        public Button StayOneYearButton => bottomButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC03BaijiMineView(
            Transform parent,
            RC03BaijiMineSession session,
            Func<bool> diagramMatchedAtPumpTwo,
            Func<bool> successorTrainingConfirmed,
            Func<bool> lanRuoWillingToStayOneYear,
            Action<RC03Resolution> onResolutionSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.diagramMatchedAtPumpTwo = diagramMatchedAtPumpTwo ??
                throw new ArgumentNullException(nameof(diagramMatchedAtPumpTwo));
            this.successorTrainingConfirmed = successorTrainingConfirmed ??
                throw new ArgumentNullException(nameof(successorTrainingConfirmed));
            this.lanRuoWillingToStayOneYear = lanRuoWillingToStayOneYear ??
                throw new ArgumentNullException(nameof(lanRuoWillingToStayOneYear));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC03 baiji mine canvas", 147).gameObject;

            var holder = new GameObject("RC03 baiji mine bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC03 baiji border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC03 baiji backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 44f), new Vector2(842f, 78f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            float[] xs = { -282f, 0f, 282f };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                topButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC03 top " + i, new Vector2(xs[i], -24f),
                    new Vector2(272f, 34f), 13, out topLabels[i]);
                topButtons[i].onClick.AddListener(() => HandleTopClick(index));

                bottomButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC03 bottom " + i, new Vector2(xs[i], -74f),
                    new Vector2(272f, 36f), 13, out bottomLabels[i]);
                bottomButtons[i].onClick.AddListener(() => HandleBottomClick(index));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Chairman Luo", "罗会长", "Lan Ruo", "蓝箬", "Old miner", "老矿工");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(topButtons);
            pager.HoldChoices(bottomButtons);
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

            float height = portrait ? 1020f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 520f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 462f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 264f : 44f, 842f, portrait ? 300f : 78f);
            SetType(body, portrait ? 29 : 15);

            float[] xs = { -282f, 0f, 282f };
            for (int i = 0; i < 3; i++)
            {
                Vector2 topPos = portrait ? new Vector2(0f, -20f - 82f * i) : new Vector2(xs[i], -24f);
                SetRect((RectTransform)topButtons[i].transform, topPos.x, topPos.y,
                    portrait ? 842f : 272f, portrait ? 72f : 34f);
                SetType(topLabels[i], portrait ? 28 : 13);

                Vector2 bottomPos = portrait ? new Vector2(0f, -274f - 82f * i) : new Vector2(xs[i], -74f);
                SetRect((RectTransform)bottomButtons[i].transform, bottomPos.x, bottomPos.y,
                    portrait ? 842f : 272f, portrait ? 72f : 36f);
                SetType(bottomLabels[i], portrait ? 28 : 13);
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
            for (int i = 0; i < 3; i++)
            {
                topLabels[i].font = font;
                bottomLabels[i].font = font;
                topButtons[i].gameObject.SetActive(false);
                topButtons[i].interactable = false;
                bottomButtons[i].gameObject.SetActive(false);
                bottomButtons[i].interactable = false;
            }

            switch (session.Stage)
            {
                case RC03Stage.IslandInvestigation:
                    heading.text = zh ? "白矶岛" : "BAIJI ISLAND";
                    body.text = lastVisit != RC03IslandVisits.None
                        ? VisitScene(lastVisit, zh)
                        : (zh
                            ? "赤盐群岛，白矶矿。船还没靠稳，你就看见码头边站着几个矿工，胳膊抱在胸前，脚边放着撬棍，像在看又一批来抢人手的。\n轮班表钉在码头边的木板上，一格一格，名字写得工工整整。你的名册上，这一页写着二十七个已核验的晏国人。\n一个瑟兰老矿工拿着轮班册走过来。他头发全白了，手上的老茧厚得像一层壳。\n罗会长：“查册的？名册上那二十七个人都在，没人拦着他们。不过其中二十三个已经按了手印，愿意留在岛上过日子。”\n你说想在岛上住几天，跟他们本人聊聊。\n罗会长：“住几天行，跟着轮班、吃食堂、听夜校都随你。这儿没锁，账都在明面上。”\n他朝码头边那几个人挥挥手。他们把撬棍拎起来，散了。"
                            : "The Red Salt Islands, Baiji Mine. Before the boat is even tied up you see a few miners on the dock, arms folded, crowbars at their feet, watching you come ashore like one more crew here to poach their hands.\nThe shift roster is nailed to a board by the dock, square by square, every name neatly written. On your roster this page lists twenty-seven verified Yan workers.\nAn old Seran miner walks over with the shift book. His hair is white through, and the calluses on his hands are thick as shells.\nChairman Luo: \"Checking the register? All twenty-seven are here, and nobody's stopping them. But twenty-three have already put their thumbprints down to stay and make a life on the island.\"\nYou tell him you'd like to stay a few days and talk to them yourself.\nChairman Luo: \"Stay as long as you like. Work the shifts, eat in the canteen, sit in on night school. There are no locks here, and the accounts are out in the open.\"\nHe waves at the men on the dock. They pick up their crowbars and drift off.");
                    Show(topButtons[0], topLabels[0], zh ? "去食堂和夜校" : "Go to the canteen and night school",
                        (session.VisitsCompleted & RC03IslandVisits.CanteenAndNightSchool) == 0);
                    Show(topButtons[1], topLabels[1], zh ? "去二号泵房" : "Go down to Pump Two",
                        (session.VisitsCompleted & RC03IslandVisits.PumpRoomTwoAndLanRuo) == 0);
                    Show(topButtons[2], topLabels[2], zh ? "夜里翻互助会章程" : "Read the charter by lamplight",
                        (session.VisitsCompleted & RC03IslandVisits.MutualAidCharterAndTalks) == 0);
                    FocusFirstInteractable();
                    break;

                case RC03Stage.ResolutionDecision:
                    heading.text = zh ? "蓝箬的去路" : "LAN RUO'S WAY OUT";
                    if (lastStep.HasValue)
                    {
                        body.text = StepScene(lastStep.Value, lastStepWorked, zh);
                    }
                    else
                    {
                        string copyNote = session.CarriedM07PumpDiagramCopy
                            ? (zh ? "你的行囊里有一份赤盐停泵交接时带出来的修泵图副本，边角还有沈砾的铅笔记号。"
                                  : "In your pack is a copy of the pump diagram from the Red Salt shutdown handover, with Shen Li's pencil marks in the margins.")
                            : (zh ? "你手里没有修泵图。蓝箬说，泵房里也许还压着一张旧的。"
                                  : "You have no pump diagram. Lan Ruo says there may be an old one somewhere in the pump room.");
                        body.text = (lastVisit != RC03IslandVisits.None ? VisitScene(lastVisit, zh) + "\n" : string.Empty) + (zh
                            ? "能走的路有三条。\n改会章：得证明岛离了她也能转，要有修泵图，要有愿意学的人。\n悄悄走：当夜搭短程船离岛。二号泵没人管，半个岛要停水，罗会长不会再信你。\n留一年：你替她寄信、查父亲的下落，她要再等一年。\n"
                            : "There are three ways this can go.\nChange the charter: prove the island runs without her. That takes a pump diagram, and people willing to learn.\nSlip her out: a short boat off the island tonight. Nobody minds Pump Two, half the island goes dry, and Chairman Luo will never trust you again.\nStay a year: you send her letters and search for her father; she waits one more year.\n") + copyNote;
                    }
                    bool open = !submitting;
                    Show(topButtons[0], topLabels[0], zh ? "拿修泵图和二号泵核对" : "Check the diagram on Pump Two",
                        open && !session.PumpDiagramVerified);
                    Show(topButtons[1], topLabels[1], zh ? "找人学修二号泵" : "Find people to learn the pump",
                        open && session.PumpDiagramVerified && !session.SuccessorTrainingSecured);
                    Show(topButtons[2], topLabels[2], zh ? "问蓝箬肯不肯留一年" : "Ask Lan Ruo to stay a year",
                        open && !session.LanRuoConsentedToStay);

                    Show(bottomButtons[0], bottomLabels[0], zh ? RpgChoiceConsequences.Label("改会章", "蓝箬可候船", true)
                        : RpgChoiceConsequences.Label("Amend the charter", "join queue", false),
                        open && session.CanSettle(RC03Resolution.AmendCharterWithSuccessors));
                    Show(bottomButtons[1], bottomLabels[1], zh ? RpgChoiceConsequences.Label("帮她悄悄走", "半岛停水", true)
                        : RpgChoiceConsequences.Label("Slip her out", "the water stops", false),
                        open && session.CanSettle(RC03Resolution.SecretlyEvacuateLanRuo));
                    Show(bottomButtons[2], bottomLabels[2], zh ? "留一年，你替她查父亲" : "Stay a year; you look for her father",
                        open && session.CanSettle(RC03Resolution.StayOneYearByConsent));
                    if (open) FocusFirstInteractable();
                    break;

                case RC03Stage.Completed:
                    heading.text = zh ? "白矶岛" : "BAIJI ISLAND";
                    RC03Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC03Resolution?)null;
                    string ending = settled == RC03Resolution.SecretlyEvacuateLanRuo
                        ? (zh
                            ? "当夜，蓝箬搭短程船离开白矶岛，只到外港的中转点。\n两天后，二号泵坏了。半个岛停水两天，连通水箱告急，全岛百十口人都得限水。你回岛帮着抢修，罗会长没有再正眼看你。\n"
                            : "That night Lan Ruo takes a short boat off Baiji, only as far as the transfer point at the outer harbor.\nTwo days later Pump Two breaks down. Half the island is without water for two days, the linked tanks run low, and every household is rationed. You go back to help with the repair. Chairman Luo never quite looks at you again.\n")
                        : settled == RC03Resolution.StayOneYearByConsent
                            ? (zh
                                ? "蓝箬留了下来。泵有人管，找她父亲的线索在你手里。\n她蹲在泵台边，拧那颗总也拧不紧的螺母，没有回头。\n"
                                : "Lan Ruo stays. The pump is in good hands, and the search for her father is in yours.\nShe crouches by the pump, working at the nut that never quite tightens, and doesn't look up.\n")
                            : (zh
                                ? "互助会开会。罗会长站在最前面，把轮班册翻到最后一页。举手的人比你想的多。\n会章改了：愿走者，教会了接班人，就可以走。\n蓝箬在修订本上按了手印。罗会长看着她按完，把轮班册上她的名字划到了另一栏，什么也没说，转身去给二号泵加油。\n"
                                : "The mutual-aid meeting. Chairman Luo stands at the front and turns the shift book to its last page. More hands go up than you expected.\nThe charter changes: anyone who wants to leave may go, once they have taught someone to take their place.\nLan Ruo presses her thumbprint onto the amended copy. Luo watches her do it, moves her name to another column of the shift book without a word, and goes off to oil Pump Two.\n");
                    body.text = ending + (zh
                        ? "你的名册上，白矶矿那一页多了一行字，是罗会长的笔迹。"
                        : "On your roster, the Baiji Mine page has one more line, in Chairman Luo's hand.");
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        private static string VisitScene(RC03IslandVisits visit, bool zh)
        {
            switch (visit)
            {
                case RC03IslandVisits.CanteenAndNightSchool:
                    return zh
                        ? "食堂的饭不多，分得很匀。夜校在一间漏风的棚子里上课，黑板是一块刷了墨的木板，粉笔是石灰块。\n罗会长在夜校算完账，指着桌上的淡水配给表。表上一格一格画着水桶，有的涂满，有的只涂了一半。\n罗会长：“走的人带走手艺，留下的人带着窟窿。我不是铁石心肠，可岛上百十口人靠二号淡水泵活命，账得算平。”"
                        : "The canteen food is thin, but shared out evenly. Night school meets in a drafty shed; the blackboard is a plank brushed with ink, the chalk a lump of lime.\nWhen Chairman Luo finishes the evening's sums, he points to the fresh-water ration chart on the table. It is drawn as rows of buckets, some filled in, some only half.\nChairman Luo: \"Whoever leaves takes their skill with them, and whoever stays is left with the hole. I'm not made of stone. But a hundred-odd people on this island live off Pump Two, and the books have to balance.\"";
                case RC03IslandVisits.PumpRoomTwoAndLanRuo:
                    return zh
                        ? "二号泵房很闷，水声在铁管里咕噜咕噜地响。一个年轻的晏国女工正拿着扳手检修水阀，袖子挽到胳膊肘，脸上蹭了一道油。她叫蓝箬。\n她的工具箱上压着一张寻人字条，已经被翻得起了毛边。她的父亲在你的名册里写着“下落待查”。\n两个老矿工端着热汤走进来，笑着放在她手边。\n老矿工：“小箬，趁热喝！咱们都说好了，先把今年冬天的水路顶过去！”\n蓝箬张了张嘴，话到嘴边又咽了回去。\n蓝箬：“谢谢叔。”\n她把字条往工具箱底下塞了塞，端起汤喝了一口。汤很烫，她喝得很快。"
                        : "Pump Room Two is stuffy, water gurgling in the iron pipes. A young Yan woman is overhauling a valve with a wrench, sleeves rolled to the elbow, a streak of grease on her cheek. Her name is Lan Ruo.\nOn her toolbox lies a missing-person note, worn soft at the edges. Her father is on your roster: whereabouts unknown.\nTwo old miners come in with bowls of hot soup and set them by her hand, smiling.\nOld miner: \"Drink it while it's hot, Ruo! We've all agreed: first we get the water through this winter!\"\nLan Ruo opens her mouth, then swallows whatever she meant to say.\nLan Ruo: \"Thank you, uncles.\"\nShe tucks the note further under the toolbox and drinks. The soup is scalding, and she drinks it fast.";
                default:
                    return zh
                        ? "晚上，你借来互助会的章程，就着夜校窗口漏出来的灯光翻。最后一页按满了红手印。\n会章写着：愿走者，须留一年工，并把手艺教给接班人。没有人强迫她。可她是岛上唯一会修二号泵的人，二号泵直接供给半个岛。\n蓝箬从夜校里出来，看见你，在台阶上坐下。你问她，想去找父亲，为什么不跟罗会长直说。\n蓝箬：“如果他们拿锁锁着我，我早就跑了。可他们把最好的饭留给我，会章也是当初大家一起举手定的。”\n她把扳手在手心里转了一圈。\n蓝箬：“大家说得都对，所以我一句话也说不出口。”\n台阶底下，罗会长不知道什么时候站在那儿，手里还拿着那本轮班册。\n罗会长：“我知道这闺女想找她爹。可二号泵脾气怪，岛上没人接得上手。她今天上船，后天病房里的老人就没淡水喝。你要我怎么松这个口？”\n他们两个，一个坐在台阶上，一个站在台阶下，谁也没看谁。"
                        : "That night you borrow the mutual-aid charter and read it by the light from the night-school window. The last page is covered in red thumbprints.\nThe charter says: whoever wishes to leave must work one more year and teach their trade to a successor. Nobody is forcing her. But she is the only one on the island who can fix Pump Two, and Pump Two feeds half the island.\nLan Ruo comes out of night school, sees you, and sits on the steps. You ask why, if she wants to go find her father, she doesn't just tell Luo.\nLan Ruo: \"If they'd locked me up, I'd have run long ago. But they save me the best food, and everyone raised their hand for that charter together.\"\nShe turns the wrench over in her palm.\nLan Ruo: \"Everyone is right. That's why I can't say a word.\"\nChairman Luo is standing at the foot of the steps; who knows how long he has been there. The shift book is still in his hand.\nChairman Luo: \"I know the girl wants to find her father. But Pump Two has a temper, and nobody else here can handle it. If she boards a ship today, the old folks in the sickroom have no water the day after. How am I supposed to give way on that?\"\nOne sits on the step, one stands below it, and neither looks at the other.";
            }
        }

        private string StepScene(int step, bool worked, bool zh)
        {
            switch (step)
            {
                case 0:
                    if (!worked)
                        return zh
                            ? "你们拿图和二号泵一处一处核对。到第三个阀门就对不上了：这张图画的不是这一型的泵。\n蓝箬：“这图不对。得另找。”"
                            : "You check the diagram against Pump Two piece by piece. By the third valve it stops matching: this drawing is of a different pump.\nLan Ruo: \"This isn't it. We need another.\"";
                    return session.CarriedM07PumpDiagramCopy
                        ? (zh
                            ? "二号泵房里，你把修泵图副本摊在泵台上，边角还有沈砾的铅笔记号。\n你们拿图和二号泵一处一处核对：管路、阀门、那颗总也拧不紧的螺母，都对得上。"
                            : "In the pump room you spread the diagram copy on the pump stand, Shen Li's pencil marks in the margins.\nYou check it against Pump Two piece by piece: the pipes, the valves, the nut that never quite tightens. Everything matches.")
                        : (zh
                            ? "蓝箬从工具箱最底层抽出一张旧修泵图，纸都黄了。\n你们拿图和二号泵一处一处核对：管路、阀门、那颗总也拧不紧的螺母，都对得上。"
                            : "From the very bottom of her toolbox Lan Ruo pulls an old pump diagram, the paper gone yellow.\nYou check it against Pump Two piece by piece: the pipes, the valves, the nut that never quite tightens. Everything matches.");
                case 1:
                    return worked
                        ? (zh
                            ? "那一周，泵房里天天挤着人。周末，三个学徒各自把二号泵拆开又装上，水照样往外流。\n罗会长：“改了会章，她就能排下一班船候着。舱位另核，有空舱才走。”"
                            : "By the end of the week, three apprentices can each strip and rebuild Pump Two.\nChairman Luo: \"Change the charter and she can join the queue for the next boat; a berth is confirmed separately.\"")
                        : (zh
                            ? "泵房里来了两个人，看了半天，都摇着头走了。\n罗会长：“没人接得上手，会章就改不了。”"
                            : "Two people come to the pump room, watch for a long while, and leave shaking their heads.\nChairman Luo: \"If nobody can take over, the charter can't change.\"");
                default:
                    return worked
                        ? (zh
                            ? "你把留一年的话讲给她听：你替她寄信，查她父亲的下落；泵还是她管，她要再等一年。\n蓝箬看了很久的海，点了头。\n蓝箬：“一年。你答应的，别忘了。”"
                            : "You tell her what staying a year would mean: you send her letters and search for her father; the pump stays hers, and she waits one more year.\nLan Ruo looks at the sea for a long time, then nods.\nLan Ruo: \"One year. You promised. Don't forget.\"")
                        : (zh
                            ? "你把留一年的话讲给她听：你替她寄信，查她父亲的下落；泵还是她管，她要再等一年。\n蓝箬攥紧了扳手。\n蓝箬：“我等不了一年。”"
                            : "You tell her what staying a year would mean: you send her letters and search for her father; the pump stays hers, and she waits one more year.\nLan Ruo's grip tightens on the wrench.\nLan Ruo: \"I can't wait a year.\"");
            }
        }

        private static void Show(Button button, Text label, string text, bool interactable)
        {
            label.text = text;
            button.gameObject.SetActive(true);
            button.interactable = interactable;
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
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i].gameObject.activeSelf && topButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, topButtons[i]);
                    return;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                if (bottomButtons[i].gameObject.activeSelf && bottomButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, bottomButtons[i]);
                    return;
                }
            }
        }

        private void HandleTopClick(int index)
        {
            if (disposed || IsDestroyedExternally() || submitting || index < 0 || index >= 3)
                return;
            if (!topButtons[index].IsActive() || !topButtons[index].IsInteractable())
                return;

            if (session.Stage == RC03Stage.IslandInvestigation)
            {
                RC03IslandVisits visit = index == 0
                    ? RC03IslandVisits.CanteenAndNightSchool
                    : index == 1
                        ? RC03IslandVisits.PumpRoomTwoAndLanRuo
                        : RC03IslandVisits.MutualAidCharterAndTalks;
                if (session.TryCompleteVisit(visit))
                {
                    lastVisit = visit;
                    Refresh();
                }
                return;
            }

            if (session.Stage == RC03Stage.ResolutionDecision)
            {
                bool worked = false;
                if (index == 0) worked = session.TryVerifyPumpDiagram(diagramMatchedAtPumpTwo());
                else if (index == 1) worked = session.TrySecureSuccessorTraining(successorTrainingConfirmed());
                else if (index == 2) worked = session.TryRecordLanRuoStayDecision(lanRuoWillingToStayOneYear());
                lastStep = index;
                lastStepWorked = worked;
                Refresh();
            }
        }

        private void HandleBottomClick(int index)
        {
            if (disposed || IsDestroyedExternally() || submitting || index < 0 || index >= 3)
                return;
            if (session.Stage != RC03Stage.ResolutionDecision ||
                !bottomButtons[index].IsActive() ||
                !bottomButtons[index].IsInteractable())
                return;

            var resolution = (RC03Resolution)(index + 1);
            if (!session.CanSettle(resolution)) return;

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
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i] == null || topLabels[i] == null ||
                    bottomButtons[i] == null || bottomLabels[i] == null)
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
            for (int i = 0; i < 3; i++)
            {
                if (topButtons[i] != null) topButtons[i].onClick.RemoveAllListeners();
                if (bottomButtons[i] != null) bottomButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
