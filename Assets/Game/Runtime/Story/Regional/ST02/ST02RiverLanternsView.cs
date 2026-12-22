using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-02 ("河面上两盏头灯").
    /// Drives inspecting both Xie Zhi's old sample boat and Wen Sheng's new boat,
    /// optionally relaying their original words, gathering dock feedback, choosing
    /// trial-result disclosure and bidding mode, and resolving the old-lock rescue
    /// with ZH/EN localization.
    /// </summary>
    public sealed class ST02RiverLanternsView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[2];
        private readonly Text[] choiceLabels = new Text[2];
        private readonly ST02RiverLanternsSession session;
        private Action<ST02LockRescueMethod> onRescueSubmitted;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        // Presentation only: which boat the player just looked over, so the
        // next page can show what they found there.
        private ST02InspectionFlags lastInspected = ST02InspectionFlags.None;

        public ST02RiverLanternsSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button InspectXieZhiBoatButton => choiceButtons[0];
        public Button InspectWenShengBoatButton => choiceButtons[1];
        public Button RelayOriginalWordsButton => choiceButtons[0];
        public Button GatherDockFeedbackButton => choiceButtons[1];
        public Button PublishToBothButton => choiceButtons[0];
        public Button ReturnPrivatelyButton => choiceButtons[1];
        public Button IndependentBidButton => choiceButtons[0];
        public Button JointBidButton => choiceButtons[1];
        public Button BraceHullStressButton => choiceButtons[0];
        public Button DismantleLanternButton => choiceButtons[1];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST02RiverLanternsView(
            Transform parent,
            ST02RiverLanternsSession session,
            Action<ST02LockRescueMethod> onRescueSubmitted)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onRescueSubmitted = onRescueSubmitted ??
                throw new ArgumentNullException(nameof(onRescueSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST02 river lanterns canvas", 158).gameObject;

            var holder = new GameObject("ST02 river lanterns bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST02 river lanterns border",
                new Vector2(904f, 256f), new Color(0.68f, 0.58f, 0.36f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST02 river lanterns backing",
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
                new Vector2(0f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "ST02 river lanterns choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Xie Zhi", "谢枝", "Wen Sheng", "闻笙", "Town clerk", "承办人");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);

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
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool preserveFinishedPager = pager != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 840f : portrait ? 760f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 430f : portrait ? 390f : 138f);

            SetRect(heading.rectTransform, 0f,
                shortPortrait ? 372f : portrait ? 332f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f,
                shortPortrait ? 184f : portrait ? 144f : 38f, 842f, portrait ? 296f : 88f);
            SetType(body, portrait ? 29 : 15);
            pager.ReserveNextControlFooter = portrait;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                float x = portrait ? 0f : (-282f + 282f * i);
                // Keep the first top edge and 14-unit gap. At 320 wide, 132 units are 44 px.
                float y = shortPortrait ? (-184f - 146f * i)
                    : portrait ? (-144f - 146f * i) : -72f;
                SetRect((RectTransform)choiceButtons[i].transform, x, y,
                    portrait ? 842f : 272f, portrait ? 132f : 38f);
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            if (lastPagerPassageKey != null)
                SyncPagerPreservingFinishedState(preserveFinishedPager);
            else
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

        private string CurrentPassageKey() =>
            $"{session.Stage}:{lastInspected}:{session.OriginalWordsRelayed}:{session.TrialDisclosure}:{session.BidMode}:{session.LockRescue}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;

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

            bool shouldFocus = false;
            switch (session.Stage)
            {
                case ST02Stage.WorkshopInspection:
                    heading.text = Copy("st02.river_lanterns.title.workshops", zh);
                    if (lastInspected != ST02InspectionFlags.None)
                        body.text = BoatFinding(lastInspected, zh) + "\n" + Copy("st02.river_lanterns.workshops.one_left", zh);
                    else
                        body.text = Copy("st02.river_lanterns.workshops.body", zh);
                    ShowChoice(0, Copy("st02.river_lanterns.choice.old_boat", zh),
                        (session.Inspections & ST02InspectionFlags.XieZhiOldBoat) == 0);
                    ShowChoice(1, Copy("st02.river_lanterns.choice.new_boat", zh),
                        (session.Inspections & ST02InspectionFlags.WenShengNewBoat) == 0);
                    shouldFocus = true;
                    break;

                case ST02Stage.DockTrialAndFeedback:
                    heading.text = Copy("st02.river_lanterns.title.trial_run", zh);
                    if (session.OriginalWordsRelayed)
                        body.text = Copy("st02.river_lanterns.trial.passed_words", zh);
                    else
                        body.text = (lastInspected != ST02InspectionFlags.None
                                ? BoatFinding(lastInspected, zh) + "\n"
                                : string.Empty) + Copy("st02.river_lanterns.trial.body", zh);
                    ShowChoice(0, Copy("st02.river_lanterns.choice.pass_words", zh),
                        !session.OriginalWordsRelayed);
                    ShowChoice(1, Copy("st02.river_lanterns.choice.ask_ferry", zh));
                    shouldFocus = true;
                    break;

                case ST02Stage.TrialDisclosureChoice:
                    heading.text = Copy("st02.river_lanterns.title.after_trial", zh);
                    body.text = Copy("st02.river_lanterns.after_trial.body", zh);
                    ShowChoice(0, Copy("st02.river_lanterns.choice.publish_both", zh));
                    ShowChoice(1, Copy("st02.river_lanterns.choice.private_results", zh));
                    shouldFocus = true;
                    break;

                case ST02Stage.BiddingDecision:
                    heading.text = Copy("st02.river_lanterns.title.contract", zh);
                    body.text = (session.TrialDisclosure == ST02TrialDisclosure.PublishToBoth
                        ? Copy("st02.river_lanterns.contract.published", zh)
                        : Copy("st02.river_lanterns.contract.private", zh)) + Copy("st02.river_lanterns.contract.body", zh);
                    ShowChoice(0, Copy("st02.river_lanterns.choice.lead_and_sub", zh));
                    ShowChoice(1, Copy("st02.river_lanterns.choice.joint_bid", zh));
                    shouldFocus = true;
                    break;

                case ST02Stage.OldLockRescue:
                    heading.text = Copy("st02.river_lanterns.title.old_lock", zh);
                    body.text = (session.BidMode == ST02BidMode.JointBidWithWrittenTerms
                        ? Copy("st02.river_lanterns.lock.joint_bid", zh)
                        : Copy("st02.river_lanterns.lock.separate", zh)) + Copy("st02.river_lanterns.lock.body", zh);
                    ShowChoice(0, Copy("st02.river_lanterns.choice.brace", zh), !submitting);
                    ShowChoice(1, RpgChoiceConsequences.Label(Copy("st02.river_lanterns.choice.strip_frame", zh), Copy("st02.river_lanterns.choice.strip_frame_cost", zh), zh), !submitting);
                    shouldFocus = !submitting;
                    break;

                case ST02Stage.Completed:
                    heading.text = Copy("st02.river_lanterns.title.lead_lanterns", zh);
                    body.text = (session.LockRescue == ST02LockRescueMethod.DismantleLanternFrame
                        ? Copy("st02.river_lanterns.ending.dismantled", zh)
                        : Copy("st02.river_lanterns.ending.braced", zh)) + Copy("st02.river_lanterns.ending.body", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (shouldFocus)
                FocusFirstInteractable();
        }

        // What the player finds on a boat they have just looked over.
        private static string BoatFinding(ST02InspectionFlags boat, bool zh)
        {
            return boat == ST02InspectionFlags.XieZhiOldBoat
                ? Copy("st02.river_lanterns.boat.old", zh)
                : Copy("st02.river_lanterns.boat.new", zh);
        }

        // M9: copy lives in tools/localization/strings/st02_river_lanterns.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        private void FocusFirstInteractable()
        {
            // Read on before choosing: the next page comes first.
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                return;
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
                case ST02Stage.WorkshopInspection:
                    var boat = index == 0
                        ? ST02InspectionFlags.XieZhiOldBoat
                        : ST02InspectionFlags.WenShengNewBoat;
                    if (session.TryInspectBoat(boat))
                    {
                        lastInspected = boat;
                        Refresh();
                    }
                    break;

                case ST02Stage.DockTrialAndFeedback:
                    if (index == 0 && session.TryRelayOriginalWords()) Refresh();
                    else if (index == 1 && session.TryGatherDockFeedback()) Refresh();
                    break;

                case ST02Stage.TrialDisclosureChoice:
                    var disclosure = index == 0
                        ? ST02TrialDisclosure.PublishToBoth
                        : ST02TrialDisclosure.ReturnPrivatelyToEach;
                    if (session.TryChooseTrialDisclosure(disclosure)) Refresh();
                    break;

                case ST02Stage.BiddingDecision:
                    var bid = index == 0
                        ? ST02BidMode.IndependentWithSubcontract
                        : ST02BidMode.JointBidWithWrittenTerms;
                    if (session.TryChooseBidMode(bid)) Refresh();
                    break;

                case ST02Stage.OldLockRescue:
                    if (submitting) return;
                    var rescue = index == 0
                        ? ST02LockRescueMethod.BraceHullStressPoint
                        : ST02LockRescueMethod.DismantleLanternFrame;
                    submitting = true;
                    Refresh();
                    try
                    {
                        onRescueSubmitted?.Invoke(rescue);
                        if (session.IsCompleted)
                            onRescueSubmitted = null;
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
            onRescueSubmitted = null;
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
