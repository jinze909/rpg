using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ST-04 ("钟岭的回声会咬人") in its scripted window (STORY_OUTLINE.md M02
    /// "独立窗口", 钟岭调查 ST-03、ST-04): after the word about the bathhouse
    /// and before Lu Jun's camp, word comes from the Zhongling road. Going
    /// walks the mountain road: the marks by the mule cart and the old bell,
    /// the high ground, then the valley mouth, where the existing ST-04 view
    /// plays from the choice of entry to the road choice, and how it went is
    /// read before leaving. Not going writes nothing. The opening's own
    /// route through the window is walked by
    /// M03LiveCoastHandoffTests.SkipTheEchoValleyWord.
    /// </summary>
    public sealed class ST04ZhonglingEchoValleyDetourTests
    {
        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();
        private Dictionary<string, int> values;
        private List<string> written;
        private bool live;
        private string stop;
        private int left;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("ST04 Zhongling road tests");
            values = new Dictionary<string, int>();
            written = new List<string>();
            live = true;
            stop = null;
            left = 0;
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            foreach (EventSystem system in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        private static Func<string, int> Reader(Dictionary<string, int> source) =>
            key => source.TryGetValue(key, out int value) ? value : 0;

        private int Read(string key) => values.TryGetValue(key, out int value) ? value : 0;

        private void Write(string key, int value)
        {
            written.Add(key);
            values[key] = value;
        }

        private ST04ZhonglingRoadVisit NewVisit() =>
            new ST04ZhonglingRoadVisit(root.transform, Read, Write, () => live, () => stop, () => left++);

        private static void Press(RpgStoryChoiceCardView card, int choice)
        {
            Assert.That(card, Is.Not.Null);
            Assert.That(card.Choice(choice).gameObject.activeSelf, Is.True);
            card.Choice(choice).onClick.Invoke();
        }

        private static void ReadThenChoose(ST04EchoValleyView view, Button choice)
        {
            view.Pager.FinishAll();
            view.Pager.RevealPage();
            Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        // Looks at all three marks the way the player does, stop by stop.
        private void ReadTheRoad(ST04ZhonglingRoadVisit visit)
        {
            stop = ST04ZhonglingRoadVisit.CartStop;
            Assert.That(visit.Open(stop), Is.Not.Null);
            Press(visit.ActiveCard, 0);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo("st04.echo_valley.clue.hoofprints"));
            Press(visit.ActiveCard, 0);
            stop = ST04ZhonglingRoadVisit.BellStop;
            Assert.That(visit.Open(stop), Is.Not.Null);
            Press(visit.ActiveCard, 0);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo("st04.echo_valley.clue.claw_marks"));
            Press(visit.ActiveCard, 0);
            Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo("st04.echo_valley.clue.moss"));
            Assert.That(visit.ActiveCard.ChoiceCount, Is.EqualTo(1), "Only the way out is left.");
            Press(visit.ActiveCard, 0);
            Assert.That(visit.ActiveCard, Is.Null);
        }

        [Test]
        public void NotGoingGoesOnOnceAndASettledOrTornValleySendsNoWord()
        {
            int goneOn = 0;
            var detour = ReturnZhonglingEchoValleyDetour.TryOffer(root.transform, Read, Write, () => goneOn++);
            Assert.That(detour, Is.Not.Null, "A fresh save can still go to the valley.");
            RpgStoryChoiceCardView card = detour.Card;
            Assert.That(card.ChoiceCount, Is.EqualTo(2));
            Press(card, ReturnZhonglingEchoValleyDetour.SkipChoice);
            card.Choice(ReturnZhonglingEchoValleyDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Not going goes on to Lu Jun exactly once.");
            Assert.That(written, Is.Empty, "Staying away is not a saved fact.");
            Assert.That(detour.IsActive, Is.False);

            values[ST04EchoValleyFacts.ConfirmedKey] = 1;
            Assert.That(ReturnZhonglingEchoValleyDetour.TryOffer(root.transform, Read, Write, () => { }),
                Is.Null, "A settled or torn valley sends no word.");
        }

        [Test]
        public void EveryStopOnTheRoadCanBeReachedOnFoot()
        {
            var place = new RpgZhonglingRoadPlace(() => null);
            var start = new Vector2Int(Mathf.FloorToInt(place.Start.x), Mathf.FloorToInt(place.Start.y));
            Assert.That(RedSaltHarborMapLayout.IsWalkable(place.Tile(start.x, start.y)), Is.True);
            var seen = new HashSet<Vector2Int> { start };
            var open = new Queue<Vector2Int>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                Vector2Int at = open.Dequeue();
                foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    Vector2Int next = at + step;
                    if (next.x < 0 || next.y < 0 || next.x >= place.Width || next.y >= place.Height ||
                        seen.Contains(next) || !RedSaltHarborMapLayout.IsWalkable(place.Tile(next.x, next.y)))
                        continue;
                    seen.Add(next);
                    open.Enqueue(next);
                }
            }
            Assert.That(place.Stops.Length, Is.EqualTo(4));
            foreach (RpgMapTriggerAnchor anchor in place.Stops)
            {
                var center = new Vector2(anchor.Tile.x + 0.5f, anchor.Tile.y + 0.5f);
                bool reached = false;
                foreach (Vector2Int cell in seen)
                    reached |= (new Vector2(cell.x + 0.5f, cell.y + 0.5f) - center).sqrMagnitude <=
                        anchor.RadiusTiles * anchor.RadiusTiles;
                Assert.That(reached, Is.True, anchor.Id + " can be stood at.");
            }
        }

        [Test]
        public void TheValleyWaitsForTheMarksAndTheMarksLiveOnlyInThisVisit()
        {
            using (ST04ZhonglingRoadVisit visit = NewVisit())
            {
                stop = ST04ZhonglingRoadVisit.MouthStop;
                Assert.That(visit.Open(ST04ZhonglingRoadVisit.CartStop), Is.Null, "Only the stop stood at opens.");
                Assert.That(visit.Open(stop), Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST04ZhonglingRoadVisit.MouthWaitKey));
                Assert.That(visit.ActiveCard.ChoiceCount, Is.EqualTo(1), "Before the marks, only the way out.");
                Press(visit.ActiveCard, 0);
                Assert.That(visit.GoalKey, Is.EqualTo(ST04ZhonglingRoadVisit.CluesGoalKey));

                ReadTheRoad(visit);
                Assert.That(visit.AllCluesFound, Is.True);
                Assert.That(visit.GoalKey, Is.EqualTo(ST04ZhonglingRoadVisit.ValleyGoalKey));
                live = false;
                Assert.That(visit.AllCluesFound, Is.False, "Off the road the marks are not evidence.");
                live = true;
            }
            using (ST04ZhonglingRoadVisit again = NewVisit())
                Assert.That(again.HasInspected(ST04RoadClue.HoofprintsTurningToRockCrack), Is.False,
                    "A new visit reads the road again.");
            Assert.That(written, Is.Empty, "The road writes nothing.");
        }

        [Test]
        public void TheHighGroundOpensTheWayDownAlongTheCrack()
        {
            using (ST04ZhonglingRoadVisit visit = NewVisit())
            {
                ReadTheRoad(visit);
                stop = ST04ZhonglingRoadVisit.MouthStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST04ZhonglingRoadVisit.MouthGateKey));
                Press(visit.ActiveCard, 0);
                ST04EchoValleyView view = visit.ActiveView;
                Assert.That(view, Is.Not.Null, "Going in opens the ST-04 story.");
                Assert.That(visit.ActiveCard, Is.Null);
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.ChooseValleyEntry),
                    "The marks found on the road are already read.");
                view.Pager.FinishAll();
                Assert.That(view.FirstOption.IsInteractable(), Is.True, "Going in quietly is done from the mouth.");
                Assert.That(view.SecondOption.IsInteractable(), Is.False, "The high ground was not climbed.");
                Assert.That(view.ThirdOption.IsInteractable(), Is.True);
                view.Dispose();

                stop = ST04ZhonglingRoadVisit.RidgeStop;
                visit.Open(stop);
                Press(visit.ActiveCard, 0);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST04ZhonglingRoadVisit.RidgeWatchedKey));
                Press(visit.ActiveCard, 0);
                Assert.That(visit.RidgeWatched, Is.True);

                stop = ST04ZhonglingRoadVisit.MouthStop;
                visit.Open(stop);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST04ZhonglingRoadVisit.MouthGateRidgeKey));
                Press(visit.ActiveCard, 0);
                view = visit.ActiveView;
                view.Pager.FinishAll();
                Assert.That(view.SecondOption.IsInteractable(), Is.True, "From the high ground, along the crack.");
            }
            Assert.That(written, Is.Empty, "Going in and out writes nothing.");
        }

        // ST04-BEASTFIGHT-001: on the road the adults are never settled on
        // credit. Each handling starts the valley's fight; without an ORK
        // scene only falling back is offered, and that writes nothing.
        [Test]
        public void OnTheRoadTheBeastsAreFoughtAndFallingBackWritesNothing()
        {
            // Earlier PlayMode tests leave Bootstrap.unity open with an
            // OrkPartyBridge; start from an empty scene so the skirmish is
            // genuinely unavailable here.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            previousEventSystems.Clear();
            root = new GameObject("ST04 Zhongling road tests");
            using (ST04ZhonglingRoadVisit visit = NewVisit())
            {
                ReadTheRoad(visit);
                stop = ST04ZhonglingRoadVisit.MouthStop;
                visit.Open(stop);
                Press(visit.ActiveCard, 0);
                ST04EchoValleyView view = visit.ActiveView;
                ReadThenChoose(view, view.FirstOption);   // quietly
                ReadThenChoose(view, view.FirstOption);   // both surveyors out
                ReadThenChoose(view, view.FirstOption);   // bell, stones, cloth
                ReadThenChoose(view, view.ThirdOption);   // the vent grate
                ReadThenChoose(view, view.FirstOption);   // mark, then drain
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(view.OffersBeastFight, Is.True, "Nothing on the road has dealt with the adults yet.");
                view.Pager.FinishAll();
                Assert.That(view.FirstOption.IsInteractable(), Is.True);
                Assert.That(view.SecondOption.IsInteractable(), Is.True);
                Assert.That(view.ThirdOption.IsInteractable(), Is.True);

                LogAssert.Expect(UnityEngine.LogType.Warning,
                    new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                ReadThenChoose(view, view.ThirdOption);   // pen them away from the road
                ST04BeastFight fight = visit.Host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null, "Penning them in is fought, not taken on credit.");
                Assert.That(fight.Handling, Is.EqualTo(ST04BeastHandling.ContainedAwayFromClosedRoad));
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                Assert.That(view.BeastFightActive, Is.True);
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(written, Is.Empty, "Nothing is saved while the fight is on.");

                fight.View.Commands[0].onClick.Invoke(); // fall back
                Assert.That(fight.IsDisposed, Is.True);
                Assert.That(view.BeastFightActive, Is.False);
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.HandleBeasts));
                Assert.That(view.Session.BeastHandling.HasValue, Is.False);
                Assert.That(view.OffersBeastFight, Is.True, "All three ways are open again.");
                Assert.That(visit.IsSettled, Is.False);
                Assert.That(written, Is.Empty, "Falling back writes nothing.");
            }
        }

        [Test]
        public void DetourAndBellCardsKeep44PxTargetsInShortPortrait()
        {
            using (ReturnZhonglingEchoValleyDetour detour =
                   ReturnZhonglingEchoValleyDetour.TryOffer(root.transform, Read, Write, () => { }))
            {
                Assert.That(detour, Is.Not.Null);
                Assert.That(detour.Card, Is.Not.Null);
                AssertShortPortraitChoices(detour.Card, detour.LayoutForViewportAspect, "st04-zhongling-detour", 2);
            }

            using (ST04ZhonglingRoadVisit visit = NewVisit())
            {
                stop = ST04ZhonglingRoadVisit.BellStop;
                Assert.That(visit.Open(stop), Is.Not.Null);
                Assert.That(visit.ActiveCard, Is.Not.Null);
                Assert.That(visit.ActiveCard.BodyKey, Is.EqualTo(ST04ZhonglingRoadVisit.BellBodyKey));
                AssertShortPortraitChoices(visit.ActiveCard, visit.LayoutForViewportAspect, "st04-zhongling-bell", 3);
                Press(visit.ActiveCard, 2);
            }
        }

        private static void AssertShortPortraitChoices(RpgStoryChoiceCardView card,
            Action<float> relayout, string stage, int choiceCount)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    relayout(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) portrait body must fit.");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < choiceCount; i++)
                    {
                        Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        Text label = choice.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                relayout(16f / 9f);
            }
        }

        private static void CaptureShortBeastFight(RpgSkirmishView view, string stage)
        {
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    view.LayoutForViewportAspect(320f / 568f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    Text objective = view.Objective;
                    string rawObjective = RpgUiLocalization.Get(
                        ST04BeastFight.CopyFor(ST04BeastFightKind.DriveOff).ObjectiveKey);
                    Assert.That(objective.text.Replace("\n", ""), Is.EqualTo(rawObjective), $"{stage}/{locale}: objective copy");
                    if (language == RpgUiLocalization.Chinese)
                    {
                        var probe = new TextGenerator();
                        var settings = objective.GetGenerationSettings(objective.rectTransform.rect.size);
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        Assert.That(probe.Populate(objective.text, settings), Is.True, $"{stage}/{locale}: objective mesh");
                        for (int i = 1; i < probe.lines.Count; i++)
                        {
                            int start = probe.lines[i].startCharIdx;
                            if (start < objective.text.Length)
                                Assert.That(objective.text[start], Is.Not.EqualTo('。'),
                                    $"{stage}/{locale}: full stop starts objective line {i + 1}");
                        }
                    }
                    else
                        Assert.That(objective.text, Is.EqualTo(rawObjective), $"{stage}/{locale}: original wrapping");
                    Assert.That(objective.preferredHeight, Is.LessThanOrEqualTo(objective.rectTransform.rect.height + .5f),
                        $"{stage}/{locale}: objective must not clip.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        $"st04-zhongling-beast-{stage}-{locale}-320x568", 320, 568);
                    Assert.That(view.Commands[0].IsActive() && view.Commands[0].IsInteractable(),
                        Is.True, $"{stage}/{locale}: the first decision must still be available.");
                    foreach (var command in view.Commands)
                    {
                        if (!command.IsActive()) continue;
                        var corners = new Vector3[4];
                        ((RectTransform)command.transform).GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector3 local = view.Panel.InverseTransformPoint(corner);
                            Rect panel = view.Panel.rect;
                            Assert.That(local.x, Is.InRange(panel.xMin - 0.5f, panel.xMax + 0.5f),
                                $"{stage}/{locale}: {command.name} goes beyond the panel width.");
                            Assert.That(local.y, Is.InRange(panel.yMin - 0.5f, panel.yMax + 0.5f),
                                $"{stage}/{locale}: {command.name} goes beyond the panel height.");
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                view.LayoutForViewportAspect(16f / 9f);
                view.Refresh();
            }
        }

        [UnityTest]
        public IEnumerator WalkingTheZhonglingRoadIntoTheValleySettlesTheLongRoad()
        {
            // The beasts are fought in ORK, so the road runs in Bootstrap.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            double deadline = UnityEditor.EditorApplication.timeSinceStartup + 30;
            while ((!GamingIsLove.Makinom.Maki.Initialized || !GamingIsLove.ORKFramework.ORK.Initialized) &&
                   UnityEditor.EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(GamingIsLove.Makinom.Maki.Initialized && GamingIsLove.ORKFramework.ORK.Initialized, Is.True);
            // Closures created before the reload would be lost: the visit
            // runs in its own iterator.
            yield return RunWalk();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunWalk()
        {
            // No InputTestFixture: Bootstrap's input adapter has already enabled
            // its actions, and swapping the input manager under them throws.
            // The road is walked through ProcessInputFrame directly.
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var owner = new GameObject("ST04 Zhongling walk");
            string language = RpgUiLocalization.Language;
            ReturnZhonglingEchoValleyDetour detour = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var values = new Dictionary<string, int>();
                Func<string, int> read = Reader(values);
                var written = new List<string>();
                int goneOn = 0, leftTown = 0;
                detour = ReturnZhonglingEchoValleyDetour.TryOffer(owner.transform, read,
                    (key, value) => { written.Add(key); values[key] = value; }, () => goneOn++);
                Assert.That(detour, Is.Not.Null);
                detour.LeavingTown = () => leftTown++;

                RpgStoryChoiceCardView word = detour.Card;
                Assert.That(word.Body.text.Replace("\n", ""), Does.Contain("废钟会自己响"));
                word.LayoutForViewportAspect(16f / 9f);
                yield return null;
                RpgFrameCapture.CaptureOverlayCanvasAt(word.Canvas, "st04-zhongling-word-zh-960x540", 960, 540);

                Press(word, ReturnZhonglingEchoValleyDetour.GoChoice);
                yield return null;
                Assert.That(leftTown, Is.EqualTo(1), "Setting off lets Linchao go.");
                RpgMapPlayModeController map = detour.Map;
                RpgCampaignRoute road = detour.Road;
                Assert.That(road, Is.Not.Null, "The Zhongling road is walked.");
                RpgCampaignMapHud hud = road.Hud;
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "st04-zhongling-road-zh-960x540", 960, 540);
                ST04ZhonglingRoadVisit visit = detour.Visit;

                // The emptied mule cart.
                yield return WalkTo(map, () => road.StopHere == ST04ZhonglingRoadVisit.CartStop,
                    new Vector2(28.5f, 11.5f));
                yield return Investigate(hud);
                RpgStoryChoiceCardView cart = visit.ActiveCard;
                Press(cart, 0);
                hud.LayoutCaseForViewportAspect(cart, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(cart.Canvas, "st04-zhongling-cart-zh-960x540", 960, 540);
                Press(cart, 0);
                yield return null;
                yield return null;

                // The old bell under the cliff.
                yield return WalkTo(map, () => road.StopHere == ST04ZhonglingRoadVisit.BellStop,
                    new Vector2(22.5f, 11.5f), new Vector2(22.5f, 15.5f));
                yield return Investigate(hud);
                Press(visit.ActiveCard, 0);
                Press(visit.ActiveCard, 0);
                Press(visit.ActiveCard, 0);
                yield return null;
                yield return null;
                Assert.That(visit.AllCluesFound, Is.True);

                // Up to the high ground to see where an echo would go.
                yield return WalkTo(map, () => road.StopHere == ST04ZhonglingRoadVisit.RidgeStop,
                    new Vector2(14.5f, 12.5f), new Vector2(14.5f, 20.5f));
                yield return Investigate(hud);
                Press(visit.ActiveCard, 0);
                Press(visit.ActiveCard, 0);
                yield return null;
                yield return null;
                Assert.That(visit.RidgeWatched, Is.True);

                // Down to the valley mouth, where Sang Jing and Meng Hui wait.
                yield return WalkTo(map, () => road.StopHere == ST04ZhonglingRoadVisit.MouthStop,
                    new Vector2(14.5f, 12.5f), new Vector2(5.5f, 12.5f));
                yield return Investigate(hud);
                Press(visit.ActiveCard, 0);
                yield return null;
                ST04EchoValleyView view = visit.ActiveView;
                Assert.That(view, Is.Not.Null, "Going in opens the valley story on the road.");
                Canvas sceneCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st04-zhongling-mouth-zh-960x540", 960, 540);

                ReadThenChoose(view, view.SecondOption);  // from the high ground
                ReadThenChoose(view, view.FirstOption);   // both surveyors out
                ReadThenChoose(view, view.FirstOption);   // bell, stones, cloth
                ReadThenChoose(view, view.SecondOption);  // lure it past with the bell
                ReadThenChoose(view, view.FirstOption);   // mark, then drain
                ReadThenChoose(view, view.SecondOption);  // lead them back up the ridge: a fight
                ST04BeastFight fight = visit.Host.ActiveBeastFight;
                Assert.That(fight, Is.Not.Null, "Leading the adults home is fought in ORK.");
                RpgSkirmishRunner runner = fight.Runner;
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading,
                    45, "the ORK party on the road", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False, "The fight replaces the valley panel.");
                fight.View.LayoutForViewportAspect(16f / 9f);
                fight.View.Refresh();
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureOverlayCanvasAt(fight.View.Panel.GetComponentInParent<Canvas>(),
                    "st04-zhongling-beast-fight-zh-960x540", 960, 540);
                CaptureShortBeastFight(fight.View, "commands");
                yield return RC05MountainSkirmishTests.Fight(runner,
                    (rules, state, ally) => ST04BeastFightTests.DriveOffLine(rules, state)[ally], 6, fight.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(written, Is.Empty, "Winning writes nothing by itself.");
                CaptureShortBeastFight(fight.View, "won");
                RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]); // go on
                yield return null;
                Assert.That(view.Session.Phase, Is.EqualTo(ST04EchoValleyPhase.DecideRoadAndRainWall));
                Assert.That(view.Session.BeastHandling, Is.EqualTo(ST04BeastHandling.LedBackToOldHabitat));
                Assert.That(written, Is.Empty, "Nothing is saved before the road is chosen.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st04-zhongling-sluice-zh-960x540", 960, 540);
                ReadThenChoose(view, view.SecondOption);  // the long road
                yield return null;
                yield return null;

                Assert.That(visit.ActiveView, Is.Null, "The saved road closes the story.");
                RpgStoryChoiceCardView ending = visit.ActiveCard;
                Assert.That(ending, Is.Not.Null, "How it went is read on the road.");
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("是你让谁担了绕路的钱"));
                hud.LayoutCaseForViewportAspect(ending, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st04-zhongling-ending-zh-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                hud.RefreshCaseLayout(ending);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st04-zhongling-ending-en-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                Assert.That(ST04EchoValleyFacts.TryRead(read, out ST04EchoValleyOutcome? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Story.Resolution, Is.EqualTo(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad));
                Assert.That(saved.Value.Story.Entry, Is.EqualTo(ST04ValleyEntry.SurveyEchoesFromRidge));
                Assert.That(written, Is.Not.Empty);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.st04."), "Only ST-04's own facts are written.");

                Assert.That(goneOn, Is.Zero);
                Press(ending, 0);
                Assert.That(goneOn, Is.EqualTo(1), "Leaving Zhongling goes on to Lu Jun once.");
                Assert.That(detour.IsActive, Is.False);
                Assert.That(ReturnZhonglingEchoValleyDetour.TryOffer(owner.transform, read,
                    (k, v) => values[k] = v, () => { }), Is.Null, "The valley is settled: no more word.");
            }
            finally
            {
                detour?.Dispose();
                Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
            }
        }

        private static IEnumerator Investigate(RpgCampaignMapHud hud)
        {
            Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True, "The stop is offered.");
            hud.InvestigateButton.onClick.Invoke();
            yield return null;
        }

        private static void AssertBodyFits(RpgStoryChoiceCardView card, string what)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(card.Body.preferredHeight,
                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                what + " shows its last line.");
        }

        // Walk the road's real tiles through each waypoint in turn, until
        // done or the walk stalls.
        private static IEnumerator WalkTo(RpgMapPlayModeController map, Func<bool> done, params Vector2[] points)
        {
            const float dt = 1f / 30f;
            RpgCampaignRoute route = map.CampaignRoute;
            foreach (Vector2 point in points)
            {
                for (int i = 0; i < 900 && !done(); i++)
                {
                    Vector2 delta = point - route.Position;
                    if (delta.magnitude < 0.2f)
                        break;
                    map.ProcessInputFrame(new RpgMapInputFrame { Move = delta.normalized }, dt);
                }
                yield return null;
                if (done()) break;
            }
            Assert.That(done(), Is.True, $"Walking stopped at {route.Position}.");
        }
    }
}
