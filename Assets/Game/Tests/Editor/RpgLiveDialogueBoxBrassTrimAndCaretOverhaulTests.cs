using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveDialogueBoxBrassTrimAndCaretOverhaulTests
    {
        [Test]
        public void IsDialoguePanelCandidateMatchesDialoguePanelsAndSkipsButtons()
        {
            var panel = new GameObject("SoundwellDialoguePanel", typeof(RectTransform), typeof(Image));
            var btn = new GameObject("DialogueNextButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var hud = new GameObject("CompassHudPanel", typeof(RectTransform), typeof(Image));
            try
            {
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.IsDialoguePanelCandidate(panel), Is.True);
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.IsDialoguePanelCandidate(btn), Is.False);
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.IsDialoguePanelCandidate(hud), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(btn);
                Object.DestroyImmediate(hud);
            }
        }

        [Test]
        public void AttachDialogueOrnamentIsIdempotentNeverBlocksRaycastsAndBobsCaret()
        {
            var panel = new GameObject("NarrativeBoxPanel", typeof(RectTransform), typeof(Image));
            try
            {
                var panelRect = panel.GetComponent<RectTransform>();
                panelRect.sizeDelta = new Vector2(640f, 160f);

                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.AttachDialogueOrnament(panelRect), Is.True);
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.AttachDialogueOrnament(panelRect), Is.False);

                Transform trimTf = panelRect.Find(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.TrimObjectName);
                Assert.That(trimTf, Is.Not.Null);
                Transform caretTf = trimTf.Find(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.CaretObjectName);
                Assert.That(caretTf, Is.Not.Null);

                // All decorative graphics must keep raycastTarget=false and Point filtering.
                foreach (Image img in trimTf.GetComponentsInChildren<Image>(true))
                {
                    Assert.That(img.raycastTarget, Is.False);
                    Assert.That(img.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                // Parent RectTransform size must stay completely untouched.
                Assert.That(panelRect.sizeDelta, Is.EqualTo(new Vector2(640f, 160f)));

                var bobber = caretTf.GetComponent<RpgLiveDialogueAdvanceCaretBobber>();
                var caretRect = caretTf.GetComponent<RectTransform>();
                float startY = caretRect.anchoredPosition.y;
                bobber.StepBob(Mathf.PI * 0.5f / 5.2f);
                Assert.That(Mathf.Abs(caretRect.anchoredPosition.y - startY), Is.GreaterThanOrEqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(panel);
                RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ScannerNeverNestsGeneratedTrimOrCaretIntoAnotherDialoguePanel()
        {
            var panel = new GameObject("SoundwellDialoguePanel", typeof(RectTransform), typeof(Image));
            try
            {
                var panelRect = panel.GetComponent<RectTransform>();
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.IsDialoguePanelCandidate(panel), Is.True);
                Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.AttachDialogueOrnament(panelRect), Is.True);

                var trim = panelRect.Find(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.TrimObjectName);
                Assert.That(trim, Is.Not.Null);
                var caret = trim.Find(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.CaretObjectName);
                Assert.That(caret, Is.Not.Null);
                var nestedImage = new GameObject("DialogueChildDecoration", typeof(RectTransform), typeof(Image));
                nestedImage.transform.SetParent(caret, false);
                int originalImageCount = panel.GetComponentsInChildren<Image>(true).Length;

                foreach (var owned in new[] { trim, caret, nestedImage.transform })
                {
                    Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.IsDialoguePanelCandidate(owned.gameObject),
                        Is.False, owned.name);
                    Assert.That(RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.AttachDialogueOrnament((RectTransform)owned),
                        Is.False, owned.name);
                }

                Assert.That(panel.GetComponentsInChildren<Image>(true).Length, Is.EqualTo(originalImageCount));
            }
            finally
            {
                Object.DestroyImmediate(panel);
                RpgLiveDialogueBoxBrassTrimAndCaretOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateSteppedBobOffsetYStaysWithinTwoPixelBounds()
        {
            for (float t = 0f; t <= 3f; t += 0.25f)
            {
                float y = RpgLiveDialogueAdvanceCaretBobber.EvaluateSteppedBobOffsetY(t);
                Assert.That(y, Is.GreaterThanOrEqualTo(-2f).And.LessThanOrEqualTo(2f));
            }
        }
    }
}
