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
