using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M11 ("这次轮到她来找你").
    /// Drives Huilan Pass three-bell entry, conscription observation (including
    /// RC-05 Hao Lie stance when enlisted), Shen Li's 3-call fog shallow-boat
    /// extraction (tracking Oulin vs shore boatman helm per N53) or fallback
    /// paid-artisan extraction when Shen Li is absent, and post-rescue pact
    /// confirmation with ZH/EN localization.
    /// </summary>
    public sealed class M11ReverseRescueView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool narrowViewport;
        private bool portraitEntry;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly M11ReverseRescueSession session;
        private Action onCommitRequested;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private AudioSource bellSource;
        private AudioClip entryBells;

        public M11ReverseRescueSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the rescue's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button LandGateButton => choiceButtons[0];
        public Button MerchantCaravanButton => choiceButtons[1];
        public Button ReliefPassButton => choiceButtons[2];
        public Button CoverReturneesButton => choiceButtons[0];
        public Button HaoLieRefuseButton => choiceButtons[0];
        public Button HaoLieEnforceButton => choiceButtons[1];
        public Button HearFogCallButton => choiceButtons[0];
        public Button AnswerPresentButton => choiceButtons[0];
        public Button FallbackArtisansButton => choiceButtons[0];
        public Button MutualDivisionButton => choiceButtons[0];
        public Button CallItEvenButton => choiceButtons[1];
        public Button ConfirmRescueButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M11ReverseRescueView(
            Transform parent,
            M11ReverseRescueSession session,
            Action onCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M11 reverse rescue canvas", 152).gameObject;

            var holder = new GameObject("M11 reverse rescue bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M11 reverse rescue border",
                new Vector2(904f, 256f), new Color(0.60f, 0.54f, 0.44f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M11 reverse rescue backing",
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
                    panel, "M11 reverse rescue choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The rescue is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Shen Li", "沈砾", "Oulin", "欧林", "Young man", "年轻人", "Guard", "守军");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            // Keep the original readable height and reserve the lower gap
            // for the next control, without moving the choice row.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
            if (Application.isPlaying && session.Phase == M11Phase.ThreeBellsAndEntry)
            {
                bellSource = canvasObject.AddComponent<AudioSource>();
                bellSource.playOnAwake = false;
                bellSource.loop = false;
                bellSource.spatialBlend = 0f;
                bellSource.volume = 0.25f;
                RpgAudioBus.Route(bellSource);
                entryBells = RpgAmbience.HuilanSignalBells();
                bellSource.clip = entryBells;
                bellSource.Play();
            }
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            narrowViewport = aspect <= 0.60f;
            if (ApplyEntryLayout())
                pager.Sync();
        }

        private bool ApplyEntryLayout()
        {
            bool portrait = narrowViewport && session.Phase == M11Phase.ThreeBellsAndEntry;
            if (portraitEntry == portrait) return false;
            portraitEntry = portrait;

            float addedHalf = portrait ? 18f : 0f;
            float height = portrait ? 690f + 2f * addedHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            ApplyPrint(heading, portrait ? 296f + addedHalf : 102f, portrait ? 62f : 28f, portrait ? 32 : 19);
            ApplyPrint(body, portrait ? 125f + addedHalf : 22f, portrait ? 268f : 120f, portrait ? 29 : 15);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                rect.anchoredPosition = portrait ? new Vector2(0f, -86f - addedHalf - 86f * i) : new Vector2(-282f + 282f * i, -72f);
                rect.sizeDelta = portrait ? new Vector2(842f, 72f) : new Vector2(272f, 38f);
                SetType(choiceLabels[i], portrait ? 30 : 13);
            }

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            var nextLabel = next.GetComponentInChildren<Text>(true);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            return true;
        }

        private static void ApplyPrint(Text label, float y, float height, int size)
        {
            label.rectTransform.anchoredPosition = new Vector2(0f, y);
            label.rectTransform.sizeDelta = new Vector2(842f, height);
            SetType(label, size);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            ApplyEntryLayout();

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
                case M11Phase.ThreeBellsAndEntry:
                    heading.text = zh ? "回澜关的三声钟" : "THREE BELLS AT HUILAN PASS";
                    body.text = (zh
                        ? "傍晚。船在回澜关外一处背风的岸边靠了岸，你跳下跳板，靴子陷进湿沙里。" +
                          (session.OulinParticipating ? "欧林跟在后面，把开锁的工具包往背上紧了紧，一句话也没说。" : string.Empty) +
                          "\n关城压在窄航道两岸，旧炮台黑着。高处的钟楼上，一个人影走到了钟边。\n当——当——当——\n你数到了三，手指在抖。那不是报时。十二年前，白水渡，也是这三声。\n"
                        : "Evening. The boat noses onto a sheltered beach outside Huilan Pass. You jump down and your boots sink into wet sand." +
                          (session.OulinParticipating ? " Oulin follows, tightens the lockpick roll on his back, and says nothing." : string.Empty) +
                          "\nThe fortress squats on both banks of the narrow channel, its old gun batteries dark. High in the bell tower, a figure steps up to the bell.\nDong. Dong. Dong.\nYou count to three. Your fingers are shaking. That is no hour bell. Twelve years ago at Whitewater, it was the same three strokes.\n") +
                        (session.OulinParticipating
                            ? (zh ? "欧林：“这钟今天敲得不对。”\n" : "Oulin: \"That bell's wrong today.\"\n")
                            : string.Empty) +
                        (zh
                            ? "港口的灯一盏一盏灭下去。铁链绞动，水道的铁栅砸进水里。只剩陆侧的岗口还开着，守军举着灯，一个人一个人地查。\n你们在乱石后面把话说定：集合点在哪里，谁在外面等，走散了往哪边退。"
                            : "The harbor lamps go out one by one. Chains grind, and the channel's iron gate crashes into the water. Only the landward checkpoint stays open, guards holding up lamps and checking people one at a time.\nBehind the rocks you settle it: where to meet, who waits outside, which way to fall back if you're separated.") +
                        (session.OulinParticipating
                            ? (zh ? "\n欧林：“天亮前你不出来，我就去找人。”" : "\nOulin: \"If you're not out by dawn, I'm coming with help.\"")
                            : string.Empty);
                    ShowChoice(0, zh ? "“我去岗口谈，就说来认人。”" : "\"I'll talk my way in at the gate.\"");
                    ShowChoice(1, zh ? "“跟商队混进去，先看看。”" : "\"I'll slip in with a caravan.\"");
                    ShowChoice(2, zh ? "“领张许可，给被扣的人送东西。”" : "\"I'll take relief in on a pass.\"");
                    FocusFirstInteractable();
                    break;

                case M11Phase.ConscriptionAndTrap:
                    heading.text = zh ? "关内的船票" : "TICKETS INSIDE THE PASS";
                    string entryLine;
                    switch (session.EntryMethod)
                    {
                        case M11PassEntryMethod.MerchantCaravanSurvey:
                            entryLine = zh
                                ? "你跟着一队还能进关的商队，低着头推一辆盐车过了岗口。"
                                : "You fall in with a caravan still allowed through and push a salt cart past the checkpoint, head down.";
                            break;
                        case M11PassEntryMethod.ReliefSupplyPass:
                            entryLine = zh
                                ? "你拿着通行许可，背着一袋药和干粮，给被扣的人送进关去。"
                                : "You carry the pass and a sack of medicine and dry rations in for the people being held.";
                            break;
                        default:
                            entryLine = zh
                                ? "守军把灯举到你脸上，照了很久，问你来认谁。你报了几个移交名单上的名字，他挥手让你进去，嘱咐你天亮前出来。"
                                : "A guard holds his lamp to your face for a long time and asks who you've come to find. You give a few names from the transfer list. He waves you in: be out before dawn.";
                            break;
                    }
                    string dock = zh
                        ? "\n关内的码头比外面看着更挤。被扣的移交船一条挨一条泊着，甲板上坐满了人，没有人说话。码头边一张长桌，陆钧的副手坐在桌后，面前一只木箱。排队的人走到桌前，船票就落进箱子里。\n一个年轻人攥着票不放。\n年轻人：“我不回去当兵。我家里还有地，我想回去种。”\n副手抬起眼睛，把陆钧的话原样搬了出来：想留下种田，那是被恐惧腐蚀了。年轻人的手被掰开了。\n码头另一边，一个上了年纪的旧兵坐在缆桩上，借着桅灯的光，把一条蓝布往袖口上缝。缝完了，他抬起胳膊看了看。没有人逼他。"
                        : "\nThe docks inside are more crowded than they looked from outside. The held transfer ships are moored side by side, decks full of people, nobody talking. At a long table on the quay sits Lu Jun's deputy, a wooden box in front of him. One by one, people step up, and their tickets drop into the box.\nA young man won't let go of his.\nYoung man: \"I'm not going back to soldiering. My family still has land. I want to go home and farm it.\"\nThe deputy looks up and repeats Lu Jun's words exactly: wanting to stay and farm means fear has rotted you. They pry the young man's fingers open.\nAcross the quay, an old soldier sits on a bollard, stitching a strip of blue cloth back onto his cuff by the mast lamp. When he's done, he holds up his arm and looks at it. Nobody made him.";
                    if (session.RC05EnlistedInPass)
                    {
                        body.text = entryLine + dock + (zh
                            ? "\n长桌后面站着一班人，等着副手发话。领头的是郝烈。副手朝他抬了抬下巴，示意他去帮着收票。郝烈看了你一眼，没有动。"
                            : "\nBehind the table stands a squad, waiting for the deputy's word. Hao Lie leads them. The deputy jerks his chin: go help collect. Hao Lie looks at you and doesn't move.");
                        ShowChoice(0, zh ? "“郝烈，这些票别收。”" : "\"Hao Lie, leave those tickets.\"");
                        ShowChoice(1, zh
                            ? RpgChoiceConsequences.Label("“我不插手。”", "他们去收票", true)
                            : RpgChoiceConsequences.Label("Stay out of it", "they collect", false));
                    }
                    else
                    {
                        body.text = entryLine + dock + (zh
                            ? "\n后半夜，几个被收走船票的返乡居民被守军赶进旧仓区。一个妇人回头找孩子，脚下绊了一下。你冲过去扶住她，挡在她和追过来的灯之间。\n守军：“那边的，站住！”"
                            : "\nPast midnight, guards herd a few returnees whose tickets were taken toward the old warehouses. A woman turns to look for her child and stumbles. You catch her and put yourself between her and the lamp coming after you.\nGuard: \"You there! Stop!\"");
                        ShowChoice(0, zh ? "“跟我走，往旧仓跑！”" : "\"With me! Into the warehouses!\"");
                    }
                    FocusFirstInteractable();
                    break;

                case M11Phase.FogExtraction:
                    heading.text = zh ? "雾里叫你的名字三遍" : "THREE CALLS IN THE FOG";
                    string trapped = zh
                        ? "后半夜。你护着几个被收走船票的返乡居民，一路钻进旧仓区，跑到临水的那座破码头。前面是黑水，后面是越来越近的灯。你们被困住了。\n雾一层一层压下来，连蹲在身边的人也只剩一团影子。有个妇人把孩子搂得很紧，孩子没有哭。"
                        : "Past midnight. You've led the returnees through the old warehouses to a broken jetty on the water. Black water ahead, lamps closing in behind. You're trapped.\nFog presses down layer by layer until even the people crouched beside you are only shadows. A woman holds her child tight. The child doesn't cry.";
                    if (session.ShenLiAccompanying)
                    {
                        switch (session.EchoCallsHeard)
                        {
                            case 0:
                                body.text = trapped + (zh
                                    ? "\n突然，浓雾深处传来一个声音。"
                                    : "\nThen, from deep in the fog, a voice.");
                                ShowChoice(0, zh ? "屏住呼吸，听" : "Hold your breath and listen");
                                break;
                            case 1:
                                body.text = zh
                                    ? "是沈砾。她站在一条船的船头，把你的名字叫进了雾里。\n第一遍。雾把声音送过来，闷闷的，分不清是从哪边来的。\n你张了张嘴，没有出声。"
                                    : "It's Shen Li. She's standing in the bow of a boat, calling your name into the fog.\nOnce. The fog carries it to you muffled, from no direction you can tell.\nYou open your mouth. Nothing comes out.";
                                ShowChoice(0, zh ? "再听" : "Keep listening");
                                break;
                            case 2:
                                body.text = zh
                                    ? "第二遍。近了一点。\n你听见她声音里那一点哑，是喊了很久的人才会有的。"
                                    : "Twice. A little closer.\nYou hear the rasp in her voice, the kind that only comes from calling for a long time.";
                                ShowChoice(0, zh ? "再听" : "Keep listening");
                                break;
                            default:
                                body.text = zh
                                    ? "第三遍。\n三遍没人答，名字是要划掉的。"
                                    : "Three times.\nThree calls with no answer, and a name gets struck from the roll.";
                                ShowChoice(0, zh ? "“在！”" : "\"Here!\"");
                                break;
                        }
                    }
                    else
                    {
                        body.text = trapped + (zh
                            ? "\n雾里传来桨声。是你们先前在关外约好的那条船：雇来的修船匠多要了工钱，摸着旧运渠的暗口靠过来。船小，划得慢，可它来了。"
                            : "\nOars in the fog. It's the boat you arranged outside the pass: hired shipwrights who wanted extra pay, feeling their way in through a hidden mouth of the old canal. The boat is small and slow, but it came.");
                        ShowChoice(0, zh
                            ? RpgChoiceConsequences.Label("上雇来的船", "多付工钱", true)
                            : RpgChoiceConsequences.Label("Board the hired boat", "pay more", false));
                    }
                    FocusFirstInteractable();
                    break;

                case M11Phase.PostRescuePact:
                    heading.text = zh ? "关外的避风湾" : "THE SHELTERED COVE";
                    if (session.RescueProvider == M11RescueProvider.ShenLiShallowBoat &&
                        session.DivisionPact == M11ShenDivisionPact.NoneShenAbsent)
                    {
                        body.text = (zh
                            ? "你应了一声：“在。”\n声音撞进雾里，又从水面上弹回去。那条浅底船早就摸到了码头外一里以内，就等这一声。船桨拨开浓雾：先是一盏压得很低的灯，然后是船头，然后是她。她身后坐着几个矿工，船帮上还看得见新补的木板。"
                            : "You answer: \"Here.\"\nThe word hits the fog and bounces back off the water. The shallow boat has been within a li of the jetty all along, waiting for exactly that. Oars part the fog: first a lamp held low, then the bow, then her. Behind her sit a few miners, and the gunwale still shows fresh planks.") +
                            (session.OulinParticipating
                                ? (zh ? "欧林蹲在船头另一侧，眯着眼睛认岸边的缺口。" : " Oulin crouches on the other side of the bow, squinting for the gap in the bank.")
                                : (zh ? "关外接应的船工掌着舵。" : " The boatman from outside the pass has the helm.")) +
                            (zh
                                ? "\n沈砾：“一个一个来。孩子先上。”\n她抓住你的手腕，一把把你拽上船，力气大得你差点撞到船帮。然后她转身去看船底有没有进水。\n黎明前，关外的避风湾。沈砾坐在礁石上，擦着扳手上的水，擦了很久，才抬头看你。\n沈砾：“我叫了三遍。三遍没人答，是要划名字的。你应得太慢了。”\n你说：“我在想答什么。”\n沈砾：“答‘在’。就一个字。”\n天色一点一点亮起来。你们把下一次进回澜关的事一件一件摆开：外侧的水路谁熟，关里的锁谁开，钟楼底下谁去。说到最后，绕到了一件更难的事上：谁有权替别人答应危险。"
                                : "\nShen Li: \"One at a time. Children first.\"\nShe grabs your wrist and hauls you aboard so hard you nearly hit the gunwale. Then she turns to check the hull for leaks.\nBefore dawn, in a sheltered cove outside the pass. Shen Li sits on a rock, wiping water off her wrench for a long time before she looks up at you.\nShen Li: \"I called three times. Three calls and no answer, and the name gets struck. You were too slow.\"\nYou say: \"I was thinking about what to answer.\"\nShen Li: \"Say 'here.' One word.\"\nThe sky lightens bit by bit. You lay out the next run at Huilan Pass piece by piece: who knows the outer water, who opens the locks inside, who goes under the bell tower. In the end it comes around to the harder question: who has the right to agree to danger on someone else's behalf.");
                        ShowChoice(0, zh ? "“我去找陆钧，水路你愿意接吗？”" : "\"I'll take Lu Jun. Will you take the water?\"");
                        ShowChoice(1, zh ? "“这次你先救我，下回扯平。”" : "\"You saved me first. Next time, we're even.\"");
                        FocusFirstInteractable();
                    }
                    else
                    {
                        body.text = session.RescueProvider == M11RescueProvider.ShenLiShallowBoat
                            ? (zh
                                ? "沈砾没有马上回答。她看了一眼" + (session.OulinParticipating ? "正在数人头的欧林，又看了一眼" : string.Empty) + "那几个蹲在船边的矿工。然后她点了点头。\n沈砾：“记住你今天说的话。”\n远处的关城里，钟楼还立着，铁栅还落着。海面上的雾开始散了。"
                                : "Shen Li doesn't answer right away. She glances at " + (session.OulinParticipating ? "Oulin counting heads, then at " : string.Empty) + "the miners crouched by the boat. Then she nods.\nShen Li: \"Remember what you said today.\"\nOff in the fortress, the bell tower still stands and the iron gate is still down. The fog on the sea begins to lift.")
                            : (zh
                                ? "船靠进关外的避风湾。获救的人裹上毯子，那个孩子终于哭出声来，哭得很响。修船匠数着你付的工钱，数了两遍。\n远处的关城里，钟楼还立着，铁栅还落着。"
                                : "The boat slides into a sheltered cove outside the pass. The rescued are wrapped in blankets, and the child finally cries, loudly. The shipwrights count the money you paid them, twice.\nOff in the fortress, the bell tower still stands and the iron gate is still down.");
                        ShowChoice(0, zh ? "天亮了，动身" : "Daybreak. Move on.", !submitting);
                        if (!submitting) FocusFirstInteractable();
                    }
                    break;

                case M11Phase.Completed:
                    heading.text = zh ? "回澜关外" : "OUTSIDE HUILAN PASS";
                    body.text = zh
                        ? "雾散了。回澜关的钟楼还立着，下一次进关的事，已经摆在了桌上。"
                        : "The fog has lifted. Huilan Pass's bell tower still stands, and the next way in is already laid out on the table.";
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
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case M11Phase.ThreeBellsAndEntry:
                    var method = (M11PassEntryMethod)(index + 1);
                    if (session.TryObserveThreeBellsAndEnter(method)) Refresh();
                    break;

                case M11Phase.ConscriptionAndTrap:
                    if (session.RC05EnlistedInPass)
                    {
                        var stance = index == 0
                            ? M11ThirdSquadConscriptionStance.RefusedForcedConscription
                            : M11ThirdSquadConscriptionStance.ParticipatedInEnforcement;
                        if (session.TryObserveConscriptionAndCoverReturnees(stance)) Refresh();
                    }
                    else if (index == 0 &&
                        session.TryObserveConscriptionAndCoverReturnees(
                            M11ThirdSquadConscriptionStance.NotInPass))
                    {
                        Refresh();
                    }
                    break;

                case M11Phase.FogExtraction:
                    if (session.ShenLiAccompanying)
                    {
                        if (session.EchoCallsHeard < 3)
                        {
                            if (index == 0 && session.TryHearShenLiFogCall()) Refresh();
                        }
                        else if (index == 0 && session.TryAnswerPresentForShenLiExtraction())
                        {
                            Refresh();
                        }
                    }
                    else if (index == 0 && session.TryExtractViaFallbackArtisans())
                    {
                        Refresh();
                    }
                    break;

                case M11Phase.PostRescuePact:
                    if (session.RescueProvider == M11RescueProvider.ShenLiShallowBoat &&
                        session.DivisionPact == M11ShenDivisionPact.NoneShenAbsent)
                    {
                        var pact = index == 0
                            ? M11ShenDivisionPact.MutualConsultAndDivision
                            : M11ShenDivisionPact.CallItEvenNextTime;
                        if (session.TryChooseDivisionPact(pact)) Refresh();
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
            if (canvasObject == null || panel == null || heading == null || body == null)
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
            if (bellSource != null)
            {
                bellSource.Stop();
                bellSource.clip = null;
            }
            if (entryBells != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(entryBells);
                else
                    UnityEngine.Object.DestroyImmediate(entryBells);
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
