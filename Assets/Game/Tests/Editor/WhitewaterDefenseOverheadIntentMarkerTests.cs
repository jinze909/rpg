using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The overhead intent plates: one dark, thin-bordered plate per living
    /// spearman with its card's intent and damage, above every figure it
    /// spans, never on another plate, on the battle HUD.
    /// </summary>
    public sealed class WhitewaterDefenseOverheadIntentMarkerTests
    {
        [Test]
        public void PlatesStackAboveEveryFigureTheySpanWithoutTouching()
        {
            // Three spearmen 50 canvas units apart (the 960x540 bridge), the
            // middle one standing higher, and a taller figure under plate 2.
            var figures = new[]
            {
                new Rect(151f, 100f, 48f, 48f),
                new Rect(201f, 110f, 48f, 48f),
                new Rect(251f, 100f, 48f, 48f),
                new Rect(290f, 100f, 48f, 70f),
            };
            var heads = new[] { new Vector2(175f, 148f), new Vector2(225f, 158f), new Vector2(275f, 148f) };
            var sizes = new[] { new Vector2(62f, 18f), new Vector2(58f, 18f), new Vector2(48f, 18f) };
            var visible = new[] { true, true, true };
            var placed = new Rect[3];

            WhitewaterDefenseIntentMarkers.LayOut(figures, figures.Length, heads, sizes, visible, placed);

            for (int i = 0; i < 3; i++)
            {
                Assert.That(placed[i].center.x, Is.EqualTo(heads[i].x).Within(1f), $"Plate {i} is centred on its head.");
                foreach (Rect figure in figures)
                    Assert.That(placed[i].Overlaps(figure), Is.False, $"Plate {i} must not cover a figure ({placed[i]}, {figure}).");
                Assert.That(placed[i].yMin, Is.GreaterThanOrEqualTo(heads[i].y + WhitewaterDefenseIntentMarkers.HeadClearance));
                for (int j = 0; j < i; j++)
                    Assert.That(placed[i].Overlaps(placed[j]), Is.False, $"Plates {j} and {i} must not touch.");
                Assert.That(placed[i].x, Is.EqualTo(Mathf.Round(placed[i].x)), "Whole canvas units keep the pixel font sharp.");
                Assert.That(placed[i].y, Is.EqualTo(Mathf.Round(placed[i].y)));
            }
            Assert.That(placed[2].yMin, Is.GreaterThanOrEqualTo(170f + WhitewaterDefenseIntentMarkers.HeadClearance),
                "A plate rises over a taller figure it spans.");
            // Each plate takes the lowest row that clears what it spans:
            // plate 0 over the higher middle head, plate 1 one row up, and
            // plate 2 (over the taller figure, touching plate 1) one more.
            float clear = WhitewaterDefenseIntentMarkers.HeadClearance;
            float step = 18f + WhitewaterDefenseIntentMarkers.PlateGap;
            Assert.That(placed[0].yMin, Is.EqualTo(158f + clear));
            Assert.That(placed[1].yMin, Is.EqualTo(158f + clear + step));
            Assert.That(placed[2].yMin, Is.EqualTo(158f + clear + 2f * step));

            // Without the taller figure, plate 2 sits on its own head, below
            // plate 1: two rows are enough for neighbours 50 apart.
            WhitewaterDefenseIntentMarkers.LayOut(figures, 3, heads, sizes, visible, placed);
            Assert.That(placed[2].yMin, Is.EqualTo(148f + clear));
            Assert.That(placed.Max(rect => rect.yMax), Is.EqualTo(158f + clear + step + 18f));

            visible[1] = false;
            WhitewaterDefenseIntentMarkers.LayOut(figures, figures.Length, heads, sizes, visible, placed);
            Assert.That(placed[1], Is.EqualTo(default(Rect)), "A hidden plate takes no room.");
        }

        [Test]
        public void HudPlatesDrawUnderThePanelsAndCarryNoInput()
        {
            var root = new GameObject("S00 intent plate HUD probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(defence, null);
                Canvas hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == "S00 ORK bridgehead defence HUD");
                Assert.That(defence.IntentMarkers, Is.Not.Null);
                Assert.That(defence.IntentMarkers.Count, Is.EqualTo(3));
                for (int i = 0; i < 3; i++)
                {
                    Transform plate = hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + i);
                    Assert.That(plate, Is.Not.Null);
                    // The two opaque reserved bands come first; the plates
                    // draw over them and under every panel and card.
                    Assert.That(plate.GetSiblingIndex(), Is.EqualTo(2 + i), "Plates draw under every HUD panel.");
                    Assert.That(plate.gameObject.activeSelf, Is.False, "No plate before the first tutorial turn.");
                    Assert.That(plate.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), Is.False);
                    Assert.That(plate.GetComponent<Outline>(), Is.Not.Null, "A thin border frames the plate.");
                }
                Assert.That(hud.transform.GetChild(0).name, Is.EqualTo("S00 battle top band"));
                Assert.That(hud.transform.GetChild(1).name, Is.EqualTo("S00 battle bottom band"));
                Assert.That(defence.IntentMarkers.TryGetPlateRect(0, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PlatesClearFiguresTitleAndCardsIn960x540WorldProjection()
        {
            const float screenWidth = 960f;
            const float screenHeight = 540f;
            const float aspect = screenWidth / screenHeight;

            var root = new GameObject("S00 overhead screen clearance probe");
            WhitewaterCrossingWorld world = null;
            try
            {
                var art = RpgPixelArtManifest.LoadDefault();
                Assert.That(art, Is.Not.Null);
                Assert.That(art.FerryGuideSideIdle, Is.Not.Null);
                Assert.That(art.BridgeGuardIdle, Is.Not.Null);

                var stageCanvas = new GameObject("S00 Whitewater playable canvas", typeof(RectTransform), typeof(Canvas))
                    .GetComponent<Canvas>();
                stageCanvas.transform.SetParent(root.transform, false);
                stageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                CreateStageImage(stageCanvas.transform, "S00 player", art.FerryGuideSideIdle, new Vector2(130f, 14f));
                CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(0), art.BridgeGuardIdle, new Vector2(28f, 15f));
                Image middle = CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(1), art.BridgeGuardIdle, new Vector2(3f, 22f));
                CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(2), art.BridgeGuardIdle, new Vector2(-22f, 20f));

                world = WhitewaterCrossingWorld.Attach(root.transform, stageCanvas);
                Assert.That(world, Is.Not.Null);
                world.Sync();
                Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, 1, out S00TutorialFigureAnchor approaching), Is.True);
                middle.rectTransform.anchoredPosition = new Vector2(3f, 8f);
                world.Sync();
                Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, 1, out S00TutorialFigureAnchor lower), Is.True);
                Assert.That(approaching.Center.y, Is.GreaterThan(lower.Center.y + 0.05f),
                    "The authored pre-battle lane must not be remapped before the defense HUD is active.");

                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo buildHud = typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", flags);
                MethodInfo layoutHud = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect", flags);
                Assert.That(buildHud, Is.Not.Null);
                Assert.That(layoutHud, Is.Not.Null);
                buildHud.Invoke(defence, null);
                layoutHud.Invoke(defence, new object[] { aspect });

                middle.rectTransform.anchoredPosition = new Vector2(3f, 25f);
                world.Sync();
                world.SnapCameraToFocus();

                Camera worldCamera = world.WorldCamera;
                Assert.That(worldCamera, Is.Not.Null);
                worldCamera.orthographic = true;
                worldCamera.aspect = aspect;
                worldCamera.orthographicSize = RpgCameraRig.ReferenceHeight / (2f * RpgCameraRig.PixelsPerUnit);

                Canvas hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == "S00 ORK bridgehead defence HUD");

                var anchors = new S00TutorialFigureAnchor?[3];
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, i, out S00TutorialFigureAnchor anchor),
                        Is.True, $"Expected mirrored world anchor for spearman {i}.");
                    anchors[i] = anchor;
                }

                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        string[] texts =
                        {
                            string.Format(RpgUiLocalization.Get("s00.tutorial.intent.thrust"), 2),
                            string.Format(RpgUiLocalization.Get("s00.tutorial.intent.heavy"), 6),
                            RpgUiLocalization.Get("s00.tutorial.intent.brace"),
                        };
                        S00IntentMarkerStyle[] styles =
                        {
                            S00IntentMarkerStyle.Threat, S00IntentMarkerStyle.Warning, S00IntentMarkerStyle.Warning,
                        };
                        S00TutorialBattleEffects.TryGetFigureAnchor(world, S00TutorialBattleEffects.HeroActor,
                            out S00TutorialFigureAnchor hero);
                        var canvas = new Vector2(screenWidth, screenHeight);
                        defence.IntentMarkers.Sync(worldCamera, canvas, hero, anchors, texts, styles,
                            new[] { false, true, false }, now: 3f);

                        var figureRects = new Rect[4];
                        int figureCount = defence.IntentMarkers.CopyFigureRects(figureRects);
                        Assert.That(figureCount, Is.EqualTo(4), "Hero and three spearmen are kept clear.");
                        var plates = new Rect[3];
                        for (int i = 0; i < 3; i++)
                        {
                            Assert.That(defence.IntentMarkers.TryGetPlateRect(i, out plates[i]), Is.True);
                            Text label = defence.IntentMarkers.Label(i);
                            Assert.That(label.text, Is.EqualTo(texts[i]), "The plate shows the card's words.");
                            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1f),
                                $"'{label.text}' fits its plate ({language}).");
                            Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1f));
                            Rect box = plates[i];
                            Assert.That(box.xMin >= -screenWidth * 0.5f && box.xMax <= screenWidth * 0.5f &&
                                        box.yMin >= -screenHeight * 0.5f && box.yMax <= screenHeight * 0.5f, Is.True,
                                $"Plate {i} stays on screen ({box}).");
                            for (int f = 0; f < figureCount; f++)
                                Assert.That(box.Overlaps(figureRects[f]), Is.False,
                                    $"Plate {i} must not cover figure {f} ({box}, {figureRects[f]}).");
                            for (int j = 0; j < i; j++)
                                Assert.That(box.Overlaps(plates[j]), Is.False, $"Plates {j} and {i} must not touch.");
                            foreach (string part in new[] { "S00 bridgehead objective", "S00 enemy card 0",
                                         "S00 enemy card 1", "S00 enemy card 2" })
                            {
                                var rect = (RectTransform)hud.transform.Find(part);
                                Vector2 size = Vector2.Scale(rect.sizeDelta, rect.localScale);
                                var panel = new Rect(rect.anchoredPosition - size * 0.5f, size);
                                Assert.That(box.Overlaps(panel), Is.False, $"Plate {i} must clear {part} ({box}, {panel}).");
                            }
                        }
                        Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "1")
                            .Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "1 warning")
                            .gameObject.activeSelf, Is.True, "A heavy thrust carries the amber \"!\".");
                        Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "0")
                            .Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "0 warning")
                            .gameObject.activeSelf, Is.False);
                        Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "1")
                            .GetComponent<Outline>().effectDistance.x, Is.EqualTo(2f), "The acting spearman's plate has a thick frame.");

                        // A portrait HUD draws the plates as big as its cards.
                        defence.IntentMarkers.Sync(worldCamera, canvas, hero, anchors, texts, styles,
                            new[] { false, true, false }, now: 3f, scale: 2f);
                        var plate0 = (RectTransform)hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "0");
                        Assert.That(plate0.localScale.x, Is.EqualTo(2f));
                        Assert.That(defence.IntentMarkers.TryGetPlateRect(0, out Rect scaled), Is.True);
                        Assert.That(scaled.height, Is.EqualTo(2f * WhitewaterDefenseIntentMarkers.PlateHeight));
                        Assert.That(scaled.width, Is.EqualTo(2f * plate0.sizeDelta.x).Within(0.51f));
                        Assert.That(scaled.yMin, Is.GreaterThanOrEqualTo(figureRects[1].yMax),
                            "Scaled plates still stand above the figures.");

                        // Use the native portrait text path, not just the scaled box path.
                        const float shortPortraitAspect = 320f / 568f;
                        Vector2 portraitCanvas = RpgUiTheme.LogicalCanvasSize(shortPortraitAspect);
                        float portraitScale = WhitewaterDefenseEncounter.HudUiScale(shortPortraitAspect);
                        float pixelsPerCanvasUnit = 320f / portraitCanvas.x;
                        defence.IntentMarkers.Sync(worldCamera, portraitCanvas, hero, anchors, texts, styles,
                            new[] { false, true, false }, now: 3f, scale: portraitScale,
                            portraitPixelsPerCanvasUnit: pixelsPerCanvasUnit);
                        Text crisp = defence.IntentMarkers.Label(0);
                        Assert.That(portraitScale, Is.GreaterThan(1f));
                        Assert.That(crisp.fontSize * pixelsPerCanvasUnit,
                            Is.GreaterThanOrEqualTo(WhitewaterDefenseIntentMarkers.PortraitMinFontPixels),
                            "Request a glyph at least 12 native pixels high before the Text mesh transform.");
                        Assert.That(plate0.localScale.x * crisp.rectTransform.localScale.x, Is.EqualTo(1f).Within(0.0001f),
                            "Do not enlarge an already rasterized glyph with the plate transform.");
                        Assert.That(crisp.preferredWidth, Is.LessThanOrEqualTo(crisp.rectTransform.rect.width + 1f));
                        defence.IntentMarkers.Sync(worldCamera, canvas, hero, anchors, texts, styles,
                            new[] { false, true, false }, now: 3f);
                        Assert.That(crisp.fontSize, Is.EqualTo(WhitewaterDefenseIntentMarkers.FontSize));
                        Assert.That(crisp.rectTransform.localScale, Is.EqualTo(Vector3.one),
                            "Switching back to landscape clears the portrait compensation.");
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
                defence.IntentMarkers.HideAll();
                Assert.That(defence.IntentMarkers.TryGetPlateRect(1, out _), Is.False);
            }
            finally
            {
                world?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        private static Image CreateStageImage(Transform parent, string name, Sprite sprite, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = new Vector2(32f, 32f);
            return image;
        }
    }
}
