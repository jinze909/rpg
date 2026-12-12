using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Optional walk from the landing post. The regional journal and the
    /// story use the same Makinom variables. No separate world save slots.
    /// </summary>
    internal sealed class M05HarborSurvey : IDisposable
    {
        private const string Mooring = "q.rsh.secure-tender-mooring";
        private readonly GameObject root;
        private readonly Func<string, int> read;
        private readonly int arrival;
        private readonly RpgMapDecorRenderer decor;
        private readonly GameObject hud;
        private readonly Text prompt;
        private readonly string interact;
        private readonly bool english;
        private bool journalRequested;
        private bool returnRequested;
        private bool disposed;

        internal RpgMapPlayableSession Session { get; }

        internal M05HarborSurvey(Transform parent, Func<string, int> getInt, Action<string, int> setInt)
        {
            read = getInt;
            arrival = read(M05LandingFacts.ArrivalSequenceKey);
            english = RpgUiLocalization.Language == RpgUiLocalization.English;
            root = new GameObject("M05 outer berth survey");
            root.transform.SetParent(parent, false);
            try
            {
                Session = new RpgMapPlayableSession(root.transform, RpgWorldMapId.RedSaltHarbor,
                    getInt, setInt, streamingRadiusChunks: 1, useEnglish: english);
                Session.JournalPanel.AddCloseButton();
                var host = Session.Host;
                var berth = host.Layout.PlayerSpawn;
                decor = RpgMapDecorRenderer.Build(host.ChunkRenderer.RootObject.transform,
                    new[] {
                        new RpgMapDecor("boat", berth.x, berth.y - 4, 0, 0),
                        new RpgMapDecor("rope_coil", RpgMapLayout.WestPost.x + 1, berth.y - 1, 0, 0),
                        new RpgMapDecor("rope_coil", RpgMapLayout.EastPost.x - 1, berth.y - 1, 0, 0)
                    }, RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);

                hud = new GameObject("M05 survey controls", typeof(RectTransform),
                    typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                hud.transform.SetParent(root.transform, false);
                var canvas = hud.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 45;
                RpgUiTheme.FitReferenceArea(hud.GetComponent<CanvasScaler>(), new Vector2(960f, 540f));
                var rect = (RectTransform)hud.transform;
                var journal = Control(rect, "M05 survey journal", 0f,
                    Hint(RpgInputAdapter.WorldModalKeyboardShortcutLabel(RpgMapModalKind.QuestJournal)) +
                    (english ? "Journal" : "地标日志"));
                journal.onClick.AddListener(() => journalRequested = true);
                var back = Control(rect, "M05 return to quay", 50f,
                    Hint(RpgInputAdapter.GameplayKeyboardBackLabel()) + (english ? "Return to quay" : "返回码头"));
                back.onClick.AddListener(() => returnRequested = true);
                interact = Hint(RpgInputAdapter.GameplayKeyboardInteractionLabel());
                prompt = RpgUiTheme.CreateHudPlate(rect, "M05 survey hint", new Vector2(0.5f, 0f),
                    new Vector2(0f, 38f), new Vector2(644f, 48f), 20, RpgUiTheme.CardAccentColor, out _);
                RpgLiveUiArtSkinOverhaul.SkinHierarchy(hud.transform);
                RefreshHint();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static string Hint(string key) => string.IsNullOrEmpty(key) ? "" : "[" + key + "] ";

        private static Button Control(RectTransform parent, string name, float offset, string text)
        {
            Button button = RpgUiTheme.CreateButton(parent, name, Vector2.zero,
                new Vector2(234f, 44f), 19, out Text label);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(133f, -38f - offset);
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        internal bool Tick(float seconds) => Tick(seconds, RpgInputAdapter.ReadWorldMap());

        internal bool Tick(float seconds, RpgMapInputFrame frame)
        {
            if (disposed || root == null || hud == null || prompt == null || Session.IsDisposed || Session.JournalPanel.IsDisposed ||
                Session.MinimapHud.IsDisposed || Session.Host.HeroVisual.IsDisposed ||
                read(M05LandingFacts.ArrivalSequenceKey) != arrival || read(M05LandingFacts.ConfirmedKey) != 1)
                return false;

            // Start/Tab opens the journal on this outing. M expands the chart.
            bool journal = journalRequested || frame.ToggleOverviewMapPressed ||
                frame.RequestedModalToggle == RpgMapModalKind.QuestJournal;
            bool back = returnRequested || frame.CloseModalPressed;
            journalRequested = returnRequested = false;
            // Travel and the close button can dismiss the book during an
            // EventSystem update. Consume that frame before movement resumes.
            if (!hud.activeSelf)
            {
                if (back || journal)
                {
                    Session.JournalPanel.Hide();
                }
                else if (frame.RequestedModalToggle == RpgMapModalKind.FastTravelBeacons)
                {
                    // A second modal hotkey switches the visible journal tab
                    // without briefly handing movement back to the world.
                    Session.ToggleJournal(RpgQuestJournalTab.FastTravelBeacons);
                    Session.JournalPanel.FocusCurrentTab();
                    return true;
                }
                else if (frame.RequestedModalToggle == RpgMapModalKind.WorldAtlas)
                {
                    // The overview chart and journal are mutually exclusive
                    // in this compact survey; restore its HUD before opening it.
                    Session.JournalPanel.Hide();
                    hud.SetActive(true);
                    Session.MinimapHud.RootObject.SetActive(true);
                    Session.ToggleOverviewMap();
                    RefreshHint();
                    return true;
                }
                if (!Session.JournalPanel.IsVisible)
                {
                    hud.SetActive(true);
                    Session.MinimapHud.RootObject.SetActive(true);
                    RefreshHint();
                }
                return true;
            }
            if (back)
            {
                if (!Session.MinimapHud.IsOverviewMode) return false;
                Session.ToggleOverviewMap();
                return true;
            }
            if (journal || frame.RequestedModalToggle == RpgMapModalKind.FastTravelBeacons)
            {
                Session.ToggleJournal(journal ? RpgQuestJournalTab.ActiveQuests : RpgQuestJournalTab.FastTravelBeacons);
                hud.SetActive(false);
                Session.MinimapHud.RootObject.SetActive(false);
                Session.JournalPanel.FocusCurrentTab();
                return true;
            }
            if (frame.RequestedModalToggle == RpgMapModalKind.WorldAtlas)
                Session.ToggleOverviewMap();

            bool moved = Session.StepMovement(frame.Move, seconds, frame.Sprint);
            if (frame.InteractPressed && CanInspect(out _))
            {
                // No generic rest or danger encounter here: this trip has
                // no healing or combat handoff. Only the landmark may advance.
                if (Session.Host.TryInteractNearbyLandmarkQuest(1, out _))
                    Session.SyncHud();
            }
            if (moved || frame.InteractPressed)
                RefreshHint();
            return true;
        }

        private bool CanInspect(out RpgMapLandmarkMarker marker)
        {
            var host = Session.Host;
            if (!host.FindNearbyMarker(out marker) || string.IsNullOrEmpty(marker.LinkedQuestId) ||
                marker.Category == RpgMapMarkerCategory.DangerZone ||
                host.Tracker.GetQuestState(marker.LinkedQuestId) == RpgLandmarkQuestState.Completed)
                return false;
            if (marker.LinkedQuestId != Mooring) return true;

            // The same cleat cannot take both ends of the boat. Reopening
            // the map derives the next post from the saved quest step.
            Vector2Int post = host.Tracker.GetQuestProgress(Mooring) == 0
                ? RpgMapLayout.WestPost : RpgMapLayout.EastPost;
            return (host.PlayerPosition - ((Vector2)post + Vector2.one * 0.5f)).sqrMagnitude <= 2.25f * 2.25f;
        }

        private void RefreshHint()
        {
            bool nearby = CanInspect(out RpgMapLandmarkMarker marker);
            var tracker = Session.Host.Tracker;
            int steps = tracker.GetQuestProgress(Mooring);
            // Each secured end takes one coil off the planks.
            for (int i = 1; i < decor.Count; i++)
                if (decor.Renderers[i] != null)
                    decor.Renderers[i].enabled = i > steps;
            if (marker.LinkedQuestId == Mooring)
            {
                if (steps == 0)
                    prompt.text = nearby ? interact + (english ? "Tie the bow line" : "系紧船头缆")
                        : (english ? "The bow is drifting. Find the west post." : "船头在往外漂。去西边的缆桩旁。");
                else if (steps == 1)
                    prompt.text = nearby ? interact + (english ? "Leave slack for low tide" : "给退潮留出余绳")
                        : (english ? "Bow secured. Take the stern line to the east post." : "船头稳了。带着船尾缆去东桩。");
                else
                    prompt.text = english ? "Both lines hold. The tide can fall safely." : "两根缆绳都吃住劲了。退潮时，小艇也能浮稳。";
            }
            else if (nearby)
                prompt.text = interact + (english ? marker.TitleEn : marker.TitleZh);
            else
                prompt.text = english ? "Follow a landmark in the journal." : "在地标日志里选一个去处，跟随右上角的指引。";
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (root != null) root.SetActive(false);
            decor?.Dispose();
            Session?.Dispose();
            RpgPresentationMath.DestroySafe(root);
        }
    }
}
