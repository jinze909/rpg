using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shows only resources actually verified by the voyage host. The screen
    /// cannot add a ship, a pilot, a tender, a landing contact or new berths.
    /// The host remains responsible for saving any successfully accepted plan.
    /// </summary>
    public sealed class M04DepartureReadinessView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authored;
        private readonly RectTransform paper;
        private readonly RectTransform divider;
        private readonly Text heading;
        private readonly Image statusIcon;
        private readonly Text details;
        private readonly Text confirmLabel;
        private readonly Button confirm;
        private readonly Button back;
        private readonly Text backLabel;
        private readonly Text nextLabel;
        private readonly Action<M04DepartureManifest> onConfirmed;
        private readonly Action onBack;
        private M04DepartureManifest manifest;
        private bool disposed;
        private bool delivered;
        private bool navigatingBack;
        private const float PhonePrimaryControlHeight = 136f;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public M04DepartureManifest Manifest => manifest;
        /// <summary>Reads a long voyage check a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public RectTransform AuthoredPanel => authored;
        public Text Heading => heading;
        public Image StatusIcon => statusIcon;
        public Text Details => details;
        public Button ConfirmButton => confirm;
        public Button BackButton => back;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04DepartureReadinessView(Transform parent, M04DepartureManifest initial,
            Action<M04DepartureManifest> onConfirmed, Action onBack)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            this.onConfirmed = onConfirmed ?? throw new ArgumentNullException(nameof(onConfirmed));
            this.onBack = onBack ?? throw new ArgumentNullException(nameof(onBack));
            manifest = initial;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M04 departure readiness canvas", 129, out authored,
                paperColor: RpgUiTheme.DialogueBoxColor);
            backdrop = canvasObject.transform.Find(
                "M04 departure readiness canvas backdrop") as RectTransform;
            paper = authored.Find(
                "M04 departure readiness canvas paper") as RectTransform;
            divider = RpgUiTheme.CreatePanel(authored, "M04 voyage check divider",
                new Vector2(760f, 2f), RpgUiTheme.DialogueBorderColor).rectTransform;
            divider.anchoredPosition = new Vector2(0f, 183f);
            heading = RpgUiTheme.CreateLabel(authored, 24,
                new Vector2(0f, 209f), new Vector2(820f, 46f), RpgUiTheme.NameplateTextColor);
            heading.alignment = TextAnchor.MiddleCenter;
            statusIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                authored, "M04 readiness status icon",
                new Vector2(-372f, 118f), new Vector2(76f, 76f), null);
            details = RpgUiTheme.CreateLabel(authored, 18,
                new Vector2(44f, 40f), new Vector2(742f, 277f), RpgUiTheme.DefaultPaperColor);
            details.alignment = TextAnchor.UpperLeft;
            confirm = RpgUiTheme.CreateButton(authored, "M04 confirm departure",
                new Vector2(-210f, -207f), new Vector2(340f, 46f), 18, out confirmLabel,
                new Color(0.22f, 0.22f, 0.20f), RpgUiTheme.NameplateTextColor);
            back = RpgUiTheme.CreateButton(authored, "M04 return to preparations",
                new Vector2(210f, -207f), new Vector2(340f, 46f), 18, out backLabel,
                new Color(0.22f, 0.22f, 0.20f), RpgUiTheme.DefaultPaperColor);
            ApplyButtonPalette(confirm);
            ApplyButtonPalette(back);
            confirm.onClick.AddListener(Confirm);
            back.onClick.AddListener(GoBack);
            // A long blocker list is read a page at a time at its authored
            // size instead of being shrunk to fit. This is a checklist, so
            // the confirm and back controls are not held back.
            details.resizeTextForBestFit = false;
            pager = RpgDialoguePager.Attach(details);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;
            pager.PageTurned += () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            };
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        private static void ApplyButtonPalette(Button button)
        {
            // Unlike other story buttons, this custom ColorBlock expects a
            // dark image base. CreateButton now uses a white base for generic
            // brass tinting; restore the readiness base before applying our tint.
            button.image.color = new Color(0.22f, 0.22f, 0.20f);
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.34f, 0.40f, 0.47f);
            colors.highlightedColor = colors.selectedColor = new Color(0.88f, 0.65f, 0.35f);
            colors.pressedColor = new Color(1f, 0.76f, 0.42f);
            colors.disabledColor = new Color(0.20f, 0.22f, 0.25f);
            colors.colorMultiplier = 2f;
            colors.fadeDuration = 0f;
            button.colors = colors;
            RpgUiTheme.ApplyButtonRestingTint(button);
        }

        public void SetConfirmedManifest(M04DepartureManifest updated)
        {
            if (!HasLiveUi()) throw new ObjectDisposedException(nameof(M04DepartureReadinessView));
            if (delivered || navigatingBack)
                throw new InvalidOperationException("The departure view is leaving or confirmed.");
            manifest = updated ?? throw new ArgumentNullException(nameof(updated));
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (!HasLiveUi()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(authored, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool preserveFinishedPager = lastPagerPassageKey != null &&
                pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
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

            if (statusIcon != null)
            {
                SetRect(statusIcon.rectTransform,
                    portrait ? -356f : -372f, shortPortrait ? 700f : portrait ? 620f : 118f,
                    portrait ? 112f : 76f, portrait ? 112f : 76f);
            }

            SetRect(heading.rectTransform,
                portrait ? 74f : 0f, shortPortrait ? 700f : portrait ? 620f : 209f,
                portrait ? 692f : 820f, portrait ? 96f : 46f);
            SetType(heading, portrait ? 34 : 24);

            if (divider != null)
                SetRect(divider, 0f, shortPortrait ? 624f : portrait ? 544f : 183f,
                    portrait ? 840f : 760f, 2f);

            SetRect(details.rectTransform,
                portrait ? 0f : 44f, shortPortrait ? 200f : portrait ? 120f : 40f,
                portrait ? 840f : 742f, portrait ? 780f : 277f);
            SetType(details, portrait ? 30 : 18);

            SetRect((RectTransform)confirm.transform,
                portrait ? 0f : -210f, shortPortrait ? -464f : portrait ? -430f : -207f,
                portrait ? 840f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 88f : 46f);
            SetType(confirmLabel, portrait ? 32 : 18);

            SetRect((RectTransform)back.transform,
                portrait ? 0f : 210f, shortPortrait ? -616f : portrait ? -544f : -207f,
                portrait ? 840f : 340f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 88f : 46f);
            SetType(backLabel, portrait ? 32 : 18);

            if (pager != null)
            {
                if (pager.NextButton != null)
                {
                    var nextRect = (RectTransform)pager.NextButton.transform;
                    nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                    nextRect.sizeDelta = shortPortrait ? new Vector2(200f, PhonePrimaryControlHeight) :
                        portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
                }
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
                }
                pager.ReserveNextControlFooter = portrait;
                pager.Sync();
                if (preserveFinishedPager)
                {
                    RestoreFinishedPager();
                    bool active = !delivered && !navigatingBack;
                    if (active)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                            ReadingFocus(confirm.interactable ? confirm : back));
                }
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

        public void Refresh()
        {
            if (!HasLiveUi() || restoringFinishedPager) return;
            string passageKey = CurrentPassageKey();
            bool preserveFinishedPager = pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = details.font = confirmLabel.font = backLabel.font = font;
            heading.text = RpgUiLocalization.Get("m04.departure.title");
            details.text = M04DepartureReadinessCopy.Describe(manifest, zh);
            if (pager != null)
            {
                pager.Sync();
                if (preserveFinishedPager)
                    RestoreFinishedPager();
                lastPagerPassageKey = passageKey;
            }
            confirmLabel.text = manifest.DepartureConfirmed
                ? RpgUiLocalization.Get("m04.departure.action.confirmed")
                : RpgUiLocalization.Get("m04.departure.action.confirm");
            backLabel.text = RpgUiLocalization.Get("m04.departure.action.back");
            bool ready = manifest.Check().Length == 0;
            UpdateStatusIcon(ready);
            bool active = !delivered && !navigatingBack;
            confirm.interactable = active && !manifest.DepartureConfirmed && ready;
            back.interactable = active;
            if (active)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                    ReadingFocus(confirm.interactable ? confirm : back));
        }

        private string CurrentPassageKey()
        {
            string blockers = string.Join(",", manifest.Check());
            return $"{manifest.Route}:{manifest.AvailableBerths}:{manifest.ReturneesToBook}:{manifest.DepartureConfirmed}:{manifest.ActualHull}:{manifest.ConfirmedPilot}:{manifest.AssignedCrew}:{manifest.ShallowTender}:{manifest.LandingReceiver}:{blockers}:{delivered}:{navigatingBack}";
        }

        private void RestoreFinishedPager()
        {
            if (pager == null || !pager.IsReading)
                return;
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

        // While more of the check waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private void UpdateStatusIcon(bool ready)
        {
            if (statusIcon == null)
                return;
            Sprite sprite = manifest.DepartureConfirmed
                ? RpgStoryArtResolver.ResolveM07PassSprite(stamped: true)
                : ready
                    ? RpgStoryArtResolver.ResolveM03TidalChartSprite(open: true)
                    : RpgStoryArtResolver.ResolveM07PassSprite(stamped: false);
            RpgStoryArtResolver.ApplyPixelSprite(statusIcon, sprite);
        }

        private void Confirm()
        {
            // Direct Button.onClick invocation bypasses interactable; lock the
            // whole panel before calling the host to reject reentrant submits.
            if (!HasLiveUi() || delivered || navigatingBack || manifest.DepartureConfirmed ||
                manifest.Check().Length != 0)
                return;
            delivered = true;
            Refresh();
            try
            {
                if (!manifest.ConfirmDeparture(onConfirmed) && !disposed)
                    delivered = false;
                // On successful host acknowledgment the manifest is now
                // confirmed. Show that state, not the stale "may confirm"
                // invitation left on screen before the callback.
                if (!disposed)
                    Refresh();
            }
            catch
            {
                // Interrupted Makinom writes are not a successful departure.
                // The manifest transaction has rolled its in-memory flag back.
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
            // Keep the whole panel inert while the host transitions away:
            // direct UGUI onClick invokes must not confirm a departure or
            // dispatch duplicate Back requests during navigation.
            if (!HasLiveUi() || delivered || navigatingBack) return;
            navigatingBack = true;
            Refresh();
            try
            {
                onBack();
            }
            catch
            {
                // If the host could not leave preparations, let the player
                // retry without creating a second voyage confirmation.
                if (!disposed)
                {
                    navigatingBack = false;
                    Refresh();
                }
                throw;
            }
        }

        // Scene teardown may destroy the entire canvas or one of its Text/
        // Button children without first calling Dispose on this managed view.
        // Reject stale UGUI callbacks before they can commit a voyage.
        private bool HasLiveUi()
        {
            if (disposed)
                return false;
            if (!CanvasDestroyed())
                return true;

            Dispose();
            return false;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || authored == null || heading == null ||
                details == null || confirmLabel == null || confirm == null ||
                back == null || backLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            if (confirm != null) confirm.onClick.RemoveAllListeners();
            if (back != null) back.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M04DepartureReadinessCopy
    {
        // M9: copy lives in tools/localization/strings/m04_departure_readiness.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        // Qi Que sails only on her own boat (her merchant route, or the
        // civilian half of a mixed one), matching the M04-to-M05 crossing.
        internal static bool QiQueAboard(M03VoyageChoice route) =>
            route == M03VoyageChoice.QiQueMerchant ||
            route == M03VoyageChoice.MixedWithCivilian;

        public static string Describe(M04DepartureManifest manifest, bool chinese)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            var blockers = manifest.Check();
            var copy = new StringBuilder();
            copy.AppendLine(string.Format(Copy("m04.departure.berths", chinese),
                manifest.AvailableBerths, manifest.ReturneesToBook));
            if (blockers.Length == 0)
            {
                if (manifest.DepartureConfirmed)
                    copy.AppendLine(Copy("m04.departure.ready.confirmed", chinese));
                else
                    copy.AppendLine(Copy("m04.departure.ready.may_confirm", chinese));
                // M04 section 4: on her own boat Qi Que checks the berths
                // three times before she says she has done the sums.
                if (QiQueAboard(manifest.Route))
                    copy.AppendLine(Copy("m04.departure.ready.qi_que_counted", chinese));
                // Report only verified supplies from the manifest; never
                // invent a named ship, pilot or landing contact from a route.
                copy.AppendLine(string.Format(Copy("m04.departure.ready.vessel_pilot", chinese),
                    DisplayVerifiedResource(manifest.ActualHull, chinese),
                    DisplayVerifiedResource(manifest.ConfirmedPilot, chinese)));
                copy.AppendLine(string.Format(Copy("m04.departure.ready.crew_tender", chinese),
                    manifest.AssignedCrew, DisplayVerifiedResource(manifest.ShallowTender, chinese)));
                copy.AppendLine(string.Format(Copy("m04.departure.label.receiver", chinese),
                    DisplayVerifiedResource(manifest.LandingReceiver, chinese)));
                copy.AppendLine(Copy("m04.departure.ready.draft_checked", chinese));
                // A chosen M03 route does not grant a permit by itself.
                // Show only authorization actually verified for this vessel.
                if (manifest.Route == M03VoyageChoice.HanQiaoOfficial ||
                    manifest.Route == M03VoyageChoice.MixedWithOfficial)
                    copy.AppendLine(Copy("m04.departure.ready.official_stamped", chinese));
                if (manifest.Route == M03VoyageChoice.LuJunEscort)
                    copy.AppendLine(Copy("m04.departure.ready.escort_flag_accepted", chinese));
                return copy.ToString();
            }
            copy.AppendLine(Copy("m04.departure.blocked.heading", chinese));
            foreach (M04DepartureBlocker issue in blockers)
            {
                copy.Append("• ");
                copy.AppendLine(BlockerText(issue, chinese));
            }

            // A single missing authorization must not hide the ship, people,
            // and receiving arrangements the player has already verified.
            // Display only fields actually supplied by the host, never a
            // guessed ship or crew inferred from the selected M03 route.
            bool hasResources = !string.IsNullOrWhiteSpace(manifest.ActualHull) ||
                !string.IsNullOrWhiteSpace(manifest.ConfirmedPilot) ||
                manifest.AssignedCrew > 0 ||
                !string.IsNullOrWhiteSpace(manifest.ShallowTender) ||
                !string.IsNullOrWhiteSpace(manifest.LandingReceiver);
            if (hasResources)
            {
                copy.AppendLine(Copy("m04.departure.so_far.heading", chinese));
                if (!string.IsNullOrWhiteSpace(manifest.ActualHull))
                    copy.AppendLine(string.Format(Copy("m04.departure.label.vessel", chinese), DisplayVerifiedResource(manifest.ActualHull, chinese)));
                if (!string.IsNullOrWhiteSpace(manifest.ConfirmedPilot))
                    copy.AppendLine(string.Format(Copy("m04.departure.label.pilot", chinese), DisplayVerifiedResource(manifest.ConfirmedPilot, chinese)));
                if (manifest.AssignedCrew > 0)
                    copy.AppendLine(string.Format(Copy("m04.departure.label.crew", chinese), manifest.AssignedCrew));
                if (!string.IsNullOrWhiteSpace(manifest.ShallowTender))
                    copy.AppendLine(string.Format(Copy("m04.departure.label.tender", chinese), DisplayVerifiedResource(manifest.ShallowTender, chinese)));
                if (!string.IsNullOrWhiteSpace(manifest.LandingReceiver))
                    copy.AppendLine(string.Format(Copy("m04.departure.label.receiver", chinese), DisplayVerifiedResource(manifest.LandingReceiver, chinese)));
            }
            return copy.ToString();
        }

        // Dock inspection stores bilingual names as stable evidence. Choose the
        // visible label without rewriting the manifest or splitting arbitrary text.
        private static string DisplayVerifiedResource(string value, bool chinese)
        {
            switch (value)
            {
                case M04DockVerification.OfficialHullManifestLabel:
                case M04DockVerification.EscortHullManifestLabel:
                case M04DockVerification.MerchantHullManifestLabel:
                case M04DockVerification.PilotManifestLabel:
                case M04DockVerification.TenderManifestLabel:
                case M04DockVerification.ReceiverManifestLabel:
                    int separator = value.IndexOf(" / ", StringComparison.Ordinal);
                    return chinese ? value.Substring(0, separator) : value.Substring(separator + 3);
                default: return value;
            }
        }

        public static string BlockerText(M04DepartureBlocker issue, bool chinese)
        {
            switch (issue)
            {
                case M04DepartureBlocker.NoConfirmedHull:
                    return Copy("m04.departure.blocker.no_vessel", chinese);
                case M04DepartureBlocker.NoConfirmedPilot:
                    return Copy("m04.departure.blocker.no_pilot", chinese);
                case M04DepartureBlocker.NoCrewAssigned:
                    return Copy("m04.departure.blocker.no_crew", chinese);
                case M04DepartureBlocker.UncheckedDraft:
                    return Copy("m04.departure.blocker.draft_unchecked", chinese);
                case M04DepartureBlocker.NoShallowTender:
                    return Copy("m04.departure.blocker.no_tender", chinese);
                case M04DepartureBlocker.NoLandingReceiver:
                    return Copy("m04.departure.blocker.no_receiver", chinese);
                case M04DepartureBlocker.NoRescueBerthPlan:
                    return Copy("m04.departure.blocker.no_rescue_plan", chinese);
                case M04DepartureBlocker.InsufficientBerths:
                    return Copy("m04.departure.blocker.not_enough_berths", chinese);
                case M04DepartureBlocker.MissingOfficialStamp:
                    return Copy("m04.departure.blocker.no_official_stamp", chinese);
                case M04DepartureBlocker.UnacceptedEscortFlag:
                    return Copy("m04.departure.blocker.no_escort_flag", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(issue));
            }
        }
    }
}
