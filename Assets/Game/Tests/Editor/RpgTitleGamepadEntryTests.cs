using System.Collections;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Title gamepad regression: Pad A on the Bootstrap title must neither
    /// enter the developer trial nor change the code-selected formation.
    /// </summary>
    public sealed class RpgTitleGamepadEntryTests
    {
        [UnityTest]
        public IEnumerator GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation()
        {
            bool hadPreference = PlayerPrefs.HasKey(OrkPartyBridge.FixedFormationPreferenceKey);
            int previousPreference = PlayerPrefs.GetInt(OrkPartyBridge.FixedFormationPreferenceKey, 0);
            InputTestFixture input = null;
            bool inputReady = false;
            Gamepad gamepad = null;
            try
            {
                // The formation preference is a code-level developer setting.
                // A Pad A press is both UI Submit and the Entry/Interact input;
                // on the title it must never enter the trial or flip the mode.
                OrkPartyBridge.SetPreferredFixedFormation(false);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                yield return new EnterPlayMode(expectDomainReload: true);

                // Bootstrap initializes the production InputActions in Awake.
                // Isolate the test input runtime first so queued Pad A state is
                // deterministically delivered to both UGUI Submit and gameplay.
                input = new InputTestFixture();
                input.Setup();
                inputReady = true;
                gamepad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitForFrameworkInitialization();
                // Let the live Entry owner reconcile any EventSystem that ORK
                // creates after the scene component Awake methods have run.
                yield return null;

                var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance, Is.Not.Null);
                var events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                Assert.That(events.GetComponent<InputSystemUIInputModule>(), Is.Not.Null,
                    "Entry must use the project-owned New Input System UGUI module after ORK initializes.");
                Assert.That(events.sendNavigationEvents, Is.True,
                    "Visible Entry must accept UGUI navigation and Submit.");
                // The title has no formation toggle and no trial shortcut.
                Assert.That(entrance.GetComponentsInChildren<Button>(true).Any(item =>
                    item.gameObject.name == "EchoWell formation toggle" ||
                    item.gameObject.name == "Enter EchoWell button"), Is.False,
                    "The title must offer neither the formation A/B toggle nor the trial.");

                // Fixed formation stays settable in code for developer runs.
                OrkPartyBridge.SetPreferredFixedFormation(true);
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.True,
                    "Code must still be able to choose the fixed formation.");
                Assert.That(entrance.SceneLoadRequested, Is.False,
                    "Choosing a formation must not commit a trial entry.");

                // Pad A with no focused button is only Entry/Interact. It used
                // to load the trial from the title; it must now do nothing.
                events.SetSelectedGameObject(null);
                input.Press(gamepad.buttonSouth);
                float deadline = Time.realtimeSinceStartup + 0.5f;
                while (Time.realtimeSinceStartup < deadline)
                    yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(entrance.SceneLoadRequested, Is.False,
                    "Pad A on the title must not enter the trial.");
                Assert.That(RpgDevTrialEntry.RoleEncounterRequested, Is.False);
                Assert.That(SceneManager.GetActiveScene().name,
                    Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.True,
                    "Pad A must not change the code-selected formation.");

                OrkPartyBridge.SetPreferredFixedFormation(false);
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.False,
                    "Code must still be able to restore the mobile-step preference.");
                Assert.That(SceneManager.GetActiveScene().name,
                    Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
                Assert.That(entrance.SceneLoadRequested, Is.False);
            }
            finally
            {
                if (inputReady && input != null)
                    input.TearDown();
                if (hadPreference)
                    PlayerPrefs.SetInt(OrkPartyBridge.FixedFormationPreferenceKey, previousPreference);
                else
                    PlayerPrefs.DeleteKey(OrkPartyBridge.FixedFormationPreferenceKey);
                PlayerPrefs.Save();
            }
        }

        private static IEnumerator WaitForFrameworkInitialization()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;

            Assert.That(Maki.Initialized, Is.True, "Makinom did not finish loading the saved project.");
            Assert.That(ORK.Initialized, Is.True, "ORK did not initialize from the saved Bootstrap scene.");
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
