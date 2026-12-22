using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Optional M02 approval interaction. Emits a final observed outcome; the
    /// host must persist any successful stamp before considering it delivered.
    ///
    /// With onLocation the review plays at Han Qiao's door in the dark front
    /// hall: no paper card, a dialogue box along the bottom and the request
    /// and stamp in a column on the right, clear of the player.
    /// </summary>
    public sealed class M02MissingReturnView : IDisposable
    {
        private readonly M02MissingReturnReview review;
        private readonly GameObject canvasObject;
        private readonly RectTransform authoredView;
        private readonly RectTransform backdrop;
        private readonly RectTransform paper;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image documentIcon;
        private readonly Text heading;
        private readonly Text narrative;
        private readonly Button requestButton;
        private readonly Text requestText;
        private readonly Button stampButton;
        private readonly Text stampText;
        private readonly Button leaveButton;
        private readonly Text leaveText;
        // On location only: the dark frame behind the portrait (shown only
        // while the portrait has a sprite) and the request/stamp column.
        private readonly Image dialogueBox;
        private readonly RectTransform dialogueBoxFill;
        private readonly Image portraitFrame;
        private readonly Image choicePanel;
        private readonly Image choicePanelFill;
        private Action<M02MissingReturnOutcome> finished;
        private const int OnLocationTextSize = 17;
        private const int OnLocationPortraitTextSize = 24;
        private const float NarrowPortraitAspect = 0.60f;
        private const float ShortPortraitMinAspect = 0.50f;
        private const float PhonePrimaryControlHeight = 136f;
        private const float ShortPortraitChoiceWidth = 840f;
        private const float ShortPortraitChoiceSpacing = 16f;
        private const float ShortPortraitChoicePadding = 14f;
        private const float ShortPortraitChoiceBottom = -58f;
        private int onLocationBodySize = OnLocationTextSize;
        private bool disposed;
        private bool delivered;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool onLocationShortPortrait;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;

        /// <summary>True when the review plays in the front hall instead of a paper card.</summary>
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public RpgDialoguePager Pager => pager;
        public bool OnLocation { get; }

        public M02MissingReturnReview Review => review;
        public RectTransform AuthoredPanel => authoredView;
        public Text HeadingText => heading;
        public Text Narrative => narrative;
        public Image DocumentIcon => documentIcon;
        public Button RequestButton => requestButton;
        public Button StampButton => stampButton;
        public Button LeaveButton => leaveButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M02MissingReturnView(Transform parent, M01PensionChoice priorChoice,
            M02BridgeEvidence recordedEvidence, bool assistanceAccepted,
            Action<M02MissingReturnOutcome> finished, bool onLocation = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (finished == null)
                throw new ArgumentNullException(nameof(finished));

            review = new M02MissingReturnReview(priorChoice, recordedEvidence,
                assistanceAccepted);
            review.Begin();
            this.finished = finished;
            artManifest = RpgPixelArtManifest.LoadDefault();
            OnLocation = onLocation;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M02 missing-return canvas", 124, out authoredView,
                new Color(0.04f, 0.06f, 0.08f, 0.98f));
            backdrop = canvasObject.transform.Find(
                "M02 missing-return canvas backdrop") as RectTransform;
            paper = authoredView.Find(
                "M02 missing-return canvas paper") as RectTransform;
            if (onLocation)
            {
                // Han Qiao's lit door stays on screen: a dialogue box along
                // the bottom, the request and the stamp in a column on the
                // right, clear of the player framed above the box.
                RpgUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                dialogueBox = RpgUiTheme.CreateBorderedPanel(authoredView, "M02 missing-return dialogue box",
                    RpgUiTheme.DialogueBoxPosition, RpgUiTheme.DialogueBoxSize);
                dialogueBoxFill = dialogueBox.transform.Find(
                    "M02 missing-return dialogue box fill") as RectTransform;
                portraitFrame = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M02 missing-return portrait frame", RpgUiTheme.DialoguePortraitPosition,
                    RpgUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    RpgUiTheme.DialoguePortraitColor);
                RpgUiTheme.CreateBorderedPanel(authoredView, "M02 missing-return nameplate",
                    RpgUiTheme.NameplatePosition, RpgUiTheme.NameplateSize);
                choicePanel = RpgUiTheme.CreateBorderedPanel(authoredView,
                    "M02 missing-return choice panel",
                    RpgUiTheme.ChoiceColumnPosition(2), RpgUiTheme.ChoiceColumnSize(2));
                // The backing is separate from the held choice buttons.
                var choiceBacking = choicePanel.gameObject.AddComponent<CanvasGroup>();
                choiceBacking.blocksRaycasts = false;
                choiceBacking.interactable = false;
                Transform fill = choicePanel.transform.Find("M02 missing-return choice panel fill");
                choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
                documentIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 document icon",
                    RpgUiTheme.DialoguePortraitPosition, RpgUiTheme.DialoguePortraitSize,
                    ResolveDocumentSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 17,
                    RpgUiTheme.NameplatePosition,
                    RpgUiTheme.NameplateSize - new Vector2(16f, 2f),
                    RpgUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                narrative = RpgUiTheme.CreateLabel(authoredView, OnLocationTextSize,
                    RpgUiTheme.DialogueTextPosition, RpgUiTheme.DialogueTextSize,
                    RpgUiTheme.DefaultPaperColor);
                narrative.alignment = TextAnchor.UpperLeft;
                narrative.resizeTextMinSize = OnLocationMinTextSize;
                requestButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 ask for review", RpgUiTheme.ChoicePosition(0, 2),
                    RpgUiTheme.ChoiceSize, 16, out requestText);
                requestButton.onClick.AddListener(Ask);
                stampButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 stamp approved review", RpgUiTheme.ChoicePosition(1, 2),
                    RpgUiTheme.ChoiceSize, 16, out stampText);
                stampButton.onClick.AddListener(Stamp);
                leaveButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 return to harbor", RpgUiTheme.DialogueAdvancePosition,
                    RpgUiTheme.DialogueAdvanceSize, 16, out leaveText);
                leaveButton.onClick.AddListener(Leave);
            }
            else
            {
                documentIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 document icon",
                    new Vector2(-346f, 64f), new Vector2(112f, 112f),
                    ResolveDocumentSprite());
                heading = RpgUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 210f), new Vector2(835f, 50f));
                narrative = RpgUiTheme.CreateLabel(authoredView, 20,
                    new Vector2(72f, 52f), new Vector2(678f, 225f));
                narrative.alignment = TextAnchor.MiddleLeft;
                requestButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 ask for review", new Vector2(0f, -90f),
                    new Vector2(790f, 49f), 17, out requestText);
                requestButton.onClick.AddListener(Ask);
                stampButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 stamp approved review", new Vector2(0f, -150f),
                    new Vector2(790f, 49f), 17, out stampText);
                stampButton.onClick.AddListener(Stamp);
                leaveButton = RpgUiTheme.CreateButton(authoredView,
                    "M02 return to harbor", new Vector2(0f, -211f),
                    new Vector2(420f, 49f), 17, out leaveText);
                leaveButton.onClick.AddListener(Leave);
            }
            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (RpgDialoguePager).
            if (OnLocation)
            {
                pager = RpgDialoguePager.AttachScene(narrative, heading, null, () =>
                {
                    if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    {
                        if (pager != null && !pager.IsReading)
                            completedPassageKey = CurrentPassageKey();
                        Refresh();
                    }
                }, "Han Qiao", "韩峤");
                // Each spoken line gets its own page, so the nameplate turns
                // to Han Qiao while he speaks.
                pager.SpeakerPages = true;
                pager.ReserveNextControlFooter = true;
                ApplyOnLocationNextControlLayout(
                    onLocationBodySize == OnLocationPortraitTextSize, onLocationShortPortrait);
                pager.HoldChoices(requestButton, stampButton);
            }
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!disposed && OnLocation)
                RpgUiTheme.RestoreDarkBackdrop(canvasObject);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authoredView, aspect);
            bool portrait = aspect <= NarrowPortraitAspect;
            bool shortPortrait = portrait && aspect >= ShortPortraitMinAspect;
            if (OnLocation)
            {
                int bodySize = portrait ? OnLocationPortraitTextSize : OnLocationTextSize;
                if (bodySize == onLocationBodySize && shortPortrait == onLocationShortPortrait)
                    return;
                string passageKey = CurrentPassageKey();
                bool sameRenderedPassage = lastPagerPassageKey != null &&
                    string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
                bool wasFinishedBeforeLayout = sameRenderedPassage &&
                    pager != null &&
                    (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                     (!pager.IsReading && pager.PageIndex > 0));

                onLocationBodySize = bodySize;
                onLocationShortPortrait = shortPortrait;
                narrative.fontSize = narrative.resizeTextMaxSize = bodySize;
                ApplyOnLocationChrome(shortPortrait);
                ApplyOnLocationNextControlLayout(portrait, shortPortrait);
                if (pager != null)
                {
                    if (sameRenderedPassage)
                    {
                        SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    }
                    else
                    {
                        pager.Sync();
                    }
                    LayoutRequestColumn();
                    if (!delivered)
                        KeepFocus();
                }
                return;
            }

            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, shortPortrait ? 1660f : portrait ? 1840f : 530f);
            authoredView.sizeDelta = new Vector2(960f, shortPortrait ? 1640f : portrait ? 1800f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, shortPortrait ? 1600f : portrait ? 1760f : 515f);

            if (documentIcon != null)
                SetRect(documentIcon.rectTransform,
                    portrait ? -344f : -346f, shortPortrait ? 690f : portrait ? 770f : 64f,
                    portrait ? 120f : 112f, portrait ? 120f : 112f);

            SetRect(heading.rectTransform,
                portrait ? 72f : 0f, shortPortrait ? 690f : portrait ? 770f : 210f,
                portrait ? 680f : 835f, portrait ? 100f : 50f);
            SetType(heading, portrait ? 32 : 25, !portrait);

            SetRect(narrative.rectTransform,
                portrait ? 0f : 72f, shortPortrait ? 190f : portrait ? 210f : 52f,
                portrait ? 840f : 678f, shortPortrait ? 840f : portrait ? 940f : 225f);
            narrative.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            SetType(narrative, portrait ? 26 : 20, !portrait);

            SetRect((RectTransform)requestButton.transform,
                0f, shortPortrait ? -340f : portrait ? -450f : -90f,
                portrait ? 840f : 790f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 49f);
            SetType(requestText, portrait ? 28 : 17, !portrait);

            SetRect((RectTransform)stampButton.transform,
                0f, shortPortrait ? -496f : portrait ? -574f : -150f,
                portrait ? 840f : 790f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 49f);
            SetType(stampText, portrait ? 28 : 17, !portrait);

            SetRect((RectTransform)leaveButton.transform,
                0f, shortPortrait ? -652f : portrait ? -708f : -211f,
                portrait ? 840f : 420f, shortPortrait ? PhonePrimaryControlHeight : portrait ? 104f : 49f);
            SetType(leaveText, portrait ? 30 : 17, !portrait);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void ApplyOnLocationChrome(bool shortPortrait)
        {
            if (dialogueBox != null)
            {
                Vector2 fillSize = shortPortrait ? new Vector2(900f, 326f) : RpgUiTheme.DialogueBoxSize;
                Vector2 boxPos = shortPortrait ? new Vector2(0f, -233f) : RpgUiTheme.DialogueBoxPosition;
                Vector2 borderPad = new Vector2(2f * RpgUiTheme.DialogueBorderWidth,
                    2f * RpgUiTheme.DialogueBorderWidth);
                SetRect(dialogueBox.rectTransform, boxPos.x, boxPos.y,
                    fillSize.x + borderPad.x, fillSize.y + borderPad.y);
                if (dialogueBoxFill != null)
                    dialogueBoxFill.sizeDelta = fillSize;
            }
            if (shortPortrait)
            {
                SetRect((RectTransform)leaveButton.transform,
                    0f, -296f, ShortPortraitChoiceWidth, PhonePrimaryControlHeight);
                SetType(leaveText, 30, false);
            }
            else
            {
                SetRect((RectTransform)leaveButton.transform,
                    RpgUiTheme.DialogueAdvancePosition.x, RpgUiTheme.DialogueAdvancePosition.y,
                    RpgUiTheme.DialogueAdvanceSize.x, RpgUiTheme.DialogueAdvanceSize.y);
                SetType(leaveText, 16, true);
            }
        }

        private void ApplyOnLocationNextControlLayout(bool portrait, bool shortPortrait)
        {
            if (pager == null || pager.NextButton == null)
                return;
            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = shortPortrait
                ? new Vector2(0.82f, 0.90f)
                : portrait
                    ? new Vector2(0.75f, 0.65f)
                    : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait
                    ? new Vector2(124f, 36f)
                    : new Vector2(64f, 26f);
            var nextLabel = pager.NextButton.GetComponentInChildren<Text>(true);
            if (nextLabel != null)
            {
                SetType(nextLabel, portrait ? (shortPortrait ? 30 : OnLocationPortraitTextSize) : 14, !portrait);
                nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            }
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{delivered}:{review.Stage}:{review.CanRequest}:{review.Requested}:{review.CanStamp}:{review.Approved}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool finishedCurrentPassage =
                samePassage &&
                (string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal) ||
                 (!pager.IsReading && pager.PageIndex > 0));
            if (finishedCurrentPassage)
                completedPassageKey = passageKey;
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || finishedCurrentPassage);
            pager.Sync();
            if (restoreFinishedPager && pager.IsReading)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                    pager.RevealPage();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        private void KeepFocus()
        {
            if (pager != null && pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
            {
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, pager.NextButton);
                return;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                requestButton.gameObject.activeInHierarchy ? requestButton :
                stampButton.gameObject.activeInHierarchy ? stampButton : leaveButton);
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (documentIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(documentIcon, ResolveDocumentSprite());
            if (portraitFrame != null)
                portraitFrame.gameObject.SetActive(documentIcon != null && documentIcon.gameObject.activeSelf);
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = narrative.font = requestText.font =
                stampText.font = leaveText.font = font;
            heading.text = RpgUiLocalization.Get("m02.missing_return.title");
            narrative.text = M02MissingReturnCopy.Description(review, chinese);
            requestText.text = RpgUiLocalization.Get("m02.missing_return.request");
            stampText.text = RpgUiLocalization.Get("m02.missing_return.stamp");
            leaveText.text = RpgUiLocalization.Get("m02.missing_return.leave");
            requestButton.gameObject.SetActive(!delivered &&
                review.CanRequest && !review.Requested);
            stampButton.gameObject.SetActive(!delivered && review.CanStamp);
            leaveButton.gameObject.SetActive(!delivered);
            if (OnLocation)
            {
                SyncPagerPreservingFinishedState(preserveFinishedPager: false);
                LayoutRequestColumn();
            }
            if (!delivered)
                KeepFocus();
        }

        // The column fits the steps on offer (request, then stamp) above the box.
        private void LayoutRequestColumn()
        {
            Button[] steps = { requestButton, stampButton };
            int rows = 0;
            foreach (Button step in steps)
                if (step.gameObject.activeSelf)
                    rows++;
            if (choicePanel != null)
            {
                // Hide the entire backing while the pager is holding the choices.
                // Alpha alone left an empty column visible in the captured GameView.
                choicePanel.gameObject.SetActive(rows > 0 && (pager == null || !pager.HasMorePages));
                if (rows > 0)
                {
                    Vector2 size = onLocationShortPortrait
                        ? new Vector2(ShortPortraitChoiceWidth + 2f * ShortPortraitChoicePadding,
                            rows * PhonePrimaryControlHeight + (rows - 1) * ShortPortraitChoiceSpacing +
                            2f * ShortPortraitChoicePadding)
                        : RpgUiTheme.ChoiceColumnSize(rows);
                    Vector2 position = onLocationShortPortrait
                        ? new Vector2(0f, ShortPortraitChoiceBottom + size.y * 0.5f)
                        : RpgUiTheme.ChoiceColumnPosition(rows);
                    choicePanel.rectTransform.sizeDelta = size + new Vector2(
                        2f * RpgUiTheme.DialogueBorderWidth, 2f * RpgUiTheme.DialogueBorderWidth);
                    choicePanel.rectTransform.anchoredPosition = position;
                    if (choicePanelFill != null)
                        choicePanelFill.rectTransform.sizeDelta = size;
                }
            }
            int row = 0;
            foreach (Button step in steps)
            {
                if (!step.gameObject.activeSelf)
                    continue;
                var rect = (RectTransform)step.transform;
                Text label = step == requestButton ? requestText : stampText;
                if (onLocationShortPortrait)
                {
                    float columnHeight = rows * PhonePrimaryControlHeight +
                        Mathf.Max(0, rows - 1) * ShortPortraitChoiceSpacing +
                        2f * ShortPortraitChoicePadding;
                    float top = ShortPortraitChoiceBottom + columnHeight;
                    float y = top - ShortPortraitChoicePadding - PhonePrimaryControlHeight * 0.5f -
                        row * (PhonePrimaryControlHeight + ShortPortraitChoiceSpacing);
                    SetRect(rect, 0f, y, ShortPortraitChoiceWidth, PhonePrimaryControlHeight);
                    SetType(label, 28, false);
                }
                else
                {
                    SetRect(rect, RpgUiTheme.ChoicePosition(row, rows).x,
                        RpgUiTheme.ChoicePosition(row, rows).y,
                        RpgUiTheme.ChoiceSize.x, RpgUiTheme.ChoiceSize.y);
                    SetType(label, 16, true);
                }
                row++;
            }
        }

        private Sprite ResolveDocumentSprite()
        {
            return RpgStoryArtResolver.ResolveM02DocumentSprite(
                review.Approved, artManifest);
        }

        private void Ask()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!review.CanRequest || review.Requested)
                return;
            review.Request();
            Refresh();
        }

        private void Stamp()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!review.CanStamp)
                return;
            review.Stamp();
            Refresh();
        }

        private void Leave()
        {
            if (disposed || delivered)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            // Lock against reentrant UGUI submits before persisting through the
            // host. A failed write must not consume the stamped outcome or
            // irrevocably close the review desk.
            delivered = true;
            Refresh();
            try
            {
                review.Leave(finished);
                finished = null;
            }
            catch
            {
                if (!disposed)
                {
                    delivered = false;
                    Refresh();
                }
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            finished = null;
            RpgUiLocalization.Changed -= Refresh;
            if (requestButton != null)
                requestButton.onClick.RemoveAllListeners();
            if (stampButton != null)
                stampButton.onClick.RemoveAllListeners();
            if (leaveButton != null)
                leaveButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authoredView == null || heading == null ||
                narrative == null || requestButton == null || requestText == null ||
                stampButton == null || stampText == null || leaveButton == null ||
                leaveText == null;
        }
    }
}
