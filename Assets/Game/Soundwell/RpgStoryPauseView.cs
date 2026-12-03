using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>A story-local pause overlay; the host owns input context and scene lifetime.</summary>
    internal sealed class RpgStoryPauseView : IDisposable
    {
        private readonly GameObject root;
        private readonly RectTransform page;
        private readonly Text heading;
        private readonly Text detail;
        private readonly Text resumeLabel;
        private readonly Text audioLabel;
        private readonly Text textSpeedLabel;
        private readonly Text exitLabel;
        private readonly Button audioButton;
        private readonly Button textSpeedButton;
        private readonly Action onResume;
        private readonly Action onExit;
        private readonly int openedFrame;
        private int confirmFrame;
        private bool confirming;
        private bool disposed;

        internal Button ResumeButton { get; }
        internal Button ExitButton { get; }

        internal RpgStoryPauseView(Transform parent, float aspect, Action resume, Action exit)
        {
            onResume = resume;
            onExit = exit;
            openedFrame = Time.frameCount;
            root = SoundwellUiTheme.CreateOverlayCanvas(parent, "Story pause canvas", 130, out page,
                backdropColor: Color.clear, paperColor: Color.clear);
            // The card uses the 960x540 safe area, but the modal shield
            // must also cover the added sides/top/bottom on other ratios.
            var scrim = SoundwellUiTheme.CreatePanel(root.transform, "Pause scrim", Vector2.zero,
                new Color(0.02f, 0.03f, 0.04f, 0.75f));
            scrim.transform.SetSiblingIndex(page.GetSiblingIndex());
            scrim.rectTransform.anchorMin = Vector2.zero;
            scrim.rectTransform.anchorMax = Vector2.one;
            scrim.rectTransform.offsetMin = Vector2.zero;
            scrim.rectTransform.offsetMax = Vector2.zero;
            scrim.raycastTarget = true;
            Transform card = SoundwellUiTheme.CreateBorderedPanel(page, "Pause card",
                Vector2.zero, new Vector2(484f, 372f)).transform;
            heading = SoundwellUiTheme.CreateLabel(card, 28, new Vector2(0f, 118f),
                new Vector2(428f, 42f), SoundwellUiTheme.NameplateTextColor);
            detail = SoundwellUiTheme.CreateLabel(card, 18, new Vector2(0f, 64f),
                new Vector2(428f, 44f), SoundwellUiTheme.DefaultPaperColor);
            ResumeButton = SoundwellUiTheme.CreateButton(card, "Story pause continue", new Vector2(0f, 7f),
                new Vector2(320f, 42f), 20, out resumeLabel);
            audioButton = SoundwellUiTheme.CreateButton(card, "Story pause audio", new Vector2(0f, -45f),
                new Vector2(320f, 42f), 20, out audioLabel);
            textSpeedButton = SoundwellUiTheme.CreateButton(card, "Story pause text speed", new Vector2(0f, -97f),
                new Vector2(320f, 42f), 20, out textSpeedLabel);
            ExitButton = SoundwellUiTheme.CreateButton(card, "Story pause return", new Vector2(0f, -149f),
                new Vector2(320f, 42f), 20, out exitLabel);
            heading.alignment = detail.alignment = resumeLabel.alignment = audioLabel.alignment =
                textSpeedLabel.alignment = exitLabel.alignment = TextAnchor.MiddleCenter;
            Bind(ResumeButton, Continue);
            Bind(audioButton, ToggleAudio);
            Bind(textSpeedButton, CycleTextSpeed);
            Bind(ExitButton, RequestExit);
            LayoutForViewportAspect(aspect);
            Refresh();
            FocusResume();
        }

        internal void LayoutForViewportAspect(float aspect) =>
            SoundwellUiTheme.ApplyViewportAspectScale(page, aspect);

        private void Bind(Button button, Action onSubmit)
        {
            button.onClick.AddListener(() => onSubmit());
            button.gameObject.AddComponent<SoundwellActionMenuCancelHandler>().Initialize(Continue);
        }

        private static void Link(Button button, Button up, Button down)
        {
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            button.navigation = nav;
        }

        private void ToggleAudio()
        {
            if (!disposed && !confirming && Time.frameCount != openedFrame && SoundwellAudioBus.ToggleMuted())
                Refresh();
        }

        private void CycleTextSpeed()
        {
            if (disposed || confirming || Time.frameCount == openedFrame)
                return;
            SoundwellTextSpeed.Cycle();
            Refresh();
        }

        private void Refresh()
        {
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            heading.font = detail.font = resumeLabel.font = audioLabel.font = textSpeedLabel.font =
                exitLabel.font = font;
            heading.text = confirming ? (zh ? "返回标题界面？" : "Return to title?") : (zh ? "已暂停" : "Paused");
            detail.text = confirming
                ? (zh ? "本场景尚未保存的进度将丢失。" : "Unsaved progress in this scene will be lost.")
                : (zh ? "准备好后可以继续。" : "Continue whenever you’re ready.");
            resumeLabel.text = zh ? "继续游戏" : "Continue";
            exitLabel.text = confirming ? (zh ? "确认返回" : "Confirm return")
                : (zh ? "返回标题界面…" : "Return to title…");
            audioLabel.text = SoundwellAudioBus.IsMuted
                ? (zh ? "音效：关闭" : "Sound effects: off")
                : (zh ? "音效：开启" : "Sound effects: on");
            textSpeedLabel.text = SoundwellTextSpeed.Caption(zh);
            audioButton.gameObject.SetActive(!confirming);
            textSpeedButton.gameObject.SetActive(!confirming);
            ((RectTransform)ExitButton.transform).anchoredPosition =
                new Vector2(0f, confirming ? -53f : -149f);
            Link(ResumeButton, ExitButton, confirming ? ExitButton : audioButton);
            Link(audioButton, ResumeButton, textSpeedButton);
            Link(textSpeedButton, audioButton, ExitButton);
            Link(ExitButton, confirming ? ResumeButton : textSpeedButton, ResumeButton);
        }

        private void FocusResume()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(ResumeButton.gameObject);
        }

        private void Continue()
        {
            if (!disposed && Time.frameCount != openedFrame)
                onResume();
        }

        private void RequestExit()
        {
            if (disposed || Time.frameCount == openedFrame) return;
            if (!confirming)
            {
                confirming = true;
                confirmFrame = Time.frameCount;
                Refresh();
                FocusResume();
                return;
            }
            if (Time.frameCount != confirmFrame)
                onExit();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (ResumeButton != null) ResumeButton.onClick.RemoveAllListeners();
            if (audioButton != null) audioButton.onClick.RemoveAllListeners();
            if (textSpeedButton != null) textSpeedButton.onClick.RemoveAllListeners();
            if (ExitButton != null) ExitButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(root);
        }
    }
}
