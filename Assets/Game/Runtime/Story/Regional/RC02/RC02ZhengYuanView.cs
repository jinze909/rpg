using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-02 ("借来的名字").
    /// Steps through the 3 intake checks, Shi Leng's roof confession, the
    /// three-way intake decision, and the companionship-driven adoption naming
    /// moment with retry-safe Makinom persistence and ZH/EN localization.
    /// </summary>
    public sealed class RC02ZhengYuanView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC02ZhengYuanSession session;
        private readonly Func<bool> shiLengWillingForAdoption;
        private Action<RC02Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // What the player last asked at the window, and how the last naming
        // attempt went (presentation only: the session owns the case state).
        private RC02IntakeChecks lastCheck = RC02IntakeChecks.None;
        private RC02AdoptionCompanionship? lastAttempt;
        private bool adoptionRetry;

        public RC02ZhengYuanSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button ToothCheckButton => choiceButtons[0];
        public Button FlankQuestionButton => choiceButtons[1];
        public Button HandQuestionButton => choiceButtons[2];
        public Button HearConfessionButton => choiceButtons[0];
        public Button ExposeButton => choiceButtons[0];
        public Button ExceptionButton => choiceButtons[1];
        public Button BeginAdoptionButton => choiceButtons[2];
        public Button WaitQuietlyButton => choiceButtons[0];
        public Button SpeakForHerButton => choiceButtons[1];
        public Button ConfirmAdoptionButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC02ZhengYuanView(
            Transform parent,
            RC02ZhengYuanSession session,
            Func<bool> shiLengWillingForAdoption,
            Action<RC02Resolution> onResolutionSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.shiLengWillingForAdoption = shiLengWillingForAdoption ??
                throw new ArgumentNullException(nameof(shiLengWillingForAdoption));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC02 zheng yuan canvas", 146).gameObject;

            var holder = new GameObject("RC02 zheng yuan bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC02 zheng yuan border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC02 zheng yuan backing",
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
                    panel, "RC02 zheng yuan choice " + i, positions[i],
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
            }, "Yi Lei", "伊蕾", "Shi Leng", "石棱", "The man", "男人",
                "The old woman", "老妇人");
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

            switch (session.Stage)
            {
                case RC02Stage.IntakeVerification:
                    heading.text = zh ? "镜湾接纳处" : "THE JINGWAN INTAKE DESK";
                    body.text = lastCheck != RC02IntakeChecks.None
                        ? CheckScene(lastCheck, zh)
                        : (zh
                            ? "镜湾，接纳处。木窗口，三张长桌，一股潮湿的纸味。墙上的告示边角被海风吹得卷起来。伊蕾手边一杯没动过的茶，茶面已经结了一层薄皮。\n窗口外，一个中年男人扶着一位拄拐的老妇人。他的手一直托在她的胳膊肘底下，她往哪边歪一点，他就往哪边让一点。\n伊蕾：“郑沅。第三旅斥候。母亲在世。”\n她没有盖章，也没有拒绝。印章就在手边，她把它往里推了推，侧过身，低声对你说话。\n伊蕾：“口音偏。我不能盖，也不想拒。你陪我问几句。”"
                            : "Jingwan, the intake desk. A wooden window, three long tables, the smell of damp paper. The notices on the wall curl at the corners in the sea wind. At Yi Lei's elbow is a cup of tea she hasn't touched; a thin skin has formed on top.\nOutside the window, a middle-aged man supports an old woman on a cane. His hand stays under her elbow the whole time; whenever she sways a little, he gives a little.\nYi Lei: \"Zheng Yuan. Third Brigade scout. Mother living.\"\nShe doesn't stamp it, and she doesn't refuse. The seal is right at her hand; she nudges it further away, turns aside, and speaks to you quietly.\nYi Lei: \"The accent is off. I can't stamp this, and I don't want to turn them away. Help me ask a few questions.\"");
                    ShowChoice(0, zh ? "请他张口看牙" : "Ask him to open his mouth",
                        (session.ChecksCompleted & RC02IntakeChecks.UpperLeftToothCheck) == 0);
                    ShowChoice(1, zh ? "问他那一仗从哪边进" : "Ask which flank they went in on",
                        (session.ChecksCompleted & RC02IntakeChecks.BattleFlankQuestion) == 0);
                    ShowChoice(2, zh ? "问老妇人儿子用哪只手" : "Ask her which hand her son used",
                        (session.ChecksCompleted & RC02IntakeChecks.DominantHandQuestion) == 0);
                    FocusFirstInteractable();
                    break;

                case RC02Stage.RoofConfession:
                    heading.text = zh ? "坡上的棚屋" : "THE SHACK ON THE SLOPE";
                    body.text = (lastCheck != RC02IntakeChecks.None ? CheckScene(lastCheck, zh) + "\n" : string.Empty) + (zh
                        ? "伊蕾把记录合上，压在那杯冷茶底下。\n伊蕾：“明天再来。”\n晚上，你去了他住的棚屋。棚屋在坡上，挨着一排晾网的竹架。屋顶的瓦颜色不一样，深一块浅一块，补了不止一次。屋里亮着一盏小灯，老妇人已经睡下了。\n男人站在屋檐下，没有看你。\n男人：“您是来拆我的吧。”"
                        : "Yi Lei closes the record and weighs it down with the cold tea.\nYi Lei: \"Come back tomorrow.\"\nThat night you go to the shack where he lives. It sits on the slope beside a row of bamboo racks hung with drying nets. The roof tiles don't match, dark here, light there, patched more than once. A small lamp burns inside; the old woman is already asleep.\nThe man stands under the eaves and doesn't look at you.\nThe man: \"You've come to expose me, haven't you.\"");
                    ShowChoice(0, zh ? "“你是谁？”" : "\"Who are you?\"");
                    FocusFirstInteractable();
                    break;

                case RC02Stage.DeskDecision:
                    heading.text = zh ? "镜湾接纳处" : "THE JINGWAN INTAKE DESK";
                    if (lastAttempt == RC02AdoptionCompanionship.SpeakForHer)
                    {
                        body.text = zh
                            ? "你替她说：“慢慢来。”\n老妇人：“我只会叫沅。”\n伊蕾收回了笔，把第三张表压回茶杯底下。\n伊蕾：“改日还可以再来。”"
                            : "You answer for her: \"Take your time.\"\nThe old woman: \"Yuan. That's the only name I know to call him.\"\nYi Lei takes back her pen and slides the third form under the teacup.\nYi Lei: \"You can always come back another day.\"";
                    }
                    else if (lastAttempt == RC02AdoptionCompanionship.WaitQuietly)
                    {
                        body.text = zh
                            ? "你没有开口，在她旁边坐下，等。过了很久，她又张了口。\n老妇人：“……石棱。”\n石棱把那张纸推了回去。\n石棱：“能让我再想一夜吗？”\n伊蕾收回了笔。\n伊蕾：“改日再办。”"
                            : "You say nothing. You sit down beside her and wait. After a long while she opens her mouth again.\nThe old woman: \"...Shi Leng.\"\nShi Leng pushes the paper back across the desk.\nShi Leng: \"Can I have one more night to think?\"\nYi Lei takes back her pen.\nYi Lei: \"Another day, then.\"";
                    }
                    else
                    {
                        body.text = zh
                            ? "你问他是谁。\n男人：“石棱。我叫石棱。瑟兰人和晏国人生的，欠着一笔永远还不完的债。我在矿营听说名册上有人名字还在、人却不在，就借了郑沅的名字，想换一条出路。我没想到老妇人还在。”\n他抬头看了一眼屋顶。\n石棱：“屋顶我修了三次。她说瓦是他小时候最爱爬的。她一说，我就去修。”\n石棱：“她第一眼就知道我不是。”\n你问他，她为什么不说。\n石棱：“我也问过她。她说，‘我儿子没有这么温柔。’”\n屋里的灯晃了一下，老妇人在里头翻了个身。\n石棱：“十二年没有人叫过她一声娘。”\n他就那么站着，不求你，也不赶你走。你下坡时回头看了一眼，他还站在屋檐底下，手背在身后，像在守着那片补过三次的瓦。\n第二天，接纳处。伊蕾坐着，老妇人坐着，石棱站着。伊蕾面前摆着三张空白的表，一张一张排开。\n伊蕾：“先说清楚，这张通行文书得我签。是查债籍，还是给临时通行，条件我都写在这里。两个人愿不愿作一家，也得他们自己开口。”\n伊蕾：“例外放行，总得有人担责。”"
                            : "You ask him who he is.\nThe man: \"Shi Leng. My name is Shi Leng. Half Seran, half Yan, and owing a debt I'll never finish paying. In the mine camp I heard some names on the roster were still there while the men were gone, so I borrowed Zheng Yuan's to buy a way out. I never thought his mother would still be alive.\"\nHe glances up at the roof.\nShi Leng: \"I've fixed that roof three times. She said he loved climbing on those tiles as a boy. Every time she mentions it, I go up and fix it.\"\nShi Leng: \"She knew I wasn't him the moment she saw me.\"\nYou ask why she never said so.\nShi Leng: \"I asked her too. She said, 'My son was never this gentle.'\"\nThe lamp inside flickers; the old woman turns over in her sleep.\nShi Leng: \"Twelve years, and nobody had called her Mother.\"\nHe just stands there. He doesn't plead, and he doesn't send you off. Halfway down the slope you look back. He is still under the eaves, hands behind his back, as if guarding those thrice-patched tiles.\nThe next day, at the intake desk. Yi Lei sits, the old woman sits, Shi Leng stands. Three blank forms lie in a row in front of Yi Lei.\nYi Lei: \"Let's be clear: I sign this pass. Whether it's a debt-registry check or a temporary pass, the terms are written here. Whether the two of them want to be a family, they say so themselves.\"\nYi Lei: \"An exception needs someone to answer for it.\"";
                    }
                    ShowChoice(0, zh
                        ? RpgChoiceConsequences.Label("揭穿", "石棱退回债籍", true)
                        : RpgChoiceConsequences.Label("Expose him", "he goes back to debt", false), !submitting);
                    ShowChoice(1, zh
                        ? RpgChoiceConsequences.Label("例外放行", "伊蕾签字担责", true)
                        : RpgChoiceConsequences.Label("Pass by exception", "Yi Lei signs", false), !submitting);
                    ShowChoice(2, zh ? "商谈收养（须叫他石棱）" : "Adopt, if she says \"Shi Leng\"", !submitting);
                    if (!submitting) FocusFirstInteractable();
                    break;

                case RC02Stage.AdoptionNameMoment:
                    heading.text = zh ? "当面叫他的名字" : "SAYING HIS NAME";
                    if (session.MotherCalledShiLeng && session.ShiLengConsented)
                    {
                        body.text = zh
                            ? "你没有开口。你在她旁边坐下，等。\n伊蕾也在等，笔悬在纸上，墨快干了，她就再蘸一次。石棱一直站着，没有挪脚。\n过了很久，老妇人又张了口。\n老妇人：“……石棱。”\n石棱把脸转向一边，点了头。\n石棱：“娘。”"
                            : "You say nothing. You sit down beside her and wait.\nYi Lei waits too, pen above the paper; when the ink is nearly dry she dips it again. Shi Leng stays standing and doesn't shift his feet.\nAfter a long while, the old woman opens her mouth again.\nThe old woman: \"...Shi Leng.\"\nShi Leng turns his face away and nods.\nShi Leng: \"Mother.\"";
                        ShowChoice(0, zh ? "请伊蕾落笔登记" : "Let Yi Lei write it down", !submitting);
                    }
                    else
                    {
                        body.text = zh
                            ? (adoptionRetry ? "改日，接纳处。伊蕾又把第三张表抽了出来。\n" : "伊蕾点点头，抽出第三张表。\n") +
                              (session.RealZhengYuanFound
                                  ? "伊蕾：“养子登记。郑沅的真名仍留在名册里，留给他本人。”\n"
                                  : "伊蕾：“养子登记。郑沅的真名仍留在名册里，等人找。”\n") +
                              "她看向老妇人。\n伊蕾：“条件是，您当面叫他‘石棱’。”\n老妇人看着石棱，张了张口。\n老妇人：“沅……”\n她停住，嘴唇抿紧了。窗外的海风吹动了窗口的纸，压纸的茶杯轻轻磕了一下桌面。"
                            : (adoptionRetry ? "Another day, at the intake desk. Yi Lei draws out the third form again.\n" : "Yi Lei nods and draws out the third form.\n") +
                              (session.RealZhengYuanFound
                                  ? "Yi Lei: \"Adoption. Zheng Yuan's real name stays on the roster, kept for the man himself.\"\n"
                                  : "Yi Lei: \"Adoption. Zheng Yuan's real name stays on the roster, waiting for someone to find him.\"\n") +
                              "She looks at the old woman.\nYi Lei: \"The condition is that you call him 'Shi Leng', to his face.\"\nThe old woman looks at Shi Leng and opens her mouth.\nThe old woman: \"Yuan...\"\nShe stops, lips pressed tight. The sea wind stirs the papers at the window, and the teacup holding them down knocks softly on the desk.";
                        ShowChoice(0, zh ? "等她" : "Wait for her");
                        ShowChoice(1, zh ? "替她答：“慢慢来。”" : "Answer for her: \"Take your time.\"");
                    }
                    if (!submitting) FocusFirstInteractable();
                    break;

                case RC02Stage.Completed:
                    heading.text = zh ? "镜湾接纳处" : "THE JINGWAN INTAKE DESK";
                    RC02Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC02Resolution?)null;
                    if (settled == RC02Resolution.ExposeImpostor)
                    {
                        body.text = zh
                            ? "伊蕾：“核验制度守住了。真正的亲属不会被冒名挤掉名额。”\n她看了老妇人一眼，没有再说。\n石棱被带去登记债务，一路没有回头。老妇人坐在窗口外面，一直坐到天黑。"
                            : "Yi Lei: \"The verification held. No real relative gets pushed out of a place by a borrowed name.\"\nShe glances at the old woman and says nothing more.\nShi Leng is taken away to have his debt registered, and he never looks back. The old woman sits outside the window until dark.";
                    }
                    else if (settled == RC02Resolution.AllowByException)
                    {
                        body.text = zh
                            ? "伊蕾：“我能给你签临时通行。亲属那一栏先空着，郑沅的名额也留着。”\n她提起笔。\n伊蕾：“这一笔我签自己的名字。”\n伊蕾：“你要知道，矿主们会拿这件事攻击整个制度。你以后上谈判桌，会少一张牌。”"
                            : "Yi Lei: \"I can sign you a temporary pass. The next-of-kin box stays empty, and Zheng Yuan's place stays open.\"\nShe picks up her pen.\nYi Lei: \"This one goes under my own name.\"\nYi Lei: \"Know this: the mine owners will use it to attack the whole system. When you sit down at the negotiating table, you'll hold one card fewer.\"";
                    }
                    else
                    {
                        body.text = zh
                            ? "伊蕾这才落笔，把两个名字分开登记。一个写在养子那一栏，一个留在原处。\n老妇人没有说话，拿拐杖在地上轻轻敲了一下。"
                            : "Only then does Yi Lei write, registering the two names apart: one in the adoption column, one left where it was.\nThe old woman says nothing, and taps her cane once on the floor.";
                    }
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        private static string CheckScene(RC02IntakeChecks check, bool zh)
        {
            switch (check)
            {
                case RC02IntakeChecks.UpperLeftToothCheck:
                    return zh
                        ? "伊蕾：“请张口。”\n男人：“张口？”\n伊蕾：“名册上写，他左上第二颗牙缺了。”\n男人张开口。那颗牙在。伊蕾看了一眼，没有说话。"
                        : "Yi Lei: \"Open your mouth, please.\"\nThe man: \"My mouth?\"\nYi Lei: \"The roster says his second tooth on the upper left is missing.\"\nThe man opens his mouth. The tooth is there. Yi Lei looks, and says nothing.";
                case RC02IntakeChecks.BattleFlankQuestion:
                    return zh
                        ? "你站到窗口边。男人看着你，喉结动了一下。\n你问他：“斥候的时候，你们那一仗从哪边进的？”\n男人：“从……左边。”\n伊蕾翻开记录，手指在一行字上停住，抬头看你。记录上写的是右边。"
                        : "You step up to the window. The man looks at you; his throat moves.\nYou ask him, \"When you scouted that battle, which side did you go in on?\"\nThe man: \"From... the left.\"\nYi Lei opens the record, her finger stops on a line, and she looks up at you. The record says the right.";
                default:
                    return zh
                        ? "你问老妇人：“您儿子吃饭，用哪只手？”\n老妇人：“左手。”\n男人手里拿着登记用的笔，是右手。他好像这时候才意识到，低头看了看自己的手，没有换。\n老妇人没有看男人，也没有看你。她看着窗口外面的海。海上有船，很远，看不清是进港还是出港。"
                        : "You ask the old woman, \"Which hand did your son eat with?\"\nThe old woman: \"His left.\"\nThe man is holding the registration pen in his right. He seems to notice only now; he looks down at his hand and doesn't switch.\nThe old woman looks at neither of you. She looks out at the sea past the window. There's a ship out there, too far to tell whether it's coming in or going out.";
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
            if (submitting || !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Stage)
            {
                case RC02Stage.IntakeVerification:
                    RC02IntakeChecks check = index == 0
                        ? RC02IntakeChecks.UpperLeftToothCheck
                        : index == 1
                            ? RC02IntakeChecks.BattleFlankQuestion
                            : RC02IntakeChecks.DominantHandQuestion;
                    if (session.TryCompleteIntakeCheck(check))
                    {
                        lastCheck = check;
                        Refresh();
                    }
                    break;

                case RC02Stage.RoofConfession:
                    if (index == 0 && session.TryHearRoofConfession()) Refresh();
                    break;

                case RC02Stage.DeskDecision:
                    if (submitting) return;
                    if (index == 2)
                    {
                        if (session.TryBeginAdoptionNegotiation())
                        {
                            adoptionRetry = lastAttempt.HasValue;
                            lastAttempt = null;
                            Refresh();
                        }
                        return;
                    }
                    SubmitResolution(index == 0
                        ? RC02Resolution.ExposeImpostor
                        : RC02Resolution.AllowByException);
                    break;

                case RC02Stage.AdoptionNameMoment:
                    if (submitting) return;
                    if (session.MotherCalledShiLeng && session.ShiLengConsented)
                    {
                        if (index == 0)
                            SubmitResolution(RC02Resolution.AdoptAsShiLeng);
                        return;
                    }
                    var companionship = index == 0
                        ? RC02AdoptionCompanionship.WaitQuietly
                        : RC02AdoptionCompanionship.SpeakForHer;
                    if (!session.TryResolveAdoptionMoment(companionship, shiLengWillingForAdoption()) &&
                        session.Stage == RC02Stage.DeskDecision)
                        lastAttempt = companionship;
                    Refresh();
                    break;
            }
        }

        private void SubmitResolution(RC02Resolution resolution)
        {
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
