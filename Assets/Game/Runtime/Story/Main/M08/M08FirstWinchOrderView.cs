using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// M08's bottom-safe, localized first commission panel. Interacts with
    /// real winch-order state; the host confirms completion and handles Makinom
    /// chapter/save facts. A failed host callback keeps delivery retryable.
    /// </summary>
    public sealed class M08FirstWinchOrderView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private bool portraitLayout;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private readonly M08FirstWinchOrderSession session;
        private Action<M08FirstWinchOrderSession> onCompleted;
        private bool delivered;
        private bool disposed;
        // The part fetched last, so its errand plays once (presentation only).
        private M08WinchPart? lastPart;
        private readonly RpgDialoguePager pager;
        private readonly Text nextLabel;

        public M08FirstWinchOrderSession Session => session;
        public RectTransform Panel => panel;
        public Text Body => body;
        /// <summary>Reads the commission's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button PrimaryButton => choices[0];
        public Button SecondaryButton => choices[1];
        public Button ThirdButton => choices[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08FirstWinchOrderView(
            Transform parent,
            M08FirstWinchOrderSession session,
            Action<M08FirstWinchOrderSession> onCompleted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M08 first winch order canvas", 137).gameObject;

            var holder = new GameObject("M08 winch order bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panel.anchoredPosition = new Vector2(0f, 134f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 winch border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 winch backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 98f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 19f), new Vector2(842f, 114f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[] {
                new Vector2(-280f, -72f),
                new Vector2(0f, -72f),
                new Vector2(280f, -72f)
            };
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(
                    panel, "M08 winch choice " + i, positions[i],
                    new Vector2(270f, 36f), 14, out labels[i]);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M08 winch finish",
                new Vector2(0f, -110f), new Vector2(360f, 34f),
                15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // The workshop narration is read a page at a time at the body's
            // own size (no best-fit shrinking); the steps wait for the last page.
            // Each spoken line gets its own page with the speaker on the heading.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Shen Li", "沈砾", "Oulin", "欧林", "Xiaoqi", "小七", "Qi Que", "祁雀");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            pager.SpeakerPages = true;
            // Keep the original 82px reading area; reserve 32px below it for pagination.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choices);
            pager.HoldChoices(finishButton);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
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

            float addedHalf = portrait ? 12f : 0f;
            float height = portrait ? 740f + 2f * addedHalf : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height * 0.5f + 10f);

            SetRect(heading.rectTransform, 0f, portrait ? 322f + addedHalf : 98f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 120f + addedHalf : 19f, 842f, portrait ? 320f : 114f);
            SetType(body, portrait ? 29 : 15);

            for (int i = 0; i < choices.Length; i++)
            {
                float x = portrait ? 0f : -280f + 280f * i;
                float y = portrait ? (-104f - addedHalf - 86f * i) : -72f;
                SetRect((RectTransform)choices[i].transform, x, y,
                    portrait ? 842f : 270f, portrait ? 72f : 36f);
                SetType(labels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f, portrait ? -276f - addedHalf : -110f,
                portrait ? 842f : 360f, portrait ? 72f : 34f);
            SetType(finishLabel, portrait ? 28 : 15);

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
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
            heading.font = body.font = finishLabel.font = font;
            for (int i = 0; i < choices.Length; i++)
            {
                labels[i].font = font;
                choices[i].interactable = false;
                choices[i].gameObject.SetActive(false);
            }
            finishButton.interactable = false;
            finishButton.gameObject.SetActive(false);
            heading.text = zh ? "临潮旧维修铺 · 第一张订单" : "LINCHAO WORKSHOP · FIRST COMMISSION";

            switch (session.Stage)
            {
                case M08WinchOrderStage.SourceParts:
                    body.text = FormatSourcingScene(zh);
                    if (!session.HasScrapGear)
                        Show(0, zh ? "去旧货摊翻齿轮" : "Dig for a gear at the stalls");
                    if (!session.HasDockCable)
                        Show(1, zh ? "去船坞要钢索" : "Ask the dock for cable");
                    break;
                case M08WinchOrderStage.Assemble:
                    body.text = (lastPart == M08WinchPart.ScrapGear ? GearFound(zh) + "\n"
                            : lastPart == M08WinchPart.DockCable ? CableFound(zh) + "\n"
                            : string.Empty) + (zh
                        ? "齿轮、轴、一捆旧钢索，在铺子的工作台上一样一样摆开。\n沈砾：“装起来。装好了先别高兴，旧钢索得试过才算数。”"
                        : "Gear, axle and a coil of old cable are laid out one by one on the workbench.\nShen Li: \"Put it together. And don't celebrate yet. Old cable only counts once it's been tested.\"");
                    Show(0, zh ? "动手组装绞盘" : "Put the winch together");
                    break;
                case M08WinchOrderStage.TestLift:
                    bool cableLoose = session.CableTension < M08FirstWinchOrderSession.MinimumSafeTension;
                    body.text = cableLoose
                        ? (zh ? "绞盘立起来了。沈砾拨了拨钢索，皱起眉头。\n沈砾：“钢索现在偏松。你可以先收紧，也可以直接吊吊看。吊不起来也没事，拆开再修。”"
                              : "The winch is standing. Shen Li plucks the cable and frowns.\nShen Li: \"The cable is loose. Tighten it first, or just try a lift. If it slips, we take it apart and fix it.\"")
                        : (zh ? "钢索已经收紧，拨一下嗡嗡地响。\n沈砾：“行了。吊吧。”"
                              : "The cable is tight now; it hums when she plucks it.\nShen Li: \"Good. Lift.\"");
                    Show(0, zh ? "吊起重物试一试" : "Try lifting the load");
                    if (cableLoose)
                        Show(1, zh ? "先把钢索收紧" : "Tighten the cable first");
                    break;
                case M08WinchOrderStage.RepairLooseCable:
                    body.text = zh
                        ? "绞盘吭哧一声，钢索一滑，重物晃了晃，又落回地上。\n沈砾不急。她蹲下去拆开，指给你看哪里松了，哪里咬得太死。\n沈砾：“小毛病。紧一紧，再来。”"
                        : "The winch grunts, the cable slips, and the load sways and drops back to the floor.\nShen Li isn't worried. She crouches, takes it apart and shows you where it ran slack and where it bit too hard.\nShen Li: \"Small thing. Tighten it and go again.\"";
                    Show(0, zh ? "把钢索重新固定" : "Re-seat the cable");
                    break;
                case M08WinchOrderStage.Completed:
                    body.text = zh
                        ? "重物被稳稳地吊了起来，钢索一寸一寸绷紧，没有一点晃。\n欧林靠在门框上看你们折腾，伸手拨了拨铺子的门闩。\n欧林：“这个闸三分。”\n沈砾：“我给它五分。”\n欧林：“你给什么都五分。”\n沈砾：“因为我修过。”\n她拍了拍铁架，给这台小绞盘起了名字。\n沈砾：“就叫它‘债主’。因为它专门把东西拉过来。”\n第一张订单完工了，工钱正好够付铺子的押金。她心情好，顺手想把隔壁船铺的一把旧锁塞给欧林。欧林把工具袋一收，往后退了一步。\n欧林：“今天不接这单。”"
                        : "The load rises steady, the cable drawing taut inch by inch without a tremor.\nOulin, leaning in the doorway to watch, reaches over and flicks the shop's door bolt.\nOulin: \"This latch gets a three.\"\nShen Li: \"I give it a five.\"\nOulin: \"You give everything a five.\"\nShen Li: \"Because I fixed it.\"\nShe slaps the iron frame and names the little winch.\nShen Li: \"We'll call it the Creditor. It hauls things in.\"\nThe first job is done, and the pay covers the shop's deposit. In a good mood, she tries to hand Oulin an old lock from the boat shop next door. He packs up his tool bag and takes a step back.\nOulin: \"Not taking that job today.\"";
                    finishLabel.text = zh ? "收下工钱，交上押金" : "Take the pay for the deposit";
                    finishButton.gameObject.SetActive(!delivered);
                    finishButton.interactable = !delivered;
                    break;
            }

            if (pager != null)
                pager.Sync();
            if (!delivered)
            {
                Button chosen = finishButton.interactable ? finishButton : null;
                if (chosen == null)
                    for (int i = 0; i < choices.Length; i++)
                        if (choices[i].interactable) { chosen = choices[i]; break; }
                if (chosen != null)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(chosen));
            }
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

        // The morning's errands: only the step just taken plays once one is done.
        private string FormatSourcingScene(bool zh)
        {
            if (session.HasScrapGear && !session.HasDockCable)
                return GearFound(zh) + (zh
                    ? "\n沈砾：“还差一捆钢索。去船坞问问。”"
                    : "\nShen Li: \"Still need cable. Let's ask at the dock.\"");
            if (session.HasDockCable && !session.HasScrapGear)
                return CableFound(zh) + (zh
                    ? "\n沈砾：“还差个齿轮。旧货摊上肯定有。”"
                    : "\nShen Li: \"Still need a gear. The junk stalls will have one.\"");
            return zh
                ? "白天，临潮街巷。路过纪念碑的时候，小七在碑前停下，伸手摸了摸碑面上的一块。\n小七：“这一块怎么这么亮？”\n祁雀：“有人天天摸。”\n小七把手缩了回去，看了你一眼。\n沈砾借下了一间旧维修铺，墙上还挂着前一任主人留下的钩子。她接下第一张民间订单：一台小绞盘，工钱正好付铺子的押金。\n沈砾：“齿轮去旧货摊翻，钢索去船坞要。两样都得有。”"
                : "Daytime in the Linchao lanes. Passing the memorial, Xiaoqi stops and touches one patch of the stone.\nXiaoqi: \"Why is this bit so shiny?\"\nQi Que: \"Somebody touches it every day.\"\nXiaoqi pulls his hand back and glances at you.\nShen Li has rented an old repair shop; the last owner's hooks still hang on the wall. She takes her first civilian order: a small winch, and the pay will cover the shop's deposit.\nShen Li: \"Gear from the junk stalls, cable from the dock. We need both.\"";
        }

        private static string GearFound(bool zh)
        {
            return zh
                ? "你们在旧货摊上翻了一上午，翻出一个齿轮、一根轴。摊主要价太高，沈砾拿起齿轮对着光看了看。\n沈砾：“这齿崩了两颗。”\n价钱就下来了一半。"
                : "You spend the morning turning over the junk stalls and come up with a gear and an axle. The stallholder asks too much. Shen Li holds the gear up to the light.\nShen Li: \"Two teeth chipped.\"\nThe price drops by half.";
        }

        private static string CableFound(bool zh)
        {
            return zh
                ? "船坞的老师傅从库房角落拖出一捆旧钢索，还能用。"
                : "An old hand at the dock drags a coil of used cable out of a storeroom corner. It will do.";
        }

        private void Show(int index, string label)
        {
            labels[index].text = label;
            choices[index].gameObject.SetActive(true);
            choices[index].interactable = true;
        }

        private void Choose(int index)
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                index < 0 || index >= choices.Length ||
                !choices[index].IsActive() || !choices[index].IsInteractable())
                return;
            switch (session.Stage)
            {
                case M08WinchOrderStage.SourceParts:
                    if (index == 0 && session.TryAcquirePart(M08WinchPart.ScrapGear))
                        lastPart = M08WinchPart.ScrapGear;
                    if (index == 1 && session.TryAcquirePart(M08WinchPart.DockCable))
                        lastPart = M08WinchPart.DockCable;
                    break;
                case M08WinchOrderStage.Assemble:
                    if (index == 0) session.TryAssemble();
                    break;
                case M08WinchOrderStage.TestLift:
                    if (index == 0) session.TryTestLift();
                    if (index == 1) session.TryTightenCable();
                    break;
                case M08WinchOrderStage.RepairLooseCable:
                    if (index == 0) session.TryRepairLooseCable();
                    break;
            }
            Refresh();
        }

        private void Finish()
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                !session.IsCompleted || !finishButton.IsActive() || !finishButton.IsInteractable())
                return;
            // Guard against reentrant submits while keeping failed host writes retryable.
            delivered = true;
            Refresh();
            var callback = onCompleted;
            try
            {
                callback?.Invoke(session);
                onCompleted = null;
            }
            catch
            {
                if (!disposed)
                {
                    delivered = false;
                    Refresh();
                }
                throw;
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
                panelBacking == null || pager == null || pager.NextButton == null ||
                nextLabel == null || heading == null || body == null ||
                finishButton == null || finishLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] == null || labels[i] == null) return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onCompleted = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] != null) choices[i].onClick.RemoveAllListeners();
            if (finishButton != null) finishButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
