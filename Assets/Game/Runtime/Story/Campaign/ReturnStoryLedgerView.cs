using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum ReturnStoryLedgerTab
    {
        MainStory = 0,
        RosterCases = 1,
        RegionalTales = 2
    }

    /// <summary>
    /// Bottom-anchored safe-region UGUI Story Ledger panel for Return ("归来").
    /// Displays the live verified main-story objective (M07-M16), all five roster
    /// cases (RC-01..RC-05), and regional tales (ST-01 through ST-06) with
    /// tab switching, ZH/EN localization, and viewport aspect scaling.
    /// </summary>
    public sealed class ReturnStoryLedgerView : IDisposable
    {
        private const float PortraitAspectThreshold = 0.60f;
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] tabButtons = new Button[3];
        private readonly Text[] tabLabels = new Text[3];
        private readonly Button closeButton;
        private readonly Text closeLabel;
        private Text departureLabel;
        private bool atNight;
        public Button DepartureButton { get; private set; }
        private ReturnStoryProgressSnapshot snapshot;
        private ReturnStoryLedgerTab activeTab = ReturnStoryLedgerTab.MainStory;
        private Action onClosed;
        private bool portraitLayout;
        private bool shortPortraitLayout;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        public ReturnStoryLedgerTab ActiveTab => activeTab;
        public Button MainTabButton => tabButtons[0];
        public Button RosterTabButton => tabButtons[1];
        public Button RegionalTabButton => tabButtons[2];
        public Button CloseButton => closeButton;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public ReturnStoryLedgerView(
            Transform parent,
            ReturnStoryProgressSnapshot initialSnapshot,
            Action onClosed = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            snapshot = initialSnapshot;
            this.onClosed = onClosed;

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "Return story ledger canvas", 170).gameObject;

            var holder = new GameObject("Return story ledger bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "Return story ledger border",
                new Vector2(904f, 256f), new Color(0.66f, 0.59f, 0.46f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "Return story ledger backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(-110f, 102f), new Vector2(620f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            closeButton = RpgUiTheme.CreateButton(
                panel, "Return story ledger close button", new Vector2(312f, 102f),
                new Vector2(180f, 28f), 12, out closeLabel);
            closeButton.onClick.AddListener(HandleCloseClick);

            body = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(0f, 32f), new Vector2(842f, 96f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                tabButtons[i] = RpgUiTheme.CreateButton(
                    panel, "Return story ledger tab " + i, new Vector2(-282f + 282f * i, -74f),
                    new Vector2(272f, 36f), 13, out tabLabels[i]);
                tabButtons[i].onClick.AddListener(() => SelectTab((ReturnStoryLedgerTab)index));
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        internal void OfferDeparture(bool night, Action depart)
        {
            atNight = night;
            if (DepartureButton == null)
            {
                DepartureButton = RpgUiTheme.CreateButton(panel, "Campaign departure",
                    Vector2.zero, new Vector2(180f, 28f), 14, out departureLabel);
                RpgLiveUiArtSkinOverhaul.SkinButton(DepartureButton);
            }
            DepartureButton.onClick.RemoveAllListeners();
            DepartureButton.onClick.AddListener(() => depart());
            ApplyLayoutGeometry();
            Refresh();
        }

        internal void Suspend(bool hidden)
        {
            if (!IsDisposed) canvasObject.SetActive(!hidden);
        }

        public void UpdateSnapshot(ReturnStoryProgressSnapshot nextSnapshot)
        {
            if (disposed || IsDestroyedExternally()) return;
            snapshot = nextSnapshot;
            Refresh();
        }

        public void SelectTab(ReturnStoryLedgerTab tab)
        {
            if (disposed || IsDestroyedExternally())
                return;
            if (!Enum.IsDefined(typeof(ReturnStoryLedgerTab), tab))
                return;
            activeTab = tab;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            portraitLayout = aspect <= PortraitAspectThreshold;
            shortPortraitLayout = portraitLayout && aspect >= 0.50f;
            ApplyLayoutGeometry();
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
        }

        private void ApplyLayoutGeometry()
        {
            var closeRect = (RectTransform)closeButton.transform;
            if (portraitLayout)
            {
                bool shortPortrait = shortPortraitLayout;
                float panelHeight = shortPortrait ? 1024f : 760f;
                float buttonHeight = shortPortrait ? PhonePrimaryControlHeight : 72f;
                panel.sizeDelta = new Vector2(904f, panelHeight);
                panel.anchoredPosition = new Vector2(0f, shortPortrait ? 522f : 390f);
                panelBorder.sizeDelta = new Vector2(904f, panelHeight);
                panelBacking.sizeDelta = new Vector2(900f, panelHeight - 4f);

                heading.rectTransform.anchoredPosition = new Vector2(0f, shortPortrait ? 460f : 332f);
                heading.rectTransform.sizeDelta = new Vector2(842f, 56f);
                SetType(heading, 32);

                body.rectTransform.anchoredPosition = new Vector2(0f, shortPortrait ? 276f : 152f);
                body.rectTransform.sizeDelta = new Vector2(842f, shortPortrait ? 280f : 260f);
                SetType(body, 27);

                for (int i = 0; i < tabButtons.Length; i++)
                {
                    var rect = (RectTransform)tabButtons[i].transform;
                    rect.anchoredPosition = new Vector2(0f,
                        shortPortrait ? 52f - 150f * i : -28f - 86f * i);
                    rect.sizeDelta = new Vector2(842f, buttonHeight);
                    SetType(tabLabels[i], 28);
                }

                float footerY = shortPortrait ? -410f : -296f;
                closeRect.anchoredPosition = new Vector2(0f, footerY);
                closeRect.sizeDelta = new Vector2(842f, buttonHeight);
                SetType(closeLabel, 28);
                if (DepartureButton != null)
                {
                    closeRect.sizeDelta = new Vector2(404f, buttonHeight);
                    closeRect.anchoredPosition = new Vector2(214f, footerY);
                    var depart = (RectTransform)DepartureButton.transform;
                    depart.sizeDelta = closeRect.sizeDelta;
                    depart.anchoredPosition = new Vector2(-214f, footerY);
                    SetType(departureLabel, 28);
                }
                return;
            }

            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);
            panelBorder.sizeDelta = new Vector2(904f, 256f);
            panelBacking.sizeDelta = new Vector2(900f, 252f);

            heading.rectTransform.anchoredPosition = new Vector2(-110f, 102f);
            heading.rectTransform.sizeDelta = new Vector2(620f, 28f);
            SetType(heading, 19);

            body.rectTransform.anchoredPosition = new Vector2(0f, 32f);
            body.rectTransform.sizeDelta = new Vector2(842f, 96f);
            SetType(body, 14);

            for (int i = 0; i < tabButtons.Length; i++)
            {
                var rect = (RectTransform)tabButtons[i].transform;
                rect.anchoredPosition = new Vector2(-282f + 282f * i, -74f);
                rect.sizeDelta = new Vector2(272f, 36f);
                SetType(tabLabels[i], 13);
            }

            closeRect.anchoredPosition = new Vector2(312f, 102f);
            closeRect.sizeDelta = new Vector2(180f, 28f);
            SetType(closeLabel, 12);
            if (DepartureButton != null)
            {
                heading.rectTransform.anchoredPosition = new Vector2(-211f, 102f);
                heading.rectTransform.sizeDelta = new Vector2(420f, 28f);
                var depart = (RectTransform)DepartureButton.transform;
                depart.sizeDelta = new Vector2(190f, 32f);
                depart.anchoredPosition = new Vector2(104f, 102f);
                SetType(departureLabel, 14);
            }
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
            heading.font = body.font = closeLabel.font = font;
            for (int i = 0; i < tabLabels.Length; i++)
                tabLabels[i].font = font;

            if (departureLabel != null)
            {
                departureLabel.font = font;
                departureLabel.text = atNight
                    ? Copy("campaign.ledger.action.rest", zh)
                    : Copy("campaign.ledger.action.set_out", zh);
            }
            closeLabel.text = Copy("campaign.ledger.action.close", zh);
            tabLabels[0].text = Copy("campaign.ledger.tab.main", zh);
            tabLabels[1].text = string.Format(Copy("campaign.ledger.tab.roster", zh),
                snapshot.SettledRosterCaseCount);
            tabLabels[2].text = string.Format(Copy("campaign.ledger.tab.regional", zh),
                snapshot.SettledRegionalStoryCount);

            for (int i = 0; i < tabButtons.Length; i++)
                tabButtons[i].interactable = (int)activeTab != i;

            switch (activeTab)
            {
                case ReturnStoryLedgerTab.MainStory:
                    heading.text = Copy("campaign.ledger.heading.main", zh);
                    body.text = FormatMainStoryBody(zh);
                    break;
                case ReturnStoryLedgerTab.RosterCases:
                    heading.text = Copy("campaign.ledger.heading.roster", zh);
                    body.text = FormatRosterCasesBody(zh);
                    break;
                case ReturnStoryLedgerTab.RegionalTales:
                    heading.text = Copy("campaign.ledger.heading.regional", zh);
                    body.text = FormatRegionalTalesBody(zh);
                    break;
            }

            if (canvasObject.activeInHierarchy)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, closeButton);
        }

        private string FormatMainStoryBody(bool zh)
        {
            string stage = FormatChapterName(snapshot.ActiveChapter, zh);
            return string.Format(Copy("campaign.ledger.main.stage", zh), stage) + "\n" +
                string.Format(Copy("campaign.ledger.main.counts", zh),
                    snapshot.SettledRosterCaseCount, snapshot.SettledRegionalStoryCount);
        }

        private string FormatRosterCasesBody(bool zh)
        {
            return string.Format(Copy("campaign.ledger.roster.line1", zh),
                    FormatCaseState(snapshot.RC01State, zh), FormatCaseState(snapshot.RC02State, zh)) + "\n" +
                string.Format(Copy("campaign.ledger.roster.line2", zh),
                    FormatCaseState(snapshot.RC03State, zh), FormatCaseState(snapshot.RC04State, zh),
                    FormatCaseState(snapshot.RC05State, zh));
        }

        private string FormatRegionalTalesBody(bool zh)
        {
            string done = Copy("campaign.ledger.tale.settled", zh);
            string open = Copy("campaign.ledger.tale.pending", zh);
            bool st01Done = snapshot.ST01Outcome.HasValue && snapshot.ST01Outcome.Value.Theater.HasValue;
            return string.Format(Copy("campaign.ledger.regional.line1", zh),
                    st01Done ? done : open,
                    snapshot.ST02Record.HasValue ? done : open,
                    snapshot.ST03Record.HasValue ? done : open) + "\n" +
                string.Format(Copy("campaign.ledger.regional.line2", zh),
                    snapshot.ST04Outcome.HasValue ? done : open,
                    snapshot.ST05Outcome.HasValue ? done : open,
                    snapshot.ST06Record.HasValue ? done : open);
        }

        private static string FormatCaseState(ReturnRosterCaseState state, bool zh)
        {
            switch (state)
            {
                case ReturnRosterCaseState.Settled: return Copy("campaign.ledger.case.settled", zh);
                case ReturnRosterCaseState.Available: return Copy("campaign.ledger.case.available", zh);
                default: return Copy("campaign.ledger.case.locked", zh);
            }
        }

        private static string FormatChapterName(ReturnMainChapter chapter, bool zh)
        {
            switch (chapter)
            {
                case ReturnMainChapter.BeforeM08: return Copy("campaign.ledger.chapter.before_m08", zh);
                case ReturnMainChapter.M08FirstWorldNotice: return Copy("campaign.ledger.chapter.m08", zh);
                case ReturnMainChapter.M09BerthTable: return Copy("campaign.ledger.chapter.m09", zh);
                case ReturnMainChapter.M10Assembly: return Copy("campaign.ledger.chapter.m10", zh);
                case ReturnMainChapter.M11ReverseRescue: return Copy("campaign.ledger.chapter.m11", zh);
                case ReturnMainChapter.M12BridgeTruth: return Copy("campaign.ledger.chapter.m12", zh);
                case ReturnMainChapter.M13DepartureRisk: return Copy("campaign.ledger.chapter.m13", zh);
                case ReturnMainChapter.M14FinalPassage: return Copy("campaign.ledger.chapter.m14", zh);
                case ReturnMainChapter.M15FinalRollCall: return Copy("campaign.ledger.chapter.m15", zh);
                case ReturnMainChapter.M16Epilogue: return Copy("campaign.ledger.chapter.m16", zh);
                default: return Copy("campaign.ledger.chapter.completed", zh);
            }
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void HandleCloseClick()
        {
            if (disposed || IsDestroyedExternally())
                return;
            var callback = onClosed;
            Dispose();
            callback?.Invoke();
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || panelBorder == null || panelBacking == null ||
                heading == null || body == null || closeButton == null || closeLabel == null)
                return true;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null || tabLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onClosed = null;
            RpgUiLocalization.Changed -= Refresh;
            if (DepartureButton != null)
                DepartureButton.onClick.RemoveAllListeners();
            if (closeButton != null)
                closeButton.onClick.RemoveAllListeners();
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null)
                    tabButtons[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
