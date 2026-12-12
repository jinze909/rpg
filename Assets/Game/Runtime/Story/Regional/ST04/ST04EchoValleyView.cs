using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-safe UGUI expedition panel for ST-04 Echo Valley. Buttons
    /// advance only when the scene has actually established each clue,
    /// rescue, sound experiment, entrance, drain action and beast outcome.
    /// No button can spawn a rescued surveyor or bypass ORK combat.
    /// </summary>
    public sealed class ST04EchoValleyView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly ST04EchoValleySession session;
        private readonly IST04EchoValleyWorldEvidence world;
        private readonly Func<ST04RoadResolution, bool> canChooseRoad;
        private Action<ST04RoadResolution> onRoadChoice;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // Presentation only: what the player just found or did, shown as
        // the next page.
        private ST04RoadClue? lastClue;
        private ST04ValleyEntry? lastEntry;
        private ST04ChamberEntry? lastChamber;

        public ST04EchoValleyView(Transform parent,
            ST04EchoValleySession session,
            IST04EchoValleyWorldEvidence world,
            Func<ST04RoadResolution, bool> canChooseRoad,
            Action<ST04RoadResolution> onRoadChoice)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            this.canChooseRoad = canChooseRoad ??
                throw new ArgumentNullException(nameof(canChooseRoad));
            this.onRoadChoice = onRoadChoice ??
                throw new ArgumentNullException(nameof(onRoadChoice));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST04 Echo Valley canvas", 149).gameObject;

            var holder = new GameObject("ST04 Echo Valley bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "ST04 valley border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST04 valley backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 100f), new Vector2(840f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, 30f), new Vector2(840f, 106f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -86f),
                new Vector2(0f, -86f),
                new Vector2(282f, -86f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                int slot = i;
                buttons[i] = RpgUiTheme.CreateButton(
                    panel, "ST04 valley option " + i, positions[i],
                    new Vector2(272f, 42f), 13, out labels[i]);
                buttons[i].onClick.AddListener(() => OnClick(slot));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Sang Jing", "桑荆", "Meng Hui", "孟茴", "Surveyor", "测路人");
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public ST04EchoValleySession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button FirstOption => buttons[0];
        public Button SecondOption => buttons[1];
        public Button ThirdOption => buttons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed()) { Dispose(); return; }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 780f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 400f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 342f : 100f, 840f, portrait ? 56f : 30f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 136f : 30f, 840f, portrait ? 320f : 106f);
            SetType(body, portrait ? 29 : 14);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -86f),
                new Vector2(0f, -86f),
                new Vector2(282f, -86f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -138f - 86f * i) : legacyPositions[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 840f : 272f, portrait ? 72f : 42f);
                SetType(labels[i], portrait ? 28 : 13);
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
            if (disposed) return;
            if (CanvasDestroyed()) { Dispose(); return; }
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].font = font;
                buttons[i].gameObject.SetActive(false);
                buttons[i].interactable = false;
            }

            bool present = world.AtValley && world.SangJingAndMengHuiPresent;
            switch (session.Phase)
            {
                case ST04EchoValleyPhase.InspectEmptyMuleCart:
                    heading.text = zh ? "钟岭 · 被拖空的骡车" : "ECHO VALLEY — THE EMPTIED MULE CART";
                    body.text = lastClue.HasValue
                        ? ClueFinding(lastClue.Value, zh)
                        : zh
                            ? "钟岭的山路上，驮队接连失踪。夜里，山谷深处那口废钟会自己响，一声，停很久，又一声。镇上的人说，是会学铃声的借声兽。\n" +
                              "采石领班桑荆想尽快把运输道恢复起来。遗迹记录员孟茴怀里抱着一卷发黄的图纸，那是她父亲的旧测绘。\n" +
                              "桑荆：“山下十几户石匠，都指着这条路吃饭。”\n" +
                              "孟茴：“我父亲画的不是胡说。谷里新露出来的东西，我得保住。”\n" +
                              "路边停着一辆被拖空的骡车。车辕断了，货撒了一地，骡子不见了。你蹲下来，一处一处看。"
                            : "On the Zhongling road, pack trains keep vanishing. At night the old bell deep in the valley rings by itself: once, a long silence, once again. In town they say it is an echo beast, a thing that learns the sound of bells.\n" +
                              "Sang Jing, the quarry foreman, wants the haul road open again fast. Meng Hui, who records ruins, hugs a yellowed roll of drawings: her father's old survey.\n" +
                              "Sang Jing: \"A dozen stonecutters' families down the hill live off this road.\"\n" +
                              "Meng Hui: \"My father's drawings weren't nonsense. What's come to light down there, I mean to save.\"\n" +
                              "By the road stands a mule cart, emptied. The shaft is snapped, the load is strewn about, the mule is gone. You crouch and look, one mark at a time.";
                    Choice(0, zh ? "钟绳边打滑的爪痕" : "Claws slipping at the bell rope",
                        present && world.HasInspected(ST04RoadClue.SlippedClawsAtOldBellRope));
                    Choice(1, zh ? "半路转向岩缝的蹄印" : "Hoofprints veering to the crack",
                        present && world.HasInspected(ST04RoadClue.HoofprintsTurningToRockCrack));
                    Choice(2, zh ? "只震落了一侧的苔藓" : "Moss shaken off one side",
                        present && world.HasInspected(ST04RoadClue.MossFellOnBellFacingSide));
                    break;
                case ST04EchoValleyPhase.ChooseValleyEntry:
                    heading.text = zh ? "钟岭 · 谷口" : "ECHO VALLEY — THE VALLEY MOUTH";
                    body.text = (lastClue.HasValue ? ClueFinding(lastClue.Value, zh) + "\n" : string.Empty) + (zh
                        ? "桑荆从腰上解下一只引路铜铃，准备摇着铃进谷。孟茴看看那只铃，又看看你。"
                        : "Sang Jing unhooks a brass guide bell from his belt, ready to ring his way into the valley. Meng Hui looks at the bell, then at you.");
                    Choice(0, zh ? "拦住桑荆，不摇铃摸进去" : "Stop Sang Jing; go in silently",
                        present && world.HasEnteredVia(ST04ValleyEntry.EnterQuietly));
                    Choice(1, zh ? "先上高地，看回声往哪走" : "Watch the echo from the ridge",
                        present && world.HasEnteredVia(ST04ValleyEntry.SurveyEchoesFromRidge));
                    Choice(2, zh ? "跟着桑荆的铃进谷" : "Follow Sang Jing's bell in",
                        present && world.HasEnteredVia(ST04ValleyEntry.FollowSangJingAndBell));
                    break;
                case ST04EchoValleyPhase.RescueSurveyors:
                    heading.text = zh ? "钟岭 · 山谷侧洞" : "ECHO VALLEY — THE SIDE CAVE";
                    body.text = EntryScene(zh) + (zh
                        ? "侧洞里很黑，水从洞顶往下滴。洞底有人在喊，声音发抖，还活着。"
                        : "The side cave is dark, water dripping from its roof. Someone is calling from the back of it, voice shaking. Alive.");
                    Choice(0, zh ? "把两个测路人带出来" : "Bring both surveyors out",
                        present && world.SurveyorsActuallyRescued == 2);
                    break;
                case ST04EchoValleyPhase.VerifyEchoBehavior:
                    heading.text = zh ? "钟岭 · 山谷侧洞" : "ECHO VALLEY — THE SIDE CAVE";
                    body.text = zh
                        ? "两个测路人缩在洞底，脸色还白着。\n" +
                          "测路人：“里头有人一直在应我们的话，走进去才发现是石头缝里的回音！”\n" +
                          "他们把回音当成了同伴在回答，一路循着声音，绕进了同一条裂隙。\n" +
                          "你捡起他们遗落的一只铜铃，又从地上抓了几块石头。孟茴从包里抽出一块湿布。得一样一样试。"
                        : "The two surveyors huddle at the back of the cave, still white-faced.\n" +
                          "Surveyor: \"Someone in there kept answering us. We walked in and it was the echo off the rock!\"\n" +
                          "They took the echo for their companions answering and followed it, one after the other, into the same crack.\n" +
                          "You pick up a brass bell they dropped and scoop up a few stones. Meng Hui pulls a wet cloth from her bag. Time to try each one.";
                    Choice(0, zh ? "试过铃、石头和湿布" : "Try bell, stones and cloth",
                        present && SoundEvidenceComplete());
                    break;
                case ST04EchoValleyPhase.EnterInnerChamber:
                    heading.text = zh ? "钟岭 · 声音的规律" : "ECHO VALLEY — WHAT THE ECHO WANTS";
                    body.text = zh
                        ? "摇铃，铃声又清又亮，洞外立刻传来扑击的响动，冲着回声最响的地方去了。压低声音说话，外面没有动静。投一块石头，声音闷闷的，那东西犹豫了一下，没有追。\n" +
                          "湿布包住铃舌再摇，只有一声闷响。外面的东西转了几圈，失去了目标，走远了。\n" +
                          "孟茴蹲在洞口，就着火把的光，对照着洞壁上嵌着的一块遗迹石片看了很久。\n" +
                          "孟茴：“是听雨用的。古人蓄了水，用来放大山里的雨声。”\n" +
                          "是近来采石改了水道，才把这座遗迹露了出来，和战争没有关系。守路的那只借声兽，还在通往内室的通道里转。"
                        : "Ring the bell clear and bright, and at once something lunges outside, straight for where the echo is loudest. Speak low, and nothing stirs. Throw a stone; it thuds off the wall, the thing hesitates, and does not follow.\n" +
                          "With the wet cloth around the clapper the bell gives only a dull clunk. Outside, the creature circles, loses its mark and wanders off.\n" +
                          "Meng Hui crouches at the cave mouth and studies a stone plate set into the wall by torchlight for a long time.\n" +
                          "Meng Hui: \"It's for listening to rain. The ancients pooled water here to make the mountain rain louder.\"\n" +
                          "The quarry's new water channels laid the ruin bare. It has nothing to do with the war. And the beast guarding the way in still paces the passage to the inner chamber.";
                    Choice(0, zh ? "打倒守路兽进去" : "Fight past the guard beast",
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.ClearGuardBeast));
                    Choice(1, zh ? "用铃引它经过侧廊" : "Lure it past with the bell",
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.LureWithBell));
                    Choice(2, zh ? "拆开通风栅绕进去" : "Pry open the vent grate",
                        present && world.HasEnteredChamberVia(ST04ChamberEntry.OpenVentGrate));
                    break;
                case ST04EchoValleyPhase.MarkAlliesAndOpenDrain:
                    heading.text = zh ? "钟岭 · 声音的肚子" : "ECHO VALLEY — THE BELLY OF THE SOUND";
                    body.text = ChamberEntryScene(zh) + (zh
                        ? "内室比你想的大。四壁是一层一层的石槽，水声在里面嗡嗡地响。孟茴管这里叫“声音的肚子”。\n" +
                          "角落里有一个巢，旁边的岩壁上有新的断裂面，石茬还很白。两只成兽是被这口声井从原来的栖地引过来的，现在把运输道当成了猎场。\n" +
                          "泄水口就在脚下。水一放，回声会变，通路也会变。放水之前，得先在石壁上标好每个人的位置。"
                        : "The chamber is bigger than you expected. Its walls are tier on tier of stone troughs, and the water hums inside them. Meng Hui calls it the belly of the sound.\n" +
                          "In a corner is a nest, and the rock beside it shows fresh breaks, the stone still pale. The two adults were drawn here from their old grounds by this sound well, and now they hunt the haul road.\n" +
                          "The drain is under your feet. Open it and the echoes will change, and so will the passages. Before the water goes, everyone's place must be marked on the wall.");
                    Choice(0, zh ? "标好同伴，打开泄水口" : "Mark everyone; open the drain",
                        present && world.CompanionsMarkedBeforeDrain &&
                        world.DrainActuallyOpened);
                    break;
                case ST04EchoValleyPhase.HandleBeasts:
                    heading.text = zh ? "钟岭 · 变了调的回声" : "ECHO VALLEY — THE ECHO TURNS";
                    body.text = zh
                        ? "水哗地泄出去，回声变了，通路也变了。暗处有什么东西在变了调的回声里乱转。\n" +
                          "两只成兽还在谷里。铃、石头、湿布，你已经知道它们怕什么、追什么。"
                        : "The water rushes out; the echoes change, and the passages with them. Somewhere in the dark something turns in circles, chasing a sound that is no longer there.\n" +
                          "Both adults are still in the valley. Bell, stone, wet cloth: you know now what they chase and what loses them.";
                    Choice(0, zh ? "两只成兽都倒下了" : "Both adults are dead",
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.Slain));
                    Choice(1, zh ? "把它们引回了上岭" : "Led them back up the ridge",
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.LedBackToOldHabitat));
                    Choice(2, zh ? "把它们隔在了路外" : "Penned them away from the road",
                        present && world.HasResolvedBeastsAs(ST04BeastHandling.ContainedAwayFromClosedRoad));
                    break;
                case ST04EchoValleyPhase.DecideRoadAndRainWall:
                    heading.text = zh ? "钟岭 · 泄水闸边" : "ECHO VALLEY — AT THE SLUICE";
                    body.text = zh
                        ? "危机过去了。桑荆和孟茴站在泄水闸旁边，面前没有干净的选项。\n" +
                          "桑荆：“把声井彻底关了，这条近道三天就能通车。十几户石匠指着它吃饭。”\n" +
                          "孟茴：“泄水关井，古听雨壁就会塌掉一半。只要封住近路裂隙，走山背，装置就能保住。”\n" +
                          "两个人都看着你。"
                        : "The danger is past. Sang Jing and Meng Hui stand by the sluice, and nothing in front of them is clean.\n" +
                          "Sang Jing: \"Shut the sound well for good and the short road takes carts in three days. A dozen stonecutters' families eat off it.\"\n" +
                          "Meng Hui: \"Drain it and shut the well, and half the old rain wall comes down. Seal the crack on the short road, go around the back of the hill, and it survives.\"\n" +
                          "They are both looking at you.";
                    Choice(0, zh ? "关井通近路，听雨壁会塌一半" : "Close well; half the wall falls",
                        present && canChooseRoad(ST04RoadResolution.KillAdultsAndCloseWell));
                    Choice(1, zh ? "引兽归岭，出钱走长路" : "Beasts to the ridge; long road",
                        present && canChooseRoad(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad));
                    Choice(2, zh ? "保住听雨壁，石匠另找石场" : "Save the wall; quarry moves",
                        present && canChooseRoad(ST04RoadResolution.PreserveRainWallAndCloseRoad));
                    break;
                default:
                    heading.text = zh ? "钟岭 · 安静的钟" : "ECHO VALLEY — THE QUIET BELL";
                    body.text = zh
                        ? "山风从谷口吹出来。废钟没有再响。"
                        : "Wind blows out of the valley mouth. The old bell does not ring again.";
                    break;
            }

            if (pager != null)
                pager.Sync();
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].gameObject.activeSelf && buttons[i].interactable)
                {
                    KeepFocus(buttons[i]);
                    break;
                }
            }
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null)
            {
                pager.Sync();
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                    choice = pager.NextButton;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        // What the player finds at the clue they have just looked at.
        private static string ClueFinding(ST04RoadClue clue, bool zh)
        {
            switch (clue)
            {
                case ST04RoadClue.SlippedClawsAtOldBellRope:
                    return zh
                        ? "废钟的钟绳边上，泥里有一道一道的爪痕，反复打滑，像是有什么东西扑上去够钟绳，够了好几次。"
                        : "By the old bell's rope the mud is scored with claw marks, slipping again and again, as if something leapt for the rope and missed, many times over.";
                case ST04RoadClue.HoofprintsTurningToRockCrack:
                    return zh
                        ? "骡蹄印走到一半，突然转了向，直直地冲着岩壁上的一道裂隙去了。"
                        : "Halfway along, the mule's hoofprints swerve and head straight for a crack in the rock face.";
                default:
                    return zh
                        ? "岩壁上的苔藓，只有钟响的那一侧被震落了，另一侧还是好好的。"
                        : "The moss on the rock face has been shaken loose only on the side facing the bell. The other side is untouched.";
            }
        }

        // How the party came into the valley, if the player chose it here.
        private string EntryScene(bool zh)
        {
            if (!lastEntry.HasValue)
                return string.Empty;
            switch (lastEntry.Value)
            {
                case ST04ValleyEntry.SurveyEchoesFromRidge:
                    return zh
                        ? "站在高处，山谷像一只摊开的手掌。桑荆轻轻摇了一下铃，铃声在谷底撞了几回，钻进东边一道岩缝。过了一会儿，岩缝里传出一声一模一样的铃响。孟茴的脸白了。\n" +
                          "你们顺着岩缝摸下去。借声兽扑出来的时候，你们已经占好了位置。你和桑荆把它缠在狭道口，孟茴贴着岩壁绕到后面去找人。\n"
                        : "From the high ground the valley lies open like a palm. Sang Jing gives the bell one light shake. The sound drops, knocks about the valley floor and slips into a crack on the east side. A moment later the crack rings back, the very same note. Meng Hui goes pale.\n" +
                          "You work your way down along the crack. When the echo beast lunges, you are already in position. You and Sang Jing pin it at the narrows while Meng Hui edges along the rock to find the missing surveyors.\n";
                case ST04ValleyEntry.EnterQuietly:
                    return zh
                        ? "你按住桑荆的铃。三个人放轻脚步摸进谷里，只听得见水声和自己的呼吸。借声兽扑出来的时候，离你们只有几步。\n"
                        : "You put your hand over Sang Jing's bell. The three of you creep into the valley, hearing nothing but water and your own breath. When the echo beast lunges, it is only a few steps away.\n";
                default:
                    return zh
                        ? "桑荆摇着铃走在前头。铃一响，谷底就有东西应了一声，一模一样。借声兽扑出来的时候，正冲着铃声来。\n"
                        : "Sang Jing walks ahead, ringing. With every ring something on the valley floor answers, note for note. When the echo beast lunges, it comes straight for the bell.\n";
            }
        }

        // How the party got past the guard beast, if the player did it here.
        private string ChamberEntryScene(bool zh)
        {
            if (!lastChamber.HasValue)
                return string.Empty;
            switch (lastChamber.Value)
            {
                case ST04ChamberEntry.LureWithBell:
                    return zh
                        ? "你用包了一半的铃牵着它，让它追着声音经过侧廊，从你们身边擦过去，走远了。\n"
                        : "With the bell half muffled you lead it on, letting it chase the sound down the side gallery. It brushes past you and is gone.\n";
                case ST04ChamberEntry.ClearGuardBeast:
                    return zh
                        ? "守路的那只兽倒在通道口，不再动了。\n"
                        : "The guard beast lies still across the mouth of the passage.\n";
                default:
                    return zh
                        ? "你们拆开通风栅，从石缝里一个接一个挤了进去。\n"
                        : "You pry the vent grate loose and squeeze through the gap one by one.\n";
            }
        }

        private bool SoundEvidenceComplete()
        {
            return world.ClearContinuousEchoAttractsBeasts &&
                world.LowVoicesDoNotAttractBeasts &&
                world.WetBellLosesBeastTarget &&
                world.AncientRainAmplifierIdentified &&
                world.QuarryWaterDiversionConfirmed;
        }

        private void Choice(int index, string label, bool enabled)
        {
            labels[index].text = label;
            buttons[index].gameObject.SetActive(true);
            buttons[index].interactable = enabled && !submitting;
        }

        private void OnClick(int index)
        {
            if (disposed || submitting || CanvasDestroyed() ||
                index < 0 || index >= buttons.Length ||
                !buttons[index].IsActive() ||
                !buttons[index].IsInteractable() ||
                !world.AtValley || !world.SangJingAndMengHuiPresent)
                return;
            submitting = true;
            try
            {
                switch (session.Phase)
                {
                    case ST04EchoValleyPhase.InspectEmptyMuleCart:
                        var clue = (ST04RoadClue)(index + 1);
                        if (world.HasInspected(clue) && session.TryInspectClue(clue))
                            lastClue = clue;
                        break;
                    case ST04EchoValleyPhase.ChooseValleyEntry:
                        var entry = (ST04ValleyEntry)(index + 1);
                        if (world.HasEnteredVia(entry) && session.TryChooseEntry(entry))
                            lastEntry = entry;
                        break;
                    case ST04EchoValleyPhase.RescueSurveyors:
                        if (index == 0)
                            session.TryRescueSurveyors(world.SurveyorsActuallyRescued);
                        break;
                    case ST04EchoValleyPhase.VerifyEchoBehavior:
                        if (index == 0 && SoundEvidenceComplete())
                            session.TryVerifySoundAndRainMechanism(
                                world.ClearContinuousEchoAttractsBeasts,
                                world.LowVoicesDoNotAttractBeasts,
                                world.WetBellLosesBeastTarget,
                                world.AncientRainAmplifierIdentified,
                                world.QuarryWaterDiversionConfirmed);
                        break;
                    case ST04EchoValleyPhase.EnterInnerChamber:
                        var chamber = (ST04ChamberEntry)(index + 1);
                        if (world.HasEnteredChamberVia(chamber) &&
                            session.TryEnterInnerChamber(chamber))
                            lastChamber = chamber;
                        break;
                    case ST04EchoValleyPhase.MarkAlliesAndOpenDrain:
                        if (index == 0)
                            session.TryOpenDrain(world.CompanionsMarkedBeforeDrain,
                                world.DrainActuallyOpened);
                        break;
                    case ST04EchoValleyPhase.HandleBeasts:
                        var beast = (ST04BeastHandling)(index + 1);
                        if (world.HasResolvedBeastsAs(beast))
                            session.TryResolveBeasts(beast);
                        break;
                    case ST04EchoValleyPhase.DecideRoadAndRainWall:
                        var resolution = (ST04RoadResolution)(index + 1);
                        if (canChooseRoad(resolution))
                            onRoadChoice?.Invoke(resolution);
                        break;
                }
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
            }
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onRoadChoice = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null)
                    buttons[i].onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
