using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>A story-local pause overlay; the host owns input context and scene lifetime.</summary>
    internal sealed class RpgStoryPauseView : IDisposable
    {
        internal const int PauseCanvasSortingOrder = 182;

        private sealed class ModalFocusKeeper : MonoBehaviour
        {
            private RpgStoryPauseView owner;
            internal void Bind(RpgStoryPauseView view) => owner = view;
            private void LateUpdate() => owner?.KeepModalFocus();
        }

        private readonly GameObject root;
        private GameObject lastModalSelection;
        private readonly RectTransform page;
        private readonly Text heading;
        private readonly Text detail;
        private readonly Text resumeLabel;
        private readonly Text audioLabel;
        private readonly Text languageLabel;
        private readonly Text textSpeedLabel;
        private readonly Text textSizeLabel;
        private readonly Text consequencesLabel;
        private readonly Text logLabel;
        private readonly Text exitLabel;
        private readonly Button audioButton;
        private readonly Button languageButton;
        private readonly Button textSpeedButton;
        private readonly Button textSizeButton;
        private readonly Button consequencesButton;
        private readonly Button logButton;
        private readonly GameObject cardObject;
        private readonly GameObject logPanel;
        private readonly Text logTitle;
        private readonly Text logBody;
        private readonly Button logOlder;
        private readonly Button logNewer;
        private readonly Button logClose;
        private readonly Text logOlderLabel;
        private readonly Text logNewerLabel;
        private readonly Text logCloseLabel;
        private int logPage;
        private int logAnchor;
        private List<string> logPages = new List<string>();
        private readonly List<int> logPageEnds = new List<int>();
        private bool portraitLog;
        private readonly Action onResume;
        private readonly bool resumeWorldMap;
        private readonly Action onExit;
        private readonly int openedFrame;
        private int confirmFrame;
        private bool confirming;
        private bool disposed;

        internal Button ResumeButton { get; }
        internal Button ExitButton { get; }
        internal Button LogButton => logButton;
        internal Button ChoiceConsequencesButton => consequencesButton;
        internal Button TextSizeButton => textSizeButton;
        internal Text TextSizeLabel => textSizeLabel;
        internal Text ChoiceConsequencesLabel => consequencesLabel;
        internal GameObject LogPanel => logPanel;
        internal Text LogBody => logBody;
        internal Button LogOlderButton => logOlder;
        internal Button LogCloseButton => logClose;

        internal RpgStoryPauseView(Transform parent, float aspect, Action resume, Action exit)
        {
            resumeWorldMap = RpgInputAdapter.IsWorldMapContextActive;
            onResume = resume;
            onExit = exit;
            openedFrame = Time.frameCount;
            root = RpgUiTheme.CreateOverlayCanvas(parent, "Story pause canvas", PauseCanvasSortingOrder, out page,
                backdropColor: Color.clear, paperColor: Color.clear);
            // The card uses the 960x540 safe area, but the modal shield
            // must also cover the added sides/top/bottom on other ratios.
            var scrim = RpgUiTheme.CreatePanel(root.transform, "Pause scrim", Vector2.zero,
                new Color(0.02f, 0.03f, 0.04f, 0.75f));
            scrim.transform.SetSiblingIndex(page.GetSiblingIndex());
            scrim.rectTransform.anchorMin = Vector2.zero;
            scrim.rectTransform.anchorMax = Vector2.one;
            scrim.rectTransform.offsetMin = Vector2.zero;
            scrim.rectTransform.offsetMax = Vector2.zero;
            scrim.raycastTarget = true;
            Transform card = RpgUiTheme.CreateBorderedPanel(page, "Pause card",
                Vector2.zero, LandscapeCardSize).transform;
            cardObject = card.gameObject;
            heading = RpgUiTheme.CreateLabel(card, 28, new Vector2(0f, LandscapeHeadingY),
                new Vector2(428f, 42f), RpgUiTheme.NameplateTextColor);
            detail = RpgUiTheme.CreateLabel(card, 18, new Vector2(0f, LandscapeDetailY),
                new Vector2(428f, 44f), RpgUiTheme.DefaultPaperColor);
            var buttonSize = new Vector2(320f, 38f);
            ResumeButton = RpgUiTheme.CreateButton(card, "Story pause continue", LandscapeRow(0),
                buttonSize, 20, out resumeLabel);
            audioButton = RpgUiTheme.CreateButton(card, "Story pause audio", LandscapeRow(1),
                buttonSize, 20, out audioLabel);
            textSpeedButton = RpgUiTheme.CreateButton(card, "Story pause text speed", LandscapeRow(2),
                buttonSize, 20, out textSpeedLabel);
            textSizeButton = RpgUiTheme.CreateButton(card, "Story pause text size", LandscapeRow(3),
                buttonSize, 20, out textSizeLabel);
            consequencesButton = RpgUiTheme.CreateButton(card, "Story pause choice outcomes", LandscapeRow(4),
                buttonSize, 20, out consequencesLabel);
            logButton = RpgUiTheme.CreateButton(card, "Story pause dialogue log", LandscapeRow(5),
                buttonSize, 20, out logLabel);
            languageButton = RpgUiTheme.CreateButton(card, "Story pause language", LandscapeRow(6),
                buttonSize, 20, out languageLabel);
            ExitButton = RpgUiTheme.CreateButton(card, "Story pause return", LandscapeRow(ExitRow),
                buttonSize, 20, out exitLabel);
            heading.alignment = detail.alignment = resumeLabel.alignment = languageLabel.alignment =
                audioLabel.alignment = textSpeedLabel.alignment = textSizeLabel.alignment =
                consequencesLabel.alignment =
                logLabel.alignment = exitLabel.alignment = TextAnchor.MiddleCenter;
            Bind(ResumeButton, Continue);
            Bind(languageButton, ToggleLanguage);
            Bind(audioButton, ToggleAudio);
            Bind(textSpeedButton, CycleTextSpeed);
            Bind(textSizeButton, ToggleTextSize);
            Bind(consequencesButton, ToggleChoiceConsequences);
            Bind(logButton, OpenLog);
            Bind(ExitButton, RequestExit);

            // The dialogue log: the lines shown this session, newest at the
            // bottom, a page at a time.
            logPanel = RpgUiTheme.CreateBorderedPanel(page, "Story pause log",
                Vector2.zero, new Vector2(820f, 460f)).gameObject;
            Transform log = logPanel.transform;
            logTitle = RpgUiTheme.CreateLabel(log, 24, new Vector2(0f, 196f),
                new Vector2(760f, 38f), RpgUiTheme.NameplateTextColor);
            logTitle.alignment = TextAnchor.MiddleCenter;
            logBody = RpgUiTheme.CreateLabel(log, 16, new Vector2(0f, 14f),
                new Vector2(760f, 316f), RpgUiTheme.CardInkColor);
            logBody.alignment = TextAnchor.LowerLeft;
            logBody.supportRichText = true;
            logBody.verticalOverflow = VerticalWrapMode.Truncate;
            logOlder = RpgUiTheme.CreateButton(log, "Story pause log older", new Vector2(-260f, -190f),
                new Vector2(220f, 40f), 18, out logOlderLabel);
            logNewer = RpgUiTheme.CreateButton(log, "Story pause log newer", new Vector2(0f, -190f),
                new Vector2(220f, 40f), 18, out logNewerLabel);
            logClose = RpgUiTheme.CreateButton(log, "Story pause log close", new Vector2(260f, -190f),
                new Vector2(220f, 40f), 18, out logCloseLabel);
            logOlderLabel.alignment = logNewerLabel.alignment = logCloseLabel.alignment = TextAnchor.MiddleCenter;
            BindLog(logOlder, () => TurnLog(1));
            BindLog(logNewer, () => TurnLog(-1));
            BindLog(logClose, CloseLog);
            logPanel.SetActive(false);
            LayoutForViewportAspect(aspect);
            ApplyLogBodyFontSize();
            Refresh();
            RpgUiLocalization.Changed += OnLocalizationChanged;
            RpgTextSize.Changed += OnTextSizeChanged;
            root.AddComponent<ModalFocusKeeper>().Bind(this);
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(root.transform);
            FocusResume();
        }

        // Eight rows (continue, sound, text speed, text size, choice
        // outcomes, log, language, return) in a card sized to hold them:
        // one row step taller than the seven-row card, everything shifted
        // up by half a step so the card stays centred.
        private static readonly Vector2 LandscapeCardSize = new Vector2(484f, 512f);
        private static readonly Vector2 PortraitCardSize = new Vector2(820f, 1446f);
        private const float LandscapeHeadingY = 188f;
        private const float LandscapeDetailY = 134f;
        private const float LandscapeFirstRow = 86f;
        private const float LandscapeRowStep = 44f;
        private const float LandscapeConfirmExitY = -5f;
        private const float PortraitHeadingY = 633f;
        private const float PortraitDetailY = 537f;
        private const float PortraitFirstRow = 398f;
        private const float PortraitRowStep = 146f;
        private const float PortraitConfirmExitY = 113f;
        // At 320px wide, the Expand canvas scales 960 units to one third.
        private const float PortraitTargetHeight = 134f;
        private const int ExitRow = 7;

        private static Vector2 LandscapeRow(int row) => new Vector2(0f, LandscapeFirstRow - LandscapeRowStep * row);

        internal void KeepModalFocus()
        {
            if (disposed || root == null || !root.activeInHierarchy)
                return;
            EventSystem events = EventSystem.current;
            if (events == null || events.alreadySelecting)
                return;
            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(root.transform))
            {
                lastModalSelection = selected;
                return;
            }
            if (lastModalSelection != null && lastModalSelection.activeInHierarchy &&
                lastModalSelection.transform.IsChildOf(root.transform))
            {
                Selectable selectable = lastModalSelection.GetComponent<Selectable>();
                if (selectable == null || selectable.IsInteractable())
                {
                    events.SetSelectedGameObject(lastModalSelection);
                    return;
                }
            }
            Button fallback = IsLogOpen ? logClose : ResumeButton;
            if (fallback != null && fallback.IsActive() && fallback.IsInteractable())
            {
                lastModalSelection = fallback.gameObject;
                events.SetSelectedGameObject(fallback.gameObject);
            }
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            RpgUiTheme.ApplyViewportAspectScale(page, aspect);
            bool portrait = aspect > 0f && aspect <= 0.60f;
            if (portraitLog == portrait)
                return;

            // Preserve the last source character on the visible page, not the
            // numeric page index (which changes when the same text reflows).
            portraitLog = portrait;
            LayoutPauseCard(portrait);
            LayoutDialogueLog(portrait);
            if (!IsLogOpen)
                return;

            BuildLogPages();
            int containingPage = logPageEnds.FindIndex(end => end >= logAnchor);
            logPage = containingPage < 0 ? 0 : logPageEnds.Count - 1 - containingPage;
            RefreshLog();
        }

        // Keep the full-width history and give its reading area and navigation
        // separate vertical space. At 320px wide, a 40-unit button is only 13px high.
        private void LayoutDialogueLog(bool portrait)
        {
            var panel = (RectTransform)logPanel.transform;
            var fill = (RectTransform)panel.Find("Story pause log fill");
            Vector2 size = new Vector2(820f, portrait ? 860f : 460f);
            panel.sizeDelta = size + Vector2.one * (2f * RpgUiTheme.DialogueBorderWidth);
            fill.sizeDelta = size;

            logTitle.rectTransform.anchoredPosition = new Vector2(0f, portrait ? 348f : 196f);
            logTitle.rectTransform.sizeDelta = new Vector2(760f, portrait ? 70f : 38f);
            logBody.rectTransform.anchoredPosition = new Vector2(0f, portrait ? 24f : 14f);
            logBody.rectTransform.sizeDelta = new Vector2(760f, portrait ? 548f : 316f);
            SetLogFont(logTitle, portrait ? 36 : 24);
            ApplyLogBodyFontSize();
            logBody.resizeTextForBestFit = !portrait;
            logBody.alignment = portrait ? TextAnchor.UpperLeft : TextAnchor.LowerLeft;

            PlaceLogButton(logOlder, logOlderLabel, -260f, portrait);
            PlaceLogButton(logNewer, logNewerLabel, 0f, portrait);
            PlaceLogButton(logClose, logCloseLabel, 260f, portrait);
        }

        private static void PlaceLogButton(Button button, Text label, float x, bool portrait)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, portrait ? -328f : -190f);
            rect.sizeDelta = new Vector2(220f, portrait ? PortraitTargetHeight : 40f);
            SetLogFont(label, portrait ? 36 : 18);
            label.resizeTextMinSize = portrait ? 30 : 10;
        }

        // The pause card is modal, so narrow windows can use their spare
        // vertical space without changing the story world's camera or input.
        private void LayoutPauseCard(bool portrait)
        {
            var card = (RectTransform)cardObject.transform;
            var fill = (RectTransform)card.Find("Pause card fill");
            Vector2 size = portrait ? PortraitCardSize : LandscapeCardSize;
            card.sizeDelta = size + Vector2.one * (2f * RpgUiTheme.DialogueBorderWidth);
            fill.sizeDelta = size;
            PlacePauseLabel(heading, portrait ? PortraitHeadingY : LandscapeHeadingY,
                portrait ? new Vector2(760f, 70f) : new Vector2(428f, 42f),
                portrait ? 48 : 28, portrait ? 36 : 10);
            PlacePauseLabel(detail, portrait ? PortraitDetailY : LandscapeDetailY,
                portrait ? new Vector2(760f, 100f) : new Vector2(428f, 44f),
                portrait ? 42 : 18, portrait ? 32 : 10);

            Button[] buttons = { ResumeButton, audioButton, textSpeedButton, textSizeButton, consequencesButton,
                logButton, languageButton, ExitButton };
            Text[] labels = { resumeLabel, audioLabel, textSpeedLabel, textSizeLabel, consequencesLabel, logLabel,
                languageLabel, exitLabel };
            for (int i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.sizeDelta = portrait ? new Vector2(700f, PortraitTargetHeight) : new Vector2(320f, 38f);
                rect.anchoredPosition = new Vector2(0f, portrait
                    ? PortraitFirstRow - PortraitRowStep * i
                    : LandscapeFirstRow - LandscapeRowStep * i);
                SetLogFont(labels[i], portrait ? 42 : 20);
                labels[i].resizeTextMinSize = portrait ? 32 : 10;
            }
            PositionExitButton();
        }

        private static void PlacePauseLabel(Text label, float y, Vector2 size, int max, int min)
        {
            label.rectTransform.anchoredPosition = new Vector2(0f, y);
            label.rectTransform.sizeDelta = size;
            SetLogFont(label, max);
            label.resizeTextMinSize = min;
        }

        private void PositionExitButton() =>
            ((RectTransform)ExitButton.transform).anchoredPosition = new Vector2(0f,
                portraitLog
                    ? (confirming ? PortraitConfirmExitY : PortraitFirstRow - PortraitRowStep * ExitRow)
                    : (confirming ? LandscapeConfirmExitY : LandscapeFirstRow - LandscapeRowStep * ExitRow));

        private static void SetLogFont(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private void ApplyLogBodyFontSize() =>
            SetLogFont(logBody, RpgTextSize.Scale(portraitLog ? 36 : 16));

        private void Bind(Button button, Action onSubmit)
        {
            ApplyReadableFocus(button);
            button.onClick.AddListener(() => onSubmit());
            button.gameObject.AddComponent<RpgActionMenuCancelHandler>().Initialize(Continue);
        }

        private static void Link(Button button, Button up, Button down)
        {
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            button.navigation = nav;
        }

        private void ToggleAudio()
        {
            if (!disposed && !confirming && Time.frameCount != openedFrame && RpgAudioBus.ToggleMuted())
                Refresh();
        }

        private void ToggleLanguage()
        {
            if (disposed || confirming || IsLogOpen || Time.frameCount == openedFrame)
                return;
            EventSystem events = EventSystem.current;
            bool wasFocused = events != null && events.currentSelectedGameObject == languageButton.gameObject;
            RpgUiLocalization.Toggle();
            if (disposed)
                return;
            Refresh();
            // Underlying dialogue refreshes synchronously on a language
            // change. Restore this modal control if that refresh took focus.
            if (wasFocused && EventSystem.current == events && !events.alreadySelecting &&
                !confirming && !IsLogOpen && languageButton.IsActive() && languageButton.IsInteractable())
                events.SetSelectedGameObject(languageButton.gameObject);
        }

        private void BindLog(Button button, Action onSubmit)
        {
            ApplyReadableFocus(button);
            button.onClick.AddListener(() => onSubmit());
            button.gameObject.AddComponent<RpgActionMenuCancelHandler>().Initialize(CloseLog);
        }

        private static void ApplyReadableFocus(Button button)
        {
            // Pause and log labels use light ink; keep the brass cue without
            // washing out the text on the focused or pressed button.
            ColorBlock colors = button.colors;
            Color brass = RpgUiTheme.CardAccentColor;
            colors.highlightedColor = Color.Lerp(colors.normalColor, brass, 0.19f);
            colors.selectedColor = Color.Lerp(colors.normalColor, brass, 0.29f);
            colors.pressedColor = Color.Lerp(colors.normalColor, brass, 0.24f);
            button.colors = colors;
            RpgUiTheme.ApplyButtonRestingTint(button);
        }

        private static void LinkRow(Button button, Button left, Button right)
        {
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = left;
            nav.selectOnRight = right;
            button.navigation = nav;
        }

        internal bool IsLogOpen => logPanel != null && logPanel.activeSelf;

        private void OpenLog()
        {
            if (disposed || confirming || Time.frameCount == openedFrame)
                return;
            logPage = 0;
            cardObject.SetActive(false);
            logPanel.SetActive(true);
            BuildLogPages();
            RememberLogAnchor();
            RefreshLog();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(logClose.gameObject);
        }

        private void CloseLog()
        {
            if (disposed || !IsLogOpen)
                return;
            logPanel.SetActive(false);
            cardObject.SetActive(true);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(logButton.gameObject);
        }

        private int LogPageCount => Mathf.Max(1, logPages.Count);

        private void TurnLog(int step)
        {
            if (disposed || !IsLogOpen)
                return;
            int next = Mathf.Clamp(logPage + step, 0, LogPageCount - 1);
            if (next == logPage)
                return;
            logPage = next;
            RememberLogAnchor();
            RefreshLog();
        }

        private void RememberLogAnchor()
        {
            logAnchor = logPageEnds.Count == 0 ? 0 : logPageEnds[logPageEnds.Count - 1 - logPage];
        }

        private void BuildLogPages()
        {
            Font font = RpgUiLocalization.ResolveUiTextFont();
            logTitle.font = logBody.font = logOlderLabel.font = logNewerLabel.font = logCloseLabel.font = font;
            ApplyLogBodyFontSize();
            Rect rect = logBody.rectTransform.rect;
            var settings = logBody.GetGenerationSettings(rect.size);
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            var generator = new TextGenerator();
            logPageEnds.Clear();
            logPages = BuildPaginatedLog(RpgDialogueLog.Entries,
                pageText => generator.GetPreferredHeight(pageText, settings) <= rect.height, logPageEnds);
        }

        internal static List<string> PaginateDialogueLog(
            IReadOnlyList<RpgDialogueLog.Entry> entries, Func<string, bool> fits) =>
            BuildPaginatedLog(entries, fits, null);

        private static List<string> BuildPaginatedLog(IReadOnlyList<RpgDialogueLog.Entry> entries,
            Func<string, bool> fits, List<int> sourcePageEnds)
        {
            var result = new List<string>();
            string pageText = string.Empty;
            int sourceEnd = 0;
            void Flush()
            {
                if (pageText.Length == 0) return;
                result.Add(pageText);
                sourcePageEnds?.Add(sourceEnd);
                pageText = string.Empty;
            }

            foreach (RpgDialogueLog.Entry entry in entries)
            {
                string prefix = string.Empty;
                if (entry.Speaker.Length > 0)
                {
                    Color tint = RpgDialoguePager.SpeakerColor(entry.Speaker) ?? RpgUiTheme.CardAccentColor;
                    prefix = "<color=#" + ColorUtility.ToHtmlStringRGB(tint) + ">" + entry.Speaker + "</color>  ";
                }

                string spoken = entry.Text.Replace("\n", " ");
                string whole = prefix + spoken;
                string joined = pageText.Length > 0 ? pageText + "\n\n" + whole : whole;
                if (fits(joined))
                {
                    pageText = joined;
                    sourceEnd += spoken.Length;
                    continue;
                }

                Flush();
                if (fits(whole))
                {
                    pageText = whole;
                    sourceEnd += spoken.Length;
                    continue;
                }

                // Very long lines can span several pages. Split by rendered
                // height without splitting a Unicode text element or dropping text.
                int[] elements = StringInfo.ParseCombiningCharacters(spoken);
                int offset = 0;
                while (offset < elements.Length)
                {
                    int lo = offset + 1;
                    int hi = elements.Length;
                    int best = offset + 1;
                    string Slice(int end) => spoken.Substring(elements[offset],
                        (end < elements.Length ? elements[end] : spoken.Length) - elements[offset]);
                    while (lo <= hi)
                    {
                        int mid = lo + (hi - lo) / 2;
                        if (fits(prefix + Slice(mid)))
                        {
                            best = mid;
                            lo = mid + 1;
                        }
                        else
                            hi = mid - 1;
                    }
                    string slice = Slice(best);
                    pageText = prefix + slice;
                    sourceEnd += slice.Length;
                    offset = best;
                    if (offset < elements.Length)
                        Flush();
                }
            }
            Flush();
            return result;
        }

        private static string PauseCopy(string key, bool zh) =>
            RpgUiLocalization.Get(key, zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void RefreshLog()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            logBody.text = logPages.Count > 0 ? logPages[logPages.Count - 1 - logPage]
                : PauseCopy("ui.pause.log.empty", zh);
            int pages = LogPageCount;
            logTitle.text = PauseCopy("ui.pause.log.title", zh) +
                (pages > 1 ? "  " + (pages - logPage) + "/" + pages : string.Empty);
            logOlderLabel.text = PauseCopy("ui.pause.log.older", zh);
            logNewerLabel.text = PauseCopy("ui.pause.log.newer", zh);
            logCloseLabel.text = PauseCopy("ui.pause.log.back", zh);
            bool canGoOlder = logPage < pages - 1;
            bool canGoNewer = logPage > 0;
            // UGUI immediately clears selection when the focused button loses
            // interactability, so remember focus before changing the buttons.
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            logOlder.interactable = canGoOlder;
            logNewer.interactable = canGoNewer;

            // Explicit UGUI navigation does not skip a disabled neighbor.
            LinkRow(logOlder, logClose, canGoNewer ? logNewer : logClose);
            LinkRow(logNewer, canGoOlder ? logOlder : logClose, logClose);
            LinkRow(logClose, canGoNewer ? logNewer : canGoOlder ? logOlder : null,
                canGoOlder ? logOlder : canGoNewer ? logNewer : null);

            if (events == null)
                return;
            if (selected == logOlder.gameObject && !canGoOlder)
                events.SetSelectedGameObject((canGoNewer ? logNewer : logClose).gameObject);
            else if (selected == logNewer.gameObject && !canGoNewer)
                events.SetSelectedGameObject((canGoOlder ? logOlder : logClose).gameObject);
        }

        private void CycleTextSpeed()
        {
            if (disposed || confirming || Time.frameCount == openedFrame)
                return;
            EventSystem events = EventSystem.current;
            bool wasFocused = events != null && events.currentSelectedGameObject == textSpeedButton.gameObject;
            RpgTextSpeed.Cycle();
            if (disposed)
                return;
            Refresh();
            if (wasFocused && EventSystem.current == events && !events.alreadySelecting &&
                !confirming && !IsLogOpen && textSpeedButton.IsActive() && textSpeedButton.IsInteractable())
                events.SetSelectedGameObject(textSpeedButton.gameObject);
        }

        private void ToggleTextSize()
        {
            if (disposed || confirming || Time.frameCount == openedFrame)
                return;
            EventSystem events = EventSystem.current;
            bool wasFocused = events != null && events.currentSelectedGameObject == textSizeButton.gameObject;
            // Open dialogue pagers re-page on their next sync.
            RpgTextSize.Toggle();
            if (disposed)
                return;
            Refresh();
            if (wasFocused && EventSystem.current == events && !events.alreadySelecting &&
                !confirming && !IsLogOpen && textSizeButton.IsActive() && textSizeButton.IsInteractable())
                events.SetSelectedGameObject(textSizeButton.gameObject);
        }

        private void ToggleChoiceConsequences()
        {
            if (disposed || confirming || Time.frameCount == openedFrame)
                return;
            EventSystem events = EventSystem.current;
            bool wasFocused = events != null && events.currentSelectedGameObject == consequencesButton.gameObject;
            // Open story views redraw their choices through the language
            // refresh, which may move focus; put it back on this row.
            RpgChoiceConsequences.Toggle();
            if (disposed)
                return;
            Refresh();
            if (wasFocused && EventSystem.current == events && !events.alreadySelecting &&
                !confirming && !IsLogOpen && consequencesButton.IsActive() && consequencesButton.IsInteractable())
                events.SetSelectedGameObject(consequencesButton.gameObject);
        }

        private void OnTextSizeChanged()
        {
            if (disposed || logBody == null)
                return;
            ApplyLogBodyFontSize();
            if (!IsLogOpen)
                return;
            BuildLogPages();
            int containingPage = logPageEnds.FindIndex(end => end >= logAnchor);
            logPage = containingPage < 0 ? 0 : logPageEnds.Count - 1 - containingPage;
            RefreshLog();
        }

        private void OnLocalizationChanged()
        {
            if (disposed)
                return;

            Refresh();
            if (!IsLogOpen)
                return;

            // Reflow the bilingual log without losing the page's source anchor.
            BuildLogPages();
            int containingPage = logPageEnds.FindIndex(end => end >= logAnchor);
            logPage = containingPage < 0 ? 0 : logPageEnds.Count - 1 - containingPage;
            RememberLogAnchor();
            RefreshLog();
        }

        private void Refresh()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = detail.font = resumeLabel.font = languageLabel.font = audioLabel.font =
                textSpeedLabel.font = textSizeLabel.font = consequencesLabel.font = exitLabel.font = font;
            heading.text = confirming ? PauseCopy("ui.pause.heading.confirm", zh) : PauseCopy("ui.pause.heading", zh);
            detail.text = confirming
                ? PauseCopy("ui.pause.detail.confirm", zh)
                : PauseCopy("ui.pause.detail", zh);
            resumeLabel.text = confirming ? PauseCopy("ui.pause.cancel", zh)
                : PauseCopy("ui.pause.continue", zh);
            exitLabel.text = confirming ? PauseCopy("ui.pause.exit.confirm", zh)
                : PauseCopy("ui.pause.exit", zh);
            languageLabel.text = PauseCopy("ui.pause.language", zh);
            audioLabel.text = RpgAudioBus.IsMuted
                ? PauseCopy("ui.pause.sound_off", zh)
                : PauseCopy("ui.pause.sound_on", zh);
            textSpeedLabel.text = RpgTextSpeed.Caption(zh);
            textSizeLabel.text = RpgTextSize.Caption(zh);
            consequencesLabel.text = RpgChoiceConsequences.Caption(zh);
            logLabel.font = font;
            logLabel.text = PauseCopy("ui.pause.log.button", zh);
            languageButton.gameObject.SetActive(!confirming);
            audioButton.gameObject.SetActive(!confirming);
            textSpeedButton.gameObject.SetActive(!confirming);
            textSizeButton.gameObject.SetActive(!confirming);
            consequencesButton.gameObject.SetActive(!confirming);
            logButton.gameObject.SetActive(!confirming);
            PositionExitButton();
            Link(ResumeButton, ExitButton, confirming ? ExitButton : audioButton);
            Link(audioButton, ResumeButton, textSpeedButton);
            Link(textSpeedButton, audioButton, textSizeButton);
            Link(textSizeButton, textSpeedButton, consequencesButton);
            Link(consequencesButton, textSizeButton, logButton);
            Link(logButton, consequencesButton, languageButton);
            Link(languageButton, logButton, ExitButton);
            Link(ExitButton, confirming ? ResumeButton : languageButton, ResumeButton);
        }

        private void FocusResume()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(ResumeButton.gameObject);
        }

        internal void TogglePause()
        {
            // Tab/Start is read by the host, not the UGUI cancel handler.
            // Close the nested log before the same toggle can resume play.
            if (IsLogOpen)
            {
                CloseLog();
                return;
            }
            Continue();
        }

        private void Continue()
        {
            if (disposed || Time.frameCount == openedFrame)
                return;
            if (confirming)
            {
                confirming = false;
                Refresh();
                FocusResume();
                return;
            }
            onResume();
            // Post-voyage scenes normally restore UI. Return a paused map to
            // its own bindings only on Continue, never on exit to the title.
            if (resumeWorldMap && RpgInputAdapter.IsUiContextActive)
                RpgInputAdapter.SetWorldMapContext();
        }

        private void RequestExit()
        {
            if (disposed || Time.frameCount == openedFrame) return;
            if (!confirming)
            {
                confirming = true;
                confirmFrame = Time.frameCount;
                Refresh();
                FocusResume();
                return;
            }
            if (Time.frameCount != confirmFrame)
                onExit();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= OnLocalizationChanged;
            RpgTextSize.Changed -= OnTextSizeChanged;
            if (ResumeButton != null) ResumeButton.onClick.RemoveAllListeners();
            if (languageButton != null) languageButton.onClick.RemoveAllListeners();
            if (audioButton != null) audioButton.onClick.RemoveAllListeners();
            if (textSpeedButton != null) textSpeedButton.onClick.RemoveAllListeners();
            if (textSizeButton != null) textSizeButton.onClick.RemoveAllListeners();
            if (consequencesButton != null) consequencesButton.onClick.RemoveAllListeners();
            if (logButton != null) logButton.onClick.RemoveAllListeners();
            if (logOlder != null) logOlder.onClick.RemoveAllListeners();
            if (logNewer != null) logNewer.onClick.RemoveAllListeners();
            if (logClose != null) logClose.onClick.RemoveAllListeners();
            if (ExitButton != null) ExitButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(root);
        }
    }
}
