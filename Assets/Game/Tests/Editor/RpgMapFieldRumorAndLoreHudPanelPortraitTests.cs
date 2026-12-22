using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldRumorAndLoreHudPanelPortraitTests
    {
        [Test]
        public void FieldRumorAndLoreHudPanel_NarrowPortraitLayout_FitsRumorsLoreAndRestoresLegacy()
        {
            var root = new GameObject("FieldRumorLoreNarrowPortraitLayout");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("RumorLoreModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var progress = modal.Find("ProgressLabel").GetComponent<Text>();
                    var status = modal.Find("StatusLabel").GetComponent<Text>();
                    var rows = modal.Find("RumorLoreRows").GetComponent<RectTransform>();
                    var rumorsTab = modal.Find("Tab_FieldRumors").GetComponent<RectTransform>();
                    var loreTab = modal.Find("Tab_StorySpots").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show(RpgMapRumorLoreTab.FieldRumors));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(900f, 2160f), modal.sizeDelta);
                    Assert.AreEqual(66, header.fontSize);
                    Assert.AreEqual(48, progress.fontSize);
                    Assert.AreEqual(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? 42 : 30, status.fontSize);
                    Assert.Less(rumorsTab.anchorMax.x, loreTab.anchorMin.x);
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: true);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-portrait-rumors-zh", 320, 800);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-portrait-spots-zh", 320, 800);

                    // Short-phone portrait (320x568) adapts modal and row heights so all rows stay inside the viewport.
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.FieldRumors));
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(900f, 1534f), modal.sizeDelta);
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: true);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-short-portrait-rumors-zh", 320, 568);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-short-portrait-spots-zh", 320, 568);

                    // Invalid aspect values must not disturb active narrow-portrait state.
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    panel.ApplyLayoutForViewportAspect(0f);
                    panel.ApplyLayoutForViewportAspect(-0.4f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    // Restoring 16:9 returns legacy geometry and font sizes cleanly.
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(900f, 500f), modal.sizeDelta);
                    Assert.AreEqual(22, header.fontSize);
                    Assert.AreEqual(16, progress.fontSize);
                    Assert.AreEqual(14, status.fontSize);
                    AssertRowsFit(rows, expectedTitleFontSize: 18, expectedDetailFontSize: 14, expectedButtonFontSize: 16, expectTrackButton: false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Phone portrait and 16:9, as the evidence frames use them.
        private static readonly (int Width, int Height)[] RowViewports = { (320, 800), (320, 568), (960, 540) };
        private static readonly RpgMapRumorLoreTab[] RowTabs =
            { RpgMapRumorLoreTab.FieldRumors, RpgMapRumorLoreTab.StorySpots };
        private const float PixelTolerance = 0.5f;

        [Test]
        public void RowStatusLabel_NeverOverlapsRowText()
        {
            WithPanel((panel, canvas, rows) =>
            {
                foreach (var (width, height) in RowViewports)
                {
                    int buttonRows = 0;
                    foreach (RpgMapRumorLoreTab tab in RowTabs)
                    {
                        float scale = LayOutAt(panel, canvas, tab, width, height);
                        foreach (RectTransform row in ActiveRows(rows))
                        {
                            if (AssertRowColumnsApart(rows, row, scale, width + "x" + height))
                                buttonRows++;
                        }
                    }

                    Assert.Greater(buttonRows, 0, "No rumor row with a status button at " + width + "x" + height);
                }
            });
        }

        [Test]
        public void RowText_LongNamesAndEnglish_StayInsideRect()
        {
            string longestNpcZh = string.Empty;
            string longestNpcEn = string.Empty;
            string longestSpotZh = string.Empty;
            foreach (RpgWorldMapId mapId in Enum.GetValues(typeof(RpgWorldMapId)))
            {
                foreach (RpgFieldNpcDef npc in RpgMapLivingWorldCatalog.GetFieldNpcs(mapId))
                {
                    if (npc.DisplayNameZh.Length > longestNpcZh.Length) longestNpcZh = npc.DisplayNameZh;
                    if ((npc.DisplayNameEn ?? string.Empty).Length > longestNpcEn.Length) longestNpcEn = npc.DisplayNameEn;
                }

                foreach (RpgStorySpotDef spot in RpgMapLivingWorldCatalog.GetStorySpots(mapId))
                {
                    if (spot.TitleZh.Length > longestSpotZh.Length) longestSpotZh = spot.TitleZh;
                }
            }

            const string syntheticZh = "临潮北廊听音学徒守井老索";
            Assert.AreEqual(12, syntheticZh.Length);
            Assert.IsNotEmpty(longestNpcZh);
            Assert.IsNotEmpty(longestSpotZh);

            string zh = RpgUiLocalization.Chinese;
            string en = RpgUiLocalization.English;
            string Fmt(string key, string language, params object[] args) =>
                string.Format(RpgUiLocalization.Get(key, language), args);
            var cases = new[]
            {
                (Fmt("map.rumor.row.unheard", zh, longestNpcZh), Fmt("map.rumor.row.unheard_detail", zh, 1080, 680),
                    RpgUiLocalization.Get("map.rumor.row.no_lead", zh)),
                (Fmt("map.rumor.row.heard", zh, syntheticZh), Fmt("map.rumor.row.unheard_detail", zh, 1080, 680),
                    RpgUiLocalization.Get("map.rumor.row.track", zh)),
                (Fmt("map.rumor.row.inspected", zh, longestSpotZh), Fmt("map.rumor.row.uninspected_detail", zh, 1080, 680),
                    RpgUiLocalization.Get("map.rumor.row.no_lead", zh)),
                (Fmt("map.rumor.row.unheard", en, string.IsNullOrEmpty(longestNpcEn) ? "Well-keeper" : longestNpcEn),
                    Fmt("map.rumor.row.unheard_detail", en, 1080, 680),
                    RpgUiLocalization.Get("map.rumor.row.no_lead", en)),
                (Fmt("map.rumor.row.heard", en, syntheticZh), Fmt("map.rumor.row.unheard_detail", en, 1080, 680),
                    RpgUiLocalization.Get("map.rumor.row.track", en)),
            };

            WithPanel((panel, canvas, rows) =>
            {
                foreach (var (width, height) in RowViewports)
                {
                    foreach (RpgMapRumorLoreTab tab in RowTabs)
                    {
                        foreach (var (title, detail, buttonLabel) in cases)
                        {
                            float scale = LayOutAt(panel, canvas, tab, width, height);
                            foreach (RectTransform row in ActiveRows(rows))
                            {
                                row.Find("Title").GetComponent<Text>().text = title;
                                row.Find("Detail").GetComponent<Text>().text = detail;
                                Transform button = row.Find("TrackButton");
                                if (button != null)
                                    button.Find("Text").GetComponent<Text>().text = buttonLabel;
                            }

                            Canvas.ForceUpdateCanvases();
                            string context = width + "x" + height + " " + tab + " '" + title + "' / '" + detail + "'";
                            foreach (RectTransform row in ActiveRows(rows))
                            {
                                AssertGlyphsInsideOwnRect(rows, row.Find("Title").GetComponent<Text>(), scale, context);
                                AssertGlyphsInsideOwnRect(rows, row.Find("Detail").GetComponent<Text>(), scale, context);
                                AssertRowColumnsApart(rows, row, scale, context);
                                Transform button = row.Find("TrackButton");
                                if (button != null)
                                    AssertButtonLabelFullyVisible(rows, button.Find("Text").GetComponent<Text>(), scale, context);
                            }
                        }
                    }
                }
            });
        }

        [Test]
        public void RowStatusLabel_FitsButtonOnOneLineAtFinalFontSize()
        {
            var labels = new[]
            {
                RpgUiLocalization.Get("map.rumor.row.no_lead", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("map.rumor.row.track", RpgUiLocalization.Chinese),
                RpgUiLocalization.Get("map.rumor.row.no_lead", RpgUiLocalization.English),
            };

            WithPanel((panel, canvas, rows) =>
            {
                foreach (var (width, height) in RowViewports)
                {
                    float scale = LayOutAt(panel, canvas, RpgMapRumorLoreTab.FieldRumors, width, height);
                    int checkedButtons = 0;
                    foreach (string label in labels)
                    {
                        foreach (RectTransform row in ActiveRows(rows))
                        {
                            Transform button = row.Find("TrackButton");
                            if (button == null)
                                continue;
                            var text = button.Find("Text").GetComponent<Text>();
                            text.text = label;
                            Canvas.ForceUpdateCanvases();
                            string context = width + "x" + height + " '" + label + "' " + row.name;

                            TextGenerationSettings settings = FinalFontSettings(text);
                            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                            settings.generationExtents = Vector2.zero;
                            float preferred = new TextGenerator().GetPreferredWidth(label, settings) / text.pixelsPerUnit;
                            float buttonWidth = ((RectTransform)button).rect.width;
                            Assert.LessOrEqual(preferred, buttonWidth + PixelTolerance / scale,
                                context + " is wider than its button.");
                            Assert.LessOrEqual(preferred, text.rectTransform.rect.width + PixelTolerance / scale,
                                context + " would wrap inside its button.");
                            AssertButtonLabelFullyVisible(rows, text, scale, context);
                            checkedButtons++;
                        }
                    }

                    Assert.Greater(checkedButtons, 0, width + "x" + height);
                }
            });
        }

        [Test]
        public void BilingualNavigationLabelsFitAtShortPortraitAndDesktop()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                WithPanel((panel, canvas, rows) =>
                {
                    var modal = (RectTransform)rows.parent;
                    Assert.That(modal.name, Is.EqualTo("RumorLoreModalBox"));
                    foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach (Vector2Int viewport in new[] { new Vector2Int(320, 568), new Vector2Int(960, 540) })
                        {
                            float scale = LayOutAt(panel, canvas, RpgMapRumorLoreTab.StorySpots, viewport.x, viewport.y);
                            string context = language + " " + viewport.x + "×" + viewport.y;
                            foreach (string labelPath in new[] { "HeaderLabel", "ProgressLabel" })
                            {
                                var child = modal.Find(labelPath);
                                Assert.That(child, Is.Not.Null, context + " " + labelPath);
                                var label = child.GetComponent<Text>();
                                AssertGlyphsInsideOwnRect(modal, label, scale, context);
                                TextGenerationSettings unclippedSettings = FinalFontSettings(label);
                                unclippedSettings.verticalOverflow = VerticalWrapMode.Overflow;
                                var unclipped = new TextGenerator();
                                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), unclippedSettings), Is.True, context);
                                Assert.That(label.cachedTextGenerator.characterCountVisible,
                                    Is.EqualTo(unclipped.characterCountVisible), context + " " + labelPath);
                            }
                            foreach (string buttonPath in new[] { "Tab_FieldRumors", "Tab_StorySpots" })
                            {
                                var child = modal.Find(buttonPath);
                                Assert.That(child, Is.Not.Null, context + " " + buttonPath);
                                var label = child.GetComponentInChildren<Text>();
                                AssertButtonLabelFullyVisible(modal, label, scale, context + " " + buttonPath);
                            }
                            if (viewport.x == 320)
                            {
                                string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "map-rumor-navigation-320x568-" + locale, viewport.x, viewport.y);
                            }
                        }
                    }
                });
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void WithPanel(Action<RpgMapFieldRumorAndLoreHudPanel, Canvas, RectTransform> body)
        {
            var root = new GameObject("FieldRumorLoreRowColumns");
            CanvasScaler scaler = null;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var rows = (RectTransform)canvas.transform.Find("RumorLoreModalBox/RumorLoreRows");
                    scaler = canvas.GetComponent<CanvasScaler>();
                    // The canvas scale follows the evidence viewport, not the editor's Game view.
                    scaler.enabled = false;
                    body(panel, canvas, rows);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static float LayOutAt(
            RpgMapFieldRumorAndLoreHudPanel panel, Canvas canvas, RpgMapRumorLoreTab tab, int width, int height)
        {
            Vector2 reference = canvas.GetComponent<CanvasScaler>().referenceResolution;
            float scale = Mathf.Min(width / reference.x, height / reference.y);
            canvas.scaleFactor = scale;
            panel.ApplyLayoutForViewportAspect((float)width / height);
            Assert.IsTrue(panel.Show(tab));
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(width < height, panel.IsNarrowPortraitLayout, width + "x" + height);
            Assert.Greater(panel.DisplayedRowCount, 0, width + "x" + height + " " + tab);
            return scale;
        }

        private static IEnumerable<RectTransform> ActiveRows(RectTransform rows)
        {
            foreach (Transform child in rows)
            {
                if (child.gameObject.activeInHierarchy)
                    yield return (RectTransform)child;
            }
        }

        // Returns true when the row has a status button to check against.
        private static bool AssertRowColumnsApart(RectTransform space, RectTransform row, float scale, string context)
        {
            var button = row.Find("TrackButton") as RectTransform;
            if (button == null)
                return false;
            float tolerance = PixelTolerance / scale;
            Rect buttonRect = RectIn(space, button);
            foreach (string part in new[] { "Title", "Detail" })
            {
                var text = row.Find(part).GetComponent<Text>();
                Rect textRect = RectIn(space, text.rectTransform);
                bool overlaps = textRect.xMin < buttonRect.xMax - tolerance && buttonRect.xMin < textRect.xMax - tolerance &&
                    textRect.yMin < buttonRect.yMax - tolerance && buttonRect.yMin < textRect.yMax - tolerance;
                Assert.IsFalse(overlaps, context + " " + row.name + "/" + part + " " + textRect + " overlaps TrackButton " + buttonRect);
                if (TryGlyphBounds(space, text, out Rect glyphs))
                {
                    Assert.LessOrEqual(glyphs.xMax, buttonRect.xMin + tolerance,
                        context + " " + row.name + "/" + part + " glyphs reach under TrackButton.");
                }
            }

            return true;
        }

        private static void AssertGlyphsInsideOwnRect(RectTransform space, Text text, float scale, string context)
        {
            Assert.IsTrue(TryGlyphBounds(space, text, out Rect glyphs), context + " " + text.name + " drew no glyphs.");
            Rect own = RectIn(space, text.rectTransform);
            // Fusion Pixel glyph quads start slightly left of the pen position
            // (a negative left bearing that grows with the font: CI saw 2.34
            // units for 未 at 54 pt and 1.36 units at 18 pt). Allow a tenth of
            // the font size on the left only; the right edge, which is what
            // could run under the status button, keeps the one-pixel bound.
            float left = text.fontSize * 0.1f;
            float x = 1f / scale;
            float y = 1f / scale;
            Assert.That(glyphs.xMin >= own.xMin - left && glyphs.xMax <= own.xMax + x &&
                glyphs.yMin >= own.yMin - y && glyphs.yMax <= own.yMax + y, Is.True,
                context + " " + text.name + " glyphs " + glyphs + " leave " + own);
        }

        private static void AssertButtonLabelFullyVisible(RectTransform space, Text label, float scale, string context)
        {
            TextGenerationSettings settings = FinalFontSettings(label);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var unclipped = new TextGenerator();
            Assert.IsTrue(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), context);
            TextGenerator actual = label.cachedTextGenerator;
            Assert.Greater(actual.characterCountVisible, 0, context);
            Assert.AreEqual(unclipped.characterCountVisible, actual.characterCountVisible,
                context + " button label is clipped.");
            AssertGlyphsInsideOwnRect(space, label, scale, context);
            Rect button = RectIn(space, (RectTransform)label.transform.parent);
            Assert.IsTrue(TryGlyphBounds(space, label, out Rect glyphs), context);
            float tolerance = PixelTolerance / scale;
            Assert.That(glyphs.xMin >= button.xMin - tolerance && glyphs.xMax <= button.xMax + tolerance, Is.True,
                context + " button label leaves its button.");
        }

        // Generation settings at the size best fit actually chose.
        private static TextGenerationSettings FinalFontSettings(Text text)
        {
            TextGenerator actual = PopulateRendered(text);
            TextGenerationSettings settings = text.GetGenerationSettings(text.rectTransform.rect.size);
            if (text.resizeTextForBestFit)
            {
                settings.fontSize = Mathf.RoundToInt(actual.fontSizeUsedForBestFit / settings.scaleFactor);
                settings.resizeTextForBestFit = false;
            }

            return settings;
        }

        private static TextGenerator PopulateRendered(Text text)
        {
            TextGenerator generator = text.cachedTextGenerator;
            generator.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            return generator;
        }

        private static bool TryGlyphBounds(RectTransform space, Text text, out Rect bounds)
        {
            IList<UIVertex> verts = PopulateRendered(text).verts;
            float unitsPerPixel = 1f / text.pixelsPerUnit;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i + 3 < verts.Count; i += 4)
            {
                Vector3 a = verts[i].position;
                Vector3 c = verts[i + 2].position;
                if (Mathf.Approximately(a.x, c.x) || Mathf.Approximately(a.y, c.y))
                    continue; // whitespace has no ink
                foreach (Vector3 corner in new[] { a, c })
                {
                    Vector3 p = space.InverseTransformPoint(text.rectTransform.TransformPoint(corner * unitsPerPixel));
                    xMin = Mathf.Min(xMin, p.x);
                    yMin = Mathf.Min(yMin, p.y);
                    xMax = Mathf.Max(xMax, p.x);
                    yMax = Mathf.Max(yMax, p.y);
                }
            }

            bounds = xMin <= xMax ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : default;
            return xMin <= xMax;
        }

        private static Rect RectIn(RectTransform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 a = space.InverseTransformPoint(corners[0]);
            Vector3 b = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static void AssertRowsFit(
            RectTransform rows,
            int expectedTitleFontSize,
            int expectedDetailFontSize,
            int expectedButtonFontSize,
            bool expectTrackButton)
        {
            float previousBottom = 0f;
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                previousBottom = rect.anchoredPosition.y - rect.rect.height;
                Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                var title = child.Find("Title").GetComponent<Text>();
                var detail = child.Find("Detail").GetComponent<Text>();
                Assert.AreEqual(expectedTitleFontSize, title.fontSize, child.name);
                Assert.AreEqual(expectedDetailFontSize, detail.fontSize, child.name);
                Assert.IsTrue(title.resizeTextForBestFit, child.name);
                Assert.IsTrue(detail.resizeTextForBestFit, child.name);
                Assert.IsFalse(title.raycastTarget, child.name);
                Assert.IsFalse(detail.raycastTarget, child.name);
                Assert.Greater(title.rectTransform.rect.height, 0f, child.name);
                Assert.Greater(detail.rectTransform.rect.height, 0f, child.name);
                Assert.GreaterOrEqual(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y, child.name);
                if (expectTrackButton)
                {
                    var btnText = child.Find("TrackButton/Text").GetComponent<Text>();
                    Assert.AreEqual(expectedButtonFontSize, btnText.fontSize, child.name);
                    Assert.IsTrue(btnText.resizeTextForBestFit, child.name);
                    Assert.IsFalse(btnText.raycastTarget, child.name);
                }
            }
        }
    }
}
