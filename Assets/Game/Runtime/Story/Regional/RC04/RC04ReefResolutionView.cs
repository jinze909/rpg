using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC04 on-reef choice panel, downstream from the three verified fog
    /// rounds and a real scene-owned landing. Never invents a safe boat,
    /// A Yuan's presence, combat victory, Ding Yue's arrival on shore,
    /// willing patrol crew, or money already paid for the decoy.
    ///
    /// The scene callback is the single authority to record the outcome
    /// through RC04DingYueReefSession.TryResolveReef/Makinom.
    /// </summary>
    public sealed class RC04ReefResolutionView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text story;
        private readonly Button[] buttons = new Button[4];
        private readonly Text[] labels = new Text[4];
        // SCENE_SCRIPT_RC04 三·揭: one question to Ding Yue before the three
        // ways open. Asked only when the scene says the reef is reached on
        // Qi Que's own boat (AskBeforeChoosing); kept in memory for this trip.
        private readonly Button[] questionButtons = new Button[2];
        private readonly Text[] questionLabels = new Text[2];
        private bool askFirst;
        private int questionAsked; // 0 not yet, 1 the beast, 2 the names
        private readonly RC04Resolution[] choices = new[]
        {
            RC04Resolution.KillMimicBeastWithAyuanSong,
            RC04Resolution.KillMimicBeastWithPreparedDecoy,
            RC04Resolution.BringDingYueBack,
            RC04Resolution.LeaveWithSignalBeacon
        };
        private readonly RC04DingYueReefSession session;
        private Func<RC04Resolution, bool> verifiedSceneConditions;
        private Func<RC04Resolution, bool> onResolutionRequested;
        // The scene may start the work a kill needs (A Yuan's song or the
        // decoy ambush, and the fight) from the kill's own button.
        private Func<RC04Resolution, bool> canPrepare;
        private Action<RC04Resolution> onPreparationRequested;
        private bool submitting;
        private bool delivered;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Story => story;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button SongKillButton => buttons[0];
        public Button DecoyKillButton => buttons[1];
        public Button BringDingYueButton => buttons[2];
        public Button BeaconButton => buttons[3];
        /// <summary>"雾里那只怪物学会了你的声音……你知道吗？"</summary>
        public Button AskAboutTheBeastButton => questionButtons[0];
        /// <summary>"你为什么每晚都要对着雾叫名字？"</summary>
        public Button AskAboutTheNamesButton => questionButtons[1];
        /// <summary>The reef waits for the one question to Ding Yue.</summary>
        public bool AwaitingQuestion =>
            askFirst && questionAsked == 0 && !delivered && !session.IsResolved &&
            session.TidalWindowLocated;
        public bool ResolutionDelivered => delivered;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC04ReefResolutionView(
            Transform parent,
            RC04DingYueReefSession session,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<RC04Resolution, bool> onResolutionRequested)
            : this(parent, session, verifiedSceneConditions, onResolutionRequested, null, null)
        {
        }

        /// <param name="canPrepare">True when the scene can start what a kill
        /// still lacks (the song or the decoy ambush and the fight).</param>
        /// <param name="onPreparationRequested">Starts it; the scene brings the
        /// player back with <see cref="ReturnFromPreparation"/>.</param>
        public RC04ReefResolutionView(
            Transform parent,
            RC04DingYueReefSession session,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<RC04Resolution, bool> onResolutionRequested,
            Func<RC04Resolution, bool> canPrepare,
            Action<RC04Resolution> onPreparationRequested)
        {
            this.canPrepare = canPrepare;
            this.onPreparationRequested = onPreparationRequested;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.verifiedSceneConditions = verifiedSceneConditions ??
                throw new ArgumentNullException(nameof(verifiedSceneConditions));
            this.onResolutionRequested = onResolutionRequested ??
                throw new ArgumentNullException(nameof(onResolutionRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC04 reef resolution canvas", 141).gameObject;

            var holder = new GameObject("RC04 reef resolution bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 286f);
            panel.anchoredPosition = new Vector2(0f, 154f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "RC04 resolution border",
                new Vector2(904f, 286f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC04 resolution backing",
                new Vector2(900f, 282f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 115f), new Vector2(842f, 27f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            story = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 53f), new Vector2(842f, 89f), ink);
            story.alignment = TextAnchor.UpperLeft;
            story.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-222f, -50f),
                new Vector2(222f, -50f),
                new Vector2(-222f, -103f),
                new Vector2(222f, -103f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                int choice = i;
                buttons[i] = RpgUiTheme.CreateButton(
                    panel, "RC04 resolution " + choices[i], positions[i],
                    new Vector2(426f, 40f), 14, out labels[i]);
                buttons[i].onClick.AddListener(() => Choose(choice));
            }
            for (int i = 0; i < questionButtons.Length; i++)
            {
                int question = i + 1;
                questionButtons[i] = RpgUiTheme.CreateButton(
                    panel, "RC04 reef question " + question, positions[i],
                    new Vector2(426f, 40f), 14, out questionLabels[i]);
                questionButtons[i].onClick.AddListener(() => Ask(question));
                questionButtons[i].gameObject.SetActive(false);
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the scene and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(story, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Ding Yue", "丁岳", "The fisherwoman", "渔婆", "A Yuan", "阿鸢", "Qi Que", "祁雀");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);
            pager.HoldChoices(questionButtons);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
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
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // On the narrow short screen, 132 authored units are 44 pixels,
            // not the old 24. Grow the panel rather than shrinking the story or text.
            float height = shortPortrait ? 1068f : portrait ? 860f : 286f;
            float lift = shortPortrait ? 104f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f + lift : 154f);

            SetRect(heading.rectTransform, 0f, portrait ? 382f + lift : 115f, 842f, portrait ? 56f : 27f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(story.rectTransform, 0f, portrait ? 176f + lift : 53f, 842f, portrait ? 320f : 89f);
            // At the narrow 320px reference, 36 canvas units render at 12px.
            // Keep the body readable and let the existing pager wrap the copy;
            // the landscape body and the reserved choices/footer stay unchanged.
            SetType(story, portrait ? 36 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-222f, -50f),
                new Vector2(222f, -50f),
                new Vector2(-222f, -103f),
                new Vector2(222f, -103f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 pos = shortPortrait ? new Vector2(0f, 30f - 144f * i)
                    : portrait ? new Vector2(0f, -94f - 86f * i) : legacyPositions[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 426f, shortPortrait ? 132f : portrait ? 72f : 40f);
                SetType(labels[i], portrait ? 36 : 14);
                if (i < questionButtons.Length)
                {
                    // The full beast question wraps at 320px. Keep 12px portrait
                    // type and give both exclusive question rows room to breathe.
                    // They are never visible with the resolution actions.
                    float questionY = portrait ? -104f - lift - 144f * i : pos.y;
                    SetRect((RectTransform)questionButtons[i].transform, pos.x, questionY,
                        portrait ? 842f : 426f, portrait ? 132f : 40f);
                    SetType(questionLabels[i], portrait ? 36 : 14);
                }
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait
                ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait
                ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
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

        /// <summary>
        /// The scene reached the reef on Qi Que's own boat: Ding Yue is asked
        /// one of the script's two questions before the three ways open, and
        /// Qi Que does the sums herself. Ignored once a question was asked or
        /// the case is settled.
        /// </summary>
        public void AskBeforeChoosing()
        {
            if (disposed || IsDestroyedExternally() || askFirst || delivered ||
                session.IsResolved)
                return;
            askFirst = true;
            Refresh();
        }

        public bool CanChoose(RC04Resolution resolution)
        {
            if (disposed || delivered || submitting || CanvasDestroyed() || AwaitingQuestion ||
                !session.TidalWindowLocated ||
                session.IsResolved || verifiedSceneConditions == null ||
                !verifiedSceneConditions(resolution))
                return false;

            switch (resolution)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    return session.AyuanSongPlayed && !session.DecoyAmbushPrepared;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    return session.DecoyAmbushPrepared &&
                        session.DecoyBeastDefeatVerified &&
                        !session.AyuanSongPlayed;
                case RC04Resolution.BringDingYueBack:
                case RC04Resolution.LeaveWithSignalBeacon:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The kill this choice needs is not ready yet, but the scene can
        /// start it from here (pressing the choice starts it).
        /// </summary>
        public bool CanPrepare(RC04Resolution resolution)
        {
            if (disposed || delivered || submitting || CanvasDestroyed() || AwaitingQuestion ||
                !session.TidalWindowLocated || session.IsResolved ||
                canPrepare == null || onPreparationRequested == null ||
                (resolution != RC04Resolution.KillMimicBeastWithAyuanSong &&
                 resolution != RC04Resolution.KillMimicBeastWithPreparedDecoy) ||
                CanChoose(resolution))
                return false;
            return canPrepare(resolution);
        }

        /// <summary>
        /// Back on the reef after the scene's preparation: the panel shows
        /// again at the last page of the case (where what changed is
        /// written), with the choices that are open now.
        /// </summary>
        public void ReturnFromPreparation()
        {
            if (disposed || IsDestroyedExternally()) return;
            panel.gameObject.SetActive(true);
            Button focus = RefreshContent();
            restoringFinishedPager = true;
            try
            {
                pager.FinishAll();
            }
            finally
            {
                restoringFinishedPager = false;
            }
            lastPagerPassageKey = CurrentPassageKey();
            if (focus != null)
                KeepFocus(focus);
        }

        private string CurrentPassageKey() =>
            $"{askFirst}:{questionAsked}:{delivered}:{session.IsResolved}:{session.TidalWindowLocated}:{session.AyuanSongPlayed}:{session.DecoyAmbushPrepared}:{session.DecoyBeastDefeatVerified}:{session.CompletedRecord?.Resolution}:{submitting}";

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
            Button focus = RefreshContent();
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            // Set aside while the scene prepares a kill: the scene's own
            // card or fight keeps the focus.
            if (!submitting && focus != null && panel.gameObject.activeInHierarchy)
                KeepFocus(focus);
        }

        private void FocusFirstInteractable()
        {
            if (submitting)
                return;
            for (int i = 0; i < questionButtons.Length; i++)
            {
                if (questionButtons[i].gameObject.activeSelf && questionButtons[i].interactable)
                {
                    KeepFocus(questionButtons[i]);
                    return;
                }
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].gameObject.activeSelf && buttons[i].interactable)
                {
                    KeepFocus(buttons[i]);
                    return;
                }
            }
        }

        // M9: copy lives in tools/localization/strings/rc04_reef.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private Button RefreshContent()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = story.font = font;
            foreach (Text label in labels)
                label.font = font;
            foreach (Text label in questionLabels)
                label.font = font;
            heading.text = Copy("rc04.reef_resolution.title", zh);

            bool awaitingQuestion = AwaitingQuestion;
            for (int i = 0; i < questionButtons.Length; i++)
            {
                questionButtons[i].gameObject.SetActive(awaitingQuestion);
                questionButtons[i].interactable = awaitingQuestion && !submitting;
            }
            questionLabels[0].text = Copy("rc04.reef_resolution.ask.beast", zh);
            questionLabels[1].text = Copy("rc04.reef_resolution.ask.names", zh);

            if (delivered || session.IsResolved)
            {
                story.text = Ending(zh);
                foreach (var button in buttons)
                {
                    button.gameObject.SetActive(false);
                    button.interactable = false;
                }
                return null;
            }

            if (awaitingQuestion)
            {
                story.text = Copy("rc04.reef_resolution.reef.arrival", zh);
                foreach (var button in buttons)
                {
                    button.gameObject.SetActive(false);
                    button.interactable = false;
                }
                return questionButtons[0];
            }

            if (!session.TidalWindowLocated)
            {
                story.text = Copy("rc04.reef_resolution.no_tide", zh);
            }
            else
            {
                string preparation = session.AyuanSongPlayed
                    ? Copy("rc04.reef_resolution.prep.song", zh)
                    : session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified
                        ? Copy("rc04.reef_resolution.prep.decoy_verified", zh)
                        : session.DecoyAmbushPrepared
                            ? Copy("rc04.reef_resolution.prep.decoy_ready", zh)
                            : string.Empty;
                story.text = (askFirst
                    ? (questionAsked == 2
                            ? Copy("rc04.reef_resolution.answer.names", zh)
                            : Copy("rc04.reef_resolution.answer.beast", zh)) +
                        Copy("rc04.reef_resolution.accusation", zh) +
                        Copy("rc04.reef_resolution.reckoning.qi_que", zh)
                    : Copy("rc04.reef_resolution.reef.body", zh)) + preparation;
            }

            labels[0].text = Copy("rc04.reef_resolution.choice.song", zh);
            labels[1].text = Copy("rc04.reef_resolution.choice.decoy", zh);
            labels[2].text = RpgChoiceConsequences.Label(Copy("rc04.reef_resolution.choice.lure", zh), Copy("rc04.reef_resolution.choice.lure_cost", zh), zh);
            labels[3].text = RpgChoiceConsequences.Label(Copy("rc04.reef_resolution.choice.beacon", zh), Copy("rc04.reef_resolution.choice.beacon_cost", zh), zh);

            Button focus = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(true);
                buttons[i].interactable = !submitting &&
                    (CanChoose(choices[i]) || CanPrepare(choices[i]));
                if (focus == null && buttons[i].interactable)
                    focus = buttons[i];
            }
            return focus;
        }

        private string Ending(bool zh)
        {
            RC04Resolution? settled = session.CompletedRecord.HasValue
                ? session.CompletedRecord.Value.Resolution
                : (RC04Resolution?)null;
            if (!settled.HasValue)
                return Copy("rc04.reef_resolution.ending.moving", zh);
            string ending;
            switch (settled.Value)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    ending = Copy("rc04.reef_resolution.ending.song", zh);
                    break;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    ending = Copy("rc04.reef_resolution.ending.decoy", zh);
                    break;
                case RC04Resolution.LeaveWithSignalBeacon:
                    ending = Copy("rc04.reef_resolution.ending.beacon", zh);
                    break;
                default:
                    ending = Copy("rc04.reef_resolution.ending.lure", zh);
                    break;
            }
            return ending + Copy("rc04.reef_resolution.ending.roster", zh);
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                choice = pager.NextButton;
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        private void Ask(int question)
        {
            if (disposed || IsDestroyedExternally() || !AwaitingQuestion || submitting ||
                (question != 1 && question != 2) ||
                !questionButtons[question - 1].IsActive() ||
                !questionButtons[question - 1].IsInteractable())
                return;
            questionAsked = question;
            Refresh();
        }

        private void Choose(int index)
        {
            if (disposed || IsDestroyedExternally() || delivered || submitting ||
                index < 0 || index >= choices.Length ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable())
                return;
            RC04Resolution choice = choices[index];
            if (!CanChoose(choice) && CanPrepare(choice))
            {
                onPreparationRequested(choice);
                if (!disposed && !IsDestroyedExternally()) Refresh();
                return;
            }
            // Scene facts can change between Refresh and button Submit.
            if (!CanChoose(choice))
            {
                Refresh();
                return;
            }
            submitting = true;
            Refresh();
            try
            {
                if (!onResolutionRequested(choice))
                    return;

                delivered = true;
                verifiedSceneConditions = null;
                onResolutionRequested = null;
                canPrepare = null;
                onPreparationRequested = null;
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
                heading == null || story == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            for (int i = 0; i < questionButtons.Length; i++)
                if (questionButtons[i] == null || questionLabels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            verifiedSceneConditions = null;
            onResolutionRequested = null;
            canPrepare = null;
            onPreparationRequested = null;
            foreach (Button button in buttons)
                if (button != null) button.onClick.RemoveAllListeners();
            foreach (Button button in questionButtons)
                if (button != null) button.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
