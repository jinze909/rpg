using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-safe UGUI interaction for the authored M09 night approach.
    /// The host supplies the household size observed at roll call and an
    /// independent actual-boarding check; this view cannot mint a rescue.
    /// </summary>
    public sealed class M09EastShoreNightCrossingView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choices = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private readonly M09EastShoreNightCrossingSession session;
        private readonly int observedHouseholdSize;
        private readonly bool shenLiPresentAtJetty;
        private readonly Func<int, bool> confirmActuallyBoarded;
        private Action<M09EastShoreNightCrossingSession> onCompleted;
        private bool portraitLayout;
        private bool delivered;
        private bool disposed;
        private RpgDialoguePager pager;
        private Text nextLabel;

        public M09EastShoreNightCrossingSession Session => session;
        public RectTransform Panel => panel;
        public Text Body => body;
        /// <summary>Reads the night crossing a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button ListenOrProceedButton => choices[0];
        public Button RiskOrRefuseButton => choices[1];
        public Button DeferButton => choices[2];
        public Button FinishButton => finishButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M09EastShoreNightCrossingView(
            Transform parent,
            M09EastShoreNightCrossingSession session,
            int observedHouseholdSize,
            Func<int, bool> confirmActuallyBoarded,
            Action<M09EastShoreNightCrossingSession> onCompleted,
            bool shenLiPresentAtJetty = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            if (observedHouseholdSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(observedHouseholdSize));
            this.confirmActuallyBoarded = confirmActuallyBoarded ??
                throw new ArgumentNullException(nameof(confirmActuallyBoarded));
            this.onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
            this.observedHouseholdSize = observedHouseholdSize;
            this.shenLiPresentAtJetty = shenLiPresentAtJetty;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M09 east shore night ferry canvas", 139).gameObject;

            var holder = new GameObject("M09 night ferry bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 130f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M09 night ferry border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M09 night ferry backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 94f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 7f), new Vector2(842f, 138f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(
                    panel, "M09 night ferry choice " + i,
                    new Vector2(-280f + i * 280f, -87f),
                    new Vector2(270f, 36f), 14, out labels[i]);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            finishButton = RpgUiTheme.CreateButton(
                panel, "M09 night ferry commit outcome",
                new Vector2(0f, -102f), new Vector2(320f, 36f),
                15, out finishLabel);
            finishButton.onClick.AddListener(Finish);

            // The crossing is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to Ruiya while she speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Ruiya", "蕊亚", "Shen Li", "沈砾", "You", "你");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            // Each spoken line gets its own page under her nameplate.
            pager.SpeakerPages = true;
            // Keep the 106px reading area above a separate 32px footer.
            // The finish control is only shown when choices are hidden.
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

            float height = portrait ? 760f : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 390f : 130f);

            SetRect(heading.rectTransform, 0f, portrait ? 332f : 94f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 130f : 7f, 842f, portrait ? 320f : 138f);
            SetType(body, portrait ? 29 : 15);

            for (int i = 0; i < choices.Length; i++)
            {
                float x = portrait ? 0f : -280f + 280f * i;
                float y = portrait ? (-104f - 86f * i) : -87f;
                SetRect((RectTransform)choices[i].transform, x, y,
                    portrait ? 842f : 270f, portrait ? 72f : 36f);
                SetType(labels[i], portrait ? 28 : 14);
            }

            SetRect((RectTransform)finishButton.transform, 0f, portrait ? -276f : -102f,
                portrait ? 842f : 320f, portrait ? 72f : 36f);
            SetType(finishLabel, portrait ? 28 : 15);

            var next = pager.NextButton;
            ((RectTransform)next.transform).sizeDelta = portrait
                ? new Vector2(124f, 38f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 24 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait
                ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait
                ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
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
            for (int i = 0; i < labels.Length; i++)
                labels[i].font = font;
            for (int i = 0; i < choices.Length; i++)
            {
                choices[i].gameObject.SetActive(false);
                choices[i].interactable = false;
            }
            finishButton.gameObject.SetActive(false);
            finishButton.interactable = false;

            heading.text = zh ? "东岸渔村 · 夜航" : "EAST SHORE · NIGHT FERRY";
            string berths = zh ? "船上空铺：" : "Free berths aboard: ";
            switch (session.Stage)
            {
                case M09NightCrossingStage.FogApproach:
                    body.text = zh
                        ? "夜。东岸渔村的小码头外，浓雾。船关了灯，在雾里慢慢地走。海面上有巡逻船。\n雾里传来桨声，越来越近。所有人都趴低了。"
                        : "Night, off the east-shore fishing village. Thick fog. The boat runs dark, creeping through it. There are patrol boats out on the water.\nOars sound in the fog, closer and closer. Everyone gets down low.";
                    Show(0, zh ? "闭上眼，听桨声" : "Close your eyes and listen");
                    Show(1, zh ? "不等了，直接划过去" : "Don't wait; row in blind");
                    break;
                case M09NightCrossingStage.PatrolPassing:
                    body.text = zh
                        ? "你闭上眼睛听。桨声在左边，一下，一下，拖得很长。\n巡逻船的灯从雾里扫过来，在离船头不远的地方晃了晃。没有人出声，连桨都提出了水面。"
                        : "You close your eyes and listen. The oars are to port: one stroke, another, long and dragging.\nThe patrol's lamp sweeps out of the fog and wavers not far off the bow. Nobody makes a sound. Even the oars are lifted clear of the water.";
                    Show(0, zh ? "屏住气，等它过去" : "Hold still until it passes");
                    Show(1, zh ? "趁现在划向岸边" : "Row for shore now");
                    break;
                case M09NightCrossingStage.PatrolAlerted:
                    body.text = zh
                        ? "桨一下水，雾里那盏灯就停住了，慢慢转了过来。巡逻船上有人喊了一句什么。\n你们只能缩进芦苇的影子里，等它再走远。"
                        : "The moment your oars touch the water, the lamp in the fog stops and slowly swings around. Someone on the patrol boat shouts something.\nAll you can do is shrink into the shadow of the reeds and wait for it to move off.";
                    Show(0, zh ? "躲进芦苇，重新听" : "Hide in the reeds; listen again");
                    break;
                case M09NightCrossingStage.ClearApproach:
                    body.text = zh
                        ? "灯扫走了。桨声一点一点远了。\n等它彻底听不见，通向渔村小码头的水道才空出来。"
                        : "The lamp sweeps away. The oars fade little by little.\nOnly when you can't hear them at all is the channel to the village jetty clear.";
                    Show(0, zh ? "靠上渔村的小码头" : "Bring her in to the jetty");
                    break;
                case M09NightCrossingStage.JettyRollCall:
                    bool enoughBerths = observedHouseholdSize <= session.AvailableBerths;
                    string question = shenLiPresentAtJetty
                        ? (zh ? "沈砾：“蕊亚，这班船，你们走不走？”"
                              : "Shen Li: “Ruiya, are you taking this boat?”")
                        : (zh ? "你：“蕊亚，这班船，你们走不走？”"
                              : "You: “Ruiya, are you taking this boat?”");
                    string answerPrompt = enoughBerths
                        ? (zh ? "蕊亚看了一眼名单，准备回答。"
                              : "Ruiya studies the manifest, then prepares to answer.")
                        : (zh ? "这班铺位不够。蕊亚可以等下一班，也可以不走。"
                              : "There are not enough berths tonight. Ruiya can wait for the next ferry or stay.");
                    body.text = (zh
                        ? "码头上站着一群人，提着包袱，抱着孩子。你拿着名单一个一个对名字，找到了蕊亚一家。"
                        : "A crowd waits on the jetty with bundles and children in their arms. You go down the list name by name and find Ruiya's household.") +
                        "\n" + (zh
                            ? $"名单上写着：一家 {observedHouseholdSize} 口人；船上还剩 {session.AvailableBerths} 个空铺。"
                            : $"Your list reads: Household: {observedHouseholdSize}. Free berths: {session.AvailableBerths}.") +
                        "\n" + question + "\n" + answerPrompt;
                    Show(0, enoughBerths
                        ? (zh ? "她点头：这班就走" : "She nods: they board tonight")
                        : (zh ? "她愿等下一班" : "She agrees to the next ferry"));
                    Show(1, zh ? "她摇头：不走" : "She shakes her head: staying");
                    Show(2, enoughBerths
                        ? (zh ? "今晚接不了，留在名单上" : "Not tonight; keep them listed")
                        : (zh ? "先不记答复，保留名单" : "Leave her answer open"));
                    break;
                case M09NightCrossingStage.AwaitingActualBoarding:
                    body.text = (zh
                        ? "她点了头。可点了头还不算上船。\n船工守在跳板边，一个一个对着名字，人真踩上了甲板，才在名单上勾掉。"
                        : "She nods. But a nod isn't boarding.\nA boatman stands at the gangplank checking names one by one; only when someone's feet are on the deck does he tick them off.") +
                        "\n" + berths + session.AvailableBerths;
                    Show(0, zh ? "看着全家踩上甲板" : "Watch them all step aboard");
                    Show(1, zh ? "上不来，留在名单上" : "They can't board; keep them listed");
                    break;
                case M09NightCrossingStage.Completed:
                    string recruiter = session.Outcome == M09RuiyaOutcome.Rescued
                        ? (zh
                            ? "\n码头附近的芦苇荡边，还停着一条没挂旗的小艇。艇上的人压低了声音，一个一个地问刚上船的青壮：愿不愿意“回队”？\n那是陆钧的招募人。它没有靠过来，也没有走。"
                            : "\nBy the reed beds near the jetty sits a small boat flying no flag. The men in it keep their voices low, asking the young men who just came aboard, one by one, whether they'd like to \"rejoin the ranks.\"\nThey are Lu Jun's recruiters. The boat doesn't come closer, and it doesn't leave.")
                        : (zh
                            ? "\n芦苇荡边还停着一条没挂旗的小艇。陆钧的招募人压低嗓音，“回队”两个字顺着水面传了过来。小艇没有靠近，也没有离开。"
                            : "\nAn unflagged boat waits by the reed beds. Lu Jun's recruiters keep their voices low; the words \"rejoin the ranks\" carry across the water. The boat neither comes closer nor leaves.");
                    body.text = (session.Outcome == M09RuiyaOutcome.Rescued
                        ? (zh
                            ? "跳板收了起来。蕊亚一家 " + session.ActuallyBoardedCount + " 口人，都在甲板上。\n蕊亚抱着一摞账本上了船，借着灯看了一眼贴在舱壁上的航次费用表，手指在上面一点。\n蕊亚：“这笔停靠费算重了两次。”\n她转过身来，看着你。\n蕊亚：“我对你们晏国人没成见，也没感情。我只想知道，这趟船费到底谁来付？”"
                            : "The gangplank comes up with Ruiya's household aboard, " + session.ActuallyBoardedCount + " in all.\nRuiya had come aboard hugging a stack of ledgers. By the lamp she glances at the voyage fee sheet pinned to the bulkhead and taps one line.\nRuiya: \"This mooring fee is counted twice.\"\nShe turns around and looks at you.\nRuiya: \"I've got nothing against you Yan people, and nothing for you either. I just want to know who's actually paying for this trip.\"")
                        : session.Outcome == M09RuiyaOutcome.Deferred
                            ? (session.RuiyaConsented && session.ConfirmedHouseholdSize > session.AvailableBerths
                                ? (zh ? "蕊亚一家愿意走，可这班铺位不足。她把包袱放回脚边，站回码头上等下一班。名单上那一行留着，没有勾。"
                                      : "Ruiya's household wants to come, but there aren't enough berths on this ferry. She sets her bundle back down and steps back onto the jetty to wait for the next one. Her line on the list stays open, unticked.")
                                : (zh ? "今晚接不走。蕊亚一家留在码头上，名单上那一行留着，等下一班。"
                                      : "Not tonight. Ruiya's household stays on the jetty; their line on the list stays open for the next ferry."))
                            : (zh ? "蕊亚摇了摇头，抱紧了怀里的账本。她不走。你在名单上照实记下。"
                                  : "Ruiya shakes her head and holds her ledgers tighter. She isn't coming. You write it down as it is.")) +
                        recruiter;
                    finishLabel.text = zh ? "收起跳板，离开码头" : "Raise the gangplank and go";
                    finishButton.gameObject.SetActive(!delivered);
                    finishButton.interactable = !delivered;
                    break;
            }
            if (pager != null)
                pager.Sync();
            if (!delivered)
            {
                Button preferred = finishButton.interactable ? finishButton : choices[0];
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(preferred));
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

        private void Show(int i, string label)
        {
            labels[i].text = label;
            choices[i].gameObject.SetActive(true);
            choices[i].interactable = true;
        }

        private void Choose(int index)
        {
            if (disposed || delivered || IsDestroyedExternally() || index < 0 || index >= 3)
                return;
            // Hidden or effectively locked controls cannot advance gameplay.
            if (!choices[index].IsActive() || !choices[index].IsInteractable())
                return;
            switch (session.Stage)
            {
                case M09NightCrossingStage.FogApproach:
                    if (index == 0) session.TryListenForOars();
                    else if (index == 1) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.PatrolPassing:
                    if (index == 0) session.TryHoldSilent();
                    else if (index == 1) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.PatrolAlerted:
                    if (index == 0) session.TryHideAndRelisten();
                    break;
                case M09NightCrossingStage.ClearApproach:
                    if (index == 0) session.TryRowToJetty();
                    break;
                case M09NightCrossingStage.JettyRollCall:
                    if (index == 0)
                        session.TryRecordRuiyaConsent(true, observedHouseholdSize);
                    else if (index == 1)
                        session.TryRecordRuiyaConsent(false, observedHouseholdSize);
                    else if (index == 2)
                        session.TryDeferForUnmetTransfer();
                    break;
                case M09NightCrossingStage.AwaitingActualBoarding:
                    if (index == 0)
                    {
                        // Only the host knows whether each person actually
                        // crossed the gangplank; a UI click alone proves nothing.
                        if (confirmActuallyBoarded(observedHouseholdSize))
                            session.TryConfirmActualBoarding(observedHouseholdSize);
                    }
                    else if (index == 1)
                        session.TryDeferForUnmetTransfer();
                    break;
            }
            Refresh();
        }

        private void Finish()
        {
            if (disposed || delivered || IsDestroyedExternally() ||
                !session.IsComplete || !finishButton.IsActive() || !finishButton.IsInteractable())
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
                panelBacking == null || heading == null || body == null ||
                finishButton == null || finishLabel == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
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
