using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Sets the player's choice-outcome preference for one test and puts the
    /// stored value back afterwards.
    /// </summary>
    internal sealed class ChoiceConsequencesSetting : IDisposable
    {
        private readonly bool had;
        private readonly int saved;

        internal ChoiceConsequencesSetting(bool shown)
        {
            had = PlayerPrefs.HasKey(RpgChoiceConsequences.PreferenceKey);
            saved = PlayerPrefs.GetInt(RpgChoiceConsequences.PreferenceKey, 0);
            RpgChoiceConsequences.Set(shown);
        }

        internal static void Clear() => PlayerPrefs.DeleteKey(RpgChoiceConsequences.PreferenceKey);

        public void Dispose()
        {
            if (had)
                PlayerPrefs.SetInt(RpgChoiceConsequences.PreferenceKey, saved);
            else
                PlayerPrefs.DeleteKey(RpgChoiceConsequences.PreferenceKey);
            PlayerPrefs.Save();
        }
    }

    public sealed class RpgChoiceConsequencesTests
    {
        [Test]
        public void ChoiceOutcomesAreHiddenUntilThePlayerTurnsThemOn()
        {
            using (new ChoiceConsequencesSetting(false))
            {
                ChoiceConsequencesSetting.Clear();
                Assert.That(RpgChoiceConsequences.Shown, Is.False, "A fresh install hides choice outcomes.");
                Assert.That(RpgChoiceConsequences.Label("拼力拉他回来", "重伤", true), Is.EqualTo("拼力拉他回来"));
                Assert.That(RpgChoiceConsequences.Label("Drag him back", "badly hurt", false), Is.EqualTo("Drag him back"));
                Assert.That(RpgChoiceConsequences.Pick("short", "long"), Is.EqualTo("short"));

                int refreshes = 0;
                Action count = () => refreshes++;
                RpgUiLocalization.Changed += count;
                try
                {
                    Assert.That(RpgChoiceConsequences.Toggle(), Is.True);
                    Assert.That(refreshes, Is.EqualTo(1), "Open views redraw when the setting changes.");
                    Assert.That(PlayerPrefs.GetInt(RpgChoiceConsequences.PreferenceKey), Is.EqualTo(1));
                    Assert.That(RpgChoiceConsequences.Label("拼力拉他回来", "重伤", true), Is.EqualTo("拼力拉他回来（重伤）"));
                    Assert.That(RpgChoiceConsequences.Label("Drag him back", "badly hurt", false),
                        Is.EqualTo("Drag him back (badly hurt)"));
                    Assert.That(RpgChoiceConsequences.Label("Publish it", null, false), Is.EqualTo("Publish it"));
                    Assert.That(RpgChoiceConsequences.Pick("short", "long"), Is.EqualTo("long"));

                    RpgChoiceConsequences.Set(true);
                    Assert.That(refreshes, Is.EqualTo(1), "Storing the same value redraws nothing.");
                    Assert.That(RpgChoiceConsequences.Toggle(), Is.False);
                    Assert.That(refreshes, Is.EqualTo(2));

                    PlayerPrefs.SetInt(RpgChoiceConsequences.PreferenceKey, 7);
                    Assert.That(RpgChoiceConsequences.Shown, Is.False, "Only an explicit on shows outcomes.");
                }
                finally
                {
                    RpgUiLocalization.Changed -= count;
                }
            }
        }

        [Test]
        public void PauseCaptionNamesTheSettingInBothLanguages()
        {
            using (new ChoiceConsequencesSetting(false))
            {
                Assert.That(RpgChoiceConsequences.Caption(true), Is.EqualTo("选项后果：不显示"));
                Assert.That(RpgChoiceConsequences.Caption(false), Is.EqualTo("Choice outcomes: hidden"));
                RpgChoiceConsequences.Set(true);
                Assert.That(RpgChoiceConsequences.Caption(true), Is.EqualTo("选项后果：显示"));
                Assert.That(RpgChoiceConsequences.Caption(false), Is.EqualTo("Choice outcomes: shown"));
            }
        }

        [Test]
        public void PauseMenuRowTogglesAndStoresChoiceOutcomes()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var pauseType = typeof(RpgDialogueLog).Assembly.GetType("Rpg.Runtime.RpgStoryPauseView", true);
            var root = new GameObject("Story pause choice outcomes test");
            string previous = RpgUiLocalization.Language;
            IDisposable view = null;
            using (new ChoiceConsequencesSetting(false))
            {
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view = (IDisposable)Activator.CreateInstance(pauseType, instance, null,
                        new object[] { root.transform, 16f / 9f, (Action)(() => { }), (Action)(() => { }) }, null);
                    Button Find(string name) => root.GetComponentsInChildren<Button>(true)
                        .Single(b => b.name == "Story pause " + name);
                    Button row = Find("choice outcomes");
                    Text label = row.GetComponentInChildren<Text>();
                    Assert.That(label.text, Is.EqualTo("选项后果：不显示"));
                    Assert.That(Find("text speed").FindSelectableOnDown(), Is.SameAs(row));
                    Assert.That(row.FindSelectableOnUp(), Is.SameAs(Find("text speed")));
                    Assert.That(row.FindSelectableOnDown(), Is.SameAs(Find("dialogue log")));

                    row.onClick.Invoke();
                    Assert.That(RpgChoiceConsequences.Shown, Is.False,
                        "The press that opened the menu must not change a setting.");

                    pauseType.GetField("openedFrame", instance).SetValue(view, Time.frameCount - 1);
                    row.onClick.Invoke();
                    Assert.That(RpgChoiceConsequences.Shown, Is.True);
                    Assert.That(PlayerPrefs.GetInt(RpgChoiceConsequences.PreferenceKey), Is.EqualTo(1),
                        "The choice is kept for later sessions.");
                    Assert.That(label.text, Is.EqualTo("选项后果：显示"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    pauseType.GetMethod("Refresh", instance).Invoke(view, null);
                    Assert.That(label.text, Is.EqualTo("Choice outcomes: shown"));
                    row.onClick.Invoke();
                    Assert.That(RpgChoiceConsequences.Shown, Is.False);
                    Assert.That(label.text, Is.EqualTo("Choice outcomes: hidden"));
                    RpgFrameCapture.CaptureOverlayCanvasAt(root.GetComponentInChildren<Canvas>(),
                        "pause-card-choice-outcomes-en", 960, 540);
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previous);
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
