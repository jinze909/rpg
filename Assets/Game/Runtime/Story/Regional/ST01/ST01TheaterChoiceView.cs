using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored UGUI for the ST-01 Jingwan theater reckoning.
    /// This screen only presents choices when their corresponding physical
    /// scene prerequisites are verified; it never creates backstage visits,
    /// pre-performance rehearsals, displaced workers or invitations.
    /// </summary>
    public sealed class ST01TheaterChoiceView : IDisposable, IRpgCampaignStopView
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] labels = new Text[3];
        private readonly ST01DepartureChoice? departure;
        private readonly ST01TheaterChoice? pending;
        private readonly Func<ST01TheaterChoice, bool> canCommit;
        private Action<ST01TheaterChoice> onSubmit;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private bool submitting;
        private bool initialized;
        private bool restoringFinishedPager;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button RewriteButton => buttons[0];
        public Button ContractButton => buttons[1];
        public Button BoycottButton => buttons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST01TheaterChoiceView(
            Transform parent,
            ST01DepartureChoice? departure,
            ST01TheaterChoice? pending,
            Func<ST01TheaterChoice, bool> canCommit,
            Action<ST01TheaterChoice> onSubmit)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.canCommit = canCommit ?? throw new ArgumentNullException(nameof(canCommit));
            this.onSubmit = onSubmit ?? throw new ArgumentNullException(nameof(onSubmit));
            this.departure = departure;
            this.pending = pending;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST01 Jingwan theater canvas", 145).gameObject;

            var holder = new GameObject("ST01 Jingwan theater bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST01 theater border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST01 theater backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, 37f), new Vector2(842f, 94f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-286f, -82f),
                new Vector2(0f, -82f),
                new Vector2(286f, -82f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                int slot = i;
                buttons[i] = RpgUiTheme.CreateButton(
                    panel, "ST01 theater decision " + i, positions[i],
                    new Vector2(276f, 38f), 13, out labels[i]);
                buttons[i].onClick.AddListener(() => OnClick(slot));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Liu Ling", "柳翎", "Old boatman", "老船工");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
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
            bool keepFinished = initialized && pager != null && !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float height = shortPortrait ? 980f : (portrait ? 760f : 256f);
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 500f : (portrait ? 390f : 138f));

            SetRect(heading.rectTransform, 0f, shortPortrait ? 442f : (portrait ? 332f : 102f), 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, shortPortrait ? 216f : (portrait ? 144f : 37f), 842f, portrait ? 296f : 94f);
            SetType(body, portrait ? 29 : 14);
            pager.ReserveNextControlFooter = portrait;

            for (int i = 0; i < buttons.Length; i++)
            {
                // At 320 wide, 132 canvas units make a 44 px touch target.
                float x = portrait ? 0f : (-286f + 286f * i);
                float y = shortPortrait
                    ? (-116f - 146f * i)
                    : (portrait ? (-114f - 86f * i) : -82f);
                SetRect((RectTransform)buttons[i].transform, x, y,
                    portrait ? 842f : 276f, shortPortrait ? 132f : (portrait ? 72f : 38f));
                SetType(labels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.Sync();
            if (keepFinished)
                RestoreFinishedPager();
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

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
            bool keepFinished = initialized && pager != null && !pager.IsReading;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < labels.Length; i++)
                labels[i].font = font;

            heading.text = Copy("st01.theater_choice.title", zh);
            string past = !departure.HasValue
                ? Copy("st01.theater_choice.past.first_meeting", zh)
                : departure.Value == ST01DepartureChoice.TalkTogether
                    ? Copy("st01.theater_choice.past.talked", zh)
                    : Copy("st01.theater_choice.past.abduction", zh);

            body.text = string.Format(Copy("st01.theater_choice.body", zh), past);

            labels[0].text = RpgChoiceConsequences.Label(Copy("st01.theater_choice.choice.rewrite", zh), Copy("st01.theater_choice.choice.rewrite_cost", zh), zh);
            labels[1].text = Copy("st01.theater_choice.choice.keep_contract", zh);
            labels[2].text = RpgChoiceConsequences.Label(Copy("st01.theater_choice.choice.boycott", zh), Copy("st01.theater_choice.choice.boycott_cost", zh), zh);

            for (int i = 0; i < buttons.Length; i++)
            {
                var choice = (ST01TheaterChoice)(i + 1);
                bool allowed = (!pending.HasValue || pending.Value == choice) &&
                    !submitting && canCommit(choice);
                buttons[i].gameObject.SetActive(true);
                buttons[i].interactable = allowed;
            }
            if (pager != null)
            {
                pager.Sync();
                if (keepFinished)
                    RestoreFinishedPager();
            }
            initialized = true;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].interactable)
                {
                    KeepFocus(buttons[i]);
                    break;
                }
            }
        }

        // FinishAll raises PageTurned synchronously. A layout/localization
        // restore must not re-enter Refresh through our own page callback.
        private void RestoreFinishedPager()
        {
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

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null)
            {
                pager.Sync();
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                    choice = pager.NextButton;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        private void OnClick(int index)
        {
            if (disposed || IsDestroyedExternally() || submitting ||
                index < 0 || index >= buttons.Length ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable())
                return;
            var choice = (ST01TheaterChoice)(index + 1);
            submitting = true;
            Refresh();
            try
            {
                onSubmit?.Invoke(choice);
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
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
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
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
            onSubmit = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null)
                    buttons[i].onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
