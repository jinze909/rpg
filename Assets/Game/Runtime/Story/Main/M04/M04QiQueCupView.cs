using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Optional bilingual UGUI for Qi Que's tangible pre-departure gift.
    /// The scene host decides whether Qi Que actually met the player.
    /// </summary>
    public sealed class M04QiQueCupView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly M04QiQueCupEncounter cup;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authored;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image giftIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private const int DeclineIndex = 3;
        private readonly Button[] choices = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly Button advance;
        private readonly Text advanceLabel;
        private readonly Text nextLabel;
        private Action<M04QiQueCupEncounter> onFinished;
        private bool delivered;
        private bool disposed;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public M04QiQueCupEncounter Encounter => cup;
        /// <summary>Reads the farewell a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Dialogue => dialogue;
        /// <summary>The place title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public Image GiftIcon => giftIcon;
        public Button AdvanceButton => advance;
        public RectTransform AuthoredPanel => authored;
        public bool IsDisposed => disposed || CanvasDestroyed();
        public Button GetChoiceButton(int index)
        {
            if (index < 0 || index >= choices.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return choices[index];
        }

        public M04QiQueCupView(Transform parent, bool qiQuePresent, bool debtKnown,
            Action<M04QiQueCupEncounter> onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (onFinished == null) throw new ArgumentNullException(nameof(onFinished));
            this.onFinished = onFinished;
            cup = new M04QiQueCupEncounter(qiQuePresent, debtKnown);
            cup.Begin();
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M04 Qi Que cup canvas", 128, out authored);
            backdrop = canvasObject.transform.Find(
                "M04 Qi Que cup canvas backdrop") as RectTransform;
            paper = authored.Find(
                "M04 Qi Que cup canvas paper") as RectTransform;
            giftIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authored, "M04 Qi cup gift icon",
                new Vector2(-346f, 75f), new Vector2(112f, 112f),
                ResolveGiftSprite());
            heading = RpgUiTheme.CreateLabel(authored, 24, new Vector2(0f, 210f), new Vector2(840f, 48f));
            dialogue = RpgUiTheme.CreateLabel(authored, 20, new Vector2(72f, 75f), new Vector2(678f, 175f));
            dialogue.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                choices[i] = RpgUiTheme.CreateButton(authored, "M04 Qi cup choice " + i,
                    Vector2.zero, new Vector2(810f, 40f), 17,
                    out choiceLabels[i]);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            advance = RpgUiTheme.CreateButton(authored, "M04 Qi cup continue",
                Vector2.zero, new Vector2(460f, 38f), 17, out advanceLabel);
            advance.onClick.AddListener(Advance);
            // The farewell is read a page at a time at its authored size (no
            // best-fit shrinking); replies and the advance control wait for it.
            // The heading names the place and turns to Qi Que while she
            // speaks; "You say:" lines stay narration under the title.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Qi Que", "祁雀");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>()
                : null;
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choices);
            pager.HoldChoices(advance);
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
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool preserveFinishedPager = lastPagerPassageKey != null &&
                pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1680f : portrait ? 1520f : 530f);
            authored.sizeDelta = new Vector2(960f, shortPortrait ? 1640f : portrait ? 1480f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1600f : portrait ? 1440f : 515f);

            if (giftIcon != null)
                SetRect(giftIcon.rectTransform, portrait ? -352f : -346f,
                    shortPortrait ? 712f : portrait ? 620f : 75f, 112f, 112f);

            SetRect(heading.rectTransform, portrait ? 74f : 0f,
                shortPortrait ? 712f : portrait ? 620f : 210f,
                portrait ? 692f : 840f, portrait ? 84f : 48f);
            SetType(heading, portrait ? 34 : 24);

            SetRect(dialogue.rectTransform, portrait ? 0f : 72f,
                shortPortrait ? 326f : portrait ? 276f : 75f,
                portrait ? 840f : 678f, shortPortrait ? 616f : portrait ? 512f : 175f);
            SetType(dialogue, portrait ? 30 : 20);

            // Short 16:9 phones (320x568) expand Next, choices, and Continue to the 44 px floor.
            float choiceHeight = shortPortrait ? PhonePrimaryControlHeight : portrait ? 86f : 40f;
            float step = choiceHeight + (shortPortrait ? 12f : portrait ? 16f : 5f);
            float firstChoice = shortPortrait ? -256f : portrait ? -80f :
                RpgUiTheme.CardFooterY(paper, choiceHeight) + (choices.Length - 1) * step;
            for (int i = 0; i < choices.Length; i++)
            {
                float y = firstChoice - step * i;
                SetRect((RectTransform)choices[i].transform, 0f, y,
                    portrait ? 840f : 810f, choiceHeight);
                SetType(choiceLabels[i], portrait ? 28 : 17);
            }

            SetRect((RectTransform)advance.transform, 0f,
                shortPortrait ? -700f : portrait ? -560f : RpgUiTheme.CardFooterY(paper, 38f),
                portrait ? 840f : 460f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 88f : 38f);
            SetType(advanceLabel, portrait ? 32 : 17);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = shortPortrait
                    ? new Vector2(200f, PhonePrimaryControlHeight)
                    : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
                }
                pager.Sync();
                if (preserveFinishedPager)
                {
                    RestoreFinishedPager();
                    if (!delivered)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                            ReadingFocus(advance.gameObject.activeInHierarchy ? advance : choices[0]));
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

        public void Refresh()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            string passageKey = CurrentPassageKey();
            bool preserveFinishedPager = pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (giftIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(giftIcon, ResolveGiftSprite());
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            var font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = RpgUiLocalization.Get("m04.qi_que_cup.title");
            dialogue.text = M04QiQueCupCopy.Narration(cup, zh);
            if (pager != null)
            {
                pager.Sync();
                lastPagerPassageKey = passageKey;
                if (preserveFinishedPager)
                    RestoreFinishedPager();
            }
            string[] options = M04QiQueCupCopy.Choices(cup, zh);
            for (int i = 0; i < choices.Length; i++)
            {
                choiceLabels[i].font = font;
                bool decline = i == DeclineIndex && cup.Stage == M04QiQueCupStage.ChoosingReply;
                choiceLabels[i].text = decline ? RpgUiLocalization.Get("m04.qi_que_cup.choice.decline") :
                    i < options.Length ? options[i] : "";
                choices[i].gameObject.SetActive(!delivered && (decline || i < options.Length));
            }
            advanceLabel.text = cup.Stage == M04QiQueCupStage.OfferingCup
                ? RpgUiLocalization.Get("m04.qi_que_cup.action.look_at_cup")
                : RpgUiLocalization.Get("m04.qi_que_cup.action.continue");
            advance.gameObject.SetActive(!delivered &&
                (cup.Stage == M04QiQueCupStage.OfferingCup ||
                 cup.Stage == M04QiQueCupStage.Responding ||
                 cup.Stage == M04QiQueCupStage.WithoutCup));
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    ReadingFocus(advance.gameObject.activeInHierarchy ? advance : choices[0]));
        }

        private string CurrentPassageKey()
        {
            return ((int)cup.Stage) + ":" +
                (cup.Reply.HasValue ? ((int)cup.Reply.Value).ToString() : "-") + ":" +
                (cup.CupRefused ? "1" : "0") + ":" +
                (delivered ? "1" : "0");
        }

        private void RestoreFinishedPager()
        {
            if (pager == null || !pager.IsReading)
                return;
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

        // While more of the farewell waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || authored == null || heading == null ||
                dialogue == null || advance == null || advanceLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] == null || choiceLabels[i] == null)
                    return true;
            return false;
        }

        private Sprite ResolveGiftSprite()
        {
            switch (cup.Stage)
            {
                case M04QiQueCupStage.OfferingCup:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M04QiQueCupStage.ChoosingReply:
                case M04QiQueCupStage.Responding:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(true, artManifest);
                case M04QiQueCupStage.WithoutCup:
                    return RpgStoryArtResolver.ResolveM04LanternSprite(false, artManifest);
                default:
                    return null;
            }
        }

        private void Choose(int index)
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (cup.Stage != M04QiQueCupStage.ChoosingReply)
                return;
            if (index == DeclineIndex)
                cup.DeclineGift();
            else
            {
                if (index < 0 || index >= M04QiQueCupCopy.Choices(cup, false).Length)
                    return;
                cup.Choose((M04QiQueCupReply)index);
            }
            Refresh();
        }

        private void Advance()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (cup.Stage == M04QiQueCupStage.OfferingCup)
                cup.ExamineGift();
            else if (cup.Stage == M04QiQueCupStage.Responding ||
                     cup.Stage == M04QiQueCupStage.WithoutCup)
            {
                // Lock against reentrant UGUI submits before persisting
                // through the Makinom host. A failed write must not consume
                // the player's chosen reply or irrevocably finish this view.
                delivered = true;
                Refresh();
                try
                {
                    cup.Finish(onFinished);
                    onFinished = null;
                }
                catch
                {
                    delivered = false;
                    if (!disposed) Refresh();
                    throw;
                }
                return;
            }
            else
                return;
            Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            foreach (var option in choices)
                if (option != null)
                    option.onClick.RemoveAllListeners();
            if (advance != null)
                advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
