using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
                    // Continue is 228 wide (520 on a phone); the corner way
                    // back is 144 x 32 (300 x 56 on a phone).
                    Vector2 continueSize = WhitewaterPrelude.NarrowPortrait(aspect)
                        ? WhitewaterPrelude.NarrowPortraitLayout(aspect).Continue.size
                        : new Vector2(228f, 29f);
                    Vector2 exitButton = WhitewaterPrelude.ExitButtonSizeFor(aspect);
                    float halfButtonWidth = 0.5f * (button == 7 ? continueSize.x : exitButton.x);
                    float halfButtonHeight = 0.5f * (button == 7 ? continueSize.y : exitButton.y);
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
            foreach (float aspect in new[] { 320f / 800f, 9f / 16f, 4f / 3f, 16f / 10f, 16f / 9f, 1280f / 540f, 21f / 9f, 32f / 9f, 5f })
            {
                Vector2 exitSize = WhitewaterPrelude.ExitButtonSizeFor(aspect);
                Vector2 skipSize = WhitewaterPrelude.SkipReplaySizeFor(aspect);
                var slots = (Vector2[])layout.Invoke(null, new object[] { aspect });
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                Rect exit = new Rect(slots[8] - 0.5f * exitSize, exitSize);
                Assert.That(exit.xMax, Is.EqualTo(half.x - WhitewaterPrelude.CornerRightMargin).Within(0.01f),
                    "The way back keeps to the right edge of the screen at " + aspect);
                Assert.That(half.y - exit.yMax, Is.InRange(5.99f, 14.01f),
                    "The way back keeps to the top edge of the screen at " + aspect);

                // The skip is anchored to the canvas top-right corner.
                Vector2 skipCenter = half + WhitewaterPrelude.SkipReplayCornerOffsetFor(aspect);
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

        // On a phone (320x800 or 9:16) the canvas is two to three times the
        // screen, so S00 reads at the foot of the screen in 30pt type: the
        // dialogue box along the bottom edge, the answers in a full-width
        // column right above it, the corner controls at the top right and
        // the chapter card above the bridge. Nothing covers anything else.
        [Test]
        public void S00PhoneLayoutGivesEveryControlRoomFor30ptType()
        {
            Assert.That(WhitewaterPrelude.NarrowPortraitTextSize, Is.EqualTo(30));
            Assert.That(WhitewaterPrelude.NarrowPortrait(0.95f), Is.False,
                "Tablets in portrait keep the authored type.");
            Assert.That(WhitewaterPrelude.NarrowPortrait(16f / 9f), Is.False);
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var layout = typeof(WhitewaterPrelude).GetMethod("StageLayoutSlots", flags);
            var twoLayout = typeof(WhitewaterPrelude).GetMethod("TwoChoiceLayoutSlots", flags);
            Assert.That(layout, Is.Not.Null);
            Assert.That(twoLayout, Is.Not.Null);
            const float text = WhitewaterPrelude.NarrowPortraitTextSize;
            foreach (float aspect in new[] { 320f / 800f, 9f / 16f, 0.6f })
            {
                Assert.That(WhitewaterPrelude.NarrowPortrait(aspect), Is.True, aspect.ToString());
                WhitewaterPrelude.NarrowPortraitStage phone = WhitewaterPrelude.NarrowPortraitLayout(aspect);
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                var screen = new Rect(-half, 2f * half);
                Rect exit = Centered(WhitewaterPrelude.CornerExitSlot(aspect, 14f),
                    WhitewaterPrelude.ExitButtonSizeFor(aspect));
                Rect skip = Centered(half + WhitewaterPrelude.SkipReplayCornerOffsetFor(aspect),
                    WhitewaterPrelude.SkipReplaySizeFor(aspect));

                // Every control is wholly on screen.
                foreach (Rect r in new[] { phone.Box, phone.Plate, phone.Narration, phone.Instructions,
                    phone.Continue, phone.ChapterCard, exit, skip })
                    Assert.That(Inside(screen, r), Is.True, "On screen at " + aspect + ": " + r);
                foreach (Rect r in phone.Choices)
                    Assert.That(Inside(screen, r), Is.True, "Answer on screen at " + aspect);

                // The box stands on the bottom edge and holds the body and
                // the control hint; the nameplate sits on its top edge.
                Assert.That(phone.Box.yMin + half.y, Is.InRange(16f, 48f),
                    "The dialogue box keeps to the foot of the screen at " + aspect);
                Assert.That(Inside(phone.Box, phone.Narration) && Inside(phone.Box, phone.Instructions), Is.True);
                Assert.That(phone.Narration.Overlaps(phone.Instructions), Is.False);
                Assert.That(phone.Plate.Overlaps(phone.Narration), Is.False,
                    "The nameplate never covers the first line at " + aspect);
                Assert.That(phone.Plate.yMax, Is.GreaterThan(phone.Box.yMax));
                Assert.That(phone.Plate.yMin, Is.LessThan(phone.Box.yMax));
                // Four 30pt lines (line spacing 1.25) plus the pager's 32px
                // footer for "▼ 1/5"; two lines for the control hint.
                Assert.That(phone.Narration.height, Is.GreaterThanOrEqualTo(4f * text * 1.25f + 32f));
                Assert.That(phone.Instructions.height, Is.GreaterThanOrEqualTo(2f * text));
                Assert.That(phone.Plate.height, Is.GreaterThanOrEqualTo(text + 16f));

                // Answers: a full-width column above the box and nameplate,
                // two lines of 30pt each, first answer on top, none touching.
                for (int i = 0; i < phone.Choices.Length; i++)
                {
                    Rect choice = phone.Choices[i];
                    Assert.That(choice.height, Is.GreaterThanOrEqualTo(2f * text + 8f));
                    Assert.That(choice.Overlaps(phone.Box) || choice.Overlaps(phone.Plate), Is.False,
                        "An answer never covers the dialogue at " + aspect);
                    Assert.That(choice.Overlaps(exit) || choice.Overlaps(skip) || choice.Overlaps(phone.ChapterCard),
                        Is.False);
                    if (i > 0)
                    {
                        Assert.That(phone.Choices[i - 1].yMin, Is.GreaterThan(choice.yMax),
                            "Answers stack in authored order without touching at " + aspect);
                    }
                }
                Assert.That(phone.Continue.Overlaps(phone.Box) || phone.Continue.Overlaps(phone.Plate), Is.False);
                Assert.That(phone.ChapterCard.Overlaps(exit) || phone.ChapterCard.Overlaps(skip), Is.False);
                Assert.That(skip.yMax, Is.LessThan(exit.yMin));
                Assert.That(exit.height, Is.GreaterThanOrEqualTo(text + 16f));
                Assert.That(skip.height, Is.GreaterThanOrEqualTo(text + 16f));
                // "Skip to Memorial Day" is 20 half-width glyphs of 15 units.
                Assert.That(skip.width, Is.GreaterThanOrEqualTo(20f * 0.5f * text + 24f));

                // The stage uses exactly these places.
                var slots = (Vector2[])layout.Invoke(null, new object[] { aspect });
                Assert.That(slots[2], Is.EqualTo(phone.Narration.center));
                Assert.That(slots[3], Is.EqualTo(phone.Instructions.center));
                for (int i = 0; i < 3; i++)
                    Assert.That(slots[4 + i], Is.EqualTo(phone.Choices[i].center));
                Assert.That(slots[7], Is.EqualTo(phone.Continue.center));
                var two = (Vector2[])twoLayout.Invoke(null, new object[] { aspect });
                Assert.That(two[0], Is.EqualTo(phone.TwoChoices[0].center));
                Assert.That(two[1], Is.EqualTo(phone.TwoChoices[1].center));
                Assert.That(phone.TwoChoices[0].yMin, Is.GreaterThan(phone.TwoChoices[1].yMax));
                Assert.That(phone.TwoChoices[1].Overlaps(phone.Plate), Is.False);
            }
        }

        private static Rect Centered(Vector2 center, Vector2 size) =>
            new Rect(center - 0.5f * size, size);

        private static bool Inside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f &&
            inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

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

        [UnityTest]
        public IEnumerator S00ShortPortraitNextControlReaches44PxInBothLanguages()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    WhitewaterPrelude stage = new GameObject("S00 short portrait next control " + suffix)
                        .AddComponent<WhitewaterPrelude>();
                    try
                    {
                        stage.Begin(() => RpgInputAdapter.SetEntryContext());
                        yield return null;
                        stage.LayoutForAspect(320f / 568f);
                        stage.Pager.RevealPage();
                        yield return null;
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

                        int pageBefore = stage.Pager.PageIndex;
                        stage.Pager.NextButton.onClick.Invoke();
                        Assert.That(stage.Pager.PageIndex, Is.EqualTo(pageBefore + 1), suffix);

                        stage.LayoutForAspect(320f / 800f);
                        Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(150f, 40f)), suffix);
                        Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(116f / 150f, 0.5f)), suffix);

                        stage.LayoutForAspect(16f / 9f);
                        Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)), suffix);
                        Assert.That(nextRect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), suffix);
                        stage.LayoutForAspect(0f);
                    }
                    finally
                    {
                        if (stage != null)
                            stage.Close();
                    }
                    yield return null;
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                RpgInputAdapter.SetUiContext();
            }
            yield return new ExitPlayMode();
        }

    }
}
