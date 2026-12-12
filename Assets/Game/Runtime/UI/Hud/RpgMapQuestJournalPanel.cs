using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    public enum RpgQuestJournalTab
    {
        ActiveQuests = 0,
        CompletedQuests = 1,
        FastTravelBeacons = 2
    }

    /// <summary>
    /// Interactive UGUI Landmark Quest Journal and Fast-Travel Beacon panel for
    /// world-map RPG maps. Displays exploration completion stats, beacon network
    /// coverage summary via RpgMapFastTravelRoutePlanner, tracks active
    /// or completed landmark quests with one-click tracking, and dispatches
    /// fast-travel requests strictly for discovered beacons.
    /// </summary>
    public sealed class RpgMapQuestJournalPanel : IDisposable
    {
        private readonly RpgMapExplorationTracker tracker;
        private readonly RpgExpandedMapSpec spec;
        private readonly Action<string, Vector2Int> onFastTravelRequested;
        private readonly Action<string> onTrackedQuestChanged;
        private readonly GameObject rootObject;
        private readonly Canvas canvas;
        private readonly Text headerText;
        private readonly Text bodySummaryText;
        private readonly Text emptyStateText;
        private readonly Transform rowContainer;
        private readonly ScrollRect rowScroll;
        private readonly RpgMapJournalViewport responsive;
        private readonly Dictionary<RpgQuestJournalTab, Image> tabBackgrounds = new Dictionary<RpgQuestJournalTab, Image>();
        private readonly List<GameObject> spawnedRows = new List<GameObject>();
        private readonly Dictionary<string, Button> questTrackButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<string, Button> fastTravelButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Font defaultFont;
        private readonly bool useEnglish;
        private RpgMapBeaconNetworkSummary lastBeaconNetworkSummary;
        private RpgQuestJournalTab currentTab = RpgQuestJournalTab.ActiveQuests;
        private bool visible;
        private bool disposed;

        public GameObject RootObject => rootObject;
        public RpgQuestJournalTab CurrentTab => currentTab;
        public bool IsVisible => !IsDisposed && visible;
        public bool IsDisposed => disposed || rootObject == null;
        public string HeaderText => headerText != null ? headerText.text : string.Empty;
        public string BodySummaryText => bodySummaryText != null ? bodySummaryText.text : string.Empty;
        public RpgMapBeaconNetworkSummary LastBeaconNetworkSummary => lastBeaconNetworkSummary;
        public string BeaconNetworkSummaryText => lastBeaconNetworkSummary.SummaryZh ?? string.Empty;
        public int UnlockedBeaconCount => lastBeaconNetworkSummary.DiscoveredBeaconCount;
        public int TotalBeaconCount => lastBeaconNetworkSummary.TotalBeaconCount;
        public int CompletedQuestCount => tracker.CompletedQuestCount;
        public int ActiveQuestCount => Math.Max(0, tracker.TotalQuestCount - tracker.CompletedQuestCount);
        public int TotalQuestCount => tracker.TotalQuestCount;
        public int DiscoveredMarkerCount => tracker.DiscoveredMarkerCount;
        public int TotalMarkerCount => tracker.TotalMarkerCount;
        public int DisplayedRowCount => spawnedRows.Count;

        public RpgMapQuestJournalPanel(
            Transform parent,
            RpgMapExplorationTracker tracker,
            Action<string, Vector2Int> onFastTravelRequested = null,
            Action<string> onTrackedQuestChanged = null,
            bool useEnglish = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (tracker == null) throw new ArgumentNullException(nameof(tracker));

            this.tracker = tracker;
            this.useEnglish = useEnglish;
            spec = RpgExpandedWorldScale.GetSpec(tracker.MapId);
            this.onFastTravelRequested = onFastTravelRequested;
            this.onTrackedQuestChanged = onTrackedQuestChanged;
            defaultFont = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

            rootObject = new GameObject("RpgMapQuestJournal_" + spec.MapId,
                typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            rootObject.transform.SetParent(parent, false);
            try
            {
                canvas = rootObject.GetComponent<Canvas>();
                // Deliberately use native pixels: a narrow window must not shrink all journal text.
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 55;

                var panelObj = new GameObject("JournalPanel", typeof(RectTransform), typeof(Image));
                panelObj.transform.SetParent(rootObject.transform, false);
                var panelRect = panelObj.GetComponent<RectTransform>();
                panelRect.anchorMin = new Vector2(0.5f, 0.5f);
                panelRect.anchorMax = new Vector2(0.5f, 0.5f);
                responsive = rootObject.AddComponent<RpgMapJournalViewport>();
                responsive.Bind(panelRect);
                panelObj.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 0.94f);

                var headerObj = new GameObject("HeaderText", typeof(RectTransform), typeof(Text));
                headerObj.transform.SetParent(panelObj.transform, false);
                var headerRect = headerObj.GetComponent<RectTransform>();
                headerRect.anchorMin = new Vector2(0.04f, 0.855f);
                headerRect.anchorMax = new Vector2(0.96f, 0.99f);
                headerRect.offsetMin = Vector2.zero;
                headerRect.offsetMax = Vector2.zero;
                headerText = headerObj.GetComponent<Text>();
                headerText.font = defaultFont;
                headerText.fontSize = 20;
                headerText.lineSpacing = 0.9f;
                headerText.color = new Color(0.98f, 0.90f, 0.68f, 1f);

                var summaryObj = new GameObject("SummaryText", typeof(RectTransform), typeof(Text));
                summaryObj.transform.SetParent(panelObj.transform, false);
                var summaryRect = summaryObj.GetComponent<RectTransform>();
                summaryRect.anchorMin = new Vector2(0.04f, 0.76f);
                summaryRect.anchorMax = new Vector2(0.96f, 0.85f);
                summaryRect.offsetMin = Vector2.zero;
                summaryRect.offsetMax = Vector2.zero;
                bodySummaryText = summaryObj.GetComponent<Text>();
                bodySummaryText.font = defaultFont;
                bodySummaryText.fontSize = 16;
                bodySummaryText.color = new Color(0.84f, 0.88f, 0.92f, 1f);

                // These are real player-facing tabs, not only a programmatic SetTab API.
                var tabBar = new GameObject("TabBar", typeof(RectTransform));
                tabBar.transform.SetParent(panelObj.transform, false);
                var tabBarRect = tabBar.GetComponent<RectTransform>();
                tabBarRect.anchorMin = new Vector2(0.04f, 0.67f);
                tabBarRect.anchorMax = new Vector2(0.96f, 0.75f);
                tabBarRect.offsetMin = Vector2.zero;
                tabBarRect.offsetMax = Vector2.zero;
                CreateTab(tabBar.transform, RpgQuestJournalTab.ActiveQuests, useEnglish ? "Active" : "进行中", 0f, 1f / 3f);
                CreateTab(tabBar.transform, RpgQuestJournalTab.CompletedQuests, useEnglish ? "Done" : "已完成", 1f / 3f, 2f / 3f);
                CreateTab(tabBar.transform, RpgQuestJournalTab.FastTravelBeacons, useEnglish ? "Travel" : "传送灯标", 2f / 3f, 1f);

                // A masked viewport and height-driven content keep 16+ quests reachable.
                // Previously all rows had zero-sized RectTransforms at the same origin.
                var rowsObj = new GameObject("Rows", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
                rowsObj.transform.SetParent(panelObj.transform, false);
                // A transparent raycast surface routes wheel/drag events over the
                // entire viewport, not only over the small row action buttons.
                var viewportImage = rowsObj.GetComponent<Image>();
                viewportImage.color = Color.clear;
                viewportImage.raycastTarget = true;
                // Keep the fully transparent hit surface registered for UI raycasts.
                viewportImage.canvasRenderer.cullTransparentMesh = false;
                var rowsRect = rowsObj.GetComponent<RectTransform>();
                rowsRect.anchorMin = new Vector2(0.04f, 0.06f);
                rowsRect.anchorMax = new Vector2(0.96f, 0.65f);
                rowsRect.offsetMin = Vector2.zero;
                rowsRect.offsetMax = Vector2.zero;

                var contentObj = new GameObject("Content", typeof(RectTransform),
                    typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                contentObj.transform.SetParent(rowsObj.transform, false);
                var contentRect = contentObj.GetComponent<RectTransform>();
                contentRect.anchorMin = new Vector2(0f, 1f);
                contentRect.anchorMax = new Vector2(1f, 1f);
                contentRect.pivot = new Vector2(0.5f, 1f);
                contentRect.sizeDelta = Vector2.zero;
                var layout = contentObj.GetComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(2, 2, 2, 2);
                layout.spacing = 4f;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                contentObj.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                rowScroll = rowsObj.GetComponent<ScrollRect>();
                rowScroll.viewport = rowsRect;
                rowScroll.content = contentRect;
                rowScroll.horizontal = false;
                rowScroll.vertical = true;
                rowScroll.movementType = ScrollRect.MovementType.Clamped;
                rowScroll.scrollSensitivity = 24f;
                rowContainer = contentRect;
                // Keep the scroll cue in the unused gutter, not in the rows' hit area.
                var track = CreateScrollGraphic(panelObj.transform, "RowScrollTrack",
                    new Color(0.15f, 0.19f, 0.25f, 1f));
                track.anchorMin = new Vector2(rowsRect.anchorMax.x, rowsRect.anchorMin.y);
                track.anchorMax = rowsRect.anchorMax;
                track.offsetMin = new Vector2(3f, 0f);
                track.offsetMax = new Vector2(9f, 0f);
                var thumb = CreateScrollGraphic(track, "Thumb", new Color(0.74f, 0.64f, 0.40f, 1f));
                thumb.anchorMin = Vector2.zero;
                thumb.anchorMax = Vector2.one;
                thumb.offsetMin = Vector2.zero;
                thumb.offsetMax = Vector2.zero;
                track.gameObject.SetActive(false);
                responsive.BindContent(summaryRect, tabBarRect, rowScroll, track, thumb);

                // This explanatory label is outside the scroll content, so it
                // never counts as a quest row or intercepts wheel/drag input.
                var emptyObj = new GameObject("EmptyStateText", typeof(RectTransform), typeof(Text));
                emptyObj.transform.SetParent(panelObj.transform, false);
                var emptyRect = emptyObj.GetComponent<RectTransform>();
                emptyRect.anchorMin = new Vector2(0.06f, 0.45f);
                emptyRect.anchorMax = new Vector2(0.94f, 0.62f);
                emptyRect.offsetMin = Vector2.zero;
                emptyRect.offsetMax = Vector2.zero;
                emptyStateText = emptyObj.GetComponent<Text>();
                emptyStateText.font = defaultFont;
                emptyStateText.fontSize = 16;
                emptyStateText.alignment = TextAnchor.MiddleCenter;
                emptyStateText.color = new Color(0.84f, 0.88f, 0.92f, 1f);
                emptyStateText.raycastTarget = false;

                RpgLiveUiArtSkinOverhaul.SkinHierarchy(panelObj.transform);
                visible = false;
                rootObject.SetActive(false);
                Refresh();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static RectTransform CreateScrollGraphic(Transform parent, string name, Color color)
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(Image));
            graphic.transform.SetParent(parent, false);
            var image = graphic.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return (RectTransform)graphic.transform;
        }

        internal void AddCloseButton()
        {
            RectTransform header = headerText.rectTransform;
            header.offsetMax = new Vector2(-44f, 0f);
            Button close = RpgUiTheme.CreateButton(header.parent, "Close journal",
                Vector2.zero, new Vector2(38f, 38f), 18, out Text label);
            label.text = "X";
            label.alignment = TextAnchor.MiddleCenter;
            var rect = (RectTransform)close.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(-30f, -30f);
            close.onClick.AddListener(() => { if (CanInvoke(close)) Hide(); });
            RpgLiveUiArtSkinOverhaul.SkinButton(close);
        }

        internal void FocusCurrentTab()
        {
            if (IsVisible && EventSystem.current != null)
                tabBackgrounds[currentTab].GetComponent<Button>().Select();
        }

        public bool Show(RpgQuestJournalTab? tab = null)
        {
            if (IsDisposed || (tab.HasValue && !Enum.IsDefined(typeof(RpgQuestJournalTab), tab.Value)))
                return false;
            if (tab.HasValue)
                currentTab = tab.Value;
            visible = true;
            rootObject.SetActive(true);
            Refresh();
            return true;
        }

        public bool Hide()
        {
            if (IsDisposed)
                return false;
            visible = false;
            rootObject.SetActive(false);
            return true;
        }

        public bool SetTab(RpgQuestJournalTab tab)
        {
            if (IsDisposed || !Enum.IsDefined(typeof(RpgQuestJournalTab), tab))
                return false;
            currentTab = tab;
            Refresh();
            rowScroll.verticalNormalizedPosition = 1f;
            responsive.RefreshScrollCue();
            return true;
        }

        public bool TryClickTrackQuest(string questId)
        {
            if (string.IsNullOrEmpty(questId) ||
                !questTrackButtons.TryGetValue(questId, out Button btn) ||
                !CanInvoke(btn))
                return false;
            btn.onClick.Invoke();
            return true;
        }

        public bool TryClickFastTravel(string markerId)
        {
            if (string.IsNullOrEmpty(markerId) ||
                !fastTravelButtons.TryGetValue(markerId, out Button btn) ||
                !CanInvoke(btn))
                return false;
            btn.onClick.Invoke();
            return true;
        }

        public void Refresh()
        {
            if (IsDisposed)
                return;

            ClearRows();
            emptyStateText.gameObject.SetActive(false);
            RefreshTabAppearance();

            lastBeaconNetworkSummary = RpgMapFastTravelRoutePlanner.BuildBeaconNetworkSummary(tracker.MapId, tracker);
            int totalBeacons = lastBeaconNetworkSummary.TotalBeaconCount;
            int unlockedBeacons = lastBeaconNetworkSummary.DiscoveredBeaconCount;
            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(tracker.MapId);

            // Keep the region on its own line so the screen title cannot
            // wrap off the portrait panel before the full label is drawn.
            headerText.text = useEnglish ? spec.DisplayNameEn + "\nField journal" : spec.DisplayNameZh + "\n地标日志与传送灯标";
            bodySummaryText.text = (useEnglish ? "Sites " : "已发现地标 ") + tracker.DiscoveredMarkerCount + "/" + tracker.TotalMarkerCount +
                (useEnglish ? " | Quests " : " | 地标任务 ") + tracker.CompletedQuestCount + "/" + tracker.TotalQuestCount +
                (useEnglish ? " | Beacons " : " | 快速传送灯标 ") + unlockedBeacons + "/" + totalBeacons;

            if (currentTab == RpgQuestJournalTab.FastTravelBeacons)
            {
                BuildFastTravelRows(markers);
                RefreshRowsLayout();
                return;
            }

            bool wantCompleted = currentTab == RpgQuestJournalTab.CompletedQuests;
            IReadOnlyList<RpgLandmarkQuestDefinition> quests = RpgWorldLandmarkCatalog.GetQuests(tracker.MapId);
            for (int i = 0; i < quests.Count; i++)
            {
                RpgLandmarkQuestDefinition q = quests[i];
                RpgLandmarkQuestState state = tracker.GetQuestState(q.QuestId);
                bool isDone = state == RpgLandmarkQuestState.Completed;
                if (isDone != wantCompleted)
                    continue;

                int steps = tracker.GetQuestProgress(q.QuestId);
                string label = (useEnglish ? q.TitleEn : q.TitleZh) + " (" + steps + "/" + q.RequiredSteps + ")";
                if (!useEnglish) label += " — " + q.ObjectiveSummaryZh;
                bool tracked = tracker.TrackedQuestId == q.QuestId;
                Button btn = SpawnRow("QuestRow_" + q.QuestId, label,
                    actionLabel: useEnglish ? (isDone ? "Done" : tracked ? "Set" : "Track")
                        : (isDone ? "已完成" : tracked ? "追踪中" : "追踪"),
                    interactable: !isDone,
                    onClick: () =>
                    {
                        if (tracker.TrySetTrackedQuest(q.QuestId))
                        {
                            BaseEventData focus = null;
                            GameObject before = null;
                            if (questTrackButtons.TryGetValue(q.QuestId, out Button old))
                            {
                                before = old.gameObject;
                                focus = old.GetComponent<RpgMapJournalRowFocus>()?.SelectionOwner;
                                if (focus != null && focus.selectedObject != before)
                                    focus = null;
                            }

                            onTrackedQuestChanged?.Invoke(q.QuestId);
                            Refresh();
                            // Reuse the event source that actually selected the old row; the static
                            // current EventSystem need not be the selected row's owner.
                            if (focus != null && (focus.selectedObject == null || focus.selectedObject == before) &&
                                questTrackButtons.TryGetValue(q.QuestId, out Button current) && CanInvoke(current))
                            {
                                focus.selectedObject = current.gameObject;
                            }
                        }
                    });
                questTrackButtons[q.QuestId] = btn;
            }

            if (spawnedRows.Count == 0)
            {
                emptyStateText.text = useEnglish
                    ? (wantCompleted ? "No completed quests yet." : "All local quests complete.")
                    : (wantCompleted ? "尚未完成地标任务，探索本地区后再来查看。" : "本地区的地标任务已全部完成。");
                emptyStateText.gameObject.SetActive(true);
            }
            RefreshRowsLayout();
        }

        private void RefreshRowsLayout()
        {
            if (!rowScroll.isActiveAndEnabled)
                return;

            // The cue is drawn on the first frame, before the normal Canvas
            // layout pass would resize content for the newly built rows.
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowScroll.content);
            responsive.RefreshScrollCue();
        }

        private void BuildFastTravelRows(IReadOnlyList<RpgMapLandmarkMarker> markers)
        {
            for (int i = 0; i < markers.Count; i++)
            {
                RpgMapLandmarkMarker m = markers[i];
                if (!m.SupportsFastTravel)
                    continue;
                bool unlocked = tracker.IsMarkerDiscovered(m.Id);
                string label = (useEnglish ? m.TitleEn : m.TitleZh) + " (" + m.Tile.x + "," + m.Tile.y + ")";
                Button btn = SpawnRow("BeaconRow_" + m.Id, label,
                    actionLabel: useEnglish ? (unlocked ? "Go" : "Locked") : (unlocked ? "传送" : "未发现"),
                    interactable: unlocked,
                    onClick: () =>
                    {
                        if (tracker.TryGetFastTravelDestination(m.Id, out Vector2Int dest))
                            onFastTravelRequested?.Invoke(m.Id, dest);
                    });
                fastTravelButtons[m.Id] = btn;
            }
        }

        private void CreateTab(Transform tabBar, RpgQuestJournalTab tab, string title, float start, float end)
        {
            var tabObj = new GameObject("Tab_" + tab, typeof(RectTransform), typeof(Image), typeof(Button));
            tabObj.transform.SetParent(tabBar, false);
            var rect = tabObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(start + 0.006f, 0f);
            rect.anchorMax = new Vector2(end - 0.006f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var background = tabObj.GetComponent<Image>();
            tabBackgrounds[tab] = background;
            var tabButton = tabObj.GetComponent<Button>();
            tabButton.targetGraphic = background;
            tabButton.onClick.AddListener(() =>
            {
                if (CanInvoke(tabButton))
                    SetTab(tab);
            });

            var textObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(tabObj.transform, false);
            var labelRect = textObj.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var label = textObj.GetComponent<Text>();
            label.font = defaultFont;
            label.fontSize = 16;
            label.text = title;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.98f, 0.94f, 0.84f, 1f);
            label.raycastTarget = false;
        }

        private void RefreshTabAppearance()
        {
            foreach (KeyValuePair<RpgQuestJournalTab, Image> tab in tabBackgrounds)
                tab.Value.color = tab.Key == currentTab
                    ? new Color(0.26f, 0.35f, 0.46f, 1f)
                    : new Color(0.12f, 0.16f, 0.22f, 1f);
        }

        private Button SpawnRow(string name, string text, string actionLabel,
            bool interactable, Action onClick)
        {
            var rowObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowObj.transform.SetParent(rowContainer, false);
            var element = rowObj.GetComponent<LayoutElement>();
            element.minHeight = 64f;
            element.preferredHeight = 64f;
            var rowImage = rowObj.GetComponent<Image>();
            rowImage.color = new Color(0.12f, 0.15f, 0.20f, 0.85f);
            rowImage.raycastTarget = false;

            var labelObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObj.transform.SetParent(rowObj.transform, false);
            var labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.08f);
            labelRect.anchorMax = new Vector2(1f, 0.92f);
            labelRect.offsetMin = new Vector2(6f, 0f);
            labelRect.offsetMax = new Vector2(-78f, 0f);
            var labelText = labelObj.GetComponent<Text>();
            labelText.font = defaultFont;
            labelText.fontSize = 16;
            labelText.text = text;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.verticalOverflow = VerticalWrapMode.Truncate;
            labelText.color = Color.white;
            labelText.raycastTarget = false;

            var btnObj = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(rowObj.transform, false);
            var btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1f, 0.10f);
            btnRect.anchorMax = new Vector2(1f, 0.90f);
            btnRect.offsetMin = new Vector2(-70f, 0f);
            btnRect.offsetMax = new Vector2(-6f, 0f);
            var buttonImage = btnObj.GetComponent<Image>();
            buttonImage.color = interactable
                ? new Color(0.24f, 0.30f, 0.38f, 1f)
                : new Color(0.15f, 0.17f, 0.20f, 1f);
            var btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = buttonImage;
            btn.interactable = interactable;
            if (interactable)
                btnObj.AddComponent<RpgMapJournalRowFocus>().Reveal = () =>
                {
                    if (CanInvoke(btn))
                        ScrollFocusedRowIntoView((RectTransform)rowObj.transform);
                };
            if (onClick != null)
                btn.onClick.AddListener(() =>
                {
                    // A queued submit from a hidden or retired row must not
                    // change the active objective or trigger fast travel.
                    if (CanInvoke(btn))
                        onClick();
                });

            var btnTextObj = new GameObject("ButtonText", typeof(RectTransform), typeof(Text));
            btnTextObj.transform.SetParent(btnObj.transform, false);
            var btnLabelRect = btnTextObj.GetComponent<RectTransform>();
            btnLabelRect.anchorMin = Vector2.zero;
            btnLabelRect.anchorMax = Vector2.one;
            btnLabelRect.offsetMin = Vector2.zero;
            btnLabelRect.offsetMax = Vector2.zero;
            var btnText = btnTextObj.GetComponent<Text>();
            btnText.font = defaultFont;
            btnText.fontSize = 16;
            btnText.text = actionLabel;
            btnText.alignment = TextAnchor.MiddleCenter;
            btnText.color = interactable ? new Color(0.98f, 0.90f, 0.56f, 1f) : new Color(0.55f, 0.58f, 0.62f, 1f);
            btnText.raycastTarget = false;

            RpgLiveUiArtSkinOverhaul.SkinButton(btn);
            spawnedRows.Add(rowObj);
            return btn;
        }

        private void ScrollFocusedRowIntoView(RectTransform row)
        {
            if (rowScroll == null || !rowScroll.isActiveAndEnabled)
                return;

            // A tracked quest rebuilds the rows; ensure a newly selected row
            // has its real layout before measuring its distance to the viewport.
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowScroll.content);
            RectTransform viewport = rowScroll.viewport;
            Rect view = viewport.rect;
            Bounds content = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, rowScroll.content);
            float overflow = content.size.y - view.height;
            if (overflow <= 0.01f)
                return;

            Bounds item = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, row);
            float delta = item.max.y > view.yMax ? view.yMax - item.max.y :
                item.min.y < view.yMin ? view.yMin - item.min.y : 0f;
            if (Mathf.Abs(delta) > 0.01f)
            {
                rowScroll.StopMovement();
                rowScroll.verticalNormalizedPosition = Mathf.Clamp01(rowScroll.verticalNormalizedPosition - delta / overflow);
            }
        }

        private bool CanInvoke(Button btn)
        {
            return IsVisible && canvas != null && canvas.isActiveAndEnabled &&
                btn != null && btn.isActiveAndEnabled &&
                btn.gameObject.activeInHierarchy && btn.IsInteractable();
        }

        private void ClearRows()
        {
            questTrackButtons.Clear();
            fastTravelButtons.Clear();
            for (int i = 0; i < spawnedRows.Count; i++)
            {
                // In Play Mode Destroy is deferred; hide old children now so they
                // cannot overlap newly rebuilt scroll rows for one rendered frame.
                spawnedRows[i].SetActive(false);
                RpgPresentationMath.DestroySafe(spawnedRows[i]);
            }
            spawnedRows.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            visible = false;
            ClearRows();
            RpgPresentationMath.DestroySafe(rootObject);
        }
    }

    // Resize against the actual canvas (including a resized standalone window),
    // without refreshing rows or resetting their current focus and scroll.
    [ExecuteAlways]
    internal sealed class RpgMapJournalViewport : MonoBehaviour
    {
        private Canvas journalCanvas;
        private RectTransform panel;
        private RectTransform summary;
        private RectTransform tabs;
        private ScrollRect rowScroll;
        private RectTransform rows;
        private RectTransform scrollTrack;
        private RectTransform scrollThumb;

        internal void Bind(RectTransform target)
        {
            panel = target;
            journalCanvas = GetComponent<Canvas>();
            Fit();
        }

        internal void BindContent(RectTransform summaryText, RectTransform tabBar, ScrollRect scroll,
            RectTransform track, RectTransform thumb)
        {
            summary = summaryText;
            tabs = tabBar;
            rowScroll = scroll;
            rows = scroll.viewport;
            scrollTrack = track;
            scrollThumb = thumb;
            Fit();
        }

        private void OnEnable()
        {
            Canvas.preWillRenderCanvases += Fit;
            Fit();
        }

        private void OnDisable() => Canvas.preWillRenderCanvases -= Fit;
        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (panel == null)
                return;
            Vector2 viewport = ((RectTransform)transform).rect.size;
            // Camera-presented canvases can keep their old display rect until
            // the camera renders. Use the output target itself for that case.
            if (journalCanvas != null && journalCanvas.renderMode == RenderMode.ScreenSpaceCamera &&
                journalCanvas.worldCamera != null && journalCanvas.worldCamera.targetTexture != null)
            {
                RenderTexture output = journalCanvas.worldCamera.targetTexture;
                Rect view = journalCanvas.worldCamera.rect;
                float scale = Mathf.Max(0.0001f, journalCanvas.scaleFactor);
                viewport = new Vector2(output.width * view.width, output.height * view.height) / scale;
            }
            if (viewport.x <= 0f || viewport.y <= 0f)
                return;
            Vector2 size = new Vector2(
                Mathf.Clamp(viewport.x - 24f, 1f, 640f),
                Mathf.Clamp(viewport.y - 24f, 1f, 440f));
            if (panel.sizeDelta != size)
                panel.sizeDelta = size;

            // Keep the headline and wrapped summary separate from all three tabs.
            if (rows != null)
            {
                bool narrow = size.x < 480f;
                SetY(summary, narrow ? 0.71f : 0.76f, 0.85f);
                SetY(tabs, narrow ? 0.60f : 0.67f, narrow ? 0.70f : 0.75f);
                SetY(rows, 0.06f, narrow ? 0.58f : 0.65f);
                RefreshScrollCue();
            }
        }

        internal void RefreshScrollCue()
        {
            if (panel == null || scrollTrack == null || scrollThumb == null || rowScroll == null || rowScroll.content == null)
                return;

            float viewportHeight = rows.rect.height;
            float contentHeight = rowScroll.content.rect.height;
            bool overflows = panel.rect.width >= 240f && viewportHeight > 0f && contentHeight > viewportHeight + 0.5f;
            if (scrollTrack.gameObject.activeSelf != overflows)
                scrollTrack.gameObject.SetActive(overflows);
            if (!overflows)
                return;

            SetY(scrollTrack, rows.anchorMin.y, rows.anchorMax.y);
            float ratio = Mathf.Max(0.16f, viewportHeight / contentHeight);
            float bottom = (1f - ratio) * Mathf.Clamp01(rowScroll.verticalNormalizedPosition);
            SetY(scrollThumb, bottom, bottom + ratio);
        }

        private static void SetY(RectTransform rect, float min, float max)
        {
            if (rect.anchorMin.y != min) rect.anchorMin = new Vector2(rect.anchorMin.x, min);
            if (rect.anchorMax.y != max) rect.anchorMax = new Vector2(rect.anchorMax.x, max);
        }
    }

    // Handle only selection so pointer drag/wheel events are still allowed
    // to bubble to the owning ScrollRect.
    internal sealed class RpgMapJournalRowFocus : MonoBehaviour, ISelectHandler
    {
        internal Action Reveal { get; set; }
        internal BaseEventData SelectionOwner { get; private set; }

        public void OnSelect(BaseEventData eventData)
        {
            SelectionOwner = eventData;
            Reveal?.Invoke();
        }
    }
}
