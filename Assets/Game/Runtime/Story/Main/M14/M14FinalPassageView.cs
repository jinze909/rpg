using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public readonly struct M14CivilianCounts
    {
        public M14CivilianCounts(int departing, int staying, int undecided)
        {
            Departing = departing;
            Staying = staying;
            Undecided = undecided;
        }

        public int Departing { get; }
        public int Staying { get; }
        public int Undecided { get; }
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M14 ("同一个海峡，不同的进场").
    /// Drives the M13-confirmed route execution (A/B/C), voluntary civilian exit
    /// verification, and A Yuan position settlement (exposing high-risk outcomes
    /// only when M13 recorded incomplete prep + warning + explicit consent) with
    /// ZH/EN localization.
    /// </summary>
    public sealed class M14FinalPassageView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly M14FinalPassageSession session;
        private readonly Func<bool> validSupervisionCredentials;
        private readonly Func<bool> validPortGuarantee;
        private readonly Func<bool> threeOpenDoorBellsRung;
        private readonly Func<bool> fogRelayCompleted;
        private readonly Func<bool> fogMasteryBonusAvailable;
        private readonly Func<M14CivilianCounts> readCivilianCounts;
        private Action<M14AyuanOutcome> onAyuanSubmitted;
        private enum RouteBlock { None, Supervision, PortGuarantee, BothAuthorizations, Bells, FogRelay }
        private RouteBlock routeBlock;
        private bool submitting;
        private bool handlingChoice;
        private bool refreshing;
        private bool civilianCountsChanged;
        private bool invalidCensusRecheckPending;
        private bool civilianCountRetryBlocked;
        private M14CivilianCounts? shownCivilianCounts;
        private bool disposed;
        private bool narrowChoiceLayout;
        private RpgDialoguePager pager;

        public M14FinalPassageSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the final passage a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button RelieveLuJunButton => choiceButtons[0];
        public Button DetainLuJunButton => choiceButtons[1];
        public Button WithdrawLuJunButton => choiceButtons[2];
        public Button StopAtEscortButton => choiceButtons[0];
        public Button PursueWarehousesButton => choiceButtons[1];
        public Button CompleteFogRelayButton => choiceButtons[0];
        public Button VerifyCivilianExitButton => choiceButtons[0];
        /// <summary>Casting off when A Yuan never stood at an unsupported post.</summary>
        public Button SettleAyuanSafeButton => choiceButtons[0];
        // The last withdrawal chance has exactly the script's two outcomes
        // (SCENE_SCRIPT_M14 实现注记五), so they take the first two slots and
        // share the first one with the cast-off button of the safe path.
        public Button SettleAyuanInjuredButton => choiceButtons[0];
        public Button SettleAyuanLostButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M14FinalPassageView(
            Transform parent,
            M14FinalPassageSession session,
            Func<bool> validSupervisionCredentials,
            Func<bool> validPortGuarantee,
            Func<bool> threeOpenDoorBellsRung,
            Func<bool> fogRelayCompleted,
            Func<bool> fogMasteryBonusAvailable,
            Func<M14CivilianCounts> readCivilianCounts,
            Action<M14AyuanOutcome> onAyuanSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.validSupervisionCredentials = validSupervisionCredentials ??
                throw new ArgumentNullException(nameof(validSupervisionCredentials));
            this.validPortGuarantee = validPortGuarantee ??
                throw new ArgumentNullException(nameof(validPortGuarantee));
            this.threeOpenDoorBellsRung = threeOpenDoorBellsRung ??
                throw new ArgumentNullException(nameof(threeOpenDoorBellsRung));
            this.fogRelayCompleted = fogRelayCompleted ??
                throw new ArgumentNullException(nameof(fogRelayCompleted));
            this.fogMasteryBonusAvailable = fogMasteryBonusAvailable ??
                throw new ArgumentNullException(nameof(fogMasteryBonusAvailable));
            this.readCivilianCounts = readCivilianCounts ??
                throw new ArgumentNullException(nameof(readCivilianCounts));
            this.onAyuanSubmitted = onAyuanSubmitted ??
                throw new ArgumentNullException(nameof(onAyuanSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M14 final passage canvas", 156).gameObject;

            var holder = new GameObject("M14 final passage bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 268f);
            panel.anchoredPosition = new Vector2(0f, 144f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M14 final passage border",
                new Vector2(904f, 268f), new Color(0.56f, 0.62f, 0.50f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M14 final passage backing",
                new Vector2(900f, 264f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 21,
                new Vector2(0f, 108f), new Vector2(842f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            // Keep the top at y=90 and the bottom at y=-22, at least 40 units
            // above the choices. The shorter page wraps instead of shrinking.
            body = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(0f, 34f), new Vector2(842f, 112f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -86f),
                new Vector2(0f, -86f),
                new Vector2(282f, -86f)
            };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M14 final passage choice " + i, positions[i],
                    new Vector2(272f, 46f), 16, out choiceLabels[i]);
                choiceLabels[i].resizeTextMinSize = 14;
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The passage is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Deputy", "副手", "Supervisor", "监察人", "Yi Lei", "伊蕾", "A Yuan", "阿鸢", "Lu Jun", "陆钧");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            try
            {
                Refresh();
                if (!IsDisposed)
                    RpgUiLocalization.Changed += Refresh;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool narrow = aspect <= 0.60f;
            if (narrowChoiceLayout == narrow) return;
            narrowChoiceLayout = narrow;

            // Grow toward the top in portrait so the nameplate and the
            // paginated text can be read without moving the decision targets.
            const float wideHeight = 268f;
            const float portraitChoicesHeight = 480f;
            // Give the larger portrait Next its own vertical space without
            // reducing the body height or moving the three choice targets.
            float portraitNextSpace = narrow ? 30f : 0f;
            float height = narrow ? 552f + portraitNextSpace : wideHeight;
            float addedHalf = (height - wideHeight) * 0.5f;
            float portraitReadingGrowth = narrow ? height - portraitChoicesHeight : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, 144f + addedHalf);
            heading.rectTransform.anchoredPosition = new Vector2(0f, 108f + addedHalf);
            heading.rectTransform.sizeDelta = new Vector2(842f, narrow ? 42f : 30f);
            heading.fontSize = heading.resizeTextMaxSize = narrow ? 33 : 21;
            heading.resizeTextMinSize = narrow ? 30 : 10;

            float textHeight = narrow ? 176f : 112f;
            body.rectTransform.sizeDelta = new Vector2(842f, textHeight);
            body.rectTransform.anchoredPosition = new Vector2(0f,
                34f + addedHalf + (textHeight - 112f) * 0.5f - portraitReadingGrowth + portraitNextSpace);
            body.fontSize = body.resizeTextMaxSize = narrow ? 36 : 18;

            if (pager != null)
            {
                // Keep the pager's anchor and reserved text footer. Grow the
                // portrait control left/down so its ink occupies the footer;
                // choices are not interactable while Next is visible.
                var next = (RectTransform)pager.NextButton.transform;
                next.pivot = narrow ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
                next.sizeDelta = narrow ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
                var label = pager.NextButton.GetComponentInChildren<Text>(true);
                label.fontSize = label.resizeTextMaxSize = narrow ? 30 : 14;
                label.resizeTextForBestFit = !narrow;
            }

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                rect.anchoredPosition = narrow
                    ? new Vector2(0f, 20f - portraitReadingGrowth * 0.5f - 92f * i)
                    : new Vector2((i - 1) * 282f, -86f);
                rect.sizeDelta = narrow ? new Vector2(840f, 84f) : new Vector2(272f, 46f);
                // These short decisions need the same nominal reading size as
                // the passage on phones. Keep the original wide best-fit behavior.
                Text caption = choiceLabels[i];
                caption.fontSize = narrow ? 36 : 16;
                caption.resizeTextForBestFit = !narrow;
                caption.resizeTextMinSize = narrow ? 36 : 14;
                caption.resizeTextMaxSize = narrow ? 36 : 16;
            }
            pager?.Sync();
        }

        internal void RequireCivilianCountReview()
        {
            civilianCountsChanged = true;
            civilianCountRetryBlocked = false;
        }

        internal void NotifyCivilianCountRetryBlocked()
        {
            civilianCountRetryBlocked = true;
        }

        public void Refresh() => Refresh(null);

        private void Refresh(M14CivilianCounts? updatedCounts)
        {
            if (disposed || refreshing || IsDestroyedExternally()) return;
            refreshing = true;
            try
            {
                RefreshCore(updatedCounts);
            }
            finally
            {
                refreshing = false;
            }
        }

        private void RefreshCore(M14CivilianCounts? updatedCounts)
        {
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
                case M14Phase.RouteExecution:
                    if (session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian)
                    {
                        heading.text = zh ? "回澜关广场 · 白天" : "HUILAN SQUARE · BY DAY";
                        body.text = zh
                            ? "白天。船在回澜关的近岸码头靠稳，跳板放了下来。关城还是那座关城，钟楼立在最高处，铁栅还落在主航道里。\n广场东侧，一排军械班横在路上，枪托杵着地。领头的是那天收船票的副手。\n副手：“关里在编组。闲人不得进。”\n你说：“我不是来编组的。我是来还票的。”\n他没有让开。你得先核清监察凭证和港务担保，才能让军械班退开，让被扣的人自己决定去留。\n你还得决定如何处置陆钧。"
                            : "Day. The ship settles against the near-shore dock at Huilan Pass and the gangplank goes down. The fortress has not changed: the bell tower stands highest, and the iron grate is still down across the main channel.\nOn the east side of the square, a line of armed men blocks the way, weapons grounded on the stones. Leading them is the deputy who took the tickets that day.\nDeputy: \"The pass is forming units. No civilians beyond this point.\"\nYou say: \"I am not here to join a unit. I am here to give the tickets back.\"\nHe does not move. You must verify the supervision credentials and port guarantee before the armed men can withdraw and the people who were held can decide for themselves.\nYou must also decide how to deal with Lu Jun.";
                        ShowChoice(0, zh ? "解除陆钧的指挥" : "Relieve Lu Jun of command");
                        ShowChoice(1, zh ? "依法拘押陆钧" : "Detain Lu Jun");
                        ShowChoice(2, zh ? "让他带愿留的人出关" : "Let him leave with his volunteers");
                    }
                    else if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                    {
                        heading.text = zh ? "回澜关钟楼 · 夜里" : "HUILAN BELL TOWER · BY NIGHT";
                        body.text = zh
                            ? "夜里。你带人突入钟楼，解除了封锁的军械，一层一层冲上顶层。\n铜钟挂在梁上。你一把握住钟绳，在心里数到三。\n一、二、三。\n当——当——当——\n这一次，三声钟的意思是“开门”。你等着水面上的回应。\n底下的守军在往沿岸的仓区退。追下去，仓区就是你们的；可那要流血，要花钱修，往后的生意也要受损。"
                            : "Night. You lead your people into the bell tower, disarm the men holding it, and fight your way up, floor by floor, to the top.\nThe bronze bell hangs from the beam. You grip the bell rope and count to three in your head.\nOne. Two. Three.\nDong. Dong. Dong.\nThis time, three bells mean \"open the gate.\" You wait for the answer from the water.\nBelow, the garrison is falling back toward the shore warehouses. Chase them and the warehouses are yours; but it will cost blood, repairs, and trade for years to come.";
                        ShowChoice(0, zh ? "护送上船，到此为止" : "Escort them out, then stop");
                        ShowChoice(1, zh ? "追下去，夺下沿岸仓区" : "Pursue and take the warehouses");
                    }
                    else
                    {
                        heading.text = zh ? "旧运渠 · 雾里夜航" : "OLD CANAL NIGHT RUN";
                        bool bonusAvailable = fogMasteryBonusAvailable();
                        if (disposed || IsDestroyedExternally()) return;
                        string bonusNote = bonusAvailable
                            ? (zh ? "你在礁区学会了听雾：真人的应声慢，借声兽抢答。雾再浓，你也分得清哪一声是人。\n"
                                  : "Out on the reef you learned to listen to the fog: a real voice answers slow, the echo beast answers fast. However thick it gets, you can tell which voice is a person.\n")
                            : string.Empty;
                        body.text = (zh
                            ? "大雾。浅底船队一条接一条滑进旧运渠。领航船头的灯遮去了大半，只朝接应的一侧露出一线光。\n"
                            : "Fog. The shallow boats slip one after another into the old canal. The lead boat's lamp is shaded almost all the way round, showing a sliver of light only toward the side where help is waiting.\n") +
                            bonusNote + (zh
                            ? "领航船靠近第一条接应船，你朝雾里叫出对面船长的名字。\n雾里传来应声：“在，账上记着。”\n后面的船一条接一条，都得向近邻应“在”。一个名字接一个名字，这就是你们在雾海里的航标。"
                            : "Close to the first relief boat, you call the other captain's name into the fog.\nAn answer comes back: \"Here. It's in the ledger.\"\nBoat after boat, each one must answer its neighbor: \"Here.\" Name after name, that is your beacon through the fog.");
                        ShowChoice(0, zh ? "一船接一船应“在”，靠岸" : "Pass the names along and land");
                    }
                    // After a refused attempt, show only what just happened
                    // (a changed text would page the whole scene again).
                    if (routeBlock != RouteBlock.None)
                        body.text = RouteBlockNotice(zh);
                    FocusFirstInteractable();
                    break;

                case M14Phase.CivilianExitVerification:
                    heading.text = zh ? "谁走，谁留" : "WHO GOES, WHO STAYS";
                    M14CivilianCounts counts = updatedCounts ?? readCivilianCounts();
                    if (disposed || IsDestroyedExternally()) return;
                    shownCivilianCounts = counts;
                    string tally = zh
                        ? "册子上记着：自愿登船 " + counts.Departing + " 人，自愿留下 " + counts.Staying +
                          " 人，还有 " + counts.Undecided + " 人把票揣在怀里，等天亮再定。"
                        : "The book reads: " + counts.Departing + " departing, " + counts.Staying +
                          " staying, and " + counts.Undecided + " holding their tickets until dawn.";
                    if (!M14FinalPassageFacts.HasValidCivilianCounts(session.Departure.Route,
                        counts.Departing, counts.Staying, counts.Undecided))
                    {
                        invalidCensusRecheckPending = true;
                        // Do not narrate an established exit or offer a signature for
                        // a census the authoritative settlement rules will reject.
                        string reason = counts.Departing == 0 && counts.Staying >= 0 &&
                            counts.Undecided >= 0 &&
                            session.Departure.Route != M13ApproachRoute.RouteASupervisedCivilian
                            ? (zh ? "尚未核实有自愿离开的人安全抵达，通路还未成立。"
                                  : "No voluntary departures have been verified safe yet; the passage is not established.")
                            : (zh ? "名册人数尚未核实有效，不能签字。"
                                  : "The census is not valid yet; it cannot be signed.");
                        body.text = reason + "\n" + tally;
                        ShowChoice(0, zh ? "重新核对名册" : "Recheck the census");
                    }
                    else if (invalidCensusRecheckPending)
                    {
                        body.text = (zh ? "名册人数已更新。先重新核对，再签字。\n"
                                       : "The census has been updated. Recheck it before signing.\n") + tally;
                        ShowChoice(0, zh ? "重新核对名册" : "Recheck the census");
                    }
                    else
                    {
                        body.text = civilianCountsChanged
                            ? (zh ? "人数在你上次看过之后变了。签字以前，再核一遍新的人数。\n"
                                  : "The numbers have changed since you last looked. Review these updated numbers before you sign.\n") + tally
                            : ExitScene(zh, counts) + "\n" + tally;
                        ShowChoice(0, civilianCountsChanged
                            ? (zh ? "按新的人数签字" : "Sign for the new count")
                            : (zh ? "核对名册，签字" : "Check the book and sign"));
                    }
                    FocusFirstInteractable();
                    break;

                case M14Phase.AyuanPositionResolution:
                    if (session.Departure.CanAyuanSufferHighRiskOutcome)
                    {
                        heading.text = zh ? "阿鸢的岗位" : "A YUAN'S POST";
                        bool bellTower = session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault;
                        string post = bellTower
                            ? (zh ? "钟楼下层那根连着关门机构的信号绳边" : "the signal rope on the tower's lower floor, the one that works the gate")
                            : (zh ? "运渠口的那道闸边" : "the gate at the canal mouth");
                        body.text = zh
                            ? RouteCost(zh) + "原定撤出的时机已经错过了。阿鸢还守在" + post + "，没有走。\n你想起祁雀在海图桌前说的话：这两处，我的人里会有人回不来。\n" +
                              RpgChoiceConsequences.Pick(
                                  "你只剩最后一次选择：拼力去拉他，还是守住通路。",
                                  "你只剩最后一次选择：拼力去拉他，他能活着回来，可要重伤离船；守住通路，船能走，他回不来。")
                            : RouteCost(zh) + "The planned moment to pull out has passed. A Yuan is still at " + post + ", and he hasn't left.\nYou remember what Qi Que said at the chart table: at those two places, some of my people won't come back.\n" +
                              RpgChoiceConsequences.Pick(
                                  "One choice is left. Go all out to drag him back, or hold the passage.",
                                  "One choice is left. Go all out to drag him back, and he lives, but badly hurt, and his voyage is over. Hold the passage, and the boats get through; he doesn't come back.");
                        // The outcomes stay off the buttons and out of the line above
                        // unless the player turned on choice outcomes in the pause menu.
                        ShowChoice(0, zh
                            ? RpgChoiceConsequences.Label("拼力拉他回来", "重伤", true)
                            : RpgChoiceConsequences.Label("Drag him back", "badly hurt", false), !submitting);
                        ShowChoice(1, zh
                            ? RpgChoiceConsequences.Label("守住通路", "他回不来", true)
                            : RpgChoiceConsequences.Label("Hold the passage", "he's lost", false), !submitting);
                    }
                    else
                    {
                        heading.text = zh ? "开船" : "CASTING OFF";
                        body.text = CastOffScene(zh);
                        ShowChoice(0, zh ? "上船，走" : "All aboard. Let's go.", !submitting);
                    }
                    if (civilianCountRetryBlocked)
                        body.text = (zh
                            ? "名册人数与已开始保存的结算不一致。须恢复原核验人数才能重试，不能把两份名册混在一起。\n"
                            : "The census no longer matches the settlement already begun. Restore the previously verified counts before retrying; the two censuses cannot be mixed.\n") + body.text;
                    if (!submitting) FocusFirstInteractable();
                    break;

                case M14Phase.Completed:
                    heading.text = zh ? "离岸" : "PULLING AWAY";
                    body.text = session.VerifiedDepartingCount == 0
                        ? (zh ? "船离了岸。" : "The boats pull away.")
                        : (zh ? "船一条一条离了岸。有人把船票攥在手里，好像一松手就会被谁收走。"
                              : "The boats pull away one by one. Some passengers clutch their tickets as if someone might take them again the moment they let go.");
                    if (session.VerifiedStayingCount > 0)
                        body.text += zh ? "自愿留下的人仍握着自己的船票。" : " Those who chose to stay still have their own tickets.";
                    if (session.UndecidedHoldingTicketCount > 0)
                        body.text += zh ? "还没决定的人也保留船票，等天亮再定。" : " Those still undecided keep their tickets until dawn.";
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
                if (choiceButtons[i].IsActive() && choiceButtons[i].IsInteractable())
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || handlingChoice || refreshing || IsDestroyedExternally() ||
                index < 0 || index >= choiceButtons.Length)
                return;
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            handlingChoice = true;
            try
            {
                HandleChoiceCore(index);
            }
            finally
            {
                handlingChoice = false;
            }
        }

        private string RouteBlockNotice(bool zh)
        {
            switch (routeBlock)
            {
                case RouteBlock.Supervision:
                    return zh ? "副手翻了翻你递过去的监察副本，又推了回来。\n副手：“监察凭证没核过。没核过的，谁也不放。”\n你把副本收回怀里。核清楚了，再回到这里。"
                              : "The deputy leafs through the supervision copy you hand him, then pushes it back.\nDeputy: \"Your supervision credentials are not verified. Nobody goes through on those.\"\nYou put the copy back inside your coat. Get it verified, then come back here.";
                case RouteBlock.PortGuarantee:
                    return zh ? "副手看了一眼木匣上的印，没有伸手。\n副手：“港务担保没核过。没核过的，谁也不放。”\n你把木匣合上。核清楚了，再回到这里。"
                              : "The deputy looks at the seal on the box, and doesn't reach for it.\nDeputy: \"The port guarantee is not verified. Nobody goes through on that.\"\nYou close the box. Get it verified, then come back here.";
                case RouteBlock.BothAuthorizations:
                    return zh ? "副手看了看你手里的东西，摇了摇头。\n副手：“监察凭证没核过，港务担保也没核过。谁也不放。”\n两样都核清楚了，再回到这里。"
                              : "The deputy looks over what you are holding, and shakes his head.\nDeputy: \"No verified supervision papers, no verified port guarantee. Nobody goes through.\"\nGet both verified, then come back here.";
                case RouteBlock.Bells:
                    return zh ? "三声钟落下去，水面上没有回应。关门的铁栅一动不动。\n船队和关里的人没有回应“开门”，谁也不会动。"
                              : "The three strokes fade, and no answer comes back from the water. The iron grate hasn't moved.\nUntil the convoy and your people inside answer \"open,\" nobody will move.";
                case RouteBlock.FogRelay:
                    return zh ? "名字还没有一路传到最后一条船。\n雾里没人应“在”的那一段，谁也不敢往前靠。"
                              : "The names haven't carried through the fog to the last boat yet.\nWhere nobody has answered \"here,\" nobody dares steer any closer.";
                default:
                    return string.Empty;
            }
        }

        // Who comes to the tables, and how each route reaches them.
        private string ExitScene(bool zh, M14CivilianCounts counts)
        {
            if (session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian)
            {
                // Route A reaches this scene only after the live credentials and
                // port guarantee have passed the route gate. Do not stage it earlier.
                bool yiLei = session.YiLeiPresentWithAuthority;
                bool luJunAtPass = session.LuJunPresentAtPass;
                string verifiedEntry = yiLei
                    ? (zh
                        ? "伊蕾把监察副本一页一页摊开，港务担保也一并摊在副手面前。\n你说：“你们站在这里，他们说不出真话。请往后退，退到听不见的地方去。”\n副手把手一挥，军械班退到广场另一头的墙根底下。伊蕾收起旧军名册，让人搬来两张桌子。\n伊蕾：“一张还船票，另一张问各人的打算。”\n"
                        : "Yi Lei spreads the supervision copy page by page beside the port guarantee before the deputy.\nYou say: \"While you stand here, they cannot say what they really want. Step back, far enough that you cannot hear.\"\nThe deputy waves his hand, and his men fall back to the wall. Yi Lei puts the old military roster away and has two tables brought out.\nYi Lei: \"One to return tickets, the other to ask what each person wants.\"\n")
                    : (zh
                        ? "核验过的监察副本和港务担保摊在副手面前。\n你说：“你们站在这里，他们说不出真话。请往后退，退到听不见的地方去。”\n副手把手一挥，军械班退到广场另一头的墙根底下。监察人让人搬来两张桌子：一张还船票，一张登记各人的打算。\n"
                        : "The verified supervision copy and port guarantee are laid before the deputy.\nYou say: \"While you stand here, they cannot say what they really want. Step back, far enough that you cannot hear.\"\nThe deputy waves his hand, and his men fall back to the wall. The supervisor has two tables brought out: one to return tickets, the other to record each person's wishes.\n");
                string luJun = FormatRouteALuJun(zh, yiLei, luJunAtPass);
                // The census may legally contain no departing or undecided civilians.
                // Do not stage the standard-path boarding/deferral on those paths.
                if (counts.Departing <= 0 || counts.Undecided <= 0)
                {
                    string account = zh
                        ? "被扣的人来到登记桌前，领回自己的船票。想走、想留，还是等一等，由各人自己决定。\n"
                        : "The people who were held come to the registration tables and receive their tickets. Each decides whether to leave, stay, or wait.\n";
                    if (counts.Departing > 0)
                        account += zh ? "愿意离开的人拿着船票走向码头。\n" : "Those who choose to leave take their tickets toward the dock.\n";
                    if (counts.Undecided > 0)
                        account += yiLei
                            ? (zh ? "伊蕾：“天亮了再来。这一行给你留着。”\n" : "Yi Lei: \"Come back at first light. This line is yours.\"\n")
                            : (zh ? "监察人：“天亮了再来。这一行给你留着。”\n" : "Supervisor: \"Come back at first light. This line is yours.\"\n");
                    if (counts.Staying > 0)
                        account += zh ? "愿意留下的人也按自己的回答登记。\n" : "Those who choose to stay are recorded according to their own answers.\n";
                    return verifiedEntry + account + luJun;
                }
                return verifiedEntry + (yiLei
                    ? (zh
                        ? "被扣的人从关城的各个角落出来，排成一队。第一个走到桌前的，是个穿旧衣的人，袖口上没有蓝布。他认出自己的那张票，翻过来，又翻过去，然后站在两张桌子中间，不知道该往哪边走。\n你走过去，站在他旁边。\n你说：“票是你的。想上船，想留在岸上，跟伊蕾说。没想好，也可以先把票揣好。”\n他往码头那边望了一眼。跳板上站着一个女人，抱着一个孩子。他拿着船票走了过去，船工在跳板底下伸手把他扶了上去。\n也有人把票收进了袖子里，说想等天亮再决定。伊蕾在册子上为他留了一行空。\n伊蕾：“天亮了再来。这一行给你留着。”\n"
                        : "The people who were held come out from every corner of the pass and form a line. The first to reach the tables is a man in old clothes, no blue cloth on his sleeve. He finds his own ticket and turns it over, and over again, then stands between the two tables, not knowing which way to go.\nYou walk over and stand beside him.\nYou say: \"The ticket's yours. If you want a ship, or want to stay ashore, tell Yi Lei here. If you haven't decided, just keep the ticket somewhere safe.\"\nHe looks toward the dock. On the gangplank a woman stands with a child in her arms. He walks over with his ticket, and a sailor at the foot of the gangplank reaches out and helps him up.\nOne man tucks his ticket into his sleeve and says he would rather decide in the morning. Yi Lei leaves a line blank in the book for him.\nYi Lei: \"Come back at first light. This line is yours.\"\n")
                    : (zh
                        ? "被扣的人从关城的各个角落出来，排成一队。第一个走到桌前的，是个穿旧衣的人，袖口上没有蓝布。他认出自己的那张票，翻过来，又翻过去，然后站在两张桌子中间，不知道该往哪边走。\n你走过去，站在他旁边。\n你说：“票是你的。想上船，想留在岸上，跟这位监察人说。没想好，也可以先把票揣好。”\n他往码头那边望了一眼。跳板上站着一个女人，抱着一个孩子。他拿着船票走了过去，船工在跳板底下伸手把他扶了上去。\n也有人把票收进了袖子里，说想等天亮再决定。监察人在册子上为他留了一行空。\n监察人：“天亮了再来。这一行给你留着。”\n"
                        : "The people who were held come out from every corner of the pass and form a line. The first to reach the tables is a man in old clothes, no blue cloth on his sleeve. He finds his own ticket and turns it over, and over again, then stands between the two tables, not knowing which way to go.\nYou walk over and stand beside him.\nYou say: \"The ticket's yours. If you want a ship, or want to stay ashore, tell the supervisor here. If you haven't decided, just keep the ticket somewhere safe.\"\nHe looks toward the dock. On the gangplank a woman stands with a child in her arms. He walks over with his ticket, and a sailor at the foot of the gangplank reaches out and helps him up.\nOne man tucks his ticket into his sleeve and says he would rather decide in the morning. The supervisor leaves a line blank in the book for him.\nSupervisor: \"Come back at first light. This line is yours.\"\n")) + luJun;
            }
            if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
            {
                return session.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses
                    ? (zh ? "回应传来，铁栅升起，你掩护愿意退出的人上了船。沿岸的仓区夺下来了，伤的人正被抬回码头。你让每个被扣的人自己说：走，留下，还是继续从军。"
                          : "The grate rose at the answer, and you covered the people who wanted out as they made for the boats. The shore warehouses are taken, and the wounded are being carried back to the dock. You let everyone who was held say for themselves: leave, stay, or keep serving.")
                    : (zh ? "回应传来，铁栅升起，你掩护愿意退出的人上了船。你们没有追，只守着码头。你让每个被扣的人自己说：走，留下，还是继续从军。"
                          : "The grate rose at the answer, and you covered the people who wanted out as they made for the boats. You don't give chase; you hold the dock. You let everyone who was held say for themselves: leave, stay, or keep serving.");
            }
            return zh
                ? "船队出了运渠。镜湾的接纳点亮着灯，人一批一批下船，在登记桌前报出自己的名字。"
                : "The boats clear the canal. The lamps are lit at Jingwan's shelter, and people come ashore in batches and give their names at the registry table.";
        }

        private string FormatRouteALuJun(bool zh, bool yiLei, bool luJunAtPass)
        {
            if (luJunAtPass)
            {
                string balcony = zh
                    ? "钟楼的栏杆边，陆钧站在高处，看着人们一个一个拿回船票。"
                    : "By the bell-tower railing, Lu Jun stands above the square watching people take back their tickets one by one.";
                string custodianZh = yiLei ? "伊蕾" : "有权的监察方";
                string custodianEn = yiLei ? "Yi Lei" : "the authorized supervisory body";
                switch (session.LuJunDisposition)
                {
                    case M14LuJunDisposition.RelievedOfCommand:
                        return balcony + (zh
                            ? "下午他从钟楼下来，接受解除指挥，由" + custodianZh + "按核实的责任办理交接。"
                            : " In the afternoon he comes down from the tower to be relieved of command, with " + custodianEn + " handling the handover according to the verified responsibility.");
                    case M14LuJunDisposition.Detained:
                        return balcony + (zh
                            ? "下午他从钟楼下来，依法接受拘押，由" + custodianZh + "办理交接。"
                            : " In the afternoon he comes down from the tower to be detained under law, with " + custodianEn + " handling the custody transfer.");
                    case M14LuJunDisposition.WithdrewWithVolunteers:
                        return balcony + (zh
                            ? "下午他从钟楼下来，朝自愿留下的人点了点头，只带着本人愿意跟随他的人从另一道门退出关城。"
                            : " In the afternoon he comes down from the tower, nods to those who chose to stay, and withdraws through the other gate only with those who freely choose to follow him.");
                    default:
                        return string.Empty;
                }
            }
            switch (session.LuJunDisposition)
            {
                case M14LuJunDisposition.RelievedOfCommand:
                    return zh ? "对陆钧的处置是解除指挥，由有权的监察方按核实的责任办理交接。"
                              : "The decision is to relieve Lu Jun of command. The authorized supervisory body must handle the handover according to the verified responsibility.";
                case M14LuJunDisposition.Detained:
                    return zh ? "对陆钧的处置是依法拘押，交接由有权的监察方办理。"
                              : "The decision is to detain Lu Jun under law. The authorized supervisory body must handle the custody transfer.";
                case M14LuJunDisposition.WithdrewWithVolunteers:
                    return zh ? "对陆钧的处置是退出关城。只有本人愿意跟随他的人，才可以随他离开。"
                              : "The decision is for Lu Jun to withdraw from the pass. Only those who freely choose to follow him may leave with him.";
                default:
                    return string.Empty;
            }
        }

        // What getting through cost on this route.
        private string RouteCost(bool zh)
        {
            if (session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian)
                return zh
                    ? (session.VerifiedDepartingCount > 0 ? "傍晚。愿意离开的人已经上船。" : "傍晚。没有人选择登船，船票仍归各人所有。") + "铁栅升了起来，绞盘转动的声音从关城深处一直传到海面上。\n这一路走通了，账也记下了：你签了公开承担责任的文书，答应了军械的限制，镜湾的供给要接着还，有几处商业泊位得让出去。墙根底下的旧兵里，有人看你的眼神不一样了。\n"
                    : (session.VerifiedDepartingCount > 0 ? "Evening. Those who chose to leave are aboard. " : "Evening. Nobody chose to board; their tickets remain their own. ") + "The iron grate rises, and the grinding of the winch carries from deep inside the pass all the way out over the water.\nThe road held, and the bill is written down: you signed to take responsibility in public, accepted the arms limits, still owe Jingwan for its supplies, and must give up a few commercial berths. Among the old soldiers by the wall, some look at you differently now.\n";
            if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                return zh
                    ? "天亮了。关门还开着，最后一条船装满了人。\n这一夜的账都记下了：受伤的人，打坏的门，被三声钟惊醒的关城。" +
                      (session.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses
                          ? "夺下来的仓区要修，往后的生意也要为它付钱。\n" : "\n")
                    : "Dawn. The gate is still open, and the last boat is full.\nThe night's bill is written down: the wounded, the broken doors, a fortress woken by three bells." +
                      (session.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses
                          ? " The seized warehouses need repairs, and trade will pay for them for years.\n" : "\n");
            return zh
                ? "雾散了一些。船队把愿意离开的人分批送往镜湾。\n这条路也有它的账：借来的钱，长约的工，一家人要分几批才能团聚，晏国的官府暂时不认这些名字。可那是真的新日子。\n"
                : "The fog thins a little. The boats carry the people who chose to leave to Jingwan, batch by batch.\nThis road has its bill too: borrowed money, long labor contracts, families reunited a few at a time, and names the Yan authorities won't recognize for now. But it is a real new life.\n";
        }

        // What getting through cost, and A Yuan at the helm.
        private string CastOffScene(bool zh)
        {
            string helm = session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian
                ? (zh
                    ? "阿鸢一直坐在船尾，手扶着舵，没有下船。他把船从码头边撑开，回头朝你喊了一声。\n"
                    : "A Yuan has stayed at the stern the whole time, a hand on the tiller. He pushes the boat off the dock and turns to shout back at you.\n")
                : (zh
                    ? "接应的人都撤回了船上。阿鸢回到舵边，把手放在舵把上，回头朝你喊了一声。\n"
                    : "Everyone on the relief posts is back aboard. A Yuan returns to the helm, sets his hand on the tiller, and turns to shout back at you.\n");
            return RouteCost(zh) + helm + (zh
                ? "阿鸢：“开船了！”\n他把舵往左打了半格，船慢慢转向外海。"
                : "A Yuan: \"Casting off!\"\nHe puts the helm half a notch to port, and the boat turns slowly toward open sea.");
        }

        private bool CanApplyChoice(int index, M14Phase expectedPhase)
        {
            return !disposed && !IsDestroyedExternally() &&
                session.Phase == expectedPhase &&
                choiceButtons[index].IsActive() && choiceButtons[index].IsInteractable();
        }

        private void HandleChoiceCore(int index)
        {
            switch (session.Phase)
            {
                case M14Phase.RouteExecution:
                    if (session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian)
                    {
                        var disp = (M14LuJunDisposition)(index + 1);
                        bool credentials = validSupervisionCredentials();
                        if (!CanApplyChoice(index, M14Phase.RouteExecution)) return;
                        bool guarantee = validPortGuarantee();
                        if (!CanApplyChoice(index, M14Phase.RouteExecution)) return;
                        if (!credentials || !guarantee)
                        {
                            routeBlock = !credentials && !guarantee ? RouteBlock.BothAuthorizations
                                : !credentials ? RouteBlock.Supervision : RouteBlock.PortGuarantee;
                            Refresh();
                        }
                        else if (session.TryResolveRouteASupervisedSquare(credentials, guarantee, disp))
                            Refresh();
                    }
                    else if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                    {
                        var action = index == 0
                            ? M14BorderForceAction.StopAtEscort
                            : M14BorderForceAction.PursueAndSeizeWarehouses;
                        bool bells = threeOpenDoorBellsRung();
                        if (!CanApplyChoice(index, M14Phase.RouteExecution)) return;
                        if (!bells)
                        {
                            routeBlock = RouteBlock.Bells;
                            Refresh();
                        }
                        else if (session.TryResolveRouteBBellTowerAssault(bells, action))
                            Refresh();
                    }
                    else if (index == 0)
                    {
                        bool relay = fogRelayCompleted();
                        if (!CanApplyChoice(index, M14Phase.RouteExecution)) return;
                        bool bonus = fogMasteryBonusAvailable();
                        if (!CanApplyChoice(index, M14Phase.RouteExecution)) return;
                        if (!relay)
                        {
                            routeBlock = RouteBlock.FogRelay;
                            Refresh();
                        }
                        else if (session.TryResolveRouteCOldCanalRun(relay, bonus))
                            Refresh();
                    }
                    break;

                case M14Phase.CivilianExitVerification:
                    if (index == 0)
                    {
                        M14CivilianCounts counts = readCivilianCounts();
                        if (!CanApplyChoice(index, M14Phase.CivilianExitVerification)) return;
                        // Paging and locale changes can refresh the displayed numbers, but
                        // they cannot count as a player's recheck after an invalid census.
                        if (invalidCensusRecheckPending)
                        {
                            if (M14FinalPassageFacts.HasValidCivilianCounts(session.Departure.Route,
                                counts.Departing, counts.Staying, counts.Undecided))
                            {
                                invalidCensusRecheckPending = false;
                                civilianCountsChanged = true;
                            }
                            Refresh(counts);
                            return;
                        }
                        // Never settle a census the player has not seen.
                        if (!shownCivilianCounts.HasValue ||
                            counts.Departing != shownCivilianCounts.Value.Departing ||
                            counts.Staying != shownCivilianCounts.Value.Staying ||
                            counts.Undecided != shownCivilianCounts.Value.Undecided)
                        {
                            civilianCountsChanged = true;
                            Refresh(counts);
                            return;
                        }
                        if (session.TryVerifyCivilianExit(counts.Departing, counts.Staying, counts.Undecided))
                        {
                            civilianCountsChanged = false;
                            civilianCountRetryBlocked = false;
                            Refresh();
                        }
                    }
                    break;

                case M14Phase.AyuanPositionResolution:
                    if (submitting) return;
                    M14AyuanOutcome outcome;
                    if (session.Departure.CanAyuanSufferHighRiskOutcome)
                    {
                        if (index > 1) return;
                        outcome = index == 0
                            ? M14AyuanOutcome.SeverelyInjuredRetired
                            : M14AyuanOutcome.Lost;
                    }
                    else
                    {
                        if (index != 0) return;
                        outcome = M14AyuanOutcome.Safe;
                    }
                    submitting = true;
                    try
                    {
                        Refresh();
                        if (disposed || IsDestroyedExternally()) return;
                        onAyuanSubmitted?.Invoke(outcome);
                        if (session.IsCompleted)
                            onAyuanSubmitted = null;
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
                heading == null || body == null)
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
            onAyuanSubmitted = null;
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
