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
        private readonly Text exitLabel;
        private readonly Action onResume;
        private readonly Action onExit;
        private readonly int openedFrame;
        private int confirmFrame;
        private bool confirming;
        private bool disposed;

        internal Button ResumeButton { get; }
        internal Button ExitButton { get; }
        internal Canvas Canvas => root != null ? root.GetComponent<Canvas>() : null;

        internal RpgStoryPauseView(Transform parent, float aspect, Action resume, Action exit)
        {
            onResume = resume;
            onExit = exit;
            openedFrame = Time.frameCount;
            root = SoundwellUiTheme.CreateOverlayCanvas(parent, "Story pause canvas", 130, out page,
                backdropColor: Color.clear, paperColor: Color.clear);
            var scrim = SoundwellUiTheme.CreatePanel(page, "Pause scrim", new Vector2(960f, 540f),
                new Color(0.02f, 0.03f, 0.04f, 0.75f));
            scrim.raycastTarget = true;
            Transform card = SoundwellUiTheme.CreateBorderedPanel(page, "Pause card",
                Vector2.zero, new Vector2(484f, 280f)).transform;
            heading = SoundwellUiTheme.CreateLabel(card, 28, new Vector2(0f, 93f),
                new Vector2(428f, 42f), SoundwellUiTheme.NameplateTextColor);
            detail = SoundwellUiTheme.CreateLabel(card, 18, new Vector2(0f, 39f),
                new Vector2(428f, 44f), SoundwellUiTheme.DefaultPaperColor);
            ResumeButton = SoundwellUiTheme.CreateButton(card, "Story pause continue", new Vector2(0f, -25f),
                new Vector2(320f, 46f), 20, out resumeLabel);
            ExitButton = SoundwellUiTheme.CreateButton(card, "Story pause return", new Vector2(0f, -85f),
                new Vector2(320f, 46f), 20, out exitLabel);
            heading.alignment = detail.alignment = resumeLabel.alignment = exitLabel.alignment =
                TextAnchor.MiddleCenter;
            Bind(ResumeButton, ExitButton, Continue);
            Bind(ExitButton, ResumeButton, RequestExit);
            LayoutForViewportAspect(aspect);
            Refresh();
            FocusResume();
        }

        internal void LayoutForViewportAspect(float aspect) =>
            SoundwellUiTheme.ApplyViewportAspectScale(page, aspect);

        private void Bind(Button button, Button neighbor, Action onSubmit)
        {
            button.onClick.AddListener(() => onSubmit());
            button.gameObject.AddComponent<SoundwellActionMenuCancelHandler>().Initialize(Continue);
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = nav.selectOnDown = neighbor;
            button.navigation = nav;
        }

        private void Refresh()
        {
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            heading.font = detail.font = resumeLabel.font = exitLabel.font = font;
            heading.text = confirming ? (zh ? "返回标题界面？" : "Return to title?") : (zh ? "已暂停" : "Paused");
            detail.text = confirming
                ? (zh ? "本场景尚未保存的进度将丢失。" : "Unsaved progress in this scene will be lost.")
                : (zh ? "准备好后可以继续。" : "Continue whenever you’re ready.");
            resumeLabel.text = zh ? "继续游戏" : "Continue";
            exitLabel.text = confirming ? (zh ? "确认返回" : "Confirm return")
                : (zh ? "返回标题界面…" : "Return to title…");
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
            if (ExitButton != null) ExitButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(root);
        }
    }
}
