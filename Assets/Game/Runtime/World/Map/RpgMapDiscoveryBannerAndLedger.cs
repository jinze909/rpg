using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public readonly struct RpgMapProgress
    {
        public RpgMapProgress(
            RpgWorldMapId mapId,
            string displayNameZh,
            int discoveredMarkers,
            int totalMarkers,
            int completedQuests,
            int totalQuests,
            int unlockedBeacons,
            int totalBeacons,
            int clearedDangerZones,
            int totalDangerZones)
        {
            MapId = mapId;
            DisplayNameZh = displayNameZh;
            DiscoveredMarkers = discoveredMarkers;
            TotalMarkers = totalMarkers;
            CompletedQuests = completedQuests;
            TotalQuests = totalQuests;
            UnlockedBeacons = unlockedBeacons;
            TotalBeacons = totalBeacons;
            ClearedDangerZones = clearedDangerZones;
            TotalDangerZones = totalDangerZones;
        }

        public RpgWorldMapId MapId { get; }
        public string DisplayNameZh { get; }
        public int DiscoveredMarkers { get; }
        public int TotalMarkers { get; }
        public int CompletedQuests { get; }
        public int TotalQuests { get; }
        public int UnlockedBeacons { get; }
        public int TotalBeacons { get; }
        public int ClearedDangerZones { get; }
        public int TotalDangerZones { get; }
    }

    public readonly struct RpgMapGlobalProgress
    {
        public RpgMapGlobalProgress(
            IReadOnlyList<RpgMapProgress> perMap,
            int discoveredMarkers,
            int totalMarkers,
            int completedQuests,
            int totalQuests,
            int unlockedBeacons,
            int totalBeacons,
            int clearedDangerZones,
            int totalDangerZones)
        {
            PerMap = perMap;
            DiscoveredMarkers = discoveredMarkers;
            TotalMarkers = totalMarkers;
            CompletedQuests = completedQuests;
            TotalQuests = totalQuests;
            UnlockedBeacons = unlockedBeacons;
            TotalBeacons = totalBeacons;
            ClearedDangerZones = clearedDangerZones;
            TotalDangerZones = totalDangerZones;
        }

        public IReadOnlyList<RpgMapProgress> PerMap { get; }
        public int DiscoveredMarkers { get; }
        public int TotalMarkers { get; }
        public int CompletedQuests { get; }
        public int TotalQuests { get; }
        public int UnlockedBeacons { get; }
        public int TotalBeacons { get; }
        public int ClearedDangerZones { get; }
        public int TotalDangerZones { get; }

        public float CompletionPercent
        {
            get
            {
                int denom = TotalMarkers + TotalQuests;
                if (denom <= 0) return 0f;
                return Mathf.Clamp((DiscoveredMarkers + CompletedQuests) * 100f / denom, 0f, 100f);
            }
        }
    }

    /// <summary>
    /// Aggregates world-map exploration progress across all four maps directly
    /// from Makinom variable readers for ReturnStoryLedger and UI summaries.
    /// </summary>
    public static class RpgMapLedgerSummary
    {
        public static RpgMapGlobalProgress Capture(Func<string, int> getInt)
        {
            Func<string, int> safeRead = getInt ?? (_ => 0);
            var perMap = new List<RpgMapProgress>(RpgExpandedWorldScale.AllSpecs.Count);

            int sumDisc = 0, sumTotMarkers = 0;
            int sumDoneQ = 0, sumTotQ = 0;
            int sumBeacons = 0, sumTotBeacons = 0;
            int sumCleared = 0, sumTotDanger = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(spec.MapId);
                IReadOnlyList<RpgLandmarkQuestDefinition> quests = RpgWorldLandmarkCatalog.GetQuests(spec.MapId);

                int disc = 0, unlockedBeacons = 0, totalBeacons = 0, clearedDanger = 0, totalDanger = 0;
                for (int i = 0; i < markers.Count; i++)
                {
                    RpgMapLandmarkMarker m = markers[i];
                    bool isDisc = safeRead(RpgMapExplorationTracker.MarkerDiscoveryKey(m.Id)) == 1;
                    if (isDisc) disc++;
                    if (m.SupportsFastTravel)
                    {
                        totalBeacons++;
                        if (isDisc) unlockedBeacons++;
                    }
                    if (m.Category == RpgMapMarkerCategory.DangerZone)
                    {
                        totalDanger++;
                        if (safeRead(RpgWorldOrkExplorationBridge.DangerClearedKey(m.Id)) == 1)
                            clearedDanger++;
                    }
                }

                int doneQ = 0;
                for (int i = 0; i < quests.Count; i++)
                {
                    RpgLandmarkQuestDefinition q = quests[i];
                    if (safeRead(RpgMapExplorationTracker.QuestProgressKey(q.QuestId)) >= q.RequiredSteps)
                        doneQ++;
                }

                perMap.Add(new RpgMapProgress(
                    spec.MapId, spec.DisplayNameZh,
                    disc, markers.Count, doneQ, quests.Count,
                    unlockedBeacons, totalBeacons, clearedDanger, totalDanger));

                sumDisc += disc;
                sumTotMarkers += markers.Count;
                sumDoneQ += doneQ;
                sumTotQ += quests.Count;
                sumBeacons += unlockedBeacons;
                sumTotBeacons += totalBeacons;
                sumCleared += clearedDanger;
                sumTotDanger += totalDanger;
            }

            return new RpgMapGlobalProgress(
                perMap, sumDisc, sumTotMarkers, sumDoneQ, sumTotQ,
                sumBeacons, sumTotBeacons, sumCleared, sumTotDanger);
        }

        public static string FormatLedgerSummaryZh(RpgMapGlobalProgress progress)
        {
            return "大世界探索总进度 " + Mathf.RoundToInt(progress.CompletionPercent) +
                "% | 地标 " + progress.DiscoveredMarkers + "/" + progress.TotalMarkers +
                " | 地标任务 " + progress.CompletedQuests + "/" + progress.TotalQuests +
                " | 传送灯标 " + progress.UnlockedBeacons + "/" + progress.TotalBeacons +
                " | 高危清障 " + progress.ClearedDangerZones + "/" + progress.TotalDangerZones;
        }
    }

    /// <summary>
    /// Queued retro RPG toast banner HUD announcing landmark discoveries,
    /// unlocked fast-travel beacons, completed landmark quests, and cleared
    /// danger zones during world-map world exploration.
    /// </summary>
    public sealed class RpgMapDiscoveryBannerHud : IDisposable
    {
        public const float DefaultDisplaySeconds = 3.2f;

        private readonly struct BannerEntry
        {
            public BannerEntry(
                string headline,
                string subtitle,
                float durationSeconds,
                Func<string> headlineResolver = null,
                Func<string> subtitleResolver = null)
            {
                Headline = headline;
                Subtitle = subtitle;
                DurationSeconds = durationSeconds;
                HeadlineResolver = headlineResolver;
                SubtitleResolver = subtitleResolver;
            }

            public string Headline { get; }
            public string Subtitle { get; }
            public float DurationSeconds { get; }
            public Func<string> HeadlineResolver { get; }
            public Func<string> SubtitleResolver { get; }

            public string ResolveHeadline() => HeadlineResolver != null ? HeadlineResolver() : Headline;
            public string ResolveSubtitle() => SubtitleResolver != null ? SubtitleResolver() : Subtitle;
        }

        private readonly GameObject rootObject;
        private readonly GameObject bannerPanel;
        private readonly Text headlineText;
        private readonly Text subtitleText;
        private readonly Queue<BannerEntry> queue = new Queue<BannerEntry>();
        private BannerEntry currentEntry;
        private bool hasCurrentEntry;
        private float remainingSeconds;
        private bool showing;
        private bool localeSubscribed;
        private bool disposed;

        public GameObject RootObject => rootObject;
        public bool IsShowing => !IsDisposed && showing;
        public int QueuedCount => queue.Count;
        public string CurrentHeadline => headlineText != null ? headlineText.text : string.Empty;
        public string CurrentSubtitle => subtitleText != null ? subtitleText.text : string.Empty;
        public bool IsDisposed => disposed || rootObject == null;

        public RpgMapDiscoveryBannerHud(Transform parent)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));

            rootObject = new GameObject("RpgMapDiscoveryBannerHud",
                typeof(RectTransform), typeof(Canvas));
            rootObject.transform.SetParent(parent, false);
            try
            {
                var canvas = rootObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 60;

                bannerPanel = new GameObject("BannerPanel", typeof(RectTransform), typeof(Image));
                bannerPanel.transform.SetParent(rootObject.transform, false);
                var rect = bannerPanel.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -20f);
                rect.sizeDelta = new Vector2(460f, 58f);
                var panelImage = bannerPanel.GetComponent<Image>();
                panelImage.color = new Color(0.08f, 0.10f, 0.14f, 0.92f);
                panelImage.raycastTarget = false;

                // Use the same bundled Chinese glyphs as the story, dock and weather HUD.
                Font font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();

                var hObj = new GameObject("Headline", typeof(RectTransform), typeof(RpgCjkText));
                hObj.transform.SetParent(bannerPanel.transform, false);
                headlineText = hObj.GetComponent<RpgCjkText>();
                SetBannerTextRow(headlineText, 0.5f, 1f);
                headlineText.font = font;
                headlineText.fontSize = 15;
                headlineText.alignment = TextAnchor.MiddleCenter;
                headlineText.color = new Color(1.0f, 0.88f, 0.54f, 1f);
                RpgCjkText.FollowTextSize(headlineText);

                var sObj = new GameObject("Subtitle", typeof(RectTransform), typeof(RpgCjkText));
                sObj.transform.SetParent(bannerPanel.transform, false);
                subtitleText = sObj.GetComponent<RpgCjkText>();
                SetBannerTextRow(subtitleText, 0f, 0.5f);
                subtitleText.font = font;
                subtitleText.fontSize = 12;
                subtitleText.alignment = TextAnchor.MiddleCenter;
                subtitleText.color = new Color(0.86f, 0.90f, 0.95f, 1f);
                RpgCjkText.FollowTextSize(subtitleText);

                bannerPanel.SetActive(false);

                RpgUiLocalization.Changed += HandleLocaleChanged;
                localeSubscribed = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public bool EnqueueLandmarkDiscovered(RpgMapLandmarkMarker marker)
        {
            return EnqueueEntry(new BannerEntry(
                FormatLandmarkHeadline(marker),
                FormatLandmarkSubtitle(marker),
                DefaultDisplaySeconds,
                () => FormatLandmarkHeadline(marker),
                () => FormatLandmarkSubtitle(marker)));
        }

        public bool EnqueueQuestCompleted(RpgLandmarkQuestRewardResult result)
        {
            string rewardSummary = result.RewardSummaryZh ?? string.Empty;
            return EnqueueEntry(new BannerEntry(
                FormatQuestHeadline(result),
                rewardSummary,
                DefaultDisplaySeconds,
                () => FormatQuestHeadline(result),
                () => rewardSummary));
        }

        public bool Enqueue(string headline, string subtitle, float durationSeconds = DefaultDisplaySeconds)
        {
            return EnqueueEntry(new BannerEntry(headline, subtitle ?? string.Empty, durationSeconds));
        }

        private bool EnqueueEntry(BannerEntry entry)
        {
            string resolvedHeadline = entry.ResolveHeadline();
            if (IsDisposed || string.IsNullOrEmpty(resolvedHeadline) ||
                float.IsNaN(entry.DurationSeconds) || float.IsInfinity(entry.DurationSeconds) ||
                entry.DurationSeconds <= 0f)
                return false;

            if (!showing)
                Present(entry);
            else
                queue.Enqueue(entry);
            return true;
        }

        public void Step(float deltaSeconds)
        {
            if (IsDisposed || !showing ||
                float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) ||
                deltaSeconds <= 0f)
                return;

            remainingSeconds -= deltaSeconds;
            if (remainingSeconds > 0f)
                return;

            if (queue.Count > 0)
            {
                Present(queue.Dequeue());
            }
            else
            {
                showing = false;
                hasCurrentEntry = false;
                remainingSeconds = 0f;
                bannerPanel.SetActive(false);
            }
        }

        private static string FormatLandmarkHeadline(RpgMapLandmarkMarker marker)
        {
            string prefix = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                ? "发现新地标 · "
                : "New Landmark · ";
            return prefix + marker.TitleZh;
        }

        private static string FormatLandmarkSubtitle(RpgMapLandmarkMarker marker)
        {
            if (RpgUiLocalization.Language == RpgUiLocalization.Chinese)
            {
                return marker.SupportsFastTravel
                    ? "已解锁快速传送灯标 · 坐标 (" + marker.Tile.x + "," + marker.Tile.y + ")"
                    : "已标记至大地图 · 坐标 (" + marker.Tile.x + "," + marker.Tile.y + ")";
            }

            return marker.SupportsFastTravel
                ? "Fast-Travel Beacon Unlocked · (" + marker.Tile.x + "," + marker.Tile.y + ")"
                : "Marked on World Map · (" + marker.Tile.x + "," + marker.Tile.y + ")";
        }

        private static string FormatQuestHeadline(RpgLandmarkQuestRewardResult result)
        {
            string prefix = RpgUiLocalization.Language == RpgUiLocalization.Chinese
                ? "地标任务完成 · "
                : "Landmark Quest Complete · ";
            return prefix + result.TitleZh;
        }

        private void HandleLocaleChanged()
        {
            if (IsDisposed)
                return;

            Font font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            if (font != null)
            {
                if (headlineText != null) headlineText.font = font;
                if (subtitleText != null) subtitleText.font = font;
            }

            if (showing && hasCurrentEntry)
            {
                if (headlineText != null) headlineText.text = currentEntry.ResolveHeadline();
                if (subtitleText != null) subtitleText.text = currentEntry.ResolveSubtitle();
            }
        }

        private static void SetBannerTextRow(Text text, float bottom, float top)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, bottom);
            rect.anchorMax = new Vector2(1f, top);
            rect.offsetMin = new Vector2(12f, 2f);
            rect.offsetMax = new Vector2(-12f, -2f);
            text.raycastTarget = false;
        }

        private void Present(BannerEntry entry)
        {
            currentEntry = entry;
            hasCurrentEntry = true;
            showing = true;
            remainingSeconds = entry.DurationSeconds;
            Font font = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
            if (font != null)
            {
                headlineText.font = font;
                subtitleText.font = font;
            }
            headlineText.text = entry.ResolveHeadline();
            subtitleText.text = entry.ResolveSubtitle();
            bannerPanel.SetActive(true);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (localeSubscribed)
            {
                RpgUiLocalization.Changed -= HandleLocaleChanged;
                localeSubscribed = false;
            }
            showing = false;
            hasCurrentEntry = false;
            queue.Clear();
            RpgPresentationMath.DestroySafe(rootObject);
        }
    }
}
