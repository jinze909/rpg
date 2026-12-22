using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST04EchoValleyHostLifecycleTests
    {
        private sealed class FakeEvidence : IST04EchoValleyWorldEvidence
        {
            public bool AtValley { get; set; } = true;
            public bool SangJingAndMengHuiPresent => true;
            public bool HasInspected(ST04RoadClue clue) => true;
            public bool HasEnteredVia(ST04ValleyEntry approach) => true;
            public int SurveyorsActuallyRescued => 2;
            public bool ClearContinuousEchoAttractsBeasts => true;
            public bool LowVoicesDoNotAttractBeasts => true;
            public bool WetBellLosesBeastTarget => true;
            public bool AncientRainAmplifierIdentified => true;
            public bool QuarryWaterDiversionConfirmed => true;
            public bool HasEnteredChamberVia(ST04ChamberEntry approach) => true;
            public bool CompanionsMarkedBeforeDrain => true;
            public bool DrainActuallyOpened => true;
            public bool AllowFundedRidgeOutcome { get; set; }
            public bool HasResolvedBeastsAs(ST04BeastHandling outcome) =>
                AllowFundedRidgeOutcome && outcome == ST04BeastHandling.LedBackToOldHabitat;
            public bool RoadOutcomeActuallyEstablished(ST04RoadResolution outcome) =>
                AllowFundedRidgeOutcome && outcome == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad;
            public bool LongRoadActuallyFunded => AllowFundedRidgeOutcome;
            public bool AlternativeWorksiteActuallyArranged => false;
        }

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int result) ? result : 0;

        private static Action<string, int> Write(Dictionary<string, int> values) =>
            (key, value) => values[key] = value;

        private static void AssertLockedClicksDoNotAdvance(
            ST04EchoValleyView view, CanvasGroup group, Dictionary<string, int> values)
        {
            ST04EchoValleyPhase before = view.Session.Phase;
            group.interactable = false;
            view.FirstOption.onClick.Invoke();
            view.SecondOption.onClick.Invoke();
            view.ThirdOption.onClick.Invoke();
            Assert.That(view.Session.Phase, Is.EqualTo(before));
            Assert.That(values, Is.Empty);
            group.interactable = true;

            view.Panel.gameObject.SetActive(false);
            view.FirstOption.onClick.Invoke();
            view.SecondOption.onClick.Invoke();
            view.ThirdOption.onClick.Invoke();
            Assert.That(view.Session.Phase, Is.EqualTo(before));
            Assert.That(values, Is.Empty);
            view.Panel.gameObject.SetActive(true);
        }

        [Test]
        public void EffectiveInputLockProtectsValleyEvidenceAndFundedRoadUntilExplicitConfirmation()
        {
            var root = new GameObject("ST04 effective input lock");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                var world = new FakeEvidence { AllowFundedRidgeOutcome = true };
                host = new ST04EchoValleyHost(root.transform, world, Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                var group = root.AddComponent<CanvasGroup>();

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.FirstOption.onClick.Invoke();
                view.SecondOption.onClick.Invoke();
                view.ThirdOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.ChooseValleyEntry));

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.SecondOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.RescueSurveyors));

                AssertLockedClicksDoNotAdvance(view, group, values);
                Assert.That(view.Session.SurveyorsRescued, Is.Zero);
                view.FirstOption.onClick.Invoke();
                Assert.That(view.Session.SurveyorsRescued, Is.EqualTo(2));
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.VerifyEchoBehavior));

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.FirstOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.EnterInnerChamber));

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.ThirdOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.MarkAlliesAndOpenDrain));

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.FirstOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));

                AssertLockedClicksDoNotAdvance(view, group, values);
                view.FirstOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                view.SecondOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));

                AssertLockedClicksDoNotAdvance(view, group, values);
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(view.SecondOption.IsInteractable(), Is.True);
                view.SecondOption.onClick.Invoke();
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(ST04EchoValleyFacts.TryRead(Read(values),
                    out ST04EchoValleyOutcome? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Story.Entry, Is.EqualTo(ST04ValleyEntry.SurveyEchoesFromRidge));
                Assert.That(saved.Value.Story.Chamber, Is.EqualTo(ST04ChamberEntry.OpenVentGrate));
                Assert.That(saved.Value.Story.Resolution,
                    Is.EqualTo(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad));
                Assert.That(saved.Value.Story.RescuedSurveyors, Is.EqualTo(2));
                Assert.That(saved.Value.Story.UsesFundedLongRoad, Is.True);
                Assert.That(saved.Value.ShowZhonglingStoneOnM15Monument, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetiredRoadSettlementCannotWriteOrCloseReplacement()
        {
            var root = new GameObject("ST04 retired road settlement");
            var values = new Dictionary<string, int>();
            var world = new FakeEvidence { AllowFundedRidgeOutcome = true };
            ST04EchoValleyHost host = null;
            ST04EchoValleyView replacement = null;
            bool armed = false;
            int writes = 0;
            try
            {
                host = new ST04EchoValleyHost(root.transform, world, key =>
                {
                    if (armed)
                    {
                        armed = false;
                        host.ActiveView.Dispose();
                        Assert.That(host.TryOpen(), Is.True);
                        replacement = host.ActiveView;
                    }
                    return values.TryGetValue(key, out int value) ? value : 0;
                }, (key, value) => { writes++; values[key] = value; });

                Assert.That(host.TryOpen(), Is.True);
                var original = host.ActiveView;
                AdvanceToFundedRoadChoice(original);
                armed = true;
                original.SecondOption.onClick.Invoke();

                Assert.That(replacement, Is.Not.Null);
                Assert.That(host.ActiveView, Is.SameAs(replacement));
                Assert.That(host.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.InspectEmptyMuleCart));
                Assert.That(writes, Is.Zero);
                Assert.That(values, Is.Empty);
                Assert.That(root.transform.childCount, Is.EqualTo(1));

                AdvanceToFundedRoadChoice(replacement);
                replacement.SecondOption.onClick.Invoke();
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(writes, Is.GreaterThan(0));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LostRoadFundingDuringFactReadCannotSettleValley()
        {
            AssertLostRoadProofStopsSettlement(false);
        }

        [Test]
        public void LeavingValleyDuringIntentWriteStopsRoadConfirmation()
        {
            AssertLostRoadProofStopsSettlement(true);
        }

        private static void AssertLostRoadProofStopsSettlement(bool leaveDuringWrite)
        {
            var root = new GameObject("ST04 road settlement loses proof");
            var values = new Dictionary<string, int>();
            var rawRead = Read(values);
            var writes = new List<string>();
            var world = new FakeEvidence { AllowFundedRidgeOutcome = true };
            ST04EchoValleyHost host = null;
            bool armed = false;
            try
            {
                host = new ST04EchoValleyHost(root.transform, world, key =>
                {
                    int value = rawRead(key);
                    if (armed && !leaveDuringWrite &&
                        key == ST04EchoValleyFacts.ConfirmedKey)
                    {
                        armed = false;
                        world.AllowFundedRidgeOutcome = false;
                    }
                    return value;
                }, (key, value) =>
                {
                    writes.Add(key);
                    values[key] = value;
                    if (armed && leaveDuringWrite && key == ST04EchoValleyFacts.IntentKey)
                    {
                        armed = false;
                        world.AtValley = false;
                    }
                });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToFundedRoadChoice(view);

                armed = true;
                Assert.DoesNotThrow(() => view.SecondOption.onClick.Invoke());
                Assert.That(armed, Is.False);
                Assert.That(writes.Count, Is.EqualTo(leaveDuringWrite ? 1 : 0));
                Assert.That(rawRead(ST04EchoValleyFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
                Assert.That(view.SecondOption.IsInteractable(), Is.False);
                if (leaveDuringWrite)
                    Assert.That(writes[0], Is.EqualTo(ST04EchoValleyFacts.IntentKey));

                world.AtValley = true;
                world.AllowFundedRidgeOutcome = true;
                host.RefreshView();
                Assert.That(view.SecondOption.IsInteractable(), Is.True);
                view.SecondOption.onClick.Invoke();

                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(ST04EchoValleyFacts.TryRead(rawRead, out ST04EchoValleyOutcome? saved),
                    Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Story.Resolution,
                    Is.EqualTo(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad));
                Assert.That(saved.Value.Story.UsesFundedLongRoad, Is.True);
                Assert.That(saved.Value.ShowZhonglingStoneOnM15Monument, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AdvanceToFundedRoadChoice(ST04EchoValleyView view)
        {
            view.FirstOption.onClick.Invoke();
            view.SecondOption.onClick.Invoke();
            view.ThirdOption.onClick.Invoke();
            view.SecondOption.onClick.Invoke();
            view.FirstOption.onClick.Invoke();
            view.FirstOption.onClick.Invoke();
            view.ThirdOption.onClick.Invoke();
            view.FirstOption.onClick.Invoke();
            view.SecondOption.onClick.Invoke();
            Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
        }

        [Test]
        public void ExternalViewDisposalClearsActiveViewAndAllowsCleanReopen()
        {
            var root = new GameObject("ST04 external view dispose");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(
                    root.transform, new FakeEvidence(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                firstView.Dispose();
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.DoesNotThrow(() => host.RefreshView());

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(firstView));
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExternalCanvasDestructionMarksViewDisposedAndAllowsHostReopen()
        {
            var root = new GameObject("ST04 external canvas destroy");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(
                    root.transform, new FakeEvidence(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView firstView = host.ActiveView;
                GameObject canvasObject = firstView.Panel.parent.gameObject;

                UnityEngine.Object.DestroyImmediate(canvasObject);
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.DoesNotThrow(() => host.RefreshView());

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposingHostDuringFactReadDoesNotPublishValleySessionOrCanvas()
        {
            var root = new GameObject("ST04 retired during fact read");
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(root.transform, new FakeEvidence(), key =>
                {
                    if (key == ST04EchoValleyFacts.IntentKey) host.Dispose();
                    return 0;
                }, (_, __) => Assert.Fail("Opening must not write facts"));

                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.Session, Is.Null);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ParentDestroyedDuringFactReadDoesNotPublishValleySession()
        {
            var root = new GameObject("ST04 parent retired during fact read");
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(root.transform, new FakeEvidence(), key =>
                {
                    if (key == ST04EchoValleyFacts.IntentKey && root != null)
                        UnityEngine.Object.DestroyImmediate(root);
                    return 0;
                }, (_, __) => Assert.Fail("Opening must not write facts"));

                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.Session, Is.Null);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NestedFactReadOpenCannotPublishSecondValleyCanvas()
        {
            var root = new GameObject("ST04 nested fact read");
            ST04EchoValleyHost host = null;
            bool attempted = false;
            try
            {
                host = new ST04EchoValleyHost(root.transform, new FakeEvidence(), key =>
                {
                    if (!attempted)
                    {
                        attempted = true;
                        Assert.That(host.TryOpen(), Is.False);
                    }
                    return 0;
                }, (_, __) => Assert.Fail("Opening must not write facts"));

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(attempted, Is.True);
                Assert.That(host.ActiveView.Session, Is.SameAs(host.Session));
                Assert.That(root.transform.childCount, Is.EqualTo(1));
                var first = host.ActiveView;
                first.Dispose();
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.SameAs(first));
                Assert.That(root.transform.childCount, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentFailsClosedOnTryOpenWithoutThrowing()
        {
            var root = new GameObject("ST04 destroyed parent");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = new ST04EchoValleyHost(
                root.transform, new FakeEvidence(), Read(values), Write(values));
            try
            {
                UnityEngine.Object.DestroyImmediate(root);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonFiniteAndNonPositiveAspects()
        {
            var root = new GameObject("ST04 invalid aspect");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(
                    root.transform, new FakeEvidence(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                Vector3 initialScale = host.ActiveView.Panel.localScale;

                foreach (float aspect in new[]
                    { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1.5f })
                {
                    Assert.DoesNotThrow(() => host.ActiveView.LayoutForViewportAspect(aspect));
                    Assert.That(host.ActiveView.Panel.localScale, Is.EqualTo(initialScale));
                    Assert.That(host.ActiveView.IsDisposed, Is.False);
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitEchoValleyScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitEchoValleyLayout(chinese: false);
        }

        [Test]
        public void PortraitEchoValleyScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitEchoValleyLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitEchoValleyKeepsAllChoicesReachableInBothLanguages()
        {
            AssertPortraitEchoValleyLayout(chinese: false, viewportHeight: 568);
            AssertPortraitEchoValleyLayout(chinese: true, viewportHeight: 568);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("ST04 missing border on resize");
            var values = new Dictionary<string, int>();
            ST04EchoValleyHost host = null;
            try
            {
                host = new ST04EchoValleyHost(
                    root.transform, new FakeEvidence(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                Transform border = view.Panel.Find("ST04 valley border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitEchoValleyLayout(bool chinese, int viewportHeight = 800)
        {
            var root = new GameObject("ST04 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            ST04EchoValleyHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                host = new ST04EchoValleyHost(
                    root.transform, new FakeEvidence(), Read(values), Write(values));
                Assert.That(host.TryOpen(), Is.True);
                ST04EchoValleyView view = host.ActiveView;
                view.LayoutForViewportAspect(320f / viewportHeight);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                bool shortPortrait = viewportHeight == 568;
                string suffix = (shortPortrait ? "-320x568" : "") + (chinese ? "-zh" : "-en");
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var choices = new[] { view.FirstOption, view.SecondOption, view.ThirdOption };
                var choiceLabels = new[]
                {
                    view.FirstOption.GetComponentInChildren<Text>(true),
                    view.SecondOption.GetComponentInChildren<Text>(true),
                    view.ThirdOption.GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 960f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, shortPortrait ? 312f : 320f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(1f, 1f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, shortPortrait ? 132f : 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    }, viewportHeight, minimumHitHeight: shortPortrait ? 44f : 24f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st04-valley-portrait-reading" + suffix, 320, viewportHeight);

                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    var rect = (RectTransform)choices[i].transform;
                    Assert.That(choices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    choices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (choiceLabels[0], 8, "FirstOption"),
                        (choiceLabels[1], 8, "SecondOption"),
                        (choiceLabels[2], 8, "ThirdOption")
                    }, viewportHeight, minimumHitHeight: 44f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st04-valley-portrait-choices" + suffix, 320, viewportHeight);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(840f, 106f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(14));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                for (int i = 0; i < choices.Length; i++)
                {
                    Assert.That(((RectTransform)choices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 42f)));
                    Assert.That(choiceLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(choiceLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "st04-valley-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify clue inspection still advances cleanly.
                view.LayoutForViewportAspect(320f / viewportHeight);
                view.Pager.FinishAll();
                view.FirstOption.onClick.Invoke();
                view.SecondOption.onClick.Invoke();
                view.ThirdOption.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.ChooseValleyEntry));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportHeight, float minimumHitHeight = 24f)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("ST04 portrait canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minimumHitHeight - 0.01f, Is.True,
                        button.name + " must fit the evidence viewport and meet the expected hit-size floor.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at portrait size.");
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }
    }
}
