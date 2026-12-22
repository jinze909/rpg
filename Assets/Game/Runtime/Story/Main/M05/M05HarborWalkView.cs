using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M05HarborBeat
    {
        RepairStall,
        FisherRumor,
        MarketAccusation,
        Finished
    }

    /// <summary>
    /// The M05 harbor's observed conversations, staged after a real arrival.
    /// This is not evidence of a vessel arriving or of letters being delivered.
    /// The host controls navigation; this view owns no Makinom facts.
    /// </summary>
    public sealed class M05HarborWalkView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image speakerPortrait;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Text advanceLabel;
        private readonly Text nextLabel;
        private readonly Button advance;
        private Action onFinished;
        private Action<M05HarborBeat> onBeatObserved;
        private M05HarborBeat beat;
        private readonly bool singleBeat;
        private bool closesTheDay;
        private bool qiQueAboardAtDusk;
        private bool delivering;
        private bool disposed;
        private const float PhonePrimaryControlHeight = 136f;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M05HarborBeat Beat => beat;
        /// <summary>The market is the last harbor conversation: SCENE_SCRIPT_M05 section 3 ends the day there.</summary>
        public bool ClosesTheDay => closesTheDay;
        /// <summary>Reads each overheard conversation a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Dialogue => dialogue;
        /// <summary>The place title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public Button AdvanceButton => advance;
        public RectTransform Panel => panel;
        public Image SpeakerPortrait => speakerPortrait;
        public bool IsDisposed => disposed || CanvasDestroyed();

        // The original sequential staging remains available to existing M05 hosts.
        public M05HarborWalkView(Transform parent, Action onFinished)
            : this(parent, onFinished, M05HarborBeat.RepairStall, false, null) { }

        // A sequential host can record a completed conversation before the
        // view advances. The view itself owns no new save authority.
        public M05HarborWalkView(Transform parent, Action onFinished,
            Action<M05HarborBeat> onBeatObserved)
            : this(parent, onFinished, M05HarborBeat.RepairStall, false, onBeatObserved) { }

        // The exploration map presents only the scene tied to its physical location.
        public M05HarborWalkView(Transform parent, Action onFinished, M05HarborBeat onlyBeat)
            : this(parent, onFinished, onlyBeat, true, null) { }

        private M05HarborWalkView(Transform parent, Action onFinished,
            M05HarborBeat startBeat, bool singleBeat,
            Action<M05HarborBeat> onBeatObserved)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (startBeat < M05HarborBeat.RepairStall ||
                startBeat >= M05HarborBeat.Finished)
                throw new ArgumentOutOfRangeException(nameof(startBeat));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            this.onBeatObserved = onBeatObserved;
            this.singleBeat = singleBeat;
            beat = startBeat;
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M05 harbor walk canvas", 132).gameObject;

            var holder = new GameObject("M05 harbor bottom dialogue", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 202f);
            panel.anchoredPosition = new Vector2(0f, 112f);

            // A compact bottom panel rather than a full-screen map cover.
            panelBorder = RpgUiTheme.CreatePanel(panel, "M05 fine border",
                new Vector2(904f, 202f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M05 dark backing",
                new Vector2(900f, 198f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            speakerPortrait = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M05 speaker portrait",
                new Vector2(-372f, 20f), new Vector2(96f, 96f),
                ResolveSpeakerSprite(beat));
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(64f, 76f), new Vector2(714f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            dialogue = RpgUiTheme.CreateLabel(panel, 17,
                new Vector2(64f, 6f), new Vector2(714f, 110f), ink);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            advance = RpgUiTheme.CreateButton(panel, "M05 harbor advance",
                new Vector2(312f, -79f), new Vector2(202f, 35f), 16,
                out advanceLabel,
                // Dark ink stays readable as the brass fill brightens on focus and press.
                buttonColor: new Color(0.76f, 0.65f, 0.46f, 1f));
            advance.onClick.AddListener(Advance);
            // Each conversation is read a page at a time at its authored size
            // (no best-fit shrinking); the advance control waits for it. The
            // heading names the place and turns to whoever is overheard.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Miner A", "矿工甲", "Miner B", "矿工乙", "Fisherman", "渔民",
                "Miner's daughter", "矿工家属");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(advance);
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
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 860f : portrait ? 720f : 202f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 450f : portrait ? 380f : 112f);

            if (speakerPortrait != null)
            {
                SetRect(speakerPortrait.rectTransform,
                    portrait ? -356f : -372f, shortPortrait ? 334f : portrait ? 264f : 20f,
                    portrait ? 128f : 96f, portrait ? 128f : 96f);
            }

            SetRect(heading.rectTransform,
                portrait ? 82f : 64f, shortPortrait ? 334f : portrait ? 264f : 76f,
                portrait ? 676f : 714f, portrait ? 96f : 30f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 64f, shortPortrait ? 52f : portrait ? 12f : 6f,
                portrait ? 840f : 714f, shortPortrait ? 404f : portrait ? 336f : 110f);
            SetType(dialogue, portrait ? 30 : 17);

            SetRect((RectTransform)advance.transform,
                portrait ? 0f : 312f, shortPortrait ? -334f : portrait ? -284f : -79f,
                portrait ? 840f : 202f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 80f : 35f);
            SetType(advanceLabel, portrait ? 30 : 16);

            if (pager != null)
            {
                if (pager.NextButton != null)
                {
                    var nextRect = (RectTransform)pager.NextButton.transform;
                    nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                    nextRect.sizeDelta = shortPortrait
                        ? new Vector2(200f, PhonePrimaryControlHeight)
                        : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
                }
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
                }
                pager.ReserveNextControlFooter = portrait;
                if (sameRenderedPassage)
                {
                    SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    if (wasFinishedBeforeLayout && advance.interactable)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
                }
                else
                {
                    pager.Sync();
                }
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
            $"{beat}:{singleBeat}:{delivering}";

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
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                    pager.RevealPage();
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
            if (disposed || restoringFinishedPager) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (speakerPortrait != null)
                RpgStoryArtResolver.ApplyPixelSprite(speakerPortrait, ResolveSpeakerSprite(beat));
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = M05HarborWalkCopy.Title(beat, zh);
            dialogue.text = M05HarborWalkCopy.Describe(beat, zh, closesTheDay, qiQueAboardAtDusk);
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            advanceLabel.text = beat == M05HarborBeat.MarketAccusation
                ? RpgUiLocalization.Get("m05.harbor_walk.action.leave_market")
                : singleBeat
                    ? RpgUiLocalization.Get("m05.harbor_walk.action.return_to_harbor")
                    : RpgUiLocalization.Get("m05.harbor_walk.action.keep_listening");
            advance.gameObject.SetActive(beat != M05HarborBeat.Finished);
            advance.interactable = !delivering && beat != M05HarborBeat.Finished;
            if (advance.interactable)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
        }

        // While more of the conversation waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || dialogue == null ||
                advance == null || advanceLabel == null;
        }

        private Sprite ResolveSpeakerSprite(M05HarborBeat currentBeat)
        {
            if (artManifest == null) return null;
            switch (currentBeat)
            {
                case M05HarborBeat.RepairStall:
                    return artManifest.HarborRepairer;
                case M05HarborBeat.FisherRumor:
                    return artManifest.OuterHarborFisher;
                case M05HarborBeat.MarketAccusation:
                    return artManifest.MiningFamilySaltVendor;
                default:
                    return null;
            }
        }

        // Hosts call this when the salt market is the last of the three
        // harbor conversations, so the walk back at nightfall closes M05.
        public void CloseTheDayAfterTheMarket(bool qiQueAboard)
        {
            closesTheDay = true;
            qiQueAboardAtDusk = qiQueAboard;
            if (!disposed && beat == M05HarborBeat.MarketAccusation)
                Refresh();
        }

        private void Advance()
        {
            // Button.onClick.Invoke bypasses interactable: guard reentrancy.
            if (disposed || delivering || beat == M05HarborBeat.Finished)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            // Direct or stale UI callbacks must respect the effective parent
            // interaction lock before witnessing a conversation.
            if (!advance.IsActive() || !advance.IsInteractable())
                return;

            // A failed save must leave this same witnessed beat actionable;
            // do not advance to the next conversation until it is committed.
            delivering = true;
            Refresh();
            try
            {
                onBeatObserved?.Invoke(beat);
                if (!singleBeat && beat < M05HarborBeat.MarketAccusation)
                {
                    beat++;
                    delivering = false;
                    if (!disposed) Refresh();
                    return;
                }
                onFinished?.Invoke();
                onFinished = null;
                beat = M05HarborBeat.Finished;
            }
            catch
            {
                delivering = false;
                if (!disposed) Refresh();
                throw;
            }
            if (!disposed) Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            onBeatObserved = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advance != null) advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    // Facts the M05 hosts read to close the day after the salt market.
    public static class M05HarborDusk
    {
        // The repair stall and the fog rumor were already heard on this landing.
        public static bool MarketIsTheLastStop(Func<string, int> getInt) =>
            getInt != null && M05HarborVisitFacts.TryRead(getInt, out int mask) &&
            M05HarborVisitFacts.Contains(mask, M05HarborBeat.RepairStall) &&
            M05HarborVisitFacts.Contains(mask, M05HarborBeat.FisherRumor);

        // Qi Que sails only on her own boat, as at the M04 ledger and the M05 fog night.
        public static bool QiQueAboard(Func<string, int> getInt) =>
            getInt != null && M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? record) &&
            record.HasValue && M04DepartureReadinessCopy.QiQueAboard(record.Value.Route);
    }

    public static class M05HarborWalkCopy
    {
        // M9: copy lives in tools/localization/strings/m05_harbor.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Title(M05HarborBeat beat, bool zh)
        {
            switch (beat)
            {
                case M05HarborBeat.RepairStall:
                    return Copy("m05.harbor_walk.title.repair_stall", zh);
                case M05HarborBeat.FisherRumor:
                    return Copy("m05.harbor_walk.title.fisher_rumor", zh);
                case M05HarborBeat.MarketAccusation:
                    return Copy("m05.harbor_walk.title.market_accusation", zh);
                case M05HarborBeat.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }

        public static string Describe(M05HarborBeat beat, bool zh) =>
            Describe(beat, zh, false, false);

        // SCENE_SCRIPT_M05 section 3 ends the day after the market: the walk
        // back in the dark, Qi Que's bowl of soup when she sailed, and the
        // lamps of the island where Shen Li still is.
        public static string Describe(M05HarborBeat beat, bool zh,
            bool closesTheDay, bool qiQueAboard)
        {
            if (beat == M05HarborBeat.MarketAccusation && closesTheDay)
                return Copy("m05.harbor_walk.market_accusation", zh) +
                    Copy("m05.harbor_walk.dusk.walk_back", zh) +
                    (qiQueAboard ? Copy("m05.harbor_walk.dusk.qi_que_soup", zh) : string.Empty) +
                    Copy("m05.harbor_walk.dusk.lights", zh);
            return DescribeBeat(beat, zh);
        }

        private static string DescribeBeat(M05HarborBeat beat, bool zh)
        {
            switch (beat)
            {
                case M05HarborBeat.RepairStall:
                    // SCENE_SCRIPT_M05 section 2: the harbor crowd, and the one
                    // name nobody talks around, on the way to the repair stall.
                    return Copy("m05.harbor_walk.crowd", zh) +
                        Copy("m05.harbor_walk.repair_stall", zh);
                case M05HarborBeat.FisherRumor:
                    return Copy("m05.harbor_walk.fisher_rumor", zh);
                case M05HarborBeat.MarketAccusation:
                    return Copy("m05.harbor_walk.market_accusation", zh);
                case M05HarborBeat.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }
    }
}
