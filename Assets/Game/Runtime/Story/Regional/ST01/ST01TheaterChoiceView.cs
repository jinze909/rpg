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
    public sealed class ST01TheaterChoiceView : IDisposable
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
        private bool submitting;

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
                if (!disposed && !CanvasDestroyed())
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
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 760f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 390f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 332f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 144f : 37f, 842f, portrait ? 296f : 94f);
            SetType(body, portrait ? 29 : 14);
            pager.ReserveNextControlFooter = portrait;

            for (int i = 0; i < buttons.Length; i++)
            {
                float x = portrait ? 0f : (-286f + 286f * i);
                float y = portrait ? (-114f - 86f * i) : -82f;
                SetRect((RectTransform)buttons[i].transform, x, y,
                    portrait ? 842f : 276f, portrait ? 72f : 38f);
                SetType(labels[i], portrait ? 28 : 13);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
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

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < labels.Length; i++)
                labels[i].font = font;

            heading.text = zh ? "镜湾 · 《潮路》首演前夜"
                : "JINGWAN — THE TIDE ROAD, PREMIERE EVE";
            string past = !departure.HasValue
                ? (zh ? "在这之前，你只在戏单上见过柳翎的名字。这是你们第一次相遇。"
                    : "Until tonight you knew Liu Ling only from playbills. This is your first meeting.")
                : departure.Value == ST01DepartureChoice.TalkTogether
                    ? (zh ? "你想起白苇后台那一晚：她当着母亲和阿芍，把船票、订金和替角的事一件一件摆上了桌。"
                        : "You remember that night backstage at White Reed, when she laid the ticket, the deposit and the understudy out in front of her mother and A Shao.")
                    : (zh ? "白苇那场假绑架留下的订金和误工，到现在还没抹平。"
                        : "The staged abduction at White Reed still hasn't been paid for: a forfeited deposit, a crew's lost wages.");

            body.text = zh
                ? "剧院门口挂着柳翎的大幅画像，颜色鲜得刺眼。台阶下站着几个老船工，怀里抱着从旧屋上拆下来的门牌，漆剥了，号码还看得清。" + past + "\n" +
                  "老船工：“戏里把我们被赶出南岸船坞，写成家家户户敲锣打鼓欢送新港落成！我们就想问问台上的角儿，敢不敢念一句真词！”\n" +
                  "你把原稿和删改稿并排对过，也看了彩排。删掉的那几段，写的正是南岸船坞拆屋那天。\n" +
                  "柳翎：“我知道删掉了什么。可这出戏是商会出钱捧我的第一部主角戏。”\n" +
                  "柳翎：“改了，商会当场撤资，小剧场和票都得从头找。照演，那些门牌就在台下看着我。”"
                : "Liu Ling's portrait hangs over the theater doors, its colors loud enough to sting. At the foot of the steps stand a few old boatmen, hugging the doorplates they pried off their old houses; the paint is flaking, the numbers still legible. " + past + "\n" +
                  "Old boatman: \"Your play has us beating drums and gongs to see the new harbor open, when we were thrown out of the South Bank yards! We want to know if the star up there dares say one true line!\"\n" +
                  "You have laid the original script beside the cut one and watched the rehearsal. The cut pages tell of the day the South Bank yards came down.\n" +
                  "Liu Ling: \"I know what was cut. But this is my first lead, and the merchant guild is paying for it.\"\n" +
                  "Liu Ling: \"If I rewrite it, the guild pulls its money tonight and we start again in some back room. If I don't, those doorplates watch me from the seats.\"";

            labels[0].text = zh ? RpgChoiceConsequences.Label("帮她改戏", "商会会撤资", true)
                : RpgChoiceConsequences.Label("Help her rewrite", "lose the guild", false);
            labels[1].text = zh ? "保合同，演后请住户上台" : "Keep contract; residents speak";
            labels[2].text = zh ? RpgChoiceConsequences.Label("公开抵制", "可能就此决裂", true)
                : RpgChoiceConsequences.Label("Boycott it", "risk the friendship", false);

            for (int i = 0; i < buttons.Length; i++)
            {
                var choice = (ST01TheaterChoice)(i + 1);
                bool allowed = (!pending.HasValue || pending.Value == choice) &&
                    !submitting && canCommit(choice);
                buttons[i].gameObject.SetActive(true);
                buttons[i].interactable = allowed;
            }
            if (pager != null)
                pager.Sync();
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].interactable)
                {
                    KeepFocus(buttons[i]);
                    break;
                }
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
