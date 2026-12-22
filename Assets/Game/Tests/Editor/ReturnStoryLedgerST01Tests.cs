using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnStoryLedgerST01Tests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void SnapshotTracksST01TheaterSettlementWithoutCountingDepartureOnlyOrTornFacts()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out var empty), Is.True);
            Assert.That(empty.ST01Outcome, Is.Null);
            Assert.That(empty.SettledRegionalStoryCount, Is.Zero);

            // White Reed departure alone is optional history and does not settle ST-01 theater.
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(
                ST01DepartureChoice.TalkTogether, read, write), Is.True);
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out var departureOnly), Is.True);
            Assert.That(departureOnly.ST01Outcome.HasValue, Is.True);
            Assert.That(departureOnly.ST01Outcome.Value.Departure,
                Is.EqualTo(ST01DepartureChoice.TalkTogether));
            Assert.That(departureOnly.ST01Outcome.Value.Theater, Is.Null);
            Assert.That(departureOnly.SettledRegionalStoryCount, Is.Zero);

            // Torn unconfirmed theater choice must fail closed in the ledger snapshot.
            values[ST01RegionalStoryFacts.TheaterChoiceKey] =
                (int)ST01TheaterChoice.RewritePlayWithFundingRisk;
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out var torn), Is.True);
            Assert.That(torn.ST01Outcome, Is.Null);
            Assert.That(torn.SettledRegionalStoryCount, Is.Zero);

            // Confirming the pending ST-01 theater choice settles ST-01 and increments the regional count.
            Assert.That(ST01RegionalStoryFacts.TryRecordTheater(
                ST01TheaterChoice.RewritePlayWithFundingRisk, read, write), Is.True);
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out var settled), Is.True);
            Assert.That(settled.ST01Outcome.HasValue, Is.True);
            Assert.That(settled.ST01Outcome.Value.Theater,
                Is.EqualTo(ST01TheaterChoice.RewritePlayWithFundingRisk));
            Assert.That(settled.SettledRegionalStoryCount, Is.EqualTo(1));

            // Downstream voyage reset must preserve permanent regional story ST-01.
            Assert.That(ReturnStoryLedger.TryResetAllDownstreamVoyageFacts(write), Is.True);
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out var afterReset), Is.True);
            Assert.That(afterReset.ST01Outcome.HasValue, Is.True);
            Assert.That(afterReset.ST01Outcome.Value.Theater,
                Is.EqualTo(ST01TheaterChoice.RewritePlayWithFundingRisk));
            Assert.That(afterReset.SettledRegionalStoryCount, Is.EqualTo(1));
        }

        [Test]
        public void StoryLedgerViewDisplaysST01StatusAndRegionalStoryCounterInChineseAndEnglish()
        {
            var root = new GameObject("LedgerST01ViewRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                Assert.That(ST01RegionalStoryFacts.TryRecordTheater(
                    ST01TheaterChoice.PublicBoycott, read, write), Is.True);

                using (var host = new ReturnStoryLedgerHost(root.transform, read))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpenOrRefresh(), Is.True);
                    var view = host.ActiveView;
                    Assert.That(view.Body.text, Does.Contain("1/6"));

                    view.RegionalTabButton.onClick.Invoke();
                    Assert.That(view.Body.text, Does.Contain("ST-01 镜湾戏院：已落盘"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Body.text, Does.Contain("ST-01 Jingwan Theater: Settled"));

                    view.MainTabButton.onClick.Invoke();
                    Assert.That(view.Body.text, Does.Contain("1/6"));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheaterChoiceViewKeepsFinalControlsVisibleAndWithinBoundsAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("ST01TheaterChoiceBoundsRoot");
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                using (var view = new ST01TheaterChoiceView(
                    root.transform,
                    null,
                    null,
                    c => c == ST01TheaterChoice.RewritePlayWithFundingRisk,
                    _ => { }))
                {
                    Assert.That(view.Pager.IsReading, Is.True, "Choice view opens on page 1 before reading finishes.");
                    view.Pager.FinishAll();
                    view.Pager.RevealPage();

                    var sizes = new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) };
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (Vector2Int size in sizes)
                        {
                            view.LayoutForViewportAspect((float)size.x / size.y);
                            Canvas.ForceUpdateCanvases();
                            string context = $"ST-01 theater choice ({lang}, {size.x}x{size.y})";

                            Assert.That(view.Pager.IsReading, Is.False,
                                context + " must stay on the final choice page after language/aspect changes.");
                            Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f).Within(0.001f),
                                context + " choices must stay at full opacity after language/aspect changes.");
                            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False,
                                context + " next button must remain hidden on the final choice page.");

                            Button[] buttons = { view.RewriteButton, view.ContractButton, view.BoycottButton };
                            for (int i = 0; i < buttons.Length; i++)
                            {
                                Button button = buttons[i];
                                Assert.That(button.gameObject.activeInHierarchy, Is.True,
                                    context + " button " + i + " must be visible.");
                                Assert.That(button.interactable, Is.EqualTo(i == 0),
                                    context + " only the prepared rewrite choice should be enabled.");

                                Text label = button.GetComponentInChildren<Text>();
                                Assert.That(label, Is.Not.Null, context + " label " + i);
                                Assert.That(string.IsNullOrEmpty(label.text), Is.False,
                                    context + " label " + i + " must not be empty.");

                                Rect buttonRect = ((RectTransform)button.transform).rect;
                                Rect labelRect = label.rectTransform.rect;
                                Assert.That(labelRect.width,
                                    Is.GreaterThan(0f).And.LessThanOrEqualTo(buttonRect.width + 0.5f),
                                    context + " label " + i + " width must fit its button.");
                                Assert.That(labelRect.height,
                                    Is.GreaterThan(0f).And.LessThanOrEqualTo(buttonRect.height + 0.5f),
                                    context + " label " + i + " height must fit its button.");

                                TextGenerationSettings actualSettings = label.GetGenerationSettings(labelRect.size);
                                var actual = new TextGenerator();
                                Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), actualSettings), Is.True,
                                    context + " label " + i + " failed to populate.");
                                Assert.That(actual.characterCountVisible, Is.GreaterThan(0),
                                    context + " label " + i + " must render visible characters.");

                                TextGenerationSettings settings = actualSettings;
                                if (label.resizeTextForBestFit && actual.fontSizeUsedForBestFit > 0)
                                {
                                    settings.resizeTextForBestFit = false;
                                    settings.fontSize = Mathf.RoundToInt(
                                        actual.fontSizeUsedForBestFit / Mathf.Max(0.0001f, settings.scaleFactor));
                                }
                                settings.verticalOverflow = VerticalWrapMode.Overflow;
                                var unclipped = new TextGenerator();
                                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True,
                                    context + " label " + i + " failed to populate unclipped.");
                                Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                                    context + " label " + i + " is clipped.");
                                float renderedHeight = unclipped.GetPreferredHeight(label.text, settings) /
                                    Mathf.Max(0.0001f, settings.scaleFactor);
                                Assert.That(renderedHeight, Is.LessThanOrEqualTo(labelRect.height + 1f),
                                    context + " label " + i + " height overflows its bounds.");
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
