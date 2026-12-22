using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M10AssemblyViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static M10AssemblySession CreateVerifiedSession()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);

            Assert.That(M10AssemblySession.TryCreateFromSavedFacts(read, out var session), Is.True);
            return session;
        }

        private static void AdvanceToConfirm(M10AssemblyView view)
        {
            view.ObserveNoticeButton.onClick.Invoke();
            view.ReconcileRecordsButton.onClick.Invoke();
            view.PresentM02CopyButton.onClick.Invoke();
            view.PublishDraftButton.onClick.Invoke();
            view.SignFullCoverageButton.onClick.Invoke();
            view.HearBellTowerReportButton.onClick.Invoke();
        }

        [Test]
        public void ChineseAssemblyUsesCanonicalJingwanAndYiLeiNames()
        {
            var root = new GameObject("M10 canonical names");
            string savedLanguage = RpgUiLocalization.Language;
            M10AssemblyView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = CreateVerifiedSession();
                view = new M10AssemblyView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => { });

                Assert.That(view.Body.text, Does.Contain("镜湾"));
                Assert.That(view.ObserveNoticeButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("镜湾"));
                view.ObserveNoticeButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("伊蕾"));
                Assert.That(view.ReconcileRecordsButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("伊蕾"));
                view.ReconcileRecordsButton.onClick.Invoke();
                view.PresentM02CopyButton.onClick.Invoke();
                view.PublishDraftButton.onClick.Invoke();
                view.SignFullCoverageButton.onClick.Invoke();
                view.HearBellTowerReportButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("镜湾"));
                Assert.That(view.Body.text, Does.Not.Contain("靖湾"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Contain("Jingwan"));
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.BellTowerTurn));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyingCoreChildControlDetachesLocaleAndBlocksClicks()
        {
            var root = new GameObject("M10 view partial teardown");
            string savedLanguage = RpgUiLocalization.Language;
            M10AssemblyView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                int commits = 0;

                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () => commits++);
                Assert.That(view.IsDisposed, Is.False);

                // Destroy a core child control while leaving canvas and panel alive.
                UnityEngine.Object.DestroyImmediate(view.TradeForConcessionsButton.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => view.ObserveNoticeButton.onClick.Invoke());
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.NoticeAndArrival));
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => view.Dispose());
                Assert.That(commits, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksAssemblyChoicesAndCommitUntilRestored()
        {
            var root = new GameObject("M10 assembly input lock");
            M10AssemblyView view = null;
            try
            {
                var session = CreateVerifiedSession();
                int reconciliations = 0, commits = 0;
                view = new M10AssemblyView(
                    root.transform, session,
                    () => { reconciliations++; return true; }, () => true,
                    () => false, () => false, () => commits++);
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();

                group.interactable = false;
                Assert.That(view.ObserveNoticeButton.IsInteractable(), Is.False);
                view.ObserveNoticeButton.onClick.Invoke();
                Assert.That(session.WorldNoticeThreeObserved, Is.False);
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.NoticeAndArrival));

                group.interactable = true;
                view.ObserveNoticeButton.onClick.Invoke();
                group.interactable = false;
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(reconciliations, Is.Zero);
                Assert.That(session.RosterAccuracy.HasValue, Is.False);
                group.interactable = true;
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(reconciliations, Is.EqualTo(1));
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));

                group.interactable = false;
                view.PresentM02CopyButton.onClick.Invoke();
                view.RetrieveArchiveCopyButton.onClick.Invoke();
                Assert.That(session.BattleReportSource.HasValue, Is.False);
                group.interactable = true;
                view.PresentM02CopyButton.onClick.Invoke();
                Assert.That(session.BattleReportSource, Is.EqualTo(M10BattleReportSource.CarriedFromM02));

                view.Panel.gameObject.SetActive(false);
                view.PublishDraftButton.onClick.Invoke();
                view.TradeForConcessionsButton.onClick.Invoke();
                view.KeepConfidentialButton.onClick.Invoke();
                Assert.That(session.HanLedgerUse.HasValue, Is.False);
                view.Panel.gameObject.SetActive(true);
                view.PublishDraftButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.SupplyContractTable));

                group.interactable = false;
                view.SignFullCoverageButton.onClick.Invoke();
                view.RecordPartialGapButton.onClick.Invoke();
                Assert.That(session.SupplyContract.HasValue, Is.False);
                group.interactable = true;
                view.RecordPartialGapButton.onClick.Invoke();
                Assert.That(session.SupplyContract, Is.EqualTo(M10SupplyContractStatus.PartialGapToM13));

                group.interactable = false;
                view.HearBellTowerReportButton.onClick.Invoke();
                Assert.That(session.BellTowerSeizureHeard, Is.False);
                group.interactable = true;
                view.HearBellTowerReportButton.onClick.Invoke();
                Assert.That(session.BellTowerSeizureHeard, Is.True);
                group.interactable = false;
                view.ConfirmAssemblyButton.onClick.Invoke();
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.ConfirmAssemblyButton.onClick.Invoke();
                Assert.That(commits, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.ConfirmAssemblyButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutThrowing()
        {
            var root = new GameObject("M10 view aspect guard");
            M10AssemblyView view = null;
            try
            {
                var session = CreateVerifiedSession();
                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () => { });

                view.LayoutForViewportAspect(16f / 9f);
                Vector3 expectedScale = view.Panel.localScale;

                foreach (float badAspect in new[]
                {
                    0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity
                })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(badAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(expectedScale));
                }

                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantCommitClickIsBlockedWhileHostCallbackIsInFlight()
        {
            var root = new GameObject("M10 view reentrant commit");
            M10AssemblyView view = null;
            try
            {
                var session = CreateVerifiedSession();
                int commits = 0;

                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () =>
                    {
                        commits++;
                        Assert.That(view.ConfirmAssemblyButton.interactable, Is.False);
                        view.ConfirmAssemblyButton.onClick.Invoke();
                    });

                AdvanceToConfirm(view);
                view.ConfirmAssemblyButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ThrowingOnCommitAfterDisposingViewDoesNotResurrectView()
        {
            var root = new GameObject("M10 view dispose-then-throw");
            string savedLanguage = RpgUiLocalization.Language;
            M10AssemblyView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();

                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () =>
                    {
                        view.Dispose();
                        throw new InvalidOperationException("Host disposed view before throwing");
                    });

                AdvanceToConfirm(view);
                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmAssemblyButton.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitAssemblyStacksChoicesAndReadingCleanlyInEnglish()
        {
            AssertPortraitAssemblyLayout(chinese: false);
        }

        [Test]
        public void PortraitAssemblyStacksChoicesAndReadingCleanlyInChinese()
        {
            AssertPortraitAssemblyLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M10 assembly missing border on resize");
            M10AssemblyView view = null;
            try
            {
                var session = CreateVerifiedSession();
                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () => { });
                Transform border = view.Panel.Find("M10 assembly border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitAssemblyLayout(bool chinese)
        {
            var root = new GameObject("M10 assembly portrait regression");
            string savedLanguage = RpgUiLocalization.Language;
            string outcomeKey = RpgChoiceConsequences.PreferenceKey;
            bool hadOutcomePreference = PlayerPrefs.HasKey(outcomeKey);
            int oldOutcomePreference = PlayerPrefs.GetInt(outcomeKey, 0);
            M10AssemblyView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                PlayerPrefs.SetInt(outcomeKey, 0);
                var session = CreateVerifiedSession();
                view = new M10AssemblyView(
                    root.transform, session, () => true, () => true, () => false, () => false,
                    () => { });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";

                // Advance to ThreeRecordReconciliation for multi-page portrait reading verification.
                view.Pager.FinishAll();
                view.ObserveNoticeButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 940f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));

                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.True);
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextText = view.Pager.NextButton.GetComponentInChildren<Text>();
                var pageRect = view.Pager.PageText.rectTransform;
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(1f, 1f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextRect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                Assert.That(nextText.fontSize, Is.EqualTo(30));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextText.resizeTextForBestFit, Is.False);
                Assert.That(nextRect.anchoredPosition.x,
                    Is.LessThan(view.Panel.rect.width * 0.5f));
                Assert.That(nextRect.anchoredPosition.y,
                    Is.LessThan(pageRect.anchoredPosition.y - pageRect.rect.height * 0.5f));
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[] { (view.Heading, 9), (nextText, 9) });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-assembly-portrait-reading" + suffix, 320, 800);

                // Exercise real Next button paging and verify stage/text integrity.
                string readingFullText = view.Pager.FullText;
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                Assert.That(view.Pager.FullText, Is.EqualTo(readingFullText));
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));

                // Walk to HanQiaoConfrontation ledger choice (3 simultaneous choices).
                view.Pager.FinishAll();
                view.ReconcileRecordsButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PresentM02CopyButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                Assert.That(session.BattleReportSource, Is.EqualTo(M10BattleReportSource.CarriedFromM02));

                view.Pager.FinishAll();
                var choices = new[]
                {
                    view.PublishDraftButton,
                    view.TradeForConcessionsButton,
                    view.KeepConfidentialButton
                };
                var choiceLabels = new (Text label, int minRenderedPx)[choices.Length + 1];
                choiceLabels[0] = (view.Heading, 9);

                var bodyRect = view.Body.rectTransform;
                float lowerEdge = bodyRect.anchoredPosition.y - bodyRect.rect.height / 2f;
                for (int i = 0; i < choices.Length; i++)
                {
                    Button button = choices[i];
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    choiceLabels[i + 1] = (label, 12);
                    Assert.That(button.IsInteractable(), Is.True, button.name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(36), button.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(36), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                Assert.That(choices[1].FindSelectableOnDown(), Is.SameAs(choices[2]));
                AssertNativePortraitRender(canvas, choices, choiceLabels);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-assembly-portrait-choices" + suffix, 320, 800);

                PlayerPrefs.SetInt(outcomeKey, 1);
                view.Refresh();
                view.Pager.FinishAll();
                view.LayoutForViewportAspect(320f / 568f);
                view.Pager.FinishAll();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                Assert.That(view.Panel.anchoredPosition.y - view.Panel.rect.height / 2f, Is.EqualTo(10f));
                Assert.That(choiceLabels[1].label.text, Does.Contain(chinese ? "丢官" : "loses his post"));
                Assert.That(choiceLabels[3].label.text, Does.Contain(chinese ? "姜婶" : "Aunt Jiang"));
                AssertNativePortraitRender(canvas, choices, choiceLabels, height: 568);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m10-assembly-portrait-ledger-outcomes" + suffix, 320, 568);
                PlayerPrefs.SetInt(outcomeKey, 0);
                view.Refresh();

                // Restore 16:9 legacy geometry and verify all exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                Assert.That(((RectTransform)choices[0].transform).sizeDelta, Is.EqualTo(new Vector2(272f, 38f)));
                var firstChoiceLabel = choices[0].GetComponentInChildren<Text>();
                Assert.That(firstChoiceLabel.fontSize, Is.EqualTo(13));
                Assert.That(firstChoiceLabel.resizeTextMaxSize, Is.EqualTo(13));
                Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextText.fontSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextText.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m10-assembly-legacy-layout" + suffix, 960, 540);
            }
            finally
            {
                view?.Dispose();
                if (hadOutcomePreference) PlayerPrefs.SetInt(outcomeKey, oldOutcomePreference);
                else PlayerPrefs.DeleteKey(outcomeKey);
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx)[] labels,
            int height = 800)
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
            var probeObject = new GameObject("M10 assembly portrait canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, height, 24);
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
                    (float)height / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= height &&
                        high.y - low.y >= (controls.Length == 1 ? 23.5f : 43.99f), Is.True,
                        button.name + " must fit the viewport and meet its paging or decision touch floor.");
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

                foreach (var (label, minRenderedPx) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        label.name + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, label.name);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), label.name);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        label.name + " must render unclipped at portrait size.");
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

        [Test]
        public void FinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M10 assembly choice persistence");
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            M10AssemblyView view = null;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = CreateVerifiedSession();
                view = new M10AssemblyView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => { });

                view.Pager.FinishAll();
                view.ObserveNoticeButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ReconcileRecordsButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PresentM02CopyButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                Assert.That(session.BattleReportSource.HasValue, Is.True);
                Assert.That(view.Pager.IsReading, Is.True,
                    "Entering the Han Qiao ledger decision must start on page 1.");

                view.Pager.FinishAll();
                view.Pager.RevealPage();

                var buttons = new[]
                {
                    view.PublishDraftButton,
                    view.TradeForConcessionsButton,
                    view.KeepConfidentialButton
                };
                var sizes = new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) };
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (Vector2Int size in sizes)
                    {
                        view.LayoutForViewportAspect((float)size.x / size.y);
                        Canvas.ForceUpdateCanvases();
                        string context = $"M10 HanQiao ledger ({lang}, {size.x}x{size.y})";

                        Assert.That(view.Pager.IsReading, Is.False,
                            context + " must stay on the final choice page after language/aspect changes.");
                        Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f).Within(0.001f),
                            context + " choices must stay at full opacity.");
                        Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False,
                            context + " next button must stay hidden once choices are shown.");

                        for (int i = 0; i < buttons.Length; i++)
                        {
                            Button button = buttons[i];
                            Assert.That(button.gameObject.activeInHierarchy, Is.True,
                                context + " button " + i + " must be visible.");
                            Assert.That(button.interactable, Is.True,
                                context + " button " + i + " must be interactable.");

                            Text label = button.GetComponentInChildren<Text>();
                            Assert.That(label, Is.Not.Null, context + " label " + i);
                            Assert.That(string.IsNullOrEmpty(label.text), Is.False,
                                context + " label " + i + " must not be empty.");
                            Rect labelRect = label.rectTransform.rect;
                            Assert.That(labelRect.width, Is.GreaterThan(0f), context + " label " + i);
                            Assert.That(labelRect.height, Is.GreaterThan(0f), context + " label " + i);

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
                        }
                    }
                }

                // Advancing to SupplyContractTable must reset the pager back to page 1.
                view.PublishDraftButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.SupplyContractTable));
                Assert.That(view.Pager.IsReading, Is.True,
                    "Advancing to a new assembly phase must start on page 1.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
