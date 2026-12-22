using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for RC-02 ("借来的名字").
    /// Steps through the 3 intake checks, Shi Leng's roof confession, the
    /// three-way intake decision, and the companionship-driven adoption naming
    /// moment with retry-safe Makinom persistence and ZH/EN localization.
    /// </summary>
    public sealed class RC02ZhengYuanView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly RC02ZhengYuanSession session;
        private readonly Func<bool> shiLengWillingForAdoption;
        private Action<RC02Resolution> onResolutionSubmitted;
        private bool submitting;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;
        private string lastRenderedPassageKey;
        private bool restoringFinishedPager;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        // What the player last asked at the window, and how the last naming
        // attempt went (presentation only: the session owns the case state).
        private RC02IntakeChecks lastCheck = RC02IntakeChecks.None;
        private RC02AdoptionCompanionship? lastAttempt;
        private bool adoptionRetry;
        // On a walkable place the night at the shack is played in the world:
        // the window sends the pair home ("come back tomorrow") and a failed
        // naming ends the sitting for another day (no fact is written).
        private readonly Action leaveForNow;
        private readonly bool openedAtDesk;

        public RC02ZhengYuanSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button ToothCheckButton => choiceButtons[0];
        public Button FlankQuestionButton => choiceButtons[1];
        public Button HandQuestionButton => choiceButtons[2];
        public Button HearConfessionButton => choiceButtons[0];
        public Button ExposeButton => choiceButtons[0];
        public Button ExceptionButton => choiceButtons[1];
        public Button BeginAdoptionButton => choiceButtons[2];
        public Button WaitQuietlyButton => choiceButtons[0];
        public Button SpeakForHerButton => choiceButtons[1];
        public Button ConfirmAdoptionButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();
        /// <summary>Goes on after the window sends them home, or comes back another day.</summary>
        public Button LeaveForNowButton => choiceButtons[session.Stage == RC02Stage.RoofConfession ? 0 : 2];

        public RC02ZhengYuanView(
            Transform parent,
            RC02ZhengYuanSession session,
            Func<bool> shiLengWillingForAdoption,
            Action<RC02Resolution> onResolutionSubmitted)
            : this(parent, session, shiLengWillingForAdoption, onResolutionSubmitted, null)
        {
        }

        /// <param name="leaveForNow">Non-null on a walkable place: the roof is
        /// visited in the world, so the sitting ends at "come back tomorrow" and
        /// after a naming that did not happen; nothing is written.</param>
        public RC02ZhengYuanView(
            Transform parent,
            RC02ZhengYuanSession session,
            Func<bool> shiLengWillingForAdoption,
            Action<RC02Resolution> onResolutionSubmitted,
            Action leaveForNow)
        {
            this.leaveForNow = leaveForNow;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.shiLengWillingForAdoption = shiLengWillingForAdoption ??
                throw new ArgumentNullException(nameof(shiLengWillingForAdoption));
            this.onResolutionSubmitted = onResolutionSubmitted ??
                throw new ArgumentNullException(nameof(onResolutionSubmitted));
            openedAtDesk = session.Stage == RC02Stage.DeskDecision;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC02 zheng yuan canvas", 146).gameObject;

            var holder = new GameObject("RC02 zheng yuan bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "RC02 zheng yuan border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC02 zheng yuan backing",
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
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC02 zheng yuan choice " + i, positions[i],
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
            }, "Yi Lei", "伊蕾", "Shi Leng", "石棱", "The man", "男人",
                "The old woman", "老妇人");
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
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool keepFinished = lastRenderedPassageKey != null && pager != null && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 980f : (portrait ? 780f : 256f);
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 500f : (portrait ? 400f : 138f));

            SetRect(heading.rectTransform, 0f, shortPortrait ? 442f : (portrait ? 342f : 102f), 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, shortPortrait ? 216f : (portrait ? 136f : 38f), 842f, portrait ? 320f : 88f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                // At 320 wide, 132 canvas units make a 44 px touch target.
                Vector2 pos = shortPortrait
                    ? new Vector2(0f, -116f - 146f * i)
                    : (portrait ? new Vector2(0f, -138f - 86f * i) : legacyPositions[i]);
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 272f, shortPortrait ? 132f : (portrait ? 72f : 38f));
                SetType(choiceLabels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            pager.Sync();
            if (keepFinished)
                RestoreFinishedPager();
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
            string passageKey = CurrentPassageKey();
            bool keepFinished = lastRenderedPassageKey == passageKey && pager != null && !pager.IsReading;
            bool shouldFocus = false;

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

            switch (session.Stage)
            {
                case RC02Stage.IntakeVerification:
                    heading.text = Copy("rc02.zheng_yuan.title.intake", zh);
                    body.text = lastCheck != RC02IntakeChecks.None
                        ? CheckScene(lastCheck, zh)
                        : Copy("rc02.zheng_yuan.intake.body", zh);
                    ShowChoice(0, Copy("rc02.zheng_yuan.choice.teeth", zh),
                        (session.ChecksCompleted & RC02IntakeChecks.UpperLeftToothCheck) == 0);
                    ShowChoice(1, Copy("rc02.zheng_yuan.choice.flank", zh),
                        (session.ChecksCompleted & RC02IntakeChecks.BattleFlankQuestion) == 0);
                    ShowChoice(2, Copy("rc02.zheng_yuan.choice.hand", zh),
                        (session.ChecksCompleted & RC02IntakeChecks.DominantHandQuestion) == 0);
                    shouldFocus = true;
                    break;

                case RC02Stage.RoofConfession:
                    string lastScene = lastCheck != RC02IntakeChecks.None ? CheckScene(lastCheck, zh) + "\n" : string.Empty;
                    if (leaveForNow != null)
                    {
                        heading.text = Copy("rc02.zheng_yuan.title.intake", zh);
                        body.text = lastScene + Copy("rc02.zheng_yuan.intake.tomorrow", zh);
                        ShowChoice(0, Copy("m10.jingwan.close", zh));
                        shouldFocus = true;
                        break;
                    }
                    heading.text = Copy("rc02.zheng_yuan.title.shack", zh);
                    body.text = lastScene + Copy("rc02.zheng_yuan.shack.body", zh);
                    ShowChoice(0, Copy("rc02.zheng_yuan.choice.who", zh));
                    shouldFocus = true;
                    break;

                case RC02Stage.DeskDecision:
                    heading.text = Copy("rc02.zheng_yuan.title.desk", zh);
                    if (lastAttempt == RC02AdoptionCompanionship.SpeakForHer)
                    {
                        body.text = Copy("rc02.zheng_yuan.desk.spoke_for_her", zh);
                    }
                    else if (lastAttempt == RC02AdoptionCompanionship.WaitQuietly)
                    {
                        body.text = Copy("rc02.zheng_yuan.desk.waited", zh);
                    }
                    else
                    {
                        body.text = Copy(openedAtDesk ? "rc02.zheng_yuan.desk.intro" : "rc02.zheng_yuan.desk.who", zh);
                    }
                    ShowChoice(0, RpgChoiceConsequences.Label(Copy("rc02.zheng_yuan.choice.expose", zh), Copy("rc02.zheng_yuan.choice.expose_cost", zh), zh), !submitting);
                    ShowChoice(1, RpgChoiceConsequences.Label(Copy("rc02.zheng_yuan.choice.exception", zh), Copy("rc02.zheng_yuan.choice.exception_cost", zh), zh), !submitting);
                    ShowChoice(2, AnotherDay
                        ? Copy("rc02.zheng_yuan.choice.another_day", zh)
                        : Copy("rc02.zheng_yuan.choice.adopt", zh), !submitting);
                    shouldFocus = !submitting;
                    break;

                case RC02Stage.AdoptionNameMoment:
                    heading.text = Copy("rc02.zheng_yuan.title.name", zh);
                    if (session.MotherCalledShiLeng && session.ShiLengConsented)
                    {
                        body.text = Copy("rc02.zheng_yuan.name.consented", zh);
                        ShowChoice(0, Copy("rc02.zheng_yuan.choice.register", zh), !submitting);
                    }
                    else
                    {
                        body.text = (adoptionRetry
                                ? Copy("rc02.zheng_yuan.name.retry", zh)
                                : Copy("rc02.zheng_yuan.name.intro", zh)) +
                            (session.RealZhengYuanFound
                                ? Copy("rc02.zheng_yuan.name.found", zh)
                                : Copy("rc02.zheng_yuan.name.waiting", zh)) +
                            Copy("rc02.zheng_yuan.name.condition", zh);
                        ShowChoice(0, Copy("rc02.zheng_yuan.choice.wait_for_her", zh));
                        ShowChoice(1, Copy("rc02.zheng_yuan.choice.speak_for_her", zh));
                    }
                    shouldFocus = !submitting;
                    break;

                case RC02Stage.Completed:
                    heading.text = Copy("rc02.zheng_yuan.title.intake_end", zh);
                    RC02Resolution? settled = session.CompletedRecord.HasValue
                        ? session.CompletedRecord.Value.Resolution
                        : (RC02Resolution?)null;
                    if (settled == RC02Resolution.ExposeImpostor)
                    {
                        body.text = Copy("rc02.zheng_yuan.ending.expose", zh);
                    }
                    else if (settled == RC02Resolution.AllowByException)
                    {
                        body.text = Copy("rc02.zheng_yuan.ending.exception", zh);
                    }
                    else
                    {
                        body.text = Copy("rc02.zheng_yuan.ending.adopt", zh);
                    }
                    break;
            }
            lastRenderedPassageKey = passageKey;
            if (pager != null)
            {
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
            if (shouldFocus)
                FocusFirstInteractable();
        }

        // FinishAll raises PageTurned synchronously. A layout/localization
        // restore must not re-enter Refresh through our own page callback.
        private void RestoreFinishedPager()
        {
            restoringFinishedPager = true;
            try
            {
                if (pager.IsReading)
                    pager.FinishAll();
                pager.RevealPage();
            }
            finally
            {
                restoringFinishedPager = false;
            }
        }

        private string CurrentPassageKey() =>
            $"{(int)session.Stage}:{(int)lastCheck}:{(lastAttempt.HasValue ? (int)lastAttempt.Value : -1)}:" +
            $"{(adoptionRetry ? 1 : 0)}:{(session.MotherCalledShiLeng && session.ShiLengConsented ? 1 : 0)}:" +
            $"{(session.RealZhengYuanFound ? 1 : 0)}:" +
            $"{(session.CompletedRecord.HasValue ? (int)session.CompletedRecord.Value.Resolution : -1)}:" +
            $"{(leaveForNow != null ? 1 : 0)}:{(openedAtDesk ? 1 : 0)}";

        // After a naming that did not happen, the adoption is for another day.
        private bool AnotherDay => leaveForNow != null && lastAttempt.HasValue;

        private static string CheckScene(RC02IntakeChecks check, bool zh)
        {
            switch (check)
            {
                case RC02IntakeChecks.UpperLeftToothCheck:
                    return Copy("rc02.zheng_yuan.check.teeth", zh);
                case RC02IntakeChecks.BattleFlankQuestion:
                    return Copy("rc02.zheng_yuan.check.flank", zh);
                default:
                    return Copy("rc02.zheng_yuan.check.hand", zh);
            }
        }

        // M9: copy lives in tools/localization/strings/rc02_zheng_yuan.json and the saved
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
                case RC02Stage.IntakeVerification:
                    RC02IntakeChecks check = index == 0
                        ? RC02IntakeChecks.UpperLeftToothCheck
                        : index == 1
                            ? RC02IntakeChecks.BattleFlankQuestion
                            : RC02IntakeChecks.DominantHandQuestion;
                    if (session.TryCompleteIntakeCheck(check))
                    {
                        lastCheck = check;
                        Refresh();
                    }
                    break;

                case RC02Stage.RoofConfession:
                    if (index == 0 && leaveForNow != null)
                    {
                        leaveForNow();
                        return;
                    }
                    if (index == 0 && session.TryHearRoofConfession()) Refresh();
                    break;

                case RC02Stage.DeskDecision:
                    if (submitting) return;
                    if (index == 2 && AnotherDay)
                    {
                        leaveForNow();
                        return;
                    }
                    if (index == 2)
                    {
                        if (session.TryBeginAdoptionNegotiation())
                        {
                            adoptionRetry = lastAttempt.HasValue;
                            lastAttempt = null;
                            Refresh();
                        }
                        return;
                    }
                    SubmitResolution(index == 0
                        ? RC02Resolution.ExposeImpostor
                        : RC02Resolution.AllowByException);
                    break;

                case RC02Stage.AdoptionNameMoment:
                    if (submitting) return;
                    if (session.MotherCalledShiLeng && session.ShiLengConsented)
                    {
                        if (index == 0)
                            SubmitResolution(RC02Resolution.AdoptAsShiLeng);
                        return;
                    }
                    var companionship = index == 0
                        ? RC02AdoptionCompanionship.WaitQuietly
                        : RC02AdoptionCompanionship.SpeakForHer;
                    if (!session.TryResolveAdoptionMoment(companionship, shiLengWillingForAdoption()) &&
                        session.Stage == RC02Stage.DeskDecision)
                        lastAttempt = companionship;
                    Refresh();
                    break;
            }
        }

        private void SubmitResolution(RC02Resolution resolution)
        {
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
