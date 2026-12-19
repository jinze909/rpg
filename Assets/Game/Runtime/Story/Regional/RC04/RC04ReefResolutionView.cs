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
    ///
    /// When the scene offers the beast fight (RC04BeastFight), choosing the
    /// decoy-ambush kill plays that ORK fight first, with this panel hidden
    /// over the fogbound sea. Only a won fight that the scene turned into a
    /// verified decoy kill goes on to the same commit as the button; falling
    /// back returns to this panel with every choice as it was.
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
        // Starts the beast fight; reports true once it was won and the
        // scene verified the decoy kill, false when the player fell back.
        private readonly Func<Action<bool>, IDisposable> startBeastFight;
        private IDisposable activeBeastFight;
        private object beastFightToken;
        private bool submitting;
        private bool delivered;
        private bool? portraitLayout;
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
        public bool ResolutionDelivered => delivered;
        /// <summary>The decoy-ambush kill is fought out (RC04BeastFight) before it is recorded.</summary>
        public bool OffersBeastFight => startBeastFight != null;
        /// <summary>The beast fight is on screen and this panel is hidden under it.</summary>
        public bool BeastFightActive => activeBeastFight != null;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC04ReefResolutionView(
            Transform parent,
            RC04DingYueReefSession session,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<RC04Resolution, bool> onResolutionRequested)
            : this(parent, session, verifiedSceneConditions, onResolutionRequested, null)
        {
        }

        public RC04ReefResolutionView(
            Transform parent,
            RC04DingYueReefSession session,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<RC04Resolution, bool> onResolutionRequested,
            Func<Action<bool>, IDisposable> startBeastFight)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.startBeastFight = startBeastFight;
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

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the scene and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(story, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Ding Yue", "丁岳", "The fisherwoman", "渔婆", "A Yuan", "阿鸢");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);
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
            if (portraitLayout == portrait)
                return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;

            float height = portrait ? 860f : 286f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f : 154f);

            SetRect(heading.rectTransform, 0f, portrait ? 382f : 115f, 842f, portrait ? 56f : 27f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(story.rectTransform, 0f, portrait ? 176f : 53f, 842f, portrait ? 320f : 89f);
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
                Vector2 pos = portrait ? new Vector2(0f, -94f - 86f * i) : legacyPositions[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 426f, portrait ? 72f : 40f);
                SetType(labels[i], portrait ? 36 : 14);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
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

        public bool CanChoose(RC04Resolution resolution)
        {
            if (disposed || delivered || submitting || CanvasDestroyed() ||
                activeBeastFight != null || !session.TidalWindowLocated ||
                session.IsResolved || verifiedSceneConditions == null ||
                !verifiedSceneConditions(resolution))
                return false;

            switch (resolution)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    return session.AyuanSongPlayed && !session.DecoyAmbushPrepared;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    if (session.AyuanSongPlayed)
                        return false;
                    if (session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified)
                        return true;
                    // Not yet fought: the choice opens the ambush fight.
                    return startBeastFight != null && !session.DecoyBeastDefeatVerified;
                case RC04Resolution.BringDingYueBack:
                case RC04Resolution.LeaveWithSignalBeacon:
                    return true;
                default:
                    return false;
            }
        }

        private string CurrentPassageKey() =>
            $"{delivered}:{session.IsResolved}:{session.TidalWindowLocated}:{session.AyuanSongPlayed}:{session.DecoyAmbushPrepared}:{session.DecoyBeastDefeatVerified}:{session.CompletedRecord?.Resolution}:{submitting}";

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
            if (!submitting && focus != null)
                KeepFocus(focus);
        }

        private void FocusFirstInteractable()
        {
            if (submitting)
                return;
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
            heading.text = Copy("rc04.reef_resolution.title", zh);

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
                story.text = Copy("rc04.reef_resolution.reef.body", zh) + preparation;
            }

            labels[0].text = Copy("rc04.reef_resolution.choice.song", zh);
            // Before the ambush is fought, the choice says a fight comes first.
            labels[1].text = startBeastFight != null && !session.DecoyBeastDefeatVerified
                ? RpgChoiceConsequences.Label(Copy("rc04.reef_resolution.choice.decoy", zh),
                    Copy("rc04.reef_resolution.choice.decoy_cost", zh), zh)
                : Copy("rc04.reef_resolution.choice.decoy", zh);
            labels[2].text = RpgChoiceConsequences.Label(Copy("rc04.reef_resolution.choice.lure", zh), Copy("rc04.reef_resolution.choice.lure_cost", zh), zh);
            labels[3].text = RpgChoiceConsequences.Label(Copy("rc04.reef_resolution.choice.beacon", zh), Copy("rc04.reef_resolution.choice.beacon_cost", zh), zh);

            Button focus = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(true);
                buttons[i].interactable = !submitting && CanChoose(choices[i]);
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

        private void Choose(int index)
        {
            if (disposed || IsDestroyedExternally() || delivered || submitting ||
                index < 0 || index >= choices.Length ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable())
                return;
            RC04Resolution choice = choices[index];
            // Scene facts can change between Refresh and button Submit.
            if (!CanChoose(choice))
            {
                Refresh();
                return;
            }
            if (choice == RC04Resolution.KillMimicBeastWithPreparedDecoy &&
                !(session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified))
            {
                BeginBeastFight();
                return;
            }
            Submit(choice);
        }

        private void Submit(RC04Resolution choice)
        {
            submitting = true;
            Refresh();
            try
            {
                if (!onResolutionRequested(choice))
                    return;

                delivered = true;
                verifiedSceneConditions = null;
                onResolutionRequested = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
            }
        }

        private void BeginBeastFight()
        {
            if (startBeastFight == null || activeBeastFight != null)
                return;
            // The fight plays over the fogbound sea (the backdrop lives in
            // this canvas), so only the reef panel steps aside.
            panel.gameObject.SetActive(false);
            var token = new object();
            beastFightToken = token;
            IDisposable started = null;
            try
            {
                started = startBeastFight(won => HandleBeastFightFinished(token, won));
            }
            finally
            {
                if (ReferenceEquals(beastFightToken, token) && started != null)
                {
                    activeBeastFight = started;
                }
                else
                {
                    if (ReferenceEquals(beastFightToken, token))
                        beastFightToken = null;
                    if (!disposed && panel != null && started == null)
                        panel.gameObject.SetActive(true);
                }
            }
        }

        // Won: the decoy kill the player chose is committed exactly as the
        // button would. Fell back: the reef panel again, nothing changed.
        private void HandleBeastFightFinished(object token, bool won)
        {
            if (!ReferenceEquals(beastFightToken, token))
                return;
            beastFightToken = null;
            activeBeastFight = null;
            if (disposed || IsDestroyedExternally())
                return;
            panel.gameObject.SetActive(true);
            if (won && session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified &&
                CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy))
            {
                Submit(RC04Resolution.KillMimicBeastWithPreparedDecoy);
                return;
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
                heading == null || story == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            beastFightToken = null;
            IDisposable fight = activeBeastFight;
            activeBeastFight = null;
            fight?.Dispose();
            verifiedSceneConditions = null;
            onResolutionRequested = null;
            foreach (Button button in buttons)
                if (button != null) button.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
