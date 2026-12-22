using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bilingual UGUI panel for M04 roster reconciliation backed strictly by
    /// an existing M04RosterLedger and host-verified berth capacity. Cannot
    /// fabricate returnees, extra berths, or a parallel save authority.
    /// </summary>
    public sealed class M04RosterReconciliationView : IDisposable
    {
        private readonly M04RosterLedger ledger;
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authored;
        private readonly RectTransform paper;
        private readonly Image divider;
        private readonly Text heading;
        private readonly Image rosterIcon;
        private readonly Text summary;
        private readonly Text selectedDetails;
        private readonly Button prevButton;
        private readonly Text prevLabel;
        private readonly Button nextButton;
        private readonly Text nextLabel;
        private readonly Button confirmDockButton;
        private readonly Text confirmDockLabel;
        private readonly Button resolveRollButton;
        private readonly Text resolveRollLabel;
        private readonly Button bookButton;
        private readonly Text bookLabel;
        private readonly Button unbookButton;
        private readonly Text unbookLabel;
        private readonly Button declineButton;
        private readonly Text declineLabel;
        private readonly Button finishButton;
        private readonly Text finishLabel;
        private readonly Button backButton;
        private readonly Text backLabel;
        private readonly Action<M04RosterLedger> onFinished;
        private readonly Action onBack;
        private int verifiedBerths;
        private int selectedIndex;
        private const float PhonePrimaryControlHeight = 136f;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool delivered;
        private bool navigatingBack;
        private bool disposed;

        public M04RosterLedger Ledger => ledger;
        public int VerifiedBerths => verifiedBerths;
        public int SelectedIndex => selectedIndex;
        public RectTransform AuthoredPanel => authored;
        public Text Heading => heading;
        public Image RosterIcon => rosterIcon;
        public Text Summary => summary;
        public Text SelectedDetails => selectedDetails;
        public Button PrevButton => prevButton;
        public Button NextButton => nextButton;
        public Button ConfirmDockButton => confirmDockButton;
        public Button ResolveRollButton => resolveRollButton;
        public Button BookButton => bookButton;
        public Button UnbookButton => unbookButton;
        public Button DeclineButton => declineButton;
        public Button FinishButton => finishButton;
        public Button BackButton => backButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04RosterReconciliationView(
            Transform parent,
            M04RosterLedger ledger,
            int verifiedBerths,
            Action<M04RosterLedger> onFinished,
            Action onBack)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (verifiedBerths < 0) throw new ArgumentOutOfRangeException(nameof(verifiedBerths));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            this.onBack = onBack ?? throw new ArgumentNullException(nameof(onBack));
            this.ledger = ledger;
            this.verifiedBerths = verifiedBerths;

            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M04 roster reconciliation canvas", 130, out authored,
                paperColor: RpgUiTheme.DialogueBoxColor);
            backdrop = canvasObject.transform.Find(
                "M04 roster reconciliation canvas backdrop") as RectTransform;
            paper = authored.Find(
                "M04 roster reconciliation canvas paper") as RectTransform;

            divider = RpgUiTheme.CreatePanel(authored, "M04 roster divider",
                new Vector2(760f, 2f), RpgUiTheme.DialogueBorderColor);
            divider.rectTransform.anchoredPosition = new Vector2(0f, 190f);
            heading = RpgUiTheme.CreateLabel(authored, 23, new Vector2(0f, 215f),
                new Vector2(840f, 42f), RpgUiTheme.NameplateTextColor);
            rosterIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authored, "M04 roster status icon",
                new Vector2(-382f, 108f), new Vector2(68f, 68f), null);
            summary = RpgUiTheme.CreateLabel(authored, 17, new Vector2(44f, 150f), new Vector2(752f, 72f),
                RpgUiTheme.DefaultPaperColor);
            summary.alignment = TextAnchor.UpperLeft;
            selectedDetails = RpgUiTheme.CreateLabel(authored, 18, new Vector2(44f, 52f), new Vector2(752f, 108f),
                RpgUiTheme.DefaultPaperColor);
            selectedDetails.alignment = TextAnchor.UpperLeft;

            prevButton = RpgUiTheme.CreateButton(authored, "M04 roster prev",
                new Vector2(-290f, -38f), new Vector2(240f, 38f), 16, out prevLabel);
            nextButton = RpgUiTheme.CreateButton(authored, "M04 roster next",
                new Vector2(290f, -38f), new Vector2(240f, 38f), 16, out nextLabel);

            confirmDockButton = RpgUiTheme.CreateButton(authored, "M04 roster confirm dock",
                new Vector2(-280f, -92f), new Vector2(260f, 40f), 16, out confirmDockLabel);
            resolveRollButton = RpgUiTheme.CreateButton(authored, "M04 roster resolve roll",
                new Vector2(0f, -92f), new Vector2(260f, 40f), 16, out resolveRollLabel);
            declineButton = RpgUiTheme.CreateButton(authored, "M04 roster decline",
                new Vector2(280f, -92f), new Vector2(260f, 40f), 16, out declineLabel);

            bookButton = RpgUiTheme.CreateButton(authored, "M04 roster book",
                new Vector2(-210f, -146f), new Vector2(340f, 40f), 16, out bookLabel);
            unbookButton = RpgUiTheme.CreateButton(authored, "M04 roster unbook",
                new Vector2(210f, -146f), new Vector2(340f, 40f), 16, out unbookLabel);

            finishButton = RpgUiTheme.CreateButton(authored, "M04 roster finish",
                new Vector2(-210f, -206f), new Vector2(340f, 44f), 16, out finishLabel);
            backButton = RpgUiTheme.CreateButton(authored, "M04 roster back",
                new Vector2(210f, -206f), new Vector2(340f, 44f), 16, out backLabel);

            prevButton.onClick.AddListener(() => StepSelection(-1));
            nextButton.onClick.AddListener(() => StepSelection(1));
            confirmDockButton.onClick.AddListener(ConfirmSelectedAtDock);
            resolveRollButton.onClick.AddListener(ResolveSelectedRollCorrection);
            bookButton.onClick.AddListener(BookSelected);
            unbookButton.onClick.AddListener(UnbookSelected);
            declineButton.onClick.AddListener(DeclineSelected);
            finishButton.onClick.AddListener(Finish);
            backButton.onClick.AddListener(GoBack);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void SetVerifiedBerths(int updatedBerths)
        {
            if (disposed || IsDestroyedExternally())
                throw new ObjectDisposedException(nameof(M04RosterReconciliationView));
            // A host callback leaving this panel must not mutate a stale
            // capacity while the navigation lock is active.
            if (delivered || navigatingBack)
                throw new InvalidOperationException("Roster reconciliation is finished or navigating away.");
            if (updatedBerths < 0) throw new ArgumentOutOfRangeException(nameof(updatedBerths));
            verifiedBerths = updatedBerths;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authored, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f,
                    shortPortrait ? 1680f : portrait ? 1520f : 530f);
            authored.sizeDelta = new Vector2(960f,
                shortPortrait ? 1640f : portrait ? 1480f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f,
                    shortPortrait ? 1600f : portrait ? 1440f : 515f);

            if (divider != null)
                SetRect(divider.rectTransform, 0f,
                    shortPortrait ? 674f : portrait ? 572f : 190f,
                    portrait ? 840f : 760f, 2f);

            SetRect(heading.rectTransform, portrait ? 62f : 0f,
                shortPortrait ? 732f : portrait ? 636f : 215f,
                portrait ? 716f : 840f, portrait ? 96f : 42f);
            SetType(heading, portrait ? 32 : 23);

            if (rosterIcon != null)
                SetRect(rosterIcon.rectTransform, portrait ? -364f : -382f,
                    shortPortrait ? 732f : portrait ? 636f : 108f,
                    portrait ? 96f : 68f, portrait ? 96f : 68f);

            SetRect(summary.rectTransform, portrait ? 0f : 44f,
                shortPortrait ? 556f : portrait ? 452f : 150f,
                portrait ? 840f : 752f,
                shortPortrait ? 216f : portrait ? 212f : 72f);
            SetType(summary, portrait ? 27 : 17);

            SetRect(selectedDetails.rectTransform, portrait ? 0f : 44f,
                shortPortrait ? 304f : portrait ? 200f : 52f,
                portrait ? 840f : 752f,
                shortPortrait ? 260f : portrait ? 256f : 108f);
            SetType(selectedDetails, portrait ? 27 : 18);

            SetRect((RectTransform)prevButton.transform, portrait ? -216f : -290f,
                shortPortrait ? 88f : portrait ? 6f : -38f,
                portrait ? 408f : 240f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 38f);
            SetType(prevLabel, portrait ? 27 : 16);

            SetRect((RectTransform)nextButton.transform, portrait ? 216f : 290f,
                shortPortrait ? 88f : portrait ? 6f : -38f,
                portrait ? 408f : 240f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 38f);
            SetType(nextLabel, portrait ? 27 : 16);

            SetRect((RectTransform)confirmDockButton.transform,
                shortPortrait ? -216f : portrait ? 0f : -280f,
                shortPortrait ? -62f : portrait ? -94f : -92f,
                shortPortrait ? 408f : portrait ? 840f : 260f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 40f);
            SetType(confirmDockLabel, portrait ? 27 : 16);

            SetRect((RectTransform)resolveRollButton.transform,
                shortPortrait ? 216f : 0f,
                shortPortrait ? -62f : portrait ? -194f : -92f,
                shortPortrait ? 408f : portrait ? 840f : 260f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 40f);
            SetType(resolveRollLabel, portrait ? 27 : 16);

            SetRect((RectTransform)bookButton.transform, portrait ? -216f : -210f,
                shortPortrait ? -212f : portrait ? -294f : -146f,
                portrait ? 408f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 40f);
            SetType(bookLabel, portrait ? 27 : 16);

            SetRect((RectTransform)unbookButton.transform, portrait ? 216f : 210f,
                shortPortrait ? -212f : portrait ? -294f : -146f,
                portrait ? 408f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 40f);
            SetType(unbookLabel, portrait ? 27 : 16);

            SetRect((RectTransform)declineButton.transform, portrait ? 0f : 280f,
                shortPortrait ? -362f : portrait ? -394f : -92f,
                portrait ? 840f : 260f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 40f);
            SetType(declineLabel, portrait ? 27 : 16);

            SetRect((RectTransform)finishButton.transform, portrait ? 0f : -210f,
                shortPortrait ? -516f : portrait ? -514f : -206f,
                portrait ? 840f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 88f : 44f);
            SetType(finishLabel, portrait ? 28 : 16);

            SetRect((RectTransform)backButton.transform, portrait ? 0f : 210f,
                shortPortrait ? -666f : portrait ? -618f : -206f,
                portrait ? 840f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 88f : 44f);
            SetType(backLabel, portrait ? 28 : 16);
        }

        private static void SetRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private static void SetType(Text label, int size)
        {
            label.resizeTextForBestFit = false;
            label.fontSize = size;
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = summary.font = selectedDetails.font = font;
            prevLabel.font = nextLabel.font = confirmDockLabel.font = resolveRollLabel.font = font;
            bookLabel.font = unbookLabel.font = declineLabel.font = finishLabel.font = backLabel.font = font;

            M04RosterEntry[] entries = ledger.Snapshot();
            if (entries.Length == 0)
                selectedIndex = 0;
            else if (selectedIndex < 0 || selectedIndex >= entries.Length)
                selectedIndex = Math.Max(0, Math.Min(selectedIndex, entries.Length - 1));

            M04RosterEntry current = entries.Length > 0 ? entries[selectedIndex] : null;
            heading.text = RpgUiLocalization.Get("m04.roster.title");
            summary.text = M04RosterReconciliationCopy.DescribeSummary(ledger, verifiedBerths, zh);
            selectedDetails.text = M04RosterReconciliationCopy.DescribeEntry(
                current, selectedIndex, entries.Length, zh);
            UpdateRosterIcon(current);

            prevLabel.text = RpgUiLocalization.Get("m04.roster.action.previous");
            nextLabel.text = RpgUiLocalization.Get("m04.roster.action.next");
            confirmDockLabel.text = RpgUiLocalization.Get("m04.roster.action.confirm_dock");
            resolveRollLabel.text = RpgUiLocalization.Get("m04.roster.action.resolve_roll");
            bookLabel.text = RpgUiLocalization.Get("m04.roster.action.book");
            unbookLabel.text = current != null &&
                current.Status == M04RosterStatus.DeclinedVoyage
                ? RpgUiLocalization.Get("m04.roster.action.reconsider")
                : RpgUiLocalization.Get("m04.roster.action.unbook");
            declineLabel.text = RpgUiLocalization.Get("m04.roster.action.decline");
            finishLabel.text = RpgUiLocalization.Get("m04.roster.action.finish");
            backLabel.text = RpgUiLocalization.Get("m04.roster.action.back");

            bool active = !delivered && !navigatingBack;
            prevButton.interactable = active && entries.Length > 1;
            nextButton.interactable = active && entries.Length > 1;
            confirmDockButton.interactable = active && current != null &&
                (current.Status == M04RosterStatus.ListedDead ||
                current.Status == M04RosterStatus.RansomedUnconfirmed);
            resolveRollButton.interactable = active && current != null &&
                current.RequiresRollCorrection;
            bookButton.interactable = active && current != null &&
                current.Status == M04RosterStatus.ConfirmedAtDock &&
                !current.RequiresRollCorrection &&
                ledger.BookedCount < verifiedBerths;
            unbookButton.interactable = active && current != null &&
                (current.Status == M04RosterStatus.BookedForVoyage ||
                current.Status == M04RosterStatus.DeclinedVoyage);
            declineButton.interactable = active && current != null &&
                (current.Status == M04RosterStatus.ConfirmedAtDock ||
                current.Status == M04RosterStatus.BookedForVoyage);
            finishButton.interactable = active && ledger.UnresolvedDiscrepancyCount == 0 &&
                ledger.BookedCount <= verifiedBerths;
            backButton.interactable = active;

            if (active && Application.isPlaying)
                RestoreRosterFocus(EventSystem.current);
        }

        private void RestoreRosterFocus(EventSystem system)
        {
            if (system == null || system.alreadySelecting)
                return;

            GameObject selected = system.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy &&
                selected.transform.IsChildOf(authored))
            {
                Button button = selected.GetComponent<Button>();
                if (button != null && button.IsActive() && button.IsInteractable())
                    return;
            }

            // A capacity reduction may disable Finish while the player is
            // focused on it. Prefer the actual repair, not leaving the ledger.
            bool overbooked = ledger.BookedCount > verifiedBerths;
            Button preferred = overbooked && unbookButton.interactable &&
                CurrentEntry()?.Status == M04RosterStatus.BookedForVoyage ? unbookButton
                : resolveRollButton.interactable ? resolveRollButton
                : confirmDockButton.interactable ? confirmDockButton
                : bookButton.interactable ? bookButton
                : finishButton.interactable ? finishButton
                : nextButton.interactable ? nextButton
                : backButton;
            system.SetSelectedGameObject(preferred.gameObject);
        }

        private void UpdateRosterIcon(M04RosterEntry current)
        {
            if (rosterIcon == null)
                return;
            Sprite sprite;
            if (current == null)
                sprite = RpgStoryArtResolver.ResolveM02LedgerSprite();
            else if (current.RequiresRollCorrection || ledger.BookedCount > verifiedBerths)
                sprite = RpgStoryArtResolver.ResolveM07PassSprite(stamped: false);
            else if (current.Status == M04RosterStatus.BookedForVoyage)
                sprite = RpgStoryArtResolver.ResolveM07PassSprite(stamped: true);
            else if (current.Status == M04RosterStatus.ConfirmedAtDock)
                sprite = RpgStoryArtResolver.ResolveM02DocumentSprite(sealedDocument: true);
            else
                sprite = RpgStoryArtResolver.ResolveM02LedgerSprite();
            RpgStoryArtResolver.ApplyPixelSprite(rosterIcon, sprite);
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null ||
                authored == null ||
                heading == null ||
                summary == null ||
                selectedDetails == null ||
                prevButton == null ||
                prevLabel == null ||
                nextButton == null ||
                nextLabel == null ||
                confirmDockButton == null ||
                confirmDockLabel == null ||
                resolveRollButton == null ||
                resolveRollLabel == null ||
                bookButton == null ||
                bookLabel == null ||
                unbookButton == null ||
                unbookLabel == null ||
                declineButton == null ||
                declineLabel == null ||
                finishButton == null ||
                finishLabel == null ||
                backButton == null ||
                backLabel == null;
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private M04RosterEntry CurrentEntry()
        {
            M04RosterEntry[] entries = ledger.Snapshot();
            if (entries.Length == 0 || selectedIndex < 0 || selectedIndex >= entries.Length)
                return null;
            return entries[selectedIndex];
        }

        private void StepSelection(int delta)
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry[] entries = ledger.Snapshot();
            if (entries.Length <= 1) return;
            selectedIndex = (selectedIndex + delta + entries.Length) % entries.Length;
            Refresh();
        }

        private void ConfirmSelectedAtDock()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry current = CurrentEntry();
            if (current == null ||
                (current.Status != M04RosterStatus.ListedDead &&
                current.Status != M04RosterStatus.RansomedUnconfirmed))
                return;
            ledger.MarkConfirmedAtDock(current.EntryId);
            Refresh();
        }

        private void ResolveSelectedRollCorrection()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry current = CurrentEntry();
            if (current == null || !current.RequiresRollCorrection)
                return;
            ledger.ResolveRollCorrection(current.EntryId);
            Refresh();
        }

        private void BookSelected()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry current = CurrentEntry();
            if (current == null || current.RequiresRollCorrection ||
                !ledger.TryBookForVoyage(current.EntryId, verifiedBerths))
                return;
            Refresh();
        }

        private void UnbookSelected()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry current = CurrentEntry();
            if (current == null) return;
            if (current.Status == M04RosterStatus.DeclinedVoyage)
                ledger.ReconsiderDeclinedVoyage(current.EntryId);
            else if (current.Status == M04RosterStatus.BookedForVoyage)
                ledger.UnbookFromVoyage(current.EntryId);
            else
                return;
            Refresh();
        }

        private void DeclineSelected()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            M04RosterEntry current = CurrentEntry();
            if (current == null ||
                (current.Status != M04RosterStatus.ConfirmedAtDock &&
                current.Status != M04RosterStatus.BookedForVoyage))
                return;
            ledger.MarkDeclinedVoyage(current.EntryId);
            Refresh();
        }

        private void Finish()
        {
            // Direct Button.onClick.Invoke calls must not bypass the visible
            // guards: a revised host capacity may leave old bookings overfull.
            if (disposed || delivered || navigatingBack || IsDestroyedExternally() ||
                ledger.UnresolvedDiscrepancyCount != 0 ||
                ledger.BookedCount > verifiedBerths)
                return;
            delivered = true;
            Refresh();
            try
            {
                onFinished(ledger);
            }
            catch
            {
                // A failed host write must not leave this panel permanently
                // delivered; the M04 roster record can be safely retried.
                if (!disposed)
                {
                    delivered = false;
                    Refresh();
                }
                throw;
            }
        }

        private void GoBack()
        {
            if (disposed || delivered || navigatingBack || IsDestroyedExternally()) return;
            // Disable every action before invoking the host transition. A
            // delayed or reentrant UI submit must not change this roster or
            // dispatch a second transition while leaving this panel.
            navigatingBack = true;
            Refresh();
            try
            {
                onBack();
            }
            catch
            {
                // If the host could not navigate, keep the same roster open
                // and interactive so the player can try returning again.
                if (!disposed)
                {
                    navigatingBack = false;
                    Refresh();
                }
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            if (prevButton != null) prevButton.onClick.RemoveAllListeners();
            if (nextButton != null) nextButton.onClick.RemoveAllListeners();
            if (confirmDockButton != null) confirmDockButton.onClick.RemoveAllListeners();
            if (resolveRollButton != null) resolveRollButton.onClick.RemoveAllListeners();
            if (bookButton != null) bookButton.onClick.RemoveAllListeners();
            if (unbookButton != null) unbookButton.onClick.RemoveAllListeners();
            if (declineButton != null) declineButton.onClick.RemoveAllListeners();
            if (finishButton != null) finishButton.onClick.RemoveAllListeners();
            if (backButton != null) backButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M04RosterReconciliationCopy
    {
        // M9: copy lives in tools/localization/strings/m04_roster.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string DescribeSummary(
            M04RosterLedger ledger, int verifiedBerths, bool chinese)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            var copy = new StringBuilder();
            // Booking or declining changes the next voyage, not the fact
            // that this returnee was confirmed in person at the dock.
            copy.AppendLine(string.Format(Copy("m04.roster.summary.counts", chinese),
                ledger.TotalEntries, ledger.TotalConfirmedAtDockCount, ledger.ConfirmedAtDockCount,
                ledger.BookedCount, verifiedBerths));
            copy.Append(string.Format(Copy("m04.roster.summary.pending", chinese),
                ledger.DeclinedCount, ledger.UnresolvedDiscrepancyCount));
            if (ledger.BookedCount > verifiedBerths)
            {
                int excess = ledger.BookedCount - verifiedBerths;
                copy.AppendLine();
                copy.Append(string.Format(Copy(excess == 1
                    ? "m04.roster.summary.overbooked.one"
                    : "m04.roster.summary.overbooked.many", chinese), excess));
            }
            return copy.ToString();
        }

        public static string DescribeEntry(
            M04RosterEntry entry, int index, int total, bool chinese)
        {
            if (entry == null || total <= 0)
                return Copy("m04.roster.entry.empty", chinese);

            var copy = new StringBuilder();
            copy.AppendLine(string.Format(Copy("m04.roster.entry.position", chinese),
                index + 1, total, entry.DisplayName));
            copy.AppendLine(string.Format(Copy("m04.roster.entry.status", chinese),
                StatusText(entry.Status, chinese)));
            if (entry.RequiresRollCorrection)
            {
                copy.Append(Copy("m04.roster.entry.discrepancy", chinese));
            }
            return copy.ToString();
        }

        public static string StatusText(M04RosterStatus status, bool chinese)
        {
            switch (status)
            {
                case M04RosterStatus.ListedDead:
                    return Copy("m04.roster.status.listed_dead", chinese);
                case M04RosterStatus.RansomedUnconfirmed:
                    return Copy("m04.roster.status.ransomed_unconfirmed", chinese);
                case M04RosterStatus.ConfirmedAtDock:
                    return Copy("m04.roster.status.confirmed_at_dock", chinese);
                case M04RosterStatus.DeclinedVoyage:
                    return Copy("m04.roster.status.declined_voyage", chinese);
                case M04RosterStatus.BookedForVoyage:
                    return Copy("m04.roster.status.booked_for_voyage", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(status));
            }
        }
    }
}
