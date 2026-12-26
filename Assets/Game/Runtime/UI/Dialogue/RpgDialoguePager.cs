using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Story presentation for a dialogue box: instead of best-fitting a long
    /// scene into ever smaller type, the text is read a page at a time at
    /// the box's own size, each page typed out, with a "next" control in
    /// the box's corner (Submit / Pad A / click). Paragraphs are never split
    /// across pages unless one alone is taller than the box, then it breaks
    /// at sentence ends.
    ///
    /// The scene keeps writing its full text into its own Text (so views,
    /// tests and localisation are unchanged); that Text stays enabled but is
    /// not drawn, and a page Text with the same rect, font and colour draws
    /// the current page. Presentation only: no story state lives here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgDialoguePager : MonoBehaviour
    {
        /// <summary>Typing speed; 0 shows each page at once.</summary>
        // ~25 ms a character, as dialogue-UI guides recommend (30-50 ms per
        // character for reading pace), with pauses after punctuation.
        public static float CharactersPerSecond = 40f;

        // The typing speed the reader chose in the pause menu
        // (RpgTextSpeed) applied to the base speed; 0 is instant.
        private static float TypingSpeed => RpgTextSpeed.Scale(CharactersPerSecond);
        /// <summary>Extra beats (in characters) after sentence ends and after commas.</summary>
        public const int SentencePause = 8, CommaPause = 3;

        private Text source;
        private Text pageText;
        private Button nextButton;
        private Text nextLabel;
        private readonly List<string> pages = new List<string>();
        private string paged;
        private Vector2 pagedSize;
        private int pagedFontSize;
        private Font pagedFont;
        private string renderedShown;
        private Vector2 renderedSize;
        private int renderedFontSize;
        private Font renderedFont;
        private float renderedScale;
        private string renderedText = string.Empty;
        // True while renderedText carries its own line breaks and hangs a
        // closing mark past the right edge, so it is drawn without wrapping.
        private bool renderedHangs;
        private TextGenerator renderGenerator;
        private int page;
        private int readingAnchor;
        private float pageShownAt;
        private bool revealedAll;
        private bool reserveNextControlFooter;
        private const float NextControlWidth = 64f;
        private const float NextControlFooterHeight = 32f;

        /// <summary>
        /// Reserve a full-width footer for the page control on compact dialogue
        /// boxes. Keep it even on the last page so reading does not reflow
        /// when the next control disappears. Other layouts remain unchanged.
        /// </summary>
        public bool ReserveNextControlFooter
        {
            get => reserveNextControlFooter;
            set
            {
                if (reserveNextControlFooter == value)
                    return;
                reserveNextControlFooter = value;
                Sync();
            }
        }

        /// <summary>The scene's full text (what the scene wrote).</summary>
        public string FullText => source != null ? source.text : string.Empty;
        public int PageCount => pages.Count;
        public int PageIndex => page;
        public bool HasMorePages => page < pages.Count - 1;
        /// <summary>True while a page is still typing or pages remain.</summary>
        public bool IsReading => HasMorePages || !revealedAll;
        public Text PageText => pageText;
        public Button NextButton => nextButton;
        /// <summary>The page now on screen, without markup.</summary>
        public string CurrentPage => page < pages.Count ? pages[page] : string.Empty;

        /// <summary>
        /// Who speaks on the page now on screen: the name before a colon that
        /// opens the page and introduces a quotation ("Han Qiao: '…'",
        /// "韩峤：“…”"); null for narration. Views show it on the nameplate.
        /// </summary>
        public string CurrentSpeaker => SpeakerOf(CurrentPage, Speakers);

        /// <summary>
        /// The cast this scene may name on the nameplate (both languages).
        /// Only these names count, so narration such as "韩峤拨了拨算盘：“…”"
        /// is not mistaken for a speaker.
        /// </summary>
        public HashSet<string> Speakers { get; } = new HashSet<string>();

        public static string SpeakerOf(string page, ICollection<string> speakers)
        {
            if (speakers == null || speakers.Count == 0)
                return null;
            if (string.IsNullOrEmpty(page))
                return null;
            string first = page.TrimStart();
            int colon = first.IndexOfAny(new[] { ':', '：' });
            if (colon <= 0 || colon > 16 || colon + 1 >= first.Length)
                return null;
            string name = StageDirectionStart(first.Substring(0, colon).Trim(), out _);
            // A possessive ("Lu Jun's contact") is a name; only the cast list
            // can make it a speaker, so quoted narration is not mistaken for one.
            if (name.Length == 0 || name.IndexOfAny(new[] { '.', '。', ',', '，', '\n', '“', '"' }) >= 0)
                return null;
            string rest = first.Substring(colon + 1).TrimStart();
            return rest.Length > 0 && (rest[0] == '“' || rest[0] == '\'' || rest[0] == '"' || rest[0] == '‘') &&
                speakers.Contains(name) ? name : null;
        }

        /// <summary>
        /// The scene's nameplate. While a page opens with one of
        /// <see cref="Speakers"/> speaking, the pager shows that name on it;
        /// otherwise it shows what the scene last wrote there.
        /// </summary>
        public Text Nameplate { get; set; }
        private string sceneName;
        private Color? sceneNameColor;
        private string shownSpeaker;

        /// <summary>
        /// Attach a pager to a scene that plays on location: no best fit, the
        /// nameplate follows the speaker, and the scene refreshes (focus,
        /// choices) whenever a page turns.
        /// </summary>
        public static RpgDialoguePager AttachScene(Text dialogue, Text nameplate, Image portrait,
            Action refresh, params string[] speakers)
        {
            dialogue.resizeTextForBestFit = false;
            RpgDialoguePager pager = Attach(dialogue);
            pager.Nameplate = nameplate;
            pager.Portrait = portrait;
            if (speakers != null)
                pager.Speakers.UnionWith(speakers);
            if (refresh != null)
                pager.PageTurned += refresh;
            pager.Sync();
            return pager;
        }

        // "沈砾（头也不抬）" -> "沈砾" with the direction "（头也不抬）".
        private static string StageDirectionStart(string name, out string direction)
        {
            direction = string.Empty;
            int open = name.IndexOfAny(new[] { '（', '(' });
            if (open > 0 && (name.EndsWith("）") || name.EndsWith(")")))
            {
                direction = name.Substring(open);
                return name.Substring(0, open).Trim();
            }
            return name;
        }

        /// <summary>
        /// One speaker per page: speech and narration never share a page and
        /// each change of speaker turns the page (the nameplate and portrait
        /// change with it); a speaker's consecutive lines share a page while
        /// they fit. Off by default. Changing it re-pages the text on
        /// screen, keeping the reader's place.
        /// </summary>
        public bool SpeakerPages
        {
            get => speakerPages;
            set
            {
                if (speakerPages == value)
                    return;
                speakerPages = value;
                // Invalidate the last pagination (text kept, so the reading
                // anchor holds) and page again with the new rule.
                pagedFontSize = -1;
                Sync();
            }
        }
        private bool speakerPages;

        /// <summary>
        /// What the page shows: the speaker's lines without their "Name:"
        /// (the nameplate says who). Lines that do not open with the page's
        /// speaker are kept as written.
        /// </summary>
        public static string Spoken(string page, ICollection<string> speakers) =>
            Spoken(page, speakers, everyLine: true);

        // everyLine false strips only the first line's name (the rule before
        // a speaker's lines could share a page; kept for SpeakerPages off).
        private static string Spoken(string page, ICollection<string> speakers, bool everyLine)
        {
            string speaker = SpeakerOf(page, speakers);
            if (speaker == null)
                return page;
            string first = page.TrimStart();
            if (!everyLine)
                return WithoutName(first);
            string[] lines = first.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (i == 0 || SpeakerOf(lines[i], speakers) == speaker)
                    lines[i] = WithoutName(lines[i]);
            return string.Join("\n", lines);
        }

        // "Name (direction): 'line'" -> "(direction) 'line'"; the caller has
        // checked SpeakerOf, so the colon is there.
        private static string WithoutName(string spokenLine)
        {
            string first = spokenLine.TrimStart();
            int colon = first.IndexOfAny(new[] { ':', '：' });
            StageDirectionStart(first.Substring(0, colon).Trim(), out string direction);
            string line = first.Substring(colon + 1).TrimStart();
            if (direction.Length == 0)
                return line;
            // English stage directions read "(pausing) "That one…"": keep a
            // space after an ASCII parenthesis; full-width （）stays tight.
            return direction.EndsWith(")") ? direction + " " + line : direction + line;
        }

        // The page as drawn, typed, logged and read for mood.
        private string ShownPage => Spoken(CurrentPage, Speakers, speakerPages);

        // The page as laid out on screen: keeps Chinese closing punctuation off
        // line starts and opening punctuation off line ends without altering
        // CurrentPage or the dialogue log.
        private string RenderedPage
        {
            get
            {
                string shown = ShownPage;
                if (pageText == null || string.IsNullOrEmpty(shown))
                    return shown;
                float scale = pageText.pixelsPerUnit;
                if (renderedShown == shown && renderedSize == pagedSize &&
                    renderedFontSize == pagedFontSize && renderedFont == pagedFont &&
                    Mathf.Approximately(renderedScale, scale))
                    return renderedText;
                renderedShown = shown;
                renderedSize = pagedSize;
                renderedFontSize = pagedFontSize;
                renderedFont = pagedFont;
                renderedScale = scale;
                renderedHangs = false;
                if (renderGenerator == null)
                    renderGenerator = new TextGenerator();
                TextGenerationSettings reference = CreatePageGenerationSettings();
                renderedText = WrapChineseKinsoku(shown, renderGenerator, reference);
                // Do not change page boundaries or reveal a line below the page.
                // A scale-specific wrap is only safe when it fits both the
                // actual draw and the existing reference layout contract.
                if (scale > 0f && !Mathf.Approximately(scale, 1f) && pagedSize.y > 1f)
                {
                    TextGenerationSettings actual = reference;
                    actual.scaleFactor = scale;
                    string candidate = WrapChineseKinsoku(shown, renderGenerator, actual);
                    if (candidate != renderedText)
                    {
                        if (FitsRenderedPage(candidate, renderGenerator, reference, actual, pagedSize.y))
                        {
                            renderedText = candidate;
                        }
                        else
                        {
                            // A full page has no room to carry a character
                            // down with its comma. Hang the comma at the end
                            // of the line above instead (as print does), so
                            // the page keeps its lines and no line starts
                            // with closing punctuation.
                            string hung = HangChineseClosingPunctuation(renderedText, renderGenerator, actual);
                            TextGenerationSettings referenceUnwrapped = reference;
                            referenceUnwrapped.horizontalOverflow = HorizontalWrapMode.Overflow;
                            TextGenerationSettings actualUnwrapped = actual;
                            actualUnwrapped.horizontalOverflow = HorizontalWrapMode.Overflow;
                            if (hung != null && FitsRenderedPage(hung, renderGenerator, referenceUnwrapped,
                                    actualUnwrapped, pagedSize.y))
                            {
                                renderedText = hung;
                                renderedHangs = true;
                            }
                        }
                    }
                    // Glyph widths round differently at other scales, so the
                    // page's own wrap can need one more line than it was
                    // paged for (English at 1280x720, for one). Keep the
                    // reference line breaks then, drawn unwrapped, so no line
                    // falls below the page.
                    if (!renderedHangs &&
                        renderGenerator.GetPreferredHeight(renderedText, actual) / scale > pagedSize.y + 0.5f)
                    {
                        string locked = BreakWhereWrapped(renderedText, renderGenerator, reference);
                        if (locked != null)
                        {
                            renderedText = locked;
                            renderedHangs = true;
                        }
                    }
                }
                return renderedText;
            }
        }

        /// <summary>
        /// <paramref name="text"/> with a line break wherever UGUI wraps it
        /// under <paramref name="settings"/>, to be drawn without wrapping so
        /// it keeps those lines at any scale. Null when it is one line.
        /// </summary>
        internal static string BreakWhereWrapped(string text, TextGenerator generator, TextGenerationSettings settings)
        {
            if (string.IsNullOrEmpty(text) || generator == null || settings.generationExtents.x <= 1f)
                return null;
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            generator.Populate(text, settings);
            IList<UILineInfo> lines = generator.lines;
            if (lines == null || lines.Count <= 1)
                return null;
            var result = new StringBuilder(text.Length + lines.Count);
            int from = 0;
            for (int i = 1; i < lines.Count; i++)
            {
                int start = lines[i].startCharIdx;
                if (start <= from || start >= text.Length || text[start - 1] == '\n' || text[start - 1] == '\r')
                    continue;
                // A wrap at a space keeps the space at the line end, as UGUI
                // draws it, so every character of the page is still there.
                result.Append(text, from, start - from).Append('\n');
                from = start;
            }
            result.Append(text, from, text.Length - from);
            return result.ToString();
        }

        private static bool FitsRenderedPage(string candidate, TextGenerator generator,
            TextGenerationSettings reference, TextGenerationSettings actual, float height)
        {
            const float layoutTolerance = 0.5f;
            return generator.GetPreferredHeight(candidate, actual) / actual.scaleFactor <= height + layoutTolerance &&
                   generator.GetPreferredHeight(candidate, reference) <= height + layoutTolerance;
        }

        /// <summary>Raised when the reader turns a page (the view may refocus or relayout).</summary>
        public event Action PageTurned;

        // Choices wait for the line that asks them: hidden (and not
        // clickable) while earlier pages remain, dimmed while the last page
        // types, full once it has. Focus is on the next control while pages
        // remain, so keyboard and pad never reach a hidden choice.
        private readonly List<Selectable> heldChoices = new List<Selectable>();
        private const float HeldTypingAlpha = 0.4f;
        private const float ChoiceFadeSeconds = 0.2f;
        private float choicesReadyAt = float.NaN;

        /// <summary>
        /// Keep these choices back until the reader reaches the last page
        /// (presentation only: the scene still owns which choices exist).
        /// </summary>
        public void HoldChoices(params Selectable[] choices)
        {
            if (choices == null)
                return;
            foreach (Selectable choice in choices)
                if (choice != null && !heldChoices.Contains(choice))
                    heldChoices.Add(choice);
            ApplyHeldChoices();
        }

        /// <summary>How visible held choices are now: 0 hidden, 1 shown.</summary>
        public float ChoiceAlpha { get; private set; } = 1f;

        private void ApplyHeldChoices()
        {
            if (heldChoices.Count == 0)
                return;
            bool reading = source != null && source.gameObject.activeInHierarchy && pages.Count > 0;
            float alpha;
            if (reading && HasMorePages)
            {
                alpha = 0f;
                choicesReadyAt = float.NaN;
            }
            else if (reading && !revealedAll)
            {
                alpha = HeldTypingAlpha;
                choicesReadyAt = float.NaN;
            }
            else
            {
                if (float.IsNaN(choicesReadyAt))
                    choicesReadyAt = Time.unscaledTime;
                alpha = Mathf.Lerp(HeldTypingAlpha, 1f,
                    Mathf.Clamp01((Time.unscaledTime - choicesReadyAt) / ChoiceFadeSeconds));
                if (!Application.isPlaying)
                    alpha = 1f;
            }
            ChoiceAlpha = alpha;
            for (int i = heldChoices.Count - 1; i >= 0; i--)
            {
                Selectable choice = heldChoices[i];
                if (choice == null)
                {
                    heldChoices.RemoveAt(i);
                    continue;
                }
                CanvasGroup group = choice.GetComponent<CanvasGroup>();
                if (group == null)
                    group = choice.gameObject.AddComponent<CanvasGroup>();
                if (!Mathf.Approximately(group.alpha, alpha))
                    group.alpha = alpha;
                bool raycasts = alpha > 0f;
                if (group.blocksRaycasts != raycasts)
                    group.blocksRaycasts = raycasts;
                // In play a hidden choice cannot be reached by keyboard or pad
                // either (edit-mode tests invoke choices directly).
                bool reachable = !Application.isPlaying || alpha > 0f;
                if (group.interactable != reachable)
                    group.interactable = reachable;
            }
        }

        /// <summary>Attach a pager to a scene's dialogue Text (idempotent).</summary>
        public static RpgDialoguePager Attach(Text dialogue)
        {
            if (dialogue == null)
                throw new ArgumentNullException(nameof(dialogue));
            RpgDialoguePager pager = dialogue.GetComponent<RpgDialoguePager>();
            if (pager == null)
            {
                pager = dialogue.gameObject.AddComponent<RpgDialoguePager>();
                pager.Build(dialogue);
            }
            pager.Sync();
            return pager;
        }

        private void Build(Text dialogue)
        {
            source = dialogue;
            var pageObject = new GameObject(dialogue.gameObject.name + " page",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            pageObject.transform.SetParent(dialogue.transform.parent, false);
            pageObject.transform.SetSiblingIndex(dialogue.transform.GetSiblingIndex() + 1);
            pageText = pageObject.GetComponent<Text>();
            pageText.raycastTarget = false;
            pageText.supportRichText = true;
            pageText.horizontalOverflow = HorizontalWrapMode.Wrap;
            pageText.verticalOverflow = VerticalWrapMode.Overflow;

            nextButton = RpgUiTheme.CreateButton(dialogue.transform.parent, dialogue.gameObject.name + " next",
                Vector2.zero, new Vector2(NextControlWidth, 26f), 14, out nextLabel);
            nextButton.onClick.AddListener(Continue);
            // While pages wait there is nothing else to pick, and the player
            // may be walking with the same stick: never let it carry focus
            // off the page arrow onto another button (S00's "Back to entry"),
            // where the next Pad A would press it.
            nextButton.navigation = new Navigation { mode = Navigation.Mode.None };
            nextButton.gameObject.SetActive(false);
        }

        /// <summary>Show the rest of this page, or turn to the next one.</summary>
        public void Continue()
        {
            // The first press finishes a page still typing; the next turns it.
            if (!revealedAll)
                revealedAll = true;
            else if (HasMorePages)
            {
                page++;
                readingAnchor = OffsetAtPage(page);
                pageShownAt = Time.unscaledTime;
                revealedAll = TypingSpeed <= 0f;
            }
            Render();
            RefreshNameplate();
            PageTurned?.Invoke();
            FocusNext();
        }

        /// <summary>Finish typing the page on screen (stays on this page).</summary>
        public void RevealPage()
        {
            Sync();
            revealedAll = true;
            // Choices waiting on this page come in fully at once.
            choicesReadyAt = Time.unscaledTime - ChoiceFadeSeconds - 1f;
            Render();
        }

        /// <summary>Finish typing every page on screen under a root (evidence captures).</summary>
        public static void RevealPages(Transform root)
        {
            if (root == null)
                return;
            foreach (RpgDialoguePager pager in root.GetComponentsInChildren<RpgDialoguePager>(false))
                pager.RevealPage();
        }

        /// <summary>Skip to the end of the last page.</summary>
        public void FinishAll()
        {
            Sync();
            page = Mathf.Max(0, pages.Count - 1);
            readingAnchor = OffsetAtPage(pages.Count);
            revealedAll = true;
            Render();
            PageTurned?.Invoke();
        }

        private void LateUpdate() => Sync();

        // M10: Profiler markers. Sync runs every LateUpdate (mirror settings,
        // typewriter reveal, render); Paginate re-measures the text into pages.
        internal static readonly ProfilerMarker SyncMarker =
            new ProfilerMarker("Rpg.RpgDialoguePager.Sync");
        internal static readonly ProfilerMarker PaginateMarker =
            new ProfilerMarker("Rpg.RpgDialoguePager.Paginate");

        /// <summary>Re-page when the scene changed its text, font, size or box.</summary>
        public void Sync()
        {
            using (SyncMarker.Auto())
                SyncCore();
        }

        private void SyncCore()
        {
            if (source == null || pageText == null)
                return;
            // Mirror the scene's own text settings onto the page.
            RectTransform from = source.rectTransform, to = pageText.rectTransform;
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            // The player's text size (pause menu) scales the page, not the
            // scene's own Text; a change re-pages below like any font change.
            int pageFontSize = RpgTextSize.Scale(
                source.resizeTextForBestFit ? source.resizeTextMaxSize : source.fontSize);
            // On genuinely narrow boxes the page button occupies at least half
            // the body width. Reserve a separate row rather than covering ink,
            // and leave enough height for a full-sized line of the source font.
            bool narrowFooter = from.rect.width >= NextControlWidth &&
                from.rect.width <= 2f * NextControlWidth &&
                from.rect.height >= NextControlFooterHeight + pageFontSize + 8f;
            float footer = reserveNextControlFooter || narrowFooter
                ? Mathf.Min(NextControlFooterHeight, Mathf.Max(0f, from.rect.height - 1f))
                : 0f;
            // Shrink the displayed page from the bottom, preserving its top.
            // The original source rect still anchors the next control.
            to.anchoredPosition = from.anchoredPosition +
                Vector2.up * footer * (1f - from.pivot.y);
            to.sizeDelta = from.sizeDelta - Vector2.up * footer;
            pageText.font = source.font;
            pageText.fontSize = pageFontSize;
            pageText.color = source.color;
            pageText.alignment = source.alignment;
            pageText.lineSpacing = source.lineSpacing;
            pageText.gameObject.SetActive(source.gameObject.activeSelf);
            // The scene's Text keeps its content for the scene and its
            // tests, but only the page is drawn.
            source.canvasRenderer.cull = true;

            Vector2 size = to.rect.size;
            if (paged != source.text || pagedSize != size || pagedFontSize != pageText.fontSize ||
                pagedFont != pageText.font)
            {
                bool sameText = paged == source.text;
                string oldPage = CurrentPage;
                paged = source.text;
                pagedSize = size;
                pagedFontSize = pageText.fontSize;
                pagedFont = pageText.font;
                Paginate();
                if (!sameText)
                    readingAnchor = 0;
                page = sameText ? PageContaining(readingAnchor) : 0;
                if (!sameText || oldPage != CurrentPage)
                {
                    pageShownAt = Time.unscaledTime;
                    revealedAll = TypingSpeed <= 0f || string.IsNullOrEmpty(paged);
                }
                if (!sameText)
                {
                    Render();
                    FocusNext();
                }
            }
            // The pause menu can switch to instant while this same page is
            // still typing. Finish it instead of rendering zero typed glyphs.
            float speed = TypingSpeed;
            string rendered = RenderedPage;
            if (!revealedAll && (speed <= 0f ||
                TypedCount(rendered, (Time.unscaledTime - pageShownAt) * speed) >= rendered.Length))
                revealedAll = true;
            Render();
            RefreshNameplate();
        }

        /// <summary>
        /// The scene's portrait. While a cast member speaks it shows their
        /// face (see <see cref="CastPortrait"/>); otherwise the scene's own picture.
        /// </summary>
        public Image Portrait { get; set; }
        private Sprite scenePortrait;
        private Sprite shownPortrait;

        /// <summary>The face of a named cast member (either language), or null.</summary>
        public static Sprite CastPortrait(string speaker, RpgPixelArtManifest art)
        {
            if (art == null || speaker == null)
                return null;
            switch (speaker)
            {
                case "Han Qiao": case "韩峤": return art.HanQiaoPresentDay;
                case "Qi Que": case "祁雀": return art.QiQue;
                case "Aunt Jiang": case "姜婶": case "蒋婶": return art.JiangAunt;
                case "Lu Jun": case "陆钧": return art.M03LuJunStanding;
                case "Xiaodou": case "小豆": return art.M00Xiaodou;
                default: return null;
            }
        }

        private void RefreshPortrait(string speaker)
        {
            if (Portrait == null)
                return;
            if (Portrait.sprite != shownPortrait || shownPortrait == null)
                scenePortrait = Portrait.sprite;
            Sprite face = CastPortrait(speaker, RpgPixelArtManifest.LoadDefault());
            Sprite want = face != null ? face : scenePortrait;
            shownPortrait = face;
            if (want != null && Portrait.sprite != want)
                RpgStoryArtResolver.ApplyPixelSprite(Portrait, want);
        }

        /// <summary>
        /// Raised when the speaker on screen changes (null: narration or the
        /// scene closed). The town uses it to put a speech bubble over them.
        /// </summary>
        public static event Action<string> SpeakerShown;
        private string announcedSpeaker;

        private void Announce(string speaker)
        {
            char mood = speaker != null ? MoodOf(ShownPage) : SpeechMood.Talking;
            if (speaker != announcedSpeaker)
            {
                announcedSpeaker = speaker;
                SpeakerShown?.Invoke(speaker);
            }
            if (speaker != moodSpeaker || mood != announcedMood)
            {
                moodSpeaker = speaker;
                announcedMood = mood;
                LineShown?.Invoke(speaker, mood);
            }
        }

        /// <summary>
        /// Raised when the speaker or the tone of their line changes (speaker
        /// null: narration or the scene closed). The town shows it as an
        /// emote over the speaker: '!' '?' '…' or plain talking dots.
        /// </summary>
        public static event Action<string, char> LineShown;
        private string moodSpeaker;
        private char announcedMood = SpeechMood.Talking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            SpeakerShown = null;
            LineShown = null;
        }

        /// <summary>The emote a line reads as (see <see cref="SpeechMood"/>).</summary>
        public static char MoodOf(string line)
        {
            if (string.IsNullOrEmpty(line))
                return SpeechMood.Talking;
            string spoken = line.Trim().Trim('“', '”', '"', '\'', '‘', '’', '「', '」').Trim();
            if (spoken.Length == 0)
                return SpeechMood.Talking;
            // A line that is only (or opens on) a trailing-off silence.
            if (spoken.StartsWith("……") || spoken.StartsWith("...") || spoken.StartsWith("…"))
                return SpeechMood.Silence;
            char last = spoken[spoken.Length - 1];
            if (last == '？' || last == '?')
                return SpeechMood.Question;
            if (spoken.IndexOf('！') >= 0 || spoken.IndexOf('!') >= 0)
                return SpeechMood.Exclaim;
            return SpeechMood.Talking;
        }

        // The page and its next control are siblings of the scene's Text, so
        // they follow it when the scene hides or shows that Text.
        private void OnDisable()
        {
            // Without a page to read, nothing holds the choices back.
            foreach (Selectable choice in heldChoices)
            {
                CanvasGroup group = choice != null ? choice.GetComponent<CanvasGroup>() : null;
                if (group != null)
                {
                    group.alpha = 1f;
                    group.blocksRaycasts = true;
                    group.interactable = true;
                }
            }
            if (pageText != null)
                pageText.gameObject.SetActive(false);
            if (nextButton != null)
                nextButton.gameObject.SetActive(false);
            if (announcedSpeaker != null)
                Announce(null);
        }

        private void OnEnable()
        {
            if (pageText != null)
                Sync();
        }

        private void OnDestroy()
        {
            if (nextButton != null)
                nextButton.onClick.RemoveListener(Continue);
        }

        private void RefreshNameplate()
        {
            RefreshPortrait(CurrentSpeaker);
            Announce(source != null && source.gameObject.activeInHierarchy ? CurrentSpeaker : null);
            // The pause menu's dialogue log keeps every page the reader saw.
            if (source != null && source.gameObject.activeInHierarchy && pages.Count > 0)
                RpgDialogueLog.Record(CurrentSpeaker ?? string.Empty, ShownPage);
            if (Nameplate == null)
                return;
            // Whatever the scene wrote (not our speaker override) is its name.
            if (Nameplate.text != shownSpeaker)
                sceneName = Nameplate.text;
            string speaker = CurrentSpeaker;
            string want = speaker ?? sceneName;
            if (shownSpeaker == null && speaker != null)
                sceneNameColor = Nameplate.color;
            shownSpeaker = speaker;
            if (want != null && Nameplate.text != want)
                Nameplate.text = want;
            Color tint = (speaker != null ? SpeakerColor(speaker) : null) ?? sceneNameColor ?? Nameplate.color;
            if (Nameplate.color != tint)
                Nameplate.color = tint;
        }

        // While another page waits, the next control holds focus so Submit /
        // Pad A reads on; on the last page the scene's own focus returns.
        private void HandFocusOnFromNext()
        {
            UnityEngine.EventSystems.EventSystem system = UnityEngine.EventSystems.EventSystem.current;
            if (!Application.isPlaying || system == null || system.alreadySelecting ||
                system.currentSelectedGameObject != nextButton.gameObject)
                return;
            PageTurned?.Invoke();
            if (system.currentSelectedGameObject != nextButton.gameObject)
                return;
            foreach (Selectable choice in heldChoices)
            {
                if (choice != null && choice.gameObject.activeInHierarchy && choice.IsInteractable())
                {
                    system.SetSelectedGameObject(choice.gameObject);
                    return;
                }
            }
            system.SetSelectedGameObject(null);
        }

        private void FocusNext()
        {
            UnityEngine.EventSystems.EventSystem system = UnityEngine.EventSystems.EventSystem.current;
            if (!Application.isPlaying || system == null || system.alreadySelecting ||
                !nextButton.gameObject.activeInHierarchy)
                return;
            if (system.currentSelectedGameObject != nextButton.gameObject)
                system.SetSelectedGameObject(nextButton.gameObject);
        }

        private void Render()
        {
            string current = RenderedPage;
            HorizontalWrapMode wrap = renderedHangs ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            if (pageText.horizontalOverflow != wrap)
                pageText.horizontalOverflow = wrap;
            int shown = revealedAll
                ? current.Length
                : TypedCount(current, (Time.unscaledTime - pageShownAt) * TypingSpeed);
            // Hidden characters keep their place (transparent), so words do
            // not jump lines while the page types out.
            string display = shown >= current.Length
                ? current
                : current.Substring(0, shown) + "<color=#00000000>" + current.Substring(shown) + "</color>";
            if (pageText.text != display)
                pageText.text = display;

            // The next control stands while there is reading left: another
            // page, or (in play) the last page still typing. Pressing it then
            // finishes the line, so a quick Submit can never pick a choice
            // before the question has been read. When it goes, focus passes
            // to the scene (its page-turn refresh) or the first choice.
            bool reading = HasMorePages || (Application.isPlaying && !revealedAll);
            bool showNext = source.gameObject.activeInHierarchy && reading;
            bool wasShown = nextButton.gameObject.activeSelf;
            if (wasShown != showNext)
                nextButton.gameObject.SetActive(showNext);
            if (wasShown && !showNext)
            {
                // Release the held choices first: until this frame they were
                // hidden and not pressable, so the hand-off found none and left
                // nothing focused (Whitewater's "go to the last boat", where
                // Pad A then did nothing).
                ApplyHeldChoices();
                HandFocusOnFromNext();
            }
            if (showNext)
            {
                RectTransform box = source.rectTransform;
                var rect = (RectTransform)nextButton.transform;
                rect.anchorMin = rect.anchorMax = box.anchorMin;
                rect.anchoredPosition = box.anchoredPosition +
                    new Vector2(box.sizeDelta.x * 0.5f - 34f, -box.sizeDelta.y * 0.5f + 12f);
                nextLabel.font = source.font;
                nextLabel.text = pages.Count > 1 ? "▼ " + (page + 1) + "/" + pages.Count : "▼";
                // The next control pulses once the page has typed out.
                nextLabel.canvasRenderer.SetAlpha(revealedAll
                    ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) : 0.35f);
            }
            ApplyHeldChoices();
            if (showNext)
                ReclaimFocusFromHeldChoice();
        }

        // A scene may hand focus to one of its held choices while pages still
        // wait (M03's roll call put it on "keep listening"). That choice is
        // hidden and cannot be pressed, so Submit / Pad A did nothing and a
        // keyboard or controller player was stuck. Take focus back to the
        // next control until the last page shows.
        private void ReclaimFocusFromHeldChoice()
        {
            UnityEngine.EventSystems.EventSystem system = UnityEngine.EventSystems.EventSystem.current;
            if (!Application.isPlaying || system == null || system.alreadySelecting || !HasMorePages ||
                nextButton == null || !nextButton.gameObject.activeInHierarchy)
                return;
            GameObject selected = system.currentSelectedGameObject;
            if (selected == null)
                return;
            foreach (Selectable choice in heldChoices)
            {
                if (choice != null && choice.gameObject == selected && !choice.IsInteractable())
                {
                    system.SetSelectedGameObject(nextButton.gameObject);
                    return;
                }
            }
        }

        /// <summary>
        /// How many characters of a page have typed out after this many
        /// character ticks: sentence ends hold for a beat, commas briefly.
        /// </summary>
        public static int TypedCount(string page, float ticks)
        {
            if (string.IsNullOrEmpty(page) || ticks <= 0f)
                return 0;
            float budget = ticks;
            for (int i = 0; i < page.Length; i++)
            {
                budget -= 1f;
                if (budget < 0f)
                    return i;
                char c = page[i];
                if (c == '。' || c == '！' || c == '？' || c == '…' || c == '.' || c == '!' || c == '?')
                    budget -= SentencePause;
                else if (c == '，' || c == ',' || c == '、' || c == '；' || c == ';' || c == '：' || c == ':')
                    budget -= CommaPause;
            }
            return page.Length;
        }

        // Each speaker keeps one nameplate colour, so the cast is recognisable
        // at a glance; narration uses the scene's own colour.
        public static Color? SpeakerColor(string speaker)
        {
            switch (speaker)
            {
                case "Han Qiao": case "韩峤": return new Color(0.95f, 0.78f, 0.45f);
                case "Qi Que": case "祁雀": return new Color(0.55f, 0.86f, 0.86f);
                case "Lu Jun": case "陆钧": return new Color(0.94f, 0.55f, 0.45f);
                case "Shen Li": case "沈砾": return new Color(0.62f, 0.86f, 0.55f);
                case "Xiaodou": case "小豆": return new Color(0.98f, 0.70f, 0.78f);
                case "Aunt Jiang": case "姜婶": case "蒋婶": return new Color(0.86f, 0.74f, 0.95f);
                case "Sergeant": case "军士": return new Color(0.80f, 0.82f, 0.86f);
                // Recurring cast. Every pair differs by CIE76 delta E 15 or more
                // (those who share a scene, such as the M06-M08 mine camp crew,
                // the M12 bridge, M14 and M15, by 23 or more), and all read at
                // 5:1 or better on the dark dialogue panel.
                case "Oulin": case "欧林": return new Color(0.50f, 0.66f, 1.00f);
                case "Rus": case "鲁斯": return new Color(0.95f, 0.38f, 0.38f);
                case "Yida": case "易达": return new Color(0.80f, 0.80f, 0.50f);
                case "Uncle Liang": case "梁伯": return new Color(1.00f, 0.64f, 0.28f);
                case "Tao Ji": case "陶霁": return new Color(0.38f, 0.90f, 0.74f);
                case "Xiaoqi": case "小七": return new Color(1.00f, 0.55f, 0.80f);
                case "Yi Lei": case "伊蕾": return new Color(0.58f, 0.84f, 1.00f);
                case "A Yuan": case "阿鸢": return new Color(0.74f, 0.62f, 1.00f);
                case "Lin Su": case "林素": return new Color(0.78f, 0.94f, 0.42f);
                case "Ruiya": case "蕊亚": return new Color(0.95f, 0.50f, 0.95f);
                case "Hao Lie": case "郝烈": return new Color(0.96f, 0.50f, 0.32f);
                case "Chen Yan": case "陈砚": return new Color(0.90f, 0.58f, 0.94f);
                case "Zheng Yuan": case "郑沅": case "郑远": return new Color(0.50f, 0.95f, 0.52f);
                case "Ding Yue": case "丁岳": return new Color(0.84f, 0.66f, 0.50f);
                case "Ma Xiaoliu": case "马小六": return new Color(0.98f, 0.88f, 0.32f);
                default: return null;
            }
        }

        private void Paginate()
        {
            using (PaginateMarker.Auto())
                PaginateCore();
        }

        private void PaginateCore()
        {
            pages.Clear();
            string text = paged ?? string.Empty;
            if (text.Length == 0)
            {
                pages.Add(string.Empty);
                return;
            }
            TextGenerationSettings settings = CreatePageGenerationSettings();
            var generator = new TextGenerator();
            float limit = pagedSize.y + 0.5f;
            bool Fits(string candidate)
            {
                if (pagedSize.y <= 1f)
                    return true;
                if (generator.GetPreferredHeight(candidate, settings) > limit)
                    return false;
                string shown = Spoken(candidate, Speakers, speakerPages);
                string wrapped = WrapChineseKinsoku(shown, generator, settings);
                return ReferenceEquals(wrapped, shown) || generator.GetPreferredHeight(wrapped, settings) <= limit;
            }

            var current = new StringBuilder();
            bool currentSpoken = false;
            foreach (string paragraph in text.Split('\n'))
            {
                string speaker = SpeakerPages ? SpeakerOf(paragraph, Speakers) : null;
                bool spoken = speaker != null;
                if (SpeakerPages && current.Length > 0 && (spoken || currentSpoken))
                {
                    // The same speaker's next line stays on their page while
                    // it fits (one nameplate, fewer presses). A page that does
                    // not open with their name (the tail of a split line) or
                    // another voice still turns.
                    if (spoken && currentSpoken && SpeakerOf(current.ToString(), Speakers) == speaker)
                    {
                        string sameSpeaker = current + "\n" + paragraph;
                        if (Fits(sameSpeaker))
                        {
                            current.Clear().Append(sameSpeaker);
                            continue;
                        }
                    }
                    pages.Add(current.ToString().TrimEnd('\n'));
                    current.Clear();
                }
                currentSpoken = spoken;
                string joined = current.Length == 0 ? paragraph : current + "\n" + paragraph;
                if (Fits(joined))
                {
                    current.Clear().Append(joined);
                    continue;
                }
                if (current.Length > 0)
                {
                    pages.Add(current.ToString().TrimEnd('\n'));
                    current.Clear();
                }
                if (Fits(paragraph))
                {
                    current.Append(paragraph);
                    continue;
                }
                // One paragraph taller than the box: break at sentence ends,
                // and a sentence taller than the box at words (characters
                // for CJK), so no page ever overflows.
                foreach (string sentence in Sentences(paragraph))
                foreach (string unit in Fits(sentence.TrimStart()) ? new[] { sentence } : Words(sentence, Fits))
                {
                    string next = current.Length == 0 ? unit.TrimStart() : current + unit;
                    if (Fits(next) || current.Length == 0)
                        current.Clear().Append(next);
                    else
                    {
                        pages.Add(current.ToString());
                        current.Clear().Append(unit.TrimStart());
                    }
                }
            }
            if (current.Length > 0 || pages.Count == 0)
                pages.Add(current.ToString().TrimEnd('\n'));
            // A page never starts with blank lines.
            for (int i = 0; i < pages.Count; i++)
                pages[i] = pages[i].TrimStart('\n');
        }

        // Splitting can drop whitespace at page boundaries, but never other
        // characters. Anchor to the last page the reader deliberately entered,
        // not to the temporary page index or a second resize could drift.
        private static int PrintCharacterCount(string text)
        {
            int count = 0;
            foreach (char c in text)
                if (!char.IsWhiteSpace(c))
                    count++;
            return count;
        }

        private int OffsetAtPage(int index)
        {
            int offset = 0;
            for (int i = 0; i < index && i < pages.Count; i++)
                offset += PrintCharacterCount(pages[i]);
            return offset;
        }

        private int PageContaining(int offset)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                offset -= PrintCharacterCount(pages[i]);
                if (offset < 0)
                    return i;
            }
            return Mathf.Max(0, pages.Count - 1);
        }

        // Keep Chinese closing punctuation off page/line starts and opening
        // punctuation off page/line ends. An impossibly small box still reads
        // every character, rather than trapping the reader on an oversized group.
        private const string ChinesePageNoStart = "，。！？、；：）】》〉」』〕］｝”’…—";
        private const string ChinesePageNoEnd = "（【《〈「『〔［｛“‘";

        private TextGenerationSettings CreatePageGenerationSettings()
        {
            var settings = pageText.GetGenerationSettings(pagedSize);
            settings.resizeTextForBestFit = false;
            settings.fontSize = pagedFontSize;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            // Pages are always measured wrapped, also while a hung page is drawn.
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.scaleFactor = 1f;
            return settings;
        }

        /// <summary>
        /// Most closing marks a hung line may carry past the right edge
        /// ("。”" at most), so the overhang stays within the box's margin.
        /// </summary>
        public const int MaxHangingPunctuation = 2;

        /// <summary>
        /// Breaks <paramref name="text"/> where UGUI wraps it under
        /// <paramref name="settings"/>, but moves a run of Chinese closing
        /// punctuation that would open a line to the end of the line above.
        /// The result is meant to be drawn without wrapping. Returns null when
        /// nothing would open a line with closing punctuation or end one with
        /// opening punctuation, or when a run is longer than
        /// <see cref="MaxHangingPunctuation"/>. An opening mark at a line end
        /// moves to the next line when that line has room for it; otherwise
        /// that break stays (on a full line the mark would need a character
        /// carried with it), and closing marks elsewhere still hang.
        /// </summary>
        public static string HangChineseClosingPunctuation(string text, TextGenerator generator,
            TextGenerationSettings settings)
        {
            if (string.IsNullOrEmpty(text) || generator == null || settings.generationExtents.x <= 1f)
                return null;
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            generator.Populate(text, settings);
            IList<UILineInfo> lines = generator.lines;
            if (lines == null || lines.Count <= 1)
                return null;

            var breaks = new List<int>();
            bool hung = false;
            int previous = 0;
            TextGenerationSettings flat = settings;
            flat.horizontalOverflow = HorizontalWrapMode.Overflow;
            flat.verticalOverflow = VerticalWrapMode.Overflow;
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            for (int lineIndex = 1; lineIndex < lines.Count; lineIndex++)
            {
                int start = lines[lineIndex].startCharIdx;
                if (start <= lines[lineIndex - 1].startCharIdx || start >= text.Length)
                    continue;
                if (text[start - 1] == '\n' || text[start - 1] == '\r')
                {
                    previous = start;
                    continue;
                }
                // An opening mark at a line end moves down when the next line
                // has room for it; on a full line it would need a character
                // carried with it, so that break stays as UGUI made it.
                if (IsChineseNoEnd(text[start - 1]))
                {
                    int opening = start - 1;
                    while (opening > previous + 1 && IsChineseNoEnd(text[opening - 1]))
                        opening--;
                    int lineEnd = lineIndex + 1 < lines.Count ? lines[lineIndex + 1].startCharIdx : text.Length;
                    int hard = text.IndexOf('\n', start);
                    if (hard >= 0 && hard < lineEnd)
                        lineEnd = hard;
                    if (opening > previous && lineEnd > opening &&
                        generator.GetPreferredWidth(text.Substring(opening, lineEnd - opening), flat) / scale <=
                        settings.generationExtents.x + 0.5f)
                    {
                        breaks.Add(opening);
                        previous = opening;
                        hung = true;
                        continue;
                    }
                }
                int next = start;
                if (text[start - 1] != ' ' && !IsChineseNoEnd(text[start - 1]))
                    while (next < text.Length && IsChineseNoStart(text[next]))
                        next++;
                if (next - start > MaxHangingPunctuation)
                    return null;
                if (next > start)
                    hung = true;
                // A line of nothing but the hung marks' tail needs no break.
                if (next >= text.Length || next <= previous)
                    continue;
                if (text[next] == '\n' || text[next] == '\r')
                    continue;
                breaks.Add(next);
                previous = next;
            }
            if (!hung)
                return null;

            var result = new StringBuilder(text.Length + breaks.Count);
            int from = 0;
            foreach (int at in breaks)
            {
                result.Append(text, from, at - from).Append('\n');
                from = at;
            }
            result.Append(text, from, text.Length - from);
            return result.ToString();
        }

        private static bool IsChineseNoStart(char c) => ChinesePageNoStart.IndexOf(c) >= 0;
        private static bool IsChineseNoEnd(char c) => ChinesePageNoEnd.IndexOf(c) >= 0;
        private static bool IsAsciiWordChar(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');

        /// <summary>
        /// Inserts explicit line breaks where UGUI's internal line wrapping
        /// would place Chinese closing punctuation at a line start or opening
        /// punctuation at a line end. Leaves text without Chinese punctuation
        /// or without wrap violations untouched.
        /// </summary>
        public static string WrapChineseKinsoku(string text, TextGenerator generator, TextGenerationSettings settings)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= 1 || generator == null || settings.generationExtents.x <= 1f)
                return text;

            bool hasChinesePunctuation = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (IsChineseNoStart(text[i]) || IsChineseNoEnd(text[i]))
                {
                    hasChinesePunctuation = true;
                    break;
                }
            }
            if (!hasChinesePunctuation)
                return text;

            const int MaxIterations = 64;
            string current = text;
            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                generator.Populate(current, settings);
                IList<UILineInfo> lines = generator.lines;
                if (lines == null || lines.Count <= 1)
                    break;

                int breakIndex = -1;
                for (int lineIndex = 1; lineIndex < lines.Count; lineIndex++)
                {
                    int start = lines[lineIndex].startCharIdx;
                    int prevStart = lines[lineIndex - 1].startCharIdx;
                    if (start <= prevStart || start >= current.Length)
                        continue;
                    if (current[start - 1] == '\n' || current[start - 1] == '\r')
                        continue;

                    if (IsChineseNoStart(current[start]))
                    {
                        if (current[start - 1] == ' ')
                            continue;
                        int candidate = start - 1;
                        while (candidate > prevStart && IsChineseNoStart(current[candidate]))
                            candidate--;
                        while (candidate > prevStart && IsChineseNoEnd(current[candidate - 1]))
                            candidate--;
                        while (candidate > prevStart &&
                               IsAsciiWordChar(current[candidate - 1]) &&
                               IsAsciiWordChar(current[candidate]))
                            candidate--;
                        if (candidate > prevStart)
                        {
                            breakIndex = candidate;
                            break;
                        }
                    }
                    else if (IsChineseNoEnd(current[start - 1]))
                    {
                        int candidate = start - 1;
                        while (candidate > prevStart && IsChineseNoEnd(current[candidate - 1]))
                            candidate--;
                        if (candidate > prevStart)
                        {
                            breakIndex = candidate;
                            break;
                        }
                    }
                }

                if (breakIndex < 0)
                    break;
                current = current.Insert(breakIndex, "\n");
            }
            return current;
        }

        private static IEnumerable<string> Words(string sentence, Func<string, bool> fits)
        {
            if (sentence.IndexOf(' ') < 0)
            {
                foreach (string group in CharacterGroups(sentence, fits))
                    yield return group;
                yield break;
            }
            int start = 0;
            for (int i = 1; i <= sentence.Length; i++)
            {
                if (i < sentence.Length && sentence[i] != ' ')
                    continue;
                string word = sentence.Substring(start, i - start);
                // Mixed-language text can contain an arbitrarily long CJK run
                // between spaces. Preserve ordinary words, but split a run
                // that would overflow even an otherwise empty page.
                if (fits(word.TrimStart()))
                    yield return word;
                else
                    foreach (string group in CharacterGroups(word, fits))
                        yield return group;
                start = i;
            }
        }

        private static IEnumerable<string> CharacterGroups(string text, Func<string, bool> fits)
        {
            int groupStart = 0;
            for (int i = 1; i <= text.Length; i++)
            {
                if (i < text.Length &&
                    (ChinesePageNoEnd.IndexOf(text[i - 1]) >= 0 ||
                     ChinesePageNoStart.IndexOf(text[i]) >= 0))
                    continue;
                string group = text.Substring(groupStart, i - groupStart);
                if (group.Length == 1 || fits(group))
                    yield return group;
                else
                    foreach (char c in group)
                        yield return c.ToString();
                groupStart = i;
            }
        }

        private static IEnumerable<string> Sentences(string paragraph)
        {
            int start = 0;
            for (int i = 0; i < paragraph.Length; i++)
            {
                char c = paragraph[i];
                bool end = c == '。' || c == '！' || c == '？' || c == '…' ||
                           ((c == '.' || c == '!' || c == '?') && i + 1 < paragraph.Length && paragraph[i + 1] == ' ');
                if (!end)
                    continue;
                // Keep closing quotes with their sentence.
                int stop = i + 1;
                while (stop < paragraph.Length && (paragraph[stop] == '”' || paragraph[stop] == '’' ||
                                                   paragraph[stop] == '"' || paragraph[stop] == '\'' ||
                                                   (c > 127 && ChinesePageNoStart.IndexOf(paragraph[stop]) >= 0)))
                    stop++;
                yield return paragraph.Substring(start, stop - start);
                start = stop;
            }
            if (start < paragraph.Length)
                yield return paragraph.Substring(start);
        }
    }

    /// <summary>The emotes a spoken line can show over its speaker.</summary>
    public static class SpeechMood
    {
        public const char Talking = '.';
        public const char Exclaim = '!';
        public const char Question = '?';
        public const char Silence = '…';
    }
}
