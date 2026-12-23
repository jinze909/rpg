using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class M05SeranLettersViewTests
    {
        private static void SeedVerifiedLanding(Dictionary<string, int> save)
        {
            Func<string, int> read = key =>
                save.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => save[key] = value;
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead,
                    FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 8, true, true), read, write), Is.True);
        }

        [Test]
        public void EnglishPortraitLetterActionsStayReadableAndSeparate()
        {
            AssertPortraitLetterActions(false);
        }

        [Test]
        public void ChinesePortraitLetterActionsStayReadableAndSeparate()
        {
            AssertPortraitLetterActions(true);
        }

        private static void AssertPortraitLetterActions(bool chinese)
        {
            var root = new GameObject("M05 native-size portrait letter evidence");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int writes = 0;
                using (var view = new M05SeranLettersView(root.transform, _ => writes++))
                {
                    string locale = chinese ? "zh" : "en";
                    Canvas canvas = view.Dialogue.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(16f / 9f);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m05-seran-320x800-control-" + locale, 320, 800);
                    string originalText = view.Pager.FullText;

                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.FullText, Is.EqualTo(originalText));
                    Assert.That(view.Dialogue.fontSize, Is.EqualTo(30));
                    Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(30));
                    Assert.That(view.Heading.fontSize, Is.EqualTo(34));
                    Assert.That(view.Heading.resizeTextMinSize, Is.EqualTo(28));
                    Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(34));
                    float dialogueTop = view.Dialogue.rectTransform.anchoredPosition.y +
                        view.Dialogue.rectTransform.rect.height * 0.5f;
                    float headingBottom = view.Heading.rectTransform.anchoredPosition.y -
                        view.Heading.rectTransform.rect.height * 0.5f;
                    float portraitBottom = view.SpeakerPortrait.rectTransform.anchoredPosition.y -
                        view.SpeakerPortrait.rectTransform.rect.height * 0.5f;
                    Assert.That(dialogueTop, Is.LessThan(headingBottom));
                    Assert.That(dialogueTop, Is.LessThan(portraitBottom));
                    var nextRect = (RectTransform)view.Pager.NextButton.transform;
                    Text nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(200f, 136f)));
                    Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                    view.Pager.RevealPage();
                    if (view.Pager.HasMorePages)
                    {
                        Assert.That(view.TakeButton.IsInteractable(), Is.False);
                        Assert.That(view.LeaveButton.IsInteractable(), Is.False);
                    }
                    view.Pager.FinishAll();
                    AssertPortraitLetterPair(view, view.TakeButton, view.LeaveButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m05-seran-320x800-choice-" + locale, 320, 800);

                    // Invoke the existing callbacks, not a claim of physical pointer input.
                    view.TakeButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));
                    AssertPortraitLetterPair(view, view.ReadPacketButton, view.ContinueButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m05-seran-320x800-packet-" + locale, 320, 800);
                    Assert.That(writes, Is.Zero);
                    view.ReadPacketButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(view.ReadPacketButton.gameObject.activeSelf, Is.False);
                    Assert.That(writes, Is.Zero);
                    view.LayoutForViewportAspect(16f / 9f);
                    Assert.That(view.Dialogue.fontSize, Is.EqualTo(19));
                    Assert.That(view.Heading.fontSize, Is.EqualTo(25));
                    Assert.That(view.Heading.resizeTextMinSize, Is.EqualTo(10));
                    Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                    Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                    Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta,
                        Is.EqualTo(new Vector2(580f, 45f)));
                    Assert.That(view.ContinueButton.GetComponentInChildren<Text>().resizeTextMaxSize, Is.EqualTo(18));
                    view.ContinueButton.onClick.Invoke();
                    Assert.That(writes, Is.EqualTo(1));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishPortraitLetterNextTurnsARealPageWithoutCommitting()
        {
            AssertPortraitLetterNextTurnsARealPageWithoutCommitting(false);
        }

        [Test]
        public void ChinesePortraitLetterNextTurnsARealPageWithoutCommitting()
        {
            AssertPortraitLetterNextTurnsARealPageWithoutCommitting(true);
        }

        private static void AssertPortraitLetterNextTurnsARealPageWithoutCommitting(bool chinese)
        {
            var root = new GameObject("M05 fresh active reading evidence");
            string language = RpgUiLocalization.Language;
            var events = EventSystem.current;
            if (events == null)
                events = root.AddComponent<EventSystem>();
            GameObject previousSelection = events.currentSelectedGameObject;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                int writes = 0;
                using (var view = new M05SeranLettersView(root.transform, _ => writes++))
                {
                    view.LayoutForViewportAspect(320f / 800f);
                    var pager = view.Pager;
                    Assert.That(pager.PageIndex, Is.Zero);
                    pager.RevealPage();
                    Assert.That(pager.HasMorePages, Is.True, "The authored opening needs to have a real next page.");
                    Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
                    AssertHeldLetterActions(view);
                    string before = pager.CurrentPage;
                    string fullText = pager.FullText;
                    string locale = chinese ? "zh" : "en";
                    var canvas = view.Dialogue.GetComponentInParent<Canvas>();
                    if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                        Assert.Ignore("No native pointer/capture evidence with a null graphics device.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m05-seran-320x800-active-next-" + locale, 320, 800);
                    ClickPortraitLetterNextEdge(canvas, events, pager.NextButton);
                    Assert.That(pager.PageIndex, Is.EqualTo(1));
                    Assert.That(pager.CurrentPage, Is.Not.Empty.And.Not.EqualTo(before));
                    Assert.That(pager.FullText, Is.EqualTo(fullText));
                    Assert.That(view.SelectedDecision, Is.Null);
                    Assert.That(writes, Is.Zero, "Turning a page must not invoke the host settlement callback.");
                    Assert.That(view.ReadPacketButton.gameObject.activeInHierarchy, Is.False);
                    Assert.That(view.ContinueButton.gameObject.activeInHierarchy, Is.False);
                    if (pager.HasMorePages)
                        AssertHeldLetterActions(view);
                    pager.RevealPage();
                    Assert.That(pager.PageIndex, Is.EqualTo(1), "Evidence must show the actual page reached by the click.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m05-seran-320x800-after-active-next-" + locale, 320, 800);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                if (events != null && events.gameObject != root)
                    events.SetSelectedGameObject(previousSelection);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertHeldLetterActions(M05SeranLettersView view)
        {
            foreach (Button choice in new[] { view.TakeButton, view.LeaveButton })
            {
                CanvasGroup held = choice.GetComponent<CanvasGroup>();
                Assert.That(held, Is.Not.Null);
                Assert.That(held.alpha, Is.Zero);
                Assert.That(held.blocksRaycasts, Is.False);
            }
            Assert.That(view.ReadPacketButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(view.ContinueButton.gameObject.activeInHierarchy, Is.False);
        }

        private static void ClickPortraitLetterNextEdge(Canvas canvas, EventSystem events, Button next)
        {
            const int width = 320;
            const int height = 800;
            var cameraObject = new GameObject("M05 next pointer probe", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var texture = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldEnabled = scaler.enabled;
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = texture;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4];
                ((RectTransform)next.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(high.y - low.y, Is.GreaterThanOrEqualTo(43.5f));
                Assert.That(low.x >= 0f && high.x <= width && low.y >= 0f && high.y <= height, Is.True);
                float x = (low.x + high.x) * 0.5f;
                var probe = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                foreach (float y in new[] { high.y - 1f, low.y + 1f })
                {
                    hits.Clear();
                    probe.position = new Vector2(x, y);
                    raycaster.Raycast(probe, hits);
                    Assert.That(hits.Count, Is.GreaterThan(0));
                    Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                        Is.SameAs(next.gameObject));
                }
                Assert.That(ExecuteEvents.Execute(next.gameObject, probe, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldEnabled;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cameraObject);
                RenderTexture.ReleaseTemporary(texture);
            }
        }

        private static void AssertPortraitLetterPair(M05SeranLettersView view, Button first, Button second)
        {
            var upper = (RectTransform)first.transform;
            var lower = (RectTransform)second.transform;
            var source = view.Dialogue.rectTransform;
            var next = (RectTransform)view.Pager.NextButton.transform;
            var paper = upper.parent.Find("M05 Seran letters canvas paper") as RectTransform;
            Assert.That(paper, Is.Not.Null, "Check the outlined paper, not just the larger authored canvas.");
            var paperOutline = paper.GetComponent<Outline>();
            Assert.That(paperOutline, Is.Not.Null);
            float paperBottom = paper.anchoredPosition.y + paper.rect.yMin;
            float clearBottom = paperBottom + Mathf.Abs(paperOutline.effectDistance.y);
            float upperTop = upper.anchoredPosition.y + upper.rect.height * 0.5f;
            // Next is held instead of the choices while reading. Its reserved
            // local footprint must also be clear if transitions share a frame.
            float nextBottom = source.anchoredPosition.y - source.rect.height * 0.5f +
                12f - next.rect.height * 0.5f;
            Assert.That(upperTop, Is.LessThan(nextBottom));
            Assert.That(upper.anchoredPosition.y - upper.rect.height * 0.5f,
                Is.GreaterThan(lower.anchoredPosition.y + lower.rect.height * 0.5f));
            foreach (Button button in new[] { first, second })
            {
                Assert.That(button.IsInteractable(), Is.True);
                var rect = (RectTransform)button.transform;
                Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                Assert.That(rect.anchoredPosition.y + rect.rect.yMin, Is.GreaterThan(clearBottom),
                    $"{button.name} must leave the lower brass outline exposed inside the paper edge.");
                Text label = button.GetComponentInChildren<Text>();
                var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                settings.fontSize = label.resizeTextMaxSize;
                settings.resizeTextForBestFit = false;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                settings.scaleFactor = 1f;
                using (var generator = new TextGenerator())
                    Assert.That(generator.GetPreferredHeight(label.text, settings),
                        Is.GreaterThan(0f).And.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                        $"The full-size caption for {button.name} must fit without clipping.");
            }
        }

        [Test]
        public void TakingPacketPreviewsAuthoredLettersButOnlyTheHostRecordsTheChoice()
        {
            var root = new GameObject("M05 letters accepted");
            M05SeranLettersView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            var store = new Dictionary<string, int>();
            Func<string, int> read = key => store.TryGetValue(key, out int v) ? v : 0;
            Action<string, int> write = (key, value) => store[key] = value;
            try
            {
                SeedVerifiedLanding(store);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int calls = 0;
                view = new M05SeranLettersView(root.transform, decision =>
                {
                    calls++;
                    Assert.That(M05LettersFacts.TryRecord(decision, read, write), Is.True);
                });
                Assert.That(view.SelectedDecision, Is.Null);
                Assert.That(view.TakeButton.gameObject.activeSelf, Is.True);
                view.ContinueButton.onClick.Invoke();
                Assert.That(calls, Is.Zero, "Hidden Continue cannot skip the choice.");

                view.TakeButton.onClick.Invoke();
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));
                Assert.That(view.ReadPacketButton.gameObject.activeSelf, Is.True);
                Assert.That(view.Dialogue.text, Does.Not.Contain("household accounts"));
                view.ReadPacketButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("household accounts"));
                Assert.That(view.Dialogue.text, Does.Contain("child's drawing"));
                Assert.That(view.Dialogue.text, Does.Contain("None has been delivered yet"));
                Assert.That(view.ContinueButton.interactable, Is.True);
                Assert.That(M05LettersFacts.TryRead(read, out M05LetterDecision? beforeSave), Is.True);
                Assert.That(beforeSave, Is.Null);
                view.LeaveButton.onClick.Invoke();
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));

                view.ContinueButton.onClick.Invoke();
                view.ContinueButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(M05LettersFacts.TryRead(read, out M05LetterDecision? afterSave), Is.True);
                Assert.That(afterSave, Is.EqualTo(M05LetterDecision.TakePacket));
                Assert.That(M05LettersFacts.LettersCarried(afterSave), Is.EqualTo(8));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SpeakerPortraitDisplaysPointFilteredSeranCourierSpriteWithoutBlockingInput()
        {
            var root = new GameObject("M05 Seran portrait test");
            M05SeranLettersView view = null;
            try
            {
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);
                Assert.That(manifest.SeranLetterCarrier, Is.Not.Null);

                view = new M05SeranLettersView(root.transform, _ => { });
                Image portrait = view.SpeakerPortrait;
                Assert.That(portrait, Is.Not.Null);
                Assert.That(portrait.sprite, Is.EqualTo(manifest.SeranLetterCarrier));
                Assert.That(portrait.preserveAspect, Is.True);
                Assert.That(portrait.raycastTarget, Is.False);
                Assert.That(portrait.enabled, Is.True);
                Assert.That(portrait.gameObject.activeSelf, Is.True);
                Assert.That(portrait.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(portrait.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));

                view.TakeButton.onClick.Invoke();
                view.ReadPacketButton.onClick.Invoke();
                Assert.That(portrait.sprite, Is.EqualTo(manifest.SeranLetterCarrier));
                Assert.That(portrait.raycastTarget, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LeavingPacketCannotTurnIntoAcceptanceOnHiddenButtonSubmit()
        {
            var root = new GameObject("M05 letters left for next boat");
            M05SeranLettersView view = null;
            try
            {
                int calls = 0;
                M05LetterDecision result = default;
                view = new M05SeranLettersView(root.transform, decision =>
                {
                    calls++;
                    result = decision;
                });
                view.LeaveButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("next boat"));
                Assert.That(view.ReadPacketButton.gameObject.activeSelf, Is.False);
                view.ReadPacketButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Not.Contain("doorstep"));
                view.TakeButton.onClick.Invoke();
                Assert.That(view.SelectedDecision,
                    Is.EqualTo(M05LetterDecision.LeaveForNextBoat));
                view.ContinueButton.onClick.Invoke();
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(result, Is.EqualTo(M05LetterDecision.LeaveForNextBoat));
                Assert.That(M05LettersFacts.LettersCarried(result), Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedHostWriteKeepsSelectionAndAllowsExactlyOneRetry()
        {
            var root = new GameObject("M05 letters interrupted host");
            M05SeranLettersView view = null;
            try
            {
                int attempts = 0;
                int successes = 0;
                view = new M05SeranLettersView(root.transform, decision =>
                {
                    attempts++;
                    view.ContinueButton.onClick.Invoke();
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom write");
                    successes++;
                    Assert.That(decision, Is.EqualTo(M05LetterDecision.TakePacket));
                });
                view.TakeButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() =>
                    view.ContinueButton.onClick.Invoke());
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));
                Assert.That(view.ContinueButton.interactable, Is.True);
                Assert.That(attempts, Is.EqualTo(1));
                view.ContinueButton.onClick.Invoke();
                view.ContinueButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(successes, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SwitchingLanguageKeepsTheUncommittedChoiceAndLetterCount()
        {
            var root = new GameObject("M05 letters locale switch");
            M05SeranLettersView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M05SeranLettersView(root.transform, _ => { });
                view.TakeButton.onClick.Invoke();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Dialogue.text, Does.Not.Contain("我把门槛修好了"));
                view.ReadPacketButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("我把门槛修好了"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Dialogue.text, Does.Contain("I fixed the doorstep"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Dialogue.text, Does.Contain("还没有送达任何人"));
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.ContinueButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ParentInputLockBlocksChoicePreviewAndCommitUntilUnlocked()
        {
            var root = new GameObject("M05 letters parent input lock");
            M05SeranLettersView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                int saved = 0;
                view = new M05SeranLettersView(root.transform, decision =>
                {
                    Assert.That(decision, Is.EqualTo(M05LetterDecision.TakePacket));
                    saved++;
                });
                Canvas canvas = view.TakeButton.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(view.TakeButton.IsInteractable(), Is.False);
                view.TakeButton.onClick.Invoke();
                view.LeaveButton.onClick.Invoke();
                Assert.That(view.SelectedDecision, Is.Null);
                Assert.That(saved, Is.Zero);

                group.interactable = true;
                view.TakeButton.onClick.Invoke();
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.TakePacket));

                group.interactable = false;
                Assert.That(view.ReadPacketButton.IsInteractable(), Is.False);
                Assert.That(view.ContinueButton.IsInteractable(), Is.False);
                view.ReadPacketButton.onClick.Invoke();
                view.ContinueButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Not.Contain("doorstep"));
                Assert.That(saved, Is.Zero);

                group.interactable = true;
                view.ReadPacketButton.onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("doorstep"));
                view.ContinueButton.onClick.Invoke();
                view.ContinueButton.onClick.Invoke();
                Assert.That(saved, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NullParentOrCallbackRejectedAndDisposedUiCannotDeliverAgain()
        {
            var root = new GameObject("M05 letters disposed");
            M05SeranLettersView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new M05SeranLettersView(null, _ => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M05SeranLettersView(root.transform, null));
                int saved = 0;
                view = new M05SeranLettersView(root.transform, _ => saved++);
                view.TakeButton.onClick.Invoke();
                view.Dispose();
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(1f));
                Assert.That(saved, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CourierNameplateNamesTheOldManAndRestoresTheHarborTitleInEnglish() =>
            CourierNameplateNamesTheOldManAndRestoresTheHarborTitle("en", "Old Seran man", "LETTERS FROM HOME", "Eight.");
        [Test]
        public void CourierNameplateNamesTheOldManAndRestoresTheHarborTitleInChinese() =>
            CourierNameplateNamesTheOldManAndRestoresTheHarborTitle("zh", "瑟兰老头", "八封家书", "八封。");

        private void CourierNameplateNamesTheOldManAndRestoresTheHarborTitle(string language,
            string speaker, string place, string line)
        {
            var root = new GameObject("M05 letters nameplate " + language);
            M05SeranLettersView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                view = new M05SeranLettersView(root.transform, _ => { });
                RpgDialoguePager pager = view.Pager;
                Assert.That(pager.SpeakerPages, Is.True);
                Assert.That(pager.CurrentSpeaker, Is.Null, "The quay opens on narration.");
                Assert.That(view.Heading.text, Does.Contain(place));

                M04QiQueCupTests.TurnToSpeaker(pager, speaker);
                pager.RevealPage();
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                Assert.That(pager.PageText.text, Does.StartWith("\u201c").Or.StartWith("\""));
                Assert.That(pager.PageText.text, Does.Contain(line));
                RpgFrameCapture.CaptureStoryCanvas(view.Dialogue.GetComponentInParent<Canvas>(),
                    "m05-seran-letters-nameplate-" + language);

                // Turning him down opens on your own words (narration), so the
                // harbor title is back; his answer is under his name again.
                pager.FinishAll();
                view.LeaveButton.onClick.Invoke();
                Assert.That(view.SelectedDecision, Is.EqualTo(M05LetterDecision.LeaveForNextBoat));
                Assert.That(pager.CurrentSpeaker, Is.Null);
                Assert.That(view.Heading.text, Does.Contain(place), "Narration restores the harbor title.");
                M04QiQueCupTests.TurnToSpeaker(pager, speaker);
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedSeranLettersControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M05 Seran letters choice persistence");
            M05SeranLettersView view = null;
            string prevLang = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M05SeranLettersView(root.transform, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.TakeButton);
                AssertControlVisible(view.LeaveButton);

                // Choosing TakePacket resets paging to page 0 and unlocks ReadPacket + Continue.
                view.TakeButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.ReadPacketButton);
                AssertControlVisible(view.ContinueButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ReadPacketButton);
                AssertControlVisible(view.ContinueButton);
            }
            finally
            {
                view?.Dispose();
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
