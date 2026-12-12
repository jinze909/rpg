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
                    // Continue is 228 wide; the corner way back is 144 x 32.
                    float halfButtonWidth = button == 7 ? 114f : 0.5f * WhitewaterPrelude.ExitButtonSize.x;
                    float halfButtonHeight = button == 7 ? 14.5f : 0.5f * WhitewaterPrelude.ExitButtonSize.y;
                    Assert.That(Mathf.Abs(slots[button].x) + halfButtonWidth,
                        Is.LessThanOrEqualTo(halfWidth - 6f));
                    Assert.That(Mathf.Abs(slots[button].y) + halfButtonHeight,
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

        // The way back to the entry and the replay skip are corner controls:
        // on every shape, portrait included, they hug the real top-right corner of the
        // screen (not the 960x540 reference area), never cover each other,
        // and the chapter card keeps to the top edge clear of both.
        [Test]
        public void S00CornerControlsHugTheScreenCornerOnEveryShape()
        {
            var layout = typeof(WhitewaterPrelude).GetMethod("StageLayoutSlots",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(layout, Is.Not.Null);
            Vector2 exitSize = WhitewaterPrelude.ExitButtonSize;
            Vector2 skipSize = WhitewaterPrelude.SkipReplaySize;
            foreach (float aspect in new[] { 320f / 800f, 9f / 16f, 4f / 3f, 16f / 10f, 16f / 9f, 1280f / 540f, 21f / 9f, 32f / 9f, 5f })
            {
                var slots = (Vector2[])layout.Invoke(null, new object[] { aspect });
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                Rect exit = new Rect(slots[8] - 0.5f * exitSize, exitSize);
                Assert.That(exit.xMax, Is.EqualTo(half.x - WhitewaterPrelude.CornerRightMargin).Within(0.01f),
                    "The way back keeps to the right edge of the screen at " + aspect);
                Assert.That(half.y - exit.yMax, Is.InRange(5.99f, 14.01f),
                    "The way back keeps to the top edge of the screen at " + aspect);

                // The skip is anchored to the canvas top-right corner.
                Vector2 skipCenter = half + WhitewaterPrelude.SkipReplayCornerOffset;
                Rect skip = new Rect(skipCenter - 0.5f * skipSize, skipSize);
                Assert.That(skip.Overlaps(exit), Is.False,
                    "The replay skip must not cover the way back at " + aspect);
                Assert.That(skip.xMax, Is.EqualTo(exit.xMax).Within(0.01f));
                Assert.That(skip.yMax, Is.LessThan(exit.yMin));
                Assert.That(skip.xMin, Is.GreaterThan(-half.x));

                // Portrait keeps its chapter card in the story column.
                if (aspect <= 0.95f)
                    continue;

                // Landscape shows the compact card; 32:9 and wider the tall one.
                var chapterCard = aspect < 2.55f ? new Vector2(440f, 58f) : new Vector2(600f, 92f);
                Vector2 cardCenter = 0.5f * (slots[0] + slots[1]);
                Rect card = new Rect(cardCenter - 0.5f * chapterCard, chapterCard);
                Assert.That(card.yMax, Is.LessThanOrEqualTo(half.y - 4f),
                    "The chapter card stays on screen at " + aspect);
                Assert.That(half.y - card.yMax, Is.LessThanOrEqualTo(24f),
                    "The chapter card keeps to the top edge, not inside the picture, at " + aspect);
                Assert.That(card.Overlaps(exit) || card.Overlaps(skip), Is.False,
                    "The chapter card stays clear of the corner controls at " + aspect);
            }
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
