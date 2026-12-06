using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// The player reads the real M08 dawn notice and sees the five now
    /// investigable roster cases. This does not auto-complete a case or
    /// move a survivor; routes and travel remain owned by scene hosts.
    /// </summary>
    public sealed class M08FirstWorldNoticeView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly Text heading;
        private readonly Text notice;
        private readonly Text caseList;
        private readonly Button acknowledgeButton;
        private readonly Text acknowledgeLabel;
        private readonly Font latinFont;
        private Func<bool> acknowledge;
        private bool acknowledging;
        private bool delivered;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Notice => notice;
        public Text CaseList => caseList;
        public Button AcknowledgeButton => acknowledgeButton;
        public bool IsDelivered => delivered;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08FirstWorldNoticeView(Transform parent, Func<bool> acknowledge)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.acknowledge = acknowledge ?? throw new ArgumentNullException(nameof(acknowledge));
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasObject = new GameObject("M08 first world notice canvas",
                typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 140;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                SoundwellUiTheme.ReferenceWidth, SoundwellUiTheme.ReferenceHeight);
            SoundwellUiTheme.FitReferenceArea(scaler);
            canvasObject.AddComponent<GraphicRaycaster>();

            var holder = new GameObject("M08 chapter notice bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 270f);
            panel.anchoredPosition = new Vector2(0f, 146f);
            SoundwellUiTheme.CreatePanel(panel, "M08 notice border",
                new Vector2(904f, 270f), new Color(0.64f, 0.56f, 0.42f, 1f));
            SoundwellUiTheme.CreatePanel(panel, "M08 notice backing",
                new Vector2(900f, 266f), new Color(0.06f, 0.09f, 0.11f, 0.97f));
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = SoundwellUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 109f), new Vector2(838f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            notice = SoundwellUiTheme.CreateLabel(panel, 16,
                new Vector2(0f, 64f), new Vector2(838f, 58f), ink);
            notice.alignment = TextAnchor.UpperLeft;
            notice.horizontalOverflow = HorizontalWrapMode.Wrap;
            caseList = SoundwellUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, -12f), new Vector2(838f, 105f), ink);
            caseList.alignment = TextAnchor.UpperLeft;
            caseList.horizontalOverflow = HorizontalWrapMode.Wrap;
            acknowledgeButton = SoundwellUiTheme.CreateButton(panel,
                "M08 read toll notice", new Vector2(0f, -110f),
                new Vector2(474f, 38f), 14, out acknowledgeLabel);
            acknowledgeButton.onClick.AddListener(TryAcknowledge);
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            SoundwellUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            SoundwellUiTheme.ApplyViewportAspectScale(panel, aspect);
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;

            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = notice.font = caseList.font =
                acknowledgeLabel.font = font;

            heading.text = zh ? "临潮码头 · 清晨"
                              : "LINCHAO PIER · MORNING";
            notice.text = zh
                ? "第二天一早，码头告示栏上贴出新告示，几个船工围着念：回澜关加收通行税。\n祁雀站在人群后面看完，一句话没说，回到船上就把货价牌改了。"
                : "Next morning the pier board has a new notice: Huilan Pass raises its transit toll.\nQi Que reads it from the back of the crowd, says nothing, and goes to change her price board.";
            caseList.text = zh
                ? "你翻开从赤盐带回来的名册。大部分名字后面都写上了结果：离岛，在途，留居，待接。\n只有五行，后面什么也没有：\n炊事兵陈砚　　斥候郑沅　　白矶矿的二十七人\n渡引丁岳　　第三班郝烈等十二人\n先做哪一行，做几行，由你自己定。"
                : "Most names in the Red Salt roster now have an outcome: off-island, at sea, staying, waiting.\nFive lines are still blank:\nChen Yan, cook · Zheng Yuan, scout · the twenty-seven of Baiji Mine\nDing Yue, ferry pilot · Hao Lie and eleven others, Third Squad\nWhich line first, and how many, is up to you.";
            acknowledgeLabel.text = zh ? "合上名册，去查那五行"
                                       : "Go after the five blank lines";
            bool canAcknowledge = !delivered && !acknowledging;
            acknowledgeButton.gameObject.SetActive(!delivered);
            acknowledgeButton.interactable = canAcknowledge;
            if (canAcknowledge)
                SoundwellInputAdapter.KeepDialogFocus(
                    canvasObject.transform, acknowledgeButton);
        }

        private void TryAcknowledge()
        {
            if (disposed || delivered || acknowledging || IsDestroyedExternally() ||
                !acknowledgeButton.interactable)
                return;

            // Guard against reentrant submits while keeping declined or
            // interrupted authoritative writes retryable.
            acknowledging = true;
            Refresh();
            var callback = acknowledge;
            try
            {
                if (callback != null && callback())
                {
                    delivered = true;
                    acknowledge = null;
                }
            }
            finally
            {
                acknowledging = false;
                if (!disposed) Refresh();
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null ||
                heading == null || notice == null || caseList == null ||
                acknowledgeButton == null || acknowledgeLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            acknowledge = null;
            SoundwellUiLocalization.Changed -= Refresh;
            if (acknowledgeButton != null)
                acknowledgeButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
