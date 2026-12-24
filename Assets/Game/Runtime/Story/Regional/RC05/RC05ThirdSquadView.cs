using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-05 ("山上的第三班").
    /// Steps through mountain-pass roll-call tracking, salt-grain boat delivery
    /// trial, abandoned-mill meeting (M00 stele callback &amp; real Zheng Yuan
    /// roster+testimony check), and three-party decision with ZH/EN support.
    /// </summary>
    public sealed class RC05ThirdSquadView : IRpgCampaignStopView, IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC05ThirdSquadSession session;
        private readonly Func<bool> boatmanCountMatched;
        private readonly Func<bool> squadRosterChecked;
        private readonly Func<bool> zhengYuanTestimonyConfirmed;
        private readonly Func<bool> skirmishTriggered;
        // Starts the mountain-trail skirmish; reports true once it was won,
        // false when the player backed off. Null offers no fight.
        private readonly Func<Action<bool>, IDisposable> startSkirmish;
        // RC-02 was settled, so Shi Leng's roof confession was heard: Zheng
        // Yuan has heard of the man looking after his mother (RC-05 三).
        private readonly Func<bool> heardShiLengRoof;
        private readonly Func<string, int> readFacts;
        private IDisposable activeSkirmish;
        // The morning both parties reach the mill and hands go to blades.
        private bool standoff;
        private Action<RC05Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        // What the player last tried and whether it worked (presentation
        // only: the session owns the case state).
        private bool boatCountRefused;
        private int? lastMillQuestion;
        private bool lastMillAnswered;

        /// <summary>On the west road: the settled last page offers "back to
        /// the road" and this closes the case (null: the host closes it).</summary>
        internal Action LeaveAfterReading { get; set; }
        /// <summary>On the west road: carrying the sacks walks the player
        /// down to the boat themselves while nobody has counted them yet,
        /// instead of the count being settled on this panel.</summary>
        internal Action CarrySaltAway { get; set; }

        public RC05ThirdSquadSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button ObserveRollCallButton => choiceButtons[0];
        public Button DeliverSaltGrainButton => choiceButtons[0];
        public Button MentionStoneButton => choiceButtons[0];
        public Button VerifyZhengYuanButton => choiceButtons[1];
        /// <summary>"Stay the night"; at the morning standoff, "hear them out" (no fight).</summary>
        public Button ProceedTalksButton => choiceButtons[2];
        /// <summary>At the morning standoff: guard the salt sacks (the skirmish).</summary>
        public Button GuardSaltButton => choiceButtons[1];
        public bool AtStandoff => standoff && session.Stage == RC05Stage.MillMeeting;
        public bool SkirmishActive => activeSkirmish != null;
        public Button CivilianPardonButton => choiceButtons[0];
        public Button EnlistLuJunButton => choiceButtons[1];
        public Button ContinueSmugglingButton => choiceButtons[2];
        /// <summary>After the settled ending on the road: back to the road.</summary>
        public Button BackToRoadButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC05ThirdSquadView(
            Transform parent,
            RC05ThirdSquadSession session,
            Func<bool> boatmanCountMatched,
            Func<bool> squadRosterChecked,
            Func<bool> zhengYuanTestimonyConfirmed,
            Func<bool> skirmishTriggered,
            Action<RC05Resolution> onResolutionSubmitted)
            : this(parent, session, boatmanCountMatched, squadRosterChecked,
                zhengYuanTestimonyConfirmed, skirmishTriggered, onResolutionSubmitted, null)
        {
        }

        public RC05ThirdSquadView(
            Transform parent,
            RC05ThirdSquadSession session,
            Func<bool> boatmanCountMatched,
            Func<bool> squadRosterChecked,
            Func<bool> zhengYuanTestimonyConfirmed,
            Func<bool> skirmishTriggered,
            Action<RC05Resolution> onResolutionSubmitted,
            Func<Action<bool>, IDisposable> startSkirmish,
            Func<bool> heardShiLengRoof = null,
            Func<string, int> readFacts = null)
        {
            this.startSkirmish = startSkirmish;
            this.heardShiLengRoof = heardShiLengRoof;
            this.readFacts = readFacts;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.boatmanCountMatched = boatmanCountMatched ??
                throw new ArgumentNullException(nameof(boatmanCountMatched));
            this.squadRosterChecked = squadRosterChecked ??
                throw new ArgumentNullException(nameof(squadRosterChecked));
            this.zhengYuanTestimonyConfirmed = zhengYuanTestimonyConfirmed ??
                throw new ArgumentNullException(nameof(zhengYuanTestimonyConfirmed));
            this.skirmishTriggered = skirmishTriggered ??
                throw new ArgumentNullException(nameof(skirmishTriggered));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC05 third squad canvas", 148).gameObject;

            var holder = new GameObject("RC05 third squad bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC05 third squad border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC05 third squad backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 32f), new Vector2(842f, 100f), ink);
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
                    panel, "RC05 third squad choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Hao Lie", "郝烈", "Zheng Yuan", "郑沅", "Tax officer", "税吏",
                "Recruiter", "招募人", "Market-goer", "赶集的人", "A voice", "声音",
                "Boatman", "船工");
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
            // Only the page control changes between portrait buckets. Do not resync
            // the passage on this resize: preserve the page and typewriter position.
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, aspect >= 0.50f ? 132f : 72f)
                : new Vector2(64f, 26f);
            if (portraitLayout == portrait)
                return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;

            const float extraPortraitHalf = 63f;
            float height = portrait ? 780f + 2f * extraPortraitHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 400f + extraPortraitHalf : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 342f + extraPortraitHalf : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 136f + extraPortraitHalf : 32f, 842f, portrait ? 320f : 100f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -82f - 146f * i) : legacyPositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, portrait ? 132f : 38f);
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (sameRenderedPassage)
            {
                bool preserveFinishedPager = wasFinishedBeforeLayout && !pager.HasMorePages;
                SyncPagerPreservingFinishedState(preserveFinishedPager);
                if (preserveFinishedPager)
                    FocusFirstInteractable();
            }
            else
            {
                pager.Sync();
            }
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
            $"{session.Stage}:{boatCountRefused}:{standoff}:{lastMillQuestion}:{lastMillAnswered}:{session.OldWomanStoneTriggered}:{session.SkirmishOccurred}:{session.CompletedRecord?.Resolution}:{LeaveAfterReading != null}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager)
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
                case RC05Stage.MountainPassTracking:
                    heading.text = Copy("rc05.third_squad.title.roll_call", zh);
                    body.text = Copy("rc05.third_squad.pass.body", zh);
                    ShowChoice(0, Copy("rc05.third_squad.choice.lie_in_wait", zh));
                    shouldFocus = true;
                    break;

                case RC05Stage.SaltGrainBoatTrial:
                    heading.text = Copy("rc05.third_squad.title.roll_call_boat", zh);
                    body.text = boatCountRefused
                        ? Copy("rc05.third_squad.boat.refused", zh)
                        : Copy("rc05.third_squad.boat.body", zh);
                    ShowChoice(0, Copy("rc05.third_squad.choice.carry_salt", zh));
                    shouldFocus = true;
                    break;

                case RC05Stage.MillMeeting when standoff:
                    heading.text = Copy("rc05.third_squad.title.standoff", zh);
                    body.text = Copy("rc05.third_squad.standoff.body", zh);
                    ShowChoice(1, Copy("rc05.third_squad.choice.guard_salt", zh));
                    ShowChoice(2, Copy("rc05.third_squad.choice.hear_them_out", zh));
                    shouldFocus = true;
                    break;

                case RC05Stage.MillMeeting:
                    heading.text = Copy("rc05.third_squad.title.mill", zh);
                    body.text = lastMillQuestion.HasValue
                        ? MillAnswer(lastMillQuestion.Value, lastMillAnswered, heardShiLengRoof?.Invoke() == true, zh)
                        : MillMeetingScene(zh);

                    if (session.OldWomanStoneTriggered)
                        ShowChoice(0, Copy("rc05.third_squad.choice.old_woman", zh), !session.OldWomanStoneMentioned);
                    ShowChoice(1, Copy("rc05.third_squad.choice.ask_scout", zh), !session.RealZhengYuanVerified);
                    ShowChoice(2, Copy("rc05.third_squad.choice.stay_night", zh));
                    shouldFocus = true;
                    break;

                case RC05Stage.ThreePartyDecision:
                    heading.text = Copy("rc05.third_squad.title.millstone", zh);
                    body.text = (session.SkirmishOccurred
                            ? Copy("rc05.third_squad.decision.after_fight", zh)
                            : Copy("rc05.third_squad.decision.next_morning", zh)) +
                        Copy("rc05.third_squad.decision.body", zh);
                    ShowChoice(0, RpgChoiceConsequences.Label(Copy("rc05.third_squad.choice.pardon", zh), Copy("rc05.third_squad.choice.pardon_cost", zh), zh), !submitting);
                    ShowChoice(1, RpgChoiceConsequences.Label(Copy("rc05.third_squad.choice.enlist", zh), Copy("rc05.third_squad.choice.enlist_cost", zh), zh), !submitting);
                    ShowChoice(2, RpgChoiceConsequences.Label(Copy("rc05.third_squad.choice.cover", zh), Copy("rc05.third_squad.choice.cover_cost", zh), zh), !submitting);
                    if (!submitting) shouldFocus = true;
                    break;

                case RC05Stage.Completed:
                    heading.text = Copy("rc05.third_squad.title.millstone_end", zh);
                    RC05Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC05Resolution?)null;
                    if (settled == RC05Resolution.EnlistUnderLuJun)
                    {
                        body.text = Copy("rc05.third_squad.ending.enlist", zh);
                    }
                    else if (settled == RC05Resolution.ContinueSmuggling)
                    {
                        body.text = Copy("rc05.third_squad.ending.smuggling", zh);
                    }
                    else
                    {
                        body.text = Copy("rc05.third_squad.ending.pardon", zh) + SameRoofAfterward(readFacts, zh);
                    }
                    if (LeaveAfterReading != null)
                    {
                        ShowChoice(0, Copy("rc05.west_road.choice.back_to_road", zh));
                        shouldFocus = true;
                    }
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (shouldFocus)
                FocusFirstInteractable();
        }

        /// <summary>
        /// SCENE_SCRIPT_RC02 五, when RC-02 was settled before this case
        /// (provisional, 暂定待 John 确认): the shack on the Jingwan quay is
        /// behind the player by now, so the homecoming follows the pardon
        /// here, in the script's own words ("后来……你陪他渡海，回到镜湾"),
        /// before the anniversary roll call where Zheng Yuan answers. Empty
        /// when RC-02 is still open (the shack plays it then) or the scene
        /// is not due.
        /// </summary>
        internal static string SameRoofAfterward(Func<string, int> readFacts, bool zh)
        {
            string[] keys = RC02JingwanIntakeVisit.SameRoofBodyKeys(readFacts);
            if (keys.Length == 0)
                return string.Empty;
            var lines = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                lines[i] = Copy(keys[i], zh);
            return "\n" + string.Join("\n", lines);
        }

        private string MillMeetingScene(bool zh)
        {
            string arrival = Copy("rc05.third_squad.mill.arrival", zh);
            string whyNotHome = session.OldWomanStoneTriggered
                ? string.Empty
                : Copy("rc05.third_squad.mill.why_not_home", zh) + StayInHillsLine(zh) + "\n";
            return arrival + whyNotHome + Copy("rc05.third_squad.mill.scout", zh);
        }

        private static string StayInHillsLine(bool zh)
        {
            return Copy("rc05.third_squad.mill.stay_in_hills", zh);
        }

        internal static string MillAnswer(int question, bool answered, bool heardShiLengRoof, bool zh)
        {
            if (question == 0)
                return Copy("rc05.third_squad.answer.old_woman", zh) + StayInHillsLine(zh);
            if (!answered)
                return Copy("rc05.third_squad.answer.scout_silent", zh);
            return Copy(heardShiLengRoof
                ? "rc05.third_squad.answer.scout_verified_after_rc02"
                : "rc05.third_squad.answer.scout_verified", zh);
        }

        // M9: copy lives in tools/localization/strings/rc05_third_squad.json and the saved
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
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Stage)
            {
                case RC05Stage.MountainPassTracking:
                    if (index == 0 && session.TryObserveMountainPassRollCall()) Refresh();
                    break;

                case RC05Stage.SaltGrainBoatTrial:
                    if (index == 0 && CarrySaltAway != null && !boatmanCountMatched())
                    {
                        CarrySaltAway();
                    }
                    else if (index == 0)
                    {
                        boatCountRefused = !session.TryVerifySaltGrainBoatDelivery(boatmanCountMatched());
                        Refresh();
                    }
                    break;

                case RC05Stage.MillMeeting when standoff:
                    if (index == 2)
                    {
                        // Hear them out: the standard path, no fight.
                        standoff = false;
                        session.TryProceedToThreePartyTalks(skirmishTriggered());
                        Refresh();
                    }
                    else if (index == 1 && activeSkirmish == null)
                    {
                        BeginSkirmish();
                    }
                    break;

                case RC05Stage.MillMeeting:
                    if (index == 0 && session.TryMentionOldWomanAtStele())
                    {
                        lastMillQuestion = 0;
                        lastMillAnswered = true;
                        Refresh();
                    }
                    else if (index == 1)
                    {
                        lastMillQuestion = 1;
                        lastMillAnswered = session.TryVerifyRealZhengYuan(
                            squadRosterChecked(), zhengYuanTestimonyConfirmed());
                        Refresh();
                    }
                    else if (index == 2 && startSkirmish != null)
                    {
                        standoff = true;
                        lastMillQuestion = null;
                        Refresh();
                    }
                    else if (index == 2 && session.TryProceedToThreePartyTalks(skirmishTriggered())) Refresh();
                    break;

                case RC05Stage.Completed:
                    if (index == 0 && !pager.IsReading) LeaveAfterReading?.Invoke();
                    break;

                case RC05Stage.ThreePartyDecision:
                    if (submitting) return;
                    var resolution = (RC05Resolution)(index + 1);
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
                    break;
            }
        }

        private void BeginSkirmish()
        {
            canvasObject.SetActive(false);
            IDisposable started = null;
            try
            {
                started = startSkirmish(HandleSkirmishFinished);
            }
            finally
            {
                if (started == null && canvasObject != null)
                    canvasObject.SetActive(true);
            }
            activeSkirmish = started;
        }

        // Won: the talks open after the fight. Backed off: the player
        // stepped to the door after all, as on the standard path.
        private void HandleSkirmishFinished(bool won)
        {
            activeSkirmish = null;
            if (disposed || CanvasDestroyed()) return;
            canvasObject.SetActive(true);
            if (session.Stage == RC05Stage.MillMeeting)
            {
                standoff = false;
                session.TryProceedToThreePartyTalks(skirmishTriggered());
            }
            Refresh();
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
            LeaveAfterReading = null;
            CarrySaltAway = null;
            IDisposable skirmish = activeSkirmish;
            activeSkirmish = null;
            skirmish?.Dispose();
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
