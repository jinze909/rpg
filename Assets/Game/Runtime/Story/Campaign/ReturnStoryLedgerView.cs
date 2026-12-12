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
            ApplyLayoutGeometry();
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
        }

        private void ApplyLayoutGeometry()
        {
            var closeRect = (RectTransform)closeButton.transform;
            if (portraitLayout)
            {
                panel.sizeDelta = new Vector2(904f, 760f);
                panel.anchoredPosition = new Vector2(0f, 390f);
                panelBorder.sizeDelta = new Vector2(904f, 760f);
                panelBacking.sizeDelta = new Vector2(900f, 756f);

                heading.rectTransform.anchoredPosition = new Vector2(0f, 332f);
                heading.rectTransform.sizeDelta = new Vector2(842f, 56f);
                SetType(heading, 32);

                body.rectTransform.anchoredPosition = new Vector2(0f, 152f);
                body.rectTransform.sizeDelta = new Vector2(842f, 260f);
                SetType(body, 27);

                for (int i = 0; i < tabButtons.Length; i++)
                {
                    var rect = (RectTransform)tabButtons[i].transform;
                    rect.anchoredPosition = new Vector2(0f, -28f - 86f * i);
                    rect.sizeDelta = new Vector2(842f, 72f);
                    SetType(tabLabels[i], 28);
                }

                closeRect.anchoredPosition = new Vector2(0f, -296f);
                closeRect.sizeDelta = new Vector2(842f, 72f);
                SetType(closeLabel, 28);
                if (DepartureButton != null)
                {
                    closeRect.sizeDelta = new Vector2(404f, 72f);
                    closeRect.anchoredPosition = new Vector2(214f, -296f);
                    var depart = (RectTransform)DepartureButton.transform;
                    depart.sizeDelta = closeRect.sizeDelta;
                    depart.anchoredPosition = new Vector2(-214f, -296f);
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
                    ? (zh ? "休息到天亮" : "Rest until dawn")
                    : (zh ? "出发 · 地图" : "Set out · Map");
            }
            closeLabel.text = zh ? "合上名册" : "Close Ledger";
            tabLabels[0].text = zh ? "主线进度" : "Main Story";
            tabLabels[1].text = zh
                ? $"名册五案 ({snapshot.SettledRosterCaseCount}/5)"
                : $"Roster Cases ({snapshot.SettledRosterCaseCount}/5)";
            tabLabels[2].text = zh
                ? $"地方故事 ({snapshot.SettledRegionalStoryCount}/6)"
                : $"Regional Tales ({snapshot.SettledRegionalStoryCount}/6)";

            for (int i = 0; i < tabButtons.Length; i++)
                tabButtons[i].interactable = (int)activeTab != i;

            switch (activeTab)
            {
                case ReturnStoryLedgerTab.MainStory:
                    heading.text = zh ? "《归来》 · 航程主线名册" : "RETURN · MAIN STORY LEDGER";
                    body.text = FormatMainStoryBody(zh);
                    break;
                case ReturnStoryLedgerTab.RosterCases:
                    heading.text = zh ? "《归来》 · 名册五案核查" : "RETURN · FIVE ROSTER CASES";
                    body.text = FormatRosterCasesBody(zh);
                    break;
                case ReturnStoryLedgerTab.RegionalTales:
                    heading.text = zh ? "《归来》 · 地方故事与回信" : "RETURN · REGIONAL TALES";
                    body.text = FormatRegionalTalesBody(zh);
                    break;
            }

            if (canvasObject.activeInHierarchy)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, closeButton);
        }

        private string FormatMainStoryBody(bool zh)
        {
            string stage = FormatChapterName(snapshot.ActiveChapter, zh);
            return zh
                ? $"当前主线阶段：{stage}\n已结名册案件：{snapshot.SettledRosterCaseCount}/5 ｜ 已结地方故事：{snapshot.SettledRegionalStoryCount}/6"
                : $"Current Main Chapter: {stage}\nSettled Roster Cases: {snapshot.SettledRosterCaseCount}/5 | Settled Regional Tales: {snapshot.SettledRegionalStoryCount}/6";
        }

        private string FormatRosterCasesBody(bool zh)
        {
            return zh
                ? $"RC-01 砚叔：{FormatCaseState(snapshot.RC01State, true)} ｜ RC-02 郑远：{FormatCaseState(snapshot.RC02State, true)}\n" +
                  $"RC-03 白矶岛：{FormatCaseState(snapshot.RC03State, true)} ｜ RC-04 丁越礁：{FormatCaseState(snapshot.RC04State, true)} ｜ RC-05 第三班：{FormatCaseState(snapshot.RC05State, true)}"
                : $"RC-01 Chen Yan: {FormatCaseState(snapshot.RC01State, false)} | RC-02 Zheng Yuan: {FormatCaseState(snapshot.RC02State, false)}\n" +
                  $"RC-03 Baiji Mine: {FormatCaseState(snapshot.RC03State, false)} | RC-04 Ding Yue Reef: {FormatCaseState(snapshot.RC04State, false)} | RC-05 Third Squad: {FormatCaseState(snapshot.RC05State, false)}";
        }

        private string FormatRegionalTalesBody(bool zh)
        {
            string done = zh ? "已落盘" : "Settled";
            string open = zh ? "未完成" : "Pending";
            bool st01Done = snapshot.ST01Outcome.HasValue && snapshot.ST01Outcome.Value.Theater.HasValue;
            return zh
                ? $"ST-01 镜湾戏院：{(st01Done ? done : open)} ｜ ST-02 两盏河灯：{(snapshot.ST02Record.HasValue ? done : open)} ｜ ST-03 第三声钟澡堂：{(snapshot.ST03Record.HasValue ? done : open)}\n" +
                  $"ST-04 钟岭回声谷：{(snapshot.ST04Outcome.HasValue ? done : open)} ｜ ST-05 两扇门乔迁宴：{(snapshot.ST05Outcome.HasValue ? done : open)} ｜ ST-06 陶霁返乡：{(snapshot.ST06Record.HasValue ? done : open)}"
                : $"ST-01 Jingwan Theater: {(st01Done ? done : open)} | ST-02 River Lanterns: {(snapshot.ST02Record.HasValue ? done : open)} | ST-03 Bathhouse: {(snapshot.ST03Record.HasValue ? done : open)}\n" +
                  $"ST-04 Echo Valley: {(snapshot.ST04Outcome.HasValue ? done : open)} | ST-05 Two Doors: {(snapshot.ST05Outcome.HasValue ? done : open)} | ST-06 Tao Ji: {(snapshot.ST06Record.HasValue ? done : open)}";
        }

        private static string FormatCaseState(ReturnRosterCaseState state, bool zh)
        {
            switch (state)
            {
                case ReturnRosterCaseState.Settled: return zh ? "已结案" : "Settled";
                case ReturnRosterCaseState.Available: return zh ? "可调查" : "Available";
                default: return zh ? "未开启" : "Locked";
            }
        }

        private static string FormatChapterName(ReturnMainChapter chapter, bool zh)
        {
            switch (chapter)
            {
                case ReturnMainChapter.BeforeM08: return zh ? "M00–M07 启航与首次营救" : "M00-M07 Outbound & Extraction";
                case ReturnMainChapter.M08FirstWorldNotice: return zh ? "M08 临潮第一张告示" : "M08 First World Notice";
                case ReturnMainChapter.M09BerthTable: return zh ? "M09 船位谈判与东岸夜渡" : "M09 Berth Table & Crossing";
                case ReturnMainChapter.M10Assembly: return zh ? "M10 三方对账与集结" : "M10 Three-Way Assembly";
                case ReturnMainChapter.M11ReverseRescue: return zh ? "M11 回澜关逆向营救" : "M11 Reverse Rescue";
                case ReturnMainChapter.M12BridgeTruth: return zh ? "M12 断桥真相与公开抉择" : "M12 Bridge Truth";
                case ReturnMainChapter.M13DepartureRisk: return zh ? "M13 终航路线与风险告知" : "M13 Departure Risk";
                case ReturnMainChapter.M14FinalPassage: return zh ? "M14 最后一趟通道" : "M14 Final Passage";
                case ReturnMainChapter.M15FinalRollCall: return zh ? "M15 终局点名与刻碑" : "M15 Final Roll Call";
                case ReturnMainChapter.M16Epilogue: return zh ? "M16 一个普通的下午" : "M16 An Ordinary Afternoon";
                default: return zh ? "全剧已终场落盘" : "Story Completed";
            }
        }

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
