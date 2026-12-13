using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M12 ("一面旗帜不等于每个人").
    /// Drives Lu Jun's bell-tower confrontation (gating "You said that last time"
    /// on M03 prior confession), order-independent stakeholder statements (never
    /// summoning an absent Shen Li while keeping PublishTruth open), optional
    /// RC-01 Lin Su echo, and truth disclosure confirmation with ZH/EN support.
    /// </summary>
    public sealed class M12BridgeTruthView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool narrowViewport;
        private bool portraitDisclosure;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly Button linSuEchoButton;
        private readonly Text linSuEchoLabel;
        private readonly GameObject linSuRecallMarker;
        private static readonly Color PortraitRecallFill = new Color(0.09f, 0.27f, 0.29f, 1f);
        private readonly M12BridgeTruthSession session;
        private readonly Func<bool> m10HanExposedPublicly;
        private Action<M12TruthDisclosure> onDisclosureSubmitted;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        // Presentation only: whose words are on screen after a question.
        private M12StatementFlags lastStatement = M12StatementFlags.None;
        private bool lastWasLinSu;

        public M12BridgeTruthSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the bridge-truth scenes a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button SomeWantNoMoreWarButton => choiceButtons[0];
        public Button YouTookTheirRoadButton => choiceButtons[1];
        public Button YouSaidThatLastTimeButton => choiceButtons[2];
        public Button HearJiangShenButton => choiceButtons[0];
        public Button HearHanAndYiLeiButton => choiceButtons[1];
        public Button HearShenLiButton => choiceButtons[2];
        public Button LinSuEchoButton => linSuEchoButton;
        public Button PublishTruthButton => choiceButtons[0];
        public Button WillingKnowersButton => choiceButtons[1];
        public Button SealTruthButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M12BridgeTruthView(
            Transform parent,
            M12BridgeTruthSession session,
            Func<bool> m10HanExposedPublicly,
            Action<M12TruthDisclosure> onDisclosureSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.m10HanExposedPublicly = m10HanExposedPublicly ??
                throw new ArgumentNullException(nameof(m10HanExposedPublicly));
            this.onDisclosureSubmitted = onDisclosureSubmitted ??
                throw new ArgumentNullException(nameof(onDisclosureSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M12 bridge truth canvas", 154).gameObject;

            var holder = new GameObject("M12 bridge truth bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M12 bridge truth border",
                new Vector2(904f, 256f), new Color(0.64f, 0.52f, 0.40f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M12 bridge truth backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-110f, 102f), new Vector2(620f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            linSuEchoButton = RpgUiTheme.CreateButton(
                panel, "M12 lin su echo button", new Vector2(312f, 102f),
                new Vector2(218f, 28f), 14, out linSuEchoLabel);
            linSuEchoButton.onClick.AddListener(HandleLinSuEchoClick);
            linSuRecallMarker = new GameObject("M12 recall marker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            linSuRecallMarker.transform.SetParent(linSuEchoButton.transform, false);
            var markerRect = (RectTransform)linSuRecallMarker.transform;
            markerRect.anchorMin = new Vector2(0f, 0.26f);
            markerRect.anchorMax = new Vector2(0f, 0.74f);
            markerRect.offsetMin = new Vector2(14f, 0f);
            markerRect.offsetMax = new Vector2(23f, 0f);
            var markerInk = linSuRecallMarker.GetComponent<Image>();
            markerInk.color = new Color(0.49f, 0.78f, 0.73f, 1f);
            markerInk.raycastTarget = false;
            linSuRecallMarker.SetActive(false);

            // Match the larger story text size and use the space above the
            // choices rather than making the player read a tiny paragraph.
            body = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(0f, 29f), new Vector2(842f, 110f), ink);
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
                    panel, "M12 bridge truth choice " + i, positions[i],
                    new Vector2(272f, 38f), 15, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // Each confrontation is read a page at a time at the body's own
            // size (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Lu Jun", "陆钧", "Shen Li", "沈砾", "Aunt Jiang", "姜婶",
                "Han Qiao", "韩峤", "Yi Lei", "伊蕾", "Lin Su", "林素");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);
            pager.HoldChoices(linSuEchoButton);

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
            narrowViewport = aspect <= 0.60f;
            if (ApplyDisclosureLayout())
                pager.Sync();
        }

        private bool ApplyDisclosureLayout()
        {
            bool portrait = narrowViewport;
            if (portraitDisclosure == portrait) return false;
            portraitDisclosure = portrait;

            float addedHalf = portrait ? 6f : 0f;
            float height = portrait ? 800f + 2f * addedHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            Place(heading.rectTransform, portrait ? new Vector2(0f, 355f + addedHalf) : new Vector2(-110f, 102f),
                portrait ? new Vector2(842f, 54f) : new Vector2(620f, 28f));
            Place(body.rectTransform, portrait ? new Vector2(0f, 187f + addedHalf) : new Vector2(0f, 29f),
                portrait ? new Vector2(842f, 250f) : new Vector2(842f, 110f));
            SetType(heading, portrait ? 30 : 19);
            SetType(body, portrait ? 30 : 18);
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Place((RectTransform)choiceButtons[i].transform,
                    portrait ? new Vector2(0f, -24f - addedHalf - 90f * i) : new Vector2((i - 1) * 282f, -72f),
                    portrait ? new Vector2(842f, 80f) : new Vector2(272f, 38f));
                SetType(choiceLabels[i], portrait ? 30 : 15);
            }
            Place((RectTransform)linSuEchoButton.transform,
                portrait ? new Vector2(0f, -300f - addedHalf) : new Vector2(312f, 102f),
                portrait ? new Vector2(842f, 74f) : new Vector2(218f, 28f));
            SetType(linSuEchoLabel, portrait ? 30 : 14);
            // Hearing Lin Su is an optional return to conversation, not a
            // disclosure choice. The narrow layout separates it by shape as
            // well as colour, so this cue is not dependent on hue alone.
            linSuEchoButton.colors = RpgUiTheme.ButtonTint(
                portrait ? PortraitRecallFill : RpgUiTheme.DefaultButtonColor);
            if (linSuRecallMarker != null)
                linSuRecallMarker.SetActive(portrait);
            return true;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = label.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            ApplyDisclosureLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = linSuEchoLabel.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }
            linSuEchoButton.gameObject.SetActive(false);
            linSuEchoButton.interactable = false;

            switch (session.Phase)
            {
                case M12Phase.BellTowerConfrontation:
                    heading.text = zh ? "回澜关 · 钟楼下对质" : "HUILAN PASS · BELL TOWER CONFRONTATION";
                    body.text = zh
                        ? "回澜关。你递进去的约谈条换来了一次会面：陆侧的守军带你过了岗，收走你的通行签，只答应会面以后原路放你出去。\n钟楼的门开着。陆钧一个人站在台阶上，袖口的蓝布被风吹得贴在胳膊上。台阶底下没有卫兵。\n陆钧：“你一个人来的。”\n" +
                          (session.ShenLiParticipating
                              ? "你说：“沈砾在外面。”\n陆钧：“岗哨说她在外面守船。好，你听我把账念完。”\n"
                              : string.Empty) +
                          "他看了一眼头顶的铜钟。钟绳垂下来，末端磨得发亮。\n陆钧：“这钟，三下。你听见的时候，是不是也会数？”\n你说：“会。”\n陆钧：“我也会。十二年，我每次听见钟声都数。”\n他从怀里取出三样东西，一样一样摆在台阶上：一册名单，一叠船票，一张借据。名单的边角磨起了毛，船票用麻绳捆着，借据折过很多次。\n陆钧：“这是我救回来的四百一十二个人。这是我借的船，每一条。这是还欠着的钱。”\n你没有去碰他的名单。你从怀里抽出另一页纸，放在旁边：被他的副手收走船票的人，被征用的几条私人渔船。\n陆钧：“那是我下的命令。不是副手失控，是我的命令。”\n陆钧：“停战八年，赤盐还有人，白矶还有人。我没有一条船是干净的，没有一条路是干净的。我选了最快的那一条。”"
                        : "Huilan Pass. The note you sent in has bought you a meeting: the guards on Lu Jun's side walk you through the post, take your pass, and promise only to let you out the same way afterward.\nThe bell tower door stands open. Lu Jun is alone on the steps, the blue cloth at his cuff pressed flat against his arm by the wind. There are no guards at the foot of the steps.\nLu Jun: \"You came alone.\"\n" +
                          (session.ShenLiParticipating
                              ? "You say: \"Shen Li is outside.\"\nLu Jun: \"The sentries told me she's guarding the boat. Good. Then hear me out; I'll read you the whole account.\"\n"
                              : string.Empty) +
                          "He glances up at the bronze bell. The rope hangs down, its end worn shiny.\nLu Jun: \"This bell. Three strokes. When you hear it, do you count too?\"\nYou say: \"I do.\"\nLu Jun: \"So do I. Twelve years, and I count every time.\"\nHe takes three things from inside his coat and sets them on the step one by one: a roster, a bundle of tickets, an IOU. The roster's corners are frayed, the tickets tied with twine, the IOU folded many times over.\nLu Jun: \"These are the four hundred and twelve people I brought back. These are the ships I borrowed, every one. This is the money I still owe.\"\nYou don't touch his roster. You take out a page of your own and lay it beside his things: the people whose tickets his deputy confiscated, and the private fishing boats that were requisitioned.\nLu Jun: \"That was my order. Not my deputy running wild. My order.\"\nLu Jun: \"Eight years of ceasefire, and there are still people at Red Salt, still people at Baiji. I don't have one clean ship, or one clean road. I chose the fastest.\"";
                    ShowChoice(0, zh ? "「有人不想再打。」" : "'Some want no more war.'");
                    ShowChoice(1, zh ? "「你把别人的路收走了。」" : "'You took their road away.'");
                    if (session.M03PriorConfession)
                        ShowChoice(2, zh ? "「你上次也是这么说的。」" : "'You said that last time.'");
                    FocusFirstInteractable();
                    break;

                case M12Phase.StakeholderStatements:
                    heading.text = lastStatement == M12StatementFlags.None && !lastWasLinSu
                        ? (zh ? "回澜关 · 钟声之后" : "HUILAN PASS · AFTER THE BELL")
                        : (zh ? "关外 · 借来的渔棚" : "OUTSIDE THE PASS · A BORROWED SHED");
                    // After a question, show only that person's answer (a
                    // changed text would page the whole evening again).
                    body.text = lastWasLinSu
                        ? LinSuEcho(zh)
                        : lastStatement != M12StatementFlags.None
                            ? Statement(lastStatement, zh)
                            : LuJunAnswer(zh) + CampEvening(zh);

                    ShowChoice(0, JiangShenChoiceLabel(zh),
                        (session.StatementsHeard & M12StatementFlags.JiangShenHeard) == 0);
                    ShowChoice(1, HanAndYiLeiChoiceLabel(zh),
                        (session.StatementsHeard & M12StatementFlags.HanAndYiLeiHeard) == 0);
                    if (session.ShenLiParticipating)
                        ShowChoice(2, zh ? "“沈砾，你说。”" : "\"Shen Li, your turn.\"",
                            (session.StatementsHeard & M12StatementFlags.ShenLiHeard) == 0);

                    ShowLinSuChoice(zh);
                    FocusFirstInteractable();
                    break;

                case M12Phase.TruthDisclosureChoice:
                    heading.text = zh ? "渡口的真相" : "THE TRUTH OF THE CROSSING";
                    // Custody copy follows whether Yi Lei is verified present with authority.
                    bool hanExposed = m10HanExposedPublicly();
                    // The last stakeholder's words come first; then the room turns to you.
                    string lastWords = lastWasLinSu
                        ? LinSuEcho(zh) + "\n"
                        : lastStatement != M12StatementFlags.None
                            ? Statement(lastStatement, zh) + "\n"
                            : string.Empty;
                    body.text = lastWords + (zh
                        ? "灯芯爆了一下。所有人都看着你。\n" +
                          (hanExposed
                              ? "韩峤：“我签的那份战报，在镜湾已经公开了，撤不回来。今晚不管你选什么，都从那里算起。”\n"
                              : string.Empty) +
                          (session.M03SecrecyPromised
                              ? "你还记得海边的滩涂上，陆钧请你别告诉家属。你答应过他。公开或设愿知者名册，都是改变当初的承诺；封存暂时守住承诺，却不会解决家属的旧账。\n"
                              : string.Empty) +
                          "若公开，就公布已有的核实证词。家属要重新面对旧碑和抚恤账，陆钧的旧部要重新掂量他的命令。\n" +
                          (hanExposed
                              ? string.Empty
                              : "韩峤没有说话，只把账册往自己那边挪了挪。他知道，一旦公开，这把椅子就不是他的了。\n") +
                          (session.YiLeiPresentWithAuthority
                              ? "设名册，不强迫，也不隐瞒。把核实的副本和亲闻的证词交给伊蕾保管；愿意知道的家属可以查阅。多数人不会来；来的人，得自己扛。\n" +
                                "若封存，由伊蕾只收存未披露的材料，已经开始的抚恤核查照办。"
                              : "设名册，不强迫，也不隐瞒。先把核实的副本和亲闻的证词交给有权保管的监察方；移交办妥后，愿意知道的家属才能查阅。多数人不会来；来的人，得自己扛。\n" +
                                "若封存，由有权保管的人只收存未披露的材料，已经开始的抚恤核查照办。")
                        : "The lamp wick spits. Everyone is looking at you.\n" +
                          (hanExposed
                              ? "Han Qiao: \"The report I signed was made public at Jingwan. That cannot be revoked. Whatever you choose tonight starts from there.\"\n"
                              : string.Empty) +
                          (session.M03SecrecyPromised
                              ? "You remember the mudflats by the sea, where Lu Jun asked you not to tell the families. You gave him your word. Publishing or opening a ledger for those who ask would break that promise. Sealing keeps it for now, but leaves the families' old accounts unresolved.\n"
                              : string.Empty) +
                          "Publishing would make the verified testimony public. The families face the old memorial and the pension accounts again, and Lu Jun's old soldiers have to weigh his orders all over again.\n" +
                          (hanExposed
                              ? string.Empty
                              : "Han Qiao says nothing, only draws his ledger a little closer. He knows that once it goes public, his post goes with it.\n") +
                          (session.YiLeiPresentWithAuthority
                              ? "A ledger means no one forced, nothing hidden. Hand the verified copies and firsthand testimony to Yi Lei for safekeeping; families who ask can consult them. Most won't come. The ones who do will carry it alone.\n" +
                                "If you seal it, Yi Lei keeps only what has not been disclosed, and existing relief reviews continue."
                              : "A ledger means no one forced, nothing hidden. First hand the verified copies and firsthand testimony to a custodian with authority. Once the transfer is complete, families who ask can consult the verified copies. Most won't come. The ones who do will carry it alone.\n" +
                                "If you seal it, an authorized custodian keeps only what has not been disclosed, and existing relief reviews continue."));
                    ShowChoice(0, zh ? "公开已核实的材料" : "Publish verified evidence", !submitting);
                    ShowChoice(1, zh
                        ? RpgChoiceConsequences.Label("设愿知者名册", "交出副本", true)
                        : RpgChoiceConsequences.Label("Keep a ledger for those who ask", "hand over the copies", false),
                        !submitting);
                    ShowChoice(2, zh ? "封存未公开的材料" : "Seal undisclosed material", !submitting);
                    ShowLinSuChoice(zh);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case M12Phase.Completed:
                    heading.text = zh ? "天亮以前" : "BEFORE DAWN";
                    body.text = zh
                        ? "天亮以前，你把核实过的情报和这几天的接应记录收拢，捆成一包。关城里那些被收走船票的人还在等。"
                        : "Before dawn, you gather the verified intelligence and the past few days' relief records and tie them into one bundle. Inside the pass, the people whose tickets were taken are still waiting.";
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // What Lu Jun says to your answer at the foot of the bell tower.
        private string LuJunAnswer(bool zh)
        {
            string answer;
            if (!session.M03PriorConfession)
                answer = zh
                    ? "陆钧看着你，看了很久。他没有辩解，说起了另一件事，一件十二年来他没有对你说过的事。\n陆钧：“那天晚上我接到命令，第三旅不撤，三更断桥。”\n陆钧：“我没说，是因为我说了，防线天亮前就会散在黑里，一千一百人死在黑里。我没说，天亮以后还有人排队投降。我用他们的不知道，换了他们的命。”\n风从钟楼里穿过去，钟绳晃了一下。你想起那天夜里你在喊什么。你在喊谁带了多余的绳子。\n"
                    : "Lu Jun looks at you for a long time. He doesn't defend himself. Instead he tells you something else, something he has not told you in twelve years.\nLu Jun: \"That night I received an order: the Third Brigade does not withdraw. The bridge comes down at the third watch.\"\nLu Jun: \"I kept quiet because if I'd told them, the line would have scattered in the dark before dawn, and eleven hundred men would have died in the dark. Because I kept quiet, there were still men lining up to surrender after sunrise. I traded what they didn't know for their lives.\"\nWind moves through the bell tower, and the rope sways. You remember what you were shouting that night. You were shouting: who brought spare rope?\n";
            else if (session.LuReply == M12LuConfrontationReply.YouSaidThatLastTime)
                answer = zh
                    ? "陆钧沉默了一会儿。\n陆钧：“……是。上次也是这么说的。”\n"
                    : "Lu Jun is silent for a while.\nLu Jun: \"...Yes. That's what I said last time.\"\n";
            else
                answer = zh
                    ? "陆钧没有辩解，声音压得很低。\n陆钧：“我知道。这笔账记在我名下。”\n"
                    : "Lu Jun doesn't defend himself. His voice is low.\nLu Jun: \"I know. That debt is in my name.\"\n";
            return answer + (zh
                ? "陆钧：“桥这头一万四千，桥那头一千一百。我现在睡不着，还是会再数一遍。得数还是对的。”\n头顶的钟响了。不是三声，是报时。他抬头看着钟楼，嘴唇跟着在动。你发现自己也在数，跟他一样，一下，两下。\n钟停了。你们谁也没有再说话。守军把通行签还给你，领你原路出去。\n"
                : "Lu Jun: \"Fourteen thousand on this side of the bridge, eleven hundred on the other. When I can't sleep, I count it again. It still comes out right.\"\nOverhead, the bell starts to ring. Not three strokes: it is telling the hour. He looks up at the tower, his lips moving. You find you are counting too, just like him. One. Two.\nThe bell stops. Neither of you says anything more. A guard hands back your pass and walks you out the way you came.\n");
        }

        // The borrowed shed outside the pass: the three sides' troubles and your cards.
        private string CampEvening(bool zh)
        {
            return zh
                ? "关外的据点是一间借来的渔棚，桌上点着一盏灯。三方的难处一样一样摆上了桌面：港务署扩大军械检查，会误伤返乡的普通人，粮路也可能被切断；陆钧动武，能很快清掉押运的威胁，东岸却有了再动员的借口；" +
                  (session.YiLeiPresentWithAuthority ? "伊蕾能监督移交，却管不住所有的部队。" : "有权的监察方能监督移交，却管不住所有的部队。") +
                  "\n你把手上的材料一张一张摆成一排。有的地方空着，空着的就是没查到的。陆钧在钟楼下说的话，你也记下了。\n" +
                  SeenBridgeClues(true) +
                  (session.LinSuEligible ? "角落里，一个女人一直没有说话。她是林素。\n" : string.Empty) +
                  "渡口那一夜的真相，说，还是不说？桌边的人等着一个一个说出自己的主张。你先听谁都行。"
                : "The camp outside the pass is a borrowed fishing shed with a single lamp on the table. One by one, the three sides' troubles go on the table: if the harbor office widens its weapons searches, ordinary people heading home get caught in them, and the grain road may be cut; if Lu Jun uses force, the escort threat is cleared fast, but the east shore gets its excuse to mobilize again; " +
                  (session.YiLeiPresentWithAuthority ? "Yi Lei can oversee the handover, but cannot control every unit." : "An authorized supervisory body can oversee the handover, but cannot control every unit.") +
                  "\nYou lay out what you have, paper by paper, in a row. There are gaps in the row: the things you never found. You have written down what Lu Jun said at the bell tower, too.\n" +
                  SeenBridgeClues(false) +
                  (session.LinSuEligible ? "In the corner, a woman hasn't said a word. It's Lin Su.\n" : string.Empty) +
                  "The truth of that night at the crossing: tell it, or not? The people around the table are waiting to say where they stand. Hear them in any order you like.";
        }

        private string SeenBridgeClues(bool zh)
        {
            M02BridgeEvidence evidence = session.PreviouslyObservedEvidence;
            string lines = string.Empty;
            if ((evidence & M02BridgeEvidence.WarReportDraft) != 0)
                lines += zh ? "战报底稿放在桌上。它写的是官府怎样记下断桥，不是谁下的令。\n"
                            : "The draft report goes on the table. It shows what the authorities put on paper, not who gave the order.\n";
            if ((evidence & M02BridgeEvidence.CleanCableCut) != 0)
                lines += zh ? "缆口切得齐整。它能说明桥是怎样断的，不能说明是谁割的。\n"
                            : "The clean cut in the cable shows how the bridge came down, not who cut it.\n";
            if ((evidence & M02BridgeEvidence.FerrymanLog) != 0)
                lines += zh ? "桥夫的旧记录也在。那是桥边的人当时记下的事。\n"
                            : "The ferryman's old log is there too: what someone at the bridge wrote down at the time.\n";
            if ((evidence & M02BridgeEvidence.ThirdBellSignal) != 0)
                lines += zh ? "你还记得第三声钟。那是那一夜的记号，不是落令人的名字。\n"
                            : "You remember the third bell: a moment in that night, not the name of the person who gave the order.\n";
            return lines;
        }

        private string Statement(M12StatementFlags statement, bool zh)
        {
            switch (statement)
            {
                case M12StatementFlags.JiangShenHeard:
                    return JiangShenStatement(zh);
                case M12StatementFlags.HanAndYiLeiHeard:
                    return (m10HanExposedPublicly()
                            ? (zh ? "韩峤已经没有官职了。今天他坐在这里，是那份战报的签字人。\n"
                                  : "Han Qiao holds no office anymore. He sits here today as the man who signed that report.\n")
                            : string.Empty) +
                        (zh
                        ? "韩峤坐在桌子的另一头，面前摊着一本账册，一直没有翻开。\n韩峤：“愿意知道的人来问，我就告诉他们那天签了什么字。我签过一次，这次可以签我自己的证词。”\n" +
                          (session.YiLeiPresentWithAuthority
                              ? "伊蕾把一叠空白的册页推到桌子中间。\n伊蕾：“名册要有副本，要有能抽查的人。我可以做。”"
                              : "伊蕾是否在场、是否仍有保管权限，眼下没有核实。名册要有副本，也要有能抽查的人；须先请仍有权的监察方接收材料。")
                        : "Han Qiao sits at the other end of the table, a ledger in front of him that he still hasn't opened.\nHan Qiao: \"If people want to know, let them come and ask, and I'll tell them what I signed that day. I signed once. This time I can sign my own testimony.\"\n" +
                          (session.YiLeiPresentWithAuthority
                              ? "Yi Lei pushes a stack of blank ledger pages to the center of the table.\nYi Lei: \"The register needs copies and people who can spot-check it. I can do that.\""
                              : "Yi Lei's presence and authority to hold the records are not established. The register needs copies and people who can spot-check it. An authorized supervisory body must accept the materials first."));
                case M12StatementFlags.ShenLiHeard:
                    // The recovered cable clue is optional. In its absence,
                    // ground her position in the confession just recorded at the tower.
                    bool sawCable = (session.PreviouslyObservedEvidence & M02BridgeEvidence.CleanCableCut) != 0;
                    return zh
                        ? "沈砾从外面守船回来，衣服上还带着海水的潮气。她没有坐下，站在桌边。\n沈砾：“" + (sawCable ? "我看过缆口。" : "你刚才记下了陆钧的话。") + "我不想让一千一百个人替一个谎言站岗。”\n沈砾：“姜婶攒了十二年的单子。你把这件事说出来，人家一定要她再翻一遍。我知道她怕什么。我只是想你选的时候，什么都知道。”"
                        : "Shen Li comes in from guarding the boat, sea-damp still on her clothes. She doesn't sit; she stands at the edge of the table.\nShen Li: \"" + (sawCable ? "I've seen the cut on that cable." : "You wrote down what Lu Jun said just now.") + " I don't want eleven hundred men standing guard over a lie.\"\nShen Li: \"Aunt Jiang has kept twelve years of receipts. Tell this, and they'll make her go through every one again. I know what she's afraid of. I just want you to know everything when you choose.\"";
                default:
                    return string.Empty;
            }
        }

        private string JiangShenChoiceLabel(bool zh)
        {
            switch (session.JiangShenPresence)
            {
                case M12JiangShenPresence.InPerson:
                    return zh ? "听姜婶怎么说" : "Hear Aunt Jiang";
                case M12JiangShenPresence.LetterDelivered:
                    return zh ? "读姜婶捎来的家书" : "Read Aunt Jiang's letter";
                default:
                    return zh ? "核对姜婶家的抚恤账" : "Review Aunt Jiang's pension account";
            }
        }

        private string HanAndYiLeiChoiceLabel(bool zh)
        {
            return session.YiLeiPresentWithAuthority
                ? (zh ? "听韩峤与伊蕾怎么说" : "Hear Han Qiao and Yi Lei")
                : (zh ? "问韩峤，核对名册" : "Ask Han Qiao about the register");
        }

        private string JiangShenStatement(bool zh)
        {
            string stampedNote = session.MissingReturnRegistrationApproved
                ? (zh ? "\n失踪归还的登记已经盖过印，核账须沿用那次登记，不能从头再来。"
                      : "\nThe missing-return registration was stamped. Any review must honor that registration, not start over.")
                : string.Empty;
            switch (session.JiangShenPresence)
            {
                case M12JiangShenPresence.InPerson:
                    return (zh
                        ? "姜婶是坐着船来的。她不常出远门，一路晕船，脸色还没缓过来。小豆没有跟来，她出门前把孩子托给了邻居。她把手放在膝盖上，手指绞着围裙的边。\n姜婶：“我不是怕钱。我是怕小豆长大了问我，她的英雄是谁。我得有一句话能答。”"
                        : "Aunt Jiang came by boat. She rarely travels far, was seasick the whole way, and the color still hasn't returned to her face. Xiaodou didn't come—she left the child with a neighbor before setting out. Her hands rest on her knees, fingers twisting the hem of her apron.\nAunt Jiang: \"It's not the money I'm afraid of. I'm afraid Xiaodou will grow up and ask me who her hero was. I need an answer to give her.\"") +
                        stampedNote;
                case M12JiangShenPresence.LetterDelivered:
                    return (zh
                        ? "姜婶留在临潮没有过关，但托人捎来一封家书。纸页折得齐整，字迹细密。\n信里写着：她不是怕钱，只是怕小豆长大了问起她的英雄是谁，她得有一句话能答。"
                        : "Aunt Jiang stayed behind in Linchao instead of crossing the pass, but she sent a letter by hand. The sheet is folded neatly, the handwriting close and careful.\nIn it she writes that it isn't the money she fears—only that Xiaodou will grow up asking who her hero was, and she needs an answer to give her.") +
                        stampedNote;
                default:
                    return (zh
                        ? "你想起姜婶家的抚恤账。没有她今晚亲口说的话，也没有送到手里的家书，你不能替她作答。\n"
                        : "You think of Aunt Jiang's pension account. You have neither her words from tonight nor a delivered letter, and cannot answer for her.\n") +
                        (session.MissingReturnRegistrationApproved
                            ? (zh ? "失踪归还的登记已经盖过印，核账须沿用那次登记，不能从头再来。"
                                  : "The missing-return registration was stamped. Any review must honor that registration, not start over.")
                            : (zh ? "若公开真相，家属还得面对旧碑与抚恤账。没有办妥的手续不能当作已经批准。"
                                  : "If the truth is published, families must face the old memorial and pension accounts. An unfinished procedure cannot be treated as approved."));
            }
        }

        private static string LinSuEcho(bool zh)
        {
            return zh
                ? "角落里，林素看着你把那些纸摆好，才开口。\n林素：“你让他们知道，还是让他们安心，我是过来人。”\n她说完，就又不说话了。"
                : "In the corner, Lin Su waits until you have laid out the papers before she speaks.\nLin Su: \"Whether you let them know, or let them rest easy... I've been where they are.\"\nThen she falls silent again.";
        }

        private void ShowLinSuChoice(bool zh)
        {
            if (submitting || !session.CanHearLinSuEcho)
                return;

            linSuEchoLabel.text = zh ? "问角落里的林素" : "Ask Lin Su in the corner";
            linSuEchoButton.gameObject.SetActive(true);
            linSuEchoButton.interactable = true;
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

        private void HandleLinSuEchoClick()
        {
            if (disposed || IsDestroyedExternally() || !linSuEchoButton.IsActive() ||
                !linSuEchoButton.IsInteractable())
                return;
            if (session.TryHearLinSuEcho())
            {
                lastWasLinSu = true;
                Refresh();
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
                case M12Phase.BellTowerConfrontation:
                    var reply = (M12LuConfrontationReply)(index + 1);
                    if (session.TryConfrontLuJun(reply)) Refresh();
                    break;

                case M12Phase.StakeholderStatements:
                    M12StatementFlags flag = index == 0
                        ? M12StatementFlags.JiangShenHeard
                        : index == 1
                            ? M12StatementFlags.HanAndYiLeiHeard
                            : M12StatementFlags.ShenLiHeard;
                    if (session.TryHearStatement(flag))
                    {
                        lastStatement = flag;
                        lastWasLinSu = false;
                        Refresh();
                    }
                    break;

                case M12Phase.TruthDisclosureChoice:
                    if (submitting) return;
                    var disclosure = (M12TruthDisclosure)(index + 1);
                    submitting = true;
                    Refresh();
                    try
                    {
                        onDisclosureSubmitted?.Invoke(disclosure);
                        if (session.IsCompleted)
                            onDisclosureSubmitted = null;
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
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                linSuEchoButton == null || linSuEchoLabel == null)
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
            onDisclosureSubmitted = null;
            RpgUiLocalization.Changed -= Refresh;
            if (linSuEchoButton != null)
                linSuEchoButton.onClick.RemoveAllListeners();
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
