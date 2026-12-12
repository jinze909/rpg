using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// M08's optional night-dock truth conversation. No conversation starts
    /// if Shen Li has chosen another route, or before the first winch
    /// commission is confirmed. Keeps the three authored responses separate
    /// and lets the owning story host retry an uncommitted Makinom write.
    /// </summary>
    public sealed class M08DockTruthView : IDisposable
    {
        private readonly M08DockTruthSession session;
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button hearButton;
        private readonly Text hearLabel;
        private readonly Button[] responseButtons = new Button[3];
        private readonly Text[] responseLabels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private Func<M08DockTruthResponse, bool> recordResponse;
        private bool acknowledging;
        private bool portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private Text nextLabel;

        public M08DockTruthSession Session => session;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the night-dock conversation a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public RectTransform Panel => panel;
        public Button HearButton => hearButton;
        public Button FirstResponseButton => responseButtons[0];
        public Button SecondResponseButton => responseButtons[1];
        public Button ThirdResponseButton => responseButtons[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08DockTruthView(
            Transform parent,
            M08DockTruthSession session,
            Func<M08DockTruthResponse, bool> recordResponse)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.recordResponse = recordResponse ?? throw new ArgumentNullException(nameof(recordResponse));
            if (!session.CanConverse)
                throw new InvalidOperationException(
                    "M08 dock truth requires Shen Li present and the winch commission confirmed.");

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M08 dock truth canvas", 138).gameObject;

            var holder = new GameObject("M08 dock truth bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panel.anchoredPosition = new Vector2(0f, 134f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 truth border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 truth backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 98f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 20f), new Vector2(842f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            hearButton = RpgUiTheme.CreateButton(
                panel, "M08 truth hear", new Vector2(0f, -83f),
                new Vector2(418f, 38f), 15, out hearLabel);
            hearButton.onClick.AddListener(HearTruth);
            var positions = new[] {
                new Vector2(-286f, -83f),
                new Vector2(0f, -83f),
                new Vector2(286f, -83f)
            };
            for (int i = 0; i < responseButtons.Length; i++)
            {
                int choice = i;
                responseButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M08 truth reply " + i, positions[i],
                    new Vector2(280f, 38f), 14, out responseLabels[i]);
                responseButtons[i].onClick.AddListener(() => Respond(choice));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M08 truth finish", new Vector2(0f, -105f),
                new Vector2(388f, 34f), 15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // Shen Li's account is read a page at a time at the body's own
            // size (no best-fit shrinking); the replies wait for the last page.
            // Her lines get their own page with her name on the heading.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Shen Li", "沈砾");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            // Preserve the 88px reading area and give the next control its own footer.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(hearButton, finishButton);
            pager.HoldChoices(responseButtons);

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

            float height = portrait ? 760f : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 390f : 134f);

            SetRect(heading.rectTransform, 0f, portrait ? 332f : 98f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 144f : 20f, 842f, portrait ? 296f : 120f);
            SetType(body, portrait ? 29 : 15);

            SetRect((RectTransform)hearButton.transform, 0f, portrait ? -114f : -83f,
                portrait ? 842f : 418f, portrait ? 72f : 38f);
            SetType(hearLabel, portrait ? 28 : 15);

            for (int i = 0; i < responseButtons.Length; i++)
            {
                float x = portrait ? 0f : (-286f + 286f * i);
                float y = portrait ? (-114f - 86f * i) : -83f;
                SetRect((RectTransform)responseButtons[i].transform, x, y,
                    portrait ? 842f : 280f, portrait ? 72f : 38f);
                SetType(responseLabels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f, portrait ? -114f : -105f,
                portrait ? 842f : 388f, portrait ? 72f : 34f);
            SetType(finishLabel, portrait ? 28 : 15);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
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
            heading.font = body.font = hearLabel.font = finishLabel.font = font;
            foreach (var label in responseLabels) label.font = font;
            hearButton.gameObject.SetActive(false);
            hearButton.interactable = false;
            foreach (var button in responseButtons)
            {
                button.gameObject.SetActive(false);
                button.interactable = false;
            }
            finishButton.gameObject.SetActive(false);
            finishButton.interactable = false;
            heading.text = zh ? "夜里的码头 · 我一直知道，没说"
                              : "THE NIGHT DOCK · WHAT I NEVER SAID";

            Button focus = null;
            switch (session.Stage)
            {
                case M08DockTruthStage.AwaitingTruth:
                    body.text = zh
                        ? "夜里，码头上。你们并排坐在石阶上，石头还留着一点白天的热。\n她讲你不认识的矿工朋友：谁打呼噜像拉风箱，谁把半个馒头藏在鞋里藏了一个月。你讲她不知道的临潮人：姜婶的汤，小豆的台词，祁雀那一柜子难看的杯子。\n后来两个人都不说了。潮水一下一下拍着石阶。\n沈砾看着黑色的海潮，开口了。她说得很平，像在报一个早就量准了的尺寸。\n沈砾：“天亮一看，我们那岸的桥桩上挂着一截断缆。”"
                        : "Night, on the dock. You sit side by side on the stone steps, still a little warm from the day.\nShe tells you about miner friends you never met: who snored like a bellows, who hid half a bun in his shoe for a month. You tell her about Linchao people she doesn't know: Aunt Jiang's soup, Xiaodou's lines, Qi Que's cupboard of ugly cups.\nThen neither of you talks. The tide slaps the steps, again and again.\nShen Li looks out at the black water and starts to speak, flatly, like reading off a measurement she took long ago.\nShen Li: \"When it got light, there was a length of cut cable hanging off the bridge post on our bank.\"";
                    hearLabel.text = zh ? "听她说下去" : "Let her go on";
                    hearButton.gameObject.SetActive(true);
                    hearButton.interactable = true;
                    focus = hearButton;
                    break;

                case M08DockTruthStage.AwaitingResponse:
                    body.text = zh
                        ? "沈砾：“那口子我认得，工兵刀落下去就是那样。我怀疑是自己人，没敢跟你说。你当时只剩一口气。”\n她说到“那口子我认得”的时候，没有停顿，也没有看你。那不是猜。她修了这么多年的东西，刀口和烧口，一眼就分得清。"
                        : "Shen Li: \"I know that cut. That's what a sapper's blade leaves. I thought it was our own side, and I didn't dare tell you. You had one breath left in you.\"\nWhen she says \"I know that cut\" she doesn't pause, and she doesn't look at you. It isn't a guess. After all the years she has spent mending things, she can tell a blade cut from a burn at a glance.";
                    SetResponse(0, zh ? "“那你也替我做了决定。”" : "\"So you decided for me.\"");
                    SetResponse(1, zh ? "（沉默）" : "(Say nothing)");
                    SetResponse(2, zh ? "“我也是，我也怕你撑不下去。”" : "\"Me too. I was scared for you.\"");
                    focus = responseButtons[0];
                    break;

                case M08DockTruthStage.AwaitingHost:
                    switch (session.SelectedResponse.Value)
                    {
                        case M08DockTruthResponse.AngerAtBeingShielded:
                            body.text = zh
                                ? "你说：“那你也替我做了决定。你凭什么觉得我扛不住？”\n沈砾看着水面，没有躲。\n沈砾：“是。那时候你背上全是血，我怕我一说，你就把最后一口气咽下去了。往后我不替你瞒了。”\n你们坐在那里，谁也没有起身。过了很久，她把手边一块小石子丢进海里，听着它落水。"
                                : "You say: \"So you decided for me. What made you think I couldn't take it?\"\nShen Li looks at the water and doesn't dodge it.\nShen Li: \"Yes. Your back was all blood. I was afraid that if I said it, you'd let go of that last breath. I won't keep things from you anymore.\"\nYou sit there, neither of you getting up. After a long while she tosses a pebble into the sea and listens for it to land.";
                            break;
                        case M08DockTruthResponse.StaySilent:
                            body.text = zh
                                ? "你没有说话。\n沈砾也没有再解释，陪你在海风里坐了很久。潮水一下一下拍着石阶。"
                                : "You say nothing.\nShen Li doesn't explain any further. She sits with you in the sea wind for a long time while the tide slaps the steps.";
                            break;
                        case M08DockTruthResponse.AdmitSharedFear:
                            body.text = zh
                                ? "你说：“我也是。有些事，我也怕你知道了撑不下去。”\n沈砾偏过头看了你一眼，轻轻叹了口气。\n沈砾：“那咱们俩算扯平了。”"
                                : "You say: \"Me too. There are things I was afraid would break you if you knew.\"\nShen Li turns her head and looks at you, and lets out a quiet sigh.\nShen Li: \"Then we're even, you and me.\"";
                            break;
                    }
                    finishLabel.text = zh ? "起身，往回走" : "Get up and head back";
                    finishButton.gameObject.SetActive(true);
                    finishButton.interactable = !acknowledging;
                    if (!acknowledging)
                        focus = finishButton;
                    break;

                case M08DockTruthStage.Completed:
                    body.text = zh ? "潮水退下去一点。这一晚，没有人赢了谁。"
                                   : "The tide slips back a little. Neither of you won tonight.";
                    break;
            }

            if (pager != null)
                pager.Sync();
            if (focus != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(focus));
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

        private void SetResponse(int index, string label)
        {
            responseLabels[index].text = label;
            responseButtons[index].gameObject.SetActive(true);
            responseButtons[index].interactable = true;
        }

        private static bool CanInvoke(Button button)
        {
            return button != null && button.IsActive() && button.IsInteractable();
        }

        private void HearTruth()
        {
            if (disposed || IsDestroyedExternally() || !CanInvoke(hearButton)) return;
            session.TryHearTruth();
            Refresh();
        }

        private void Respond(int index)
        {
            if (disposed || IsDestroyedExternally() ||
                session.Stage != M08DockTruthStage.AwaitingResponse ||
                index < 0 || index >= responseButtons.Length ||
                !CanInvoke(responseButtons[index]))
                return;
            session.TryRespond((M08DockTruthResponse)(index + 1));
            Refresh();
        }

        private void Finish()
        {
            if (disposed || IsDestroyedExternally() || acknowledging || !CanInvoke(finishButton))
                return;
            // Host owns the authoritative shen_relation write.
            // Guard against reentrant submits while keeping failed writes retryable.
            acknowledging = true;
            Refresh();
            try
            {
                if (session.TryAcknowledge(recordResponse))
                    recordResponse = null;
            }
            finally
            {
                acknowledging = false;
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
            if (canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null ||
                body == null || hearButton == null || hearLabel == null ||
                finishButton == null || finishLabel == null ||
                pager == null || pager.NextButton == null || nextLabel == null) return true;
            for (int i = 0; i < responseButtons.Length; i++)
                if (responseButtons[i] == null || responseLabels[i] == null) return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            recordResponse = null;
            RpgUiLocalization.Changed -= Refresh;
            if (hearButton != null) hearButton.onClick.RemoveAllListeners();
            foreach (var button in responseButtons)
                if (button != null) button.onClick.RemoveAllListeners();
            if (finishButton != null) finishButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
