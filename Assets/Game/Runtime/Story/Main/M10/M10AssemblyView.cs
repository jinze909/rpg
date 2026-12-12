using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M10 ("镜湾会盟").
    /// Steps through the third world notice ("桥在我在"), three-record spelling
    /// reconciliation (re-queueable without soft-lock), battle-report copy
    /// verification before Han Qiao's ledger choice, supply contract signing,
    /// and the Huilan Pass bell-tower seizure turn with ZH/EN localization.
    /// </summary>
    public sealed class M10AssemblyView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly M10AssemblySession session;
        private readonly Func<bool> threeRecordsMatched;
        private readonly Func<bool> carriesM02BattleReport;
        private readonly Func<bool> rc02LeverageWeakened;
        private readonly Func<bool> rc05NeedsSupplyContract;
        private Action onCommitRequested;
        private bool submitting;
        private bool commitNotConfirmed;
        private bool portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private Text nextLabel;

        public M10AssemblySession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the assembly's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button ObserveNoticeButton => choiceButtons[0];
        public Button ReconcileRecordsButton => choiceButtons[0];
        public Button PresentM02CopyButton => choiceButtons[0];
        public Button RetrieveArchiveCopyButton => choiceButtons[1];
        public Button PublishDraftButton => choiceButtons[0];
        public Button TradeForConcessionsButton => choiceButtons[1];
        public Button KeepConfidentialButton => choiceButtons[2];
        public Button SignFullCoverageButton => choiceButtons[0];
        public Button RecordPartialGapButton => choiceButtons[1];
        public Button HearBellTowerReportButton => choiceButtons[0];
        public Button ConfirmAssemblyButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M10AssemblyView(
            Transform parent,
            M10AssemblySession session,
            Func<bool> threeRecordsMatched,
            Func<bool> carriesM02BattleReport,
            Func<bool> rc02LeverageWeakened,
            Func<bool> rc05NeedsSupplyContract,
            Action onCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.threeRecordsMatched = threeRecordsMatched ??
                throw new ArgumentNullException(nameof(threeRecordsMatched));
            this.carriesM02BattleReport = carriesM02BattleReport ??
                throw new ArgumentNullException(nameof(carriesM02BattleReport));
            this.rc02LeverageWeakened = rc02LeverageWeakened ??
                throw new ArgumentNullException(nameof(rc02LeverageWeakened));
            this.rc05NeedsSupplyContract = rc05NeedsSupplyContract ??
                throw new ArgumentNullException(nameof(rc05NeedsSupplyContract));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M10 assembly canvas", 150).gameObject;

            var holder = new GameObject("M10 assembly bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M10 assembly border",
                new Vector2(904f, 256f), new Color(0.66f, 0.58f, 0.43f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M10 assembly backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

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
                    panel, "M10 assembly choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The assembly is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Yi Lei", "伊蕾", "Han Qiao", "韩峤", "Sailor", "跑船的人");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            // Keep the original 88px reading area and reserve the extra
            // 32px below it for the next-page control, above the choices.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);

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

            float height = portrait ? 760f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 390f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 332f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 144f : 22f, 842f, portrait ? 296f : 120f);
            SetType(body, portrait ? 29 : 15);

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

            switch (session.Phase)
            {
                case M10AssemblyPhase.NoticeAndArrival:
                    heading.text = zh ? "北上镜湾" : "NORTH TO JINGWAN";
                    body.text = zh
                        ? "清晨。东岸接驳船往北走，船头劈开海面。你站在船舷边，渡口那张告示上的四个字还在眼前：桥在我在。落款，陆钧。\n镜湾的泊位已经看得见了，一排一排的桅杆，比临潮的密得多。"
                        : "Morning. The east-shore ferry heads north, its bow splitting the sea. You stand at the rail, the words from the ferry notice still before your eyes: While the bridge stands, so do I. Signed, Lu Jun.\nJingwan's berths come into view, row after row of masts, packed far tighter than Linchao's.";
                    ShowChoice(0, zh ? "在镜湾靠岸，去会盟" : "Land at Jingwan for the assembly");
                    FocusFirstInteractable();
                    break;

                case M10AssemblyPhase.ThreeRecordReconciliation:
                    heading.text = zh ? "镜湾商会 · 一个人的名字" : "JINGWAN HALL · ONE NAME";
                    body.text = session.HadReconciliationDelay
                        ? (zh
                            ? "对到一半，一位矿工指着一个字摇了摇头：音译走了样，你们对错了人。\n伊蕾没有划掉那一行，只把它挪回队尾。\n伊蕾：“补上证据，再排一次。不急，人还在这儿。”\n你们把东岸的接应名单、那一夜的登船簿和本人的口供，重新摊开。"
                            : "Halfway down, one of the miners taps a character and shakes his head: the transliteration drifted, and you matched the wrong person.\nYi Lei doesn't strike the line. She moves it to the back of the queue.\nYi Lei: \"Bring the evidence and we'll go again. No hurry. The person is still here.\"\nYou spread out the east-shore list, that night's boarding log and the person's own testimony once more.")
                        : (zh
                            ? "白天。镜湾商会大厅摆着三张长桌，同一批人有三种叫法：矿主的人递来债工名单，伊蕾摊开核验簿，\n陆钧的人举着一面旧军旗，说这些人是第三旅的。\n伊蕾翻到一份公文的最后一页，停住了。\n伊蕾：“这份文件要求我证明他活着，附件是他的死亡证明。”\n登记台前，有人被拦了下来：晏文的音译和瑟兰的拼写对不上，同一批人被当成了两批。\n伊蕾没有马上盖印。她找来三位识字的矿工，搬来几张凳子。\n伊蕾：“我不能把没写下来的事当成发生过。但我可以替你把它写下来。”"
                            : "Day. Three long tables stand in the Jingwan merchants' hall, and the same people go by three names: the mine owner's man hands over a list of bonded debtors, Yi Lei opens her verification book, and Lu Jun's men raise an old army banner and call them the Third Brigade.\nYi Lei turns to the last page of a petition and stops.\nYi Lei: \"This document asks me to prove he is alive. The attachment is his death certificate.\"\nAt the registry desk, someone is turned back: the Yan transliteration and the Seran spelling don't match, and one group of people has become two.\nYi Lei doesn't stamp anything yet. She fetches three miners who can read and pulls up a few stools.\nYi Lei: \"I can't treat what was never written down as if it happened. But I can write it down for you.\"");
                    ShowChoice(0, zh ? "一个字一个字对，请伊蕾落印" : "Match the names for Yi Lei's seal");
                    FocusFirstInteractable();
                    break;

                case M10AssemblyPhase.HanQiaoConfrontation:
                    heading.text = zh ? "会盟厅后廊" : "THE BACK CORRIDOR";
                    if (!session.BattleReportSource.HasValue)
                    {
                        bool carriesCopy = carriesM02BattleReport();
                        body.text = (zh
                            ? "傍晚。会盟厅后廊没有别人。韩峤站在柱子旁边，像是在等你，又像只是在那儿站着。\n"
                            : "Evening. Nobody else is in the back corridor of the assembly hall. Han Qiao stands by a pillar, as if waiting for you, or as if he simply happens to be there.\n") +
                            (carriesCopy
                                ? (zh
                                    ? "你怀里揣着在临潮库房里找到的那份战报底稿副本：署名的，涂改过的。"
                                    : "Inside your coat is the copy of the battle report you found in the Linchao archive: signed, and altered.")
                                : (zh
                                    ? "你手里没有那份底稿，只有白水渡桥桩上的断缆，和碑上那句“敌军火攻”。"
                                    : "You don't have the report itself. You have the cut cable on the Whitewater pilings, and the words \"enemy fire attack\" carved on the memorial."));
                        if (carriesCopy)
                            ShowChoice(0, zh ? "把底稿摆到他面前" : "Lay the copy in front of him");
                        ShowChoice(1, zh ? "拿断缆问他，让他取出底稿" : "Press him with the cut cable");
                    }
                    else
                    {
                        string leverageNote = rc02LeverageWeakened()
                            ? (zh ? "大厅里，矿主的人还在拿那个借来的名字做文章：伊蕾给它签过临时通行，他们就说整套核验都靠不住。你手里的牌少了一张。\n"
                                  : "Back in the hall, the mine owner's men are still making noise about the borrowed name: Yi Lei signed it a temporary pass, so now they say the whole verification can't be trusted. You hold one card fewer.\n")
                            : string.Empty;
                        string copyLine = session.BattleReportSource == M10BattleReportSource.RetrievedFromHanArchive
                            ? (zh ? "你说起白水渡的断缆，说起碑上的火攻。韩峤听完，叫随从去会盟备档里取来签署副本，亲手交到你手上。\n"
                                  : "You tell him about the cut cable at Whitewater, and the fire attack carved on the memorial. Han Qiao hears you out, sends an aide to the assembly archive, and puts the signed copy into your hands himself.\n")
                            : (zh ? "你把底稿副本摆在他面前。他看了一眼，没有伸手去拿。\n"
                                  : "You set the copy of the report in front of him. He glances at it and doesn't reach for it.\n");
                        body.text = leverageNote + copyLine + (zh
                            ? "然后你问起另一件事：他那本赎俘账册的最后一页，你的名字被墨涂掉过三次。\n韩峤：“你要骂我，我坐着听。你要我把字改回来，那是另一笔账，我得先知道谁来付。”\n他没有否认。署名的时候，他知道桥那头还有人；可那时的规矩是，被俘的人家里拿不到抚恤，战死的人家里才能拿钱活下去。他也知道，一旦更正，抚恤要追缴，碑要重刻。\n停战以后的八年，他借商船私下赎回了四十一个人。\n韩峤：“账册的最后一页，是还在谈的名字。你那一行，我划过三次。每一回都是矿营把赎价抬高了，我先拿钱去换了重伤的人。”\n廊外的天暗下来了。他站在那里，等你决定。"
                            : "Then you ask about something else: on the last page of his ransom ledger, your name has been inked out three times.\nHan Qiao: \"If you want to curse me, I'll sit and listen. If you want me to change the words back, that's a different account, and I need to know who pays it.\"\nHe doesn't deny it. When he signed, he knew there were still men on the far side of the bridge; but back then a prisoner's family got no pension, and only the families of the dead got money to live on. He knows, too, that a correction means clawing back pensions and recarving the memorial.\nIn the eight years since the ceasefire, he has quietly bought back forty-one people on merchant ships.\nHan Qiao: \"The last page holds the names still under negotiation. I struck your line three times. Each time the camp raised the price, and I spent the money on the badly wounded first.\"\nOutside the corridor the sky goes dark. He stands there, waiting for your decision.");
                        ShowChoice(0, zh
                            ? RpgChoiceConsequences.Label("公开底稿", "他丢官，碑要重刻", true)
                            : RpgChoiceConsequences.Label("Publish it", "he loses his post", false));
                        ShowChoice(1, zh ? "不公开，换他认活人、划泊位" : "Trade it for berths and his word");
                        ShowChoice(2, zh
                            ? RpgChoiceConsequences.Label("替他保密", "欠姜婶一个说法", true)
                            : RpgChoiceConsequences.Label("Keep it secret", "owe Aunt Jiang", false));
                    }
                    FocusFirstInteractable();
                    break;

                case M10AssemblyPhase.SupplyContractTable:
                    heading.text = zh ? "商会大厅 · 供给合同" : "THE SUPPLY CONTRACT";
                    string rc05Note = rc05NeedsSupplyContract()
                        ? (zh ? "\n山上第三班的家属，原先靠私粮过日子。第三班赦免了，他们那一份粮也得写进这份合同。"
                              : "\nThe Third Squad's families in the hills used to live on private grain. Now that the squad is pardoned, their share has to be written into this contract too.")
                        : string.Empty;
                    body.text = (zh
                        ? "夜。鲁斯在赤盐账房里问过的那个问题，又被摆上了桌：明年谁给留下的人付粮？\n你把转运名册摊开，一行一行分开算：已经到岸的家庭，在岛上等船的人，自己愿意留下的居民。粮要送到他们各自真正住的地方去。\n赤盐那一夜欠下的账，也一笔一笔摆了出来。\n出粮的商行，跑粮的航次，每个接收点由谁签收，都得写在纸上。"
                        : "Night. The question Rus asked in his counting house at Red Salt is back on the table: next year, who pays for the grain of the people left behind?\nYou spread out the transfer roster and work it line by line: families already ashore, people on the island still waiting for a ship, residents who chose to stay. The grain has to reach wherever each of them actually lives.\nThe debts from that night at Red Salt are laid out too, one by one.\nWhich house supplies the grain, which sailings carry it, who signs for it at every stop: all of it has to be on paper.") + rc05Note;
                    ShowChoice(0, zh ? "签下合同：粮、船、收粮人" : "Sign it: grain, ships, receivers");
                    ShowChoice(1, zh ? "只签够得着的，缺口带回去筹" : "Sign what's covered; carry the gap");
                    FocusFirstInteractable();
                    break;

                case M10AssemblyPhase.BellTowerTurn:
                    heading.text = zh ? "回澜关来的消息" : "WORD FROM HUILAN PASS";
                    if (!session.BellTowerSeizureHeard)
                    {
                        body.text = zh
                            ? "就在合同墨迹未干的时候，一个跑船的人冲进了大厅。\n他满头是汗，扶着门框，话还没出口，先喘了半天。"
                            : "The ink on the contract is still wet when a sailor bursts into the hall.\nHe is drenched in sweat, clutching the door frame, gasping for breath before he can get a word out.";
                        ShowChoice(0, zh ? "“慢慢说，出什么事了？”" : "\"Slow down. What happened?\"");
                        FocusFirstInteractable();
                    }
                    else
                    {
                        body.text = commitNotConfirmed
                            ? (zh ? "伊蕾把印章放回盒子里：靠岸记录刚刚变了，三份记录又对不上。会盟暂未确认入册；你方才的选择都还在。"
                                  : "Yi Lei puts the seal back in its box: the arrival records have just changed, and the three lists no longer agree. The assembly is not yet confirmed; your choices are all still here.")
                            : (zh ? "跑船的人：“另一队核过名的赤盐移交船，沿着东岸往北走，在回澜关补给、换船的时候……陆钧借‘护送’的名义，接管了钟楼！”\n船，船上的人，连同在码头上接人的家属，全被扣下了。后面又来了消息：关里已经在照着旧军名册编队。\n大厅里没有人说话。\n你们这一班的人已经在镜湾登了记，船靠在这边，没有被扣。回澜关的那些人，没有这么走运。"
                                  : "Sailor: \"Another convoy of verified Red Salt transfer ships went north up the east shore. While they were taking on supplies and changing ships at Huilan Pass... Lu Jun took the bell tower. Called it an 'escort'!\"\nThe ships, the people aboard, even the families waiting on the dock to meet them: all held. Then more word comes: inside the pass, they are already forming units from the old army rosters.\nNobody in the hall speaks.\nYour own people are registered in Jingwan; their ship is moored here, untouched. The people at Huilan Pass were not so lucky.");
                        string confirmLabel = commitNotConfirmed
                            ? (zh ? "重试确认会盟" : "Retry assembly confirmation")
                            : (zh ? "动身，去回澜关" : "Set out for Huilan Pass");
                        ShowChoice(0, confirmLabel, !submitting);
                        if (!submitting) FocusFirstInteractable();
                    }
                    break;

                case M10AssemblyPhase.Completed:
                    heading.text = zh ? "镜湾会盟" : "THE JINGWAN ASSEMBLY";
                    body.text = zh
                        ? "会盟的桌子还没撤，你已经往码头走了。"
                        : "The assembly tables are still standing, and you are already on your way to the docks.";
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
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
                if (choiceButtons[i].gameObject.activeSelf && choiceButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            // Effective UGUI locks include ancestor visibility and CanvasGroup interaction.
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case M10AssemblyPhase.NoticeAndArrival:
                    if (index == 0 && session.TryObserveWorldNoticeThree()) Refresh();
                    break;

                case M10AssemblyPhase.ThreeRecordReconciliation:
                    if (index == 0)
                    {
                        session.TryReconcileThreeRecords(threeRecordsMatched());
                        Refresh();
                    }
                    break;

                case M10AssemblyPhase.HanQiaoConfrontation:
                    if (!session.BattleReportSource.HasValue)
                    {
                        if (index == 0 && carriesM02BattleReport() &&
                            session.TrySecureBattleReportCopy(M10BattleReportSource.CarriedFromM02))
                            Refresh();
                        else if (index == 1 &&
                            session.TrySecureBattleReportCopy(M10BattleReportSource.RetrievedFromHanArchive))
                            Refresh();
                    }
                    else
                    {
                        var use = (M10HanLedgerUse)(index + 1);
                        if (session.TryDecideHanLedgerUse(use)) Refresh();
                    }
                    break;

                case M10AssemblyPhase.SupplyContractTable:
                    if (index == 0 && session.TrySignSupplyContract(M10SupplyContractStatus.SignedFullCoverage))
                        Refresh();
                    else if (index == 1 && session.TrySignSupplyContract(M10SupplyContractStatus.PartialGapToM13))
                        Refresh();
                    break;

                case M10AssemblyPhase.BellTowerTurn:
                    if (!session.BellTowerSeizureHeard)
                    {
                        if (index == 0 && session.TryReceiveBellTowerSeizureReport()) Refresh();
                    }
                    else if (index == 0 && !submitting)
                    {
                        submitting = true;
                        Refresh();
                        try
                        {
                            onCommitRequested?.Invoke();
                            if (session.IsCompleted)
                                onCommitRequested = null;
                        }
                        finally
                        {
                            submitting = false;
                            commitNotConfirmed = !session.IsCompleted;
                            if (!disposed) Refresh();
                        }
                    }
                    break;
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
                panelBacking == null || heading == null || body == null ||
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
            onCommitRequested = null;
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
