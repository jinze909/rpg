using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M00HanQiaoMeetingViewTests
    {
        private GameObject root;
        private M00HanQiaoMeetingView view;
        private string priorLanguage;

        [SetUp]
        public void SetUp()
        {
            priorLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M00 Han Qiao meeting view test");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(priorLanguage);
        }

        [Test]
        public void StageIconTracksMeetingStagesAndHidesOnCompletion()
        {
            RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
            Assert.That(manifest, Is.Not.Null);

            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => { });
            AssertStageIcon(view.StageIcon, manifest.M02HarborOfficialSeal);

            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount));
            AssertStageIcon(view.StageIcon, manifest.M02BridgeKeeperOpenLedger);

            view.ContinueButton.onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingNextStepChoice));
            AssertStageIcon(view.StageIcon, manifest.M02OverwrittenBattleReport);

            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));
            AssertStageIcon(view.StageIcon, manifest.M02BridgeKeeperOpenLedger);

            view.ContinueButton.onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Complete));
            Assert.That(view.StageIcon.sprite, Is.Null);
            Assert.That(view.StageIcon.enabled, Is.False);
            Assert.That(view.StageIcon.gameObject.activeSelf, Is.False);
        }

        private static void AssertStageIcon(Image icon, Sprite expected)
        {
            Assert.That(icon, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(icon.sprite, Is.EqualTo(expected));
            Assert.That(icon.preserveAspect, Is.True);
            Assert.That(icon.raycastTarget, Is.False);
            Assert.That(icon.enabled, Is.True);
            Assert.That(icon.gameObject.activeSelf, Is.True);
            Assert.That(icon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(icon.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
        }

        [Test]
        public void QuestionsCountShenLiAndLedgerClosingFollowTheAuthoredStages()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            int completed = 0;
            view = new M00HanQiaoMeetingView(root.transform, sequence, _ => completed++);

            Assert.That(view.CurrentBeat.Choices, Has.Length.EqualTo(3));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount));
            Assert.That(view.DialogueText.text, Does.Contain("Forty-one"));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

            view.ContinueButton.onClick.Invoke();
            Assert.That(sequence.AskedAboutShenLi, Is.True);
            Assert.That(view.CurrentBeat.Choices, Has.Length.EqualTo(2));
            Assert.That(view.DialogueText.text, Does.Contain("among those forty-one"));

            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.NextStepChoice,
                Is.EqualTo(M00HanQiaoNextStepChoice.AskAboutTheBrokenBridge));
            Assert.That(view.DialogueText.text, Does.Contain("ledger"));
            view.ContinueButton.onClick.Invoke();
            Assert.That(sequence.IsComplete, Is.True);
            Assert.That(completed, Is.EqualTo(1));
            view.ContinueButton.onClick.Invoke();
            Assert.That(completed, Is.EqualTo(1));
        }

        [Test]
        public void SwitchingLanguagesPreservesStageAndUpdatesVisibleChoices()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, null);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.HeadingText.text, Is.EqualTo("石碑后的小屋"));
            Assert.That(view.GetChoiceButton(2).GetComponentInChildren<Text>(true).text,
                Is.EqualTo("沈砾呢？"));
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));

            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.DialogueText.text, Does.Contain("四十一个"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(view.DialogueText.text, Does.Contain("Forty-one"));
            Assert.That(sequence.OpeningChoice,
                Is.EqualTo(M00HanQiaoOpeningChoice.QuestionTheReport));
        }

        [Test]
        public void DestroyedViewCannotReceiveStaleLocaleChanges()
        {
            view = new M00HanQiaoMeetingView(root.transform, Begun(), null);
            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.DoesNotThrow(() =>
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            view.Dispose();
            Assert.DoesNotThrow(() =>
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
        }

        [Test]
        public void DestroyedMeetingCanvasIgnoresLayoutAndLocaleWithoutAdvancingStory()
        {
            // Validate both callback orders after the scene owner destroys
            // the meeting canvas before calling Dispose.
            foreach (bool layoutFirst in new[] { true, false })
            {
                var scene = new GameObject("Destroyed Han Qiao meeting scene");
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    var sequence = Begun();
                    int saved = 0;
                    int ransomCue = 0;
                    view = new M00HanQiaoMeetingView(scene.transform, sequence,
                        _ => saved++, () => ransomCue++);
                    Assert.That(sequence.Stage,
                        Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));

                    UnityEngine.Object.DestroyImmediate(scene);
                    scene = null;

                    if (layoutFirst)
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(
                        RpgUiLocalization.Chinese));
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(32f / 9f));
                    Assert.DoesNotThrow(() => view.Refresh());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(
                        RpgUiLocalization.English));
                    Assert.That(sequence.Stage,
                        Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));
                    Assert.That(sequence.OpeningChoice, Is.Null);
                    Assert.That(saved, Is.Zero);
                    Assert.That(ransomCue, Is.Zero);
                }
                finally
                {
                    view?.Dispose();
                    if (scene != null)
                        UnityEngine.Object.DestroyImmediate(scene);
                }
            }
        }

        [Test]
        public void PortraitAndUltrawideKeepOneSharedMeetingState()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, null);
            view.LayoutForViewportAspect(9f / 16f);
            float portrait = view.DialogueText.rectTransform.parent.localScale.x;
            view.LayoutForViewportAspect(5f);
            float ultrawide = view.DialogueText.rectTransform.parent.localScale.x;
            Assert.That(portrait, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.That(ultrawide, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));
        }

        [Test]
        public void EnglishPhoneMeetingPrimaryControlsClearTextAndRestoreDesktop() =>
            AssertPhoneMeetingPrimaryControls(RpgUiLocalization.English);

        [Test]
        public void ChinesePhoneMeetingPrimaryControlsClearTextAndRestoreDesktop() =>
            AssertPhoneMeetingPrimaryControls(RpgUiLocalization.Chinese);

        private void AssertPhoneMeetingPrimaryControls(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            var sequence = Begun();
            view = new M00HanQiaoMeetingView(root.transform, sequence, null);
            view.LayoutForViewportAspect(16f / 9f);
            RectTransform forward = (RectTransform)view.ContinueButton.transform;
            RectTransform next = (RectTransform)view.Pager.NextButton.transform;
            Vector2 wideForward = forward.sizeDelta;
            Vector2 wideNext = next.sizeDelta;
            Vector2 wideBody = view.Pager.PageText.rectTransform.sizeDelta;

            view.LayoutForViewportAspect(320f / 800f);
            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            float scale = Mathf.Min(320f / scaler.referenceResolution.x, 800f / scaler.referenceResolution.y);
            Assert.That(forward.rect.height * scale, Is.GreaterThanOrEqualTo(44f));
            Assert.That(next.rect.height * scale, Is.GreaterThanOrEqualTo(44f));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(view.Pager.PageText.rectTransform.sizeDelta.y,
                Is.LessThan(view.DialogueText.rectTransform.sizeDelta.y - 12f),
                "The text edge must clear the top of the pager target.");

            view.Pager.FinishAll();
            view.GetChoiceButton(0).onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount));
            Assert.That(view.ContinueButton.gameObject.activeInHierarchy, Is.True);

            // Stress the real pager with repeated encounter text to guarantee a page break
            // in both languages without altering the stage or publication copy.
            string authoredLine = view.DialogueText.text;
            for (int repeat = 0; repeat < 8; repeat++)
                view.DialogueText.text += "\n\n" + authoredLine;
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            int pageTurns = 0;
            view.Pager.PageTurned += () => pageTurns++;
            CaptureMeetingControl(canvas, view.Pager.NextButton, "next-stress", language);
            Assert.That(pageTurns, Is.EqualTo(1));
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount),
                "A tap in the enlarged pager area must not advance the story.");

            view.Refresh();
            view.Pager.FinishAll();
            CaptureMeetingControl(canvas, view.ContinueButton, "continue", language);
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingNextStepChoice));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(forward.sizeDelta, Is.EqualTo(wideForward));
            Assert.That(next.sizeDelta, Is.EqualTo(wideNext));
            Assert.That(view.Pager.PageText.rectTransform.sizeDelta, Is.EqualTo(wideBody));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
        }

        private static void CaptureMeetingControl(Canvas canvas, Button button, string state, string language)
        {
            const int width = 320, height = 800;
            var cameraObject = new GameObject("M00 phone evidence camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            var scaler = canvas.GetComponent<CanvasScaler>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance, oldScale = canvas.scaleFactor;
            bool oldEnabled = scaler.enabled;
            RenderTexture oldActive = RenderTexture.active;
            GameObject temporaryEvents = null;
            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();

                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector3 lower = camera.WorldToScreenPoint(corners[0]);
                Vector3 upper = camera.WorldToScreenPoint(corners[2]);
                Assert.That(upper.y - lower.y, Is.GreaterThanOrEqualTo(44f));
                Assert.That(lower.x, Is.GreaterThanOrEqualTo(0f));
                Assert.That(lower.y, Is.GreaterThanOrEqualTo(0f));
                Assert.That(upper.x, Is.LessThanOrEqualTo(width));
                Assert.That(upper.y, Is.LessThanOrEqualTo(height));

                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                int visible = 0;
                foreach (Color32 pixel in frame.GetPixels32())
                    if (pixel.r > 24 || pixel.g > 24 || pixel.b > 24)
                        visible++;
                Assert.That(visible, Is.GreaterThan(16000));
                byte[] png = frame.EncodeToPNG();
                Assert.That(png.Length, Is.GreaterThan(2000));
                const string folder = "artifacts/p0/story";
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,
                    "m00-han-qiao-" + state + "-320x800-" + language + ".png"), png);

                EventSystem events = EventSystem.current;
                if (events == null)
                {
                    temporaryEvents = new GameObject("Meeting evidence event system", typeof(EventSystem));
                    events = temporaryEvents.GetComponent<EventSystem>();
                }
                var click = new PointerEventData(events)
                {
                    // Four pixels from the new bottom, beyond the old button in both states.
                    position = new Vector2((lower.x + upper.x) * 0.5f, lower.y + 4f),
                    button = PointerEventData.InputButton.Left
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                canvas.GetComponent<GraphicRaycaster>().Raycast(click, hits);
                Assert.That(hits.Count, Is.GreaterThan(0));
                GameObject topHit = hits[0].gameObject;
                Assert.That(topHit == button.gameObject || topHit.transform.IsChildOf(button.transform), Is.True,
                    "The newly exposed lower edge must hit its own control, not the background or a choice.");
                Assert.That(ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldEnabled;
                RenderTexture.active = oldActive;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                if (temporaryEvents != null)
                    UnityEngine.Object.DestroyImmediate(temporaryEvents);
            }
        }

        [Test]
        public void CannotConstructBeforeTheMeetingBegins()
        {
            Assert.Throws<InvalidOperationException>(() =>
                new M00HanQiaoMeetingView(root.transform,
                    new M00HanQiaoMeetingSequence(), null));
        }

        [Test]
        public void HostFailureOnClosingRollsBackSoPlayerCanRetryAndFinish()
        {
            M00HanQiaoMeetingSequence sequence = Begun();
            int attempts = 0;
            int completed = 0;
            bool failOnce = true;

            view = new M00HanQiaoMeetingView(root.transform, sequence, finished =>
            {
                attempts++;
                Assert.That(finished.IsComplete, Is.True);
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
                view.ContinueButton.onClick.Invoke();
                if (failOnce)
                {
                    failOnce = false;
                    throw new InvalidOperationException("save failed");
                }

                completed++;
            });

            view.GetChoiceButton(2).onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));

            Assert.Throws<InvalidOperationException>(() =>
                view.ContinueButton.onClick.Invoke());
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(completed, Is.EqualTo(0));
            Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));
            Assert.That(sequence.IsComplete, Is.False);
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

            view.ContinueButton.onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(sequence.IsComplete, Is.True);
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);

            view.ContinueButton.onClick.Invoke();
            Assert.That(completed, Is.EqualTo(1));
        }

        private static M00HanQiaoMeetingSequence Begun()
        {
            var sequence = new M00HanQiaoMeetingSequence();
            sequence.Begin();
            return sequence;
        }
    }
}
