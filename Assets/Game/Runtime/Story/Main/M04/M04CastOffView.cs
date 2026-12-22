using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The player's explicit cast-off action after a verified M04 manifest.
    /// Reads and writes the existing Makinom variable authority supplied by
    /// its host; a route choice, cup gift, or UI opening never sails a ship.
    /// A saved cast-off can retry a failed scene handoff without sailing twice.
    /// The host must open this only at the actual ship departure interaction.
    /// </summary>
    public sealed class M04CastOffView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image statusIcon;
        private readonly Text heading;
        private readonly Text details;
        private readonly Text actionLabel;
        private readonly Text nextLabel;
        private readonly Button castOffButton;
        private Action onSailed;
        private bool transitioning;
        private bool completed;
        private bool disposed;
        private bool? portraitLayout;
        private bool shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public Button CastOffButton => castOffButton;
        /// <summary>Reads the cast-off briefing a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Heading => heading;
        public Text Details => details;
        public RectTransform Panel => panel;
        public Image StatusIcon => statusIcon;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04CastOffView(Transform parent,
            Func<string, int> read, Action<string, int> write, Action onSailed)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.read = read ?? throw new ArgumentNullException(nameof(read));
            this.write = write ?? throw new ArgumentNullException(nameof(write));
            this.onSailed = onSailed ?? throw new ArgumentNullException(nameof(onSailed));
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M04 cast off canvas", 130).gameObject;

            var holder = new GameObject("M04 cast off bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(912f, 196f);
            panel.anchoredPosition = new Vector2(0f, 107f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "M04 cast off border",
                new Vector2(912f, 196f),
                new Color(0.66f, 0.59f, 0.43f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M04 cast off dark backing",
                new Vector2(908f, 192f),
                new Color(0.06f, 0.09f, 0.12f, 0.97f)).rectTransform;
            statusIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M04 cast off lantern",
                new Vector2(-376f, 20f), new Vector2(96f, 96f),
                ResolveStatusSprite(false));

            Color paper = new Color(0.94f, 0.90f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 21,
                new Vector2(64f, 71f), new Vector2(707f, 35f), paper);
            heading.alignment = TextAnchor.MiddleLeft;
            details = RpgUiTheme.CreateLabel(panel, 17,
                new Vector2(64f, 8f), new Vector2(710f, 95f), paper);
            details.alignment = TextAnchor.MiddleLeft;
            details.horizontalOverflow = HorizontalWrapMode.Wrap;

            castOffButton = RpgUiTheme.CreateButton(panel,
                "M04 cast off confirm", new Vector2(310f, -74f),
                new Vector2(220f, 36f), 16, out actionLabel);
            castOffButton.onClick.AddListener(CastOff);
            // The briefing is read a page at a time at its authored size
            // (no best-fit shrinking); the cast-off control waits for it.
            details.resizeTextForBestFit = false;
            pager = RpgDialoguePager.Attach(details);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>()
                : null;
            pager.PageTurned += () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            };
            pager.HoldChoices(castOffButton);
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            bool preserveFinishedPager = false;
            if (lastPagerPassageKey != null && pager != null && !pager.IsReading)
            {
                bool currentReady = TryReadStatus(out M04DepartureRecord? currentManifest, out bool currentSailed);
                preserveFinishedPager = string.Equals(
                    lastPagerPassageKey,
                    PassageKey(currentReady, currentManifest, currentSailed),
                    StringComparison.Ordinal);
            }
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            // Short 16:9 phones (320x568) grow upward so Next and Cast Off reach the 44 px floor.
            float shortLift = shortPortrait ? 140f : 0f;
            float shortHalfLift = shortLift * 0.5f;
            float width = portrait ? 904f : 912f;
            float height = portrait ? 720f + shortLift : 196f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(width, height);
            panelBacking.sizeDelta = new Vector2(width - 4f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 370f + shortHalfLift : 107f);

            if (statusIcon != null)
                SetRect(statusIcon.rectTransform, portrait ? -356f : -376f,
                    portrait ? 286f + shortHalfLift : 20f, 96f, 96f);

            SetRect(heading.rectTransform, portrait ? 74f : 64f,
                portrait ? 286f + shortHalfLift : 71f,
                portrait ? 700f : 707f, portrait ? 64f : 35f);
            SetType(heading, portrait ? 34 : 21);

            SetRect(details.rectTransform, portrait ? 0f : 64f,
                portrait ? 26f + shortHalfLift : 8f,
                portrait ? 840f : 710f, portrait ? 396f : 95f);
            SetType(details, portrait ? 30 : 17);

            SetRect((RectTransform)castOffButton.transform, portrait ? 0f : 310f,
                shortPortrait ? -332f : portrait ? -280f : -74f,
                portrait ? 840f : 220f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 84f : 36f);
            SetType(actionLabel, portrait ? 32 : 16);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = shortPortrait
                    ? new Vector2(200f, PhonePrimaryControlHeight)
                    : portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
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
                    Button focus = ReadingFocus(castOffButton.interactable ? castOffButton : null);
                    if (focus != null)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, focus);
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
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = details.font = actionLabel.font = font;
            heading.text = RpgUiLocalization.Get("m04.cast_off.title");

            bool ready = TryReadStatus(out M04DepartureRecord? manifest,
                out bool sailed);
            string passageKey = PassageKey(ready, manifest, sailed);
            bool preserveFinishedPager = pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (statusIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(statusIcon, ResolveStatusSprite(ready));
            details.text = M04CastOffCopy.Describe(
                ready ? manifest : null, sailed, zh,
                M04QiQueCupFacts.TryRead(read, out bool carryingCup) && carryingCup);
            if (pager != null)
            {
                pager.Sync();
                lastPagerPassageKey = passageKey;
                if (preserveFinishedPager)
                    RestoreFinishedPager();
            }
            actionLabel.text = sailed
                ? RpgUiLocalization.Get("m04.cast_off.action.continue")
                : RpgUiLocalization.Get("m04.cast_off.action.cast_off");
            castOffButton.gameObject.SetActive(!completed);
            castOffButton.interactable = !completed && !transitioning && ready;
            Button focus = ReadingFocus(castOffButton.interactable ? castOffButton : null);
            if (focus != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, focus);
        }

        private string PassageKey(bool ready, M04DepartureRecord? manifest, bool sailed)
        {
            if (!ready || !manifest.HasValue)
                return "none:" + (completed ? "1" : "0");
            M04DepartureRecord m = manifest.Value;
            return ((int)m.Route) + ":" + m.AssignedCrew + ":" + m.AvailableBerths + ":" +
                m.ReturneesToBook + ":" + (sailed ? "1" : "0") + ":" + (completed ? "1" : "0");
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

        // While more of the briefing waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || details == null ||
                castOffButton == null || actionLabel == null;
        }

        private Sprite ResolveStatusSprite(bool ready)
        {
            return RpgStoryArtResolver.ResolveM04LanternSprite(ready, artManifest);
        }

        private bool TryReadStatus(out M04DepartureRecord? manifest, out bool sailed)
        {
            manifest = null;
            sailed = false;
            // The M03 choice can be reset or changed while this dock UI is
            // still open. A once-confirmed M04 hull must not sail on an old
            // route after that happens. Both facts come from Makinom.
            if (!M03LuJunFacts.TryRead(read, out _, out _,
                    out M03VoyageChoice? chosenRoute) ||
                !chosenRoute.HasValue ||
                !M04DepartureFacts.TryRead(read, out M04DepartureRecord? record) ||
                !record.HasValue || record.Value.Route != chosenRoute.Value ||
                !M04DepartureFacts.TryReadSailed(read, out sailed))
                return false;
            // A corrupt, noncanonical cast-off bit must never enable the
            // launch control, even if a valid manifest remains in the save.
            int sailedBit = read(M04DepartureFacts.SailedKey);
            if (sailedBit != 0 && sailedBit != 1)
                return false;
            // Recheck on every Refresh and click: a save can become torn
            // after this cast-off panel was first created. Never mark the
            // vessel sailed if a fresh fog leg would immediately be refused.
            if (!sailed && !M04DepartureFacts.CanBeginFreshFogLeg(read))
                return false;
            manifest = record;
            return true;
        }

        private void CastOff()
        {
            // Direct onClick.Invoke bypasses Button.interactable.
            if (disposed || completed || transitioning)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (!TryReadStatus(out M04DepartureRecord? manifest, out bool sailed))
                return;

            // The final briefing page leaves the button dimmed but still
            // clickable. A click during typing may reveal the rest of that
            // briefing, but must never both reveal it and sail the ship.
            pager.Sync();
            if (!pager.HasMorePages && pager.IsReading)
            {
                pager.Continue();
                return;
            }

            transitioning = true;
            Refresh();
            try
            {
                // A first real player cast-off records the event; a subsequent
                // invocation only retries the host's next scene if the event
                // was already saved in the authoritative Makinom store.
                if (!sailed && !M04DepartureFacts.TryMarkSailed(read, write))
                {
                    transitioning = false;
                    Refresh();
                    return;
                }
                onSailed?.Invoke();
                onSailed = null;
                completed = true;
            }
            catch
            {
                transitioning = false;
                if (!disposed) Refresh();
                throw;
            }
            transitioning = false;
            if (!disposed) Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onSailed = null;
            RpgUiLocalization.Changed -= Refresh;
            if (castOffButton != null) castOffButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M04CastOffCopy
    {
        // M9: copy lives in tools/localization/strings/m04_cast_off.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Describe(M04DepartureRecord? manifest,
            bool sailed, bool zh, bool carryingCup = false)
        {
            if (!manifest.HasValue)
                return Copy("m04.cast_off.no_manifest", zh);

            M04DepartureRecord m = manifest.Value;
            // Show the already-confirmed route at the irreversible cast-off
            // decision. Never derive this label from an unverified choice.
            string routeLine = string.Format(Copy("m04.cast_off.route_line", zh), RouteName(m.Route, zh));
            if (sailed)
                // SCENE_SCRIPT_M04 section 4 ends on A Yuan's song (she is
                // at the helm on every route) and, only when Qi Que's cup was
                // actually taken, the cup still in your pack.
                return routeLine + Copy("m04.cast_off.sailed", zh) +
                    Copy("m04.cast_off.sailed.song", zh) +
                    (carryingCup ? Copy("m04.cast_off.sailed.cup", zh) : string.Empty);
            return routeLine + string.Format(Copy("m04.cast_off.awaiting", zh),
                m.AssignedCrew, m.AvailableBerths, m.ReturneesToBook);
        }

        private static string RouteName(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.LuJunEscort:
                    return Copy("m04.cast_off.route.lu_jun_escort", zh);
                case M03VoyageChoice.QiQueMerchant:
                    return Copy("m04.cast_off.route.qi_que_merchant", zh);
                case M03VoyageChoice.HanQiaoOfficial:
                    return Copy("m04.cast_off.route.han_qiao_official", zh);
                case M03VoyageChoice.MixedWithOfficial:
                    return Copy("m04.cast_off.route.mixed_official", zh);
                case M03VoyageChoice.MixedWithCivilian:
                    return Copy("m04.cast_off.route.mixed_civilian", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
