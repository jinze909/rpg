using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// SCENE_SCRIPT_M08 一·小院饭桌: the courtyard supper on the evening the
    /// workshop is paid, before night falls over the town. Read a page at a
    /// time at the panel's own size; Xiaoqi's question about a name waits
    /// for its last page, and your answer is the only thing kept
    /// (M08CourtyardDinnerFacts). Tao Ji wedges the table leg only when she
    /// came home on the voyage; the family reads the full-page reply only
    /// when the letters were carried in M06. Same bottom band and palette
    /// as the other M08 panels.
    /// </summary>
    public sealed class M08CourtyardDinnerView : IDisposable
    {
        public const string CanvasName = "M08 courtyard dinner canvas";
        public const int CanvasSortingOrder = 139;
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly Text nextLabel;
        private readonly RpgDialoguePager pager;
        private readonly bool taoJiAtTable;
        private readonly bool familyLetter;
        private Func<M08XiaoqiNameAdvice, bool> onAnswer;
        private Action onFinished;
        private M08XiaoqiNameAdvice answer;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public RpgDialoguePager Pager => pager;
        public Button OfferNamesButton => buttons[0];
        public Button NoRushButton => buttons[1];
        public Button FinishButton => buttons[2];
        public M08XiaoqiNameAdvice Answer => answer;
        public bool TaoJiAtTable => taoJiAtTable;
        public bool FamilyLetter => familyLetter;
        public bool IsDisposed => disposed || CanvasDestroyed();

        /// <param name="onAnswer">Keeps the answer; false leaves the question open.</param>
        /// <param name="onFinished">The supper is over and night may fall.</param>
        public M08CourtyardDinnerView(Transform parent, bool taoJiAtTable, bool familyLetter,
            Func<M08XiaoqiNameAdvice, bool> onAnswer, Action onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.onAnswer = onAnswer ?? throw new ArgumentNullException(nameof(onAnswer));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            this.taoJiAtTable = taoJiAtTable;
            this.familyLetter = familyLetter;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, CanvasName, CanvasSortingOrder).gameObject;
            var holder = new GameObject("M08 courtyard dinner bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M08 courtyard dinner border",
                Vector2.zero, new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M08 courtyard dinner backing",
                Vector2.zero, new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19, Vector2.zero, Vector2.zero, ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15, Vector2.zero, Vector2.zero, ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                buttons[i] = RpgUiTheme.CreateButton(panel, "M08 courtyard dinner choice " + i,
                    Vector2.zero, Vector2.zero, 14, out labels[i]);
                buttons[i].onClick.AddListener(() => HandleClick(index));
            }

            // Each spoken line is its own page and the heading names who speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Aunt Jiang", "姜婶", "Shen Li", "沈砾", "Xiaoqi", "小七");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool wasFinished = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, PassageKey(), StringComparison.Ordinal) &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Leave the reading footer and bottom edge fixed relative to the action rows.
            // Short 16:9 phones (320x568) lift the reading band so Next reaches 44px+.
            const float portraitGrowth = 90f;
            float shortLift = shortPortrait ? 80f : 0f;
            float shortHalfLift = shortLift * 0.5f;
            float height = portrait ? 860f + 2f * portraitGrowth + shortLift : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f + portraitGrowth + shortHalfLift : 138f);
            SetRect(heading.rectTransform, 0f, portrait ? 382f + portraitGrowth + shortHalfLift : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);
            SetRect(body.rectTransform, 0f, portrait ? 178f + portraitGrowth + shortHalfLift : 40f, 842f, portrait ? 316f : 84f);
            SetType(body, portrait ? 29 : 15);
            var landscape = new[]
            {
                new Vector2(0f, -44f),
                new Vector2(0f, -92f),
                new Vector2(300f, -92f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -54f - 144f * i) : landscape[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 842f : (i == 2 ? 240f : 842f), portrait ? 132f : 36f);
                SetType(labels[i], portrait ? 28 : 14);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            if (nextLabel != null)
            {
                SetType(nextLabel, portrait ? 30 : 14);
                nextLabel.resizeTextForBestFit = !portrait;
            }
            pager.ReserveNextControlFooter = portrait;
            if (lastPagerPassageKey != null)
                SyncPager(wasFinished && !pager.HasMorePages);
            else
                pager.Sync();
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

        private string PassageKey() => answer.ToString();

        private static string Copy(string key) => RpgUiLocalization.Get(key);

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].font = font;
                buttons[i].gameObject.SetActive(false);
                buttons[i].interactable = false;
            }

            heading.text = Copy("m08.courtyard_dinner.title");
            Button focus;
            if (answer == M08XiaoqiNameAdvice.None)
            {
                body.text = Copy("m08.courtyard_dinner.table") +
                    Copy(taoJiAtTable ? "m08.courtyard_dinner.table_tao_ji" : "m08.courtyard_dinner.table_others") +
                    Copy("m08.courtyard_dinner.oranges");
                Show(0, Copy("m08.courtyard_dinner.choice.offer_names"));
                Show(1, Copy("m08.courtyard_dinner.choice.no_rush"));
                focus = buttons[0];
            }
            else
            {
                body.text = Copy(answer == M08XiaoqiNameAdvice.OfferedSomeNames
                        ? "m08.courtyard_dinner.after.names"
                        : "m08.courtyard_dinner.after.no_rush") +
                    Copy("m08.courtyard_dinner.olin") +
                    (familyLetter ? Copy("m08.courtyard_dinner.family_letter") : string.Empty) +
                    Copy("m08.courtyard_dinner.lu_jun");
                Show(2, Copy("m08.courtyard_dinner.choice.finish"));
                focus = buttons[2];
            }
            SyncPager(false);
            if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                focus = pager.NextButton;
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, focus);
        }

        private void Show(int index, string text)
        {
            labels[index].text = text;
            buttons[index].gameObject.SetActive(true);
            buttons[index].interactable = true;
        }

        private void SyncPager(bool preserveFinished)
        {
            string key = PassageKey();
            bool restore = string.Equals(lastPagerPassageKey, key, StringComparison.Ordinal) &&
                (preserveFinished || !pager.IsReading);
            pager.Sync();
            if (restore && pager.IsReading)
            {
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
            lastPagerPassageKey = key;
        }

        private void HandleClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (index < 0 || index >= buttons.Length ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable()) return;

            if (answer == M08XiaoqiNameAdvice.None && index <= 1)
            {
                var chosen = index == 0 ? M08XiaoqiNameAdvice.OfferedSomeNames : M08XiaoqiNameAdvice.NoRush;
                if (onAnswer != null && onAnswer(chosen))
                    answer = chosen;
                if (!disposed)
                    Refresh();
                return;
            }
            if (answer != M08XiaoqiNameAdvice.None && index == 2)
            {
                Action finished = onFinished;
                onFinished = null;
                onAnswer = null;
                finished?.Invoke();
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                heading == null || body == null || pager == null || pager.NextButton == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onAnswer = null;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null)
                    buttons[i].onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
