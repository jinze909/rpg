using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The evidence frames are taken at 960x540 and phone shapes, where the
    /// canvas draws at a whole scale. Common laptop screens (1366x768,
    /// 1536x864, 1600x900) draw it at 1.42x, 1.6x, 1.67x, where UGUI's own
    /// wrapping can put "，" at a line start (UI-KINSOKU-SCALE-001). A long
    /// Chinese story notice is checked at those scales and captured.
    /// </summary>
    public sealed class CommonLaptopScreenTextTests
    {
        private const string Closing = "，。！？、；：）】》〉」』〕］｝”’…—";
        private static readonly (int Width, int Height)[] Screens =
            { (1280, 720), (1366, 768), (1536, 864), (1600, 900) };

        [Test]
        public void TheM10NoticeKeepsClosingMarksOffLineStartsOnLaptopScreens()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Laptop screen text fixture");
            M10WorldNoticeThreeView view = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    view?.Dispose();
                    view = new M10WorldNoticeThreeView(root.transform, () => true);
                    view.LayoutForViewportAspect(16f / 9f);
                    Canvas canvas = view.Notice.GetComponentInParent<Canvas>();
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var (width, height) in Screens)
                    {
                        float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                            height / (float)RpgUiTheme.ReferenceHeight);
                        float previous = canvas.scaleFactor;
                        SetScaleAndRedraw(canvas, scale);
                        AssertSharedLabelsKeepClosingMarksOffLineStarts(canvas,
                            $"{suffix} {width}x{height} (scale {scale:0.###})");
                        canvas.scaleFactor = previous;
                        Canvas.ForceUpdateCanvases();
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"laptop-m10-notice-{suffix}-{width}x{height}", width, height);
                    }
                }
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // A crowded story card: the RC-02 homecoming fills most of a tall
        // card in 16:9. Every page is drawn at the laptop scales whole,
        // inside the body box, and with no closing mark opening a line.
        [Test]
        public void ACrowdedStoryCardKeepsClosingMarksOffLineStartsOnLaptopScreens()
        {
            string[] keys =
            {
                RC02JingwanIntakeVisit.SameRoofArriveKey, RC02JingwanIntakeVisit.SameRoofDoorKey,
                RC02JingwanIntakeVisit.SameRoofRegisteredKey
            };
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Laptop screen story card fixture");
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    card?.Dispose();
                    card = new RpgStoryChoiceCardView(root.transform, RC02JingwanIntakeVisit.SameRoofHeadingKey,
                        RpgStoryChoiceCardView.JoinBodyKeys(keys), (RC02JingwanIntakeVisit.CloseKey, () => { }))
                    {
                        Tall = true
                    };
                    card.LayoutForViewportAspect(16f / 9f);
                    string[] pages = card.PackBodyPages(keys);
                    card.ShowPages(pages, RC02JingwanIntakeVisit.CloseKey, () => { });
                    Canvas canvas = card.Canvas;
                    for (int page = 0; page < pages.Length; page++)
                    {
                        foreach (var (width, height) in Screens)
                        {
                            float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                                height / (float)RpgUiTheme.ReferenceHeight);
                            float previous = canvas.scaleFactor;
                            SetScaleAndRedraw(canvas, scale);
                            string context = $"{suffix} page {page + 1} {width}x{height} (scale {scale:0.###})";
                            AssertSharedLabelsKeepClosingMarksOffLineStarts(canvas, context);
                            Assert.That(card.Body.preferredHeight,
                                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f), context);
                            canvas.scaleFactor = previous;
                            Canvas.ForceUpdateCanvases();
                            if (width == 1366 || width == 1536)
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    $"laptop-rc02-same-roof-p{page + 1}-{suffix}-{width}x{height}", width, height);
                        }
                        if (page + 1 < pages.Length)
                            card.Choice(0).onClick.Invoke();
                    }
                }
            }
            finally
            {
                card?.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // Scene pages are drawn by the dialogue pager: the M15 final roll
        // call opens on the most crowded pages (#3401). Every page of its
        // opening is drawn at the laptop scales with no closing mark opening
        // a line, every character kept and the page inside its box.
        [Test]
        public void TheFinalRollCallPagesKeepClosingMarksOffLineStartsOnLaptopScreens()
        {
            string language = RpgUiLocalization.Language;
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("Laptop screen pager fixture");
            M15FinalRollCallView view = null;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    view?.Dispose();
                    var session = new M15FinalRollCallSession(false, consentedVerifiedNamesCount: 4);
                    view = new M15FinalRollCallView(root.transform, session, (_, __, ___) => { });
                    view.LayoutForViewportAspect(16f / 9f);
                    Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                    RpgDialoguePager pager = view.Pager;
                    pager.RevealPage();
                    int pages = pager.PageCount;
                    Assert.That(pages, Is.GreaterThan(0));
                    for (int page = 0; page < pages; page++)
                    {
                        Assert.That(pager.PageIndex, Is.EqualTo(page));
                        foreach (var (width, height) in Screens)
                        {
                            float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                                height / (float)RpgUiTheme.ReferenceHeight);
                            float previous = canvas.scaleFactor;
                            SetScaleAndRedraw(canvas, scale);
                            pager.RevealPage();
                            Canvas.ForceUpdateCanvases();
                            string context = $"{suffix} page {page + 1}/{pages} {width}x{height} (scale {scale:0.###})";
                            Text pageText = pager.PageText;
                            string drawn = pageText.text;
                            Assert.That(drawn.Replace("\n", string.Empty),
                                Is.EqualTo(pager.CurrentPage.Replace("\n", string.Empty)), context);
                            TextGenerator lines = pageText.cachedTextGenerator;
                            for (int i = 1; i < lines.lineCount; i++)
                            {
                                int start = lines.lines[i].startCharIdx;
                                if (start <= 0 || start >= drawn.Length || drawn[start - 1] == '\n')
                                    continue;
                                Assert.That(Closing.IndexOf(drawn[start]), Is.LessThan(0),
                                    $"{context} line {i} opens with '{drawn[start]}': {drawn}");
                            }
                            Assert.That(pageText.preferredHeight,
                                Is.LessThanOrEqualTo(pageText.rectTransform.rect.height + 0.5f), context);
                            SetScaleAndRedraw(canvas, previous);
                            if (page == 0 && (width == 1366 || width == 1536))
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    $"laptop-m15-roll-call-p1-{suffix}-{width}x{height}", width, height);
                        }
                        if (page + 1 < pages)
                        {
                            pager.Continue();
                            pager.RevealPage();
                        }
                    }
                }
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // Fixed-size panel text (notices, the berth table, the landing
        // report) is laid out by its own box, not paged. A label that fits
        // its box on the reference 960x540 canvas still fits it, with every
        // character and no closing mark at a line start, at the laptop
        // scales, where glyph widths round differently.
        [Test]
        public void PanelTextThatFitsAtTheReferenceScaleFitsOnLaptopScreens()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Laptop screen panel fixture");
            var views = new System.Collections.Generic.List<System.IDisposable>();
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (System.IDisposable old in views)
                        old.Dispose();
                    views.Clear();
                    var notice = new M08FirstWorldNoticeView(root.transform, () => true);
                    var berth = new M09BerthTableView(root.transform,
                        new M09BerthTableSession(shenLiPresent: true, officialRegistrationEffective: false), _ => { });
                    var landing = new M05LandingCheckView(root.transform,
                        new M05LandingReport(3, 8, true, true), _ => { });
                    views.Add(notice);
                    views.Add(berth);
                    views.Add(landing);
                    notice.LayoutForViewportAspect(16f / 9f);
                    berth.LayoutForViewportAspect(16f / 9f);
                    landing.LayoutForViewportAspect(16f / 9f);
                    var canvases = new[]
                    {
                        notice.Notice.GetComponentInParent<Canvas>(), berth.Summary.GetComponentInParent<Canvas>(),
                        landing.Summary.GetComponentInParent<Canvas>()
                    };
                    foreach (Canvas canvas in canvases)
                    {
                        float previous = canvas.scaleFactor;
                        SetScaleAndRedraw(canvas, 1f);
                        var fitsAtReference = new System.Collections.Generic.List<RpgCjkText>();
                        foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
                            if (!string.IsNullOrEmpty(label.text) && !label.resizeTextForBestFit &&
                                label.horizontalOverflow == HorizontalWrapMode.Wrap &&
                                label.preferredHeight <= label.rectTransform.rect.height + 0.5f)
                                fitsAtReference.Add(label);
                        foreach (var (width, height) in Screens)
                        {
                            float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                                height / (float)RpgUiTheme.ReferenceHeight);
                            SetScaleAndRedraw(canvas, scale);
                            string context = $"{suffix} {canvas.name} {width}x{height} (scale {scale:0.###})";
                            AssertSharedLabelsKeepClosingMarksOffLineStarts(canvas, context);
                            foreach (RpgCjkText label in fitsAtReference)
                                Assert.That(label.preferredHeight,
                                    Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                                    $"{context} '{label.text.Substring(0, Mathf.Min(24, label.text.Length))}'");
                        }
                        SetScaleAndRedraw(canvas, previous);
                    }
                }
            }
            finally
            {
                foreach (System.IDisposable view in views)
                    view.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        [Test]
        public void StoryLedgerTabsKeepClosingMarksOffLineStartsAndFitOnLaptopScreens()
        {
            string language = RpgUiLocalization.Language;
            var root = new GameObject("Laptop screen story ledger fixture");
            ReturnStoryLedgerView ledger = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    ledger?.Dispose();
                    ledger = new ReturnStoryLedgerView(root.transform, default);
                    ledger.LayoutForViewportAspect(16f / 9f);
                    Canvas canvas = ledger.Body.GetComponentInParent<Canvas>();
                    foreach (ReturnStoryLedgerTab tab in new[]
                    {
                        ReturnStoryLedgerTab.MainStory,
                        ReturnStoryLedgerTab.RosterCases,
                        ReturnStoryLedgerTab.RegionalTales
                    })
                    {
                        ledger.SelectTab(tab);
                        float previous = canvas.scaleFactor;
                        SetScaleAndRedraw(canvas, 1f);
                        var fitsAtReference = new System.Collections.Generic.List<RpgCjkText>();
                        foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
                            if (!string.IsNullOrEmpty(label.text) && !label.resizeTextForBestFit &&
                                label.horizontalOverflow == HorizontalWrapMode.Wrap &&
                                label.preferredHeight <= label.rectTransform.rect.height + 0.5f)
                                fitsAtReference.Add(label);
                        foreach (var (width, height) in Screens)
                        {
                            float scale = Mathf.Min(width / (float)RpgUiTheme.ReferenceWidth,
                                height / (float)RpgUiTheme.ReferenceHeight);
                            SetScaleAndRedraw(canvas, scale);
                            string context = $"{suffix} ledger {tab} {width}x{height} (scale {scale:0.###})";
                            AssertSharedLabelsKeepClosingMarksOffLineStarts(canvas, context);
                            foreach (RpgCjkText label in fitsAtReference)
                                Assert.That(label.preferredHeight,
                                    Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                                    $"{context} '{label.text.Substring(0, Mathf.Min(24, label.text.Length))}'");
                        }
                        SetScaleAndRedraw(canvas, previous);
                    }
                }
            }
            finally
            {
                ledger?.Dispose();
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // Setting the scale alone leaves the labels' last meshes (from the
        // previous scale or capture) in place in an edit-mode test; redraw
        // every graphic so each label's lines are the ones at this scale.
        private static void SetScaleAndRedraw(Canvas canvas, float scale)
        {
            canvas.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();
            foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>())
                graphic.SetAllDirty();
            Canvas.ForceUpdateCanvases();
        }

        // What the label and the line-break helpers see, for a failure message.
        private static string Diagnose(RpgCjkText label)
        {
            Rect rect = label.rectTransform.rect;
            var settings = label.GetGenerationSettings(rect.size);
            var measure = settings;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            var generator = new TextGenerator();
            string wrapped = RpgDialoguePager.WrapChineseKinsoku(label.text, generator, measure);
            float wrappedHeight = generator.GetPreferredHeight(wrapped, measure) / label.pixelsPerUnit;
            float rawHeight = generator.GetPreferredHeight(label.text, measure) / label.pixelsPerUnit;
            string hung = RpgDialoguePager.HangChineseClosingPunctuation(label.text, generator, measure);
            return $"font {label.fontSize} bestFit {label.resizeTextForBestFit} ppu {label.pixelsPerUnit} " +
                $"box {rect.width}x{rect.height} vOverflow {label.verticalOverflow} " +
                $"rawHeight {rawHeight} wrappedChanged {wrapped != label.text} wrappedHeight {wrappedHeight} " +
                $"hung {(hung == null ? "null" : "ok")} drawnIsText {ReferenceEquals(label.DrawnText, label.text)} " +
                $"textHasBreaks {label.text.Split('\n').Length}";
        }

        private static void AssertSharedLabelsKeepClosingMarksOffLineStarts(Canvas canvas, string context)
        {
            foreach (RpgCjkText label in canvas.GetComponentsInChildren<RpgCjkText>())
            {
                if (string.IsNullOrEmpty(label.text))
                    continue;
                string drawn = label.DrawnText;
                Assert.That(drawn.Replace("\n", string.Empty),
                    Is.EqualTo(label.text.Replace("\n", string.Empty)), context + " " + label.name);
                TextGenerator lines = label.cachedTextGenerator;
                for (int i = 1; i < lines.lineCount; i++)
                {
                    int start = lines.lines[i].startCharIdx;
                    if (start <= 0 || start >= drawn.Length || drawn[start - 1] == '\n')
                        continue;
                    if (Closing.IndexOf(drawn[start]) >= 0)
                        Assert.Fail($"{context} {label.name} line {i} opens with '{drawn[start]}': {drawn}\n" +
                            Diagnose(label));
                }
            }
        }
    }
}
