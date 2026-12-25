using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapMinimapHudTextSizeTests
    {
        [Test]
        public void MinimapCompassBannerFollowsLargeTextSizeWithoutTruncation()
        {
            string previousLang = RpgUiLocalization.Language;
            bool hadPref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            int savedPref = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);
            var root = new GameObject("RpgMapMinimapHudTextSizeTests");
            try
            {
                RpgMapLayout layout = RpgMapLayout.Build(RpgWorldMapId.EchoWell);
                var bridge = new RpgWorldOrkExplorationBridge(RpgWorldMapId.EchoWell);
                Vector2 playerTile = new Vector2(layout.PlayerSpawn.x + 0.5f, layout.PlayerSpawn.y + 0.5f);
                bridge.UpdatePlayerPosition(playerTile);

                foreach (bool useEnglish in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                    RpgTextSize.SetLarge(false);

                    using (var hud = new RpgMapMinimapHud(
                        root.transform,
                        layout.Spec,
                        layout.GetTileId,
                        layout.UsesHarborPalette,
                        bridge.Tracker,
                        textureWidth: 32,
                        textureHeight: 24,
                        useEnglish: useEnglish))
                    {
                        Assert.That(hud.UpdatePlayerAndCompass(playerTile), Is.True);

                        RpgCjkText[] labels = hud.RootObject.GetComponentsInChildren<RpgCjkText>(true);
                        Assert.That(labels.Length, Is.EqualTo(1));
                        RpgCjkText compass = labels[0];
                        Assert.That(compass.name, Is.EqualTo("CompassBanner"));
                        Assert.That(compass.FollowsTextSize, Is.True);
                        Assert.That(compass.text, Is.Not.Empty);

                        var viewports = new[]
                        {
                            ("landscape", 16f / 9f, 16),
                            ("portrait", 320f / 568f, 44)
                        };

                        foreach (var (viewportName, aspect, expectedBase) in viewports)
                        {
                            string locale = useEnglish ? "en" : "zh";
                            hud.LayoutCompassForViewportAspect(aspect);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compass.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"Standard {locale}/{viewportName} should draw at base size {expectedBase}.");
                            RequireFullVisibleText(compass, $"{locale}/{viewportName}/standard");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compass.DrawnFontSize,
                                Is.InRange(expectedBase, RpgTextSize.Scale(expectedBase)),
                                $"Large {locale}/{viewportName} should stay within [{expectedBase}, {RpgTextSize.Scale(expectedBase)}].");
                            RequireFullVisibleText(compass, $"{locale}/{viewportName}/large");

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compass.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"Returning to standard {locale}/{viewportName} should restore base size {expectedBase}.");
                        }
                    }
                }
            }
            finally
            {
                if (hadPref)
                {
                    RpgTextSize.SetLarge(savedPref != 0);
                }
                else
                {
                    RpgTextSize.SetLarge(false);
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                }

                RpgUiLocalization.SetLanguage(previousLang);
                Object.DestroyImmediate(root);
            }
        }

        private static void RequireFullVisibleText(RpgCjkText label, string context)
        {
            string text = label.text;
            Assert.That(text, Is.Not.Null.And.Not.Empty, context);

            Rect rect = label.rectTransform.rect;
            Assert.That(rect.width, Is.GreaterThan(0f), context);
            Assert.That(rect.height, Is.GreaterThan(0f), context);

            TextGenerationSettings settings = label.GetGenerationSettings(rect.size);
            settings.fontSize = label.DrawnFontSize;
            if (label.resizeTextForBestFit)
            {
                settings.resizeTextMaxSize = label.DrawnFontSize;
            }

            var generator = new TextGenerator();
            Assert.That(generator.Populate(text, settings), Is.True, context);
            Assert.That(generator.characterCountVisible, Is.EqualTo(text.Length),
                $"{context}: text truncated ({generator.characterCountVisible}/{text.Length}) at drawn fontSize {label.DrawnFontSize}: {text}");

            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            int drawnSize = label.resizeTextForBestFit && generator.fontSizeUsedForBestFit > 0
                ? Mathf.RoundToInt(generator.fontSizeUsedForBestFit / scale)
                : label.DrawnFontSize;
            Assert.That(drawnSize, Is.GreaterThan(0), context);
        }
    }
}
