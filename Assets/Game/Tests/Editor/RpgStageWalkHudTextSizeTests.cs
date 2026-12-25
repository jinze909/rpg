using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgStageWalkHudTextSizeTests
    {
        [Test]
        public void StageWalkObjectiveAndDistrictLabels_FollowLargeTextSizeWithoutTruncation()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("StageWalkHudTextSizeRoot");
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, "Stage walk text size",
                    "player_start", "harbor_archive_door",
                    "Reach the archive", "前往档案室",
                    () => Assert.Fail("Text size test cannot finish the walk."));
                Assert.That(walk, Is.Not.Null, "LinchaoTownWalk must build.");

                var refreshDistrict = typeof(LinchaoTownWalk).GetMethod("RefreshDistrictBadge",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refreshDistrict, Is.Not.Null);
                Assert.That(walk.PlaceAtCell(new Vector2Int(112, 17)), Is.True,
                    "Walker must place in Fishing Village to activate district badge.");

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    refreshDistrict.Invoke(walk, null);

                    var allTexts = root.GetComponentsInChildren<Text>(true);
                    Assert.That(allTexts.Length, Is.GreaterThanOrEqualTo(2),
                        $"Stage walk must contain objective and district labels ({lang}).");
                    foreach (var t in allTexts)
                    {
                        Assert.That(t, Is.InstanceOf<RpgCjkText>(),
                            $"{t.name} must use RpgCjkText ({lang}).");
                        Assert.That(((RpgCjkText)t).FollowsTextSize, Is.True,
                            $"{t.name} must follow RpgTextSize ({lang}).");
                    }

                    var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);

                    RpgTextSize.SetLarge(false);
                    Canvas.ForceUpdateCanvases();
                    var standardSizes = new Dictionary<RpgCjkText, int>();
                    foreach (var label in allLabels)
                    {
                        if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                            continue;

                        standardSizes[label] = label.DrawnFontSize;
                        if (label.resizeTextForBestFit)
                        {
                            int minBound = Mathf.Min(label.resizeTextMinSize, label.fontSize);
                            int maxBound = Mathf.Max(label.resizeTextMaxSize, label.fontSize);
                            Assert.That(label.DrawnFontSize, Is.InRange(minBound, maxBound),
                                $"{label.name} standard best-fit size ({lang}).");
                        }
                        else
                        {
                            Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                $"{label.name} standard size ({lang}).");
                        }
                    }

                    Assert.That(standardSizes.Count, Is.GreaterThanOrEqualTo(2),
                        $"Both objective and district badge labels must be active ({lang}).");

                    RpgTextSize.SetLarge(true);
                    Canvas.ForceUpdateCanvases();
                    bool anyGrew = false;
                    foreach (var label in allLabels)
                    {
                        if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                            continue;

                        int baseSize = standardSizes[label];
                        int expectedLarge = RpgTextSize.Scale(label.fontSize);
                        Assert.That(label.DrawnFontSize, Is.InRange(baseSize, expectedLarge),
                            $"{label.name} large size ({lang}).");

                        if (label.DrawnFontSize > baseSize)
                        {
                            anyGrew = true;
                            RequireFullVisibleText(label, lang);
                        }
                    }

                    Assert.That(anyGrew, Is.True,
                        $"At least one stage walk HUD label must grow under large text ({lang}).");
                }
            }
            finally
            {
                walk?.Release();
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RequireFullVisibleText(RpgCjkText label, string lang)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = label.DrawnFontSize;
            else
                settings.fontSize = label.DrawnFontSize;

            string drawn = RpgCjkText.DrawnTextOf(label);
            using (var actual = new TextGenerator())
            using (var full = new TextGenerator())
            {
                Assert.That(actual.Populate(drawn, settings), Is.True,
                    $"{label.name} must populate in large text ({lang}).");

                var fullSettings = settings;
                fullSettings.resizeTextForBestFit = false;
                float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
                fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                    ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                    : label.DrawnFontSize;
                fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}).");
            }
        }
    }
}
