using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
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
        private readonly Font latinFont;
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
        private M14CivilianCounts? shownCivilianCounts;
        private bool disposed;
        private SoundwellDialoguePager pager;

        public M14FinalPassageSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the final passage a page at a time at full size.</summary>
        public SoundwellDialoguePager Pager => pager;
        public Button RelieveLuJunButton => choiceButtons[0];
        public Button DetainLuJunButton => choiceButtons[1];
        public Button WithdrawLuJunButton => choiceButtons[2];
        public Button StopAtEscortButton => choiceButtons[0];
        public Button PursueWarehousesButton => choiceButtons[1];
        public Button CompleteFogRelayButton => choiceButtons[0];
        public Button VerifyCivilianExitButton => choiceButtons[0];
        public Button SettleAyuanSafeButton => choiceButtons[0];
        public Button SettleAyuanInjuredButton => choiceButtons[1];
        public Button SettleAyuanLostButton => choiceButtons[2];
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

            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasObject = new GameObject("M14 final passage canvas",
                typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 156;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                SoundwellUiTheme.ReferenceWidth, SoundwellUiTheme.ReferenceHeight);
            SoundwellUiTheme.FitReferenceArea(scaler);
            canvasObject.AddComponent<GraphicRaycaster>();

            var holder = new GameObject("M14 final passage bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            SoundwellUiTheme.CreatePanel(panel, "M14 final passage border",
                new Vector2(904f, 256f), new Color(0.56f, 0.62f, 0.50f, 1f));
            SoundwellUiTheme.CreatePanel(panel, "M14 final passage backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f));
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = SoundwellUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = SoundwellUiTheme.CreateLabel(panel, 15,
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
                choiceButtons[i] = SoundwellUiTheme.CreateButton(
                    panel, "M14 final passage choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The passage is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            pager = SoundwellDialoguePager.AttachScene(body, null, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            });
            pager.HoldChoices(choiceButtons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            try
            {
                Refresh();
                if (!IsDisposed)
                    SoundwellUiLocalization.Changed += Refresh;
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
            SoundwellUiTheme.ApplyViewportAspectScale(panel, aspect);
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
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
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
                        heading.text = zh ? "M14 · 路线 A 监督移交广场" : "M14 · ROUTE A SUPERVISED SQUARE";
                        body.text = zh
                            ? "广场摆开还票桌与意愿登记桌，凭有效监察凭证与港务担保落实放行，并按证据与责任确定陆钧唯一处置结果："
                            : "Return tickets and record voluntary choices with valid supervision and port guarantees, then settle Lu Jun's single disposition:";
                        ShowChoice(0, zh ? "解除陆钧指挥并完成放行" : "Relieve Lu Jun of command");
                        ShowChoice(1, zh ? "依法拘押陆钧并完成放行" : "Detain Lu Jun");
                        ShowChoice(2, zh ? "陆钧带自愿留部退出关城" : "Lu Jun withdraws with volunteers");
                    }
                    else if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                    {
                        heading.text = zh ? "M14 · 路线 B 钟楼三声开门" : "M14 · ROUTE B BELL TOWER ASSAULT";
                        body.text = zh
                            ? "钟楼发出三声「开门」信号，才能确认封港铁栅放行。请选择放行后的行动边界："
                            : "Three opening bells from the tower signal that passage is clear. Decide what happens once the signal is verified:";
                        ShowChoice(0, zh ? "止于护送（不扩大战事）" : "Stop at escort");
                        ShowChoice(1, zh ? "追击夺占沿岸仓区" : "Pursue & seize warehouses");
                    }
                    else
                    {
                        heading.text = zh ? "M14 · 路线 C 旧运渠大雾绕行" : "M14 · ROUTE C OLD CANAL NIGHT RUN";
                        bool bonusAvailable = fogMasteryBonusAvailable();
                        if (disposed || IsDestroyedExternally()) return;
                        string bonusNote = bonusAvailable
                            ? (zh ? "（RC-04 听雾加成生效，雾中接应更稳。）" : " (RC-04 fog mastery bonus active.)")
                            : string.Empty;
                        body.text = (zh
                            ? "浅底船队挂上识别灯滑入旧运渠，一条船接一条船以名应「在」完成雾中接力，绕行前往中立城镜湾。"
                            : "Shallow boats slip into the fogged canal, relaying names one by one toward neutral Jingwan.") + bonusNote;
                        ShowChoice(0, zh ? "完成雾中名册接力并靠岸" : "Complete fog relay & land");
                    }
                    if (routeBlock != RouteBlock.None)
                        body.text += "\n" + RouteBlockNotice(zh);
                    FocusFirstInteractable();
                    break;

                case M14Phase.CivilianExitVerification:
                    heading.text = zh ? "M14 · 核实平民自愿进退人数" : "M14 · VERIFY VOLUNTARY CIVILIAN EXIT";
                    M14CivilianCounts counts = updatedCounts ?? readCivilianCounts();
                    if (disposed || IsDestroyedExternally()) return;
                    shownCivilianCounts = counts;
                    body.text = zh
                        ? "开门或挂旗不等于全员解放。当前核点：自愿登船 " + counts.Departing +
                          " 人，自愿留驻 " + counts.Staying + " 人，留票待定 " + counts.Undecided + " 人。"
                        : "Opening a gate does not auto-count liberation. Counts: " + counts.Departing +
                          " departing, " + counts.Staying + " staying, " + counts.Undecided + " holding tickets.";
                    if (civilianCountsChanged)
                        body.text += zh ? "\n名单刚有变动，请复核新人数。"
                                        : "\nThe count changed. Review these updated numbers.";
                    ShowChoice(0, civilianCountsChanged
                        ? (zh ? "确认更新后的人数" : "Confirm the updated count")
                        : (zh ? "核实登记进退人数并推进" : "Verify counts & continue"));
                    FocusFirstInteractable();
                    break;

                case M14Phase.AyuanPositionResolution:
                    heading.text = zh ? "M14 · 舵手阿鸢岗位结算" : "M14 · A YUAN POSITION SETTLEMENT";
                    if (session.Departure.CanAyuanSufferHighRiskOutcome)
                    {
                        body.text = zh
                            ? "此前在 M13 准备不足且明确接受高风险警示。请按本场固定剧情节点结算阿鸢去向并落盘："
                            : "M13 departed unprepared with explicit risk consent. Settle A Yuan's outcome and save M14:";
                        ShowChoice(0, zh ? "阿鸢安全撤回船上" : "A Yuan returns safe", !submitting);
                        ShowChoice(1, zh ? "派人救回但重伤退出" : "Rescued, severely injured", !submitting);
                        ShowChoice(2, zh ? "坚持留守没能回来" : "Held post and lost", !submitting);
                    }
                    else
                    {
                        body.text = zh
                            ? "路线 A 或 M13 安全准备已补齐，阿鸢在接应下顺利撤回船上（必安全）。确认落盘保存 M14。"
                            : "Route A or full M13 prep guarantees A Yuan returns safe. Confirm to save M14.";
                        ShowChoice(0, zh ? "确认阿鸢安全并落盘 M14" : "Confirm A Yuan safe & save M14", !submitting);
                    }
                    if (!submitting) FocusFirstInteractable();
                    break;

                case M14Phase.Completed:
                    heading.text = zh ? "M14 · 终局通路已落盘" : "M14 · FINAL PASSAGE SAVED";
                    body.text = zh
                        ? "M14 终局通路与阿鸢结果已写入记录。"
                        : "The M14 final passage and A Yuan outcome have been saved.";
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
                    SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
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
                    return zh ? "尚未核实监察凭证，不能放行。核实后可回来确认。"
                              : "The supervision credentials are not verified. Verify them before confirming passage.";
                case RouteBlock.PortGuarantee:
                    return zh ? "尚未核实港务担保，不能放行。核实后可回来确认。"
                              : "The port guarantee is not verified. Verify it before confirming passage.";
                case RouteBlock.BothAuthorizations:
                    return zh ? "还缺有效的监察凭证和港务担保。两项都核实后才能放行。"
                              : "Both the supervision credentials and port guarantee need verification before passage.";
                case RouteBlock.Bells:
                    return zh ? "尚未确认三声开门信号。不能把通路记作已打开。"
                              : "The three opening bells have not been confirmed. The passage is not yet open.";
                case RouteBlock.FogRelay:
                    return zh ? "还没有核实名册接力完成。核实后才能记作靠岸。"
                              : "The fog relay has not been verified. Confirm it before recording the landing.";
                default:
                    return string.Empty;
            }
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
                            Refresh();
                    }
                    break;

                case M14Phase.AyuanPositionResolution:
                    if (submitting) return;
                    var outcome = (M14AyuanOutcome)(index + 1);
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
            onAyuanSubmitted = null;
            SoundwellUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
