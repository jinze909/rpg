using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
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
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text notice;
        private readonly Text caseList;
        private readonly Button acknowledgeButton;
        private readonly Text acknowledgeLabel;
        // SCENE_SCRIPT_M08 四: the evening before the notice, over the next
        // boat's plan, with Shen Li's "这一趟，我还跟你走". Read first, then
        // "第二天一早" turns to the notice.
        private readonly Text evening;
        private readonly Button readOnButton;
        private readonly Text readOnLabel;
        private bool eveningPending;
        private Func<bool> acknowledge;
        private readonly bool shenContinuesTogether;
        // Provisional (暂定，待 John 确认), SCENE_SCRIPT_M08 四·梁伯 / 四·分工:
        // after a forced M07 boarding the evening opens on her question about
        // Uncle Liang. Going to ask him keeps her aboard; keeping him aboard
        // without asking is when she goes her own way.
        private readonly Button keepAboardButton;
        private readonly Text keepAboardLabel;
        private bool liangQuestionPending;
        private bool askedLiang;
        private M08ShenDivision chosenDivision;
        private bool acknowledging;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool delivered;
        private bool disposed;

        public const string ShenLineChinese = "沈砾：这一趟，我还跟你走。";
        public const string ShenLineEnglish = "Shen Li: This run, I'm still going with you.";

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Notice => notice;
        public Text CaseList => caseList;
        public Button AcknowledgeButton => acknowledgeButton;
        public Text Evening => evening;
        public Button ReadOnButton => readOnButton;
        /// <summary>The evening page is showing; the notice comes after it.</summary>
        public bool EveningPending => eveningPending;
        public bool IsDelivered => delivered;
        /// <summary>Shen Li's "这一趟，我还跟你走" closes the evening page before the notice (SCENE_SCRIPT_M08.md section four).</summary>
        public bool ShowsShenLine => shenContinuesTogether && chosenDivision != M08ShenDivision.SplitPaths;
        /// <summary>Shen Li's question about Uncle Liang is waiting for an answer.</summary>
        public bool LiangQuestionPending => liangQuestionPending;
        /// <summary>"我这就去问他" while the question is up; "第二天一早" after.</summary>
        public Button AskLiangButton => readOnButton;
        public Button KeepAboardButton => keepAboardButton;
        /// <summary>The division this notice will record.</summary>
        public M08ShenDivision ChosenDivision => chosenDivision;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M08FirstWorldNoticeView(Transform parent, Func<bool> acknowledge,
            bool shenContinuesTogether = false, bool askAboutLiang = false,
            M08ShenDivision presetDivision = M08ShenDivision.Unset)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.acknowledge = acknowledge ?? throw new ArgumentNullException(nameof(acknowledge));
            this.shenContinuesTogether = shenContinuesTogether;
            chosenDivision = presetDivision == M08ShenDivision.SplitPaths
                ? M08ShenDivision.SplitPaths : M08FirstWorldNoticeFacts.DivisionOnNotice;
            liangQuestionPending = askAboutLiang && presetDivision == M08ShenDivision.Unset;
            eveningPending = shenContinuesTogether || liangQuestionPending ||
                chosenDivision == M08ShenDivision.SplitPaths;
            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M08 first world notice canvas", 140).gameObject;

            var holder = new GameObject("M08 chapter notice bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 304f);
            panel.anchoredPosition = new Vector2(0f, 163f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 notice border",
                new Vector2(904f, 304f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 notice backing",
                new Vector2(900f, 300f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 126f), new Vector2(838f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            // Sized for Shen Li's division line plus the two-paragraph toll notice
            // at full 16pt without relying on best-fit shrinking.
            notice = RpgUiTheme.CreateLabel(panel, 16,
                new Vector2(0f, 64f), new Vector2(838f, 92f), ink);
            notice.alignment = TextAnchor.UpperLeft;
            notice.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Keep the roster below the notice without reducing either reading area.
            caseList = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, -43f), new Vector2(838f, 105f), ink);
            caseList.alignment = TextAnchor.UpperLeft;
            caseList.horizontalOverflow = HorizontalWrapMode.Wrap;
            acknowledgeButton = RpgUiTheme.CreateButton(panel,
                "M08 read toll notice", new Vector2(0f, -127f),
                new Vector2(474f, 38f), 14, out acknowledgeLabel);
            acknowledgeButton.onClick.AddListener(TryAcknowledge);
            evening = RpgUiTheme.CreateLabel(panel, 16,
                new Vector2(0f, 7.5f), new Vector2(838f, 205f), ink);
            evening.alignment = TextAnchor.UpperLeft;
            evening.horizontalOverflow = HorizontalWrapMode.Wrap;
            // The player's large text size grows the notice, roster and
            // evening text where each still fits its box.
            RpgCjkText.FollowTextSize(notice);
            RpgCjkText.FollowTextSize(caseList);
            RpgCjkText.FollowTextSize(evening);
            readOnButton = RpgUiTheme.CreateButton(panel,
                "M08 evening read on", new Vector2(0f, -127f),
                new Vector2(474f, 38f), 14, out readOnLabel);
            readOnButton.onClick.AddListener(ReadOn);
            keepAboardButton = RpgUiTheme.CreateButton(panel,
                "M08 keep Liang aboard", new Vector2(238f, -127f),
                new Vector2(420f, 38f), 14, out keepAboardLabel);
            keepAboardButton.onClick.AddListener(KeepLiangAboard);
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float shortLift = shortPortrait ? 60f : 0f;
            float shortHalfLift = shortLift * 0.5f;
            float height = portrait ? 1100f + shortLift : 304f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 560f + shortHalfLift : 163f);

            SetRect(heading.rectTransform, 0f, portrait ? 496f + shortHalfLift : 126f, 838f, portrait ? 64f : 28f);
            SetType(heading, portrait ? 34 : 19);

            SetRect(notice.rectTransform, 0f, portrait ? 314f + shortHalfLift : 64f, 838f, portrait ? 276f : 92f);
            notice.resizeTextForBestFit = !portrait;
            SetType(notice, portrait ? 30 : 16);

            SetRect(caseList.rectTransform, 0f, portrait ? -110f + shortHalfLift : -43f, 838f, portrait ? 544f : 105f);
            caseList.resizeTextForBestFit = !portrait;
            SetType(caseList, portrait ? 30 : 14);

            SetRect((RectTransform)acknowledgeButton.transform, 0f, portrait ? -468f : -127f,
                portrait ? 838f : 474f, portrait ? (shortPortrait ? 132f : 72f) : 38f);
            SetType(acknowledgeLabel, portrait ? 28 : 14);

            // The evening page reads in the notice and roster area together.
            SetRect(evening.rectTransform, 0f, portrait ? 35f + shortHalfLift : 7.5f, 838f, portrait ? 834f : 205f);
            evening.resizeTextForBestFit = !portrait;
            SetType(evening, portrait ? 30 : 16);
            LayoutEveningButtons();
        }

        // One button for reading on; two for her question, side by side in
        // landscape and stacked under the short question in portrait.
        private void LayoutEveningButtons()
        {
            bool portrait = portraitLayout;
            bool question = liangQuestionPending;
            float tall = portrait ? (shortPortraitLayout ? 132f : 72f) : 38f;
            if (!question)
            {
                SetRect((RectTransform)readOnButton.transform, 0f, portrait ? -468f : -127f,
                    portrait ? 838f : 474f, tall);
            }
            else if (portrait)
            {
                SetRect((RectTransform)readOnButton.transform, 0f, -468f + tall + 16f, 838f, tall);
                SetRect((RectTransform)keepAboardButton.transform, 0f, -468f, 838f, tall);
            }
            else
            {
                SetRect((RectTransform)readOnButton.transform, -219f, -127f, 410f, 38f);
                SetRect((RectTransform)keepAboardButton.transform, 219f, -127f, 410f, 38f);
            }
            SetType(readOnLabel, portrait ? 28 : 14);
            SetType(keepAboardLabel, portrait ? 28 : 14);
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
            if (disposed || IsDestroyedExternally()) return;

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = notice.font = caseList.font =
                acknowledgeLabel.font = evening.font = readOnLabel.font = keepAboardLabel.font = font;

            bool showEvening = eveningPending && !delivered;
            heading.text = Copy(showEvening ? "m08.world_notice.evening_heading" : "m08.world_notice.heading", zh);
            // The evening before the notice, over the next boat's plan
            // (SCENE_SCRIPT_M08.md section four, standard path only).
            evening.text = EveningText(liangQuestionPending, askedLiang, chosenDivision, zh);
            readOnLabel.text = Copy(liangQuestionPending
                ? "m08.world_notice.ask_liang" : "m08.world_notice.read_on", zh);
            keepAboardLabel.text = Copy("m08.world_notice.keep_liang", zh);
            notice.text = Copy("m08.world_notice.notice", zh);
            caseList.text = Copy("m08.world_notice.case_list", zh);
            acknowledgeLabel.text = Copy("m08.world_notice.acknowledge", zh);
            evening.gameObject.SetActive(showEvening);
            readOnButton.gameObject.SetActive(showEvening);
            keepAboardButton.gameObject.SetActive(showEvening && liangQuestionPending);
            LayoutEveningButtons();
            notice.gameObject.SetActive(!showEvening);
            caseList.gameObject.SetActive(!showEvening);
            bool canAcknowledge = !delivered && !acknowledging;
            acknowledgeButton.gameObject.SetActive(!delivered && !showEvening);
            acknowledgeButton.interactable = canAcknowledge;
            if (showEvening)
                RpgInputAdapter.KeepDialogFocus(
                    canvasObject.transform, readOnButton);
            else if (canAcknowledge)
                RpgInputAdapter.KeepDialogFocus(
                    canvasObject.transform, acknowledgeButton);
        }

        private void ReadOn()
        {
            if (disposed || !eveningPending || IsDestroyedExternally())
                return;
            if (liangQuestionPending)
            {
                // "我这就去问他": she stays aboard.
                liangQuestionPending = false;
                askedLiang = true;
                chosenDivision = M08ShenDivision.ContinueTogether;
                Refresh();
                return;
            }
            eveningPending = false;
            Refresh();
        }

        private void KeepLiangAboard()
        {
            if (disposed || !eveningPending || !liangQuestionPending || IsDestroyedExternally())
                return;
            liangQuestionPending = false;
            chosenDivision = M08ShenDivision.SplitPaths;
            Refresh();
        }

        /// <summary>
        /// The evening page: her question about Uncle Liang while it waits;
        /// after going to ask him, that visit and then the standard evening
        /// with "这一趟，我还跟你走"; when she goes her own way, her handover
        /// of Oulin's family and her parting words instead.
        /// </summary>
        internal static string EveningText(bool liangQuestionPending, bool askedLiang,
            M08ShenDivision division, bool zh)
        {
            if (liangQuestionPending)
                return Copy("m08.world_notice.evening_open", zh) + "\n" +
                    Copy("m08.world_notice.liang_question", zh);
            if (division == M08ShenDivision.SplitPaths)
                return Copy("m08.world_notice.evening_open", zh) + "\n" +
                    Copy("m08.world_notice.split", zh);
            string standard = Copy("m08.world_notice.evening", zh);
            if (askedLiang)
            {
                // The visit to Uncle Liang comes between the opening line and her plan.
                int split = standard.IndexOf('\n');
                standard = split < 0
                    ? Copy("m08.world_notice.asked_liang", zh) + "\n" + standard
                    : standard.Substring(0, split + 1) + Copy("m08.world_notice.asked_liang", zh) +
                        standard.Substring(split);
            }
            return standard + "\n" + (zh ? ShenLineChinese : ShenLineEnglish);
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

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
                panelBorder == null || panelBacking == null ||
                heading == null || notice == null || caseList == null ||
                acknowledgeButton == null || acknowledgeLabel == null ||
                evening == null || readOnButton == null || readOnLabel == null ||
                keepAboardButton == null || keepAboardLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            acknowledge = null;
            RpgUiLocalization.Changed -= Refresh;
            if (acknowledgeButton != null)
                acknowledgeButton.onClick.RemoveAllListeners();
            if (readOnButton != null)
                readOnButton.onClick.RemoveAllListeners();
            if (keepAboardButton != null)
                keepAboardButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
