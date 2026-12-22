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
        private bool? shortPortraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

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
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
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
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // 44px touch targets fit on short portrait (320x568) without
            // shrinking the 320-unit reading box or touching the pager footer.
            float height = shortPortrait ? 820f : portrait ? 700f : 248f;
            float shortLift = shortPortrait ? 60f : 0f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? height / 2f + 10f : 134f);

            SetRect(heading.rectTransform, 0f, portrait ? 302f + shortLift : 97f, 842f, portrait ? 56f : 28f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(body.rectTransform, 0f, portrait ? 96f + shortLift : 32f, 842f, portrait ? 320f : 91f);
            SetType(body, portrait ? 29 : 15);

            float buttonHeight = shortPortrait ? 132f : portrait ? 72f : 38f;
            SetRect((RectTransform)slowEchoButton.transform,
                portrait ? 0f : -226f, shortPortrait ? -154f : portrait ? -182f : -83f,
                portrait ? 842f : 435f, buttonHeight);
            SetType(slowEchoLabel, portrait ? 28 : 14);

            SetRect((RectTransform)fastEchoButton.transform,
                portrait ? 0f : 226f, shortPortrait ? -300f : portrait ? -268f : -83f,
                portrait ? 842f : 435f, buttonHeight);
            SetType(fastEchoLabel, portrait ? 28 : 14);

            SetRect((RectTransform)approachButton.transform,
                0f, shortPortrait ? -227f : portrait ? -225f : -83f,
                portrait ? 842f : 492f, buttonHeight);
            SetType(approachLabel, portrait ? 28 : 14);

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait
                ? new Vector2(180f, shortPortrait ? 132f : 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            if (sameRenderedPassage)
            {
                bool preserveFinishedPager = wasFinishedBeforeLayout && !pager.HasMorePages;
                SyncPagerPreservingFinishedState(preserveFinishedPager);
                if (preserveFinishedPager)
                    FocusCurrentControl();
            }
            else
            {
                pager.Sync();
            }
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

        private string CurrentPassageKey() =>
            $"{session.IsResolved}:{delivered}:{session.TidalWindowLocated}:{session.CompletedListeningRounds}:{lastPickedMimic}:{requesting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool restoreFinishedPager =
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal) &&
                (preserveFinishedPager || !pager.IsReading);
            pager.Sync();
            if (restoreFinishedPager)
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
            lastPagerPassageKey = passageKey;
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            Button focusTarget = RefreshContent();
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (focusTarget != null)
                KeepFocus(focusTarget);
        }

        private void FocusCurrentControl()
        {
            if (approachButton.gameObject.activeSelf && approachButton.interactable)
                KeepFocus(approachButton);
            else if (slowEchoButton.gameObject.activeSelf && slowEchoButton.interactable)
                KeepFocus(slowEchoButton);
        }

        // M9: copy lives in tools/localization/strings/rc04_reef.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private Button RefreshContent()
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
            heading.text = Copy("rc04.reef_listening.title", zh);

            if (session.IsResolved)
            {
                body.text = Copy("rc04.reef_listening.resolved", zh);
                return null;
            }
            if (delivered)
            {
                body.text = Copy("rc04.reef_listening.delivered", zh);
                return null;
            }
            if (session.TidalWindowLocated)
            {
                body.text = Copy("rc04.reef_listening.tide_found", zh);
                approachLabel.text = Copy("rc04.reef_listening.choice.approach", zh);
                approachButton.gameObject.SetActive(true);
                approachButton.interactable = !requesting;
                return !requesting ? approachButton : null;
            }

            int round = session.CompletedListeningRounds + 1;
            string prompt;
            switch (round)
            {
                case 1:
                    prompt = Copy("rc04.reef_listening.round.first", zh);
                    break;
                case 2:
                    prompt = Copy("rc04.reef_listening.round.second", zh);
                    break;
                default:
                    prompt = Copy("rc04.reef_listening.round.third", zh);
                    break;
            }
            string correction = lastPickedMimic
                ? Copy("rc04.reef_listening.correction", zh)
                : "";
            body.text = correction + prompt;
            slowEchoLabel.text = Copy("rc04.reef_listening.choice.slow", zh);
            fastEchoLabel.text = Copy("rc04.reef_listening.choice.fast", zh);
            slowEchoButton.gameObject.SetActive(true);
            fastEchoButton.gameObject.SetActive(true);
            slowEchoButton.interactable = true;
            fastEchoButton.interactable = true;
            return slowEchoButton;
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                choice = pager.NextButton;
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
