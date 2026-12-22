using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    // Optional UGUI slice for M04: scene hosts decide when the dock
    // departure is ready, and persist only the finished answer.
    public sealed class M04XiaodouFarewellView : IDisposable
    {
        private const float PortraitAnswerHeight = 132f;
        private const float PhonePrimaryControlHeight = 136f;
        private const float PortraitAnswerTopRowY = -174f;
        private const float ShortPortraitAnswerTopRowY = -248f;
        private const float PortraitAnswerRowStride = 142f;
        private const string CanvasName = "M04 Xiaodou farewell canvas";
        private readonly M04XiaodouFarewell encounter;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RectTransform paper;
        private readonly RectTransform backdrop;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button advance;
        private readonly Text advanceLabel;
        private readonly Button[] choices = new Button[2];
        private readonly Text[] choiceLabels = new Text[2];
        private readonly Text nextLabel;
        private Action<M04XiaodouFarewell> onFinished;
        private bool disposed;
        private bool delivered;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        public M04XiaodouFarewell Encounter => encounter;
        /// <summary>Reads the farewell a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Dialogue => dialogue;
        /// <summary>The place title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public Image StageIcon => stageIcon;
        public Button AdvanceButton => advance;
        public Button GetChoiceButton(int index) => choices[index];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04XiaodouFarewellView(Transform parent, bool promptedOnStage,
            Action<M04XiaodouFarewell> onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (onFinished == null) throw new ArgumentNullException(nameof(onFinished));
            this.onFinished = onFinished;
            encounter = new M04XiaodouFarewell(promptedOnStage);
            encounter.Begin();
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateOverlayCanvas(parent, CanvasName, 127, out authoredView);
            paper = authoredView.Find(CanvasName + " paper") as RectTransform;
            backdrop = canvasObject.transform.Find(CanvasName + " backdrop") as RectTransform;

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M04 Xiaodou farewell stage icon",
                new Vector2(-346f, 53f), new Vector2(112f, 112f),
                ResolveStageSprite());
            heading = RpgUiTheme.CreateLabel(authoredView, 24, new Vector2(0f, 208f),
                new Vector2(820f, 48f));
            dialogue = RpgUiTheme.CreateLabel(authoredView, 20, new Vector2(72f, 53f),
                new Vector2(686f, 237f));
            dialogue.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < choices.Length; i++)
            {
                int choice = i;
                choices[i] = RpgUiTheme.CreateButton(authoredView, "M04 Xiaodou choice " + i,
                    new Vector2(0f, -124f - i * 49f), new Vector2(760f, 43f), 18,
                    out choiceLabels[i]);
                choices[i].onClick.AddListener(() => Choose(choice));
            }
            advance = RpgUiTheme.CreateButton(authoredView, "M04 Xiaodou advance",
                new Vector2(0f, -216f), new Vector2(460f, 43f), 18,
                out advanceLabel);
            advance.onClick.AddListener(Advance);
            // The farewell is read a page at a time at its authored size (no
            // best-fit shrinking); the answers and the advance control wait
            // for it. The heading names the place and turns to Xiaodou while
            // she speaks; "You say:" lines stay narration under the title.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Xiaodou", "小豆", "A Yuan", "阿鸢", "Boatman", "船工");
            nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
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
            // Scene unload may destroy the canvas before its owner disposes us.
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            string passageKey = CurrentPassageKey();
            bool preserveFinishedPager = lastPagerPassageKey != null &&
                pager != null &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 !pager.IsReading);
            if (preserveFinishedPager)
                completedPassageKey = passageKey;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            SetRect(stageIcon.rectTransform, -346f, portrait ? 66f : 53f, 112f, 112f);

            SetRect(heading.rectTransform, 0f, portrait ? 212f : 208f, 820f, portrait ? 56f : 48f);
            SetType(heading, portrait ? 30 : 24);

            SetRect(dialogue.rectTransform, 72f, portrait ? 58f : 53f, 686f, portrait ? 234f : 237f);
            SetType(dialogue, portrait ? 30 : 20);

            float portraitTopRowY = shortPortrait ? ShortPortraitAnswerTopRowY : PortraitAnswerTopRowY;
            for (int i = 0; i < choices.Length; i++)
            {
                // Keep the final choices below the taller, separate reading footer.
                float y = portrait ? portraitTopRowY - i * PortraitAnswerRowStride : -124f - i * 49f;
                LayoutAction(choices[i], choiceLabels[i], portrait ? 820f : 760f, y, portrait,
                    portrait ? PortraitAnswerHeight : 43f);
            }
            LayoutAction(advance, advanceLabel, portrait ? 820f : 460f,
                shortPortrait ? -172f : portrait ? -207f : -216f, portrait,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 72f : 43f);

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = shortPortrait ? new Vector2(0.85f, 0.90f) :
                portrait ? new Vector2(0.75f, 0.75f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait ? new Vector2(200f, PhonePrimaryControlHeight) :
                portrait ? new Vector2(144f, 74f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            ApplyChoiceSurface();
            pager.ReserveNextControlFooter = portrait;
            pager.Sync();
            if (preserveFinishedPager)
            {
                RestoreFinishedPager();
                if (!delivered)
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                        ReadingFocus(advance.gameObject.activeInHierarchy ? advance : choices[0]));
            }
        }

        private void ApplyChoiceSurface()
        {
            // The two portrait answer rows need extra paper below them, not a
            // smaller hit area. Preserve the top edge and body; extend only downward.
            float extra = portraitLayout && encounter.Stage == M04FarewellStage.ChoosingTrueLine
                ? (shortPortraitLayout ? 224f : 146f)
                : 0f;
            SetRect(paper, 0f, -extra * 0.5f, RpgUiTheme.ReferenceWidth - 40f,
                RpgUiTheme.ReferenceHeight - 25f + extra);
            SetRect(backdrop, 0f, -extra * 0.5f, RpgUiTheme.ReferenceWidth - 10f,
                RpgUiTheme.ReferenceHeight - 10f + extra);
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

        private static void LayoutAction(Button button, Text label, float width, float y, bool portrait, float height)
        {
            SetRect((RectTransform)button.transform, 0f, y, width, height);
            label.fontSize = portrait ? 30 : 18;
            label.resizeTextMinSize = portrait ? 24 : 10;
            label.resizeTextMaxSize = portrait ? 30 : 18;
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
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool preserveFinishedPager = pager != null && samePassage &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 !pager.IsReading);
            if (preserveFinishedPager)
                completedPassageKey = passageKey;
            ApplyChoiceSurface();
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = RpgUiLocalization.Get("m04.xiaodou_farewell.title");
            dialogue.text = M04XiaodouFarewellCopy.Describe(encounter, zh);
            if (pager != null)
            {
                pager.Sync();
                lastPagerPassageKey = passageKey;
                if (preserveFinishedPager)
                    RestoreFinishedPager();
            }
            string[] options = M04XiaodouFarewellCopy.Choices(encounter, zh);
            for (int i = 0; i < choices.Length; i++)
            {
                choiceLabels[i].font = font;
                choiceLabels[i].text = i < options.Length ? options[i] : string.Empty;
                choices[i].gameObject.SetActive(!delivered && i < options.Length);
            }
            advanceLabel.text = encounter.Stage == M04FarewellStage.Greeting
                ? RpgUiLocalization.Get("m04.xiaodou_farewell.action.take_sweet")
                : RpgUiLocalization.Get("m04.xiaodou_farewell.action.say_goodbye");
            advance.gameObject.SetActive(!delivered &&
                (encounter.Stage == M04FarewellStage.Greeting ||
                 encounter.Stage == M04FarewellStage.HearingResponse));
            if (!delivered)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    ReadingFocus(advance.gameObject.activeInHierarchy ? advance : choices[0]));
        }

        private string CurrentPassageKey()
        {
            return ((int)encounter.Stage) + ":" +
                (encounter.Answer.HasValue ? ((int)encounter.Answer.Value).ToString() : "-") + ":" +
                (delivered ? "1" : "0");
        }

        private void RestoreFinishedPager()
        {
            if (pager == null)
                return;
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
            if (canvasObject == null || authoredView == null || paper == null || backdrop == null || stageIcon == null ||
                pager == null || pager.NextButton == null || nextLabel == null ||
                heading == null || dialogue == null || advance == null || advanceLabel == null)
                return true;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] == null || choiceLabels[i] == null)
                    return true;
            return false;
        }

        private Sprite ResolveStageSprite()
        {
            if (delivered || encounter.Stage == M04FarewellStage.Complete)
                return null;
            switch (encounter.Stage)
            {
                case M04FarewellStage.Greeting:
                    return RpgStoryArtResolver.ResolveM04LanternSprite(true, artManifest);
                case M04FarewellStage.ChoosingTrueLine:
                    return RpgStoryArtResolver.ResolveM02EvidenceSprite(
                        M02BridgeEvidence.CleanCableCut, artManifest);
                case M04FarewellStage.HearingResponse:
                    return encounter.TaughtRealLine
                        ? RpgStoryArtResolver.ResolveM02DocumentSprite(false, artManifest)
                        : RpgStoryArtResolver.ResolveM04LanternSprite(false, artManifest);
                default:
                    return null;
            }
        }

        private void Choose(int index)
        {
            if (disposed || delivered) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (encounter.Stage != M04FarewellStage.ChoosingTrueLine ||
                index < 0 || index >= choices.Length) return;
            encounter.AnswerChild((M04XiaodouAnswer)index);
            Refresh();
        }

        private void Advance()
        {
            if (disposed || delivered) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (encounter.Stage == M04FarewellStage.Greeting)
                encounter.ReceiveCandy();
            else if (encounter.Stage == M04FarewellStage.HearingResponse)
            {
                // Disable all inputs before the host writes Makinom facts;
                // programmatic onClick can still fire on hidden controls.
                delivered = true;
                Refresh();
                try
                {
                    encounter.SayGoodbye(onFinished);
                    onFinished = null;
                }
                catch
                {
                    // The encounter restored HearingResponse, retaining the
                    // actual choice rather than forcing the player to repeat it.
                    delivered = false;
                    if (!disposed) Refresh();
                    throw;
                }
                return;
            }
            else return;
            Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            foreach (Button option in choices)
            {
                if (option != null)
                    option.onClick.RemoveAllListeners();
            }
            if (advance != null)
                advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
