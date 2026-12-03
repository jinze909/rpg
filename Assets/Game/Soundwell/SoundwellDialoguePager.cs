using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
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
    public sealed class SoundwellDialoguePager : MonoBehaviour
    {
        /// <summary>Typing speed; 0 shows each page at once.</summary>
        public static float CharactersPerSecond = 55f;

        private Text source;
        private Text pageText;
        private Button nextButton;
        private Text nextLabel;
        private readonly List<string> pages = new List<string>();
        private string paged;
        private Vector2 pagedSize;
        private int pagedFontSize;
        private Font pagedFont;
        private int page;
        private float pageShownAt;
        private bool revealedAll;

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
            string name = first.Substring(0, colon).Trim();
            if (name.Length == 0 || name.IndexOfAny(new[] { '.', '。', ',', '，', '\n', '“', '\'', '"' }) >= 0)
                return null;
            string rest = first.Substring(colon + 1).TrimStart();
            return rest.Length > 0 && (rest[0] == '“' || rest[0] == '\'' || rest[0] == '"' || rest[0] == '‘') &&
                speakers.Contains(name) ? name : null;
        }

        /// <summary>Raised when the reader turns a page (the view may refocus or relayout).</summary>
        public event Action PageTurned;

        /// <summary>Attach a pager to a scene's dialogue Text (idempotent).</summary>
        public static SoundwellDialoguePager Attach(Text dialogue)
        {
            if (dialogue == null)
                throw new ArgumentNullException(nameof(dialogue));
            SoundwellDialoguePager pager = dialogue.GetComponent<SoundwellDialoguePager>();
            if (pager == null)
            {
                pager = dialogue.gameObject.AddComponent<SoundwellDialoguePager>();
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

            nextButton = SoundwellUiTheme.CreateButton(dialogue.transform.parent, dialogue.gameObject.name + " next",
                Vector2.zero, new Vector2(64f, 26f), 14, out nextLabel);
            nextButton.onClick.AddListener(Continue);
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
                pageShownAt = Time.unscaledTime;
                revealedAll = CharactersPerSecond <= 0f;
            }
            Render();
            PageTurned?.Invoke();
        }

        /// <summary>Skip to the end of the last page.</summary>
        public void FinishAll()
        {
            Sync();
            page = Mathf.Max(0, pages.Count - 1);
            revealedAll = true;
            Render();
            PageTurned?.Invoke();
        }

        private void LateUpdate() => Sync();

        /// <summary>Re-page when the scene changed its text, font, size or box.</summary>
        public void Sync()
        {
            if (source == null || pageText == null)
                return;
            // Mirror the scene's own text settings onto the page.
            RectTransform from = source.rectTransform, to = pageText.rectTransform;
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.anchoredPosition = from.anchoredPosition;
            to.sizeDelta = from.sizeDelta;
            pageText.font = source.font;
            pageText.fontSize = source.resizeTextForBestFit ? source.resizeTextMaxSize : source.fontSize;
            pageText.color = source.color;
            pageText.alignment = source.alignment;
            pageText.lineSpacing = source.lineSpacing;
            pageText.gameObject.SetActive(source.gameObject.activeSelf);
            // The scene's Text keeps its content for the scene and its
            // tests, but only the page is drawn.
            source.canvasRenderer.cull = true;

            Vector2 size = from.rect.size;
            if (paged != source.text || pagedSize != size || pagedFontSize != pageText.fontSize ||
                pagedFont != pageText.font)
            {
                bool sameText = paged == source.text;
                paged = source.text;
                pagedSize = size;
                pagedFontSize = pageText.fontSize;
                pagedFont = pageText.font;
                Paginate();
                if (!sameText)
                {
                    page = 0;
                    pageShownAt = Time.unscaledTime;
                    revealedAll = CharactersPerSecond <= 0f || string.IsNullOrEmpty(paged);
                }
                page = Mathf.Clamp(page, 0, Mathf.Max(0, pages.Count - 1));
            }
            if (!revealedAll && CharactersPerSecond > 0f &&
                (Time.unscaledTime - pageShownAt) * CharactersPerSecond >= CurrentPage.Length)
                revealedAll = true;
            Render();
        }

        private void Render()
        {
            string current = CurrentPage;
            int shown = revealedAll
                ? current.Length
                : Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - pageShownAt) * CharactersPerSecond), 0,
                    current.Length);
            // Hidden characters keep their place (transparent), so words do
            // not jump lines while the page types out.
            string display = shown >= current.Length
                ? current
                : current.Substring(0, shown) + "<color=#00000000>" + current.Substring(shown) + "</color>";
            if (pageText.text != display)
                pageText.text = display;

            // The next control appears only when there is another page; a
            // page still typing finishes on its own (or on a click of it).
            bool showNext = source.gameObject.activeInHierarchy && HasMorePages;
            if (nextButton.gameObject.activeSelf != showNext)
                nextButton.gameObject.SetActive(showNext);
            if (showNext)
            {
                RectTransform box = source.rectTransform;
                var rect = (RectTransform)nextButton.transform;
                rect.anchorMin = rect.anchorMax = box.anchorMin;
                rect.anchoredPosition = box.anchoredPosition +
                    new Vector2(box.sizeDelta.x * 0.5f - 34f, -box.sizeDelta.y * 0.5f + 12f);
                nextLabel.font = source.font;
                nextLabel.text = "▼ " + (page + 1) + "/" + pages.Count;
            }
        }

        private void Paginate()
        {
            pages.Clear();
            string text = paged ?? string.Empty;
            if (text.Length == 0)
            {
                pages.Add(string.Empty);
                return;
            }
            var settings = pageText.GetGenerationSettings(pagedSize);
            settings.resizeTextForBestFit = false;
            settings.fontSize = pagedFontSize;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            var generator = new TextGenerator();
            float limit = pagedSize.y + 0.5f;
            bool Fits(string candidate) =>
                pagedSize.y <= 1f || generator.GetPreferredHeight(candidate, settings) <= limit;

            var current = new StringBuilder();
            foreach (string paragraph in text.Split('\n'))
            {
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
                // One paragraph taller than the box: break at sentence ends.
                foreach (string sentence in Sentences(paragraph))
                {
                    string next = current.Length == 0 ? sentence : current + sentence;
                    if (Fits(next) || current.Length == 0)
                        current.Clear().Append(next);
                    else
                    {
                        pages.Add(current.ToString());
                        current.Clear().Append(sentence.TrimStart());
                    }
                }
            }
            if (current.Length > 0 || pages.Count == 0)
                pages.Add(current.ToString().TrimEnd('\n'));
            // A page never starts with blank lines.
            for (int i = 0; i < pages.Count; i++)
                pages[i] = pages[i].TrimStart('\n');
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
                                                   paragraph[stop] == '"' || paragraph[stop] == '\''))
                    stop++;
                yield return paragraph.Substring(start, stop - start);
                start = stop;
            }
            if (start < paragraph.Length)
                yield return paragraph.Substring(start);
        }
    }
}
