using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RedSaltHarborExplorationHudTextSizeTests
    {
        [Test]
        public void RedSaltHarborExplorationHudLabels_FollowLargeTextSizeWithoutTruncation()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("RedSaltHarborExplorationHudTextSizeRoot");
            RedSaltHarborExplorationHost host = null;
            try
            {
                var values = new Dictionary<string, int>();
                Func<string, int> read = key => values.TryGetValue(key, out int v) ? v : 0;
                Action<string, int> write = (key, v) => values[key] = v;
                SeedCompletedCrossing(values, read, write);
                Assert.That(M05LandingFacts.TryRecord(new M05LandingReport(3, 10, true, true), read, write), Is.True);

                host = new RedSaltHarborExplorationHost(root.transform, read, write);

                bool placedAtRepairStall = false;
                foreach (var trigger in host.Layout.Triggers)
                {
                    if (string.Equals(trigger.Id, "m05.repair-stall", StringComparison.Ordinal))
                    {
                        placedAtRepairStall = host.Explorer.TryPlaceAtWalkableTile(trigger.Tile);
                        break;
                    }
                }
                Assert.That(placedAtRepairStall, Is.True, "Explorer must place at repair-stall trigger.");
                host.RefreshHud();

                Transform hudRoot = root.transform.Find("RedSalt exploration HUD");
                Assert.IsNotNull(hudRoot, "RedSalt exploration HUD must exist.");

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    host.RefreshHud();

                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        host.LayoutForViewportAspect(aspect);

                        var allTexts = hudRoot.GetComponentsInChildren<Text>(true);
                        Assert.That(allTexts.Length, Is.GreaterThanOrEqualTo(2),
                            $"Exploration HUD must contain district and prompt labels ({lang}, aspect={aspect:F2}).");
                        foreach (var t in allTexts)
                        {
                            Assert.That(t, Is.InstanceOf<RpgCjkText>(),
                                $"{t.name} must use RpgCjkText ({lang}, aspect={aspect:F2}).");
                            Assert.That(((RpgCjkText)t).FollowsTextSize, Is.True,
                                $"{t.name} must follow RpgTextSize ({lang}, aspect={aspect:F2}).");
                        }

                        var allLabels = hudRoot.GetComponentsInChildren<RpgCjkText>(true);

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
                                    $"{label.name} standard best-fit size ({lang}, aspect={aspect:F2}).");
                            }
                            else
                            {
                                Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                    $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                            }
                        }

                        Assert.That(standardSizes.Count, Is.GreaterThanOrEqualTo(2),
                            $"Both district and prompt labels must be active ({lang}, aspect={aspect:F2}).");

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
                                $"{label.name} large size ({lang}, aspect={aspect:F2}).");

                            if (label.DrawnFontSize > baseSize)
                            {
                                anyGrew = true;
                                RequireFullVisibleText(label, lang, aspect);
                            }
                        }

                        Assert.That(anyGrew, Is.True,
                            $"At least one harbor exploration HUD label must grow under large text ({lang}, aspect={aspect:F2}).");
                    }
                }
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void SeedCompletedCrossing(
            Dictionary<string, int> values,
            Func<string, int> read,
            Action<string, int> write)
        {
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
        }

        private static void RequireFullVisibleText(RpgCjkText label, string lang, float aspect)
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
                    $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");

                var fullSettings = settings;
                fullSettings.resizeTextForBestFit = false;
                float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
                fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                    ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                    : label.DrawnFontSize;
                fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}, aspect={aspect:F2}).");
            }
        }
    }
}
