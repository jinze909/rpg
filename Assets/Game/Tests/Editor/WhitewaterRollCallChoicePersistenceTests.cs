using System.Collections;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterRollCallChoicePersistenceTests
    {
        [UnityTest]
        public IEnumerator FinishedRollCallChoicesViaContinuePersistAcrossPortraitAndLocaleSwitches()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            float originalTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Gamepad>();
                stage = new GameObject("S00 roll call choice persistence")
                    .AddComponent<WhitewaterPrelude>();
                stage.Begin(() => RpgInputAdapter.SetEntryContext());
                yield return null;

                Assert.That(stage.Pager, Is.Not.Null);
                AssertShortPortraitNextControl(stage, RpgUiLocalization.Chinese, "zh");
                AssertShortPortraitNextControl(stage, RpgUiLocalization.English, "en");
                int pageBefore = stage.Pager.PageIndex;
                stage.Pager.NextButton.onClick.Invoke();
                Assert.That(stage.Pager.PageIndex, Is.EqualTo(pageBefore + 1));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                stage.LayoutForAspect(16f / 9f);
                yield return null;

                int guard = 0;
                while (stage.Pager.IsReading && guard++ < 64)
                    stage.Pager.Continue();
                Assert.That(stage.Pager.IsReading, Is.False);
                Assert.That(stage.Pager.HasMorePages, Is.False);
                stage.Pager.RevealPage();
                yield return null;

                Button firstChoice = FindButton(stage, "S00 choice 0");
                AssertChoiceVisible(firstChoice, "s00.rollcall.choice.here", RpgUiLocalization.English);

                // Narrow portrait reflow + Chinese locale switch must keep finished roll-call choices open.
                stage.LayoutForAspect(320f / 800f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;
                Assert.That(stage.Pager.IsReading, Is.False,
                    "Switching to portrait Chinese after finishing roll call must not re-hide choices.");
                Assert.That(stage.Pager.HasMorePages, Is.False);
                AssertChoiceVisible(firstChoice, "s00.rollcall.choice.here", RpgUiLocalization.Chinese);

                // Returning to landscape English must also keep choices open and localized.
                stage.LayoutForAspect(16f / 9f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return null;
                Assert.That(stage.Pager.IsReading, Is.False,
                    "Returning to landscape English must keep finished roll-call choices open.");
                Assert.That(stage.Pager.HasMorePages, Is.False);
                AssertChoiceVisible(firstChoice, "s00.rollcall.choice.here", RpgUiLocalization.English);
                stage.LayoutForAspect(0f);
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                RpgDialoguePager.CharactersPerSecond = originalTyping;
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        private static void AssertShortPortraitNextControl(WhitewaterPrelude stage, string language, string suffix)
        {
            RpgUiLocalization.SetLanguage(language);
            stage.LayoutForAspect(320f / 568f);
            stage.Pager.RevealPage();
            Canvas.ForceUpdateCanvases();

            Assert.That(stage.Pager.HasMorePages, Is.True, suffix);
            Assert.That(stage.Pager.NextButton.gameObject.activeInHierarchy, Is.True, suffix);

            var nextRect = (RectTransform)stage.Pager.NextButton.transform;
            Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)), suffix);
            Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(146f / 180f, 113f / 132f)), suffix);
            Text nextLabel = stage.Pager.NextButton.GetComponentInChildren<Text>(true);
            Assert.That(nextLabel, Is.Not.Null, suffix);
            Assert.That(nextLabel.fontSize, Is.EqualTo(WhitewaterPrelude.NarrowPortraitTextSize), suffix);

            var canvas = (RectTransform)stage.transform.Find("S00 Whitewater playable canvas");
            Assert.That(canvas, Is.Not.Null, suffix);
            var boxRect = (RectTransform)canvas.Find("S00 dialogue box");
            Assert.That(boxRect, Is.Not.Null, suffix);
            Rect nextBounds = LocalRect(canvas, nextRect);
            Rect pageBounds = LocalRect(canvas, stage.Pager.PageText.rectTransform);
            Rect boxBounds = LocalRect(canvas, boxRect);
            WhitewaterPrelude.NarrowPortraitStage phone = WhitewaterPrelude.NarrowPortraitLayout(320f / 568f);

            Assert.That(nextBounds.yMax, Is.LessThan(pageBounds.yMin),
                "Short-portrait NextButton must stay below revealed body text: " + suffix);
            Assert.That(nextBounds.yMin, Is.GreaterThan(phone.Instructions.yMax),
                "Short-portrait NextButton must stay clear above the control hint: " + suffix);
            Assert.That(nextBounds.xMin, Is.GreaterThanOrEqualTo(boxBounds.xMin - 0.5f), suffix);
            Assert.That(nextBounds.xMax, Is.LessThanOrEqualTo(boxBounds.xMax + 0.5f), suffix);
            Assert.That(nextBounds.yMin, Is.GreaterThanOrEqualTo(boxBounds.yMin - 0.5f), suffix);

            RpgFrameCapture.CaptureWhitewaterAt(stage, "s00-short-portrait-next-" + suffix, 960, 1704);

            stage.LayoutForAspect(320f / 800f);
            Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(150f, 40f)), suffix);
            Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(116f / 150f, 0.5f)), suffix);

            stage.LayoutForAspect(16f / 9f);
            Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)), suffix);
            Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), suffix);
            stage.LayoutForAspect(320f / 568f);
        }

        private static Rect LocalRect(RectTransform canvas, RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 local = canvas.InverseTransformPoint(corners[i]);
                if (local.x < minX) minX = local.x;
                if (local.x > maxX) maxX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.y > maxY) maxY = local.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Button FindButton(WhitewaterPrelude stage, string objectName)
        {
            Button button = stage.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(candidate => candidate.name == objectName);
            Assert.That(button, Is.Not.Null, "Expected button " + objectName);
            return button;
        }

        private static void AssertChoiceVisible(Button button, string key, string language)
        {
            Assert.That(button.gameObject.activeInHierarchy, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f).Within(0.001f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
            Text label = button.GetComponentInChildren<Text>(true);
            Assert.That(label, Is.Not.Null);
            Assert.That(label.text, Is.EqualTo(RpgUiLocalization.Get(key, language)));
        }
    }
}
