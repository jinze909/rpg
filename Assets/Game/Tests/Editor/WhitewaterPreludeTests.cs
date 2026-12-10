using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Rpg.Tests.Editor
{
    // S00 Whitewater prelude layout, scene title and title-screen replay label.
    public sealed class WhitewaterPreludeTests
    {
        [Test]
        public void S00DialogueChoicesAndNavigationRemainVisibleAtExtremeAspects()
        {
            var layout = typeof(WhitewaterPrelude).GetMethod("StageLayoutSlots",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(layout, Is.Not.Null);
            foreach (float aspect in new[] { 9f / 16f, 0.95f, 32f / 9f, 5f })
            {
                var slots = (Vector2[])layout.Invoke(null, new object[] { aspect });
                Assert.That(slots.Length, Is.EqualTo(9));
                float halfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).x;
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                for (int choice = 4; choice <= 6; choice++)
                {
                    Assert.That(Mathf.Abs(slots[choice].x) + 116f,
                        Is.LessThanOrEqualTo(halfWidth - 6f),
                        "The complete 232px choice must remain clickable.");
                    Assert.That(Mathf.Abs(slots[choice].y) + 25f,
                        Is.LessThanOrEqualTo(halfHeight - 5f),
                        "The complete 50px choice must stay inside the canvas.");
                }
                foreach (int button in new[] { 7, 8 })
                {
                    Assert.That(Mathf.Abs(slots[button].x) + 114f,
                        Is.LessThanOrEqualTo(halfWidth - 6f));
                    Assert.That(Mathf.Abs(slots[button].y) + 14.5f,
                        Is.LessThanOrEqualTo(halfHeight - 6f),
                        "Continue and return are needed to leave the prelude.");
                }
                // Portrait stacks decisions; ultrawide keeps the intended
                // left-to-right choice order while compressing vertical gaps.
                if (aspect <= 0.95f)
                    Assert.That(slots[4].y, Is.GreaterThan(slots[5].y));
                else
                    Assert.That(slots[4].x, Is.LessThan(slots[5].x));
            }
            Vector2[] regular = (Vector2[])layout.Invoke(null,
                new object[] { 16f / 9f });
            Assert.That(regular[4], Is.EqualTo(new Vector2(300f, RpgUiTheme.ChoicePosition(0, 3).y)),
                "Landscape answers stand in the on-location choice column above the dialogue box.");
            Assert.That(regular[8], Is.EqualTo(new Vector2(396f, 240f)),
                "The way back to the entry sits in the top-right corner, off the bridge.");
        }

        [Test]
        public void WhitewaterPreludeTitleMatchesSelectedSceneLanguage()
        {
            string previous = Rpg.Runtime.RpgUiLocalization.Language;
            try
            {
                Rpg.Runtime.RpgUiLocalization.SetLanguage(
                    Rpg.Runtime.RpgUiLocalization.English);
                Assert.That(Rpg.Runtime.WhitewaterPrelude.SceneTitle,
                    Is.EqualTo("Whitewater Crossing"),
                    "The English title must use the scene name without an internal ID.");
                Rpg.Runtime.RpgUiLocalization.SetLanguage(
                    Rpg.Runtime.RpgUiLocalization.Chinese);
                Assert.That(Rpg.Runtime.WhitewaterPrelude.SceneTitle,
                    Is.EqualTo("白水渡"),
                    "The Chinese title must preserve its authored scene name.");
            }
            finally
            {
                Rpg.Runtime.RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void WhitewaterReplayLabelUsesOnlyEarnedProgressAndBothSavedLanguages()
        {
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(false, false, false),
                Is.EqualTo("entry.whitewater_prologue"));
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(true, false, false),
                Is.EqualTo("entry.whitewater_replay_evacuee"));
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(true, true, false),
                Is.EqualTo("entry.whitewater_replay_bell"));
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(true, true, true),
                Is.EqualTo("entry.whitewater_replay_cable"),
                "Bracing the cable must not claim ORK defence or a completed third bell.");
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(true, true, true, true),
                Is.EqualTo("entry.whitewater_replay_third_bell"),
                "Only the earned third-bell Makinom flag can advance the replay label.");
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(true, true, true, false),
                Is.EqualTo("entry.whitewater_replay_cable"),
                "A replay which reaches the clamp must not invent the third bell.");
            Assert.That(Rpg.Runtime.RpgTitleEntrance.PreludeProgressKey(false, false, false, true),
                Is.EqualTo("entry.whitewater_replay_third_bell"),
                "The real third-bell flag is authoritative even if older markers were cleared.");

            var en = Resources.Load<StringTable>("Localization/RpgUI-en");
            var zh = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(en, Is.Not.Null);
            Assert.That(zh, Is.Not.Null);
            foreach (string key in new[]
            {
                "entry.whitewater_replay_evacuee",
                "entry.whitewater_replay_bell",
                "entry.whitewater_replay_cable",
                "entry.whitewater_replay_third_bell"
            })
            {
                Assert.That(en.GetEntry(key)?.LocalizedValue, Does.Contain("Replay"),
                    "A repeated S00 visit must not promise loading an unavailable checkpoint.");
                Assert.That(zh.GetEntry(key)?.LocalizedValue, Does.Contain("重玩"),
                    "The same replay warning must remain readable after switching language.");
            }
        }
    }
}
