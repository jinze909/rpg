using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    // Shared RpgUI StringTables, cached locale lookup, binding-aware hints
    // and the saved player language preference.
    public sealed class RpgUiLocalizationTests
    {
        [Test]
        public void SavedLocalizationTablesAreCachedWhileLiveLocaleChanges()
        {
            // HUD refreshes should reuse both shipped table instances.
            var flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Static;
            var owner = typeof(Rpg.Runtime.RpgUiLocalization);
            var enField = owner.GetField("englishTable", flags);
            var zhField = owner.GetField("chineseTable", flags);
            Assert.That(enField, Is.Not.Null);
            Assert.That(zhField, Is.Not.Null);
            string previous = Rpg.Runtime.RpgUiLocalization.Language;
            var en = Resources.Load<StringTable>("Localization/RpgUI-en");
            var zh = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(en, Is.Not.Null);
            Assert.That(zh, Is.Not.Null);
            try
            {
                Rpg.Runtime.RpgUiLocalization.SetLanguage(
                    Rpg.Runtime.RpgUiLocalization.English);
                for (int i = 0; i < 3; i++)
                    Assert.That(Rpg.Runtime.RpgUiLocalization.Get("entry.title"),
                        Is.EqualTo(en.GetEntry("entry.title").LocalizedValue));
                Rpg.Runtime.RpgUiLocalization.SetLanguage(
                    Rpg.Runtime.RpgUiLocalization.Chinese);
                for (int i = 0; i < 3; i++)
                    Assert.That(Rpg.Runtime.RpgUiLocalization.Get("entry.title"),
                        Is.EqualTo(zh.GetEntry("entry.title").LocalizedValue));
                Assert.That(enField.GetValue(null), Is.SameAs(en));
                Assert.That(zhField.GetValue(null), Is.SameAs(zh));
            }
            finally
            {
                Rpg.Runtime.RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void EveryPlayableEchoWellLabelAndRewardHasMatchingEnAndChineseCopy()
        {
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            var chinese = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(english, Is.Not.Null);
            Assert.That(chinese, Is.Not.Null);
            Assert.That(english.SharedData, Is.Not.Null);
            Assert.That(chinese.SharedData, Is.SameAs(english.SharedData),
                "Both locales must use the one saved EchoWell key registry.");

            var glyphs = new System.Collections.Generic.HashSet<char>();
            int verified = 0;
            foreach (var shared in english.SharedData.Entries)
            {
                string key = shared.Key;
                // The deliberately English-only diagnostic fallback is not a
                // game-facing action, rescue clue or localized player label.
                if (key == "diagnostic.fallback")
                    continue;

                var en = english.GetEntry(key)?.LocalizedValue;
                var zh = chinese.GetEntry(key)?.LocalizedValue;
                Assert.That(en, Is.Not.Null.And.Not.Empty, "Missing English copy: " + key);
                Assert.That(zh, Is.Not.Null.And.Not.Empty, "Missing Chinese copy: " + key);

                glyphs.UnionWith(en);
                glyphs.UnionWith(zh);

                // Dynamic rescue stats and encounter counts use string.Format.
                // Dropping {0} in one language silently loses a player's earned
                // progress, even though the interface otherwise appears valid.
                var enArgs = Regex.Matches(en, @"\{[0-9]+\}")
                    .Cast<Match>().Select(m => m.Value)
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray();
                var zhArgs = Regex.Matches(zh, @"\{[0-9]+\}")
                    .Cast<Match>().Select(m => m.Value)
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray();
                Assert.That(zhArgs, Is.EqualTo(enArgs),
                    "Localized dynamic placeholders differ: " + key);
                verified++;
            }
            var font = RpgUiLocalization.UiFont;
            Assert.That(font, Is.Not.Null);
            var missing = glyphs.Where(c => !char.IsWhiteSpace(c) && !font.HasCharacter(c)).ToArray();
            Assert.That(missing, Is.Empty, "Missing localized UI glyphs: " + new string(missing));
            Assert.That(verified, Is.GreaterThan(100),
                "The full shipped Rpg UI, not a tiny hand-picked subset, must be checked.");
        }

        // The strict P0 collector must require this independent editor test
        // for both saved languages and both rebindable Retry controls.
        [Test]
        public void RetryHintShowsEffectiveControlsAfterSavedBindingRemap()
        {
            var action = Resources.Load<InputActionAsset>("Input/RpgControls")
                .FindActionMap("Gameplay", true).FindAction("Retry", true);
            int keyboardIndex = Enumerable.Range(0, action.bindings.Count)
                .Single(i => action.bindings[i].path == "<Keyboard>/r");
            int gamepadIndex = Enumerable.Range(0, action.bindings.Count)
                .Single(i => action.bindings[i].path == "<Gamepad>/buttonNorth");
            string oldKeyboard = action.bindings[keyboardIndex].overridePath;
            string oldGamepad = action.bindings[gamepadIndex].overridePath;
            string oldLanguage = Rpg.Runtime.RpgUiLocalization.Language;
            // Initialize saved bindings before the isolated remap under test.
            Rpg.Runtime.RpgInputAdapter.EntryKeyboardShortcutLabel();
            var entry = Resources.Load<InputActionAsset>("Input/RpgControls")
                .FindActionMap("Entry", true).FindAction("Interact", true);
            int entryPadIndex = Enumerable.Range(0, entry.bindings.Count)
                .Single(i => entry.bindings[i].path == "<Gamepad>/buttonSouth");
            string oldEntryPad = entry.bindings[entryPadIndex].overridePath;
            try
            {
                action.ApplyBindingOverride(keyboardIndex, "<Keyboard>/t");
                entry.ApplyBindingOverride(entryPadIndex, "<Gamepad>/buttonWest");
                action.ApplyBindingOverride(gamepadIndex, "<Gamepad>/buttonWest");
                string key = action.GetBindingDisplayString(keyboardIndex);
                string pad = action.GetBindingDisplayString(gamepadIndex);
                foreach (string locale in new[]
                {
                    Rpg.Runtime.RpgUiLocalization.English,
                    Rpg.Runtime.RpgUiLocalization.Chinese
                })
                {
                    Rpg.Runtime.RpgUiLocalization.SetLanguage(locale);
                    string expected = locale == Rpg.Runtime.RpgUiLocalization.Chinese
                        ? "[" + key + "／手柄 " + pad + "]"
                        : "[" + key + " / Pad " + pad + "]";
                    string hint = Rpg.Runtime.RpgUiLocalization.Get("hint.reset_here");
                    Assert.That(hint, Does.StartWith(expected),
                        "The real retry control must match the displayed action in both locales.");
                    Assert.That(hint, Does.Not.StartWith("[R /"),
                        "A saved remap must not leave the default key in the trial HUD.");

                    string actualPad = entry.GetBindingDisplayString(entryPadIndex);
                    string entryKey = Rpg.Runtime.RpgInputAdapter.EntryKeyboardShortcutLabel();
                    string expectedEntry = locale == Rpg.Runtime.RpgUiLocalization.Chinese
                        ? "[" + entryKey + "／手柄 " + actualPad + "]"
                        : "[" + entryKey + " / Pad " + actualPad + "]";
                    string entryPrompt = Rpg.Runtime.RpgTitleEntrance.EntryActionPromptForCurrentBindings();
                    Assert.That(entryPrompt, Does.StartWith(expectedEntry),
                        "Entry hints must reflect the real remapped gamepad shortcut.");
                    Assert.That(entryPrompt, Does.Not.Contain("Pad A"));
                    Assert.That(entryPrompt, Does.Not.Contain("手柄 A"));
                }

                // A disabled Entry gamepad action must not advertise Pad A.
                // The independent focused UGUI Submit remains available.
                entry.ApplyBindingOverride(entryPadIndex, "");
                foreach (string locale in new[]
                {
                    Rpg.Runtime.RpgUiLocalization.English,
                    Rpg.Runtime.RpgUiLocalization.Chinese
                })
                {
                    Rpg.Runtime.RpgUiLocalization.SetLanguage(locale);
                    string prompt = Rpg.Runtime.RpgTitleEntrance.EntryActionPromptForCurrentBindings();
                    string shortcut = Rpg.Runtime.RpgInputAdapter.EntryKeyboardShortcutLabel();
                    Assert.That(prompt, Does.StartWith("[" + shortcut + "]"));
                    Assert.That(prompt, Does.Not.Contain("Pad A"));
                    Assert.That(prompt, Does.Not.Contain("手柄 A"));
                }
            }
            finally
            {
                if (oldEntryPad == null)
                    entry.RemoveBindingOverride(entryPadIndex);
                else
                    entry.ApplyBindingOverride(entryPadIndex, oldEntryPad);
                if (oldKeyboard == null)
                    action.RemoveBindingOverride(keyboardIndex);
                else
                    action.ApplyBindingOverride(keyboardIndex, oldKeyboard);
                if (oldGamepad == null)
                    action.RemoveBindingOverride(gamepadIndex);
                else
                    action.ApplyBindingOverride(gamepadIndex, oldGamepad);
                Rpg.Runtime.RpgUiLocalization.SetLanguage(oldLanguage);
            }
        }

        [UnityTest]
        public IEnumerator PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi()
        {
            // Simulate a player toggling language before a full Play Mode
            // domain restart; the next Bootstrap UI must be born in Chinese.
            const string key = RpgUiLocalization.LanguagePreferenceKey;
            // UnityTest domain reloads do not retain captured coroutine
            // locals reliably. Preserve the previous editor session values
            // outside the test iterator so cleanup cannot hide the real
            // Play Mode assertion failure or discard a developer's setting.
            const string saved = "rpg.trial.echo-well.m9-test.saved.";
            SessionState.SetBool(saved + "has", PlayerPrefs.HasKey(key));
            SessionState.SetString(saved + "value", PlayerPrefs.GetString(key, string.Empty));
            SessionState.SetString(saved + "language", RpgUiLocalization.Language);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgUiLocalization.Toggle();
                Assert.That(RpgUiLocalization.Language,
                    Is.EqualTo(RpgUiLocalization.Chinese));
                Assert.That(PlayerPrefs.GetString(key),
                    Is.EqualTo(RpgUiLocalization.Chinese),
                    "The player's own UI toggle must persist the chosen language.");

                // Non-player diagnostic changes must not overwrite the
                // preference that a fresh game session will restore.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(PlayerPrefs.GetString(key),
                    Is.EqualTo(RpgUiLocalization.Chinese));

                EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
                yield return new EnterPlayMode(expectDomainReload: true);
                Assert.That(RpgUiLocalization.Language,
                    Is.EqualTo(RpgUiLocalization.Chinese),
                    "The language must restore before a new Bootstrap scene is presented.");
                var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entry, Is.Not.Null);
                var storyLabel = entry.GetComponentsInChildren<Button>(true)
                    .Single(button => button.gameObject.name == "S00 Whitewater prologue button")
                    .GetComponentInChildren<Text>();
                Assert.That(storyLabel.text, Is.EqualTo(RpgUiLocalization.Get("entry.whitewater_prologue")));
                Assert.That(storyLabel.font.HasCharacter('中'), Is.True,
                    "The freshly constructed story entry must use the saved Chinese table and glyphs.");
                yield return new ExitPlayMode();
            }
            finally
            {
                string previousLanguage = SessionState.GetString(saved + "language",
                    RpgUiLocalization.English);
                RpgUiLocalization.SetLanguage(
                    previousLanguage == RpgUiLocalization.Chinese
                        ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                if (SessionState.GetBool(saved + "has", false))
                    PlayerPrefs.SetString(key, SessionState.GetString(saved + "value",
                        RpgUiLocalization.English));
                else
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
