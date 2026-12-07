using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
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
        private readonly Font latinFont;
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
        private readonly Image portraitFrame;
        private readonly Image choicePanel;
        private readonly Image choicePanelFill;
        private Action<M02MissingReturnOutcome> finished;
        private bool disposed;
        private bool delivered;

        /// <summary>Smallest body text size on location (best fit never goes below it).</summary>
        public const int OnLocationMinTextSize = 14;

        /// <summary>True when the review plays in the front hall instead of a paper card.</summary>
        private SoundwellDialoguePager pager;

        /// <summary>On location: reads the scene a page at a time (null on the card).</summary>
        public SoundwellDialoguePager Pager => pager;
        public bool OnLocation { get; }

        public M02MissingReturnReview Review => review;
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
            latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            artManifest = RpgPixelArtManifest.LoadDefault();
            OnLocation = onLocation;
            canvasObject = SoundwellUiTheme.CreateOverlayCanvas(
                parent, "M02 missing-return canvas", 124, out authoredView,
                new Color(0.04f, 0.06f, 0.08f, 0.98f));
            if (onLocation)
            {
                // Han Qiao's lit door stays on screen: a dialogue box along
                // the bottom, the request and the stamp in a column on the
                // right, clear of the player framed above the box.
                SoundwellUiTheme.ClearOverlayBackdrop(canvasObject, authoredView);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 missing-return dialogue box",
                    SoundwellUiTheme.DialogueBoxPosition, SoundwellUiTheme.DialogueBoxSize);
                portraitFrame = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M02 missing-return portrait frame", SoundwellUiTheme.DialoguePortraitPosition,
                    SoundwellUiTheme.DialoguePortraitSize + new Vector2(6f, 6f),
                    SoundwellUiTheme.DialoguePortraitColor);
                SoundwellUiTheme.CreateBorderedPanel(authoredView, "M02 missing-return nameplate",
                    SoundwellUiTheme.NameplatePosition, SoundwellUiTheme.NameplateSize);
                choicePanel = SoundwellUiTheme.CreateBorderedPanel(authoredView,
                    "M02 missing-return choice panel",
                    SoundwellUiTheme.ChoiceColumnPosition(2), SoundwellUiTheme.ChoiceColumnSize(2));
                // The backing is separate from the held choice buttons.
                var choiceBacking = choicePanel.gameObject.AddComponent<CanvasGroup>();
                choiceBacking.blocksRaycasts = false;
                choiceBacking.interactable = false;
                Transform fill = choicePanel.transform.Find("M02 missing-return choice panel fill");
                choicePanelFill = fill != null ? fill.GetComponent<Image>() : null;
                documentIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 document icon",
                    SoundwellUiTheme.DialoguePortraitPosition, SoundwellUiTheme.DialoguePortraitSize,
                    ResolveDocumentSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.NameplatePosition,
                    SoundwellUiTheme.NameplateSize - new Vector2(16f, 2f),
                    SoundwellUiTheme.NameplateTextColor);
                heading.alignment = TextAnchor.MiddleLeft;
                narrative = SoundwellUiTheme.CreateLabel(authoredView, 17,
                    SoundwellUiTheme.DialogueTextPosition, SoundwellUiTheme.DialogueTextSize,
                    SoundwellUiTheme.DefaultPaperColor);
                narrative.alignment = TextAnchor.UpperLeft;
                narrative.resizeTextMinSize = OnLocationMinTextSize;
                requestButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 ask for review", SoundwellUiTheme.ChoicePosition(0, 2),
                    SoundwellUiTheme.ChoiceSize, 16, out requestText);
                requestButton.onClick.AddListener(Ask);
                stampButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 stamp approved review", SoundwellUiTheme.ChoicePosition(1, 2),
                    SoundwellUiTheme.ChoiceSize, 16, out stampText);
                stampButton.onClick.AddListener(Stamp);
                leaveButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 return to harbor", SoundwellUiTheme.DialogueAdvancePosition,
                    SoundwellUiTheme.DialogueAdvanceSize, 16, out leaveText);
                leaveButton.onClick.AddListener(Leave);
            }
            else
            {
                documentIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                    authoredView, "M02 document icon",
                    new Vector2(-346f, 64f), new Vector2(112f, 112f),
                    ResolveDocumentSprite());
                heading = SoundwellUiTheme.CreateLabel(authoredView, 25,
                    new Vector2(0f, 210f), new Vector2(835f, 50f));
                narrative = SoundwellUiTheme.CreateLabel(authoredView, 20,
                    new Vector2(72f, 52f), new Vector2(678f, 225f));
                narrative.alignment = TextAnchor.MiddleLeft;
                requestButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 ask for review", new Vector2(0f, -90f),
                    new Vector2(790f, 49f), 17, out requestText);
                requestButton.onClick.AddListener(Ask);
                stampButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 stamp approved review", new Vector2(0f, -150f),
                    new Vector2(790f, 49f), 17, out stampText);
                stampButton.onClick.AddListener(Stamp);
                leaveButton = SoundwellUiTheme.CreateButton(authoredView,
                    "M02 return to harbor", new Vector2(0f, -211f),
                    new Vector2(420f, 49f), 17, out leaveText);
                leaveButton.onClick.AddListener(Leave);
            }
            LayoutForViewportAspect((float)Mathf.Max(Screen.width, 1) /
                Mathf.Max(Screen.height, 1));
            // On location the scene is read a page at a time at full size,
            // the nameplate following whoever speaks (SoundwellDialoguePager).
            if (OnLocation)
            {
                pager = SoundwellDialoguePager.AttachScene(narrative, heading, null, Refresh, "Han Qiao", "韩峤");
                // Each spoken line gets its own page, so the nameplate turns
                // to Han Qiao while he speaks.
                pager.SpeakerPages = true;
                pager.HoldChoices(requestButton, stampButton);
            }
            Refresh();
            SoundwellUiLocalization.Changed += Refresh;
        }

        internal void RestoreLostWorldBackdrop()
        {
            if (!disposed && OnLocation)
                SoundwellUiTheme.RestoreDarkBackdrop(canvasObject);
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
            SoundwellUiTheme.ApplyViewportAspectScale(authoredView, aspect);
        }

        public void Refresh()
        {
            if (disposed)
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
            bool chinese = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            Font font = SoundwellUiLocalization.PresentationFont(latinFont);
            heading.font = narrative.font = requestText.font =
                stampText.font = leaveText.font = font;
            heading.text = chinese ? "港务署前厅 · 亮着的灯" :
                "HARBOR OFFICE · THE LIT WINDOW";
            narrative.text = M02MissingReturnCopy.Description(review, chinese);
            requestText.text = chinese ? "“把我登记为失踪归还。”" : "\"Register me as missing-return.\"";
            stampText.text = chinese ? "看他批注、盖印" : "Watch him sign and stamp";
            leaveText.text = chinese ? "离开港务署" : "Leave the harbor office";
            requestButton.gameObject.SetActive(!delivered &&
                review.CanRequest && !review.Requested);
            stampButton.gameObject.SetActive(!delivered && review.CanStamp);
            leaveButton.gameObject.SetActive(!delivered);
            if (OnLocation)
            {
                pager?.Sync();
                LayoutRequestColumn();
            }
            if (!delivered)
                SoundwellInputAdapter.KeepDialogFocus(canvasObject.transform,
                    requestButton.gameObject.activeInHierarchy ? requestButton :
                    stampButton.gameObject.activeInHierarchy ? stampButton : leaveButton);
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
                choicePanel.gameObject.SetActive(rows > 0);
                // Earlier pages hide the held buttons; do not leave an empty opaque column.
                choicePanel.GetComponent<CanvasGroup>().alpha = pager != null && pager.HasMorePages ? 0f : 1f;
                if (rows > 0)
                {
                    Vector2 size = SoundwellUiTheme.ChoiceColumnSize(rows);
                    choicePanel.rectTransform.sizeDelta = size + new Vector2(
                        2f * SoundwellUiTheme.DialogueBorderWidth, 2f * SoundwellUiTheme.DialogueBorderWidth);
                    choicePanel.rectTransform.anchoredPosition = SoundwellUiTheme.ChoiceColumnPosition(rows);
                    if (choicePanelFill != null)
                        choicePanelFill.rectTransform.sizeDelta = size;
                }
            }
            int row = 0;
            foreach (Button step in steps)
                if (step.gameObject.activeSelf)
                    ((RectTransform)step.transform).anchoredPosition =
                        SoundwellUiTheme.ChoicePosition(row++, rows);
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
            SoundwellUiLocalization.Changed -= Refresh;
            if (requestButton != null)
                requestButton.onClick.RemoveAllListeners();
            if (stampButton != null)
                stampButton.onClick.RemoveAllListeners();
            if (leaveButton != null)
                leaveButton.onClick.RemoveAllListeners();
            SoundwellUiTheme.SafeDestroyCanvas(canvasObject);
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
