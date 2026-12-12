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
        private RpgDialoguePager pager;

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
                if (!disposed && !CanvasDestroyed())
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
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float width = portrait ? 904f : 912f;
            float height = portrait ? 720f : 196f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(width, height);
            panelBacking.sizeDelta = new Vector2(width - 4f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 370f : 107f);

            if (statusIcon != null)
                SetRect(statusIcon.rectTransform, portrait ? -356f : -376f,
                    portrait ? 286f : 20f, 96f, 96f);

            SetRect(heading.rectTransform, portrait ? 74f : 64f, portrait ? 286f : 71f,
                portrait ? 700f : 707f, portrait ? 64f : 35f);
            SetType(heading, portrait ? 34 : 21);

            SetRect(details.rectTransform, portrait ? 0f : 64f, portrait ? 26f : 8f,
                portrait ? 840f : 710f, portrait ? 396f : 95f);
            SetType(details, portrait ? 30 : 17);

            SetRect((RectTransform)castOffButton.transform, portrait ? 0f : 310f,
                portrait ? -280f : -74f, portrait ? 840f : 220f, portrait ? 84f : 36f);
            SetType(actionLabel, portrait ? 32 : 16);

            if (pager != null && pager.NextButton != null)
            {
                var nextRect = (RectTransform)pager.NextButton.transform;
                nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
                }
                pager.ReserveNextControlFooter = portrait;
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
            heading.text = zh ? "临潮港 · 松缆拔锚" : "LINCHAO · CAST OFF";

            bool ready = TryReadStatus(out M04DepartureRecord? manifest,
                out bool sailed);
            if (statusIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(statusIcon, ResolveStatusSprite(ready));
            details.text = M04CastOffCopy.Describe(
                ready ? manifest : null, sailed, zh);
            if (pager != null)
                pager.Sync();
            actionLabel.text = sailed
                ? (zh ? "继续听雾航程" : "Continue into the fog")
                : (zh ? "松缆，正式出航" : "Cast off now");
            castOffButton.gameObject.SetActive(!completed);
            castOffButton.interactable = !completed && !transitioning && ready;
            Button focus = ReadingFocus(castOffButton.interactable ? castOffButton : null);
            if (focus != null)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, focus);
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
        public static string Describe(M04DepartureRecord? manifest,
            bool sailed, bool zh)
        {
            if (!manifest.HasValue)
                return zh
                    ? "船还没点过，船体和接应都没人核实。凭一句答应，缆绳松不得。"
                    : "There is no verified hull or landing plan yet. Nobody casts off on a promise; the lines stay on the piles.";

            M04DepartureRecord m = manifest.Value;
            // Show the already-confirmed route at the irreversible cast-off
            // decision. Never derive this label from an unverified choice.
            string routeLine = zh
                ? "本趟航路：" + RouteName(m.Route, true) + "。\n"
                : "This voyage: " + RouteName(m.Route, false) + ".\n";
            if (sailed)
                return zh
                    ? routeLine + "船工解开最后一根缆，扔上甲板。缆头在木板上弹了一下，你下意识地低头看了一眼它的断口。是解开的，不是断的。\n船帆升起，船已离岸，驶进茫茫雾海。码头和石碑都看不见了。"
                    : routeLine + "A deckhand slips the last line and tosses it aboard. The end bounces on the planks, and without thinking you look down at it. Untied, not cut.\nThe sail goes up; the ship has left the dock and slides into the fog. The quay and the monument are gone.";
            if (zh)
                return routeLine + "领航船都点过了：船员 " + m.AssignedCrew +
                    " 人，可用铺位 " + m.AvailableBerths +
                    " 个，给要接的人留出 " + m.ReturneesToBook +
                    " 个。\n船还拴在码头上。船工攥着最后一根缆，等你点头。";
            return routeLine + "Checked and counted: " + m.AssignedCrew +
                " crew, " + m.AvailableBerths +
                " berths, " + m.ReturneesToBook +
                " kept for the people you're going to fetch.\nThe ship is still at the dock. A deckhand holds the last line, waiting for your nod.";
        }

        private static string RouteName(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.LuJunEscort:
                    return zh ? "陆钧护航" : "Lu Jun escort";
                case M03VoyageChoice.QiQueMerchant:
                    return zh ? "祁雀商路" : "Qi Que merchant route";
                case M03VoyageChoice.HanQiaoOfficial:
                    return zh ? "韩峤官船" : "Han Qiao official ship";
                case M03VoyageChoice.MixedWithOfficial:
                    return zh ? "官船混合航路" : "Mixed convoy (official)";
                case M03VoyageChoice.MixedWithCivilian:
                    return zh ? "民船混合航路" : "Mixed convoy (civilian)";
                default:
                    throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
