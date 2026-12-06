using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    // Optional UGUI slice for M04: scene hosts decide when the dock
    // departure is ready, and persist only the finished answer.
    public sealed class M04XiaodouFarewellView : IDisposable
    {
        private readonly M04XiaodouFarewell encounter;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly Font latinFont;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Button advance;
        private readonly Text advanceLabel;
        private readonly Button[] choices = new Button[2];
        private readonly Text[] choiceLabels = new Text[2];
        private Action<M04XiaodouFarewell> onFinished;
        private bool disposed;
        private bool delivered;
        private SoundwellDialoguePager pager;

        public M04XiaodouFarewell Encounter => encounter;
        /// <summary>Reads the farewell a page at a time.</summary>
        public SoundwellDialoguePager Pager => pager;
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
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M04 Xiaodou farewell canvas", 127, out authoredView);

            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authoredView, "M04 Xiaodou farewell stage icon",
                new Vector2(-346f, 53f), new Vector2(112f, 112f),
                ResolveStageSprite());
            heading = SoundwellUiTheme.CreateLabel(authoredView, 24, new Vector2(0f, 208f),
                new Vector2(820f, 48f));
            dialogue = SoundwellUiTheme.CreateLabel(authoredView, 20, new Vector2(72f, 53f),
                new Vector2(686f, 237f));
            dialogue.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < choices.Length; i++)
            {
                int choice = i;
                choices[i] = SoundwellUiTheme.CreateButton(authoredView, "M04 Xiaodou choice " + i,
                    new Vector2(0f, -124f - i * 49f), new Vector2(760f, 43f), 18,
                    out choiceLabels[i]);
                choices[i].onClick.AddListener(() => Choose(choice));
            }
            advance = SoundwellUiTheme.CreateButton(authoredView, "M04 Xiaodou advance",
                new Vector2(0f, -216f), new Vector2(460f, 43f), 18,
                out advanceLabel);
            advance.onClick.AddListener(Advance);
            // The farewell is read a page at a time at its authored size (no
            // best-fit shrinking); the answers and the advance control wait
            // for it. The heading names the place and turns to Xiaodou while
            // she speaks; "You say:" lines stay narration under the title.
            pager = SoundwellDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Xiaodou", "小豆");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(choices);
            pager.HoldChoices(advance);
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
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
            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
        }

        public void Refresh()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite());
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = zh ? "出航前 · 小豆的糖人" : "BEFORE DEPARTURE · XIAODOU";
            dialogue.text = M04XiaodouFarewellCopy.Describe(encounter, zh);
            if (pager != null)
                pager.Sync();
            string[] options = M04XiaodouFarewellCopy.Choices(encounter, zh);
            for (int i = 0; i < choices.Length; i++)
            {
                choiceLabels[i].font = font;
                choiceLabels[i].text = i < options.Length ? options[i] : string.Empty;
                choices[i].gameObject.SetActive(!delivered && i < options.Length);
            }
            advanceLabel.text = encounter.Stage == M04FarewellStage.Greeting
                ? (zh ? "接过糖人，听小豆说" : "Take the sweet and listen")
                : (zh ? "向小豆道别" : "Say goodbye to Xiaodou");
            advance.gameObject.SetActive(!delivered &&
                (encounter.Stage == M04FarewellStage.Greeting ||
                 encounter.Stage == M04FarewellStage.HearingResponse));
            if (!delivered)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform,
                    ReadingFocus(advance.gameObject.activeInHierarchy ? advance : choices[0]));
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
            if (canvasObject == null || authoredView == null || heading == null ||
                dialogue == null || advance == null || advanceLabel == null)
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
            SoundwellUiLocalization.Changed -= Refresh;
            foreach (Button option in choices)
            {
                if (option != null)
                    option.onClick.RemoveAllListeners();
            }
            if (advance != null)
                advance.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
