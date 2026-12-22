using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M11ReverseRescueViewHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM10(
            Dictionary<string, int> values,
            bool seedRC05Enlisted = false)
        {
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

            if (seedRC05Enlisted)
            {
                var winch = new M08FirstWinchOrderSession();
                Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                Assert.That(winch.TryAssemble(), Is.True);
                Assert.That(winch.TryTightenCable(), Is.True);
                Assert.That(winch.TryTestLift(), Is.True);
                Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                Assert.That(RC05ThirdSquadFacts.TryRecord(new RC05ThirdSquadRecord(
                    trialDeliveryVerified: true, RC05Resolution.EnlistUnderLuJun,
                    skirmishOccurred: false, realZhengYuanVerified: false,
                    oldWomanStoneMentioned: false), read, write), Is.True);
            }

            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);

            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                worldNoticeThreeObserved: true,
                M10RosterAccuracy.VerifiedFirstPass,
                M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.PublishDraft,
                M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false,
                coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);
        }

        [Test]
        public void HostCannotOpenWithoutM10AssemblyPresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("M11 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atPass = false;
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(
                    root.transform, () => atPass, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedThroughM10(values);
                Assert.That(host.TryOpen(), Is.False);

                atPass = true;
                values[M11ReverseRescueFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M11ReverseRescueFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertAndCaptureEntryFooter(M11ReverseRescueView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var choice = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(88f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            foreach (var button in new[] { view.LandGateButton, view.MerchantCaravanButton, view.ReliefPassButton })
            {
                ((RectTransform)button.transform).GetWorldCorners(choice);
                Assert.That(next[0].y, Is.GreaterThan(choice[1].y));
            }
            Assert.That(page[0].y, Is.GreaterThan(next[1].y));
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void NarrowThreeBellsKeepsAllEntryChoicesReadableInBothLanguages()
        {
            var root = new GameObject("M11 portrait entry regression");
            string previousLanguage = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            SeedThroughM10(values, seedRC05Enlisted: true);
            int writes = 0;
            try
            {
                foreach (var language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    using (var host = new M11ReverseRescueHost(
                        root.transform, () => true, () => true, () => false, Reader(values),
                        (key, value) => { values[key] = value; writes++; }))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        var view = host.ActiveView;
                        var canvas = view.Panel.GetComponentInParent<Canvas>();
                        var choices = new[] { view.LandGateButton, view.MerchantCaravanButton, view.ReliefPassButton };
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullText = view.Pager.FullText;
                        var printed = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(34));
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                        Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                        Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                        Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(printed.anchoredPosition.y + printed.rect.yMin));
                        foreach (Button button in choices)
                        {
                            var g = button.GetComponent<CanvasGroup>();
                            Assert.That(g.alpha, Is.EqualTo(0f));
                            Assert.That(g.blocksRaycasts, Is.False);
                        }
                        AssertEntryOverlayEdges(canvas, new[] { view.Pager.NextButton }, choices);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m11-entry-portrait-reading" + suffix, 320, 800);
                        // Walk through the actual pager at the shortest supported phone
                        // aspect; all preceding pages must hold the choices closed.
                        view.LayoutForViewportAspect(320f / 568f);
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Pager.PageIndex, Is.Zero, "Every locale must begin on the actual first page.");
                        var readPages = new System.Text.StringBuilder();
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(34));
                        view.Pager.RevealPage();
                        AssertEntryOverlayEdges(canvas, new[] { view.Pager.NextButton }, choices, 568);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m11-entry-short-first-page" + suffix, 320, 568);
                        while (view.Pager.HasMorePages)
                        {
                            view.Pager.RevealPage();
                            Canvas.ForceUpdateCanvases();
                            Assert.That(view.Pager.PageText.preferredHeight,
                                Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f));
                            foreach (Button button in choices)
                                Assert.That(button.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                            int pageBefore = view.Pager.PageIndex;
                            readPages.Append(view.Pager.CurrentPage);
                            Assert.That(view.Pager.NextButton.IsInteractable(), Is.True);
                            view.Pager.NextButton.onClick.Invoke();
                            Assert.That(view.Pager.PageIndex, Is.EqualTo(pageBefore + 1));
                        }
                        view.Pager.RevealPage();
                        Canvas.ForceUpdateCanvases();
                        Assert.That(view.Pager.PageText.preferredHeight,
                            Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f));
                        readPages.Append(view.Pager.CurrentPage);
                        Assert.That(WithoutLayoutWhitespace(readPages.ToString()), Is.EqualTo(WithoutLayoutWhitespace(fullText)),
                            "Walking through the real Next controls may not omit or repeat story glyphs.");
                        AssertEntryOverlayEdges(canvas, choices, new[] { view.Pager.NextButton }, 568);
                        foreach (Button button in choices)
                            AssertEntryChoiceCaptionFits(button);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m11-entry-short-final-choices" + suffix, 320, 568);
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        float edge = next.anchoredPosition.y + next.rect.yMin;
                        foreach (Button button in choices)
                        {
                            var rect = (RectTransform)button.transform;
                            Assert.That(button.IsInteractable(), Is.True);
                            Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                            AssertEntryChoiceCaptionFits(button);
                            Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(edge));
                            edge = rect.anchoredPosition.y - rect.rect.height / 2f;
                        }
                        Assert.That(edge, Is.GreaterThanOrEqualTo(view.Panel.rect.yMin + 12f));
                        Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                        Assert.That(choices[1].FindSelectableOnDown(), Is.SameAs(choices[2]));
                        AssertEntryOverlayEdges(canvas, choices, new[] { view.Pager.NextButton });
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m11-entry-portrait-choices" + suffix, 320, 800);
                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                        Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                        Assert.That(((RectTransform)choices[0].transform).sizeDelta,
                            Is.EqualTo(new Vector2(272f, 38f)));
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m11-entry-legacy-layout" + suffix, 960, 540);
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        int before = writes;
                        view.LandGateButton.onClick.Invoke();
                        Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.ConscriptionAndTrap));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15), "Later phases retain their layout.");
                        Assert.That(writes, Is.EqualTo(before), "Entering the gate is not the final settlement.");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string WithoutLayoutWhitespace(string text)
            => new string(Array.FindAll(text.ToCharArray(), c => !char.IsWhiteSpace(c)));

        private static void AssertEntryChoiceCaptionFits(Button button)
        {
            Text label = button.GetComponentInChildren<Text>();
            Assert.That(label.fontSize, Is.EqualTo(36), button.name);
            Assert.That(label.resizeTextMaxSize, Is.EqualTo(36), button.name);
            Vector2 bounds = label.rectTransform.rect.size;
            TextGenerationSettings settings = label.GetGenerationSettings(bounds);
            settings.scaleFactor = 1f;
            using (var actual = new TextGenerator())
            using (var unclipped = new TextGenerator())
            {
                Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, button.name);
                settings.fontSize = settings.resizeTextForBestFit
                    ? actual.fontSizeUsedForBestFit : settings.fontSize;
                Assert.That(settings.fontSize, Is.GreaterThan(30), button.name);
                settings.resizeTextForBestFit = false;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, button.name);
                Assert.That(actual.characterCountVisible,
                    Is.EqualTo(unclipped.characterCountVisible), button.name);
            }
        }

        private static void AssertEntryOverlayEdges(Canvas canvas, Button[] hits, Button[] hidden, int height = 800)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M11 viewport edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, height, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    results.Clear();
                    raycaster.Raycast(data, results);
                    return results.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }
                var points = new Vector3[4];
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= height, Is.True, button.name);
                    if (hits.Length == 3)
                        Assert.That(lt.y - rb.y, Is.GreaterThanOrEqualTo(43.99f), button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    Assert.That(Receiver(new Vector2(mid, rb.y + 1f)), Is.SameAs(button.gameObject));
                }
                foreach (Button button in hidden)
                    Assert.That(Receiver(RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)),
                        Is.Not.SameAs(button.gameObject));
            }
            finally
            {
                RenderTexture.active = priorTarget;
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                scaler.enabled = priorScaler;
                canvas.scaleFactor = priorScale;
                camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static string M11CoveText(M11ReverseRescueView view)
        {
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                return view.Body.text;
            }
            finally { RpgUiLocalization.SetLanguage(language); }
        }

        [Test]
        public void FullFlowWithShenLiAbsentOulinAndRC05EnlistedCommitsShoreBoatmanOnce()
        {
            var root = new GameObject("M11 host shen li flow");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values, seedRC05Enlisted: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M11ReverseRescueHost host = null;
            M11ReverseRescueHost duplicate = null;
            try
            {
                host = new M11ReverseRescueHost(
                    root.transform, () => true, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;

                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    AssertAndCaptureEntryFooter(view, "m11-three-bells-footer-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    AssertAndCaptureEntryFooter(view, "m11-three-bells-footer-zh");
                }
                finally { RpgUiLocalization.SetLanguage(language); }
                view.Pager.FinishAll();
                view.LandGateButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.ConscriptionAndTrap));
                Assert.That(view.HaoLieEnforceButton.gameObject.activeSelf, Is.True);

                view.HaoLieRefuseButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.FogExtraction));

                view.HearFogCallButton.onClick.Invoke();
                view.HearFogCallButton.onClick.Invoke();
                view.HearFogCallButton.onClick.Invoke();
                Assert.That(host.Session.EchoCallsHeard, Is.EqualTo(3));

                view.AnswerPresentButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.PostRescuePact));
                // SCENE_SCRIPT_M11 sections 3-4: her craft and her new friends
                // got you out; the cove landing comes before her "say 'here'".
                string cove = M11CoveText(view);
                Assert.That(cove, Does.Contain("她带来的是她的手艺，和她新交的朋友。这一次，是他们把你救了出来。"));
                Assert.That(cove, Does.Contain("那个孩子终于哭了出来").And.Contain("把湿透的袖子拧干"));
                Assert.That(cove.IndexOf("他们把你救了出来"), Is.LessThan(cove.IndexOf("答‘在’。就一个字。")));
                Assert.That(cove, Does.Not.Contain("欧林点着人数"),
                    "Oulin counts heads only when he came along.");

                view.MutualDivisionButton.onClick.Invoke();
                view.ConfirmRescueButton.onClick.Invoke();

                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M11ReverseRescueFacts.TryRead(read, out M11ReverseRescueRecord? saved), Is.True);
                Assert.That(saved.Value.ThirdSquadStance, Is.EqualTo(M11ThirdSquadConscriptionStance.RefusedForcedConscription));
                Assert.That(saved.Value.ShoreBoatmanTookHelm, Is.True);
                Assert.That(saved.Value.ImprovesShenRelation, Is.True);

                duplicate = new M11ReverseRescueHost(
                    root.transform, () => true, () => true, () => false, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FallbackArtisansWhenShenLiAbsentAndInterruptedSaveRecoverCleanly()
        {
            var root = new GameObject("M11 host fallback retry");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M11ReverseRescueFacts.RescueProviderKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M11ReverseRescueFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(
                    root.transform, () => true, () => false, () => true, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;

                view.ReliefPassButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.PostRescuePact));

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmRescueButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.False);

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmRescueButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.ConfirmRescueButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M11ReverseRescueFacts.TryRead(read, out M11ReverseRescueRecord? saved), Is.True);
                Assert.That(saved.Value.UsedHigherCostFallback, Is.True);
                Assert.That(saved.Value.EchoCallsHeard, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposingHostDuringSuccessfulConfirmationDoesNotThrowOrRepeatSave()
        {
            var root = new GameObject("M11 dispose during confirmation");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            int confirmWrites = 0;
            M11ReverseRescueHost host = null;
            Action<string, int> write = (key, value) =>
            {
                values[key] = value;
                if (key == M11ReverseRescueFacts.ConfirmedKey && value == 1)
                {
                    confirmWrites++;
                    host.Dispose();
                }
            };

            try
            {
                host = new M11ReverseRescueHost(
                    root.transform, () => true, () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ReliefPassButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M11Phase.PostRescuePact));

                var confirm = view.ConfirmRescueButton;
                Assert.DoesNotThrow(() => confirm.onClick.Invoke());
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.Session.IsCompleted, Is.True);
                Assert.That(confirmWrites, Is.EqualTo(1));
                Assert.That(M11ReverseRescueFacts.TryRead(
                    read, out M11ReverseRescueRecord? saved), Is.True);
                Assert.That(saved.Value.UsedHigherCostFallback, Is.True);
                Assert.That(saved.Value.EchoCallsHeard, Is.Zero);
                Assert.DoesNotThrow(() => confirm.onClick.Invoke());
                Assert.That(confirmWrites, Is.EqualTo(1));
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleAspectPresenceWithdrawalAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M11 host guards");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool atPass = true;
            M11ReverseRescueHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M11ReverseRescueHost(
                    root.transform, () => atPass, () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("THREE BELLS AT HUILAN PASS"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                view.MerchantCaravanButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                var confirmBtn = view.ConfirmRescueButton;

                atPass = false;
                confirmBtn.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);

                atPass = true;
                host.Dispose();
                confirmBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReverseRescueChoicesStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M11 choice persistence");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            M11ReverseRescueHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M11ReverseRescueHost(
                    root.transform, () => true, () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.LandGateButton);
                AssertControlVisible(view.MerchantCaravanButton);
                AssertControlVisible(view.ReliefPassButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.LandGateButton);
                AssertControlVisible(view.MerchantCaravanButton);
                AssertControlVisible(view.ReliefPassButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.LandGateButton);
                AssertControlVisible(view.MerchantCaravanButton);
                AssertControlVisible(view.ReliefPassButton);

                // Advancing to the next phase resets the pager cleanly to page 0.
                view.MerchantCaravanButton.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(M11Phase.ConscriptionAndTrap));
                Assert.That(view.Pager.PageIndex, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
