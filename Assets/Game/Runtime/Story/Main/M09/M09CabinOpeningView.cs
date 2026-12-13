using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// First-entry cabin beat for M09. The second-world notice and Olin's
    /// exchange with Shen Li are shown before the berth table can be used.
    /// The host records the notice only after Continue succeeds.
    /// </summary>
    public sealed class M09CabinOpeningView : IDisposable
    {
        private const float PortraitAspectThreshold = 0.60f;

        private readonly GameObject canvasObject;
        private readonly Image backdrop;
        private readonly RectTransform panel;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button continueButton;
        private readonly Text continueLabel;
        private Action onContinueRequested;
        private bool disposed;

        public Canvas Canvas => canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public Button ContinueButton => continueButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M09CabinOpeningView(Transform parent, Action onContinueRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.onContinueRequested = onContinueRequested ??
                throw new ArgumentNullException(nameof(onContinueRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(
                parent, "M09 cabin opening canvas", 152).gameObject;
            var backdropObject = new GameObject(
                "M09 cabin opening backdrop", typeof(RectTransform), typeof(Image));
            var backdropRect = (RectTransform)backdropObject.transform;
            backdropRect.SetParent(canvasObject.transform, false);
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;
            backdrop = backdropObject.GetComponent<Image>();
            backdrop.color = new Color(0.018f, 0.026f, 0.034f, 0.86f);
            backdrop.raycastTarget = true;

            panel = RpgUiTheme.CreatePanel(canvasObject.transform, "M09 cabin opening border",
                new Vector2(904f, 520f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M09 cabin opening backing",
                new Vector2(900f, 516f), new Color(0.045f, 0.065f, 0.078f, 0.99f)).rectTransform;
            panelBacking.anchoredPosition = Vector2.zero;

            Color ink = new Color(0.94f, 0.90f, 0.82f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 20,
                new Vector2(0f, 218f), new Vector2(842f, 34f), ink);
            heading.alignment = TextAnchor.MiddleCenter;
            body = RpgUiTheme.CreateLabel(panel, 16,
                new Vector2(0f, -8f), new Vector2(842f, 390f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.12f;

            continueButton = RpgUiTheme.CreateButton(panel, "M09 cabin opening continue",
                new Vector2(0f, -228f), new Vector2(280f, 38f), 16, out continueLabel);
            continueButton.onClick.AddListener(HandleContinue);

            try
            {
                LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                    Mathf.Max(1, Screen.height));
                Refresh();
                if (!IsDisposed)
                    RpgUiLocalization.Changed += Refresh;
                else
                    Dispose();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void HandleContinue()
        {
            if (!disposed && !CanvasDestroyed())
                onContinueRequested?.Invoke();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || panel == null || float.IsNaN(aspect) ||
                float.IsInfinity(aspect) || aspect <= 0f)
                return;

            if (aspect <= PortraitAspectThreshold)
            {
                panel.sizeDelta = new Vector2(904f, 1080f);
                panelBacking.sizeDelta = new Vector2(900f, 1076f);
                heading.rectTransform.anchoredPosition = new Vector2(0f, 482f);
                heading.rectTransform.sizeDelta = new Vector2(842f, 60f);
                SetType(heading, 30);
                body.rectTransform.anchoredPosition = new Vector2(0f, 22f);
                body.rectTransform.sizeDelta = new Vector2(842f, 820f);
                SetType(body, 25);
                continueButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -490f);
                continueButton.GetComponent<RectTransform>().sizeDelta = new Vector2(842f, 72f);
                SetType(continueLabel, 27);
            }
            else
            {
                panel.sizeDelta = new Vector2(904f, 520f);
                panelBacking.sizeDelta = new Vector2(900f, 516f);
                heading.rectTransform.anchoredPosition = new Vector2(0f, 218f);
                heading.rectTransform.sizeDelta = new Vector2(842f, 34f);
                SetType(heading, 20);
                body.rectTransform.anchoredPosition = new Vector2(0f, -8f);
                body.rectTransform.sizeDelta = new Vector2(842f, 390f);
                SetType(body, 16);
                continueButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -228f);
                continueButton.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 38f);
                SetType(continueLabel, 16);
            }
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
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

            string language = RpgUiLocalization.Language;
            heading.font = body.font = continueLabel.font = RpgUiLocalization.ResolveUiTextFont();
            heading.text = RpgUiLocalization.Get("m09.cabin_opening.heading", language);
            body.text =
                RpgUiLocalization.Get("m09.cabin_opening.notice", language) + "\n\n" +
                RpgUiLocalization.Get("m09.cabin_opening.enter", language) + "\n\n" +
                RpgUiLocalization.Get("m09.cabin_opening.olin.first", language) + "\n" +
                RpgUiLocalization.Get("m09.cabin_opening.shen.first", language) + "\n" +
                RpgUiLocalization.Get("m09.cabin_opening.olin.second", language) + "\n" +
                RpgUiLocalization.Get("m09.cabin_opening.shen.second", language) + "\n\n" +
                RpgUiLocalization.Get("m09.cabin_opening.table", language) + "\n\n" +
                RpgUiLocalization.Get("m09.cabin_opening.qique", language);
            continueLabel.text = RpgUiLocalization.Get("m09.cabin_opening.continue", language);
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, continueButton);
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || backdrop == null || panel == null ||
                panelBacking == null || heading == null || body == null ||
                continueButton == null || continueLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onContinueRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            if (continueButton != null)
                continueButton.onClick.RemoveListener(HandleContinue);
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}