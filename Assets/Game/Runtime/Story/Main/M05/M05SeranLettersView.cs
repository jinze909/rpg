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
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;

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
                if (!disposed && !CanvasDestroyed())
                    Refresh();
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
            if (portraitLayout == narrow)
                return;
            portraitLayout = narrow;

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

            LayoutLetterAction(takeButton, takeLabel, narrow ? 840f : 780f, narrow ? -190f : -139f, narrow);
            LayoutLetterAction(leaveButton, leaveLabel, narrow ? 840f : 780f, narrow ? -310f : -192f, narrow);
            LayoutLetterAction(readPacketButton, readPacketLabel, narrow ? 840f : 580f,
                narrow ? -190f : -155f, narrow);
            LayoutLetterAction(continueButton, continueLabel, narrow ? 840f : 580f,
                narrow ? -310f : -210f, narrow);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = narrow ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = narrow ? new Vector2(200f, 80f) : new Vector2(64f, 26f);
                if (nextLabel != null)
                {
                    nextLabel.resizeTextForBestFit = !narrow;
                    nextLabel.fontSize = nextLabel.resizeTextMaxSize = narrow ? 30 : 14;
                }
                pager.Sync();
            }
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void LayoutLetterAction(Button button, Text label, float width, float y, bool narrow)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, narrow ? 100f : 45f);
            label.fontSize = narrow ? 29 : 18;
            label.resizeTextMinSize = narrow ? 24 : 10;
            label.resizeTextMaxSize = narrow ? 29 : 18;
        }

        public void Refresh()
        {
            if (disposed) return;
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
            heading.text = zh ? "赤盐外港 · 八封家书" :
                "RED SALT OUTER HARBOR · LETTERS FROM HOME";
            dialogue.text = M05SeranLettersCopy.Describe(selected, zh, packetOpened);
            if (pager != null)
                pager.Sync();
            takeLabel.text = zh ? "给我吧，我按名字找。" :
                "Give them here. I'll find them by name.";
            leaveLabel.text = zh ? "这趟我带不了，别让人家白等。" :
                "I can't take them this run. Don't let them wait on me.";
            readPacketLabel.text = zh ? "打开信包看看" : "Open the letter packet";
            continueLabel.text = zh ? "确认本次选择" : "Confirm this choice";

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
        public static string Describe(M05LetterDecision? choice, bool chinese,
            bool packetOpened = false)
        {
            if (!choice.HasValue)
                return chinese
                    ? "码头的石阶上坐着一个瑟兰老头，脚边放着一只褪了色的布包。他专替两岸的家属传信。\n他听说你要进矿营，眯着眼打量了你一会儿，从布包里取出一叠用麻绳捆着的信。\n瑟兰老头：“八封。都是给营里的人的。我进不去，你进得去。”"
                    : "An old Seran man sits on the quay steps, a faded cloth bag at his feet. He carries letters for families on both shores.\nHearing you're bound for the mining camp, he squints at you a while, then draws out a bundle of letters tied with hemp cord.\nOld Seran man: \"Eight. All for people in the camp. I can't get in. You can.\"";

            if (choice.Value == M05LetterDecision.LeaveForNextBoat)
                return chinese
                    ? "你说：“这趟我带不了，别让人家白等。”\n老头点点头，把信包收回布包里。\n瑟兰老头：“那我再等下一班船。”"
                    : "You say: \"I can't take them this run. Don't let them wait on me.\"\nThe old man nods and tucks the bundle back into his bag.\nOld Seran man: \"Then I'll wait for the next boat.\"";

            if (choice.Value == M05LetterDecision.TakePacket)
            {
                string carrying = chinese
                    ? "你伸手接了过来。信包不重，可老头的手在上面多按了一下才松开。\n你把信塞进贴身的口袋。八封信，还没有送达任何人。"
                    : "You take the bundle. It isn't heavy, but the old man's hand rests on it a moment longer before he lets go.\nYou tuck it into an inside pocket. Eight letters. None has been delivered yet.";
                if (!packetOpened)
                    return carrying;

                return carrying + (chinese
                    ? "\n你坐在石阶上，把信一封一封翻过去。\n第一封很薄，拆开只有一张纸，只写了一句：“我把门槛修好了。”\n第二封是一整页密密麻麻的家用账目，一笔挨着一笔，字挤得几乎看不清。\n第三封没有字，是一张小孩画的画。线条歪歪扭扭，颜色涂出了边。\n其余五封也各写着家常。你把它们按原样折好，用麻绳重新捆起来。"
                    : "\nYou sit on the steps and go through them one by one.\nThe first is thin, a single sheet with one line: “I fixed the doorstep.”\nThe second is a full page of household accounts, entry after entry, crammed almost past reading.\nThe third has no words at all. It's a child's drawing, the lines wobbly, the colors run past the edges.\nThe other five are everyday family news. You fold them as they were and tie the hemp cord again.");
            }

            throw new ArgumentOutOfRangeException(nameof(choice));
        }
    }
}
