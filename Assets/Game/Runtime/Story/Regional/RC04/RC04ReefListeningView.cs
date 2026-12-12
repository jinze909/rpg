using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Playable RC04 ("盐雾里的应声") three-round echo discrimination at
    /// Ding Yue's reef. This does not declare a boat, a safe landing,
    /// the beast's defeat, or Ding Yue's return; the physical scene host
    /// alone decides when the actual tidal-window approach is available.
    /// </summary>
    public sealed class RC04ReefListeningView : IDisposable
    {
        private readonly RC04DingYueReefSession session;
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button slowEchoButton;
        private readonly Text slowEchoLabel;
        private readonly Button fastEchoButton;
        private readonly Text fastEchoLabel;
        private readonly Button approachButton;
        private readonly Text approachLabel;
        private Func<RC04DingYueReefSession, bool> onApproachRequested;
        private bool lastPickedMimic;
        private bool requesting;
        private bool delivered;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;

        public RC04DingYueReefSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button SlowEchoButton => slowEchoButton;
        public Button FastEchoButton => fastEchoButton;
        public Button ApproachButton => approachButton;
        public bool ApproachDelivered => delivered;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC04ReefListeningView(Transform parent,
            RC04DingYueReefSession session,
            Func<RC04DingYueReefSession, bool> onApproachRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onApproachRequested = onApproachRequested ??
                throw new ArgumentNullException(nameof(onApproachRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC04 reef listening canvas", 139).gameObject;

            var holder = new GameObject("RC04 listening bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 248f);
            panel.anchoredPosition = new Vector2(0f, 134f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "RC04 listening border",
                new Vector2(904f, 248f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC04 listening backing",
                new Vector2(900f, 244f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            var ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 97f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 32f), new Vector2(842f, 91f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            slowEchoButton = RpgUiTheme.CreateButton(panel,
                "RC04 slow human echo", new Vector2(-226f, -83f),
                new Vector2(435f, 38f), 14, out slowEchoLabel);
            fastEchoButton = RpgUiTheme.CreateButton(panel,
                "RC04 fast mimic echo", new Vector2(226f, -83f),
                new Vector2(435f, 38f), 14, out fastEchoLabel);
            approachButton = RpgUiTheme.CreateButton(panel,
                "RC04 request actual reef approach", new Vector2(0f, -83f),
                new Vector2(492f, 38f), 14, out approachLabel);

            slowEchoButton.onClick.AddListener(() => Choose(RC04EchoChoice.SlowHumanEcho));
            fastEchoButton.onClick.AddListener(() => Choose(RC04EchoChoice.FastMimicReply));
            approachButton.onClick.AddListener(RequestApproach);

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the scene and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "The fisherwoman", "渔婆");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(slowEchoButton);
            pager.HoldChoices(fastEchoButton);
            pager.HoldChoices(approachButton);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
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

            float height = portrait ? 700f : 248f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 360f : 134f);

            SetRect(heading.rectTransform, 0f, portrait ? 302f : 97f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 96f : 32f, 842f, portrait ? 320f : 91f);
            SetType(body, portrait ? 29 : 15);

            SetRect((RectTransform)slowEchoButton.transform,
                portrait ? 0f : -226f, portrait ? -182f : -83f,
                portrait ? 842f : 435f, portrait ? 72f : 38f);
            SetType(slowEchoLabel, portrait ? 28 : 14);

            SetRect((RectTransform)fastEchoButton.transform,
                portrait ? 0f : 226f, portrait ? -268f : -83f,
                portrait ? 842f : 435f, portrait ? 72f : 38f);
            SetType(fastEchoLabel, portrait ? 28 : 14);

            SetRect((RectTransform)approachButton.transform,
                0f, portrait ? -225f : -83f,
                portrait ? 842f : 492f, portrait ? 72f : 38f);
            SetType(approachLabel, portrait ? 28 : 14);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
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
            RefreshContent();
            if (pager != null)
                pager.Sync();
        }

        private void RefreshContent()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = slowEchoLabel.font =
                fastEchoLabel.font = approachLabel.font = font;
            slowEchoButton.gameObject.SetActive(false);
            fastEchoButton.gameObject.SetActive(false);
            approachButton.gameObject.SetActive(false);
            slowEchoButton.interactable = false;
            fastEchoButton.interactable = false;
            approachButton.interactable = false;
            heading.text = zh ? "盐雾里的应声" : "REPLIES IN THE SALT FOG";

            if (session.IsResolved)
            {
                body.text = zh ? "丁岳那一页已经落了笔。雾还压在东南方的海上，那座礁不用再去了。"
                               : "Ding Yue's page is already written. The fog still sits on the sea to the southeast; there is no need to go back to that reef.";
                return;
            }
            if (delivered)
            {
                body.text = zh ? "船头转向东边，对准那道潮窗。"
                               : "The bow swings east, lined up on the tide window.";
                return;
            }
            if (session.TidalWindowLocated)
            {
                body.text = zh
                    ? "喊声落下去很久，东边才有一声咳嗽，慢半拍。\n试了三次，你终于分清了真人和兽声。那声慢半拍的咳嗽，在东边。\n东边的礁石之间有一道短短的潮窗。船、人手和潮转前的退路，都得先定下来才靠得上去。\n礁上那个人，还在雾里。"
                    : "Long after the calls die away, a cough comes from the east, half a beat late.\nThree tries, and at last you can tell the living from the beast. That slow cough is to the east.\nAmong the eastern rocks there is a short tide window. The boat, the hands and a way out before the tide turns all have to be settled before you can go in.\nWhoever is on that reef is still out in the fog.";
                approachLabel.text = zh ? "定下船和回程潮窗，靠礁"
                                        : "Fix the boat and the tide, then go in";
                approachButton.gameObject.SetActive(true);
                approachButton.interactable = !requesting;
                if (!requesting)
                    KeepFocus(approachButton);
                return;
            }

            int round = session.CompletedListeningRounds + 1;
            string prompt;
            switch (round)
            {
                case 1:
                    prompt = zh
                        ? "海上，礁区外围。雾从船头漫上来，湿冷，带着盐味，吸一口嗓子发涩。四周什么也看不见，只有水拍船帮的声音，和远处礁石上隐约的浪响。\n上回在外港，你练过一回听雾。这一次是真的要用它了。\n你冲着雾喊了第一声。\n雾里立刻传回一模一样的呼喊，一个字都不差，连你喊破了的那个尾音都学去了。\n过了很久，礁石那边好像又有一点别的声音，很轻，很慢。"
                        : "At sea, on the edge of the reef. Fog pours over the bow, cold and wet and salty; one breath of it scrapes your throat. You can see nothing. There is only water slapping the hull and the faint surf on distant rocks.\nYou practiced listening to fog once before, in the outer harbor. This time it counts.\nYou give your first shout into the fog.\nAt once the fog shouts back, word for word, down to the crack in your voice at the end.\nMuch later, from the rocks, there seems to be something else: faint, and slow.";
                    break;
                case 2:
                    prompt = zh
                        ? "你等了一会儿，喊第二声。\n雾里又是一声抢答，和你的嗓子一模一样。\n这一次，隔了两拍半，礁石深处才传来一阵苍老沙哑的咳嗽，然后是一声含混的回音。"
                        : "You wait a while, then give a second shout.\nAgain the fog snatches it back in your own voice.\nThis time, two and a half beats later, an old, rasping cough comes from deep in the rocks, then a blurred echo.";
                    break;
                default:
                    prompt = zh
                        ? "第三次，你们让船上两个人用家里叫惯的小名互相招呼。\n雾里照样喊回刚才那一声，连口气都一样，亲热得叫人后背发凉。\n船尾的渔婆忽然抓紧了船帮。出事的那条船上，她儿子也是听见有人学着家里人的口气叫他，才朝礁石转了舵。\n雾里还有一道声音，落在后头，慢得多。"
                        : "The third time, two of the crew call each other by the pet names they use at home.\nThe fog calls them straight back, in the very same tone, so fond it makes your skin crawl.\nAt the stern, the fisherwoman grips the gunwale. On the boat that was lost, her son heard someone call him in a voice from home, and turned the helm toward the rocks.\nThere is one more sound in the fog, trailing behind, much slower.";
                    break;
            }
            string correction = lastPickedMimic
                ? (zh ? "船头刚往那边偏，就被人一把扳了回来。那声太快了，是兽在抢答。\n"
                      : "The bow has barely swung that way when someone hauls it back. Too fast: that was the beast, answering before anyone could.\n")
                : "";
            body.text = correction + prompt;
            slowEchoLabel.text = zh ? "听那道慢半拍的声音"
                                    : "Follow the slower voice";
            fastEchoLabel.text = zh ? "朝立刻回喊的声音转舵"
                                    : "Steer for the instant reply";
            slowEchoButton.gameObject.SetActive(true);
            fastEchoButton.gameObject.SetActive(true);
            slowEchoButton.interactable = true;
            fastEchoButton.interactable = true;
            KeepFocus(slowEchoButton);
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

        private void Choose(RC04EchoChoice choice)
        {
            if (disposed || IsDestroyedExternally() || delivered || requesting ||
                session.IsResolved || session.TidalWindowLocated ||
                !slowEchoButton.IsActive() || !slowEchoButton.IsInteractable() ||
                !fastEchoButton.IsActive() || !fastEchoButton.IsInteractable())
                return;
            lastPickedMimic = choice == RC04EchoChoice.FastMimicReply;
            session.SubmitEchoDiscrimination(choice);
            Refresh();
        }

        private void RequestApproach()
        {
            if (disposed || IsDestroyedExternally() || delivered || requesting ||
                session.IsResolved || !session.TidalWindowLocated ||
                !approachButton.IsActive() || !approachButton.IsInteractable())
                return;
            requesting = true;
            approachButton.interactable = false;
            try
            {
                // A declined or interrupted scene callback keeps the approach
                // button available for a later genuine short tide window.
                if (!onApproachRequested(session))
                    return;
                delivered = true;
                onApproachRequested = null;
            }
            finally
            {
                requesting = false;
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
            return canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || body == null ||
                pager == null || pager.NextButton == null || nextLabel == null ||
                slowEchoButton == null || slowEchoLabel == null ||
                fastEchoButton == null || fastEchoLabel == null ||
                approachButton == null || approachLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onApproachRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            if (slowEchoButton != null) slowEchoButton.onClick.RemoveAllListeners();
            if (fastEchoButton != null) fastEchoButton.onClick.RemoveAllListeners();
            if (approachButton != null) approachButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
