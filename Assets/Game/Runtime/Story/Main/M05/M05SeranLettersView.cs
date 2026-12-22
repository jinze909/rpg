using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The authored M05 outer-harbor choice about Seran's eight letters.
    /// The host owns persistence and must open this scene only after actual
    /// arrival. This view never invents arrival, recipients, or delivery.
    /// </summary>
    public sealed class M05SeranLettersView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform authored;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image speakerPortrait;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button takeButton;
        private readonly Button leaveButton;
        private readonly Button readPacketButton;
        private readonly Button continueButton;
        private readonly Text takeLabel;
        private readonly Text leaveLabel;
        private readonly Text readPacketLabel;
        private readonly Text continueLabel;
        private Action<M05LetterDecision> onFinished;
        private M05LetterDecision? selected;
        private bool packetOpened;
        private bool delivered;
        private const float PhonePrimaryControlHeight = 136f;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M05LetterDecision? SelectedDecision => selected;
        /// <summary>Reads the courier scene and the letters a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Dialogue => dialogue;
        /// <summary>The place title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public Button TakeButton => takeButton;
        public Button LeaveButton => leaveButton;
        public Button ReadPacketButton => readPacketButton;
        public Button ContinueButton => continueButton;
        public Image SpeakerPortrait => speakerPortrait;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M05SeranLettersView(
            Transform parent, Action<M05LetterDecision> onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M05 Seran letters canvas", 131, out authored);
            backdrop = canvasObject.transform.Find(
                "M05 Seran letters canvas backdrop") as RectTransform;
            paper = authored.Find(
                "M05 Seran letters canvas paper") as RectTransform;

            speakerPortrait = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authored, "M05 Seran portrait",
                new Vector2(-346f, 64f), new Vector2(112f, 112f),
                ResolveSpeakerSprite());
            heading = RpgUiTheme.CreateLabel(authored, 25,
                new Vector2(0f, 209f), new Vector2(840f, 46f));
            dialogue = RpgUiTheme.CreateLabel(authored, 19,
                new Vector2(72f, 49f), new Vector2(678f, 248f));
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            dialogue.verticalOverflow = VerticalWrapMode.Overflow;

            takeButton = RpgUiTheme.CreateButton(authored,
                "M05 take eight letters", new Vector2(0f, -139f),
                new Vector2(780f, 45f), 18, out takeLabel);
            leaveButton = RpgUiTheme.CreateButton(authored,
                "M05 leave letters", new Vector2(0f, -192f),
                new Vector2(780f, 45f), 18, out leaveLabel);
            readPacketButton = RpgUiTheme.CreateButton(authored,
                "M05 read letter packet", new Vector2(0f, -155f),
                new Vector2(580f, 45f), 18, out readPacketLabel);
            continueButton = RpgUiTheme.CreateButton(authored,
                "M05 letters continue", new Vector2(0f, -210f),
                new Vector2(580f, 45f), 18, out continueLabel);

            takeButton.onClick.AddListener(() => Choose(M05LetterDecision.TakePacket));
            leaveButton.onClick.AddListener(() => Choose(M05LetterDecision.LeaveForNextBoat));
            readPacketButton.onClick.AddListener(ReadPacket);
            continueButton.onClick.AddListener(Complete);
            // The scene and the opened letters are read a page at a time at
            // the authored size (no best-fit shrinking); the decision,
            // packet and confirm controls wait for the reading. The heading
            // names the harbor and turns to the old courier while he speaks.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Old Seran man", "瑟兰老头");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(takeButton, leaveButton, readPacketButton, continueButton);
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
            RpgUiTheme.ApplyViewportAspectScale(authored, aspect);
            bool narrow = aspect <= 0.60f;
            bool shortPortrait = narrow && aspect >= 0.50f;
            if (portraitLayout == narrow && shortPortraitLayout == shortPortrait)
                return;
            string passageKey = CurrentPassageKey();
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            portraitLayout = narrow;
            shortPortraitLayout = shortPortrait;

            // Expand the sheet vertically in portrait so the heading, paged
            // dialogue, Next control, and decision rows stay readable at phone
            // width without changing choice order or submit handlers.
            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, narrow ? 1580f : 530f);
            authored.sizeDelta = new Vector2(960f, narrow ? 1540f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, narrow ? 1500f : 515f);

            if (speakerPortrait != null)
                SetRect(speakerPortrait.rectTransform,
                    -346f, narrow ? 650f : 64f, 112f, 112f);

            SetRect(heading.rectTransform,
                narrow ? 74f : 0f, narrow ? 650f : 209f,
                narrow ? 692f : 840f, narrow ? 92f : 46f);
            heading.fontSize = heading.resizeTextMaxSize = narrow ? 34 : 25;
            heading.resizeTextMinSize = narrow ? 28 : 10;

            SetRect(dialogue.rectTransform,
                narrow ? 0f : 72f, narrow ? 260f : 49f,
                narrow ? 840f : 678f, narrow ? 560f : 248f);
            dialogue.alignment = narrow ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            dialogue.fontSize = dialogue.resizeTextMaxSize = narrow ? 30 : 19;

            LayoutLetterAction(takeButton, takeLabel, narrow ? 840f : 780f,
                shortPortrait ? -240f : narrow ? -190f : -139f, narrow, shortPortrait);
            LayoutLetterAction(leaveButton, leaveLabel, narrow ? 840f : 780f,
                shortPortrait ? -400f : narrow ? -310f : -192f, narrow, shortPortrait);
            LayoutLetterAction(readPacketButton, readPacketLabel, narrow ? 840f : 580f,
                shortPortrait ? -240f : narrow ? -190f : -155f, narrow, shortPortrait);
            LayoutLetterAction(continueButton, continueLabel, narrow ? 840f : 580f,
                shortPortrait ? -400f : narrow ? -310f : -210f, narrow, shortPortrait);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = narrow ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = shortPortrait
                    ? new Vector2(200f, PhonePrimaryControlHeight)
                    : narrow ? new Vector2(200f, 80f) : new Vector2(64f, 26f);
                if (nextLabel != null)
                {
                    nextLabel.resizeTextForBestFit = !narrow;
                    nextLabel.fontSize = nextLabel.resizeTextMaxSize = narrow ? 30 : 14;
                }
                if (sameRenderedPassage)
                {
                    SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    if (wasFinishedBeforeLayout && !delivered)
                    {
                        bool choosing = !selected.HasValue && !delivered;
                        RpgInputAdapter.KeepDialogFocus(
                            canvasObject.transform, ReadingFocus(choosing ? takeButton : continueButton));
                    }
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

        private static void LayoutLetterAction(
            Button button, Text label, float width, float y, bool narrow, bool shortPortrait)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width,
                shortPortrait ? PhonePrimaryControlHeight : narrow ? 100f : 45f);
            label.fontSize = narrow ? 29 : 18;
            label.resizeTextMinSize = narrow ? 24 : 10;
            label.resizeTextMaxSize = narrow ? 29 : 18;
        }

        private string CurrentPassageKey() =>
            $"{selected}:{packetOpened}:{delivered}";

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
                RpgStoryArtResolver.ApplyPixelSprite(speakerPortrait, ResolveSpeakerSprite());

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = takeLabel.font = leaveLabel.font =
                readPacketLabel.font = continueLabel.font = font;
            heading.text = RpgUiLocalization.Get("m05.seran_letters.title");
            dialogue.text = M05SeranLettersCopy.Describe(selected, zh, packetOpened);
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            takeLabel.text = RpgUiLocalization.Get("m05.seran_letters.action.take");
            leaveLabel.text = RpgUiLocalization.Get("m05.seran_letters.action.leave");
            readPacketLabel.text = RpgUiLocalization.Get("m05.seran_letters.action.read_packet");
            continueLabel.text = RpgUiLocalization.Get("m05.seran_letters.action.confirm");

            bool choosing = !selected.HasValue && !delivered;
            takeButton.gameObject.SetActive(choosing);
            leaveButton.gameObject.SetActive(choosing);
            readPacketButton.gameObject.SetActive(!delivered && !packetOpened &&
                selected == M05LetterDecision.TakePacket);
            continueButton.gameObject.SetActive(!choosing && !delivered);
            continueButton.interactable = selected.HasValue && !delivered;
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(
                    canvasObject.transform, ReadingFocus(choosing ? takeButton : continueButton));
        }

        // While more of the scene waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private Sprite ResolveSpeakerSprite()
        {
            return artManifest != null ? artManifest.SeranLetterCarrier : null;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authored == null || heading == null ||
                dialogue == null || takeButton == null || leaveButton == null ||
                readPacketButton == null || continueButton == null || takeLabel == null ||
                leaveLabel == null || readPacketLabel == null || continueLabel == null;
        }

        private static bool CanInvoke(Button button)
        {
            return button != null && button.IsActive() && button.IsInteractable();
        }

        private void Choose(M05LetterDecision choice)
        {
            if (disposed || delivered || selected.HasValue)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (choice != M05LetterDecision.TakePacket &&
                choice != M05LetterDecision.LeaveForNextBoat)
                return;
            Button source = choice == M05LetterDecision.TakePacket ? takeButton : leaveButton;
            if (!CanInvoke(source))
                return;
            selected = choice;
            Refresh();
        }

        private void ReadPacket()
        {
            if (disposed || delivered || packetOpened ||
                selected != M05LetterDecision.TakePacket)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!CanInvoke(readPacketButton))
                return;
            packetOpened = true;
            Refresh();
        }

        private void Complete()
        {
            if (disposed || delivered || !selected.HasValue)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            if (!CanInvoke(continueButton))
                return;

            // Disable all UGUI callbacks before the single Makinom host write.
            // An interrupted write preserves this exact choice for retry.
            delivered = true;
            Refresh();
            try
            {
                onFinished(selected.Value);
                onFinished = null;
            }
            catch
            {
                delivered = false;
                if (!disposed) Refresh();
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            if (takeButton != null) takeButton.onClick.RemoveAllListeners();
            if (leaveButton != null) leaveButton.onClick.RemoveAllListeners();
            if (readPacketButton != null) readPacketButton.onClick.RemoveAllListeners();
            if (continueButton != null) continueButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M05SeranLettersCopy
    {
        // M9: copy lives in tools/localization/strings/m05_seran_letters.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Describe(M05LetterDecision? choice, bool chinese,
            bool packetOpened = false)
        {
            if (!choice.HasValue)
                return Copy("m05.seran_letters.offer", chinese);

            if (choice.Value == M05LetterDecision.LeaveForNextBoat)
                return Copy("m05.seran_letters.left", chinese);

            if (choice.Value == M05LetterDecision.TakePacket)
            {
                string carrying = Copy("m05.seran_letters.carrying", chinese);
                if (!packetOpened)
                    return carrying;

                return carrying + Copy("m05.seran_letters.packet_opened", chinese);
            }

            throw new ArgumentOutOfRangeException(nameof(choice));
        }
    }
}
