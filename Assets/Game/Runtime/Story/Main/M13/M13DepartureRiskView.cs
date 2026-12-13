using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M13 approach route selection
    /// and A Yuan high-risk consent gating. Enforces SCENE_SCRIPT_M13.md rules:
    /// Route B/C stay disabled until safety preparation is complete or both
    /// Qi Que's warning and explicit risk consent are recorded, and Route B
    /// also requires the 3-bell reverse-signal agreement.
    /// Before anything is decided, the summary first plays the companion
    /// scene (SCENE_SCRIPT_M13.md section 1) with only the companions the
    /// player's earlier choices kept; after that it shows only the latest
    /// answer, so the reader is never sent back through the opening.
    /// </summary>
    public sealed class M13DepartureRiskView : IDisposable
    {
        private static readonly Color LockedRouteInk = new Color(0.98f, 0.80f, 0.53f, 1f);

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private readonly Text heading;
        private readonly Text summary;
        private readonly Button completePrepButton;
        private readonly Text completePrepLabel;
        private readonly Button agreeThreeBellsButton;
        private readonly Text agreeThreeBellsLabel;
        private readonly Button acceptRiskConsentButton;
        private readonly Text acceptRiskConsentLabel;
        private readonly Button routeAButton;
        private readonly Text routeALabel;
        private readonly Button routeBButton;
        private readonly Text routeBLabel;
        private readonly Button routeCButton;
        private readonly Text routeCLabel;
        private readonly M13DepartureRiskSession session;
        private readonly M13CompanionPresence companions;
        private readonly int openingTableState;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;
        private Action<M13ApproachRoute> onDepartureRequested;
        private Func<bool> onPreparationVerificationRequested;
        private bool answered;
        private bool submitting;
        private bool disposed;

        public M13DepartureRiskSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Summary => summary;
        public RpgDialoguePager Pager => pager;
        public M13CompanionPresence Companions => companions;
        /// <summary>True until the player answers (or the table's state moves on).</summary>
        public bool ShowsCompanionScene => !answered;
        public Button CompletePrepButton => completePrepButton;
        public Button AgreeThreeBellsButton => agreeThreeBellsButton;
        public Button AcceptRiskConsentButton => acceptRiskConsentButton;
        public Button RouteAButton => routeAButton;
        public Button RouteBButton => routeBButton;
        public Button RouteCButton => routeCButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M13DepartureRiskView(
            Transform parent,
            M13DepartureRiskSession session,
            Action<M13ApproachRoute> onDepartureRequested,
            M13CompanionPresence companions = default,
            Func<bool> onPreparationVerificationRequested = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onDepartureRequested = onDepartureRequested ??
                throw new ArgumentNullException(nameof(onDepartureRequested));
            this.onPreparationVerificationRequested = onPreparationVerificationRequested;
            this.companions = companions;
            openingTableState = TableState();

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M13 departure risk canvas", 140).gameObject;

            var holder = new GameObject("M13 departure bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M13 departure border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M13 departure backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            summary = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 28f), new Vector2(842f, 110f), ink);
            summary.alignment = TextAnchor.UpperLeft;
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;

            completePrepButton = RpgUiTheme.CreateButton(
                panel, "M13 complete prep", new Vector2(-282f, -55f),
                new Vector2(272f, 34f), 14, out completePrepLabel);
            completePrepButton.onClick.AddListener(HandleCompletePrep);

            agreeThreeBellsButton = RpgUiTheme.CreateButton(
                panel, "M13 agree three bells", new Vector2(0f, -55f),
                new Vector2(272f, 34f), 14, out agreeThreeBellsLabel);
            agreeThreeBellsButton.onClick.AddListener(HandleAgreeThreeBells);

            acceptRiskConsentButton = RpgUiTheme.CreateButton(
                panel, "M13 accept risk consent", new Vector2(282f, -55f),
                new Vector2(272f, 34f), 14, out acceptRiskConsentLabel);
            acceptRiskConsentButton.onClick.AddListener(HandleAcceptRiskConsent);

            routeAButton = RpgUiTheme.CreateButton(
                panel, "M13 route A", new Vector2(-282f, -99f),
                new Vector2(272f, 36f), 14, out routeALabel);
            routeAButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteASupervisedCivilian));

            routeBButton = RpgUiTheme.CreateButton(
                panel, "M13 route B", new Vector2(0f, -99f),
                new Vector2(272f, 36f), 14, out routeBLabel);
            routeBButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteBBellTowerAssault));

            routeCButton = RpgUiTheme.CreateButton(
                panel, "M13 route C", new Vector2(282f, -99f),
                new Vector2(272f, 36f), 14, out routeCLabel);
            routeCButton.onClick.AddListener(() =>
                HandleConfirmRoute(M13ApproachRoute.RouteCOldCanalNightRun));

            // The companion scene is read a page at a time at the summary's
            // own size; the six choices wait for the last page. The heading
            // names the chart table and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(summary, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Qi Que", "祁雀", "Shen Li", "沈砾", "Oulin", "欧林",
                "A Yuan", "阿鸢");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Preserve the original 78px reading area and reserve 32px
            // for the pager above the two repositioned choice rows.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(completePrepButton, agreeThreeBellsButton,
                acceptRiskConsentButton, routeAButton, routeBButton, routeCButton);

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
            if (portraitLayout == portrait) return;
            portraitLayout = portrait;

            float height = portrait ? 940f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            SetRect(heading.rectTransform, 0f, portrait ? 421f : 102f, 842f, portrait ? 54f : 28f);
            SetType(heading, portrait ? 32 : 19);
            SetRect(summary.rectTransform, 0f, portrait ? 248f : 28f, 842f, portrait ? 274f : 110f);
            SetType(summary, portrait ? 29 : 15);

            // Keep the consent action in the preparation group, clear of the
            // actual departure buttons. It never moves when it becomes visible.
            PlaceAction(completePrepButton, completePrepLabel, 0, false);
            PlaceAction(agreeThreeBellsButton, agreeThreeBellsLabel, 1, false);
            PlaceAction(acceptRiskConsentButton, acceptRiskConsentLabel, 2, false);
            PlaceAction(routeAButton, routeALabel, 0, true);
            PlaceAction(routeBButton, routeBLabel, 1, true);
            PlaceAction(routeCButton, routeCLabel, 2, true);

            var nextRect = (RectTransform)pager.NextButton.transform;
            // Extend the portrait hit target downward: the printed page and
            // non-raycast caption keep their former positions.
            nextRect.pivot = portrait ? new Vector2(0.5f, 53f / 72f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(124f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(4f, 30f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-4f, 0f) : new Vector2(-10f, -2f);
            RefreshNightRouteLabels(RpgUiLocalization.Language == RpgUiLocalization.Chinese);
            pager.Sync();
        }

        private void PlaceAction(Button button, Text text, int column, bool departure)
        {
            float x = portraitLayout ? 0f : -282f + 282f * column;
            // Lower only the preparation group to leave a clear gap under Next.
            float y = portraitLayout ? (departure ? -244f - 84f * column : 28f - 88f * column)
                : departure ? -99f : -55f;
            SetRect((RectTransform)button.transform, x, y, portraitLayout ? 842f : 272f,
                portraitLayout ? 72f : departure ? 36f : 34f);
            SetType(text, portraitLayout ? 28 : 14);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text text, int size)
        {
            text.fontSize = size;
            text.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;

            // Once the table has moved on (a choice made, or Qi Que's
            // warning delivered), show only that answer: a changed text
            // pages from the top, and the opening must not be read again.
            if (!answered && TableState() != openingTableState)
                answered = true;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = summary.font = completePrepLabel.font = agreeThreeBellsLabel.font =
                acceptRiskConsentLabel.font = routeALabel.font = routeBLabel.font =
                routeCLabel.font = font;

            heading.text = zh
                ? "出发以前 · 祁雀的海图桌"
                : "BEFORE WE SAIL · QI QUE'S CHART TABLE";

            // What the chart table shows tonight, told by the people at it.
            string riskLine;
            if (session.SafetyPreparationComplete)
                riskLine = zh
                    ? "六项准备都核完了。钟楼的信号绳、运渠口的闸，谁去守，背后都有人手和接应船，阿鸢能平安回来。"
                    : "All six preparations are checked. Whoever holds the bell-tower rope or the canal gate has crews and relief boats behind them, and A Yuan will come back safe.";
            else if (!session.QiQueWarningGiven)
                riskLine = zh
                    ? "海图上，钟楼的信号绳和运渠口的那道闸，还没有人能接应。白天进广场的路走得通；另外两条，得先把人手和接应补齐。"
                    : "On the chart, nobody can yet back up the bell-tower signal rope or the canal gate. The daytime road through the square is open; the other two need crews and relief boats first.";
            else if (!session.ExplicitHighRiskConsent)
                riskLine = zh
                    ? RpgChoiceConsequences.Pick(
                        "祁雀：“这两处，我的人里会有人回不来。”\n阿鸢靠在门框上。\n阿鸢：“这趟回来我要把第三段唱完。”\n接应不齐就让他去守，这一趟谁也保不住他。",
                        "祁雀：“这两处，我的人里会有人回不来。”\n阿鸢靠在门框上。\n阿鸢：“这趟回来我要把第三段唱完。”\n接应不齐就让他去守，他可能重伤离船，也可能再也回不来。")
                    : RpgChoiceConsequences.Pick(
                        "Qi Que: \"At those two places, some of my people won't come back.\"\nA Yuan leans in the doorway.\nA Yuan: \"I'll finish the third verse.\"\nWithout full backup, no one can promise A Yuan makes it back.",
                        "Qi Que: \"At those two places, some of my people won't come back.\"\nA Yuan leans in the doorway.\nA Yuan: \"I'll finish the third verse.\"\nWithout full backup, A Yuan may leave the ship badly injured, or never return.");
            else
                riskLine = zh
                    ? RpgChoiceConsequences.Pick(
                        "你对祁雀说你听明白了：接应不齐，这一趟谁也保不住阿鸢。祁雀没有再说什么，在名册上做了个记号。",
                        "你对祁雀说你听明白了：接应不齐，阿鸢去守，他可能重伤离船，也可能再也回不来。祁雀没有再说什么，在名册上做了个记号。")
                    : RpgChoiceConsequences.Pick(
                        "You have told Qi Que you understand: without full backup, no one can promise A Yuan makes it back. She makes a mark in her roster.",
                        "You have told Qi Que you understand: without full backup, A Yuan may leave the ship badly injured, or never return. She makes a mark in her roster.");
            string bellLine = session.ThreeBellReverseSignalAgreed
                ? (zh ? "三声钟改作“开门”的暗号，已经告诉了船队和关里接应的人。"
                      : "Three bells now mean \"open the gate,\" and the convoy and your people inside the pass know it.")
                : (zh ? "三声钟的新暗号还没告诉船队和关里的人；夜里去夺钟楼之前，得先约好。"
                      : "No one in the convoy or the pass knows a three-bell \"open\" signal yet; agree on one before any night move.");
            string answer = riskLine + "\n" + bellLine;
            summary.text = answered ? answer : CompanionScene(zh) + "\n" + answer;

            completePrepLabel.text = zh ? "核验六项准备" : "Verify all six preparations";
            agreeThreeBellsLabel.text = zh ? "把三声钟约成“开门”暗号" : "Make three bells mean 'open'";
            acceptRiskConsentLabel.text = zh ? "“我明白，让阿鸢去守。”" : "\"I understand. Let A Yuan hold it.\"";
            routeALabel.text = zh ? "白天进广场（监督移交）" : "By day, through the square";

            bool open = !session.IsDeparted && !submitting;
            completePrepButton.gameObject.SetActive(!session.IsDeparted);
            completePrepButton.interactable = open && !session.SafetyPreparationComplete &&
                onPreparationVerificationRequested != null;

            agreeThreeBellsButton.gameObject.SetActive(!session.IsDeparted);
            agreeThreeBellsButton.interactable = open && !session.ThreeBellReverseSignalAgreed;

            bool showConsent = !session.IsDeparted &&
                !session.SafetyPreparationComplete &&
                session.QiQueWarningGiven;
            acceptRiskConsentButton.gameObject.SetActive(showConsent);
            acceptRiskConsentButton.interactable = open && showConsent && !session.ExplicitHighRiskConsent;

            routeAButton.gameObject.SetActive(!session.IsDeparted);
            routeAButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteASupervisedCivilian);

            routeBButton.gameObject.SetActive(!session.IsDeparted);
            routeBButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault);

            routeCButton.gameObject.SetActive(!session.IsDeparted);
            routeCButton.interactable = open &&
                session.CanConfirmDeparture(M13ApproachRoute.RouteCOldCanalNightRun);
            RefreshNightRouteLabels(zh);

            if (open)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(routeAButton));
            if (pager != null)
                pager.Sync();
        }

        // Colour alone should not stand between the player and the route state.
        private void RefreshNightRouteLabels(bool zh)
        {
            string unavailable = portraitLayout ? (zh ? "（未解锁）" : " [locked]") : string.Empty;
            routeBLabel.text = (zh ? "夜里夺钟楼" : "By night, take the bell tower") +
                (routeBButton.interactable ? string.Empty : unavailable);
            routeCLabel.text = (zh ? "旧运渠夜航，绕去镜湾" : "Night run up the old canal") +
                (routeCButton.interactable ? string.Empty : unavailable);
            routeBLabel.color = portraitLayout && !routeBButton.interactable ? LockedRouteInk : RpgUiTheme.CardInkColor;
            routeCLabel.color = portraitLayout && !routeCButton.interactable ? LockedRouteInk : RpgUiTheme.CardInkColor;
        }

        // SCENE_SCRIPT_M13.md section 1: only the companions the player's
        // choices kept speak. Without Shen Li no one takes the sluices and
        // machinery in her name; without Oulin he says nothing; he speaks
        // of taking Ruiya home only if she was brought out. Xiaoqi and
        // Tao Ji have no fact that they are here, so neither is written in.
        private string CompanionScene(bool zh)
        {
            var lines = new List<string>();
            if (zh)
            {
                lines.Add("傍晚。出发前的船坞。");
                lines.Add("潮水退了一半，船坞里的木桩露出一截长满藤壶的根。几条船并排泊着，船工们在甲板上收帆、绕缆，有人在补一面旧帆，针穿过帆布的声音一下一下的。");
                lines.Add("你把愿意来的人请到船坞尽头的棚子底下。没有桌子，大家就围着一只倒扣的木箱坐。木箱上放着一壶茶，没有人去倒。");
                lines.Add("这一趟要进回澜关。去之前，每个人都要把自己愿意负责的部分说清楚，也把底线说清楚。");
                if (companions.ShenLiPresent)
                {
                    lines.Add("沈砾第一个开口。她一边说，一边把工具袋里的东西一样一样倒出来，摆在膝盖上，又一样一样装回去。");
                    lines.Add("沈砾：“旧运渠的水闸和关内的机械交给我。我把话说在前面：我之后想留着工坊的计划，而且我不接受拿工匠和伤员去填路的命令。”");
                    lines.Add("她说完，把最后一把扳手塞回袋里，扎紧了口。");
                }
                lines.Add("祁雀拿着船工名册，翻到折了角的那一页。");
                lines.Add("祁雀：“船工们商量过了，愿意跟你跑这一趟。但我的船负荷有上限，哪条水道能进、哪条不能硬闯，得按我的吃水线来。”");
                lines.Add("她把名册合上，压在膝盖底下。");
                if (companions.OulinPresent)
                {
                    lines.Add("欧林坐在最外边，手里擦着开锁的工具，一根一根地擦，擦完了对着光看一眼。");
                    lines.Add("欧林：“我代表自愿跟来的工匠与家属出力，不替全体东岸人发言。”");
                    if (companions.RuiyaRescued)
                    {
                        lines.Add("他停了一下，把最后一根工具收进皮套里。");
                        lines.Add("欧林：“干完这一场，我要带蕊亚回家吃饭。”");
                    }
                    else
                    {
                        lines.Add("他把最后一根工具收进皮套里。");
                        if (companions.RuiyaOutcome == M09RuiyaOutcome.Deferred ||
                            companions.RuiyaOutcome == M09RuiyaOutcome.NotRescued)
                            lines.Add("欧林：“接应的事还没办完。等这趟结束，我再去落实。”");
                    }
                }
                lines.Add("阿鸢坐在船舷上，晃着两条腿，拨了一下弦，没有唱。");
                lines.Add("所有人都说完了，看着你。");
            }
            else
            {
                lines.Add("Evening. The boatyard, before we sail.");
                lines.Add("The tide is half out, baring the barnacle-crusted feet of the pilings. A few boats lie side by side. Crews are furling sails and coiling lines on deck; someone is patching an old sail, the needle going through the canvas one stitch at a time.");
                lines.Add("Under the shed at the far end of the yard, you gather everyone who has agreed to come. There's no table, so they sit around an upturned crate. There's a pot of tea on it. Nobody pours.");
                lines.Add("This run goes into Huilan Pass. Before it does, each of them has to say plainly what they'll take on, and where they draw the line.");
                if (companions.ShenLiPresent)
                {
                    lines.Add("Shen Li speaks first. As she talks, she empties her tool bag onto her knees piece by piece, then packs it all back in, one piece at a time.");
                    lines.Add("Shen Li: \"The sluices on the old canal and the machinery inside the pass are mine. I'll say this up front: afterward, I'm keeping my plans for the workshop. And I won't follow any order that spends craftsmen or the wounded to clear the way.\"");
                    lines.Add("When she's done, she shoves the last wrench back into the bag and cinches it shut.");
                }
                lines.Add("Qi Que has the crew roster open to a dog-eared page.");
                lines.Add("Qi Que: \"The crews talked it over, and they'll make this run with you. But my ships can only carry so much. Which channels we can enter and which we don't force, we go by my draft.\"");
                lines.Add("She closes the roster and tucks it under her knee.");
                if (companions.OulinPresent)
                {
                    lines.Add("Oulin sits at the outer edge, wiping down his lockpicks one by one and holding each up to the light.");
                    lines.Add("Oulin: \"I'm here for the craftsmen and families who chose to come. I don't speak for the whole east shore.\"");
                    if (companions.RuiyaRescued)
                    {
                        lines.Add("He pauses, then slides the last pick into its leather case.");
                        lines.Add("Oulin: \"When this is done, I'm going to take Ruiya home for dinner.\"");
                    }
                    else
                    {
                        lines.Add("He slides the last pick into its leather case.");
                        if (companions.RuiyaOutcome == M09RuiyaOutcome.Deferred ||
                            companions.RuiyaOutcome == M09RuiyaOutcome.NotRescued)
                            lines.Add("Oulin: \"The rescue still needs arranging. After this run, I’ll see to it.\"");
                    }
                }
                lines.Add("A Yuan sits on the gunwale, swinging his legs. He plucks a string once and doesn't sing.");
                lines.Add("Everyone has had their say. They're all looking at you.");
            }
            return string.Join("\n", lines);
        }

        // The table's state at a glance; any change means the player has
        // moved past the companion scene.
        private int TableState()
        {
            return (session.SafetyPreparationComplete ? 1 : 0) |
                (session.QiQueWarningGiven ? 2 : 0) |
                (session.ExplicitHighRiskConsent ? 4 : 0) |
                (session.ThreeBellReverseSignalAgreed ? 8 : 0) |
                (session.IsDeparted ? 16 : 0);
        }

        // Read on before choosing: while the summary has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            pager.Sync();
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        private void HandleCompletePrep()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!completePrepButton.IsActive() || !completePrepButton.IsInteractable()) return;
            if (onPreparationVerificationRequested == null)
                return;
            if (onPreparationVerificationRequested())
                answered = true;
            Refresh();
        }

        private void HandleAgreeThreeBells()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!agreeThreeBellsButton.IsActive() || !agreeThreeBellsButton.IsInteractable()) return;
            answered = true;
            session.AgreeThreeBellReverseSignal();
            Refresh();
        }

        private void HandleAcceptRiskConsent()
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            if (!acceptRiskConsentButton.IsActive() || !acceptRiskConsentButton.IsInteractable()) return;
            if (session.TryAcceptHighRiskConsent())
            {
                answered = true;
                Refresh();
            }
        }

        private void HandleConfirmRoute(M13ApproachRoute route)
        {
            if (disposed || submitting || session.IsDeparted || IsDestroyedExternally()) return;
            Button routeButton;
            switch (route)
            {
                case M13ApproachRoute.RouteASupervisedCivilian: routeButton = routeAButton; break;
                case M13ApproachRoute.RouteBBellTowerAssault: routeButton = routeBButton; break;
                case M13ApproachRoute.RouteCOldCanalNightRun: routeButton = routeCButton; break;
                default: return;
            }
            if (!routeButton.IsActive() || !routeButton.IsInteractable() ||
                !session.CanConfirmDeparture(route)) return;

            answered = true;
            submitting = true;
            Refresh();
            try
            {
                onDepartureRequested?.Invoke(route);
                if (session.IsDeparted)
                    onDepartureRequested = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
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
            return canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                pager == null || pager.NextButton == null || nextLabel == null || heading == null ||
                summary == null || completePrepButton == null || completePrepLabel == null ||
                agreeThreeBellsButton == null || agreeThreeBellsLabel == null ||
                acceptRiskConsentButton == null || acceptRiskConsentLabel == null ||
                routeAButton == null || routeALabel == null ||
                routeBButton == null || routeBLabel == null ||
                routeCButton == null || routeCLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDepartureRequested = null;
            onPreparationVerificationRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            if (completePrepButton != null) completePrepButton.onClick.RemoveAllListeners();
            if (agreeThreeBellsButton != null) agreeThreeBellsButton.onClick.RemoveAllListeners();
            if (acceptRiskConsentButton != null) acceptRiskConsentButton.onClick.RemoveAllListeners();
            if (routeAButton != null) routeAButton.onClick.RemoveAllListeners();
            if (routeBButton != null) routeBButton.onClick.RemoveAllListeners();
            if (routeCButton != null) routeCButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
