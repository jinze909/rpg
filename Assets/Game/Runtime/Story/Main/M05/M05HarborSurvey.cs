using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Optional walk from the landing post. The regional journal and the
    /// story use the same Makinom variables. No separate world save slots.
    /// </summary>
    internal sealed class M05HarborSurvey : IDisposable
    {
        internal const string Mooring = "q.rsh.secure-tender-mooring";
        internal const float NarrowPortraitAspect = 0.60f;
        internal const int LandscapeButtonFontSize = 19;
        internal const int NarrowPortraitButtonFontSize = 38;
        internal const int LandscapePromptFontSize = 20;
        internal const int NarrowPortraitPromptFontSize = 38;

        private readonly GameObject root;
        private readonly Func<string, int> read;
        private readonly int arrival;
        private readonly M05LastFerry ferry;
        private readonly GameObject hud;
        private readonly Button journalButton;
        private readonly Text journalLabel;
        private readonly Button backButton;
        private readonly Text backLabel;
        private readonly RectTransform promptPlate;
        private readonly Text prompt;
        private readonly ViewportAspectWatcher aspectWatcher;
        private readonly string interact;
        private readonly bool english;
        private bool? narrowPortraitHud;
        private bool journalRequested;
        private bool returnRequested;
        private bool disposed;

        internal RpgMapPlayableSession Session { get; }

        internal static bool IsNarrowPortrait(float aspect) =>
            aspect > 0f && !float.IsInfinity(aspect) && aspect <= NarrowPortraitAspect;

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
                ferry = new M05LastFerry(Session.Host, getInt, setInt, english);
                // The bow drifts first. Untracked, the top-right guide points at
                // the nearest unseen landmark, 125 tiles east, while the prompt
                // says to go to the west bollard: point it at the berth until
                // the tender is moored (finished quests let go by themselves).
                if (Session.Host.Tracker.GetQuestProgress(Mooring) < 2)
                    Session.Host.Tracker.TrySetTrackedQuest(Mooring);

                hud = new GameObject("M05 survey controls", typeof(RectTransform),
                    typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                hud.transform.SetParent(root.transform, false);
                var canvas = hud.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 45;
                RpgUiTheme.FitReferenceArea(hud.GetComponent<CanvasScaler>(), new Vector2(960f, 540f));
                var rect = (RectTransform)hud.transform;
                journalButton = Control(rect, "M05 survey journal", 0f,
                    Hint(RpgInputAdapter.WorldModalKeyboardShortcutLabel(RpgMapModalKind.QuestJournal)) +
                    Copy("m05.harbor_survey.action.journal"), out journalLabel);
                journalButton.onClick.AddListener(() => journalRequested = true);
                backButton = Control(rect, "M05 return to quay", 50f,
                    Hint(RpgInputAdapter.GameplayKeyboardBackLabel()) + Copy("m05.harbor_survey.action.back"),
                    out backLabel);
                backButton.onClick.AddListener(() => returnRequested = true);
                interact = Hint(RpgInputAdapter.GameplayKeyboardInteractionLabel());
                prompt = RpgUiTheme.CreateHudPlate(rect, "M05 survey hint", new Vector2(0.5f, 0f),
                    new Vector2(0f, 47f), new Vector2(744f, 68f), LandscapePromptFontSize,
                    RpgUiTheme.CardAccentColor, out GameObject promptPlateObject);
                promptPlate = (RectTransform)promptPlateObject.transform;
                RpgLiveUiArtSkinOverhaul.SkinHierarchy(Session.MinimapHud.RootObject.transform);
                RpgLiveUiArtSkinOverhaul.SkinHierarchy(hud.transform);
                aspectWatcher = hud.AddComponent<ViewportAspectWatcher>();
                aspectWatcher.AspectChanged = LayoutForViewportAspect;
                LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                RefreshHint();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            if (disposed || hud == null || prompt == null || promptPlate == null ||
                journalButton == null || journalLabel == null || backButton == null || backLabel == null)
                return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            bool portrait = IsNarrowPortrait(aspect);
            if (narrowPortraitHud == portrait)
                return;
            narrowPortraitHud = portrait;

            Vector2 buttonSize = portrait ? new Vector2(560f, 132f) : new Vector2(234f, 44f);
            float buttonX = portrait ? 298f : 133f;
            float firstY = portrait ? -84f : -38f;
            float stepY = portrait ? 148f : 50f;
            int buttonFont = portrait ? NarrowPortraitButtonFontSize : LandscapeButtonFontSize;
            int buttonMinFont = portrait ? 26 : 10;
            ApplyControlLayout(journalButton, journalLabel, buttonSize,
                new Vector2(buttonX, firstY), buttonFont, buttonMinFont);
            ApplyControlLayout(backButton, backLabel, buttonSize,
                new Vector2(buttonX, firstY - stepY), buttonFont, buttonMinFont);

            Vector2 promptSize = portrait ? new Vector2(880f, 168f) : new Vector2(744f, 68f);
            promptPlate.anchoredPosition = portrait ? new Vector2(0f, 102f) : new Vector2(0f, 47f);
            promptPlate.sizeDelta = promptSize;
            prompt.rectTransform.sizeDelta = promptSize -
                new Vector2(portrait ? 32f : 16f, portrait ? 20f : 6f);
            int promptFont = portrait ? NarrowPortraitPromptFontSize : LandscapePromptFontSize;
            prompt.fontSize = promptFont;
            prompt.resizeTextMaxSize = promptFont;
            prompt.resizeTextMinSize = portrait ? 28 : Mathf.Max(10, LandscapePromptFontSize - 4);
        }

        private static void ApplyControlLayout(Button button, Text label, Vector2 size,
            Vector2 anchoredPosition, int fontSize, int minFontSize)
        {
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
            label.fontSize = fontSize;
            label.resizeTextMaxSize = fontSize;
            label.resizeTextMinSize = minFontSize;
        }

        // M9: copy lives in tools/localization/strings/m05_harbor.json and the saved
        // "Rpg UI" tables, read in the language this survey was opened with.
        private string Copy(string key) =>
            RpgUiLocalization.Get(key, english ? RpgUiLocalization.English : RpgUiLocalization.Chinese);

        private static string Hint(string key) => string.IsNullOrEmpty(key) ? "" : "[" + key + "] ";

        private static Button Control(RectTransform parent, string name, float offset, string text, out Text label)
        {
            Button button = RpgUiTheme.CreateButton(parent, name, Vector2.zero,
                new Vector2(234f, 44f), LandscapeButtonFontSize, out label);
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
                    if (!Session.MinimapHud.IsOverviewMode)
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
            {
                Session.ToggleOverviewMap();
                return true;
            }
            // Don't commit the only crossing while the map obscures the lamps.
            if (Session.MinimapHud.IsOverviewMode)
                return true;

            bool moved = Session.StepMovement(frame.Move, seconds, frame.Sprint);
            if (moved || frame.InteractPressed)
                RefreshHint(frame.InteractPressed);
            return true;
        }

        private void RefreshHint(bool pressed = false)
        {
            var host = Session.Host;
            if (host.FindNearbyMarker(out var marker))
            {
                if (marker.LinkedQuestId == Mooring && host.Tracker.GetQuestProgress(Mooring) < 2)
                {
                    bool bow = host.Tracker.GetQuestProgress(Mooring) == 0;
                    var post = bow ? RpgMapLayout.WestPost : RpgMapLayout.EastPost;
                    bool nearby = (host.PlayerPosition - ((Vector2)post + Vector2.one * 0.5f)).sqrMagnitude <= 2.25f * 2.25f;
                    if (pressed && nearby && Advance())
                        return;
                    if (bow)
                        prompt.text = nearby ? interact + Copy("m05.harbor_survey.mooring.tie_bow")
                            : Copy("m05.harbor_survey.mooring.bow_drifting");
                    else
                        prompt.text = nearby ? interact + Copy("m05.harbor_survey.mooring.leave_slack")
                            : Copy("m05.harbor_survey.mooring.bow_secured");
                    return;
                }

                if (ferry.TryOffer(marker, pressed, interact, out string hint, out bool changed))
                {
                    if (changed)
                        AfterInteraction();
                    else
                        prompt.text = hint;
                    return;
                }

                if (!string.IsNullOrEmpty(marker.LinkedQuestId) && marker.Category != RpgMapMarkerCategory.DangerZone &&
                    host.Tracker.GetQuestState(marker.LinkedQuestId) != RpgLandmarkQuestState.Completed)
                {
                    if (pressed && Advance())
                        return;
                    prompt.text = interact + (english ? marker.TitleEn : marker.TitleZh);
                    return;
                }
            }
            prompt.text = Copy("m05.harbor_survey.idle");
        }

        private bool Advance()
        {
            if (!Session.Host.TryInteractNearbyLandmarkQuest(1, out _)) return false;
            AfterInteraction();
            return true;
        }

        private void AfterInteraction()
        {
            Session.SyncHud();
            ferry.SyncVisuals();
            RefreshHint();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (aspectWatcher != null) aspectWatcher.AspectChanged = null;
            if (journalButton != null) journalButton.onClick.RemoveAllListeners();
            if (backButton != null) backButton.onClick.RemoveAllListeners();
            if (root != null) root.SetActive(false);
            ferry?.Dispose();
            Session?.Dispose();
            RpgPresentationMath.DestroySafe(root);
        }

        private sealed class ViewportAspectWatcher : UIBehaviour
        {
            public Action<float> AspectChanged;

            protected override void OnRectTransformDimensionsChange()
            {
                if (AspectChanged == null)
                    return;
                var rectTransform = transform as RectTransform;
                if (rectTransform == null)
                    return;
                Rect rect = rectTransform.rect;
                if (rect.width > 0f && rect.height > 0f)
                    AspectChanged(rect.width / rect.height);
            }
        }
    }
}
