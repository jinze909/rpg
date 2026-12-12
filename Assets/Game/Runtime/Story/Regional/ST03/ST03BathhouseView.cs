using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-03 ("第三声钟").
    /// Drives inspecting the three closed-bathhouse clues, interviewing Wu Su
    /// and care-home residents, clearing the safe route &amp; return timetable,
    /// completing trial reopening &amp; transport budget reconciliation, and
    /// committing one permanent operating plan with ZH/EN localization.
    /// </summary>
    public sealed class ST03BathhouseView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly ST03BathhouseSession session;
        private readonly Func<bool> careHomeInterviewReady;
        private readonly Func<bool> safeRouteReady;
        private readonly Func<bool> trialNightReady;
        private readonly Func<bool> transportBudgetReady;
        private Action onCommitRequested;
        private int clickedClueMask;
        // Presentation only: the clue just looked at, shown as the next page.
        private ST03BathhouseClue? lastClue;
        private ST03BathhouseChoice? pendingChoice;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;

        public ST03BathhouseSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button BoilerClueButton => choiceButtons[0];
        public Button LockersClueButton => choiceButtons[1];
        public Button LettersClueButton => choiceButtons[2];
        public Button InterviewWuSuButton => choiceButtons[0];
        public Button MakeSafeRouteButton => choiceButtons[0];
        public Button CompleteTrialNightButton => choiceButtons[0];
        public Button ReconcileBudgetButton => choiceButtons[0];
        public Button ReopenSubsidizedButton => choiceButtons[0];
        public Button ElderBackroomButton => choiceButtons[1];
        public Button SellAndRelocateButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST03BathhouseView(
            Transform parent,
            ST03BathhouseSession session,
            Func<bool> careHomeInterviewReady,
            Func<bool> safeRouteReady,
            Func<bool> trialNightReady,
            Func<bool> transportBudgetReady,
            Action onCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.careHomeInterviewReady = careHomeInterviewReady ??
                throw new ArgumentNullException(nameof(careHomeInterviewReady));
            this.safeRouteReady = safeRouteReady ??
                throw new ArgumentNullException(nameof(safeRouteReady));
            this.trialNightReady = trialNightReady ??
                throw new ArgumentNullException(nameof(trialNightReady));
            this.transportBudgetReady = transportBudgetReady ??
                throw new ArgumentNullException(nameof(transportBudgetReady));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST03 bathhouse canvas", 160).gameObject;

            var holder = new GameObject("ST03 bathhouse bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST03 bathhouse border",
                new Vector2(904f, 256f), new Color(0.54f, 0.60f, 0.58f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST03 bathhouse backing",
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
                    panel, "ST03 bathhouse choice " + i, positions[i],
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
            }, "He Di", "贺荻", "Wu Su", "伍肃", "Stoker", "炉工");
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
                Vector2 pos = portrait ? new Vector2(0f, -158f - 86f * i) : legacyPositions[i];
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
                case ST03BathhousePhase.InspectClosedBathhouse:
                    heading.text = zh ? "钟岭 · 关了半年的澡堂" : "ZHONGLING — THE CLOSED BATHHOUSE";
                    body.text = lastClue.HasValue
                        ? ClueFinding(lastClue.Value, zh)
                        : zh
                            ? "门板上落了一层灰，门环锈得发红。年轻的澡堂老板贺荻站在门口，手里捏着一张发黄的字条，纸边印着一道淡淡的红线。那是已故师傅何湛用的纸。\n" +
                              "字条上写着：第三声钟，再开一次门。这样的字条，她已经收了三封，一封都没回。\n" +
                              "你问她知不知道是谁写的。\n" +
                              "贺荻（低声）：“我看得出是谁写的，只是不想认。”\n" +
                              "她把字条折起来，又打开，又折起来。你陪她推开了旧浴堂的门。"
                            : "Dust lies on the door boards and the knocker has rusted red. He Di, the young owner, stands at the door holding a yellowed note. A faint red line runs along its edge: the paper her late master He Zhan always used.\n" +
                              "It reads: At the third bell, open the door once more. She has had three of these notes now and answered none.\n" +
                              "You ask whether she knows who wrote it.\n" +
                              "He Di (quietly): \"I can tell who wrote it. I just don't want to admit it.\"\n" +
                              "She folds the note, unfolds it, folds it again. You help her push the old bathhouse door open.";
                    ShowChoice(0, zh ? "看看漏水的锅炉" : "Check the leaking boiler",
                        (clickedClueMask & 1) == 0);
                    ShowChoice(1, zh ? "拉开旧衣柜" : "Open the old lockers",
                        (clickedClueMask & 2) == 0);
                    ShowChoice(2, zh ? "把三封字条摊在柜台上" : "Lay the three notes side by side",
                        (clickedClueMask & 4) == 0);
                    FocusFirstInteractable();
                    break;

                case ST03BathhousePhase.MeetResidentsAtCareHome:
                    heading.text = zh ? "钟岭 · 旧账上的名字" : "ZHONGLING — A NAME IN THE OLD LEDGER";
                    body.text = (lastClue.HasValue ? ClueFinding(lastClue.Value, zh) + "\n" : string.Empty) + (zh
                        ? "伍肃住在钟岭半山的疗养院。贺荻合上旧账，看了你一眼。她没说要去，也没说不去。"
                        : "Wu Su lives at the care home halfway up Zhongling. He Di closes the old ledger and looks at you. She doesn't say she'll go. She doesn't say she won't.");
                    ShowChoice(0, zh ? "陪贺荻上山找伍肃" : "Walk up the hill with He Di");
                    FocusFirstInteractable();
                    break;

                case ST03BathhousePhase.RepairRouteAndTransport:
                    heading.text = zh ? "钟岭半山 · 疗养院" : "ZHONGLING — THE CARE HOME";
                    body.text = zh
                        ? "疗养院的院子里晒着被子，几个老人坐在廊下晒太阳。伍肃坐在靠窗的桌前，面前一把算盘，桌角堆着一摞包装漂亮的点心盒子，没有拆。\n" +
                          "原来何湛活着的时候，让住客在镇上收工的第三声钟以后下山洗澡，老人们就帮他补衣服、做账。贺荻接手以后怕亏本，又不好意思跟老人们收钱，干脆关了店，改成每月送礼物上山。\n" +
                          "伍肃把算盘搁在桌上，看着贺荻。\n" +
                          "伍肃：“我拿老何的旧纸写字条，不是装死人骗你。”\n" +
                          "伍肃：“我是想出门，想继续替别人算账。我讨厌被安排在床边领礼物。”\n" +
                          "他把那摞点心盒子往旁边推了推。也有老人摇头，说年纪大了，下山太累，宁愿就在院里洗。贺荻站在那里，脸红一阵白一阵。"
                        : "Quilts are airing in the care-home yard and a few old people sit sunning themselves under the eaves. Wu Su sits at a table by the window with an abacus in front of him and a stack of prettily wrapped pastry boxes at the corner, unopened.\n" +
                          "While He Zhan was alive, the residents came down after the town's third bell to bathe, and in return they mended his linen and kept his books. When He Di took over she was afraid of losing money and too embarrassed to charge the old folk, so she closed the doors and started sending gifts up the hill each month instead.\n" +
                          "Wu Su sets the abacus down and looks at He Di.\n" +
                          "Wu Su: \"I wrote on old He's paper, but I wasn't playing a dead man to fool you.\"\n" +
                          "Wu Su: \"I want to get out. I want to keep doing other people's accounts. I hate being parked by a bed to collect presents.\"\n" +
                          "He pushes the pastry boxes aside. A few others shake their heads: at their age the walk down is too much, and they would rather bathe up here. He Di stands there, flushing red, then pale.";
                    ShowChoice(0, zh ? "陪愿意下山的人探路" : "Walk the path down with them");
                    FocusFirstInteractable();
                    break;

                case ST03BathhousePhase.TrialReopening:
                    if (!session.TrialCompleted)
                    {
                        heading.text = zh ? "下山路 · 第三声钟" : "THE PATH DOWN — THE THIRD BELL";
                        body.text = zh
                            ? "半道上，一副塌下来的木架横在路上，你和炉工一起把它抬开，又在拐弯处找了一块背风的石壁，让走累的人歇脚。\n" +
                              "走到半山，镇上的钟响了。一声，两声，三声。\n" +
                              "你们站住了。工人早就换了班次，还按旧时辰下山，洗完澡就赶不上回山的车。伍肃拄着拐看着山下，叹了一口气。\n" +
                              "老规矩照抄是不行的。你们把回山的车改到了晚一班。"
                            : "On the way down, a collapsed wooden rack lies across the path. You and the stoker heave it aside, and at a bend you find a sheltered rock face where tired walkers can rest.\n" +
                              "Halfway down the hill the town bell rings. Once, twice, three times.\n" +
                              "You all stop. The workers changed shifts long ago; come down at the old hour and the last cart back up leaves before you're out of the bath. Wu Su leans on his stick, looks down at the town and sighs.\n" +
                              "The old promise can't simply be copied. You get the return cart moved to a later run.";
                        ShowChoice(0, zh ? "第三声钟后，试开一晚" : "Open for one trial night");
                    }
                    else
                    {
                        heading.text = zh ? "旧浴堂 · 试开一晚" : "THE BATHHOUSE — TRIAL NIGHT";
                        body.text = zh
                            ? "试开那一晚，浴堂里乱成一团：排水沟堵了，水漫到门口；毛巾送错了；有个客人拿着一张旧澡票，非说是茶券，要换一壶茶。你挽起袖子掏排水沟，一趟一趟换毛巾，最后给那位客人倒了一壶茶。\n" +
                              "炉工守着锅炉，隔一会儿就去摸一摸那根漏水的管子。下山来的老人泡在池子里，谁也不说话，热气把脸蒸得通红。伍肃泡得最久，出来的时候手指头都起了皱。\n" +
                              "送走最后一拨客人，灯下摊开了账本。"
                            : "The trial night is chaos: the drain clogs and water runs out to the door, towels go to the wrong people, and one guest insists his old bath ticket is a tea voucher. You roll up your sleeves, dig out the drain, swap towels trip after trip, and in the end pour that guest a pot of tea.\n" +
                              "The stoker keeps watch on the boiler, reaching over every so often to feel the leaking pipe. The old folk who came down soak in the pool without a word, faces flushed in the steam. Wu Su soaks longest; his fingertips come out wrinkled.\n" +
                              "When the last guests are gone, the account book comes out under the lamp.";
                        ShowChoice(0, zh ? "坐下来一起对账" : "Sit down to the accounts");
                    }
                    FocusFirstInteractable();
                    break;

                case ST03BathhousePhase.CompareOperatingPlans:
                    heading.text = zh ? "旧浴堂 · 灯下对账" : "THE BATHHOUSE — ACCOUNTS BY LAMPLIGHT";
                    body.text = zh
                        ? "伍肃拨着算盘，拨着拨着，手停住了。他漏算了改点以后接送老人的车马钱。他没说什么，拿起笔，亲自把那一笔改了。\n" +
                          "贺荻（看着账本，轻声）：“伍叔，其实我一直不敢开门，是把跟你们‘收钱’当成了对师傅的背叛。”\n" +
                          "伍肃：“傻丫头，开门做生意不收钱，难道喝西北风去？把账算清楚，比关着门送点心强。”\n" +
                          "贺荻低下头，笑了，眼睛有点红。往后这间浴堂怎么开，得定下来了。"
                        : "Wu Su works the abacus, and partway through his hand stops. He forgot the cart fare for bringing the old folk down at the new hour. He says nothing, picks up the brush and corrects the entry himself.\n" +
                          "He Di (quietly): \"Uncle Wu, the truth is I didn't dare open. Taking your money felt like betraying my master.\"\n" +
                          "Wu Su: \"Silly girl. A business that won't charge lives on air? Keep the books straight. It beats shutting the doors and sending pastries.\"\n" +
                          "He Di lowers her head and smiles, eyes a little red. Now the bathhouse needs a way to stay open.";
                    ShowChoice(0, zh ? "照常营业，设补贴浴时" : "Reopen, with subsidized hours",
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.ReopenWithSubsidizedHours));
                    ShowChoice(1, zh ? "让老人自管洗衣铺后间" : "Let the elders run a back room",
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.ElderRunLaundryBackroom));
                    ShowChoice(2, zh ? "卖掉旧浴堂，浴具搬上山" : "Sell up; move the baths uphill",
                        !submitting && (!pendingChoice.HasValue ||
                            pendingChoice.Value == ST03BathhouseChoice.SellAndRelocateToCareHome));
                    if (!submitting) FocusFirstInteractable();
                    break;

                case ST03BathhousePhase.Completed:
                    heading.text = zh ? "钟岭 · 第三声钟" : "ZHONGLING — THE THIRD BELL";
                    ST03BathhouseChoice? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Choice : pendingChoice;
                    switch (settled)
                    {
                        case ST03BathhouseChoice.ElderRunLaundryBackroom:
                            body.text = zh
                                ? "老人们租下隔壁洗衣铺的后间，自己管起一间小浴舍，伍肃在那里帮着记账。贺荻收起旧浴堂，打算转做一门更合适自己的生意。\n" +
                                  "第三声钟照样响。来不来，由每个人自己决定。"
                                : "The old folk rent the back room of the laundry next door and run a small bathhouse of their own, with Wu Su keeping the books. He Di closes the old place and sets out to find a trade that suits her better.\n" +
                                  "The third bell still rings. Whether to come is up to each of them.";
                            break;
                        case ST03BathhouseChoice.SellAndRelocateToCareHome:
                            body.text = zh
                                ? "旧浴堂卖了。浴具和接送的安排都搬进了疗养院，旧浴堂真的没了。\n" +
                                  "第三声钟还会响，只是不再有人为它开那扇门。"
                                : "The bathhouse is sold. The tubs and the cart rounds move up to the care home; the old place is truly gone.\n" +
                                  "The third bell will still ring. No one will open that door for it now.";
                            break;
                        case ST03BathhouseChoice.ReopenWithSubsidizedHours:
                            body.text = zh
                                ? "补贴浴时的排期贴在门口，每周几、几点、几个名额，写得清清楚楚。伍肃坐上了柜台。\n" +
                                  "第三声钟照样响。来不来，由每个人自己决定。"
                                : "The subsidized hours go up on the door: which days, what time, how many places, all written plainly. Wu Su takes the seat behind the counter.\n" +
                                  "The third bell still rings. Whether to come is up to each of them.";
                            break;
                        default:
                            body.text = zh
                                ? "第三声钟照样响。来不来，由每个人自己决定。"
                                : "The third bell still rings. Whether to come is up to each of them.";
                            break;
                    }
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // What the player finds at the clue they have just looked at.
        private static string ClueFinding(ST03BathhouseClue clue, bool zh)
        {
            switch (clue)
            {
                case ST03BathhouseClue.LeakingBoilerAndUnpaidWorkers:
                    return zh
                        ? "里面很暗，一股潮气扑上来。炉工跟进来，指着墙角一根往下滴水的锅炉管子叹气。管子底下的地砖已经泡得发黑。\n" +
                          "炉工：“漏了半年了。工钱也欠着。”"
                        : "Inside it is dark, and damp air rolls over you. The stoker follows you in and sighs at a boiler pipe dripping in the corner. The floor tiles under it have soaked black.\n" +
                          "Stoker: \"Been leaking half a year. Wages are owed too.\"";
                case ST03BathhouseClue.OldLockersAndRepairs:
                    return zh
                        ? "旧衣柜还在。你拉开一扇柜门，里面放着一套修鞋的工具：锥子、麻线、一块磨得发亮的木楦。那是老熟客当年留下的，一直没人来取。"
                        : "The old lockers are still here. Behind one door you find a cobbler's kit: an awl, hemp thread, a wooden last worn to a shine. An old regular left it years ago, and no one has come for it.";
                default:
                    return zh
                        ? "你把三封字条并排摊在柜台上。前一封问的是：“柒个人下来，还坐得下吗？”那个“柒”字写得很怪，最后一笔拐了个弯。\n" +
                          "你翻开浴堂的旧账。当年记浴客人数的人，也是这样写“柒”的。账尾签着一个名字：伍肃，疗养院的退休账房。\n" +
                          "贺荻看着那个签名，没有说话。"
                        : "You lay the three notes side by side on the counter. The newest only repeats the line about the third bell; the one before it asks: \"If seven of us come down, is there still room?\" The character for seven is written oddly, its last stroke hooked.\n" +
                          "You open the bathhouse's old ledger. Whoever counted the bathers back then wrote that character the same way. The ledger is signed at the foot: Wu Su, the care home's retired bookkeeper.\n" +
                          "He Di looks at the signature and says nothing.";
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
                case ST03BathhousePhase.InspectClosedBathhouse:
                    var clue = (ST03BathhouseClue)(index + 1);
                    if (session.TryInspectClue(clue))
                    {
                        clickedClueMask |= (1 << index);
                        lastClue = clue;
                        Refresh();
                    }
                    break;

                case ST03BathhousePhase.MeetResidentsAtCareHome:
                    bool interviewOk = careHomeInterviewReady();
                    if (index == 0 && session.TryInterviewWuSu(interviewOk, interviewOk, interviewOk))
                        Refresh();
                    break;

                case ST03BathhousePhase.RepairRouteAndTransport:
                    bool routeOk = safeRouteReady();
                    if (index == 0 && session.TryMakeSafeRoute(routeOk, routeOk, routeOk))
                        Refresh();
                    break;

                case ST03BathhousePhase.TrialReopening:
                    if (!session.TrialCompleted)
                    {
                        bool trialOk = trialNightReady();
                        if (index == 0 && session.TryCompleteTrialNight(trialOk, trialOk, trialOk))
                            Refresh();
                    }
                    else if (index == 0 && session.TryReconcileTransportBudget(transportBudgetReady()))
                    {
                        Refresh();
                    }
                    break;

                case ST03BathhousePhase.CompareOperatingPlans:
                    if (submitting) return;
                    var choice = (ST03BathhouseChoice)(index + 1);
                    if (pendingChoice.HasValue && pendingChoice.Value != choice)
                        return;
                    if (!pendingChoice.HasValue)
                    {
                        if (!session.TryChoose(choice)) return;
                        pendingChoice = choice;
                    }

                    submitting = true;
                    Refresh();
                    try
                    {
                        onCommitRequested?.Invoke();
                        if (session.Phase == ST03BathhousePhase.Completed)
                            onCommitRequested = null;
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
