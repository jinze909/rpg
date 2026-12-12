using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ST06HomecomingViewStep
    {
        ResolveChair = 0,
        PostResolution = 1,
        Completed = 2
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for ST-06 Tao Ji homecoming.
    /// Drives the broken-chair joint choice (RefundAndRebuild / TeachJoint /
    /// TaoJiExplains / CoverUp), surfaces explicit cover-up remediation only
    /// when CoverUp was chosen, records welcome dinner occurrence, and
    /// supports retry-safe Makinom settlement with ZH/EN localization.
    /// </summary>
    public sealed class ST06TaoJiHomecomingView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[4];
        private readonly Text[] choiceLabels = new Text[4];
        private readonly ST06TaoJiHomecomingSession session;
        private Action<ST06TaoJiHomecomingSession> onSettleRequested;
        private ST06HomecomingViewStep step;
        private bool settling;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private bool? portraitLayout;
        // Presentation only: which beat the player just played, so the page
        // shows that answer rather than the whole visit again.
        private bool dinnerJustHeld;
        private bool remedyJustMade;

        public ST06TaoJiHomecomingSession Session => session;
        public ST06HomecomingViewStep Step => step;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button RefundRebuildButton => choiceButtons[0];
        public Button TeachJointButton => choiceButtons[1];
        public Button TaoJiExplainsButton => choiceButtons[2];
        public Button CoverUpButton => choiceButtons[3];
        public Button RemediateCoverUpButton => choiceButtons[0];
        public Button HoldWelcomeDinnerButton => choiceButtons[1];
        public Button SettleButton => choiceButtons[2];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ST06TaoJiHomecomingView(
            Transform parent,
            ST06TaoJiHomecomingSession session,
            Action<ST06TaoJiHomecomingSession> onSettleRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onSettleRequested = onSettleRequested ??
                throw new ArgumentNullException(nameof(onSettleRequested));

            if (session.IsSettled)
                step = ST06HomecomingViewStep.Completed;
            else if (session.ChairResolution.HasValue)
                step = ST06HomecomingViewStep.PostResolution;
            else
                step = ST06HomecomingViewStep.ResolveChair;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "ST06 taoji homecoming canvas", 144).gameObject;

            var holder = new GameObject("ST06 homecoming bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "ST06 homecoming border",
                new Vector2(904f, 256f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "ST06 homecoming backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 40f), new Vector2(842f, 84f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-216f, -44f),
                new Vector2(216f, -44f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "ST06 homecoming choice " + i, positions[i],
                    new Vector2(414f, 36f), 14, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The scene is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page. The
            // heading names the place and doubles as the nameplate: while
            // someone speaks it shows who, and each spoken line is its own page.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Tao Ji", "陶霁", "Xiaoman", "小满", "Old customer", "老顾客", "Father", "父亲");
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true) : null;
            pager.SpeakerPages = true;
            pager.HoldChoices(choiceButtons);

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

            float height = portrait ? 860f : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f : 138f);

            SetRect(heading.rectTransform, 0f, portrait ? 382f : 102f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 178f : 40f, 842f, portrait ? 316f : 84f);
            SetType(body, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-216f, -44f),
                new Vector2(216f, -44f),
                new Vector2(-216f, -92f),
                new Vector2(216f, -92f)
            };
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -114f - 84f * i) : legacyPositions[i];
                SetRect((RectTransform)choiceButtons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 414f, portrait ? 72f : 36f);
                SetType(choiceLabels[i], portrait ? 28 : 14);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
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
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            switch (step)
            {
                case ST06HomecomingViewStep.ResolveChair:
                    heading.text = zh ? "桥西镇 · 修错的椅子" : "QIAOXI — THE BROKEN CHAIR JOINT";
                    body.text = zh
                        ? "收铺的时候，陶霁看见一张椅子晃，顺手打进了一枚榫钉。小满去送客，回来的时候，那张椅子已经交出去了。\n" +
                          "第二天，那位老顾客拄着拐来退椅子。\n" +
                          "老顾客：“这椅子摇，我坐着像骑在驴上。”\n" +
                          "陶霁：“我修好了啊，我昨天……”\n" +
                          "她把椅子翻过来。座底下的接口，被她用榫钉封死了。\n" +
                          "小满：“那个是座高调节的接口，给坐不稳的老人用的。”\n" +
                          "陶霁：“……我不知道。”\n" +
                          "她看着自己的手。\n" +
                          "陶霁：“十二年了，现在的椅子都变了。”"
                        : "Closing up the shop, Tao Ji notices a wobbly chair and knocks a dowel into it without a second thought. Xiaoman is seeing customers out; by the time she is back, the chair has gone home with its owner.\n" +
                          "Next day the old customer comes back on his stick to return it.\n" +
                          "Old customer: \"This chair rocks. Sitting in it is like riding a donkey.\"\n" +
                          "Tao Ji: \"But I fixed it. Yesterday I...\"\n" +
                          "She turns the chair over. The joint under the seat is sealed shut with her dowel.\n" +
                          "Xiaoman: \"That joint sets the seat height. It's for old people who aren't steady on their feet.\"\n" +
                          "Tao Ji: \"...I didn't know.\"\n" +
                          "She looks at her hands.\n" +
                          "Tao Ji: \"Twelve years. Even the chairs have changed.\"";
                    ShowChoice(0, zh ? "先退钱，再一起拆了重修" : "Refund him, then rebuild it together");
                    ShowChoice(1, zh ? "请小满教她新接口，一起说明" : "Ask Xiaoman to teach her the new joint");
                    ShowChoice(2, zh ? "让陶霁自己去跟顾客说" : "Let Tao Ji tell him herself");
                    ShowChoice(3, zh ? "替她遮掩，只换椅子不解释" : "Cover for her; just swap the chair");
                    KeepFocus(choiceButtons[0]);
                    break;

                case ST06HomecomingViewStep.PostResolution:
                    heading.text = zh ? "桥西镇 · 陶家旧铺" : "QIAOXI — THE TAO FAMILY SHOP";
                    if (dinnerJustHeld)
                        body.text = WelcomeDinner(zh);
                    else if (remedyJustMade)
                        body.text = zh
                            ? "你陪陶霁和小满分别去见了两位顾客。错在哪里，怎么退赔，怎么修，她们自己一条一条讲清楚了。\n" +
                              "钱退了，两张椅子都重新修过。老顾客哼了一声，没再说什么。"
                            : "You go with Tao Ji and Xiaoman to see each customer in turn. What went wrong, how they will repay, how it will be mended: they explain it all themselves, point by point.\n" +
                              "The money is returned, and both chairs are mended properly. The old customer grunts and says no more.";
                    else
                        body.text = ChairOutcome(zh);

                    bool active = !settling;
                    if (session.HasUnremediatedCoverUpTrustLoss)
                        ShowChoice(0, zh ? "陪她们去向两位顾客讲清、退赔" : "Go with them to own up and repay", active);
                    ShowChoice(1, zh ? "去吃陶家的欢迎饭" : "Join the Tao family's welcome supper", active && !session.WelcomeDinnerHeld);
                    ShowChoice(2, zh ? "道别，离开旧铺" : "Say goodbye and leave the shop", active);
                    if (active)
                        KeepFocus(choiceButtons[2]);
                    break;

                case ST06HomecomingViewStep.Completed:
                    heading.text = zh ? "桥西镇 · 戏台边" : "QIAOXI — BY THE STAGE";
                    body.text = zh
                        ? "临走前，你们站在戏台边上。从前这里是一口井。她只对你说了一句。\n" +
                          "陶霁：“我家的井填了。可是我还是会往那个方向走。”"
                        : "Before you go, the two of you stand at the edge of the stage. There used to be a well here. She says just one thing to you.\n" +
                          "Tao Ji: \"They filled in our well. I still walk that way.\"";
                    break;
            }
            if (pager != null)
                pager.Sync();
        }

        // How the chair was settled with the old customer.
        private string ChairOutcome(bool zh)
        {
            switch (session.ChairResolution)
            {
                case ST06ChairResolution.RefundAndRebuild:
                    return zh
                        ? "你们先把钱退给了老顾客。他想了想，把旧椅子留下，让你们重新量座高。\n" +
                          "返工的工夫和料钱，陶霁和小满一起担，一个子儿也没推给顾客。"
                        : "You give the old customer his money back first. He thinks it over and leaves the old chair with you to measure the seat height again.\n" +
                          "Tao Ji and Xiaoman share the cost of the rework between them; not a coin of it falls on the customer.";
                case ST06ChairResolution.TeachJointTogether:
                    return zh
                        ? "小满把椅子翻过来，一处一处讲清那个接口是做什么用的。陶霁听完，自己动手把榫钉起了出来，重新修正。\n" +
                          "老顾客在旁边看着。修错的事他知道了，往后还找不找陶家，由他自己定。"
                        : "Xiaoman turns the chair over and explains, piece by piece, what the joint is for. Tao Ji listens, then pries out her own dowel and puts it right.\n" +
                          "The old customer watches. He knows now it was mended wrong; whether he brings the Tao shop more work is up to him.";
                case ST06ChairResolution.CoverUp:
                    if (session.HasUnremediatedCoverUpTrustLoss)
                        return zh
                            ? "老顾客拿着新椅子走了，谁也没提旧椅子修错了什么。\n" +
                              "三天后，小满交货时被另一位顾客问起：换下的那张旧椅子，怎么再也调不了座高了？\n" +
                              "小满回来的时候，脸色很难看。两位顾客都等着一个说法，和一笔赔钱。"
                            : "The old customer leaves with a new chair, and nobody mentions what went wrong with the old one.\n" +
                              "Three days later, delivering an order, Xiaoman is asked by another customer why the old chair that was swapped out won't adjust its seat height anymore.\n" +
                              "She comes back with a face like thunder. Two customers are waiting for an explanation, and for their money.";
                    return zh
                        ? "被换下的那张椅子，她们后来自己去跟两位顾客讲清楚了，该退的钱也退了。"
                        : "In the end they went to both customers themselves about the swapped chair, and paid back what was owed.";
                default:
                    return zh
                        ? "陶霁走到老顾客面前，躬下身。她没说“对不起”。\n" +
                          "陶霁：“我修错了，您坐这个，等我改好。”\n" +
                          "老顾客哼了一声，坐下了，但没有走。\n" +
                          "你和小满、陶霁一起把那张椅子拆开看。小满一边拆一边皱眉：新配件在潮天容易胀裂，她早就为这个头疼。陶霁拿起那块配件，对着光看了看木纹，指给她看哪一面会胀，哪一面不会。\n" +
                          "小满看了她一眼，把那块配件翻了个面，重新装了回去。"
                        : "Tao Ji goes up to the old customer and bows. She doesn't say sorry.\n" +
                          "Tao Ji: \"I mended it wrong. Sit in this one while I put it right.\"\n" +
                          "The old customer snorts and sits down. But he doesn't leave.\n" +
                          "You, Xiaoman and Tao Ji take the chair apart together. Xiaoman frowns as she works: the new fittings swell and split in wet weather, a headache she has had for a long time. Tao Ji picks up the fitting, holds it to the light, and shows her which face of the grain will swell and which won't.\n" +
                          "Xiaoman glances at her, turns the fitting over, and fits it back the other way.";
            }
        }

        // The family's welcome supper, the evening it is held.
        private static string WelcomeDinner(bool zh)
        {
            return zh
                ? "傍晚，陶家摆了一桌菜。父亲从村外赶来，他这些年在村外养蜂，手里提着一罐自己割的蜂蜜。他记得陶霁爱吃的菜，一样一样往她碗里夹，又照着旧口味给她倒了一杯甜酒。\n" +
                  "陶霁把杯子推开一点。\n" +
                  "陶霁：“这些年我不喝甜的了。”\n" +
                  "小满起身，给她换了一杯茶。父亲清了清嗓子，坐直了，像念名册一样，叫了她的名字。\n" +
                  "父亲：“陶霁。”\n" +
                  "陶霁（愣了一下）：“……在。”\n" +
                  "桌上安静了一会儿。小满先笑出声，然后父亲也笑了，笑着笑着，没了声音。\n" +
                  "父亲：“这么多年，我一直想这么叫你一次。”"
                : "In the evening the Tao family lays a full table. Tao Ji's father comes in from outside the village, where he keeps bees these days, carrying a jar of honey he cut himself. He remembers every dish Tao Ji liked and heaps them into her bowl one by one, then pours her a cup of sweet wine the way she used to take it.\n" +
                  "Tao Ji pushes the cup away a little.\n" +
                  "Tao Ji: \"I don't drink sweet things anymore.\"\n" +
                  "Xiaoman gets up and swaps it for tea. The old man clears his throat, sits up straight, and calls her name as if reading the roll.\n" +
                  "Father: \"Tao Ji.\"\n" +
                  "Tao Ji: \"...Here.\"\n" +
                  "The table goes quiet for a moment. Xiaoman laughs first, then the old man, and the laughing trails off into nothing.\n" +
                  "Father: \"All these years, I've wanted to call your name like that. Just once.\"";
        }

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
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

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (settling || index < 0 || index >= choiceButtons.Length ||
                !choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable()) return;

            if (step == ST06HomecomingViewStep.ResolveChair && index >= 0 && index <= 3)
            {
                session.ResolveBrokenChair((ST06ChairResolution)(index + 1));
                step = ST06HomecomingViewStep.PostResolution;
                dinnerJustHeld = remedyJustMade = false;
                Refresh();
                return;
            }

            if (step == ST06HomecomingViewStep.PostResolution && !settling)
            {
                if (index == 0 && session.TryRemediateCoverUp())
                {
                    remedyJustMade = true;
                    dinnerJustHeld = false;
                    Refresh();
                    return;
                }
                if (index == 1 && !session.WelcomeDinnerHeld)
                {
                    session.RecordWelcomeDinner();
                    dinnerJustHeld = true;
                    remedyJustMade = false;
                    Refresh();
                    return;
                }
                if (index == 2)
                {
                    settling = true;
                    Refresh();
                    try
                    {
                        onSettleRequested?.Invoke(session);
                        if (session.IsSettled)
                        {
                            step = ST06HomecomingViewStep.Completed;
                            onSettleRequested = null;
                        }
                    }
                    finally
                    {
                        settling = false;
                        if (!disposed) Refresh();
                    }
                }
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
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onSettleRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
