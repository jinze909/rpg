using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M15FinalRollCallViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void AssertAndCaptureRollCallFooter(M15FinalRollCallView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var panel = new Vector3[4];
            var firstRow = new Vector3[4];
            var secondRow = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(84f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            ((RectTransform)view.AddReturnedAliveSteleButton.transform).GetWorldCorners(firstRow);
            ((RectTransform)view.LeaveBlankSteleButton.transform).GetWorldCorners(secondRow);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y));
            Assert.That(next[0].y, Is.GreaterThan(firstRow[1].y));
            Assert.That(firstRow[0].y, Is.GreaterThan(secondRow[1].y));
            Assert.That(secondRow[0].y, Is.GreaterThan(panel[0].y));
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void FullRollCallFlowCarvesConsentedNamesAndSettlesPensionOnce()
        {
            var root = new GameObject("M15 view public carve");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: false, consentedVerifiedNamesCount: 4);
                int saves = 0;
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    saves++;
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                Assert.That(view.Body.text, Does.Contain("七十二"));
                view.HanQiaoReaderButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));

                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(view.CarveNamesSteleButton.interactable, Is.True);
                AssertAndCaptureRollCallFooter(view, "m15-stele-footer-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertAndCaptureRollCallFooter(view, "m15-stele-footer-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                view.CarveNamesSteleButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.Value.Reader, Is.EqualTo(M15RollCallReader.HanQiao));
                Assert.That(saved.Value.PensionClosure, Is.EqualTo(M15PensionClosure.StoppedAndReconciled));
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.CarveConsentedVerifiedNames));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator ReadSteleChoicesStayImmediatelyAvailableAfterLiveLanguageAndAspectSwitch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return VerifyLiveSteleReflow();
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyLiveSteleReflow()
        {
            var root = new GameObject("M15 live stele reflow");
            string language = RpgUiLocalization.Language;
            float speed = RpgDialoguePager.CharactersPerSecond;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                var session = new M15FinalRollCallSession(false, consentedVerifiedNamesCount: 4);
                int submitted = 0;
                view = new M15FinalRollCallView(root.transform, session, (_, __, ___) => submitted++);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                view.Pager.RevealPage();
                view.HanQiaoReaderButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.Pager.RevealPage();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                view.Pager.FinishAll();
                view.Pager.RevealPage();
                yield return null;
                Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f));
                Assert.That(view.Pager.IsReading, Is.False);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f),
                    "Already-read options must not briefly lose activation when reflowed.");
                var group = view.AddReturnedAliveSteleButton.GetComponent<CanvasGroup>();
                Assert.That(group.blocksRaycasts && group.interactable, Is.True);
                Assert.That(submitted, Is.Zero);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m15-live-stele-reflow-320x568-zh", 320, 568);
                view.AddReturnedAliveSteleButton.onClick.Invoke();
                Assert.That(submitted, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = speed;
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.Destroy(root);
            }
        }

        [Test]
        public void EnglishShortPortraitNextControlReaches44Px() =>
            CheckShortPortraitNextControl(RpgUiLocalization.English, "en");

        [Test]
        public void ChineseShortPortraitNextControlReaches44Px() =>
            CheckShortPortraitNextControl(RpgUiLocalization.Chinese, "zh");

        private static void CheckShortPortraitNextControl(string language, string captureLanguage)
        {
            var root = new GameObject("M15 short portrait next control");
            string oldLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: false, consentedVerifiedNamesCount: 4);
                int submits = 0;
                view = new M15FinalRollCallView(root.transform, session, (_, __, ___) => submits++);
                view.Pager.FinishAll();
                view.HanQiaoReaderButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));

                view.LayoutForViewportAspect(320f / 568f);
                view.Pager.RevealPage();
                Canvas.ForceUpdateCanvases();

                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.Body.rectTransform.rect.height, Is.EqualTo(320f));

                var next = (RectTransform)view.Pager.NextButton.transform;
                Text nextLabel = next.GetComponentInChildren<Text>(true);
                Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                Assert.That(next.pivot, Is.EqualTo(new Vector2(0.75f, 0.88f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));

                Bounds LocalBounds(RectTransform rect) =>
                    RectTransformUtility.CalculateRelativeRectTransformBounds(view.Panel, rect);
                Vector3 LocalCorner(RectTransform rect, int index)
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    return view.Panel.InverseTransformPoint(corners[index]);
                }

                Bounds nextBounds = LocalBounds(next);
                Assert.That(LocalCorner(view.Pager.PageText.rectTransform, 0).y,
                    Is.GreaterThan(LocalCorner(next, 1).y),
                    "Short-portrait NextButton must stay below revealed body text.");
                Assert.That(view.Panel.rect.Contains(nextBounds.min, true) &&
                    view.Panel.rect.Contains(nextBounds.max, true), Is.True,
                    "Short-portrait NextButton must stay inside the panel.");
                AssertRevealedSteleBodyFits(view.Pager.PageText);

                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m15-stele-320x568-next-" + captureLanguage, 320, 568);

                int originalPage = view.Pager.PageIndex;
                ClickNarrowSteleControl(canvas, new[] { view.Pager.NextButton },
                    view.Pager.NextButton, 43.9f, 320, 568);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(originalPage + 1));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(submits, Is.Zero);

                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(next.pivot, Is.EqualTo(new Vector2(0.75f, 0.78f)));

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(oldLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishNarrowSteleChoicesKeepTargetsAndNextSeparate() =>
            CheckNarrowSteleChoices(RpgUiLocalization.English, "en");

        [Test]
        public void ChineseNarrowSteleChoicesKeepTargetsAndNextSeparate() =>
            CheckNarrowSteleChoices(RpgUiLocalization.Chinese, "zh");

        private static void CheckNarrowSteleChoices(string language, string captureLanguage)
        {
            var root = new GameObject("M15 narrow stele choices");
            string oldLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: false, consentedVerifiedNamesCount: 4);
                var values = new Dictionary<string, int>();
                int submits = 0;
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, inscription) =>
                {
                    submits++;
                    Assert.That(inscription, Is.EqualTo(M15SteleInscription.AddReturnedAliveLine));
                    Assert.That(session.TryCompleteRollCall(reader, identity, inscription, Reader(values),
                        (key, value) => values[key] = value), Is.True);
                });
                AssertStelePortraitThresholdKeepsReadingBudget(view);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.rect.height, Is.EqualTo(850f));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(((RectTransform)view.ProtagonistReaderButton.transform).rect.height, Is.EqualTo(84f));
                Assert.That(view.ProtagonistReaderButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                view.Pager.FinishAll();
                view.HanQiaoReaderButton.onClick.Invoke();
                AssertStelePortraitThresholdKeepsReadingBudget(view);
                Assert.That(view.Panel.rect.height, Is.EqualTo(850f));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                view.Pager.FinishAll();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                var buttons = new[] { view.KeepOriginalSteleButton, view.AddReturnedAliveSteleButton,
                    view.CarveNamesSteleButton, view.LeaveBlankSteleButton };
                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
                Canvas.ForceUpdateCanvases();
                Bounds LocalBounds(RectTransform rect) =>
                    RectTransformUtility.CalculateRelativeRectTransformBounds(view.Panel, rect);
                Vector3 LocalCorner(RectTransform rect, int index)
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    return view.Panel.InverseTransformPoint(corners[index]);
                }

                var previousButton = System.Array.Find(view.Panel.GetComponentsInChildren<Button>(true),
                    candidate => candidate.name == "M15 previous choice");
                Assert.That(previousButton, Is.Not.Null);
                Assert.That(previousButton.interactable && previousButton.gameObject.activeInHierarchy, Is.True);
                Text previousLabel = previousButton.GetComponentInChildren<Text>(true);
                Assert.That(previousLabel.fontSize, Is.EqualTo(30));
                Assert.That(previousLabel.resizeTextForBestFit, Is.False);
                Bounds previousBounds = LocalBounds((RectTransform)previousButton.transform);
                Assert.That(previousBounds.min.x, Is.GreaterThan(LocalBounds(view.Heading.rectTransform).max.x));
                Assert.That(view.Panel.rect.Contains(previousBounds.min, true), Is.True);
                Assert.That(view.Panel.rect.Contains(previousBounds.max, true), Is.True);
                var previousSettings = previousLabel.GetGenerationSettings(previousLabel.rectTransform.rect.size);
                previousSettings.scaleFactor = 1f;
                previousSettings.horizontalOverflow = HorizontalWrapMode.Overflow;
                previousSettings.verticalOverflow = VerticalWrapMode.Overflow;
                var previousGenerator = new TextGenerator();
                Assert.That(previousGenerator.GetPreferredWidth(previousLabel.text, previousSettings),
                    Is.LessThanOrEqualTo(previousLabel.rectTransform.rect.width + 0.5f));
                Assert.That(previousGenerator.GetPreferredHeight(previousLabel.text, previousSettings),
                    Is.LessThanOrEqualTo(previousLabel.rectTransform.rect.height + 0.5f));

                var next = (RectTransform)view.Pager.NextButton.transform;
                Text nextLabel = next.GetComponentInChildren<Text>(true);
                Assert.That(next.rect.size, Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(nextLabel.raycastTarget, Is.False);
                Assert.That(view.Body.rectTransform.rect.height, Is.EqualTo(320f),
                    "The enlarged tap target must not cost a line of portrait story text.");
                Assert.That(nextLabel.rectTransform.rect.size, Is.EqualTo(new Vector2(132f, 74f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(nextLabel.text, Does.Match(@"^▼ \d+/\d+$"));
                var nextSettings = nextLabel.GetGenerationSettings(nextLabel.rectTransform.rect.size);
                nextSettings.resizeTextForBestFit = false;
                nextSettings.fontSize = 30;
                nextSettings.scaleFactor = 1f;
                nextSettings.horizontalOverflow = HorizontalWrapMode.Overflow;
                nextSettings.verticalOverflow = VerticalWrapMode.Overflow;
                using (var nextTextGenerator = new TextGenerator())
                {
                    Assert.That(nextTextGenerator.GetPreferredWidth(nextLabel.text, nextSettings),
                        Is.LessThanOrEqualTo(nextLabel.rectTransform.rect.width + 0.5f));
                    Assert.That(nextTextGenerator.GetPreferredWidth("▼ 12/12", nextSettings),
                        Is.LessThanOrEqualTo(nextLabel.rectTransform.rect.width + 0.5f),
                        "Two-digit page counters must still fit.");
                    Assert.That(nextTextGenerator.GetPreferredHeight(nextLabel.text, nextSettings),
                        Is.LessThanOrEqualTo(nextLabel.rectTransform.rect.height + 0.5f));
                }
                Assert.That(submits, Is.Zero);
                var firstChoice = (RectTransform)buttons[0].transform;
                Assert.That(LocalCorner(view.Pager.PageText.rectTransform, 0).y,
                    Is.GreaterThan(LocalCorner(next, 1).y));
                Assert.That(LocalCorner(next, 0).y, Is.GreaterThan(LocalCorner(firstChoice, 1).y));
                Assert.That(LocalCorner(view.Pager.PageText.rectTransform, 0).y,
                    Is.GreaterThan(LocalCorner(nextLabel.rectTransform, 1).y));
                Assert.That(LocalCorner(nextLabel.rectTransform, 0).y, Is.GreaterThan(LocalCorner(firstChoice, 1).y));
                Bounds caption = LocalBounds(nextLabel.rectTransform);
                Bounds nextBounds = LocalBounds(next);
                Rect captionPaper = view.Panel.rect;
                Assert.That(captionPaper.Contains(nextBounds.min, true) &&
                    captionPaper.Contains(nextBounds.max, true), Is.True);
                Assert.That(captionPaper.Contains(caption.min, true) &&
                    captionPaper.Contains(caption.max, true), Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m15-stele-320x800-next-" + captureLanguage, 320, 800);
                int originalPage = view.Pager.PageIndex;
                int pageCount = view.Pager.PageCount;
                string originalBody = view.Pager.FullText;
                AssertRevealedSteleBodyFits(view.Pager.PageText);
                Button nextButton = view.Pager.NextButton;
                ClickNarrowSteleControl(canvas, new[] { nextButton }, nextButton, 24f);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(originalPage + 1));
                Assert.That(view.Pager.FullText, Is.EqualTo(originalBody));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(submits, Is.Zero, "Reading Next does not submit an inscription.");
                Assert.That(values, Is.Empty);
                // The compact footer must not trade a better target for clipped story text.
                // Use the real pager, not FinishAll, through to the last readable page.
                for (int page = originalPage + 1; page < pageCount; page++)
                {
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(page));
                    Assert.That(view.Pager.FullText, Is.EqualTo(originalBody));
                    view.Pager.RevealPage();
                    Canvas.ForceUpdateCanvases();
                    AssertRevealedSteleBodyFits(view.Pager.PageText);
                    Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                    Assert.That(submits, Is.Zero);
                    Assert.That(values, Is.Empty);
                    if (page == originalPage + 1)
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            "m15-stele-320x800-after-next-" + captureLanguage, 320, 800);
                    if (page + 1 < pageCount)
                    {
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        ClickNarrowSteleControl(canvas, new[] { nextButton }, nextButton, 24f);
                    }
                }
                Assert.That(view.Pager.HasMorePages, Is.False);
                Canvas.ForceUpdateCanvases();

                Rect paper = view.Panel.rect;
                var generator = new TextGenerator();
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button button = buttons[i];
                    Assert.That(button.gameObject.activeInHierarchy && button.IsInteractable(), Is.True);
                    RectTransform rect = (RectTransform)button.transform;
                    Bounds target = LocalBounds(rect);
                    Assert.That(rect.rect.height, Is.EqualTo(84f));
                    Assert.That(view.Panel.anchoredPosition.y + rect.anchoredPosition.y,
                        Is.EqualTo(362f - 96f * i), "Keep the prior choice screen positions.");
                    Assert.That(target.min.y - paper.yMin, Is.GreaterThanOrEqualTo(20f),
                        "A choice target must stay clear of the visible lower trim.");
                    Assert.That(paper.Contains(target.min, true) && paper.Contains(target.max, true), Is.True,
                        button.name + " stays inside the paper.");
                    for (int j = 0; j < i; j++)
                        Assert.That(target.Intersects(LocalBounds((RectTransform)buttons[j].transform)), Is.False);
                    Text label = button.GetComponentInChildren<Text>();
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.fontSize;
                    settings.scaleFactor = 1f;
                    Assert.That(label.fontSize, Is.EqualTo(28));
                    Assert.That(generator.GetPreferredHeight(label.text, settings),
                        Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m15-stele-320x800-choices-" + captureLanguage, 320, 800);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.rect.height, Is.EqualTo(256f));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(previousLabel.fontSize, Is.EqualTo(14));
                Assert.That(previousLabel.resizeTextForBestFit, Is.True);
                Assert.That(((RectTransform)previousButton.transform).rect.size, Is.EqualTo(new Vector2(230f, 30f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(next.rect.size, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                Assert.That(nextLabel.rectTransform.rect.size, Is.EqualTo(new Vector2(44f, 22f)));
                Assert.That(((RectTransform)buttons[0].transform).rect.height, Is.EqualTo(36f));
                Assert.That(view.Panel.localScale.x, Is.EqualTo(1f).Within(0.001f));
                // Expand preserves the authored root scale in both shapes.
                // Capture the restored legacy dimensions on the same 320×800 surface.
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m15-stele-320x800-legacy-layout-" + captureLanguage,
                    320, 800);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m15-stele-restored-landscape-" + captureLanguage);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.HasMorePages, Is.False,
                    "Changing viewport after the choice is revealed must not lose the reader's place.");
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(submits, Is.Zero);
                // The visible header control must receive the real portrait pointer,
                // restore the previous step, and keep draft changes out of the save.
                ClickNarrowSteleControl(canvas, new[] { previousButton }, previousButton, 18.5f);
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));
                Assert.That(submits, Is.Zero);
                Assert.That(values, Is.Empty, "Rethinking must not persist the draft identity or inscription.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m15-stele-320x800-after-rethink-" + captureLanguage, 320, 800);
                ClickNarrowSteleControl(canvas, new[] { view.PublicTrueNameButton },
                    view.PublicTrueNameButton, 27.9f);
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(submits, Is.Zero);
                Assert.That(values, Is.Empty);
                view.Pager.FinishAll();
                Canvas.ForceUpdateCanvases();
                Button carveChoice = buttons[2];
                CanvasGroup carveGroup = carveChoice.GetComponent<CanvasGroup>();
                Assert.That(carveChoice.gameObject.activeInHierarchy, Is.True,
                    "The consented-name option remains visible after rethinking.");
                Assert.That(carveChoice.IsInteractable(), Is.True,
                    "The consented-name option remains enabled after rethinking.");
                Assert.That(carveChoice.targetGraphic != null && carveChoice.targetGraphic.raycastTarget, Is.True,
                    "The consented-name option retains its raycastable target graphic.");
                Assert.That(carveGroup == null || (carveGroup.alpha > 0f && carveGroup.blocksRaycasts), Is.True,
                    "The dialogue pager must release held choices after the final page.");
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m15-stele-320x800-after-rethink-inscription-" + captureLanguage, 320, 800);
                ClickNarrowSteleControl(canvas, buttons, buttons[1], 27.9f);
                Assert.That(submits, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                AssertStelePortraitThresholdKeepsReadingBudget(view);
                Assert.That(view.Panel.rect.height, Is.EqualTo(850f),
                    "The completed ending page stays readable in portrait.");
                Assert.That(submits, Is.EqualTo(1), "Rotating the ending cannot re-submit.");
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(((RectTransform)view.CloseEndingButton.transform).rect.height, Is.EqualTo(84f));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(oldLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertStelePortraitThresholdKeepsReadingBudget(M15FinalRollCallView view)
        {
            string body = view.Pager.FullText;
            M15RollCallViewStep step = view.Step;
            var next = (RectTransform)view.Pager.NextButton.transform;
            view.LayoutForViewportAspect(0.60f);
            Assert.That(view.Panel.rect.height, Is.EqualTo(850f));
            Assert.That(view.Panel.anchoredPosition.y + view.Panel.rect.yMin, Is.EqualTo(10f));
            Assert.That(view.Body.rectTransform.rect.height, Is.EqualTo(320f));
            Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
            Assert.That(next.pivot, Is.EqualTo(new Vector2(0.75f, 0.88f)));

            view.LayoutForViewportAspect(0.6001f);
            Assert.That(view.Panel.rect.height, Is.EqualTo(256f));
            Assert.That(view.Panel.anchoredPosition.y + view.Panel.rect.yMin, Is.EqualTo(10f));
            Assert.That(view.Body.rectTransform.rect.height, Is.EqualTo(116f));
            Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));

            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.FullText, Is.EqualTo(body));
            Assert.That(view.Step, Is.EqualTo(step));
        }

        private static void AssertRevealedSteleBodyFits(Text pageText)
        {
            Assert.That(pageText.text, Is.Not.Empty);
            Rect rect = pageText.rectTransform.rect;
            var settings = pageText.GetGenerationSettings(rect.size);
            settings.resizeTextForBestFit = false;
            settings.fontSize = pageText.fontSize;
            settings.scaleFactor = 1f;
            // Measure as drawn: a page that hangs a closing mark carries its
            // own line breaks and is drawn without wrapping.
            settings.horizontalOverflow = pageText.horizontalOverflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var generator = new TextGenerator())
                Assert.That(generator.GetPreferredHeight(pageText.text, settings),
                    Is.GreaterThan(0f).And.LessThanOrEqualTo(rect.height + 0.5f),
                    "Every revealed portrait stele page fits its actual native text rectangle.");
        }

        private static void ClickNarrowSteleControl(Canvas canvas, Button[] choices, Button activate,
            float minHeight, int width = 320, int height = 800)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                activate.onClick.Invoke();
                return;
            }
            var cameraObject = new GameObject("M15 stele raycast camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                string lastHitSummary = "<not raycast yet>";
                GameObject Hit(Vector2 point)
                {
                    hits.Clear();
                    data.position = point;
                    raycaster.Raycast(data, hits);
                    var descriptions = new List<string>();
                    foreach (RaycastResult hit in hits)
                    {
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
                        descriptions.Add(hit.gameObject.name + " -> " +
                            (handler != null ? handler.name : "<no click handler>") +
                            " depth=" + hit.depth);
                    }
                    lastHitSummary = hits.Count == 0
                        ? "<no raycast hits>"
                        : string.Join(" | ", descriptions.ToArray());
                    return hits.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                }

                var corners = new Vector3[4];
                Vector2 chosen = default;
                foreach (Button choice in choices)
                {
                    ((RectTransform)choice.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    float midX = (low.x + high.x) * 0.5f;
                    Assert.That(high.y - low.y, Is.GreaterThanOrEqualTo(minHeight), choice.name);
                    Assert.That(low.x >= 0f && high.x <= width && low.y >= 0f && high.y <= height, Is.True);
                    Vector2 lowPoint = new Vector2(midX, low.y + 1f);
                    GameObject lowHit = Hit(lowPoint);
                    Assert.That(lowHit, Is.SameAs(choice.gameObject),
                        choice.name + " bottom-edge raycast at " + lowPoint + ": " + lastHitSummary);
                    Vector2 highPoint = new Vector2(midX, high.y - 1f);
                    GameObject highHit = Hit(highPoint);
                    Assert.That(highHit, Is.SameAs(choice.gameObject),
                        choice.name + " top-edge raycast at " + highPoint + ": " + lastHitSummary);
                    if (choice == activate)
                        chosen = (low + high) * 0.5f;
                }
                GameObject chosenHit = Hit(chosen);
                Assert.That(chosenHit, Is.SameAs(activate.gameObject),
                    activate.name + " center raycast at " + chosen + ": " + lastHitSummary);
                ExecuteEvents.Execute(activate.gameObject, data, ExecuteEvents.pointerClickHandler);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void SealedTruthWithZeroConsentedNamesDisablesCarvingAndAllowsPrivateResponse()
        {
            var root = new GameObject("M15 view sealed private");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallView view = null;
            try
            {
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: true, consentedVerifiedNamesCount: 0, xiaoqiCustomName: "陈安");
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                view.AuntJiangReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);
                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    // The public answer is shown in the square, but nothing is saved yet.
                    Assert.That(view.Body.text, Does.Contain("front of everyone"));
                    view.PreviousStepButton.onClick.Invoke();
                    Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));
                    view.PrivateCustodianButton.onClick.Invoke();
                    Assert.That(view.Body.text, Does.Contain("answer privately afterward"));
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m15-review-identity-before-inscription");
                }
                finally { RpgUiLocalization.SetLanguage(language); }
                Assert.That(view.CarveNamesSteleButton.interactable, Is.False);
                Assert.That(view.AddReturnedAliveSteleButton.interactable, Is.True);

                view.AddReturnedAliveSteleButton.onClick.Invoke();
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.Value.IdentityResponse, Is.EqualTo(M15FinalIdentityResponse.PrivateCustodianResponse));
                Assert.That(saved.Value.PensionClosure, Is.EqualTo(M15PensionClosure.UnchangedOrPrivate));
                Assert.That(saved.Value.XiaoqiCalledByNumberSeventyTwo, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSteleSaveRetainsInscriptionButtonsForCleanRetry()
        {
            var root = new GameObject("M15 view retry");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallView view = null;
            try
            {
                var session = new M15FinalRollCallSession(false, 2);
                int attempts = 0;
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted M15 write");
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                view.ProtagonistReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();

                Assert.Throws<InvalidOperationException>(() => view.KeepOriginalSteleButton.onClick.Invoke());
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(view.KeepOriginalSteleButton.interactable, Is.True);

                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M15 view locale");
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M15FinalRollCallSession(false, 1);
                view = new M15FinalRollCallView(root.transform, session, (_, __, ___) => { });
                Assert.That(view.Heading.text, Does.Contain("FINAL ROLL CALL"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("最后一次点名"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.ProtagonistReaderButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectReader));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
