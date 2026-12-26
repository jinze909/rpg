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
        // Who is actually at the pass on route A (SCENE_SCRIPT_M14 A·栈桥 /
        // A·跳板 / A·港务): the companions M13 seated, and Han Qiao while
        // still in office with his box of credentials.
        private readonly M13CompanionPresence companions;
        private readonly bool hanQiaoInOffice;
        private enum RouteBlock { None, Supervision, PortGuarantee, BothAuthorizations, Bells, FogRelay }
        private RouteBlock routeBlock;
        // Starts the fight on the tower stairs (null: route B reads as written).
        private readonly Func<Action<M14BellTowerFightOutcome>, IDisposable> startTowerFight;
        private IDisposable activeTowerFight;
        private object towerFightToken;
        private M14BellTowerFightOutcome? towerFightOutcome;
        private bool submitting;
        private bool handlingChoice;
        private bool refreshing;
        private bool civilianCountsChanged;
        private bool invalidCensusRecheckPending;
        private bool civilianCountRetryBlocked;
        private M14CivilianCounts? shownCivilianCounts;
        private const float PhonePrimaryControlHeight = 136f;

        private bool disposed;
        private bool narrowChoiceLayout;
        private bool shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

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
        /// <summary>Route B before the stairs are taken: choice 0 opens the fight.</summary>
        public Button StormTowerButton => choiceButtons[0];
        public bool OffersTowerFight => startTowerFight != null && !towerFightOutcome.HasValue &&
            session.Phase == M14Phase.RouteExecution &&
            session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault;
        /// <summary>The tower fight is on screen and this panel is hidden under it.</summary>
        public bool TowerFightActive => activeTowerFight != null;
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
            Action<M14AyuanOutcome> onAyuanSubmitted,
            M13CompanionPresence companions = default,
            bool hanQiaoInOffice = false,
            Func<Action<M14BellTowerFightOutcome>, IDisposable> startTowerFight = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.companions = companions;
            this.hanQiaoInOffice = hanQiaoInOffice;
            this.startTowerFight = startTowerFight;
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
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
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
            (activeTowerFight as M14BellTowerFight)?.LayoutForViewportAspect(aspect);
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool narrow = aspect <= 0.60f;
            bool shortPortrait = narrow && aspect >= 0.50f;
            if (narrowChoiceLayout == narrow && shortPortraitLayout == shortPortrait) return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                (string.Equals(completedPassageKey, CurrentPassageKey(), StringComparison.Ordinal) ||
                 pager.PageIndex > 0);
            narrowChoiceLayout = narrow;
            shortPortraitLayout = shortPortrait;

            // Grow toward the top in portrait so the nameplate and the
            // paginated text can be read without moving the decision targets.
            // Short 16:9 phones (320x568) expand Next and choice rows to 44px+.
            const float wideHeight = 268f;
            const float portraitChoicesHeight = 480f;
            // Give the larger portrait Next its own vertical space without
            // reducing the body height or moving the three choice targets.
            float portraitNextSpace = narrow ? 30f : 0f;
            float height = shortPortrait ? 880f : narrow ? 552f + portraitNextSpace : wideHeight;
            float addedHalf = (height - wideHeight) * 0.5f;
            float portraitReadingGrowth = narrow ? height - portraitChoicesHeight : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, 144f + addedHalf);
            heading.rectTransform.anchoredPosition = new Vector2(0f, shortPortrait ? 396f : 108f + addedHalf);
            heading.rectTransform.sizeDelta = new Vector2(842f, narrow ? 42f : 30f);
            heading.fontSize = heading.resizeTextMaxSize = narrow ? 33 : 21;
            heading.resizeTextMinSize = narrow ? 30 : 10;

            float textHeight = narrow ? 176f : 112f;
            body.rectTransform.sizeDelta = new Vector2(842f, textHeight);
            body.rectTransform.anchoredPosition = new Vector2(0f,
                shortPortrait ? 250f : 34f + addedHalf + (textHeight - 112f) * 0.5f - portraitReadingGrowth + portraitNextSpace);
            body.fontSize = body.resizeTextMaxSize = narrow ? 36 : 18;

            if (pager != null)
            {
                // Keep the pager's anchor and reserved text footer. Grow the
                // portrait control left/down so its ink occupies the footer;
                // choices are not interactable while Next is visible.
                var next = (RectTransform)pager.NextButton.transform;
                next.pivot = shortPortrait ? new Vector2(1f, 1f) : narrow ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
                next.sizeDelta = shortPortrait
                    ? new Vector2(200f, PhonePrimaryControlHeight)
                    : narrow ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
                var label = pager.NextButton.GetComponentInChildren<Text>(true);
                label.fontSize = label.resizeTextMaxSize = narrow ? 30 : 14;
                label.resizeTextForBestFit = !narrow;
            }

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                rect.anchoredPosition = shortPortrait
                    ? new Vector2(0f, -50f - 148f * i)
                    : narrow ? new Vector2(0f, 20f - portraitReadingGrowth * 0.5f - 92f * i)
                    : new Vector2((i - 1) * 282f, -86f);
                rect.sizeDelta = shortPortrait
                    ? new Vector2(840f, PhonePrimaryControlHeight)
                    : narrow ? new Vector2(840f, 84f) : new Vector2(272f, 46f);
                // These short decisions need the same nominal reading size as
                // the passage on phones. Keep the original wide best-fit behavior.
                Text caption = choiceLabels[i];
                caption.fontSize = narrow ? 36 : 16;
                caption.resizeTextForBestFit = !narrow;
                caption.resizeTextMinSize = narrow ? 36 : 14;
                caption.resizeTextMaxSize = narrow ? 36 : 16;
            }
            if (sameRenderedPassage)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                if (!submitting && session.Phase != M14Phase.Completed)
                    FocusFirstInteractable();
            }
            else
            {
                pager?.Sync();
            }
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
            if (disposed || refreshing || restoringFinishedPager || IsDestroyedExternally()) return;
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
                        heading.text = Copy("m14.final_passage.title.square_day", zh);
                        body.text = SquareArrival(zh);
                        ShowChoice(0, Copy("m14.final_passage.choice.relieve_lu", zh));
                        ShowChoice(1, Copy("m14.final_passage.choice.detain_lu", zh));
                        ShowChoice(2, Copy("m14.final_passage.choice.lu_leaves", zh));
                    }
                    else if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                    {
                        heading.text = Copy("m14.final_passage.title.tower_night", zh);
                        if (OffersTowerFight)
                        {
                            body.text = Copy("m14.tower_fight.stairs", zh);
                            ShowChoice(0, Copy("m14.tower_fight.choice.storm", zh));
                        }
                        else
                        {
                            body.text = TowerNight(zh);
                            ShowChoice(0, Copy("m14.final_passage.choice.escort_stop", zh));
                            ShowChoice(1, Copy("m14.final_passage.choice.pursue", zh));
                        }
                    }
                    else
                    {
                        heading.text = Copy("m14.final_passage.title.canal", zh);
                        bool bonusAvailable = fogMasteryBonusAvailable();
                        if (disposed || IsDestroyedExternally()) return;
                        string bonusNote = bonusAvailable
                            ? Copy("m14.final_passage.canal.fog_mastery", zh)
                            : string.Empty;
                        body.text = CanalNight(zh, bonusNote);
                        ShowChoice(0, Copy("m14.final_passage.choice.relay_land", zh));
                    }
                    // After a refused attempt, show only what just happened
                    // (a changed text would page the whole scene again).
                    if (routeBlock != RouteBlock.None)
                        body.text = RouteBlockNotice(zh);
                    break;

                case M14Phase.CivilianExitVerification:
                    heading.text = Copy("m14.final_passage.title.census", zh);
                    M14CivilianCounts counts = updatedCounts ?? readCivilianCounts();
                    if (disposed || IsDestroyedExternally()) return;
                    shownCivilianCounts = counts;
                    string tally = string.Format(Copy("m14.final_passage.census.tally", zh),
                        counts.Departing, counts.Staying, counts.Undecided);
                    if (!M14FinalPassageFacts.HasValidCivilianCounts(session.Departure.Route,
                        counts.Departing, counts.Staying, counts.Undecided))
                    {
                        invalidCensusRecheckPending = true;
                        // Do not narrate an established exit or offer a signature for
                        // a census the authoritative settlement rules will reject.
                        string reason = counts.Departing == 0 && counts.Staying >= 0 &&
                            counts.Undecided >= 0 &&
                            session.Departure.Route != M13ApproachRoute.RouteASupervisedCivilian
                            ? Copy("m14.final_passage.census.no_departures", zh)
                            : Copy("m14.final_passage.census.invalid", zh);
                        body.text = reason + "\n" + tally;
                        ShowChoice(0, Copy("m14.final_passage.choice.recheck", zh));
                    }
                    else if (invalidCensusRecheckPending)
                    {
                        body.text = Copy("m14.final_passage.census.updated", zh) + tally;
                        ShowChoice(0, Copy("m14.final_passage.choice.recheck", zh));
                    }
                    else
                    {
                        body.text = civilianCountsChanged
                            ? Copy("m14.final_passage.census.changed", zh) + tally
                            : ExitScene(zh, counts) + "\n" + tally;
                        ShowChoice(0, civilianCountsChanged
                            ? Copy("m14.final_passage.choice.sign_new", zh)
                            : Copy("m14.final_passage.choice.sign", zh));
                    }
                    break;

                case M14Phase.AyuanPositionResolution:
                    if (session.Departure.CanAyuanSufferHighRiskOutcome)
                    {
                        heading.text = Copy("m14.final_passage.title.ayuan_post", zh);
                        bool bellTower = session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault;
                        string post = bellTower
                            ? Copy("m14.final_passage.ayuan.post_tower", zh)
                            : Copy("m14.final_passage.ayuan.post_canal", zh);
                        body.text = string.Format(Copy("m14.final_passage.ayuan.body", zh), RouteCost(zh), post,
                            RpgChoiceConsequences.Pick(
                                Copy("m14.final_passage.ayuan.last_choice", zh),
                                Copy("m14.final_passage.ayuan.last_choice_outcomes", zh)));
                        // The outcomes stay off the buttons and out of the line above
                        // unless the player turned on choice outcomes in the pause menu.
                        ShowChoice(0, RpgChoiceConsequences.Label(Copy("m14.final_passage.choice.drag_back", zh), Copy("m14.final_passage.choice.drag_back_cost", zh), zh), !submitting);
                        ShowChoice(1, RpgChoiceConsequences.Label(Copy("m14.final_passage.choice.hold_passage", zh), Copy("m14.final_passage.choice.hold_passage_cost", zh), zh), !submitting);
                    }
                    else
                    {
                        heading.text = Copy("m14.final_passage.title.cast_off", zh);
                        body.text = CastOffScene(zh);
                        ShowChoice(0, Copy("m14.final_passage.choice.all_aboard", zh), !submitting);
                    }
                    if (civilianCountRetryBlocked)
                        body.text = Copy("m14.final_passage.census.retry_blocked", zh) + body.text;
                    break;

                case M14Phase.Completed:
                    heading.text = Copy("m14.final_passage.title.pulling_away", zh);
                    body.text = session.VerifiedDepartingCount == 0
                        ? Copy("m14.final_passage.away.one_boat", zh)
                        : Copy("m14.final_passage.away.boats", zh);
                    if (session.VerifiedStayingCount > 0)
                        body.text += Copy("m14.final_passage.away.stayers", zh);
                    if (session.UndecidedHoldingTicketCount > 0)
                        body.text += Copy("m14.final_passage.away.undecided", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            // The tower fight owns focus while this panel is hidden under it.
            if (!submitting && activeTowerFight == null && session.Phase != M14Phase.Completed)
                FocusFirstInteractable();
        }

        private string CurrentPassageKey()
        {
            string countsKey = shownCivilianCounts.HasValue
                ? $"{shownCivilianCounts.Value.Departing},{shownCivilianCounts.Value.Staying},{shownCivilianCounts.Value.Undecided}"
                : "none";
            return $"{session.Phase}:{session.Departure.Route}:{session.Departure.CanAyuanSufferHighRiskOutcome}:{routeBlock}:{towerFightOutcome}:{invalidCensusRecheckPending}:{civilianCountsChanged}:{civilianCountRetryBlocked}:{submitting}:{countsKey}:{session.LuJunDisposition}:{session.BorderForceAction}:{session.VerifiedDepartingCount}:{session.VerifiedStayingCount}:{session.UndecidedHoldingTicketCount}";
        }

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool finishedCurrentPassage =
                samePassage &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            if (finishedCurrentPassage)
                completedPassageKey = passageKey;
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || finishedCurrentPassage);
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

        // M9: copy lives in tools/localization/strings/m14_final_passage.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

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
            if (disposed || handlingChoice || refreshing || activeTowerFight != null || IsDestroyedExternally() ||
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
                    return Copy("m14.final_passage.block.supervision", zh);
                case RouteBlock.PortGuarantee:
                    return Copy("m14.final_passage.block.port_guarantee", zh);
                case RouteBlock.BothAuthorizations:
                    return Copy("m14.final_passage.block.both", zh);
                case RouteBlock.Bells:
                    return Copy("m14.final_passage.block.bells", zh);
                case RouteBlock.FogRelay:
                    return Copy("m14.final_passage.block.fog_relay", zh);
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
                    ? Copy("m14.final_passage.exit.entry_yi_lei", zh)
                    : Copy("m14.final_passage.exit.entry_verified", zh);
                string luJun = FormatRouteALuJun(zh, yiLei, luJunAtPass, string.Empty);
                // The census may legally contain no departing or undecided civilians.
                // Do not stage the standard-path boarding/deferral on those paths.
                if (counts.Departing <= 0 || counts.Undecided <= 0)
                {
                    string account = Copy("m14.final_passage.exit.account", zh);
                    if (counts.Departing > 0)
                        account += Copy("m14.final_passage.exit.departing", zh);
                    if (counts.Undecided > 0)
                        account += yiLei
                            ? Copy("m14.final_passage.exit.undecided_yi_lei", zh)
                            : Copy("m14.final_passage.exit.undecided_supervisor", zh);
                    if (counts.Staying > 0)
                        account += Copy("m14.final_passage.exit.staying", zh);
                    return verifiedEntry + account + luJun;
                }
                // 二·两张桌子, standard path: the blue cloth piling up on the
                // table corner, and those who keep theirs and go back to the
                // wall, between Lu Jun on the balcony and his afternoon.
                string cloth = (counts.Departing > 1
                        ? Copy("m14.final_passage.exit.blue_cloth", zh) : string.Empty) +
                    (counts.Staying > 0
                        ? Copy(yiLei ? "m14.final_passage.exit.kept_cloth_yi_lei"
                            : "m14.final_passage.exit.kept_cloth_supervisor", zh)
                        : string.Empty);
                return verifiedEntry + (yiLei
                    ? Copy("m14.final_passage.exit.line_yi_lei", zh)
                    : Copy("m14.final_passage.exit.line_supervisor", zh)) +
                    FormatRouteALuJun(zh, yiLei, luJunAtPass, cloth);
            }
            if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
            {
                return session.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses
                    ? Copy("m14.final_passage.exit.route_b_seized", zh)
                    : Copy("m14.final_passage.exit.route_b_held", zh);
            }
            return Copy("m14.final_passage.exit.canal", zh);
        }

        // tables: what happens at the two tables while Lu Jun watches; it goes
        // between the balcony and his afternoon, or before the disposition
        // when he is not at the pass.
        private string FormatRouteALuJun(bool zh, bool yiLei, bool luJunAtPass, string tables)
        {
            if (luJunAtPass)
            {
                string balcony = Copy("m14.final_passage.lu.balcony", zh);
                string custodian = Copy(yiLei ? "m14.final_passage.lu.custodian_yi_lei" : "m14.final_passage.lu.custodian_supervisor", zh);
                string afternoon;
                switch (session.LuJunDisposition)
                {
                    case M14LuJunDisposition.RelievedOfCommand:
                        afternoon = string.Format(Copy("m14.final_passage.lu.relieved_at_pass", zh), custodian);
                        break;
                    case M14LuJunDisposition.Detained:
                        afternoon = string.Format(Copy("m14.final_passage.lu.detained_at_pass", zh), custodian);
                        break;
                    case M14LuJunDisposition.WithdrewWithVolunteers:
                        afternoon = Copy("m14.final_passage.lu.withdrew_at_pass", zh);
                        break;
                    default:
                        return string.Empty;
                }
                // The afternoon line follows the balcony on the same line; after
                // the tables it starts a line of its own.
                return string.IsNullOrEmpty(tables)
                    ? balcony + afternoon
                    : balcony + tables + afternoon.TrimStart(' ');
            }
            string before = tables.TrimStart('\n');
            switch (session.LuJunDisposition)
            {
                case M14LuJunDisposition.RelievedOfCommand:
                    return before + Copy("m14.final_passage.lu.relieved", zh);
                case M14LuJunDisposition.Detained:
                    return before + Copy("m14.final_passage.lu.detained", zh);
                case M14LuJunDisposition.WithdrewWithVolunteers:
                    return before + Copy("m14.final_passage.lu.withdrew", zh);
                default:
                    return before;
            }
        }

        // 一·近岸码头, route A: you walk in at the front; Yi Lei and Han Qiao
        // beside you only when they are there with their papers; the
        // companions M13 seated hold the pier and the gangplank.
        internal string SquareArrival(bool zh)
        {
            string square = Copy("m14.final_passage.square.body", zh);
            int split = square.IndexOf('\n');
            string landing = split >= 0 ? square.Substring(0, split + 1) : square + "\n";
            string rest = split >= 0 ? square.Substring(split + 1) : string.Empty;
            var walk = new System.Text.StringBuilder(landing);
            walk.Append(Copy("m14.final_passage.square.walk_in", zh)).Append('\n');
            if (session.YiLeiPresentWithAuthority)
                walk.Append(Copy("m14.final_passage.square.yi_lei", zh)).Append('\n');
            if (hanQiaoInOffice)
                walk.Append(Copy("m14.final_passage.square.han_qiao", zh)).Append('\n');
            string pier = PierLine(zh);
            if (pier.Length > 0)
                walk.Append(pier).Append('\n');
            if (companions.TaoJiPresent)
                walk.Append(Copy("m14.final_passage.pier.tao_ji", zh)).Append('\n');
            return walk.Append(rest).ToString();
        }

        // SCENE_SCRIPT_M14 实现注记 B·潜入: Shen Li, Oulin and Xiaoqi slip in
        // by the outer channel only when M13 seated them; whoever is missing
        // is a deckhand the boatyard picked, so the lock still gets opened.
        internal string TowerNight(bool zh)
        {
            string tower = Copy("m14.final_passage.tower.body", zh);
            int firstLine = tower.IndexOf('\n');
            var crew = new System.Collections.Generic.List<string>();
            if (companions.ShenLiPresent) crew.Add(Copy("m14.final_passage.pier.name.shen_li", zh));
            if (companions.OulinPresent) crew.Add(Copy("m14.final_passage.pier.name.oulin", zh));
            if (companions.XiaoqiPresent) crew.Add(Copy("m14.final_passage.pier.name.xiaoqi", zh));
            string inlet = CrewLine(crew, "m14.final_passage.tower.inlet", zh);
            // After a lost fight that same crew is who opened the stairs.
            if (towerFightOutcome == M14BellTowerFightOutcome.Relieved)
                inlet += Copy("m14.tower_fight.relieved", zh) + "\n";
            return firstLine < 0
                ? tower + "\n" + inlet
                : tower.Substring(0, firstLine + 1) + inlet + tower.Substring(firstLine + 1);
        }

        // C·开闸: Shen Li, Oulin and Tao Ji take the rusted sluice apart only
        // when M13 seated them; a hired shipwright fills each missing place.
        internal string CanalNight(bool zh, string bonusNote)
        {
            var crew = new System.Collections.Generic.List<string>();
            if (companions.ShenLiPresent) crew.Add(Copy("m14.final_passage.pier.name.shen_li", zh));
            if (companions.OulinPresent) crew.Add(Copy("m14.final_passage.pier.name.oulin", zh));
            if (companions.TaoJiPresent) crew.Add(Copy("m14.final_passage.pier.name.tao_ji", zh));
            return Copy(session.LeadLampShadedByQiCup
                    ? "m14.final_passage.canal.body_qi_cup"
                    : "m14.final_passage.canal.body", zh) +
                CrewLine(crew, "m14.final_passage.canal.sluice", zh) +
                (bonusNote ?? string.Empty) + Copy("m14.final_passage.canal.relay", zh);
        }

        // "{prefix}.hands" when nobody is here; "{prefix}.one" / ".many" with
        // the names, then "{prefix}.rest" when the boatyard filled a place.
        private string CrewLine(System.Collections.Generic.List<string> names, string prefix, bool zh)
        {
            if (names.Count == 0)
                return Copy(prefix + ".hands", zh);
            string joined = names.Count == 1 ? names[0]
                : string.Join(Copy("m14.final_passage.pier.comma", zh), names.GetRange(0, names.Count - 1)) +
                    Copy("m14.final_passage.pier.and", zh) + names[names.Count - 1];
            string text = string.Format(Copy(prefix + (names.Count == 1 ? ".one" : ".many"), zh), joined);
            if (names.Count < 3)
                text += Copy(prefix + ".rest", zh);
            return text;
        }

        private string PierLine(bool zh)
        {
            var names = new System.Collections.Generic.List<string>();
            if (companions.ShenLiPresent) names.Add(Copy("m14.final_passage.pier.name.shen_li", zh));
            if (companions.OulinPresent) names.Add(Copy("m14.final_passage.pier.name.oulin", zh));
            if (companions.XiaoqiPresent) names.Add(Copy("m14.final_passage.pier.name.xiaoqi", zh));
            if (names.Count == 0)
                return string.Empty;
            string joined = names.Count == 1 ? names[0]
                : string.Join(Copy("m14.final_passage.pier.comma", zh), names.GetRange(0, names.Count - 1)) +
                    Copy("m14.final_passage.pier.and", zh) + names[names.Count - 1];
            string text = string.Format(Copy(names.Count == 1
                ? "m14.final_passage.pier.stay_one" : "m14.final_passage.pier.stay_many", zh), joined);
            if (companions.ShenLiPresent)
                text += Copy("m14.final_passage.pier.shen_li", zh);
            if (companions.OulinPresent)
                text += Copy("m14.final_passage.pier.oulin", zh);
            if (companions.XiaoqiPresent)
                text += Copy(companions.OulinPresent
                    ? "m14.final_passage.pier.xiaoqi_between" : "m14.final_passage.pier.xiaoqi_beside", zh);
            return text;
        }

        // What getting through cost on this route.
        private string RouteCost(bool zh)
        {
            if (session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian)
            {
                // Shen Li listens to the winch she checked that morning.
                string cost = Copy("m14.final_passage.cost.route_a", zh);
                int grate = cost.IndexOf('\n');
                if (companions.ShenLiPresent && grate >= 0)
                    cost = cost.Substring(0, grate + 1) +
                        Copy("m14.final_passage.cost.shen_li_winch", zh) + "\n" +
                        cost.Substring(grate + 1);
                return (session.VerifiedDepartingCount > 0
                        ? Copy("m14.final_passage.cost.route_a_boarded", zh)
                        : Copy("m14.final_passage.cost.route_a_none_boarded", zh)) + cost;
            }
            if (session.Departure.Route == M13ApproachRoute.RouteBBellTowerAssault)
                return Copy("m14.final_passage.cost.route_b", zh) +
                    (session.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses
                        ? Copy("m14.final_passage.cost.route_b_seized", zh) : "\n");
            return Copy("m14.final_passage.cost.canal", zh);
        }

        // What getting through cost, and A Yuan at the helm.
        internal string CastOffScene(bool zh)
        {
            bool routeA = session.Departure.Route == M13ApproachRoute.RouteASupervisedCivilian;
            string helm = routeA
                ? Copy("m14.final_passage.helm.route_a", zh)
                : Copy("m14.final_passage.helm.relief", zh);
            return RouteCost(zh) + (routeA ? RouteAPullingAway(zh) : string.Empty) +
                helm + Copy("m14.final_passage.helm.cast_off", zh);
        }

        // 三·代价, route A, before A Yuan pushes off: Yi Lei closes the book,
        // the boats leave the dock, and on the standard path the man with the
        // ticket in his sleeve waits ashore for first light. The host closes
        // the panel as soon as the passage is recorded, so the Completed page
        // is never read; this is where the player sees the boats go.
        private string RouteAPullingAway(bool zh)
        {
            string text = (session.YiLeiPresentWithAuthority
                    ? Copy("m14.final_passage.away.book_closed", zh) : string.Empty) +
                (hanQiaoInOffice
                    ? Copy("m14.final_passage.away.han_qiao_box", zh) + "\n" : string.Empty) +
                (session.VerifiedDepartingCount == 0
                    ? Copy("m14.final_passage.away.one_boat", zh)
                    : Copy("m14.final_passage.away.boats", zh));
            if (session.VerifiedStayingCount > 0)
                text += Copy("m14.final_passage.away.stayers", zh);
            if (session.VerifiedDepartingCount > 0 && session.UndecidedHoldingTicketCount > 0)
                text += Copy("m14.final_passage.away.sleeve_man", zh);
            else if (session.UndecidedHoldingTicketCount > 0)
                text += Copy("m14.final_passage.away.undecided", zh);
            return text + "\n";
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
                        else if (OffersTowerFight)
                            BeginTowerFight();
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

        private void BeginTowerFight()
        {
            // The fight has its own full-screen panel; this one steps aside.
            canvasObject.SetActive(false);
            var token = new object();
            towerFightToken = token;
            IDisposable started = null;
            try
            {
                started = startTowerFight(outcome => HandleTowerFightFinished(token, outcome));
            }
            finally
            {
                if (ReferenceEquals(towerFightToken, token) && started != null)
                {
                    activeTowerFight = started;
                }
                else if (ReferenceEquals(towerFightToken, token))
                {
                    towerFightToken = null;
                    if (!disposed && canvasObject != null)
                        canvasObject.SetActive(true);
                }
            }
        }

        // Every ending leads to the bell: a win, the crew's help after a loss,
        // or no ORK here. The route itself is still settled by the next choice.
        private void HandleTowerFightFinished(object token, M14BellTowerFightOutcome outcome)
        {
            if (!ReferenceEquals(towerFightToken, token))
                return;
            towerFightToken = null;
            activeTowerFight = null;
            if (disposed || IsDestroyedExternally())
                return;
            towerFightOutcome = outcome;
            canvasObject.SetActive(true);
            Refresh();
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
            towerFightToken = null;
            IDisposable towerFight = activeTowerFight;
            activeTowerFight = null;
            towerFight?.Dispose();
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
