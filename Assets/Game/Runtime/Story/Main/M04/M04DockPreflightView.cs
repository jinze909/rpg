using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M04DockPreflightStage
    {
        DawnSupply,
        VerifyVoyageRoute,
        VerifyPhysicalReadiness,
        Finished
    }

    /// <summary>
    /// Last playable M04 dockside conversation after Qi Que's cup is recorded.
    /// Route is read from this visit's M03 Makinom record by the host.
    /// It cannot turn a chosen route into a verified vessel or an actual
    /// cast-off: those require a separate, real M04 departure manifest.
    /// </summary>
    public sealed class M04DockPreflightView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Text advanceLabel;
        private readonly Text nextLabel;
        private readonly Button advance;
        private Action onFinished;
        private bool delivering;
        private bool disposed;
        private const float PhonePrimaryControlHeight = 136f;
        private bool? portraitLayout;
        private bool? shortPortraitLayout;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private bool restoringFinishedPager;

        public M03VoyageChoice Route { get; }
        /// <summary>Reads each dockside beat a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public M04DockPreflightStage Stage { get; private set; }
        public Button AdvanceButton => advance;
        public Text Dialogue => dialogue;
        /// <summary>The check's title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public RectTransform Panel => panel;
        public Image StageIcon => stageIcon;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04DockPreflightView(Transform parent,
            M03VoyageChoice route, Action onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (!Enum.IsDefined(typeof(M03VoyageChoice), route))
                throw new ArgumentOutOfRangeException(nameof(route));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            Route = route;
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M04 dock preflight canvas", 129).gameObject;

            var holder = new GameObject("M04 dock lower dialogue",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(914f, 229f);
            panel.anchoredPosition = new Vector2(0f, 123f);

            // Do not use an opaque full-screen canvas behind the dock map.
            panelBorder = RpgUiTheme.CreatePanel(panel, "M04 preflight thin border",
                new Vector2(914f, 229f),
                new Color(0.67f, 0.60f, 0.45f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M04 preflight dark backing",
                new Vector2(910f, 225f),
                new Color(0.06f, 0.10f, 0.12f, 0.97f)).rectTransform;
            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M04 preflight stage icon",
                new Vector2(-376f, 22f), new Vector2(96f, 96f),
                ResolveStageSprite(Stage));

            var paper = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 20,
                new Vector2(64f, 91f), new Vector2(730f, 32f), paper);
            heading.alignment = TextAnchor.MiddleLeft;
            dialogue = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(64f, 14f), new Vector2(730f, 137f), paper);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            advance = RpgUiTheme.CreateButton(panel,
                "M04 dock preflight advance",
                new Vector2(295f, -91f), new Vector2(252f, 36f),
                16, out advanceLabel);
            advance.onClick.AddListener(Advance);
            // Each beat is read a page at a time at its authored size (no
            // best-fit shrinking); the advance control waits for the reading.
            // The heading names the check and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                    Refresh();
            }, "Courier", "随从", "Lu Jun's contact", "陆钧的联络人", "Qi Que", "祁雀");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(advance);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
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
            bool preserveFinishedPager = lastPagerPassageKey != null &&
                pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            float width = portrait ? 904f : 914f;
            float height = shortPortrait ? 860f : portrait ? 720f : 229f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(width, height);
            panelBacking.sizeDelta = new Vector2(width - 4f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, shortPortrait ? 440f : portrait ? 380f : 123f);

            if (stageIcon != null)
            {
                SetRect(stageIcon.rectTransform,
                    portrait ? -356f : -376f, shortPortrait ? 334f : portrait ? 264f : 22f,
                    portrait ? 128f : 96f, portrait ? 128f : 96f);
            }

            SetRect(heading.rectTransform,
                portrait ? 82f : 64f, shortPortrait ? 334f : portrait ? 264f : 91f,
                portrait ? 676f : 730f, portrait ? 96f : 32f);
            SetType(heading, portrait ? 32 : 20);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 64f, shortPortrait ? 82f : portrait ? 12f : 14f,
                portrait ? 840f : 730f, portrait ? 336f : 137f);
            SetType(dialogue, portrait ? 30 : 18);

            SetRect((RectTransform)advance.transform,
                portrait ? 0f : 295f, shortPortrait ? -332f : portrait ? -284f : -91f,
                portrait ? 840f : 252f,
                shortPortrait ? PhonePrimaryControlHeight : portrait ? 80f : 36f);
            SetType(advanceLabel, portrait ? 30 : 16);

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
                    if (advance.interactable)
                        RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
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
            string passageKey = CurrentPassageKey();
            bool preserveFinishedPager = pager != null && !pager.IsReading &&
                string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite(Stage));
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = M04DockPreflightCopy.Title(Stage, zh);
            dialogue.text = M04DockPreflightCopy.Describe(Stage, Route, zh);
            if (pager != null)
            {
                pager.Sync();
                lastPagerPassageKey = passageKey;
                if (preserveFinishedPager)
                    RestoreFinishedPager();
            }
            advanceLabel.text = Stage == M04DockPreflightStage.VerifyPhysicalReadiness
                ? RpgUiLocalization.Get("m04.dock.preflight.action.finish_checklist")
                : RpgUiLocalization.Get("m04.dock.preflight.action.continue");
            advance.gameObject.SetActive(Stage != M04DockPreflightStage.Finished);
            advance.interactable = !delivering && Stage != M04DockPreflightStage.Finished;
            if (advance.interactable)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
        }

        private string CurrentPassageKey()
        {
            return ((int)Stage) + ":" + (delivering ? "1" : "0");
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

        // While more of the beat waits, Submit / Pad A turns the page.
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
                panelBacking == null || heading == null || dialogue == null ||
                advance == null || advanceLabel == null;
        }

        private Sprite ResolveStageSprite(M04DockPreflightStage currentStage)
        {
            switch (currentStage)
            {
                case M04DockPreflightStage.DawnSupply:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                default:
                    return null;
            }
        }

        private void Advance()
        {
            if (disposed || delivering || Stage == M04DockPreflightStage.Finished)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (Stage != M04DockPreflightStage.VerifyPhysicalReadiness)
            {
                Stage++;
                Refresh();
                return;
            }
            delivering = true;
            Refresh();
            try
            {
                onFinished?.Invoke();
                onFinished = null;
                Stage = M04DockPreflightStage.Finished;
            }
            catch
            {
                // A failed scene transition keeps the player at the same
                // checkpoint; nothing is booked, saved or sailed by this UI.
                delivering = false;
                if (!disposed) Refresh();
                throw;
            }
            if (!disposed) Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advance != null) advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M04DockPreflightCopy
    {
        // M9: copy lives in tools/localization/strings/m04_dock.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Title(M04DockPreflightStage stage, bool zh)
        {
            switch (stage)
            {
                case M04DockPreflightStage.DawnSupply:
                    return Copy("m04.dock.preflight.title.dawn_supply", zh);
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return Copy("m04.dock.preflight.title.verify_route", zh);
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return Copy("m04.dock.preflight.title.verify_readiness", zh);
                case M04DockPreflightStage.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        public static string Describe(M04DockPreflightStage stage,
            M03VoyageChoice route, bool zh)
        {
            if (!Enum.IsDefined(typeof(M03VoyageChoice), route))
                throw new ArgumentOutOfRangeException(nameof(route));
            switch (stage)
            {
                case M04DockPreflightStage.DawnSupply:
                    // SCENE_SCRIPT_M04 section 4: Lu Jun's "belonging" stays
                    // with you at the gangway, whichever ship you sail.
                    return Copy("m04.dock.preflight.dawn_supply", zh) +
                        Copy("m04.dock.preflight.belonging", zh);
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return RouteCopy(route, zh);
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return Copy("m04.dock.preflight.verify_readiness", zh);
                case M04DockPreflightStage.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        private static string RouteCopy(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.LuJunEscort:
                    return Copy("m04.dock.preflight.route.lu_jun_escort", zh);
                case M03VoyageChoice.QiQueMerchant:
                    return Copy("m04.dock.preflight.route.qi_que_merchant", zh);
                case M03VoyageChoice.HanQiaoOfficial:
                    return Copy("m04.dock.preflight.route.han_qiao_official", zh);
                case M03VoyageChoice.MixedWithOfficial:
                    return Copy("m04.dock.preflight.route.mixed_official", zh);
                case M03VoyageChoice.MixedWithCivilian:
                    return Copy("m04.dock.preflight.route.mixed_civilian", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
